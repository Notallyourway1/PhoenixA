using System;

// What makes a star look alive, on top of its face and corona: the light spilling over its edge, the jagged fringe
// there, a bright network creeping across the face, arches of gas over its spot groups, sudden flares, a magnetar's
// field and beams, and the gas that passes between close pairs. Engine-free like SkyShapes.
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
        // on the face, from the middle of the disk to the horizon; then outwards from it, in radii
        static readonly double[] CapShares = { 0, 0.55, 0.84, 0.95, 1 };
        static readonly double[] CapLight = { 0.012, 0.022, 0.07, 0.19, 0.40 };
        static readonly double[] HaloOut = { 0.025, 0.075, 0.18, 0.45, 1.0 };
        static readonly double[] HaloLight = { 0.46, 0.27, 0.125, 0.045, 0 };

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
            int rows = CapShares.Length + HaloOut.Length, first = -1, previous = -1;
            double horizon = Math.Acos(cos);
            Vec3d middle = centre + toEye * (size * cos);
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
                    if (r < CapShares.Length)
                    {
                        double theta = CapShares[r] * horizon;
                        at = centre + (toEye * Math.Cos(theta) + across * Math.Sin(theta)) * size;
                        alpha = light * CapLight[r];
                        tone = Rgba.Lerp(colour, White, 0.35f);
                    }
                    else
                    {
                        int k = r - CapShares.Length;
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
            double[] rind = { -0.001, 0.0045, 0.013 };
            double[] rindLight = { 0.10, 0.30, 0 };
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

        // ---- arches of glowing gas from spot to spot, standing clear of the face ----
        public static void Arches(ISkyMesh mesh, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds,
                                  float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Spots <= 0 || s.Surface == SkySurface.None) return;
            double light = strength * SkyShapes.Smooth(0.006, 0.03, Math.Asin(Math.Min(1.0, radius / centre.Length)));
            if (!(light > 0.01)) return;
            Vec3d east, front;
            SkySurface.Frame(pole, out east, out front);
            Rgba tone = Rgba.Lerp(Rgba.Lerp(colour, new Rgba(1f, 0.62f, 0.40f, 1f), 0.45f), White, 0.25f);
            const int Points = 24, PerGroup = 5;
            for (int g = 0; g < s.Spots; g++)
                for (int n = 0; n < PerGroup; n++)
                {
                    double latitude, longitude, size, toLatitude, toLongitude, toSize;
                    int k = 1 + n % 2, id = g * PerGroup + n;
                    GroupPlace(s, g, 0, seconds, out latitude, out longitude, out size);
                    GroupPlace(s, g, k, seconds, out toLatitude, out toLongitude, out toSize);
                    double jitter = size * 1.3;
                    Vec3d from = SkySurface.Direction(pole, east, front, latitude + jitter * (SkyNoise.Hash(s.Seed, 900 + id) - 0.5),
                                                      longitude + jitter * (SkyNoise.Hash(s.Seed, 940 + id) - 0.5));
                    Vec3d to = SkySurface.Direction(pole, east, front, toLatitude + jitter * (SkyNoise.Hash(s.Seed, 980 + id) - 0.5),
                                                    toLongitude + jitter * (SkyNoise.Hash(s.Seed, 1020 + id) - 0.5));
                    // each arch rises, stands and fails in its own time
                    double life = Frac(seconds / (15 + 14 * SkyNoise.Hash(s.Seed, 1060 + id)) + SkyNoise.Hash(s.Seed, 1100 + id));
                    double swell = Math.Sqrt(Math.Sin(Math.PI * life));
                    double height = (0.025 + 0.12 * SkyNoise.Hash(s.Seed, 1140 + id)) * (0.55 + 0.45 * swell)
                                    * (1 + 0.12 * Math.Sin(seconds * 0.4 + id));
                    Vec3d previousAt = new Vec3d();
                    int previous = -1;
                    for (int i = 0; i < Points; i++)
                    {
                        double q = (double)i / (Points - 1), arch = Math.Sin(Math.PI * q);
                        Vec3d direction = (from * (1 - q) + to * q).Normalized;
                        Vec3d at = centre + direction * (radius * (1.004 + height * arch));
                        Vec3d next = centre + (from * (1 - q - 0.04) + to * (q + 0.04)).Normalized
                                     * (radius * (1.004 + height * Math.Sin(Math.PI * Math.Min(1, q + 0.04))));
                        if (SkyWind.Behind(at, centre, radius)) { previous = -1; continue; }
                        double half = Math.Min(radius * (0.0028 + 0.0030 * arch), 0.004 * at.Length);
                        Vec3d side = SkyMath.RibbonSide(at, i + 1 < Points ? next - at : at - previousAt) * half;
                        previousAt = at;
                        double bright = 0.35 + 1.0 * SkyNoise.Value(q * 7 - seconds * 0.9, id + 0.5);
                        Rgba c = With(tone, light * 0.62 * swell * bright);
                        int index = mesh.Add(at - side, 0f, 0.5f, c);
                        mesh.Add(at + side, 1f, 0.5f, c);
                        if (previous >= 0) mesh.Quad(previous, previous + 1, index, index + 1);
                        previous = index;
                    }
                }
        }

        // ---- flares: a spot group suddenly blazes and dies away ----
        public static double FlareEnvelope(GlowStyle s, int group, double seconds)
        {
            double restless = Math.Max(0.55, Math.Min(1.8, (s.EjectionPeriod > 0 ? s.EjectionPeriod : 30) / 22.0));
            double period = (18 + 34 * SkyNoise.Hash(s.Seed, 720 + group)) * restless;
            double t = Frac(seconds / period + SkyNoise.Hash(s.Seed, 740 + group)) * period;      // seconds into it
            return t < 0.6 ? t / 0.6 : Math.Exp(-(t - 0.6) / 1.7);
        }

        public static void Flares(ISkyMesh patches, ISkyMesh glows, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour,
                                  double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Spots <= 0 || s.Surface == SkySurface.None) return;
            Vec3d toEye = centre.Normalized * -1, east, front;
            SkySurface.Frame(pole, out east, out front);
            double horizon = SkySurface.Horizon(radius, centre.Length);
            for (int g = 0; g < s.Spots; g++)
            {
                double burst = FlareEnvelope(s, g, seconds);
                if (burst < 0.03) continue;
                double latitude, longitude, size;
                GroupPlace(s, g, 1, seconds, out latitude, out longitude, out size);
                Vec3d middle = SkySurface.Direction(pole, east, front, latitude, longitude + size);
                if (Vec3d.Dot(middle, toEye) <= horizon) continue;
                Rgba hot = Rgba.Lerp(colour, White, 0.75f);
                // two ragged ribbons either side of the line between the spots, and the light round them
                for (int side = -1; side <= 1; side += 2)
                    for (int i = 0; i < 4; i++)
                    {
                        Vec3d at = SkySurface.Direction(pole, east, front, latitude + side * size * (0.45 + 0.12 * i),
                                                        longitude + size * (1.8 - i * 0.9));
                        SkySurface.Patch(patches, centre, radius * 1.002, at, size * 0.42, s.Seed + g * 31 + i + side * 7,
                                         With(hot, strength * burst * 0.85));
                    }
                Vec3d above = centre + middle * (radius * 1.02);
                Vec3d right, up;
                SkyShapes.Facing(above, pole, out right, out up);
                double wide = Math.Min(radius * size * 3.2 * (0.6 + 0.4 * burst), 0.12 * above.Length);
                SkyShapes.Billboard(glows, above, right * wide, up * wide, With(hot, strength * burst * 0.55));
            }
        }

        // ---- a magnetar: the loops of its field, turning with it, and a beam from each magnetic pole ----
        static readonly double[] Shells = { 7, 15, 32 };

        public static void Magnet(ISkyMesh mesh, Vec3d centre, Vec3d pole, Vec3d meridian, double radius, GlowStyle s, Rgba colour,
                                  double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            Vec3d p = pole.Normalized;
            Vec3d one = meridian - p * Vec3d.Dot(meridian, p);
            one = one.Length > 1e-6 ? one.Normalized : SkyMath.RibbonSide(p, new Vec3d(1, 0, 0));
            Vec3d two = Vec3d.Cross(p, one).Normalized;
            double spin = 2 * Math.PI * Frac(seconds / 3.76), tilt = 0.45;      // the magnetic axis leans from the spin axis
            Vec3d m = (p * Math.Cos(tilt) + (one * Math.Cos(spin) + two * Math.Sin(spin)) * Math.Sin(tilt)).Normalized;
            Vec3d e1, e2;
            SkySurface.Frame(m, out e1, out e2);
            // carry the loops round with the axis
            Vec3d turned1 = e1 * Math.Cos(spin) + e2 * Math.Sin(spin), turned2 = e2 * Math.Cos(spin) - e1 * Math.Sin(spin);
            Rgba tone = Rgba.Lerp(colour, new Rgba(0.55f, 0.70f, 1f, 1f), 0.6f);
            const int Points = 48, Azimuths = 7;
            for (int shell = 0; shell < Shells.Length; shell++)
                for (int j = 0; j < Azimuths; j++)
                {
                    double l = Shells[shell], azimuth = 2 * Math.PI * j / Azimuths + 0.45 * shell, reach = Math.Acos(Math.Sqrt(1 / l));
                    Vec3d across = turned1 * Math.Cos(azimuth) + turned2 * Math.Sin(azimuth);
                    int previous = -1;
                    Vec3d last = new Vec3d();
                    for (int i = 0; i < Points; i++)
                    {
                        double lambda = reach * (2.0 * i / (Points - 1) - 1), c = Math.Cos(lambda);
                        Vec3d at = centre + (across * c + m * Math.Sin(lambda)) * (radius * l * c * c);
                        double lambdaNext = lambda + 0.02, cn = Math.Cos(lambdaNext);
                        Vec3d next = centre + (across * cn + m * Math.Sin(lambdaNext)) * (radius * l * cn * cn);
                        double half = Math.Min(radius * 0.11 * Math.Sqrt(l), 0.003 * at.Length);
                        if (SkyWind.Behind(at, centre, radius) || half > 0.05 * (at - centre).Length + radius) { previous = -1; continue; }
                        Vec3d side = SkyMath.RibbonSide(at, i + 1 < Points ? next - at : at - last) * half;
                        last = at;
                        double current = 0.45 + 1.1 * SkyNoise.Value(lambda * 7 - seconds * 3.1, j + shell * 11 + 0.5);
                        Rgba colourAt = With(tone, strength * 0.55 * current / Math.Sqrt(1 + shell));
                        int index = mesh.Add(at - side, 0f, 0.5f, colourAt);
                        mesh.Add(at + side, 1f, 0.5f, colourAt);
                        if (previous >= 0) mesh.Quad(previous, previous + 1, index, index + 1);
                        previous = index;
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
                        double half = Math.Min((radius * 0.35 + r * 0.028) * (skin == 0 ? 1 : 3.2), 0.03 * at.Length);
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

        // ---- gas drawn off one star of a pair, curving over to the other and winding in round it ----
        // donor, taker: their middles. heading: the way the donor moves round the taker.
        public static void Stream(ISkyMesh glows, Vec3d donor, Vec3d taker, double donorRadius, Vec3d heading, Rgba colour,
                                  double seconds, float strength)
        {
            Vec3d apart = taker - donor;
            double length = apart.Length;
            if (!(strength > 0) || !(length > donorRadius)) return;
            Vec3d u = apart * (1 / length);
            Vec3d v = heading - u * Vec3d.Dot(heading, u);
            v = v.Length > 1e-9 ? v.Normalized : SkyMath.RibbonSide(u, new Vec3d(0, 1, 0));
            double near = length * 0.17, lag = length * 0.16;
            const int Fall = 36, Wind = 96;
            Vec3d[] path = new Vec3d[Fall + Wind];
            double[] wide = new double[Fall + Wind];
            for (int i = 0; i < Fall; i++)
            {
                double q = (double)i / Fall;
                path[i] = donor + u * (donorRadius * 0.97 + q * (length - near - donorRadius * 0.97)) + v * (lag * q * q);
                wide[i] = donorRadius * (0.30 - 0.21 * Math.Sqrt(q));
            }
            // round the taker: it joins at (u: -near, v: lag) and spirals in the way the pair turns
            double start = Math.Atan2(lag, near), from = Math.Sqrt(near * near + lag * lag);
            for (int i = 0; i < Wind; i++)
            {
                double q = (double)i / (Wind - 1), angle = start + q * 4.2 * Math.PI, r = from * Math.Pow(0.10, q);
                path[Fall + i] = taker + (u * -Math.Cos(angle) + v * Math.Sin(angle)) * r;
                wide[Fall + i] = donorRadius * 0.07 * (1 - 0.6 * q) * (1 + 1.5 * SkyShapes.Smooth(0, 0.4, q));
            }
            Rgba tone = Rgba.Lerp(colour, new Rgba(1f, 0.52f, 0.26f, 1f), 0.65f);
            // the body of the stream: a bright thread inside a broad soft one
            for (int skin = 0; skin < 2; skin++)
            {
                int previous = -1;
                for (int i = 0; i < path.Length; i++)
                {
                    Vec3d at = path[i];
                    Vec3d along = i + 1 < path.Length ? path[i + 1] - at : at - path[i - 1];
                    double half = Math.Min(wide[i] * (skin == 0 ? 0.9 : 3.2), 0.05 * at.Length);
                    Vec3d side = SkyMath.RibbonSide(at, along) * half;
                    double q = (double)i / (path.Length - 1);
                    double clump = SkyNoise.Value(q * 26 - seconds * 1.1, skin * 3.5);
                    double fade = SkyShapes.Smooth(0, 0.04, q) * (1 - SkyShapes.Smooth(0.82, 1, q));
                    // hotter and brighter the deeper it falls
                    Rgba c = With(Rgba.Lerp(tone, White, (float)(0.75 * q * q)),
                                  strength * fade * (skin == 0 ? 0.42 : 0.20) * (0.35 + 1.3 * clump));
                    int index = glows.Add(at - side, 0f, 0.5f, c);
                    glows.Add(at + side, 1f, 0.5f, c);
                    if (previous >= 0) glows.Quad(previous, previous + 1, index, index + 1);
                    previous = index;
                }
            }
            // and clots of gas riding down it
            const int Clots = 220;
            for (int i = 0; i < Clots; i++)
            {
                double q = Frac((i + SkyNoise.Hash(i, 77)) / Clots + seconds * 0.035);
                double place = q * (path.Length - 1);
                int k = Math.Min(path.Length - 2, (int)place);
                Vec3d at = path[k] + (path[k + 1] - path[k]) * (place - k);
                Vec3d across = SkyMath.RibbonSide(at, path[k + 1] - path[k]);
                double spread = wide[k] * 2.2;
                at = at + across * (spread * (SkyNoise.Hash(i, 78) - 0.5)) + v * (spread * 0.4 * (SkyNoise.Hash(i, 79) - 0.5));
                double fade = SkyShapes.Smooth(0, 0.05, q) * (1 - SkyShapes.Smooth(0.8, 1, q));
                double size = Math.Min(wide[k] * (0.8 + 2.0 * SkyNoise.Hash(i, 80)), 0.05 * at.Length);
                Vec3d right1, up1;
                SkyShapes.Facing(at, v, out right1, out up1);
                SkyShapes.Billboard(glows, at, right1 * size, up1 * size,
                                    With(Rgba.Lerp(tone, White, (float)(0.6 * q)), strength * fade * (0.10 + 0.20 * SkyNoise.Hash(i, 81))));
            }
            // the donor is drawn out to a point towards its partner, and a hot knot marks where the fall ends
            Vec3d nose = donor + u * donorRadius, right, up;
            SkyShapes.Facing(nose, v, out right, out up);
            double bulge = Math.Min(donorRadius * 0.6, 0.1 * nose.Length);
            SkyShapes.Billboard(glows, nose, right * bulge, up * bulge, With(tone, strength * 0.45));
            Vec3d strike = path[Fall];
            SkyShapes.Facing(strike, v, out right, out up);
            double knot = Math.Min(length * 0.08, 0.08 * strike.Length);
            SkyShapes.Billboard(glows, strike, right * knot, up * knot,
                                With(Rgba.Lerp(tone, White, 0.55f), strength * 0.65 * (0.8 + 0.2 * Math.Sin(seconds * 3.3))));
            SkyShapes.Billboard(glows, taker, right * (knot * 0.8), up * (knot * 0.8), With(White, strength * 0.7));
        }

        // ---- where the winds of a close pair of massive stars run into each other: a glowing bowed front ----
        public static void Shock(ISkyMesh sheet, ISkyMesh glows, Vec3d stronger, Vec3d weaker, Rgba colour, double seconds,
                                 float strength)
        {
            Vec3d apart = weaker - stronger;
            double length = apart.Length;
            if (!(strength > 0) || !(length > 0)) return;
            Vec3d u = apart * (1 / length), a, b;
            SkySurface.Frame(u, out a, out b);
            Vec3d apex = stronger + u * (length * 0.56);
            const int Rings = 14;
            const double Reach = 0.62, Bend = 0.6;          // how far it spreads, and how sharply it bows, in separations
            Rgba tone = Rgba.Lerp(colour, new Rgba(0.60f, 0.72f, 1f, 1f), 0.4f);
            // two skins of streaks flowing outwards over each other
            for (int skin = 0; skin < 2; skin++)
            {
                int previous = -1;
                double slide = Frac(seconds * (skin == 0 ? 0.09 : 0.055));
                for (int i = 0; i <= Around; i++)
                {
                    double turn = (double)i / Around, angle = 2 * Math.PI * turn;
                    Vec3d across = a * Math.Cos(angle) + b * Math.Sin(angle);
                    int first = -1;
                    for (int r = 0; r <= Rings; r++)
                    {
                        double q = (double)r / Rings, out_ = q * Reach * length;
                        // it bends round the star with the weaker wind
                        Vec3d at = apex + u * (Bend * out_ * out_ / length + 0.02 * skin * length) + across * out_;
                        // seen along its own surface the glow would pile up into a hard line: thinned there
                        Vec3d normal = (u - across * (2 * Bend * out_ / length)).Normalized;
                        double facing = at.Length > 0 ? Math.Abs(Vec3d.Dot(normal, at.Normalized)) : 1;
                        double ripple = SkyNoise.Loop(q * 4 - seconds * 0.35 + skin * 9, turn, 9, 3);
                        double alpha = strength * (skin == 0 ? 2.1 : 1.6) * Math.Pow(1 - q, 1.4) * (0.2 + 2.2 * ripple * ripple)
                                       * (0.28 + 0.72 * facing * facing);
                        int index = sheet.Add(at, (float)(turn * 5 + skin * 0.4), (float)(q * 1.3 - slide),
                                              With(Rgba.Lerp(tone, White, (float)(0.6 * (1 - q) * (1 - q))), alpha));
                        if (r == 0) first = index;
                    }
                    if (previous >= 0)
                        for (int r = 0; r < Rings; r++) sheet.Quad(previous + r, previous + r + 1, first + r, first + r + 1);
                    previous = first;
                }
            }
            Vec3d right, up;
            SkyShapes.Facing(apex, u, out right, out up);
            double size = Math.Min(length * 0.26, 0.2 * apex.Length);
            SkyShapes.Billboard(glows, apex, right * size, up * size,
                                With(Rgba.Lerp(tone, White, 0.4f), strength * 0.42 * (0.85 + 0.15 * Math.Sin(seconds * 2.1))));
        }
    }
}
