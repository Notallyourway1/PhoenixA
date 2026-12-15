using System;

// The wind a star blows off: short streaks of gas leaving it in all directions, gathered into a few streams that the
// star's turning winds into a spiral, and now and then a whole cloud thrown out behind a bright front.
// Engine-free like SkyShapes. How strong, far, fast and wound it is comes from the star's GlowStyle.
namespace PhoenixSky
{
    public static class SkyWind
    {
        const int CloudPuffs = 90, FrontPoints = 24, BandPoints = 40;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);

        static double Frac(double v) { return v - Math.Floor(v); }
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        // How much of a light at "point" reaches the eye past the star: all of it beside the star, "across" of it in
        // front of the face, none from behind. It changes over a rim just inside the star's edge, never at once, so
        // that nothing blinks as it goes behind or comes round. (Near to, the star's own ball hides what is behind it.)
        public static double Shows(Vec3d point, Vec3d centre, double radius, double across)
        {
            double far = point.Length;
            if (!(far > 0)) return 1;
            double along = Vec3d.Dot(centre, point) / far;                    // how far down this line of sight the star is
            if (!(along > 0)) return 1;
            double aside = Vec3d.Cross(centre, point).Length / far;           // and how far from its middle the line passes
            double beside = SkyShapes.Smooth(0.88 * radius, radius, aside);
            return beside + (1 - beside) * (along < far ? 0 : across);
        }

        struct Frame
        {
            public Vec3d One, Two, Pole;

            // pole: the axis the star turns on; meridian: any direction that turns with the world frame
            public Frame(Vec3d pole, Vec3d meridian)
            {
                Pole = pole.Normalized;
                Vec3d one = meridian - Pole * Vec3d.Dot(meridian, Pole);
                if (!(one.Length > 1e-6)) one = Vec3d.Cross(Pole, Math.Abs(Pole.x) < 0.9 ? new Vec3d(1, 0, 0) : new Vec3d(0, 0, 1));
                One = one.Normalized;
                Two = Vec3d.Cross(Pole, One).Normalized;
            }

            public Vec3d Direction(double latitude, double longitude)
            {
                double flat = Math.Cos(latitude);
                return One * (flat * Math.Cos(longitude)) + Two * (flat * Math.Sin(longitude)) + Pole * Math.Sin(latitude);
            }
        }

        // centre: from the camera; radius: the star's, same units; pole and meridian: see Frame.
        // streaks: a soft dot, stretched; puffs: a ragged cloud; bands: a ragged tongue that repeats along u (the
        // puffs' mesh if none is given).
        public static void Draw(ISkyMesh streaks, ISkyMesh puffs, Vec3d centre, Vec3d pole, Vec3d meridian, double radius, GlowStyle s,
                                Rgba colour, double seconds, float strength, ISkyMesh bands = null)
        {
            if (!(strength > 0) || !(radius > 0) || !(s.Wind > 0) || !(s.WindReach > 1.5)) return;
            Frame f = new Frame(pole, meridian);
            Bands(bands ?? puffs, f, centre, radius, s, colour, seconds, strength * s.Wind);
            Streaks(streaks, f, centre, radius, s, colour, seconds, strength * s.Wind);
            if (s.EjectionPeriod > 0) Ejections(puffs, bands ?? puffs, f, centre, radius, s, colour, seconds, strength * s.Wind);
        }

        // where stream k leaves the star (before its turning), and how high
        static void Stream(GlowStyle s, int k, int streams, out double latitude, out double longitude)
        {
            latitude = (SkyNoise.Hash(s.Seed + k, 604) - 0.5) * 0.9;
            longitude = 2 * Math.PI * (k + 0.5 * SkyNoise.Hash(s.Seed + k, 606)) / streams;
        }

