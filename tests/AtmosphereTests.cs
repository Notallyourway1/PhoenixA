using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixTex;

// Configs/Scatterer.cfg and Configs/Clouds.cfg: air, sea and cloud for the pack's worlds, for people who have Scatterer
// and the volumetric EVE. Both mods skip a body they cannot find without a word, so names are checked here.
public static class AtmosphereTests
{
    // world -> the star that lights it, and the depth of the air its template gives it (metres)
    static readonly Dictionary<string, string> Star = Skies();

    // the first six worlds with air, and every outer one by the star that lights it
    static Dictionary<string, string> Skies()
    {
        Dictionary<string, string> d = new Dictionary<string, string>
        {
            { "PHA_Ignavar", "PhoenixA" }, { "PHA_Nidelle", "PhoenixA" }, { "PHA_Cinerath", "PhoenixA" },
            { "PHA_Quillara", "PHA_R1" }, { "PHA_Brevane", "PHA_R2" }, { "PHA_Aldwen", "PHA_W1" }
        };
        foreach (PlanetSpec p in ModConfigs.OuterWorlds())
            if (ModConfigs.HasAir(p)) d.Add("PHA_" + p.Name, ModConfigs.Sun(p));
        return d;
    }

    static PlanetSpec Spec(string body)
    {
        foreach (PlanetSpec p in Systems.Planets) if ("PHA_" + p.Name == body) return p;
        return null;
    }

    // how deep the air is that its template world gives it
    static double Depth(string body)
    {
        if (body == "PHA_Nidelle" || body == "PHA_Cinerath") return 50000;
        PlanetSpec p = Spec(body);
        if (p == null || p.Kind == "Giant") return 200000;
        return p.Air == "Thick" ? 90000 : 50000;
    }

    static bool HasSea(string body) { return body == "PHA_Nidelle" || (Spec(body) != null && Spec(body).Kind == "Temperate"); }

    // the hand-written file and the generated one beside it, read as one
    static CfgNode Both(string name)
    {
        CfgNode first = File_(name + ".cfg");
        first.Nodes.AddRange(File_(name + "_Outer.cfg").Nodes);
        return first;
    }

