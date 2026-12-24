using System;
using System.Collections.Generic;

// The shapes that stand on each world. Every one is built from its family, its three settings and the world's own
// seed, at three levels of detail (2: close, 1, 0: far).
namespace PhoenixTex
{
    public enum Shape
    {
        // stone and ice
        Columns, Spires, Arch, Boulders, Shards, Crystals, Penitentes, Stacks, Chimneys, Mounds, Yardangs, Cones,
        Slabs, Needles, Pedestals, Coral, Rosette,
        // living
        Parasol, Conifer, Palm, Spiral, Bulbs, Mushrooms, Tree, Ribbons, Fern,
        // small things underfoot
        Pebbles, Chips, Cobbles, Splinters, Nodules, Tuft, Flowers, Shrub, Sprouts, Buttons,
        // between the pebbles and the landmarks: a boulder; the stones fallen round a landmark's foot; a tuft of grass
        Rock, Rubble, Grass,
        // stones that a pull from above has lifted off the ground
        Hanging,
        // slabs of broken ground that stand up out of it
        Upturned,
        // the giants (Colossi.cs), one to a world: of crystal, ice, glass and stone
        Cluster, Geode, Fan, Wave, Sails, Tusks, Twist, Crown, Fin, Balanced, Ring, Hopper, Diamond, Organ, Terraces, Rose, Split,
        // and of the living worlds, each of a kind of its own
        Canopy, Ammonite, Sequoia, Banyan, Lantern, Toadstool, Kelp, Fiddlehead, Turret, Blossom
    }

    public sealed class ShapeSpec
    {
        public Shape Kind;
        public double Size;                    // metres: about how tall or wide it stands
        public double A = 1, B = 1, C = 1;     // what each means is said at each shape
        public int Seed;
        public int Part;                       // a giant of two materials: which of its two models this is
    }

    public static class Structures
    {
        static double R(int seed, int k) { return Noise.Unit(k, 77, 5, seed); }

        // how deep a plant is rooted: plants stand upright on a slope, so the further out, the deeper
        static double Root(double away) { return 0.3 + 0.45 * away; }

        static int Sides(int full, int lod) { return Math.Max(3, (int)Math.Round(full * (lod == 2 ? 1.0 : lod == 1 ? 0.62 : 0.42))); }

        static Vec Round(double angle, double radius) { return new Vec(Math.Cos(angle) * radius, 0, Math.Sin(angle) * radius); }

        // a curve from "from", heading "toward", bending towards "bend" as it goes
        static Vec[] Curve(Vec from, Vec toward, Vec bend, double length, int parts)
        {
            Vec[] p = new Vec[parts + 1];
            p[0] = from;
            Vec heading = toward.Unit;
            for (int i = 1; i <= parts; i++)
            {
                p[i] = p[i - 1] + heading * (length / parts);
                heading = (heading + bend * (1.0 / parts)).Unit;
            }
            return p;
        }

        static double[] Taper(int parts, double from, double to)
        {
            double[] r = new double[parts + 1];
            for (int i = 0; i <= parts; i++) r[i] = from + (to - from) * i / parts;
            return r;
        }

        // painted from a living world's atlas of bark and leaf
        public static bool IsLiving(Shape kind)
        {
            return kind >= Shape.Parasol && kind <= Shape.Fern || kind >= Shape.Tuft && kind <= Shape.Buttons;
        }

        // A block broken out of something bigger: a box with some of its corners and edges struck off along flat faces. half: half
        // its breadth, height and depth before it was tipped so that its own up points along "up".
        static void Broken(Model m, Vec at, Vec half, Vec up, double turned, int cuts, int seed)
        {
            List<List<Vec>> sides = new List<List<Vec>>();
            for (int axis = 0; axis < 3; axis++)
                for (int s = -1; s <= 1; s += 2)
                {
                    List<Vec> side = new List<Vec>();
                    for (int k = 0; k < 4; k++)
                    {
                        double a = k == 0 || k == 3 ? -1 : 1, b = k < 2 ? -1 : 1;
                        side.Add(axis == 0 ? new Vec(s, a, b) : axis == 1 ? new Vec(a, s, b) : new Vec(a, b, s));
                    }
                    sides.Add(side);
                }
            for (int c = 0; c < cuts; c++)
            {
                double y = 1.5 * (R(seed, c + 200) - 0.5), a = c * 2.39996 + 1.4 * R(seed, c + 220), flat = Math.Sqrt(1 - y * y);
                Vec n = new Vec(Math.Cos(a) * flat, y, Math.Sin(a) * flat);
                Strike(sides, n, 0.78 + 0.42 * R(seed, c + 240));
            }
            up = up.Unit;
            Vec right = Vec.Cross(new Vec(Math.Sin(turned), 0, Math.Cos(turned)), up);
            right = right.Length > 1e-3 ? right.Unit : new Vec(1, 0, 0);
            Vec ahead = Vec.Cross(right, up);
            List<Vec> t = new List<Vec>();
            foreach (List<Vec> side in sides)
            {
                if (side.Count < 3) continue;
                // outward, whichever way round it was cut
                Vec middle = new Vec(0, 0, 0), n = new Vec(0, 0, 0);
                foreach (Vec p in side) middle = middle + p * (1.0 / side.Count);
                for (int k = 0; k < side.Count; k++) n = n + Vec.Cross(side[k] - middle, side[(k + 1) % side.Count] - middle);
                bool outward = Vec.Dot(n, middle) > 0;
                for (int k = 1; k + 1 < side.Count; k++)
                    foreach (Vec p in new[] { side[0], side[outward ? k : k + 1], side[outward ? k + 1 : k] })
                        t.Add(at + right * (p.X * half.X) + up * (p.Y * half.Y) + ahead * (p.Z * half.Z));
            }
            m.Solid(t);
        }

