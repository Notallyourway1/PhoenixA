using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// No career contract may send a craft to a wormhole gate. Every kind of contract gets its worlds from a handful of the game's
// own searches, and GateContracts has them leave the gates out. Whatever makes a list of its own still picks from it by
// weight. The game builds those weights afresh from the save as each scene opens (ContractSystem.LoadContractWeights: every
// contract type and every body, at its saved weight or at 30), and GateContracts then sets every gate to 0, which the game
// never picks while another world will do.
public static class ContractTests
{
    const int Default = 30, Least = 10, Most = 90;      // Squad/Contracts/Contracts.cfg: WeightDefault, WeightMinimum, WeightMaximum

    static readonly string[] Stock = { "Sun", "Moho", "Eve", "Gilly", "Kerbin", "Mun", "Minmus", "Duna", "Ike", "Dres", "Jool", "Laythe", "Vall", "Tylo", "Bop", "Pol", "Eeloo" };

    static List<string> GameBodies()
    {
        List<string> all = new List<string>(Stock);
        all.AddRange(ConfigTests.Bodies().Keys);
        return all;
    }

    // every world of the pack with a wormhole in it
    static int Wormholes()
    {
        int n = 0;
        foreach (CfgNode b in ConfigTests.Bodies().Values)
            if (b.Node("Wormhole") != null) n++;
        Check.True(n >= 35, "wormholes in the configs: " + n);
        return n;
    }

    static List<string> Named()
    {
        List<string> named = new List<string>();
        foreach (CfgNode n in ConfigTests.All("PHOENIX_GATE")) named.Add(n.Value("body"));
        return named;
    }

    // as the game builds them from a save's WEIGHTS node
    static Dictionary<string, int> Built(List<string> bodies, Dictionary<string, int> saved)
    {
        Dictionary<string, int> weights = new Dictionary<string, int>();
        foreach (string type in new[] { "ExplorationContract", "ISRUContract", "SurveyContract", "PartTest" })
            weights[type] = saved.ContainsKey(type) ? saved[type] : Default;
        foreach (string b in bodies) weights[b] = saved.ContainsKey(b) ? saved[b] : Default;
        return weights;
    }

    // the game's own pick of a world by weight (ContractSystem.WeightedBodyChoice): a draw below the sum of the weights,
    // counted off from the last world back
    static string Pick(IList<string> worlds, Dictionary<string, int> weights, int draw)
    {
        for (int i = worlds.Count - 1; i >= 0; i--)
        {
            int w = weights.ContainsKey(worlds[i]) ? weights[worlds[i]] : Default;
            if (draw < w) return worlds[i];
            draw -= w;
        }
        return worlds[0];
    }

    // Seen in a review: Kopernicus's contractWeight = 0 was lost a frame after it was set, and every gate stayed at 30.
    public static void EveryGateIsLeftOutOnceTheGameHasBuiltItsWeights()
    {
        List<string> bodies = GameBodies(), named = Named();
        HashSet<string> gates = GateWeights.Present(named, bodies.Contains);
        int all = Wormholes();
        Check.True(gates.Count == all, all + " gates in the game, got " + gates.Count);

        // a save from V0.4.1 that has had the gates in its WEIGHTS node, one of them raised by a contract taken up there
        Dictionary<string, int> saved = new Dictionary<string, int> { { "PHA_GateKerbin", 42 }, { "PHA_Ignavar", 55 }, { "ISRUContract", 18 } };
        Dictionary<string, int> weights = Built(bodies, saved);
        Check.True(weights["PHA_GateKerbin"] == 42 && weights["PHA_GateA1"] == Default, "as the game builds them");
        Check.True(GateWeights.Zero(weights, gates) == all, "all set");
        foreach (string b in bodies)
        {
            int wanted = gates.Contains(b) ? 0 : saved.ContainsKey(b) ? saved[b] : Default;
            Check.True(weights[b] == wanted, b + " has weight " + weights[b] + ", wanted " + wanted);
        }
        Check.True(weights["ISRUContract"] == 18 && weights["ExplorationContract"] == Default, "the weights of the kinds of contract are left alone");

        // every draw the game can make, over every world, lands on one that is not a gate
        int sum = 0;
        foreach (string b in bodies) sum += weights[b];
        for (int draw = 0; draw < sum; draw++)
            Check.True(!gates.Contains(Pick(bodies, weights, draw)), "draw " + draw + " picks a gate");
        // a list with gates and one world: always the world
        List<string> few = new List<string> { "PHA_GateKerbin", "PHA_Ignavar", "PHA_GateIgnavar" };
        for (int draw = 0; draw < weights["PHA_Ignavar"]; draw++) Check.True(Pick(few, weights, draw) == "PHA_Ignavar", "draw " + draw);
    }

