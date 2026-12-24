using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;
using PhoenixTex;

// The finer ball a torn planet is given for the view from space.
public static class FarShapeTests
{
    // Kopernicus reads every *.bin of every mod at the start as a planet's saved mesh, whatever is in it
    public static void KopernicusDoesNotTakeItForItsOwn()
    {
        Check.True(Directory.GetFiles(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures"), "*.bin", SearchOption.AllDirectories).Length == 0, "a .bin among the pictures");
    }

    static FarShape Shipped() { return new FarShape(File.ReadAllBytes(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Crevane.shape"))); }

    // a ball as the game might have it: coarse, its picture wrapped one way or the other from some meridian
    static void Ball(FarShape of, int way, double start, double unit, double wrong, out Vec3d[] points, out float[] us, out float[] vs)
    {
        const int w = 48, h = 24;
        points = new Vec3d[w * h];
        us = new float[w * h];
        vs = new float[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                double u = (i + 0.5) / w, v = (j + 0.5) / h, lat = (v - 0.5) * Math.PI, lon = 2 * Math.PI * (way * u + start), r = (of.Reach(u, v) + wrong) / unit;
                points[j * w + i] = new Vec3d(Math.Cos(lat) * Math.Cos(lon) * r, Math.Sin(lat) * r, Math.Cos(lat) * Math.Sin(lon) * r);
                us[j * w + i] = (float)u;
                vs[j * w + i] = (float)v;
            }
    }

    public static void ItTakesTheGamesOwnWayOfWrappingThePicture()
    {
        foreach (int way in new[] { 1, -1 })
            foreach (double start in new[] { 0, 0.25, 0.5, 0.77 })
            {
                FarShape s = Shipped();
                Vec3d[] p;
                float[] u, v;
                Ball(s, way, start, 80, 0, out p, out u, out v);
                string why;
                Check.True(s.Fits(p, u, v, 80, out why), "it fits: " + why);
                Check.True(s.Way == way, "the way round");
                for (int i = 0; i < p.Length; i += 17) Check.True((s.Direction(u[i], v[i]) - p[i].Normalized).Length < 1e-4, "the same place for the same bit of the picture");
            }
    }

    public static void AWorldThatIsNotThisOneIsLeftAlone()
    {
        FarShape s = Shipped();
        Vec3d[] p;
        float[] u, v;
        string why;
        Ball(s, 1, 0.25, 80, 60000, out p, out u, out v);
        Check.True(!s.Fits(p, u, v, 80, out why) && why != null, "ground 60 km off");
        Ball(s, 1, 0.25, 80, 0, out p, out u, out v);
        Array.Reverse(u);
        Random any = new Random(5);
        for (int i = 0; i < u.Length; i++) u[i] = (float)any.NextDouble();
        Check.True(!s.Fits(p, u, v, 80, out why) && why != null, "a picture laid on anyhow");
        Check.True(!s.Fits(new Vec3d[0], new float[0], new float[0], 80, out why), "no corners at all");
    }

    public static void TheMeshIsClosedAndFacesOutward()
    {
        FarShape s = Shipped();
        Vec3d[] p;
        float[] u, v;
        string why;
        Ball(s, -1, 0.25, 80, 0, out p, out u, out v);
        Check.True(s.Fits(p, u, v, 80, out why), "fits");
        s.Build(80);
        Check.True(s.Points.Length <= 65000 && s.Triangles.Length == 6 * s.Across * (s.Down - 1), "its size");
        Dictionary<long, int> edges = new Dictionary<long, int>();
        int w = s.Across + 1;
        Func<int, long> one = delegate(int k) { int j = k / w, i = k % w; return j == 0 || j == s.Down ? j * (long)w : j * (long)w + i % s.Across; };      // the seam's two sides, and all of a pole, are one place
        for (int t = 0; t < s.Triangles.Length; t += 3)
        {
            Vec3d a = s.Points[s.Triangles[t]], b = s.Points[s.Triangles[t + 1]], c = s.Points[s.Triangles[t + 2]];
            Check.True(Vec3d.Dot(Vec3d.Cross(b - a, c - a), a) >= 0, "a face looks inward");
            for (int k = 0; k < 3; k++)
            {
                long from = one(s.Triangles[t + k]), to = one(s.Triangles[t + (k + 1) % 3]);
                Check.True(from != to, "a face with no width");
                long key = from * 1000000 + to;
                Check.True(!edges.ContainsKey(key), "two faces on one side of an edge");
                edges[key] = 1;
            }
        }
        foreach (long key in edges.Keys) Check.True(edges.ContainsKey(key % 1000000 * 1000000 + key / 1000000), "a hole in it");
        for (int i = 0; i < s.Points.Length; i++)
            Check.True(!s.Normals[i].IsBad && Math.Abs(s.Normals[i].Length - 1) < 1e-6 && Vec3d.Dot(s.Normals[i], s.Points[i]) > 0, "a normal that is none");
        for (int j = 1; j < s.Down; j++) Check.True((s.Normals[j * w] - s.Normals[j * w + s.Across]).Length < 1e-9, "a line down the seam");
    }

    // what it was made from
    public static void ItIsTheWorldsOwnGround()
    {
        FarShape s = Shipped();
        World world = Worlds.ByName("Crevane");
        double off = 0, x, y, z;
        int n = 0;
        for (int j = 2; j < 62; j += 3)
            for (int i = 0; i < 128; i += 3)
            {
                Maps.Direction(i, j, 128, 64, out x, out y, out z);
                double ground = (Worlds.CrevaneCore + world.Sample(x, y, z).Height * Worlds.CrevaneReach) * 1000;
                off += Math.Abs(ground - s.Reach((i + 0.5) / 128, 1 - (j + 0.5) / 64));
                n++;
            }
        Check.True(off / n < 9000, "its ground is " + (off / n).ToString("F0") + " m off");
    }

    public static void ABrokenFileIsRefused()
    {
        byte[] good = File.ReadAllBytes(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Crevane.shape")), half = new byte[good.Length / 2];
        Array.Copy(good, half, half.Length);
        foreach (byte[] bad in new[] { half, new byte[0], new byte[400] })
        {
            bool refused = false;
            try { new FarShape(bad); } catch (ArgumentException) { refused = true; }
            Check.True(refused, "a file of " + bad.Length + " bytes");
        }
    }
}
