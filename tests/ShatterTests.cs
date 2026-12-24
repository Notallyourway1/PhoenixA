using System;
using System.Collections.Generic;
using PhoenixSky;
using PhoenixTex;

// What hangs round Crevane and streams away from it: where the plugin puts it, and the models it uses for it.
public static class ShatterTests
{
    static readonly Vec3d ToHole = new Vec3d(1, 0, 0), Off = new Vec3d(0, 1, 0), Ahead = new Vec3d(0, 0, 1);

    // how far from the planet's middle its ground may reach, in the units of the drawing (200 km)
    static double Highest()
    {
        double most = 0;
        World w = Worlds.ByName("Crevane");
        double x, y, z;
        for (int j = 0; j < 90; j++)
            for (int i = 0; i < 180; i++)
            {
                Maps.Direction(i, j, 180, 90, out x, out y, out z);
                most = Math.Max(most, w.Sample(x, y, z).Height);
            }
        return (Worlds.CrevaneCore + most * Worlds.CrevaneReach) / Worlds.CrevaneGround;
    }

    public static void NoPieceTouchesTheGroundOrAnotherPiece()
    {
        double ground = Highest();
        ShatterPiece[] all = SkyShatter.Islands();
        Check.True(all.Length >= 12, "a dozen pieces, got " + all.Length);
        for (int i = 0; i < all.Length; i++)
        {
            double clear = all[i].At.Length - all[i].Size - SkyShatter.Bob;
            Check.True(clear > ground, "piece " + i + " comes down to " + clear.ToString("F2") + ", the ground up to " + ground.ToString("F2"));
            Check.True(all[i].Shape >= 0 && all[i].Shape < Pieces.Islands, "piece " + i + " has a shape");
            for (int k = 0; k < i; k++)
                Check.True((all[i].At - all[k].At).Length > all[i].Size + all[k].Size + 2 * SkyShatter.Bob, "pieces " + i + " and " + k + " run into each other");
        }
    }

    // ---- the chunks that go round it ----

    public static void ChunksDriftRoundThePlanetWithoutTouchingAnything()
    {
        double ground = Highest();
        ShatterPiece[] hang = SkyShatter.Islands(), drift = SkyShatter.Drifters();
        Check.True(drift.Length >= 36, "a swarm of chunks, got " + drift.Length);
        foreach (ShatterPiece p in drift)
        {
            Check.True(p.Shape >= Pieces.Islands && p.Shape < Pieces.Islands + Pieces.Chunks, "a drifting chunk has a chunk's shape");
            Check.True(p.Round > 0 && p.Size >= 0.02, "it goes round, and is no pebble");
            for (int k = 0; k < 240; k++)
            {
                Vec3d at = SkyShatter.Where(p, k / 240.0 * 2 * Math.PI / p.Round);
                Check.True(at.Length - p.Size > ground, "a chunk scrapes the ground at " + (at.Length - p.Size).ToString("F2"));
                foreach (ShatterPiece h in hang)
                    Check.True((at - h.At).Length > p.Size + h.Size + SkyShatter.Bob, "a chunk runs into a hanging piece at " + at.Length.ToString("F2"));
            }
        }
    }

    // over days, not only in the first minute
    public static void DriftingChunksNeverMeetEachOther()
    {
        ShatterPiece[] drift = SkyShatter.Drifters();
        for (int k = 0; k < 400; k++)
        {
            double t = k * 977.3 * (1 + k % 7);
            for (int i = 0; i < drift.Length; i++)
                for (int j = 0; j < i; j++)
                    Check.True((SkyShatter.Where(drift[i], t) - SkyShatter.Where(drift[j], t)).Length > drift[i].Size + drift[j].Size, "chunks " + i + " and " + j + " meet at " + t);
        }
    }

    // as fast as things really go round it: what is farther out is slower
    public static void ChunksMoveAsThePlanetsPullHasThem()
    {
        double pull = 0;
        foreach (PlanetSpec p in Systems.Planets) if (p.Name == "Crevane") pull = p.Gee * 9.80665 * p.Radius * p.Radius;
        foreach (ShatterPiece p in SkyShatter.Drifters())
        {
            double r = p.At.Length * Worlds.CrevaneGround * 1000, real = Math.Sqrt(pull / (r * r * r));
            Check.True(Math.Abs(p.Round / real - 1) < 0.05, "it goes " + (p.Round / real).ToString("F2") + " times as fast as it should");
        }
    }