        // The streams themselves: broken spiral tongues of gas, with clumps riding outwards along them.
        static void Bands(ISkyMesh mesh, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, double strength)
        {
            double span = s.WindReach - 1, spin = s.WindWinding * s.WindSpeed;
            int streams = Math.Max(1, s.WindStreams);
            for (int k = 0; k < streams; k++)
            {
                double latitude, start;
                Stream(s, k, streams, out latitude, out start);
                start += spin * seconds;
                double slid = Frac(s.WindSpeed * seconds / 4);       // the picture on it rides outwards with the gas
                int previous = -1;
                for (int i = 0; i < BandPoints; i++)
                {
                    double q = (double)i / (BandPoints - 1), r = 1.05 + span * 0.85 * q;
                    Vec3d at = centre + f.Direction(latitude, start - s.WindWinding * (r - 1)) * (radius * r);
                    Vec3d next = centre + f.Direction(latitude, start - s.WindWinding * (r - 0.9)) * (radius * (r + 0.1));
                    double away = at.Length;
                    double clump = SkyNoise.Value((r - s.WindSpeed * seconds) * 1.3, k * 7.3 + s.Seed % 41);
                    // mostly thin, with thick knots: an even ribbon reads as a pipe
                    double light = strength * 0.24 * SkyShapes.Smooth(0, 0.12, q) * Math.Pow(1 - q, 1.3) * (0.1 + 2.4 * clump * clump)
                                   * SkyShapes.Smooth(0.5, 2.5, away / radius)
                                   * Shows(at, centre, radius, 0.15);          // across the face a band is a smear of paint
                    double half = Math.Min(radius * (0.09 + 0.09 * r) * (0.55 + 0.9 * clump), 0.05 * away);
                    Vec3d side = SkyMath.RibbonSide(at, next - at) * half;
                    Rgba c = With(Rgba.Lerp(colour, White, (float)(0.3 * (1 - q))), light);
                    float u = (float)((r - 1.05) / 4 - slid + 0.37 * k);
                    int index = mesh.Add(at - side, u, 0f, c);
                    mesh.Add(at + side, u, 1f, c);
                    if (previous >= 0) mesh.Quad(previous, previous + 1, index, index + 1);
                    previous = index;
                }
            }
        }

        static void Streaks(ISkyMesh mesh, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, double strength)
        {
            double span = s.WindReach - 1, spin = s.WindWinding * s.WindSpeed;     // so that each streak flies straight out
            int streams = Math.Max(1, s.WindStreams);
            for (int i = 0; i < s.WindCount; i++)
            {
                int seed = s.Seed + i * 13;
                double t = Frac(seconds * s.WindSpeed * (0.75 + 0.5 * SkyNoise.Hash(seed, 601)) / span + SkyNoise.Hash(seed, 602));
                double light = 0.36 * strength * SkyShapes.Smooth(0, 0.07, t) * Math.Pow(1 - t, 1.1) * (0.45 + 0.55 * SkyNoise.Hash(seed, 603));
                if (!(light > 1.0 / 255)) continue;

                double latitude, longitude;
                if (i % 5 < 3)
                {
                    // in a stream: they all leave from about the same spot, which the star carries round
                    int k = i % streams;
                    Stream(s, k, streams, out latitude, out longitude);
                    latitude += (SkyNoise.Hash(seed, 605) - 0.5) * 0.35;
                    longitude += (SkyNoise.Hash(seed, 607) - 0.5) * 0.4;
                    light *= 1.2;
                }
                else
                {
                    double z = 2 * SkyNoise.Hash(seed, 608) - 1;            // thicker round the middle than at the poles
                    latitude = Math.Asin(Math.Sign(z) * Math.Pow(Math.Abs(z), 1.4));
                    longitude = 2 * Math.PI * SkyNoise.Hash(seed, 609);
                }
                longitude += spin * seconds;

                double at = 1.06 + (span - 0.06) * Math.Pow(t, 1.2);        // it gathers speed on the way out
                double from = Math.Max(1.01, at - 0.18 - 0.05 * at);      // soft wisps: long thin bright ones are scratches
                Vec3d head = centre + f.Direction(latitude, longitude - s.WindWinding * (at - 1)) * (radius * at);
                Vec3d tail = centre + f.Direction(latitude, longitude - s.WindWinding * (from - 1)) * (radius * from);
                Vec3d along = head - tail;
                double away = head.Length;
                if (!(away > 0) || !(along.Length > 0)) continue;
                // one in the camera's face would lie across the whole view: they fade as they come near
                light *= SkyShapes.Smooth(0.2, 1.5, away / radius) * (1 - SkyShapes.Smooth(0.1, 0.2, along.Length / away));
                // across the face they look like scratches
                double front = light * Shows(head, centre, radius, 0.2), back = light * Shows(tail, centre, radius, 0.2);
                if (!(Math.Max(front, back) > 1.0 / 255)) continue;

                double half = radius * (0.035 + 0.011 * at);
                half = Math.Min(Math.Max(half, 0.0028 * away), 0.011 * away);
                Vec3d side = SkyMath.RibbonSide(head, along) * half;
                Rgba c = Rgba.Lerp(colour, White, (float)(0.4 * (1 - t)));
                int a = mesh.Add(tail - side, 0f, 0f, With(c, back));
                mesh.Add(tail + side, 0f, 1f, With(c, back));
                mesh.Add(head - side, 1f, 0f, With(c, front));
                mesh.Add(head + side, 1f, 1f, With(c, front));
                mesh.Quad(a, a + 1, a + 2, a + 3);
            }
        }

