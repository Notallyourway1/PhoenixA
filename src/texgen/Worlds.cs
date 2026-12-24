using System;

namespace PhoenixTex
{
    public struct SurfacePoint
    {
        public double Height;        // 0..1, becomes offset + deformity * Height in game
        public byte R, G, B;
        public int Biome;
    }

    public class Biome
    {
        public readonly string Name;
        public readonly byte R, G, B;   // key colour in the biome map, matches the config
        public Biome(string name, byte r, byte g, byte b) { Name = name; R = r; G = g; B = b; }
    }

    public delegate SurfacePoint Sampler(double x, double y, double z);

    public class World
    {
        public string Name;
        public int Width, Height;            // of the colour map
        public int HeightWidth;              // of the height and normal maps, which are half as high as wide
        public double Radius, Deformity;     // metres, used for the normal map
        public double Ground;                // metres from the middle to where the ground lies: the radius, for nearly all
        public Biome[] Biomes;
        public Sampler Sample;
    }

    public static partial class Worlds
    {
        public const double NidelleSeaLevel = 0.40;

        struct Colour
        {
            public double R, G, B;
            public Colour(double r, double g, double b) { R = r; G = g; B = b; }
        }

        static Colour C(int r, int g, int b) { return new Colour(r, g, b); }
        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static double Step(double a, double b, double v) { double t = Clamp((v - a) / (b - a)); return t * t * (3 - 2 * t); }

