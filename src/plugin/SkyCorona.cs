using System;

// A corona of its own for every star and black hole, drawn as moving geometry. Like SkyShapes it has no engine
// types, so the tests and the preview tool can look at it.
namespace PhoenixSky
{
    // How one body's corona moves, and how it flares in a lens.
    public class GlowStyle
    {
        public int Seed;
        public double Reach = 3;                   // outer edge, in the body's radii
        public int Streamers = 8;                  // long tongues round it
        public double Uneven = 0.5;                // 0 round .. 1 very ragged
        public double Flow = 0.1;                  // texture tiles per second outwards
        public double Spin = 0.004;                // turns per second
        public double Twist = 0.03;                // turns the outer edge lags the limb: a wind's spiral
        public double Breathe = 0.03, BreathePeriod = 9;
        public double Rays = 0.8, Wisps = 0.3;     // strength of the two skins
        public int Loops;                          // prominences standing on the limb
        public double LoopHeight = 0.5;            // in radii
        public int Shells;                         // rings of gas thrown off one after another
        public double ShellPeriod = 20;            // seconds from one to the next
        // in the lens; lengths in half screen heights
        public int Spikes = 4;
        public double SpikeLength = 0.4, SpikeAngle, Streak = 0.7;
        public int Ghosts = 4;
        public double Ring = 0.3, Glow = 1;
    }

