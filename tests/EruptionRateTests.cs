using System;
using System.Collections.Generic;
using System.Globalization;
using PhoenixSky;

// How often each star throws something off, held against what is counted on real stars of its kind (docs\design.md says where
// the numbers come from). A real one takes hours or years to run out and ours seconds: each star runs in a time-lapse of its
// own. What can be true all the same is how many are on their way out at a time: how long one takes over how long until the next.
public static class EruptionRateTests
{
    const double SunRadius = 6.957e8, Day = 86400;

    class Star
    {
        public string Name, Kind;
        public double Radius, Every, Lasts;         // metres, ten times the pack's; days; days
        public GlowStyle Glow;
        public double AtOnce { get { return Math.Min(SkyEruptions.MostAtOnce, Lasts / Every); } }
    }

    static List<Star> stars;

    // the pack's stars that throw anything off, as the plugin reads them (PhoenixSky.LoadStars)
    static List<Star> Stars
    {
        get
        {
            if (stars != null) return stars;
            Dictionary<string, double> radii = new Dictionary<string, double>();
            foreach (CfgNode b in ConfigTests.All("Body"))
                if (b.Value("name") != null && b.Node("Properties") != null && b.Node("Properties").Value("radius") != null)
                    radii[b.Value("name")] = b.Node("Properties").Number("radius");
            stars = new List<Star>();
            foreach (CfgNode n in ConfigTests.All("PHOENIX_STAR"))
            {
                GlowStyle s = GlowStyles.For(n.Value("corona"), n.Value("body"));
                if (!(s.Eruptions > 0)) continue;
                Star star = new Star { Name = n.Value("body"), Kind = n.Value("corona"), Radius = 10 * radii[n.Value("body")], Glow = s,
                                       Every = n.Number("eruptsEvery"), Lasts = n.Number("eruptionLasts") };
                s.Eruptions = SkyEruptions.AtOnce(star.Every, star.Lasts);
                stars.Add(star);
            }
            Check.True(stars.Count == 29, "stars that throw something off: " + stars.Count);
            return stars;
        }
    }

    static Star Of(string name)
    {
        foreach (Star s in Stars) if (s.Name == "PHA_" + name) return s;
        throw new Exception("no star " + name);
    }

    static double MeanDuration(GlowStyle s)
    {
        double sum = 0;
        int n = 0;
        foreach (Eruption e in Thrown(s, 200)) { sum += e.Duration; n++; }
        return sum / n;
    }

    // the first so many eruptions of a star, each once, looked at often enough to miss none of a second or more
    static List<Eruption> Thrown(GlowStyle s, int many)
    {
        List<Eruption> found = new List<Eruption>();
        HashSet<string> seen = new HashSet<string>();
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        for (double t = 0; found.Count < many; t += 0.9)
        {
            Check.True(t < 400000, "only " + found.Count + " eruptions in " + t + " s");
            int n = SkyEruptions.Under(s, t, under);
            for (int i = 0; i < n; i++) if (seen.Add(under[i].Seed + ":" + under[i].Kind)) found.Add(under[i]);
        }
        return found;
    }

    // ---- the real numbers ----

    // days from one to the next on real stars of each kind, from .. to
    static double[] Counted(string kind)
    {
        switch (kind)
        {
            case "hot": return new[] { 0.7, 7 };            // new streams in the winds of O stars
            case "blue": return new[] { 120.0, 2500 };      // outbursts of fast turning B stars: two a year, early ones; one in five years, late ones
            case "wolf": return new[] { 0.005, 0.05 };      // a clump of a Wolf-Rayet wind for each time it crosses the star's radius
            case "variable": return new[] { 50.0, 220 };    // P Cygni's shells
            case "supergiant": return new[] { 1500.0, 8000 };   // Betelgeuse's knots; VY Canis Majoris in its busiest years, faster
            case "yellow": return new[] { 1 / 6.0, 2 };     // the Sun, from its busiest years to its quietest
            case "white": return new[] { 0.5, 30 };         // hardly any magnetism in the cooler ones, next to none in the hotter
            case "orange": return new[] { 0.2, 100 };       // dwarfs like the Sun; giants a few a year
            case "ember": return new[] { 1 / 63.0, 1 / 1.4 };   // Proxima's flares, from the smallest seen to the big ones
            case "red": return new[] { 60.0, 500 };         // with their pulsation
            case "carbon": return new[] { 40.0, 500 };      // a puff with every pulsation
        }
        throw new Exception("no count for " + kind);
    }

