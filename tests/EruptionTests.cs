using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// What a star throws off: a rope of threads with its feet on the star and a bright front ahead of it, from any side.
public static class EruptionTests
{
    const double Radius = 5e8;
    static readonly Vec3d Pole = new Vec3d(0.2, 1, -0.1).Normalized, Meridian = new Vec3d(1, 0, 0);
    static readonly Rgba Tint = new Rgba(1f, 0.8f, 0.5f, 1f);
    static readonly string[] Erupting = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant" };

    // every soft line of the wind: the streams first, then each eruption's
    static RecordingMesh Lines(GlowStyle s, Vec3d centre, double seconds)
    {
        RecordingMesh soft = new RecordingMesh();
        SkyWind.Draw(soft, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, seconds, 1f);
        return GasLines.Part(soft, true);
    }

    // a rope by itself, so much of the way through its life, with the front ahead of it
    static RecordingMesh Rope(GlowStyle s, int seed, double life, Vec3d centre)
    {
        Eruption e = SkyEruptions.Make(s, SkyEruptions.Rope, seed);
        e.Arcade = false;                                       // before anything is left standing on its feet
        RecordingMesh soft = new RecordingMesh();
        SkyEruptions.Draw(soft, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, SkyEruptions.At(e, life), 1);
        return GasLines.Part(soft, true);
    }

    // Its own lines, or those of the front. (Told apart by how many points they have: what does not shine anywhere is not laid, so there may be fewer than it has.)
    static List<List<int>> Of(RecordingMesh rope, bool front) { return GasLines.Of(rope).FindAll(line => (line.Count == SkyWind.FrontPoints) == front); }

    static readonly double[] Young = { 0.08, 0.2, 0.35, 0.55 };

