using System;
using System.IO;
using PhoenixSky;
using PhoenixTex;

// The faces of the stars: a round ball seen true, darker at the edge, turning, with spots that stay on the near side.
public static class SurfaceTests
{
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    const double Radius = 1e9;

    static RecordingMesh Ball(string kind, double radiiAway, double seconds)
    {
        RecordingMesh m = new RecordingMesh();
        SkySurface.Ball(m, new Vec3d(0, 0, radiiAway * Radius), Pole, Radius, GlowStyles.For(kind, "PHA_" + kind), Gold, seconds, 1f);
        return m;
    }

    public static void AFaceFillsExactlyTheDiskOfItsStarFromNearAndFar()
    {
        foreach (double away in new double[] { 1.3, 2.2, 6, 400 })
        {
            RecordingMesh m = Ball("yellow", away, 4);
            Vec3d centre = new Vec3d(0, 0, away * Radius);
            double outline = Math.Asin(1.002 / away), widest = 0, nearest = double.MaxValue;
            GlowStyle style = GlowStyles.For("yellow", "PHA_yellow");
            Rgba edge = SkySurface.Shade(Gold, style, 0, 1f), middle = SkySurface.Shade(Gold, style, 1, 1f);
            bool[] used = new bool[m.Positions.Count];
            foreach (int[] q in m.Quads)
                foreach (int i in q)
                {
                    used[i] = true;
                    widest = Math.Max(widest, RecordingMesh.Angle(m.Positions[i], centre));
                    nearest = Math.Min(nearest, m.Positions[i].Length);
                    // no point drawn may be on the far side of the horizon
                    Vec3d p = m.Positions[i], n = (p - centre).Normalized;
                    double facing = Vec3d.Dot(n, (p * -1).Normalized);
                    Check.True(facing > -1e-6, "far side drawn at " + away + " radii");
                    // each is as bright as the face is there, those at the edge too
                    Rgba own = SkySurface.Shade(Gold, style, facing, 1f), c = m.Colours[i];
                    Check.True(Math.Abs(c.r - own.r) < 0.004 && Math.Abs(c.g - own.g) < 0.004 && Math.Abs(c.b - own.b) < 0.004, "its colour at " + facing + ": " + c.g + " in place of " + own.g);
                }
            Check.Near(widest, outline, outline * 0.01);
            Check.True(nearest > (away - 1.01) * Radius, "no vertex inside the ball");
            Check.True(middle.g - edge.g > 0.2, "or that would say nothing");
            Check.True(Array.TrueForAll(used, one => one), "every point costs time in the game: none that nothing drawn uses, at " + away + " radii");
        }
    }

    public static void TheEdgeIsDarkerAndRedderThanTheMiddle()
    {
        foreach (string kind in new string[] { "hot", "yellow", "orange", "red", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            Rgba middle = SkySurface.Shade(Gold, s, 1, 1f), edge = SkySurface.Shade(Gold, s, 0.05, 1f);
            Check.True(edge.r < middle.r * 0.85, kind + " edge is darker");
            Check.True(edge.b / edge.r < middle.b / middle.r, kind + " edge is redder");
        }
        Check.True(SkySurface.Darkening(0, 0.7) < SkySurface.Darkening(0.5, 0.7), "darkens steadily");
        Check.Near(SkySurface.Darkening(1, 0.7), 1, 1e-9);
    }

    public static void TheTextureGoesOnceRoundWithoutAJoin()
    {
        RecordingMesh m = Ball("red", 8, 0);
        foreach (int[] q in m.Quads)
        {
            float low = 9, high = -9;
            foreach (int i in q) { low = Math.Min(low, m.Us[i]); high = Math.Max(high, m.Us[i]); }
            Check.True(high - low <= 1.01f / SkySurface.Columns, "a quad spans " + (high - low) + " of the picture");
        }
    }

    public static void TheFaceTurns()
    {
        RecordingMesh a = Ball("yellow", 10, 0), b = Ball("yellow", 10, 30);
        bool moved = false;
        for (int i = 0; i < a.Positions.Count && i < b.Positions.Count; i++)
            if ((a.Positions[i] - b.Positions[i]).Length > 0.05 * Radius) moved = true;
        Check.True(moved, "turned in half a minute");
    }

    public static void SpotsLieOnTheNearSideAndOnlyStarsThatHaveThemShowThem()
    {
        Vec3d centre = new Vec3d(0, 0, 10 * Radius);
        int seen = 0;
        for (int t = 0; t < 20; t++)
        {
            RecordingMesh m = new RecordingMesh();
            SkySurface.Spots(m, centre, Pole, Radius, GlowStyles.For("ember", "PHA_M2"), Gold, t * 17.0, 1f);
            seen += m.Quads.Count;
            foreach (Vec3d p in m.Positions) Check.True(Vec3d.Dot((p - centre).Normalized, (p * -1).Normalized) > -0.15, "spot on the far side");
        }
        Check.True(seen > 100, "spots come round, " + seen);
        foreach (string kind in new string[] { "hot", "white", "dwarf" })
        {
            RecordingMesh m = new RecordingMesh();
            SkySurface.Spots(m, centre, Pole, Radius, GlowStyles.For(kind, "PHA_" + kind), Gold, 5, 1f);
            Check.True(m.Quads.Count == 0, kind + " has no spots");
        }
    }

    public static void NothingIsDrawnForBodiesWithNoFace()
    {
        foreach (string kind in new string[] { "magnetar", "hole" })
            Check.True(Ball(kind, 6, 0).Quads.Count == 0, kind + " has no face");
    }

    public static void EveryGrainHasItsPictureAndItIsBrightEnoughToLightAFace()
    {
        for (int i = 1; i < SkySurface.Textures.Length; i++)
        {
            Check.True(Array.IndexOf(StarFaces.Names, SkySurface.Textures[i]) >= 0, SkySurface.Textures[i] + " is painted");
            string path = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Stars", SkySurface.Textures[i] + ".png");
            Check.True(File.Exists(path), path);
            double sum = 0, low = 1, high = 0;
            for (int k = 0; k < 500; k++)
            {
                double x, y, z;
                Maps.Direction(k * 37 % 1024, k * 91 % 512, 1024, 512, out x, out y, out z);
                double v = StarFaces.Brightness(SkySurface.Textures[i], x, y, z);
                sum += v; low = Math.Min(low, v); high = Math.Max(high, v);
            }
            Check.True(sum / 500 > 0.65 && high - low > 0.05, SkySurface.Textures[i] + " mean " + (sum / 500) + ", spread " + (high - low));
        }
    }
}
