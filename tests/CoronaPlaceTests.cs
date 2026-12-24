using System;
using System.Collections.Generic;
using PhoenixSky;

// Seen in game: with the camera going round a star its face turned under a corona that stood still on the screen, and its
// loops of gas slid along the edge with the camera. What stands on a star has a place on it, and goes round with it.
public static class CoronaPlaceTests
{
    const double Radius = 1e9, Far = 1e5;
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    static readonly string[] Looped = { "blue", "white", "yellow", "orange", "ember", "red", "supergiant" };

    // from the star towards the camera
    static readonly Vec3d[] Sides = { new Vec3d(0, 0, -1), new Vec3d(0.8, 0.2, -0.55).Normalized, new Vec3d(0.3, 0.9, 0.3).Normalized,
                                      new Vec3d(-0.9, -0.3, 0.3).Normalized };

    static RecordingMesh[] Draw(GlowStyle s, Vec3d side, double away, double seconds, bool skins)
    {
        Vec3d centre = side * (-away * Radius), right, up;
        SkyShapes.Facing(centre, out right, out up);
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyCorona.Draw(m[0], m[1], m[2], centre, right, up, Pole, Radius, s, Gold, seconds, 1f, skins);
        return m;
    }

    // the middle of each pair of points across a thread of gas, from the star's middle, in radii
    static List<Vec3d> Middles(RecordingMesh m, Vec3d side, double away)
    {
        List<Vec3d> all = new List<Vec3d>();
        for (int i = 0; i + 1 < m.Positions.Count; i += 2) all.Add(((m.Positions[i] + m.Positions[i + 1]) * 0.5 + side * (away * Radius)) * (1 / Radius));
        return all;
    }

    // the threads of the prominences seen from a side, each as the middles along it, moved by "to"
    static List<List<Vec3d>> Threads(GlowStyle s, Vec3d side, double seconds, Func<Vec3d, Vec3d> to)
    {
        RecordingMesh gas = Draw(s, side, 6, seconds, false)[2];
        List<Vec3d> at = Middles(gas, side, 6);
        List<List<Vec3d>> all = new List<List<Vec3d>>();
        foreach (List<int> r in GasLines.Of(gas)) all.Add(r.ConvertAll(i => to(at[i / 2])));
        return all;
    }

    // the share of the threads "now" that lie, all along, within "near" of one there was "before". Not all can: those that have
    // only just come into sight were not laid out before.
    static double Same(List<List<Vec3d>> before, List<List<Vec3d>> now, double near)
    {
        int same = 0;
        foreach (List<Vec3d> one in now)
            if (before.Exists(b => b.Count == one.Count && !one.Exists(p => (p - b[one.IndexOf(p)]).Length > near))) same++;
        return now.Count > 0 ? (double)same / now.Count : 0;
    }

    // about the star's axis, the way its face goes round
    static Vec3d WithTheFace(Vec3d v, double turns)
    {
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        double a = 2 * Math.PI * turns, x = Vec3d.Dot(v, east), z = Vec3d.Dot(v, front);
        return east * (x * Math.Cos(a) + z * Math.Sin(a)) + front * (z * Math.Cos(a) - x * Math.Sin(a)) + Pole * Vec3d.Dot(v, Pole);
    }