    // how fast it leaves such a star, km/s, from .. to
    static double[] Speeds(Star s)
    {
        bool giant = s.Radius > 10 * SunRadius;
        switch (s.Kind)
        {
            case "hot": return new[] { 500.0, 2500 };
            case "wolf": return new[] { 1000.0, 2500 };
            case "variable": return new[] { 150.0, 300 };
            case "supergiant": return new[] { 10.0, 30 };
            case "red": case "carbon": return new[] { 5.0, 35 };
            case "orange": return giant ? new[] { 50.0, 200 } : new[] { 300.0, 600 };
        }
        return new[] { 300.0, 600 };
    }

    public static void TheConfigTellsWhatRealStarsDo()
    {
        foreach (Star s in Stars)
        {
            double[] every = Counted(s.Kind);
            Check.True(s.Every >= every[0] && s.Every <= every[1], s.Name + " (" + s.Kind + ") erupts every " + s.Every + " days");
            if (s.Kind == "blue")
            {
                // their outbursts build up and fade, 28 and 51 days in the middle; they do not run out
                Check.True(s.Lasts > 40 && s.Lasts < 120, s.Name + "'s outbursts last " + s.Lasts + " days");
                continue;
            }
            double[] speed = Speeds(s);
            double way = (1.1 * s.Glow.WindReach - 1) * s.Radius, km = way / (s.Lasts * Day) / 1000;
            Check.True(km >= speed[0] && km <= speed[1], s.Name + " (" + s.Kind + ") throws at " + km + " km/s");
        }
    }

    public static void TheStarsDifferAsRealOnesDo()
    {
        // the closest thing to home is a quiet sun: some two a day
        Check.True(Of("Y1").Every > 0.35 && Of("Y1").Every < 0.7, "Y1: every " + Of("Y1").Every + " days");
        // the one that is forever flaring goes off far more often than the two that are not
        Check.True(Of("M2").Every < 0.5 * Of("M3").Every && Of("M2").Every < 0.5 * Of("M4").Every, "the restless red dwarf is the most restless");
        // the small S-star is of a later type than its neighbours: outbursts are ten times as rare
        Check.True(Of("S5").Every > 5 * Of("S1").Every, "S5: every " + Of("S5").Every + " days, S1 every " + Of("S1").Every);
        // nothing is as calm as a white star with no magnetism to speak of, nor as busy as a Wolf-Rayet star
        foreach (Star s in Stars)
        {
            if (s.Kind != "wolf") Check.True(s.AtOnce < Of("D3").AtOnce && s.AtOnce < Of("D4").AtOnce, s.Name + " is busier than a Wolf-Rayet star");
            if (s.Name != "PHA_A1") Check.True(s.AtOnce > Of("A1").AtOnce, s.Name + " is calmer than the white star");
        }
    }

    // ---- what is drawn ----

    public static void AsManyAreOnTheirWayAsRoundTheRealStar()
    {
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        foreach (Star s in Stars)
        {
            double lasts = MeanDuration(s.Glow), length = 700 * lasts / s.AtOnce, step = 0.37 * lasts;
            double sum = 0;
            int all = 0;
            for (double t = 0; t < length; t += step, all++) sum += SkyEruptions.Under(s.Glow, t, under);
            double mean = sum / all;
            Check.True(Math.Abs(mean / s.AtOnce - 1) < 0.13, s.Name + ": " + mean + " under way, really " + s.AtOnce);
        }
    }

