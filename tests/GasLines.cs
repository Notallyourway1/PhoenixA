using System;
using System.Collections.Generic;
using PhoenixSky;

// The lines of gas in a mesh. Each lies along the middle row of the picture of a soft dot, so it has soft sides; its points come in pairs, one on
// either side of it. What else the mesh holds (dots, the wind's streaks, the arcs over spots) is the rest.
public static class GasLines
{
    static bool IsLine(RecordingMesh m, int first)
    {
        float u = m.Us[first];
        return u == m.Us[first + 1] && m.Vs[first] == 0 && m.Vs[first + 1] == 1 && u != 0 && u != 1;          // (a streak has the ends of the picture at its ends)
    }

    // every whole line, as the first point of each pair across it
    public static List<List<int>> Of(RecordingMesh m) { return m.Ribbons().FindAll(run => IsLine(m, run[0])); }

    // a mesh with only the lines of this one, or with only the rest of it
    public static RecordingMesh Part(RecordingMesh m, bool lines)
    {
        RecordingMesh part = new RecordingMesh();
        int[] at = new int[m.Positions.Count];
        for (int i = 0; i + 1 < at.Length; i += 2)
            for (int j = i; j < i + 2; j++)
                at[j] = IsLine(m, i) == lines ? part.Add(m.Positions[j], m.Us[j], m.Vs[j], m.Colours[j]) : -1;
        foreach (int[] q in m.Quads)
            if (at[q[0]] >= 0) part.Quad(at[q[0]], at[q[1]], at[q[2]], at[q[3]]);
        return part;
    }

    public static Vec3d Middle(RecordingMesh m, int first) { return (m.Positions[first] + m.Positions[first + 1]) * 0.5; }
    public static double Half(RecordingMesh m, int first) { return (m.Positions[first + 1] - m.Positions[first]).Length * 0.5; }

    // What share of the light in a mesh of soft dots the star's own ball hides (centre from the camera). What faces the camera on the face of a star sinks
    // into it with one of its sides, and is cut off there along a hard edge.
    public static double Hidden(RecordingMesh m, Vec3d centre, double radius)
    {
        const int Along = 4, Over = 12;
        double all = 0, hidden = 0;
        foreach (int[] q in m.Quads)
        {
            if (m.Colours[q[0]].a + m.Colours[q[1]].a + m.Colours[q[2]].a + m.Colours[q[3]].a < 0.004f) continue;
            Vec3d a = m.Positions[q[0]], b = m.Positions[q[1]], c = m.Positions[q[2]], d = m.Positions[q[3]];
            double size = Vec3d.Cross(b.Normalized - a.Normalized, c.Normalized - a.Normalized).Length + Vec3d.Cross(b.Normalized - d.Normalized, c.Normalized - d.Normalized).Length;
            for (int i = 0; i < Along; i++)
                for (int j = 0; j < Over; j++)
                {
                    double x = (i + 0.5) / Along, y = (j + 0.5) / Over, wa = (1 - x) * (1 - y), wb = (1 - x) * y, wc = x * (1 - y), wd = x * y;
                    double light = size * (wa * m.Colours[q[0]].a + wb * m.Colours[q[1]].a + wc * m.Colours[q[2]].a + wd * m.Colours[q[3]].a)
                                   * SkyTextures.Glow((float)(wa * m.Us[q[0]] + wb * m.Us[q[1]] + wc * m.Us[q[2]] + wd * m.Us[q[3]]),
                                                      (float)(wa * m.Vs[q[0]] + wb * m.Vs[q[1]] + wc * m.Vs[q[2]] + wd * m.Vs[q[3]]));
                    Vec3d p = a * wa + b * wb + c * wc + d * wd, way = p.Normalized;
                    double along = Vec3d.Dot(way, centre), inside = radius * radius - (centre.Length * centre.Length - along * along);
                    all += light;
                    if (inside > 0 && p.Length > along - Math.Sqrt(inside)) hidden += light;
                }
        }
        return all > 0 ? hidden / all : 0;
    }

    // how bright a line, or anything else that is joined up, is at its brightest
    public static float Most(RecordingMesh m, List<int> run)
    {
        float most = 0;
        foreach (int i in run) most = Math.Max(most, Math.Max(m.Colours[i].a, m.Colours[i + 1].a));
        return most;
    }

