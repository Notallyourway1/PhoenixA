using System;
using System.Collections.Generic;

// In what order the stars on screen and the gas about them are painted. The game hides what is behind a star by its plain ball, but the
// face painted on that reaches farther: the belt of one that spins fast, the bulges of a swollen one, the wind in which a Wolf-Rayet
// star thins away. Gas painted over the faces wherever it was shone through all of that, and ended in a hard line at the ball. So each
// star is painted in two turns, first the light round it and then its face, and the gas behind it comes in between: its face then hides
// just as much of that as there is of the face. The light does not dim the gas, or a stream would change where it passes the edge.
// Engine-free, so that it can be tested.
namespace PhoenixSky
{
    public sealed class StarOrder
    {
        public const int Places = 3;            // stars one behind another: the nearest have a place each, the farthest share the first

        // the render queues of it all, one after another: under 2501, where Singularity's lenses bend whatever is there by then
        public const int First = 2487, Front = First + 3 * Places;
        public static int Light(int place) { return First + 3 * place; }
        public static int Behind(int place) { return First + 3 * place + 1; }       // gas behind the star in this place, and before those in the places under it
        public static int Face(int place) { return First + 3 * place + 2; }

        // Gas is behind a star from the plane in which its edge lies, or a little farther (its own point of light stands in the plane
        // through its middle, and belongs on it). Over so many radii from there it goes over from the one part to the other: all at once
        // it would be seen to go out as it is carried round.
        const double From = 0.02, Over = 0.15;

        const sbyte Split = -1, Reached = -2;   // in more parts than one; behind some star, not yet known how much of it

        struct Star
        {
            public Vec3d Along;                 // towards it: measures how far off a thing is, as one looks past its edge, by "Over"
            public double Starts;               // how far off what is behind it begins, so measured
            public int Place;
        }

        // All gas goes through this for every picture: so it is kept in plain arrays, which are many times as quick here as lists are.
        readonly List<Star> stars = new List<Star>();
        Vec3d[] corner = new Vec3d[0];          // the corners given
        sbyte[] whole = new sbyte[0];           // of each: the part it is in, most of them in the last, or Split
        float[] kept = new float[0];            // of those behind a star, for each place: how much is before that and all the places under it
        int[] three = new int[0];               // the triangles given
        int[] copies = new int[0];              // of each corner, for each part: its copy there and one more, 0 while there is none

        // What Sort leaves: corners by threes for each part. 0 .. Places - 1 are what is behind the star in that place, the last is before
        // all of them. A number past those of the corners given is a copy: of which corner, and how much of it there is in that part.
        public readonly List<int>[] Parts = new List<int>[Places + 1];
        public readonly List<int> CopyOf = new List<int>();
        public readonly List<float> CopyShare = new List<float>();

        public StarOrder()
        {
            for (int i = 0; i < Parts.Length; i++) Parts[i] = new List<int>();
        }

        // before a new frame's stars
        public void Clear() { stars.Clear(); }

        // a star whose face is painted in this place; centre from the camera
        public void Add(Vec3d centre, double radius, int place)
        {
            double away = centre.Length;
            if (!(radius > 0) || !(away > radius) || double.IsInfinity(away) || place < 0 || place >= Places) return;
            double edge = Math.Sqrt(away / radius * (away / radius) - 1);
            stars.Add(new Star { Along = centre * (1 / (radius * radius * edge * Over)), Starts = (edge + From) / Over, Place = place });
        }

        // looks which corners are behind a star, and how much; whether there are any
        bool Reach(List<Vec3d> at)
        {
            if (stars.Count == 0) return false;
            int corners = at.Count;
            if (corner.Length < corners)
            {
                corner = new Vec3d[corners * 3 / 2];
                whole = new sbyte[corner.Length];
                kept = new float[corner.Length * Places];
            }
            at.CopyTo(corner);
            for (int i = 0; i < corners; i++) whole[i] = Places;
            bool any = false;
            foreach (Star s in stars)
            {
                double x = s.Along.x, y = s.Along.y, z = s.Along.z, starts = s.Starts;
                for (int i = 0; i < corners; i++)
                {
                    double behind = corner[i].x * x + corner[i].y * y + corner[i].z * z - starts;
                    if (!(behind > 0)) continue;
                    int own = i * Places;
                    if (whole[i] == Places)
                    {
                        any = true;
                        whole[i] = Reached;
                        for (int p = 0; p < Places; p++) kept[own + p] = 1;
                    }
                    float before = behind < 1 ? (float)(1 - behind * behind * (3 - 2 * behind)) : 0;
                    // what is behind a star is behind those nearer than it too
                    for (int p = s.Place; p < Places; p++)
                        if (before < kept[own + p]) kept[own + p] = before;
                }
            }
            for (int i = 0; any && i < corners; i++)
            {
                if (whole[i] != Reached) continue;
                int own = i * Places, p = 0;
                while (p < Places && kept[own + p] >= 1) p++;       // the first that not all of it is before
                whole[i] = p == Places || kept[own + p] <= 0 ? (sbyte)p : Split;
            }
            return any;
        }

        // at: every corner, from the camera, in metres; triangles: three to each. What lies across a star's edge comes in two parts, with
        // shares that make up the whole.
        public void Sort(List<Vec3d> at, List<int> triangles)
        {
            foreach (List<int> part in Parts) part.Clear();
            CopyOf.Clear();
            CopyShare.Clear();
            if (!Reach(at))
            {
                Parts[Places].AddRange(triangles);
                return;
            }
            int corners = at.Count, count = triangles.Count;
            if (three.Length < count) three = new int[count * 3 / 2];
            triangles.CopyTo(three);
            bool copied = false;
            for (int t = 0; t + 2 < count; t += 3)
            {
                int a = three[t], b = three[t + 1], c = three[t + 2];
                if (whole[a] == whole[b] && whole[b] == whole[c] && whole[a] != Split)
                {
                    Put(Parts[whole[a]], a, b, c);
                    continue;
                }
                for (int part = 0; part <= Places; part++)
                {
                    float x = Share(a, part), y = Share(b, part), z = Share(c, part);
                    if (!(x + y + z > 0)) continue;
                    // (each by itself: numbers as coarse as these add up to a round 3 when one of them is only a hair under 1)
                    if (!copied && !(x >= 1 && y >= 1 && z >= 1))
                    {
                        copied = true;
                        if (copies.Length < corners * Parts.Length) copies = new int[corners * Parts.Length * 3 / 2];
                        else Array.Clear(copies, 0, corners * Parts.Length);
                    }
                    Put(Parts[part], Corner(a, part, x, corners), Corner(b, part, y, corners), Corner(c, part, z, corners));
                }
            }
        }

        // how much of a corner is in a part: before the places under it, and not before its own
        float Share(int of, int part)
        {
            if (whole[of] != Split) return part == whole[of] ? 1 : 0;
            float under = part == 0 ? 1 : kept[of * Places + part - 1];
            return part == Places ? under : under - kept[of * Places + part];
        }

        int Corner(int of, int part, float share, int corners)
        {
            if (share >= 1) return of;
            int at = of * Parts.Length + part;
            if (copies[at] == 0)
            {
                CopyOf.Add(of);
                CopyShare.Add(share);
                copies[at] = CopyOf.Count;
            }
            return corners + copies[at] - 1;
        }

        static void Put(List<int> part, int a, int b, int c)
        {
            part.Add(a);
            part.Add(b);
            part.Add(c);
        }
    }
}
