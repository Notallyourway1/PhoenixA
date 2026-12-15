using System;
using System.IO;
using System.Text.RegularExpressions;
using PhoenixSky;

// The star shader itself only runs in Unity. What it is given, and the files it comes from, can be checked here.
public static class StarShaderTests
{
    const double Radius = 1e9;
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized, North = new Vec3d(0, 1, 0);
    static readonly string[] Faced = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "dwarf" };

    static Vec3d At(double radiiAway) { return new Vec3d(0.1, -0.05, 1).Normalized * (radiiAway * Radius); }

    static StarUniforms Fill(string kind, double away, double seconds)
    {
        StarUniforms u = new StarUniforms();
        bool ok = StarImpostor.Fill(u, At(away), North, Pole, Radius, GlowStyles.For(kind, "PHA_" + kind), Gold, seconds, 1f, 1f);
        Check.True(ok, kind + " from " + away + " radii is drawn");
        return u;
    }

    public static void TheSquareCoversTheWholeCoronaAndStandsInFrontOfTheStar()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 1.05, 1.5, 3, 20, 400, 700 })
            {
                StarUniforms u = Fill(kind, away, 3);
                double reach = StarImpostor.Reach(GlowStyles.For(kind, "PHA_" + kind));
                if (reach < away * 0.9)
                    Check.True(u.Tan >= Math.Tan(Math.Asin(reach / away)) - 1e-9, kind + " from " + away + ": the square cuts the corona off");
                else Check.True(u.Tan >= 3, kind + " from inside its corona fills the view");
                Check.Near(u.Colour[3], u.Tan, 1e-4);        // the shader fades to the square's edge by this
                Check.True(u.Depth > 0 && u.Depth < (away - 1) * Radius, kind + " from " + away + " stands at " + u.Depth / Radius);
                for (int i = 0; i < 4; i++)
                    Check.Near(StarImpostor.Corner(u, i).Length, StarImpostor.Corner(u, 0).Length, Radius * 1e-6);
                Check.Near(Vec3d.Dot(u.Right, u.Up), 0, 1e-9);
                Check.Near(Vec3d.Dot(u.Right, u.Toward), 0, 1e-9);
                Check.Near(Vec3d.Dot(u.Up, u.Toward), 0, 1e-9);
            }
    }

    public static void NoSquareWhereThereIsNoFaceOrNothingToSee()
    {
        StarUniforms u = new StarUniforms();
        foreach (string kind in new[] { "dust", "magnetar", "hole" })
            Check.True(!StarImpostor.Fill(u, At(5), North, Pole, Radius, GlowStyles.For(kind, "PHA_X"), Gold, 1, 1f, 1f), kind + " has no face");
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        Check.True(!StarImpostor.Fill(u, At(0.9), North, Pole, Radius, s, Gold, 1, 1f, 1f), "from inside the star");
        Check.True(!StarImpostor.Fill(u, At(5), North, Pole, Radius, s, Gold, 1, 0f, 0f), "with nothing to show");
        Check.True(!StarImpostor.Fill(u, At(5), North, Pole, 0, s, Gold, 1, 1f, 1f), "with no size");
    }

    public static void EveryNumberIsSoundFromAnywhereAtAnyTime()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 1.021, 2, 50, 800, 1e6 })
                foreach (double seconds in new[] { 0.0, 12.5, 99999.0, 1e7 })
                {
                    StarUniforms u = Fill(kind, away, seconds);
                    foreach (float[] v in new[] { u.Colour, u.Tint, u.Shape, u.Face, u.Corona, u.Motion, u.Skins, u.East, u.Pole, u.Front })
                        foreach (float f in v) Check.True(!float.IsNaN(f) && !float.IsInfinity(f), kind + " has an unsound number");
                    Check.True(u.SpotCount >= 0 && u.SpotCount <= StarUniforms.MostSpots, kind + " spots " + u.SpotCount);
                    for (int i = 0; i < u.SpotCount; i++)
                    {
                        float[] p = u.Spot[i];
                        Check.Near(Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]), 1, 1e-4);
                        Check.True(p[3] > 0, kind + " spot " + i + " has no size");
                    }
                    Check.True(u.Shape[1] >= 0 && u.Shape[1] <= 36000 && u.Shape[2] >= 0 && u.Shape[2] < 6.2832f, "time and turn stay small");
                    // the star's axes are still square to each other after being turned into the square's directions
                    Check.Near(u.East[0] * u.Pole[0] + u.East[1] * u.Pole[1] + u.East[2] * u.Pole[2], 0, 1e-5);
                    Check.Near(u.East[0] * u.Front[0] + u.East[1] * u.Front[1] + u.East[2] * u.Front[2], 0, 1e-5);
                    Check.Near(u.Pole[0] * u.Front[0] + u.Pole[1] * u.Front[1] + u.Pole[2] * u.Front[2], 0, 1e-5);
                }
    }

    // the arches of gas are drawn as geometry over the shader's face: their feet must be on its spots
    public static void TheSpotsAreWhereTheArchesStand()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        StarUniforms u = new StarUniforms();
        StarImpostor.Fill(u, At(4), North, Pole, Radius, s, Gold, 777, 1f, 1f);
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        double latitude, longitude, size;
        SkySurface.SpotPlace(s, 0, 777, out latitude, out longitude, out size);
        Vec3d want = SkySurface.Direction(Pole, east, front, latitude, longitude);
        Vec3d got = east * u.Spot[0][0] + Pole * u.Spot[0][1] + front * u.Spot[0][2];
        Check.True((want - got).Length < 1e-4, "the first spot is " + (want - got).Length + " from the arches' one");
        Check.Near(u.Spot[0][3], size, 1e-5);
        Check.True(u.SpotCount == Math.Min(StarUniforms.MostSpots, s.Spots * 3), "a large spot and two small ones in each group");
    }

    static string Source(params string[] path)
    {
        return File.ReadAllText(Path.Combine(TestPaths.Root, Path.Combine(path)));
    }

    public static void EverythingTheShaderAsksForIsGivenToIt()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        string game = Source("src", "plugin", "StarShaderPool.cs"), preview = Source("unity", "Assets", "Editor", "PhoenixStarKit.cs");
        int found = 0;
        foreach (Match line in Regex.Matches(shader, @"^\s*float4?\s+(_[A-Za-z]+[^;]*);", RegexOptions.Multiline))
            foreach (Match name in Regex.Matches(line.Groups[1].Value, @"_[A-Za-z]+"))
            {
                found++;
                Check.True(game.Contains("\"" + name.Value + "\""), "the plugin never sets " + name.Value);
                Check.True(preview.Contains("\"" + name.Value + "\""), "the preview never sets " + name.Value);
            }
        Check.True(found == 12, "found " + found + " settings in the shader");
    }

    public static void ThePluginAsksForTheBundlesTheBuildWrites()
    {
        string plugin = Source("src", "plugin", "StarShaderPool.cs"), build = Source("unity", "build-stars.ps1");
        Check.True(build.Contains("phoenixa-stars-$system.shaderbundle"), "the build's names");
        foreach (string system in new[] { "windows", "macosx", "linux" })
        {
            Check.True(plugin.Contains("phoenixa-stars-" + system + ".shaderbundle"), "the plugin asks for " + system);
            Check.True(build.Contains("'" + system + "'"), "the build makes " + system);
        }
    }

    public static void TheShaderBundlesThatAreThereWereBuiltWithKspsUnity()
    {
        string dir = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Shaders");
        foreach (string system in new[] { "windows", "macosx", "linux" })
        {
            string file = Path.Combine(dir, "phoenixa-stars-" + system + ".shaderbundle");
            Check.True(File.Exists(file), "the " + system + " bundle (run unity\\build-stars.ps1)");
            byte[] head = new byte[64];
            using (FileStream s = File.OpenRead(file)) s.Read(head, 0, head.Length);
            string text = System.Text.Encoding.ASCII.GetString(head);
            Check.True(text.StartsWith("UnityFS"), Path.GetFileName(file) + " is a bundle");
            Check.True(text.Contains("2019.4.18f1"), Path.GetFileName(file) + " was built with KSP's Unity");
        }
    }

    public static void TheStarsAreStillDrawnWhereThereIsNoShader()
    {
        string plugin = Source("src", "plugin", "PhoenixSky.cs");
        Check.True(plugin.Contains("starShaders.Ready") && plugin.Contains("SkySurface.Ball(") && plugin.Contains("!star.Shaded"),
                   "the geometry is still there to fall back on");
        // without the shader the corona has its two skins, with it only the loops and shells
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        RecordingMesh a = new RecordingMesh(), b = new RecordingMesh(), c = new RecordingMesh(), d = new RecordingMesh(), e = new RecordingMesh(),
                      f = new RecordingMesh();
        Vec3d right, up;
        SkyShapes.Facing(At(4), North, out right, out up);
        SkyCorona.Draw(a, b, c, At(4), right, up, Radius, s, Gold, 5, 1f);
        SkyCorona.Draw(d, e, f, At(4), right, up, Radius, s, Gold, 5, 1f, false);
        Check.True(a.Quads.Count > 0 && b.Quads.Count > 0, "both skins");
        Check.True(d.Quads.Count == 0 && e.Quads.Count == 0 && f.Quads.Count == c.Quads.Count, "loops only");
    }
}