    // Follows everything in a mesh from one picture to the next. What is too dark to be seen may be left out of either; all the rest has to be there
    // again, no farther off than "near", no more than "step" brighter or darker anywhere, and as broad as it was: what is as bright as can be no more
    // than "swell" of its breadth broader or narrower, what is darker by so much more. Says what is not, or nothing.
    public static string Blinks(RecordingMesh was, RecordingMesh now, double near, double step, double swell = 0.02) { return Follow(was, now, near, step, swell, null); }

    // Watches the lines of a mesh picture by picture, for any that gets broader or narrower for a single picture, or at once though it had kept its breadth
    // till then. The lines of two pictures are paired so that as little as possible has changed between them.
    public class Watch
    {
        const int Off = 6;                      // so many more lines may have come than gone
        readonly double near;                   // how far a line may get from one picture to the next
        RecordingMesh before, now;
        List<List<int>> last;
        int[] was = new int[0];                 // which of the lines before each of the last picture's was, or -1

        public Watch(double near) { this.near = near; }

        static double Change(RecordingMesh a, List<int> x, RecordingMesh b, List<int> y, double near)
        {
            if (x.Count != y.Count) return 1e9;
            double most = 0;
            for (int i = 0; i < x.Count; i++)
            {
                double one = a.Colours[x[i]].a, two = b.Colours[y[i]].a, light = Math.Max(one, two);
                if (light > 0.004) most = Math.Max(most, Math.Abs(one - two) + light * Math.Min(1, (Middle(a, x[i]) - Middle(b, y[i])).Length / near));
            }
            return most;
        }

        // the next picture; says how much the breadth of a line in the one before it stood out, as a share of it, times how bright the line is there
        public double Next(RecordingMesh after)
        {
            List<List<int>> lines = Of(after);
            int[] from = new int[lines.Count];
            for (int j = 0; j < from.Length; j++) from[j] = -1;
            double most = 0;
            if (last != null)
            {
                int n = last.Count, m = lines.Count;
                double[,] cost = new double[n + 1, m + 1];
                int[,] how = new int[n + 1, m + 1];
                for (int i = 0; i <= n; i++)
                    for (int j = 0; j <= m; j++)
                    {
                        cost[i, j] = i + j == 0 ? 0 : 1e18;
                        if (i + j == 0 || Math.Abs(i - j) > Off + Math.Abs(n - m)) continue;
                        double pair = i > 0 && j > 0 && cost[i - 1, j - 1] < 1e17 ? cost[i - 1, j - 1] + Change(now, last[i - 1], after, lines[j - 1], near) : 1e18;
                        double gone = i > 0 ? cost[i - 1, j] + Most(now, last[i - 1]) + 1e-6 : 1e18, come = j > 0 ? cost[i, j - 1] + Most(after, lines[j - 1]) + 1e-6 : 1e18;
                        cost[i, j] = Math.Min(pair, Math.Min(gone, come));
                        how[i, j] = pair <= gone && pair <= come ? 0 : gone <= come ? 1 : 2;
                    }
                for (int i = n, j = m; i > 0 || j > 0; )
                {
                    int step = i == 0 ? 2 : j == 0 ? 1 : how[i, j];
                    if (step == 0) from[j - 1] = i - 1;
                    if (step != 2) i--;
                    if (step != 1) j--;
                }
                for (int j = 0; j < m; j++)
                {
                    if (from[j] < 0 || was.Length <= from[j] || was[from[j]] < 0) continue;
                    List<int> x = older[was[from[j]]], y = last[from[j]], z = lines[j];
                    for (int i = 0; i < y.Count; i++)
                    {
                        double a = Half(before, x[i]), b = Half(now, y[i]), c = Half(after, z[i]), light = now.Colours[y[i]].a;
                        if ((b - a) * (c - b) < 0) most = Math.Max(most, light * Math.Min(Math.Abs(b - a), Math.Abs(c - b)) / Math.Max(a, b));
                        if (Math.Abs(c - b) > 6 * Math.Abs(b - a)) most = Math.Max(most, light * Math.Abs(c - b) / Math.Max(b, c));
                    }
                }
            }
            older = last;
            last = lines;
            was = from;
            before = now;
            now = after;
            return most;
        }

        List<List<int>> older;
    }