        static Colour Mix(Colour a, Colour b, double t)
        {
            t = Clamp(t);
            return new Colour(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        }

        static Colour Shade(Colour c, double k) { return new Colour(c.R * k, c.G * k, c.B * k); }
        static byte Byte(double v) { return (byte)(v < 0 ? 0 : v > 255 ? 255 : v + 0.5); }

        static SurfacePoint Point(double height, Colour c, int biome)
        {
            SurfacePoint p = new SurfacePoint();
            p.Height = Clamp(height);
            p.R = Byte(c.R); p.G = Byte(c.G); p.B = Byte(c.B);
            p.Biome = biome;
            return p;
        }

        // Domain warp: pushes the sample point around so coastlines and flows look folded.
        static void Warp(ref double x, ref double y, ref double z, double frequency, double amount, int seed)
        {
            double wx = Noise.Fbm(x * frequency, y * frequency, z * frequency, 4, seed);
            double wy = Noise.Fbm(x * frequency, y * frequency, z * frequency, 4, seed + 101);
            double wz = Noise.Fbm(x * frequency, y * frequency, z * frequency, 4, seed + 202);
            x += wx * amount; y += wy * amount; z += wz * amount;
        }

        public static World[] Solid()
        {
            return Concat(new World[]
            {
                Make("Nidelle", 4096, 2048, 500000, 6000, Nidelle, new Biome[] {
                    new Biome("Ocean", 20, 40, 140), new Biome("Shore", 230, 210, 120), new Biome("Lowlands", 90, 170, 60),
                    new Biome("Forest", 20, 100, 70), new Biome("Redlands", 180, 80, 40), new Biome("Highlands", 130, 110, 100),
                    new Biome("Peaks", 200, 200, 200), new Biome("Ice Cap", 240, 250, 255) }),
                Make("Calivarn", 2048, 1024, 350000, 7000, Calivarn, new Biome[] {
                    new Biome("Basalt Plains", 80, 80, 90), new Biome("Highlands", 150, 130, 120), new Biome("Craters", 60, 120, 200),
                    new Biome("Fissures", 240, 140, 20), new Biome("Lava Sea", 220, 30, 20) }),
                Make("Scorvik", 2048, 1024, 280000, 6000, Scorvik, new Biome[] {
                    new Biome("Sulfur Plains", 230, 200, 40), new Biome("Lava Flows", 120, 30, 20), new Biome("Calderas", 240, 100, 20),
                    new Biome("Ashlands", 110, 100, 90), new Biome("Polar Frost", 200, 230, 240) }),
                Make("Gelumbra", 2048, 1024, 220000, 3000, Gelumbra, new Biome[] {
                    new Biome("Ice Plains", 200, 230, 255), new Biome("Fractures", 150, 80, 50), new Biome("Craters", 60, 110, 190),
                    new Biome("Vent Field", 40, 220, 210) }),
                Make("Cinerath", 2048, 1024, 450000, 8000, Cinerath, new Biome[] {
                    new Biome("Ash Flats", 140, 130, 120), new Biome("Dunes", 210, 170, 90), new Biome("Great Rift", 90, 40, 30),
                    new Biome("Plateaus", 170, 110, 80), new Biome("Polar Frost", 220, 230, 240) }),
                Make("Vigilorn", 2048, 1024, 240000, 4000, Vigilorn, new Biome[] {
                    new Biome("Nitrogen Plain", 240, 210, 210), new Biome("Tholin Highlands", 120, 50, 40),
                    new Biome("Craters", 60, 110, 190), new Biome("Ice Mountains", 190, 220, 230) })
            }, Systems.SolidWorlds());      // the worlds around Ignavar, then those around the nucleus stars
        }

        static World[] Concat(World[] a, World[] b)
        {
            World[] all = new World[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        public static World ByName(string name)
        {
            foreach (World w in Solid()) if (w.Name == name) return w;
            throw new ArgumentException("no world " + name);
        }

        static World Make(string name, int width, int height, double radius, double deformity, Sampler s, Biome[] biomes)
        {
            World w = new World();
            w.Name = name; w.Width = width; w.Height = height; w.HeightWidth = width; w.Radius = w.Ground = radius; w.Deformity = deformity;
            w.Sample = s; w.Biomes = biomes;
            return w;
        }

        // one layer of craters painted onto the ground: shaded bowls, broken rims, and streaks from the youngest
        static Colour Marked(Colour c, double x, double y, double z, double frequency, double chance, int seed, bool streaks,
                             Colour thrown, double strength)
        {
            double floor, rim, rays;
            Noise.CraterMarks(x, y, z, frequency, chance, seed, streaks, out floor, out rim, out rays);
            c = Shade(c, 1 - 0.17 * strength * Math.Sqrt(floor));
            return Mix(c, thrown, Clamp(rim * 0.55 + rays * 0.6) * strength);
        }

        // ---- Nidelle: warm ocean world with rust-red uplands ----
        static SurfacePoint Nidelle(double x, double y, double z)
        {
            double lat = Math.Abs(y);
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.1, 0.45, 11);
            double continent = Noise.Fbm(px * 1.7, py * 1.7, pz * 1.7, 8, 12);
            double detail = Noise.Fbm(x * 14, y * 14, z * 14, 5, 13);
            double e = continent + detail * 0.10 - 0.075;     // above zero is land
            double polar = Step(0.90, 0.96, lat + detail * 0.12);

            if (e <= 0)
            {
                double depth = Clamp(-e / 0.35);
                double h = NidelleSeaLevel - 0.004 - depth * 0.34;
                Colour sea = Mix(C(38, 120, 130), C(14, 54, 98), Step(0.0, 0.18, depth));
                sea = Mix(sea, C(7, 24, 60), Step(0.18, 0.8, depth));
                if (polar > 0.5) return Point(NidelleSeaLevel + 0.006, C(222, 232, 238), 7);
                return Point(h, Mix(sea, C(150, 190, 200), polar), 0);
            }

            double rise = Clamp(e / 0.38);
            double ridge = Noise.Ridged(px * 5.5, py * 5.5, pz * 5.5, 6, 14);
            double mountains = Step(0.18, 0.7, rise) * Math.Pow(ridge, 2.2);
            double height = NidelleSeaLevel + 0.006 + rise * 0.13 + mountains * 0.5;
            double alt = Clamp((height - NidelleSeaLevel) / 0.5);

            double moisture = Noise.Fbm(x * 3.2, y * 3.2, z * 3.2, 5, 15) * 1.6 + 0.5 - Step(0.0, 0.6, rise) * 0.2;
            double heat = 1.08 - lat * 1.05 - alt * 0.7 + detail * 0.12;
            double grain = 1 + Noise.Fbm(x * 60, y * 60, z * 60, 3, 16) * 0.28;

            int biome;
            Colour c;
            if (rise < 0.035 && mountains < 0.02) { c = C(196, 176, 132); biome = 1; }
            else if (moisture < 0.38 && heat > 0.55) { c = Mix(C(168, 94, 54), C(196, 138, 80), ridge); biome = 4; }
            else if (moisture > 0.62 && heat > 0.35) { c = Mix(C(34, 84, 62), C(24, 62, 52), moisture - 0.62); biome = 3; }
            else { c = Mix(C(98, 122, 58), C(132, 128, 70), 0.7 - moisture); biome = 2; }
            if (heat < 0.25) c = Mix(c, C(128, 118, 104), Step(0.25, 0.08, heat));
            if (alt > 0.30) { c = Mix(c, C(112, 96, 86), Step(0.30, 0.48, alt)); biome = 5; }
            if (alt > 0.55 || heat < 0.02) { c = Mix(c, C(236, 240, 244), Step(0.52, 0.64, alt) + Step(0.06, -0.1, heat)); biome = 6; }
            c = Shade(c, grain);
            if (polar > 0.5) { c = C(228, 236, 242); biome = 7; }
            return Point(height, c, biome);
        }

        // ---- Calivarn: black basalt split by glowing cracks ----
        static SurfacePoint Calivarn(double x, double y, double z)
        {
            double inside1, inside2;
            double big = Noise.Craters(x, y, z, 4.5, 0.45, 201, out inside1);
            double small = Noise.Craters(x, y, z, 15, 0.5, 202, out inside2);
            double land = Noise.Fbm(x * 2.2, y * 2.2, z * 2.2, 7, 203);
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 3.5, 0.18, 204);
            double f1, f2, id;
            Noise.Cells(px * 5.2, py * 5.2, pz * 5.2, 205, out f1, out f2, out id);
            double crackZone = Step(-0.05, 0.22, Noise.Fbm(x * 1.6, y * 1.6, z * 1.6, 4, 206));
            double crack = (1 - Step(0.0, 0.085, f2 - f1)) * crackZone;
            double height = 0.5 + land * 0.55 + big * 0.14 + small * 0.045 - crack * 0.05;
            double sea = Step(0.36, 0.30, height);

            double grain = 1 + Noise.Fbm(x * 40, y * 40, z * 40, 4, 207) * 0.5;
            Colour c = Mix(C(44, 38, 40), C(92, 76, 70), Step(0.35, 0.72, height));
            c = Marked(c, x, y, z, 4.5, 0.45, 201, true, C(172, 150, 132), 1.0);
            c = Marked(c, x, y, z, 15, 0.5, 202, true, C(148, 128, 112), 0.85);
            c = Shade(c, grain);
            int biome = height > 0.58 ? 1 : 0;
            if (inside1 > 0.35) biome = 2;
            if (crack > 0.25)
            {
                c = Mix(c, Mix(C(176, 44, 10), C(255, 168, 40), Step(0.55, 1.0, crack)), Step(0.2, 0.75, crack));
                biome = 3;
            }
            if (sea > 0)
            {
                double crust = Noise.Ridged(px * 11, py * 11, pz * 11, 4, 208);
                Colour lava = Mix(C(255, 150, 30), C(190, 40, 8), Step(0.45, 0.75, crust));
                lava = Mix(lava, C(34, 18, 16), Step(0.7, 0.9, crust));
                c = Mix(c, lava, sea);
                if (sea > 0.5) { biome = 4; height = 0.31; }
            }
            return Point(height, c, biome);
        }

        // ---- Scorvik: sulfur plains, volcanoes and fresh flows ----
        static SurfacePoint Scorvik(double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.8, 0.35, 301);
            double base1 = Noise.Fbm(px * 2.4, py * 2.4, pz * 2.4, 7, 302);
            double provinces = Noise.Fbm(x * 3.1, y * 3.1, z * 3.1, 5, 303);
            double f1, f2, id;
            Noise.Cells(px * 3.4, py * 3.4, pz * 3.4, 304, out f1, out f2, out id);
            bool volcano = id < 0.38;
            double size = 0.48 + id * 1.1;
            double d = f1 / size;
            double cone = volcano ? Math.Pow(Clamp(1 - d), 1.6) : 0;
            double caldera = volcano ? 1 - Step(0.17, 0.27, d) : 0;
            double flowNoise = Noise.Ridged(px * 7, py * 7, pz * 7, 5, 305);
            double flow = volcano ? Clamp(1.15 - d * 0.8) * Step(0.42, 0.68, flowNoise) : 0;

            double height = 0.38 + base1 * 0.34 + cone * 0.5 - caldera * 0.14 + flow * 0.025;
            double grain = 1 + Noise.Fbm(x * 45, y * 45, z * 45, 4, 306) * 0.35;

            Colour c = Mix(C(196, 156, 62), C(214, 190, 112), Step(-0.1, 0.25, provinces));
            c = Mix(c, C(166, 92, 40), Step(0.02, -0.28, provinces));
            int biome = 0;
            if (base1 > 0.18) { c = Mix(c, C(104, 92, 82), Step(0.18, 0.34, base1)); biome = 3; }
            if (flow > 0.15) { c = Mix(c, C(52, 28, 24), Step(0.1, 0.55, flow)); biome = 1; }
            if (volcano && d < 0.55) c = Mix(c, C(112, 34, 20), Step(0.55, 0.28, d));
            c = Shade(c, grain);
            if (caldera > 0.5)
            {
                c = Mix(C(36, 14, 12), C(255, 126, 24), Step(0.35, 0.8, Noise.Ridged(x * 30, y * 30, z * 30, 3, 307)));
                biome = 2;
            }
            double frost = Step(0.90, 0.99, Math.Abs(y) + provinces * 0.2);
            if (frost > 0.5 && caldera < 0.5) { c = Mix(c, C(220, 214, 190), frost); biome = 4; }
            return Point(height, c, biome);
        }

