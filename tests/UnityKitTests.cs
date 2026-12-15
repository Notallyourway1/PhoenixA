using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// The Unity side cannot run here, but the numbers it is built from and the files it leaves behind can be checked.
// (The prefabs themselves are simulated and checked inside Unity by PhoenixBundleBuilder.Verify during the build.)
public static class UnityKitTests
{
    static string Source { get { return Path.Combine(TestPaths.Root, "unity", "Assets", "Editor", "PhoenixBundleBuilder.cs"); } }
    static string Pack { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA"); } }

    static double Constant(string text, string name)
    {
        Match m = Regex.Match(text, name + @"\s*=\s*([0-9.eE+\-]+)");
        Check.True(m.Success, "the builder defines " + name);
        return double.Parse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    // A slip of a factor of 1000 once made the jet prefab 1360 horizon radii long instead of 1.36 million.
    public static void JetPrefabsAreBuiltFromTheSkyConfigsSizes()
    {
        string text = File.ReadAllText(Source);
        CfgNode sky = ConfigTests.All("PHOENIX_SKY")[0];
        Check.Near(Constant(text, "DefaultHorizon") / sky.Number("horizonRadius"), 1, 1e-3);
        Check.Near(Constant(text, "DefaultNorth") / sky.Number("northJetLength"), 1, 1e-3);
        Check.Near(Constant(text, "DefaultSouth") / sky.Number("southJetLength"), 1, 1e-3);
        Check.Near(Constant(text, "DefaultOpening") / sky.Number("jetOpening"), 1, 1e-3);
        Check.Near(Constant(text, "DefaultWobble") / sky.Number("jetWobble"), 1, 1e-3);
        double units = Constant(text, "DefaultNorth") / Constant(text, "DefaultHorizon");
        Check.True(units > 1e6 && units < 2e6, "north jet is " + units + " horizon radii long, about 1.36 million");
    }

    public static void BuildScriptPassesTheLiveSkySizes()
    {
        string script = File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "build-bundles.ps1"));
        foreach (string key in new[] { "horizonRadius", "northJetLength", "southJetLength", "jetOpening", "jetWobble" })
            Check.True(script.Contains("'" + key + "'"), "build-bundles.ps1 reads " + key + " from Sky.cfg");
        foreach (string arg in new[] { "-phoenixHorizon", "-phoenixNorth", "-phoenixSouth", "-phoenixOpening", "-phoenixWobble" })
            Check.True(script.Contains(arg) && File.ReadAllText(Source).Contains("\"" + arg.Substring(1) + "\""), "script and builder agree on " + arg);
    }

