using System;
using System.Collections.Generic;
using PhoenixSky;

// The jets' look (2026-12-22): each lobe a cloud of puffs instead of one round ball, a spine that winds unevenly and
// shines in beads, an outline that pinches and swells, and gas filaments that fade where they are seen along their line
// (they showed as pink comets near the jet ends).
public static class JetLookTests
{
    const double Rs = 2.954e13;

    static Vec3d Sight { get { return new Vec3d(0.72776, -0.67816, 0.10228).Normalized; } }
    static Vec3d Axis { get { return SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)); } }
    static Vec3d Side { get { return Vec3d.Cross(Axis, Sight).Normalized; } }

    static RecordingMesh[] Jets(Vec3d hole)
    {
        RecordingMesh[] meshes;
        SkyLayers l = ShapeTests.Layers(out meshes);
        new SkyShapes(new SkyLook()).Jets(l, hole, hole.Normalized, Axis, Side, 3.0, 1f);
        return meshes;
    }

    static Vec3d Middle(RecordingMesh m, int[] q) { return (m.Positions[q[0]] + m.Positions[q[3]]) * 0.5; }

    // ---- seen from inside the disk ----

    static double Sum(RecordingMesh[] meshes, bool north, Vec3d hole)
    {
        double sum = 0;
        foreach (RecordingMesh m in meshes)
            for (int i = 0; i < m.Positions.Count; i++)
                if (Vec3d.Dot(m.Positions[i] - hole, Axis) > 0 == north) sum += m.Colours[i].a;
        return sum;
    }

    // Reported by a look round at 26 radii: the far jet ended in mid-sky. It is drawn over the disk as well there, and however
    // much of it is, both passes together have the light of one jet.
    public static void FromInsideTheDiskNeitherJetIsCutOff()
    {
        Vec3d across = Vec3d.Cross(Axis, Side).Normalized;
        double before = -1;
        for (double up = 0; up <= 0.3; up += 0.01)
        {
            // the eye a little to the south of the plane: the north jet is the far one
            Vec3d eye = (across * Math.Sqrt(1 - up * up) - Axis * up) * (28 * Rs), hole = eye * -1;
            double through = SkyShapes.ShowsThrough(up, 28);
            Check.True(before < 0 || through <= before && before - through < 0.2, "less of it, bit by bit: " + before + " to " + through + " at " + up);
            before = through;
            RecordingMesh[] whole, under, over;
            SkyShapes shapes = new SkyShapes(new SkyLook());
            shapes.Jets(ShapeTests.Layers(out whole), hole, hole.Normalized, Axis, Side, 3.0, 1f);
            SkyLayers back = ShapeTests.Layers(out under), front = ShapeTests.Layers(out over);
            shapes.Jets(back, hole, hole.Normalized, Axis, Side, 3.0, 1f, front, through);
            foreach (bool north in new[] { true, false })
            {
                double all = Sum(whole, north, hole), shown = Sum(under, north, hole) + Sum(over, north, hole);
                Check.True(all > 0 && Math.Abs(shown / all - 1) < 0.02, (north ? "the far" : "the near") + " jet has " + shown / all + " of its light at " + up);
            }
            if (up < 0.04) Check.True(Sum(under, true, hole) == 0, "all of the far jet is over the disk near its plane");
        }
        Check.True(before == 0, "none of it from well above");
        Check.True(SkyShapes.ShowsThrough(0, 100) == 0 && SkyShapes.ShowsThrough(0, 28) == 1, "only from inside the disk");
        Check.True(SkyShapes.ShowsThrough(double.NaN, 28) == 0 && SkyShapes.ShowsThrough(0, double.NaN) == 0, "as before where the place is not known");
    }

    // Another renderer leaves its depth all over the region round the hole. What goes over it from in there lies nearer than
    // that, and from the eye it is all where it was.
    public static void OverTheDiskTheJetsLieNearerButLookTheSame()
    {
        Vec3d across = Vec3d.Cross(Axis, Side).Normalized;
        foreach (double radii in new[] { 15.0, 28, 49 })
        {
            Vec3d eye = (across * Math.Sqrt(1 - 0.02 * 0.02) - Axis * 0.02) * (radii * Rs), hole = eye * -1;
            RecordingMesh[] none, usual, laid;
            SkyShapes shapes = new SkyShapes(new SkyLook());
            SkyLayers back = ShapeTests.Layers(out none);
            shapes.Jets(back, hole, hole.Normalized, Axis, Side, 3.0, 1f, ShapeTests.Layers(out usual), 1);
            shapes.Jets(back, hole, hole.Normalized, Axis, Side, 3.0, 1f, ShapeTests.Layers(out laid), 1, SkyShapes.InTheDisk(radii));
            int points = 0;
            for (int m = 0; m < usual.Length; m++)
            {
                Check.True(usual[m].Positions.Count == laid[m].Positions.Count && usual[m].Quads.Count == laid[m].Quads.Count, "the same pieces");
                for (int i = 0; i < usual[m].Positions.Count; i++)
                {
                    Vec3d was = usual[m].Positions[i], now = laid[m].Positions[i];
                    points++;
                    Check.True((was.Normalized - now.Normalized).Length < 1e-9, "a point has moved to the side");
                    Check.True(now.Length < 0.0101 * Rs && now.Length > 1e11, "a point lies " + now.Length + " m off, from " + radii);
                    float a = usual[m].Colours[i].a, b = laid[m].Colours[i].a;
                    double from = (was - hole).Length / Rs;
                    Check.True(from > 8 ? a == b : b <= a, "its light at " + from + " radii from the hole: " + a + " to " + b);
                }
            }
            Check.True(points > 1000, points + " points");
        }
        Check.True(SkyShapes.InTheDisk(28) == 1 && SkyShapes.InTheDisk(76) == 0 && SkyShapes.InTheDisk(double.NaN) == 0, "only in there");
        // nothing that goes round a world in there may end up behind them
        Check.True(0.01 * Rs > 3 * ConfigTests.Bodies()["PHA_Crevane"].Node("Properties").Number("sphereOfInfluence"), "Crevane's own things are nearer still");
    }

    // ---- lobes ----

    public static void ALobeIsACloudOfPuffsReachingBackFromItsTip()
    {
        SkyLook look = new SkyLook();
        Vec3d hole = Sight * 3e20;                  // from Kerbin: both jets lie across the view
        RecordingMesh lobes = Jets(hole)[2];
        foreach (int sign in new[] { 1, -1 })
        {
            double length = sign > 0 ? look.NorthJet : look.SouthJet;
            List<double> along = new List<double>(), across = new List<double>();
            foreach (int[] q in lobes.Quads)
            {
                Vec3d c = Middle(lobes, q) - hole;
                double a = Vec3d.Dot(c, Axis) * sign;
                if (a <= 0) continue;
                along.Add(a / length);
                across.Add((c - Axis * Vec3d.Dot(c, Axis)).Length / length);
            }
            Check.True(along.Count >= 20, "a lobe of many puffs, got " + along.Count);
            double head = double.MinValue, back = double.MaxValue;
            foreach (double a in along) { head = Math.Max(head, a); back = Math.Min(back, a); }
            Check.True(head > 0.92 && head < 1.08, "its head is at the jet's tip: " + head);
            Check.True(head - back > 0.3, "its body reaches back towards the hole: " + (head - back));
            double front = 0, rear = 0;
            int fronts = 0, rears = 0;
            for (int i = 0; i < along.Count; i++)
                if (along[i] > head - 0.1) { front += across[i]; fronts++; }
                else if (along[i] < head - 0.2) { rear += across[i]; rears++; }
            Check.True(fronts > 2 && rears > 2 && rear / rears > front / fronts,
                       "swept back, wider behind its head: " + (front / Math.Max(1, fronts)) + " then " + (rear / Math.Max(1, rears)));
        }
    }

    // One puff of a lobe: a filled cloud, brightest within and lumpy. A bright shell round it would make a lobe of
    // dozens of puffs a heap of rings.
    public static void ALobePuffIsFilledAndLumpy()
    {
        double inner = 0, ring = 0;
        int inners = 0, rings = 0;
        List<double> middle = new List<double>();
        const int N = 160;
        for (int i = 0; i < N; i++)
            for (int j = 0; j < N; j++)
            {
                float u = (i + 0.5f) / N, v = (j + 0.5f) / N;
                double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y), a = SkyTextures.JetLobe(u, v);
                if (r < 0.25) { inner += a; inners++; }
                else if (r > 0.55 && r < 0.7) { ring += a; rings++; }
                if (r > 0.25 && r < 0.45) middle.Add(a);
            }
        inner /= inners;
        ring /= rings;
        Check.True(inner > 0.45, "a filled body: " + inner.ToString("F2") + " within");
        Check.True(ring < 0.5 * inner, "fading outwards with no shell: " + ring.ToString("F2") + " at two thirds out, " + inner.ToString("F2") + " within");
        double mean = 0, spread = 0;
        foreach (double a in middle) mean += a;
        mean /= middle.Count;
        foreach (double a in middle) spread += (a - mean) * (a - mean);
        spread = Math.Sqrt(spread / middle.Count);
        Check.True(spread > 0.18 * mean, "lumpy: " + spread.ToString("F3") + " about " + mean.ToString("F2"));
    }

    // how much a layer of round sprites lays on one direction: each one's alpha, falling to nothing at its rim
    static double Light(RecordingMesh m, Vec3d view)
    {
        double sum = 0;
        foreach (int[] q in m.Quads)
        {
            Vec3d c = Middle(m, q);
            double radius = (m.Positions[q[1]] - m.Positions[q[0]]).Length * 0.5 / c.Length, off = RecordingMesh.Angle(c, view);
            if (off < radius) sum += m.Colours[q[0]].a * (1 - off / radius);
        }
        return sum;
    }

    // From the worlds by the hole a lobe is seen down its jet, its puffs one behind another. Together they may not pile
    // up into a bright blob.
    public static void ALobeSeenDownItsJetDoesNotPileUp()
    {
        SkyLook look = new SkyLook();
        foreach (double lean in new[] { 0.0, 0.02, 0.05, 0.12 })
        {
            Vec3d camera = (Axis * -1 + Side * lean).Normalized * 5e15, hole = camera * -1;
            RecordingMesh lobes = Jets(hole)[2];
            Vec3d tip = hole + Axis * look.NorthJet, third = Vec3d.Cross(Axis, Side);
            double brightest = 0;
            for (int i = -8; i <= 8; i++)
                for (int j = -8; j <= 8; j++)
                    brightest = Math.Max(brightest, Light(lobes, (tip.Normalized + Side * (i * 0.012) + third * (j * 0.012)).Normalized));
            Check.True(brightest < 0.6, "seen down its jet the lobe adds up to " + brightest.ToString("F2"));
            Check.True(brightest > 0.05, "but it is still there: " + brightest.ToString("F2"));
        }
    }

    // ---- the spine ----

    public static void TheSpineWindsUnevenly()
    {
        SkyLook look = new SkyLook();
        Vec3d axis = new Vec3d(0, 1, 0), side = new Vec3d(1, 0, 0), third = Vec3d.Cross(axis, side).Normalized;
        double start = SkyShapes.DiskInnerRadii * look.HorizonRadius;
        List<double> turns = new List<double>(), reach = new List<double>();
        const double Step = 0.05;
        for (double folds = 4; folds <= 13; folds += Step)
        {
            JetSample s = SkyMath.JetAt(axis, side, start, look.SouthJet, start * Math.Exp(folds), look.Opening, look.Wobble, look.Collimation);
            Vec3d off = SkyShapes.Snake(s, axis, side, 7.0, 11.7);
            turns.Add(Math.Atan2(Vec3d.Dot(off, third), Vec3d.Dot(off, side)));
            reach.Add(off.Length / (s.HalfWidth * SkyShapes.SnakeShare));
        }
        // how fast it winds over each half fold
        List<double> pace = new List<double>();
        const int Window = 10;
        for (int i = 0; i + Window < turns.Count; i++)
        {
            double sum = 0;
            for (int k = i; k < i + Window; k++)
            {
                double step = turns[k + 1] - turns[k];
                while (step > Math.PI) step -= 2 * Math.PI;
                while (step < -Math.PI) step += 2 * Math.PI;
                sum += step;
            }
            pace.Add(sum / (Window * Step));
        }
        double slowest = double.MaxValue, quickest = 0, least = double.MaxValue, most = 0;
        foreach (double p in pace) { slowest = Math.Min(slowest, Math.Abs(p)); quickest = Math.Max(quickest, Math.Abs(p)); }
        foreach (double r in reach) { least = Math.Min(least, r); most = Math.Max(most, r); }
        Check.True(quickest > 1.6 * slowest, "its pace wanders: " + slowest.ToString("F2") + " to " + quickest.ToString("F2") + " radians a fold");
        Check.True(most > 1.8 * least, "and how far out it swings: " + least.ToString("F2") + " to " + most.ToString("F2"));
        Check.True(most < 1.6, "inside the jet: " + most.ToString("F2") + " of its usual reach");
        foreach (double p in pace) Check.True(p * pace[0] > 0, "it never winds back the other way");
    }

    public static void TheSpinesLightComesInBeadsThatFlowOut()
    {
        int dim = 0, bright = 0, n = 0;
        for (double f = 3; f < 13; f += 0.01)
        {
            double b = SkyShapes.Beads(f, 0, 3.1);
            Check.True(b >= 0 && b <= 1, "a share of the light: " + b);
            if (b < 0.25) dim++;
            if (b > 0.75) bright++;
            n++;
        }
        Check.True(dim > 0.2 * n && bright > 0.2 * n, "bright stretches and dim gaps: " + bright + " and " + dim + " of " + n);
        // ten seconds on, the same beads lie further out
        double bestShift = 0, best = double.MaxValue;
        for (double shift = -1.5; shift <= 1.5; shift += 0.01)
        {
            double sum = 0;
            for (double f = 4; f < 10; f += 0.02)
            {
                double d = SkyShapes.Beads(f + shift, 10, 3.1) - SkyShapes.Beads(f, 0, 3.1);
                sum += d * d;
            }
            if (sum < best) { best = sum; bestShift = shift; }
        }
        Check.True(bestShift > 0.2, "the beads flow out from the hole: moved " + bestShift.ToString("F2") + " folds");
        Check.True(Math.Abs(SkyShapes.Beads(6, 0, 3.1) - SkyShapes.Beads(6, 0, 11.7)) + Math.Abs(SkyShapes.Beads(8, 0, 3.1) - SkyShapes.Beads(8, 0, 11.7))
                   + Math.Abs(SkyShapes.Beads(10, 0, 3.1) - SkyShapes.Beads(10, 0, 11.7)) > 0.2, "the two jets bead differently");
    }

    // ---- the outline ----

    // A real jet pinches where it is focused again and swells between; launched as before, without a step anywhere, and
    // each jet its own way. JetAt takes no camera, so the shape is the same from every one.
    public static void JetsPinchAndSwellAlongTheirLength()
    {
        SkyLook look = new SkyLook();
        double start = SkyShapes.DiskInnerRadii * look.HorizonRadius, least = 9, most = 0, last = double.NaN, apart = 0;
        Vec3d axis = new Vec3d(0, 1, 0), side = new Vec3d(1, 0, 0);
        for (double folds = 0.2; folds < 13; folds += 0.02)
        {
            double d = start * Math.Exp(folds), plain = SkyMath.JetHalfWidth(d, start, look.Opening, look.Collimation);
            double north = SkyMath.JetAt(axis, side, start, look.NorthJet, d, look.Opening, look.Wobble, look.Collimation).HalfWidth / plain;
            double south = SkyMath.JetAt(axis, side, start, look.SouthJet, d, look.Opening, look.Wobble, look.Collimation).HalfWidth / plain;
            if (folds < 1) Check.Near(north, 1, 0.02);
            if (!double.IsNaN(last)) Check.True(Math.Abs(north - last) < 0.02, "no step at " + folds.ToString("F2"));
            last = north;
            least = Math.Min(least, north);
            most = Math.Max(most, north);
            apart = Math.Max(apart, Math.Abs(north - south));
        }
        Check.True(least < 0.88 && most > 1.12, "pinches and swells: " + least.ToString("F2") + " to " + most.ToString("F2"));
        Check.True(least > 0.7 && most < 1.3, "gently: " + least.ToString("F2") + " to " + most.ToString("F2"));
        Check.True(apart > 0.1, "each jet its own way: " + apart.ToString("F2"));
    }

    // ---- filaments ----

    // A filament is a chain of puffs. Seen along its line they all lay over one another: a pink head with a blue tail.
    public static void AFilamentSeenAlongItsLineFades()
    {
        SkyLook look = new SkyLook();
        SkyShapes shapes = new SkyShapes(look);
        for (int f = 0; f < SkyShapes.FilamentShapes.GetLength(0); f++)
        {
            double a = SkyShapes.FilamentShapes[f, 0] * Math.PI / 180, length = look.FilamentLength * SkyShapes.FilamentShapes[f, 1];
            Vec3d heading = (Side * Math.Cos(a) + Axis * Math.Sin(a) + Sight * SkyShapes.FilamentShapes[f, 2]).Normalized;
            Vec3d across = Vec3d.Cross(heading, Sight).Normalized;
            double endOn = Shown(shapes, heading * (0.05 * length), f), sideOn = Shown(shapes, across * (2 * length) - heading * (0.5 * length), f);
            Check.True(sideOn > 0.5, "filament " + f + " shows from its side: " + sideOn.ToString("F2"));
            Check.True(endOn < 0.4 * sideOn, "filament " + f + " fades seen along its line: " + endOn.ToString("F2") + " of " + sideOn.ToString("F2"));
        }
    }

    // the light of one filament's puffs (they are drawn in turn, the same number each)
    static double Shown(SkyShapes shapes, Vec3d hole, int filament)
    {
        RecordingMesh[] meshes;
        SkyLayers l = ShapeTests.Layers(out meshes);
        shapes.Filaments(l, hole, Axis, Side, Sight, 1f);
        RecordingMesh m = meshes[1];
        int each = m.Quads.Count / SkyShapes.FilamentShapes.GetLength(0);
        double sum = 0;
        for (int i = filament * each; i < (filament + 1) * each; i++) sum += m.Colours[m.Quads[i][0]].a;
        return sum;
    }
}
