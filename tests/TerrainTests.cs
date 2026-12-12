using System;
using System.Collections.Generic;
using System.IO;
using PhoenixTex;

// Parallax Continued terrain: the pack's own tiling textures and Configs/Parallax.cfg (written by texgen).
public static class TerrainTests
{
    static string Root { get { return TestPaths.Root; } }

    static CfgNode Cfg()
    {
        string path = Path.Combine(Root, "GameData", "PhoenixA", "Configs", "Parallax.cfg");
        Check.True(File.Exists(path), "Parallax.cfg exists");
        return CfgNode.Parse(File.ReadAllText(path), "Parallax.cfg");
    }

    // every world with ground: its body node carries a height map
    static Dictionary<string, CfgNode> GroundWorlds()
    {
        Dictionary<string, CfgNode> found = new Dictionary<string, CfgNode>();
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode pqs = b.Value.Node("PQS"), mods = pqs == null ? null : pqs.Node("Mods");
            if (mods != null && mods.Node("VertexHeightMap") != null) found[b.Key] = mods.Node("VertexHeightMap");
        }
        return found;
    }

    static Dictionary<string, CfgNode> Terrains(CfgNode cfg)
    {
        Dictionary<string, CfgNode> found = new Dictionary<string, CfgNode>();
        foreach (CfgNode top in cfg.Nodes)
        {
            if (!top.Name.StartsWith("ParallaxTerrain")) continue;
            Check.True(AtmosphereTests.Needs(top.Name, "ParallaxContinued"), top.Name + " needs Parallax");
            foreach (CfgNode body in top.Nodes) found[body.Value("name")] = body.Node("ShaderProperties");
        }
        return found;
    }

    public static void EveryWorldWithGroundGetsTerrain()
    {
        Dictionary<string, CfgNode> ground = GroundWorlds(), terrain = Terrains(Cfg());
        Check.True(ground.Count == 54, "54 worlds have ground, found " + ground.Count);
        Check.True(terrain.Count == ground.Count, "terrain entries " + terrain.Count);
        foreach (string body in ground.Keys) Check.True(terrain.ContainsKey(body), body + " has Parallax terrain");
    }

    // without this PQS mod Parallax draws nothing on a body
    public static void EveryTerrainWorldGetsTheParallaxPqsMod()
    {
        CfgNode cfg = Cfg();
        List<string> patched = new List<string>();
        foreach (CfgNode top in cfg.Nodes)
        {
            if (!top.Name.StartsWith("@Kopernicus")) continue;
            Check.True(AtmosphereTests.Needs(top.Name, "ParallaxContinued") && top.Name.Contains("AFTER[PhoenixA]"), top.Name + " runs after our bodies exist");
            foreach (CfgNode body in top.Nodes)
            {
                CfgNode mod = body.Node("%PQS").Node("%Mods").Node("Parallax");
                Check.True(mod != null && mod.Value("order") == "999999", body.Name + " mod");
                patched.Add(body.Name.Substring("@Body[".Length).TrimEnd(']'));
            }
        }
        foreach (string body in GroundWorlds().Keys) Check.True(patched.Contains(body), body + " is patched");
    }

    public static void TerrainUsesOurOwnExistingTexturesInTheRightSlots()
    {
        foreach (KeyValuePair<string, CfgNode> w in Terrains(Cfg()))
        {
            TerrainWorld world = Terrain.World(w.Key);
            TerrainStyle style = Terrain.Style(world.Style);
            string[] slots = { "Low", "Mid", "High", "Steep" };
            for (int i = 0; i < 4; i++)
            {
                Check.True(w.Value.Value("_MainTex" + slots[i]).EndsWith("/" + style.Layers[i] + "_Color.dds"), w.Key + " colour " + slots[i]);
                Check.True(w.Value.Value("_BumpMap" + slots[i]).EndsWith("/" + style.Layers[i] + "_Normal.dds"), w.Key + " normal " + slots[i]);
            }
            foreach (string packed in new[] { "Influence", "Displacement", "Occlusion" })
                Check.True(w.Value.Value("_" + packed + "Map").EndsWith("/" + style.Name + "_" + packed + ".dds"), w.Key + " " + packed);
            foreach (KeyValuePair<string, string> v in w.Value.Values)
            {
                if (!v.Value.EndsWith(".dds")) continue;
                Check.True(v.Value.StartsWith("PhoenixA/"), "our own texture: " + v.Value);
                Check.True(File.Exists(Path.Combine(Root, "GameData", v.Value.Replace('/', Path.DirectorySeparatorChar))), "file " + v.Value);
            }
        }
    }

    public static void TextureBandsFollowEachWorldsHeights()
    {
        Dictionary<string, CfgNode> ground = GroundWorlds();
        foreach (KeyValuePair<string, CfgNode> w in Terrains(Cfg()))
        {
            double a = w.Value.Number("_LowMidBlendStart"), b = w.Value.Number("_LowMidBlendEnd");
            double c = w.Value.Number("_MidHighBlendStart"), d = w.Value.Number("_MidHighBlendEnd");
            Check.True(a < b && b <= c && c < d, w.Key + " bands in order " + a + " " + b + " " + c + " " + d);
            double floor = ground[w.Key].Number("offset"), top = floor + ground[w.Key].Number("deformity");
            Check.True(a > floor && d < top, w.Key + " bands inside " + floor + ".." + top);
        }
    }

    public static void MaterialsRepeatWithoutAnEdge()
    {
        foreach (string m in Terrain.Materials)
        {
            double sum = 0, squares = 0;
            int n = 0;
            for (int i = 0; i < 48; i++)
            {
                double t = (i + 0.37) / 48;
                Check.Near(Terrain.Height(m, 0, t), Terrain.Height(m, 1, t), 1e-9);
                Check.Near(Terrain.Height(m, t, 0), Terrain.Height(m, t, 1), 1e-9);
                for (int j = 0; j < 48; j++)
                {
                    double h = Terrain.Height(m, t, (j + 0.5) / 48);
                    Check.True(h >= 0 && h <= 1, m + " height in 0..1");
                    sum += h; squares += h * h; n++;
                }
            }
            double spread = Math.Sqrt(Math.Max(0, squares / n - (sum / n) * (sum / n)));
            Check.True(spread > 0.03, m + " has relief, spread " + spread);
        }
    }

    public static void EveryStyleUsesKnownMaterials()
    {
        List<string> known = new List<string>(Terrain.Materials);
        foreach (TerrainStyle s in Terrain.Styles)
        {
            Check.True(s.Layers.Length == 4, s.Name + " has four layers");
            foreach (string m in s.Layers) Check.True(known.Contains(m), s.Name + " material " + m);
        }
    }

    public static void DdsFilesAreWholeAndCloseToTheSource()
    {
        const int size = 16;
        byte[] source = new byte[size * size * 4];
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                int o = (j * size + i) * 4;
                // colour channels move together, as they do in a material; alpha is stored apart and moves on its own
                source[o] = (byte)((i + j) * 8); source[o + 1] = (byte)((i + j) * 6); source[o + 2] = 128;
                source[o + 3] = (byte)(255 - i * 16);
            }
        byte[] file = Dds.Dxt5(source, size, size);
        Check.True(file[0] == 'D' && file[1] == 'D' && file[2] == 'S' && file[3] == ' ', "magic");
        Check.True(BitConverter.ToInt32(file, 12) == size && BitConverter.ToInt32(file, 16) == size, "size in header");
        Check.True(BitConverter.ToInt32(file, 28) == 5, "five mip levels for 16, got " + BitConverter.ToInt32(file, 28));
        Check.True(System.Text.Encoding.ASCII.GetString(file, 84, 4) == "DXT5", "DXT5");
        Check.True(file.Length == 128 + (16 + 4 + 1 + 1 + 1) * 16, "length " + file.Length);
        double worst = 0;
        for (int by = 0; by < 4; by++)
            for (int bx = 0; bx < 4; bx++)
            {
                byte[] texels = Decode(file, 128 + (by * 4 + bx) * 16);
                for (int t = 0; t < 16; t++)
                {
                    int o = ((by * 4 + t / 4) * size + bx * 4 + t % 4) * 4;
                    for (int c = 0; c < 4; c++) worst = Math.Max(worst, Math.Abs(texels[t * 4 + c] - source[o + c]));
                }
            }
        Check.True(worst <= 14, "worst channel error " + worst);
    }

    static byte[] Decode(byte[] f, int o)
    {
        byte[] result = new byte[64];
        int a0 = f[o], a1 = f[o + 1];
        ulong bits = 0;
        for (int i = 0; i < 6; i++) bits |= (ulong)f[o + 2 + i] << (8 * i);
        int c0 = f[o + 8] | f[o + 9] << 8, c1 = f[o + 10] | f[o + 11] << 8;
        uint pick = BitConverter.ToUInt32(f, o + 12);
        int[] r = { (c0 >> 11) * 255 / 31, (c1 >> 11) * 255 / 31 }, g = { ((c0 >> 5) & 63) * 255 / 63, ((c1 >> 5) & 63) * 255 / 63 };
        int[] b = { (c0 & 31) * 255 / 31, (c1 & 31) * 255 / 31 };
        for (int t = 0; t < 16; t++)
        {
            int ai = (int)((bits >> (3 * t)) & 7), ci = (int)((pick >> (2 * t)) & 3);
            int alpha = ai == 0 ? a0 : ai == 1 ? a1 : a0 > a1 ? ((8 - ai) * a0 + (ai - 1) * a1) / 7
                      : ai == 6 ? 0 : ai == 7 ? 255 : ((6 - ai) * a0 + (ai - 1) * a1) / 5;
            int w0 = ci == 0 ? 3 : ci == 1 ? 0 : ci == 2 ? 2 : 1;
            result[t * 4] = (byte)((r[0] * w0 + r[1] * (3 - w0)) / 3);
            result[t * 4 + 1] = (byte)((g[0] * w0 + g[1] * (3 - w0)) / 3);
            result[t * 4 + 2] = (byte)((b[0] * w0 + b[1] * (3 - w0)) / 3);
            result[t * 4 + 3] = (byte)alpha;
        }
        return result;
    }
}