    // The plugin moves only the prefabs it knows by name; the kit must build exactly those.
    public static void KitBuildsExactlyThePrefabsThePluginMoves()
    {
        string builder = File.ReadAllText(Source), script = File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "build-bundles.ps1"));
        foreach (string prefab in PhoenixSky.SkyMath.DecoratorPrefabs)
        {
            Check.True(builder.Contains("\"" + prefab + "\""), "builder makes " + prefab);
            Check.True(script.Contains("'" + prefab + "'"), "build script writes a config for " + prefab);
        }
        foreach (string f in Directory.GetFiles(Path.Combine(Pack, "ScaledDecorator"), "*.cfg"))
        {
            string prefab = CfgNode.Parse(File.ReadAllText(f), "x").Nodes[0].Value("prefab");
            Check.True(Array.IndexOf(PhoenixSky.SkyMath.DecoratorPrefabs, prefab) >= 0, Path.GetFileName(f) + ": the plugin would not move " + prefab);
        }
    }

    public static void BuilderChecksItsOwnPrefabsBeforeBundling()
    {
        string text = File.ReadAllText(Source);
        int verify = text.IndexOf("Verify(jets, haze)", StringComparison.Ordinal);
        int bundle = text.IndexOf("BuildAssetBundles", StringComparison.Ordinal);
        Check.True(verify > 0 && bundle > verify, "Verify runs before the bundle is written");
    }

    // The sparks once circled against the disk they are part of. Unity turns them forwards about the disk's axis for a
    // number above 0, and the disk and the worlds go backwards (FlowTests.TheDisksTurnWithWhatGoesRoundTheHoles).
    public static void TheDustCirclesTheWayTheDiskTurns()
    {
        Check.True(Constant(File.ReadAllText(Source), "velocity\\.orbitalZ") < 0, "the builder sends the sparks backwards");
        // and so does the prefab that was made from it and went into the bundle
        string prefab = File.ReadAllText(Path.Combine(TestPaths.Root, "unity", "Assets", "Generated", "PhoenixA_Dust.prefab"));
        Match m = Regex.Match(prefab, @"orbitalZ:\s+serializedVersion: \d+\s+minMaxState: \d+\s+scalar: ([0-9.eE+\-]+)");
        Check.True(m.Success, "the prefab says how fast the sparks circle");
        Check.True(double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) < 0, "the prefab sends the sparks backwards, not " + m.Groups[1].Value);
    }

    public static void ScaledDecoratorConfigsNeedWhatTheBodyNeeds()
    {
        string dir = Path.Combine(Pack, "ScaledDecorator");
        Check.True(Directory.Exists(dir), "ScaledDecorator folder exists (run unity\\build-bundles.ps1)");
        string[] cfgs = Directory.GetFiles(dir, "*.cfg");
        Check.True(cfgs.Length >= 2, "a config for each prefab, got " + cfgs.Length);
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (string f in cfgs)
        {
            CfgNode root = CfgNode.Parse(File.ReadAllText(f), Path.GetFileName(f));
            Check.True(root.Nodes.Count == 1, Path.GetFileName(f) + ": one node");
            CfgNode node = root.Nodes[0];
            Check.True(node.Name.StartsWith("ScaledDecoratorObject:NEEDS["), Path.GetFileName(f) + ": starts as ScaledDecoratorObject:NEEDS[...]");
            // the body only exists with Singularity and KopernicusExpansion; a decorator for a missing body is a warning at best
            foreach (string need in new[] { "ScaledDecorator", "Singularity", "KopernicusExpansion" })
                Check.True(node.Name.Contains(need), Path.GetFileName(f) + ": needs " + need);
            Check.True(bodies.ContainsKey(node.Value("parent")), Path.GetFileName(f) + ": parent " + node.Value("parent") + " is one of our bodies");
            Check.True(File.Exists(Path.Combine(TestPaths.Root, "GameData", node.Value("assetBundle"))), Path.GetFileName(f) + ": bundle file exists");
            Check.True(node.Value("rotatesWithParent") == "false", Path.GetFileName(f) + ": the plugin, not the body, turns it");
        }
    }

    public static void BundleHoldsBothPrefabsAndWasBuiltWithKspsUnity()
    {
        string bundle = Path.Combine(Pack, "ScaledDecorator", "phoenixa.unity3d");
        Check.True(File.Exists(bundle), "bundle exists");
        byte[] head = new byte[64];
        using (FileStream s = File.OpenRead(bundle)) s.Read(head, 0, head.Length);
        string text = Encoding.ASCII.GetString(head);
        Check.True(text.StartsWith("UnityFS"), "a UnityFS asset bundle");
        Check.True(text.Contains("2019.4.18f1"), "built with Unity 2019.4.18f1, the version KSP 1.12.5 runs on; header: " + text.Replace('\0', '.'));

        // the build keeps a manifest of what went in; each config's prefab must be in it
        string manifest = Path.Combine(TestPaths.Root, "unity", "Assets", "Bundles", "phoenixa.unity3d.manifest");
        if (!File.Exists(manifest)) return;           // a fresh checkout has no build output
        string listed = File.ReadAllText(manifest);
        foreach (string f in Directory.GetFiles(Path.Combine(Pack, "ScaledDecorator"), "*.cfg"))
        {
            string prefab = CfgNode.Parse(File.ReadAllText(f), "x").Nodes[0].Value("prefab");
            Check.True(listed.Contains("/" + prefab + ".prefab"), "bundle contains " + prefab);
        }
    }
}
