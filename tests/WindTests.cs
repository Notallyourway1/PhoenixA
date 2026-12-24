using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// The wind every star blows: outwards, round the star, wound up by its turning, hidden where the star hides it.
public static class WindShapeTests
{
    const double Radius = 5e8;
    static readonly Vec3d Centre = new Vec3d(0, 0, 2e10), Pole = new Vec3d(0.2, 1, -0.1).Normalized, Meridian = new Vec3d(1, 0, 0);
    static readonly Rgba Tint = new Rgba(1f, 0.8f, 0.5f, 1f);
    static readonly string[] Windy = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "magnetar", "dwarf" };

    // the soft mesh (the streams' lines, the streaks, the eruptions) and the clouds
    static RecordingMesh[] Draw(GlowStyle s, double seconds, float strength = 1f)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh() };
        SkyWind.Draw(m[0], m[1], Centre, Pole, Meridian, Radius, s, Tint, seconds, strength);
        return m;
    }

    // only its streaks: no eruption throws anything among them, and the streams' lines are left out
    static RecordingMesh Streaks(GlowStyle s, double seconds)
    {
        s.Eruptions = 0;
        return GasLines.Part(Draw(s, seconds)[0], false);
    }

    public static void EveryStarBlowsAWindThatStaysWithinItsReach()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            Check.True(s.Wind > 0 && s.WindReach > 2 && s.WindSpeed > 0 && s.WindCount > 50, kind + " has a wind");
            for (double t = 0; t < 120; t += 7.3)
            {
                RecordingMesh[] m = Draw(s, t);
                Check.True(GasLines.Part(m[0], false).Quads.Count > 20, kind + " draws streaks at " + t);
                foreach (RecordingMesh mesh in m)
                    for (int i = 0; i < mesh.Positions.Count; i++)
                    {
                        Vec3d p = mesh.Positions[i];
                        Rgba c = mesh.Colours[i];
                        double out_ = (p - Centre).Length / Radius;
                        Check.True(!p.IsBad && c.a >= 0 && c.a <= 1, kind + " vertex is sound");
                        Check.True(out_ <= s.WindReach * 1.35 + 1, kind + " reaches " + out_ + " radii, allowed " + s.WindReach);
                    }
            }
        }
    }

    public static void HolesAndDustCloudsBlowNone()
    {
        foreach (string kind in new[] { "hole", "dust" })
            foreach (RecordingMesh m in Draw(GlowStyles.For(kind, "PHA_X1"), 9))
                Check.True(m.Quads.Count == 0, kind + " has no wind");
        foreach (RecordingMesh m in Draw(GlowStyles.For("yellow", "PHA_G1"), 9, 0f))
            Check.True(m.Quads.Count == 0, "no strength, nothing drawn");
    }

    // the streaks are four vertices each, tail first: the head must be the farther of the two from the star
    public static void StreaksPointOutwards()
    {
        RecordingMesh m = Streaks(GlowStyles.For("yellow", "PHA_G1"), 33);
        Check.True(m.Positions.Count > 100, "streaks: " + m.Positions.Count / 4);
        for (int i = 0; i + 3 < m.Positions.Count; i += 4)
        {
            double tail = ((m.Positions[i] + m.Positions[i + 1]) * 0.5 - Centre).Length;
            double head = ((m.Positions[i + 2] + m.Positions[i + 3]) * 0.5 - Centre).Length;
            Check.True(head > tail, "streak " + i / 4 + " runs outwards");
        }
    }

    // how many there were when it looked like a shower
    static int Showered(string kind)
    {
        switch (kind)
        {
            case "hot": return 420;
            case "blue": return 330;
            case "wolf": return 560;
            case "variable": return 400;
            case "yellow": case "supergiant": return 280;
            case "magnetar": return 380;
            case "dwarf": return 150;
            default: return 220;
        }
    }

    // each of its streams is a broad faint veil with fine threads in it: not a pipe, and no comb of threads alone
    public static void ItsStreamsAreVeilsWithFineThreadsInThem()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.Eruptions = 0;
            int broad = 0, fine = 0;
            for (double t = 5; t < 60; t += 11)
            {
                RecordingMesh m = Draw(s, t)[0];
                foreach (System.Collections.Generic.List<int> run in GasLines.Of(m))
                {
                    int most = run[0];
                    foreach (int i in run) if (m.Colours[i].a > m.Colours[most].a) most = i;
                    double half = GasLines.Half(m, most) / Radius, high = (GasLines.Middle(m, most) - Centre).Length / Radius;
                    if (half > 0.05 * high) broad++;
                    else if (half < 0.035 * high) fine++;
                }
            }
            Check.True(broad >= 5 * s.WindStreams / 2 && fine > 2 * broad, kind + "'s " + s.WindStreams + " streams have " + broad + " veils and " + fine + " threads in five pictures");
        }
    }

    // hundreds of short bright streaks were a shower of needles: they are fewer, longer and softer
    // Seen from above a stream is a smooth spiral, on every star of the pack. A magnetar's goes round nearly twice, and laid with as few points as the
    // others' it was a chain of straight pieces.
    public static void NoStreamIsAChainOfStraightPieces()
    {
        string file = Path.Combine(Path.Combine(Path.Combine(TestPaths.Root, "GameData"), Path.Combine("PhoenixA", "Configs")), "Stars.cfg");
        int stars = 0;
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(file), "Stars.cfg").Nodes)
        {
            if (n.Name != "PHOENIX_STAR" || n.Value("corona") == null) continue;
            GlowStyle s = GlowStyles.For(n.Value("corona"), n.Value("body"));
            if (!(s.Wind > 0)) continue;
            s.Eruptions = 0;
            stars++;
            double most = 0;
            for (double t = 3; t < 30; t += 5)
            {
                Vec3d centre = Pole * (-3 * s.WindReach * Radius);
                RecordingMesh m = new RecordingMesh();
                SkyWind.Draw(m, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                foreach (List<int> line in GasLines.Of(m))
                    for (int i = 1; i + 1 < line.Count; i++)
                    {
                        if (Math.Min(m.Colours[line[i]].a, Math.Min(m.Colours[line[i - 1]].a, m.Colours[line[i + 1]].a)) < 0.01f) continue;
                        most = Math.Max(most, RecordingMesh.Angle(GasLines.Middle(m, line[i]) - GasLines.Middle(m, line[i - 1]), GasLines.Middle(m, line[i + 1]) - GasLines.Middle(m, line[i])));
                    }
            }
            Check.True(most < 7.5 * Math.PI / 180, n.Value("body") + "'s wind turns by " + most * 180 / Math.PI + " degrees from one piece to the next");
        }
        Check.True(stars > 20, "stars with a wind: " + stars);
    }

    public static void TheWindIsAFewLongSoftStreaks()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh m = Streaks(s, 33);
            int count = m.Positions.Count / 4;
            double length = 0;
            float bright = 0;
            for (int i = 0; i + 3 < m.Positions.Count; i += 4)
            {
                length += (m.Positions[i + 2] - m.Positions[i]).Length / Radius / count;
                bright = Math.Max(bright, m.Colours[i + 2].a);
            }
            Check.True(count > 20 && count < 0.42 * Showered(kind), kind + ": " + count + " streaks, where there were " + Showered(kind));
            Check.True(length > 0.6 + 0.02 * s.WindReach, kind + " streaks are " + length + " radii long");
            Check.True(bright < 0.35f, kind + " streaks are up to " + bright + " bright");
        }
    }

    public static void TheWindMovesWithTime()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh a = Streaks(s, 10), b = Streaks(s, 10.5);
            double change = 0;
            for (int i = 0; i < Math.Min(a.Positions.Count, b.Positions.Count); i++) change += (a.Positions[i] - b.Positions[i]).Length / Radius;
            Check.True(change > 1, kind + " moves, change " + change);
        }
    }

    // (What is broad has its middle behind the star's edge while its glow still stands beside it: it goes out on the way in, and the ball hides the rest.
    // Seen at a slant it is drawn as little as 0.3 as broad as it is. A magnetar's streams sweep past so fast that they take the whole of its little face
    // for that.)
    public static void NothingShinesThroughTheStar()
    {
        int hidden = 0;
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.Eruptions = 0;                                                             // (EruptionKindTests looks at those)
            for (double t = 21; t < 60; t += 7)
            {
                RecordingMesh m = Draw(s, t)[0];
                for (int i = 0; i + 1 < m.Positions.Count; i += 2)
                {
                    Vec3d end = (m.Positions[i] + m.Positions[i + 1]) * 0.5;                 // of the streak: it has two points a side
                    double aside = Vec3d.Cross(Centre, end).Length / end.Length / Radius;    // how far from the star's middle it is seen
                    double broad = GasLines.Half(m, i) * Centre.Length / end.Length / Radius;
                    if (end.Length < Centre.Length || aside > 0.84 || aside > 1 - 0.8 * broad / 0.3 || kind == "magnetar" && aside > 0.19) continue;
                    hidden++;
                    Check.True(!(m.Colours[i].a > 0), kind + " streak shines from behind, " + aside + " radii aside, " + broad + " broad");
                }
            }
        }
        Check.True(hidden > 500, "only " + hidden + " points are behind their star");
    }

    // What goes behind the star, or comes round in front of its face, fades: switched off from one frame to the next
    // it would blink.
    public static void LightGoesBehindTheStarWithoutABlink()
    {
        foreach (double away in new[] { 2.5, 9, 400 })
            foreach (double out_ in new[] { 1.004, 1.05, 1.5, 2.2 })
            {
                Vec3d centre = new Vec3d(0, 0, away * Radius);
                double last = -1;
                for (double a = 0; a <= Math.PI; a += 0.0002)
                {
                    // from between the camera and the star round to the far side
                    Vec3d at = centre + new Vec3d(Math.Sin(a), 0, -Math.Cos(a)) * (out_ * Radius);
                    double shows = SkyWind.Shows(at, centre, Radius, 0.15);
                    if (last >= 0) Check.True(Math.Abs(shows - last) < 0.03, out_ + " radii out, from " + away + ", steps by " + (shows - last) + " at " + a);
                    last = shows;
                }
                Check.True(Math.Abs(SkyWind.Shows(centre - new Vec3d(0, 0, out_ * Radius), centre, Radius, 0.15) - 0.15) < 1e-9, "dimmed across the face");
                Check.True(Math.Abs(last) < 1e-9, "none from behind");
                double lean = Math.Asin(out_ / away);               // a line of sight that passes this far from the star's middle
                Vec3d beside = new Vec3d(Math.Sin(lean), 0, Math.Cos(lean)) * (centre.Length * Math.Cos(lean));
                Check.True(Math.Abs(SkyWind.Shows(beside, centre, Radius, 0.15) - 1) < 1e-9, "all of it beside the star");
            }
    }

    // In steps as fine as these even the fastest wind changes little; what is switched off still goes at once. And no stream leaps: they go round with
    // the wind, the faster the farther out.
    public static void TheWindsBandsNeverBlink()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.WindCount = 0;                                        // only the bands: no streaks, no thrown-off clouds
            s.Eruptions = 0;
            double near = (0.001 + 1.1 * Math.Abs(s.WindWinding) * s.WindSpeed * s.WindReach / 400) * Radius;
            // (a magnetar's go round fast and reach far: from farther off they cross the star's edge in no time)
            foreach (double away in new[] { 2.5, kind == "magnetar" ? 40 : 9 })
            {
                Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (away * Radius);
                RecordingMesh was = null;
                for (double t = 50; t < 54; t += 1.0 / 400)
                {
                    RecordingMesh bands = new RecordingMesh();
                    SkyWind.Draw(bands, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                    string wrong = was == null ? null : GasLines.Blinks(was, bands, near, 0.035);
                    if (wrong != null) Check.True(false, kind + "'s streams from " + away + " at " + t + ": " + wrong);
                    was = bands;
                }
            }
        }
    }

    // The clumps that ride out along a stream are longer than the way between two of its points, and take several pictures to go by one: or they slip through
    // between the points, and all of the stream flickers. A magnetar's wind is ten times as quick as any other, and reaches ten times as far.
    public static void TheWindsClumpsGoByWithoutAFlicker()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.WindCount = 0;
            s.Eruptions = 0;
            Vec3d centre = Pole * (-2 * s.WindReach * Radius);      // from above, where the star hides none of it
            double light = 0, between = 0, along = 0;
            int pairs = 0;
            List<List<int>> last = null;
            RecordingMesh was = null;
            for (int i = 0; i <= 240; i++)
            {
                RecordingMesh now = new RecordingMesh();
                SkyWind.Draw(now, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, 50 + i / 60.0, 1f);
                List<List<int>> lines = GasLines.Of(now);
                if (last != null && last.Count == lines.Count)      // (a line may have gone dark all over: then which is which is not known)
                {
                    pairs++;
                    for (int k = 0; k < lines.Count; k++)
                        for (int j = 0; j < lines[k].Count; j++)
                        {
                            float here = now.Colours[lines[k][j]].a;
                            light += here;
                            between += Math.Abs(here - was.Colours[last[k][j]].a);
                            if (j > 0) along += Math.Abs(here - now.Colours[lines[k][j - 1]].a);
                        }
                }
                last = lines;
                was = now;
            }
            Check.True(pairs > 200 && light > 0, kind + ": only " + pairs + " pairs of pictures to compare");
            Check.True(between < 0.08 * light, kind + ": " + (100 * between / light).ToString("0.0") + " % of a stream's light is elsewhere in the next picture");
            Check.True(along < 0.50 * light, kind + ": from one point to the next " + (100 * along / light).ToString("0.0") + " % of a stream's light comes or goes");
        }
    }

    // A streak the camera is in the way of is left out, or it would lie across the whole view: but only once it has
    // faded, or it goes out like a lamp.
    public static void StreaksFadeBeforeTheyPassTheCamera()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            foreach (double away in new[] { 2.5, 5 })
            {
                Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (away * Radius);
                for (double t = 50; t < 70; t += 0.11)
                {
                    RecordingMesh m = new RecordingMesh();
                    SkyWind.Draw(m, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                    m = GasLines.Part(m, false);
                    foreach (int[] q in m.Quads)
                    {
                        Vec3d tail = (m.Positions[q[0]] + m.Positions[q[1]]) * 0.5, head = (m.Positions[q[2]] + m.Positions[q[3]]) * 0.5;
                        if ((head - tail).Length > 0.43 * head.Length)
                            Check.True(m.Colours[q[0]].a < 0.03 && m.Colours[q[2]].a < 0.03, kind + " streak about to be left out still shines " + m.Colours[q[2]].a);
                    }
                }
            }
        }
    }

    public static void EruptionsComeAndGo()
    {
        GlowStyle s = GlowStyles.For("ember", "PHA_M2");
        Check.True(s.Eruptions > 0, "red dwarfs erupt");
        int with = 0, without = 0;
        for (double t = 100; t < 400; t += 1.7)
        {
            // the streams are always there: an eruption is many more lines than those
            if (GasLines.Of(Draw(s, t)[0]).Count > s.WindStreams * (1 + SkyWind.BandThreads) + 5) with++;
            else without++;
        }
        Check.True(with > 10, "eruptions seen " + with + " times");
        Check.True(without > 10, "and quiet spells between them " + without);
    }

    public static void TheSpiralTurnsTheWayTheStarDoes()
    {
        foreach (string name in new[] { "PHA_G1", "PHA_A1", "PHA_K1", "PHA_M2", "PHA_R2" })
        {
            GlowStyle s = GlowStyles.For("yellow", name);
            Check.True(s.WindWinding < 0, name + " winds the way its face turns: backwards about its pole");
            Check.True(s.WindStreams >= 3 && s.WindStreams <= 5, name + " has a few streams");
        }
        // a magnetar has no face to go by: its wind keeps step with its field, which goes forwards
        Check.True(GlowStyles.For("magnetar", "PHA_P1").WindWinding > 0, "a magnetar's wind turns with its field");
    }
}
