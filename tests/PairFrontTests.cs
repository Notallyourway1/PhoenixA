using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// The front where the winds of a close pair of stars run into each other, as it is seen. It was bundles of hard violet dashes: a picture of threads was
// stretched over bands that get broader outwards. It is a thin smooth shell of gas now, and soft lines of gas that stream out along it.
public static class PairFrontTests
{
    const double Apart = 4.5e9, One = 1.39e9, Two = 1.25e9;         // PXA-E1 and PXA-E1b
    static readonly Rgba Tint = new Rgba(0.62f, 0.74f, 1f, 1f);
    // what the game draws the two meshes with
    static readonly Func<float, float, float> ShellPicture = SkyTextures.Shell, SoftPicture = SkyTextures.Glow;

    // The pair and its front as seen from somewhere.
    class Seen
    {
        public readonly RecordingMesh Shell = new RecordingMesh(), Soft = new RecordingMesh();
        public readonly Vec3d Strong, Weak, Middle, Way;

        // yaw: degrees round from broadside on, 90 from behind the stronger star; pitch: from above; away: from the front's middle, in separations
        public Seen(double yaw, double pitch, double away, double seconds, float strength = 1f)
        {
            double y = yaw * Math.PI / 180, p = pitch * Math.PI / 180;
            Way = new Vec3d(Math.Cos(y), Math.Sin(p), Math.Sin(y)).Normalized;
            Middle = new Vec3d(0, 0, away * Apart);
            Strong = Middle - Way * (0.56 * Apart);
            Weak = Strong + Way * Apart;
            SkyActivity.Shock(Shell, Soft, Strong, One, Weak, Two, Tint, seconds, strength);
        }

        static double Hit(Vec3d way, Vec3d centre, double radius)
        {
            double along = Vec3d.Dot(way, centre), inside = radius * radius - (centre.Length * centre.Length - along * along);
            return inside > 0 && along > 0 ? along - Math.Sqrt(inside) : 1e30;
        }

        // how bright it is in a direction, before the two stars' balls
        public double Light(Vec3d at)
        {
            Vec3d way = at.Normalized;
            double before = Math.Min(Hit(way, Strong, 1.002 * One), Hit(way, Weak, 1.002 * Two));
            return Shell.Light(way, before, ShellPicture) + Soft.Light(way, before, SoftPicture);
        }

        // so many separations to the right of its middle and above it
        public double Light(double x, double y) { return Light(Middle + new Vec3d(x, y, 0) * Apart); }

        public bool OnAStar(double x, double y) { return OnAStar(Middle + new Vec3d(x, y, 0) * Apart); }

        public bool OnAStar(Vec3d at)
        {
            Vec3d way = at.Normalized;
            return Hit(way, Strong, 1.03 * One) < 1e29 || Hit(way, Weak, 1.03 * Two) < 1e29;
        }

        // and the colour of it there: red, green, blue
        public double[] Colour(double x, double y)
        {
            Vec3d way = (Middle + new Vec3d(x, y, 0) * Apart).Normalized;
            double before = Math.Min(Hit(way, Strong, 1.002 * One), Hit(way, Weak, 1.002 * Two));
            double[] seen = new double[3];
            Shell.Paint(seen, way, before, ShellPicture, false);
            Soft.Paint(seen, way, before, SoftPicture, false);
            return seen;
        }
    }

    static readonly double[][] Sides = { new[] { 0.0, 0 }, new[] { 20.0, 25 }, new[] { 50.0, 15 }, new[] { -35.0, 10 }, new[] { -60.0, 30 }, new[] { 85.0, 25 } };

    static string From(double[] side) { return "from " + side[0] + ", " + side[1] + ": "; }

    // How much of its light is in dashes: by how much it differs from what is a little to both its sides, across and up, as a share of all of it.
    static double Rough(Seen f, double near)
    {
        double all = 0, rough = 0;
        for (double x = -0.76; x < 0.8; x += 0.047)
            for (double y = -0.76; y < 0.8; y += 0.047)
            {
                if (f.OnAStar(x, y)) continue;
                double here = f.Light(x, y);
                all += here;
                rough += 0.5 * (Math.Abs(f.Light(x - near, y) + f.Light(x + near, y) - 2 * here) + Math.Abs(f.Light(x, y - near) + f.Light(x, y + near) - 2 * here));
            }
        return rough / all;
    }

