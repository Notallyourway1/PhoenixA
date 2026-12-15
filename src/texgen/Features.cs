using System;
using System.Collections.Generic;

// What makes one world unlike the others of its kind: the balance of its kind's own terrain, two landmarks no other
// pair of worlds shares, and for the living worlds a geography of its own. Everything is built on the sphere, so no
// map has a seam, and uses only biomes the kind already has.
namespace PhoenixTex
{
    public enum Mark
    {
        Rift, Basin, Rays, Halves, Belt, Volcano, Chain, Spiral, Stripes, Dimples, Polygons, Swirls, Streaks,
        Rings, Plain, Scarps, Maria, Maze, Patches, Coronae, Tesserae, Rivers, Chaos, Grooves, Geysers
    }

    public enum Geography { Scattered, Supercontinent, Archipelago, Twins, RingSea, EquatorBelt, PolarLands, Strips, Lakelands, Crescent }

    public sealed class Signature
    {
        // how much of each of its kind's terrains: what they mean is said at each kind in Archetypes.cs
        public double A = 1, B = 1, C = 1;
        public Mark[] Marks = new Mark[0];
        public Geography Land;
    }

    public static partial class Worlds
    {
        static readonly Dictionary<string, Signature> Signatures = Sign();

        public static Signature SignatureOf(string name)
        {
            Signature s;
            return Signatures.TryGetValue(name, out s) ? s : new Signature { A = 1 };
        }

        static Dictionary<string, Signature> Sign()
        {
            Dictionary<string, Signature> d = new Dictionary<string, Signature>();
            // molten: size of the crust's plates (high: small), lava lakes, ash
            Add(d, "Veshtal", 0.8, 1.6, 0.6, Mark.Chain, Mark.Rivers);
            Add(d, "Ixmeru", 1.5, 0.5, 1.2, Mark.Volcano, Mark.Patches);
            Add(d, "Haskel", 0.65, 0.4, 1.0, Mark.Basin, Mark.Scarps);
            Add(d, "Hethrin", 1.0, 2.2, 0.3, Mark.Coronae, Mark.Tesserae);
            Add(d, "Rukmar", 2.0, 0.8, 1.4, Mark.Rift, Mark.Chain);
            Add(d, "Azrik", 1.2, 1.2, 0.2, Mark.Rings, Mark.Maze);
            // dunes: how close the ridges lie, mesas, salt flats
            Add(d, "Ormune", 1.0, 1.0, 1.0, Mark.Rift, Mark.Streaks);
            Add(d, "Wyndrel", 0.55, 1.5, 0.6, Mark.Swirls, Mark.Coronae);
            Add(d, "Delvaro", 1.7, 0.5, 1.8, Mark.Rays, Mark.Rivers);
            Add(d, "Solvash", 0.7, 0.3, 0.5, Mark.Volcano, Mark.Streaks);
            Add(d, "Belune", 1.3, 1.8, 1.0, Mark.Halves, Mark.Polygons);
            // cratered: how many craters, dark basins, how small the craters are
            Add(d, "Dreval", 1.0, 1.0, 1.0, Mark.Rays, Mark.Scarps);
            Add(d, "Tolvane", 0.5, 1.7, 1.0, Mark.Maria, Mark.Chain);
            Add(d, "Nemmuth", 1.5, 0.2, 1.6, Mark.Grooves, Mark.Patches);
            Add(d, "Quenby", 1.2, 0.3, 0.7, Mark.Belt, Mark.Rays);
            Add(d, "Kethra", 0.8, 0.6, 1.3, Mark.Basin, Mark.Rift);
            Add(d, "Oriq", 0.6, 0.5, 0.8, Mark.Halves, Mark.Rings);
            Add(d, "Arvund", 1.7, 1.0, 0.6, Mark.Maze, Mark.Swirls);
            Add(d, "Embrel", 0.4, 1.3, 1.5, Mark.Plain, Mark.Dimples);
            // frozen: great cracks (their number), broken ice, size of the blocks (high: small)
            Add(d, "Thalquen", 7, 1.0, 1.0, Mark.Chaos, Mark.Spiral);
            Add(d, "Sorvaine", 3, 1.7, 0.7, Mark.Stripes, Mark.Rivers);
            Add(d, "Skeldrin", 0, 0.3, 2.0, Mark.Dimples, Mark.Geysers);
            Add(d, "Ysmere", 16, 0.5, 1.2, Mark.Rings, Mark.Stripes);
            Add(d, "Hollin", 2, 0.2, 1.0, Mark.Grooves, Mark.Rays);
            Add(d, "Nimbari", 0, 0.0, 1.0, Mark.Rift, Mark.Spiral);
            Add(d, "Duskel", 10, 1.4, 1.5, Mark.Basin, Mark.Chaos);
            Add(d, "Skerrow", 4, 0.6, 0.8, Mark.Halves, Mark.Grooves);
            Add(d, "Torvik", 1, 0.4, 1.0, Mark.Polygons, Mark.Geysers);
            Add(d, "Dathe", 5, 0.2, 1.3, Mark.Belt, Mark.Maria);
            Add(d, "Enniv", 0, 0.1, 1.8, Mark.Swirls, Mark.Rays);
            Add(d, "Wenlo", 12, 0.3, 0.6, Mark.Plain, Mark.Maze);
            // carbon: frost, tar, mountains
            Add(d, "Cindrel", 1.0, 1.0, 1.0, Mark.Patches, Mark.Rivers);
            Add(d, "Isarqe", 0.4, 1.8, 0.7, Mark.Tesserae, Mark.Geysers);
            Add(d, "Caddoc", 1.6, 0.3, 1.0, Mark.Rings, Mark.Scarps);
            Add(d, "Voshti", 0.3, 2.2, 0.5, Mark.Swirls, Mark.Maria);
            Add(d, "Ghorran", 1.2, 0.8, 1.7, Mark.Coronae, Mark.Volcano);
            Add(d, "Nokta", 1.8, 0.5, 1.2, Mark.Rays, Mark.Polygons);
            // rust: terraces, canyons, dust basins
            Add(d, "Marwake", 1.0, 1.0, 1.0, Mark.Maze, Mark.Volcano);
            Add(d, "Corvenne", 1.6, 0.4, 1.5, Mark.Spiral, Mark.Rivers);
            Add(d, "Gresk", 0.6, 1.8, 0.6, Mark.Rift, Mark.Plain);
            // the living worlds: each its own map of land and sea
            Live(d, "Maubrel", Geography.Twins);
            Live(d, "Brisael", Geography.Supercontinent);
            Live(d, "Lumeth", Geography.RingSea);
            Live(d, "Faruna", Geography.Lakelands);
            Live(d, "Irrel", Geography.Strips);
            Live(d, "Zephrine", Geography.Archipelago);
            Live(d, "Yselde", Geography.PolarLands);
            Live(d, "Corrim", Geography.EquatorBelt);
            // the worlds by the black hole (Hole.cs)
            Add(d, "Vardusk", 1.1, 0.6, 0.4, Mark.Belt, Mark.Volcano);
            Add(d, "Thessryn", 6, 0.7, 1.4, Mark.Chaos, Mark.Geysers);
            Add(d, "Kovarre", 1.2, 0.7, 1.3, Mark.Basin, Mark.Polygons);
            Add(d, "Penumel", 1.3, 0.8, 0.9, Mark.Scarps, Mark.Maria);
            Live(d, "Aubrin", Geography.Crescent);
            return d;
        }

