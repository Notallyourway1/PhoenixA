using System;
using System.Collections.Generic;
using System.Threading.Tasks;

// What the samplers cannot do one point at a time: water and lava finding their way downhill, and the fine crags, small
// craters and ice ridges of the finished map. It works on the baked heights, so every world keeps its own landmarks,
// coasts and biomes. Heights are in the map's units (0..1 of the world's deformity).
namespace PhoenixTex
{
    public sealed class ReliefProfile
    {
        public double Rivers;       // how deep what flows cuts its valleys, in the map's units (0: nothing ever flowed)
        public double Detail;       // crags at sizes the samplers do not reach
        public double Craters;      // small and complex craters
        public double Ridges;       // the doubled ridges of an ice shell
        public double TintR = 1, TintG = 1, TintB = 1;      // what the valleys do to the colour
    }

    public static class Relief
    {
        public static ReliefProfile Of(string world)
        {
            switch (world)
            {
                case "Nidelle": return Green(Profile(0.050, 1.0, 0, 0));
                case "Calivarn": return Dark(Profile(0.012, 0.8, 0.7, 0));
                case "Scorvik": return Dark(Profile(0.012, 0.7, 0.2, 0));
                case "Gelumbra": return Profile(0, 0.35, 0.3, 1.0);
                case "Cinerath": return Silt(Profile(0.028, 0.7, 0.35, 0));
                case "Vigilorn": return Profile(0, 0.5, 0.4, 0.6);
            }
            foreach (PlanetSpec p in Systems.Planets)
            {
                if (p.Name != world) continue;
                switch (p.Kind)
                {
                    case "Temperate": return Green(Profile(0.050, 1.0, 0, 0));
                    case "Rust": return Silt(Profile(0.036, 0.8, 0.25, 0));
                    case "Dunes": return Silt(Profile(0.014, 0.55, 0.15, 0));
                    case "Cratered": return Profile(0, 0.7, 1.0, 0);
                    case "Frozen": return Profile(0, 0.4, 0.25, 1.0);
                    case "Molten": return Dark(Profile(0.012, 0.7, 0.25, 0));
                    case "Carbon": return Dark(Profile(0.018, 0.85, 0.5, 0));
                    case "Shattered": return Profile(0, 0.10, 0, 0);        // the shape is all in Shattered.cs: only a little roughness
                    case "Shard": return Profile(0, 0.35, 0.15, 0);
                }
            }
            throw new ArgumentException("no relief for " + world);
        }

        // living valleys are greener and darker, dry washes pale with silt, lava channels and tar gullies dark
        static ReliefProfile Green(ReliefProfile p) { p.TintR = 0.66; p.TintG = 0.84; p.TintB = 0.80; return p; }
        static ReliefProfile Silt(ReliefProfile p) { p.TintR = 1.16; p.TintG = 1.11; p.TintB = 1.02; return p; }
        static ReliefProfile Dark(ReliefProfile p) { p.TintR = 0.78; p.TintG = 0.76; p.TintB = 0.76; return p; }

        static ReliefProfile Profile(double rivers, double detail, double craters, double ridges)
        {
            ReliefProfile p = new ReliefProfile();
            p.Rivers = rivers; p.Detail = detail; p.Craters = craters; p.Ridges = ridges;
            return p;
        }

        // liquid and sea ice: neither water nor noise may move it
        static bool Standing(string biome)
        {
            return biome == "Ocean" || biome == "Lava Sea" || biome == "Lava Lakes" || biome == "Tar Pools" || biome == "Molten Heart";
        }

        // ground that lies flat by nature takes only a little of the crags
        static double Smoothness(string biome)
        {
            switch (biome)
            {
                case "Nitrogen Plain": return 0.15;
                case "Salt Flats": return 0.12;
                case "Smooth Ice": return 0.45;
                case "Dune Sea": case "Dunes": return 0.35;
                case "Shore": return 0.3;
                case "Ice Cap": return 0.25;
                default: return 1.0;
            }
        }

        public sealed class Result
        {
            public float[] Heights;     // the finished map, row 0 north
            public float[] Shade;       // what to multiply the colour by: ridges catch light, hollows are dark
            public float[] Wet;         // 0..1: how much runs through here
        }

