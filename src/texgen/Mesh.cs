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
        // At each point: where it lies along the picture before any atlas folding (in repeats of it), and the ways u and
        // v run across the picture there, for the tangents a normal map is lit by; the part of the atlas its face is
        // painted from; how sharp an edge it keeps.
        readonly List<double> rawU = new List<double>(), rawV = new List<double>();
        readonly List<Vec> uWays = new List<Vec>(), vWays = new List<Vec>();
        readonly List<double> froms = new List<double>(), wides = new List<double>(), creases = new List<double>();
        public double Tile = 4;                  // metres to one repeat of the texture
        public double UFrom, UWide = 1;          // the part of an atlas the next faces are painted from
        // Cut faces where an atlas picture turns back (see Fold). A model seen from further off, a few dozen pixels
        // high, can leave its faces whole: the picture smeared across a few of them does not show there, and the cuts
        // would cost triangles.
        public bool CutAtTurns = true;
        // Set for a crystal: each of its flat faces is painted with v along this way, so its growth lines run along it.
        public Vec Grain;
        double creaseNow;                        // above 0: the next faces are shaded round across edges up to this many degrees
        bool folded;

        public int Count { get { return Triangles.Count / 3; } }

        // texture coordinates by the way a face looks: flat on whichever side it faces most
        double[] Uv(Vec p, Vec n, out Vec uWay, out Vec vWay)
        {
            double ax = Math.Abs(n.X), ay = Math.Abs(n.Y), az = Math.Abs(n.Z);
            Vec along = Grain - n * Vec.Dot(Grain, n);
            if (along.Length > 0.05)
            {
                vWay = along.Unit;
                uWay = Vec.Cross(vWay, n).Unit;
                return new[] { Vec.Dot(p, uWay) / Tile, Vec.Dot(p, vWay) / Tile };
            }
            bool up = ay >= ax && ay >= az, sideways = !up && ax >= az;
            double u = up ? p.X : sideways ? p.Z : p.X;
            double v = up ? p.Z : p.Y;
            uWay = sideways ? new Vec(0, 0, 1) : new Vec(1, 0, 0);
            vWay = up ? new Vec(0, 0, 1) : new Vec(0, 1, 0);
            return new[] { u / Tile, v / Tile };
        }

        // An atlas half is painted to and fro, so it never runs into the other half: u climbs the half on one half
        // repeat and comes back down on the next. f is the place within a repeat.
        static double Fold(double from, double wide, double f, bool back) { return from + wide * (back ? 1 - 2 * f : 2 * f - 1); }

        int Put(Vec p, Vec n)
        {
            Vec uWay, vWay;
            double[] raw = Uv(p, n, out uWay, out vWay);
            if (UWide < 1) raw[0] += 0.25;           // the middle of a run of the picture on the model's middle: no turn there
            Points.Add(p);
            Normals.Add(n);
            rawU.Add(raw[0]); rawV.Add(raw[1]);
            uWays.Add(uWay); vWays.Add(vWay);
            froms.Add(UFrom); wides.Add(UWide); creases.Add(creaseNow);
            if (UWide < 1)
            {
                double f = raw[0] - Math.Floor(raw[0]);
                Uvs.Add(new[] { Fold(UFrom, UWide, f, f < 0.5), raw[1] });   // until Fold() cuts the faces at the turns
            }
            else Uvs.Add(raw);
            folded = false;
            return Points.Count - 1;
        }

        // Where faces meet at less than "crease" degrees (or the round crease their shape was built with), their corners
        // share one normal: a rounded surface where the shape is rounded, an edge where it is sharp. Points stay apart,
        // so every face keeps its own texture place.
        // Round shapes (lumps) go further: round a point their faces are joined face to face across each edge where two
        // meet within the crease, and every face so joined shares one normal, even ones that meet the corner's own
        // face at more than the crease, so a lump has no facet lines left inside its rounded parts. Where that shared
        // normal would turn more than 70 degrees from a corner's own face (a rim squashed thin), lighting that face
        // nearly edge on, the corner keeps the plainer rule.
        public void Smooth(double crease)
        {
            Vec[] flat = Normals.ToArray();
            bool[] round = new bool[Points.Count];
            string[] keys = new string[Points.Count];
            int[] faceOf = new int[Points.Count];
            Dictionary<string, List<int>> corners = new Dictionary<string, List<int>>();
            for (int i = 0; i < Points.Count; i++)
            {
                round[i] = creases[i] > 0;
                if (!round[i]) creases[i] = crease;
                keys[i] = Key(Points[i]);
                faceOf[i] = -1;
                List<int> list;
                if (!corners.TryGetValue(keys[i], out list)) corners[keys[i]] = list = new List<int>();
                list.Add(i);
            }
            for (int t = 0; t < Triangles.Count; t++) faceOf[Triangles[t]] = t / 3;
            foreach (List<int> list in corners.Values)
            {
                foreach (int i in list)
                {
                    double limit = Math.Cos(creases[i] * Math.PI / 180);
                    Vec sum = new Vec(0, 0, 0);
                    foreach (int j in list) if (Vec.Dot(flat[j], flat[i]) >= limit) sum = sum + flat[j];
                    Normals[i] = sum.Unit;
                }
                if (list.Count < 3) continue;
                // the round corners here, joined where their faces share an edge through this point within the crease
                int[] group = new int[list.Count];
                for (int a = 0; a < list.Count; a++) group[a] = a;
                Func<int, int> top = null;
                top = delegate(int a) { while (group[a] != a) a = group[a] = group[group[a]]; return a; };
                for (int a = 0; a < list.Count; a++)
                    for (int b = a + 1; b < list.Count; b++)
                    {
                        int i = list[a], j = list[b];
                        if (!round[i] || !round[j] || faceOf[i] < 0 || faceOf[j] < 0) continue;
                        if (Vec.Dot(flat[i], flat[j]) < Math.Cos(Math.Min(creases[i], creases[j]) * Math.PI / 180)) continue;
                        if (!ShareEdge(faceOf[i], faceOf[j], keys[i], keys)) continue;
                        group[top(a)] = top(b);
                    }
                for (int a = 0; a < list.Count; a++)
                {
                    int i = list[a];
                    if (!round[i]) continue;
                    Vec sum = new Vec(0, 0, 0);
                    for (int b = 0; b < list.Count; b++) if (top(b) == top(a)) sum = sum + flat[list[b]];
                    Vec shared = sum.Unit;
                    if (Vec.Dot(shared, flat[i]) >= Math.Cos(Math.Min(creases[i], 70) * Math.PI / 180)) Normals[i] = shared;
                }
            }
        }

        // whether two faces share an edge running from the point "at": one of their other corners is the same point
        bool ShareEdge(int f, int g, string at, string[] keys)
        {
            for (int a = 0; a < 3; a++)
            {
                string ka = keys[Triangles[f * 3 + a]];
                if (ka == at) continue;
                for (int b = 0; b < 3; b++) if (keys[Triangles[g * 3 + b]] == ka) return true;
            }
            return false;
        }

        // the crease the point was shaded with: its normal lies within this many degrees of its own face
        public double CreaseAt(int i) { return creases[i]; }

        static string Key(Vec p)
        {
            return BitConverter.DoubleToInt64Bits(p.X) + "," + BitConverter.DoubleToInt64Bits(p.Y) + "," + BitConverter.DoubleToInt64Bits(p.Z);
        }

        // ---- cutting atlas faces where the picture turns back ----
        struct Corner
        {
            public Vec P, N, UWay, VWay;
            public double R, V, From, Wide, Crease;
        }

        Corner At(int i)
        {
            return new Corner { P = Points[i], N = Normals[i], UWay = uWays[i], VWay = vWays[i], R = rawU[i], V = rawV[i], From = froms[i], Wide = wides[i], Crease = creases[i] };
        }

        static Corner Between(Corner a, Corner b, double r)
        {
            double t = (r - a.R) / (b.R - a.R);
            Corner c = a;
            c.P = a.P + (b.P - a.P) * t;
            c.N = (a.N + (b.N - a.N) * t).Unit;
            c.V = a.V + (b.V - a.V) * t;
            c.R = r;
            return c;
        }

        // a corner at a given place on a face's edge from a to b, "t" of the way along
        static Corner Along(Corner a, Corner b, double t, Vec at)
        {
            Corner c = a;
            c.P = at;
            c.N = (a.N + (b.N - a.N) * t).Unit;
            c.V = a.V + (b.V - a.V) * t;
            c.R = a.R + (b.R - a.R) * t;
            return c;
        }

        // an edge named the same whichever way round it is walked; "forward" when a is its first end
        static string EdgeKey(Vec a, Vec b, out bool forward)
        {
            string ka = Key(a), kb = Key(b);
            forward = string.CompareOrdinal(ka, kb) < 0;
            return forward ? ka + "|" + kb : kb + "|" + ka;
        }

        // The folded u is worked out at the corners and the GPU draws straight between them, so a face across a turn
        // would smear the picture and turn its tangent round inside it. Each such face is cut at the turns, every
        // half repeat, into pieces that each lie on one run of the picture. Call after Smooth(); Mu() does it too.
        // A face on one run already keeps its corners' u; a face across a turn left whole (CutAtTurns off) keeps the
        // smeared u its corners were given.
        // Neighbouring faces can take their u from different sides and so turn at different places along the edge
        // they share. A cut place on one side only would leave a corner in the middle of the other face's edge, and
        // the wind, which moves every corner by its own height, would open a crack there. So the places are gathered
        // per edge first, worked out once from the edge's own ends, and every face takes all of those on its edges.
        public void Fold()
        {
            if (folded) return;
            folded = true;
            bool any = false;
            foreach (double w in wides) if (w < 1) any = true;
            if (!any || !CutAtTurns) return;          // the u worked out at each corner stands
            List<Corner> all = new List<Corner>();
            for (int i = 0; i < Points.Count; i++) all.Add(At(i));
            List<int> faces = new List<int>(Triangles);
            Points.Clear(); Normals.Clear(); Uvs.Clear(); Triangles.Clear();
            rawU.Clear(); rawV.Clear(); uWays.Clear(); vWays.Clear(); froms.Clear(); wides.Clear(); creases.Clear();

            // every place a face turns, on each edge, as a share of the way along it from its first end
            Dictionary<string, List<KeyValuePair<double, Vec>>> cuts = new Dictionary<string, List<KeyValuePair<double, Vec>>>();
            for (int t = 0; t < faces.Count; t += 3)
            {
                Corner[] f = { all[faces[t]], all[faces[t + 1]], all[faces[t + 2]] };
                if (f[0].Wide >= 1) continue;
                for (int e = 0; e < 3; e++)
                {
                    Corner p = f[e], q = f[(e + 1) % 3];
                    double low = Math.Min(p.R, q.R), high = Math.Max(p.R, q.R);
                    for (double turn = Math.Floor(low * 2) / 2 + 0.5; turn < high - 1e-12; turn += 0.5)
                    {
                        if (turn <= low + 1e-12) continue;
                        bool forward;
                        string key = EdgeKey(p.P, q.P, out forward);
                        double s = (turn - p.R) / (q.R - p.R), along = forward ? s : 1 - s;
                        Vec first = forward ? p.P : q.P, second = forward ? q.P : p.P;
                        List<KeyValuePair<double, Vec>> list;
                        if (!cuts.TryGetValue(key, out list)) cuts[key] = list = new List<KeyValuePair<double, Vec>>();
                        bool known = false;
                        foreach (KeyValuePair<double, Vec> k in list) if (Math.Abs(k.Key - along) < 1e-9) known = true;
                        if (!known) list.Add(new KeyValuePair<double, Vec>(along, first + (second - first) * along));
                    }
                }
            }

            for (int t = 0; t < faces.Count; t += 3)
            {
                Corner[] f = { all[faces[t]], all[faces[t + 1]], all[faces[t + 2]] };
                // the face's outline with every cut place on its edges, in order round it
                List<Corner> piece = new List<Corner>();
                for (int e = 0; e < 3; e++)
                {
                    Corner p = f[e], q = f[(e + 1) % 3];
                    piece.Add(p);
                    bool forward;
                    List<KeyValuePair<double, Vec>> list;
                    if (!cuts.TryGetValue(EdgeKey(p.P, q.P, out forward), out list)) continue;
                    List<KeyValuePair<double, Vec>> on = new List<KeyValuePair<double, Vec>>();
                    foreach (KeyValuePair<double, Vec> k in list)
                    {
                        double s = forward ? k.Key : 1 - k.Key;
                        if (s > 1e-9 && s < 1 - 1e-9) on.Add(new KeyValuePair<double, Vec>(s, k.Value));
                    }
                    on.Sort((x, y) => x.Key.CompareTo(y.Key));
                    foreach (KeyValuePair<double, Vec> k in on) piece.Add(Along(p, q, k.Key, k.Value));
                }
                if (f[0].Wide >= 1) { Emit(piece); continue; }
                double low = Math.Min(f[0].R, Math.Min(f[1].R, f[2].R)), high = Math.Max(f[0].R, Math.Max(f[1].R, f[2].R));
                for (double turn = Math.Floor(low * 2 + 1e-9) / 2 + 0.5; turn < high - 1e-9; turn += 0.5)
                {
                    if (turn <= low + 1e-9) continue;
                    List<Corner> below = new List<Corner>(), above = new List<Corner>();
                    for (int k = 0; k < piece.Count; k++)
                    {
                        Corner p = piece[k], q = piece[(k + 1) % piece.Count];
                        if (p.R <= turn + 1e-9) below.Add(p);
                        if (p.R >= turn - 1e-9) above.Add(p);
                        // the cut places are on the outline already; this only catches one rounded off the edge
                        if ((p.R - turn) * (q.R - turn) < 0 && Math.Abs(p.R - turn) > 1e-9 && Math.Abs(q.R - turn) > 1e-9)
                        {
                            Corner x = Between(p, q, turn);
                            below.Add(x); above.Add(x);
                        }
                    }
                    Emit(below);
                    piece = above;
                }
                Emit(piece);
            }
        }

        // One piece on one run of the picture, all its corners painted the same way round, as triangles. The piece
        // is convex, but some of its corners can lie on a straight edge between others (the places where it or a
        // neighbour turns): a fan from one corner would lay a flat triangle along such an edge and leave those
        // corners in the middle of the next triangle's edge. So corners are clipped off one at a time, always the one
        // making the biggest triangle whose new edge has no other corner on it (one lying on a straight edge makes
        // no triangle at all, and clipping the corner across from a straight edge would close it over its corners).
        void Emit(List<Corner> piece)
        {
            if (piece.Count < 3) return;
            double mean = 0;
            foreach (Corner c in piece) mean += c.R;
            mean /= piece.Count;
            double start = Math.Floor(mean);
            bool back = mean - start < 0.5;
            // what counts as no area at all, against the piece's own size: a small piece is still a piece, and leaving
            // out any triangle with an area would open a hole in the surface
            double span2 = 0;
            foreach (Corner c in piece) span2 = Math.Max(span2, Vec.Dot(c.P - piece[0].P, c.P - piece[0].P));
            double none = 1e-12 * span2;
            List<Corner[]> triangles = new List<Corner[]>();
            List<Corner> left = new List<Corner>(piece);
            while (left.Count > 3)
            {
                int best = -1;
                double most = none;
                for (int k = 0; k < left.Count; k++)
                {
                    int before = (k + left.Count - 1) % left.Count, after = (k + 1) % left.Count;
                    Vec a = left[before].P, b = left[k].P, c = left[after].P;
                    double area = Vec.Cross(b - a, c - a).Length;
                    if (!(area > most)) continue;
                    // no other corner on the new edge from a to c
                    Vec across = c - a;
                    double length2 = Vec.Dot(across, across);
                    bool blocked = false;
                    for (int j = 0; j < left.Count && !blocked; j++)
                    {
                        if (j == before || j == k || j == after) continue;
                        Vec to = left[j].P - a;
                        double along = Vec.Dot(to, across);
                        blocked = along >= 0 && along <= length2 && Vec.Cross(across, to).Length <= 1e-9 * length2;
                    }
                    if (!blocked) { most = area; best = k; }
                }
                if (best < 0) break;                                                   // nothing left but a line
                triangles.Add(new[] { left[(best + left.Count - 1) % left.Count], left[best], left[(best + 1) % left.Count] });
                left.RemoveAt(best);
            }
            if (left.Count == 3) triangles.Add(new[] { left[0], left[1], left[2] });
            foreach (Corner[] tri in triangles)
            {
                Corner a = tri[0], b = tri[1], c = tri[2];
                if (Vec.Cross(b.P - a.P, c.P - a.P).Length <= none) continue;        // three corners in a line
                foreach (Corner x in tri)
                {
                    Points.Add(x.P); Normals.Add(x.N);
                    rawU.Add(x.R); rawV.Add(x.V); vWays.Add(x.VWay); froms.Add(x.From); wides.Add(x.Wide); creases.Add(x.Crease);
                    if (x.Wide < 1)
                    {
                        double f = Math.Max(0, Math.Min(1, x.R - start));
                        Uvs.Add(new[] { Fold(x.From, x.Wide, f, back), x.V });
                        uWays.Add(back ? x.UWay * -1 : x.UWay);                // on the way back the picture runs the other way
                    }
                    else { Uvs.Add(new[] { x.R, x.V }); uWays.Add(x.UWay); }
                    Triangles.Add(Points.Count - 1);
                }
            }
        }

        // The ways u and v grow across each face as drawn (dP/du, dP/dv), from its corners' places and texture
        // coordinates, given to each of its corners: every corner belongs to one face. Where a face's picture runs
        // along a line, the ways its projection gave are used instead.
        void Slopes(out Vec[] alongU, out Vec[] alongV)
        {
            alongU = uWays.ToArray();
            alongV = vWays.ToArray();
            for (int t = 0; t + 2 < Triangles.Count; t += 3)
            {
                int a = Triangles[t], b = Triangles[t + 1], c = Triangles[t + 2];
                Vec e1 = Points[b] - Points[a], e2 = Points[c] - Points[a];
                double du1 = Uvs[b][0] - Uvs[a][0], du2 = Uvs[c][0] - Uvs[a][0], dv1 = Uvs[b][1] - Uvs[a][1], dv2 = Uvs[c][1] - Uvs[a][1];
                double det = du1 * dv2 - du2 * dv1;
                if (Math.Abs(det) < 1e-12) continue;
                Vec u = (e1 * dv2 - e2 * dv1) * (1 / det), v = (e2 * du1 - e1 * du2) * (1 / det);
                foreach (int k in new[] { a, b, c }) { alongU[k] = u; alongV[k] = v; }
            }
        }

        // The tangent at a point: the way u grows across its face, square to the point's normal, which can never turn
        // it against the picture. Parallax's scatter shader takes the bitangent as cross(tangent, normal) * w (the other
        // way round from Unity's own) and lays the normal map's green along it, so w is the sign that points that up v.
        void Tangent(int i, Vec alongU, Vec alongV, out Vec tangent, out float w)
        {
            Vec n = Normals[i];
            tangent = alongU - n * Vec.Dot(alongU, n);
            if (tangent.Length < 1e-6 * Math.Max(1e-9, alongU.Length)) { Vec other; Frame(n, out tangent, out other); }
            tangent = tangent.Unit;
            w = Vec.Dot(Vec.Cross(tangent, n), alongV) >= 0 ? 1f : -1f;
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

        // A closed skin whose faces all run the same way round, three corners to each. Which side is out is told by the
        // room they enclose, so it may be hollow, bent or curled as it likes.
        public void Solid(List<Vec> corners)
        {
            double room = 0;
            for (int i = 0; i < corners.Count; i += 3)
                room += Vec.Dot(corners[i] - corners[0], Vec.Cross(corners[i + 1] - corners[0], corners[i + 2] - corners[0]));
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vec a = corners[i], b = corners[room < 0 ? i + 2 : i + 1], c = corners[room < 0 ? i + 1 : i + 2], n = Vec.Cross(b - a, c - a);
                if (!(n.Length > 1e-9)) continue;
                n = n.Unit;
                int k = Put(a, n);
                Put(b, n);
                Put(c, n);
                Triangles.Add(k);
                Triangles.Add(k + 1);
                Triangles.Add(k + 2);
            }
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

        // A lump: an icosahedron split "detail" times, pushed about, then squashed to its three half-widths. It is
        // shaded round across its edges: round a point of a plain icosahedron its faces turn up to 71 degrees from each
        // other, and the pushing about adds a little.
        public void Lump(Vec centre, double rx, double ry, double rz, int detail, double rough, int seed, double lean)
        {
            double before = creaseNow;
            creaseNow = 80;
            LumpFaces(centre, rx, ry, rz, detail, rough, seed, lean);
            creaseNow = before;
        }

        void LumpFaces(Vec centre, double rx, double ry, double rz, int detail, double rough, int seed, double lean)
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
            Fold();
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
            Vec[] alongU, alongV;
            Slopes(out alongU, out alongV);
            for (int i = 0; i < Normals.Count; i++)
            {
                Vec side;
                float hand;
                Tangent(i, alongU[i], alongV[i], out side, out hand);
                w.Write((float)side.X); w.Write((float)side.Y); w.Write((float)side.Z); w.Write(hand);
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
