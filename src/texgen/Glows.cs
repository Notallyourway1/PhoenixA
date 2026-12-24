using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // Ground that glows by its own heat. Every world here gets a map of how hot its ground is (Textures/PluginData/Glow) and a line in
    // Configs/Glow.cfg; the plugin lays the light over the world (src/plugin/WorldGlow.cs), from far away and close up. To make another
    // world glow, add it to All.
    public class GlowWorld
    {
        public string Name;
        public double Strength;             // 1: as bright as the screen goes in the hottest places. Less under thick air, which it has to get through
        public double From = 75, To = 150;  // how much redder than blue its ground begins to be lava, and is nothing else: pale lava needs less, orange ground more
    }

    public static class Glows
    {
        public const int Width = 2048, Height = 1024, Tile = 512;

        public static readonly GlowWorld[] All =
        {
            new GlowWorld { Name = "Veshtal", Strength = 0.9 }, new GlowWorld { Name = "Haskel", Strength = 0.9 },
            new GlowWorld { Name = "Azrik", Strength = 0.6, From = 30, To = 95 }, new GlowWorld { Name = "Ixmeru", Strength = 0.9 },
            new GlowWorld { Name = "Hethrin", Strength = 0.5, From = 130, To = 205 }, new GlowWorld { Name = "Rukmar", Strength = 0.5 },
            new GlowWorld { Name = "Calivarn", Strength = 0.9 }, new GlowWorld { Name = "Vardusk", Strength = 0.9, From = 45, To = 110 }
        };

        public static GlowWorld Of(string name)
        {
            foreach (GlowWorld g in All) if (g.Name == name) return g;
            return null;
        }

        static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        static double Step(double a, double b, double v)
        {
            double t = Clamp((v - a) / (b - a));
            return t * t * (3 - 2 * t);
        }

        // How hot the ground is there, 0..1. The painted ground says where there is lava: it is far redder than blue there. Not its
        // own colour is taken for the light but only how bright it is, for a world may have painted its lava yellow or almost white.
        public static double Heat(World w, GlowWorld how, double x, double y, double z)
        {
            SurfacePoint s = w.Sample(x, y, z);
            // Ixmeru is yellow all over: there the kind of ground says which of it is molten
            double molten = w.Name == "Ixmeru" ? (s.Biome == 1 || s.Biome == 2 ? Step(60, 150, s.R - 0.6 * s.B) : 0) : Step(how.From, how.To, s.R - s.B);
            if (molten <= 0) return 0;
            double patches = 0.62 + 0.38 * Step(-0.3, 0.35, Noise.Fbm(x * 9, y * 9, z * 9, 4, 773)) + 0.25 * Noise.Fbm(x * 60, y * 60, z * 60, 3, 774);
            return Clamp((0.55 * s.R + 0.45 * s.G) / 215.0 * molten * patches);
        }

        // what glowing rock looks like: a dull red as it cools, orange, and a yellow heart
        public static void Light(double heat, out double r, out double g, out double b)
        {
            r = Math.Pow(heat, 0.9);
            g = 0.60 * heat * heat;
            b = 0.22 * Math.Pow(heat, 3.6);
        }

        public static byte[] Map(World w, int width, int height)
        {
            GlowWorld how = Of(w.Name);
            byte[] map = new byte[width * height * 4];
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z, r, g, b;
                for (int i = 0; i < width; i++)
                {
                    double sr = 0, sg = 0, sb = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        Maps.Direction(i - 0.25 + 0.5 * (k & 1), j - 0.25 + 0.5 * (k >> 1), width, height, out x, out y, out z);
                        Light(Heat(w, how, x, y, z), out r, out g, out b);
                        sr += r; sg += g; sb += b;
                    }
                    int o = (j * width + i) * 4;
                    map[o] = (byte)(255 * sr / 4 + 0.5);
                    map[o + 1] = (byte)(255 * sg / 4 + 0.5);
                    map[o + 2] = (byte)(255 * sb / 4 + 0.5);
                    map[o + 3] = 255;
                }
            });
            return map;
        }

        // Seen close up: the skin on the melt, cooled to dark plates with the heat showing between them. One tile, which repeats; 0..1, and
        // about a third on average (the shader counts on Mean).
        public static double Seam(double u, double v)
        {
            double wu = u + 0.018 * Terrain.Fbm(u, v, 7, 4, 903), wv = v + 0.018 * Terrain.Fbm(u, v, 7, 4, 904), f1, f2, id;
            Terrain.Cells(wu, wv, 9, 901, out f1, out f2, out id);
            double wide = 1 - Step(0.02, 0.20, f2 - f1), warm = 0.22 * (1 - Step(0.1, 0.75, f2 - f1)) + 0.12 * id;
            Terrain.Cells(wu + 0.37, wv + 0.21, 27, 902, out f1, out f2, out id);
            double fine = 1 - Step(0.0, 0.16, f2 - f1), worn = Step(-0.15, 0.35, Terrain.Fbm(u, v, 5, 3, 905));
            return Clamp(Math.Max(wide, 0.55 * fine * worn) + warm);
        }

        public static byte[] Seams(int size)
        {
            byte[] tile = new byte[size * size * 4];
            Parallel.For(0, size, delegate(int j)
            {
                for (int i = 0; i < size; i++)
                {
                    int o = (j * size + i) * 4;
                    tile[o] = tile[o + 1] = tile[o + 2] = (byte)(255 * Seam((i + 0.5) / size, (j + 0.5) / size) + 0.5);
                    tile[o + 3] = 255;
                }
            });
            return tile;
        }

        public static string Config()
        {
            StringBuilder t = new StringBuilder("// Generated by src/texgen (build.ps1 textures) - edit src/texgen/Glows.cs, not this file.\n"
                + "// Worlds whose ground glows by its own heat, drawn by the PhoenixSky plugin:\n"
                + "//   map        how hot the ground is, and in what colour: a DDS (DXT1, with its smaller copies, south first)\n"
                + "//   strength   how bright; 0 switches it off\n");
            foreach (GlowWorld g in All)
                t.Append("PHOENIX_GLOW\n{\n\tbody = PHA_" + g.Name + "\n\tmap = PhoenixA/Textures/PluginData/Glow/" + g.Name + ".dds\n\tstrength = "
                         + g.Strength.ToString("0.##", CultureInfo.InvariantCulture) + "\n}\n");
            return t.ToString();
        }
    }
}