        // The current and the last eruption: a loose cloud, and a bright arc along its front.
        static void Ejections(ISkyMesh mesh, ISkyMesh arc, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds,
                              double strength)
        {
            double reach = s.WindReach * 1.1, speed = s.WindSpeed * 1.5;
            int now = (int)Math.Floor(seconds / s.EjectionPeriod);
            for (int n = now - 1; n <= now; n++)
            {
                int seed = s.Seed + n * 7919;
                double age = seconds - (n + 0.6 * SkyNoise.Hash(seed, 700)) * s.EjectionPeriod;
                if (!(age > 0)) continue;
                double front = 1 + speed * age;
                if (front >= reach) continue;
                double life = (front - 1) / (reach - 1);
                double light = strength * SkyShapes.Smooth(0, 0.06, life) * Math.Pow(1 - life, 1.3);
                if (!(light > 1.0 / 255)) continue;

                double latitude = Math.Asin(1.6 * SkyNoise.Hash(seed, 701) - 0.8), longitude = 2 * Math.PI * SkyNoise.Hash(seed, 702);
                Vec3d out_ = f.Direction(latitude, longitude);
                Vec3d across = Vec3d.Cross(out_, Math.Abs(Vec3d.Dot(out_, f.Pole)) < 0.9 ? f.Pole : f.One).Normalized;
                Vec3d third = Vec3d.Cross(out_, across).Normalized;
                Rgba cloud = Rgba.Lerp(colour, new Rgba(1f, 0.45f, 0.30f, 1f), 0.35f);

                for (int i = 0; i < CloudPuffs; i++)
                {
                    double wide = 0.5 * Math.Sqrt(SkyNoise.Hash(seed, 800 + i)), turn = 2 * Math.PI * SkyNoise.Hash(seed, 900 + i);
                    Vec3d direction = (out_ + (across * Math.Cos(turn) + third * Math.Sin(turn)) * Math.Tan(wide)).Normalized;
                    double r = Math.Max(1.05, front * (0.68 + 0.3 * SkyNoise.Hash(seed, 1000 + i)));
                    Vec3d at = centre + direction * (radius * r);
                    double shows = Shows(at, centre, radius, 0.12);          // head on, only a faint halo
                    if (!(shows > 0)) continue;
                    Vec3d right, up;
                    SkyShapes.Facing(at, f.Pole, out right, out up);
                    double size = Math.Min(radius * (0.13 + 0.075 * r) * (0.6 + 0.9 * SkyNoise.Hash(seed, 1100 + i)), 0.07 * at.Length);
                    // turned every which way, and slowly tumbling, so that the one picture never shows as a repeat
                    double roll = 2 * Math.PI * SkyNoise.Hash(seed, 1200 + i) + age * 0.3 * (SkyNoise.Hash(seed, 1300 + i) - 0.5);
                    Vec3d one = right * Math.Cos(roll) + up * Math.Sin(roll), two = up * Math.Cos(roll) - right * Math.Sin(roll);
                    SkyShapes.Billboard(mesh, at, one * size, two * size,
                                        With(cloud, light * 0.40 * SkyShapes.Smooth(0.2, 1.5, at.Length / radius) * shows));
                }

                // the front: an arc across the way it is going, as wide as the cloud
                Vec3d side = Vec3d.Cross(centre.Normalized, out_);
                side = side.Length > 1e-3 ? side.Normalized : across;
                int previous = -1;
                for (int i = 0; i < FrontPoints; i++)
                {
                    double q = (double)i / (FrontPoints - 1), angle = (q - 0.5) * 1.1;
                    Vec3d direction = out_ * Math.Cos(angle) + side * Math.Sin(angle);
                    double bulge = 1 + 0.08 * (SkyNoise.Value(q * 5 + seed % 41, seconds * 0.4) - 0.5);
                    Vec3d at = centre + direction * (radius * front * bulge);
                    double thick = Math.Min(radius * (0.09 + 0.06 * front), 0.045 * at.Length);
                    Rgba c = With(Rgba.Lerp(cloud, White, 0.35f),
                                  light * 1.3 * Math.Sin(Math.PI * q) * SkyShapes.Smooth(0.2, 1.5, at.Length / radius)
                                  * Shows(at, centre, radius, 0.1));
                    float u = (float)(q * 1.6 + (seed % 7) * 0.13);
                    int index = arc.Add(at - direction * thick, u, 0f, c);
                    arc.Add(at + direction * thick, u, 1f, c);
                    if (previous >= 0) arc.Quad(previous, previous + 1, index, index + 1);
                    previous = index;
                }
            }
        }
    }
}
