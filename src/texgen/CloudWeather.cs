using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// What makes a sky look like weather and not like noise: turning storms with their fronts, honeycomb fields of small
// cloud, bands of the climate, cloud piled up against mountains and combed into ripples behind them, the high wisps over
// it all, and the winds that carry them round.
namespace PhoenixTex
{
    public sealed class Cyclone
    {
        public double X, Y, Z;              // its eye
        public double Ex, Ez;               // east there (never up or down)
        public double Nx, Ny, Nz;           // north there
        public double Radius;               // radians of the world
        public double Spin;                 // +1 turns anticlockwise on the globe seen from above (the north), -1 clockwise
        public bool Tropical;               // a round, tight storm with a clear eye and no fronts
    }

    public static class CloudWeather
    {
        static double Ease(double a, double b, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        public static Cyclone At(double lon, double lat, double radius, double spin, bool tropical)
        {
            Cyclone c = new Cyclone();
            c.X = Math.Cos(lat) * Math.Cos(lon); c.Y = Math.Sin(lat); c.Z = Math.Cos(lat) * Math.Sin(lon);
            c.Ex = -Math.Sin(lon); c.Ez = Math.Cos(lon);
            c.Nx = -Math.Sin(lat) * Math.Cos(lon); c.Ny = Math.Cos(lat); c.Nz = -Math.Sin(lat) * Math.Sin(lon);
            c.Radius = radius; c.Spin = spin; c.Tropical = tropical;
            return c;
        }

        // the storms of a world: seeded, so the same every time
        public static Cyclone[] Storms(CloudSpec c)
        {
            List<Cyclone> list = new List<Cyclone>();
            int s = c.Seed + 500;
            if (c.Style == "Water")
            {
                // the travelling lows of the middle latitudes, north and south by turns and spread round the world
                int many = c.Storms ? 8 : 6;
                for (int k = 0; k < many; k++)
                {
                    int north = k % 2 == 0 ? 1 : -1;
                    double lon = (k + 0.7 * Noise.Unit(k, 0, 0, s)) / many * 2 * Math.PI;
                    double lat = north * (0.70 + 0.34 * Noise.Unit(k, 1, 0, s));
                    list.Add(At(lon, lat, 0.19 + 0.13 * Noise.Unit(k, 2, 0, s), north, false));
                }
                // and the great round storms of the warm seas, where the sky is stormy at all
                int warm = c.Storms ? 3 : 1;
                for (int k = 0; k < warm; k++)
                {
                    int north = k % 2 == 0 ? 1 : -1;
                    double lon = Noise.Unit(k, 3, 0, s) * 2 * Math.PI;
                    double lat = north * (0.20 + 0.18 * Noise.Unit(k, 4, 0, s));
                    list.Add(At(lon, lat, 0.12 + 0.07 * Noise.Unit(k, 5, 0, s), north, true));
                }
            }
            else if (c.Style == "Dust")
            {
                for (int k = 0; k < 3; k++)
                {
                    int north = k % 2 == 0 ? 1 : -1;
                    double lon = (k + Noise.Unit(k, 0, 0, s)) / 3 * 2 * Math.PI;
                    list.Add(At(lon, north * (0.35 + 0.5 * Noise.Unit(k, 1, 0, s)), 0.22 + 0.10 * Noise.Unit(k, 2, 0, s), north, false));
                }
            }
            return list.ToArray();
        }

        struct Storm
        {
            public double Cloud;        // how much it covers
            public double Reach;        // how far it has swept the ordinary cloud aside
            public double Tall;         // 0..1: how high its cloud towers
        }

        // one storm seen from one point
        static Storm Look(Cyclone s, double x, double y, double z, int seed)
        {
            Storm r = new Storm();
            double dot = x * s.X + y * s.Y + z * s.Z;
            double most = s.Radius * 2.6;
            if (most < Math.PI && dot < Math.Cos(most)) return r;
            double away = Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot)));
            // the game lays a map on its globe mirrored (its columns run west, see Home.cs): u here is east on the globe
            double u = -(x * s.Ex + z * s.Ez), v = x * s.Nx + y * s.Ny + z * s.Nz;
            double turn = Math.Atan2(v, u) + 0.45 * Noise.Fbm(x * 9, y * 9, z * 9, 4, seed);
            double q = away / s.Radius * (1 + 0.22 * Noise.Fbm(x * 7, y * 7, z * 7, 4, seed + 1));
            double rags = Noise.Fbm(x * 34, y * 34, z * 34, 3, seed + 2);

