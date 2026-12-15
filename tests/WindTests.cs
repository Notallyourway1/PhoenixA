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
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            RecordingMesh m = Draw(s, 21)[0];
            for (int i = 0; i + 1 < m.Positions.Count; i += 2)
            {
                if (!(m.Colours[i].a > 0)) continue;
                Vec3d end = (m.Positions[i] + m.Positions[i + 1]) * 0.5;                 // of the streak: it has two points a side
                double aside = Vec3d.Cross(Centre, end).Length / end.Length;             // how far from the star's middle it is seen
                Check.True(end.Length < Centre.Length || aside > 0.87 * Radius, kind + " streak shines from behind, " + aside / Radius + " radii aside");
            }
        }
    }

    // What goes behind the star, or comes round in front of its face, fades: switched off from one frame to the next
    // it would blink.
    public static void LightGoesBehindTheStarWithoutABlink()
    {
        foreach (double away in new[] { 2.5, 9, 400 })
            foreach (double out_ in new[] { 1.004, 1.05, 1.5, 2.2 })
            {
                Vec3d centre = new Vec3d(0, 0, away * Radius);
                double last = -1;
                for (double a = 0; a <= Math.PI; a += 0.0002)
                {
                    // from between the camera and the star round to the far side
                    Vec3d at = centre + new Vec3d(Math.Sin(a), 0, -Math.Cos(a)) * (out_ * Radius);
                    double shows = SkyWind.Shows(at, centre, Radius, 0.15);
                    if (last >= 0) Check.True(Math.Abs(shows - last) < 0.03, out_ + " radii out, from " + away + ", steps by " + (shows - last) + " at " + a);
                    last = shows;
                }
                Check.True(Math.Abs(SkyWind.Shows(centre - new Vec3d(0, 0, out_ * Radius), centre, Radius, 0.15) - 0.15) < 1e-9, "dimmed across the face");
                Check.True(Math.Abs(last) < 1e-9, "none from behind");
                double lean = Math.Asin(out_ / away);               // a line of sight that passes this far from the star's middle
                Vec3d beside = new Vec3d(Math.Sin(lean), 0, Math.Cos(lean)) * (centre.Length * Math.Cos(lean));
                Check.True(Math.Abs(SkyWind.Shows(beside, centre, Radius, 0.15) - 1) < 1e-9, "all of it beside the star");
            }
    }

    // The bands always have the same points, so each can be followed. In steps as fine as these even the fastest wind
    // changes little; what is switched off still goes at once.
    public static void TheWindsBandsNeverBlink()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.WindCount = 0;                                        // only the bands: no streaks, no thrown-off clouds
            s.EjectionPeriod = 0;
            foreach (double away in new[] { 2.5, 9 })
            {
                Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (away * Radius);
                RecordingMesh was = null;
                for (double t = 50; t < 54; t += 1.0 / 400)
                {
                    RecordingMesh bands = new RecordingMesh();
                    SkyWind.Draw(new RecordingMesh(), new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f, bands);
                    if (was != null)
                        for (int i = 0; i < bands.Colours.Count; i++)
                            if (Math.Abs(was.Colours[i].a - bands.Colours[i].a) >= 0.05)
                                Check.True(false, kind + " band from " + away + " steps by " + (bands.Colours[i].a - was.Colours[i].a) + " at " + t);
                    was = bands;
                }
            }
        }
    }

    // A streak the camera is in the way of is left out, or it would lie across the whole view: but only once it has
    // faded, or it goes out like a lamp.
    public static void StreaksFadeBeforeTheyPassTheCamera()
    {
        foreach (string kind in Windy)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            foreach (double away in new[] { 2.5, 5 })
            {
                Vec3d centre = new Vec3d(0.1, 0.2, 1).Normalized * (away * Radius);
                for (double t = 50; t < 70; t += 0.11)
                {
                    RecordingMesh m = new RecordingMesh();
                    SkyWind.Draw(m, new RecordingMesh(), centre, Pole, Meridian, Radius, s, Tint, t, 1f);
                    for (int i = 0; i + 3 < m.Positions.Count; i += 4)
                    {
                        Vec3d tail = (m.Positions[i] + m.Positions[i + 1]) * 0.5, head = (m.Positions[i + 2] + m.Positions[i + 3]) * 0.5;
                        if ((head - tail).Length > 0.195 * head.Length)
                            Check.True(m.Colours[i].a < 0.03 && m.Colours[i + 2].a < 0.03, kind + " streak about to be left out still shines " + m.Colours[i + 2].a);
                    }
                }
            }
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
            Check.True(s.WindWinding < 0, name + " winds the way its face turns: backwards about its pole");
            Check.True(s.WindStreams >= 3 && s.WindStreams <= 5, name + " has a few streams");
        }
        // a magnetar has no face to go by: its wind keeps step with its field, which goes forwards
        Check.True(GlowStyles.For("magnetar", "PHA_P1").WindWinding > 0, "a magnetar's wind turns with its field");
    }
}
