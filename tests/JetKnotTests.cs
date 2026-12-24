using System;
using System.Collections.Generic;
using PhoenixSky;

// The knots streaming out along the big jets (src/plugin/JetKnots.cs), drawn with the pack's other layers. They take the
// place of the PhoenixA_Jets prefab's particles. Places are in horizon radii, +Y along the north jet. From the planets the eye is a few
// thousand units from the hole, at the foot of jets millions long: all that lies far out lies behind one spot.
public static class JetKnotTests
{
    const double North = 4.011e19 / 2.954e13, South = 6.171e19 / 2.954e13;
    const double Opening = 0.018, Wobble = 0.035, Collimation = 1e4;
    static readonly double[] Times = { 0, 37.3, 111.1 };
    static readonly JetKnots NorthKnots = new JetKnots(1, North, Opening, Wobble, Collimation),
                             SouthKnots = new JetKnots(-1, South, Opening, Wobble, Collimation);

    static Knot[] Both(double seconds)
    {
        Knot[] all = new Knot[2 * JetKnots.PerJet];
        for (int i = 0; i < JetKnots.PerJet; i++)
        {
            all[i] = NorthKnots.At(i, seconds);
            all[JetKnots.PerJet + i] = SouthKnots.At(i, seconds);
        }
        return all;
    }

    // Every eye the jets are seen with: by the worlds at a few distances and from all sides, one nearly down a jet, and
    // from Kerbol, where the sky is drawn as if 3e20 m away, across them.
    static Vec3d[] Eyes()
    {
        Vec3d[] ways = { new Vec3d(1, 0, 0), new Vec3d(0, 0, 1), new Vec3d(0.7, 0.5, 0.5), new Vec3d(0.3, -0.9, 0.3), new Vec3d(0.1, 1, 0) };
        double[] away = { 1000, 4840, 30000 };
        Vec3d[] eyes = new Vec3d[ways.Length * away.Length + 1];
        for (int w = 0; w < ways.Length; w++)
            for (int a = 0; a < away.Length; a++) eyes[w * away.Length + a] = ways[w].Normalized * away[a];
        eyes[eyes.Length - 1] = new Vec3d(0, 0, 1) * (3e20 / 2.954e13);
        return eyes;
    }

    // What the screen adds up along each sight line that runs through a knot's middle: the brightest of them.
    // A knot is a square "Size" wide showing the soft glow exp(-4.5 r r), added to what is behind it.
    static void Brightest(Knot[] knots, Vec3d eye, out double red, out double green, out double blue)
    {
        Vec3d[] towards = new Vec3d[knots.Length];
        double[] reach = new double[knots.Length], light = new double[knots.Length];
        for (int k = 0; k < knots.Length; k++)
        {
            Vec3d v = knots[k].At - eye;
            towards[k] = v.Normalized;
            reach[k] = Math.Atan(0.5 * knots[k].Size / v.Length);
            light[k] = knots[k].Colour.a * JetKnots.Share(knots[k].At, knots[k].Size, eye);
        }
        red = green = blue = 0;
        for (int s = 0; s < knots.Length; s++)
        {
            double r = 0, g = 0, b = 0;
            for (int k = 0; k < knots.Length; k++)
            {
                if (light[k] <= 0) continue;
                // the angle between two directions close together, without acos losing it
                double apart = (towards[k] - towards[s]).Length / reach[k];
                if (apart >= 1) continue;
                double glow = light[k] * (Math.Exp(-4.5 * apart * apart) - Math.Exp(-4.5));
                r += glow * knots[k].Colour.r;
                g += glow * knots[k].Colour.g;
                b += glow * knots[k].Colour.b;
            }
            red = Math.Max(red, r);
            green = Math.Max(green, g);
            blue = Math.Max(blue, b);
        }
    }

    public static void NowhereDoTheKnotsPileIntoAGlare()
    {
        foreach (double time in Times)
        {
            Knot[] knots = Both(time);
            foreach (Vec3d eye in Eyes())
            {
                double r, g, b;
                Brightest(knots, eye, out r, out g, out b);
                Check.True(b <= 0.7 && g <= 0.7 && r <= 0.7, "soft from " + eye.x.ToString("G3") + "," + eye.y.ToString("G3") + ","
                           + eye.z.ToString("G3") + " at " + time + " s: brightest " + r.ToString("F2") + " " + g.ToString("F2") + " " + b.ToString("F2"));
            }
        }
    }

    public static void TheKnotsStillShowFromTheWorldsAndFromKerbol()
    {
        double[] across = { 4840, 4840, 3e20 / 2.954e13 };
        Vec3d[] ways = { new Vec3d(1, 0, 0), new Vec3d(0, 0, 1), new Vec3d(0, 0, 1) };
        foreach (double time in Times)
        {
            Knot[] knots = Both(time);
            for (int e = 0; e < across.Length; e++)
            {
                double r, g, b;
                Brightest(knots, ways[e] * across[e], out r, out g, out b);
                Check.True(b >= 0.12, "something to see from eye " + e + ": brightest blue " + b.ToString("F2"));
            }
        }
    }