        // heights and biomes: the world sampled at the map's own resolution
        public static Result Shape(World world, ReliefProfile profile, float[] heights, int[] biomes, int width, int height)
        {
            int count = width * height;
            bool seaWorld = world.Biomes.Length > 0 && world.Biomes[0].Name == "Ocean";
            double sea = seaWorld ? Worlds.NidelleSeaLevel : -1;
            bool[] still = new bool[count];
            float[] smooth = new float[count];
            for (int k = 0; k < count; k++)
            {
                string biome = world.Biomes[biomes[k]].Name;
                still[k] = Standing(biome) || (seaWorld && heights[k] <= sea + (biome == "Ice Cap" ? 0.0065 : 0.0005));
                smooth[k] = (float)Smoothness(biome);
            }

            float[] result = (float[])heights.Clone();
            float[] wet = new float[count];
            if (profile.Rivers > 0) Drain(world, profile, heights, still, width, height, sea, result, wet);
            Crags(world, profile, result, still, smooth, width, height);

            // water never leaves land under the sea, or a bank under the level of the lake of fire beside it
            float[] shore = seaWorld ? null : Shores(heights, still, width, height, Math.Max(4, width / 256));
            for (int k = 0; k < count; k++)
            {
                if (still[k]) { result[k] = heights[k]; continue; }
                double floor = seaWorld ? Math.Min(heights[k], sea + 0.0022) : shore[k] >= 0 ? Math.Min(heights[k], shore[k]) : 0;
                result[k] = (float)Math.Max(floor, Math.Min(1.0, Math.Max(0.0, result[k])));
            }

            LeaveHomes(world, heights, result, wet, width, height);

            Result r = new Result();
            r.Heights = result;
            r.Wet = wet;
            r.Shade = Shades(result, still, sea, width, height);
            return r;
        }

        // the level of the highest liquid within a few places of each place, or -1 where there is none near
        static float[] Shores(float[] heights, bool[] still, int width, int height, int reach)
        {
            float[] level = new float[heights.Length];
            for (int k = 0; k < level.Length; k++) level[k] = still[k] ? heights[k] : -1f;
            for (int pass = 0; pass < reach; pass++)
            {
                float[] held = (float[])level.Clone();
                Parallel.For(0, height, delegate(int j)
                {
                    int north = Math.Max(0, j - 1), south = Math.Min(height - 1, j + 1);
                    for (int i = 0; i < width; i++)
                    {
                        int k = j * width + i;
                        if (still[k]) continue;
                        float most = held[k];
                        most = Math.Max(most, held[j * width + (i + 1) % width]);
                        most = Math.Max(most, held[j * width + (i + width - 1) % width]);
                        most = Math.Max(most, held[north * width + i]);
                        most = Math.Max(most, held[south * width + i]);
                        level[k] = most;
                    }
                });
            }
            return level;
        }

        // The places where the home switch can put the Space Center were picked for their level ground: within 10 km of one
        // the ground stays as it was, and the valleys and crags come back over the next 12.
        public const double HomeKept = 10000, HomeBlend = 22000;

        static void LeaveHomes(World world, float[] before, float[] after, float[] wet, int width, int height)
        {
            foreach (HomeSite s in Home.Sites)
            {
                if (s.World != world.Name) continue;
                double lat = s.Latitude * Math.PI / 180, lon = (90 - s.Longitude) * Math.PI / 180;     // as HomeGround reads them
                double cx = Math.Cos(lat) * Math.Cos(lon), cy = Math.Sin(lat), cz = Math.Cos(lat) * Math.Sin(lon);
                for (int j = 0; j < height; j++)
                {
                    double x, y, z;
                    for (int i = 0; i < width; i++)
                    {
                        Maps.Direction(i, j, width, height, out x, out y, out z);
                        double metres = Math.Acos(Math.Max(-1.0, Math.Min(1.0, x * cx + y * cy + z * cz))) * world.Radius;
                        if (metres >= HomeBlend) continue;
                        double share = Ease(HomeKept, HomeBlend, metres);
                        int k = j * width + i;
                        after[k] = (float)(before[k] + (after[k] - before[k]) * share);
                        wet[k] = (float)(wet[k] * share);
                    }
                }
            }
        }