    // The kinds of body, and each one's own variation on its kind (from its name, so it never changes).
    public static class GlowStyles
    {
        static GlowStyle Kind(string kind)
        {
            switch (kind)
            {
                // a hot O star: many long fine streamers, a big starburst
                case "hot": return new GlowStyle { Reach = 4.4, Streamers = 13, Uneven = 0.55, Flow = 0.20, Spin = 0.004, Twist = 0.05, Breathe = 0.03, BreathePeriod = 9,
                    Rays = 0.85, Wisps = 0.32, Spikes = 4, SpikeLength = 0.85, Streak = 1.2, Ghosts = 6, Ring = 0.5 };
                // a B star: crisp streamers and a couple of prominences
                case "blue": return new GlowStyle { Reach = 3.1, Streamers = 9, Uneven = 0.6, Flow = 0.15, Spin = -0.006, Twist = 0.03, Breathe = 0.03, BreathePeriod = 7,
                    Rays = 0.85, Wisps = 0.3, Loops = 2, LoopHeight = 0.35, Spikes = 4, SpikeLength = 0.6, Streak = 0.8, Ghosts = 4, Ring = 0.35 };
                // Wolf-Rayet: a fast clumpy wind wound into a spiral
                case "wolf": return new GlowStyle { Reach = 5.6, Streamers = 5, Uneven = 0.68, Flow = 0.34, Spin = 0.022, Twist = 0.24, Breathe = 0.06, BreathePeriod = 5,
                    Rays = 0.55, Wisps = 0.8, Spikes = 6, SpikeLength = 0.65, Streak = 0.8, Ghosts = 5, Ring = 0.3 };
                // luminous blue variable: slow big swells and shells of gas thrown off
                case "variable": return new GlowStyle { Reach = 4.8, Streamers = 7, Uneven = 0.7, Flow = 0.08, Spin = 0.002, Twist = 0.05, Breathe = 0.10, BreathePeriod = 23,
                    Rays = 0.45, Wisps = 0.75, Shells = 3, ShellPeriod = 17, Spikes = 8, SpikeLength = 0.75, Streak = 1.3, Ghosts = 6, Ring = 0.8 };
                // an orange giant: a short soft corona and many gentle loops
                case "orange": return new GlowStyle { Reach = 2.3, Streamers = 6, Uneven = 0.45, Flow = 0.05, Spin = 0.003, Twist = 0.04, Breathe = 0.02, BreathePeriod = 13,
                    Rays = 0.68, Wisps = 0.65, Loops = 6, LoopHeight = 0.45, Spikes = 6, SpikeLength = 0.42, Streak = 0.55, Ghosts = 4, Ring = 0.25 };
                // a red giant: broad slow plumes that breathe
                case "red": return new GlowStyle { Reach = 2.7, Streamers = 5, Uneven = 0.6, Flow = 0.03, Spin = -0.0025, Twist = 0.035, Breathe = 0.09, BreathePeriod = 31,
                    Rays = 0.4, Wisps = 1.05, Loops = 4, LoopHeight = 0.55, Spikes = 6, SpikeLength = 0.36, Streak = 0.5, Ghosts = 3, Ring = 0.2 };
                // the red supergiant: huge ragged convective plumes
                case "supergiant": return new GlowStyle { Reach = 3.3, Streamers = 4, Uneven = 0.85, Flow = 0.018, Spin = 0.0015, Twist = 0.045, Breathe = 0.07, BreathePeriod = 47,
                    Rays = 0.35, Wisps = 1.2, Loops = 6, LoopHeight = 0.8, Spikes = 8, SpikeLength = 0.5, Streak = 0.7, Ghosts = 4, Ring = 0.3 };
                // wrapped in dust: a lumpy drifting halo, no sharp rays
                case "dust": return new GlowStyle { Reach = 3.0, Streamers = 3, Uneven = 0.9, Flow = 0.015, Spin = 0.001, Twist = 0.03, Breathe = 0.03, BreathePeriod = 19,
                    Rays = 0.0, Wisps = 0.8, Spikes = 0, SpikeLength = 0, Streak = 0.35, Ghosts = 2, Ring = 0.5, Glow = 0.8 };
                // the magnetar: turns with its 3.76 s spin and throws a ring with every flash
                case "magnetar": return new GlowStyle { Reach = 60, Streamers = 2, Uneven = 0.65, Flow = 0.8, Spin = 1 / 3.76, Twist = 0.18, Breathe = 0.12, BreathePeriod = 3.76,
                    Rays = 0.8, Wisps = 0.2, Shells = 2, ShellPeriod = 3.76, Spikes = 4, SpikeLength = 0.6, Streak = 1.4, Ghosts = 5, Ring = 0.6 };
                // a white dwarf: a tight shimmering crown, like cut crystal
                case "dwarf": return new GlowStyle { Reach = 3.0, Streamers = 22, Uneven = 0.4, Flow = 0.45, Spin = 0.02, Twist = 0.0, Breathe = 0.02, BreathePeriod = 2.2,
                    Rays = 0.9, Wisps = 0.12, Spikes = 6, SpikeLength = 0.7, Streak = 0.6, Ghosts = 4, Ring = 0.6 };
                // a black hole: the hot restless gas over and under its disk, and a long cold streak in the lens
                case "hole": return new GlowStyle { Reach = 2.8, Streamers = 7, Uneven = 0.75, Flow = 0.55, Spin = 0.09, Twist = 0.08, Breathe = 0.08, BreathePeriod = 3.1,
                    Rays = 0.55, Wisps = 0.55, Spikes = 4, SpikeLength = 0.16, Streak = 1.2, Ghosts = 2, Ring = 0, Glow = 0 };
            }
            return null;
        }

        public static bool Known(string kind) { return Kind(kind) != null; }

