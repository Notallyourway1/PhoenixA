using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace PhoenixTex
{
    // Close-up terrain for Parallax Continued: sixteen tiling materials of the pack's own, and for every world with
    // ground its own four layers of them, so no two look the same underfoot. All of the noise repeats exactly across a
    // tile, so no material has an edge.
    public class TerrainStyle
    {
        public string Name;                              // the world that wears it
        public string[] Layers;                          // low, mid, high and steep ground
        public double SpecularPower, Specular, Hapke, Tiling, Bump;
        public string Emission;                          // the colour its ground glows in, or null
    }

    public class TerrainWorld
    {
        public string Body, Style;
        public double LowStart, LowEnd, HighStart, HighEnd;     // altitudes where one layer gives way to the next
    }

    public static class Terrain
    {
        public static readonly string[] Materials =
            { "rock", "regolith", "sand", "gravel", "ice", "snow", "soil", "crust", "soot", "cracked", "columns", "shale", "crystal", "ropes", "magma", "slabs" };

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
            "Penumel regolith shale crystal shale", "Aubrin sand soil crystal rock",
            "Crevane magma crust slabs rock", "Rhasken crust slabs rock slabs"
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
                // the two that are still hot from being torn apart
                s.Emission = w[0] == "Crevane" ? "1.5,0.5,0.13" : w[0] == "Rhasken" ? "0.9,0.27,0.07" : null;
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
            // lava in the depths of the wound and the chasms, broken rock up their sides, and slabs on what is left of the old ground
            if (name == "Crevane") { w.LowStart = 17000; w.LowEnd = 30000; w.HighStart = 82000; w.HighEnd = 96000; }
            if (name == "Nidelle") { w.LowStart = 60; w.LowEnd = 190; w.HighStart = 1600; w.HighEnd = 2300; }   // sea level is 0
            foreach (PlanetSpec p in Systems.Planets)
                if (p.Name == name && p.Kind == "Temperate")      // sea level is 0 there too
                {
                    w.LowStart = Math.Round(0.01 * p.Deformity); w.LowEnd = Math.Round(0.032 * p.Deformity);
                    w.HighStart = Math.Round(0.27 * p.Deformity); w.HighEnd = Math.Round(0.38 * p.Deformity);
                }
            return w;
        }

        // the ways the cracks in the ice run: whole numbers of times across the tile and up it, so each meets itself again
        static readonly int[,] Cracks = { { 1, 2 }, { 2, -1 }, { 3, 1 }, { 1, -3 }, { 4, 3 }, { -2, 5 } };

        // ---- the materials: u and v run 0..1 across one tile ----

        public static double Height(string material, double u, double v)
        {
            double f1, f2, id, h, wu, wv, edge, tip;
            switch (material)
            {
                case "rock":                       // bedrock split along its joints into blocks, each tipped its own way
                    wu = u + 0.020 * Fbm(u, v, 6, 3, 13);
                    wv = v + 0.020 * Fbm(u, v, 6, 3, 14);
                    Plates(wu, wv, 5, 15, out f1, out edge, out id, out tip);
                    h = 0.12 + 0.42 * id + 0.50 * tip;
                    Plates(wu + 0.3, wv + 0.1, 13, 16, out f1, out edge, out id, out tip);
                    h += 0.14 * id + 0.26 * tip + 0.10 * Ridged(wu, wv, 6, 5, 11) + 0.07 * Fbm(u, v, 40, 3, 12);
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
                case "ice":                        // old ice, scooped by the wind and crossed by long healed cracks
                    wu = u + 0.03 * Fbm(u, v, 5, 3, 53);
                    wv = v + 0.03 * Fbm(u, v, 5, 3, 54);
                    Cells(wu, wv, 9, 52, out f1, out f2, out id);
                    h = 0.40 + 0.44 * Math.Min(1, f1 * f1) + 0.14 * Fbm(u, v, 3, 4, 51);
                    for (int k = 0; k < 6; k++)        // long, nearly straight and healed in places: two wide ones, and hairs
                    {
                        double way = Cracks[k, 0] * u + Cracks[k, 1] * v + 0.09 * Fbm(u, v, 3, 5, 55 + 9 * k) + 0.31 * k;
                        double line = Math.Abs(way - Math.Round(way)) / Math.Sqrt(Cracks[k, 0] * Cracks[k, 0] + Cracks[k, 1] * Cracks[k, 1]);
                        // run on without a break they made a net, the same in every repeat
                        double open = Smooth(-0.02, 0.30, Fbm(u, v, 3, 3, 151 + 9 * k));
                        h += open * (k < 2 ? 0.06 * Smooth(0.032, 0.012, line) - 0.17 * Smooth(0.009, 0.002, line) : -0.13 * Smooth(0.005, 0.0, line));
                    }
                    break;
                case "snow":                       // cut by the wind into long tongues, steep at the head and thin at the tail
                    wu = u + 0.05 * Fbm(u, v, 3, 3, 63);
                    wv = v + 0.04 * Fbm(u, v, 3, 3, 64);
                    h = 0.30 + 0.20 * Fbm(u, v, 3, 3, 61);
                    for (int k = 0; k < 2; k++)
                    {
                        double tongue = Stretched(wu + 0.23 * k, wv + 0.41 * k, 3 + 3 * k, 12 + 11 * k, 2, 65 + 7 * k);
                        h += (k == 0 ? 0.26 : 0.13) * Smooth(-0.05, 0.12, tongue) * (1 - 0.55 * Smooth(0.12, 0.85, tongue));
                    }
                    h += 0.03 * Stretched(u, v, 24, 90, 2, 62) + 0.02 * Fbm(u, v, 128, 2, 66);
                    break;
                case "soil":
                    Cells(u + 0.015 * Fbm(u, v, 32, 2, 73), v + 0.015 * Fbm(u, v, 32, 2, 74), 22, 71, out f1, out f2, out id);
                    h = 0.30 + 0.30 * Math.Max(0, 1 - f1 / 0.7) * (0.4 + id) + 0.22 * Fbm(u, v, 12, 4, 72) + 0.14 * Ridged(u, v, 48, 2, 75);
                    break;
                case "crust":                      // cooled scum of lava, full of burst bubbles
                    wu = u + 0.022 * Fbm(u, v, 14, 4, 83);
                    wv = v + 0.022 * Fbm(u, v, 14, 4, 84);
                    h = 0.66 + 0.16 * Fbm(u, v, 4, 5, 82) + 0.10 * Ridged(wu, wv, 12, 3, 85);
                    h -= Math.Max(Math.Max(Bubble(wu, wv, 7, 81, 0.62, 0.46), Bubble(wu + 0.13, wv + 0.29, 13, 86, 0.95, 0.38)), Math.Max(Bubble(wu, wv, 24, 87, 0.95, 0.26), Bubble(wu, wv, 47, 88, 0.9, 0.16)));
                    break;
                case "soot":                       // soft drifts of dust with clinker sticking out
                    wu = u + 0.06 * Fbm(u, v, 3, 3, 93);
                    wv = v + 0.06 * Fbm(u, v, 3, 3, 94);
                    double drift = 5 * wv + 2 * wu + 0.8 * Fbm(u, v, 4, 3, 95), lee = drift - Math.Floor(drift);
                    h = 0.24 + 0.17 * Smooth(0.0, 0.78, lee) * (1 - Smooth(0.80, 1.0, lee)) + 0.16 * Fbm(u, v, 5, 4, 91) + 0.05 * Stretched(wu, wv, 10, 44, 3, 92);
                    double lump = Facets(u, v, 11, 96, 2.3, 0.6) - 0.36;
                    if (lump > 0) h = Math.Max(h, 0.18 + 1.1 * lump);
                    h = Math.Max(h, 0.16 + 0.5 * Facets(u, v, 37, 97, 2.6, 0.30)) + 0.04 * Fbm(u, v, 90, 2, 98);
                    break;
                case "cracked":                    // dried flats: plates curling up at their edges, cracked again across
                    wu = u + 0.03 * Fbm(u, v, 8, 3, 111);
                    wv = v + 0.03 * Fbm(u, v, 8, 3, 112);
                    Plates(wu, wv, 6, 113, out f1, out edge, out id, out tip);
                    h = 0.16 + Smooth(0.015, 0.05, edge) * (0.34 + 0.22 * (1 - Smooth(0.04, 0.34, edge)) + 0.08 * id) + 0.06 * Fbm(u, v, 32, 3, 114);
                    Plates(wu, wv, 17, 115, out f1, out edge, out id, out tip);
                    if (id > 0.35) h -= 0.10 * (1 - Smooth(0.0, 0.05, edge));
                    break;
                case "columns":                    // the six-sided tops of packed basalt columns, each broken off at its own height
                    Hexes(u + 0.004 * Fbm(u, v, 12, 2, 121), v + 0.004 * Fbm(u, v, 12, 2, 122), 10, 12, 123, out f1, out edge, out id, out tip);
                    h = 0.14 + Smooth(0.0, 0.045, edge) * (0.12 + 0.52 * id + 0.13 * tip - 0.12 * Math.Min(1, f1 * f1 * 2.5)) + 0.05 * Fbm(u, v, 32, 3, 124);
                    break;
                case "shale":                      // layered beds broken off in steps
                    wu = u + 0.05 * Fbm(u, v, 4, 4, 131);
                    wv = v + 0.07 * Fbm(u, v, 4, 4, 132);
                    double bed = wv * 11 + 0.35 * Fbm(u, v, 12, 3, 133), step = bed - Math.Floor(bed);
                    h = 0.30 + 0.34 * Smooth(0.0, 0.75, step) * (1 - Smooth(0.90, 1.0, step)) + 0.10 * Fbm(u, v, 24, 4, 134);
                    Cells(wu, wv, 7, 135, out f1, out f2, out id);
                    h -= 0.14 * (1 - Smooth(0.0, 0.05, f2 - f1));
                    break;
                case "crystal":                    // grown over with crystals: flat faces meeting at sharp edges
                    h = Math.Max(Facets(u, v, 5, 141, 1.9, 1.0), 0.72 * Facets(u, v, 12, 143, 2.1, 0.9));
                    h = 0.05 + 0.90 * h + 0.012 * Fbm(u, v, 64, 2, 142);
                    break;
                case "ropes":                      // skin of a lava flow dragged into coils
                    wu = u + 0.11 * Fbm(u, v, 3, 3, 151);
                    wv = v + 0.11 * Fbm(u, v, 3, 3, 152);
                    double coil = Math.Sin(2 * Math.PI * (15 * wv + 3 * Math.Sin(2 * Math.PI * wu)));
                    h = 0.40 + 0.20 * Math.Sqrt(Math.Abs(coil)) + 0.16 * Fbm(u, v, 6, 4, 153) + 0.05 * Fbm(u, v, 40, 3, 154);
                    break;
                case "magma":                      // the skin on lava: rafts that drift apart, wrinkled where they were pushed together
                    wu = u + 0.035 * Fbm(u, v, 5, 4, 161);
                    wv = v + 0.035 * Fbm(u, v, 5, 4, 162);
                    Plates(wu, wv, 5, 163, out f1, out edge, out id, out tip);
                    double wrinkle = Math.Sin(2 * Math.PI * (9 * wu + 4 * wv + 1.6 * Fbm(u, v, 3, 3, 164) + 3 * id));
                    // some have drifted well apart, some still touch
                    double apart = 0.35 + 1.5 * Smooth(-0.30, 0.40, Fbm(u, v, 3, 3, 167));
                    edge /= apart;
                    h = 0.10 + Smooth(0.012, 0.075, edge) * (0.40 + 0.20 * id + 0.05 * wrinkle) + 0.12 * Fbm(u, v, 16, 4, 165) * Smooth(0.02, 0.09, edge);
                    Plates(wu + 0.2, wv + 0.4, 14, 166, out f1, out edge, out id, out tip);
                    if (id > 0.45) h = Math.Min(h, 0.16 + Smooth(0.0, 0.035, edge));
                    break;
                case "slabs":                      // ground broken into slabs, each tipped and sunk its own way, with open seams between
                    wu = u + 0.012 * Fbm(u, v, 7, 4, 171);
                    wv = v + 0.012 * Fbm(u, v, 7, 4, 172);
                    Plates(wu, wv, 4, 173, out f1, out edge, out id, out tip);
                    double lying = 0.20 + 0.30 * id + 0.62 * tip;
                    h = Math.Max(0.05 + 0.10 * Fbm(u, v, 30, 3, 174), lying * Smooth(0.006, 0.022, edge)) + 0.05 * Fbm(u, v, 20, 5, 175);
                    Plates(wu + 0.5, wv + 0.3, 9, 176, out f1, out edge, out id, out tip);
                    h += 0.10 * tip - 0.13 * (1 - Smooth(0.0, 0.016, edge)) * (id > 0.4 ? 1 : 0);
                    break;
                default:
                    throw new ArgumentException("no material " + material);
            }
            return Math.Max(0, Math.Min(1, h));
        }

        // colour and gloss. The planet's own map supplies most of the hue (see the influence map), so these stay muted.
        // None is near white: the star lights this on top of the world's map, and pale ground on a pale world burnt out to a blank.
        public static void Albedo(string material, double u, double v, double height, out byte r, out byte g, out byte b, out byte gloss)
        {
            double br, bg, bb;
            switch (material)
            {
                case "rock": br = 134; bg = 122; bb = 110; gloss = 42; break;
                case "regolith": br = 146; bg = 140; bb = 134; gloss = 24; break;
                case "sand": br = 184; bg = 158; bb = 120; gloss = 30; break;
                case "gravel": br = 140; bg = 130; bb = 120; gloss = 34; break;
                case "ice": br = 133; bg = 145; bb = 155; gloss = 150; break;
                case "snow": br = 176; bg = 180; bb = 187; gloss = 80; break;
                case "soil": br = 112; bg = 112; bb = 72; gloss = 20; break;
                case "crust": br = 84; bg = 72; bb = 68; gloss = 56; break;
                case "soot": br = 78; bg = 74; bb = 72; gloss = 28; break;
                case "cracked": br = 150; bg = 132; bb = 112; gloss = 26; break;
                case "columns": br = 104; bg = 100; bb = 104; gloss = 48; break;
                case "shale": br = 132; bg = 118; bb = 108; gloss = 40; break;
                case "crystal": br = 127; bg = 134; bb = 147; gloss = 170; break;
                case "magma": br = 74; bg = 62; bb = 58; gloss = 60; break;
                case "slabs": br = 128; bg = 114; bb = 102; gloss = 36; break;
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

        // How much of a hot material glows here, 0..1: the lava between the rafts, the bottoms of burst bubbles, and some of the
        // seams between slabs. What is never hot does not.
        public static double Glow(string material, double u, double v, double height)
        {
            switch (material)
            {
                case "magma": return Math.Min(1, Smooth(0.36, 0.10, height) + 0.10 * Smooth(-0.1, 0.4, Fbm(u, v, 4, 4, 181)));
                case "crust": return 0.85 * Smooth(0.44, 0.20, height) * Smooth(-0.12, 0.22, Fbm(u, v, 3, 3, 182));
                case "slabs": return 0.90 * Smooth(0.15, 0.03, height) * Smooth(-0.05, 0.25, Fbm(u, v, 2, 3, 183));
            }
            return 0;
        }

        // worn by a world whose ground glows: its dents go into a file that has the glow beside them
        public static bool Glows(string material)
        {
            foreach (TerrainStyle s in Styles) if (s.Emission != null && Array.IndexOf(s.Layers, material) >= 0) return true;
            return false;
        }

        // how much of the material's own colour shows over the planet's colour, 0..255
        public static byte Influence(string material, double height)
        {
            double b = material == "snow" || material == "ice" || material == "crystal" ? 64
                       : material == "crust" || material == "soot" || material == "ropes" || material == "columns" || material == "magma" ? 100 : 82;
            return Clip(b + 90 * (height - 0.5));
        }

        // slope of the relief, as a share of the tile's width
        public static double Relief(string material)
        {
            switch (material)
            {
                case "rock": return 0.045;
                case "columns": return 0.040;
                case "crystal": return 0.060;
                case "cracked": case "shale": return 0.040;
                case "ropes": return 0.030;
                case "crust": return 0.045;
                case "magma": return 0.036;
                case "slabs": return 0.055;
                case "gravel": return 0.035;
                case "regolith": return 0.026;
                case "soil": return 0.020;
                case "ice": case "snow": return 0.024;
                case "soot": return 0.030;
                case "sand": return 0.016;
                default: return 0.012;
            }
        }

        // ---- noise that repeats across the tile ----

        internal static int Wrap(int i, int period) { int m = i % period; return m < 0 ? m + period : m; }

        static double Corner(int ix, int iy, int across, int up, int seed, double dx, double dy)
        {
            double angle = Noise.Unit(Wrap(ix, across), Wrap(iy, up), 7, seed) * 2 * Math.PI;
            return Math.Cos(angle) * dx + Math.Sin(angle) * dy;
        }

        static double Periodic(double x, double y, int period, int seed) { return Periodic(x, y, period, period, seed); }

        static double Periodic(double x, double y, int across, int up, int seed)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
            double fx = x - ix, fy = y - iy;
            double s = fx * fx * fx * (fx * (fx * 6 - 15) + 10), t = fy * fy * fy * (fy * (fy * 6 - 15) + 10);
            double a = Corner(ix, iy, across, up, seed, fx, fy), b = Corner(ix + 1, iy, across, up, seed, fx - 1, fy);
            double c = Corner(ix, iy + 1, across, up, seed, fx, fy - 1), d = Corner(ix + 1, iy + 1, across, up, seed, fx - 1, fy - 1);
            double low = a + (b - a) * s, high = c + (d - c) * s;
            return (low + (high - low) * t) * 1.41;
        }

        // roughly -1..1
        internal static double Fbm(double u, double v, int period, int octaves, int seed)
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

        // like Fbm, but drawn out: so many waves across the tile and so many up it
        internal static double Stretched(double u, double v, int across, int up, int octaves, int seed)
        {
            double sum = 0, amp = 1, norm = 0;
            for (int o = 0; o < octaves; o++, across *= 2, up *= 2)
            {
                sum += amp * Periodic(u * across, v * up, across, up, seed + o * 31);
                norm += amp;
                amp *= 0.5;
            }
            return sum / norm;
        }

        // Plates that meet along straight edges, one to a cell. f1: how far the plate's middle is; edge: how far its nearest
        // edge is (a true distance, so a crack drawn along it is as wide everywhere); id: a number of its own;
        // tip: how high this point stands on it, each plate being tipped its own way, about -0.5..0.5.
        internal static void Plates(double u, double v, int cells, int seed, out double f1, out double edge, out double id, out double tip)
        {
            Plates(u, v, cells, cells, 0, 1, seed, out f1, out edge, out id, out tip);
        }

        internal static void Plates(double u, double v, int cells, int seed, out double f1, out double edge, out double id)
        {
            double tip;
            Plates(u, v, cells, cells, 0, 1, seed, out f1, out edge, out id, out tip);
        }

        // the same with the middles on a honeycomb, moved only a little: six-sided plates. Rows has to be even.
        static void Hexes(double u, double v, int cells, int rows, int seed, out double f1, out double edge, out double id, out double tip)
        {
            Plates(u, v, cells, rows, 0.5, 0.42, seed, out f1, out edge, out id, out tip);
        }

        static void Plates(double u, double v, int cells, int rows, double shift, double loose, int seed, out double f1, out double edge, out double id, out double tip)
        {
            double px = u * cells, py = v * rows, tall = cells / (double)rows;
            int cy = (int)Math.Floor(py), cx = (int)Math.Floor(px);
            f1 = 1e9; id = 0; tip = 0;
            double ax = 0, ay = 0;
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    double dx, dy;
                    int wx, wy;
                    Point(cx + i, cy + j, cells, rows, shift, loose, seed, px, py, tall, out dx, out dy, out wx, out wy);
                    double d = dx * dx + dy * dy;
                    if (d >= f1) continue;
                    f1 = d; ax = dx; ay = dy;
                    id = Noise.Unit(wx, wy, 2, seed);
                    double a = 2 * Math.PI * Noise.Unit(wx, wy, 3, seed);
                    tip = -(Math.Cos(a) * dx + Math.Sin(a) * dy) * (0.4 + 0.6 * Noise.Unit(wx, wy, 4, seed));
                }
            edge = 1e9;
            for (int j = -3; j <= 3; j++)
                for (int i = -3; i <= 3; i++)
                {
                    double dx, dy;
                    int wx, wy;
                    Point(cx + i, cy + j, cells, rows, shift, loose, seed, px, py, tall, out dx, out dy, out wx, out wy);
                    double ox = dx - ax, oy = dy - ay, apart = Math.Sqrt(ox * ox + oy * oy);
                    if (apart < 1e-9) continue;
                    edge = Math.Min(edge, ((ax + dx) * ox + (ay + dy) * oy) / (2 * apart));
                }
            f1 = Math.Sqrt(f1);
        }

        // one plate's middle, from the point asked about, in cell widths
        static void Point(int x, int y, int cells, int rows, double shift, double loose, int seed, double px, double py, double tall, out double dx, out double dy, out int wx, out int wy)
        {
            wx = Wrap(x, cells); wy = Wrap(y, rows);
            dx = x + 0.5 + loose * (Noise.Unit(wx, wy, 0, seed) - 0.5) + ((wy & 1) == 1 ? shift : 0) - px;
            dy = (y + 0.5 + loose * (Noise.Unit(wx, wy, 1, seed) - 0.5) - py) * tall;
        }

        // Crystals standing at all angles through one another: each a point with three to six flat sides, and the
        // highest side is the ground. About 0..1. share: how many of the cells have one.
        internal static double Facets(double u, double v, int cells, int seed, double steep, double share)
        {
            double px = u * cells, py = v * cells, top = 0;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py);
            for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    int wx = Wrap(cx + i, cells), wy = Wrap(cy + j, cells);
                    if (Noise.Unit(wx, wy, 5, seed) > share) continue;
                    double dx = px - (cx + i + Noise.Unit(wx, wy, 0, seed)), dy = py - (cy + j + Noise.Unit(wx, wy, 1, seed));
                    double a = 2 * Math.PI * Noise.Unit(wx, wy, 2, seed), peak = 0.45 + 0.55 * Noise.Unit(wx, wy, 3, seed), stretch = 1 + 0.7 * Noise.Unit(wx, wy, 4, seed);
                    double along = (dx * Math.Cos(a) + dy * Math.Sin(a)) / stretch, across = -dx * Math.Sin(a) + dy * Math.Cos(a), down = 0;
                    int sides = 3 + (int)(3.99 * Noise.Unit(wx, wy, 6, seed));
                    for (int k = 0; k < sides; k++)
                    {
                        double b = 2 * Math.PI * k / sides, slope = 0.75 + 0.65 * Noise.Unit(wx * 7 + k, wy, 7, seed);
                        down = Math.Max(down, (Math.Cos(b) * along + Math.Sin(b) * across) * slope);
                    }
                    double here = peak - down * steep;
                    // some are broken off flat, at a slant
                    if (Noise.Unit(wx, wy, 8, seed) > 0.6) here = Math.Min(here, peak * 0.62 + 0.25 * along);
                    top = Math.Max(top, here);
                }
            return Math.Min(1, top);
        }

        // a bubble that burst: how deep its hole is here, with steep sides and a round floor
        static double Bubble(double u, double v, int cells, int seed, double chance, double depth)
        {
            double f1, f2, id;
            Cells(u, v, cells, seed, out f1, out f2, out id);
            if (id > chance) return 0;
            // never so wide that it is cut off where the next cell's begins
            double t = f1 / Math.Min(0.20 + 0.30 * (id / chance), Math.Max(0.05, (f1 + f2) / 2 * 0.90));
            return t >= 1 ? 0 : depth * (0.55 * (1 - Smooth(0.80, 1.0, t)) + 0.45 * (1 - t * t));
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
        internal static void Cells(double u, double v, int cells, int seed, out double f1, out double f2, out double id)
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

        internal static double Smooth(double a, double b, double x)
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
                t.Append("\tBody\n\t{\n\t\tname = " + body + "\n\t\temissive = " + (s.Emission != null) + "\n\t\tShaderProperties\n\t\t{\n");
                string[] slots = { "Low", "Mid", "High", "Steep" };
                for (int i = 0; i < 4; i++) t.Append("\t\t\t_MainTex" + slots[i] + " = " + Folder + s.Layers[i] + "_Color.dds\n");
                for (int i = 0; i < 4; i++) t.Append("\t\t\t_BumpMap" + slots[i] + " = " + Folder + s.Layers[i] + (s.Emission != null ? "_Embers" : "_Normal") + ".dds\n");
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
                    { "_Tiling", N(s.Tiling) }, { "_Hapke", N(s.Hapke) }, { "_BumpScale", N(s.Bump) }, { "_EmissionColor", (s.Emission ?? "0,0,0") + ",1" }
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
