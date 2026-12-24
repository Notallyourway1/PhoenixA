using System;
using System.Collections.Generic;
using System.Globalization;
using PhoenixSky;

// The stars of the nucleus: how they are drawn, and how their orbits behave.
public static class StarTests
{
    const double HorizonRadius = 2.954e13;

    public static void BrighterAndNearerStarsGlintLarger()
    {
        double dim = SkyMath.GlintAngle(300, 5e16), bright = SkyMath.GlintAngle(500000, 5e16);
        Check.True(bright > dim, "brighter is larger");
        Check.True(SkyMath.GlintAngle(5000, 5e15) > SkyMath.GlintAngle(5000, 5e16), "nearer is larger");
        Check.Near(SkyMath.GlintAngle(0, 5e16), 0.0009, 1e-12);          // still a visible point
        Check.Near(SkyMath.GlintAngle(1e6, 1e9), 0.008, 1e-12);          // never swamps the screen
        Check.Near(SkyMath.GlintAngle(1e6, 0), 0.008, 1e-12);
    }

    public static void GlintGivesWayToTheRealStarUpClose()
    {
        Check.Near(SkyMath.GlintFade(0.004, 0), 1, 1e-9);
        Check.Near(SkyMath.GlintFade(0.004, 0.004), 0, 1e-9);
        double mid = SkyMath.GlintFade(0.004, 0.002);
        Check.True(mid > 0 && mid < 1, "in between");
    }

    // Close to a big star the glint hands over to the real disk, but only if the camera can draw that disk.
    public static void AStarNeverVanishesBetweenGlintAndDisk()
    {
        const double Radius = 5.57e10;
        double angle, strength;
        SkyMath.StarGlint(100000, 5e16, Radius, 3e7, out angle, out strength);
        Check.Near(angle, SkyMath.GlintAngle(100000, 5e16), 1e-12);
        Check.True(strength > 0.99, "a distant point, " + strength);
        SkyMath.StarGlint(100000, 1e12, Radius, 1e30, out angle, out strength);
        Check.Near(strength, 0, 1e-9);                                  // the real disk is on screen
        SkyMath.StarGlint(100000, 1e12, Radius, 3e7, out angle, out strength);
        Check.Near(strength, 1, 1e-9);                                  // it is not: stand in for it
        Check.True(angle >= Math.Asin(Radius / 1e12), "stand-in is at least as big as the star");
    }

    public static void MagnetarBlinksOnItsSpinPeriod()
    {
        double low = 1, high = 0;
        for (int i = 0; i < 400; i++)
        {
            double v = SkyMath.Pulse(i * 3.76 / 400);
            low = Math.Min(low, v);
            high = Math.Max(high, v);
            Check.Near(SkyMath.Pulse(i * 3.76 / 400 + 3.76 * 7), v, 1e-6);
        }
        Check.True(low >= 0.25 && low < 0.35 && high > 0.95 && high <= 1, "range " + low + " to " + high);
    }

    public static void DustCloudStretchesAsItDives()
    {
        double far = SkyMath.CloudStretch(1764, 36, 1764), near = SkyMath.CloudStretch(36, 36, 1764);
        Check.Near(far, 1, 1e-9);
        Check.Near(near, 7, 1e-9);
        Check.True(SkyMath.CloudStretch(200, 36, 1764) > SkyMath.CloudStretch(900, 36, 1764), "rising inwards");
        Check.Near(SkyMath.CloudStretch(100, 100, 100), 1, 1e-9);       // circular orbit: no stretch
    }

    // ---- the star definitions ----

    static Dictionary<string, CfgNode> Stars()
    {
        Dictionary<string, CfgNode> d = new Dictionary<string, CfgNode>();
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
            if (b.Key != "PhoenixA" && b.Value.Node("ScaledVersion").Value("type") == "Star") d.Add(b.Key, b.Value);
        Check.True(d.Count == 33, "thirty-three stars, got " + d.Count);
        return d;
    }

    public static double Element(CfgNode b, string key) { return b.Node("Orbit").Number(key); }