    // the moon goes round at 5.25 radii: nothing big may be there
    public static void ThePiecesStayInsideTheMoonsPath()
    {
        double moon = 0;
        foreach (PlanetSpec p in Systems.Planets) if (p.Name == "Rhasken") moon = p.Sma * (1 - p.Ecc) / (Worlds.CrevaneGround * 1000);
        foreach (ShatterPiece p in SkyShatter.Islands()) Check.True(p.At.Length + p.Size < 0.8 * moon, "a piece as far out as the moon");
        foreach (ShatterPiece p in SkyShatter.Drifters()) Check.True(p.At.Length + p.Size < 0.8 * moon, "a chunk as far out as the moon");
    }

    public static void RocksLeaveTheWoundTowardTheHoleAndTrailBehind()
    {
        int inner = 0, outer = 0;
        for (int i = 0; i < SkyShatter.RockCount; i++)
        {
            ShatterRock r = SkyShatter.Rock(i);
            if (r.Way == ShatterWay.Round) continue;
            double was = 0;
            for (int k = 1; k < 20; k++)
            {
                Vec3d at;
                double grown, share = k / 20.0;
                SkyShatter.Along(r, share, out at, out grown);
                double out_ = r.Way == ShatterWay.In ? at.x : -at.x;
                Check.True(out_ > was, "rock " + i + " goes on outward");
                was = out_;
            }
            if (r.Way == ShatterWay.In) inner++; else outer++;
        }
        Check.True(inner > 2 * outer && outer > 20, inner + " toward the hole, " + outer + " the other way");
        // things nearer the hole go round it faster: what falls in gets ahead of the planet, what is flung out falls behind
        Vec3d far = SkyShatter.Path(true, 1), back = SkyShatter.Path(false, 1);
        Check.True(far.x > 3 && far.z > 1 && back.x < -3 && back.z < -1, "the streams bend as orbits do");
    }

    // nothing appears or vanishes at full size
    public static void RocksGrowOutOfTheDustAndMeltIntoIt()
    {
        for (int i = 0; i < SkyShatter.RockCount; i++)
        {
            Vec3d at;
            double grown;
            ShatterRock r = SkyShatter.Rock(i);
            if (r.Way == ShatterWay.Round) continue;
            SkyShatter.Along(r, 0, out at, out grown);
            Check.True(grown < 0.01, "rock " + i + " starts at " + grown);
            SkyShatter.Along(r, 1, out at, out grown);
            Check.True(grown < 0.01, "rock " + i + " ends at " + grown);
        }
    }

    public static void NoRockFliesThroughTheGround()
    {
        double ground = Highest();
        for (int i = 0; i < SkyShatter.RockCount; i++)
        {
            ShatterRock r = SkyShatter.Rock(i);
            for (int k = 0; k <= 60; k++)
            {
                Vec3d at;
                double grown;
                SkyShatter.Along(r, k / 60.0, out at, out grown);
                double angle = Math.Acos(at.x / at.Length) * 180 / Math.PI;
                // over the wound there is room lower down: its bowl, then the slabs that lean out of its side
                if (angle > 45) Check.True(at.Length - r.Size * grown > ground, "rock " + i + " at " + at.Length.ToString("F2") + ", " + angle.ToString("F0") + " degrees from the hole");
                else Check.True(at.Length > (angle < 30 ? 0.57 : 0.66), "rock " + i + " is in the ground at " + at.Length.ToString("F2") + ", " + angle.ToString("F0") + " degrees from the hole");
            }
        }
    }

    // time warp: the flow keeps a pace the eye can follow, and never runs backwards
    public static void TheFlowDoesNotRaceInTimeWarp()
    {
        ShatterClock c = new ShatterClock();
        c.Tick(1000, 10);
        double start = c.Seconds;
        c.Tick(1000.02, 10.02);
        Check.Near(c.Seconds - start, 0.02, 1e-6);
        double before = c.Seconds;
        c.Tick(1000.02 + 2000, 10.04);                              // 100,000 times as fast
        Check.True(c.Seconds > before && c.Seconds - before <= SkyShatter.MostPace * 0.0201, "it went " + (c.Seconds - before) + " s in one frame");
        before = c.Seconds;
        c.Tick(500, 10.06);                                         // an older save
        Check.True(c.Seconds >= before && c.Seconds - before < 1, "loading a save does not turn it back");
        before = c.Seconds;
        c.Tick(500.5, 400);                                         // the game stood still for a while
        Check.True(c.Seconds - before <= 0.51, "a long pause is no leap");
    }

