using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixTex;

// The worlds that circle the nucleus stars: where they sit, whether their star lights them, whether anything
// can throw them out, and whether the maps look like different places.
public static class PlanetTests
{
    const double SunMu = 1.32746e18;
    const double Gee = 9.80665;

    static string ConfigFile { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Planets.cfg"); } }

    static CfgNode Body(string name) { return ConfigTests.Bodies()[name]; }
    static double Number(CfgNode b, string node, string key) { return b.Node(node).Number(key); }
    static string Host(CfgNode b) { return b.Node("Orbit").Value("referenceBody"); }

    // gravitational parameter of a body defined by mass (stars) or by surface gravity (the worlds)
    static double Gm(CfgNode b)
    {
        CfgNode p = b.Node("Properties");
        if (p.Value("gravParameter") != null) return p.Number("gravParameter");
        double r = p.Number("radius");
        return p.Number("geeASL") * Gee * r * r;
    }

    static string Joined(IEnumerable<string> names)
    {
        List<string> l = new List<string>(names);
        l.Sort(StringComparer.Ordinal);
        return string.Join(",", l.ToArray());
    }

    public static void EveryStarSystemHasTheIntendedWorlds()
    {
        Dictionary<string, List<string>> byHost = new Dictionary<string, List<string>>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (!byHost.ContainsKey(p.Host)) byHost[p.Host] = new List<string>();
            byHost[p.Host].Add(p.Name);
        }
        string[,] expected =
        {
            { "PHA_R1", "Ormune,Quillara,Veshtal" }, { "PHA_Quillara", "Dreval" }, { "PHA_R2", "Brevane,Thalquen" },
            { "PHA_R3", "Cindrel,Marwake" }, { "PHA_S5", "Ixmeru,Sorvaine" }, { "PHA_W1", "Aldwen,Skeldrin,Tolvane" },
            { "PHA_P1", "Isarqe,Nemmuth,Wyndrel" },
            { "PHA_A1", "Haskel,Pellorin" }, { "PHA_Pellorin", "Ysmere" }, { "PHA_F1", "Corvenne,Maubrel,Ostrey" }, { "PHA_Ostrey", "Quenby" },
            { "PHA_F2", "Delvaro,Sivrane" }, { "PHA_Sivrane", "Hollin" }, { "PHA_Y1", "Brisael,Kethra,Vandrel" }, { "PHA_Vandrel", "Lumeth,Oriq" },
            { "PHA_Y2", "Faruna,Gresk,Nimbari" }, { "PHA_K1", "Irrel,Morvath,Solvash" }, { "PHA_Morvath", "Caddoc" },
            { "PHA_K2", "Arvund,Duskel,Zephrine" }, { "PHA_K3", "Hethrin,Olvarre" }, { "PHA_Olvarre", "Skerrow" },
            { "PHA_M2", "Embrel,Rukmar,Torvik,Yselde" }, { "PHA_M3", "Azrik,Belune,Corrim,Dathe,Enniv" }, { "PHA_M4", "Voshti,Wenlo" },
            { "PHA_C1", "Ghorran,Maelith" }, { "PHA_Maelith", "Nokta" },
            // the worlds closest to the black hole itself
            { "PhoenixA", "Aubrin,Crevane,Ossuvar,Thessryn,Vardusk" }, { "PHA_Ossuvar", "Kovarre,Penumel" }, { "PHA_Crevane", "Rhasken" }
        };
        Check.True(byHost.Count == expected.GetLength(0), "hosts, got " + Joined(byHost.Keys));
        for (int i = 0; i < expected.GetLength(0); i++)
        {
            Check.True(byHost.ContainsKey(expected[i, 0]), expected[i, 0] + " has worlds");
            Check.True(Joined(byHost[expected[i, 0]]) == expected[i, 1], expected[i, 0] + " worlds are " + Joined(byHost[expected[i, 0]]));
        }
        foreach (PlanetSpec p in Systems.Planets)
        {
            CfgNode b = Body("PHA_" + p.Name);
            Check.True(Host(b) == p.Host, p.Name + " orbits " + p.Host);
        }
    }