    static string Configs { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs"); } }

    // "mod" is in the node's :NEEDS[...] list
    public static bool Needs(string node, string mod)
    {
        int at = node.IndexOf(":NEEDS[", StringComparison.Ordinal);
        if (at < 0) return false;
        string list = node.Substring(at + 7, node.IndexOf(']', at) - at - 7);
        return Array.IndexOf(list.Split(','), mod) >= 0;
    }

    static CfgNode File_(string name)
    {
        string path = Path.Combine(Configs, name);
        Check.True(File.Exists(path), name + " exists");
        return CfgNode.Parse(File.ReadAllText(path), name);
    }

    static void All(CfgNode node, string name, List<CfgNode> into)
    {
        foreach (CfgNode n in node.Nodes)
        {
            if (n.Name == name || n.Name.StartsWith(name + ":")) into.Add(n);
            All(n, name, into);
        }
    }

    static List<CfgNode> Find(CfgNode root, string name)
    {
        List<CfgNode> found = new List<CfgNode>();
        All(root, name, found);
        return found;
    }

    static void OnePerWorld(IEnumerable<string> got, string what)
    {
        List<string> a = new List<string>(got), b = new List<string>(Star.Keys);
        a.Sort(StringComparer.Ordinal);
        b.Sort(StringComparer.Ordinal);
        Check.True(string.Join(",", a.ToArray()) == string.Join(",", b.ToArray()), what + " for " + string.Join(",", a.ToArray()));
    }

    public static void EveryWorldWithAirIsInScatterersListUnderItsOwnStar()
    {
        CfgNode cfg = Both("Scatterer");
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        List<CfgNode> lists = new List<CfgNode>();
        foreach (CfgNode n in cfg.Nodes)
        {
            Check.True(Needs(n.Name, "Scatterer"), n.Name + " needs Scatterer");
            if (n.Name.StartsWith("@Scatterer_planetsList")) lists.Add(n);
        }
        Check.True(lists.Count == 2, "each file adds to the planets list once");
        List<string> listed = new List<string>();
        List<CfgNode> entries = Find(lists[0], "Item");
        entries.AddRange(Find(lists[1], "Item"));
        foreach (CfgNode item in entries)
        {
            string name = item.Value("celestialBodyName");
            if (name == null) continue;
            listed.Add(name);
            Check.True(item.Value("transformName") == name, name + " transform");
            Check.True(Star.ContainsKey(name) && item.Value("mainSunCelestialBody") == Star[name], name + " is lit by its own star");
            Check.True(item.Value("hasOcean") == (HasSea(name) ? "True" : "False"), name + " ocean flag");
            foreach (CfgNode casters in item.Nodes)
                foreach (KeyValuePair<string, string> v in casters.Values)
                    if (v.Key == "Item") Check.True(bodies.ContainsKey(v.Value), name + " eclipse caster " + v.Value);
        }
        OnePerWorld(listed, "planets list entries");
    }

    public static void EveryListedWorldHasAnAtmosphereAndNidelleItsSea()
    {
        CfgNode cfg = Both("Scatterer");
        List<string> air = new List<string>();
        foreach (CfgNode atmo in Find(cfg, "Atmo"))
        {
            air.Add(atmo.Value("name"));
            Check.True(atmo.Number("HR") > atmo.Number("HM") && atmo.Number("HM") > 0, atmo.Value("name") + " scale heights");
            Check.True(Find(atmo, "Item").Count > 0, atmo.Value("name") + " has altitude settings");
        }
        OnePerWorld(air, "atmospheres");
        List<string> seas = new List<string>(), wet = new List<string>();
        foreach (string world in Star.Keys) if (HasSea(world)) wet.Add(world);
        foreach (CfgNode sea in Find(cfg, "Ocean"))
        {
            seas.Add(sea.Value("name"));
            // the sea's light pattern is our own file
            string caustics = sea.Value("causticsTexturePath");
            Check.True(caustics != null && caustics.StartsWith("PhoenixA/"), "own caustics, " + caustics);
            Check.True(File.Exists(Path.Combine(TestPaths.Root, "GameData", caustics.Replace('/', Path.DirectorySeparatorChar))), "caustics file");
        }
        seas.Sort(StringComparer.Ordinal);
        wet.Sort(StringComparer.Ordinal);
        Check.True(string.Join(",", seas.ToArray()) == string.Join(",", wet.ToArray()), "seas for " + string.Join(",", seas.ToArray()));
    }

    public static void TheCausticPatternRepeatsWithoutAnEdge()
    {
        for (int i = 0; i < 64; i++)
        {
            double t = (i + 0.5) / 64;
            Check.Near(Clouds.Caustic(0, t, 8, 4101), Clouds.Caustic(1, t, 8, 4101), 1e-9);
            Check.Near(Clouds.Caustic(t, 0, 8, 4101), Clouds.Caustic(t, 1, 8, 4101), 1e-9);
        }
    }

    static List<CfgNode> CloudObjects(string block)
    {
        List<CfgNode> found = new List<CfgNode>();
        foreach (CfgNode n in Both("Clouds").Nodes)
        {
            Check.True(Needs(n.Name, "EnvironmentalVisualEnhancements"), n.Name + " needs EVE");
            if (n.Name.StartsWith(block)) found.AddRange(Find(n, "OBJECT"));
        }
        return found;
    }

    public static void EveryWorldWithAirHasOneCloudLayerInsideItsAir()
    {
        List<string> clouded = new List<string>();
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            string body = layer.Value("body");
            clouded.Add(body);
            List<CfgNode> types = Find(layer, "Item");
            Check.True(types.Count >= 1, body + " has cloud types");
            double depth = Depth(body);
            foreach (CfgNode t in types)
            {
                double low = t.Number("minAltitude"), high = t.Number("maxAltitude");
                Check.True(low < high && high < depth && low > -30000, body + " " + t.Value("typeName") + " altitudes " + low + ".." + high);
            }
        }
        OnePerWorld(clouded, "cloud layers");
    }

