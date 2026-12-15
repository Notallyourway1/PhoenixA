using System;

// The face of a star: a turning ball with its own grain, darker and redder towards the edge as real stars are, with
// groups of spots that ride round on it. Engine-free, so the tests and the preview tool can look at it.
namespace PhoenixSky
{
    public static class SkySurface
    {
        // the grains a face may wear: none (a neutron star, a black hole, a star lost in dust), faint mottling (hot
        // stars), fine granules (stars like the Sun) or a few huge convection cells (giants)
        public const int None = 0, Smooth = 1, Granules = 2, Cells = 3;
        public static readonly string[] Textures = { null, "Smooth", "Granules", "Cells" };

        public const int Columns = 72, Rows = 36;
        const int Rim = 14;                            // points round a spot

        // 1 at the middle of the disk (mu 1), darker towards the edge (mu 0)
        public static double Darkening(double mu, double strength)
        {
            mu = Math.Max(0, Math.Min(1, mu));
            return 1 - strength * (0.8 * (1 - mu) + 0.2 * (1 - mu * mu));
        }

        // The colour of the face where the line of sight meets it at "mu". The middle burns towards white; the edge is
        // dimmer, and dimmer in blue than in red, as it is in photographs of the Sun.
        public static Rgba Shade(Rgba colour, GlowStyle s, double mu, float strength)
        {
            float white = (float)(s.Heat * Math.Max(0, mu));
            Rgba c = Rgba.Lerp(colour, new Rgba(1f, 1f, 1f, 1f), white);
            c.r = (float)Math.Min(1, Darkening(mu, s.LimbDarkening * 0.75) * s.TintR * c.r);
            c.g = (float)Math.Min(1, Darkening(mu, s.LimbDarkening) * s.TintG * c.g);
            c.b = (float)Math.Min(1, Darkening(mu, Math.Min(1, s.LimbDarkening * 1.25)) * s.TintB * c.b);
            c.a = strength;
            return c;
        }

        // Two directions square to the pole, to measure longitude from. They are taken from the upright axis, the one
        // KSP turns its world about, so they turn with the pole when the world does. Nothing but a pole that is upright
        // itself needs another: a second one to change over to, for poles that lean over, makes all that is laid out on
        // a turning direction leap round at the change.
        public static void Frame(Vec3d pole, out Vec3d east, out Vec3d front)
        {
            front = Vec3d.Cross(pole, new Vec3d(0, 1, 0));
            if (!(front.Length > 1e-7)) front = Vec3d.Cross(pole, new Vec3d(1, 0, 0));
            front = front.Normalized;
            east = Vec3d.Cross(front, pole).Normalized;
        }

        public static Vec3d Direction(Vec3d pole, Vec3d east, Vec3d front, double latitude, double longitude)
        {
            double c = Math.Cos(latitude);
            return pole * Math.Sin(latitude) + (front * Math.Cos(longitude) + east * Math.Sin(longitude)) * c;
        }

        // How much of the ball can be seen from the camera: the cap whose points lie within this cosine of the line to it.
        // From close by that is much less than half. A point beyond it is brought to the horizon, so the outline stays a
        // clean circle and nothing from the far side shows through.
        public static double Horizon(double radius, double distance)
        {
            return distance > 0 ? Math.Min(0.9995, radius / distance) : 0;
        }

        // mu: the cosine between the surface and the line of sight there, 1 face on, 0 on the horizon
        static Vec3d OnFace(Vec3d direction, Vec3d toEye, double radius, double distance, out double mu)
        {
            double limit = Horizon(radius, distance), c = Vec3d.Dot(direction, toEye);
            if (c >= limit)
            {
                double line = Math.Sqrt(Math.Max(1e-30, distance * distance - 2 * distance * radius * c + radius * radius));
                mu = Math.Max(0, (distance * c - radius) / line);
                return direction;
            }
            mu = 0;
            return toEye * limit + (direction - toEye * c).Normalized * Math.Sqrt(1 - limit * limit);
        }

        // centre: of the star, in metres from the camera. pole: its axis, unit. The texture covers the whole ball once.
        public static void Ball(ISkyMesh face, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds,
                                float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Surface == None) return;
            double turned = 2 * Math.PI * (seconds * s.SurfaceTurn % 1.0);
            // a hair outside the game's own ball, so as to cover it
            Func<double, double, double> swell = null;
            if (s.Lumpy > 0) swell = delegate(double latitude, double longitude) { return 1 + s.Lumpy * Lump(s.Seed, latitude, longitude, seconds); };
            Sheet(face, centre, pole, radius * 1.002, turned, false, delegate(double mu) { return Shade(colour, s, mu, strength); }, swell);
        }

