using System;
using System.Collections.Generic;
using System.IO;

// What Crevane has lost: chunks of its crust that hang beside the wound, and the rocks that stream away from it. Only their
// shapes are made here; the plugin places, turns and paints them (SkyShatter.cs, ShatteredWorld.cs). Each just fits into a
// ball of radius 1 round its middle, and what was the ground is up.
namespace PhoenixTex
{
    public static class Pieces
    {
        public const int Islands = 5, Chunks = 4, Rocks = 3, All = Islands + Chunks + Rocks;

        public static int MostFaces(int k) { return k < Islands ? 4200 : k < Islands + Chunks ? 1100 : 150; }

        public static string Name(int k)
        {
            return k < Islands ? "Crevane_Piece" + (k + 1) : k < Islands + Chunks ? "Crevane_Chunk" + (k - Islands + 1) : "Crevane_Rock" + (k - Islands - Chunks + 1);
        }

        static double R(int seed, int k) { return Noise.Unit(k, 57, 21, seed); }
        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static double Ease(double v) { v = Clamp(v); return v * v * (3 - 2 * v); }
        static double Meet(double a, double b, double k) { double h = Math.Max(k - Math.Abs(a - b), 0) / k; return Math.Max(a, b) + h * h * k * 0.25; }

        // A chunk of crust: gently rounded country on top, sides broken along flat faces that draw in below, beds showing in
        // them as ledges, a ragged root, and cracks that run in from the top.
        static double Island(int s, Vec p)
        {
            double wide = Math.Sqrt(p.X * p.X + p.Z * p.Z), rough = Noise.Fbm(p.X * 5, p.Y * 5, p.Z * 5, 4, s + 1);
            double inside, top = p.Y - (0.33 - 0.14 * wide * wide + 0.05 * Noise.Fbm(p.X * 2.3, 0, p.Z * 2.3, 4, s + 2)
                                        + 0.035 * Noise.Craters(p.X + 3, 0.5, p.Z + 3, 2.6, 0.5, s + 3, out inside));
            // beds of uneven thickness, and some stand out further than others
            double below = 0.33 - p.Y, ledge = below * 4.2 + 1.5 * Noise.Fbm(0.3 * p.X, p.Y * 3.1, 0.3 * p.Z, 3, s + 4) + 0.5 * rough;
            ledge = (ledge - Math.Floor(ledge) - 0.5) * (0.020 + 0.05 * Noise.Unit((int)Math.Floor(ledge) + 50, 3, 0, s));
            double sides = -9;
            int faces = 6 + (int)(3 * R(s, 0));
            for (int k = 0; k < faces; k++)
            {
                double a = 2 * Math.PI * (k + 0.7 * R(s, 10 + k)) / faces, down = 0.10 + 0.45 * R(s, 30 + k), flat = Math.Sqrt(1 - down * down);
                double d = Math.Cos(a) * flat * p.X - down * p.Y + Math.Sin(a) * flat * p.Z - (0.46 + 0.30 * R(s, 50 + k));
                sides = Meet(sides, d, 0.03);
            }
            sides += 0.06 * rough + ledge;
            double root = -p.Y - (0.95 - 1.15 * wide * wide - 0.38 * Noise.Ridged(p.X * 3.2, 1.7, p.Z * 3.2, 3, s + 5));
            double f = Meet(Meet(sides, root + 0.05 * rough, 0.10), top, 0.025);
            for (int k = 0; k < 3; k++)
            {
                double a = Math.PI * (k + R(s, 70 + k)) / 3, off = 0.5 * (R(s, 80 + k) - 0.5), tilt = 0.5 * (R(s, 90 + k) - 0.5);
                double away = Math.Abs(Math.Cos(a) * p.X + Math.Sin(a) * p.Z + tilt * p.Y - off + 0.10 * Noise.Fbm(p.X * 3, p.Y * 3, p.Z * 3, 3, s + 6 + k));
                double deep = 0.25 + 0.45 * R(s, 100 + k);              // how far down it reaches, narrowing as it goes
                f = Math.Max(f, (0.030 * Clamp(1 - below / deep) - away) * (below < deep ? 1 : 0) - (below < deep ? 0 : 1));
            }
            return f;
        }

        // a rock broken on all sides
        static double Rock(int s, Vec p)
        {
            double f = -9;
            for (int k = 0; k < 11; k++)
            {
                double y = 1 - 2 * (k + 0.5) / 11, a = k * 2.39996 + 1.1 * R(s, k), flat = Math.Sqrt(1 - y * y);
                f = Math.Max(f, flat * Math.Cos(a) * p.X * (0.8 + 0.5 * R(s, 40)) + y * p.Y + flat * Math.Sin(a) * p.Z - (0.52 + 0.30 * R(s, 20 + k)));
            }
            return f + 0.05 * Noise.Fbm(p.X * 3, p.Y * 3, p.Z * 3, 3, s + 1);
        }

