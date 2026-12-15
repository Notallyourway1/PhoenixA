using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PhoenixTex;

// The home switch: HomeSwitch.cfg names a world of the pack, and Configs\HomeSwitch.cfg puts the Space Center there.
public static class HomeTests
{
    static readonly string Maps = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData");
    static readonly string Setting = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "HomeSwitch.cfg");
    static readonly string Patches = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "HomeSwitch.cfg");

    static List<KeyValuePair<string, CfgNode>> Switches()
    {
        List<KeyValuePair<string, CfgNode>> list = new List<KeyValuePair<string, CfgNode>>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Patches), Patches).Nodes)
        {
            Match m = Regex.Match(n.Name, @"#PhoenixHome\[([^\]]*)\]");
            if (m.Success) list.Add(new KeyValuePair<string, CfgNode>(m.Groups[1].Value, n));
        }
        return list;
    }

    // ModuleManager's own way with a * in a filter
    static bool Finds(string filter, string value)
    {
        return Regex.IsMatch(value, "^" + Regex.Escape(filter).Replace(@"\*", ".*").Replace(@"\?", ".") + "$");
    }

    // HomeLight reads how far the pack is stretched off three of its own orbits: their sizes must be the configs', each
    // round a star of the pack, and none of them changed by the home switch
    public static void TheStarsAreMeasuredOnThePacksOwnOrbits()
    {
        string configs = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs");
        List<CfgNode> bodies = new List<CfgNode>();
        foreach (string file in Directory.GetFiles(configs, "*.cfg"))
            if (Path.GetFileName(file) != "HomeSwitch.cfg") CfgNode.Parse(File.ReadAllText(file), file).Find("Body", bodies);
        string[] names = PhoenixSky.SkyMath.Yardsticks;
        double[] made = PhoenixSky.SkyMath.YardstickOrbits;
        Check.True(names.Length == 3 && made.Length == 3, "three orbits, so that the middle one counts");
        for (int i = 0; i < names.Length; i++)
        {
            List<CfgNode> found = bodies.FindAll(b => b.Value("name") == names[i] && b.Node("Orbit") != null);     // other mods' nodes have none
            Check.True(found.Count == 1, names[i] + " is given an orbit once");
            CfgNode orbit = found[0].Node("Orbit");
            Check.True(orbit.Number("semiMajorAxis") == made[i], "SkyMath.YardstickOrbits has " + names[i] + "'s orbit as the configs give it");
            string parent = orbit.Value("referenceBody");
            Check.True(parent == "PhoenixA" || bodies.Exists(b => b.Value("name") == parent && b.Node("Template") != null && b.Node("Template").Value("name") == "Sun"),
                       names[i] + " goes round a star of the pack, got " + parent);
        }
        Check.True(!Regex.IsMatch(File.ReadAllText(Patches), "semiMajorAxis"), "the home switch changes no orbit's size");
        Check.True(PhoenixSky.SkyMath.KerbinOrbit == 13599840256.0, "SkyMath.KerbinOrbit is stock Kerbin's orbit");
    }

    public static void TheStretchIsTheMiddleOneOfThoseFound()
    {
        double[] made = { 100, 200, 300 };
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 100, 200, 300 }, made) == 1, "as made: 1");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 250, 500, 750 }, made) == 2.5, "all stretched alike: that");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 10, 200, 300 }, made) == 1, "one orbit changed by hand: the other two count");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 0, 400, 600 }, made) == 2, "a world not there is left out");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 0, 0, 0 }, made) == 0, "none there: 0");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { double.NaN, double.PositiveInfinity, 300 }, made) == 1, "no number is no orbit");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 100, 2000, 300 }, made) == 1, "one orbit made larger, in the middle: the other two count");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 100, 200, 3000 }, made) == 1, "one orbit made larger, at the end: the other two count");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { 0, 0, 600 }, made) == 2, "two worlds not there: the one left counts");
        Check.True(PhoenixSky.SkyMath.Stretched(new double[] { double.PositiveInfinity, double.PositiveInfinity, 300 }, made) == 1, "endless is no orbit either");
    }

    // Kcalbeloh's home switch: the Kerbin gate goes with stock Kerbin (Nibrek) while Kcalbeloh's own wormholes lead there,
    // and hangs close over the new home when Nibrek is gone or cut off, with the gate back no longer saying Kerbin.
    // Whatever the settings, exactly one of the three patches fits.
    public static void TheKerbinGateFollowsKcalbelohsSwitch()
    {
        string file = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Gates.cfg");
        List<CfgNode> kcal = CfgNode.Parse(File.ReadAllText(file), file).Nodes.FindAll(n => n.Name.Contains("KcalbelohSystemSettings"));
        Check.True(kcal.Count == 3, "three patches for Kcalbeloh's switch, got " + kcal.Count);
        foreach (CfgNode n in kcal)
        {
            Check.True(n.Name.StartsWith("@Kopernicus:HAS[") && n.Name.Contains("@KcalbelohSystemSettings:HAS[#HomeSwitchEnabled[?rue]"), n.Name + " asks whether the switch is on");
            Check.True(n.Name.EndsWith(":AFTER[PhoenixA]:NEEDS[Singularity,KopernicusExpansion]"), n.Name + " runs after this pack's bodies, with the gate's mods");
        }
        foreach (bool nibrek in new[] { true, false })
            foreach (bool wormholesOff in new[] { true, false })
            {
                string setting = (nibrek ? "Nibrek there" : "Nibrek gone") + (wormholesOff ? ", wormholes off" : ", wormholes on");
                List<CfgNode> fit = kcal.FindAll(n =>
                    !(n.Name.Contains("HAS[@Body[Nibrek]") && !nibrek) && !(n.Name.Contains("HAS[!Body[Nibrek]") && nibrek)
                    && !(n.Name.Contains("#Wormholes[?alse]") && !wormholesOff) && !(n.Name.Contains("~Wormholes[?alse]") && wormholesOff));
                Check.True(fit.Count == 1, setting + ": one patch fits, got " + fit.Count);
                if (fit.Count != 1) continue;
                CfgNode gate = fit[0].Node("@Body[PHA_GateKerbin]"), back = fit[0].Node("@Body[PHA_GateIgnavar]");
                Check.True(gate != null && gate.Node("@Orbit") != null, setting + ": the patch moves the gate");
                if (gate == null || gate.Node("@Orbit") == null) continue;
                if (nibrek && !wormholesOff)
                {
                    Check.True(gate.Node("@Orbit").Value("@referenceBody") == "Nibrek" && back == null, setting + ": round Nibrek, the gate back still to Kerbin");
                    continue;
                }
                Check.True(gate.Node("@Orbit").Value("@referenceBody") == null, setting + ": still round the world named Kerbin, the new home");
                Check.True(gate.Node("@Orbit").Value("@semiMajorAxis") == "#$../../Body[Kerbin]/Properties/radius$" && gate.Node("@Orbit").Value("@semiMajorAxis *") == "3",
                           setting + ": at three times the new home's radius");
                Check.True(gate.Node("@Properties").Value("@sphereOfInfluence") == "300000", setting + ": a reach that fits inside a moon's");
                Check.True(back != null && back.Node("@Properties").Value("@displayName") == "Ignavar Home Gate^N", setting + ": the gate back no longer says Kerbin");
            }
    }

    // A switch set to False, or to Kerbin and the like, means home stays: no warning for it, ours or another pack's, and
    // none of those words may ever move the Space Center.
    public static void TheSwitchIsOffOnlyForTheOffWords()
    {
        foreach (string off in new[] { "False", "false", " False ", "", null, "Kerbin", "KERBIN", "None", "off", "No", "0" })
            Check.True(PhoenixSky.SkyMath.SwitchOff(off), "'" + off + "' is off");
        foreach (HomeSite s in Home.Sites)
            foreach (string on in new[] { s.World, "PHA_" + s.World, s.World.ToLowerInvariant() })
                Check.True(!PhoenixSky.SkyMath.SwitchOff(on), on + " is on");
        foreach (string on in new[] { "True", "Efil", "Poseidon", "Kerbol" })
            Check.True(!PhoenixSky.SkyMath.SwitchOff(on), on + " is not one of the off words");
        foreach (string off in PhoenixSky.SkyMath.SwitchOffWords)
            foreach (string written in new[] { off, off.ToLowerInvariant(), off.ToUpperInvariant() })
                foreach (KeyValuePair<string, CfgNode> p in Switches())
                    Check.True(!Finds(p.Key, written), "'" + written + "' finds no home");
    }

    public static void TheConfigIsWhatTheGeneratorWrites()
    {
        string made = Home.Config(Maps).Replace("\r\n", "\n"), shipped = File.ReadAllText(Patches).Replace("\r\n", "\n");
        Check.True(made == shipped, "Configs/HomeSwitch.cfg is what Home.cs writes: run build.ps1 textures");
    }

    public static void TheSettingIsOffAndNamesEveryHome()
    {
        string text = File.ReadAllText(Setting);
        List<CfgNode> nodes = CfgNode.Parse(text, Setting).Nodes;
        Check.True(nodes.Count == 1 && nodes[0].Name == "PHOENIX_HOME", "one node, PHOENIX_HOME");
        Check.True(nodes[0].Value("HomeSwitch") == "False", "the pack is shipped with Kerbin as home");
        foreach (HomeSite s in Home.Sites)
            Check.True(Regex.IsMatch(text, @"(?m)^//   " + s.World + @"\s"), "the setting file tells of " + s.World);
        foreach (Match m in Regex.Matches(text, @"(?m)^//   ([A-Z][a-z]+)\s"))
            Check.True(Array.Exists(Home.Sites, s => s.World == m.Groups[1].Value), m.Groups[1].Value + " is one of the homes");
    }

    // whichever way the name is written, it finds its own world and no other
    public static void ANameFindsItsOwnWorldOnly()
    {
        Dictionary<string, int> found = new Dictionary<string, int>();
        foreach (HomeSite s in Home.Sites)
            foreach (string written in new[] { s.World, "PHA_" + s.World, s.World.ToLowerInvariant(), " " + s.World })
            {
                int patches = 0;
                foreach (KeyValuePair<string, CfgNode> p in Switches())
                {
                    if (!Finds(p.Key, written)) continue;
                    patches++;
                    string home = p.Value.Value("%HomeWorldName") ?? p.Value.Value("%mainMenuBody");
                    Check.True(home == "PHA_" + s.World, written + " leads to " + home);
                }
                Check.True(patches == 2, written + " finds its two patches, got " + patches);
            }
        foreach (string none in new[] { "False", "false", "True", "None", "Kerbin", "Kerbol", "", "Ignavar", "Yselde", "PhoenixA" })
            foreach (KeyValuePair<string, CfgNode> p in Switches())
                Check.True(!Finds(p.Key, none), none + " finds no home");
    }

    // with the switch off nothing may change: every patch asks for a home first, or only carries the setting about
    public static void NothingHappensWhileTheSwitchIsOff()
    {
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Patches), Patches).Nodes)
        {
            if (n.Name.Contains("#PhoenixHome[") || n.Name.Contains("#PhoenixMoved[")) continue;
            Check.True(n.Nodes.Count == 0, n.Name + " changes no body");
            foreach (KeyValuePair<string, string> v in n.Values)
                Check.True(v.Key.EndsWith("PhoenixHome") || v.Key.EndsWith("PhoenixMoved") || (v.Key == "@HomeWorldName" && v.Value == "Kerbin" && n.Name.Contains("#HomeWorldName[PHA_")),
                           n.Name + " only carries the setting: " + v.Key);
        }
    }

    public static void EveryHomeIsALivingWorldWithASpaceCenter()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        int homes = 0;
        foreach (KeyValuePair<string, CfgNode> p in Switches())
        {
            if (p.Value.Value("%mainMenuBody") == null) continue;
            homes++;
            List<CfgNode> changed = p.Value.Nodes;
            Check.True(changed.Count == 1, "one body is changed");
            string body = Regex.Match(changed[0].Name, @"^@Body\[(PHA_\w+)\]$").Groups[1].Value;
            Check.True(body == p.Value.Value("%mainMenuBody") && bodies.ContainsKey(body), body + " is the new home");
            CfgNode from = bodies[body].Node("Template");
            Check.True(from.Value("name") == "Laythe" && from.Value("removeOcean") == null, body + " has air a kerbal can breathe and a sea");
            CfgNode centre = changed[0].Node("SpaceCenter"), flat = changed[0].Node("@PQS").Node("@Mods").Node("MapDecalTangent");
            double radius = bodies[body].Node("Properties").Number("radius"), lat = centre.Number("latitude"), lon = centre.Number("longitude");
            Check.True(Math.Abs(lat) < 10 && Math.Abs(lon) <= 180, body + ": close to the equator");
            // the flat ground has its middle 2030 m south of the Space Center's, and both stand at the same height
            Check.Near((lat - flat.Node("Position").Number("latitude")) * DayTests.Degree * radius, 2030, 5);
            Check.Near(flat.Node("Position").Number("longitude"), lon, 1e-6);
            Check.Near(centre.Number("repositionRadiusOffset") - flat.Number("absoluteOffset"), 42.7, 0.01);
            // the runway runs east and west
            Check.Near(Math.IEEERemainder(centre.Number("reorientFinalAngle") + lon - 270, 360), 0, 1e-3);
            Check.Near(Math.IEEERemainder(flat.Number("angle") + centre.Number("reorientFinalAngle") - 205, 360), 0, 1e-3);
        }
        Check.True(homes == Home.Sites.Length, homes + " homes of " + Home.Sites.Length);
    }

    // level ground a little above the sea, and the sea not far off to the east, where rockets drop their stages
    public static void EverySpaceCenterStandsOnLevelGroundByTheSea()
    {
        foreach (HomeSite s in Home.Sites)
        {
            HomeGround g = new HomeGround(s.World, Maps);
            double level = Home.Level(s, g), low = double.MaxValue, high = double.MinValue, rim = 0;
            for (double r = 0; r <= 9000; r += 500)
                for (int k = 0; k < 32; k++)
                {
                    double h = g.Height(s.Latitude, s.Longitude, r * Math.Sin(k * Math.PI / 16), r * Math.Cos(k * Math.PI / 16));
                    if (r <= 4000) { low = Math.Min(low, h); high = Math.Max(high, h); }
                    if (r >= 6000) rim = Math.Max(rim, h - level);
                }
            Check.True(level >= 45 && level < 200, s.World + ": the Space Center stands " + level + " m above the sea");
            Check.True(low > 15 && high - low < 120, s.World + ": the ground under it is level, from " + low.ToString("F0") + " to " + high.ToString("F0") + " m");
            Check.True(rim < 220, s.World + ": no hills close round it, the highest " + rim.ToString("F0") + " m up");
            double coast = 0;
            int wet = 0, steps = 0;
            for (double d = 5000; d <= 100000; d += 1000)
            {
                bool sea = g.Height(s.Latitude, s.Longitude, d, 0) < -10;
                if (sea && coast == 0) coast = d;
                if (d > 25000) { steps++; if (sea) wet++; }
            }
            Check.True(coast > 0 && coast <= 22000, s.World + ": the sea begins " + coast / 1000 + " km to the east");
            Check.True(wet > steps / 2, s.World + ": and goes on, " + 100 * wet / steps + "%");
        }
    }

    static double Number(CfgNode n, string key) { return n.Number(key); }

    // A new save begins with the sun well up and hours of daylight to come. And a moon's giant is in the sky, but not in
    // front of the sun.
    public static void ASaveBeginsInTheMorning()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (KeyValuePair<string, CfgNode> p in Switches())
        {
            if (p.Value.Value("%mainMenuBody") == null) continue;
            string body = p.Value.Value("%mainMenuBody");
            CfgNode to = p.Value.Nodes[0], b = bodies[body];
            double turn = to.Node("@Properties").Number("%initialRotation");
            double lat = to.Node("SpaceCenter").Number("latitude"), lon = to.Node("SpaceCenter").Number("longitude");
            CfgNode orbit = to.Node("@Orbit");
            if (orbit != null)
            {
                List<KeyValuePair<string, string>> was = b.Node("Orbit").Values;        // a copy parsed for this test alone
                int at = was.FindIndex(v => v.Key == "meanAnomalyAtEpoch");
                was[at] = new KeyValuePair<string, string>("meanAnomalyAtEpoch", orbit.Value("@meanAnomalyAtEpoch"));
            }
            double[] host = Place(bodies, body), star = host;
            string centre = b.Node("Orbit").Value("referenceBody");
            bool moon = !IsSun(bodies, centre);
            if (moon)
            {
                double[] more = Place(bodies, centre);
                star = new[] { host[0] + more[0], host[1] + more[1], host[2] + more[2] };
            }
            double east;
            double up = Up(star, turn, lat, lon, out east);
            CfgNode own = b.Node("Properties");
            double day = own.Value("tidallyLocked") == "true" ? DayTests.Period(b, DayTests.Gm(bodies[centre])) : own.Number("rotationPeriod");
            if (!moon && own.Value("tidallyLocked") != "true" && day < 0) day = double.PositiveInfinity;      // one face to its sun for ever
            double left = (90 + (day > 0 ? east : -east)) / 360 * Math.Abs(day) / 3600;
            Check.True(up > 24, body + ": the sun is " + up.ToString("F0") + " degrees up");
            Check.True(left > 1.6 && left < 1e3 || double.IsInfinity(left), body + ": hours of daylight to come: " + left.ToString("F1"));
            Check.True(Math.Abs(east) < 55, body + ": the sun stands " + east.ToString("F0") + " degrees east of overhead");
            if (!moon) continue;
            double there;
            double giant = Up(host, turn, lat, lon, out there), size = Math.Asin(bodies[centre].Node("Properties").Number("radius") / Length(host)) / DayTests.Degree;
            Check.True(giant > size + 3, body + ": its giant is " + giant.ToString("F0") + " degrees up and " + (2 * size).ToString("F0") + " wide");
            double apart = Math.Acos((host[0] * star[0] + host[1] * star[1] + host[2] * star[2]) / Length(host) / Length(star)) / DayTests.Degree;
            Check.True(apart > size + 5, body + ": the giant is not in front of the sun, " + apart.ToString("F0") + " degrees away");
        }
    }

    static bool IsSun(Dictionary<string, CfgNode> bodies, string name)
    {
        return name == "PhoenixA" || (bodies.ContainsKey(name) && bodies[name].Node("ScaledVersion") != null && bodies[name].Node("ScaledVersion").Value("type") == "Star");
    }

    static double Length(double[] v) { return Math.Sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2]); }

    static double[] Place(Dictionary<string, CfgNode> bodies, string body)
    {
        return DayTests.Place(bodies[body], DayTests.Gm(bodies[bodies[body].Node("Orbit").Value("referenceBody")]), 0);
    }

    // how high over the ground at lat, lon stands what the world goes round (the world is at "from" it), and how far east of overhead
    static double Up(double[] from, double turn, double lat, double lon, out double east)
    {
        double high = Math.Asin(-from[2] / Length(from)), over = Math.Atan2(-from[1], -from[0]) / DayTests.Degree - turn;
        east = Math.IEEERemainder(over - lon, 360);
        double a = lat * DayTests.Degree;
        return Math.Asin(Math.Sin(a) * Math.Sin(high) + Math.Cos(a) * Math.Cos(high) * Math.Cos(east * DayTests.Degree)) / DayTests.Degree;
    }
}
