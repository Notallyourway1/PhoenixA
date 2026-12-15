using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// What stands on each world, its models, and Configs\Scatters.cfg for Parallax Continued: one landmark structure and
// one kind of small thing underfoot for every world with ground, no two alike.
namespace PhoenixTex
{
    public sealed class Grove
    {
        public string World, Stone = "rock";     // the ground material the landmark is painted with
        public ShapeSpec Tall, Small;
        public string Tint, SmallTint;           // null: takes the colour of the ground it stands on
        public bool Living;                      // painted from its own atlas of bark and leaf
        public int[] Leaf, Bark;
    }

    public static class Scatters
    {
        public const string Models = "PhoenixA/Models/Structures/";
        const string Ground = "PhoenixA/Textures/PluginData/Terrain/";
        const string Atlases = "PhoenixA/Textures/PluginData/Flora/";

        public static readonly Grove[] Groves = Build();

        static Grove[] Build()
        {
            List<Grove> g = new List<Grove>();
            // the worlds round Ignavar
            g.Add(G("Calivarn", "columns", S(Shape.Columns, 11, 1.0, 0.0, 1.0), S(Shape.Splinters, 0.9, 1, 0.8, 0.8)));
            g.Add(G("Scorvik", "cracked", S(Shape.Chimneys, 9, 1.3, 0.8, 1.0), S(Shape.Nodules, 1.1, 0.8, 1.2, 0.8), "1.25,1.05,0.45"));
            g.Add(G("Gelumbra", "ice", S(Shape.Needles, 17, 1.0, 0.8, 1.0), S(Shape.Chips, 0.8, 1.0, 1.3, 0.9)));
            g.Add(G("Cinerath", "shale", S(Shape.Yardangs, 14, 1.3, 1.0, 1.0), S(Shape.Pebbles, 0.8, 0.45, 0.7, 1.2)));
            g.Add(G("Vigilorn", "ice", S(Shape.Pedestals, 8, 1.3, 0.8, 1.3), S(Shape.Pebbles, 0.9, 0.8, 0.4, 0.8)));
            g.Add(Live("Nidelle", S(Shape.Parasol, 13, 1.0, 1.0, 1.0), S(Shape.Tuft, 0.7, 0.5, 1.0, 1.0), C3(46, 140, 96), C3(92, 66, 48)));
            // the worlds of the first cluster stars
            g.Add(G("Veshtal", "crust", S(Shape.Cones, 9, 1.2, 1.0, 1.0), S(Shape.Cobbles, 0.9, 0.7, 1.4, 1.0)));
            g.Add(G("Ormune", "shale", S(Shape.Spires, 16, 1.0, 1.0, 1.0), S(Shape.Cobbles, 1.0, 0.55, 0.6, 0.8)));
            g.Add(G("Dreval", "rock", S(Shape.Boulders, 7, 0.75, 1.3, 1.0), S(Shape.Pebbles, 0.9, 0.7, 1.4, 1.4)));
            g.Add(G("Thalquen", "ice", S(Shape.Penitentes, 9, 1.0, 1.0, 1.0), S(Shape.Splinters, 0.7, 1, 1.0, 1.1)));
            g.Add(G("Cindrel", "crust", S(Shape.Coral, 8, 1.0, 1.0, 1.0), S(Shape.Nodules, 0.8, 0.9, 0.8, 1.2)));
            g.Add(G("Marwake", "shale", S(Shape.Arch, 17, 1.0, 0.95, 1.0), S(Shape.Chips, 1.1, 1.6, 0.8, 0.8)));
            g.Add(G("Ixmeru", "cracked", S(Shape.Mounds, 11, 1.2, 0.8, 1.0), S(Shape.Cobbles, 0.7, 1.0, 0.6, 1.2), "1.2,1.1,0.5"));
            g.Add(G("Sorvaine", "crystal", S(Shape.Crystals, 10, 0.8, 0.75, 1.0), S(Shape.Chips, 0.9, 2.2, 0.7, 1.0), "0.75,0.95,1.35"));
            g.Add(G("Tolvane", "rock", S(Shape.Slabs, 8, 1.0, 1.0, 1.0), S(Shape.Splinters, 1.0, 1, 1.5, 0.7)));
            g.Add(G("Skeldrin", "ice", S(Shape.Needles, 9, 0.5, 0.6, 0.7), S(Shape.Cobbles, 1.2, 0.8, 1.7, 0.8)));
            g.Add(G("Nemmuth", "columns", S(Shape.Shards, 8, 1.3, 0.8, 0.8), S(Shape.Chips, 0.7, 0.4, 1.0, 1.4)));
            g.Add(G("Isarqe", "crust", S(Shape.Chimneys, 7, 1.9, 1.3, 1.7), S(Shape.Cobbles, 0.9, 0.4, 0.9, 1.1)));
            g.Add(G("Wyndrel", "crystal", S(Shape.Crystals, 7, 1.6, 1.3, 1.3), S(Shape.Splinters, 0.8, 1, 1.6, 0.8), "1.05,0.65,1.35"));
            // the outer cluster
            g.Add(G("Haskel", "crystal", S(Shape.Shards, 12, 0.6, 0.6, 1.0), S(Shape.Chips, 0.8, 3.0, 0.6, 0.9), "0.45,0.45,0.55"));
            g.Add(G("Ysmere", "ice", S(Shape.Rosette, 7, 1.0, 1.0, 1.0), S(Shape.Nodules, 0.6, 1.0, 0.3, 1.5), "1.0,1.1,1.3"));
            g.Add(G("Corvenne", "shale", S(Shape.Pedestals, 13, 1.0, 1.0, 1.0), S(Shape.Cobbles, 1.3, 0.5, 0.5, 0.7)));
            g.Add(Live("Maubrel", S(Shape.Palm, 15, 1.0, 1.0, 1.0), S(Shape.Flowers, 0.8, 1.0, 1.0, 1.0), C3(30, 150, 120), C3(120, 92, 60)));
            g.Add(G("Quenby", "regolith", S(Shape.Stacks, 8, 1.3, 1.0, 1.0), S(Shape.Pebbles, 0.7, 0.9, 0.5, 1.0)));
            g.Add(G("Delvaro", "shale", S(Shape.Yardangs, 10, 2.0, 0.6, 1.7), S(Shape.Chips, 1.0, 0.3, 1.8, 0.7)));
            g.Add(G("Hollin", "ice", S(Shape.Arch, 12, 0.6, 1.4, 1.0), S(Shape.Splinters, 0.9, 1, 0.6, 0.9)));
            g.Add(G("Kethra", "rock", S(Shape.Spires, 12, 0.35, 0.0, 1.7), S(Shape.Pebbles, 1.1, 0.6, 1.7, 0.7)));
            g.Add(Live("Brisael", S(Shape.Conifer, 17, 1.0, 1.0, 1.0), S(Shape.Shrub, 1.1, 1.0, 1.0, 1.0), C3(40, 104, 52), C3(96, 66, 42)));
            g.Add(G("Oriq", "regolith", S(Shape.Mounds, 8, 0.55, 1.6, 1.8), S(Shape.Cobbles, 0.8, 1.0, 1.0, 1.0)));
            g.Add(Live("Lumeth", S(Shape.Tree, 12, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.8, 1.0, 1.0, 1.0), C3(136, 176, 88), C3(104, 86, 70)));
            g.Add(G("Gresk", "columns", S(Shape.Columns, 14, 0.5, 0.45, 0.65), S(Shape.Splinters, 1.2, 1, 1.0, 0.6)));
            g.Add(Live("Faruna", S(Shape.Bulbs, 9, 1.0, 1.0, 1.0), S(Shape.Buttons, 0.8, 1.0, 1.0, 1.0), C3(170, 172, 52), C3(98, 104, 58)));
            g.Add(G("Nimbari", "ice", S(Shape.Slabs, 11, 0.45, 0.6, 0.7), S(Shape.Pebbles, 0.6, 0.35, 0.2, 1.0)));
            g.Add(G("Solvash", "shale", S(Shape.Arch, 23, 1.7, 0.6, 1.0), S(Shape.Nodules, 0.9, 0.55, 0.9, 1.0)));
            g.Add(Live("Irrel", S(Shape.Mushrooms, 10, 1.0, 1.0, 1.0), S(Shape.Tuft, 0.9, 1.4, 0.6, 1.3), C3(214, 118, 26), C3(212, 184, 144)));
            g.Add(G("Caddoc", "crust", S(Shape.Stacks, 10, 0.6, 2.2, 1.4), S(Shape.Chips, 0.9, 1.2, 1.1, 1.0)));
            g.Add(G("Arvund", "shale", S(Shape.Crystals, 9, 0.35, 1.9, 0.75),S(Shape.Chips, 0.8, 0.8, 1.5, 0.8)));
            g.Add(Live("Zephrine", S(Shape.Ribbons, 14, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.7, 0.4, 1.7, 1.4), C3(64, 150, 110), C3(40, 96, 90)));
            g.Add(G("Duskel", "ice", S(Shape.Stacks, 7, 0.4, 0.5, 0.6), S(Shape.Cobbles, 0.9, 1.0, 0.2, 0.9)));
            g.Add(G("Hethrin", "cracked", S(Shape.Chimneys, 13, 0.8, 1.6, 0.7), S(Shape.Nodules, 0.9, 1.0, 1.4, 0.7), "1.2,1.0,0.55"));
            g.Add(G("Skerrow", "ice", S(Shape.Pedestals, 10, 0.7, 1.6, 0.7), S(Shape.Nodules, 0.7, 1.2, 0.5, 1.0)));
            g.Add(G("Rukmar", "columns", S(Shape.Needles, 13, 1.2, 1.9, 1.3), S(Shape.Splinters, 0.7, 1, 0.7, 1.5), "0.6,0.4,0.4"));
            g.Add(Live("Yselde", S(Shape.Fern, 9, 1.0, 1.0, 1.0), S(Shape.Sprouts, 0.9, 1.5, 0.8, 0.8), C3(150, 14, 44), C3(70, 24, 30)));
            g.Add(G("Torvik", "ice", S(Shape.Boulders, 6, 0.55, 0.4, 1.6), S(Shape.Pebbles, 1.0, 0.6, 0.3, 1.5)));
            g.Add(G("Embrel", "crust", S(Shape.Coral, 6, 1.7, 1.8, 0.67), S(Shape.Cobbles, 0.8, 0.8, 1.8, 1.3)));
            g.Add(G("Azrik", "crystal", S(Shape.Crystals, 16, 0.25, 0.9, 0.65), S(Shape.Splinters, 0.9, 1, 0.8, 0.7), "1.4,1.15,0.5"));
            g.Add(G("Belune", "rock", S(Shape.Needles, 11, 0.9, 1.2, 0.5), S(Shape.Nodules, 1.0, 0.45, 0.4, 1.3), "1.3,1.05,1.15"));
            g.Add(Live("Corrim", S(Shape.Spiral, 11, 1.0, 1.0, 1.0), S(Shape.Buttons, 0.7, 0.7, 2.2, 1.5), C3(34, 46, 34), C3(150, 112, 52)));
            g.Add(G("Dathe", "ice", S(Shape.Spires, 14, 1.6, 0.6, 0.7), S(Shape.Chips, 1.0, 1.8, 0.9, 0.9)));
            g.Add(G("Enniv", "regolith", S(Shape.Mounds, 7, 0.75, 0.25, 0.7), S(Shape.Pebbles, 0.7, 1.0, 0.15, 0.8), "1.25,1.2,1.1"));
            g.Add(G("Voshti", "crystal", S(Shape.Shards, 9, 1.8, 1.7, 1.2), S(Shape.Chips, 0.9, 1.0, 1.9, 0.8), "0.4,0.75,0.75"));
            g.Add(G("Wenlo", "ice", S(Shape.Chimneys, 11, 1.0, 0.5, 1.4), S(Shape.Splinters, 1.0, 1, 0.5, 1.2), "0.8,1.2,1.15"));
            g.Add(G("Ghorran", "crust", S(Shape.Yardangs, 8, 0.7, 1.9, 0.7), S(Shape.Cobbles, 1.1, 0.9, 1.2, 0.7)));
            g.Add(G("Nokta", "crust", S(Shape.Rosette, 10, 2.2, 0.55, 1.6), S(Shape.Nodules, 0.7, 1.0, 1.7, 1.4), "0.9,0.7,1.2"));
            // by the black hole: metal crystals on the stripped core, spikes left by ice boiling off, and the rest
            g.Add(G("Vardusk", "columns", S(Shape.Crystals, 13, 1.1, 1.6, 0.9), S(Shape.Shards, 1.0, 1.2, 0.6, 1.2), "1.25,1.05,0.85"));
            g.Add(G("Thessryn", "ice", S(Shape.Penitentes, 12, 1.3, 0.6, 1.4), S(Shape.Chips, 0.8, 1.4, 1.2, 0.8)));
            g.Add(G("Kovarre", "rock", S(Shape.Cones, 10, 0.7, 1.5, 0.8), S(Shape.Nodules, 0.9, 1.3, 0.9, 0.8), "1.15,1.2,0.75"));
            g.Add(G("Penumel", "shale", S(Shape.Arch, 14, 1.2, 1.2, 0.7), S(Shape.Pebbles, 0.9, 0.8, 0.9, 1.1), "1.2,0.95,1.2"));
            g.Add(Live("Aubrin", S(Shape.Bulbs, 13, 1.3, 0.8, 1.2), S(Shape.Sprouts, 0.8, 1.0, 1.3, 1.0), C3(150, 42, 146), C3(66, 34, 44)));
            return g.ToArray();
        }

