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
            if (look.Mark.Length > 0) c = Signature_(look, c, x, y, z, curl, qx);
            r = Byte(c.R); g = Byte(c.G); b = Byte(c.B);
        }

        // an oval storm at (latitude, longitude): 1 in its middle .. 0 outside; turn and d for drawing inside it
        static double Oval(double x, double y, double z, double latitude, double longitude, double wide, double tall,
                           out double d, out double turn)
        {
            double cl = Math.Cos(latitude), cx = cl * Math.Cos(longitude), cy = Math.Sin(latitude), cz = cl * Math.Sin(longitude);
            double east = -Math.Sin(longitude) * x + Math.Cos(longitude) * z;
            double north = -Math.Sin(latitude) * Math.Cos(longitude) * x + cl * y - Math.Sin(latitude) * Math.Sin(longitude) * z;
            if (x * cx + y * cy + z * cz < 0) { d = 9; turn = 0; return 0; }
            double u = east / wide, v = north / tall;
            d = Math.Sqrt(u * u + v * v);
            turn = Math.Atan2(v, u);
            return Step(1.08, 0.86, d);
        }

        // The one thing each giant shows that no other does.
        static Colour Signature_(GiantLook look, Colour c, double x, double y, double z, double curl, double qx)
        {
            double lat = Math.Asin(Math.Max(-1, Math.Min(1, y))), turn = Math.Atan2(z, x), d, a;
            Colour dark = Pal(look.Palette, 0), mid = Pal(look.Palette, 1), light = Pal(look.Palette, 3), white = C(255, 252, 244);
            double from = 2 * Math.PI * Noise.Unit(5, 5, 5, look.Seed);
            switch (look.Mark)
            {
                case "great spot":          // one storm wider than a world, with arms inside it
                {
                    double in_ = Oval(x, y, z, -0.38, from, 0.46, 0.26, out d, out a);
                    if (in_ > 0)
                    {
                        double arms = 0.5 + 0.5 * Math.Sin(2 * a + d * 15 + 3 * curl);
                        Colour storm = Mix(Pal(look.Palette, 6), light, arms * (0.35 + 0.65 * d));
                        c = Mix(c, Mix(storm, Pal(look.Palette, 5), Step(0.35, 0.0, d)), in_);
                    }
                    double collar = Math.Exp(-(d - 1.18) * (d - 1.18) / 0.008);
                    return Mix(c, white, collar * 0.45);
                }
                case "dark spot":           // a dark oval with a bright cloud riding its edge
                {
                    double ragged = 0.10 * qx + 0.09 * curl;
                    double hole = Oval(x, y + ragged, z, -0.32, from, 0.34, 0.17, out d, out a);
                    if (hole > 0)
                    {
                        double arms = 0.5 + 0.5 * Math.Sin(2 * a + d * 9 + 5 * curl);
                        c = Mix(c, Shade(Mix(dark, mid, arms * 0.35 * d), 0.6 + 0.25 * d), hole * 0.85);
                    }
                    double cloud = Oval(x, y + ragged, z, -0.53, from + 0.14, 0.32, 0.06, out d, out a);
                    double wisps = Clamp(0.45 + 2.4 * Noise.Fbm(x * 8, y * 30, z * 8, 4, look.Seed + 33));
                    return Mix(c, white, cloud * wisps * 0.85);
                }
                case "polar hexagon":       // a six-sided jet round the north pole
                {
                    double rho = Math.PI / 2 - lat, sector = Math.PI / 3;
                    double local = turn - sector * Math.Floor(turn / sector) - sector / 2;
                    double edge = 0.46 * Math.Cos(sector / 2) / Math.Cos(local);
                    rho += 0.022 * curl + 0.012 * qx;            // the jet meanders a little
                    if (rho > edge * 1.35) return c;
                    c = Mix(c, Mix(dark, mid, 0.35 + 0.5 * curl), Step(edge + 0.03, edge - 0.03, rho) * 0.75);
                    c = Mix(c, light, Math.Exp(-(rho - edge) * (rho - edge) / 0.0016) * Clamp(0.42 + 1.3 * curl));
                    return Mix(c, white, Step(0.11, 0.02, rho) * 0.45);
                }
                case "string of pearls":    // white ovals one after another round one latitude
                {
                    for (int k = 0; k < 11; k++)
                    {
                        double at = from + k * 2 * Math.PI / 11 + (Noise.Unit(k, 6, 0, look.Seed) - 0.5) * 0.18;
                        double size = 0.055 + 0.035 * Noise.Unit(k, 7, 0, look.Seed);
                        double in_ = Oval(x, y, z, -0.60, at, size * 1.35, size, out d, out a);
                        double rim = Math.Exp(-(d - 1.25) * (d - 1.25) / 0.02);
                        c = Mix(c, dark, rim * 0.6);
                        c = Mix(c, white, in_ * (0.85 + 0.15 * Math.Sin(a + d * 8)));
                    }
                    return c;
                }
                case "outbreak":            // one storm that has spread its white churn right round the world
                {
                    double band = Step(0.17, 0.05, Math.Abs(lat - 0.42 + 0.06 * qx));
                    double behind = turn - from; behind -= 2 * Math.PI * Math.Floor(behind / (2 * Math.PI));
                    double churn = Step(-0.15, 0.30, curl + 0.12 * Math.Sin(9 * turn + 30 * lat));
                    c = Mix(c, white, band * churn * (0.9 - 0.45 * behind / (2 * Math.PI)));
                    double head = Oval(x, y, z, 0.42, from, 0.22, 0.15, out d, out a);
                    return Mix(c, Mix(light, white, 0.5 + 0.5 * Math.Sin(a * 2 + d * 11 + 6 * curl)), head * Clamp(0.8 + curl));
                }
                case "festoons":            // dark hooks trailing off the middle belt
                {
                    double hang = lat - 0.04 + 0.03 * qx;
                    c = Mix(c, light, Step(0.28, 0.08, Math.Abs(hang + 0.07)) * 0.32);
                    double reach = Step(-0.19, -0.09, hang) * Step(0.14, 0.06, hang);
                    double hook = Math.Sin(14 * turn + 24 * hang + 80 * hang * hang + 3.5 * curl);
                    double knot = Math.Exp(-(hang - 0.11) * (hang - 0.11) / 0.0012);
                    c = Mix(c, Shade(dark, 0.7), Step(0.35, 0.85, hook) * reach * 0.95);
                    return Mix(c, Shade(dark, 0.6), knot * Step(-0.3, 0.6, Math.Sin(14 * turn + 3.1 + 3 * curl)) * 0.9);
                }
                case "twin spots":          // two storms of different colours, circling close
                {
                    for (int k = 0; k < 2; k++)
                    {
                        double in_ = Oval(x, y, z, 0.30 - 0.13 * k, from + 0.62 * k, 0.24 - 0.05 * k, 0.15 - 0.03 * k, out d, out a);
                        if (in_ > 0) c = Mix(c, Mix(k == 0 ? light : Shade(dark, 0.6), k == 0 ? Pal(look.Palette, 5) : mid,
                                                    0.5 + 0.5 * Math.Sin(a * 2 + d * 12)), in_);
                        c = Mix(c, white, Math.Exp(-(d - 1.2) * (d - 1.2) / 0.01) * 0.35);
                    }
                    return c;
                }
                case "chevrons":            // slanted bars pointing along the equator
                {
                    double band = Step(0.24, 0.14, Math.Abs(lat));
                    if (!(band > 0)) return c;
                    double run = 17 * turn / (2 * Math.PI) + Math.Abs(lat) * 3.4 + 0.45 * curl + 0.25 * qx + 0.3 * Math.Sin(3 * turn + from);
                    double bar = Math.Sin(2 * Math.PI * run);
                    double here = band * Clamp(0.85 + 1.8 * Noise.Fbm(x * 3, y * 7, z * 3, 4, look.Seed + 35));
                    c = Mix(c, Shade(dark, 0.75), Step(0.25, 0.9, bar) * here * 0.82);
                    return Mix(c, light, Step(0.25, 0.9, -bar) * here * 0.55);
                }
                case "polar whirl":         // one great spiral winding into the north pole
                {
                    double rho = Math.PI / 2 - lat;
                    if (rho > 0.95) return c;
                    double reach = Step(0.95, 0.55, rho);
                    double arm = Math.Sin(3 * turn + 11 * Math.Log(rho + 0.05) + 2.2 * curl);
                    c = Mix(c, white, Step(0.15, 0.95, arm) * reach * 0.8);
                    c = Mix(c, Shade(dark, 0.8), Step(0.15, 0.95, -arm) * reach * 0.75);
                    c = Mix(c, white, Math.Exp(-(rho - 0.13) * (rho - 0.13) / 0.0014) * 0.8);
                    return Mix(c, Shade(dark, 0.5), Step(0.11, 0.06, rho));
                }
                case "ember rifts":         // the deck torn open along its belts, the heat below showing through
                {
                    double px = x, py = y, pz = z;
                    Warp(ref px, ref py, ref pz, 3.0, 0.12, look.Seed + 40);
                    double tear = Math.Abs(Noise.Gradient(px * 3.2, py * 11, pz * 3.2, look.Seed + 41) + 0.25 * curl);
                    double here = Step(0.95, 0.55, Math.Abs(lat)) * Clamp(0.45 + 2.0 * Noise.Fbm(x * 2, y * 4, z * 2, 3, look.Seed + 42));
                    double rift = (1 - Step(0.035, 0.11, tear)) * here;
                    double shore = Clamp((1 - Step(0.10, 0.24, tear)) * here - rift);
                    c = Mix(c, Shade(dark, 0.6), shore * 0.75);
                    return Mix(c, Mix(Pal(look.Palette, 6), Pal(look.Palette, 5), Step(0.06, 0.0, tear)), rift * 0.95);
                }
                case "two faces":           // the north dim and cold in colour, the south bright, a wavy front between
                {
                    double front = lat - 0.06 - 0.07 * Math.Sin(5 * turn) - 0.22 * curl - 0.10 * qx;
                    double north = Step(-0.06, 0.06, front);
                    c = Mix(c, Shade(Mix(c, dark, 0.45), 0.72), north);
                    c = Mix(c, Mix(c, light, 0.30), 1 - north);
                    return Mix(c, light, Math.Exp(-front * front / 0.0016) * Clamp(0.35 + 1.4 * curl) * 0.55);
                }
            }
            return c;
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
