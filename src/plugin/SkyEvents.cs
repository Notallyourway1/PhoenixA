using System;

// Things that happen now and then: meteors in a world's night sky and the rush through a wormhole. Engine-free.
namespace PhoenixSky
{
    public static class SkyMeteors
    {
        public const int Slots = 4;             // at most this many at once
        const int Segments = 10;

        // How well meteors show, 0..1: from a dark sky, looking up through air.
        public static double Night(double sunElevationSine, double altitude, double atmosphereDepth)
        {
            if (!(atmosphereDepth > 0) || !(altitude < atmosphereDepth)) return 0;
            double dark = 1 - SkyShapes.Smooth(-0.14, -0.02, sunElevationSine);
            return dark * (1 - SkyShapes.Smooth(0.5, 0.75, altitude / atmosphereDepth));
        }

        // Is a meteor crossing in this slot now? number: which one of the slot's it is. life: 0 as it lights .. 1 gone.
        public static bool Alive(int seed, int slot, double seconds, out int number, out double life)
        {
            double period = 12 + 28 * SkyNoise.Hash(seed, slot * 31 + 1);
            double at = seconds / period + SkyNoise.Hash(seed, slot * 31 + 2), turn = Math.Floor(at);
            number = (int)(turn % 1000003);
            life = 0;
            double lasts = 0.5 + 0.8 * SkyNoise.Hash(seed + slot * 7919, number);
            // each comes at its own moment of its turn, not like clockwork
            double since = (at - turn) * period - SkyNoise.Hash(seed + slot * 104729, number) * (period - lasts);
            if (since < 0 || since > lasts) return false;
            life = since / lasts;
            return true;
        }

        // up: away from the world's middle. far: how far off to lay them, metres.
        public static void Draw(ISkyMesh mesh, Vec3d up, double far, int seed, double seconds, float strength)
        {
            if (!(strength > 0) || !(far > 0) || !(up.Length > 0)) return;
            up = up.Normalized;
            Vec3d a, b;
            SkySurface.Frame(up, out a, out b);
            for (int slot = 0; slot < Slots; slot++)
            {
                int number;
                double life;
                if (!Alive(seed, slot, seconds, out number, out life)) continue;
                int own = seed + 1009 * (slot + 1), n = number * 8;
                double azimuth = 2 * Math.PI * SkyNoise.Hash(own, n), elevation = 0.45 + 0.8 * SkyNoise.Hash(own, n + 1);
                Vec3d start = up * Math.Sin(elevation) + (a * Math.Cos(azimuth) + b * Math.Sin(azimuth)) * Math.Cos(elevation);
                // falling, more or less: straight down the sky, or slanting off to either side
                Vec3d down = (start * Vec3d.Dot(up, start) - up).Normalized, side = Vec3d.Cross(start, down);
                double slant = (SkyNoise.Hash(own, n + 2) - 0.5) * 2.2;
                Vec3d way = down * Math.Cos(slant) + side * Math.Sin(slant);
                bool fireball = SkyNoise.Hash(own, n + 3) < 0.1;
                double path = 0.10 + 0.18 * SkyNoise.Hash(own, n + 4), head = path * life;
                double tail = Math.Min(head, (0.07 + 0.07 * SkyNoise.Hash(own, n + 5)) * (fireball ? 1.5 : 1));
                double wide = fireball ? 0.0044 : 0.0024;
                double light = strength * (fireball ? 1.0 : 0.9) * Math.Sqrt(Math.Max(0, Math.Sin(Math.PI * life)));
                Rgba hot = fireball ? new Rgba(0.82f, 1f, 0.88f, 1f) : new Rgba(1f, 0.96f, 0.86f, 1f);
                Rgba ember = new Rgba(1f, 0.55f, 0.28f, 1f);
                int previous = -1;
                Vec3d point = start;
                for (int i = 0; i <= Segments; i++)
                {
                    double f = (double)i / Segments, angle = head - tail * (1 - f);
                    Vec3d d = start * Math.Cos(angle) + way * Math.Sin(angle);
                    Vec3d across = Vec3d.Cross(d, way).Normalized * (far * wide * (0.15 + 0.85 * f));
                    point = d * far;
                    Rgba c = Rgba.Lerp(ember, hot, (float)f);
                    c.a = (float)Math.Max(0, Math.Min(1, light * Math.Pow(f, 1.3)));
                    int left = mesh.Add(point - across, 0f, 0.5f, c);
                    mesh.Add(point + across, 1f, 0.5f, c);
                    if (previous >= 0) mesh.Quad(previous, previous + 1, left, left + 1);
                    previous = left;
                }
                Vec3d right, above;
                SkyShapes.Facing(point, up, out right, out above);
                double size = far * wide * 3;
                Rgba glow = hot;
                glow.a = (float)Math.Max(0, Math.Min(1, light));
                SkyShapes.Billboard(mesh, point, right * size, above * size, glow);
            }
        }
    }

