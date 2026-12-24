using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// Stars that are not balls: flattened by their own turning, ringed with gas, drawn out by a partner.
public static class StarShapeTests
{
    const double Radius = 1e9;
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized;
    static readonly Rgba Blue = new Rgba(0.7f, 0.8f, 1f, 1f);

    static Dictionary<string, string> Stars()
    {
        Dictionary<string, string> stars = new Dictionary<string, string>();
        string file = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Stars.cfg");
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(file), "Stars.cfg").Nodes)
            if (n.Name == "PHOENIX_STAR" && n.Value("corona") != null) stars[n.Value("body")] = n.Value("corona");
        return stars;
    }

    public static void OnlyHotStarsAreOutOfRoundAndNoneFliesApart()
    {
        int shaped = 0, ringed = 0, drawn = 0;
        foreach (KeyValuePair<string, string> star in Stars())
        {
            StarBuild b = StarBuild.Of(star.Key);
            if (b == null) continue;
            shaped++;
            Check.True(star.Value == "hot" || star.Value == "blue" || star.Value == "white", star.Key + " is of kind " + star.Value + ": too slow a turner to be flat");
            Check.True(b.Flat >= 0 && b.Flat < 0.45, star.Key + " is flattened by " + b.Flat + ": it would fly apart");
            Check.True(b.Ring == 0 || b.Flat > 0.12, star.Key + " has a ring of gas, which only a very fast turner throws off");
            if (b.Ring > 0) ringed++;
            if (b.Pull > 0) drawn++;
        }
        Check.True(shaped == 11 && ringed == 3 && drawn == 3, shaped + " stars with a shape, " + ringed + " with a ring, " + drawn + " drawn out");
        Check.True(StarBuild.Of("PHA_K1") == null, "a slow star keeps its kind's shape");
    }

    public static void OnlyCloseStarsDrawEachOtherOut()
    {
        Dictionary<string, string> stars = Stars();
        string text = File.ReadAllText(Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Stars.cfg"));
        foreach (string body in stars.Keys)
        {
            StarBuild b = StarBuild.Of(body);
            if (b == null) continue;
            Check.True((b.Pull > 0) == (b.PulledBy != null), body + " is drawn out by someone");
            if (b.PulledBy == null) continue;
            Check.True(text.Contains("body = " + b.PulledBy) || text.Contains("name = " + b.PulledBy), body + "'s partner " + b.PulledBy + " is in the pack");
            bool pair = text.Contains("shockWith = " + b.PulledBy) || text.Contains("feeds = " + b.PulledBy) || text.Contains("shockWith = " + body);
            Check.True(pair, body + " and " + b.PulledBy + " are a close pair");
        }
    }

    // It is longest towards its partner, a little long on the far side, and round across: nowhere is it smaller than its ball, which the game draws
    public static void AStarIsDrawnOutTowardsItsPartner()
    {
        Check.Near(StarBuild.Drawn(1), 1, 1e-9);
        Check.True(StarBuild.Drawn(-1) > 0.2 && StarBuild.Drawn(-1) < 0.5, "the far side rises a little: " + StarBuild.Drawn(-1));
        Check.Near(StarBuild.Drawn(0), 0, 1e-9);
        double before = 0;
        for (int i = 0; i <= 100; i++)
        {
            double now = StarBuild.Drawn(i / 100.0);
            Check.True(now >= before && now - before < 0.12, "it rises smoothly");
            before = now;
        }
    }

    public static void ItsEdgeFollowsItsPartnerRound()
    {
        GlowStyle s = GlowStyles.For("blue", "PHA_X1b");
        Vec3d star = new Vec3d(0, 0, 8 * Radius), right = new Vec3d(1, 0, 0), up = new Vec3d(0, 1, 0);
        Func<Vec3d, double> edge = delegate(Vec3d aside) { return StarImpostor.Edge(s, star, Radius, up, (star * (1 / Radius) + aside).Normalized); };
        double alone = edge(right);
        Check.True(alone < 1.05, "nobody has said yet where its partner is: " + alone);
        s.PulledTo = right;
        Check.True(edge(right) > 1.3 && edge(right * -1) < 1.15 && edge(up) < 1.05, "towards it " + edge(right) + ", away " + edge(right * -1) + ", across " + edge(up));
        s.PulledTo = up;
        Check.True(edge(up) > 1.3 && edge(right) < 1.05, "it follows");
        s.PulledTo = new Vec3d(0, 0, 1);        // behind it: as round as a ball from here
        Check.True(edge(right) < 1.05 && edge(up) < 1.05, "end on it is round");

        StarUniforms u = new StarUniforms(), copy = new StarUniforms();
        s.PulledTo = right * 7;                 // (no unit length: it is made one)
        Check.True(StarImpostor.Fill(u, star, up, up, Radius, s, Blue, 5, 1f, 1f), "it is drawn");
        Check.Near(Math.Sqrt(u.Pull[0] * u.Pull[0] + u.Pull[1] * u.Pull[1] + u.Pull[2] * u.Pull[2]), 1, 1e-5);
        Check.Near(u.Pull[3], s.Pull, 1e-6);
        double wide = StarImpostor.FaceTan(u) * 8 / Math.Sqrt(1 + StarImpostor.FaceTan(u) * StarImpostor.FaceTan(u));
        Check.True(wide > 1 + s.Pull + s.Flat, "its square holds its tip: " + wide);
        u.CopyTo(copy);
        Check.Near(copy.Pull[3], u.Pull[3], 0);
    }

    static RecordingMesh Ring(Vec3d centre, double seconds, double strength)
    {
        RecordingMesh m = new RecordingMesh();
        StarBuild.GasRing(m, centre, Pole, Radius, 1234567, Blue, seconds, strength);
        return m;
    }

    public static void TheRingIsSoftAndLiesRoundTheWaist()
    {
        foreach (string body in Stars().Keys)
        {
            StarBuild b = StarBuild.Of(body);
            if (b != null && b.Ring > 0) Check.True(StarBuild.Inner > 1 + b.Flat, body + "'s ring begins inside it");
        }
        double[] aways = { 1.5, 4, 30, 700 };
        foreach (double away in aways)
            foreach (double seconds in new[] { 0.0, 777, 1e7 })
            {
                Vec3d centre = new Vec3d(0.4, -0.5, 1).Normalized * (away * Radius);
                RecordingMesh m = Ring(centre, seconds, 1);
                Check.True(m.Positions.Count == StarBuild.Rings * (StarBuild.Round + 1), "points " + m.Positions.Count);
                double most = 0;
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    Vec3d out_ = m.Positions[i] - centre;
                    Check.True(Math.Abs(Vec3d.Dot(out_, Pole)) < 1e-3 * Radius, "it is flat");
                    double r = out_.Length / Radius;
                    Check.True(r > StarBuild.Inner - 1e-6 && r < StarBuild.Outer + 1e-6, "it lies at " + r);
                    float light = m.Colours[i].a;
                    Check.True(light >= 0 && light <= 0.25, "light " + light);
                    most = Math.Max(most, light);
                    int k = i % StarBuild.Rings;
                    if (k == 0 || k == StarBuild.Rings - 1) Check.Near(light, 0, 1e-6);
                    // it closes without a seam
                    if (i < StarBuild.Rings) Check.Near(light, m.Colours[i + StarBuild.Rings * StarBuild.Round].a, 1e-6);
                }
                Check.True(most > 0.04, "from " + away + " radii it can be seen: " + most);
            }
    }

    // Seen exactly from its edge a sheet has no height: it must be gone there and not flash up as a bright line
    public static void FromItsEdgeTheRingGoesOut()
    {
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        RecordingMesh m = Ring(east * (20 * Radius), 5, 1);
        for (int i = 0; i < m.Positions.Count; i++) Check.Near(m.Colours[i].a, 0, 1e-4);
        Check.True(Ring(new Vec3d(0, 0, 9 * Radius), 5, 0).Positions.Count == 0, "without strength there is none");
    }
}
