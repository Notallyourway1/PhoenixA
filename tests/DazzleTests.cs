using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hlsl;
using PhoenixSky;

// How a star comes out of its own glare as one zooms in on it: from afar it is a dazzling point, from near by a ball with a face of its own. Each
// notch of the wheel brings one nearer by the same share of the way, and a star grows some one and a half times. Told by its size on the screen,
// nothing changed for six notches (4 to 45 pixels), and then all of it at once: seven tenths within a single one.
// What is seen is put together here as on the screen: what the star shader paints, by its own text, and all that the lens lays over it.
public static class DazzleTests
{
    const double Tan = 0.57735026919, Depth = 6e5, Notch = 1.5, Point = 4.3 / 540;      // the map looks up and down 30 degrees; sizes in half heights
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized, North = new Vec3d(0, 1, 0);
    static readonly Func<float, float, float>[] Pictures = { SkyTextures.Glow, SkyTextures.Needle, SkyTextures.Hex, SkyTextures.Disc, SkyTextures.RingGhost, SkyTextures.Burst };
    static readonly double[] Rings = { 0.04, 0.2, 0.4, 0.6, 0.75, 0.9, 1.05, 1.12, 1.25 };      // where one looks, in radii from its middle
    const int Within = 6, Around = 24;                                                          // the first six of them are on its face

    class Star { public string Body; public Rgba Colour; public GlowStyle Style; public double Luminosity, Radius; }

