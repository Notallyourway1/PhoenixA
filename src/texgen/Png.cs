using System;
using System.IO;
using System.IO.Compression;

namespace PhoenixTex
{
    // Writes a plain 8-bit RGB PNG with the Paeth filter on every row. The picture library's own writer makes height maps
    // half as large again, and they are the bulk of the download.
    public static class Png
    {
        public static byte[] Rgb(byte[] rgba, int width, int height)
        {
            MemoryStream packed = new MemoryStream();
            packed.WriteByte(0x78);
            packed.WriteByte(0x9C);
            uint a = 1, b = 0;
            using (DeflateStream deflate = new DeflateStream(packed, CompressionLevel.Optimal, true))
            {
                int stride = width * 3;
                byte[] above = new byte[stride], row = new byte[stride], filtered = new byte[stride + 1];
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        row[x * 3] = rgba[(y * width + x) * 4];
                        row[x * 3 + 1] = rgba[(y * width + x) * 4 + 1];
                        row[x * 3 + 2] = rgba[(y * width + x) * 4 + 2];
                    }
                    filtered[0] = 4;
                    for (int i = 0; i < stride; i++)
                    {
                        int left = i >= 3 ? row[i - 3] : 0, up = above[i], corner = i >= 3 ? above[i - 3] : 0;
                        int p = left + up - corner, pl = Math.Abs(p - left), pu = Math.Abs(p - up), pc = Math.Abs(p - corner);
                        filtered[i + 1] = (byte)(row[i] - (pl <= pu && pl <= pc ? left : pu <= pc ? up : corner));
                    }
                    deflate.Write(filtered, 0, filtered.Length);
                    foreach (byte v in filtered) { a = (a + v) % 65521; b = (b + a) % 65521; }     // the zlib checksum
                    byte[] swap = above; above = row; row = swap;
                }
            }
            BigEndian(packed, b << 16 | a);

            MemoryStream file = new MemoryStream();
            file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, 0, 8);
            MemoryStream header = new MemoryStream();
            BigEndian(header, (uint)width);
            BigEndian(header, (uint)height);
            header.Write(new byte[] { 8, 2, 0, 0, 0 }, 0, 5);              // eight bits, colour without alpha
            Chunk(file, "IHDR", header.ToArray());
            Chunk(file, "IDAT", packed.ToArray());
            Chunk(file, "IEND", new byte[0]);
            return file.ToArray();
        }

        static void BigEndian(Stream to, uint v)
        {
            to.WriteByte((byte)(v >> 24)); to.WriteByte((byte)(v >> 16)); to.WriteByte((byte)(v >> 8)); to.WriteByte((byte)v);
        }

        static readonly uint[] Table = MakeTable();

        static uint[] MakeTable()
        {
            uint[] t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        static void Chunk(Stream to, string name, byte[] data)
        {
            BigEndian(to, (uint)data.Length);
            byte[] body = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) body[i] = (byte)name[i];
            Buffer.BlockCopy(data, 0, body, 4, data.Length);
            to.Write(body, 0, body.Length);
            uint crc = 0xffffffffu;
            foreach (byte v in body) crc = Table[(crc ^ v) & 255] ^ (crc >> 8);
            BigEndian(to, crc ^ 0xffffffffu);
        }
    }
}
