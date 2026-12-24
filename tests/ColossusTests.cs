using System;
using System.Collections.Generic;
using System.IO;
using PhoenixTex;

// The giants (Colossi.cs), what they are made of (Skins.cs), how they and the landmarks are spread, and the grounds.
public static class ColossusTests
{
    static string Folder(string name) { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", name); }

    static List<ShapeSpec> Parts(Grove g)
    {
        List<ShapeSpec> parts = new List<ShapeSpec> { g.Colossus };
        if (g.Trim != null) parts.Add(g.Trim);
        return parts;
    }

    static void Span(Model m, out double low, out double high)
    {
        low = 1e9; high = -1e9;
        foreach (Vec p in m.Points) { low = Math.Min(low, p.Y); high = Math.Max(high, p.Y); }
    }

    public static void EveryWorldHasOneGiantAndNoTwoAreAlike()
    {
        Dictionary<string, string> seen = new Dictionary<string, string>();
        Check.True(Scatters.Groves.Length == 61, "61 worlds");
        foreach (Grove g in Scatters.Groves)
        {
            Check.True(g.Colossus != null, g.World + " has a giant");
            Check.True(Colossi.Is(g.Colossus.Kind), g.World + " giant kind");
            Check.True(Colossi.Living(g.Colossus.Kind) == g.Living, g.World + ": plants and shells on living worlds, stone and glass on the rest");
            Check.True((g.Trim != null) == Colossi.TwoParts(g.Colossus.Kind), g.World + " halves");
            if (g.Trim != null) Check.True(g.Trim.Part == 1 && g.Trim.Seed == g.Colossus.Seed && g.Trim.Size == g.Colossus.Size && g.Trim.Kind == g.Colossus.Kind, g.World + " halves of one giant");
            string shape = g.Colossus.Kind + " " + g.Colossus.A + " " + g.Colossus.B + " " + g.Colossus.C;
            string other;
            Check.True(!seen.TryGetValue(shape, out other), g.World + " has the giant of " + other);
            seen[shape] = g.World;
            if (g.Living)
            {
                string kind = g.Colossus.Kind.ToString();
                Check.True(!seen.ContainsKey(kind), g.World + " shares its plant");
                seen[kind] = g.World;
            }
        }
    }

    // 40 to 120 m, rooted in the ground at every distance, and no jump in height as the models change with distance
    public static void GiantsAreAsTallAsMeantAndRooted()
    {
        foreach (Grove g in Scatters.Groves)
        {
            double top = 0;
            double[] tops = new double[3];
            for (int lod = 0; lod < 3; lod++)
            {
                double low, high;
                Span(Structures.Build(g.Colossus, lod), out low, out high);
                Check.True(low < -0.06 * g.Colossus.Size, g.World + " " + g.Colossus.Kind + " level " + lod + " foot at " + low.ToString("0.0") + " m");
                if (g.Trim != null)
                {
                    double l2, h2;
                    Span(Structures.Build(g.Trim, lod), out l2, out h2);
                    high = Math.Max(high, h2);
                }
                tops[lod] = high;
            }
            top = tops[2];
            Check.True(top >= 38 && top <= 122, g.World + " stands " + top.ToString("0.0") + " m");
            Check.True(Math.Abs(top / g.Colossus.Size - 1) < 0.14, g.World + " stands " + top.ToString("0.0") + " m, meant " + g.Colossus.Size);
            Check.True(Math.Abs(tops[1] / top - 1) < 0.04, g.World + " middle model " + tops[1].ToString("0.0") + " m tall, close " + top.ToString("0.0"));
            Check.True(Math.Abs(tops[0] / top - 1) < 0.14, g.World + " far model " + tops[0].ToString("0.0") + " m tall, close " + top.ToString("0.0"));
        }
    }

    // Seen from one side only, a hole shows as a hole. Corners are matched by place: every edge is used as often one way as
    // the other, which only a closed skin wound one way does. Its volume is above nothing: the outside is outside.
    public static void GiantsAreClosedAndFaceOutward()
    {
        foreach (Grove g in Scatters.Groves)
            foreach (ShapeSpec s in Parts(g))
                for (int lod = 0; lod < 3; lod++)
                {
                    Model m = Structures.Build(s, lod);
                    string who = g.World + " " + s.Kind + " part " + s.Part + " level " + lod;
                    double open = OpenEdges(m), area, volume;
                    Size(m, out area, out volume);
                    Check.True(open < 1e-3 * Math.Sqrt(area), who + " has " + open.ToString("0.000") + " m of open edge");
                    Check.True(volume > 0, who + " is inside out: " + volume);
                }
    }

    static string At(Vec p) { return Math.Round(p.X * 1e5) + "," + Math.Round(p.Y * 1e5) + "," + Math.Round(p.Z * 1e5); }

    static double OpenEdges(Model m)
    {
        Dictionary<string, int> balance = new Dictionary<string, int>();
        Dictionary<string, double> length = new Dictionary<string, double>();
        for (int t = 0; t < m.Count; t++)
            for (int e = 0; e < 3; e++)
            {
                Vec p = m.Points[m.Triangles[t * 3 + e]], q = m.Points[m.Triangles[t * 3 + (e + 1) % 3]];
                string a = At(p), b = At(q);
                if (a == b) continue;
                bool on = string.CompareOrdinal(a, b) < 0;
                string key = on ? a + "|" + b : b + "|" + a;
                int n;
                balance.TryGetValue(key, out n);
                balance[key] = n + (on ? 1 : -1);
                length[key] = (q - p).Length;
            }
        double open = 0;
        foreach (KeyValuePair<string, int> u in balance) if (u.Value != 0) open += length[u.Key];
        return open;
    }

    static void Size(Model m, out double area, out double volume)
    {
        area = 0; volume = 0;
        // the way round that is drawn is told by the normals: a face whose winding and normals disagree fails elsewhere
        for (int t = 0; t < m.Count; t++)
        {
            Vec a = m.Points[m.Triangles[t * 3]], b = m.Points[m.Triangles[t * 3 + 1]], c = m.Points[m.Triangles[t * 3 + 2]];
            area += Vec.Cross(b - a, c - a).Length / 2;
            volume += Vec.Dot(a, Vec.Cross(b, c)) / 6;
        }
    }

    // Carved giants are one piece at every distance. The rest are put together from many, each reaching the ground or
    // touching one that does: nothing hangs in the air beside them.
    public static void NothingFloats()
    {
        foreach (Grove g in Scatters.Groves)
            foreach (ShapeSpec s in Parts(g))
                for (int lod = 0; lod < 3; lod++)
                {
                    // leaves and petals hang from the other half, so there both halves are looked at together
                    List<Model> all = new List<Model> { Structures.Build(s, lod) };
                    if (s.Part == 1) all.Insert(0, Structures.Build(g.Colossus, lod));
                    int pieces;
                    if (s.Kind == Shape.Split) { SplitHangsTogether(g, s, lod, all[all.Count - 1]); continue; }
                    string lost = Floating(all, out pieces);
                    // the middle one also has the stone deep under it that keeps it solid
                    if (s.Kind == Shape.Fin || s.Kind == Shape.Balanced || s.Kind == Shape.Ring || s.Kind == Shape.Turret && s.Part == 0)
                        Check.True(pieces == (lod == 1 && s.Part == 0 ? 2 : 1), g.World + " " + s.Kind + " level " + lod + " is in " + pieces + " pieces");
                    Check.True(lost == null, g.World + " " + s.Kind + " part " + s.Part + " level " + lod + ": " + lost);
                }
    }

    // A split spire is meant to have blocks hanging round it: they hang well clear of the ground, and all else stands.
    static void SplitHangsTogether(Grove g, ShapeSpec s, int lod, Model m)
    {
        string who = g.World + " split spire part " + s.Part + " level " + lod;
        int standing = 0, hanging = 0;
        foreach (List<Vec> piece in Pieces(m))
        {
            double low = 1e9, high = -1e9;
            foreach (Vec p in piece) { low = Math.Min(low, p.Y); high = Math.Max(high, p.Y); }
            if (low < 0) { standing++; continue; }
            hanging++;
            Check.True(low > 0.3 * s.Size, who + ": a block hangs only " + low.ToString("0.0") + " m up");
        }
        Check.True(standing >= 1, who + " stands");
        if (s.Part == 0) Check.True(hanging >= 3, who + " has " + hanging + " blocks round it");
        else Check.True(hanging == 0, who + ": glass hangs in the air");
    }

    // Stones that hang over the ground: most of them well above it, so that a kerbal can walk under them, and at every
    // distance as high.
    public static void HangingStonesHangClearOfTheGround()
    {
        int worlds = 0;
        foreach (Grove g in Scatters.Groves)
        {
            if (g.Hanging == null) continue;
            worlds++;
            Check.True(Scatters.Layers(g).Find(l => l.Name == "Hanging") != null, g.World + " has them in its file");
            double[] tops = new double[3];
            for (int lod = 0; lod < 3; lod++)
            {
                int up = 0, down = 0;
                foreach (List<Vec> piece in Pieces(Structures.Build(g.Hanging, lod)))
                {
                    double low = 1e9, high = -1e9;
                    foreach (Vec p in piece) { low = Math.Min(low, p.Y); high = Math.Max(high, p.Y); }
                    tops[lod] = Math.Max(tops[lod], high);
                    if (low < 0) { down++; continue; }
                    up++;
                    Check.True(low > 0.08 * g.Hanging.Size, g.World + " level " + lod + ": a stone hangs " + low.ToString("0.0") + " m up");
                }
                Check.True(up >= 3 && down >= 1, g.World + " level " + lod + ": " + up + " hang, " + down + " lie");
            }
            Check.True(Math.Abs(tops[0] / tops[2] - 1) < 0.1 && Math.Abs(tops[1] / tops[2] - 1) < 0.1, g.World + " hang as high from afar");
        }
        Check.True(worlds == 2, "the broken worlds have them");
    }

    // Seen in the game: a block of the iron giant hung a hand's breadth over the slope, its shadow under it. Whatever comes
    // near the ground has to go into it, deeper the further out it stands. Those that lie with the ground need only allow for
    // how uneven it is; those that stay upright have the whole slope to allow for.
    public static void NothingHangsJustOverTheGround()
    {
        foreach (Grove g in Scatters.Groves)
            foreach (ShapeSpec s in Parts(g))
            {
                if (Colossi.Living(s.Kind) || s.Kind == Shape.Rose || s.Kind == Shape.Split) continue;       // roots have a test of their own, and petals grow from a heart in the ground
                double fall = Colossi.Upright(s.Kind) ? Math.Tan(12 * Math.PI / 180) : 0.05, near = s.Kind == Shape.Hopper ? 0.10 * s.Size : 0.4;
                foreach (List<Vec> piece in Pieces(Structures.Build(s, 2)))
                {
                    Vec low = piece[0];
                    foreach (Vec p in piece) if (p.Y < low.Y) low = p;
                    if (s.Kind == Shape.Geode && s.Part == 1 && Colossi.GeodeOpen(s, low) < 0) continue;          // inside the stone
                    double away = Math.Sqrt(low.X * low.X + low.Z * low.Z);
                    Check.True(low.Y > near || low.Y <= -fall * away, g.World + " " + s.Kind + ": a piece ends " + low.Y.ToString("0.0") + " m up, " + away.ToString("0.0") + " m out");
                    // and a block is seen from below unless all of its foot is in the ground
                    if (s.Kind != Shape.Hopper || s.A < 0.3 || low.Y > near) continue;
                    double top = -1e9;
                    foreach (Vec p in piece) top = Math.Max(top, p.Y);
                    int under = 0;
                    foreach (Vec p in piece) if (p.Y < 0) under++;
                    Check.True(under >= 12, g.World + ": only " + under / 3 + " corners of a block " + (top - low.Y).ToString("0") + " m tall are in the ground");
                }
            }
    }

    // Seen in the game: bright specks on the back of a geode, the feet of crystals that came through its rind.
    public static void NoCrystalComesThroughTheBackOfAGeode()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (g.Colossus.Kind != Shape.Geode) continue;
            foreach (ShapeSpec s in Parts(g))
            {
                if (s.Part != 1) continue;
                for (int lod = 0; lod < 3; lod++)
                {
                    int inside = 0;
                    foreach (Vec p in Structures.Build(s, lod).Points)
                    {
                        if (p.Y < 0 || Colossi.GeodeOpen(s, p) > -0.05 * s.Size) continue;            // in the ground, or by the opening, where some lie
                        inside++;
                        double over = Colossi.GeodeOutside(s, p);
                        Check.True(over < -0.008 * s.Size, g.World + " level " + lod + ": a crystal ends " + over.ToString("0.00") + " m past the rind");
                    }
                    Check.True(inside > 100, g.World + " level " + lod + " has crystals in it: " + inside);
                }
            }
        }
    }

    // the parts of a model that hang together
    static List<List<Vec>> Pieces(Model m)
    {
        Dictionary<string, int> ids = new Dictionary<string, int>();
        List<int> up = new List<int>();
        Func<int, int> root = null;
        root = delegate(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; };
        int[] of = new int[m.Points.Count];
        for (int i = 0; i < of.Length; i++)
        {
            string key = At(m.Points[i]);
            int id;
            if (!ids.TryGetValue(key, out id)) { ids[key] = id = up.Count; up.Add(id); }
            of[i] = id;
        }
        for (int t = 0; t < m.Count; t++) { up[root(of[m.Triangles[t * 3]])] = root(of[m.Triangles[t * 3 + 1]]); up[root(of[m.Triangles[t * 3 + 1]])] = root(of[m.Triangles[t * 3 + 2]]); }
        Dictionary<int, List<Vec>> all = new Dictionary<int, List<Vec>>();
        for (int i = 0; i < of.Length; i++)
        {
            List<Vec> mine;
            if (!all.TryGetValue(root(of[i]), out mine)) all[root(of[i])] = mine = new List<Vec>();
            mine.Add(m.Points[i]);
        }
        return new List<List<Vec>>(all.Values);
    }

    // A piece is held if it reaches the ground, or its box touches one that is held.
    static string Floating(List<Model> models, out int pieces)
    {
        List<double[]> boxes = new List<double[]>();
        foreach (Model m in models)
        {
            Dictionary<string, int> ids = new Dictionary<string, int>();
            List<int> up = new List<int>();
            Func<int, int> root = null;
            root = delegate(int i) { while (up[i] != i) { up[i] = up[up[i]]; i = up[i]; } return i; };
            int[] of = new int[m.Points.Count];
            for (int i = 0; i < of.Length; i++)
            {
                string key = At(m.Points[i]);
                int id;
                if (!ids.TryGetValue(key, out id)) { ids[key] = id = up.Count; up.Add(id); }
                of[i] = id;
            }
            for (int t = 0; t < m.Count; t++) { up[root(of[m.Triangles[t * 3]])] = root(of[m.Triangles[t * 3 + 1]]); up[root(of[m.Triangles[t * 3 + 1]])] = root(of[m.Triangles[t * 3 + 2]]); }
            Dictionary<int, double[]> mine = new Dictionary<int, double[]>();
            for (int i = 0; i < of.Length; i++)
            {
                double[] b;
                if (!mine.TryGetValue(root(of[i]), out b)) mine[root(of[i])] = b = new double[] { 1e9, 1e9, 1e9, -1e9, -1e9, -1e9 };
                Vec p = m.Points[i];
                b[0] = Math.Min(b[0], p.X); b[1] = Math.Min(b[1], p.Y); b[2] = Math.Min(b[2], p.Z);
                b[3] = Math.Max(b[3], p.X); b[4] = Math.Max(b[4], p.Y); b[5] = Math.Max(b[5], p.Z);
            }
            boxes.AddRange(mine.Values);
        }
        pieces = boxes.Count;
        bool[] held = new bool[boxes.Count];
        bool more = true;
        while (more)
        {
            more = false;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (held[i]) continue;
                bool now = boxes[i][1] < 0.2;
                for (int j = 0; j < boxes.Count && !now; j++)
                    now = held[j] && boxes[i][0] <= boxes[j][3] && boxes[j][0] <= boxes[i][3] && boxes[i][1] <= boxes[j][4] && boxes[j][1] <= boxes[i][4] && boxes[i][2] <= boxes[j][5] && boxes[j][2] <= boxes[i][5];
                if (now) { held[i] = true; more = true; }
            }
        }
        for (int i = 0; i < boxes.Count; i++)
            if (!held[i]) return "a piece hangs in the air from " + boxes[i][1].ToString("0.0") + " to " + boxes[i][4].ToString("0.0") + " m up";
        return null;
    }

    // Parallax gives a collider only to a scatter of its own, never to one that shares another's places, and makes it of
    // the middle model: the toadstool's cap, which is the shared half, needs something under it to land on.
    public static void TheToadstoolCanBeLandedOn()
    {
        Grove g = Array.Find(Scatters.Groves, x => x.Colossus.Kind == Shape.Toadstool);
        double low, stalk, l2, cap;
        Span(Structures.Build(g.Colossus, 1), out low, out stalk);
        Span(Structures.Build(g.Trim, 1), out l2, out cap);
        Check.True(cap - stalk > 0.2 && cap - stalk < 0.8, "the stalk's model fills the cap to " + (cap - stalk) + " m under its top");
    }

    // The solid model is the middle one, what is seen near by is the close one: nothing seen may be air, nothing solid unseen.
    public static void WhatIsSolidIsWhatIsSeen()
    {
        foreach (Grove g in Scatters.Groves)
        {
            Model seen = Structures.Build(g.Colossus, 2), solid = Structures.Build(g.Colossus, 1);
            string who = g.World + " " + g.Colossus.Kind;
            // (the upper side of the toadstool's gills is inside its cap, where nobody sees it)
            double most, share = Apart(new[] { seen }, new[] { solid }, 1.5, out most);
            Check.True(share < (g.Colossus.Kind == Shape.Toadstool ? 0.25 : 0.03), who + ": " + (share * 100).ToString("0") + "% of what is seen is over 1.5 m from anything solid, " + most.ToString("0.0") + " m at most");
            Model[] whole = g.Trim == null ? new[] { seen } : new[] { seen, Structures.Build(g.Trim, 2) };
            share = Apart(new[] { solid }, whole, 1.5, out most);
            Check.True(share < 0.03, who + ": " + (share * 100).ToString("0") + "% of what is solid is over 1.5 m from anything seen, " + most.ToString("0.0") + " m at most");
            // the crystals in a geode and the cap of the toadstool are the half that shares its places, which Parallax never makes
            // solid: the rind and the stalk hold cores of them
            if (g.Colossus.Kind != Shape.Geode && g.Colossus.Kind != Shape.Toadstool) continue;
            share = Apart(new[] { whole[1] }, new[] { solid }, 1.5, out most);
            // (warts stand up to two metres out of the cap)
            Check.True(share < (g.Colossus.Kind == Shape.Toadstool ? 0.25 : 0.12) && most < 5, who + ": " + (share * 100).ToString("0") + "% of its crystals or cap are over 1.5 m from anything solid, " + most.ToString("0.0") + " m at most");
        }
    }

    // the share of one model's surface, from a metre up, that is farther than that from the other's
    static double Apart(Model[] ones, Model[] others, double limit, out double most)
    {
        Model a = Together(ones), b = Together(others);
        double area = 0, next = 0;
        int all = 0, off = 0, count = 500;
        List<Vec> points = new List<Vec>();
        for (int pass = 0; pass < 2; pass++)
        {
            double sum = 0;
            for (int t = 0; t < a.Count; t++)
            {
                Vec p = a.Points[a.Triangles[t * 3]], q = a.Points[a.Triangles[t * 3 + 1]], r = a.Points[a.Triangles[t * 3 + 2]];
                if ((p.Y + q.Y + r.Y) / 3 < 1) continue;
                sum += Vec.Cross(q - p, r - p).Length / 2;
                if (pass == 0) continue;
                for (; next < sum; next += area / count)
                {
                    double u = Noise.Unit(points.Count, 1, 1, 7), v = Noise.Unit(points.Count, 2, 1, 7);
                    if (u + v > 1) { u = 1 - u; v = 1 - v; }
                    points.Add(p + (q - p) * u + (r - p) * v);
                }
            }
            area = sum;
        }
        most = 0;
        foreach (Vec p in points)
        {
            if (p.Y < 1) continue;
            double best = 1e18;
            for (int t = 0; t < b.Count && best > 0.01; t++) best = Math.Min(best, Away(p, b.Points[b.Triangles[t * 3]], b.Points[b.Triangles[t * 3 + 1]], b.Points[b.Triangles[t * 3 + 2]]));
            best = Math.Sqrt(best);
            all++;
            if (best > limit) off++;
            most = Math.Max(most, best);
        }
        return off / (double)Math.Max(1, all);
    }

    static Model Together(Model[] all)
    {
        Model m = new Model();
        foreach (Model one in all)
        {
            int at = m.Points.Count;
            m.Points.AddRange(one.Points);
            foreach (int i in one.Triangles) m.Triangles.Add(at + i);
        }
        return m;
    }

    // the square of how far a point is from a triangle
    static double Away(Vec p, Vec a, Vec b, Vec c)
    {
        Vec ab = b - a, ac = c - a, ap = p - a, n = Vec.Cross(ab, ac);
        double nn = Vec.Dot(n, n);
        if (nn > 1e-12)
        {
            double v = Vec.Dot(Vec.Cross(ap, ac), n) / nn, w = Vec.Dot(Vec.Cross(ab, ap), n) / nn;
            if (v >= 0 && w >= 0 && v + w <= 1) { double h = Vec.Dot(ap, n); return h * h / nn; }
        }
        return Math.Min(Beside(p, a, b), Math.Min(Beside(p, b, c), Beside(p, c, a)));
    }

    static double Beside(Vec p, Vec a, Vec b)
    {
        Vec ab = b - a;
        double l = Vec.Dot(ab, ab), t = l < 1e-12 ? 0 : Math.Max(0, Math.Min(1, Vec.Dot(p - a, ab) / l));
        Vec d = p - (a + ab * t);
        return Vec.Dot(d, d);
    }

    // Parallax takes a giant's collider away once the craft's root part is farther from the giant's foot than the root of the
    // craft's size squared and the reach squared; the reach is the farthest corner of the middle model, times its scale.
    public static void AGiantStaysSolidUnderACraftOnTop()
    {
        foreach (Grove g in Scatters.Groves)
        {
            Model solid = Structures.Build(g.Colossus, 1);
            double reach = 0, top = 0;
            foreach (Vec p in solid.Points) { reach = Math.Max(reach, p.Length); if (p.Y > 0) top = Math.Max(top, p.Length); }
            Layer giant = Scatters.Layers(g).Find(l => l.Name == "Colossus");
            // a small lander, a rover, a tall lander: size and how high its root part sits
            foreach (double[] craft in new[] { new[] { 1.5, 1.0 }, new[] { 4, 2.0 }, new[] { 12, 8.0 } })
                foreach (double scale in new[] { 0.75, 1.0, 1.2 })
                {
                    double root = top * scale + craft[1];
                    Check.True(root * root < craft[0] * craft[0] + reach * reach * scale * scale, g.World + " " + g.Colossus.Kind + " at " + scale + ": a craft of " + craft[0] + " m on top is " + root.ToString("0.0") + " m off, solid to " + (reach * scale).ToString("0.0"));
                }
        }
    }

    // about one to a dozen square kilometres, only where the ground is nearly level, seen from far off
    public static void GiantsAreRareAndSeenFromAfar()
    {
        foreach (Grove g in Scatters.Groves)
        {
            Layer giant = Scatters.Layers(g).Find(l => l.Name == "Colossus");
            int population;
            double chance;
            Scatters.Density(g.World, giant, out population, out chance);
            double each = Scatters.CellArea(g.World) / (population * chance);
            Check.True(each > 11.8e6 && each < 12.2e6, g.World + " has one to " + each + " square metres");
            Check.True(giant.Range >= Math.Min(8000, Scatters.Radius(g.World) / 4 - 1), g.World + " giants drawn to " + giant.Range);
            Check.True(giant.Upright == Colossi.Upright(g.Colossus.Kind) && giant.Collision == 3 && giant.Deviance <= 0.05, g.World + " giants lie with the ground if they may, solid, on even ground");
            // the slope Parallax lets it stand on: cos^8 stretched by the contrast about the midpoint falls to nought
            double limit = Math.Acos(Math.Pow(giant.SteepMidpoint - giant.SteepMidpoint / giant.SteepContrast, 1 / 8.0)) * 180 / Math.PI;
            Check.True(limit > 9 && limit < 14, g.World + " giants on slopes up to " + limit + " degrees");
        }
        // the figure in the file has to keep enough digits: four behind the point turned one in 12 km2 into nought or double
        foreach (CfgNode top in CfgNode.Parse(File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Scatters.cfg")), "Scatters.cfg").Nodes)
            foreach (CfgNode body in top.Nodes)
                foreach (CfgNode s in body.Nodes)
                {
                    if (s.Name != "Scatter" || s.Value("name") != "Colossus") continue;
                    string world = body.Value("name").Substring(4);
                    double each = Scatters.CellArea(world) / (s.Node("Distribution").Number("spawnChance") * s.Node("Distribution").Number("populationMultiplier"));
                    Check.True(each > 11.8e6 && each < 12.2e6, world + "'s file has one to " + each + " square metres");
                    bool upright = Colossi.Upright(Array.Find(Scatters.Groves, x => x.World == world).Colossus.Kind);
                    Check.True(s.Node("Distribution").Value("alignToTerrainNormal") == (upright ? "False" : "True"), world + "'s file stands them " + (upright ? "upright" : "square to the ground"));
                }
    }

    // landmarks of stone and ice stand in groups with open ground between
    public static void LandmarksStandInGroups()
    {
        foreach (Grove g in Scatters.Groves)
        {
            if (g.Living) continue;
            Layer l = Scatters.Layers(g).Find(x => x.Name == "Landmark");
            Check.True(l.NoiseSize >= 1000 && l.NoiseSize <= 2500 && l.Cutoff >= 0.6 && l.Cutoff <= 0.75, g.World + " groups: noise " + l.NoiseSize + " m, kept above " + l.Cutoff);
            double inGroup = Math.PI * Math.Pow(l.NoiseSize / 3.4 / 2, 2) * l.Fill / (l.Spacing * l.Spacing);
            Check.True(inGroup > 5 && inGroup < 25, g.World + " has " + inGroup + " landmarks to a group");
        }
    }

    public static void GlassAndMetalAreWhereTheyBelong()
    {
        Dictionary<string, string> tints = new Dictionary<string, string>();
        int glass = 0, metal = 0;
        foreach (Grove g in Scatters.Groves)
        {
            foreach (Layer l in Scatters.Layers(g))
            {
                string who = g.World + " " + l.Name;
                if (l.Glass != null)
                {
                    bool sheen = Array.IndexOf(Skins.Sheens, Skins.Named(l.Glass)) >= 0;
                    Check.True(!g.Living, who + " is no plant");
                    Check.True(sheen == (g.Metal != null), who + ": metal mirrors, glass is seen into");
                    Check.True(l.Glow == !sheen, who + (sheen ? " lets no light through" : " lets light through"));
                    Check.True(l.Refraction > 0 && l.Refraction <= 4, who + " is lit from inside no more than four times over");
                    // Parallax takes the unit vector of (skin + light): at exactly one against the other it would be nothing
                    Check.True(Math.Abs(l.GlowNormal) <= 0.9, who + " never divides by nothing");
                }
                if (l.Name != "Colossus") continue;
                if (g.Metal != null) metal++;
                else if (g.Glass != null) glass++;
            }
            if (g.Glass == null || g.Glass == "Ice") continue;
            Check.True(!tints.ContainsKey(g.Glass), g.World + " has the glass of " + (tints.ContainsKey(g.Glass) ? tints[g.Glass] : ""));
            tints[g.Glass] = g.World;
        }
        Check.True(glass == 15 && metal == 4, "15 worlds of glass and 4 of metal, " + glass + " and " + metal);
        foreach (Tint t in Skins.Tints) Check.True(t.Name == "Ice" || tints.ContainsKey(t.Name), t.Name + " glass is used");
        foreach (Tint t in Skins.Sheens) Check.True(tints.ContainsKey(t.Name), t.Name + " is used");
    }

    // A flat face seen from a few hundred metres looks one way into the glass, all of it: where the picture of the inside
    // was dark, the whole face was a slab of slate. The game reads the picture as sRGB, so 0.2 in it is 0.03 of the light.
    public static void NoFaceOfAGlassGiantIsLeftDark()
    {
        foreach (Tint t in Skins.Tints)
        {
            byte[][] sides = Skins.Cube(t, 64);
            int dark = 0, all = 0;
            double sum = 0, full = Math.Pow(Math.Max(t.R, Math.Max(t.G, t.B)), 2.2);       // black glass is meant to be dimmer
            foreach (byte[] side in sides)
                for (int o = 0; o < side.Length; o += 4)
                {
                    double light = Math.Pow(Math.Max(side[o], Math.Max(side[o + 1], side[o + 2])) / 255.0, 2.2) / full;
                    all++; sum += light;
                    if (light < 0.02) dark++;
                }
            Check.True(dark < 0.12 * all, t.Name + ": " + dark + " of " + all + " ways are dark");
            Check.True(sum / all > 0.09 && sum / all < 0.5, t.Name + " holds " + sum / all + " of the light");
        }
        // and the planes inside it, which show on a face whatever way it looks
        double mean = 0, square = 0;
        for (int j = 0; j < 64; j++)
            for (int i = 0; i < 64; i++)
            {
                double r, g, b, a;
                Skins.Colour("Glass", (i + 0.5) / 64, (j + 0.5) / 64, 0.5, out r, out g, out b, out a);
                mean += a / 4096; square += a * a / 4096;
            }
        Check.True(mean > 0.25 && Math.Sqrt(square - mean * mean) > 0.12, "planes show: " + mean + ", " + Math.Sqrt(square - mean * mean));
    }

    // Metal is dark with bright lights in it; the four differ in colour, and bismuth takes every colour there is.
    public static void MetalMirrorsLightsInADarkSky()
    {
        foreach (Tint t in Skins.Sheens)
        {
            int dark = 0, bright = 0, all = 0;
            bool[] hues = new bool[6];
            foreach (byte[] side in Skins.Cube(t, 64))
                for (int o = 0; o < side.Length; o += 4)
                {
                    int r = side[o], g = side[o + 1], b = side[o + 2], most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
                    all++;
                    if (most < 110) dark++;
                    if (most > 190) bright++;
                    if (most > 90 && most - least > 0.4 * most) hues[(most == r ? 0 : most == g ? 2 : 4) + (r + g + b - most - least > (most + least) / 2 ? 1 : 0)] = true;
                }
            Check.True(bright > 0.04 * all, t.Name + " has lights in it: " + bright + " of " + all);
            Check.True(t.Name == "Bismuth" || dark > 0.25 * all, t.Name + " has dark between them: " + dark + " of " + all);
            int found = 0; foreach (bool h in hues) if (h) found++;
            Check.True(t.Name == "Bismuth" ? found == 6 : found <= 2, t.Name + " shows " + found + " of six hues");
        }
    }

    public static void SkinsRepeatWithoutAnEdge()
    {
        foreach (string s in Skins.Names)
        {
            double sum = 0;
            for (int i = 0; i < 97; i++)
            {
                double t = (i + 0.37) / 97;
                Check.Near(Skins.Height(s, 0, t), Skins.Height(s, 1, t), 1e-9);
                Check.Near(Skins.Height(s, t, 0), Skins.Height(s, t, 1), 1e-9);
                double[] p = new double[4], q = new double[4];
                Skins.Colour(s, 0, t, 0.5, out p[0], out p[1], out p[2], out p[3]);
                Skins.Colour(s, 1, t, 0.5, out q[0], out q[1], out q[2], out q[3]);
                for (int c = 0; c < 4; c++) Check.Near(p[c], q[c], 1e-9);
                Skins.Colour(s, t, 0, 0.5, out p[0], out p[1], out p[2], out p[3]);
                Skins.Colour(s, t, 1, 0.5, out q[0], out q[1], out q[2], out q[3]);
                for (int c = 0; c < 4; c++) Check.Near(p[c], q[c], 1e-9);
                for (int j = 0; j < 97; j++)
                {
                    double h = Skins.Height(s, t, (j + 0.5) / 97);
                    Check.True(h >= 0 && h <= 1, s + " height " + h);
                    Skins.Colour(s, t, (j + 0.5) / 97, h, out p[0], out p[1], out p[2], out p[3]);
                    for (int c = 0; c < 4; c++) Check.True(p[c] > 0.02 && p[c] < 0.99, s + " colour " + c + " is " + p[c]);
                    sum += (p[0] + p[1] + p[2]) / 3;
                }
            }
            // the config's colours count on it
            Check.True(sum / 9409 > 0.38 && sum / 9409 < 0.62, s + " is about half grey: " + sum / 9409);
        }
    }

    // the sides of a glass's cube meet: just either side of an edge, two sides look nearly the same way
    public static void TheInsideOfTheGlassHasNoSeams()
    {
        Dictionary<string, int> sides = new Dictionary<string, int>();
        for (int side = 0; side < 6; side++)
        {
            Vec d = Skins.Way(side, 0, 0);
            double[] a = { d.X, d.Y, d.Z };
            Check.Near(Math.Abs(a[side / 2]), 1, 1e-12);
            Check.True((a[side / 2] > 0) == (side % 2 == 0), "side " + side + " looks along its own axis");
        }
        // each corner of the cube is the corner of three sides
        for (int side = 0; side < 6; side++)
            foreach (int x in new[] { -1, 1 })
                foreach (int y in new[] { -1, 1 })
                {
                    Vec d = Skins.Way(side, x, y);
                    string key = Math.Sign(d.X) + "," + Math.Sign(d.Y) + "," + Math.Sign(d.Z);
                    int n;
                    sides.TryGetValue(key, out n);
                    sides[key] = n + 1;
                }
        Check.True(sides.Count == 8, "eight corners");
        foreach (KeyValuePair<string, int> c in sides) Check.True(c.Value == 3, "corner " + c.Key + " in " + c.Value + " sides");
        // the turn of each picture, as graphics cards take it: on +x, right is -z and down is -y
        Vec right = Skins.Way(0, 0.5, 0), down = Skins.Way(4, 0, 0.5);
        Check.True(right.Z < 0 && Math.Abs(right.Y) < 1e-12 && down.Y < 0 && Math.Abs(down.X) < 1e-12, "turned the way a graphics card reads them");

        foreach (Tint t in Skins.Tints)
        {
            byte[][] cube = Skins.Cube(t, 16);
            double sum = 0, squares = 0, r = 0, b = 0;
            foreach (byte[] s in cube)
                for (int k = 0; k < 256; k++)
                {
                    double v = (s[k * 4] + s[k * 4 + 1] + s[k * 4 + 2]) / 765.0;
                    sum += v; squares += v * v; r += s[k * 4]; b += s[k * 4 + 2];
                }
            double mean = sum / 1536, sd = Math.Sqrt(squares / 1536 - mean * mean);
            Check.True(mean > 0.10 && mean < 0.55 && sd > 0.05, t.Name + " glass: light " + mean + ", spread " + sd);
            Check.True((r > b) == (t.R > t.B), t.Name + " glass has its colour");
        }
    }

    public static void ColossusPicturesAreUpToDate()
    {
        string made = Path.Combine(Path.GetTempPath(), "pxa-colossus-" + System.Diagnostics.Process.GetCurrentProcess().Id);
        try
        {
            Skins.Write(made);
            string[] files = Directory.GetFiles(made);
            Check.True(files.Length == 2 * Skins.Names.Length + Skins.Tints.Length + Skins.Sheens.Length + 1, "pictures made: " + files.Length);
            Check.True(Directory.GetFiles(Folder("Colossus")).Length == files.Length, "no other pictures in the folder");
            foreach (string f in files)
            {
                byte[] a = File.ReadAllBytes(f), b = File.ReadAllBytes(Path.Combine(Folder("Colossus"), Path.GetFileName(f)));
                bool same = a.Length == b.Length;
                for (int i = 0; i < a.Length && same; i++) same = a[i] == b[i];
                Check.True(same, Path.GetFileName(f) + " matches the code: run build.ps1 textures -Only Structures");
            }
        }
        finally { if (Directory.Exists(made)) Directory.Delete(made, true); }
    }

    // a cube in one file: the flag that says so, and six whole sides, each with its smaller copies, one after another
    public static void GlassCubesAreWholeFiles()
    {
        List<Tint> all = new List<Tint>(Skins.Tints);
        all.AddRange(Skins.Sheens);
        foreach (Tint t in all)
        {
            int size = Array.IndexOf(Skins.Sheens, t) >= 0 ? Skins.CubeSize / 2 : Skins.CubeSize;
            byte[] f = File.ReadAllBytes(Path.Combine(Folder("Colossus"), "Inside_" + t.Name + ".dds"));
            Check.True(BitConverter.ToInt32(f, 112) == 0xFE00, t.Name + " is a cube with all six sides");
            Check.True(BitConverter.ToInt32(f, 12) == size && BitConverter.ToInt32(f, 16) == size, t.Name + " size");
            int levels = BitConverter.ToInt32(f, 28), side = 0;
            for (int l = 0; l < levels; l++) { int s = Math.Max(1, size >> l), b = (s + 3) / 4; side += b * b * 8; }
            Check.True(size >> (levels - 1) == 1, t.Name + " copies down to one pixel");
            Check.True(f.Length == 128 + 6 * side, t.Name + " length " + f.Length + ", meant " + (128 + 6 * side));
        }
        // and a plain picture says it is none
        byte[] plain = Dds.Dxt5(new byte[64], 4, 4);
        Check.True(BitConverter.ToInt32(plain, 112) == 0, "a plain picture is no cube");
    }

    // Each ground has a pattern of its own. Rock, ice, crust, mud and columns were once the same cracked cells, and crystal
    // was pebbles. Told apart by how their heights are spread and how fast they change over three distances.
    public static void NoTwoGroundsLookAlike()
    {
        Dictionary<string, double[]> marks = new Dictionary<string, double[]>();
        const int n = 160;
        foreach (string m in Terrain.Materials)
        {
            double[] h = new double[n * n];
            double mean = 0;
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { h[j * n + i] = Terrain.Height(m, i / (double)n, j / (double)n); mean += h[j * n + i]; }
            mean /= n * n;
            double sd = 0, skew = 0;
            foreach (double v in h) { sd += (v - mean) * (v - mean); skew += Math.Pow(v - mean, 3); }
            sd = Math.Sqrt(sd / (n * n)); skew = skew / (n * n) / Math.Pow(sd, 3);
            List<double> mark = new List<double> { skew };
            foreach (int step in new[] { 1, 4, 12 })
            {
                double across = 0, up = 0;
                for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { across += Math.Abs(h[j * n + (i + step) % n] - h[j * n + i]); up += Math.Abs(h[((j + step) % n) * n + i] - h[j * n + i]); }
                mark.Add(across / (n * n) / sd * 3); mark.Add(up / (n * n) / sd * 3);
            }
            marks[m] = mark.ToArray();
        }
        foreach (string a in Terrain.Materials)
            foreach (string b in Terrain.Materials)
            {
                if (string.CompareOrdinal(a, b) >= 0) continue;
                double far = 0;
                for (int k = 0; k < marks[a].Length; k++) far = Math.Max(far, Math.Abs(marks[a][k] - marks[b][k]));
                Check.True(far > 0.25, a + " and " + b + " ground look alike: " + far);
            }
    }

    // crystal ground is flat faces: most of it has the slope of the ground right beside it, with sharp turns between
    public static void CrystalGroundIsFlatFacesWithSharpEdges()
    {
        const int n = 512;
        const double step = 1.0 / 1024;
        int flat = 0, sharp = 0;
        for (int k = 0; k < n; k++)
        {
            double u = Noise.Unit(k, 1, 1, 77), v = Noise.Unit(k, 2, 1, 77);
            double a = Terrain.Facets(u, v, 5, 141, 1.9, 1.0), b = Terrain.Facets(u + step, v, 5, 141, 1.9, 1.0), c = Terrain.Facets(u + 2 * step, v, 5, 141, 1.9, 1.0);
            double turn = Math.Abs(c - 2 * b + a);
            if (turn < 1e-9) flat++;
            else if (turn > 1e-3) sharp++;
        }
        Check.True(flat > n * 0.9 && sharp > 0, "flat " + flat + ", sharp " + sharp + " of " + n);
    }
}