        // ---- a cube of cells round the world: equal enough in size that rivers run the same way everywhere ----
        public sealed class Cube
        {
            public readonly int N, Count;
            public readonly int[] Next;             // eight neighbours of each cell
            public readonly float[] X, Y, Z;        // each cell's direction

            static readonly double[][] Faces =      // out, right, up
            {
                new double[] { 1, 0, 0, 0, 0, -1, 0, 1, 0 }, new double[] { -1, 0, 0, 0, 0, 1, 0, 1, 0 },
                new double[] { 0, 1, 0, 1, 0, 0, 0, 0, -1 }, new double[] { 0, -1, 0, 1, 0, 0, 0, 0, 1 },
                new double[] { 0, 0, 1, 1, 0, 0, 0, 1, 0 }, new double[] { 0, 0, -1, -1, 0, 0, 0, 1, 0 }
            };

            static readonly Dictionary<int, Cube> Made = new Dictionary<int, Cube>();

            public static Cube Of(int n)
            {
                lock (Made)
                {
                    Cube c;
                    if (!Made.TryGetValue(n, out c)) Made[n] = c = new Cube(n);
                    return c;
                }
            }

            Cube(int n)
            {
                N = n; Count = 6 * n * n;
                X = new float[Count]; Y = new float[Count]; Z = new float[Count];
                Next = new int[Count * 8];
                Parallel.For(0, 6, delegate(int f)
                {
                    for (int j = 0; j < n; j++)
                        for (int i = 0; i < n; i++)
                        {
                            int c = f * n * n + j * n + i;
                            double x, y, z;
                            Point(f, i, j, out x, out y, out z);
                            X[c] = (float)x; Y[c] = (float)y; Z[c] = (float)z;
                            int k = 0;
                            for (int dj = -1; dj <= 1; dj++)
                                for (int di = -1; di <= 1; di++)
                                {
                                    if (di == 0 && dj == 0) continue;
                                    Next[c * 8 + k++] = Cell(f, i + di, j + dj);
                                }
                        }
                });
            }

            void Point(int f, double i, double j, out double x, out double y, out double z)
            {
                double[] m = Faces[f];
                double a = Math.Tan((2 * (i + 0.5) / N - 1) * Math.PI / 4), b = Math.Tan((2 * (j + 0.5) / N - 1) * Math.PI / 4);
                x = m[0] + a * m[3] + b * m[6]; y = m[1] + a * m[4] + b * m[7]; z = m[2] + a * m[5] + b * m[8];
                double l = Math.Sqrt(x * x + y * y + z * z);
                x /= l; y /= l; z /= l;
            }

            // the cell (i, j) of a face, also where that lies just over the face's edge
            int Cell(int f, int i, int j)
            {
                if (i >= 0 && i < N && j >= 0 && j < N) return f * N * N + j * N + i;
                double x, y, z;
                Point(f, i, j, out x, out y, out z);
                int face, at, up;
                double u, v;
                Where(x, y, z, out face, out u, out v);
                at = Math.Max(0, Math.Min(N - 1, (int)Math.Floor(u + 0.5)));
                up = Math.Max(0, Math.Min(N - 1, (int)Math.Floor(v + 0.5)));
                return face * N * N + up * N + at;
            }

            // the face a direction looks through, and where on it, in cells
            void Where(double x, double y, double z, out int face, out double i, out double j)
            {
                double ax = Math.Abs(x), ay = Math.Abs(y), az = Math.Abs(z);
                face = ax >= ay && ax >= az ? (x > 0 ? 0 : 1) : ay >= az ? (y > 0 ? 2 : 3) : (z > 0 ? 4 : 5);
                double[] m = Faces[face];
                double n = x * m[0] + y * m[1] + z * m[2];
                double a = (x * m[3] + y * m[4] + z * m[5]) / n, b = (x * m[6] + y * m[7] + z * m[8]) / n;
                i = (Math.Atan(a) * 4 / Math.PI + 1) / 2 * N - 0.5;
                j = (Math.Atan(b) * 4 / Math.PI + 1) / 2 * N - 0.5;
            }

