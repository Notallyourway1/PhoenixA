using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

// How the auroras look (Configs\Aurora.cfg, drawn by Realistic Volumetric Aurorae). Its defaults are made for one green oval
// over a small world: on the giants they gave scraps of flat pink, on living worlds a few green specks, and all stood still
// for minutes. The limits here are where the look broke in pictures of some eighty settings in the test game.
public static class AuroraTests
{
    // the ends of that mod's own sliders: past them nobody knows what it draws
    static readonly Dictionary<string, double[]> Sliders = new Dictionary<string, double[]>
    {
        { "brightness", new[] { 0.0, 40 } }, { "latCenter", new[] { 0.4, 0.9 } }, { "latWidth", new[] { 0.005, 0.2 } },
        { "gainLow", new[] { 0.0, 3 } }, { "gainMid", new[] { 0.0, 3 } }, { "gainHigh", new[] { 0.0, 3 } },
        { "rayThreshold", new[] { 0.0, 0.6 } }, { "rayGain", new[] { 0.5, 5 } }, { "rayTaper", new[] { 0.0, 1 } }, { "rayZone", new[] { -1.0, 1 } },
        { "edgeSharpness", new[] { 0.0, 1 } }, { "bottomSoftness", new[] { 0.02, 0.3 } }, { "foldStrength", new[] { 0.0, 0.3 } },
        { "foldScale", new[] { 0.2, 4 } }, { "stormFoldGain", new[] { 1.0, 4 } }, { "bandIndependence", new[] { 0.0, 1 } },
        { "bandSpacing", new[] { 0.0, 2 } }, { "widthVariance", new[] { 0.0, 3 } }, { "noiseScale", new[] { 0.5, 5 } }, { "ovalQuietSpread", new[] { 0.0, 1 } },
        { "arc2Appears", new[] { 0.0, 1 } }, { "arc3Appears", new[] { 0.0, 1 } }, { "baseActivity", new[] { 0.0, 1 } }, { "stormActivity", new[] { 0.0, 1 } },
        { "baseAnimSpeed", new[] { 0.0, 2 } }, { "stormAnimSpeed", new[] { 0.0, 3 } }, { "stepFilter", new[] { 0.2, 1.5 } },
        { "altBaseFraction", new[] { 0.0, 0.4 } }, { "altTopFraction", new[] { 0.02, 0.3 } }
    };
    static readonly string[] Others = { "body", "enabled", "colorLow", "colorMid", "colorHigh" };
    // A storm's strength is 0 on a calm night and climbs to between these two. A ribbon that comes with it is there in full from
    // its own number (arc2Appears, arc3Appears) on, and starts to show this much below it.
    const double WeakestStorm = 0.4, StrongestStorm = 1, FadesInOver = 0.15;

    static bool IsGiant(string body)
    {
        if (body == "PHA_Ignavar") return true;
        foreach (PhoenixTex.PlanetSpec p in PhoenixTex.Systems.Planets)
            if ("PHA_" + p.Name == body) return p.Kind == "Giant";
        Check.True(body == "PHA_Nidelle", body + " is a world of this pack");
        return false;
    }

    delegate void Look(string body, bool giant, CfgNode aurora);

    static void Each(Look look)
    {
        int giants = 0, living = 0;
        foreach (CfgNode a in ConfigTests.All("RVA_AURORA:NEEDS[RealisticVolumetricAurorae,Singularity,KopernicusExpansion]"))
        {
            bool giant = IsGiant(a.Value("body"));
            if (giant) giants++;
            else living++;
            look(a.Value("body"), giant, a);
        }
        Check.True(giants >= 12 && living >= 9, giants + " giants, " + living + " living worlds");
    }

    static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

