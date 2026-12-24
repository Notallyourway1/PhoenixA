using System;

// The surround of a wormhole's mouth: a soft rim of bent light round the window, gas spiralling down into it, sparks
// curving in, faint threads drifting round the edge and a ring that closes on it every few seconds. Singularity draws
// the window itself, with the far side in it, so nothing here may cover that. Engine-free like SkyShapes.
// Everything is drawn to be smooth: no band has an edge of its own, and nothing moves faster than the eye can follow.
namespace PhoenixSky
{
    public class GateLayers
    {
        public ISkyMesh Light;      // plain: the glow round the window, the arms' soft bodies, threads and closing ring
        public ISkyMesh Flow;       // billowing texture: the wisps in the spiral arms
        public ISkyMesh Motes;      // soft dot: the falling sparks
    }

    // Drawing a wormhole's picture draws the one it shows as well, and so on round a ring (LensViews). This counts how
    // deep that has gone, and says where this pack's gates stop.
    public sealed class ViewDepth
    {
        public const int Seen = 2;          // the gate's own picture and the one it looks out of
        int level;
        bool holding;

        // Asked before a picture is drawn. ours: it is one of this pack's; the first one asked decides for all that follow
        // from it. False: leave it. True: draw it, and call Leave when done.
        public bool Enter(bool ours)
        {
            if (level == 0) holding = ours;
            if (holding && level >= Seen) return false;
            level++;
            return true;
        }

        public void Leave()
        {
            if (level > 0) level--;
        }
    }

    // A gate sends a craft on once it climbs away without the mark of having come through. A craft from a save, a kerbal who
    // has stepped out and a piece that has parted carry no mark, and were sent straight back. Each one taken over beside a
    // gate is looked at here once a frame until it is known whether it has been through.
    public sealed class GateMark
    {
        // leave the gate to it; hold the gate back for now; mark the craft as through
        public enum Say { Nothing, Wait, Mark }
        bool watching, known;
        int way;

        // through: it is known to have come through, from its save or from the craft it left
        public void TakenOver(bool through)
        {
            watching = true;
            known = through;
            way = 0;
        }

        public void Forget() { watching = false; }

        // along: above 0 while it climbs away from the gate, below 0 while it falls towards it. A craft that climbs has been
        // through already, as a gate takes them at their lowest. Asked twice: a new craft's first orbit may be from before.
        public Say Look(double along)
        {
            if (!watching) return Say.Nothing;
            int now = along > 0 ? 1 : along < 0 ? -1 : 0;
            if (!known && (now == 0 || now != way))
            {
                way = now;
                return Say.Wait;
            }
            watching = false;
            return known || now > 0 ? Say.Mark : Say.Nothing;
        }
    }

    public static class SkyGate
    {
        public const int Around = 180, ArmPoints = 72, Arms = 5, BackArms = 3, Sparks = 84, Trail = 8, Threads = 3, ThreadPoints = 160;
        public const double Reach = 4.4;                 // outer end of the arms, in window radii
        const double Tilt = 0.55;                        // the plane the gas circles in, leaned away from the camera
        const double PulseSeconds = 4.4;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        static readonly Rgba Bluer = new Rgba(0.45f, 0.68f, 1f, 1f), Redder = new Rgba(1f, 0.42f, 0.32f, 1f);

        // radii of the glow round the window, close together where it changes fast
        static readonly double[] GlowRadii =
            { 0.975, 0.99, 1.005, 1.02, 1.035, 1.05, 1.065, 1.08, 1.095, 1.11, 1.13, 1.155, 1.185, 1.22, 1.26, 1.31, 1.375, 1.465, 1.585, 1.745,
              1.975, 2.3, 2.75, 3.4 };
        // across a soft ribbon: where its rows lie, in half widths, and how bright each is
        static readonly double[] Across = { -1, -0.5, 0, 0.5, 1 };
        static readonly double[] Soft = { 0, 0.55, 1, 0.55, 0 };

        // How big Singularity draws the window and the whole lens for a gate, in metres (its own formulas, in
        // units of the scaled space, which are 6 km).
        public static double Throat(double gravity) { return 5 * Math.Sqrt(Math.Max(0, gravity)) * SkyMath.MetresPerScaledUnit; }
        public static double Lens(double gravity, double meshScale)
        {
            return Math.Abs(meshScale) * Math.Sqrt(Math.Abs(gravity)) * 120 * SkyMath.MetresPerScaledUnit;
        }