    public static void ItsLightChangesSoftlyFromPlaceToPlace()
    {
        foreach (double[] side in Sides)
        {
            double rough = Rough(new Seen(side[0], side[1], 2.5, 40), 0.008);
            Check.True(rough < 0.12, From(side) + "it is rough by " + rough);
        }
    }

    // No picture is stretched over it: all its lines lie along the middle of a soft dot, and its shell is lit by how squarely the eye looks at it.
    public static void NoPictureIsStretchedOverIt()
    {
        foreach (double[] side in Sides)
        {
            Seen f = new Seen(side[0], side[1], 2.5, 40);
            List<List<int>> lines = GasLines.Of(f.Soft);
            Check.True(lines.Count > 20, From(side) + "lines of gas: " + lines.Count);
            foreach (List<int> line in lines)
                foreach (int i in line) Check.True(f.Soft.Us[i] == 0.5f && f.Soft.Us[i + 1] == 0.5f, From(side) + "a picture is laid along a line, at " + f.Soft.Us[i]);
            foreach (int[] q in f.Shell.Quads)
                foreach (int i in q)
                {
                    // the way it faces, from the pieces round that corner: of all four at once is near enough
                    Vec3d faces = Vec3d.Cross(f.Shell.Positions[q[3]] - f.Shell.Positions[q[0]], f.Shell.Positions[q[2]] - f.Shell.Positions[q[1]]);
                    if (!(faces.Length > 0)) continue;
                    double squarely = Math.Abs(Vec3d.Dot(faces.Normalized, f.Shell.Positions[i].Normalized));
                    Check.True(Math.Abs(Math.Abs(2 * f.Shell.Us[i] - 1) - squarely) < 0.30, From(side) + "its shell is seen at " + squarely + " and lit as at " + f.Shell.Us[i]);
                }
        }
    }

    // and the game draws it with those two pictures
    public static void TheGameDrawsItWithAShellAndASoftDot()
    {
        string text = File.ReadAllText(Path.Combine(TestPaths.Root, Path.Combine("src", Path.Combine("plugin", "PhoenixSky.cs"))));
        Check.True(text.Contains("SkyActivity.Shock(bowShell, coronaLoops, there, star.Partner.Radius, rel, star.Found.Radius,"), "the game draws the front with other layers");
        Check.True(text.Contains("bowShell = Gas(t, \"bow shock\", add, SkyArt.Shell());"), "the shell has another picture");
    }

    // How bright the arc is from the side, at its brightest, so far out from its middle (in shares of its reach), above and below.
    static double Arc(Seen f, double q)
    {
        double sum = 0;
        for (int half = -1; half <= 1; half += 2)
            for (double beside = -0.03; beside < 0.031; beside += 0.015)
            {
                double y = (q + beside) * SkyActivity.FrontReach, most = 0;
                for (double x = -0.06; x < 0.10; x += 0.004) most = Math.Max(most, f.Light(SkyActivity.FrontBend * y * y + x, half * y));
                sum += most / 10;
            }
        return sum;
    }

    // From the side it is a bow of light: brightest in its middle, where the two winds meet head on, fainter all the way out, and gone where it ends.
    public static void FromTheSideItIsABowThatFadesOutwards()
    {
        double[] outwards = { 0.05, 0.25, 0.45, 0.65, 0.85, 0.98 }, seen = new double[outwards.Length];
        const int Times = 6;
        for (int t = 0; t < Times; t++)
        {
            Seen f = new Seen(0, 0, 2.5, 3 + 23.7 * t);
            for (int i = 0; i < seen.Length; i++) seen[i] += Arc(f, outwards[i]) / Times;
        }
        Check.True(seen[0] > 0.45, "bright in its middle: " + seen[0]);
        for (int i = 1; i < seen.Length; i++) Check.True(seen[i] < 0.97 * seen[i - 1], "fainter farther out: " + seen[i] + " at " + outwards[i] + " and " + seen[i - 1] + " at " + outwards[i - 1]);
        Check.True(seen[2] > 0.25 * seen[0], "but not only a spot: " + seen[2] + " beside " + seen[0]);
        Check.True(seen[seen.Length - 1] < 0.04, "gone where it ends: " + seen[seen.Length - 1]);
    }

