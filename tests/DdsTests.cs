using System;
using System.Collections.Generic;
using System.IO;
using PhoenixTex;

// The compressed planet and cloud textures: the right format, whole, the right way up, and close to what was drawn.
public static class DdsTests
{
    static string Folder
    {
        get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData"); }
    }

    // what each kind of map is packed as
    static string Wanted(string name)
    {
        if (name.EndsWith("_Coverage") || name.EndsWith("_Type") || name.EndsWith("_High")) return "BC4U";
        if (name.EndsWith("_Relief")) return "BC5U";
        if (name.EndsWith("_Normal") || name.EndsWith("_Orbit") || name == "LightningBolts" || name == "Wisps") return "DXT5";
        return name.EndsWith("_Color") || name.EndsWith("_Glow") ? "DXT1" : null;
    }

    public static void EveryCompressedMapIsWholeAndInTheRightFormat()
    {
        List<string> files = new List<string>(Directory.GetFiles(Folder, "*.dds"));
        files.AddRange(Directory.GetFiles(Path.Combine(Folder, "Clouds"), "*.dds"));
        Check.True(files.Count > 55, "colour, normal and cloud maps are compressed, got " + files.Count);
        foreach (string path in files)
        {
            string name = Path.GetFileNameWithoutExtension(path);
            byte[] f = File.ReadAllBytes(path);
            int height = BitConverter.ToInt32(f, 12), width = BitConverter.ToInt32(f, 16), levels = BitConverter.ToInt32(f, 28);
            string code = System.Text.Encoding.ASCII.GetString(f, 84, 4);
            Check.True(code == Wanted(name), name + " is " + code + ", wanted " + Wanted(name));
            Check.True(width % 4 == 0 && height % 4 == 0, name + " fits whole blocks");
            long length = 128;
            for (int l = 0, w = width, h = height; l < levels; l++, w = Math.Max(1, w / 2), h = Math.Max(1, h / 2))
                length += (long)((w + 3) / 4) * ((h + 3) / 4) * (code == "DXT5" || code == "BC5U" ? 16 : 8);
            Check.True((1 << (levels - 1)) == Math.Max(width, height), name + " has mips down to one pixel");
            Check.True(f.Length == length, name + " length " + f.Length + ", header says " + length);
            Check.True(!File.Exists(Path.ChangeExtension(path, ".png")), name + " has no left-over PNG beside it");
        }
    }

    public static void CompressedPlanetMapsAreStoredBottomRowFirst()
    {
        int seen = 0;
        foreach (World world in Worlds.Solid())
        {
            byte[] f = File.ReadAllBytes(Path.Combine(Folder, world.Name + "_Color.dds"));
            // a row of blocks a quarter of the way into the file: a quarter up from the south, if the way up is right
            int blockRow = world.Height / 16, across = world.Width / 4;
            double upright = 0, flipped = 0;
            for (int bx = 0; bx < across; bx++)
            {
                byte[] texels = Colours(f, 128 + (blockRow * across + bx) * 8);
                for (int t = 0; t < 16; t++)
                {
                    int i = bx * 4 + t % 4, up = blockRow * 4 + t / 4;
                    upright += Difference(world, i, world.Height - 1 - up, texels, t);
                    flipped += Difference(world, i, up, texels, t);
                }
            }
            double mean = upright / (across * 16 * 3);
            // the picture also carries the ground's shading and what runs in its valleys (Relief), so it is not the paint alone
            Check.True(mean < 20, world.Name + " colour map is " + mean.ToString("F1") + " levels from its world");
            Check.True(upright < flipped, world.Name + " colour map is upside down");
            seen++;
        }
        Check.True(seen > 15, "worlds checked " + seen);
    }

