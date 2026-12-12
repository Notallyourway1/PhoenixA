using System;

// The surround of a wormhole's mouth: a rim of bent light round the window, gas spiralling down into it, sparks
// falling in, threads of light crawling round the edge and a ring that closes on it every few seconds. Singularity
// draws the window itself, with the far side in it, so nothing here may cover that. Engine-free like SkyShapes.
namespace PhoenixSky
{
    public class GateLayers
    {
        public ISkyMesh Light;      // plain: the haze, rim, threads and closing ring
        public ISkyMesh Flow;       // billowing texture: the spiral arms
        public ISkyMesh Motes;      // soft dot: the falling sparks
    }

    public static class SkyGate
    {
        public const int Around = 96, ArmPoints = 40, Arms = 5, BackArms = 3, Sparks = 110, Threads = 3, ThreadPoints = 72;
        public const double Reach = 4.4;                 // outer end of the arms, in window radii
        const double Tilt = 0.55;                        // the plane the gas circles in, leaned away from the camera
        const double PulseSeconds = 3.6;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        static readonly Rgba Bluer = new Rgba(0.45f, 0.68f, 1f, 1f), Redder = new Rgba(1f, 0.42f, 0.32f, 1f);

        // How big Singularity draws the window and the whole lens for a gate, in metres (its own formulas, in
        // units of the scaled space, which are 6 km).
        public static double Throat(double gravity) { return 5 * Math.Sqrt(Math.Max(0, gravity)) * SkyMath.MetresPerScaledUnit; }
        public static double Lens(double gravity, double meshScale)
        {
            return Math.Abs(meshScale) * Math.Sqrt(Math.Abs(gravity)) * 120 * SkyMath.MetresPerScaledUnit;
        }

        // The surround is drawn in front of the lens's sphere, so that the sphere cannot hide it: everything is
        // brought this much closer to the camera and made as much smaller, which looks exactly the same.
        public static double DepthScale(double distance, double lens, double nearest)
        {
            if (!(distance > lens)) return 1;
            return Math.Min(1, Math.Max(distance - 1.05 * lens, nearest) / distance);
        }

        // The beacon fades as the mouth grows big enough to have a shape, and is not shown from another system:
        // angle is the window's angular radius, distance in metres.
        public static double BeaconShows(double angle, double distance)
        {
            return (1 - SkyShapes.Smooth(0.004, 0.014, angle)) * (1 - SkyShapes.Smooth(Math.Log10(5e9), Math.Log10(5e10), Math.Log10(Math.Max(1, distance))));
        }

        static double Frac(double v) { return v - Math.Floor(v); }
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        // The radius the window seems to have in a flat picture at its own distance: more than its true one up close,
        // because the camera sees round a ball.
        public static double Seen(double throat, double distance)
        {
            double s = Math.Min(0.95, throat / Math.Max(distance, 1e-9));
            return distance * s / Math.Sqrt(1 - s * s);
        }

        // centre: from the camera; right, up: square to the view; throat: the window's radius, same units.
        public static void Draw(GateLayers layers, Vec3d centre, Vec3d right, Vec3d up, double throat, int seed, Rgba colour,
                                double seconds, float strength)
        {
            double distance = centre.Length;
            if (!(strength > 0) || !(throat > 0) || !(distance > 0)) return;
            double unit = Seen(throat, distance);
            // close to the mouth it would white out the view
            double k = strength * (0.55 + 0.45 * SkyShapes.Smooth(1.5, 5, distance / throat));
            double turning = (SkyNoise.Hash(seed, 1) < 0.5 ? -1 : 1) * (0.28 + 0.14 * SkyNoise.Hash(seed, 2));    // radians a second
            double breathe = 1 + 0.12 * Math.Sin(seconds * 1.1 + seed % 7);

            // the haze, and the rim of light the lens piles up round the window
            double[] haze = { 0.98, 1.16, 1.6, 2.4, 3.4 };
            double[] glow = { 0, 0.40, 0.16, 0.05, 0 };
            Rings(layers.Light, centre, right, up, unit, haze, glow, colour, k * breathe, seed, seconds, 0.35, 5);
            Rings(layers.Light, centre, right, up, unit, new[] { 1.055, 1.115, 1.175 }, new double[] { 0, 0.95, 0 },
                  Rgba.Lerp(colour, White, 0.7f), k, seed + 11, seconds, 0.6, 9);
            // its edges split into colours, as light does in a lens
            Rings(layers.Light, centre, right, up, unit, new[] { 1.012, 1.045, 1.075 }, new double[] { 0, 0.40, 0 },
                  Rgba.Lerp(colour, Bluer, 0.65f), k, seed + 23, seconds, -0.45, 7);
            Rings(layers.Light, centre, right, up, unit, new[] { 1.19, 1.235, 1.29 }, new double[] { 0, 0.28, 0 },
                  Rgba.Lerp(colour, Redder, 0.65f), k, seed + 37, seconds, 0.3, 6);

            // the plane the gas circles in: its own lean, so each gate looks a little different
            Vec3d forward = centre * (1 / distance);
            double lean = 2 * Math.PI * SkyNoise.Hash(seed, 3);
            Vec3d one = right * Math.Cos(lean) + up * Math.Sin(lean);
            // flat to the view up close: leaned over, its far side would cross the window
            double tilt = Tilt * SkyShapes.Smooth(2.5, 9, distance / throat);
            Vec3d two = (up * Math.Cos(lean) - right * Math.Sin(lean)) * Math.Cos(tilt) + forward * Math.Sin(tilt);

            for (int a = 0; a < Arms; a++)
                Arm(layers.Flow, centre, one, two, unit, 2 * Math.PI * a / Arms + turning * seconds, Math.Sign(turning) * 2.7,
                    Reach, 1.0, colour, seconds, k * 0.75, a * 0.21);
            for (int a = 0; a < BackArms; a++)
                Arm(layers.Flow, centre, one, two, unit, 2 * Math.PI * (a + 0.4) / BackArms - 0.6 * turning * seconds,
                    -Math.Sign(turning) * 1.7, Reach * 0.74, 1.7, colour, seconds, k * 0.28, 0.5 + a * 0.33);

            Falling(layers.Motes, centre, one, two, forward, unit, seed, Math.Sign(turning), turning * seconds, colour, seconds, k);
            Crawling(layers.Light, centre, right, up, unit, seed, colour, seconds, k);

            // a ring that closes on the mouth
            double p = Frac(seconds / PulseSeconds + SkyNoise.Hash(seed, 4));
            double size = 3.3 - 2.1 * p * p;
            double light = 0.34 * SkyShapes.Smooth(0, 0.35, p) * (1 - SkyShapes.Smooth(0.85, 1, p));
            Rings(layers.Light, centre, right, up, unit, new[] { size - 0.07, size, size + 0.07 }, new double[] { 0, light, 0 },
                  Rgba.Lerp(colour, White, 0.35f), k, seed + 41, seconds, 0.2, 4);
        }