    // from a world the knots must be seen along the jet, not only as a smear at its far end
    public static void FromTheWorldsManyKnotsAreSeenStreamingAlongEachJet()
    {
        Vec3d eye = new Vec3d(0, 0, 4840);
        foreach (double time in Times)
        {
            Knot[] knots = Both(time);
            for (int jet = 0; jet < 2; jet++)
            {
                int seen = 0;
                for (int i = 0; i < JetKnots.PerJet; i++)
                {
                    Knot k = knots[jet * JetKnots.PerJet + i];
                    double across = k.Size / (k.At - eye).Length * 180 / Math.PI;
                    // well short of the spot the far end shrinks into
                    double off = Math.Acos(Math.Abs((k.At - eye).Normalized.y)) * 180 / Math.PI;
                    if (off >= 12 && across >= 0.3 && k.Colour.a * JetKnots.Share(k.At, k.Size, eye) >= 0.04) seen++;
                }
                Check.True(seen >= 30, "jet " + jet + " at " + time + " s: " + seen + " knots to see");
            }
        }
    }

    public static void NoKnotCanTurnTheSkyMagenta()
    {
        // magenta is red and blue without green: with green never under red, no number of them added up gets there
        foreach (double time in Times)
            foreach (Knot k in Both(time))
                Check.True(k.Colour.g >= k.Colour.r && k.Colour.b >= k.Colour.g,
                           "blue to white: " + k.Colour.r + " " + k.Colour.g + " " + k.Colour.b);
    }

    public static void KnotsRunOutwardsAndAreBornAndDieUnseen()
    {
        for (int i = 0; i < JetKnots.PerJet; i += 7)
        {
            Knot was = NorthKnots.At(i, 0);
            for (double t = 0.5; t <= 2 * JetKnots.RunSeconds; t += 0.5)
            {
                Knot now = NorthKnots.At(i, t);
                // back at the foot: it was all but gone at the tip, and starts again unseen
                if (now.At.y < was.At.y) Check.True(was.Colour.a < 0.02 && now.Colour.a < 0.02, "knot " + i + " jumps unseen at " + t);
                was = now;
            }
        }
    }

    public static void KnotsStayOnThePluginsJets()
    {
        foreach (double time in Times)
        {
            Knot[] knots = Both(time);
            for (int i = 0; i < knots.Length; i++)
            {
                int sign = i < JetKnots.PerJet ? 1 : -1;
                double length = sign > 0 ? North : South, d = knots[i].At.y * sign;
                Check.True(d >= 3 && d <= length, "along the jet: " + d);
                JetSample s = SkyMath.JetAt(new Vec3d(0, sign, 0), new Vec3d(sign, 0, 0), 3, length, d, Opening, Wobble, Collimation);
                Check.True((knots[i].At - s.Offset).Length <= s.HalfWidth, "inside the jet at " + d);
                Check.True(knots[i].Size > 0 && knots[i].Colour.a >= 0 && knots[i].Colour.a <= 1, "drawable");
            }
        }
    }

    // The jet's line is worked out once and read between its steps. A knot rides it through every pinch and bend: measured
    // in the jet's own half-widths, from its own line, it stays where it is all the way out.
    public static void EachKnotKeepsItsPlaceInTheJet()
    {
        for (int i = 0; i < JetKnots.PerJet; i += 11)
        {
            foreach (int sign in new[] { 1, -1 })
            {
                double length = sign > 0 ? North : South;
                bool first = true;
                Vec3d place = new Vec3d();
                double size = 0;
                for (double t = 0.13; t < JetKnots.RunSeconds; t += 1.7)
                {
                    Knot k = (sign > 0 ? NorthKnots : SouthKnots).At(i, t);
                    JetSample s = SkyMath.JetAt(new Vec3d(0, sign, 0), new Vec3d(sign, 0, 0), 3, length, k.At.y * sign, Opening, Wobble, Collimation);
                    Vec3d now = (k.At - s.Offset) * (1 / s.HalfWidth);
                    if (first) { place = now; size = k.Size / s.HalfWidth; first = false; }
                    Check.True((now - place).Length < 0.01, "knot " + i + " of jet " + sign + " strays " + (now - place).Length.ToString("F4") + " half-widths at " + k.At.y);
                    Check.True(Math.Abs(k.Size / s.HalfWidth / size - 1) < 0.01, "knot " + i + " of jet " + sign + " swells with the jet at " + k.At.y);
                }
            }
        }
    }
    public static void AKnotFadesAsTheSightRunsDownTheJet()
    {
        Vec3d knot = new Vec3d(0, 50000, 0);
        double[] degrees = { 1, 3, 12, 25, 45, 90, 135, 179 };
        double[] share = new double[degrees.Length];
        for (int i = 0; i < degrees.Length; i++)
        {
            double a = degrees[i] * Math.PI / 180;
            Vec3d eye = knot - new Vec3d(Math.Sin(a), Math.Cos(a), 0) * 40000;
            share[i] = JetKnots.Share(knot, 100, eye);
        }
        Check.Near(share[0], 0, 1e-9);
        Check.Near(share[1], 0, 1e-9);
        Check.True(share[2] > 0.02 && share[2] < share[3] && share[3] < 1, "coming up: " + share[2] + " " + share[3]);
        Check.Near(share[4], 1, 1e-9);
        Check.Near(share[5], 1, 1e-9);
        Check.Near(share[6], 1, 1e-9);
        Check.Near(share[7], 0, 1e-9);
    }