    public static void EveryStarHasItsSkyEntryAndTheMixIsVaried()
    {
        Dictionary<string, CfgNode> stars = Stars();
        Dictionary<string, int> looks = new Dictionary<string, int>();
        List<string> listed = new List<string>();
        foreach (CfgNode n in ConfigTests.All("PHOENIX_STAR"))
        {
            string name = n.Value("body");
            Check.True(stars.ContainsKey(name), name + " is one of the stars");
            Check.True(!listed.Contains(name), name + " listed once");
            listed.Add(name);
            Check.True(n.Number("luminosity") >= 0 && n.Value("colour").Split(',').Length == 3, name + " values");
            looks[n.Value("look")] = 1;
        }
        Check.True(listed.Count == stars.Count, "every star listed, got " + listed.Count);
        foreach (string look in new string[] { "star", "wind", "cloud", "pulsar", "compact", "hole" })
            Check.True(looks.ContainsKey(look), "has a " + look);
        double smallest = 1e30, largest = 0;
        foreach (CfgNode s in stars.Values)
        {
            double r = s.Node("Properties").Number("radius");
            smallest = Math.Min(smallest, r);
            largest = Math.Max(largest, r);
        }
        Check.True(smallest < 1e4 && largest > 5e10, "from a neutron star to a red supergiant");
    }

    static double[] Normal(CfgNode b)
    {
        double i = Element(b, "inclination") * Math.PI / 180, o = Element(b, "longitudeOfAscendingNode") * Math.PI / 180;
        return new double[] { Math.Sin(i) * Math.Sin(o), Math.Cos(i), -Math.Sin(i) * Math.Cos(o) };
    }

    static double Tilt(double[] a, double[] b)
    {
        return Math.Acos(Math.Max(-1, Math.Min(1, a[0] * b[0] + a[1] * b[1] + a[2] * b[2]))) * 180 / Math.PI;
    }

    public static void OrbitsLookLikeARealGalacticNucleus()
    {
        Dictionary<string, CfgNode> stars = Stars();
        double[] disk = Normal(ConfigTests.Bodies()["PHA_Ignavar"]);          // the accretion disk's plane
        // inner "S" stars: very stretched, every which way
        foreach (string n in new string[] { "PHA_S1", "PHA_S2", "PHA_S3", "PHA_S4", "PHA_S5" })
            Check.True(Element(stars[n], "eccentricity") >= 0.75, n + " is stretched");
        Check.True(Element(stars["PHA_S3"], "eccentricity") > 0.98, "one extreme plunger");
        // young massive stars share one tilted disk with milder orbits
        double[] young = Normal(stars["PHA_D1"]);
        foreach (string n in new string[] { "PHA_D1", "PHA_D2", "PHA_D3", "PHA_D4", "PHA_E1" })
        {
            Check.True(Tilt(young, Normal(stars[n])) < 5, n + " lies in the young disk");
            Check.True(Element(stars[n], "eccentricity") <= 0.45, n + " is mildly eccentric");
        }
        Check.True(Tilt(young, disk) > 40, "young disk is tilted to the accretion disk");
        // old giants: no common plane, and mostly farther out
        string[] old = { "PHA_R1", "PHA_R2", "PHA_R3", "PHA_M1" };
        for (int a = 0; a < old.Length; a++)
        {
            Check.True(Element(stars[old[a]], "semiMajorAxis") > 4000 * HorizonRadius, old[a] + " is far out");
            for (int b = a + 1; b < old.Length; b++)
                Check.True(Tilt(Normal(stars[old[a]]), Normal(stars[old[b]])) > 30, old[a] + " and " + old[b] + " differ");
        }
    }

    public static void StarsAroundTheHoleNeitherPlungeInNorEscape()
    {
        CfgNode hole = ConfigTests.Bodies()["PhoenixA"];
        double soi = hole.Node("Properties").Number("sphereOfInfluence");
        foreach (KeyValuePair<string, CfgNode> s in Stars())
        {
            if (s.Value.Node("Orbit").Value("referenceBody") != "PhoenixA") continue;
            double a = Element(s.Value, "semiMajorAxis"), e = Element(s.Value, "eccentricity");
            double own = s.Value.Node("Properties").Number("sphereOfInfluence");
            Check.True(e >= 0 && e < 0.99, s.Key + " bound orbit");
            Check.True(a * (1 - e) > 10 * HorizonRadius, s.Key + " stays clear of the horizon");
            Check.True(a * (1 + e) + own < soi, s.Key + " stays inside the nucleus");
        }
    }

