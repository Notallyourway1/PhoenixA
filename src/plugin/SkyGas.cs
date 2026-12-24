using System;

// A body of gas laid along a line: broad faint veils of light with soft sides, strands of it wound round one another in them, and fine
// threads in every strand. The eruptions and the arches at a star's edge are made of it. No picture is stretched over it: a picture of
// threads laid along a band that gets broader or narrower breaks into saw teeth, and looks like hair from near by.
// Engine-free like SkyShapes.
//
// To draw one: lay the line (Lay for a loop that stands on the star, or fill At), fill Wide and Light for each point, call
// Across, then Weave. The line is kept here and not made anew each time, because this runs every frame, and always on one thread.
namespace PhoenixSky
{
    internal static class SkyGas
    {
        internal const int Most = 72;           // the points a line may have
        // where the line runs (metres from the camera), two ways across it at each point, half its width (metres), and how bright
        // it is there, 0..1
        internal static readonly Vec3d[] At = new Vec3d[Most], Out = new Vec3d[Most], Over = new Vec3d[Most];
        internal static readonly double[] Wide = new double[Most], Light = new double[Most];
        static readonly double[] Tight = new double[Most], Step = new double[Most];

        // Half the width of the finest line there is, as a share of its distance: any finer and it would flicker.
        internal const double Finest = 0.0017;

        static double H(int seed, int which) { return SkyNoise.Hash(seed, which); }
        static double Clamp01(double v) { return v > 0 ? (v < 1 ? v : 1) : 0; }      // NaN gives 0
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        // ---- a loop standing on the star ----

        // Its line: a low round arch, or one blown up into a bulb that is broadest at two thirds of its height. In radii of the star.
        internal struct Arch
        {
            public double Feet, Bulb, Tall;          // half the way between its feet; how far it swells beyond them; how high its top stands
            public double Skew, Turn, Lean;          // how much higher one shoulder is; radians its top is turned round; how far over it hangs
            public double Sway, Age;                 // how far it is bent out of its shape, as a share of its height; what changes that
            public double Loose, Whip;               // how far one foot has come free, 0..1, and how far aside it is flung
            public bool First;                       // it is the first foot that comes free
            public int Seed;

            // Where it is at s, 0 at its first foot and pi at the other: along from foot to foot, up, and aside.
            internal Vec3d Point(double s)
            {
                double sin = Math.Max(0, Math.Sin(s)), cos = Math.Cos(s), tall = Math.Max(0.02, Tall);
                // its top is as round as it is wide: any flatter, and it would have shoulders. And its legs stand up from its feet.
                double broad = Feet + 2 * Bulb, waist = Math.Max(0.01, Math.Max(Feet, 0.56 * Feet + 0.70 * Bulb));
                double top = Math.Max(1, Math.Min(2.8, broad * broad / (tall * waist)));
                double x = Feet * cos + 2 * Bulb * cos * Math.Pow(sin, Math.Max(2.2, top + 0.2));
                double y = Tall * Math.Pow(sin, top) * (1 + Skew * cos * sin);
                double turn = Turn * sin * sin, z = x * Math.Sin(turn) + Lean * y * y / tall;
                x *= Math.Cos(turn);
                double bend = Sway * Tall * sin, p = Seed % 628 * 0.01;
                x += bend * (0.75 * Math.Sin(1.9 * s + p + 0.11 * Age) + 0.18 * Math.Sin(3.7 * s + 2.3 * p - 0.13 * Age));
                y += bend * (0.50 * Math.Sin(2.3 * s + 1.7 * p - 0.09 * Age) + 0.14 * Math.Sin(4.1 * s + 3.1 * p + 0.12 * Age));
                z += bend * (0.95 * Math.Sin(2.0 * s + 2.9 * p + 0.10 * Age) + 0.22 * Math.Sin(3.9 * s + 0.7 * p - 0.12 * Age));
                if (!(Loose > 0)) return new Vec3d(x, y, z);
                double free = First ? 1 - s / Math.PI : s / Math.PI;
                free *= free * Loose;
                return new Vec3d(x * (1 + 0.5 * free), y + 0.75 * Tall * free, z + Whip * free);
            }
        }

        static readonly double[] Gone = new double[65];