    public static void ProminencesStayWhereTheyStandWhenTheCameraMoves()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double same = 0;
            int steps = 0;
            for (double t = 31; t < 300; t += 47)
                foreach (Vec3d side in Sides)
                {
                    // the camera goes on by 5 degrees, once across and once up
                    Vec3d across = Vec3d.Cross(side, new Vec3d(0.2, 0.1, 1)).Normalized;
                    List<List<Vec3d>> first = Threads(s, side, t, p => p);
                    foreach (Vec3d way in new[] { across, Vec3d.Cross(side, across) })
                    {
                        same += Same(first, Threads(s, (side + way * 0.0875).Normalized, t, p => p), 1e-3);
                        steps++;
                    }
                }
            Check.True(same / steps > 0.7, kind + ": of the prominences " + (100 * same / steps).ToString("F0") + "% are where they were when the camera has gone on a little");
        }
    }

    public static void ProminencesGoRoundWithTheFace()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.SurfaceTurn = 0.25;                       // so fast that nothing else has the time to change
            double with = 0, left = 0;
            int steps = 0;
            for (double t = 31; t < 300; t += 47)
                foreach (Vec3d side in Sides)
                {
                    List<List<Vec3d>> after = Threads(s, side, t + 0.05, p => p);
                    with += Same(Threads(s, side, t, p => WithTheFace(p, 0.25 * 0.05)), after, 0.02);
                    left += Same(Threads(s, side, t, p => p), after, 0.02);
                    steps++;
                }
            Check.True(with / steps > 0.7, kind + ": the face has taken " + (100 * with / steps).ToString("F0") + "% of the prominences with it");
            Check.True(left / steps < 0.2, kind + ": " + (100 * left / steps).ToString("F0") + "% of them have stayed behind");
        }
    }

    // How far a profile round the edge has gone on, in steps, by where it fits best on what it was: on one side of the star, 60 degrees
    // either way of the step "middle".
    static int Moved(List<double[]> before, List<double[]> after, int middle)
    {
        int best = 0, n = SkyCorona.Around;
        double least = double.MaxValue;
        for (int k = -9; k <= 9; k++)
        {
            double off = 0;
            for (int i = 0; i < before.Count; i++)
                for (int a = middle - 16; a <= middle + 16; a++)
                {
                    double d = before[i][(a - k + 2 * n) % n] - after[i][(a + 2 * n) % n];
                    off += d * d;
                }
            if (off < least) { least = off; best = k; }
        }
        return best;
    }

    // One row of a drawing of so many rows for each step round, as how far out it lies compared with the whole of it
    static double[] Profile(RecordingMesh m, int start, int rows, int row, Vec3d side, double away)
    {
        double[] far = new double[SkyCorona.Around];
        double mean = 0;
        for (int a = 0; a < far.Length; a++)
        {
            far[a] = (m.Positions[start + a * rows + row] + side * (away * Radius)).Length;
            mean += far[a] / far.Length;
        }
        for (int a = 0; a < far.Length; a++) far[a] /= mean;
        return far;
    }

    // With star and camera both standing still, a tongue grows and sinks and gives way to another where it is. Time added to one of the
    // directions on the star made all of them creep towards its south, on most stars faster than the face turns.
    public static void TheCoronaChangesWhereItIsAndDoesNotCreep()
    {
        const double Later = 4;
        foreach (string kind in new[] { "blue", "yellow", "orange", "supergiant", "wolf", "magnetar", "variable", "carbon" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.SurfaceTurn = s.Twist = s.Breathe = 0;
            foreach (bool shell in s.Shells > 0 && s.Surface != SkySurface.None ? new[] { false, true } : new[] { false })
            {
                List<double[]> before = new List<double[]>(), after = new List<double[]>();
                double change = 0;
                for (double t = 5; t < 400; t += 23.7)
                    foreach (Vec3d side in Sides)
                    {
                        RecordingMesh a = Draw(s, side, Far, t, !shell)[shell ? 1 : 0], b = Draw(s, side, Far, t + Later, !shell)[shell ? 1 : 0];
                        int rows = shell ? 5 : a.Positions.Count / (SkyCorona.Around + 1), ring = rows * (SkyCorona.Around + 1);
                        if (a.Positions.Count != b.Positions.Count) continue;         // a shell has come or gone
                        for (int start = 0; start < a.Positions.Count; start += ring)
                        {
                            before.Add(Profile(a, start, rows, shell ? 2 : rows - 1, side, Far));
                            after.Add(Profile(b, start, rows, shell ? 2 : rows - 1, side, Far));
                            for (int i = 0; i < SkyCorona.Around; i++) change = Math.Max(change, Math.Abs(before[before.Count - 1][i] - after[after.Count - 1][i]));
                        }
                    }
                string what = kind + (shell ? ": a shell" : ": the corona");
                Check.True(before.Count > 20 && change > 0.02, what + " changes at all, by " + change);
                foreach (int middle in new[] { 0, SkyCorona.Around / 2 })
                {
                    int moved = Moved(before, after, middle);
                    Check.True(moved == 0, what + " has crept on by " + 360.0 / SkyCorona.Around * moved + " degrees in " + Later + " seconds, on the side at " + middle);
                }
            }
        }
    }

    // They stand in space now, not in the plane through the star's middle: one can come between the star and a craft close to it.
    public static void AProminenceCloseByDoesNotFillTheView()
    {
        foreach (string kind in Looped)
            foreach (double away in new[] { 1.15, 1.3, 1.6, 2.0 })
            {
                GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
                double widest = 0;
                for (double t = 3; t < 200; t += 11.3)
                    foreach (Vec3d side in Sides)
                    {
                        RecordingMesh gas = Draw(s, side, away, t, false)[2];
                        for (int i = 0; i + 1 < gas.Positions.Count; i += 2)
                        {
                            double near = ((gas.Positions[i] + gas.Positions[i + 1]) * 0.5).Length;
                            if (gas.Colours[i].a < 0.01f) continue;
                            widest = Math.Max(widest, (gas.Positions[i + 1] - gas.Positions[i]).Length / near);
                            Check.True(near > 0.2 * Radius, kind + ": gas " + near / Radius + " radii from the camera is lit");
                        }
                    }
                Check.True(widest < 0.165, kind + ": from " + away + " radii one thread of gas is " + (widest * 180 / Math.PI).ToString("F0") + " degrees wide");
            }
    }

    // Two in three of them stand over the face or behind the star at a time. Worked out all the same, they took more time than
    // all the others of the frame.
    public static void AProminenceOutOfSightCostsNothing()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            int threads = 0, dark = 0;
            for (double t = 3; t < 200; t += 11.3)
                foreach (Vec3d side in Sides)
                {
                    RecordingMesh gas = Draw(s, side, 6, t, false)[2];
                    foreach (List<int> r in GasLines.Of(gas))
                    {
                        threads++;
                        if (!r.Exists(i => gas.Colours[i].a > 1.0 / 255)) dark++;
                    }
                }
            Check.True(threads > 0 && dark < 0.25 * threads, kind + ": " + dark + " of " + threads + " threads of gas are drawn where none of them can be seen");
        }
    }

    // over the face they are bright scratches; and behind the star they cannot be seen
    public static void ProminencesShowAtTheEdgeAndNotOverTheFace()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double seen = 0, over = 0;
            for (double t = 3; t < 200; t += 11.3)
                foreach (Vec3d side in Sides)
                {
                    RecordingMesh gas = Draw(s, side, 6, t, false)[2];
                    Vec3d centre = side * (-6 * Radius);
                    for (int i = 0; i + 1 < gas.Positions.Count; i += 2)
                    {
                        Vec3d at = (gas.Positions[i] + gas.Positions[i + 1]) * 0.5;
                        double aside = Vec3d.Cross(centre, at).Length / at.Length / Radius, light = gas.Colours[i].a * (gas.Positions[i + 1] - gas.Positions[i]).Length;
                        if (aside < 0.95) over += light;
                        else if (aside > 1.02) seen += light;
                    }
                }
            Check.True(seen > 0.5 * Radius, kind + " shows prominences round its edge, " + seen / Radius);
            Check.True(over < 0.005 * seen, kind + ": " + 100 * over / seen + "% as much of their light lies over the face");
        }
    }

    // None of them is so bright anywhere that it burns out to white, a wall seen from its end no more than the others: there all its threads lie
    // one behind the other.
    public static void NoProminenceBurnsOutToWhite()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double sum = 0;
            int pictures = 0;
            for (double t = 3; t < 300; t += 11.9)
                foreach (Vec3d side in Sides)
                {
                    RecordingMesh gas = Draw(s, side, 6, t, false)[2];
                    double most = 0;
                    foreach (List<int> r in GasLines.Of(gas))
                        foreach (int i in r)
                            if (gas.Colours[i].a > 0.15f) most = Math.Max(most, gas.Light(GasLines.Middle(gas, i).Normalized, double.MaxValue, SkyTextures.Glow));
                    Check.True(most < 2.6, kind + ": a prominence is " + most + " times as bright as white, at " + t);
                    sum += most;
                    pictures++;
                }
            Check.True(sum / pictures > 0.5 && sum / pictures < 1.6, kind + ": the brightest place in its prominences is " + sum / pictures + " times as bright as white, on the whole");
        }
    }

    // A wall is dimmed only as it turns its end to us: from its side it has all its light.
    public static void AWallSeenFromItsSideKeepsItsLight()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            float most = 0;
            for (double t = 3; t < 300; t += 11.9)
                foreach (Vec3d side in Sides)
                {
                    RecordingMesh gas = Draw(s, side, 6, t, false)[2];
                    foreach (List<int> r in GasLines.Of(gas))
                        if (r.Count == 9) most = Math.Max(most, GasLines.Most(gas, r));
                }
            Check.True(most > 0.3f, kind + "'s walls never show more than " + most);
        }
    }

    // One rises from nothing, sinks to nothing, and goes behind the star or before its face bit by bit. Left out while there was still
    // something of it to be seen, it would pop up and vanish.
    public static void NoProminencePopsUpOrVanishes()
    {
        foreach (string kind in new[] { "orange", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            double before = -1, worst = 0, all = 0;
            int frames = 0;
            RecordingMesh was = null;
            for (double t = 3; t < 63; t += 0.02)
            {
                RecordingMesh gas = Draw(s, Sides[1], 6, t, false)[2];
                string wrong = was == null ? null : GasLines.Blinks(was, gas, 0.02 * Radius, 0.012);
                Check.True(wrong == null, kind + "'s prominences at " + t + ": " + wrong);
                was = gas;
                double light = 0;
                for (int i = 0; i + 1 < gas.Positions.Count; i += 2) light += gas.Colours[i].a * (gas.Positions[i + 1] - gas.Positions[i]).Length;
                if (before >= 0) worst = Math.Max(worst, Math.Abs(light - before));
                before = light;
                all += light;
                frames++;
            }
            Check.True(worst < 0.03 * all / frames, kind + ": their light jumps by " + (100 * worst * frames / all).ToString("F1") + "% from one picture to the next");
        }
    }

    // they stand all over the star, but at its edge there are as many at a time as it is meant to show
    public static void AsManyProminencesStandAtTheEdgeAsTheStarIsMeantToShow()
    {
        foreach (string kind in Looped)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            int views = 0, standing = 0;
            for (double t = 3; t < 300; t += 17.9)
                foreach (Vec3d side in Sides)
                {
                    RecordingMesh gas = Draw(s, side, 6, t, false)[2];
                    List<Vec3d> at = Middles(gas, side, 6);
                    List<List<Vec3d>> standings = new List<List<Vec3d>>();          // its threads that stand close together are one prominence
                    foreach (List<int> r in GasLines.Of(gas))
                    {
                        int top = r[0];
                        double bright = 0;
                        foreach (int i in r)
                        {
                            Vec3d p = at[i / 2];
                            if (p.Length > at[top / 2].Length) top = i;
                            if ((p - side * Vec3d.Dot(p, side)).Length > 1 + s.Flat) bright = Math.Max(bright, gas.Colours[i].a);
                        }
                        if (bright < 0.03) continue;
                        List<Vec3d> one = new List<Vec3d> { at[top / 2].Normalized };
                        foreach (List<Vec3d> near in standings.FindAll(q => q.Exists(a => (a - one[0]).Length < 0.22)))
                        {
                            one.AddRange(near);
                            standings.Remove(near);
                        }
                        standings.Add(one);
                    }
                    views++;
                    standing += standings.Count;
                }
            double each = (double)standing / views;
            Check.True(each > 0.6 * s.Loops && each < 1.5 * s.Loops, kind + " shows " + each.ToString("F1") + " at a time, meant to be " + s.Loops);
        }
    }

    // how far out the drawing goes in a direction from the star's middle, in radii: rows points for each step round
    static double Out(RecordingMesh m, int start, int rows, int row, Vec3d side, double away, Vec3d way)
    {
        double best = -2, value = 0;
        for (int a = 0; a < SkyCorona.Around; a++)
        {
            Vec3d one = m.Positions[start + a * rows + row] + side * (away * Radius), two = m.Positions[start + (a + 1) * rows + row] + side * (away * Radius);
            for (int k = 0; k < 8; k++)
            {
                Vec3d p = one * (1 - k / 8.0) + two * (k / 8.0);
                double near = Vec3d.Dot(p.Normalized, way);
                if (near > best) { best = near; value = p.Length / Radius; }
            }
        }
        return value;
    }

    // Two cameras on different sides of a star see two different edges of it, which cross at two places. There the corona
    // of the one is the corona of the other.
    public static void ATongueOfTheCoronaIsTheSameOneFromAnotherSide()
    {
        foreach (string kind in new[] { "hot", "blue", "yellow", "orange", "red", "magnetar" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.Twist = s.Breathe = 0;
            double least = double.MaxValue, most = 0;
            for (double t = 5; t < 100; t += 23)
            {
                RecordingMesh first = Draw(s, Sides[0], Far, t, true)[0];
                int rows = first.Positions.Count / (SkyCorona.Around + 1);
                for (int k = 1; k < Sides.Length; k++)
                {
                    RecordingMesh second = Draw(s, Sides[k], Far, t, true)[0];
                    Vec3d shared = Vec3d.Cross(Sides[0], Sides[k]).Normalized;
                    foreach (int way in new[] { 1, -1 })
                    {
                        double one = Out(first, 0, rows, rows - 1, Sides[0], Far, shared * way), two = Out(second, 0, rows, rows - 1, Sides[k], Far, shared * way);
                        Check.True(Math.Abs(one - two) < 0.04 * (s.Reach - 1), kind + ": one tongue reaches " + one + " radii from here and " + two + " from there");
                        least = Math.Min(least, one);
                        most = Math.Max(most, one);
                    }
                }
            }
            Check.True(most - least > 0.12 * (s.Reach - 1), kind + " has long tongues and short ones, " + least + " to " + most);
        }
    }

    public static void AShellOfGasIsTheSameOneFromAnotherSide()
    {
        foreach (string kind in new[] { "variable", "ember", "carbon" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            int compared = 0;
            for (double t = 5; t < 100; t += 23)
            {
                RecordingMesh first = Draw(s, Sides[0], Far, t, false)[1];
                const int rows = 5;
                int ring = (SkyCorona.Around + 1) * rows;
                for (int k = 1; k < Sides.Length; k++)
                {
                    RecordingMesh second = Draw(s, Sides[k], Far, t, false)[1];
                    Vec3d shared = Vec3d.Cross(Sides[0], Sides[k]).Normalized;
                    Check.True(first.Positions.Count == second.Positions.Count, kind + " has the same shells from both sides");
                    for (int start = 0; start < first.Positions.Count; start += ring)
                    {
                        double one = Out(first, start, rows, 2, Sides[0], Far, shared), two = Out(second, start, rows, 2, Sides[k], Far, shared);
                        Check.True(Math.Abs(one - two) < 0.02 * one, kind + ": one shell stands at " + one + " radii from here and at " + two + " from there");
                        compared++;
                    }
                }
            }
            Check.True(compared > 5, kind + " throws off shells");
        }
    }

    // the plugin's own way of saying where on a star something is, against that of the faces and spots
    public static void APlaceOnTheStarStaysTheSamePlaceAsItTurns()
    {
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        foreach (string kind in new[] { "yellow", "dwarf", "magnetar" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            foreach (double latitude in new[] { -1.2, 0.0, 0.7 })
                foreach (double longitude in new[] { 0.3, 2.0, 5.0 })
                {
                    Vec3d at = new SkyCorona.Ground(Pole, s, 0).Place(SkySurface.Direction(Pole, east, front, latitude, longitude));
                    foreach (double t in new[] { 3.0, 77.0, 4000.0 })
                    {
                        SkyCorona.Ground ground = new SkyCorona.Ground(Pole, s, t);
                        Vec3d now = SkySurface.Direction(Pole, east, front, latitude, longitude + 2 * Math.PI * (t * s.SurfaceTurn % 1.0));
                        Check.True((ground.Place(now) - at).Length < 1e-9, kind + ": the place has moved on the star");
                        Check.True((ground.Direction(latitude, longitude) - now).Length < 1e-9, kind + ": and it lies in another direction");
                    }
                }
        }
    }

    public static void TheNoiseOnABallHasNoSeamAndUsesItsWholeRange()
    {
        double low = 1, high = 0, leap = 0;
        for (int i = 0; i < 4000; i++)
        {
            double latitude = Math.Asin(2 * SkyNoise.Hash(i, 1) - 1), longitude = 2 * Math.PI * SkyNoise.Hash(i, 2), c = Math.Cos(latitude);
            Vec3d on = new Vec3d(c * Math.Cos(longitude), Math.Sin(latitude), c * Math.Sin(longitude));
            Vec3d beside = (on + new Vec3d(SkyNoise.Hash(i, 3) - 0.5, SkyNoise.Hash(i, 4) - 0.5, SkyNoise.Hash(i, 5) - 0.5) * 0.002).Normalized;
            double v = SkyNoise.Ball(on, 9, 12.3, 0.7, 2);
            low = Math.Min(low, v);
            high = Math.Max(high, v);
            leap = Math.Max(leap, Math.Abs(v - SkyNoise.Ball(beside, 9, 12.3, 0.7, 2)));
        }
        Check.True(low >= 0 && high <= 1 && low < 0.25 && high > 0.75, "from " + low + " to " + high);
        Check.True(leap < 0.02, "a step of " + leap + " between two places side by side");
    }

    // Halfway from one pattern to the next, two bright places over each other come to 1.2, and two dark ones to -0.2: past both ends of the
    // colours and the reach that are taken from it.
    public static void MeltingPatternsStayBetweenDarkAndBright()
    {
        Random random = new Random(3);
        double least = 9, most = -9;
        for (int i = 0; i < 60000; i++)
        {
            Vec3d on = new Vec3d(random.NextDouble() - 0.5, random.NextDouble() - 0.5, random.NextDouble() - 0.5).Normalized;
            double v = SkyNoise.Ball(on, 1 + 20 * random.NextDouble(), 60 * random.NextDouble(), random.Next(0, 500) + 0.5, 1);
            least = Math.Min(least, v);
            most = Math.Max(most, v);
        }
        Check.True(least >= 0 && most <= 1, "they go from " + least + " to " + most);
        Check.True(least < 0.02 && most > 0.98, "nothing came near to either end, so this shows nothing: " + least + " to " + most);
    }

    // The magnetar's ball is another mod's to draw, or too small to have a face: its light alone comes from the star shader.
    public static void TheMagnetarsCoronaComesFromTheShaderWithoutAFace()
    {
        StarUniforms u = new StarUniforms();
        GlowStyle s = GlowStyles.For("magnetar", "PHA_P1");
        Vec3d north = new Vec3d(0, 1, 0), centre = new Vec3d(0, 0, 20 * Radius);
        Check.True(StarImpostor.Fill(u, centre, north, Pole, Radius, s, Gold, 12, 0f, 0.8f), "its light alone");
        Check.Near(u.Face[3], 0, 1e-9);
        Check.Near(u.Corona[3], 0.8, 1e-6);
        Check.True(s.Heat > 0.475, "it is white-hot: a cool star's red fringe is not for it");
        Check.True(!StarImpostor.Fill(u, centre, north, Pole, Radius, s, Gold, 12, 1f, 0.8f), "but no face, which it has not");
        Check.True(!StarImpostor.Fill(u, centre, north, Pole, Radius, s, Gold, 12, 0f, 0f), "and nothing at all when nothing shows");
    }
}