    // every star of the pack with a face of its own
    static List<Star> Stars()
    {
        CfgNode all = CfgNode.Parse(File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Stars.cfg")), "Stars.cfg");
        List<CfgNode> bodies = new List<CfgNode>();
        all.Find("Body", bodies);
        List<Star> stars = new List<Star>();
        foreach (CfgNode n in all.Nodes)
        {
            if (n.Name != "PHOENIX_STAR" || n.Value("corona") == null) continue;
            string body = n.Value("body");
            string[] c = n.Value("colour").Split(',');
            GlowStyle s = GlowStyles.For(n.Value("corona"), body);
            if (s.Surface == SkySurface.None) continue;
            stars.Add(new Star { Body = body, Style = s, Colour = new Rgba(Number(c[0]), Number(c[1]), Number(c[2]), 1f), Luminosity = n.Number("luminosity"),
                                 Radius = bodies.Find(b => b.Value("name") == body).Node("Properties").Number("radius") });
        }
        Check.True(stars.Count >= 28, "found " + stars.Count + " stars");
        return stars;
    }

    static float Number(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    // how many of its radii away a star is that big on the screen
    static double Away(double face) { return 1 / Math.Sin(Math.Atan(face * Tan)); }

    static StarUniforms Numbers(Star star, double face, double dazzle)
    {
        StarUniforms u = new StarUniforms();
        Check.True(StarImpostor.Fill(u, new Vec3d(0, 0, Away(face) * star.Radius), North, Pole, star.Radius, star.Style, star.Colour, 100, 1f, 1f, dazzle), star.Body + " is drawn");
        return u;
    }

    static RecordingMesh[] Lens(Star star, double face, double strength = -1, double radius = -1, double aside = 0, double shows = 1, double blinded = 0)
    {
        RecordingMesh[] m = new RecordingMesh[6];
        for (int i = 0; i < m.Length; i++) m[i] = new RecordingMesh();
        double distance = Away(face) * star.Radius;
        if (strength < 0) strength = SkyFlare.Strength(star.Luminosity, distance, star.Radius);
        SkyFlare.Draw(new FlareLayers { Glow = m[0], Needle = m[1], Hex = m[2], Disc = m[3], Ring = m[4], Burst = m[5] },
                      new FlareView { Forward = new Vec3d(0, 0, 1), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0), TanHalfHeight = Tan, Aspect = 16.0 / 9, Blinded = blinded },
                      Way(aside) * distance, star.Style, star.Colour, 100, (float)strength, Depth, radius < 0 ? star.Radius : radius, shows);
        return m;
    }

    // from the camera to where a star stands: so many half screen heights to the right of the middle
    static Vec3d Way(double aside) { return new Vec3d(aside * Tan, 0, 1).Normalized; }

    // what the lens adds "impact" radii from the middle of a star that big, "angle" round it: red, green, blue
    static double[] Added(RecordingMesh[] lens, double face, double impact, double angle)
    {
        double away = Away(face), sine = Math.Min(0.999, impact / away), side = sine / Math.Sqrt(1 - sine * sine);
        double[] light = new double[3];
        for (int i = 0; i < lens.Length; i++) lens[i].Paint(light, new Vec3d(side * Math.Cos(angle), side * Math.Sin(angle), 1), 1e30, Pictures[i], false);
        return light;
    }

    static double Bright(double[] c) { return 0.30 * c[0] + 0.59 * c[1] + 0.11 * c[2]; }

    // The colour of each ring round the middle of a star that big, on average all round, as the screen shows it. (Its finest grain comes out only as one
    // draws near, and is no part of this.) lens: how bright the lens's own light is at most in each
    static double[][] Seen(Star star, double face, out double[] lens)
    {
        ShaderRun shader = ShaderRun.Now;
        shader.Give(Numbers(star, face, SkyFlare.Dazzle(face)));
        Fn.Pixel = 1 / (540 * face);
        RecordingMesh[] over = Lens(star, face);
        double[][] seen = new double[Rings.Length][];
        lens = new double[Rings.Length];
        for (int r = 0; r < Rings.Length; r++)
        {
            seen[r] = new double[3];
            for (int a = 0; a < Around; a++)
            {
                double angle = 2 * Math.PI * (a + 0.37 * r) / Around;
                double[] add = Added(over, face, Rings[r], angle);
                F4 c = shader.At(Away(face), Rings[r], angle);
                for (int i = 0; i < 3; i++) seen[r][i] += Math.Max(0, Math.Min(1, c[i] + add[i])) / Around;
                lens[r] = Math.Max(lens[r], Bright(add));
            }
        }
        return seen;
    }

    // how far two such pictures of its face are apart
    static double Apart(double[][] one, double[][] two)
    {
        double apart = 0, all = 0;
        for (int r = 0; r < Within; r++)
            for (int i = 0; i < 3; i++)
            {
                apart += Rings[r] * Math.Abs(one[r][i] - two[r][i]);
                all += Rings[r];
            }
        return apart / all;
    }

    // one star on the whole way, from a point to a ball of some 300 pixels in radius
    class Walk
    {
        public const int Steps = 4;                // of a notch
        public Star Star;
        public readonly List<double> Size = new List<double>();
        public readonly List<double[][]> Seen = new List<double[][]>();
        public readonly List<double[]> Lens = new List<double[]>();
    }

    static List<Walk> walks;

    static List<Walk> Walks()
    {
        if (walks != null) return walks;
        List<Walk> all = new List<Walk>();
        foreach (Star star in Stars())
        {
            Walk walk = new Walk { Star = star };
            for (double face = Point; face < 300 / 540.0; face *= Math.Pow(Notch, 1.0 / Walk.Steps))
            {
                double[] lens;
                walk.Size.Add(face);
                walk.Seen.Add(Seen(star, face, out lens));
                walk.Lens.Add(lens);
            }
            all.Add(walk);
        }
        return walks = all;
    }

    // no notch of the wheel may do much more than a third of the whole way from the dazzling point to the face
    public static void AFaceComesInOverManyNotches()
    {
        foreach (Walk walk in Walks())
        {
            double[][] end = walk.Seen[walk.Seen.Count - 1];
            double whole = Apart(walk.Seen[0], end);
            Check.True(whole > 0.03, walk.Star.Body + " looks the same from afar as from near by: " + whole);
            for (int i = 0; i + Walk.Steps < walk.Seen.Count; i++)
            {
                double share = (Apart(walk.Seen[i], end) - Apart(walk.Seen[i + Walk.Steps], end)) / whole;
                Check.True(share < 0.45, walk.Star.Body + ": " + share + " of all that changes does so within one notch, from " + 540 * walk.Size[i] + " pixels in radius to "
                                         + 540 * walk.Size[i + Walk.Steps]);
            }
        }
    }

    // by the time its face can be made out, nothing that the lens adds lies over it: a small blazing star with spikes sat in the middle of a dark red one
    public static void NothingOfTheLensLiesOverAFaceOneCanMakeOut()
    {
        foreach (Walk walk in Walks())
            for (int i = 0; i < walk.Size.Count; i++)
                for (int r = 0; r < Within; r++)
                    Check.True(walk.Size[i] < 45 / 540.0 || walk.Lens[i][r] < 0.25, walk.Star.Body + ", " + 540 * walk.Size[i] + " pixels in radius: the lens lays "
                                                                                    + walk.Lens[i][r] + " of white over its face, " + Rings[r] + " of the way out");
    }

    // A ball is drawn larger towards the side of the view than in the middle of it. As much of it is left free there.
    public static void AtTheSideOfTheViewAsMuchOfAFaceIsLeftFree()
    {
        Vec3d up = new Vec3d(0, 1, 0);
        foreach (Star star in Stars())
            foreach (double face in new[] { 0.05, 0.08, 0.12 })
            {
                double angle = 0.85 * Math.Asin(1 / Away(face));                         // well on its face, above and below its middle
                double[] middle = new double[3], side = new double[3];
                RecordingMesh[] there = Lens(star, face, 0.8), here = Lens(star, face, 0.8, -1, 1.3);
                for (int k = -10; k <= 10; k++)
                    foreach (double a in new[] { 0, 1.3 })
                        for (int i = 0; i < there.Length; i++)
                        {
                            Vec3d across = up * (k % 2 == 0 ? 1 : -1) * Math.Cos(0.04 * k) + Vec3d.Cross(up, Way(a)) * Math.Sin(0.04 * k);
                            (a > 0 ? here : there)[i].Paint(a > 0 ? side : middle, Way(a) * Math.Cos(angle) + across * Math.Sin(angle), 1e30, Pictures[i], false);
                        }
                Check.True(Bright(side) < 1.05 * Bright(middle), star.Body + " at " + face + ": " + Bright(side) / 21 + " over it at the side, " + Bright(middle) / 21 + " in the middle");
            }
    }

    // Where a planet hides a star there is no face to leave free: its disc would show as a dark patch on the planet's night side.
    public static void WhatIsHiddenOfAStarLeavesNoHoleInItsGlare()
    {
        foreach (Star star in Stars())
            foreach (double face in new[] { 0.05, 0.08 })
            {
                double[] hole = { 0, 0, 0 }, shows = { 1, 0.5, 0.1 };
                for (int k = 0; k < 3; k++)
                {
                    RecordingMesh[] lens = Lens(star, face, 0.8 * shows[k], -1, 0, shows[k]);
                    for (int a = 0; a < Around; a++) hole[k] += (Bright(Added(lens, face, 1.1, a)) - Bright(Added(lens, face, 0.6, a))) / Around;
                }
                Check.True(hole[0] > 0.01, star.Body + " at " + face + ": left free while all of it is in sight: " + hole[0]);
                Check.True(hole[1] < 0.004 && hole[2] < 0.001, star.Body + " at " + face + ": darker than beside it by " + hole[1] + " with half of it hidden, by " + hole[2] + " with most of it");
            }
    }

    // the light round a star may not stand off its edge as a brighter ring (some have such an edge of their own, dark ones with a bright corona)
    public static void TheGlareRoundAStarIsNoRing()
    {
        ShaderRun shader = ShaderRun.Now;
        foreach (Walk walk in Walks())
            for (int i = 0; i < walk.Size.Count; i += Walk.Steps)
            {
                Star star = walk.Star;
                double face = walk.Size[i];
                double[][] seen = walk.Seen[i];
                shader.Give(Numbers(star, face, SkyFlare.Dazzle(face)));
                Fn.Pixel = 1 / (540 * face);
                double edge = Bright(seen[Within - 1]), own = 0, outside = 0, ownEdge = 0;
                for (int r = Within - 1; r < Rings.Length; r++)
                {
                    double alone = 0;
                    for (int a = 0; a < Around; a++) alone += ShaderRun.Light(shader.At(Away(face), Rings[r], 2 * Math.PI * (a + 0.37 * r) / Around)) / Around;
                    if (r < Within) ownEdge = alone;
                    else
                    {
                        own = Math.Max(own, alone);
                        outside = Math.Max(outside, Bright(seen[r]));
                    }
                }
                Check.True(outside - edge < Math.Max(0, own - ownEdge) + 0.03, star.Body + ", " + 540 * face + " pixels in radius: " + outside + " round it, " + edge
                                                                               + " at its edge; by itself " + own + " and " + ownEdge);
            }
    }

    // what is left of its glow from near by goes round it: with the size a point has, it was a bright spot in the middle of its face
    public static void TheGlowGoesOnRoundAStarHoweverNearItIs()
    {
        foreach (Star star in Stars())
            foreach (double blinded in new[] { 1, SkyFlare.FromACraft })                 // round all of it from a craft as well
                for (double face = 0.15 * blinded; face < 2; face *= 1.3)
                {
                    RecordingMesh[] glow = { Lens(star, face, 1, -1, 0, 1, blinded)[0] };
                    double round = Bright(Added(glow, face, 1.1, 0.4));
                    foreach (double impact in new[] { 0.05, 0.3, 0.6 })
                    {
                        double on = Bright(Added(glow, face, impact, 0.4));
                        Check.True(round > on, star.Body + " at " + face + ": " + on + " on it, " + impact + " of the way out, and " + round + " round it");
                    }
                }
    }

    // The world closest to its sun has one as large as this in its sky, 35 pixels in radius. From there, and from a craft, it blazes; in the map, where one
    // looks at the star itself, its face is all but free at that size.
    public static void FromAWorldOfItsOwnASunGoesOnDazzling()
    {
        const double Face = 35 / 540.0;
        foreach (Star star in Stars())
        {
            double[] middle = new double[2], rays = new double[2];
            RecordingMesh[] point = Lens(star, Face, 0.8, 0);
            double all = 0;
            for (int k = 0; k < 2; k++)
            {
                RecordingMesh[] lens = Lens(star, Face, 0.8, -1, 0, 1, k == 0 ? 1 : SkyFlare.FromACraft);
                middle[k] = Bright(Added(lens, Face, 0.05, 0.4));
                for (int a = 0; a < Around; a++) rays[k] += Bright(Added(new[] { lens[0], lens[5] }, Face, 2, a));
            }
            for (int a = 0; a < Around; a++) all += Bright(Added(new[] { point[0], point[5] }, Face, 2, a));
            Check.True(middle[1] > 0.7 && middle[0] < 0.35, star.Body + ": " + middle[1] + " of white over its middle from a craft, " + middle[0] + " in the map");
            Check.True(rays[1] > 0.7 * all && rays[1] > 1.3 * rays[0], star.Body + ": round it " + rays[1] + " from a craft, " + rays[0] + " in the map, " + all + " round a point");
        }
        // and its face is burnt out for as long
        FlareView map = new FlareView { TanHalfHeight = Tan }, craft = new FlareView { TanHalfHeight = Tan, Blinded = SkyFlare.FromACraft };
        Check.Near(map.Looks(1e9, 2e9), 1, 1e-9);
        Check.Near(craft.Looks(1e9, 2e9), 1 / SkyFlare.FromACraft, 1e-9);
    }

    // most suns are this small in the sky of a world of their own: they dazzle as they always did, with all their rays
    public static void AsSmallAsAPointItDazzlesAsAPointDoes()
    {
        foreach (Star star in Stars())
            foreach (double face in new[] { 0.002, 0.005, 0.008 })
            {
                RecordingMesh[] point = Lens(star, face, 1, 0), now = Lens(star, face, 1);
                for (int i = 0; i < 40; i++)
                {
                    double at = 0.02 + 0.45 * i / 40, angle = 0.3 + 2.399963 * i;           // half screen heights from it
                    double was = Bright(Added(point, face, at / face, angle)), light = Bright(Added(now, face, at / face, angle));
                    Check.True(Math.Abs(light - was) < 0.02 + 0.01 * was, star.Body + " at " + face + ", " + at + " from it: " + light + ", a point has " + was);
                }
            }
    }

    // One that is all but hidden has short rays. They end where they are long, and are not drawn out to the edge of a star wider than that.
    public static void AShortRayEndsWhereItIsLong()
    {
        int corners = 0;
        foreach (Star star in Stars())
            foreach (double strength in new[] { 0.01, 0.05, 1 })
                for (double face = 0.02; face < 0.13; face *= 1.2)
                    foreach (float u in Lens(star, face, strength)[1].Us)
                    {
                        corners++;
                        Check.True(u >= 0 && u <= 1, star.Body + " at " + face + ", " + strength + " bright: a ray is painted at " + u + " of its length");
                    }
        Check.True(corners > 5000, "looked at " + corners);
    }

    // It counts how many times a star has grown: as much between 10 and 20 pixels as between 20 and 40.
    public static void WhatChangesGoesByHowManyTimesAStarHasGrown()
    {
        Check.Near(SkyFlare.Grown(0.01, 0.01, 0.16), 0, 0);
        Check.Near(SkyFlare.Grown(0.04, 0.01, 0.16), 0.5, 1e-9);                   // four times, and four times once more
        Check.Near(SkyFlare.Grown(0.16, 0.01, 0.16), 1, 1e-9);
        Check.Near(SkyFlare.Grown(0.02, 0.01, 0.16) + SkyFlare.Grown(0.08, 0.01, 0.16), 1, 1e-9);
        Check.Near(SkyFlare.Grown(0, 0.01, 0.16), 0, 0);
        Check.Near(SkyFlare.Grown(5, 0.01, 0.16), 1, 0);
        double last = 1;
        for (double face = 0.004; face < 1; face *= 1.1)
        {
            double dazzle = SkyFlare.Dazzle(face);
            Check.True(dazzle <= last && dazzle >= 0, "at " + face + " it dazzles by " + dazzle + ", before that by " + last);
            last = dazzle;
        }
        Check.Near(SkyFlare.Dazzle(0.01), 1, 0);
        Check.Near(SkyFlare.Dazzle(0.5), 0, 0);
        // as much as stars may glare at all; more than all of it makes the lens brighter, but lets none dazzle for longer
        Check.Near(SkyFlare.Dazzle(0.01, 0), 0, 0);
        Check.Near(SkyFlare.Dazzle(0.08, 0.5), 0.5 * SkyFlare.Dazzle(0.08), 1e-12);
        Check.Near(SkyFlare.Dazzle(0.08, 3), SkyFlare.Dazzle(0.08), 0);
        // the same as where its edge is on the screen: 30 degrees off is as far as the map looks up and down
        Check.Near(SkyFlare.Size(1e9, 2e9, Tan), 1, 1e-9);
        Check.Near(SkyFlare.Size(1e9, 1e12, Tan), 1e-3 / Tan, 1e-8);
        Check.True(SkyFlare.Size(1e9, 5e8, Tan) > 5, "from within it");
    }

    static double Mean(Star star, double dazzle)
    {
        const double Face = 0.02;
        ShaderRun shader = ShaderRun.Now;
        shader.Give(Numbers(star, Face, dazzle));
        Fn.Pixel = 1 / (540 * Face);
        double mean = 0;
        for (int r = 0; r < Within; r++)
            for (int a = 0; a < Around; a++) mean += ShaderRun.Light(shader.At(Away(Face), Rings[r], 2 * Math.PI * a / Around)) / (Within * Around);
        return mean;
    }

    // burnt out, every one is all but white, the darkest carbon star too: it stands in its own glare from afar
    public static void EveryStarIsWhiteHotFromAfar()
    {
        foreach (Star star in Stars()) Check.True(Mean(star, 1) > 0.8, star.Body + "'s face is " + Mean(star, 1) + " bright from afar");
    }

    // and the darker its face, the longer that takes: a hot one exposed as long would have none left from near by either
    public static void TheDarkerAFaceTheLongerItIsExposed()
    {
        List<Star> stars = Stars();
        double[] own = new double[stars.Count];
        for (int i = 0; i < own.Length; i++) own[i] = Mean(stars[i], 0);
        int pairs = 0;
        for (int i = 0; i < own.Length; i++)
            for (int j = 0; j < own.Length; j++)
            {
                if (own[i] > own[j] - 0.2) continue;
                pairs++;
                Check.True(stars[i].Style.Burns > stars[j].Style.Burns, stars[i].Body + " (" + own[i] + " bright) is exposed " + stars[i].Style.Burns + " times as long, "
                                                                        + stars[j].Body + " (" + own[j] + ") " + stars[j].Style.Burns);
            }
        Check.True(pairs > 100, "compared " + pairs);
    }

    // Its face as on a plate that was exposed so many times as long: nothing gets darker, the dark parts gain the most, the light round it stays.
    public static void ADazzlingFaceIsExposedForLonger()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 0.01;
        int gained = 0;
        foreach (Star star in Stars())
        {
            StarUniforms plain = Numbers(star, 0.1, 0), burnt = Numbers(star, 0.1, 1), without = Numbers(star, 0.1, 0);
            Check.Near(plain.Spun[3], 1, 0);
            Check.Near(burnt.Spun[3], star.Style.Burns, 1e-6);
            Check.Near(Numbers(star, 0.1, 0.5).Spun[3], Math.Sqrt(star.Style.Burns), 1e-6);
            Check.Near(Numbers(star, 0.1, 7).Spun[3], star.Style.Burns, 1e-6);
            Check.Near(Numbers(star, 0.1, -1).Spun[3], 1, 0);
            Check.True(star.Style.Burns > 2 && star.Style.Burns < 20, star.Body + " is exposed " + star.Style.Burns + " times as long");
            without.Spun[3] = 0;                   // what a material holds that was never told
            double away = Away(0.1);
            foreach (double impact in new[] { 0.05, 0.3, 0.6, 0.85, 1.5, 1.8 })
                for (int a = 0; a < 8; a++)
                {
                    double angle = 2 * Math.PI * (a + 0.3) / 8;
                    shader.Give(plain);
                    F4 one = shader.At(away, impact, angle);
                    shader.Give(without);
                    F4 none = shader.At(away, impact, angle);
                    shader.Give(burnt);
                    F4 two = shader.At(away, impact, angle);
                    for (int i = 0; i < 4; i++)
                    {
                        Check.Near(none[i], one[i], 0);
                        // (at 1.5 radii even the raggedest, the flattest and the one drawn out to a tip have no face left)
                        if (impact > 1.2) Check.Near(two[i], one[i], 0);
                        else Check.True(two[i] >= one[i] - 1e-9 && two[i] < Math.Max(one[i], 1.35), star.Body + ", " + impact + " from its middle: " + one[i] + " becomes " + two[i]);
                    }
                    if (impact < 0.5 && ShaderRun.Light(one) < 0.6)
                    {
                        gained++;
                        Check.True(ShaderRun.Light(two) > ShaderRun.Light(one) + 0.15, star.Body + "'s dark parts stay dark: " + ShaderRun.Light(one) + " becomes " + ShaderRun.Light(two));
                    }
                }
        }
        Check.True(gained > 50, "looked at " + gained + " dark places");
    }

