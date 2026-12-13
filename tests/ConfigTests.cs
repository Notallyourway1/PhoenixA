using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixTex;

// Minimal reader for KSP config files, enough to check the pack's invariants.
public class CfgNode
{
    public string Name;
    public readonly List<KeyValuePair<string, string>> Values = new List<KeyValuePair<string, string>>();
    public readonly List<CfgNode> Nodes = new List<CfgNode>();

    public string Value(string key)
    {
        foreach (KeyValuePair<string, string> v in Values) if (v.Key == key) return v.Value;
        return null;
    }

    public double Number(string key)
    {
        string s = Value(key);
        if (s == null) throw new Exception(Name + " lacks " + key);
        return double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    public CfgNode Node(string name)
    {
        foreach (CfgNode n in Nodes) if (n.Name == name) return n;
        return null;
    }

    public void Find(string name, List<CfgNode> into)
    {
        foreach (CfgNode n in Nodes)
        {
            if (n.Name == name) into.Add(n);
            n.Find(name, into);
        }
    }

    public static CfgNode Parse(string text, string file)
    {
        CfgNode root = new CfgNode();
        Stack<CfgNode> stack = new Stack<CfgNode>();
        stack.Push(root);
        string pending = null;
        foreach (string raw in text.Split('\n'))
        {
            string line = raw;
            int comment = line.IndexOf("//", StringComparison.Ordinal);
            if (comment >= 0) line = line.Substring(0, comment);
            line = line.Trim();
            while (line.Length > 0)
            {
                if (line[0] == '{')
                {
                    CfgNode n = new CfgNode();
                    n.Name = pending;
                    if (pending == null) throw new Exception(file + ": brace without a node name");
                    pending = null;
                    stack.Peek().Nodes.Add(n);
                    stack.Push(n);
                    line = line.Substring(1).Trim();
                }
                else if (line[0] == '}')
                {
                    if (stack.Count == 1) throw new Exception(file + ": extra closing brace");
                    stack.Pop();
                    line = line.Substring(1).Trim();
                }
                else
                {
                    int eq = line.IndexOf('=');
                    int brace = line.IndexOfAny(new char[] { '{', '}' });
                    if (eq >= 0 && (brace < 0 || eq < brace))
                    {
                        string value = line.Substring(eq + 1).Trim();
                        stack.Peek().Values.Add(new KeyValuePair<string, string>(line.Substring(0, eq).Trim(), value));
                        line = "";
                    }
                    else if (brace >= 0)
                    {
                        pending = line.Substring(0, brace).Trim();
                        line = line.Substring(brace);
                    }
                    else { pending = line; line = ""; }
                }
            }
        }
        if (stack.Count != 1) throw new Exception(file + ": unclosed brace");
        return root;
    }
}

public static class ConfigTests
{
    const double HorizonRadius = 2.954e13;
    const double Kpc = 3.0857e19;

