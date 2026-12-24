using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PhoenixSky;

// In what order the stars and the gas about them are painted (StarOrder). What is behind a star has to be painted before its face: that
// reaches farther than the plain ball by which the game hides things, and gas painted over it shone through its edge.
public static class StarOrderTests
{
    const double R = 1e9;
    static readonly double[] Away = { 1.1, 1.3, 2, 3, 8, 40, 700 };

    static Vec3d Way(double x, double y) { return new Vec3d(x, y, 1).Normalized; }

    // the point of a line of sight that passes "impact" radii from the star's middle, "farther" radii behind the place where it is nearest to it
    static Vec3d On(Vec3d star, double impact, double angle, double farther)
    {
        Vec3d toward = star.Normalized, right, up;
        SkyShapes.Facing(star, new Vec3d(0, 1, 0), out right, out up);
        double away = star.Length / R, sine = impact / away, cosine = Math.Sqrt(1 - sine * sine);
        Vec3d along = toward * cosine + (right * Math.Cos(angle) + up * Math.Sin(angle)) * sine;
        return along * ((away * cosine + farther) * R);
    }

    static StarOrder Of(params Vec3d[] stars)
    {
        StarOrder order = new StarOrder();
        order.Clear();
        double[] away = new double[stars.Length];
        int[] place = new int[stars.Length];
        for (int i = 0; i < stars.Length; i++) away[i] = stars[i].Length;
        StarImpostor.Order(away, stars.Length, StarOrder.Places, place);
        for (int i = 0; i < stars.Length; i++) order.Add(stars[i], R, place[i]);
        return order;
    }

    // how much of a small piece of gas there is in each part
    static double[] Shares(StarOrder order, Vec3d at)
    {
        List<Vec3d> three = new List<Vec3d> { at, at, at };
        order.Sort(three, new List<int> { 0, 1, 2 });
        double[] shares = new double[order.Parts.Length];
        for (int p = 0; p < shares.Length; p++)
        {
            Check.True(order.Parts[p].Count == 0 || order.Parts[p].Count == 3, "part " + p + " has " + order.Parts[p].Count + " corners of one triangle");
            foreach (int v in order.Parts[p]) shares[p] += Share(order, 3, v) / 3;
        }
        return shares;
    }

    static double Share(StarOrder order, int own, int v) { return v < own ? 1 : order.CopyShare[v - own]; }

    public static void GasBehindAStarIsPaintedBeforeItsFace()
    {
        foreach (double away in Away)
            for (double angle = 0; angle < 6.28; angle += 0.7)
                foreach (double impact in new[] { 0.99, 1.02, 1.07 })
                {
                    Vec3d star = Way(0.2, -0.1) * (away * R);
                    double[] far = Shares(Of(star), On(star, impact, angle, 1.2)), near = Shares(Of(star), On(star, impact, angle, -0.3));
                    Check.True(far[0] > 0.999, "from " + away + " radii, gas behind the edge at " + impact + ": " + far[0] + " of it goes before the face");
                    Check.True(near[StarOrder.Places] > 0.999, "from " + away + " radii, gas before the edge at " + impact + ": " + near[StarOrder.Places] + " of it goes over the face");
                }
    }

    // As it is carried round the edge gas goes over from the one part to the other little by little: all at once it would be seen to
    // go out. And it is never more or less in all.
    public static void ItGoesRoundTheEdgeSmoothly()
    {
        foreach (double away in Away)
        {
            Vec3d star = Way(-0.4, 0.3) * (away * R);
            StarOrder order = Of(star);
            double was = 1;
            bool whole = false, gone = false;
            for (double farther = -0.6; farther < 2.5; farther += 0.005)
            {
                double[] s = Shares(order, On(star, 1.03, 1.9, farther));
                double before = s[StarOrder.Places];
                Check.Near(s[0] + before, 1, 1e-5);
                Check.True(before <= was + 1e-6 && was - before < 0.06, "from " + away + " radii, " + farther + " behind: " + was + " in front, then " + before);
                was = before;
                whole |= before > 0.9999;
                gone |= before < 0.0001;
            }
            Check.True(whole && gone, "from " + away + " radii it is first all in front and then all behind");
        }
    }

