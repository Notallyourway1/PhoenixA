using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixSky;

// How the gas tails of Configs/StellarEffects.cfg look from anywhere. StellarEffects adds up the light of the gas along the
// line of sight, so a tail can come out brightest where you look along it, far from the world it blows off: Ixmeru's grew
// brighter outwards and ended in a round blob. Here the light is added up the same way, without the mod's noise.
// Lengths are in the effect's radii, as in the config; a world's own radius is two of them.
public static class TailLightTests
{
    class Part
    {
        public double Haze, Glow, Length, Width, Spread, Density, Decay, Steps;
        public readonly double[] HazeLight = new double[3], TailLight = new double[3];
    }

    class World
    {
        public string Name;
        public readonly List<Part> Parts = new List<Part>();
        public double Near, Far, Share = 1, Tail, Reach;        // PHOENIX_STELLAR's HAZE_NEAR
        public double Haze { get { double most = 0; foreach (Part p in Parts) most = Math.Max(most, p.Haze); return most; } }
    }

    static List<World> Worlds()
    {
        string file = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "StellarEffects.cfg");
        List<World> worlds = new List<World>();
        CfgNode root = CfgNode.Parse(File.ReadAllText(file), "StellarEffects.cfg");
        foreach (CfgNode n in root.Nodes)
        {
            if (!n.Name.StartsWith("STELLAREFFECTS_EVAPORATION")) continue;
            World w = worlds.Find(x => x.Name == n.Value("body"));
            if (w == null) worlds.Add(w = new World { Name = n.Value("body") });
            Part p = new Part { Haze = n.Number("comaSize"), Glow = n.Number("glow"), Length = n.Number("tailLength"), Width = n.Number("tailWidth"),
                                Spread = n.Number("tailSpread"), Density = n.Number("tailDensity"), Decay = n.Number("tailDecay"), Steps = n.Number("steps") };
            string[] haze = n.Value("comaColor").Split(','), tail = n.Value("tailColor").Split(',');
            for (int i = 0; i < 3; i++)
            {
                p.HazeLight[i] = 0.15 * n.Number("brightness") * Math.Pow(double.Parse(haze[i], CultureInfo.InvariantCulture), 2.2);
                p.TailLight[i] = 0.1 * n.Number("brightness") * n.Number("tailBrightness") * Math.Pow(double.Parse(tail[i], CultureInfo.InvariantCulture), 2.2);
            }
            w.Parts.Add(p);
        }
        foreach (CfgNode n in root.Nodes)
            if (n.Name.StartsWith("PHOENIX_STELLAR"))
                foreach (CfgNode h in n.Nodes)
                {
                    World w = h.Name == "HAZE_NEAR" ? worlds.Find(x => x.Name == h.Value("body")) : null;
                    if (w == null) continue;
                    w.Near = h.Number("near"); w.Far = h.Number("far"); w.Share = h.Number("haze"); w.Tail = h.Number("tail"); w.Reach = h.Number("reach");
                }
        Check.True(worlds.Count == 3, "worlds with a tail: " + worlds.Count);
        return worlds;
    }

    static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

    // how thick a tail's gas is so far along it and so far from its middle line
    static double Gas(Part p, double length, double along, double across)
    {
        double f = along / length, u = across / (p.Width + p.Spread * along);
        if (f <= 0 || f >= 1 || u >= 1.6) return 0;
        return p.Density * Math.Exp(-p.Decay * f) / (1 + 2.5 * f) * Ease(50 * f) * (1 - Ease((f - 0.72) / 0.28))
             * (1 - Ease((u - 0.35) * 0.8)) * (0.55 + 0.45 * Math.Exp(-2 * u * u));
    }

    // the light seen (0 .. 255), looking past the world's middle by so many radians towards the tail and across it
    static double Seen(World w, double away, double degrees, double towards, double aside)
    {
        double angle = degrees * Math.PI / 180;
        Vec3d axis = new Vec3d(Math.Sin(angle), 0, Math.Cos(angle)), eye = new Vec3d(0, 0, -away), ray = new Vec3d(towards, aside, 1).Normalized;
        double middle = -Vec3d.Dot(eye, ray), miss = (eye + ray * middle).Length;
        double[] rgb = new double[3];
        foreach (Part p in w.Parts)
        {
            double length = StellarMath.TailShown(p.Length, away, w.Tail, w.Reach), share = StellarMath.NearShare(away, w.Near, w.Far, w.Share, 2);
            double ball = length * (1 + p.Spread) + p.Width, end = middle + Math.Sqrt(Math.Max(0, ball * ball - miss * miss)), haze = 0, tail = 0, clear = 1;
            if (miss < 2) end = middle - Math.Sqrt(4 - miss * miss);        // the ground is in the way
            if (miss < 5 * p.Haze)
                for (double t = Math.Max(0, middle - 5 * p.Haze); t < Math.Min(end, middle + 5 * p.Haze); t += p.Haze * 0.05)
                {
                    double q = (miss * miss + (t - middle) * (t - middle)) / (p.Haze * p.Haze);
                    haze += (0.45 * Math.Exp(-2.2 * q) + (1 + p.Glow) * Math.Exp(-16 * q)) * p.Haze * 0.05;
                }
            for (double t = Math.Max(0, middle - ball); t < end; )
            {
                Vec3d at = eye + ray * t;
                double along = Vec3d.Dot(at, axis), across = (at - axis * along).Length;
                double width = p.Width + p.Spread * Math.Max(0, Math.Min(length, along)), outside = Math.Max(across - 1.6 * width, Math.Max(-along, along - length));
                double step = outside > 0 ? Math.Max(outside * 0.5, width * 0.1) : width * 0.1;
                at = eye + ray * (t + step / 2);
                along = Vec3d.Dot(at, axis);
                double gas = Gas(p, length, along, (at - axis * along).Length) * step;
                tail += clear * gas;
                clear *= Math.Exp(-0.02 * gas);        // gas also dims what lies behind it
                t += step;
            }
            for (int i = 0; i < 3; i++)
            {
                double v = (haze * p.HazeLight[i] + tail * p.TailLight[i]) * share;
                v /= 1 + v;
                rgb[i] = clear * rgb[i] + (v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - 0.055);
            }
        }
        return 255 * (0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2]);
    }

    // A world that loses its air is brightest itself, and its tail fades from there: from near and far, from the side and
    // nearly along it. Each spot is what one pixel gathers over its width, for from afar the start of a tail is thinner than that.
    public static void NoTailGetsBrighterAwayFromItsWorld()
    {
        const double pixel = 0.00128;       // radians, on a screen 900 high
        List<string> bad = new List<string>();
        foreach (World w in Worlds())
            foreach (double radii in new double[] { 5, 23, 100, 1000, 2500 })
                foreach (double degrees in new double[] { 20, 50, 90, 140 })
                {
                    double away = 2 * radii * Math.Max(1, w.Haze / 5), beside = 0, most = 0, at = 0;        // Skeldrin's haze is far wider than it is
                    for (double x = Math.Asin(Math.Min(1, 2 / away)) * 1.1 + 3 * pixel; x < 1; x = x * 1.25 + pixel)
                    {
                        double light = 0;
                        for (int k = -2; k <= 2; k++) light += Seen(w, away, degrees, x, 0.22 * k * pixel) / 5;
                        if (beside == 0) beside = light;
                        if (light > most) { most = light; at = x; }
                    }
                    if (most > 1.4 * beside) bad.Add(w.Name + " from " + (away / 2).ToString("F0") + " of its radii at " + degrees + " degrees: " + beside.ToString("F0") + " beside it, " + most.ToString("F0") + " farther out");
                }
        Check.True(bad.Count == 0, bad.Count + " views with a tail brighter away from its world, such as " + string.Join("; ", bad.GetRange(0, Math.Min(3, bad.Count)).ToArray()));
    }

    // From behind, where a tail comes towards you, all its gas lies in front of the world's dark side. As thick as it looks good
    // from the side it burned out to white there and the world was gone: Thessryn's gate flies through that place.
    public static void NoTailHidesItsWorldFromBehind()
    {
        List<string> bad = new List<string>();
        foreach (World w in Worlds())
        {
            if (w.Haze > 10) continue;        // a comet, always lost in its own haze
            foreach (double radii in new double[] { 5, 10, 17, 23, 46, 100 })        // farther off it is a dot in the glow
            {
                double light = Seen(w, 2 * radii, 180, 0, 0);
                if (light >= 255) bad.Add(w.Name + " from " + radii + " of its radii: " + light.ToString("F0"));
            }
        }
        Check.True(bad.Count == 0, "white in front of a world, seen from behind: " + string.Join("; ", bad.ToArray()));
    }

    // The mod walks along the line of sight through a ball as big as the whole tail, and no step of it is shorter than a quarter
    // of what is left shared out over the steps that are left. With few steps along a long thin tail it stepped right over the
    // start, which came out as grain.
    public static void NoTailIsSteppedOver()
    {
        foreach (World w in Worlds())
            foreach (Part p in w.Parts)
            {
                double step = 0.5 * (p.Length * (1 + p.Spread) + p.Width) / p.Steps;
                Check.True(step <= p.Width, w.Name + ": steps of " + step.ToString("F1") + " through a tail " + p.Width + " wide where it starts");
            }
    }
}