        // a number from a name, the same on every machine and every run
        public static int SeedOf(string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name ?? "") h = (h ^ c) * 16777619u;
                return (int)(h & 0xFFFFF);
            }
        }

        static double Roll(int seed, int which) { return SkyNoise.Hash(seed, which); }

        public static GlowStyle For(string kind, string bodyName)
        {
            GlowStyle s = Kind(kind) ?? Kind("blue");
            int seed = SeedOf(bodyName);
            s.Seed = seed;
            s.Reach *= 0.85 + 0.3 * Roll(seed, 1);
            s.Streamers = Math.Max(2, (int)Math.Round(s.Streamers * (0.75 + 0.5 * Roll(seed, 2))));
            if (kind != "magnetar")
            {
                // which way it turns is its own (the magnetar keeps step with its flashes)
                s.Spin *= (Roll(seed, 3) < 0.5 ? -1 : 1) * (0.7 + 0.6 * Roll(seed, 4));
                s.Twist *= Roll(seed, 5) < 0.5 ? -1 : 1;
                s.Flow *= 0.8 + 0.4 * Roll(seed, 6);
                s.BreathePeriod *= 0.8 + 0.4 * Roll(seed, 7);
            }
            s.SpikeAngle = Roll(seed, 8) * Math.PI;
            s.SpikeLength *= 0.85 + 0.3 * Roll(seed, 9);
            s.Streak *= 0.85 + 0.3 * Roll(seed, 10);
            return s;
        }
    }

    public static class SkyCorona
    {
        public const int Around = 96;
        const double Limb = 0.97;                  // the inner edge: just inside the disk, which hides it
        static readonly double[] Shares = { 0, 0.05, 0.14, 0.28, 0.46, 0.70, 1 };
        static readonly double[] Fade = Profile();
        static readonly double[] Cos = Circle(false), Sin = Circle(true);
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);

        static double[] Profile()
        {
            double[] f = new double[Shares.Length];
            for (int i = 0; i < f.Length; i++) f[i] = i == 0 ? 0.8 : Math.Pow(1 - Shares[i], 1.7);
            return f;
        }

        static double[] Circle(bool sine)
        {
            double[] v = new double[Around + 1];
            for (int i = 0; i <= Around; i++) v[i] = sine ? Math.Sin(2 * Math.PI * i / Around) : Math.Cos(2 * Math.PI * i / Around);
            return v;
        }

        static double Frac(double v) { return v - Math.Floor(v); }

        // thin gas far from the star shows its colour more strongly than the glare close in
        static Rgba Deep(Rgba c) { return new Rgba(c.r * c.r, c.g * c.g, c.b * c.b, c.a); }

        // how bright and long the tongue at "turn" (0..1 round the star) is: it travels round and changes shape
        public static double Streamer(GlowStyle s, double turn, double seconds)
        {
            double n = SkyNoise.Loop(s.Seed % 97 + seconds * 0.07, Frac(turn + s.Spin * seconds), s.Streamers, 2);
            return SkyShapes.Smooth(0.28, 0.74, n);
        }

        // the restless brightness of very hot gas: 0.4 .. 1
        public static double Flicker(int seed, double seconds)
        {
            double slow = SkyNoise.Value(seconds * 1.7, seed % 101 + 0.5), fast = SkyNoise.Value(seconds * 6.3, seed % 89 + 7.5);
            return 0.4 + 0.42 * slow + 0.18 * fast;
        }

        // The whole corona round a body "radius" metres across at "centre" (metres from the camera), facing it.
        // rays, wisps: the two skins; strands: loops standing on the limb.
        public static void Draw(ISkyMesh rays, ISkyMesh wisps, ISkyMesh strands, Vec3d centre, Vec3d right, Vec3d up, double radius,
                                GlowStyle s, Rgba colour, double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            double breathe = 1 + s.Breathe * Math.Sin(2 * Math.PI * Frac(seconds / s.BreathePeriod + (s.Seed % 17) / 17.0));
            if (s.Rays > 0)
                Skin(rays, centre, right, up, radius, s, colour, seconds, (float)(strength * s.Rays), breathe, 3, 1.0, 1.0, 1.0);
            if (s.Wisps > 0)
            {
                // stretched with the reach so each cloud is taller than wide, and still leaves at the same speed
                double outwards = 0.5 * (s.Reach - 1) / (s.Reach + 1);
                Skin(wisps, centre, right, up, radius, s, colour, seconds + 41, (float)(strength * s.Wisps), 2 - breathe, 2, outwards,
                     0.4 * outwards, 1.8);
            }
            if (s.Shells > 0) Shells(wisps, centre, right, up, radius, s, colour, seconds, strength);
            if (s.Loops > 0) Loops(strands, centre, right, up, radius, s, colour, seconds, strength);
        }

        // The star's face, for when it is too far off for the camera to draw its ball. Drawn from the middle of the glow
        // texture, which is solid there.
        public static void Disk(ISkyMesh glow, Vec3d centre, Vec3d right, Vec3d up, double radius, Rgba colour)
        {
            int middle = glow.Add(centre, 0.5f, 0.5f, colour), previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                int rim = glow.Add(centre + (right * Cos[a] + up * Sin[a]) * radius, 0.5f, 0.5f, colour);
                if (previous >= 0) glow.Quad(middle, previous, rim, rim);
                previous = rim;
            }
        }

        // one ring-shaped sheet from the limb to the reach, its texture sliding round and outwards
        static void Skin(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double radius, GlowStyle s, Rgba colour, double seconds,
                         float strength, double breathe, int tiles, double outwardTiles, double flow, double twist)
        {
            double slideOut = Frac(s.Flow * flow * seconds), slideRound = Frac(s.Spin * seconds * tiles);
            int rows = Shares.Length, first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double turn = (double)a / Around;
                Vec3d direction = right * Cos[a] + up * Sin[a];
                double reach = (s.Reach - 1) * breathe * (1 - s.Uneven * 0.8 * (1 - Streamer(s, turn + s.Twist * twist, seconds)));
                for (int r = 0; r < rows; r++)
                {
                    double share = Shares[r];
                    double bright = 0.45 + 0.55 * Streamer(s, turn + s.Twist * twist * share, seconds);
                    double near = 1 - share;
                    Rgba c = Rgba.Lerp(Rgba.Lerp(colour, Deep(colour), (float)(1.6 * share)), White, (float)(0.55 * near * near * near));
                    c.a = (float)Math.Max(0, Math.Min(1, strength * Fade[r] * bright));
                    Vec3d p = centre + direction * (radius * (Limb + Math.Max(0, reach) * share));
                    int index = mesh.Add(p, (float)((turn + s.Twist * twist * share) * tiles + slideRound),
                                         (float)(share * outwardTiles - slideOut), c);
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r < rows - 1; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }
        }

        // rings of gas leaving the star one after another, each fading as it grows
        static void Shells(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double radius, GlowStyle s, Rgba colour, double seconds,
                           float strength)
        {
            for (int k = 0; k < s.Shells; k++)
            {
                double phase = Frac(seconds / (s.ShellPeriod * s.Shells) + (double)k / s.Shells);
                double size = radius * (1 + (s.Reach - 1) * phase);
                double light = strength * 0.65 * Math.Pow(1 - phase, 1.5) * SkyShapes.Smooth(0, 0.1, phase);
                if (!(light > 1.0 / 255)) continue;
                int previous = -1;
                for (int a = 0; a <= Around; a++)
                {
                    Vec3d direction = right * Cos[a] + up * Sin[a];
                    float u = (float)a / Around * 4 + k * 0.37f;
                    int first = -1;
                    for (int r = 0; r < 3; r++)
                    {
                        Rgba c = Rgba.Lerp(colour, White, 0.2f);
                        c.a = r == 1 ? (float)Math.Min(1, light) : 0f;
                        int index = mesh.Add(centre + direction * (size * (0.88 + 0.12 * r)), u, (float)(0.17 * r + phase), c);
                        if (r == 0) first = index;
                    }
                    if (previous >= 0)
                        for (int r = 0; r < 2; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                    previous = first;
                }
            }
        }

        // Prominences: loops of glowing gas that rise from the limb, hang, and sink somewhere else the next time.
        static void Loops(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double radius, GlowStyle s, Rgba colour, double seconds,
                          float strength)
        {
            const int Points = 18;
            for (int l = 0; l < s.Loops; l++)
            {
                double period = 16 + 22 * SkyNoise.Hash(s.Seed, 20 + l);
                double life = seconds / period + SkyNoise.Hash(s.Seed, 40 + l);
                int cycle = (int)Math.Floor(life);
                double phase = life - cycle, swell = Math.Sin(Math.PI * phase);
                double middle = SkyNoise.Hash(s.Seed + l * 131, cycle) * 2 * Math.PI;
                double span = 0.22 + 0.34 * SkyNoise.Hash(s.Seed + l * 977, cycle);
                double height = s.LoopHeight * (0.45 + 0.55 * SkyNoise.Hash(s.Seed + l * 53, cycle)) * Math.Sqrt(Math.Max(0, swell));
                Rgba c = Rgba.Lerp(colour, White, 0.25f);
                c.a = (float)Math.Max(0, Math.Min(1, strength * 0.6 * swell));
                if (!(c.a > 1f / 255)) continue;
                int previous = -1;
                for (int i = 0; i < Points; i++)
                {
                    double q = (double)i / (Points - 1), arch = Math.Sin(Math.PI * q);
                    double angle = middle + (q - 0.5) * span;
                    Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                    // each part of the loop sways a little on its own
                    double sway = 1 + 0.08 * Math.Sin(seconds * 0.9 + i * 0.7 + l);
                    double r = radius * (0.99 + height * arch * sway), wide = radius * (0.014 + 0.016 * arch);
                    int left = mesh.Add(centre + direction * (r - wide), 0f, 0.5f, c);
                    mesh.Add(centre + direction * (r + wide), 1f, 0.5f, c);
                    if (previous >= 0) mesh.Quad(previous, previous + 1, left, left + 1);
                    previous = left;
                }
            }
        }

        // a black hole's lamps: their size and height over the disk in horizon radii, and how far their gas reaches in sizes
        public const double LampRadii = 1.0, LampReach = 2.4, LampHeightRadii = 7;
        static readonly double[] KnotShares = { 0, 0.14, 0.30, 0.48, 0.70, 1 };
        static readonly double[] KnotFade = { 0, 0.55, 1, 0.65, 0.28, 0 };

        // The compact corona of a black hole: a flickering knot of very hot gas over (or under) the inner disk. It has
        // no ball in it, so unlike a star's corona it is filled from the middle and has no rim anywhere.
        // up: along the hole's axis, the way the knot is stretched.
        public static void Lamp(ISkyMesh rays, ISkyMesh wisps, ISkyMesh glow, Vec3d centre, Vec3d right, Vec3d up, double radius,
                                GlowStyle s, Rgba colour, double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            float f = (float)Flicker(s.Seed, seconds);
            Knot(rays, centre, right, up, radius, s, colour, seconds, strength * f * s.Rays, 3, 1.0, 1.0, 1.0);
            Knot(wisps, centre, right, up, radius, s, colour, seconds + 41, strength * f * s.Wisps, 2, 0.5, 0.3, 1.8);
            Spot(glow, centre, right, up, radius * (1.9 + 0.3 * f), Rgba.Lerp(colour, White, 0.2f), 0.3 * strength * f);
            Spot(glow, centre, right, up, radius * (0.95 + 0.2 * f), Rgba.Lerp(colour, White, 0.65f), 0.8 * strength * f);
        }

        static void Spot(ISkyMesh glow, Vec3d centre, Vec3d right, Vec3d up, double size, Rgba colour, double light)
        {
            colour.a = (float)Math.Max(0, Math.Min(1, light));
            SkyShapes.Billboard(glow, centre, right * size, up * (size * 1.25), colour);
        }

        static void Knot(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double radius, GlowStyle s, Rgba colour, double seconds,
                         double strength, int tiles, double outwardTiles, double flow, double twist)
        {
            if (!(strength > 0)) return;
            double slideOut = Frac(s.Flow * flow * seconds), slideRound = Frac(s.Spin * seconds * tiles);
            int rows = KnotShares.Length, first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double turn = (double)a / Around;
                Vec3d direction = right * Cos[a] + up * Sin[a];
                double reach = LampReach * (1 - s.Uneven * 0.7 * (1 - Streamer(s, turn + s.Twist * twist, seconds)));
                for (int r = 0; r < rows; r++)
                {
                    double share = KnotShares[r];
                    double bright = 0.45 + 0.55 * Streamer(s, turn + s.Twist * twist * share, seconds);
                    Rgba c = Rgba.Lerp(colour, White, (float)(0.5 * (1 - share) * (1 - share)));
                    c.a = (float)Math.Max(0, Math.Min(1, strength * KnotFade[r] * bright));
                    int index = mesh.Add(centre + direction * (radius * reach * share),
                                         (float)((turn + s.Twist * twist * share) * tiles + slideRound),
                                         (float)(share * outwardTiles - slideOut), c);
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r < rows - 1; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }
        }
    }
}
