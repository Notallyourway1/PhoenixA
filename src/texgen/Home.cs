using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace PhoenixTex
{
    // A place on one of the pack's living worlds for the Space Center.
    public class HomeSite
    {
        public string World;
        public double Latitude, Longitude;      // of its middle: level ground a little above the sea, with the sea to the east
        public double Turn;                     // how far the world has turned when a save begins, in degrees: a sunny morning
        public double Phase = double.NaN;       // where on its orbit it then is (mean anomaly, radians), if not where it always was
    }

    // The ground of a living world as the game builds it from the height map.
    public class HomeGround
    {
        public readonly World World;
        readonly float[] grey;
        readonly int width, height;

        public HomeGround(string name, string maps)
        {
            World = Worlds.ByName(name);
            using (Bitmap b = new Bitmap(Path.Combine(maps, name + "_Height.png")))
            {
                width = b.Width; height = b.Height;
                BitmapData d = b.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format24bppRgb);
                byte[] raw = new byte[d.Stride * height];
                Marshal.Copy(d.Scan0, raw, 0, raw.Length);
                b.UnlockBits(d);
                grey = new float[width * height];
                // 16 bits a place: the high byte in green, the low one in blue (GDI keeps blue first)
                for (int y = 0; y < height; y++)
                    for (int x = 0; x < width; x++)
                        grey[y * width + x] = (float)Relief.Decode16(raw[y * d.Stride + x * 3 + 1], raw[y * d.Stride + x * 3]);
            }
        }

        // Metres above the sea, so many metres east and north of a place, without the finest bumps (about 10 m). Measured in
        // the game: the map begins at longitude 90, runs west, and lies half a row off.
        public double Height(double latitude, double longitude, double east, double north)
        {
            double degree = 180 / Math.PI / World.Radius;
            latitude += north * degree;
            longitude += east * degree / Math.Cos(latitude * Math.PI / 180);
            double u = (90 - longitude) / 360;
            double x = (u - Math.Floor(u)) * width, y = Math.Max(0, Math.Min(height - 1.001, (90 - latitude) / 180 * height - 1));
            int x0 = (int)x % width, y0 = (int)y, x1 = (x0 + 1) % width, y1 = y0 + 1;
            double fx = x - Math.Floor(x), fy = y - y0;
            double grey0 = grey[y0 * width + x0] * (1 - fx) + grey[y0 * width + x1] * fx, grey1 = grey[y1 * width + x0] * (1 - fx) + grey[y1 * width + x1] * fx;
            return Systems.SeaOffset(World.Deformity) + World.Deformity * (grey0 * (1 - fy) + grey1 * fy);
        }

        public SurfacePoint At(double latitude, double longitude, double east, double north)
        {
            double degree = 1 / World.Radius, a = latitude * Math.PI / 180 + north * degree, b = (90 - longitude) * Math.PI / 180 - east * degree;
            return World.Sample(Math.Cos(a) * Math.Cos(b), Math.Sin(a), Math.Cos(a) * Math.Sin(b));
        }
    }

    // The home switch: puts the Space Center, and with it the kerbals' home, on one of the pack's own worlds. The player
    // names the world in HomeSwitch.cfg; what is written here, Configs\HomeSwitch.cfg, does the rest.
    public static class Home
    {
        // Found by trying every place within 14 degrees of the equator (Yselde, the tenth living world, has no such land).
        // Turn: the sun then stands 40 degrees east of overhead. On the two moons, with their long days, it is nearly noon, and
        // the giant stands over the sea in the east; there it stays. (Nidelle's giant and sun were on opposite sides of the sky.)
        public static readonly HomeSite[] Sites =
        {
            new HomeSite { World = "Nidelle", Latitude = -2.625, Longitude = 17.5, Turn = 317.6, Phase = 0.21 },
            new HomeSite { World = "Aubrin", Latitude = 0.5, Longitude = -4.125, Turn = 357.1 },
            new HomeSite { World = "Brisael", Latitude = -4.75, Longitude = -88.625, Turn = 92.3 },
            new HomeSite { World = "Maubrel", Latitude = -2, Longitude = 177.875, Turn = 48.9 },
            new HomeSite { World = "Faruna", Latitude = 2.25, Longitude = 130.25, Turn = 45.5 },
            new HomeSite { World = "Irrel", Latitude = 1.875, Longitude = -157.25, Turn = 173.6 },
            new HomeSite { World = "Zephrine", Latitude = 5, Longitude = -19.875, Turn = 287.7 },
            new HomeSite { World = "Lumeth", Latitude = -2, Longitude = 174.375, Turn = 299.1 },
            new HomeSite { World = "Corrim", Latitude = 7.25, Longitude = -8.5, Turn = 3.4 }
        };

        // the launch sites two expansions add to Kerbin: they cannot move, and the game would still offer them
        const string OldLaunchSites = "Desert_Airfield, Desert_Launch_Site, Island_Airfield, Woomerang_Launch_Site, Crater_Launch_Site, "
                                    + "GlacierLake_Launch_Site, Cove_Launch_Site, MahiMahi_Launch_Site";

        const string Needs = ":NEEDS[Singularity,KopernicusExpansion]";

        static string N(double v) { return v.ToString("G7", CultureInfo.InvariantCulture); }

        // How high the Space Center stands: as the ground lies round about, so that no step is left at the edge of the flat part.
        public static double Level(HomeSite s, HomeGround g)
        {
            double sum = 0;
            int n = 0;
            for (double east = -7000; east <= 7000; east += 500)
                for (double north = -7000; north <= 7000; north += 500)
                {
                    if (east * east + north * north > 7000.0 * 7000) continue;
                    sum += g.Height(s.Latitude, s.Longitude, east, north - 2030);
                    n++;
                }
            return Math.Max(45, Math.Round(sum / n));
        }

        // A setting is matched without its first letter, so that Brisael, brisael and PHA_Brisael all do.
        static string Asked(HomeSite s) { return ":HAS[#PhoenixHome[*" + s.World.Substring(1) + "*]]"; }

        // maps: the folder with the worlds' height maps, as they are now
        public static string Config(string maps)
        {
            StringBuilder t = new StringBuilder("// Generated by texgen from src/texgen/Home.cs - edit that file, not this one.\n");
            t.Append("// The home switch: puts the Space Center on the world that ../HomeSwitch.cfg names. While that says False, or names\n");
            t.Append("// no world of this pack, nothing here changes anything.\n\n");
            t.Append("// Some versions of Kopernicus write their settings out again, the home among them, and would keep it when the switch is\n// turned off.\n");
            t.Append("@Kopernicus_config:HAS[#HomeWorldName[PHA_*]]:FOR[PhoenixA]" + Needs + "\n{\n\t@HomeWorldName = Kerbin\n}\n\n");
            t.Append("// the setting, where the patches below can ask for it\n");
            foreach (string node in new[] { "Kopernicus_config", "Kopernicus" })
                t.Append("@" + node + ":FOR[PhoenixA]" + Needs + "\n{\n\t%PhoenixHome = #$@PHOENIX_HOME/HomeSwitch$\n}\n");
            foreach (HomeSite s in Sites) Switch(t, s, new HomeGround(s.World, maps));

            t.Append("\n// whichever it is: Kerbin is now a far-off world worth exploring, and only the new home has a Space Center\n");
            t.Append("@Kopernicus:HAS[#PhoenixMoved[true]]:AFTER[PhoenixA]" + Needs + "\n{\n");
            t.Append("\tremoveLaunchSites = " + OldLaunchSites + "\n");
            t.Append("\t@Body[Kerbin]\n\t{\n\t\t!SpaceCenter,* {}\n\t\t%Properties\n\t\t{\n\t\t\t%ScienceValues\n\t\t\t{\n");
            Values(t, "\t\t\t\t", 10, 9, 8, 7, 6, 5, 8);
            t.Append("\t\t\t}\n\t\t}\n\t}\n}\n\n// the notes made above\n");
            foreach (string node in new[] { "Kopernicus_config", "Kopernicus" })
                t.Append("@" + node + ":LAST[PhoenixA]" + Needs + "\n{\n\t!PhoenixHome = DEL\n" + (node == "Kopernicus" ? "\t!PhoenixMoved = DEL\n" : "") + "}\n");
            return t.ToString();
        }

        static void Values(StringBuilder t, string indent, double landed, double splashed, double low, double high, double near, double far, double back)
        {
            t.Append(indent + "%landedDataValue = " + N(landed) + "\n" + indent + "%splashedDataValue = " + N(splashed) + "\n"
                   + indent + "%flyingLowDataValue = " + N(low) + "\n" + indent + "%flyingHighDataValue = " + N(high) + "\n"
                   + indent + "%inSpaceLowDataValue = " + N(near) + "\n" + indent + "%inSpaceHighDataValue = " + N(far) + "\n"
                   + indent + "%recoveryValue = " + N(back) + "\n");
        }

        static void Switch(StringBuilder t, HomeSite s, HomeGround g)
        {
            string body = "PHA_" + s.World;
            // The numbers Kerbin has, carried over: its ground is flattened to 64.4 m up, with the middle of the flat part 2030 m
            // south of the Space Center's own, which stands 42.7 m above the sphere; and at longitude -74.6 its runway runs east.
            double lower = Level(s, g) - 64.4, turned = 270 - s.Longitude;
            t.Append("\n// ---- " + s.World + " ----\n");
            t.Append("@Kopernicus_config" + Asked(s) + ":AFTER[PhoenixA]" + Needs + "\n{\n\t%HomeWorldName = " + body + "\n}\n");
            t.Append("@Kopernicus" + Asked(s) + ":AFTER[PhoenixA]" + Needs + "\n{\n\t%PhoenixMoved = true\n\t%mainMenuBody = " + body + "\n");
            t.Append("\t@Body[" + body + "]\n\t{\n\t\t@Properties\n\t\t{\n\t\t\t%initialRotation = " + N(s.Turn) + "\n");
            t.Append("\t\t\t@ScienceValues\n\t\t\t{\n");
            Values(t, "\t\t\t\t", 0.3, 0.4, 0.7, 0.9, 1, 1.5, 1);       // as little as Kerbin's at home
            t.Append("\t\t\t}\n\t\t}\n");
            if (!double.IsNaN(s.Phase)) t.Append("\t\t@Orbit\n\t\t{\n\t\t\t@meanAnomalyAtEpoch = " + N(s.Phase) + "\n\t\t}\n");
            t.Append("\t\tSpaceCenter\n\t\t{\n\t\t\tlatitude = " + N(s.Latitude) + "\n\t\t\tlongitude = " + N(s.Longitude) + "\n");
            t.Append("\t\t\trepositionToSphere = true\n\t\t\trepositionRadiusOffset = " + N(42.7 + lower) + "\n");
            t.Append("\t\t\treorientToSphere = true\n\t\t\treorientInitialUp = 0,1,0\n\t\t\treorientFinalAngle = " + N(turned) + "\n\t\t}\n");
            t.Append("\t\t@PQS\n\t\t{\n\t\t\t@Mods\n\t\t\t{\n\t\t\t\tMapDecalTangent\n\t\t\t\t{\n\t\t\t\t\tname = KSC\n");
            t.Append("\t\t\t\t\tabsolute = true\n\t\t\t\t\tabsoluteOffset = " + N(lower) + "\n\t\t\t\t\tangle = " + N(205 - turned) + "\n\t\t\t\t\tcullBlack = false\n");
            t.Append("\t\t\t\t\theightMap = BUILTIN/ksc_decal_heightMap\n\t\t\t\t\theightMapDeformity = 70\n");
            t.Append("\t\t\t\t\tPosition\n\t\t\t\t\t{\n\t\t\t\t\t\tlatitude = " + N(s.Latitude - 2030 / g.World.Radius * 180 / Math.PI)
                   + "\n\t\t\t\t\t\tlongitude = " + N(s.Longitude) + "\n\t\t\t\t\t\taltitude = 0\n\t\t\t\t\t}\n");
            t.Append("\t\t\t\t\tremoveScatter = true\n\t\t\t\t\tradius = 7500\n\t\t\t\t\tsmoothColor = 0\n\t\t\t\t\tsmoothHeight = 0\n\t\t\t\t\tuseAlphaHeightSmoothing = true\n");
            t.Append("\t\t\t\t\torder = 99999\n\t\t\t\t\tenabled = true\n\t\t\t\t}\n\t\t\t}\n\t\t}\n\t}\n}\n");
        }
    }
}
