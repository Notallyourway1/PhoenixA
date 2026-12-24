using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// What the plugin does to StellarEffects' effects (src/plugin/StellarFix.cs), and the sizes Configs/StellarEffects.cfg
// gives its tails so that they are drawn from the ground.
public static class StellarFixTests
{
    static readonly Vec3d Up = new Vec3d(0, 1, 0);

    // v turned about an axis, the way Unity's AngleAxis turns it
    static Vec3d Turn(Vec3d v, Vec3d axis, double degrees)
    {
        Vec3d k = axis.Normalized;
        double a = degrees * Math.PI / 180;
        return v * Math.Cos(a) + Vec3d.Cross(k, v) * Math.Sin(a) + k * (Vec3d.Dot(k, v) * (1 - Math.Cos(a)));
    }

    // where StellarEffects 1.3 to 1.5 ends up pointing a tail, given its own axis and a yaw and pitch
    static Vec3d AsTheModTurnsIt(Vec3d axis, Vec3d toParent, double yaw, double pitch)
    {
        Vec3d normal = Vec3d.Cross(toParent, axis).Normalized;
        Vec3d turned = Turn(axis, normal, yaw);
        return Turn(turned, Vec3d.Cross(normal, turned), pitch).Normalized;
    }

    static Vec3d Any(Random r)
    {
        return new Vec3d(r.NextDouble() * 2 - 1, r.NextDouble() * 2 - 1, r.NextDouble() * 2 - 1);
    }

    static void Same(Vec3d a, Vec3d b, string what)
    {
        Check.True((a - b).Length < 1e-6, what + ": " + a.x + "," + a.y + "," + a.z + " is not " + b.x + "," + b.y + "," + b.z);
    }

    public static void TheTailCanBeTurnedAnyWayFromWhereverTheModPointsIt()
    {
        Random r = new Random(5);
        for (int i = 0; i < 500; i++)
        {
            Vec3d toParent = Any(r) * 9e6, velocity = Any(r) * 3e7, want = Any(r).Normalized;
            Vec3d axis = StellarMath.OtherAxis(velocity, toParent);
            double yaw, pitch;
            Check.True(StellarMath.TurnTo(axis, toParent, want, out yaw, out pitch), "can turn " + i);
            Check.True(Math.Abs(yaw) <= 180 && Math.Abs(pitch) <= 90, "angles the mod takes: " + yaw + ", " + pitch);
            Same(AsTheModTurnsIt(axis, toParent, yaw, pitch), want, "turn " + i);
        }
    }

    // StellarEffects: against the velocity it is given; with none (the craft is round that very body) sideways
    public static void TheModsOwnAxisIsFollowedIncludingWhenItHasNoVelocity()
    {
        Same(StellarMath.OtherAxis(new Vec3d(3, 0, 4), new Vec3d(0, 5, 0)), new Vec3d(-0.6, 0, -0.8), "against the velocity");
        Vec3d toParent = new Vec3d(7e6, 0, 0);
        Same(StellarMath.OtherAxis(new Vec3d(), toParent), Vec3d.Cross(toParent, Up).Normalized, "sideways");
        Same(StellarMath.OtherAxis(new Vec3d(), new Vec3d()), Up, "no parent either");
        Same(StellarMath.OtherAxis(new Vec3d(), new Vec3d(0, 3e6, 0)), new Vec3d(1, 0, 0), "parent straight above");
    }

    // when the mod itself falls back to "up" for the axis it turns about, yaw and pitch do not mean what they usually do
    public static void ATailItCannotTurnProperlyIsLeftAlone()
    {
        double yaw, pitch;
        Vec3d axis = new Vec3d(1, 1, 0).Normalized;
        Check.True(!StellarMath.TurnTo(axis, axis * 5e6, new Vec3d(0, 0, 1), out yaw, out pitch), "velocity along the line to the star");
    }

