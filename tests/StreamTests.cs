using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using PhoenixSky;

// The gas a star loses to the hole it goes round. It was drawn as a tangle once: corners all round the ring, boxes and a bright
// bow tie where it ran at the camera, a ball of light on the bend, and a white knot at the hole.
public static class StreamTests
{
    static readonly Rgba Blue = new Rgba(0.62f, 0.76f, 1f, 1f);
    const double Apart = 2e9, StarRadius = 2.78e8;
    static readonly double Ring = Apart * Math.Sqrt(0.17 * 0.17 + 0.16 * 0.16);       // how far from the hole the gas joins the ring round it
    static readonly Vec3d ToStar = new Vec3d(1, 0, 0), Ahead = new Vec3d(0, 0, 1), Up = new Vec3d(0, 1, 0);      // the pair's orbit is the x-z plane

    // one look at the pair: how far the camera is from the hole (metres), from which side and how high above the orbit (degrees)
    class Look
    {
        public RecordingMesh Gas = new RecordingMesh(), Sheet = new RecordingMesh(), Glows = new RecordingMesh();
        public Vec3d Hole, Star;
        public string Name;
        public RecordingMesh[] All { get { return new[] { Gas, Sheet, Glows }; } }
        // What is seen in a direction (red, green and blue), as the game paints it: the disk and the falling gas hide what is behind them by as
        // much as they show of themselves, the streaks on the disk are light. under: what is there without the stream; of what is nearer than "before",
        // in lengths of "way"
        public double[] Seen(Vec3d way, Rgba under, double before = 1e30)
        {
            double[] seen = { under.r, under.g, under.b };
            Glows.Paint(seen, way, before, SkyTextures.Glow, true);
            Sheet.Paint(seen, way, before, SkyTextures.Wisp, false);
            Gas.Paint(seen, way, before, Fibre, true);
            return seen;
        }
        // how bright that is before a black sky: 1 is white, and a screen shows no more
        public double Bright(Vec3d way) { return Seen(way, Black).Average(c => Math.Min(1, c)); }
        // how much of what is behind it is seen through it
        public double Through(Vec3d way) { return Seen(way, White)[0] - Seen(way, Black)[0]; }
        // a place in the plane of the disk: how far from the hole, in distances of the ring, and which way round
        public Vec3d On(double x, double degrees)
        {
            return Hole + (ToStar * Math.Cos(degrees * Math.PI / 180) + Ahead * Math.Sin(degrees * Math.PI / 180)) * (x * Ring);
        }
        static float Fibre(float u, float v) { return SkyTextures.Fibre(u - (float)Math.Floor(u), v); }
    }
    static readonly Rgba Black = new Rgba(0f, 0f, 0f, 1f), White = new Rgba(1f, 1f, 1f, 1f);

    static Vec3d Eye(double away, double side, double high)
    {
        double s = side * Math.PI / 180, h = high * Math.PI / 180;
        return new Vec3d(Math.Sin(s) * Math.Cos(h), Math.Sin(h), Math.Cos(s) * Math.Cos(h)) * away;
    }

    static Look From(double away, double side, double high, double seconds = 60, float strength = 1f)
    {
        return From(Eye(away, side, high), "from " + away.ToString("E1") + " m, side " + side + ", height " + high, seconds, strength);
    }

    // eye: where the camera is, from the hole
    static Look From(Vec3d eye, string name, double seconds = 60, float strength = 1f)
    {
        Look l = new Look { Name = name, Hole = eye * -1, Star = eye * -1 + ToStar * Apart };
        SkyStream.Draw(l.Gas, l.Sheet, l.Glows, l.Star, l.Hole, StarRadius, Ahead, Blue, seconds, strength);
        return l;
    }

    static readonly double[][] Sides =
    {
        new[] { 1.2e9, 20, 12 }, new[] { 1.2e9, 60, 50 }, new[] { 1.0e9, 200, 20 }, new[] { 0.35e9, 30, 25 }, new[] { 3e9, 140, 5 }, new[] { 1.2e9, 75, 4.0 },
        new[] { 0.1e9, 40, 20 }, new[] { 1.5e9, 300, -35 }, new[] { 6e9, 10, 80 }
    };

    static Vec3d Middle(RecordingMesh m, int first) { return (m.Positions[first] + m.Positions[first + 1]) * 0.5; }

    // every line of joined pieces, one for each strip where a sheet is several wide
    static List<List<int>> Lines(RecordingMesh m)
    {
        List<List<int>> all = new List<List<int>>();
        Dictionary<int, List<int>> open = new Dictionary<int, List<int>>();
        foreach (int[] q in m.Quads)
        {
            List<int> line;
            if (!open.TryGetValue(q[0], out line)) all.Add(line = new List<int> { q[0] });
            open.Remove(q[0]);
            line.Add(q[2]);
            open[q[2]] = line;
        }
        return all;
    }
    static double Degrees(Vec3d a, Vec3d b) { return RecordingMesh.Angle(a, b) * 180 / Math.PI; }
    static double Mod(double v) { return v - Math.Round(v); }

