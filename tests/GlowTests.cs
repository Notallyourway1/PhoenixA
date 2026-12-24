using System;
using System.Collections.Generic;
using PhoenixSky;

// Each star's and black hole's own corona (animated) and the flare it makes in a lens.
public static class CoronaShapeTests
{
    const double Radius = 5e8;
    static readonly Vec3d Centre = new Vec3d(0, 0, 6e9), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    static readonly Rgba Tint = new Rgba(0.6f, 0.8f, 1f, 1f);

    static readonly string[] Kinds = { "hot", "blue", "wolf", "variable", "orange", "red", "supergiant", "dust", "magnetar", "dwarf" };

    static RecordingMesh[] Draw(GlowStyle style, double seconds, float strength = 1f)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyCorona.Draw(m[0], m[1], m[2], Centre, Right, Up, Pole, Radius, style, Tint, seconds, strength);
        return m;
    }

    // Gas thrown off a star leaves in ragged arcs. As even circles the shells looked drawn on with compasses.
    public static void TheShellsAStarThrowsOffAreRaggedArcsNotCircles()
    {
        foreach (string kind in new[] { "variable", "ember", "carbon" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            int seen = 0;
            foreach (double seconds in new[] { 3.0, 9.0, 31.0, 44.0 })
            {
                // with the two skins left out, what is left in the second mesh is the shells; a faded one is not drawn
                RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
                SkyCorona.Draw(m[0], m[1], m[2], Centre, Right, Up, Pole, Radius, s, Tint, seconds, 1f, false);
                int round = SkyCorona.Around + 1;
                const int rows = 5;
                Check.True(m[1].Positions.Count % (round * rows) == 0, kind + " shells are five rows wide");
                for (int first = 0; first < m[1].Positions.Count; first += round * rows)
                {
                    seen++;
                    double near = 1e30, far = 0, dim = 1, bright = 0;
                    for (int a = 0; a < round; a++)
                    {
                        int crest = first + a * rows + rows / 2;
                        double r = (m[1].Positions[crest] - Centre).Length;
                        near = Math.Min(near, r);
                        far = Math.Max(far, r);
                        dim = Math.Min(dim, m[1].Colours[crest].a);
                        bright = Math.Max(bright, m[1].Colours[crest].a);
                    }
                    Check.True(far > near * 1.04, kind + " shell is a circle: " + near / Radius + " to " + far / Radius + " radii");
                    Check.True(dim < 0.35 * bright, kind + " shell is as bright all the way round");
                    // it closes on itself: no break where the ring begins and ends
                    int start = first + rows / 2, end = first + SkyCorona.Around * rows + rows / 2;
                    Check.True((m[1].Positions[start] - m[1].Positions[end]).Length < Radius * 1e-6, kind + " shell has a step in it");
                    Check.Near(m[1].Colours[start].a, m[1].Colours[end].a, 1e-4);
                }
            }
            Check.True(seen > 1, kind + " throws off shells: " + seen + " seen");
        }
    }

    public static void EveryKindDrawsACoronaThatStaysWithinItsReach()
    {
        foreach (string kind in Kinds)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            int vertices = 0;
            for (double t = 0; t < 200; t += 13.7)
                foreach (RecordingMesh m in Draw(s, t))
                    for (int i = 0; i < m.Positions.Count; i++)
                    {
                        Vec3d p = m.Positions[i];
                        vertices++;
                        double out_ = (p - Centre).Length / Radius;
                        Check.True(!p.IsBad, kind + " vertex is a number");
                        // (a shell's outermost row has no light: it is only what the last of it fades to)
                        if (m.Colours[i].a > 0) Check.True(out_ <= s.Reach * 1.2 + 0.01, kind + " reaches " + out_ + " radii, allowed " + s.Reach);
                    }
            Check.True(vertices > 100, kind + " draws something");
        }
    }

    public static void ACoronaHugsTheLimbAndHasNothingLeftAtItsOuterEdge()
    {
        GlowStyle s = GlowStyles.For("blue", "PHA_S1");
        RecordingMesh rays = Draw(s, 3)[0];
        double nearest = double.MaxValue, farthest = 0;
        foreach (Vec3d p in rays.Positions)
        {
            nearest = Math.Min(nearest, (p - Centre).Length / Radius);
            farthest = Math.Max(farthest, (p - Centre).Length / Radius);
        }
        Check.True(nearest < 1.0 && nearest > 0.9, "starts just inside the disk, which hides it: " + nearest);
        for (int i = 0; i < rays.Positions.Count; i++)
        {
            double out_ = (rays.Positions[i] - Centre).Length / Radius;
            if (out_ > 0.97 * farthest) Check.True(rays.Colours[i].a < 0.02f, "faded out by its edge");
        }
    }

    public static void CoronasMoveWithTime()
    {
        foreach (string kind in Kinds)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh[] a = Draw(s, 10), b = Draw(s, 12);
            double change = 0;
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < Math.Min(a[k].Positions.Count, b[k].Positions.Count); i++)
                    change += (a[k].Positions[i] - b[k].Positions[i]).Length / Radius + Math.Abs(a[k].Us[i] - b[k].Us[i])
                              + Math.Abs(a[k].Vs[i] - b[k].Vs[i]) + Math.Abs(a[k].Colours[i].a - b[k].Colours[i].a);
            Check.True(change > 1, kind + " is animated, change " + change);
        }
    }

    public static void NoStrengthNoCorona()
    {
        foreach (RecordingMesh m in Draw(GlowStyles.For("red", "PHA_R2"), 5, 0f))
            Check.True(m.Quads.Count == 0, "nothing drawn");
    }

    public static void TwoBodiesOfOneKindStillDiffer()
    {
        GlowStyle a = GlowStyles.For("blue", "PHA_S1"), b = GlowStyles.For("blue", "PHA_S2"), again = GlowStyles.For("blue", "PHA_S1");
        Check.True(a.Seed != b.Seed, "own seed");
        Check.True(Math.Abs(a.SpikeAngle - b.SpikeAngle) > 1e-3 && Math.Abs(a.Reach - b.Reach) > 1e-3, "own shape");
        Check.True(a.Seed == again.Seed && a.Reach == again.Reach && a.Flow == again.Flow && a.Wind == again.Wind && a.Grain == again.Grain, "the same every time");
    }

    // a star too far off for the camera to draw as a ball must not be left as a hollow ring of corona
    public static void AStandInDiskFillsTheMiddleOfTheCorona()
    {
        RecordingMesh m = new RecordingMesh();
        SkyCorona.Disk(m, Centre, Right, Up, Radius, Tint);
        double widest = 0, area = 0;
        foreach (Vec3d p in m.Positions) widest = Math.Max(widest, (p - Centre).Length / Radius);
        foreach (int[] q in m.Quads)
            area += Vec3d.Cross(m.Positions[q[1]] - m.Positions[q[0]], m.Positions[q[2]] - m.Positions[q[0]]).Length / 2;
        Check.True(widest > 0.97 && widest <= 1.01, "as wide as the star: " + widest);
        Check.Near(area / (Math.PI * Radius * Radius), 1, 0.05);
        foreach (Rgba c in m.Colours) Check.True(c.a > 0.9f, "solid");
    }

    public static void FlickerStaysInRangeAndMoves()
    {
        double low = 2, high = 0;
        for (double t = 0; t < 60; t += 0.05)
        {
            double f = SkyCorona.Flicker(1234, t);
            low = Math.Min(low, f);
            high = Math.Max(high, f);
        }
        Check.True(low >= 0.4 && high <= 1.001 && high - low > 0.2, "range " + low + " to " + high);
    }

    // a lamp has no ball inside it to hide an inner edge, so a ring-shaped corona there reads as a glass sphere
    public static void ABlackHolesLampIsAFilledKnotNotARing()
    {
        GlowStyle s = GlowStyles.For("hole", "PhoenixA");
        for (double t = 0; t < 40; t += 3.3)
        {
            RecordingMesh rays = new RecordingMesh(), wisps = new RecordingMesh(), glow = new RecordingMesh();
            SkyCorona.Lamp(rays, wisps, glow, Centre, Right, Up, Radius, s, Tint, t, 1f);
            Check.True(rays.Quads.Count > 0 && wisps.Quads.Count > 0 && glow.Quads.Count >= 2, "gas and a hot middle");
            foreach (RecordingMesh m in new[] { rays, wisps })
            {
                double nearest = double.MaxValue, farthest = 0;
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    double out_ = (m.Positions[i] - Centre).Length / Radius;
                    nearest = Math.Min(nearest, out_);
                    farthest = Math.Max(farthest, out_);
                    if (out_ < 0.02) Check.True(m.Colours[i].a < 0.02f, "fades in from the middle");
                }
                Check.True(nearest < 0.02, "no hole in the middle: gas starts at " + nearest);
                Check.True(farthest <= SkyCorona.LampReach * 1.1, "compact: " + farthest);
                for (int i = 0; i < m.Positions.Count; i++)
                    if ((m.Positions[i] - Centre).Length / Radius > 0.97 * farthest)
                        Check.True(m.Colours[i].a < 0.05f, "no hard outer edge: " + m.Colours[i].a);
            }
        }
        Check.True(SkyCorona.LampRadii * SkyCorona.LampReach < SkyShapes.ShadowRadii * 1.3,
                   "much smaller than the shadow it hangs over");
    }

    // clouds wider than they are tall, stacked outwards, draw concentric rings round a star
    public static void WispsStreakOutwardsNotRoundTheStar()
    {
        const double AroundCells = 6, OutwardCells = 5;                // how fine the cloud texture is each way
        foreach (string kind in Kinds)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            if (s.Wisps <= 0 || s.Shells > 0) continue;                // thrown-off shells are rings on purpose
            s.Twist = 0;                                               // measure along the spoke and round the circle
            // all the way round and at many moments: where a tongue is short its clouds are too, and one spoke says nothing of the star
            double sum = 0;
            int spokes = 0, squat = 0;
            for (double t = 5; t < 200; t += 19)
            {
                RecordingMesh wisps = Draw(s, t)[1];
                int rows = wisps.Positions.Count / (SkyCorona.Around + 1);
                for (int a = 0; a < SkyCorona.Around; a++)
                {
                    int mid = a * rows + rows / 2;
                    double tall = (wisps.Positions[mid + 1] - wisps.Positions[mid]).Length / Math.Abs(wisps.Vs[mid + 1] - wisps.Vs[mid])
                                  / OutwardCells;
                    double wide = 2 * Math.PI * (wisps.Positions[mid] - Centre).Length / SkyCorona.Around / Math.Abs(wisps.Us[mid + rows] - wisps.Us[mid])
                                  / AroundCells;
                    sum += tall / wide;
                    if (tall < wide) squat++;
                    spokes++;
                }
            }
            Check.True(sum > 1.2 * spokes && squat < 0.35 * spokes, kind + " clouds are " + sum / spokes + " as tall as wide, and wider than tall on " + 100 * squat / spokes + "% of its spokes");
        }
    }

    // seen in game: the dust cocoon wound a third of a turn looked like a whirlpool filling the screen
    public static void OnlyAWindOrASpinningStarSwirls()
    {
        foreach (string kind in Kinds)
        {
            if (kind == "wolf" || kind == "magnetar") continue;
            for (int n = 0; n < 6; n++)
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_" + n);
                Check.True(Math.Abs(s.Twist) <= 0.08, kind + " twists " + s.Twist + " turns");
            }
        }
    }

    static double High(RecordingMesh m, int pair) { return ((m.Positions[pair] + m.Positions[pair + 1]) * 0.5 - Centre).Length / Radius; }

    // Of one shape and even all along, prominences read as orange hoops fixed to the star. Some are arches, with both feet on
    // the star; some are low walls and leaning pillars, which stand on one and thin out to nothing at the top.
    public static void ProminencesAreArchesWallsAndPillarsNoneOfThemEven()
    {
        foreach (string kind in new[] { "orange", "red", "supergiant" })
        {
            int arches = 0, standing = 0;
            for (double t = 1; t < 400; t += 7.3)
            {
                RecordingMesh gas = Draw(GlowStyles.For(kind, "PHA_R3"), t)[2];
                foreach (List<int> r in GasLines.Of(gas))
                {
                    double top = 0;
                    float bright = 0, dim = 1;
                    foreach (int i in r)
                    {
                        top = Math.Max(top, High(gas, i));
                        bright = Math.Max(bright, gas.Colours[i].a);
                        dim = Math.Min(dim, gas.Colours[i].a);
                    }
                    if (bright < 0.04f || top < 1.08) continue;
                    if (High(gas, r[r.Count - 1]) < 1.04) arches++;
                    else
                    {
                        standing++;
                        Check.True(gas.Colours[r[r.Count - 1]].a < 0.02f, kind + " ends in a cut edge, " + gas.Colours[r[r.Count - 1]].a + " bright, at " + t);
                    }
                    Check.True(dim < 0.5f * bright, kind + " has an even hoop at " + t + ": " + dim + " to " + bright);
                }
            }
            Check.True(arches > 20 && standing > 20, kind + ": " + arches + " bands in arches, " + standing + " in walls and pillars");
        }
    }

    // A pillar thins out all the way up: with its full light up to where it bends over it was a club.
    public static void APillarThinsOutTowardsItsTop()
    {
        foreach (string kind in new[] { "orange", "red", "supergiant" })
        {
            double low = 0, high = 0;
            for (double t = 1; t < 400; t += 7.3)
            {
                RecordingMesh gas = Draw(GlowStyles.For(kind, "PHA_R3"), t)[2];
                foreach (List<int> r in GasLines.Of(gas).FindAll(l => l.Count == 22))
                    for (int i = 0; i < r.Count; i++)
                    {
                        double q = i / 21.0, light = gas.Colours[r[i]].a * GasLines.Half(gas, r[i]);
                        if (q > 0.25 && q < 0.45) low += light;
                        else if (q > 0.80 && q < 0.92) high += light;
                    }
            }
            Check.True(low > 0 && high < 0.07 * low, kind + "'s pillars have " + high / low + " of the light near their tops that they have low down");
        }
    }

    // Wherever it is seen from, a prominence has its foot on the star: just under its skin, which on one that spins fast is
    // farther out at its waist than at its poles. Only the star shader draws it so: without it the ball is round, and gas standing on
    // the wide waist hung in the air.
    public static void ProminencesStandOnTheStar()
    {
        foreach (string kind in new[] { "orange", "blue" })
            foreach (bool round in new[] { false, true })
            foreach (double away in new[] { 1.5, 3, 12 })
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_K2");
                Vec3d centre = new Vec3d(0, 0, away * Radius);
                int found = 0;
                for (double t = 1; t < 60; t += 7.3)
                {
                    RecordingMesh gas = new RecordingMesh();
                    SkyCorona.Draw(new RecordingMesh(), new RecordingMesh(), gas, centre, Right, Up, Pole, Radius, s, Tint, t, 1f, round);
                    foreach (List<int> r in GasLines.Of(gas))
                    {
                        Vec3d foot = ((gas.Positions[r[0]] + gas.Positions[r[0] + 1]) * 0.5 - centre) * (1 / Radius);
                        double up = Vec3d.Dot(foot.Normalized, Pole), skin = round ? 1 : 1 + s.Flat * (1 - up * up);
                        Check.True(foot.Length > 0.965 * skin && foot.Length < 1.012 * skin, "from " + away + " radii a foot of a " + kind + " star's gas stands at " + foot.Length + ", its skin at " + skin);
                        found++;
                    }
                }
                Check.True(found > 20, kind + " has prominences: " + found);
            }
    }

    // wound far enough round, a wind's streamers close into rings: a fingerprint, not a spiral
    public static void AWindSpiralsWithoutClosingIntoRings()
    {
        foreach (string kind in Kinds)
            for (int n = 0; n < 6; n++)
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_" + n);
                Check.True(Math.Abs(s.Twist) * 1.8 < 0.5, kind + " lags " + s.Twist + " turns: more than half on its outer sheet");
            }
        Check.True(Math.Abs(GlowStyles.For("wolf", "PHA_D4").Twist) > 2 * Math.Abs(GlowStyles.For("blue", "PHA_D4").Twist),
                   "Wolf-Rayet is still the one with the spiral");
    }

    // the textures that slide round and out of a corona must meet themselves
    public static void CoronaTexturesTileBothWays()
    {
        for (int i = 0; i < 32; i++)
        {
            float t = (i + 0.5f) / 32;
            Check.Near(SkyTextures.Rays(t, 0.0001f), SkyTextures.Rays(t, 0.9999f), 0.06);
            Check.Near(SkyTextures.Rays(0.0001f, t), SkyTextures.Rays(0.9999f, t), 0.06);
            Check.Near(SkyTextures.Wisp(t, 0.0001f), SkyTextures.Wisp(t, 0.9999f), 0.06);
            Check.Near(SkyTextures.Wisp(0.0001f, t), SkyTextures.Wisp(0.9999f, t), 0.06);
        }
    }
}

