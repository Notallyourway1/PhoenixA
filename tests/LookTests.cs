using System;
using System.Collections.Generic;
using PhoenixSky;

// How the stars, jets and black hole are drawn: sizes and shapes seen from the places a player stands.
public static class LookTests
{
    const double Rs = 2.954e13;

    // ---- stars ----

    public static void StarsAreBigEnoughToSeeFromKerbinAndGrowWithBrightness()
    {
        double dimmest = SkyMath.StarSize(0, 3e18, 1), brightest = SkyMath.StarSize(1e6, 3e18, 1);
        Check.True(dimmest >= 0.0016, "even a dark star is a visible dot from Kerbin, got " + dimmest);
        Check.True(brightest >= 0.0028 && brightest <= 0.006, "the brightest is bigger but not huge, got " + brightest);
        double last = 0;
        foreach (double l in new double[] { 0, 0.01, 1, 100, 1e4, 1e6 })
        {
            double s = SkyMath.StarSize(l, 3e18, 1);
            Check.True(s >= last, "size never shrinks as light grows, at " + l);
            last = s;
        }
    }

    public static void InsideTheNucleusStarsKeepTheirTrueSizeAndFadeIntoTheFarLook()
    {
        Check.Near(SkyMath.StarSize(5000, 5e16, 0), SkyMath.GlintAngle(5000, 5e16), 1e-12);
        double a = SkyMath.StarSize(5000, 5e16, 0), b = SkyMath.StarSize(5000, 5e16, 0.5), c = SkyMath.StarSize(5000, 5e16, 1);
        Check.True(a <= b + 1e-12 && b <= c + 1e-12, "grows towards the far look as the camera leaves");
    }

    public static void OnlyBrightStarsGetDiffractionSpikes()
    {
        Check.Near(SkyMath.SpikeLength(0.01, 0.002), 0, 1e-12);
        Check.Near(SkyMath.SpikeLength(10, 0.002), 0, 1e-12);
        double mid = SkyMath.SpikeLength(1e4, 0.002), top = SkyMath.SpikeLength(1e6, 0.003);
        Check.True(mid > 0.004 && top > mid && top <= 0.03, "spikes grow with brightness but stay modest: " + mid + ", " + top);
    }

    public static void StarTextureHasAHardCentreAndSpikesAlongTheAxes()
    {
        Check.True(SkyTextures.Star(0.5f, 0.5f) > 0.95f, "bright centre");
        float along = SkyTextures.Star(0.9f, 0.5f), diagonal = SkyTextures.Star(0.9f, 0.9f), off = SkyTextures.Star(0.9f, 0.7f);
        Check.True(along > 0.04f, "spike reaches out along the axis, got " + along);
        Check.True(along > 3 * off, "spike is thin");
        Check.True(diagonal < along, "weaker between the spikes");
        Check.Near(SkyTextures.Star(0.2f, 0.7f), SkyTextures.Star(0.8f, 0.3f), 1e-4);
        Check.Near(SkyTextures.Star(0.001f, 0.001f), 0, 1e-3);     // the square never shows
        Check.Near(SkyTextures.Star(0.5f, 0.999f), 0, 0.02);
    }

