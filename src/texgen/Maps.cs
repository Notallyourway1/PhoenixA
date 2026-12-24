using System;

namespace PhoenixTex
{
    public static class Maps
    {
        public delegate void Paint(double x, double y, double z, out byte r, out byte g, out byte b);

        // The colour of one pixel, as the average of four points spread across it: edges (coasts, cracks, cloud swirls)
        // come out smooth instead of stepped. Heights and biomes are still taken at the pixel's centre.
        public static void Colour(Paint paint, int i, int j, int width, int height, out byte r, out byte g, out byte b)
        {
            int red = 2, green = 2, blue = 2;                       // so that the division below rounds
            for (int k = 0; k < 4; k++)
            {
                double x, y, z;
                byte pr, pg, pb;
                Direction(i + (k % 2 - 0.5) * 0.5, j + (k / 2 - 0.5) * 0.5, width, height, out x, out y, out z);
                paint(x, y, z, out pr, out pg, out pb);
                red += pr; green += pg; blue += pb;
            }
            r = (byte)(red / 4); g = (byte)(green / 4); b = (byte)(blue / 4);
        }

        // Pixel centre of an equirectangular map to a unit vector; row 0 is the north pole.
        public static void Direction(double i, double j, int width, int height, out double x, out double y, out double z)
        {
            double lon = (i + 0.5) / width * 2 * Math.PI;
            double lat = Math.PI / 2 - (j + 0.5) / height * Math.PI;
            double c = Math.Cos(lat);
            x = c * Math.Cos(lon);
            y = Math.Sin(lat);
            z = c * Math.Sin(lon);
        }

        // A map averaged down by a whole factor (1 gives it back as it is).
        public static float[] Halved(float[] map, int width, int height, int factor)
        {
            if (factor <= 1) return map;
            int w = width / factor, h = height / factor;
            float[] small = new float[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    double sum = 0;
                    for (int y = 0; y < factor; y++)
                        for (int x = 0; x < factor; x++) sum += map[(j * factor + y) * width + i * factor + x];
                    small[j * w + i] = (float)(sum / (factor * factor));
                }
            return small;
        }

        // Only what stands out from its surroundings: the map less itself smoothed over that many degrees. The far picture of a
        // world is a ball with its ground already on it, a corner every 1.7 degrees. On most that is next to nothing; on one
        // torn open it is steep, and normals with all of it once more turned whole slopes away from the light.
        public static float[] Fine(float[] heights, int width, int height, double degrees)
        {
            float[] soft = (float[])heights.Clone(), next = new float[heights.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                System.Threading.Tasks.Parallel.For(0, height, delegate(int j)
                {
                    double lat = Math.PI / 2 - (j + 0.5) / height * Math.PI;
                    int reach = (int)Math.Min(width / 4, Math.Max(1, degrees / 360 * width / 2 / Math.Max(0.02, Math.Cos(lat)) + 0.5));
                    double sum = 0;
                    for (int k = -reach; k <= reach; k++) sum += soft[j * width + (k + width) % width];
                    for (int i = 0; i < width; i++)
                    {
                        next[j * width + i] = (float)(sum / (2 * reach + 1));
                        sum += soft[j * width + (i + reach + 1) % width] - soft[j * width + (i - reach + width) % width];
                    }
                });
                int down = (int)Math.Max(1, degrees / 180 * height / 2 + 0.5);
                System.Threading.Tasks.Parallel.For(0, width, delegate(int i)
                {
                    for (int j = 0; j < height; j++)
                    {
                        double sum = 0;
                        for (int k = -down; k <= down; k++) sum += next[Math.Max(0, Math.Min(height - 1, j + k)) * width + i];
                        soft[j * width + i] = (float)(sum / (2 * down + 1));
                    }
                });
            }
            for (int k = 0; k < soft.Length; k++) soft[k] = heights[k] - soft[k];
            return soft;
        }