    public static double[] Point(CfgNode b, double nu)
    {
        double a = Element(b, "semiMajorAxis"), e = Element(b, "eccentricity");
        double i = Element(b, "inclination") * Math.PI / 180, o = Element(b, "longitudeOfAscendingNode") * Math.PI / 180;
        double u = Element(b, "argumentOfPeriapsis") * Math.PI / 180 + nu;
        double r = a * (1 - e * e) / (1 + e * Math.Cos(nu));
        return new double[]
        {
            r * (Math.Cos(o) * Math.Cos(u) - Math.Sin(o) * Math.Sin(u) * Math.Cos(i)),
            r * (Math.Sin(o) * Math.Cos(u) + Math.Cos(o) * Math.Sin(u) * Math.Cos(i)),
            r * (Math.Sin(u) * Math.Sin(i))
        };
    }

    static double Gap(double[] p, double[] q)
    {
        double x = p[0] - q[0], y = p[1] - q[1], z = p[2] - q[2];
        return Math.Sqrt(x * x + y * y + z * z);
    }

    // closest distance between two orbit paths: coarse sweep, then shrink around the best few
    public static double ClosestApproach(CfgNode a, CfgNode b, double[][] pa, double[][] pb)
    {
        int n = pa.Length;
        double[] best = { 1e300, 1e300, 1e300, 1e300 };
        int[] bi = new int[4], bj = new int[4];
        for (int i = 0; i < n; i++)
        {
            double rowBest = 1e300;
            int rowJ = 0;
            for (int j = 0; j < n; j++)
            {
                double d = Gap(pa[i], pb[j]);
                if (d < rowBest) { rowBest = d; rowJ = j; }
            }
            int worst = 0;
            for (int k = 1; k < 4; k++) if (best[k] > best[worst]) worst = k;
            if (rowBest < best[worst]) { best[worst] = rowBest; bi[worst] = i; bj[worst] = rowJ; }
        }
        double closest = 1e300;
        for (int k = 0; k < 4; k++)
        {
            double u = bi[k] * 2 * Math.PI / n, v = bj[k] * 2 * Math.PI / n, step = 2 * Math.PI / n, d = best[k];
            for (int it = 0; it < 40; it++)
            {
                for (int du = -1; du <= 1; du++)
                    for (int dv = -1; dv <= 1; dv++)
                    {
                        double t = Gap(Point(a, u + du * step), Point(b, v + dv * step));
                        if (t < d) { d = t; u += du * step; v += dv * step; }
                    }
                step *= 0.7;
            }
            closest = Math.Min(closest, d);
        }
        return closest;
    }

    public static void NoStarOrbitCanEverMeetAPlanetOrAnotherStar()
    {
        Dictionary<string, CfgNode> all = ConfigTests.Bodies();
        List<string> names = new List<string>();
        foreach (KeyValuePair<string, CfgNode> b in all)
            if (b.Key != "PhoenixA" && b.Value.Node("Orbit").Value("referenceBody") == "PhoenixA") names.Add(b.Key);
        Dictionary<string, double[][]> paths = new Dictionary<string, double[][]>();
        foreach (string n in names)
        {
            double[][] p = new double[360][];
            for (int i = 0; i < p.Length; i++) p[i] = Point(all[n], i * 2 * Math.PI / p.Length);
            paths[n] = p;
        }
        List<string> problems = new List<string>();
        for (int i = 0; i < names.Count; i++)
            for (int j = i + 1; j < names.Count; j++)
            {
                CfgNode a = all[names[i]], b = all[names[j]];
                double gap = ClosestApproach(a, b, paths[names[i]], paths[names[j]]);
                double need = 10 * (a.Node("Properties").Number("sphereOfInfluence") + b.Node("Properties").Number("sphereOfInfluence"));
                // a star must also never come close enough to light up a planet
                bool starA = a.Node("ScaledVersion").Value("type") == "Star", starB = b.Node("ScaledVersion").Value("type") == "Star";
                if (starA != starB) need = Math.Max(need, LightReach(starA ? a : b));
                if (gap < need) problems.Add(names[i] + "/" + names[j] + " " + gap.ToString("G3") + " < " + need.ToString("G3"));
            }
        Check.True(problems.Count == 0, string.Join("; ", problems.ToArray()));
    }

