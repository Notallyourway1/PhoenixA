using System;
using System.Collections.Generic;
using PhoenixSky;

// Bow shocks ahead of the fast stars, meteors in the night sky of a world, and the rush through a wormhole.
public static class EventTests
{
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);

    static void Sound(RecordingMesh m, string what)
    {
        for (int i = 0; i < m.Positions.Count; i++)
        {
            Rgba c = m.Colours[i];
            Check.True(!m.Positions[i].IsBad, what + " point " + i);
            Check.True(c.a >= 0 && c.a <= 1 && c.r >= 0 && c.g >= 0 && c.b >= 0 && !float.IsNaN(c.r + c.g + c.b), what + " colour " + i);
            Check.True(!float.IsNaN(m.Us[i] + m.Vs[i]), what + " uv " + i);
        }
        foreach (int[] q in m.Quads)
            foreach (int i in q) Check.True(i >= 0 && i < m.Positions.Count, what + " index " + i);
    }

    // ---- the bow a star ploughs up ----
    public static void OnlyTheFastStarsRaiseABow()
    {
        Check.Near(SkyActivity.BowStrength(0), 0, 0);
        Check.Near(SkyActivity.BowStrength(7e5), 0, 1e-9);       // the slow ones far out
        Check.Near(SkyActivity.BowStrength(1.5e7), 1, 1e-9);     // a star swinging past the black hole
        double last = 0;
        for (double v = 8e5; v < 7e6; v *= 1.2)
        {
            double now = SkyActivity.BowStrength(v);
            Check.True(now >= last, "stronger the faster, at " + v);
            last = now;
        }
        Check.True(last > 0.9, "nearly full near 6000 km/s");
    }

    public static void TheFrontTakesTheShapeOfAThinBowShock()
    {
        Check.Near(SkyActivity.BowRadius(0), 1, 1e-9);
        Check.Near(SkyActivity.BowRadius(1e-3), 1, 1e-5);
        Check.Near(SkyActivity.BowRadius(Math.PI / 2), Math.Sqrt(3), 1e-9);
        for (double a = 0.1; a < 2.2; a += 0.1)
            Check.True(SkyActivity.BowRadius(a) > SkyActivity.BowRadius(a - 0.1), "it opens backwards, at " + a);
    }

    public static void TheBowStandsAheadOfTheStarAndTrailsBehindIt()
    {
        Vec3d star = new Vec3d(3e9, -1e9, 6e10), way = new Vec3d(1, 0.4, -0.2) * 5e6;
        const double standoff = 2e9;
        RecordingMesh sheet = new RecordingMesh(), gas = new RecordingMesh();
        SkyActivity.Bow(gas, sheet, star, way, standoff, Gold, 4, 1f);
        Sound(sheet, "bow");
        Sound(gas, "bow threads");
        Check.True(sheet.Quads.Count > 100 && gas.Quads.Count > 100, "drawn");
        Vec3d u = way.Normalized;
        double ahead = -1e30, behind = 1e30, nearest = 1e30;
        Vec3d sideways = new Vec3d();
        for (int i = 0; i < sheet.Positions.Count; i++)
        {
            Vec3d from = sheet.Positions[i] - star;
            double along = Vec3d.Dot(from, u);
            ahead = Math.Max(ahead, along);
            behind = Math.Min(behind, along);
            nearest = Math.Min(nearest, from.Length);
            sideways = sideways + (from - u * along);
        }
        Check.Near(ahead, standoff, standoff * 0.02);                  // the tip is the standoff ahead
        Check.True(nearest > 0.85 * standoff, "the innermost of its skins stands off too, " + nearest / standoff);
        Check.True(behind < -standoff, "it trails back past the star, to " + behind / standoff);
        Check.True(sideways.Length / sheet.Positions.Count < standoff * 0.05, "round its line of motion");
        // its far edge has faded out: no hard rim
        for (int i = 0; i < sheet.Positions.Count; i++)
            if (Vec3d.Dot(sheet.Positions[i] - star, u) < behind * 0.999)
                Check.True(sheet.Colours[i].a < 0.02f, "rim alpha " + sheet.Colours[i].a);
    }


    // no part of a sheet that shows may have its picture squeezed tighter than this many times over in one "unit"
    static void NoPinch(RecordingMesh sheet, double unit, double most, string what)
    {
        foreach (int[] q in sheet.Quads)
            foreach (int[] side in new[] { new[] { q[0], q[1] }, new[] { q[0], q[2] }, new[] { q[1], q[3] }, new[] { q[2], q[3] } })
            {
                if (Math.Max(sheet.Colours[side[0]].a, sheet.Colours[side[1]].a) < 0.02f) continue;
                double across = (sheet.Positions[side[0]] - sheet.Positions[side[1]]).Length / unit;
                double picture = Math.Abs(sheet.Us[side[0]] - sheet.Us[side[1]]);
                Check.True(picture <= most * across + 1e-6, what + ": " + picture + " of the picture in " + across);
            }
    }

    // Every slice of a sheet starts at its tip: as bright there as its neighbours, or they show as spokes. (A slice of a front
    // has 75 corners, so its neighbour's tip lies that far back.)
    static void NoSpokes(RecordingMesh sheet, string what)
    {
        int beside = 0;
        for (int i = 1; i < sheet.Positions.Count; i++)
            for (int j = Math.Max(0, i - 160); j < i; j++)
                if ((sheet.Positions[i] - sheet.Positions[j]).Length < 1)
                {
                    beside++;
                    Check.True(Math.Abs(sheet.Colours[i].a - sheet.Colours[j].a) < 0.001f, what + ": " + sheet.Colours[i].a + " beside " + sheet.Colours[j].a);
                }
        Check.True(beside > 20, what + ": only " + beside + " corners lie on one another, so its slices were not compared");
    }

    // All its slices meet at the tip. The picture on a sheet of streaks was squeezed into one point there: a hard star-shaped
    // pinch. The front is a shell now, whose picture goes by the angle to the eye; it must not be squeezed anywhere either.
    public static void NothingIsSqueezedWhereABowsSlicesMeet()
    {
        Vec3d star = new Vec3d(0, 0, 3e10);
        foreach (Vec3d way in new[] { new Vec3d(0, 0, -5e6), new Vec3d(3e6, 1e6, -4e6), new Vec3d(5e6, 0, -1.5e6), new Vec3d(5e6, 0, 0), new Vec3d(0, 0, 5e6) })
        {
            RecordingMesh sheet = new RecordingMesh(), gas = new RecordingMesh();
            SkyActivity.Bow(gas, sheet, star, way, 2e9, Gold, 4, 1f);
            string what = "going " + way.x + "," + way.y + "," + way.z;
            Sound(sheet, what);
            Sound(gas, what + " threads");
            NoPinch(sheet, 2e9, 3, what);
            NoSpokes(sheet, what);
        }
    }

    // a front as it is seen: how bright it is along any line of sight
    class SeenBow
    {
        readonly RecordingMesh gas = new RecordingMesh(), sheet = new RecordingMesh();
        readonly Vec3d star, right, up;
        readonly double standoff;

        // towards: how far it comes at the eye, in degrees; 0 is across the line of sight, 90 straight at it
        public SeenBow(double towards, double seconds)
        {
            star = new Vec3d(0, 0, 6e10);
            standoff = 2e9;
            double t = towards * Math.PI / 180;
            SkyActivity.Bow(gas, sheet, star, new Vec3d(Math.Cos(t), 0, -Math.Sin(t)) * 5e6, standoff, Gold, seconds, 1f);
            right = new Vec3d(1, 0, 0);
            up = new Vec3d(0, 1, 0);
        }

        // so many standoffs beside the star, on the side it is going to, and above it
        public double Light(double x, double y)
        {
            Vec3d at = star + right * (x * standoff) + up * (y * standoff);
            return sheet.Light(at.Normalized, 1e30, SkyTextures.Shell) + gas.Light(at.Normalized, 1e30, (u, v) => SkyTextures.Fibre(Frac(u), v));
        }
    }

    // It was lit like a ball, brightest where it turns away from the eye but nowhere dark, and looked like a mottled planet
    // behind its star. A thin shell of gas is clear where one looks through it and bright only along its own edge.
    public static void AFrontIsAThinArcAndNotABall()
    {
        foreach (double towards in new[] { 0.0, 35, -40, 60 })
        {
            SeenBow bow = new SeenBow(towards, 20);
            List<double> seen = new List<double>();
            for (double x = -2.6; x <= 2.6; x += 0.13)
                for (double y = -2.6; y <= 2.6; y += 0.13)
                {
                    double light = bow.Light(x, y);
                    if (light > 0) seen.Add(light);
                }
            seen.Sort();
            double most = seen[seen.Count * 99 / 100], middle = seen[seen.Count / 2];     // (the arc is not much more than a hundredth of it)
            int lit = 0;
            foreach (double light in seen) if (light > most / 3) lit++;
            string what = "coming at one by " + towards + " deg: ";
            Check.True(most > 0.25, what + "its edge is bright, " + most);
            Check.True(middle < 0.15 * most, what + "clear in most places: " + middle + " beside " + most);
            Check.True(lit < 0.25 * seen.Count, what + lit + " of " + seen.Count + " places are lit");
        }
    }

    // In the game a dust-wrapped star's front still looked like a glass ball: well over a third of its edge's light was left a
    // fifth of the way in, on top of the star's own glow there.
    public static void JustInsideItsEdgeAFrontIsClear()
    {
        foreach (double towards in new[] { 0.0, 25, -40 })
        {
            SeenBow bow = new SeenBow(towards, 20);
            double edges = 0, fifth = 0, half = 0;
            for (int k = -3; k <= 3; k++)
            {
                double c = Math.Cos(k * 22 * Math.PI / 180), s = Math.Sin(k * 22 * Math.PI / 180), most = 0, edge = 0;
                for (double r = 0.3; r < 2.6; r += 0.02)
                {
                    double light = bow.Light(r * c, r * s);
                    if (light > most) { most = light; edge = r; }
                }
                edges += most;
                fifth += bow.Light(0.8 * edge * c, 0.8 * edge * s);
                half += bow.Light(0.5 * edge * c, 0.5 * edge * s);
            }
            string what = "coming at one by " + towards + " deg: ";
            Check.True(edges / 7 > 0.4, what + "its edge is bright, " + edges / 7);
            Check.True(fifth < 0.22 * edges, what + "a fifth of the way in " + fifth / edges + " of that is left");
            Check.True(half < 0.08 * edges, what + "half way in " + half / edges + " of that is left");
        }
    }

    // straight at the eye, or straight away from it, a front has no edge to show: a faint haze, with no hard ring in it
    public static void HeadOnAFrontIsAFaintHaze()
    {
        foreach (double towards in new[] { 90.0, -90 })
        {
            SeenBow bow = new SeenBow(towards, 20);
            string what = "coming at one by " + towards + " deg: ";
            double before = 1e9;
            foreach (double out_ in new[] { 0.05, 0.5, 1.0, 1.5, 2.0 })
            {
                double ring = 0;
                for (int k = 0; k < 24; k++) ring += bow.Light(out_ * Math.Cos(k * Math.PI / 12), out_ * Math.Sin(k * Math.PI / 12)) / 24;
                Check.True(ring < 0.15, what + "faint, " + ring + " at " + out_);
                Check.True(ring < before * 1.8 + 0.01, what + "no hard ring round it: " + ring + " at " + out_ + " and " + before + " further in");
                before = ring;
            }
        }
    }

    // and the star shines through it from wherever one looks
    public static void AStarIsSeenThroughItsOwnFront()
    {
        foreach (double towards in new[] { 0.0, 35, 60, 90, -40, -90 })
            foreach (double now in new[] { 3.0, 61.0 })
            {
                SeenBow bow = new SeenBow(towards, now);
                double all = 0;
                int points = 0, white = 0;
                for (double x = -0.6; x <= 0.6; x += 0.075)
                    for (double y = -0.6; y <= 0.6; y += 0.075)
                    {
                        if (x * x + y * y > 0.36) continue;
                        double light = bow.Light(x, y);
                        all += light;
                        points++;
                        if (light > 0.6) white++;
                    }
                string what = "coming at one by " + towards + " deg, at " + now + ": ";
                Check.True(all / points < 0.2, what + "it adds " + all / points + " to its star");
                Check.True(white < 0.04 * points, what + white + " of " + points + " places on the star burn out");
            }
    }

    // From the side the tip is the brightest part of the arc, which grows fainter all the way back and has gone where it ends;
    // and head on there is no hole where the gas starts.
    public static void TheBowIsWholeAtItsTip()
    {
        SeenBow side = new SeenBow(0, 20), at = new SeenBow(90, 20);
        double before = 1e9;
        foreach (double back in new[] { 0.0, 0.7, 1.4, 2.15 })
        {
            double most = 0;
            for (double in_ = 0.80; in_ < 1.02; in_ += 0.01)
                for (double beside = -0.12; beside < 0.13; beside += 0.04)
                    foreach (int half in new[] { 1, -1 })
                    {
                        double r = in_ * SkyActivity.BowRadius(back + beside);
                        most = Math.Max(most, side.Light(r * Math.Cos(back + beside), half * r * Math.Sin(back + beside)));
                    }
            Check.True(most < before * 1.1, "fainter further back: " + most + " at " + back + " and " + before + " before it");
            if (back == 0) Check.True(most > 0.4, "the tip from the side " + most);
            before = most;
        }
        Check.True(before < 0.12, "nearly gone where it ends, " + before);
        double tip = 0, round = 0;
        for (int k = 0; k < 12; k++)
        {
            tip += at.Light(0.04 * Math.Cos(k * Math.PI / 6), 0.04 * Math.Sin(k * Math.PI / 6)) / 12;
            round += at.Light(0.3 * Math.Cos(k * Math.PI / 6), 0.3 * Math.Sin(k * Math.PI / 6)) / 12;
        }
        Check.True(tip > 0.6 * round && tip > 0.01, "no hole at the tip: " + tip + " in " + round);
    }

    // the gas round the tip, every fiftieth of a second for nine: nothing on it jumps, and the tip itself never goes near dark
    public static void TheGasAtABowsTipNeitherJumpsNorBlinks()
    {
        Vec3d star = new Vec3d(0, 0, 3e10), way = new Vec3d(0, 0, -5e6);
        List<float> lastU = null, lastA = null;
        double least = 1e9, most = 0;
        for (double now = 4; now < 13; now += 0.02)
        {
            RecordingMesh sheet = new RecordingMesh();
            SkyActivity.Bow(new RecordingMesh(), sheet, star, way, 2e9, Gold, now, 0.5f);
            double light = 0;
            Dictionary<string, float> tips = new Dictionary<string, float>();
            for (int i = 0; i < sheet.Positions.Count; i++)
            {
                double back = RecordingMesh.Angle(sheet.Positions[i] - star, way);
                if (back < 1e-6) tips[sheet.Us[i].ToString("R") + " " + sheet.Vs[i].ToString("R") + " " + sheet.Colours[i].a.ToString("R")] = sheet.Colours[i].a;
                if (lastU == null || back > 0.6) continue;
                double jump = Math.Abs(sheet.Us[i] - lastU[i]);
                Check.True(jump < 0.02 || Math.Min(sheet.Colours[i].a, lastA[i]) < 0.02f, "a jump of " + jump + " at " + now);
            }
            foreach (float a in tips.Values) light += a;
            least = Math.Min(least, light);
            most = Math.Max(most, light);
            lastU = new List<float>(sheet.Us);
            lastA = new List<float>();
            foreach (Rgba c in sheet.Colours) lastA.Add(c.a);
        }
        Check.True(least > 0.05 && most < 4 * least, "the tip's light from " + least + " to " + most);
    }

    // the front where the winds of a close pair meet spreads from a tip in the same way, and is brightest there face on
    public static void NorWhereThoseOfTheFrontBetweenAPairDo()
    {
        foreach (Vec3d apart in new[] { new Vec3d(0, 0, 4e9), new Vec3d(4e9, 0, 0), new Vec3d(2e9, 1e9, -3e9) })
        {
            Vec3d strong = new Vec3d(0, 0, 3e10);
            RecordingMesh sheet = new RecordingMesh();
            SkyActivity.Shock(sheet, new RecordingMesh(), strong, 1.39e9, strong + apart, 1.25e9, Gold, 3, 1f);
            string what = "pair " + apart.x + "," + apart.y + "," + apart.z;
            Sound(sheet, what);
            NoPinch(sheet, apart.Length, 3, what);
            NoSpokes(sheet, what);
            float tip = 0;
            Vec3d apex = strong + apart * 0.56;
            for (int i = 0; i < sheet.Positions.Count; i++)
                if ((sheet.Positions[i] - apex).Length < 0.05 * apart.Length) tip = Math.Max(tip, sheet.Colours[i].a);
            Check.True(tip > 0.1f, what + ": no hole at its tip, " + tip);
        }
    }

    static float Frac(float v) { return v - (float)Math.Floor(v); }

    // it is a veil of gas: one as bright as a star hid the star behind it, and the two ran together into one white patch
    public static void AStarIsSeenThroughTheFrontBetweenItAndItsPartner()
    {
        const double Radius = 1.25e9;
        Vec3d[][] pairs =
        {
            new[] { new Vec3d(-1.0e9, 0, 4.2e9), new Vec3d(3.1e9, 0.6e9, 2.7e9) },       // over the shoulder of the stronger one
            new[] { new Vec3d(-2.2e9, 0, 2.0e10), new Vec3d(4.4e9, 0.5e9, 0) },          // side by side
            new[] { new Vec3d(0, 0, 3.0e10), new Vec3d(1.9e9, 0, 4.1e9) }                // nearly one behind the other
        };
        foreach (Vec3d[] pair in pairs)
            foreach (double now in new[] { 3.0, 61.0, 100.0 })
            {
                Vec3d strong = pair[0], weak = strong + pair[1], right, up;
                RecordingMesh gas = new RecordingMesh(), sheet = new RecordingMesh();
                SkyActivity.Shock(sheet, gas, strong, 1.39e9, weak, Radius, Gold, now, 1f);
                SkyShapes.Facing(weak, new Vec3d(0, 1, 0), out right, out up);
                double all = 0;
                int points = 0, white = 0;
                for (int i = -9; i <= 9; i++)
                    for (int j = -9; j <= 9; j++)
                    {
                        double x = i / 9.5, y = j / 9.5, near = 1 - x * x - y * y;
                        if (near < 0) continue;
                        // a spot on the face of the weaker star
                        Vec3d at = weak + (right * x + up * y - weak.Normalized * Math.Sqrt(near)) * Radius;
                        double light = sheet.Light(at.Normalized, at.Length, SkyTextures.Shell) + gas.Light(at.Normalized, at.Length, SkyTextures.Glow);
                        all += light;
                        points++;
                        if (light > 0.6) white++;
                    }
                string what = "from " + strong.x + "," + strong.z + " at " + now + ": ";
                Check.True(all / points < 0.25, what + "it adds " + all / points + " to the star behind it");
                Check.True(white < 0.04 * points, what + white + " of " + points + " places on that star burn out");
            }
    }

    public static void AStarStandingStillOrTooFaintRaisesNothing()
    {
        RecordingMesh sheet = new RecordingMesh(), gas = new RecordingMesh();
        SkyActivity.Bow(gas, sheet, new Vec3d(0, 0, 1e10), new Vec3d(), 1e9, Gold, 0, 1f);
        SkyActivity.Bow(gas, sheet, new Vec3d(0, 0, 1e10), new Vec3d(1, 0, 0), 1e9, Gold, 0, 0f);
        SkyActivity.Bow(gas, sheet, new Vec3d(0, 0, 1e10), new Vec3d(1, 0, 0), 0, Gold, 0, 1f);
        Check.True(sheet.Positions.Count == 0 && gas.Positions.Count == 0, "drew something");
    }

    // ---- meteors ----
    public static void MeteorsShowOnlyInADarkSkyInsideTheAir()
    {
        Check.Near(SkyMeteors.Night(0.3, 1000, 70000), 0, 0);        // the sun is up
        Check.Near(SkyMeteors.Night(-0.5, 1000, 70000), 1, 1e-9);    // deep night on the ground
        Check.Near(SkyMeteors.Night(-0.5, 69000, 70000), 0, 1e-9);   // at the top of the air they are round you, not above
        Check.Near(SkyMeteors.Night(-0.5, 80000, 70000), 0, 0);      // space
        Check.Near(SkyMeteors.Night(-0.5, 1000, 0), 0, 0);           // no air at all
        double dusk = SkyMeteors.Night(-0.08, 1000, 70000);
        Check.True(dusk > 0 && dusk < 1, "they come in with the dusk, " + dusk);
    }

    public static void AMeteorComesEveryFewSecondsAndIsSoonGone()
    {
        HashSet<string> seen = new HashSet<string>();
        int busy = 0, steps = 0;
        for (double t = 1000; t < 1600; t += 0.05, steps++)
            for (int slot = 0; slot < SkyMeteors.Slots; slot++)
            {
                int number;
                double life;
                if (!SkyMeteors.Alive(17, slot, t, out number, out life)) continue;
                Check.True(life >= 0 && life <= 1, "life " + life);
                seen.Add(slot + "/" + number);
                busy++;
            }
        Check.True(seen.Count > 50 && seen.Count < 200, seen.Count + " meteors in ten minutes");
        Check.True(busy < steps / 2, "mostly the sky is still: " + (double)busy / steps);
    }

    public static void MeteorsStreakAcrossTheSkyOverhead()
    {
        Vec3d up = new Vec3d(0.3, 0.9, -0.2).Normalized;
        const double far = 100000;
        int drawn = 0, frames = 0;
        for (double t = 0; t < 120; t += 0.1, frames++)
        {
            RecordingMesh m = new RecordingMesh();
            SkyMeteors.Draw(m, up, far, 5, t, 1f);
            Sound(m, "meteor");
            if (m.Positions.Count > 0) drawn++;
            foreach (Vec3d p in m.Positions)
            {
                Check.True(Vec3d.Dot(p.Normalized, up) > 0, "under the horizon");
                Check.Near(p.Length, far, far * 0.02);
            }
        }
        Check.True(drawn > 0 && drawn < frames, "some frames have one, some none: " + drawn + " of " + frames);
        RecordingMesh none = new RecordingMesh();
        for (double t = 0; t < 30; t += 0.1) SkyMeteors.Draw(none, up, far, 5, t, 0f);
        Check.True(none.Positions.Count == 0, "drew with no light");
    }

    // ---- through a wormhole ----
    public static void TheRushThroughAWormholeFlaresAndDiesAway()
    {
        Check.Near(SkyTransit.Envelope(-0.1), 0, 0);
        Check.Near(SkyTransit.Envelope(0.12), 1, 1e-6);
        Check.Near(SkyTransit.Envelope(SkyTransit.Lasts), 0, 1e-9);
        Check.Near(SkyTransit.Envelope(60), 0, 0);
        for (double t = 0.2; t < SkyTransit.Lasts; t += 0.1)
            Check.True(SkyTransit.Envelope(t) <= SkyTransit.Envelope(t - 0.05), "it only fades, at " + t);
    }

    static FlareView Ahead()
    {
        return new FlareView { Forward = new Vec3d(0, 0, 1), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0), TanHalfHeight = 0.6, Aspect = 1.78 };
    }

    public static void ItsStreaksRushOutFromTheMiddleOfThePicture()
    {
        const double depth = 1e6;
        RecordingMesh streaks = new RecordingMesh(), glow = new RecordingMesh();
        SkyTransit.Draw(streaks, glow, Ahead(), Gold, 0.3, 1f, depth);
        Sound(streaks, "streaks");
        Sound(glow, "transit glow");
        Check.True(streaks.Quads.Count >= 60 && glow.Positions.Count > 0, "drawn");
        foreach (Vec3d p in streaks.Positions) Check.Near(p.z, depth, depth * 1e-6);
        // each streak runs outwards: its far end (the second two corners) is farther from the middle than its near end
        foreach (int[] q in streaks.Quads)
        {
            Vec3d near = (streaks.Positions[q[0]] + streaks.Positions[q[1]]) * 0.5, far = (streaks.Positions[q[2]] + streaks.Positions[q[3]]) * 0.5;
            Check.True(far.x * far.x + far.y * far.y > near.x * near.x + near.y * near.y, "streak points outwards");
        }
        RecordingMesh after = new RecordingMesh();
        SkyTransit.Draw(after, after, Ahead(), Gold, SkyTransit.Lasts + 0.1, 1f, depth);
        SkyTransit.Draw(after, after, Ahead(), Gold, 0.5, 0f, depth);
        Check.True(after.Positions.Count == 0, "still drawing");
    }

    public static void OnlyAJumpFromOneGateToAnotherCounts()
    {
        GateWatch watch = new GateWatch();
        Check.True(!watch.Seen("ship", "A", 10), "arriving at a gate is not a jump");
        Check.True(!watch.Seen("ship", "A", 10.02), "nor is staying by it");
        Check.True(watch.Seen("ship", "B", 10.04), "from A to B at once is");
        Check.True(!watch.Seen("ship", "B", 10.06), "and once only");
        Check.True(!watch.Seen("other", "A", 10.08), "another craft is not that one jumping");
        Check.True(!watch.Seen("other", "B", 400), "having flown a long way between is not a jump");
        Check.True(!watch.Seen("other", null, 400.02) && watch.Seen("other", "A", 400.5), "a moment of nowhere on the way");
    }
}
