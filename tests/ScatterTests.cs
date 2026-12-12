using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using PhoenixTex;

// The structures Parallax stands on each world: the models, Configs/Scatters.cfg, and the ground mixes under them.
public static class ScatterTests
{
    static string GameData { get { return Path.Combine(TestPaths.Root, "GameData"); } }

    static string FilePath(string inGameData) { return Path.Combine(GameData, inGameData.Replace('/', Path.DirectorySeparatorChar)); }

    static string Text()
    {
        return File.ReadAllText(Path.Combine(GameData, "PhoenixA", "Configs", "Scatters.cfg"));
    }

    static Dictionary<string, CfgNode> Scattered()
    {
        Dictionary<string, CfgNode> found = new Dictionary<string, CfgNode>();
        foreach (CfgNode top in CfgNode.Parse(Text(), "Scatters.cfg").Nodes)
        {
            Check.True(top.Name.StartsWith("ParallaxScatters:") && AtmosphereTests.Needs(top.Name, "ParallaxContinued"), top.Name + " needs Parallax");
            Check.True(top.Name.Contains("Singularity") && top.Name.Contains("KopernicusExpansion"), top.Name + " needs our bodies");
            foreach (CfgNode body in top.Nodes) found.Add(body.Value("name"), body);
        }
        return found;
    }