    // And the bow is thin: there is little light close before it or behind it. (The gas that lies over it has to be dimmer from the side, where much of
    // it is behind one another.)
    public static void FromTheSideItIsThin()
    {
        double arc = 0, before = 0, behind = 0;
        for (int t = 0; t < 6; t++)
        {
            Seen f = new Seen(0, 0, 2.5, 3 + 23.7 * t);
            for (double y = -0.33; y < 0.34; y += 0.03)
            {
                double x = SkyActivity.FrontBend * y * y, most = 0;
                for (double beside = -0.06; beside < 0.10; beside += 0.004) most = Math.Max(most, f.Light(x + beside, y));
                arc += most;
                before += f.Light(x - 0.06, y);
                behind += f.Light(x + 0.13, y);
            }
        }
        Check.True(before < 0.04 * arc, "just before it there is " + before / arc + " of its light");
        Check.True(behind < 0.10 * arc, "just behind it there is " + behind / arc + " of its light");
    }

    // It stays violet, in its bright middle too: the stars' own winds shine there already, and what is nearly white itself burns out to a white patch with them.
    public static void ItKeepsItsColour()
    {
        foreach (double[] side in Sides)
            foreach (double now in new[] { 3.0, 40, 71.5, 100 })
            {
                Seen f = new Seen(side[0], side[1], 2.5, now);
                double most = 0, white = 0;
                for (double x = -0.12; x < 0.13; x += 0.02)
                    for (double y = -0.12; y < 0.13; y += 0.02)
                    {
                        double[] c = f.Colour(x, y);
                        most = Math.Max(most, c[0]);
                        if (c[2] > 0.1) white = Math.Max(white, c[0] / c[2]);
                    }
                string what = From(side) + "at " + now + ": ";
                Check.True(most < 0.60, what + "its middle has " + most + " of red");
                Check.True(white < 0.76, what + "its middle has " + white + " as much red as blue");
            }
    }

    // No line of its gas is a wire: the finer one is, the fainter. And none starts from a point: that looks like a wedge.
    public static void NoLineOfItIsAWire()
    {
        foreach (double[] side in Sides)
        {
            Seen f = new Seen(side[0], side[1], 2.5, 40);
            int looked = 0, pointed = 0;
            foreach (List<int> line in GasLines.Of(f.Soft))
            {
                double brightest = 0, broadest = 0, start = -1;
                foreach (int i in line) brightest = Math.Max(brightest, f.Soft.Colours[i].a);
                for (int k = 0; k + 1 < line.Count; k++)
                {
                    Vec3d at = GasLines.Middle(f.Soft, line[k]), on = GasLines.Middle(f.Soft, line[k + 1]) - at;
                    double half = 0.5 * (f.Soft.Positions[line[k] + 1] - f.Soft.Positions[line[k]]).Length / Apart, light = f.Soft.Colours[line[k]].a;
                    Check.True(light < 10 * half, From(side) + "a line " + half + " of the way between the stars broad is " + light + " bright");
                    // (where it runs away from the eye it is narrower)
                    if (Vec3d.Cross(on.Normalized, at.Normalized).Length < 0.9) continue;
                    broadest = Math.Max(broadest, half);
                    if (start < 0 && light > 0.1 * brightest) start = half;
                }
                if (start < 0) continue;
                looked++;
                if (start < 0.6 * broadest) pointed++;
            }
            Check.True(pointed <= 0.1 * looked, From(side) + pointed + " of " + looked + " lines start from a point");
            Check.True(looked > 8 || Math.Abs(side[0]) > 55, From(side) + "looked at " + looked + " lines only");
        }
    }

