using System;

namespace PhoenixTex
{
    // The cloud maps of the worlds with air: how much of the sky each spot covers, and which kind of cloud stands there.
    public class CloudSpec
    {
        public string Name;            // the world, without PHA_
        public int Seed;
        public double Cover;           // 0 = clear sky everywhere, 1 = overcast
        public double Least, Most;     // the mean cover the finished map falls between
        public double Frequency;       // size of the weather systems: higher is smaller
        public double Bands;           // belts from pole to pole (0 = none)
        public double Swirl;           // how far the pattern is twisted out of shape
        public double Stretch;         // above 1 draws the clouds out east to west
        public bool OverGround;        // a world with a surface: also gets a picture for the view from orbit
        public byte R, G, B;           // its tint
        public int Width = 2048;       // of its maps; the outer giants use half
        public string Style;            // "Water", "Dust", "Overcast" (by its air) or "Giant"
        public bool Storms;             // lightning, and the great storms that go with it

        Cyclone[] cyclones;
        World terrain;
        bool looked;
        public Cyclone[] Cyclones { get { if (cyclones == null) cyclones = CloudWeather.Storms(this); return cyclones; } }

        float[] lift;
        public float[] Lift()
        {
            if (lift != null) return lift;
            lock (this) { if (lift == null) lift = CloudWeather.LiftMap(this); }
            return lift;
        }

        // the ground under the sky, or null for a giant
        public World Terrain()
        {
            lock (this)
            {
                if (!looked) foreach (World w in Worlds.Solid()) if (w.Name == Name) terrain = w;
                looked = true;
            }
            return terrain;
        }
    }

    public static class Clouds
    {
        public static readonly CloudSpec[] All = Join(First(), Outer());

        static CloudSpec[] Join(CloudSpec[] a, CloudSpec[] b)
        {
            CloudSpec[] all = new CloudSpec[a.Length + b.Length];
            a.CopyTo(all, 0);
            b.CopyTo(all, a.Length);
            return all;
        }

        // every giant and every world with air among the outer systems, by the kind of air
        static CloudSpec[] Outer()
        {
            System.Collections.Generic.List<CloudSpec> list = new System.Collections.Generic.List<CloudSpec>();
            foreach (PlanetSpec p in Systems.Planets)
            {
                if (!Systems.IsOuter(p) || (p.Kind != "Giant" && p.Air == null)) continue;
                CloudSpec c;
                if (p.Kind == "Giant") c = Spec(p.Name, p.Index, 0.70, 0.55, 0.95, 3.0, 9, 0.35, 3.2, false, 255, 255, 255);
                else if (p.Air == "Thin") c = Spec(p.Name, p.Index, 0.24, 0.05, 0.45, 3.2, 0, 0.40, 3.0, true, p.CloudTint[0], p.CloudTint[1], p.CloudTint[2]);
                else if (p.Air == "Thick") c = Spec(p.Name, p.Index, 0.80, 0.55, 0.98, 2.2, 5, 0.35, 2.5, true, p.CloudTint[0], p.CloudTint[1], p.CloudTint[2]);
                else c = Spec(p.Name, p.Index, p.Storms ? 0.48 : 0.40, 0.20, 0.72, 2.4, 3, 0.55, 1.3, true, p.CloudTint[0], p.CloudTint[1], p.CloudTint[2]);
                c.Style = p.Kind == "Giant" ? "Giant" : p.Air == "Thin" ? "Dust" : p.Air == "Thick" ? "Overcast" : "Water";
                c.Storms = p.Storms;
                if (c.Style == "Giant") c.Width = 1024;
                list.Add(c);
            }
            return list.ToArray();
        }

        static CloudSpec[] First()
        {
            return new CloudSpec[]
        {
            // water clouds over an ocean moon, and a thin haze of ice over a cold desert
            Styled("Water", Spec("Nidelle", 3101, 0.42, 0.25, 0.65, 2.4, 3, 0.55, 1.3, true, 250, 248, 244)),
            Styled("Dust", Spec("Cinerath", 3201, 0.24, 0.06, 0.45, 3.2, 0, 0.40, 3.0, true, 232, 216, 200)),
            // the giants: deep decks in belts
            Spec("Ignavar", 3301, 0.72, 0.55, 0.95, 2.8, 9, 0.30, 3.5, false, 255, 255, 255),
            Spec("Quillara", 3401, 0.70, 0.55, 0.95, 3.0, 11, 0.40, 3.0, false, 255, 255, 255),
            Spec("Brevane", 3501, 0.66, 0.50, 0.92, 2.2, 6, 0.18, 4.5, false, 255, 255, 255),
            Spec("Aldwen", 3601, 0.70, 0.55, 0.95, 3.4, 13, 0.45, 2.8, false, 255, 255, 255)
            };
        }