    // A sprite whose texture is not empty at its border shows its rectangle (a hard-edged square or sheet). Every
    // texture the sky puts on a billboard must reach nothing at all four edges, at the corners the shapes give it.
    public static void EverySpriteTextureIsEmptyAtItsBorder()
    {
        var sprites = new KeyValuePair<string, Func<float, float, float>>[]
        {
            new KeyValuePair<string, Func<float, float, float>>("Glow", SkyTextures.Glow),
            new KeyValuePair<string, Func<float, float, float>>("Needle", SkyTextures.Needle),
            new KeyValuePair<string, Func<float, float, float>>("Hex", SkyTextures.Hex),
            new KeyValuePair<string, Func<float, float, float>>("Disc", SkyTextures.Disc),
            new KeyValuePair<string, Func<float, float, float>>("RingGhost", SkyTextures.RingGhost),
            new KeyValuePair<string, Func<float, float, float>>("Point", SkyTextures.Point),
            new KeyValuePair<string, Func<float, float, float>>("Galaxy", SkyTextures.Galaxy),
            new KeyValuePair<string, Func<float, float, float>>("Star", SkyTextures.Star),
            new KeyValuePair<string, Func<float, float, float>>("Lobe", SkyTextures.Lobe),
            new KeyValuePair<string, Func<float, float, float>>("JetLobe", SkyTextures.JetLobe)
        };
        foreach (KeyValuePair<string, Func<float, float, float>> s in sprites)
        {
            const int N = 128;
            float worst = 0;
            for (int i = 0; i < N; i++)
            {
                float t = (i + 0.5f) / N, edge = 0.5f / N;
                worst = Math.Max(worst, Math.Max(Math.Max(s.Value(t, edge), s.Value(t, 1 - edge)), Math.Max(s.Value(edge, t), s.Value(1 - edge, t))));
            }
            Check.True(worst < 0.02f, s.Key + " is not empty at its border (alpha " + worst.ToString("F3") + "): its square would show");
        }
        // jets: across (u) must be empty at both edges; along (v) tiles
        for (int i = 0; i < 64; i++)
        {
            float v = (i + 0.5f) / 64;
            Check.True(SkyTextures.Beam(0.5f / 64, v) < 0.02f && SkyTextures.Beam(1 - 0.5f / 64, v) < 0.02f, "Beam is empty at both sides of the jet");
        }
    }

    public static void JetTextureTilesAlongItsLengthAndPeaksInTheMiddle()
    {
        for (int i = 0; i < 16; i++)
        {
            float u = (i + 0.5f) / 16f;
            Check.Near(SkyTextures.Beam(u, 0.0001f), SkyTextures.Beam(u, 0.9999f), 0.06);
        }
        Check.True(SkyTextures.Beam(0.5f, 0.3f) > 2 * SkyTextures.Beam(0.12f, 0.3f), "brightest along the axis");
    }

    // ---- jets ----

    static SkyLayers Layers(out RecordingMesh[] meshes)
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

