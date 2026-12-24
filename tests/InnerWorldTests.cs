using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixTex;

// The worlds closest to the black hole: where they sit, what a kerbal can stand, what can be mined there, and what a
// visit is worth.
public static class InnerWorldTests
{
    const double HorizonRadius = 2.954e13;
    const double DiskOuter = 50 * HorizonRadius;
    const double KerbinDistance = 13599840256.0;
    const double Stefan = 5.67e-8;

    static readonly string[] Planets = { "PHA_Vardusk", "PHA_Thessryn", "PHA_Ossuvar", "PHA_Aubrin" };
    static readonly string[] Solid = { "PHA_Vardusk", "PHA_Thessryn", "PHA_Kovarre", "PHA_Penumel", "PHA_Aubrin" };

    static double Sma(CfgNode b) { return b.Node("Orbit").Number("semiMajorAxis"); }
    static double Ecc(CfgNode b) { return b.Node("Orbit").Number("eccentricity"); }

    public static void TheNewWorldsCircleCloserThanAnyOtherPlanetAndClearOfTheDisk()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        double closestOld = double.MaxValue;
        foreach (KeyValuePair<string, CfgNode> b in bodies)
            if (b.Value.Node("Orbit").Value("referenceBody") == "PhoenixA" && b.Value.Node("ScaledVersion").Value("type") != "Star"
                && Array.IndexOf(Planets, b.Key) < 0 && b.Key != "PHA_Crevane")
                closestOld = Math.Min(closestOld, Sma(b.Value));
        foreach (string name in Planets)
        {
            CfgNode b = bodies[name];
            Check.True(b.Node("Orbit").Value("referenceBody") == "PhoenixA", name + " circles the black hole");
            Check.True(Sma(b) < closestOld, name + " is closer than any other planet");
            Check.True(Sma(b) * (1 - Ecc(b)) > 1.2 * DiskOuter, name + " is well outside the disk");
        }
    }

    // a kerbal on a spacewalk takes 800 K; a part soaks up more light than it gives off, so allow for half as much again
    public static void AKerbalOutsideSurvivesTheLightAtEveryInnerWorld()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        double luminosity = bodies["PhoenixA"].Node("ScaledVersion").Node("Light").Number("luminosity");
        foreach (string name in Planets)
        {
            CfgNode b = bodies[name];
            double closest = Sma(b) * (1 - Ecc(b));
            double flux = luminosity * Math.Pow(KerbinDistance / closest, 2);
            double kelvin = Math.Pow(flux * 1.5 / (4 * Stefan), 0.25);
            Check.True(kelvin < 790, name + " bakes a spacewalker at " + kelvin.ToString("F0") + " K");
        }
    }

    // Crevane is inside the disk, where nothing could live: the cloud round it takes most of the light. The gate, the moon and
    // every place round the planet a craft would stop at lie in the shade.
    public static void TheBrokenWorldsCloudKeepsItsVisitorsAlive()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        List<CfgNode> all = ConfigTests.All("PHOENIX_SHATTER");
        Check.True(all.Count == 1 && all[0].Value("body") == "PHA_Crevane", "one broken world");
        double full = all[0].Number("shadeFull"), none = all[0].Number("shadeNone"), least = all[0].Number("shadeLeast");
        double sma = Sma(bodies["PHA_Crevane"]), flux = bodies["PhoenixA"].Node("ScaledVersion").Node("Light").Number("luminosity") * Math.Pow(KerbinDistance / sma, 2);
        Check.True(sma > 20 * HorizonRadius && sma < 0.7 * DiskOuter, "inside the disk");
        Check.True(Math.Pow(flux * 1.5 / (4 * Stefan), 0.25) > 1300, "deadly without the shade");
        double soi = bodies["PHA_Crevane"].Node("Properties").Number("sphereOfInfluence");
        foreach (string there in new[] { "PHA_Rhasken", "PHA_GateCrevane" })
            Check.True(Sma(bodies[there]) * (1 + Ecc(bodies[there])) + bodies[there].Node("Properties").Number("sphereOfInfluence") < full, there + " is in the shade");
        double kelvin = Math.Pow(flux * PhoenixSky.RubbleShade.Share(full, full, none, least) * 1.5 / (4 * Stefan), 0.25);
        Check.True(kelvin < 790 && kelvin > 600, "a spacewalker takes " + kelvin.ToString("F0") + " K there");
        Check.True(none < soi, "the shade ends inside its reach, so that no craft leaves it at one step: " + none + " of " + soi);
    }

    // What the plugin takes the broken planet for is what the generator made: its old ground, its pull, the ball in its shade.
    public static void ThePluginKnowsTheBrokenWorldsSize()
    {
        CfgNode crevane = ConfigTests.Bodies()["PHA_Crevane"], properties = crevane.Node("Properties"), sky = ConfigTests.All("PHOENIX_SHATTER")[0];
        double radius = properties.Number("radius"), ground = sky.Number("groundRadius"), ball = sky.Number("shadowRadius");
        List<CfgNode> maps = new List<CfgNode>();
        crevane.Find("VertexHeightMap16", maps);
        double offset = maps[0].Number("offset"), deformity = maps[0].Number("deformity"), near = 0, all = 0;
        using (System.Drawing.Bitmap map = new System.Drawing.Bitmap(Path.Combine(TestPaths.Root, "GameData", maps[0].Value("map").Replace('/', Path.DirectorySeparatorChar))))
            for (int j = 0; j < map.Height; j += 16)
                for (int i = 0; i < map.Width; i += 16)
                {
                    double share = Math.Cos(Math.PI * ((j + 0.5) / map.Height - 0.5)), from = radius + offset + deformity * map.GetPixel(i, j).G / 255.0;      // the high byte
                    all += share;
                    if (Math.Abs(from / ground - 1) < 0.08) near += share;
                }
        Check.True(near / all > 0.5, "most of the ground lies at groundRadius: " + near / all);
        Check.True(ground == 200000, "the rings of chunks are worked out for that size");
        Check.True(ball > radius && ball < ground, "the ball that gives shade lies inside the old ground");
        Check.Near(properties.Number("geeASL") * 9.80665 * radius * radius, 4.8955e10, 4e8);      // SkyShatter.Pull
    }

    // The lava kills a kerbal, not a craft. Kopernicus asks its curve for the distance from the middle, not for a height.
    public static void TheLavaOfTheBrokenWorldIsHot()
    {
        CfgNode crevane = ConfigTests.Bodies()["PHA_Crevane"], item = crevane.Node("HazardousBody").Node("Item");
        double kelvin = item.Number("ambientTemp"), radius = crevane.Node("Properties").Number("radius"), before = 0;
        Check.True(kelvin > 850 && kelvin <= 950, "a kerbal lasts to 800 K, a lander can to 1000, and the light comes on top: " + kelvin);
        List<double[]> keys = new List<double[]>();
        foreach (KeyValuePair<string, string> k in item.Node("AltitudeCurve").Values)
            keys.Add(Array.ConvertAll(k.Value.Split(' '), delegate(string s) { return double.Parse(s, System.Globalization.CultureInfo.InvariantCulture); }));
        foreach (double[] k in keys) { Check.True(k[0] >= before, "in order"); before = k[0]; }
        PhoenixTex.TerrainWorld ground = PhoenixTex.Terrain.World("PHA_Crevane");
        Check.True(keys[1][0] > radius && keys[1][1] == 1, "all of it at the bottom, counted from the middle");
        Check.True(keys[keys.Count - 1][1] == 0 && keys[keys.Count - 1][0] < radius + 60000 && keys[keys.Count - 1][0] >= radius + ground.LowEnd, "none above the lava");
    }

    public static void TheShadeEndsSmoothly()
    {
        const double full = 8e6, none = 3e7, least = 0.075;
        double before = PhoenixSky.RubbleShade.Share(0, full, none, least);
        Check.Near(before, least, 1e-12);
        for (double m = 1e5; m < 4e7; m += 1e5)
        {
            double now = PhoenixSky.RubbleShade.Share(m, full, none, least);
            Check.True(now >= before && now <= 1, "more light the farther out, at " + m);
            Check.True(now - before < 0.03, "no step at " + m + ": " + before + " to " + now);
            before = now;
        }
        Check.Near(before, 1, 1e-12);
        Check.Near(PhoenixSky.RubbleShade.Share(double.NaN, full, none, least), least, 1e-12);
        // settings that make no sense turn it off, or into a plain edge
        Check.Near(PhoenixSky.RubbleShade.Share(1e6, full, none, double.NaN), 1, 1e-12);
        Check.Near(PhoenixSky.RubbleShade.Share(1e6, full, none, -1), 1, 1e-12);
        Check.Near(PhoenixSky.RubbleShade.Share(1e6, full, full, least), least, 1e-12);
        Check.Near(PhoenixSky.RubbleShade.Share(9e6, full, 0, least), 1, 1e-12);
        Check.Near(PhoenixSky.RubbleShade.Share(1e6, 0, 0, least), 1, 1e-12);
    }

    // it shakes now and then, never hard, and starts and ends at rest
    public static void TremorsAreShortAndLight()
    {
        double most = 0, before = 0, still = 0, all = 0, jump = 0;
        int shocks = 0;
        for (double t = 0; t < 4000; t += 0.02)
        {
            double s = PhoenixSky.Tremors.Strength(t);
            Check.True(s >= 0 && s <= 1, "strength " + s + " at " + t);
            if (s > 0 && before == 0) shocks++;
            if (s == 0) still++;
            jump = Math.Max(jump, Math.Abs(s - before));
            most = Math.Max(most, s);
            before = s;
            all++;
            for (int axis = 0; axis < 6; axis++) Check.True(Math.Abs(PhoenixSky.Tremors.Sway(t, axis)) <= 1, "sway at " + t);
            for (int axis = 0; axis < 6 && t > 0; axis++)
                Check.True(Math.Abs(PhoenixSky.Tremors.Sway(t, axis) - PhoenixSky.Tremors.Sway(t - 0.02, axis)) < 0.9, "it sways and does not leap, at " + t);
        }
        for (int axis = 0; axis < 6; axis++)
        {
            double last = PhoenixSky.Tremors.Sway(999.9999, axis), first = PhoenixSky.Tremors.Sway(1000, axis);
            Check.Near(first, last, 0.01);              // where it starts again
        }
        Check.True(shocks >= 4000 / PhoenixSky.Tremors.Every - 2 && shocks <= 4000 / PhoenixSky.Tremors.Every + 1, shocks + " shocks in 4000 s");
        Check.True(still / all > 0.6, "still for most of the time: " + still / all);
        Check.True(most > 0.45, "some are felt: " + most);
        Check.True(jump < 0.1, "none comes at one blow: " + jump);
        foreach (double odd in new[] { double.NaN, -5, 1e300 }) Check.True(PhoenixSky.Tremors.Strength(odd) == 0, "no time, no shake");
        Check.True(PhoenixSky.Tremors.Degrees <= 1, "light");
    }

    static CfgNode Resources()
    {
        string path = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Resources.cfg");
        Check.True(File.Exists(path), "Resources.cfg exists");
        return CfgNode.Parse(File.ReadAllText(path), "Resources.cfg");
    }

    public static void EveryInnerWorldWithGroundHasOreAndTheCoreHasTheMost()
    {
        Dictionary<string, double> ore = new Dictionary<string, double>();
        foreach (CfgNode n in Resources().Nodes)
        {
            if (!n.Name.StartsWith("PLANETARY_RESOURCE") || n.Value("ResourceName") != "Ore") continue;
            CfgNode spread = n.Node("Distribution");
            Check.True(spread.Number("PresenceChance") == 100, n.Value("PlanetName") + " always has ore");
            Check.True(spread.Number("MinAbundance") > 0 && spread.Number("MaxAbundance") > spread.Number("MinAbundance") && spread.Number("MaxAbundance") <= 30,
                       n.Value("PlanetName") + " abundance");
            ore.Add(n.Value("PlanetName"), spread.Number("MaxAbundance"));
        }
        foreach (string name in Solid) Check.True(ore.ContainsKey(name), name + " has ore");
        foreach (string name in new[] { "PHA_Crevane", "PHA_Rhasken" }) Check.True(ore.ContainsKey(name) && ore[name] >= 20, name + " lies open: rich ore");
        foreach (KeyValuePair<string, double> o in ore)
            if (o.Key != "PHA_Vardusk") Check.True(o.Value < ore["PHA_Vardusk"], o.Key + " is not richer than the stripped core");
    }

    public static void TheScienceNearTheBlackHoleIsWorthMore()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        double usual = bodies["PHA_Haskel"].Node("Properties").Node("ScienceValues").Number("landedDataValue");
        foreach (string name in new List<string>(Solid) { "PHA_Crevane", "PHA_Rhasken" })
            Check.True(bodies[name].Node("Properties").Node("ScienceValues").Number("landedDataValue") > usual, name + " is worth the trip");
    }

    public static void TheInnerGiantHasSomethingNoOtherGiantHas()
    {
        PlanetSpec ossuvar = null;
        foreach (PlanetSpec p in Systems.Planets) if (p.Name == "Ossuvar") ossuvar = p;
        Check.True(ossuvar != null && ossuvar.Giant.Mark == "ember rifts", "its own mark");
    }

    // the world that boils: a tail where StellarEffects is installed
    public static void TheBoilingWorldTrailsATail()
    {
        List<CfgNode> tails = ConfigTests.All("STELLAREFFECTS_EVAPORATION:NEEDS[StellarEffects,Singularity,KopernicusExpansion]");
        bool found = false;
        foreach (CfgNode n in tails) if (n.Value("body") == "PHA_Thessryn") found = true;
        Check.True(found, "Thessryn has a tail");
    }
}