        // ---- Gelumbra: bright ice cut by long brown fractures ----
        static SurfacePoint Gelumbra(double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 1.9, 0.12, 401);
            double ground = Noise.Fbm(x * 3, y * 3, z * 3, 7, 402);
            double fracture = 0;
            // great circles, each thinned and broken up by noise
            for (int k = 0; k < 11; k++)
            {
                double nx = Noise.Unit(k, 0, 0, 403) * 2 - 1;
                double ny = Noise.Unit(k, 1, 0, 403) * 2 - 1;
                double nz = Noise.Unit(k, 2, 0, 403) * 2 - 1;
                double l = Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-9;
                double d = Math.Abs(px * nx + py * ny + pz * nz) / l;
                double width = 0.006 + Noise.Unit(k, 3, 0, 403) * 0.014;
                if (d > width * 2.5) continue;
                double alive = Step(-0.18, 0.06, Noise.Fbm(x * 2.5, y * 2.5, z * 2.5, 3, 410 + k));
                double line = (1 - Step(width * 0.3, width * 1.6, d)) * alive;
                fracture = Math.Max(fracture, line);
            }
            double inside;
            double crater = Noise.Craters(x, y, z, 7, 0.22, 404, out inside);
            double vents = Step(-0.86, -0.95, y) * Step(0.88, 0.98, 1 - Math.Abs(Noise.Gradient(x * 14, y * 4, z * 14, 405)));