    public static void TheTailPointsAwayFromTheStarAndLeansBack()
    {
        Random r = new Random(11);
        for (int i = 0; i < 200; i++)
        {
            Vec3d from = Any(r) * 5e10, velocity = Any(r) * 1e4;
            Vec3d d = StellarMath.TailDirection(from, velocity, 8);
            Check.Near(d.Length, 1, 1e-9);
            Check.Near(Math.Acos(Vec3d.Dot(d, from.Normalized)) * 180 / Math.PI, 8, 1e-6);
            Check.True(Vec3d.Dot(d, velocity) < Vec3d.Dot(from.Normalized, velocity), "leans back along the orbit");
        }
        Same(StellarMath.TailDirection(new Vec3d(0, 0, 9), new Vec3d(), 8), new Vec3d(0, 0, 1), "no velocity: straight out");
        Same(StellarMath.TailDirection(new Vec3d(2, 0, 0), new Vec3d(5, 0, 0), 8), new Vec3d(1, 0, 0), "falling straight out");
    }

    public static void TheMagnetarIsDimmedCloseInAndWholeFarOut()
    {
        Check.Near(StellarMath.NearShare(8000, 100, 8000, 0.02, 2), 1, 1e-12);
        Check.Near(StellarMath.NearShare(1e9, 100, 8000, 0.02, 2), 1, 1e-12);
        Check.Near(StellarMath.NearShare(100, 100, 8000, 0.02, 2), 0.02, 1e-12);
        Check.Near(StellarMath.NearShare(2, 100, 8000, 0.02, 2), 0.02, 1e-12);
        Check.Near(StellarMath.NearShare(0, 100, 8000, 0.02, 2), 0.02, 1e-12);
        Check.Near(StellarMath.NearShare(Math.Sqrt(100.0 * 8000), 100, 8000, 0.02, 2), 0.02 + 0.98 * 0.25, 1e-9);
        double last = 0;
        for (double d = 1; d < 1e6; d *= 1.3)
        {
            double k = StellarMath.NearShare(d, 100, 8000, 0.1, 1);
            Check.True(k >= last && k >= 0.1 && k <= 1, "rises with distance, at " + d);
            last = k;
        }
        Check.Near(StellarMath.NearShare(50, 100, 100, 0.02, 2), 1, 0);        // a span that makes no sense: left alone
        Check.Near(StellarMath.NearShare(double.NaN, 100, 8000, 0.02, 2), 1, 0);
    }

    // The mod takes a fixed number of steps along a tail, so a long one steps right over the haze round the body and draws it
    // as grain. From near a tail is drawn no longer than can be told apart from the whole.
    public static void ATailIsDrawnShorterFromNearAndWholeFromFar()
    {
        Check.Near(StellarMath.TailShown(60000, 2, 6000, 6), 6000, 1e-9);            // on the ground
        Check.Near(StellarMath.TailShown(60000, 1000, 6000, 6), 6000, 1e-9);
        Check.Near(StellarMath.TailShown(60000, 5000, 6000, 6), 30000, 1e-9);        // growing as you draw away
        Check.Near(StellarMath.TailShown(60000, 10000, 6000, 6), 60000, 1e-9);
        Check.Near(StellarMath.TailShown(60000, 1e9, 6000, 6), 60000, 1e-9);
        Check.Near(StellarMath.TailShown(3000, 2, 6000, 6), 3000, 0);                // never longer than it is
        foreach (double bad in new[] { double.NaN, 0, -1 })
            Check.Near(StellarMath.TailShown(60000, 2, bad, 6), 60000, 0);           // settings that make no sense
        Check.Near(StellarMath.TailShown(60000, double.NaN, 6000, 6), 60000, 0);
        Check.Near(StellarMath.TailShown(60000, 2, 6000, double.NaN), 60000, 0);
    }

    // ---- the configs ----