    // Aslant it is no star with rays: round its middle no way out is far brighter than the others.
    public static void AslantItIsNoStarWithRays()
    {
        foreach (double[] side in new[] { new[] { 50.0, 15 }, new[] { -50.0, 15 }, new[] { 40.0, -30 } })
            foreach (double q in new[] { 0.3, 0.5 })
            {
                double rays = 0, all = 0;
                const int Times = 5, Round = 90;
                for (int t = 0; t < Times; t++)
                {
                    Seen f = new Seen(side[0], side[1], 2.5, 3 + 23.7 * t);
                    Vec3d a, b;
                    SkySurface.Frame(f.Way, out a, out b);
                    double sum = 0, most = 0;
                    int seen = 0;
                    for (int k = 0; k < Round; k++)
                    {
                        double angle = 2 * Math.PI * k / Round, light = 0;
                        bool beside = true;
                        for (int i = -1; i <= 1; i++)
                        {
                            double o = q * SkyActivity.FrontReach + 0.02 * i;
                            Vec3d at = f.Middle + (f.Way * (SkyActivity.FrontBend * o * o) + (a * Math.Cos(angle) + b * Math.Sin(angle)) * o) * Apart;
                            beside &= !f.OnAStar(at);
                            light += f.Light(at) / 3;
                        }
                        if (!beside) continue;
                        seen++;
                        sum += light;
                        most = Math.Max(most, light);
                    }
                    Check.True(seen > 20, From(side) + "only " + seen + " places of it are beside the stars");
                    rays += most / (sum / seen) / Times;
                    all += sum / seen / Times;
                }
                Check.True(all > (q < 0.4 ? 0.17 : 0.075), From(side) + "it can hardly be seen at " + q + ": " + all);
                Check.True(rays < (q < 0.4 ? 1.9 : 2.4), From(side) + "its brightest ray at " + q + " is " + rays + " times as bright as the rest");
            }
    }

    // A star behind it, or beside it, is not painted over: over its face the gas is only a faint haze.
    public static void NoStarIsPaintedOverByIt()
    {
        foreach (double[] side in Sides)
            foreach (double now in new[] { 3.0, 61.0, 100.0 })
            {
                Seen f = new Seen(side[0], side[1], 2.5, now);
                foreach (bool strong in new[] { false, true })
                {
                    Vec3d star = strong ? f.Strong : f.Weak, right, up;
                    double radius = strong ? One : Two, all = 0, most = 0;
                    int points = 0;
                    SkyShapes.Facing(star, new Vec3d(0, 1, 0), out right, out up);
                    for (int i = -9; i <= 9; i++)
                        for (int j = -9; j <= 9; j++)
                        {
                            double x = i / 10.5, y = j / 10.5, near = 0.98 - x * x - y * y;
                            if (near < 0.2) continue;                    // (its very edge is the corona's)
                            double light = f.Light(star + (right * x + up * y - star.Normalized * Math.Sqrt(near)) * radius);
                            all += light;
                            points++;
                            most = Math.Max(most, light);
                        }
                    string what = From(side) + "at " + now + ", " + (strong ? "the stronger star: " : "the weaker one: ");
                    Check.True(all / points < 0.04, what + "it adds " + all / points + " to its face");
                    Check.True(most < 0.25, what + "and " + most + " at the most");
                }
            }
    }

    // A craft may be in the middle of it: PXA-E1b's own sphere reaches beyond it. From there it is a haze and no more, and no small spot on a star.
    public static void FromWithinItIsOnlyAHaze()
    {
        Vec3d way = new Vec3d(0.8, 0.1, 0.6).Normalized, a, b;
        SkySurface.Frame(way, out a, out b);
        foreach (double q in new[] { 0.0, 0.05, 0.25, 0.5 })
            foreach (double before in new[] { -0.15, -0.02, 0.02, 0.12 })
            {
                double o = q * SkyActivity.FrontReach;
                Vec3d middle = (way * (SkyActivity.FrontBend * o * o + before) + (a * 0.6 + b * 0.8) * o) * -Apart, strong = middle - way * (0.56 * Apart);
                RecordingMesh shell = new RecordingMesh(), soft = new RecordingMesh();
                SkyActivity.Shock(shell, soft, strong, One, strong + way * Apart, Two, Tint, 40, 1f);
                double all = 0, most = 0;
                const int Ways = 900;
                for (int k = 0; k < Ways; k++)
                {
                    double y = 1 - 2 * (k + 0.5) / Ways, flat = Math.Sqrt(1 - y * y), turn = k * 2.399963;
                    Vec3d at = new Vec3d(flat * Math.Cos(turn), y, flat * Math.Sin(turn));
                    double light = shell.Light(at, 1e30, ShellPicture) + soft.Light(at, 1e30, SoftPicture);
                    all += light / Ways;
                    most = Math.Max(most, light);
                }
                double spot = middle.Length > 0 ? soft.Light(middle.Normalized, 1e30, SoftPicture) : 0;
                string what = "from " + q + " of the way out, " + before + " before it: ";
                Check.True(all < 0.08, what + "it gives " + all + " on the whole");
                Check.True(most < 0.60, what + "and " + most + " at the most");
                Check.True(spot < 0.20, what + "its middle is a spot of " + spot);
            }
    }