    // Without the shader there is no exposing the ball that is drawn then: as much of its burnt-out self is laid over it, spots and all.
    public static void WithoutTheShaderItsBurntOutSelfIsLaidOverTheFace()
    {
        const double Radius = 1e9;
        Vec3d centre = new Vec3d(0, 0, 12 * Radius);
        foreach (Star star in Stars())
        {
            RecordingMesh ball = new RecordingMesh(), spots = new RecordingMesh(), glare = new RecordingMesh(), half = new RecordingMesh(), none = new RecordingMesh();
            SkySurface.Ball(ball, centre, Pole, Radius, star.Style, star.Colour, 100, 1f);
            SkySurface.Spots(spots, centre, Pole, Radius, star.Style, star.Colour, 100, 1f);
            SkySurface.Glare(glare, centre, Pole, Radius, star.Style, true, star.Colour, 100, 1f, 1);
            SkySurface.Glare(half, centre, Pole, Radius, star.Style, true, star.Colour, 100, 0.8f, 0.5);
            SkySurface.Glare(none, centre, Pole, Radius, star.Style, true, star.Colour, 100, 1f, 0);
            Check.True(none.Quads.Count == 0, "nothing where nothing dazzles");
            Check.True(glare.Quads.Count == ball.Quads.Count && half.Quads.Count == ball.Quads.Count, star.Body + " is covered as far as its ball goes: " + glare.Quads.Count);
            for (int i = 0; i < ball.Positions.Count; i++)
            {
                Check.True((glare.Positions[i] - centre).Length > (ball.Positions[i] - centre).Length, "it lies over the ball");
                Check.True((glare.Positions[i] - centre).Length < (ball.Positions[i] - centre).Length * 1.004, "and close to it");
                Rgba own = ball.Colours[i], hot = glare.Colours[i];
                Check.True(hot.r >= own.r && hot.g >= own.g && hot.b >= own.b && hot.r <= 1 && hot.g <= 1 && hot.b <= 1, star.Body + ": no darker anywhere");
                Check.Near(glare.Colours[i].a, 1 - 1 / star.Style.Burns, 1e-6);
                Check.Near(half.Colours[i].a, 0.8 * (1 - 1 / Math.Sqrt(star.Style.Burns)), 1e-6);
            }
            foreach (Vec3d p in spots.Positions)
            {
                double c = Vec3d.Dot((p - centre).Normalized, centre * (-1 / centre.Length));
                if (c > 0.3) Check.True((p - centre).Length < Radius * 1.004 + 1, star.Body + "'s spots lie under it: " + (p - centre).Length / Radius);
            }
        }
    }