    public static void TheGasLeavesTheStarAndWindsInRoundTheHole()
    {
        foreach (double[] s in Sides)
        {
            Look l = From(s[0], s[1], s[2]);
            double nearStar = 1e30, nearHole = 1e30, ahead = 0, falling = 0;
            foreach (RecordingMesh m in l.All)
            {
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    Vec3d p = m.Positions[i];
                    Rgba c = m.Colours[i];
                    Check.True(!p.IsBad && !float.IsNaN(m.Us[i] + m.Vs[i]) && c.a >= 0 && c.a <= 1 && c.r >= 0 && c.g >= 0 && c.b >= 0 && !float.IsNaN(c.r + c.g + c.b), l.Name + ": point " + i);
                    if (!(c.a > 0.01f)) continue;
                    nearStar = Math.Min(nearStar, (p - l.Star).Length);
                    nearHole = Math.Min(nearHole, (p - l.Hole).Length);
                    Check.True((p - l.Hole).Length < 1.3 * Apart, l.Name + ": a stray point");
                    if (m != l.Gas || (p - l.Hole).Length < 1.02 * Ring || (p - l.Hole).Length > 1.6 * Ring) continue;
                    ahead += Vec3d.Dot(p - l.Hole, Ahead);
                    falling++;
                }
                foreach (int[] q in m.Quads) foreach (int i in q) Check.True(i >= 0 && i < m.Positions.Count, l.Name + ": index " + i);
            }
            Check.True(nearStar < 1.25 * StarRadius && nearHole < 0.12 * Ring, l.Name + ": from " + nearStar + " to " + nearHole);
            // (the disk reaches as far to the one side as to the other: only what is still falling tells)
            Check.True(falling > 10 && ahead > 0.25 * Ring * falling, l.Name + ": it bends the way the pair turns: " + (ahead / falling / Ring).ToString("F2") + " of the ring, by " + falling + " points");
            double turned = 0;
            List<int> arm = Lines(l.Sheet)[0];
            for (int i = 1; i < arm.Count; i++)
            {
                Vec3d from = l.Sheet.Positions[arm[i - 1]] - l.Hole, to = l.Sheet.Positions[arm[i]] - l.Hole;
                turned += RecordingMesh.Angle(from, to) * Math.Sign(Vec3d.Dot(Vec3d.Cross(from, to), Vec3d.Cross(ToStar, Ahead)));
            }
            Check.True(turned > 4 * Math.PI, l.Name + ": it winds in the way the star goes round: by " + (turned / (2 * Math.PI)).ToString("F2") + " turns");
        }
    }

    public static void NothingIsDrawnWhereThereIsNoStream()
    {
        RecordingMesh m = new RecordingMesh();
        Vec3d at = new Vec3d(1e9, 0, 8e9);
        SkyStream.Draw(m, m, m, at, at, 1e8, new Vec3d(), Blue, 0, 1f);                                             // on top of one another
        SkyStream.Draw(m, m, m, at, at + ToStar * 5e7, 1e8, Ahead, Blue, 0, 1f);                                    // the partner inside the star
        SkyStream.Draw(m, m, m, at, at + ToStar * 1e9, 1e8, Ahead, Blue, 0, 0f);                                    // too faint to be seen
        Check.True(m.Positions.Count == 0, "drew something");
        SkyStream.Draw(m, m, m, at, at + ToStar * 1e9, 1e8, ToStar, Blue, 0, 1f);                                   // falling straight at each other
        Check.True(m.Positions.Count > 0 && m.Positions.All(p => !p.IsBad), "a pair that does not turn");
    }

    // It is one curve from the star to the hole. A piece to every sixteen degrees showed as a ring of twenty-three corners, and where
    // the fall met the ring there was a kink.
    public static void TheGasBendsWithoutCorners()
    {
        foreach (double[] s in Sides)
        {
            Look l = From(s[0], s[1], s[2]);
            foreach (RecordingMesh m in l.All)
            {
                int bends = 0;
                foreach (List<int> r in Lines(m))
                    for (int i = 1; i + 1 < r.Count; i++)
                    {
                        if (!(m.Colours[r[i]].a + m.Colours[r[i] + 1].a > 0.02f)) continue;
                        double turn = Degrees(Middle(m, r[i]) - Middle(m, r[i - 1]), Middle(m, r[i + 1]) - Middle(m, r[i]));
                        Check.True(turn < 11, l.Name + ": a corner of " + turn.ToString("F1") + " degrees, " + (Middle(m, r[i]) - l.Hole).Length.ToString("E1") + " m from the hole");
                        bends++;
                    }
                Check.True(bends > 40, l.Name + ": only " + bends + " bends to look at");
            }
        }
    }

    // Each band has its place in space. Set out side by side across the screen they all changed sides at once where the gas ran at
    // the camera, and crossed in one bright point.
    public static void TheCameraDoesNotMoveTheGas()
    {
        Look one = From(1.2e9, 20, 0);
        foreach (double[] s in Sides)
        {
            // seen from above it is without the strands that stand for the disk from its edge: they come last
            Look l = From(s[0], s[1], s[2]);
            Check.True(l.Gas.Positions.Count > 300 && l.Gas.Positions.Count <= one.Gas.Positions.Count, l.Name + ": as many points, " + l.Gas.Positions.Count + " and " + one.Gas.Positions.Count);
            for (int i = 0; i + 1 < l.Gas.Positions.Count; i += 2)
            {
                double moved = (Middle(l.Gas, i) - l.Hole - (Middle(one.Gas, i) - one.Hole)).Length;
                Check.True(moved < 1e-4 * Ring, l.Name + ": point " + i + " has moved by " + moved.ToString("E1") + " m");
            }
        }
    }

    // As bands beside one another it was a flat ribbon: the falling gas is a rope of them, wound round its middle.
    public static void TheFallingGasIsARopeOfBands()
    {
        Look l = From(1.2e9, 20, 12);
        List<List<int>> bands = l.Gas.Ribbons();
        int winding = 0, falling = 0;
        for (int b = 1; b < bands.Count; b++)
        {
            double turned = 0, was = 0;
            int points = 0;
            for (int i = 1; i + 1 < Math.Min(bands[0].Count, bands[b].Count); i++)
            {
                Vec3d middle = Middle(l.Gas, bands[0][i]);
                if ((middle - l.Hole).Length < 1.02 * Ring) break;                                                  // where it joins the ring it is laid flat
                Vec3d along = (Middle(l.Gas, bands[0][i + 1]) - Middle(l.Gas, bands[0][i - 1])).Normalized, off = Middle(l.Gas, bands[b][i]) - middle;
                double angle = Math.Atan2(Vec3d.Dot(off, Up), Vec3d.Dot(off, Vec3d.Cross(Up, along)));
                if (points++ > 0) turned += Mod((angle - was) / (2 * Math.PI));
                was = angle;
            }
            if (points > 8) falling++;
            if (Math.Abs(turned) > 0.5) winding++;
        }
        Check.True(falling >= 3, "bands: " + falling);
        Check.True(winding >= 3, winding + " of them wind round the first");
        // the two thin strands stand for the disk where that is seen from its edge; on its face they were two wires
        Check.True(bands.Count == 4 && From(1.2e9, 20, 0).Gas.Ribbons().Count == 6, "bands from above: " + bands.Count + ", and from the edge: " + From(1.2e9, 20, 0).Gas.Ribbons().Count);
    }

    // Spread by chance, its bands all crossed in one place now and then, and it had a neck there.
    public static void TheFallingRopeHasNoNeck()
    {
        foreach (double[] s in new[] { new[] { 1.2e9, 34.0, 52 }, new[] { 1.2e9, 20, 12 }, new[] { 2.5e9, 0, 80 } })
            foreach (double seconds in new[] { 0.0, 7, 19, 33, 60, 1234.5 })
            {
                Look l = From(s[0], s[1], s[2], seconds);
                List<List<int>> bands = l.Gas.Ribbons();
                List<double> broad = new List<double>();
                for (int i = 1; i + 1 < bands[0].Count; i++)
                {
                    Vec3d middle = Middle(l.Gas, bands[0][i]);
                    if ((middle - l.Star).Length < 1.3 * StarRadius) continue;
                    if ((middle - l.Hole).Length < 1.02 * Ring) break;
                    // how broad it is here as it is seen, from the middle of the outermost band on one side to that on the other
                    Vec3d across = Vec3d.Cross(Middle(l.Gas, bands[0][i + 1]) - Middle(l.Gas, bands[0][i - 1]), middle).Normalized;
                    double least = 1e30, most = -1e30;
                    foreach (List<int> b in bands)
                    {
                        double at = Vec3d.Dot(Middle(l.Gas, b[i]) - middle, across);
                        least = Math.Min(least, at);
                        most = Math.Max(most, at);
                    }
                    broad.Add(most - least);
                }
                Check.True(broad.Count > 8, "points: " + broad.Count);
                for (int i = 2; i + 2 < broad.Count; i++)
                {
                    double sides = Math.Min(broad.Take(i).Max(), broad.Skip(i + 1).Max());
                    Check.True(broad[i] > 0.62 * sides, l.Name + " at " + seconds + ": a neck of " + (broad[i] / sides).ToString("F2") + " at " + i);
                }
            }
    }

    // The rope's soft glow is painted as with a round brush. A line that is to have so much light has it all the way (soft as the dots are, a little less where it
    // is strong or turns sharply), and no dots are seen in it: straight or bent, short or longer than one can see at once, from the side or nearly from its end.
    // It begins softly, and beside it there is nothing.
    public static void TheBrushPaintsAnEvenLine()
    {
        Dictionary<string, Func<double, Vec3d>> lines = new Dictionary<string, Func<double, Vec3d>>
        {
            { "straight", q => new Vec3d((q - 0.5) * 8, 0, 20) },
            { "long and near", q => new Vec3d((q - 0.5) * 60, 3, 9) },
            { "running away", q => new Vec3d((q - 0.5) * 5, -1, 8 + 30 * q) },
            { "half round", q => new Vec3d(5 * Math.Cos(Math.PI * q), 5 * Math.Sin(Math.PI * q), 25) },
            { "a hairpin", q => new Vec3d(8 * Math.Cos(2 * Math.PI * (q - 0.5)), 0.6 * Math.Sin(2 * Math.PI * (q - 0.5)), 30 + 9 * q) },
            { "right past the camera", q => new Vec3d((q - 0.5) * 60, 0.3, 0.4) },         // from one point to the next it is seen on the other side: the dots drew apart there, into beads
        };
        foreach (KeyValuePair<string, Func<double, Vec3d>> line in lines)
            foreach (int points in new[] { 24, 56 })
                foreach (double strong in new[] { 0.3, 0.6, 0.9 })
                {
                    string name = line.Key + " by " + points + " points, " + strong;
                    Func<double, double> half = q => Math.Min(0.4, 0.05 * line.Value(q).Length) * (1 - 0.3 * q);
                    for (int i = 0; i < points; i++)
                    {
                        double q = (double)i / (points - 1);
                        SkyWind.Put(i, line.Value(q) * 1e8, half(q) * 1e8, new Rgba(1f, 1f, 1f, (float)strong), 0f);
                    }
                    RecordingMesh m = new RecordingMesh();
                    SkyWind.Stroke(m, points);
                    Check.True(m.Quads.Count == 96 && m.Positions.All(p => !p.IsBad), name + ": dots: " + m.Quads.Count);
                    double gone = 0, last = -1, most = 0, before = -1;
                    for (int i = 1; i < 400; i++)
                    {
                        Vec3d at = line.Value(i / 400.0), back = line.Value((i - 1) / 400.0);
                        gone += RecordingMesh.Angle(at, back) * at.Length / half(i / 400.0);
                        double left = 0;
                        for (int j = i + 1; j <= 400 && left < 2.5; j++) left += RecordingMesh.Angle(line.Value(j / 400.0), line.Value((j - 1) / 400.0)) * at.Length / half(i / 400.0);
                        if (gone < 6 || left < 2.5) continue;                     // set down softly, and lifted again
                        double[] seen = { 0, 0, 0 };
                        m.Paint(seen, at + Vec3d.Cross(at - back, at).Normalized * (0.03 * half(i / 400.0)), double.MaxValue, SkyTextures.Glow, true);
                        Check.True(seen[0] > (line.Key == "a hairpin" ? 0.82 : 0.9) * strong && seen[0] < (line.Key == "a hairpin" ? 1.4 : 1.03) * strong, name + ": " + seen[0].ToString("F3") + " of light at " + i + " of 400");
                        if (last >= 0 && before >= 0) most = Math.Max(most, Math.Abs(last - 0.5 * (before + seen[0])));
                        before = last;
                        last = seen[0];
                        if (line.Key == "a hairpin" || line.Key == "half round") continue;
                        double[] beside = { 0, 0, 0 };
                        m.Paint(beside, at + Vec3d.Cross(at - back, at).Normalized * (1.1 * half(i / 400.0)), double.MaxValue, SkyTextures.Glow, true);
                        Check.True(beside[0] < 0.01, name + ": " + beside[0].ToString("F3") + " of light beside it at " + i);
                    }
                    Check.True(last >= 0 && most < 0.03, name + ": it wavers by " + most.ToString("F3"));
                    double[] first = { 0, 0, 0 };
                    m.Paint(first, line.Value(0), double.MaxValue, SkyTextures.Glow, true);
                    Check.True(first[0] < 0.3 * strong, name + ": it begins with " + first[0].ToString("F3") + " of light");
                }
    }

    // Where the gas runs at the camera no band can be laid, and there they all went out: the rope was gone just before the disk, or had a hole in it. It keeps
    // its light all the way, from wherever one looks, along it too.
    public static void TheRopeKeepsItsLightAllTheWay()
    {
        Look any = From(1.2e9, 20, 12);
        List<Vec3d> rope = any.Gas.Ribbons()[0].Select(i => Middle(any.Gas, i) - any.Hole).ToList();
        List<Vec3d> eyes = new List<Vec3d>();
        foreach (double side in new[] { 195.0, 300, 330, 345, 0, 20 }) foreach (double high in new[] { 0.0, 5, 16, 40 }) eyes.Add(Eye(1.2e9, side, high));
        for (int i = 6; i + 1 < rope.Count && (rope[i]).Length > Ring; i += 4)
            foreach (double away in new[] { -1.5e9, -0.7e9, 0.7e9, 1.5e9 })
                foreach (double beside in new[] { 0.0, 0.1 })
                    eyes.Add(rope[i] + (rope[i + 1] - rope[i - 1]).Normalized * away + Up * (beside * away));      // looking along it at this place, or nearly
        int looks = 0;
        foreach (Vec3d eye in eyes)
        {
            if ((eye - ToStar * Apart).Length < 1.5 * StarRadius || rope.Min(p => (p - eye).Length) < 0.3 * Ring) continue;
            double seconds = looks++ % 2 * 47;
            Look l = From(eye, "from " + (eye.x / 1e9).ToString("F2") + ", " + (eye.y / 1e9).ToString("F2") + ", " + (eye.z / 1e9).ToString("F2") + " (1e9 m from the hole) at " + seconds, seconds);
            List<int> b = l.Gas.Ribbons()[0];
            List<double> light = new List<double>();
            for (int i = 1; i + 1 < b.Count; i++)
            {
                Vec3d m = Middle(l.Gas, b[i]);
                if ((m - l.Star).Length < 1.5 * StarRadius) continue;
                if ((m - l.Hole).Length < 0.97 * Ring) break;
                // how bright it is at its brightest here, looking over it from side to side
                Vec3d across = Vec3d.Cross(Middle(l.Gas, b[i + 1]) - Middle(l.Gas, b[i - 1]), m).Normalized * Math.Min(0.04 * Ring, 0.02 * m.Length);
                light.Add(Enumerable.Range(-3, 7).Select(k => l.Bright(m + across * k)).OrderByDescending(x => x).Take(2).Average());
            }
            Check.True(light.Count > 12, l.Name + ": points: " + light.Count);
            for (int i = 1; i + 1 < light.Count; i++)
            {
                double sides = Math.Min(light.Take(i).Max(), light.Skip(i + 1).Max());
                Check.True(light[i] > 0.4 * sides, l.Name + ": " + light[i].ToString("F3") + " of light at " + i + " of " + light.Count + ", between " + light.Take(i).Max().ToString("F3") + " and " + light.Skip(i + 1).Max().ToString("F3"));
            }
        }
        Check.True(looks > 40, "looks: " + looks);
    }

    // What winds in is a disk: flat, all round the hole, with no dark gap between one turn and the next.
    public static void TheGasWindsInAsAFlatDisk()
    {
        Look l = From(1.5e9, 0, 89);
        for (int i = 0; i < l.Sheet.Positions.Count; i++)
        {
            Vec3d p = l.Sheet.Positions[i] - l.Hole;
            Check.True(Math.Abs(Vec3d.Dot(p, Up)) < 0.05 * p.Length, "a sheet stands " + Vec3d.Dot(p, Up).ToString("E1") + " m off the plane, " + p.Length.ToString("E1") + " m from the hole");
        }
        foreach (double x in new[] { 0.1, 0.18, 0.3, 0.45, 0.6, 0.75 })
        {
            double[] light = Enumerable.Range(0, 24).Select(k => l.Bright(l.On(x, k * 15))).ToArray();
            Check.True(light.Min() > 0.05 && light.Min() > 0.3 * light.Average(),
                       "at " + x + " of the ring: from " + light.Min().ToString("F3") + " to " + light.Max().ToString("F3") + ", " + light.Average().ToString("F3") + " in the middle");
        }
        // and its sheet of light (the plain middle of the dot all over) ends softly, on the inside and on the outside
        int ends = 0;
        for (int i = 0; i < l.Glows.Positions.Count; i++)
        {
            double x = (l.Glows.Positions[i] - l.Hole).Length / Ring;
            if (l.Glows.Us[i] != 0.5f || l.Glows.Vs[i] != 0.5f || (x > 0.031 && x < 1.2)) continue;
            Check.True(l.Glows.Colours[i].a < 0.01f, "it ends bright at " + x.ToString("F2") + " of the ring: " + l.Glows.Colours[i].a);
            ends++;
        }
        Check.True(ends > 60, "only " + ends + " points on its edges");
    }

    public static void ItGlowsBrighterAndHotterTheDeeperItFalls()
    {
        Look l = From(1.5e9, 0, 89);
        Func<double, double> bright = x => Enumerable.Range(0, 36).Average(k => l.Bright(l.On(x, k * 10)));
        Check.True(bright(0.1) > 2 * bright(0.45) && bright(0.45) > 2.5 * bright(1.05), "light: " + bright(0.1) + ", " + bright(0.45) + ", " + bright(1.05));
        Func<double, double> blue = x => Enumerable.Range(0, 36).Sum(k => l.Seen(l.On(x, k * 10), Black)[2]) / Enumerable.Range(0, 36).Sum(k => l.Seen(l.On(x, k * 10), Black)[0]);
        Check.True(blue(0.07) > 0.75 && blue(0.3) > 0.15 && blue(0.3) < 0.45 && blue(1.05) < 0.3, "blue to red: " + blue(0.07) + ", " + blue(0.3) + ", " + blue(1.05));
        // where it runs into the disk it is struck hot
        Func<double, double, double> green = (least, most) => l.Gas.Ribbons().SelectMany(b => b).Where(i => (Middle(l.Gas, i) - l.Hole).Length > least * Ring
            && (Middle(l.Gas, i) - l.Hole).Length < most * Ring).Average(i => l.Gas.Colours[i].g);
        Check.True(green(0.95, 1.1) > 1.22 * green(1.4, 1.7), "green to red where it runs into the disk: " + green(0.95, 1.1) + ", and before: " + green(1.4, 1.7));
        // and it comes from the star hot, and shines the more for it: as dim there as half way down, its gold was khaki
        double hot = 0, cooler = 0;
        foreach (double seconds in Enumerable.Range(0, 12).Select(k => k * 37.0))
        {
            Look other = From(2.2e9, 214, 52, seconds);
            foreach (List<int> band in other.Gas.Ribbons())
                foreach (int i in band)
                {
                    double off = (Middle(other.Gas, i) - other.Star).Length / StarRadius;
                    if (off > 1.7 && off < 2.6) hot += other.Gas.Colours[i].a / 12;
                    if (off > 3.5 && off < 4.4) cooler += other.Gas.Colours[i].a / 12;
                }
        }
        Check.True(hot > 0.88 * cooler, "light of the bands near the star: " + hot.ToString("F2") + ", and farther down: " + cooler.ToString("F2"));
    }

    // Yellow held down is olive, and blue mixed with orange a dull pink: neither is the colour of anything that glows. Gas that shows little light
    // is red, and what comes down from the star cools by way of white and gold; but before a dark sky it may be that pale only where it is bright, dim it was khaki.
    public static void ItHasTheColoursOfFire()
    {
        int dim = 0;
        foreach (double[] s in new[] { new[] { 2.2e9, 214.0, 52 }, new[] { 2.4e9, 180, 12 }, new[] { 1.5e9, 88, 3 }, new[] { 2.4e9, 0, 12 }, new[] { 4e9, 60, 10 } }.Concat(Sides))
            foreach (double seconds in new[] { 0.0, 60, 311 })
            {
                Look l = From(s[0], s[1], s[2], seconds);
                foreach (int i in l.Gas.Ribbons()[0])
                {
                    Vec3d middle = Middle(l.Gas, i);
                    if ((middle - l.Star).Length < 1.7 * StarRadius || (middle - l.Hole).Length < Ring) continue;          // (before the star's own rays it is pale as they are)
                    double[] seen = l.Seen(middle, Black);
                    if (seen[0] < 0.3 || seen[0] > 0.6) continue;
                    dim++;
                    Check.True(seen[1] < 0.86 * seen[0] && seen[2] < 0.68 * seen[0], l.Name + " at " + seconds + ": khaki " + ((middle - l.Star).Length / StarRadius).ToString("F1") + " radii from the star: "
                               + seen[0].ToString("F2") + ", " + seen[1].ToString("F2") + ", " + seen[2].ToString("F2"));
                }
            }
        Check.True(dim > 60, "dim places: " + dim);
        foreach (double[] s in Sides)
        {
            Look l = From(s[0], s[1], s[2]);
            foreach (double x in new[] { 0.2, 0.3, 0.4, 0.5, 0.6, 0.7, 0.8 })
                for (int d = 0; d < 360; d += 15)
                {
                    double[] seen = { 0, 0, 0 };
                    l.Glows.Paint(seen, l.On(x, d), 1e30, SkyTextures.Glow, true);
                    if (seen[0] < 0.04 || seen[0] > 0.6) continue;
                    Check.True(seen[1] < 0.68 * seen[0], l.Name + ": olive at " + x + " of the ring: " + seen[0].ToString("F2") + ", " + seen[1].ToString("F2") + ", " + seen[2].ToString("F2"));
                }
            for (int i = 0; i < l.Gas.Positions.Count; i++)
            {
                Rgba c = l.Gas.Colours[i];
                if (c.a > 0.02f && c.r - c.g > 0.15f) Check.True(c.b < 0.8f * c.g, l.Name + ": pink at point " + i + ": " + c.r.ToString("F2") + ", " + c.g.ToString("F2") + ", " + c.b.ToString("F2"));
            }
        }
    }

    // No band may be broader than the ring is where it lies: at the hole they were, and made a white knot with a blunt end.
    public static void NothingIsBroaderThanTheRingItWindsIn()
    {
        foreach (double[] s in new[] { new[] { 1.2e9, 20.0, 1 } }.Concat(Sides))
        {
            Look l = From(s[0], s[1], s[2]);
            int inside = 0;
            foreach (List<int> r in l.Gas.Ribbons())
                foreach (int i in r)
                {
                    double away = (Middle(l.Gas, i) - l.Hole).Length, half = 0.5 * (l.Gas.Positions[i + 1] - l.Gas.Positions[i]).Length;
                    if (!(away < 0.9 * Ring) || !(l.Gas.Colours[i].a > 0.004f)) continue;
                    Check.True(half < 0.35 * away, l.Name + ": " + half.ToString("E1") + " m to each side, " + away.ToString("E1") + " m from the hole");
                    inside++;
                }
            Check.True(inside > 10, l.Name + ": only " + inside + " points in the ring");
            // a sheet is broader, but it stays on its own side of the hole
            foreach (List<int> r in Lines(l.Sheet))
                foreach (int i in r)
                    if (l.Sheet.Colours[i].a + l.Sheet.Colours[i + 1].a > 0)
                        Check.True(Vec3d.Dot(l.Sheet.Positions[i] - l.Hole, l.Sheet.Positions[i + 1] - l.Hole) > 0, l.Name + ": a sheet lies across the hole");
            foreach (RecordingMesh m in l.All)
                foreach (List<int> r in Lines(m))
                {
                    if (r.Count < 5 || (m.Positions[r[0]] - m.Positions[r[r.Count - 1]]).Length < 1) continue;       // (the disk goes all the way round)
                    Check.True(m.Colours[r[0]].a < 0.02f && m.Colours[r[r.Count - 1]].a < 0.02f, l.Name + ": it ends bright");
                }
        }
    }

    // From its edge a flat disk is nothing at all: something of it has to be seen there too, and no more than a thin line.
    public static void FromItsEdgeTheDiskIsAThinLine()
    {
        foreach (double high in new[] { 0.0, 0.3, 1, 2 })
            foreach (double side in new[] { 20.0, 140, 200 })
            {
                Look l = From(1.2e9, side, high);
                Vec3d right = Vec3d.Cross(l.Hole, Up).Normalized;
                foreach (double x in new[] { -0.6, -0.3, 0.3, 0.6 })
                {
                    double[] light = Enumerable.Range(-40, 81).Select(y => l.Bright(l.Hole + right * (x * Ring) + Up * (y * 0.01 * Ring))).ToArray();
                    int tall = light.Count(b => b > 0.02);
                    Check.True(light.Max() > 0.1 && tall >= 2 && tall < 20, l.Name + ", " + x + " of the ring: " + light.Max().ToString("F3") + " of light, " + tall + " hundredths of the ring tall");
                }
            }
    }

    // Crossing the plane of the disk its light fell to half for a moment: what is flat is nothing at all from there. But it is thick as well, and shines from its edge.
    public static void CrossingThePlaneOfTheDiskItsLightDoesNotGoOut()
    {
        foreach (double[] s in new[] { new[] { 1.2e9, 20.0 }, new[] { 1.2e9, 200 }, new[] { 3e9, 140 } })
            foreach (double x in new[] { -0.4, -0.2, -0.05, 0.05, 0.2, 0.4 })
            {
                Func<double, double> light = high =>
                {
                    Look l = From(s[0], s[1], high);
                    Vec3d right = Vec3d.Cross(l.Hole, Up).Normalized;
                    return Enumerable.Range(-20, 41).Max(y => l.Bright(l.Hole + right * (x * Ring) + Up * (y * 0.008 * Ring)));
                };
                double before = light(3);
                foreach (double high in new[] { 1.5, 0.7, 0.0 })
                    Check.True(light(high) > 0.65 * before, "from " + s[0].ToString("E1") + " m, side " + s[1] + ": " + before.ToString("F2") + " of light at " + x + " of the ring, and " + light(high).ToString("F2") + " from a height of " + high + " degrees");
            }
    }

    // On its way to the disk the rope sinks into the plane of it. It stayed as thick as it was, and stood out over the disk with a blunt end. And it
    // has to thin out a little at a time: the picture on a piece much broader at its one end than at its other is bent, and where all the bands
    // had such pieces side by side the edge had teeth.
    public static void SeenFromTheEdgeTheRopeThinsOutIntoTheDisk()
    {
        foreach (double high in new[] { 0.0, 1, 4 })
            foreach (double seconds in new[] { 0.0, 60, 1234.5 })
            {
                Look l = From(1.2e9, 20, high, seconds);
                List<List<int>> bands = l.Gas.Ribbons();
                List<double> tall = new List<double>();
                for (int i = 1; i < bands[0].Count; i++)
                {
                    if ((Middle(l.Gas, bands[0][i]) - l.Star).Length < 1.3 * StarRadius) continue;
                    double least = 1e30, most = -1e30, change = 0;
                    foreach (List<int> b in bands.Take(4))
                    {
                        double[] ends = { Vec3d.Dot(l.Gas.Positions[b[i]] - l.Hole, Up), Vec3d.Dot(l.Gas.Positions[b[i] + 1] - l.Hole, Up) };
                        least = Math.Min(least, ends.Min());
                        most = Math.Max(most, ends.Max());
                        change += Math.Log((l.Gas.Positions[b[i] + 1] - l.Gas.Positions[b[i]]).Length / (l.Gas.Positions[b[i - 1] + 1] - l.Gas.Positions[b[i - 1]]).Length) / 4;
                    }
                    if ((Middle(l.Gas, bands[0][i]) - l.Hole).Length < 1.02 * Ring) break;                         // where it joins the ring
                    tall.Add(most - least);
                    Check.True(Math.Abs(change) < 0.13, l.Name + " at " + seconds + ": all bands together change their breadth by " + change.ToString("F3") + " from point " + (i - 1) + " to the next");
                }
                Check.True(tall.Count > 12, "points: " + tall.Count);
                for (int i = 1; i < tall.Count; i++) Check.True(tall[i] < 1.06 * tall[i - 1], l.Name + " at " + seconds + ": it swells again at " + i + " of " + tall.Count);
                Check.True(tall[tall.Count - 1] < 0.35 * tall[0], l.Name + " at " + seconds + ": " + (tall[0] / Ring).ToString("F2") + " of the ring tall at the star, " + (tall[tall.Count - 1] / Ring).ToString("F2") + " at the disk");
            }
    }

    // The rope turns round at the rim of the disk, as seen from its edge, and lies over itself there. With all its light it ended in a round knob. It runs out to
    // a point: fainter and thinner a little at a time.
    public static void SeenFromTheEdgeTheRopeRunsOutToAPoint()
    {
        foreach (double[] s in new[] { new[] { 1.2e9, 65.0, 0.5 }, new[] { 1.2e9, 50, 1 }, new[] { 1.2e9, 80, 2 }, new[] { 1.2e9, 65, 2 }, new[] { 1.6e9, 65, -2 }, new[] { 3e9, 65, 1 }, new[] { 1.2e9, 65, 0 } })
            foreach (double seconds in new[] { 0.0, 60 })
            {
                Look l = From(s[0], s[1], s[2], seconds);
                Vec3d right = Vec3d.Cross(Up, l.Hole).Normalized;
                List<double> light = new List<double>(), tall = new List<double>();
                for (double x = 0.5; x < 1.16; x += 0.05)
                {
                    double[] column = Enumerable.Range(-60, 121).Select(y => l.Bright(l.Hole + right * (x * Ring) + Up * (y * 0.002 * Ring))).ToArray();
                    light.Add(column.Max());
                    tall.Add(column.Count(b => b > column.Max() / 2));
                }
                int end = light.FindLastIndex(b => b > light[0] / 2);
                for (int i = 0; i + 1 < light.Count; i++)
                    Check.True(light[i] - light[i + 1] < 0.26, l.Name + " at " + seconds + ": from " + light[i].ToString("F2") + " of light to " + light[i + 1].ToString("F2") + " at " + (0.5 + 0.05 * i).ToString("F2") + " of the ring");
                Check.True(tall[end] < 0.62 * tall[0], l.Name + " at " + seconds + ": it is " + tall[end] + " tall where it ends, and " + tall[0] + " half way there");
            }
    }

    // Where the falling gas turns round before the camera, seen from near the plane of the disk, it ended like a finger, and a thin neck joined it to the disk. It narrows
    // evenly on its way there: its outline leans no more than this, from the middle of the disk out to the star's face.
    public static void WhereItTurnsTheRopeNarrowsLikeAFunnel()
    {
        foreach (double[] s in new[] { new[] { 1.0e9, 315.0, 1 }, new[] { 1.0e9, 325, 1 }, new[] { 1.0e9, 340, 0.3 }, new[] { 2.0e9, 318, 0.3 }, new[] { 2.0e9, 325, -1 } })
            foreach (double seconds in new[] { 0.0, 60 })
            {
                Look l = From(s[0], s[1], s[2], seconds);
                Vec3d to = l.Hole.Normalized, right = Vec3d.Cross(Up, to).Normalized, up = Vec3d.Cross(to, right);
                if (Vec3d.Dot(l.Star, right) < 0) right = right * -1;
                double ring = Ring / s[0], fine = 0.0034 * ring, face = (Vec3d.Dot(l.Star, right) - 1.15 * StarRadius) / Vec3d.Dot(l.Star, to) / ring, steepest = 0, at = 0;
                List<double> half = new List<double>();
                for (double x = 0.5; x < Math.Min(1.9, face); x += 0.05)
                {
                    double[] column = Enumerable.Range(-50, 101).Select(y => l.Bright(to + right * (x * ring) + up * (y * fine))).ToArray();
                    half.Add(column.Count(b => b > column.Max() / 2) * fine / 2);
                }
                Check.True(half.Count > 8, l.Name + ": steps: " + half.Count);
                for (int i = 1; i + 1 < half.Count; i++)
                {
                    double leans = Math.Abs(half[i + 1] - half[i - 1]) / (0.1 * ring);
                    if (leans > steepest) { steepest = leans; at = 0.5 + 0.05 * i; }
                }
                Check.True(steepest < 0.165, l.Name + " at " + seconds + ": its outline leans by " + steepest.ToString("F3") + ", " + at.ToString("F2") + " of the ring from the hole");
            }
    }

    // The threads of the rope are seen in its soft glow. From near by that was a thin line, and each band of threads lay for itself, far from it: loose wires.
    public static void FromNearByTheRopeIsOneSoftBody()
    {
        int threads = 0;
        foreach (double[] s in new[] { new[] { 0.765e9, 86.0, 5 }, new[] { 0.9e9, 82, 4 }, new[] { 0.7e9, 70, 8 }, new[] { 1.2e9, 80, 6 }, new[] { 1.5e9, 88, 3 }, new[] { 1e9, 95, 3 }, new[] { 1.2e9, 75, 4 } })
            foreach (double seconds in new[] { 0.0, 20, 60, 311 })
            {
                Look l = From(s[0], s[1], s[2], seconds);
                RecordingMesh rope = Dots(l);
                // near by it is drawn narrower than it is: where that began at once, its outline had a corner
                List<Vec3d> at = rope.Quads.Select(q => (rope.Positions[q[0]] + rope.Positions[q[3]]).Normalized).ToList();
                List<double> broad = rope.Quads.Select(q => (rope.Positions[q[1]] - rope.Positions[q[0]]).Length / (rope.Positions[q[0]] + rope.Positions[q[3]]).Length).ToList();
                for (int i = 5; i + 1 < at.Count; i++)
                {
                    double before = (broad[i] - broad[i - 1]) / (at[i] - at[i - 1]).Length, after = (broad[i + 1] - broad[i]) / (at[i + 1] - at[i]).Length;
                    Check.True(Math.Abs(after - before) < 0.6, l.Name + " at " + seconds + ": a corner in its outline at dot " + i + ": it goes from " + before.ToString("F2") + " to " + after.ToString("F2"));
                }
                foreach (List<int> band in l.Gas.Ribbons().Take(4))
                    foreach (int i in band)
                    {
                        double shows = l.Gas.Colours[i].a;
                        Vec3d middle = Middle(l.Gas, i);
                        if (shows < 0.06 || middle.Length > 0.9 * Ring) continue;
                        double[] glow = { 0, 0, 0 };
                        rope.Paint(glow, middle, double.MaxValue, SkyTextures.Glow, true);
                        Check.True(glow[0] > 0.2 * shows, l.Name + " at " + seconds + ": threads of " + shows.ToString("F2") + " where the glow has " + glow[0].ToString("F2") + ", " + middle.Length.ToString("E1") + " m off");
                        threads++;
                    }
            }
        Check.True(threads > 200, "threads seen in it all the same: " + threads);
    }

    // the soft dots the rope is painted with, and nothing else of their layer: all white, one after the other up to the last one that can be seen, or every one
    static RecordingMesh Dots(Look l, bool every = false)
    {
        RecordingMesh rope = new RecordingMesh(), m = l.Glows;
        List<int[]> dots = m.Quads.Where(q => q.Select(i => m.Us[i] + 2 * m.Vs[i]).Distinct().Count() == 4 && ((m.Positions[q[0]] + m.Positions[q[3]]) * 0.5 - l.Star).Length > 1.002 * StarRadius
                                              && ((m.Positions[q[0]] + m.Positions[q[3]]) * 0.5 - l.Hole).Length > 0.02 * Ring).ToList();
        foreach (int[] q in dots.Take(every ? dots.Count : dots.FindLastIndex(d => Shown(m, d)) + 1))
        {
            Rgba c = new Rgba(1f, 1f, 1f, m.Colours[q[0]].a);
            rope.Quad(rope.Add(m.Positions[q[0]], 0, 0, c), rope.Add(m.Positions[q[1]], 1, 0, c), rope.Add(m.Positions[q[2]], 0, 1, c), rope.Add(m.Positions[q[3]], 1, 1, c));
        }
        return rope;
    }
    static bool Shown(RecordingMesh m, int[] dot) { return m.Colours[dot[0]].a > 0.02f; }

    // A round glow on the bend looked like a ball. There is one where the star is drawn out to a point, and one that stands for the
    // middle of the disk from afar. All others are the rope: soft dots so close together that none of them shows, and none is broader than the next.
    // Where it comes near they are drawn out along it, and may not stick out where it bends.
    public static void NoBallsOfLightHangOnTheStream()
    {
        foreach (double[] s in Sides.Concat(new[] { new[] { 1.2e9, 345.0, 5 }, new[] { 1.6e9, 330, 12 }, new[] { 0.765e9, 94, 5 }, new[] { 2e7, 90, 3 }, new[] { 2e8, 90, 4 }, new[] { 0.6e9, 330, 15 }, new[] { 0.5e9, 90, 20 } }))
        {
            Look l = From(s[0], s[1], s[2]);
            List<Vec3d> at = new List<Vec3d>(), way = new List<Vec3d>();
            List<double> broad = new List<double>(), longer = new List<double>();        // half its breadth as it is seen, and how much longer than broad it is
            RecordingMesh rope = Dots(l), whole = Dots(l, true);
            List<Vec3d> line = whole.Quads.Select(q => (whole.Positions[q[0]] + whole.Positions[q[3]]).Normalized).ToList();
            foreach (int[] q in rope.Quads)
            {
                Vec3d middle = (rope.Positions[q[0]] + rope.Positions[q[3]]) * 0.5, across = rope.Positions[q[1]] - rope.Positions[q[0]], along = rope.Positions[q[2]] - rope.Positions[q[0]];
                at.Add(middle.Normalized);
                broad.Add(across.Length / 2 / middle.Length);
                longer.Add(along.Length / across.Length);
                way.Add(along * (0.5 / middle.Length));
            }
            // most of them have to lie where there is something to be seen: many were laid where it is thin as a hair and has no light left, and the rest had gaps
            Check.True(rope.Quads.Count(q => Shown(rope, q)) > 60, l.Name + ": dots along the rope that can be seen: " + rope.Quads.Count(q => Shown(rope, q)));
            Func<Vec3d, double> light = there => { double[] seen = { 0, 0, 0 }; rope.Paint(seen, there, double.MaxValue, SkyTextures.Glow, true); return seen[0]; };
            double between = -1;
            for (int i = 4; i + 1 < at.Count; i++)                                       // (the first few have no light yet)
            {
                Check.True(broad[i] < 1.2 * broad[i + 1] && broad[i + 1] < 1.2 * broad[i], l.Name + ": dot " + i + " is " + broad[i].ToString("F4") + " broad, and the next " + broad[i + 1].ToString("F4"));
                // brighter on the dot than on both sides of it, or darker, and it would be seen (right through its middle runs the seam of its two triangles)
                Vec3d aside = Vec3d.Cross(at[i], way[i]).Normalized * (0.03 * broad[i]);
                double on = light(at[i] + aside), after = light((at[i] + at[i + 1]) * 0.5 + aside);
                if (between >= 0) Check.True(Math.Abs(on - 0.5 * (between + after)) < 0.05, l.Name + ": " + on.ToString("F3") + " of light on dot " + i + ", " + between.ToString("F3") + " before it and " + after.ToString("F3") + " after it");
                between = after;
                // where it ends, the middle of the rope is near by
                foreach (int tip in new[] { -1, 1 })
                    Check.True(line.Min(o => (o - at[i] - way[i] * (tip * 0.7)).Length) < 0.8 * broad[i], l.Name + ": dot " + i + ", " + longer[i].ToString("F2") + " times as long as broad, sticks out of the rope");
            }
        }
        // and near to, the hole itself is seen there
        foreach (double away in new[] { 0.35e9, 0.1e9, 5e6 })
        {
            Look l = From(away, 40, 20);
            Check.True(l.Bright(l.Hole) < 0.01 && l.Through(l.Hole) > 0.99, l.Name + ": " + l.Bright(l.Hole) + " of light over the hole, " + l.Through(l.Hole) + " of it seen");
        }
    }

    // Zoomed right in on the small black hole, the camera is far closer to it than to the rest of the stream. No glow may be sized by
    // that longer distance, one round the hole itself filled the whole view with a grey wash; and the disk all round may not drown it.
    public static void NothingOfItFillsTheViewFromClose()
    {
        // from inside the ring the disk lies all round and below, and it is dimmed the more the nearer the hole is
        foreach (double[] at in new[] { new[] { 5.7e6, 0.03 }, new[] { 5e7, 0.13 }, new[] { 1.5e8, 0.36 }, new[] { 3.5e8, 0.38 } })
            foreach (double side in new[] { 40.0, 200 })
                foreach (double seconds in new[] { 0.0, 4.0, 311.0 })
                {
                    Look l = From(at[0], side, 20, seconds);
                    foreach (int[] q in l.Gas.Quads)
                        Check.True((l.Gas.Positions[q[1]] - l.Gas.Positions[q[0]]).Length < 0.19 * l.Gas.Positions[q[0]].Length, l.Name + ": a band as wide as the view");
                    RecordingMesh rope = Dots(l);
                    foreach (int[] q in rope.Quads)
                        Check.True((rope.Positions[q[1]] - rope.Positions[q[0]]).Length < 0.27 * rope.Positions[q[0]].Length, l.Name + ": a glow as wide as the view");
                    double light = 0;
                    int looks = 0;
                    Vec3d right = Vec3d.Cross(l.Hole, Up).Normalized, top = Vec3d.Cross(right, l.Hole).Normalized;
                    for (int x = -4; x <= 4; x++)
                        for (int y = -3; y <= 3; y++, looks++) light += l.Bright(l.Hole.Normalized + right * (x * 0.13) + top * (y * 0.13));
                    Check.True(light / looks < at[1], l.Name + ": " + (light / looks).ToString("F2") + " of light over the whole view");
                    if (at[0] != 5e7) continue;
                    double streaks = 0;
                    for (int x = -4; x <= 4; x++)
                        for (int y = -3; y <= 3; y++)
                        {
                            double[] seen = { 0, 0, 0 };
                            l.Sheet.Paint(seen, l.Hole.Normalized + right * (x * 0.13) + top * (y * 0.13), 1e30, SkyTextures.Wisp, false);
                            streaks += seen.Average() / looks;
                        }
                    Check.True(streaks > 0.002 && streaks < 0.016, l.Name + ": the streaks alone: " + streaks.ToString("F3"));
                }
    }

    // From near by and at a slant one looks through much of the disk. It may be bright, but not one white patch: its streaks have to be seen in it.
    public static void TheMiddleOfTheDiskKeepsItsStreaks()
    {
        foreach (double[] s in new[] { new[] { 0.35e9, 57.0, 28 }, new[] { 0.35e9, 195, 20 }, new[] { 0.5e9, 100, 25 }, new[] { 0.25e9, 57, 25 }, new[] { 1.2e9, 34, 52 }, new[] { 1.2e9, 240, 12 } })
        {
            Look l = From(s[0], s[1], s[2]);
            int white = 0, looks = 0;
            foreach (double x in new[] { 0.08, 0.11, 0.14, 0.18, 0.23 })
                for (int d = 0; d < 360; d += 12, looks++)
                    if (l.Seen(l.On(x, d), Black).Min() >= 1) white++;
            Check.True(white < 0.04 * looks, l.Name + ": white at " + white + " of " + looks + " places round the hole");
        }
    }

    // With the bright star right behind the disk that has to hide it. As light alone it could not: the star shone through, and seemed to stand
    // before the hole. Past the thin rim it is seen, and through the gap in the middle, but for right from the edge, where the disk is thicker than that is tall.
    public static void TheDiskHidesTheStarBehindIt()
    {
        foreach (double away in new[] { 0.5e9, 0.8e9, 1.2e9, 1.6e9 })
            foreach (double high in new[] { 3.0, 6, 12, 25, -8 })
            {
                Look l = From(away, 270, high);
                foreach (double x in new[] { 0.1, 0.15, 0.2, 0.3, 0.45 })
                    for (int d = 0; d < 360; d += 30) Check.True(l.Through(l.On(x, d)) < (x < 0.4 ? 0.15 : 0.25), l.Name + ": " + l.Through(l.On(x, d)).ToString("F2") + " is seen through the disk at " + x + " of the ring");
                Check.True(l.Through(l.On(1.15, 225)) > 0.8, l.Name + ": " + l.Through(l.On(1.15, 225)).ToString("F2") + " is seen through the rim");
                if (Math.Abs(high) > 5) Check.True(l.Through(l.Hole) > 0.9, l.Name + ": " + l.Through(l.Hole).ToString("F2") + " is seen through the gap round the hole");
            }
    }

    // Laid over the bright face as light, the gas before it made a white bar. That may be nowhere on the face, and from near by neither, where one
    // looks past the disk and its points lie farther apart than the star is wide. And from right at the hole, where the disk is all round, the star is
    // seen all the same.
    public static void TheStarIsNotBurntOutByTheGasBeforeIt()
    {
        Rgba face = new Rgba(0.80f, 0.88f, 1f, 1f);
        int covered = 0;
        foreach (double[] s in new[] { new[] { 1.2e9, 270.0, 0.5 }, new[] { 1.2e9, 255, 4 }, new[] { 0.8e9, 262, 8 }, new[] { 2.5e9, 280, 3 }, new[] { 0.5e9, 300, 6 },
                                       new[] { 0.35e9, 240, 6 }, new[] { 0.8e9, 255, -4 }, new[] { 2e7, 90, 3 }, new[] { 2e7, 200, -2 }, new[] { 2e8, 270, 2 }, new[] { 1e9, 90, 10 } })
        {
            Look l = From(s[0], s[1], s[2]);
            Vec3d right = Vec3d.Cross(l.Star, Up).Normalized, top = Vec3d.Cross(right, l.Star).Normalized;
            double edge = StarRadius / Math.Sqrt(l.Star.Length * l.Star.Length - StarRadius * StarRadius);      // where the face ends, for one step ahead
            int looks = 0, clear = 0;
            for (int x = -9; x <= 9; x++)
                for (int y = -9; y <= 9; y++)
                {
                    if (x * x + y * y > 90) continue;
                    Vec3d way = l.Star.Normalized + right * (x * 0.1 * edge) + top * (y * 0.1 * edge);
                    double[] seen = l.Seen(way, face, l.Star.Length * (1 - StarRadius * StarRadius / Vec3d.Dot(l.Star, l.Star)));
                    looks++;
                    if (l.Through(way) > 0.5) clear++;
                    if (s[0] < 1e8) Check.True(l.Through(way) > 0.25, l.Name + ": only " + l.Through(way).ToString("F2") + " of the star is seen through the gas at " + x + ", " + y);
                    Check.True(seen.Min() < 0.9, l.Name + ": burnt out over the face: " + seen[0].ToString("F2") + ", " + seen[1].ToString("F2") + ", " + seen[2].ToString("F2"));
                    if (seen[2] < 0.6) covered++;
                }
            if (s[0] < 1e8) Check.True(clear > 0.92 * looks, l.Name + ": the star is seen well at " + clear + " of " + looks + " places on its face");
        }
        Check.True(covered > 100, "the gas is seen before it all the same: at " + covered + " places");
    }

    // In the game the disk and the falling gas are painted so that they hide what is behind them, and the streaks on the disk as light. What of it is
    // behind a star is light too: all gas there is painted in one turn, in no order, and after the star's own light, which nothing behind it may
    // cover. It comes after the other gas, each kind in its turn, and under 2501, where the lenses are; and a star's spikes, made in the eye, lie over it.
    public static void InTheGameItIsPaintedToHideWhatIsBehindIt()
    {
        string plugin = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "PhoenixSky.cs"));
        int last = 0;
        foreach (string[] layer in new[] { new[] { "streamDisk", "blend, glow", ", add" }, new[] { "streamStreaks", "add, wisp", "" }, new[] { "streamGas", "blend, fibre", ", add" } })
        {
            Match m = Regex.Match(plugin, @"\b" + layer[0] + @" = new SkyLayer\(t, ""[^""]+"", " + layer[1] + @", StarOrder\.Front \+ (\d), false, true" + layer[2] + @"\);");
            Check.True(m.Success, layer[0] + " is not painted as it has to be");
            int turn = int.Parse(m.Groups[1].Value);
            Check.True(turn > last && StarOrder.Front + turn < 2500, layer[0] + " comes in turn " + turn);
            last = turn;
            Check.True(Regex.IsMatch(plugin, @"List<SkyLayer> every = [^;]*\b" + layer[0] + @"\b"), layer[0] + " is not among the layers of a frame");
        }
        Check.True(plugin.Contains("SkyStream.Draw(streamGas, streamStreaks, streamDisk, "), "each part of it goes in its own layer");
        // where the star shader cannot run no star is in that order by itself: the one the gas comes from is told to it, or the disk behind it took away its rays
        string pool = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "StarShaderPool.cs"));
        Check.True(plugin.Contains("if (!star.Shaded) starShaders.Plain(rel, star.Found.Radius);") && Regex.IsMatch(pool, @"Order\.Clear\(\);\s+if \(plainRadius > 0\) Order\.Add\(plain, plainRadius, 0\);")
                   && Regex.IsMatch(pool, @"public void Begin\(\)\s+{\s+used = 0;\s+plainRadius = 0;"), "a star that is drawn without the shader hides none of it");
        Check.True(StarOrder.Behind(0) < 2493 && plugin.Contains("faces[i] = new SkyLayer(t, \"star face \" + SkySurface.Textures[i], blend, null, 2493);"), "what is behind such a star is painted before its face");
        Match spikes = Regex.Match(plugin, @"""star spikes"", add, star, (\d+)\)");
        Check.True(spikes.Success && int.Parse(spikes.Groups[1].Value) > StarOrder.Front + last && int.Parse(spikes.Groups[1].Value) <= 2500, "a star's spikes lie over it");
    }

    // From one frame to the next it creeps on. The picture may start anew only by whole repeats, and that all over at once.
    public static void ItFlowsWithoutJumps()
    {
        foreach (double t in new[] { 0.0, 9.995, 33.33, 99.99, 4000.0 - 0.005, 86400 })
        foreach (double[] s in new[] { new[] { 60.0, 50 }, new[] { 60.0, 2 }, new[] { 20.0, 2 } })      // (near its plane it has the strands too)
        {
            Look a = From(1.2e9, s[0], s[1], t), b = From(1.2e9, s[0], s[1], t + 1.0 / 60);
            for (int k = 0; k < 3; k++)
            {
                RecordingMesh m = a.All[k], n = b.All[k];
                Check.True(m.Positions.Count == n.Positions.Count && m.Quads.Count == n.Quads.Count, "at " + t + ": the same pieces");
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    // (a dot of the soft glow is laid where it is seen: along the line of sight it may move as it likes)
                    double far = m.Positions[i].Length, moves = (k == 2 ? m.Positions[i] * (1 / far) - n.Positions[i].Normalized : (m.Positions[i] - n.Positions[i]) * (1 / far)).Length * far;
                    Check.True(moves < (k == 2 ? 0.002 : 0.004) * Ring, "at " + t + ": a point of mesh " + k + " jumps by " + moves.ToString("E1") + " m");
                    Check.True(Math.Abs(m.Colours[i].a - n.Colours[i].a) < 0.02, "at " + t + ": a light jumps from " + m.Colours[i].a + " to " + n.Colours[i].a);
                    Check.True(Math.Abs(Mod(n.Us[i] - m.Us[i])) < 0.004, "at " + t + ": the picture jumps by " + Mod(n.Us[i] - m.Us[i]));
                }
                // all of a band moves alike: a number grown large with the hours played has no digits left for that, and the picture trembles
                foreach (int[] q in n.Quads)
                    Check.True(Math.Abs((n.Us[q[2]] - n.Us[q[0]]) - (m.Us[q[2]] - m.Us[q[0]])) < 0.0002, "at " + t + ": the picture tears by " + ((n.Us[q[2]] - n.Us[q[0]]) - (m.Us[q[2]] - m.Us[q[0]])));
            }
        }
    }

    // What is thinner than a point of the screen flickers as the view moves: now a point lies on it, now none. From afar it is drawn as broad as one, and as much fainter.
    public static void FromAfarNothingIsThinnerThanAPoint()
    {
        foreach (double side in new[] { 20.0, 140 })
            foreach (double high in new[] { 0.0, 2, 40 })
            {
                Func<Look, bool, double> all = (l, check) =>
                {
                    double light = 0, thin = 0;
                    foreach (List<int> band in l.Gas.Ribbons())
                        foreach (int i in band)
                        {
                            double broad = (l.Gas.Positions[i + 1] - l.Gas.Positions[i]).Length, shows = l.Gas.Colours[i].a;
                            light += broad * shows;
                            if (broad < 0.0012 * l.Gas.Positions[i].Length) thin += broad * shows;
                        }
                    // (a thread seen nearly from its end is drawn narrower than it is)
                    if (check) Check.True(thin < 0.22 * light, l.Name + ": " + (100 * thin / light).ToString("F0") + " % of the light of its bands is in hairs");
                    RecordingMesh m = l.Glows;
                    foreach (int[] q in m.Quads.Where(q => q.Select(i => m.Us[i] + 2 * m.Vs[i]).Distinct().Count() == 4 && Shown(m, q)))
                    {
                        double broad = Math.Min((m.Positions[q[1]] - m.Positions[q[0]]).Length, (m.Positions[q[2]] - m.Positions[q[0]]).Length);
                        if (check) Check.True(broad > 0.0012 * m.Positions[q[0]].Length, l.Name + ": a glow only " + (broad / m.Positions[q[0]].Length).ToString("E1") + " broad");
                    }
                    return light;
                };
                double near = all(From(1e10, side, high), false);
                foreach (double away in new[] { 5e10, 1e11, 2e11 })
                {
                    double far = all(From(away, side, high), true);
                    Check.True(far > 0.72 * near && far < 1.1 * near, "from " + away.ToString("E1") + " m, side " + side + ", height " + high + ": " + (far / near).ToString("F2") + " of the light it has from near by");
                }
            }
    }

    // It is made anew every frame.
    public static void TheStreamStaysCheap()
    {
        foreach (double[] s in Sides.Concat(new[] { new[] { 0.5e9, 300, 6 }, new[] { 2e7, 90, 3.0 }, new[] { 1.2e9, 20, 0 } }))
        {
            Look l = From(s[0], s[1], s[2]);
            int points = l.All.Sum(m => m.Positions.Count);
            Check.True(points < 4100, l.Name + ": " + points + " points");
        }
    }
}
