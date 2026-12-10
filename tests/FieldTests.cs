using System;
using PhoenixSky;

// The crowd of stars that fills the sky inside the nucleus.
public static class StarFieldTests
{
    const double Rs = 2.954e13;

    static RecordingMesh Draw(Vec3d eye, float strength = 1f)
    {
        RecordingMesh m = new RecordingMesh();
        new StarField(Rs, 7).Draw(m, eye, 2.6 * Rs, strength);
        return m;
    }

    static Vec3d Centre(RecordingMesh m, int[] quad) { return (m.Positions[quad[0]] + m.Positions[quad[3]]) * 0.5; }

    public static void ThousandsOfStarsCrowdTowardsTheMiddle()
    {
        Vec3d eye = new Vec3d(5e16, 1e16, -3e16);
        RecordingMesh m = Draw(eye);
        Check.True(m.Quads.Count > 3000, "stars " + m.Quads.Count);
        int near = 0;
        double farthest = 0;
        foreach (int[] q in m.Quads)
        {
            double r = (Centre(m, q) + eye).Length;                 // from the black hole
            farthest = Math.Max(farthest, r);
            if (r < 1e17) near++;
        }
        Check.True(farthest < 20000 * Rs, "stays a cluster, " + farthest);
        Check.True(near > m.Quads.Count / 2, "crowded towards the middle: " + near + " of " + m.Quads.Count);
    }

    // a point of light is a few pixels, never a disc, from wherever it is looked at
    public static void EveryStarStaysAPointOfLight()
    {
        foreach (Vec3d eye in new[] { new Vec3d(5e16, 1e16, -3e16), new Vec3d(4e15, 0, 0), new Vec3d(0, 3e17, 0) })
        {
            RecordingMesh m = Draw(eye);
            foreach (int[] q in m.Quads)
            {
                double angle = RecordingMesh.Angle(m.Positions[q[0]], m.Positions[q[3]]);
                Check.True(angle > 0.0008 && angle < 0.012, "corner to corner " + angle);
                float a = m.Colours[q[0]].a;
                Check.True(a > 0.01f && a <= 1f, "alpha " + a);
            }
        }
    }

    public static void NoStarShinesThroughTheBlackHole()
    {
        Vec3d eye = new Vec3d(0, 2e15, -8e15);
        RecordingMesh m = Draw(eye);
        Vec3d toHole = eye * -1;
        double shadow = Math.Asin(2.6 * Rs / eye.Length);
        foreach (int[] q in m.Quads)
        {
            Vec3d c = Centre(m, q);
            if (c.Length > eye.Length)
                Check.True(RecordingMesh.Angle(c, toHole) >= shadow * 0.999, "a star behind the hole shows through its shadow");
        }
    }

    public static void TheSameSkyEveryTimeAndNoneWithoutStrength()
    {
        Vec3d eye = new Vec3d(5e16, 1e16, -3e16);
        RecordingMesh a = Draw(eye), b = Draw(eye);
        Check.True(a.Positions.Count == b.Positions.Count, "same count");
        Check.True((a.Positions[100] - b.Positions[100]).Length == 0, "same places");
        Check.True(Draw(eye, 0f).Quads.Count == 0, "nothing at no strength");
    }
}

// The host galaxy as seen from far outside, from Kerbin.
public static class FarGalaxyTests
{
    static SkyLayers Layers(out RecordingMesh smooth, out RecordingMesh art, out RecordingMesh sparks)
    {
        smooth = new RecordingMesh();
        art = new RecordingMesh();
        sparks = new RecordingMesh();
        return new SkyLayers { Halo = smooth, GalaxyArt = art, Sparks = sparks };
    }

