using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PhoenixSky;

// The pack on macOS and Linux, where much that is built for Windows alone cannot run.
public static class PlatformTests
{
    public static void AnotherModsShaderIsOnlyTrustedWhereItRuns()
    {
        Check.True(SkyMath.OthersCanDraw(true, true, false), "a shader that runs here is used");
        Check.True(!SkyMath.OthersCanDraw(true, false, true), "one that cannot run is not, even on Windows");
        Check.True(SkyMath.OthersCanDraw(false, false, true), "not loaded yet, on Windows: it will draw");
        Check.True(!SkyMath.OthersCanDraw(false, false, false), "not loaded yet, elsewhere: built for Windows only");
    }

    // the disks to switch back on are the ones our config switched off, never another pack's
    public static void OnlyOurOwnDisksAreSwitchedBackOn()
    {
        Check.True(SkyMath.DiskIsOurs("PhoenixA", "PhoenixA") && SkyMath.DiskIsOurs("PhoenixA", "PHA_X1"), "ours");
        Check.True(!SkyMath.DiskIsOurs("PhoenixA", "Kcalbeloh") && !SkyMath.DiskIsOurs("PhoenixA", "PhoenixB"), "another pack's");
        Check.True(!SkyMath.DiskIsOurs("PhoenixA", null), "no body");

        // and every disk our config switches off is one the plugin would switch back on
        List<CfgNode> patched = new List<CfgNode>();
        foreach (CfgNode top in CfgNode.Parse(File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "StellarEffects.cfg")),
                                              "StellarEffects.cfg").Nodes)
            if (top.Name.StartsWith("@Singularity:")) patched.AddRange(top.Nodes);
        Check.True(patched.Count >= 2, "disks switched off, found " + patched.Count);
        foreach (CfgNode n in patched)
        {
            string body = n.Name.Substring(n.Name.IndexOf("#name[", StringComparison.Ordinal) + 6).Split(']')[0];
            Check.True(SkyMath.DiskIsOurs("PhoenixA", body), body + " would be left dark");
            bool listed = false;
            foreach (CfgNode hole in ConfigTests.All("STELLAREFFECTS_BLACKHOLE:NEEDS[StellarEffects,Singularity,KopernicusExpansion]"))
                if (hole.Value("body") == body) listed = true;
            Check.True(listed, body + " is not in the list the plugin reads");
        }
    }

    public static void OurParticlesAreOnlyReshadedWhereTheyWouldBeMagenta()
    {
        Check.True(!SkyMath.NeedsGameShader(true, true, true), "Windows keeps the bundle's shader");
        Check.True(SkyMath.NeedsGameShader(true, true, false), "our Windows bundle elsewhere");
        Check.True(SkyMath.NeedsGameShader(false, true, true), "Windows on another graphics API");
        Check.True(!SkyMath.NeedsGameShader(true, false, false), "the game's own shader is left alone");
    }

    // Linux, and some Macs, tell "Rock.dds" from "rock.dds": every path a config names must match the file exactly
    public static void EveryFileIsNamedExactlyAsItIsOnDisk()
    {
        string gameData = Path.Combine(TestPaths.Root, "GameData");
        Regex path = new Regex(@"PhoenixA/[A-Za-z0-9_\-./]+?\.(dds|png|unity3d|truecolor|dll)\b|(?<=\bmodel = )PhoenixA/[A-Za-z0-9_\-./]+");
        HashSet<string> named = new HashSet<string>();
        foreach (string file in Directory.GetFiles(Path.Combine(gameData, "PhoenixA"), "*.cfg", SearchOption.AllDirectories))
            foreach (string line in File.ReadAllLines(file))
            {
                string text = line.Split(new[] { "//" }, StringSplitOptions.None)[0];
                if (text.Contains("Cache/")) continue;
                foreach (Match m in path.Matches(text))
                    named.Add(m.Value + (Path.GetExtension(m.Value).Length == 0 ? ".mu" : ""));
            }
        // the pictures the plugin asks for by name
        foreach (string grain in SkySurface.Textures)
            if (grain != null) named.Add("PhoenixA/Textures/PluginData/Stars/" + grain + ".png");
        named.Add("PhoenixA/Textures/PluginData/Stars/Flecks.png");
        named.Add("PhoenixA/Textures/PluginData/AccretionDisk.png");
        Check.True(named.Count > 300, "looked at only " + named.Count + " files");

        foreach (string name in named)
        {
            string at = gameData;
            foreach (string part in name.Split('/'))
            {
                string found = null;
                foreach (string entry in Directory.GetFileSystemEntries(at))
                    if (string.Equals(Path.GetFileName(entry), part, StringComparison.Ordinal)) found = entry;
                Check.True(found != null, name + ": no '" + part + "' spelled exactly so");
                at = found;
            }
        }
    }
}
