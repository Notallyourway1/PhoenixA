using System;
using System.Collections.Generic;

// What a dazzling star or black hole does inside the camera's lens: glare, a starburst, a horizontal streak,
// images of the aperture strung through the middle of the picture, a rainbow ring. Engine-free, like SkyShapes.
namespace PhoenixSky
{
    // the camera, as unit directions and the tangent of half its vertical field of view
    public struct FlareView
    {
        public Vec3d Forward, Right, Up;
        public double TanHalfHeight, Aspect;
        // From a craft or the ground the eye is set for what is near, and a sun goes on dazzling: a star has to be so many times as large as in the map,
        // where one looks at the star itself, before its face comes out of its glare. 0 counts as 1.
        public double Blinded;

        // how large a star looks to it, as far as its glare goes (see SkyFlare.Size)
        public double Looks(double radius, double distance) { return SkyFlare.Size(radius, distance, TanHalfHeight) / Math.Max(1, Blinded); }
    }

    public class FlareLayers
    {
        public ISkyMesh Glow, Needle, Hex, Disc, Ring;
        public ISkyMesh Burst;       // the many fine rays round a dazzling point; may be left out
    }

    public static class SkyFlare
    {
        public const double FromACraft = 2.5;          // see FlareView.Blinded

        // less than this of a light that fades cannot be seen: it may be left out at once
        const double Seen = 0.002;

        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // How strongly a body of "luminosity" (Suns) and "radius" flares from "distance": by how bright it looks,
        // 1 at about the distance where it would feel like Kerbol does at Kerbin, none far off.
        public static double Strength(double luminosity, double distance, double radius)
        {
            if (!(luminosity > 0) || !(distance > 0)) return 0;
            double near = 1.36e10 / distance;
            double s = SkyShapes.Smooth(-3.6, 0.2, Math.Log10(luminosity * near * near));
            // a star that fills the view is a surface, not a point
            double angle = Math.Asin(Math.Min(1.0, radius / distance));
            return s * (1 - 0.8 * SkyShapes.Smooth(0.06, 0.35, angle));
        }

        // A star's radius on the screen, in half screen heights. tan: that of half the view's height.
        public static double Size(double radius, double distance, double tan)
        {
            return Math.Tan(Math.Asin(Math.Min(0.99, radius / distance))) / tan;
        }

        // How far a star so big on the screen has come from the size "from" to the size "to", 0..1. It counts how many times it has grown: a notch of the
        // wheel brings one nearer by the same share of the way each time, and this way each does about as much. Told by the size itself, nothing
        // changed for six notches, and then a star went from a dazzling point to its finished face within one or two.
        public static double Grown(double face, double from, double to)
        {
            return face > from ? SkyShapes.Smooth(0, 1, Math.Log(face / from) / Math.Log(to / from)) : 0;
        }

        // how much a star so big on the screen dazzles, so that its own light burns its face out: 1 wholly .. 0 not at all
        public static double Dazzle(double face, double flares = 1) { return Clamp01(flares) * (1 - Grown(face, 0.016, 0.385)); }

        // The brightest few once what stands in the way is counted. "open" is what each would give with nothing in the
        // way, brightest first; "shows" looks past every body, which costs, so it is only asked while one could still
        // make the cut. Fills "which" and "strengths" (as long as the most wanted), brightest first; returns how many.
        public static int Brightest(IList<double> open, Func<int, double> shows, double least, int[] which, double[] strengths)
        {
            int kept = 0, most = which.Length;
            for (int i = 0; i < open.Count; i++)
            {
                if (kept == most && open[i] <= strengths[most - 1]) break;
                double strength = open[i] * shows(i);
                if (!(strength > least) || (kept == most && strength <= strengths[most - 1])) continue;
                int at = kept < most ? kept++ : most - 1;
                for (; at > 0 && strengths[at - 1] < strength; at--) { strengths[at] = strengths[at - 1]; which[at] = which[at - 1]; }
                strengths[at] = strength;
                which[at] = i;
            }
            return kept;
        }