        // A gate's lens is drawn wider than its window needs, so that its edge does not show (scaleEnclosingMesh, 0.8).
        // How near a gate has to be for its map to be kept still goes by the narrower lens it had (0.3): going by the
        // wider one, gates more than twice as far off would each hold a map of over 100 MB. radius and the result are
        // in the scaled space's units; a lens that is no gate keeps its own.
        public static double KeptRadius(double radius, double gravity, bool gate)
        {
            return gate ? Math.Min(radius, Lens(gravity, 0.3) / SkyMath.MetresPerScaledUnit) : radius;
        }

        // The first distance from this one upwards that is not in the list yet, a single-precision step at a time (LensStack).
        // Not a number and infinity have no next step: they are given back.
        public static float FreeDistance(float distance, System.Collections.IDictionary taken)
        {
            for (int i = 0; i < 1000 && taken.Contains(distance); i++)
            {
                if (float.IsNaN(distance) || float.IsInfinity(distance) || distance < 0) break;
                distance = BitConverter.ToSingle(BitConverter.GetBytes(BitConverter.ToInt32(BitConverter.GetBytes(distance), 0) + 1), 0);
            }
            return distance;
        }

        // The surround is drawn in front of the lens's sphere, so that the sphere cannot hide it: everything is
        // brought this much closer to the camera and made as much smaller, which looks exactly the same.
        public static double DepthScale(double distance, double lens, double nearest)
        {
            if (!(distance > lens)) return 1;
            return Math.Min(1, Math.Max(distance - 1.05 * lens, nearest) / distance);
        }

        // Singularity has one size for every lens's cube map, 2048 pixels, which adds up to gigabytes with many of them.
        // How big they should be on this computer, by the lensQuality setting (0: leave them alone). The memory figures
        // are in MB, as Unity reports them: a 6 GB card says a little over 6000.
        public static int LensMapSize(string quality, int graphicsMemory, int systemMemory)
        {
            switch ((quality ?? "").Trim().ToLowerInvariant())
            {
                case "high": return 0;
                case "medium": return 1024;
                case "low": return 512;
            }
            if (graphicsMemory <= 0 || systemMemory <= 0) return 0;
            if (graphicsMemory < 5000 || systemMemory < 11000) return 512;
            return graphicsMemory < 11000 ? 1024 : 0;
        }

        // Singularity gives every lens a cube map of over 100 MB of video memory the moment a scene loads, and draws into
        // it only while the lens is more than a pixel across. How many pixels that is, by Singularity's own formula
        // (the lens's radius and its distance in the same units, the field of view in degrees):
        public static double LensPixels(double radius, double distance, double screenHeight, double fieldOfView)
        {
            return distance > 0 ? radius / distance * 57.29578 * screenHeight / fieldOfView : double.MaxValue;
        }

        // woken well before Singularity wants it, and not let go again until it is well under that
        public static bool LensNear(double pixels, bool wasNear) { return pixels > (wasNear ? 0.25 : 0.5); }

        // ---- what a lens looks at (LensSight) ----

        // Singularity's lens looks at the live picture of the sky only from farther off than four times its core's radius.
        // Nearer, all it has is a picture taken from its own middle, without what this plugin draws: some 77 km from a gate
        // the stars, the jets and the black hole went out. The core is exactly as big as the ring on which light goes round,
        // and all that comes inside that ring falls in anyway, so with a smaller core the window keeps its size. A little
        // over four, for the lens reckons in single precision. own, away: in the scaled space's units.
        const double LensLooksFrom = 4.04;

        public static double LensCore(double own, double away)
        {
            return away > 0 && !double.IsInfinity(away) ? Math.Min(own, away / LensLooksFrom) : own;
        }

        // Is the lens big enough on screen (LensPixels) for what it shows to matter? And for the picture taken from its own
        // middle, which it needs for all it bends in from beside and behind the view?
        public static bool LensShows(double pixels, bool did) { return pixels > (did ? 2 : 3); }
        public static bool LensLooksRound(double pixels, bool did) { return pixels > (did ? 18 : 24); }

        // StellarEffects switches off all there is on a body it paints a hole at (hideBody, on unless its config says otherwise)
        // while that is on screen: the lens there is on only when nobody can see it.
        public static bool LensCovered(string hideBody)
        {
            bool hides;
            return !bool.TryParse(hideBody, out hides) || hides;
        }

