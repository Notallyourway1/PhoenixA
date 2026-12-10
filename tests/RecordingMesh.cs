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

    // angle in radians between two points as seen from the camera at the origin
    public static double Angle(Vec3d a, Vec3d b)
    {
        double c = Vec3d.Dot(a.Normalized, b.Normalized);
        return Math.Acos(Math.Max(-1, Math.Min(1, c)));
    }
}
