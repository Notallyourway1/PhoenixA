using System;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // A world's clouds as they are seen from space, where the volume is not drawn but a picture on a ball: their colour and how much they hide,
    // and how they stand up (which EVE lights: _Orbit and _Relief in Configs/Clouds*.cfg). The cover is the same as the volume's
    // (Clouds.Coverage), only the way it looks from far off: the small cells run together, thick tops are white and thin edges grey.
    public static class CloudsFromSpace
    {
        // EVE's own light makes this white; the pictures are painted darker than white so that it can go past them towards the sun
        public const int Brightness = 320;

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        static double Ease(double a, double b, double v)
        {
            double t = Clamp((v - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        // cover: Clouds.Coverage at every pixel, north first. orbit: colour and alpha, as large. relief: which way it slopes, half as large: x grows
        // to the east in red, y to the north in green (its rows are north first too)
        public static void Paint(CloudSpec c, float[] cover, int width, int height, out byte[] orbit, out byte[] relief)
        {
            bool over = c.Style == "Overcast", dust = c.Style == "Dust";
            double billows = over ? 0.35 : dust ? 0.4 : 1;          // dust and a closed deck lie flatter than water clouds
            float[] far = over ? cover : Blurred(cover, width, height);
            byte[] picture = new byte[width * height * 4];
            float[] stands = new float[width * height];
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z;
                for (int i = 0; i < width; i++)
                {
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    int k = j * width + i;
                    // (nothing finer than two pixels: that would be specks)
                    double fray = Noise.Fbm(x * 38, y * 38, z * 38, 3, c.Seed + 93), swell = Noise.Fbm(x * 20, y * 20, z * 20, 4, c.Seed + 92);
                    double grain = Noise.Fbm(x * 90, y * 90, z * 90, 2, c.Seed + 91), tower = Clouds.Kind(c, x, y, z), near = cover[k], wide = far[k];
                    // frayed where it is neither open sky nor a whole deck. (No small gaps in the decks: in the game they were pits, like a cheese's.)
                    double cloud = over ? near : Clamp(Ease(0.06, 0.88, 0.35 * near + 0.65 * wide + 1.2 * fray * wide * (1 - wide)));

                    // thick tops white, thin edges grey, and slow swells of light and shade across a deck; an overcast is all cloud, so its bands
                    // and whirls have to show in the light on it
                    double lit = over ? 0.50 + 0.58 * cloud + 0.16 * swell
                                      : 0.70 + 0.30 * Ease(0.25, 0.95, cloud) + 0.10 * Math.Max(0, tower - 0.45) + 0.16 * swell * Ease(0.3, 0.8, cloud);
                    lit = Math.Max(0.4, Math.Min(1.06, lit));
                    // what is in the shade has the light of the sky; dust has its own warm colour there, and lets the ground through
                    double cool = dust ? 0 : 1 - Ease(0.5, 0.95, lit);
                    picture[k * 4] = Level(c.R * lit * (1 - 0.10 * cool));
                    picture[k * 4 + 1] = Level(c.G * lit * (1 - 0.04 * cool) * (dust ? 0.93 : 1));
                    picture[k * 4 + 2] = Level(c.B * lit * (1 + 0.05 * cool) * (dust ? 0.80 : 1));
                    picture[k * 4 + 3] = Level(255 * (dust ? 0.62 * cloud : 0.96 * Math.Pow(cloud, 0.85)));
                    // towers over decks, billows on both
                    double full = Ease(0.15, 0.6, cloud);
                    stands[k] = (float)(billows * (Math.Pow(cloud, 0.8) * (0.45 + 0.75 * tower) + (0.38 * swell + 0.10 * grain) * full));
                }
            });
            orbit = picture;
            relief = Slopes(stands, width, height);
        }

        static byte Level(double v) { return (byte)Math.Max(0, Math.Min(255, v + 0.5)); }

        // the small cells of a cloud field run together: a mean over some pixels round about, as wide on the ground near the poles as elsewhere
        static float[] Blurred(float[] from, int width, int height)
        {
            float[] to = new float[from.Length];
            Parallel.For(0, height, delegate(int j)
            {
                double wide = Math.Min(10, 1 / Math.Max(0.1, Math.Sin(Math.PI * (j + 0.5) / height)));
                for (int i = 0; i < width; i++)
                {
                    double sum = 0, all = 0;
                    for (int b = -4; b <= 4; b += 2)
                        for (int d = -4; d <= 4; d += 2)
                        {
                            double share = Math.Exp(-(b * b + d * d) / 12.0);
                            sum += share * from[Math.Max(0, Math.Min(height - 1, j + b)) * width + (i + (int)Math.Round(d * wide) + width) % width];
                            all += share;
                        }
                    to[j * width + i] = (float)(sum / all);
                }
            });
            return to;
        }

        static byte[] Slopes(float[] stands, int width, int height)
        {
            int w = width / 2, h = height / 2;
            float[] half = new float[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int k = 2 * j * width + 2 * i;
                    half[j * w + i] = (stands[k] + stands[k + 1] + stands[k + width] + stands[k + width + 1]) / 4;
                }
            byte[] slopes = new byte[w * h * 4];
            Func<int, int, double> at = delegate(int i, int j) { return half[Math.Max(0, Math.Min(h - 1, j)) * w + (i + w) % w]; };
            Parallel.For(0, h, delegate(int j)
            {
                double squash = Math.Max(0.15, Math.Sin(Math.PI * (j + 0.5) / h));
                for (int i = 0; i < w; i++)
                {
                    // near and wide slopes together, or only the finest grain shows
                    double dx = 0.36 * (at(i + 1, j) - at(i - 1, j)) + 0.32 * (at(i + 2, j) - at(i - 2, j));
                    double dy = 0.36 * (at(i, j - 1) - at(i, j + 1)) + 0.32 * (at(i, j - 2) - at(i, j + 2));
                    dx *= 1.5 / squash;
                    dy *= 1.5;
                    double length = Math.Sqrt(1 + dx * dx + dy * dy);
                    int o = (j * w + i) * 4;
                    slopes[o] = Level(127.5 + 127 * dx / length);
                    slopes[o + 1] = Level(127.5 + 127 * dy / length);
                    slopes[o + 2] = slopes[o + 3] = 255;
                }
            });
            return slopes;
        }
    }
}
