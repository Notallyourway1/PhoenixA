using System;
using System.Collections.Generic;
using System.Globalization;

// Where science can be done: a world's thresholds must leave room for each situation its config pays for.
public static class WorldScienceTests
{
    const double KerbinDistance = 13599840256.0;
    const double Survivable = 136000;           // W/m2, a hundred times Kerbin's sunlight (as PlanetTests)

    // how deep the air is that each template world brings, as the stock game has it
    static readonly Dictionary<string, double> TemplateAir = new Dictionary<string, double>
    {
        { "Sun", 600000 }, { "Jool", 200000 }, { "Eve", 90000 }, { "Kerbin", 70000 }, { "Duna", 50000 }, { "Laythe", 50000 }
    };

    // metres of air over a body's surface: what its template brings, unless it is switched off or set here
    static double Air(CfgNode b)
    {
        CfgNode template = b.Node("Template"), atmosphere = b.Node("Atmosphere");
        if (atmosphere != null && atmosphere.Value("enabled") != null && atmosphere.Value("enabled").ToLowerInvariant() == "false") return 0;
        if (atmosphere != null)
            foreach (string key in new[] { "atmosphereDepth", "altitude", "maxAltitude" })
                if (atmosphere.Value(key) != null) return atmosphere.Number(key);
        if (template == null || (template.Value("removeAtmosphere") ?? "").ToLowerInvariant() == "true") return 0;
        double depth;
        return TemplateAir.TryGetValue(template.Value("name"), out depth) ? depth : 0;
    }

    // how much light falls on a craft so far from a star that gives this much at Kerbin's distance from its sun
    static double Flux(CfgNode b, double distance)
    {
        CfgNode light = b.Node("ScaledVersion").Node("Light");
        return light.Value("givesOffLight") == "false" ? 0 : light.Number("luminosity") * Math.Pow(KerbinDistance / distance, 2);
    }

    // The game counts a craft in air as flying, and compares its height with flyingAltitudeThreshold; anything else with
    // spaceAltitudeThreshold. So "flying high" needs the first below the top of the air, "in space low" the second above it.
    // The giants Quillara and Olvarre had their flying line at or over their 200 km of air; the magnetar and the small
    // black hole had their space line at 40 km inside 600 km of the Sun's air.
    public static void EveryScienceSituationAWorldPromisesCanHappen()
    {
        List<string> wrong = new List<string>();
        int withAir = 0;
        foreach (KeyValuePair<string, CfgNode> b in ConfigTests.Bodies())
        {
            // Phoenix A's air (the Sun's) lies at its event horizon: nothing flies there
            if (b.Key == "PhoenixA") continue;
            double air = Air(b.Value);
            CfgNode science = b.Value.Node("Properties").Node("ScienceValues");
            if (air <= 0 || science == null) continue;
            withAir++;
            if (science.Value("flyingAltitudeThreshold") != null && !(science.Number("flyingAltitudeThreshold") < air))
                wrong.Add(b.Key + " flies high only over " + science.Value("flyingAltitudeThreshold") + " m, its air ends at " + air);
            if (science.Value("spaceAltitudeThreshold") != null && !(science.Number("spaceAltitudeThreshold") > air))
                wrong.Add(b.Key + "'s low space ends at " + science.Value("spaceAltitudeThreshold") + " m, inside its air to " + air);
        }
        Check.True(withAir > 40, "looked at " + withAir + " bodies with air");
        Check.True(wrong.Count == 0, string.Join("; ", wrong.ToArray()));
    }

    // The magnetar and the small black hole are made from the Sun like every star, and kept its 600 km of air at thousands
    // of degrees: 400 and 100 of their own radii, so a close pass was a fall through fire. Their air is switched off with
    // Atmosphere { enabled = false }, as Kopernicus reads it; the template's removeAtmosphere is not used, because Kopernicus
    // then takes the template's first AtmosphereFromGround, and the Sun's model may have none.
    public static void TheCompactStarsHaveNoAirAndTheirLowSpaceCanBeReached()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (string name in new[] { "PHA_P1", "PHA_X1" })
        {
            CfgNode b = bodies[name], atmosphere = b.Node("Atmosphere");
            Check.True(b.Node("Template").Value("name") == "Sun" && b.Node("Template").Value("removeAtmosphere") == null, name + " is a Sun with its air left to the Atmosphere node");
            Check.True(atmosphere != null && atmosphere.Value("enabled") == "false" && atmosphere.Values.Count == 1 && atmosphere.Nodes.Count == 0,
                       name + " has only Atmosphere { enabled = false }");
            Check.True(Air(b) == 0, name + " has no air");
            CfgNode p = b.Node("Properties");
            double radius = p.Number("radius"), low = p.Node("ScienceValues").Number("spaceAltitudeThreshold"), edge = radius + low;
            // Somewhere in its low space a craft can live through its light, and be there for more than a moment: the pull so
            // near the small black hole is such that an orbit 40 km up takes a hundredth of a second, and a pass less.
            double flux = Flux(b, edge), round = 2 * Math.PI * Math.Sqrt(edge * edge * edge / p.Number("gravParameter"));
            Check.True(flux <= Survivable, name + " gives " + flux.ToString("G3", CultureInfo.InvariantCulture) + " W/m2 where its low space ends");
            Check.True(round > 3600, name + " is orbited in " + round.ToString("G3", CultureInfo.InvariantCulture) + " s where its low space ends");
            // it is all its own: inside its sphere of influence, clear of the spheres of what circles it, and not in their glare
            Check.True(edge < p.Number("sphereOfInfluence"), name + "'s low space is inside its sphere of influence");
            foreach (KeyValuePair<string, CfgNode> c in bodies)
            {
                CfgNode orbit = c.Value.Node("Orbit");
                if (orbit == null || orbit.Value("referenceBody") != name) continue;
                double nearest = orbit.Number("semiMajorAxis") * (1 - orbit.Number("eccentricity")) - edge;
                Check.True(nearest > c.Value.Node("Properties").Number("sphereOfInfluence"), c.Key + " comes to " + nearest + " m of the low space of " + name);
                CfgNode scaled = c.Value.Node("ScaledVersion");
                if (scaled == null || scaled.Node("Light") == null) continue;
                double glare = Flux(c.Value, nearest);
                Check.True(glare <= Survivable, c.Key + " gives " + glare.ToString("G3", CultureInfo.InvariantCulture) + " W/m2 in the low space of " + name);
            }
            // the time warp steps start at its surface and climb, all inside its low space now that no air stops them
            string[] limits = p.Value("timewarpAltitudeLimits").Split(' ');
            double last = -1;
            foreach (string s in limits)
            {
                double v = double.Parse(s, CultureInfo.InvariantCulture);
                Check.True(v >= last && v <= low, name + " warp limit " + s);
                last = v;
            }
        }
        // every other star still has the Sun's air, and its low space starts above it
        int stars = 0;
        foreach (KeyValuePair<string, CfgNode> b in bodies)
        {
            if (b.Value.Node("ScaledVersion") == null || b.Value.Node("ScaledVersion").Value("type") != "Star" || b.Key == "PhoenixA") continue;
            stars++;
            if (b.Key == "PHA_P1" || b.Key == "PHA_X1") continue;
            Check.True(Air(b.Value) == 600000 && b.Value.Node("Atmosphere") == null, b.Key + " keeps the Sun's air as it was");
        }
        Check.True(stars == 33, "looked at " + stars + " stars");
    }
}
