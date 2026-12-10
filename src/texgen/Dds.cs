using System;
using System.IO;

namespace PhoenixTex
{
    // Writes DXT5 (BC3) DDS files with a full mip chain, which is what Parallax's terrain textures are shipped as.
    public static class Dds
    {
        public static byte[] Dxt5(byte[] rgba, int width, int height)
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
            w.Write(((width + 3) / 4) * ((height + 3) / 4) * 16);
            w.Write(0);
            w.Write(levels);
            for (int i = 0; i < 11; i++) w.Write(0);
            w.Write(32);                                            // pixel format
            w.Write(0x4);                                           // four-character code follows
            w.Write(new byte[] { (byte)'D', (byte)'X', (byte)'T', (byte)'5' });
            for (int i = 0; i < 5; i++) w.Write(0);
            w.Write(0x1000 | 0x8 | 0x400000);                       // texture, complex, mipmap
            for (int i = 0; i < 4; i++) w.Write(0);

            byte[] level = rgba;
            int lw = width, lh = height;
            for (int l = 0; l < levels; l++)
            {
                Blocks(w, level, lw, lh);
                if (l == levels - 1) break;
                int nw = Math.Max(1, lw / 2), nh = Math.Max(1, lh / 2);
                level = Halve(level, lw, lh, nw, nh);
                lw = nw;
                lh = nh;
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

        static void Blocks(BinaryWriter w, byte[] rgba, int width, int height)
        {
            byte[] texels = new byte[64];
            for (int by = 0; by < height; by += 4)
                for (int bx = 0; bx < width; bx += 4)
                {
                    for (int t = 0; t < 16; t++)
                    {
                        int x = Math.Min(width - 1, bx + t % 4), y = Math.Min(height - 1, by + t / 4);
                        Buffer.BlockCopy(rgba, (y * width + x) * 4, texels, t * 4, 4);
                    }
                    Alpha(w, texels);
                    Colour(w, texels);
                }
        }

        static void Alpha(BinaryWriter w, byte[] t)
        {
            int high = 0, low = 255;
            for (int i = 0; i < 16; i++) { int a = t[i * 4 + 3]; if (a > high) high = a; if (a < low) low = a; }
            w.Write((byte)high);
            w.Write((byte)low);
            ulong bits = 0;
            if (high > low)
                for (int i = 0; i < 16; i++)
                {
                    // eight steps from high to low: index 0 is high, 1 is low, 2..7 lie between
                    int step = (int)Math.Round((high - t[i * 4 + 3]) * 7.0 / (high - low));
                    ulong index = step <= 0 ? 0UL : step >= 7 ? 1UL : (ulong)(step + 1);
                    bits |= index << (3 * i);
                }
            for (int i = 0; i < 6; i++) w.Write((byte)(bits >> (8 * i)));
        }

        // the two ends are the block's darkest and brightest colours along its longest axis
        static void Colour(BinaryWriter w, byte[] t)
        {
            int[] min = { 255, 255, 255 }, max = { 0, 0, 0 };
            for (int i = 0; i < 16; i++)
                for (int c = 0; c < 3; c++) { int v = t[i * 4 + c]; if (v < min[c]) min[c] = v; if (v > max[c]) max[c] = v; }
            double ax = max[0] - min[0], ay = max[1] - min[1], az = max[2] - min[2];
            // a channel that falls while the widest one rises flips its sign on the axis
            int widest = ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
            double[] axis = { ax, ay, az };
            for (int c = 0; c < 3; c++)
            {
                if (c == widest) continue;
                double together = 0;
                for (int i = 0; i < 16; i++)
                    together += (t[i * 4 + c] - (min[c] + max[c]) / 2.0) * (t[i * 4 + widest] - (min[widest] + max[widest]) / 2.0);
                if (together < 0) axis[c] = -axis[c];
            }
            int first = 0, last = 0;
            double lowest = double.MaxValue, highest = double.MinValue;
            for (int i = 0; i < 16; i++)
            {
                double d = t[i * 4] * axis[0] + t[i * 4 + 1] * axis[1] + t[i * 4 + 2] * axis[2];
                if (d < lowest) { lowest = d; first = i; }
                if (d > highest) { highest = d; last = i; }
            }
            int c0 = Pack(t, last), c1 = Pack(t, first);
            w.Write((ushort)c0);
            w.Write((ushort)c1);

            int[][] palette = new int[4][];
            palette[0] = Unpack(c0);
            palette[1] = Unpack(c1);
            palette[2] = new int[3];
            palette[3] = new int[3];
            for (int c = 0; c < 3; c++)
            {
                palette[2][c] = (2 * palette[0][c] + palette[1][c]) / 3;
                palette[3][c] = (palette[0][c] + 2 * palette[1][c]) / 3;
            }
            uint pick = 0;
            for (int i = 0; i < 16; i++)
            {
                int best = 0, bestDistance = int.MaxValue;
                for (int p = 0; p < 4; p++)
                {
                    int dr = t[i * 4] - palette[p][0], dg = t[i * 4 + 1] - palette[p][1], db = t[i * 4 + 2] - palette[p][2];
                    int d = dr * dr + dg * dg + db * db;
                    if (d < bestDistance) { bestDistance = d; best = p; }
                }
                pick |= (uint)best << (2 * i);
            }
            w.Write(pick);
        }

        static int Pack(byte[] t, int i)
        {
            int r = (t[i * 4] * 31 + 127) / 255, g = (t[i * 4 + 1] * 63 + 127) / 255, b = (t[i * 4 + 2] * 31 + 127) / 255;
            return (r << 11) | (g << 5) | b;
        }

        static int[] Unpack(int c)
        {
            return new int[] { (c >> 11) * 255 / 31, ((c >> 5) & 63) * 255 / 63, (c & 31) * 255 / 31 };
        }
    }
}