        // Rings of light round the window, their brightness uneven and slowly turning.
        static void Rings(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double unit, double[] radii, double[] alpha, Rgba colour,
                          double strength, int seed, double seconds, double speed, int cells)
        {
            int rows = radii.Length, first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double turn = (double)a / Around, angle = 2 * Math.PI * turn;
                Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                double uneven = 0.45 + 0.9 * SkyNoise.Loop(seed % 89 + seconds * 0.3, Frac(turn + speed * seconds * 0.1), cells, 2);
                for (int r = 0; r < rows; r++)
                {
                    int index = mesh.Add(centre + direction * (unit * radii[r]), 0.5f, 0.5f, With(colour, alpha[r] * strength * uneven));
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r < rows - 1; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }
        }

        // One spiral arm from far out down to the rim, wide in the middle, its texture running inwards.
        static void Arm(ISkyMesh mesh, Vec3d centre, Vec3d one, Vec3d two, double unit, double start, double wind, double outer,
                        double width, Rgba colour, double seconds, double strength, double offset)
        {
            const double Inner = 1.27;          // leaned over, the plane still stays outside the window
            Rgba deep = new Rgba(colour.r * colour.r, colour.g * colour.g, colour.b * colour.b, 1f);
            int previous = -1;
            for (int i = 0; i < ArmPoints; i++)
            {
                double q = (double)i / (ArmPoints - 1);
                double r = outer * Math.Pow(Inner / outer, q);
                double half = (0.05 + 0.26 * Math.Pow(Math.Sin(Math.PI * q), 0.8) * (1 - 0.55 * q)) * width;
                half = Math.Min(half, (r - 1.2) * 0.9 + 0.02);
                double angle = start + wind * q;
                Vec3d direction = one * Math.Cos(angle) + two * Math.Sin(angle);
                double light = strength * SkyShapes.Smooth(0, 0.3, q) * (0.55 + 0.45 * q) * (1 - SkyShapes.Smooth(0.9, 1, q));
                Rgba c = Rgba.Lerp(Rgba.Lerp(deep, colour, (float)SkyShapes.Smooth(0, 0.6, q)), White, (float)(0.55 * q * q));
                float v = (float)(q * 1.6 - seconds * 0.22 + offset);
                int index = mesh.Add(centre + direction * (unit * (r - half)), (float)offset, v, With(c, 0));
                mesh.Add(centre + direction * (unit * r), (float)(offset + 0.17), v, With(c, light));
                mesh.Add(centre + direction * (unit * (r + half)), (float)(offset + 0.34), v, With(c, 0));
                if (previous >= 0)
                {
                    mesh.Quad(previous, previous + 1, index, index + 1);
                    mesh.Quad(previous + 1, previous + 2, index + 1, index + 2);
                }
                previous = index;
            }
        }

