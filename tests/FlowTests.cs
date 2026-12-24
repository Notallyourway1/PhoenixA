using System;
using System.Collections.Generic;
using System.Globalization;
using PhoenixSky;

// Gas is drawn as a picture that slides over a surface, and it has to slide the way the gas goes. On the bow shocks it ran
// forwards, up to the tip, until that was noticed in the game. And what turns has to turn one way: a wind with its star,
// a disk with the worlds round it.
public static class FlowTests
{
    const double Soon = 0.01;       // seconds between the two looks
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);

    // How much of its picture lies on one piece: none where the picture is the same all the way along it.
    static double Picture(RecordingMesh m, int[] q)
    {
        return (m.Us[q[1]] - m.Us[q[0]]) * (double)(m.Vs[q[2]] - m.Vs[q[0]]) - (m.Vs[q[1]] - m.Vs[q[0]]) * (double)(m.Us[q[2]] - m.Us[q[0]]);
    }

    // The pieces with a picture on them, which is what can run the wrong way. The plain ones, the threads wound round the
    // jets, come and go between two looks as they drift through their dark patches.
    static List<int[]> Pictured(RecordingMesh m) { return m.Quads.FindAll(q => Math.Abs(Picture(m, q)) >= 1e-9); }

    // How the picture on one piece moves through space, metres a second: how it slides over the piece, and how that moves.
    // q, p: the piece's corners at the first look and at the second.
    static bool Moves(RecordingMesh now, int[] q, RecordingMesh soon, int[] p, out Vec3d velocity)
    {
        velocity = new Vec3d();
        Vec3d a = now.Positions[q[1]] - now.Positions[q[0]], b = now.Positions[q[2]] - now.Positions[q[0]];
        double au = now.Us[q[1]] - now.Us[q[0]], av = now.Vs[q[1]] - now.Vs[q[0]];
        double bu = now.Us[q[2]] - now.Us[q[0]], bv = now.Vs[q[2]] - now.Vs[q[0]];
        double su = soon.Us[p[0]] - now.Us[q[0]], sv = soon.Vs[p[0]] - now.Vs[q[0]], d = au * bv - av * bu;
        su -= Math.Round(su);       // the picture repeats
        sv -= Math.Round(sv);
        if (Math.Abs(d) < 1e-9 || (su == 0 && sv == 0)) return false;       // no picture on it, or a still one
        velocity = (a * ((sv * bu - su * bv) / d) + b * ((av * su - au * sv) / d) + soon.Positions[p[0]] - now.Positions[q[0]]) * (1 / Soon);
        return true;
    }

    static Vec3d Middle(RecordingMesh m, int[] q)
    {
        return (m.Positions[q[0]] + m.Positions[q[1]] + m.Positions[q[2]] + m.Positions[q[3]]) * 0.25;
    }

    // way: which way the gas goes at a place. A few pieces may differ: a ribbon is folded on the inside of a sharp bend.
    static void Flows(string what, Func<double, RecordingMesh> draw, Func<Vec3d, Vec3d> way)
    {
        RecordingMesh now = draw(4), soon = draw(4 + Soon);
        List<int[]> pieces = Pictured(now), later = Pictured(soon);
        Check.True(pieces.Count == later.Count, what + ": the same pieces both times, " + pieces.Count + " and " + later.Count);
        int right = 0, wrong = 0;
        for (int i = 0; i < pieces.Count; i++)
        {
            int[] q = pieces[i];
            Vec3d velocity;
            if (Math.Max(now.Colours[q[0]].a, now.Colours[q[3]].a) < 0.004f || !Moves(now, q, soon, later[i], out velocity)) continue;
            if (Vec3d.Dot(velocity, way(Middle(now, q))) > 0) right++;
            else wrong++;
        }
        Check.True(right + wrong > 40, what + ": only " + (right + wrong) + " pieces to look at");
        Check.True(wrong < 0.05 * (right + wrong), what + ": on " + wrong + " of " + (right + wrong) + " pieces the gas runs the wrong way");
    }

    static readonly string[] Kinds = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon",
                                       "supergiant", "dust", "dwarf" };

    // the same for threads of gas laid along a line: the picture on them runs from the line's first point to its last
    static void RunsOn(string what, Func<double, RecordingMesh> draw)
    {
        RecordingMesh now = draw(4), soon = draw(4 + Soon);
        Check.True(now.Quads.Count == soon.Quads.Count, what + ": the same pieces both times, " + now.Quads.Count + " and " + soon.Quads.Count);
        int right = 0, wrong = 0;
        for (int i = 0; i < now.Quads.Count; i++)
        {
            int[] q = now.Quads[i];
            Vec3d velocity;
            if (Math.Max(now.Colours[q[0]].a, now.Colours[q[3]].a) < 0.004f || !Moves(now, q, soon, soon.Quads[i], out velocity)) continue;
            if (Vec3d.Dot(velocity, (now.Positions[q[2]] + now.Positions[q[3]]) - (now.Positions[q[0]] + now.Positions[q[1]])) > 0) right++;
            else wrong++;
        }
        Check.True(right + wrong > 40, what + ": only " + (right + wrong) + " pieces to look at");
        Check.True(wrong < 0.05 * (right + wrong), what + ": on " + wrong + " of " + (right + wrong) + " pieces the gas runs the wrong way");
    }

    public static void TheStreamBetweenAPairRunsFromTheOneToTheOther()
    {
        Func<double, bool, RecordingMesh> draw = delegate(double t, bool threads)
        {
            RecordingMesh gas = new RecordingMesh(), sheet = new RecordingMesh();
            SkyStream.Draw(gas, sheet, new RecordingMesh(), new Vec3d(1e9, 0, 8e9), new Vec3d(-1e9, 0, 8e9), 2.78e8, new Vec3d(0, 1, 0), Gold, t, 1f);
            return threads ? gas : sheet;
        };
        RunsOn("the falling gas", t => draw(t, true));
        RunsOn("the gas that winds in", t => draw(t, false));
    }

    // The same for soft lines, which have no picture on them: the clots of light run from a line's first point to its last. from: where on each line to
    // begin looking (at the foot of what still grows the light itself climbs); least: only lines of so many points.
    static void ClotsRunOn(string what, Func<double, RecordingMesh> draw, double from = 0.05, int least = 0)
    {
        double on = GasLines.Runs(GasLines.Part(draw(4), true), GasLines.Part(draw(4 + Soon), true), from, 0.95, least) / Soon;
        Check.True(on > 0.2, what + ": the gas runs on by " + on + " points a second");
    }

    // What leaves for good, and a surge while it climbs. (The gas of a loop that stands on both feet drains down its two legs, or climbs them: GasTests.)
    public static void WhatAStarThrowsOffStreamsAwayFromIt()
    {
        const double Radius = 1e9;
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized, meridian = new Vec3d(1, 0, 0);
        foreach (string kind in new[] { "yellow", "hot", "ember" })
            for (int seed = 1; seed < 5; seed++)
                foreach (int what in new[] { SkyEruptions.Jet, SkyEruptions.Surge, SkyEruptions.Blobs })
                {
                    GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
                    Eruption e = SkyEruptions.Make(s, what, seed);
                    e.Arcade = false;
                    // seen a little from the side, or the star would hide it
                    Vec3d foot = new SkyWind.Frame(pole, meridian).Direction(e.Latitude, e.Longitude);
                    Vec3d star = (Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized - foot * 0.5).Normalized * (12 * Radius);
                    // the look at 4 seconds is a third of the way through its life: a surge is still climbing then
                    Func<double, RecordingMesh> draw = t =>
                    {
                        RecordingMesh gas = new RecordingMesh();
                        SkyEruptions.Draw(gas, new RecordingMesh(), star, pole, meridian, Radius, s, Gold,
                                          SkyEruptions.At(e, 0.33 + (t - 4) / e.Duration), 1f);
                        return gas;
                    };
                    // (a blob is one short line that goes out as a whole; the streamer they ride along has the long ones)
                    ClotsRunOn("eruption " + what + " of a " + kind + " star", draw, 0.3, what == SkyEruptions.Blobs ? 20 : 0);
                    if (what != SkyEruptions.Blobs) continue;
                    RecordingMesh now = draw(4), soon = draw(4 + Soon);
                    List<List<int>> one = GasLines.Of(now).FindAll(r => r.Count < 20), two = GasLines.Of(soon).FindAll(r => r.Count < 20);
                    Check.True(one.Count > 0 && one.Count == two.Count, "a " + kind + " star's blobs: " + one.Count + " and " + two.Count);
                    for (int i = 0; i < one.Count; i++)
                    {
                        double out_ = (GasLines.Middle(soon, two[i][8]) - star).Length - (GasLines.Middle(now, one[i][8]) - star).Length;
                        Check.True(out_ > 0.01 * Soon * Radius, "a blob of a " + kind + " star goes out by " + out_ / Soon / Radius + " radii a second");
                    }
                }
    }

    // The gas of a loop on both feet: up both legs of a rope, which is thrown off, and down both of one that lifts off slowly or falls back.
    public static void TheGasOfALoopRunsAlongItsLegs()
    {
        const double Radius = 1e9;
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized, meridian = new Vec3d(1, 0, 0);
        foreach (int what in new[] { SkyEruptions.Rope, SkyEruptions.Lift, SkyEruptions.Failed })
        {
            double one = 0, two = 0;
            foreach (string kind in new[] { "yellow", "blue", "ember" })
                for (int seed = 1; seed < 6; seed++)
                {
                    GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
                    Eruption e = SkyEruptions.Make(s, what, seed);
                    e.Arcade = false;
                    Vec3d foot = new SkyWind.Frame(pole, meridian).Direction(e.Latitude, e.Longitude), star = Vec3d.Cross(foot, new Vec3d(0.3, 0.2, 1)).Normalized * (12 * Radius);
                    RecordingMesh[] m = new RecordingMesh[2];
                    for (int k = 0; k < 2; k++)
                    {
                        RecordingMesh gas = new RecordingMesh();
                        // (while it hangs there or has just left: what it lights and how high it stands changes little then)
                        SkyEruptions.Draw(gas, new RecordingMesh(), star, pole, meridian, Radius, s, Gold, SkyEruptions.At(e, (what == SkyEruptions.Failed ? 0.45 : 0.25) + k * Soon / e.Duration), 1f);
                        m[k] = GasLines.Part(gas, true);
                    }
                    one += GasLines.Runs(m[0], m[1], 0.12, 0.42, 40);
                    two += GasLines.Runs(m[0], m[1], 0.58, 0.88, 40);
                }
            Check.True(what == SkyEruptions.Rope ? one > 0 && two < 0 : one < 0 && two > 0, "the gas of eruption " + what + " runs " + one + " along its first leg, " + two + " along its second");
        }
    }

    public static void TheGasOnABowShockStreamsBackFromItsTip()
    {
        Vec3d star = new Vec3d(3e9, -1e9, 6e10);
        foreach (Vec3d way in new[] { new Vec3d(1, 0.4, -0.2), new Vec3d(-0.3, 0.1, 1), new Vec3d(0, -1, -0.6) })
        {
            // round the star and past it: from the tip the gas runs out to the sides first
            Func<double, RecordingMesh> threads = t =>
            {
                RecordingMesh gas = new RecordingMesh();
                SkyActivity.Bow(gas, new RecordingMesh(), star, way * 5e6, 2e9, Gold, t, 1f);
                return gas;
            };
            RunsOn("a bow shock", threads);
            RecordingMesh now = threads(4);
            foreach (List<int> line in now.Ribbons())
                Check.True(Vec3d.Dot(now.Positions[line[line.Count - 1]] - now.Positions[line[0]], way) < 0, "a thread of a bow shock runs forwards");
        }
    }

    // A shell's corners, ring by ring from its tip back: how far each stands off its star, or how bright it is, beside the rest
    // of its ring. Rings that hardly show are left at 0.
    static double[,] Rings(RecordingMesh shell, Vec3d star, Vec3d way, bool light)
    {
        Func<int, bool> atTip = i => RecordingMesh.Angle(shell.Positions[i] - star, way) < 1e-6;
        int skins = 0;
        while (atTip(skins)) skins++;
        int slice = skins;
        while (!atTip(slice)) slice++;
        int rings = slice / skins, slices = shell.Positions.Count / slice - 1;      // the last slice is the first again
        double[,] all = new double[rings, slices];
        double[] mean = new double[rings];
        double most = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < slices; s++)
            {
                for (int k = 0; k < skins; k++)
                {
                    int i = s * slice + r * skins + k;
                    all[r, s] += light ? shell.Colours[i].a : (shell.Positions[i] - star).Length;
                }
                mean[r] += all[r, s] / slices;
            }
            most = Math.Max(most, mean[r]);
        }
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < slices; s++) all[r, s] = light && mean[r] < 0.1 * most ? 0 : all[r, s] / mean[r] - 1;
        return all;
    }

    // how alike the rings now and the rings so many further back a little later are: 1 is the same, 0 nothing alike
    static double Alike(double[,] now, double[,] later, int further)
    {
        double both = 0, a = 0, b = 0;
        for (int r = Math.Max(0, -further); r < now.GetLength(0) && r + further < now.GetLength(0); r++)
            for (int s = 0; s < now.GetLength(1); s++)
            {
                both += now[r, s] * later[r + further, s];
                a += now[r, s] * now[r, s];
                b += later[r + further, s] * later[r + further, s];
            }
        return both / Math.Sqrt(a * b);
    }

    // The front itself has no picture to follow: clots of gas light it, and waves lift it. They have to run back from its tip
    // as the threads do, or the front seems to be sucked in at the tip.
    public static void SoDoTheClotsAndTheWavesOnItsShell()
    {
        const double Later = 5.0 / 3;       // seconds, in which the clots pass three rings and the waves about two
        Vec3d star = new Vec3d(3e9, -1e9, 6e10);
        foreach (Vec3d way in new[] { new Vec3d(1, 0.4, -0.2), new Vec3d(-0.3, 0.1, 1) })
            foreach (double at in new[] { 4.0, 300 })
            {
                RecordingMesh now = new RecordingMesh(), soon = new RecordingMesh();
                SkyActivity.Bow(new RecordingMesh(), now, star, way * 5e6, 2e9, Gold, at, 0.3f);
                SkyActivity.Bow(new RecordingMesh(), soon, star, way * 5e6, 2e9, Gold, at + Later, 0.3f);
                foreach (bool light in new[] { true, false })
                {
                    double[,] first = Rings(now, star, way, light), then = Rings(soon, star, way, light);
                    int rings = light ? 3 : 2;
                    double back = Alike(first, then, rings), forward = Alike(first, then, -rings);
                    Check.True(back > 0.7 && back > forward + 0.4, (light ? "the clots" : "the waves") + " of a bow shock run back: alike by " + back + " that way, " + forward + " the other");
                }
            }
    }

    public static void WindsCoronasAndFrontsStreamAwayFromTheirStar()
    {
        const double Radius = 1e9;
        Vec3d star = new Vec3d(2e9, 1e9, 4e10), pole = new Vec3d(0.25, 1, -0.3).Normalized, right, up;
        SkyShapes.Facing(star, out right, out up);
        foreach (string kind in Kinds)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind), still = GlowStyles.For(kind, "PHA_" + kind);
            // the flow alone: as it turns, and as its ragged outline breathes, a corona carries some pieces inwards
            still.Twist = still.Uneven = still.Breathe = 0;
            foreach (int skin in new[] { 0, 1 })
            {
                if (skin == 0 && !(s.Rays > 0)) continue;
                // the second skin has the shells of gas with it that some stars throw off
                Flows("the corona of a " + kind + " star", t =>
                {
                    RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
                    SkyCorona.Draw(m[0], m[1], m[2], star, right, up, pole, Radius, still, Gold, t, 1f);
                    return m[skin];
                }, at => at - star);
            }
            if (!(s.Wind > 0)) continue;
            s.Eruptions = 0;                                   // what it throws off has a test of its own
            Func<double, RecordingMesh> wind = t =>
            {
                RecordingMesh soft = new RecordingMesh();
                SkyWind.Draw(soft, new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, t, 1f);
                return soft;
            };
            ClotsRunOn("the streams of a " + kind + " star's wind", wind);
            // each streak, a moment later, is a little way off, and farther out (some leave in the meantime and some go out)
            RecordingMesh now = GasLines.Part(wind(4), false), soon = GasLines.Part(wind(4 + Soon), false);
            int moved = 0;
            foreach (int[] q in now.Quads)
            {
                Vec3d head = GasLines.Middle(now, q[2]), on = new Vec3d(Radius, 0, 0);
                foreach (int[] p in soon.Quads)
                    if ((GasLines.Middle(soon, p[2]) - head).Length < on.Length) on = GasLines.Middle(soon, p[2]) - head;
                if (on.Length > 0.05 * Radius) continue;
                Check.True(Vec3d.Dot(on, head - star) > 0, "a streak in the wind of a " + kind + " star comes back");
                moved++;
            }
            Check.True(moved > 40, "streaks in the wind of a " + kind + " star: " + moved);
        }

        // and where the winds of two stars meet, out from the middle of the front between them
        Vec3d weaker = star + new Vec3d(4.5e9, 5e8, -1e9), between = (weaker - star).Normalized;
        Func<double, RecordingMesh> front = t =>
        {
            RecordingMesh gas = new RecordingMesh();
            SkyActivity.Shock(new RecordingMesh(), gas, star, 1.39e9, weaker, 1.25e9, Gold, t, 1f);
            return gas;
        };
        ClotsRunOn("the gas of the front between two stars", front);
        RecordingMesh meets = front(4);
        foreach (List<int> line in GasLines.Of(meets))
        {
            Vec3d first = GasLines.Middle(meets, line[0]) - star, last = GasLines.Middle(meets, line[line.Count - 1]) - star;
            Check.True(Vec3d.Cross(last, between).Length > Vec3d.Cross(first, between).Length, "a line of the front between two stars runs inwards");
        }
    }

    static readonly Vec3d Sight = new Vec3d(0.72776, -0.67816, 0.10228).Normalized, Axis = SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)),
                          Side = Vec3d.Cross(Axis, Sight).Normalized;

    public static void TheJetsStreamAwayFromTheHole()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double away in new[] { 4e15, 3e17, 3e18 })
            foreach (int layer in new[] { 9, 10 })
            {
                Vec3d hole = Sight * away;
                Flows("a jet from " + away + " m", t =>
                {
                    RecordingMesh[] meshes;
                    shapes.Jets(ShapeTests.Layers(out meshes), hole, Sight, Axis, Side, t, 1f);
                    return meshes[layer];
                }, at => Axis * Math.Sign(Vec3d.Dot(at - hole, Axis)));
            }
    }

    public static void TheGatesDrawTheirGasIn()
    {
        Vec3d gate = new Vec3d(1e5, -5e4, 2e6), right, up;
        SkyShapes.Facing(gate, out right, out up);
        foreach (int seed in new[] { 3, 8, 21, 55 })
            Flows("a gate's arms", t =>
            {
                RecordingMesh flow = new RecordingMesh();
                SkyGate.Draw(new GateLayers { Light = new RecordingMesh(), Flow = flow, Motes = new RecordingMesh() }, gate, right, up, 1e5, seed, Gold, t, 1f);
                return flow;
            }, at => gate - at);
    }

    // ---- which way round ----

    // above 0: forwards about the axis, as the plugin's and the shaders' cross products have it
    static double About(Vec3d from, Vec3d to, Vec3d axis) { return Vec3d.Dot(Vec3d.Cross(from, to), axis); }

    // Where a body is, so many radians past its ascending node, as the game works it out: in the orbit's own frame, y and z
    // then changed over. (Held against the game's own Orbit class.)
    static Vec3d Place(CfgNode orbit, double past)
    {
        double i = orbit.Number("inclination") * Math.PI / 180, node = orbit.Number("longitudeOfAscendingNode") * Math.PI / 180;
        double x = Math.Cos(node) * Math.Cos(past) - Math.Sin(node) * Math.Sin(past) * Math.Cos(i);
        double y = Math.Sin(node) * Math.Cos(past) + Math.Cos(node) * Math.Sin(past) * Math.Cos(i);
        return new Vec3d(x, Math.Sin(past) * Math.Sin(i), y);
    }

    static Vec3d Vector(string text)
    {
        string[] p = text.Split(',');
        return new Vec3d(double.Parse(p[0], CultureInfo.InvariantCulture), double.Parse(p[1], CultureInfo.InvariantCulture),
                         double.Parse(p[2], CultureInfo.InvariantCulture)).Normalized;
    }

    // Both holes' disks turn the way what is round them goes: the worlds round Phoenix A, the star X1 feeds on. The game's
    // orbits go backwards about their axis, so both mods that draw a disk have to be told to turn it backwards.
    public static void TheDisksTurnWithWhatGoesRoundTheHoles()
    {
        foreach (string hole in new[] { "PhoenixA", "PHA_X1" })
        {
            CfgNode lens = ConfigTests.All("Singularity_object").Find(n => n.Value("name") == hole);
            Vec3d axis = Vector(lens.Value("accretionDiskNormal"));
            Check.True(lens.Number("accretionDiskRotationSpeed") < 0, hole + ": Singularity turns the disk backwards");
            foreach (CfgNode n in ConfigTests.All("STELLAREFFECTS_BLACKHOLE:NEEDS[StellarEffects,Singularity,KopernicusExpansion]"))
                if (n.Value("body") == hole) Check.Near(n.Number("spin"), -1, 0);
            int seen = 0;
            foreach (CfgNode b in ConfigTests.Bodies().Values)
            {
                CfgNode orbit = b.Node("Orbit");
                // the stars round Phoenix A have orbits of their own, and the gates round X1 too
                bool star = b.Node("ScaledVersion") != null && b.Node("ScaledVersion").Value("type") == "Star";
                if (orbit == null || orbit.Value("referenceBody") != hole || star != (hole == "PHA_X1")) continue;
                seen++;
                Check.True(About(Place(orbit, 0.3), Place(orbit, 0.4), axis) < 0, b.Value("name") + " goes round " + hole + " against its disk");
            }
            Check.True(seen > 0, "nothing goes round " + hole);
        }
    }

    // The plugin's own disk, for when no other mod can draw one: it turns the same way, and the side of it that looks
    // brighter is the one whose gas comes towards you.
    public static void TheDisksStreaksComeTowardsYouOnItsBrightSide()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double tilt in new[] { -0.9, -0.3, 0.3, 0.9 })
        {
            Vec3d toward = (Sight - Axis * Vec3d.Dot(Sight, Axis)).Normalized * Math.Cos(tilt) + Axis * Math.Sin(tilt), hole = toward * 4e15;
            RecordingMesh[] now, soon;
            shapes.StandIn(ShapeTests.Layers(out now), hole, toward, Axis, Side, 4, 1f);
            shapes.StandIn(ShapeTests.Layers(out soon), hole, toward, Axis, Side, 4 + Soon, 1f);
            int right = 0, wrong = 0, with = 0, against = 0;
            foreach (int layer in new[] { 4, 8 })                       // the far and the near half
            {
                double mean = 0;
                foreach (Rgba c in now[layer].Colours) mean += c.a / now[layer].Colours.Count;
                foreach (int[] q in now[layer].Quads)
                {
                    Vec3d velocity, middle = Middle(now[layer], q);
                    if (!Moves(now[layer], q, soon[layer], q, out velocity)) continue;
                    if (About(middle - hole, velocity, Axis) < 0) with++;
                    else against++;
                    double light = now[layer].Colours[q[0]].a / mean;
                    if (Math.Abs(light - 1) < 0.15) continue;
                    if (Vec3d.Dot(velocity, middle) < 0 == light > 1) right++;
                    else wrong++;
                }
            }
            Check.True(with > 400 && against == 0, "the disk's streaks turn with the worlds: " + with + " pieces do, " + against + " do not");
            Check.True(right + wrong > 400, "only " + (right + wrong) + " pieces of the disk to look at");
            Check.True(wrong < 0.01 * right, "on " + wrong + " of " + (right + wrong) + " pieces of the disk the gas goes away from you where it is bright");

            // the light bent round the hole comes from the same disk: one side of it against the other
            RecordingMesh arc = now[5];
            for (int i = 0; i < arc.Positions.Count; i += 2)             // its inner edge
            {
                Vec3d at = arc.Positions[i] - hole, goes = Vec3d.Cross(at, Axis);         // backwards about the axis
                double coming = -Vec3d.Dot(goes.Normalized, toward), opposite = 0, nearest = 1e300;
                if (Math.Abs(coming) < 0.5) continue;
                for (int j = 0; j < arc.Positions.Count; j += 2)
                {
                    double off = (arc.Positions[j] - hole + at).Length;
                    if (off < nearest) { nearest = off; opposite = arc.Colours[j].a; }
                }
                Check.True(arc.Colours[i].a > opposite == coming > 0, "the light bent round the hole is brightest on the side going away");
            }
        }
    }

    // How far round the tongues of a corona lie at one row of its drawing from where they lie at another, in steps: by which of its
    // light fits best on which
    static int TonguesLie(RecordingMesh corona, int rows, int inner, int outer)
    {
        int best = 0, n = SkyCorona.Around;
        double least = double.MaxValue, inside = 0, outside = 0;
        for (int a = 0; a < n; a++) { inside += corona.Colours[a * rows + inner].a / n; outside += corona.Colours[a * rows + outer].a / n; }
        for (int k = -n / 2; k < n / 2; k++)
        {
            double off = 0;
            for (int a = 0; a < n; a++)
            {
                double d = corona.Colours[(a + k + n) % n * rows + outer].a / outside - corona.Colours[a * rows + inner].a / inside;
                off += d * d;
            }
            if (off < least) { least = off; best = k; }
        }
        return best;
    }

    // How far a corona lags changes over at the star's equator, and quickly: a Wolf-Rayet star's spiral, and the magnetar's, are what one
    // knows them by, and one mostly looks at a star from not far over its equator.
    public static void ASpiralShowsFromMostPlacesOneLooksFrom()
    {
        Vec3d pole = new Vec3d(0.2, 1, -0.1).Normalized, aside = Vec3d.Cross(pole, new Vec3d(0.3, 0.1, 1)).Normalized;
        foreach (string kind in Kinds)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double last = 0;
            for (int degrees = 0; degrees <= 90; degrees++)
            {
                double a = degrees * Math.PI / 180;
                Vec3d camera = pole * Math.Sin(a) + aside * Math.Cos(a);
                double lag = SkyCorona.Lag(s, pole, camera * -4e10), south = SkyCorona.Lag(s, pole, (pole * -Math.Sin(a) + aside * Math.Cos(a)) * -4e10);
                string from = "a " + kind + " star from " + degrees + " degrees";
                Check.Near(lag, -south, 1e-9);
                if (s.Twist == 0) { Check.Near(lag, 0, 1e-12); continue; }
                double share = lag / s.Twist;
                Check.True(share >= last - 1e-9 && share - last < 0.07, from + " shows " + share + " of its spiral, and " + last + " a degree before");
                if (degrees >= 15) Check.True(share > 0.5, from + " shows only " + share + " of its spiral");
                last = share;
            }
            if (s.Twist != 0) Check.Near(last, 1, 1e-9);
        }
    }

    // A star carries the feet of its wind round with it, and what it has blown off trails behind as it turns: in the wind
    // round it, and in its corona as it is drawn on the sky. Seen from its south it turns the other way round: a corona that lagged the
    // same way on the screen from everywhere ran ahead there, and against the wind. From over its equator it lags neither way.
    public static void AStarsWindAndCoronaTrailBehindItsTurning()
    {
        const double Radius = 1e9, Later = 0.2;
        Vec3d star = new Vec3d(0, 0, 4e10), pole = new Vec3d(0.2, 1, -0.1).Normalized, east, front, right, up;
        SkySurface.Frame(pole, out east, out front);
        SkyShapes.Facing(star, out right, out up);
        List<string> kinds = new List<string>(Kinds) { "magnetar" };
        foreach (string kind in kinds)
            for (int n = 0; n < 8; n++)
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_" + kind + n);
                string what = "a " + kind + " star (" + n + ")";
                double latitude, longitude, size;
                SkySurface.SpotPlace(s, 0, 100, out latitude, out longitude, out size);
                Vec3d was = SkySurface.Direction(pole, east, front, latitude, longitude);
                SkySurface.SpotPlace(s, 0, 100 + Later, out latitude, out longitude, out size);
                double face = About(was, SkySurface.Direction(pole, east, front, latitude, longitude), pole);
                Check.True(face != 0, what + " turns");
                if (s.Wind > 0)
                {
                    RecordingMesh now = new RecordingMesh(), soon = new RecordingMesh();
                    SkyWind.Draw(now, new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, 100, 1f);
                    SkyWind.Draw(soon, new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, 100 + Later, 1f);
                    Vec3d foot = (now.Positions[0] + now.Positions[1]) * 0.5 - star, then = (soon.Positions[0] + soon.Positions[1]) * 0.5 - star;
                    Vec3d further = (now.Positions[10] + now.Positions[11]) * 0.5 - star;
                    Check.True(About(foot, then, pole) * face > 0, "the wind of " + what + " goes round against it");
                    Check.True(About(foot, further, pole) * face < 0, "the wind of " + what + " runs ahead of it");
                }
                if (s.Twist == 0) continue;
                // The corona, looking down on the star's north, up from its south, and from over its equator: how far round its
                // streaks and its tongues lie from the edge of the star to the outer rim, and which way the star goes round there.
                foreach (int end in new[] { -1, 1, 0 })
                {
                    Vec3d there = end == 0 ? Vec3d.Cross(pole, new Vec3d(0.3, 0.1, 1)).Normalized * 4e10 : pole * (end * 4e10), across, along;
                    string from = what + (end < 0 ? " seen from its north" : end > 0 ? " seen from its south" : " seen from over its equator");
                    SkyShapes.Facing(there, out across, out along);
                    RecordingMesh rays = new RecordingMesh(), clouds = new RecordingMesh();
                    GlowStyle even = GlowStyles.For(kind, "PHA_" + kind + n);
                    even.Flow = 0;
                    if (kind == "magnetar") even.Shells = 0;
                    SkyCorona.Draw(rays, clouds, new RecordingMesh(), there, across, along, pole, Radius, even, Gold, 100, 1f);
                    StarUniforms shader = new StarUniforms();
                    Check.True(StarImpostor.Fill(shader, there, along, pole, Radius, s, Gold, 100, s.Surface == SkySurface.None ? 0f : 1f, 1f), from + " is drawn");
                    Vec3d one = SkySurface.Direction(pole, east, front, 0, 0), next = SkySurface.Direction(pole, east, front, 0, 2 * Math.PI * Later * s.SurfaceTurn);
                    double turns = Vec3d.Dot(one, across) * Vec3d.Dot(next, along) - Vec3d.Dot(one, along) * Vec3d.Dot(next, across);
                    // (the shader adds its lag to where it reads the pattern, so the pattern itself lies the other way: ItsCoronaLagsAsFarAsItIsTold)
                    if (end == 0) Check.True(Math.Abs(shader.Motion[2]) < 1e-6, "in the shader the corona of " + from + " lags to one side, by " + shader.Motion[2]);
                    else Check.True(turns != 0 && turns * -shader.Motion[2] < 0, "in the shader the corona of " + from + " runs ahead of its turning");
                    foreach (RecordingMesh skin in new[] { rays, clouds })
                    {
                        if (skin.Positions.Count == 0) continue;            // (not every kind has both)
                        string which = skin == rays ? "the rays of " : "the clouds of ";
                        int rows = 0;
                        while (skin.Vs[rows + 1] > skin.Vs[rows]) rows++;
                        double lies = -(skin.Us[rows] - skin.Us[0]) / (skin.Us[rows + 1] - skin.Us[0]);
                        if (end == 0)
                        {
                            Check.True(Math.Abs(lies) < 1e-6, which + from + " lag to one side, by " + lies);
                            continue;
                        }
                        Check.True(turns * lies < 0, which + from + " run ahead of its turning");
                        int tongues = TonguesLie(skin, rows + 1, 1, 4);
                        Check.True(turns * tongues < 0, "the tongues in " + which + from + " run ahead of its turning: they lie " + tongues + " steps on");
                    }
                }
            }
    }
}