        public static Model Build(int k)
        {
            bool rock = k >= Islands + Chunks, chunk = !rock && k >= Islands;
            int seed = 8800 + (rock ? k - Chunks : chunk ? k + 40 : k) * 131;
            // two of the chunks are plates that came off flat
            double flat = chunk && (k - Islands) % 2 == 1 ? 1.9 : 1;
            Vec low = new Vec(-1.15, -1.15, -1.15), high = new Vec(1.15, 1.15, 1.15);
            Carving c = Carving.Of(delegate(Vec p) { return rock ? Rock(seed, p) : Island(seed, new Vec(p.X, p.Y * flat, p.Z)); }, low, high, rock ? 0.07 : chunk ? 0.036 : 0.022);
            c.DropCrumbs(1);
            c.Reduce(MostFaces(k));
            // round its middle, and as big as fits
            Vec least = new Vec(9, 9, 9), most = new Vec(-9, -9, -9);
            foreach (Vec p in c.Points)
            {
                least = new Vec(Math.Min(least.X, p.X), Math.Min(least.Y, p.Y), Math.Min(least.Z, p.Z));
                most = new Vec(Math.Max(most.X, p.X), Math.Max(most.Y, p.Y), Math.Max(most.Z, p.Z));
            }
            Vec middle = (least + most) * 0.5;
            double far = 0;
            foreach (Vec p in c.Points) far = Math.Max(far, (p - middle).Length);
            List<Vec> t = new List<Vec>();
            foreach (int i in c.Triangles) t.Add((c.Points[i] - middle) * (1 / far));
            Model m = new Model();
            m.Tile = rock ? 1.1 : chunk ? 0.6 : 0.42;
            m.Solid(t);
            m.Smooth(rock ? 24 : 34);
            return m;
        }

        // ---- what they wear: one tile of broken rock, its dents, and the veins that glow in it ----
        public const int Tile = 512;

        public static void Pictures(out byte[] colour, out byte[] normal, out byte[] glow)
        {
            const int n = Tile;
            float[] h = new float[n * n];
            byte[] c = new byte[n * n * 4], d = new byte[n * n * 4], g = new byte[n * n * 4];
            System.Threading.Tasks.Parallel.For(0, n, delegate(int j)
            {
                for (int i = 0; i < n; i++)
                {
                    double u = (i + 0.5) / n, v = (j + 0.5) / n, tall = Terrain.Height("rock", u, v), wide = Terrain.Fbm(u, v, 3, 4, 881);
                    int o = (j * n + i) * 4;
                    h[j * n + i] = (float)tall;
                    double shade = (0.52 + 0.75 * tall) * (1 + 0.35 * wide);
                    c[o] = Byte(132 * shade); c[o + 1] = Byte(116 * shade * (1 - 0.05 * wide)); c[o + 2] = Byte(101 * shade * (1 - 0.10 * wide)); c[o + 3] = 255;
                    // where the plates of cooled skin part
                    double f1, edge, id, warp = 0.05 * Terrain.Fbm(u, v, 5, 4, 882), aside = 0.05 * Terrain.Fbm(u, v, 5, 4, 883);
                    Terrain.Plates(u + warp, v + aside, 6, 884, out f1, out edge, out id);
                    double crack = 1 - Ease(edge / (0.050 + 0.05 * wide)), soft = 1 - Ease(edge / 0.16);
                    Terrain.Plates(u + 1.6 * aside, v + 1.6 * warp, 15, 885, out f1, out edge, out id);
                    double fine = 0.6 * (1 - Ease(edge / 0.035)) * Ease(0.5 + 1.6 * wide);
                    byte lit = Byte(255 * Clamp(Math.Max(crack, fine) + 0.22 * soft + 0.05));
                    g[o] = lit; g[o + 1] = lit; g[o + 2] = lit; g[o + 3] = 255;
                }
            });
            double slope = 0.05 * n / 2;
            for (int j = 0; j < n; j++)
                for (int i = 0; i < n; i++)
                {
                    double nx = -(h[j * n + (i + 1) % n] - h[j * n + (i + n - 1) % n]) * slope, ny = -(h[(j + 1) % n * n + i] - h[(j + n - 1) % n * n + i]) * slope, length = Math.Sqrt(nx * nx + ny * ny + 1);
                    int o = (j * n + i) * 4;
                    d[o] = 255; d[o + 1] = Byte((ny / length * 0.5 + 0.5) * 255); d[o + 2] = 255; d[o + 3] = Byte((nx / length * 0.5 + 0.5) * 255);
                }
            colour = c; normal = d; glow = g;
        }

        static byte Byte(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + 0.5); }

        public static void Write(string folder, string pictures)
        {
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(pictures);
            byte[] colour, normal, glow;
            Pictures(out colour, out normal, out glow);
            File.WriteAllBytes(Path.Combine(pictures, "Piece_Color.dds"), Dds.Encode(colour, Tile, Tile, Dds.Format.Dxt1));
            File.WriteAllBytes(Path.Combine(pictures, "Piece_Normal.dds"), Dds.Encode(normal, Tile, Tile, Dds.Format.Dxt5));
            File.WriteAllBytes(Path.Combine(pictures, "Piece_Glow.dds"), Dds.Encode(glow, Tile, Tile, Dds.Format.Dxt1));
            for (int k = 0; k < All; k++) File.WriteAllBytes(Path.Combine(folder, Name(k) + ".mu"), Build(k).Mu(Name(k)));
        }
    }
}