        // Lays a loop's line, its points evenly far apart all along it. up: out of the star; along: from foot to foot; third: square to both.
        internal static void Lay(int points, Vec3d centre, double radius, Vec3d up, Vec3d along, Vec3d third, Arch a)
        {
            int fine = Gone.Length - 1;
            Vec3d last = a.Point(0);
            for (int i = 1; i <= fine; i++)
            {
                Vec3d at = a.Point(Math.PI * i / fine);
                Gone[i] = Gone[i - 1] + (at - last).Length;
                last = at;
            }
            double low = Math.Sqrt(Math.Max(0, 1 - a.Feet * a.Feet)) - 0.004;        // its feet stand just under the face
            for (int i = 0, k = 1; i < points; i++)
            {
                double way = Gone[fine] * i / (points - 1);
                while (k < fine && Gone[k] < way) k++;
                double step = Gone[k] - Gone[k - 1];
                Vec3d at = a.Point(Math.PI * (k - 1 + (step > 0 ? Clamp01((way - Gone[k - 1]) / step) : 0)) / fine);
                At[i] = centre + (up * (low + at.y) + along * at.x + third * at.z) * radius;
            }
        }

        // ---- its gas ----

        // Works out the ways across the line, and narrows it where it bends too sharply for its width: a thread on the inner side of
        // such a bend would run backwards. flat: square to the plane it mostly lies in.
        internal static void Across(int points, Vec3d flat)
        {
            for (int i = 0; i < points; i++)
            {
                Vec3d a = At[i] - At[Math.Max(0, i - 1)], b = At[Math.Min(points - 1, i + 1)] - At[i], on = (a + b).Normalized;
                // carried along the line from its start, so that it never turns over
                Vec3d o = i == 0 ? Vec3d.Cross(on, flat) : Out[i - 1] - on * Vec3d.Dot(on, Out[i - 1]);
                if (!(o.Length > 1e-9)) o = SkyMath.RibbonSide(on, flat);
                Out[i] = o.Normalized;
                Over[i] = Vec3d.Cross(on, Out[i]);
                Step[i] = b.Length;
                double turn = i > 0 && i < points - 1 ? (b.Normalized - a.Normalized).Length : 0;
                Tight[i] = turn > 1e-6 ? 0.50 * 0.5 * (a.Length + b.Length) / turn : double.MaxValue;
            }
            for (int i = 1; i < points; i++) Tight[i] = Math.Min(Tight[i], Tight[i - 1] + 0.22 * Step[i - 1]);        // (it narrows towards such a bend, and widens again after it)
            for (int i = points - 2; i >= 0; i--) Tight[i] = Math.Min(Tight[i], Tight[i + 1] + 0.22 * Step[i]);
            for (int i = 0; i < points; i++) Tight[i] = Math.Min(Wide[i], Tight[i]);
            for (int i = 0; i < points; i++)
                Wide[i] = 0.25 * Tight[Math.Max(0, i - 1)] + 0.5 * Tight[i] + 0.25 * Tight[Math.Min(points - 1, i + 1)];
        }

        // How the gas along a line is made up.
        internal struct Make
        {
            public int Strands, Threads, Seed;       // the strands wound round one another (up to 8), and how many fine threads there are in all of them together
            public double Twist, Phase;              // turns the strands make round the line from end to end; how far round they have turned (radians)
            public double Flow;                      // how far its clots have run
            public bool Drains;                      // they run from its middle down to both its ends, or else along it
            public double Fray;                      // 0: every thread is as long as the line; 1: they end anywhere along it
            public double Broad;                     // how broad a veil may get, as a share of its distance
            public double Soft;                      // how far its fine threads are lost in the strands, 0..1
        }

        const int Veils = 3, MostStrands = 8;
        static readonly Vec3d[][] Axis = Rows<Vec3d>();          // where each strand runs, and how much gas it has there
        static readonly double[][] Thick = Rows<double>();
        static readonly double[] SlowSin = new double[Most], SlowCos = new double[Most], Ends = new double[Most];

        static T[][] Rows<T>()
        {
            T[][] rows = new T[MostStrands][];
            for (int i = 0; i < rows.Length; i++) rows[i] = new T[Most];
            return rows;
        }