    // every one is seen from its first moment to its last, however it is looked for: none is cut off half way, none starts half way
    public static void NoneIsCutShort()
    {
        const double Step = 0.23;
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        foreach (string name in new[] { "D3", "C1", "M2", "Y1", "D1" })
        {
            GlowStyle s = Of(name).Glow;
            Dictionary<string, Eruption> last = new Dictionary<string, Eruption>();
            for (double t = 0; t < 9000; t += Step)
            {
                int n = SkyEruptions.Under(s, t, under);
                Dictionary<string, Eruption> now = new Dictionary<string, Eruption>();
                for (int i = 0; i < n; i++)
                {
                    Eruption e = under[i], before;
                    string key = e.Seed + ":" + e.Kind;
                    now.Add(key, e);
                    if (last.TryGetValue(key, out before)) Check.Near(e.Age - before.Age, Step, 1e-6);
                    else Check.True(t < 1 || e.Age <= Step + 1e-6, name + ": one appears at " + t + " that is " + e.Age + " s old already");
                }
                foreach (KeyValuePair<string, Eruption> b in last)
                    if (!now.ContainsKey(b.Key)) Check.True(b.Value.Duration - b.Value.Age <= Step + 1e-6, name + ": one stops at " + t + ", " + b.Value.Age + " s into " + b.Value.Duration);
                last = now;
            }
        }
    }

    // looked at again, or backwards, a moment is the same
    public static void AMomentIsAlwaysTheSame()
    {
        Eruption[] one = new Eruption[SkyEruptions.Lanes], two = new Eruption[SkyEruptions.Lanes];
        GlowStyle s = Of("D1").Glow;
        List<string> first = new List<string>();
        for (int i = 0; i < 400; i++)
        {
            int n = SkyEruptions.Under(s, 37.7 * i, one);
            first.Add(n + ":" + (n > 0 ? one[0].Seed + ":" + one[0].Age.ToString("R", CultureInfo.InvariantCulture) : ""));
        }
        for (int i = 399; i >= 0; i--)
        {
            int n = SkyEruptions.Under(s, 37.7 * i, two);
            string again = n + ":" + (n > 0 ? two[0].Seed + ":" + two[0].Age.ToString("R", CultureInfo.InvariantCulture) : "");
            Check.True(again == first[i], "moment " + i + ": " + first[i] + ", then " + again);
        }
    }

    // They come at random: often two close together, and now and then none for long. (With hardly any rest between them, as round a
    // Wolf-Rayet star, there is no room for that.)
    public static void TheyKeepNoBeat()
    {
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        foreach (Star s in Stars)
        {
            if (s.AtOnce > 1.5) continue;
            double lasts = MeanDuration(s.Glow), gapMean = lasts / s.AtOnce, step = 0.12 * lasts;
            SortedSet<double> starts = new SortedSet<double>();
            for (double t = 0; t < 250 * gapMean; t += step)
            {
                int n = SkyEruptions.Under(s.Glow, t, under);
                for (int i = 0; i < n; i++) starts.Add(Math.Round(t - under[i].Age, 3));
            }
            double last = double.NaN, sum = 0, squares = 0, longest = 0;
            int gaps = 0, soon = 0;
            foreach (double at in starts)
            {
                if (!double.IsNaN(last)) { double g = at - last; gaps++; sum += g; squares += g * g; longest = Math.Max(longest, g); if (g < 0.3 * gapMean) soon++; }
                last = at;
            }
            double mean = sum / gaps, spread = Math.Sqrt(Math.Max(0, squares / gaps - mean * mean));
            Check.True(gaps > 150, s.Name + ": " + gaps + " gaps");
            Check.True(spread > 0.7 * mean && spread < 1.8 * mean, s.Name + ": one every " + mean + " s, give or take " + spread);
            Check.True(longest > 3 * mean && soon > gaps / 8, s.Name + ": the longest rest is " + longest / mean + " times the mean, " + soon + " of " + gaps + " come close together");
        }
    }

    // ---- how fast and how big they are ----

    static List<Eruption> Many(GlowStyle s, int kind)
    {
        List<Eruption> all = new List<Eruption>();
        for (int seed = 1; seed <= 3000; seed++) all.Add(SkyEruptions.Make(s, kind, seed));
        return all;
    }