    // EVE hangs clouds on a body's terrain object. A gas giant has none, and without a stand-in listed under
    // PQS_MANAGER its clouds are never drawn: the log only says "PQS is null somehow".
    public static void EveryCloudedGasGiantHasAStandInForItsTerrain()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        List<string> giants = new List<string>(), listed = new List<string>();
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            List<CfgNode> template = Find(bodies[layer.Value("body")], "Template");
            if (template.Count > 0 && template[0].Value("name") == "Jool") giants.Add(layer.Value("body"));
        }
        foreach (CfgNode o in CloudObjects("PQS_MANAGER"))
        {
            listed.Add(o.Value("body"));
            Check.True(o.Number("deactivateDistance") > 0, o.Value("body") + " has a distance");
            // the optional override moves the depth at which a ship is lost: not something a cloud should change
            Check.True(Find(o, "overrideKillSphere").Count == 0, o.Value("body") + " keeps the game's own crush depth");
        }
        giants.Sort(StringComparer.Ordinal);
        listed.Sort(StringComparer.Ordinal);
        Check.True(giants.Count == 11, "eleven giants have clouds, " + giants.Count);
        Check.True(string.Join(",", listed.ToArray()) == string.Join(",", giants.ToArray()),
                   "stand-ins for [" + string.Join(",", listed.ToArray()) + "], clouded giants [" + string.Join(",", giants.ToArray()) + "]");
    }

    public static void CloudsUseOnlyOurOwnTexturesAndTheyExist()
    {
        List<string> used = new List<string>();
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS")) TextureValues(layer, used);
        Check.True(used.Count >= 2 * Star.Count, "each layer names its maps, " + used.Count);
        foreach (string path in used)
        {
            Check.True(path.StartsWith("PhoenixA/"), "our own texture: " + path);
            // flow maps are .truecolor: a PNG under a name that keeps the game from compressing it
            string file = Path.Combine(TestPaths.Root, "GameData", path.Replace('/', Path.DirectorySeparatorChar));
            Check.True(File.Exists(file + (path.EndsWith("_Flow") ? ".truecolor" : ".dds")), "texture file for " + path);
        }
    }

    static List<CfgNode> GiantDecks()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        List<CfgNode> decks = new List<CfgNode>();
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            List<CfgNode> template = Find(bodies[layer.Value("body")], "Template");
            if (template.Count > 0 && template[0].Value("name") == "Jool") decks.Add(layer);
        }
        Check.True(decks.Count == 11, "eleven giant decks, " + decks.Count);
        return decks;
    }

    static CfgNode Towers(CfgNode deck)
    {
        foreach (CfgNode t in Find(deck, "Item")) if (t.Value("typeName") == "Towers") return t;
        throw new Exception(deck.Value("body") + " has no Towers");
    }

    public static void EveryGiantDeckDriftsByItsOwnFlowMap()
    {
        foreach (CfgNode deck in GiantDecks())
        {
            string body = deck.Value("body");
            List<CfgNode> flows = Find(deck, "flowMap");
            Check.True(flows.Count == 1, body + " has one flow map");
            Check.True(Find(flows[0], "texture")[0].Value("value") == "PhoenixA/Textures/PluginData/Clouds/" + body.Substring(4) + "_Flow",
                       body + " uses its own");
            double speed = flows[0].Number("speed"), displacement = flows[0].Number("displacement");
            Check.True(speed > 0 && speed <= 0.1, body + " loop rate " + speed);
            // EVE's author: about the size of the noise it carries, or the cloud visibly stretches and snaps back
            double tiling = Towers(deck).Number("baseNoiseTiling");
            Check.True(displacement >= 0.5 * tiling && displacement <= 1.5 * tiling, body + " carries " + displacement);
        }
    }

    public static void EveryGiantDeckFlashesWithLightningWeDefine()
    {
        Dictionary<string, CfgNode> configs = new Dictionary<string, CfgNode>();
        foreach (CfgNode o in CloudObjects("EVE_LIGHTNING_CONFIG")) configs[o.Value("name")] = o;
        foreach (CfgNode deck in GiantDecks())
        {
            string body = deck.Value("body");
            List<CfgNode> uses = Find(deck, "lightning");
            Check.True(uses.Count == 1 && configs.ContainsKey(uses[0].Value("lightningConfig") ?? ""), body + " names a lightning we define");
            CfgNode bolt = configs[uses[0].Value("lightningConfig")], towers = Towers(deck);
            // EVE only strikes where there is cloud at this height
            double at = bolt.Number("spawnAltitude");
            Check.True(at > towers.Number("minAltitude") && at < towers.Number("maxAltitude"), body + " strikes inside its towers, " + at);
            Check.True(bolt.Number("spawnChancePerSecond") > 0, body + " strikes at all");
            Check.True(towers.Number("lightningFrequency") > 0, body + " towers flash");
            foreach (CfgNode t in Find(deck, "Item"))
                Check.True(t.Number("lightningFrequency") <= towers.Number("lightningFrequency"), body + " flashes mostly in the towers");
        }
        foreach (CfgNode bolt in configs.Values)
        {
            Check.True(bolt.Value("lightningSheetCount") == "4,3", "the sheet is 4 by 3");
            Check.True(bolt.Number("boltWidth") == bolt.Number("boltHeight"), "square cells are drawn square");
            Check.True(Find(bolt, "boltTexture")[0].Value("value") == "PhoenixA/Textures/PluginData/Clouds/LightningBolts", "our own bolts");
        }
    }

    public static void TheShippedModConfigsAreWhatTheGeneratorWrites()
    {
        foreach (KeyValuePair<string, string> file in ModConfigs.All())
            Check.True(File.ReadAllText(Path.Combine(Configs, file.Key)) == file.Value, file.Key + " is stale: run build.ps1 textures");
    }

    public static void RockyStormsStrikeInsideTheirOwnCloud()
    {
        Dictionary<string, CfgNode> bolts = new Dictionary<string, CfgNode>();
        foreach (CfgNode o in CloudObjects("EVE_LIGHTNING_CONFIG")) bolts[o.Value("name")] = o;
        int stormy = 0;
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            string body = layer.Value("body");
            if (Spec(body) == null || !Spec(body).Storms) continue;
            List<CfgNode> uses = Find(layer, "lightning");
            Check.True(uses.Count == 1 && bolts.ContainsKey(uses[0].Value("lightningConfig") ?? ""), body + " names a lightning we define");
            double at = bolts[uses[0].Value("lightningConfig")].Number("spawnAltitude");
            bool inside = false;
            foreach (CfgNode type in Find(layer, "Item"))
                if (type.Value("lightningFrequency") != null && at > type.Number("minAltitude") && at < type.Number("maxAltitude")) inside = true;
            Check.True(inside, body + " strikes inside a cloud that flashes, at " + at);
            stormy++;
        }
        Check.True(stormy >= 5, "living worlds with storms, " + stormy);
    }

    static void TextureValues(CfgNode node, List<string> into)
    {
        foreach (KeyValuePair<string, string> v in node.Values)
            if (v.Value.Contains("/Textures/") || v.Key == "value" || v.Key.EndsWith("Tex")) into.Add(v.Value);
        foreach (CfgNode n in node.Nodes) TextureValues(n, into);
    }

    public static void MoonsAndPlanetsShadowEachOther()
    {
        List<string> pairs = new List<string>();
        foreach (CfgNode o in CloudObjects("EVE_SHADOWS"))
            foreach (KeyValuePair<string, string> v in o.Values)
                if (v.Key == "caster") pairs.Add(o.Value("body") + "<" + v.Value);
        foreach (string p in new[] { "PHA_Ignavar<PHA_Nidelle", "PHA_Nidelle<PHA_Ignavar", "PHA_Gelumbra<PHA_Ignavar",
                                     "PHA_Scorvik<PHA_Ignavar", "PHA_Quillara<PHA_Dreval", "PHA_Dreval<PHA_Quillara" })
            Check.True(pairs.Contains(p), "shadow " + p);
    }

    public static void CloudMapsWrapRoundAndCoverTheRightShareOfTheSky()
    {
        List<string> names = new List<string>();
        foreach (CloudSpec c in Clouds.All)
        {
            names.Add("PHA_" + c.Name);
            double sum = 0, clear = 0, seam = 0, near = 0;
            const int W = 128, H = 64;
            for (int j = 0; j < H; j++)
            {
                double x, y, z;
                double[] row = new double[W];
                for (int i = 0; i < W; i++)
                {
                    Maps.Direction(i, j, W, H, out x, out y, out z);
                    row[i] = Clouds.Coverage(c, x, y, z);
                    Check.True(row[i] >= 0 && row[i] <= 1, c.Name + " coverage in 0..1");
                    sum += row[i];
                    if (row[i] < 0.05) clear++;
                }
                seam += Math.Abs(row[0] - row[W - 1]);
                for (int i = 1; i < W; i++) near += Math.Abs(row[i] - row[i - 1]) / (W - 1);
            }
            double mean = sum / (W * H);
            Check.True(mean > c.Least && mean < c.Most, c.Name + " mean cover " + mean.ToString("F2", CultureInfo.InvariantCulture));
            // across the date line the map changes no faster than anywhere else
            Check.True(seam < 2 * near + 0.5, c.Name + " no seam at the date line, " + (seam / H).ToString("F2", CultureInfo.InvariantCulture) + " against " + (near / H).ToString("F2", CultureInfo.InvariantCulture));
            if (c.Name == "Nidelle" || c.Name == "Cinerath") Check.True(clear / (W * H) > 0.1, c.Name + " has open sky");
        }
        OnePerWorld(names, "cloud maps");
    }
}