        static ShapeSpec S(Shape kind, double size, double a, double b, double c)
        {
            return new ShapeSpec { Kind = kind, Size = size, A = a, B = b, C = c };
        }

        static int[] C3(int r, int g, int b) { return new[] { r, g, b }; }

        static Grove G(string world, string stone, ShapeSpec tall, ShapeSpec small, string tint = null)
        {
            tall.Seed = 9000 + GlowSeed(world);
            small.Seed = 19000 + GlowSeed(world);
            return new Grove { World = world, Stone = stone, Tall = tall, Small = small, Tint = tint, SmallTint = tint };
        }

        static Grove Live(string world, ShapeSpec tall, ShapeSpec small, int[] leaf, int[] bark)
        {
            Grove g = G(world, "bark", tall, small);
            g.Living = true;
            g.Leaf = leaf;
            g.Bark = bark;
            return g;
        }

        // a number from a name, the same everywhere
        static int GlowSeed(string name)
        {
            unchecked
            {
                uint h = 2166136261u;
                foreach (char c in name) h = (h ^ c) * 16777619u;
                return (int)(h & 0xFFFF);
            }
        }

        public static string ModelName(string world, bool tall, int lod)
        {
            return world + (tall ? "_tall" : "_small") + lod;       // lod 0 is the close one, as Parallax counts
        }