        static void Add(Dictionary<string, Signature> d, string name, double a, double b, double c, params Mark[] marks)
        {
            d.Add(name, new Signature { A = a, B = b, C = c, Marks = marks });
        }

        static void Live(Dictionary<string, Signature> d, string name, Geography land)
        {
            d.Add(name, new Signature { Land = land });
        }

        // ---- where a landmark sits, worked out once from the world's seed ----
        sealed class Site
        {
            public Mark Mark;
            public int Seed;
            public double[] C, E, F;        // its centre, and two directions square to it
            public double Size;             // 0..1
            public double Pole;             // +1 or -1, for the ones that belong to a pole
            public double[][] Spots;        // the many centres of the ones that come in numbers
        }

        static double[] Direction3(int k, int seed, double most)
        {
            double y = (Noise.Unit(k, 1, 0, seed) * 2 - 1) * most, a = Noise.Unit(k, 2, 0, seed) * 2 * Math.PI, flat = Math.Sqrt(1 - y * y);
            return new[] { flat * Math.Cos(a), y, flat * Math.Sin(a) };
        }

        static double[] Cross(double[] a, double[] b)
        {
            double[] c = { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
            double l = Math.Sqrt(c[0] * c[0] + c[1] * c[1] + c[2] * c[2]) + 1e-12;
            return new[] { c[0] / l, c[1] / l, c[2] / l };
        }

        static double Dot(double[] a, double x, double y, double z) { return a[0] * x + a[1] * y + a[2] * z; }

        static double Away(double[] c, double x, double y, double z)
        {
            double d = Dot(c, x, y, z);
            return Math.Acos(d < -1 ? -1 : d > 1 ? 1 : d);
        }

        static Site Place(Mark mark, int world)
        {
            Site s = new Site { Mark = mark, Seed = world + 7000 + 97 * (int)mark };
            s.C = Direction3(0, s.Seed, 0.6);
            s.E = Cross(s.C, new double[] { 0, 1, 0 });        // the centre is never near a pole
            s.F = Cross(s.C, s.E);
            s.Size = Noise.Unit(3, 0, 0, s.Seed);
            s.Pole = Noise.Unit(4, 0, 0, s.Seed) < 0.5 ? 1 : -1;
            int many = mark == Mark.Coronae ? 9 : mark == Mark.Scarps ? 8 : mark == Mark.Maria ? 5 : mark == Mark.Chain ? 8 : 0;
            s.Spots = new double[many][];
            for (int k = 0; k < many; k++)
            {
                if (mark != Mark.Chain) { s.Spots[k] = Direction3(10 + k, s.Seed, 0.85); continue; }
                // a chain runs along one great circle from its centre
                double a = (k - 3.5 + (Noise.Unit(k, 6, 0, s.Seed) - 0.5) * 0.8) * (0.17 + 0.08 * s.Size), wander = (Noise.Unit(k, 5, 0, s.Seed) - 0.5) * 0.26;
                double[] p = new double[3];
                for (int i = 0; i < 3; i++) p[i] = s.C[i] * Math.Cos(a) + s.E[i] * Math.Sin(a) + s.F[i] * wander;
                double l = Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]);
                s.Spots[k] = new[] { p[0] / l, p[1] / l, p[2] / l };
            }
            return s;
        }