    static Vec3d Sight { get { return new Vec3d(0.72776, -0.67816, 0.10228).Normalized; } }
    static Vec3d Axis { get { return SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)); } }
    static Vec3d Side { get { return Vec3d.Cross(Axis, Sight).Normalized; } }

    static RecordingMesh[] DrawJets(double seconds, Vec3d hole)
    {
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, seconds, 1f);
        return meshes;
    }

    public static void JetsCarryKnotsAndTwistedStrands()
    {
        Vec3d hole = Sight * 3e17;       // seen from the side: end-on pieces are not drawn
        RecordingMesh[] m = DrawJets(1.0, hole);
        Check.True(m[3].Quads.Count >= 14, "knots, base flares, lobes' hot spots: " + m[3].Quads.Count);
        // the spine and two strands per jet on the thin layer
        Check.True(m[10].Positions.Count >= 2 * 65 * 3 * 2 - 4, "strands on the core layer: " + m[10].Positions.Count);
        foreach (Vec3d p in m[10].Positions) Check.True(!p.IsBad, "finite");
    }

    public static void JetKnotsTravelOutwards()
    {
        Vec3d hole = new Vec3d(3e15, 1e15, 2e15);
        RecordingMesh a = DrawJets(0, hole)[3], b = DrawJets(1.5, hole)[3];
        Check.True(a.Positions.Count == b.Positions.Count, "same number of sprites");
        double moved = 0;
        for (int i = 0; i < a.Positions.Count; i++) moved += (a.Positions[i] - b.Positions[i]).Length;
        Check.True(moved > 0, "the knots have moved");
    }

    public static void JetsAgeFromBlueWhiteAtTheBaseToVioletAtTheTip()
    {
        Vec3d hole = new Vec3d(3e15, 1e15, 2e15);
        RecordingMesh glow = DrawJets(0, hole)[9];
        Rgba baseColour = new Rgba(), tipColour = new Rgba();
        for (int i = 0; i + 1 < glow.Positions.Count; i += 2)           // up one jet, skin after skin
        {
            double up = Vec3d.Dot((glow.Positions[i] + glow.Positions[i + 1]) * 0.5 - hole, Axis);
            if (baseColour.a == 0f && up > 20 * 2.954e13) baseColour = glow.Colours[i];
            if (tipColour.b == 0f && up > 0.8 * new SkyLook().NorthJet) tipColour = glow.Colours[i];
        }
        Check.True(tipColour.r > baseColour.r + 0.12f, "redder with age: " + baseColour.r + " -> " + tipColour.r);
        Check.True(baseColour.b >= 0.95f, "blue-white at the base");
    }

    // The jets are not smooth rods: gas surges up them, so the spine is bright in places and faint in others, the pattern
    // moves outwards, and the spine winds off the centre line.
    public static void GasSurgesUpTheJetsAndTheSpineWindsRoundItsLine()
    {
        double low = 1, high = 0, moved = 0;
        for (int i = 0; i < 200; i++)
        {
            double folds = i * 0.06, here = SkyShapes.Surge(folds, 10, 3.1);
            Check.True(here >= 0 && here <= 1, "a surge of " + here);
            low = Math.Min(low, here);
            high = Math.Max(high, here);
            moved = Math.Max(moved, Math.Abs(here - SkyShapes.Surge(folds, 16, 3.1)));
        }
        Check.True(low < 0.15 && high > 0.85, "surges from " + low + " to " + high);
        Check.True(moved > 0.3, "the surges stand still: " + moved);

        // the spine's ribbon, seen from the side: its middle strays from the line the jet itself takes, bends and all, but
        // never out of the jet
        Vec3d hole = new Vec3d(0, 0, 3e16);
        SkyLook look = new SkyLook();
        RecordingMesh core = DrawJets(5, hole)[10];
        double farthest = 0;
        int looked = 0;
        for (int i = 2 * 20; i + 1 < 2 * 100; i += 2)
        {
            Vec3d middle = (core.Positions[i] + core.Positions[i + 1]) * 0.5 - hole;
            double up = Vec3d.Dot(middle, Axis);
            if (up <= 0) continue;
            JetSample jet = SkyMath.JetAt(Axis, Side, SkyShapes.DiskInnerRadii * look.HorizonRadius, look.NorthJet, up,
                                          look.Opening, look.Wobble, look.Collimation);
            farthest = Math.Max(farthest, (middle - jet.Offset).Length / jet.HalfWidth);
            looked++;
        }
        Check.True(looked > 60, "only " + looked + " points of the spine to look at");
        Check.True(farthest > 0.2 && farthest < 0.7, "the spine is " + farthest + " half-widths off the jet's line");
    }

    // the jet's sheath: its walls shine more than its middle, as in the real jets that have been resolved
    public static void SheathIsBrighterAtItsEdgesThanItsMiddle()
    {
        for (int i = 0; i < 32; i++)
        {
            float v = (i + 0.5f) / 32;
            Check.True(SkyTextures.Sheath(0.16f, v) > 1.3f * SkyTextures.Sheath(0.5f, v), "bright wall");
            Check.True(SkyTextures.Sheath(0.5f / 64, v) < 0.02f && SkyTextures.Sheath(1 - 0.5f / 64, v) < 0.02f, "empty at both sides");
        }
        for (int i = 0; i < 16; i++)
        {
            float u = (i + 0.5f) / 16f;
            Check.Near(SkyTextures.Sheath(u, 0.0001f), SkyTextures.Sheath(u, 0.9999f), 0.06);
        }
    }

    public static void OurJetStartsWhereTheOtherRendererEnds()
    {
        const double Reach = 1.33e16;
        Vec3d hole = new Vec3d(3e16, 1e16, 2e16);
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        SkyLook look = new SkyLook();
        look.NearHandover = Reach;
        new SkyShapes(look).Jets(l, hole, hole.Normalized, Axis, Side, 1.0, 1f);
        int hidden = 0, shown = 0;
        foreach (int layer in new[] { 9, 10 })                  // glow and core with its threads
            for (int i = 0; i < meshes[layer].Positions.Count; i++)
            {
                double along = Math.Abs(Vec3d.Dot(meshes[layer].Positions[i] - hole, Axis));
                float a = meshes[layer].Colours[i].a;
                if (along < 0.18 * Reach) { Check.True(a == 0f, "ours is clear near the hole, alpha " + a + " at " + along); hidden++; }
                else if (along > 2 * Reach && a > 0.02f) shown++;
            }
        Check.True(hidden > 20 && shown > 100, "both stretches were checked " + hidden + " " + shown);
        foreach (Vec3d p in meshes[3].Positions)               // knots, shocks and the launch flare
            Check.True(!p.IsBad, "finite");
    }

    // ---- the black hole ----

    static RecordingMesh[] DrawHole(double distance)
    {
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        Vec3d toward = new Vec3d(0.3, -0.2, 0.9).Normalized;
        new SkyShapes(new SkyLook()).StandIn(l, toward * distance, toward, Axis, Side, 3.0, 1f);
        return meshes;
    }

    public static void TheLensedRingIsThinAndBrightAndTheArcOutsideItIsTextured()
    {
        double distance = 4e15;
        Vec3d toward = new Vec3d(0.3, -0.2, 0.9).Normalized;
        RecordingMesh[] m = DrawHole(distance);
        Vec3d centre = toward * distance;
        double lo = 1e300, hi = 0;
        foreach (Vec3d p in m[7].Positions)
        {
            double r = (p - centre).Length / Rs;
            lo = Math.Min(lo, r); hi = Math.Max(hi, r);
        }
        Check.True(lo >= 2.58 && hi <= 2.9, "photon ring between 2.6 and 2.85 horizon radii, got " + lo + " to " + hi);
        Check.True(m[5].Quads.Count >= 64, "arc quads: " + m[5].Quads.Count);
        float vmin = 1, vmax = 0;
        foreach (float v in m[5].Vs) { vmin = Math.Min(vmin, v); vmax = Math.Max(vmax, v); }
        Check.True(vmin < 0.05f && vmax > 0.95f, "arc uses the disk strip across its width: " + vmin + " to " + vmax);
    }

    public static void TheHoleSitsInASoftGlowAndTheShadowStaysBlack()
    {
        RecordingMesh[] m = DrawHole(4e15);
        Check.True(m[0].Quads.Count >= 1, "a glow billboard behind the hole");
        foreach (Rgba c in m[6].Colours) Check.True(c.r == 0 && c.g == 0 && c.b == 0, "shadow is black");
    }

    public static void TheCoreFromKerbinHasItsOwnSpikes()
    {
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        Vec3d hole = new Vec3d(0.2, -0.5, 0.84).Normalized * 3e20;
        new SkyShapes(new SkyLook()).Core(l, hole, 3e20, 1f);
        Check.True(meshes[11].Quads.Count >= 3, "core glow billboards");
        Check.True(meshes[12].Quads.Count >= 1, "diffraction spikes on the core");
        double widest = 0;
        for (int i = 0; i + 3 < meshes[12].Positions.Count; i += 4)
            widest = Math.Max(widest, RecordingMesh.Angle(meshes[12].Positions[i], meshes[12].Positions[i + 3]));
        Check.True(widest > 0.03 && widest < 0.2, "spikes span a few degrees, got " + widest * 57.3);
    }

    // ---- stars as shapes ----

    public static void AStarSpriteHasASoftBodyAndLongerSpikes()
    {
        RecordingMesh[] meshes;
        SkyLayers l = Layers(out meshes);
        Vec3d centre = new Vec3d(1e16, 3e15, -4e16);
        Vec3d right, up;
        SkyShapes.Facing(centre, Axis, out right, out up);
        SkyShapes.StarSprite(l, centre, right, up, 0.003, 0.012, new Rgba(0.7f, 0.8f, 1f, 1f), 1f);
        Check.True(meshes[13].Quads.Count == 1 && meshes[12].Quads.Count >= 1, "body and spikes");
        double body = RecordingMesh.Angle(meshes[13].Positions[0], meshes[13].Positions[3]);
        double spike = RecordingMesh.Angle(meshes[12].Positions[0], meshes[12].Positions[3]);
        Check.True(spike > 2.5 * body, "spikes reach well beyond the body: " + spike + " vs " + body);
        meshes = null;
        l = Layers(out meshes);
        SkyShapes.StarSprite(l, centre, right, up, 0.003, 0, new Rgba(1f, 0.6f, 0.3f, 1f), 1f);
        Check.True(meshes[12].Quads.Count == 0, "a dim star has no spikes");
    }
}
