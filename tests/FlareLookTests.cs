using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// How what a star throws off looks as it is drawn. In a recording its loops had flat tops with shoulders, like coat hangers, and zigzagged where they
// turned; and from near by all of it was hair and bent wire.
public static class FlareLookTests
{
    const double Radius = 5e8;
    static readonly Vec3d Pole = new Vec3d(0.2, 1, -0.1).Normalized, Meridian = new Vec3d(1, 0, 0);
    static readonly Rgba Tint = new Rgba(1f, 0.8f, 0.5f, 1f);
    static readonly string[] Names = { "rope", "lift", "spray", "surge", "jet", "failed", "blobs", "bubble" };
    static readonly string[] Erupting = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant" };

    // what of an eruption is drawn with a soft dot: its lines and its glows
    static RecordingMesh Soft(GlowStyle s, Eruption e, double life, Vec3d centre)
    {
        RecordingMesh soft = new RecordingMesh();
        SkyEruptions.Draw(soft, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, SkyEruptions.At(e, life), 1);
        return soft;
    }

    static Eruption Make(GlowStyle s, int kind, int seed)
    {
        Eruption e = SkyEruptions.Make(s, kind, seed);
        e.Arcade = false;
        return e;
    }

    // an eruption's way out of the star, and the way from one of its feet to the other
    static void Stands(Eruption e, out Vec3d up, out Vec3d along)
    {
        SkyWind.Frame f = new SkyWind.Frame(Pole, Meridian);
        up = f.Direction(e.Latitude, e.Longitude);
        Vec3d across = Vec3d.Cross(up, Math.Abs(Vec3d.Dot(up, f.Pole)) < 0.9 ? f.Pole : f.One).Normalized;
        along = across * Math.Cos(e.Lean) + Vec3d.Cross(up, across).Normalized * Math.Sin(e.Lean);
    }

    // The star seen from beside an eruption, a little from above. round, in half turns: 0 is broadside on to a loop, 0.5 is from its end
    static Vec3d From(Eruption e, double round, double away)
    {
        Vec3d up, along;
        Stands(e, out up, out along);
        return (Vec3d.Cross(up, along).Normalized * Math.Cos(Math.PI * round) + along * Math.Sin(Math.PI * round) - up * 0.15).Normalized * (away * Radius);
    }

    // The middle of a loop, from the star's middle, in radii: that of all its lines which stand on the star with both feet.
    static List<Vec3d> Core(RecordingMesh m, Vec3d centre)
    {
        List<List<int>> lines = GasLines.Of(m).FindAll(l => Foot(m, centre, l[0]) && Foot(m, centre, l[l.Count - 1]));
        int points = 0;
        foreach (List<int> line in lines) points = Math.Max(points, line.Count);
        lines = lines.FindAll(l => l.Count == points);
        List<Vec3d> core = new List<Vec3d>();
        for (int i = 0; i < points; i++)
        {
            Vec3d sum = new Vec3d(0, 0, 0);
            foreach (List<int> line in lines) sum += GasLines.Middle(m, line[i]) - centre;
            core.Add(sum * (1 / (Radius * lines.Count)));
        }
        return core;
    }

    static bool Foot(RecordingMesh m, Vec3d centre, int i) { return (GasLines.Middle(m, i) - centre).Length < 1.08 * Radius; }

    static readonly int[] Looped = { SkyEruptions.Rope, SkyEruptions.Lift, SkyEruptions.Failed };

    // when a kind's loops stand tall: one that lifts off lies low and wide until then
    static double[] Tall(int kind) { return kind == SkyEruptions.Lift ? new[] { 0.42, 0.46, 0.5 } : new[] { 0.2, 0.3, 0.4 }; }

