using System;
using PhoenixSky;

// The surround of a wormhole: it frames the window Singularity draws and never covers it.
public static class GateShapeTests
{
    static readonly Rgba Tint = new Rgba(0.35f, 0.70f, 0.95f, 1f);
    static readonly Vec3d Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0);

    static RecordingMesh[] Draw(double radiiAway, double seconds, float strength = 1f, int seed = 4321)
    {
        double throat = SkyGate.Throat(0.5);
        RecordingMesh[] m = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
        SkyGate.Draw(new GateLayers { Light = m[0], Flow = m[1], Motes = m[2] }, new Vec3d(0, 0, radiiAway * throat), Right, Up,
                     throat, seed, Tint, seconds, strength);
        return m;
    }

    public static void SizesAreSingularitys()
    {
        Check.Near(SkyGate.Throat(0.5), 5 * Math.Sqrt(0.5) * 6000, 1);
        Check.Near(SkyGate.Lens(0.5, 0.3), 0.3 * Math.Sqrt(0.5) * 120 * 6000, 1);
        Check.True(SkyGate.Throat(0.5) < 40000, "the window is smaller than the distance a ship jumps at");
    }

    public static void TheWindowStaysClear()
    {
        double throat = SkyGate.Throat(0.5);
        foreach (double away in new[] { 1.9, 3.0, 12, 100 })
            foreach (int seed in new[] { 1, 99, 4321, 70000 })
                for (double t = 0; t < 20; t += 2.3)
                {
                    double window = Math.Asin(1 / away);
                    foreach (RecordingMesh m in Draw(away, t, 1f, seed))
                        for (int i = 0; i < m.Positions.Count; i++)
                        {
                            if (m.Colours[i].a < 0.12f) continue;
                            double off = RecordingMesh.Angle(m.Positions[i], new Vec3d(0, 0, 1));
                            Check.True(off >= window * 0.97, "something at " + off / window + " of the window, " + away + " radii away");
                        }
                }
    }

    public static void EveryPartDrawsSoundAndStaysClose()
    {
        double throat = SkyGate.Throat(0.5), distance = 20 * throat;
        for (double t = 0; t < 30; t += 1.9)
        {
            RecordingMesh[] m = Draw(20, t);
            for (int k = 0; k < 3; k++)
            {
                Check.True(m[k].Quads.Count > 40, "part " + k + " draws");
                for (int i = 0; i < m[k].Positions.Count; i++)
                {
                    Vec3d p = m[k].Positions[i];
                    Check.True(!p.IsBad && m[k].Colours[i].a >= 0 && m[k].Colours[i].a <= 1, "sound vertex");
                    double out_ = (p - new Vec3d(0, 0, distance)).Length / throat;
                    Check.True(out_ < SkyGate.Reach * 1.2, "within reach: " + out_);
                }
            }
        }
    }

    public static void ItMoves()
    {
        RecordingMesh[] a = Draw(10, 4), b = Draw(10, 4.5);
        for (int k = 0; k < 3; k++)
        {
            double change = 0;
            for (int i = 0; i < Math.Min(a[k].Positions.Count, b[k].Positions.Count); i++)
                change += (a[k].Positions[i] - b[k].Positions[i]).Length + 1e4 * Math.Abs(a[k].Colours[i].a - b[k].Colours[i].a)
                          + 1e4 * Math.Abs(a[k].Vs[i] - b[k].Vs[i]);
            Check.True(change > 1000, "part " + k + " is animated, change " + change);
        }
        foreach (RecordingMesh m in Draw(10, 4, 0f)) Check.True(m.Quads.Count == 0, "no strength, nothing drawn");
    }

    // from one frame to the next (a sixtieth of a second) nothing that can be seen jumps or flickers
    public static void NothingJumpsBetweenFrames()
    {
        double throat = SkyGate.Throat(0.5), unit = SkyGate.Seen(throat, 10 * throat);
        foreach (double t in new[] { 0.0, 3.3, 71.9, 3600.4, 100000.2 })
        {
            RecordingMesh[] a = Draw(10, t), b = Draw(10, t + 1.0 / 60);
            for (int k = 0; k < 2; k++)                          // the glow and the wisps: the sparks come and go
            {
                Check.True(a[k].Positions.Count == b[k].Positions.Count, "part " + k + " keeps its points");
                for (int i = 0; i < a[k].Positions.Count; i++)
                {
                    double was = a[k].Colours[i].a, now = b[k].Colours[i].a, slid = Math.Abs(a[k].Vs[i] - b[k].Vs[i]);
                    Check.True(Math.Abs(was - now) < 0.02, "part " + k + " flickers by " + Math.Abs(was - now) + " at " + t);
                    Check.True(Math.Min(slid, Math.Abs(1 - slid)) < 0.01, "part " + k + " picture jumps " + slid + " at " + t);
                    if (was > 0.01 || now > 0.01)
                        Check.True((a[k].Positions[i] - b[k].Positions[i]).Length < 0.04 * unit,
                                   "part " + k + " leaps " + (a[k].Positions[i] - b[k].Positions[i]).Length / unit + " at " + t);
                }
            }
        }
    }

    // the glow round the window is one skin: no hard step across it, and nothing left at either of its edges
    public static void TheGlowHasNoHardEdge()
    {
        foreach (int seed in new[] { 1, 99, 4321 })
        {
            RecordingMesh light = Draw(10, 12.5, 1f, seed)[0];
            int rows = 0;                                        // the glow is drawn first, its first row on the inner edge
            while (rows + 1 < light.Positions.Count
                   && (light.Positions[rows + 1] - light.Positions[0]).Length > (light.Positions[rows] - light.Positions[0]).Length) rows++;
            rows++;
            Check.True(rows >= 16, "a fine profile, rows " + rows);
            for (int a = 0; a <= SkyGate.Around; a++)
            {
                Check.True(light.Colours[a * rows].a < 0.01, "inner edge " + light.Colours[a * rows].a);
                Check.True(light.Colours[a * rows + rows - 1].a < 0.01, "outer edge " + light.Colours[a * rows + rows - 1].a);
                for (int i = 0; i + 1 < rows; i++)
                {
                    double step = Math.Abs(light.Colours[a * rows + i + 1].a - light.Colours[a * rows + i].a);
                    Check.True(step < 0.3, "a step of " + step + " at row " + i);      // a hard-edged band steps by 0.9
                }
            }
        }
    }

    public static void ItIsDrawnInFrontOfTheLensAndLooksTheSame()
    {
        double lens = SkyGate.Lens(0.5, 0.3);
        Check.Near(SkyGate.DepthScale(0.5 * lens, lens, 1000), 1, 0);
        double far = 20 * lens, k = SkyGate.DepthScale(far, lens, 1000);
        Check.True(far * k < far - lens && k > 0, "in front of the sphere: " + far * k);
        double close = 1.01 * lens, j = SkyGate.DepthScale(close, lens, 1000);
        Check.True(j > 0 && j <= 1 && close * j >= 999, "never nearer than the camera can draw: " + close * j);
    }

    public static void TheBeaconHandsOverToTheShape()
    {
        Check.Near(SkyGate.BeaconShows(0.0005, 4e7), 1, 1e-9);      // from far off: the point
        Check.Near(SkyGate.BeaconShows(0.05, 4e5), 0, 1e-9);        // close: only the shape
        Check.Near(SkyGate.BeaconShows(1e-9, 1e12), 0, 1e-9);       // another system: nothing
        RecordingMesh glow = new RecordingMesh(), spikes = new RecordingMesh();
        SkyGate.Beacon(glow, spikes, new Vec3d(0, 0, 4e7), Right, Up, 5, Tint, 1.0, 1f);
        Check.True(glow.Quads.Count == 1 && spikes.Quads.Count == 1, "one point and its spikes");
    }
}
