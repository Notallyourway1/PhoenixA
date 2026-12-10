using System;
using PhoenixTex;

public static class TextureTests
{
    public static void EquirectDirectionsAreUnitAndNorthIsUp()
    {
        double x, y, z;
        Maps.Direction(0, 0, 64, 32, out x, out y, out z);
        Check.Near(x * x + y * y + z * z, 1, 1e-9);
        Check.True(y > 0.99, "top row is the north pole");
        Maps.Direction(63, 31, 64, 32, out x, out y, out z);
        Check.True(y < -0.99, "bottom row is the south pole");
    }

    public static void FlatGroundMakesFlatNormalInKspLayout()
    {
        float[] h = new float[16 * 8];
        byte[] n = Maps.NormalMap(h, 16, 8, 5000, 500000, 1);
        // RGBA: x lives in alpha, y in green, red is full
        Check.True(n[0] == 255 && n[1] == 128 && n[2] == 128 && n[3] == 128,
                   "flat pixel, got " + n[0] + "," + n[1] + "," + n[2] + "," + n[3]);
    }

    public static void SlopeRisingEastTiltsNormalWest()
    {
        float[] h = new float[64 * 32];
        for (int j = 0; j < 32; j++)
            for (int i = 0; i < 64; i++) h[j * 64 + i] = i / 63f;
        byte[] n = Maps.NormalMap(h, 64, 32, 5000, 5000, 1);    // steep on a tiny world
        int o = (16 * 64 + 20) * 4;
        Check.True(n[o + 3] < 120, "alpha (x) below centre, got " + n[o + 3]);
        Check.Near(n[o + 1], 128, 2);
    }

    public static void EverySolidWorldIsSeamlessAndUsesItsHeightRange()
    {
        foreach (World w in Worlds.Solid())
        {
            const int W = 256, H = 128;
            double min = 1, max = 0, seam = 0, step = 0;
            for (int j = 4; j < H - 4; j += 3)
            {
                double first = Sample(w, 0, j, W, H).Height;
                double last = Sample(w, W - 1, j, W, H).Height;
                seam += Math.Abs(first - last);
                step += Math.Abs(first - Sample(w, 1, j, W, H).Height);
                for (int i = 0; i < W; i += 4)
                {
                    SurfacePoint s = Sample(w, i, j, W, H);
                    Check.True(s.Height >= 0 && s.Height <= 1, w.Name + " height in range");
                    Check.True(s.Biome >= 0 && s.Biome < w.Biomes.Length, w.Name + " biome index");
                    min = Math.Min(min, s.Height);
                    max = Math.Max(max, s.Height);
                }
            }
            Check.True(seam < 3 * step + 0.2, w.Name + " seam " + seam + " vs step " + step);
            Check.True(max - min > 0.2, w.Name + " has relief, got " + (max - min));
        }
    }

    public static void NidelleIsMostlyOceanAtItsSeaLevel()
    {
        World nest = Worlds.ByName("Nidelle");
        int wet = 0, total = 0;
        double x, y, z;
        for (int j = 0; j < 64; j++)
        {
            for (int i = 0; i < 128; i++)
            {
                Maps.Direction(i, j, 128, 64, out x, out y, out z);
                if (Math.Abs(y) > 0.8) continue;          // caps are ice
                total++;
                if (nest.Sample(x, y, z).Height < Worlds.NidelleSeaLevel) wet++;
            }
        }
        double share = (double)wet / total;
        Check.True(share > 0.5 && share < 0.8, "ocean share " + share);
    }