            // a value per cell, blended at a direction
            public double Sample(float[] values, double x, double y, double z)
            {
                int f;
                double u, v;
                Where(x, y, z, out f, out u, out v);
                int i = (int)Math.Floor(u), j = (int)Math.Floor(v);
                double fu = u - i, fv = v - j;
                double low = values[Cell(f, i, j)] * (1 - fu) + values[Cell(f, i + 1, j)] * fu;
                double high = values[Cell(f, i, j + 1)] * (1 - fu) + values[Cell(f, i + 1, j + 1)] * fu;
                return low * (1 - fv) + high * fv;
            }
        }

        // a value of an equirectangular map, blended at a direction
        public static double At(float[] map, int width, int height, double x, double y, double z)
        {
            double lon = Math.Atan2(z, x);
            if (lon < 0) lon += 2 * Math.PI;
            double u = lon / (2 * Math.PI) * width - 0.5, v = (Math.PI / 2 - Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)))) / Math.PI * height - 0.5;
            v = Math.Max(0, Math.Min(height - 1, v));
            int i = (int)Math.Floor(u), j = (int)v;
            double fu = u - i, fv = v - j;
            int west = ((i % width) + width) % width, east = (west + 1) % width, south = Math.Min(height - 1, j + 1);
            double top = map[j * width + west] * (1 - fu) + map[j * width + east] * fu;
            double bottom = map[south * width + west] * (1 - fu) + map[south * width + east] * fu;
            return top * (1 - fv) + bottom * fv;
        }

        // ---- valleys: fill every hollow so water always finds its way, then let it cut as it gathers ----
        static void Drain(World world, ReliefProfile profile, float[] heights, bool[] still, int width, int height, double seaLevel,
                          float[] result, float[] wet)
        {
            Cube cube = Cube.Of(Math.Max(128, Math.Min(768, width / 4)));
            int count = cube.Count;
            float[] before = new float[count], ground = new float[count];
            bool[] outlet = new bool[count];
            float[] mask = new float[width * height];
            for (int k = 0; k < mask.Length; k++) mask[k] = still[k] ? 1f : 0f;
            int seed = Seed(world.Name);
            double grainSize = cube.N / 24.0;
            Parallel.For(0, count, delegate(int c)
            {
                double x = cube.X[c], y = cube.Y[c], z = cube.Z[c];
                double h = At(heights, width, height, x, y, z);
                // a little unevenness, or the streams run dead straight along the cells
                before[c] = (float)(h + Noise.Fbm(x * grainSize, y * grainSize, z * grainSize, 3, seed) * 0.012
                                  + Noise.Fbm(x * grainSize * 4, y * grainSize * 4, z * grainSize * 4, 2, seed + 9) * 0.004);
                ground[c] = before[c];
                outlet[c] = At(mask, width, height, x, y, z) > 0.5;
            });

            bool any = false;
            for (int c = 0; c < count && !any; c++) any = outlet[c];
            if (!any)       // a dry world drains into its lowest basins
            {
                float[] sorted = (float[])before.Clone();
                Array.Sort(sorted);
                float low = sorted[count / 200];
                for (int c = 0; c < count; c++) outlet[c] = before[c] <= low;
            }

            int[] order = new int[count], down = new int[count];
            float[] filled = new float[count];
            float[] area = new float[count];
            Flood(cube, ground, outlet, order, filled);
            for (int c = 0; c < count; c++)
            {
                down[c] = -1;
                area[c] = 1;
                if (outlet[c]) continue;
                double best = 0;
                for (int k = 0; k < 8; k++)
                {
                    int n = cube.Next[c * 8 + k];
                    double drop = filled[c] - filled[n];
                    if (drop <= 0) continue;
                    double dx = cube.X[c] - cube.X[n], dy = cube.Y[c] - cube.Y[n], dz = cube.Z[c] - cube.Z[n];
                    double slope = drop / Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    if (slope > best) { best = slope; down[c] = n; }
                }
            }
            for (int at = count - 1; at >= 0; at--)
            {
                int c = order[at];
                if (down[c] >= 0) area[down[c]] += area[c];
            }

            // the more that runs through a cell the deeper its bed, but never down to where it drains
            float level = float.MaxValue;
            for (int c = 0; c < count; c++) if (outlet[c]) level = Math.Min(level, ground[c]);
            if (seaLevel >= 0) level = (float)seaLevel;
            float[] cut = new float[count], runs = new float[count];
            double first = count / 30000.0;
            Parallel.For(0, count, delegate(int c)
            {
                if (outlet[c] || area[c] <= first) return;
                double gathered = Math.Min(1, Math.Log(area[c] / first) / Math.Log(150));
                double room = Math.Max(0, ground[c] - level) * 0.8;
                cut[c] = (float)-Math.Min(room, profile.Rivers * (0.25 + 0.75 * gathered) * Math.Min(1, (area[c] - first) / first));
                runs[c] = (float)gathered;
            });
            // the sides slump into the bed, so that a valley has slopes and not walls of one cell
            for (int pass = 0; pass < 3; pass++)
            {
                float[] held = (float[])cut.Clone();
                Parallel.For(0, count, delegate(int c)
                {
                    if (outlet[c]) return;
                    float deepest = 0;
                    for (int k = 0; k < 8; k++) deepest = Math.Min(deepest, held[cube.Next[c * 8 + k]]);
                    cut[c] = Math.Min(held[c], deepest * (pass == 0 ? 0.62f : 0.45f));
                });
            }
            float[] sharp = (float[])cut.Clone();
            Parallel.For(0, count, delegate(int c)
            {
                if (outlet[c]) return;
                double sum = 0;
                for (int k = 0; k < 8; k++) sum += sharp[cube.Next[c * 8 + k]];
                cut[c] = (float)((sharp[c] * 2 + sum / 8) / 3);
            });
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z;
                for (int i = 0; i < width; i++)
                {
                    int k = j * width + i;
                    if (still[k]) continue;
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    result[k] = (float)(heights[k] + cube.Sample(cut, x, y, z));
                    wet[k] = (float)cube.Sample(runs, x, y, z);
                }
            });
        }

        static int Seed(string name)
        {
            int s = 17;
            foreach (char c in name) s = unchecked(s * 31 + c);
            return s & 0x7fffff;
        }

        // Priority flood: from the outlets upwards, lowest first. order lists the cells as reached; filled is the ground
        // with every hollow brought up to its spill.
        static void Flood(Cube cube, float[] ground, bool[] outlet, int[] order, float[] filled)
        {
            int count = cube.Count, size = 0, done = 0;
            int[] heap = new int[count];
            bool[] seen = new bool[count];
            for (int c = 0; c < count; c++)
                if (outlet[c]) { seen[c] = true; filled[c] = ground[c]; Push(heap, filled, ref size, c); }
            while (size > 0)
            {
                int c = heap[0], last = heap[--size], at = 0;
                while (true)        // let the last one sink from the top
                {
                    int child = at * 2 + 1;
                    if (child >= size) break;
                    if (child + 1 < size && filled[heap[child + 1]] < filled[heap[child]]) child++;
                    if (filled[heap[child]] >= filled[last]) break;
                    heap[at] = heap[child];
                    at = child;
                }
                if (size > 0) heap[at] = last;
                order[done++] = c;
                for (int k = 0; k < 8; k++)
                {
                    int n = cube.Next[c * 8 + k];
                    if (seen[n]) continue;
                    seen[n] = true;
                    filled[n] = Math.Max(ground[n], filled[c] + 2e-6f);
                    Push(heap, filled, ref size, n);
                }
            }
        }

        static void Push(int[] heap, float[] key, ref int size, int c)
        {
            int at = size++;
            while (at > 0)
            {
                int up = (at - 1) / 2;
                if (key[heap[up]] <= key[c]) break;
                heap[at] = heap[up];
                at = up;
            }
            heap[at] = c;
        }

        // ---- crags, small craters and ice ridges, at the sizes the map can just hold ----
        static void Crags(World world, ReliefProfile profile, float[] map, bool[] still, float[] smooth, int width, int height)
        {
            int seed = Seed(world.Name);
            float[] base_ = (float[])map.Clone();
            double radius = world.Ground, deformity = world.Deformity;
            int octaves = width >= 4096 ? 4 : width >= 2048 ? 3 : 2;
            int reach = Math.Max(2, width / 512);
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z;
                double lat = Math.PI / 2 - (j + 0.5) / height * Math.PI;
                double dy = Math.PI * radius / height, dx = 2 * Math.PI * radius * Math.Max(Math.Cos(lat), 0.08) / width;
                int north = Math.Max(0, j - reach), south = Math.Min(height - 1, j + reach);
                for (int i = 0; i < width; i++)
                {
                    int k = j * width + i;
                    if (still[k]) continue;
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    int west = (i + width - reach) % width, east = (i + reach) % width;
                    double se = (base_[j * width + east] - base_[j * width + west]) * deformity / (2 * reach * dx);
                    double sn = (base_[north * width + i] - base_[south * width + i]) * deformity / (2 * reach * dy);
                    double rough = Math.Min(1, Math.Sqrt(se * se + sn * sn) / 0.10);
                    double amp = profile.Detail * smooth[k] * (0.22 + 0.78 * rough);
                    double h = base_[k];
                    if (amp > 0)
                    {
                        double ridged = Noise.Ridged(x * 34, y * 34, z * 34, octaves, seed + 1);
                        double lumps = Noise.Fbm(x * 70, y * 70, z * 70, octaves, seed + 2);
                        h += amp * ((ridged - 0.42) * 0.030 + lumps * 0.012);
                    }
                    if (profile.Craters > 0)
                    {
                        double inside;
                        double held = profile.Craters * Math.Max(0.3, (double)smooth[k]);
                        h += Noise.Craters(x, y, z, 38, 0.34 * held, seed + 3, out inside) * 0.011;
                        h += Noise.Craters(x, y, z, width >= 2048 ? 88 : 60, 0.42 * held, seed + 4, out inside) * 0.0052;
                        if (profile.Craters >= 0.3) h += ComplexCraters(x, y, z, 7.5, 0.11 * held, seed + 5) * 0.055;
                    }
                    if (profile.Ridges > 0) h += IceRidges(x, y, z, seed + 6) * 0.016 * profile.Ridges * Math.Max(0.35, (double)smooth[k]);
                    map[k] = (float)h;
                }
            });
        }

        // Large young craters: a flat floor with a peak in the middle, terraced walls, a raised rim and a ragged apron.
        // -1 .. about +0.4, in units of the crater's depth.
        public static double ComplexCraters(double x, double y, double z, double frequency, double chance, int seed)
        {
            double sx = x * frequency, sy = y * frequency, sz = z * frequency;
            int ix = (int)Math.Floor(sx), iy = (int)Math.Floor(sy), iz = (int)Math.Floor(sz);
            double change = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                        if (Noise.Unit(cx, cy, cz, seed) > chance) continue;
                        double px = cx + Noise.Unit(cx, cy, cz, seed + 1) - sx;
                        double py = cy + Noise.Unit(cx, cy, cz, seed + 2) - sy;
                        double pz = cz + Noise.Unit(cx, cy, cz, seed + 3) - sz;
                        double radius = 0.25 + 0.30 * Noise.Unit(cx, cy, cz, seed + 4);
                        double d = Math.Sqrt(px * px + py * py + pz * pz) / radius;
                        if (d >= 1.8) continue;
                        d += Noise.Fbm(sx * 7, sy * 7, sz * 7, 3, seed + 5) * 0.09 * Math.Min(1, d * 2);
                        double deep = radius / 0.55, at;
                        if (d < 0.62) at = -0.72 + 0.46 * Math.Exp(-d * d / 0.020);
                        else if (d < 1.02)
                        {
                            double t = (d - 0.62) / 0.40;                  // up the wall, with two soft terraces
                            double stepped = Math.Floor(t * 2) / 2 + Ease(0.2, 1.0, t * 2 - Math.Floor(t * 2)) / 2;
                            at = -0.72 + 1.02 * (t + stepped) / 2;
                        }
                        else
                        {
                            double fade = Math.Max(0, (1.8 - d) / 0.78);
                            at = 0.30 * fade * fade * (1 + 0.9 * Noise.Fbm(sx * 11, sy * 11, sz * 11, 3, seed + 6));
                        }
                        change += at * deep;
                    }
            return Math.Max(-1.2, Math.Min(0.6, change));
        }

        // Cracks in an ice shell squeezed open and shut: a ridge to each side of a narrow trough.
        public static double IceRidges(double x, double y, double z, int seed)
        {
            double wx = x + Noise.Fbm(x * 3, y * 3, z * 3, 3, seed) * 0.12;
            double wy = y + Noise.Fbm(x * 3, y * 3, z * 3, 3, seed + 1) * 0.12;
            double wz = z + Noise.Fbm(x * 3, y * 3, z * 3, 3, seed + 2) * 0.12;
            double total = 0;
            for (int layer = 0; layer < 2; layer++)
            {
                double f = layer == 0 ? 6.0 : 15.0;
                double f1, f2, id;
                Noise.Cells(wx * f, wy * f, wz * f, seed + 3 + layer * 5, out f1, out f2, out id);
                double e = f2 - f1;
                double alive = Ease(-0.12, 0.12, Noise.Fbm(x * 2.4, y * 2.4, z * 2.4, 3, seed + 20 + layer));
                double pair = Math.Exp(-(e - 0.085) * (e - 0.085) / 0.0014) - 0.55 * Math.Exp(-e * e / 0.0009);
                total += pair * alive * (layer == 0 ? 1.0 : 0.55);
            }
            return total;
        }

        static double Ease(double a, double b, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        // what stands above its surroundings is paler, what lies below them darker: it shows the ground's shape from orbit
        static float[] Shades(float[] ground, bool[] still, double sea, int width, int height)
        {
            int reach = Math.Max(2, width / 512);
            // the floor of a sea cannot be seen: what counts for it is the water over it, or every coast would stand out pale
            float[] map = new float[ground.Length];
            for (int k = 0; k < map.Length; k++) map[k] = (float)Math.Max(sea, ground[k]);
            float[] across = new float[map.Length], shade = new float[map.Length];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    double sum = 0;
                    for (int k = -reach; k <= reach; k++) sum += map[j * width + (i + k + width) % width];
                    across[j * width + i] = (float)(sum / (2 * reach + 1));
                }
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    double sum = 0;
                    for (int k = -reach; k <= reach; k++) sum += across[Math.Max(0, Math.Min(height - 1, j + k)) * width + i];
                    int o = j * width + i;
                    double above = map[o] - sum / (2 * reach + 1);
                    shade[o] = still[o] ? 1f : (float)(1 + 0.13 * Math.Tanh(above / 0.009));
                }
            return shade;
        }

        // Heights as the 16-bit map stores them: high byte in green, low byte in blue (KopernicusExpansion's
        // VertexHeightMap16 reads them so). Steps of 64 keep the files small, the height maps being the biggest part of
        // the download: 8 m on the tallest world, where a byte's were 31 m (steps of 32 made the maps a fifth bigger).
        public const int HeightStep = 64;

        // the size of those steps on a world whose heights span that many metres: no more than 9 m anywhere
        public static int StepOf(double deformity)
        {
            int step = HeightStep;
            while (step > 1 && deformity * step / 65536 > 9.2) step /= 2;
            return step;
        }

        public static byte[] Encode16(float[] heights) { return Encode16(heights, HeightStep); }

        public static byte[] Encode16(float[] heights, int step)
        {
            byte[] rgba = new byte[heights.Length * 4];
            for (int k = 0; k < heights.Length; k++)
            {
                int v = (int)(Math.Max(0.0, Math.Min(1.0, heights[k])) * 65535 / step + 0.5) * step;
                if (v > 65535) v = 65536 - step;      // the top step that fits in 16 bits
                rgba[k * 4 + 1] = (byte)(v >> 8);
                rgba[k * 4 + 2] = (byte)(v & 255);
                rgba[k * 4 + 3] = 255;
            }
            return rgba;
        }

        public static double Decode16(byte green, byte blue)
        {
            return ((green << 8) | blue) / 65535.0;
        }
    }
}