    // Every line of its gas comes and goes softly: none has an end to be seen.
    public static void NoLineOfItHasAnEnd()
    {
        foreach (double[] side in Sides)
        {
            Seen f = new Seen(side[0], side[1], 2.5, 40);
            foreach (List<int> line in GasLines.Of(f.Soft))
                foreach (int i in new[] { line[0], line[line.Count - 1] })
                    Check.True(f.Soft.Colours[i].a < 0.004f, From(side) + "a line ends " + f.Soft.Colours[i].a + " bright");
        }
    }

    // The waves on its shell run outwards too.
    public static void ItsWavesRunOutwards()
    {
        const double Soon = 0.05;
        Seen now = new Seen(20, 10, 2.5, 40), soon = new Seen(20, 10, 2.5, 40 + Soon);
        Func<Seen, int, double> lift = (f, i) =>
        {
            Vec3d at = (f.Shell.Positions[i] - f.Middle) * (1 / Apart);
            double along = Vec3d.Dot(at, f.Way), out2 = at.Length * at.Length - along * along;
            return along - SkyActivity.FrontBend * out2;
        };
        double up = 0, down = 0, most = 0;
        for (int i = 2; i + 2 < now.Shell.Positions.Count; i++)
        {
            // (the corners of its two skins take turns)
            double before = (now.Shell.Positions[i - 2] - now.Middle).Length, here = (now.Shell.Positions[i] - now.Middle).Length, after = (now.Shell.Positions[i + 2] - now.Middle).Length;
            if (!(before > 0.2 * Apart && here > before && after > here)) continue;
            double slope = (lift(now, i + 2) - lift(now, i - 2)) / (after - before) * Apart;
            up -= slope * (lift(soon, i) - lift(now, i)) / Soon;
            down += slope * slope;
            most = Math.Max(most, Math.Abs(slope));
        }
        Check.True(most > 0.05 && most < 1, "its waves are steep by " + most);
        Check.True(up / down > 0.01 && up / down < 0.2, "they run out by " + up / down + " separations a second");
    }

    // The gas streams out along it from its middle: every line runs outwards, and so do the clots on it and on the shell.
    public static void ItsGasStreamsOutwards()
    {
        foreach (double[] side in new[] { new[] { 0.0, 0 }, new[] { 50.0, 15 }, new[] { -60.0, 30 } })
        {
            const double Soon = 0.05;
            Seen now = new Seen(side[0], side[1], 2.5, 40), soon = new Seen(side[0], side[1], 2.5, 40 + Soon);
            foreach (List<int> line in GasLines.Of(now.Soft))
            {
                Vec3d first = GasLines.Middle(now.Soft, line[0]) - now.Middle, last = GasLines.Middle(now.Soft, line[line.Count - 1]) - now.Middle;
                Check.True(last.Length > first.Length + 0.1 * Apart, From(side) + "a line runs from " + first.Length / Apart + " to " + last.Length / Apart);
            }
            double on = GasLines.Runs(GasLines.Part(now.Soft, true), GasLines.Part(soon.Soft, true)) / Soon;
            Check.True(on > 0.08 && on < 6, From(side) + "its lines' gas runs on by " + on + " points a second");
            // the light on the shell: along each of its slices, from corner to corner outwards
            double up = 0, down = 0;
            for (int i = 1; i + 1 < now.Shell.Positions.Count; i++)
            {
                double before = (now.Shell.Positions[i - 1] - now.Middle).Length, here = (now.Shell.Positions[i] - now.Middle).Length, after = (now.Shell.Positions[i + 1] - now.Middle).Length;
                if (!(before > 0.15 * Apart && here > before && after > here)) continue;
                double was = now.Shell.Colours[i].a, slope = (now.Shell.Colours[i + 1].a - now.Shell.Colours[i - 1].a) / (after - before) * Apart;
                up -= slope * (soon.Shell.Colours[i].a - was) / Soon;
                down += slope * slope;
            }
            Check.True(down > 0 && up / down > 0.003 && up / down < 0.2, From(side) + "its shell's light runs out by " + up / down + " separations a second");
        }
    }

