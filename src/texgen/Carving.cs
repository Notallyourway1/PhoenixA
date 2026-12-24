using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// Shapes with holes, overhangs and hollows: given as a field (how far a point is from the surface, below 0 inside), cut
// out as one closed skin of triangles, then thinned to as many as a level of detail may have.
namespace PhoenixTex
{
    public sealed class Carving
    {
        public readonly List<Vec> Points = new List<Vec>();
        public readonly List<int> Triangles = new List<int>();      // three to a face, seen from outside

        public int Count { get { return Triangles.Count / 3; } }

        // Each cube of the grid is cut into six tetrahedra round one of its long diagonals, the same way in every cube, so
        // the pieces of surface in neighbours always meet: no holes, no edge with more than two faces. What reaches the
        // edge of the box is closed flat there.
        static readonly int[][] tetrahedra =
        {
            new[] { 0, 1, 3, 7 }, new[] { 0, 5, 1, 7 }, new[] { 0, 3, 2, 7 }, new[] { 0, 2, 6, 7 }, new[] { 0, 4, 5, 7 }, new[] { 0, 6, 4, 7 }
        };
        // even turns of a tetrahedron's corners: with one of them alone on its side of the surface, and with two and two
        static readonly int[][] single = { new[] { 0, 1, 2, 3 }, new[] { 1, 0, 3, 2 }, new[] { 2, 3, 0, 1 }, new[] { 3, 2, 1, 0 } };
        static readonly int[][] paired = { new[] { 0, 1, 2, 3 }, new[] { 0, 2, 3, 1 }, new[] { 0, 3, 1, 2 }, new[] { 1, 2, 0, 3 }, new[] { 1, 3, 2, 0 }, new[] { 2, 3, 0, 1 } };

        public static Carving Of(Func<Vec, double> field, Vec low, Vec high, double cell)
        {
            int nx = (int)Math.Ceiling((high.X - low.X) / cell) + 1, ny = (int)Math.Ceiling((high.Y - low.Y) / cell) + 1, nz = (int)Math.Ceiling((high.Z - low.Z) / cell) + 1;
            float[] v = new float[nx * ny * nz];
            Parallel.For(0, nz, delegate(int k)
            {
                for (int j = 0; j < ny; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        double d = field(new Vec(low.X + i * cell, low.Y + j * cell, low.Z + k * cell));
                        bool edge = i == 0 || j == 0 || k == 0 || i == nx - 1 || j == ny - 1 || k == nz - 1;
                        if (edge) d = Math.Max(d, 0.002 * cell);
                        // never on the surface itself: a corner lying there would give faces without an area
                        if (Math.Abs(d) < 0.002 * cell) d = d < 0 ? -0.002 * cell : 0.002 * cell;
                        v[(k * ny + j) * nx + i] = (float)d;
                    }
            });

            Carving c = new Carving();
            Dictionary<long, int> known = new Dictionary<long, int>();
            int[] corner = new int[8];
            int[] at = new int[4];
            Func<int, Vec> place = delegate(int g) { return new Vec(low.X + g % nx * cell, low.Y + g / nx % ny * cell, low.Z + g / nx / ny * cell); };
            Func<int, int, int> cut = delegate(int a, int b)
            {
                if (a > b) { int t = a; a = b; b = t; }
                long key = (long)a * v.Length + b;
                int index;
                if (known.TryGetValue(key, out index)) return index;
                double s = v[a] / (double)(v[a] - v[b]);
                Vec p = place(a), q = place(b);
                index = c.Points.Count;
                c.Points.Add(p + (q - p) * s);
                known[key] = index;
                return index;
            };
            for (int k = 0; k + 1 < nz; k++)
                for (int j = 0; j + 1 < ny; j++)
                    for (int i = 0; i + 1 < nx; i++)
                    {
                        int inside = 0;
                        for (int b = 0; b < 8; b++)
                        {
                            corner[b] = ((k + (b >> 2)) * ny + j + (b >> 1 & 1)) * nx + i + (b & 1);
                            if (v[corner[b]] < 0) inside++;
                        }
                        if (inside == 0 || inside == 8) continue;
                        foreach (int[] t in tetrahedra)
                        {
                            int n = 0, mask = 0;
                            for (int q = 0; q < 4; q++) { at[q] = corner[t[q]]; if (v[at[q]] < 0) { n++; mask |= 1 << q; } }
                            if (n == 0 || n == 4) continue;
                            if (n == 1 || n == 3)
                            {
                                int alone = 0;
                                while ((mask >> alone & 1) != (n == 1 ? 1 : 0)) alone++;
                                int[] e = single[alone];
                                int a = cut(at[e[0]], at[e[1]]), b = cut(at[e[0]], at[e[2]]), d = cut(at[e[0]], at[e[3]]);
                                if (n == 1) c.Add(a, b, d); else c.Add(a, d, b);
                            }
                            else
                                foreach (int[] e in paired)
                                {
                                    if (mask != (1 << e[0] | 1 << e[1])) continue;
                                    int a = cut(at[e[0]], at[e[2]]), b = cut(at[e[0]], at[e[3]]), d = cut(at[e[1]], at[e[3]]), f = cut(at[e[1]], at[e[2]]);
                                    c.Add(a, b, d);
                                    c.Add(a, d, f);
                                }
                        }
                    }
            return c;
        }

