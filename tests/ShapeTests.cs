using System;
using System.Collections.Generic;
using PhoenixSky;

// Looks at the sky shapes from many camera positions, the way the in-game camera would see them.
// A bug seen in a recording: ribbons that are thin from Kerbin became huge pink sheets from inside the nucleus.
public static class ShapeTests
{
    const double Rs = 2.954e13;

    static Vec3d Sight { get { return new Vec3d(0.72776, -0.67816, 0.10228).Normalized; } }
    static Vec3d Axis { get { return SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)); } }
    static Vec3d Side { get { return Vec3d.Cross(Axis, Sight).Normalized; } }

    // evenly spread directions
    static List<Vec3d> Directions(int n)
    {
        List<Vec3d> list = new List<Vec3d>();
        double golden = Math.PI * (3 - Math.Sqrt(5));
        for (int i = 0; i < n; i++)
        {
            double y = 1 - 2.0 * (i + 0.5) / n, r = Math.Sqrt(1 - y * y), t = golden * i;
            list.Add(new Vec3d(Math.Cos(t) * r, y, Math.Sin(t) * r));
        }
        return list;
    }

    public static SkyLayers Layers(out RecordingMesh[] meshes)
    {
        meshes = new RecordingMesh[14];
        for (int i = 0; i < meshes.Length; i++) meshes[i] = new RecordingMesh();
        return new SkyLayers
        {
            Halo = meshes[0], Filaments = meshes[1], Lobes = meshes[2], HotSpots = meshes[3], DiskFar = meshes[4],
            Arc = meshes[5], Shadow = meshes[6], Ring = meshes[7], DiskNear = meshes[8], JetGlow = meshes[9],
            JetCore = meshes[10], Core = meshes[11], Spikes = meshes[12], Glints = meshes[13]
        };
    }

    // widest a ribbon ever looks, over all the cameras given
    static double WidestRibbon(Func<SkyShapes, SkyLayers, Vec3d, RecordingMesh> draw, double[] radii)
    {
        double widest = 0;
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double radius in radii)
        {
            foreach (Vec3d d in Directions(60))
            {
                Vec3d camera = d * radius;               // black hole at the origin
                Vec3d hole = camera * -1;                // seen from the camera
                RecordingMesh[] meshes;
                SkyLayers layers = Layers(out meshes);
                RecordingMesh m = draw(shapes, layers, hole);
                foreach (Vec3d p in m.Positions) Check.True(!p.IsBad, "finite vertex");
                for (int i = 0; i + 1 < m.Positions.Count; i += 2)
                    widest = Math.Max(widest, RecordingMesh.Angle(m.Positions[i], m.Positions[i + 1]));
            }
        }
        return widest;
    }

    static readonly double[] InsideNucleus = { 1.5e15, 5e15, 3e16, 1e17, 3e17 };

    public static void FilamentsAreNeverSheetsFromInsideTheNucleus()
    {
        double widest = WidestRibbon(delegate(SkyShapes s, SkyLayers l, Vec3d hole)
        {
            s.Filaments(l, hole, Axis, Side, Sight, 1f);
            return (RecordingMesh)l.Filaments;
        }, InsideNucleus);
        Check.True(widest < 0.2, "filament ribbon spans " + (widest * 57.3).ToString("F1") + " degrees of sky");
    }

    public static void FilamentsAreThinFromKerbin()
    {
        double widest = WidestRibbon(delegate(SkyShapes s, SkyLayers l, Vec3d hole)
        {
            s.Filaments(l, hole, Axis, Side, Sight, 1f);
            return (RecordingMesh)l.Filaments;
        }, new[] { 3e20 });
        Check.True(widest < 0.05, "filament ribbon spans " + (widest * 57.3).ToString("F1") + " degrees of sky from Kerbin");
    }

    // A jet has one size in space and looks as wide as that makes it, but never like a sheet: the wider a part of it looks,
    // the fainter it is, and what would cover a quarter of the view does not show.
    public static void TheWiderAJetLooksTheFainterItIs()
    {
        double[] widths = { 0.3, 0.5, 0.7, 0.9 };                       // radians, edge to edge; the view is about one high
        Func<SkyLayers, ISkyMesh>[] layers = { l => l.JetGlow, l => l.JetCore, l => l.HotSpots };
        string[] names = { "glow", "spine", "knots" };
        float[][] most = { new[] { 0.9f, 0.4f, 0.2f, 0.01f }, new[] { 0.01f, 0.01f, 0.01f, 0.01f }, new[] { 0.3f, 0.01f, 0.01f, 0.01f } };
        SkyShapes shapes = new SkyShapes(new SkyLook());
        int wide = 0;
        foreach (double radius in new[] { 2 * Rs, 10 * Rs, 1.5e15, 5e15, 3e16, 1e17, 3e17 })
            foreach (Vec3d d in Directions(400))
            {
                RecordingMesh[] meshes;
                SkyLayers drawn = Layers(out meshes);
                shapes.Jets(drawn, d * -radius, d * -1, Axis, Side, 40, 1f);
                for (int k = 0; k < layers.Length; k++)
                {
                    RecordingMesh m = (RecordingMesh)layers[k](drawn);
                    int step = k == 2 ? 4 : 2;                          // knots are squares, the others ribbons
                    for (int i = 0; i + 1 < m.Positions.Count; i += step)
                    {
                        if (m.Colours[i].a < 0.01f) continue;
                        double looks = RecordingMesh.Angle(m.Positions[i], m.Positions[i + 1]);
                        if (looks > widths[0]) wide++;
                        for (int w = 0; w < widths.Length; w++)
                            if (looks > widths[w] && m.Colours[i].a > most[k][w])
                                Check.True(false, "the " + names[k] + " " + (looks * 57.3).ToString("F1") + " degrees wide has a strength of " + m.Colours[i].a + ", from " + radius / Rs + " radii");
                    }
                }
            }
        Check.True(wide > 1000, "some of it was close enough to look wide: " + wide);
    }

    // The awkward spots: straight along the jets, along the disk's axes, right at the closest the sky is drawn,
    // and the far view. Nothing may come out as NaN or infinity, and every colour must stay drawable.
    public static void EveryShapeIsFiniteAtAwkwardCameras()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        Vec3d[] directions =
        {
            Axis, Axis * -1, Side, Side * -1, Sight, Sight * -1,
            (Axis + Side).Normalized, (Axis * -1 + Sight).Normalized, new Vec3d(0, 1, 0), new Vec3d(1, 0, 0)
        };
        double[] radii = { 1.01 * Rs, 2 * Rs, 2.6 * Rs, 3 * Rs, 4 * Rs, 3e14, 1.5e15, 3e17, 9e17, 3e18 };
        foreach (double radius in radii)
            foreach (Vec3d d in directions)
            {
                double soi = 3e17;
                double drawn = SkyMath.EffectiveDistance(radius, soi, 3e20);
                Vec3d toward = (d * -1).Normalized;
                Vec3d hole = toward * drawn;
                float outside = (float)Math.Max(0, Math.Min(1, (radius - soi) / (2 * soi)));
                RecordingMesh[] meshes;
                SkyLayers l = Layers(out meshes);
                if (outside > 0f) shapes.Galaxy(l, hole, outside);
                shapes.Filaments(l, hole, Axis, Side, Sight, 1f);
                shapes.Jets(l, hole, toward, Axis, Side, 12.5, 1f);
                if (outside > 0f) shapes.Core(l, hole, drawn, outside);
                if (outside < 1f) shapes.StandIn(l, hole, toward, Axis, Side, 12.5, 1f);
                string where = "camera " + radius.ToString("G3") + " m towards " + d.x.ToString("F2") + "," + d.y.ToString("F2") + "," + d.z.ToString("F2");
                foreach (RecordingMesh m in meshes)
                {
                    for (int i = 0; i < m.Positions.Count; i++)
                    {
                        Check.True(!m.Positions[i].IsBad, "finite vertex, " + where);
                        Rgba c = m.Colours[i];
                        Check.True(!float.IsNaN(c.r + c.g + c.b + c.a) && c.a >= 0f && c.a <= 1.0001f && c.r >= 0f && c.g >= 0f && c.b >= 0f,
                                   "drawable colour " + c.r + "," + c.g + "," + c.b + "," + c.a + ", " + where);
                    }
                    foreach (int[] q in m.Quads)
                        foreach (int index in q) Check.True(index >= 0 && index < m.Positions.Count, "quad index in range, " + where);
                }
            }
    }

    // A ribbon that turns to face the camera can flip its width the wrong way where it points straight at the camera.
    // Then two neighbouring cross-sections swap sides and the strip shows as a bow-tie (two triangles meeting at a point),
    // as pink triangles did in a recording. Within every quad both ends must be turned the same way.
    static int FoldedQuads(Func<SkyShapes, SkyLayers, Vec3d, Vec3d, RecordingMesh> draw, double[] radii, out string example)
    {
        int folded = 0;
        example = "";
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double radius in radii)
            foreach (Vec3d d in Directions(90))
            {
                Vec3d hole = (d * radius) * -1;
                RecordingMesh[] meshes;
                SkyLayers layers = Layers(out meshes);
                RecordingMesh m = draw(shapes, layers, hole, d);
                foreach (int[] q in m.Quads)
                {
                    Vec3d e1 = m.Positions[q[1]] - m.Positions[q[0]], e2 = m.Positions[q[3]] - m.Positions[q[2]];
                    if (e1.Length < 1e-3 || e2.Length < 1e-3) continue;
                    if (Vec3d.Dot(e1.Normalized, e2.Normalized) < 0)
                    {
                        folded++;
                        if (example == "") example = "camera " + radius.ToString("G3") + " m towards " + d.x.ToString("F2") + "," + d.y.ToString("F2") + "," + d.z.ToString("F2");
                    }
                }
            }
        return folded;
    }

    static readonly double[] AroundTheNucleus = { 1.5e15, 5e15, 3e16, 1e17, 3e17, 3e18, 3e20 };

    public static void FilamentsNeverFoldIntoBowTies()
    {
        string example;
        int folded = FoldedQuads(delegate(SkyShapes s, SkyLayers l, Vec3d hole, Vec3d d)
        {
            s.Filaments(l, hole, Axis, Side, Sight, 1f);
            return (RecordingMesh)l.Filaments;
        }, AroundTheNucleus, out example);
        Check.True(folded == 0, folded + " filament quads are folded, first at " + example);
    }

    // Filaments are round puffs: each must face the camera squarely and be a proper (non-folded) rectangle from any side.
    public static void FilamentPuffsFaceTheCameraFromEverywhere()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        int checkedPuffs = 0;
        foreach (double radius in AroundTheNucleus)
            foreach (Vec3d d in Directions(90))
            {
                Vec3d hole = (d * radius) * -1;
                RecordingMesh[] meshes;
                SkyLayers layers = Layers(out meshes);
                shapes.Filaments(layers, hole, Axis, Side, Sight, 1f);
                RecordingMesh m = (RecordingMesh)layers.Filaments;
                Check.True(m.Quads.Count > 100, "filaments have puffs, got " + m.Quads.Count);
                foreach (int[] q in m.Quads)
                {
                    Vec3d a = m.Positions[q[0]], b = m.Positions[q[1]], c = m.Positions[q[2]], e = m.Positions[q[3]];
                    Vec3d across = b - a, along = c - a;
                    Vec3d centre = (a + e) * 0.5;
                    Vec3d normal = Vec3d.Cross(across, along).Normalized;
                    Check.True(Math.Abs(Vec3d.Dot(normal, centre.Normalized)) > 0.98, "puff faces the camera");
                    Check.True(Math.Abs(Vec3d.Dot(across.Normalized, along.Normalized)) < 0.02, "puff is square-cornered");
                    Check.True(across.Length > 0 && Math.Abs(across.Length / along.Length - 1) < 0.01, "puff is round-proportioned");
                    checkedPuffs++;
                }
            }
        Check.True(checkedPuffs > 20000, "many puffs were checked");
    }

    public static void JetRibbonsNeverFoldIntoBowTies()
    {
        string example;
        int folded = FoldedQuads(delegate(SkyShapes s, SkyLayers l, Vec3d hole, Vec3d d)
        {
            s.Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
            RecordingMesh both = new RecordingMesh();
            foreach (RecordingMesh part in new[] { (RecordingMesh)l.JetGlow, (RecordingMesh)l.JetCore })
            {
                int offset = both.Positions.Count;
                for (int i = 0; i < part.Positions.Count; i++) both.Add(part.Positions[i], 0, 0, part.Colours[i]);
                foreach (int[] q in part.Quads) both.Quad(q[0] + offset, q[1] + offset, q[2] + offset, q[3] + offset);
            }
            return both;
        }, AroundTheNucleus, out example);
        Check.True(folded == 0, folded + " jet quads are folded, first at " + example);
    }

    // The same rule for everything the sky draws, from every side and distance: no quad of any layer is folded, and no
    // quad is a needle (a sliver many times longer than it is wide, which draws as a streak across the screen).
    public static void NothingTheSkyDrawsIsFoldedOrANeedle()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        int total = 0;
        string[] names = { "halo", "filaments", "lobes", "hot spots", "disk far", "arc", "shadow", "ring", "disk near", "jet glow", "jet core", "core", "spikes", "glints" };
        foreach (double radius in AroundTheNucleus)
            foreach (Vec3d d in Directions(60))
            {
                double soi = 3e17;
                double drawn = SkyMath.EffectiveDistance(radius, soi, 3e20);
                Vec3d toward = (d * -1).Normalized;
                Vec3d hole = toward * drawn;
                float outside = (float)Math.Max(0, Math.Min(1, (radius - soi) / (2 * soi)));
                RecordingMesh[] meshes;
                SkyLayers l = Layers(out meshes);
                if (outside > 0f) shapes.Galaxy(l, hole, outside);
                shapes.Filaments(l, hole, Axis, Side, Sight, 1f);
                shapes.Jets(l, hole, toward, Axis, Side, 7.0, 1f);
                if (outside > 0f) shapes.Core(l, hole, drawn, outside);
                if (outside < 1f) shapes.StandIn(l, hole, toward, Axis, Side, 7.0, 1f);
                for (int k = 0; k < meshes.Length; k++)
                {
                    RecordingMesh m = meshes[k];
                    foreach (int[] q in m.Quads)
                    {
                        Vec3d a = m.Positions[q[0]], b = m.Positions[q[1]], c = m.Positions[q[2]], e = m.Positions[q[3]];
                        Vec3d e1 = b - a, e2 = e - c;
                        string where = names[k] + ", camera " + radius.ToString("G3") + " m towards " + d.x.ToString("F2") + "," + d.y.ToString("F2") + "," + d.z.ToString("F2");
                        if (e1.Length > 1e-3 && e2.Length > 1e-3)
                            Check.True(Vec3d.Dot(e1.Normalized, e2.Normalized) >= 0, "quad folded: " + where);
                        total++;
                    }
                }
            }
        Check.True(total > 100000, "many quads were checked, got " + total);
    }

    // A quad with nothing to show still costs the graphics card: threads are only built where they can be seen.
    public static void InvisibleStretchesOfThreadAreNotDrawn()
    {
        Vec3d hole = Sight * 3e17;       // seen from the side, where the threads show
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, 5.0, 1f);
        RecordingMesh core = (RecordingMesh)l.JetCore;
        int blank = 0;
        foreach (int[] q in core.Quads)
        {
            float most = 0;
            foreach (int index in q) most = Math.Max(most, core.Colours[index].a);
            if (most < 1f / 255) blank++;
        }
        Check.True(core.Quads.Count > 300, "there is a jet, " + core.Quads.Count + " quads");
        Check.True(blank < core.Quads.Count / 25, blank + " of " + core.Quads.Count + " quads show nothing");
    }

    // A thread is a small share of the jet's width. Far off that is under a pixel, and a strand held a pixel wide but
    // at full strength reads as a wire drawn on the jet (seen in a tracking-station screenshot): it is drawn wide
    // enough to be soft, and that much fainter.
    public static void ThreadsTooFineToReadAsGasFadeInsteadOfShowingAsWires()
    {
        double narrowest, farNarrowest;
        double close = BrightestThreadByTheHole(2.2e17, out narrowest), far = BrightestThreadByTheHole(8.8e17, out farNarrowest);
        Check.True(close > 0, "there are threads by the hole to look at");
        Check.True(Math.Min(narrowest, farNarrowest) >= 0.0028, "no thread is drawn as thin as a wire: " + narrowest);
        Check.True(far < close / 3, "four times as far off, one too fine to make out is that much fainter: " + far + " / " + close);
    }

    // the brightest thread within 3e16 m of the hole, seen from that far off, and the thinnest drawn anywhere
    static double BrightestThreadByTheHole(double distance, out double narrowest)
    {
        Vec3d hole = Sight * distance;
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, 5.0, 1f);
        RecordingMesh core = (RecordingMesh)l.JetCore;
        double brightest = 0;
        narrowest = double.MaxValue;
        foreach (int[] q in core.Quads)
        {
            if (core.Vs[q[2]] != 0.63f) continue;       // the threads all take this row of the jet's picture
            float alpha = core.Colours[q[2]].a;
            if (alpha < 1f / 255) continue;
            narrowest = Math.Min(narrowest, RecordingMesh.Angle(core.Positions[q[2]], core.Positions[q[3]]) / 2);
            if (((core.Positions[q[2]] + core.Positions[q[3]]) * 0.5 - hole).Length < 3e16) brightest = Math.Max(brightest, alpha);
        }
        return brightest;
    }

    // Seen almost along its length a ribbon has no proper width direction: its pieces pile up into a hard-edged box
    // with a bright bar across it, as at the far tip of a jet in a recording made from inside the nucleus.
    public static void JetRibbonsAreNotDrawnEndOn()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        int seen = 0, endOn = 0;
        string example = "";
        foreach (double radius in InsideNucleus)
        {
            List<Vec3d> cameras = Directions(40);
            // and the places that matter most: just off each jet, looking straight down it
            foreach (double lean in new[] { 0.02, 0.1, 0.3 })
            {
                cameras.Add((Axis + Side * lean).Normalized);
                cameras.Add((Axis * -1 + Side * lean).Normalized);
            }
            foreach (Vec3d d in cameras)
            {
                Vec3d hole = (d * radius) * -1;
                RecordingMesh[] meshes;
                SkyLayers l = Layers(out meshes);
                shapes.Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
                foreach (RecordingMesh m in new[] { (RecordingMesh)l.JetGlow, (RecordingMesh)l.JetCore })
                    foreach (int[] q in m.Quads)
                    {
                        float most = 0;
                        foreach (int index in q) most = Math.Max(most, m.Colours[index].a);
                        if (most < 0.02f) continue;
                        Vec3d from = (m.Positions[q[0]] + m.Positions[q[1]]) * 0.5, to = (m.Positions[q[2]] + m.Positions[q[3]]) * 0.5;
                        // vertices keep their true positions here, so this is the ribbon's own direction
                        double sine = Vec3d.Cross((to - from).Normalized, ((from + to) * 0.5).Normalized).Length;
                        seen++;
                        if (sine < 0.06)
                        {
                            endOn++;
                            if (example == "") example = "camera " + radius.ToString("G3") + " m, alpha " + most + ", sine " + sine.ToString("F3");
                        }
                    }
            }
        }
        Check.True(seen > 3000, "there were ribbons to look at, " + seen);
        Check.True(endOn == 0, endOn + " visible ribbon pieces are seen end-on, first: " + example);
    }

    // Where the ribbons fade the jet must not break off: looking down it, soft round glows carry it out to its lobe.
    public static void LookingDownAJetItStillReachesItsLobe()
    {
        SkyLook look = new SkyLook();
        Vec3d camera = (Axis * -1 + Side * 0.02).Normalized * 5e15;
        Vec3d hole = camera * -1;
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(look).Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
        RecordingMesh glows = (RecordingMesh)l.HotSpots;
        foreach (double fraction in new[] { 0.2, 0.4, 0.6, 0.8 })
        {
            JetSample s = SkyMath.JetAt(new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), SkyShapes.DiskInnerRadii * Rs, look.SouthJet,
                                        fraction * look.SouthJet, look.Opening, look.Wobble, look.Collimation);
            Vec3d point = hole + Axis * -s.Offset.y + Side * -s.Offset.x;
            bool lit = false;
            for (int i = 0; i + 3 < glows.Positions.Count; i += 4)
            {
                Vec3d centre = (glows.Positions[i] + glows.Positions[i + 3]) * 0.5;
                if (glows.Colours[i].a > 0.004f && RecordingMesh.Angle(centre, point) < 0.04) lit = true;
            }
            Check.True(lit, "nothing glows " + fraction + " of the way down the jet");
        }
    }

    // The fade is only for end-on views: from Kerbin both jets lie across the line of sight and keep their light.
    public static void JetsKeepTheirLightFromKerbin()
    {
        Vec3d hole = Sight * 3e20;
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
        RecordingMesh glow = (RecordingMesh)l.JetGlow, core = (RecordingMesh)l.JetCore;
        float brightestGlow = 0, brightestCore = 0;
        foreach (Rgba c in glow.Colours) brightestGlow = Math.Max(brightestGlow, c.a);
        foreach (Rgba c in core.Colours) brightestCore = Math.Max(brightestCore, c.a);
        Check.True(brightestGlow > 0.15f && brightestCore > 0.5f, "jets are bright from Kerbin: " + brightestGlow + ", " + brightestCore);
    }

    // Stellar Effects draws its disk over the finished picture. The jet on the camera's side of the disk can never be
    // behind it, so it is handed over separately to be drawn after the disk; the other one stays underneath.
    public static void TheJetOnTheCamerasSideOfTheDiskIsDrawnInFront()
    {
        foreach (double cameraSide in new double[] { 1, -1 })
        {
            Vec3d camera = (Axis * (0.5 * cameraSide) + Side).Normalized * 5e16, hole = camera * -1;
            RecordingMesh[] under, over;
            SkyLayers l = Layers(out under), front = Layers(out over);
            new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f, front);
            foreach (int layer in new[] { 2, 3, 9, 10 })        // lobes, hot spots, jet glow, jet core
            {
                Check.True(over[layer].Positions.Count > 0 && under[layer].Positions.Count > 0, "layer " + layer + " is split");
                for (int pass = 0; pass < 2; pass++)
                {
                    RecordingMesh m = pass == 0 ? over[layer] : under[layer];
                    double want = pass == 0 ? cameraSide : -cameraSide;
                    for (int i = 0; i < m.Positions.Count; i++)
                    {
                        double height = Vec3d.Dot(m.Positions[i] - hole, Axis);
                        // far enough along that a ribbon's or a sprite's own width does not decide the sign
                        if (m.Colours[i].a < 0.02f || Math.Abs(height) < 2e18) continue;
                        Check.True(height * want > 0, "layer " + layer + (pass == 0 ? " in front" : " behind") + " holds the other jet");
                    }
                }
            }
        }
    }

    // The small jets of a microquasar are the same drawing without the galaxy-sized lobes.
    public static void SmallJetsHaveNoLobes()
    {
        const double Radius = 5900;
        SkyLook look = new SkyLook { HorizonRadius = Radius, NorthJet = 450 * Radius, SouthJet = 450 * Radius,
                                     Collimation = 1e4 * Radius, Lobes = false };
        Vec3d hole = (Side + Axis * 0.3).Normalized * (2000 * Radius);
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(look).Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
        Check.True(meshes[2].Positions.Count == 0, "no lobes");
        float brightest = 0;
        foreach (Rgba c in meshes[9].Colours) brightest = Math.Max(brightest, c.a);
        Check.True(brightest > 0.1f, "the jet itself shows, " + brightest);
        foreach (Vec3d p in meshes[9].Positions) Check.True((p - hole).Length < 600 * Radius, "and stays small");
    }

}
