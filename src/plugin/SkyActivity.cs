using System;

// What makes a star look alive, on top of its face and corona: the light spilling over its edge, the jagged fringe
// there, a bright network creeping across the face, arches of gas over its spot groups, sudden flares, a magnetar's
// field and beams, and the front where the winds of a close pair meet. Engine-free like SkyShapes.
// Every centre is measured from the camera; every strength is 0..1.
namespace PhoenixSky
{
    public static class SkyActivity
    {
        public const int Around = 144, Fringes = 420;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        static readonly Rgba Red = new Rgba(1f, 0.34f, 0.27f, 1f);

        static double Frac(double v) { return v - Math.Floor(v); }
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }
        static Rgba Deep(Rgba c) { return new Rgba(c.r * c.r, c.g * c.g, c.b * c.b, c.a); }

        // where the line of sight grazes a ball: how far round it from the point under the eye, and two directions
        // across the line of sight
        static bool Limb(Vec3d centre, double size, out Vec3d toEye, out Vec3d a, out Vec3d b, out double cos, out double sin)
        {
            double distance = centre.Length;
            toEye = new Vec3d(); a = new Vec3d(); b = new Vec3d();
            cos = sin = 0;
            if (!(distance > size * 1.01)) return false;
            toEye = centre.Normalized * -1;
            SkySurface.Frame(toEye, out a, out b);
            cos = size / distance;
            sin = Math.Sqrt(1 - cos * cos);
            return true;
        }

        // ---- the light over the edge ----
        // on the face, from the middle of the disk to the horizon; then outwards from it, in radii. The hotter the
        // star the brighter its middle, short of plain white: that would wipe out its grain. The edge stays gentle,
        // or it reads as a line drawn round a ball.
        static readonly double[] CapShares = { 0, 0.30, 0.55, 0.76, 0.90, 1 };
        static readonly double[] CapHeat = { 0.42, 0.34, 0.20, 0.08, 0.02, 0 };
        static readonly double[] CapLight = { 0.015, 0.018, 0.028, 0.06, 0.13, 0.27 };
        const int CapPieces = 4;                       // from each of these to the next: a single flat piece would dip into the ball
        static readonly int CapRows = (CapShares.Length - 1) * CapPieces + 1;
        static readonly double[] CapUp = new double[CapRows], CapOut = new double[CapRows], CapShine = new double[CapRows];     // the same all round a row
        static readonly Rgba[] CapTone = new Rgba[CapRows];
        static readonly double[] HaloOut = { 0.02, 0.06, 0.14, 0.30, 0.62, 1.2 };
        static readonly double[] HaloLight = { 0.29, 0.22, 0.14, 0.072, 0.026, 0 };

        public static void Halo(ISkyMesh mesh, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, float strength)
        {
            Vec3d toEye, a, b;
            double cos, sin;
            if (!(strength > 0) || !(radius > 0) || !(s.Bloom > 0)) return;
            double size = radius * 1.004;
            if (!Limb(centre, size, out toEye, out a, out b, out cos, out sin)) return;
            // from very close the glow would be a fog round the camera: it thins away
            double light = strength * s.Bloom * (0.25 + 0.75 * SkyShapes.Smooth(1.05, 2.2, centre.Length / radius));
            double reach = 0.55 + 0.45 * s.Bloom;
            int rows = CapRows + HaloOut.Length, first = -1, previous = -1;
            double horizon = Math.Acos(cos);
            Vec3d middle = centre + toEye * (size * cos);
            for (int r = 0; r < CapRows; r++)
            {
                double share = Between(CapShares, r), theta = share * horizon;
                CapUp[r] = size * Math.Cos(theta);
                CapOut[r] = size * Math.Sin(theta);
                CapShine[r] = light * (Between(CapLight, r) + 0.9 * Between(CapHeat, r) * s.Heat * s.Heat);
                CapTone[r] = Rgba.Lerp(colour, White, (float)(0.25 + 0.35 * s.Heat * (1 - share)));
            }
            for (int i = 0; i <= Around; i++)
            {
                double turn = (double)i / Around, angle = 2 * Math.PI * turn;
                Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle);
                double restless = 0.78 + 0.44 * SkyNoise.Loop(s.Seed % 53 + seconds * 0.11, turn, 9, 2);
                for (int r = 0; r < rows; r++)
                {
                    Vec3d at;
                    double alpha;
                    Rgba tone;
                    if (r < CapRows)
                    {
                        at = centre + toEye * CapUp[r] + across * CapOut[r];
                        alpha = CapShine[r];
                        tone = CapTone[r];
                    }
                    else
                    {
                        int k = r - CapRows;
                        at = middle + across * (size * sin + radius * HaloOut[k] * reach);
                        alpha = light * HaloLight[k] * restless;
                        tone = Rgba.Lerp(colour, Deep(colour), (float)(0.25 * k));
                        tone = Rgba.Lerp(tone, White, k == 0 ? 0.25f : 0f);
                    }
                    int index = mesh.Add(at, 0.5f, 0.5f, With(tone, alpha));
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r + 1 < rows; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }
        }

        // the value at a row of the cap, CapPieces of them from each of "values" to the next
        static double Between(double[] values, int row)
        {
            int k = Math.Min(row / CapPieces, values.Length - 2);
            return values[k] + (values[k + 1] - values[k]) * (row / (double)CapPieces - k);
        }

        // ---- the fringe: countless short jets of gas standing on the limb, flickering ----
        public static void Fringe(ISkyMesh mesh, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, float strength)
        {
            Vec3d toEye, a, b;
            double cos, sin;
            if (!(strength > 0) || !(radius > 0) || !(s.Fringe > 0)) return;
            double size = radius * 1.003;
            if (!Limb(centre, size, out toEye, out a, out b, out cos, out sin)) return;
            // only worth it once the disk is large on the screen
            double light = strength * s.Fringe * SkyShapes.Smooth(0.012, 0.05, Math.Asin(Math.Min(1.0, radius / centre.Length)))
                           * SkyShapes.Smooth(1.03, 1.4, centre.Length / radius);
            if (!(light > 0.01)) return;
            Rgba tone = s.Heat < 0.45 ? Rgba.Lerp(colour, Red, 0.7f) : Rgba.Lerp(colour, White, 0.3f);
            Vec3d middle = centre + toEye * (size * cos);
            double ring = size * sin;

            // the thin bright rind they grow from
            int previous = -1;
            double[] rind = { -0.004, 0.006, 0.022 };
            double[] rindLight = { 0.03, 0.13, 0 };
            for (int i = 0; i <= Around; i++)
            {
                double angle = 2 * Math.PI * i / Around;
                Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle);
                int first = -1;
                for (int r = 0; r < 3; r++)
                {
                    int index = mesh.Add(middle + across * (ring + radius * rind[r]), 0.5f, 0.5f, With(tone, light * rindLight[r]));
                    if (r == 0) first = index;
                }
                if (previous >= 0)
                    for (int r = 0; r < 2; r++) mesh.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                previous = first;
            }

