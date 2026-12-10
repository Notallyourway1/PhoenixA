using System;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // The giants' weather in motion. It is worked out from the same storms, eddies and bands the colour maps are
    // painted from, so the cloud drifts round exactly what is seen.
    public static partial class Worlds
    {
        public static GiantLook LookOf(string name)
        {
            if (name == "Ignavar") return IgnavarLook;
            foreach (PlanetSpec p in Systems.Planets) if (p.Name == name) return p.Giant;
            return null;
        }

        // the three great storms: centre on the unit sphere and size, { x, y, z, size }
        public static double[][] GreatStorms(GiantLook look)
        {
            Weather w = WeatherOf(look);
            double[][] storms = new double[w.StormX.Length][];
            for (int k = 0; k < storms.Length; k++) storms[k] = new double[] { w.StormX[k], w.StormY[k], w.StormZ[k], w.StormSize[k] };
            return storms;
        }

        // how far a point is from a great storm's centre, in storm sizes; the same oval the paint uses
        static double StormDistance(Weather w, int k, double x, double y, double z)
        {
            double dx = x - w.StormX[k], dy = (y - w.StormY[k]) * 1.8, dz = z - w.StormZ[k];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz) / w.StormSize[k];
        }

        // 1 in the eye and ring of a great storm, 0 clear of them: where the cloud towers and the lightning is
        public static double StormAt(GiantLook look, double x, double y, double z)
        {
            Weather w = WeatherOf(look);
            double most = 0;
            for (int k = 0; k < w.StormX.Length; k++) most = Math.Max(most, Step(1.0, 0.45, StormDistance(w, k, x, y, z)));
            return most;
        }

        // The drift at a point, eastward and northward, in a range of -1..1.
        public static void Flow(GiantLook look, double x, double y, double z, out double east, out double north)
        {
            Weather w = WeatherOf(look);
            double lon = Math.Atan2(z, x), lat = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
            double ex = -Math.Sin(lon), ez = Math.Cos(lon);
            double nx = -Math.Sin(lat) * Math.Cos(lon), ny = Math.Cos(lat), nz = -Math.Sin(lat) * Math.Sin(lon);

            // jets: each band runs against its neighbours, fastest down its middle and still at its edges
            int band = 0;
            while (band < w.Top.Length - 1 && y > w.Top[band]) band++;
            double low = band == 0 ? -1 : w.Top[band - 1];
            double across = Math.Max(0, Math.Min(1, (y - low) / (w.Top[band] - low)));
            east = (band % 2 == 0 ? -0.45 : 0.45) * Math.Sin(Math.PI * across) * Step(0.80, 0.62, Math.Abs(y));
            north = 0;

            // the small eddies, turning with the curls they were painted with
            for (int k = 0; k < Eddies; k++)
            {
                double dx = x - w.X[k], dy = y - w.Y[k], dz = z - w.Z[k], size = w.Size[k];
                double square = dx * dx + 2.25 * dy * dy + dz * dz;
                if (square >= size * size) continue;
                double d = Math.Sqrt(square) / size, round, up, weight = Step(1.0, 0.5, d);
                Round(x, y, z, dx, 2.25 * dy, dz, w.Spin[k], 0.6 * Math.Min(1, d / 0.45), ex, ez, nx, ny, nz, out round, out up);
                east += (round - east) * weight;
                north += (up - north) * weight;
            }
            // The great storms, over everything else; their eyes are calm. Where two reach each other, the one whose
            // heart is nearer rules, and between them the winds meet head on and cancel.
            double pulls = 0, hold = 0, stormEast = 0, stormNorth = 0;
            for (int k = 0; k < w.StormX.Length; k++)
            {
                double d = StormDistance(w, k, x, y, z);
                if (d >= 1.4) continue;
                double round, up, reach = Step(1.4, 0.8, d), pull = reach * Math.Pow(Math.Max(d, 0.1), -6);
                Round(x, y, z, x - w.StormX[k], 3.24 * (y - w.StormY[k]), z - w.StormZ[k], 1, Math.Min(1, d / 0.5),
                      ex, ez, nx, ny, nz, out round, out up);
                pulls += pull;
                stormEast += pull * round;
                stormNorth += pull * up;
                hold = Math.Max(hold, reach);
            }
            if (pulls > 0)
            {
                east += (stormEast / pulls - east) * hold;
                north += (stormNorth / pulls - north) * hold;
            }

            double still = Step(0.97, 0.90, Math.Abs(y));
            east *= still;
            north *= still;
        }

        // A wind running round an oval: (gx, gy, gz) points straight out of it. Positive twist is the way the paint
        // was wound, so the wind goes the other way and the arms trail behind.
        static void Round(double x, double y, double z, double gx, double gy, double gz, double twist, double speed,
                          double ex, double ez, double nx, double ny, double nz, out double east, out double north)
        {
            double tx = y * gz - z * gy, ty = z * gx - x * gz, tz = x * gy - y * gx;
            double length = Math.Sqrt(tx * tx + ty * ty + tz * tz);
            double turn = length < 1e-12 ? 0 : (twist > 0 ? -speed : speed) / length;
            east = (tx * ex + tz * ez) * turn;
            north = (tx * nx + ty * ny + tz * nz) * turn;
        }

        // EVE's layout: red eastward, green northward, blue upward; mid grey is still air
        public static byte[] FlowMap(GiantLook look, int width, int height)
        {
            byte[] map = new byte[width * height * 4];
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z, east, north;
                for (int i = 0; i < width; i++)
                {
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    Flow(look, x, y, z, out east, out north);
                    int o = (j * width + i) * 4;
                    map[o] = (byte)(127.5 + 127.5 * east);
                    map[o + 1] = (byte)(127.5 + 127.5 * north);
                    map[o + 2] = 127;
                    map[o + 3] = 255;
                }
            });
            return map;
        }
    }

    // A sheet of lightning bolts: white, with the shape in the transparency. Row 0 is the top, where the bolt leaves
    // the cloud; it thins and forks on the way down.
    public static class Bolts
    {
        public static byte[] Sheet(int cell, int columns, int rows, int seed)
        {
            int width = cell * columns;
            byte[] rgba = new byte[width * cell * rows * 4];
            for (int i = 0; i < rgba.Length; i += 4) { rgba[i] = 255; rgba[i + 1] = 255; rgba[i + 2] = 255; }
            for (int n = 0; n < columns * rows; n++)
                new Bolt(rgba, width, (n % columns) * cell, (n / columns) * cell, cell, seed + n * 31).Strike();
            return rgba;
        }

        class Bolt
        {
            readonly byte[] rgba;
            readonly int width, left, top, size, seed;
            int draws;

            public Bolt(byte[] rgba, int width, int left, int top, int size, int seed)
            {
                this.rgba = rgba; this.width = width; this.left = left; this.top = top; this.size = size; this.seed = seed;
            }

            double Next() { return Noise.Unit(draws++, 0, 0, seed); }

            public void Strike()
            {
                double margin = size / 24.0;
                double[] x = Path(size * (0.5 + 0.2 * (Next() - 0.5)), margin,
                                  size * (0.5 + 0.3 * (Next() - 0.5)), size - margin, 6, size * 0.11);
                double[] y = pathY;
                int last = x.Length - 1;
                for (int i = 0; i < last; i++)
                {
                    double t = (double)i / last;
                    Line(x[i], y[i], x[i + 1], y[i + 1], size * (0.011 - 0.0065 * t), 255);
                }
                int forks = 5 + (int)(Next() * 4);
                for (int f = 0; f < forks; f++)
                {
                    int from = (int)((0.08 + 0.8 * (f + Next()) / forks) * last);
                    double side = (f % 2 == 0 ? -1 : 1) * (Next() < 0.2 ? -1 : 1);
                    Fork(x[from], y[from], side, size * (0.10 + 0.28 * Next() * (1 - (double)from / last)), 2);
                }
            }

            // a thinner, dimmer branch heading down and out, which may fork again
            void Fork(double fromX, double fromY, double side, double length, int depth)
            {
                double angle = 0.45 + 0.65 * Next(), margin = size / 24.0;
                double toX = Math.Max(margin, Math.Min(size - margin, fromX + side * length * Math.Sin(angle)));
                double toY = Math.Max(margin, Math.Min(size - margin, fromY + length * Math.Cos(angle)));
                double[] x = Path(fromX, fromY, toX, toY, 4, length * 0.13);
                double[] y = pathY;
                int last = x.Length - 1;
                for (int i = 0; i < last; i++)
                {
                    double t = (double)i / last;
                    Line(x[i], y[i], x[i + 1], y[i + 1], size * 0.0022 * depth * (1 - 0.6 * t), (int)((depth == 2 ? 175 : 130) * (1 - 0.45 * t)));
                }
                if (depth > 1)
                {
                    int from = last / 3 + (int)(Next() * last / 3);
                    Fork(x[from], y[from], -side, length * (0.35 + 0.3 * Next()), depth - 1);
                }
            }

            double[] pathY;

            // a jagged line: halve it again and again, knocking each midpoint sideways by half as much each time
            double[] Path(double ax, double ay, double bx, double by, int levels, double wander)
            {
                int count = (1 << levels) + 1;
                double[] x = new double[count], y = new double[count];
                x[0] = ax; y[0] = ay; x[count - 1] = bx; y[count - 1] = by;
                for (int step = count - 1; step > 1; step /= 2, wander *= 0.55)
                    for (int i = step / 2; i < count; i += step)
                    {
                        double x0 = x[i - step / 2], y0 = y[i - step / 2], x1 = x[i + step / 2], y1 = y[i + step / 2];
                        double dx = x1 - x0, dy = y1 - y0, l = Math.Sqrt(dx * dx + dy * dy) + 1e-9;
                        double push = (Next() * 2 - 1) * wander;
                        x[i] = (x0 + x1) / 2 - dy / l * push;
                        y[i] = (y0 + y1) / 2 + dx / l * push;
                    }
                pathY = y;
                return x;
            }

            // a bright core with a soft glow round it; the two pixels along each side of the cell stay clear
            void Line(double ax, double ay, double bx, double by, double half, int alpha)
            {
                double reach = half * 4.5, dx = bx - ax, dy = by - ay, square = dx * dx + dy * dy;
                int x0 = Math.Max(2, (int)(Math.Min(ax, bx) - reach)), x1 = Math.Min(size - 3, (int)(Math.Max(ax, bx) + reach) + 1);
                int y0 = Math.Max(2, (int)(Math.Min(ay, by) - reach)), y1 = Math.Min(size - 3, (int)(Math.Max(ay, by) + reach) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        double px = x + 0.5 - ax, py = y + 0.5 - ay;
                        double t = square > 0 ? Math.Max(0, Math.Min(1, (px * dx + py * dy) / square)) : 0;
                        double d = Math.Sqrt((px - t * dx) * (px - t * dx) + (py - t * dy) * (py - t * dy));
                        double fade = Math.Max(0, 1 - (d - half) / (reach - half));
                        int a = d <= Math.Max(half, 0.75) ? alpha : (int)(alpha * 0.36 * fade * fade);
                        int o = ((top + y) * width + left + x) * 4 + 3;
                        if (a > rgba[o]) rgba[o] = (byte)a;
                    }
            }
        }
    }
}