    public static void EveryWorldWithGroundHasALandmarkAndSomethingUnderfoot()
    {
        Dictionary<string, CfgNode> scattered = Scattered();
        int ground = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode pqs = b.Value.Node("PQS"), mods = pqs == null ? null : pqs.Node("Mods");
            if (mods == null || mods.Node("VertexHeightMap") == null) continue;
            ground++;
            Check.True(scattered.ContainsKey(b.Key), b.Key + " has scatters");
            CfgNode body = scattered[b.Key];
            Check.True(body.Value("configVersion") == "2", b.Key + " config version");
            Check.True(body.Nodes.Count == 2, b.Key + " has two scatters");
            Check.True(body.Nodes[0].Value("name") == "Landmark" && body.Nodes[1].Value("name") == "Underfoot", b.Key + " names");
        }
        Check.True(ground == scattered.Count && ground == 54, "54 worlds, " + ground + " with ground, " + scattered.Count + " scattered");
        foreach (Grove g in Scatters.Groves)
            Check.Near(Scatters.Radius(g.World), ConfigTests.Bodies()["PHA_" + g.World].Node("Properties").Number("radius"), 0.5);
    }

    public static void EveryScatterIsCompleteAndItsFilesExist()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
            foreach (CfgNode s in w.Value.Nodes)
            {
                string who = w.Key + " " + s.Value("name");
                foreach (string part in new[] { "Optimizations", "SubdivisionSettings", "DistributionNoise", "Material", "Distribution" })
                    Check.True(s.Node(part) != null, who + " has " + part);
                Check.True(File.Exists(FilePath(s.Value("model") + ".mu")), who + " model " + s.Value("model"));
                CfgNode material = s.Node("Material"), spread = s.Node("Distribution");
                Check.True(material.Value("shader") == "Custom/ParallaxInstancedSolid", who + " shader");
                foreach (string slot in new[] { "_MainTex", "_BumpMap" })
                {
                    Check.True(material.Value(slot).StartsWith("PhoenixA/"), who + " our own texture " + material.Value(slot));
                    Check.True(File.Exists(FilePath(material.Value(slot))), who + " file " + material.Value(slot));
                }
                Check.True(material.Value("_Color").Split(',').Length == 4, who + " colour");
                Check.True(spread.Number("range") > 0 && spread.Number("populationMultiplier") >= 1, who + " reach");
                double chance = spread.Number("spawnChance");
                Check.True(chance > 0 && chance <= 1, who + " spawn chance " + chance);
                Check.True(spread.Number("minAltitude") < spread.Number("maxAltitude"), who + " altitudes");
                Check.True(s.Node("DistributionNoise").Number("frequency") > 0, who + " noise");

                // exactly two cheaper models further off, each further than the one before
                CfgNode lods = spread.Node("LODs");
                Check.True(lods != null && lods.Nodes.Count == 2, who + " has two LODs");
                double near = lods.Nodes[0].Number("range"), mid = lods.Nodes[1].Number("range");
                Check.True(0 < near && near < mid && mid < spread.Number("range"), who + " LOD ranges " + near + " " + mid);
                foreach (CfgNode lod in lods.Nodes) Check.True(File.Exists(FilePath(lod.Value("model") + ".mu")), who + " LOD model");
            }
    }

    public static void NothingStandsInSeasOrLava()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            CfgNode biomes = bodies[w.Key].Node("Properties").Node("Biomes");
            List<string> names = new List<string>();
            if (biomes != null) foreach (CfgNode b in biomes.Nodes) names.Add(b.Value("name"));
            foreach (CfgNode s in w.Value.Nodes)
            {
                List<string> bare = new List<string>();
                CfgNode list = s.Node("Distribution").Node("BiomeBlacklist");
                if (list != null) foreach (KeyValuePair<string, string> v in list.Values) bare.Add(v.Value);
                foreach (string b in bare) Check.True(names.Contains(b), w.Key + " has no biome " + b);
                foreach (string wet in new[] { "Ocean", "LavaSea", "LavaLakes", "TarPools", "Calderas" })
                    if (names.Contains(wet)) Check.True(bare.Contains(wet), w.Key + " keeps " + wet + " bare");
            }
        }
    }

    public static void ScatterConfigAndModelsAreUpToDate()
    {
        Check.True(Text().Replace("\r\n", "\n") == Scatters.Config().Replace("\r\n", "\n"), "Scatters.cfg matches Scatters.cs: run build.ps1 textures");
        foreach (Grove g in Scatters.Groves)
            foreach (bool tall in new[] { true, false })
                for (int lod = 0; lod < 3; lod++)
                {
                    string name = Scatters.ModelName(g.World, tall, lod);
                    byte[] built = Structures.Build(tall ? g.Tall : g.Small, 2 - lod).Mu(name);
                    byte[] saved = File.ReadAllBytes(FilePath(Scatters.Models + name + ".mu"));
                    Check.True(Same(built, saved), name + ".mu matches the code: run build.ps1 textures -Only Structures");
                }
    }

    public static void ModelsAreSoundAndGetCheaperFurtherOff()
    {
        List<string> dear = new List<string>();
        foreach (Grove g in Scatters.Groves)
            foreach (bool tall in new[] { true, false })
            {
                ShapeSpec spec = tall ? g.Tall : g.Small;
                int before = int.MaxValue;
                for (int lod = 0; lod < 3; lod++)
                {
                    Model m = Structures.Build(spec, 2 - lod);
                    string who = Scatters.ModelName(g.World, tall, lod);
                    int most = tall ? (lod == 0 ? 2500 : lod == 1 ? 1300 : 320) : (lod == 0 ? 1600 : lod == 1 ? 700 : 300);
                    Check.True(m.Count >= 8 && m.Count <= most, who + " has " + m.Count + " triangles, at most " + most);
                    if (m.Count >= before) dear.Add(who + " (" + m.Count + ", " + spec.Kind + ")");
                    before = m.Count;
                    Check.True(m.Points.Count == m.Normals.Count && m.Points.Count == m.Uvs.Count, who + " arrays");
                    foreach (int i in m.Triangles) Check.True(i >= 0 && i < m.Points.Count, who + " index " + i);

                    double low = 1e9, high = -1e9, wide = 0;
                    foreach (Vec p in m.Points)
                    {
                        Check.True(!double.IsNaN(p.X + p.Y + p.Z) && !double.IsInfinity(p.X + p.Y + p.Z), who + " point");
                        low = Math.Min(low, p.Y);
                        high = Math.Max(high, p.Y);
                        wide = Math.Max(wide, Math.Sqrt(p.X * p.X + p.Z * p.Z));
                    }
                    Check.True(low <= 0.05, who + " floats, lowest point " + low);
                    Check.True(low > -0.6 * spec.Size - 1, who + " is buried, lowest point " + low);
                    Check.True(high > 0.05 * spec.Size && high < 1.7 * spec.Size, who + " height " + high + " for size " + spec.Size);
                    Check.True(wide < 2.2 * spec.Size, who + " width " + wide + " for size " + spec.Size);

                    // the side that is drawn (by the winding) is the side that is lit (by the normal)
                    for (int t = 0; t < m.Count; t++)
                    {
                        int a = m.Triangles[t * 3], b = m.Triangles[t * 3 + 1], c = m.Triangles[t * 3 + 2];
                        Vec face = Vec.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]);
                        Check.True(Vec.Dot(face, m.Normals[a]) > 0, who + " winding");
                        Check.Near(m.Normals[a].Length, 1, 1e-6);
                    }
                }
            }
        Check.True(dear.Count == 0, "no cheaper than the level before: " + string.Join("; ", dear.ToArray()));
    }

    // the saved file, read back the way KSP reads it
    public static void ModelFilesReadBack()
    {
        foreach (Grove g in Scatters.Groves)
            foreach (bool tall in new[] { true, false })
            {
                string name = Scatters.ModelName(g.World, tall, 0);
                Model m = Structures.Build(tall ? g.Tall : g.Small, 2);
                BinaryReader r = new BinaryReader(new MemoryStream(File.ReadAllBytes(FilePath(Scatters.Models + name + ".mu"))), Encoding.UTF8);
                Check.True(r.ReadInt32() == 76543 && r.ReadInt32() == 5 && r.ReadString() == name && r.ReadString() == name, name + " header");
                r.ReadBytes(40);
                Check.True(r.ReadInt32() == 24 && r.ReadString() == "Untagged" && r.ReadInt32() == 0, name + " tag");
                Check.True(r.ReadInt32() == 7 && r.ReadInt32() == 13 && r.ReadInt32() == m.Points.Count && r.ReadInt32() == 1, name + " mesh");
                int count = m.Points.Count;
                Check.True(r.ReadInt32() == 14, name + " vertices"); r.ReadBytes(count * 12);
                Check.True(r.ReadInt32() == 15, name + " uvs"); r.ReadBytes(count * 8);
                Check.True(r.ReadInt32() == 17, name + " normals"); r.ReadBytes(count * 12);
                Check.True(r.ReadInt32() == 18, name + " tangents"); r.ReadBytes(count * 16);
                Check.True(r.ReadInt32() == 19 && r.ReadInt32() == m.Triangles.Count, name + " triangles"); r.ReadBytes(m.Triangles.Count * 4);
                Check.True(r.ReadInt32() == 22 && r.BaseStream.Position == r.BaseStream.Length, name + " ends");
            }
    }

    public static void NoTwoWorldsShareAStructureOrAGroundMix()
    {
        Dictionary<string, string> shapes = new Dictionary<string, string>(), mixes = new Dictionary<string, string>();
        foreach (Grove g in Scatters.Groves)
        {
            string shape = g.Tall.Kind + " " + g.Tall.Size + " " + g.Tall.A + " " + g.Tall.B + " " + g.Tall.C;
            Check.True(!shapes.ContainsKey(shape), g.World + " has the landmark of " + (shapes.ContainsKey(shape) ? shapes[shape] : ""));
            shapes[shape] = g.World;
        }
        foreach (TerrainStyle s in Terrain.Styles)
        {
            List<string> layers = new List<string>(s.Layers);
            layers.Sort(StringComparer.Ordinal);
            string mix = string.Join("+", layers.ToArray()) + " " + s.Tiling + " " + s.Bump;
            Check.True(!mixes.ContainsKey(mix), s.Name + " has the ground of " + (mixes.ContainsKey(mix) ? mixes[mix] : ""));
            mixes[mix] = s.Name;
        }
        Check.True(mixes.Count == 54, "a mix for each of 54 worlds, got " + mixes.Count);
    }

    // living worlds paint their plants from their own picture: it has to repeat upwards without a seam
    public static void PlantPicturesRepeatUpwards()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            const int w = 64, h = 64;
            byte[] p = Scatters.Atlas(g, w, h);
            double seam = 0, inside = 0;
            for (int x = 0; x < w; x++)
            {
                seam += Math.Abs(p[((h - 1) * w + x) * 4 + 1] - p[x * 4 + 1]);
                for (int y = 0; y + 1 < h; y++) inside += Math.Abs(p[((y + 1) * w + x) * 4 + 1] - p[(y * w + x) * 4 + 1]);
            }
            Check.True(seam / w < inside / (w * (h - 1)) * 2 + 1, g.World + " seam " + seam / w + " against " + inside / (w * (h - 1)));
        }
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }
}