        // ---- the files ----
        public static void WriteModels(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (Grove g in Groves)
                for (int lod = 0; lod < 3; lod++)
                {
                    foreach (bool tall in new[] { true, false })
                    {
                        string name = ModelName(g.World, tall, lod);
                        Model m = Structures.Build(tall ? g.Tall : g.Small, 2 - lod);
                        File.WriteAllBytes(Path.Combine(folder, name + ".mu"), m.Mu(name));
                    }
                }
        }

        // one picture per living world: bark on its left half, leaf on its right
        public static byte[] Atlas(Grove g, int width, int height)
        {
            byte[] rgba = new byte[width * height * 4];
            int seed = g.Tall.Seed;
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    bool leaf = i >= width / 2;
                    double u = i / (double)width, v = j / (double)height;
                    int[] c = leaf ? g.Leaf : g.Bark;
                    // the models repeat this picture upwards, so the noise is taken round a circle: no seam
                    double cv = Math.Cos(2 * Math.PI * v), sv = Math.Sin(2 * Math.PI * v);
                    double grain = leaf ? Noise.Fbm(u * 46, cv * 3.7, sv * 3.7, 4, seed) : Noise.Fbm(u * 120, cv * 1.4, sv * 1.4, 4, seed + 1);
                    double patch = Noise.Fbm(u * 9, cv * 0.8, sv * 0.8 + 2.5, 3, seed + 2);
                    double vein = leaf ? Math.Max(0, 1 - Math.Abs(Noise.Gradient(u * 30, cv * 2.4, sv * 2.4 + 4.5, seed + 3)) * 7) : 0;
                    double k = 1 + grain * (leaf ? 0.55 : 0.9) + patch * 0.35 + vein * 0.30;
                    int o = (j * width + i) * 4;
                    rgba[o] = Clip(c[0] * k);
                    rgba[o + 1] = Clip(c[1] * k);
                    rgba[o + 2] = Clip(c[2] * k);
                    rgba[o + 3] = 40;                        // barely glossy
                }
            return rgba;
        }