        // ---- the colours and biomes a kind of world lends its landmarks ----
        sealed class Tones
        {
            public Colour Light, Dark, Accent;
            public int Cut, High, Low, Bright;
            public int Cap = -1;            // the biome of its polar ice, which landmarks leave in place
            public bool Molten;
        }

        static Tones TonesOf(string kind, Colour[] p)
        {
            Colour white = C(255, 255, 255);
            switch (kind)
            {
                case "Cratered": return new Tones { Light = p[2], Dark = Shade(p[1], 0.7), Accent = Mix(p[1], p[2], 0.5), Cut = 1, High = 0, Low = 1, Bright = 3, Cap = 4 };
                case "Dunes": return new Tones { Light = p[3], Dark = Shade(p[1], 0.45), Accent = p[2], Cut = 2, High = 3, Low = 1, Bright = 1, Cap = 4 };
                case "Frozen": return new Tones { Light = Mix(p[0], white, 0.55), Dark = p[3], Accent = p[2], Cut = 2, High = 3, Low = 0, Bright = 0 };
                case "Molten": return new Tones { Light = Mix(p[3], white, 0.3), Dark = Shade(p[0], 0.55), Accent = p[1], Cut = 1, High = 4, Low = 2, Bright = 3, Molten = true };
                case "Carbon": return new Tones { Light = p[2], Dark = Shade(p[3], 0.6), Accent = p[1], Cut = 3, High = 1, Low = 0, Bright = 2, Cap = 4 };
                default: return new Tones { Light = p[3], Dark = p[2], Accent = p[1], Cut = 1, High = 2, Low = 3, Bright = 3, Cap = 4 };
            }
        }