        // Sparks that circle down, faster the closer they come.
        static void Falling(ISkyMesh mesh, Vec3d centre, Vec3d one, Vec3d two, Vec3d forward, double unit, int seed, int way,
                            double turned, Rgba colour, double seconds, double strength)
        {
            for (int i = 0; i < Sparks; i++)
            {
                double pace = 0.09 + 0.10 * SkyNoise.Hash(seed, 1000 + i);
                double t = Frac(seconds * pace + SkyNoise.Hash(seed, 2000 + i));
                double start = 2 * Math.PI * SkyNoise.Hash(seed, 3000 + i) + turned;
                double far = 2.4 + (Reach - 2.4) * SkyNoise.Hash(seed, 4000 + i);
                double high = (SkyNoise.Hash(seed, 5000 + i) - 0.5) * 0.5;
                double light = strength * 0.95 * SkyShapes.Smooth(0, 0.18, t) * (1 - SkyShapes.Smooth(0.9, 1, t));
                if (!(light > 1.0 / 255)) continue;
                Vec3d head = Spark(centre, one, two, forward, unit, start, way, far, high, t);
                Vec3d tail = Spark(centre, one, two, forward, unit, start, way, far, high, Math.Max(0, t - 0.05));
                Vec3d along = head - tail;
                if (!(along.Length > 0)) continue;
                Vec3d side = SkyMath.RibbonSide(head, along) * (unit * 0.017);
                Rgba c = With(Rgba.Lerp(colour, White, (float)(0.35 + 0.65 * t)), light);
                Vec3d back = tail - along * 0.25, front = head + along * 0.25;
                int a = mesh.Add(back - side, 0f, 0f, c);
                mesh.Add(back + side, 0f, 1f, c);
                mesh.Add(front - side, 1f, 0f, c);
                mesh.Add(front + side, 1f, 1f, c);
                mesh.Quad(a, a + 1, a + 2, a + 3);
            }
        }

        static Vec3d Spark(Vec3d centre, Vec3d one, Vec3d two, Vec3d forward, double unit, double start, int way, double far,
                           double high, double t)
        {
            double r = 1.3 + (far - 1.3) * (1 - t * t);
            double angle = start + way * 3.4 * t * t;
            return centre + (one * Math.Cos(angle) + two * Math.Sin(angle)) * (unit * r) + forward * (unit * high * (1 - t));
        }

        // thin threads that writhe round the rim
        static void Crawling(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double unit, int seed, Rgba colour, double seconds,
                             double strength)
        {
            Rgba pale = Rgba.Lerp(colour, White, 0.45f);
            for (int l = 0; l < Threads; l++)
            {
                int previous = -1;
                double speed = (l % 2 == 0 ? 1 : -1) * (0.05 + 0.025 * l);
                for (int i = 0; i <= ThreadPoints; i++)
                {
                    double turn = (double)i / ThreadPoints, round = Frac(turn + speed * seconds);
                    double wave = SkyNoise.Loop(seed % 53 + 7 * l + seconds * 0.55, round, 6, 2);
                    double bright = SkyNoise.Loop(seed % 31 + 13 * l + seconds * 1.4, Frac(turn - speed * seconds), 5, 2);
                    double r = 1.24 + 0.07 * l + 0.34 * (wave - 0.5);
                    double angle = 2 * Math.PI * turn;
                    Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                    Rgba c = With(pale, strength * 0.7 * SkyShapes.Smooth(0.35, 0.75, bright));
                    int index = mesh.Add(centre + direction * (unit * (r - 0.016)), 0.5f, 0.5f, With(c, 0));
                    mesh.Add(centre + direction * (unit * r), 0.5f, 0.5f, c);
                    mesh.Add(centre + direction * (unit * (r + 0.016)), 0.5f, 0.5f, With(c, 0));
                    if (previous >= 0)
                    {
                        mesh.Quad(previous, previous + 1, index, index + 1);
                        mesh.Quad(previous + 1, previous + 2, index + 1, index + 2);
                    }
                    previous = index;
                }
            }
        }

        // Too far off to have a shape, a gate still shows as a slowly beating point of its own colour.
        public static void Beacon(ISkyMesh glow, ISkyMesh spikes, Vec3d centre, Vec3d right, Vec3d up, int seed, Rgba colour,
                                  double seconds, float strength)
        {
            double distance = centre.Length;
            if (!(strength > 0) || !(distance > 0)) return;
            double beat = 0.5 + 0.5 * Math.Sin(2 * Math.PI * Frac(seconds / 2.4 + SkyNoise.Hash(seed, 5)));
            double soft = distance * 0.0055 * (0.8 + 0.3 * beat), sharp = distance * 0.019 * (0.8 + 0.3 * beat);
            SkyShapes.Billboard(glow, centre, right * soft, up * soft, With(Rgba.Lerp(colour, White, 0.2f), strength * (0.6 + 0.35 * beat)));
            SkyShapes.Billboard(spikes, centre, right * sharp, up * sharp, With(Rgba.Lerp(colour, White, 0.3f), strength * (0.35 + 0.4 * beat)));
        }
    }
}