    // The Sun's clouds leave at 450 km/s on average, most at some 350, a few at a thousand and more: a lopsided spread, even on a scale of
    // times (a log-normal one).
    public static void TheirSpeedsSpreadAsOnTheSun()
    {
        foreach (int kind in new[] { SkyEruptions.Rope, SkyEruptions.Lift, SkyEruptions.Jet, SkyEruptions.Blobs, SkyEruptions.Bubble })
        {
            double mean = 0, logs = 0, squares = 0;
            int fast = 0, slow = 0, n = 0;
            foreach (Eruption e in Many(Of("Y1").Glow, kind))
            {
                Check.True(e.Speed >= 0.4 && e.Speed <= 3, "a speed of " + e.Speed);
                mean += e.Speed; logs += Math.Log(e.Speed); squares += Math.Log(e.Speed) * Math.Log(e.Speed);
                if (e.Speed > 1.5) fast++;
                if (e.Speed < 0.65) slow++;
                n++;
            }
            mean /= n; logs /= n;
            double spread = Math.Sqrt(squares / n - logs * logs);
            Check.True(mean > 0.93 && mean < 1.07, "kind " + kind + " leaves at " + mean + " times its star's pace");
            Check.True(spread > 0.33 && spread < 0.46, "kind " + kind + ": spread " + spread);
            Check.True(fast > 0.06 * n && fast < 0.17 * n && slow > 0.12 * n && slow < 0.30 * n, "kind " + kind + ": " + fast + " fast and " + slow + " slow of " + n);
        }
    }

    // what falls back is held by the star: it goes at about the pace that takes it as high as it gets
    public static void WhatFallsBackKeepsItsPace()
    {
        foreach (int kind in new[] { SkyEruptions.Spray, SkyEruptions.Surge, SkyEruptions.Failed })
            foreach (Eruption e in Many(Of("M2").Glow, kind)) Check.True(e.Speed >= 0.74 && e.Speed <= 1.26, "kind " + kind + " at " + e.Speed);
    }

    // Many small and middling ones, few great ones; and the great ones are the faster, more often than not
    public static void GreatOnesAreRareAndFast()
    {
        List<Eruption> all = Many(Of("Y1").Glow, SkyEruptions.Rope);
        List<double> sizes = new List<double>();
        double fastBig = 0, fastSmall = 0;
        int big = 0, small = 0, great = 0;
        foreach (Eruption e in all)
        {
            Check.True(e.Size >= 0.45 && e.Size <= 1.9, "a size of " + e.Size);
            sizes.Add(e.Size);
            if (e.Size > 1.4) great++;
        }
        sizes.Sort();
        double middle = sizes[sizes.Count / 2];
        Check.True(middle > 0.88 && middle < 1.02, "the middling one is " + middle);
        Check.True(great > 0.05 * all.Count && great < 0.16 * all.Count, great + " great ones of " + all.Count);
        foreach (Eruption e in all)
            if (e.Size > sizes[sizes.Count * 3 / 4]) { fastBig += e.Speed; big++; }
            else if (e.Size < sizes[sizes.Count / 4]) { fastSmall += e.Speed; small++; }
        Check.True(fastBig / big > 1.25 * fastSmall / small, "great ones leave at " + fastBig / big + ", small ones at " + fastSmall / small);
    }

    // the faster a star's gas, the sooner it is gone: a Wolf-Rayet star's in seconds, a supergiant's slow and stately
    public static void GiantsAreSlowAndHotStarsQuick()
    {
        double wolf = MeanDuration(Of("D3").Glow), hot = MeanDuration(Of("D1").Glow), sun = MeanDuration(Of("Y1").Glow), giant = MeanDuration(Of("M1").Glow);
        Check.True(wolf < hot && hot < 0.85 * sun && sun < 0.7 * giant, "they last " + wolf + ", " + hot + ", " + sun + " and " + giant + " s");
        foreach (Star s in Stars)
        {
            double lasts = MeanDuration(s.Glow);
            Check.True(lasts > 4 && lasts < 60, s.Name + "'s last " + lasts + " s");
        }
    }