        // One landmark laid over the kind's own ground.
        static void Landmark(Site s, Tones t, double x, double y, double z, ref double h, ref Colour c, ref int biome)
        {
            int seed = s.Seed;
            switch (s.Mark)
            {
                case Mark.Rift:                 // one canyon thousands of kilometres long, with side gullies
                {
                    double away = Away(s.C, x, y, z);
                    if (away > 2.1) return;
                    double reach = Step(2.1, 1.2, away);
                    double d = Math.Abs(Dot(s.F, x, y, z) + Noise.Fbm(x * 5, y * 5, z * 5, 4, seed) * 0.10);
                    double wide = 0.035 + 0.035 * s.Size + 0.03 * Noise.Fbm(x * 3, y * 3, z * 3, 3, seed + 1);
                    if (d > wide * 4) return;
                    double deep = (1 - Step(wide * 0.45, wide, d)) * reach;
                    double side = (1 - Step(0.015, 0.07, Math.Abs(Noise.Gradient(x * 13, y * 13, z * 13, seed + 2)))) * Step(wide * 4, wide, d) * reach * (1 - deep);
                    h -= 0.30 * deep + 0.09 * side;
                    c = Mix(c, Mix(Shade(t.Dark, 0.65), t.Accent, 0.3 + 0.3 * Math.Sin(d * 380)), deep);
                    c = Mix(c, Shade(t.Dark, 0.9), side * 0.75);
                    if (deep > 0.4 || side > 0.6) biome = t.Cut;
                    return;
                }
                case Mark.Basin:                // one impact so big it has rings of mountains round it
                {
                    double size = 0.38 + 0.2 * s.Size, a = Away(s.C, x, y, z);
                    if (a > size * 1.8) return;
                    a += Noise.Fbm(x * 6, y * 6, z * 6, 4, seed) * 0.07;
                    double floor = Step(size, size * 0.72, a);
                    double broken = Clamp(0.65 + 1.4 * Noise.Fbm(x * 9, y * 9, z * 9, 3, seed + 1));
                    double inner = Math.Exp(-(a - size) * (a - size) / 0.0016) * broken;
                    double outer = Math.Exp(-(a - size * 1.45) * (a - size * 1.45) / 0.0010) * broken;
                    h += 0.20 * inner + 0.10 * outer - 0.20 * floor;
                    c = Mix(c, Mix(t.Dark, c, 0.2), floor);
                    c = Mix(c, t.Light, inner * 0.65 + outer * 0.45);
                    if (floor > 0.5) biome = t.Low; else if (inner > 0.5) biome = t.High;
                    return;
                }
                case Mark.Rays:                 // one young crater that threw bright streaks half across the world
                {
                    double a = Away(s.C, x, y, z), size = 0.06 + 0.035 * s.Size;
                    if (a > 2.0) return;
                    double u = Dot(s.E, x, y, z), v = Dot(s.F, x, y, z), flat = Math.Sqrt(u * u + v * v) + 1e-9;
                    double spoke = Noise.Gradient(u / flat * 9, v / flat * 9, a * 1.3, seed) + 0.4 * Noise.Gradient(u / flat * 23, v / flat * 23, a * 2.5, seed + 1);
                    double ray = Step(0.08, 0.42, spoke) * Step(1.9, 0.5, a) * Step(size, size * 1.8, a);
                    double halo = Step(size * 2.6, size * 1.1, a);
                    double bowl = Step(size, size * 0.7, a), rim = Math.Exp(-(a - size) * (a - size) / (size * size * 0.04));
                    h += 0.12 * rim - 0.16 * bowl;
                    c = Mix(c, t.Light, Clamp(ray * 0.72 + halo * 0.6 + rim * 0.55) * (1 - 0.5 * bowl));
                    if (halo > 0.5 || ray > 0.6) biome = t.Bright;
                    return;
                }
                case Mark.Halves:               // one side of the world unlike the other
                {
                    double side = Dot(s.C, x, y, z) + Noise.Fbm(x * 3.5, y * 3.5, z * 3.5, 6, seed) * 0.55;
                    double dark = Step(-0.04, 0.10, side);
                    if (!(dark > 0)) return;
                    h -= 0.07 * dark;
                    c = Mix(c, Mix(Shade(t.Dark, 0.75), Shade(c, 0.6), 0.3), dark * 0.85);
                    if (dark > 0.6) biome = t.Low;
                    return;
                }
                case Mark.Belt:                 // a mountain wall round its middle
                {
                    double[] axis = Cross(s.E, new double[] { 0.3, 1, 0.2 });
                    axis = Cross(axis, s.E);
                    double d = Math.Abs(Dot(axis, x, y, z) + Noise.Fbm(x * 4, y * 4, z * 4, 4, seed) * 0.07);
                    if (d > 0.16) return;
                    double wall = Math.Exp(-d * d / 0.0028) * Clamp(0.7 + 1.5 * Noise.Fbm(x * 2.5, y * 2.5, z * 2.5, 3, seed + 1));
                    double crags = Noise.Ridged(x * 16, y * 16, z * 16, 4, seed + 2);
                    h += wall * (0.14 + 0.22 * crags);
                    c = Mix(c, Mix(t.Accent, t.Light, crags), Clamp(wall * 1.1) * 0.8);
                    if (wall > 0.45) biome = t.High;
                    return;
                }
                case Mark.Volcano:              // one mountain that stands clear of everything
                {
                    double size = 0.34 + 0.14 * s.Size, a = Away(s.C, x, y, z);
                    if (a > size * 1.6) return;
                    a += Noise.Fbm(x * 7, y * 7, z * 7, 4, seed) * 0.05;
                    double u = Dot(s.E, x, y, z), v = Dot(s.F, x, y, z), flat = Math.Sqrt(u * u + v * v) + 1e-9;
                    double flow = Step(0.02, 0.30, Noise.Gradient(u / flat * 11, v / flat * 11, a * 5, seed + 1)) * Step(size * 1.5, size * 0.5, a);
                    double cone = Math.Pow(Clamp(1 - a / size), 1.4), mouth = Step(size * 0.17, size * 0.11, a);
                    h += 0.42 * cone - 0.14 * mouth + 0.015 * flow;
                    c = Mix(c, t.Accent, Step(size, size * 0.6, a) * 0.45);
                    c = Mix(c, t.Molten ? t.Accent : t.Dark, flow * (t.Molten ? 0.9 : 0.75));
                    // cold mountains wear a pale crown, which shows even where all else is soot
                    if (!t.Molten) c = Mix(c, t.Light, Step(size * 0.46, size * 0.20, a) * 0.6);
                    c = Mix(c, Shade(t.Dark, 0.5), mouth);
                    if (mouth > 0.5) biome = t.Low; else if (cone > 0.15) biome = t.High;
                    return;
                }
                case Mark.Chain:                // a string of volcanoes along one line
                {
                    for (int k = 0; k < s.Spots.Length; k++)
                    {
                        double size = 0.055 + 0.065 * Noise.Unit(k, 7, 0, seed);
                        double a = Away(s.Spots[k], x, y, z);
                        if (a > size * 2) continue;
                        a += Noise.Fbm(x * 18, y * 18, z * 18, 3, seed + k) * 0.02;
                        double cone = Math.Pow(Clamp(1 - a / size), 1.3), apron = Step(size * 1.9, size * 0.8, a), mouth = Step(size * 0.22, size * 0.12, a);
                        h += 0.26 * cone - 0.08 * mouth;
                        c = Mix(c, t.Dark, apron * 0.65);
                        c = Mix(c, t.Accent, Step(size * 0.8, size * 0.3, a) * 0.6);
                        c = Mix(c, t.Molten ? t.Accent : Shade(t.Dark, 0.5), mouth);
                        if (cone > 0.2) biome = t.High;
                    }
                    return;
                }
                case Mark.Spiral:               // ice cap cut by troughs that wind round the pole
                {
                    double a = Math.Acos(Clamp(y * s.Pole * 0.5 + 0.5) * 2 - 1);
                    if (a > 0.85) return;
                    double cap = Step(0.80, 0.62, a + Noise.Fbm(x * 8, y * 8, z * 8, 4, seed) * 0.16);
                    double turn = Math.Atan2(z, x);
                    double trough = Step(0.45, 0.95, Math.Sin(3 * turn + a * 26 + Noise.Fbm(x * 6, y * 6, z * 6, 4, seed + 1) * 5.5)) * Step(0.06, 0.16, a);
                    h += cap * (0.06 - 0.07 * trough);
                    c = Mix(c, t.Light, cap * 0.85);
                    c = Mix(c, Mix(t.Dark, t.Accent, 0.4), cap * trough * 0.8);
                    if (cap > 0.5) biome = t.Bright;
                    return;
                }
                case Mark.Stripes:              // long parallel cracks across one pole
                {
                    double a = Math.Acos(Clamp(y * s.Pole * 0.5 + 0.5) * 2 - 1);
                    if (a > 0.95) return;
                    double across = x * s.E[0] + z * s.E[2] + Noise.Fbm(x * 7, y * 7, z * 7, 4, seed) * 0.05;
                    double line = 0, halo = 0;
                    for (int k = -2; k <= 2; k++)
                    {
                        double d = Math.Abs(across - k * 0.17);
                        line = Math.Max(line, 1 - Step(0.010, 0.026, d));
                        halo = Math.Max(halo, 1 - Step(0.02, 0.07, d));
                    }
                    double reach = Step(0.95, 0.6, a);
                    line *= reach; halo *= reach;
                    h -= 0.07 * line;
                    c = Mix(c, t.Light, halo * 0.45);
                    c = Mix(c, Mix(t.Accent, C(70, 190, 210), 0.55), line);
                    if (line > 0.4) biome = t.Cut;
                    return;
                }
                case Mark.Dimples:              // ground covered in round pits with raised walls between
                {
                    double region = Step(-0.05, 0.25, Dot(s.C, x, y, z) + Noise.Fbm(x * 3, y * 3, z * 3, 4, seed) * 0.5);
                    if (!(region > 0)) return;
                    double f1, f2, id;
                    Noise.Cells(x * 9, y * 9, z * 9, seed + 1, out f1, out f2, out id);
                    double wall = (1 - Step(0.03, 0.22, f2 - f1)) * region, pit = Step(0.55, 0.15, f1) * region;
                    h += 0.07 * wall - 0.07 * pit;
                    c = Mix(c, t.Light, wall * 0.55);
                    c = Mix(c, t.Accent, pit * (0.3 + 0.4 * id));
                    if (pit > 0.5) biome = t.Low;
                    return;
                }
                case Mark.Polygons:             // the ground cracked into great flags
                {
                    double region = Step(-0.25, 0.15, Noise.Fbm(x * 1.5, y * 1.5, z * 1.5, 4, seed));
                    if (!(region > 0)) return;
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 3.0, 0.07, seed);
                    double f1, f2, id;
                    Noise.Cells(px * 12, py * 12, pz * 12, seed + 1, out f1, out f2, out id);
                    double crack = (1 - Step(0.02, 0.11, f2 - f1)) * region;
                    h -= 0.035 * crack;
                    c = Shade(c, 1 + (id - 0.5) * 0.28 * region);
                    c = Mix(c, Shade(t.Dark, 0.8), crack * 0.85);
                    if (crack > 0.5) biome = t.Cut;
                    return;
                }
                case Mark.Swirls:               // pale curls, as dust lies along an old magnetic field
                {
                    double region = Step(-0.15, 0.30, Dot(s.C, x, y, z) + Noise.Fbm(x * 2, y * 2, z * 2, 3, seed) * 0.6);
                    if (!(region > 0)) return;
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 2.4, 0.55, seed + 1);
                    double band = Math.Sin(Noise.Fbm(px * 2.6, py * 2.6, pz * 2.6, 3, seed + 2) * 34);
                    double curl = Step(0.35, 0.95, band) * region, shadow = Step(0.35, 0.95, -band) * region;
                    c = Mix(c, t.Light, curl * 0.55);
                    c = Mix(c, t.Dark, shadow * 0.22);
                    if (curl > 0.6) biome = t.Bright;
                    return;
                }
                case Mark.Streaks:              // long tails of blown dust, all lying east to west
                {
                    double region = Step(0.95, 0.45, Math.Abs(y - (s.C[1] * 0.4)));
                    if (!(region > 0)) return;
                    double streak = Noise.Fbm(x * 5, y * 46, z * 5, 3, seed);
                    double dark = Step(0.10, 0.38, streak) * region, pale = Step(0.14, 0.40, -streak) * region;
                    c = Mix(c, t.Dark, dark * 0.75);
                    c = Mix(c, t.Light, pale * 0.55);
                    return;
                }
                case Mark.Rings:                // a great many fine ridges, one inside another, round one spot
                {
                    double a = Away(s.C, x, y, z), size = 0.75 + 0.35 * s.Size;
                    if (a > size) return;
                    double wavy = a + Noise.Fbm(x * 6, y * 6, z * 6, 5, seed) * 0.11;
                    double fade = Step(size, size * 0.25, a);
                    // unevenly spaced, and broken: some stretches of a ring are gone
                    double whole = Clamp(0.55 + 2.6 * Noise.Fbm(x * 7, y * 7, z * 7, 4, seed + 1));
                    double spacing = wavy / 0.085 + 0.9 * Math.Sin(wavy * 11);
                    double ridge = Step(0.45, 0.95, Math.Cos(spacing * 2 * Math.PI)) * fade * whole * Step(0.08, 0.16, a);
                    double heart = Step(0.17, 0.08, wavy);
                    h += 0.06 * ridge - 0.05 * heart;
                    c = Mix(c, t.Light, ridge * 0.75 + heart * 0.85);
                    if (heart > 0.5) biome = t.Bright; else if (ridge > 0.6) biome = t.High;
                    return;
                }
                case Mark.Plain:                // one smooth pale lowland with a lobed shore, its floor turning over slowly
                {
                    double a = Away(s.C, x, y, z);
                    if (a > 1.1) return;
                    double turn = Math.Atan2(Dot(s.F, x, y, z), Dot(s.E, x, y, z));
                    double shore = (0.48 + 0.16 * s.Size) * (1 + 0.22 * Math.Sin(2 * turn + seed) + 0.12 * Math.Sin(3 * turn))
                                   + Noise.Fbm(x * 6, y * 6, z * 6, 6, seed) * 0.34;
                    double inside = Step(shore + 0.04, shore - 0.04, a);
                    if (!(inside > 0)) return;
                    double f1, f2, id;
                    Noise.Cells(x * 13, y * 13, z * 13, seed + 1, out f1, out f2, out id);
                    double seam = 1 - Step(0.02, 0.12, f2 - f1);
                    h += (0.36 - h) * inside * 0.9 - seam * 0.018 * inside;
                    c = Mix(c, Mix(Shade(t.Light, 0.92 + 0.14 * id), t.Accent, seam * 0.4), inside * 0.8);
                    if (inside > 0.5) biome = t.Low;
                    return;
                }
                case Mark.Scarps:               // long curved cliffs where the world shrank
                {
                    for (int k = 0; k < s.Spots.Length; k++)
                    {
                        double size = 0.22 + 0.34 * Noise.Unit(k, 7, 0, seed);
                        double a = Away(s.Spots[k], x, y, z) + Noise.Fbm(x * 9, y * 9, z * 9, 3, seed + k) * 0.035;
                        double d = a - size;
                        if (Math.Abs(d) > 0.14) continue;
                        double[] e = Cross(s.Spots[k], new double[] { 0, 1, 0 }), f = Cross(s.Spots[k], e);
                        double turn = Math.Atan2(Dot(f, x, y, z), Dot(e, x, y, z));
                        double arc = Step(0.15, 0.75, Math.Cos(turn - Noise.Unit(k, 8, 0, seed) * 2 * Math.PI));
                        if (!(arc > 0)) continue;
                        double raised = Step(0.006, -0.006, d) * Step(-0.14, -0.02, d);
                        double face = Math.Exp(-d * d / 0.00014);
                        h += 0.13 * raised * arc;
                        c = Mix(c, t.Light, face * arc * 0.38);
                        c = Mix(c, t.Dark, Math.Exp(-(d - 0.020) * (d - 0.020) / 0.00026) * arc * 0.55);
                        if (face * arc > 0.5) biome = t.High;
                    }
                    return;
                }
                case Mark.Maria:                // wide dark floods of old lava, wrinkled
                {
                    double ragged = Noise.Fbm(x * 5, y * 5, z * 5, 5, seed) * 0.22, inside = 0;
                    for (int k = 0; k < s.Spots.Length; k++)
                    {
                        double size = 0.16 + 0.30 * Noise.Unit(k, 7, 0, seed);
                        double a = Away(s.Spots[k], x, y, z) + ragged;
                        inside = Math.Max(inside, Step(size + 0.02, size - 0.02, a));
                    }
                    if (!(inside > 0)) return;
                    double wrinkle = (1 - Step(0.01, 0.06, Math.Abs(Noise.Gradient(x * 9, y * 9, z * 9, seed + 1)))) * inside;
                    h += (0.40 - h) * inside * 0.75 + 0.035 * wrinkle;
                    c = Mix(c, Shade(t.Dark, 0.9), inside * 0.82);
                    c = Mix(c, t.Accent, wrinkle * 0.4);
                    if (inside > 0.5) biome = t.Low;
                    return;
                }
                case Mark.Maze:                 // a country of canyons crossing one another
                {
                    double a = Away(s.C, x, y, z);
                    if (a > 1.05) return;
                    double region = Step(0.85, 0.55, a + Noise.Fbm(x * 4, y * 4, z * 4, 4, seed) * 0.3);
                    if (!(region > 0)) return;
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 4.0, 0.08, seed + 1);
                    double f1, f2, id;
                    Noise.Cells(px * 10, py * 10, pz * 10, seed + 2, out f1, out f2, out id);
                    double cut = (1 - Step(0.05, 0.20, f2 - f1)) * region;
                    h += region * 0.05 - 0.19 * cut;
                    c = Mix(c, t.Accent, region * (1 - cut) * 0.35);
                    c = Mix(c, Shade(t.Dark, 0.7), cut * 0.9);
                    if (cut > 0.5) biome = t.Cut; else if (region > 0.5) biome = t.High;
                    return;
                }
                case Mark.Patches:              // provinces of other minerals
                {
                    double one = Step(0.05, 0.14, Noise.Fbm(x * 2.2, y * 2.2, z * 2.2, 6, seed));
                    double two = Step(0.09, 0.18, Noise.Fbm(x * 3.1 + 7, y * 3.1, z * 3.1, 6, seed + 1));
                    Colour first = new Colour(c.G * 0.55 + t.Accent.B * 0.45, c.B * 0.55 + t.Accent.R * 0.45, c.R * 0.55 + t.Accent.G * 0.45);
                    c = Mix(c, first, one * 0.75);
                    c = Mix(c, Mix(t.Light, t.Accent, 0.5), two * 0.7);
                    return;
                }
                case Mark.Coronae:              // round blisters with a ridge and a moat
                {
                    for (int k = 0; k < s.Spots.Length; k++)
                    {
                        double size = 0.09 + 0.13 * Noise.Unit(k, 7, 0, seed);
                        double a = Away(s.Spots[k], x, y, z);
                        if (a > size * 1.6) continue;
                        double d = a / size + Noise.Fbm(x * 14, y * 14, z * 14, 3, seed + k) * 0.14;
                        double ridge = Math.Exp(-(d - 1) * (d - 1) / 0.012), moat = Math.Exp(-(d - 1.27) * (d - 1.27) / 0.012);
                        double second = Math.Exp(-(d - 0.66) * (d - 0.66) / 0.006), dome = Step(0.6, 0.1, d);
                        h += 0.10 * ridge + 0.05 * second + 0.04 * dome - 0.07 * moat;
                        c = Mix(c, t.Light, ridge * 0.7 + second * 0.45);
                        c = Mix(c, t.Dark, moat * 0.75);
                        c = Mix(c, t.Accent, dome * 0.35);
                        if (ridge > 0.5) biome = t.High;
                    }
                    return;
                }
                case Mark.Tesserae:             // highlands folded two ways into a basket weave
                {
                    double region = Step(0.0, 0.16, Noise.Fbm(x * 1.7, y * 1.7, z * 1.7, 5, seed) + 0.25 * Dot(s.C, x, y, z));
                    if (!(region > 0)) return;
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 5.0, 0.13, seed + 1);
                    double bend = Noise.Fbm(x * 7, y * 7, z * 7, 4, seed + 2) * 9;
                    double one = Step(0.35, 1.0, Math.Sin(Dot(s.E, px, py, pz) * 62 + bend)) * Clamp(0.5 + 2.2 * Noise.Fbm(x * 5, y * 5, z * 5, 3, seed + 3));
                    double two = Step(0.35, 1.0, Math.Sin(Dot(s.F, px, py, pz) * 97 - bend)) * Clamp(0.5 - 2.2 * Noise.Fbm(x * 5, y * 5, z * 5, 3, seed + 3));
                    double ridge = Math.Max(one, two) * region;
                    h += region * 0.09 + 0.045 * ridge;
                    c = Mix(c, t.Accent, region * 0.4);
                    c = Mix(c, t.Light, ridge * 0.45);
                    if (region > 0.5) biome = t.High;
                    return;
                }
                case Mark.Rivers:               // winding valleys and their branches (of fire, where the ground is molten)
                {
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 3.2, 0.22, seed);
                    double main = Math.Abs(Noise.Fbm(px * 2.6, py * 2.6, pz * 2.6, 3, seed + 1));
                    double branch = Math.Abs(Noise.Fbm(px * 7, py * 7, pz * 7, 2, seed + 2));
                    double wet = Step(-0.1, 0.15, Noise.Fbm(x * 1.6, y * 1.6, z * 1.6, 3, seed + 3));
                    double bed = Math.Max(1 - Step(0.010, 0.030, main), (1 - Step(0.008, 0.028, branch)) * Step(0.14, 0.03, main)) * wet;
                    if (!(bed > 0)) return;
                    h -= 0.06 * bed;
                    c = Mix(c, t.Molten ? Mix(t.Accent, C(255, 236, 160), Step(0.6, 1.0, bed) * 0.5) : Mix(Shade(t.Dark, 0.75), t.Accent, 0.15), bed * 0.92);
                    if (bed > 0.5) biome = t.Cut;
                    return;
                }
                case Mark.Chaos:                // a broken country of tilted blocks
                {
                    double a = Away(s.C, x, y, z);
                    if (a > 1.2) return;
                    double region = Step(0.95, 0.7, a + Noise.Fbm(x * 4, y * 4, z * 4, 4, seed) * 0.35);
                    if (!(region > 0)) return;
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 5.0, 0.06, seed + 1);
                    double f1, f2, id;
                    Noise.Cells(px * 11, py * 11, pz * 11, seed + 2, out f1, out f2, out id);
                    double gap = 1 - Step(0.03, 0.18, f2 - f1);
                    h += region * ((id - 0.5) * 0.18 - gap * 0.08);
                    c = Mix(c, Mix(t.Accent, t.Light, id), region * 0.65);
                    c = Mix(c, t.Dark, region * gap * 0.85);
                    if (region > 0.5) biome = t.Cut;
                    return;
                }
                case Mark.Grooves:              // swaths of parallel grooves, each running its own way
                {
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 2.0, 0.16, seed);
                    double f1, f2, id;
                    Noise.Cells(px * 2.4, py * 2.4, pz * 2.4, seed + 1, out f1, out f2, out id);
                    if (id > 0.55) return;
                    double[] run = Direction3((int)(id * 4096), seed + 2, 1.0);
                    double swath = Step(0.03, 0.14, f2 - f1);
                    double bent = Dot(run, px, py, pz) * 105 + Noise.Fbm(x * 9, y * 9, z * 9, 4, seed + 3) * 11;
                    double line = Math.Sin(bent) * Clamp(0.65 + 2.0 * Noise.Fbm(x * 7, y * 7, z * 7, 3, seed + 4));
                    h += 0.022 * line * swath;
                    c = Mix(c, t.Light, swath * 0.28);
                    c = Mix(c, t.Accent, swath * Step(0.1, 0.9, line) * 0.55);
                    if (swath > 0.5) biome = t.High;
                    return;
                }
                case Mark.Geysers:              // dark fans of soot fallen from vents near one pole
                {
                    double lat = y * s.Pole;
                    if (lat < 0.05) return;
                    double region = Step(0.05, 0.4, lat);
                    double f1, f2, id;
                    // stretched east to west, so each fall is a fan and not a dot
                    Noise.Cells(x * 7, y * 17, z * 7, seed, out f1, out f2, out id);
                    if (id > 0.45) return;
                    double fan = Step(0.62, 0.2, f1 + Noise.Fbm(x * 30, y * 30, z * 30, 3, seed + 1) * 0.35) * region;
                    c = Mix(c, Shade(t.Dark, 0.55), fan * 0.92);
                    if (fan > 0.5) biome = t.Cut;
                    return;
                }
            }
        }

        // The kind's ground with the world's landmarks on it.
        static Sampler Marked(string kind, Colour[] palette, Signature signature, int seed, Sampler ground)
        {
            if (signature.Marks.Length == 0) return ground;
            Site[] sites = new Site[signature.Marks.Length];
            for (int i = 0; i < sites.Length; i++) sites[i] = Place(signature.Marks[i], seed);
            Tones tones = TonesOf(kind, palette);
            return delegate(double x, double y, double z)
            {
                SurfacePoint at = ground(x, y, z);
                double h = at.Height;
                Colour c = new Colour(at.R, at.G, at.B);
                int biome = at.Biome;
                bool ice = tones.Cap >= 0 && biome == tones.Cap;
                foreach (Site s in sites) Landmark(s, tones, x, y, z, ref h, ref c, ref biome);
                if (ice)
                {
                    c = Mix(c, new Colour(at.R, at.G, at.B), 0.75);
                    biome = tones.Cap;
                }
                return Point(h, c, biome);
            };
        }

        // ---- the living worlds' maps of land and sea ----
        // continent: the kind's own noise, -1..1 or so. Returns it reshaped: above zero is land.
        static double Shaped(Geography land, double continent, double x, double y, double z, double px, double py, double pz, int seed)
        {
            double[] c = Direction3(0, seed + 900, 0.35);
            switch (land)
            {
                case Geography.Supercontinent:          // one land, one ocean
                {
                    double a = Math.Acos(Math.Max(-1, Math.Min(1, c[0] * px + c[1] * py + c[2] * pz)));
                    return continent * 0.55 + 0.42 * (Step(1.75, 0.65, a) * 2 - 1);
                }
                case Geography.Archipelago:             // arcs of islands, nothing large
                {
                    double small = Noise.Fbm(px * 6.5, py * 6.5, pz * 6.5, 6, seed + 901);
                    double arcs = 1 - Math.Abs(Noise.Gradient(px * 2.3, py * 2.3, pz * 2.3, seed + 902)) * 3.2;
                    return small * 0.75 + Math.Max(0, arcs) * 0.42 - 0.25;
                }
                case Geography.Twins:                   // two great lands facing one another
                {
                    double d = c[0] * px + c[1] * py + c[2] * pz;
                    return continent * 0.6 + (Math.Abs(d) - 0.62) * 0.9;
                }
                case Geography.RingSea:                 // a round sea as wide as a continent, land about it
                {
                    double a = Math.Acos(Math.Max(-1, Math.Min(1, c[0] * px + c[1] * py + c[2] * pz)));
                    double ring = Step(0.45, 0.70, a) * Step(2.0, 1.35, a);
                    return continent * 0.45 + ring * 0.55 - 0.27;
                }
                case Geography.EquatorBelt:             // land round the middle, open water at both ends
                    return continent * 0.6 + 0.30 - Math.Abs(py) * 1.05;
                case Geography.PolarLands:              // land at both ends, a broad ocean between
                    return continent * 0.6 + Math.Abs(py) * 0.95 - 0.48;
                case Geography.Strips:                  // long lands running pole to pole
                {
                    double turn = Math.Atan2(pz, px);
                    return continent * 0.5 + 0.30 * Math.Sin(3 * turn + py * 2.2) - 0.02;
                }
                case Geography.Lakelands:               // mostly land, dotted with inland seas
                {
                    double f1, f2, id;
                    Noise.Cells(px * 4.5, py * 4.5, pz * 4.5, seed + 903, out f1, out f2, out id);
                    double lake = id < 0.42 ? Step(0.62, 0.18, f1) : 0;
                    return continent * 0.45 + 0.17 - lake * 0.6;
                }
                case Geography.Crescent:                // one great curved land, horns reaching round a deep bay
                {
                    double[] side = Cross(c, new double[] { 0, 1, 0 });
                    double a = Math.Acos(Math.Max(-1, Math.Min(1, c[0] * px + c[1] * py + c[2] * pz)));
                    double bx = c[0] * Math.Cos(0.7) + side[0] * Math.Sin(0.7), by = c[1] * Math.Cos(0.7) + side[1] * Math.Sin(0.7),
                           bz = c[2] * Math.Cos(0.7) + side[2] * Math.Sin(0.7);
                    double b = Math.Acos(Math.Max(-1, Math.Min(1, bx * px + by * py + bz * pz)));
                    double moon = Math.Min(Step(1.55, 1.15, a), Step(0.62, 0.98, b));   // inside the wide circle, outside the narrow
                    return continent * 0.5 + moon * 0.66 - 0.31;
                }
                default: return continent;
            }
        }
    }
}