    // The game's balls are as bright at the edge as in the middle. To burn one out never makes it darker, nor its edge redder.
    public static void NoBallOfTheGamesOwnGetsDarkerByIt()
    {
        List<Star> balls = Stars();
        balls.Add(new Star { Body = "PHA_P1", Style = GlowStyles.For("magnetar", "PHA_P1"), Colour = new Rgba(0.80f, 0.84f, 1f, 1f) });
        foreach (Star star in balls)
            foreach (double dazzle in new[] { 0.1, 0.3, 0.6, 1 })
            {
                RecordingMesh glare = new RecordingMesh();
                SkySurface.Glare(glare, new Vec3d(0, 0, 40e6), Pole, 1e6, star.Style, false, star.Colour, 100, 1f, dazzle);
                Rgba own = SkySurface.Shade(star.Colour, star.Style, 1, 1f);
                foreach (double impact in Out)
                {
                    double[] ball = { own.r, own.g, own.b }, seen = { own.r, own.g, own.b };
                    glare.Paint(seen, Towards(impact, 40), 40e6, delegate { return 1f; }, true);
                    for (int i = 0; i < 3; i++)
                        Check.True(seen[i] > ball[i] - 0.004, star.Body + ", dazzling by " + dazzle + ", " + impact + " of the way out: " + seen[0] + " " + seen[1] + " " + seen[2] + " over "
                                                              + ball[0] + " " + ball[1] + " " + ball[2]);
                }
            }
    }

