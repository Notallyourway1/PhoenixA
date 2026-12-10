using System;

namespace PhoenixTex
{
    // The banded giants as weather: jets of uneven width that shear and curl into one another, trains of small
    // eddies along their edges, a few great storms, and churning caps over the poles. Everything is sampled on the
    // sphere, so the maps have no seam.
    public static partial class Worlds
    {
        const int Eddies = 90;

        // what one giant's weather is made of, worked out once from its seed
        sealed class Weather
        {
            public double[] Top, Level;                  // the bands, south to north: upper edge and shade (0 dark .. 1 light)
            public double[] X, Y, Z, Size, Spin, Pale;   // the small eddies
            public double[] StormX, StormY, StormZ, StormSize;
        }

        static readonly object building = new object();

        static Weather WeatherOf(GiantLook look)
        {
            Weather w = look.Built as Weather;
            if (w != null) return w;
            lock (building)
            {
                w = look.Built as Weather;
                if (w == null) look.Built = w = Build(look);
            }
            return w;
        }

        static Weather Build(GiantLook look)
        {
            Weather w = new Weather();
            // bands: uneven widths, dark belts and pale zones taking turns, none of them quite the same shade
            System.Collections.Generic.List<double> tops = new System.Collections.Generic.List<double>(), levels = new System.Collections.Generic.List<double>();
            double at = -1;
            for (int k = 0; at < 1; k++)
            {
                double u = Noise.Unit(k, 10, 0, look.Seed), shade = Noise.Unit(k, 11, 0, look.Seed);
                at += (0.055 + 0.17 * u * u) * 17.0 / look.BandScale;
                double level = k % 2 == 0 ? 0.05 + 0.38 * shade : 0.58 + 0.42 * shade;
                tops.Add(at);
                levels.Add(0.5 + (level - 0.5) * look.Contrast);
            }
            w.Top = tops.ToArray();
            w.Level = levels.ToArray();

            w.X = new double[Eddies]; w.Y = new double[Eddies]; w.Z = new double[Eddies];
            w.Size = new double[Eddies]; w.Spin = new double[Eddies]; w.Pale = new double[Eddies];
            for (int k = 0; k < Eddies; k++)
            {
                // along the edges of bands, where the jets rub
                double y = w.Top[(int)(Noise.Unit(k, 0, 1, look.Seed) * (w.Top.Length - 1))] + (Noise.Unit(k, 1, 1, look.Seed) - 0.5) * 0.03;
                y = Math.Max(-0.82, Math.Min(0.82, y));
                double lon = Noise.Unit(k, 2, 1, look.Seed) * 2 * Math.PI, flat = Math.Sqrt(1 - y * y);
                w.X[k] = flat * Math.Cos(lon); w.Y[k] = y; w.Z[k] = flat * Math.Sin(lon);
                double size = Noise.Unit(k, 3, 1, look.Seed);
                w.Size[k] = 0.028 + 0.07 * size * size;
                w.Spin[k] = (Noise.Unit(k, 4, 1, look.Seed) < 0.5 ? -1 : 1) * (4 + 4 * Noise.Unit(k, 5, 1, look.Seed));
                // a few are bright ovals of their own
                w.Pale[k] = Noise.Unit(k, 6, 1, look.Seed) < 0.18 ? 0.55 + 0.45 * Noise.Unit(k, 7, 1, look.Seed) : 0;
            }

            w.StormX = new double[3]; w.StormY = new double[3]; w.StormZ = new double[3]; w.StormSize = new double[3];
            double[] sizes = { 0.30, 0.18, 0.12 };
            for (int k = 0; k < 3; k++)
            {
                double cx = Noise.Unit(k, 0, 0, look.Seed) * 2 - 1;
                double cy = (Noise.Unit(k, 1, 0, look.Seed) * 2 - 1) * 0.55;
                double cz = Noise.Unit(k, 2, 0, look.Seed) * 2 - 1;
                double l = Math.Sqrt(cx * cx + cy * cy + cz * cz) + 1e-9;
                w.StormX[k] = cx / l; w.StormY[k] = cy / l; w.StormZ[k] = cz / l;
                w.StormSize[k] = sizes[k] * (0.8 + 0.4 * Noise.Unit(k, 3, 0, look.Seed));
            }
            return w;
        }

        // turns the point about the axis (cx, cy, cz) (Rodrigues)
        static void Swirl(ref double x, ref double y, ref double z, double cx, double cy, double cz, double angle)
        {
            double ca = Math.Cos(angle), sa = Math.Sin(angle);
            double dot = x * cx + y * cy + z * cz;
            double kx = cy * z - cz * y, ky = cz * x - cx * z, kz = cx * y - cy * x;
            double nx = x * ca + kx * sa + cx * dot * (1 - ca);
            double ny = y * ca + ky * sa + cy * dot * (1 - ca);
            double nz = z * ca + kz * sa + cz * dot * (1 - ca);
            x = nx; y = ny; z = nz;
        }

        // 1 on the edge between two bands, where the jets rub and the weather is, 0 in the middle of one
        static double NearEdge(Weather w, double lat)
        {
            double nearest = 2;
            for (int k = 0; k < w.Top.Length - 1; k++) nearest = Math.Min(nearest, Math.Abs(lat - w.Top[k]));
            return Step(0.05, 0.008, nearest);
        }