        // takes away all of a block that lies beyond a plane, and closes it there
        static void Strike(List<List<Vec>> sides, Vec n, double far)
        {
            List<Vec> rim = new List<Vec>();
            for (int s = 0; s < sides.Count; s++)
            {
                List<Vec> old = sides[s], left = new List<Vec>();
                for (int k = 0; k < old.Count; k++)
                {
                    Vec a = old[k], b = old[(k + 1) % old.Count];
                    double da = Vec.Dot(a, n) - far, db = Vec.Dot(b, n) - far;
                    if (da <= 0) left.Add(a);
                    if (da <= 0 == db <= 0) continue;
                    // from the same end each time, so that both sides of an edge are cut at one place
                    bool first = a.X != b.X ? a.X < b.X : a.Y != b.Y ? a.Y < b.Y : a.Z < b.Z;
                    Vec p = first ? a + (b - a) * (da / (da - db)) : b + (a - b) * (db / (db - da));
                    left.Add(p);
                    rim.Add(p);
                }
                sides[s] = left;
            }
            if (rim.Count < 6) return;
            Vec middle = new Vec(0, 0, 0);
            foreach (Vec p in rim) middle = middle + p * (1.0 / rim.Count);
            Vec u = (rim[0] - middle).Unit, v = Vec.Cross(n, u);
            rim.Sort(delegate(Vec a, Vec b) { return Math.Atan2(Vec.Dot(a - middle, v), Vec.Dot(a - middle, u)).CompareTo(Math.Atan2(Vec.Dot(b - middle, v), Vec.Dot(b - middle, u))); });
            // each corner came from two sides
            List<Vec> face = new List<Vec>();
            foreach (Vec p in rim) if (face.Count == 0 || (face[face.Count - 1] - p).Length > 1e-9 && (face[0] - p).Length > 1e-9) face.Add(p);
            sides.Add(face);
        }

        // faces meeting at less than this many degrees are shaded as one rounded surface
        public const double Crease = 50;

        public static Model Build(ShapeSpec s, int lod) { return Build(s, lod, true); }