    static readonly double[] Out = { 0.03, 0.3, 0.6, 0.8, 0.9, 0.95, 0.98, 0.99 };              // from the middle of a ball to its edge

    // where one looks at a ball so many of its radii away, "impact" radii from its middle
    static Vec3d Towards(double impact, double away)
    {
        double sine = impact / away;
        return new Vec3d(sine / Math.Sqrt(1 - sine * sine), 0, 1);
    }

    // The light that is laid over a painted face brightens it, and leaves its grain to be seen: there is something left to white nearly everywhere.
    public static void WithoutTheShaderTheLightOverAFaceDoesNotBurnItWhite()
    {
        const double Radius = 1e9;
        double away = Away(100 / 540.0);
        foreach (Star star in Stars())
        {
            RecordingMesh halo = new RecordingMesh();
            SkyActivity.Halo(halo, new Vec3d(0, 0, away * Radius), Radius, star.Style, star.Colour, 100, 1f);
            int white = 0, before = 0, all = 0;
            double added = 0;
            for (double x = -0.88; x < 0.9; x += 0.11)
                for (double y = -0.88; y < 0.9; y += 0.11)
                {
                    double r = Math.Sqrt(x * x + y * y), mu = Math.Sqrt(Math.Max(0, 1 - r * r)), side = Math.Sqrt(1 - r * r / away / away) * away;
                    if (r > 0.9) continue;
                    Rgba c = SkySurface.Shade(star.Colour, star.Style, mu, 1f);
                    double grain = PhoenixTex.StarFaces.Brightness(SkySurface.Textures[star.Style.Surface], x, y, -mu);
                    double[] seen = { c.r * grain, c.g * grain, c.b * grain };
                    all++;
                    if (Math.Min(seen[0], Math.Min(seen[1], seen[2])) > 0.99) before++;
                    double was = Bright(seen);
                    halo.Paint(seen, new Vec3d(x / side, y / side, 1), 1e30, delegate { return 1f; }, false);
                    added += (Bright(seen) - was) / 200;
                    if (Math.Min(seen[0], Math.Min(seen[1], seen[2])) > 0.99) white++;
                }
            Check.True(added > 0.005, star.Body + ": it does brighten it: " + added);
            double[] middle = { 0, 0, 0 };
            halo.Paint(middle, new Vec3d(0.001, 0.0007, 1), 1e30, delegate { return 1f; }, false);
            Check.True(star.Style.Heat < 0.5 || Bright(middle) > 0.06, star.Body + ": the middle of a hot one most of all: " + Bright(middle));
            Check.True(white <= before + 0.02 * all, star.Body + ": plain white over " + white + " of " + all + " places, " + before + " without it");
        }
    }

