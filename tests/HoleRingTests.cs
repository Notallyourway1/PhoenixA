using System;
using PhoenixSky;

// The ring of light round the shadow, laid over the other mod's picture of the hole; and the stars' new faces.
public static class HoleRingTests
{
    const double Rs = 1e9;
    static readonly Vec3d Axis = new Vec3d(0.3, 0.9, -0.2).Normalized;

    static RecordingMesh Ring(double away, double pixel, float strength)
    {
        RecordingMesh m = new RecordingMesh();
        new SkyShapes(new SkyLook()).PhotonRing(m, new Vec3d(0.1, 0, 1).Normalized * (away * Rs), Axis, Rs, pixel, strength);
        return m;
    }

    public static void TheRingIsAThinLineAtTheShadowsEdge()
    {
        foreach (double away in new[] { 12.0, 60, 400 })
        {
            Vec3d hole = new Vec3d(0.1, 0, 1).Normalized * (away * Rs);
            RecordingMesh m = Ring(away, 0.0005, 1f);
            Check.True(m.Quads.Count > 100, "drawn from " + away);
            float most = 0;
            double at = 0;
            for (int i = 0; i < m.Positions.Count; i++)
            {
                double r = (m.Positions[i] - hole).Length / Rs;
                Rgba c = m.Colours[i];
                Check.True(!m.Positions[i].IsBad && c.a >= 0 && c.a <= 1, "sound");
                Check.True(r > 2.0 && r < 4, "within a hand of the edge: " + r);
                if (c.a > most) { most = c.a; at = r; }
            }
            Check.True(most > 0.5 && Math.Abs(at - 2.63) < 0.08, "brightest, " + most + ", at " + at);
        }
    }

    public static void TheRingIsBrighterOnTheSideThatComesTowardsUs()
    {
        RecordingMesh m = Ring(60, 0.0005, 1f);
        Vec3d hole = new Vec3d(0.1, 0, 1).Normalized * (60 * Rs), comes = Vec3d.Cross(Axis, hole.Normalized);
        float one = 0, other = 0;
        for (int i = 0; i < m.Positions.Count; i++)
        {
            double side = Vec3d.Dot((m.Positions[i] - hole).Normalized, comes.Normalized);
            if (side > 0.9) one = Math.Max(one, m.Colours[i].a);
            if (side < -0.9) other = Math.Max(other, m.Colours[i].a);
        }
        Check.True(Math.Abs(one - other) > 0.15, "sides " + one + " and " + other);
    }

    public static void NoStrengthNoRing()
    {
        Check.True(Ring(60, 0.0005, 0f).Quads.Count == 0, "nothing drawn");
    }

    public static void TheStarInTheDustHasAFace()
    {
        GlowStyle s = GlowStyles.For("dust", "PHA_G1");
        Check.True(s.Surface != SkySurface.None, "a face");
        Check.True(StarImpostor.Fill(new StarUniforms(), new Vec3d(0, 0, 5e8), new Vec3d(0, 1, 0), new Vec3d(0, 1, 0), 1e8, s, new Rgba(1f, 0.42f, 0.26f, 1f), 1, 1f, 1f),
                   "drawn by the shader");
    }
}