        static byte Clip(double v) { return (byte)Math.Max(0, Math.Min(255, v + 0.5)); }

        // a flat normal map the way Parallax reads them: x in alpha, y in green
        public static byte[] Flat(int size)
        {
            byte[] rgba = new byte[size * size * 4];
            for (int i = 0; i < rgba.Length; i += 4) { rgba[i] = 255; rgba[i + 1] = 128; rgba[i + 2] = 255; rgba[i + 3] = 128; }
            return rgba;
        }

        public static void WriteAtlases(string folder)
        {
            Directory.CreateDirectory(folder);
            foreach (Grove g in Groves)
                if (g.Living) File.WriteAllBytes(Path.Combine(folder, g.World + ".dds"), Dds.Dxt5(Atlas(g, 512, 256), 512, 256));
            File.WriteAllBytes(Path.Combine(folder, "Flat.dds"), Dds.Dxt5(Flat(8), 8, 8));
        }

        // ---- Configs\Scatters.cfg ----
        static string N(double v) { return v.ToString("0.#####", CultureInfo.InvariantCulture); }

        public static double Radius(string world)
        {
            switch (world)
            {
                case "Calivarn": return 350000;
                case "Scorvik": return 280000;
                case "Gelumbra": return 220000;
                case "Cinerath": return 450000;
                case "Vigilorn": return 240000;
                case "Nidelle": return 500000;
            }
            foreach (PlanetSpec p in Systems.Planets) if (p.Name == world) return p.Radius;
            throw new ArgumentException("no world " + world);
        }