    static string Pack { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA"); } }

    public static List<CfgNode> All(string nodeName)
    {
        List<CfgNode> found = new List<CfgNode>();
        string dir = Path.Combine(Pack, "Configs");
        Check.True(Directory.Exists(dir), "config folder exists");
        foreach (string f in Directory.GetFiles(dir, "*.cfg", SearchOption.AllDirectories))
            CfgNode.Parse(File.ReadAllText(f), Path.GetFileName(f)).Find(nodeName, found);
        return found;
    }

    // Our bodies exist only with Singularity and KopernicusExpansion. Nothing written for them may load without both.
    public static void EverythingForOurBodiesNeedsTheModsThatMakeThem()
    {
        List<string> ungated = new List<string>();
        foreach (string folder in new[] { "Configs", "ScaledDecorator" })
        {
            string dir = Path.Combine(Pack, folder);
            if (!Directory.Exists(dir)) continue;
            foreach (string f in Directory.GetFiles(dir, "*.cfg"))
                foreach (CfgNode top in CfgNode.Parse(File.ReadAllText(f), Path.GetFileName(f)).Nodes)
                {
                    // the plugin's own settings, and a patch that only edits Singularity objects that already exist
                    if (top.Name.StartsWith("PHOENIX_") || top.Name.StartsWith("@Singularity:")) continue;
                    if (!top.Name.Contains("Singularity") || !top.Name.Contains("KopernicusExpansion"))
                        ungated.Add(Path.GetFileName(f) + " " + top.Name);
                }
        }
        Check.True(ungated.Count == 0, "loads without our bodies: " + string.Join("; ", ungated.ToArray()));
    }

    public static Dictionary<string, CfgNode> Bodies()
    {
        Dictionary<string, CfgNode> d = new Dictionary<string, CfgNode>();
        // only Kopernicus makes bodies: other mods' configs use "Body" nodes too (Parallax's terrain)
        foreach (string f in Directory.GetFiles(Path.Combine(Pack, "Configs"), "*.cfg", SearchOption.AllDirectories))
            foreach (CfgNode top in CfgNode.Parse(File.ReadAllText(f), Path.GetFileName(f)).Nodes)
                if (top.Name.StartsWith("@Kopernicus"))
                    foreach (CfgNode b in top.Nodes)
                        if (b.Name == "Body") d.Add(b.Value("name"), b);     // Add throws on duplicates
        Check.True(d.Count == 129, "129 bodies, got " + d.Count);
        return d;
    }

    static double Radius(CfgNode b) { return b.Node("Properties").Number("radius"); }
    static double Soi(CfgNode b) { return b.Node("Properties").Number("sphereOfInfluence"); }
    static double Sma(CfgNode b) { return b.Node("Orbit").Number("semiMajorAxis"); }
    static string Parent(CfgNode b) { return b.Node("Orbit").Value("referenceBody"); }

    static Dictionary<string, double> Existing()
    {
        Dictionary<string, double> d = new Dictionary<string, double>();
        foreach (string line in File.ReadAllLines(Path.Combine(TestPaths.Root, "tests", "existing-bodies.txt")))
        {
            string[] f = line.Split('|');
            if (f.Length < 3) continue;
            double a;
            double.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out a);
            d[f[0]] = a;
        }
        Check.True(d.Count > 400, "existing body list loaded");
        return d;
    }

    public static void NamesAndIndicesCannotDisturbExistingBodies()
    {
        Dictionary<string, double> existing = Existing();
        List<int> indices = new List<int>();
        foreach (KeyValuePair<string, CfgNode> b in Bodies())
        {
            Check.True(!existing.ContainsKey(b.Key), b.Key + " is not already taken");
            int index = (int)b.Value.Number("requestedFlightGlobalsIndex");
            Check.True(index >= 7300, b.Key + " sorts after every existing body");
            Check.True(!indices.Contains(index), b.Key + " index is unique");
            indices.Add(index);
            Check.True(b.Value.Value("cacheFile").StartsWith("PhoenixA/Cache/"), b.Key + " cache file");
            Check.True(b.Value.Value("identifier") == "PhoenixA/" + b.Key, b.Key + " identifier");
        }
    }

