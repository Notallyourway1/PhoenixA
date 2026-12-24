using System;
using System.IO;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // Writes block-compressed DDS files with a full mip chain. Rows go into the file in the order given: KSP reads a
    // DDS bottom row first, so a picture that has its north or top in row 0 has to be passed through Flipped.
    //   Dxt1  opaque colour, half a byte a pixel
    //   Dxt5  colour with alpha (gloss, cloud cover) and normal maps (x in alpha, y in green)
    //   Bc4   one channel at half a byte a pixel (cloud coverage and type, which are read from red)
    //   Bc5   two channels, each as fine as that one (which way clouds slope, in red and green)
    public static class Dds
    {
        public enum Format { Dxt1, Dxt5, Bc4, Bc5 }

        public static byte[] Dxt5(byte[] rgba, int width, int height)
        {
            return Encode(rgba, width, height, Format.Dxt5);
        }

        public static byte[] Flipped(byte[] rgba, int width, int height)
        {
            byte[] result = new byte[rgba.Length];
            for (int j = 0; j < height; j++) Buffer.BlockCopy(rgba, j * width * 4, result, (height - 1 - j) * width * 4, width * 4);
            return result;
        }

        public static int BlockBytes(Format format)
        {
            return format == Format.Dxt5 || format == Format.Bc5 ? 16 : 8;
        }

        public static byte[] Encode(byte[] rgba, int width, int height, Format format)
        {
            return Encode(new[] { rgba }, width, height, format);
        }

        // Six square pictures as the sides of a cube: +x, -x, +y, -y, +z, -z, each with all its smaller copies.
        public static byte[] Cube(byte[][] sides, int size)
        {
            if (sides.Length != 6) throw new ArgumentException("a cube has six sides");
            return Encode(sides, size, size, Format.Dxt1);
        }

        static byte[] Encode(byte[][] pictures, int width, int height, Format format)
        {
            int levels = 1;
            for (int s = Math.Max(width, height); s > 1; s /= 2) levels++;

            MemoryStream file = new MemoryStream();
            BinaryWriter w = new BinaryWriter(file);
            w.Write(new byte[] { (byte)'D', (byte)'D', (byte)'S', (byte)' ' });
            w.Write(124);
            w.Write(0x1 | 0x2 | 0x4 | 0x1000 | 0x20000 | 0x80000);   // caps, height, width, pixel format, mips, linear size
            w.Write(height);
            w.Write(width);
            w.Write(((width + 3) / 4) * ((height + 3) / 4) * BlockBytes(format));
            w.Write(0);
            w.Write(levels);
            for (int i = 0; i < 11; i++) w.Write(0);
            w.Write(32);                                            // pixel format
            w.Write(0x4);                                           // four-character code follows
            string code = format == Format.Dxt1 ? "DXT1" : format == Format.Dxt5 ? "DXT5" : format == Format.Bc5 ? "BC5U" : "BC4U";
            foreach (char c in code) w.Write((byte)c);
            for (int i = 0; i < 5; i++) w.Write(0);
            w.Write(0x1000 | 0x8 | 0x400000);                       // texture, complex, mipmap
            w.Write(pictures.Length == 6 ? 0xFE00 : 0);              // a cube, and all six of its sides
            for (int i = 0; i < 3; i++) w.Write(0);

            foreach (byte[] rgba in pictures)
            {
                byte[] level = rgba;
                int lw = width, lh = height;
                for (int l = 0; l < levels; l++)
                {
                    w.Write(Blocks(level, lw, lh, format));
                    if (l == levels - 1) break;
                    int nw = Math.Max(1, lw / 2), nh = Math.Max(1, lh / 2);
                    level = Halve(level, lw, lh, nw, nh);
                    lw = nw;
                    lh = nh;
                }
            }
            w.Flush();
            return file.ToArray();
        }

        static byte[] Halve(byte[] source, int w, int h, int nw, int nh)
        {
            byte[] result = new byte[nw * nh * 4];
            for (int y = 0; y < nh; y++)
                for (int x = 0; x < nw; x++)
                {
                    int x0 = Math.Min(w - 1, x * 2), x1 = Math.Min(w - 1, x * 2 + 1);
                    int y0 = Math.Min(h - 1, y * 2), y1 = Math.Min(h - 1, y * 2 + 1);
                    for (int c = 0; c < 4; c++)
                        result[(y * nw + x) * 4 + c] = (byte)((source[(y0 * w + x0) * 4 + c] + source[(y0 * w + x1) * 4 + c]
                                                             + source[(y1 * w + x0) * 4 + c] + source[(y1 * w + x1) * 4 + c] + 2) / 4);
                }
            return result;
        }

        static byte[] Blocks(byte[] rgba, int width, int height, Format format)
        {
            int across = (width + 3) / 4, down = (height + 3) / 4, size = BlockBytes(format);
            byte[] result = new byte[across * down * size];
            Parallel.For(0, down, delegate(int row)
            {
                byte[] texels = new byte[64];
                for (int column = 0; column < across; column++)
                {
                    for (int t = 0; t < 16; t++)
                    {
                        int x = Math.Min(width - 1, column * 4 + t % 4), y = Math.Min(height - 1, row * 4 + t / 4);
                        Buffer.BlockCopy(rgba, (y * width + x) * 4, texels, t * 4, 4);
                    }
                    int o = (row * across + column) * size;
                    if (format == Format.Bc4) Ramp(result, o, texels, 0);
                    else if (format == Format.Bc5) { Ramp(result, o, texels, 0); Ramp(result, o + 8, texels, 1); }
                    else if (format == Format.Dxt1) Colour(result, o, texels);
                    else { Ramp(result, o, texels, 3); Colour(result, o + 8, texels); }
                }
            });
            return result;
        }

        // one channel as two ends and sixteen three-bit steps between them (DXT5 alpha, and the whole of a BC4 block)
        static void Ramp(byte[] file, int o, byte[] t, int channel)
        {
            int high = 0, low = 255;
            for (int i = 0; i < 16; i++) { int a = t[i * 4 + channel]; if (a > high) high = a; if (a < low) low = a; }
            file[o] = (byte)high;
            file[o + 1] = (byte)low;
            ulong bits = 0;
            if (high > low)
                for (int i = 0; i < 16; i++)
                {
                    // eight steps from high to low: index 0 is high, 1 is low, 2..7 lie between
                    int step = (int)Math.Round((high - t[i * 4 + channel]) * 7.0 / (high - low));
                    ulong index = step <= 0 ? 0UL : step >= 7 ? 1UL : (ulong)(step + 1);
                    bits |= index << (3 * i);
                }
            for (int i = 0; i < 6; i++) file[o + 2 + i] = (byte)(bits >> (8 * i));
        }

        // A colour block: two 5:6:5 ends and a choice of four colours on the line between them for each pixel. The ends
        // start at the extremes along the block's longest axis and are then solved for by least squares from the
        // choices made, which keeps smooth gradients (gas giants, hazes) from breaking into steps.
        static void Colour(byte[] file, int o, byte[] t)
        {
            double mr = 0, mg = 0, mb = 0;
            for (int i = 0; i < 16; i++) { mr += t[i * 4]; mg += t[i * 4 + 1]; mb += t[i * 4 + 2]; }
            mr /= 16; mg /= 16; mb /= 16;
            double rr = 0, rg = 0, rb = 0, gg = 0, gb = 0, bb = 0;
            for (int i = 0; i < 16; i++)
            {
                double r = t[i * 4] - mr, g = t[i * 4 + 1] - mg, b = t[i * 4 + 2] - mb;
                rr += r * r; rg += r * g; rb += r * b; gg += g * g; gb += g * b; bb += b * b;
            }
            // power iteration, started on the channel that varies most
            double ax = rr >= gg && rr >= bb ? 1 : 0, ay = ax == 0 && gg >= bb ? 1 : 0, az = ax == 0 && ay == 0 ? 1 : 0;
            for (int n = 0; n < 8; n++)
            {
                double x = rr * ax + rg * ay + rb * az, y = rg * ax + gg * ay + gb * az, z = rb * ax + gb * ay + bb * az;
                double length = Math.Sqrt(x * x + y * y + z * z);
                if (length < 1e-9) break;
                ax = x / length; ay = y / length; az = z / length;
            }
            double lowest = double.MaxValue, highest = double.MinValue;
            for (int i = 0; i < 16; i++)
            {
                double d = (t[i * 4] - mr) * ax + (t[i * 4 + 1] - mg) * ay + (t[i * 4 + 2] - mb) * az;
                if (d < lowest) lowest = d;
                if (d > highest) highest = d;
            }

            int best0 = Pack(mr + highest * ax, mg + highest * ay, mb + highest * az);
            int best1 = Pack(mr + lowest * ax, mg + lowest * ay, mb + lowest * az);
            uint bestPick;
            int bestError = Choose(t, best0, best1, out bestPick);

            for (int round = 0; round < 3 && bestError > 0; round++)
            {
                int c0, c1;
                if (!Solve(t, bestPick, out c0, out c1)) break;
                uint pick;
                int error = Choose(t, c0, c1, out pick);
                if (error >= bestError) break;
                bestError = error; best0 = c0; best1 = c1; bestPick = pick;
            }

            // a block that is one flat colour: the one-third points reach shades that 5:6:5 itself cannot
            if (bestError > 0 && highest - lowest < 4)
            {
                int c0, c1;
                Flat((int)Math.Round(mr), (int)Math.Round(mg), (int)Math.Round(mb), out c0, out c1);
                uint pick;
                int error = Choose(t, c0, c1, out pick);
                if (error < bestError) { bestError = error; best0 = c0; best1 = c1; bestPick = pick; }
            }

            // DXT1 reads "first end not above the second" as a different, three-colour block: keep the first higher
            if (best0 < best1)
            {
                int swap = best0; best0 = best1; best1 = swap;
                bestPick ^= 0x55555555;                              // 0<->1 and 2<->3
            }
            else if (best0 == best1) bestPick = 0;

            file[o] = (byte)best0; file[o + 1] = (byte)(best0 >> 8);
            file[o + 2] = (byte)best1; file[o + 3] = (byte)(best1 >> 8);
            for (int i = 0; i < 4; i++) file[o + 4 + i] = (byte)(bestPick >> (8 * i));
        }

        // the nearest of the four colours for every pixel, and the squared error that leaves
        static int Choose(byte[] t, int c0, int c1, out uint pick)
        {
            int r0 = Wide5(c0 >> 11), g0 = Wide6((c0 >> 5) & 63), b0 = Wide5(c0 & 31);
            int r1 = Wide5(c1 >> 11), g1 = Wide6((c1 >> 5) & 63), b1 = Wide5(c1 & 31);
            int r2 = (2 * r0 + r1) / 3, g2 = (2 * g0 + g1) / 3, b2 = (2 * b0 + b1) / 3;
            int r3 = (r0 + 2 * r1) / 3, g3 = (g0 + 2 * g1) / 3, b3 = (b0 + 2 * b1) / 3;
            pick = 0;
            int total = 0;
            for (int i = 0; i < 16; i++)
            {
                int r = t[i * 4], g = t[i * 4 + 1], b = t[i * 4 + 2];
                int best = Square(r - r0, g - g0, b - b0), index = 0;
                int d = Square(r - r1, g - g1, b - b1); if (d < best) { best = d; index = 1; }
                d = Square(r - r2, g - g2, b - b2); if (d < best) { best = d; index = 2; }
                d = Square(r - r3, g - g3, b - b3); if (d < best) { best = d; index = 3; }
                pick |= (uint)index << (2 * i);
                total += best;
            }
            return total;
        }

        // the two ends that fit these choices best, by least squares
        static bool Solve(byte[] t, uint pick, out int c0, out int c1)
        {
            double aa = 0, ab = 0, bb = 0, ar = 0, ag = 0, au = 0, br = 0, bg = 0, bu = 0;
            for (int i = 0; i < 16; i++)
            {
                int index = (int)((pick >> (2 * i)) & 3);
                double a = index == 0 ? 1 : index == 1 ? 0 : index == 2 ? 2.0 / 3 : 1.0 / 3, b = 1 - a;
                aa += a * a; ab += a * b; bb += b * b;
                ar += a * t[i * 4]; ag += a * t[i * 4 + 1]; au += a * t[i * 4 + 2];
                br += b * t[i * 4]; bg += b * t[i * 4 + 1]; bu += b * t[i * 4 + 2];
            }
            double det = aa * bb - ab * ab;
            c0 = c1 = 0;
            if (det < 1e-6) return false;
            c0 = Pack((ar * bb - br * ab) / det, (ag * bb - bg * ab) / det, (au * bb - bu * ab) / det);
            c1 = Pack((br * aa - ar * ab) / det, (bg * aa - ag * ab) / det, (bu * aa - au * ab) / det);
            return true;
        }

        static void Flat(int r, int g, int b, out int c0, out int c1)
        {
            int r0, r1, g0, g1, b0, b1;
            Pair(r, 31, out r0, out r1);
            Pair(g, 63, out g0, out g1);
            Pair(b, 31, out b0, out b1);
            c0 = (r0 << 11) | (g0 << 5) | b0;
            c1 = (r1 << 11) | (g1 << 5) | b1;
        }

        // the two five- or six-bit ends whose two-thirds point lands closest to a value, preferring ends close together
        static void Pair(int value, int top, out int first, out int second)
        {
            first = second = 0;
            int best = int.MaxValue;
            int near = value * top / 255;
            for (int a = Math.Max(0, near - 4); a <= Math.Min(top, near + 4); a++)
                for (int b = Math.Max(0, near - 4); b <= Math.Min(top, near + 4); b++)
                {
                    int wa = top == 31 ? Wide5(a) : Wide6(a), wb = top == 31 ? Wide5(b) : Wide6(b);
                    int score = Math.Abs((2 * wa + wb) / 3 - value) * 100 + Math.Abs(wa - wb);
                    if (score < best) { best = score; first = a; second = b; }
                }
        }

        static int Square(int r, int g, int b)
        {
            return r * r + g * g + b * b;
        }

        static int Wide5(int v) { return (v << 3) | (v >> 2); }

        static int Wide6(int v) { return (v << 2) | (v >> 4); }

        static int Pack(double r, double g, double b)
        {
            int x = (int)Math.Max(0, Math.Min(31, Math.Round(r * 31 / 255)));
            int y = (int)Math.Max(0, Math.Min(63, Math.Round(g * 63 / 255)));
            int z = (int)Math.Max(0, Math.Min(31, Math.Round(b * 31 / 255)));
            return (x << 11) | (y << 5) | z;
        }
    }
}