    public static void PlanetConfigIsExactlyWhatTheSpecWrites()
    {
        Check.True(File.Exists(ConfigFile), "Planets.cfg exists");
        string onDisk = File.ReadAllText(ConfigFile).Replace("\r\n", "\n");
        string made = Systems.Config(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData")).Replace("\r\n", "\n");
        if (onDisk != made)
        {
            int at = 0;
            while (at < onDisk.Length && at < made.Length && onDisk[at] == made[at]) at++;
            Check.True(false, "Planets.cfg is out of date with src/texgen/Systems.cs (first difference at character " + at + ")");
        }
    }

    public static void HostMassesInTheSpecMatchTheStarConfigs()
    {
        foreach (KeyValuePair<string, double> h in Systems.StarMasses)
            Check.Near(Number(Body(h.Key), "Properties", "gravParameter") / SunMu, h.Value, h.Value * 1e-6);
    }

    public static void EveryWorldFitsInsideItsHostAndClearOfItsSurface()
    {
        foreach (PlanetSpec p in Systems.Planets)
        {
            CfgNode b = Body("PHA_" + p.Name), host = Body(p.Host);
            double a = Number(b, "Orbit", "semiMajorAxis"), e = Number(b, "Orbit", "eccentricity");
            double soi = Number(b, "Properties", "sphereOfInfluence"), hostSoi = Number(host, "Properties", "sphereOfInfluence");
            Check.True(a * (1 + e) + soi <= 0.85 * hostSoi, p.Name + " stays well inside " + p.Host + "'s sphere");
            Check.True(a * (1 - e) - soi >= 6 * Number(host, "Properties", "radius"), p.Name + " is clear of " + p.Host + "'s surface");
            Check.True(soi >= 3 * Number(b, "Properties", "radius"), p.Name + " sphere holds the world");
            Check.Near(soi, Systems.Soi(p), soi * 0.02);
        }
    }

    public static void HostSpheresStayInsideTheirHillSphere()
    {
        Dictionary<string, bool> seen = new Dictionary<string, bool>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Host == "PhoenixA" || seen.ContainsKey(p.Host)) continue;      // the black hole has no sphere to stay inside
            seen[p.Host] = true;
            CfgNode host = Body(p.Host), parent = Body(Host(host));
            double periapsis = Number(host, "Orbit", "semiMajorAxis") * (1 - Number(host, "Orbit", "eccentricity"));
            double hill = periapsis * Math.Pow(Gm(host) / (3 * Gm(parent)), 1.0 / 3);
            double soi = Number(host, "Properties", "sphereOfInfluence");
            // a star's sphere is chosen by hand and kept well inside; a giant's follows the usual rule, which for a giant stays under 0.95
            double limit = host.Node("ScaledVersion").Value("type") == "Star" ? 0.6 : 0.95;
            Check.True(soi <= limit * hill, p.Host + " sphere " + soi.ToString("G3") + " must stay under " + limit + " of its Hill sphere " + hill.ToString("G3"));
        }
    }

    public static void NeighbouringWorldsNeverCrossAndAreSpacedForStability()
    {
        foreach (PlanetSpec p in Systems.Planets)
            foreach (PlanetSpec q in Systems.Planets)
            {
                if (p == q || p.Host != q.Host || p.Sma >= q.Sma) continue;
                CfgNode a = Body("PHA_" + p.Name), b = Body("PHA_" + q.Name);
                double apo = Number(a, "Orbit", "semiMajorAxis") * (1 + Number(a, "Orbit", "eccentricity"));
                double peri = Number(b, "Orbit", "semiMajorAxis") * (1 - Number(b, "Orbit", "eccentricity"));
                Check.True(peri > apo + Number(a, "Properties", "sphereOfInfluence") + Number(b, "Properties", "sphereOfInfluence"),
                           p.Name + " and " + q.Name + " orbits come too close");
                Check.True(q.Sma / p.Sma > 1.25, p.Name + " and " + q.Name + " are too tightly packed to be stable");
            }
    }

    public static void EveryStarWorldSitsWhereItsStarLightsIt()
    {
        foreach (PlanetSpec p in Systems.Planets)
        {
            CfgNode host = Body(p.Host);
            if (host.Node("ScaledVersion").Value("type") != "Star") continue;
            CfgNode light = host.Node("ScaledVersion").Node("Light");
            Check.True(light.Value("givesOffLight") == "true" && light.Number("luminosity") > 0, p.Host + " lights its worlds");
            // Kopernicus takes "luminosity" as the light the star gives at Kerbin's distance from Kerbol, whatever its
            // sunAU says: this is how far from the star the light really is as strong as at Kerbin
            double au = KerbinDistance * Math.Sqrt(light.Number("luminosity") / 1360);
            CfgNode b = Body("PHA_" + p.Name);
            double a = Number(b, "Orbit", "semiMajorAxis"), e = Number(b, "Orbit", "eccentricity");
            if (Worlds.IsBroken(p.Kind)) continue;             // that one is, and has its own rubble for a shade (InnerWorldTests)
            Check.True(a * (1 - e) >= 0.15 * au, p.Name + " is not scorched into the star's glare");
            Check.True(a * (1 + e) <= 6 * au, p.Name + " is not out in the dark: " + (a * (1 + e) / au).ToString("F1") + " au");
        }
    }

    const double KerbinDistance = 13599840256.0;

    // a hundred times Kerbin's sunlight, which stock parts still survive
    const double Survivable = 136000;

    static IEnumerable<KeyValuePair<string, CfgNode>> LitStars()
    {
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode scaled = b.Value.Node("ScaledVersion");
            CfgNode light = scaled == null ? null : scaled.Node("Light");
            if (light != null && light.Value("givesOffLight") != "false") yield return new KeyValuePair<string, CfgNode>(b.Key, light);
        }
    }

    // Phoenix A's own worlds are written by hand, the rest come from the spec
    static bool HasWorlds(string star)
    {
        if (star == "PhoenixA") return true;
        foreach (PlanetSpec p in Systems.Planets)
            if (p.Host == star) return true;
        return false;
    }

    // a star's number has to carry its brightness, or dim stars cook their worlds and bright ones leave theirs dark
    public static void EveryStarWithWorldsGivesKerbinsLightAtItsOwnDistance()
    {
        foreach (KeyValuePair<string, CfgNode> s in LitStars())
        {
            if (!HasWorlds(s.Key)) continue;
            double there = s.Value.Number("luminosity") * Math.Pow(KerbinDistance / s.Value.Number("sunAU"), 2);
            Check.True(Math.Abs(there - 1360) < 14, s.Key + " gives " + there.ToString("G4") + " W/m2 at its own distance");
        }
    }

    // a giant at its true strength would burn anything that came near, and with no worlds it has nothing to light
    public static void AStarWithoutWorldsCanBeFlownUpTo()
    {
        foreach (KeyValuePair<string, CfgNode> s in LitStars())
        {
            if (HasWorlds(s.Key)) continue;
            double number = s.Value.Number("luminosity");
            double close = number * Math.Pow(KerbinDistance / 5e9, 2);
            Check.True(close < Survivable, s.Key + " gives " + close.ToString("G3") + " W/m2 five million km from its surface");
            Check.True(number >= 1360, s.Key + " is cooler than Kerbol");
        }
    }

    // PXA-X1b sits close beside the small black hole, and its heat must not put the black hole out of reach
    public static void TheSmallBlackHoleCanBeVisited()
    {
        CfgNode b = Body("PHA_X1b");
        double gap = Number(b, "Orbit", "semiMajorAxis") - Number(b, "Properties", "radius");
        double flux = b.Node("ScaledVersion").Node("Light").Number("luminosity") * Math.Pow(KerbinDistance / gap, 2);
        Check.True(flux < Survivable, "PXA-X1b gives " + flux.ToString("G3") + " W/m2 at the black hole");
    }

    // a ball of gas whose equator nears orbital speed flies apart; no star may turn that fast (the black hole may:
    // it has no surface to lose)
    public static void NoStarOrWorldSpinsFastEnoughToFlyApart()
    {
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode p = b.Value.Node("Properties");
            if (b.Key == "PhoenixA" || p == null || p.Value("rotationPeriod") == null) continue;
            double radius = p.Number("radius");
            double equator = 2 * Math.PI * radius / Math.Abs(p.Number("rotationPeriod"));
            double breaks = Math.Sqrt(Gm(b.Value) / radius);
            Check.True(equator <= 0.5 * breaks, b.Key + " turns at " + (equator / breaks).ToString("G3") + " of break-up speed");
        }
    }

    // the light of the other stars adds to a world's own (Kopernicus sums them), with all where a new game finds them
    public static void EveryWorldsOwnStarOutshinesTheRest()
    {
        Dictionary<string, CfgNode> all = ConfigTests.Bodies();
        Dictionary<string, double[]> at = new Dictionary<string, double[]>();
        Dictionary<string, double> power = new Dictionary<string, double>();
        foreach (KeyValuePair<string, CfgNode> s in all)
        {
            CfgNode scaled = s.Value.Node("ScaledVersion");
            CfgNode light = scaled == null ? null : scaled.Node("Light");
            if (light == null || light.Value("givesOffLight") == "false" || !s.Key.StartsWith("Ph") && !s.Key.StartsWith("PHA_")) continue;
            power[s.Key] = light.Number("luminosity") * KerbinDistance * KerbinDistance;
            at[s.Key] = AtStart(all, s.Key);
        }
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (!power.ContainsKey(p.Host)) continue;
            double apo = Number(all["PHA_" + p.Name], "Orbit", "semiMajorAxis") * (1 + Number(all["PHA_" + p.Name], "Orbit", "eccentricity"));
            double own = power[p.Host] / (apo * apo), others = 0;
            foreach (string s in power.Keys)
            {
                if (s == p.Host) continue;
                double[] q = at[s], h = at[p.Host];
                double x = q[0] - h[0], y = q[1] - h[1], z = q[2] - h[2];
                others += power[s] / (x * x + y * y + z * z);
            }
            // brighter than all the rest put together, so a world's day comes from its own star
            Check.True(own > others, p.Name + " gets " + own.ToString("F0") + " from " + p.Host + " and " + others.ToString("F0") + " from the rest");
        }
    }

    // where a body of the nucleus is when a game starts, from Phoenix A (a companion star counts as where its partner is)
    static double[] AtStart(Dictionary<string, CfgNode> all, string name)
    {
        if (name == "PhoenixA") return new double[3];
        CfgNode b = all[name];
        if (Host(b) != "PhoenixA") return AtStart(all, Host(b));
        double e = Number(b, "Orbit", "eccentricity"), mean = Number(b, "Orbit", "meanAnomalyAtEpoch"), anomaly = e > 0.8 ? Math.PI : mean;
        for (int i = 0; i < 60; i++) anomaly -= (anomaly - e * Math.Sin(anomaly) - mean) / (1 - e * Math.Cos(anomaly));
        return StarTests.Point(b, 2 * Math.Atan2(Math.Sqrt(1 + e) * Math.Sin(anomaly / 2), Math.Sqrt(1 - e) * Math.Cos(anomaly / 2)));
    }

    public static void NoOtherStarCanLightOrDisturbAPlanetarySystem()
    {
        Dictionary<string, CfgNode> all = ConfigTests.Bodies();
        List<string> hosts = new List<string>();
        foreach (PlanetSpec p in Systems.Planets)
            if (all[p.Host].Node("Orbit").Value("referenceBody") == "PhoenixA" && !hosts.Contains(p.Host)) hosts.Add(p.Host);
        List<string> problems = new List<string>();
        foreach (string h in hosts)
        {
            double[][] ph = OrbitPath(all[h]);
            foreach (KeyValuePair<string, CfgNode> s in all)
            {
                if (s.Key == h || s.Key == "PhoenixA" || s.Value.Node("Orbit").Value("referenceBody") != "PhoenixA") continue;
                double gap = StarTests.ClosestApproach(all[h], s.Value, ph, OrbitPath(s.Value));
                double reach = s.Value.Node("ScaledVersion").Value("type") == "Star" ? StarTests.LightReach(s.Value) : 0;
                double need = reach + 10 * (Number(all[h], "Properties", "sphereOfInfluence") + Number(s.Value, "Properties", "sphereOfInfluence"));
                if (gap < need) problems.Add(h + "/" + s.Key + " " + gap.ToString("G3") + " < " + need.ToString("G3"));
            }
        }
        Check.True(problems.Count == 0, string.Join("; ", problems.ToArray()));
    }

    static double[][] OrbitPath(CfgNode b)
    {
        double[][] p = new double[360][];
        for (int i = 0; i < p.Length; i++) p[i] = StarTests.Point(b, i * 2 * Math.PI / p.Length);
        return p;
    }

    public static void EveryWorldHasItsMaps()
    {
        string dir = Path_("GameData", "PhoenixA", "Textures", "PluginData");
        foreach (PlanetSpec p in Systems.Planets)
        {
            string[] files = p.Kind == "Giant" ? new[] { "_Color" } : new[] { "_Color", "_Height", "_Normal", "_Biomes" };
            foreach (string f in files)
            {
                string file = p.Name + f + (f == "_Color" || f == "_Normal" ? ".dds" : ".png");
                Check.True(File.Exists(System.IO.Path.Combine(dir, file)), file + " exists");
            }
        }
    }

    static string Path_(params string[] parts)
    {
        string s = TestPaths.Root;
        foreach (string part in parts) s = System.IO.Path.Combine(s, part);
        return s;
    }

    // ---- the maps ----

    static double[] MeanColour(World w)
    {
        double r = 0, g = 0, b = 0;
        int n = 0;
        double x, y, z;
        for (int j = 0; j < 24; j++)
            for (int i = 0; i < 48; i++)
            {
                Maps.Direction(i, j, 48, 24, out x, out y, out z);
                SurfacePoint s = w.Sample(x, y, z);
                r += s.R; g += s.G; b += s.B;
                n++;
            }
        return new[] { r / n, g / n, b / n };
    }

    static double Distance(double[] a, double[] b)
    {
        return Math.Sqrt((a[0] - b[0]) * (a[0] - b[0]) + (a[1] - b[1]) * (a[1] - b[1]) + (a[2] - b[2]) * (a[2] - b[2]));
    }

    public static void EverySolidWorldHasItsOwnLook()
    {
        List<World> worlds = new List<World>();
        foreach (PlanetSpec p in Systems.Planets) if (p.Kind != "Giant") worlds.Add(Worlds.ByName(p.Name));
        Check.True(worlds.Count == 55, "55 solid worlds (the comet is one), got " + worlds.Count);
        double[][] means = new double[worlds.Count][];
        for (int i = 0; i < means.Length; i++) means[i] = MeanColour(worlds[i]);
        for (int i = 0; i < means.Length; i++)
            for (int j = i + 1; j < means.Length; j++)
                Check.True(Distance(means[i], means[j]) > 14, worlds[i].Name + " and " + worlds[j].Name + " look alike, apart by " + Distance(means[i], means[j]).ToString("F1"));
    }

    public static void AllSixKindsOfWorldAreUsed()
    {
        Dictionary<string, int> kinds = new Dictionary<string, int>();
        foreach (PlanetSpec p in Systems.Planets) kinds[p.Kind] = 1;
        foreach (string k in new[] { "Cratered", "Dunes", "Frozen", "Molten", "Carbon", "Rust", "Giant" })
            Check.True(kinds.ContainsKey(k), "a " + k + " world");
    }

    static double[] GiantMean(GiantLook look)
    {
        double r = 0, g = 0, b = 0;
        int n = 0;
        double x, y, z;
        byte pr, pg, pb;
        for (int j = 0; j < 32; j++)
            for (int i = 0; i < 64; i++)
            {
                Maps.Direction(i, j, 64, 32, out x, out y, out z);
                Worlds.Giant(look, x, y, z, out pr, out pg, out pb);
                r += pr; g += pg; b += pb;
                n++;
            }
        return new[] { r / n, g / n, b / n };
    }

    public static void EveryGiantIsSeamlessBandedAndDifferent()
    {
        List<PlanetSpec> giants = new List<PlanetSpec>();
        foreach (PlanetSpec p in Systems.Planets) if (p.Kind == "Giant") giants.Add(p);
        Check.True(giants.Count == 11, "eleven giants, got " + giants.Count);
        List<double[]> means = new List<double[]>();
        foreach (PlanetSpec p in giants)
        {
            double seam = 0, step = 0, bands = 0;
            double x, y, z;
            byte r1, g1, b1, r2, g2, b2;
            int previous = -1;
            for (int j = 8; j < 120; j++)
            {
                Maps.Direction(0, j, 256, 128, out x, out y, out z);
                Worlds.Giant(p.Giant, x, y, z, out r1, out g1, out b1);
                if (previous >= 0) bands += Math.Abs(r1 + g1 - previous);
                previous = r1 + g1;
                Maps.Direction(255, j, 256, 128, out x, out y, out z);
                Worlds.Giant(p.Giant, x, y, z, out r2, out g2, out b2);
                seam += Math.Abs(r1 - r2);
                Maps.Direction(127, j, 256, 128, out x, out y, out z);
                Worlds.Giant(p.Giant, x, y, z, out r1, out g1, out b1);
                Maps.Direction(128, j, 256, 128, out x, out y, out z);
                Worlds.Giant(p.Giant, x, y, z, out r2, out g2, out b2);
                step += Math.Abs(r1 - r2);
            }
            Check.True(seam < 1.5 * step + 4 * 112, p.Name + " seam " + seam / 112 + " vs step " + step / 112);
            Check.True(bands / 112 > 1.5, p.Name + " banding " + bands / 112);
            means.Add(GiantMean(p.Giant));
        }
        for (int i = 0; i < means.Count; i++)
            for (int j = i + 1; j < means.Count; j++)
                Check.True(Distance(means[i], means[j]) > 20, giants[i].Name + " and " + giants[j].Name + " look alike");
    }
}