        void Add(int a, int b, int c) { Triangles.Add(a); Triangles.Add(b); Triangles.Add(c); }

        // Only the biggest piece and those at least "share" of its size: noise can leave crumbs hanging in the air.
        public void DropCrumbs(double share)
        {
            int[] group = new int[Points.Count];
            for (int i = 0; i < group.Length; i++) group[i] = i;
            Func<int, int> top = null;
            top = delegate(int a) { while (group[a] != a) a = group[a] = group[group[a]]; return a; };
            for (int t = 0; t < Triangles.Count; t += 3) { group[top(Triangles[t])] = top(Triangles[t + 1]); group[top(Triangles[t + 1])] = top(Triangles[t + 2]); }
            Dictionary<int, int> faces = new Dictionary<int, int>();
            int most = 0;
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                int g = top(Triangles[t]), n;
                faces.TryGetValue(g, out n);
                faces[g] = n + 1;
                most = Math.Max(most, n + 1);
            }
            List<int> kept = new List<int>();
            for (int t = 0; t < Triangles.Count; t += 3)
                if (faces[top(Triangles[t])] >= share * most) { kept.Add(Triangles[t]); kept.Add(Triangles[t + 1]); kept.Add(Triangles[t + 2]); }
            Triangles.Clear();
            Triangles.AddRange(kept);
        }

        public Carving Copy()
        {
            Carving c = new Carving();
            c.Points.AddRange(Points);
            c.Triangles.AddRange(Triangles);
            return c;
        }

        // ---- thinning ----
        // The edge whose loss moves the surface least goes first (each corner remembers the planes of the faces it has
        // stood for, and what it costs is how far it would end up from them). An edge stays where taking it would pinch the
        // skin or turn a face over.
        struct Quadric
        {
            public double XX, XY, XZ, XW, YY, YZ, YW, ZZ, ZW, WW;

            public static Quadric Plane(Vec n, double d, double weight)
            {
                return new Quadric
                {
                    XX = n.X * n.X * weight, XY = n.X * n.Y * weight, XZ = n.X * n.Z * weight, XW = n.X * d * weight, YY = n.Y * n.Y * weight,
                    YZ = n.Y * n.Z * weight, YW = n.Y * d * weight, ZZ = n.Z * n.Z * weight, ZW = n.Z * d * weight, WW = d * d * weight
                };
            }

            public static Quadric operator +(Quadric a, Quadric b)
            {
                return new Quadric
                {
                    XX = a.XX + b.XX, XY = a.XY + b.XY, XZ = a.XZ + b.XZ, XW = a.XW + b.XW, YY = a.YY + b.YY, YZ = a.YZ + b.YZ, YW = a.YW + b.YW,
                    ZZ = a.ZZ + b.ZZ, ZW = a.ZW + b.ZW, WW = a.WW + b.WW
                };
            }