    // A star's own point of light is a flat picture through its middle. From far off, where the game draws no ball to hide it, it lies over
    // the whole small face: it must stay there.
    public static void AStarsOwnPointOfLightStaysOnItsFace()
    {
        foreach (double away in new[] { 60.0, 200, 800 })
        {
            Vec3d star = Way(0.5, 0.2) * (away * R), right, up;
            SkyShapes.Facing(star, out right, out up);
            StarOrder order = Of(star);
            foreach (double size in new[] { 0.5, 2, 6 })
            {
                List<Vec3d> at = new List<Vec3d> { star - right * (size * R) - up * (size * R), star + right * (size * R) - up * (size * R),
                                                   star - right * (size * R) + up * (size * R), star + right * (size * R) + up * (size * R) };
                order.Sort(at, new List<int> { 0, 2, 1, 1, 2, 3 });
                Check.True(order.Parts[StarOrder.Places].Count == 6 && order.CopyOf.Count == 0 && order.Parts[0].Count == 0, size + " radii wide, from " + away);
            }
        }
    }

    public static void EachOfSeveralStarsHidesWhatIsBehindIt()
    {
        // a near one, one behind it to the side, and one far behind both
        Vec3d near = Way(0, 0) * (5 * R), next = Way(0.35, 0) * (9 * R), last = Way(0.1, 0.25) * (30 * R);
        StarOrder order = Of(near, next, last);
        int front = StarOrder.Places;
        Check.True(Shares(order, near * 0.5)[front] > 0.999, "before all three");
        Check.True(Shares(order, On(near, 1.03, 0.4, 1.2))[2] > 0.999, "just behind the nearest: after the others, before its face");
        Check.True(Shares(order, On(next, 1.03, 0.4, -0.5))[2] > 0.999, "before the next one, which is behind the nearest");
        Check.True(Shares(order, On(next, 1.03, 0.4, 1.2))[1] > 0.999, "behind the next one");
        Check.True(Shares(order, On(last, 1.03, 0.4, -0.5))[1] > 0.999, "before the last one");
        Check.True(Shares(order, On(last, 1.03, 0.4, 1.2))[0] > 0.999, "behind all three");
        Check.True(Shares(order, Way(-3, 0) * (4 * R))[front] > 0.999, "off to the side it is behind none of them");
        // the gas between a close pair, which one of the two hides and the other does not
        Vec3d one = new Vec3d(-1.5, 0, 12) * R, two = new Vec3d(1.5, 0, 16) * R, between = (one + two) * 0.5;
        Check.True(Shares(Of(one, two), between)[1] > 0.999, "behind the nearer of a pair and before the other");
        // more stars than there are places for: still in front of all, or behind one of the far ones
        StarOrder many = Of(near, next, last, Way(0.2, 0.3) * (40 * R), Way(-0.3, 0.1) * (50 * R));
        Check.True(Shares(many, near * 0.5)[front] > 0.999 && Shares(many, Way(-0.3, 0.1) * (52 * R))[0] > 0.999, "five stars");
    }

