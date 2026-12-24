using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace PhoenixTex
{
    // What falls and blows under the clouds: rain and snow on the living worlds, dust storms where the air is thin, ash and soot where it is
    // thick and hot. Each is a low layer of blackrack's EVE with particles in it (Configs/Weather.cfg), over a map of where it is just now
    // (Textures/PluginData/Weather), which drifts along with the clouds above. The free EVE draws none of it.
    public class Fall
    {
        public string World, Kind;                  // "Rain", "Snow", "Dust", "Ash" or "Soot"
        public string Name { get { return World + "_" + Kind; } }
    }

    public static class Weather
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        const string Folder = "PhoenixA/Textures/PluginData/Weather/";

        public static readonly List<Fall> All = List();

        static List<Fall> List()
        {
            List<Fall> all = new List<Fall>();
            foreach (CloudSpec c in Clouds.All)
            {
                if (!c.OverGround) continue;
                World world = Worlds.ByName(c.Name);
                if (c.Style == "Water")
                {
                    all.Add(new Fall { World = c.Name, Kind = "Rain" });
                    all.Add(new Fall { World = c.Name, Kind = "Snow" });
                }
                else if (c.Style == "Dust") all.Add(new Fall { World = c.Name, Kind = "Dust" });
                else if (world.Biomes[0].Name == "Cooled Crust") all.Add(new Fall { World = c.Name, Kind = "Ash" });
                else if (world.Biomes[0].Name == "Soot Plains") all.Add(new Fall { World = c.Name, Kind = "Soot" });
                else all.Add(new Fall { World = c.Name, Kind = "Dust" });
            }
            return all;
        }

        static CloudSpec Sky(string world)
        {
            foreach (CloudSpec c in Clouds.All) if (c.Name == world) return c;
            throw new ArgumentException("no clouds over " + world);
        }

        static double Ease(double a, double b, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }

        // a map of rain has to follow its clouds; dust and ash lie in wide soft fields
        public static int Width(string kind) { return kind == "Rain" || kind == "Snow" ? 1024 : 512; }

        // How hard it falls there, 0..1. Rain only out of tall thick cloud; it is snow towards the poles, where these worlds have their ice (Archetypes,
        // Temperate), and there lower cloud does.
        public static double At(Fall f, double x, double y, double z)
        {
            CloudSpec c = Sky(f.World);
            if (f.Kind == "Rain" || f.Kind == "Snow")
            {
                double cold = Ease(0.78, 0.86, Math.Abs(y) + 0.10 * Noise.Fbm(x * 5, y * 5, z * 5, 3, c.Seed + 131));
                double share = f.Kind == "Snow" ? cold : 1 - cold;
                if (share <= 0) return 0;
                double cover = Clouds.Coverage(c, x, y, z);
                if (cover < 0.3) return 0;
                double kind = Clouds.Kind(c, x, y, z);
                return share * (f.Kind == "Snow" ? Ease(0.45, 0.80, cover) * Ease(0.18, 0.42, kind) : Ease(0.50, 0.80, cover) * Ease(0.42, 0.66, kind));
            }
            double wx = 0.4 * Noise.Fbm(x * 1.6 + 3.3, y * 1.6, z * 1.6, 3, c.Seed + 132), wz = 0.4 * Noise.Fbm(x * 1.6, y * 1.6, z * 1.6 + 7.1, 3, c.Seed + 133);
            double field = Noise.Fbm((x + wx) * 2.6, y * 4.6, (z + wz) * 2.6, 5, c.Seed + 134);
            return f.Kind == "Dust" ? Ease(0.08, 0.34, field) : Ease(-0.12, 0.28, field);
        }

        public static byte[] Map(Fall f, int width)
        {
            int height = width / 2;
            byte[] map = new byte[width * height * 4];
            Parallel.For(0, height, delegate(int j)
            {
                double x, y, z;
                for (int i = 0; i < width; i++)
                {
                    Maps.Direction(i, j, width, height, out x, out y, out z);
                    int o = (j * width + i) * 4;
                    map[o] = map[o + 1] = map[o + 2] = (byte)(255 * At(f, x, y, z) + 0.5);
                    map[o + 3] = 255;
                }
            });
            return map;
        }

        // ---- the pictures of what falls: several of each side by side, white, their shape in the transparency ----
        public static readonly string[] Pictures = { "Drops", "Flakes", "Grit", "Splash" };

        public static byte[] Picture(string name, out int width, out int height)
        {
            const int cell = 64;
            int across = 4, down = name == "Drops" ? 1 : name == "Splash" ? 4 : 2;
            width = across * cell;
            height = down * cell;
            byte[] picture = new byte[width * height * 4];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    int which = i / cell + j / cell * across;
                    double x = (i % cell - 31.5) / 32, y = (j % cell - 31.5) / 32, r = Math.Sqrt(x * x + y * y), v;
                    if (name == "Drops")            // a streak, soft at both ends
                    {
                        double wide = 0.10 + 0.03 * which;
                        v = Math.Exp(-x * x / (wide * wide)) * Math.Pow(Math.Max(0, 1 - y * y), 1.5);
                    }
                    else if (name == "Flakes")      // loose clumps of small crystals
                    {
                        v = 0;
                        for (int k = 0; k < 7; k++)
                        {
                            double a = 6.2832 * Noise.Unit(which, k, 0, 41), far = 0.42 * Noise.Unit(which, k, 1, 41), size = 0.16 + 0.16 * Noise.Unit(which, k, 2, 41);
                            double dx = x - far * Math.Cos(a), dy = y - far * Math.Sin(a);
                            v = Math.Max(v, Math.Exp(-(dx * dx + dy * dy) / (size * size)));
                        }
                        v *= Ease(1, 0.7, r);
                    }
                    else if (name == "Grit")        // ragged specks
                    {
                        double edge = 0.55 + 0.6 * Noise.Fbm(x * 1.4 + which * 7, y * 1.4, 3, 3, 5);
                        v = Math.Max(0, Math.Min(1, (edge - r) * 6)) * Ease(1, 0.85, r);
                    }
                    else                            // a ring that spreads: sixteen steps of one splash
                    {
                        double t = (which + 0.5) / 16, off = (r - 0.85 * t) / 0.10;
                        v = Math.Exp(-off * off) * (1 - t) * Math.Max(0, Math.Min(1, (0.97 - r) * 8));
                    }
                    int o = (j * width + i) * 4;
                    picture[o] = picture[o + 1] = picture[o + 2] = 255;
                    picture[o + 3] = (byte)(255 * Math.Max(0, Math.Min(1, v)) + 0.5);
                }
            return picture;
        }

        // ---- Configs/Weather.cfg ----
        static string N(double v) { return v.ToString("G7", Inv); }

        // the mean colour of a world's ground: what its dust is made of
        static double[] Ground(string world)
        {
            World w = Worlds.ByName(world);
            double[] sum = new double[3];
            const int Rows = 24;
            double all = 0;
            for (int j = 0; j < Rows; j++)
                for (int i = 0; i < 2 * Rows; i++)
                {
                    double x, y, z;
                    Maps.Direction(i, j, 2 * Rows, Rows, out x, out y, out z);
                    SurfacePoint s = w.Sample(x, y, z);
                    double share = Math.Sqrt(Math.Max(0, 1 - y * y));
                    sum[0] += share * s.R; sum[1] += share * s.G; sum[2] += share * s.B;
                    all += share;
                }
            for (int k = 0; k < 3; k++) sum[k] /= all;
            return sum;
        }

        // that colour, made as bright as asked for
        static string Bright(double[] colour, double top, string alpha)
        {
            double most = Math.Max(1, Math.Max(colour[0], Math.Max(colour[1], colour[2])));
            return N(Math.Round(colour[0] * top / most)) + "," + N(Math.Round(colour[1] * top / most)) + "," + N(Math.Round(colour[2] * top / most)) + "," + alpha;
        }

        static void Field(StringBuilder t, string name, string numbers, string picture, string splashes)
        {
            t.Append("\tOBJECT\n\t{\n\t\tname = phoenixa-" + name + "\n" + numbers + "\t\tminCoverageThreshold = 0.1\n"
                     + "\t\tparticleTexture\n\t\t{\n\t\t\tvalue = " + Folder + picture + "\n\t\t}\n" + splashes + "\t}\n");
        }

        // How high it reaches: over the highest ground, for EVE lets nothing fall round a camera above the top. Rain and snow so reach up into their
        // clouds, whose underside (Under) is lower than the mountains; in there they are thin, or they would show where a cloud has a gap.
        public const double Under = 1650;
        public static double Top(Fall f)
        {
            return f.Kind == "Rain" || f.Kind == "Snow" ? 4000 : Math.Min(8400, Worlds.ByName(f.World).Deformity + 800);
        }
        const double InCloud = 0.5;             // that much of it

        public static string Config(string needs, Func<string, double> skySpeed)
        {
            StringBuilder t = new StringBuilder("// Generated by src/texgen (build.ps1 textures) - edit src/texgen/Weather.cs, not this file.\n"
                + "// Rain, snow, dust and ash under the clouds, for blackrack's volumetric EVE; without it nothing here is drawn. It is silent: the\n"
                + "// pack has no sounds of its own. Delete this file to have dry skies.\n");
            t.Append("EVE_PARTICLE_FIELD_CONFIG:NEEDS[EnvironmentalVisualEnhancements," + needs + "]\n{\n");
            Field(t, "rain", "\t\tfieldParticleCount = 150000\n\t\tfieldSize = 60\n\t\tfallSpeed = 12\n\t\ttangentialSpeed = 1.5\n\t\trandomDirectionStrength = 0.5\n"
                  + "\t\tparticleStretch = 18\n\t\tparticleSheetCount = 4,1\n\t\tparticleSize = 0.018\n\t\tcolor = 236,242,255,125\n", "Drops",
                  "\t\tsplashes\n\t\t{\n\t\t\tsplashesSheetCount = 4,4\n\t\t\tsplashesSize = 0.3,0.3\n\t\t\tcolor = 236,242,255,170\n"
                  + "\t\t\tsplashTexture\n\t\t\t{\n\t\t\t\tvalue = " + Folder + "Splash\n\t\t\t}\n\t\t}\n");
            Field(t, "snow", "\t\tfieldParticleCount = 150000\n\t\tfieldSize = 40\n\t\tfallSpeed = 1.3\n\t\ttangentialSpeed = 1.2\n\t\trandomDirectionStrength = 1.6\n"
                  + "\t\tparticleSheetCount = 4,2\n\t\tparticleSize = 0.032\n\t\tcolor = 246,249,255,235\n", "Flakes", "");
            Field(t, "ash", "\t\tfieldParticleCount = 60000\n\t\tfieldSize = 45\n\t\tfallSpeed = 0.9\n\t\ttangentialSpeed = 1.4\n\t\trandomDirectionStrength = 1.8\n"
                  + "\t\tparticleSheetCount = 4,2\n\t\tparticleSize = 0.032\n\t\tcolor = 158,146,138,225\n", "Flakes", "");
            Field(t, "soot", "\t\tfieldParticleCount = 90000\n\t\tfieldSize = 45\n\t\tfallSpeed = 0.6\n\t\ttangentialSpeed = 2.2\n\t\trandomDirectionStrength = 2\n"
                  + "\t\tparticleSheetCount = 4,2\n\t\tparticleSize = 0.038\n\t\tcolor = 24,20,20,250\n", "Flakes", "");
            foreach (Fall f in All)
                if (f.Kind == "Dust")
                    Field(t, "dust-" + f.World.ToLowerInvariant(), "\t\tfieldParticleCount = 180000\n\t\tfieldSize = 36\n\t\tfallSpeed = 0.4\n\t\ttangentialSpeed = 26\n"
                          + "\t\trandomDirectionStrength = 7\n\t\tparticleStretch = 1.5\n\t\tparticleSheetCount = 4,2\n\t\tparticleSize = 0.015\n\t\tcolor = "
                          + Bright(Ground(f.World), 225, "200") + "\n", "Grit", "");
            t.Append("}\n\nEVE_CLOUDS:NEEDS[EnvironmentalVisualEnhancements," + needs + "]\n{\n");
            foreach (Fall f in All) Layer(t, f, skySpeed(f.World));
            t.Append("}\n");
            return t.ToString();
        }

        static void Layer(StringBuilder t, Fall f, double speed)
        {
            bool wet = f.Kind == "Rain" || f.Kind == "Snow";
            // under tall cloud it is dark, and haze there only hides the lighter underside of the cloud: rain has very little of it
            double top = Top(f), density = f.Kind == "Rain" ? 0.000045 : f.Kind == "Snow" ? 0.0004 : f.Kind == "Dust" ? 0.0004 : 0.0002;
            string colour = f.Kind == "Rain" ? "180,187,196,255" : f.Kind == "Snow" ? "200,205,212,255" : f.Kind == "Dust" ? Bright(Ground(f.World), 140, "255")
                          : f.Kind == "Ash" ? "128,112,102,255" : "92,72,62,255";
            string map = "\n\t\t\t{\n\t\t\t\tvalue = " + Folder + f.Name + "\n\t\t\t\ttype = AlphaMap\n\t\t\t\talphaMask = ALPHAMAP_R\n\t\t\t}\n";
            t.Append("\tOBJECT\n\t{\n\t\tname = PHA_" + f.World + "-" + f.Kind.ToLowerInvariant() + "\n\t\tbody = PHA_" + f.World + "\n\t\taltitude = " + N(top) + "\n"
                   + "\t\tspeed = 0," + N(speed) + ",0\n\t\tdetailSpeed = 0,4,0\n\t\tspeedMode = LinearSurface\n\t\tsettings\n\t\t{\n\t\t}\n"
                   + "\t\tlayerRaymarchedVolumeV5\n\t\t{\n\t\t\tcolor = " + colour + "\n\t\t\tskylightMultiplier = " + (f.Kind == "Rain" ? "3" : wet ? "1.4" : f.Kind == "Dust" ? "0.35" : "0.5") + "\n"
                   + "\t\t\tupwardsCloudSpeed = " + (f.Kind == "Rain" ? "-10" : "-1") + "\n\t\t\tscaledFadeStartAltitude = 60000\n\t\t\tscaledFadeEndAltitude = 90000\n"
                   // it is thin and has no edges to speak of: a few long steps do, and it needs no shadows in itself
                   + "\t\t\traymarchingSettings\n\t\t\t{\n\t\t\t\tbaseStepSize = 500\n\t\t\t\tmaxStepSize = 3000\n\t\t\t\tadaptiveStepSizeFactor = 0.006\n"
                   + "\t\t\t\tlightMarchSteps = 0\n\t\t\t\tlightMarchDistance = 0\n\t\t\t\toverlapRenderOrder = " + (f.Kind == "Snow" ? 4 : 3) + "\n\t\t\t}\n"
                   + "\t\t\tnoise\n\t\t\t{\n\t\t\t}\n\t\t\tcoverageMap" + map + "\t\t\tcloudTypeMap" + map
                   + "\t\t\tcloudTypes\n\t\t\t{\n\t\t\t\tItem\n\t\t\t\t{\n\t\t\t\t\ttypeName = " + f.Kind + "\n\t\t\t\t\tminAltitude = -20\n\t\t\t\t\tmaxAltitude = " + N(top) + "\n"
                   + "\t\t\t\t\tinterpolateCloudHeights = true\n\t\t\t\t\tbaseNoiseTiling = 9000\n\t\t\t\t\tdensity = " + N(density) + "\n"
                   + "\t\t\t\t\tcoverageCurve\n\t\t\t\t\t{\n" + (wet ? "\t\t\t\t\t\tkey = 0 1 0 0\n\t\t\t\t\t\tkey = " + N(Math.Round((Under + 20) / (top + 20), 3)) + " 1 0 0\n\t\t\t\t\t\tkey = "
                         + N(Math.Round((Under + 620) / (top + 20), 3)) + " " + N(InCloud) + " 0 0\n\t\t\t\t\t\tkey = 1 " + N(InCloud) + " 0 0\n" : "\t\t\t\t\t\tkey = 0 1\n") + "\t\t\t\t\t}\n\t\t\t\t\tdensityCurve\n\t\t\t\t\t{\n\t\t\t\t\t}\n\t\t\t\t}\n\t\t\t}\n"
                   + "\t\t\tparticleField\n\t\t\t{\n\t\t\t\tparticleFieldConfig = phoenixa-" + (f.Kind == "Dust" ? "dust-" + f.World.ToLowerInvariant() : f.Kind.ToLowerInvariant()) + "\n\t\t\t}\n"
                   + "\t\t\tlightVolumeSettings\n\t\t\t{\n\t\t\t}\n\t\t\tphaseFunctions\n\t\t\t{\n\t\t\t}\n\t\t}\n\t}\n");
        }

        public static void Write(string dir)
        {
            string folder = Path.Combine(dir, "Weather");
            Directory.CreateDirectory(folder);
            foreach (string name in Pictures)
            {
                int width, height;
                byte[] picture = Picture(name, out width, out height);
                File.WriteAllBytes(Path.Combine(folder, name + ".dds"), Dds.Encode(Dds.Flipped(picture, width, height), width, height, Dds.Format.Dxt5));
            }
            foreach (Fall f in All)
            {
                int width = Width(f.Kind);
                File.WriteAllBytes(Path.Combine(folder, f.Name + ".dds"), Dds.Encode(Dds.Flipped(Map(f, width), width, width / 2), width, width / 2, Dds.Format.Bc4));
            }
            Console.WriteLine("weather done");
        }
    }
}
