using System;
using System.Collections.Generic;

// A science situation a body's config names has to be one a craft can be in: "in space high" starts below the edge of the
// body's sphere of influence, "flying high" below the top of its air.
public static class ScienceTests
{
    const double GiantAir = 200000;      // the Jool template's

    public static void HighSpaceStartsInsideEveryBodysReach()
    {
        List<string> wrong = new List<string>();
        int seen = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            CfgNode p = b.Value.Node("Properties"), science = p == null ? null : p.Node("ScienceValues");
            if (science == null || science.Value("spaceAltitudeThreshold") == null || p.Value("sphereOfInfluence") == null) continue;
            seen++;
            double room = p.Number("sphereOfInfluence") - p.Number("radius"), starts = science.Number("spaceAltitudeThreshold");
            // at least a fifth of the way out has to be left, or a craft would only brush it
            if (starts > 0.8 * room) wrong.Add(b.Key + " starts at " + starts + " m of " + room);
        }
        Check.True(seen > 60, "bodies looked at, " + seen);
        Check.True(wrong.Count == 0, "high space within reach: " + string.Join("; ", wrong.ToArray()));
    }

    public static void AGiantCanBeFlownHigh()
    {
        List<string> wrong = new List<string>();
        int seen = 0;
        foreach (PhoenixTex.PlanetSpec p in PhoenixTex.Systems.Planets)
        {
            if (p.Kind != "Giant") continue;
            seen++;
            double starts = ConfigTests.Bodies()["PHA_" + p.Name].Node("Properties").Node("ScienceValues").Number("flyingAltitudeThreshold");
            if (starts > 0.8 * GiantAir) wrong.Add(p.Name + " from " + starts + " m");
        }
        Check.True(seen >= 10, "giants looked at, " + seen);
        Check.True(wrong.Count == 0, "flying high inside the " + GiantAir + " m of air: " + string.Join("; ", wrong.ToArray()));
    }
}
