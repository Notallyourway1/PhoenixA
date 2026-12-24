using System;
using System.Collections.Generic;
using PhoenixSky;

// An ISkyMesh that just remembers what it was given, for tests and the preview tool.
public class RecordingMesh : ISkyMesh
{
    public readonly List<Vec3d> Positions = new List<Vec3d>();
    public readonly List<Rgba> Colours = new List<Rgba>();
    public readonly List<float> Us = new List<float>(), Vs = new List<float>();
    public readonly List<int[]> Quads = new List<int[]>();

    public int Add(Vec3d p, float u, float v, Rgba c)
    {
        Positions.Add(p);
        Colours.Add(c);
        Us.Add(u);
        Vs.Add(v);
        return Positions.Count - 1;
    }

    public void Quad(int a, int b, int c, int d) { Quads.Add(new[] { a, b, c, d }); }

    // each run of joined pieces, as the first point of each pair across it
    public List<List<int>> Ribbons()
    {
        List<List<int>> all = new List<List<int>>();
        int last = -1;
        foreach (int[] q in Quads)
        {
            if (q[0] != last) all.Add(new List<int> { q[0] });
            all[all.Count - 1].Add(q[2]);
            last = q[2];
        }
        return all;
    }

    // the light its pieces lay over one another in a direction from the camera, of those nearer than "before". picture: what
    // is drawn on them, across and up it
    public double Light(Vec3d way, double before, Func<float, float, float> picture)
    {
        double light = 0;
        foreach (int[] q in Quads) light += Piece(way, before, picture, q[0], q[2], q[1]) + Piece(way, before, picture, q[1], q[2], q[3]);
        return light;
    }

    // What is seen in a direction once its pieces are painted over "seen" (red, green and blue), one after another. covers: each hides what is
    // there already by as much as it shows of itself; else it only adds its light
    public void Paint(double[] seen, Vec3d way, double before, Func<float, float, float> picture, bool covers)
    {
        foreach (int[] q in Quads)
        {
            Piece(way, before, picture, q[0], q[2], q[1], seen, covers);
            Piece(way, before, picture, q[1], q[2], q[3], seen, covers);
        }
    }

    double Piece(Vec3d way, double before, Func<float, float, float> picture, int a, int b, int c, double[] seen = null, bool covers = false)
    {
        if (!(Colours[a].a > 0) && !(Colours[b].a > 0) && !(Colours[c].a > 0)) return 0;
        // where the line of sight goes through the triangle: "v" of the way to its second corner and "w" of the way to its third
        Vec3d one = Positions[b] - Positions[a], two = Positions[c] - Positions[a], across = Vec3d.Cross(way, two), from = Positions[a] * -1;
        double size = Vec3d.Dot(one, across);
        if (!(Math.Abs(size) > 0)) return 0;
        double v = Vec3d.Dot(from, across) / size;
        if (!(v >= 0 && v <= 1)) return 0;
        Vec3d r = Vec3d.Cross(from, one);
        double w = Vec3d.Dot(way, r) / size, away = Vec3d.Dot(two, r) / size, u = 1 - v - w;
        if (!(w >= 0 && u >= 0 && away > 0 && away < before)) return 0;
        double light = (u * Colours[a].a + v * Colours[b].a + w * Colours[c].a)
                       * picture((float)(u * Us[a] + v * Us[b] + w * Us[c]), (float)(u * Vs[a] + v * Vs[b] + w * Vs[c]));
        if (seen != null)
        {
            double stays = covers ? 1 - light : 1;
            seen[0] = seen[0] * stays + light * (u * Colours[a].r + v * Colours[b].r + w * Colours[c].r);
            seen[1] = seen[1] * stays + light * (u * Colours[a].g + v * Colours[b].g + w * Colours[c].g);
            seen[2] = seen[2] * stays + light * (u * Colours[a].b + v * Colours[b].b + w * Colours[c].b);
        }
        return light;
    }

    // angle in radians between two points as seen from the camera at the origin
    public static double Angle(Vec3d a, Vec3d b)
    {
        double c = Vec3d.Dot(a.Normalized, b.Normalized);
        return Math.Acos(Math.Max(-1, Math.Min(1, c)));
    }
}