// How the giants look: weather, not ruled stripes.
public static class GiantWeatherTests
{
    delegate double Light(double x, double y, double z);

    static List<KeyValuePair<string, Light>> Giants()
    {
        List<KeyValuePair<string, Light>> all = new List<KeyValuePair<string, Light>>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Kind != "Giant") continue;
            GiantLook look = p.Giant;
            all.Add(new KeyValuePair<string, Light>(p.Name, delegate(double x, double y, double z)
            { byte r, g, b; Worlds.Giant(look, x, y, z, out r, out g, out b); return (r + g + b) / 3.0; }));
        }
        all.Add(new KeyValuePair<string, Light>("Ignavar", delegate(double x, double y, double z)
        { byte r, g, b; Worlds.GasGiant(x, y, z, out r, out g, out b); return (r + g + b) / 3.0; }));
        return all;
    }

    public static void BandsCurlAndEddyAndThePolesHaveStorms()
    {
        const int W = 512, H = 256;
        foreach (KeyValuePair<string, Light> giant in Giants())
        {
            double[] v = new double[W * H];
            double x, y, z;
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++) { Maps.Direction(i, j, W, H, out x, out y, out z); v[j * W + i] = giant.Value(x, y, z); }
            double along = 0, across = 0;
            for (int j = H / 5; j < 4 * H / 5; j++)
                for (int i = 0; i < W; i++)
                {
                    along += Math.Abs(v[j * W + (i + 1) % W] - v[j * W + i]);
                    across += Math.Abs(v[(j + 1) * W + i] - v[j * W + i]);
                }
            // ruled stripes change only from north to south
            Check.True(along / across > 0.55, giant.Key + " curls: change along the bands is " + (along / across) + " of that across them");
            double sum = 0, squares = 0;
            int n = 0;
            for (int j = 0; j < H / 12; j++)
                for (int i = 0; i < W; i += 2) { sum += v[j * W + i]; squares += v[j * W + i] * v[j * W + i]; n++; }
            double mean = sum / n, spread = Math.Sqrt(Math.Max(0, squares / n - mean * mean)) / Math.Max(mean, 1);
            Check.True(spread > 0.09, giant.Key + " is not a flat cap at the pole: variation " + spread);
        }
    }
}

