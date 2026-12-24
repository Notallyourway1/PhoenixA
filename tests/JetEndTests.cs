using System;
using System.Collections.Generic;
using PhoenixSky;

// The far ends of the big jets as they add up on the screen: every round glow the pack lays there (the hot spot, the
// glows strung along the jet, the shocks and the knots). From the worlds the jets are seen from near their foot, and
// all that lies far out on one lies behind one spot; on the jet that points towards the eye it is brightened besides.
public static class JetEndTests
{
    const double H = 2.954e13;
    static readonly Vec3d Axis = new Vec3d(0, 1, 0), Side = new Vec3d(1, 0, 0);

    // The eye, in horizon radii from the hole, +y along the north jet: round the stars at several distances, at the
    // angle the worlds of W1 see the jets (the north one coming), its opposite, square on, and nearly down a jet.
    static Vec3d[] Eyes()
    {
        double[] fromNorth = { 25, 67, 90, 113, 155 };
        double[] away = { 2000, 4400, 4840 };
        List<Vec3d> eyes = new List<Vec3d>();
        foreach (double degrees in fromNorth)
            foreach (double d in away)
            {
                double a = degrees * Math.PI / 180;
                eyes.Add(new Vec3d(Math.Sin(a), Math.Cos(a), 0) * d);
            }
        return eyes.ToArray();
    }

    class Glow
    {
        public Vec3d Middle, Across, Up;
        public Rgba Colour;
    }

    static void Glows(RecordingMesh m, List<Glow> into)
    {
        foreach (int[] q in m.Quads)
        {
            Glow g = new Glow();
            g.Middle = (m.Positions[q[0]] + m.Positions[q[3]]) * 0.5;
            g.Across = (m.Positions[q[1]] - m.Positions[q[0]]) * 0.5;
            g.Up = (m.Positions[q[2]] - m.Positions[q[0]]) * 0.5;
            g.Colour = m.Colours[q[0]];
            into.Add(g);
        }
    }

    // The brightest the screen gets along any sight line into the far part of either jet (each channel on its own). A glow
    // is a square turned to the camera showing exp(-4.5 r r), added to what is behind it.
    static void FarEnds(Vec3d eye, double seconds, out double red, out double green, out double blue)
    {
        SkyLook look = new SkyLook();
        RecordingMesh spots = new RecordingMesh(), knots = new RecordingMesh();
        RecordingMesh[] rest;
        SkyLayers layers = ShapeTests.Layers(out rest);
        layers.HotSpots = spots;
        layers.Knots = knots;
        SkyShapes shapes = new SkyShapes(look);
        Vec3d hole = eye * -H;
        shapes.Jets(layers, hole, hole.Normalized, Axis, Side, seconds, 1f);
        shapes.StreamingKnots(layers, hole, Axis, Side, seconds, 1f);
        List<Glow> glows = new List<Glow>();
        Glows(spots, glows);
        Glows(knots, glows);

        red = green = blue = 0;
        double near = 0.3 * look.NorthJet;
        foreach (Glow at in glows)
        {
            if ((at.Middle - hole).Length < near) continue;                 // sight lines into the far part only
            Vec3d sight = at.Middle.Normalized;
            double r = 0, g = 0, b = 0;
            foreach (Glow k in glows)
            {
                double far = k.Middle.Length, facing = Vec3d.Dot(sight, k.Middle.Normalized);
                if (facing < 0.5 || k.Colour.a <= 0) continue;
                Vec3d off = sight * (far / facing) - k.Middle;              // where the sight line crosses its plane
                double u = Vec3d.Dot(off, k.Across) / Vec3d.Dot(k.Across, k.Across), v = Vec3d.Dot(off, k.Up) / Vec3d.Dot(k.Up, k.Up);
                double rr = u * u + v * v;
                if (!(rr < 1)) continue;
                double light = k.Colour.a * (Math.Exp(-4.5 * rr) - Math.Exp(-4.5));
                r += light * k.Colour.r;
                g += light * k.Colour.g;
                b += light * k.Colour.b;
            }
            red = Math.Max(red, r);
            green = Math.Max(green, g);
            blue = Math.Max(blue, b);
        }
    }

    public static void NeitherFarEndIsAGlareFromAnyWorld()
    {
        foreach (double seconds in new[] { 0.0, 41.7, 137.0 })
            foreach (Vec3d eye in Eyes())
            {
                double r, g, b;
                FarEnds(eye, seconds, out r, out g, out b);
                // the same limit as the knots have on their own (JetKnotTests)
                Check.True(r <= 0.7 && g <= 0.7 && b <= 0.7, "soft from " + eye.x.ToString("F0") + "," + eye.y.ToString("F0")
                           + " at " + seconds + " s: brightest " + r.ToString("F2") + " " + g.ToString("F2") + " " + b.ToString("F2"));
            }
    }

    public static void EachFarEndStillShowsAHotSpot()
    {
        foreach (Vec3d eye in Eyes())
        {
            double r, g, b;
            FarEnds(eye, 5, out r, out g, out b);
            Check.True(b >= 0.2, "something at the ends from " + eye.x.ToString("F0") + "," + eye.y.ToString("F0") + ": " + b.ToString("F2"));
        }
    }

    // From Kerbol the sky is drawn far off and the jets are seen across: there the hot spot keeps its full light.
    public static void FromKerbolTheHotSpotsAreAsBrightAsEver()
    {
        double r, g, b;
        FarEnds(new Vec3d(3e20 / H, 0, 0), 5, out r, out g, out b);
        Check.True(b >= 0.5, "the hot spot from Kerbol: " + b.ToString("F2"));
    }
}
