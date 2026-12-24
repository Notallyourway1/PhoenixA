using System;

namespace PhoenixSky
{
    public struct Knot
    {
        public Vec3d At;            // in the prefab's units (horizon radii), +Y along the north jet
        public double Size;         // across the whole square the soft glow is drawn on
        public Rgba Colour;         // before Share: how much of it an eye gets
    }

    // The knots streaming out along the two big jets, drawn with the pack's other sky layers (SkyShapes.StreamingKnots).
    // They take the place of the PhoenixA_Jets prefab's particles, which the plugin now keeps switched off: Unity was
    // seen to draw particles moved from a plugin at the wrong size (screen-sized, or stuck at the size they were made).
    //
    // From the planets the eye is a few thousand units from the hole, at the foot of jets over a million long. Knots
    // spread evenly along such a jet all lie behind one small spot, its far end, where hundreds of them added up to a
    // white blob with a magenta rim. So:
    //   the knots are spread by ratio, as many between 100 and 1,000 units as between 100,000 and a million, each as wide
    //     as its distance allows. From near the hole they are seen streaming out along the whole jet;
    //   a knot dims as the line of sight comes to run down the jet (Share), which leaves nothing to pile up;
    //   their colour is never more red than green, so no number of them can turn magenta.
    //
    // One of these is one jet's knots. All that stays the same, the jet's line and each knot's place in it, is worked out
    // once: every knot of both jets is placed anew every frame.
    public sealed class JetKnots
    {
        public const int PerJet = 420;
        public const double RunSeconds = 150;       // a knot's time from the foot of a jet to its tip
        const double Foot = 1e-4;                   // where a knot is born, as a share of the jet's length
        const double Launch = 3;                    // the jets start at the disk's inner edge: SkyShapes.DiskInnerRadii
        const double Width = 1.8;                   // the glow is mostly empty at its edges: drawn wider than the jet
        const float Light = 0.07f;               // what a knot adds at its middle. Several lie over one another
        const double Scatter = 0.6;                 // how far from the middle of the jet, as a share of its half-width
        const int Steps = 512;                      // the jet's line is kept at this many steps, evenly by ratio, foot to tip

        struct Place
        {
            public double Start;                    // how far up the jet it is at time 0, 0..1 by ratio
            public Vec3d Off;                       // where it lies from the middle of the jet, in the jet's half-widths
            public double Size;                     // across, in half-widths
            public double Shine;                    // what it adds at its middle, once it is fully there
        }

        readonly Vec3d[] middle = new Vec3d[Steps + 1];
        readonly double[] half = new double[Steps + 1];
        readonly Place[] places = new Place[PerJet];

        // sign: 1 for the north jet, -1 for the south. The rest is what SkyMath.JetAt takes, in horizon radii.
        public JetKnots(int sign, double length, double opening, double wobble, double collimation)
        {
            Vec3d axis = new Vec3d(0, sign, 0), side = new Vec3d(sign, 0, 0);
            for (int j = 0; j <= Steps; j++)
            {
                double d = Math.Max(Launch, length * Math.Pow(Foot, 1 - (double)j / Steps));
                JetSample s = SkyMath.JetAt(axis, side, Launch, length, d, opening, wobble, collimation);
                middle[j] = s.Offset;
                half[j] = s.HalfWidth;
            }
            for (int i = 0; i < PerJet; i++)
            {
                int n = sign > 0 ? i : i + PerJet;  // the two jets are not copies of each other
                double out_ = Scatter * Math.Sqrt(Chance(n, 2)), round = 2 * Math.PI * Chance(n, 3);
                places[i] = new Place
                {
                    Start = (i + 0.8 * Chance(n, 1)) / PerJet,
                    Off = side * (out_ * Math.Cos(round)) + new Vec3d(0, 0, 1) * (out_ * Math.Sin(round)),
                    Size = Width * 2 * (0.7 + 0.6 * Chance(n, 4)),
                    Shine = Light * (0.6 + 0.8 * Chance(n, 5))
                };
            }
        }

        public Knot At(int i, double seconds)
        {
            Place p = places[i];
            double u = Part(p.Start + seconds / RunSeconds), step = u * Steps;
            int j = Math.Min((int)step, Steps - 1);
            double t = step - j, width = half[j] + (half[j + 1] - half[j]) * t;
            Knot k = new Knot();
            k.At = middle[j] + (middle[j + 1] - middle[j]) * t + p.Off * width;
            k.Size = p.Size * width;
            // born and die unseen
            double shown = Smooth(0, 0.08, u) * (1 - Smooth(0.85, 1, u));
            float f = (float)u;
            k.Colour = new Rgba(0.62f - 0.22f * f, 0.80f - 0.20f * f, 1f, (float)(p.Shine * shown));
            return k;
        }

        // How much of a knot an eye gets. None where the sight runs within a few degrees of the jet, all of it from about
        // thirty degrees off: looking down a jet, its far knots lie one behind another. And none of a knot the camera is
        // about to fly into, which would cover the screen.
        public static double Share(Vec3d knot, double size, Vec3d eye)
        {
            Vec3d v = knot - eye;
            double far = v.Length;
            if (!(far > 0) || !(size > 0)) return 0;
            double sine = Math.Sqrt(v.x * v.x + v.z * v.z) / far;       // of the angle to the jets' axis, +Y
            return Smooth(0.07, 0.5, sine) * Smooth(1, 3, far / size);
        }

        static double Part(double x) { return x - Math.Floor(x); }

        static double Smooth(double from, double to, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        // the same number between 0 and 1 for the same knot and purpose, every frame
        static double Chance(int knot, int purpose)
        {
            unchecked
            {
                uint h = (uint)(knot * 374761393 + purpose * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (double)0x1000000;
            }
        }
    }
}