    static RecordingMesh[] Drawn(Vec3d planet, double seconds, float strength = 1f)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyShatter.Gas(m[0], m[1], m[2], planet, ToHole, Off, Ahead, 200000, seconds, strength);
        return m;
    }

    public static void TheGasIsSoundFromEverywhereAndTheSameAtTheSameTime()
    {
        foreach (Vec3d from in new[] { new Vec3d(9e5, 1e5, 4e5), new Vec3d(-4e5, 0, 0), new Vec3d(0, 0, 0), new Vec3d(2.4e5, 0, 0), new Vec3d(0, 3e7, 1e6) })
        {
            RecordingMesh[] a = Drawn(from * -1, 4321.5), b = Drawn(from * -1, 4321.5);
            for (int k = 0; k < 3; k++)
            {
                Check.True(a[k].Positions.Count == b[k].Positions.Count, "the same pieces");
                for (int i = 0; i < a[k].Positions.Count; i++)
                {
                    Rgba c = a[k].Colours[i];
                    Check.True(!a[k].Positions[i].IsBad && c.a >= 0 && c.a <= 1 && c.r >= 0 && c.g >= 0 && c.b >= 0 && !float.IsNaN(c.a), "a sound point");
                    Check.True((a[k].Positions[i] - b[k].Positions[i]).Length == 0, "in the same place");
                }
            }
        }
    }

    public static void NothingIsDrawnWithoutStrength()
    {
        foreach (RecordingMesh m in Drawn(new Vec3d(-9e5, 0, 0), 5, 0f)) Check.True(m.Quads.Count == 0, "drew something");
    }

    // from one frame to the next nothing jumps: neither its place nor its light
    public static void TheGasFlowsWithoutAJump()
    {
        for (int t = 0; t < 40; t++)
        {
            double at = t * 371.7;
            RecordingMesh[] a = Drawn(new Vec3d(-9e5, 1e5, 3e5), at), b = Drawn(new Vec3d(-9e5, 1e5, 3e5), at + 0.02);
            for (int k = 0; k < 3; k++)
                for (int i = 0; i < a[k].Positions.Count; i++)
                {
                    bool moved = (a[k].Positions[i] - b[k].Positions[i]).Length > 400;
                    if (moved) Check.True(a[k].Colours[i].a < 0.004 && b[k].Colours[i].a < 0.004, "a piece jumps while it shows " + a[k].Colours[i].a);
                    Check.True(Math.Abs(a[k].Colours[i].a - b[k].Colours[i].a) < 0.01, "its light jumps");
                }
        }
    }

    // flying through a cloud: what is right before the camera has faded away
    public static void NoPuffHitsTheCamera()
    {
        for (int k = 0; k < 30; k++)
        {
            Vec3d eye = SkyShatter.Path(true, k / 30.0) * 200000;
            foreach (RecordingMesh m in new[] { Drawn(eye * -1, 77)[0], Drawn(eye * -1, 77)[2] })
                foreach (int[] q in m.Quads)
                {
                    Vec3d middle = (m.Positions[q[0]] + m.Positions[q[3]]) * 0.5;
                    double half = (m.Positions[q[0]] - m.Positions[q[1]]).Length / 2;
                    if (middle.Length < 0.5 * half) Check.True(m.Colours[q[0]].a < 0.02, "a puff " + (middle.Length / half).ToString("F2") + " of its size off shows " + m.Colours[q[0]].a);
                }
        }
    }

    // ---- the models ----
    public static void ThePiecesAreClosedAndOfOneSize()
    {
        for (int k = 0; k < Pieces.All; k++)
        {
            Model m = Pieces.Build(k);
            Check.True(m.Count <= Pieces.MostFaces(k) && m.Count > 60, Pieces.Name(k) + " has " + m.Count + " faces");
            double far = 0;
            Dictionary<string, int> edges = new Dictionary<string, int>();
            for (int t = 0; t < m.Triangles.Count; t += 3)
                for (int c = 0; c < 3; c++)
                {
                    string a = Key(m.Points[m.Triangles[t + c]]), b = Key(m.Points[m.Triangles[t + (c + 1) % 3]]);
                    int n;
                    edges.TryGetValue(a + b, out n);
                    edges[a + b] = n + 1;
                }
            foreach (Vec p in m.Points) far = Math.Max(far, p.Length);
            Check.Near(far, 1, 0.001);
            // a face squashed to a line is left out when a model is made: that leaves three edges without a neighbour, but no gap
            int alone = 0;
            foreach (KeyValuePair<string, int> e in edges)
            {
                string back = e.Key.Substring(e.Key.Length / 2) + e.Key.Substring(0, e.Key.Length / 2);
                int n;
                edges.TryGetValue(back, out n);
                alone += Math.Max(0, e.Value - n);
            }
            Check.True(alone <= 6, Pieces.Name(k) + " has a hole: " + alone + " edges with one face");
            string file = System.IO.Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Models", "Pieces", Pieces.Name(k) + ".mu");
            Check.True(System.IO.File.Exists(file), file + " is shipped");
        }
    }

    static string Key(Vec p)
    {
        return Fixed(p.X) + Fixed(p.Y) + Fixed(p.Z);
    }

    static string Fixed(double v) { return ((long)Math.Round((v + 2) * 1e6)).ToString("D9"); }
}
