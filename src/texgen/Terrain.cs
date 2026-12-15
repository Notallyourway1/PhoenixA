using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PhoenixTex
{
    // Close-up terrain for Parallax Continued: fourteen tiling materials of the pack's own, and for every world with
    // ground its own four layers of them, so no two look the same underfoot. All of the noise repeats exactly across a
    // tile, so no material has an edge.
    public class TerrainStyle
    {
        public string Name;                              // the world that wears it
        public string[] Layers;                          // low, mid, high and steep ground
        public double SpecularPower, Specular, Hapke, Tiling, Bump;
    }

    public class TerrainWorld
    {
        public string Body, Style;
        public double LowStart, LowEnd, HighStart, HighEnd;     // altitudes where one layer gives way to the next
    }

    public static class Terrain
    {
        public static readonly string[] Materials =
            { "rock", "regolith", "sand", "gravel", "ice", "snow", "soil", "crust", "soot", "cracked", "columns", "shale", "crystal", "ropes" };

        // world: low, mid, high, steep
        static readonly string[] Mixes =
        {
            "Calivarn columns crust rock columns", "Scorvik ropes cracked gravel crust", "Gelumbra ice ice snow crystal",
            "Cinerath sand shale gravel shale", "Vigilorn ice cracked snow rock", "Nidelle sand soil rock shale",
            "Veshtal ropes crust regolith rock", "Ormune sand sand shale shale", "Dreval regolith gravel rock rock",
            "Thalquen ice snow ice crystal", "Cindrel soot crust snow rock", "Marwake sand cracked shale shale",
            "Ixmeru cracked ropes soot crust", "Sorvaine ice crystal snow crystal", "Tolvane regolith shale rock shale",
            "Skeldrin ice regolith ice rock", "Nemmuth gravel regolith columns columns", "Isarqe soot soot cracked crust",
            "Wyndrel sand crystal gravel crystal", "Haskel crust crystal crystal rock", "Ysmere snow ice snow ice",
            "Corvenne sand gravel cracked shale", "Maubrel sand soil shale rock", "Quenby regolith regolith gravel rock",
            "Delvaro sand cracked shale rock", "Hollin ice snow rock ice", "Kethra gravel rock regolith rock",
            "Brisael soil soil rock rock", "Oriq regolith snow gravel rock", "Lumeth sand soil gravel shale",
            "Gresk cracked sand columns columns", "Faruna cracked soil rock shale", "Nimbari snow ice ice ice",
            "Solvash sand sand cracked shale", "Irrel soil gravel shale rock", "Caddoc soot cracked regolith shale",
            "Arvund shale regolith shale rock", "Zephrine sand gravel soil rock", "Duskel cracked ice snow rock",
            "Hethrin ropes ropes cracked crust", "Skerrow ice cracked crystal rock", "Rukmar crust ropes columns columns",
            "Yselde soil soil cracked shale", "Torvik gravel ice snow rock", "Embrel soot gravel crust crust",
            "Azrik crystal crust ropes crystal", "Belune sand gravel crystal rock", "Corrim cracked soil soil shale",
            "Dathe ice gravel shale ice", "Enniv snow snow snow ice", "Voshti soot crystal crystal crystal",
            "Wenlo ice crystal cracked ice", "Ghorran soot cracked soot rock", "Nokta soot gravel crystal crust",
            "Vardusk columns crust crystal columns", "Thessryn snow ice cracked ice", "Kovarre rock cracked gravel rock",
            "Penumel regolith shale crystal shale", "Aubrin sand soil crystal rock"
        };

        public static readonly TerrainStyle[] Styles = Dress();

        static TerrainStyle[] Dress()
        {
            List<TerrainStyle> all = new List<TerrainStyle>();
            foreach (string mix in Mixes)
            {
                string[] w = mix.Split(new[] { ' ' });
                TerrainStyle s = new TerrainStyle { Name = w[0], Layers = new[] { w[1], w[2], w[3], w[4] } };
                // how it shines goes with what mostly covers it
                bool icy = w[1] == "ice" || w[1] == "snow", glassy = w[1] == "crystal" || w[2] == "crystal";
                s.SpecularPower = icy ? 12 : glassy ? 14 : 8;
                s.Specular = icy ? 0.35 : glassy ? 0.28 : 0.14;
                s.Hapke = w[1] == "sand" ? 0.75 : 0.9;
                int seed = 0;
                foreach (char c in w[0]) seed = seed * 31 + c;
                s.Tiling = Math.Round(0.022 + 0.033 * Noise.Unit(seed, 4, 4, 4), 3);
                s.Bump = Math.Round(1.0 + 0.55 * Noise.Unit(seed, 5, 5, 5), 2);
                all.Add(s);
            }
            return all.ToArray();
        }

        public static TerrainStyle Style(string name)
        {
            foreach (TerrainStyle s in Styles) if (s.Name == name) return s;
            throw new ArgumentException("no terrain style " + name);
        }

        public static IEnumerable<string> Bodies
        {
            get { foreach (TerrainStyle s in Styles) yield return "PHA_" + s.Name; }
        }
        // the six worlds written by hand (Configs\<name>.cfg): height map offset and deformity
        static readonly Dictionary<string, double[]> HandWorlds = new Dictionary<string, double[]>
        {
            { "Calivarn", new double[] { 0, 7000 } }, { "Cinerath", new double[] { 0, 8000 } },
            { "Gelumbra", new double[] { 0, 3000 } }, { "Nidelle", new double[] { -2420, 6000 } },
            { "Scorvik", new double[] { 0, 6000 } }, { "Vigilorn", new double[] { 0, 4000 } }
        };

        public static TerrainWorld World(string body)
        {
            string name = body.Substring("PHA_".Length);
            double offset = 0, deformity = 0;
            double[] hand;
            if (HandWorlds.TryGetValue(name, out hand)) { offset = hand[0]; deformity = hand[1]; }
            else
                foreach (PlanetSpec p in Systems.Planets)
                    if (p.Name == name) deformity = p.Deformity;
            if (!(deformity > 0)) throw new ArgumentException("no ground on " + body);

            TerrainWorld w = new TerrainWorld();
            w.Body = body;
            w.Style = name;
            w.LowStart = Math.Round(offset + 0.30 * deformity);
            w.LowEnd = Math.Round(offset + 0.36 * deformity);
            w.HighStart = Math.Round(offset + 0.62 * deformity);
            w.HighEnd = Math.Round(offset + 0.70 * deformity);
            if (name == "Nidelle") { w.LowStart = 60; w.LowEnd = 190; w.HighStart = 1600; w.HighEnd = 2300; }   // sea level is 0
            foreach (PlanetSpec p in Systems.Planets)
                if (p.Name == name && p.Kind == "Temperate")      // sea level is 0 there too
                {
                    w.LowStart = Math.Round(0.01 * p.Deformity); w.LowEnd = Math.Round(0.032 * p.Deformity);
                    w.HighStart = Math.Round(0.27 * p.Deformity); w.HighEnd = Math.Round(0.38 * p.Deformity);
                }
            return w;
        }

        // ---- the materials: u and v run 0..1 across one tile ----

        public static double Height(string material, double u, double v)
        {
            double f1, f2, id, h, wu, wv;
            switch (material)
            {
                case "rock":
                    wu = u + 0.035 * Fbm(u, v, 8, 3, 13);
                    wv = v + 0.035 * Fbm(u, v, 8, 3, 14);
                    h = 0.22 + 0.55 * Ridged(wu, wv, 4, 5, 11) + 0.14 * Fbm(u, v, 24, 4, 12);
                    Cells(wu, wv, 6, 15, out f1, out f2, out id);
                    h -= 0.20 * (1 - Smooth(0.0, 0.09, f2 - f1));
                    break;
                case "regolith":
                    h = 0.52 + 0.16 * Fbm(u, v, 8, 6, 21) + 0.07 * Fbm(u, v, 64, 3, 22);
                    h += Crater(u, v, 7, 23, 0.55, 0.22) + Crater(u, v, 19, 24, 0.45, 0.10);
                    Cells(u, v, 40, 25, out f1, out f2, out id);
                    if (id > 0.72) h += 0.20 * Math.Max(0, 1 - f1 / 0.32);
                    break;
                case "sand":
                    wu = Fbm(u, v, 4, 4, 31);
                    double ripple = Math.Sin(2 * Math.PI * (13 * v + 3 * u + 1.3 * wu));
                    h = 0.42 + 0.26 * (1 - Math.Pow(1 - (ripple * 0.5 + 0.5), 1.7)) + 0.05 * Fbm(u, v, 96, 2, 32);
                    break;
                case "gravel":
                    wu = u + 0.012 * Fbm(u, v, 24, 3, 43);
                    wv = v + 0.012 * Fbm(u, v, 24, 3, 44);
                    Cells(wu, wv, 18, 41, out f1, out f2, out id);
                    h = 0.18 + (0.35 + 0.4 * id) * Math.Sqrt(Math.Max(0, 1 - Square(f1 / 0.62))) + 0.08 * Fbm(u, v, 48, 3, 42);
                    break;
                case "ice":
                    wu = u + 0.02 * Fbm(u, v, 8, 4, 53);
                    wv = v + 0.02 * Fbm(u, v, 8, 4, 54);
                    h = 0.72 + 0.07 * Fbm(u, v, 6, 5, 51);
                    Cells(wu, wv, 5, 52, out f1, out f2, out id);
                    h -= 0.38 * (1 - Smooth(0.0, 0.055, f2 - f1));
                    Cells(wu, wv, 15, 55, out f1, out f2, out id);
                    h -= 0.13 * (1 - Smooth(0.0, 0.05, f2 - f1));
                    break;
                case "snow":
                    h = 0.55 + 0.30 * Fbm(u, v, 3, 4, 61) + 0.04 * Fbm(u, v, 48, 3, 62);
                    break;
                case "soil":
                    Cells(u + 0.015 * Fbm(u, v, 32, 2, 73), v + 0.015 * Fbm(u, v, 32, 2, 74), 22, 71, out f1, out f2, out id);
                    h = 0.30 + 0.30 * Math.Max(0, 1 - f1 / 0.7) * (0.4 + id) + 0.22 * Fbm(u, v, 12, 4, 72) + 0.14 * Ridged(u, v, 48, 2, 75);
                    break;
                case "crust":
                    wu = u + 0.04 * Fbm(u, v, 6, 4, 83);
                    wv = v + 0.04 * Fbm(u, v, 6, 4, 84);
                    Cells(wu, wv, 7, 81, out f1, out f2, out id);
                    h = 0.30 + 0.45 * Smooth(0.02, 0.28, f2 - f1) + 0.10 * id + 0.16 * Fbm(u, v, 20, 4, 82)
                      + 0.05 * Math.Sin(2 * Math.PI * (9 * u + 2 * Fbm(u, v, 5, 3, 85))) * Smooth(0.1, 0.3, f2 - f1);
                    break;
                case "soot":
                    h = 0.50 + 0.18 * Fbm(u, v, 6, 4, 91) + 0.16 * Fbm(u, v, 56, 3, 92);
                    break;
                case "cracked":                    // dried flats broken into curling plates
                    wu = u + 0.03 * Fbm(u, v, 8, 3, 111);
                    wv = v + 0.03 * Fbm(u, v, 8, 3, 112);
                    Cells(wu, wv, 6, 113, out f1, out f2, out id);
                    h = 0.20 + 0.45 * Smooth(0.01, 0.10, f2 - f1) + 0.12 * Math.Min(1, f1 * 1.3) + 0.06 * Fbm(u, v, 32, 3, 114);
                    Cells(wu, wv, 19, 115, out f1, out f2, out id);
                    h -= 0.10 * (1 - Smooth(0.0, 0.06, f2 - f1));
                    break;
                case "columns":                    // the tops of packed basalt columns, each at its own height
                    Cells(u + 0.006 * Fbm(u, v, 16, 2, 121), v + 0.006 * Fbm(u, v, 16, 2, 122), 9, 123, out f1, out f2, out id);
                    h = 0.22 + Smooth(0.0, 0.07, f2 - f1) * (0.30 + 0.34 * id) + 0.06 * Fbm(u, v, 32, 3, 124);
                    break;
                case "shale":                      // layered beds broken off in steps
                    wu = u + 0.05 * Fbm(u, v, 4, 4, 131);
                    wv = v + 0.07 * Fbm(u, v, 4, 4, 132);
                    double bed = wv * 11 + 0.35 * Fbm(u, v, 12, 3, 133), step = bed - Math.Floor(bed);
                    h = 0.30 + 0.34 * Smooth(0.0, 0.75, step) * (1 - Smooth(0.90, 1.0, step)) + 0.10 * Fbm(u, v, 24, 4, 134);
                    Cells(wu, wv, 7, 135, out f1, out f2, out id);
                    h -= 0.14 * (1 - Smooth(0.0, 0.05, f2 - f1));
                    break;
                case "crystal":                    // flat facets meeting at sharp edges
                    Cells(u, v, 11, 141, out f1, out f2, out id);
                    h = 0.30 + 0.62 * Math.Max(0, 0.75 - f1) * (0.6 + 0.8 * id) + 0.20 * (f2 - f1) + 0.04 * Fbm(u, v, 48, 2, 142);
                    break;
                case "ropes":                      // skin of a lava flow dragged into coils
                    wu = u + 0.11 * Fbm(u, v, 3, 3, 151);
                    wv = v + 0.11 * Fbm(u, v, 3, 3, 152);
                    double coil = Math.Sin(2 * Math.PI * (15 * wv + 3 * Math.Sin(2 * Math.PI * wu)));
                    h = 0.40 + 0.20 * Math.Sqrt(Math.Abs(coil)) + 0.16 * Fbm(u, v, 6, 4, 153) + 0.05 * Fbm(u, v, 40, 3, 154);
                    break;
                default:
                    throw new ArgumentException("no material " + material);
            }
            return Math.Max(0, Math.Min(1, h));
        }

        // colour and gloss. The planet's own map supplies most of the hue (see the influence map), so these stay muted.
        public static void Albedo(string material, double u, double v, double height, out byte r, out byte g, out byte b, out byte gloss)
        {
            double br, bg, bb;
            switch (material)
            {
                case "rock": br = 134; bg = 122; bb = 110; gloss = 42; break;
                case "regolith": br = 146; bg = 140; bb = 134; gloss = 24; break;
                case "sand": br = 184; bg = 158; bb = 120; gloss = 30; break;
                case "gravel": br = 140; bg = 130; bb = 120; gloss = 34; break;
                case "ice": br = 196; bg = 214; bb = 228; gloss = 150; break;
                case "snow": br = 226; bg = 231; bb = 240; gloss = 80; break;
                case "soil": br = 112; bg = 112; bb = 72; gloss = 20; break;
                case "crust": br = 84; bg = 72; bb = 68; gloss = 56; break;
                case "soot": br = 78; bg = 74; bb = 72; gloss = 28; break;
                case "cracked": br = 150; bg = 132; bb = 112; gloss = 26; break;
                case "columns": br = 104; bg = 100; bb = 104; gloss = 48; break;
                case "shale": br = 132; bg = 118; bb = 108; gloss = 40; break;
                case "crystal": br = 176; bg = 186; bb = 204; gloss = 170; break;
                case "ropes": br = 88; bg = 74; bb = 70; gloss = 70; break;
                default: throw new ArgumentException("no material " + material);
            }
            double shade = 0.66 + 0.66 * height;
            double grain = 11 * Fbm(u, v, 128, 2, 101);
            double patch = 0.10 * Fbm(u, v, 4, 4, 103);
            r = Clip(br * (shade + patch) + grain);
            g = Clip(bg * (shade + patch * 0.6) + grain);
            b = Clip(bb * (shade + patch * 0.3) + grain);
        }

        // how much of the material's own colour shows over the planet's colour, 0..255
        public static byte Influence(string material, double height)
        {
            double b = material == "snow" || material == "ice" || material == "crystal" ? 64
                       : material == "crust" || material == "soot" || material == "ropes" || material == "columns" ? 100 : 82;
            return Clip(b + 90 * (height - 0.5));
        }

        // slope of the relief, as a share of the tile's width
        public static double Relief(string material)
        {
            switch (material)
            {
                case "rock": return 0.060;
                case "columns": return 0.055;
                case "crystal": return 0.050;
                case "cracked": case "shale": return 0.040;
                case "ropes": return 0.030;
                case "crust": return 0.045;
                case "gravel": return 0.035;
                case "regolith": return 0.026;
                case "ice": case "soil": return 0.020;
                case "sand": return 0.016;
                default: return 0.012;
            }
        }

        // ---- noise that repeats across the tile ----

        static int Wrap(int i, int period) { int m = i % period; return m < 0 ? m + period : m; }

        static double Corner(int ix, int iy, int period, int seed, double dx, double dy)
        {
            double angle = Noise.Unit(Wrap(ix, period), Wrap(iy, period), 7, seed) * 2 * Math.PI;
            return Math.Cos(angle) * dx + Math.Sin(angle) * dy;
        }

        static double Periodic(double x, double y, int period, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            double s = fx * fx * fx * (fx * (fx * 6 - 15) + 10), t = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            double a = Corner(ix, iy, period, seed, fx, fy), b = Corner(ix + 1, iy, period, seed, fx - 1, fy);
            double c = Corner(ix, iy + 1, period, seed, fx, fy - 1), d = Corner(ix + 1, iy + 1, period, seed, fx - 1, fy - 1);
            double low = a + (b - a) * s, high = c + (d - c) * s;
            return (low + (high - low) * t) * 1.41;
        }

        // roughly -1..1
        static double Fbm(double u, double v, int period, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++, period *= 2)
            {
                sum += amp * Periodic(u * period, v * period, period, seed + o * 31);
                norm += amp;
                amp *= 0.5;
            }
            return sum / norm;
        }

        // 0..1 with sharp crests
        static double Ridged(double u, double v, int period, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++, period *= 2)
            {
                double r = 1 - Math.Abs(Periodic(u * period, v * period, period, seed + o * 57));
                sum += amp * r * r;
                norm += amp;
                amp *= 0.55;
            }
            return Math.Max(0, Math.Min(1, sum / norm));
        }

        // nearest and second nearest of one jittered point per cell, in cell widths
        static void Cells(double u, double v, int cells, int seed, out double f1, out double f2, out double id)
        {
            double px = u * cells, py = v * cells;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py);
            f1 = 9; f2 = 9; id = 0;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    int ax = cx + i, ay = cy + j, wx = Wrap(ax, cells), wy = Wrap(ay, cells);
                    double dx = ax + Noise.Unit(wx, wy, 0, seed) - px, dy = ay + Noise.Unit(wx, wy, 1, seed) - py;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < f1) { f2 = f1; f1 = d; id = Noise.Unit(wx, wy, 2, seed); }
                    else if (d < f2) f2 = d;
                }
        }

        // a bowl with a raised rim in some cells
        static double Crater(double u, double v, int cells, int seed, double chance, double depth)
        {
            double f1, f2, id;
            Cells(u, v, cells, seed, out f1, out f2, out id);
            if (id > chance) return 0;
            double radius = 0.18 + 0.30 * (id / chance), t = f1 / radius;
            if (t >= 1.5) return 0;
            double bowl = t < 1 ? -(1 - t * t) : 0;
            double rim = 0.45 * Math.Exp(-Square((t - 1) / 0.18));
            return depth * (bowl + rim) * (0.5 + radius);
        }

        static double Square(double a) { return a * a; }

        static double Smooth(double a, double b, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        static byte Clip(double v) { return (byte)Math.Max(0, Math.Min(255, v + 0.5)); }

        // ---- Configs\Parallax.cfg ----

        static string N(double v) { return v.ToString("G7", CultureInfo.InvariantCulture); }

        public static string Config()
        {
            const string Folder = "PhoenixA/Textures/PluginData/Terrain/";
            StringBuilder t = new StringBuilder();
            t.Append("// Generated by texgen from src/texgen/Terrain.cs - edit that file, not this one.\n");
            t.Append("// Parallax Continued terrain for every world with ground. Nothing here loads without Parallax.\n");
            t.Append("ParallaxTerrain:NEEDS[ParallaxContinued,Singularity,KopernicusExpansion]\n{\n");
            foreach (string body in Bodies)
            {
                TerrainWorld w = World(body);
                TerrainStyle s = Style(w.Style);
                t.Append("\tBody\n\t{\n\t\tname = " + body + "\n\t\temissive = False\n\t\tShaderProperties\n\t\t{\n");
                string[] slots = { "Low", "Mid", "High", "Steep" };
                for (int i = 0; i < 4; i++) t.Append("\t\t\t_MainTex" + slots[i] + " = " + Folder + s.Layers[i] + "_Color.dds\n");
                for (int i = 0; i < 4; i++) t.Append("\t\t\t_BumpMap" + slots[i] + " = " + Folder + s.Layers[i] + "_Normal.dds\n");
                foreach (string packed in new[] { "Influence", "Displacement", "Occlusion" })
                    t.Append("\t\t\t_" + packed + "Map = " + Folder + s.Name + "_" + packed + ".dds\n");
                string[,] numbers =
                {
                    { "_DisplacementScale", "0.25" }, { "_DisplacementOffset", "-0.5" },
                    { "_LowMidBlendStart", N(w.LowStart) }, { "_LowMidBlendEnd", N(w.LowEnd) },
                    { "_MidHighBlendStart", N(w.HighStart) }, { "_MidHighBlendEnd", N(w.HighEnd) },
                    { "_SteepPower", "8" }, { "_SteepContrast", "4" }, { "_SteepMidpoint", "0.73" },
                    { "_SpecularPower", N(s.SpecularPower) }, { "_SpecularIntensity", N(s.Specular) },
                    { "_FresnelPower", "1" }, { "_EnvironmentMapFactor", "0.1" }, { "_RefractionIntensity", "0" },
                    { "_Tiling", N(s.Tiling) }, { "_Hapke", N(s.Hapke) }, { "_BumpScale", N(s.Bump) }, { "_EmissionColor", "0,0,0,1" }
                };
                for (int i = 0; i < numbers.GetLength(0); i++) t.Append("\t\t\t" + numbers[i, 0] + " = " + numbers[i, 1] + "\n");
                t.Append("\t\t}\n\t}\n");
            }
            t.Append("}\n\n// Parallax draws on a world only with this on its terrain.\n");
            t.Append("@Kopernicus:AFTER[PhoenixA]:NEEDS[ParallaxContinued,Singularity,KopernicusExpansion]\n{\n");
            foreach (string body in Bodies)
                t.Append("\t@Body[" + body + "]\n\t{\n\t\t%PQS\n\t\t{\n\t\t\t%Mods\n\t\t\t{\n\t\t\t\tParallax\n\t\t\t\t{\n"
                       + "\t\t\t\t\tsubdivisionLevel = 7\n\t\t\t\t\tsubdivisionRadius = 700\n\t\t\t\t\torder = 999999\n"
                       + "\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n");
            t.Append("}\n");
            return t.ToString();
        }
    }
}
