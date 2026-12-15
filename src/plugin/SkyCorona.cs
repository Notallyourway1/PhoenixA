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
        // the face (SkySurface): its grain, how fast the edge darkens, how far the middle burns to white
        public int Surface;
        public double LimbDarkening = 0.6, Heat = 0.3, SpotSize = 0.06, SurfaceTurn = 0.004;   // turns per second
        public int Spots;                          // groups of them
        // the wind it blows (SkyWind): strength (0 none), how far in radii, radii a second, radians of spiral a radius
        public double Wind, WindReach = 10, WindSpeed = 0.7, WindWinding = 0.15;
        public int WindCount = 240, WindStreams = 4;
        public double EjectionPeriod;              // seconds from one thrown-off cloud to the next (0: none)
        // SkyActivity: the light over its edge, the jagged fringe there, the bright network creeping over the face
        public double Bloom, Fringe, Boil;
        // what keeps look-alike kinds apart: how uneven the edge of the ball is (in radii), and a tint on the face
        public double Lumpy;
        public double TintR = 1, TintG = 1, TintB = 1;
    }

    // The kinds of body, and each one's own variation on its kind (from its name, so it never changes).
    public static class GlowStyles
    {
        static GlowStyle Kind(string kind)
        {
            switch (kind)
            {
                // a hot O star: long fine streamers, a big starburst; an almost plain blazing face
                case "hot": return new GlowStyle { Bloom = 1.2, Fringe = 0.3, Boil = 0.20, Wind = 0.85, WindReach = 14, WindSpeed = 1.3, WindWinding = 0.10, WindCount = 420, EjectionPeriod = 38,
                    Reach = 3.2, Streamers = 13, Uneven = 0.55, Flow = 0.20, Spin = 0.004, Twist = 0.05, Breathe = 0.03, BreathePeriod = 9,
                    Rays = 0.55, Wisps = 0.22, Spikes = 4, SpikeLength = 0.85, Streak = 1.2, Ghosts = 6, Ring = 0.5,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.35, Heat = 0.65, SurfaceTurn = 0.010 };
                // a B star: crisp streamers and a couple of prominences
                case "blue": return new GlowStyle { Bloom = 1.1, Fringe = 0.35, Boil = 0.18, Wind = 0.70, WindReach = 12, WindSpeed = 1.0, WindWinding = 0.12, WindCount = 330, EjectionPeriod = 44,
                    Reach = 2.4, Streamers = 9, Uneven = 0.6, Flow = 0.15, Spin = -0.006, Twist = 0.03, Breathe = 0.03, BreathePeriod = 7,
                    Rays = 0.50, Wisps = 0.2, Loops = 2, LoopHeight = 0.3, Spikes = 4, SpikeLength = 0.6, Streak = 0.8, Ghosts = 4, Ring = 0.35,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.42, Heat = 0.55, SurfaceTurn = 0.008 };
                // a white A or F star: a clean bright face and a thin crown
                case "white": return new GlowStyle { Bloom = 1.0, Fringe = 0.45, Boil = 0.17, Wind = 0.50, WindReach = 9, WindSpeed = 0.8, WindWinding = 0.12, WindCount = 220, EjectionPeriod = 70,
                    Reach = 1.9, Streamers = 10, Uneven = 0.5, Flow = 0.12, Spin = 0.005, Twist = 0.02, Breathe = 0.02, BreathePeriod = 8,
                    Rays = 0.42, Wisps = 0.18, Loops = 2, LoopHeight = 0.22, Spikes = 4, SpikeLength = 0.5, Streak = 0.7, Ghosts = 4, Ring = 0.3,
                    // warmer than a white dwarf, and grained where the dwarf is like polished stone
                    Surface = SkySurface.Granules, LimbDarkening = 0.55, Heat = 0.45, SurfaceTurn = 0.006, TintG = 0.98, TintB = 0.93 };
                // a star like the Sun: grain, a few spot groups, arches of gas on the limb
                case "yellow": return new GlowStyle { Bloom = 0.9, Fringe = 1.0, Boil = 0.34, Wind = 0.60, WindReach = 11, WindSpeed = 0.7, WindWinding = 0.24, WindCount = 280, EjectionPeriod = 24,
                    Reach = 1.8, Streamers = 8, Uneven = 0.65, Flow = 0.05, Spin = 0.002, Twist = 0.03, Breathe = 0.02, BreathePeriod = 12,
                    Rays = 0.32, Wisps = 0.28, Loops = 5, LoopHeight = 0.28, Spikes = 4, SpikeLength = 0.42, Streak = 0.6, Ghosts = 3, Ring = 0.25,
                    Surface = SkySurface.Granules, LimbDarkening = 0.62, Heat = 0.4, Spots = 4, SpotSize = 0.055, SurfaceTurn = 0.004 };
                // Wolf-Rayet: a fast clumpy wind wound into a spiral
                case "wolf": return new GlowStyle { Bloom = 1.2, Fringe = 0.3, Boil = 0.36, Wind = 1.00, WindReach = 18, WindSpeed = 2.0, WindWinding = 0.32, WindCount = 560, EjectionPeriod = 13,
                    Reach = 5.0, Streamers = 5, Uneven = 0.68, Flow = 0.34, Spin = 0.022, Twist = 0.24, Breathe = 0.06, BreathePeriod = 5,
                    Rays = 0.45, Wisps = 0.7, Spikes = 6, SpikeLength = 0.65, Streak = 0.8, Ghosts = 5, Ring = 0.3,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.3, Heat = 0.6, SurfaceTurn = 0.015 };
                // luminous blue variable: slow big swells and shells of gas thrown off
                case "variable": return new GlowStyle { Bloom = 1.15, Fringe = 0.55, Boil = 0.30, Wind = 0.85, WindReach = 14, WindSpeed = 0.6, WindWinding = 0.15, WindCount = 400, EjectionPeriod = 21,
                    Reach = 4.4, Streamers = 7, Uneven = 0.7, Flow = 0.08, Spin = 0.002, Twist = 0.05, Breathe = 0.10, BreathePeriod = 23,
                    Rays = 0.38, Wisps = 0.65, Shells = 3, ShellPeriod = 17, Spikes = 8, SpikeLength = 0.75, Streak = 1.3, Ghosts = 6, Ring = 0.8,
                    Surface = SkySurface.Cells, LimbDarkening = 0.4, Heat = 0.55, SurfaceTurn = 0.002, Lumpy = 0.018 };
                // an orange star: a short soft corona, spots and gentle loops
                case "orange": return new GlowStyle { Bloom = 0.8, Fringe = 1.0, Boil = 0.32, Wind = 0.58, WindReach = 10, WindSpeed = 0.6, WindWinding = 0.26, WindCount = 250, EjectionPeriod = 28,
                    Reach = 1.8, Streamers = 6, Uneven = 0.45, Flow = 0.05, Spin = 0.003, Twist = 0.04, Breathe = 0.02, BreathePeriod = 13,
                    Rays = 0.35, Wisps = 0.4, Loops = 6, LoopHeight = 0.34, Spikes = 6, SpikeLength = 0.42, Streak = 0.55, Ghosts = 4, Ring = 0.25,
                    Surface = SkySurface.Granules, LimbDarkening = 0.7, Heat = 0.28, Spots = 5, SpotSize = 0.075, SurfaceTurn = 0.003 };
                // a red dwarf: a restless little star, heavily spotted, forever flaring
                case "ember": return new GlowStyle { Bloom = 0.7, Fringe = 1.0, Boil = 0.30, Wind = 0.62, WindReach = 10, WindSpeed = 0.9, WindWinding = 0.30, WindCount = 260, EjectionPeriod = 11,
                    Reach = 1.9, Streamers = 6, Uneven = 0.7, Flow = 0.08, Spin = 0.004, Twist = 0.05, Breathe = 0.05, BreathePeriod = 6,
                    Rays = 0.28, Wisps = 0.45, Loops = 8, LoopHeight = 0.55, Shells = 1, ShellPeriod = 11, Spikes = 4, SpikeLength = 0.3, Streak = 0.5, Ghosts = 3, Ring = 0.2,
                    Surface = SkySurface.Granules, LimbDarkening = 0.72, Heat = 0.18, Spots = 8, SpotSize = 0.11, SurfaceTurn = 0.007 };
                // a red giant: broad slow plumes that breathe, over huge convection cells
                case "red": return new GlowStyle { Bloom = 0.65, Fringe = 0.65, Boil = 0.24, Wind = 0.55, WindReach = 7, WindSpeed = 0.22, WindWinding = 0.12, WindCount = 220, EjectionPeriod = 34,
                    Reach = 2.1, Streamers = 5, Uneven = 0.6, Flow = 0.03, Spin = -0.0025, Twist = 0.035, Breathe = 0.09, BreathePeriod = 31,
                    Rays = 0.22, Wisps = 0.7, Loops = 4, LoopHeight = 0.4, Spikes = 6, SpikeLength = 0.36, Streak = 0.5, Ghosts = 3, Ring = 0.2,
                    // a round, orange giant
                    Surface = SkySurface.Cells, LimbDarkening = 0.75, Heat = 0.18, Spots = 2, SpotSize = 0.14, SurfaceTurn = 0.0015,
                    Lumpy = 0.005, TintG = 1.10 };
                // a carbon star: deep red, wrapped in its own sooty puffs
                case "carbon": return new GlowStyle { Bloom = 0.55, Fringe = 0.4, Boil = 0.18, Wind = 0.65, WindReach = 8, WindSpeed = 0.15, WindWinding = 0.08, WindCount = 240, EjectionPeriod = 40,
                    Reach = 3.2, Streamers = 4, Uneven = 0.85, Flow = 0.02, Spin = 0.0012, Twist = 0.05, Breathe = 0.11, BreathePeriod = 41,
                    Rays = 0.12, Wisps = 1.0, Shells = 2, ShellPeriod = 29, Spikes = 6, SpikeLength = 0.32, Streak = 0.5, Ghosts = 3, Ring = 0.25,
                    Surface = SkySurface.Cells, LimbDarkening = 0.8, Heat = 0.05, Spots = 4, SpotSize = 0.12, SurfaceTurn = 0.001, Lumpy = 0.022 };
                // the red supergiant: huge ragged convective plumes
                case "supergiant": return new GlowStyle { Bloom = 0.7, Fringe = 0.7, Boil = 0.26, Wind = 0.70, WindReach = 8, WindSpeed = 0.18, WindWinding = 0.10, WindCount = 280, EjectionPeriod = 31,
                    Reach = 2.9, Streamers = 4, Uneven = 0.85, Flow = 0.018, Spin = 0.0015, Twist = 0.045, Breathe = 0.07, BreathePeriod = 47,
                    Rays = 0.2, Wisps = 0.85, Loops = 6, LoopHeight = 0.65, Spikes = 8, SpikeLength = 0.5, Streak = 0.7, Ghosts = 4, Ring = 0.3,
                    // deeper red than a giant, and so swollen and restless that it is not even round
                    Surface = SkySurface.Cells, LimbDarkening = 0.82, Heat = 0.10, SurfaceTurn = 0.0008, Lumpy = 0.05,
                    TintG = 0.70, TintB = 0.62 };
                // wrapped in dust: a lumpy drifting halo, no sharp rays
                case "dust": return new GlowStyle { Reach = 3.0, Streamers = 3, Uneven = 0.9, Flow = 0.015, Spin = 0.001, Twist = 0.03, Breathe = 0.03, BreathePeriod = 19,
                    Rays = 0.0, Wisps = 0.8, Spikes = 0, SpikeLength = 0, Streak = 0.35, Ghosts = 2, Ring = 0.5, Glow = 0.8 };
                // the magnetar: turns with its 3.76 s spin and throws a ring with every flash
                case "magnetar": return new GlowStyle { Bloom = 1.0, Wind = 0.90, WindReach = 140, WindSpeed = 22, WindWinding = 0.09, WindCount = 380, WindStreams = 2,
                    Reach = 60, Streamers = 2, Uneven = 0.65, Flow = 0.8, Spin = 1 / 3.76, Twist = 0.18, Breathe = 0.12, BreathePeriod = 3.76,
                    Rays = 0.8, Wisps = 0.2, Shells = 2, ShellPeriod = 3.76, Spikes = 4, SpikeLength = 0.6, Streak = 1.4, Ghosts = 5, Ring = 0.6 };
                // a white dwarf: a tight shimmering crown, like cut crystal
                case "dwarf": return new GlowStyle { Bloom = 1.3, Boil = 0.14, Wind = 0.30, WindReach = 8, WindSpeed = 1.8, WindWinding = 0.20, WindCount = 150,
                    Reach = 3.0, Streamers = 22, Uneven = 0.4, Flow = 0.45, Spin = 0.02, Twist = 0.0, Breathe = 0.02, BreathePeriod = 2.2,
                    Rays = 0.9, Wisps = 0.12, Spikes = 6, SpikeLength = 0.7, Streak = 0.6, Ghosts = 4, Ring = 0.6,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.25, Heat = 0.75, SurfaceTurn = 0.05, TintR = 0.82, TintG = 0.92 };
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
                s.Flow *= 0.8 + 0.4 * Roll(seed, 6);
                s.BreathePeriod *= 0.8 + 0.4 * Roll(seed, 7);
            }
            // The turning is added to where the picture is read, so the picture itself goes the other way: to lag behind
            // it, the outer edge is laid towards the turning's own sign.
            if (s.Spin > 0) s.Twist = -s.Twist;
            s.SpikeAngle = Roll(seed, 8) * Math.PI;
            s.SpikeLength *= 0.85 + 0.3 * Roll(seed, 9);
            s.Streak *= 0.85 + 0.3 * Roll(seed, 10);
            // its own wind: wound the way the star turns. A face goes backwards about its pole, as the game's bodies do
            // (SkySurface.Direction); the magnetar's field goes forwards (SkyActivity.Magnet).
            s.Wind *= 0.85 + 0.3 * Roll(seed, 11);
            s.WindSpeed *= 0.8 + 0.4 * Roll(seed, 12);
            s.WindWinding *= (kind == "magnetar" ? 1 : -1) * (0.8 + 0.4 * Roll(seed, 13));
            if (kind != "magnetar") s.WindStreams = 3 + (int)(3 * Roll(seed, 14));
            s.EjectionPeriod *= 0.8 + 0.4 * Roll(seed, 15);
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
        // rays, wisps: the two skins; strands: loops standing on the limb. skins false: the star shader has drawn the
        // glow itself, so only the shells and loops are wanted.
        public static void Draw(ISkyMesh rays, ISkyMesh wisps, ISkyMesh strands, Vec3d centre, Vec3d right, Vec3d up, double radius,
                                GlowStyle s, Rgba colour, double seconds, float strength, bool skins = true)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            double breathe = 1 + s.Breathe * Math.Sin(2 * Math.PI * Frac(seconds / s.BreathePeriod + (s.Seed % 17) / 17.0));
            if (skins && s.Rays > 0)
                Skin(rays, centre, right, up, radius, s, colour, seconds, (float)(strength * s.Rays), breathe, 3, 1.0, 1.0, 1.0);
            if (skins && s.Wisps > 0)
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
                    bool faced = s.Surface != SkySurface.None;
                    double profile = faced && r == 0 ? 0.1 : faced && r == 1 ? 0.55 : Fade[r];
                    c.a = (float)Math.Max(0, Math.Min(1, strength * profile * bright));
                    Vec3d p = centre + direction * (radius * ((faced ? 1.0 : Limb) + Math.Max(0, reach) * share));
                    int index = mesh.Add(p, (float)((turn + s.Twist * twist * share) * tiles + slideRound),
                                         (float)(share * outwardTiles - slideOut), c);
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r < rows - 1; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }
        }

        // how a shell's light falls off across its width: a magnetar's flash rings are narrow and even, the gas a star
        // throws off is a broad soft band
        static readonly double[] RingAt = { 0.88, 1.0, 1.12 }, RingLight = { 0, 1, 0 };
        static readonly double[] GasAt = { 0.74, 0.88, 1.0, 1.07, 1.16 }, GasLight = { 0, 0.45, 1, 0.45, 0 };

        // rings of gas leaving the star one after another, each fading as it grows
        static void Shells(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double radius, GlowStyle s, Rgba colour, double seconds,
                           float strength)
        {
            // gas off a star with a face leaves in uneven arcs, each shell its own shape; the magnetar's rings are true rings
            bool gas = s.Surface != SkySurface.None;
            double[] at = gas ? GasAt : RingAt, lit = gas ? GasLight : RingLight;
            for (int k = 0; k < s.Shells; k++)
            {
                double phase = Frac(seconds / (s.ShellPeriod * s.Shells) + (double)k / s.Shells);
                double size = radius * (1 + (s.Reach - 1) * phase);
                double light = strength * (gas ? 0.55 : 0.65) * Math.Pow(1 - phase, 1.5) * SkyShapes.Smooth(0, 0.1, phase);
                if (!(light > 1.0 / 255)) continue;
                int previous = -1;
                for (int a = 0; a <= Around; a++)
                {
                    double turn = a == Around ? 0 : (double)a / Around, wobble = 1, patch = 1;
                    if (gas)
                    {
                        wobble = 1 + 0.30 * (SkyNoise.Loop(s.Seed % 53 + k * 7.3 + phase * 1.5, turn, 5, 2) - 0.5);
                        patch = 0.05 + 0.95 * SkyShapes.Smooth(0.34, 0.70, SkyNoise.Loop(s.Seed % 41 + k * 3.1 + phase * 2.0, turn, 7, 2));
                    }
                    Vec3d direction = right * Cos[a] + up * Sin[a];
                    float u = (float)a / Around * 4 + k * 0.37f;
                    int first = -1;
                    for (int r = 0; r < at.Length; r++)
                    {
                        Rgba c = Rgba.Lerp(colour, White, 0.2f);
                        c.a = (float)Math.Min(1, light * lit[r] * patch);
                        int index = mesh.Add(centre + direction * (size * at[r] * wobble), u,
                                             (float)((at[r] - at[0]) * 1.4 - phase), c);
                        if (r == 0) first = index;
                    }
                    if (previous >= 0)
                        for (int r = 0; r + 1 < at.Length; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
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
                Rgba c = Rgba.Lerp(colour, new Rgba(1f, 0.30f, 0.24f, 1f), 0.65f);
                c.a = (float)Math.Max(0, Math.Min(1, strength * 0.5 * swell));
                if (!(c.a > 1f / 255)) continue;
                // a bright thread, a thinner one beside it and a broad faint glow round the two
                for (int thread = 0; thread < 3; thread++)
                {
                    Rgba tone = c;
                    tone.a = (float)(c.a * (thread == 0 ? 1.0 : thread == 1 ? 0.65 : 0.3));
                    double tall = height * (thread == 1 ? 0.8 : 1.0), spread = span * (thread == 1 ? 0.82 : 1.0);
                    double slip = thread == 1 ? 0.07 * (SkyNoise.Hash(s.Seed + l, cycle + 5) - 0.5) : 0;
                    double thick = thread == 0 ? 1.3 : thread == 1 ? 0.7 : 1.6;
                    int previous = -1;
                    for (int i = 0; i < Points; i++)
                    {
                        double q = (double)i / (Points - 1), arch = Math.Sin(Math.PI * q);
                        double angle = middle + slip + (q - 0.5) * spread;
                        Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                        // each part of the loop sways a little on its own
                        double sway = 1 + 0.08 * Math.Sin(seconds * 0.9 + i * 0.7 + l + thread * 2.1);
                        double r = radius * (0.99 + tall * arch * sway), wide = radius * (0.010 + 0.010 * arch) * thick;
                        int left = mesh.Add(centre + direction * (r - wide), 0f, 0.5f, tone);
                        mesh.Add(centre + direction * (r + wide), 1f, 0.5f, tone);
                        if (previous >= 0) mesh.Quad(previous, previous + 1, left, left + 1);
                        previous = left;
                    }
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