        // How far a restless giant's surface stands out at a place on it, 0..1. Only ever outwards: inwards, the
        // game's plain ball would show round the edge. latitude, longitude are the surface's own, so it turns with it.
        public static double Lump(int seed, double latitude, double longitude, double seconds)
        {
            double c = Math.Cos(latitude), x = c * Math.Cos(longitude), y = Math.Sin(latitude), z = c * Math.Sin(longitude);
            double t = seconds * 0.02 + seed % 31;
            double n = (SkyNoise.Value(x * 2.3 + t, y * 2.3 + 5.1) + SkyNoise.Value(y * 2.3 + 9.4, z * 2.3 - t) + SkyNoise.Value(z * 2.3 - t + 2.2, x * 2.3)) / 3;
            return Math.Max(0, Math.Min(1, (n - 0.3) * 2.2));
        }

        // One skin over the near side of the ball, "size" from its middle, its picture turned by "turned" radians and
        // mirrored or not. "shade" gives the colour where the line of sight meets it at mu.
        public static void Sheet(ISkyMesh face, Vec3d centre, Vec3d pole, double size, double turned, bool mirrored,
                                 Func<double, Rgba> shade, Func<double, double, double> swell = null)
        {
            Vec3d toEye = (centre * -1).Normalized, east, front;
            Frame(pole, out east, out front);
            double distance = centre.Length, horizon = Horizon(size, distance);
            int[] last = new int[Rows + 1], here = new int[Rows + 1];
            bool[] lastSeen = new bool[Rows + 1], hereSeen = new bool[Rows + 1];
            for (int i = 0; i <= Columns; i++)
            {
                double longitude = 2 * Math.PI * i / Columns + turned;
                float u = mirrored ? 1f - (float)i / Columns : (float)i / Columns;
                for (int j = 0; j <= Rows; j++)
                {
                    double latitude = Math.PI * j / Rows - Math.PI / 2, mu;
                    Vec3d d = Direction(pole, east, front, latitude, longitude);
                    hereSeen[j] = Vec3d.Dot(d, toEye) > horizon;
                    Vec3d on = OnFace(d, toEye, size, distance, out mu);
                    double reach = size;
                    if (swell != null)
                    {
                        double high = latitude, round = 2 * Math.PI * (i % Columns) / Columns;
                        if (!hereSeen[j])
                        {
                            // brought to the edge, it stands as high as the edge does there, or the outline would shift
                            // whenever another piece of the face comes round
                            high = Math.Asin(Math.Max(-1, Math.Min(1, Vec3d.Dot(on, pole))));
                            round = Math.Atan2(Vec3d.Dot(on, east), Vec3d.Dot(on, front)) - turned;
                        }
                        reach = size * swell(high, round);
                    }
                    here[j] = face.Add(centre + on * reach, u, (float)j / Rows, shade(mu));
                }
                if (i > 0)
                    for (int j = 0; j < Rows; j++)
                        if (lastSeen[j] || lastSeen[j + 1] || hereSeen[j] || hereSeen[j + 1])
                            face.Quad(last[j], last[j + 1], here[j], here[j + 1]);
                Array.Copy(here, last, here.Length);
                Array.Copy(hereSeen, lastSeen, hereSeen.Length);
            }
        }

        // Where the groups of spots are: in two belts either side of the equator, which turns faster than the poles.
        public static void SpotPlace(GlowStyle s, int group, double seconds, out double latitude, out double longitude, out double size)
        {
            double north = SkyNoise.Hash(s.Seed, 500 + group) < 0.5 ? -1 : 1;
            latitude = north * (0.09 + 0.5 * SkyNoise.Hash(s.Seed, 520 + group));
            double lag = 1 - 0.2 * Math.Sin(latitude) * Math.Sin(latitude);
            longitude = 2 * Math.PI * (SkyNoise.Hash(s.Seed, 540 + group) + seconds * s.SurfaceTurn * lag % 1.0);
            double roll = SkyNoise.Hash(s.Seed, 560 + group);
            size = s.SpotSize * (0.35 + 1.0 * roll * roll);
        }

