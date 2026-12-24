using System;
using System.Collections.Generic;
using PhoenixSky;

// The camera goes round things and zooms in and out, and KSP turns its whole world under it: nothing in the picture may
// leap, whirl round or wink out because of that.
public static class CameraTests
{
    const double Rs = 2.954e13, Radius = 1e9;
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    static readonly Vec3d Sight = new Vec3d(0.72776, -0.67816, 0.10228).Normalized, Axis = SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)),
                          Side = Vec3d.Cross(Axis, Sight).Normalized;

    // the game's map camera turns round the upright axis and tips up and down by less than 55 degrees
    static readonly double[] Pitches = { -0.95, -0.5, -0.2, 0.0, 0.3, 0.6, 0.95 };

    static Vec3d From(double heading, double pitch)
    {
        return new Vec3d(Math.Cos(pitch) * Math.Cos(heading), Math.Sin(pitch), Math.Cos(pitch) * Math.Sin(heading));
    }

    // about the upright axis, as KSP turns the world while a craft is low over a turning planet
    static Vec3d Turned(Vec3d v, double angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        return new Vec3d(v.x * c - v.z * s, v.y, v.x * s + v.z * c);
    }

    // ---- what is laid out on a direction ----
    public static void NothingLaidOutOnADirectionLeapsAsItTurns()
    {
        foreach (double pitch in Pitches)
        {
            Vec3d east, front, eastWas, frontWas;
            SkySurface.Frame(From(0, pitch), out eastWas, out frontWas);
            for (double heading = 0.01; heading < 6.3; heading += 0.01)
            {
                SkySurface.Frame(From(heading, pitch), out east, out front);
                double moved = Math.Max((east - eastWas).Length, (front - frontWas).Length);
                if (moved > 0.02) Check.True(false, "a steady turn, not a leap of " + moved + " at heading " + heading + ", pitch " + pitch);
                eastWas = east;
                frontWas = front;
            }
        }
    }

    public static void TheFrameIsSquareWhicheverWayItPoints()
    {
        foreach (Vec3d d in new[] { new Vec3d(0, 1, 0), new Vec3d(0, -1, 0), new Vec3d(1, 0, 0), new Vec3d(0, 0, -1), Pole,
                                    new Vec3d(1e-9, 1, 0).Normalized, new Vec3d(0.9, 0.1, 0.42).Normalized })
        {
            Vec3d east, front;
            SkySurface.Frame(d, out east, out front);
            Check.Near(east.Length, 1, 1e-9);
            Check.Near(front.Length, 1, 1e-9);
            Check.Near(Vec3d.Dot(east, d), 0, 1e-9);
            Check.Near(Vec3d.Dot(front, d), 0, 1e-9);
            Check.Near(Vec3d.Dot(front, east), 0, 1e-9);
            // longitude runs the same way round for every one of them
            Check.True(Vec3d.Dot(Vec3d.Cross(front, d), east) > 0.99, "handed the same way");
        }
    }

    // its spots and grain are measured from that frame: it has to turn with the star when the world does
    public static void AStarsFaceDoesNotSlipRoundAsTheWorldTurns()
    {
        Vec3d east, front, eastThen, frontThen;
        SkySurface.Frame(Pole, out east, out front);
        foreach (double angle in new[] { 0.5, 1.7, 3.0, 5.5 })
        {
            SkySurface.Frame(Turned(Pole, angle), out eastThen, out frontThen);
            double slipped = Math.Max((eastThen - Turned(east, angle)).Length, (frontThen - Turned(front, angle)).Length);
            Check.True(slipped < 1e-9, "its longitudes slip by " + slipped + " when the world has turned by " + angle);
        }
    }

    // a magnetar's field lines are carried round by its spin like a solid thing
    public static void AMagnetarsFieldTurnsAllOfAPiece()
    {
        GlowStyle s = GlowStyles.For("magnetar", "PHA_P1");
        Vec3d at = new Vec3d(0.1, -0.05, 1).Normalized * (300 * Radius), p = Pole;
        RecordingMesh before = new RecordingMesh(), after = new RecordingMesh();
        SkyActivity.Magnet(before, before, at, Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
        SkyActivity.Magnet(after, after, at, Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.6, 1f);
        Check.True(before.Positions.Count == after.Positions.Count && before.Positions.Count > 1000, "the same lines both times");
        double turn = 2 * Math.PI * 0.6 / 3.76, c = Math.Cos(turn), k = Math.Sin(turn), worst = 0, worstBack = 0;
        for (int i = 0; i + 1 < before.Positions.Count; i += 2)
        {
            Vec3d a = (before.Positions[i] + before.Positions[i + 1]) * 0.5 - at, b = (after.Positions[i] + after.Positions[i + 1]) * 0.5 - at;
            Vec3d one = a * c + Vec3d.Cross(p, a) * k + p * (Vec3d.Dot(p, a) * (1 - c)), other = a * c - Vec3d.Cross(p, a) * k + p * (Vec3d.Dot(p, a) * (1 - c));
            worst = Math.Max(worst, (b - one).Length / a.Length);
            worstBack = Math.Max(worstBack, (b - other).Length / a.Length);
        }
        Check.True(Math.Min(worst, worstBack) < 1e-6, "parts of it are " + Math.Min(worst, worstBack) + " of their distance from where the spin takes them");
    }

    // ---- things with no axis of their own stand upright on the map's screen, however the camera is turned ----
    static void StaysPutOnTheScreen(string what, double away, Func<Vec3d, RecordingMesh> draw)
    {
        foreach (double pitch in Pitches)
        {
            double[] first = null;
            for (double heading = 0; heading < 6.3; heading += 0.21)
            {
                Vec3d centre = From(heading, pitch) * -away, forward = centre.Normalized;
                Vec3d right = Vec3d.Cross(new Vec3d(0, 1, 0), forward).Normalized, up = Vec3d.Cross(forward, right);
                RecordingMesh m = draw(centre);
                double[] places = new double[m.Positions.Count * 2];
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    Vec3d p = m.Positions[i].Normalized;
                    places[2 * i] = Vec3d.Dot(p, right);
                    places[2 * i + 1] = Vec3d.Dot(p, up);
                }
                Check.True(places.Length > 0, what + " is drawn");
                if (first == null) first = places;
                Check.True(first.Length == places.Length, what + " keeps its points");
                for (int i = 0; i < places.Length; i++)
                    if (Math.Abs(places[i] - first[i]) > 1e-6)
                        Check.True(false, what + " moves by " + Math.Abs(places[i] - first[i]) + " on the screen at heading " + heading + ", pitch " + pitch);
            }
        }
    }

    public static void TheLightRoundAStarStaysPutOnTheScreen()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_Y1");
        StaysPutOnTheScreen("the halo", 3 * Radius, centre =>
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Halo(m, centre, Radius, s, Gold, 12.5, 1f);
            return m;
        });
        StaysPutOnTheScreen("the fringe", 3 * Radius, centre =>
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Fringe(m, centre, Radius, s, Gold, 12.5, 1f);
            return m;
        });
        // (its corona and its prominences go with the star instead: CoronaPlaceTests)
    }

    public static void TheGalaxyAndItsCoreStayPutOnTheScreen()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        StaysPutOnTheScreen("the galaxy", 3e20, hole =>
        {
            RecordingMesh m = new RecordingMesh();
            shapes.Galaxy(new SkyLayers { Halo = m, GalaxyArt = m, Sparks = m }, hole, 1f);
            return m;
        });
        StaysPutOnTheScreen("its core", 3e20, hole =>
        {
            RecordingMesh m = new RecordingMesh();
            shapes.Core(new SkyLayers { Core = m, Spikes = m }, hole, 3e20, 1f);
            return m;
        });
    }

    // ---- things that do have an axis point nowhere when they are seen straight down it ----

    // how much longer than wide the most drawn-out square of a mesh is, for how far from the side it is seen
    static void IsRoundFromOverThePole(string what, RecordingMesh m, double mostDrawnOut)
    {
        Check.True(m.Quads.Count > 0, what + " is drawn");
        foreach (int[] q in m.Quads)
        {
            Vec3d a = m.Positions[q[1]] - m.Positions[q[0]], b = m.Positions[q[2]] - m.Positions[q[0]];
            Vec3d middle = (m.Positions[q[0]] + m.Positions[q[3]]) * 0.5;
            double aside = Vec3d.Cross(Axis, middle.Normalized).Length, longer = Math.Max(a.Length, b.Length) / Math.Min(a.Length, b.Length);
            Check.True(longer < 1 + (mostDrawnOut - 1) * aside + 0.01,
                       what + " is " + longer + " times as long as wide though only " + aside + " of its length is turned to the camera");
        }
    }

    public static void SeenDownTheJetsNothingIsDrawnOutSideways()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double lean in new[] { 0.0, 0.02, 0.1, 0.3, 0.7, 1.2, 1.57 })
            foreach (double round in new[] { 0.3, 2.0, 4.4 })
            {
                Vec3d toward = (Axis * Math.Cos(lean) + (Side * Math.Cos(round) + Vec3d.Cross(Axis, Side) * Math.Sin(round)) * Math.Sin(lean)).Normalized;
                RecordingMesh[] meshes;
                SkyLayers l = ShapeTests.Layers(out meshes);
                shapes.Jets(l, toward * 3e17, toward, Axis, Side, 12.5, 1f);
                IsRoundFromOverThePole("a lobe", meshes[2], 0.34 / 0.11);
                RecordingMesh glow = new RecordingMesh();
                shapes.Nucleus(new SkyLayers { Halo = glow }, toward * 1e17, Axis, 1f);
                IsRoundFromOverThePole("the nucleus", glow, 3.2 / 2.1);
            }
    }

    // ---- zooming ----
    // A jet's edges are somewhere in space. Held to a width on the screen instead, they slid along it as the camera came
    // closer, while everything round them grew (noticed in the game). Only what would be too thin to see may be widened.
    static readonly double[] Tilts = { -1.1, -0.5, 0, 0.5, 1.1 };

    static IEnumerable<double> Zoom()
    {
        for (double away = 10 * Rs; away < 1.1e5 * Rs; away *= 1.5) yield return away;
    }

    static RecordingMesh[] JetsFrom(SkyShapes shapes, double away, double tilt, out Vec3d hole)
    {
        Vec3d toward = (Vec3d.Cross(Axis, Side).Normalized * Math.Cos(tilt) + Axis * Math.Sin(tilt)).Normalized;
        hole = toward * away;
        RecordingMesh[] meshes;
        shapes.Jets(ShapeTests.Layers(out meshes), hole, toward, Axis, Side, 40, 1f);
        return meshes;
    }

    // a layer's ribbons, each as the numbers of its cross-sections' first points, from the hole outwards. How many points
    // a jet is drawn through is up to the camera.
    static List<List<int>> Ribbons(RecordingMesh m, Vec3d hole)
    {
        List<List<int>> all = new List<List<int>>();
        double last = 0;
        for (int i = 0; i + 1 < m.Positions.Count; i += 2)
        {
            double height = Vec3d.Dot((m.Positions[i] + m.Positions[i + 1]) * 0.5 - hole, Axis);
            if (all.Count == 0 || height * last <= 0 || Math.Abs(height) <= Math.Abs(last)) all.Add(new List<int>());
            all[all.Count - 1].Add(i);
            last = height;
        }
        return all;
    }

    public static void AJetsEdgesStayWhereTheyAreInSpaceAsTheCameraZooms()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        // layer, ribbon, the least half-width it is drawn at (radians): the two soft skins of each jet, and the north spine
        double[][] skins = { new[] { 9, 0, 0.003 }, new[] { 9, 1, 0.005 }, new[] { 9, 2, 0.003 }, new[] { 9, 3, 0.005 }, new[] { 10, 0, 0.0014 } };
        int looked = 0;
        foreach (double tilt in Tilts)
        {
            // for each skin, by how high up the jet: what is seen of it there from each distance
            Dictionary<long, List<double[]>>[] widths = new Dictionary<long, List<double[]>>[skins.Length];
            Dictionary<long, Vec3d>[] places = new Dictionary<long, Vec3d>[skins.Length];
            for (int k = 0; k < skins.Length; k++)
            {
                widths[k] = new Dictionary<long, List<double[]>>();
                places[k] = new Dictionary<long, Vec3d>();
            }
            foreach (double away in Zoom())
            {
                Vec3d hole;
                RecordingMesh[] meshes = JetsFrom(shapes, away, tilt, out hole);
                for (int k = 0; k < skins.Length; k++)
                {
                    RecordingMesh m = meshes[(int)skins[k][0]];
                    foreach (int at in Ribbons(m, hole)[(int)skins[k][1]])
                    {
                        Vec3d a = m.Positions[at], b = m.Positions[at + 1], middle = (a + b) * 0.5 - hole, was;
                        double half = (b - a).Length / 2;
                        long height = (long)Math.Round(Math.Log(Math.Abs(Vec3d.Dot(middle, Axis))) * 1e4);
                        if (!places[k].TryGetValue(height, out was))
                        {
                            places[k][height] = was = middle;
                            widths[k][height] = new List<double[]>();
                        }
                        double strayed = (middle - was).Length;
                        if (strayed > 0.01 * half) Check.True(false, "the middle of layer " + skins[k][0] + " has moved " + strayed / half + " half-widths, from " + away / Rs + " radii");
                        widths[k][height].Add(new[] { away, half, (middle + hole).Length });
                    }
                }
            }
            for (int k = 0; k < skins.Length; k++)
                foreach (KeyValuePair<long, List<double[]>> place in widths[k])
                {
                    double real = double.MaxValue;
                    foreach (double[] s in place.Value) real = Math.Min(real, s[1]);
                    foreach (double[] s in place.Value)
                    {
                        double want = Math.Max(real, skins[k][2] * s[2]);
                        looked++;
                        if (Math.Abs(s[1] - want) > 0.01 * want)
                            Check.True(false, "layer " + skins[k][0] + " ribbon " + skins[k][1] + ", " + (places[k][place.Key].Length / Rs).ToString("F0") + " radii up the jet: its edge lies "
                                       + (s[1] / Rs).ToString("F1") + " radii out seen from " + (s[0] / Rs).ToString("F0") + " radii away, tilted " + tilt + ", and "
                                       + (real / Rs).ToString("F1") + " from elsewhere");
                    }
                }
        }
        Check.True(looked > 70000, "looked at " + looked + " cross-sections");
    }

    // A straight-sided piece that covers much of the view shows its corners, and the picture on it runs in a zigzag: from
    // near a jet's line a few pieces would reach from the hole to the edge of the screen.
    public static void AJetIsDrawnInPiecesTooShortToShowTheirCorners()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        int looked = 0, most = 0;
        foreach (double away in Zoom())
            foreach (double lean in new[] { 0.1, 0.17, 0.25, 0.35, 0.6, 1.57 })
            {
                Vec3d toward = (Axis * Math.Cos(lean) + Side * Math.Sin(lean)).Normalized * -1, hole = toward * away;
                RecordingMesh[] meshes;
                shapes.Jets(ShapeTests.Layers(out meshes), hole, toward, Axis, Side, 40, 1f);
                RecordingMesh m = meshes[9];
                most = Math.Max(most, m.Positions.Count);
                foreach (List<int> ribbon in Ribbons(m, hole))
                    for (int i = 1; i < ribbon.Count; i++)
                    {
                        int at = ribbon[i], before = ribbon[i - 1];
                        if (Math.Max(m.Colours[at].a, m.Colours[before].a) < 0.02f) continue;
                        looked++;
                        for (int edge = 0; edge < 2; edge++)
                        {
                            double looks = RecordingMesh.Angle(m.Positions[at + edge], m.Positions[before + edge]);
                            Check.True(looks < 0.04, "the edge of one piece is " + looks + " long, seen from " + away / Rs + " radii, " + lean + " off the jet's line");
                        }
                    }
            }
        Check.True(looked > 20000 && most < 8 * 250, "looked at " + looked + " pieces, and a jet is drawn through up to " + most / 8 + " points");
    }
    public static void AJetsKnotsStayWhereTheyAreInSpaceAsTheCameraZooms()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        // the last sprites of the layer are the south jet's: six knots of three parts each, three shocks, the launch, the hot spot
        const int Count = 23;
        foreach (double tilt in Tilts)
            for (int k = 0; k < Count; k++)
            {
                double least = k < 18 ? new[] { 0.008, 0.0038, 0.0018 }[k % 3] : k < 21 ? 0.0028 : k == 21 ? 0.003 : 0.004, real = double.MaxValue;
                List<double[]> seen = new List<double[]>();
                Vec3d place = new Vec3d();
                foreach (double away in Zoom())
                {
                    Vec3d hole;
                    RecordingMesh m = JetsFrom(shapes, away, tilt, out hole)[3];
                    int at = m.Positions.Count - 4 * (Count - k);
                    Vec3d middle = (m.Positions[at] + m.Positions[at + 3]) * 0.5;
                    if (m.Colours[at].a <= 0f) continue;            // too close to be drawn
                    double half = (m.Positions[at + 1] - m.Positions[at]).Length / 2;
                    if (seen.Count == 0) place = middle - hole;
                    Check.True((middle - hole - place).Length <= 0.01 * half, "knot " + k + " has moved " + (middle - hole - place).Length / half + " of its size, from " + away / Rs + " radii");
                    real = Math.Min(real, half);
                    seen.Add(new[] { away, half, middle.Length });
                }
                foreach (double[] s in seen)
                {
                    double want = Math.Max(real, least * s[2]);
                    Check.True(Math.Abs(s[1] - want) <= 0.01 * want, "knot " + k + " is " + (s[1] / Rs).ToString("F1") + " radii wide seen from " + (s[0] / Rs).ToString("F0")
                               + " radii away and " + (real / Rs).ToString("F1") + " from elsewhere");
                }
            }
    }

    // Seen from near its line, the winding spine of a jet makes loops on the screen. As one opens or closes, the two edges
    // of the ribbon change places all the way out from there: the picture on it must not be mirrored by that.
    public static void TheJetsPictureIsNeverMirroredAllAtOnce()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double off in new[] { 0.1, 0.21, 0.4 })
        {
            Vec3d toward = (Axis * Math.Cos(off) + Side * Math.Sin(off)) * -1;
            Vec3d[] was = null;
            for (double t = 0; t < 45; t += 0.1)
            {
                RecordingMesh[] meshes;
                SkyLayers l = ShapeTests.Layers(out meshes);
                shapes.Jets(l, toward * 3e16, toward, Axis, Side, t, 1f);
                // the spine of the near jet comes first on its layer, through as many points as its soft glow
                int samples = Ribbons(meshes[9], toward * 3e16)[0].Count, mirrored = 0;
                RecordingMesh spine = meshes[10];
                Vec3d[] now = new Vec3d[samples];
                for (int i = 0; i < samples; i++)
                {
                    Check.True(spine.Us[2 * i] + spine.Us[2 * i + 1] == 1f, "a point on each edge of the picture");
                    Vec3d across = spine.Positions[2 * i + 1].Normalized - spine.Positions[2 * i].Normalized;
                    now[i] = (spine.Us[2 * i] == 0f ? across : across * -1).Normalized;
                    if (was != null && spine.Colours[2 * i].a > 0.05f && Vec3d.Dot(was[i], now[i]) < -0.5) mirrored++;
                }
                if (mirrored > 2) Check.True(false, mirrored + " of " + samples + " pieces of the spine are mirrored at once, " + off + " from its line at " + t + " s");
                was = now;
            }
        }
    }

    public static void SeenFromOverItsPoleTheLightBentRoundTheHoleIsEven()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        double side = 0;
        foreach (double lean in new[] { 0.0, 0.01, 0.05, 1.57 })
        {
            Vec3d toward = (Axis * Math.Cos(lean) + Side * Math.Sin(lean)).Normalized;
            RecordingMesh[] meshes;
            SkyLayers l = ShapeTests.Layers(out meshes);
            shapes.StandIn(l, toward * 4e15, toward, Axis, Side, 3.0, 1f);
            double least = 1, most = 0;
            for (int i = 0; i < meshes[5].Colours.Count; i += 2)      // the inner edge of the ring
            {
                least = Math.Min(least, meshes[5].Colours[i].a);
                most = Math.Max(most, meshes[5].Colours[i].a);
            }
            if (lean < 1) Check.True(most - least < 0.01 + 1.2 * lean, "uneven by " + (most - least) + " seen " + lean + " from the pole");
            else side = most - least;
        }
        Check.True(side > 0.5, "from the side it is still brightest over the poles, by " + side);
    }

    // ---- nothing winks out as the camera moves away or past ----
    static double Light(RecordingMesh m)
    {
        double sum = 0;
        for (int i = 0; i < m.Colours.Count; i += 4) sum += m.Colours[i].a;
        return sum;
    }

    public static void TheCrowdOfStarsFadesOutWithoutABlink()
    {
        StarField field = new StarField(Rs, 4111);
        Vec3d eye = Sight * -8e17;
        RecordingMesh all = new RecordingMesh();
        field.Draw(all, eye, 2.6 * Rs, 1f);
        double whole = Light(all), last = whole;
        for (float strength = 0.995f; strength > 0; strength -= 0.005f)
        {
            RecordingMesh m = new RecordingMesh();
            field.Draw(m, eye, 2.6 * Rs, strength);
            double now = Light(m);
            Check.True(Math.Abs(now - last) < 0.015 * whole, (last - now) / whole + " of its light goes at once, at a strength of " + strength);
            last = now;
        }
    }

    public static void AStarSlidesBehindTheBlackHoleWithoutABlink()
    {
        StarField field = new StarField(Rs, 4111);
        Dictionary<long, float> was = null;
        int hidden = 0;
        for (int step = 0; step < 500; step++)
        {
            // close in, sideways, half a pixel or so at a time
            Vec3d eye = Sight * (-40 * Rs) + Side * (step * 0.02 * Rs);
            RecordingMesh m = new RecordingMesh();
            field.Draw(m, eye, 2.6 * Rs, 1f);
            Dictionary<long, float> now = new Dictionary<long, float>();
            for (int i = 0; i < m.Positions.Count; i += 4)
            {
                Vec3d star = (m.Positions[i] + m.Positions[i + 3]) * 0.5 + eye;            // where it truly is: it never moves
                now[(long)Math.Round(star.x / 1e11) * 1000003L + (long)Math.Round(star.y / 1e11) * 10007L + (long)Math.Round(star.z / 1e11)] = m.Colours[i].a;
            }
            if (was != null)
                foreach (KeyValuePair<long, float> star in was)
                    if (!now.ContainsKey(star.Key))
                    {
                        hidden++;
                        Check.True(star.Value < 0.2f, "a star with a light of " + star.Value + " goes out at once, at step " + step);
                    }
            was = now;
        }
        Check.True(hidden > 3, "stars did go behind it: " + hidden);
    }

    // The rays of a flare belong to a point of light and go as the star's face comes into sight. On the way there what lies round the star is cut into
    // rings, to let its face be seen, and that may not show either.
    public static void AFlaresRaysGoWithoutABlink()
    {
        const int Places = 8;
        FlareView view = new FlareView { Forward = new Vec3d(0, 0, 1), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0), TanHalfHeight = 0.577, Aspect = 1.78 };
        Func<float, float, float>[] pictures = { SkyTextures.Glow, SkyTextures.Needle, SkyTextures.Hex, SkyTextures.Disc, SkyTextures.RingGhost, SkyTextures.Burst };
        foreach (string kind in new[] { "hot", "variable", "supergiant", "dwarf" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double[] last = null;
            for (double away = 6; away < 220; away *= 1.0025)
            {
                RecordingMesh[] m = new RecordingMesh[6];
                for (int i = 0; i < m.Length; i++) m[i] = new RecordingMesh();
                SkyFlare.Draw(new FlareLayers { Glow = m[0], Needle = m[1], Hex = m[2], Disc = m[3], Ring = m[4], Burst = m[5] }, view,
                              new Vec3d(0.02, 0.01, 1).Normalized * (away * Radius), s, Gold, 5, 1f, 6e5, Radius);
                double[] now = new double[Places];
                for (int k = 0; k < Places; k++)
                {
                    double off = 0.577 * (0.013 + 0.35 * k / Places), turn = 0.3 + 2.399963 * k;
                    Vec3d way = new Vec3d(0.02 + off * Math.Cos(turn), 0.01 + off * Math.Sin(turn), 1);
                    for (int i = 0; i < m.Length; i++) now[k] += m[i].Light(way, 1e30, pictures[i]);
                    if (last != null)
                        Check.True(Math.Abs(now[k] - last[k]) < 0.02 + 0.02 * last[k], kind + ": " + (now[k] - last[k]) + " of light comes at once where there was " + last[k] + ", "
                                                                                       + away + " radii off, " + off / 0.577 + " half heights from it");
                }
                last = now;
            }
        }
    }

    // ---- the uneven edge of a swollen star ----

    // Points from beyond the edge are brought to it. Each has to stand as high there as the star does there: standing as
    // high as where it came from, it would shift the outline the moment its part of the face came into view.
    public static void EveryPointOfALumpyStarLiesOnItsSurface()
    {
        foreach (string kind in new[] { "supergiant", "variable", "carbon", "red" })
            foreach (double away in new[] { 1.3, 2.2, 12 })
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
                Check.True(s.Lumpy > 0, kind + " is lumpy");
                const double seconds = 37.5;
                Vec3d centre = new Vec3d(0.1, -0.05, 1).Normalized * (away * Radius), east, front;
                SkySurface.Frame(Pole, out east, out front);
                double turned = 2 * Math.PI * (seconds * s.SurfaceTurn % 1.0);
                RecordingMesh m = new RecordingMesh();
                SkySurface.Ball(m, centre, Pole, Radius, s, Gold, seconds, 1f);
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    Vec3d out_ = m.Positions[i] - centre, d = out_.Normalized;
                    double latitude = Math.Asin(Math.Max(-1, Math.Min(1, Vec3d.Dot(d, Pole)))), longitude = Math.Atan2(Vec3d.Dot(d, east), Vec3d.Dot(d, front)) - turned;
                    double height = out_.Length / (Radius * 1.002) - 1, there = s.Lumpy * SkySurface.Lump(s.Seed, latitude, longitude, seconds);
                    if (Math.Abs(height - there) > 1e-6)
                        Check.True(false, kind + " from " + away + " radii: a point stands " + height + " out where the star stands " + there);
                }
            }
    }
}