    // Coined names, checked against the installed mods and a web search on 2026-12-08.
    public static void WorldsCarryTheirOwnNames()
    {
        string wanted = "A1 Gate,Aldwen,Amber Gate,Arvund,Azrik,Azure Gate,Belune,Brevane,Brisael,C1 Gate,Caddoc,Calivarn,Calivarn Gate,Cindrel,Cinerath,Cinerath Gate,Corrim,Corvenne,Crimson Gate,Dathe,Delvaro,Dreval,Duskel,Embrel,Enniv,F1 Gate,F2 Gate,Faruna,Gelumbra,Ghorran,Gold Gate,Gresk,Haskel,Hethrin,Hollin,Ignavar,Ignavar Home Gate,Ignavar Tour Gate,Irrel,Isarqe,Ixmeru,Jade Gate,K1 Gate,K2 Gate,K3 Gate,Kethra,Lumeth,M2 Gate,M3 Gate,M4 Gate,Maelith,Marwake,Maubrel,Morvath,Nemmuth,Nidelle,Nimbari,Nokta,Olvarre,Oriq,Ormune,Ostrey,P1 Gate,PXA-A1,PXA-C1,PXA-D1,PXA-D2,PXA-D3,PXA-D4,PXA-E1,PXA-E1b,PXA-F1,PXA-F2,PXA-G1,PXA-K1,PXA-K2,PXA-K3,PXA-M1,PXA-M2,PXA-M3,PXA-M4,PXA-P1,PXA-R1,PXA-R2,PXA-R3,PXA-S1,PXA-S2,PXA-S3,PXA-S4,PXA-S5,PXA-V1,PXA-W1,PXA-X1,PXA-X1b,PXA-Y1,PXA-Y2,Pellorin,Phoenix A,Phoenix A Gate,Quenby,Quillara,R1 Gate,R2 Gate,R3 Gate,Rukmar,S5 Gate,Scorvik,Sivrane,Skeldrin,Skerrow,Solvash,Sorvaine,Thalquen,Tolvane,Torvik,Vandrel,Veshtal,Vigilorn,Vigilorn Gate,Violet Gate,Voshti,W1 Gate,Wenlo,Wyndrel,Y1 Gate,Y2 Gate,Yselde,Ysmere,Zephrine";
        Dictionary<string, double> existing = Existing();
        List<string> names = new List<string>();
        foreach (CfgNode b in Bodies().Values)
        {
            string shown = b.Node("Properties").Value("displayName");
            Check.True(shown.EndsWith("^N"), shown + " has the name tag");
            shown = shown.Substring(0, shown.Length - 2);
            if (b.Node("Wormhole") != null && shown.Contains(" (to ")) shown = shown.Substring(0, shown.IndexOf(" (to ", StringComparison.Ordinal));   // checked below
            Check.True(!existing.ContainsKey(shown), shown + " is not an installed body");
            names.Add(shown);
        }
        names.Sort(StringComparer.Ordinal);
        Check.True(string.Join(",", names.ToArray()) == wanted, "names are " + string.Join(",", names.ToArray()));
    }

    public static void EverySphereOfInfluenceIsExplicitAndSensible()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (KeyValuePair<string, CfgNode> b in bodies)
        {
            double soi = Soi(b.Value), a = Sma(b.Value);
            double ecc = b.Value.Node("Orbit").Number("eccentricity");
            Check.True(soi > Radius(b.Value), b.Key + " SOI is outside its surface");
            string parent = Parent(b.Value);
            if (bodies.ContainsKey(parent))
            {
                Check.True(a * (1 - ecc) - soi > Radius(bodies[parent]), b.Key + " SOI does not swallow its parent's surface");
                Check.True(a * (1 + ecc) + soi < Soi(bodies[parent]), b.Key + " stays inside its parent's SOI");
            }
            else if (parent == "Kerbin")
            {
                Check.True(a + soi < 84159286, b.Key + " inside Kerbin's SOI");
                Check.True(a - soi > 47000000 + 2429559, b.Key + " clear of Minmus");
            }
            else Check.True(parent == "Sun" && b.Key == "PhoenixA", b.Key + " has an unexpected parent " + parent);
        }
    }

