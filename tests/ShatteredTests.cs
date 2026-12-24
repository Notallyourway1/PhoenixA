using System;
using System.Collections.Generic;
using PhoenixTex;

// Crevane, torn open inside the disk, and its shard Rhasken: the shape of their ground, what glows, and what the game is
// told about a world whose heights count from deep inside it.
public static class ShatteredTests
{
    static PlanetSpec Spec(string name)
    {
        foreach (PlanetSpec p in Systems.Planets) if (p.Name == name) return p;
        throw new Exception("no " + name);
    }

    static double Kilometres(PlanetSpec p, SurfacePoint s) { return (p.Radius + s.Height * p.Deformity) / 1000; }

    static double Along(double[] a, double x, double y, double z) { return a[0] * x + a[1] * y + a[2] * z; }

    delegate void Seen(double x, double y, double z, double share, SurfacePoint s);

    // every place of a world, with its share of the ground
    static void Over(string name, int width, Seen seen)
    {
        World w = Worlds.ByName(name);
        double x, y, z;
        for (int j = 0; j < width / 2; j++)
            for (int i = 0; i < width; i++)
            {
                Maps.Direction(i, j, width, width / 2, out x, out y, out z);
                seen(x, y, z, Math.Sqrt(1 - y * y) * Math.PI / (width * (width / 2.0)), w.Sample(x, y, z));
            }
    }

    public static void TheSideFacingTheHoleIsGoneAndTheRestIsWhole()
    {
        PlanetSpec p = Spec("Crevane");
        double wound = 0, woundShare = 0, rest = 0, restShare = 0;
        Over("Crevane", 240, delegate(double x, double y, double z, double share, SurfacePoint s)
        {
            double angle = Math.Acos(Math.Max(-1, Math.Min(1, Along(Worlds.Wound, x, y, z)))) * 180 / Math.PI, km = Kilometres(p, s);
            if (angle > 25 && angle < 45) { wound += km * share; woundShare += share; }
            if (angle > 130) { rest += km * share; restShare += share; }
        });
        Check.True(wound / woundShare < 125, "the wound's floor lies " + (wound / woundShare).ToString("F0") + " km from the middle");
        Check.Near(rest / restShare, Worlds.CrevaneGround, 6);
        Check.True(Math.Abs(p.Ground - Worlds.CrevaneGround * 1000) < 1, "and the config is told of it");
    }

    public static void TheHeartIsDrawnUpToAPeakTowardTheHole()
    {
        PlanetSpec p = Spec("Crevane");
        World w = Worlds.ByName("Crevane");
        double[] a = Worlds.Wound;
        double peak = Kilometres(p, w.Sample(a[0], a[1], a[2]));
        Check.True(peak > 115 && peak < 150, "the peak stands " + peak.ToString("F0") + " km from the middle");
    }

    // no height at the map's ends: it would lie flat there, and below 0 the game takes it for the bottom of a sea
    public static void NoGroundIsCutOff()
    {
        foreach (string name in new[] { "Crevane", "Rhasken" })
        {
            double low = 9, high = -9;
            Over(name, 360, delegate(double x, double y, double z, double share, SurfacePoint s) { low = Math.Min(low, s.Height); high = Math.Max(high, s.Height); });
            Check.True(low > 0.02 && high < 0.975, name + " heights " + low.ToString("F3") + " to " + high.ToString("F3"));
        }
    }

    public static void EveryKindOfGroundCanBeFound()
    {
        foreach (string name in new[] { "Crevane", "Rhasken" })
        {
            World w = Worlds.ByName(name);
            double[] share = new double[w.Biomes.Length];
            Over(name, 360, delegate(double x, double y, double z, double part, SurfacePoint s) { share[s.Biome] += part; });
            for (int i = 0; i < share.Length; i++)
                Check.True(share[i] > 0.01, name + " has " + (100 * share[i]).ToString("F1") + "% " + w.Biomes[i].Name);
        }
    }

    // by the eye: glowing ground is lava, a chasm or the torn face, and the quiet far side is dark but for its cracks
    public static void OnlyWhatIsHotGlows()
    {
        PlanetSpec p = Spec("Crevane");
        World w = Worlds.ByName("Crevane");
        double heart = 0, hearts = 0, plains = 0, all = 0;
        Over("Crevane", 240, delegate(double x, double y, double z, double share, SurfacePoint s)
        {
            byte r, g, b;
            Worlds.Glow(p, x, y, z, out r, out g, out b);
            string biome = w.Biomes[s.Biome].Name;
            if (biome == "Molten Heart") { heart += r * share; hearts += share; }
            if (biome == "Slab Plains" || biome == "Dust Seas" || biome == "Far Highlands") { plains += r * share; all += share; }
        });
        Check.True(heart / hearts > 90, "the heart glows " + (heart / hearts).ToString("F0"));
        Check.True(plains / all < 3, "the plains glow " + (plains / all).ToString("F1"));
    }

    // the steps of its height map are no coarser than any other world's
    public static void ItsGroundIsNotStepped()
    {
        foreach (World w in Worlds.Solid())
        {
            int step = Relief.StepOf(w.Deformity);
            Check.True(w.Deformity * step / 65536 <= 9.2, w.Name + " steps of " + (w.Deformity * step / 65536).ToString("F1") + " m");
            Check.True(w.Name == "Crevane" || step >= 32, w.Name + " keeps its steps, " + step);
        }
    }

    // heights count from the radius: what the game does by height has to be above all of the ground
    public static void WhatTheGameDoesByHeightCountsFromAboveTheGround()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        foreach (string name in new[] { "Crevane", "Rhasken" })
        {
            PlanetSpec p = Spec(name);
            CfgNode body = bodies["PHA_" + name], of = body.Node("Properties");
            string[] limits = of.Value("timewarpAltitudeLimits").Split(' ');
            Check.True(limits.Length == 8 && limits[0] == "0", name + " has eight limits");
            for (int i = 1; i < 8; i++) Check.True(double.Parse(limits[i], System.Globalization.CultureInfo.InvariantCulture) > p.Deformity, name + " limit " + limits[i]);
            double soi = of.Number("sphereOfInfluence") - p.Radius, space = of.Node("ScienceValues").Number("spaceAltitudeThreshold");
            Check.True(space > p.Deformity && space < soi, name + " high space from " + space);
            Check.True(double.Parse(limits[7], System.Globalization.CultureInfo.InvariantCulture) < soi, name + " can be warped past within its reach");
            Check.True(of.Number("maxZoom") > p.Radius + p.Deformity, name + " map camera stays outside the ground");
            CfgNode pqs = body.Node("PQS"), far = body.Node("ScaledVersion");
            Check.True(pqs.Number("fadeStart") > p.Deformity && pqs.Number("fadeEnd") > pqs.Number("fadeStart") && pqs.Number("deactivateAltitude") > pqs.Number("fadeEnd"), name + " ground stays while you are near it");
            Check.True(far.Number("fadeStart") == pqs.Number("fadeStart") && far.Number("fadeEnd") == pqs.Number("fadeEnd"), name + " far picture takes over from it");
        }
    }

    // the moon keeps clear of the ground and of what hangs beside the wound, and inside the planet's reach
    public static void TheShardCirclesClearOfThePlanet()
    {
        PlanetSpec planet = Spec("Crevane"), moon = Spec("Rhasken");
        Check.True(moon.Sma * (1 - moon.Ecc) > 4.5 * planet.Ground, "clear of the pieces");
        Check.True(moon.Sma * (1 + moon.Ecc) < 0.2 * Systems.Soi(planet), "held fast");
    }
}
