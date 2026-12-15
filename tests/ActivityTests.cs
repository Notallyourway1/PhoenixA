using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PhoenixSky;
using PhoenixTex;

// What plays over a star's face and round its edge, a magnetar's field, and the gas between close pairs.
public static class ActivityTests
{
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    const double Radius = 1e9;
    static readonly string[] Faced = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "dwarf" };

    static Vec3d At(double radiiAway) { return new Vec3d(0.1, -0.05, 1).Normalized * (radiiAway * Radius); }

    static GlowStyle Style(string kind) { return GlowStyles.For(kind, "PHA_" + kind); }

    static void Sound(RecordingMesh m, string what)
    {
        for (int i = 0; i < m.Positions.Count; i++)
        {
            Vec3d p = m.Positions[i];
            Rgba c = m.Colours[i];
            Check.True(!p.IsBad, what + " point " + i);
            Check.True(c.a >= 0 && c.a <= 1 && c.r >= 0 && c.g >= 0 && c.b >= 0 && !float.IsNaN(c.r + c.g + c.b), what + " colour " + i);
            Check.True(!float.IsNaN(m.Us[i] + m.Vs[i]), what + " uv " + i);
        }
        foreach (int[] q in m.Quads)
            foreach (int i in q) Check.True(i >= 0 && i < m.Positions.Count, what + " index " + i);
    }

    // everything that plays on one star, seen from "away" radii
    static RecordingMesh[] Star(string kind, double away, double seconds, float strength)
    {
        GlowStyle s = Style(kind);
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyActivity.Halo(m[0], At(away), Radius, s, Gold, seconds, strength);
        SkyActivity.Fringe(m[1], At(away), Radius, s, Gold, seconds, strength);
        SkyActivity.Boil(m[2], At(away), Pole, Radius, s, Gold, seconds, strength);
        SkyActivity.Arches(m[3], At(away), Pole, Radius, s, Gold, seconds, strength);
        SkyActivity.Flares(m[4], m[5], At(away), Pole, Radius, s, Gold, seconds, strength);
        return m;
    }

    public static void EveryKindStaysSoundFromAnywhere()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 0.5, 1.0, 1.005, 1.05, 1.3, 3, 20, 500, 1e7 })
                foreach (double t in new[] { 0.0, 7.3, 4000.5 })
                    foreach (RecordingMesh m in Star(kind, away, t, 1f)) Sound(m, kind + " from " + away);
    }

    public static void NoStrengthNoActivity()
    {
        foreach (RecordingMesh m in Star("yellow", 3, 5, 0f)) Check.True(m.Positions.Count == 0, "drew with no strength");
    }

    public static void TheHaloHugsTheEdgeAndFadesToNothing()
    {
        foreach (string kind in Faced)
        {
            RecordingMesh m = Star(kind, 4, 3, 1f)[0];
            Check.True(m.Positions.Count > 0, kind + " has a halo");
            Vec3d centre = At(4);
            double limb = Math.Asin(1.0 / 4), widest = 0;
            for (int i = 0; i < m.Positions.Count; i++)
            {
                double a = RecordingMesh.Angle(m.Positions[i], centre);
                widest = Math.Max(widest, a);
                if (a > Math.Atan(2.6 / 4)) Check.True(false, kind + " halo reaches " + a / limb + " limbs out");
            }
            Check.True(widest > limb * 1.2, kind + " halo spills past the edge");
            for (int i = 0; i < m.Positions.Count; i++)
                if (RecordingMesh.Angle(m.Positions[i], centre) > widest * 0.999) Check.Near(m.Colours[i].a, 0, 1e-6);
        }
    }

    public static void TheFringeOnlyShowsOnALargeDisk()
    {
        Check.True(Star("yellow", 4, 1, 1f)[1].Positions.Count > 1000, "close: jets on the limb");
        Check.True(Star("yellow", 2000, 1, 1f)[1].Positions.Count == 0, "far: none");
        Check.True(Star("dwarf", 4, 1, 1f)[1].Positions.Count == 0, "a white dwarf has none");
        double limb = Math.Asin(1.0 / 4);
        foreach (Vec3d p in Star("yellow", 4, 1, 1f)[1].Positions)
        {
            double a = RecordingMesh.Angle(p, At(4)) / limb;
            Check.True(a > 0.98 && a < 1.10, "the fringe stays at the limb, found " + a);
        }
    }

    public static void TheNetworkCoversTheNearSideAndCreeps()
    {
        foreach (string kind in Faced)
        {
            GlowStyle s = Style(kind);
            Check.True(s.Surface != SkySurface.None && s.Boil > 0 && s.Bloom > 0, kind + " boils and blooms");
            RecordingMesh m = Star(kind, 3, 2, 1f)[2], later = Star(kind, 3, 60, 1f)[2];
            Check.True(m.Positions.Count > 0, kind + " has a network");
            foreach (Vec3d p in m.Positions)
                Check.True(RecordingMesh.Angle(p, At(3)) <= Math.Asin(1.004 / 3) + 1e-9, kind + " network leaves the disk");
            bool moved = false;
            for (int i = 0; i < m.Positions.Count && !moved; i++) moved = (m.Positions[i] - later.Positions[i]).Length > Radius * 0.01;
            Check.True(moved, kind + " network stands still");
        }
    }

    public static void ArchesStandClearOfTheFaceAndNeverShowThroughIt()
    {
        foreach (string kind in new[] { "yellow", "orange", "ember", "red" })
        {
            int drawn = 0;
            // from all round: a low arch seen side-on is the one whose glow could sink into the star
            for (double t = 0; t < 400; t += 2.3)
            {
                Vec3d from = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * (2.5 * Radius);
                RecordingMesh m = new RecordingMesh();
                SkyActivity.Arches(m, from, Pole, Radius, Style(kind), Gold, t, 1f);
                foreach (Vec3d p in m.Positions)
                {
                    double out_ = (p - from).Length / Radius;
                    if (!(out_ > 0.99 && out_ < 1.25)) Check.True(false, kind + " arch at " + out_ + " radii, at " + t);
                    drawn++;
                }
            }
            Check.True(drawn > 100, kind + " never shows an arch");
        }
        Check.True(Star("hot", 2.5, 4, 1f)[3].Positions.Count == 0, "no spots, no arches");
    }

    public static void FlaresBlazeUpAndDieAway()
    {
        GlowStyle s = Style("ember");
        double low = 1, high = 0, rise = 0, previous = SkyActivity.FlareEnvelope(s, 0, 0);
        for (double t = 0.1; t < 120; t += 0.1)
        {
            double e = SkyActivity.FlareEnvelope(s, 0, t);
            Check.True(e >= 0 && e <= 1, "envelope " + e);
            low = Math.Min(low, e); high = Math.Max(high, e);
            rise = Math.Max(rise, e - previous);
            previous = e;
        }
        Check.True(low < 0.05 && high > 0.9, "from " + low + " to " + high);
        Check.True(rise > 0.1, "rises sharply");
    }

    // a spot group in full blaze is carried over the star's edge now and then: its light sinks, it is not switched off
    public static void AFlareSinksBehindTheEdgeWithoutABlink()
    {
        foreach (string name in new[] { "PHA_M2", "PHA_M3", "PHA_M4", "PHA_K3" })
            foreach (double away in new[] { 2.5, 9 })
            {
                GlowStyle s = GlowStyles.For(name == "PHA_K3" ? "orange" : "ember", name);
                double last = 0;
                for (double t = 5395; t < 5495; t += 1.0 / 30)
                {
                    RecordingMesh glows = new RecordingMesh();
                    SkyActivity.Flares(new RecordingMesh(), glows, At(away), Pole, Radius, s, Gold, t, 1f);
                    double light = 0;
                    for (int i = 0; i < glows.Colours.Count; i += 4) light += glows.Colours[i].a;
                    Check.True(last - light < 0.06, name + " from " + away + " loses " + (last - light) + " of its light at once, at " + t);
                    last = light;
                }
            }
    }

    // arches and field lines have the same points whether they are hidden or not, so each can be followed
    public static void ArchesAndFieldLinesGoBehindTheStarWithoutABlink()
    {
        foreach (string kind in new[] { "yellow", "ember", "magnetar" })
        {
            GlowStyle s = Style(kind);
            RecordingMesh was = null;
            // a magnetar turns in 3.76 s, and its lines sweep past the star many times faster than any arch moves
            double lasts = kind == "magnetar" ? 0.6 : 8, step = kind == "magnetar" ? 0.001 : 1.0 / 60;
            for (double t = 30; t < 30 + lasts; t += step)
            {
                RecordingMesh m = new RecordingMesh();
                if (kind == "magnetar") SkyActivity.Magnet(m, At(6), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, t, 1f);
                else SkyActivity.Arches(m, At(3), Pole, Radius, s, Gold, t, 1f);
                if (was != null)
                {
                    Check.True(was.Colours.Count == m.Colours.Count, kind + " keeps its points: " + was.Colours.Count + " then " + m.Colours.Count + " at " + t);
                    for (int i = 0; i < m.Colours.Count; i++)
                        if (Math.Abs(was.Colours[i].a - m.Colours[i].a) >= 0.1)
                            Check.True(false, kind + " steps by " + (m.Colours[i].a - was.Colours[i].a) + " at " + t);
                }
                was = m;
            }
        }
    }

    public static void AMagnetarsFieldTurnsAndItsBeamsReachFar()
    {
        GlowStyle s = Style("magnetar");
        RecordingMesh a = new RecordingMesh(), b = new RecordingMesh();
        SkyActivity.Magnet(a, At(300), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
        SkyActivity.Magnet(b, At(300), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.9, 1f);
        Sound(a, "magnetar");
        Sound(b, "magnetar later");
        double far = 0;
        foreach (Vec3d p in a.Positions) far = Math.Max(far, (p - At(300)).Length / Radius);
        Check.True(far > 200 && far < 600, "reaches " + far + " radii");
        Check.True(a.Positions.Count < 20000, "points " + a.Positions.Count);
        bool moved = false;
        for (int i = 0; i < Math.Min(a.Positions.Count, b.Positions.Count) && !moved; i++) moved = (a.Positions[i] - b.Positions[i]).Length > Radius;
        Check.True(moved, "the field stands still");
        // and from inside it
        foreach (double away in new[] { 1.02, 4, 20 })
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Magnet(m, At(away), Pole, Pole, Radius, s, Gold, 2, 1f);
            Sound(m, "magnetar from " + away);
        }
    }

    public static void TheGlowRoundAMagnetarsBeamStaysWiderThanItsCore()
    {
        GlowStyle s = Style("magnetar");
        foreach (double away in new[] { 4.0, 40, 400 })
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Magnet(m, At(away), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
            // the beams come last: at each pole a core strip and then the glow round it, 40 steps of two points each
            int first = m.Positions.Count - 320;
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < 40; i++)
                {
                    int core = first + end * 160 + 2 * i, halo = core + 80;
                    double thin = (m.Positions[core + 1] - m.Positions[core]).Length, wide = (m.Positions[halo + 1] - m.Positions[halo]).Length;
                    Check.True(wide > 2.5 * thin, "from " + away + " radii, step " + i + ": the glow is " + wide / thin + " times the core");
                }
        }
    }

    public static void TheStreamLeavesTheDonorAndWindsInRoundItsPartner()
    {
        Vec3d donor = new Vec3d(1e9, 0, 8e9), taker = new Vec3d(-1e9, 0, 8e9);
        RecordingMesh m = new RecordingMesh();
        SkyActivity.Stream(m, donor, taker, 2.78e8, new Vec3d(0, 1, 0), Gold, 4, 1f);
        Sound(m, "stream");
        double nearDonor = 1e30, nearTaker = 1e30, sideways = 0;
        foreach (Vec3d p in m.Positions)
        {
            nearDonor = Math.Min(nearDonor, (p - donor).Length);
            nearTaker = Math.Min(nearTaker, (p - taker).Length);
            sideways = Math.Max(sideways, p.y);
            Check.True((p - taker).Length < 3.5e9, "a stray point");
        }
        Check.True(nearDonor < 3.2e8 && nearTaker < 2e8, "from " + nearDonor + " to " + nearTaker);
        Check.True(sideways > 2e8, "curves the way the pair turns");
        Sound(Nothing(delegate(RecordingMesh r) { SkyActivity.Stream(r, donor, donor, 1e8, new Vec3d(), Gold, 0, 1f); }), "on top of itself");
    }

    // Zoomed right in on the small black hole, the camera is far closer to it than to the rest of the stream. No glow
    // may be sized by that longer distance: one round the hole itself filled the whole view with a grey wash.
    public static void NoGlowOfTheStreamFillsTheViewFromClose()
    {
        Vec3d taker = new Vec3d(1e6, -5e5, 5.7e6), donor = taker + new Vec3d(2e9, 0, 3e8);
        foreach (double seconds in new[] { 0.0, 4.0, 311.0 })
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Stream(m, donor, taker, 2.78e8, new Vec3d(0, 0, 1), Gold, seconds, 1f);
            foreach (int[] q in m.Quads)
            {
                if (q.All(i => m.Vs[i] == 0.5f)) continue;          // the ribbon: long by nature, its width is held down
                Vec3d middle = (m.Positions[q[0]] + m.Positions[q[1]] + m.Positions[q[2]] + m.Positions[q[3]]) * 0.25;
                double across = q.Max(i => (m.Positions[i] - middle).Length) / middle.Length;
                Check.True(across < 0.2, "a glow spreads " + across + " times its own distance");
            }
        }
    }

    static RecordingMesh Nothing(Action<RecordingMesh> draw)
    {
        RecordingMesh m = new RecordingMesh();
        draw(m);
        Check.True(m.Positions.Count == 0, "drew something");
        return m;
    }

    public static void TheWindFrontStandsBetweenThePairAndBowsRoundTheWeaker()
    {
        Vec3d strong = new Vec3d(-2e9, 0, 3e10), weak = new Vec3d(2.5e9, 0, 3e10);
        RecordingMesh sheet = new RecordingMesh(), glow = new RecordingMesh();
        SkyActivity.Shock(sheet, glow, strong, weak, Gold, 3, 1f);
        Sound(sheet, "front");
        Sound(glow, "front glow");
        double lowest = 1e30, highest = -1e30;
        foreach (Vec3d p in sheet.Positions)
        {
            lowest = Math.Min(lowest, p.x);
            highest = Math.Max(highest, p.x);
        }
        Check.True(lowest > -2e9 + 2e9, "clear of the stronger star, from " + lowest);
        // its tip is 56% of the way across (x = 5.2e8); it bows from there towards the weaker star
        Check.True(highest > 5.2e8 + 0.2 * 4.5e9, "bends round the weaker one, to " + highest);
    }

    // the pairs named in Stars.cfg exist, and each is set on the star that goes round the other
    public static void ClosePairsNameTheStarTheyGoRound()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        int shocks = 0, feeds = 0;
        foreach (CfgNode n in ConfigTests.All("PHOENIX_STAR"))
            foreach (string key in new[] { "shockWith", "feeds" })
            {
                string other = n.Value(key);
                if (other == null) continue;
                Check.True(bodies.ContainsKey(other), "no body " + other);
                Check.True(bodies[n.Value("body")].Node("Orbit").Value("referenceBody") == other, n.Value("body") + " does not orbit " + other);
                if (key == "shockWith") shocks++; else feeds++;
            }
        Check.True(shocks == 1 && feeds == 1, "one of each, got " + shocks + " and " + feeds);
    }

    public static void TheNetworkPictureIsMostlyBlackWithBrightThreads()
    {
        Check.True(Array.IndexOf(StarFaces.Names, "Flecks") >= 0, "painted");
        Check.True(File.Exists(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Stars", "Flecks.png")), "on disk");
        double sum = 0, high = 0;
        int dark = 0;
        const int n = 4000;
        for (int i = 0; i < n; i++)
        {
            double x, y, z;
            PhoenixTex.Maps.Direction(i % 80, i / 80, 80, 50, out x, out y, out z);
            double v = StarFaces.Brightness("Flecks", x, y, z);
            sum += v;
            high = Math.Max(high, v);
            if (v < 0.05) dark++;
        }
        Check.True(sum / n < 0.3 && sum / n > 0.03, "mean " + sum / n);
        Check.True(high > 0.6 && dark > n / 3, "brightest " + high + ", dark " + (double)dark / n);
    }
}
