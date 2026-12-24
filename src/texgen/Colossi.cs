using System;
using System.Collections.Generic;

// The giants: one to a world, 40 to 120 m tall, kilometres apart. Sixteen families for the worlds of stone, ice and crystal,
// each world with its own settings and seed, and one single design for each living world. Size is how high they stand
// (about: a broken edge or a leaning tip can come out a little under or over).
// Some are in two parts of different stuff (a geode's rind and its crystals, a tree's wood and its leaves): part 0 and
// part 1, two models that stand in the same place.
namespace PhoenixTex
{
    public static class Colossi
    {
        static double R(int seed, int k) { return Noise.Unit(k, 91, 13, seed); }
        static Vec Way(double angle, double radius) { return new Vec(Math.Cos(angle) * radius, 0, Math.Sin(angle) * radius); }
        static Vec Up(double y) { return new Vec(0, y, 0); }
        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static double Ease(double v) { v = Clamp(v); return v * v * (3 - 2 * v); }
        static double Mix(double a, double b, double t) { return a + (b - a) * t; }
        static int Pick(int lod, int close, int middle, int far) { return lod == 2 ? close : lod == 1 ? middle : far; }

        // how far below the ground a giant's foot goes: it stands upright on a slope, and is wide
        public static double Deep(double size) { return 0.10 * size + 2; }

        public static bool Is(Shape kind) { return kind >= Shape.Cluster; }

        // painted as wood, shell and leaf, not as stone
        public static bool Living(Shape kind) { return kind >= Shape.Canopy; }

        // Those that would look wrong leaning. The others lie with the ground they stand on, which keeps every piece on it.
        public static bool Upright(Shape kind)
        {
            return Living(kind) || kind == Shape.Terraces || kind == Shape.Balanced || kind == Shape.Ring || kind == Shape.Crown || kind == Shape.Sails || kind == Shape.Tusks;
        }

        // How deep something that far out has to go: the ground is not quite level even under those that lie with it.
        static double Sunk(double away) { return 0.6 + 0.07 * away; }

        // how much of a crystal is under the ground, so that all of its foot is
        static double Buried(Vec at, Vec axis, double radius, double least)
        {
            axis = axis.Unit;
            double lift = radius * 1.35 * Math.Sqrt(Math.Max(0, 1 - axis.Y * axis.Y));       // how far one side of a leaning foot comes up
            return Math.Max(least, (at.Y + Sunk(Math.Sqrt(at.X * at.X + at.Z * at.Z)) + lift) / Math.Max(0.35, axis.Y));
        }

        // What stands lower than this (metres) a craft can roll through: such pieces are only in the model seen from near.
        public const double Solid = 1.8;

        public static bool TwoParts(Shape kind) { return kind == Shape.Geode || kind == Shape.Split || Living(kind); }

        // faces meeting at less than this many degrees are shaded as one rounded surface
        public static double Crease(Shape kind)
        {
            switch (kind)
            {
                case Shape.Cluster: case Shape.Fan: case Shape.Hopper: case Shape.Diamond: case Shape.Organ: return 20;
                case Shape.Rose: return 25;
                case Shape.Fin: case Shape.Balanced: case Shape.Ring: return 38;
                case Shape.Split: return 30;
            }
            return 55;
        }

        public static Model Build(ShapeSpec s, int lod)
        {
            Model m = new Model();
            // metres to one repeat of the picture: near enough to stay sharp at a giant's foot
            m.Tile = Living(s.Kind) ? 9 : s.Kind == Shape.Hopper ? 16 : s.Kind == Shape.Diamond || s.Kind == Shape.Cluster || s.Kind == Shape.Fan || s.Kind == Shape.Twist || s.Kind == Shape.Split && s.Part == 1 ? 27 : 13;
            switch (s.Kind)
            {
                case Shape.Cluster: Cluster(m, s, lod); break;
                case Shape.Geode: if (s.Part == 0) Rind(m, s, lod); else GeodeCrystals(m, s, lod); break;
                case Shape.Fan: Fan(m, s, lod); break;
                case Shape.Wave: Wave(m, s, lod); break;
                case Shape.Sails: Sails(m, s, lod); break;
                case Shape.Tusks: Tusks(m, s, lod); break;
                case Shape.Twist: Twist(m, s, lod); break;
                case Shape.Crown: Crown(m, s, lod); break;
                case Shape.Fin: Fin(m, s, lod); break;
                case Shape.Balanced: Balanced(m, s, lod); break;
                case Shape.Ring: Ring(m, s, lod); break;
                case Shape.Hopper: Hopper(m, s, lod); break;
                case Shape.Diamond: Diamond(m, s, lod); break;
                case Shape.Organ: Organ(m, s, lod); break;
                case Shape.Terraces: Terraces(m, s, lod); break;
                case Shape.Rose: Rose(m, s, lod); break;
                case Shape.Split: if (s.Part == 0) Split(m, s, lod); else SplitCurtain(m, s, lod); break;
                case Shape.Canopy: Canopy(m, s, lod); break;
                case Shape.Ammonite: Ammonite(m, s, lod); break;
                case Shape.Sequoia: Sequoia(m, s, lod); break;
                case Shape.Banyan: Banyan(m, s, lod); break;
                case Shape.Lantern: Lantern(m, s, lod); break;
                case Shape.Toadstool: Toadstool(m, s, lod); break;
                case Shape.Kelp: Kelp(m, s, lod); break;
                case Shape.Fiddlehead: Fiddlehead(m, s, lod); break;
                case Shape.Turret: Turret(m, s, lod); break;
                case Shape.Blossom: Blossom(m, s, lod); break;
                default: throw new ArgumentException("not a giant: " + s.Kind);
            }
            if (lod == 1 && s.Part == 0) Anchor(m);
            m.Grain = new Vec(0, 0, 0);
            m.Smooth(Crease(s.Kind));
            return m;
        }

        // Parallax keeps a giant solid while a craft's root part is no farther from its foot than the farthest corner of the
        // middle model. That corner is the top itself, so a craft standing there was out of reach and sank in. A small stone
        // deep under the foot, never seen, puts that corner farther off than any craft on top.
        public const double Beyond = 16;

        static void Anchor(Model m)
        {
            double far = 0;
            foreach (Vec p in m.Points) far = Math.Max(far, p.Length);
            double y = -(far + Beyond), r = 0.4;
            Vec a = Up(y), b = Way(0, r) + Up(y + r), c = Way(2.0944, r) + Up(y + r), d = Way(4.18879, r) + Up(y + r);
            m.Solid(new List<Vec> { b, d, c, a, b, c, a, c, d, a, d, b });
        }

        // ---- ways to make a closed skin ----