        // That picture is taken one side a frame. It will do for a lens that grows into view; one that is there from one frame to
        // the next, as when a craft comes out of it, would show sides of two skies side by side: all six are taken at once.
        public static bool LensAllAtOnce(double pixels, bool did, bool does) { return does && !did && pixels > 100; }

        // Singularity's own lens takes all that has nothing solid behind it for empty sky, and where its own picture is not
        // black, shows that instead of the galaxy: a glow in there would only punch a hole. GalacticDisk swaps the shader for
        // one that lays the glows over the galaxy.
        public static bool LensKeepsGlows(string shader) { return shader != null && shader != "Singularity/BlackHoleAccretionDisk"; }

        // Finds what each lens that matters looks into (shown(i), asked of the game; -1 for nothing): the near ones, and, where
        // the drawing goes on round a ring, every one it leads to. looksInto comes in all -1.
        public static void Trace(bool[] near, int[] looksInto, Func<int, int> shown, bool oneDeep)
        {
            for (int i = 0; i < near.Length; i++)
            {
                if (!near[i]) continue;
                for (int j = i; j >= 0 && looksInto[j] < 0; j = looksInto[j])
                {
                    looksInto[j] = shown(j);
                    if (oneDeep) break;
                }
            }
        }

        // A lens needs its own map while it is near, and so does the one a near lens shows the inside of (looksInto[i]: which
        // lens that is, or -1). Singularity draws that one's map by drawing its own partner's too (UpdateTargetWormhole), and
        // so on round a ring of one-way gates: every map along the way is drawn each frame, so every one is kept. One let go
        // would only be made again by the next frame's drawing, a hundred megabytes at a time. oneDeep: LensViews has stopped
        // that drawing after the one a near lens shows, and the rest of the ring may go.
        public static void MapsWanted(bool[] near, int[] looksInto, bool[] wanted, bool oneDeep = false)
        {
            for (int i = 0; i < near.Length; i++) wanted[i] = near[i];
            for (int i = 0; i < near.Length; i++)
            {
                if (!near[i]) continue;
                // a lens already wanted has had (or will have) the rest of its road followed: each step marks a new one
                if (oneDeep)
                {
                    if (looksInto[i] >= 0 && looksInto[i] < wanted.Length) wanted[looksInto[i]] = true;
                    continue;
                }
                for (int j = looksInto[i]; j >= 0 && j < wanted.Length && !wanted[j]; j = looksInto[j]) wanted[j] = true;
            }
        }

        // The beacon fades as the mouth grows big enough to have a shape, and is not shown from another system:
        // angle is the window's angular radius, distance in metres.
        public static double BeaconShows(double angle, double distance)
        {
            return (1 - SkyShapes.Smooth(0.004, 0.014, angle)) * (1 - SkyShapes.Smooth(Math.Log10(5e9), Math.Log10(5e10), Math.Log10(Math.Max(1, distance))));
        }

        static double Frac(double v) { return v - Math.Floor(v); }
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }
        static double Bell(double r, double at, double wide) { double k = (r - at) / wide; return Math.Exp(-0.5 * k * k); }

        // The radius the window seems to have in a flat picture at its own distance: more than its true one up close,
        // because the camera sees round a ball.
        public static double Seen(double throat, double distance)
        {
            double s = Math.Min(0.95, throat / Math.Max(distance, 1e-9));
            return distance * s / Math.Sqrt(1 - s * s);
        }