    // The nearer, the more of its own colour. Near white laid over a dark red face more and more thinly turns it a milky tan on the way; a face that
    // is exposed for longer goes by way of orange and gold, as it does with the shader.
    public static void WithoutTheShaderItGoesByWayOfItsOwnColours()
    {
        const double Radius = 1e9;
        Vec3d centre = new Vec3d(0, 0, 12 * Radius);
        foreach (Star star in Stars())
            foreach (double dazzle in new[] { 0.2, 0.5, 0.8 })
            {
                RecordingMesh glare = new RecordingMesh();
                SkySurface.Glare(glare, centre, Pole, Radius, star.Style, true, star.Colour, 100, 1f, dazzle);
                double n = Math.Pow(star.Style.Burns, dazzle);
                int seen = 0;
                for (int i = 0; i < glare.Positions.Count; i++)
                {
                    double mu = Vec3d.Dot((glare.Positions[i] - centre).Normalized, (glare.Positions[i] * -1).Normalized);
                    if (mu < 0.1) continue;
                    seen++;
                    Rgba own = SkySurface.Shade(star.Colour, star.Style, mu, 1f), hot = glare.Colours[i];
                    Check.Near(hot.r, 1 - Math.Pow(1 - own.r, n), 0.03);
                    Check.Near(hot.g, 1 - Math.Pow(1 - own.g, n), 0.03);
                    Check.Near(hot.b, 1 - Math.Pow(1 - own.b, n), 0.03);
                }
                Check.True(seen > 500, "looked at its face: " + seen);
            }
    }