        // spots: dark patches with a darker heart, lying on the ball (so they foreshorten as they near the edge)
        public static void Spots(ISkyMesh mesh, Vec3d centre, Vec3d pole, double radius, GlowStyle s, Rgba colour, double seconds,
                                 float strength)
        {
            if (!(strength > 0) || !(radius > 0) || s.Surface == None || s.Spots <= 0) return;
            Vec3d toEye = (centre * -1).Normalized, east, front;
            Frame(pole, out east, out front);
            for (int g = 0; g < s.Spots; g++)
            {
                double latitude, longitude, size;
                SpotPlace(s, g, seconds, out latitude, out longitude, out size);
                // one large spot and a couple of small ones trailing it
                for (int k = 0; k < 3; k++)
                {
                    double trail = k == 0 ? 0 : size * (1.5 + 1.1 * k + SkyNoise.Hash(s.Seed, 580 + g * 3 + k));
                    double lat = latitude + (k == 0 ? 0 : size * (SkyNoise.Hash(s.Seed, 600 + g * 3 + k) - 0.5) * 2);
                    double part = k == 0 ? size : size * (0.25 + 0.3 * SkyNoise.Hash(s.Seed, 620 + g * 3 + k));
                    Vec3d middle = Direction(pole, east, front, lat, longitude - trail);
                    double mu;
                    if (Vec3d.Dot(middle, toEye) <= Horizon(radius, centre.Length)) continue;
                    OnFace(middle, toEye, radius, centre.Length, out mu);
                    if (mu <= 0.06) continue;
                    Rgba under = Shade(colour, s, mu, 1f);
                    float shows = strength * (float)SkyShapes.Smooth(0.06, 0.3, mu);
                    Patch(mesh, centre, radius, middle, part, s.Seed + g * 7 + k, Tone(under, 0.55f, 0.40f, 0.34f, 0.9f * shows));
                    Patch(mesh, centre, radius, middle, part * 0.5, s.Seed + g * 11 + k, Tone(under, 0.18f, 0.10f, 0.08f, shows));
                    if (k == 0) Strokes(mesh, centre, radius, middle, part, s.Seed + g * 13, Tone(under, 0.34f, 0.22f, 0.17f, 0.85f * shows));
                }
            }
        }

        static Rgba Tone(Rgba c, float r, float g, float b, float a)
        {
            return new Rgba(c.r * r, c.g * g, c.b * b, a);
        }

        const int StrokeCount = 34;

        // the fine dark strokes round a large spot, running in towards its heart
        static void Strokes(ISkyMesh mesh, Vec3d centre, double radius, Vec3d middle, double size, int seed, Rgba colour)
        {
            Vec3d a, b;
            Frame(middle, out a, out b);
            double lift = radius * 1.0035;
            for (int i = 0; i < StrokeCount; i++)
            {
                double angle = 2 * Math.PI * (i + 0.6 * SkyNoise.Hash(seed, i + 40)) / StrokeCount;
                Vec3d out_ = a * Math.Cos(angle) + b * Math.Sin(angle), across = b * Math.Cos(angle) - a * Math.Sin(angle);
                double from = size * 0.42, to = size * (0.75 + 0.45 * SkyNoise.Hash(seed, i + 80)), half = size * 0.040;
                Rgba faint = colour;
                faint.a = 0f;
                int near = mesh.Add(centre + (middle + out_ * from - across * half).Normalized * lift, 0.5f, 0.5f, colour);
                mesh.Add(centre + (middle + out_ * from + across * half).Normalized * lift, 0.5f, 0.5f, colour);
                int tip = mesh.Add(centre + (middle + out_ * to).Normalized * lift, 0.5f, 0.5f, faint);
                mesh.Quad(near, near + 1, tip, tip);
            }
        }

        // a ragged round patch of the ball's surface, solid in the middle and fading at its edge
        public static void Patch(ISkyMesh mesh, Vec3d centre, double radius, Vec3d middle, double size, int seed, Rgba colour)
        {
            Vec3d a, b;
            Frame(middle, out a, out b);
            double lift = radius * 1.003;
            Rgba clear = colour;
            clear.a = 0f;
            int heart = mesh.Add(centre + middle * lift, 0.5f, 0.5f, colour), lastCore = -1, lastEdge = -1, firstCore = -1, firstEdge = -1;
            for (int i = 0; i < Rim; i++)
            {
                double angle = 2 * Math.PI * i / Rim, ragged = 0.7 + 0.6 * SkyNoise.Hash(seed, i);
                Vec3d out_ = a * Math.Cos(angle) + b * Math.Sin(angle);
                int core = mesh.Add(centre + (middle + out_ * (size * ragged * 0.65)).Normalized * lift, 0.5f, 0.5f, colour);
                int edge = mesh.Add(centre + (middle + out_ * (size * ragged)).Normalized * lift, 0.5f, 0.5f, clear);
                if (i == 0) { firstCore = core; firstEdge = edge; }
                else
                {
                    mesh.Quad(heart, lastCore, core, core);
                    mesh.Quad(lastCore, lastEdge, core, edge);
                }
                lastCore = core;
                lastEdge = edge;
            }
            mesh.Quad(heart, lastCore, firstCore, firstCore);
            mesh.Quad(lastCore, lastEdge, firstCore, firstEdge);
        }
    }
}
