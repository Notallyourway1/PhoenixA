using System;
using System.IO;
using System.Threading.Tasks;

// The giants' own pictures. A giant of stone wears its world's ground; the ones of glass, metal, wood, leaf and shell wear
// these, which repeat every few metres instead of being stretched over 100 m. All are about half grey (but for the
// rainbow of the oxide), so one picture serves many worlds and the config gives each its colour.
// A glass also has a cube of what is seen inside it: facets, bright and dark, in its own colour.
namespace PhoenixTex
{
    public sealed class Tint
    {
        public string Name;
        public double R, G, B;                   // the colour of its light
        public double Body;                      // how much of that its outside has: black glass has little
    }

    public static class Skins
    {
        public const string Folder = "PhoenixA/Textures/PluginData/Colossus/";
        public const int Size = 512, CubeSize = 256;

        // Glass: clear where its alpha is high, milky where low. The rest: alpha is only their gloss.
        public static readonly string[] Names = { "Glass", "Polished", "Oxide", "Etched", "Bark", "Leaf", "Flesh", "Shell" };

        public static readonly Tint[] Tints =
        {
            T("Blue", 0.30, 0.60, 1.00, 0.75), T("Violet", 0.62, 0.34, 1.00, 0.75), T("Gold", 1.00, 0.72, 0.20, 0.80),
            T("Teal", 0.14, 0.78, 0.70, 0.65), T("Clear", 0.80, 0.93, 0.96, 0.75), T("Pink", 0.98, 0.36, 0.66, 0.75),
            T("Green", 0.46, 0.94, 0.52, 0.70), T("Ice", 0.58, 0.83, 1.00, 0.85), T("Smoke", 0.62, 0.50, 0.60, 0.12),
            T("Ember", 0.86, 0.13, 0.06, 0.10), T("Flame", 1.00, 0.40, 0.07, 0.12), T("Night", 0.34, 0.40, 0.62, 0.14),
            T("Amber", 1.00, 0.62, 0.17, 0.13), T("Garnet", 0.80, 0.10, 0.20, 0.11)
        };

        // What polished metal mirrors, in the metal's own colour. Parallax has no picture of the surroundings to mirror,
        // so these go where glass has its inside (Scatters.Metallic).
        public static readonly Tint[] Sheens =
        {
            T("Iron", 0.98, 0.84, 0.68, 0), T("Steel", 0.70, 0.80, 0.98, 0), T("Brass", 1.00, 0.76, 0.32, 0), T("Bismuth", 1, 1, 1, 0)
        };

        static Tint T(string name, double r, double g, double b, double body) { return new Tint { Name = name, R = r, G = g, B = b, Body = body }; }

        public static Tint Named(string name)
        {
            foreach (Tint t in Tints) if (t.Name == name) return t;
            foreach (Tint t in Sheens) if (t.Name == name) return t;
            throw new ArgumentException("no glass called " + name);
        }

        // ---- the pictures: u and v run 0..1 across one repeat, v along the crystal, the trunk or the leaf ----