        static double BandShade(Weather w, double lat)
        {
            int k = 0;
            while (k < w.Top.Length - 1 && lat > w.Top[k]) k++;
            double shade = w.Level[k];
            const double Soft = 0.011;
            if (k < w.Top.Length - 1) shade += (w.Level[k + 1] - shade) * 0.5 * Step(w.Top[k] - Soft, w.Top[k], lat);
            if (k > 0) shade += (w.Level[k - 1] - shade) * 0.5 * (1 - Step(w.Top[k - 1], w.Top[k - 1] + Soft, lat));
            return shade;
        }

        public static void Giant(GiantLook look, double x, double y, double z, out byte r, out byte g, out byte b)
        {
            Weather w = WeatherOf(look);
            double px = x, py = y, pz = z;
            double eye = 0, ring = 0;
            for (int k = 0; k < 3; k++)
            {
                double cx = w.StormX[k], cy = w.StormY[k], cz = w.StormZ[k];
                double dx = px - cx, dy = (py - cy) * 1.8, dz = pz - cz;
                double d = Math.Sqrt(dx * dx + dy * dy + dz * dz) / w.StormSize[k];
                if (d >= 1) continue;
                Swirl(ref px, ref py, ref pz, cx, cy, cz, (1 - d) * (1 - d) * 7.0);
                eye = Math.Max(eye, Step(0.45, 0.1, d));
                ring = Math.Max(ring, Step(0.25, 0.0, Math.Abs(d - 0.62)));
            }
            double pale = 0;
            for (int k = 0; k < Eddies; k++)
            {
                double dx = px - w.X[k], dy = (py - w.Y[k]) * 1.5, dz = pz - w.Z[k], size = w.Size[k];
                double square = dx * dx + dy * dy + dz * dz;
                if (square >= size * size) continue;
                double d = Math.Sqrt(square) / size;
                Swirl(ref px, ref py, ref pz, w.X[k], w.Y[k], w.Z[k], (1 - d) * (1 - d) * w.Spin[k]);
                pale = Math.Max(pale, w.Pale[k] * Step(0.62, 0.15, d));
            }

            int seed = look.Seed;
            // noise squashed north to south, so what it draws runs east to west; then bent by itself, which makes curls
            double qx = Noise.Fbm(px * 3.1, py * 8.5, pz * 3.1, 5, seed + 1);
            double qy = Noise.Fbm(px * 3.1 + 5.2, py * 8.5, pz * 3.1, 5, seed + 2);
            double curl = Noise.Fbm(px * 6.5 + 3.4 * qx, py * 15 + 3.4 * qy, pz * 6.5 - 3.4 * qx, 5, seed + 3);
            // calm in the middle of a band, wild along its edges
            double rough = 0.45 + 0.9 * NearEdge(w, py + 0.4 * look.Turbulence * qx);
            double lat = py + look.Turbulence * (0.75 * qx + 1.45 * rough * curl);
            double streak = Noise.Fbm(px * 9 + 2 * curl, py * 46 + 2.5 * qx, pz * 9, 5, seed + 4);
            double mottle = Noise.Fbm(px * 17 + 3 * curl, py * 27, pz * 17 - 3 * qy, 4, seed + 5);

            double depth = look.Contrast * look.Contrast;       // a hazy giant shows little of its weather
            double shade = BandShade(w, lat) + (0.42 * streak + 0.14 * mottle * rough + 0.34 * curl * rough) * (0.3 + 0.7 * depth);
            Colour c = Mix(Pal(look.Palette, 0), Pal(look.Palette, 1), Step(0.0, 0.33, shade));
            c = Mix(c, Pal(look.Palette, 2), Step(0.33, 0.66, shade));
            c = Mix(c, Pal(look.Palette, 3), Step(0.66, 1.0, shade));
            if (pale > 0) c = Mix(c, Pal(look.Palette, 3), pale);

            // the poles: no bands left there, only a crowd of storms
            double polar = Step(0.66, 0.88, Math.Abs(py) + 0.12 * qx + 0.08 * curl);
            if (polar > 0)
            {
                double f1, f2, id;
                Noise.Cells(px * 7 + 1.6 * qx, py * 7 + 1.6 * curl, pz * 7 + 1.6 * qy, seed + 6, out f1, out f2, out id);
                double churn = Noise.Fbm(px * 8 + 3 * curl, py * 8 + 3 * qx, pz * 8 + 3 * qy, 5, seed + 7);
                double cyclone = Step(0.62, 0.1, f1) * (0.5 + id);
                Colour cap = Mix(Pal(look.Palette, 4), Pal(look.Palette, 1), 0.2 + 0.6 * depth * Step(-0.2, 0.5, churn + 0.45 * cyclone));
                cap = Mix(cap, Pal(look.Palette, 2), Step(0.3, 0.8, cyclone + churn) * 0.6 * depth);
                cap = Shade(cap, 1 + 0.3 * churn);
                c = Mix(c, cap, polar);
            }
            c = Shade(c, 1 + (0.13 * streak + 0.05 * mottle) * look.Contrast);
            c = Mix(c, Pal(look.Palette, 5), eye * 0.85);
            c = Mix(c, Pal(look.Palette, 6), ring * 0.7);
            r = Byte(c.R); g = Byte(c.G); b = Byte(c.B);
        }

        // ---- Ignavar: crimson and gold ----
        static readonly GiantLook IgnavarLook = new GiantLook
        {
            Seed = 701, BandScale = 17, Turbulence = 0.095, Contrast = 1,
            Palette = new int[] { 84, 18, 20, 168, 48, 26, 214, 110, 38, 242, 188, 96, 52, 16, 28, 255, 214, 120, 92, 20, 18 }
        };

        public static void GasGiant(double x, double y, double z, out byte r, out byte g, out byte b)
        {
            Giant(IgnavarLook, x, y, z, out r, out g, out b);
        }
    }
}