            // arms wound so that they trail behind the turning
            int arms = s.Tropical ? 3 : 2;
            double arm = Math.Pow(0.5 + 0.5 * Math.Cos(arms * turn + s.Spin * (s.Tropical ? 9.0 : 7.0) * Math.Sqrt(q + 0.02) + rags * 1.6), 1.5);
            double field = Ease(1.35, 0.35, q);
            double cloud = field * Clamp(0.12 + 0.95 * arm + rags * 0.5);
            double heart = Ease(s.Tropical ? 0.48 : 0.34, 0.12, q);
            cloud = Math.Max(cloud, heart * Clamp(0.92 + rags * 0.4));
            double tall = field * arm * 0.55 + heart * (s.Tropical ? 0.75 : 0.45);
            if (s.Tropical)
            {
                double eye = Ease(0.045, 0.095, q);
                double wall = Math.Exp(-(q - 0.15) * (q - 0.15) / 0.004);
                cloud *= eye;
                tall = Math.Max(tall * eye, wall);
            }
            else
            {
                // the cold front: a long curved band trailing away towards the equator and the west, clear air behind it
                double from = -s.Spin * 2.2 + s.Spin * 0.55 * (q - 0.6);
                double off = Math.IEEERemainder(turn - from, 2 * Math.PI);
                double across = off * Math.Min(q, 1.4) + rags * 0.22;
                double along = Ease(0.25, 0.6, q) * Ease(2.55, 1.5, q);
                double front = Math.Exp(-across * across / 0.030) * along;
                cloud = Math.Max(cloud, front * Clamp(0.95 + rags * 0.6));
                tall = Math.Max(tall, front * 0.8);
                double behind = Math.Exp(-(across + s.Spin * 0.55) * (across + s.Spin * 0.55) / 0.07) * along;
                cloud *= 1 - 0.7 * behind;
            }
            r.Cloud = Clamp(cloud);
            r.Reach = field;
            r.Tall = Clamp(tall);
            return r;
        }

        // how the ground under a place lifts the air: more cloud where wind climbs, clear where it comes down again
        static void Ground(CloudSpec c, double x, double y, double z, double step, out double climb, out double lee)
        {
            climb = lee = 0;
            float[] ground = c.Lift();
            if (ground == null) return;
            double away = Math.Abs(Math.Asin(Math.Max(-1.0, Math.Min(1.0, y))));
            // westerlies in the middle latitudes, easterlies nearer the equator and by the poles, one fading into the other
            double westerly = Ease(0.42, 0.58, away) * Ease(1.23, 1.07, away);
            double here = Relief.At(ground, LiftWidth, LiftWidth / 2, x, y, z), cos = Math.Cos(step), sin = Math.Sin(step);
            for (int side = -1; side <= 1; side += 2)
            {
                double share = side > 0 ? westerly : 1 - westerly;
                if (share <= 0) continue;
                // up wind of a westerly is a step on along the map, whose columns run west
                double before = Relief.At(ground, LiftWidth, LiftWidth / 2, x * cos - z * side * sin, y, x * side * sin + z * cos);
                climb += share * Math.Max(-1, Math.Min(1, (here - before) * 7));
                lee += share * Clamp((before - here) * 8);
            }
        }

        // The ground as the wind feels it: coarse and rounded, or every cliff would cut the cloud off sharp.
        public const int LiftWidth = 384;

        public static float[] LiftMap(CloudSpec c)
        {
            World world = c.Terrain();
            if (world == null) return null;
            const int w = LiftWidth, h = LiftWidth / 2;
            double floor = c.Style == "Water" ? Worlds.NidelleSeaLevel : 0;
            float[] map = new float[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double x, y, z;
                    Maps.Direction(i, j, w, h, out x, out y, out z);
                    map[j * w + i] = (float)Math.Max(floor, world.Sample(x, y, z).Height);
                }
            for (int pass = 0; pass < 2; pass++)
            {
                float[] held = (float[])map.Clone();
                for (int j = 0; j < h; j++)
                    for (int i = 0; i < w; i++)
                    {
                        double sum = 0;
                        for (int dj = -1; dj <= 1; dj++)
                            for (int di = -1; di <= 1; di++)
                                sum += held[Math.Max(0, Math.Min(h - 1, j + dj)) * w + (i + di + w) % w];
                        map[j * w + i] = (float)(sum / 9);
                    }
            }
            return map;
        }

        // fields of small cloud in honeycombs: rings round clear middles, or clumps with clear lanes between
        static double Honeycomb(double x, double y, double z, bool open, int seed)
        {
            double wx = x + Noise.Fbm(x * 9, y * 9, z * 9, 3, seed) * 0.05;
            double wy = y + Noise.Fbm(x * 9, y * 9, z * 9, 3, seed + 1) * 0.05;
            double wz = z + Noise.Fbm(x * 9, y * 9, z * 9, 3, seed + 2) * 0.05;
            double f1, f2, id;
            Noise.Cells(wx * 58, wy * 58, wz * 58, seed + 3, out f1, out f2, out id);
            double edge = f2 - f1;
            double ragged = 0.75 + 0.6 * Noise.Fbm(x * 90, y * 90, z * 90, 3, seed + 4);
            double value = open ? 1 - Ease(0.0, 0.62, edge) : Ease(0.0, 0.55, edge) * (1 - 0.35 * f1);
            // broken up, so that it reads as a field of small cloud and not as a net
            value *= Clamp(0.75 + 1.1 * Noise.Fbm(x * 38, y * 38, z * 38, 3, seed + 6));
            // each cell its own strength, which has to fade out at the walls, where one cell hands over to the next
            return Clamp(value * ragged * (0.95 + 0.5 * (id - 0.5) * Ease(0.0, 0.3, edge)));
        }

        public static double Coverage(CloudSpec c, double x, double y, double z)
        {
            if (c.Style == "Overcast") return Overcast(c, x, y, z);
            double wx = Noise.Fbm(x * 1.7 + 5.1, y * 1.7, z * 1.7, 4, c.Seed + 11) * c.Swirl;
            double wy = Noise.Fbm(x * 1.7, y * 1.7 + 8.7, z * 1.7, 4, c.Seed + 23) * c.Swirl * 0.5;
            double wz = Noise.Fbm(x * 1.7, y * 1.7, z * 1.7 + 2.9, 4, c.Seed + 37) * c.Swirl;
            double n = Noise.Fbm((x + wx) * c.Frequency, (y + wy) * c.Frequency * c.Stretch, (z + wz) * c.Frequency, 7, c.Seed);
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y))), away = Math.Abs(latitude + wy * 0.3);
            double band = c.Bands > 0 ? 0.07 * Math.Cos((latitude + wy * 0.4) * c.Bands * 2) : 0;

            bool water = c.Style == "Water";
            // the belts of a turning world: heaped along the equator, clear in the dry belts, stormy beyond
            double climate = water
                ? 0.22 * Math.Exp(-away * away / 0.016) - 0.20 * Math.Exp(-(away - 0.46) * (away - 0.46) / 0.028)
                  + 0.11 * Math.Exp(-(away - 0.98) * (away - 0.98) / 0.07) - 0.05
                : 0.16 * Ease(0.9, 1.35, away);

            double climb, lee;
            Ground(c, x, y, z, water ? 0.035 : 0.055, out climb, out lee);
            double cover = Ease(0.35, 0.80, 0.55 + n * 1.25 + band + climate + (c.Cover - 0.5) * 0.9 + climb * 0.22);

            if (water)
            {
                double region = Ease(0.04, 0.20, Noise.Fbm(x * 2.1 + 3, y * 2.1, z * 2.1, 4, c.Seed + 41)) * Ease(1.05, 0.75, away);
                if (region > 0)
                {
                    // rings in one country, clumps in another, and a strip between them where both show
                    double open = Ease(-0.04, 0.04, Noise.Fbm(x * 1.3, y * 1.3, z * 1.3, 2, c.Seed + 43));
                    double comb = 0;
                    if (open > 0) comb += open * Honeycomb(x, y, z, true, c.Seed + 45);
                    if (open < 1) comb += (1 - open) * Honeycomb(x, y, z, false, c.Seed + 45);
                    double amount = Clamp(0.25 + cover * 0.9 + (c.Cover - 0.4));
                    cover += (comb * amount - cover) * region * 0.6;
                }
            }
            else
            {
                // ripples standing in the air behind high ground, and long thin streaks drawn out by the wind
                double lon = Math.Atan2(z, x);
                double ripple = 0.5 + 0.5 * Math.Sin(lon * 120 + 22 * Noise.Fbm(x * 8, y * 8, z * 8, 3, c.Seed + 47));
                double where = Ease(-0.05, 0.25, Noise.Fbm(x * 5, y * 5, z * 5, 3, c.Seed + 48));
                cover += lee * lee * Ease(0.2, 1.0, ripple) * where * 0.45;
                double streak = Noise.Fbm((x + wx) * 4, (y + wy) * 26, (z + wz) * 4, 5, c.Seed + 49);
                cover += Ease(0.10, 0.45, streak) * 0.22 - 0.02;
                cover = Clamp(cover);
            }

            foreach (Cyclone storm in c.Cyclones)
            {
                Storm s = Look(storm, x, y, z, c.Seed + 61);
                double thick = water ? 1.0 : 0.65;
                cover *= 1 - 0.6 * s.Reach;
                cover += (1 - cover) * s.Cloud * thick;
            }
            // every cloud has ragged small change about it
            cover *= 1 + 0.35 * Noise.Fbm(x * 70, y * 70, z * 70, 3, c.Seed + 63);
            return Clamp(cover);
        }

        // a world wrapped in cloud: bands that sweep back from the equator, a whirl at each pole, and turbulence between
        static double Overcast(CloudSpec c, double x, double y, double z)
        {
            double wx = x + Noise.Fbm(x * 2.2, y * 2.2, z * 2.2, 4, c.Seed + 11) * 0.22;
            double wy = y + Noise.Fbm(x * 2.2, y * 2.2, z * 2.2, 4, c.Seed + 23) * 0.10;
            double wz = z + Noise.Fbm(x * 2.2, y * 2.2, z * 2.2, 4, c.Seed + 37) * 0.22;
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, wy))), away = Math.Abs(latitude);
            double lon = Math.Atan2(wz, wx);
            double sweep = Math.Cos(away * 9.0 - 2.4 * Math.Cos(lon + Noise.Unit(1, 0, 0, c.Seed) * 6.28));
            double n = Noise.Fbm(wx * 3, wy * 9, wz * 3, 6, c.Seed);
            double fine = Noise.Fbm(wx * 16, wy * 34, wz * 16, 4, c.Seed + 3);
            double polar = Ease(0.95, 1.2, away);
            double whirl = Math.Cos(3 * lon + 17 * (Math.PI / 2 - away) + 3 * n);
            double cover = c.Cover - 0.08 + 0.24 * sweep * (1 - polar) + 0.24 * whirl * polar + n * 0.75 + fine * 0.40;
            return Clamp(cover);
        }

        // 0..1: which of the layer's cloud types stands here (thin and flat .. heaped .. towering)
        public static double Kind(CloudSpec c, double x, double y, double z)
        {
            double f = c.Frequency * 0.7;
            double n = Noise.Fbm(x * f + 9.3, y * f * c.Stretch, z * f, 4, c.Seed + 77);
            if (c.Style == "Overcast") return Clamp(0.45 + n * 1.4 + Noise.Fbm(x * 9, y * 9, z * 9, 3, c.Seed + 79) * 0.6);
            double kind = Clamp(0.32 + n * 1.3);
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
            if (c.Style == "Water") kind = Clamp(kind + 0.22 * Math.Exp(-latitude * latitude / 0.02));
            foreach (Cyclone storm in c.Cyclones)
            {
                Storm s = Look(storm, x, y, z, c.Seed + 61);
                kind += (Math.Max(0.3, s.Tall) - kind) * s.Reach;
                kind = Math.Max(kind, s.Tall);
            }
            return Clamp(kind);
        }

        // ---- the high wisps, far above the weather ----
        // Their one colour all over: the world's tint, or a giant's wisp colour from its palette. Their map keeps only how
        // much of them there is (in red); EVE is given this colour as the layer's own (ModConfigs.High).
        public static void HighTint(CloudSpec c, out byte r, out byte g, out byte b)
        {
            GiantLook look = Worlds.LookOf(c.Name);
            if (look != null) { r = (byte)look.Palette[9]; g = (byte)look.Palette[10]; b = (byte)look.Palette[11]; }
            else { r = c.R; g = c.G; b = c.B; }
        }

        // 0..1: how much of them there is here
        public static double High(CloudSpec c, double x, double y, double z)
        {
            double wx = x + Noise.Fbm(x * 2.6, y * 2.6, z * 2.6, 4, c.Seed + 101) * 0.35;
            double wy = y + Noise.Fbm(x * 2.6, y * 2.6, z * 2.6, 4, c.Seed + 103) * 0.10;
            double wz = z + Noise.Fbm(x * 2.6, y * 2.6, z * 2.6, 4, c.Seed + 107) * 0.35;
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y))), away = Math.Abs(latitude);
            // fibres: fine across, drawn far out along the wind
            double streak = Noise.Fbm(wx * 5, wy * 30, wz * 5, 5, c.Seed + 109);
            double fibre = Noise.Fbm(wx * 17, wy * 120, wz * 17, 3, c.Seed + 113);
            double patch = Ease(-0.04, 0.26, Noise.Fbm(wx * 2.2, wy * 4, wz * 2.2, 4, c.Seed + 127));
            double wisps = Ease(0.02, 0.36, streak + fibre * 0.45) * patch;
            double amount;
            if (c.Style == "Giant") amount = wisps * 0.55;
            else if (c.Style == "Overcast") amount = 0.18 + Ease(-0.05, 0.3, streak) * 0.45 + 0.12 * Math.Cos(latitude * 11 + 4 * streak);
            else if (c.Style == "Dust") amount = wisps * (0.35 + 0.35 * Ease(0.8, 1.25, away));
            else amount = wisps * (0.34 + 0.30 * Math.Exp(-(away - 0.9) * (away - 0.9) / 0.09));
            // the storms' outflow: the same spiral, wider and thinner, and a plume over each great round storm
            if (c.Style == "Water")
                foreach (Cyclone storm in c.Cyclones)
                {
                    double dot = x * storm.X + y * storm.Y + z * storm.Z;
                    double q = Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) / storm.Radius;
                    if (q >= 2.2) continue;
                    double turn = Math.Atan2(x * storm.Nx + y * storm.Ny + z * storm.Nz, -(x * storm.Ex + z * storm.Ez));
                    double arm = 0.5 + 0.5 * Math.Cos(3 * turn + storm.Spin * 8 * Math.Sqrt(q + 0.02) + 7 * fibre);
                    double plume = Ease(2.1, 0.7, q) * (0.10 + 0.5 * arm);
                    if (storm.Tropical) plume *= Ease(0.05, 0.12, q);
                    amount = Math.Max(amount, plume);
                }
            return Clamp(amount * (0.82 + 0.6 * fibre));
        }

        // the winds, in EVE's layout for the map: along its columns and northward, each -1..1. The columns run west on the
        // globe, so what blows east there is negative here.
        public static void Wind(CloudSpec c, double x, double y, double z, out double along, out double north)
        {
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y))), away = Math.Abs(latitude);
            // on the globe: trades blow west, the middle latitudes blow east
            double east = -0.30 * Math.Exp(-(away - 0.22) * (away - 0.22) / 0.04) + 0.38 * Math.Exp(-(away - 0.90) * (away - 0.90) / 0.07);
            north = 0.14 * Noise.Fbm(x * 3, y * 3, z * 3, 3, c.Seed + 131) * Ease(1.35, 1.0, away);
            foreach (Cyclone s in c.Cyclones)
            {
                double dot = x * s.X + y * s.Y + z * s.Z;
                double q = Math.Acos(Math.Max(-1.0, Math.Min(1.0, dot))) / s.Radius;
                if (q >= 1.6) continue;
                double u = -(x * s.Ex + z * s.Ez), v = x * s.Nx + y * s.Ny + z * s.Nz;      // east and north of the eye, on the globe
                double length = Math.Sqrt(u * u + v * v);
                if (length < 1e-9) { east *= 0.2; north *= 0.2; continue; }
                double speed = s.Spin * (s.Tropical ? 0.95 : 0.7) * Math.Min(1, q / 0.3) / length;
                double hold = Ease(1.6, 0.8, q);
                east += (-v * speed - east) * hold;
                north += (u * speed - north) * hold;
            }
            along = -east;
        }

        public static byte[] WindMap(CloudSpec c, int width, int height)
        {
            byte[] map = new byte[width * height * 4];
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z, east, north;
                for (int i = 0; i < width; i++)
                {
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    Wind(c, x, y, z, out east, out north);
                    int o = (j * width + i) * 4;
                    map[o] = (byte)(127.5 + 127.5 * Math.Max(-1.0, Math.Min(1.0, east)));
                    map[o + 1] = (byte)(127.5 + 127.5 * Math.Max(-1.0, Math.Min(1.0, north)));
                    map[o + 2] = 127;
                    map[o + 3] = 255;
                }
            });
            return map;
        }

        // ---- a tiling picture of wisps, for the detail of the high layer seen near ----
        static double Lattice(double x, double y, int across, int down, int seed)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            double fx = x - i, fy = y - j;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            int i0 = ((i % across) + across) % across, i1 = (i0 + 1) % across;
            int j0 = ((j % down) + down) % down, j1 = (j0 + 1) % down;
            double low = Noise.Unit(i0, j0, 0, seed) * (1 - fx) + Noise.Unit(i1, j0, 0, seed) * fx;
            double high = Noise.Unit(i0, j1, 0, seed) * (1 - fx) + Noise.Unit(i1, j1, 0, seed) * fx;
            return low * (1 - fy) + high * fy;
        }

        // 0..1 at a place of the tile (u, v in 0..1); it repeats without an edge
        public static double Wisp(double u, double v)
        {
            double bend = Lattice(u * 4, v * 4, 4, 4, 6100) - 0.5;
            double sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < 5; o++)
            {
                int across = 4 << o, down = 12 << o;
                sum += amp * Lattice(u * across, (v + bend * 0.12) * down, across, down, 6110 + o);
                norm += amp;
                amp *= 0.6;
            }
            return Ease(0.30, 0.72, sum / norm);
        }
    }
}