    public static void GasGiantIsSeamlessAndBanded()
    {
        byte r1, g1, b1, r2, g2, b2;
        double seam = 0, step = 0, bands = 0;
        double x, y, z;
        int previous = -1;
        for (int j = 8; j < 120; j++)
        {
            Maps.Direction(0, j, 256, 128, out x, out y, out z);
            Worlds.GasGiant(x, y, z, out r1, out g1, out b1);
            if (previous >= 0) bands += Math.Abs(r1 + g1 - previous);
            previous = r1 + g1;
            Maps.Direction(255, j, 256, 128, out x, out y, out z);
            Worlds.GasGiant(x, y, z, out r2, out g2, out b2);
            seam += Math.Abs(r1 - r2);
            Maps.Direction(127, j, 256, 128, out x, out y, out z);
            Worlds.GasGiant(x, y, z, out r1, out g1, out b1);
            Maps.Direction(128, j, 256, 128, out x, out y, out z);
            Worlds.GasGiant(x, y, z, out r2, out g2, out b2);
            step += Math.Abs(r1 - r2);
        }
        Check.True(seam < 1.5 * step + 4 * 112, "seam " + seam / 112 + " vs step " + step / 112);
        Check.True(bands / 112 > 3, "banding " + bands / 112);
    }

    public static void DiskStripWrapsFadesAndIsHottestInside()
    {
        const int W = 256, H = 128;
        byte[] d = Maps.DiskStrip(W, H);      // row 0 = top = outer edge
        double wrap = 0, inner = 0, outer = 0, topAlpha = 0;
        for (int j = 0; j < H; j++) wrap += Math.Abs(d[(j * W) * 4] - d[(j * W + W - 1) * 4]);
        for (int i = 0; i < W; i++)
        {
            inner += Luma(d, (H - 8) * W + i);
            outer += Luma(d, 8 * W + i);
            topAlpha += d[i * 4 + 3];
        }
        Check.True(wrap / H < 12, "sides match, " + wrap / H);
        Check.True(inner > 2 * outer, "inner brighter");
        Check.True(topAlpha / W < 5, "outer edge fades out");
    }

    public static void DiskStripHasFineStreaksAndAHotThinRim()
    {
        const int W = 512, H = 256;
        byte[] d = Maps.DiskStrip(W, H);
        int row = H - 1 - (int)(0.30 * H);                       // 30 percent of the way out
        double mean = 0, sq = 0;
        for (int i = 0; i < W; i++) { double l = Luma(d, row * W + i); mean += l; sq += l * l; }
        mean /= W;
        double deviation = Math.Sqrt(Math.Max(0, sq / W - mean * mean));
        Check.True(deviation / mean > 0.25, "streaky, got " + deviation / mean);
        double rim = 0, above = 0;
        for (int i = 0; i < W; i++) { rim += Luma(d, (H - 4) * W + i); above += Luma(d, (H - 4 - (int)(0.18 * H)) * W + i); }
        Check.True(rim > 1.25 * above, "bright rim at the inner edge: " + rim / W + " vs " + above / W);
    }

    // Singularity wraps the disk strip the same way the game wraps a corona: a lookup at the outer or inner edge mixes the
    // top row with the bottom row. If the edge rows carry colour (even with no alpha), a reader that ignores alpha
    // draws a bright or red ring at the disk's edge. Both edge rows are black.
    public static void DiskStripEdgeRowsAreBlackSoNoRimShowsWhereItWraps()
    {
        const int W = 64, H = 512;                       // the real strip is 512 rows high
        byte[] d = Maps.DiskStrip(W, H);
        double top = 0, bottom = 0, seam = 0;
        for (int i = 0; i < W; i++)
        {
            for (int c = 0; c < 3; c++)
            {
                top = Math.Max(top, d[i * 4 + c]);
                bottom = Math.Max(bottom, d[((H - 1) * W + i) * 4 + c]);
                seam = Math.Max(seam, (d[i * 4 + c] + d[((H - 1) * W + i) * 4 + c]) / 2.0);
            }
        }
        Check.True(top < 16, "outer edge row is black, brightest channel " + top);
        Check.True(bottom < 40, "inner edge row is nearly black, brightest channel " + bottom);
        Check.True(seam < 24, "a wrapped lookup at the edge is nearly black, " + seam);
    }

    static double Luma(byte[] d, int pixel)
    {
        int o = pixel * 4;
        return (d[o] + d[o + 1] + d[o + 2]) * d[o + 3] / 255.0;
    }

    static SurfacePoint Sample(World w, int i, int j, int width, int height)
    {
        double x, y, z;
        Maps.Direction(i, j, width, height, out x, out y, out z);
        return w.Sample(x, y, z);
    }
}
