using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using PhoenixSky;
using PhoenixTex;

// What plays over a star's face and round its edge, a magnetar's field, and the gas between close pairs.
public static class ActivityTests
{
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    const double Radius = 1e9;
    static readonly string[] Faced = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "dwarf" };

    static Vec3d At(double radiiAway) { return new Vec3d(0.1, -0.05, 1).Normalized * (radiiAway * Radius); }

    static GlowStyle Style(string kind) { return GlowStyles.For(kind, "PHA_" + kind); }

    static void Sound(RecordingMesh m, string what)
    {
        for (int i = 0; i < m.Positions.Count; i++)
        {
            Vec3d p = m.Positions[i];
            Rgba c = m.Colours[i];
            Check.True(!p.IsBad, what + " point " + i);
            Check.True(c.a >= 0 && c.a <= 1 && c.r >= 0 && c.g >= 0 && c.b >= 0 && !float.IsNaN(c.r + c.g + c.b), what + " colour " + i);
            Check.True(!float.IsNaN(m.Us[i] + m.Vs[i]), what + " uv " + i);
        }
        foreach (int[] q in m.Quads)
            foreach (int i in q) Check.True(i >= 0 && i < m.Positions.Count, what + " index " + i);
    }

    // everything that plays on one star, seen from "away" radii
    static RecordingMesh[] Star(string kind, double away, double seconds, float strength)
    {
        GlowStyle s = Style(kind);
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyActivity.Halo(m[0], At(away), Radius, s, Gold, seconds, strength);
        SkyActivity.Fringe(m[1], At(away), Radius, s, Gold, seconds, strength);
        SkyActivity.Boil(m[2], At(away), Pole, Radius, s, Gold, seconds, strength);
        SkyActivity.Arches(m[3], At(away), Pole, Radius, s, Gold, seconds, strength);
        SkyActivity.Flares(m[4], At(away), Pole, Radius, s, Gold, seconds, strength);
        return m;
    }

    public static void EveryKindStaysSoundFromAnywhere()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 0.5, 1.0, 1.005, 1.05, 1.3, 3, 20, 500, 1e7 })
                foreach (double t in new[] { 0.0, 7.3, 4000.5 })
                    foreach (RecordingMesh m in Star(kind, away, t, 1f)) Sound(m, kind + " from " + away);
    }

    public static void NoStrengthNoActivity()
    {
        foreach (RecordingMesh m in Star("yellow", 3, 5, 0f)) Check.True(m.Positions.Count == 0, "drew with no strength");
    }

    // Where it lies over the face it lies over all of it. Flat pieces that are too large dip into the ball between their corners, and of all that
    // light only a thin bright circle was left along each row of them.
    public static void TheLightOverAFaceIsNotSunkIntoIt()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 2.0, 6, 20, 150 })
            {
                RecordingMesh m = Star(kind, away, 3, 1f)[0];
                Vec3d toEye = At(away).Normalized * -1;
                foreach (Vec3d v in m.Positions)                                         // it lies close over the face as far as one can see round it
                    if (Vec3d.Dot(v - At(away), toEye) > 1.01 * Radius / away) Check.Near((v - At(away)).Length / Radius, 1.004, 1e-6);
                int over = 0;
                foreach (int[] q in m.Quads)
                    foreach (int[] t in new[] { new[] { q[0], q[2], q[1] }, new[] { q[1], q[2], q[3] } })
                    {
                        Vec3d a = m.Positions[t[0]] - At(away), b = m.Positions[t[1]] - At(away), c = m.Positions[t[2]] - At(away);
                        if (Math.Max(a.Length, Math.Max(b.Length, c.Length)) > 1.005 * Radius) continue;         // round the star
                        over++;
                        foreach (Vec3d p in new[] { (a + b) * 0.5, (b + c) * 0.5, (c + a) * 0.5, (a + b + c) * (1.0 / 3) })
                            Check.True(p.Length > 1.002 * Radius, kind + " from " + away + ": the light over its face goes down to " + p.Length / Radius + " radii, and the ball is painted at 1.002");
                    }
                Check.True(over > 500, kind + " has light over its face: " + over);
            }
    }

    public static void TheHaloHugsTheEdgeAndFadesToNothing()
    {
        foreach (string kind in Faced)
        {
            RecordingMesh m = Star(kind, 4, 3, 1f)[0];
            Check.True(m.Positions.Count > 0, kind + " has a halo");
            Vec3d centre = At(4);
            double limb = Math.Asin(1.0 / 4), widest = 0;
            for (int i = 0; i < m.Positions.Count; i++)
            {
                double a = RecordingMesh.Angle(m.Positions[i], centre);
                widest = Math.Max(widest, a);
                if (a > Math.Atan(2.8 / 4)) Check.True(false, kind + " halo reaches " + a / limb + " limbs out");
            }
            Check.True(widest > limb * 1.2, kind + " halo spills past the edge");
            for (int i = 0; i < m.Positions.Count; i++)
                if (RecordingMesh.Angle(m.Positions[i], centre) > widest * 0.999) Check.Near(m.Colours[i].a, 0, 1e-6);
        }
    }

    public static void TheFringeOnlyShowsOnALargeDisk()
    {
        Check.True(Star("yellow", 4, 1, 1f)[1].Positions.Count > 1000, "close: jets on the limb");
        Check.True(Star("yellow", 2000, 1, 1f)[1].Positions.Count == 0, "far: none");
        Check.True(Star("dwarf", 4, 1, 1f)[1].Positions.Count == 0, "a white dwarf has none");
        double limb = Math.Asin(1.0 / 4);
        foreach (Vec3d p in Star("yellow", 4, 1, 1f)[1].Positions)
        {
            double a = RecordingMesh.Angle(p, At(4)) / limb;
            Check.True(a > 0.98 && a < 1.10, "the fringe stays at the limb, found " + a);
        }
    }

    public static void TheNetworkCoversTheNearSideAndCreeps()
    {
        foreach (string kind in Faced)
        {
            GlowStyle s = Style(kind);
            Check.True(s.Surface != SkySurface.None && s.Boil > 0 && s.Bloom > 0, kind + " boils and blooms");
            RecordingMesh m = Star(kind, 3, 2, 1f)[2], later = Star(kind, 3, 60, 1f)[2];
            Check.True(m.Positions.Count > 0, kind + " has a network");
            foreach (Vec3d p in m.Positions)
                Check.True(RecordingMesh.Angle(p, At(3)) <= Math.Asin(1.004 / 3) + 1e-9, kind + " network leaves the disk");
            bool moved = false;
            for (int i = 0; i < m.Positions.Count && !moved; i++) moved = (m.Positions[i] - later.Positions[i]).Length > Radius * 0.01;
            Check.True(moved, kind + " network stands still");
        }
    }

    public static void ArchesStandClearOfTheFaceAndNeverShowThroughIt()
    {
        foreach (string kind in new[] { "yellow", "orange", "ember", "red" })
        {
            int drawn = 0;
            // from all round: a low arch seen side-on is the one whose glow could sink into the star
            for (double t = 0; t < 400; t += 2.3)
            {
                Vec3d from = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * (2.5 * Radius);
                RecordingMesh m = new RecordingMesh();
                SkyActivity.Arches(m, from, Pole, Radius, Style(kind), Gold, t, 1f);
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    if (m.Vs[i] != 0.5f) continue;                  // the glow they stand in has its own test
                    double out_ = (m.Positions[i] - from).Length / Radius;
                    if (!(out_ > 0.99 && out_ < 1.9)) Check.True(false, kind + " arch at " + out_ + " radii, at " + t);
                    drawn++;
                }
            }
            Check.True(drawn > 100, kind + " never shows an arch");
        }
        Check.True(Star("hot", 2.5, 4, 1f)[3].Positions.Count == 0, "no spots, no arches");
    }

    // A glow over a spot group faces the camera, and near the star's edge the ball cut through it: half of it was missing,
    // along a hard line. No part of one may lie behind the star's face.
    public static void TheBallNeverCutsAGlowInTwo()
    {
        foreach (string kind in new[] { "yellow", "ember" })
        {
            int glows = 0;
            for (double t = 0; t < 200; t += 1.7)
            {
                Vec3d from = new Vec3d(Math.Cos(t), 0.4 * Math.Sin(3.1 * t), Math.Sin(t)).Normalized * ((1.2 + 4 * (t % 1)) * Radius);
                RecordingMesh m = new RecordingMesh();
                SkyActivity.Arches(m, from, Pole, Radius, Style(kind), Gold, t, 1f);
                SkyActivity.Flares(m, from, Pole, Radius, Style(kind), Gold, t, 1f);
                m = GasLines.Part(m, false);
                foreach (int[] q in m.Quads)
                {
                    if (m.Vs[q[0]] == 0.5f) continue;               // a piece of an arch
                    glows++;
                    for (int i = 0; i <= 8; i++)
                        for (int j = 0; j <= 8; j++)
                        {
                            Vec3d p = m.Positions[q[0]] + (m.Positions[q[1]] - m.Positions[q[0]]) * (i / 8.0) + (m.Positions[q[2]] - m.Positions[q[0]]) * (j / 8.0);
                            Vec3d way = p.Normalized;
                            double along = Vec3d.Dot(way, from), inside = Radius * Radius - (from.Length * from.Length - along * along);
                            Check.True(inside < 0 || p.Length < along - Math.Sqrt(inside), kind + "'s glow lies behind the face at " + t);
                        }
                }
            }
            Check.True(glows > 100, kind + " glows: " + glows);
        }
    }

    // The same for a blaze's ribbons: they face the camera, and away from the middle of the face one long side of each sank into the ball. What was left of
    // it ended along a hard edge. (The ball is painted at 1.002 radii.)
    public static void TheBallNeverCutsABlazeLengthwise()
    {
        foreach (string star in new[] { "red R2", "ember M2", "yellow Y1", "carbon C1", "orange K1" })
        {
            GlowStyle s = GlowStyles.For(star.Split(' ')[0], "PHA_" + star.Split(' ')[1]);
            Vec3d east, front;
            SkySurface.Frame(Pole, out east, out front);
            int seen = 0;
            for (double t = 0; t < 1500; t += 2.3)
                for (int g = 0; g < SkySurface.SpotGroups(s); g++)
                {
                    if (SkyActivity.FlareEnvelope(s, g, t) < 0.4) continue;
                    double latitude, longitude, size;
                    SkySurface.SpotPlace(s, g, t, out latitude, out longitude, out size);
                    Vec3d up = SkySurface.Direction(Pole, east, front, latitude, longitude), one = Vec3d.Cross(up, new Vec3d(0.3, 0.2, 1)).Normalized, two = Vec3d.Cross(up, one);
                    foreach (double turn in new[] { 0.0, 0.35, 0.8, 1.15 })
                    {
                        Vec3d centre = (up * Math.Cos(turn) + (one * Math.Cos(2.4 * t) + two * Math.Sin(2.4 * t)) * Math.Sin(turn)) * (-6 * Radius);
                        RecordingMesh m = new RecordingMesh();
                        SkyActivity.Flares(m, centre, Pole, Radius, s, Gold, t, 1f);
                        double hidden = GasLines.Hidden(m, centre, 1.002 * Radius);
                        Check.True(hidden < 0.01, star + " at " + t + ", " + turn + " radians from the middle of its face: the ball hides " + hidden + " of the light of its flares");
                        seen++;
                    }
                }
            Check.True(seen > 100, star + " blazes seen: " + seen);
        }
    }

    // Over a spot group stands a fan of many fine arcs, not a few thick hoops. (There are broad ones among them, but faint: the gas the fine ones run
    // in, and those that reach over all the others. All of them fine and bright, they were a wire cage.)
    public static void ManyFineArcsStandOverEachSpotGroup()
    {
        foreach (string kind in new[] { "yellow", "orange", "ember" })
        {
            // (stars whose spots stand close together: between spots far apart even the fine ones are broad)
            GlowStyle s = GlowStyles.For(kind, kind == "yellow" ? "PHA_Y2" : kind == "orange" ? "PHA_K2" : "PHA_M4");
            RecordingMesh m = null;
            List<List<int>> arcs = new List<List<int>>();
            for (double t = 40; t < 1000; t += 60)          // (when most of its groups are on this side)
            {
                RecordingMesh now = new RecordingMesh();
                SkyActivity.Arches(now, At(3), Pole, Radius, s, Gold, t, 1f);
                List<List<int>> seen = now.Ribbons().FindAll(r => r.Count > 8);
                if (seen.Count > arcs.Count) { m = now; arcs = seen; }
            }
            List<List<int>> fine = arcs.FindAll(r => r.All(i => 2 * GasLines.Half(m, i) < 0.017 * Radius));
            Check.True(arcs.Count >= 8 * SkySurface.SpotGroups(s), kind + ": " + arcs.Count + " arcs over " + SkySurface.SpotGroups(s) + " groups");
            Check.True(fine.Count > 0.35 * arcs.Count && fine.Count < 0.6 * arcs.Count, kind + ": " + fine.Count + " of " + arcs.Count + " arcs are fine ones");
            float bright = fine.Max(r => GasLines.Most(m, r)), broad = arcs.FindAll(r => !fine.Contains(r)).Max(r => GasLines.Most(m, r));
            Check.True(broad > 0 && broad < 0.75f * bright, kind + "'s broad arcs show up to " + broad + ", its fine ones " + bright);
            // (over a dark spot a foot at full light was a straight cut)
            foreach (List<int> arc in arcs)
                Check.True(m.Colours[arc[0]].a < 0.002 && m.Colours[arc[arc.Count - 1]].a < 0.002, kind + "'s arcs end at " + m.Colours[arc[0]].a + " and " + m.Colours[arc[arc.Count - 1]].a);
        }
    }

    // Where the spots of a group lie far apart, as on a swollen cool star, the arcs between them are long, and as fine as those between near ones they
    // were rings of wire. A long arc is broader.
    public static void NoArcOverSpotsIsAsThinAsWire()
    {
        foreach (string star in new[] { "carbon C1", "red R2", "red R3", "ember M3", "orange K1", "orange K3", "yellow Y1" })
        {
            GlowStyle s = GlowStyles.For(star.Split(' ')[0], "PHA_" + star.Split(' ')[1]);
            int all = 0;
            double worst = 0;
            for (double t = 40; t < 2000; t += 130)
            {
                RecordingMesh m = new RecordingMesh();
                SkyActivity.Arches(m, At(3), Pole, Radius, s, Gold, t, 1f);
                foreach (List<int> arc in m.Ribbons().FindAll(r => r.Count > 8))
                {
                    double length = 0;
                    for (int i = 1; i < arc.Count; i++) length += (GasLines.Middle(m, arc[i]) - GasLines.Middle(m, arc[i - 1])).Length;
                    worst = Math.Max(worst, length / arc.Max(i => GasLines.Half(m, i)));
                    all++;
                }
            }
            Check.True(all > 50 && worst < 60, star + ": of " + all + " arcs the thinnest is " + worst + " times as long as half its breadth");
        }
    }

    static Vec3d Middle(RecordingMesh m, int pair) { return (m.Positions[pair] + m.Positions[pair + 1]) * 0.5; }

    // The gas of the flare of one spot group, "age" seconds after it began, seen from above it; the way out of the star there
    static RecordingMesh FlareAt(GlowStyle s, int group, double age, out Vec3d centre, out Vec3d out_, out double size, out double t)
    {
        double start = 20;
        while (!(SkyActivity.FlareEnvelope(s, group, start) < 0.02 && SkyActivity.FlareEnvelope(s, group, start + 0.02) > SkyActivity.FlareEnvelope(s, group, start)))
            start += 0.01;
        t = start + age;
        double latitude, longitude;
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        SkySurface.SpotPlace(s, group, t, out latitude, out longitude, out size);
        out_ = SkySurface.Direction(Pole, east, front, latitude, longitude);
        centre = out_ * (-3 * Radius);
        RecordingMesh gas = new RecordingMesh();
        SkyActivity.Flares(gas, centre, Pole, Radius, s, Gold, t, 1f);
        return gas;
    }

    // Where on the star's face a thing is seen that is drawn before all of the star, and how much smaller it is drawn there than it is.
    static Vec3d OnFace(Vec3d p, Vec3d centre, out double smaller)
    {
        Vec3d way = p.Normalized;
        double along = Vec3d.Dot(way, centre);
        Vec3d at = way * (along - Math.Sqrt(Math.Max(0, Radius * Radius - (centre.Length * centre.Length - along * along))));
        smaller = p.Length / at.Length;
        return at;
    }

    static Vec3d OnFace(Vec3d p, Vec3d centre)
    {
        double smaller;
        return OnFace(p, centre, out smaller);
    }

    static double HalfOnFace(RecordingMesh m, int i, Vec3d centre)
    {
        double smaller;
        OnFace(Middle(m, i), centre, out smaller);
        return GasLines.Half(m, i) / smaller;
    }

    // The ribbons of a blaze lie flat on the face. Seen from low over it they are narrower where they run across the line of sight, and as broad as ever
    // where they run along it; as strips that stand up from the face they would look like walls of light.
    public static void ABlazesRibbonsLieFlat()
    {
        foreach (string name in new[] { "PHA_M2", "PHA_M3", "PHA_M4" })
        {
            GlowStyle s = GlowStyles.For("ember", name);
            Vec3d centre, up;
            double size, t;
            FlareAt(s, 0, 0.6, out centre, out up, out size, out t);
            centre = up * (-9 * Radius);
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Flares(m, centre, Pole, Radius, s, Gold, t, 1f);
            Func<RecordingMesh, Vec3d, List<int>> first = (mesh, c) => mesh.Ribbons().Find(r => r.Count > 15 && RecordingMesh.Angle(OnFace(Middle(mesh, r[r.Count / 2]), c) - c, up) < 5 * size);
            List<int> above = first(m, centre);
            Vec3d along = OnFace(Middle(m, above[18]), centre) - OnFace(Middle(m, above[8]), centre);
            along = (along - up * Vec3d.Dot(along, up)).Normalized;
            Vec3d[] ways = { Vec3d.Cross(up, along), along };
            double[] broad = new double[2];
            for (int k = 0; k < 2; k++)
            {
                Vec3d low = (up * Math.Cos(0.95) + ways[k] * Math.Sin(0.95)) * (-9 * Radius);
                RecordingMesh n = new RecordingMesh();
                SkyActivity.Flares(n, low, Pole, Radius, s, Gold, t, 1f);
                List<int> now = first(n, low);
                // (what would be finer than can be shown is dimmer instead: how broad it is, times how bright)
                for (int i = 8; i < 18; i++) broad[k] += HalfOnFace(n, now[i], low) * n.Colours[now[i]].a / (HalfOnFace(m, above[i], centre) * m.Colours[above[i]].a) / 10;
            }
            Check.True(broad[0] > 0.3 && broad[0] < 0.7, name + ": where it runs across, a ribbon is seen " + broad[0] + " as broad as from above");
            Check.True(broad[1] > 0.75 && broad[1] < 1.1, name + ": where it runs along, a ribbon is seen " + broad[1] + " as broad as from above");
        }
    }

    // A flare lights two torn ribbons on the face, one either side of the line between the spots, which drift apart as it
    // dies; low loops stand from one to the other once it has got going. As rows of round patches it looked like pills. (A ribbon is a broad soft line
    // with three finer ones straying in it.)
    public static void AFlareIsTwoRibbonsThatDriftApartAndLoopsBetweenThem()
    {
        foreach (string name in new[] { "PHA_M2", "PHA_M3", "PHA_M4" })
        {
            GlowStyle s = GlowStyles.For("ember", name);
            double[] apart = new double[2];
            int[] loops = new int[2];
            for (int look = 0; look < 2; look++)
            {
                Vec3d centre, out_;
                double size, t;
                RecordingMesh m = FlareAt(s, 0, look == 0 ? 0.4 : 2.6, out centre, out out_, out size, out t);
                Sound(m, "flare");
                List<List<int>> flat = m.Ribbons().FindAll(r => r.Count > 15 && RecordingMesh.Angle(OnFace(Middle(m, r[r.Count / 2]), centre) - centre, out_) < 5 * size);
                Check.True(flat.Count == 8, name + ": " + flat.Count + " lines lie on the face, " + (look == 0 ? "at first" : "later"));
                foreach (List<int> r in flat)
                    Check.True(r.All(i => HalfOnFace(m, i, centre) < 0.4 * size * Radius), name + "'s ribbons are up to " + r.Max(i => HalfOnFace(m, i, centre)) / size / Radius + " spots broad to either side");
                List<List<int>> over = m.Ribbons().FindAll(r => r.Count <= 15 && RecordingMesh.Angle(Middle(m, r[r.Count / 2]) - centre, out_) < 5 * size
                                                                && r.Any(i => (Middle(m, i) - centre).Length > 1.01 * Radius));
                loops[look] = over.Count;
                // (they end where the ribbons are: at their full light they were the rungs of a ladder)
                foreach (List<int> r in over.FindAll(r => r.Count > 4))
                    Check.True(m.Colours[r[0]].a < 0.002 && m.Colours[r[r.Count - 1]].a < 0.002, name + "'s loops end at " + m.Colours[r[0]].a + " and " + m.Colours[r[r.Count - 1]].a);
                for (int i = 6; i < 20; i++)
                    apart[look] += flat[4].Min(j => (OnFace(Middle(m, j), centre) - OnFace(Middle(m, flat[0][i]), centre)).Length) / Radius / size / 14;
            }
            Check.True(apart[1] > apart[0] + 0.3, name + " ribbons " + apart[0] + " then " + apart[1] + " spots apart");
            Check.True(loops[1] >= loops[0] + 8, name + " loops " + loops[0] + " then " + loops[1]);      // (a neighbour may flare too)
        }
    }

    public static void FlaresBlazeUpAndDieAway()
    {
        GlowStyle s = Style("ember");
        double low = 1, high = 0, rise = 0, previous = SkyActivity.FlareEnvelope(s, 0, 0);
        for (double t = 0.1; t < 120; t += 0.1)
        {
            double e = SkyActivity.FlareEnvelope(s, 0, t);
            Check.True(e >= 0 && e <= 1, "envelope " + e);
            low = Math.Min(low, e); high = Math.Max(high, e);
            rise = Math.Max(rise, e - previous);
            previous = e;
        }
        Check.True(low < 0.05 && high > 0.9, "from " + low + " to " + high);
        Check.True(rise > 0.1, "rises sharply");
    }

    // a spot group in full blaze is carried over the star's edge now and then: its light sinks, it is not switched off
    public static void AFlareSinksBehindTheEdgeWithoutABlink()
    {
        foreach (string name in new[] { "PHA_M2", "PHA_M3", "PHA_M4", "PHA_K3" })
            foreach (double away in new[] { 2.5, 9 })
            {
                GlowStyle s = GlowStyles.For(name == "PHA_K3" ? "orange" : "ember", name);
                double last = 0;
                RecordingMesh was = null;
                for (double t = 5395; t < 5495; t += 1.0 / 30)
                {
                    RecordingMesh all = new RecordingMesh();
                    SkyActivity.Flares(all, At(away), Pole, Radius, s, Gold, t, 1f);
                    RecordingMesh glows = GasLines.Part(all, false), lines = GasLines.Part(all, true);
                    double light = 0;
                    for (int i = 0; i < glows.Colours.Count; i += 4) light += glows.Colours[i].a;
                    Check.True(last - light < 0.06, name + " from " + away + " loses " + (last - light) + " of its light at once, at " + t);
                    last = light;
                    string wrong = was == null ? null : GasLines.Blinks(was, lines, 0.05 * Radius, 0.08);
                    if (wrong != null) Check.True(false, name + " from " + away + ", at " + t + ": " + wrong);
                    was = lines;
                }
            }
    }

    // arches and field lines have the same points whether they are hidden or not, so each can be followed
    public static void ArchesAndFieldLinesGoBehindTheStarWithoutABlink()
    {
        foreach (string kind in new[] { "yellow", "ember", "magnetar" })
        {
            GlowStyle s = Style(kind);
            RecordingMesh was = null;
            // a magnetar turns in 3.76 s, and its lines sweep past the star many times faster than any arch moves
            double lasts = kind == "magnetar" ? 0.6 : 8, step = kind == "magnetar" ? 0.001 : 1.0 / 60;
            for (double t = 30; t < 30 + lasts; t += step)
            {
                RecordingMesh m = new RecordingMesh();
                if (kind == "magnetar") SkyActivity.Magnet(m, m, At(6), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, t, 1f);
                else SkyActivity.Arches(m, At(3), Pole, Radius, s, Gold, t, 1f);
                if (was != null)
                {
                    Check.True(was.Colours.Count == m.Colours.Count, kind + " keeps its points: " + was.Colours.Count + " then " + m.Colours.Count + " at " + t);
                    for (int i = 0; i < m.Colours.Count; i++)
                        if (Math.Abs(was.Colours[i].a - m.Colours[i].a) >= 0.1)
                            Check.True(false, kind + " steps by " + (m.Colours[i].a - was.Colours[i].a) + " at " + t);
                }
                was = m;
            }
        }
    }

    public static void AMagnetarsFieldTurnsAndItsBeamsReachFar()
    {
        GlowStyle s = Style("magnetar");
        RecordingMesh a = new RecordingMesh(), b = new RecordingMesh();
        SkyActivity.Magnet(a, a, At(300), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
        SkyActivity.Magnet(b, b, At(300), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.9, 1f);
        Sound(a, "magnetar");
        Sound(b, "magnetar later");
        double far = 0;
        foreach (Vec3d p in a.Positions) far = Math.Max(far, (p - At(300)).Length / Radius);
        Check.True(far > 200 && far < 600, "reaches " + far + " radii");
        Check.True(a.Positions.Count < 20000, "points " + a.Positions.Count);
        bool moved = false;
        for (int i = 0; i < Math.Min(a.Positions.Count, b.Positions.Count) && !moved; i++) moved = (a.Positions[i] - b.Positions[i]).Length > Radius;
        Check.True(moved, "the field stands still");
        // and from inside it
        foreach (double away in new[] { 1.02, 4, 20 })
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Magnet(m, m, At(away), Pole, Pole, Radius, s, Gold, 2, 1f);
            Sound(m, "magnetar from " + away);
        }
    }

    // The field itself is only a faint line; what shows is the thin gas held along it, broad and uneven, brightest low down
    public static void AMagnetarHoldsSheetsOfGasAlongItsField()
    {
        GlowStyle s = Style("magnetar");
        RecordingMesh gas = new RecordingMesh(), lines = new RecordingMesh();
        SkyActivity.Magnet(gas, lines, At(60), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
        List<List<int>> sheets = gas.Ribbons();
        Check.True(sheets.Count > 14, "sheets of gas: " + sheets.Count);
        double wide = 0, thin = 0, bright = 0, line = 0;
        foreach (int[] q in gas.Quads)
        {
            wide = Math.Max(wide, (gas.Positions[q[1]] - gas.Positions[q[0]]).Length);
            bright = Math.Max(bright, gas.Colours[q[0]].a);
        }
        for (int i = 0; i + 1 < lines.Positions.Count - 320; i += 2)        // the beams come last
        {
            thin = Math.Max(thin, (lines.Positions[i + 1] - lines.Positions[i]).Length);
            line = Math.Max(line, lines.Colours[i].a);
        }
        Check.True(wide > 3 * thin, "sheets " + wide / Radius + " and lines " + thin / Radius + " radii wide");
        Check.True(bright > 1.5 * line, "the gas is " + bright + " bright, the lines " + line);
    }

    public static void TheGlowRoundAMagnetarsBeamStaysWiderThanItsCore()
    {
        GlowStyle s = Style("magnetar");
        foreach (double away in new[] { 4.0, 40, 400 })
        {
            RecordingMesh m = new RecordingMesh();
            SkyActivity.Magnet(new RecordingMesh(), m, At(away), Pole, new Vec3d(1, 0, 0), Radius, s, Gold, 1.0, 1f);
            // the beams come last: at each pole a core strip and then the glow round it, 40 steps of two points each
            int first = m.Positions.Count - 320;
            for (int end = 0; end < 2; end++)
                for (int i = 0; i < 40; i++)
                {
                    int core = first + end * 160 + 2 * i, halo = core + 80;
                    double thin = (m.Positions[core + 1] - m.Positions[core]).Length, wide = (m.Positions[halo + 1] - m.Positions[halo]).Length;
                    Check.True(wide > 2.5 * thin, "from " + away + " radii, step " + i + ": the glow is " + wide / thin + " times the core");
                }
        }
    }

    public static void TheWindFrontStandsBetweenThePairAndBowsRoundTheWeaker()
    {
        Vec3d strong = new Vec3d(-2e9, 0, 3e10), weak = new Vec3d(2.5e9, 0, 3e10);
        RecordingMesh gas = new RecordingMesh(), sheet = new RecordingMesh();
        SkyActivity.Shock(sheet, gas, strong, 1.39e9, weak, 1.25e9, Gold, 3, 1f);
        foreach (RecordingMesh part in new[] { sheet, gas })
        {
            string what = part == gas ? "the gas of the front" : "the front";
            Sound(part, what);
            double lowest = 1e30, highest = -1e30;
            foreach (Vec3d p in part.Positions)
            {
                lowest = Math.Min(lowest, p.x);
                highest = Math.Max(highest, p.x);
            }
            Check.True(lowest > -2e9 + 2e9, what + ": clear of the stronger star, from " + lowest);
            // its tip is 56% of the way across (x = 5.2e8); it bows from there towards the weaker star
            Check.True(highest > 5.2e8 + 0.2 * 4.5e9, what + ": bends round the weaker one, to " + highest);
        }
    }

    // the pairs named in Stars.cfg exist, and each is set on the star that goes round the other
    public static void ClosePairsNameTheStarTheyGoRound()
    {
        Dictionary<string, CfgNode> bodies = ConfigTests.Bodies();
        int shocks = 0, feeds = 0;
        foreach (CfgNode n in ConfigTests.All("PHOENIX_STAR"))
            foreach (string key in new[] { "shockWith", "feeds" })
            {
                string other = n.Value(key);
                if (other == null) continue;
                Check.True(bodies.ContainsKey(other), "no body " + other);
                Check.True(bodies[n.Value("body")].Node("Orbit").Value("referenceBody") == other, n.Value("body") + " does not orbit " + other);
                if (key == "shockWith") shocks++; else feeds++;
            }
        Check.True(shocks == 1 && feeds == 1, "one of each, got " + shocks + " and " + feeds);
    }

    public static void TheNetworkPictureIsMostlyBlackWithBrightThreads()
    {
        Check.True(Array.IndexOf(StarFaces.Names, "Flecks") >= 0, "painted");
        Check.True(File.Exists(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Stars", "Flecks.png")), "on disk");
        double sum = 0, high = 0;
        int dark = 0;
        const int n = 4000;
        for (int i = 0; i < n; i++)
        {
            double x, y, z;
            PhoenixTex.Maps.Direction(i % 80, i / 80, 80, 50, out x, out y, out z);
            double v = StarFaces.Brightness("Flecks", x, y, z);
            sum += v;
            high = Math.Max(high, v);
            if (v < 0.05) dark++;
        }
        Check.True(sum / n < 0.3 && sum / n > 0.03, "mean " + sum / n);
        Check.True(high > 0.6 && dark > n / 3, "brightest " + high + ", dark " + (double)dark / n);
    }
}