    // Only gates this game has: a game without some of them (another pack's home switch, a mod missing) gets no new names.
    public static void OnlyTheGatesInThisGameAreSet()
    {
        List<string> bodies = GameBodies();
        bodies.Remove("PHA_GateKerbin");
        List<string> named = Named();
        named.Add("PHA_GateA1");
        named.Add(null);
        named.Add("");
        HashSet<string> gates = GateWeights.Present(named, bodies.Contains);
        Check.True(gates.Count == Wormholes() - 1 && !gates.Contains("PHA_GateKerbin"), "the other gates, each once: " + gates.Count);
        Dictionary<string, int> weights = Built(bodies, new Dictionary<string, int>());
        GateWeights.Zero(weights, gates);
        Check.True(!weights.ContainsKey("PHA_GateKerbin"), "a gate the game lacks is not added");
        Check.True(GateWeights.Zero(null, gates) == 0, "no weights yet: nothing to do");
        Check.True(GateWeights.Present(null, bodies.Contains).Count == 0, "no PHOENIX_GATE nodes read");
    }

    // A contract made before this version that names a gate changes the gate's weight when it is taken up, turned down or
    // runs out (to 10 at least, the game's floor): it goes back to 0 at once, not only at the next scene.
    public static void AnOldContractAtAGateDoesNotLetNewOnesThere()
    {
        List<string> bodies = GameBodies();
        HashSet<string> gates = GateWeights.Present(Named(), bodies.Contains);
        Dictionary<string, int> weights = Built(bodies, new Dictionary<string, int>());
        GateWeights.Zero(weights, gates);
        weights["PHA_GateF1"] = Math.Min(Most, Math.Max(Least, 0 - 8));      // turned down
        Check.True(weights["PHA_GateF1"] == Least, "the game's floor");
        Check.True(GateWeights.Keep(weights, "PHA_GateF1", gates) && weights["PHA_GateF1"] == 0, "back to 0");
        weights["PHA_Ignavar"] = Default + 12;                                // taken up
        Check.True(!GateWeights.Keep(weights, "PHA_Ignavar", gates) && weights["PHA_Ignavar"] == Default + 12, "a world is left as the game set it");
        Check.True(!GateWeights.Keep(weights, "SurveyContract", gates) && weights["SurveyContract"] == Default, "and a kind of contract");
        Check.True(!GateWeights.Keep(null, "PHA_GateF1", gates) && !GateWeights.Keep(weights, null, gates), "nothing to do");
    }

    // The game's search for the next worlds to go to (ProgressUtilities.GetNextUnreached): in order, the first "count" that
    // nobody has been to and that "asked" allows. No condition: every world.
    static List<string> NextUnreached(string[] order, ICollection<string> reached, int count, Func<string, bool> asked)
    {
        List<string> next = new List<string>();
        foreach (string b in order)
            if (next.Count < count && !reached.Contains(b) && (asked == null || asked(b))) next.Add(b);
        return next;
    }

    // Found in a review: the gate round Kerbin is its third moon to the game, right after Minmus. Explore contracts ask for
    // the next world without weights, and base, station, satellite and survey contracts often for one world only, so a weight
    // of 0 does not keep the gate out of either.
    public static void TheNextWorldToExploreIsNeverAGate()
    {
        HashSet<string> gates = GateWeights.Present(Named(), GameBodies().Contains);
        string[] order = { "Mun", "Minmus", "PHA_GateKerbin", "Eve", "Gilly", "Duna", "Ike" };
        string[] been = { "Mun", "Minmus" };
        Func<string, string> name = delegate(string b) { return b; };
        Check.True(NextUnreached(order, been, 1, null)[0] == "PHA_GateKerbin", "what the game does by itself");

        List<string> next = NextUnreached(order, been, 2, GateWeights.Without(null, name, gates));
        Check.True(next.Count == 2 && next[0] == "Eve" && next[1] == "Gilly", "the worlds after it: " + string.Join(", ", next.ToArray()));
        // the game's own condition still counts
        Func<string, bool> noMoons = delegate(string b) { return b != "Gilly" && b != "Ike"; };
        next = NextUnreached(order, been, 5, GateWeights.Without(noMoons, name, gates));
        Check.True(next.Count == 2 && next[0] == "Eve" && next[1] == "Duna", "planets only: " + string.Join(", ", next.ToArray()));
    }

    // Once a craft has been through a gate it counts as reached, and the lists of worlds reached must leave it out as well.
    public static void AGateYouHaveBeenThroughIsNoWorldForAContract()
    {
        List<string> bodies = GameBodies();
        HashSet<string> gates = GateWeights.Present(Named(), bodies.Contains);
        Func<string, bool> asked = GateWeights.Without(null, delegate(string b) { return b; }, gates);
        int left = 0;
        foreach (string b in bodies)
        {
            Check.True(asked(b) == !gates.Contains(b), b);
            if (asked(b)) left++;
        }
        Check.True(left == bodies.Count - Wormholes(), "all but the gates: " + left + " of " + bodies.Count);
        Check.True(asked(null), "a world with no name is left to the game");

        List<string> list = new List<string> { "Mun", "PHA_GateKerbin", "Minmus", null, "PHA_GateIgnavar" };
        Check.True(GateWeights.TakeOut(list, delegate(string b) { return b; }, gates) == 2, "two taken out");
        Check.True(list.Count == 3 && list[0] == "Mun" && list[1] == "Minmus" && list[2] == null, "the others stay in order");
        Check.True(GateWeights.TakeOut<string>(null, delegate(string b) { return b; }, gates) == 0, "no list: nothing to do");
    }