        // How much of a source of angular radius "source" shows past a nearer disk of angular radius "blocker"
        // whose centre is "apart" from it.
        public static double Uncovered(double apart, double blocker, double source)
        {
            if (!(blocker > 0)) return 1;
            double soft = Math.Max(source, 0.004);
            double covered = (1 - SkyShapes.Smooth(blocker - soft, blocker + soft, apart)) * Math.Min(1, (blocker / soft) * (blocker / soft));
            return 1 - covered;
        }

        // star: from the camera. depth: how far in front of the camera to lay the flare, in the same units.
        // radius: the star's, in the units of "star"; 0 for something that is only ever a point. shows: how much of the star is in sight, 0..1.
        public static void Draw(FlareLayers layers, FlareView view, Vec3d star, GlowStyle s, Rgba colour, double seconds,
                                float strength, double depth, double radius = 0, double shows = 1)
        {
            Vec3d direction = star.Normalized;
            double ahead = Vec3d.Dot(direction, view.Forward), tan = view.TanHalfHeight;
            if (!(strength > 0) || !(ahead > 0.1) || !(tan > 0)) return;
            // where it is on the screen, in half screen heights from the middle
            double px = Vec3d.Dot(direction, view.Right) / ahead / tan, py = Vec3d.Dot(direction, view.Up) / ahead / tan;
            double off = Math.Max(Math.Abs(px) / Math.Max(view.Aspect, 0.1), Math.Abs(py));
            double k = strength * (1 - SkyShapes.Smooth(0.92, 1.3, off)) * SkyShapes.Smooth(0.1, 0.35, ahead);
            if (!(k > 1.0 / 255)) return;

            // From a point of light to a star whose face one can look at, little by little: its blazing heart goes first, then all that lies round it
            // leaves its face, then the rays and the haze go. Rays and rings across a face look like scratches.
            double face = view.Looks(radius, star.Length);
            double heart = 1 - Grown(face, 0.008, 0.065), point = 1 - Grown(face, 0.012, 0.13), haze = 1 - Grown(face, 0.016, 0.16);
            // Off the middle of the screen a ball is drawn larger. And there is no face to leave free where something stands before it.
            Frame f = new Frame { View = view, Depth = depth, Disk = Size(radius, star.Length, tan) / ahead, Within = 1 - 0.9 * shows * shows * Grown(face, 0.010, 0.15) };
            int seed = s.Seed;
            double shimmer = 0.88 + 0.12 * SkyNoise.Value(seconds * 3.1, seed % 83 + 0.5);
            Rgba white = new Rgba(1f, 1f, 1f, 1f), tint = colour;
            tint.a = 1f;

            // The glare is what tells a sun from any other bright dot, and from a world of its own this is how its star
            // is seen: a wide soft haze, a glow, a blazing heart, and many fine rays turning slowly against each other.
            if (s.Glow > 0)
            {
                double far = (0.20 + 0.55 * k) * s.Glow;
                f.Spot(layers.Glow, px, py, far, far, 0, With(tint, 0.17 * k * haze));
                double wide = (0.08 + 0.2 * k) * s.Glow;
                wide = Math.Sqrt(wide * wide + 3.2 * f.Disk * f.Disk);                  // it goes on round a star that grows
                f.Glare(layers.Glow, px, py, wide, 0, With(tint, 0.62 * k * shimmer * (0.2 + 0.8 * haze)));
                double hot = (0.030 + 0.055 * k) * s.Glow;
                if (heart > Seen) f.Spot(layers.Glow, px, py, hot, hot, 0, With(Rgba.Lerp(tint, white, 0.75f), k * heart));
                if (layers.Burst != null && point > Seen)
                {
                    double reach = (0.09 + 0.27 * k) * s.Glow * (0.96 + 0.08 * shimmer);
                    f.Glare(layers.Burst, px, py, reach, s.SpikeAngle + seconds * 0.011, With(Rgba.Lerp(tint, white, 0.4f), 0.75 * k * point));
                    f.Glare(layers.Burst, px, py, reach * 0.7, -s.SpikeAngle - seconds * 0.017,
                            With(Rgba.Lerp(tint, white, 0.6f), 0.55 * k * shimmer * point));
                }
            }

            // the anamorphic streak, with a short hot middle
            Rgba streak = Rgba.Lerp(tint, new Rgba(0.5f, 0.68f, 1f, 1f), 0.5f);
            double length = s.Streak * (0.45 + 0.55 * k) * (0.96 + 0.08 * shimmer);
            if (point > Seen)
            {
                f.Ray(layers.Needle, px, py, length, 0.014 + 0.01 * k, 0, With(streak, 0.6 * k * point));
                f.Ray(layers.Needle, px, py, length * 0.45, 0.006, 0, With(Rgba.Lerp(streak, white, 0.6f), 0.55 * k * shimmer * point));
            }

            // the starburst: each needle makes two opposite rays
            int needles = point > Seen ? s.Spikes / 2 : 0;
            for (int i = 0; i < needles; i++)
            {
                double angle = s.SpikeAngle + Math.PI * i / needles + 0.02 * Math.Sin(seconds * 0.23 + i * 1.7);
                double reach = s.SpikeLength * Math.Sqrt(k) * (0.86 + 0.28 * SkyNoise.Value(seconds * 0.9, seed % 71 + i * 3 + 0.5));
                f.Ray(layers.Needle, px, py, reach, 0.011, angle, With(Rgba.Lerp(tint, white, 0.35f), 0.8 * k * shimmer * point));
            }

            // images of the aperture, on the line through the middle; faint while they would all sit on the star
            double aside = SkyShapes.Smooth(0.05, 0.45, Math.Sqrt(px * px + py * py));
            for (int g = 0; g < s.Ghosts; g++)
            {
                double along = 0.35 + 1.6 * (g + 0.75 * SkyNoise.Hash(seed, 100 + g)) / Math.Max(1, s.Ghosts);
                double size = SkyNoise.Hash(seed, 200 + g);
                size = 0.03 + 0.11 * size * size;
                Rgba other = g % 3 == 0 ? new Rgba(1f, 0.62f, 0.3f, 1f) : g % 3 == 1 ? new Rgba(0.35f, 0.95f, 0.62f, 1f)
                                                                       : new Rgba(0.6f, 0.45f, 1f, 1f);
                double light = k * (0.10 + 0.12 * SkyNoise.Hash(seed, 300 + g)) * (0.3 + 0.7 * aside)
                               * (0.8 + 0.2 * Math.Sin(seconds * 0.7 + g * 2.3)) * (0.5 + 0.5 * haze);
                bool hex = g % 2 == 0;
                f.Spot(hex ? layers.Hex : layers.Disc, px * (1 - along), py * (1 - along), size, size,
                       hex ? s.SpikeAngle : 0, With(Rgba.Lerp(tint, other, 0.6f), light));
            }

            if (s.Ring > 0 && point > Seen)
            {
                double ring = 0.33 + 0.08 * SkyNoise.Hash(seed, 400);
                double light = 0.09 * k * s.Ring * shimmer * point;
                f.Spot(layers.Ring, px, py, ring * 1.045, ring * 1.045, 0, With(new Rgba(1f, 0.3f, 0.25f, 1f), light));
                f.Spot(layers.Ring, px, py, ring, ring, 0, With(new Rgba(0.35f, 1f, 0.4f, 1f), light));
                f.Spot(layers.Ring, px, py, ring * 0.955, ring * 0.955, 0, With(new Rgba(0.35f, 0.45f, 1f, 1f), light));
            }
        }