    // The gas that streams along the shell lies in it, and rides on the same waves.
    public static void ItsGasLiesInItsShell()
    {
        foreach (double seconds in new[] { 3.0, 40, 500 })
        {
            Seen f = new Seen(20, 10, 2.5, seconds);
            // the shell's corners of its first skin, by how far out they are and how far round
            const int Rings = 22, Round = 64;
            Func<int, int, Vec3d> corner = (ring, side) => f.Shell.Positions[2 * (side * (Rings + 1) + ring)] - f.Middle;
            Func<Vec3d, double> lift = at => { double along = Vec3d.Dot(at, f.Way) / Apart, far = at.Length / Apart; return along - SkyActivity.FrontBend * (far * far - along * along); };
            Vec3d a = corner(Rings, 0), b = corner(Rings, Round / 4);
            a = (a - f.Way * Vec3d.Dot(a, f.Way)).Normalized;
            b = (b - f.Way * Vec3d.Dot(b, f.Way)).Normalized;
            double off = 0;
            int count = 0;
            foreach (List<int> line in GasLines.Of(f.Soft))
                foreach (int i in line)
                {
                    Vec3d at = GasLines.Middle(f.Soft, i) - f.Middle;
                    double x = Vec3d.Dot(at, a), y = Vec3d.Dot(at, b), ring = Math.Sqrt(x * x + y * y) / (SkyActivity.FrontReach * Apart) * Rings, side = (Math.Atan2(y, x) / (2 * Math.PI) + 1) % 1 * Round;
                    if (!(ring > 0.5 * Rings && ring < Rings)) continue;
                    int r = (int)ring, s = (int)side;
                    double u = ring - r, v = side - s;
                    double shell = (lift(corner(r, s)) * (1 - u) + lift(corner(r + 1, s)) * u) * (1 - v) + (lift(corner(r, s + 1)) * (1 - u) + lift(corner(r + 1, s + 1)) * u) * v;
                    off += Math.Pow(lift(at) - shell - 0.011, 2);
                    count++;
                }
            Check.True(count > 100 && Math.Sqrt(off / count) < 0.009, "at " + seconds + ": " + count + " points of its lines are " + Math.Sqrt(off / count) + " separations off its shell");
        }
    }

    // Its clots are clots: what is bright on one ring of the shell is not bright all the way out, or there would be rays.
    public static void ItsShellHasNoRays()
    {
        double alike = 0;
        const int Times = 24;
        for (int t = 0; t < Times; t++)
        {
            Seen f = new Seen(20, 10, 2.5, 40 + 37 * t);
            double[] sum = new double[2], square = new double[2];
            double both = 0;
            for (int side = 0; side < 64; side++)
            {
                double inner = f.Shell.Colours[2 * (side * 23 + 9)].a, outer = f.Shell.Colours[2 * (side * 23 + 16)].a;
                sum[0] += inner; sum[1] += outer; square[0] += inner * inner; square[1] += outer * outer; both += inner * outer;
            }
            alike += (both / 64 - sum[0] * sum[1] / 4096) / Math.Sqrt((square[0] / 64 - sum[0] * sum[0] / 4096) * (square[1] / 64 - sum[1] * sum[1] / 4096)) / Times;
        }
        Check.True(alike < 0.5, "what is bright far in is as bright far out: alike by " + alike);
    }