    // Found in a review: the game offers "Escape Kerbin" once every world that goes round Kerbin has been reached
    // (ProgressUtilities.ReachedHomeBodies), and the gate goes round it. No contract leads there any more, so whoever keeps to
    // contracts would have waited for it for ever.
    public static void TheGateRoundKerbinIsNoMoonStillToVisit()
    {
        HashSet<string> gates = GateWeights.Present(Named(), GameBodies().Contains);
        Func<string, string> name = delegate(string b) { return b; };
        string[] moons = { "Mun", "Minmus", "PHA_GateKerbin" };
        List<string> been = new List<string> { "Mun" };
        Func<string, bool> reached = been.Contains;
        Check.True(!GateWeights.AllReached(moons, name, gates, reached), "Minmus is still to come");
        been.Add("Minmus");
        Check.True(GateWeights.AllReached(moons, name, gates, reached), "Mun and Minmus: that is all of them");
        Check.True(!GateWeights.AllReached(moons, name, new HashSet<string>(), reached), "what the game does by itself");
        Check.True(!GateWeights.AllReached(moons, name, null, reached), "gates not read yet: as the game has it");
        been.Remove("Mun");
        Check.True(!GateWeights.AllReached(moons, name, gates, reached), "not the last one only");
        Check.True(GateWeights.AllReached(new[] { "PHA_GateKerbin" }, name, gates, reached), "a home with nothing but a gate round it");
        Check.True(!GateWeights.AllReached(null, name, gates, reached), "no worlds to ask about: left to the game");
    }

    // Without a gate in the game (or before they are read) the game's question goes on as it was asked.
    public static void WithNoGatesTheGameIsAskedAsBefore()
    {
        Func<string, string> name = delegate(string b) { return b; };
        Func<string, bool> asked = delegate(string b) { return b == "Mun"; };
        Check.True(GateWeights.Without(asked, name, new HashSet<string>()) == asked, "the same question");
        Check.True(GateWeights.Without(null, name, new HashSet<string>()) == null, "none stays none");
        Check.True(GateWeights.Without(asked, name, null) == asked, "not read yet");
    }

    // The plugin's side: before each of the game's searches, after its lists, after it builds its weights and after it changes
    // one, from the moment the main menu opens.
    public static void ThePluginLeavesTheGatesOutWhereTheGameLooks()
    {
        string plugin = Path.Combine(TestPaths.Root, Path.Combine("src", "plugin"));
        string code = File.ReadAllText(Path.Combine(plugin, "GateContracts.cs"));
        Check.True(code.Contains("Patches.After(Patches.Method(typeof(ContractSystem), \"LoadContractWeights\", 1), typeof(GateContracts), \"Built\");"), "after the weights are built");
        Check.True(code.Contains("Patches.After(Patches.Method(typeof(ContractSystem), \"WeightAdjustment\", 3), typeof(GateContracts), \"Adjusted\");"), "after one is changed");
        Check.True(code.Contains("GateWeights.Zero(ContractSystem.ContractWeights, Gates())"), "all of them, in the game's own weights");
        Check.True(code.Contains("GateWeights.Keep(ContractSystem.ContractWeights, __0, Gates())"), "the one changed");
        Check.True(code.Contains("\"GetNextUnreached\", \"GetBodiesProgress\"") && code.Contains("\"GetNeighbors\""), "the searches with a condition");
        Check.True(code.Contains("typeof(Func<CelestialBody, bool>), \"GetBodies_NextUnreached\""), "the one that walks the worlds by itself");
        Check.True(code.Contains("Patches.Before(search, typeof(GateContracts), \"Asked\");"), "before each");
        Check.True(code.Contains("Patches.After(Patches.Method(typeof(ProgressUtilities), \"ReachedHomeBodies\", 0), typeof(GateContracts), \"HomeReached\");"), "whether all of Kerbin's moons have been reached");
        Check.True(code.Contains("GateWeights.AllReached(home.orbitingBodies, Name, Gates(), Been)"), "asked again without the gates");
        Check.True(code.Contains("\"ChildrenOf\"") && code.Contains("\"GetBodies\""), "the lists");
        Check.True(code.Contains("Patches.After(list, typeof(GateContracts), \"Listed\");"), "after each");
        Check.True(code.Contains("GetConfigNodes(\"PHOENIX_GATE\")"), "the gates the pack names");
        Check.True(File.ReadAllText(Path.Combine(plugin, "FarSpace.cs")).Contains("GateContracts.Hook();"), "hooked at the main menu");
    }
}