            public double At(Vec p)
            {
                return p.X * (XX * p.X + 2 * (XY * p.Y + XZ * p.Z + XW)) + p.Y * (YY * p.Y + 2 * (YZ * p.Z + YW)) + p.Z * (ZZ * p.Z + 2 * ZW) + WW;
            }

            public bool Best(out Vec p)
            {
                double a = YY * ZZ - YZ * YZ, b = XZ * YZ - XY * ZZ, c = XY * YZ - XZ * YY, det = XX * a + XY * b + XZ * c;
                double size = XX + YY + ZZ;
                p = new Vec();
                if (!(Math.Abs(det) > 1e-4 * size * size * size)) return false;
                double d = XX * ZZ - XZ * XZ, e = XY * XZ - XX * YZ, f = XX * YY - XY * XY;
                p = new Vec(-(a * XW + b * YW + c * ZW) / det, -(b * XW + d * YW + e * ZW) / det, -(c * XW + e * YW + f * ZW) / det);
                return true;
            }
        }

        struct Edge : IComparable<Edge>
        {
            public double Cost;
            public int A, B, Stamp;
            public Vec To;

            public int CompareTo(Edge o)
            {
                int c = Cost.CompareTo(o.Cost);
                if (c == 0) c = A.CompareTo(o.A);
                if (c == 0) c = B.CompareTo(o.B);
                return c == 0 ? Stamp.CompareTo(o.Stamp) : c;
            }
        }

        public void Reduce(int most)
        {
            int n = Points.Count;
            Quadric[] planes = new Quadric[n];
            List<int>[] faces = new List<int>[n];
            int[] stamp = new int[n];
            for (int i = 0; i < n; i++) faces[i] = new List<int>();
            for (int t = 0; t < Triangles.Count; t += 3)
            {
                Vec a = Points[Triangles[t]], normal = Vec.Cross(Points[Triangles[t + 1]] - a, Points[Triangles[t + 2]] - a);
                double area = normal.Length;
                Quadric q = Quadric.Plane(area > 1e-12 ? normal * (1 / area) : new Vec(0, 0, 0), area > 1e-12 ? -Vec.Dot(normal, a) / area : 0, area);
                for (int c = 0; c < 3; c++) { planes[Triangles[t + c]] = planes[Triangles[t + c]] + q; faces[Triangles[t + c]].Add(t); }
            }
            int count = Triangles.Count / 3;
            Heap heap = new Heap();
            Action<int, int> offer = delegate(int a, int b)
            {
                if (a > b) { int t = a; a = b; b = t; }
                Quadric q = planes[a] + planes[b];
                Vec p, middle = (Points[a] + Points[b]) * 0.5;
                double length = (Points[b] - Points[a]).Length;
                if (!q.Best(out p) || (p - middle).Length > 2 * length)
                {
                    double ca = q.At(Points[a]), cb = q.At(Points[b]), cm = q.At(middle);
                    p = cm <= ca && cm <= cb ? middle : ca <= cb ? Points[a] : Points[b];
                }
                heap.Push(new Edge { A = a, B = b, To = p, Cost = Math.Max(0, q.At(p)) + 1e-5 * length * length * length * length, Stamp = stamp[a] + stamp[b] });
            };
            for (int t = 0; t < Triangles.Count; t += 3)
                for (int c = 0; c < 3; c++)
                {
                    int a = Triangles[t + c], b = Triangles[t + (c + 1) % 3];
                    if (a < b) offer(a, b);                   // every edge has a face on each side, so one of the two runs this way
                }

            HashSet<int> near = new HashSet<int>();
            while (count > most && heap.Count > 0)
            {
                Edge e = heap.Pop();
                if (faces[e.A] == null || faces[e.B] == null || e.Stamp != stamp[e.A] + stamp[e.B]) continue;
                // the two corners may share two neighbours and no more
                near.Clear();
                foreach (int t in faces[e.A]) for (int c = 0; c < 3; c++) near.Add(Triangles[t + c]);
                int shared = 0;
                HashSet<int> seen = new HashSet<int>();
                foreach (int t in faces[e.B]) for (int c = 0; c < 3; c++) { int v = Triangles[t + c]; if (v != e.A && v != e.B && near.Contains(v) && seen.Add(v)) shared++; }
                if (shared != 2 || Turns(faces[e.A], e.A, e.B, e.To) || Turns(faces[e.B], e.B, e.A, e.To)) continue;

                Points[e.A] = e.To;
                planes[e.A] = planes[e.A] + planes[e.B];
                foreach (int t in faces[e.B])
                {
                    bool gone = Triangles[t] == e.A || Triangles[t + 1] == e.A || Triangles[t + 2] == e.A;
                    if (gone)
                    {
                        for (int c = 0; c < 3; c++) if (Triangles[t + c] != e.B) faces[Triangles[t + c]].Remove(t);
                        Triangles[t] = Triangles[t + 1] = Triangles[t + 2] = -1;
                        count--;
                        continue;
                    }
                    for (int c = 0; c < 3; c++) if (Triangles[t + c] == e.B) Triangles[t + c] = e.A;
                    faces[e.A].Add(t);
                }
                faces[e.B] = null;
                stamp[e.A] += stamp[e.B] + 1;
                near.Clear();
                foreach (int t in faces[e.A]) for (int c = 0; c < 3; c++) if (Triangles[t + c] != e.A) near.Add(Triangles[t + c]);
                List<int> round = new List<int>(near);
                round.Sort();
                foreach (int v in round) offer(e.A, v);
            }

            int[] to = new int[n];
            for (int i = 0; i < n; i++) to[i] = -1;
            List<Vec> points = new List<Vec>();
            List<int> left = new List<int>();
            for (int t = 0; t < Triangles.Count; t++)
            {
                int v = Triangles[t];
                if (v < 0) continue;
                if (to[v] < 0) { to[v] = points.Count; points.Add(Points[v]); }
                left.Add(to[v]);
            }
            Points.Clear(); Points.AddRange(points);
            Triangles.Clear(); Triangles.AddRange(left);
        }

