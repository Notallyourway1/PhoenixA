using System;
using System.Collections.Generic;
using PhoenixTex;

// How the worlds turn. The game has one rule for a world that is "tidallyLocked": it turns once in each orbit, forwards,
// whatever the rotationPeriod beside it says and whichever way round it flies.
public static class DayTests
{
    static bool IsStar(CfgNode b)
    {
        CfgNode scaled = b.Node("ScaledVersion");
        return scaled != null && scaled.Value("type") == "Star";
    }

    // Laythe and the other moons the worlds are copied from are locked, and that is copied too unless the config says
    // otherwise: the day length beside it is then never used.
    public static void AWorldWithItsOwnDayTurns()
    {
        List<string> stuck = new List<string>();
        int turning = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode p = b.Value.Node("Properties");
            if (IsStar(b.Value) || p.Value("rotationPeriod") == null) continue;
            turning++;
            if (p.Value("tidallyLocked") != "false") stuck.Add(b.Key);
        }
        Check.True(turning > 60, "looked at " + turning + " turning worlds");
        Check.True(stuck.Count == 0, "their day length is never used: " + string.Join(", ", stuck.ToArray()));
        foreach (PlanetSpec p in Systems.Planets)
            if (p.Day > 0) Check.Near(ConfigTests.Bodies()["PHA_" + p.Name].Node("Properties").Number("rotationPeriod"), p.Day, 1e-6);
    }

    public const double Degree = Math.PI / 180;

    // Where a body is from what it goes round, in the frame the game reckons orbits in: x and y in its equator, z north.
    public static double[] Place(CfgNode body, double hostGm, double time)
    {
        CfgNode o = body.Node("Orbit");
        double a = o.Number("semiMajorAxis"), e = o.Number("eccentricity"), mean = o.Number("meanAnomalyAtEpoch") + Math.Sqrt(hostGm / (a * a * a)) * time;
        mean = Math.IEEERemainder(mean, 2 * Math.PI);
        double anomaly = mean;
        for (int i = 0; i < 80; i++) anomaly = mean + e * Math.Sin(anomaly);
        double x = a * (Math.Cos(anomaly) - e), y = a * Math.Sqrt(1 - e * e) * Math.Sin(anomaly);
        double w = o.Number("argumentOfPeriapsis") * Degree, i2 = o.Number("inclination") * Degree, n = o.Number("longitudeOfAscendingNode") * Degree;
        double u = x * Math.Cos(w) - y * Math.Sin(w), v = x * Math.Sin(w) + y * Math.Cos(w);
        return new[] { Math.Cos(n) * u - Math.Sin(n) * Math.Cos(i2) * v, Math.Sin(n) * u + Math.Cos(n) * Math.Cos(i2) * v, Math.Sin(i2) * v };
    }

    public static double Gm(CfgNode b)
    {
        CfgNode p = b.Node("Properties");
        if (p.Value("gravParameter") != null) return p.Number("gravParameter");
        double r = p.Number("radius");
        return p.Number("geeASL") * 9.80665 * r * r;
    }

    public static double Period(CfgNode body, double hostGm)
    {
        return 2 * Math.PI * Math.Sqrt(Math.Pow(body.Node("Orbit").Number("semiMajorAxis"), 3) / hostGm);
    }

    // how far the world has turned, in degrees, by the game's rule
    public static double Turned(CfgNode body, double hostGm, double time)
    {
        CfgNode p = body.Node("Properties");
        double period = p.Value("tidallyLocked") == "true" ? Period(body, hostGm) : p.Number("rotationPeriod");
        return 360 * Math.IEEERemainder(time / period, 1);
    }

    // A world said to keep one face to what it goes round: that stays over the same half of it, orbit after orbit.
    public static void ALockedWorldKeepsOneFaceToItsHost()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        List<string> locked = new List<string>(), turning = new List<string>();
        foreach (PlanetSpec p in Systems.Planets) if (p.Day <= 0) locked.Add("PHA_" + p.Name);
        foreach (KeyValuePair<string, CfgNode> b in bodies)
            if (b.Value.Node("Properties").Value("tidallyLocked") == "true" && !locked.Contains(b.Key)) locked.Add(b.Key);
        Check.True(locked.Count > 25, "looked at " + locked.Count + " locked worlds");
        foreach (string name in locked)
        {
            CfgNode b = bodies[name];
            double gm = Gm(bodies[b.Node("Orbit").Value("referenceBody")]), period = Period(b, gm), first = 0;
            for (int i = 0; i <= 3000; i++)
            {
                double time = i / 100.0 * period;       // thirty orbits
                double[] at = Place(b, gm, time);
                double longitude = Math.Atan2(-at[1], -at[0]) / Degree - Turned(b, gm, time);
                if (i == 0) first = longitude;
                // a tilted orbit makes the host swing to and fro in the sky, but never right round
                if (Math.Abs(Math.IEEERemainder(longitude - first, 360)) < 130) continue;
                turning.Add(name + " after " + (time / period).ToString("F1") + " orbits");
                break;
            }
        }
        Check.True(turning.Count == 0, "the host goes round their sky: " + string.Join(", ", turning.ToArray()));
    }
}

// The haze over far ground is a piece of the ground in this game. The worlds are made with removeAllPQSMods, which
// takes it away: without one of their own, far hills keep the haze of whatever world set it last.
public static class HazeTests
{
    public static void EveryWorldWithAirAndGroundHasHaze()
    {
        List<string> without = new List<string>();
        int with = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode pqs = b.Value.Node("PQS"), from = b.Value.Node("Template");
            if (pqs == null || from == null || from.Value("removeAllPQSMods") != "true") continue;
            string world = from.Value("name");
            if (world != "Laythe" && world != "Duna" && world != "Eve" && world != "Kerbin") continue;      // those with air
            CfgNode haze = pqs.Node("Mods").Node("AerialPerspectiveMaterial");
            if (haze == null) { without.Add(b.Key); continue; }
            with++;
            // the numbers are the game's own, the same on every stock world
            Check.True(haze.Number("globalDensity") == -1e-5 && haze.Number("heightFalloff") == 6.75 && haze.Number("atmosphereDepth") == 150000
                       && haze.Value("DEBUG_SetEveryFrame") == "true" && haze.Value("enabled") == "true", b.Key + " has the usual haze");
        }
        Check.True(without.Count == 0, without.Count + " worlds have air but no haze over their ground: " + string.Join(", ", without.ToArray()));
        Check.True(with == 19, "19 worlds with air and ground, got " + with);
    }
}