    // the darker patches of a face as well: over them it comes close to what the shader makes of them
    public static void WithoutTheShaderADarkPatchBurnsOutAsItDoesWithIt()
    {
        const double Radius = 1e9;
        foreach (Star star in Stars())
            foreach (double dazzle in new[] { 0.25, 0.5, 0.75 })
            {
                RecordingMesh glare = new RecordingMesh();
                SkySurface.Glare(glare, new Vec3d(0, 0, 12 * Radius), Pole, Radius, star.Style, true, star.Colour, 100, 1f, dazzle);
                foreach (double impact in new[] { 0.6, 0.93 })                           // its edge is darker by itself, and stays so
                {
                    double[] seen = new double[3], shader = new double[3], patch = new double[3];
                    Rgba own = SkySurface.Shade(star.Colour, star.Style, Math.Sqrt(1 - impact * impact), 1f);
                    for (int i = 0; i < 3; i++)
                    {
                        patch[i] = seen[i] = 0.6 * (i == 0 ? own.r : i == 1 ? own.g : own.b);
                        shader[i] = 1 - Math.Pow(1 - patch[i], Math.Pow(star.Style.Burns, dazzle));
                    }
                    glare.Paint(seen, Towards(impact, 12), 12 * Radius, delegate { return 1f; }, true);
                    for (int i = 0; i < 3; i++)
                        Check.True(Math.Abs(seen[i] - shader[i]) < 0.13, star.Body + ", dazzling by " + dazzle + ", " + impact + " of the way out: " + seen[0] + " " + seen[1] + " " + seen[2]
                                                                         + " in place of " + shader[0] + " " + shader[1] + " " + shader[2]);
                }
            }
    }