            double height = 0.52 + ground * 0.45 + crater * 0.12 - fracture * 0.16 + vents * 0.05;
            double grain = 1 + Noise.Fbm(x * 55, y * 55, z * 55, 3, 406) * 0.16;
            Colour c = Mix(C(172, 196, 214), C(232, 240, 246), Step(-0.15, 0.2, ground));
            int biome = 0;
            if (inside > 0.35) { c = Mix(c, C(150, 176, 200), inside * 0.6); biome = 2; }
            c = Marked(c, x, y, z, 7, 0.22, 404, true, C(250, 252, 255), 0.9);
            if (fracture > 0.3) { c = Mix(c, C(138, 100, 80), fracture * 0.9); biome = 1; }
            c = Shade(c, grain);
            if (vents > 0.35) { c = Mix(c, C(150, 206, 214), vents); biome = 3; }
            return Point(height, c, biome);
        }

        // ---- Cinerath: grey-ochre ash, dune seas and one enormous rift ----
        static SurfacePoint Cinerath(double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.3, 0.3, 501);
            double land = Noise.Fbm(px * 2.0, py * 2.0, pz * 2.0, 8, 502);
            double plateau = Step(0.08, 0.12, land);
            double region = Noise.Fbm(x * 2.7, y * 2.7, z * 2.7, 4, 503);
            double dunes = Step(0.04, 0.2, region) * (1 - plateau);
            double wave = Math.Sin((py * 140) + Noise.Fbm(x * 9, y * 9, z * 9, 3, 504) * 14);
            // rift: part of a tilted great circle
            double along = px * 0.31 + py * 0.89 + pz * 0.33;
            double span = Step(-0.35, 0.15, px * 0.7 - pz * 0.7);
            double rift = (1 - Step(0.018, 0.075, Math.Abs(along + Noise.Fbm(x * 6, y * 6, z * 6, 4, 505) * 0.08))) * span;
            double inside;
            double crater = Noise.Craters(x, y, z, 9, 0.2, 506, out inside);