// Polar ice has bays, outliers and bare patches: not one clean circle on every world.
public static class PolarCapTests
{
    public static void CapsHaveTornEdges()
    {
        string[] worlds = { "Cindrel", "Dreval", "Isarqe", "Nemmuth", "Tolvane", "Marwake", "Wyndrel", "Ormune" };
        const int Around = 360;
        foreach (string name in worlds)
        {
            World w = Worlds.ByName(name);
            int cap = w.Biomes.Length - 1;
            string last = w.Biomes[cap].Name;
            // airless worlds keep their ice in crater floors instead of a cap, and carry it under the same biome
            if (last.IndexOf("Polar") < 0 && last != "Rime") continue;
            // how far from the pole the ice reaches, longitude by longitude
            double low = 90, high = 0, sum = 0;
            for (int i = 0; i < Around; i++)
            {
                double longitude = i * Math.PI / 180, edge = 90;
                for (double latitude = 89.5; latitude > 55; latitude -= 0.5)
                {
                    double a = latitude * Math.PI / 180;
                    if (w.Sample(Math.Cos(a) * Math.Cos(longitude), Math.Sin(a), Math.Cos(a) * Math.Sin(longitude)).Biome != cap) break;
                    edge = latitude;
                }
                low = Math.Min(low, edge);
                high = Math.Max(high, edge);
                sum += edge;
            }
            Check.True(high - low > 6, name + " cap edge wanders only " + (high - low) + " degrees");
            Check.True(sum / Around > 66, name + " cap stays polar, mean edge " + sum / Around);
        }
    }
}

