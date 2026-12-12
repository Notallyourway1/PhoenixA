using System;

namespace PhoenixTex
{
    // Seeded 3D gradient noise and cellular noise. Everything is sampled on the unit sphere,
    // so maps wrap without seams or pinched poles.
    public static class Noise
    {
        static uint Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h ^= (uint)x * 374761393u;
                h = (h << 13) | (h >> 19);
                h ^= (uint)y * 668265263u;
                h = (h << 11) | (h >> 21);
                h ^= (uint)z * 2246822519u;
                h *= 3266489917u;
                h ^= h >> 16;
                h *= 2246822519u;
                h ^= h >> 13;
                return h;
            }
        }

        public static double Unit(int x, int y, int z, int seed)
        {
            return Hash(x, y, z, seed) / 4294967296.0;
        }

        static double Grad(uint h, double x, double y, double z)
        {
            // twelve edge directions of a cube
            switch (h % 12)
            {
                case 0: return x + y;
                case 1: return -x + y;
                case 2: return x - y;
                case 3: return -x - y;
                case 4: return x + z;
                case 5: return -x + z;
                case 6: return x - z;
                case 7: return -x - z;
                case 8: return y + z;
                case 9: return -y + z;
                case 10: return y - z;
                default: return -y - z;
            }
        }

        static double Fade(double t) { return t * t * t * (t * (t * 6 - 15) + 10); }
        static double Lerp(double a, double b, double t) { return a + (b - a) * t; }

        // Roughly -1..1
        public static double Gradient(double x, double y, double z, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            double fx = x - ix, fy = y - iy, fz = z - iz;
            double u = Fade(fx), v = Fade(fy), w = Fade(fz);
            double a = Lerp(Grad(Hash(ix, iy, iz, seed), fx, fy, fz), Grad(Hash(ix + 1, iy, iz, seed), fx - 1, fy, fz), u);
            double b = Lerp(Grad(Hash(ix, iy + 1, iz, seed), fx, fy - 1, fz), Grad(Hash(ix + 1, iy + 1, iz, seed), fx - 1, fy - 1, fz), u);
            double c = Lerp(Grad(Hash(ix, iy, iz + 1, seed), fx, fy, fz - 1), Grad(Hash(ix + 1, iy, iz + 1, seed), fx - 1, fy, fz - 1), u);
            double d = Lerp(Grad(Hash(ix, iy + 1, iz + 1, seed), fx, fy - 1, fz - 1), Grad(Hash(ix + 1, iy + 1, iz + 1, seed), fx - 1, fy - 1, fz - 1), u);
            return Lerp(Lerp(a, b, v), Lerp(c, d, v), w);
        }

        public static double Fbm(double x, double y, double z, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Gradient(x, y, z, seed + o * 31);
                norm += amp;
                amp *= 0.5;
                x *= 2.03; y *= 2.03; z *= 2.03;
            }
            return sum / norm;
        }

        // 0..1 with sharp crests
        public static double Ridged(double x, double y, double z, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0, previous = 1;
            for (int o = 0; o < octaves; o++)
            {
                double r = 1 - Math.Abs(Gradient(x, y, z, seed + o * 57));
                r *= r;
                sum += amp * r * previous;
                previous = r;
                norm += amp;
                amp *= 0.55;
                x *= 2.11; y *= 2.11; z *= 2.11;
            }
            return sum / norm;
        }

        // Distances to the nearest and second nearest jittered cell point; id identifies the nearest cell.
        public static void Cells(double x, double y, double z, int seed, out double f1, out double f2, out double id)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            f1 = f2 = 100;
            id = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                        double px = cx + Unit(cx, cy, cz, seed) - x;
                        double py = cy + Unit(cx, cy, cz, seed + 1) - y;
                        double pz = cz + Unit(cx, cy, cz, seed + 2) - z;
                        double d = Math.Sqrt(px * px + py * py + pz * pz);
                        if (d < f1) { f2 = f1; f1 = d; id = Unit(cx, cy, cz, seed + 3); }
                        else if (d < f2) f2 = d;
                    }
        }

        // One layer of impact craters. Returns the height change (-1 bowl .. +0.35 rim) and
        // how "inside a crater" the point is (0..1).
        public static double Craters(double x, double y, double z, double frequency, double chance, int seed, out double inside)
        {
            x *= frequency; y *= frequency; z *= frequency;
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            double change = 0;
            inside = 0;
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                        if (Unit(cx, cy, cz, seed) > chance) continue;
                        double px = cx + Unit(cx, cy, cz, seed + 1) - x;
                        double py = cy + Unit(cx, cy, cz, seed + 2) - y;
                        double pz = cz + Unit(cx, cy, cz, seed + 3) - z;
                        double radius = 0.18 + 0.52 * Math.Pow(Unit(cx, cy, cz, seed + 4), 2);
                        double d = Math.Sqrt(px * px + py * py + pz * pz) / radius;
                        if (d >= 1.5) continue;
                        double depth = radius / 0.7;
                        if (d < 1) { change += depth * (d * d * 1.35 - 1); inside = Math.Max(inside, 1 - d * d); }
                        else { double t = (1.5 - d) / 0.5; change += depth * 0.35 * t * t; }
                    }
            return Math.Max(-1.2, Math.Min(0.6, change));
        }

        // What one layer of craters leaves on the colour, at the same places and sizes as Craters, which shapes the
        // ground. floor: 1 in the middle of a bowl .. 0 at its edge. rim: a crest that wanders and breaks, so that no
        // crater reads as a ring drawn with compasses. rays: debris streaked outwards by the youngest few (streaks only).
        public static void CraterMarks(double x, double y, double z, double frequency, double chance, int seed, bool streaks,
                                       out double floor, out double rim, out double rays)
        {
            double sx = x * frequency, sy = y * frequency, sz = z * frequency;
            int ix = (int)Math.Floor(sx), iy = (int)Math.Floor(sy), iz = (int)Math.Floor(sz);
            int reach = streaks ? 2 : 1;
            floor = rim = rays = 0;
            for (int dx = -reach; dx <= reach; dx++)
                for (int dy = -reach; dy <= reach; dy++)
                    for (int dz = -reach; dz <= reach; dz++)
                    {
                        int cx = ix + dx, cy = iy + dy, cz = iz + dz;
                        if (Unit(cx, cy, cz, seed) > chance) continue;
                        double ax = cx + Unit(cx, cy, cz, seed + 1), ay = cy + Unit(cx, cy, cz, seed + 2), az = cz + Unit(cx, cy, cz, seed + 3);
                        double radius = 0.18 + 0.52 * Math.Pow(Unit(cx, cy, cz, seed + 4), 2);
                        double d = Math.Sqrt((ax - sx) * (ax - sx) + (ay - sy) * (ay - sy) + (az - sz) * (az - sz)) / radius;
                        if (d < 1.5)
                        {
                            double q = d + Gradient(sx * 5.3, sy * 5.3, sz * 5.3, seed + 7) * 0.2;
                            floor = Math.Max(floor, Math.Max(0, 1 - q * q));
                            double crest = Math.Max(0, 1 - Math.Abs(q - 1.02) / 0.28);
                            double broken = Math.Max(0, Math.Min(1, 0.55 + 1.5 * Gradient(sx * 9, sy * 9, sz * 9, seed + 8)));
                            rim = Math.Max(rim, crest * broken);
                        }
                        if (!streaks || Unit(cx, cy, cz, seed + 5) > 0.16) continue;

                        // streaks run along the ground, from the point of the surface under the crater's centre
                        double length = Math.Sqrt(ax * ax + ay * ay + az * az);
                        double off = Math.Abs(length - frequency);
                        if (off > 0.6 * radius || !(length > 0)) continue;
                        double wide = Math.Sqrt(radius * radius - off * off);
                        double gx = sx - ax * frequency / length, gy = sy - ay * frequency / length, gz = sz - az * frequency / length;
                        double ground = Math.Sqrt(gx * gx + gy * gy + gz * gz), out_ = ground / wide;
                        double end = Math.Min(3.2, 1.55 / wide);          // never past the cells that were searched
                        if (out_ < 1 || out_ >= end) continue;
                        // the bearing: the way out from the centre, flattened onto the ground
                        double lift = gx * x + gy * y + gz * z;
                        double tx = gx - x * lift, ty = gy - y * lift, tz = gz - z * lift;
                        double t = Math.Sqrt(tx * tx + ty * ty + tz * tz) + 1e-9;
                        double n = Gradient(tx / t * 4.5 + cx, ty / t * 4.5 + cy, tz / t * 4.5 + cz, seed + 9);
                        double streak = Math.Max(0, Math.Min(1, (n - 0.05) / 0.35));
                        double halo = Math.Max(0, 1 - (out_ - 1) / 0.5);
                        double fade = Math.Pow(1 - (out_ - 1) / (end - 1), 1.3);
                        rays = Math.Max(rays, Math.Min(1, (streak + 0.35 * halo) * fade));
                    }
        }
    }
}