        static CloudSpec Spec(string name, int seed, double cover, double least, double most, double frequency, double bands,
                              double swirl, double stretch, bool overGround, byte r, byte g, byte b)
        {
            CloudSpec c = new CloudSpec();
            c.Name = name; c.Seed = seed; c.Cover = cover; c.Least = least; c.Most = most; c.Frequency = frequency;
            c.Bands = bands; c.Swirl = swirl; c.Stretch = stretch; c.OverGround = overGround; c.R = r; c.G = g; c.B = b;
            c.Style = "Giant";
            return c;
        }

        static CloudSpec Styled(string style, CloudSpec c) { c.Style = style; return c; }

        // 0..1 at a point of the sphere. Noise is sampled on the sphere itself, so the map has no seam.
        public static double Coverage(CloudSpec c, double x, double y, double z)
        {
            if (c.Style != "Giant") return CloudWeather.Coverage(c, x, y, z);
            double wx = Noise.Fbm(x * 1.7 + 5.1, y * 1.7, z * 1.7, 4, c.Seed + 11) * c.Swirl;
            double wy = Noise.Fbm(x * 1.7, y * 1.7 + 8.7, z * 1.7, 4, c.Seed + 23) * c.Swirl * 0.5;
            double wz = Noise.Fbm(x * 1.7, y * 1.7, z * 1.7 + 2.9, 4, c.Seed + 37) * c.Swirl;
            double n = Noise.Fbm((x + wx) * c.Frequency, (y + wy) * c.Frequency * c.Stretch, (z + wz) * c.Frequency, 6, c.Seed);
            double latitude = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
            double band = c.Bands > 0 ? 0.16 * Math.Cos((latitude + wy * 0.4) * c.Bands * 2) : 0;
            // thin streaks sheared out along the belts
            double shear = Noise.Fbm((x + wx) * 14, (y + wy) * 70, (z + wz) * 14, 4, c.Seed + 41);
            return Stormy(c, x, y, z, Smooth(0.35, 0.80, 0.55 + n * 1.1 + band + shear * 0.45 + (c.Cover - 0.5) * 0.9));
        }

        // 0..1: which of the layer's cloud types stands here
        public static double Kind(CloudSpec c, double x, double y, double z)
        {
            if (c.Style != "Giant") return CloudWeather.Kind(c, x, y, z);
            double f = c.Frequency * 0.7;
            double n = Noise.Fbm(x * f + 9.3, y * f * c.Stretch, z * f, 4, c.Seed + 77);
            return Stormy(c, x, y, z, Math.Max(0, Math.Min(1, 0.5 + n * 1.6)));
        }

        // a giant's great storms are overcast and towering, whatever the noise says there
        static double Stormy(CloudSpec c, double x, double y, double z, double value)
        {
            GiantLook look = Worlds.LookOf(c.Name);
            return look == null ? value : Math.Max(value, Worlds.StormAt(look, x, y, z));
        }

        // Bright wavering lines on dark, for light on a sea bed. It repeats: the cells wrap round at the edges.
        public static double Caustic(double u, double v, int cells, int seed)
        {
            double px = u * cells, py = v * cells;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py);
            double first = 9, second = 9;
            for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    int ax = cx + i, ay = cy + j;
                    int wx = ((ax % cells) + cells) % cells, wy = ((ay % cells) + cells) % cells;
                    double dx = ax + Noise.Unit(wx, wy, 0, seed) - px, dy = ay + Noise.Unit(wx, wy, 1, seed) - py;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
            return Math.Pow(1 - Math.Min(1, (second - first) * 1.6), 4);
        }

        static double Smooth(double a, double b, double v)
        {
            double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
            return t * t * (3 - 2 * t);
        }
    }
}
