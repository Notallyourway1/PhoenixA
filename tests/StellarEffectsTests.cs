using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixSky;

// Configs/StellarEffects.cfg: the effects the StellarEffects mod draws for Phoenix A and its system. The mod silently
// skips a body it cannot find and silently clamps a value outside its range, so both are checked here.
public static class StellarEffectsTests
{
    static string CfgFile { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "StellarEffects.cfg"); } }

    class Effect
    {
        public string Type, Body, Header;
        public CfgNode Node;
    }

    static List<Effect> Effects()
    {
        Check.True(File.Exists(CfgFile), "StellarEffects.cfg exists");
        List<Effect> list = new List<Effect>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(CfgFile), "StellarEffects.cfg").Nodes)
        {
            if (!n.Name.StartsWith("STELLAREFFECTS_")) continue;
            list.Add(new Effect { Header = n.Name, Type = n.Name.Split(':')[0].Substring("STELLAREFFECTS_".Length), Body = n.Value("body"), Node = n });
        }
        return list;
    }

    static Effect One(string type, string body)
    {
        foreach (Effect e in Effects()) if (e.Type == type && e.Body == body) return e;
        throw new Exception("no " + type + " for " + body);
    }

    static double[] Vector(string s)
    {
        string[] p = s.Split(',');
        double x = double.Parse(p[0], CultureInfo.InvariantCulture), y = double.Parse(p[1], CultureInfo.InvariantCulture);
        double z = double.Parse(p[2], CultureInfo.InvariantCulture), l = Math.Sqrt(x * x + y * y + z * z);
        return new[] { x / l, y / l, z / l };
    }

    public static void ThePlannedEffectsAreAllThere()
    {
        List<string> found = new List<string>();
        foreach (Effect e in Effects()) found.Add(e.Type + " " + e.Body);
        found.Sort(StringComparer.Ordinal);
        string expected = "AURORA PHA_Aldwen,AURORA PHA_Quillara,BLACKHOLE PHA_X1,BLACKHOLE PhoenixA,EVAPORATION PHA_Ixmeru,EVAPORATION PHA_Ixmeru,"
                        + "EVAPORATION PHA_Skeldrin,EVAPORATION PHA_Skeldrin,EVAPORATION PHA_Thessryn,EVAPORATION PHA_Thessryn,"      // a tail is two
                        + "NEBULA PHA_G1,NEBULA PHA_V1,NEBULA PHA_W1,NEUTRONSTAR PHA_P1";
        Check.True(string.Join(",", found.ToArray()) == expected, "effects are " + string.Join(",", found.ToArray()));
    }

    public static void EveryEffectNamesABodyWeMakeAndNeedsTheMods()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (Effect e in Effects())
        {
            Check.True(e.Body != null && bodies.ContainsKey(e.Body), e.Type + " names a body we make: " + e.Body);
            foreach (string need in new[] { "StellarEffects", "Singularity", "KopernicusExpansion" })
                Check.True(e.Header.Contains(":NEEDS[") && e.Header.Contains(need), e.Type + " " + e.Body + " needs " + need);
        }
    }

    // ranges taken from the Clamp methods of StellarEffects 1.4.1: a value outside is silently changed by the mod
    static readonly Dictionary<string, Dictionary<string, double[]>> Ranges = new Dictionary<string, Dictionary<string, double[]>>
    {
        { "BLACKHOLE", R("temperature", 1000, 40000, "diskInner", 1.5, 1e6, "diskOuter", 1, 1e6, "diskThickness", 0.005, 0.5,
                         "turbulence", 0, 1, "twirl", 0, 10, "jetBrightness", 0, 50, "jetLength", 5, 1e9, "jetWidth", 0.2, 1e6,
                         "jetSpread", 0, 1.5, "jetTwist", -0.02, 0.02, "jetTemperature", 3000, 40000, "jetSpeed", 0, 0.999) },
        { "NEUTRONSTAR", R("coreBrightness", 0, 1000, "polarCap", 0, 100, "glare", 0, 1000, "glareSize", 2, 50000, "spinRate", 0, 1000,
                           "tilt", 0, 90, "beamBrightness", 0, 5000, "beamLength", 2, 1e6, "beamWidth", 0.05, 10000, "beamSpread", 0, 10,
                           "beaming", 0, 100, "beamTurbulence", 0, 1, "fieldBrightness", 0, 1000, "fieldExtent", 2, 100000, "fieldWidth", 0.01, 1) },
        { "NEBULA", R("size", 1, 1e9, "brightness", 0, 1000, "colorSaturation", 0, 50, "starTemperature", 1000, 100000, "starBrightness", 0, 1000,
                      "starFalloff", 0.01, 20, "warp", 0, 5, "extent", 0.02, 1.5, "flatten", 0.02, 1, "hollow", 0, 0.9, "edgeBlur", 0, 1,
                      "cutoff", 0, 10, "shapeRatio", 0.05, 0.95, "shapeArms", 1, 12, "irregularity", 0, 3, "variation", 0, 1) },
        { "EVAPORATION", R("brightness", 0, 100000, "comaSize", 0.05, 1e6, "glow", 0, 100000, "flowSpeed", 0, 100000, "tailBrightness", 0, 500000,
                           "tailLength", 1, 1e8, "tailWidth", 0.01, 1e6, "tailSpread", 0, 1000, "tailCurve", 0, 1000, "tailDensity", 0, 10000,
                           "tailStriation", 0, 500, "tailTurbulence", 0, 5000, "tailDecay", 0.001, 1000, "tailYaw", -180, 180, "tailPitch", -180, 180) },
        { "AURORA", R("brightness", 0, 20, "latitude", 5, 89, "width", 0.2, 30, "wobble", 0, 30, "altitude", 0.0005, 0.5, "height", 0.002, 1,
                      "rayDrop", 0, 0.5, "rayScale", 1, 400, "rayContrast", 0, 1, "flowSpeed", -20, 20, "pulse", 0, 20) }
    };

    static Dictionary<string, double[]> R(params object[] v)
    {
        Dictionary<string, double[]> d = new Dictionary<string, double[]>();
        for (int i = 0; i < v.Length; i += 3) d[(string)v[i]] = new[] { Convert.ToDouble(v[i + 1]), Convert.ToDouble(v[i + 2]) };
        return d;
    }

    public static void EveryValueIsInsideTheModsOwnRange()
    {
        List<string> bad = new List<string>();
        foreach (Effect e in Effects())
            foreach (KeyValuePair<string, double[]> r in Ranges[e.Type])
            {
                string s = e.Node.Value(r.Key);
                if (s == null) continue;
                double v = double.Parse(s, CultureInfo.InvariantCulture);
                if (v < r.Value[0] || v > r.Value[1]) bad.Add(e.Type + " " + e.Body + " " + r.Key + " = " + v);
            }
        Check.True(bad.Count == 0, "out of range: " + string.Join("; ", bad.ToArray()));
    }

    // A nebula is 59 to 20000 of its star's radii: to look at the star is to be inside it, where a bright one turns
    // the whole sky into a flat wash. And X1's hot disk, seen close, filled the screen with white.
    public static void NothingSeenFromInsideWashesTheSkyOut()
    {
        foreach (Effect e in Effects())
            if (e.Type == "NEBULA") Check.True(e.Node.Number("brightness") <= 0.65, e.Body + " nebula brightness " + e.Node.Number("brightness"));
        CfgNode x1 = One("BLACKHOLE", "PHA_X1").Node;
        Check.True(x1.Number("brightness") <= 0.5 && x1.Number("glow") <= 2, "X1's disk does not white the view out");
    }

    static CfgNode SingularityObject(string name)
    {
        foreach (CfgNode n in ConfigTests.All("Singularity_object")) if (n.Value("name") == name) return n;
        throw new Exception("no Singularity object " + name);
    }

    // Phoenix A's StellarEffects disk replaces the plugin's stand-in: same size, same tilt, no second pair of jets.
    public static void PhoenixAsDiskMatchesTheStandInItReplaces()
    {
        Effect e = One("BLACKHOLE", "PhoenixA");
        Check.Near(e.Node.Number("diskInner"), SkyShapes.DiskInnerRadii, 1e-9);
        Check.Near(e.Node.Number("diskOuter"), SkyShapes.DiskOuterRadii, 1e-9);
        // the mod's ray-marched jet showed in a recording as a column notched down one side, with a grainy hatching:
        // the plugin draws the whole jet itself, so this one must stay off
        Check.True(e.Node.Value("jets") == "false", "no second jet over the plugin's");
        double[] a = Vector(e.Node.Value("normal")), b = Vector(SingularityObject("PhoenixA").Value("accretionDiskNormal"));
        for (int i = 0; i < 3; i++) Check.Near(a[i], b[i], 1e-3);
        double[] x = Vector(One("BLACKHOLE", "PHA_X1").Node.Value("normal")), y = Vector(SingularityObject("PHA_X1").Value("accretionDiskNormal"));
        for (int i = 0; i < 3; i++) Check.Near(x[i], y[i], 1e-3);
    }

    // StellarEffects' hideBody switches off EVERY renderer under the body, and it counts a black hole as visible whenever
    // it is on screen, however far. The plugin's Unity prefabs live under Phoenix A's body: they would vanish with it.
    // Singularity already hides the body's own sphere, so Phoenix A needs no hideBody.
    public static void PhoenixAsRenderersAreLeftAlone()
    {
        Check.True(One("BLACKHOLE", "PhoenixA").Node.Value("hideBody") == "false", "hideBody = false for Phoenix A");
        Check.True(SingularityObject("PhoenixA").Value("hideCelestialBody") == "True", "Singularity hides its sphere instead");
    }

    // The mod ray-marches in fixed steps over a shape's whole size: a very long, thin beam or jet is stepped over. Its
    // own defaults for a neutron star are beam 120 radii long, 0.35 wide, field 12, glare 25; bigger ones keep that shape.
    public static void BeamsAndJetsKeepShapesTheModCanDraw()
    {
        CfgNode n = One("NEUTRONSTAR", "PHA_P1").Node;
        double length = n.Number("beamLength");
        Check.Near(n.Number("beamWidth") / length, 0.35 / 120, 0.0005);
        Check.Near(n.Number("fieldExtent") / length, 12.0 / 120, 0.02);
        Check.Near(n.Number("glareSize") / length, 25.0 / 120, 0.04);
        // X1's jets are the plugin's too: the mod's are off, and Sky.cfg asks for ours in their place
        Check.True(One("BLACKHOLE", "PHA_X1").Node.Value("jets") == "false", "no mod jet on X1");
        int asked = 0;
        foreach (CfgNode small in ConfigTests.All("PHOENIX_SKY")[0].Nodes)
        {
            if (small.Name != "SMALL_JET") continue;
            Check.True(small.Value("body") == "PHA_X1", "a black hole Stellar Effects draws: " + small.Value("body"));
            Check.True(small.Number("length") >= 100 && small.Number("length") <= 1000, "X1 jets are " + small.Number("length") + " radii");
            asked++;
        }
        Check.True(asked == 1, "one small jet, got " + asked);
    }

    // The mod's photonRing is a bright circle added over the finished picture: seen close up it ran across the near side
    // of the disk, which should hide it. The ray march already bends the disk's light round the shadow.
    public static void NoRingIsPaintedOverTheDisk()
    {
        foreach (Effect e in Effects())
            if (e.Type == "BLACKHOLE") Check.Near(e.Node.Number("photonRing"), 0, 0);
    }

    // The map marker takes the orbit colour. Black reads as a hole punched in Phoenix A's glow from far away.
    public static void PhoenixAsMapMarkerIsNotBlack()
    {
        string cfg = File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "BlackHole.cfg"));
        double[] c = Colour(cfg);
        Check.True(c[0] > 0.8 && c[1] > 0.3, "orbit colour is warm, got " + c[0] + "," + c[1] + "," + c[2]);
    }

    static double[] Colour(string cfg)
    {
        foreach (string line in cfg.Split('\n'))
        {
            string t = line.Trim();
            if (!t.StartsWith("color =")) continue;
            string[] p = t.Substring(t.IndexOf('=') + 1).Split(',');
            return new[] { double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture),
                           double.Parse(p[2], CultureInfo.InvariantCulture) };
        }
        throw new Exception("no colour in BlackHole.cfg");
    }

    public static void SingularityDrawsNoSecondDisk()
    {
        CfgNode patch = null;
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(CfgFile), "StellarEffects.cfg").Nodes)
            if (n.Name.StartsWith("@Singularity:")) patch = n;
        Check.True(patch != null && patch.Name.Contains("NEEDS[StellarEffects]") && patch.Name.EndsWith(":FINAL"), "a FINAL patch that only applies with StellarEffects");
        foreach (Effect e in Effects())
        {
            if (e.Type != "BLACKHOLE") continue;
            CfgNode target = patch.Node("@Singularity_object:HAS[#name[" + e.Body + "]]");
            Check.True(target != null && target.Value("@useAccretionDisk") == "false", e.Body + ": Singularity's disk is off");
        }
    }

    public static void TheMagnetarSpinsAtThePluginsPulse()
    {
        double rate = One("NEUTRONSTAR", "PHA_P1").Node.Number("spinRate");        // turns per second
        Check.Near(rate, 1 / 3.76, 0.001);
        Check.Near(SkyMath.Pulse(0), SkyMath.Pulse(1 / rate), 0.01);
    }

    // The mod lays a nebula over the finished star and stops at the game's ball: gas behind the star dims the glow round it
    // but not its face, and on V1, brightest of all, that was a hard ring where the ball ends.
    public static void TheGasRoundTheBrightestStarHardlyDimsItsGlow()
    {
        int gases = 0;
        foreach (CfgNode gas in One("NEBULA", "PHA_V1").Node.Nodes)
        {
            if (!gas.Name.StartsWith("gas_")) continue;
            gases++;
            double takes = double.Parse(gas.Value("absorption"), CultureInfo.InvariantCulture);
            Check.True(takes > 0 && takes <= 0.2, gas.Name + " takes " + takes);
        }
        Check.True(gases == 2, gases + " gases");
    }

    public static void EachNebulaHasItsShape()
    {
        Check.Near(One("NEBULA", "PHA_V1").Node.Number("shape"), 2, 0);     // bipolar, like a blue variable's
        Check.Near(One("NEBULA", "PHA_W1").Node.Number("shape"), 1, 0);     // ring, a planetary nebula
        Check.Near(One("NEBULA", "PHA_G1").Node.Number("shape"), 4, 0);     // lumpy dust
        foreach (Effect e in Effects())
        {
            if (e.Type != "NEBULA") continue;
            int count = (int)e.Node.Number("gasCount");
            for (int i = 1; i <= count; i++) Check.True(e.Node.Node("gas_" + i) != null, e.Body + " has gas_" + i);
        }
    }
}