    // The magnetar's ball is the game's own, and so are all of them where the faces are switched off. The glare leaves its disc free like any other:
    // that has to be burnt out as well, or a dull ball sits in the middle of the light.
    public static void ABallOfTheGamesOwnIsBurntOutToo()
    {
        const double Radius = 1500;
        Vec3d centre = new Vec3d(0, 0, 40 * Radius);
        RecordingMesh glare = new RecordingMesh(), giant = new RecordingMesh();
        SkySurface.Glare(glare, centre, Pole, Radius, GlowStyles.For("magnetar", "PHA_P1"), false, new Rgba(0.80f, 0.84f, 1f, 1f), 100, 1f, 1);
        Check.True(glare.Quads.Count > 0, "there is something over it");
        foreach (double impact in Out)
        {
            double[] seen = { 0.88, 0.91, 1 };                                           // the game's ball, a pale lilac in the middle of all that light
            glare.Paint(seen, Towards(impact, 40), centre.z, delegate { return 1f; }, true);
            Check.True(seen[0] > 0.97 && seen[1] > 0.97 && seen[2] > 0.97, "white-hot to its edge: " + seen[0] + " " + seen[1] + " " + seen[2] + " at " + impact);
        }
        GlowStyle lumpy = GlowStyles.For("supergiant", "PHA_M1");
        Check.True(lumpy.Lumpy > 0, "a face that is uneven where the plugin draws it");
        SkySurface.Glare(giant, centre, Pole, Radius, lumpy, false, new Rgba(1f, 0.5f, 0.24f, 1f), 100, 1f, 1);
        foreach (Vec3d p in giant.Positions) Check.Near((p - centre).Length, Radius * 1.004, 0.01);
        string face = FaceOfThePlugin();
        int none = face.IndexOf("SkySurface.None"), first = face.IndexOf("SkySurface.Glare("), shader = face.IndexOf("StarImpostor.Fill(");
        Check.True(none > 0 && first > none && first < shader && Handed(face, "SkySurface.Glare(").Contains(" g, false, "), "the plugin does so where it has no face to draw");
        int leaves = face.IndexOf("return 0f;", first);
        Check.True(leaves > first && leaves < shader, "and leaves it at that");
    }

    // The plugin asks by the camera that is drawing, and a star that may not glare in the lens is not burnt out either.
    public static void ThePluginBurnsAFaceOutAsMuchAsItGlares()
    {
        string face = FaceOfThePlugin();
        int asks = face.IndexOf("SkyFlare.Dazzle("), end = asks < 0 ? -1 : face.IndexOf(';', asks);
        Check.True(end > 0, "it asks how much a star dazzles");
        int begins = face.LastIndexOf('\n', asks);
        string line = face.Substring(begins, end - begins);
        Check.True(line.Contains("View(cam).Looks(s.Radius, distance)") && line.Contains("debugMode == 7 ? 0 : settings.FlareLight"), "by the camera's view, and as much as there is glare: " + line.Trim());
        string plugin = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "PhoenixSky.cs"));
        int flares = plugin.IndexOf("void DrawFlares("), view = plugin.IndexOf("static FlareView View(");
        Check.True(view > 0 && plugin.Substring(view, 900).Contains("Blinded = MapView.MapIsEnabled || HighLogic.LoadedScene == GameScenes.TRACKSTATION ? 1 : SkyFlare.FromACraft"),
                   "it tells the map from a flight");
        Check.True(flares > 0 && Handed(plugin.Substring(flares), "SkyFlare.Draw(").EndsWith("f.Radius, strengths[i] / f.Strength)"), "it says how much of a star is in sight");
        int shader = face.IndexOf("StarImpostor.Fill("), painted = face.LastIndexOf("SkySurface.Glare(");
        Check.True(shader > end && painted > face.IndexOf("SkySurface.Spots("), "with the shader and without it");
        foreach (string call in new[] { Handed(face, "StarImpostor.Fill("), Handed(face, "SkySurface.Glare("), Handed(face.Substring(painted), "SkySurface.Glare(") })
            Check.True(call.EndsWith("dazzle)"), "it is handed on: " + call);
        Check.True(Handed(face.Substring(painted), "SkySurface.Glare(").Contains(" g, true, "), "over a face of ours it is as uneven as that");
    }

    static string FaceOfThePlugin()
    {
        string plugin = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "PhoenixSky.cs"));
        int from = plugin.IndexOf("float Face(StarLook star"), to = plugin.IndexOf("SkyLayer FaceLayer(");
        Check.True(from > 0 && to > from, "found where it draws a face");
        return plugin.Substring(from, to - from);
    }

    // a call with all that it is handed
    static string Handed(string text, string call)
    {
        int at = text.IndexOf(call), i = at + call.Length, open = 1;
        for (; open > 0; i++) open += text[i] == '(' ? 1 : text[i] == ')' ? -1 : 0;
        return text.Substring(at, i - at);
    }
}