        // centre: from the camera; right, up: square to the view; throat: the window's radius, same units.
        public static void Draw(GateLayers layers, Vec3d centre, Vec3d right, Vec3d up, double throat, int seed, Rgba colour,
                                double seconds, float strength)
        {
            double distance = centre.Length;
            if (!(strength > 0) || !(throat > 0) || !(distance > 0)) return;
            double unit = Seen(throat, distance);
            // close to the mouth it would white out the view
            double k = strength * (0.55 + 0.45 * SkyShapes.Smooth(1.5, 5, distance / throat));
            double turning = (SkyNoise.Hash(seed, 1) < 0.5 ? -1 : 1) * (0.22 + 0.10 * SkyNoise.Hash(seed, 2));    // radians a second
            double breathe = 1 + 0.08 * Math.Sin(seconds * 0.7 + seed % 7);

            Glow(layers.Light, centre, right, up, unit, seed, colour, seconds, k, breathe);

            // the plane the gas circles in: its own lean, so each gate looks a little different
            Vec3d forward = centre * (1 / distance);
            double lean = 2 * Math.PI * SkyNoise.Hash(seed, 3);
            Vec3d one = right * Math.Cos(lean) + up * Math.Sin(lean);
            // flat to the view up close: leaned over, its far side would cross the window
            double tilt = Tilt * SkyShapes.Smooth(2.5, 9, distance / throat);
            Vec3d two = (up * Math.Cos(lean) - right * Math.Sin(lean)) * Math.Cos(tilt) + forward * Math.Sin(tilt);

            for (int a = 0; a < Arms; a++)
                Arm(layers.Flow, layers.Light, centre, one, two, unit, 2 * Math.PI * a / Arms + turning * seconds, Math.Sign(turning) * 2.7,
                    Reach, 1.0, colour, seconds, k * 0.62, k * 0.13, a * 0.21);
            for (int a = 0; a < BackArms; a++)
                Arm(layers.Flow, null, centre, one, two, unit, 2 * Math.PI * (a + 0.4) / BackArms - 0.6 * turning * seconds,
                    -Math.Sign(turning) * 1.7, Reach * 0.74, 1.7, colour, seconds, k * 0.22, 0, 0.5 + a * 0.33);

            Falling(layers.Motes, centre, one, two, forward, unit, seed, Math.Sign(turning), turning * seconds, colour, seconds, k);
            Drifting(layers.Light, centre, right, up, unit, seed, colour, seconds, k);
            Closing(layers.Light, centre, right, up, unit, seed, colour, seconds, k);
        }