        // The gas along the line laid in At, Wide and Light. All of it together is about as bright as "light" says, however many threads
        // there are. soft: a soft dot, whose middle row is a line with soft sides. cool, hot: its colour where it is thin and where it is thick.
        internal static void Weave(ISkyMesh soft, int points, Rgba cool, Rgba hot, double light, Make m)
        {
            double widest = 0, brightest = 0;       // how broad it is seen at most, in halves of the finest line there is; and how bright it is
            for (int i = 0; i < points; i++)
            {
                widest = Math.Max(widest, Wide[i] / Math.Max(1, At[i].Length) / Finest);
                brightest = Math.Max(brightest, light * Light[i]);
            }
            if (!(brightest > 1.0 / 1024)) return;  // (behind the star, mostly: then there is nothing to work out)
            Strands(points, m);
            for (int i = 0; i < points; i++)
            {
                double slow = 5.7 * i / (points - 1);
                SlowSin[i] = Math.Sin(slow);
                SlowCos[i] = Math.Cos(slow);
            }
            double near = SkyShapes.Smooth(0.7, 2.5, 0.12 * widest);          // near enough to tell its threads apart
            for (int k = 0; k < Veils + m.Strands + m.Threads; k++)
            {
                bool veil = k < Veils, strand = !veil && k < Veils + m.Strands;
                double own = H(m.Seed, 4000 + k), more = H(m.Seed, 4040 + k), off, broad, shine, frays;
                if (veil)
                {
                    off = 0.10 + 0.20 * more;
                    broad = k == 0 ? 2.1 : 0.95 + 0.30 * own;                 // the first is the glow round all of it
                    shine = k == 0 ? 0.13 : 0.24;
                    frays = 0.25;
                }
                else if (strand)
                {
                    off = 0;
                    broad = 0.46 + 0.22 * own;
                    shine = (1.25 - 0.35 * near) / m.Strands;
                    frays = 0.45;
                }
                else
                {
                    double fine = (k - Veils - m.Strands + 0.5) / m.Threads;
                    off = 0.08 + 0.36 * Math.Sqrt(more);
                    broad = 0.20 * Math.Pow(0.32, fine) * (0.8 + 0.4 * own);
                    // from far off they cannot be told apart, and as lines they would look like wire: only the strands are left then
                    shine = (0.35 + 0.65 * fine) * (0.35 + 1.3 * own * own) * (1 - m.Soft) * 11 / m.Threads * SkyShapes.Smooth(0.7, 2.5, widest * broad);
                    frays = 0.75;
                }
                // (no part of a veil is brighter than 1.45 times that, of a strand 1.7 times, of a thread 2.64 times: see Line)
                if (brightest * shine * (veil ? 1.45 : strand ? 1.7 : 2.64) > 1.0 / 255)
                    Line(soft, points, cool, hot, light * shine, m, k, own, more, off, broad, 1 - m.Fray * frays * H(m.Seed, 4120 + k));
            }
            EndOn(soft, points, Rgba.Lerp(cool, hot, 0.3f), light, m.Broad);
        }

        // One veil, strand or thread of it. off: how far from its strand it winds, and broad: half its breadth, as shares of the line's half width;
        // ends: how far along the line it gets
        static void Line(ISkyMesh soft, int points, Rgba cool, Rgba hot, double shine, Make m, int k, double own, double more, double off, double broad, double ends)
        {
            bool veil = k < Veils, strand = !veil && k < Veils + m.Strands;
            int group = veil ? 0 : (k - Veils) % m.Strands;
            // its way round its strand, a step at a time, and how far it strays from it
            double start = 2 * Math.PI * (k * 0.381966 + 0.25 * own) + 0.6 * m.Phase, step = 2 * Math.PI * m.Twist * (0.6 + 0.9 * more) / (points - 1);
            double cos = Math.Cos(start), sin = Math.Sin(start), stepCos = Math.Cos(step), stepSin = Math.Sin(step), strays = 6.28 * more - 0.17 * m.Phase;
            double straysSin = 0.22 * Math.Sin(strays), straysCos = 0.22 * Math.Cos(strays), broadest = m.Broad * (k == 0 ? 2 : 1);
            double flow = m.Flow * (0.7 + 0.6 * own), salt = k * 5.1 + m.Seed % 61, clot = 0, next = Clot(0, flow, salt, m.Drains);
            bool frays = m.Fray > 0;
            Vec3d[] axis = veil ? At : Axis[group];
            double[] thicks = Thick[group];
            for (int i = 0; i < points; i++)
            {
                bool even = i % 2 == 0;
                // (its clots are far longer than its pieces: every other point is enough. A strand has its own instead)
                if (even && !strand) { clot = next; next = Clot((double)Math.Min(points - 1, i + 2) / (points - 1), flow, salt, m.Drains); }
                double thin = even ? clot : 0.5 * (clot + next), thick = veil ? 0 : thicks[i];
                double shows = Light[i] * shine * (veil ? 0.35 + 1.1 * thin : strand ? 0.10 + 1.6 * thick : (0.10 + 1.5 * thin * thin) * (0.35 + 1.3 * thick));
                if (frays) shows *= SkyShapes.Smooth(0, 0.35, ends - (double)i / (points - 1));
                Vec3d at = axis[i];
                if (!strand)
                {
                    double away = off * (1 + SlowSin[i] * straysCos + SlowCos[i] * straysSin) * Wide[i], one = away * cos, two = away * sin, turned = cos * stepCos - sin * stepSin;
                    sin = sin * stepCos + cos * stepSin;
                    cos = turned;
                    Vec3d a = Out[i], b = Over[i];
                    at.x += a.x * one + b.x * two;
                    at.y += a.y * one + b.y * two;
                    at.z += a.z * one + b.z * two;
                }
                double hue = veil ? 0.2 * thin : strand ? 0.55 * thick : 0.15 + 0.7 * thin * thin;
                Line(i, at, Wide[i] * broad, broadest, With(Rgba.Lerp(cool, hot, (float)hue), shows));
            }
            SkyWind.Ribbon(soft, points, true);
        }

