using System;

// What a dazzling star or black hole does inside the camera's lens: glare, a starburst, a horizontal streak,
// images of the aperture strung through the middle of the picture, a rainbow ring. Engine-free, like SkyShapes.
namespace PhoenixSky
{
    // the camera, as unit directions and the tangent of half its vertical field of view
    public struct FlareView
    {
        public Vec3d Forward, Right, Up;
        public double TanHalfHeight, Aspect;
    }

    public class FlareLayers
    {
        public ISkyMesh Glow, Needle, Hex, Disc, Ring;
    }

    public static class SkyFlare
    {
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
        // radius: the star's, in the units of "star"; 0 for something that is only ever a point.
        public static void Draw(FlareLayers layers, FlareView view, Vec3d star, GlowStyle s, Rgba colour, double seconds,
                                float strength, double depth, double radius = 0)
        {
            Vec3d direction = star.Normalized;
            double ahead = Vec3d.Dot(direction, view.Forward), tan = view.TanHalfHeight;
            if (!(strength > 0) || !(ahead > 0.1) || !(tan > 0)) return;
            // where it is on the screen, in half screen heights from the middle
            double px = Vec3d.Dot(direction, view.Right) / ahead / tan, py = Vec3d.Dot(direction, view.Up) / ahead / tan;
            double off = Math.Max(Math.Abs(px) / Math.Max(view.Aspect, 0.1), Math.Abs(py));
            double k = strength * (1 - SkyShapes.Smooth(0.92, 1.3, off)) * SkyShapes.Smooth(0.1, 0.35, ahead);
            if (!(k > 1.0 / 255)) return;

            Frame f = new Frame { View = view, Depth = depth };
            // 0 a point of light .. 1 a star whose face you can see: rays and rings across a face look like scratches
            double face = radius > 0 ? Math.Tan(Math.Asin(Math.Min(0.99, radius / star.Length))) / tan : 0;
            double resolved = SkyShapes.Smooth(0.04, 0.22, face), point = 1 - resolved;
            int seed = s.Seed;
            double shimmer = 0.88 + 0.12 * SkyNoise.Value(seconds * 3.1, seed % 83 + 0.5);
            Rgba white = new Rgba(1f, 1f, 1f, 1f), tint = colour;
            tint.a = 1f;

            if (s.Glow > 0)
            {
                double wide = (0.08 + 0.2 * k) * s.Glow;
                f.Spot(layers.Glow, px, py, wide, wide, 0, With(tint, 0.5 * k * shimmer * (1 - 0.8 * resolved)));
                double hot = (0.025 + 0.04 * k) * s.Glow;
                f.Spot(layers.Glow, px, py, hot, hot, 0, With(Rgba.Lerp(tint, white, 0.75f), k * (1 - resolved)));
            }

            // the anamorphic streak, with a short hot middle
            Rgba streak = Rgba.Lerp(tint, new Rgba(0.5f, 0.68f, 1f, 1f), 0.5f);
            double length = s.Streak * (0.45 + 0.55 * k) * (0.96 + 0.08 * shimmer);
            double through = 1 - 0.92 * resolved;      // a streak across a face looks like a scratch
            f.Spot(layers.Needle, px, py, length, 0.014 + 0.01 * k, 0, With(streak, 0.6 * k * through));
            f.Spot(layers.Needle, px, py, length * 0.45, 0.006, 0, With(Rgba.Lerp(streak, white, 0.6f), 0.55 * k * shimmer * through));

            // the starburst: each needle makes two opposite rays
            int needles = point > 0.02 ? s.Spikes / 2 : 0;
            for (int i = 0; i < needles; i++)
            {
                double angle = s.SpikeAngle + Math.PI * i / needles + 0.02 * Math.Sin(seconds * 0.23 + i * 1.7);
                double reach = s.SpikeLength * Math.Sqrt(k) * (0.86 + 0.28 * SkyNoise.Value(seconds * 0.9, seed % 71 + i * 3 + 0.5));
                f.Spot(layers.Needle, px, py, reach, 0.011, angle, With(Rgba.Lerp(tint, white, 0.35f), 0.8 * k * shimmer * point));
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
                               * (0.8 + 0.2 * Math.Sin(seconds * 0.7 + g * 2.3)) * (1 - 0.5 * resolved);
                bool hex = g % 2 == 0;
                f.Spot(hex ? layers.Hex : layers.Disc, px * (1 - along), py * (1 - along), size, size,
                       hex ? s.SpikeAngle : 0, With(Rgba.Lerp(tint, other, 0.6f), light));
            }

            if (s.Ring > 0 && point > 0.02)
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

            // a quad in the plane Depth in front of the camera: centre and half sizes in half screen heights, turned by "angle"
            public void Spot(ISkyMesh mesh, double x, double y, double halfLength, double halfWidth, double angle, Rgba colour)
            {
                double unit = View.TanHalfHeight * Depth;
                Vec3d centre = View.Forward * Depth + View.Right * (x * unit) + View.Up * (y * unit);
                double c = Math.Cos(angle), s = Math.Sin(angle);
                Vec3d along = (View.Right * c + View.Up * s) * (halfLength * unit), across = (View.Up * c - View.Right * s) * (halfWidth * unit);
                SkyShapes.Billboard(mesh, centre, along, across, colour);
            }
        }
    }
}
