using System;

// The alpha shapes of the sky's small textures, as plain functions of (u, v) in 0..1. No engine types, so the
// tests can check them and the preview tool can draw with the same shapes the game does.
namespace PhoenixSky
{
    public static class SkyNoise
    {
        public static double Hash(int x, int y)
        {
            unchecked
            {
                return Mixed((uint)x * 374761393u + (uint)y * 668265263u + 1013904223u);
            }
        }

        // smooth value noise, 0..1
        public static double Value(double x, double y)
        {
            // (this runs some ten thousand times a picture: Math.Floor takes longer than all the rest of a line here, and the four corners share most of Hash)
            int ix = (int)x, iy = (int)y;
            if (ix > x) ix--;
            if (iy > y) iy--;
            double fx = x - ix, fy = y - iy;
            double u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            unchecked
            {
                uint h = (uint)ix * 374761393u + (uint)iy * 668265263u + 1013904223u;
                double a = Mixed(h), b = Mixed(h + 374761393u), c = Mixed(h + 668265263u), d = Mixed(h + 374761393u + 668265263u);
                return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
            }
        }

        static double Mixed(uint h)
        {
            unchecked
            {
                h = (h ^ (h >> 13)) * 1274126177u;
                return (int)((h ^ (h >> 16)) & 0xFFFFFF) * (1.0 / 0x1000000);
            }
        }

        // the same in space: what lies on a star is told by where on the ball it is, and so has no seam anywhere
        public static double Value(double x, double y, double z)
        {
            int layer = (int)Math.Floor(z);
            double f = z - layer, w = f * f * (3 - 2 * f), near = Value(x + 37.0 * layer, y + 113.0 * layer);
            return near + (Value(x + 37.0 * (layer + 1), y + 113.0 * (layer + 1)) - near) * w;
        }

        // Fractal noise over a ball, 0..1. on: the place, as a direction; cells: about how many there are in one turn round it
        // at the coarsest; salt: another pattern; change: how far it has moved on. It melts into the next pattern where it is, at an
        // even pace and as strong all the while: added to one of the three directions, time made all of it creep that way over the star.
        public static double Ball(Vec3d on, double cells, double salt, double change, int octaves)
        {
            double sum = 0, amp = 1, norm = 0, fine = cells / (2 * Math.PI);
            for (int i = 0; i < octaves; i++)
            {
                double which = Math.Floor(change), melted = (change - which) * Math.PI / 2;
                double x = on.x * fine + salt, y = on.y * fine + 17.3 * which, z = on.z * fine + salt * 1.7;
                double n = 0.5 + (Value(x, y, z) - 0.5) * Math.Cos(melted) + (Value(x, y + 17.3, z) - 0.5) * Math.Sin(melted);
                sum += amp * Math.Max(0, Math.Min(1, n));
                norm += amp;
                amp *= 0.55;
                fine *= 2;
                change = change * 2 + 17.3;
            }
            return sum / norm;
        }

        // value noise that repeats every "period" cells in y, for textures that tile along a jet
        static double Tiled(double x, double y, int period)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            double u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            int y0 = ((iy % period) + period) % period, y1 = (y0 + 1) % period;
            double a = Hash(ix, y0), b = Hash(ix + 1, y0), c = Hash(ix, y1), d = Hash(ix + 1, y1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        // value noise that repeats every px cells across and py cells down
        static double Wrapped(double x, double y, int px, int py, int salt)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            double u = fx * fx * (3 - 2 * fx), v = fy * fy * (3 - 2 * fy);
            int x0 = ((ix % px) + px) % px, x1 = (x0 + 1) % px, y0 = ((iy % py) + py) % py, y1 = (y0 + 1) % py;
            double a = Hash(x0 + salt, y0), b = Hash(x1 + salt, y0), c = Hash(x0 + salt, y1), d = Hash(x1 + salt, y1);
            return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
        }

