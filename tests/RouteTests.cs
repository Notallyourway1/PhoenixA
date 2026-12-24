using System;
using System.Collections.Generic;
using PhoenixSky;

// Which gates to take from here to there, and the signal that crosses them.
public static class RouteTests
{
    // a home system, a planet of the black hole with a moon, a star with a planet, and one place no gate reaches
    static RouteMap Toy()
    {
        RouteMap m = new RouteMap();
        m.AddBody("Sun", "Sun");
        m.AddBody("Kerbin", "Sun");
        m.AddBody("PhoenixA", "Sun");
        m.AddBody("PHA_Big", "PhoenixA");
        m.AddBody("PHA_Moon", "PHA_Big");
        m.AddBody("PHA_Star", "PhoenixA");
        m.AddBody("PHA_Rock", "PHA_Star");
        m.AddBody("PHA_Far", "PhoenixA");
        string[,] gates = { { "G_Home", "Kerbin", "G_Big" }, { "G_Big", "PHA_Big", "G_Home" },
                            { "G_Out", "PHA_Big", "G_There" }, { "G_There", "PHA_Star", "G_Out" } };
        for (int i = 0; i < gates.GetLength(0); i++)
        {
            m.AddBody(gates[i, 0], gates[i, 1]);
            m.AddGate(gates[i, 0], gates[i, 2]);
        }
        return m;
    }

    static string Said(List<Hop> road)
    {
        if (road == null) return "no road";
        List<string> hops = new List<string>();
        foreach (Hop h in road) hops.Add(h.Enter + ">" + h.Exit);
        return string.Join(",", hops.ToArray());
    }

    static void Road(RouteMap m, string from, string to, string expected)
    {
        string got = Said(m.Route(from, to));
        Check.True(got == expected, from + " to " + to + ": " + got + ", wanted " + expected);
    }

    public static void ARegionIsTheSpaceAShipCanFlyAboutIn()
    {
        RouteMap m = Toy();
        string[,] expected = { { "PHA_Moon", "PHA_Big" }, { "PHA_Rock", "PHA_Star" }, { "Kerbin", "Sun" }, { "Sun", "Sun" },
                               { "PhoenixA", "PhoenixA" }, { "G_Out", "PHA_Big" }, { "PHA_Big", "PHA_Big" } };
        for (int i = 0; i < expected.GetLength(0); i++)
            Check.True(m.Region(expected[i, 0]) == expected[i, 1], expected[i, 0] + " is in " + m.Region(expected[i, 0]));
    }

    public static void ARoadGoesGateByGate()
    {
        RouteMap m = Toy();
        Road(m, "Kerbin", "PHA_Moon", "G_Home>G_Big");
        Road(m, "Kerbin", "PHA_Rock", "G_Home>G_Big,G_Out>G_There");
        Road(m, "PHA_Rock", "Kerbin", "G_There>G_Out,G_Big>G_Home");
    }

    public static void WhereYouAlreadyAreNeedsNoGate()
    {
        RouteMap m = Toy();
        Road(m, "PHA_Moon", "PHA_Big", "");
        Road(m, "Sun", "Kerbin", "");
    }

    // The game drops a target the moment it is set if the craft goes round it, or round something that does.
    public static void NoTargetIsOfferedThatTheGameWouldDrop()
    {
        RouteMap m = Toy();
        Check.True(!m.CanTarget("PHA_Moon", "PHA_Moon"), "the world you are at");
        Check.True(!m.CanTarget("PHA_Moon", "PHA_Big"), "the planet your moon goes round");
        Check.True(!m.CanTarget("Kerbin", "Sun"), "your own sun");
        Check.True(!m.CanTarget("G_Home", "G_Home"), "a gate you are already in the reach of");
        Check.True(m.CanTarget("PHA_Big", "PHA_Moon"), "a moon of the planet you are at");
        Check.True(m.CanTarget("Kerbin", "G_Home"), "the gate to make for");
        Check.True(m.CanTarget("PHA_Moon", "G_Out"), "a gate round the planet your moon goes round");
    }

    public static void WhereNoRoadLeadsItSaysSo()
    {
        RouteMap m = Toy();
        Road(m, "Kerbin", "PHA_Far", "no road");
        Road(m, "Kerbin", "PhoenixA", "no road");
        Road(m, "Kerbin", "Nowhere", "no road");
    }

