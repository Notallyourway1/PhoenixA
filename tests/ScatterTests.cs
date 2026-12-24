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

    static List<CfgNode> Kind(CfgNode body, string kind)
    {
        List<CfgNode> list = new List<CfgNode>();
        foreach (CfgNode n in body.Nodes) if (n.Name == kind) list.Add(n);
        return list;
    }

    static Grove GroveOf(string body)
    {
        foreach (Grove g in Scatters.Groves) if ("PHA_" + g.World == body) return g;
        throw new Exception("no grove for " + body);
    }

    static string Names(List<CfgNode> nodes)
    {
        List<string> n = new List<string>();
        foreach (CfgNode s in nodes) n.Add(s.Value("name"));
        return string.Join(",", n.ToArray());
    }

    public static void EveryWorldWithGroundHasItsLayers()
    {
        Dictionary<string, CfgNode> scattered = Scattered();
        int ground = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode pqs = b.Value.Node("PQS"), mods = pqs == null ? null : pqs.Node("Mods");
            if (mods == null || mods.Node("VertexHeightMap16") == null) continue;
            ground++;
            Check.True(scattered.ContainsKey(b.Key), b.Key + " has scatters");
            CfgNode body = scattered[b.Key];
            Check.True(body.Value("configVersion") == "2", b.Key + " config version");
            bool living = GroveOf(b.Key).Living;
            string want = living ? "Landmark,Woods,Thicket,Shrubs,Grass,Underfoot,Colossus"
                        : b.Key == "PHA_Crevane" || b.Key == "PHA_Rhasken" ? "Landmark,Boulders,Underfoot,Hanging,Colossus"      // where stones hang in the air
                        : "Landmark,Boulders,Underfoot,Colossus";
            Check.True(Names(Kind(body, "Scatter")) == want, b.Key + " scatters " + Names(Kind(body, "Scatter")));
            Check.True(Names(Kind(body, "SharedScatter")) == (living ? "ColossusTrim" : GroveOf(b.Key).Trim != null ? "Rubble,ColossusTrim" : "Rubble"), b.Key + " shared " + Names(Kind(body, "SharedScatter")));
        }
        Check.True(ground == scattered.Count && ground == 61, "61 worlds, " + ground + " with ground, " + scattered.Count + " scattered");
        foreach (Grove g in Scatters.Groves)
        {
            // the zero altitude of these is at the bottom of what is torn out of them: most of their ground is that far up
            double up = g.World == "Crevane" ? 120000 : g.World == "Rhasken" ? 8000 : 0;
            Check.Near(Scatters.Radius(g.World), ConfigTests.Bodies()["PHA_" + g.World].Node("Properties").Number("radius") + up, 0.5);
        }
    }

    // the shader features each scatter asks for, and what each one needs set (GameData/ParallaxContinued's shader bank)
    static readonly Dictionary<string, string[]> Keywords = new Dictionary<string, string[]>
    {
        { "TWO_SIDED", new string[0] },
        { "WIND", new[] { "_WindMap", "_WindScale", "_WindHeightStart", "_WindHeightFactor", "_WindSpeed", "_WindIntensity" } },
        { "SUBSURFACE_SCATTERING", new[] { "_SubsurfaceNormalInfluence", "_SubsurfacePower", "_SubsurfaceIntensity", "_SubsurfaceColor" } },
        { "REFRACTION", new[] { "_RefractionTexture", "_SpecularTexture", "_RefractionIntensity", "_RefractionEta" } },
    };

    static void CheckMaterial(string who, CfgNode material)
    {
        Check.True(material != null, who + " has a material");
        Check.True(material.Value("shader") == "Custom/ParallaxInstancedSolid", who + " shader");
        List<string> textures = new List<string> { "_MainTex", "_BumpMap" };
        foreach (string more in new[] { "_WindMap", "_RefractionTexture", "_SpecularTexture" }) if (material.Value(more) != null) textures.Add(more);
        foreach (string slot in textures)
        {
            Check.True(material.Value(slot).StartsWith("PhoenixA/"), who + " our own texture " + material.Value(slot));
            Check.True(File.Exists(FilePath(material.Value(slot))), who + " file " + material.Value(slot));
        }
        foreach (string k in new[] { "_SpecularPower", "_SpecularIntensity", "_FresnelPower", "_EnvironmentMapFactor", "_BumpScale", "_Hapke", "_FresnelColor", "_Color", "_CullMode" })
            Check.True(material.Value(k) != null, who + " sets " + k);
        Check.True(material.Value("_Color").Split(',').Length == 4, who + " colour");
        CfgNode words = material.Node("Keywords");
        Check.True(words != null, who + " keywords");
        bool twoSided = false;
        foreach (KeyValuePair<string, string> w in words.Values)
        {
            Check.True(Keywords.ContainsKey(w.Value), who + " asks for " + w.Value + ", which the pack does not set up");
            foreach (string needed in Keywords[w.Value]) Check.True(material.Value(needed) != null, who + " " + w.Value + " needs " + needed);
            twoSided |= w.Value == "TWO_SIDED";
        }
        // drawn from both sides only where the model is open; closed models keep their backs culled
        Check.True(material.Value("_CullMode") == (twoSided ? "0" : "2"), who + " culls " + material.Value("_CullMode"));
    }

    public static void EveryScatterIsCompleteAndItsFilesExist()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            foreach (CfgNode s in Kind(w.Value, "Scatter"))
            {
                string who = w.Key + " " + s.Value("name");
                foreach (string part in new[] { "Optimizations", "SubdivisionSettings", "DistributionNoise", "Material", "Distribution" })
                    Check.True(s.Node(part) != null, who + " has " + part);
                Check.True(File.Exists(FilePath(s.Value("model") + ".mu")), who + " model " + s.Value("model"));
                CheckMaterial(who, s.Node("Material"));
                CfgNode spread = s.Node("Distribution");
                Check.True(spread.Number("range") > 0 && spread.Number("populationMultiplier") >= 1, who + " reach");
                double chance = spread.Number("spawnChance");
                Check.True(chance > 0 && chance <= 1, who + " spawn chance " + chance);
                Check.True(spread.Number("minAltitude") < spread.Number("maxAltitude"), who + " altitudes");
                CfgNode noise = s.Node("DistributionNoise");
                Check.True(noise.Number("frequency") > 0, who + " noise");
                // only these three have their own kernels in Parallax; the rest fall back to Perlin
                Check.True(noise.Value("noiseType") == "simplexPerlin" || noise.Value("noiseType") == "simplexCellular" || noise.Value("noiseType") == "simplexPolkaDot", who + " noise type");

                // exactly two cheaper models further off, each further than the one before
                CfgNode lods = spread.Node("LODs");
                Check.True(lods != null && lods.Nodes.Count == 2, who + " has two LODs");
                double near = lods.Nodes[0].Number("range"), mid = lods.Nodes[1].Number("range");
                Check.True(0 < near && near < mid && mid < spread.Number("range"), who + " LOD ranges " + near + " " + mid);
                foreach (CfgNode lod in lods.Nodes) Check.True(File.Exists(FilePath(lod.Value("model") + ".mu")), who + " LOD model");
                // the buffers Parallax keeps for each level are not smaller than the level before
                CfgNode o = s.Node("Optimizations");
                Check.True(o.Number("maxRenderableObjectsLOD0") <= o.Number("maxRenderableObjectsLOD1") && o.Number("maxRenderableObjectsLOD1") <= o.Number("maxRenderableObjectsLOD2"), who + " caps");
            }
            List<string> names = new List<string>();
            foreach (CfgNode s in Kind(w.Value, "Scatter")) names.Add(s.Value("name"));
            foreach (CfgNode s in Kind(w.Value, "SharedScatter"))
            {
                string who = w.Key + " " + s.Value("name");
                Check.True(names.Contains(s.Value("parentName")), who + " stands with " + s.Value("parentName"));
                Check.True(File.Exists(FilePath(s.Value("model") + ".mu")), who + " model");
                CheckMaterial(who, s.Node("Material"));
                CfgNode lods = s.Node("Distribution").Node("LODs");
                Check.True(lods != null && lods.Nodes.Count == 2, who + " has two LODs");
                foreach (CfgNode lod in lods.Nodes) Check.True(File.Exists(FilePath(lod.Value("model") + ".mu")), who + " LOD model");
            }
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
            foreach (CfgNode s in Kind(w.Value, "Scatter"))
            {
                List<string> bare = new List<string>();
                CfgNode list = s.Node("Distribution").Node("BiomeBlacklist");
                if (list != null) foreach (KeyValuePair<string, string> v in list.Values) bare.Add(v.Value);
                foreach (string b in bare) Check.True(names.Contains(b), w.Key + " has no biome " + b);
                foreach (string wet in new[] { "Ocean", "LavaSea", "LavaLakes", "TarPools", "Calderas", "MoltenHeart", "BurningChasms" })
                    if (names.Contains(wet)) Check.True(bare.Contains(wet), w.Key + " " + s.Value("name") + " keeps " + wet + " bare");
                // something stands somewhere
                Check.True(bare.Count < names.Count || names.Count == 0, w.Key + " " + s.Value("name") + " has some ground");
            }
        }
    }

    // The deepest each world's ground is cut, as KSP.log reports it for the pack's own copies
    // ("Minimum Subdivision Level for PHA_... (MaxLevel is n)", read 2026-12-15). Stock Moho, Duna and Eeloo report 9;
    // the copies do not.
    static readonly string[] LevelEight = { "Arvund", "Azrik", "Caddoc", "Calivarn", "Cindrel", "Crevane", "Dathe", "Dreval", "Duskel", "Embrel", "Enniv",
        "Haskel", "Hollin", "Isarqe", "Ixmeru", "Kethra", "Kovarre", "Marwake", "Nemmuth", "Nimbari", "Nokta", "Oriq", "Ormune", "Penumel",
        "Quenby", "Rhasken", "Scorvik", "Skeldrin", "Skerrow", "Sorvaine", "Thalquen", "Thessryn", "Tolvane", "Torvik", "Vardusk", "Veshtal", "Voshti",
        "Wenlo", "Wyndrel", "Ysmere" };

    static int LevelInTheGame(string world)
    {
        return Array.IndexOf(LevelEight, world) >= 0 ? 8 : world == "Gelumbra" ? 9 : 10;
    }

    // Parallax places so many things per triangle of the game's ground mesh, which is cut finer on some worlds than on
    // others: a world copied from Moho stops at level 8, with triangles 16 times the size of a level 10 one. Counted
    // against level 10 everywhere, the airless worlds had an eighteenth of the rocks meant. Parallax's grid cells are
    // 1/(7*2^level) of a cube face that runs from -1 to 1, one radius to the unit, and it holds every part of the
    // face to the density at its middle, so a triangle there is half a square one radius/(7*2^level) on a side.
    public static void DensityFollowsEachWorldsGroundMesh()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        Check.True(LevelEight.Length == 40 && Scatters.Groves.Length == 61, "40 worlds at level 8 of 61");
        foreach (Grove g in Scatters.Groves)
        {
            CfgNode template = bodies["PHA_" + g.World].Node("Template");
            Check.True(template != null && template.Value("name") == Scatters.Template(g.World), g.World + " is copied from " + Scatters.Template(g.World));
            int level = LevelInTheGame(g.World);
            Check.True(Scatters.MaxLevel(Scatters.Template(g.World)) == level, g.World + " is cut to level " + level + " in the game");
            double edge = Scatters.Radius(g.World) / (7 * Math.Pow(2, level));
            Check.Near(Scatters.CellArea(g.World), edge * edge / 2, 1e-6 * edge * edge);
            foreach (Layer l in Scatters.Layers(g))
            {
                if (l.Parent != null) continue;
                int population;
                double chance;
                Scatters.Density(g.World, l, out population, out chance);
                double perSquareMetre = population * chance / (edge * edge / 2), meant = l.Fill / (l.Spacing * l.Spacing);
                Check.True(Math.Abs(perSquareMetre / meant - 1) < 0.01 || population == 1 && chance >= 0.9999, g.World + " " + l.Name + " stands " + perSquareMetre + " per m2, meant " + meant);
            }
        }
        // a rock every 16 metres or so where the noise lets them stand, a pebble cluster every 9, on Duskel too
        Grove duskel = Array.Find(Scatters.Groves, x => x.World == "Duskel");
        foreach (Layer l in Scatters.Layers(duskel))
            if (l.Name == "Boulders" || l.Name == "Underfoot")
            {
                int population;
                double chance;
                Scatters.Density("Duskel", l, out population, out chance);
                Check.True(population * chance / Scatters.CellArea("Duskel") > 1 / (l.Spacing * l.Spacing), "Duskel " + l.Name + " close enough together");
            }
    }

    // Parallax keeps room for so many of each scatter at each distance and drops the rest, any of them, so the ones a
    // player sees come and go. Each level must have room for everything that could stand in its ring if the noise
    // thinned nothing, with a quarter more for the triangles that are smaller than the average.
    public static void EveryDistanceHasRoomForAllThatStandsThere()
    {
        foreach (Grove g in Scatters.Groves)
        {
            Dictionary<string, Layer> byName = new Dictionary<string, Layer>();
            foreach (Layer l in Scatters.Layers(g)) byName[l.Name] = l;
            foreach (Layer l in Scatters.Layers(g))
            {
                string who = g.World + " " + l.Name;
                // a shared scatter is drawn from its parent's room, and its own counts are not read
                if (l.Parent != null) { Check.True(byName.ContainsKey(l.Parent), who + " shares " + l.Parent); continue; }
                double perSquareMetre = l.Fill / (l.Spacing * l.Spacing);
                double[] ring = { Math.PI * l.Near * l.Near, Math.PI * (l.Mid * l.Mid - l.Near * l.Near), Math.PI * (l.Range * l.Range - l.Mid * l.Mid) };
                int[] cap = { l.Cap0, l.Cap1, l.Cap2 };
                for (int i = 0; i < 3; i++)
                    Check.True(cap[i] >= 1.25 * perSquareMetre * ring[i], who + " level " + i + " keeps room for " + cap[i] + " of up to " + Math.Round(perSquareMetre * ring[i]));
            }
        }
    }

    public static void LivingWorldsHaveForestsClearingsAndGrass()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            Grove g = GroveOf(w.Key);
            if (!g.Living) continue;
            Dictionary<string, CfgNode> s = new Dictionary<string, CfgNode>();
            foreach (CfgNode n in Kind(w.Value, "Scatter")) s[n.Value("name")] = n;
            CfgNode a = s["Landmark"].Node("DistributionNoise"), b = s["Woods"].Node("DistributionNoise"), bush = s["Shrubs"].Node("DistributionNoise");
            // the trees stand in forests some 400 m across, both kinds in the same ones: Parallax's first octave runs at
            // twice the frequency, and the patches come out about a third of the noise's size (radius / frequency)
            double size = Scatters.Radius(g.World) / a.Number("frequency");
            Check.True(size >= 1000 && size <= 2000, w.Key + " forest noise " + size + " m, forests about a third of it");
            Check.True(a.Value("seed") == b.Value("seed") && a.Value("frequency") == b.Value("frequency") && a.Value("inverted") == "False", w.Key + " one forest noise");
            // Kept where 0.5 + 0.5n passes the cutoff: at 0.5 the forest's edge is where n is 0, and about half the land
            // is open. Parallax turns a noise over as 1 - |n|, a ridge along n = 0, so the bushes on the same noise
            // grow in a band along the forest edges, narrow enough to leave the middle of each clearing open.
            foreach (string t in new[] { "Landmark", "Woods" })
                Check.Near(s[t].Node("Distribution").Number("cutoffScale"), 0.5, 1e-9);
            Check.True(bush.Value("seed") == a.Value("seed") && bush.Value("frequency") == a.Value("frequency") && bush.Value("inverted") == "True", w.Key + " bushes along the forest edges");
            double hedge = s["Shrubs"].Node("Distribution").Number("cutoffScale");
            Check.True(hedge >= 0.8 && hedge <= 0.9, w.Key + " bushes in a band " + (1 - hedge) + " either side of the edge");
            // three shades of leaf
            List<string> pictures = new List<string>();
            foreach (string t in new[] { "Landmark", "Woods", "Thicket" }) pictures.Add(s[t].Node("Material").Value("_MainTex"));
            Check.True(pictures[0] != pictures[1] && pictures[1] != pictures[2] && pictures[0] != pictures[2], w.Key + " three shades");
            // the thicket only in the forest: every other biome of the world, as its own config lists them, is barred
            List<string> barred = new List<string>(), others = new List<string>();
            foreach (KeyValuePair<string, string> v in s["Thicket"].Node("Distribution").Node("BiomeBlacklist").Values) barred.Add(v.Value);
            List<CfgNode> biomes = new List<CfgNode>();
            ConfigTests.Bodies()[w.Key].Node("Properties").Node("Biomes").Find("Biome", biomes);
            foreach (CfgNode biome in biomes) if (biome.Value("name") != "Forest") others.Add(biome.Value("name"));
            Check.True(biomes.Count == others.Count + 1, w.Key + " has one Forest biome");
            barred.Sort(StringComparer.Ordinal);
            others.Sort(StringComparer.Ordinal);
            Check.True(string.Join(",", barred.ToArray()) == string.Join(",", others.ToArray()), w.Key + " thicket barred from " + string.Join(",", barred.ToArray()));
            // and all three of the forest's layers read the very same noise, the trees the right way up
            foreach (string t in new[] { "Woods", "Shrubs" })
                foreach (string key in new[] { "noiseType", "octaves", "lacunarity", "seed", "frequency" })
                    Check.True(s[t].Node("DistributionNoise").Value(key) == a.Value(key), w.Key + " " + t + " " + key + " as the forest's");
            Check.True(b.Value("inverted") == "False", w.Key + " woods inside the forests");
            // no trees on dry land: open grass there, and the bushes in their belts
            bool dryBare = false;
            foreach (KeyValuePair<string, string> v in s["Landmark"].Node("Distribution").Node("BiomeBlacklist").Values) dryBare |= v.Value == "Drylands" || v.Value == "Redlands";
            Check.True(dryBare, w.Key + " no trees on dry land");
            // grass round the craft, coloured by the ground, swaying, counted from the craft
            CfgNode grass = s["Grass"];
            Check.True(grass.Node("Distribution").Value("coloredByTerrain") == "True" && grass.Value("useCraftPositionForDistanceCulling") == "True", w.Key + " grass");
            Check.True(grass.Node("Distribution").Number("range") <= 100, w.Key + " grass stays near");
            Check.True(Kind(grass.Node("Material").Node("Keywords"), "").Count == 0 && grass.Node("Material").Node("Keywords").Values.Count == 3, w.Key + " grass is two-sided, swaying, and glows");
        }
    }

    // Parallax adds three times the noise seed to a unit direction in single precision before it scales the noise up to
    // the world: a seed in the hundreds rounds the ground off into blocks tens of metres wide, so every patch of things
    // ends in straight steps. Up to 10 the rounding stays near a metre on the biggest world.
    public static void PatchesHaveSmoothEdges()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
            foreach (CfgNode n in Kind(w.Value, "Scatter"))
            {
                CfgNode noise = n.Node("DistributionNoise");
                double seed = noise.Number("seed"), metres = Scatters.Radius(GroveOf(w.Key).World) / noise.Number("frequency");
                Check.True(seed >= 0 && seed <= 10, w.Key + " " + n.Value("name") + " noise seed " + seed);
                // the rounding, in metres, of a float near 1 + 3 * seed, scaled by the noise's own size
                double step = Math.Pow(2, Math.Floor(Math.Log(1 + 3 * seed, 2)) - 23) * Scatters.Radius(GroveOf(w.Key).World);
                Check.True(step < 2 && step < metres / 20, w.Key + " " + n.Value("name") + " rounds to " + step + " m in patches of " + metres + " m");
            }
    }

    // Boulders lie in fields round scattered points with bare ground between. Parallax's cellular noise never falls
    // below a half, so it thins nothing unless it is turned over (1 - n), and stock Mun keeps that above 0.65 to 0.75.
    public static void BouldersLieInFields()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            if (GroveOf(w.Key).Living) continue;
            CfgNode boulders = Kind(w.Value, "Scatter").Find(n => n.Value("name") == "Boulders");
            Check.True(boulders.Node("DistributionNoise").Value("noiseType") == "simplexCellular" && boulders.Node("DistributionNoise").Value("inverted") == "True", w.Key + " boulder fields");
            double cut = boulders.Node("Distribution").Number("cutoffScale");
            Check.True(cut >= 0.65 && cut <= 0.75, w.Key + " boulders kept above " + cut);
        }
    }

    // plants grow from the shore up: none at the water's edge, and no wide ramp reaching below it
    public static void PlantsStartAboveTheShore()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            if (!GroveOf(w.Key).Living) continue;
            foreach (CfgNode n in Kind(w.Value, "Scatter"))
            {
                CfgNode d = n.Node("Distribution");
                double low = d.Number("minAltitude") - d.Number("altitudeFadeRange") / 2;
                Check.True(low >= 0 && low <= 10, w.Key + " " + n.Value("name") + " starts at " + low + " m");
            }
        }
    }

    // stones the colour of the ground vanish into it a few hundred metres off
    public static void RocksStandOutFromTheGround()
    {
        foreach (KeyValuePair<string, CfgNode> w in Scattered())
        {
            Grove g = GroveOf(w.Key);
            if (g.Living) continue;
            Dictionary<string, double> light = new Dictionary<string, double>();
            foreach (CfgNode n in Kind(w.Value, "Scatter"))
            {
                string[] c = n.Node("Material").Value("_Color").Split(',');
                light[n.Value("name")] = (double.Parse(c[0]) + double.Parse(c[1]) + double.Parse(c[2])) / 3;
            }
            // landmarks of glass and metal are lit from inside or shine, and have a colour of their own
            bool ownStuff = Kind(w.Value, "Scatter").Find(n => n.Value("name") == "Landmark").Node("Material").Value("_MainTex").Contains("/Colossus/");
            if (!ownStuff) Check.True(light["Boulders"] < light["Landmark"] * 0.85, w.Key + " boulders darker");
            if (g.SmallGlass != null) continue;             // splinters of dark glass, lit from inside
            Check.True(light["Underfoot"] > light["Boulders"] * 1.3, w.Key + " pebbles lighter than boulders");
            if (g.Tint == null) Check.True(Math.Abs(light["Boulders"] - 1.75) > 0.3 && Math.Abs(light["Underfoot"] - 1.75) > 0.3, w.Key + " not the ground's own colour");
        }
    }

    static IEnumerable<KeyValuePair<Grove, Layer>> AllLayers()
    {
        foreach (Grove g in Scatters.Groves)
            foreach (Layer l in Scatters.Layers(g)) yield return new KeyValuePair<Grove, Layer>(g, l);
    }

    public static void ScatterConfigAndModelsAreUpToDate()
    {
        Check.True(Text().Replace("\r\n", "\n") == Scatters.Config().Replace("\r\n", "\n"), "Scatters.cfg matches Scatters.cs: run build.ps1 textures");
        foreach (KeyValuePair<Grove, Layer> gl in AllLayers())
            for (int lod = 0; lod < 3; lod++)
            {
                string name = Scatters.ModelName(gl.Key.World, gl.Value.Key, lod);
                byte[] built = Structures.Build(gl.Value.Shape, 2 - lod).Mu(name);
                string path = FilePath(Scatters.Models + name + ".mu");
                Check.True(File.Exists(path) && Same(built, File.ReadAllBytes(path)), name + ".mu matches the code: run build.ps1 textures -Only Structures");
            }
    }

    // triangles allowed for the close, middle and far model of each kind of layer
    static int[] Most(Layer l)
    {
        switch (l.Name)
        {
            case "Landmark": case "Woods": case "Thicket": return new[] { 2500, 1300, 320 };
            // one to a dozen square kilometres, the close model within 600 m; the middle one is what a craft meets, so it has all
            // the pieces of the close one
            case "Colossus": case "ColossusTrim": return new[] { 11000, 5400, 1500 };
            case "Boulders": return new[] { 700, 300, 100 };
            case "Rubble": return new[] { 700, 300, 120 };
            case "Shrubs": return new[] { 900, 400, 160 };
            case "Hanging": return new[] { 1600, 560, 200 };    // a whole swarm of stones each, and few of them: 250 middle ones at most
            case "Grass": return new[] { 80, 30, 8 };
            default: return new[] { 1600, 450, 200 };           // underfoot: drawn only within 150 m of the craft
        }
    }

    public static void ModelsAreSoundAndGetCheaperFurtherOff()
    {
        List<string> dear = new List<string>();
        foreach (KeyValuePair<Grove, Layer> gl in AllLayers())
        {
            ShapeSpec spec = gl.Value.Shape;
            int before = int.MaxValue;
            int[] most = Most(gl.Value);
            for (int lod = 0; lod < 3; lod++)
            {
                Model m = Structures.Build(spec, 2 - lod);
                string who = Scatters.ModelName(gl.Key.World, gl.Value.Key, lod);
                Check.True(m.Count >= 4 && m.Count <= most[lod], who + " has " + m.Count + " triangles, at most " + most[lod]);
                if (m.Count >= before) dear.Add(who + " (" + m.Count + ", " + spec.Kind + ")");
                before = m.Count;
                Check.True(m.Points.Count == m.Normals.Count && m.Points.Count == m.Uvs.Count, who + " arrays");
                foreach (int i in m.Triangles) Check.True(i >= 0 && i < m.Points.Count, who + " index " + i);

                double low = 1e9, high = -1e9, wide = 0;
                foreach (Vec p in m.Points)
                {
                    Check.True(!double.IsNaN(p.X + p.Y + p.Z) && !double.IsInfinity(p.X + p.Y + p.Z), who + " point");
                    // the stone that keeps a giant solid lies far under it
                    if (!(lod == 1 && spec.Part == 0 && Colossi.Is(spec.Kind) && p.Y < -spec.Size)) low = Math.Min(low, p.Y);
                    high = Math.Max(high, p.Y);
                    wide = Math.Max(wide, Math.Sqrt(p.X * p.X + p.Z * p.Z));
                }
                bool giant = gl.Value.Name.StartsWith("Colossus");
                Check.True(low <= 0.05 || spec.Part == 1, who + " floats, lowest point " + low);          // leaves hang from their tree
                Check.True(low > -(giant ? 0.75 : 0.6) * spec.Size - 1, who + " is buried, lowest point " + low);
                // rubble lies low round a landmark's foot; everything else stands up to about its size
                Check.True(high > (spec.Kind == Shape.Rubble ? 0.02 : 0.05) * spec.Size && high < 1.7 * spec.Size, who + " height " + high + " for size " + spec.Size);
                Check.True(wide < 2.2 * spec.Size, who + " width " + wide + " for size " + spec.Size);

                // the side that is drawn (by the winding) is the side that is lit (by the normals at its corners)
                for (int t = 0; t < m.Count; t++)
                {
                    int a = m.Triangles[t * 3], b = m.Triangles[t * 3 + 1], c = m.Triangles[t * 3 + 2];
                    Vec face = Vec.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]).Unit;
                    foreach (int k in new[] { a, b, c })
                    {
                        // within the crease it was shaded with, and never more than 72 degrees (a rounded lump takes a
                        // shared normal up to 70 from a face): lit from the front, not edge on
                        double turned = Math.Acos(Math.Max(-1, Math.Min(1, Vec.Dot(face, m.Normals[k])))) * 180 / Math.PI;
                        Check.True(turned < Math.Min(m.CreaseAt(k), 72) + 1e-6, who + " corner normal turned " + turned.ToString("0.0") + " degrees from its face");
                        Check.Near(m.Normals[k].Length, 1, 1e-6);
                    }
                }
            }
        }
        Check.True(dear.Count == 0, "no cheaper than the level before: " + string.Join("; ", dear.ToArray()));
    }

    // rounded where the shape is rounded: a boulder's corners share normals, a crystal's edges stay sharp
    public static void RoundThingsAreShadedRound()
    {
        Model rock = Structures.Build(new ShapeSpec { Kind = Shape.Rock, Size = 2, A = 0.8, B = 0.5, C = 0, Seed = 5 }, 2);
        int shared = 0, sharp = 0;
        Model crystal = Structures.Build(new ShapeSpec { Kind = Shape.Crystals, Size = 5, A = 0.5, B = 1, C = 0.2, Seed = 5 }, 2);
        for (int t = 0; t < rock.Count; t++)
        {
            int a = rock.Triangles[t * 3], b = rock.Triangles[t * 3 + 1], c = rock.Triangles[t * 3 + 2];
            Vec face = Vec.Cross(rock.Points[b] - rock.Points[a], rock.Points[c] - rock.Points[a]).Unit;
            if (Vec.Dot(face, rock.Normals[a]) < 0.9999) shared++;
        }
        for (int t = 0; t < crystal.Count; t++)
        {
            int a = crystal.Triangles[t * 3], b = crystal.Triangles[t * 3 + 1], c = crystal.Triangles[t * 3 + 2];
            Vec face = Vec.Cross(crystal.Points[b] - crystal.Points[a], crystal.Points[c] - crystal.Points[a]).Unit;
            if (Vec.Dot(face, crystal.Normals[a]) > 0.9999) sharp++;
        }
        Check.True(shared > rock.Count * 0.9, "a boulder is shaded round: " + shared + " of " + rock.Count);
        Check.True(sharp > crystal.Count * 0.5, "a crystal keeps its edges: " + sharp + " of " + crystal.Count);
        // Far off a lump is a plain icosahedron, its faces up to 71 degrees apart round a point and more once pushed
        // about: there too the corners at a point share one normal nearly everywhere, rather than each averaging the
        // faces near its own and leaving facet lines (a split of more than 10 degrees at a point).
        int points = 0, split = 0;
        foreach (Grove g in Scatters.Groves)
            foreach (ShapeSpec s in new[] { g.Living ? g.Bush : g.Rock })
            {
                Model far = Structures.Build(s, 0);
                Dictionary<string, List<int>> at = new Dictionary<string, List<int>>();
                for (int i = 0; i < far.Points.Count; i++)
                {
                    string key = far.Points[i].X.ToString("R") + "," + far.Points[i].Y.ToString("R") + "," + far.Points[i].Z.ToString("R");
                    List<int> list;
                    if (!at.TryGetValue(key, out list)) at[key] = list = new List<int>();
                    list.Add(i);
                }
                foreach (List<int> list in at.Values)
                {
                    if (list.Count < 3) continue;
                    points++;
                    double widest = 1;
                    foreach (int i in list) foreach (int j in list) widest = Math.Min(widest, Vec.Dot(far.Normals[i], far.Normals[j]));
                    if (widest < Math.Cos(10 * Math.PI / 180)) split++;
                }
            }
        Check.True(points > 100 && split < points * 0.15, "far lumps shaded round: " + split + " of " + points + " points split");
    }

    // the saved file, read back the way KSP reads it, with tangents that follow the picture
    public static void ModelFilesReadBack()
    {
        foreach (KeyValuePair<Grove, Layer> gl in AllLayers())
        {
            string name = Scatters.ModelName(gl.Key.World, gl.Value.Key, 0);
            Model m = Structures.Build(gl.Value.Shape, 2);
            BinaryReader r = new BinaryReader(new MemoryStream(File.ReadAllBytes(FilePath(Scatters.Models + name + ".mu"))), Encoding.UTF8);
            Check.True(r.ReadInt32() == 76543 && r.ReadInt32() == 5 && r.ReadString() == name && r.ReadString() == name, name + " header");
            r.ReadBytes(40);
            Check.True(r.ReadInt32() == 24 && r.ReadString() == "Untagged" && r.ReadInt32() == 0, name + " tag");
            Check.True(r.ReadInt32() == 7 && r.ReadInt32() == 13 && r.ReadInt32() == m.Points.Count && r.ReadInt32() == 1, name + " mesh");
            int count = m.Points.Count;
            Check.True(r.ReadInt32() == 14, name + " vertices"); r.ReadBytes(count * 12);
            Check.True(r.ReadInt32() == 15, name + " uvs"); r.ReadBytes(count * 8);
            Check.True(r.ReadInt32() == 17, name + " normals"); r.ReadBytes(count * 12);
            Check.True(r.ReadInt32() == 18, name + " tangents");
            for (int i = 0; i < count; i++)
            {
                Vec t = new Vec(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                float w = r.ReadSingle();
                Check.True(Math.Abs(t.Length - 1) < 1e-3 && Math.Abs(Vec.Dot(t, m.Normals[i])) < 1e-3 && (w == 1 || w == -1), name + " tangent " + i);
            }
            Check.True(r.ReadInt32() == 19 && r.ReadInt32() == m.Triangles.Count, name + " triangles"); r.ReadBytes(m.Triangles.Count * 4);
            Check.True(r.ReadInt32() == 22 && r.BaseStream.Position == r.BaseStream.Length, name + " ends");
        }
    }

    // Parallax's wind moves every corner by its own height, with a sharp start at _WindHeightStart, so a corner lying in
    // the middle of another triangle's edge moves away from that edge and opens a crack. Cutting faces where the
    // picture turns must leave none: every corner on an edge is a corner of the triangles on both sides of it.
    public static void PlantsHaveNoCornerInTheMiddleOfAnEdge()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            foreach (Layer l in Scatters.Layers(g))
                for (int lod = 0; lod < 3 && l.Wind; lod++)          // the giants stand still
                {
                    Model m = Structures.Build(l.Shape, lod);
                    string who = Scatters.ModelName(g.World, l.Key, 2 - lod);
                    // the points, in cells a tenth of the model across, to find those near an edge quickly
                    double reach = 0;
                    foreach (Vec p in m.Points) reach = Math.Max(reach, Math.Max(Math.Abs(p.X), Math.Max(Math.Abs(p.Y), Math.Abs(p.Z))));
                    double cell = Math.Max(1e-3, reach / 10);
                    Dictionary<string, List<Vec>> cells = new Dictionary<string, List<Vec>>();
                    HashSet<string> seen = new HashSet<string>();
                    foreach (Vec p in m.Points)
                    {
                        if (!seen.Add(p.X.ToString("R") + "," + p.Y.ToString("R") + "," + p.Z.ToString("R"))) continue;
                        string key = Math.Floor(p.X / cell) + "," + Math.Floor(p.Y / cell) + "," + Math.Floor(p.Z / cell);
                        List<Vec> list;
                        if (!cells.TryGetValue(key, out list)) cells[key] = list = new List<Vec>();
                        list.Add(p);
                    }
                    for (int t = 0; t < m.Count; t++)
                        for (int e = 0; e < 3; e++)
                        {
                            Vec a = m.Points[m.Triangles[t * 3 + e]], b = m.Points[m.Triangles[t * 3 + (e + 1) % 3]], ab = b - a;
                            double length2 = Vec.Dot(ab, ab);
                            if (length2 < 1e-12) continue;
                            for (double x = Math.Floor(Math.Min(a.X, b.X) / cell); x <= Math.Floor(Math.Max(a.X, b.X) / cell); x++)
                                for (double y = Math.Floor(Math.Min(a.Y, b.Y) / cell); y <= Math.Floor(Math.Max(a.Y, b.Y) / cell); y++)
                                    for (double z = Math.Floor(Math.Min(a.Z, b.Z) / cell); z <= Math.Floor(Math.Max(a.Z, b.Z) / cell); z++)
                                    {
                                        List<Vec> list;
                                        if (!cells.TryGetValue(x + "," + y + "," + z, out list)) continue;
                                        foreach (Vec q in list)
                                        {
                                            double s = Vec.Dot(q - a, ab) / length2;
                                            if (s <= 1e-6 || s >= 1 - 1e-6) continue;
                                            Check.True((q - (a + ab * s)).Length > 1e-7 * Math.Max(1, Math.Sqrt(length2)),
                                                       who + ": a corner at " + Where(q) + " in the middle of the edge " + Where(a) + " to " + Where(b));
                                        }
                                    }
                        }
                }
        }
    }

    static string Where(Vec p) { return "(" + p.X.ToString("0.#####") + ", " + p.Y.ToString("0.#####") + ", " + p.Z.ToString("0.#####") + ")"; }

    // Cutting a close plant where its picture turns keeps all of it: the same area, and no more open edges than it
    // had whole (a triangle left out would open a hole that the wind pulls wider, like a crack).
    public static void CuttingLeavesNoHoles()
    {
        int cutModels = 0;
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            foreach (Layer l in Scatters.Layers(g))
            {
                Model cut = Structures.Build(l.Shape, 2), whole = Structures.Build(l.Shape, 2, false);
                double areaCut, areaWhole, openCut, openWhole;
                Surface(cut, out areaCut, out openCut);
                Surface(whole, out areaWhole, out openWhole);
                string who = Scatters.ModelName(g.World, l.Key, 0);
                if (cut.Count > whole.Count) cutModels++;
                Check.True(Math.Abs(areaCut - areaWhole) <= 1e-9 * areaWhole, who + " area " + areaCut + " cut, " + areaWhole + " whole");
                Check.True(Math.Abs(openCut - openWhole) <= 1e-9 * Math.Max(1, openWhole), who + " open edges " + openCut + " m cut, " + openWhole + " m whole");
            }
        }
        Check.True(cutModels >= 30, "close plants cut where the picture turns: " + cutModels);
    }

    // a model's area, and the length of the edges only one of its triangles has (corners matched by place)
    static void Surface(Model m, out double area, out double open)
    {
        area = 0;
        Dictionary<string, int> uses = new Dictionary<string, int>();
        Dictionary<string, double> lengths = new Dictionary<string, double>();
        for (int t = 0; t < m.Count; t++)
        {
            Vec a = m.Points[m.Triangles[t * 3]], b = m.Points[m.Triangles[t * 3 + 1]], c = m.Points[m.Triangles[t * 3 + 2]];
            area += Vec.Cross(b - a, c - a).Length / 2;
            for (int e = 0; e < 3; e++)
            {
                Vec p = m.Points[m.Triangles[t * 3 + e]], q = m.Points[m.Triangles[t * 3 + (e + 1) % 3]];
                string kp = p.X.ToString("R") + "," + p.Y.ToString("R") + "," + p.Z.ToString("R");
                string kq = q.X.ToString("R") + "," + q.Y.ToString("R") + "," + q.Z.ToString("R");
                string key = string.CompareOrdinal(kp, kq) < 0 ? kp + "|" + kq : kq + "|" + kp;
                int n;
                uses.TryGetValue(key, out n);
                uses[key] = n + 1;
                lengths[key] = (q - p).Length;
            }
        }
        open = 0;
        foreach (KeyValuePair<string, int> u in uses) if (u.Value == 1) open += lengths[u.Key];
    }

    // Parallax's wind moves a corner by its height to a power, and nothing below _WindHeightStart: a start partway up
    // a plant hinges it there, everything above sliding across as a block. So plants bend from the ground, trees and
    // bushes no less than in step with height, and a tree's or bush's top moves a few hundredths of its height for
    // each unit of wind.
    public static void PlantsBendFromTheRoot()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            foreach (Layer l in Scatters.Layers(g))
            {
                string who = g.World + " " + l.Name;
                Check.True(l.WindStart <= 0.05, who + " starts to bend at " + l.WindStart + " m");
                if (l.Key != "tall" && l.Key != "woods" && l.Key != "thicket" && l.Key != "bush") continue;
                double top = Scatters.TopOf(l.Shape), moves = l.WindIntensity * Math.Pow(top, l.WindFactor);
                Check.True(l.WindFactor >= 1, who + " bends as its height to the " + l.WindFactor);
                Check.True(moves >= 0.01 * top && moves <= 0.15 * top, who + " top, " + top + " m up, moves " + moves + " m for each unit of wind");
            }
        }
    }

    // Whether a face lies on one half repeat of the picture: its place along the way the picture is laid on it (from
    // the side it faces most, as the models are painted), in repeats, with the middle of a run on the model's middle.
    static bool OneRun(Model m, int a, int b, int c)
    {
        Vec face = Vec.Cross(m.Points[b] - m.Points[a], m.Points[c] - m.Points[a]).Unit;
        double ax = Math.Abs(face.X), ay = Math.Abs(face.Y), az = Math.Abs(face.Z);
        bool up = ay >= ax && ay >= az, sideways = !up && ax >= az;
        Func<Vec, double> along = p => (sideways ? p.Z : p.X) / m.Tile + 0.25;
        double ra = along(m.Points[a]), rb = along(m.Points[b]), rc = along(m.Points[c]);
        double low = Math.Min(ra, Math.Min(rb, rc)), high = Math.Max(ra, Math.Max(rb, rc));
        double start = Math.Floor(low * 2 + 1e-6) / 2;
        return high <= start + 0.5 + 1e-6;
    }

    // Read back a model's saved tangents, one (x, y, z, w) per point.
    static float[][] SavedTangents(Model m)
    {
        byte[] mu = m.Mu("t");
        int count = m.Points.Count;
        BinaryReader r = new BinaryReader(new MemoryStream(mu), Encoding.UTF8);
        r.ReadInt32(); r.ReadInt32(); r.ReadString(); r.ReadString(); r.ReadBytes(40); r.ReadInt32(); r.ReadString(); r.ReadInt32();
        r.ReadInt32(); r.ReadInt32(); r.ReadInt32(); r.ReadInt32();
        r.ReadInt32(); r.ReadBytes(count * 12); r.ReadInt32(); r.ReadBytes(count * 8); r.ReadInt32(); r.ReadBytes(count * 12);
        r.ReadInt32();
        float[][] all = new float[count][];
        for (int i = 0; i < count; i++) all[i] = new[] { r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle() };
        return all;
    }

    // A tangent runs the way u grows across the face, so a normal map's bumps are lit from the right side. Parallax's
    // scatter shader takes the bitangent as cross(tangent, normal) * w, the other way round from Unity's own, and lays
    // the normal map's green along it; the plants' maps hold the slope up the picture (v) in green.
    public static void TangentsFollowThePicture()
    {
        Model m = new Model { Tile = 1 };
        m.Face(new Vec(0, 0, 0), new Vec(1, 0, 0), new Vec(0, 1, 0), new Vec(0, 0, 1));      // a wall facing -z: u along x, v up
        float[][] saved = SavedTangents(m);
        Vec t = new Vec(saved[0][0], saved[0][1], saved[0][2]);
        Check.Near(t.X, 1, 1e-6);
        Vec bitangent = Vec.Cross(t, m.Normals[0]) * saved[0][3];
        Check.True(bitangent.Y > 0.99, "v runs up the wall, got " + bitangent.Y);
    }

    // An atlas half is painted to and fro, so the picture turns back every half repeat. Every face of a close model
    // must lie on one run of it, its u straight across it as drawn; on every model, its tangent runs the way that u
    // grows at every corner, and its corners stay in one half of the atlas.
    public static void PlantFacesLieOnOneRunOfThePicture()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            foreach (Layer l in Scatters.Layers(g))
            {
                if (!Structures.IsLiving(l.Shape.Kind)) continue;
                for (int lod = 0; lod < 3; lod++)
                {
                    Model m = Structures.Build(l.Shape, lod);
                    float[][] saved = SavedTangents(m);
                    string who = g.World + " " + l.Name + " " + lod;
                    for (int f = 0; f < m.Count; f++)
                    {
                        int a = m.Triangles[f * 3], b = m.Triangles[f * 3 + 1], c = m.Triangles[f * 3 + 2];
                        // the way u grows across the face, from its corners' places and their u
                        Vec e1 = m.Points[b] - m.Points[a], e2 = m.Points[c] - m.Points[a];
                        double du1 = m.Uvs[b][0] - m.Uvs[a][0], du2 = m.Uvs[c][0] - m.Uvs[a][0], dv1 = m.Uvs[b][1] - m.Uvs[a][1], dv2 = m.Uvs[c][1] - m.Uvs[a][1];
                        double det = du1 * dv2 - du2 * dv1;
                        if (Math.Abs(det) < 1e-9) continue;              // the picture runs along a line on this face: nothing to light
                        Vec dPdu = (e1 * dv2 - e2 * dv1) * (1 / det), dPdv = (e2 * du1 - e1 * du2) * (1 / det);
                        foreach (int k in new[] { a, b, c })
                        {
                            Vec t = new Vec(saved[k][0], saved[k][1], saved[k][2]);
                            Check.True(Vec.Dot(t, dPdu) > 0, who + " face " + f + ": tangent against the picture");
                            // the bitangent as Parallax builds it, cross(tangent, normal) * w, runs up the picture
                            Check.True(Vec.Dot(Vec.Cross(t, m.Normals[k]) * saved[k][3], dPdv) > 0, who + " face " + f + ": bitangent against the picture");
                            // and the picture's u stays inside its atlas half
                            Check.True(m.Uvs[k][0] > 0.04 - 1e-6 && m.Uvs[k][0] < 0.96 + 1e-6, who + " u " + m.Uvs[k][0]);
                        }
                        // the three corners' u all lie in one half of the atlas
                        Check.True((m.Uvs[a][0] < 0.5) == (m.Uvs[b][0] < 0.5) && (m.Uvs[b][0] < 0.5) == (m.Uvs[c][0] < 0.5), who + " face " + f + " spans bark and leaf");
                        // and on one run of the picture: where it runs one way, u grows with the face's way across the
                        // ground at all three corners alike, so the three lie on one straight run
                        if (lod == 2) Check.True(OneRun(m, a, b, c), who + " face " + f + " crosses a turn of the picture");
                    }
                }
            }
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
        Check.True(mixes.Count == 61, "a mix for each of 61 worlds, got " + mixes.Count);
        // and every world's boulders and rubble are its own
        Dictionary<int, string> seeds = new Dictionary<int, string>();
        foreach (KeyValuePair<Grove, Layer> gl in AllLayers())
        {
            if (gl.Value.Name == "ColossusTrim") continue;           // the giant's other half, grown from the same seed
            Check.True(!seeds.ContainsKey(gl.Value.Shape.Seed) || seeds[gl.Value.Shape.Seed] == gl.Key.World + gl.Value.Key, gl.Key.World + " " + gl.Value.Name + " seed shared");
            seeds[gl.Value.Shape.Seed] = gl.Key.World + gl.Value.Key;
        }
    }

    // living worlds paint their plants from their own pictures: they have to repeat upwards without a seam
    public static void PlantPicturesRepeatUpwards()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (!g.Living) continue;
            const int w = 64, h = 64;
            for (int shade = 0; shade < 3; shade++)
            {
                byte[] p = Scatters.Atlas(g, w, h, shade);
                double seam = 0, inside = 0;
                for (int x = 0; x < w; x++)
                {
                    seam += Math.Abs(p[((h - 1) * w + x) * 4 + 1] - p[x * 4 + 1]);
                    for (int y = 0; y + 1 < h; y++) inside += Math.Abs(p[((y + 1) * w + x) * 4 + 1] - p[(y * w + x) * 4 + 1]);
                }
                Check.True(seam / w < inside / (w * (h - 1)) * 2 + 1, g.World + " seam " + seam / w + " against " + inside / (w * (h - 1)));
            }
            // the three shades differ
            byte[] a = Scatters.Atlas(g, w, h, 0), b = Scatters.Atlas(g, w, h, 1), c = Scatters.Atlas(g, w, h, 2);
            Check.True(!Same(a, b) && !Same(b, c), g.World + " shades differ");
            // the leaf bumps: flat on average, and not flat everywhere
            byte[] n = Scatters.AtlasNormals(g, w, h);
            double sx = 0, spread = 0;
            for (int i = 0; i < w * h; i++) { sx += n[i * 4 + 3] - 128; spread += Math.Abs(n[i * 4 + 3] - 128); }
            Check.True(Math.Abs(sx / (w * h)) < 12 && spread / (w * h) > 2, g.World + " leaf bumps " + sx / (w * h) + " " + spread / (w * h));
            // and they bump the way the picture does: where it lightens up the picture (v) or along it (u), the bump
            // leans back, so the map's green (the slope up v) and alpha (along u) run against the picture's rise
            double alongV = 0, alongU = 0;
            for (int y = 0; y < h; y++)
                for (int x = 1; x + 1 < w; x++)
                {
                    if ((x - 1 < w / 2) != (x + 1 < w / 2)) continue;                 // not across bark into leaf
                    double riseV = a[(((y + 1) % h) * w + x) * 4 + 1] - a[(((y + h - 1) % h) * w + x) * 4 + 1];
                    double riseU = a[(y * w + x + 1) * 4 + 1] - a[(y * w + x - 1) * 4 + 1];
                    alongV += riseV * (n[(y * w + x) * 4 + 1] - 128);
                    alongU += riseU * (n[(y * w + x) * 4 + 3] - 128);
                }
            Check.True(alongV < 0 && alongU < 0, g.World + " bumps lean the way the picture rises: " + alongV + " " + alongU);
        }
    }

    // the plant pictures, bumps and wind in the game files are the ones the code makes now
    public static void FloraPicturesAreUpToDate()
    {
        string made = Path.Combine(Path.GetTempPath(), "pxa-flora-" + System.Diagnostics.Process.GetCurrentProcess().Id);
        try
        {
            Scatters.WriteAtlases(made);
            string[] files = Directory.GetFiles(made);
            Check.True(files.Length == 4 * 10 + 3, "flora pictures made: " + files.Length);
            foreach (string f in files)
            {
                string path = FilePath("PhoenixA/Textures/PluginData/Flora/" + Path.GetFileName(f));
                Check.True(File.Exists(path) && Same(File.ReadAllBytes(f), File.ReadAllBytes(path)), Path.GetFileName(f) + " matches the code: run build.ps1 textures -Only Structures");
            }
        }
        finally { if (Directory.Exists(made)) Directory.Delete(made, true); }
    }

    // The plants sway in gusts that run on without a seam where the picture repeats. Parallax pushes them by each
    // colour as it is, one colour to each way across the ground, so the average is a lean that never moves and only
    // the spread sways them: each colour averages low, like the stock wind, spreads wide, has gusts as strong in the
    // middle of the picture as at its corners, and goes its own way.
    public static void WindRepeatsWithoutASeam()
    {
        const int size = 64;
        byte[] p = Scatters.WindPicture(size);
        double[][] channel = new double[3][];
        for (int c = 0; c < 3; c++)
        {
            double seam = 0, inside = 0, sum = 0, squares = 0;
            for (int j = 0; j < size; j++)
            {
                seam += Math.Abs(p[(j * size + size - 1) * 4 + c] - p[(j * size) * 4 + c]) + Math.Abs(p[((size - 1) * size + j) * 4 + c] - p[j * 4 + c]);
                for (int i = 0; i + 1 < size; i++) inside += Math.Abs(p[(j * size + i + 1) * 4 + c] - p[(j * size + i) * 4 + c]);
            }
            channel[c] = new double[size * size];
            for (int k = 0; k < size * size; k++) { channel[c][k] = p[k * 4 + c] / 255.0; sum += channel[c][k]; squares += channel[c][k] * channel[c][k]; }
            double mean = sum / (size * size), sd = Math.Sqrt(squares / (size * size) - mean * mean);
            Check.True(seam / (2 * size) < inside / (size * (size - 1)) * 2 + 1, "wind " + c + " seam " + seam / (2 * size) + " against " + inside / (size * (size - 1)));
            Check.True(mean > 0.2 && mean < 0.35 && sd > 0.15, "wind " + c + " averages " + mean + ", spread " + sd);
        }
        // The picture is four copies of the noise blended across it, which would leave the middle, where all four mix,
        // calmer than the edges unless the blend is evened out: half the picture round its middle, against half round
        // its corner (wrapping round), all three colours together.
        double middle = 0, corner = 0;
        for (int c = 0; c < 3; c++)
        {
            middle += Spread(channel[c], size, size / 4, size / 4, size / 2);
            corner += Spread(channel[c], size, -size / 4, -size / 4, size / 2);
        }
        Check.True(middle > 0.85 * corner, "wind as gusty in the middle, " + middle / 3 + " against " + corner / 3 + " at the corner");
        for (int c = 0; c < 3; c++)
        {
            double r = Correlation(channel[c], channel[(c + 1) % 3]);
            Check.True(Math.Abs(r) < 0.3, "wind " + c + " and " + (c + 1) % 3 + " go their own ways: " + r);
        }
    }

    static double Spread(double[] v, int size, int x0, int y0, int wide)
    {
        double sum = 0, squares = 0;
        int n = 0;
        for (int y = y0; y < y0 + wide; y++)
            for (int x = x0; x < x0 + wide; x++)
            {
                double w = v[((y % size + size) % size) * size + (x % size + size) % size];       // wrapping round
                sum += w; squares += w * w; n++;
            }
        return Math.Sqrt(Math.Max(0, squares / n - (sum / n) * (sum / n)));
    }

    static double Correlation(double[] a, double[] b)
    {
        double ma = 0, mb = 0;
        for (int i = 0; i < a.Length; i++) { ma += a[i]; mb += b[i]; }
        ma /= a.Length; mb /= b.Length;
        double ab = 0, aa = 0, bb = 0;
        for (int i = 0; i < a.Length; i++) { ab += (a[i] - ma) * (b[i] - mb); aa += (a[i] - ma) * (a[i] - ma); bb += (b[i] - mb) * (b[i] - mb); }
        return ab / Math.Sqrt(aa * bb);
    }

    static bool Same(byte[] a, byte[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    // Whatever glows of itself does so towards the light Deferred tells Parallax of, and that was Kerbol wherever you were:
    // seen in the game, the crystals of another star's world stayed dark inside. The plugin has it take the light of the
    // star there, while flying and at the Space Center.
    public static void WhatGlowsIsLitByTheStarItHas()
    {
        string code = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "SkyMods.cs"));
        Check.True(code.Contains("Patches.Field(light, \"targetLight\", typeof(Light))"), "the light Deferred tells of is found");
        Check.True(code.Contains("Patches.Before(Patches.Method(light, \"OnPreRender\", 0), typeof(SkyMods), \"BeforeDrawn\")"), "it is put right before each picture");
        Check.True(code.Contains("volume != null || drawnLight != null) LightGround(here)"), "the star's light is looked up without EVE too");
        int found = code.IndexOf("nearSun = right;", StringComparison.Ordinal), used = code.IndexOf("object lit = volume", StringComparison.Ordinal);
        Check.True(found > 0 && found < used, "and before anything of EVE's is needed");
        Check.True(code.Contains("GameScenes.FLIGHT") && code.Contains("GameScenes.SPACECENTER"), "the editors keep their own light");
    }
}
