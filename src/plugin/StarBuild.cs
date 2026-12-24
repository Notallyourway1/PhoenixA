using System;

// The shape of each star. Hardly one is a ball: a fast turner is wide at its waist, the fastest have thrown a ring of gas off there, and
// two that stand close draw each other out of round. Engine-free like SkyShapes. What StarShapeTests asks of the numbers is what is known of such stars.
namespace PhoenixSky
{
    public class StarBuild
    {
        public string Body;
        public double Flat;                 // how much wider its waist is than its poles, in radii (a star about to fly apart: 0.5)
        public double Ring;                 // how bright the ring of gas round its waist is, 0..1
        public double Pull;                 // how far it is drawn out towards its partner, in radii
        public string PulledBy;

        static readonly StarBuild[] all =
        {
            new StarBuild { Body = "PHA_S1", Flat = 0.16, Ring = 0.5 }, new StarBuild { Body = "PHA_S2", Flat = 0.04 },
            new StarBuild { Body = "PHA_S3", Flat = 0.24, Ring = 0.75 }, new StarBuild { Body = "PHA_S4", Flat = 0.32, Ring = 1 },
            new StarBuild { Body = "PHA_S5", Flat = 0.03 }, new StarBuild { Body = "PHA_A1", Flat = 0.18 },
            new StarBuild { Body = "PHA_D1", Flat = 0.12 }, new StarBuild { Body = "PHA_D2", Flat = 0.04 },
            // the pair of hot stars, egg-shaped towards each other; and the blue star that the hole beside it is taking apart, drawn out to a
            // tip where its gas leaves it (SkyStream). Both turn once a round, always the same side to their partner: not flattened much
            new StarBuild { Body = "PHA_E1", Flat = 0.03, Pull = 0.20, PulledBy = "PHA_E1b" }, new StarBuild { Body = "PHA_E1b", Flat = 0.03, Pull = 0.20, PulledBy = "PHA_E1" },
            new StarBuild { Body = "PHA_X1b", Flat = 0.02, Pull = 0.35, PulledBy = "PHA_X1" }
        };

        public static StarBuild Of(string body)
        {
            foreach (StarBuild b in all) if (b.Body == body) return b;
            return null;
        }

        // a star that is flatter than others of its kind is also hotter at its poles, which are nearer its middle
        public static double Poles(double flat) { return Math.Min(1, 0.30 + 2.4 * flat); }

        // How far a star that is drawn out reaches past a ball there, in parts of its pull: a long rise towards the partner, drawn to a tip, and a
        // low one on the far side. toward: how nearly this is the way to it, -1..1. As the shader has it (_Pull).
        public static double Drawn(double toward)
        {
            double near = Math.Max(toward, 0);
            return 0.30 * toward * toward + 0.22 * near * near * near + 0.48 * Math.Pow(near, 14);
        }

        // ---- the ring of gas round a fast turner's waist ----
        public const int Rings = 26, Round = 96;
        public const double Inner = 1.36, Outer = 5.2;      // radii
        const double Most = 0.24;                           // of light, where one looks through the most of it
        static readonly Rgba Hydrogen = new Rgba(1f, 0.36f, 0.44f, 1f), Pale = new Rgba(1f, 0.90f, 0.94f, 1f);

        // centre: the star from the camera. pole: what it turns about. strength 0..1
        public static void GasRing(ISkyMesh glows, Vec3d centre, Vec3d pole, double radius, int seed, Rgba colour, double seconds, double strength)
        {
            if (!(strength > 0) || !(radius > 0)) return;
            Vec3d axis = pole.Normalized, east, front;
            SkySurface.Frame(axis, out east, out front);
            double high = Math.Abs(Vec3d.Dot(centre, axis));
            Rgba inside = Rgba.Lerp(colour, Pale, 0.5f);
            seed %= 97;
            seconds %= 36000;
            int before = -1;
            for (int j = 0; j <= Round; j++)
            {
                double a = 2 * Math.PI * (j % Round) / Round;
                Vec3d way = east * Math.Sin(a) + front * Math.Cos(a);
                int start = -1;
                for (int i = 0; i < Rings; i++)
                {
                    double x = Inner * Math.Pow(Outer / Inner, (double)i / (Rings - 1));
                    // denser on one side than on the other, which goes slowly round, wound into a spiral; finer rings in it, and rags
                    double arm = 1 + 0.45 * Math.Cos(a - 2.2 * Math.Log(x) - seconds * 0.05 + seed);
                    double fine = 1 + 0.28 * Math.Sin(x * 17 + seed) * Math.Sin(x * 7.3 + seed * 0.7);
                    double turn = a - seconds * 0.05, rags = 1 + 0.25 * Math.Sin(3 * turn + x * 4) * Math.Sin(5 * turn - x * 2.6);
                    double thick = SkyShapes.Smooth(Inner + 0.02, 2.3, x) * Math.Pow(x / 1.9, -1.3) * SkyShapes.Smooth(Outer, 3.2, x);
                    Vec3d at = centre + way * (x * radius);
                    // a line of sight along it passes through more of it; seen from its very edge it has no height at all
                    double facing = high / Math.Max(radius * 1e-3, at.Length);
                    double deep = strength * 0.42 * thick * arm * fine * rags / (0.30 + 0.70 * facing) * SkyShapes.Smooth(0, 0.04, facing);
                    Rgba c = Rgba.Lerp(Hydrogen, inside, (float)SkyShapes.Smooth(3.4, 1.4, x));
                    c.a = (float)Math.Max(0, Most * (1 - Math.Exp(-deep / Most)));
                    int index = glows.Add(at, 0.5f, 0.5f, c);
                    if (i == 0) start = index;
                }
                if (before >= 0)
                    for (int i = 0; i + 1 < Rings; i++) glows.Quad(before + i, before + i + 1, start + i, start + i + 1);
                before = start;
            }
        }
    }
}