    // As the two stars' light dims for the eye, all of it dims with them, the shell as much as the gas along it.
    public static void ItDimsAsAWhole()
    {
        foreach (double[] side in Sides)
        {
            Seen full = new Seen(side[0], side[1], 2.5, 40), half = new Seen(side[0], side[1], 2.5, 40, 0.5f);
            double[] was = new double[2], dimmed = new double[2];
            foreach (Rgba c in full.Shell.Colours) was[0] += c.a;
            foreach (Rgba c in full.Soft.Colours) was[1] += c.a;
            foreach (Rgba c in half.Shell.Colours) dimmed[0] += c.a;
            foreach (Rgba c in half.Soft.Colours) dimmed[1] += c.a;
            for (int i = 0; i < 2; i++) Check.True(Math.Abs(dimmed[i] / was[i] - 0.5) < 0.02, From(side) + (i == 0 ? "its shell" : "its gas") + " is " + dimmed[i] / was[i] + " as bright at half the light");
        }
    }

    static string Changed(RecordingMesh was, RecordingMesh now, double near, double step)
    {
        if (was.Positions.Count != now.Positions.Count) return "it has " + now.Positions.Count + " corners after " + was.Positions.Count;
        for (int i = 0; i < was.Positions.Count; i++)
        {
            if (Math.Abs(was.Colours[i].a - now.Colours[i].a) > step) return "corner " + i + " steps from " + was.Colours[i].a + " to " + now.Colours[i].a;
            if ((was.Positions[i] - now.Positions[i]).Length > near) return "corner " + i + " leaps by " + (was.Positions[i] - now.Positions[i]).Length / Apart;
        }
        return null;
    }

    // Nothing on it steps or leaps from one picture to the next: neither as time goes on, nor as one goes round it, past one star's edge and the other's, nor
    // as one flies into it (its glow and its clouds go out on the way).
    public static void NothingOnItBlinks()
    {
        for (int which = 0; which < 4; which++)
        {
            Seen was = null;
            for (int i = 0; i < 700; i++)
            {
                bool turning = which == 1 || which == 2;
                double yaw = turning ? -110 + 0.3 * i : 15, away = which == 3 ? 1.2 - 0.0016 * i : which == 2 ? 1.2 : 2.6;
                Seen now = new Seen(yaw, 20, away, which == 0 ? 7 + i / 60.0 : 40);
                if (was != null)
                {
                    // (a turn of 0.3 degrees moves its farthest gas by half a hundredth of the separation)
                    double near = (turning ? 0.010 : 0.004) * Apart, step = turning ? 0.05 : 0.01;
                    string wrong = GasLines.Blinks(was.Soft, now.Soft, near, step, 0.05) ?? Changed(was.Shell, now.Shell, near, Math.Min(step, 0.03));
                    Check.True(wrong == null, (which == 0 ? "in time, at " : which == 3 ? "flying into it, from " + away + ", at " : "going round it at " + away + ", at ") + i + ": " + wrong);
                }
                was = now;
            }
        }
    }

    // No line is finer than can be shown, however far one is; and it gives as much light for its size from far as from near.
    public static void FromFarItIsTheSameGas()
    {
        double first = 0;
        foreach (double away in new[] { 2.0, 5, 12, 25 })
        {
            Seen f = new Seen(30, 20, away, 40);
            double fine = 0, light = 0, all = 0;
            foreach (List<int> line in GasLines.Of(f.Soft))
                foreach (int i in line)
                {
                    // (it may be drawn narrower where it turns end on, and goes out there)
                    light += f.Soft.Colours[i].a;
                    if (GasLines.Half(f.Soft, i) < 0.3 * SkyGas.Finest * f.Soft.Positions[i].Length) fine += f.Soft.Colours[i].a;
                }
            Check.True(fine < 0.004 * light, "from " + away + " " + fine / light + " of its gas is in lines too fine to be shown");
            for (double x = -0.785; x < 0.8; x += 0.03)
                for (double y = -0.785; y < 0.8; y += 0.03) all += f.Light(x, y);
            if (first == 0) first = all;
            Check.True(all > 0.6 * first && all < 1.5 * first, "from " + away + " it gives " + all / first + " of the light it gives from near by");
        }
    }