            for (int i = 0; i < Fringes; i++)
            {
                double turn = (i + 0.8 * SkyNoise.Hash(s.Seed + i, 61)) / Fringes, angle = 2 * Math.PI * turn;
                Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle), along = b * Math.Cos(angle) - a * Math.Sin(angle);
                double flicker = SkyNoise.Value(seconds * 0.55 + i * 0.73, i * 0.19 + s.Seed % 29);
                double clump = SkyNoise.Loop(s.Seed % 31 + seconds * 0.02, turn, 23, 2);
                double tall = radius * (0.004 + 0.050 * flicker * clump * clump * 1.6);
                double half = radius * 0.0028, lean = tall * 0.7 * (SkyNoise.Hash(s.Seed + i, 62) - 0.5);
                Vec3d foot = middle + across * (ring + radius * 0.002);
                int near = mesh.Add(foot - along * half, 0.5f, 0.5f, With(tone, light * 0.62));
                mesh.Add(foot + along * half, 0.5f, 0.5f, With(tone, light * 0.62));
                int tip = mesh.Add(foot + across * tall + along * lean, 0.5f, 0.5f, With(tone, 0));
                mesh.Quad(near, near + 1, tip, tip);
            }
        }

        // ---- the bright network: two skins of it creeping over the face at different rates, so it seems to boil ----
        public static void Boil(ISkyMesh mesh, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds,
                                float strength)
        {
            if (!(strength > 0) || !(radius > 0) || !(s.Boil > 0) || s.Surface == SkySurface.None) return;
            Rgba tone = Rgba.Lerp(colour, White, 0.30f);
            for (int layer = 0; layer < 2; layer++)
            {
                double pace = layer == 0 ? 1.9 : 0.45;
                double turned = 2 * Math.PI * Frac(seconds * s.SurfaceTurn * pace + 0.37 * layer);
                double beat = 0.75 + (layer == 0 ? 0.25 : -0.25) * Math.Sin(2 * Math.PI * Frac(seconds / 9.0 + s.Seed % 7 / 7.0));
                double light = strength * s.Boil * 1.5 * beat;
                SkySurface.Sheet(mesh, centre, pole, radius * (1.003 + 0.0004 * layer), turned, layer == 1, delegate(double mu)
                {
                    // bright patches show most towards the edge; none on the very horizon, or they outline it
                    return With(tone, light * SkyShapes.Smooth(0.04, 0.3, mu) * (0.6 + 0.6 * (1 - mu)));
                });
            }
        }

        // where the spots of a group lie: the large one (k 0) and the two that trail it
        static void GroupPlace(GlowStyle s, int group, int k, double seconds, out double latitude, out double longitude, out double size)
        {
            SkySurface.SpotPlace(s, group, seconds, out latitude, out longitude, out size);
            if (k == 0) return;
            latitude += size * (SkyNoise.Hash(s.Seed, 600 + group * 3 + k) - 0.5) * 2;
            longitude -= size * (1.5 + 1.1 * k + SkyNoise.Hash(s.Seed, 580 + group * 3 + k));
        }

        // ---- a fan of fine arcs of glowing gas from spot to spot, standing clear of the face ----
        // A few thick hoops looked like handles stuck on the star. mesh: a soft dot, whose middle row is a soft-sided line.
        public static void Arches(ISkyMesh mesh, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds,
                                  float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Spots <= 0 || s.Surface == SkySurface.None) return;
            double light = strength * SkyShapes.Smooth(0.006, 0.03, Math.Asin(Math.Min(1.0, radius / centre.Length)));
            if (!(light > 0.01)) return;
            Vec3d east, front;
            SkySurface.Frame(pole, out east, out front);
            Rgba tone = Rgba.Lerp(Rgba.Lerp(Rgba.Lerp(colour, new Rgba(1f, 0.62f, 0.40f, 1f), 0.45f), White, 0.35f), Red, 0.25f);
            const int Low = 17, PerGroup = 24;          // the last few reach right over the low ones, and out to either side
            for (int g = 0; g < SkySurface.SpotGroups(s); g++)
            {
                double latitude, longitude, size, toLatitude, toLongitude, toSize;
                GroupPlace(s, g, 0, seconds, out latitude, out longitude, out size);
                GroupPlace(s, g, 1, seconds, out toLatitude, out toLongitude, out toSize);
                Vec3d one = SkySurface.Direction(pole, east, front, latitude, longitude), two = SkySurface.Direction(pole, east, front, toLatitude, toLongitude);
                Vec3d middle = (one + two).Normalized, chord = two - one, across = Vec3d.Cross(middle, chord).Normalized;
                double apart = chord.Length;
                if (!(apart > 0)) continue;
                // (between spots far apart, as on a swollen cool star, arcs as fine as those between near ones were rings of wire: there they are broader, and fainter)
                double stout = Math.Max(1, apart / 0.17);
                for (int n = 0; n < PerGroup; n++)
                {
                    int id = g * PerGroup + n;
                    bool high = n >= Low, veil = !high && n % 3 == 1;            // every third is a broad faint one: gas for the fine ones to run in
                    double[] arcHigh = high ? HighArcHigh : ArcHigh, arcAlong = high ? HighArcAlong : ArcAlong;
                    int arcPoints = arcHigh.Length;
                    double own = SkyNoise.Hash(s.Seed, 900 + id), more = SkyNoise.Hash(s.Seed, 1200 + id), third = SkyNoise.Hash(s.Seed, 1500 + id);
                    // how far to one side of the line between the spots it stands: -1..1
                    double off = high ? 2 * own - 1 : (n + 0.5 + 0.8 * (own - 0.5)) / Low * 2 - 1;
                    double longer = high ? 1.5 + 0.9 * more : 1, length = apart * longer;
                    Vec3d from = one + across * (off * size * 0.95) - chord * ((longer - 1) * 0.42 + 0.10 * (more - 0.5));
                    Vec3d to = two + across * (off * size * 0.85) + chord * ((longer - 1) * 0.42 + 0.10 * (third - 0.5));
                    double bulge = off * length * 0.55, height = length * (0.42 + 0.22 * more) * (1 - 0.40 * off * off);
                    // each brightens and fades in its own time; the shape itself stands
                    double life = Frac(seconds / (11 + 13 * third) + own), swell = Math.Sqrt(Math.Max(0, Math.Sin(Math.PI * life)));
                    double shown = light * (high ? 0.13 : veil ? 0.14 : 0.27) / Math.Sqrt(stout) * swell * (1 - 0.35 * Math.Abs(off));
                    double broad = (high ? 2.6 : veil ? 6 : 1.2) * stout, room = 0.03 + 1.2 * Math.Max(0.5 * (to - from).Length, Math.Sqrt(bulge * bulge + height * height));
                    if (Behind(centre + (from + to) * (0.5 * radius), centre, radius, radius * room))
                    {
                        // it keeps its places, so that each arc can be followed from one frame to the next
                        for (int i = 0; i < 2 * arcPoints; i++) mesh.Add(centre + middle * (radius * 1.002), 0f, 0.5f, With(tone, 0));
                        continue;
                    }
                    int previous = -1;
                    double lastShows = 0;
                    Vec3d before = new Vec3d(), here = Fan(from, to, across, bulge, height, arcHigh[0], arcAlong[0]);
                    for (int i = 0; i < arcPoints; i++)
                    {
                        int after = Math.Min(i + 1, arcPoints - 1);
                        double q = (double)i / (arcPoints - 1), arch = arcHigh[i];
                        Vec3d at = centre + here * radius, next = Fan(from, to, across, bulge, height, arcHigh[after], arcAlong[after]);
                        double shows = SkyWind.Shows(at, centre, radius, 1);
                        // (no broader than it stands high, or its lower side would sink into the face and be cut off there)
                        double fine = radius * Math.Min((0.0024 + 0.0036 * arch) * broad, here.Length - 0.994);
                        // finer than the screen can show, it is drawn wider and fainter instead: or it would glitter
                        double half = Math.Max(fine, 0.0010 * at.Length);
                        Vec3d side = SkyMath.RibbonSide(at, i + 1 < arcPoints ? next - here : here - before) * half;
                        before = here;
                        here = next;
                        // Much the same light all along it, and the gas runs along it in clots. (With feet far brighter than the rest, all that was seen of
                        // it on a bright face was a stroke like a scratch. Its very ends fade away: over a dark spot they were straight cuts.)
                        double bright = (0.55 + 0.40 * (1 - arch) * (1 - arch) + 0.80 * SkyNoise.Value(q * 5 - seconds * 0.6, id + 0.5) * arch) * fine / half
                                        * SkyShapes.Smooth(0, veil ? 0.24 : 0.09, Math.Min(q, 1 - q));
                        Rgba c = With(Rgba.Lerp(tone, White, (float)(0.45 * (1 - arch))), shown * bright * shows);
                        int index = mesh.Add(at - side, 0f, 0.5f, c);
                        mesh.Add(at + side, 1f, 0.5f, c);
                        // a piece with nothing to show still costs the graphics card
                        if (previous >= 0 && (shows > 0 || lastShows > 0)) mesh.Quad(previous, previous + 1, index, index + 1);
                        previous = index;
                        lastShows = shows;
                    }
                }
                // the soft glow they stand in
                Vec3d above = centre + middle * (radius * (1 + 0.25 * apart));
                Glow(mesh, above, centre, radius, pole, Math.Min(radius * apart * 0.95, 0.10 * above.Length), With(tone, light * 0.20 * SkyWind.Shows(above, centre, radius, 1)));
            }
        }

        // What lies on the star's face but faces the camera sinks into the ball with one of its sides, and is cut off there along a hard edge. Drawn only so
        // much of the way to it instead, and smaller by as much, it looks the same and lies before all of the star. size: half its breadth.
        static double Before(Vec3d at, double size, Vec3d centre, double radius)
        {
            return Math.Max(0, Math.Min(1, (centre.Length - 1.01 * radius) / Math.Sqrt(at.Length * at.Length + 2 * size * size)));
        }

        // a soft round glow over a place on the star, before all of it
        internal static void Glow(ISkyMesh mesh, Vec3d at, Vec3d centre, double radius, Vec3d pole, double size, Rgba c)
        {
            Vec3d right, up;
            SkyShapes.Facing(at, pole, out right, out up);
            double nearer = Before(at, size, centre, radius);
            if (nearer > 0) SkyShapes.Billboard(mesh, at * nearer, right * (size * nearer), up * (size * nearer), c);
        }

        // the points of one arc: how high each stands (0..1) and how far along it is. The great ones that reach over the others have more:
        // they are seen from so near that each piece showed as straight.
        const int ArcPoints = 21, HighArcPoints = 29;
        static readonly double[] ArcHigh = ArcShape(true, ArcPoints), ArcAlong = ArcShape(false, ArcPoints);
        static readonly double[] HighArcHigh = ArcShape(true, HighArcPoints), HighArcAlong = ArcShape(false, HighArcPoints);

        static double[] ArcShape(bool high, int points)
        {
            double[] v = new double[points];
            for (int i = 0; i < points; i++)
            {
                double turn = Math.PI * i / (points - 1);
                v[i] = high ? Math.Sin(turn) : 0.5 - 0.5 * Math.Cos(turn);
            }
            return v;
        }

        // a point of one arc, in the star's radii from its middle
        static Vec3d Fan(Vec3d from, Vec3d to, Vec3d across, double bulge, double height, double arch, double along)
        {
            double back = 1 - along, aside = bulge * arch, x = from.x * back + to.x * along + across.x * aside, y = from.y * back + to.y * along + across.y * aside;
            double z = from.z * back + to.z * along + across.z * aside, length = Math.Sqrt(x * x + y * y + z * z), high = length > 0 ? (1.002 + height * arch) / length : 0;
            return new Vec3d(x * high, y * high, z * high);
        }

        // Whether all within "room" of a place is hidden by the star, so that nothing there needs working out (SkyWind.Shows).
        static bool Behind(Vec3d at, Vec3d centre, double radius, double room)
        {
            double far = at.Length, along = Vec3d.Dot(centre, at) / far;
            return far - along > room && Vec3d.Cross(centre, at).Length / far + room < 0.88 * radius;
        }

        // ---- flares: a spot group suddenly blazes and dies away ----
        public static double FlareEnvelope(GlowStyle s, int group, double seconds)
        {
            double t = FlareAge(s, group, seconds);
            return t < 0.6 ? t / 0.6 : Math.Exp(-(t - 0.6) / 1.7);
        }

        // seconds since the group's last flare began
        static double FlareAge(GlowStyle s, int group, double seconds)
        {
            double period = (18 + 34 * SkyNoise.Hash(s.Seed, 720 + group)) * Math.Max(0.55, Math.Min(1.8, s.FlareRest));
            return Frac(seconds / period + SkyNoise.Hash(s.Seed, 740 + group)) * period;
        }

        const int RibbonPoints = 26;
        static readonly Vec3d[] Ribbon = new Vec3d[RibbonPoints];           // where one of its lines runs: the ways out of the star

        // glows: a soft dot, whose middle row is a line with soft sides
        public static void Flares(ISkyMesh glows, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Spots <= 0 || s.Surface == SkySurface.None) return;
            Vec3d toEye = centre.Normalized * -1, east, front;
            SkySurface.Frame(pole, out east, out front);
            double horizon = SkySurface.Horizon(radius, centre.Length);
            for (int g = 0; g < SkySurface.SpotGroups(s); g++)
            {
                double burst = FlareEnvelope(s, g, seconds);
                if (burst < 0.01) continue;
                double latitude, longitude, size;
                GroupPlace(s, g, 1, seconds, out latitude, out longitude, out size);
                Vec3d middle = SkySurface.Direction(pole, east, front, latitude, longitude + size);
                // it sinks as the star carries it to the edge: put out there at once, it would blink
                burst *= SkyShapes.Smooth(horizon, horizon + 0.2 * (1 - horizon), Vec3d.Dot(middle, toEye));
                if (!(burst > 0.01)) continue;
                Rgba hot = Rgba.Lerp(colour, White, 0.75f);
                double age = FlareAge(s, g, seconds), apart = size * (0.24 + 0.50 * (1 - Math.Exp(-age / 1.7)));

                // two torn ribbons of light on the face, one either side of the line between the spots: they drift apart as the blaze dies, and each
                // hooks round a spot at one end. Each is a broad soft one with brighter threads straying in it. They lie flat, so away from the middle
                // of the face they are seen narrower.
                const int Points = RibbonPoints, Threads = 3, Loops = 11, LoopPoints = 15;
                for (int side = -1; side <= 1; side += 2)
                {
                    double own = SkyNoise.Hash(s.Seed, 770 + g * 2 + (side > 0 ? 1 : 0));
                    for (int k = 0; k <= Threads; k++)
                    {
                        for (int i = 0; i < Points; i++)
                        {
                            double q = (double)i / (Points - 1), hook = 0.95 * size * Math.Pow(side > 0 ? q : 1 - q, 5);
                            double stray = 0.42 * (SkyNoise.Value(q * 5 + own * 40, g + 0.5) - 0.5);
                            if (k > 0) stray += 0.10 * (k - 2) + 0.24 * (SkyNoise.Value(q * 5 + own * 40 + 9 * k, g + 3.5) - 0.5);
                            Ribbon[i] = SkySurface.Direction(pole, east, front, latitude + side * (apart + hook) + size * stray, longitude + size * (2.5 - 3.6 * q));
                        }
                        for (int i = 0; i < Points; i++)
                        {
                            double q = (double)i / (Points - 1);
                            Vec3d at = centre + Ribbon[i] * (radius * 1.003), view = at.Normalized;
                            double torn = SkyNoise.Value(q * (k == 0 ? 5 : 7) + own * 23 - age * 0.35, 1.7 * g + side + 2.3 * k);
                            double shine = strength * burst * Math.Pow(Math.Max(0, Math.Sin(Math.PI * q)), 0.7) * (k == 0 ? 0.28 + 0.40 * torn : 0.06 + 0.60 * torn * torn)
                                           * SkyWind.Shows(at, centre, radius, 1);
                            double lies = Math.Abs(Vec3d.Dot(Ribbon[i], view)), runs = Vec3d.Cross((Ribbon[Math.Min(Points - 1, i + 1)] - Ribbon[Math.Max(0, i - 1)]).Normalized, view).Length;
                            double half = radius * size * (k == 0 ? 0.20 + 0.14 * torn : 0.050 + 0.070 * torn) * Math.Max(0.3, Math.Min(1, lies / Math.Max(1e-3, runs)));
                            double nearer = Before(at, half, centre, radius);
                            SkyGas.Line(i, at * nearer, half * nearer, 0.05, With(Rgba.Lerp(hot, White, (float)torn), shine));
                        }
                        SkyWind.Ribbon(glows, Points, true);
                    }
                }
                // and a row of low loops from one to the other, once it has got going
                double grown = SkyShapes.Smooth(0.5, 1.6, age);
                for (int j = 0; j < Loops && grown > 0; j++)
                {
                    bool veil = j % 3 == 1;
                    double x = (j + 0.5 + 0.6 * (SkyNoise.Hash(s.Seed, 800 + g * 13 + j) - 0.5)) / Loops, west = longitude + size * (2.3 - 3.2 * x);
                    for (int i = 0; i < LoopPoints; i++)
                    {
                        double q = (double)i / (LoopPoints - 1);
                        Vec3d direction = SkySurface.Direction(pole, east, front, latitude + apart * Math.Cos(Math.PI * q), west + size * 0.3 * (q - 0.5));
                        Vec3d at = centre + direction * (radius * (1.003 + 1.25 * apart * Math.Sin(Math.PI * q)));
                        double shine = strength * burst * grown * (veil ? 0.30 : 0.32) * (0.55 + 0.9 * SkyNoise.Value(q * 4 - age * 0.8, j * 3.1 + g))
                                       * SkyShapes.Smooth(0, 0.12, Math.Min(q, 1 - q));
                        SkyGas.Line(i, at, radius * size * (veil ? 0.15 : 0.065), 0.03, With(hot, shine * SkyWind.Shows(at, centre, radius, 1)));
                    }
                    SkyWind.Ribbon(glows, LoopPoints, true);
                }
                Vec3d above = centre + middle * (radius * 1.02);
                double wide = Math.Min(radius * size * 3.2 * (0.6 + 0.4 * burst), 0.12 * above.Length);
                Glow(glows, above, centre, radius, pole, wide, With(hot, strength * burst * 0.55));
            }
        }

        // ---- a magnetar: the loops of its field, turning with it, and a beam from each magnetic pole ----
        static readonly double[] Shells = { 7, 15, 32 };

        // gas: fine threads along u; mesh: a soft dot, whose middle row is a soft-sided line
        public static void Magnet(ISkyMesh gas, ISkyMesh mesh, Vec3d centre, Vec3d pole, Vec3d meridian, double radius, GlowStyle s, Rgba colour,
                                  double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            Vec3d p = pole.Normalized;
            Vec3d one = meridian - p * Vec3d.Dot(meridian, p);
            one = one.Length > 1e-6 ? one.Normalized : SkyMath.RibbonSide(p, new Vec3d(1, 0, 0));
            Vec3d two = Vec3d.Cross(p, one).Normalized;
            double spin = 2 * Math.PI * Frac(seconds / 3.76), tilt = 0.45;      // the magnetic axis leans from the spin axis
            Vec3d m = (p * Math.Cos(tilt) + (one * Math.Cos(spin) + two * Math.Sin(spin)) * Math.Sin(tilt)).Normalized;
            // the loops are fixed to the star: measured from the way its magnetic axis leans, they go round with it
            Vec3d turned1 = (p - m * Math.Cos(tilt)).Normalized, turned2 = Vec3d.Cross(m, turned1).Normalized;
            Rgba tone = Rgba.Lerp(colour, new Rgba(0.55f, 0.70f, 1f, 1f), 0.6f);
            const int Points = 48, Azimuths = 7;
            for (int shell = 0; shell < Shells.Length; shell++)
                for (int j = 0; j < Azimuths; j++)
                {
                    double l = Shells[shell], azimuth = 2 * Math.PI * j / Azimuths + 0.45 * shell, reach = Math.Acos(Math.Sqrt(1 / l));
                    Vec3d across = turned1 * Math.Cos(azimuth) + turned2 * Math.Sin(azimuth);
                    // a sheet of thin gas held along the field, brightest low down where the field is packed close
                    double own = SkyNoise.Hash(shell * 17 + j, 5);
                    for (int i = 0; i < Points; i++)
                    {
                        double lambda = reach * (2.0 * i / (Points - 1) - 1), c = Math.Cos(lambda), high = l * c * c;
                        Vec3d at = centre + (across * c + m * Math.Sin(lambda)) * (radius * high);
                        double clot = SkyNoise.Value(lambda * 5 - seconds * 2.1, j + shell * 11 + 0.5), low = Math.Exp(-(high - 1) / 3.5);
                        double light = strength * (0.16 + 0.95 * clot * clot) * (0.40 + 1.1 * low) / Math.Sqrt(1 + 0.5 * shell)
                                       * SkyShapes.Smooth(1.0, 1.6, high) * SkyWind.Shows(at, centre, radius, 1);
                        SkyWind.Put(i, at, Math.Min(radius * (0.10 + 0.13 * high), 0.03 * at.Length), With(Rgba.Lerp(tone, White, (float)(0.4 * low)), light),
                                    (float)(lambda * 0.55 * Math.Sqrt(l) + own * 7 - seconds * 0.25));
                    }
                    SkyWind.Ribbon(gas, Points, true);
                    // and the line of the field itself, faint
                    int previous = -1;
                    Vec3d last = new Vec3d();
                    double lastShows = 0;
                    for (int i = 0; i < Points; i++)
                    {
                        double lambda = reach * (2.0 * i / (Points - 1) - 1), c = Math.Cos(lambda);
                        Vec3d at = centre + (across * c + m * Math.Sin(lambda)) * (radius * l * c * c);
                        double lambdaNext = lambda + 0.02, cn = Math.Cos(lambdaNext);
                        Vec3d next = centre + (across * cn + m * Math.Sin(lambdaNext)) * (radius * l * cn * cn);
                        double half = Math.Min(radius * 0.11 * Math.Sqrt(l), 0.003 * at.Length);
                        double shows = SkyWind.Shows(at, centre, radius, 1);
                        Vec3d side = SkyMath.RibbonSide(at, i + 1 < Points ? next - at : at - last) * half;
                        last = at;
                        double current = 0.45 + 1.1 * SkyNoise.Value(lambda * 7 - seconds * 3.1, j + shell * 11 + 0.5);
                        Rgba colourAt = With(tone, strength * 0.16 * current / Math.Sqrt(1 + shell) * shows);
                        int index = mesh.Add(at - side, 0f, 0.5f, colourAt);
                        mesh.Add(at + side, 1f, 0.5f, colourAt);
                        if (previous >= 0 && (shows > 0 || lastShows > 0)) mesh.Quad(previous, previous + 1, index, index + 1);
                        previous = index;
                        lastShows = shows;
                    }
                }
            const int Steps = 40;
            Rgba beam = Rgba.Lerp(tone, White, 0.3f);
            for (int end = -1; end <= 1; end += 2)
                for (int skin = 0; skin < 2; skin++)
                {
                    int previous = -1;
                    for (int i = 0; i < Steps; i++)
                    {
                        double q = (double)i / (Steps - 1), r = radius * (1.2 + 420 * q * q);
                        Vec3d at = centre + m * (end * r);
                        // the core is held narrow on screen first and the glow scaled from it, or from close both are one flat bar
                        double half = Math.Min(radius * 0.35 + r * 0.028, 0.009 * at.Length) * (skin == 0 ? 1 : 3.2);
                        Vec3d side = SkyMath.RibbonSide(at, m) * half;
                        double pulse = 0.75 + 0.5 * SkyNoise.Value(q * 30 - seconds * 9, end + 3.5);
                        Rgba c = With(beam, strength * (skin == 0 ? 0.75 : 0.2) * Math.Pow(1 - q, 1.4) * pulse);
                        int index = mesh.Add(at - side, 0f, 0.5f, c);
                        mesh.Add(at + side, 1f, 0.5f, c);
                        if (previous >= 0) mesh.Quad(previous, previous + 1, index, index + 1);
                        previous = index;
                    }
                }
        }

        // ---- the bow a fast star ploughs up in the gas round the black hole ----
        // How bright, from how fast it goes (m/s): nothing for the slow ones far out, full as one swings past the hole.
        public static double BowStrength(double speed)
        {
            return SkyShapes.Smooth(Math.Log10(8e5), Math.Log10(6e6), Math.Log10(Math.Max(1, speed)));
        }

        // The shape a wind meeting a stream takes (a thin shell, after Wilkin 1996): how far from the star the front
        // stands, in standoff distances, at "angle" from the way it is going.
        public static double BowRadius(double angle)
        {
            angle = Math.Abs(angle);
            if (angle < 1e-4) return 1;
            return Math.Sqrt(3 * (1 - angle / Math.Tan(angle))) / Math.Sin(angle);
        }

        // The front as it is seen: gas swept up into a thin shell. Where the eye looks through it there is next to nothing; along
        // its edge the eye looks down its whole length, and that is the thin bright arc these are known by. The shell's own picture
        // does that (SkyTextures.Shell), so it stays sharp on a mesh of few pieces.
        const int BowRings = 24, BowRound = 64, BowThreads = 28, BowThreadPoints = 14;
        const double BowEnd = 2.3;          // radians from the way it goes to where the front has faded out
        // three of them, one in the other: a faint red outer one, the bright front, and the star's own gas banked up behind it
        // (Further apart than this the inner ones light up the inside, and the front is a glass ball again.)
        static readonly double[] SkinSize = { 1, 0.97, 0.935 }, SkinLight = { 0.64, 1.20, 0.28 };
        // Waves run back along it, or it would be a drawn line: how many round it, how many radians of them for each one back
        // from the tip, how high, and how fast (radians a second).
        static readonly double[] WaveRound = { 2, 5, 9 }, WaveBack = { 3.6, 7, 12 }, WaveHigh = { 0.016, 0.010, 0.005 }, WaveSpeed = { 0.36, 0.77, 1.5 };
        static readonly double[] RingRadius = new double[BowRings + 1], RingSlope = new double[BowRings + 1], RingClot = new double[BowRings + 1];
        static readonly double[] RingSin = new double[(BowRings + 1) * WaveRound.Length], RingCos = new double[RingSin.Length];
        static readonly double[] TurnSin = new double[WaveRound.Length], TurnCos = new double[WaveRound.Length];

        const double WavesFrom = 0.8;       // radians from the tip: at the tip itself every side is the same place
        static double WavePhase(int k, double back, double seconds) { return WaveBack[k] * back - WaveSpeed[k] * seconds + k * 2.4; }

        // how far the waves lift the front there
        static double Waves(double back, double angle, double seconds)
        {
            double all = 0;
            for (int k = 0; k < WaveRound.Length; k++) all += WaveHigh[k] * Math.Sin(WaveRound[k] * angle + WavePhase(k, back, seconds));
            return all * SkyShapes.Smooth(0, WavesFrom, back);
        }

        // the smooth front: how fast its distance from the star grows backwards, for each unit of it
        static double BowSlope(double back)
        {
            const double Step = 1e-3;
            return (BowRadius(back + Step) - BowRadius(back - Step)) / (2 * Step * BowRadius(back));
        }

        // The gas glows by how hard it is struck, which falls off as the front leans back; and by its end it has gone. Its arms
        // run on well behind the star: cut short beside it, the front looked like the lit edge of a moon.
        static double Struck(double lean, double q) { return lean > 0 ? lean * Math.Sqrt(lean) * (1 - SkyShapes.Smooth(0.48, 1, q)) : 0; }

        // way: the star's motion, any length. standoff: how far ahead of it the tip stands. gas: the picture of fine threads
        // (SkyTextures.Fibre); shell: the picture of a thin shell.
        public static void Bow(ISkyMesh gas, ISkyMesh shell, Vec3d star, Vec3d way, double standoff, Rgba colour, double seconds, float strength)
        {
            double speed = way.Length;
            if (!(strength > 0) || !(speed > 0) || !(standoff > 0)) return;
            Vec3d u = way * (1 / speed), a, b;
            SkySurface.Frame(u, out a, out b);
            Rgba tone = Rgba.Lerp(colour, new Rgba(1f, 0.52f, 0.36f, 1f), 0.6f);     // swept-up dust glows warm
            Rgba outer = Rgba.Lerp(colour, new Rgba(1f, 0.30f, 0.20f, 1f), 0.75f), inner = Rgba.Lerp(colour, White, 0.35f);
            // what is the same all round it is worked out once
            int skins = SkinSize.Length, waves = WaveRound.Length, previous = -1;
            for (int r = 0; r <= BowRings; r++)
            {
                double q = (double)r / BowRings, back = q * BowEnd;
                RingRadius[r] = BowRadius(back);
                RingSlope[r] = BowSlope(back);
                RingClot[r] = SkyNoise.Loop(q * 4 - seconds * 0.30, 0, 6, 2);
                for (int k = 0; k < waves; k++)
                {
                    double phase = WavePhase(k, back, seconds);
                    RingSin[r * waves + k] = Math.Sin(phase);
                    RingCos[r * waves + k] = Math.Cos(phase);
                }
            }

            for (int i = 0; i <= BowRound; i++)
            {
                double turn = (double)i / BowRound, angle = 2 * Math.PI * turn, cos = Math.Cos(angle), sin = Math.Sin(angle);
                Vec3d across = a * cos + b * sin, round = b * cos - a * sin;
                int first = -1;
                for (int k = 0; k < waves; k++)
                {
                    TurnSin[k] = Math.Sin(WaveRound[k] * angle);
                    TurnCos[k] = Math.Cos(WaveRound[k] * angle);
                }
                for (int r = 0; r <= BowRings; r++)
                {
                    double q = (double)r / BowRings, back = q * BowEnd, ahead = Math.Cos(back), aside = Math.Sin(back);
                    double high = 1, alongIt = 0, roundIt = 0, settled = SkyShapes.Smooth(0, WavesFrom, back);
                    for (int k = 0; k < waves; k++)
                    {
                        double s = RingSin[r * waves + k], c = RingCos[r * waves + k], tall = WaveHigh[k] * settled;
                        double wave = tall * (c * TurnCos[k] - s * TurnSin[k]);
                        high += tall * (s * TurnCos[k] + c * TurnSin[k]);
                        alongIt += WaveBack[k] * wave;
                        roundIt += WaveRound[k] * wave;
                    }
                    Vec3d direction = u * ahead + across * aside;
                    Vec3d normal = direction - (across * ahead - u * aside) * (RingSlope[r] + alongIt / high);
                    if (r > 0) normal = normal - round * (roundIt / (high * aside));
                    normal = normal.Normalized;
                    // clots of gas in it, carried back
                    double clot = RingClot[r] + (SkyNoise.Loop(q * 4 - seconds * 0.30, turn, 6, 2) - RingClot[r]) * SkyShapes.Smooth(0, 0.3, q);
                    double light = strength * Struck(Vec3d.Dot(normal, u), q) * (0.42 + 1.3 * clot * clot);
                    for (int k = 0; k < skins; k++)
                    {
                        Vec3d at = star + direction * (standoff * SkinSize[k] * RingRadius[r] * high);
                        double facing = at.Length > 0 ? Vec3d.Dot(normal, at.Normalized) : 1;
                        Rgba own = k == 0 ? outer : k == 1 ? Rgba.Lerp(tone, White, (float)(0.6 * (1 - q) * (1 - q))) : inner;
                        int index = shell.Add(at, (float)(0.5 + 0.5 * facing), 0.5f, With(own, light * SkinLight[k]));
                        if (first < 0) first = index;
                    }
                }
                if (previous >= 0)
                    for (int r = 0; r < BowRings; r++)
                        for (int k = 0; k < skins; k++)
                            shell.Quad(previous + r * skins + k, previous + (r + 1) * skins + k, first + r * skins + k, first + (r + 1) * skins + k);
                previous = first;
            }
            // threads of gas swept back along it: those near its edge show, the others are hardly there
            for (int k = 0; k < BowThreads; k++)
            {
                double own = SkyNoise.Hash(k, 140), more = SkyNoise.Hash(k, 141), heading = 2 * Math.PI * (k + 0.9 * (own - 0.5)) / BowThreads;
                double from = 0.03 + 0.38 * more, run = 0.36 + 0.24 * SkyNoise.Hash(k, 142);
                for (int i = 0; i < BowThreadPoints; i++)
                {
                    double s = (double)i / (BowThreadPoints - 1), q = from + run * s, back = q * BowEnd;
                    double angle = heading + 0.7 * SkyShapes.Smooth(0, 0.4, q) * (SkyNoise.Value(q * 3 - seconds * 0.07, k * 2.7) - 0.5);
                    double lifted = 0.97 + 0.07 * (SkyNoise.Value(q * 5 - seconds * 0.15, k * 1.9 + 50) - 0.5);
                    Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle), direction = u * Math.Cos(back) + across * Math.Sin(back);
                    Vec3d at = star + direction * (standoff * lifted * BowRadius(back) * (1 + Waves(back, angle, seconds)));
                    Vec3d normal = (direction - (across * Math.Cos(back) - u * Math.Sin(back)) * BowSlope(back)).Normalized;
                    double facing = at.Length > 0 ? Math.Abs(Vec3d.Dot(normal, at.Normalized)) : 1, clot = SkyNoise.Value(q * 6 - seconds * 0.36, k * 4.3);
                    double light = strength * Struck(Vec3d.Dot(normal, u), q) * SkyShapes.Smooth(0, 0.25, s) * (1 - SkyShapes.Smooth(0.55, 1, s))
                                   * (0.12 + 1.1 * clot * clot) * (0.10 + 1.1 * Math.Pow(1 - facing, 3));
                    SkyWind.Put(i, at, Math.Min(standoff * (0.020 + 0.060 * q) * (0.6 + 0.9 * more), 0.03 * at.Length),
                                With(Rgba.Lerp(tone, White, (float)(0.65 * clot * clot * (1 - 0.6 * q))), light), (float)(q * 2.0 + own * 7 - seconds * 0.12));
                }
                SkyWind.Ribbon(gas, BowThreadPoints, false);
            }
        }

        // ---- where the winds of a close pair of massive stars run into each other: a glowing bowed front ----
        // Both sweep up their gas into a thin shell there, which bows round the star with the weaker wind. Like a bow shock it is clear where
        // one looks through it and bright along its edge, so it goes by the same picture (SkyTextures.Shell). Soft lines of gas stream out along
        // it (SkyGas.Line): bands with a picture of threads on them broke into bundles of dashes. It is brightest in the middle, where the two
        // winds meet head on, and goes out to nothing.
        internal const double FrontReach = 0.62, FrontBend = 0.6;       // how far it spreads, and how sharply it bows, in separations
        const int FrontRings = 22, FrontRound = 64, FrontCells = 5, FrontLines = 48, FrontLinePoints = 20, FrontClouds = 36;
        // two skins, one in the other: how far behind the first each stands (in separations), and its light
        static readonly double[] FrontBehind = { 0, 0.022 }, FrontLight = { 0.90, 0.36 };
        // waves run out along it: how many round it, how many radians of them from its middle to its end, how high at its end (in
        // separations), and how fast (radians a second)
        static readonly double[] FoldRound = { 2, 3, 5 }, FoldOut = { 6.5, 12, 19 }, FoldHigh = { 0.022, 0.012, 0.006 }, FoldSpeed = { 0.30, 0.70, 1.30 };
        // (what is the same all round a ring, or all along a side, is worked out once for it: this runs for every picture)
        static readonly double[] FoldSin = new double[(FrontRings + 1) * FoldRound.Length], FoldCos = new double[FoldSin.Length], RoundSin = new double[FoldRound.Length], RoundCos = new double[FoldRound.Length];
        static readonly double[] FrontRows = new double[(FrontRings + 1) * 3 * FrontCells], FrontClot = new double[FrontRings + 1], FrontOwn = new double[FrontRings + 1], FrontBright = new double[FrontRings + 1];
        static readonly Rgba[] FrontTone = new Rgba[FrontRings + 1];

        static double FoldPhase(int k, double q, double seconds) { return FoldOut[k] * q - FoldSpeed[k] * seconds + k * 2.4; }

        // how far the waves lift it there. (In its very middle every side is the same place: they begin there from nothing.)
        static double Folds(double q, double angle, double seconds)
        {
            double all = 0;
            for (int k = 0; k < FoldRound.Length; k++) all += FoldHigh[k] * Math.Sin(FoldRound[k] * angle + FoldPhase(k, q, seconds));
            return all * q * q;
        }

        // shell: the picture of a thin shell; soft: that of a soft dot
        public static void Shock(ISkyMesh shell, ISkyMesh soft, Vec3d stronger, double strongRadius, Vec3d weaker, double weakRadius, Rgba colour,
                                 double seconds, float strength)
        {
            Vec3d apart = weaker - stronger;
            double length = apart.Length;
            if (!(strength > 0) || !(length > 0)) return;
            Vec3d u = apart * (1 / length), a, b;
            SkySurface.Frame(u, out a, out b);
            Vec3d apex = stronger + u * (length * 0.56);
            Rgba tone = Rgba.Lerp(colour, new Rgba(0.60f, 0.50f, 1f, 1f), 0.55f);       // hotter than either star: more violet
            int waves = FoldRound.Length, skins = FrontBehind.Length, previous = -1;
            for (int r = 0; r <= FrontRings; r++)
            {
                double q = (double)r / FrontRings;
                SkyNoise.Rows(q * 3 - seconds * 0.20, FrontCells, FrontRows, r * 3 * FrontCells);
                FrontClot[r] = SkyNoise.Round(FrontRows, r * 3 * FrontCells, 0, FrontCells);
                FrontOwn[r] = SkyShapes.Smooth(0, 0.3, q);
                FrontBright[r] = strength * FrontShine(q);
                FrontTone[r] = Rgba.Lerp(tone, White, (float)(0.25 * (1 - q) * (1 - q)));
                for (int k = 0; k < waves; k++)
                {
                    double phase = FoldPhase(k, q, seconds);
                    FoldSin[r * waves + k] = Math.Sin(phase);
                    FoldCos[r * waves + k] = Math.Cos(phase);
                }
            }
            for (int i = 0; i <= FrontRound; i++)
            {
                double turn = (double)i / FrontRound, angle = 2 * Math.PI * turn, cos = Math.Cos(angle), sin = Math.Sin(angle);
                Vec3d across = a * cos + b * sin, round = b * cos - a * sin;
                for (int k = 0; k < waves; k++)
                {
                    RoundSin[k] = Math.Sin(FoldRound[k] * angle);
                    RoundCos[k] = Math.Cos(FoldRound[k] * angle);
                }
                int first = -1;
                for (int r = 0; r <= FrontRings; r++)
                {
                    double q = (double)r / FrontRings, out_ = q * FrontReach, high = 0, steep = 0, aside = 0;
                    for (int k = 0; k < waves; k++)
                    {
                        double s = FoldSin[r * waves + k], c = FoldCos[r * waves + k], ks = RoundSin[k], kc = RoundCos[k];
                        double up = FoldHigh[k] * (s * kc + c * ks), wave = FoldHigh[k] * (c * kc - s * ks);
                        high += up;
                        steep += FoldOut[k] * wave;
                        aside += FoldRound[k] * wave;
                    }
                    Vec3d normal = (u - across * (2 * FrontBend * out_ + (2 * q * high + q * q * steep) / FrontReach) - round * (q * aside / FrontReach)).Normalized;
                    double clot = FrontClot[r] + (SkyNoise.Round(FrontRows, r * 3 * FrontCells, turn, FrontCells) - FrontClot[r]) * FrontOwn[r];
                    double light = FrontBright[r] * (0.45 + 1.1 * clot * clot);
                    for (int k = 0; k < skins; k++)
                    {
                        Vec3d at = apex + u * ((FrontBend * out_ * out_ + q * q * high + FrontBehind[k]) * length) + across * (out_ * length);
                        double facing = at.Length > 0 ? Vec3d.Dot(normal, at.Normalized) : 1;
                        int index = shell.Add(at, (float)(0.5 + 0.5 * facing), 0.5f, With(FrontTone[r], light * FrontLight[k]));
                        if (first < 0) first = index;
                    }
                }
                if (previous >= 0)
                    for (int r = 0; r < FrontRings; r++)
                        for (int k = 0; k < skins; k++)
                            shell.Quad(previous + r * skins + k, previous + (r + 1) * skins + k, first + r * skins + k, first + (r + 1) * skins + k);
                previous = first;
            }
            // The gas that streams out along it: broad faint veils, strands, and fine threads, each a stretch of the way.
            for (int k = 0; k < FrontLines; k++)
            {
                int kind = k % 6 < 3 ? 0 : k % 6 < 5 ? 1 : 2;       // 0 a veil, 1 a strand, 2 a thread
                double own = SkyNoise.Hash(k, 120), more = SkyNoise.Hash(k, 121), heading = 2 * Math.PI * (k * 0.381966 + 0.1 * own);
                double from = 0.02 + 0.40 * more * more, run = 0.42 + 0.34 * SkyNoise.Hash(k, 122);
                double broad = (kind == 0 ? 0.100 : kind == 1 ? 0.036 : 0.018) * (0.7 + 0.6 * own), shine = kind == 0 ? 0.17 : kind == 1 ? 0.17 : 0.10;
                for (int i = 0; i < FrontLinePoints; i++)
                {
                    double s = (double)i / (FrontLinePoints - 1), q = from + run * s, out_ = q * FrontReach;
                    // all of them bend the same way round, as the two stars go round each other
                    double angle = heading + 1.2 * q + 0.8 * (SkyNoise.Value(q * 2.2 - seconds * 0.05, k * 2.7) - 0.5);
                    double billow = 0.05 * q * (SkyNoise.Value(q * 3 - seconds * 0.10, k * 1.9 + 50) - 0.5);
                    Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle);
                    Vec3d at = apex + u * ((FrontBend * out_ * out_ + Folds(q, angle, seconds) + billow + 0.5 * FrontBehind[1]) * length) + across * (out_ * length);
                    double far = at.Length, half = length * broad * (0.70 + 0.65 * q);
                    double facing = far > 0 ? Math.Abs(Vec3d.Dot((u - across * (2 * FrontBend * out_)).Normalized, at)) / far : 1;
                    double clot = SkyNoise.Value(q * 5 - seconds * 0.40, k * 4.3);
                    // (from the side they lie behind one another, and the shell shows its edge: they would paint that over)
                    double light = strength * shine * FrontShine(q) * SkyShapes.Smooth(0, 0.5, s) * (1 - SkyShapes.Smooth(0.45, 1, s))
                                   * (kind == 0 ? 0.15 + 1.0 * clot : 0.10 + 1.8 * clot * clot) * (0.35 + 0.65 * SkyShapes.Smooth(0, 0.7, facing));
                    light *= SkyWind.Shows(at, stronger, strongRadius, 0.2, 0.88, half) * SkyWind.Shows(at, weaker, weakRadius, 0.2, 0.88, half);
                    SkyGas.Line(i, at, half, 0.08, With(Rgba.Lerp(tone, White, (float)(0.3 * clot * clot * (1 - 0.6 * q))), light));
                }
                SkyWind.Ribbon(soft, FrontLinePoints, true);
            }
            // and soft clouds that drift out with it, and fill what is between the lines
            Vec3d right, above;
            for (int k = 0; k < FrontClouds; k++)
            {
                double life = Frac(seconds * (0.035 + 0.020 * SkyNoise.Hash(k, 124)) + SkyNoise.Hash(k, 125)), q = 0.06 + 0.72 * life, out_ = q * FrontReach;
                double angle = 2 * Math.PI * k * 0.381966 + 1.2 * q;
                Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle);
                Vec3d at = apex + u * ((FrontBend * out_ * out_ + Folds(q, angle, seconds) + 0.5 * FrontBehind[1]) * length) + across * (out_ * length);
                double cloud = length * (0.075 + 0.13 * q) * (0.8 + 0.5 * SkyNoise.Hash(k, 126));
                double facing = at.Length > 0 ? Math.Abs(Vec3d.Dot((u - across * (2 * FrontBend * out_)).Normalized, at)) / at.Length : 1;
                double light = strength * 0.17 * FrontShine(q) * Math.Sin(Math.PI * life) * (0.15 + 0.85 * SkyShapes.Smooth(0, 0.7, facing)) * FrontFar(at, length)
                               * SkyWind.Shows(at, stronger, strongRadius, 0.2, 0.88, cloud) * SkyWind.Shows(at, weaker, weakRadius, 0.2, 0.88, cloud);
                if (!(light > 1.0 / 1024)) continue;
                SkyShapes.Facing(at, u, out right, out above);
                SkyShapes.Billboard(soft, at, right * cloud, above * cloud, With(tone, light));
            }
            // where they meet head on: a soft glow, flat from the side as the front is
            double middle = strength * FrontFar(apex, length);
            if (!(middle > 0)) return;
            SkyShapes.Facing(apex, u, out right, out above);
            double flat = Vec3d.Cross(u, apex).Length / apex.Length;
            for (int k = 0; k < 2; k++)
            {
                double size = length * (k == 0 ? 0.22 : 0.13), light = middle * (0.11 + 0.08 * k) * (0.7 + 0.3 * flat) * (0.9 + 0.1 * Math.Sin(seconds * 1.3 + k));
                SkyShapes.Billboard(soft, apex, right * size, above * (size * (1 - 0.65 * flat)), With(Rgba.Lerp(tone, White, 0.1f + 0.2f * k), light));
            }
        }

        // a soft light on it goes out as one comes near: from within the front it would lie over all one sees
        static double FrontFar(Vec3d at, double length) { return SkyShapes.Smooth(0.2, 0.8, at.Length / length); }

        // how bright the front is so far out from its middle: the farther, the more the winds only graze it
        static double FrontShine(double q) { return q < 1 ? (1 - SkyShapes.Smooth(0.30, 1, q)) / (1 + 4 * q * q) : 0; }
    }
}
