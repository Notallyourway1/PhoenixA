using System;
using System.IO;
using System.Text;

// The pack says it runs on KSP 1.12.5, which is Unity 2019.4. It may be built on a machine with a newer game, so
// the shipped plugin is checked here for calls that engine does not have. (build.ps1 plugin also compiles it
// against Unity 2019.4 when that editor is installed, which catches anything this list does not name.)
public static class CompatTests
{
    static readonly string[] NewerThan2019 = { "FindObjectsByType", "FindFirstObjectByType", "FindAnyObjectByType", "linearVelocity" };

    public static void TheShippedPluginCallsNothingKsp1125Lacks()
    {
        string dll = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Plugins", "PhoenixSky.dll");
        Check.True(File.Exists(dll), "PhoenixSky.dll exists");
        // names of the methods a .NET file calls are stored in it as plain text
        string text = Encoding.ASCII.GetString(File.ReadAllBytes(dll));
        foreach (string name in NewerThan2019)
            Check.True(text.IndexOf(name, StringComparison.Ordinal) < 0, "the plugin calls " + name + ", which Unity 2019.4 does not have");
    }
}
