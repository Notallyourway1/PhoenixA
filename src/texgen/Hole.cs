using System.Collections.Generic;

namespace PhoenixTex
{
    // The worlds closest to the black hole: four round Phoenix A itself, well outside its disk and clear of every star's
    // path, and the two moons of the giant among them. Only the gates of the Silver road (ModConfigs.cs) reach them.
    public static partial class Systems
    {
        public const double HoleMu = 1.32746e29;        // GM of Phoenix A (Configs\BlackHole.cfg has the same)

        // round the black hole itself, or a moon of such a world
        public static bool IsByTheHole(PlanetSpec p)
        {
            if (p.Host == "PhoenixA") return true;
            PlanetSpec host = Find(p.Host);
            return host != null && host.Host == "PhoenixA";
        }

        // their orbits lie in the plane of the disk (inclination and node as Calivarn's)
        static PlanetSpec[] HoleWorlds()
        {
            List<PlanetSpec> w = new List<PlanetSpec>();

            // 100 horizon radii out: what is left of a giant the black hole stripped bare
            w.Add(Rocky("Vardusk", "PhoenixA", "Molten", 7412, 5001, 320000, 0.75, 6000, 3.0e15, 0, 42.7, 98, 0, 0.7, 0,
                  "1.00,0.72,0.45,1", P(112, 110, 118, 255, 222, 182, 206, 92, 44, 168, 160, 156),
                  "The iron heart of a giant whose air the black hole tore away. One face always looks into the glare, the night side is kinder, and ore lies everywhere."));
            // a lump of rock and ice boiling away in the light (its tail is StellarEffects', Configs/StellarEffects.cfg)
            w.Add(Rocky("Thessryn", "PhoenixA", "Frozen", 7413, 5101, 180000, 0.14, 3500, 3.8e15, 0, 43.1, 97.6, 0, 2.9, 0,
                  "0.75,0.80,0.90,1", P(178, 170, 158, 120, 106, 98, 64, 48, 40, 232, 224, 204),
                  "A small world of rock and old ice boiling away in the glare of the disk. What it loses streams out behind it in a long pale tail."));

            // a dark giant, puffed up by the heat, with two moons
            w.Add(Giant("Ossuvar", "PhoenixA", 7414, 9.5e6, 0.9, 4.8e15, 0, 42.8, 98.3, 0, 5.2, 28000, "0.55,0.50,0.85,1",
                  5251, 14, 0.13, 1.0, "0.40,0.46,0.70,0.5", 0, 0,
                  new int[] { 8, 10, 22, 20, 24, 46, 44, 46, 76, 108, 96, 128, 10, 12, 26, 255, 172, 62, 255, 84, 24 },
                  "A dark giant swollen by the heat of the accretion disk. Its clouds tear open along the belts and the furnace below shows through.", "ember rifts"));
            w.Add(Rocky("Kovarre", "PHA_Ossuvar", "Rust", 7415, 5301, 240000, 0.30, 4200, 7.0e7, 0.003, 42.8, 98, 0, 1.4, 0,
                  "0.72,0.74,0.40,1", P(98, 102, 62, 152, 144, 80, 40, 36, 22, 190, 182, 134),
                  "A moon of olive-green stone and iron, stepped into terraces and split by deep canyons."));
            w.Add(Rocky("Penumel", "PHA_Ossuvar", "Cratered", 7416, 5401, 170000, 0.17, 2800, 1.3e8, 0.01, 42.8, 98, 0, 3.9, 0,
                  "0.82,0.66,0.86,1", P(128, 92, 150, 62, 36, 80, 200, 166, 222, 220, 236, 250),
                  "A mauve, pitted moon on the far side of Ossuvar, its old cliffs running for hundreds of kilometres."));

            // 200 horizon radii out: a living world under the disk
            w.Add(Living(Rocky("Aubrin", "PhoenixA", "Temperate", 7417, 5501, 520000, 0.85, 6000, 6.05e15, 0, 42.9, 98, 0, 1.9, 38000,
                  "0.62,0.45,0.90,1", P(26, 26, 112, 162, 40, 150, 200, 112, 100, 116, 88, 116),
                  "A living world with deep blue seas and violet forests. The black hole and its disk hang in its sky."), 0.0, 250, 238, 255, true));

            // 28 horizon radii out, inside the disk: a planet that is being torn apart (Shattered.cs), and the biggest piece it
            // has lost. Its heights count from 80 km from its middle, deep under all of its ground, most of which lies at
            // 200 km. One year of it is 45 of Kerbin's, and in that time the black hole wanders 43 degrees north and south over
            // the locked face: the wound is where it stands in a game's first years, when it moves the least.
            PlanetSpec crevane = Rocky("Crevane", "PhoenixA", "Shattered", 7418, 5601, Worlds.CrevaneCore * 1000, 0.78, Worlds.CrevaneReach * 1000,
                  8.2712e14, 0, 42.7, 98, 0, 1.40, 0,
                  "1.00,0.45,0.15,1", P(143, 149, 157, 210, 200, 192, 236, 82, 20, 255, 214, 116),
                  "A planet that has drifted into the accretion disk and is being pulled to pieces. The side that faces the black hole is gone: what glows there is its molten heart. A cloud of its own rubble keeps the worst of the heat off.");
            crevane.Ground = Worlds.CrevaneGround * 1000;
            crevane.Turned = 90;
            crevane.Width = 2048; crevane.Height = 1024;
            w.Add(crevane);
            PlanetSpec rhasken = Rocky("Rhasken", "PHA_Crevane", "Shard", 7419, 5701, Worlds.RhaskenCore * 1000, 0.035, Worlds.RhaskenReach * 1000,
                  1.05e6, 0.004, 40.5, 98, 0, 2.6, 0,
                  "0.85,0.60,0.45,1", P(146, 114, 86, 126, 82, 50, 236, 82, 20, 255, 214, 116),
                  "The biggest piece Crevane has lost so far, a splinter with sharp edges and flat faces. On one of them lies what was once open country.");
            rhasken.Width = 1024; rhasken.Height = 512;
            rhasken.Ground = Worlds.RhaskenGround * 1000;
            rhasken.Turned = 90;
            w.Add(rhasken);
            return w.ToArray();
        }
    }
}