    public static void SiblingSpheresDoNotOverlap()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (CfgNode a in bodies.Values)
            foreach (CfgNode b in bodies.Values)
            {
                if (a == b || Parent(a) != Parent(b)) continue;
                if (a.Node("ScaledVersion").Value("type") == "Star" || b.Node("ScaledVersion").Value("type") == "Star") continue;
                Check.True(Math.Abs(Sma(a) - Sma(b)) > Soi(a) + Soi(b),
                           a.Value("name") + " and " + b.Value("name") + " overlap");
            }
    }

    public static void PhoenixAIsFarFromEveryModdedSystem()
    {
        double farthest = 0;
        foreach (double a in Existing().Values) farthest = Math.Max(farthest, a);
        CfgNode bh = Bodies()["PhoenixA"];
        Check.True(Sma(bh) >= 5 * farthest, "at least five times the farthest body");
        Check.True(Sma(bh) - Soi(bh) > 2 * farthest, "its SOI stays far away too");
    }

    public static void BlackHoleHasTheRealProportions()
    {
        CfgNode bh = Bodies()["PhoenixA"];
        Check.Near(Radius(bh), HorizonRadius, HorizonRadius * 0.001);
        Check.Near(bh.Node("Properties").Number("gravParameter"), 1.32746e29, 1e25);
        CfgNode s = Singularity()["PhoenixA"];
        double g = s.Number("gravity"), outer = s.Number("accretionDiskOuterRadius");
        Check.Near(30000 * Math.Sqrt(g), 2.598 * HorizonRadius, 0.01 * 2.598 * HorizonRadius);   // shadow
        Check.Near(s.Number("accretionDiskInnerRadius"), 3 * HorizonRadius, 0.01 * HorizonRadius);
        Check.Near(outer, 50 * HorizonRadius, 0.5 * HorizonRadius);
        Check.True(720000 * Math.Sqrt(g) * s.Number("scaleEnclosingMesh") >= outer, "disk fits inside the lensing sphere");
    }

    static Dictionary<string, CfgNode> Singularity()
    {
        Dictionary<string, CfgNode> d = new Dictionary<string, CfgNode>();
        foreach (CfgNode n in All("Singularity_object")) d.Add(n.Value("name"), n);
        return d;
    }

    public static void GatesPairUpAndTheTourLoopCloses()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        Dictionary<string, CfgNode> lens = Singularity();
        int gates = 0;
        foreach (KeyValuePair<string, CfgNode> b in bodies)
        {
            CfgNode w = b.Value.Node("Wormhole");
            if (w == null) continue;
            gates++;
            string partner = w.Value("partner");
            Check.True(bodies.ContainsKey(partner) && bodies[partner].Node("Wormhole") != null, b.Key + " partner");
            double influence = w.Number("influenceAltitude"), max = w.Number("jumpMaxAltitude");
            Check.True(w.Number("jumpMinAltitude") < max && max < influence, b.Key + " jump window");
            Check.True(Radius(b.Value) + influence < Soi(b.Value), b.Key + " window inside SOI");
            Check.True(lens.ContainsKey(b.Key) && lens[b.Key].Value("wormholeTarget") == partner, b.Key + " shows its destination");
            double reach = 720000 * Math.Sqrt(lens[b.Key].Number("gravity")) * lens[b.Key].Number("scaleEnclosingMesh");
            string parent = Parent(b.Value);
            double parentRadius = bodies.ContainsKey(parent) ? Radius(bodies[parent]) : 600000;
            Check.True(reach < Sma(b.Value) - parentRadius, b.Key + " lensing does not cut into " + parent);
        }
        Check.True(gates == 30, "thirty gates, got " + gates);
        // the sky plugin dresses every one of them, and nothing else, in a colour of its own
        List<CfgNode> dressed = All("PHOENIX_GATE");
        Check.True(dressed.Count == gates, "a surround for each gate, got " + dressed.Count);
        List<string> seen = new List<string>();
        foreach (CfgNode n in dressed)
        {
            string name = n.Value("body");
            Check.True(bodies.ContainsKey(name) && bodies[name].Node("Wormhole") != null && !seen.Contains(name), name + " is one gate");
            Check.True(n.Value("colour").Split(',').Length == 3, name + " has a colour");
            seen.Add(name);
        }
        // the six outer roads: each visits its three stars and comes home
        string[,] roads = { { "Azure", "PHA_A1,PHA_F1,PHA_F2" }, { "Gold", "PHA_Y1,PHA_Y2,PHA_K1" }, { "Amber", "PHA_K2,PHA_K3,PHA_C1" }, { "Crimson", "PHA_M2,PHA_M3,PHA_M4" },
                            { "Jade", "PHA_R1,PHA_R2,PHA_R3" }, { "Violet", "PHA_S5,PHA_W1,PHA_P1" } };
        for (int r = 0; r < roads.GetLength(0); r++)
        {
            string home = "PHA_Gate" + roads[r, 0], stop = home;
            Check.True(Parent(bodies[home]) == "PHA_Ignavar", home + " hangs at Ignavar");
            List<string> stars = new List<string>();
            for (int i = 0; i < 3; i++) { stop = Partner(bodies, stop); stars.Add(Parent(bodies[stop])); }
            Check.True(string.Join(",", stars.ToArray()) == roads[r, 1], home + " visits " + string.Join(",", stars.ToArray()));
            Check.True(Partner(bodies, stop) == home, home + " road comes home");
        }
        Check.True(Partner(bodies, "PHA_GateKerbin") == "PHA_GateIgnavar" && Partner(bodies, "PHA_GateIgnavar") == "PHA_GateKerbin", "home pair");
        string at = "PHA_GateTour";
        List<string> visited = new List<string>();
        for (int i = 0; i < 4; i++) { at = Partner(bodies, at); visited.Add(Parent(bodies[at])); }
        Check.True(at == "PHA_GateTour", "tour returns to Ignavar");
        Check.True(string.Join(",", visited.ToArray()) == "PHA_Calivarn,PHA_Cinerath,PHA_Vigilorn,PHA_Ignavar", "tour order " + string.Join(",", visited.ToArray()));
    }

    static string Partner(Dictionary<string, CfgNode> bodies, string name)
    {
        return bodies[name].Node("Wormhole").Value("partner");
    }

    // a gate's name says where it leads: the world or star its partner hangs at
    public static void GateNamesSayWhereTheyLead()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (KeyValuePair<string, CfgNode> b in bodies)
        {
            if (b.Value.Node("Wormhole") == null) continue;
            string there = Parent(bodies[Partner(bodies, b.Key)]).Replace("PHA_", "");
            string shown = b.Value.Node("Properties").Value("displayName");
            Check.True(shown.EndsWith(" (to " + there + ")^N"), b.Key + " is called " + shown + " but leads to " + there);
        }
    }

    // every world round a star can be flown to: gate to gate from Kerbin, flying freely inside each system
    public static void EveryStarWithWorldsCanBeFlownTo()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        List<string> reached = new List<string> { "Kerbin" };
        for (int i = 0; i < reached.Count; i++)
            foreach (KeyValuePair<string, CfgNode> b in bodies)
            {
                if (b.Value.Node("Wormhole") == null || Parent(b.Value) != reached[i]) continue;
                string there = Parent(bodies[Partner(bodies, b.Key)]);
                if (!reached.Contains(there)) reached.Add(there);
            }
        int worlds = 0;
        foreach (CfgNode b in bodies.Values)
        {
            string host = Parent(b);
            if (!host.StartsWith("PHA_") || bodies[host].Node("ScaledVersion").Value("type") != "Star"
                || b.Node("ScaledVersion").Value("type") == "Star" || b.Node("Wormhole") != null) continue;
            Check.True(reached.Contains(host), b.Value("name") + " round " + host + " cannot be flown to");
            worlds++;
        }
        Check.True(worlds > 30, "looked at only " + worlds + " worlds");
    }

    // no gate's orbit meets the sphere of influence of a world going round the same body, however stretched its path
    public static void GatesKeepClearOfPassingWorlds()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (CfgNode g in bodies.Values)
        {
            if (g.Node("Wormhole") == null) continue;
            foreach (CfgNode b in bodies.Values)
            {
                if (b == g || Parent(b) != Parent(g) || b.Node("ScaledVersion").Value("type") == "Star") continue;
                double stretch = b.Node("Orbit").Number("eccentricity");
                double near = Sma(b) * (1 - stretch) - Soi(b), far = Sma(b) * (1 + stretch) + Soi(b);
                Check.True(Sma(g) + Soi(g) < near || Sma(g) - Soi(g) > far, g.Value("name") + " crosses " + b.Value("name"));
            }
        }
    }

    public static void DiskAndPlanetOrbitsAreSquareToTheJets()
    {
        string[] n = Singularity()["PhoenixA"].Value("accretionDiskNormal").Split(',');
        double nx = double.Parse(n[0], CultureInfo.InvariantCulture);
        double ny = double.Parse(n[1], CultureInfo.InvariantCulture);
        double nz = double.Parse(n[2], CultureInfo.InvariantCulture);
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (CfgNode b in bodies.Values)
        {
            if (Parent(b) != "PhoenixA") continue;
            if (b.Node("ScaledVersion").Value("type") == "Star") continue;   // stars have orbits of their own
            double i = b.Node("Orbit").Number("inclination") * Math.PI / 180;
            double lan = b.Node("Orbit").Number("longitudeOfAscendingNode") * Math.PI / 180;
            // orbit normal in KSP world axes (y up)
            double ox = Math.Sin(i) * Math.Sin(lan), oy = Math.Cos(i), oz = -Math.Sin(i) * Math.Cos(lan);
            double angle = Math.Acos(Math.Min(1, ox * nx + oy * ny + oz * nz)) * 180 / Math.PI;
            Check.True(angle < 1.5, b.Value("name") + " orbits within 1.5 degrees of the disk, got " + angle);
        }
    }

    public static void BlackHoleLightNeverReachesKerbol()
    {
        CfgNode light = Bodies()["PhoenixA"].Node("ScaledVersion").Node("Light");
        List<KeyValuePair<string, string>> world = light.Node("IntensityCurve").Values;
        List<KeyValuePair<string, string>> scaled = light.Node("ScaledIntensityCurve").Values;
        Check.True(world.Count == scaled.Count && world.Count > 2, "matching curves");
        for (int k = 0; k < world.Count; k++)
        {
            double a = double.Parse(world[k].Value.Split(' ')[0], CultureInfo.InvariantCulture);
            double b = double.Parse(scaled[k].Value.Split(' ')[0], CultureInfo.InvariantCulture);
            Check.Near(b, a / 6000, a / 6000 * 0.001 + 1);
        }
        string[] last = world[world.Count - 1].Value.Split(' ');
        Check.True(double.Parse(last[0], CultureInfo.InvariantCulture) < 1e18 && last[1] == "0", "dark well before Kerbol");
    }

    public static void EveryTextureReferencedExists()
    {
        List<string> missing = new List<string>();
        int seen = 0;
        List<CfgNode> stack = new List<CfgNode>();
        foreach (string name in new string[] { "Body", "Singularity_object" }) stack.AddRange(All(name));
        while (stack.Count > 0)
        {
            CfgNode node = stack[stack.Count - 1];
            stack.RemoveAt(stack.Count - 1);
            stack.AddRange(node.Nodes);
            foreach (KeyValuePair<string, string> v in node.Values)
            {
                if (!v.Value.EndsWith(".png") && !v.Value.EndsWith(".dds")) continue;
                seen++;
                Check.True(v.Value.StartsWith("PhoenixA/Textures/PluginData/"), "only our own textures: " + v.Value);
                if (!File.Exists(Path.Combine(TestPaths.Root, "GameData", v.Value))) missing.Add(v.Value);
            }
        }
        Check.True(seen > 30, "textures referenced, got " + seen);
        Check.True(missing.Count == 0, "missing " + string.Join(", ", missing.ToArray()));
    }

    public static void TerrainAndBiomesMatchTheGeneratedMaps()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        foreach (World w in Worlds.Solid())
        {
            CfgNode b = bodies["PHA_" + w.Name];
            Check.Near(Radius(b), w.Radius, 1);
            CfgNode height = b.Node("PQS").Node("Mods").Node("VertexHeightMap");
            Check.Near(height.Number("deformity"), w.Deformity, 1);
            List<CfgNode> biomes = new List<CfgNode>();
            b.Node("Properties").Find("Biome", biomes);
            Check.True(biomes.Count == w.Biomes.Length, w.Name + " biome count");
            for (int i = 0; i < biomes.Count; i++)
            {
                Biome expected = w.Biomes[i];
                string hex = "#" + expected.R.ToString("x2") + expected.G.ToString("x2") + expected.B.ToString("x2");
                Check.True(biomes[i].Value("color") == hex && biomes[i].Value("displayName") == expected.Name,
                           w.Name + " biome " + expected.Name + " should be " + hex + ", got " + biomes[i].Value("color"));
            }
        }
        CfgNode nest = bodies["PHA_Nidelle"].Node("PQS").Node("Mods").Node("VertexHeightMap");
        Check.Near(nest.Number("offset"), -Worlds.NidelleSeaLevel * nest.Number("deformity"), 30);
    }

    public static void SkySettingsUseTheRealJetLengths()
    {
        List<CfgNode> sky = All("PHOENIX_SKY");
        Check.True(sky.Count == 1, "one sky node");
        Check.True(sky[0].Value("body") == "PhoenixA", "body");
        Check.Near(sky[0].Number("northJetLength"), 13 * Kpc / 10, 1e17);
        Check.Near(sky[0].Number("southJetLength"), 20 * Kpc / 10, 1e17);
        Check.Near(sky[0].Number("galaxyRadius"), 55 * Kpc / 10, 1e18);
        Check.Near(sky[0].Number("virtualDistance"), 3e20, 1e18);
        Check.Near(sky[0].Number("horizonRadius"), HorizonRadius, HorizonRadius * 0.001);
    }
}