        // Tangent-space normals in the layout KSP's shaders unpack: x in alpha, y in green, red full.
        public static byte[] NormalMap(float[] heights, int width, int height, double deformity, double radius, double strength)
        {
            byte[] rgba = new byte[width * height * 4];
            double dyMetres = Math.PI * radius / height;
            for (int j = 0; j < height; j++)
            {
                double lat = Math.PI / 2 - (j + 0.5) / height * Math.PI;
                double dxMetres = 2 * Math.PI * radius * Math.Max(Math.Cos(lat), 0.08) / width;
                int north = Math.Max(0, j - 1), south = Math.Min(height - 1, j + 1);
                for (int i = 0; i < width; i++)
                {
                    int west = (i + width - 1) % width, east = (i + 1) % width;
                    double slopeEast = (heights[j * width + east] - heights[j * width + west]) * deformity / (2 * dxMetres);
                    double slopeNorth = (heights[north * width + i] - heights[south * width + i]) * deformity / (2 * dyMetres);
                    double nx = -slopeEast * strength, ny = -slopeNorth * strength, nz = 1;
                    double l = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    byte bx = Pack(nx / l), by = Pack(ny / l);
                    int o = (j * width + i) * 4;
                    rgba[o] = 255; rgba[o + 1] = by; rgba[o + 2] = by; rgba[o + 3] = bx;
                }
            }
            return rgba;
        }

        static byte Pack(double v)
        {
            int b = (int)Math.Floor((v * 0.5 + 0.5) * 255 + 0.5);
            return (byte)Math.Max(0, Math.Min(255, b));
        }

        // Accretion disk as a radial strip for Singularity: x = angle (wraps), bottom row = inner edge.
        public static byte[] DiskStrip(int width, int height)
        {
            byte[] rgba = new byte[width * height * 4];
            for (int j = 0; j < height; j++)
            {
                double r = 1 - (j + 0.5) / height;         // 0 at the inner edge, 1 at the outer
                for (int i = 0; i < width; i++)
                {
                    double a = (i + 0.5) / width * 2 * Math.PI;
                    double cx = Math.Cos(a), cz = Math.Sin(a);
                    // streaks: slow around the disk, fast across it, with a spiral shear
                    double ca = Math.Cos(a + r * 5.0), sa = Math.Sin(a + r * 5.0);
                    double streak = Noise.Fbm(ca * 2.2, r * 26, sa * 2.2, 5, 801);
                    double clump = Noise.Fbm(cx * 5, r * 7, cz * 5, 4, 802);
                    double fine = Noise.Fbm(ca * 6, r * 90, sa * 6, 4, 803);           // hair-thin streaks of shearing gas
                    double arms = Math.Sin(2 * a + r * 9.0) * 0.5 + 0.5;               // two spiral density waves
                    double rim = Math.Exp(-Math.Pow((r - 0.02) / 0.02, 2));            // the hot thin inner edge
                    double lane = 1 - 0.55 * Math.Exp(-Math.Pow((r - 0.46) / 0.025, 2)) - 0.4 * Math.Exp(-Math.Pow((r - 0.72) / 0.03, 2));   // dark dust lanes

                    double heat = Math.Pow(1 - r, 2.6);
                    double light = ((0.10 + 1.25 * heat) * (1 + streak * 1.1 + clump * 0.5 + fine * 0.9) * (0.8 + 0.4 * arms) + 1.1 * rim) * lane;
                    // blue-white inside, gold in the middle, deep red and dusty outside
                    double red = 150 + 105 * Math.Min(1, (1 - r) * 1.8);
                    double green = 34 + 210 * Math.Pow(1 - r, 1.7);
                    double blue = 14 + 241 * Math.Pow(1 - r, 4.0);

                    double alpha = Math.Min(1, light * 1.4);
                    alpha *= Smooth(0.0, 0.01, r) * (1 - Smooth(0.62, 0.985, r));
                    // The strip is read with wrap-around, so an edge lookup mixes the top row with the bottom row. The
                    // edge rows are black as well as transparent: a reader that ignores alpha then shows no ring there.
                    double edge = Smooth(0.0, 0.006, r) * (1 - Smooth(0.97, 1.0, r));
                    int o = (j * width + i) * 4;
                    rgba[o] = Clip(red * Math.Min(1.15, 0.45 + light) * edge);
                    rgba[o + 1] = Clip(green * Math.Min(1.15, 0.45 + light) * edge);
                    rgba[o + 2] = Clip(blue * Math.Min(1.15, 0.45 + light) * edge);
                    rgba[o + 3] = Clip(alpha * 255);
                }
            }
            return rgba;
        }