    // The shape of a kind's loops while they stand, over many of them: at what share of its height a loop is broadest, how broad it still is right under
    // its top (at 95 % of it) as a share of that, how much sharper than on the whole it bends where it bends most, over its upper half, and how broad it is as
    // a share of its height.
    static double[] Shape(int kind)
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        double at = 0, top = 0, bend = 0, broad = 0;
        int all = 0;
        for (int seed = 1; seed <= 12; seed++)
            foreach (double life in Tall(kind))
            {
                Eruption e = Make(s, kind, seed);
                Vec3d up, along, centre = From(e, 0, 9);
                Stands(e, out up, out along);
                List<Vec3d> core = Core(Soft(s, e, life, centre), centre);
                double tall = 0, broadest = 0, where = 0, near = 0;
                foreach (Vec3d p in core) tall = Math.Max(tall, Vec3d.Dot(p, up) - 1);
                for (int k = 1; k <= 19; k++)
                {
                    double high = 1 + tall * 0.05 * k;
                    Vec3d one = core.Find(p => Vec3d.Dot(p, up) >= high), two = core.FindLast(p => Vec3d.Dot(p, up) >= high);
                    double wide = (one - two).Length;
                    if (wide > broadest) { broadest = wide; where = 0.05 * k; }
                    near = wide;
                }
                double turned = 0, along_ = 0, most = 0;
                for (int i = 1; i + 1 < core.Count; i++)
                {
                    if (Vec3d.Dot(core[i], up) < 1 + 0.5 * tall) continue;
                    Vec3d one = core[i] - core[i - 1], two = core[i + 1] - core[i];
                    double turn = RecordingMesh.Angle(one, two), piece = 0.5 * (one.Length + two.Length);
                    turned += turn;
                    along_ += piece;
                    most = Math.Max(most, turn / piece);
                }
                at += where;
                top += near / broadest;
                bend += most * along_ / turned;
                broad += broadest / tall;
                all++;
            }
        return new[] { at / all, top / all, bend / all, broad / all };
    }

    // It swells out to half its height or more and closes over in a round top. A coat hanger is broadest near its top, which is flat, and has two sharp shoulders:
    // there these loops bent up to four times as sharply as on the whole.
    public static void ALoopIsDrawnWithARoundTop()
    {
        foreach (int kind in Looped)
        {
            double[] shape = Shape(kind);
            Check.True(shape[0] > 0.35 && shape[0] < 0.66, "a " + Names[kind] + "'s loops are broadest at " + shape[0] + " of their height");
            Check.True(shape[1] < 0.48, "a " + Names[kind] + "'s loops are still " + shape[1] + " as broad right under their tops");
            Check.True(shape[2] < 2.1, "a " + Names[kind] + "'s loops bend " + shape[2] + " times as sharply at their shoulders as on the whole");
            Check.True(shape[3] > 0.55 && shape[3] < 0.95, "a " + Names[kind] + "'s loops are " + shape[3] + " as broad as they are high");
        }
    }

    // How much more sharply a loop bends at its sharpest, over a tenth of its length, than on the whole, as it is seen; 0 if it does not stand open to
    // the view, for from its end even a round loop is a hairpin. seen: the directions of its points; up: the way out of the star where it stands;
    // open: how broad it has to look, as a share of its height.
    static double Corner(List<Vec3d> seen, Vec3d up, double open)
    {
        int last = seen.Count - 1;
        Vec3d foot = (seen[0] + seen[last]) * 0.5, rises = (up - foot * Vec3d.Dot(up, foot)).Normalized, beside = Vec3d.Cross(rises, foot).Normalized;
        double left = 9, right = -9, tall = 0, all = 0, turned = 0, most = 0;
        foreach (Vec3d p in seen)
        {
            left = Math.Min(left, Vec3d.Dot(p - foot, beside));
            right = Math.Max(right, Vec3d.Dot(p - foot, beside));
            tall = Math.Max(tall, Vec3d.Dot(p - foot, rises));
        }
        if (right - left < open * tall) return 0;
        double[] turn = new double[last], piece = new double[last];
        for (int i = 1; i < last; i++)
        {
            Vec3d one = seen[i] - seen[i - 1], two = seen[i + 1] - seen[i];
            all += piece[i] = 0.5 * (one.Length + two.Length);
            turned += turn[i] = RecordingMesh.Angle(one, two);
        }
        for (int i = 1; i < last; i++)
        {
            double way = 0, over = 0;
            for (int k = i; k < last && way < 0.1 * all; k++)
            {
                way += piece[k];
                over += turn[k];
            }
            if (way >= 0.099 * all) most = Math.Max(most, over / way);
        }
        return most * all / Math.Max(1, turned);
    }

    static void Rounded(List<double> corners, string what, double mean, double sharp, int least)
    {
        double sum = 0;
        foreach (double c in corners) sum += c / corners.Count;
        double share = (double)corners.FindAll(c => c > 4).Count / corners.Count;
        Check.True(corners.Count > least, what + " looked at: " + corners.Count);
        Check.True(sum < mean, what + " bend " + sum + " times as sharply at their sharpest as on the whole");
        Check.True(share < sharp, 100 * share + "% of " + what + " have a corner");
    }

    // Round from the side is not enough: skewed, turned, leaning and swaying all at once, a loop seen at a slant had corners again.
    public static void LoopsLookRoundFromAllSides()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        foreach (int kind in Looped)
        {
            List<double> corners = new List<double>();
            for (int seed = 1; seed <= 40; seed++)
                foreach (double life in kind == SkyEruptions.Lift ? new[] { 0.3, 0.4, 0.5 } : new[] { 0.15, 0.3, 0.45 })
                    foreach (double round in new[] { -0.3, -0.15, 0, 0.15, 0.3 })
                    {
                        Eruption e = Make(s, kind, seed);
                        Vec3d up, along, centre = From(e, round, 12);
                        Stands(e, out up, out along);
                        List<Vec3d> seen = Core(Soft(s, e, life, centre), centre).ConvertAll(p => (centre + p * Radius).Normalized);
                        double corner = seen.Count > 2 ? Corner(seen, up, 0.5) : 0;
                        if (corner > 0) corners.Add(corner);
                    }
            Rounded(corners, Names[kind] + "s", 2.5, 0.06, 300);
        }
    }

    // And so are the small arches at a star's edge.
    public static void TheArchesAtTheEdgeAreRound()
    {
        List<double> corners = new List<double>();
        foreach (string star in Erupting)
            for (int which = 0; which < 4; which++)
            {
                GlowStyle s = GlowStyles.For(star, "PHA_" + star + which);
                Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (6 * Radius), right, up;
                SkyShapes.Facing(centre, out right, out up);
                for (double t = 7; t < 2000; t += 61.3)
                {
                    RecordingMesh m = new RecordingMesh();
                    SkyCorona.Draw(new RecordingMesh(), new RecordingMesh(), m, centre, right, up, Pole, Radius, s, Tint, t, 1f, false);
                    List<List<int>> lines = GasLines.Of(m);
                    for (int i = 0; i < lines.Count; i++)
                    {
                        // an arch stands on the star with both its feet; the broadest of its lines, the glow round all of it, stands for it
                        List<int> line = lines[i];
                        int middle = line[line.Count / 2];
                        double wide = GasLines.Half(m, middle);
                        if (!Foot(m, centre, line[0]) || !Foot(m, centre, line[line.Count - 1]) || (GasLines.Middle(m, middle) - centre).Length < 1.04 * Radius || GasLines.Most(m, line) < 0.02f
                            || i + 1 == lines.Count || wide < 1.3 * GasLines.Half(m, lines[i + 1][lines[i + 1].Count / 2])
                            || i > 0 && wide < 1.3 * GasLines.Half(m, lines[i - 1][lines[i - 1].Count / 2])) continue;
                        Vec3d out_ = ((GasLines.Middle(m, line[0]) + GasLines.Middle(m, line[line.Count - 1])) * 0.5 - centre).Normalized;
                        double corner = Corner(line.ConvertAll(k => GasLines.Middle(m, k).Normalized), out_, 0.75);
                        if (corner > 0) corners.Add(corner);
                    }
                }
            }
        Rounded(corners, "arches", 2.1, 0.025, 500);
    }

    // Of the light in a kind's lines, the share that lies where a line turns by more than 20 degrees from one piece to the next, as it is seen.
    static double Corners(int kind)
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_yellow");
        double sharp = 0, all = 0;
        for (int seed = 1; seed <= 8; seed++)
        {
            Eruption e = Make(s, kind, seed);
            foreach (double life in new[] { 0.08, 0.15, 0.25, 0.35, 0.45, 0.6, 0.75, 0.9 })
                foreach (double round in new[] { 0.1, 0.43 })
                {
                    RecordingMesh m = Soft(s, e, life, From(e, round, 9));
                    foreach (List<int> line in GasLines.Of(m))
                        for (int i = 1; i + 1 < line.Count; i++)
                        {
                            Vec3d at = GasLines.Middle(m, line[i]).Normalized, before = at - GasLines.Middle(m, line[i - 1]).Normalized, after = GasLines.Middle(m, line[i + 1]).Normalized - at;
                            double shows = Math.Min(m.Colours[line[i]].a, Math.Min(m.Colours[line[i - 1]].a, m.Colours[line[i + 1]].a)), size = Math.Min(before.Length, after.Length);
                            if (size < 0.0015 || shows < 0.02) continue;
                            all += shows * size;
                            if (RecordingMesh.Angle(before, after) > 20 * Math.PI / 180) sharp += shows * size;
                        }
                }
        }
        return sharp / all;
    }

    public static void NoLineOfGasHasCorners()
    {
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
        {
            double share = Corners(kind);
            Check.True(share < (kind == SkyEruptions.Spray ? 0.020 : 0.009), 100 * share + "% of a " + Names[kind] + "'s light is in corners");
        }
    }

    // Everything a star's gas is drawn with, one mesh after another: every kind of eruption with what it leaves standing, the wind's streams, the
    // arches at the edge, and the blazes on the face.
    static IEnumerable<KeyValuePair<string, RecordingMesh>> Everything()
    {
        foreach (string star in Erupting)
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
                foreach (double life in new[] { 0.3, 0.55, 0.8 })
                {
                    Eruption e = SkyEruptions.Make(s, kind, kind + 3);
                    yield return new KeyValuePair<string, RecordingMesh>(star + "'s " + Names[kind], Soft(s, e, life, From(e, 0.2, 7)));
                }
            Vec3d centre = new Vec3d(0.4, 0.2, 5).Normalized * (6 * Radius), right, up;
            SkyShapes.Facing(centre, out right, out up);
            for (double t = 3; t < 100; t += 19.3)
            {
                RecordingMesh wind = new RecordingMesh(), edge = new RecordingMesh(), face = new RecordingMesh();
                SkyWind.Draw(wind, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                yield return new KeyValuePair<string, RecordingMesh>(star + "'s wind", wind);
                SkyCorona.Draw(new RecordingMesh(), new RecordingMesh(), edge, centre, right, up, Pole, Radius, s, Tint, t, 1f, false);
                yield return new KeyValuePair<string, RecordingMesh>(star + "'s edge", edge);
                SkyActivity.Flares(face, centre, Pole, Radius, s, Tint, t, 1f);
                yield return new KeyValuePair<string, RecordingMesh>(star + "'s blazes", face);
            }
        }
    }

    // A picture of threads, stretched over a band that gets broader or narrower, is torn into saw teeth: its threads follow the one side of the band on
    // half of each piece and the other side on the other half. So no picture is stretched over the gas: all its lines lie along the middle of a soft dot.
    public static void NoPictureIsStretchedOverTheGas()
    {
        Dictionary<string, int> lines = new Dictionary<string, int>();
        foreach (KeyValuePair<string, RecordingMesh> m in Everything())
        {
            string what = m.Key.Substring(m.Key.IndexOf("'s ") + 3);
            if (!lines.ContainsKey(what)) lines[what] = 0;
            foreach (List<int> line in GasLines.Of(m.Value))
            {
                lines[what]++;
                foreach (int i in line) Check.True(m.Value.Us[i] == 0.5f && m.Value.Us[i + 1] == 0.5f, "a picture is laid along " + m.Key + ", at " + m.Value.Us[i]);
            }
        }
        Check.True(lines.Count == SkyEruptions.Kinds + 3, "looked at " + lines.Count);
        foreach (KeyValuePair<string, int> seen in lines) Check.True(seen.Value > 20, "lines of " + seen.Key + ": " + seen.Value);
    }

    // And the game draws them with that dot, and nothing of them with the picture of threads.
    public static void TheGameDrawsTheGasWithASoftDot()
    {
        string text = File.ReadAllText(Path.Combine(TestPaths.Root, Path.Combine("src", Path.Combine("plugin", "PhoenixSky.cs"))));
        foreach (string layer in new[] { "coronaLoops = Gas(t, \"corona loops\", add, glow);", "windStreaks = Gas(t, \"solar wind\", add, glow);" })
            Check.True(text.Contains(layer), "the game has no " + layer);
        foreach (string call in new[] { "SkyWind.Draw(windStreaks, windPuffs,", "SkyCorona.Draw(coronaRays, coronaWisps, coronaLoops,", "SkyActivity.Arches(coronaLoops,", "SkyActivity.Flares(coronaLoops," })
        {
            string whatever = call.Substring(0, call.IndexOf('(') + 1);
            int right = text.Split(new[] { call }, StringSplitOptions.None).Length - 1, all = text.Split(new[] { whatever }, StringSplitOptions.None).Length - 1;
            Check.True(right > 0 && right == all, "of the game's " + all + " calls of " + whatever + ") " + right + " are " + call);
        }
    }

    // How bright a kind's loops are at their tops, seen from their ends, beside how bright they are a fifth of their height lower.
    static double Closed(int kind)
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        double top = 0, below = 0, life = Tall(kind)[1];
        for (int seed = 1; seed <= 10; seed++)
        {
            Eruption e = Make(s, kind, seed);
            Vec3d up, along, centre = From(e, 0.5, 9);
            Stands(e, out up, out along);
            RecordingMesh m = Soft(s, e, life, centre);
            // (where it runs is taken from beside it: from its end its lines are gone at the top)
            Vec3d beside = From(e, 0, 9);
            List<Vec3d> core = Core(Soft(s, e, life, beside), beside);
            int highest = 0;
            for (int i = 0; i < core.Count; i++) if (Vec3d.Dot(core[i], up) > Vec3d.Dot(core[highest], up)) highest = i;
            double tall = Vec3d.Dot(core[highest], up) - 1;
            int one = core.FindIndex(p => Vec3d.Dot(p, up) >= 1 + 0.8 * tall), two = core.FindLastIndex(p => Vec3d.Dot(p, up) >= 1 + 0.8 * tall);
            top += Shows(m, centre + core[highest] * Radius);
            below += 0.5 * (Shows(m, centre + core[one] * Radius) + Shows(m, centre + core[two] * Radius));
        }
        return top / below;
    }

    // how bright it is round a place, on the whole
    static double Shows(RecordingMesh m, Vec3d at)
    {
        Vec3d right, up;
        SkyShapes.Facing(at, out right, out up);
        double sum = 0;
        for (int i = -2; i <= 2; i++)
            for (int j = -2; j <= 2; j++) sum += m.Light((at + (right * i + up * j) * (0.03 * Radius)).Normalized, double.MaxValue, SkyTextures.Glow) / 25;
        return sum;
    }

    // Seen from its end a loop's top runs along the line of sight, where lines have to fade out: it was torn open there, two loose ends in the air.
    public static void ALoopSeenFromItsEndIsClosedAtItsTop()
    {
        foreach (int kind in Looped)
        {
            double top = Closed(kind);
            Check.True(top > 0.55 && top < 1.8, "seen from its end a " + Names[kind] + "'s top is " + top + " times as bright as its legs below it");
        }
    }

    // The front ahead of a loop that lifts off is an arch across the way it goes, from side to side of it: from the loop's end all its lines would lie side by
    // side, and stand over it like a bundle of spikes.
    public static void TheFrontOfALiftingLoopIsNoBundleOfSpikesFromItsEnd()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        double beside = 0, end = 0;
        for (int seed = 1; seed <= 10; seed++)
        {
            Eruption e = Make(s, SkyEruptions.Lift, seed);
            for (int k = 0; k < 2; k++)
            {
                RecordingMesh m = Soft(s, e, 0.65, From(e, 0.5 * k, 14));
                List<List<int>> front = GasLines.Of(m).FindAll(l => l.Count == 26);
                Check.True(front.Count > 0 || k == 1, "no front ahead of lift " + seed);
                foreach (List<int> line in front)
                    if (k == 0) beside += GasLines.Most(m, line);
                    else end += GasLines.Most(m, line);
            }
        }
        Check.True(end < 0.05 * beside, "from its end a lifting loop's front is still " + end / beside + " as bright as from the side");
    }

    // How much light a mesh puts on the screen: the angle each piece covers, times how much it shows.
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

    // the light of what a star has thrown off, with so much wind: what it shows with eruptions less what it shows without
    static double Thrown(string star, double wind)
    {
        double sum = 0;
        Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (9 * Radius);
        for (double t = 7; t < 900; t += 11.7)
            for (int with = 0; with < 2; with++)
            {
                GlowStyle s = GlowStyles.For(star, "PHA_" + star);
                s.Wind = (float)wind;
                s.Eruptions = with == 1 ? 1 : 0;
                RecordingMesh soft = new RecordingMesh(), puffs = new RecordingMesh();
                SkyWind.Draw(soft, puffs, centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                sum += (with == 1 ? 1 : -1) * (Light(soft) + Light(puffs));
            }
        return sum;
    }

    // It is the wind of a calm star that is thin, not what it throws off: that showed as little as its wind, and over the Sun's like it was hardly there.
    public static void ACalmStarsFlaresAreNearlyAsBrightAsAStormyOnes()
    {
        double calm = Thrown("yellow", 0.5), stormy = Thrown("yellow", 1);
        Check.True(calm > 0 && stormy > 1.2 * calm && stormy < 1.6 * calm, "twice the wind gives " + stormy / calm + " times the light");
    }

    // the light of those lines in a mesh that have so many points
    static double Light(RecordingMesh m, int points)
    {
        double sum = 0;
        foreach (List<int> line in GasLines.Of(m))
            for (int i = 0; line.Count == points && i + 1 < points; i++)
            {
                Vec3d a = m.Positions[line[i]].Normalized, b = m.Positions[line[i] + 1].Normalized, c = m.Positions[line[i + 1]].Normalized;
                sum += Vec3d.Cross(b - a, c - a).Length * (m.Colours[line[i]].a + m.Colours[line[i + 1]].a) / 2;
            }
        return sum;
    }

    // Each part of a star's gas can be seen, and none outshines the rest: how much light it gives on the whole, as a share of what the star's disc would
    // give at full strength. (Twice or half as much on every star, and one of the four is out of its range.)
    public static void EachPartOfAStarsGasGivesItsShareOfLight()
    {
        string[] parts = { "wind", "arches at the edge", "walls at the edge", "pillars at the edge", "arcs over the spots", "blazes' ribbons", "blazes' loops" };
        double[] least = { 0.085, 0.008, 0.0025, 0.0007, 0.010, 0.00004, 0.00003 }, most = { 0.47, 0.042, 0.027, 0.0093, 0.119, 0.0005, 0.00027 };
        double disc = Math.PI * Math.Pow(Math.Asin(1 / 9.0), 2);
        foreach (string star in new[] { "yellow", "orange", "ember", "red" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            s.Eruptions = 0;
            s.WindCount = 0;
            double[] sum = new double[parts.Length];
            int all = 0;
            for (double t = 3; t < 700; t += 5.3, all++)
            {
                Vec3d centre = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * (9 * Radius), right, up;
                SkyShapes.Facing(centre, out right, out up);
                RecordingMesh wind = new RecordingMesh(), edge = new RecordingMesh(), arcs = new RecordingMesh(), blazes = new RecordingMesh();
                SkyWind.Draw(wind, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                SkyCorona.Draw(new RecordingMesh(), new RecordingMesh(), edge, centre, right, up, Pole, Radius, s, Tint, t, 1f, false);
                SkyActivity.Arches(arcs, centre, Pole, Radius, s, Tint, t, 1f);
                SkyActivity.Flares(blazes, centre, Pole, Radius, s, Tint, t, 1f);
                double[] now = { Light(wind), Light(edge, 30), Light(edge, 9), Light(edge, 22), Light(arcs), Light(blazes, 26), Light(blazes, 15) };
                for (int i = 0; i < now.Length; i++) sum[i] += now[i] / disc;
            }
            for (int i = 0; i < sum.Length; i++)
                Check.True(sum[i] / all > least[i] && sum[i] / all < most[i], star + ": the " + parts[i] + " gives " + sum[i] / all + " of its disc's light");
        }
    }

    // the most points one of a kind takes, with what it leaves standing
    static int MostPoints(int kind)
    {
        int most = 0;
        foreach (string star in new[] { "yellow", "hot", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            for (int seed = 1; seed <= 8; seed++)
            {
                Eruption e = SkyEruptions.Make(s, kind, seed);
                e.Arcade = kind == SkyEruptions.Rope || kind == SkyEruptions.Lift;
                for (double life = 0.05; life < 1; life += 0.06)
                {
                    RecordingMesh soft = new RecordingMesh(), puffs = new RecordingMesh();
                    SkyEruptions.Draw(soft, puffs, From(e, 0.2, 5), Pole, Meridian, Radius, s, Tint, SkyEruptions.At(e, life), 1);
                    most = Math.Max(most, soft.Positions.Count + puffs.Positions.Count);
                }
            }
        }
        return most;
    }

    // Every point of it is worked out anew for each picture, and three may be under way at a time.
    public static void NoFlareTakesTooMuchDrawing()
    {
        for (int kind = 0; kind < SkyEruptions.Kinds; kind++)
        {
            int most = MostPoints(kind);
            Check.True(most > 200 && most < 5500, "a " + Names[kind] + " takes " + most + " points");
        }
    }

    // How sharply the arcs over the spots of a face turn from piece to piece, at the most (radians), of those that can be seen.
    static double Sharpest(string star)
    {
        double most = 0;
        for (double t = 0; t < 200; t += 6.1)
        {
            Vec3d from = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * (2.5 * Radius);
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Arches(m, from, Pole, Radius, GlowStyles.For(star, "PHA_" + star), Tint, t, 1f);
            foreach (List<int> arc in m.Ribbons())
                for (int i = 1; arc.Count > 8 && i + 1 < arc.Count; i++)
                {
                    Vec3d at = GasLines.Middle(m, arc[i]), before = at - GasLines.Middle(m, arc[i - 1]), after = GasLines.Middle(m, arc[i + 1]) - at;
                    if (m.Colours[arc[i]].a > 0.02f) most = Math.Max(most, RecordingMesh.Angle(before, after));
                }
        }
        return most;
    }

    // From near by each piece of an arc showed as a straight stick.
    public static void TheArcsOverSpotsAreRound()
    {
        foreach (string star in new[] { "yellow", "ember", "red" })
        {
            double turn = Sharpest(star) * 180 / Math.PI;
            Check.True(turn > 3 && turn < 15, star + "'s arcs turn by up to " + turn + " degrees at a point");
        }
    }

    // Their feet were lit so much more than the rest of them that on a bright face only a stroke was seen, like a scratch beside the spot.
    public static void AnArcOverSpotsIsLitAllAlong()
    {
        foreach (string star in new[] { "yellow", "orange", "ember", "red", "carbon" })
        {
            GlowStyle s = GlowStyles.For(star, "PHA_" + star);
            double feet = 0, top = 0;
            int low = 0, high = 0;
            for (double t = 0; t < 200; t += 6.1)
            {
                Vec3d from = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * (2.5 * Radius);
                RecordingMesh m = new RecordingMesh();
                SkyActivity.Arches(m, from, Pole, Radius, s, Tint, t, 1f);
                foreach (List<int> arc in m.Ribbons())
                {
                    if (arc.Count < 9 || Vec3d.Dot((GasLines.Middle(m, arc[arc.Count / 2]) - from).Normalized, from.Normalized) > -0.6) continue;     // (not at the star's edge)
                    for (int i = 0; i < arc.Count; i++)
                    {
                        double q = Math.Min(i, arc.Count - 1 - i) / (arc.Count - 1.0);
                        if (q > 0.09 && q < 0.21) { feet += m.Colours[arc[i]].a; low++; }
                        if (q > 0.39) { top += m.Colours[arc[i]].a; high++; }
                    }
                }
            }
            double ratio = feet / low / (top / high);
            Check.True(ratio > 0.6 && ratio < 0.95, star + "'s arcs are " + ratio + " times as bright near their feet as at their tops");
        }
    }
}