            double height = 0.50 + land * 0.3 + plateau * 0.13 + dunes * wave * 0.012 + crater * 0.07 - rift * 0.38;
            double grain = 1 + Noise.Fbm(x * 50, y * 50, z * 50, 4, 507) * 0.3;
            Colour c = Mix(C(112, 104, 98), C(150, 134, 112), Step(-0.2, 0.1, land));
            int biome = 0;
            if (dunes > 0.5) { c = Mix(C(166, 128, 78), C(192, 156, 100), wave * 0.5 + 0.5); biome = 1; }
            if (plateau > 0.5) { c = Mix(C(138, 94, 72), C(168, 120, 90), Noise.Ridged(x * 12, y * 12, z * 12, 4, 508)); biome = 3; }
            if (rift > 0.35)
            {
                double strata = 0.5 + 0.5 * Math.Sin(rift * 26);
                c = Mix(C(70, 40, 32), C(132, 74, 50), strata);
                biome = 2;
            }
            c = Shade(c, grain);
            c = Marked(c, x, y, z, 9, 0.2, 506, true, C(184, 172, 152), 0.7);
            double frost = Step(0.91, 0.97, Math.Abs(y) + region * 0.15);
            if (frost > 0.5) { c = Mix(c, C(214, 220, 226), frost); biome = 4; }
            return Point(height, c, biome);
        }

        // ---- Vigilorn: nitrogen-ice plains with convection cells, dark red uplands ----
        static SurfacePoint Vigilorn(double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.0, 0.35, 601);
            double split = Noise.Fbm(px * 1.5, py * 1.5, pz * 1.5, 6, 602);
            double plain = Step(0.03, -0.03, split);
            double f1, f2, id;
            Noise.Cells(px * 13, py * 13, pz * 13, 603, out f1, out f2, out id);
            double seamLine = 1 - Step(0.02, 0.12, f2 - f1);
            double inside;
            double crater = Noise.Craters(x, y, z, 8, 0.5, 604, out inside);
            double mountains = Step(0.12, 0.0, Math.Abs(split - 0.04)) * Math.Pow(Noise.Ridged(px * 9, py * 9, pz * 9, 5, 605), 2);

            double height = plain * (0.36 + (f1 * 0.05) - seamLine * 0.03)
                          + (1 - plain) * (0.5 + split * 0.5 + crater * 0.14)
                          + mountains * 0.3;
            double grain = 1 + Noise.Fbm(x * 45, y * 45, z * 45, 4, 606) * 0.2;
            Colour ice = Mix(C(224, 204, 196), C(240, 228, 220), id);
            ice = Mix(ice, C(184, 160, 156), seamLine);
            Colour tholin = Mix(C(88, 44, 36), C(140, 84, 60), Step(-0.1, 0.35, Noise.Fbm(x * 5, y * 5, z * 5, 4, 607)));
            tholin = Marked(tholin, x, y, z, 8, 0.5, 604, true, C(206, 172, 150), 0.9);
            Colour c = Mix(tholin, ice, plain);
            int biome = plain > 0.5 ? 0 : 1;
            if (inside > 0.35 && plain < 0.5) biome = 2;
            if (mountains > 0.22) { c = Mix(c, C(206, 220, 230), Step(0.2, 0.55, mountains)); biome = 3; }
            return Point(height, Shade(c, grain), biome);
        }

    }
}