    public static void EverySettingIsOneTheModKnowsAndWithinItsSliders()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            foreach (KeyValuePair<string, string> v in a.Values)
            {
                if (Array.IndexOf(Others, v.Key) >= 0) continue;
                double[] ends;
                Check.True(Sliders.TryGetValue(v.Key, out ends), body + ": what is " + v.Key + "?");
                double at = double.Parse(v.Value, CultureInfo.InvariantCulture);
                Check.True(at >= ends[0] && at <= ends[1], body + ": " + v.Key + " = " + v.Value + ", from " + N(ends[0]) + " to " + N(ends[1]));
            }
        });
    }

    // Two of that mod's settings only count where storms spread to the equator (stormToEquator). By themselves they do nothing,
    // and whoever reads the file would think they did.
    public static void NoSettingIsThereThatDoesNothing()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            if (a.Value("stormToEquator") == "true") return;
            foreach (string key in new[] { "stormFoldGain", "stormReach" })
                Check.True(a.Value(key) == null, body + ": " + key + " does nothing without stormToEquator");
        });
    }

    // The user asked for them to move. At the mod's own speed (0.15) a change takes minutes; from 0.7 on a curtain changes
    // within a few seconds, and a giant's whole oval, seen from far off, needs 1.5 for as much.
    public static void TheyMoveWhileYouWatch()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            double calm = a.Number("baseAnimSpeed"), storm = a.Number("stormAnimSpeed");
            Check.True(calm >= (giant ? 1.2 : 0.6), body + " moves at " + N(calm));
            Check.True(calm <= (giant ? 2 : 1), body + " would flicker at " + N(calm));
            Check.True(storm > 1.3 * calm, body + " is livelier in a storm: " + N(storm));
        });
    }

    // Flat pink scribbles: at brightness 40 every colour burns out to the same pink. All three colours have to come through, and
    // in a storm too: what counts is brightness times gain times the storm's own strength. At 36 Faruna's night side was solid white
    // from the map and from orbit; that had been hidden, since the mod dimmed it by Kerbol's daylight. At 19 a curtain close overhead
    // was still nearly white from the ground. A calm night has to show from there too.
    public static void TheirLightIsSoftAndOfSeveralColours()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            double brightness = a.Number("brightness"), low = a.Number("gainLow"), mid = a.Number("gainMid"), high = a.Number("gainHigh");
            double most = brightness * Math.Max(low, Math.Max(mid, high)) * a.Number("stormActivity"), least = brightness * low * a.Number("baseActivity");
            // (a giant's is seen from far off, its curtains one behind the other: at brightness 8 its pole was one pink-white blot, at 3.5 not)
            Check.True(most <= (giant ? 8 : 16), body + " burns out in a storm: " + N(most));
            Check.True(least >= (giant ? 1.5 : 3), body + " is too faint on a calm night: " + N(least));
            // the mod leaves the middle colour out: a dark gap between the foot and the top of every curtain
            Check.True(low > 0 && mid >= 0.2 * low && high > 0, body + " shows its three colours: " + N(low) + ", " + N(mid) + ", " + N(high));
        });
    }

    // How far a ribbon is thrown aside, times how often. At the mod's own 0.3 times 4 it lies over itself dozens of times: from far off
    // that is a heap of blocks that no finer picture mends, white where they cover each other, and half as dear again to draw. It has
    // to be said for every world, or the player's own settings of that mod fill in.
    public static void NoRibbonIsTiedInKnots()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            Check.True(a.Value("foldStrength") != null && a.Value("foldScale") != null, body + " says how its ribbons fold");
            double folds = a.Number("foldStrength") * a.Number("foldScale");
            Check.True(folds <= 0.3, body + "'s ribbons are in knots: " + N(folds));
            Check.True(folds >= 0.1, body + "'s ribbons have bends: " + N(folds));
        });
    }

    // Above about 0.25 the light breaks into scraps, and with a noise of 2.5 the oval runs in twenty zigzags round the pole.
    public static void TheRibbonsAreWholeAndRunSmoothly()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            Check.True(a.Number("rayThreshold") <= (giant ? 0.15 : 0.25), body + " is in scraps: " + N(a.Number("rayThreshold")));
            Check.True(a.Number("noiseScale") <= 1.1, body + " zigzags: " + N(a.Number("noiseScale")));
        });
    }

    // Detail: ribbons that each go their own way a little, with rays that stand out. A second one on a living world costs a sixth
    // of the whole picture and hardly shows from orbit: where the nights are calm it comes with a storm, as the giants' third does.
    public static void ThereIsSomethingToSeeInThem()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            double second = a.Number("arc2Appears");
            if (giant || a.Number("baseActivity") > 0.4) Check.True(second == 0, body + " always has a second ribbon");
            else Check.True(second >= FadesInOver && second <= WeakestStorm, body + " gets a second ribbon in every storm and only then: " + N(second));
            if (giant)
            {
                double third = a.Number("arc3Appears"), often = (StrongestStorm - third) / (StrongestStorm - WeakestStorm);
                Check.True(third >= FadesInOver && often >= 0.5, body + " gets a third in most storms and only then: " + N(third));
            }
            Check.True(a.Number("bandIndependence") >= 0.1 && a.Number("bandIndependence") <= 0.6, body + "'s ribbons are neither copies nor a tangle");
            Check.True(a.Number("rayGain") >= 1.5, body + " has rays: " + N(a.Number("rayGain")));
            Check.True(giant || a.Number("stepFilter") <= 1, body + " has fine rays from below: " + a.Value("stepFilter"));
        });
    }

    // A calm night's aurora can be seen too, and a storm (one in 45 minutes or so) outdoes it.
    public static void CalmNightsHaveThemToo()
    {
        Each(delegate(string body, bool giant, CfgNode a)
        {
            double calm = a.Number("baseActivity"), storm = a.Number("stormActivity");
            Check.True(calm >= 0.15, body + " has none on a calm night: " + N(calm));
            Check.True(storm >= 1.6 * calm, body + " has storms: " + N(storm));
        });
    }

    // An aurora fades where the sun stands in its sky. The mod takes Kerbol for the sun of every world: seen on Faruna, 69 degrees
    // from its own star, a storm stood at its night strength over sunlit ground, and was dimmed on the night side. The plugin lends it
    // the world's own star while it works that out, on the map and in flight, and takes it back even if that code throws.
    public static void TheyFadeInTheDaylightOfTheirOwnStar()
    {
        string code = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "SkyMods.cs"));
        foreach (string where in new[] { "far", "near" })
        {
            int back = code.IndexOf("Patches.Finally(" + where + "Drawn, typeof(SkyMods), \"SunBack\")", StringComparison.Ordinal);
            int lent = code.IndexOf("Patches.Before(" + where + "Drawn, typeof(SkyMods), \"LendSun\")", StringComparison.Ordinal);
            Check.True(back > 0, where + ": the game's sun is given back");
            Check.True(lent > back, where + ": it is only lent once the way back is there");
        }
        Check.True(code.Contains("Patches.Fit(\"auroras fade in Kerbol's daylight\", HookAuroras)"), "the plugin does so");
    }
}
