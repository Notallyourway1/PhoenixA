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
                && Array.IndexOf(Planets, b.Key) < 0)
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
        foreach (KeyValuePair<string, double> o in ore)
            if (o.Key != "PHA_Vardusk") Check.True(o.Value < ore["PHA_Vardusk"], o.Key + " is not richer than the stripped core");
    }

    public static void TheScienceNearTheBlackHoleIsWorthMore()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        double usual = bodies["PHA_Haskel"].Node("Properties").Node("ScienceValues").Number("landedDataValue");
        foreach (string name in Solid)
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