    static double Difference(World world, int i, int j, byte[] texels, int t)
    {
        Maps.Paint paint = delegate(double x, double y, double z, out byte pr, out byte pg, out byte pb)
        {
            SurfacePoint s = world.Sample(x, y, z);
            pr = s.R; pg = s.G; pb = s.B;
        };
        byte r, g, b;
        Maps.Colour(paint, i, j, world.Width, world.Height, out r, out g, out b);
        return Math.Abs(r - texels[t * 3]) + Math.Abs(g - texels[t * 3 + 1]) + Math.Abs(b - texels[t * 3 + 2]);
    }

    public static void ColourBlocksNeverFallIntoDxt1sThreeColourForm()
    {
        // noise, gradients and flat blocks: any block with its first end below its second would show black holes
        const int size = 64;
        byte[] source = new byte[size * size * 4];
        Random random = new Random(7);
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                int o = (j * size + i) * 4, band = j / 16;
                for (int c = 0; c < 3; c++)
                    source[o + c] = (byte)(band == 0 ? random.Next(256) : band == 1 ? i * 4 - c * 20 & 255 : band == 2 ? 97 + c : (i / 4) * 16 + c);
                source[o + 3] = 255;
            }
        byte[] file = Dds.Encode(source, size, size, Dds.Format.Dxt1);
        for (int o = 128; o < file.Length; o += 8)
        {
            int c0 = file[o] | file[o + 1] << 8, c1 = file[o + 2] | file[o + 3] << 8;
            Check.True(c0 > c1 || (c0 == c1 && BitConverter.ToUInt32(file, o + 4) == 0), "block at byte " + o);
        }
        // the flat band comes back within a level or two
        byte[] flat = Colours(file, 128 + (32 / 4) * (size / 4) * 8);
        for (int c = 0; c < 3; c++) Check.Near(flat[c], 97 + c, 2);
    }

    public static void OneChannelBlocksStayWithinAFourteenthOfTheirRange()
    {
        const int size = 32;
        byte[] source = new byte[size * size * 4];
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++) source[(j * size + i) * 4] = (byte)((i * 7 + j * 13) % 256);
        byte[] file = Dds.Encode(source, size, size, Dds.Format.Bc4);
        for (int by = 0; by < size / 4; by++)
            for (int bx = 0; bx < size / 4; bx++)
            {
                int o = 128 + (by * (size / 4) + bx) * 8, high = file[o], low = file[o + 1];
                ulong bits = 0;
                for (int k = 0; k < 6; k++) bits |= (ulong)file[o + 2 + k] << (8 * k);
                for (int t = 0; t < 16; t++)
                {
                    int index = (int)((bits >> (3 * t)) & 7);
                    int value = index == 0 ? high : index == 1 ? low : ((8 - index) * high + (index - 1) * low) / 7;
                    int wanted = source[((by * 4 + t / 4) * size + bx * 4 + t % 4) * 4];
                    Check.True(Math.Abs(value - wanted) <= (high - low) / 14 + 2, "pixel " + t + " of block " + bx + "," + by);
                }
            }
    }

    // sixteen RGB values of the colour block at o
    static byte[] Colours(byte[] f, int o)
    {
        int c0 = f[o] | f[o + 1] << 8, c1 = f[o + 2] | f[o + 3] << 8;
        uint pick = BitConverter.ToUInt32(f, o + 4);
        int[] a = { (c0 >> 11) * 255 / 31, ((c0 >> 5) & 63) * 255 / 63, (c0 & 31) * 255 / 31 };
        int[] b = { (c1 >> 11) * 255 / 31, ((c1 >> 5) & 63) * 255 / 63, (c1 & 31) * 255 / 31 };
        byte[] result = new byte[48];
        for (int t = 0; t < 16; t++)
        {
            int index = (int)((pick >> (2 * t)) & 3);
            int wa = index == 0 ? 3 : index == 1 ? 0 : index == 2 ? 2 : 1;
            for (int c = 0; c < 3; c++) result[t * 3 + c] = (byte)((a[c] * wa + b[c] * (3 - wa)) / 3);
        }
        return result;
    }
}