        // cut: false leaves the close model's faces whole where the picture turns (to check the cutting against)
        public static Model Build(ShapeSpec s, int lod, bool cut)
        {
            if (Colossi.Is(s.Kind)) return Colossi.Build(s, lod);
            Model m = new Model();
            double z = s.Size;
            int seed = s.Seed;
            bool living = IsLiving(s.Kind);
            // Plants are painted to and fro across their atlas, and every face of the close model that crosses a turn is
            // cut in three: a longer repeat means fewer turns. Repeating every 4 m or more, a bush or a tuft lies on one
            // run of the picture, about a hundred pixels to the metre. Further off, where a tree is a few dozen pixels
            // high and the most of them stand, the models are left whole.
            m.Tile = living ? Math.Max(4.0, z * 0.7) : Math.Max(0.6, z * 0.45);
            m.CutAtTurns = cut && lod == 2;
            int parts = lod == 2 ? 8 : lod == 1 ? 5 : 3;
            switch (s.Kind)
            {
                case Shape.Columns:            // A: how unequal the heights, B: how they lean, C: how many
                {
                    int n = (int)(13 * s.C);
                    for (int i = 0; i < n; i++)
                    {
                        double a = i * 2.39996, r = z * 0.13 * Math.Sqrt(i);
                        double h = z * Math.Max(0.15, 1 - s.A * (0.55 * R(seed, i) + 0.35 * Math.Sqrt(i / (double)n)));
                        if (lod == 0 && i > 6) break;
                        m.Prism(Round(a, r) + new Vec(0, -0.3, 0), new Vec(s.B * 0.12, 1, s.B * 0.05), z * 0.13, h, 4 + lod, z * 0.01, R(seed, 1) * 6);
                    }
                    break;
                }
                case Shape.Spires:             // A: bulges, B: size of the cap (0: none), C: how many
                {
                    int n = Math.Max(1, (int)(3 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * (k == 0 ? 1 : 0.35 + 0.4 * R(seed, k)), foot = h * 0.16;
                        Vec at = k == 0 ? new Vec(0, -0.4, 0) : Round(2 * Math.PI * R(seed, k + 9), z * (0.22 + 0.25 * R(seed, k + 3))) + new Vec(0, -0.4, 0);
                        int rows = parts + 2;
                        Vec[] path = new Vec[rows];
                        double[] radius = new double[rows];
                        for (int i = 0; i < rows; i++)
                        {
                            double q = i / (rows - 1.0);
                            path[i] = at + new Vec(0, h * q, 0) + Round(q * 4 + k, foot * 0.18 * q);
                            radius[i] = foot * (1 - 0.72 * q) * (1 + s.A * 0.38 * Math.Sin(q * 17 + seed % 7 + k));
                        }
                        if (s.B > 0) { radius[rows - 2] = foot * 0.62 * s.B; radius[rows - 1] = foot * 0.28 * s.B; }
                        else radius[rows - 1] = foot * 0.03;
                        m.Tube(path, radius, Sides(9, lod), 0.16, seed + k, 0.12);
                    }
                    break;
                }
                case Shape.Arch:               // A: thickness, B: how high against its span, C: broken off (above 1)
                {
                    int rows = parts * 2 + 1;
                    double span = z * 0.9, high = z * s.B;
                    Vec[] path = new Vec[rows];
                    double[] radius = new double[rows];
                    for (int i = 0; i < rows; i++)
                    {
                        double a = Math.PI * i / (rows - 1.0);
                        path[i] = new Vec(-Math.Cos(a) * span, Math.Sin(a) * high - 0.5, Math.Sin(a * 3) * z * 0.05);
                        radius[i] = z * 0.14 * s.A * (1 + 0.9 * Math.Pow(Math.Abs(Math.Cos(a)), 2));
                    }
                    m.Tube(path, radius, Sides(9, lod), 0.25, seed, 0.07);
                    for (int k = 0; k < 4; k++)
                        m.Lump(Round(2 * Math.PI * R(seed, k), span * (0.7 + 0.6 * R(seed, k + 4))), z * 0.10, z * 0.07, z * 0.10, lod == 2 ? 1 : 0, 0.4, seed + k, 0);
                    break;
                }
                case Shape.Boulders:           // A: flattened (small), B: ragged, C: how many
                {
                    int n = Math.Max(2, (int)(5 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double big = z * (k == 0 ? 0.55 : 0.16 + 0.2 * R(seed, k));
                        Vec at = k == 0 ? new Vec(0, big * s.A * 0.45, 0) : Round(2 * Math.PI * R(seed, k + 5), z * (0.55 + 0.35 * R(seed, k + 8))) + new Vec(0, big * s.A * 0.3, 0);
                        m.Lump(at, big, big * s.A, big * (0.75 + 0.5 * R(seed, k + 2)), Math.Max(0, lod - (k == 0 ? 0 : 1)), 0.30 * s.B, seed + k * 3, 0.1);
                    }
                    break;
                }
                case Shape.Shards:             // A: splay, B: width, C: how many
                {
                    int n = Math.Max(3, (int)(9 * s.C * (lod == 0 ? 0.55 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996 + R(seed, k), h = z * (k == 0 ? 1 : 0.3 + 0.55 * R(seed, k + 2)), lean = s.A * (0.15 + 0.55 * R(seed, k + 4));
                        Vec foot = Round(a, z * 0.14 * Math.Sqrt(k)) + new Vec(0, -0.3, 0);
                        Vec[] spine = Curve(foot, new Vec(Math.Cos(a) * lean, 1, Math.Sin(a) * lean), new Vec(0, 0, 0), h, lod == 2 ? 4 : 2);
                        m.Blade(spine, Taper(spine.Length - 1, h * 0.13 * s.B, 0.01), Round(a + 1.571, 1), h * 0.035);
                    }
                    break;
                }
                case Shape.Crystals:           // A: splay, B: thickness, C: how many
                {
                    int n = Math.Max(1, (int)(8 * s.C * (lod == 0 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996 + R(seed, k), h = z * (k == 0 ? 0.8 : 0.25 + 0.45 * R(seed, k + 2)), lean = s.A * (k == 0 ? 0.1 : 0.3 + 0.7 * R(seed, k + 4));
                        double thick = h * 0.11 * s.B;
                        m.Prism(Round(a, z * 0.09 * Math.Sqrt(k)) + new Vec(0, -0.25, 0), new Vec(Math.Cos(a) * lean, 1, Math.Sin(a) * lean), thick, h,
                                4 + lod, thick * 1.9, R(seed, k + 6) * 6);
                    }
                    break;
                }
                case Shape.Penitentes:         // A: how far they lean, B: width, C: how crowded
                {
                    int rows = lod == 0 ? 2 : 3, along = lod == 0 ? 3 : (int)(5 * s.C);
                    for (int i = 0; i < rows; i++)
                        for (int k = 0; k < along; k++)
                        {
                            int id = i * 16 + k;
                            double h = z * (0.45 + 0.55 * R(seed, id));
                            Vec foot = new Vec((k - along / 2.0) * z * 0.30 / s.C + z * 0.08 * R(seed, id + 3), -0.3, (i - 1) * z * 0.42 + z * 0.1 * R(seed, id + 5));
                            Vec[] spine = Curve(foot, new Vec(s.A * 0.35, 1, 0), new Vec(s.A * 0.25, 0, 0), h, lod == 2 ? 4 : 2);
                            m.Blade(spine, Taper(spine.Length - 1, h * 0.14 * s.B, 0.01), new Vec(1, 0, 0.15), h * 0.045);
                        }
                    break;
                }
                case Shape.Stacks:             // A: how flat the stones, B: how crooked the pile, C: how many
                {
                    int n = Math.Max(2, (int)(5 * s.C));
                    if (lod == 0 && n > 2) n--;                       // far off, one stone fewer and the pile as high
                    double y = -0.3, total = 0;
                    for (int k = 0; k < n; k++) total += 1 - 0.55 * k / n;
                    for (int k = 0; k < n; k++)
                    {
                        double half = z * (1 - 0.55 * k / n) / total * 0.5, wide = half * (1.3 + 0.5 * R(seed, k)) / Math.Max(0.3, s.A) * 0.75;
                        y += half;
                        m.Lump(new Vec((R(seed, k + 3) - 0.5) * half * s.B, y, (R(seed, k + 7) - 0.5) * half * s.B), wide, half * 1.08, wide * 0.9, Math.Max(0, lod - 1), 0.20, seed + k * 5, 0);
                        y += half * 0.92;
                    }
                    break;
                }
                case Shape.Chimneys:           // A: lean of the sides, B: width of the mouth, C: how many
                {
                    int n = Math.Max(1, (int)(3 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * (k == 0 ? 1 : 0.3 + 0.45 * R(seed, k)), foot = h * 0.22 * s.A, mouth = h * 0.11 * s.B;
                        Vec at = k == 0 ? new Vec(0, -0.4, 0) : Round(2 * Math.PI * R(seed, k + 9), z * 0.35) + new Vec(0, -0.4, 0);
                        int sides = Sides(10, lod);
                        double[] up = { 0, 0.3, 0.7, 0.94, 1.0, 0.97, 0.78 };
                        double[] wide = { foot, foot * 0.6, mouth * 1.15, mouth * 1.5, mouth * 1.2, mouth * 0.75, mouth * 0.45 };
                        Vec[][] rings = new Vec[up.Length][];
                        Vec[] middles = new Vec[up.Length];
                        for (int i = 0; i < up.Length; i++)
                        {
                            middles[i] = at + new Vec(0, h * up[i], 0);
                            rings[i] = new Vec[sides];
                            for (int j = 0; j < sides; j++)
                                rings[i][j] = middles[i] + Round(2 * Math.PI * j / sides, wide[i] * (1 + 0.35 * Noise.Fbm(j * 0.9, i * 0.8, k, 3, seed)));
                        }
                        // the skin up the outside and down into the throat
                        for (int i = 0; i + 1 < up.Length; i++)
                        {
                            Vec core = (middles[i] + middles[i + 1]) * 0.5;
                            for (int j = 0; j < sides; j++)
                            {
                                Vec inside = core;
                                if (i >= 4) inside = core + (rings[i][j] - core) * 1.6;       // the throat looks inward
                                m.Quad(rings[i][j], rings[i][(j + 1) % sides], rings[i + 1][(j + 1) % sides], rings[i + 1][j], inside);
                            }
                        }
                        for (int j = 0; j < sides; j++)
                            m.Face(rings[up.Length - 1][j], rings[up.Length - 1][(j + 1) % sides], middles[up.Length - 1], middles[up.Length - 1] - new Vec(0, h, 0));
                    }
                    break;
                }
                case Shape.Mounds:             // A: height against width, B: ragged, C: little ones about
                {
                    m.Lump(new Vec(0, z * 0.05, 0), z * 0.6, z * 0.34 * s.A, z * 0.55, lod, 0.22 * s.B, seed, 0);
                    int n = (int)(6 * s.C);
                    for (int k = 0; k < n && !(lod == 0 && k > 2); k++)
                    {
                        double big = z * (0.08 + 0.13 * R(seed, k));
                        m.Lump(Round(2 * Math.PI * R(seed, k + 3), z * (0.45 + 0.4 * R(seed, k + 5))), big, big * 0.7 * s.A, big, Math.Max(0, lod - 1), 0.2 * s.B, seed + k, 0);
                    }
                    break;
                }
                case Shape.Yardangs:           // A: length, B: height, C: how many ridges
                {
                    int n = Math.Max(1, (int)(3 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        int rows = parts * 2;
                        double len = z * 1.3 * s.A * (k == 0 ? 1 : 0.4 + 0.4 * R(seed, k)), h = z * 0.36 * s.B * (k == 0 ? 1 : 0.6);
                        Vec at = k == 0 ? new Vec(0, 0, 0) : new Vec((R(seed, k + 2) - 0.5) * z * 1.4, 0, (k % 2 == 0 ? 1 : -1) * z * (0.4 + 0.2 * R(seed, k)));
                        Vec[] path = new Vec[rows];
                        double[] radius = new double[rows];
                        for (int i = 0; i < rows; i++)
                        {
                            double q = i / (rows - 1.0), body = Math.Sin(Math.PI * Math.Pow(q, 0.6));    // blunt upwind, long tail
                            path[i] = at + new Vec((q - 0.4) * len, h * 0.55 * body - 0.3, 0);
                            radius[i] = 0.02 + h * 0.62 * body;
                        }
                        m.Tube(path, radius, Sides(8, lod), 0.22, seed + k, 0);
                    }
                    break;
                }
                case Shape.Cones:              // A: steepness, B: crater width, C: how many
                {
                    int n = Math.Max(1, (int)(4 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * 0.5 * s.A * (k == 0 ? 1 : 0.3 + 0.5 * R(seed, k)), foot = h / s.A * 1.1, lip = foot * 0.30 * s.B;
                        Vec at = k == 0 ? new Vec(0, -0.3, 0) : Round(2 * Math.PI * R(seed, k + 9), z * (0.6 + 0.3 * R(seed, k + 1))) + new Vec(0, -0.3, 0);
                        Vec[] path = { at, at + new Vec(0, h * 0.45, 0), at + new Vec(0, h * 0.92, 0), at + new Vec(0, h, 0), at + new Vec(0, h * 0.72, 0) };
                        double[] radius = { foot, foot * 0.62, lip * 1.35, lip, lip * 0.25 };
                        m.Tube(path, radius, Sides(11, lod), 0.18, seed + k, 0);
                    }
                    break;
                }
                case Shape.Slabs:              // A: tilt, B: thickness, C: how many
                {
                    int n = Math.Max(2, (int)(6 * s.C));
                    for (int k = 0; k < n && !(lod == 0 && k > 3); k++)
                    {
                        double a = R(seed, k) * 6.28, wide = z * (k == 0 ? 0.55 : 0.2 + 0.25 * R(seed, k + 2)), tilt = s.A * (0.25 + 0.6 * R(seed, k + 4));
                        Vec foot = k == 0 ? new Vec(0, 0, 0) : Round(2 * Math.PI * R(seed, k + 6), z * (0.3 + 0.4 * R(seed, k + 8)));
                        Vec up = new Vec(Math.Cos(a) * tilt, 1, Math.Sin(a) * tilt).Unit;
                        m.Plate(foot + new Vec(0, -0.4, 0), up, Round(a + 1.571, 1), wide * 0.8, wide * 1.45, wide * 0.20 * s.B, lod == 2 ? 11 : lod == 1 ? 7 : 5, seed + k * 7);
                    }
                    break;
                }
                case Shape.Needles:            // A: height spread, B: thickness, C: how many
                {
                    int n = Math.Max(3, (int)(11 * s.C * (lod == 0 ? 0.5 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, h = z * (k == 0 ? 1 : Math.Max(0.12, 0.85 - s.A * 0.7 * R(seed, k + 1)));
                        Vec foot = Round(a, z * 0.085 * Math.Sqrt(k)) + new Vec(0, -0.4, 0);
                        Vec[] path = Curve(foot, new Vec((R(seed, k + 2) - 0.5) * 0.2, 1, (R(seed, k + 3) - 0.5) * 0.2), new Vec(0, 0, 0), h, lod == 2 ? 4 : 2);
                        m.Tube(path, Taper(path.Length - 1, h * 0.065 * s.B, 0.01), Sides(7, lod), 0.2, seed + k, 0.25);
                    }
                    break;
                }
                case Shape.Pedestals:          // A: cap width, B: stem thickness, C: how many
                {
                    int n = Math.Max(1, (int)(3 * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * (k == 0 ? 1 : 0.35 + 0.35 * R(seed, k));
                        Vec at = k == 0 ? new Vec(0, -0.4, 0) : Round(2 * Math.PI * R(seed, k + 9), z * (0.6 + 0.3 * R(seed, k + 2))) + new Vec(0, -0.4, 0);
                        double stem = h * 0.11 * s.B, cap = h * 0.38 * s.A;
                        Vec[] path = { at, at + new Vec(0, h * 0.2, 0), at + new Vec(0, h * 0.55, 0), at + new Vec(0, h * 0.68, 0), at + new Vec(0, h * 0.8, 0), at + new Vec(0, h, 0) };
                        double[] radius = { stem * 2.2, stem, stem * 0.85, cap, cap * 0.92, cap * 0.25 };
                        m.Tube(path, radius, Sides(11, lod), 0.2, seed + k, 0.05);
                    }
                    break;
                }
                case Shape.Coral:              // A: spread, B: thickness, C: how deep it branches
                {
                    int depth = lod == 2 ? (int)Math.Round(3 * s.C) : lod == 1 ? 2 : 1;
                    for (int k = 0; k < 3; k++)
                        Branch(m, Round(2.1 * k, z * 0.08) + new Vec(0, -0.3, 0), new Vec(Math.Cos(2.1 * k) * 0.4 * s.A, 1, Math.Sin(2.1 * k) * 0.4 * s.A),
                               z * (0.45 + 0.15 * R(seed, k)), z * 0.07 * s.B, depth, s.A, seed + k * 11, Sides(6, lod), 0.35);
                    break;
                }
                case Shape.Rosette:            // A: how upright, B: petal width, C: how many
                {
                    int n = Math.Max(4, (int)(12 * s.C * (lod == 0 ? 0.5 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, q = k / (double)n, len = z * (1.1 - 0.5 * q);
                        Vec out_ = Round(a, 1);
                        Vec[] spine = Curve(new Vec(0, -0.15, 0), out_ + new Vec(0, 0.3 + s.A * q, 0), new Vec(0, 1.4 * s.A, 0), len, lod == 2 ? 5 : 3);
                        double[] width = new double[spine.Length];
                        for (int i = 0; i < width.Length; i++) width[i] = z * 0.17 * s.B * Math.Sin(Math.PI * (0.12 + 0.88 * i / (width.Length - 1.0)));
                        m.Blade(spine, width, Round(a + 1.571, 1), z * 0.022);
                    }
                    break;
                }

                // ---- living: stems painted from the left half of the world's atlas, leaves from the right ----
                case Shape.Parasol:            // A: cap width, B: trunk, C: how many tiers
                {
                    Bark(m);
                    Vec[] trunk = Curve(new Vec(0, -0.4, 0), new Vec(0.06, 1, 0), new Vec(-0.1, 0, 0.05), z * 0.92, parts);
                    m.Tube(trunk, Taper(parts, z * 0.055 * s.B, z * 0.028 * s.B), Sides(8, lod), 0.12, seed, 0.05);
                    Leaf(m);
                    int tiers = Math.Max(1, (int)(2 * s.C));
                    for (int t = 0; t < tiers; t++)
                    {
                        Vec c = trunk[parts - t * Math.Max(1, parts / 3)];
                        double wide = z * 0.42 * s.A * (1 - 0.28 * t);
                        Vec[] path = { c + new Vec(0, -z * 0.02, 0), c + new Vec(0, z * 0.015, 0), c + new Vec(0, z * 0.075, 0), c + new Vec(0, z * 0.11, 0) };
                        double[] radius = { wide * 0.55, wide, wide * 0.6, wide * 0.05 };
                        m.Tube(path, radius, Sides(13, lod), 0.16, seed + t + 3, 0);
                    }
                    break;
                }
                case Shape.Conifer:            // A: width, B: droop, C: tiers
                {
                    Bark(m);
                    Vec[] trunk = Curve(new Vec(0, -0.4, 0), new Vec(0, 1, 0), new Vec(0, 0, 0), z * 0.9, 3);
                    m.Tube(trunk, Taper(3, z * 0.04, z * 0.012), Sides(6, lod), 0.1, seed, 0);
                    Leaf(m);
                    int tiers = lod == 2 ? (int)(6 * s.C) : lod == 1 ? 4 : 2;
                    for (int t = 0; t < tiers; t++)
                    {
                        double q = t / (double)tiers, y = z * (0.22 + 0.7 * q), wide = z * 0.24 * s.A * (1 - 0.75 * q);
                        Vec[] path = { new Vec(0, y - z * 0.05 * s.B, 0), new Vec(0, y + z * 0.02, 0), new Vec(0, y + z * (0.62 / tiers + 0.07), 0) };
                        double[] radius = { wide, wide * 0.55, wide * 0.04 };
                        m.Tube(path, radius, Sides(11, lod), 0.28, seed + t, 0);
                    }
                    break;
                }
                case Shape.Palm:               // A: frond length, B: droop, C: how many fronds
                {
                    Bark(m);
                    Vec[] trunk = Curve(new Vec(0, -0.4, 0), new Vec(0.22, 1, 0), new Vec(-0.35, 0, 0), z * 0.82, parts);
                    m.Tube(trunk, Taper(parts, z * 0.048, z * 0.026), Sides(7, lod), 0.14, seed, 0.2);
                    Leaf(m);
                    int n = (int)(9 * s.C * (lod == 0 ? 0.6 : 1));
                    Vec top = trunk[parts];
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2 * Math.PI / n + R(seed, k);
                        Vec[] spine = Curve(top, Round(a, 1) + new Vec(0, 0.75 - 0.5 * R(seed, k + 4), 0), new Vec(0, -1.7 * s.B, 0), z * 0.46 * s.A, lod == 2 ? 6 : 3);
                        double[] width = new double[spine.Length];
                        for (int i = 0; i < width.Length; i++) width[i] = z * 0.075 * Math.Sin(Math.PI * (0.08 + 0.9 * i / (width.Length - 1.0)));
                        m.Blade(spine, width, Round(a + 1.571, 1), z * 0.006);
                    }
                    break;
                }
                case Shape.Spiral:             // A: how tight, B: thickness, C: how many
                {
                    int n = Math.Max(1, (int)(4 * s.C));
                    int rows = lod == 2 ? 22 : lod == 1 ? 14 : 8;
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * (k == 0 ? 1 : 0.35 + 0.45 * R(seed, k)), coil = h * 0.13;
                        double deep = Root(k == 0 ? 0 : z * 0.34);
                        Vec at = (k == 0 ? new Vec(0, 0, 0) : Round(2 * Math.PI * R(seed, k + 2), z * 0.34)) + new Vec(0, -deep, 0);
                        Vec[] path = new Vec[rows];
                        double[] radius = new double[rows];
                        for (int i = 0; i < rows; i++)
                        {
                            double q = i / (rows - 1.0);
                            path[i] = at + Round(q * 9 * s.A + k, coil * (0.25 + q)) + new Vec(0, (h + deep - 0.3) * q, 0);
                            radius[i] = h * 0.045 * s.B * (1 - 0.85 * q);
                        }
                        if (k % 2 == 0) Leaf(m); else Bark(m);
                        m.Tube(path, radius, Sides(6, lod), 0.05, seed + k, 0);
                    }
                    break;
                }
                case Shape.Bulbs:              // A: size of the bulbs, B: stalk height, C: how many
                {
                    int n = Math.Max(2, (int)(6 * s.C * (lod == 0 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, h = z * s.B * (k == 0 ? 0.9 : 0.3 + 0.5 * R(seed, k));
                        Bark(m);
                        Vec[] stalk = Curve(Round(a, z * 0.07 * Math.Sqrt(k)) + new Vec(0, -0.3, 0), new Vec(Math.Cos(a) * 0.25, 1, Math.Sin(a) * 0.25), new Vec(0, 0.2, 0), h, lod == 2 ? 5 : 3);
                        m.Tube(stalk, Taper(stalk.Length - 1, z * 0.03, z * 0.014), Sides(6, lod), 0.05, seed + k, 0);
                        Leaf(m);
                        double big = z * 0.12 * s.A * (0.6 + 0.6 * R(seed, k + 3));
                        m.Lump(stalk[stalk.Length - 1] + new Vec(0, big * 0.7, 0), big, big * 1.2, big, Math.Max(0, lod - 1), 0.08, seed + k, 0);
                    }
                    break;
                }
                case Shape.Mushrooms:          // A: cap width, B: cap depth, C: how many
                {
                    int n = Math.Max(1, (int)(5 * s.C * (lod == 0 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double h = z * (k == 0 ? 1 : 0.2 + 0.45 * R(seed, k)), cap = h * 0.36 * s.A;
                        double away = k == 0 ? 0 : z * (0.25 + 0.3 * R(seed, k + 6)), deep = Root(away);
                        Vec at = Round(2.39996 * k, away) + new Vec(0, -deep, 0);
                        Bark(m);
                        Vec[] stem = Curve(at, new Vec((R(seed, k + 1) - 0.5) * 0.4, 1, (R(seed, k + 2) - 0.5) * 0.4), new Vec(0, 0.3, 0), h * 0.82 + deep - 0.3, 4);
                        m.Tube(stem, Taper(4, h * 0.09, h * 0.055), Sides(7, lod), 0.08, seed + k, 0);
                        Leaf(m);
                        Vec c = stem[4];
                        Vec[] path = { c + new Vec(0, -h * 0.03, 0), c, c + new Vec(0, h * 0.14 * s.B, 0), c + new Vec(0, h * 0.24 * s.B, 0) };
                        double[] radius = { cap * 0.45, cap, cap * 0.68, cap * 0.06 };
                        m.Tube(path, radius, Sides(12, lod), 0.07, seed + k + 40, 0);
                    }
                    break;
                }
                case Shape.Tree:               // A: spread, B: size of the leaf masses, C: how deep it branches
                {
                    Bark(m);
                    int depth = lod == 2 ? (int)Math.Round(2 * s.C) : 1;
                    List<Vec> tips = new List<Vec>();
                    Vec[] trunk = Curve(new Vec(0, -0.4, 0), new Vec(0.05, 1, 0), new Vec(0, 0, 0), z * 0.42, 3);
                    m.Tube(trunk, Taper(3, z * 0.07, z * 0.05), Sides(8, lod), 0.18, seed, 0.1);
                    for (int k = 0; k < 3; k++)
                        Limb(m, trunk[3], new Vec(Math.Cos(2.1 * k + 1) * 0.8 * s.A, 1, Math.Sin(2.1 * k + 1) * 0.8 * s.A), z * 0.3, z * 0.042, depth, seed + k * 13, Sides(6, lod), tips);
                    Leaf(m);
                    for (int k = 0; k < tips.Count; k++)
                    {
                        if (lod == 0 && k % 2 == 1) continue;
                        double big = z * 0.17 * s.B * (0.75 + 0.5 * R(seed, k)) * (lod == 0 ? 1.4 : 1);
                        m.Lump(tips[k], big, big * 0.62, big, lod == 2 ? 1 : 0, 0.3, seed + k, 0);
                    }
                    break;
                }
                case Shape.Ribbons:            // A: waviness, B: width, C: how many
                {
                    int n = (int)(8 * s.C * (lod == 0 ? 0.5 : 1));
                    int rows = lod == 2 ? 10 : lod == 1 ? 6 : 4;
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, h = z * (k == 0 ? 1 : 0.35 + 0.55 * R(seed, k));
                        double away = z * 0.09 * Math.Sqrt(k), deep = Root(away);
                        Vec foot = Round(a, away) + new Vec(0, -deep, 0);
                        Vec[] spine = new Vec[rows + 1];
                        double[] width = new double[rows + 1];
                        for (int i = 0; i <= rows; i++)
                        {
                            double q = i / (double)rows;
                            spine[i] = foot + new Vec(Math.Sin(q * 7 * s.A + k) * z * 0.09 * q, (h + deep - 0.3) * q, Math.Cos(q * 5 * s.A + k) * z * 0.09 * q);
                            width[i] = z * 0.05 * s.B * (1 - 0.85 * q * q);
                        }
                        if (k % 3 == 0) Bark(m); else Leaf(m);
                        m.Blade(spine, width, Round(a, 1), z * 0.006);
                    }
                    break;
                }
                case Shape.Fern:               // A: arch, B: width, C: how many fronds
                {
                    int n = (int)(11 * s.C * (lod == 0 ? 0.55 : 1));
                    Leaf(m);
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, len = z * (0.7 + 0.5 * R(seed, k));
                        Vec[] spine = Curve(new Vec(0, z * 0.08, 0), Round(a, 0.6) + new Vec(0, 1.1, 0), new Vec(Math.Cos(a) * s.A, -1.9 * s.A, Math.Sin(a) * s.A), len, lod == 2 ? 8 : 4);
                        double[] width = new double[spine.Length];
                        for (int i = 0; i < width.Length; i++) width[i] = z * 0.12 * s.B * (1 - i / (width.Length - 0.6)) * (lod == 2 && i % 2 == 1 ? 0.45 : 1);
                        m.Blade(spine, width, Round(a + 1.571, 1), z * 0.008);
                    }
                    Bark(m);
                    m.Lump(new Vec(0, z * 0.06, 0), z * 0.12, z * 0.14, z * 0.12, lod == 2 ? 1 : 0, 0.3, seed, 0);
                    break;
                }

                // ---- underfoot ----
                case Shape.Pebbles:            // A: flattened, B: ragged, C: how many
                case Shape.Cobbles:
                case Shape.Nodules:
                {
                    int n = Math.Max(lod == 0 ? 1 : 2, (int)((s.Kind == Shape.Cobbles ? 4 : 9) * s.C * (lod == 0 ? 0.35 : lod == 1 ? 0.6 : 1)));
                    if (lod == 1 && s.Kind == Shape.Cobbles) n = Math.Max(2, n);
                    for (int k = 0; k < n; k++)
                    {
                        double big = z * (s.Kind == Shape.Cobbles ? 0.25 : 0.19) * (0.5 + R(seed, k));
                        Vec at = Round(k * 2.39996, z * 0.3 * Math.Sqrt(k)) + new Vec(0, big * s.A * (s.Kind == Shape.Nodules ? 0.75 : 0.3), 0);
                        // up close the first few are finer; the rest are small enough that rounded shading does it
                        m.Lump(at, big, big * s.A, big * (0.7 + 0.6 * R(seed, k + 3)), lod == 2 && k < 3 ? 1 : 0, 0.28 * s.B, seed + k, 0);
                        if (s.Kind == Shape.Nodules && lod == 2)
                            m.Lump(at + new Vec(big * 0.55, big * 0.6, big * 0.2), big * 0.45, big * 0.45, big * 0.45, 0, 0.2, seed + k + 50, 0);
                    }
                    break;
                }
                case Shape.Chips:              // A: tilt, B: width, C: how many
                case Shape.Splinters:
                {
                    int n = Math.Max(lod == 0 ? 2 : 3, (int)(10 * s.C * (lod == 0 ? 0.35 : lod == 1 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = R(seed, k) * 6.28, len = z * (0.3 + 0.5 * R(seed, k + 2)) * (s.Kind == Shape.Splinters ? 1.4 : 1);
                        Vec at = Round(k * 2.39996, z * 0.3 * Math.Sqrt(k)) + new Vec(0, -0.01, 0);
                        double up = s.Kind == Shape.Splinters ? 1.2 : 0.15 + 0.25 * s.A;
                        Vec[] spine = Curve(at, new Vec(Math.Cos(a), up, Math.Sin(a)), new Vec(0, 0, 0), len, 2);
                        double wide = len * (s.Kind == Shape.Splinters ? 0.09 : 0.28) * s.B;
                        m.Blade(spine, new[] { wide * 0.6, wide, 0.01 }, Round(a + 1.571, 1), wide * 0.35);
                    }
                    break;
                }
                case Shape.Tuft:               // A: droop, B: width, C: how many blades
                {
                    Leaf(m);
                    int n = Math.Max(4, (int)(16 * s.C * (lod == 0 ? 0.3 : lod == 1 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, len = z * (0.6 + 0.6 * R(seed, k));
                        Vec[] spine = Curve(Round(a, z * 0.06 * Math.Sqrt(k)) + new Vec(0, -0.05, 0), Round(a, 0.35) + new Vec(0, 1, 0), new Vec(Math.Cos(a) * s.A, -s.A, Math.Sin(a) * s.A), len, 3);
                        m.Blade(spine, Taper(3, z * 0.06 * s.B, 0.01), Round(a + 1.571, 1), z * 0.008);
                    }
                    break;
                }
                case Shape.Flowers:            // A: head size, B: stem height, C: how many
                {
                    int n = Math.Max(2, (int)(9 * s.C * (lod == 0 ? 0.35 : lod == 1 ? 0.65 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, h = z * s.B * (0.5 + 0.5 * R(seed, k));
                        Bark(m);
                        Vec[] stem = Curve(Round(a, z * 0.14 * Math.Sqrt(k)) + new Vec(0, -0.05, 0), new Vec(Math.Cos(a) * 0.2, 1, Math.Sin(a) * 0.2), new Vec(0, 0, 0), h, 2);
                        m.Tube(stem, Taper(2, z * 0.018, z * 0.012), 3, 0, seed, 0);
                        Leaf(m);
                        double head = z * 0.12 * s.A;
                        m.Lump(stem[2], head, head * 0.4, head, 0, 0.15, seed + k, 0);
                    }
                    break;
                }
                case Shape.Shrub:              // A: width, B: ragged, C: how many clumps
                {
                    int n = Math.Max(2, (int)(7 * s.C * (lod == 0 ? 0.4 : lod == 1 ? 0.65 : 1)));
                    Leaf(m);
                    for (int k = 0; k < n; k++)
                    {
                        double big = z * 0.28 * (0.6 + 0.7 * R(seed, k));
                        // the middle clump sits on the ground; the others rest on it at any height
                        m.Lump(Round(k * 2.39996, z * 0.22 * Math.Sqrt(k) * s.A) + new Vec(0, big * (k == 0 ? 0.6 : 0.6 + 0.5 * R(seed, k + 4)), 0), big, big * 0.8, big, lod == 2 ? 1 : 0, 0.35 * s.B, seed + k, 0);
                    }
                    break;
                }
                case Shape.Sprouts:            // A: curl, B: thickness, C: how many
                {
                    Leaf(m);
                    int n = Math.Max(3, (int)(10 * s.C * (lod == 0 ? 0.35 : lod == 1 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996, len = z * (0.5 + 0.7 * R(seed, k));
                        Vec[] stem = Curve(Round(a, z * 0.1 * Math.Sqrt(k)) + new Vec(0, -0.05, 0), new Vec(0, 1, 0), new Vec(Math.Cos(a) * 3 * s.A, -1.5 * s.A, Math.Sin(a) * 3 * s.A), len, lod == 2 ? 5 : 3);
                        m.Tube(stem, Taper(stem.Length - 1, z * 0.04 * s.B, z * 0.012), lod == 2 ? 4 : 3, 0, seed + k, 0);
                    }
                    break;
                }
                case Shape.Buttons:            // A: width, B: dome, C: how many
                {
                    int n = Math.Max(3, (int)(10 * s.C * (lod == 0 ? 0.35 : lod == 1 ? 0.6 : 1)));
                    for (int k = 0; k < n; k++)
                    {
                        double big = z * 0.2 * (0.5 + R(seed, k)) * s.A;
                        Vec at = Round(k * 2.39996, z * 0.34 * Math.Sqrt(k)) + new Vec(0, -0.04, 0);
                        Bark(m);
                        m.Tube(new[] { at, at + new Vec(0, big * 0.6, 0) }, new[] { big * 0.3, big * 0.22 }, 4, 0, seed, 0);
                        Leaf(m);
                        m.Lump(at + new Vec(0, big * 0.7, 0), big, big * 0.45 * s.B, big, lod == 2 ? 1 : 0, 0.1, seed + k, 0);
                    }
                    break;
                }

                // ---- between pebbles and landmarks ----
                case Shape.Rock:               // A: how flat, B: ragged, C: how many pieces broken off beside it
                {
                    double big = z * 0.5;
                    m.Lump(new Vec(0, big * s.A * 0.35, 0), big, big * s.A, big * (0.8 + 0.3 * R(seed, 1)), lod, 0.26 * s.B, seed, 0.16 * (R(seed, 2) - 0.5));
                    int n = lod == 0 ? 0 : (int)Math.Round(2.5 * s.C * (lod == 1 ? 0.5 : 1));
                    for (int k = 0; k < n; k++)
                    {
                        double small = z * (0.12 + 0.12 * R(seed, k + 3));
                        Vec at = Round(2 * Math.PI * R(seed, k + 6), z * (0.45 + 0.2 * R(seed, k + 9))) + new Vec(0, small * s.A * 0.3, 0);
                        m.Lump(at, small, small * s.A, small, 0, 0.3 * s.B, seed + k * 7, 0);
                    }
                    break;
                }
                case Shape.Rubble:             // the landmark's size; A: how flat, B: ragged, C: how many
                {
                    int n = Math.Max(3, (int)Math.Round((lod == 2 ? 9 : lod == 1 ? 6 : 4) * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        double big = z * (0.05 + 0.06 * R(seed, k)) * (k < 2 ? 1.6 : 1);
                        Vec at = Round(k * 2.39996 + R(seed, k + 4), z * (0.35 + 0.5 * R(seed, k + 8))) + new Vec(0, big * s.A * 0.2, 0);
                        m.Lump(at, big * (1.1 + 0.4 * R(seed, k + 12)), big * s.A, big, lod == 2 && k < 3 ? 1 : 0, 0.3 * s.B, seed + k * 5, 0);
                    }
                    break;
                }
                case Shape.Hanging:            // the highest hangs Size up; A: how flat they are, B: ragged, C: how many
                {
                    int n = Math.Max(3, (int)Math.Round((lod == 2 ? 11 : lod == 1 ? 7 : 5) * s.C));
                    for (int k = 0; k < n; k++)
                    {
                        // the biggest first: those are still there from afar
                        double big = z * (k == 0 ? 0.15 : 0.085 * Math.Pow(0.88, k) + 0.03 * R(seed, k)), up = k == 0 ? 0.80 : 0.24 + 0.66 * R(seed, k + 20);
                        Vec at = Round(k * 2.39996 + R(seed, k + 40), z * (k == 0 ? 0.04 : 0.16 + 0.34 * R(seed, k + 60))) + new Vec(0, z * up, 0);
                        Vec lean = new Vec(1.1 * (R(seed, k + 80) - 0.5), 1, 1.1 * (R(seed, k + 90) - 0.5));
                        Broken(m, at, new Vec(big * (1.0 + 0.5 * R(seed, k + 95)), big * s.A, big), lean, 6.28 * R(seed, k + 98), lod == 0 ? 3 : (int)Math.Round(8 * s.B), seed + k * 11);
                    }
                    // and what is still on the ground, in it by half
                    for (int k = 0; k < (lod == 0 ? 2 : 4); k++)
                    {
                        double big = z * (0.05 + 0.03 * R(seed, k + 100));
                        Broken(m, Round(k * 1.9 + R(seed, k + 110), z * (0.08 + 0.26 * R(seed, k + 120))) + new Vec(0, -0.25 * big, 0), new Vec(big * 1.3, big * s.A, big),
                               new Vec(0.5 * (R(seed, k + 130) - 0.5), 1, 0.5 * (R(seed, k + 140) - 0.5)), 6.28 * R(seed, k + 150), lod == 0 ? 3 : (int)Math.Round(8 * s.B), seed + k * 13 + 500);
                    }
                    break;
                }
                case Shape.Upturned:           // A: how steeply they stand, B: how thick, C: how many
                {
                    int n = Math.Max(2, (int)Math.Round((lod == 0 ? 5 : 8) * s.C));
                    double fall = 6.28 * R(seed, 1);              // they lean much the same way: the ground they were part of was pushed from one side
                    for (int k = 0; k < n; k++)
                    {
                        double wide = z * (k == 0 ? 0.52 : k == 1 ? 0.40 : 0.13 + 0.20 * R(seed, k + 10)), tip = (0.55 + 0.55 * R(seed, k + 20)) * s.A, a = fall + 0.9 * (R(seed, k + 30) - 0.5);
                        Vec up = new Vec(Math.Cos(a) * Math.Sin(tip), Math.Cos(tip), Math.Sin(a) * Math.Sin(tip));
                        Vec foot = k == 0 ? new Vec(0, 0, 0) : Round(k * 2.39996 + R(seed, k + 40), z * (0.34 + 0.42 * R(seed, k + 50)));
                        // more than a third of it stays in the ground
                        double rise = wide * Math.Sin(tip) * 0.45 - 0.3;
                        Broken(m, foot + new Vec(0, rise, 0), new Vec(wide, wide * (0.13 + 0.10 * R(seed, k + 60)) * s.B, wide * (0.75 + 0.5 * R(seed, k + 70))), up, a + 1.571, lod == 0 ? 4 : lod == 1 ? 6 : 9, seed + k * 17);
                    }
                    break;
                }
                case Shape.Grass:              // A: lean, B: blade width, C: how many blades. Open blades, drawn both sides
                {
                    m.Tile = z;                // the picture runs once from root to tip
                    if (lod == 0)
                    {
                        // far off, four thin blades, each one tapering triangle, stand for the tuft: no solid card
                        // that fills in where the nearer blades leave gaps
                        for (int k = 0; k < 4; k++)
                        {
                            double a = k * Math.PI / 2 + 0.4 + 0.5 * R(seed, k), len = z * (0.7 + 0.2 * R(seed, k + 2)), wide = z * 0.09;
                            Vec root = Round(a, z * 0.08) + new Vec(0, -0.03, 0);
                            Vec tip = root + Round(a, len * 0.25 * (0.5 + s.A)) + new Vec(0, len, 0);
                            Vec across = Round(a + 1.571, 1);
                            Vec facing = Vec.Cross(across, (tip - root).Unit).Unit;
                            m.Face(root - across * wide, root + across * wide, tip, (root + tip) * 0.5 - facing);
                        }
                        break;
                    }
                    int n = lod == 2 ? Math.Max(5, (int)(9 * s.C)) : Math.Max(3, (int)(5 * s.C));
                    int rows = lod == 2 ? 3 : 2;
                    for (int k = 0; k < n; k++)
                    {
                        double a = k * 2.39996 + R(seed, k);
                        double len = z * (0.55 + 0.45 * R(seed, k + 2)), wide = z * 0.045 * s.B;
                        Vec root = Round(a, z * 0.12 * Math.Sqrt(k)) + new Vec(0, -0.03, 0);
                        Vec lean = Round(a, 0.25 * s.A), bend = Round(a, 0.9 * s.A);
                        Vec[] spine = Curve(root, lean + new Vec(0, 1, 0), bend, len, rows);
                        Vec across = Round(a + 1.571, 1);
                        for (int i = 0; i < rows; i++)
                        {
                            double w0 = wide * (1 - i / (double)rows), w1 = Math.Max(0.002, wide * (1 - (i + 1.0) / rows));
                            Vec facing = Vec.Cross(across, (spine[i + 1] - spine[i]).Unit).Unit;
                            Vec middle = (spine[i] + spine[i + 1]) * 0.5;
                            m.Quad(spine[i] - across * w0, spine[i] + across * w0, spine[i + 1] + across * w1, spine[i + 1] - across * w1, middle - facing);
                        }
                    }
                    break;
                }
            }
            if (!living) { m.UFrom = 0; m.UWide = 1; }
            m.Smooth(Crease);
            m.Fold();
            return m;
        }

        static void Bark(Model m) { m.UFrom = 0.04; m.UWide = 0.42; }
        static void Leaf(Model m) { m.UFrom = 0.54; m.UWide = 0.42; }

        // coral: each branch ends in two thinner ones
        static void Branch(Model m, Vec from, Vec toward, double length, double thick, int depth, double spread, int seed, int sides, double lift)
        {
            Vec[] path = Curve(from, toward, new Vec(0, lift, 0), length, 3);
            m.Tube(path, Taper(3, thick, thick * (depth > 0 ? 0.62 : 0.35)), sides, 0.18, seed, 0.1);
            if (depth <= 0) return;
            for (int k = 0; k < 2; k++)
            {
                double a = 2 * Math.PI * R(seed, k + 2) + k * Math.PI;
                Vec next = (path[3] - path[2]).Unit + Round(a, 0.85 * spread);
                Branch(m, path[3], next, length * 0.72, thick * 0.62, depth - 1, spread, seed * 3 + k + 1, sides, lift);
            }
        }

        // a tree's limbs; the ends are remembered for the leaves
        static void Limb(Model m, Vec from, Vec toward, double length, double thick, int depth, int seed, int sides, List<Vec> tips)
        {
            Vec[] path = Curve(from, toward, new Vec(0, 0.3, 0), length, 3);
            m.Tube(path, Taper(3, thick, thick * 0.55), sides, 0.12, seed, 0.1);
            if (depth <= 1) { tips.Add(path[3]); return; }
            for (int k = 0; k < 2; k++)
            {
                double a = 2 * Math.PI * R(seed, k + 2) + k * Math.PI;
                Limb(m, path[3], (path[3] - path[2]).Unit + Round(a, 0.9), length * 0.66, thick * 0.55, depth - 1, seed * 3 + k + 1, sides, tips);
            }
        }
    }
}