    // What moves inside an eruption keeps the pace of its star too: at the same point of its life it looks the same round a giant and round a
    // star like the Sun, it only takes longer to get there. (Drops fell down a supergiant's loops as fast as down the Sun's.)
    public static void AGiantsGasFallsSlowly()
    {
        Vec3d pole = new Vec3d(0.2, 1, -0.1).Normalized, centre = new Vec3d(0.1, 0.2, 1).Normalized * (9 * 5e8);
        GlowStyle sun = GlowStyles.For("yellow", "PHA_Y1"), giant = GlowStyles.For("yellow", "PHA_Y1");
        giant.WindSpeed = 0.18;
        foreach (int kind in new[] { SkyEruptions.Lift, SkyEruptions.Spray, SkyEruptions.Surge, SkyEruptions.Failed, SkyEruptions.Bubble })
            foreach (double life in new[] { 0.42, 0.6 })
            {
                RecordingMesh[] one = Inside(sun, kind, life, pole, centre), two = Inside(giant, kind, life, pole, centre);
                double most = 0;
                for (int m = 0; m < one.Length; m++)
                {
                    Check.True(one[m].Positions.Count == two[m].Positions.Count, "kind " + kind + ": " + one[m].Positions.Count + " points and " + two[m].Positions.Count);
                    for (int i = 0; i < one[m].Positions.Count; i++) most = Math.Max(most, (one[m].Positions[i] - two[m].Positions[i]).Length / 5e8);
                }
                Check.True(most < 0.02, "kind " + kind + " at " + life + " differs by " + most + " radii between a giant and a sun");
            }
    }

    // The threads of a rope that wind about each other, and the glow that runs through the loops left standing after it, keep that pace as well.
    // (They went by the clock: twice as fast as all else at a supergiant, half as fast at a Wolf-Rayet star.)
    public static void AGiantsRopesTurnSlowly()
    {
        Vec3d pole = new Vec3d(0.2, 1, -0.1).Normalized, centre = new Vec3d(0.1, 0.2, 1).Normalized * (9 * 5e8);
        GlowStyle sun = GlowStyles.For("yellow", "PHA_Y1");
        foreach (double wind in new[] { 0.18, 2.0 })
            foreach (bool left in new[] { false, true })
            {
                GlowStyle other = GlowStyles.For("yellow", "PHA_Y1");
                other.WindSpeed = wind;
                RecordingMesh[] young = Turned(sun, 1, left, pole, centre), old = Turned(sun, 6, left, pole, centre), same = Turned(other, 6, left, pole, centre);
                double moved = Apart(young, old, left), off = Apart(old, same, left);
                Check.True(moved > 0.03, (left ? "loops" : "a rope") + ": moves by " + moved);
                Check.True(off < 0.02 * moved, (left ? "loops" : "a rope") + " in a wind of " + wind + " differs by " + off + ", and moves by " + moved);
            }
    }