    // Skeldrin is always inside its own haze, and the mod's steps along its tail were six times as long as the haze is wide.
    public static void NoHazeTurnsToGrainFromWithinIt()
    {
        CfgNode fix = null;
        foreach (CfgNode n in Parsed().Nodes) if (n.Name.Split(':')[0] == "PHOENIX_STELLAR") fix = n;
        List<string> thinned = new List<string>();
        foreach (CfgNode n in fix.Nodes)
        {
            if (n.Name != "HAZE_NEAR") continue;
            string body = n.Value("body");
            thinned.Add(body);
            List<CfgNode> parts = Effects("STELLAREFFECTS_EVAPORATION").FindAll(x => x.Value("body") == body);
            double coma = 0, longest = 0, near = n.Number("near"), far = n.Number("far"), haze = n.Number("haze"), tail = n.Number("tail");
            foreach (CfgNode e in parts) { coma = Math.Max(coma, e.Number("comaSize")); longest = Math.Max(longest, e.Number("tailLength")); }
            Check.True(coma >= 1, "a haze round " + body);
            Check.True(near >= coma && far > near, body + ": thinnest all through its haze, from " + near + " to " + far);
            Check.True(haze > 0 && haze < 1, body + ": a share " + haze);
            foreach (CfgNode e in parts)
            {
                // a shorter tail glows brighter from near, so only the long one is drawn shorter: the one beside the world keeps its length
                double length = e.Number("tailLength");
                Check.True(length == longest ? tail < length : tail >= length, body + "'s tail of " + length + " is never drawn shorter than " + tail);
                for (double d = 2; d <= 20 * coma; d *= 1.1)
                {
                    double step = StellarMath.TailShown(length, d, tail, n.Number("reach")) / e.Number("steps");
                    Check.True(step <= coma, body + ": steps of " + step + " through a haze of " + coma + ", from " + d);
                }
                Check.Near(StellarMath.TailShown(length, 1e6, tail, n.Number("reach")), length, 0);
            }
        }
        foreach (CfgNode e in Effects("STELLAREFFECTS_EVAPORATION")) Check.True(thinned.Contains(e.Value("body")), "the haze round " + e.Value("body") + " is thinned from near");
    }

    static List<CfgNode> Effects(string type)
    {
        List<CfgNode> list = new List<CfgNode>();
        foreach (CfgNode n in Parsed().Nodes) if (n.Name.Split(':')[0] == type) list.Add(n);
        return list;
    }