    // the star seen from the side of a rope of this seed
    static Vec3d Beside(GlowStyle s, int seed)
    {
        Eruption e = SkyEruptions.Make(s, SkyEruptions.Rope, seed);
        Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude);
        return Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized * (8 * Radius);
    }

    public static void AnEruptionKeepsItsFeetOnTheStar()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            for (int seed = 1; seed < 4; seed++)
                foreach (double life in Young)
                {
                    Vec3d centre = Beside(s, seed);
                    RecordingMesh m = Rope(s, seed, life, centre);
                    List<List<int>> lines = Of(m, false);
                    Check.True(lines.Count > 6, kind + ": a rope of " + lines.Count + " lines");
                    for (int k = 0; k < lines.Count; k++)
                    {
                        double one = (GasLines.Middle(m, lines[k][0]) - centre).Length / Radius, two = (GasLines.Middle(m, lines[k][lines[k].Count - 1]) - centre).Length / Radius;
                        Check.True(one > 0.94 && one < 1.03 && two > 0.94 && two < 1.03, kind + " thread " + k + " starts at " + one + " and ends at " + two + " radii");
                    }
                }
        }
    }

    // Threads that end at full light on the face stand there like a cut cable: they thin out and dim towards their feet
    public static void ARopesFeetMeltIntoTheStar()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double feet = 0, most = 0, foot = 0, shoulder = 0;
            for (int seed = 1; seed < 4; seed++)
                foreach (double life in Young)
                {
                    RecordingMesh m = Rope(s, seed, life, Beside(s, seed));
                    foreach (List<int> line in Of(m, false))
                    {
                        int from = line[0], to = line[line.Count - 1];
                        double wide = 0;
                        foreach (int i in line) wide = Math.Max(wide, GasLines.Half(m, i));
                        most += GasLines.Most(m, line);
                        shoulder += wide;
                        feet += Math.Max(m.Colours[from].a, m.Colours[to].a);
                        foot += Math.Max(GasLines.Half(m, from), GasLines.Half(m, to));
                    }
                }
            Check.True(most > 0 && feet < 0.2 * most, kind + "'s rope ends at " + feet / most + " of its light");
            Check.True(foot < 0.6 * shoulder, kind + "'s rope is " + foot / shoulder + " as wide at its feet as at its widest");
        }
    }

    // Its legs thin out as the whole of it leaves: far out it is a bright top on two faint legs, not a cable that is paid out behind it.
    public static void ARopesLegsThinOutAsItLeaves()
    {
        foreach (string kind in new[] { "yellow", "blue", "ember" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double[] share = new double[2];
            for (int late = 0; late < 2; late++)
            {
                double legs = 0, top = 0;
                int low = 0, high = 0;
                for (int seed = 1; seed < 7; seed++)
                {
                    Vec3d centre = Beside(s, seed);
                    RecordingMesh m = Rope(s, seed, late == 1 ? 0.6 : 0.1, centre);
                    List<List<int>> lines = Of(m, false);
                    double most = Farthest(m, lines, centre) - 1;
                    foreach (List<int> line in lines)
                        foreach (int i in line)
                        {
                            double risen = ((GasLines.Middle(m, i) - centre).Length / Radius - 1) / most;
                            if (risen > 0.15 && risen < 0.4) { legs += m.Colours[i].a; low++; }
                            else if (risen > 0.75) { top += m.Colours[i].a; high++; }
                        }
                }
                Check.True(low > 100 && high > 100, kind + "'s ropes have " + low + " points in their legs, " + high + " in their tops");
                share[late] = legs / low / (top / high);
            }
            Check.True(share[1] < 0.8 * share[0], kind + "'s rope has legs " + share[0] + " as bright as its top at first, " + share[1] + " far out");
        }
    }

    static double Farthest(RecordingMesh m, List<List<int>> lines, Vec3d centre)
    {
        double far = 0;
        foreach (List<int> line in lines)
            foreach (int i in line) far = Math.Max(far, (GasLines.Middle(m, i) - centre).Length / Radius);
        return far;
    }

    public static void TheFrontGoesAheadOfTheRope()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            for (int seed = 1; seed < 4; seed++)
                foreach (double life in Young)
                {
                    Vec3d centre = Beside(s, seed);
                    RecordingMesh m = Rope(s, seed, life, centre);
                    double rope = Farthest(m, Of(m, false), centre), front = Farthest(m, Of(m, true), centre);
                    Check.True(front > rope, kind + " front " + front + " radii out, rope " + rope);
                }
        }
    }

    // The front is one round arch with no dent in it: from the farthest point of each of its arcs it comes down on both sides.
    public static void TheFrontHasNoDents()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            for (int seed = 1; seed < 4; seed++)
                foreach (double life in Young)
                {
                    Vec3d centre = Beside(s, seed);
                    RecordingMesh m = Rope(s, seed, life, centre);
                    List<List<int>> lines = Of(m, true);
                    Check.True(lines.Count > SkyWind.Arcs / 2, kind + "'s front " + seed + " at " + life + " has " + lines.Count + " arcs");
                    for (int k = 0; k < lines.Count; k++)
                    {
                        List<double> high = lines[k].ConvertAll(i => (GasLines.Middle(m, i) - centre).Length / Radius);
                        int top = 0;
                        for (int i = 1; i < high.Count; i++) if (high[i] > high[top]) top = i;
                        for (int i = 1; i < high.Count; i++)
                        {
                            double rises = i <= top ? high[i - 1] - high[i] : high[i] - high[i - 1];
                            Check.True(rises < 0.002 * high[top], kind + "'s front " + seed + " at " + life + " has a dent in arc " + k + ": " + rises + " at point " + i);
                        }
                    }
                }
        }
    }

    // Pointed along the line of sight, the front's arcs would all cross in one spot, as bare lines.
    public static void AnEruptionSeenEndOnLeavesNoBareLines()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            for (int seed = 1; seed < 4; seed++)
                foreach (double life in Young)
                {
                    Eruption e = SkyEruptions.Make(s, SkyEruptions.Rope, seed);
                    Vec3d way = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude);
                    float beside = Front(Rope(s, seed, life, Beside(s, seed)));
                    Check.True(beside > (life < 0.5 ? 0.1f : 0.01f), kind + " front seen from the side is " + beside + " bright");
                    foreach (double away in new[] { -20.0, 20 })
                    {
                        float end = Front(Rope(s, seed, life, way * (away * Radius)));
                        Check.True(end < 0.004, kind + " front seen end on is " + end + " bright");
                    }
                }
        }
    }

    static float Front(RecordingMesh rope)
    {
        float most = 0;
        foreach (List<int> arc in Of(rope, true)) most = Math.Max(most, GasLines.Most(rope, arc));
        return most;
    }

    // A band whose line comes straight at the camera turns over on itself there: a hard-edged bow tie.
    public static void NoBandOfLightFoldsOver()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.WindCount = 0;
            foreach (double away in new[] { 4.0, 8, 20 })
                for (double t = 5; t < 120; t += 3.7)
                {
                    RecordingMesh m = Lines(s, new Vec3d(-0.1, 0.05, 1).Normalized * (away * Radius), t);
                    foreach (int[] q in m.Quads)
                    {
                        if (Math.Max(m.Colours[q[0]].a, m.Colours[q[2]].a) < 0.02f) continue;
                        Vec3d view = ((m.Positions[q[0]] + m.Positions[q[3]]) * 0.5).Normalized;
                        Vec3d a = m.Positions[q[1]] - m.Positions[q[0]], b = m.Positions[q[3]] - m.Positions[q[2]];
                        a = a - view * Vec3d.Dot(a, view);
                        b = b - view * Vec3d.Dot(b, view);
                        double turn = Vec3d.Dot(a.Normalized, b.Normalized);
                        Check.True(turn > 0.3, kind + " band folds over, from " + away + " radii at " + t + ": " + turn);
                    }
                }
        }
    }

    // One leaves, a row of low loops comes up where it stood, and it is gone: nothing of that happens at once. Each kind of star has its own mix of them.
    public static void EruptionsNeverBlink()
    {
        Eruption[] now = new Eruption[SkyEruptions.Lanes];
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double begins = 60;
            while (begins < 5000 && SkyEruptions.Under(s, begins, now) > 0) begins += 0.05;           // (none that is under way already)
            while (begins < 5000 && SkyEruptions.Under(s, begins, now) == 0) begins += 0.01;
            Check.True(begins < 5000, kind + " never erupts");
            Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(now[0].Latitude, now[0].Longitude), centre = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized * (9 * Radius);
            double lasts = now[0].Duration, brightest = 0;
            foreach (double moment in new[] { begins, begins + 0.62 * lasts, begins + lasts })
            {
                RecordingMesh was = null, clouds = null;
                for (double t = moment - 0.5; t < moment + 1.5; t += 1.0 / 200)
                {
                    RecordingMesh soft = new RecordingMesh(), puffs = new RecordingMesh();
                    SkyEruptions.Draw(soft, puffs, new SkyWind.Frame(Pole, Meridian), centre, Radius, s, Tint, t, 1);
                    // nothing goes faster than seven radii a second (a hot giant's jet shoots up at six)
                    string wrong = was == null ? null : GasLines.Blinks(was, soft, 0.035 * Radius, 0.06) ?? GasLines.Blinks(clouds, puffs, 0.035 * Radius, 0.06);
                    if (wrong != null) Check.True(false, kind + " at " + t + ": " + wrong);
                    foreach (Rgba c in soft.Colours) brightest = Math.Max(brightest, c.a);
                    was = soft;
                    clouds = puffs;
                }
            }
            Check.True(brightest > 0.05, kind + ": nothing to be seen of it, " + brightest);
        }
    }

    // a loop of gas is many threads of their own heights, not one bent wire
    public static void AProminenceIsManyThreads()
    {
        foreach (string kind in new[] { "orange", "red", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_R3");
            Vec3d centre = new Vec3d(0, 0, 9 * Radius);
            int most = 0;
            for (double t = 1; t < 60; t += 7.3)
            {
                RecordingMesh loops = new RecordingMesh();
                SkyCorona.Draw(new RecordingMesh(), new RecordingMesh(), loops, centre, new Vec3d(1, 0, 0), new Vec3d(0, 1, 0), new Vec3d(0.25, 1, -0.3), Radius, s, Tint, t, 1f);
                // a thread ends where the next one is not joined to it
                List<int> tops = new List<int>();
                double top = 0;
                int last = -1;
                loops = GasLines.Part(loops, true);
                foreach (int[] q in loops.Quads)
                {
                    if (q[0] != last && last >= 0) { tops.Add((int)(top * 200)); top = 0; }
                    last = q[2];
                    top = Math.Max(top, (GasLines.Middle(loops, q[2]) - centre).Length / Radius - 1);
                }
                tops.Add((int)(top * 200));
                most = Math.Max(most, new HashSet<int>(tops).Count);
            }
            Check.True(most >= 4 * s.Loops, kind + " shows " + most + " heights in " + s.Loops + " loops");
        }
    }

    // Two mods can each draw a world's aurora: whichever are installed, a world has one.
    public static void NoWorldHasTwoAuroras()
    {
        string configs = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs");
        List<string> fine = new List<string>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Path.Combine(configs, "Aurora.cfg")), "Aurora.cfg").Nodes) fine.Add(n.Value("body"));
        Check.True(fine.Count > 10, "auroras of the one mod");
        int seen = 0;
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Path.Combine(configs, "StellarEffects.cfg")), "StellarEffects.cfg").Nodes)
        {
            if (!n.Name.StartsWith("STELLAREFFECTS_AURORA")) continue;
            seen++;
            Check.True(!fine.Contains(n.Value("body")) || n.Name.Contains("!RealisticVolumetricAurorae"), n.Value("body") + " would have both");
        }
        Check.True(seen > 0, "auroras of the other mod");
    }
}