    static void Draw(float strength, out RecordingMesh smooth, out RecordingMesh art, out RecordingMesh sparks)
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        shapes.Galaxy(Layers(out smooth, out art, out sparks), new Vec3d(0, 0, 3e20), new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), strength);
    }

    public static void ItHasStructureClustersAndCompanions()
    {
        RecordingMesh smooth, art, sparks;
        Draw(1f, out smooth, out art, out sparks);
        Check.True(smooth.Quads.Count >= 3, "its soft light");
        Check.True(art.Quads.Count >= 10, "its body and companion galaxies, " + art.Quads.Count);
        Check.True(sparks.Quads.Count > 300, "globular clusters, " + sparks.Quads.Count);
        SkyLook look = new SkyLook();
        foreach (Vec3d p in sparks.Positions)
            Check.True((p - new Vec3d(0, 0, 3e20)).Length < 2 * look.GalaxyRadius, "clusters belong to the galaxy");
    }

    public static void NothingOfItWithoutStrength()
    {
        RecordingMesh smooth, art, sparks;
        Draw(0f, out smooth, out art, out sparks);
        Check.True(art.Quads.Count == 0 && sparks.Quads.Count == 0, "gone");
    }

    public static void AGalaxyDrawnWithoutTheNewLayersStillWorks()
    {
        RecordingMesh smooth = new RecordingMesh();
        new SkyShapes(new SkyLook()).Galaxy(new SkyLayers { Halo = smooth }, new Vec3d(0, 0, 3e20), new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), 1f);
        Check.True(smooth.Quads.Count >= 3, "soft light");
    }
}

public static class NucleusGlowTests
{
    public static void ASoftLightGathersRoundTheHole()
    {
        RecordingMesh m = new RecordingMesh(), none = new RecordingMesh();
        SkyShapes shapes = new SkyShapes(new SkyLook());
        shapes.Nucleus(new SkyLayers { Halo = m }, new Vec3d(0, 0, 1e17), new Vec3d(0, 1, 0), 1f);
        shapes.Nucleus(new SkyLayers { Halo = none }, new Vec3d(0, 0, 1e17), new Vec3d(0, 1, 0), 0f);
        Check.True(m.Quads.Count == 2 && none.Quads.Count == 0, "drawn only when wanted");
        foreach (Rgba c in m.Colours) Check.True(c.a < 0.1f, "faint: it must not wash the sky out");
    }

    // A thickening towards the hole, from anywhere: the corners of the view stay black.
    public static void TheGlowNeverCoversTheWholeView()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        foreach (double distance in new[] { 3e15, 2.7e16, 7.4e16, 3e17, 9e17 })
        {
            RecordingMesh m = new RecordingMesh();
            Vec3d hole = new Vec3d(0, 0, distance);
            shapes.Nucleus(new SkyLayers { Halo = m }, hole, new Vec3d(0, 1, 0), 1f);
            foreach (Vec3d p in m.Positions)
                Check.True((p - hole).Length / distance < 0.6, "glow reaches " + (p - hole).Length / distance + " of the way at " + distance);
        }
    }
}

public static class GalaxyApproachTests
{
    // how far from the hole the galaxy's soft light and body reach, as an angle seen from the camera
    static double Spread(double drawn)
    {
        RecordingMesh halo = new RecordingMesh(), art = new RecordingMesh(), sparks = new RecordingMesh();
        Vec3d hole = new Vec3d(0, 0, drawn);
        new SkyShapes(new SkyLook()).Galaxy(new SkyLayers { Halo = halo, GalaxyArt = art, Sparks = sparks }, hole, new Vec3d(0, 1, 0),
                                            new Vec3d(1, 0, 0), 1f);
        double widest = 0;
        foreach (RecordingMesh m in new[] { halo, art, sparks })
            foreach (Vec3d p in m.Positions) widest = Math.Max(widest, (p - hole).Length / drawn);
        return widest;
    }

    // Between the nucleus and the far view the galaxy is drawn nearer than it really is. It must not swell past its far
    // look there, or the camera sits inside its picture and the whole sky turns flat brown.
    public static void ItNeverSwellsPastItsFarLookOnTheWayOut()
    {
        double far = Spread(3e20);
        foreach (double drawn in new[] { 1e17, 9e18, 1.8e19, 1.1e20, 1.7e20, 2.5e20 })
            Check.True(Spread(drawn) <= far * 1.05, "at " + drawn + " it spreads " + Spread(drawn) + ", far off " + far);
    }

    public static void FromTheKerbolSystemItIsAsLargeAsBefore()
    {
        RecordingMesh halo = new RecordingMesh();
        Vec3d hole = new Vec3d(0, 0, 3e20);
        new SkyShapes(new SkyLook()).Galaxy(new SkyLayers { Halo = halo }, hole, new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), 1f);
        double widest = 0;
        foreach (Vec3d p in halo.Positions) widest = Math.Max(widest, (p - hole).Length);
        // the corner of a quad 0.72 by 1 of the configured radius
        Check.Near(widest / (1.697e20 * Math.Sqrt(1 + 0.72 * 0.72)), 1, 1e-6);
    }
}
