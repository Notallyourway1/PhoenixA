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

    // Scatterer lays its haze over the whole ball of a giant seen from space. At the strength that suits the deck near the
    // clouds it hid the bands: every giant looked like one pale colour from orbit.
    public static void GiantsKeepTheirBandsUnderTheHazeFromOrbit()
    {
        int seen = 0;
        foreach (CfgNode atmo in Find(Both("Scatterer"), "Atmo"))
        {
            string body = atmo.Value("name");
            if (body != "PHA_Ignavar" && (Spec(body) == null || Spec(body).Kind != "Giant")) continue;
            seen++;
            List<CfgNode> points = Find(atmo, "Item");
            CfgNode near = null, far = null;
            foreach (CfgNode p in points)
            {
                if (far == null || p.Number("altitude") > far.Number("altitude")) far = p;
                if (p.Number("altitude") == 24000) near = p;
            }
            Check.True(near != null && near.Number("scatteringExposure") >= 0.15, body + " keeps its haze among the clouds");
            Check.True(far.Number("altitude") > Depth(body), body + " has settings for the view from above its air, highest " + far.Value("altitude"));
            Check.True(far.Number("scatteringExposure") <= 0.12, body + " haze over the ball from orbit " + far.Value("scatteringExposure"));
            Check.True(far.Number("skyExposure") >= 0.15, body + " keeps its glowing edge, " + far.Value("skyExposure"));
        }
        Check.True(seen == 12, "giants looked at, " + seen);
    }

    // how brightly the air glows by day: what it scatters, over how much air, at what exposure
    static double Glow(CfgNode atmo)
    {
        double most = 0;
        foreach (string v in atmo.Value("m_betaR").Split(',')) most = Math.Max(most, double.Parse(v, NumberStyles.Float, CultureInfo.InvariantCulture));
        return most * atmo.Number("HR") * Find(atmo, "Item")[0].Number("skyExposure");
    }

    // The texts promise orange haze, sulphur skies and a brown sky; the sky was nearly black at noon (0.010 to 0.015 by this
    // measure, where stock Eve has 0.126).
    public static void ThickAirGlowsByDay()
    {
        int seen = 0;
        foreach (CfgNode atmo in Find(Both("Scatterer"), "Atmo"))
        {
            PlanetSpec p = Spec(atmo.Value("name"));
            if (p == null || p.Air != "Thick") continue;
            seen++;
            double glow = Glow(atmo);
            Check.True(glow > 0.035 && glow < 0.13, p.Name + " sky glows " + glow.ToString("0.000"));
            // but not from orbit, where that much light drew a hard bright ring round the world
            List<CfgNode> points = Find(atmo, "Item");
            CfgNode top = points[points.Count - 1];
            Check.True(top.Number("altitude") > Depth("PHA_" + p.Name) && top.Number("skyExposure") <= 0.2, p.Name + " has a soft edge from orbit, light " + top.Value("skyExposure") + " from " + top.Value("altitude") + " m");
        }
        Check.True(seen == 4, "worlds with thick air, " + seen);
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

    // the weather itself: the one raymarched volume of each world (the high wisps are a flat sheet of their own)
    static List<CfgNode> Volumes()
    {
        List<CfgNode> found = new List<CfgNode>();
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
            if (Find(layer, "layerRaymarchedVolumeV5").Count > 0) found.Add(layer);
        return found;
    }

    public static void EveryWorldWithAirHasOneCloudLayerInsideItsAir()
    {
        List<string> clouded = new List<string>();
        foreach (CfgNode layer in Volumes())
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

    public static void EveryCloudedWorldHasOneSheetOfHighWispsAboveItsWeather()
    {
        List<string> wisped = new List<string>();
        Dictionary<string, CfgNode> weather = new Dictionary<string, CfgNode>();
        foreach (CfgNode layer in Volumes()) weather[layer.Value("body")] = layer;
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            if (Find(layer, "layerRaymarchedVolumeV5").Count > 0) continue;
            string body = layer.Value("body");
            wisped.Add(body);
            Check.True(Find(layer, "layer2D").Count == 1, body + " draws its wisps as a sheet");
            double at = layer.Number("altitude"), top = 0;
            foreach (CfgNode t in Find(weather[body], "Item")) top = Math.Max(top, t.Number("maxAltitude"));
            Check.True(at > top && at < Depth(body), body + " wisps at " + at + " stand over its weather (" + top + ") and inside its air");
            Check.True(Find(layer, "_DetailTex").Count == 1, body + " wisps have detail to them near");
        }
        OnePerWorld(wisped, "high layers");
    }

    // The wisps are one flat colour that fades in and out: the map keeps only the fade, in red at half the size, and EVE is
    // given the colour as the layer's own. Drawn the same, a third of the clouds' size on disk saved.
    public static void HighWispsTakeTheirFadeFromRedAndTheirTintFromTheLayer()
    {
        int seen = 0;
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS"))
        {
            if (Find(layer, "layerRaymarchedVolumeV5").Count > 0) continue;
            string name = layer.Value("body").Substring(4);
            CloudSpec spec = null;
            foreach (CloudSpec c in Clouds.All) if (c.Name == name) spec = c;
            Check.True(spec != null, name + " has its clouds described");
            List<CfgNode> main = Find(layer, "_MainTex");
            Check.True(main.Count == 1 && main[0].Value("alphaMask") == "ALPHAMAP_R", name + " wisps are read from red");
            byte r, g, b;
            CloudWeather.HighTint(spec, out r, out g, out b);
            string[] colour = Find(layer, "settings")[0].Value("_Color").Split(',');
            Check.True(colour.Length == 4 && int.Parse(colour[0]) == r && int.Parse(colour[1]) == g && int.Parse(colour[2]) == b,
                       name + " wisps keep their colour " + r + "," + g + "," + b + ": got " + string.Join(",", colour));
            seen++;
        }
        Check.True(seen == Clouds.All.Length, "high layers " + seen + " of " + Clouds.All.Length);
    }

    // EVE takes a picture's colours as they stand unless it is told, by "type = AlphaMap", that the picture is a map kept in
    // one channel; "alphaMask" without that it passes over. A one-channel file taken as it stands is solid, and red: seen in
    // the game, the high wisps were red streaks on a black sheet over every world.
    public static void EveIsToldWhichPicturesAreKeptInOneChannel()
    {
        int seen = 0;
        foreach (CfgNode layer in CloudObjects("EVE_CLOUDS")) seen += OneChannel(layer, layer.Value("name"));
        Check.True(seen >= 3 * Clouds.All.Length, "pictures kept in one channel: " + seen);
    }

    static int OneChannel(CfgNode n, string where)
    {
        int seen = 0;
        bool map = n.Value("type") == "AlphaMap";
        Check.True(n.Value("alphaMask") == null || map, where + " names a channel, which EVE passes over without type = AlphaMap");
        string value = n.Value("value"), file = value == null ? null : Path.Combine(TestPaths.Root, "GameData", value.Replace('/', Path.DirectorySeparatorChar) + ".dds");
        if (file != null && File.Exists(file))
        {
            byte[] head = new byte[128];
            using (FileStream s = File.OpenRead(file)) Check.True(s.Read(head, 0, 128) == 128, value + " is whole");
            if (System.Text.Encoding.ASCII.GetString(head, 84, 4) == "BC4U")
            {
                Check.True(map && n.Value("alphaMask") == "ALPHAMAP_R", where + ": " + value + " is kept in red alone and has to be read so");
                seen++;
            }
        }
        foreach (CfgNode child in n.Nodes) seen += OneChannel(child, where + " " + child.Name);
        return seen;
    }

    public static void EveryStormySkyDriftsRoundItsStorms()
    {
        int seen = 0;
        foreach (CfgNode layer in Volumes())
        {
            string name = layer.Value("body").Substring(4);
            CloudSpec spec = null;
            foreach (CloudSpec c in Clouds.All) if (c.Name == name) spec = c;
            if (spec == null || (spec.Style != "Water" && spec.Style != "Dust")) continue;
            List<CfgNode> flows = Find(layer, "flowMap");
            Check.True(flows.Count == 1 && Find(flows[0], "texture")[0].Value("value") == "PhoenixA/Textures/PluginData/Clouds/" + name + "_Flow",
                       name + " has its own winds");
            double speed = flows[0].Number("speed");
            Check.True(speed > 0 && speed <= 0.1, name + " loop rate " + speed);
            seen++;
        }
        Check.True(seen >= 10, "stormy and dusty skies " + seen);
    }

    // anticlockwise on the globe in the north, clockwise in the south, the same way the arms were wound, so that they trail.
    // The map is mirrored on the globe, so "along" (towards higher columns) is west there.
    public static void TheWindRunsRoundEveryStormTheRightWay()
    {
        int storms = 0;
        foreach (CloudSpec c in Clouds.All)
        {
            foreach (Cyclone s in c.Cyclones)
            {
                Check.True(s.Spin == (s.Y >= 0 ? 1 : -1), c.Name + " storm turns with its half of the world");
                // just north of the eye the wind of an anticlockwise storm blows west, which is along the map
                double step = s.Radius * 0.35;
                double x = s.X * Math.Cos(step) + s.Nx * Math.Sin(step), y = s.Y * Math.Cos(step) + s.Ny * Math.Sin(step),
                       z = s.Z * Math.Cos(step) + s.Nz * Math.Sin(step), along, north;
                CloudWeather.Wind(c, x, y, z, out along, out north);
                Check.True(along * s.Spin > 0.2, c.Name + " wind " + along.ToString("F2") + " north of a storm turning " + s.Spin);
                storms++;
            }
        }
        Check.True(storms > 60, "storms " + storms);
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
            if (template.Count > 0 && template[0].Value("name") == "Jool" && !giants.Contains(layer.Value("body"))) giants.Add(layer.Value("body"));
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
        Check.True(giants.Count == 12, "twelve giants have clouds, " + giants.Count);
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
        foreach (CfgNode layer in Volumes())
        {
            List<CfgNode> template = Find(bodies[layer.Value("body")], "Template");
            if (template.Count > 0 && template[0].Value("name") == "Jool") decks.Add(layer);
        }
        Check.True(decks.Count == 12, "twelve giant decks, " + decks.Count);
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

    // Marched in longer steps the decks came out speckled: the few samples a pixel gets land differently every frame.
    public static void GiantDecksAreMarchedFinelyEnoughNotToSpeckle()
    {
        foreach (CfgNode deck in GiantDecks())
        {
            List<CfgNode> march = Find(deck, "raymarchingSettings");
            string body = deck.Value("body");
            Check.True(march.Count == 1, body + " says how it is marched");
            double step = march[0].Number("baseStepSize"), most = march[0].Number("maxStepSize"), grows = march[0].Number("adaptiveStepSizeFactor");
            Check.True(step <= 400 && most <= 1500 && grows <= 0.0018, body + " marched in steps of " + step + " to " + most + ", growing " + grows);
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
        foreach (CfgNode layer in Volumes())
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