    // a rope half way through its life, or the loops it leaves, after so many seconds of a star like the Sun's
    static RecordingMesh[] Turned(GlowStyle s, double age, bool left, Vec3d pole, Vec3d centre)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh() };
        Eruption e = SkyEruptions.At(SkyEruptions.Make(s, SkyEruptions.Rope, 5), left ? 0.85 : 0.5);
        e.Arcade = left;
        e.Age = age / e.Pace;
        SkyEruptions.Draw(m[0], m[1], centre, pole, new Vec3d(1, 0, 0), 5e8, s, new Rgba(1f, 0.8f, 0.5f, 1f), e, 1);
        return m;
    }

    // how far the points of two are apart at most, in radii; or, for what stands still, how different their light is
    static double Apart(RecordingMesh[] one, RecordingMesh[] two, bool light)
    {
        double most = 0;
        for (int m = 0; m < one.Length; m++)
        {
            Check.True(one[m].Positions.Count == two[m].Positions.Count, one[m].Positions.Count + " points and " + two[m].Positions.Count);
            for (int i = 0; i < one[m].Positions.Count; i++)
                most = Math.Max(most, light ? Math.Abs(one[m].Colours[i].a - two[m].Colours[i].a) : (one[m].Positions[i] - two[m].Positions[i]).Length / 5e8);
        }
        return most;
    }

    static RecordingMesh[] Inside(GlowStyle s, int kind, double life, Vec3d pole, Vec3d centre)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh() };
        Eruption e = SkyEruptions.At(SkyEruptions.Make(s, kind, 5), life);
        e.Arcade = false;
        SkyEruptions.Draw(m[0], m[1], centre, pole, new Vec3d(1, 0, 0), 5e8, s, new Rgba(1f, 0.8f, 0.5f, 1f), e, 1);
        return m;
    }

    // ---- the config's two numbers ----

    public static void TwoNumbersMakeARate()
    {
        Check.Near(SkyEruptions.AtOnce(0.5, 0.2), 0.4, 1e-12);
        Check.Near(SkyEruptions.AtOnce(4, 6), 1.5, 1e-12);
        foreach (double nonsense in new[] { 0, -1, double.NaN, double.PositiveInfinity })
        {
            Check.Near(SkyEruptions.AtOnce(nonsense, 0.2), 0, 0);
            Check.Near(SkyEruptions.AtOnce(0.5, nonsense), 0, 0);
        }
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        GlowStyle none = GlowStyles.For("yellow", "PHA_Y1");
        none.Eruptions = SkyEruptions.AtOnce(0, 5);
        for (double t = 0; t < 3000; t += 1.7) Check.True(SkyEruptions.Under(none, t, under) == 0, "a star told to throw nothing off does at " + t);
        // more than three at a time are never drawn, however many the numbers ask for
        GlowStyle wild = GlowStyles.For("yellow", "PHA_Y1");
        wild.Eruptions = SkyEruptions.AtOnce(1e-9, 1000);
        double sum = 0;
        int all = 0;
        for (double t = 0; t < 6000; t += 1.7, all++) sum += SkyEruptions.Under(wild, t, under);
        Check.True(sum / all > 0.85 * SkyEruptions.MostAtOnce && sum / all < 3, "a wild star has " + sum / all + " under way");
    }

    // a star of a kind that throws nothing off keeps quiet, and one the config says nothing about does as its kind does
    public static void EachKindHasARateOfItsOwn()
    {
        foreach (string quiet in new[] { "dust", "magnetar", "dwarf", "hole" }) Check.Near(GlowStyles.For(quiet, "PHA_x").Eruptions, 0, 0);
        foreach (Star s in Stars)
        {
            double own = GlowStyles.For(s.Kind, "Another star").Eruptions;
            Check.True(own > 0.03 && own <= SkyEruptions.MostAtOnce, s.Kind + " by itself has " + own + " under way");
        }
    }

    // The flares on their faces come when they always came: they are not thrown off, and nothing about them was changed.
    public static void FlaresComeWhenTheyDid()
    {
        Flash("yellow", "PHA_Y1", 0, 39.32, 93.59, 147.86);
        Flash("yellow", "PHA_Y1", 1, 32.31, 77.16, 122.01);
        Flash("orange", "PHA_K1", 0, 18.80, 47.83, 76.86);
        Flash("orange", "PHA_R1", 1, 12.10, 40.42, 68.75);
        Flash("ember", "PHA_M2", 0, 2.95, 18.00, 33.05);
        Flash("ember", "PHA_M4", 1, 14.42, 36.47, 58.53);
        Flash("red", "PHA_R2", 0, 6.29, 41.97, 77.64);
        Flash("carbon", "PHA_C1", 1, 3.03, 73.43, 143.83);
    }

    static void Flash(string kind, string body, int group, params double[] times)
    {
        GlowStyle s = GlowStyles.For(kind, body);
        foreach (double t in times)
        {
            Check.True(SkyActivity.FlareEnvelope(s, group, t - 0.1) < 0.05, body + " group " + group + " flares before " + t);
            Check.True(SkyActivity.FlareEnvelope(s, group, t + 0.6) > 0.9, body + " group " + group + " does not flare at " + t);
        }
    }
}
