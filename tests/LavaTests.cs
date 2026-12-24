using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixSky;
using PhoenixTex;

// Ground that glows by night: which worlds, their maps of heat, and what the plugin and the shader are told (src/plugin/WorldGlow.cs).
public static class LavaTests
{
    static string Pack(string path) { return Path.Combine(TestPaths.Root, "GameData", path.Replace('/', Path.DirectorySeparatorChar)); }

    static List<CfgNode> Lines()
    {
        List<CfgNode> found = new List<CfgNode>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Pack("PhoenixA/Configs/Glow.cfg")), "Glow.cfg").Nodes)
            if (n.Name == "PHOENIX_GLOW") found.Add(n);
        return found;
    }

    public static void EveryGlowingWorldHasItsLineAndItsMap()
    {
        List<CfgNode> lines = Lines();
        Check.True(lines.Count == Glows.All.Length && lines.Count == 8, "worlds that glow: " + lines.Count);
        HashSet<string> seen = new HashSet<string>();
        for (int i = 0; i < lines.Count; i++)
        {
            string body = lines[i].Value("body");
            Check.True(body == "PHA_" + Glows.All[i].Name && seen.Add(body), body + " is out of step with Glows.All: run build.ps1 textures");
            Check.True(Worlds.ByName(Glows.All[i].Name) != null, body + " is a world of the pack");
            double strength = double.Parse(lines[i].Value("strength"), CultureInfo.InvariantCulture);
            Check.True(strength > 0.2 && strength <= 1, body + " strength " + strength);
            int width, height, copies;
            string kind;
            Check.True(SkyMath.ReadDds(File.ReadAllBytes(Pack(lines[i].Value("map"))), out width, out height, out copies, out kind), body + "'s map cannot be read");
            Check.True(kind == "DXT1" && width == Glows.Width && height == Glows.Height && copies == 12, body + "'s map: " + kind + " " + width + " x " + height + ", " + copies);
        }
        int w, h, c;
        string k;
        Check.True(SkyMath.ReadDds(File.ReadAllBytes(Pack("PhoenixA/Textures/PluginData/Glow/Seams.dds")), out w, out h, out c, out k), "the seams cannot be read");
        Check.True(k == "BC4U" && w == Glows.Tile && h == Glows.Tile && c > 8, "the seams: " + k + " " + w + " x " + h + ", " + c);
    }

    // Lava, not the whole world: most of the ground is dark, some of it hot, and the light is that of glowing rock, never blue
    public static void OnlyTheLavaGlows()
    {
        foreach (GlowWorld g in Glows.All)
        {
            World world = Worlds.ByName(g.Name);
            const int W = 256, H = 128;
            byte[] map = Glows.Map(world, W, H);
            double all = 0, lit = 0, hot = 0;
            for (int j = 0; j < H; j++)
            {
                double share = Math.Cos((0.5 - (j + 0.5) / H) * Math.PI);
                for (int i = 0; i < W; i++)
                {
                    int o = (j * W + i) * 4;
                    all += share;
                    if (map[o] > 25) lit += share;
                    if (map[o] > 110) hot += share;
                    Check.True(map[o] >= map[o + 1] && map[o + 1] >= map[o + 2], g.Name + " glows in a colour no hot rock has");
                }
            }
            Check.True(lit / all > 0.01 && lit / all < 0.60, g.Name + ": " + (100 * lit / all).ToString("0.0") + "% of the ground glows");
            Check.True(hot > 0, g.Name + " has no really hot place");
        }
    }

    // The colder worlds of the pack must not begin to glow by a slip in the rule: it is only asked for the worlds of the list
    public static void OthersDoNotGlow()
    {
        Check.True(Glows.Of("Nidelle") == null && Glows.Of("Caddoc") == null && Glows.Of("Hethrin") != null, "the list");
    }

    public static void HeatGoesFromRedToYellow()
    {
        double r0 = 0, g0 = 0, b0 = 0;
        for (int i = 0; i <= 50; i++)
        {
            double r, g, b;
            Glows.Light(i / 50.0, out r, out g, out b);
            Check.True(r >= r0 && g >= g0 && b >= b0 && r <= 1, "hotter is brighter");
            r0 = r; g0 = g; b0 = b;
        }
        double red, green, blue;
        Glows.Light(0.3, out red, out green, out blue);
        Check.True(green < 0.25 * red, "cooling rock is a dull red");
        Glows.Light(1, out red, out green, out blue);
        Check.True(green > 0.5 * red && blue < 0.3 * red, "the hottest is yellow");
    }

    // The skin close up repeats without a join, and the plugin knows how bright it is on average, as the shader mixes it: or lava would change its
    // brightness as one comes nearer
    public static void TheSeamsRepeatAndKeepTheirLight()
    {
        const int N = 128;
        byte[] tile = Glows.Seams(N);
        double across = 0, inside = 0, torn = 0;
        for (int j = 0; j < N; j++)
        {
            across += Math.Abs(tile[(j * N) * 4] - tile[(j * N + N - 1) * 4]) + Math.Abs(tile[j * 4] - tile[((N - 1) * N + j) * 4]);
            inside += Math.Abs(tile[(j * N + 40) * 4] - tile[(j * N + 41) * 4]) + Math.Abs(tile[(40 * N + j) * 4] - tile[(41 * N + j) * 4]);
        }
        Check.True(across < 2.2 * inside + 200, "a join shows: " + across + " over it, " + inside + " elsewhere");
        for (int i = 0; i < N * N; i++) torn += tile[i * 4] / 255.0 / (N * N);
        string plugin = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "WorldGlow.cs"));
        const string Said = "const float SeamMean = ";
        int at = plugin.IndexOf(Said, StringComparison.Ordinal) + Said.Length;
        double said = double.Parse(plugin.Substring(at, plugin.IndexOf('f', at) - at), CultureInfo.InvariantCulture);
        Check.True(Math.Abs(said - torn) < 0.03, "the seams are " + torn.ToString("0.000") + " bright on average, the plugin says " + said);
        // three sizes of them in one another, as the shader mixes them (PhoenixGlow.shader): about as much light as the map has there
        Random random = new Random(3);
        double red = 0, blue = 0;
        for (int i = 0; i < 40000; i++)
        {
            double hot = 1;
            for (int k = 0; k < 3; k++) hot *= tile[(random.Next(N) * N + random.Next(N)) * 4] / 255.0 / said;
            hot = Math.Pow(Math.Max(hot, 1e-3), 1.3);
            hot = Math.Max(0.02, 1.5 * hot / (0.5 + hot));
            red += Math.Pow(hot, 0.7) / 40000;
            blue += Math.Pow(hot, 2.2) / 40000;
        }
        Check.True(red > 0.6 && red < 1.1 && blue < red, "close up the lava has " + red + " of its red and " + blue + " of its blue");
    }

    public static void BallAndGroundShareTheLight()
    {
        Check.Near(SkyMath.GlowShare(1000, 30000, 60000), 0, 0);
        Check.Near(SkyMath.GlowShare(45000, 30000, 60000), 0.5, 1e-6);
        Check.Near(SkyMath.GlowShare(1e9, 30000, 60000), 1, 0);
        Check.Near(SkyMath.GlowShare(10, 0, 0), 1, 0);
        Check.Near(SkyMath.GlowShare(0, 0, 0), 0, 0);
        Check.Near(SkyMath.GlowShare(double.NaN, 30000, 60000), 0, 0);
    }

    public static void TilesDoNotSwimAsTheCameraMoves()
    {
        foreach (double at in new[] { 0.0, 629.9999, 630, -0.25, -6e5, 6.3e6 + 12.5, 1e12 + 3 })
        {
            double rest = SkyMath.Rest(at, 630), tiles = (at - rest) / 630;
            Check.True(rest >= 0 && rest < 630, at + " leaves " + rest);
            Check.Near(tiles, Math.Round(tiles), 1e-3);
        }
    }

    public static void ABrokenMapIsRefused()
    {
        int w, h, c;
        string k;
        byte[] good = File.ReadAllBytes(Pack("PhoenixA/Textures/PluginData/Glow/Seams.dds"));
        byte[] cut = new byte[good.Length - 8], other = (byte[])good.Clone(), wide = (byte[])good.Clone();
        Array.Copy(good, cut, cut.Length);
        other[84] = (byte)'X';
        wide[16] = wide[17] = wide[18] = 0xFF;
        Check.True(!SkyMath.ReadDds(null, out w, out h, out c, out k) && !SkyMath.ReadDds(new byte[20], out w, out h, out c, out k), "nothing there");
        Check.True(!SkyMath.ReadDds(cut, out w, out h, out c, out k), "cut short");
        Check.True(!SkyMath.ReadDds(other, out w, out h, out c, out k), "another kind");
        Check.True(!SkyMath.ReadDds(wide, out w, out h, out c, out k), "a size that cannot be");
    }

    // Both shaders have to be in the bundle under the names the plugin asks for, and the plugin gives this one all it wants
    public static void TheShaderIsGivenAllItAsksFor()
    {
        string shader = File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "Assets", "Shaders", "PhoenixGlow.shader"));
        string plugin = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "WorldGlow.cs"));
        string pool = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "StarShaderPool.cs"));
        string kit = File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "Assets", "Editor", "PhoenixStarKit.cs"));
        Check.True(shader.Contains("Shader \"PhoenixA/Glow\"") && pool.Contains("\"PhoenixA/Glow\"") && kit.Contains("PhoenixGlow.shader"), "the shader's name");
        foreach (string name in new[] { "_Glow", "_Sun", "_Middle", "_Turn", "_Here", "_Tiles", "_Seams" })
            Check.True(shader.Contains(name) && plugin.Contains("\"" + name + "\""), name + " is not handed over");
        foreach (string system in new[] { "windows", "macosx", "linux" })
        {
            string file = Pack("PhoenixA/Shaders/phoenixa-stars-" + system + ".shaderbundle");
            Check.True(File.GetLastWriteTimeUtc(file) >= File.GetLastWriteTimeUtc(Path.Combine(TestPaths.Root, "unity", "Assets", "Shaders", "PhoenixGlow.shader")),
                       "the shader has changed since " + system + "'s bundle was built: run unity/build-stars.ps1");
        }
    }
}
