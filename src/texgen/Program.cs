using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // Writes every texture of the pack. All of it is generated from noise; nothing is read from disk.
    public static class Program
    {
        public static int Main(string[] args)
        {
            if (args.Length < 1) { Console.WriteLine("usage: texgen <textureDir> [configDir] [onlyName,onlyName...]"); return 2; }
            string dir = args[0];
            List<string> only = args.Length > 2 ? new List<string>(args[2].Split(',')) : null;
            Directory.CreateDirectory(dir);
            List<string> previews = new List<string>();

            foreach (World w in Worlds.Solid())
            {
                if (only != null && !only.Contains(w.Name)) continue;
                int width = w.Width, height = w.Height;
                byte[] colour = new byte[width * height * 4];
                byte[] grey = new byte[width * height * 4];
                float[] heights = new float[width * height];
                World world = w;
                Maps.Paint paint = delegate(double x2, double y2, double z2, out byte pr, out byte pg, out byte pb)
                {
                    SurfacePoint at = world.Sample(x2, y2, z2);
                    pr = at.R; pg = at.G; pb = at.B;
                };
                Parallel.For(0, height, delegate(int j)
                {
                    double x, y, z;
                    for (int i = 0; i < width; i++)
                    {
                        Maps.Direction(i, j, width, height, out x, out y, out z);
                        SurfacePoint s = world.Sample(x, y, z);
                        int o = (j * width + i) * 4;
                        Maps.Colour(paint, i, j, width, height, out colour[o], out colour[o + 1], out colour[o + 2]);
                        colour[o + 3] = 255;
                        heights[j * width + i] = (float)s.Height;
                        byte v = (byte)(s.Height * 255 + 0.5);
                        grey[o] = v; grey[o + 1] = v; grey[o + 2] = v; grey[o + 3] = 255;
                    }
                });

                int bw = 1024, bh = 512;
                byte[] biomes = new byte[bw * bh * 4];
                Parallel.For(0, bh, delegate(int j)
                {
                    double x, y, z;
                    for (int i = 0; i < bw; i++)
                    {
                        Maps.Direction(i, j, bw, bh, out x, out y, out z);
                        Biome b = world.Biomes[world.Sample(x, y, z).Biome];
                        int o = (j * bw + i) * 4;
                        biomes[o] = b.R; biomes[o + 1] = b.G; biomes[o + 2] = b.B; biomes[o + 3] = 255;
                    }
                });

                SaveDds(Path.Combine(dir, w.Name + "_Color"), colour, width, height, Dds.Format.Dxt1);
                Save(Path.Combine(dir, w.Name + "_Height.png"), grey, width, height, false);
                SaveDds(Path.Combine(dir, w.Name + "_Normal"),
                        Maps.NormalMap(heights, width, height, w.Deformity, w.Radius, 1.6), width, height, Dds.Format.Dxt5);
                Save(Path.Combine(dir, w.Name + "_Biomes.png"), biomes, bw, bh, false);
                previews.Add(Thumb(w.Name, colour, width, height));
                Console.WriteLine("world " + w.Name + " done");
            }

            if (only == null || only.Contains("Ignavar"))
            {
                previews.Add(Gas(dir));
            }
            foreach (PlanetSpec p in Systems.Planets)
            {
                if (p.Kind != "Giant" || (only != null && !only.Contains(p.Name))) continue;
                previews.Add(Giant(dir, p));
            }

            // the giants' rings
            List<string> ringedGiants = new List<string> { "Ignavar" };
            foreach (PlanetSpec p in Systems.Planets) if (p.Giant != null && p.Giant.RingOuter > 0) ringedGiants.Add(p.Name);
            foreach (string ringed in ringedGiants)
                if (only == null || only.Contains(ringed))
                    Save(Path.Combine(dir, "Ring_" + ringed + ".png"), Maps.RingStrip(ringed, 2048, 8), 2048, 8, true);

            if (args.Length > 1)
            {
                string cfg = Path.Combine(args[1], "Planets.cfg");
                File.WriteAllText(cfg, Systems.Config(dir).Replace("\r\n", "\n"), new System.Text.UTF8Encoding(false));
                Console.WriteLine("config " + cfg);
                foreach (KeyValuePair<string, string> mod in ModConfigs.All())
                {
                    File.WriteAllText(Path.Combine(args[1], mod.Key), mod.Value, new System.Text.UTF8Encoding(false));
                    Console.WriteLine("config " + mod.Key);
                }
                File.WriteAllText(Path.Combine(args[1], "HomeSwitch.cfg"), Home.Config(dir), new System.Text.UTF8Encoding(false));
                Console.WriteLine("config HomeSwitch.cfg");
                File.WriteAllText(Path.Combine(args[1], "Scatters.cfg"), Scatters.Config(), new System.Text.UTF8Encoding(false));
                Console.WriteLine("config Scatters.cfg");
                string parallax = Path.Combine(args[1], "Parallax.cfg");
                File.WriteAllText(parallax, Terrain.Config(), new System.Text.UTF8Encoding(false));
                Console.WriteLine("config " + parallax);
            }

            Save(Path.Combine(dir, "AccretionDisk.png"), Maps.DiskStrip(2048, 512), 2048, 512, true);
            previews.Add(Path.Combine(dir, "AccretionDisk.png"));

            byte[] black = new byte[8 * 8 * 4];
            for (int i = 3; i < black.Length; i += 4) black[i] = 255;
            Save(Path.Combine(dir, "Black.png"), black, 8, 8, false);
            Save(Path.Combine(dir, "FlatNormal.png"), Maps.NormalMap(new float[64], 8, 8, 1, 1, 1), 8, 8, true);

            if (only == null || only.Contains("Clouds"))
            {
                CloudMaps(dir);
                CausticMap(dir);
            }
            if (only == null || only.Contains("Terrain")) TerrainTextures(dir);
            if (only == null || only.Contains("Structures"))
            {
                Scatters.WriteModels(Path.GetFullPath(Path.Combine(dir, "..", "..", "Models", "Structures")));
                Scatters.WriteAtlases(Path.Combine(dir, "Flora"));
                Console.WriteLine("structures done");
            }
            if (only == null || only.Contains("Stars"))
            {
                string stars = Path.Combine(dir, "Stars");
                Directory.CreateDirectory(stars);
                foreach (string name in StarFaces.Names)
                    Save(Path.Combine(stars, name + ".png"), StarFaces.Map(name, StarFaces.Width, StarFaces.Height), StarFaces.Width, StarFaces.Height, false);
                Console.WriteLine("star faces done");
            }

            Sheet(previews, Path.Combine(Path.GetTempPath(), "phoenixa-build", "preview.png"));
            return 0;
        }

        // Coverage and type maps for the volumetric clouds, and for worlds with a surface their picture from orbit.
        static void CloudMaps(string dir)
        {
            string folder = Path.Combine(dir, "Clouds");
            Directory.CreateDirectory(folder);
            foreach (CloudSpec spec in Clouds.All)
            {
                CloudSpec c = spec;
                int width = c.Width, height = c.Width / 2;
                byte[] cover = new byte[width * height * 4];
                byte[] kind = new byte[width / 2 * (height / 2) * 4];   // which cloud type changes slowly: half the size
                byte[] orbit = new byte[width * height * 4];
                Parallel.For(0, height, delegate(int j)
                {
                    double x, y, z;
                    for (int i = 0; i < width; i++)
                    {
                        Maps.Direction(i, j, width, height, out x, out y, out z);
                        byte v = (byte)(Clouds.Coverage(c, x, y, z) * 255 + 0.5);
                        int o = (j * width + i) * 4;
                        cover[o] = v; cover[o + 1] = v; cover[o + 2] = v; cover[o + 3] = 255;
                        orbit[o] = c.R; orbit[o + 1] = c.G; orbit[o + 2] = c.B; orbit[o + 3] = (byte)(v * 9 / 10);
                    }
                });
                Parallel.For(0, height / 2, delegate(int j)
                {
                    double x, y, z;
                    for (int i = 0; i < width / 2; i++)
                    {
                        Maps.Direction(i, j, width / 2, height / 2, out x, out y, out z);
                        byte k = (byte)(Clouds.Kind(c, x, y, z) * 255 + 0.5);
                        int o = (j * (width / 2) + i) * 4;
                        kind[o] = k; kind[o + 1] = k; kind[o + 2] = k; kind[o + 3] = 255;
                    }
                });
                SaveDds(Path.Combine(folder, c.Name + "_Coverage"), cover, width, height, Dds.Format.Bc4);
                SaveDds(Path.Combine(folder, c.Name + "_Type"), kind, width / 2, height / 2, Dds.Format.Bc4);
                if (c.OverGround) SaveDds(Path.Combine(folder, c.Name + "_Orbit"), orbit, width, height, Dds.Format.Dxt5);
                // which way a giant's cloud drifts; a PNG named .truecolor, which the game does not compress
                GiantLook look = Worlds.LookOf(c.Name);
                if (look != null) Save(Path.Combine(folder, c.Name + "_Flow.truecolor"), Worlds.FlowMap(look, width, height), width, height, false);
                Console.WriteLine("clouds " + c.Name + " done");
            }

            // the lightning sheet
            const int cell = 512, across = cell * 4, down = cell * 3;
            byte[] bolts = Bolts.Sheet(cell, 4, 3, 5201);
            SaveDds(Path.Combine(folder, "LightningBolts"), bolts, across, down, Dds.Format.Dxt5);
        }

        // The terrain materials (colour with gloss, and normals), then each style's packed maps: one channel per layer.
        static void TerrainTextures(string dir)
        {
            const int size = 1024;
            string folder = Path.Combine(dir, "Terrain");
            Directory.CreateDirectory(folder);
            Dictionary<string, float[]> heights = new Dictionary<string, float[]>();
            Dictionary<string, byte[]> shadows = new Dictionary<string, byte[]>();

            foreach (string name in Terrain.Materials)
            {
                string material = name;
                float[] h = new float[size * size];
                byte[] colour = new byte[size * size * 4];
                Parallel.For(0, size, delegate(int j)
                {
                    for (int i = 0; i < size; i++)
                    {
                        double u = (i + 0.5) / size, v = (j + 0.5) / size;
                        double height = Terrain.Height(material, u, v);
                        h[j * size + i] = (float)height;
                        int o = (j * size + i) * 4;
                        Terrain.Albedo(material, u, v, height, out colour[o], out colour[o + 1], out colour[o + 2], out colour[o + 3]);
                    }
                });

                // tangent-space normals the way Parallax reads them: x in alpha, y in green
                byte[] normal = new byte[size * size * 4];
                double slope = Terrain.Relief(material) * size / 2;
                Parallel.For(0, size, delegate(int j)
                {
                    for (int i = 0; i < size; i++)
                    {
                        double nx = -(h[j * size + (i + 1) % size] - h[j * size + (i + size - 1) % size]) * slope;
                        double ny = -(h[((j + 1) % size) * size + i] - h[((j + size - 1) % size) * size + i]) * slope;
                        double length = Math.Sqrt(nx * nx + ny * ny + 1);
                        int o = (j * size + i) * 4;
                        normal[o] = 255;
                        normal[o + 1] = (byte)((ny / length * 0.5 + 0.5) * 255 + 0.5);
                        normal[o + 2] = 255;
                        normal[o + 3] = (byte)((nx / length * 0.5 + 0.5) * 255 + 0.5);
                    }
                });

                File.WriteAllBytes(Path.Combine(folder, material + "_Color.dds"), Dds.Dxt5(colour, size, size));
                File.WriteAllBytes(Path.Combine(folder, material + "_Normal.dds"), Dds.Dxt5(normal, size, size));
                heights[material] = h;
                shadows[material] = Hollows(h, size, 8);
                Console.WriteLine("material " + material + " done");
            }

            Parallel.ForEach(Terrain.Styles, delegate(TerrainStyle style)
            {
                // displacement shapes the ground; blending and shading are soft: half of that is enough
                const int half = size / 2, quarter = size / 4;
                byte[] influence = new byte[quarter * quarter * 4];
                byte[] displacement = new byte[half * half * 4];
                byte[] occlusion = new byte[quarter * quarter * 4];
                for (int layer = 0; layer < 4; layer++)
                {
                    float[] h = heights[style.Layers[layer]];
                    byte[] shade = shadows[style.Layers[layer]];
                    for (int j = 0; j < half; j++)
                        for (int i = 0; i < half; i++)
                        {
                            int a = j * 2 * size + i * 2, b = a + size;
                            displacement[(j * half + i) * 4 + layer] = (byte)((h[a] + h[a + 1] + h[b] + h[b + 1]) / 4 * 255 + 0.5);
                        }
                    for (int j = 0; j < quarter; j++)
                        for (int i = 0; i < quarter; i++)
                        {
                            float tall = 0;
                            int dark = 0, o = (j * quarter + i) * 4 + layer;
                            for (int y = 0; y < 4; y++)
                                for (int x = 0; x < 4; x++)
                                {
                                    int k = (j * 4 + y) * size + i * 4 + x;
                                    tall += h[k];
                                    dark += shade[k];
                                }
                            influence[o] = Terrain.Influence(style.Layers[layer], tall / 16);
                            occlusion[o] = (byte)((dark + 8) / 16);
                        }
                }
                File.WriteAllBytes(Path.Combine(folder, style.Name + "_Influence.dds"), Dds.Dxt5(influence, quarter, quarter));
                File.WriteAllBytes(Path.Combine(folder, style.Name + "_Displacement.dds"), Dds.Dxt5(displacement, half, half));
                File.WriteAllBytes(Path.Combine(folder, style.Name + "_Occlusion.dds"), Dds.Dxt5(occlusion, quarter, quarter));
            });
            // the maps the worlds shared by kind, before each had its own
            foreach (string old in new[] { "Molten", "Frozen", "Cratered", "Dunes", "Carbon", "Rust", "Ocean" })
                foreach (string packed in new[] { "Influence", "Displacement", "Occlusion" })
                    File.Delete(Path.Combine(folder, old + "_" + packed + ".dds"));
            Console.WriteLine("terrain mixes done");
        }

        // darker where a point lies below its surroundings (a blur that wraps with the tile)
        static byte[] Hollows(float[] h, int size, int reach)
        {
            float[] across = new float[size * size], mean = new float[size * size];
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float sum = 0;
                    for (int k = -reach; k <= reach; k++) sum += h[j * size + (i + k + size) % size];
                    across[j * size + i] = sum / (2 * reach + 1);
                }
            for (int j = 0; j < size; j++)
                for (int i = 0; i < size; i++)
                {
                    float sum = 0;
                    for (int k = -reach; k <= reach; k++) sum += across[((j + k + size) % size) * size + i];
                    mean[j * size + i] = sum / (2 * reach + 1);
                }
            byte[] result = new byte[size * size];
            for (int k = 0; k < result.Length; k++)
                result[k] = (byte)(255 * Math.Max(0.35, Math.Min(1.0, 1 - 2.6 * Math.Max(0, mean[k] - h[k]))));
            return result;
        }

        static void CausticMap(string dir)
        {
            const int size = 512;
            byte[] map = new byte[size * size * 4];
            Parallel.For(0, size, delegate(int j)
            {
                for (int i = 0; i < size; i++)
                {
                    byte v = (byte)(Clouds.Caustic((i + 0.5) / size, (j + 0.5) / size, 8, 4101) * 255 + 0.5);
                    int o = (j * size + i) * 4;
                    map[o] = v; map[o + 1] = v; map[o + 2] = v; map[o + 3] = 255;
                }
            });
            Save(Path.Combine(dir, "Caustics.png"), map, size, size, false);
        }

        static string Giant(string dir, PlanetSpec spec)
        {
            int width = spec.Width, height = spec.Height;
            byte[] colour = new byte[width * height * 4];
            GiantLook look = spec.Giant;
            Maps.Paint paint = delegate(double x, double y, double z, out byte r, out byte g, out byte b) { Worlds.Giant(look, x, y, z, out r, out g, out b); };
            Parallel.For(0, height, delegate(int j)
            {
                for (int i = 0; i < width; i++)
                {
                    int o = (j * width + i) * 4;
                    Maps.Colour(paint, i, j, width, height, out colour[o], out colour[o + 1], out colour[o + 2]);
                    colour[o + 3] = 255;
                }
            });
            SaveDds(Path.Combine(dir, spec.Name + "_Color"), colour, width, height, Dds.Format.Dxt1);
            Console.WriteLine("giant " + spec.Name + " done");
            return Thumb(spec.Name, colour, width, height);
        }

        static string Gas(string dir)
        {
            const int width = 4096, height = 2048;
            byte[] colour = new byte[width * height * 4];
            Maps.Paint paint = Worlds.GasGiant;
            Parallel.For(0, height, delegate(int j)
            {
                for (int i = 0; i < width; i++)
                {
                    int o = (j * width + i) * 4;
                    Maps.Colour(paint, i, j, width, height, out colour[o], out colour[o + 1], out colour[o + 2]);
                    colour[o + 3] = 255;
                }
            });
            SaveDds(Path.Combine(dir, "Ignavar_Color"), colour, width, height, Dds.Format.Dxt1);
            Console.WriteLine("gas giant done");
            return Thumb("Ignavar", colour, width, height);
        }

        static void Save(string path, byte[] rgba, int width, int height, bool alpha)
        {
            PixelFormat format = alpha ? PixelFormat.Format32bppArgb : PixelFormat.Format24bppRgb;
            using (Bitmap bmp = new Bitmap(width, height, format))
            {
                BitmapData data = bmp.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, format);
                int bytes = alpha ? 4 : 3;
                byte[] row = new byte[data.Stride];
                for (int j = 0; j < height; j++)
                {
                    for (int i = 0; i < width; i++)
                    {
                        int o = (j * width + i) * 4, d = i * bytes;
                        row[d] = rgba[o + 2]; row[d + 1] = rgba[o + 1]; row[d + 2] = rgba[o];   // GDI stores BGR(A)
                        if (alpha) row[d + 3] = rgba[o + 3];
                    }
                    Marshal.Copy(row, 0, IntPtr.Add(data.Scan0, j * data.Stride), data.Stride);
                }
                bmp.UnlockBits(data);
                bmp.Save(path, ImageFormat.Png);
            }
        }

        // A compressed texture, from rows that run north to south: path has no extension. KSP and the cloud mod both
        // take a DDS before a PNG of the same name, and a leftover PNG would only make the download bigger.
        static void SaveDds(string path, byte[] rgba, int width, int height, Dds.Format format)
        {
            File.WriteAllBytes(path + ".dds", Dds.Encode(Dds.Flipped(rgba, width, height), width, height, format));
            File.Delete(path + ".png");
        }

        // a copy for the contact sheet, outside the pack
        static string Thumb(string name, byte[] rgba, int width, int height)
        {
            string path = Path.Combine(Path.GetTempPath(), "phoenixa-build", "sheet-" + name + ".png");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            Save(path, rgba, width, height, false);
            return path;
        }

        // Contact sheet for a human to look over; not part of the pack.
        static void Sheet(List<string> files, string path)
        {
            const int w = 512, h = 256, columns = 2;
            int rows = (files.Count + columns - 1) / columns;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (Bitmap sheet = new Bitmap(w * columns, h * rows, PixelFormat.Format24bppRgb))
            {
                using (Graphics g = Graphics.FromImage(sheet))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    for (int k = 0; k < files.Count; k++)
                        using (Image img = Image.FromFile(files[k]))
                            g.DrawImage(img, new Rectangle((k % columns) * w + 3, (k / columns) * h + 3, w - 6, h - 6));
                }
                sheet.Save(path, ImageFormat.Png);
            }
            Console.WriteLine("preview " + path);
        }
    }
}