        // A planet's ring as a strip: x runs from its inner edge to its outer and every row is the same. Alpha is how
        // much of it is there: Ignavar's is a broad ring with grooves and divisions, Brevane's a few thin icy ringlets.
        public static byte[] RingStrip(string planet, int width, int height)
        {
            bool broad = planet == "Ignavar";
            // the other ringed giants: ringlets like Brevane's, shifted and tinted to each
            GiantLook look = planet == "Ignavar" || planet == "Brevane" ? null : Worlds.LookOf(planet);
            double slide = look == null ? 0 : (look.Seed % 100) / 100.0 * 0.12 - 0.06;
            byte[] rgba = new byte[width * height * 4];
            for (int i = 0; i < width; i++)
            {
                double u = (i + 0.5) / width;
                double groove = Noise.Fbm(u * 34, 0.37, 0.61, 4, broad ? 911 : 931);
                double fine = Noise.Fbm(u * 190, 1.43, 0.29, 3, broad ? 912 : 932);
                double tone = Noise.Fbm(u * 7, 0.71, 1.17, 3, broad ? 913 : 933);
                double alpha, red, green, blue;
                if (broad)
                {
                    alpha = (0.46 + 0.34 * Smooth(0.16, 0.30, u) - 0.22 * Smooth(0.70, 0.80, u)) * (1 + 0.7 * groove + 0.45 * fine);
                    alpha *= Gap(u, 0.215, 0.014) * Gap(u, 0.625, 0.032) * Gap(u, 0.845, 0.010) * Gap(u, 0.905, 0.006);
                    double warm = Math.Max(0, Math.Min(1, 0.5 + 1.4 * tone));
                    red = 150 + 78 * warm + 30 * fine;
                    green = 98 + 78 * warm + 26 * fine;
                    blue = 78 + 52 * warm + 20 * fine;
                }
                else
                {
                    // ringlets: where each lies, how wide it is and how thick
                    double[,] ringlets = { { 0.12, 0.014, 0.50 }, { 0.25, 0.006, 0.66 }, { 0.40, 0.022, 0.42 },
                                           { 0.58, 0.007, 0.74 }, { 0.66, 0.005, 0.55 }, { 0.87, 0.030, 0.80 } };
                    alpha = 0.045;
                    for (int k = 0; k < ringlets.GetLength(0); k++)
                    {
                        double d = (u - ringlets[k, 0] - (k % 2 == 0 ? slide : -slide)) / ringlets[k, 1];
                        alpha += ringlets[k, 2] * Math.Exp(-d * d);
                    }
                    alpha *= 1 + 0.35 * fine;
                    red = 168 + 50 * tone + 20 * fine;
                    green = 192 + 40 * tone + 20 * fine;
                    blue = 214 + 26 * tone + 16 * fine;
                    if (look != null)
                    {
                        red = look.Palette[9] * 0.85 + 40 * tone + 20 * fine;
                        green = look.Palette[10] * 0.85 + 40 * tone + 20 * fine;
                        blue = look.Palette[11] * 0.85 + 30 * tone + 16 * fine;
                    }
                }
                alpha = Math.Min(0.92, Math.Max(0, alpha)) * Smooth(0.0, 0.05, u) * (1 - Smooth(0.93, 1.0, u));
                for (int j = 0; j < height; j++)
                {
                    int o = (j * width + i) * 4;
                    rgba[o] = Clip(red); rgba[o + 1] = Clip(green); rgba[o + 2] = Clip(blue);
                    rgba[o + 3] = Clip(alpha * 255);
                }
            }
            return rgba;
        }

        // 0 in the middle of a gap at "at", "half" wide to either side, 1 clear of it
        static double Gap(double u, double at, double half)
        {
            return Smooth(half * 0.6, half * 1.3, Math.Abs(u - at));
        }

        static double Smooth(double a, double b, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        static byte Clip(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }
    }
}
