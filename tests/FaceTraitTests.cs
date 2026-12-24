using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// Every star wears a face of its own, worked out from its name: no two of a kind alike, none unlike its kind.
public static class FaceTraitTests
{
    // the stars of the pack, by name and kind
    static List<KeyValuePair<string, string>> Stars()
    {
        string file = Path.Combine(Path.Combine(Path.Combine(TestPaths.Root, "GameData"), Path.Combine("PhoenixA", "Configs")), "Stars.cfg");
        List<KeyValuePair<string, string>> stars = new List<KeyValuePair<string, string>>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(file), "Stars.cfg").Nodes)
            if (n.Name == "PHOENIX_STAR" && n.Value("corona") != null) stars.Add(new KeyValuePair<string, string>(n.Value("body"), n.Value("corona")));
        Check.True(stars.Count >= 30, "found " + stars.Count + " stars");
        return stars;
    }

    static readonly string[] Faced = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "dust", "dwarf" };

    // how many of the face's traits two stars have far enough apart to tell them by
    static int Apart(GlowStyle a, GlowStyle b)
    {
        int n = 0;
        if (Math.Abs(a.Grain - b.Grain) >= 0.25 * 0.75) n++;
        if (Math.Abs(a.Lanes - b.Lanes) >= 0.25 * 0.9) n++;
        if (Math.Abs(a.Blotch - b.Blotch) >= 0.25 * 0.9) n++;
        if (Math.Abs(a.Stretch - b.Stretch) >= 0.25 * 0.9) n++;
        if (Math.Abs(a.Belt - b.Belt) >= 0.25 * 0.6) n++;
        if (Math.Abs(a.Cap - b.Cap) >= 0.25 * 0.4) n++;
        if (Math.Abs(a.Patchy - b.Patchy) >= 0.25 * 0.6) n++;
        if (a.Spots > 0 && a.SpotHabit != b.SpotHabit) n++;
        return n;
    }

    public static void TwoStarsOfAKindNeverLookAlike()
    {
        List<KeyValuePair<string, string>> stars = Stars();
        int pairs = 0;
        for (int i = 0; i < stars.Count; i++)
            for (int j = i + 1; j < stars.Count; j++)
            {
                if (stars[i].Value != stars[j].Value) continue;
                pairs++;
                GlowStyle a = GlowStyles.For(stars[i].Value, stars[i].Key), b = GlowStyles.For(stars[j].Value, stars[j].Key);
                Check.True(Apart(a, b) >= 2, stars[i].Key + " and " + stars[j].Key + " differ in only " + Apart(a, b) + " traits");
            }
        Check.True(pairs > 20, "pairs of a kind: " + pairs);
    }

    public static void TraitsStayWithinTheirKind()
    {
        foreach (string kind in Faced)
            for (int k = 0; k < 300; k++)
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_test" + k);
                string at = kind + " " + k + ": ";
                Check.True(s.Grain >= 0.7 && s.Grain <= 1.45, at + "grain " + s.Grain);
                Check.True(s.Lanes >= 0.6 && s.Lanes <= 1.5, at + "lanes " + s.Lanes);
                Check.True(s.Blotch >= 0.6 && s.Blotch <= 1.5, at + "blotch " + s.Blotch);
                Check.True(Math.Abs(s.Stretch) <= 0.45, at + "stretch " + s.Stretch);
                Check.True(s.Belt == 0 || (s.Belt >= 0.15 && s.Belt <= 0.6), at + "belt " + s.Belt);
                Check.True(s.BeltLight >= 0 && s.BeltLight <= 0.25 && (s.Belt > 0 || s.BeltLight == 0), at + "belt light " + s.BeltLight);
                Check.True(Math.Abs(s.Cap) <= 0.2, at + "cap " + s.Cap);
                Check.True(s.Patchy >= 0 && s.Patchy <= 0.6, at + "patchy " + s.Patchy);
                Check.True(s.Shear >= 0.08 && s.Shear <= 0.32, at + "shear " + s.Shear);
                Check.True(s.SpotHabit >= 0 && s.SpotHabit <= 3, at + "spot habit " + s.SpotHabit);
            }
    }

    public static void SomeStarsHaveBeltsAndSomeNone()
    {
        int belted = 0, plain = 0;
        for (int k = 0; k < 200; k++)
        {
            if (GlowStyles.For("yellow", "PHA_test" + k).Belt > 0) belted++;
            else plain++;
        }
        Check.True(belted > 80 && plain > 20, belted + " with belts, " + plain + " without");
    }

    public static void TraitsAreTheSameEveryTime()
    {
        foreach (KeyValuePair<string, string> star in Stars())
        {
            GlowStyle a = GlowStyles.For(star.Value, star.Key), b = GlowStyles.For(star.Value, star.Key);
            Check.True(a.Grain == b.Grain && a.Belt == b.Belt && a.Cap == b.Cap && a.SpotHabit == b.SpotHabit && a.Shear == b.Shear, star.Key);
        }
    }

    // ---- what a kind of star does that others do not ----

    // a Wolf-Rayet star and a luminous blue variable are seen through gas streaming off them, which glows; a carbon star and
    // one lost in dust through drifting soot, which darkens them
    public static void OnlyThickWindsVeilTheirStar()
    {
        foreach (string kind in Faced)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            bool glows = kind == "wolf" || kind == "variable", soots = kind == "carbon" || kind == "dust";
            Check.True(glows ? s.Veil > 0.3 && s.Veil <= 1 : soots ? s.Veil < -0.3 && s.Veil >= -1 : s.Veil == 0, kind + " veil " + s.Veil);
            if (s.Veil == 0) continue;
            Check.True(s.VeilReach > 0.2 && s.VeilReach < 1 && s.VeilGrain > 1 && s.VeilSpeed > 0, kind + " veil reaches " + s.VeilReach);
            Check.True(StarImpostor.Reach(s) > 1 + s.VeilReach, kind + "'s square would cut its veil off");
        }
    }

    // a hot star turns so fast that it bulges at the waist, and its poles, nearer its middle, are the hotter for it
    public static void HotStarsBulgeAndShineAtTheirPoles()
    {
        foreach (string kind in Faced)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            bool spun = kind == "hot" || kind == "blue" || kind == "white";
            Check.True(spun ? s.Flat > 0.02 && s.Flat < 0.12 && s.Poles > 0.2 : s.Flat == 0 && s.Poles == 0, kind + " bulge " + s.Flat + ", poles " + s.Poles);
        }
    }

    public static void OnlyTheWhiteDwarfRipples()
    {
        foreach (string kind in Faced)
        {
            double waves = GlowStyles.For(kind, "PHA_" + kind).Waves;
            Check.True(kind == "dwarf" ? waves > 0.1 && waves < 0.4 : waves == 0, kind + " waves " + waves);
        }
    }

    // Its coolest gas alone is tinted, which only the shader can do: where the plain ball is drawn it keeps its own colour
    public static void ABlueVariableIsPeachOnlyWhereItIsCoolest()
    {
        GlowStyle s = GlowStyles.For("variable", "PHA_V1");
        Check.True(s.CoolR > 1.2 && s.CoolB < 0.9, "cool gas " + s.CoolR + ", " + s.CoolG + ", " + s.CoolB);
        Rgba c = SkySurface.Shade(new Rgba(0.86f, 0.90f, 1f, 1f), s, 0.6, 1f);
        Check.True(c.b > 0.9 * c.r, "the plain ball is " + c.r + ", " + c.g + ", " + c.b);
    }

    // ---- the spots follow the traits ----

    static GlowStyle Spotted(int habit, double belt)
    {
        GlowStyle s = GlowStyles.For("orange", "PHA_K9");
        s.SpotHabit = habit;
        s.Belt = belt;
        s.BeltLight = belt > 0 ? 0.1 : 0;
        return s;
    }

    public static void SpotsGatherInTheBelts()
    {
        foreach (double belt in new[] { 0.2, 0.45 })
        {
            GlowStyle s = Spotted(0, belt);
            for (int g = 0; g < SkySurface.SpotGroups(s); g++)
            {
                double latitude, longitude, size;
                SkySurface.SpotPlace(s, g, 100, out latitude, out longitude, out size);
                Check.True(Math.Abs(Math.Abs(latitude) - belt) <= 0.2, "group " + g + " at " + latitude + " for a belt at " + belt);
            }
        }
    }

    public static void SomeStarsHaveSpotsNearThePoles()
    {
        GlowStyle s = Spotted(3, 0.3);
        double highest = 0;
        for (int g = 0; g < SkySurface.SpotGroups(s); g++)
        {
            double latitude, longitude, size;
            SkySurface.SpotPlace(s, g, 100, out latitude, out longitude, out size);
            highest = Math.Max(highest, Math.Abs(latitude));
        }
        Check.True(highest > 0.85, "highest group at " + highest);
    }

    public static void FewBigOrManySmall()
    {
        GlowStyle few = Spotted(1, 0.3), many = Spotted(2, 0.3);
        Check.True(SkySurface.SpotGroups(few) < SkySurface.SpotGroups(many), SkySurface.SpotGroups(few) + " groups against " + SkySurface.SpotGroups(many));
        double big = 0, small = 0, latitude, longitude, size;
        for (int g = 0; g < 4; g++)
        {
            SkySurface.SpotPlace(few, g, 0, out latitude, out longitude, out size);
            big += size;
            SkySurface.SpotPlace(many, g, 0, out latitude, out longitude, out size);
            small += size;
        }
        Check.True(big > 1.8 * small, "few big " + big + ", many small " + small);
    }

    public static void NoStarAsksForMoreSpotsThanTheShaderHolds()
    {
        foreach (string kind in Faced)
            for (int k = 0; k < 100; k++)
                Check.True(3 * SkySurface.SpotGroups(GlowStyles.For(kind, "PHA_test" + k)) <= StarUniforms.MostSpots, kind + " " + k);
    }

    // a group near the equator comes round sooner than one far from it, by the star's own shear
    public static void TheEquatorRunsAhead()
    {
        GlowStyle s = Spotted(0, 0);
        s.SurfaceTurn = 0.001;
        foreach (double shear in new[] { 0.1, 0.3 })
        {
            s.Shear = shear;
            for (int g = 0; g < SkySurface.SpotGroups(s); g++)
            {
                double latitude, one, two, size;
                SkySurface.SpotPlace(s, g, 100, out latitude, out one, out size);
                SkySurface.SpotPlace(s, g, 110, out latitude, out two, out size);
                double turned = Math.IEEERemainder(two - one, 2 * Math.PI), sine = Math.Sin(latitude);
                Check.Near(turned, 2 * Math.PI * 10 * s.SurfaceTurn * (1 - shear * sine * sine), 1e-9);
            }
        }
    }
}