    // A world that is far from its star is dim, not black: at 5.6 "au", where the farthest one goes round, some 40 in 100 are left. And what
    // falls on the worlds is paler than the star, but still of its colour: a red dwarf is not to light up a white day.
    public static void FarWorldsAreLitAndKeepTheirColours()
    {
        int seen = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode scaled = b.Value.Node("ScaledVersion");
            if (scaled.Value("type") != "Star" || b.Key == "PhoenixA") continue;
            CfgNode light = scaled.Node("Light");
            if (light.Value("givesOffLight") == "false") continue;
            seen++;
            double au = light.Number("sunAU");
            foreach (string which in new[] { "IntensityCurve", "ScaledIntensityCurve", "IVAIntensityCurve" })
            {
                double unit = which[0] == 'S' ? 6000 : 1, top = which[0] == 'I' && which[1] == 'V' ? 0.9 : 1, last = 2;
                List<double[]> keys = new List<double[]>();
                foreach (KeyValuePair<string, string> v in light.Node(which).Values)
                    keys.Add(Array.ConvertAll(v.Value.Split(' '), n => double.Parse(n, CultureInfo.InvariantCulture)));
                foreach (double[] k in keys) { Check.True(k[1] < last, b.Key + ": the light only ever falls"); last = k[1]; }
                Check.Near(keys[1][0] * unit / au, 1, 0.001);
                Check.True(keys[2][1] >= 0.65 * top && keys[2][0] * unit >= 2.99 * au, b.Key + " still lights its worlds at three au");
                Check.True(keys[3][1] >= 0.45 * top && keys[3][0] * unit >= 4.99 * au, b.Key + " still lights its worlds at five au");
            }
            double[] own = Rgb(b.Value.Node("Orbit").Value("color"));
            foreach (string which in new[] { "sunlightColor", "scaledSunlightColor", "IVASunColor" })
            {
                double[] falls = Rgb(light.Value(which));
                for (int i = 0; i < 3; i++) Check.Near(falls[i], (1 + own[i]) / 2, 0.002);
            }
        }
        Check.True(seen == 32, "thirty-two shining stars, got " + seen);
    }

    static double[] Rgb(string colour)
    {
        return Array.ConvertAll(colour.Split(','), n => double.Parse(n, CultureInfo.InvariantCulture));
    }

    public static double LightReach(CfgNode star)
    {
        CfgNode light = star.Node("ScaledVersion").Node("Light");
        if (light.Value("givesOffLight") == "false") return 0;
        List<KeyValuePair<string, string>> curve = light.Node("IntensityCurve").Values;
        string[] last = curve[curve.Count - 1].Value.Split(' ');
        Check.True(last[1] == "0", "light curve ends dark");
        return double.Parse(last[0], CultureInfo.InvariantCulture);
    }
}

// Close-up looks: every star and black hole names a corona of its own, drawn and animated by the plugin.
public static class CoronaTests
{
    public static void EveryStarAndBlackHoleHasItsOwnAnimatedCorona()
    {
        HashSet<string> seen = new HashSet<string>(), kinds = new HashSet<string>();
        foreach (CfgNode n in ConfigTests.All("PHOENIX_STAR"))
        {
            string name = n.Value("body"), kind = n.Value("corona");
            Check.True(GlowStyles.Known(kind), name + " has a corona kind the plugin knows: " + kind);
            Check.True((kind == "hole") == (n.Value("look") == "hole"), name + ": black holes and only they get a hole's");
            GlowStyle s = GlowStyles.For(kind, name);
            Check.True(seen.Add(s.Seed + "/" + s.Reach + "/" + s.SpikeAngle), name + " looks like no other");
            kinds.Add(kind);
        }
        Check.True(seen.Count == 33, "all thirty-three, got " + seen.Count);
        Check.True(kinds.Count >= 9, "many kinds, got " + kinds.Count);
    }

    // the old still pictures would lie over the moving ones
    public static void NoStaticCoronaIsLeftUnderTheAnimatedOne()
    {
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
            if (b.Value.Node("ScaledVersion").Value("type") == "Star")
                Check.True(b.Value.Node("ScaledVersion").Node("Coronas") == null, b.Key + " still has a Kopernicus corona");
    }
}
