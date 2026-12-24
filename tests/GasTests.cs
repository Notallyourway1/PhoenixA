using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// What the eruptions and the arches at a star's edge are made of: broad faint veils with soft sides, strands wound round one another in them, and fine
// threads in every strand. Drawn as a few bright lines all of them looked like bent wire; as bands with a picture of threads on them, like hair, and
// every thread was thrown to and fro where its band got broader. And that picture, which the gas of close pairs and the shocks still have.
public static class GasTests
{
    const double Radius = 5e8;
    static readonly Rgba Cool = new Rgba(1f, 0.5f, 0.4f, 1f), Hot = new Rgba(1f, 0.9f, 0.8f, 1f);

    static double F(double u, double v) { return SkyTextures.Fibre((float)(u - Math.Floor(u)), (float)v); }

    // ---- the picture ----

    public static void ThePictureMeetsItselfAlongAndIsEmptyAtBothSides()
    {
        for (int i = 0; i < 64; i++)
        {
            double t = (i + 0.5) / 64;
            Check.Near(F(0.0001, t), F(0.9999, t), 0.06);
            Check.True(F(t, 0.004) < 0.02 && F(t, 0.996) < 0.02, "a hard side at " + t + ": " + F(t, 0.004) + ", " + F(t, 0.996));
        }
    }