        // biomes where nothing stands: seas, lava, tar
        static string[] Bare(string world)
        {
            switch (world)
            {
                case "Calivarn": return new[] { "LavaSea", "Fissures" };
                case "Scorvik": return new[] { "Calderas" };
                case "Nidelle": return new[] { "Ocean", "Shore", "IceCap", "Peaks" };
            }
            foreach (PlanetSpec p in Systems.Planets)
            {
                if (p.Name != world) continue;
                if (p.Kind == "Temperate") return new[] { "Ocean", "Shore", "IceCap", "Peaks" };
                if (p.Kind == "Molten") return new[] { "LavaLakes" };
                if (p.Kind == "Carbon") return new[] { "TarPools" };
            }
            return new string[0];
        }

        static void Scatter(StringBuilder t, Grove g, bool tall)
        {
            ShapeSpec s = tall ? g.Tall : g.Small;
            bool living = g.Living;
            string texture = living ? Atlases + g.World + ".dds" : Ground + (tall ? g.Stone : g.Stone == "ice" || g.Stone == "crystal" ? g.Stone : "rock") + "_Color.dds";
            string bump = living ? Atlases + "Flat.dds" : texture.Replace("_Color.dds", "_Normal.dds");
            string tint = tall ? g.Tint : g.SmallTint;
            bool glassy = texture.Contains("crystal_"), icy = texture.Contains("ice_");
            // the ground materials average about half grey, so twice brings them back to the colour meant
            string colour = living ? "1,1,1,1" : tint != null ? tint + ",1" : "1.75,1.75,1.75,1";
            bool ground = !living && tint == null;

            // how close together they stand; the triangles they are counted per grow with the world
            double edge = Radius(g.World) * 1.02e-4, area = Math.Max(4, edge * edge * 0.5);
            double spacing = tall ? (living ? 26 : 90) : (living ? 4.5 : 7);
            double wanted = area / (spacing * spacing) * 1.8;          // the noise leaves about half the ground bare
            int population = Math.Max(1, (int)Math.Ceiling(wanted));
            double chance = Math.Min(1, wanted / population);
            double range = tall ? (living ? 1100 : 1800) : (living ? 110 : 130);
            double near = tall ? (living ? 120 : 220) : 35, mid = tall ? (living ? 380 : 650) : 75;
            bool solid = tall && !(living && (s.Kind == Shape.Ribbons || s.Kind == Shape.Fern));

            t.Append("\t\tScatter\n\t\t{\n\t\t\tname = " + (tall ? "Landmark" : "Underfoot") + "\n");
            t.Append("\t\t\tmodel = " + Models + ModelName(g.World, tall, 0) + "\n");
            t.Append("\t\t\tcollisionLevel = " + (solid ? "3" : "-1") + "\n");
            t.Append("\t\t\tOptimizations\n\t\t\t{\n\t\t\t\tfrustumCullingStartRange = " + N(tall ? 60 : 15) + "\n\t\t\t\tfrustumCullingScreenMargin = -40\n");
            t.Append("\t\t\t\tmaxRenderableObjectsLOD0 = " + (tall ? 250 : 900) + "\n\t\t\t\tmaxRenderableObjectsLOD1 = " + (tall ? 800 : 2500)
                     + "\n\t\t\t\tmaxRenderableObjectsLOD2 = " + (tall ? 2500 : 5000) + "\n\t\t\t}\n");
            t.Append("\t\t\tSubdivisionSettings\n\t\t\t{\n\t\t\t\tsubdivisionRangeMode = noSubdivision\n\t\t\t}\n");
            t.Append("\t\t\tDistributionNoise\n\t\t\t{\n\t\t\t\tnoiseType = simplexPerlin\n\t\t\t\tinverted = False\n\t\t\t\tfrequency = "
                     + N(Math.Round(1800 * Radius(g.World) / 320000.0 * (tall ? 1 : 3))) + "\n\t\t\t\toctaves = 4\n\t\t\t\tlacunarity = 2\n\t\t\t\tseed = " + (s.Seed % 997) + "\n\t\t\t}\n");
            t.Append("\t\t\tMaterial\n\t\t\t{\n\t\t\t\tshader = Custom/ParallaxInstancedSolid\n");
            t.Append("\t\t\t\t_MainTex = " + texture + "\n\t\t\t\t_BumpMap = " + bump + "\n");
            t.Append("\t\t\t\t_SpecularPower = " + (glassy ? "90" : icy ? "50" : "20") + "\n\t\t\t\t_SpecularIntensity = " + (glassy ? "0.45" : icy ? "0.2" : "0.02") + "\n");
            t.Append("\t\t\t\t_FresnelPower = " + (glassy ? "3" : "4") + "\n\t\t\t\t_EnvironmentMapFactor = " + (glassy ? "0.5" : "0.2") + "\n");
            t.Append("\t\t\t\t_BumpScale = 1\n\t\t\t\t_Hapke = " + (living ? "0.8" : "0.5") + "\n");
            t.Append("\t\t\t\t_FresnelColor = " + (glassy ? "0.35,0.4,0.5,1" : "0.05,0.05,0.05,1") + "\n");
            t.Append("\t\t\t\t_Color = " + colour + "\n\t\t\t\t_CullMode = 2\n\t\t\t\tKeywords\n\t\t\t\t{\n\t\t\t\t}\n\t\t\t}\n");
            t.Append("\t\t\tDistribution\n\t\t\t{\n\t\t\t\tseed = " + (s.Seed % 131) + "\n\t\t\t\tspawnChance = " + N(Math.Round(chance, 4)) + "\n");
            t.Append("\t\t\t\trange = " + N(range) + "\n\t\t\t\tpopulationMultiplier = " + population + "\n");
            t.Append("\t\t\t\tminScale = " + (tall ? "0.45,0.4,0.45" : "0.4,0.4,0.4") + "\n\t\t\t\tmaxScale = " + (tall ? "1.3,1.45,1.3" : "1.2,1.2,1.2") + "\n");
            t.Append("\t\t\t\tscaleRandomness = 0.7\n\t\t\t\tcutoffScale = 0.3\n\t\t\t\tsteepPower = 8\n\t\t\t\tsteepContrast = 4.5\n\t\t\t\tsteepMidpoint = 0.731\n");
            t.Append("\t\t\t\tmaxNormalDeviance = " + (living ? "0.08" : "0.12") + "\n");
            // a living world's sea is at 0, and its plants stop short of the snow
            t.Append("\t\t\t\tminAltitude = " + (living ? "8" : "-100000") + "\n\t\t\t\tmaxAltitude = " + (living ? "2200" : "1000000") + "\n");
            t.Append("\t\t\t\taltitudeFadeRange = 6\n\t\t\t\talignToTerrainNormal = " + (living && tall ? "False" : "True") + "\n\t\t\t\tcoloredByTerrain = " + (ground ? "True" : "False") + "\n");
            t.Append("\t\t\t\tLODs\n\t\t\t\t{\n");
            for (int lod = 1; lod < 3; lod++)
                t.Append("\t\t\t\t\tLOD\n\t\t\t\t\t{\n\t\t\t\t\t\tmodel = " + Models + ModelName(g.World, tall, lod) + "\n\t\t\t\t\t\trange = " + N(lod == 1 ? near : mid)
                         + "\n\t\t\t\t\t\tMaterialOverride\n\t\t\t\t\t\t{\n\t\t\t\t\t\t}\n\t\t\t\t\t}\n");
            t.Append("\t\t\t\t}\n");
            string[] bare = Bare(g.World);
            if (bare.Length > 0)
            {
                t.Append("\t\t\t\tBiomeBlacklist\n\t\t\t\t{\n");
                foreach (string b in bare) t.Append("\t\t\t\t\tname = " + b + "\n");
                t.Append("\t\t\t\t}\n");
            }
            t.Append("\t\t\t}\n\t\t}\n");
        }

        public static string Config()
        {
            StringBuilder t = new StringBuilder();
            t.Append("// Generated by texgen from src/texgen/Scatters.cs - edit that file, not this one.\n");
            t.Append("// What Parallax Continued stands on each world with ground. Nothing here loads without Parallax.\n");
            t.Append("ParallaxScatters:NEEDS[ParallaxContinued,Singularity,KopernicusExpansion]\n{\n");
            foreach (Grove g in Groves)
            {
                t.Append("\tBody\n\t{\n\t\tname = PHA_" + g.World + "\n\t\tconfigVersion = 2\n");
                Scatter(t, g, true);
                Scatter(t, g, false);
                t.Append("\t}\n");
            }
            t.Append("}\n");
            return t.ToString();
        }
    }
}