    // Whatever is put in several parts is as much in all of them together as it was, at every corner, and stays the same piece.
    public static void NothingIsLostAndNothingTwice()
    {
        Random dice = new Random(7);
        for (int run = 0; run < 60; run++)
        {
            Vec3d[] stars = new Vec3d[run % 6];
            for (int i = 0; i < stars.Length; i++) stars[i] = Way(dice.NextDouble() - 0.5, dice.NextDouble() - 0.5) * ((1.5 + 30 * dice.NextDouble()) * R);
            StarOrder order = Of(stars);
            List<Vec3d> at = new List<Vec3d>();
            List<int> triangles = new List<int>();
            for (int i = 0; i < 90; i++) at.Add(Way(1.4 * dice.NextDouble() - 0.7, 1.4 * dice.NextDouble() - 0.7) * (40 * dice.NextDouble() * R));
            for (int i = 0; i < 50; i++)
            {
                int a = dice.Next(at.Count - 3);
                triangles.AddRange(new[] { a, a + 1, a + 2 });
            }
            order.Sort(at, triangles);
            Check.True(order.CopyOf.Count == order.CopyShare.Count, "every copy has its share");
            // by triangle: the sum at each corner
            Dictionary<string, double[]> sums = new Dictionary<string, double[]>();
            Dictionary<string, int> asked = new Dictionary<string, int>();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                string key = triangles[i] + "," + triangles[i + 1] + "," + triangles[i + 2];
                if (!sums.ContainsKey(key)) { sums[key] = new double[3]; asked[key] = 0; }
                asked[key]++;
            }
            foreach (List<int> part in order.Parts)
                for (int i = 0; i < part.Count; i += 3)
                {
                    int[] own = new int[3];
                    for (int k = 0; k < 3; k++)
                    {
                        int v = part[i + k];
                        own[k] = v < at.Count ? v : order.CopyOf[v - at.Count];
                        Check.True(Share(order, at.Count, v) >= 0 && Share(order, at.Count, v) <= 1, "a share of " + Share(order, at.Count, v));
                    }
                    double[] sum;
                    Check.True(sums.TryGetValue(own[0] + "," + own[1] + "," + own[2], out sum), "a triangle that was not there");
                    for (int k = 0; k < 3; k++) sum[k] += Share(order, at.Count, part[i + k]);
                }
            foreach (KeyValuePair<string, double[]> t in sums)
                for (int k = 0; k < 3; k++) Check.Near(t.Value[k], asked[t.Key], 1e-4);
            if (stars.Length == 0) Check.True(order.Parts[StarOrder.Places].Count == triangles.Count && order.CopyOf.Count == 0, "with no star nothing is sorted");
        }
    }

    // The next frame may have fewer stars and less gas: nothing of the last one is left.
    public static void EachFrameStartsAfresh()
    {
        Vec3d star = Way(0, 0) * (3 * R);
        StarOrder order = Of(star);
        Check.True(Shares(order, On(star, 1.03, 1, 0.12)).Length == StarOrder.Places + 1 && order.CopyOf.Count > 0, "gas right at the edge is in two parts");
        order.Clear();
        Check.True(Shares(order, On(star, 1.03, 1, 1.5))[StarOrder.Places] == 1 && order.CopyOf.Count == 0 && order.Parts[0].Count == 0, "with the star gone it is in front again");
    }

    // A corner that lacks only a hair of being wholly behind a star: numbers as coarse as these add up three shares to a round 3 although that one is a
    // little under 1. It was then looked up among the copies before there were any: a number past the end, or one left there by another layer.
    public static void ACornerAHairShortOfBehindGetsItsCopy()
    {
        Vec3d star = new Vec3d(0, 0, 3 * R);
        double edge = Math.Sqrt(8);
        StarOrder used = Of(star);
        List<Vec3d> many = new List<Vec3d>();
        List<int> all = new List<int>();
        for (int i = 0; i < 300; i++) many.Add(new Vec3d(0.3 * R * (i % 3 - 1), 0.1 * R * (i % 2), (2.6 + 0.002 * i) * R));
        for (int i = 0; i < 300; i++) all.Add(299 - i);
        int hairs = 0;
        for (double hair = 1e-5; hair < 4e-4; hair += 1e-6)
        {
            // what is behind the star begins 0.02 radii past the plane of its edge, and is all there after 0.15 more
            List<Vec3d> at = new List<Vec3d> { new Vec3d(0.2 * R, 0, 5 * R), new Vec3d(-0.2 * R, 0, 5 * R), new Vec3d(0, 0.2 * R, (edge + 0.02 + 0.15 * (1 - hair)) * edge / 3 * R) };
            used.Sort(many, all);
            foreach (StarOrder order in new[] { used, Of(star) })
            {
                order.Sort(at, new List<int> { 0, 1, 2 });
                double[] whole = new double[3];
                foreach (List<int> part in order.Parts)
                    foreach (int v in part)
                    {
                        Check.True(v >= 0 && v < 3 + order.CopyOf.Count, "a hair of " + hair + ": corner " + v + " of 3 and " + order.CopyOf.Count + " copies");
                        whole[v < 3 ? v : order.CopyOf[v - 3]] += Share(order, 3, v);
                        if (v >= 3 && order.CopyShare[v - 3] > 0.9999f) hairs++;
                    }
                foreach (double w in whole) Check.Near(w, 1, 1e-6);
            }
        }
        Check.True(hairs > 50, "only " + hairs + " corners were a hair short");
    }

    // All layers go through the same one, small and large by turns: what it keeps for the next has to grow, and nothing of a larger one may stay.
    public static void LayersOfAnySizeFollowOneAnother()
    {
        Random dice = new Random(11);
        Vec3d near = Way(0.1, 0) * (3 * R), next = Way(-0.2, 0.1) * (9 * R);
        StarOrder order = Of(near, next);
        foreach (int size in new[] { 1, 40, 3, 900, 0, 25, 2000, 60 })
        {
            List<Vec3d> at = new List<Vec3d>();
            List<int> triangles = new List<int>();
            for (int i = 0; i < 3 * size; i++) at.Add(On(i % 2 == 0 ? near : next, 0.9 + 0.4 * dice.NextDouble(), 6.28 * dice.NextDouble(), 1.4 * dice.NextDouble() - 0.6));
            for (int i = 0; i < 6 * size; i++) triangles.Add(dice.Next(at.Count));
            StarOrder fresh = Of(near, next);
            order.Sort(at, triangles);
            fresh.Sort(at, triangles);
            for (int p = 0; p < order.Parts.Length; p++)
            {
                Check.True(order.Parts[p].Count == fresh.Parts[p].Count, size + " triangles after another layer: part " + p + " has " + order.Parts[p].Count + " corners, alone " + fresh.Parts[p].Count);
                for (int i = 0; i < order.Parts[p].Count; i++) Check.True(order.Parts[p][i] == fresh.Parts[p][i], "and the same ones");
            }
            Check.True(order.CopyOf.Count == fresh.CopyOf.Count, "and as many copies");
            for (int i = 0; i < order.CopyOf.Count; i++) Check.True(order.CopyOf[i] == fresh.CopyOf[i] && order.CopyShare[i] == fresh.CopyShare[i], "the same ones");
        }
    }

    // ---- where all that stands among the other layers ----
    static string Source(params string[] path)
    {
        string p = TestPaths.Root;
        foreach (string s in path) p = Path.Combine(p, s);
        return File.ReadAllText(p);
    }

    public static void TheTurnsFollowOneAnother()
    {
        int last = StarOrder.First - 1;
        for (int p = 0; p < StarOrder.Places; p++)
        {
            Check.True(StarOrder.Light(p) > last && StarOrder.Behind(p) > StarOrder.Light(p) && StarOrder.Face(p) > StarOrder.Behind(p),
                       "place " + p + ": the light round it, the gas behind it, its face");
            last = StarOrder.Face(p);
        }
        Check.True(StarOrder.Front > last && StarOrder.Front <= 2500, "and what is before all of them, still under 2501, where the lenses are");
    }

    public static void OnlyGasIsPaintedBetweenTheStars()
    {
        string plugin = Source("src", "plugin", "PhoenixSky.cs");
        int others = 0, late = 0;
        foreach (Match m in Regex.Matches(plugin, @"new SkyLayer\(t, ""([^""]+)""[^;]*?, (2[0-9]{3})(, true)?\)"))
        {
            int queue = int.Parse(m.Groups[2].Value);
            string name = m.Groups[1].Value;
            if (m.Groups[3].Success || queue > 2500) continue;             // painted at the end, over all
            if (name == "star network" || name == "star spots" || name.StartsWith("star face")) continue;  // of a star without the shader: over its plain face
            if (queue > StarOrder.Front) { late++; continue; }
            others++;
            Check.True(queue < StarOrder.First, name + " is painted at " + queue + ", in the middle of the stars");
        }
        Check.True(others >= 14 && late >= 1, "found " + others + " layers before them and " + late + " after");
        foreach (string gas in new[] { "star limb", "corona rays", "corona wisps", "corona loops", "stars", "solar wind", "eruptions", "star gas", "bow shock", "meteors", "star clouds" })
            Check.True(Regex.IsMatch(plugin, @"Gas\(t, """ + gas + @""", "), "\"" + gas + "\" is sorted by what is before and behind the stars");
    }
}