        // fractal noise over one turn of u and of v (0..1 each) that meets itself both ways
        public static double Torus(double u, double v, int cellsU, int cellsV, int octaves)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Wrapped(u * cellsU, v * cellsV, cellsU, cellsV, 31 * i);
                norm += amp;
                amp *= 0.55;
                cellsU *= 2;
                cellsV *= 2;
            }
            return sum / norm;
        }

        // fractal noise over x and one turn of v (0..1), with "cells" cells per turn at the coarsest; v = 0 meets v = 1
        public static double Loop(double x, double v, int cells, int octaves)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Tiled(x, v * cells, cells);
                norm += amp;
                amp *= 0.55;
                x = x * 2 + 17.3;
                cells *= 2;
            }
            return sum / norm;
        }

        // The same as Loop(x, v, cells, 2) for many places round (v from 0 to 1) with one and the same x, in far less time: Rows once, which fills 3 * cells
        // numbers from "at" on, then Round for each v.
        internal static void Rows(double x, int cells, double[] rows, int at)
        {
            for (int octave = 0; octave < 2; octave++)
            {
                int ix = (int)Math.Floor(x);
                double fx = x - ix, u = fx * fx * (3 - 2 * fx);
                for (int y = 0; y < cells; y++) { double a = Hash(ix, y); rows[at++] = a + (Hash(ix + 1, y) - a) * u; }
                x = x * 2 + 17.3;
                cells *= 2;
            }
        }

        internal static double Round(double[] rows, int at, double v, int cells)
        {
            double fine = Between(rows, at + cells, v * cells * 2, cells * 2);
            return (Between(rows, at, v * cells, cells) + 0.55 * fine) / 1.55;
        }

        static double Between(double[] rows, int at, double y, int cells)
        {
            int iy = (int)y;
            double fy = y - iy, one = rows[at + iy % cells];
            return one + (rows[at + (iy + 1) % cells] - one) * (fy * fy * (3 - 2 * fy));
        }

        public static double Fbm(double x, double y, int octaves)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int i = 0; i < octaves; i++)
            {
                sum += amp * Value(x, y);
                norm += amp;
                amp *= 0.5;
                x *= 2.03; y *= 2.03;
            }
            return sum / norm;
        }
    }

    public static class SkyTextures
    {
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        static double Smooth(double a, double b, double x)
        {
            double t = Clamp01((x - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        // round soft glow
        public static float Glow(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r2 = x * x + y * y;
            return (float)(r2 >= 1 ? 0 : Math.Exp(-r2 * 4.5) - Math.Exp(-4.5));
        }

        // A star as the eye or a lens sees it: a hard bright centre, a soft body, and long diffraction spikes
        // along both axes with short faint ones between. Edges fade so the square never shows.
        public static float Star(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r2 = x * x + y * y;
            double ax = Math.Abs(x), ay = Math.Abs(y);
            double core = Math.Exp(-r2 * 260);
            double body = Math.Exp(-r2 * 30) * 0.5;
            double along = Math.Pow(Math.Max(0, 1 - ax), 1.7), across = Math.Pow(Math.Max(0, 1 - ay), 1.7);
            double cross = (Math.Exp(-ay * 85) * along + Math.Exp(-ax * 85) * across) * 0.85;
            double dx = (x + y) * 0.7071, dy = (x - y) * 0.7071;
            double diagonal = (Math.Exp(-Math.Abs(dy) * 110) * Math.Pow(Math.Max(0, 1 - Math.Abs(dx)), 3.4)
                             + Math.Exp(-Math.Abs(dx) * 110) * Math.Pow(Math.Max(0, 1 - Math.Abs(dy)), 3.4)) * 0.28;
            double edge = 1 - Smooth(0.8, 1.0, Math.Max(ax, ay));
            return (float)(Clamp01(core + body + cross + diagonal) * edge);
        }

        // thin bright threads where noise crosses its middle value
        static double Ridge(double n, double sharpness)
        {
            return Math.Pow(Math.Max(0, 1 - Math.Abs(2 * n - 1) * 1.6), sharpness);
        }

        // where, how bright and how long the knots on the spine are: uneven on purpose
        static readonly double[,] KnotsAlong = { { 0.11, 1.00, 0.030 }, { 0.29, 0.45, 0.018 }, { 0.47, 0.80, 0.045 }, { 0.83, 0.65, 0.024 } };

        // A jet's spine, across (u) and along (v, which tiles): a hot core inside a body of filaments that run with the
        // flow, bow-shaped knots where faster gas rams slower, and one thread wound round it along the magnetic field.
        public static float Beam(float u, float v)
        {
            double x = u * 2 - 1, ax = Math.Abs(x);
            if (ax >= 0.98) return 0;
            double core = Math.Exp(-x * x * 34), body = Math.Exp(-x * x * 6.5);
            double warp = SkyNoise.Loop(x * 2 + 11, v, 4, 3) - 0.5;             // the filaments wander as they go
            double fine = Ridge(SkyNoise.Loop((x + 0.45 * warp) * 6 + 40, v, 5, 4), 3);
            double churn = SkyNoise.Loop(x * 3 + 71, v, 6, 3);

            double knots = 0;
            for (int k = 0; k < KnotsAlong.GetLength(0); k++)
            {
                double d = v - KnotsAlong[k, 0] + 0.07 * x * x;                 // bowed: the middle leads
                d -= Math.Round(d);
                double length = KnotsAlong[k, 2] * (d > 0 ? 0.55 : 1.6);        // sharp front, trailing wake
                knots += KnotsAlong[k, 1] * Math.Exp(-(d * d) / (length * length));
            }
            knots *= Math.Exp(-x * x * 9);

            double wound = x - 0.38 * Math.Sin(2 * Math.PI * 2 * v + 5 * warp);
            double helix = Math.Exp(-wound * wound * 150) * Math.Max(0, SkyNoise.Loop(61, v, 7, 2) * 2 - 0.6);

            double a = body * (0.14 + 0.62 * fine + 0.22 * churn) + core * (0.28 + 0.50 * churn) + 0.62 * knots + 0.28 * helix * body;
            return (float)Clamp01(a * (1 - Smooth(0.7, 0.98, ax)));
        }

        // The jet's outer sheath: brightest towards both walls (seen through, a hollow tube shines most at its edges),
        // full of wisps twisted round it, with a ragged outline. v tiles.
        public static float Sheath(float u, float v)
        {
            double s = u * 2 - 1, x = Math.Abs(s);
            if (x >= 0.985) return 0;
            double wall = Math.Exp(-(x - 0.64) * (x - 0.64) / 0.050);
            double ragged = SkyNoise.Loop(s * 2 + 5, v, 6, 3);
            double across = (0.34 + 0.66 * wall) * (1 - Smooth(0.68 + 0.2 * Math.Max(0, ragged - 0.35), 0.985, x));
            double warp = SkyNoise.Loop(s * 1.5 + 31, v, 3, 3) - 0.5;
            // two families of wisps leaning opposite ways, as threads wound round a tube look from the side
            double one = Ridge(SkyNoise.Loop((s + 0.5 * warp) * 3.5 + 90, v + 0.17 * s + 0.12 * warp, 4, 4), 2);
            double two = Ridge(SkyNoise.Loop((s - 0.5 * warp) * 5 + 130, v - 0.23 * s, 6, 3), 3);
            double clumps = SkyNoise.Loop(s * 1.2 + 151, v, 3, 2);
            double detail = 0.55 + 0.34 * one + 0.20 * two + 0.30 * Math.Max(0, clumps - 0.3);
            return (float)Clamp01(across * Math.Min(1.15, detail));
        }

        // One puff of a radio lobe: a lumpy, filled cloud of hot gas, brightest within, its edge torn and uneven, with a
        // few strands through it. A lobe is a few dozen of these lying over one another (SkyShapes.Lobe): a shell round
        // each, as the lobe's one picture once had, would make that a heap of rings.
        public static float JetLobe(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 1) return 0;
            double wx = x + 0.45 * (SkyNoise.Fbm(x * 2.0 + 19, y * 2.0 + 3, 3) - 0.5);
            double wy = y + 0.45 * (SkyNoise.Fbm(x * 2.0 + 7, y * 2.0 + 41, 3) - 0.5);
            double wr = Math.Sqrt(wx * wx + wy * wy) / 0.9;
            double lumps = SkyNoise.Fbm(wx * 3.2 + 83, wy * 3.2 + 61, 4);
            double strands = Ridge(SkyNoise.Fbm(wx * 5 + 53, wy * 5 + 29, 3), 2);
            double body = Math.Pow(Math.Max(0, 1 - wr), 1.15) * (0.2 + 1.25 * lumps + 0.25 * strands);
            return (float)Clamp01(body * (1 - Smooth(0.8, 0.99, r)));
        }

        // A corona's streamers: u runs round the star, v outwards, and both repeat. Long along v, narrow across.
        public static float Rays(float u, float v)
        {
            double warp = SkyNoise.Torus(u, v, 4, 3, 2) - 0.5;
            double broad = SkyNoise.Torus(u + 0.04 * warp, v, 14, 2, 3);
            double fine = Ridge(SkyNoise.Torus(u + 0.02 * warp + 0.31, v + 0.17, 40, 3, 3), 2);
            double clump = SkyNoise.Torus(u + 0.57, v + 0.4, 8, 5, 2);
            return (float)Clamp01(0.08 + 0.85 * Smooth(0.34, 0.78, broad) + 0.34 * fine + 0.3 * (clump - 0.5));
        }

        // Billowing gas for winds, plumes and dust: it repeats both ways too.
        public static float Wisp(float u, float v)
        {
            double a = SkyNoise.Torus(u, v, 3, 3, 3) - 0.5, b = SkyNoise.Torus(u + 0.5, v + 0.5, 3, 3, 3) - 0.5;
            double cloud = SkyNoise.Torus(u + 0.22 * a, v + 0.22 * b, 6, 5, 4);
            double thread = Ridge(SkyNoise.Torus(u + 0.2 * b, v + 0.2 * a, 9, 7, 3), 3);
            return (float)Clamp01(0.85 * Smooth(0.34, 0.76, cloud) + 0.4 * thread);
        }

        // A thin shell of glowing gas, by how squarely the eye looks at it: u is 0 where it is seen straight from behind, 1/2 where
        // it stands quite edge on, and 1 straight from in front; v counts for nothing. The gas is thickest half way through the
        // shell. Near its edge a line of sight runs along inside it, and gathers many times the light it does going straight through.
        // Towards the middle it is thinned further than such a shell would be: it lies over its star's own glow, and that and the
        // little light a real one keeps there made a glass ball of it.
        const double ShellThick = 0.05;         // of its radius
        public static float Shell(float u, float v)
        {
            double facing = Math.Abs(u * 2.0 - 1), deep = facing * facing / (2 * ShellThick);      // how deep the line dips, in thicknesses
            double light = (Gathered(deep, deep) - Gathered(deep, Math.Max(0, deep - 1))) / 0.3465;
            double aslant = 1 - facing;
            return (float)Clamp01(light * (0.06 + 0.94 * aslant * aslant * aslant));
        }
        // the integral of x (1 - x) / sqrt(deep - x), by y = deep - x
        static double Gathered(double deep, double y)
        {
            double root = Math.Sqrt(y);
            return root * (2 * deep * (1 - deep) + y * ((4 * deep - 2) / 3 - 0.4 * y));
        }

        // A band of gas made of fine threads that run along u (which repeats), parting and joining again, broken by thinner
        // places, and fading out at both sides of v.
        public static float Fibre(float u, float v)
        {
            double across = v * 2 - 1;
            double warp = SkyNoise.Torus(u, v * 0.5, 3, 4, 3) - 0.5, sway = SkyNoise.Torus(u + 0.4, v * 0.5 + 0.2, 2, 3, 2) - 0.5;
            double fine = Ridge(SkyNoise.Torus(u + 0.06 * warp, v * 0.5 + 0.09 * sway + 0.04 * warp, 4, 52, 2), 2.0);
            double broad = Ridge(SkyNoise.Torus(u + 0.37, v * 0.5 + 0.21 + 0.10 * sway, 3, 19, 2), 1.5);
            // the thinner places lie aslant, so that no break goes straight across
            double slant = u + 0.35 * v + 0.30 * warp;
            double thin = Smooth(0.22, 0.74, SkyNoise.Torus(slant - Math.Floor(slant), v * 0.5 + 0.12 * sway + 0.4, 6, 9, 4));
            double body = SkyNoise.Torus(u + 0.2 + 0.1 * sway, v * 0.5 + 0.1 * warp + 0.33, 4, 10, 4);
            double side = Math.Max(0, 1 - across * across);
            return (float)Clamp01((0.55 * fine + 0.40 * broad + 0.38 * body) * (0.18 + 0.95 * thin) * Math.Pow(side, 1.3) * 1.1);
        }

        // A ragged cloud: no two of its edges alike, and nothing at the corners.
        public static float Puff(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 1) return 0;
            double a = SkyNoise.Fbm(u * 4 + 3.1, v * 4 + 7.7, 3) - 0.5, b = SkyNoise.Fbm(u * 4 + 11.3, v * 4 + 2.9, 3) - 0.5;
            double cloud = SkyNoise.Fbm(u * 6 + 3 * a, v * 6 + 3 * b, 4);
            double shape = 1 - Smooth(0.0, 0.95, r + 0.9 * a);
            return (float)Clamp01(shape * shape * (0.25 + 0.75 * Smooth(0.25, 0.85, cloud)) * (1 - Smooth(0.7, 1.0, r)));
        }

        // The fine uneven rays a dazzling point throws in the eye and in a lens.
        public static float Burst(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 0.99) return 0;
            double turn = Math.Atan2(y, x) / (2 * Math.PI) + 0.5;
            if (turn >= 1) turn -= 1;
            double fine = Smooth(0.46, 0.84, SkyNoise.Loop(3.3, turn, 90, 2));
            double broad = SkyNoise.Loop(9.1, turn, 17, 2);
            double length = 0.25 + 0.95 * SkyNoise.Loop(5.7, turn, 37, 1);
            double ray = fine * (0.3 + 0.7 * broad) * Math.Pow(Math.Max(0, 1 - r / length), 1.3);
            double heart = 0.55 * Math.Exp(-r * r * 55);
            return (float)Clamp01((ray + heart) * (1 - Smooth(0.8, 0.99, r)));
        }

        // a star among thousands: a firm little core with a faint skirt, so a few pixels read as a point of light
        public static float Point(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 0.96) return 0;
            return (float)Clamp01((1 - Smooth(0.16, 0.5, r)) + 0.35 * (0.96 - r) * (0.96 - r));
        }

        // A giant elliptical galaxy from outside: a bright heart, a long soft envelope grainy with star clouds,
        // faint shells left by old collisions and a few dark lanes of dust across the middle.
        public static float Galaxy(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 0.97) return 0;
            double profile = 0.85 * Math.Exp(-r * r * 38) + 0.55 * Math.Exp(-r * 4.6) * (1 - Smooth(0.6, 0.97, r));
            double grain = SkyNoise.Fbm(x * 21 + 31, y * 21 + 7, 4) - 0.5, clouds = SkyNoise.Fbm(x * 6 + 3, y * 6 + 17, 3) - 0.5;
            double body = profile * (1 + 0.9 * grain + 0.8 * clouds);
            double wander = SkyNoise.Fbm(x * 3 + 11, y * 3 + 5, 3) - 0.5;
            double shells = Math.Pow(Math.Max(0, Math.Sin((r + 0.12 * wander) * 34)), 6) * Smooth(0.3, 0.5, r) * (1 - Smooth(0.65, 0.9, r));
            // arcs, not whole circles: each shell shows only on one side or another
            body += 0.03 * shells * Smooth(0.45, 0.62, SkyNoise.Fbm(x * 2.2 + 41, y * 2.2 + 23, 3));
            double lane = Math.Exp(-Math.Pow((y - 0.16 * x + 0.35 * wander) / 0.030, 2))
                        + 0.7 * Math.Exp(-Math.Pow((y + 0.11 + 0.10 * x - 0.45 * wander) / 0.020, 2));
            body *= 1 - 0.62 * Clamp01(lane) * (1 - Smooth(0.18, 0.55, r));
            return (float)Clamp01(body * (1 - Smooth(0.85, 0.97, r)));
        }

        // ---- in the lens ----

        // one ray of a starburst, or the horizontal streak: pointed at both ends, thin across
        public static float Needle(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1;
            if (Math.Abs(x) >= 1 || Math.Abs(y) >= 1) return 0;
            double across = (Math.Exp(-y * y * 11) - Math.Exp(-11)) / (1 - Math.Exp(-11));
            double along = Math.Pow(1 - Math.Abs(x), 1.6) + 0.4 * Math.Exp(-x * x * 45) * (1 - Math.Abs(x));
            return (float)Clamp01(across * along);
        }

        // the image of a six-bladed aperture: faint inside, brighter towards its rim
        public static float Hex(float u, float v)
        {
            double x = Math.Abs(u * 2 - 1), y = Math.Abs(v * 2 - 1);
            double d = Math.Max(y, 0.866 * x + 0.5 * y) / 0.84;
            if (d >= 1) return 0;
            return (float)Clamp01((0.38 + 0.62 * Smooth(0.6, 0.9, d)) * (1 - Smooth(0.9, 1.0, d)));
        }

        // the round kind of the same
        public static float Disc(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 0.96) return 0;
            return (float)Clamp01((0.32 + 0.68 * Smooth(0.5, 0.82, r)) * (1 - Smooth(0.82, 0.96, r)));
        }

        // a thin circle: three of them, slightly apart and tinted, make the rainbow ring
        public static float RingGhost(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 0.98) return 0;
            return (float)Clamp01(Math.Exp(-(r - 0.8) * (r - 0.8) * 190) * (1 - Smooth(0.92, 0.98, r)));
        }

        public static float Lobe(float u, float v)
        {
            double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
            if (r >= 1) return 0;
            double n = SkyNoise.Value(u * 6 + 3, v * 6 + 11) * 0.65 + SkyNoise.Value(u * 17, v * 17) * 0.35;
            double shell = 0.65 + 0.35 * Math.Exp(-(r - 0.55) * (r - 0.55) * 18);
            return (float)Clamp01(Math.Pow(1 - r, 1.4) * shell * (0.25 + 1.5 * n));
        }
    }
}
