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
        Check.True(d.Count == 143, "143 bodies, got " + d.Count);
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

    // Saves know a world and a gate by its number: what V0.4.1 had keeps the numbers it had there.
    public static void WhatWasReleasedKeepsItsNumbers()
    {
        Dictionary<string, CfgNode> bodies = Bodies();
        string[] roads = { "Azure,A1,F1,F2", "Gold,Y1,Y2,K1", "Amber,K2,K3,C1", "Crimson,M2,M3,M4", "Jade,R1,R2,R3", "Violet,S5,W1,P1", "Silver,Vardusk,Thessryn,Ossuvar,Aubrin" };
        int number = 7420;
        foreach (string gate in string.Join(",", roads).Split(','))
            Check.True((int)bodies["PHA_Gate" + gate].Number("requestedFlightGlobalsIndex") == number, gate + " gate has the number " + number++);
        Check.True((int)bodies["PHA_GateCrevane"].Number("requestedFlightGlobalsIndex") == 7460, "the gate that came later has one of its own");
    }

    // The game keeps each world's shape, as seen from space, in the file its config names, and goes on using it whatever
    // happens to the ground. The name has to follow the ground, or an update shows the old world from orbit.
    public static void EachWorldsSavedShapeIsNamedAfterItsGround()
    {
        int solid = 0;
        List<string> wrong = new List<string>();
        foreach (KeyValuePair<string, CfgNode> b in Bodies())
        {
            string file = b.Value.Value("cacheFile"), want = Systems.BallFile;      // the stars and giants
            CfgNode mods = b.Value.Node("PQS") == null ? null : b.Value.Node("PQS").Node("Mods");
            string from = b.Value.Node("Template").Value("name");
            if (b.Value.Node("Wormhole") != null)
            {
                Check.True(mods.Nodes.Count == 1 && mods.Node("VertexHeightOffset").Number("offset") == -7999 && Radius(b.Value) == 8000,
                           b.Key + " is no longer the point that is saved for all gates: it needs a file of its own, or all of them a new name");
                want = Systems.GateFile;
            }
            else if (mods == null)
                Check.True(b.Value.Node("PQS") == null && (from == "Sun" || from == "Jool"), b.Key + " has ground, from " + from + " or its own, so it is no plain ball");
            else
            {
                solid++;
                CfgNode map = mods.Node("VertexHeightMap16");
                List<CfgNode> noise = mods.Nodes.FindAll(n => n.Name == "VertexSimplexHeight");
                int haze = mods.Node("AerialPerspectiveMaterial") != null ? 1 : 0;      // colours far ground, shapes nothing
                Check.True(noise.Count == 2 && mods.Nodes.Count == 4 + haze && mods.Node("VertexColorMap") != null,
                           b.Key + ": something else shapes its ground, so it belongs in the name too");
                CfgNode fine = noise[0], bumps = noise[1];
                bool sea = (from == "Laythe" || from == "Eve") && b.Value.Node("Template").Value("removeOcean") != "true";
                string[] shape = { b.Value.Node("Properties").Value("radius"), sea ? "sea" : "dry", map.Value("offset"), map.Value("deformity"), fine.Value("deformity"),
                                   fine.Value("frequency"), fine.Value("octaves"), fine.Value("persistence"), fine.Value("seed"),
                                   bumps.Value("deformity"), bumps.Value("frequency"), bumps.Value("seed") };
                want = Systems.CacheFile(b.Key, shape, File.ReadAllBytes(Path.Combine(TestPaths.Root, "GameData", map.Value("map"))));
            }
            if (file != want) wrong.Add(want);
        }
        Check.True(solid == 61, "looked at " + solid + " solid worlds");
        Check.True(wrong.Count == 0, wrong.Count + " saved shapes are not named after the ground as it is now; cacheFile should be " + string.Join(", ", wrong.ToArray()));
    }

    // The game reads every saved shape at each start and holds on to it, and it was the same ball 46 times and the same
    // point 35 times. No world may share its own: whichever came first would lend the others its ground.
    public static void OnlyBodiesOfOneShapeShareASavedShape()
    {
        Dictionary<string, int> users = new Dictionary<string, int>();
        foreach (CfgNode b in Bodies().Values)
        {
            int n;
            users.TryGetValue(b.Value("cacheFile"), out n);
            users[b.Value("cacheFile")] = n + 1;
        }
        foreach (KeyValuePair<string, int> f in users)
        {
            int may = f.Key == Systems.BallFile ? 46 : f.Key == Systems.GateFile ? 36 : 1;
            Check.True(f.Value == may, f.Value + " bodies keep their shape in " + f.Key + ", not " + may);
        }
        Check.True(users.Count == 61 + 2, "63 files hold all shapes, not " + users.Count);
    }

    public static void AnyChangeOfTheGroundMakesANewSavedShape()
    {
        string[] shape = { "470000", "sea", "-2017", "5000", "34", "24", "5", "0.5", "7393" };
        byte[] map = { 1, 2, 3, 4, 5 };
        string was = Systems.CacheFile("PHA_Zephrine", shape, map);
        Check.True(was == Systems.CacheFile("PHA_Zephrine", (string[])shape.Clone(), (byte[])map.Clone()), "the same ground keeps its file");
        Check.True(System.Text.RegularExpressions.Regex.IsMatch(was, @"^PhoenixA/Cache/PHA_Zephrine_[0-9a-f]{8}\.bin$"), "a plain file name: " + was);
        for (int i = 0; i < shape.Length; i++)
        {
            string[] other = (string[])shape.Clone();
            other[i] += "1";
            Check.True(Systems.CacheFile("PHA_Zephrine", other, map) != was, "number " + i + " counts");
        }
        for (int i = 0; i < map.Length; i++)
        {
            byte[] other = (byte[])map.Clone();
            other[i]++;
            Check.True(Systems.CacheFile("PHA_Zephrine", shape, other) != was, "byte " + i + " of the map counts");
        }
        string[] moved = { "470000", "sea", "-20175", "000", "34", "24", "5", "0.5", "7393" };       // the same letters, split elsewhere
        Check.True(Systems.CacheFile("PHA_Zephrine", moved, map) != was, "the numbers are kept apart");
    }

    // Left alone, the game lets Kerbol shine on every world there is at full strength, however far away: ours would have a
    // second, white sun. Its light has to end before them, stay as it is for anybody's world near Kerbol, and give way to
    // the curves of a pack that brings its own.
    public static void KerbolsLightEndsBeforeOurWorlds()
    {
        CfgNode hole = Bodies()["PhoenixA"];
        double nearest = Sma(hole) * (1 - hole.Node("Orbit").Number("eccentricity")) - Soi(hole);
        List<CfgNode> suns = All("@Body[Sun]");
        Check.True(suns.Count == 1, suns.Count + " patches for Kerbol");
        CfgNode light = suns[0].Node("@ScaledVersion").Node("%Light");
        string[] curves = { "IntensityCurve", "ScaledIntensityCurve", "IVAIntensityCurve" };
        double[] full = { 0.9, 0.9, 0.81 }, unit = { 1, 6000, 1 };      // the game's own strengths; models are drawn 1:6000
        Check.True(light.Nodes.Count == 3 && light.Values.Count == 0, "only the three curves are touched");
        for (int i = 0; i < curves.Length; i++)
        {
            CfgNode curve = light.Node("&" + curves[i]);
            Check.True(curve != null, curves[i] + " is only added where nobody else has one");
            List<double[]> keys = new List<double[]>();
            foreach (KeyValuePair<string, string> v in curve.Values)
                keys.Add(Array.ConvertAll(v.Value.Split(' '), n => double.Parse(n, CultureInfo.InvariantCulture)));
            Check.True(keys.Count == 3 && keys[0][0] == 0, curves[i] + " has three keys from 0");
            foreach (double[] k in keys) Check.True(k.Length == 4, curves[i] + " gives both tangents of every key");
            // Level up to the second key, then a straight line down: the game works a curved fall out in single precision,
            // and over 1e17 m the part that bends it is lost, so the light went below nothing (seen in the game: -1.5).
            double slope = (keys[2][1] - keys[1][1]) / (keys[2][0] - keys[1][0]);
            Check.True(keys[0][2] == 0 && keys[0][3] == 0 && keys[1][2] == 0 && keys[2][3] == 0, curves[i] + " is level before and after its fall");
            Check.True(Math.Abs(keys[1][3] / slope - 1) < 1e-6, curves[i] + " leaves its second key along the straight line");
            Check.True(Math.Abs(keys[2][2] / slope - 1) < 1e-6, curves[i] + " reaches its last key along the straight line");
            Check.True(keys[0][1] == full[i] && keys[1][1] == full[i], curves[i] + " starts at the game's own strength");
            Check.True(keys[1][0] * unit[i] >= 0.99e15, curves[i] + " leaves Kerbol's surroundings alone");
            Check.True(keys[2][1] == 0 && keys[2][0] * unit[i] < nearest / 10, curves[i] + " has ended well before our worlds");
            // The game sorts the keys by time and works the curve out in single precision: read it the same way.
            Check.True(keys[0][0] < keys[1][0] && keys[1][0] < keys[2][0], curves[i] + " has its keys in order of distance");
            double last = full[i];
            foreach (double metres in new[] { 0, 5e14, 1e15, 1e16, 3e16, 5.8e16, 8e16, 9.9e16, 1e17, 1e18, nearest })
            {
                double v = CurveAt(keys, metres / unit[i]);
                Check.True(v >= 0 && v <= full[i] + 1e-6 && v <= last + 1e-6, curves[i] + " at " + metres.ToString("G3", CultureInfo.InvariantCulture)
                    + " m gives " + v.ToString("G6", CultureInfo.InvariantCulture) + ": between nothing and full, never rising");
                last = v;
            }
            Check.True(CurveAt(keys, 1e15 / unit[i]) > full[i] - 1e-3, curves[i] + " is still full 1e15 m from Kerbol");
            Check.True(CurveAt(keys, nearest / unit[i]) == 0, curves[i] + " is nothing at the nearest of our worlds");
        }
    }

    // Unity's AnimationCurve, as the game evaluates it: keys sorted by time, a Hermite segment between two keys worked out in
    // single precision, the first and last values held beyond the ends.
    static double CurveAt(List<double[]> keys, double at)
    {
        List<double[]> sorted = new List<double[]>(keys);
        sorted.Sort((a, b) => a[0].CompareTo(b[0]));
        float x = (float)at;
        if (x <= (float)sorted[0][0]) return (float)sorted[0][1];
        if (x >= (float)sorted[sorted.Count - 1][0]) return (float)sorted[sorted.Count - 1][1];
        int k = 0;
        while (x > (float)sorted[k + 1][0]) k++;
        float t0 = (float)sorted[k][0], t1 = (float)sorted[k + 1][0], v0 = (float)sorted[k][1], v1 = (float)sorted[k + 1][1];
        float dt = t1 - t0, t = (x - t0) / dt, m0 = (float)sorted[k][3] * dt, m1 = (float)sorted[k + 1][2] * dt;
        float t2 = t * t, t3 = t2 * t;
        return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * m1;
    }

    // Coined names, checked against the installed mods and a web search on 2026-12-08.
    // A world copied from one with a sea keeps that sea at the size of the original unless it has an Ocean node: Laythe's
    // 500 km water stood 170 km over Corrim's ground and 100 km under Brisael's. Scatterer draws a sea of its own and hid it;
    // without Scatterer that was all there was. removeAllPQSMods also takes away the water's movement and the haze over it.
    public static void EverySeaIsMadeForItsWorld()
    {
        int seas = 0;
        foreach (CfgNode b in Bodies().Values)
        {
            CfgNode template = b.Node("Template");
            string from = template == null ? null : template.Value("name");
            if (from != "Laythe" && from != "Eve" && from != "Kerbin" || template.Value("removeOcean") == "true") continue;
            seas++;
            string name = b.Value("name");
            CfgNode ocean = b.Node("Ocean"), mods = ocean == null ? null : ocean.Node("Mods");
            Check.True(mods != null, name + " has a sea of its own size");
            CfgNode moving = mods.Node("OceanFX"), water = moving == null ? null : moving.Node("Watermain");
            Check.True(water != null && water.Values.Count == 9, name + "'s water moves, through the game's nine frames");
            foreach (KeyValuePair<string, string> frame in water.Values)
                Check.True(frame.Key == "value" && frame.Value.StartsWith("BUILTIN/sea-water"), name + "'s water frames are the game's own");
            Check.True(mods.Node("AerialPerspectiveMaterial") != null, name + "'s sea fades into the haze like its ground");
        }
        Check.True(seas == 10, "ten worlds with seas, got " + seas);
    }

    public static void WorldsCarryTheirOwnNames()
    {
        string wanted = "A1 Gate,Aldwen,Amber Gate,Arvund,Aubrin,Aubrin Gate,Azrik,Azure Gate,Belune,Brevane,Brisael,C1 Gate,Caddoc,Calivarn,Calivarn Gate,Cindrel,Cinerath,Cinerath Gate,Corrim,Corvenne,Crevane,Crevane Gate,Crimson Gate,Dathe,Delvaro,Dreval,Duskel,Embrel,Enniv,F1 Gate,F2 Gate,Faruna,Gelumbra,Ghorran,Gold Gate,Gresk,Haskel,Hethrin,Hollin,Ignavar,Ignavar Home Gate,Ignavar Tour Gate,Irrel,Isarqe,Ixmeru,Jade Gate,K1 Gate,K2 Gate,K3 Gate,Kethra,Kovarre,Lumeth,M2 Gate,M3 Gate,M4 Gate,Maelith,Marwake,Maubrel,Morvath,Nemmuth,Nidelle,Nimbari,Nokta,Olvarre,Oriq,Ormune,Ossuvar,Ossuvar Gate,Ostrey,P1 Gate,PXA-A1,PXA-C1,PXA-D1,PXA-D2,PXA-D3,PXA-D4,PXA-E1,PXA-E1b,PXA-F1,PXA-F2,PXA-G1,PXA-K1,PXA-K2,PXA-K3,PXA-M1,PXA-M2,PXA-M3,PXA-M4,PXA-P1,PXA-R1,PXA-R2,PXA-R3,PXA-S1,PXA-S2,PXA-S3,PXA-S4,PXA-S5,PXA-V1,PXA-W1,PXA-X1,PXA-X1b,PXA-Y1,PXA-Y2,Pellorin,Penumel,Phoenix A,Phoenix A Gate,Quenby,Quillara,R1 Gate,R2 Gate,R3 Gate,Rhasken,Rukmar,S5 Gate,Scorvik,Silver Gate,Sivrane,Skeldrin,Skerrow,Solvash,Sorvaine,Thalquen,Thessryn,Thessryn Gate,Tolvane,Torvik,Vandrel,Vardusk,Vardusk Gate,Veshtal,Vigilorn,Vigilorn Gate,Violet Gate,Voshti,W1 Gate,Wenlo,Wyndrel,Y1 Gate,Y2 Gate,Yselde,Ysmere,Zephrine";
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

    // At 0.3 a gate's lens ended in a hard grey circle against the sky; at 0.8 the sky runs into it with no edge (seen in game).
    // The Vigilorn gate hangs 260 km over its world. The check against the parent counts a lens at the radius Singularity
    // reports, twice the ball it draws, so this one stays at 0.5 (no edge showed there).
    public static void GateLensesReachFarEnoughToShowNoEdge()
    {
        int gates = 0;
        foreach (KeyValuePair<string, CfgNode> lens in Singularity())
        {
            if (lens.Value.Value("wormholeTarget") == null) continue;
            gates++;
            double wanted = lens.Key == "PHA_GateVigilorn" ? 0.5 : 0.8;
            Check.True(lens.Value.Number("scaleEnclosingMesh") >= wanted, lens.Key + " lens ends far enough out");
        }
        Check.True(gates == 36, "thirty-six gate lenses, got " + gates);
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
        Check.True(gates == 36, "thirty-six gates, got " + gates);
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
                            { "Jade", "PHA_R1,PHA_R2,PHA_R3" }, { "Violet", "PHA_S5,PHA_W1,PHA_P1" },
                            { "Silver", "PHA_Vardusk,PHA_Thessryn,PHA_Ossuvar,PHA_Aubrin,PHA_Crevane" } };
        for (int r = 0; r < roads.GetLength(0); r++)
        {
            string home = "PHA_Gate" + roads[r, 0], stop = home;
            Check.True(Parent(bodies[home]) == "PHA_Ignavar", home + " hangs at Ignavar");
            List<string> stars = new List<string>();
            for (int i = 0; i < roads[r, 1].Split(',').Length; i++) { stop = Partner(bodies, stop); stars.Add(Parent(bodies[stop])); }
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
            CfgNode height = b.Node("PQS").Node("Mods").Node("VertexHeightMap16");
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
        CfgNode nest = bodies["PHA_Nidelle"].Node("PQS").Node("Mods").Node("VertexHeightMap16");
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