    public static void ThePictureIsFineThreadsThatRunAlongIt()
    {
        const int N = 96;
        const double Step = 1.0 / 512;
        double along = 0, across = 0, sum = 0;
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                double u = (i + 0.5) / N, v = 0.2 + 0.6 * (j + 0.5) / N, here = F(u, v);
                along += Math.Abs(F(u + Step, v) - here);
                across += Math.Abs(F(u, v + Step) - here);
                sum += here / (N * N);
            }
        Check.True(across > 2.2 * along, "it changes " + across / along + " times as fast across as along");
        Check.True(sum > 0.15 && sum < 0.6, "mean " + sum);
    }

    // as bright all the way along, it would draw pipes
    public static void ThePictureThinsOutInPlaces()
    {
        double least = 1, most = 0;
        for (int i = 0; i < 48; i++)
        {
            double sum = 0;
            for (int j = 0; j < 64; j++) sum += F((i + 0.5) / 48, 0.3 + 0.4 * (j + 0.5) / 64) / 64;
            least = Math.Min(least, sum);
            most = Math.Max(most, sum);
        }
        Check.True(most > 1.8 * least, "from " + least + " to " + most + " along it");
    }

    static string Source(params string[] path) { return File.ReadAllText(Path.Combine(TestPaths.Root, Path.Combine(path))); }

    public static void TheGameAndBothPreviewsDrawGasWithThisPicture()
    {
        foreach (string text in new[] { Source("src", "plugin", "PhoenixSky.cs"), Source("unity", "Assets", "Editor", "PhoenixStarKit.cs") })
            Check.True(text.Contains("SkyArt.Fibre()") && !text.Contains("SkyArt.Trail"), "a layer of gas with the new picture");
        string preview = Source("tools", "preview", "Preview.cs");
        Check.True(preview.Contains("SkyTextures.Fibre") && !preview.Contains("SkyTextures.Trail"), "the preview's too");
        Check.True(Source("src", "plugin", "SkyArt.cs").Contains("SkyTextures.Fibre"), "made from SkyTextures");
    }

    // ---- a body of gas along a line ----

    static void Line(int points, Func<double, Vec3d> at, double wide)
    {
        for (int i = 0; i < points; i++)
        {
            SkyGas.At[i] = at((double)i / (points - 1));
            SkyGas.Wide[i] = wide;
            SkyGas.Light[i] = 1;
        }
    }

    // a broad band in a tight bend would fold over itself, a hard-edged bow tie
    public static void GasIsNeverWiderThanTheBendItLiesIn()
    {
        Vec3d middle = new Vec3d(0, 0, 10 * Radius), flat = new Vec3d(0, 0, 1);
        const double Bend = 0.2 * Radius;
        Line(24, q => middle + new Vec3d(Math.Cos(Math.PI * q), Math.Sin(Math.PI * q), 0) * Bend, Radius);
        SkyGas.Across(24, flat);
        for (int i = 0; i < 24; i++) Check.True(SkyGas.Wide[i] < 0.6 * Bend, "point " + i + " is " + SkyGas.Wide[i] / Bend + " bends wide");
        Line(24, q => middle + new Vec3d(q * Radius, 0, 0), 0.3 * Radius);
        SkyGas.Across(24, flat);
        for (int i = 0; i < 24; i++)
        {
            Check.Near(SkyGas.Wide[i], 0.3 * Radius, 1);        // a straight one keeps its width
            Check.Near(SkyGas.Out[i].Length, 1, 1e-9);
            Check.Near(Vec3d.Dot(SkyGas.Out[i], new Vec3d(1, 0, 0)), 0, 1e-9);
        }
    }

    // ---- the line of a loop ----

    // The loops of all kinds, low and great: a rope, one that lifts off, one that fails, what a bubble carries, an arch at the edge.
    static List<SkyGas.Arch> Loops(bool bent)
    {
        List<SkyGas.Arch> all = new List<SkyGas.Arch>();
        for (double tall = 0.15; tall < 6; tall *= 1.3)
            for (double b = 0; b <= 1; b += 0.5)
                for (double c = 0; c <= 1; c += 0.5)
                {
                    all.Add(new SkyGas.Arch { Feet = 0.10 + 0.10 * c + 0.04 * Math.Min(1, tall), Tall = tall, Bulb = (0.27 + 0.25 * b) * tall });
                    all.Add(new SkyGas.Arch { Feet = 0.17 + 0.19 * c, Tall = tall, Bulb = 0.02 + (0.27 + 0.22 * b) * Math.Max(0, tall - 0.3) });
                    if (tall < 1.5) all.Add(new SkyGas.Arch { Feet = 0.13 + 0.17 * c, Tall = tall, Bulb = (0.24 + 0.25 * b) * tall });
                    if (tall < 2.5) all.Add(new SkyGas.Arch { Feet = 0.06 + 0.10 * b, Tall = tall, Bulb = 0.40 * tall });
                    if (tall < 0.35) all.Add(new SkyGas.Arch { Feet = 0.08 + 0.15 * b, Tall = 0.7 * (0.08 + 0.15 * b), Bulb = 0.1 * (0.08 + 0.15 * b) });
                }
        for (int i = 0; bent && i < all.Count; i++)
        {
            SkyGas.Arch a = all[i];
            a.Skew = 0.25 * (i % 3 - 1);
            a.Turn = 0.6 * (i % 2);
            a.Lean = 0.2;
            a.Sway = 0.07;
            a.Seed = 37 * i;
            all[i] = a;
        }
        return all;
    }

    // A loop swells out to two thirds of its height and is round above that. (Broadest right under a flat top, it was a coat hanger.)
    public static void ALoopIsRoundOverItsTop()
    {
        foreach (SkyGas.Arch a in Loops(false))
        {
            double tall = 0, broad = 0, at = 0, up = 0;
            for (int i = 0; i <= 200; i++) tall = Math.Max(tall, a.Point(Math.PI * i / 400).y);
            Check.Near(tall, a.Tall, 1e-9);
            for (int i = 0; i <= 200; i++)
            {
                Vec3d one = a.Point(Math.PI * i / 400), two = a.Point(Math.PI * (400 - i) / 400);
                Check.Near(one.y, two.y, 1e-9);
                double wide = (one - two).Length;
                if (wide > broad) { broad = wide; at = one.y / tall; }
                if (one.y >= 0.95 * tall) up = Math.Max(up, wide);
            }
            string which = "one of " + a.Tall + " with its feet " + a.Feet + " and a bulb of " + a.Bulb;
            Check.True(at < 0.75, which + " is broadest at " + at + " of its height");
            Check.True(up < 0.62 * broad, which + " is still " + up / broad + " as broad at 95 % of its height");
        }
    }

    public static void ALoopsPointsAreEvenlyFarApartAndNoneIsACorner()
    {
        const int Points = 48;
        Vec3d middle = new Vec3d(0, 0, 20 * Radius);
        foreach (SkyGas.Arch a in Loops(true))
        {
            SkyGas.Lay(Points, middle, Radius, new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), new Vec3d(0, 0, 1), a);
            double least = double.MaxValue, most = 0;
            for (int i = 0; i + 1 < Points; i++)
            {
                Vec3d on = SkyGas.At[i + 1] - SkyGas.At[i];
                least = Math.Min(least, on.Length);
                most = Math.Max(most, on.Length);
                if (i > 0) Check.True(Vec3d.Dot(on.Normalized, (SkyGas.At[i] - SkyGas.At[i - 1]).Normalized) > Math.Cos(45 * Math.PI / 180), "a corner in one of " + a.Tall + " at point " + i);
            }
            Check.True(most < 1.4 * least, "pieces of " + least / Radius + " to " + most / Radius + " radii in one of " + a.Tall);
            foreach (int foot in new[] { 0, Points - 1 })
                Check.True(Math.Abs((SkyGas.At[foot] - middle).Length / Radius - 1) < 0.02, "a foot " + (SkyGas.At[foot] - middle).Length / Radius + " radii out");
        }
    }

    // ---- the gas along it ----

    const double Wide = 0.3 * Radius;

    // A straight body of gas "far" radii off, broadside on (or pointing at the camera), and what it is drawn with
    static RecordingMesh Woven(double far, SkyGas.Make make, bool endOn = false)
    {
        const int Points = 36;
        Line(Points, q => endOn ? new Vec3d(0.02 * Radius, 0, (far + 5 * (q - 0.5)) * Radius) : new Vec3d((q - 0.5) * 5 * Radius, 0, far * Radius), Wide);
        SkyGas.Across(Points, endOn ? new Vec3d(0, 1, 0) : new Vec3d(0, 0, 1));
        RecordingMesh m = new RecordingMesh();
        SkyGas.Weave(m, Points, Cool, Hot, 1, make);
        return m;
    }

    static SkyGas.Make Common(int seed) { return new SkyGas.Make { Strands = 4, Threads = 16, Seed = seed, Twist = 1, Broad = 0.1 }; }

    // the light all its lines have together: how broad each is, times how much it shows
    static double Light(RecordingMesh m)
    {
        double sum = 0;
        foreach (List<int> line in GasLines.Of(m))
            foreach (int i in line) sum += GasLines.Half(m, i) * m.Colours[i].a / Wide;
        return sum;
    }

    public static void ABodyOfGasIsSoftVeilsWithStrandsAndThreadsInThem()
    {
        for (int seed = 1; seed < 6; seed++)
        {
            SkyGas.Make make = Common(seed);
            RecordingMesh m = Woven(14, make);
            List<List<int>> lines = GasLines.Of(m);
            Check.True(lines.Count > 12 && lines.Count <= 3 + make.Strands + make.Threads, "lines: " + lines.Count);
            double broad = 0, fine = double.MaxValue;
            foreach (List<int> line in lines)
            {
                double least = 1, most = 0;
                foreach (int i in line)
                {
                    // the middle row of a soft dot: no picture is stretched along it that a change of width could tear
                    Check.True(m.Us[i] == 0.5f, "a picture is laid along the gas: " + m.Us[i]);
                    broad = Math.Max(broad, GasLines.Half(m, i) / Wide);
                    fine = Math.Min(fine, GasLines.Half(m, i) / Wide);
                    least = Math.Min(least, m.Colours[i].a);
                    most = Math.Max(most, m.Colours[i].a);
                    Vec3d at = GasLines.Middle(m, i);
                    Check.True(new Vec3d(0, at.y, at.z - 14 * Radius).Length < 1.1 * Wide, "a line strays off its gas");
                }
                Check.True(least < 0.85 * most, "a line is even: " + least + " to " + most);
            }
            Check.True(broad > 1.7 && fine < 0.15, "lines from " + fine + " to " + broad + " times its half width");
        }
    }

    // More threads are finer gas, not more of it.
    public static void MoreThreadsMakeNoMoreLight()
    {
        double few = 0, many = 0;
        for (int seed = 1; seed < 9; seed++)
        {
            SkyGas.Make make = Common(seed);
            few += Light(Woven(14, make));
            make.Strands = 7;
            make.Threads = 40;
            many += Light(Woven(14, make));
        }
        Check.True(few > 0 && many > 0.8 * few && many < 1.2 * few, "7 strands of 40 threads have " + many / few + " times the light of 4 of 16");
    }

    // From far off its threads cannot be told apart, and drawn as lines all the same they were wire: they melt into the strands, one after another and
    // never at once. It keeps its light as it does.
    public static void FromFarOffItsThreadsMeltIntoItsStrands()
    {
        int near = GasLines.Of(Woven(8, Common(3))).Count, far = GasLines.Of(Woven(900, Common(3))).Count;
        Check.True(near > 7 + 10 && far == 7, near + " lines from near, " + far + " from far");
        double full = Light(Woven(8, Common(3)));
        RecordingMesh was = null;
        for (double away = 8; away < 900; away *= 1.01)
        {
            RecordingMesh now = Woven(away, Common(3));
            string wrong = was == null ? null : GasLines.Blinks(was, now, double.MaxValue, 0.05);
            Check.True(wrong == null, "from " + away + " radii: " + wrong);
            Check.True(Light(now) > 0.7 * full && Light(now) < 1.3 * full, "from " + away + " radii it has " + Light(now) / full + " of its light");
            was = now;
        }
    }

    // A line finer than the screen can show would come and go as it moves. It is drawn as fine as can be shown, and fainter by as much.
    public static void NoLineIsFinerThanCanBeShown()
    {
        foreach (double away in new[] { 8.0, 60, 400, 3000 })
        {
            RecordingMesh m = Woven(away, Common(2));
            foreach (List<int> line in GasLines.Of(m))
                for (int i = 0; i < line.Count; i++)
                {
                    Vec3d at = GasLines.Middle(m, line[i]), on = GasLines.Middle(m, line[Math.Min(line.Count - 1, i + 1)]) - GasLines.Middle(m, line[Math.Max(0, i - 1)]);
                    // (a line that does not lie square to the view is drawn narrower; and from so far off that all of the gas is finer than
                    // can be shown, nothing of it can be seen any more)
                    double least = 0.99 * SkyGas.Finest * at.Length * (0.3 + 0.7 * Vec3d.Cross(on.Normalized, at.Normalized).Length), shows = m.Colours[line[i]].a;
                    Check.True(GasLines.Half(m, line[i]) > least || shows < 0.03, "from " + away + " radii a line is " + GasLines.Half(m, line[i]) / at.Length + " and shows " + shows);
                    if (away > 1000) Check.True(shows < 0.03, "from " + away + " radii a line shows " + shows);
                }
        }
        Check.Near(Shown(3, 1), 0.8, 1e-6);
        Check.Near(Shown(0.25, 1), 0.2, 1e-6);
        Check.Near(Shown(3, 0.5 * SkyGas.Finest), 0.4, 1e-6);
    }

    // how bright a line straight across the view is drawn, of a light of 0.8, that is so many times as broad as the finest, but at most this share of its distance
    static double Shown(double wanted, double most)
    {
        Rgba tone = Hot;
        tone.a = 0.8f;
        for (int i = 0; i < 2; i++)
        {
            Vec3d at = new Vec3d(i * Radius, 0, 100 * Radius);
            SkyGas.Line(i, at, wanted * SkyGas.Finest * at.Length, most, tone);
        }
        RecordingMesh m = new RecordingMesh();
        SkyWind.Ribbon(m, 2, false);
        return m.Colours[0].a;
    }

    // One point that is no number and all of its mesh is gone: so gas may run right through the camera, stand still in one place or be infinitely thin.
    public static void NothingOfItIsEverNoNumber()
    {
        foreach (string where in new[] { "through the camera", "in one place", "with no breadth", "at the camera" })
        {
            const int Points = 21;
            Line(Points, q => where == "in one place" ? new Vec3d(0, 0, 3 * Radius) : where == "at the camera" ? new Vec3d(0, 0, 0)
                            : new Vec3d(q - 0.5, 0.8 * (q - 0.5) * (q - 0.5), (q - 0.5) * (q - 0.5) * (q - 0.5)) * (4 * Radius), where == "with no breadth" ? 0 : Wide);
            SkyGas.Across(Points, new Vec3d(0, 0, 1));
            RecordingMesh m = new RecordingMesh();
            SkyGas.Weave(m, Points, Cool, Hot, 1, Common(3));
            foreach (Vec3d p in m.Positions) Check.True(p.Length < 1e3 * Radius, "gas " + where + " has a point at " + p.x + ", " + p.y + ", " + p.z);
            foreach (Rgba c in m.Colours) Check.True(c.a >= 0 && c.a <= 1, "gas " + where + " shows " + c.a);
        }
    }

    // A line that starts right at the camera is kept as narrow at a sharp corner as one that starts beside it: broader, its sides would cross there.
    public static void ALineFromTheCameraStillNarrowsAtItsCorners()
    {
        double[] corner = new double[2], open = new double[2];
        for (int k = 0; k < 2; k++)
        {
            for (int i = 0; i < 12; i++)
                SkyWind.Put(i, i == 0 ? new Vec3d(0, 0, 1e-6 * k) : new Vec3d(i < 6 ? 0.4 * (i - 6) : 0, i < 6 ? 0 : 0.4 * (i - 6), 10), 0.9, new Rgba(1f, 1f, 1f, 1f), 0.5f);
            RecordingMesh m = new RecordingMesh();
            SkyWind.Ribbon(m, 12, true);
            corner[k] = (m.Positions[13] - m.Positions[12]).Length;
            open[k] = (m.Positions[23] - m.Positions[22]).Length;
        }
        Check.True(open[0] > 1.3 * corner[0], "a line as broad at its corner, " + corner[0] + ", as at its end, " + open[0]);
        Check.True(Math.Abs(corner[0] - corner[1]) < 1e-3 * corner[1], "at its corner it is " + corner[0] + " broad from the camera, " + corner[1] + " from beside it");
    }

    // It narrows little by little towards a sharp turn, and widens again as slowly behind it: all at once would be a notch in its side.
    public static void ALineWidensAgainAsSlowlyAsItNarrowed()
    {
        const int Corner = 10;
        const double Step = 0.2, Full = 0.9;
        for (int i = 0; i <= 2 * Corner; i++)
            SkyWind.Put(i, new Vec3d(i < Corner ? Step * (i - Corner) : 0, i < Corner ? 0 : Step * (i - Corner), 50), Full, new Rgba(1f, 1f, 1f, 1f), 0.5f);
        RecordingMesh m = new RecordingMesh();
        SkyWind.Ribbon(m, 2 * Corner + 1, true);
        double corner = GasLines.Half(m, 2 * Corner);
        Check.True(corner < 0.5 * Full && GasLines.Half(m, 0) > 0.98 * Full && GasLines.Half(m, 4 * Corner) > 0.98 * Full, "half as broad as " + corner + " at its corner, " + GasLines.Half(m, 0) + " and " + GasLines.Half(m, 4 * Corner) + " at its ends");
        for (int i = 1; i <= Corner; i++)
        {
            double before = GasLines.Half(m, 2 * (Corner - i)), after = GasLines.Half(m, 2 * (Corner + i));
            Check.True(Math.Abs(before - after) < 0.01, i + " points from its corner it is " + before + " broad before it, " + after + " behind it");
            Check.True(after - GasLines.Half(m, 2 * (Corner + i - 1)) < 0.7 * Step, "it widens by " + (after - GasLines.Half(m, 2 * (Corner + i - 1))) + " over a piece " + Step + " long");
        }
    }

    // The ways across a line are carried along it: where it runs square to the plane it lies in otherwise they would turn over from one point to the
    // next, and all its threads would leap to the other side.
    public static void TheWaysAcrossALineNeverTurnOver()
    {
        const int Points = 40;
        // (round a quarter of a ring and more: in the middle of it it runs right along "flat")
        Line(Points, q => new Vec3d(Math.Sin(0.7 + 1.9 * q), 0.05 * q, -Math.Cos(0.7 + 1.9 * q)) * Radius, 0.01 * Radius);
        SkyGas.Across(Points, new Vec3d(0, 0, 1));
        for (int i = 0; i < Points; i++)
        {
            Vec3d on = (SkyGas.At[Math.Min(Points - 1, i + 1)] - SkyGas.At[Math.Max(0, i - 1)]).Normalized;
            Check.True(Math.Abs(Vec3d.Dot(SkyGas.Out[i], on)) < 1e-6 && Math.Abs(Vec3d.Dot(SkyGas.Over[i], on)) < 1e-6 && Math.Abs(SkyGas.Out[i].Length - 1) < 1e-6, "not square to the line at point " + i);
            if (i > 0) Check.True(Vec3d.Dot(SkyGas.Out[i], SkyGas.Out[i - 1]) > 0.9, "they turn over at point " + i + ": " + Vec3d.Dot(SkyGas.Out[i], SkyGas.Out[i - 1]));
        }
    }

    // The clots of gas run along the lines: from its middle down to both ends where it drains, up from both where that goes backwards, or else all one way.
    public static void ClotsRunTheWayTheGasDoes()
    {
        foreach (int way in new[] { 1, -1 })
            foreach (bool drains in new[] { false, true })
            {
                double one = 0, two = 0;
                for (int seed = 1; seed < 12; seed++)
                {
                    SkyGas.Make make = Common(seed);
                    make.Drains = drains;
                    RecordingMesh was = Woven(14, make);
                    make.Flow = 0.02 * way;
                    RecordingMesh now = Woven(14, make);
                    one += GasLines.Runs(was, now, 0.08, 0.42);
                    two += GasLines.Runs(was, now, 0.58, 0.92);
                }
                one *= way;
                two *= way;
                Check.True((drains ? one < 0 : one > 0) && two > 0, (drains ? "draining" : "running") + " gas goes " + one + " and " + two);
            }
    }

    // Where the gas runs at the camera its lines are gone: there it is a soft round glow, about as bright as the gas is from the side, and torn open
    // nowhere. From the side there is none of that.
    public static void GasSeenEndOnIsARoundGlow()
    {
        for (int seed = 1; seed < 6; seed++)
        {
            RecordingMesh beside = Woven(14, Common(seed)), end = Woven(14, Common(seed), true);
            Check.True(Light(end) < 0.06 * Light(beside), "end on its lines still have " + Light(end) / Light(beside) + " of their light");
            Check.True(GasLines.Part(beside, false).Quads.Count == 0, "a glow over gas seen from the side");
            Vec3d way = new Vec3d(0.02 * Radius, 0, 14 * Radius).Normalized;
            double glow = GasLines.Part(end, false).Light(way, double.MaxValue, SkyTextures.Glow), side = 0;
            for (int i = -10; i <= 10; i++) side += beside.Light(new Vec3d(0.1 * i * Radius, 0, 14 * Radius).Normalized, double.MaxValue, SkyTextures.Glow) / 21;
            Check.True(glow > 0.5 * side && glow < 2 * side, "end on it shows " + glow + ", from the side " + side);
        }
    }
}
