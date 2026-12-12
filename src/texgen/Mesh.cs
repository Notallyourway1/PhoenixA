using System;
using System.Collections.Generic;
using System.IO;

// Building blocks for the 3D structures Parallax stands on the ground, and the KSP model (.mu) they are saved as.
// Unity's way round: y is up, and a face is seen from the side that cross(b - a, c - a) points to.
namespace PhoenixTex
{
    public struct Vec
    {
        public double X, Y, Z;
        public Vec(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static Vec operator +(Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec operator -(Vec a, Vec b) { return new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec operator *(Vec a, double k) { return new Vec(a.X * k, a.Y * k, a.Z * k); }
        public double Length { get { return Math.Sqrt(X * X + Y * Y + Z * Z); } }
        public Vec Unit { get { double l = Length; return l > 1e-12 ? this * (1 / l) : new Vec(0, 1, 0); } }
        public static double Dot(Vec a, Vec b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static Vec Cross(Vec a, Vec b) { return new Vec(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X); }
    }

    public sealed class Model
    {
        public readonly List<Vec> Points = new List<Vec>(), Normals = new List<Vec>();
        public readonly List<double[]> Uvs = new List<double[]>();
        public readonly List<int> Triangles = new List<int>();
        public double Tile = 4;                  // metres to one repeat of the texture
        public double UFrom, UWide = 1;          // the part of an atlas the next faces are painted from

        public int Count { get { return Triangles.Count / 3; } }

        // texture coordinates by the way a face looks: flat on whichever side it faces most
        double[] Uv(Vec p, Vec n)
        {
            double ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
            double u = ay >= ax && ay >= az ? p.X : ax >= az ? p.Z : p.X;
            double v = ay >= ax && ay >= az ? p.Z : p.Y;
            u /= Tile; v /= Tile;
            if (UWide < 1)
            {
                double f = u - Math.Floor(u);
                u = UFrom + UWide * Math.Abs(2 * f - 1);      // to and fro, so an atlas half never runs into the other
            }
            return new[] { u, v };
        }

        int Put(Vec p, Vec n)
        {
            Points.Add(p);
            Normals.Add(n);
            Uvs.Add(Uv(p, n));
            return Points.Count - 1;
        }

        // one flat facet; turned to look away from "inside"
        public void Face(Vec a, Vec b, Vec c, Vec inside)
        {
            Vec n = Vec.Cross(b - a, c - a);
            if (!(n.Length > 1e-9)) return;
            if (Vec.Dot(n, (a + b + c) * (1.0 / 3) - inside) < 0) { Vec t = b; b = c; c = t; n = n * -1; }
            n = n.Unit;
            int i = Put(a, n);
            Put(b, n);
            Put(c, n);
            Triangles.Add(i);
            Triangles.Add(i + 1);
            Triangles.Add(i + 2);
        }

        public void Quad(Vec a, Vec b, Vec c, Vec d, Vec inside)
        {
            Face(a, b, c, inside);
            Face(a, c, d, inside);
        }

        // Rings of points joined into a skin. ring[k][i]: the i-th point round the k-th ring, bottom to top.
        public void Skin(Vec[][] rings, Vec[] middles, bool capBottom, bool capTop)
        {
            for (int k = 0; k + 1 < rings.Length; k++)
            {
                Vec inside = (middles[k] + middles[k + 1]) * 0.5;
                int n = rings[k].Length;
                for (int i = 0; i < n; i++)
                    Quad(rings[k][i], rings[k][(i + 1) % n], rings[k + 1][(i + 1) % n], rings[k + 1][i], inside);
            }
            if (capBottom) Cap(rings[0], middles[0], middles[1]);
            if (capTop) Cap(rings[rings.Length - 1], middles[middles.Length - 1], middles[middles.Length - 2]);
        }

        void Cap(Vec[] ring, Vec middle, Vec inside)
        {
            Vec toward = inside + (inside - middle) * 0.001;
            for (int i = 0; i < ring.Length; i++) Face(ring[i], ring[(i + 1) % ring.Length], middle, toward);
        }

        // two unit vectors square to "axis"
        static void Frame(Vec axis, out Vec side, out Vec other)
        {
            side = Vec.Cross(axis, Math.Abs(axis.Y) < 0.9 ? new Vec(0, 1, 0) : new Vec(1, 0, 0)).Unit;
            other = Vec.Cross(side, axis).Unit;
        }

        // A tube along a path, each point of it with its own thickness; a last radius near 0 makes a point.
        // rough: how far the surface is pushed in and out (a share of the radius)
        public void Tube(Vec[] path, double[] radius, int sides, double rough, int seed, double twist)
        {
            Vec[][] rings = new Vec[path.Length][];
            Vec side, other;
            Frame((path[1] - path[0]).Unit, out side, out other);
            for (int k = 0; k < path.Length; k++)
            {
                Vec axis = (path[Math.Min(path.Length - 1, k + 1)] - path[Math.Max(0, k - 1)]).Unit;
                side = (side - axis * Vec.Dot(side, axis)).Unit;            // carried along, so the skin does not wring
                other = Vec.Cross(side, axis).Unit;
                rings[k] = new Vec[sides];
                for (int i = 0; i < sides; i++)
                {
                    double a = 2 * Math.PI * i / sides + twist * k;
                    double bump = 1 + rough * 2 * Noise.Fbm(Math.Cos(a) * 2.2 + seed % 13, k * 0.7, Math.Sin(a) * 2.2, 3, seed);
                    rings[k][i] = path[k] + (side * Math.Cos(a) + other * Math.Sin(a)) * (radius[k] * Math.Max(0.25, bump));
                }
            }
            Skin(rings, path, true, true);
        }

        // A lump: an icosahedron split "detail" times, pushed about, then squashed to its three half-widths.
        public void Lump(Vec centre, double rx, double ry, double rz, int detail, double rough, int seed, double lean)
        {
            double g = (1 + Math.Sqrt(5)) / 2;
            double[,] p = { { -1, g, 0 }, { 1, g, 0 }, { -1, -g, 0 }, { 1, -g, 0 }, { 0, -1, g }, { 0, 1, g }, { 0, -1, -g }, { 0, 1, -g }, { g, 0, -1 }, { g, 0, 1 }, { -g, 0, -1 }, { -g, 0, 1 } };
            int[,] f = { { 0, 11, 5 }, { 0, 5, 1 }, { 0, 1, 7 }, { 0, 7, 10 }, { 0, 10, 11 }, { 1, 5, 9 }, { 5, 11, 4 }, { 11, 10, 2 }, { 10, 7, 6 }, { 7, 1, 8 }, { 3, 9, 4 }, { 3, 4, 2 }, { 3, 2, 6 }, { 3, 6, 8 }, { 3, 8, 9 }, { 4, 9, 5 }, { 2, 4, 11 }, { 6, 2, 10 }, { 8, 6, 7 }, { 9, 8, 1 } };
            Func<Vec, Vec> shape = delegate(Vec d)
            {
                double k = 1 + rough * (1.6 * Noise.Fbm(d.X * 1.7 + 3, d.Y * 1.7, d.Z * 1.7, 4, seed) + 0.5 * Noise.Fbm(d.X * 4.5, d.Y * 4.5, d.Z * 4.5, 3, seed + 5));
                k = Math.Max(0.35, k);
                Vec at = new Vec(d.X * rx * k, d.Y * ry * k, d.Z * rz * k);
                return centre + new Vec(at.X + lean * at.Y, at.Y, at.Z);
            };
            for (int t = 0; t < 20; t++)
            {
                Vec a = new Vec(p[f[t, 0], 0], p[f[t, 0], 1], p[f[t, 0], 2]).Unit, b = new Vec(p[f[t, 1], 0], p[f[t, 1], 1], p[f[t, 1], 2]).Unit,
                    c = new Vec(p[f[t, 2], 0], p[f[t, 2], 1], p[f[t, 2], 2]).Unit;
                Split(a, b, c, detail, shape, centre);
            }
        }

        void Split(Vec a, Vec b, Vec c, int detail, Func<Vec, Vec> shape, Vec centre)
        {
            if (detail <= 0) { Face(shape(a), shape(b), shape(c), centre); return; }
            Vec ab = (a + b).Unit, bc = (b + c).Unit, ca = (c + a).Unit;
            Split(a, ab, ca, detail - 1, shape, centre);
            Split(ab, b, bc, detail - 1, shape, centre);
            Split(ca, bc, c, detail - 1, shape, centre);
            Split(ab, bc, ca, detail - 1, shape, centre);
        }

        // A many-sided rod from "foot" along "axis", flat-topped or ending in a point (a column, a crystal).
        public void Prism(Vec foot, Vec axis, double radius, double length, int sides, double tip, double turn)
        {
            axis = axis.Unit;
            Vec side, other;
            Frame(axis, out side, out other);
            Vec top = foot + axis * length;
            Vec[] low = new Vec[sides], high = new Vec[sides];
            for (int i = 0; i < sides; i++)
            {
                double a = turn + 2 * Math.PI * i / sides;
                Vec r = (side * Math.Cos(a) + other * Math.Sin(a)) * radius;
                low[i] = foot + r;
                high[i] = top + r;
            }
            Vec middle = (foot + top) * 0.5, point = top + axis * tip;
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                Quad(low[i], low[j], high[j], high[i], middle);
                Face(low[j], low[i], foot, middle);
                Face(high[i], high[j], point, middle);
            }
        }

        // A thin closed blade or leaf along a curve: width along "across", tapering to a point.
        public void Blade(Vec[] spine, double[] width, Vec across, double thick)
        {
            across = across.Unit;
            Vec[][] rings = new Vec[spine.Length][];
            for (int k = 0; k < spine.Length; k++)
            {
                Vec axis = (spine[Math.Min(spine.Length - 1, k + 1)] - spine[Math.Max(0, k - 1)]).Unit;
                Vec flat = (across - axis * Vec.Dot(across, axis)).Unit, face = Vec.Cross(axis, flat).Unit;
                double w = Math.Max(width[k], 0.01), t = Math.Max(thick * Math.Min(1, width[k] / (width[0] + 1e-9) + 0.3), 0.008);
                rings[k] = new[] { spine[k] + flat * w, spine[k] + face * t, spine[k] - flat * w, spine[k] - face * t };
            }
            Skin(rings, spine, true, true);
        }

        // A broken plate of rock: a ragged outline with some thickness, standing up along "up" from its foot.
        public void Plate(Vec foot, Vec up, Vec across, double halfWide, double high, double thick, int points, int seed)
        {
            up = up.Unit;
            across = (across - up * Vec.Dot(across, up)).Unit;
            Vec out_ = Vec.Cross(across, up).Unit;
            Vec centre = foot + up * (high * 0.42);
            Vec[] front = new Vec[points], back = new Vec[points], near = new Vec[points], far = new Vec[points];
            for (int i = 0; i < points; i++)
            {
                double a = 2 * Math.PI * i / points;
                double r = 1 + 0.55 * Noise.Fbm(Math.Cos(a) * 2.4, Math.Sin(a) * 2.4, seed % 17, 3, seed);
                Vec edge = centre + across * (Math.Cos(a) * halfWide * r) + up * (Math.Sin(a) * high * 0.55 * r);
                Vec lean = out_ * (thick * 0.30 * Noise.Fbm(i * 1.3, 0.5, 0.5, 2, seed + 7));
                front[i] = edge + out_ * (thick * 0.5) + lean;
                back[i] = edge - out_ * (thick * 0.5) + lean;
                // an inner ring, pushed in and out, so the two sides are faceted and not flat
                Vec inner = centre + (edge - centre) * 0.55;
                near[i] = inner + out_ * (thick * (0.75 + 0.9 * Noise.Fbm(i * 0.9, 2.5, 0.5, 2, seed + 11)));
                far[i] = inner - out_ * (thick * (0.75 + 0.9 * Noise.Fbm(i * 0.9, 4.5, 0.5, 2, seed + 13)));
            }
            Vec nose = centre + out_ * (thick * 0.8), tail = centre - out_ * (thick * 0.8);
            for (int i = 0; i < points; i++)
            {
                int j = (i + 1) % points;
                Quad(front[i], front[j], back[j], back[i], centre);
                Quad(front[i], front[j], near[j], near[i], centre);
                Face(near[i], near[j], nose, centre);
                Quad(back[j], back[i], far[i], far[j], centre);
                Face(far[j], far[i], tail, centre);
            }
        }

        // ---- the .mu file ----
        public byte[] Mu(string name)
        {
            MemoryStream stream = new MemoryStream();
            BinaryWriter w = new BinaryWriter(stream);
            w.Write(76543);
            w.Write(5);
            w.Write(name);
            w.Write(name);                                   // its one transform: at the origin, unturned, unscaled
            foreach (float v in new float[] { 0, 0, 0, 0, 0, 0, 1, 1, 1, 1 }) w.Write(v);
            w.Write(24);                                     // tag and layer
            w.Write("Untagged");
            w.Write(0);
            w.Write(7);                                      // mesh filter
            w.Write(13);
            w.Write(Points.Count);
            w.Write(1);
            w.Write(14);
            foreach (Vec p in Points) { w.Write((float)p.X); w.Write((float)p.Y); w.Write((float)p.Z); }
            w.Write(15);
            foreach (double[] uv in Uvs) { w.Write((float)uv[0]); w.Write((float)uv[1]); }
            w.Write(17);
            foreach (Vec n in Normals) { w.Write((float)n.X); w.Write((float)n.Y); w.Write((float)n.Z); }
            w.Write(18);
            foreach (Vec n in Normals)
            {
                Vec side, other;
                Frame(n, out side, out other);
                w.Write((float)side.X); w.Write((float)side.Y); w.Write((float)side.Z); w.Write(1f);
            }
            w.Write(19);
            w.Write(Triangles.Count);
            foreach (int i in Triangles) w.Write(i);
            w.Write(22);
            w.Flush();
            return stream.ToArray();
        }
    }
}