        static Rgba With(Rgba c, double alpha)
        {
            c.a = (float)Clamp01(alpha);
            return c;
        }

        struct Frame
        {
            public FlareView View;
            public double Depth;
            public double Disk, Within;            // the star's radius, in half screen heights, and how much of what lies round it lies on its face too

            // a quad in the plane Depth in front of the camera: centre and half sizes in half screen heights, turned by "angle"
            public void Spot(ISkyMesh mesh, double x, double y, double halfLength, double halfWidth, double angle, Rgba colour)
            {
                double unit = View.TanHalfHeight * Depth;
                Vec3d centre = View.Forward * Depth + View.Right * (x * unit) + View.Up * (y * unit);
                double c = Math.Cos(angle), s = Math.Sin(angle);
                Vec3d along = (View.Right * c + View.Up * s) * (halfLength * unit), across = (View.Up * c - View.Right * s) * (halfWidth * unit);
                SkyShapes.Billboard(mesh, centre, along, across, colour);
            }

            const int Sides = 40;

            // From the middle of a star outwards: up to where, "half" away at most, and how much of the light is there. It comes up to all of it
            // over the outer part of the face, so that its edge is not seen in it.
            double Out(int step, double half, out double light)
            {
                light = step < 2 ? Within : 1;
                return step == 0 ? 0 : step == 3 ? half : Math.Min(half, step == 1 ? 0.72 * Disk : Disk);
            }