    // the pack's own map, read from the configs as the plugin reads it in the game
    static RouteMap Pack()
    {
        RouteMap m = new RouteMap();
        m.AddBody("Sun", "Sun");
        m.AddBody("Kerbin", "Sun");
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies()) m.AddBody(b.Key, b.Value.Node("Orbit").Value("referenceBody"));
        foreach (CfgNode n in ConfigTests.All("PHOENIX_GATE")) m.AddGate(n.Value("body"), n.Value("partner"));
        return m;
    }

    public static void EveryGateSurroundKnowsWhereItsGateLeads()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (CfgNode n in ConfigTests.All("PHOENIX_GATE"))
        {
            string name = n.Value("body");
            Check.True(n.Value("partner") == bodies[name].Node("Wormhole").Value("partner"), name + " leads to " + n.Value("partner"));
        }
    }

    public static void EveryWorldInThePackHasARoadFromKerbinAndBack()
    {
        RouteMap m = Pack();
        int worlds = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            if (b.Value.Node("ScaledVersion").Value("type") == "Star" || b.Value.Node("Wormhole") != null) continue;
            worlds++;
            Check.True(m.Route("Kerbin", b.Key) != null, "no road from Kerbin to " + b.Key);
            Check.True(m.Route(b.Key, "Kerbin") != null, "no road home from " + b.Key);
        }
        Check.True(worlds >= 70, "looked at only " + worlds + " worlds");
    }

    public static void TheRoadToAStarsWorldAndHomeAgain()
    {
        RouteMap m = Pack();
        Road(m, "Kerbin", "PHA_Haskel", "PHA_GateKerbin>PHA_GateIgnavar,PHA_GateAzure>PHA_GateA1");
        Road(m, "PHA_Haskel", "Kerbin", "PHA_GateA1>PHA_GateF1,PHA_GateF1>PHA_GateF2,PHA_GateF2>PHA_GateAzure,PHA_GateIgnavar>PHA_GateKerbin");
    }

    public static void TheSilverRoadRunsToTheInnerWorlds()
    {
        RouteMap m = Pack();
        const string Start = "PHA_GateKerbin>PHA_GateIgnavar,PHA_GateSilver>PHA_GateVardusk";
        Road(m, "Kerbin", "PHA_Vardusk", Start);
        Road(m, "Kerbin", "PHA_Penumel", Start + ",PHA_GateVardusk>PHA_GateThessryn,PHA_GateThessryn>PHA_GateOssuvar");
        Road(m, "PHA_Aubrin", "Kerbin", "PHA_GateAubrin>PHA_GateCrevane,PHA_GateCrevane>PHA_GateSilver,PHA_GateIgnavar>PHA_GateKerbin");
        Road(m, "Kerbin", "PHA_Rhasken", Start + ",PHA_GateVardusk>PHA_GateThessryn,PHA_GateThessryn>PHA_GateOssuvar,PHA_GateOssuvar>PHA_GateAubrin,PHA_GateAubrin>PHA_GateCrevane");
    }

    // a wormhole carries the radio too: the relay at each mouth is as strong as a good ground station, no stronger
    public static void SignalsCrossTheGates()
    {
        List<CfgNode> comms = ConfigTests.All("PHOENIX_COMMS");
        Check.True(comms.Count == 1, "one comms node");
        Check.True(comms[0].Value("enabled") == "true", "on by default");
        double power = comms[0].Number("relayPower");
        Check.True(power >= 2e9 && power <= 2.5e11, "between the first and the best tracking station: " + power);
    }

    // the plugin says how much slower clocks run near the black hole
    public static void ClocksSlowNearTheBlackHole()
    {
        Check.Near(SkyMath.ClockSlowing(101.56), 1 - Math.Sqrt(1 - 1 / 101.56), 1e-12);
        Check.True(SkyMath.ClockSlowing(1e6) < 1e-5, "hardly at all far out");
        Check.Near(SkyMath.ClockSlowing(1), 1, 1e-12);
        Check.Near(SkyMath.ClockSlowing(0.5), 1, 1e-12);
    }
}