    static string Follow(RecordingMesh was, RecordingMesh now, double near, double step, double swell, List<List<int>[]> pairs)
    {
        Two two = new Two { Was = was, Now = now, Near = near, Step = step, Swell = swell, A = was.Ribbons(), B = now.Ribbons(), Pairs = new List<List<int>[]>(), Reached = -1 };
        two.Failed = new bool[two.A.Count + 1, two.B.Count + 1];
        if (!two.Pair(0, 0)) return two.Wrong;
        if (pairs != null) pairs.AddRange(two.Pairs.FindAll(p => IsLine(was, p[0][0])));
        return null;
    }

    // Two pictures' lines, paired up in the order they were drawn in.
    class Two
    {
        public RecordingMesh Was, Now;
        public double Near, Step, Swell;
        public List<List<int>> A, B;
        public List<List<int>[]> Pairs;
        public bool[,] Failed;
        public int Reached;
        public string Wrong;            // what is wrong at the farthest place it got to

        // From these on: is all of it in both? (Of two loops close together, one may look like the other: then the next ones show which it is.)
        public bool Pair(int i, int j)
        {
            if (i == A.Count && j == B.Count) return true;
            if (Failed[i, j]) return false;
            string wrong = i < A.Count && j < B.Count ? Changed(Was, A[i], Now, B[j], Near, Step, Swell) : "is not there in both";
            if (wrong == null)
            {
                Pairs.Add(new[] { A[i], B[j] });
                if (Pair(i + 1, j + 1)) return true;
                Pairs.RemoveAt(Pairs.Count - 1);
            }
            if (i < A.Count && Most(Was, A[i]) < Step && Pair(i + 1, j)) return true;
            if (j < B.Count && Most(Now, B[j]) < Step && Pair(i, j + 1)) return true;
            Failed[i, j] = true;
            if (wrong != null && i + j > Reached)
            {
                Reached = i + j;
                Wrong = "piece " + i + " of " + A.Count + " (" + (i < A.Count ? A[i].Count + " points, " + Most(Was, A[i]) + " bright" : "one more") + ") " + wrong;
            }
            return false;
        }
    }

    // Where a point of a piece is. A single dot or cloud is in its middle: nobody sees how a soft dot is turned, and one right over a pole is turned about fast.
    static Vec3d Place(RecordingMesh m, List<int> run, int i)
    {
        return run.Count == 2 && !IsLine(m, run[0]) ? (Middle(m, run[0]) + Middle(m, run[1])) * 0.5 : Middle(m, run[i]);
    }

    static string Changed(RecordingMesh was, List<int> a, RecordingMesh now, List<int> b, double near, double step, double swell)
    {
        if (a.Count != b.Count || IsLine(was, a[0]) != IsLine(now, b[0])) return "is another one";
        for (int i = 0; i < a.Count; i++)
        {
            float one = was.Colours[a[i]].a, two = now.Colours[b[i]].a;
            if (!(Math.Abs(one - two) < step)) return "steps by " + (two - one) + " at point " + i;
            double far = (Place(was, a, i) - Place(now, b, i)).Length;
            if (Math.Max(one, two) > 0.02f && !(far < near)) return "leaps by " + far / near + " of what it may at point " + i;
            double broad = Half(was, a[i]), next = Half(now, b[i]);
            if (Math.Max(one, two) * Math.Abs(broad - next) > swell * Math.Max(broad, next)) return "is " + next / broad + " as broad at once at point " + i + ", " + Math.Max(one, two) + " bright";
        }
        return null;
    }

    // How far the clots of light on the lines have run on between two pictures taken shortly after one another, in points of a line: more than 0 is from
    // its first point towards its last. from, to: the part of each line to look at; least: only lines of so many points.
    public static double Runs(RecordingMesh was, RecordingMesh now, double from = 0.05, double to = 0.95, int least = 0)
    {
        List<List<int>[]> pairs = new List<List<int>[]>();
        string wrong = Follow(was, now, double.MaxValue, 0.08, 0.08, pairs);
        Check.True(wrong == null && pairs.Count > 0, "the same lines in both: " + wrong);
        double up = 0, down = 0;
        foreach (List<int>[] line in pairs.FindAll(p => p[0].Count >= least))
            for (int i = Math.Max(1, (int)(from * line[0].Count)); i < Math.Min(line[0].Count - 1, to * line[0].Count); i++)
            {
                double slope = 0.5 * (was.Colours[line[0][i + 1]].a - was.Colours[line[0][i - 1]].a);
                up -= slope * (now.Colours[line[1][i]].a - was.Colours[line[0][i]].a);
                down += slope * slope;
            }
        return down > 0 ? up / down : 0;
    }
}