        // the skin's relief, 0..1
        public static double Height(string skin, double u, double v)
        {
            double wu, wv, h, f1, edge, id;
            switch (skin)
            {
                case "Glass":                     // the fine steps a crystal grows in, across its length
                    return Clamp(0.5 + 0.22 * Terrain.Stretched(u, v, 2, 48, 3, 301) + 0.10 * Terrain.Fbm(u, v, 4, 4, 302));
                case "Polished":                  // metal that grew in flat steps, bright as a coin, finely ruled along them
                    return Clamp(0.5 + 0.20 * Terrain.Stretched(u, v, 3, 60, 2, 306) + 0.06 * Terrain.Fbm(u, v, 6, 4, 307));
                case "Oxide":
                    return Clamp(0.5 + 0.25 * Terrain.Stretched(u, v, 3, 40, 2, 311) + 0.12 * Terrain.Fbm(u, v, 24, 3, 312));
                case "Etched":                    // the crossed plates of iron that cooled for a million years
                    h = 0.5;
                    for (int k = 0; k < 3; k++)
                    {
                        // three ways across the tile that repeat exactly: 0, about 60 and about 120 degrees
                        double across = k == 0 ? 16 * v : k == 1 ? 16 * u + 8 * v : 16 * u - 8 * v;
                        double plate = across + 0.12 * Terrain.Fbm(u, v, 6, 3, 321 + k), row = Math.Floor(plate), part = plate - row;
                        double there = Terrain.Fbm(u + 0.37 * k, v + 0.21 * k, 5, 2, 331 + k) + 0.8 * (Noise.Unit(Terrain.Wrap((int)row, 8), k, 3, 337) - 0.5);
                        h += (there > 0.05 ? 1 : 0) * 0.16 * Terrain.Smooth(0.0, 0.12, part) * (1 - Terrain.Smooth(0.62, 0.74, part));
                    }
                    return Clamp(h + 0.05 * Terrain.Fbm(u, v, 48, 2, 325));
                case "Bark":                      // long plates with deep furrows between, broken across here and there
                    wu = u + 0.02 * Terrain.Fbm(u, v, 5, 4, 341);
                    double furrow = Terrain.Stretched(wu, v, 13, 2, 3, 342);
                    h = 0.25 + 0.60 * Terrain.Smooth(0.02, 0.38, Math.Abs(furrow)) + 0.12 * Terrain.Stretched(wu, v, 40, 6, 3, 343);
                    return Clamp(h - 0.18 * Line(Terrain.Stretched(wu, v, 5, 16, 3, 344), 0.05));
                case "Leaf":
                    Leaves(u, v, out h, out id);
                    return h;
                case "Flesh":                     // soft ribs along it, with pores
                    h = 0.5 + 0.22 * Terrain.Stretched(u, v, 22, 2, 2, 351) + 0.12 * Terrain.Fbm(u, v, 5, 4, 352);
                    Terrain.Plates(u, v, 34, 353, out f1, out edge, out id);
                    return Clamp(id > 0.55 ? h - 0.16 * Math.Max(0, 1 - f1 / 0.22) : h);
                case "Shell":                     // growth lines, close together, with a stronger one now and then
                    wv = v + 0.012 * Terrain.Fbm(u, v, 4, 3, 361);
                    double line = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 34 * wv), strong = 0.5 + 0.5 * Math.Sin(2 * Math.PI * 5 * wv);
                    return Clamp(0.34 + 0.20 * line + 0.22 * strong * strong + 0.08 * Terrain.Stretched(u, v, 30, 4, 3, 362));
            }
            throw new ArgumentException("no skin called " + skin);
        }

        // red, green, blue and alpha, 0..1
        public static void Colour(string skin, double u, double v, double h, out double r, out double g, out double b, out double a)
        {
            double k, patch = Terrain.Fbm(u, v, 4, 4, 371);
            a = 0.2;
            switch (skin)
            {
                case "Glass":
                    // milky veils hang in it, and the flat planes it once cracked along and healed: each plane lets
                    // through its own share of the light, so that even a flat face seen from far off shows depth
                    double veil = Terrain.Smooth(0.05, 0.60, Terrain.Fbm(u, v, 3, 5, 304)), plane = Planes(u, v);
                    k = 0.42 + 0.22 * veil + 0.12 * (h - 0.5);
                    r = g = b = k;
                    a = Clamp(0.11 + 0.74 * plane * plane + 0.08 * plane - 0.05 * veil + 0.06 * (h - 0.5));
                    return;
                case "Polished":
                    k = 0.46 + 0.16 * (h - 0.5) + 0.10 * patch;
                    r = g = b = k;
                    a = Clamp(0.28 + 0.06 * (h - 0.5) - 0.05 * patch);
                    return;
                case "Oxide":
                    // a skin of oxide as thin as light is long: straw, magenta, blue and green as it thickens
                    double thick = 1.35 + 0.75 * Terrain.Fbm(u, v, 2, 5, 313) + 0.55 * (h - 0.5) + 0.10 * Terrain.Stretched(u, v, 2, 14, 3, 314);
                    r = 0.56 + 0.22 * Math.Cos(2 * Math.PI * (thick * 1.00 + 0.02));
                    g = 0.48 + 0.17 * Math.Cos(2 * Math.PI * (thick * 1.22 + 0.10));
                    b = 0.52 + 0.24 * Math.Cos(2 * Math.PI * (thick * 1.50 + 0.38));
                    a = 0.27;
                    return;
                case "Etched":
                    k = 0.30 + 0.42 * h + 0.05 * patch;
                    r = k * 1.02; g = k; b = k * 0.97;
                    a = Clamp(0.17 + 0.16 * h);
                    return;
                case "Bark":
                    k = 0.22 + 0.52 * h + 0.10 * patch;
                    r = k; g = k * 0.98; b = k * 0.95;
                    a = 0.12;
                    return;
                case "Leaf":
                    double id, dummy;
                    Leaves(u, v, out dummy, out id);
                    k = 0.24 + 0.36 * h + 0.14 * id + 0.08 * patch;
                    r = k * (0.92 + 0.2 * id); g = k * 1.04; b = k * (0.98 - 0.16 * id);
                    a = 0.3;
                    return;
                case "Flesh":
                    k = 0.40 + 0.20 * h + 0.12 * patch;
                    r = k * 1.02; g = k; b = k * 0.98;
                    a = 0.35;
                    return;
                case "Shell":
                    k = 0.36 + 0.26 * h + 0.10 * patch;
                    r = k * 1.03; g = k; b = k * (0.96 + 0.08 * h);
                    a = 0.55;
                    return;
            }
            throw new ArgumentException("no skin called " + skin);
        }

