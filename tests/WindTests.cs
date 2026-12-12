using System;
using PhoenixSky;

// The wind every star blows: outwards, round the star, wound up by its turning, hidden where the star hides it.
public static class WindShapeTests
{
    const double Radius = 5e8;
    static readonly Vec3d Centre = new Vec3d(0, 0, 2e10), Pole = new Vec3d(0.2, 1, -0.1).Normalized, Meridian = new Vec3d(1, 0, 0);
    static readonly Rgba Tint = new Rgba(1f, 0.8f, 0.5f, 1f);
    static readonly string[] Windy = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "magnetar", "dwarf" };

    static RecordingMesh[] Draw(GlowStyle s, double seconds, float strength = 1f)
    {
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh() };
        SkyWind.Draw(m[0], m[1], Centre, Pole, Meridian, Radius, s, Tint, seconds, strength);
        return m;
    }

    public static void EveryStarBlowsAWindThatStaysWithinItsReach()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            Check.True(s.Wind > 0 && s.WindReach > 2 && s.WindSpeed > 0 && s.WindCount > 50, kind + " has a wind");
            for (double t = 0; t < 120; t += 7.3)
            {
                RecordingMesh[] m = Draw(s, t);
                Check.True(m[0].Quads.Count > 20, kind + " draws streaks at " + t);
                foreach (RecordingMesh mesh in m)
                    for (int i = 0; i < mesh.Positions.Count; i++)
                    {
                        Vec3d p = mesh.Positions[i];
                        Rgba c = mesh.Colours[i];
                        double out_ = (p - Centre).Length / Radius;
                        Check.True(!p.IsBad && c.a >= 0 && c.a <= 1, kind + " vertex is sound");
                        Check.True(out_ <= s.WindReach * 1.35 + 1, kind + " reaches " + out_ + " radii, allowed " + s.WindReach);
                    }
            }
        }
    }

    public static void HolesAndDustCloudsBlowNone()
    {
        foreach (string kind in new[] { "hole", "dust" })
            foreach (RecordingMesh m in Draw(GlowStyles.For(kind, "PHA_X1"), 9))
                Check.True(m.Quads.Count == 0, kind + " has no wind");
        foreach (RecordingMesh m in Draw(GlowStyles.For("yellow", "PHA_G1"), 9, 0f))
            Check.True(m.Quads.Count == 0, "no strength, nothing drawn");
    }

    // the streaks are four vertices each, tail first: the head must be the farther of the two from the star
    public static void StreaksPointOutwards()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        RecordingMesh m = Draw(s, 33)[0];
        for (int i = 0; i + 3 < m.Positions.Count; i += 4)
        {
            double tail = ((m.Positions[i] + m.Positions[i + 1]) * 0.5 - Centre).Length;
            double head = ((m.Positions[i + 2] + m.Positions[i + 3]) * 0.5 - Centre).Length;
            Check.True(head > tail, "streak " + i / 4 + " runs outwards");
        }
    }

    public static void TheWindMovesWithTime()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh a = Draw(s, 10)[0], b = Draw(s, 10.5)[0];
            double change = 0;
            for (int i = 0; i < Math.Min(a.Positions.Count, b.Positions.Count); i++) change += (a.Positions[i] - b.Positions[i]).Length / Radius;
            Check.True(change > 1, kind + " moves, change " + change);
        }
    }

    public static void NothingShinesThroughTheStar()
    {
        Check.True(SkyWind.Behind(Centre + new Vec3d(0, 0, 3 * Radius), Centre, Radius), "straight behind is hidden");
        Check.True(!SkyWind.Behind(Centre - new Vec3d(0, 0, 3 * Radius), Centre, Radius), "in front is not");
        Check.True(!SkyWind.Behind(Centre + new Vec3d(3 * Radius, 0, 3 * Radius), Centre, Radius), "off to the side is not");
        Check.True(SkyWind.OverFace(Centre - new Vec3d(0, 0, 3 * Radius), Centre, Radius), "in front, across the face");
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh m = Draw(s, 21)[0];
            for (int i = 0; i + 3 < m.Positions.Count; i += 4)
                Check.True(!SkyWind.Behind((m.Positions[i + 2] + m.Positions[i + 3]) * 0.5, Centre, Radius * 0.9), kind + " streak behind the disk");
        }
    }

    public static void EruptionsComeAndGo()
    {
        GlowStyle s = GlowStyles.For("ember", "PHA_M2");
        Check.True(s.EjectionPeriod > 0, "red dwarfs erupt");
        int with = 0, without = 0;
        for (double t = 100; t < 400; t += 1.7)
        {
            // the soft stream bands are always there: a cloud shows as many more quads than those
            int quads = Draw(s, t)[1].Quads.Count;
            if (quads > s.WindStreams * 39 + 20) with++;
            else without++;
        }
        Check.True(with > 10, "eruptions seen " + with + " times");
        Check.True(without > 10, "and quiet spells between them " + without);
    }

    public static void TheSpiralTurnsTheWayTheStarDoes()
    {
        foreach (string name in new[] { "PHA_G1", "PHA_A1", "PHA_K1", "PHA_M2", "PHA_R2" })
        {
            GlowStyle s = GlowStyles.For("yellow", name);
            Check.True(s.WindWinding * s.Spin > 0, name + " winds with its spin");
            Check.True(s.WindStreams >= 3 && s.WindStreams <= 5, name + " has a few streams");
        }
    }
}
