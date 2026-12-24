using System;
using System.Collections.Generic;

namespace PhoenixTex
{
    // The outer cluster: twelve more stars far out from the black hole, on calm orbits, each with worlds of its own.
    // The stars themselves are placed by tools\make-stars.ps1 (same names, masses and luminosities as Systems has).
    public static partial class Systems
    {
        // palette order for the four colours of a rocky world, by kind: see Archetypes.cs
        static PlanetSpec[] OuterWorlds()
        {
            List<PlanetSpec> w = new List<PlanetSpec>();
            double au;

            // ---- PXA-A1, a white star: a scorched world and a dark hot giant with an ice moon ----
            au = Au("PHA_A1");
            w.Add(Rocky("Haskel", "PHA_A1", "Molten", 7370, 3001, 260000, 0.36, 4500, 0.45 * au, 0.03, 41, 20, 10, 1.0, 0,
                  "1.00,0.62,0.30,1", P(46, 40, 44, 255, 200, 90, 214, 72, 24, 128, 112, 104),
                  "A small black world glazed by its white sun, its night side still glowing along the cracks."));
            w.Add(Giant("Pellorin", "PHA_A1", 7371, 9.0e6, 1.8, 1.7 * au, 0.02, 41.5, 22, 200, 2.0, 34000, "0.70,0.30,0.35,1",
                  3051, 13, 0.12, 1.0, "0.66,0.52,0.45,0.5", 0, 0,
                  new int[] { 24, 10, 18, 70, 24, 36, 130, 52, 50, 214, 140, 100, 20, 10, 24, 255, 196, 140, 90, 20, 20 },
                  "A swollen giant the colour of old wine, roiling under the white sun's heat.", "great spot"));
            w.Add(Rocky("Ysmere", "PHA_Pellorin", "Frozen", 7372, 3101, 300000, 0.32, 3500, 1.6e8, 0.004, 41.5, 22, 0, 4.0, 0,
                  "0.80,0.88,0.95,1", P(138, 150, 204, 94, 104, 164, 122, 78, 94, 72, 50, 62),
                  "An ice moon locked to its dark giant, its crust cracked and refrozen a thousand times over."));

            // ---- PXA-F1, a yellow-white star: a rust world, a living ocean world and a ringed golden giant ----
            au = Au("PHA_F1");
            w.Add(Thin(Rocky("Corvenne", "PHA_F1", "Rust", 7373, 3201, 360000, 0.48, 6000, 0.6 * au, 0.05, 118, 95, 60, 2.1, 52000,
                  "0.85,0.50,0.30,1", P(150, 62, 54, 190, 108, 84, 64, 28, 30, 212, 172, 166),
                  "A warm red desert of stacked mesas under a thin, dusty sky."), 236, 208, 184));
            w.Add(Living(Rocky("Maubrel", "PHA_F1", "Temperate", 7374, 3301, 540000, 0.90, 6500, 1.05 * au, 0.02, 118.5, 96, 140, 4.2, 41000,
                  "0.35,0.75,0.65,1", P(0, 62, 124, 8, 138, 108, 220, 190, 122, 126, 118, 108),
                  "Blue seas and teal forests under a bright white sun, with air a kerbal can breathe."), 0.0, 250, 250, 248, true));
            w.Add(Giant("Ostrey", "PHA_F1", 7375, 7.0e6, 1.2, 3.2 * au, 0.03, 117.5, 94, 300, 0.7, 36000, "0.95,0.80,0.45,1",
                  3351, 17, 0.10, 0.9, "0.52,0.56,0.62,0.5", 1450, 2250,
                  new int[] { 90, 60, 30, 150, 110, 60, 206, 170, 100, 244, 226, 170, 70, 52, 40, 255, 244, 214, 130, 80, 40 },
                  "A golden giant wearing a broad ring, with one great whirlpool over its north pole.", "polar whirl"));
            w.Add(Rocky("Quenby", "PHA_Ostrey", "Cratered", 7376, 3401, 180000, 0.20, 3000, 1.1e8, 0.01, 117.5, 94, 40, 1.4, 0,
                  "0.78,0.74,0.66,1", P(206, 196, 168, 140, 130, 108, 246, 238, 218, 220, 236, 250),
                  "A small pale moon peppered with craters, shepherding the outer edge of the ring from far off."));

            // ---- PXA-F2: dunes under a thin sky, and a steel-blue giant with an ice moon ----
            au = Au("PHA_F2");
            w.Add(Thin(Rocky("Delvaro", "PHA_F2", "Dunes", 7377, 3501, 420000, 0.60, 5500, 0.75 * au, 0.04, 72, 250, 130, 4.4, 58000,
                  "0.95,0.78,0.45,1", P(206, 196, 148, 158, 142, 96, 112, 98, 74, 238, 236, 222),
                  "Pale straw-coloured dunes run for thousands of kilometres, broken by salt pans and dry canyons."), 232, 214, 188));
            w.Add(Giant("Sivrane", "PHA_F2", 7378, 5.5e6, 1.0, 2.2 * au, 0.03, 73, 252, 20, 3.0, 30000, "0.45,0.65,0.75,1",
                  3551, 14, 0.10, 0.8, "0.45,0.55,0.70,0.5", 0, 0,
                  new int[] { 30, 50, 70, 70, 110, 130, 130, 170, 180, 214, 232, 232, 30, 40, 60, 240, 250, 255, 40, 70, 100 },
                  "A steel-blue giant streaked with pale cloud.", "string of pearls"));
            w.Add(Rocky("Hollin", "PHA_Sivrane", "Frozen", 7379, 3601, 240000, 0.24, 3000, 7.0e7, 0.006, 73, 252, 0, 2.2, 0,
                  "0.65,0.75,0.95,1", P(188, 214, 232, 142, 172, 206, 130, 110, 130, 74, 70, 104),
                  "A violet-shadowed moon of ice, flexed by every turn round its giant."));

            // ---- PXA-Y1, a star like our own: a hot rock, a green world and a ringed giant with two moons ----
            au = Au("PHA_Y1");
            w.Add(Rocky("Kethra", "PHA_Y1", "Cratered", 7380, 3701, 210000, 0.26, 4000, 0.45 * au, 0.08, 160, 185, 200, 1.2, 0,
                  "0.70,0.55,0.45,1", P(74, 52, 40, 32, 22, 18, 152, 112, 88, 206, 220, 236),
                  "A brown, airless rock close in to its sun, battered and baked."));
            w.Add(Living(Rocky("Brisael", "PHA_Y1", "Temperate", 7381, 3801, 600000, 1.0, 6800, 1.0 * au, 0.015, 160.5, 186, 30, 5.1, 21600,
                  "0.40,0.70,0.40,1", P(10, 34, 80, 66, 108, 48, 176, 140, 92, 110, 98, 90),
                  "The most home-like world in the nucleus: oceans, green plains, mountains and snow."), 0.02, 250, 249, 245, true));
            w.Add(Giant("Vandrel", "PHA_Y1", 7382, 8.5e6, 1.6, 3.5 * au, 0.04, 159.5, 184, 90, 2.8, 38000, "0.90,0.70,0.55,1",
                  3851, 16, 0.085, 0.9, "0.55,0.58,0.66,0.5", 1380, 2400,
                  new int[] { 96, 56, 50, 160, 104, 80, 204, 160, 120, 240, 220, 190, 80, 60, 70, 250, 236, 220, 140, 70, 60 },
                  "A banded giant in rose and cream with the widest ring in the cluster.", "outbreak"));
            w.Add(Rocky("Oriq", "PHA_Vandrel", "Cratered", 7383, 3901, 160000, 0.17, 2800, 9.0e7, 0.003, 159.5, 184, 0, 0.5, 0,
                  "0.80,0.78,0.74,1", P(170, 186, 208, 92, 104, 130, 228, 238, 252, 220, 236, 250),
                  "A bright, scarred moon skimming just beyond the ring."));
            w.Add(Living(Rocky("Lumeth", "PHA_Vandrel", "Temperate", 7384, 4001, 330000, 0.55, 4500, 2.1e8, 0.002, 159.8, 184, 0, 3.3, 0,
                  "0.60,0.80,0.60,1", P(22, 76, 82, 142, 178, 84, 214, 190, 118, 146, 134, 120),
                  "A living moon: pale seas and sage-green land under a sky filled by a ringed giant."), -0.05, 244, 244, 240, false));

            // ---- PXA-Y2: a rust world, an olive-green world and a frozen one ----
            au = Au("PHA_Y2");
            w.Add(Thin(Rocky("Gresk", "PHA_Y2", "Rust", 7385, 4101, 300000, 0.40, 5500, 0.55 * au, 0.05, 25, 300, 280, 3.6, 47000,
                  "0.70,0.40,0.32,1", P(106, 42, 36, 148, 80, 56, 40, 20, 18, 174, 142, 122),
                  "A dark red wasteland cut by canyons deep enough to hide a mountain."), 214, 170, 150));
            w.Add(Living(Rocky("Faruna", "PHA_Y2", "Temperate", 7386, 4201, 500000, 0.82, 6000, 1.05 * au, 0.02, 25.5, 302, 40, 0.9, 30000,
                  "0.65,0.72,0.35,1", P(10, 56, 66, 136, 140, 36, 226, 190, 114, 142, 122, 96),
                  "Olive scrubland and sandy coasts round warm, deep-green seas."), -0.02, 252, 246, 236, true));
            w.Add(Rocky("Nimbari", "PHA_Y2", "Frozen", 7387, 4301, 350000, 0.42, 4000, 2.6 * au, 0.06, 26, 298, 170, 2.4, 66000,
                  "0.82,0.90,1.00,1", P(232, 240, 246, 196, 214, 236, 120, 140, 160, 90, 100, 120),
                  "A white shell of ice over a hidden sea, split by one vast chasm, with troughs winding round its pole."));

            // ---- PXA-K1, an orange star: a hazy desert, an autumn world and an olive giant with a moon ----
            au = Au("PHA_K1");
            w.Add(Thick(Rocky("Solvash", "PHA_K1", "Dunes", 7388, 4401, 450000, 0.72, 5000, 0.7 * au, 0.03, 99, 60, 340, 5.4, 64000,
                  "0.92,0.60,0.30,1", P(216, 154, 46, 174, 112, 28, 130, 86, 28, 242, 216, 148),
                  "Under a heavy orange haze lie dunes the colour of rust and glass."), 226, 168, 104));
            w.Add(Living(Rocky("Irrel", "PHA_K1", "Temperate", 7389, 4501, 520000, 0.86, 6200, 1.15 * au, 0.02, 99.5, 62, 100, 1.9, 28000,
                  "0.90,0.65,0.35,1", P(78, 46, 40, 224, 136, 18, 232, 170, 96, 136, 102, 80),
                  "A world in permanent autumn: its plants are orange and bronze under the orange sun."), 0.03, 250, 240, 228, true));
            // Morvath and Maelith get little light, or only red: brighter paint and half the haze of the others, or no bands show
            w.Add(Veiled(Giant("Morvath", "PHA_K1", 7390, 6.0e6, 1.1, 3.0 * au, 0.03, 98.5, 58, 250, 4.0, 40000, "0.55,0.65,0.30,1",
                  4551, 12, 0.11, 1.05, "0.62,0.55,0.55,0.5", 0, 0,
                  new int[] { 46, 60, 32, 104, 134, 62, 172, 196, 94, 240, 240, 176, 42, 50, 36, 250, 252, 208, 98, 112, 46 },
                  "A giant in olive and straw, its storms curling in broad dark belts.", "twin spots"), 0.03));
            w.Add(Rocky("Caddoc", "PHA_Morvath", "Carbon", 7391, 4601, 220000, 0.22, 3500, 8.0e7, 0.008, 98.5, 58, 0, 1.1, 0,
                  "0.55,0.45,0.40,1", P(86, 56, 36, 156, 116, 84, 236, 218, 188, 56, 34, 28),
                  "A sooty moon with frost gathered in its craters."));

            // ---- PXA-K2: a cratered rock, a water world and a rose-tinged ice world ----
            au = Au("PHA_K2");
            w.Add(Rocky("Arvund", "PHA_K2", "Cratered", 7392, 4701, 190000, 0.22, 3800, 0.45 * au, 0.04, 135, 150, 80, 0.9, 0,
                  "0.55,0.60,0.70,1", P(56, 60, 90, 26, 28, 50, 138, 150, 196, 214, 228, 248),
                  "A slate-grey ruin of old impacts, one face forever turned to its sun."));
            w.Add(Living(Rocky("Zephrine", "PHA_K2", "Temperate", 7393, 4801, 470000, 0.78, 5000, 1.0 * au, 0.02, 135.5, 152, 220, 3.0, 24000,
                  "0.30,0.60,0.85,1", P(4, 60, 96, 86, 132, 80, 200, 180, 130, 150, 140, 130),
                  "Almost all ocean, scattered with island chains and crossed by great storms."), 0.18, 248, 250, 252, true));
            w.Add(Rocky("Duskel", "PHA_K2", "Frozen", 7394, 4901, 300000, 0.33, 4200, 2.4 * au, 0.07, 136, 148, 310, 5.5, 72000,
                  "0.72,0.65,0.80,1", P(170, 186, 206, 126, 140, 176, 140, 104, 96, 110, 60, 50),
                  "Dim blue ice stained rose where the interior has broken through."));

            // ---- PXA-K3, an orange subgiant: a cooking world and a red-orange giant with a moon ----
            au = Au("PHA_K3");
            w.Add(Thick(Rocky("Hethrin", "PHA_K3", "Molten", 7395, 5001, 400000, 0.62, 5500, 0.35 * au, 0.03, 55, 330, 170, 2.7, 0,
                  "1.00,0.70,0.20,1", P(66, 48, 34, 255, 168, 40, 168, 60, 10, 150, 130, 96),
                  "Lava seas under a yellow sulphur sky, close beneath a star that has begun to swell."), 224, 178, 96));
            w.Add(Giant("Olvarre", "PHA_K3", 7396, 1.0e7, 2.0, 1.8 * au, 0.02, 55.5, 332, 60, 1.6, 33000, "0.90,0.45,0.20,1",
                  5051, 15, 0.125, 1.0, "0.60,0.52,0.44,0.5", 0, 0,
                  new int[] { 60, 14, 8, 130, 40, 16, 196, 92, 36, 250, 184, 100, 40, 12, 20, 255, 220, 150, 110, 30, 10 },
                  "A heavy giant banded in ember red, spotted with long-lived storms.", "chevrons"));
            w.Add(Rocky("Skerrow", "PHA_Olvarre", "Frozen", 7397, 5101, 330000, 0.38, 4000, 1.4e8, 0.005, 55.5, 332, 0, 4.8, 0,
                  "0.75,0.65,0.85,1", P(232, 218, 236, 192, 172, 210, 124, 90, 118, 100, 68, 104),
                  "A lilac ice moon, half melted on the side that faces the giant's heat."));

            // ---- PXA-M2, a flaring red dwarf: four worlds huddled close, one of them alive ----
            au = Au("PHA_M2");
            w.Add(Thick(Rocky("Rukmar", "PHA_M2", "Molten", 7398, 5201, 280000, 0.45, 4500, 0.35 * au, 0.01, 12, 210, 240, 5.9, 0,
                  "1.00,0.40,0.20,1", P(30, 24, 28, 255, 110, 40, 140, 20, 10, 92, 76, 74),
                  "Black crust and blood-red lava under a smothering sky, locked to its small sun."), 150, 96, 80));
            w.Add(Living(Rocky("Yselde", "PHA_M2", "Temperate", 7399, 5301, 450000, 0.74, 5800, 0.9 * au, 0.01, 12.3, 212, 20, 2.3, 0,
                  "0.75,0.35,0.55,1", P(64, 4, 20, 150, 6, 38, 186, 84, 56, 104, 58, 60),
                  "One face in endless red daylight: dark crimson forests drink what light there is."), 0.0, 238, 220, 214, true));
            w.Add(Rocky("Torvik", "PHA_M2", "Frozen", 7400, 5401, 320000, 0.36, 3800, 2.2 * au, 0.02, 11.8, 208, 130, 0.3, 0,
                  "0.55,0.70,0.75,1", P(136, 176, 154, 98, 136, 118, 90, 102, 76, 56, 68, 50),
                  "Dirty green-grey ice in a perpetual dusk."));
            w.Add(Rocky("Embrel", "PHA_M2", "Cratered", 7401, 5501, 170000, 0.18, 3200, 4.2 * au, 0.04, 12.5, 214, 330, 3.9, 44000,
                  "0.75,0.50,0.40,1", P(182, 134, 120, 114, 78, 76, 230, 192, 172, 230, 220, 224),
                  "A reddish cinder at the edge of its small system."));

            // ---- PXA-M3, the smallest star here: five little worlds packed as tightly as moons ----
            au = Au("PHA_M3");
            w.Add(Rocky("Azrik", "PHA_M3", "Molten", 7402, 5601, 200000, 0.30, 3800, 0.3 * au, 0.008, 150, 35, 310, 1.7, 0,
                  "1.00,0.75,0.40,1", P(22, 10, 40, 255, 232, 150, 232, 110, 40, 84, 66, 104),
                  "Squeezed by its neighbours until it glows."));
            w.Add(Thin(Rocky("Belune", "PHA_M3", "Dunes", 7403, 5701, 290000, 0.42, 4200, 0.55 * au, 0.008, 150.2, 36, 40, 4.6, 0,
                  "0.75,0.55,0.55,1", P(156, 86, 104, 108, 54, 80, 120, 70, 72, 200, 164, 176),
                  "Mauve dunes swept from the day side to the night by a thin, steady wind."), 196, 164, 160));
            w.Add(Living(Rocky("Corrim", "PHA_M3", "Temperate", 7404, 5801, 340000, 0.62, 4800, 0.95 * au, 0.006, 149.8, 34, 150, 0.4, 0,
                  "0.45,0.50,0.45,1", P(4, 24, 16, 18, 34, 20, 132, 112, 46, 82, 72, 52),
                  "Black vegetation, copper deserts and dark seas, lit by a sun the colour of a coal."), 0.06, 230, 214, 208, true));
            w.Add(Rocky("Dathe", "PHA_M3", "Frozen", 7405, 5901, 260000, 0.28, 3400, 1.8 * au, 0.007, 150.1, 33, 260, 2.9, 0,
                  "0.45,0.60,0.75,1", P(120, 150, 176, 90, 116, 150, 84, 70, 90, 50, 44, 64),
                  "A slate-blue ball of ice that rings like a bell when its neighbours pass."));
            w.Add(Rocky("Enniv", "PHA_M3", "Frozen", 7406, 6001, 130000, 0.10, 2200, 3.6 * au, 0.01, 149.6, 37, 20, 5.2, 29000,
                  "0.90,0.85,0.75,1", P(236, 232, 220, 206, 196, 176, 160, 130, 100, 132, 100, 74),
                  "The outermost and smallest: a cream-coloured snowball."));

            // ---- PXA-M4: a black world and a teal one ----
            au = Au("PHA_M4");
            w.Add(Rocky("Voshti", "PHA_M4", "Carbon", 7407, 6101, 370000, 0.55, 5200, 0.8 * au, 0.03, 88, 130, 20, 4.9, 0,
                  "0.35,0.45,0.55,1", P(10, 40, 46, 40, 98, 100, 176, 232, 222, 6, 42, 34),
                  "Blacker than coal, with pools of tar that mirror the red sun."));
            w.Add(Rocky("Wenlo", "PHA_M4", "Frozen", 7408, 6201, 410000, 0.48, 4600, 2.5 * au, 0.05, 88.5, 132, 200, 1.5, 81000,
                  "0.55,0.90,0.88,1", P(214, 244, 240, 160, 214, 214, 100, 150, 150, 60, 100, 110),
                  "Sea-green ice, split by cracks that breathe frost."));

            // ---- PXA-C1, a carbon star: soot worlds and a giant the colour of dusk ----
            au = Au("PHA_C1");
            w.Add(Thick(Rocky("Ghorran", "PHA_C1", "Carbon", 7409, 6301, 480000, 0.80, 6500, 1.2 * au, 0.04, 33, 275, 100, 3.1, 54000,
                  "0.65,0.45,0.30,1", P(82, 22, 8, 140, 48, 24, 238, 164, 96, 40, 8, 4),
                  "Soot falls like snow here, under a brown sky lit by a deep red giant star."), 150, 110, 82));
            w.Add(Veiled(Giant("Maelith", "PHA_C1", 7410, 9.0e6, 1.5, 3.0 * au, 0.03, 33.5, 277, 210, 0.2, 42000, "0.65,0.35,0.60,1",
                  6351, 19, 0.095, 1.0, "0.55,0.50,0.70,0.5", 1500, 2050,
                  new int[] { 40, 26, 56, 92, 56, 114, 170, 92, 163, 200, 126, 147, 32, 22, 48, 248, 206, 220, 116, 56, 100 },
                  "A dusky violet giant girdled by a thin ring of soot-dark ice.", "two faces"), 0.03));
            w.Add(Rocky("Nokta", "PHA_Maelith", "Carbon", 7411, 6401, 280000, 0.30, 4000, 1.5e8, 0.004, 33.5, 277, 0, 2.0, 0,
                  "0.55,0.50,0.70,1", P(52, 30, 80, 112, 80, 156, 232, 212, 252, 32, 14, 54),
                  "A dark moon dusted with the ash of its star."));

            return w.ToArray();
        }

