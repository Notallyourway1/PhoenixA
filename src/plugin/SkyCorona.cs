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
        public double Spin;                        // turns per second, of a black hole's lamps (a star's corona goes round with its face)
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
        // From afar it is as if its face had been exposed so many times as long, and burnt out by that (see SkyFlare.Dazzle): the darker its
        // face, the longer that takes, by way of orange and gold.
        public double Burns = 2.4;
        public double Exposed(double dazzle) { return Math.Pow(Burns, Math.Max(0, Math.Min(1, dazzle))); }
        // the face (SkySurface): its grain, how fast the edge darkens, how far the middle burns to white
        public int Surface;
        public double LimbDarkening = 0.6, Heat = 0.3, SpotSize = 0.06, SurfaceTurn = 0.004;   // turns per second
        public int Spots;                          // groups of them
        // the wind it blows (SkyWind): strength (0 none), how far in radii, radii a second, radians of spiral a radius
        public double Wind, WindReach = 10, WindSpeed = 0.7, WindWinding = 0.15;
        public int WindCount = 96, WindStreams = 4;    // how many streaks of it fly at a time, in how many streams
        public double Eruptions;                   // how many eruptions are under way at a time, on average (0: it throws nothing off)
        // SkyActivity: the light over its edge, the jagged fringe there, the bright network creeping over the face
        public double Bloom, Fringe, Boil;
        public double FlareRest = 1;               // times as long as usual from one flare of a spot group to its next
        // what keeps look-alike kinds apart: how uneven the edge of the ball is (in radii), and a tint on the face
        public double Lumpy;
        public double TintR = 1, TintG = 1, TintB = 1;
        // what makes this star's face its own (GlowStyles.For rolls them from its name): how much finer or coarser its
        // grain is, how deep the lanes between grains, how blotchy, and which way its gas streams (+ east and west,
        // - north and south); belts either side of the equator, at this latitude (radians, 0 none), where bright patches
        // and spots gather, and how bright; a cap at each pole (+ brighter, - darker); patches a little hotter or cooler;
        // how much the equator gains on the poles as it turns
        public double Grain = 1, Lanes = 1, Blotch = 1, Stretch, Belt, BeltLight, Cap, Patchy, Shear = 0.2;
        public int SpotHabit;                      // 0 in the belts, 1 a few big, 2 many small, 3 some near the poles
        // A wind so thick that the star is seen through it: how thick (+ gas that glows, - soot that darkens, 0 none), how
        // far out from the edge it shows (radii), how fine its clots are, and how fast they stream out
        public double Veil, VeilReach, VeilGrain = 5, VeilSpeed = 0.05;
        public double Flat, Poles, Waves;          // a fast turner bulges at its waist and shines at its poles; ripples
        // (StarBuild) the ring of gas round its waist; how far a close partner draws it out of round (radii), and the way there, unit length, as
        // seen now: none until whoever draws the star has said so
        public double GasRing, Pull;
        public string PulledBy;
        public Vec3d PulledTo;
        public double CoolR = 1, CoolG = 1, CoolB = 1;     // a tint on the coolest gas of a blazing face alone (shader only)
        public double[] Mix;                       // how much it leans to each kind of eruption (SkyEruptions)
    }

    // The kinds of body, and each one's own variation on its kind (from its name, so it never changes).
    public static class GlowStyles
    {
        static GlowStyle Kind(string kind)
        {
            switch (kind)
            {
                // a hot O star: long fine streamers, a big starburst; an almost plain blazing face, flattened by its own turning
                case "hot": return new GlowStyle { Bloom = 1.2, Fringe = 0.3, Boil = 0.20, Wind = 0.85, WindReach = 14, WindSpeed = 1.3, WindWinding = 0.10, WindCount = 168, Eruptions = 1.0,
                    Reach = 3.2, Streamers = 13, Uneven = 0.55, Flow = 0.20, Twist = 0.05, Breathe = 0.03, BreathePeriod = 9,
                    Rays = 0.55, Wisps = 0.22, Spikes = 4, SpikeLength = 0.85, Streak = 1.2, Ghosts = 6, Ring = 0.5,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.35, Heat = 0.65, SurfaceTurn = 0.010, Flat = 0.06, Poles = 0.55 };
                // a B star: crisp streamers and a couple of prominences
                case "blue": return new GlowStyle { Bloom = 1.1, Fringe = 0.35, Boil = 0.18, Wind = 0.70, WindReach = 12, WindSpeed = 1.0, WindWinding = 0.12, WindCount = 132, Eruptions = 0.5,
                    Reach = 2.4, Streamers = 9, Uneven = 0.6, Flow = 0.15, Twist = 0.03, Breathe = 0.03, BreathePeriod = 7,
                    Rays = 0.50, Wisps = 0.2, Loops = 2, LoopHeight = 0.3, Spikes = 4, SpikeLength = 0.6, Streak = 0.8, Ghosts = 4, Ring = 0.35,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.42, Heat = 0.55, SurfaceTurn = 0.008, Flat = 0.07, Poles = 0.55 };
                // a white A or F star: a clean bright face and a thin crown
                case "white": return new GlowStyle { Bloom = 1.0, Fringe = 0.45, Boil = 0.17, Wind = 0.50, WindReach = 9, WindSpeed = 0.8, WindWinding = 0.12, WindCount = 88, Eruptions = 0.25,
                    Reach = 1.9, Streamers = 10, Uneven = 0.5, Flow = 0.12, Twist = 0.02, Breathe = 0.02, BreathePeriod = 8,
                    Rays = 0.42, Wisps = 0.18, Loops = 2, LoopHeight = 0.22, Spikes = 4, SpikeLength = 0.5, Streak = 0.7, Ghosts = 4, Ring = 0.3,
                    // warmer than a white dwarf, and grained where the dwarf is like polished stone
                    Surface = SkySurface.Granules, LimbDarkening = 0.55, Heat = 0.45, SurfaceTurn = 0.006, TintG = 0.98, TintB = 0.93, Flat = 0.04, Poles = 0.35 };
                // a star like the Sun: grain, a few spot groups, arches of gas on the limb
                case "yellow": return new GlowStyle { Bloom = 0.9, Fringe = 1.0, Boil = 0.34, Wind = 0.60, WindReach = 11, WindSpeed = 0.7, WindWinding = 0.24, WindCount = 112, Eruptions = 0.4, FlareRest = 1.0909,
                    Reach = 1.8, Streamers = 8, Uneven = 0.65, Flow = 0.05, Twist = 0.03, Breathe = 0.02, BreathePeriod = 12,
                    Rays = 0.32, Wisps = 0.28, Loops = 5, LoopHeight = 0.28, Spikes = 4, SpikeLength = 0.42, Streak = 0.6, Ghosts = 3, Ring = 0.25,
                    Surface = SkySurface.Granules, LimbDarkening = 0.62, Heat = 0.4, Spots = 4, SpotSize = 0.055, SurfaceTurn = 0.004 };
                // Wolf-Rayet: a fast clumpy wind wound into a spiral, so thick near the star that its edge is lost in it
                case "wolf": return new GlowStyle { Bloom = 1.2, Fringe = 0.3, Boil = 0.36, Wind = 1.00, WindReach = 18, WindSpeed = 2.0, WindWinding = 0.32, WindCount = 224, Eruptions = 2.5,
                    Reach = 5.0, Streamers = 5, Uneven = 0.68, Flow = 0.34, Twist = 0.24, Breathe = 0.06, BreathePeriod = 5,
                    Rays = 0.45, Wisps = 0.7, Spikes = 6, SpikeLength = 0.65, Streak = 0.8, Ghosts = 5, Ring = 0.3,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.3, Heat = 0.6, SurfaceTurn = 0.015,
                    Veil = 1.0, VeilReach = 0.55, VeilGrain = 5.5, VeilSpeed = 0.060 };
                // luminous blue variable: slow big swells and shells of gas thrown off, a soft edge, peach where it has cooled
                case "variable": return new GlowStyle { Bloom = 1.15, Fringe = 0.55, Boil = 0.30, Wind = 0.85, WindReach = 14, WindSpeed = 0.6, WindWinding = 0.15, WindCount = 160, Eruptions = 0.45,
                    Reach = 4.4, Streamers = 7, Uneven = 0.7, Flow = 0.08, Twist = 0.05, Breathe = 0.10, BreathePeriod = 23,
                    Rays = 0.38, Wisps = 0.65, Shells = 3, ShellPeriod = 17, Spikes = 8, SpikeLength = 0.75, Streak = 1.3, Ghosts = 6, Ring = 0.8,
                    Surface = SkySurface.Cells, LimbDarkening = 0.4, Heat = 0.55, SurfaceTurn = 0.002, Lumpy = 0.018, CoolR = 1.52, CoolG = 1.25, CoolB = 0.78,
                    Veil = 0.6, VeilReach = 0.35, VeilGrain = 3.4, VeilSpeed = 0.022 };
                // an orange star: a short soft corona, spots and gentle loops
                case "orange": return new GlowStyle { Bloom = 0.8, Fringe = 1.0, Boil = 0.32, Wind = 0.58, WindReach = 10, WindSpeed = 0.6, WindWinding = 0.26, WindCount = 100, Eruptions = 0.35, FlareRest = 1.2727,
                    Reach = 1.8, Streamers = 6, Uneven = 0.45, Flow = 0.05, Twist = 0.04, Breathe = 0.02, BreathePeriod = 13,
                    Rays = 0.35, Wisps = 0.4, Loops = 6, LoopHeight = 0.34, Spikes = 6, SpikeLength = 0.42, Streak = 0.55, Ghosts = 4, Ring = 0.25,
                    Surface = SkySurface.Granules, LimbDarkening = 0.7, Heat = 0.28, Spots = 5, SpotSize = 0.075, SurfaceTurn = 0.003, Burns = 4 };
                // a red dwarf: a restless little star, heavily spotted, forever flaring
                case "ember": return new GlowStyle { Bloom = 0.7, Fringe = 1.0, Boil = 0.30, Wind = 0.62, WindReach = 10, WindSpeed = 0.9, WindWinding = 0.30, WindCount = 104, Eruptions = 0.4, FlareRest = 0.5,
                    Reach = 1.9, Streamers = 6, Uneven = 0.7, Flow = 0.08, Twist = 0.05, Breathe = 0.05, BreathePeriod = 6,
                    Rays = 0.28, Wisps = 0.45, Loops = 8, LoopHeight = 0.55, Shells = 1, ShellPeriod = 11, Spikes = 4, SpikeLength = 0.3, Streak = 0.5, Ghosts = 3, Ring = 0.2,
                    Surface = SkySurface.Granules, LimbDarkening = 0.72, Heat = 0.18, Spots = 8, SpotSize = 0.11, SurfaceTurn = 0.007, Burns = 5 };
                // a red giant: broad slow plumes that breathe, over huge convection cells
                case "red": return new GlowStyle { Bloom = 0.65, Fringe = 0.65, Boil = 0.24, Wind = 0.55, WindReach = 7, WindSpeed = 0.22, WindWinding = 0.12, WindCount = 88, Eruptions = 1.0, FlareRest = 1.5455,
                    Reach = 2.1, Streamers = 5, Uneven = 0.6, Flow = 0.03, Twist = 0.035, Breathe = 0.09, BreathePeriod = 31,
                    Rays = 0.22, Wisps = 0.7, Loops = 4, LoopHeight = 0.4, Spikes = 6, SpikeLength = 0.36, Streak = 0.5, Ghosts = 3, Ring = 0.2,
                    // a round, orange giant
                    Surface = SkySurface.Cells, LimbDarkening = 0.75, Heat = 0.18, Spots = 2, SpotSize = 0.14, SurfaceTurn = 0.0015,
                    Lumpy = 0.005, TintG = 1.10, Burns = 5 };
                // a carbon star: deep red, wrapped in its own sooty puffs, which drift across its face
                case "carbon": return new GlowStyle { Bloom = 0.55, Fringe = 0.4, Boil = 0.18, Wind = 0.65, WindReach = 8, WindSpeed = 0.15, WindWinding = 0.08, WindCount = 96, Eruptions = 2.0, FlareRest = 1.8182,
                    Reach = 3.2, Streamers = 4, Uneven = 0.85, Flow = 0.02, Twist = 0.05, Breathe = 0.11, BreathePeriod = 41,
                    Rays = 0.12, Wisps = 1.0, Shells = 2, ShellPeriod = 29, Spikes = 6, SpikeLength = 0.32, Streak = 0.5, Ghosts = 3, Ring = 0.25,
                    Surface = SkySurface.Cells, LimbDarkening = 0.8, Heat = 0.05, Spots = 4, SpotSize = 0.12, SurfaceTurn = 0.001, Lumpy = 0.022, Burns = 14,
                    Veil = -1.0, VeilReach = 0.75, VeilGrain = 2.7, VeilSpeed = 0.012 };
                // the red supergiant: huge ragged convective plumes
                case "supergiant": return new GlowStyle { Bloom = 0.7, Fringe = 0.7, Boil = 0.26, Wind = 0.70, WindReach = 8, WindSpeed = 0.18, WindWinding = 0.10, WindCount = 112, Eruptions = 0.65,
                    Reach = 2.9, Streamers = 4, Uneven = 0.85, Flow = 0.018, Twist = 0.045, Breathe = 0.07, BreathePeriod = 47,
                    Rays = 0.2, Wisps = 0.85, Loops = 6, LoopHeight = 0.65, Spikes = 8, SpikeLength = 0.5, Streak = 0.7, Ghosts = 4, Ring = 0.3,
                    // deeper red than a giant, and so swollen and restless that it is not even round
                    Surface = SkySurface.Cells, LimbDarkening = 0.82, Heat = 0.10, SurfaceTurn = 0.0008, Lumpy = 0.05,
                    TintG = 0.70, TintB = 0.62, Burns = 9 };
                // wrapped in dust: a lumpy drifting halo, no sharp rays
                case "dust": return new GlowStyle { Reach = 3.0, Streamers = 3, Uneven = 0.9, Flow = 0.015, Twist = 0.03, Breathe = 0.03, BreathePeriod = 19,
                    Rays = 0.0, Wisps = 0.8, Spikes = 0, SpikeLength = 0, Streak = 0.35, Ghosts = 2, Ring = 0.5, Glow = 0.8,
                    Bloom = 0.45, Surface = SkySurface.Cells, LimbDarkening = 0.95, Heat = 0, SurfaceTurn = 0.0015, Lumpy = 0.012, TintR = 0.74, TintG = 0.62, TintB = 0.6, Burns = 14,
                    Veil = -0.7, VeilReach = 0.6, VeilGrain = 2.6, VeilSpeed = 0.010 };
                // The magnetar: throws a ring with every flash of its 3.76 s spin. Its field and beams keep that time; the gas so far
                // out drifts round slowly, or it would flicker.
                case "magnetar": return new GlowStyle { Bloom = 1.0, Wind = 0.90, WindReach = 140, WindSpeed = 22, WindWinding = 0.09, WindCount = 152, WindStreams = 2,
                    Reach = 60, Streamers = 5, Uneven = 0.65, Flow = 0.8, SurfaceTurn = -0.012, Heat = 0.65, Twist = 0.18, Breathe = 0.12, BreathePeriod = 3.76,
                    Rays = 0.30, Wisps = 0.08, Shells = 2, ShellPeriod = 3.76, Spikes = 4, SpikeLength = 0.6, Streak = 1.4, Ghosts = 5, Ring = 0.6,
                    Burns = 9 };
                // a white dwarf: a small tight crown round a white-hot face that slow waves run over
                case "dwarf": return new GlowStyle { Bloom = 1.4, Boil = 0.14, Wind = 0.30, WindReach = 8, WindSpeed = 1.8, WindWinding = 0.20, WindCount = 60,
                    Reach = 2.1, Streamers = 22, Uneven = 0.4, Flow = 0.30, Twist = 0.0, Breathe = 0.02, BreathePeriod = 2.2,
                    Rays = 0.42, Wisps = 0.12, Spikes = 6, SpikeLength = 0.7, Streak = 0.6, Ghosts = 4, Ring = 0.6,
                    Surface = SkySurface.Smooth, LimbDarkening = 0.25, Heat = 0.46, SurfaceTurn = 0.05, TintR = 0.82, TintG = 0.92, Waves = 0.24 };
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
                // which way it turns is its own
                s.Spin *= (Roll(seed, 3) < 0.5 ? -1 : 1) * (0.7 + 0.6 * Roll(seed, 4));
                s.Flow *= 0.8 + 0.4 * Roll(seed, 6);
                s.BreathePeriod *= 0.8 + 0.4 * Roll(seed, 7);
            }
            // The outer edge of a corona lags behind the star's turning, as one looks down on its north (see SkyCorona.Lag); a black hole's
            // lamps turn by themselves. (It is added to where the picture is read, so the picture itself is laid the other way.)
            if (kind == "hole" ? s.Spin > 0 : s.SurfaceTurn < 0) s.Twist = -s.Twist;
            s.SpikeAngle = Roll(seed, 8) * Math.PI;
            s.SpikeLength *= 0.85 + 0.3 * Roll(seed, 9);
            s.Streak *= 0.85 + 0.3 * Roll(seed, 10);
            // its own wind: wound the way the star turns. A face goes backwards about its pole, as the game's bodies do
            // (SkySurface.Direction); the magnetar's field goes forwards (SkyActivity.Magnet).
            s.Wind *= 0.85 + 0.3 * Roll(seed, 11);
            s.WindSpeed *= 0.8 + 0.4 * Roll(seed, 12);
            s.WindWinding *= (kind == "magnetar" ? 1 : -1) * (0.8 + 0.4 * Roll(seed, 13));
            if (kind != "magnetar") s.WindStreams = 3 + (int)(3 * Roll(seed, 14));
            s.FlareRest *= 0.8 + 0.4 * Roll(seed, 15);
            s.Mix = SkyEruptions.Leanings(Known(kind) ? kind : "blue");
            StarBuild build = StarBuild.Of(bodyName);
            if (build != null)
            {
                s.Flat = build.Flat;
                s.Poles = StarBuild.Poles(build.Flat);
                s.GasRing = build.Ring;
                s.Pull = build.Pull;
                s.PulledBy = build.PulledBy;
            }
            Face(s, seed);
            return s;
        }

        // Its own face. Rolls of their own, so that nothing rolled before them moves.
        static void Face(GlowStyle s, int seed)
        {
            s.Grain = 0.7 + 0.75 * Roll(seed, 40);
            s.Lanes = 0.6 + 0.9 * Roll(seed, 41);
            s.Blotch = 0.6 + 0.9 * Roll(seed, 42);
            s.Stretch = 0.9 * (Roll(seed, 43) - 0.5);
            bool belted = Roll(seed, 44) < 0.7;
            s.Belt = belted ? 0.15 + 0.45 * Roll(seed, 45) : 0;
            s.BeltLight = belted ? 0.06 + 0.19 * Roll(seed, 46) : 0;
            s.Cap = 0.4 * (Roll(seed, 47) - 0.5);
            s.Patchy = 0.6 * Roll(seed, 48);
            s.Shear = 0.08 + 0.24 * Roll(seed, 49);
            s.SpotHabit = Math.Min(3, (int)(4 * Roll(seed, 50)));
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
        static Rgba With(Rgba c, double alpha) { c.a = (float)Math.Max(0, Math.Min(1, alpha)); return c; }

        // thin gas far from the star shows its colour more strongly than the glare close in
        static Rgba Deep(Rgba c) { return new Rgba(c.r * c.r, c.g * c.g, c.b * c.b, c.a); }

        // how bright and long the tongue of a black hole's lamp at "turn" (0..1 round it) is: it travels round and changes shape
        static double Streamer(GlowStyle s, double turn, double seconds)
        {
            double n = SkyNoise.Loop(s.Seed % 97 + seconds * 0.07, Frac(turn + s.Spin * seconds), s.Streamers, 2);
            return SkyShapes.Smooth(0.28, 0.74, n);
        }

        // and of the one that stands over a place on a star (see Ground), which carries it round
        public static double Streamer(GlowStyle s, Vec3d on, double seconds)
        {
            return SkyShapes.Smooth(0.28, 0.74, SkyNoise.Ball(on, s.Streamers, s.Seed % 97, seconds * 0.07, 2));
        }

        // A star's own axes, which go round with its face. All that stands on a star is laid out by these, as in its shader (onStar
        // there): laid out by the angle on the screen, it came along with the camera while the face turned under it.
        public struct Ground
        {
            public readonly Vec3d Pole, East, Front;
            readonly double cos, sin;

            public Ground(Vec3d pole, GlowStyle s, double seconds)
            {
                Pole = pole.Normalized;
                SkySurface.Frame(Pole, out East, out Front);
                double turned = 2 * Math.PI * (seconds * s.SurfaceTurn % 1.0);
                cos = Math.Cos(turned);
                sin = Math.Sin(turned);
            }

            // where on the star a direction from its middle is: east, pole, front
            public Vec3d Place(Vec3d direction)
            {
                double x = Vec3d.Dot(direction, East), z = Vec3d.Dot(direction, Front);
                return new Vec3d(x * cos - z * sin, Vec3d.Dot(direction, Pole), x * sin + z * cos);
            }

            // and the direction of a place
            public Vec3d Direction(double latitude, double longitude)
            {
                double c = Math.Cos(latitude), x = Math.Sin(longitude) * c, z = Math.Cos(longitude) * c;
                return East * (x * cos + z * sin) + Pole * Math.Sin(latitude) + Front * (z * cos - x * sin);
            }
        }

        // the restless brightness of very hot gas: 0.4 .. 1
        public static double Flicker(int seed, double seconds)
        {
            double slow = SkyNoise.Value(seconds * 1.7, seed % 101 + 0.5), fast = SkyNoise.Value(seconds * 6.3, seed % 89 + 7.5);
            return 0.4 + 0.42 * slow + 0.18 * fast;
        }

        // The whole corona round a body "radius" metres across at "centre" (metres from the camera), facing it.
        // rays, wisps: the two skins; soft: the prominences on its edge (a soft dot, whose middle row is a line with soft sides). skins false:
        // the star shader has drawn the glow itself, so only the shells and prominences are wanted. pole: the axis the star turns on.
        public static void Draw(ISkyMesh rays, ISkyMesh wisps, ISkyMesh soft, Vec3d centre, Vec3d right, Vec3d up, Vec3d pole, double radius,
                                GlowStyle s, Rgba colour, double seconds, float strength, bool skins = true)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            Ground ground = new Ground(pole, s, seconds);
            double breathe = Breath(s, seconds), lag = Lag(s, pole, centre);
            if (skins && s.Rays > 0)
                Skin(rays, centre, right, up, ground, radius, s, colour, seconds, (float)(strength * s.Rays), breathe, 3, 1.0, 1.0, lag);
            if (skins && s.Wisps > 0)
            {
                // stretched with the reach so each cloud is taller than wide, and still leaves at the same speed
                double outwards = 0.5 * (s.Reach - 1) / (s.Reach + 1);
                Skin(wisps, centre, right, up, ground, radius, s, colour, seconds + 41, (float)(strength * s.Wisps), 2 - breathe, 2, outwards,
                     0.4 * outwards, 1.8 * lag);
            }
            if (s.Shells > 0) Shells(wisps, centre, right, up, ground, radius, s, colour, seconds, strength);
            // only the shader draws the bulge of one that spins fast: without it the ball they stand on is round
            if (s.Loops > 0) Loops(soft, centre, ground, radius, skins ? 0 : s.Flat, s, colour, seconds, strength);
        }

        // how far out its breath has a star's corona at a moment, about 1
        public static double Breath(GlowStyle s, double seconds)
        {
            return 1 + s.Breathe * Math.Sin(2 * Math.PI * Frac(seconds / s.BreathePeriod + (s.Seed % 17) / 17.0));
        }

        // How far round the corona lags at its outer edge, in turns on the screen, as the camera sees it: all of its twist to one looking down
        // on the star's north, the other way round from its south, where the star turns the other way, and none from over its equator. It
        // changes over near there: spread evenly from pole to pole, a Wolf-Rayet star had lost its spiral from most places one looks from.
        // toward: from the camera to the star.
        public static double Lag(GlowStyle s, Vec3d pole, Vec3d toward)
        {
            double down = -Vec3d.Dot(pole.Normalized, toward.Normalized);
            return s.Twist * down * Math.Sqrt((1 + 0.12) / (down * down + 0.12));
        }

        static Vec3d Round(Vec3d right, Vec3d up, double turn)
        {
            return right * Math.Cos(2 * Math.PI * turn) + up * Math.Sin(2 * Math.PI * turn);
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

        // One ring-shaped sheet from the limb to the reach, its texture sliding outwards: long tongues, each over a place on the
        // star's edge, through which fine rays stream that keep to the screen. twist: turns from its inner edge to its outer.
        static void Skin(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, Ground ground, double radius, GlowStyle s, Rgba colour,
                         double seconds, float strength, double breathe, int tiles, double outwardTiles, double flow, double twist)
        {
            double slideOut = Frac(s.Flow * flow * seconds);
            // the edge one sees from close by is not the star's middle circle but one nearer
            double low = Math.Min(0.999, radius / centre.Length), wide = Math.Sqrt(1 - low * low);
            Vec3d nearer = centre.Normalized * -low;
            int rows = Shares.Length, first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double turn = (double)a / Around;
                Vec3d direction = right * Cos[a] + up * Sin[a];
                double longest = Streamer(s, ground.Place(Round(right, up, turn + twist) * wide + nearer), seconds);
                double reach = (s.Reach - 1) * breathe * (1 - s.Uneven * 0.8 * (1 - longest));
                for (int r = 0; r < rows; r++)
                {
                    double share = Shares[r];
                    Vec3d stands = Round(right, up, turn + twist * share) * wide + nearer;
                    double bright = 0.45 + 0.55 * Streamer(s, ground.Place(stands), seconds);
                    double near = 1 - share;
                    Rgba c = Rgba.Lerp(Rgba.Lerp(colour, Deep(colour), (float)(1.6 * share)), White, (float)(0.55 * near * near * near));
                    bool faced = s.Surface != SkySurface.None;
                    double profile = faced && r == 0 ? 0.1 : faced && r == 1 ? 0.55 : Fade[r];
                    c.a = (float)Math.Max(0, Math.Min(1, strength * profile * bright));
                    Vec3d p = centre + direction * (radius * ((faced ? 1.0 : Limb) + Math.Max(0, reach) * share));
                    int index = mesh.Add(p, (float)((turn + twist * share) * tiles), (float)(share * outwardTiles - slideOut), c);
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
        static void Shells(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, Ground ground, double radius, GlowStyle s, Rgba colour,
                           double seconds, float strength)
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
                    double wobble = 1, patch = 1;
                    Vec3d direction = right * Cos[a % Around] + up * Sin[a % Around];
                    if (gas)
                    {
                        Vec3d on = ground.Place(direction);
                        wobble = 1 + 0.30 * (SkyNoise.Ball(on, 5, s.Seed % 53 + k * 7.3, phase * 1.5, 2) - 0.5);
                        patch = 0.05 + 0.95 * SkyShapes.Smooth(0.34, 0.70, SkyNoise.Ball(on, 7, s.Seed % 41 + k * 3.1, phase * 2.0, 2));
                    }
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

        // the upright plane a prominence stands in: Up is its place on the star, Along the way it runs over the ground
        struct Rim
        {
            public Vec3d Centre, Along, Up;
            public double Size;
            public Vec3d Across { get { return Vec3d.Cross(Along, Up).Normalized; } }
            public Vec3d At(double angle, double r) { return Centre + (Along * Math.Sin(angle) + Up * Math.Cos(angle)) * (Size * r); }
            // How much of it is seen there: none behind the star, and none over its face, where it read as a scratch. And from close to
            // the star, less and less of what comes near the camera: it would lie across the whole view.
            public double Shows(Vec3d at) { return SkyWind.Shows(at, Centre, Size, 0, 0.95) * SkyShapes.Smooth(0.2, 1.5, at.Length / Size); }
        }

        // One prominence of the moment. Seed: its own; Span: how much of the star it takes (radians); Height: in radii;
        // Side: which way it leans; Age: seconds since it rose.
        struct Prominence
        {
            public int Seed;
            public double Span, Height, Side, Age, Light;
            public Rgba Cool, Hot;
        }

        // Prominences: gas that rises at the star's edge, hangs there and sinks, the next time somewhere else and in another
        // shape. Even hoops of light would read as wire fixed to the star.
        // They stand on the star and go round with it: hung on the edge as the camera sees it, they came along with the camera.
        // So there are more of them than show at the edge at a time. flat: how much wider the star is drawn at its waist.
        static void Loops(ISkyMesh soft, Vec3d centre, Ground ground, double radius, double flat, GlowStyle s, Rgba colour, double seconds,
                          float strength)
        {
            Rim rim = new Rim { Centre = centre };
            Prominence p = new Prominence();
            p.Cool = Rgba.Lerp(colour, new Rgba(1f, 0.30f, 0.24f, 1f), 0.65f);
            p.Hot = Rgba.Lerp(p.Cool, White, 0.3f);
            for (int l = 0; l < s.Loops * 5 / 2; l++)
            {
                double period = 22 + 26 * SkyNoise.Hash(s.Seed, 20 + l), life = seconds / period + SkyNoise.Hash(s.Seed, 40 + l);
                int cycle = (int)Math.Floor(life);
                double phase = life - cycle, swell = Math.Max(0, Math.Sin(Math.PI * phase));
                p.Light = strength * Math.Pow(swell, 0.7);
                if (!(p.Light > 1.0 / 255)) continue;
                p.Seed = s.Seed + l * 211 + cycle * 17;
                p.Age = phase * period;
                double latitude = Math.Asin(1.9 * (SkyNoise.Hash(s.Seed + l * 131, cycle) - 0.5));
                rim.Up = ground.Direction(latitude, 2 * Math.PI * SkyNoise.Hash(s.Seed + l * 311, cycle));
                rim.Size = radius * (1 + flat * Math.Cos(latitude) * Math.Cos(latitude));
                // the most of them run north and south, more or less: those at the edge are then seen from the side
                double lean = 1.2 * (SkyNoise.Hash(s.Seed + l * 419, cycle) - 0.5);
                Vec3d east = Vec3d.Cross(rim.Up, ground.Pole).Normalized;
                rim.Along = Vec3d.Cross(east, rim.Up).Normalized * Math.Cos(lean) + east * Math.Sin(lean);
                p.Span = 0.16 + 0.30 * SkyNoise.Hash(s.Seed + l * 977, cycle);
                p.Height = s.LoopHeight * (0.35 + 0.65 * SkyNoise.Hash(s.Seed + l * 53, cycle)) * (0.35 + 0.65 * Math.Sqrt(swell));
                p.Side = SkyNoise.Hash(p.Seed, 60) < 0.5 ? -1 : 1;
                double kind = SkyNoise.Hash(p.Seed, 59);
                if (kind < 0.45) Arch(soft, rim, radius, p);
                else if (kind < 0.80) Wall(soft, rim, radius, p);
                else Pillar(soft, rim, radius, p);
            }
        }

        // Whether anything can be seen of the gas laid out. Two in three prominences stand over the face or behind the star at a
        // time: their threads are the most of the work, and would all be dark.
        static bool Seen(int points, double light)
        {
            for (int i = 0; i < points; i++)
                if (SkyGas.Light[i] * light > 1.0 / 255) return true;
            return false;
        }

        // a round arch, thick over its top and thin at its feet, with gas running down both its legs
        static void Arch(ISkyMesh soft, Rim rim, double radius, Prominence p)
        {
            const int Points = 30;
            double tall = Math.Min(p.Height, 0.80 * p.Span);
            SkyGas.Lay(Points, rim.Centre, rim.Size, rim.Up, rim.Along, rim.Across, new SkyGas.Arch
            {
                Feet = 0.5 * p.Span, Tall = tall, Bulb = 0.16 * tall, Skew = 0.45 * (SkyNoise.Hash(p.Seed, 64) - 0.5), Turn = 0.4 * (SkyNoise.Hash(p.Seed, 65) - 0.5),
                Lean = 0.35 * (SkyNoise.Hash(p.Seed, 66) - 0.5), Sway = 0.045, Age = p.Age, Seed = p.Seed
            });
            for (int i = 0; i < Points; i++)
            {
                double q = (double)i / (Points - 1), arch = Math.Pow(Math.Sin(Math.PI * q), 0.8);
                SkyGas.Wide[i] = radius * (0.008 + 0.20 * tall * arch) * (1 + 0.20 * Math.Sin(5 * q + p.Seed % 41));
                SkyGas.Light[i] = SkyShapes.Smooth(0, 0.08, Math.Min(q, 1 - q)) * rim.Shows(SkyGas.At[i]);
            }
            if (!Seen(Points, p.Light)) return;
            SkyGas.Across(Points, rim.Across);
            SkyGas.Weave(soft, Points, p.Cool, p.Hot, p.Light * 0.52, new SkyGas.Make
            {
                Strands = 3, Threads = 9, Seed = p.Seed, Twist = 0.7, Phase = 0.05 * p.Age, Flow = 0.25 * p.Age, Drains = true, Broad = 0.04
            });
        }

        // a low wall of fine upright threads in soft veils, uneven along its top like a hedge
        static void Wall(ISkyMesh soft, Rim rim, double radius, Prominence p)
        {
            const int Parts = 6, Each = 4, Points = 9;
            // seen from its end all its threads lie one behind the other
            double open = 0.25 + 0.75 * Vec3d.Cross(rim.Along, rim.At(0, 1).Normalized).Length;
            for (int k = 0; k < Parts * (1 + Each); k++)
            {
                bool veil = k < Parts;
                double own = SkyNoise.Hash(p.Seed, 70 + (veil ? k : (k - Parts) / Each)), more = SkyNoise.Hash(p.Seed, 120 + k);
                double share = (veil ? (k + 0.5) / Parts : (k - Parts + 0.8 * SkyNoise.Hash(p.Seed, 90 + k)) / (Parts * Each)) - 0.5;
                double tall = p.Height * (0.45 + 0.55 * own) * (veil ? 1 : 0.6 + 0.6 * more) * (1 - 1.7 * share * share);
                double lean = p.Side * (0.10 + 0.25 * own + (veil ? 0 : 0.12 * more)) * p.Height;
                double half = radius * (veil ? p.Span * (0.16 + 0.06 * own) : 0.006 + 0.010 * more);
                for (int i = 0; i < Points; i++)
                {
                    double q = (double)i / (Points - 1), sway = 0.015 * Math.Sin(p.Age * 0.35 + share * 8 + 3 * q) * q;
                    Vec3d at = rim.At(share * p.Span * 1.5 + lean * q * q + sway, 0.990 + tall * q);
                    double light = p.Light * open * (veil ? 0.30 : 0.42) * rim.Shows(at);
                    if (light > 0) light *= (0.35 + 0.9 * SkyNoise.Value(q * 2.5 - p.Age * 0.15, k * 3.3 + p.Seed % 29)) * SkyShapes.Smooth(0, 0.25, q) * Math.Pow(1 - q, 0.8);
                    Rgba tone = Rgba.Lerp(p.Cool, p.Hot, (float)((veil ? 0.3 : 0.7) * own * (1 - q)));
                    SkyGas.Line(i, at, half * (veil ? 1 - 0.25 * q : 1), 0.08, With(tone, light));
                }
                SkyWind.Ribbon(soft, Points, true);
            }
        }

        // a slender trunk that leans over, widens and frays out into nothing
        static void Pillar(ISkyMesh soft, Rim rim, double radius, Prominence p)
        {
            const int Points = 22;
            for (int i = 0; i < Points; i++)
            {
                double q = (double)i / (Points - 1), over = p.Side * p.Height * (0.15 * q + 1.1 * q * q), sway = 0.012 * Math.Sin(5 * q + p.Age * 0.2) * q;
                SkyGas.At[i] = rim.At(over + sway, 0.990 + p.Height * 1.25 * q * (1 - 0.30 * q));
                SkyGas.Wide[i] = radius * (0.012 + 0.24 * p.Height * Math.Pow(q, 1.1));
                SkyGas.Light[i] = SkyShapes.Smooth(0, 0.14, q) * (1 - q) * rim.Shows(SkyGas.At[i]);
            }
            if (!Seen(Points, p.Light)) return;
            SkyGas.Across(Points, rim.Across);
            SkyGas.Weave(soft, Points, p.Cool, p.Hot, p.Light * 0.9, new SkyGas.Make
            {
                Strands = 3, Threads = 10, Seed = p.Seed, Twist = 0.25, Phase = 0.05 * p.Age, Flow = 0.35 * p.Age, Fray = 1, Broad = 0.04
            });
        }

        // a black hole's lamps: their size and height over the disk in horizon radii, and how far their gas reaches in sizes
        public const double LampRadii = 1.0, LampReach = 2.4, LampHeightRadii = 7;
        static readonly double[] KnotShares = { 0, 0.14, 0.30, 0.48, 0.70, 1 };
        static readonly double[] KnotFade = { 0, 0.55, 1, 0.65, 0.28, 0 };

        // Which of the two its lens flare comes from: 1 the one its axis points to, -1 the other, by how that axis lies along the
        // line of sight to the hole. Seen from about its equator neither is nearer, and the flare crosses over between them.
        public static double LampSide(double along) { return 1 - 2 * SkyShapes.Smooth(-0.05, 0.05, along); }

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