            // The same for a round picture that lies round a star, in rings; its corners are lost, and have to be empty.
            public void Glare(ISkyMesh mesh, double x, double y, double half, double angle, Rgba colour)
            {
                if (Within > 0.995) { Spot(mesh, x, y, half, half, angle, colour); return; }
                double unit = View.TanHalfHeight * Depth;
                Vec3d centre = View.Forward * Depth + View.Right * (x * unit) + View.Up * (y * unit);
                for (int i = 0; i <= Sides; i++)
                {
                    double turn = 2 * Math.PI * i / Sides, c = Math.Cos(turn), s = Math.Sin(turn);
                    Vec3d way = View.Right * Math.Cos(turn + angle) + View.Up * Math.Sin(turn + angle);
                    for (int step = 0; step < 4; step++)
                    {
                        double light, at = Out(step, half, out light), part = 0.5 * at / half;
                        Rgba shade = colour;
                        shade.a = (float)(colour.a * light);
                        int one = mesh.Add(centre + way * (at * unit), (float)(0.5 + part * c), (float)(0.5 + part * s), shade);
                        if (i > 0 && step > 0) mesh.Quad(one - 5, one - 4, one - 1, one);
                    }
                }
            }

            // And for a thin ray out of it to both sides.
            public void Ray(ISkyMesh mesh, double x, double y, double halfLength, double halfWidth, double angle, Rgba colour)
            {
                if (Within > 0.995) { Spot(mesh, x, y, halfLength, halfWidth, angle, colour); return; }
                double unit = View.TanHalfHeight * Depth, c = Math.Cos(angle), s = Math.Sin(angle);
                Vec3d centre = View.Forward * Depth + View.Right * (x * unit) + View.Up * (y * unit);
                Vec3d along = (View.Right * c + View.Up * s) * unit, across = (View.Up * c - View.Right * s) * (halfWidth * unit);
                for (int side = -1; side <= 1; side += 2)
                    for (int step = 0; step < 4; step++)
                    {
                        double light, at = side * Out(step, halfLength, out light);
                        float u = (float)(0.5 + 0.5 * at / halfLength);
                        Rgba shade = colour;
                        shade.a = (float)(colour.a * light);
                        int one = mesh.Add(centre + along * at - across, u, 0f, shade);
                        mesh.Add(centre + along * at + across, u, 1f, shade);
                        if (step > 0) mesh.Quad(one - 2, one, one - 1, one + 1);
                    }
            }
        }
    }
}