    static CfgNode Parsed()
    {
        return CfgNode.Parse(File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "StellarEffects.cfg")), "StellarEffects.cfg");
    }

    static double BodyRadius(string body) { return ConfigTests.Bodies()[body].Node("Properties").Number("radius"); }

    // StellarEffects draws nothing within 1.5 of the effect's radius of the body's middle
    public static void EveryTailIsStillDrawnFromTheGround()
    {
        foreach (CfgNode e in Effects("STELLAREFFECTS_EVAPORATION"))
        {
            string body = e.Value("body");
            double radius = e.Number("radius");
            Check.True(radius > 0 && 1.5 * radius <= 0.8 * BodyRadius(body), body + ": effect radius " + radius + " on a body of " + BodyRadius(body));
        }
    }

    // its sizes are counted in that radius. Here they are in the body's radii: haze, tail length and tail width, first of the part
    // beside the world, then of the one seen from far off
    public static void EachTailKeepsItsSizeInMetres()
    {
        object[] wanted = { "PHA_Ixmeru", 2.0, 30.0, 0.75, "PHA_Ixmeru", 0.025, 600.0, 1.25,
                            "PHA_Skeldrin", 25.0, 500.0, 19.0, "PHA_Skeldrin", 0.025, 20000.0, 35.0,
                            "PHA_Thessryn", 2.0, 30.0, 0.75, "PHA_Thessryn", 0.025, 600.0, 1.25 };
        List<CfgNode> found = Effects("STELLAREFFECTS_EVAPORATION");
        Check.True(found.Count * 4 == wanted.Length, "tails: " + found.Count);
        for (int i = 0; i < wanted.Length; i += 4)
        {
            string body = (string)wanted[i];
            CfgNode e = found[i / 4];
            Check.True(e.Value("body") == body, "a tail for " + body + ", not " + e.Value("body"));
            double unit = e.Number("radius"), r = BodyRadius(body);
            Check.Near(e.Number("comaSize") * unit / ((double)wanted[i + 1] * r), 1, 1e-9);
            Check.Near(e.Number("tailLength") * unit / ((double)wanted[i + 2] * r), 1, 1e-9);
            Check.Near(e.Number("tailWidth") * unit / ((double)wanted[i + 3] * r), 1, 1e-9);
        }
    }

    public static void ThePluginLooksAfterEveryTailAndTheMagnetar()
    {
        CfgNode fix = null;
        foreach (CfgNode n in Parsed().Nodes) if (n.Name.Split(':')[0] == "PHOENIX_STELLAR") fix = n;
        Check.True(fix != null, "a PHOENIX_STELLAR node");
        foreach (string need in new[] { "StellarEffects", "Singularity", "KopernicusExpansion" })
            Check.True(fix.Name.Contains(":NEEDS[") && fix.Name.Contains(need), "needs " + need);
        List<string> tails = new List<string>(), shrunk = new List<string>();
        foreach (CfgNode n in fix.Nodes)
        {
            if (n.Name == "TAIL")
            {
                tails.Add(n.Value("body"));
                double lag = n.Number("lag");
                // some lag, or a curved tail has no side to curve to and shakes
                Check.True(lag >= 2 && lag <= 45, n.Value("body") + " lag " + lag);
            }
            if (n.Name == "SHRINK_NEAR")
            {
                shrunk.Add(n.Value("body"));
                Check.True(n.Number("beam") > 0 && n.Number("beam") <= 1 && n.Number("field") >= 0 && n.Number("field") < 1, "shares of their light");
                // from ten radii outwards the camera is never inside its field or its glare, so the sky behind it stays dark
                foreach (CfgNode e in Effects("STELLAREFFECTS_NEUTRONSTAR"))
                    for (double r = 10; e.Value("body") == n.Value("body") && r < 1e7; r *= 1.1)
                    {
                        double size = StellarMath.SizeShown(r, n.Number("whole"), n.Number("least"));
                        Check.True(size * e.Number("glareSize") < 0.55 * r && size * e.Number("fieldExtent") < 0.3 * r, "a clear sky from " + r + " radii");
                    }
            }
        }
        List<string> worlds = new List<string>();
        foreach (CfgNode e in Effects("STELLAREFFECTS_EVAPORATION")) if (!worlds.Contains(e.Value("body"))) worlds.Add(e.Value("body"));
        foreach (string world in worlds) Check.True(tails.Contains(world), "steers " + world);
        Check.True(tails.Count == worlds.Count, "each once, and nothing else: " + tails.Count);
        foreach (CfgNode e in Effects("STELLAREFFECTS_NEUTRONSTAR")) Check.True(shrunk.Contains(e.Value("body")), "shrinks " + e.Value("body"));
    }

    // The magnetar is made to be seen from its planets, so close in the camera stood inside its beams, field and glare, and
    // the whole sky went pale. The nearer you are the smaller it is drawn, so that it keeps its size on the screen.
    public static void CloseInTheMagnetarKeepsItsSizeOnTheScreen()
    {
        double whole = 6700, least = 0.002;
        for (double r = whole; r > whole * least; r *= 0.9) Check.Near(StellarMath.SizeShown(r, whole, least) / r, 1 / whole, 1e-12);
        Check.Near(StellarMath.SizeShown(2e6, whole, least), 1, 0);             // from far off it is left as it is
        Check.Near(StellarMath.SizeShown(1.1, whole, least), least, 0);         // and at the star it does not vanish
        foreach (double odd in new[] { double.NaN, 0, -1 })
        {
            Check.Near(StellarMath.SizeShown(100, odd, least), 1, 0);
            Check.Near(StellarMath.SizeShown(100, whole, odd), 1, 0);
        }
        Check.Near(StellarMath.SizeShown(double.NaN, whole, least), 1, 0);
        Check.Near(StellarMath.SizeShown(100, whole, 2), 1, 0);
    }

    // Its light is gathered along the line of sight, so what is drawn smaller is fainter by as much. Made up for wholly, it
    // is as bright as from far off.
    public static void WhatIsDrawnSmallerKeepsItsLight()
    {
        Check.Near(0.01 * StellarMath.LightFor(0.01, 1), 1, 1e-9);
        Check.Near(StellarMath.LightFor(0.01, 0.5), 10, 1e-9);
        Check.Near(StellarMath.LightFor(0.01, 0), 1, 0);
        Check.Near(StellarMath.LightFor(1, 0.7), 1, 0);
        foreach (double odd in new[] { double.NaN, 0, -1 }) Check.Near(StellarMath.LightFor(odd, 1), 1, 0);
        Check.Near(StellarMath.LightFor(0.01, double.NaN), 1, 0);
    }
}
