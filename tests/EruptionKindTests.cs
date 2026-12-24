using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// Many kinds of eruption, each star leaning to its own, at moments of their own, never more than three at once.
public static class EruptionKindTests
{
    const double Radius = 5e8;
    static readonly Vec3d Pole = new Vec3d(0.2, 1, -0.1).Normalized, Meridian = new Vec3d(1, 0, 0);
    static readonly Rgba Tint = new Rgba(1f, 0.8f, 0.5f, 1f);
    static readonly string[] Erupting = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant" };
    static readonly string[] Names = { "rope", "lift", "spray", "surge", "jet", "failed", "blobs", "bubble" };

    // the kinds a star throws over a long while, by how many of each began
    static int[] Thrown(GlowStyle s, double hours)
    {
        int[] count = new int[SkyEruptions.Kinds];
        HashSet<string> seen = new HashSet<string>();
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        for (double t = 0; t < hours * 3600; t += 0.9)
        {
            int n = SkyEruptions.Under(s, t, under);
            for (int i = 0; i < n; i++)
                if (seen.Add(under[i].Seed + ":" + under[i].Kind)) count[under[i].Kind]++;
        }
        return count;
    }

    public static void NeverMoreThanThreeAtOnce()
    {
        Eruption[] under = new Eruption[8];
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            for (double t = 0; t < 20000; t += 0.7)
                Check.True(SkyEruptions.Under(s, t, under) <= 3, kind + " at " + t);
        }
    }

    public static void SometimesTwoOrThreeOverlap()
    {
        Eruption[] under = new Eruption[SkyEruptions.Lanes];
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            if (s.Eruptions < 0.35) continue;           // too calm for that
            int busy = 0, all = 0;
            for (double t = 0; t < 20000; t += 0.7, all++)
                if (SkyEruptions.Under(s, t, under) >= 2) busy++;
            Check.True(busy > all / 100, kind + " has two at once " + busy + " times in " + all);
        }
    }

    public static void EveryStarThrowsManyKinds()
    {
        string file = Path.Combine(Path.Combine(Path.Combine(TestPaths.Root, "GameData"), Path.Combine("PhoenixA", "Configs")), "Stars.cfg");
        int stars = 0;
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(file), "Stars.cfg").Nodes)
        {
            if (n.Name != "PHOENIX_STAR" || n.Value("corona") == null) continue;
            GlowStyle s = GlowStyles.For(n.Value("corona"), n.Value("body"));
            if (!(s.Eruptions > 0)) continue;
            s.Eruptions = SkyEruptions.AtOnce(n.Number("eruptsEvery"), n.Number("eruptionLasts"));
            stars++;
            int kinds = 0, all = 0;
            foreach (int c in Thrown(s, 3)) { if (c > 0) kinds++; all += c; }
            bool sunlike = n.Value("corona") == "yellow" || n.Value("corona") == "orange";
            // (the calmest throw a dozen or two in that time, and those are still of four kinds and more)
            Check.True(kinds >= (sunlike && all > 60 ? 6 : 4), n.Value("body") + " threw " + kinds + " kinds in three hours");
        }
        Check.True(stars > 20, "stars that erupt: " + stars);
    }

    // As many of each kind as the star leans to it. Every star throws a rope now and then, and most of what one like the Sun throws gets
    // away; most of what a red dwarf throws does not.
    public static void EachKindComesAsOftenAsTheStarLeansToIt()
    {
        foreach (string kind in Erupting)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.Eruptions = 1;
            int[] c = Thrown(s, 9);
            double all = 0, mix = 0, away = 0;
            for (int k = 0; k < c.Length; k++) { all += c[k]; mix += s.Mix[k]; if (SkyEruptions.IsBig(k)) away += c[k]; }
            Check.True(all > 600, kind + " threw " + all);
            for (int k = 0; k < c.Length; k++)
            {
                double share = c[k] / all, wanted = s.Mix[k] / mix;
                Check.True(Math.Abs(share - wanted) < 0.015 + 3 * Math.Sqrt(wanted / all), kind + ": " + Names[k] + " " + share + " of all, leaning " + wanted);
            }
            Check.True(c[SkyEruptions.Rope] > 0.02 * all, kind + " threw " + c[SkyEruptions.Rope] + " ropes of " + all);
            Check.True(kind == "ember" ? away < 0.4 * all : away > 0.6 * all, kind + ": " + away + " of " + all + " got away");
        }
    }

    // the big kinds reach out several radii, as a rope does: none of them is a small thing at the edge
    public static void TheBigKindsReachFar()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        foreach (int kind in new[] { SkyEruptions.Lift, SkyEruptions.Jet, SkyEruptions.Blobs, SkyEruptions.Bubble })
        {
            double mean = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                e.Arcade = false;
                double most = 0;
                foreach (double life in new[] { 0.4, 0.55, 0.7, 0.85 }) most = Math.Max(most, Reach(Draw(s, e, Toward(e), life), Toward(e)));
                mean += most / 12;
            }
            Check.True(mean > 3.5, Names[kind] + " reaches " + mean + " radii on average");
        }
    }

    // how much of a picture is lit: the same piece shows more of a full one than of a ragged one
    static double Lit(Func<float, float, float> picture)
    {
        double sum = 0;
        for (int i = 0; i < 64; i++)
            for (int j = 0; j < 64; j++) sum += picture((i + 0.5f) / 64, (j + 0.5f) / 64) / 4096;
        return sum;
    }

    // how much light a mesh puts on the screen: the angle each piece covers, times how much it shows
    static double Light(RecordingMesh m)
    {
        double sum = 0;
        foreach (int[] q in m.Quads)
        {
            Vec3d a = m.Positions[q[0]].Normalized, b = m.Positions[q[1]].Normalized, c = m.Positions[q[2]].Normalized;
            sum += Vec3d.Cross(b - a, c - a).Length * (m.Colours[q[0]].a + m.Colours[q[1]].a + m.Colours[q[2]].a + m.Colours[q[3]].a) / 4;
        }
        return sum;
    }

    // all a kind shows over its life, seen from far off on six sides
    static double Body(GlowStyle s, int kind)
    {
        Vec3d[] eyes = { new Vec3d(1, 0, 0), new Vec3d(-1, 0, 0), new Vec3d(0, 1, 0), new Vec3d(0, -1, 0), new Vec3d(0, 0, 1), new Vec3d(0, 0, -1) };
        double sum = 0, streaks = Lit(SkyTextures.Glow), puffs = Lit(SkyTextures.Puff), bands = Lit((u, v) => SkyTextures.Glow(0.5f, v));
        for (int seed = 1; seed <= 6; seed++)
        {
            Eruption e = SkyEruptions.Make(s, kind, seed);
            e.Arcade = false;
            foreach (Vec3d eye in eyes)
                foreach (double life in new[] { 0.2, 0.35, 0.5, 0.65, 0.8 })
                {
                    Drawn d = Draw(s, e, eye * (-25 * Radius), life);
                    sum += Light(d.Streaks) * streaks + Light(d.Puffs) * puffs + Light(d.Bands) * bands;
                }
        }
        return sum;
    }

    // The big kinds carry a fair share of a rope's light, a tenth or more (a jet, a narrow spire, half as much): not thin
    // lines beside its great cloud, as they first were at a fiftieth. The rope stays the biggest.
    public static void TheBigKindsHaveBody()
    {
        foreach (string star in new[] { "yellow", "hot", "red" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            double rope = Body(s, SkyEruptions.Rope);
            foreach (int kind in new[] { SkyEruptions.Lift, SkyEruptions.Jet, SkyEruptions.Blobs, SkyEruptions.Bubble })
            {
                double share = Body(s, kind) / rope;
                Check.True(share > (kind == SkyEruptions.Jet ? 0.045 : 0.12) && share < 0.8, star + " " + Names[kind] + " carries " + share + " of a rope's light");
            }
        }
    }

    // Every kind is gas: most of what its lines show lies in broad ones, a twelfth of the star's radius and up (of a spray, which is many small
    // jets, more than half). As threads a fiftieth wide, a surge or a failed eruption was bent wire, and a spray was loose dots.
    public static void EruptionsAreGasNotWire()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
        {
            double broad = 0, all = 0;
            for (int seed = 1; seed < 9; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                e.Arcade = false;
                foreach (double life in new[] { 0.35, 0.5, 0.65 })
                {
                    RecordingMesh m = Draw(s, e, Toward(e), life).Bands;
                    foreach (int[] q in m.Quads)
                    {
                        double one = (m.Positions[q[1]] - m.Positions[q[0]]).Length, two = (m.Positions[q[3]] - m.Positions[q[2]]).Length;
                        double light = (one + two) * (m.Positions[q[2]] - m.Positions[q[0]]).Length * (m.Colours[q[0]].a + m.Colours[q[2]].a);
                        all += light;
                        if (one + two > 2 * Radius / 12) broad += light;
                    }
                }
            }
            Check.True(all > 0 && broad > (kind == SkyEruptions.Spray ? 0.55 : 0.70) * all, Names[kind] + ": " + broad / all + " of its lines' light is in broad ones");
        }
    }

    // the two kinds a kind of star throws most, over many stars of it; not counting ropes, which every star throws
    static int[] Favourites(string kind)
    {
        int[] count = new int[SkyEruptions.Kinds];
        for (int k = 0; k < 12; k++)
        {
            int[] c = Thrown(GlowStyles.For(kind, "PHA_test" + k), 1);
            for (int i = 0; i < c.Length; i++) count[i] += c[i];
        }
        count[SkyEruptions.Rope] = -1;
        int one = 1, two = 2;
        if (count[two] > count[one]) { one = 2; two = 1; }
        for (int i = 3; i < count.Length; i++)
            if (count[i] > count[one]) { two = one; one = i; }
            else if (count[i] > count[two]) two = i;
        return new[] { one, two };
    }

    static void Leans(string kind, int a, int b)
    {
        int[] f = Favourites(kind);
        Check.True((f[0] == a || f[0] == b) && (f[1] == a || f[1] == b), kind + " throws most " + Names[f[0]] + " and " + Names[f[1]]);
    }

    public static void LeaningsFollowTheKind()
    {
        // a red dwarf's own field holds most of what it throws up; swollen stars puff; hot winds let go of clump after clump
        Check.True(Favourites("ember")[0] == SkyEruptions.Failed, "a red dwarf's eruptions fail");
        foreach (string giant in new[] { "red", "supergiant" }) Leans(giant, SkyEruptions.Bubble, SkyEruptions.Lift);
        foreach (string puffing in new[] { "carbon", "variable" }) Leans(puffing, SkyEruptions.Bubble, SkyEruptions.Blobs);
        Leans("hot", SkyEruptions.Blobs, SkyEruptions.Jet);
        foreach (string clumpy in new[] { "wolf", "blue" }) Leans(clumpy, SkyEruptions.Blobs, SkyEruptions.Bubble);
    }

    // ---- each kind as it is drawn ----

    class Drawn
    {
        public RecordingMesh Streaks = new RecordingMesh(), Puffs = new RecordingMesh(), Bands = new RecordingMesh();
        public IEnumerable<RecordingMesh> All { get { yield return Streaks; yield return Puffs; yield return Bands; } }
    }

    static Drawn Draw(GlowStyle s, Eruption e, Vec3d centre, double life)
    {
        Drawn d = new Drawn();
        e = SkyEruptions.At(e, life);
        RecordingMesh soft = new RecordingMesh();
        SkyEruptions.Draw(soft, d.Puffs, centre, Pole, Meridian, Radius, s, Tint, e, 1f);
        d.Bands = GasLines.Part(soft, true);
        d.Streaks = GasLines.Part(soft, false);
        return d;
    }

    // how far out the visible part reaches, in radii
    static double Reach(Drawn d, Vec3d centre)
    {
        double most = 0;
        foreach (RecordingMesh m in d.All)
            for (int i = 0; i < m.Positions.Count; i++)
                if (m.Colours[i].a > 0.03f) most = Math.Max(most, (m.Positions[i] - centre).Length / Radius);
        return most;
    }

    static readonly Vec3d Side = new Vec3d(0.1, 0.2, 1).Normalized * (9 * Radius);

    // the star seen from above where the eruption leaves it, at a slant
    static Vec3d Toward(Eruption e)
    {
        Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), side = Vec3d.Cross(foot, Pole);
        if (side.Length < 1e-3) side = Vec3d.Cross(foot, Meridian);
        return (foot * -1 + side.Normalized * 0.8).Normalized * (9 * Radius);
    }

    public static void AJetLeavesNearAPole()
    {
        GlowStyle s = GlowStyles.For("hot", "PHA_D1");
        for (int seed = 1; seed < 60; seed++)
            Check.True(Math.Abs(SkyEruptions.Make(s, SkyEruptions.Jet, seed).Latitude) >= 1.0, "jet " + seed);
    }

    // It is brightest near its foot and thins away to nothing: no end of it is to be seen.
    public static void AJetHasNoEndToBeSeen()
    {
        foreach (string star in new[] { "hot", "blue", "yellow", "ember" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int seed = 1; seed < 9; seed++)
            {
                Eruption e = SkyEruptions.Make(s, SkyEruptions.Jet, seed);
                Vec3d centre = NearBy(e);
                RecordingMesh m = Draw(s, e, centre, 0.5).Bands;
                List<List<int>> lines = GasLines.Of(m).FindAll(line => line.Count > 40);       // (those of the dome it comes out of have fewer points)
                double tall = 0;
                foreach (List<int> line in lines)
                    foreach (int i in line) tall = Math.Max(tall, (GasLines.Middle(m, i) - centre).Length / Radius - 1);
                float foot = 0, end = 0;
                foreach (List<int> line in lines)
                    foreach (int i in line)
                    {
                        double high = ((GasLines.Middle(m, i) - centre).Length / Radius - 1) / tall;
                        if (high < 0.3) foot = Math.Max(foot, m.Colours[i].a);
                        if (high > 0.88) end = Math.Max(end, m.Colours[i].a);
                    }
                Check.True(foot > 0.05 && end < 0.028 * foot, star + "'s jet " + seed + " is " + foot + " bright near its foot, " + end + " at its end");
            }
        }
    }

    // how high its light stands above the face on the whole, in radii
    static double Height(Drawn d, Vec3d centre)
    {
        double sum = 0, light = 0;
        foreach (RecordingMesh m in d.All)
            foreach (int[] q in m.Quads)
            {
                Vec3d a = m.Positions[q[0]], b = m.Positions[q[1]], c = m.Positions[q[2]], far = m.Positions[q[3]];
                double shows = Vec3d.Cross(b.Normalized - a.Normalized, c.Normalized - a.Normalized).Length * (m.Colours[q[0]].a + m.Colours[q[1]].a + m.Colours[q[2]].a + m.Colours[q[3]].a);
                sum += shows * (((a + b + c + far) * 0.25 - centre).Length / Radius - 1);
                light += shows;
            }
        return sum / light;
    }

    // Its gas goes up, comes down again, and is gone by the end. (The haze it flew in once hung in the air until it all went out, brighter than the gas.)
    public static void ASprayFallsBack()
    {
        foreach (string star in new[] { "ember", "yellow", "wolf" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int seed = 1; seed < 8; seed++)
            {
                Eruption e = SkyEruptions.Make(s, SkyEruptions.Spray, seed);
                Vec3d centre = NearBy(e);
                double young = Height(Draw(s, e, centre, 0.12), centre), high = Height(Draw(s, e, centre, 0.45), centre), low = Height(Draw(s, e, centre, 0.9), centre);
                Check.True(high > 0.2 && young < 0.75 * high && low < 0.85 * high, star + "'s spray " + seed + " stands " + young + ", " + high + ", then " + low + " radii high");
                double most = Light(GasLines.Part(Draw(s, e, centre, 0.5).Streaks, false)), left = Light(GasLines.Part(Draw(s, e, centre, 0.9).Streaks, false));
                Check.True(most > 0 && left < 0.1 * most, star + "'s spray " + seed + " still has " + left / most + " of its haze when most of its gas is down");
            }
        }
    }

    // All of it is back down before the last of its light goes: its last sheets hung in the air until it went out as a whole.
    public static void NoneOfASprayHangsInTheAirAtItsEnd()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        for (int seed = 1; seed < 25; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Spray, seed);
            double all = Light(Draw(s, e, NearBy(e), 0.5).Bands), end = Light(Draw(s, e, NearBy(e), 0.96).Bands);
            Check.True(all > 0 && end < 1e-4 * all, "spray " + seed + " still has " + end / all + " of its gas in the air as it goes out");
        }
    }

    // While a blob comes out of the face its points are drawn together towards its prow, and by rounding the last one may lie a hair beyond it. Its breadth goes by a
    // root, and there that was one of less than nothing: no number, and the tip as broad as anything may be, for one picture out of a hundred.
    public static void ABlobsTipStaysNarrowAsItLeaves()
    {
        GlowStyle s = GlowStyles.For("wolf", "PHA_D4");
        int looked = 0;
        for (int seed = 1; seed < 5; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Blobs, seed);
            for (double life = 0.01; life < 0.7; life += 0.0009)
            {
                RecordingMesh m = Draw(s, e, NearBy(e), life).Bands;
                foreach (List<int> line in GasLines.Of(m))
                {
                    if (line.Count != 16) continue;                         // (its body: the lines of the streamer it flies in have more points)
                    double tip = GasLines.Half(m, line[15]), before = GasLines.Half(m, line[14]);
                    looked++;
                    Check.True(tip < 1.25 * before, "a blob of eruption " + seed + " at life " + life + " is " + tip / Radius + " radii broad at its tip, " + before / Radius + " right before it");
                }
            }
        }
        Check.True(looked > 2000, "only " + looked + " blobs looked at");
    }

    // From farther off a drop is finer than the screen can show, and would twinkle as it flies: it is drawn as fine as can be shown, and fainter by as much.
    public static void NoDropIsFinerThanCanBeShown()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        for (int seed = 1; seed < 9; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Spray, seed);
            double[] light = new double[2];
            int drops = 0;
            for (int k = 0; k < 2; k++)
            {
                RecordingMesh m = Draw(s, e, NearBy(e) * (1 + 2 * k), 0.45).Streaks;
                foreach (List<int> run in m.Ribbons())
                {
                    double broad = GasLines.Half(m, run[0]), away = ((GasLines.Middle(m, run[0]) + GasLines.Middle(m, run[run.Count - 1])) * 0.5).Length;
                    if (run.Count != 2 || broad > 0.07 * Radius) continue;             // (as broad are only the haze it flies in and the flash at its foot)
                    drops++;
                    light[k] += m.Colours[run[0]].a * broad;
                    Check.True(broad > 0.999 * SkyGas.Finest * away, "a drop of spray " + seed + ", " + away / Radius + " radii away, is " + broad / Radius + " radii broad");
                }
            }
            // (some that are beside the star from near by are before its face from far off, where they show less)
            Check.True(drops > 24 && light[1] > 0.8 * light[0] && light[1] < 1.2 * light[0], "the drops of spray " + seed + ", " + drops + " in two views, give " + light[1] / light[0] + " times the light from far off");
        }
    }

    // the star seen from beside an eruption
    static Vec3d NearBy(Eruption e) { return Beside(e, 0.3) * (9 * Radius); }

    public static void AFailedEruptionAndASurgeComeBackDown()
    {
        GlowStyle s = GlowStyles.For("orange", "PHA_K1");
        foreach (int kind in new[] { SkyEruptions.Failed, SkyEruptions.Surge })
            for (int seed = 1; seed < 8; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                double high = Reach(Draw(s, e, NearBy(e), 0.45), NearBy(e)), low = Reach(Draw(s, e, NearBy(e), 0.9), NearBy(e));
                Check.True(high > 1.3 && low < 1 + 0.75 * (high - 1), Names[kind] + " " + seed + " at " + high + " then " + low + " radii");
            }
    }

    // As it sinks its gas runs out of its top, and in the end lies at its feet.
    public static void TheGasOfAFailedEruptionDrainsOutOfItsTop()
    {
        GlowStyle s = GlowStyles.For("orange", "PHA_K1");
        double[] share = new double[2];
        for (int late = 0; late < 2; late++)
        {
            double top = 0, legs = 0;
            for (int seed = 1; seed < 10; seed++)
            {
                Eruption e = SkyEruptions.Make(s, SkyEruptions.Failed, seed);
                RecordingMesh m = Draw(s, e, NearBy(e), late == 1 ? 0.88 : 0.4).Bands;
                foreach (List<int> run in GasLines.Of(m))
                    for (int i = 0; i < run.Count; i++)
                    {
                        double q = Math.Abs(2.0 * i / (run.Count - 1) - 1);         // 0 at its top, 1 at both feet
                        if (q < 0.3) top += m.Colours[run[i]].a;
                        else if (q > 0.6 && q < 0.9) legs += m.Colours[run[i]].a;
                    }
            }
            share[late] = top / legs;
        }
        Check.True(share[1] < 0.6 * share[0], "its top is " + share[0] + " as bright as its legs while it hangs, " + share[1] + " as it sinks");
    }

    public static void ABubbleSwells()
    {
        GlowStyle s = GlowStyles.For("red", "PHA_R2");
        for (int seed = 1; seed < 8; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Bubble, seed);
            double small = Reach(Draw(s, e, Toward(e), 0.25), Toward(e)), big = Reach(Draw(s, e, Toward(e), 0.7), Toward(e));
            Check.True(big > small + 0.3, "bubble " + seed + " from " + small + " to " + big + " radii");
        }
    }

    // Seen from right in front of it, thrown straight at us, whatever a star throws lies round the star; and as the view
    // passes that line (the map turned, or time warp) none of it jumps to the other side. A bubble did: its rim was laid
    // along the way that is up on the screen, which turns over there.
    public static void NothingThrownStraightAtUsJumpsAside()
    {
        List<string> wrong = new List<string>();
        foreach (string star in new[] { "supergiant", "hot" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 5; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    e.Arcade = false;
                    Vec3d axis = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), one = Vec3d.Cross(axis, new Vec3d(0.3, 0.2, 1)).Normalized;
                    Vec3d[] middle = new Vec3d[2];
                    for (int side = 0; side < 2; side++)
                    {
                        double turned = (side == 0 ? -0.5 : 0.5) * Math.PI / 180;
                        Vec3d centre = (axis * Math.Cos(turned) + one * Math.Sin(turned)) * (-60 * Radius);
                        middle[side] = MiddleOfTheLight(Draw(s, e, centre, 0.5), centre);
                    }
                    double jump = (middle[1] - middle[0]).Length / Radius, off = Math.Max(middle[0].Length, middle[1].Length) / Radius;
                    if (jump > 0.3 || kind == SkyEruptions.Bubble && off > 0.3)
                        wrong.Add(star + "'s " + Names[kind] + " " + seed + " lies " + off.ToString("0.00") + " to one side and jumps " + jump.ToString("0.00"));
                }
        }
        Check.True(wrong.Count == 0, wrong.Count + ": " + string.Join("; ", wrong.ToArray()));
    }

    // how far to the side of the star's middle the middle of its light is seen, at the star's distance
    static Vec3d MiddleOfTheLight(Drawn d, Vec3d centre)
    {
        Vec3d sum = new Vec3d(), view = centre.Normalized;
        double light = 0;
        foreach (RecordingMesh m in d.All)
            for (int i = 0; i < m.Positions.Count; i++)
            {
                double along = Vec3d.Dot(m.Positions[i], view);
                if (!(along > 0)) continue;
                sum += (m.Positions[i] * (centre.Length / along) - centre) * m.Colours[i].a;
                light += m.Colours[i].a;
            }
        return light > 0 ? sum * (1 / light) : sum;
    }

    // what of it goes on or off at once, leaps, or changes its light by "step" or more, from one picture to the next
    static string Blinks(Drawn was, Drawn now, double near, double step, double swell = 0.02)
    {
        return GasLines.Blinks(was.Bands, now.Bands, near, step, swell) ?? GasLines.Blinks(was.Streaks, now.Streaks, near, step, swell) ?? GasLines.Blinks(was.Puffs, now.Puffs, near, step, swell);
    }

    // A loop that lifts off or fails is followed all the way through the fast part of it, 60 pictures a second.
    public static void NoLoopBlinksAsItGoes()
    {
        foreach (string star in new[] { "supergiant", "yellow" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            foreach (int kind in new[] { SkyEruptions.Lift, SkyEruptions.Failed })
                for (int seed = 1; seed < 5; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    double near = (0.04 + 17 / (60 * e.Duration * (e.Arcade ? 0.62 : 1))) * Radius;          // as far as a quick one gets in that time
                    Drawn was = null;
                    for (double life = 0.25; life < 0.75; life += 1 / 60.0 / e.Duration)
                    {
                        Drawn now = Draw(s, e, NearBy(e), life);
                        string wrong = was == null ? null : Blinks(was, now, near, 0.05, 0.05);
                        if (wrong != null) Check.True(false, star + "'s " + Names[kind] + " " + seed + " at " + life.ToString("0.000") + ": " + wrong);
                        was = now;
                    }
                }
        }
    }

    // The glow where a spray or a jet leaves faces the camera, and the star's ball cut it in two along a hard edge: of a jet's bright point nearly half was gone.
    public static void NoGlowAtAFootIsCutInTwoByTheBall()
    {
        foreach (string star in new[] { "yellow", "wolf", "red" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 7; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    e.Arcade = false;
                    Vec3d up = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), one = Vec3d.Cross(up, new Vec3d(0.3, 0.2, 1)).Normalized, two = Vec3d.Cross(up, one);
                    foreach (double turn in new[] { 0.0, 0.35, 0.8, 1.15 })
                        for (double life = 0.1; life < 0.95; life += 0.1)
                        {
                            Vec3d centre = (up * Math.Cos(turn) + (one * Math.Cos(5 * life) + two * Math.Sin(5 * life)) * Math.Sin(turn)) * (-14 * Radius);
                            double hidden = GasLines.Hidden(Draw(s, e, centre, life).Streaks, centre, 1.002 * Radius);
                            // (a loop's own small glows may touch the face where its legs stand on it)
                            Check.True(hidden < (kind == SkyEruptions.Failed || kind == SkyEruptions.Lift ? 0.15 : 0.04), star + "'s " + Names[kind] + " " + seed + " at life " + life + ", "
                                       + turn + " radians from the middle of its face: the ball hides " + hidden + " of its glows");
                        }
                }
        }
    }

    // That glow is drawn before all of the star, so the ball cannot hide it: as its foot goes behind the star's edge it has to go out by itself, and soon.
    public static void TheGlowAtAFootGoesOutRightBehindTheEdge()
    {
        foreach (string star in new[] { "yellow", "wolf", "red" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            foreach (int kind in new[] { SkyEruptions.Spray, SkyEruptions.Jet })
                for (int seed = 1; seed < 7; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    Vec3d up = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), side = Vec3d.Cross(up, new Vec3d(0.3, 0.2, 1)).Normalized;
                    double front = 0, behind = 0;
                    for (double turn = 0; turn < Math.PI; turn += 0.02)
                    {
                        if (turn > 1.3 && turn < 1.75) continue;            // (it may be on either side of the edge)
                        Vec3d centre = (up * Math.Cos(turn) + side * Math.Sin(turn)) * (-9 * Radius);
                        RecordingMesh m = Draw(s, e, centre, 0.15).Streaks;
                        foreach (List<int> run in m.Ribbons())
                        {
                            Vec3d at = (GasLines.Middle(m, run[0]) + GasLines.Middle(m, run[run.Count - 1])) * 0.5;
                            if (run.Count != 2 || at.Length > centre.Length - Radius || Vec3d.Cross(centre, at).Length / at.Length > 0.95 * Radius) continue;
                            if (turn < 1.5) front = Math.Max(front, m.Colours[run[0]].a); else behind = Math.Max(behind, m.Colours[run[0]].a);
                        }
                    }
                    Check.True(front > 0.05 && behind < 0.004, star + "'s " + Names[kind] + " " + seed + ": the glow at its foot is up to " + front + " bright in front of the star, " + behind + " behind it");
                }
        }
    }

    // Where a blob flies nearly at us, its line swings about on the screen with the least move. It must not get thinner and broader with that.
    public static void ABlobThatComesAtUsKeepsItsBreadth()
    {
        GlowStyle s = GlowStyles.For("orange", "PHA_K2");
        for (int seed = 1; seed < 5; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Blobs, seed);
            foreach (double round in new[] { 0.1, 0.6 })
                foreach (double from in new[] { 0.5, 0.6, 0.7, 0.8, 0.82 })
                {
                    Drawn was = null;
                    for (int k = 0; k < 40; k++)
                    {
                        double life = from + k / 200.0 / e.Duration;
                        Drawn now = Draw(s, e, Beside(e, round) * (9 * Radius), life);
                        string wrong = was == null ? null : Blinks(was, now, 0.035 * Radius, 0.05, 0.008);      // (none goes faster than 7 radii a second)
                        if (wrong != null) Check.True(false, "blobs " + seed + " at life " + life + ": " + wrong);
                        was = now;
                    }
                }
        }
    }

    // At the 60 pictures a second it is seen with: nothing in it gets thin or broad for a single picture, or from one to the next. (A line narrows where it
    // turns sharply on the screen. Where it points right at the camera its side flips over as it moves; and one that comes at us swings about with the least
    // move. None of that must be taken for a turn.)
    public static void NothingIsThinOrBroadForOnePicture()
    {
        // moments at which one way to reckon or another did that: star, kind, seed, how far round from right above it, life; and how much of a life to look at
        object[][] moments =
        {
            new object[] { "yellow", SkyEruptions.Lift, 2, 0.44, 0.4889, 0.02 }, new object[] { "yellow", SkyEruptions.Lift, 2, 0.44, 0.3811, 0.02 }, new object[] { "yellow", SkyEruptions.Lift, 3, 1.53, 0.586, 0.02 },
            new object[] { "yellow", SkyEruptions.Failed, 3, 0.44, 0.1037, 0.02 }, new object[] { "ember", SkyEruptions.Rope, 2, 0.44, 0.185, 0.03 }, new object[] { "ember", SkyEruptions.Lift, 3, 0.44, 0.324, 0.03 },
            new object[] { "wolf", SkyEruptions.Rope, 2, 0.44, 0.1064, 0.04 }, new object[] { "wolf", SkyEruptions.Lift, 2, 1.53, 0.17, 0.06 }, new object[] { "wolf", SkyEruptions.Blobs, 2, 1.53, 0.7, 0.3 },
            new object[] { "wolf", SkyEruptions.Spray, 1, 1.53, 0.5, 0.5 }, new object[] { "ember", SkyEruptions.Spray, 3, 1.53, 0.5, 0.5 }
        };
        foreach (object[] m in moments)
        {
            GlowStyle s = GlowStyles.For((string)m[0], "PHA_" + m[0]);
            Eruption e = SkyEruptions.Make(s, (int)m[1], (int)m[2] * 7919);
            e.Arcade = false;
            Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), side = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized;
            Vec3d centre = (foot * Math.Cos((double)m[3]) + side * Math.Sin((double)m[3])) * (-((double)m[3] > 1 ? 9 : 6) * Radius);
            GasLines.Watch watch = new GasLines.Watch(0.2 * Radius);
            for (int picture = (int)(((double)m[4] - (double)m[5]) * 60 * e.Duration); picture < ((double)m[4] + (double)m[5]) * 60 * e.Duration; picture++)
            {
                double life = picture / 60.0 / e.Duration, by = watch.Next(Draw(s, e, centre, life).Bands);
                Check.True(by < 0.02, m[0] + "'s " + Names[e.Kind] + " " + m[2] + " from " + m[3] + " at life " + life + ": a line is " + by + " broader or narrower at once");
            }
        }
    }

    // A blob is as broad as the star is. When it went behind the star's edge as fast as a thread does, all its glow, half of it still beside the star, was
    // out within two pictures.
    public static void WhatIsBroadGoesBehindTheStarSlowly()
    {
        foreach (string star in new[] { "wolf", "hot" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int seed = 1; seed < 4; seed++)
            {
                Eruption e = SkyEruptions.Make(s, SkyEruptions.Blobs, seed);
                Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), side = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized;
                foreach (double angle in new[] { 1.53, 2.06 })
                {
                    Drawn was = null;
                    for (double life = 0.1; life < 0.95; life += 1 / 200.0 / e.Duration)
                    {
                        Drawn now = Draw(s, e, (foot * Math.Cos(angle) + side * Math.Sin(angle)) * (-9 * Radius), life);
                        // (only its light: how a round dot is turned nobody sees, and one that flies straight away from us turns fast)
                        string wrong = was == null ? null : Blinks(was, now, 2 * Radius, 0.035, 0.05);
                        if (wrong != null) Check.True(false, star + "'s blobs " + seed + " from " + angle + " radians at life " + life + ": " + wrong);
                        was = now;
                    }
                }
            }
        }
    }

    // What is thrown straight at the camera would lie across the whole view as it comes past: a good way before that it is gone.
    public static void NothingThrownAtUsFillsTheView()
    {
        int[] near = new int[SkyEruptions.Kinds];
        foreach (string star in new[] { "yellow", "hot", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 4; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    Vec3d centre = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude) * (-4 * Radius);         // the camera stands right over it
                    for (double life = 0.05; life < 1; life += 0.05)
                        foreach (RecordingMesh m in Draw(s, e, centre, life).All)
                            for (int i = 0; i < m.Positions.Count; i++)
                                if (m.Positions[i].Length < 0.2 * centre.Length)
                                {
                                    near[kind]++;
                                    Check.True(m.Colours[i].a < 0.01f, star + "'s " + Names[kind] + " " + seed + " at " + life.ToString("0.00") + " still shows " + m.Colours[i].a + " at " + m.Positions[i].Length / Radius + " radii from the camera");
                                }
                }
        }
        foreach (int big in new[] { SkyEruptions.Rope, SkyEruptions.Lift, SkyEruptions.Jet, SkyEruptions.Blobs, SkyEruptions.Bubble })
            Check.True(near[big] > 100, "only " + near[big] + " points of a " + Names[big] + " came near the camera");
    }

    // a lifting loop leaves the star: it ends far higher than it stood
    public static void ALoopLiftsOff()
    {
        GlowStyle s = GlowStyles.For("supergiant", "PHA_M1");
        for (int seed = 1; seed < 8; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Lift, seed);
            e.Arcade = false;
            double standing = Reach(Draw(s, e, Toward(e), 0.15), Toward(e)), gone = Reach(Draw(s, e, Toward(e), 0.8), Toward(e));
            Check.True(standing < 1.8 && gone > standing + 0.8, "lift " + seed + " from " + standing + " to " + gone + " radii");
        }
    }

    // One of its legs snaps and is left hanging in the air; the other still stands on the star.
    public static void ALiftingLoopLetsGoOfOneFoot()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        for (int seed = 1; seed < 12; seed++)
        {
            Eruption e = SkyEruptions.Make(s, SkyEruptions.Lift, seed);
            e.Arcade = false;
            Vec3d centre = NearBy(e);
            foreach (double life in new[] { 0.4, 0.9 })
            {
                RecordingMesh m = Draw(s, e, centre, life).Bands;
                List<List<int>> loop = GasLines.Of(m).FindAll(run => run.Count == 48);          // (the front ahead of it has fewer points)
                double end = 0, most = 0;
                Check.True(loop.Count > 3, "lift " + seed + " at " + life + " is drawn with " + loop.Count + " lines");
                foreach (List<int> run in loop)
                {
                    double one = (GasLines.Middle(m, run[0]) - centre).Length / Radius - 1, two = (GasLines.Middle(m, run[run.Count - 1]) - centre).Length / Radius - 1;
                    Check.True(Math.Min(one, two) < 0.1 && (life < 0.5 ? Math.Max(one, two) < 0.1 : Math.Max(one, two) > 1), "lift " + seed + " at " + life + " has its feet at " + one + " and " + two + " radii");
                    for (int i = 5; i < 9; i++) end += m.Colours[run[one > two ? i : run.Count - 1 - i]].a / 4;
                    most += GasLines.Most(m, run);
                }
                // (cut off at full light it would look like the end of a cable)
                Check.True(life < 0.5 || end < 0.3 * most, "lift " + seed + "'s loose leg ends at " + end / most + " of its light");
            }
        }
    }

    // after a rope or a lifting loop, a row of low bright loops stands where its feet were
    public static void AnArcadeStandsWhereARopeLeft()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        foreach (int kind in new[] { SkyEruptions.Rope, SkyEruptions.Lift })
            for (int seed = 1; seed < 6; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude);
                int[] low = new int[2], loops = new int[2];
                for (int with = 0; with < 2; with++)
                {
                    e.Arcade = with == 1;
                    Drawn d = Draw(s, e, Toward(e), 0.85);
                    loops[with] = GasLines.Of(d.Bands).FindAll(r => r.Count == 18).Count;
                    for (int i = 0; i < d.Bands.Positions.Count; i++)
                    {
                        Vec3d p = (d.Bands.Positions[i] - Toward(e)) * (1 / Radius);
                        if (d.Bands.Colours[i].a > 0.05f && p.Length < 1.2 && RecordingMesh.Angle(p, foot) < 0.6) low[with]++;
                    }
                }
                Check.True(low[1] > low[0] + 40, Names[kind] + " " + seed + ": " + low[0] + " low lights without, " + low[1] + " with");
                Check.True(loops[1] == loops[0] + 27, Names[kind] + " " + seed + " leaves " + (loops[1] - loops[0]) + " loops: nine, with two finer ones in each");
            }
    }

    public static void NoEruptionOfAnyKindBlinks()
    {
        GlowStyle s = GlowStyles.For("orange", "PHA_K2");
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
            for (int seed = 1; seed < 4; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                e.Arcade = seed % 2 == 0;
                double step = 1.0 / 200 / e.Duration;
                Drawn was = null;
                // frame by frame, 200 a second, for a third of a second from each of these: its start and end, and every
                // point where a kind changes what it does (stands, snaps, stalls, turns back, leaves its arcade), and between
                foreach (double from in new[] { 0.0005, 0.1, 0.2, 0.29, 0.34, 0.4, 0.415, 0.44, 0.5, 0.54, 0.6, 0.615, 0.7, 0.8, 0.9, 1 - 60 * step - 1e-4 })
                for (double life = from, until = Math.Min(1, from + 60 * step); life < until; life += step)
                {
                    if (life == from) was = null;
                    Drawn now = Draw(s, e, Toward(e), life);
                    if (life < 0.003 || life > 0.997)
                        foreach (RecordingMesh m in now.All)
                            foreach (Rgba c in m.Colours)
                                if (!(c.a < 0.06f)) Check.True(false, Names[kind] + " " + seed + " shows " + c.a + " at life " + life);
                    // (none of it goes faster than 5 radii a second)
                    string wrong = was == null ? null : Blinks(was, now, 0.025 * Radius, 0.05);
                    if (wrong != null) Check.True(false, Names[kind] + " " + seed + " at life " + life + ": " + wrong);
                    was = now;
                }
            }
    }

    // the star seen from the side of an eruption's foot, "round" of a half turn round it, a little from above
    static Vec3d Beside(Eruption e, double round)
    {
        Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude);
        Vec3d one = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized, two = Vec3d.Cross(foot, one);
        return (one * Math.Cos(Math.PI * round) + two * Math.Sin(Math.PI * round) - foot * 0.15).Normalized;
    }

    // No stroke of gas begins or ends at its full light: a surge that did stood on the star like a sawn-off log.
    public static void NoBandOfGasIsCutOff()
    {
        foreach (string star in new[] { "supergiant", "yellow", "hot" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 5; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    foreach (double life in new[] { 0.1, 0.3, 0.5, 0.7, 0.9 })
                    {
                        RecordingMesh m = Draw(s, e, Beside(e, 0.25 * seed) * (9 * Radius), life).Bands;
                        foreach (List<int> band in m.Ribbons())
                        {
                            float most = 0, end = Math.Max(m.Colours[band[0]].a, m.Colours[band[band.Count - 1]].a);
                            foreach (int i in band) most = Math.Max(most, m.Colours[i].a);
                            if (most > 0.06f && end > 0.3f * most)
                                Check.True(false, star + " " + Names[kind] + " " + seed + " ends at " + end / most + " of its light, at life " + life);
                        }
                    }
                }
        }
    }

    // Where the line of a band turns sharply on the screen the band narrows: as broad as before, its inner edge ran
    // backwards there and folded it into bright shards.
    public static void NoBandOfGasFoldsOverItself()
    {
        foreach (string star in new[] { "supergiant", "yellow" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
            {
                int folded = 0, all = 0;
                for (int seed = 1; seed < 7; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    foreach (double life in new[] { 0.06, 0.12, 0.2, 0.35, 0.5, 0.65, 0.8 })
                        for (int side = 0; side < 6; side++)
                        {
                            RecordingMesh m = Draw(s, e, Beside(e, side / 6.0) * (8 * Radius), life).Bands;
                            foreach (int[] q in m.Quads)
                            {
                                double shows = Math.Max(m.Colours[q[0]].a, m.Colours[q[2]].a);
                                if (!(shows > 0.03)) continue;
                                all++;
                                // the piece's two long edges, as they are seen: does either run against the way the line goes?
                                Vec3d eye = m.Positions[q[0]].Normalized, one = m.Positions[q[2]] - m.Positions[q[0]], two = m.Positions[q[3]] - m.Positions[q[1]];
                                one = one - eye * Vec3d.Dot(one, eye);
                                two = two - eye * Vec3d.Dot(two, eye);
                                if (Math.Min(Vec3d.Dot(one, one + two), Vec3d.Dot(two, one + two)) < 0 && shows * Math.Max(one.Length, two.Length) > 0.002 * Radius) folded++;
                            }
                        }
                }
                Check.True(folded <= 0.002 * all, star + " " + Names[kind] + ": " + folded + " of " + all + " pieces are folded");
            }
        }
    }

    // How much light lies one piece over another where most does, seen along "eye" from 12 radii off: laid out in squares a
    // twentieth of the star's radius wide. 1 is as bright as the screen gets.
    static double Pile(Drawn d, Vec3d eye, double[] lit)
    {
        const double Square = 0.05;
        Vec3d right = Vec3d.Cross(eye, Math.Abs(eye.y) < 0.9 ? new Vec3d(0, 1, 0) : new Vec3d(1, 0, 0)).Normalized, up = Vec3d.Cross(right, eye);
        Dictionary<long, double> sum = new Dictionary<long, double>();
        int mesh = 0;
        foreach (RecordingMesh m in d.All)
        {
            double full = lit[mesh++];
            foreach (int[] q in m.Quads)
            {
                float a0 = m.Colours[q[0]].a, a1 = m.Colours[q[1]].a, a2 = m.Colours[q[2]].a, a3 = m.Colours[q[3]].a;
                if (Math.Max(Math.Max(a0, a1), Math.Max(a2, a3)) < 0.004f) continue;
                double[] x = new double[4], y = new double[4];
                for (int i = 0; i < 4; i++)
                {
                    Vec3d p = m.Positions[q[i]];
                    double far = Vec3d.Dot(p, eye) / 12;
                    x[i] = Vec3d.Dot(p, right) / far;
                    y[i] = Vec3d.Dot(p, up) / far;
                }
                int along = 1 + (int)Math.Min(24, 1.3 / Square * Math.Max(Far(x, y, 0, 2), Far(x, y, 1, 3)));
                int across = 1 + (int)Math.Min(24, 1.3 / Square * Math.Max(Far(x, y, 0, 1), Far(x, y, 2, 3)));
                for (int i = 0; i < along; i++)
                    for (int j = 0; j < across; j++)
                    {
                        double s = (i + 0.5) / along, t = (j + 0.5) / across;
                        double ux = (1 - t) * (x[2] - x[0]) + t * (x[3] - x[1]), uy = (1 - t) * (y[2] - y[0]) + t * (y[3] - y[1]);
                        double vx = (1 - s) * (x[1] - x[0]) + s * (x[3] - x[2]), vy = (1 - s) * (y[1] - y[0]) + s * (y[3] - y[2]);
                        double px = (1 - s) * ((1 - t) * x[0] + t * x[1]) + s * ((1 - t) * x[2] + t * x[3]);
                        double py = (1 - s) * ((1 - t) * y[0] + t * y[1]) + s * ((1 - t) * y[2] + t * y[3]);
                        double shows = (1 - s) * ((1 - t) * a0 + t * a1) + s * ((1 - t) * a2 + t * a3);
                        long key = ((long)Math.Floor(px / Square) << 32) + (long)Math.Floor(py / Square);
                        double had;
                        sum.TryGetValue(key, out had);
                        sum[key] = had + shows * full * Math.Abs(ux * vy - uy * vx) / (along * across) / (Square * Square);
                    }
            }
        }
        double most = 0;
        foreach (double v in sum.Values) most = Math.Max(most, v);
        return most;
    }

    static double Far(double[] x, double[] y, int a, int b) { return Math.Sqrt((x[a] - x[b]) * (x[a] - x[b]) + (y[a] - y[b]) * (y[a] - y[b])); }

    // Nowhere does so much gas lie in front of more gas that it burns out to a block of white. A rope just born, all its
    // threads on top of one another, was a glaring pillar. (How bright a rope gets hangs on how its threads happen to lie: for a moment one in five
    // is brighter than the rest ever are. So that chance does not decide, many are looked at, and their brightest moments taken together.)
    public static void NoEruptionBurnsOutToWhite()
    {
        // on the whole: rope, lift, spray, surge, jet, failed, blobs, bubble
        double[] white = { 1.7, 1.65, 1.2, 1.33, 1.05, 1.45, 1.15, 1.3 };
        double[] lit = { Lit(SkyTextures.Glow), Lit(SkyTextures.Puff), Lit((u, v) => SkyTextures.Glow(0.5f, v)) };
        foreach (string star in new[] { "supergiant", "hot" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
            {
                bool rope = kind == SkyEruptions.Rope;
                int all = rope ? 10 : 3;
                double sum = 0;
                for (int seed = 1; seed <= all; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    e.Arcade = false;
                    double brightest = 0;
                    foreach (double life in new[] { 0.05, 0.1, 0.15, 0.2, 0.3, 0.45, 0.6, 0.8 })
                        for (int side = 0; side < 2; side++)
                        {
                            Vec3d eye = Beside(e, e.Lean / Math.PI + 0.5 * side);
                            double most = Pile(Draw(s, e, eye * (12 * Radius), life), eye, lit);
                            Check.True(most < (rope ? 2.8 : 1.9), star + " " + Names[kind] + " " + seed + " is " + most + " times as bright as white, at life " + life);
                            brightest = Math.Max(brightest, most);
                        }
                    sum += brightest;
                }
                Check.True(sum / all < white[kind], star + ": the brightest of each " + Names[kind] + " is " + sum / all + " times as bright as white");
            }
        }
    }

    // A blue star's colour is so pale that gas drawn in it burns out to white where it is thick, and is plain grey where it
    // is thin: a jet was a bundle of hard white lines, a bubble a grey ring. Gas in the star's own light has to be of a
    // deeper blue than the star. (Left out here: the cooler gas, which is violet, with less green than red; and the arcs a
    // big loop leaves at its feet, white hot on any star.)
    public static void GasInABlueStarsOwnLightIsBlue()
    {
        GlowStyle s = GlowStyles.For("blue", "PHA_S5");
        List<string> grey = new List<string>();
        foreach (Rgba star in new[] { new Rgba(0.74f, 0.84f, 1f, 1f), new Rgba(0.62f, 0.74f, 1f, 1f), new Rgba(0.87f, 0.91f, 1f, 1f) })
            foreach (int kind in new[] { SkyEruptions.Jet, SkyEruptions.Blobs, SkyEruptions.Bubble, SkyEruptions.Rope })
            {
                double red = 0, blue = 0;
                for (int seed = 1; seed < 6; seed++)
                {
                    Eruption e = SkyEruptions.At(SkyEruptions.Make(s, kind, seed), 0.45);
                    e.Warmth = 0;
                    e.Arcade = false;
                    Drawn d = new Drawn();
                    RecordingMesh soft = new RecordingMesh();
                    SkyEruptions.Draw(soft, d.Puffs, Toward(e), Pole, Meridian, Radius, s, star, e, 1f);
                    d.Bands = GasLines.Part(soft, true);
                    foreach (Rgba c in d.Bands.Colours) if (c.g >= c.r) { red += c.r * c.a; blue += c.b * c.a; }
                }
                if (!(blue > 0 && red / blue < star.r)) grey.Add(Names[kind] + " of a star of red " + star.r + " has " + (red / blue).ToString("0.00"));
            }
        Check.True(grey.Count == 0, string.Join("; ", grey.ToArray()));
    }

    public static void EveryKindIsSoundFromAnywhere()
    {
        Vec3d[] eyes = { new Vec3d(0, 0, 1e4 * Radius), new Vec3d(0.3, 0.1, 3 * Radius), new Vec3d(1.3 * Radius, 0, 0.1 * Radius),
                         new Vec3d(0, 1.2 * Radius, 0.2 * Radius), new Vec3d(-0.05, -0.02, 1.05 * Radius) };
        foreach (string star in new[] { "ember", "hot", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 4; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    e.Arcade = true;
                    foreach (Vec3d eye in eyes)
                        foreach (double life in new[] { 0.01, 0.3, 0.6, 0.99 })
                            Sound(Draw(s, e, eye * -1, life), Names[kind]);
                    // and all through its life from one of them
                    for (double life = 0; life <= 1; life += 0.0137) Sound(Draw(s, e, eyes[1] * -1, life), Names[kind]);
                }
        }
    }

    static void Sound(Drawn d, string what)
    {
        foreach (RecordingMesh m in d.All)
        {
            foreach (Vec3d p in m.Positions)
                Check.True(!double.IsNaN(p.x + p.y + p.z) && !double.IsInfinity(p.x + p.y + p.z), what + " point");
            foreach (Rgba c in m.Colours)
                Check.True(c.a >= 0 && c.a <= 1 && !float.IsNaN(c.r + c.g + c.b), what + " colour " + c.a);
        }
    }

    // Behind the star it is dark, but for as much of a broad glow as still stands beside the star's edge. (Seen at a slant a line is drawn as little as 0.3 as
    // broad as it is; and the threads of a loop go out with the middle of the loop, which may be as broad as the star.)
    public static void NoEruptionShinesThroughTheStar()
    {
        foreach (string star in new[] { "wolf", "yellow", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            int hidden = 0;
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                for (int seed = 1; seed < 5; seed++)
                {
                    Eruption e = SkyEruptions.Make(s, kind, seed);
                    e.Arcade = seed % 2 == 0;
                    Vec3d foot = new SkyWind.Frame(Pole, Meridian).Direction(e.Latitude, e.Longitude), side = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized;
                    foreach (double angle in new[] { 2.06, 2.5, 3.0 })
                        for (double life = 0.05; life < 1; life += 0.05)
                        {
                            Vec3d centre = (foot * Math.Cos(angle) + side * Math.Sin(angle)) * (-9 * Radius);
                            foreach (RecordingMesh m in Draw(s, e, centre, life).All)
                                foreach (List<int> run in m.Ribbons())
                                    for (int i = 0; i < run.Count && (run.Count == 2 || kind == SkyEruptions.Spray || kind == SkyEruptions.Surge || kind == SkyEruptions.Failed || kind == SkyEruptions.Blobs); i++)
                                    {
                                        // (a round dot is two rows of points: its middle is between them)
                                        Vec3d at = run.Count == 2 ? (GasLines.Middle(m, run[0]) + GasLines.Middle(m, run[1])) * 0.5 : GasLines.Middle(m, run[i]);
                                        double aside = Vec3d.Cross(centre, at).Length / at.Length / Radius, broad = GasLines.Half(m, run[i]) * centre.Length / at.Length / Radius;
                                        if (Vec3d.Dot(at, centre) < centre.Length * centre.Length || aside > (run.Count == 2 ? 0.87 : 0.6) || aside > 1 - 0.8 * broad / (run.Count == 2 ? 1 : 0.3)) continue;
                                        hidden++;
                                        if (m.Colours[run[i]].a > 0.004f)
                                            Check.True(false, star + "'s " + Names[kind] + " " + seed + " at life " + life + " shines " + m.Colours[run[i]].a + " bright from behind, " + aside + " radii aside, " + broad + " broad");
                                    }
                        }
                }
            Check.True(hidden > 2000, "only " + hidden + " points of what the " + star + " throws are behind it");
        }
    }

    // a band whose line comes straight at the camera turns over on itself there: a hard-edged bow tie
    public static void NoBandOfAnyKindFoldsOver()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y2");
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
            for (int seed = 1; seed < 5; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                e.Arcade = true;
                foreach (double away in new[] { 4.0, 8, 20 })
                    for (double life = 0.05; life < 1; life += 0.07)
                    {
                        RecordingMesh m = Draw(s, e, new Vec3d(-0.1, 0.05, 1).Normalized * (away * Radius), life).Bands;
                        foreach (int[] q in m.Quads)
                        {
                            if (Math.Max(m.Colours[q[0]].a, m.Colours[q[2]].a) < 0.02f) continue;
                            Vec3d view = ((m.Positions[q[0]] + m.Positions[q[3]]) * 0.5).Normalized;
                            Vec3d a = m.Positions[q[1]] - m.Positions[q[0]], b = m.Positions[q[3]] - m.Positions[q[2]];
                            a = a - view * Vec3d.Dot(a, view);
                            b = b - view * Vec3d.Dot(b, view);
                            Check.True(Vec3d.Dot(a.Normalized, b.Normalized) > 0.3, Names[kind] + " folds over from " + away + " radii at life " + life);
                        }
                    }
            }
    }

    // every kind shows: none is drawn so faint or so small that it might as well not be there
    public static void EveryKindCanBeSeen()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
        {
            Eruption e = SkyEruptions.Make(s, kind, 3);
            float brightest = 0;
            int lit = 0;
            foreach (RecordingMesh m in Draw(s, e, Side, 0.4).All)
                foreach (Rgba c in m.Colours)
                {
                    brightest = Math.Max(brightest, c.a);
                    if (c.a > 0.05f) lit++;
                }
            Check.True(brightest > 0.25f && lit > 20, Names[kind] + ": brightest " + brightest + ", " + lit + " lit points");
        }
    }
}