    // It is worked out anew for each picture, beside all the two stars throw off.
    public static void ItTakesLittleDrawing()
    {
        foreach (double[] side in Sides)
        {
            Seen f = new Seen(side[0], side[1], 2.5, 40);
            int points = f.Shell.Positions.Count + f.Soft.Positions.Count;
            Check.True(points > 1000 && points < 7000, From(side) + points + " points");
        }
    }

    // The clots in its shell are worked out for a whole ring at a time, which takes far less. They have to be the same clots, and to go round without a seam.
    public static void ARingOfItsGasIsThePatternItself()
    {
        Random random = new Random(5);
        for (int i = 0; i < 4000; i++)
        {
            int cells = random.Next(1, 12), at = random.Next(0, 40);
            double x = (random.NextDouble() - 0.5) * 4000, v = i % 4 == 0 ? i / 4 % 65 / 64.0 : random.NextDouble();
            double[] rows = new double[at + 3 * cells];
            SkyNoise.Rows(x, cells, rows, at);
            double ring = SkyNoise.Round(rows, at, v, cells), whole = SkyNoise.Loop(x, v, cells, 2);
            Check.True(Math.Abs(ring - whole) < 1e-12, cells + " cells round, " + v + " of the way, at " + x + ": " + ring + " in place of " + whole);
            if (at > 0) Check.True(rows[at - 1] == 0, "wrote before its own place");
        }
    }

    // Wherever the camera is, in the middle of it too, and however close the two stars stand, there is nothing in it that is not a number.
    public static void NothingInItIsNotANumber()
    {
        Vec3d along = new Vec3d(0.6, 0.3, 0.7).Normalized;
        foreach (double x in new[] { 0.0, 0.2, 0.56, 0.5600001, 0.6, 0.9, 1, 3 })
            foreach (double beside in new[] { 0.0, 1e-9, 0.1, 0.3 })
                foreach (double apart in new[] { Apart, 1e3, 1e-3, 0 })
                {
                    Vec3d strong = (along * -x + Vec3d.Cross(along, new Vec3d(0, 1, 0)).Normalized * beside) * apart;
                    RecordingMesh shell = new RecordingMesh(), soft = new RecordingMesh();
                    SkyActivity.Shock(shell, soft, strong, One, strong + along * apart, Two, Tint, 40, 1f);
                    Check.True(apart > 0 || shell.Positions.Count + soft.Positions.Count == 0, "two stars in one place have a front");
                    foreach (RecordingMesh m in new[] { shell, soft })
                        for (int i = 0; i < m.Positions.Count; i++)
                        {
                            Rgba c = m.Colours[i];
                            Check.True(!m.Positions[i].IsBad && !float.IsNaN(m.Us[i] + m.Vs[i] + c.r + c.g + c.b) && c.a >= 0 && c.a <= 1,
                                       "from " + x + " along and " + beside + " beside it, " + apart + " m apart: point " + i);
                        }
                }
        // and with the camera in its very middle, to the last digit
        const double Whole = 4294967296;
        RecordingMesh here = new RecordingMesh(), gas = new RecordingMesh();
        SkyActivity.Shock(here, gas, new Vec3d(0, 0, -(Whole * 0.56)), One, new Vec3d(0, 0, Whole - Whole * 0.56), Two, Tint, 40, 1f);
        Check.True(here.Positions.Exists(p => p.Length == 0), "no corner of its shell is where the camera is");
        for (int i = 0; i < here.Us.Count; i++) Check.True(!float.IsNaN(here.Us[i] + here.Colours[i].a), "in its very middle: corner " + i);
        for (int i = 0; i < gas.Us.Count; i++) Check.True(!gas.Positions[i].IsBad && !float.IsNaN(gas.Colours[i].a), "in its very middle: point " + i);
        RecordingMesh none = new RecordingMesh();
        SkyActivity.Shock(none, none, new Vec3d(0, 0, 1e10), One, new Vec3d(Apart, 0, 1e10), Two, Tint, 40, 0f);
        Check.True(none.Positions.Count == 0, "drew something that does not show");
    }
}