        static PlanetSpec Giant(string name, string host, int index, double radius, double gee, double sma, double ecc, double inc,
                                double lan, double argpe, double m0, double day, string orbit, int seed, double bands, double turbulence,
                                double contrast, string wave, int ringInner, int ringOuter, int[] palette, string text, string mark)
        {
            GiantLook look = new GiantLook();
            look.Seed = seed; look.BandScale = bands; look.Turbulence = turbulence; look.Contrast = contrast; look.WaveLength = wave;
            look.RingInner = ringInner; look.RingOuter = ringOuter; look.Palette = palette; look.Mark = mark;
            return GiantSpec(name, host, index, radius, gee, sma, ecc, inc, lan, argpe, m0, day, orbit, look, text);
        }

        static PlanetSpec Veiled(PlanetSpec p, double veil) { p.Giant.Veil = veil; return p; }

        // ---- air ----
        static PlanetSpec Thin(PlanetSpec p, int r, int g, int b) { return Air(p, "Thin", r, g, b); }

        static PlanetSpec Thick(PlanetSpec p, int r, int g, int b) { return Air(p, "Thick", r, g, b); }

        // breathable air over seas: "sea" shifts the coastline (above 0 is more water)
        static PlanetSpec Living(PlanetSpec p, double sea, int r, int g, int b, bool storms)
        {
            p.Sea = sea;
            p.Storms = storms;
            return Air(p, "Breathable", r, g, b);
        }

        static PlanetSpec Air(PlanetSpec p, string air, int r, int g, int b)
        {
            p.Air = air;
            p.CloudTint = new byte[] { (byte)r, (byte)g, (byte)b };
            return p;
        }
    }
}