        // loops of as many points each, sewn together and closed at both ends
        static void Loops(Model m, Vec[][] rows)
        {
            List<Vec> t = new List<Vec>();
            int n = rows[0].Length, last = rows.Length - 1;
            for (int k = 0; k < last; k++)
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    Four(t, rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]);
                }
            Vec low = Middle(rows[0]), high = Middle(rows[last]);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                t.Add(rows[0][j]); t.Add(rows[0][i]); t.Add(low);
                t.Add(rows[last][i]); t.Add(rows[last][j]); t.Add(high);
            }
            m.Solid(t);
        }

        static Vec Middle(Vec[] ring)
        {
            Vec sum = new Vec(0, 0, 0);
            foreach (Vec p in ring) sum = sum + p;
            return sum * (1.0 / ring.Length);
        }

        static void Four(List<Vec> t, Vec a, Vec b, Vec c, Vec d)
        {
            t.Add(a); t.Add(b); t.Add(c);
            t.Add(a); t.Add(c); t.Add(d);
        }

        // rings round a line that need not be straight: its middle, its height and how wide it is each way round
        static void Lathe(Model m, int rows, int sides, Func<double, Vec> middle, Func<double, double, double> radius)
        {
            Vec[][] rings = new Vec[rows + 1][];
            for (int k = 0; k <= rows; k++)
            {
                double t = k / (double)rows;
                Vec c = middle(t);
                rings[k] = new Vec[sides];
                for (int i = 0; i < sides; i++) { double a = 2 * Math.PI * i / sides; rings[k][i] = c + Way(a, radius(t, a)); }
            }
            Loops(m, rings);
        }

        // a horn, root or stalk along a path; shape(t, angle): how far out its skin is there, as a share of the radius
        static void Horn(Model m, Vec[] path, Func<double, double> radius, int sides, Func<double, double, double> shape)
        {
            Vec[][] rings = new Vec[path.Length][];
            Vec side, other;
            Frame((path[1] - path[0]).Unit, out side, out other);
            for (int k = 0; k < path.Length; k++)
            {
                double t = k / (path.Length - 1.0);
                Vec axis = (path[Math.Min(path.Length - 1, k + 1)] - path[Math.Max(0, k - 1)]).Unit;
                side = (side - axis * Vec.Dot(side, axis)).Unit;
                other = Vec.Cross(side, axis).Unit;
                double r = Math.Max(0.02, radius(t));
                rings[k] = new Vec[sides];
                for (int i = 0; i < sides; i++)
                {
                    double a = 2 * Math.PI * i / sides;
                    rings[k][i] = path[k] + (side * Math.Cos(a) + other * Math.Sin(a)) * (r * (shape == null ? 1 : shape(t, a)));
                }
            }
            Loops(m, rings);
        }

        static Vec[] Path(int parts, Func<double, Vec> at)
        {
            Vec[] p = new Vec[parts + 1];
            for (int i = 0; i <= parts; i++) p[i] = at(i / (double)parts);
            return p;
        }

        static void Frame(Vec axis, out Vec side, out Vec other)
        {
            side = Vec.Cross(axis, Math.Abs(axis.Y) < 0.9 ? new Vec(0, 1, 0) : new Vec(1, 0, 0)).Unit;
            other = Vec.Cross(side, axis).Unit;
        }

        // a sheet with some thickness: at(u, v) for u from -1 to 1 and v from 0 to 1, half(u, v) its half thickness
        static void Sheet(Model m, Func<double, double, Vec> at, Func<double, double, double> half, int nu, int nv)
        {
            Vec[,] f = new Vec[nu + 1, nv + 1], b = new Vec[nu + 1, nv + 1];
            for (int i = 0; i <= nu; i++)
                for (int j = 0; j <= nv; j++)
                {
                    double u = 2.0 * i / nu - 1, v = j / (double)nv, e = 1e-3;
                    Vec along = at(Math.Min(1, u + e), v) - at(Math.Max(-1, u - e), v), up = at(u, Math.Min(1, v + e)) - at(u, Math.Max(0, v - e));
                    Vec n = Vec.Cross(along, up).Unit, p = at(u, v);
                    double h = Math.Max(0.02, half(u, v));
                    f[i, j] = p + n * h;
                    b[i, j] = p - n * h;
                }
            List<Vec> t = new List<Vec>();
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                {
                    Four(t, f[i, j], f[i + 1, j], f[i + 1, j + 1], f[i, j + 1]);
                    Four(t, b[i, j], b[i, j + 1], b[i + 1, j + 1], b[i + 1, j]);
                }
            for (int i = 0; i < nu; i++)
            {
                Four(t, f[i + 1, 0], f[i, 0], b[i, 0], b[i + 1, 0]);
                Four(t, f[i, nv], f[i + 1, nv], b[i + 1, nv], b[i, nv]);
            }
            for (int j = 0; j < nv; j++)
            {
                Four(t, f[nu, j + 1], f[nu, j], b[nu, j], b[nu, j + 1]);
                Four(t, f[0, j], f[0, j + 1], b[0, j + 1], b[0, j]);
            }
            m.Solid(t);
        }

        // A crystal: flat sides at even turns but uneven distances, as grown crystals have them, and a slanting point whose
        // facets are of different sizes. flat: how thin it is one way (1: as thick as wide).
        static void Gem(Model m, Vec foot, Vec axis, Vec wide, double radius, double length, int sides, double tip, double flat, int seed)
        {
            axis = axis.Unit;
            Vec side = (wide - axis * Vec.Dot(wide, axis));
            Vec other;
            if (side.Length < 1e-3) Frame(axis, out side, out other);
            side = side.Unit;
            other = Vec.Cross(side, axis).Unit;
            double[] off = new double[sides];
            for (int i = 0; i < sides; i++) off[i] = radius * (0.80 + 0.35 * R(seed, i));
            double lean = 0.55 * R(seed, 21), way = 6.283 * R(seed, 22), px = Math.Cos(way) * lean * radius, py = Math.Sin(way) * lean * radius;
            Vec[] low = new Vec[sides], high = new Vec[sides];
            for (int i = 0; i < sides; i++)
            {
                // where two neighbouring sides meet
                double a = 2 * Math.PI * i / sides, b = 2 * Math.PI * (i + 1) / sides, da = off[i], db = off[(i + 1) % sides], sin = Math.Sin(b - a);
                double x = (da * Math.Sin(b) - db * Math.Sin(a)) / sin, y = (db * Math.Cos(a) - da * Math.Cos(b)) / sin;
                double slope = Math.Sqrt((x * 0.88 - px) * (x * 0.88 - px) + (y * 0.88 - py) * (y * 0.88 - py)) / radius;
                low[i] = foot + side * x + other * (y * flat);
                high[i] = foot + side * (x * 0.88) + other * (y * 0.88 * flat) + axis * (length - tip * slope * (0.85 + 0.3 * R(seed, i + 30)));
            }
            Vec point = foot + side * px + other * (py * flat) + axis * length;
            List<Vec> t = new List<Vec>();
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Four(t, low[i], low[j], high[j], high[i]);
                t.Add(low[j]); t.Add(low[i]); t.Add(foot);
                t.Add(high[i]); t.Add(high[j]); t.Add(point);
            }
            m.Grain = axis;
            m.Solid(t);
        }

        // little crystals round a giant's foot, all leaning outwards, thickest near it
        static void Skirt(Model m, ShapeSpec s, int count, double from, double to, double size, int lod)
        {
            if (lod == 0) count = 0;
            // the middle level is also what a craft runs into: it leaves out the smallest and moves none
            for (int k = 0; k < count; k++)
            {
                int spray = k / 5;                     // five from each root
                double q = (spray + 0.5) / Math.Max(1, count / 5), a = spray * 2.39996 + 0.5 * R(s.Seed, spray + 900), away = Mix(from, to, Math.Sqrt(q)) * (0.85 + 0.3 * R(s.Seed, spray + 1000));
                double h = size * (1.25 - 0.70 * q) * (k % 5 == 0 ? 1 : 0.35 + 0.45 * R(s.Seed, k + 1100));
                if (lod == 1 && h < Solid) continue;
                double lean = k % 5 == 0 ? 0.25 : 0.45 + 0.7 * R(s.Seed, k + 1200), b = a + k * 1.2566;
                Vec axis = (Way(b, lean) + Way(a, 0.3) + Up(1)).Unit;
                double buried = Buried(Way(a, away), axis, h * 0.17, h * 0.25);
                Gem(m, Way(a, away) - axis * buried, axis, Way(b + 1.6, 1), h * 0.17, h + buried, lod == 2 ? 6 : 4, h * 0.22, 0.85, s.Seed + k * 7 + 3000);
            }
        }

        // ---- carved shapes ----
        static readonly Dictionary<string, Carving[]> carved = new Dictionary<string, Carving[]>();

        // the same shape at all three levels: cut out once, finely, and thinned further for each
        static void Carved(Model m, ShapeSpec s, int lod, Func<Vec, double> field, Vec low, Vec high, double cell, int close = 5600, int middle = 1700, int far = 420, double pieces = 1)
        {
            string key = s.Kind + "," + s.Size.ToString("R") + "," + s.A.ToString("R") + "," + s.B.ToString("R") + "," + s.C.ToString("R") + "," + s.Seed + "," + s.Part;
            Carving[] all;
            object gate;
            lock (carved)
            {
                if (!carved.TryGetValue(key, out all)) carved[key] = all = new Carving[3];
                gate = all;
            }
            lock (gate)
            {
                if (all[0] == null)
                {
                    Carving c = Carving.Of(field, low, high, cell);
                    c.DropCrumbs(pieces);
                    c.Reduce(close);
                    Carving c1 = c.Copy();
                    c1.Reduce(middle);
                    Carving c0 = c1.Copy();
                    c0.Reduce(far);
                    all[2] = c; all[1] = c1; all[0] = c0;
                }
            }
            List<Vec> t = new List<Vec>();
            foreach (int i in all[lod].Triangles) t.Add(all[lod].Points[i]);
            m.Solid(t);
        }

        static double Join(double a, double b, double k) { double h = Math.Max(k - Math.Abs(a - b), 0) / k; return Math.Min(a, b) - h * h * k * 0.25; }
        static double Meet(double a, double b, double k) { return -Join(-a, -b, k); }

        static double Egg(Vec p, Vec c, double rx, double ry, double rz)
        {
            double x = (p.X - c.X) / rx, y = (p.Y - c.Y) / ry, z = (p.Z - c.Z) / rz, k = Math.Sqrt(x * x + y * y + z * z);
            double l = Math.Sqrt(x * x / (rx * rx) + y * y / (ry * ry) + z * z / (rz * rz));
            return l < 1e-9 ? -Math.Min(rx, Math.Min(ry, rz)) : k * (k - 1) / l;
        }

        // beds of rock one on another, some hard and standing out, some soft and worn back: -0.5 to 0.5 by height
        static double Beds(double y, double thick, int seed)
        {
            double l = y / thick, i = Math.Floor(l), f = l - i;
            double a = Noise.Unit((int)i, 5, 9, seed), b = Noise.Unit((int)i + 1, 5, 9, seed);
            return Mix(a, b, Ease((f - 0.35) / 0.3)) - 0.5;
        }

        static double Worn(Vec p, double size, int octaves, int seed) { return Noise.Fbm(p.X / size + seed % 31, p.Y / size, p.Z / size, octaves, seed); }

        // A: how long, B: how big the windows, C: how many windows
        static void Fin(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, half = z * 0.72 * s.A, deep = Deep(z);
            int seed = s.Seed, n = (int)Math.Round(s.C);
            double[] hx = new double[n], hy = new double[n], hr = new double[n];
            for (int k = 0; k < n; k++)
            {
                hr[k] = z * 0.17 * s.B * (k == 0 ? 1 : 0.5 + 0.45 * R(seed, k));
                hx[k] = half * 0.62 * (n == 1 ? 0.25 : (k + 0.5) / n * 2 - 1) + z * 0.05 * (R(seed, k + 5) - 0.5);
                hy[k] = z * (0.26 + 0.24 * R(seed, k + 9)) + hr[k] * 0.4;
            }
            Func<Vec, double> field = delegate(Vec p)
            {
                double x = p.X / half, up = Clamp(p.Y / z);
                double top = z * (0.90 + 0.42 * Noise.Fbm(p.X / (z * 0.30) + seed % 17, 0.5, 0.5, 3, seed)) * (1 - Math.Pow(Math.Abs(x), 3.5) * 0.9);
                double bend = z * 0.24 * Noise.Fbm(p.X / (z * 0.75) + 3, 3.3, 0.5, 2, seed + 1);
                double thick = z * (0.105 - 0.055 * up) + z * 0.13 * Math.Exp(-Math.Max(0, p.Y) / (z * 0.075));
                double d = Math.Abs(p.Z - bend) - thick;
                d = Meet(d, (p.Y - top) * 0.8, z * 0.05);
                d = Meet(d, (Math.Abs(x) - 1) * half, z * 0.05);
                for (int k = 0; k < n; k++)
                {
                    double ex = (p.X - hx[k]) + 0.25 * (p.Y - hy[k]), ey = (p.Y - hy[k]) / 1.45;
                    double hole = Math.Sqrt(ex * ex + ey * ey) - hr[k] * (1 + 0.5 * Noise.Fbm(p.X / (z * 0.14), p.Y / (z * 0.14), k + 0.5, 2, seed + 4)) - 0.35 * Math.Abs(p.Z - bend);
                    d = Meet(d, -hole, z * 0.03);
                }
                double tilt = p.Y + 0.10 * p.X + z * 0.05 * Noise.Fbm(p.X / (z * 0.5), p.Z / (z * 0.5), 1.5, 2, seed + 2);
                return d - z * 0.034 * Beds(tilt, z * 0.055, seed) - z * 0.012 * Beds(tilt, z * 0.017, seed + 3) - z * 0.045 * Worn(p, z * 0.14, 3, seed + 5);
            };
            Carved(m, s, lod, field, new Vec(-half * 1.12, -deep, -z * 0.42), new Vec(half * 1.12, z * 1.16, z * 0.42), z * 0.0125);
        }

        // A: how wide the top stone, B: how thick the neck, C: how many stones on it
        static void Balanced(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z);
            int seed = s.Seed, n = (int)Math.Round(s.C);
            double foot = z * (n == 1 ? 0.50 : n == 2 ? 0.40 : 0.30);
            // the stones, one on another: middle and half height
            double[] mid = new double[n], tall = new double[n], wide = new double[n], sx = new double[n], sz = new double[n];
            double total = 0, y = foot;
            for (int k = 0; k < n; k++) total += Math.Pow(0.78, k) * (k == n - 1 ? 0.95 : 0.74);
            for (int k = 0; k < n; k++)
            {
                tall[k] = (z - foot) * Math.Pow(0.78, k) / total / 2;
                wide[k] = Math.Max(tall[k] * 1.05, z * 0.30 * s.A * Math.Pow(0.80, k));
                mid[k] = y + tall[k] * 0.90;
                y += tall[k] * 2 * 0.74;
                sx[k] = (k == 0 ? 0 : sx[k - 1]) + z * 0.09 * (R(seed, k + 3) - 0.5);
                sz[k] = (k == 0 ? 0 : sz[k - 1]) + z * 0.09 * (R(seed, k + 13) - 0.5);
            }
            Func<Vec, double> field = delegate(Vec p)
            {
                double up = p.Y / foot, away = Math.Sqrt(p.X * p.X + p.Z * p.Z);
                double neck = z * 0.075 * s.B;
                double r = neck * (1 + 0.55 * Ease((up - 0.72) / 0.28)) + z * 0.17 * Math.Exp(-Math.Max(0, p.Y) / (foot * 0.30)) + neck * 0.8 * Math.Pow(Clamp(1 - up), 2);
                double d = Meet((away - r) * 0.9, p.Y - foot - z * 0.02, z * 0.02);
                for (int k = 0; k < n; k++)
                {
                    double e = Egg(p, new Vec(sx[k], mid[k], sz[k]), wide[k], tall[k], wide[k] * (0.72 + 0.35 * R(seed, k + 23)));
                    // flat-bottomed: it broke along a bed
                    e = Meet(e, mid[k] - tall[k] * 0.86 - p.Y, z * 0.05);
                    d = Join(d, e, z * 0.030);
                }
                for (int k = 0; k < 4; k++)
                {
                    double a = 6.283 * R(seed, k + 40), b = z * (0.05 + 0.06 * R(seed, k + 44)), o = z * (0.24 + 0.16 * R(seed, k + 48));
                    d = Join(d, Egg(p, Way(a, o) + Up(b * 0.25), b * 1.3, b, b), z * 0.01);
                }
                double tilt = p.Y + 0.07 * p.X + z * 0.03 * Noise.Fbm(p.X / (z * 0.4), p.Z / (z * 0.4), 2.5, 2, seed + 2);
                return d - z * 0.036 * Beds(tilt, z * 0.062, seed) - z * 0.012 * Beds(tilt, z * 0.02, seed + 3) - z * 0.05 * Worn(p, z * 0.17, 3, seed + 5);
            };
            double reach = Math.Max(z * 0.50, wide[0] * 1.35);
            Carved(m, s, lod, field, new Vec(-reach, -deep, -reach), new Vec(reach, z * 1.12, reach), z * 0.0135);
        }

        // A: how thick, B: how wide against its height, C: above 1, broken open at the top
        static void Ring(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z), tube = z * 0.10 * s.A;
            int seed = s.Seed;
            double tall = (z - tube + z * 0.10) / 2, wide = tall * s.B, cy = z - tube - tall;
            double gap = s.C > 1 ? 0.30 + 0.5 * (s.C - 1) : 0, at = 0.9 + 1.2 * R(seed, 3);
            Func<Vec, double> field = delegate(Vec p)
            {
                double x = p.X / wide, y = (p.Y - cy) / tall, a = Math.Atan2(y, x), k = Math.Sqrt(x * x + y * y);
                double stretch = Math.Sqrt(Math.Pow(Math.Cos(a) * wide, 2) + Math.Pow(Math.Sin(a) * tall, 2));
                double low = Clamp(1 - p.Y / (z * 0.45));
                double r = tube * (0.80 + 0.42 * Noise.Fbm(Math.Cos(a) * 1.6, Math.Sin(a) * 1.6, 0.5, 2, seed) + 0.75 * low * low);
                double radial = (k - 1) * stretch, side = (p.Z - z * 0.05 * Math.Sin(2 * a + seed)) / 1.15;
                double d = Math.Sqrt(radial * radial + side * side) - r;
                if (gap > 0)
                {
                    double off = Math.Abs(Math.IEEERemainder(a - at, 2 * Math.PI)) - gap * (0.5 + 0.20 * Noise.Fbm(p.X / (z * 0.08), p.Y / (z * 0.08), p.Z / (z * 0.08), 3, seed + 6));
                    d = Meet(d, -off * stretch, z * 0.015);
                }
                for (int i = 0; i < 6; i++)
                {
                    double b = z * (0.045 + 0.06 * R(seed, i + 44)), o = wide * (0.3 + 0.9 * R(seed, i + 48));
                    d = Join(d, Egg(p, new Vec(o * (i % 2 == 0 ? 1 : -1), b * 0.3, z * 0.22 * (R(seed, i + 52) - 0.5)), b * 1.4, b, b), z * 0.02);
                }
                double tilt = p.Y * 0.95 + 0.25 * p.X;
                return d - z * 0.022 * Beds(tilt, z * 0.05, seed) - z * 0.045 * Worn(p, z * 0.12, 3, seed + 5);
            };
            Carved(m, s, lod, field, new Vec(-wide - tube * 2.6, -deep, -z * 0.36), new Vec(wide + tube * 2.6, z * 1.1, z * 0.36), z * 0.0125);
        }

        // how far the two halves of a split spire stand apart from its middle, that high up
        static double Gape(ShapeSpec s, double y) { return s.Size * (0.022 + 0.115 * s.A * Clamp(y / s.Size)); }

        // A spire that was pulled in two from its top down, with what broke out of it hanging over the gap.
        // A: how far apart the halves lean, B: how far out the loose blocks hang, C: how many
        static void Split(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z);
            int seed = s.Seed, n = Math.Max(3, (int)Math.Round(7 * s.C));
            Vec[] at = new Vec[n], half = new Vec[n];
            for (int k = 0; k < n; k++)
            {
                double b = z * (k == 0 ? 0.060 : 0.030 + 0.028 * R(seed, k + 60)), up = k == 0 ? z - b * 1.02 : z * (0.50 + 0.40 * R(seed, k + 70)), a = k * 2.39996 + R(seed, k + 80);
                // the higher, the farther out: they were flung from the gap
                at[k] = Way(a, z * (k == 0 ? 0.02 : (0.30 + 0.12 * s.B * (0.3 + R(seed, k + 90)))) * (k % 3 == 0 ? 0.3 : 1)) + Up(up);
                half[k] = new Vec(b * (0.9 + 0.5 * R(seed, k + 100)), b, b * (0.8 + 0.5 * R(seed, k + 110)));
            }
            Func<Vec, double> field = delegate(Vec p)
            {
                double up = Clamp(p.Y / z), d = 1e9;
                double seam = z * 0.045 * Noise.Fbm(p.Y / (z * 0.16), p.Z / (z * 0.16), 0.5, 3, seed + 2), rough = z * 0.030 * Worn(p, z * 0.12, 3, seed + 5);
                for (int side = -1; side <= 1; side += 2)
                {
                    // as it stood before: a many-sided spire, one half broken off lower than the other
                    double x = p.X - side * Gape(s, p.Y), top = z * (side > 0 ? 0.90 : 0.70), r = z * (0.185 - 0.115 * up) + z * 0.10 * Math.Exp(-Math.Max(0, p.Y) / (z * 0.07));
                    double wall = -1e9;
                    for (int f = 0; f < 7; f++)
                    {
                        double a = 0.8976 * f + 0.5 * R(seed, f + 10);
                        wall = Meet(wall, Math.Cos(a) * x + Math.Sin(a) * p.Z - r * (0.86 + 0.24 * R(seed, f + 20)), z * 0.012);
                    }
                    double end = p.Y - top + 0.55 * side * x + z * 0.05 * Noise.Fbm(p.X / (z * 0.09), p.Z / (z * 0.09), side + 1.5, 2, seed + 3);
                    double e = Meet(Meet(wall, end * 0.8, z * 0.01), seam - side * x, z * 0.008);
                    d = Math.Min(d, e);
                }
                d -= z * 0.020 * Beds(p.Y + 0.12 * p.X, z * 0.07, seed) + rough;
                for (int k = 0; k < n; k++)
                {
                    Vec q = p - at[k];
                    double c = Math.Cos(k * 1.3), t = Math.Sin(k * 1.3), qx = c * q.X + t * q.Z, qz = c * q.Z - t * q.X;
                    double block = Math.Max(Math.Abs(qx + 0.3 * q.Y) - half[k].X, Math.Max(Math.Abs(q.Y - 0.25 * qx * (k % 2 == 0 ? 1 : -1)) - half[k].Y * 0.85, Math.Abs(qz) - half[k].Z));
                    if (block < z * 0.05) d = Math.Min(d, block - 0.35 * rough);
                }
                return d;
            };
            double reach = z * (0.52 + 0.20 * s.B);
            Carved(m, s, lod, field, new Vec(-reach, -deep, -reach), new Vec(reach, z * 1.06, reach), z * 0.0135, 5600, 1900, 560, 0.004);
        }

        // what ran out of the gap and set there: a torn curtain of glass between the halves
        static void SplitCurtain(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z), wide = z * 0.17;
            int seed = s.Seed + 7;
            Func<Vec, double> field = delegate(Vec p)
            {
                double up = Clamp(p.Y / z), along = p.Z / wide;
                double top = z * (0.40 + 0.30 * Noise.Fbm(p.Z / (z * 0.055), 0.5, 0.5, 3, seed)) * (1 - 0.45 * along * along);
                double bend = z * 0.05 * Noise.Fbm(p.Y / (z * 0.25), p.Z / (z * 0.2), 2.5, 2, seed + 1);
                double thick = z * (0.030 - 0.030 * Clamp(p.Y / Math.Max(z * 0.05, top))) + z * 0.05 * Math.Exp(-Math.Max(0, p.Y) / (z * 0.05)) + z * 0.008;
                double d = Math.Abs(p.X - bend) - thick;
                d = Meet(d, (p.Y - top) * 0.6, z * 0.015);
                d = Meet(d, Math.Abs(p.Z) - wide * (1 - 0.35 * up), z * 0.02);
                return d - z * 0.010 * Worn(p, z * 0.06, 2, seed + 3);
            };
            Carved(m, s, lod, field, new Vec(-z * 0.2, -deep, -wide * 1.25), new Vec(z * 0.2, z * 0.86, wide * 1.25), z * 0.0125, 2600, 900, 260);
        }

        // a breaking wave's cross-section, in heights of the wave: from its back over the crest to the lip
        static readonly double[,] breaking =
        {
            { -0.78, -0.20, 0.20 }, { -0.58, 0.02, 0.20 }, { -0.42, 0.23, 0.175 }, { -0.29, 0.46, 0.140 }, { -0.12, 0.69, 0.105 },
            { 0.10, 0.86, 0.075 }, { 0.36, 0.925, 0.055 }, { 0.60, 0.87, 0.042 }, { 0.75, 0.735, 0.030 }, { 0.775, 0.60, 0.024 }, { 0.72, 0.505, 0.017 }
        };

        // A: how far it curls over, B: how long the wave, C: how thick
        static void Wave(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z), half = z * 0.95 * s.B;
            int seed = s.Seed, n = breaking.GetLength(0);
            // the wave is highest in the middle, and its ends curl less and hang back
            Func<double, double> rise = delegate(double w) { double q = w / half; return Math.Max(0.12, (1 - 0.74 * q * q) * (0.97 + 0.16 * Noise.Fbm(w / (z * 0.35), 0.5, 0.5, 2, seed))); };
            Func<double, double> back = delegate(double w) { double q = w / half; return -z * 0.42 * q * q + z * 0.10 * Noise.Fbm(w / (z * 0.6), 7.5, 0.5, 2, seed + 1); };
            Func<double, int, Vec> spine = delegate(double w, int i)
            {
                double curl = Clamp(s.A * (1 - 0.45 * Math.Pow(Math.Abs(w / half), 1.5))), x = breaking[i, 0], y = breaking[i, 1];
                if (i > 5)
                {
                    // uncurled, the crest simply runs on forward
                    double t = (i - 5) / (double)(n - 6);
                    x = Mix(0.10 + 0.34 * t, x, curl);
                    y = Mix(0.86 + 0.06 * t - 0.05 * t * t, y, curl);
                }
                return new Vec(x * z * rise(w) + back(w), y * z * rise(w) , breaking[i, 2] * z * s.C * rise(w));
            };
            Func<Vec, double> field = delegate(Vec p)
            {
                double best = 1e9, along = 0;
                Vec a = spine(p.Z, 0);
                for (int i = 1; i < n; i++)
                {
                    Vec b = spine(p.Z, i);
                    double dx = b.X - a.X, dy = b.Y - a.Y, t = Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / (dx * dx + dy * dy + 1e-12));
                    double ex = p.X - a.X - dx * t, ey = p.Y - a.Y - dy * t, d = Math.Sqrt(ex * ex + ey * ey) - Mix(a.Z, b.Z, t);
                    if (d < best) { best = d; along = i - 1 + t; }
                    a = b;
                }
                // ribs down the face, the way the water ran, and scallops melted into it
                double rib = Noise.Fbm(p.Z / (z * 0.045) + 0.35 * along, along * 0.35, 0.5, 2, seed + 3), big = Noise.Fbm(p.Z / (z * 0.16), along * 0.4, 4.5, 2, seed + 4);
                double fade = Clamp(1.12 - 1.05 * along / (n - 1.0));
                best = Meet(best, (Math.Abs(p.Z) - half) * 0.9, z * 0.10);
                return best - z * (0.030 * rib + 0.055 * big) * fade - z * 0.012 * Worn(p, z * 0.06, 2, seed + 5) * fade;
            };
            Carved(m, s, lod, field, new Vec(-z * 1.45, -deep, -half * 1.05), new Vec(z * 1.05, z * 1.16, half * 1.05), z * 0.0145, 5000, 1550, 400);
            // icicles from the lip
            int drips = lod == 0 ? 0 : (int)(14 * s.B);
            for (int k = 0; k < drips; k++)
            {
                if (lod == 1 && k % 3 != 0) continue;
                double w = half * 0.80 * ((k + 0.5) / drips * 2 - 1) + z * 0.05 * (R(seed, k + 60) - 0.5), size = z * (0.05 + 0.15 * R(seed, k + 80) * R(seed, k + 90)) * rise(w);
                Vec from = spine(w, n - 3), at = new Vec(from.X, from.Y + z * 0.01, w);
                Horn(m, Path(3, delegate(double t) { return at - Up(size * t); }), delegate(double t) { return size * 0.13 * (1 - t); }, lod == 2 ? 6 : 4, null);
            }
        }

        // A: how far each blade wraps round its hollow, B: how wide, C: how many
        static void Sails(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Math.Max(1, (int)Math.Round(4 * s.C));
            for (int k = 0; k < n; k++)
            {
                int id = k;
                double h = z * (k == 0 ? 1 : 0.42 + 0.45 * R(seed, k)), girth = h * 0.20 * s.B, wrap = 1.95 * s.A * (0.85 + 0.3 * R(seed, k + 5));
                double face = 0.6 + 0.9 * (R(seed, k + 9) - 0.5), deep = Deep(h) + (k == 0 ? 0 : z * 0.04), lean = h * (0.24 + 0.18 * R(seed, k + 13));
                Vec foot = k == 0 ? new Vec(0, 0, 0) : Way(k * 2.39996 + 1, z * (0.20 + 0.055 * k));
                Func<double, double, Vec> at = delegate(double u, double v)
                {
                    double close = Math.Pow(1 - 0.995 * v, 0.58), ragged = 0.10 * Noise.Fbm(v * 5 + 9, u > 0 ? 2.5 : 6.5, 0.5, 3, seed + id) * Math.Abs(u);
                    double a = face + u * wrap * (0.45 + 0.55 * close) , r = girth * (0.015 + 0.985 * close) * (1 + 0.10 * Noise.Fbm(u * 1.5, v * 3, 0.5, 2, seed + id + 20));
                    double y = v * (h + deep) - deep - h * 0.05 * u * u * (1 - v);
                    return foot + Way(a, r) + Way(face, lean * Math.Pow(v, 2.3) - girth * 0.8) + Up(y + h * ragged * (1 - v) * 0.8);
                };
                Sheet(m, at, delegate(double u, double v) { return h * (0.020 * (1 - v) + 0.0035) * (1 - 0.75 * u * u); }, Pick(lod, 12, 6, 3), Pick(lod, 16, 8, 4));
            }
        }

        // A: how far they bend in, B: how thick, C: how many
        static void Tusks(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Math.Max(2, (int)Math.Round(6 * s.C));
            double turn = 6.283 * R(seed, 1), span = 4.4;
            for (int k = 0; k < n; k++)
            {
                double q = n == 1 ? 0.5 : k / (n - 1.0), a = turn + span * (q - 0.5) + 0.2 * (R(seed, k + 3) - 0.5);
                double h = z * (0.55 + 0.45 * Math.Sin(Math.PI * (0.12 + 0.76 * q))) * (0.88 + 0.12 * R(seed, k + 7));
                if (k == n / 2) h = z;
                double deep = Deep(h) + z * 0.03, reach = h * 0.42 * s.A * (0.8 + 0.4 * R(seed, k + 11)), thick = h * 0.085 * s.B, arc = 1.35;
                double skew = 0.35 * (R(seed, k + 15) - 0.5);
                Vec foot = Way(a, z * 0.34), inward = Way(a + Math.PI + skew, 1);
                double start = -deep / h;
                Vec[] path = Path(Pick(lod, 18, 9, 5), delegate(double t)
                {
                    double g = Mix(start, 1, t);
                    if (g < 0) return foot + Up(h * g);
                    return foot + inward * (reach * (1 - Math.Cos(g * arc)) / (1 - Math.Cos(arc))) + Up(h * Math.Sin(g * arc) / Math.Sin(arc));
                });
                int id = k;
                double full = path.Length > 12 ? 1 : 0.5;
                // growth rings, close together near the foot, and a keel down the back
                Horn(m, path, delegate(double t) { return thick * Math.Pow(1 - t * 0.995, 0.72); }, Pick(lod, 14, 8, 5), delegate(double t, double w)
                {
                    return 1 + 0.10 * full * Math.Sin(40 * Math.Pow(t, 0.8)) * (1 - t) + 0.13 * Math.Cos(2 * w + id) + 0.16 * Noise.Fbm(Math.Cos(w) * 1.5, t * 6, Math.Sin(w) * 1.5, 3, seed + id);
                });
            }
        }

        // A: how many turns, B: how thick the strands, C: how many strands
        static void Twist(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Math.Max(2, (int)Math.Round(3 * s.C)), parts = Pick(lod, 34, 15, 7), sides = Pick(lod, 12, 7, 4);
            for (int k = 0; k < n; k++)
            {
                int id = k;
                double h = z * (k == 0 ? 1 : 0.72 + 0.22 * R(seed, k)), deep = Deep(z), start = 2 * Math.PI * k / n;
                double low = -deep / h;
                Vec[] path = Path(parts, delegate(double t)
                {
                    double g = Mix(low, 1, t), q = Clamp(g), a = start + 2 * Math.PI * s.A * q * (1 - 0.22 * q);
                    // wound tight in the middle, spread at the foot, and blown apart at the top
                    double r = z * (0.050 * s.B + 0.13 * Math.Pow(1 - q, 4) + 0.20 * Math.Pow(Clamp((q - 0.62) / 0.38), 2.0));
                    return Way(a, r) + Up(h * g) + new Vec(z * 0.06 * Math.Sin(q * 3), 0, z * 0.05 * Math.Sin(q * 4 + 1));
                });
                Horn(m, path, delegate(double t) { return z * 0.082 * s.B * (0.10 + 0.90 * Math.Pow(1 - t, 0.8)) * (t > 0.995 ? 0.05 : 1); }, sides, delegate(double t, double w)
                {
                    // a flattened strand with two edges, ribbed along its length
                    double edge = 0.55 + 0.60 * Math.Pow(Math.Abs(Math.Cos(w + 5 * t + id)), 1.6);
                    return edge * (1 + 0.10 * Noise.Fbm(Math.Cos(w) * 2.5, t * 2.2, Math.Sin(w) * 2.5, 3, seed + id));
                });
            }
            // the pool they were drawn out of, and drops of it
            m.Lump(new Vec(0, -z * 0.04, 0), z * 0.30, z * 0.10, z * 0.28, lod == 2 ? 2 : lod, 0.10, seed + 5, 0);
            int drops = Pick(lod, 9, 9, 0);
            for (int k = 0; k < drops; k++)
            {
                double b = z * (0.012 + 0.030 * R(seed, k + 30));
                double away = z * (0.30 + 0.16 * R(seed, k + 50)), under = Sunk(away) * 0.5;
                m.Lump(Way(6.283 * R(seed, k + 40), away) + Up(b * 0.3 - under), b * 1.2, b * 0.8 + under, b, 1, 0.06, seed + k, 0);
            }
        }

        // A: how far it flares, B: how wide against its height, C: how many spikes
        static void Crown(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z), wide = z * 0.52 * s.B;
            int seed = s.Seed, n = Math.Max(5, (int)Math.Round(11 * s.C)), sides = n * Pick(lod, 6, 4, 2), outer = Pick(lod, 9, 5, 3), inner = Pick(lod, 7, 4, 2);
            Func<double, double> spike = delegate(double a)
            {
                double g = a / (2 * Math.PI) * n, i = Math.Floor(g + 0.5), off = Math.Abs(g - i);
                int which = ((int)i % n + n) % n;
                return Math.Pow(1 - 2 * off, 1.7) * (which == 0 ? 1 : 0.55 + 0.45 * R(seed, which));
            };
            Func<double, double> top = delegate(double a) { return z * (0.36 + 0.05 * Math.Sin(2 * a + seed) + 0.59 * spike(a)); };
            Func<double, double, double> out_ = delegate(double y, double a)
            {
                double q = Math.Max(0, y) / z;
                return wide * (0.66 + 0.50 * s.A * Math.Pow(q, 1.6) + 0.18 * Math.Exp(-q * 14)) * (1 + 0.07 * Noise.Fbm(Math.Cos(a) * 1.3, q * 2, Math.Sin(a) * 1.3, 2, seed));
            };
            Vec[][] rows = new Vec[outer + inner + 2][];
            for (int k = 0; k < rows.Length; k++)
            {
                rows[k] = new Vec[sides];
                for (int i = 0; i < sides; i++)
                {
                    double a = 2 * Math.PI * i / sides, h = top(a), y, r;
                    // folds down the wall between the spikes
                    double fold = 0.035 * z * (spike(a) - 0.4);
                    if (k <= outer) { double t = k / (double)outer; y = Mix(-deep, h, Math.Pow(t, 0.85)); r = out_(y, a) + fold * Clamp(y / z * 3); }
                    else
                    {
                        double t = (k - outer) / (inner + 1.0);
                        y = Mix(h, z * 0.03, Math.Pow(t, 0.9));
                        r = out_(y, a) + fold * Clamp(y / z * 3) - z * (0.012 + 0.10 * t * t) - (k == rows.Length - 1 ? wide * 0.22 : 0);
                    }
                    rows[k][i] = Way(a, r) + Up(y);
                }
            }
            Loops(m, rows);
            // a bead on each spike
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * k / n, h = top(a), b = z * (0.018 + 0.022 * R(seed, k + 60));
                if (lod == 0 && k % 2 == 1) continue;
                m.Lump(Way(a, out_(h, a) + 0.02 * z) + Up(h - b * 0.3), b, b * 1.15, b, lod == 2 ? 1 : 0, 0.03, seed + k, 0);
            }
            // the jet thrown up in the middle as the bowl closed, with a drop about to part from it
            double jet = z * (0.42 + 0.25 * R(seed, 71));
            Lathe(m, Pick(lod, 14, 8, 4), Pick(lod, 14, 8, 5), delegate(double t) { return Up(Mix(-deep * 0.5, jet, t)) + new Vec(z * 0.03 * t * t, 0, 0); }, delegate(double t, double a)
            {
                return z * (0.030 + 0.16 * Math.Exp(-t * 7) + 0.055 * Math.Exp(-Math.Pow((t - 0.88) / 0.075, 2))) * (t > 0.99 ? 0.25 : 1);
            });
        }

        // A: how open, B: how thick the rind, C: how many crystals
        static void Shell(ShapeSpec s, out Vec centre, out Vec half, out Vec toward, out double offset, out double rind)
        {
            double z = s.Size;
            half = new Vec(z * 0.60, z * 0.56, z * 0.58);
            centre = Up(z * 0.40);
            double a = 6.283 * R(s.Seed, 1);
            toward = (Way(a, 0.95) + Up(0.42)).Unit;
            offset = z * (0.20 - 0.18 * (s.A - 1));
            rind = z * 0.085 * s.B;
        }

        static double Lumps(ShapeSpec s, Vec p) { double z = s.Size; return z * 0.11 * Worn(p, z * 0.34, 2, s.Seed + 1) + z * 0.022 * Worn(p, z * 0.10, 1, s.Seed + 2); }

        // how far a place is outside the whole stone (inside: below nothing), and how far before the opening
        public static double GeodeOutside(ShapeSpec s, Vec p)
        {
            Vec c, half, toward;
            double offset, rind;
            Shell(s, out c, out half, out toward, out offset, out rind);
            return Egg(p, c, half.X, half.Y, half.Z) - Lumps(s, p);
        }

        public static double GeodeOpen(ShapeSpec s, Vec p)
        {
            Vec c, half, toward;
            double offset, rind;
            Shell(s, out c, out half, out toward, out offset, out rind);
            return Vec.Dot(p - c, toward) - offset;
        }

        static void Rind(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z), offset, rind;
            int seed = s.Seed;
            Vec c, half, toward;
            Shell(s, out c, out half, out toward, out offset, out rind);
            // the piece that broke off lies face down beside it
            Vec beside = c + new Vec(toward.X, 0, toward.Z).Unit * (z * 0.98) + Up(-z * 0.60);
            Func<Vec, double> field = delegate(Vec p)
            {
                double lumps = Lumps(s, p);
                double outside = Egg(p, c, half.X, half.Y, half.Z) - lumps, hollow = Egg(p, c, half.X - rind, half.Y - rind, half.Z - rind) - lumps * 0.35;
                double jag = z * 0.16 * Noise.Fbm(p.X / (z * 0.17), p.Y / (z * 0.17), p.Z / (z * 0.17), 3, seed + 3);
                double open = Vec.Dot(p - c, toward) - offset + jag;
                double d = Meet(Meet(outside, -hollow, z * 0.012), open, z * 0.012);
                double far = Egg(p, beside, half.X * 0.62, half.Y * 0.95, half.Z * 0.80) - lumps * 0.8;
                double shard = Meet(Meet(far, -(far + rind * 1.1), z * 0.01), -(p.Y + z * 0.10) , z * 0.02);
                shard = Meet(far, -(Vec.Dot(p - beside, toward) + z * 0.42 + jag * 0.7), z * 0.02);
                return Math.Min(d, shard);
            };
            double reach = z * 1.02;
            Carved(m, s, lod, field, new Vec(-reach * 1.35, -deep, -reach * 1.35), new Vec(reach * 1.35, z * 1.14, reach * 1.35), z * 0.0165, 5200, 1500, 380, 0.12);
            // Only the rind can be solid (the crystals share its places). So its middle model, which is what a craft meets, holds
            // cores of the crystals: a little slimmer and shorter, so that from far off the crystals hide them.
            if (lod == 1) GeodeCrystals(m, s, lod, 0.86);
        }

        static void GeodeCrystals(Model m, ShapeSpec s, int lod, double core = 1)
        {
            double z = s.Size, offset, rind;
            int seed = s.Seed, tries = (int)(Pick(lod, 330, 330, 46) * s.C);
            Vec c, half, toward;
            Shell(s, out c, out half, out toward, out offset, out rind);
            for (int k = 0; k < tries; k++)
            {
                // spread evenly over the inside
                double y = 1 - 2 * (k + 0.5) / tries, r = Math.Sqrt(1 - y * y), a = k * 2.39996;
                Vec d = new Vec(Math.Cos(a) * r, y, Math.Sin(a) * r);
                Vec wall = c + new Vec(d.X * (half.X - rind), d.Y * (half.Y - rind), d.Z * (half.Z - rind));
                if (Vec.Dot(wall - c, toward) > offset - z * 0.05 || wall.Y < -z * 0.02) continue;
                double big = R(seed, k + 100), h = z * (0.07 + 0.13 * big * big + (R(seed, k + 500) > 0.93 ? 0.14 : 0)) * (lod == 0 ? 1.7 : 1);
                Vec jitter = new Vec(R(seed, k + 200) - 0.5, R(seed, k + 300) - 0.5, R(seed, k + 400) - 0.5) * 0.75;
                Vec axis = (d * -1 + jitter).Unit;
                // Rooted in the rind, not through it: a leaning one's foot is moved inwards, and if that is not enough it is smaller.
                double buried = z * 0.030;
                Vec one, two;
                Frame(axis, out one, out two);
                for (int round = 0; round < 40; round++)
                {
                    double most = -1e9, reach = h * 0.17 * (lod == 0 ? 1.65 : 1.35);
                    for (int i = 0; i < 8; i++) most = Math.Max(most, GeodeOutside(s, wall - axis * buried + (one * Math.Cos(i * 0.7854) + two * Math.Sin(i * 0.7854)) * reach));
                    // nor may its point come out on the far side
                    Vec tip = wall + axis * h;
                    bool through = GeodeOpen(s, tip) < 0 && GeodeOutside(s, tip) > -z * 0.03;
                    if (most < -z * 0.014 && !through) break;
                    if (most >= -z * 0.014 && buried > -z * 0.010) buried -= z * 0.008;
                    else h *= 0.85;
                }
                if (h < z * 0.03 || lod == 1 && h < z * (core < 1 ? 0.105 : 0.075)) continue;
                Gem(m, wall - axis * buried, axis, Way(a, 1), h * 0.17 * core, (h + buried) * (core < 1 ? 0.95 : 1), lod == 0 ? 4 : 6, h * 0.30 * core, 0.9, seed + k * 5 + 7000);
            }
            // spilt before it
            Vec front = new Vec(toward.X, 0, toward.Z).Unit * (z * 0.62);
            int spilt = Pick(lod, 22, 22, 0);
            for (int k = 0; k < spilt; k++)
            {
                double h = z * (0.03 + 0.07 * R(seed, k + 600));
                Vec axis = (Way(6.283 * R(seed, k + 620), 1) + Up(0.4 + 0.6 * R(seed, k + 640))).Unit, at = front + Way(k * 2.39996, z * 0.05 * Math.Sqrt(k));
                double buried = Buried(at, axis, h * 0.16, h * 0.4);
                if (lod == 1 && h < Solid) continue;
                Gem(m, at - axis * buried, axis, Up(1), h * 0.16 * core, (h * 0.9 + buried) * (core < 1 ? 0.95 : 1), 6, h * 0.25 * core, 0.9, seed + k * 5 + 9000);
            }
        }

        // A: how far they splay, B: how thick, C: how many great ones
        static void Cluster(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, great = Math.Max(1, (int)Math.Round(7 * s.C)), lesser = 26;
            for (int k = 0; k < great; k++)
            {
                double a = k * 2.39996 + 0.7 * R(seed, k), h = k == 0 ? z : z * (0.82 - 0.40 * k / great) * (0.80 + 0.25 * R(seed, k + 5));
                double lean = k == 0 ? 0.07 : s.A * (0.14 + 0.40 * R(seed, k + 9)), thick = h * 0.095 * s.B * (k == 0 ? 1 : 0.85 + 0.4 * R(seed, k + 13)), buried = Deep(z) + z * 0.05 * lean;
                Vec axis = (Way(a, lean) + Up(1)).Unit;
                Vec foot = Way(a, k == 0 ? 0 : z * (0.055 + 0.035 * Math.Sqrt(k)) * s.B) - axis * buried;
                Gem(m, foot, axis, Way(a + R(seed, k + 17), 1), thick, (h + buried) / axis.Y, 6, thick * (1.7 + 0.8 * R(seed, k + 21)), 1, seed + k * 31);
            }
            for (int k = 0; k < lesser; k++)
            {
                if (lod == 0 && k % 4 != 0) continue;
                double q = (k + 0.5) / lesser, a = k * 2.39996 + 2, h = z * (0.34 - 0.20 * q) * (0.7 + 0.5 * R(seed, k + 40)), lean = 0.25 + s.A * (0.25 + 0.65 * q);
                Vec axis = (Way(a, lean) + Up(1)).Unit, at = Way(a, z * (0.09 + 0.13 * q) * Math.Max(0.8, s.B));
                double buried = Buried(at, axis, h * 0.12 * s.B, h * 0.3 + z * 0.04);
                Gem(m, at - axis * buried, axis, Way(a + 1, 1), h * 0.12 * s.B, h + buried, lod == 0 ? 4 : 6, h * 0.20, 0.9, seed + k * 17 + 500);
            }
            Skirt(m, s, 110, z * 0.20, z * 0.50, z * 0.135, lod);
        }

        // A: how wide the fan opens, B: how broad each blade, C: how many
        static void Fan(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed;
            Vec root = Up(-z * 0.16);
            // three rows: the great one upright, one leaning forward and one back
            for (int row = 0; row < 3; row++)
            {
                int n = (int)Math.Round((row == 0 ? 13 : 9) * s.C);
                double tilt = row == 0 ? 0.03 : row == 1 ? 0.55 : -0.62, size = row == 0 ? 1 : 0.62;
                for (int k = 0; k < n; k++)
                {
                    if (lod == 0 && (k - n / 2) % 2 != 0) continue;
                    double q = n == 1 ? 0 : k / (n - 1.0) * 2 - 1, a = q * 1.22 * s.A + 0.10 * (R(seed, k + row * 40) - 0.5);
                    double length = z * 1.16 * size * (k == n / 2 && row == 0 ? 1 : (0.98 - 0.20 * q * q) * (0.74 + 0.26 * R(seed, k + row * 40 + 200)));
                    Vec axis = new Vec(Math.Sin(a), Math.Cos(a), tilt * (0.75 + 0.5 * R(seed, k + row * 40 + 400))).Unit;
                    Gem(m, root + new Vec(0, 0, tilt * z * 0.10), axis, new Vec(Math.Cos(a), -Math.Sin(a), 0), length * 0.072 * s.B, length, 6, length * 0.10, 0.42, seed + k * 13 + row * 700);
                }
            }
            Skirt(m, s, 90, z * 0.24, z * 0.56, z * 0.125, lod);
        }

        // a box whose faces step inwards, as metal crystals grow faster at their edges
        static void Stepped(Model m, Vec c, Vec[] axis, double[] half, int steps, double inset, double depth, int seed, int every = 1)
        {
            List<Vec> t = new List<Vec>();
            for (int f = 0; f < 6; f++)
            {
                int n = f / 2, a = (n + 1) % 3, b = (n + 2) % 3;
                double sign = f % 2 == 0 ? 1 : -1;
                Vec normal = axis[n] * sign, u = axis[a] * sign, v = axis[b];         // so every face runs the same way round
                double small = Math.Min(half[n], Math.Min(half[a], half[b])), step = small * inset, su = 0, sv = 0, ha = half[a], hb = half[b], deep = 0;
                Vec[] ring = Rectangle(c + normal * half[n], u, v, ha, hb);
                for (int k = 1; k <= steps; k++)
                {
                    // the steps wind a little to one side, as a spiral does
                    su += step * 0.30 * (R(seed, f * 16 + k) - 0.5);
                    sv += step * 0.30 * (R(seed, f * 16 + k + 8) - 0.5);
                    ha = half[a] - step * k; hb = half[b] - step * k;
                    // seen from farther off, some steps are taken together: the pit stays as wide and as deep
                    if (k % every != 0) continue;
                    Vec middle = c + normal * (half[n] - deep) + u * su + v * sv;
                    Vec[] rim = Rectangle(middle, u, v, ha, hb);
                    for (int i = 0; i < 4; i++) Four(t, ring[i], ring[(i + 1) % 4], rim[(i + 1) % 4], rim[i]);
                    deep += step * depth * every;
                    Vec[] low = Rectangle(middle - normal * (step * depth * every), u, v, ha, hb);
                    for (int i = 0; i < 4; i++) Four(t, rim[i], rim[(i + 1) % 4], low[(i + 1) % 4], low[i]);
                    ring = low;
                }
                Four(t, ring[0], ring[1], ring[2], ring[3]);
            }
            m.Grain = axis[1] * 0.8 + axis[0] * 0.35 + axis[2] * 0.2;
            m.Solid(t);
        }

        static Vec[] Rectangle(Vec middle, Vec u, Vec v, double a, double b)
        {
            return new[] { middle - u * a - v * b, middle + u * a - v * b, middle + u * a + v * b, middle - u * a + v * b };
        }

        static Vec[] Turned(double a, double b, double c)
        {
            Vec x = new Vec(Math.Cos(a), 0, Math.Sin(a)), z = new Vec(-Math.Sin(a), 0, Math.Cos(a)), y = Up(1);
            Vec y2 = y * Math.Cos(b) + z * Math.Sin(b), z2 = z * Math.Cos(b) - y * Math.Sin(b);
            Vec x3 = x * Math.Cos(c) + y2 * Math.Sin(c), y3 = y2 * Math.Cos(c) - x * Math.Sin(c);
            return new[] { x3, y3, z2 };
        }

        // A: how deep the steps go (0: plain cubes), B: how far they lean, C: how many
        static void Hopper(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Math.Max(4, (int)Math.Round(12 * s.C * Pick(lod, 100, 100, 40) / 100)), all = Math.Max(4, (int)Math.Round(12 * s.C)), steps = Pick(lod, 4, 4, 1);
            bool plain = s.A < 0.3;
            if (plain) steps = lod == 0 ? 0 : 1;
            // One lattice, tilted: metal crystals grown together lie the same way, each let into a corner of another.
            // Plain cubes (pyrite) grow through each other every way.
            double turn = 6.283 * R(seed, 1), tilt = 0.17 * s.B, side = 0.13 * s.B;
            Vec[] lattice = Turned(turn, tilt, side);
            double main = z * 0.30;
            for (int k = 0; k < n; k++)
            {
                double q = k / (double)all, h = k == 0 ? main : main * (0.86 - 0.52 * q) * (0.80 + 0.35 * R(seed, k + 3));
                double w = h * (0.80 + 0.45 * R(seed, k + 7)), d = h * (0.80 + 0.45 * R(seed, k + 11));
                Vec at;
                if (k == 0) at = Up(main * 0.55);
                else if (k <= 2 + all / 6)
                {
                    // the ones that climb: each on a corner of the last
                    double c = (k - 0.0) / (2 + all / 6), sx = R(seed, k + 15) > 0.5 ? 1 : -1, sz = k % 2 == 0 ? 1 : -1;
                    at = Up(main * 0.55) + lattice[1] * ((z - main * 0.55 - h * 0.9) * c) + lattice[0] * (sx * main * 0.42 * (1.15 - 0.6 * c)) + lattice[2] * (sz * main * 0.42 * (1.15 - 0.6 * c));
                }
                else
                {
                    double a = k * 2.39996 + turn;
                    at = Way(a, main * (1.05 + 0.75 * R(seed, k + 19))) + Up(h * (0.30 + 0.45 * R(seed, k + 23)));
                }
                double loose = plain ? 1 : 0.07;
                Vec[] axis = Turned(turn + loose * 3 * (R(seed, k + 27) - 0.5), tilt + loose * 1.6 * (R(seed, k + 31) - 0.5), side + loose * 1.6 * (R(seed, k + 35) - 0.5));
                // the topmost one just reaches the giant's height
                if (k == 2 + all / 6) at.Y = z - (Math.Abs(axis[0].Y) * w + Math.Abs(axis[1].Y) * h + Math.Abs(axis[2].Y) * d);
                if (k == 0) h *= 1.15;
                double lean = Math.Abs(axis[0].Y) * w + Math.Abs(axis[2].Y) * d, tall = axis[1].Y * h, sink = Sunk(Math.Sqrt(at.X * at.X + at.Z * at.Z) + w);
                if (at.Y - Math.Abs(tall) - lean < 0.16 * z)
                {
                    // One that ends near the ground goes into it: a cube is let down, a block made longer until all of its foot is under.
                    double over = plain ? at.Y - Math.Abs(tall) - lean + sink : at.Y - tall + lean + sink;
                    if (over > 0 && plain) at.Y -= over;
                    else if (over > 0) { h += over * 0.5 / axis[1].Y; at = at - axis[1] * (over * 0.5 / axis[1].Y); }
                }
                Stepped(m, at, axis, new[] { w, h, d }, k < 6 || lod == 2 ? steps : plain ? 0 : lod == 0 ? 1 : steps, plain ? 0.10 : 0.185, plain ? 0.30 : 0.75 * s.A, seed + k, lod == 1 && !plain && Math.Min(w, Math.Min(h, d)) * 0.185 < (k < 6 ? 1.5 : 2.5) ? 2 : 1);
            }
        }

        // an eight-sided crystal, its faces built up in three-cornered plates that leave the edges stepped
        // under: how much deeper its lower point goes, to hold it in the ground
        static void Octahedron(Model m, Vec c, Vec[] axis, double r, double tall, int plates, double inset, int seed, double under)
        {
            Vec[] p = { c + axis[0] * r, c - axis[0] * r, c + axis[1] * (r * tall), c - axis[1] * (r * tall) - Up(under), c + axis[2] * r, c - axis[2] * r };
            int[,] f = { { 0, 2, 4 }, { 4, 2, 1 }, { 1, 2, 5 }, { 5, 2, 0 }, { 4, 3, 0 }, { 1, 3, 4 }, { 5, 3, 1 }, { 0, 3, 5 } };
            List<Vec> t = new List<Vec>();
            for (int i = 0; i < 8; i++)
            {
                Vec[] ring = { p[f[i, 0]], p[f[i, 1]], p[f[i, 2]] };
                Vec out_ = Vec.Cross(ring[1] - ring[0], ring[2] - ring[0]).Unit;
                if (Vec.Dot(out_, ring[0] - c) < 0) out_ = out_ * -1;
                for (int k = 1; k <= plates; k++)
                {
                    double shrink = inset * (0.7 + 0.6 * R(seed, i * 8 + k)), high = r * 0.030 * (0.7 + 0.6 * R(seed, i * 8 + k + 70));
                    Vec middle = Middle(ring);
                    Vec[] rim = new Vec[3], top = new Vec[3];
                    for (int j = 0; j < 3; j++) { rim[j] = ring[j] + (middle - ring[j]) * shrink; top[j] = rim[j] + out_ * high; }
                    for (int j = 0; j < 3; j++)
                    {
                        Four(t, ring[j], ring[(j + 1) % 3], rim[(j + 1) % 3], rim[j]);
                        Four(t, rim[j], rim[(j + 1) % 3], top[(j + 1) % 3], top[j]);
                    }
                    ring = top;
                }
                t.Add(ring[0]); t.Add(ring[1]); t.Add(ring[2]);
            }
            m.Grain = axis[1] * 0.6 + axis[0] * 0.8;
            m.Solid(t);
        }

        // A: how tall against their width, B: how wide the steps on the faces, C: how many
        static void Diamond(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Math.Max(3, (int)Math.Round(8 * s.C)), plates = Pick(lod, 3, 3, 0);
            double turn = 6.283 * R(seed, 1);
            for (int k = 0; k < n; k++)
            {
                double tip = k == 0 ? 1 : 0.62 - 0.40 * k / n, h = z * tip * (k == 0 ? 1 : 0.85 + 0.3 * R(seed, k + 3)), lean = k == 0 ? 0.16 : 0.75 * R(seed, k + 7);
                double r = h * (k == 0 ? 0.86 : 0.70) / s.A;
                // sunk to just above or below its waist
                double sunk = r * s.A * (k == 0 ? 0.10 : 0.35 * R(seed, k + 11));
                Vec at = k == 0 ? new Vec(0, 0, 0) : Way(turn + k * 2.39996, z * (0.74 + 0.05 * k) / s.A * (0.75 + 0.3 * R(seed, k + 15)));
                Vec[] axis = Turned(turn + k, lean, lean * 0.5);
                double stand = r * s.A * axis[1].Y;
                double y = k == 0 ? z - stand : stand * 0.35 - sunk;
                Octahedron(m, at + Up(y), axis, r, s.A, k < 4 ? plates : Math.Min(1, plates), 0.13 * s.B, seed + k * 9, Sunk(Math.Sqrt(at.X * at.X + at.Z * at.Z)));
            }
            if (lod > 0)
                for (int k = 0; k < 24; k++)
                {
                    double r = z * (0.018 + 0.035 * R(seed, k + 60));
                    if (lod == 1 && r * s.A * 1.2 < Solid) continue;
                    double away = z * (0.80 + 0.45 * R(seed, k + 90)) / s.A;
                    Octahedron(m, Way(k * 2.39996, away) + Up(r * 0.2), Turned(k, R(seed, k + 120), R(seed, k + 150)), r, s.A, 0, 0, seed + k, Sunk(away));
                }
        }

        // A: how far the foot flares, B: how thick each column, C: 1 a tower, 2 a curved wall, 3 a leaning stump and its fallen half
        static void Organ(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z);
            int seed = s.Seed, plan = (int)Math.Round(s.C);
            double w = z * 0.040 * s.B * Pick(lod, 100, 100, 240) / 100, reach = z * (plan == 2 ? 0.62 : 0.27);
            double lean = plan == 3 ? 0.30 : 0.04;
            int across = (int)Math.Ceiling(reach * 1.4 / (w * 1.5)) + 1;
            Func<double, double, bool> stands = delegate(double x, double y)
            {
                double r = Math.Sqrt(x * x + y * y), a = Math.Atan2(y, x), ragged = 1 + 0.18 * Noise.Fbm(Math.Cos(a) * 1.2, Math.Sin(a) * 1.2, 0.5, 2, seed);
                if (plan != 2) return r < reach * ragged;
                return Math.Abs(r - reach * 0.80) < reach * 0.17 * ragged && Math.Abs(Math.IEEERemainder(a - 1, 2 * Math.PI)) < 1.35;
            };
            Func<double, double, double> top = delegate(double x, double y)
            {
                double r = Math.Sqrt(x * x + y * y), a = Math.Atan2(y, x), q = plan == 2 ? Math.Abs(Math.IEEERemainder(a - 1, 2 * Math.PI)) / 1.35 : r / reach;
                double step = Noise.Unit((int)Math.Round(x / w * 2), (int)Math.Round(y / w * 2), 3, seed), slow = Noise.Fbm(x / (z * 0.16), y / (z * 0.16), 2.5, 2, seed + 1);
                double h = 1 - 0.05 * step - 0.10 * Math.Max(0, slow);
                if (plan == 2) h *= 1 - 0.55 * q * q * q;
                else if (q > 0.72) h *= 1 - 0.75 * (q - 0.72) / 0.28 * step * step;          // the outer ones broken off lower down
                return z * h;
            };
            for (int j = -across; j <= across; j++)
                for (int i = -across; i <= across; i++)
                {
                    double x = w * 1.5 * i, y = w * Math.Sqrt(3) * (j + (i % 2 == 0 ? 0 : 0.5));
                    if (!stands(x, y)) continue;
                    double h = top(x, y);
                    // hidden on all sides by neighbours: a plain rod will do
                    bool inner = true;
                    for (int k = 0; k < 6; k++) { double a = Math.PI / 6 + k * Math.PI / 3; if (!stands(x + Math.Cos(a) * w * 1.732, y + Math.Sin(a) * w * 1.732)) inner = false; }
                    int parts = inner && plan != 2 ? 1 : Pick(lod, 6, 3, 2);
                    Vec[][] rings = new Vec[parts + 1][];
                    for (int k = 0; k <= parts; k++)
                    {
                        double at = Mix(-deep, h, Math.Pow(k / (double)parts, inner ? 1 : 1.25)), q = Clamp(at / z), flare = inner && plan != 2 ? 1 : 1 + 0.85 * s.A * Math.Pow(1 - q, 2.8);
                        rings[k] = new Vec[6];
                        for (int c = 0; c < 6; c++)
                        {
                            double a = c * Math.PI / 3, cut = k == parts ? w * 0.05 * Math.Cos(a + i + 2 * j) : 0;
                            rings[k][c] = new Vec((x + Math.Cos(a) * w * 0.985) * flare + lean * at * (0.6 + 0.4 * q), at + cut, (y + Math.Sin(a) * w * 0.985) * flare);
                        }
                    }
                    m.Grain = Up(1);
                    Loops(m, rings);
                }
            // columns that came down
            int fallen = lod == 0 ? 0 : plan == 3 ? 26 : 13;
            for (int k = 0; k < fallen; k++)
            {
                double a = plan == 3 ? 3.14 + 1.3 * (R(seed, k + 60) - 0.5) : k * 2.39996, away = reach * (1 + 0.55 * s.A) * (1.0 + 0.55 * R(seed, k + 70)) + (plan == 3 ? z * 0.12 : 0);
                Vec axis = (Way(a + (R(seed, k + 80) - 0.5) * 1.8, 1) + Up(0.45 * (R(seed, k + 90) - 0.35))).Unit;
                double length = z * (0.06 + 0.20 * R(seed, k + 100)), big = w;
                Vec foot = Way(a, away) + Up(big * 0.35 - 0.035 * away) - axis * (length * 0.5);
                Vec side, other;
                Frame(axis, out side, out other);
                Vec[][] rings = new Vec[2][];
                for (int q = 0; q < 2; q++)
                {
                    rings[q] = new Vec[6];
                    for (int c = 0; c < 6; c++) rings[q][c] = foot + axis * (length * q) + (side * Math.Cos(c * Math.PI / 3 + k) + other * Math.Sin(c * Math.PI / 3 + k)) * big;
                }
                m.Grain = axis;
                Loops(m, rings);
            }
        }

        // A: how steep the fall from basin to basin, B: how wide the basins, C: how many
        static void Terraces(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, deep = Deep(z);
            int seed = s.Seed, n = Math.Max(4, (int)Math.Round(12 * s.C * Pick(lod, 100, 100, 60) / 100)), all = Math.Max(4, (int)Math.Round(12 * s.C)), sides = Pick(lod, 30, 12, 7);
            double[] up = lod == 0 ? new[] { -1.0, 0.95, 1.0, 0.96 } : new[] { -1.0, 0.0, 0.45, 0.80, 0.93, 0.985, 1.0, 0.975, 0.93 };
            double[] out_ = lod == 0 ? new[] { 1.45, 1.04, 1.0, 0.86 } : new[] { 1.55, 1.38, 1.10, 0.98, 1.0, 1.07, 1.03, 0.94, 0.90 };
            for (int k = 0; k < n; k++)
            {
                double q = k / (double)all, h = z * Math.Pow(1 - q, 0.75 + 0.55 * s.A) * (k == 0 ? 1 : 0.94 + 0.10 * R(seed, k)), wide = z * (0.17 + 0.17 * q) * s.B * (0.85 + 0.3 * R(seed, k + 4));
                Vec at = Way(k * 2.39996 + 0.6 * R(seed, k + 8), z * 0.62 * s.B * Math.Pow(q, 0.62));
                int lobes = 3 + (int)(4 * R(seed, k + 12)), id = k;
                // they stay upright whatever the slope, so the outer ones go deeper
                double foot = Math.Max(deep, 0.6 + 0.2126 * (Math.Sqrt(at.X * at.X + at.Z * at.Z) + wide * out_[0] * 1.2));
                Vec[][] rows = new Vec[up.Length][];
                for (int r = 0; r < up.Length; r++)
                {
                    rows[r] = new Vec[sides];
                    double y = up[r] < 0 ? -foot : up[r] <= 0.8 ? h * up[r] : h - z * (1 - up[r]) * 0.55;
                    // curtains hang down the walls; the rim is smooth
                    double curtain = r > 0 && r < 4 ? 0.075 : 0;
                    for (int i = 0; i < sides; i++)
                    {
                        double a = 2 * Math.PI * i / sides;
                        double scallop = 1 + 0.09 * Math.Cos(lobes * a + id) + 0.20 * Noise.Fbm(Math.Cos(a) * 1.4, Math.Sin(a) * 1.4, id + 0.5, 2, seed);
                        double hang = lod == 2 ? curtain * ((i % 3 == 0 ? 1 : -0.5) + 0.8 * Noise.Fbm(i * 0.8, r * 0.4, id + 0.5, 2, seed + 1)) : 0;
                        rows[r][i] = at + Way(a, wide * out_[r] * scallop * (1 + hang)) + Up(y);
                    }
                }
                Loops(m, rows);
            }
        }

        // a round plate, thick in the middle and sharp at its worn edge
        static void Plate(Model m, Vec c, Vec normal, double r, double thick, int points, int seed)
        {
            normal = normal.Unit;
            Vec side, other;
            Frame(normal, out side, out other);
            Vec[][] rows = new Vec[4][];
            double[] size = { 0.55, 1, 1, 0.55 }, off = { -1, -0.16, 0.16, 1 };
            for (int k = 0; k < 4; k++)
            {
                rows[k] = new Vec[points];
                for (int i = 0; i < points; i++)
                {
                    double a = 2 * Math.PI * i / points, edge = r * (1 + 0.20 * Noise.Fbm(Math.Cos(a) * 1.8, Math.Sin(a) * 1.8, 0.5, 3, seed));
                    double bump = k == 0 || k == 3 ? 1 + 0.7 * Noise.Fbm(i * 0.9, k, 0.5, 2, seed + 3) : 1;
                    rows[k][i] = c + (side * Math.Cos(a) + other * Math.Sin(a)) * (edge * size[k]) + normal * (thick * off[k] * bump * 0.8);
                }
            }
            Loops(m, rows);
        }

        // A: how flat the whole is pressed, B: how thick the plates, C: how many
        static void Rose(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, big = z * (0.52 + 0.36 / s.A), heart = z * 0.12;
            int seed = s.Seed, all = Math.Max(6, (int)Math.Round(40 * s.C)), n = Math.Max(5, all * Pick(lod, 100, 100, 30) / 100);
            m.Lump(Up(heart * 0.3), big * 0.42, heart * 0.3 + Deep(z), big * 0.42, Math.Min(1, lod), 0.10, seed, 0);
            for (int k = 0; k < n; k++)
            {
                // Plates grown out of one heart every way but down. Each has the heart in its own plane, so they stand
                // edge outwards, like the petals of a rose.
                double q = (k + 0.3) / all, y = 1 - 1.02 * q, r = Math.Sqrt(Math.Max(0, 1 - y * y)), a = k * 2.39996 + 0.6 * R(seed, k);
                Vec d = new Vec(Math.Cos(a) * r, y, Math.Sin(a) * r), any = new Vec(R(seed, k + 100) - 0.5, R(seed, k + 200) - 0.5, R(seed, k + 300) - 0.5);
                if (k == 0) d = Up(1);
                Vec normal = (any - d * Vec.Dot(any, d)).Unit;
                double size = Math.Min(big * 0.46, z * 0.43) * (k == 0 ? 1 : 0.70 + 0.36 * R(seed, k + 400)), rise = Math.Min(big * 0.42, z * 0.40);
                Vec at = Up(heart) + new Vec(d.X * big * 0.42, k == 0 ? z - heart - size * 0.96 : d.Y * rise, d.Z * big * 0.42);
                Plate(m, at, normal, size, z * 0.034 * s.B, Pick(lod, 15, 11, 7), seed + k * 3);
            }
        }

        // ---- the living worlds: part 0 is wood, stalk or shell, part 1 leaf, cap or petal ----

        // a root running out from a trunk and down into the ground
        static void Roots(Model m, ShapeSpec s, int n, double length, double thick, int lod)
        {
            for (int k = 0; k < n; k++)
            {
                double a = 2 * Math.PI * (k + 0.6 * R(s.Seed, k + 700)) / n, l = length * (0.7 + 0.5 * R(s.Seed, k + 710)), bend = 0.9 * (R(s.Seed, k + 720) - 0.5);
                Vec[] path = Path(Pick(lod, 7, 4, 2), delegate(double t) { return Way(a + bend * t * t, l * (0.10 + 0.90 * t)) + Up(thick * 1.6 * Math.Pow(1 - t, 2) - (thick * 0.6 + l * 0.16) * t * t); });
                Horn(m, path, delegate(double t) { return thick * (1 - 0.8 * t); }, Pick(lod, 7, 5, 3), null);
            }
        }

        // a parasol tree: a buttressed trunk that carries ribbed roofs one above another
        static void Canopy(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed;
            double[] high = { 0.93, 0.70, 0.50 }, wide = { 0.46, 0.33, 0.20 };
            Func<double, Vec> trunk = delegate(double y) { double q = Clamp(y / z); return new Vec(z * 0.05 * Math.Sin(q * 3.6), y, z * 0.035 * Math.Sin(q * 5 + 1)); };
            if (s.Part == 0)
            {
                Lathe(m, Pick(lod, 20, 10, 5), Pick(lod, 25, 10, 5), delegate(double t) { return trunk(Mix(-Deep(z), z * 0.95, t)); }, delegate(double t, double a)
                {
                    double y = Math.Max(0, Mix(-Deep(z), z * 0.95, t)), foot = Math.Exp(-y / (z * 0.10));
                    return z * (0.042 - 0.024 * t + foot * (0.030 + 0.135 * Math.Pow(Math.Abs(Math.Cos(2.5 * a)), 3))) * (1 + 0.06 * Math.Sin(5 * a + t * 9));
                });
                // the ribs that hold each roof up
                for (int tier = 0; tier < 3; tier++)
                {
                    int ribs = Pick(lod, 10, 10, 0);
                    for (int k = 0; k < ribs; k++)
                    {
                        double a = 2 * Math.PI * k / ribs + tier, y = z * high[tier], r = z * wide[tier];
                        Vec from = trunk(y - z * 0.13), to = trunk(y) + Way(a, r * 0.86) - Up(z * 0.018);
                        Horn(m, Path(Pick(lod, 5, 3, 2), delegate(double t) { return from + (to - from) * t + Up(z * 0.035 * Math.Sin(Math.PI * t)); }), delegate(double t) { return z * (0.009 - 0.006 * t); }, Pick(lod, 5, 3, 3), null);
                    }
                }
                Roots(m, s, Pick(lod, 9, 9, 0), z * 0.34, z * 0.020, lod);
                return;
            }
            for (int tier = 0; tier < 3; tier++)
            {
                int folds = 13 - 2 * tier, sides = lod == 2 ? folds * 4 : lod == 1 ? folds * 2 : 9;
                double y = z * high[tier], r = z * wide[tier];
                double[] at = { 0.16, 0.60, 0.95, 1.0, 0.80, 0.45, 0.10 }, up = { 0.045, 0.030, -0.020, -0.012, 0.045, 0.078, 0.090 };
                Vec[][] rows = new Vec[at.Length][];
                for (int k = 0; k < at.Length; k++)
                {
                    rows[k] = new Vec[sides];
                    for (int i = 0; i < sides; i++)
                    {
                        double a = 2 * Math.PI * i / sides, fold = Math.Cos(folds * a), edge = at[k] * at[k];
                        double out_ = r * at[k] * (1 + 0.055 * fold * edge + 0.10 * Noise.Fbm(Math.Cos(a), Math.Sin(a), tier + 0.5, 2, seed));
                        rows[k][i] = trunk(y) + Way(a, out_) + Up(z * up[k] * (0.6 + wide[tier]) + z * 0.012 * fold * edge);
                    }
                }
                Loops(m, rows);
            }
            // tassels from the rim of the highest roof
            for (int k = 0; k < Pick(lod, 26, 9, 0); k++)
            {
                double a = 2 * Math.PI * k / Pick(lod, 26, 9, 1), l = z * (0.05 + 0.12 * R(seed, k + 30));
                Vec from = trunk(z * high[0]) + Way(a, z * wide[0] * 0.93) - Up(z * 0.012);
                Horn(m, Path(3, delegate(double t) { return from - Up(l * t); }), delegate(double t) { return z * 0.0045 * (0.5 + 1.8 * t * (1.05 - t) * 2); }, 4, null);
            }
        }

        // a ribbed, coiled shell on its edge in the ground, mouth forward, with fronds grown up round it
        static void Ammonite(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, grow = 0.113, turns = 3.4 * 2 * Math.PI, big = z * 0.74, end = -0.62;
            int seed = s.Seed;
            Vec c = Up(z * 0.335);
            // along the coil: how far out its middle line is, and how thick it is there
            Func<double, double> line = delegate(double a) { return big * Math.Exp(grow * (a - turns)); };
            if (s.Part == 0)
            {
                int parts = Pick(lod, 118, 58, 32), sides = Pick(lod, 14, 10, 5), inner = Pick(lod, 4, 4, 1);
                Vec[][] rows = new Vec[parts + 1 + inner][];
                for (int k = 0; k < rows.Length; k++)
                {
                    bool back = k > parts;
                    // past the mouth the skin turns in and runs back inside
                    double t = back ? 1 - 0.022 * (k - parts) : k / (double)parts, a = Mix(0, turns, t), r = line(a), w = end - a + turns;
                    double thick = r * 0.275 * (back ? 0.88 - 0.03 * (k - parts) : 1), rib = back ? 1 : 1 + 0.085 * Math.Sin(a * 5) * (lod == 2 ? 1 : 0.4);
                    if (!back && t > 0.985) rib *= 1.10;                       // the lip
                    Vec outward = new Vec(Math.Cos(w), Math.Sin(w), 0), mid = c + outward * (r * 0.735);
                    rows[k] = new Vec[sides];
                    for (int i = 0; i < sides; i++)
                    {
                        double b = 2 * Math.PI * i / sides;
                        rows[k][i] = mid + outward * (Math.Cos(b) * thick * rib) + new Vec(0, 0, Math.Sin(b) * thick * 1.12 * rib);
                    }
                }
                Loops(m, rows);
                m.Lump(c, big * 0.05, big * 0.05, big * 0.028, Math.Min(1, lod), 0, seed, 0);
                return;
            }
            int fronds = Pick(lod, 17, 11, 6);
            for (int k = 0; k < fronds; k++)
            {
                // in clumps of four
                double clump = 1.57 * (k / 4) + 0.9, a = clump + 1.5708 * k, h = z * (k % 4 == 0 ? 0.46 : 0.18 + 0.20 * R(seed, k)) * (0.8 + 0.4 * R(seed, k / 4 + 30)), away = z * (0.46 + 0.10 * R(seed, k / 4 + 40)), wide = h * 0.14;
                int id = k;
                Vec foot = Way(clump, away) + Way(a, z * 0.03), side = Way(a + 1.571, 1);
                foot.Z *= 0.70;
                Sheet(m, delegate(double u, double v)
                {
                    double w = wide * (0.25 + 1.5 * Math.Pow(v, 0.7) * (1 - 0.80 * v)) * (1 + 0.16 * Math.Sin(v * 22 + id));
                    return foot + side * (u * w) + Up(v * (h + z * 0.08) - z * 0.08) + Way(a, h * (0.38 * v * v + 0.05 * u * u) + h * 0.03 * Math.Sin(v * 9 + u * 2));
                }, delegate(double u, double v) { return h * 0.010 * (1.1 - v); }, Pick(lod, 4, 2, 1), Pick(lod, 9, 5, 3));
            }
        }

        // the tallest of trees: a fluted trunk bare for a third of its height, then bough over bough
        static void Sequoia(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed;
            if (s.Part == 0)
            {
                Lathe(m, Pick(lod, 22, 12, 6), Pick(lod, 26, 11, 6), delegate(double t) { double y = Mix(-Deep(z), z * 0.985, Math.Pow(t, 1.25)); return new Vec(z * 0.012 * Math.Sin(y / z * 5), y, 0); }, delegate(double t, double a)
                {
                    double y = Math.Max(0, Mix(-Deep(z), z * 0.985, Math.Pow(t, 1.25))), q = y / z;
                    double flute = 0.5 + 0.5 * Math.Cos(9 * a + 2 * Math.Sin(a));
                    return z * (0.047 * Math.Pow(1 - q, 0.85) + 0.055 * Math.Exp(-q * 17) * (0.55 + 0.9 * flute)) * (1 - 0.10 * flute * (1 - q)) + 0.05;
                });
                Roots(m, s, Pick(lod, 11, 11, 0), z * 0.17, z * 0.013, lod);
                for (int k = 0; k < Pick(lod, 9, 9, 0); k++)
                {
                    double a = k * 2.39996, y = z * (0.14 + 0.02 * k), l = z * (0.02 + 0.04 * R(seed, k));
                    Horn(m, Path(2, delegate(double t) { return Way(a, z * 0.030 + l * t) + Up(y + l * 0.25 * t); }), delegate(double t) { return z * 0.006 * (1 - 0.6 * t); }, 5, null);
                }
                return;
            }
            int boughs = Pick(lod, 66, 40, 16);
            for (int k = 0; k < boughs; k++)
            {
                double q = Math.Pow((k + 0.3) / boughs, 0.92), y = z * Mix(0.30, 0.965, q), a = k * 2.39996, l = z * (0.175 * Math.Pow(1 - q, 0.62) + 0.020) * (0.82 + 0.36 * R(seed, k)), wide = l * (0.40 + 0.25 * q) * (lod == 0 ? 1.7 : lod == 1 ? 1.25 : 1);
                int id = k;
                Vec side = Way(a + 1.571, 1);
                // each a drooping, lobed pad of needles, thick in the middle
                Sheet(m, delegate(double u, double v)
                {
                    double lobes = 1 + 0.22 * Math.Sin(v * 15 + id) * Math.Abs(u), w = wide * Math.Pow(Math.Sin(Math.PI * Mix(0.10, 0.94, Math.Pow(v, 0.8))), 0.7) * lobes;
                    return Way(a, z * 0.010 + l * v) + side * (u * w) + Up(y + l * (0.30 * v - 0.62 * v * v) - w * 0.42 * u * u);
                }, delegate(double u, double v) { return l * 0.10 * (1 - 0.85 * u * u) * Math.Sin(Math.PI * Mix(0.15, 0.95, v)) + 0.05; }, Pick(lod, 5, 3, 2), Pick(lod, 5, 4, 3));
            }
            Horn(m, Path(4, delegate(double t) { return new Vec(0, z * Mix(0.92, 1.0, t), 0); }), delegate(double t) { return z * 0.022 * (1 - 0.97 * t); }, Pick(lod, 8, 6, 4), null);
        }

        // a wood of one tree: a trunk of many stems, and limbs that have let down roots to stand on
        static void Banyan(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, limbs = 9;
            Func<int, double, Vec> limb = delegate(int k, double t)
            {
                double a = 2 * Math.PI * (k + 0.5 * R(seed, k)) / limbs, l = z * (0.62 + 0.28 * R(seed, k + 10));
                return Way(a + 0.45 * t * (R(seed, k + 20) - 0.5), z * 0.04 + l * t) + Up(z * (0.30 + 0.05 * R(seed, k + 30) + 0.52 * t - 0.30 * t * t));
            };
            if (s.Part == 0)
            {
                for (int k = 0; k < 7; k++)
                {
                    double a = 2 * Math.PI * k / 7, thick = z * (0.050 + 0.022 * R(seed, k + 40));
                    Vec[] path = Path(Pick(lod, 11, 6, 3), delegate(double t) { double y = Mix(-Deep(z), z * 0.40, t), q = Clamp(y / (z * 0.40)); return Way(a + 1.5 * q, z * (0.055 + 0.13 * Math.Pow(1 - q, 3))) + Up(y); });
                    Horn(m, path, delegate(double t) { return thick * (1.15 - 0.45 * t); }, Pick(lod, 9, 6, 4), delegate(double t, double w) { return 1 + 0.16 * Math.Sin(3 * w + 4 * t); });
                }
                for (int k = 0; k < limbs; k++)
                {
                    int id = k;
                    Horn(m, Path(Pick(lod, 9, 5, 3), delegate(double t) { return limb(id, t); }), delegate(double t) { return z * 0.036 * (1 - 0.75 * t); }, Pick(lod, 8, 5, 3), null);
                    for (int r = 0; r < Pick(lod, 3, 3, 1); r++)
                    {
                        double t0 = lod == 0 ? 0.62 : 0.40 + 0.22 * r + 0.10 * R(seed, k * 3 + r + 50), girth = z * (0.008 + 0.009 * R(seed, k * 3 + r + 90));
                        Vec from = limb(k, t0), to = new Vec(from.X, 0, from.Z) + Way(6.28 * R(seed, k * 3 + r + 130), z * 0.03) - Up(Deep(z) * 0.9 + z * 0.04);
                        Horn(m, Path(Pick(lod, 5, 3, 2), delegate(double t) { return from + (to - from) * t + Way(k + r, z * 0.012 * Math.Sin(t * 5)); }), delegate(double t) { return girth * (0.7 + 1.3 * Math.Pow(t, 5)); }, Pick(lod, 6, 4, 3), null);
                    }
                }
                Roots(m, s, Pick(lod, 9, 9, 0), z * 0.36, z * 0.024, lod);
                return;
            }
            for (int k = 0; k < limbs; k++)
                for (int r = 0; r < Pick(lod, 3, 3, 2); r++)
                {
                    double b = z * (0.150 + 0.055 * R(seed, k * 3 + r + 200)) * (r == 0 ? 1.1 : 0.95) * (lod == 0 ? 1.2 : 1);
                    Vec at = limb(k, r == 0 ? 0.98 : r == 1 ? 0.66 : 0.36) + Up(z * (0.055 + 0.055 * r));
                    m.Lump(at, b, b * 0.46, b, lod == 2 ? 2 : lod == 1 ? 1 : 0, 0.30, seed + k * 5 + r, 0);
                }
            m.Lump(Up(z * 0.83), z * 0.27, z * 0.15, z * 0.27, lod == 2 ? 2 : lod == 1 ? 1 : 0, 0.30, seed + 77, 0);
        }

        // ribbed lanterns hung from stalks that bow under them
        static void Lantern(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = 4;
            for (int k = 0; k < n; k++)
            {
                double h = z * (k == 0 ? 1 : 0.42 + 0.34 * R(seed, k)), a = k == 0 ? 0.4 : 0.4 + 2.1 * k, reach = h * 0.52;
                Vec foot = Way(a + 3.0, z * (k == 0 ? 0.10 : 0.13));
                Func<double, Vec> stalk = delegate(double t)
                {
                    double y = t < 0.62 ? Math.Sin(t / 0.62 * Math.PI / 2) : Math.Cos((t - 0.62) / 0.38 * 0.70);
                    return foot + Way(a, reach * Math.Pow(t, 1.7)) + Up(t <= 0 ? h * t : h * 0.985 * y);
                };
                double low = -(Deep(z)) / h;
                if (s.Part == 0)
                {
                    Horn(m, Path(Pick(lod, 22, 11, 6), delegate(double t) { double g = Mix(low, 1, t); return g < 0 ? foot + Up(h * g) : stalk(g); }), delegate(double t) { return h * (0.046 * Math.Pow(1 - t, 0.9) + 0.010); }, Pick(lod, 10, 6, 4),
                         delegate(double t, double w) { return 1 + 0.10 * Math.Cos(5 * w); });
                    // spurs up the stalk
                    for (int i = 0; i < Pick(lod, 7, 7, 0); i++)
                    {
                        double t0 = 0.10 + 0.09 * i, b = a + 2.4 * i;
                        Vec at = stalk(t0);
                        Horn(m, Path(2, delegate(double t) { return at + Way(b, h * (0.02 + 0.05 * t)) + Up(h * 0.035 * t * t); }), delegate(double t) { return h * 0.013 * (1 - 0.95 * t); }, 5, null);
                    }
                    continue;
                }
                Vec hang = stalk(1);
                double size = h * (k == 0 ? 0.235 : 0.26);
                int ribs = 8, sides = Pick(lod, ribs * 5, ribs * 2, 8);
                // the lantern: pinched at the top, widest below its middle, drawn to a tip
                Lathe(m, Pick(lod, 16, 9, 5), sides, delegate(double t) { return hang + Up(size * 0.12 - size * 1.95 * t); }, delegate(double t, double w)
                {
                    double body = Math.Pow(Math.Sin(Math.PI * Math.Pow(Mix(0.03, 0.985, t), 0.85)), 0.72) * (t > 0.7 ? 1 - 0.45 * Math.Pow((t - 0.7) / 0.3, 1.5) : 1);
                    return size * 0.70 * body * (1 + 0.13 * Math.Pow(Math.Abs(Math.Cos(ribs * w / 2)), 6) * Math.Sin(Math.PI * t) - 0.04) + 0.03;
                });
                // the leaves it hangs between
                for (int i = 0; i < Pick(lod, 6, 5, 0); i++)
                {
                    double b = 2 * Math.PI * i / Pick(lod, 6, 5, 1) + 0.4;
                    Vec side = Way(b + 1.571, 1);
                    Sheet(m, delegate(double u, double v)
                    {
                        double w = size * 0.30 * Math.Sin(Math.PI * Mix(0.16, 0.985, v));
                        return hang + Up(size * (0.16 + 0.25 * v - 0.75 * v * v)) + Way(b, size * (0.06 + 0.95 * v)) + side * (u * w) - Up(w * 0.25 * u * u);
                    }, delegate(double u, double v) { return size * 0.02; }, Pick(lod, 3, 2, 1), Pick(lod, 6, 4, 2));
                }
            }
            if (s.Part == 0) Roots(m, s, Pick(lod, 10, 10, 0), z * 0.32, z * 0.022, lod);
        }

        // a toadstool with a ring of gills, and its young
        static void Toadstool(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = Pick(lod, 5, 5, 3);
            for (int k = 0; k < n; k++)
            {
                double h = z * (k == 0 ? 1 : 0.46 - 0.075 * k), cap = h * (k == 0 ? 0.44 : 0.36), depth = h * (k == 0 ? 0.24 : 0.30), lean = 0.10 + 0.18 * R(seed, k), way = k == 0 ? 1 : 2.1 * k + 0.6;
                Vec foot = k == 0 ? new Vec(0, 0, 0) : Way(way, z * (0.23 + 0.035 * k));
                double brim = h - depth;
                Func<double, Vec> stem = delegate(double y) { double q = Clamp(y / h); return foot + Way(way, h * lean * q * q) + Up(y); };
                Vec under = stem(brim);
                // the skin of the cap, row by row from under its brim to its top, and that much inside it
                double[] cr = { 0.86, 0.985, 1.0, 0.93, 0.74, 0.46, 0.16 }, cy = { 0.06, -0.06, 0.02, 0.26, 0.60, 0.88, 1.0 };
                int id = k;
                Func<int, double, double, Vec> skin = delegate(int i, double a, double inside)
                {
                    double wave = 0.10 * Noise.Fbm(Math.Cos(a) * 1.5, Math.Sin(a) * 1.5, id + 0.5, 2, seed);
                    return under + Way(a, cap * cr[i] * (1 + wave) - inside) + Up(depth * (cy[i] + 0.7 * wave * (1 - cy[i])) - inside);
                };
                if (s.Part == 0)
                {
                    double deep = Deep(z) * (k == 0 ? 1 : 0.8);
                    Lathe(m, Pick(lod, 16, 8, 4), Pick(lod, 16, 9, 6), delegate(double t) { return stem(Mix(-deep, brim + depth * 0.45, t)); }, delegate(double t, double a)
                    {
                        double q = Clamp(Mix(-deep, brim, t) / brim);
                        return h * (0.062 + 0.055 * Math.Exp(-q * 6) + 0.030 * Math.Pow(q, 6)) * (1 + 0.05 * Math.Sin(7 * a + 3 * q));
                    });
                    // the skirt left where the cap tore free
                    if (lod > 0)
                    {
                        Vec at = stem(brim * 0.72);
                        int sides = Pick(lod, 24, 10, 6);
                        Vec[][] rows = new Vec[4][];
                        double[] r = { 0.055, 0.150, 0.155, 0.060 }, y = { -0.005, -0.060, -0.052, 0.018 };
                        for (int i = 0; i < 4; i++)
                        {
                            rows[i] = new Vec[sides];
                            for (int j = 0; j < sides; j++) { double a = 2 * Math.PI * j / sides; rows[i][j] = at + Way(a, h * r[i] * (1 + (i == 1 || i == 2 ? 0.07 * Math.Sin(6 * a) : 0))) + Up(h * (y[i] + (i == 1 || i == 2 ? 0.010 * Math.Sin(6 * a + 1) : 0))); }
                        }
                        Loops(m, rows);
                    }
                    // the gills: a disc folded in and out all the way round
                    int gills = k == 0 ? 34 : 18, round = lod == 2 ? gills * 2 : Pick(lod, 0, 17, 8);
                    double[] gr = { 0.13, 0.55, 0.93, 0.93, 0.20 }, gy = { 0.05, -0.06, 0.015, 0.05, 0.20 };
                    // The middle model is also what a craft lands on, and the cap has none of its own: it is filled here, just
                    // under the skin of the cap that hides it.
                    Vec[][] disc = new Vec[lod == 1 ? 2 + cr.Length - 1 : gr.Length][];
                    for (int i = 0; i < disc.Length; i++)
                    {
                        disc[i] = new Vec[round];
                        for (int j = 0; j < round; j++)
                        {
                            if (lod == 1 && i > 1) { disc[i][j] = skin(i - 1, 2 * Math.PI * j / round, 0.35); continue; }
                            double fold = lod == 2 && (i == 1 || i == 0) ? (j % 2 == 0 ? 0.045 : -0.045) : 0;
                            disc[i][j] = under + Way(2 * Math.PI * j / round, cap * gr[i]) + Up(depth * gy[i] * 1.6 + cap * fold);
                        }
                    }
                    Loops(m, disc);
                    continue;
                }
                {
                    int sides = Pick(lod, 34, 17, 9);
                    Vec[][] rows = new Vec[cr.Length][];
                    for (int i = 0; i < cr.Length; i++)
                    {
                        rows[i] = new Vec[sides];
                        for (int j = 0; j < sides; j++) rows[i][j] = skin(i, 2 * Math.PI * j / sides, 0);
                    }
                    Loops(m, rows);
                    // warts
                    int warts = k == 0 ? Pick(lod, 26, 9, 0) : Pick(lod, 7, 0, 0);
                    for (int i = 0; i < warts; i++)
                    {
                        double q = Math.Sqrt((i + 0.6) / warts) * 0.90, a = i * 2.39996, b = cap * (0.035 + 0.045 * R(seed, i + 30 + k * 40));
                        double rise = 1.0 - 0.72 * Math.Pow(q, 2.6) - 0.10 * q;
                        m.Lump(under + Way(a, cap * q) + Up(depth * rise), b, b * 0.55, b, 1, 0.15, seed + i, 0);
                    }
                }
            }
        }

        // long leaves wound up a twisted stem, buoyed by bladders
        static void Kelp(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed;
            Func<double, Vec> stem = delegate(double y) { double q = Clamp(y / z); return Way(5.2 * q, z * 0.075 * Math.Sin(Math.PI * q)) + Up(y); };
            if (s.Part == 0)
            {
                for (int k = 0; k < 3; k++)
                    Horn(m, Path(Pick(lod, 26, 12, 6), delegate(double t) { double y = Mix(-Deep(z), z * 0.97, t), q = Clamp(y / z); return stem(y) + Way(2.094 * k + 15 * q, z * (0.020 * (1 - 0.7 * q) + 0.09 * Math.Pow(1 - q, 8))); }), delegate(double t) { return z * (0.024 - 0.018 * t); }, Pick(lod, 8, 5, 3), null);
                for (int k = 0; k < Pick(lod, 13, 13, 0); k++)
                {
                    double q = 0.16 + 0.80 * (k + 0.5) / 13, b = z * 0.030 * (1.15 - 0.5 * q);
                    m.Lump(stem(z * q) + Way(k * 2.39996, z * 0.050) + Up(b), b, b * 1.5, b, lod == 2 ? 2 : 1, 0.04, seed + k, 0);
                }
                Roots(m, s, Pick(lod, 12, 12, 0), z * 0.22, z * 0.014, lod);
                return;
            }
            int n = Pick(lod, 24, 16, 9);
            for (int k = 0; k < n; k++)
            {
                double q = (k + 0.5) / n, y0 = z * Mix(0.04, 0.70, q), a = k * 2.39996, l = z * (0.46 - 0.12 * q) * (0.85 + 0.3 * R(seed, k)), wide = l * 0.135 * (lod == 0 ? 1.7 : 1);
                int id = k;
                Vec from = stem(y0);
                Sheet(m, delegate(double u, double v)
                {
                    // out, up and round the stem, its edges ruffled
                    double b = a + 1.5 * v, w = wide * Math.Pow(Math.Sin(Math.PI * Mix(0.07, 0.97, Math.Pow(v, 0.75))), 0.8);
                    Vec across = (Way(b + 1.571, 0.75) + Up(0.45 - 1.1 * v) + Way(b, -0.35)).Unit;
                    return from + Way(b, z * 0.02 + l * (0.60 * Math.Sin(v * 2.3))) + Up(l * (0.80 * v - 0.12 * v * v)) + across * (u * w) + Way(b, wide * 0.28 * u * u * Math.Sin(v * 26 + (u > 0 ? 0 : 2) + id));
                }, delegate(double u, double v) { return l * 0.006 * (1.3 - Math.Abs(u)); }, Pick(lod, 4, 2, 1), Pick(lod, 14, 7, 4));
            }
        }

        // fern shoots still rolled up at their heads
        static void Fiddlehead(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed, n = 5;
            for (int k = 0; k < n; k++)
            {
                double h = z * (k == 0 ? 1 : 0.40 + 0.42 * R(seed, k)), a = k * 2.39996 + 0.5, head = h * 0.165, coil = 2 * Math.PI * (1.55 + 0.5 * R(seed, k + 5)), straight = h - head, thick = h * 0.036;
                Vec foot = k == 0 ? new Vec(0, 0, 0) : Way(a, z * 0.13), over = Way(a + 0.4, 1);
                double bow = h * 0.10, low = -Deep(z);
                double shaft = straight * 1.02, roll = head * coil * 0.55, whole = shaft - low + roll;
                // up a bowed stalk, then round and round inward
                Func<double, Vec> at = delegate(double g)
                {
                    double d = g * whole + low;
                    if (d < shaft) { double q = Clamp(d / shaft); return foot + over * (-bow * Math.Sin(Math.PI * q)) + Up(d < 0 ? d : straight * q); }
                    double c = (d - shaft) / roll, w = coil * c, r = head * (1 - 0.80 * c);
                    // starts straight up on the back side of the coil and turns over forward
                    return foot + Up(straight) + over * (head * 1.0 - r * Math.Cos(w) - (head - r) * 0.15) + Up(r * Math.Sin(w));
                };
                int parts = Pick(lod, 46, 22, 11);
                if (s.Part == 0)
                {
                    Horn(m, Path(parts, at), delegate(double t) { double d = Clamp((t * whole + low) / (whole + low)); return thick * (1.25 - 0.95 * d); }, Pick(lod, 9, 6, 4), delegate(double t, double w) { return 1 + 0.12 * Math.Cos(2 * w); });
                    continue;
                }
                // a double row of leaflets along the back, larger towards the roll
                int leaves = Pick(lod, k == 0 ? 54 : 34, k == 0 ? 30 : 18, k == 0 ? 14 : 8);
                for (int i = 0; i < leaves; i++)
                {
                    double g = Mix((0.22 * shaft - low) / whole, 0.965, (i + 0.5) / leaves), d = g * whole + low, q = Clamp((d - shaft) / roll);
                    Vec p = at(g), along = (at(Math.Min(1, g + 0.004)) - at(g - 0.004)).Unit, side = Vec.Cross(along, over).Length > 0.05 ? Vec.Cross(along, over).Unit : Way(a + 2, 1);
                    Vec flat = Way(a + 0.4 + 1.571, 1), back = Vec.Cross(along, flat).Unit;
                    double l = h * 0.105 * (0.45 + 0.75 * Math.Sin(Math.PI * Math.Min(1, 0.15 + 0.6 * d / shaft))) * (1 - 0.72 * q) * (lod == 0 ? 1.5 : 1), sign = i % 2 == 0 ? 1 : -1;
                    Vec outward = (flat * sign + back * 0.75 + along * 0.45).Unit, across = (along - outward * Vec.Dot(along, outward)).Unit;
                    Sheet(m, delegate(double u, double v)
                    {
                        double w = l * 0.30 * Math.Sin(Math.PI * Mix(0.14, 0.97, Math.Pow(v, 0.8)));
                        return p + outward * (l * v) + across * (u * w) + back * (-l * 0.35 * v * v) + Up(-l * 0.10 * u * u);
                    }, delegate(double u, double v) { return l * 0.018; }, 2, Pick(lod, 4, 2, 2));
                }
            }
            if (s.Part == 0) Roots(m, s, Pick(lod, 9, 9, 0), z * 0.24, z * 0.022, lod);
        }

        // a screw shell stood on its mouth, and dark leaves about its foot
        static void Turret(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size, whorls = 7.5, lean = 0.20;
            int seed = s.Seed;
            if (s.Part == 0)
            {
                Func<double, Vec> axis = delegate(double y) { return new Vec(lean * y, y, 0); };
                Lathe(m, Pick(lod, 78, 34, 15), Pick(lod, 26, 14, 8), delegate(double t) { return axis(Mix(-Deep(z), z, t)); }, delegate(double t, double a)
                {
                    double y = Mix(-Deep(z), z, t), q = Clamp(y / z), cone = z * 0.245 * Math.Pow(1 - q, 0.92) + z * 0.004;
                    // the seam climbs once round for each whorl, which are taller the lower they are
                    double turn = whorls * (1 - Math.Pow(1 - q, 1.0)) * 1.0 - a / (2 * Math.PI), f = turn - Math.Floor(turn);
                    double belly = Math.Pow(Math.Sin(Math.PI * Mix(0.02, 0.98, f)), 0.55), rib = lod == 2 ? 0.030 * Math.Sin(a * 13 + y * 0.2) * belly : 0;
                    return cone * (0.74 + 0.30 * belly + rib);
                });
                return;
            }
            int n = Pick(lod, 19, 13, 8);
            for (int k = 0; k < n; k++)
            {
                double q = (k + 0.5) / n, a = k * 2.39996 + 0.3, l = z * (0.50 - 0.18 * q) * (0.85 + 0.3 * R(seed, k)), wide = l * 0.135, rise = 1.15 - 0.55 * q;
                Vec side = Way(a + 1.571, 1);
                Sheet(m, delegate(double u, double v)
                {
                    double w = wide * Math.Pow(Math.Sin(Math.PI * Mix(0.20, 0.985, Math.Pow(v, 0.9))), 0.8);
                    return Way(a, z * 0.21 + l * 0.75 * v) + side * (u * w) + Up(-z * 0.07 + l * (rise * v - 0.95 * v * v * v) + w * 0.55 * u * u);
                }, delegate(double u, double v) { return l * 0.013 * (1.15 - v) * (1.2 - Math.Abs(u)); }, Pick(lod, 4, 2, 2), Pick(lod, 10, 5, 3));
            }
        }

        // one flower, open to the sky, on the ground
        static void Blossom(Model m, ShapeSpec s, int lod)
        {
            double z = s.Size;
            int seed = s.Seed;
            if (s.Part == 0)
            {
                // the cup it sits in, stamens, and sepals flat on the ground
                Lathe(m, Pick(lod, 12, 7, 4), Pick(lod, 25, 12, 7), delegate(double t) { return Up(Mix(-Deep(z), z * 0.30, t)); }, delegate(double t, double a) { double y = Math.Max(0, Mix(-Deep(z), z * 0.30, t)) / z; return z * (0.13 + 0.30 * y + 0.10 * Math.Exp(-y * 22)) * (1 + 0.05 * Math.Cos(10 * a)); });
                int n = Pick(lod, 27, 27, 6);
                for (int k = 0; k < n; k++)
                {
                    double a = k * 2.39996, r = z * 0.018 * Math.Sqrt(k), h = z * (0.92 - 0.009 * k) * (k == 0 ? 1.08 : 0.9 + 0.12 * R(seed, k));
                    Vec[] path = Path(Pick(lod, 7, 4, 3), delegate(double t) { return Way(a, r + z * (0.05 + 0.0045 * k) * t * t) + Up(Mix(z * 0.22, h, t)); });
                    Horn(m, path, delegate(double t) { return z * 0.0075 * (lod == 0 ? 1.8 : 1); }, Pick(lod, 5, 4, 3), null);
                    m.Lump(path[path.Length - 1], z * 0.017, z * 0.030, z * 0.017, lod == 2 ? 1 : 0, 0.05, seed + k, 0);
                }
                for (int k = 0; k < Pick(lod, 9, 9, 5); k++)
                {
                    double a = 2 * Math.PI * k / Pick(lod, 9, 9, 5) + 0.3, l = z * (0.80 + 0.15 * R(seed, k + 60));
                    Vec side = Way(a + 1.571, 1);
                    Sheet(m, delegate(double u, double v)
                    {
                        double w = l * 0.19 * Math.Pow(Math.Sin(Math.PI * Mix(0.24, 0.985, v)), 0.8);
                        return Way(a, z * 0.12 + l * v) + side * (u * w) + Up(z * (0.10 + 0.14 * v - 0.30 * v * v) + w * 0.30 * u * u);
                    }, delegate(double u, double v) { return l * 0.016 * (1.2 - v); }, Pick(lod, 3, 2, 1), Pick(lod, 7, 4, 3));
                }
                return;
            }
            // three whorls of petals, the inmost standing, the outmost laid open
            for (int whorl = 0; whorl < 3; whorl++)
            {
                int n = 5 + 2 * whorl;
                for (int k = 0; k < n; k++)
                {
                    double a = 2 * Math.PI * (k + 0.5 * whorl) / n + 0.15 * (R(seed, k + whorl * 20) - 0.5), l = z * (0.86 + 0.13 * whorl) * (0.93 + 0.12 * R(seed, k + whorl * 20 + 80)), open = 0.16 + 0.36 * whorl, wide = l * (0.34 - 0.04 * whorl);
                    int id = k + 7 * whorl;
                    Vec side = Way(a + 1.571, 1);
                    Sheet(m, delegate(double u, double v)
                    {
                        // cupped, drawn in at the foot, its edge rolled back and ruffled
                        double w = wide * Math.Pow(Math.Sin(Math.PI * Mix(0.13, 0.93, Math.Pow(v, 0.95))), 0.75), bend = open * (0.75 + 0.45 * v) + 0.30 * Math.Pow(v, 5);
                        double ruffle = l * 0.022 * Math.Sin(v * 13 + 4 * u + id) * u * u * v;
                        double reach = l * (Math.Sin(bend * 0.9) * v), rise = l * (Math.Cos(bend * 0.9) * v);
                        return Way(a, z * 0.10 + reach - w * 0.42 * u * u * (1 - 0.7 * v)) + side * (u * w) + Up(z * 0.20 + rise + w * 0.20 * u * u + ruffle);
                    }, delegate(double u, double v) { return l * 0.012 * (1.25 - v) * (1.15 - Math.Abs(u)); }, Pick(lod, 6, 4, 2), Pick(lod, 9, 5, 3));
                }
            }
        }
    }
}
