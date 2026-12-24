using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using PhoenixTex;

// The pass that carves valleys, crags and craters into the baked maps, the file it writes, and the smoothness of the
// cloud maps that lie over them.
public static class ReliefTests
{
    const int W = 512, H = 256;

    static void Sample(World world, out float[] heights, out int[] biomes)
    {
        heights = new float[W * H];
        biomes = new int[W * H];
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                double x, y, z;
                Maps.Direction(i, j, W, H, out x, out y, out z);
                SurfacePoint s = world.Sample(x, y, z);
                heights[j * W + i] = (float)s.Height;
                biomes[j * W + i] = s.Biome;
            }
    }

    static bool Liquid(string biome)
    {
        return biome == "Ocean" || biome == "Lava Sea" || biome == "Lava Lakes" || biome == "Tar Pools";
    }

    public static void ReliefLeavesLiquidAloneAndCutsNoBankBelowIt()
    {
        foreach (string name in new[] { "Isarqe", "Veshtal", "Brisael" })
        {
            World world = Worlds.ByName(name);
            float[] heights;
            int[] biomes;
            Sample(world, out heights, out biomes);
            float[] made = Relief.Shape(world, Relief.Of(name), heights, biomes, W, H).Heights;
            int liquid = 0, moved = 0, perched = 0, changed = 0;
            for (int j = 1; j < H - 1; j++)
                for (int i = 0; i < W; i++)
                {
                    int k = j * W + i;
                    Check.True(made[k] >= 0 && made[k] <= 1, name + " height in range");
                    if (Math.Abs(made[k] - heights[k]) > 0.002) changed++;
                    if (Liquid(world.Biomes[biomes[k]].Name))
                    {
                        liquid++;
                        if (made[k] != heights[k]) moved++;
                        continue;
                    }
                    // a bank that stood above the liquid beside it still does
                    foreach (int n in new[] { j * W + (i + 1) % W, j * W + (i + W - 1) % W, k + W, k - W })
                        if (Liquid(world.Biomes[biomes[n]].Name) && heights[k] >= heights[n] && made[k] < made[n] - 0.0005) { perched++; break; }
                }
            Check.True(liquid > 100, name + " has liquid to test, " + liquid);
            Check.True(moved == 0, name + ": " + moved + " places of liquid moved");
            Check.True(perched == 0, name + ": " + perched + " banks now lie below the liquid beside them");
            Check.True(changed > W * H / 20, name + " was shaped, " + changed);
        }
    }

    public static void ReliefIsTheSameEveryTime()
    {
        World world = Worlds.ByName("Marwake");
        float[] heights;
        int[] biomes;
        Sample(world, out heights, out biomes);
        float[] a = Relief.Shape(world, Relief.Of("Marwake"), heights, biomes, W, H).Heights;
        float[] b = Relief.Shape(world, Relief.Of("Marwake"), heights, biomes, W, H).Heights;
        for (int k = 0; k < a.Length; k++) Check.True(a[k] == b[k], "the same ground at " + k);
    }

    // the deep floor beside a coast must not make the coast count as a height
    public static void CoastsGetNoPaleFringe()
    {
        World world = Worlds.ByName("Zephrine");
        float[] heights;
        int[] biomes;
        Sample(world, out heights, out biomes);
        Relief.Result r = Relief.Shape(world, Relief.Of("Zephrine"), heights, biomes, W, H);
        double coast = 0, inland = 0;
        int coasts = 0, inlands = 0;
        for (int j = 6; j < H - 6; j++)
            for (int i = 0; i < W; i++)
            {
                int k = j * W + i;
                if (world.Biomes[biomes[k]].Name != "Shore") continue;
                bool near = world.Biomes[biomes[j * W + (i + 1) % W]].Name == "Ocean" || world.Biomes[biomes[j * W + (i + W - 1) % W]].Name == "Ocean";
                if (near) { coast += r.Shade[k]; coasts++; }
                else { inland += r.Shade[k]; inlands++; }
            }
        Check.True(coasts > 20 && inlands > 20, "shores by the water and back from it, " + coasts + " " + inlands);
        Check.True(coast / coasts < 1.04 && coast / coasts - inland / inlands < 0.04,
                   "the water's edge is " + (coast / coasts).ToString("F3") + " and behind it " + (inland / inlands).ToString("F3"));
    }

    public static void HeightsSurviveTheFileWithSixteenBits()
    {
        const int w = 64, h = 32;
        float[] heights = new float[w * h];
        for (int k = 0; k < heights.Length; k++) heights[k] = (float)(Noise.Unit(k, 0, 0, 5));
        heights[0] = 0; heights[1] = 1;
        byte[] file = Png.Rgb(Relief.Encode16(heights), w, h);
        using (Bitmap b = new Bitmap(new MemoryStream(file)))
        {
            Check.True(b.Width == w && b.Height == h, "size");
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c = b.GetPixel(x, y);
                    // half a step of 64 anywhere, a whole step at the very top, which has to stay inside 16 bits
                    Check.Near(Relief.Decode16(c.G, c.B), heights[y * w + x], 64.0 / 65535);
                }
        }
    }

    // Steps of 64 (8 m on the tallest world): a fifth off the height maps, the biggest part of the download, and still four
    // times finer than a byte's 31 m. Every stored height is a whole number of steps, from the code and in the shipped maps.
    public static void HeightsAreKeptInStepsOf64()
    {
        float[] heights = new float[4096];
        for (int k = 0; k < heights.Length; k++) heights[k] = (float)Noise.Unit(k, 3, 0, 9);
        heights[0] = 0; heights[1] = 1;
        byte[] rgba = Relief.Encode16(heights);
        for (int k = 0; k < heights.Length; k++)
        {
            int v = (rgba[k * 4 + 1] << 8) | rgba[k * 4 + 2];
            Check.True(v % 64 == 0 && v <= 65535, "height " + v + " is a whole number of steps");
        }
        World[] solid = Worlds.Solid();
        World torn = Worlds.ByName("Crevane");
        foreach (World world in new[] { solid[0], solid[solid.Length / 2], solid[solid.Length - 1], torn })
        {
            int step = Relief.StepOf(world.Deformity);       // finer where the heights reach far
            Check.True(world.Deformity > 9000 ? step < 64 && step * world.Deformity / 65535 < 9.3 : step == 64, world.Name + " has steps of " + step);
            string path = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", world.Name + "_Height.png");
            using (Bitmap b = new Bitmap(path))
                for (int y = 0; y < b.Height; y += 7)
                    for (int x = 0; x < b.Width; x += 5)
                    {
                        Color c = b.GetPixel(x, y);
                        Check.True(((c.G << 8) | c.B) % step == 0, world.Name + " height map holds " + ((c.G << 8) | c.B) + " at " + x + "," + y);
                    }
        }
    }

    // the clouds change from place to place without a cut: along the meridians no two neighbouring points differ much
    public static void CloudCoverHasNoHardEdges()
    {
        foreach (CloudSpec c in Clouds.All)
        {
            if (c.Style != "Water" && c.Style != "Dust") continue;
            double worst = 0, at = 0;
            for (int line = 0; line < 4; line++)
            {
                double lon = 0.4 + line * 1.57, previous = double.NaN;
                for (double lat = -1.3; lat <= 1.3; lat += 2e-4)
                {
                    double v = Clouds.Coverage(c, Math.Cos(lat) * Math.Cos(lon), Math.Sin(lat), Math.Cos(lat) * Math.Sin(lon));
                    if (Math.Abs(v - previous) > worst) { worst = Math.Abs(v - previous); at = lat; }
                    previous = v;
                }
            }
            Check.True(worst < 0.15, c.Name + " cover jumps by " + worst.ToString("F2") + " at latitude " + at.ToString("F3"));
        }
    }

    // where the wind turns round, the ground it climbs is on the other side: that must fade across, not switch
    public static void CloudCoverIsWholeWhereTheWindTurns()
    {
        foreach (CloudSpec c in Clouds.All)
        {
            if (c.Style != "Water" && c.Style != "Dust") continue;
            foreach (double edge in new[] { -1.15, -0.50, 0.50, 1.15 })
                for (int k = 0; k < 720; k++)
                {
                    double lon = k * Math.PI / 360, a = edge - 1e-6, b = edge + 1e-6;
                    double below = Clouds.Coverage(c, Math.Cos(a) * Math.Cos(lon), Math.Sin(a), Math.Cos(a) * Math.Sin(lon));
                    double above = Clouds.Coverage(c, Math.Cos(b) * Math.Cos(lon), Math.Sin(b), Math.Cos(b) * Math.Sin(lon));
                    Check.True(Math.Abs(above - below) < 0.02, c.Name + " cover jumps by " + Math.Abs(above - below).ToString("F2") + " across latitude " + edge);
                }
        }
    }
}