    // The moment of going through: streaks rushing out from the middle of the picture, behind the craft.
    public static class SkyTransit
    {
        public const double Lasts = 2.2;        // seconds
        const double Rise = 0.12;
        const int Streaks = 110;

        public static double Envelope(double since)
        {
            if (!(since > 0) || since >= Lasts) return 0;
            if (since < Rise) return since / Rise;
            double left = (Lasts - since) / (Lasts - Rise);
            return left * left;
        }

        // depth: how far in front of the camera to lay it, metres. colour: that of the gate you come out of.
        public static void Draw(ISkyMesh streaks, ISkyMesh glow, FlareView view, Rgba colour, double since, float strength, double depth)
        {
            double envelope = Envelope(since) * strength;
            if (!(envelope > 0) || !(depth > 0)) return;
            double unit = depth * view.TanHalfHeight;                       // half the picture's height at that depth
            double reach = Math.Sqrt(1 + view.Aspect * view.Aspect) + 0.2;  // past its corners
            Vec3d middle = view.Forward * depth;
            Rgba white = new Rgba(1f, 1f, 1f, 1f);
            for (int i = 0; i < Streaks; i++)
            {
                double angle = 2 * Math.PI * SkyNoise.Hash(4021, i), speed = 0.9 + 1.8 * SkyNoise.Hash(4021, i + 200);
                // each starts somewhere along its way, gathers speed outwards, and comes round again from the middle
                double r = (SkyNoise.Hash(4021, i + 400) + since * speed * 0.6) % 1.0;
                double near = 0.06 + r * r * reach, far = near + 0.04 + 0.5 * r * r;
                Vec3d outwards = view.Right * Math.Cos(angle) + view.Up * Math.Sin(angle);
                Vec3d across = (view.Up * Math.Cos(angle) - view.Right * Math.Sin(angle)) * (unit * (0.003 + 0.016 * r));
                Rgba c = Rgba.Lerp(colour, white, (float)(0.75 * SkyNoise.Hash(4021, i + 600)));
                Rgba faint = c, bright = c;
                faint.a = 0f;
                bright.a = (float)Math.Max(0, Math.Min(1, envelope * (0.35 + 0.65 * r)));
                Vec3d from = middle + outwards * (near * unit), to = middle + outwards * (far * unit);
                int first = streaks.Add(from - across * 0.3, 0f, 0.5f, faint);
                streaks.Add(from + across * 0.3, 1f, 0.5f, faint);
                streaks.Add(to - across, 0f, 0.5f, bright);
                streaks.Add(to + across, 1f, 0.5f, bright);
                streaks.Quad(first, first + 1, first + 2, first + 3);
            }
            // the light at the far end of the throat, swelling as it is reached
            Rgba heart = Rgba.Lerp(colour, white, 0.5f);
            heart.a = (float)Math.Min(1, envelope * 0.55);
            double size = unit * (0.25 + 0.9 * since);
            SkyShapes.Billboard(glow, middle, view.Right * size, view.Up * size, heart);
            // and a flash as it begins
            double flash = Math.Max(0, 1 - since / 0.45) * strength;
            if (!(flash > 0)) return;
            Rgba wash = Rgba.Lerp(colour, white, 0.7f);
            wash.a = (float)Math.Min(1, flash * 0.55);
            SkyShapes.Billboard(glow, middle, view.Right * (unit * reach * 2), view.Up * (unit * reach * 2), wash);
        }
    }

    // Notices a craft leaving one wormhole's reach and being in another's the next moment: it has been through.
    public class GateWatch
    {
        const double Moment = 3;        // seconds: no craft flies from one gate's reach to another's that fast
        string vessel, gate;
        double at;

        // near: the gate whose sphere the craft is in, null if none
        public bool Seen(string craft, string near, double now)
        {
            if (near == null) return false;
            bool jumped = craft == vessel && gate != null && near != gate && now - at < Moment;
            vessel = craft;
            gate = near;
            at = now;
            return jumped;
        }
    }
}