        // The haze, the rim of light the lens piles up round the window and the colours its edges split into: one skin
        // with a smooth profile across it, so that no band of it shows an edge of its own.
        static void Glow(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double unit, int seed, Rgba colour, double seconds,
                         double strength, double breathe)
        {
            Rgba rim = Rgba.Lerp(colour, White, 0.7f), cool = Rgba.Lerp(colour, Bluer, 0.65f), warm = Rgba.Lerp(colour, Redder, 0.65f);
            int rows = GlowRadii.Length, first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double turn = (double)a / Around, angle = 2 * Math.PI * turn;
                Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                // brighter in some quarters than others, drifting slowly round
                double lit = 0.75 + 0.5 * SkyNoise.Loop(seed % 89 + seconds * 0.08, Frac(turn + seconds * 0.010), 3, 1);
                double blue = 0.45 + 1.1 * SkyNoise.Loop(seed % 71 + 9 + seconds * 0.06, Frac(turn - seconds * 0.014), 3, 1);
                double red = 0.45 + 1.1 * SkyNoise.Loop(seed % 61 + 23 + seconds * 0.05, Frac(turn + seconds * 0.019), 3, 1);
                for (int i = 0; i < rows; i++)
                {
                    double r = GlowRadii[i];
                    double haze = 0.30 * Math.Exp(-Math.Max(0, r - 1.1) / 0.6) * (1 - SkyShapes.Smooth(2.0, 3.4, r)) * breathe;
                    double band = 0.58 * Bell(r, 1.095, 0.056) * lit;
                    double inner = 0.17 * Bell(r, 1.042, 0.034) * blue;
                    double outer = 0.19 * Bell(r, 1.215, 0.055) * red;
                    double sum = haze + band + inner + outer;
                    Rgba tone = colour;
                    if (sum > 1e-6)
                        tone = new Rgba((float)((colour.r * haze + rim.r * band + cool.r * inner + warm.r * outer) / sum),
                                        (float)((colour.g * haze + rim.g * band + cool.g * inner + warm.g * outer) / sum),
                                        (float)((colour.b * haze + rim.b * band + cool.b * inner + warm.b * outer) / sum), 1f);
                    int index = mesh.Add(centre + direction * (unit * r), 0.5f, 0.5f,
                                         With(tone, sum * SkyShapes.Smooth(0.975, 1.08, r) * strength));
                    if (i == 0) first = index;
                }
                if (previous >= 0)
                    for (int i = 0; i + 1 < rows; i++) mesh.Quad(previous + i, previous + i + 1, first + i, first + i + 1);
                previous = first;
            }
        }

        // the next cross-section of a soft ribbon, joined to the one before it
        static int Section(ISkyMesh mesh, Vec3d at, Vec3d across, Rgba colour, double light, float u, float spread, float v, int previous)
        {
            int first = -1;
            for (int s = 0; s < Across.Length; s++)
            {
                int index = mesh.Add(at + across * Across[s], u + spread * (float)(Across[s] + 1), v, With(colour, light * Soft[s]));
                if (s == 0) first = index;
            }
            if (previous >= 0)
                for (int s = 0; s + 1 < Across.Length; s++) mesh.Quad(previous + s, previous + s + 1, first + s, first + s + 1);
            return first;
        }

        // One spiral arm from far out down to the rim, wide in the middle: wisps flowing inwards over a soft body.
        static void Arm(ISkyMesh skin, ISkyMesh body, Vec3d centre, Vec3d one, Vec3d two, double unit, double start, double wind,
                        double outer, double width, Rgba colour, double seconds, double strength, double glow, double offset)
        {
            const double Inner = 1.27;          // leaned over, the plane still stays outside the window
            Rgba deep = new Rgba(colour.r * colour.r, colour.g * colour.g, colour.b * colour.b, 1f);
            int previous = -1, under = -1;
            double slid = Frac(seconds * 0.11);          // kept small, so the picture stays steady however long the game has run
            for (int i = 0; i < ArmPoints; i++)
            {
                double q = (double)i / (ArmPoints - 1);
                double r = outer * Math.Pow(Inner / outer, q);
                double half = (0.06 + 0.28 * Math.Pow(Math.Sin(Math.PI * q), 0.8) * (1 - 0.55 * q)) * width;
                half = Math.Min(half, (r - 1.2) * 0.9 + 0.02);
                double angle = start + wind * q;
                Vec3d direction = one * Math.Cos(angle) + two * Math.Sin(angle);
                double fade = SkyShapes.Smooth(0, 0.35, q) * (0.55 + 0.45 * q) * (1 - SkyShapes.Smooth(0.82, 1, q));
                Rgba c = Rgba.Lerp(Rgba.Lerp(deep, colour, (float)SkyShapes.Smooth(0, 0.6, q)), White, (float)(0.5 * q * q));
                Vec3d at = centre + direction * (unit * r);
                previous = Section(skin, at, direction * (unit * half), c, strength * fade, (float)offset, 0.10f,
                                   (float)(q * 0.95 - slid + offset), previous);
                if (body != null) under = Section(body, at, direction * (unit * half * 1.25), c, glow * fade, 0.5f, 0f, 0.5f, under);
            }
        }

        // Sparks that circle down, faster the closer they come, each drawn with the curve it has just flown.
        static void Falling(ISkyMesh mesh, Vec3d centre, Vec3d one, Vec3d two, Vec3d forward, double unit, int seed, int way,
                            double turned, Rgba colour, double seconds, double strength)
        {
            for (int i = 0; i < Sparks; i++)
            {
                double pace = 0.07 + 0.07 * SkyNoise.Hash(seed, 1000 + i);
                double t = Frac(seconds * pace + SkyNoise.Hash(seed, 2000 + i));
                double start = 2 * Math.PI * SkyNoise.Hash(seed, 3000 + i) + turned;
                double far = 2.4 + (Reach - 2.4) * SkyNoise.Hash(seed, 4000 + i);
                double high = (SkyNoise.Hash(seed, 5000 + i) - 0.5) * 0.5;
                double light = strength * 0.62 * SkyShapes.Smooth(0, 0.3, t) * (1 - SkyShapes.Smooth(0.82, 1, t));
                if (!(light > 1.0 / 255)) continue;
                Rgba c = Rgba.Lerp(colour, White, (float)(0.3 + 0.55 * t));
                int previous = -1;
                for (int j = 0; j < Trail; j++)
                {
                    double back = Math.Max(0, t - 0.014 * j * (0.6 + t)), fade = 1 - (double)j / (Trail - 1);
                    Vec3d at = Spark(centre, one, two, forward, unit, start, way, far, high, back);
                    Vec3d along = Spark(centre, one, two, forward, unit, start, way, far, high, back + 0.004) - at;
                    Vec3d side = SkyMath.RibbonSide(at, along) * (unit * 0.026 * (0.3 + 0.7 * fade));
                    // the head is rounded off: one small step beyond it, down to nothing
                    if (j == 0)
                    {
                        Vec3d nose = at + along * 1.6;
                        previous = mesh.Add(nose - side * 0.5, 0.5f, 0f, With(c, 0));
                        mesh.Add(nose + side * 0.5, 0.5f, 1f, With(c, 0));
                    }
                    int index = mesh.Add(at - side, 0.5f, 0f, With(c, light * fade));
                    mesh.Add(at + side, 0.5f, 1f, With(c, light * fade));
                    mesh.Quad(previous, previous + 1, index, index + 1);
                    previous = index;
                }
            }
        }

        static Vec3d Spark(Vec3d centre, Vec3d one, Vec3d two, Vec3d forward, double unit, double start, int way, double far,
                           double high, double t)
        {
            double r = 1.3 + (far - 1.3) * (1 - t * t);
            double angle = start + way * 3.4 * t * t;
            return centre + (one * Math.Cos(angle) + two * Math.Sin(angle)) * (unit * r) + forward * (unit * high * (1 - t));
        }

        // faint soft threads that drift round the rim
        static void Drifting(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double unit, int seed, Rgba colour, double seconds,
                             double strength)
        {
            Rgba pale = Rgba.Lerp(colour, White, 0.45f);
            for (int l = 0; l < Threads; l++)
            {
                int previous = -1;
                double speed = (l % 2 == 0 ? 1 : -1) * (0.020 + 0.009 * l);
                for (int i = 0; i <= ThreadPoints; i++)
                {
                    double turn = (double)i / ThreadPoints, round = Frac(turn + speed * seconds);
                    double wave = SkyNoise.Loop(seed % 53 + 7 * l + seconds * 0.14, round, 3, 1);
                    double bright = SkyNoise.Loop(seed % 31 + 13 * l + seconds * 0.22, Frac(turn - speed * seconds), 3, 1);
                    double r = 1.26 + 0.075 * l + 0.18 * (wave - 0.5);
                    double angle = 2 * Math.PI * turn;
                    Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                    previous = Section(mesh, centre + direction * (unit * r), direction * (unit * 0.034), pale,
                                       strength * 0.34 * SkyShapes.Smooth(0.2, 0.85, bright), 0.5f, 0f, 0.5f, previous);
                }
            }
        }

        // a soft ring that closes on the mouth, coming in faster as it nears
        static void Closing(ISkyMesh mesh, Vec3d centre, Vec3d right, Vec3d up, double unit, int seed, Rgba colour, double seconds,
                            double strength)
        {
            double p = Frac(seconds / PulseSeconds + SkyNoise.Hash(seed, 4));
            double size = 3.1 - 1.85 * p * p;
            double light = strength * 0.17 * SkyShapes.Smooth(0, 0.45, p) * (1 - SkyShapes.Smooth(0.7, 1, p));
            Rgba tone = Rgba.Lerp(colour, White, 0.35f);
            double[] off = { -0.24, -0.17, -0.11, -0.055, 0, 0.055, 0.11, 0.17, 0.24 };
            int first = -1, previous = -1;
            for (int a = 0; a <= Around; a++)
            {
                double angle = 2 * Math.PI * a / Around;
                Vec3d direction = right * Math.Cos(angle) + up * Math.Sin(angle);
                for (int i = 0; i < off.Length; i++)
                {
                    double shape = i == 0 || i == off.Length - 1 ? 0 : Bell(off[i], 0, 0.085);
                    int index = mesh.Add(centre + direction * (unit * (size + off[i])), 0.5f, 0.5f, With(tone, light * shape));
                    if (i == 0) first = index;
                }
                if (previous >= 0)
                    for (int i = 0; i + 1 < off.Length; i++) mesh.Quad(previous + i, previous + i + 1, first + i, first + i + 1);
                previous = first;
            }
        }

        // Too far off to have a shape, a gate still shows as a slowly beating point of its own colour.
        public static void Beacon(ISkyMesh glow, ISkyMesh spikes, Vec3d centre, Vec3d right, Vec3d up, int seed, Rgba colour,
                                  double seconds, float strength)
        {
            double distance = centre.Length;
            if (!(strength > 0) || !(distance > 0)) return;
            double beat = 0.5 + 0.5 * Math.Sin(2 * Math.PI * Frac(seconds / 3.2 + SkyNoise.Hash(seed, 5)));
            double soft = distance * 0.0055 * (0.85 + 0.2 * beat), sharp = distance * 0.019 * (0.85 + 0.2 * beat);
            SkyShapes.Billboard(glow, centre, right * soft, up * soft, With(Rgba.Lerp(colour, White, 0.2f), strength * (0.65 + 0.28 * beat)));
            SkyShapes.Billboard(spikes, centre, right * sharp, up * sharp, With(Rgba.Lerp(colour, White, 0.3f), strength * (0.4 + 0.3 * beat)));
        }
    }
}