public static class LensFlareTests
{
    const double Depth = 6e5;
    static readonly Rgba Tint = new Rgba(0.6f, 0.8f, 1f, 1f);

    static FlareView View()
    {
        return new FlareView
        {
            Forward = new Vec3d(0, 0, 1), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0),
            TanHalfHeight = Math.Tan(30 * Math.PI / 180), Aspect = 16.0 / 9
        };
    }

    static FlareLayers Layers(out RecordingMesh[] m)
    {
        m = new RecordingMesh[5];
        for (int i = 0; i < 5; i++) m[i] = new RecordingMesh();
        return new FlareLayers { Glow = m[0], Needle = m[1], Hex = m[2], Disc = m[3], Ring = m[4] };
    }

    static RecordingMesh[] Draw(Vec3d star, float strength, double seconds = 2, string kind = "hot")
    {
        RecordingMesh[] m;
        SkyFlare.Draw(Layers(out m), View(), star, GlowStyles.For(kind, "PHA_D1"), Tint, seconds, strength, Depth);
        return m;
    }

    static int Quads(RecordingMesh[] m)
    {
        int n = 0;
        foreach (RecordingMesh one in m) n += one.Quads.Count;
        return n;
    }

    public static void NoFlareForAStarBehindOffScreenOrTooFaint()
    {
        Check.True(Quads(Draw(new Vec3d(0, 0, -1e12), 1f)) == 0, "behind the camera");
        Check.True(Quads(Draw(new Vec3d(1e12, 0, 1e11), 1f)) == 0, "far off to the side");
        Check.True(Quads(Draw(new Vec3d(0, 0, 1e12), 0f)) == 0, "no strength");
        Check.True(Quads(Draw(new Vec3d(1e11, 5e10, 1e12), 1f)) > 5, "on screen");
    }

    public static void TheFlareSitsJustInFrontOfTheCamera()
    {
        foreach (RecordingMesh m in Draw(new Vec3d(2e11, 1e11, 1e12), 1f))
            foreach (Vec3d p in m.Positions)
            {
                Check.True(!p.IsBad, "number");
                Check.Near(Vec3d.Dot(p, new Vec3d(0, 0, 1)), Depth, Depth * 1e-6);    // one flat plane, square to the view
            }
    }

    // the images of the aperture lie on the line from the star through the middle of the picture
    public static void GhostsLieOnTheLineThroughTheMiddle()
    {
        RecordingMesh[] m = Draw(new Vec3d(3e11, 1.5e11, 1e12), 1f);
        int ghosts = 0;
        foreach (RecordingMesh mesh in new[] { m[2], m[3] })
            foreach (int[] q in mesh.Quads)
            {
                Vec3d c = (mesh.Positions[q[0]] + mesh.Positions[q[3]]) * 0.5;
                ghosts++;
                Check.Near((c.x * 0.15 - c.y * 0.3) / Depth, 0, 1e-6);                // on the line y = x/2
            }
        Check.True(ghosts >= 2, "ghosts " + ghosts);
    }

    public static void AFlareShimmers()
    {
        RecordingMesh[] a = Draw(new Vec3d(2e11, 1e11, 1e12), 1f, 1), b = Draw(new Vec3d(2e11, 1e11, 1e12), 1f, 4);
        double change = 0;
        for (int k = 0; k < 5; k++)
            for (int i = 0; i < Math.Min(a[k].Positions.Count, b[k].Positions.Count); i++)
                change += (a[k].Positions[i] - b[k].Positions[i]).Length / Depth + Math.Abs(a[k].Colours[i].a - b[k].Colours[i].a);
        Check.True(change > 0.01, "moves, " + change);
    }

    public static void OnlyStarsThatDazzleFlare()
    {
        double au = 1.36e10 * Math.Sqrt(500000);                                   // a hot giant's mild distance
        Check.True(SkyFlare.Strength(500000, au, 8e8) > 0.8, "dazzling close by");
        Check.Near(SkyFlare.Strength(500000, 3e18, 8e8), 0, 1e-9);                 // from Kerbin: none
        Check.True(SkyFlare.Strength(500000, au, 8e8) > SkyFlare.Strength(500000, 20 * au, 8e8), "fades with distance");
        Check.True(SkyFlare.Strength(500000, 1e9, 8e8) < 0.4, "a star that fills the view is a surface, not a point");
        Check.Near(SkyFlare.Strength(0, 1e12, 8e8), 0, 1e-9);
    }

    // at full strength a bright ring round a small star reads as a targeting reticle
    public static void TheRainbowRingIsOnlyAHint()
    {
        foreach (string kind in new[] { "hot", "variable", "magnetar", "dwarf", "dust" })
            for (double t = 0; t < 20; t += 1.7)
            {
                RecordingMesh ring = Draw(new Vec3d(0, 0, 1e12), 1f, t, kind)[4];
                Check.True(ring.Quads.Count == 3, kind + " has its ring");
                foreach (Rgba c in ring.Colours) Check.True(c.a <= 0.1f && c.a > 0.01f, kind + " ring " + c.a);
            }
    }

    // spikes, a streak and a ring belong to a point of light: across a star whose face you can see they are scratches
    public static void AStarWhoseFaceShowsHasNoStarburstAcrossIt()
    {
        Vec3d star = new Vec3d(0, 0, 1e12);
        double half = Math.Tan(30 * Math.PI / 180) * 1e12;           // half a screen height, at that distance
        RecordingMesh[] far = new RecordingMesh[0], near;
        SkyFlare.Draw(Layers(out far), View(), star, GlowStyles.For("hot", "PHA_D1"), Tint, 2, 1f, Depth, 0.01 * half);
        SkyFlare.Draw(Layers(out near), View(), star, GlowStyles.For("hot", "PHA_D1"), Tint, 2, 1f, Depth, 0.35 * half);
        Check.True(far[1].Quads.Count > 2 && far[4].Quads.Count == 3, "a point has rays and a ring");
        Check.True(near[1].Quads.Count == 0, "none of them is left: " + near[1].Quads.Count);
        Check.True(near[4].Quads.Count == 0, "no ring");
        Check.True(near[0].Quads.Count > 0, "but it still glows");
    }

    public static void APlanetInTheWayPutsTheFlareOut()
    {
        Check.Near(SkyFlare.Uncovered(0.0, 0.2, 0.001), 0, 1e-9);                  // dead behind
        Check.Near(SkyFlare.Uncovered(0.4, 0.2, 0.001), 1, 1e-9);                  // clear of it
        double edge = SkyFlare.Uncovered(0.2, 0.2, 0.01);
        Check.True(edge > 0.3 && edge < 0.7, "half behind the edge: " + edge);
        Check.True(SkyFlare.Uncovered(0.0, 0.00001, 0.01) > 0.99, "a speck cannot hide a star");
        Check.Near(SkyFlare.Uncovered(1.0, 0, 0.01), 1, 1e-9);
    }

    public static void OnlyFlaresThatCouldShowAreLookedPastEveryBody()
    {
        // brightest first with nothing in the way: the second is hidden and the third half hidden
        double[] open = { 0.9, 0.8, 0.7, 0.5, 0.4, 0.1, 0.05 };
        double[] past = { 1.0, 0.0, 0.5, 1.0, 1.0, 1.0, 1.0 };
        List<int> asked = new List<int>();
        int[] which = new int[3];
        double[] strengths = new double[3];
        int shown = SkyFlare.Brightest(open, i => { asked.Add(i); return past[i]; }, 0.02, which, strengths);
        Check.True(shown == 3, "shown " + shown);
        Check.True(which[0] == 0 && which[1] == 3 && which[2] == 4, "which " + which[0] + which[1] + which[2]);
        Check.Near(strengths[2], 0.4, 1e-12);
        Check.True(asked.Count == 5, "looked past everything " + asked.Count + " times");       // never for 0.1 and 0.05
        // one that is all but hidden is not drawn
        Check.True(SkyFlare.Brightest(new double[] { 0.5 }, i => 0.01, 0.02, which, strengths) == 0, "drew a hidden flare");
    }
}
