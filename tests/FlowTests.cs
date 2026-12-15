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

    // How the picture on one piece moves through space, metres a second: how it slides over the piece, and how that moves.
    static bool Moves(RecordingMesh now, RecordingMesh soon, int[] q, out Vec3d velocity)
    {
        velocity = new Vec3d();
        Vec3d a = now.Positions[q[1]] - now.Positions[q[0]], b = now.Positions[q[2]] - now.Positions[q[0]];
        double au = now.Us[q[1]] - now.Us[q[0]], av = now.Vs[q[1]] - now.Vs[q[0]];
        double bu = now.Us[q[2]] - now.Us[q[0]], bv = now.Vs[q[2]] - now.Vs[q[0]];
        double su = soon.Us[q[0]] - now.Us[q[0]], sv = soon.Vs[q[0]] - now.Vs[q[0]], d = au * bv - av * bu;
        su -= Math.Round(su);       // the picture repeats
        sv -= Math.Round(sv);
        if (Math.Abs(d) < 1e-9 || (su == 0 && sv == 0)) return false;       // no picture on it, or a still one
        velocity = (a * ((sv * bu - su * bv) / d) + b * ((av * su - au * sv) / d) + soon.Positions[q[0]] - now.Positions[q[0]]) * (1 / Soon);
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
        Check.True(now.Quads.Count == soon.Quads.Count, what + ": the same pieces both times");
        int right = 0, wrong = 0;
        foreach (int[] q in now.Quads)
        {
            Vec3d velocity;
            if (Math.Max(now.Colours[q[0]].a, now.Colours[q[3]].a) < 0.004f || !Moves(now, soon, q, out velocity)) continue;
            if (Vec3d.Dot(velocity, way(Middle(now, q))) > 0) right++;
            else wrong++;
        }
        Check.True(right + wrong > 40, what + ": only " + (right + wrong) + " pieces to look at");
        Check.True(wrong < 0.05 * (right + wrong), what + ": on " + wrong + " of " + (right + wrong) + " pieces the gas runs the wrong way");
    }

    static readonly string[] Kinds = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon",
                                       "supergiant", "dust", "dwarf" };

    public static void TheGasOnABowShockStreamsBackFromItsTip()
    {
        Vec3d star = new Vec3d(3e9, -1e9, 6e10);
        foreach (Vec3d way in new[] { new Vec3d(1, 0.4, -0.2), new Vec3d(-0.3, 0.1, 1), new Vec3d(0, -1, -0.6) })
            Flows("a bow shock", t =>
            {
                RecordingMesh sheet = new RecordingMesh();
                SkyActivity.Bow(sheet, new RecordingMesh(), star, way * 5e6, 2e9, Gold, t, 1f);
                return sheet;
            }, at => way * -1);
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
            still.Spin = still.Twist = still.Uneven = still.Breathe = 0;
            foreach (int skin in new[] { 0, 1 })
            {
                if (skin == 0 && !(s.Rays > 0)) continue;
                // the second skin has the shells of gas with it that some stars throw off
                Flows("the corona of a " + kind + " star", t =>
                {
                    RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
                    SkyCorona.Draw(m[0], m[1], m[2], star, right, up, Radius, still, Gold, t, 1f);
                    return m[skin];
                }, at => at - star);
            }
            if (!(s.Wind > 0)) continue;
            Flows("the wind of a " + kind + " star", t =>
            {
                RecordingMesh bands = new RecordingMesh();
                SkyWind.Draw(new RecordingMesh(), new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, t, 1f, bands);
                return bands;
            }, at => at - star);
        }

        // and where the winds of two stars meet, out from the middle of the front between them
        Vec3d weaker = star + new Vec3d(4.5e9, 5e8, -1e9), between = (weaker - star).Normalized;
        Flows("the front between two stars", t =>
        {
            RecordingMesh sheet = new RecordingMesh();
            SkyActivity.Shock(sheet, new RecordingMesh(), star, weaker, Gold, t, 1f);
            return sheet;
        }, at => (at - star) - between * Vec3d.Dot(at - star, between));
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
                    if (!Moves(now[layer], soon[layer], q, out velocity)) continue;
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

    // A star carries the feet of its wind round with it, and what it has blown off trails behind as it turns: in the wind
    // round it, and in its corona as it is drawn on the sky.
    public static void AStarsWindAndCoronaTrailBehindItsTurning()
    {
        const double Radius = 1e9, Later = 0.2;
        Vec3d star = new Vec3d(0, 0, 4e10), pole = new Vec3d(0.2, 1, -0.1).Normalized, east, front, right, up;
        SkySurface.Frame(pole, out east, out front);
        SkyShapes.Facing(star, out right, out up);
        foreach (string kind in Kinds)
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
                    SkyWind.Draw(new RecordingMesh(), new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, 100, 1f, now);
                    SkyWind.Draw(new RecordingMesh(), new RecordingMesh(), star, pole, new Vec3d(1, 0, 0), Radius, s, Gold, 100 + Later, 1f, soon);
                    Vec3d foot = (now.Positions[0] + now.Positions[1]) * 0.5 - star, then = (soon.Positions[0] + soon.Positions[1]) * 0.5 - star;
                    Vec3d further = (now.Positions[10] + now.Positions[11]) * 0.5 - star;
                    Check.True(About(foot, then, pole) * face > 0, "the wind of " + what + " goes round against it");
                    Check.True(About(foot, further, pole) * face < 0, "the wind of " + what + " runs ahead of it");
                }
                if (s.Twist == 0) continue;
                // the corona's picture: how far round its streaks lie from the edge of the star to the outer rim, and where they go
                RecordingMesh first = new RecordingMesh(), second = new RecordingMesh(), other = new RecordingMesh();
                GlowStyle even = GlowStyles.For(kind, "PHA_" + kind + n);
                even.Flow = 0;
                SkyCorona.Draw(other, first, new RecordingMesh(), star, right, up, Radius, even, Gold, 100, 1f);
                SkyCorona.Draw(other, second, new RecordingMesh(), star, right, up, Radius, even, Gold, 100 + Later, 1f);
                int rows = 0;
                while (Math.Abs(first.Vs[rows + 1] - first.Vs[rows]) > 0 && first.Vs[rows + 1] > first.Vs[rows]) rows++;
                double round = first.Us[rows + 1] - first.Us[0], slid = second.Us[0] - first.Us[0];
                slid -= Math.Round(slid);
                double turns = -slid / round, lies = -(first.Us[rows] - first.Us[0]) / round;
                Check.True(turns != 0 && turns * lies < 0, "the corona of " + what + " runs ahead of its own turning");
            }
    }
}