        // whether moving corner "a" there would turn one of its faces (other than those it shares with "b") over or flat
        bool Turns(List<int> around, int a, int b, Vec to)
        {
            foreach (int t in around)
            {
                int i = Triangles[t], j = Triangles[t + 1], k = Triangles[t + 2];
                if (i == b || j == b || k == b) continue;
                Vec p = Points[i], q = Points[j], r = Points[k];
                Vec before = Vec.Cross(q - p, r - p);
                if (i == a) p = to; else if (j == a) q = to; else r = to;
                Vec after = Vec.Cross(q - p, r - p);
                double l = after.Length, longest = Math.Max((q - p).Length, Math.Max((r - q).Length, (p - r).Length));
                if (l < 0.02 * longest * longest) { if (l < before.Length * 0.5 || l < 1e-6) return true; }
                if (Vec.Dot(before, after) < 0.25 * before.Length * l) return true;
            }
            return false;
        }

        sealed class Heap
        {
            readonly List<Edge> all = new List<Edge>();
            public int Count { get { return all.Count; } }

            public void Push(Edge e)
            {
                int i = all.Count;
                all.Add(e);
                while (i > 0 && e.CompareTo(all[(i - 1) / 2]) < 0) { all[i] = all[(i - 1) / 2]; i = (i - 1) / 2; }
                all[i] = e;
            }

            public Edge Pop()
            {
                Edge top = all[0], last = all[all.Count - 1];
                all.RemoveAt(all.Count - 1);
                if (all.Count == 0) return top;
                int i = 0;
                while (true)
                {
                    int c = 2 * i + 1;
                    if (c >= all.Count) break;
                    if (c + 1 < all.Count && all[c + 1].CompareTo(all[c]) < 0) c++;
                    if (last.CompareTo(all[c]) <= 0) break;
                    all[i] = all[c];
                    i = c;
                }
                all[i] = last;
                return top;
            }
        }
    }
}