        // how deep its relief is, as a share of the repeat's width
        public static double Relief(string skin)
        {
            switch (skin)
            {
                case "Glass": return 0.001;
                case "Polished": return 0.003;
                case "Oxide": case "Etched": return 0.006;
                case "Flesh": return 0.012;
                case "Shell": return 0.010;
                case "Leaf": return 0.035;
            }
            return 0.030;
        }

        // Healed cracks in glass: two sets of long slanting shards laid over each other, 0..1, flat within each piece and
        // a little brighter along its upper edge.
        static double Planes(double u, double v)
        {
            double sum = 0;
            for (int n = 0; n < 2; n++)
            {
                double f1, f2, id;
                Shards(u, v, n == 0 ? 5 : 10, n == 0 ? 2 : 4, n == 0 ? 0.30 : -0.42, 391 + n, out f1, out f2, out id);
                sum += (n == 0 ? 0.6 : 0.4) * Clamp(id + 0.30 * Terrain.Smooth(0.10, 0.0, f2 - f1));
            }
            return sum;
        }

        // Long cells leaning by an angle. f1 and f2: how far off the nearest and the next middle are; id: which cell, 0..1.
        static void Shards(double u, double v, int cells, int rows, double lean, int seed, out double f1, out double f2, out double id)
        {
            double px = u * cells, py = v * rows, c = Math.Cos(lean), s = Math.Sin(lean);
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py);
            f1 = f2 = 1e9; id = 0;
            for (int j = -2; j <= 2; j++)
                for (int i = -3; i <= 3; i++)
                {
                    int wx = Terrain.Wrap(cx + i, cells), wy = Terrain.Wrap(cy + j, rows);
                    double dx = (cx + i + Noise.Unit(wx, wy, 0, seed) - px) / cells, dy = (cy + j + Noise.Unit(wx, wy, 1, seed) - py) / rows;
                    double across = (dx * c + dy * s) * cells, along = (dy * c - dx * s) * rows, d = Math.Sqrt(across * across + along * along);
                    if (d < f1) { f2 = f1; f1 = d; id = Noise.Unit(wx, wy, 2, seed); }
                    else if (d < f2) f2 = d;
                }
        }

        // Leaves lying over each other, each with its midrib. id: which leaf is on top, 0..1.
        static void Leaves(double u, double v, out double height, out double id)
        {
            const int cells = 11;
            double px = u * cells, py = v * cells, best = -1;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py);
            height = 0.06; id = 0;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                    for (int k = 0; k < 2; k++)
                    {
                        int wx = Terrain.Wrap(cx + i, cells), wy = Terrain.Wrap(cy + j, cells), s = 381 + 7 * k;
                        double dx = cx + i + Noise.Unit(wx, wy, 0, s) - px, dy = cy + j + Noise.Unit(wx, wy, 1, s) - py;
                        // they hang tip down, each turned a little its own way
                        double turn = -Math.PI / 2 + 1.5 * (Noise.Unit(wx, wy, 2, s) - 0.5), along = dx * Math.Cos(turn) + dy * Math.Sin(turn), across = -dx * Math.Sin(turn) + dy * Math.Cos(turn);
                        double t = (along / 1.15 + 1) / 2;                  // 0 at the stalk, 1 at the tip
                        if (t <= 0 || t >= 1) continue;
                        double wide = 0.62 * Math.Pow(t, 0.55) * Math.Pow(1 - t, 0.8) * 1.7, side = Math.Abs(across) / wide;
                        if (side >= 1) continue;
                        double order = Noise.Unit(wx, wy, 3, s);
                        if (order <= best) continue;
                        best = order;
                        id = Noise.Unit(wx, wy, 4, s);
                        double veins = 0.5 + 0.5 * Math.Cos(2 * Math.PI * (t * 9 - side * 2.2));
                        height = Clamp(0.22 + 0.40 * order + 0.20 * (1 - side * side) + 0.05 * veins * side + 0.16 * Math.Max(0, 1 - Math.Abs(across) / 0.05));
                    }
        }

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        // 1 on the line where a noise is nought, fading out to either side
        static double Line(double noise, double wide) { return 1 - Terrain.Smooth(0, wide, Math.Abs(noise)); }

        public static byte[] Picture(string skin, int size)
        {
            byte[] rgba = new byte[size * size * 4];
            Parallel.For(0, size, delegate(int j)
            {
                for (int i = 0; i < size; i++)
                {
                    double u = (i + 0.5) / size, v = (j + 0.5) / size, r, g, b, a;
                    Colour(skin, u, v, Height(skin, u, v), out r, out g, out b, out a);
                    int o = (j * size + i) * 4;
                    rgba[o] = Byte(r); rgba[o + 1] = Byte(g); rgba[o + 2] = Byte(b); rgba[o + 3] = Byte(a);
                }
            });
            return rgba;
        }

        // the bumps, the way Parallax reads normal maps: x in alpha, y in green
        public static byte[] Normals(string skin, int size)
        {
            double[] h = new double[size * size];
            Parallel.For(0, size, delegate(int j) { for (int i = 0; i < size; i++) h[j * size + i] = Height(skin, (i + 0.5) / size, (j + 0.5) / size); });
            byte[] rgba = new byte[size * size * 4];
            double slope = Relief(skin) * size / 2;
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    double nx = -(h[j * size + (i + 1) % size] - h[j * size + (i + size - 1) % size]) * slope;
                    double ny = -(h[((j + 1) % size) * size + i] - h[((j + size - 1) % size) * size + i]) * slope;
                    double length = Math.Sqrt(nx * nx + ny * ny + 1);
                    int o = (j * size + i) * 4;
                    rgba[o] = 255; rgba[o + 1] = Byte(ny / length * 0.5 + 0.5); rgba[o + 2] = 255; rgba[o + 3] = Byte(nx / length * 0.5 + 0.5);
                }
            return rgba;
        }

        static byte Byte(double v) { return (byte)(Clamp(v) * 255 + 0.5); }

        // ---- the inside of the glass ----

        // The way a point of a cube's side looks: side 0..5 are +x, -x, +y, -y, +z, -z; across and down the picture, -1..1.
        public static Vec Way(int side, double x, double y)
        {
            switch (side)
            {
                case 0: return new Vec(1, -y, -x).Unit;
                case 1: return new Vec(-1, -y, x).Unit;
                case 2: return new Vec(x, 1, y).Unit;
                case 3: return new Vec(x, -1, -y).Unit;
                case 4: return new Vec(x, -y, 1).Unit;
                default: return new Vec(-x, -y, -1).Unit;
            }
        }

        // How bright the inside is that way. No way is up: the cube stays put while the world turns under it, so it is
        // facets all round, mostly dark, some lit, a few of them flashing.
        public static void Inside(Vec d, int seed, out double light, out double flash)
        {
            light = 0; flash = 0;
            double[] scale = { 4.0, 10.0, 24.0 }, share = { 0.46, 0.34, 0.20 };
            for (int n = 0; n < 3; n++)
            {
                double x = d.X * scale[n] + 40, y = d.Y * scale[n] + 40, z = d.Z * scale[n] + 40, near = 1e9;
                int cx = (int)Math.Floor(x), cy = (int)Math.Floor(y), cz = (int)Math.Floor(z), hit = 0;
                Vec tilt = new Vec(0, 1, 0), from = d;
                for (int k = -1; k <= 1; k++)
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                        {
                            int h = (cx + i) * 73 + (cy + j) * 179 + (cz + k) * 283 + n * 1009;
                            double dx = cx + i + Noise.Unit(h, 1, 0, seed) - x, dy = cy + j + Noise.Unit(h, 2, 0, seed) - y, dz = cz + k + Noise.Unit(h, 3, 0, seed) - z;
                            double far = dx * dx + dy * dy + dz * dz;
                            if (far >= near) continue;
                            near = far; hit = h;
                            from = new Vec(dx, dy, dz);
                        }
                tilt = new Vec(Noise.Unit(hit, 4, 0, seed) - 0.5, Noise.Unit(hit, 5, 0, seed) - 0.5, Noise.Unit(hit, 6, 0, seed) - 0.5).Unit;
                double bright = Noise.Unit(hit, 7, 0, seed);
                light += share[n] * Clamp(0.20 + 0.80 * bright * bright + 0.55 * Vec.Dot(tilt, from));
                if (bright > 0.93) flash += share[n] * Clamp(0.55 + 0.6 * Vec.Dot(tilt, from));
            }
        }

        // What a metal mirrors that way: a dark sky, broad lights with firm edges, and thin bright lines between.
        public static double Mirrored(Vec d, int seed)
        {
            double light = 0.10;
            for (int k = 0; k < 16; k++)
            {
                Vec at = new Vec(Noise.Unit(k, 1, 0, seed) - 0.5, Noise.Unit(k, 2, 0, seed) - 0.5, Noise.Unit(k, 3, 0, seed) - 0.5).Unit;
                double wide = 0.16 + 0.42 * Noise.Unit(k, 4, 0, seed), off = Math.Acos(Math.Max(-1, Math.Min(1, Vec.Dot(d, at))));
                light += (0.18 + 0.42 * Noise.Unit(k, 5, 0, seed)) * Terrain.Smooth(wide, wide * 0.55, off);
                light += k < 5 ? 0.45 * Terrain.Smooth(0.05, 0.0, Math.Abs(Vec.Dot(d, at) - 0.3)) : 0;
            }
            return Clamp(light);
        }

        public static byte[][] Cube(Tint t, int size)
        {
            byte[][] sides = new byte[6][];
            int seed = 401;
            foreach (char c in t.Name) seed = seed * 31 + c;
            seed &= 0xFFFF;
            bool metal = Array.IndexOf(Sheens, t) >= 0, oxide = t.Name == "Bismuth";
            for (int side = 0; side < 6; side++)
            {
                byte[] rgba = new byte[size * size * 4];
                int s = side;
                Parallel.For(0, size, delegate(int j)
                {
                    for (int i = 0; i < size; i++)
                    {
                        double light, flash = 0, red = t.R, green = t.G, blue = t.B;
                        Vec d = Way(s, (i + 0.5) / size * 2 - 1, (j + 0.5) / size * 2 - 1);
                        if (metal) light = Mirrored(d, seed); else Inside(d, seed, out light, out flash);
                        if (oxide)
                        {
                            // the skin on it is as thin as light is long, and looks a different thickness from every side
                            double thick = 1.1 * d.X + 0.7 * d.Y - 0.9 * d.Z + 0.35 * light;
                            red = 0.56 + 0.44 * Math.Cos(2 * Math.PI * thick);
                            green = 0.52 + 0.40 * Math.Cos(2 * Math.PI * (thick + 0.36));
                            blue = 0.58 + 0.42 * Math.Cos(2 * Math.PI * (thick + 0.68));
                            light = 0.30 + 0.70 * light;
                        }
                        int o = (j * size + i) * 4;
                        // the brighter, the paler: light that has crossed less of the glass
                        double pale = (metal ? 0.45 : 0.75) * light * light;
                        rgba[o] = Byte(light * (red + (1 - red) * pale) + flash * (0.4 + 0.6 * red));
                        rgba[o + 1] = Byte(light * (green + (1 - green) * pale) + flash * (0.4 + 0.6 * green));
                        rgba[o + 2] = Byte(light * (blue + (1 - blue) * pale) + flash * (0.4 + 0.6 * blue));
                        rgba[o + 3] = 255;
                    }
                });
                sides[side] = rgba;
            }
            return sides;
        }

        // How glass shines: only its alpha is read. Parallax hands the game's lighting about four times it, and at one a
        // face is a perfect mirror whose highlight is too small to see: this comes to about 0.88, a broad flash.
        public static byte[] Gloss(int size)
        {
            byte[] rgba = new byte[size * size * 4];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    int o = (j * size + i) * 4;
                    double u = i / (double)size, v = j / (double)size;
                    rgba[o] = rgba[o + 1] = rgba[o + 2] = 128;
                    rgba[o + 3] = Byte(0.297 + 0.03 * Terrain.Fbm(u, v, 3, 3, 309));
                }
            return rgba;
        }

        public static void Write(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (string s in Names)
            {
                File.WriteAllBytes(Path.Combine(folder, s + ".dds"), Dds.Dxt5(Picture(s, Size), Size, Size));
                File.WriteAllBytes(Path.Combine(folder, s + "_Normal.dds"), Dds.Dxt5(Normals(s, Size), Size, Size));
            }
            File.WriteAllBytes(Path.Combine(folder, "Gloss.dds"), Dds.Dxt5(Gloss(64), 64, 64));
            foreach (Tint t in Tints) File.WriteAllBytes(Path.Combine(folder, "Inside_" + t.Name + ".dds"), Dds.Cube(Cube(t, CubeSize), CubeSize));
            foreach (Tint t in Sheens) File.WriteAllBytes(Path.Combine(folder, "Inside_" + t.Name + ".dds"), Dds.Cube(Cube(t, CubeSize / 2), CubeSize / 2));
        }
    }
}