    // ---- as the pack draws them (SkyShapes.StreamingKnots), for a camera at the origin ----

    static readonly Vec3d Axis = new Vec3d(0, 1, 0), Side = new Vec3d(1, 0, 0);
    const double H = 2.954e13;

    static RecordingMesh Drawn(SkyLook look, Vec3d hole, double seconds, float light)
    {
        RecordingMesh m = new RecordingMesh();
        SkyLayers layers = new SkyLayers { Knots = m };
        new SkyShapes(look).StreamingKnots(layers, hole, Axis, Side, seconds, light);
        return m;
    }

    // every quad's middle, and how wide it looks from the camera
    static void Quads(RecordingMesh m, List<Vec3d> middles, List<double> wide)
    {
        foreach (int[] q in m.Quads)
        {
            Vec3d middle = (m.Positions[q[0]] + m.Positions[q[3]]) * 0.5;
            middles.Add(middle);
            wide.Add((m.Positions[q[1]] - m.Positions[q[0]]).Length / middle.Length);
        }
    }

    public static void EachKnotThatShowsIsDrawnWhereItIsAndAsWideAsItIs()
    {
        // by a world: 4840 horizon radii from the hole, square to the jets
        Vec3d eye = new Vec3d(4840, 0, 0), hole = eye * -H;
        SkyLook look = new SkyLook();
        List<Vec3d> middles = new List<Vec3d>();
        List<double> wide = new List<double>();
        Quads(Drawn(look, hole, 37.3, 1f), middles, wide);
        int shown = 0;
        Knot[] knots = Both(37.3);
        for (int i = 0; i < knots.Length; i++)
        {
            Knot k = knots[i];
            if (k.Colour.a * JetKnots.Share(k.At, k.Size, eye) < 1.0 / 255) continue;
            // the third axis is square to the other two: either way round serves, the knots lie round the jet alike
            Vec3d at = (k.At - eye) * H;
            Check.True(shown < middles.Count, "a quad for every knot that shows");
            Check.Near(middles[shown].x, at.x, 1e-6 * at.Length);
            Check.Near(middles[shown].y, at.y, 1e-6 * at.Length);
            Check.Near(Math.Abs(middles[shown].z), Math.Abs(at.z), 1e-6 * at.Length);
            Check.Near(wide[shown], k.Size / (k.At - eye).Length, 1e-9);
            shown++;
        }
        Check.True(middles.Count == shown && shown > 200, "as many quads as knots that show: " + middles.Count + " of " + shown);
        foreach (double w in wide) Check.True(w < 0.15, "no knot wider than a few degrees: " + w);
    }

    public static void DaylightAndTheJetSettingDimTheKnots()
    {
        Vec3d hole = new Vec3d(0, 0, 4840) * -H;
        Check.True(Drawn(new SkyLook(), hole, 5, 0f).Quads.Count == 0, "none in full daylight");
        Check.True(Drawn(new SkyLook { JetLight = 0 }, hole, 5, 1f).Quads.Count == 0, "none with the jets' light at nothing");
        RecordingMesh full = Drawn(new SkyLook(), hole, 5, 1f), half = Drawn(new SkyLook { JetLight = 0.5f }, hole, 5, 1f);
        double a = 0, b = 0;
        foreach (Rgba c in full.Colours) a += c.a;
        foreach (Rgba c in half.Colours) b += c.a;
        Check.True(b > 0.3 * a && b < 0.55 * a, "half the light with the setting halved: " + b / a);
    }

    public static void KnotsLeaveTheFootOfTheJetToARendererThatDrawsIt()
    {
        Vec3d eye = new Vec3d(4840, 0, 0), hole = eye * -H;
        double reach = 5000 * H;
        List<Vec3d> middles = new List<Vec3d>();
        List<double> wide = new List<double>();
        Quads(Drawn(new SkyLook { NearHandover = reach }, hole, 5, 1f), middles, wide);
        Check.True(middles.Count > 100, "still knots further out: " + middles.Count);
        foreach (Vec3d p in middles) Check.True((p - hole).Length >= 0.2 * reach, "none inside the other jet: " + (p - hole).Length / H);
    }

    public static void AKnotTheCameraFliesIntoFadesInsteadOfFillingTheScreen()
    {
        Vec3d knot = new Vec3d(0, 50000, 0);
        Check.Near(JetKnots.Share(knot, 3000, knot + new Vec3d(2000, 0, 0)), 0, 1e-9);
        Check.Near(JetKnots.Share(knot, 3000, knot + new Vec3d(12000, 0, 0)), 1, 1e-9);
        Check.Near(JetKnots.Share(knot, 3000, knot), 0, 1e-9);
    }
}
