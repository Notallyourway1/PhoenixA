using System;

namespace PhoenixTex
{
    // The grain of the stars' faces, as grey maps wrapped round a ball (src\plugin\SkySurface.cs colours them), and
    // the bright network that creeps over them (SkyActivity.Boil adds it on, so black there adds nothing).
    // Sampled on the sphere itself, so there is no seam and nothing is pinched at the poles.
    public static class StarFaces
    {
        public static readonly string[] Names = { "Smooth", "Granules", "Cells", "Flecks" };
        public const int Width = 2048, Height = 1024;

        // 0..1 brightness of one point of the named face
        public static double Brightness(string name, double x, double y, double z)
        {
            double f1, f2, id;
            if (name == "Smooth")
            {
                // a hot star: no grain to speak of, only broad mottling and a fine faint speckle
                double broad = Noise.Fbm(x * 4.5, y * 4.5, z * 4.5, 5, 9101), speck = Noise.Fbm(x * 60, y * 60, z * 60, 3, 9102);
                double swirl = Noise.Fbm(x * 13 + broad * 2, y * 13, z * 13 - broad * 2, 4, 9103);
                return Clamp(0.925 + broad * 0.12 + swirl * 0.09 + speck * 0.07);
            }
            if (name == "Flecks")
            {
                // thin bright walls round the large flows, bright points along them, and here and there a bright region
                double sx = x + Noise.Fbm(x * 9, y * 9, z * 9, 3, 9501) * 0.09, sy = y + Noise.Fbm(x * 9 + 4, y * 9, z * 9, 3, 9502) * 0.09,
                       sz = z + Noise.Fbm(x * 9, y * 9 + 2, z * 9, 3, 9503) * 0.09;
                Noise.Cells(sx * 13, sy * 13, sz * 13, 9504, out f1, out f2, out id);
                double wall = 1 - Smooth(0.0, 0.13, f2 - f1);
                double where = Smooth(-0.15, 0.3, Noise.Fbm(x * 6, y * 6, z * 6, 4, 9505));
                Noise.Cells(sx * 52, sy * 52, sz * 52, 9506, out f1, out f2, out id);
                double point = id > 0.72 ? 1 - Smooth(0.08, 0.30, f1) : 0;
                double region = Smooth(0.16, 0.48, Noise.Fbm(x * 3.3, y * 3.3, z * 3.3, 5, 9507));
                double crinkle = Smooth(-0.05, 0.35, Noise.Fbm(x * 34, y * 34, z * 34, 3, 9508));
                return Clamp(0.62 * wall * where + 0.75 * point * (0.3 + 0.7 * where) + 0.55 * region * crinkle);
            }
            double wx = x + Noise.Fbm(x * 7, y * 7, z * 7, 3, 9201) * 0.05;
            double wy = y + Noise.Fbm(x * 7 + 3, y * 7, z * 7, 3, 9202) * 0.05;
            double wz = z + Noise.Fbm(x * 7, y * 7 + 5, z * 7, 3, 9203) * 0.05;
            if (name == "Granules")
            {
                // rising gas: bright grains with darker lanes where it sinks again, gathered into larger flows
                double ux = wx + Noise.Fbm(x * 41, y * 41, z * 41, 2, 9304) * 0.016,
                       uy = wy + Noise.Fbm(x * 41 + 5, y * 41, z * 41, 2, 9305) * 0.016,
                       uz = wz + Noise.Fbm(x * 41, y * 41 + 7, z * 41, 2, 9306) * 0.016;
                Noise.Cells(ux * 40, uy * 40, uz * 40, 9301, out f1, out f2, out id);
                double lane = Smooth(0.0, 0.55, f2 - f1), dome = 1 - Smooth(0.05, 0.8, f1);
                double patch = Noise.Fbm(x * 5, y * 5, z * 5, 4, 9302);
                double fizz = Noise.Fbm(x * 95, y * 95, z * 95, 2, 9307);
                double g1, g2, large;
                Noise.Cells(wx * 8, wy * 8, wz * 8, 9303, out g1, out g2, out large);
                double flow = Smooth(0.0, 0.30, g2 - g1);
                return Clamp(0.73 + 0.11 * lane + 0.10 * dome + 0.11 * (id - 0.5) + 0.05 * (flow - 0.7) + patch * 0.19 + fizz * 0.11);
            }
            // a giant: a few convection cells as wide as a good part of the star, each boiling with smaller ones
            double bx = x + Noise.Fbm(x * 2, y * 2, z * 2, 4, 9401) * 0.28;
            double by = y + Noise.Fbm(x * 2 + 7, y * 2, z * 2, 4, 9402) * 0.28;
            double bz = z + Noise.Fbm(x * 2, y * 2 + 9, z * 2, 4, 9403) * 0.28;
            Noise.Cells(bx * 3.1, by * 3.1, bz * 3.1, 9404, out f1, out f2, out id);
            double edge = Smooth(0.0, 0.45, f2 - f1), heart = 1 - Smooth(0.0, 0.8, f1);
            double fine = Noise.Fbm(x * 18, y * 18, z * 18, 4, 9405);
            double s1, s2, small;
            Noise.Cells(wx * 17, wy * 17, wz * 17, 9406, out s1, out s2, out small);
            double seam = Smooth(0.0, 0.35, s2 - s1);
            return Clamp(0.50 + 0.27 * edge + 0.14 * heart + 0.14 * (id - 0.35) + 0.10 * (seam - 0.6) + fine * 0.26);
        }

        public static byte[] Map(string name, int width, int height)
        {
            byte[] rgba = new byte[width * height * 4];
            System.Threading.Tasks.Parallel.For(0, height, delegate(int j)
            {
                for (int i = 0; i < width; i++)
                {
                    double x, y, z;
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    byte v = (byte)(Brightness(name, x, y, z) * 255 + 0.5);
                    int o = (j * width + i) * 4;
                    rgba[o] = v; rgba[o + 1] = v; rgba[o + 2] = v; rgba[o + 3] = 255;
                }
            });
            return rgba;
        }

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        static double Smooth(double a, double b, double v)
        {
            double t = Clamp((v - a) / (b - a));
            return t * t * (3 - 2 * t);
        }
    }
}
