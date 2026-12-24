using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace PhoenixTex
{
    // Look of a banded giant: seven colours (dark, low, mid, light, polar, storm eye, storm ring) as r,g,b triples.
    public class GiantLook
    {
        public int Seed;
        public int[] Palette;
        public double BandScale = 17, Turbulence = 0.085, Contrast = 1;
        public string Mark = "";             // the one thing in its sky no other giant has (Giants.cs)
        public string WaveLength = "0.47,0.60,0.72,0.5";     // colour of its sky
        public double Veil = 0.06;           // how much haze lies over its bands seen from orbit (Scatterer's exposure)
        public int RingInner, RingOuter;   // thousandths of the radius; 0: no ring
        internal volatile object Built;      // its weather, made once from the seed (Giants.cs)
    }

    public class PlanetSpec
    {
        public string Name, Host, Kind, Text, OrbitColour;
        public int Index, Seed, Width, Height;
        public double Radius, Gee, Deformity, Sma, Ecc, Inc, Lan, ArgPe, M0;
        public double Day;                 // seconds; 0 means tidally locked
        public int[] Palette;              // four colours (rocky kinds) as r,g,b triples
        public GiantLook Giant;            // banded giants only
        public string Air;                 // null: none. "Thin", "Thick" or "Breathable"
        public double Sea;                 // living worlds: above 0 raises the sea
        public bool Storms;                // lightning in the clouds
        public byte[] CloudTint;           // r,g,b of its cloud and haze
        // Metres from the middle to where most of the ground lies, for a world so torn that its deepest ground is far under the
        // rest: its radius, where the game counts heights from, is under the deepest (0: the ground lies about at the radius)
        public double Ground;
        public double Turned;              // degrees it is turned at the start of a game
    }

    // The worlds that circle some of the nucleus stars, and the config that places them. This is the one
    // place they are defined: tools\make-stars.ps1 sets the host stars, texgen writes Configs\Planets.cfg
    // and every map from what is here.
    public static partial class Systems
    {
        const double SunMu = 1.32746e18;       // GM of one Sun at the pack's 1:100 mass scale
        const double Gee = 9.80665;

        // host stars: mass in Suns and luminosity in Suns (tools\make-stars.ps1 has the same numbers)
        public static readonly Dictionary<string, double> StarMasses = new Dictionary<string, double>
        {
            { "PHA_S5", 3.5 }, { "PHA_R1", 1.5 }, { "PHA_R2", 1.2 }, { "PHA_R3", 1.5 }, { "PHA_W1", 0.6 }, { "PHA_P1", 1.4 },
            { "PHA_A1", 2.1 }, { "PHA_F1", 1.4 }, { "PHA_F2", 1.25 }, { "PHA_Y1", 1.0 }, { "PHA_Y2", 0.92 }, { "PHA_K1", 0.78 },
            { "PHA_K2", 0.68 }, { "PHA_K3", 1.6 }, { "PHA_M2", 0.4 }, { "PHA_M3", 0.12 }, { "PHA_M4", 0.25 }, { "PHA_C1", 2.0 }
        };
        public static readonly Dictionary<string, double> StarLuminosity = new Dictionary<string, double>
        {
            { "PHA_S5", 200 }, { "PHA_R1", 300 }, { "PHA_R2", 2000 }, { "PHA_R3", 8000 }, { "PHA_W1", 0.01 }, { "PHA_P1", 0.4 },
            { "PHA_A1", 22 }, { "PHA_F1", 3.2 }, { "PHA_F2", 2.1 }, { "PHA_Y1", 1.0 }, { "PHA_Y2", 0.75 }, { "PHA_K1", 0.36 },
            { "PHA_K2", 0.2 }, { "PHA_K3", 14 }, { "PHA_M2", 0.025 }, { "PHA_M3", 0.004 }, { "PHA_M4", 0.011 }, { "PHA_C1", 5000 }
        };

        // distance at which a star lights a world like Kerbol lights Kerbin (same rule as the star configs)
        public static double Au(string star)
        {
            return 1.36e10 * Math.Sqrt(Math.Max(StarLuminosity[star], 0.01));
        }

        static int[] P(params int[] v) { return v; }

        static PlanetSpec Rocky(string name, string host, string kind, int index, int seed, double radius, double gee, double deformity,
                                double sma, double ecc, double inc, double lan, double argpe, double m0, double day,
                                string orbit, int[] palette, string text)
        {
            PlanetSpec p = new PlanetSpec();
            p.Name = name; p.Host = host; p.Kind = kind; p.Index = index; p.Seed = seed;
            p.Radius = radius; p.Gee = gee; p.Deformity = deformity;
            p.Sma = sma; p.Ecc = ecc; p.Inc = inc; p.Lan = lan; p.ArgPe = argpe; p.M0 = m0; p.Day = day;
            p.OrbitColour = orbit; p.Palette = palette; p.Text = text;
            p.Width = radius >= 200000 ? 1024 : 512;
            p.Height = p.Width / 2;
            return p;
        }

        static PlanetSpec GiantSpec(string name, string host, int index, double radius, double gee, double sma, double ecc, double inc,
                                double lan, double argpe, double m0, double day, string orbit, GiantLook look, string text)
        {
            PlanetSpec p = Rocky(name, host, "Giant", index, look.Seed, radius, gee, 0, sma, ecc, inc, lan, argpe, m0, day, orbit, null, text);
            p.Giant = look;
            p.Width = 2048; p.Height = 1024;
            return p;
        }

        // the worlds of the first cluster stars (below), of the twelve outer ones (Outer.cs) and of the black hole (Hole.cs)
        public static readonly PlanetSpec[] Planets = Join(InnerWorlds(), OuterWorlds(), HoleWorlds());

        static PlanetSpec[] Join(params PlanetSpec[][] groups)
        {
            List<PlanetSpec> all = new List<PlanetSpec>();
            foreach (PlanetSpec[] g in groups) all.AddRange(g);
            return all.ToArray();
        }

        static PlanetSpec[] InnerWorlds()
        {
            return new PlanetSpec[]
        {
            // ---- PXA-R1, an old orange giant: a scorched world, a dune world, a giant with a moon ----
            Rocky("Veshtal", "PHA_R1", "Molten", 7335, 1101, 420000, 0.55, 6000, 0.5 * Au("PHA_R1"), 0.04, 14.2, 120, 40, 1.1, 0,
                  "1.00,0.55,0.15,1", P(38, 30, 34, 255, 176, 60, 196, 52, 14, 116, 104, 98),
                  "A world so close to its swollen sun that the day side has melted. Rivers of lava run between plates of black crust, and one face always looks at the star."),
            Rocky("Ormune", "PHA_R1", "Dunes", 7336, 1201, 520000, 0.80, 7000, 1.25 * Au("PHA_R1"), 0.06, 13.8, 124, 210, 4.0, 61000,
                  "0.86,0.66,0.38,1", P(214, 174, 104, 166, 118, 70, 190, 100, 60, 236, 228, 206),
                  "Sand seas combed into ridges by a wind that never stops, salt pans in the lowest ground and red mesas standing out of the dunes."),
            GiantSpec("Quillara", "PHA_R1", 7337, 1.1e7, 1.15, 4.3 * Au("PHA_R1"), 0.03, 14.5, 118, 95, 2.2, 31000, "0.30,0.62,0.62,1",
                  new GiantLook { Seed = 1251, Mark = "festoons", BandScale = 15, Turbulence = 0.108, Contrast = 1, WaveLength = "0.50,0.62,0.74,0.5",
                      Palette = P(10, 40, 60, 24, 90, 104, 60, 150, 150, 226, 232, 206, 22, 34, 64, 250, 244, 196, 60, 40, 110) },
                  "A giant banded in teal and cream, with violet storms that circle for centuries. A dusty moon orbits it."),
            Rocky("Dreval", "PHA_Quillara", "Cratered", 7338, 1301, 230000, 0.28, 4500, 9.5e7, 0.01, 15.0, 80, 0, 0.6, 0,
                  "0.70,0.70,0.68,1", P(132, 122, 108, 66, 60, 66, 210, 204, 190, 214, 232, 246),
                  "A grey, airless moon with dark basins and a thick layer of craters, always showing one face to Quillara."),

            // ---- PXA-R2, a red giant: an ice world and an ice giant ----
            Rocky("Thalquen", "PHA_R2", "Frozen", 7339, 1401, 470000, 0.60, 6000, 1.7 * Au("PHA_R2"), 0.10, 62.3, 300, 20, 3.3, 88000,
                  "0.66,0.80,0.92,1", P(206, 226, 240, 160, 196, 226, 170, 120, 92, 120, 84, 66),
                  "A shell of ice broken into drifting blocks, stained brown where the water below has welled up and frozen again."),
            GiantSpec("Brevane", "PHA_R2", 7340, 7.5e6, 1.0, 5.6 * Au("PHA_R2"), 0.04, 61.7, 297, 150, 5.1, 40000, "0.40,0.62,0.85,1",
                  new GiantLook { Seed = 1451, Mark = "dark spot", BandScale = 11, Turbulence = 0.115, Contrast = 0.55, WaveLength = "0.42,0.55,0.75,0.5", RingInner = 1550, RingOuter = 2100,
                      Palette = P(60, 100, 160, 84, 138, 192, 120, 178, 214, 196, 230, 242, 50, 80, 140, 230, 248, 255, 50, 90, 160) },
                  "A pale blue ice giant, banded so faintly that it looks smooth from far away. The sunlight out here is dim."),

            // ---- PXA-R3, a swollen red star near the end of its life ----
            Rocky("Cindrel", "PHA_R3", "Carbon", 7341, 1501, 380000, 0.50, 5500, 2.0 * Au("PHA_R3"), 0.08, 100.6, 55, 305, 0.4, 70000,
                  "0.40,0.40,0.46,1", P(34, 32, 34, 84, 84, 92, 226, 230, 236, 30, 38, 56),
                  "A world coated in soot, with graphite ridges, pools of tar and bright frost heaped inside its craters."),
            Rocky("Marwake", "PHA_R3", "Rust", 7342, 1601, 610000, 0.95, 8000, 3.7 * Au("PHA_R3"), 0.12, 101.4, 58, 80, 2.8, 55000,
                  "0.78,0.40,0.24,1", P(156, 70, 40, 206, 134, 72, 70, 34, 26, 222, 196, 160),
                  "Terraced red mesas in bands of rust and ochre, cut by deep canyons, with pale dust drifted into the basins."),

            // ---- PXA-S5, a cool young star on a stretched orbit: two worlds the plunges keep heating ----
            Rocky("Ixmeru", "PHA_S5", "Molten", 7343, 1701, 300000, 0.40, 5000, 0.28 * Au("PHA_S5"), 0.14, 31.0, 188, 10, 5.0, 0,
                  "1.00,0.90,0.40,1", P(122, 106, 44, 255, 248, 138, 236, 162, 18, 218, 204, 128),
                  "Kneaded by the tides every time its star swings past the black hole, this world glows yellow-white along its cracks and its lakes of sulfur-rich lava."),
            Rocky("Sorvaine", "PHA_S5", "Frozen", 7344, 1801, 540000, 0.70, 6500, 1.4 * Au("PHA_S5"), 0.28, 29.2, 192, 200, 1.9, 64000,
                  "0.50,0.60,0.95,1", P(200, 214, 250, 120, 150, 230, 140, 110, 150, 70, 80, 140),
                  "A blue-white ice world on a stretched orbit, cracked by the cold and warmed in turn as its star dives toward the hole."),

            // ---- PXA-W1, a white dwarf: a giant that survived, and a small dark world ----
            GiantSpec("Aldwen", "PHA_W1", 7345, 4.5e6, 0.9, 1.2e9, 0.02, 75.3, 330, 60, 0.9, 26000, "0.62,0.45,0.78,1",
                  new GiantLook { Seed = 1851, Mark = "polar hexagon", BandScale = 21, Turbulence = 0.078, Contrast = 0.9, WaveLength = "0.60,0.50,0.78,0.5",
                      Palette = P(36, 26, 58, 82, 56, 112, 140, 104, 170, 232, 206, 236, 24, 18, 44, 255, 240, 255, 120, 60, 150) },
                  "A violet giant circling a dead star in under four days. It was there before the star died, and it survived."),
            Rocky("Tolvane", "PHA_W1", "Cratered", 7346, 1901, 260000, 0.32, 4800, 3.1e9, 0.10, 74.6, 334, 250, 3.7, 0,
                  "0.50,0.40,0.38,1", P(172, 82, 66, 84, 28, 30, 238, 148, 126, 200, 210, 230),
                  "A dark, reddish ember of a world, battered by craters, which keeps one face turned to the white dwarf."),
            // a comet on a long path beyond them (its tail is StellarEffects' evaporation effect, Configs/StellarEffects.cfg)
            Rocky("Skeldrin", "PHA_W1", "Frozen", 7350, 2301, 13000, 0.002, 1500, 5.6e9, 0.35, 60.0, 280, 40, 1.0, 21000,
                  "0.60,0.80,1.00,1", P(124, 124, 118, 82, 86, 90, 68, 56, 48, 38, 32, 28),
                  "A lump of dirty ice a few tens of kilometres across, on a stretched path around the white dwarf. Gas boils from it and streams away in a long blue tail."),

            // ---- PXA-P1, a magnetar: three small worlds, as around a pulsar in our own galaxy ----
            Rocky("Nemmuth", "PHA_P1", "Cratered", 7347, 2001, 90000, 0.06, 1500, 2.6e9, 0.01, 120.2, 215, 0, 0.2, 36000,
                  "0.62,0.66,0.82,1", P(126, 132, 150, 60, 66, 86, 200, 210, 236, 230, 240, 255),
                  "A tiny world with a bluish-grey crust, lit by the cold glow of the magnetar and scoured by its radiation."),
            Rocky("Isarqe", "PHA_P1", "Carbon", 7348, 2101, 420000, 0.70, 6000, 4.9e9, 0.02, 119.8, 213, 120, 4.4, 50000,
                  "0.62,0.50,0.40,1", P(66, 52, 44, 130, 108, 88, 240, 236, 226, 60, 44, 30),
                  "A brown-black world of soot and tar under a sky that flickers every few seconds."),
            Rocky("Wyndrel", "PHA_P1", "Dunes", 7349, 2201, 400000, 0.65, 5500, 6.3e9, 0.03, 120.5, 217, 300, 2.0, 42000,
                  "0.62,0.48,0.66,1", P(150, 120, 160, 96, 70, 112, 170, 90, 120, 222, 210, 230),
                  "Violet dunes and rose-coloured mesas, sandblasted by a wind of charged particles from the neutron star.")
            };
        }

        static PlanetSpec Find(string bodyName)
        {
            foreach (PlanetSpec p in Planets) if ("PHA_" + p.Name == bodyName) return p;
            return null;
        }

        public static double Gm(PlanetSpec p) { return p.Gee * Gee * p.Radius * p.Radius; }

        // the worlds of Outer.cs (their body numbers follow the outer stars)
        public static bool IsOuter(PlanetSpec p) { return p.Index >= 7370; }

        public static double HostGm(string host)
        {
            double mass;
            if (host == "PhoenixA") return HoleMu;
            if (StarMasses.TryGetValue(host, out mass)) return mass * SunMu;
            PlanetSpec h = Find(host);
            if (h == null) throw new ArgumentException("unknown host " + host);
            return Gm(h);
        }

        // sphere of influence by the usual rule, to two figures
        public static double Soi(PlanetSpec p)
        {
            double soi = p.Sma * Math.Pow(Gm(p) / HostGm(p.Host), 0.4);
            double step = Math.Pow(10, Math.Floor(Math.Log10(soi)) - 1);
            return Math.Round(soi / step) * step;
        }

        // ---- config text ----

        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static string N(double v) { return v.ToString("G7", Inv); }
        static string Hex(Biome b) { return "#" + b.R.ToString("x2") + b.G.ToString("x2") + b.B.ToString("x2"); }
        static string NoSpaces(string s) { return s.Replace(" ", ""); }

        // Where the game keeps the shape of the stars and giants, all one and the same ball, and that of the gates, all one
        // point. Each lot has one file between them: the game reads every such file at each start and holds on to it.
        public const string BallFile = "PhoenixA/Cache/PHA_Ball.bin", GateFile = "PhoenixA/Cache/PHA_Gate.bin";

        // Where the game keeps a solid world's shape as seen from space. It makes that file once and goes on using it,
        // whatever happens to the ground, so the name carries a mark of all that shapes the ground: new ground, new file.
        // shape: the numbers as the config has them. heightMap: the height map's file.
        public static string CacheFile(string body, string[] shape, byte[] heightMap)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] numbers = Encoding.UTF8.GetBytes(string.Join(" ", shape));
                sha.TransformBlock(numbers, 0, numbers.Length, null, 0);
                sha.TransformFinalBlock(heightMap, 0, heightMap.Length);
                return "PhoenixA/Cache/" + body + "_" + BitConverter.ToString(sha.Hash, 0, 4).Replace("-", "").ToLowerInvariant() + ".bin";
            }
        }

        // maps: the folder with the worlds' height maps, as they are now
        public static string Config(string maps)
        {
            StringBuilder t = new StringBuilder();
            t.Append("// Generated by texgen from src/texgen/Systems.cs - edit that file, not this one.\n");
            t.Append("// The worlds that circle the nucleus stars (the outer twelve are in src/texgen/Outer.cs, those by the black hole in Hole.cs).\n");
            t.Append("@Kopernicus:FOR[PhoenixA]:NEEDS[Singularity,KopernicusExpansion]\n{\n");
            foreach (PlanetSpec p in Planets)
            {
                if (p.Kind == "Giant") WriteGiant(t, p); else WriteSolid(t, p, maps);
            }
            t.Append("}\n");
            return t.ToString();
        }

        static void Head(StringBuilder t, PlanetSpec p, string cacheFile)
        {
            t.Append("\tBody\n\t{\n");
            t.Append("\t\tname = PHA_" + p.Name + "\n");
            t.Append("\t\tidentifier = PhoenixA/PHA_" + p.Name + "\n");
            t.Append("\t\tcacheFile = " + cacheFile + "\n");
            t.Append("\t\trequestedFlightGlobalsIndex = " + p.Index + "\n");
        }

        static void Orbit(StringBuilder t, PlanetSpec p)
        {
            t.Append("\t\tOrbit\n\t\t{\n");
            t.Append("\t\t\treferenceBody = " + p.Host + "\n");
            t.Append("\t\t\tsemiMajorAxis = " + N(p.Sma) + "\n");
            t.Append("\t\t\teccentricity = " + N(p.Ecc) + "\n");
            t.Append("\t\t\tinclination = " + N(p.Inc) + "\n");
            t.Append("\t\t\tlongitudeOfAscendingNode = " + N(p.Lan) + "\n");
            t.Append("\t\t\targumentOfPeriapsis = " + N(p.ArgPe) + "\n");
            t.Append("\t\t\tmeanAnomalyAtEpoch = " + N(p.M0) + "\n");
            t.Append("\t\t\tepoch = 0\n");
            t.Append("\t\t\tcolor = " + p.OrbitColour + "\n");
            t.Append("\t\t}\n");
        }

        // seconds in one orbit, from the size the config gives it
        public static double Period(PlanetSpec p)
        {
            return 2 * Math.PI * Math.Sqrt(Math.Pow(double.Parse(N(p.Sma), Inv), 3) / HostGm(p.Host));
        }

        // A day of its own, or one face kept to what it goes round. A world the game calls locked turns once in each orbit,
        // always forwards, so one whose orbit runs backwards has to be told to turn backwards at that pace. Locked is said
        // either way: Laythe is, and a copy of it would be too.
        static void Turning(StringBuilder t, PlanetSpec p)
        {
            if (p.Day > 0) t.Append("\t\t\trotationPeriod = " + N(p.Day) + "\n\t\t\ttidallyLocked = false\n");
            else if (p.Inc > 90) t.Append("\t\t\trotationPeriod = -" + Period(p).ToString("G13", Inv) + "\n\t\t\ttidallyLocked = false\n");
            else t.Append("\t\t\ttidallyLocked = true\n");
        }

        // The haze over far ground is a piece of the ground in this game, and removeAllPQSMods takes it away with the rest.
        // The same numbers as on every stock world with air. Nidelle.cfg and Cinerath.cfg carry it too.
        const string Haze = "\t\t\t\tAerialPerspectiveMaterial\n\t\t\t\t{\n\t\t\t\t\tglobalDensity = -1E-05\n\t\t\t\t\theightFalloff = 6.75\n"
            + "\t\t\t\t\tatmosphereDepth = 150000\n\t\t\t\t\tDEBUG_SetEveryFrame = true\n\t\t\t\t\torder = 100\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n";

        // The sea of a living world. The template brings Laythe's, and without an Ocean node it keeps Laythe's size: 500 km,
        // which stood 170 km over Corrim's ground and 100 km under Brisael's. Scatterer draws a sea of its own and hid that;
        // without Scatterer it was all there was. removeAllPQSMods takes away the water's movement and its haze as well:
        // these are the game's own, as on Laythe. Nidelle.cfg carries the same.
        const string Sea = "\t\tOcean\n\t\t{\n\t\t\tMods\n\t\t\t{\n"
            + "\t\t\t\tOceanFX\n\t\t\t\t{\n\t\t\t\t\tframesPerSecond = 10\n\t\t\t\t\torder = 100\n\t\t\t\t\tenabled = true\n\t\t\t\t\tWatermain\n\t\t\t\t\t{\n"
            + "\t\t\t\t\t\tvalue = BUILTIN/sea-water1\n\t\t\t\t\t\tvalue = BUILTIN/sea-water2\n\t\t\t\t\t\tvalue = BUILTIN/sea-water3\n"
            + "\t\t\t\t\t\tvalue = BUILTIN/sea-water4\n\t\t\t\t\t\tvalue = BUILTIN/sea-water5\n\t\t\t\t\t\tvalue = BUILTIN/sea-water6\n"
            + "\t\t\t\t\t\tvalue = BUILTIN/sea-water7\n\t\t\t\t\t\tvalue = BUILTIN/sea-water8\n\t\t\t\t\t\tvalue = BUILTIN/sea-water1\n"
            + "\t\t\t\t\t}\n\t\t\t\t}\n" + Haze + "\t\t\t}\n\t\t}\n";

        static double SeaRough(double deformity) { return Math.Round(deformity * 0.0067); }       // the fine noise of a living world

        // The finest bumps, at the size of a lander's surroundings, which no map could hold: their height in metres, and how
        // close together they stand (a few hundred metres apart on any world).
        public static double Bumps(string kind) { return kind == "Temperate" ? 14 : kind == "Frozen" ? 12 : 20; }
        public static double BumpFrequency(double radius) { return Math.Max(60, Math.Round(radius / 700)); }

        // What a living world's height map is lowered by, so that its sea is at 0: the map has the coast at 0.40, less half of
        // both noises.
        public static double SeaOffset(double deformity)
        {
            return -Math.Round(Worlds.NidelleSeaLevel * deformity + (SeaRough(deformity) + Bumps("Temperate")) / 2);
        }

        static void WriteSolid(StringBuilder t, PlanetSpec p, string maps)
        {
            Biome[] biomes = Worlds.KindBiomes(p.Kind);
            double r = p.Ground > 0 ? p.Ground : p.Radius, over = p.Ground > 0 ? p.Deformity : 0;       // over: heights count from above this
            bool sea = p.Kind == "Temperate";
            // between these heights the real ground gives way to the far picture: the game counts them, too, from the radius
            double near = over + Math.Max(10000, 0.15 * r), gone = near + Math.Max(10000, 0.15 * r);
            double rough = sea ? SeaRough(p.Deformity) : p.Ground > 0 ? Math.Round(p.Ground * 0.0012) : Math.Round(p.Deformity * 0.02);
            double offset = sea ? SeaOffset(p.Deformity) : 0;
            string frequency = "24", octaves = "5", persistence = "0.5", seed = p.Index.ToString(Inv);
            string bumps = N(Bumps(p.Kind)), bumpFrequency = N(BumpFrequency(r)), bumpSeed = N(p.Index + 500);
            string[] shape = { N(p.Radius), sea ? "sea" : "dry", N(offset), N(p.Deformity), N(rough), frequency, octaves, persistence, seed,
                               bumps, bumpFrequency, bumpSeed };
            Head(t, p, CacheFile("PHA_" + p.Name, shape, File.ReadAllBytes(Path.Combine(maps, p.Name + "_Height.png"))));
            // air comes with the stock world it is copied from: Laythe's is breathable (and keeps its sea), Duna's thin, Eve's thick
            string template = p.Air == null ? "Moho" : p.Air == "Breathable" ? "Laythe" : p.Air == "Thin" ? "Duna" : "Eve";
            t.Append("\t\tTemplate\n\t\t{\n\t\t\tname = " + template + "\n\t\t\tremoveAllPQSMods = true\n\t\t\tremoveBiomes = true\n"
                     + (!sea && (template == "Eve" || template == "Laythe") ? "\t\t\tremoveOcean = true\n" : "") + "\t\t}\n");
            t.Append("\t\tProperties\n\t\t{\n");
            t.Append("\t\t\tdisplayName = " + p.Name + "^N\n");
            t.Append("\t\t\tdescription = " + p.Text + "\n");
            t.Append("\t\t\tradius = " + N(p.Radius) + "\n");
            t.Append("\t\t\tgeeASL = " + N(p.Gee) + "\n");
            Turning(t, p);
            t.Append("\t\t\tsphereOfInfluence = " + N(Soi(p)) + "\n");
            double[] steps = { 0, 0.03, 0.03, 0.07, 0.14, 0.29, 0.57, 1.07 };
            List<string> limits = new List<string>();
            foreach (double s in steps) limits.Add(N(Math.Round(((s > 0 ? over : 0) + s * r) / 1000) * 1000));
            if (p.Turned != 0) t.Append("\t\t\tinitialRotation = " + N(p.Turned) + "\n");
            t.Append("\t\t\ttimewarpAltitudeLimits = " + string.Join(" ", limits.ToArray()) + "\n");
            if (over > 0) t.Append("\t\t\tmaxZoom = " + N(Math.Round(r * 1.5 / 1000) * 1000) + "\n");        // the map's camera keeps this far from its middle
            t.Append("\t\t\tbiomeMap = PhoenixA/Textures/PluginData/" + p.Name + "_Biomes.png\n");
            t.Append("\t\t\tBiomes\n\t\t\t{\n");
            for (int i = 0; i < biomes.Length; i++)
            {
                t.Append("\t\t\t\tBiome\n\t\t\t\t{\n");
                t.Append("\t\t\t\t\tname = " + NoSpaces(biomes[i].Name) + "\n");
                t.Append("\t\t\t\t\tdisplayName = " + biomes[i].Name + "\n");
                t.Append("\t\t\t\t\tvalue = " + N(1 + 0.1 * i) + "\n");
                t.Append("\t\t\t\t\tcolor = " + Hex(biomes[i]) + "\n");
                t.Append("\t\t\t\t}\n");
            }
            t.Append("\t\t\t}\n");
            t.Append("\t\t\tScienceValues\n\t\t\t{\n");
            t.Append("\t\t\t\tlandedDataValue = " + Value(p, 14) + "\n\t\t\t\tflyingLowDataValue = " + Value(p, 10)
                     + "\n\t\t\t\tflyingHighDataValue = " + Value(p, 9) + "\n");
            if (sea) t.Append("\t\t\t\tsplashedDataValue = " + Value(p, 13) + "\n");
            if (p.Air != null) t.Append("\t\t\t\tflyingAltitudeThreshold = 15000\n");
            t.Append("\t\t\t\tinSpaceLowDataValue = " + Value(p, 9) + "\n\t\t\t\tinSpaceHighDataValue = " + Value(p, 8)
                     + "\n\t\t\t\trecoveryValue = " + Value(p, 12) + "\n");
            double above = p.Air == null ? 0 : p.Air == "Thick" ? 150000 : 90000;     // above the air
            t.Append("\t\t\t\tspaceAltitudeThreshold = " + N(Math.Max(above, Math.Round((over + 0.2 * r) / 1000) * 1000)) + "\n");
            t.Append("\t\t\t}\n\t\t}\n");
            Orbit(t, p);
            // Its lava is hot: with the light, things end up at about 990 K. A kerbal takes 800, a lander can 1000. Kopernicus reads the heights of this curve from the middle.
            if (p.Kind == "Shattered")
                t.Append("\t\tHazardousBody\n\t\t{\n\t\t\tItem\n\t\t\t{\n\t\t\t\tambientTemp = 950\n\t\t\t\tAltitudeCurve\n\t\t\t\t{\n"
                         + "\t\t\t\t\tkey = 0 1 0 0\n\t\t\t\t\tkey = " + N(p.Radius + 14000) + " 1 0 0\n\t\t\t\t\tkey = " + N(p.Radius + 32000) + " 0 0 0\n\t\t\t\t}\n\t\t\t}\n\t\t}\n");
            string spec = p.Kind == "Frozen" ? "0.30,0.34,0.38,1" : p.Kind == "Molten" || p.Kind == "Shattered" ? "0.12,0.08,0.05,1" : "0.05,0.045,0.04,1";
            string shine = p.Kind == "Frozen" ? "0.4" : p.Kind == "Molten" || p.Kind == "Shattered" ? "0.2" : "0.1";
            t.Append("\t\tScaledVersion\n\t\t{\n\t\t\ttype = " + (p.Air == null ? "Vacuum" : "Atmospheric") + "\n" + (over > 0 ? "\t\t\tfadeStart = " + N(near) + "\n\t\t\tfadeEnd = " + N(gone) + "\n" : "") + "\t\t\tOnDemand\n\t\t\t{\n");
            t.Append("\t\t\t\ttexture = PhoenixA/Textures/PluginData/" + p.Name + "_Color.dds\n");
            t.Append("\t\t\t\tnormals = PhoenixA/Textures/PluginData/" + p.Name + "_Normal.dds\n\t\t\t}\n");
            if (p.Air == null) t.Append("\t\t\tMaterial\n\t\t\t{\n\t\t\t\tcolor = 1,1,1,1\n\t\t\t\tspecColor = " + spec + "\n\t\t\t\tshininess = " + shine + "\n\t\t\t}\n");
            t.Append("\t\t}\n");
            t.Append("\t\tPQS\n\t\t{\n" + (over > 0 ? "\t\t\tfadeStart = " + N(near) + "\n\t\t\tfadeEnd = " + N(gone) + "\n\t\t\tdeactivateAltitude = " + N(gone + 10000) + "\n" : "")
                     + "\t\t\tMods\n\t\t\t{\n");
            // 16-bit heights (KopernicusExpansion): a byte would step the ground in terraces tens of metres high
            t.Append("\t\t\t\tVertexHeightMap16\n\t\t\t\t{\n\t\t\t\t\tmap =PhoenixA/Textures/PluginData/" + p.Name + "_Height.png\n");
            t.Append("\t\t\t\t\toffset = " + N(offset) + "\n\t\t\t\t\tdeformity = " + N(p.Deformity) + "\n\t\t\t\t\tscaleDeformityByRadius = false\n");
            t.Append("\t\t\t\t\torder = 20\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n");
            t.Append("\t\t\t\tVertexSimplexHeight\n\t\t\t\t{\n\t\t\t\t\tdeformity = " + N(rough) + "\n");
            t.Append("\t\t\t\t\tfrequency = " + frequency + "\n\t\t\t\t\toctaves = " + octaves + "\n\t\t\t\t\tpersistence = " + persistence + "\n\t\t\t\t\tseed = " + seed + "\n");
            t.Append("\t\t\t\t\torder = 30\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n");
            t.Append("\t\t\t\tVertexSimplexHeight\n\t\t\t\t{\n\t\t\t\t\tdeformity = " + bumps + "\n\t\t\t\t\tfrequency = " + bumpFrequency
                     + "\n\t\t\t\t\toctaves = 3\n\t\t\t\t\tpersistence = 0.5\n\t\t\t\t\tseed = " + bumpSeed
                     + "\n\t\t\t\t\torder = 31\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n");
            t.Append("\t\t\t\tVertexColorMap\n\t\t\t\t{\n\t\t\t\t\tmap = PhoenixA/Textures/PluginData/" + p.Name + "_Color.dds\n");
            t.Append("\t\t\t\t\torder = 100\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n");
            if (p.Air != null) t.Append(Haze);
            t.Append("\t\t\t}\n\t\t}\n");
            if (sea) t.Append(Sea);
            t.Append("\t}\n");
        }

        // what a result is worth: half as much again close to the black hole, where only the Silver road goes
        static string Value(PlanetSpec p, int usual)
        {
            return N(Math.Round(usual * (IsByTheHole(p) ? 1.5 : 1.0)));
        }

        static string Rgb(int[] palette, int n, double scale)
        {
            return N(Math.Min(1, palette[n * 3] / 255.0 * scale)) + "," + N(Math.Min(1, palette[n * 3 + 1] / 255.0 * scale)) + ","
                 + N(Math.Min(1, palette[n * 3 + 2] / 255.0 * scale)) + ",1";
        }

        const double GiantFlyingHigh = 150000;      // three quarters of a giant's air, the most its flying line may be

        static void WriteGiant(StringBuilder t, PlanetSpec p)
        {
            GiantLook g = p.Giant;
            Head(t, p, BallFile);
            t.Append("\t\tTemplate\n\t\t{\n\t\t\tname = Jool\n\t\t\tremoveBiomes = true\n\t\t}\n");
            t.Append("\t\tProperties\n\t\t{\n");
            t.Append("\t\t\tdisplayName = " + p.Name + "^N\n");
            t.Append("\t\t\tdescription = " + p.Text + "\n");
            t.Append("\t\t\tradius = " + N(p.Radius) + "\n");
            t.Append("\t\t\tgeeASL = " + N(p.Gee) + "\n");
            t.Append("\t\t\trotationPeriod = " + N(p.Day) + "\n");
            t.Append("\t\t\ttidallyLocked = false\n");
            t.Append("\t\t\tsphereOfInfluence = " + N(Soi(p)) + "\n");
            t.Append("\t\t\tScienceValues\n\t\t\t{\n");
            t.Append("\t\t\t\tflyingLowDataValue = " + Value(p, 14) + "\n\t\t\t\tflyingHighDataValue = " + Value(p, 11)
                     + "\n\t\t\t\tinSpaceLowDataValue = " + Value(p, 9) + "\n");
            t.Append("\t\t\t\tinSpaceHighDataValue = " + Value(p, 8) + "\n\t\t\t\trecoveryValue = " + Value(p, 12) + "\n");
            // "flying high" lies between this and the top of the 200 km of air the Jool template gives: on Quillara and Olvarre
            // two hundredths of the radius reached it, and nobody could ever fly high there
            t.Append("\t\t\t\tflyingAltitudeThreshold = " + N(Math.Min(Math.Round(p.Radius * 0.02 / 1000) * 1000, GiantFlyingHigh)) + "\n");
            t.Append("\t\t\t\tspaceAltitudeThreshold = " + N(Math.Round(p.Radius * 0.65 / 1000) * 1000) + "\n");
            t.Append("\t\t\t}\n\t\t}\n");
            Orbit(t, p);
            t.Append("\t\tAtmosphere\n\t\t{\n\t\t\tAtmosphereFromGround\n\t\t\t{\n\t\t\t\twaveLength = " + g.WaveLength + "\n\t\t\t}\n\t\t}\n");
            t.Append("\t\tScaledVersion\n\t\t{\n\t\t\ttype = Atmospheric\n\t\t\tOnDemand\n\t\t\t{\n");
            t.Append("\t\t\t\ttexture = PhoenixA/Textures/PluginData/" + p.Name + "_Color.dds\n");
            t.Append("\t\t\t\tnormals = PhoenixA/Textures/PluginData/FlatNormal.png\n\t\t\t}\n");
            t.Append("\t\t\tMaterial\n\t\t\t{\n\t\t\t\trimPower = 2.2\n\t\t\t\trimBlend = 0.35\n\t\t\t\tGradient\n\t\t\t\t{\n");
            t.Append("\t\t\t\t\t0.0 = " + Rgb(g.Palette, 3, 0.95) + "\n");
            t.Append("\t\t\t\t\t0.5 = " + Rgb(g.Palette, 1, 0.8) + "\n");
            t.Append("\t\t\t\t\t1.0 = " + Rgb(g.Palette, 0, 0.1) + "\n");
            t.Append("\t\t\t\t}\n\t\t\t}\n\t\t}\n");
            if (g.RingOuter > 0) t.Append(Ring(p.Name, g.RingInner, g.RingOuter));
            t.Append("\t}\n");
        }

        // Kopernicus draws it; the radii count in thousandths of the planet's own
        public static string Ring(string name, int inner, int outer)
        {
            return "\t\tRings\n\t\t{\n\t\t\tRing\n\t\t\t{\n\t\t\t\tangle = 0\n\t\t\t\tinnerRadius = " + inner + "\n\t\t\t\touterRadius = " + outer
                 + "\n\t\t\t\ttexture = PhoenixA/Textures/PluginData/Ring_" + name + ".png\n\t\t\t\tcolor = 1,1,1,1\n\t\t\t\tlockRotation = true\n"
                 + "\t\t\t\tunlit = False\n\t\t\t\tuseNewShader = True\n\t\t\t\tpenumbraMultipler = 10.0\n\t\t\t}\n\t\t}\n";
        }

        // every rocky world, as the map generator needs it
        public static World[] SolidWorlds()
        {
            List<World> list = new List<World>();
            foreach (PlanetSpec p in Planets) if (p.Kind != "Giant") list.Add(Worlds.Archetype(p));
            return list.ToArray();
        }
    }
}