// Rings round two of the giants: clear of the planet, of everything that orbits it, and with gaps in them.
public static class RingTests
{
    public static void RingPicturesFadeAtBothEdgesAndHaveGaps()
    {
        const int W = 1024, H = 4;
        foreach (string name in new[] { "Ignavar", "Brevane" })
        {
            byte[] d = Maps.RingStrip(name, W, H);
            for (int i = 0; i < W; i++)
                for (int j = 1; j < H; j++)
                    Check.True(d[(j * W + i) * 4 + 3] == d[i * 4 + 3], name + " is the same all the way round");
            Check.True(d[3] == 0 && d[(W - 1) * 4 + 3] == 0, name + " fades out at both edges");
            int gaps = 0, most = 0;
            bool inRing = false;
            for (int i = 0; i < W; i++)
            {
                int a = d[i * 4 + 3];
                most = Math.Max(most, a);
                if (a > 80) inRing = true;
                else if (a < 25 && inRing) { gaps++; inRing = false; }
            }
            Check.True(gaps >= 3, name + " has gaps, got " + gaps);
            Check.True(most > 150 && most < 250, name + " is dense but never a solid sheet: " + most);
        }
    }

    public static void RingsStayClearOfTheirPlanetAndItsMoons()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        int ringed = 0;
        foreach (KeyValuePair<string, CfgNode> b in bodies)
        {
            CfgNode rings = b.Value.Node("Rings");
            if (rings == null) continue;
            ringed++;
            CfgNode ring = rings.Node("Ring");
            double inner = ring.Number("innerRadius"), outer = ring.Number("outerRadius");      // 1000 is the planet's radius
            Check.True(inner > 1100 && outer > inner + 200 && outer < 3000, b.Key + " ring " + inner + " to " + outer);
            double reach = outer / 1000 * b.Value.Node("Properties").Number("radius");
            foreach (KeyValuePair<string, CfgNode> m in bodies)
            {
                CfgNode orbit = m.Value.Node("Orbit");
                if (orbit == null || orbit.Value("referenceBody") != b.Key) continue;
                double lowest = orbit.Number("semiMajorAxis") * (1 - orbit.Number("eccentricity"));
                Check.True(lowest > reach * 1.5, m.Key + " flies through the rings of " + b.Key);
            }
            string texture = ring.Value("texture");
            Check.True(texture != null && File.Exists(Path.Combine(TestPaths.Root, "GameData", texture.Replace('/', Path.DirectorySeparatorChar))),
                       b.Key + " ring picture exists: " + texture);
        }
        Check.True(ringed == 5, "five ringed giants, got " + ringed);
    }
}