        // A point of a line with soft sides (then SkyWind.Ribbon joins them): half as broad as "wanted" (metres), no broader than "most" of
        // its distance, and only dimmer where it would be finer than can be shown.
        internal static void Line(int i, Vec3d at, double wanted, double most, Rgba tone)
        {
            double far = Math.Sqrt(at.x * at.x + at.y * at.y + at.z * at.z), least = Finest * far, half = wanted < most * far ? wanted : most * far;
            if (half < least) { tone.a *= (float)(half / least); half = least; }
            SkyWind.Put(i, at, half, tone, 0.5f);
        }

        // how thick the gas of a thread is, a share of the way along its line. flow: how far its clots have run; salt: its own
        static double Clot(double q, double flow, double salt, bool drains)
        {
            double x = 2 * q - 1;
            return SkyNoise.Value((drains ? 1.8 * Math.Abs(x) : 3.4 * q) - flow, salt + 0.8 * x);
        }

        // where the strands run, wound round the line, and how much gas each has where: some carry more than others
        static void Strands(int points, Make m)
        {
            for (int g = 0; g < m.Strands; g++)
            {
                double start = 2 * Math.PI * (g + 0.35 * H(m.Seed, 4160 + g)) / m.Strands + m.Phase, turns = 2 * Math.PI * m.Twist * (0.85 + 0.3 * H(m.Seed, 4170 + g));
                double bends = 6.28 * H(m.Seed, 4180 + g), breathes = 2.1 * g + 0.19 * m.Phase, salt = g * 3.3 + m.Seed % 47;
                Vec3d[] axis = Axis[g];
                double[] thick = Thick[g];
                for (int i = 0; i < points; i++)
                {
                    double q = (double)i / (points - 1), turn = start + turns * q + 0.35 * Math.Sin(3.3 * q + bends), far = 0.50 * (1 + 0.22 * Math.Sin(4.3 * q + breathes)) * Wide[i];
                    double one = far * Math.Cos(turn), two = far * Math.Sin(turn);
                    Vec3d at = At[i], a = Out[i], b = Over[i];
                    axis[i] = new Vec3d(at.x + a.x * one + b.x * two, at.y + a.y * one + b.y * two, at.z + a.z * one + b.z * two);
                    thick[i] = SkyNoise.Value(0.7 * ((m.Drains ? 1.8 * Math.Abs(2 * q - 1) : 3.4 * q) - m.Flow) + 7.7, salt);
                }
            }
        }

        // Where the line runs towards the camera or away from it all its threads fade out (SkyWind.Ribbon), or they would fold over. There the gas
        // is seen end on: a soft round glow. Without it a loop seen from its end was torn open at its top.
        static void EndOn(ISkyMesh dots, int points, Rgba tone, double light, double broad)
        {
            double all = 0;
            for (int i = 0; i < points; i++)
            {
                Vec3d on = At[Math.Min(points - 1, i + 1)] - At[Math.Max(0, i - 1)];
                double whole = on.Length * At[i].Length;
                all += Ends[i] = whole > 0 ? 1 - SkyShapes.Smooth(0.10, 0.65, Vec3d.Cross(on, At[i]).Length / whole) : 0;
            }
            // (they lie one behind another: together they are as bright as the gas is from the side)
            light *= 0.9 / Math.Max(1, all);
            for (int i = 0; i < points; i++)
            {
                double shows = light * Light[i] * Ends[i], half = Math.Min(1.15 * Wide[i], 1.5 * broad * At[i].Length);
                if (!(shows > 1.0 / 1024)) continue;
                Vec3d right, up;
                SkyShapes.Facing(At[i], Out[i], out right, out up);
                SkyShapes.Billboard(dots, At[i], right * half, up * half, With(tone, shows));
            }
        }
    }
}
