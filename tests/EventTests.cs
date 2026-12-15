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
        RecordingMesh sheet = new RecordingMesh(), glow = new RecordingMesh();
        SkyActivity.Bow(sheet, glow, star, way, standoff, Gold, 4, 1f);
        Sound(sheet, "bow");
        Sound(glow, "bow glow");
        Check.True(sheet.Quads.Count > 100 && glow.Positions.Count > 0, "drawn");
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
        Check.Near(nearest, standoff, standoff * 0.02);                // nothing nearer than that
        Check.True(behind < -standoff, "it trails back past the star, to " + behind / standoff);
        Check.True(sideways.Length / sheet.Positions.Count < standoff * 0.05, "round its line of motion");
        // its far edge has faded out: no hard rim
        for (int i = 0; i < sheet.Positions.Count; i++)
            if (Vec3d.Dot(sheet.Positions[i] - star, u) < behind * 0.999)
                Check.True(sheet.Colours[i].a < 0.02f, "rim alpha " + sheet.Colours[i].a);
    }

    public static void AStarStandingStillOrTooFaintRaisesNothing()
    {
        RecordingMesh sheet = new RecordingMesh(), glow = new RecordingMesh();
        SkyActivity.Bow(sheet, glow, new Vec3d(0, 0, 1e10), new Vec3d(), 1e9, Gold, 0, 1f);
        SkyActivity.Bow(sheet, glow, new Vec3d(0, 0, 1e10), new Vec3d(1, 0, 0), 1e9, Gold, 0, 0f);
        SkyActivity.Bow(sheet, glow, new Vec3d(0, 0, 1e10), new Vec3d(1, 0, 0), 0, Gold, 0, 1f);
        Check.True(sheet.Positions.Count == 0 && glow.Positions.Count == 0, "drew something");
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
