using System;

// The wind a star blows off: short streaks of gas leaving it in all directions, gathered into a few streams that the
// star's turning winds into a spiral, and now and then a whole cloud thrown out behind a bright front.
// Engine-free like SkyShapes. How strong, far, fast and wound it is comes from the star's GlowStyle.
namespace PhoenixSky
{
    public static class SkyWind
    {
        internal const int CloudPuffs = 34, FrontPoints = 28, BandPoints = 30, MostBandPoints = 120, BandThreads = 6, Arcs = 12, Veils = 4;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);

        static double Frac(double v) { return v - Math.Floor(v); }
        static double Clamp01(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        // A soft band of light through a line of points, always turned to the camera. Where the line comes straight at the
        // camera the band would fold over itself, a hard-edged bow tie: that piece fades out as it gets there.
        internal const int Longest = 192;           // the points such a line may have (SkyGas.Most of a loop's, SkyStream's many more)
        static readonly Vec3d[] LineAt = new Vec3d[Longest], LineSide = new Vec3d[LineAt.Length], LineOn = new Vec3d[LineAt.Length];
        static readonly double[] LineHalf = new double[LineAt.Length], LineRoom = new double[LineAt.Length], LineStep = new double[LineAt.Length], LineWay = new double[LineAt.Length],
                                 LineFar = new double[LineAt.Length], LineBroadside = new double[LineAt.Length];
        static readonly Rgba[] LineTone = new Rgba[LineAt.Length];
        static readonly float[] LineU = new float[LineAt.Length];

        internal static void Put(int i, Vec3d at, double half, Rgba tone, float u)
        {
            LineAt[i] = at;
            LineHalf[i] = half;
            LineTone[i] = tone;
            LineU[i] = u;
        }

        // It has dimmed well before that, as it turns end on: a broad one early, because the threads on it are squeezed
        // together lengthwise, into saw teeth. thread: a narrow one, which narrows more instead, or it would be a stack of bars.
        // One with no light anywhere, as behind the star, is not laid at all.
        internal static void Ribbon(ISkyMesh mesh, int points, bool thread)
        {
            float brightest = 0;
            for (int i = 0; i < points; i++)
                if (LineTone[i].a > brightest) brightest = LineTone[i].a;
            if (!(brightest > 1f / 255)) return;
            // (written out in numbers: this runs for tens of thousands of points a picture)
            Vec3d from = LineAt[0], here = from;
            for (int i = 0; i < points; i++)
            {
                Vec3d at = here, to = i + 1 < points ? LineAt[i + 1] : at;
                double x = to.x - from.x, y = to.y - from.y, z = to.z - from.z, far = at.x * at.x + at.y * at.y + at.z * at.z;
                from = at;
                here = to;
                double sx = y * at.z - z * at.y, sy = z * at.x - x * at.z, sz = x * at.y - y * at.x, across = sx * sx + sy * sy + sz * sz, whole = (x * x + y * y + z * z) * far;
                LineFar[i] = far;
                if (across > 1e-12 * whole)
                {
                    double one = 1 / Math.Sqrt(across);
                    LineSide[i] = new Vec3d(sx * one, sy * one, sz * one);
                    LineBroadside[i] = Math.Sqrt(across / whole);
                }
                else
                {
                    LineSide[i] = SkyMath.RibbonSide(at, new Vec3d(x, y, z));
                    LineBroadside[i] = 0;
                }
            }
            Room(points, thread);
            int previous = -1;
            double before = 1;
            Vec3d next = LineSide[0];
            for (int i = 0; i < points; i++)
            {
                Vec3d at = LineAt[i], side = next;
                double after = 1, broadside = LineBroadside[i], half = LineHalf[i];
                if (i + 1 < points)
                {
                    next = LineSide[i + 1];
                    after = side.x * next.x + side.y * next.y + side.z * next.z;
                }
                Rgba c = LineTone[i];
                double straight = before < after ? before : after;
                if (straight < 0.97) c.a *= (float)SkyShapes.Smooth(0.30, 0.97, straight);
                if (broadside < 0.85) c.a *= (float)(thread ? SkyShapes.Smooth(0.10, 0.65, broadside) : SkyShapes.Smooth(0.28, 0.85, broadside));
                before = after;
                if (thread) half *= 0.3 + 0.7 * broadside;
                if (half > LineRoom[i]) half = LineRoom[i];
                double x = side.x * half, y = side.y * half, z = side.z * half;
                int index = mesh.Add(new Vec3d(at.x - x, at.y - y, at.z - z), LineU[i], 0f, c);
                mesh.Add(new Vec3d(at.x + x, at.y + y, at.z + z), LineU[i], 1f, c);
                if (previous >= 0) mesh.Quad(previous, previous + 1, index, index + 1);
                previous = index;
            }
        }

        // The same for a smooth line of light, as a round brush would paint it: soft dots (glows is SkyTextures.Glow) laid along the line as it is seen, so close
        // together that no single one shows: closer where it turns, and where it is too long for them they are drawn out along it. It has no picture along it that
        // could be squeezed and no sides that could fold over: it keeps its light where it runs at the camera too. The brush is set down softly, and has no end to
        // be seen on what is bright behind it.
        internal static void Stroke(ISkyMesh glows, int points)
        {
            LineStep[0] = LineWay[0] = 0;
            for (int i = 0; i < points; i++)
            {
                double far = Math.Max(1, LineAt[i].Length);
                Vec3d on = LineAt[Math.Min(points - 1, i + 1)] - LineAt[Math.Max(0, i - 1)];
                LineSide[i] = LineAt[i] * (1 / far);                   // here: which way it is seen
                LineRoom[i] = Math.Max(1e-6, LineHalf[i] / far);       // and how broad
                LineOn[i] = (on - LineSide[i] * Vec3d.Dot(on, LineSide[i])).Normalized;
                if (i == 0) continue;
                // how far it is seen to go, in halves of its breadth
                double step = 4 * Math.Asin(Math.Min(1, (LineSide[i] - LineSide[i - 1]).Length / 2)) / (LineRoom[i - 1] + LineRoom[i]);
                LineStep[i] = LineStep[i - 1] + step;
                // and the same with its turns, and with how much it narrows: that is shared out among the dots, and a stretch without light needs hardly any
                LineWay[i] = LineWay[i - 1] + (step + DotTurn * (LineOn[i] - LineOn[i - 1]).Length + DotNarrow * Math.Abs(Math.Log(LineRoom[i] / LineRoom[i - 1])))
                                              * (0.05 + 0.95 * SkyShapes.Smooth(0, 0.06, Math.Max(LineTone[i - 1].a, LineTone[i].a)));
            }
            for (int k = 0, i = 1; k < Dots; k++)
            {
                double way = LineWay[points - 1] * (k + 0.5) / Dots;
                while (i < points - 1 && LineWay[i] < way) i++;
                double step = LineWay[i] - LineWay[i - 1], f = step > 0 ? Clamp01((way - LineWay[i - 1]) / step) : 0;
                DotPoint[k] = i;
                DotPast[k] = f;
                DotWay[k] = LineStep[i - 1] * (1 - f) + LineStep[i] * f;
            }
            for (int k = 0; k < Dots; k++)
            {
                int i = DotPoint[k], before = Math.Max(0, k - 1), after = Math.Min(Dots - 1, k + 1);
                double f = DotPast[k], apart = (DotWay[after] - DotWay[before]) / (after - before), longer = Math.Max(1, apart / DotGap);
                // evenly round from the one point to the next: right beside the camera they may be seen on opposite sides
                double round = Math.Max(1e-6, 2 * Math.Asin(Math.Min(1, (LineSide[i] - LineSide[i - 1]).Length / 2)));
                Vec3d at = (LineSide[i - 1] * Math.Sin((1 - f) * round) + LineSide[i] * Math.Sin(f * round)).Normalized * (LineAt[i - 1].Length * (1 - f) + LineAt[i].Length * f), right, up;
                double half = at.Length * (LineRoom[i - 1] * (1 - f) + LineRoom[i] * f);
                Rgba c = Rgba.Lerp(LineTone[i - 1], LineTone[i], (float)f);
                SkyShapes.Facing(at, LineOn[i - 1] * (1 - f) + LineOn[i] * f, out right, out up);
                // each has the light of as much of the line as it stands for: all together they hide as much as the line is to
                double light = 1 - Math.Pow(1 - Clamp01(c.a), apart / longer / DotLine);
                SkyShapes.Billboard(glows, at, right * half, up * (half * longer), With(c, light * SkyShapes.Smooth(0, 2.5, DotWay[k])));
            }
        }

        const int Dots = 96;
        // all in halves of a dot's breadth: its light along a line through its middle; how far apart they may be, if round; how much a turn counts, for each radian;
        // and how much it counts when the line gets narrower or broader, for each time 2.7
        const double DotLine = 0.811, DotGap = 0.45, DotTurn = 2, DotNarrow = 4;
        static readonly int[] DotPoint = new int[Dots];
        static readonly double[] DotPast = new double[Dots], DotWay = new double[Dots];

        // How wide the band may be at each point: where its line turns sharply on the screen the inner edge of a broad one
        // would run backwards, and fold it into shards. It narrows towards such a turn, and widens again after it. A turn
        // counts whether there is light on it now or not, and the more the sharper it is and the less it is seen end on (where
        // the band has faded out): or a band would change its breadth at once as gas runs through it, or as it moves.
        // Where a line points right at the camera its side flips over from one picture to the next. So a turn is measured as the change of the side times how
        // far the line is turned aside there: that goes through nothing at such a point, and does not leap.
        static void Room(int points, bool thread)
        {
            for (int i = 0; i < points; i++) LineRoom[i] = double.MaxValue;
            bool turns = false;
            for (int i = 0; i + 1 < points; i++)
            {
                Vec3d at = LineAt[i], to = LineAt[i + 1], one = LineSide[i], two = LineSide[i + 1];
                double x = to.x - at.x, y = to.y - at.y, z = to.z - at.z, away = x * at.x + y * at.y + z * at.z;
                LineStep[i] = LineFar[i] > 0 ? Math.Sqrt(Math.Max(0, x * x + y * y + z * z - away * away / LineFar[i])) : 0;       // (0 right at the camera)
                if (!(LineStep[i] > 0)) continue;             // both in one place, or in one line of sight: which way it runs says nothing there
                x = two.x - one.x;
                y = two.y - one.y;
                z = two.z - one.z;
                double here = LineBroadside[i], next = LineBroadside[i + 1], most = here > next ? here : next;
                double turn = here * next * (x * x + y * y + z * z);
                if (most < 0.5) turn += (here - next) * (here - next) * (1 - SkyShapes.Smooth(0.2, 0.5, most));
                turn = Math.Sqrt(turn) / (most > 0.25 ? most : 0.25);
                if (most < 0.6) turn *= thread ? SkyShapes.Smooth(0.10, 0.30, most) : SkyShapes.Smooth(0.28, 0.60, most);
                turn -= 0.015;                                // (what so small a turn folds nobody can see)
                if (!(turn > 0)) continue;
                double room = 0.8 * LineStep[i] / turn;
                if (room < LineRoom[i]) LineRoom[i] = room;
                LineRoom[i + 1] = room;
                turns = true;
            }
            if (!turns) return;
            double wide = LineRoom[0];
            for (int i = 1; i < points; i++)
            {
                wide += 0.6 * LineStep[i - 1];
                if (wide < LineRoom[i]) LineRoom[i] = wide; else wide = LineRoom[i];
            }
            for (int i = points - 2; i >= 0; i--)
            {
                wide += 0.6 * LineStep[i];
                if (wide < LineRoom[i]) LineRoom[i] = wide; else wide = LineRoom[i];
            }
        }

        // How much of a light at "point" reaches the eye past the star: all of it beside the star, "across" of it in
        // front of the face, none from behind. It changes over a rim just inside the star's edge (from "rim" of its radius
        // on), never at once, so that nothing blinks as it goes behind or comes round. (Near to, the star's own ball hides
        // what is behind it.)
        // half: of its breadth, for a broad light. That has half its glow beside the star when its middle is at the edge: its rim is as wide as it is broad.
        public static double Shows(Vec3d point, Vec3d centre, double radius, double across, double rim = 0.88, double half = 0)
        {
            // (written out in numbers, and in squares as far as it can be: this runs for ten thousand points a picture)
            double x = point.x, y = point.y, z = point.z, far = x * x + y * y + z * z;
            if (!(far > 0)) return 1;
            double along = centre.x * x + centre.y * y + centre.z * z;         // how far down this line of sight the star is, times how far the point is
            if (!(along > 0)) return 1;
            double cx = centre.y * z - centre.z * y, cy = centre.z * x - centre.x * z, cz = centre.x * y - centre.y * x;
            double aside = (cx * cx + cy * cy + cz * cz) / far;                // and how far from its middle the line passes
            if (aside >= radius * radius) return 1;
            if (half > 0)
            {
                double broad = 1 - 0.8 * half * centre.Length / (radius * Math.Max(1e-9 * radius, Math.Sqrt(far)));
                if (broad < rim) rim = broad > 0.15 ? broad : 0.15;
            }
            double beside = SkyShapes.Smooth(rim * radius, radius, Math.Sqrt(aside));
            return beside + (1 - beside) * (along < far ? 0 : across);
        }

        internal struct Frame
        {
            public Vec3d One, Two, Pole;

            // pole: the axis the star turns on; meridian: any direction that turns with the world frame
            public Frame(Vec3d pole, Vec3d meridian)
            {
                Pole = pole.Normalized;
                Vec3d one = meridian - Pole * Vec3d.Dot(meridian, Pole);
                if (!(one.Length > 1e-6)) one = Vec3d.Cross(Pole, Math.Abs(Pole.x) < 0.9 ? new Vec3d(1, 0, 0) : new Vec3d(0, 0, 1));
                One = one.Normalized;
                Two = Vec3d.Cross(Pole, One).Normalized;
            }

            public Vec3d Direction(double latitude, double longitude)
            {
                double up = Math.Sin(latitude), flat = Math.Cos(latitude), one = flat * Math.Cos(longitude), two = flat * Math.Sin(longitude);
                return new Vec3d(One.x * one + Two.x * two + Pole.x * up, One.y * one + Two.y * two + Pole.y * up, One.z * one + Two.z * two + Pole.z * up);
            }
        }

        // centre: from the camera; radius: the star's, same units; pole and meridian: see Frame.
        // soft: a soft dot, stretched, whose middle row is a line with soft sides; puffs: a ragged cloud.
        public static void Draw(ISkyMesh soft, ISkyMesh puffs, Vec3d centre, Vec3d pole, Vec3d meridian, double radius, GlowStyle s,
                                Rgba colour, double seconds, float strength)
        {
            if (!(strength > 0) || !(radius > 0) || !(s.Wind > 0) || !(s.WindReach > 1.5)) return;
            Frame f = new Frame(pole, meridian);
            Bands(soft, f, centre, radius, s, colour, seconds, strength * s.Wind);
            Streaks(soft, f, centre, radius, s, colour, seconds, strength * s.Wind);
            // (a calm star's eruptions are only a little fainter than a stormy one's: it is its wind that is thin)
            if (s.Eruptions > 0) SkyEruptions.Draw(soft, puffs, f, centre, radius, s, colour, seconds, strength * 0.75 * Math.Sqrt(s.Wind));
        }

        // where stream k leaves the star (before its turning), and how high
        static void Stream(GlowStyle s, int k, int streams, out double latitude, out double longitude)
        {
            latitude = (SkyNoise.Hash(s.Seed + k, 604) - 0.5) * 0.9;
            longitude = 2 * Math.PI * (k + 0.5 * SkyNoise.Hash(s.Seed + k, 606)) / streams;
        }

        static readonly double[] BandFar = new double[MostBandPoints];
        // and what is the same for all of a star's lines so far out: how far round from where it leaves (cosine and sine, times how far out: metres), its light, its colour
        static readonly double[] BandCos = new double[MostBandPoints], BandSin = new double[MostBandPoints], BandLight = new double[MostBandPoints];
        static readonly Rgba[] BandTone = new Rgba[MostBandPoints];

        // How far out the points of a star's streams lie (BandFar, in its radii), and how many they are. A stream turns by as much from each to the next: it is
        // wound up most near the star, and one that goes round more needs more of them, or it is a chain of straight pieces. winding: radians for each radius.
        static int LayStreams(double winding, double from, double to)
        {
            winding = Math.Max(1e-4, Math.Abs(winding));
            // how far it has turned so far out: as far as it has gone round the star, and as far as it leans away from the way out
            double start = winding * from + Math.Atan(winding * from), all = winding * to + Math.Atan(winding * to) - start, r = from;
            int points = Math.Max(BandPoints, Math.Min(MostBandPoints, 2 + (int)(all / 0.115)));
            for (int i = 0; i < points; i++)
            {
                double wanted = start + all * i / (points - 1);
                for (int k = 0; k < 3; k++) r -= (winding * r + Math.Atan(winding * r) - wanted) / (winding * (1 + 1 / (1 + winding * winding * r * r)));
                BandFar[i] = r;
            }
            return points;
        }

        // The streams themselves: broken spiral tongues of gas, each a broad faint veil with soft threads in it, and clumps riding outwards
        // along them.
        static void Bands(ISkyMesh mesh, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, double strength)
        {
            double span = s.WindReach - 1, spin = s.WindWinding * s.WindSpeed;
            int points = LayStreams(s.WindWinding, 1.05, 1.05 + 0.85 * span);
            // no clump is so short that it slips through between two points (they are farthest apart at the end): a magnetar's wind reaches ten times as far
            // as others do, and flickered
            double clumps = Math.Min(Math.Min(1.3, 0.65 * (BandPoints - 1) / (0.85 * span)), 0.65 / (BandFar[points - 1] - BandFar[points - 2]));
            int streams = Math.Max(1, s.WindStreams);
            // where a stream crosses the star's edge it dims, the more gently the faster it sweeps across: a magnetar's goes round in under four seconds
            double rim = Math.Max(0.2, Math.Min(0.88, 1.6 - 0.85 * Math.Abs(spin))), blown = s.WindSpeed * seconds;
            for (int i = 0; i < points; i++)
            {
                double r = BandFar[i], q = Clamp01((r - 1.05) / (0.85 * span)), round = s.WindWinding * (r - 1);
                BandCos[i] = radius * r * Math.Cos(round);
                BandSin[i] = radius * r * Math.Sin(round);
                BandLight[i] = strength * SkyShapes.Smooth(0, 0.12, q) * Math.Pow(1 - q, 1.3);
                BandTone[i] = Rgba.Lerp(colour, White, (float)(0.3 * (1 - q)));
            }
            for (int k = 0; k < streams; k++)
            {
                double latitude, start;
                Stream(s, k, streams, out latitude, out start);
                start += spin * seconds;
                for (int n = 0; n <= BandThreads; n++)
                {
                    bool veil = n == 0;
                    double own = SkyNoise.Hash(s.Seed + k * 17, 610 + n), turn = 2 * Math.PI * (n * 0.381966 + 0.3 * own);
                    double off = veil ? 0 : 0.085 * Math.Sqrt((n - 0.4 * own) / BandThreads);
                    double north = latitude + off * Math.Cos(turn), east = start + off * Math.Sin(turn);
                    // its way out of the star is that of the point where it leaves, turned back the more the farther out it is (Frame.Direction)
                    double up = Math.Sin(north), ahead = Math.Cos(north) * Math.Cos(east), aside = Math.Cos(north) * Math.Sin(east), salt = k * 7.3 + 2.7 * n + s.Seed % 41;
                    double broadest = veil ? 0.05 : 0.02, thick = veil ? 0.10 : 0.11, thin = 0.6 + 0.8 * own;
                    for (int i = 0; i < points; i++)
                    {
                        double r = BandFar[i], cos = BandCos[i], sin = BandSin[i], one = ahead * cos + aside * sin, two = aside * cos - ahead * sin, high = up * radius * r;
                        Vec3d at = new Vec3d(centre.x + f.One.x * one + f.Two.x * two + f.Pole.x * high, centre.y + f.One.y * one + f.Two.y * two + f.Pole.y * high,
                                             centre.z + f.One.z * one + f.Two.z * two + f.Pole.z * high);
                        double away = at.Length, clump = SkyNoise.Value((r - blown) * clumps, salt);
                        // mostly thin, with thick knots: an even ribbon reads as a pipe
                        double half = radius * (veil ? (0.09 + 0.09 * r) * (0.6 + 0.8 * clump) : (0.016 + 0.018 * r) * thin);
                        double light = thick * BandLight[i] * (0.1 + 2.4 * clump * clump) * SkyShapes.Smooth(0.5, 2.5, away / radius)
                                       * Shows(at, centre, radius, 0.15, rim, Math.Min(half, broadest * away));        // across the face a band is a smear of paint
                        SkyGas.Line(i, at, half, broadest, With(BandTone[i], light));
                    }
                    Ribbon(mesh, points, true);
                }
            }
        }

        static void Streaks(ISkyMesh mesh, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, double strength)
        {
            double span = s.WindReach - 1, spin = s.WindWinding * s.WindSpeed;     // so that each streak flies straight out
            int streams = Math.Max(1, s.WindStreams);
            for (int i = 0; i < s.WindCount; i++)
            {
                int seed = s.Seed + i * 13;
                double t = Frac(seconds * s.WindSpeed * (0.75 + 0.5 * SkyNoise.Hash(seed, 601)) / span + SkyNoise.Hash(seed, 602));
                double light = 0.24 * strength * SkyShapes.Smooth(0, 0.07, t) * Math.Pow(1 - t, 1.1) * (0.45 + 0.55 * SkyNoise.Hash(seed, 603));
                if (!(light > 1.0 / 255)) continue;

                double latitude, longitude;
                if (i % 5 < 3)
                {
                    // in a stream: they all leave from about the same spot, which the star carries round
                    int k = i % streams;
                    Stream(s, k, streams, out latitude, out longitude);
                    latitude += (SkyNoise.Hash(seed, 605) - 0.5) * 0.35;
                    longitude += (SkyNoise.Hash(seed, 607) - 0.5) * 0.4;
                    light *= 1.2;
                }
                else
                {
                    double z = 2 * SkyNoise.Hash(seed, 608) - 1;            // thicker round the middle than at the poles
                    latitude = Math.Asin(Math.Sign(z) * Math.Pow(Math.Abs(z), 1.4));
                    longitude = 2 * Math.PI * SkyNoise.Hash(seed, 609);
                }
                longitude += spin * seconds;

                double at = 1.06 + (span - 0.06) * Math.Pow(t, 1.2);        // it gathers speed on the way out
                double from = Math.Max(1.01, 0.87 * at - 0.30);     // long, but soft: many short bright ones are a shower of needles
                Vec3d head = centre + f.Direction(latitude, longitude - s.WindWinding * (at - 1)) * (radius * at);
                Vec3d tail = centre + f.Direction(latitude, longitude - s.WindWinding * (from - 1)) * (radius * from);
                Vec3d along = head - tail;
                double away = head.Length;
                if (!(away > 0) || !(along.Length > 0)) continue;
                // one in the camera's face would lie across the whole view: they fade as they come near
                light *= SkyShapes.Smooth(0.2, 1.5, away / radius) * (1 - SkyShapes.Smooth(0.22, 0.45, along.Length / away));
                // across the face they look like scratches
                double front = light * Shows(head, centre, radius, 0.2), back = light * Shows(tail, centre, radius, 0.2);
                if (!(Math.Max(front, back) > 1.0 / 255)) continue;

                double half = radius * (0.05 + 0.018 * at);
                half = Math.Min(Math.Max(half, 0.0028 * away), 0.016 * away);
                Vec3d side = SkyMath.RibbonSide(head, along) * half;
                Rgba c = Rgba.Lerp(colour, White, (float)(0.4 * (1 - t)));
                int a = mesh.Add(tail - side, 0f, 0f, With(c, back));
                mesh.Add(tail + side, 0f, 1f, With(c, back));
                mesh.Add(head - side, 1f, 0f, With(c, front));
                mesh.Add(head + side, 1f, 1f, With(c, front));
                mesh.Quad(a, a + 1, a + 2, a + 3);
            }
        }

        // One eruption of the rope kind (SkyEruptions says when), built as real ones are: a rope of twisted threads whose
        // feet stay on the star, a bright shell driven ahead of it, and thin gas swept up between the two. life: 0..1 of the
        // rope's own life; its age at its star's pace.
        internal static void Rope(ISkyMesh soft, ISkyMesh puffs, Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, Eruption e,
                                  double life, double strength)
        {
            double reach = SkyEruptions.RopeReach(s, e), front = 1 + (reach - 1) * life;
            // when it is born all its threads lie on top of one another: each shows less then, or they add up to a white pillar
            double light = strength * SkyShapes.Smooth(0, 0.06, life) * Math.Pow(Math.Max(0, 1 - life), 1.3) * (0.36 + 0.64 * SkyShapes.Smooth(0.02, 0.42, life));
            if (!(light > 1.0 / 255)) return;
            int seed = e.Seed;
            double age = e.Age, climbed = age / e.Pace * Math.Min(0.8, s.WindSpeed);       // (its clots go with the wind, which has the star's pace already)
            {
                Vec3d out_ = f.Direction(e.Latitude, e.Longitude);
                Vec3d across = Vec3d.Cross(out_, Math.Abs(Vec3d.Dot(out_, f.Pole)) < 0.9 ? f.Pole : f.One).Normalized;
                double lean = e.Lean;
                Vec3d along = across * Math.Cos(lean) + Vec3d.Cross(out_, across).Normalized * Math.Sin(lean), third = Vec3d.Cross(out_, along).Normalized;
                // the shell glows in the star's own light; the rope is cooler gas: rose on a yellow star, violet on a blue one
                Rgba shell = SkyEruptions.Warm(SkyEruptions.Hot(colour, 0.15), 0.3 * e.Warmth);
                Rgba rope = SkyEruptions.Warm(SkyEruptions.Cool(colour), 0.4 * e.Warmth);
                double turned = 2 * Math.PI * SkyNoise.Hash(seed, 705) + 0.10 * age;

                // the rope: it leaves the star at one foot, stands up and comes back at the other, swelling as it goes
                const int Points = 52;
                double tall = (front - 1) * (0.74 + 0.05 * SkyNoise.Hash(seed, 709));
                SkyGas.Lay(Points, centre, radius, out_, along, third, new SkyGas.Arch
                {
                    Feet = 0.10 + 0.10 * SkyNoise.Hash(seed, 716) + 0.04 * Math.Min(1, tall), Tall = tall, Bulb = (0.27 + 0.25 * SkyNoise.Hash(seed, 704)) * tall,
                    Skew = 0.35 * (SkyNoise.Hash(seed, 706) - 0.5), Turn = 0.9 * (SkyNoise.Hash(seed, 714) - 0.5) * life / (0.3 + life),
                    Lean = 0.3 * (SkyNoise.Hash(seed, 715) - 0.5), Sway = 0.05, Age = age, Seed = seed
                });
                for (int i = 0; i < Points; i++)
                {
                    Vec3d at = SkyGas.At[i];
                    double q = (double)i / (Points - 1), foot = Math.Min(q, 1 - q), away = at.Length;
                    double risen = Clamp01(((at - centre).Length / radius - 1) / Math.Max(0.02, tall));
                    SkyGas.Wide[i] = radius * (0.018 + 0.20 * tall * Math.Pow(risen, 0.8)) * (1 + 0.18 * Math.Sin(5 * q + seed % 29 + 0.05 * age));
                    // the legs thin out as the whole of it leaves; gas thrown straight at the camera would cross the whole view
                    SkyGas.Light[i] = Math.Max(0, 1 - (1 - risen) * Math.Min(0.92, 0.35 + 1.4 * life)) * SkyShapes.Smooth(0, 0.09, foot) * SkyShapes.Smooth(0.2, 1.5, away / radius)
                                      * SkyShapes.Smooth(0.30, 0.85, away / centre.Length) * Shows(at, centre, radius, 0.16);
                }
                SkyGas.Across(Points, third);
                // (its clots climb both legs)
                SkyGas.Weave(soft, Points, rope, Rgba.Lerp(rope, White, 0.5f), light * 1.6, new SkyGas.Make
                {
                    Strands = 5, Threads = 22, Seed = seed, Twist = 1.0, Phase = turned, Flow = -climbed, Drains = true, Broad = 0.06
                });

                // thin gas between the rope and the shell, soft enough that no puff can be picked out
                for (int i = 0; i < CloudPuffs; i++)
                {
                    double off = 0.52 * Math.Sqrt(SkyNoise.Hash(seed, 800 + i)), turn = 2 * Math.PI * SkyNoise.Hash(seed, 900 + i);
                    Vec3d direction = (out_ + (along * Math.Cos(turn) + third * (0.75 * Math.Sin(turn))) * Math.Tan(off)).Normalized;
                    double r = Math.Max(1.05, front * (0.74 + 0.26 * SkyNoise.Hash(seed, 1000 + i)) * (1 - 0.35 * off * off));
                    Vec3d at = centre + direction * (radius * r);
                    Vec3d right, up;
                    SkyShapes.Facing(at, f.Pole, out right, out up);
                    double size = Math.Min(radius * (0.16 + 0.15 * r) * (0.7 + 0.8 * SkyNoise.Hash(seed, 1100 + i)), 0.09 * at.Length);
                    double shows = Shows(at, centre, radius, 0.12, 0.88, size);          // head on, only a faint halo
                    // turned every which way, and slowly tumbling, so that the one picture never shows as a repeat
                    double roll = 2 * Math.PI * SkyNoise.Hash(seed, 1200 + i) + age * 0.3 * (SkyNoise.Hash(seed, 1300 + i) - 0.5);
                    Vec3d one = right * Math.Cos(roll) + up * Math.Sin(roll), two = up * Math.Cos(roll) - right * Math.Sin(roll);
                    double thin = SkyShapes.Smooth(0.2, 1.5, at.Length / radius) * SkyShapes.Smooth(0.30, 0.85, at.Length / centre.Length);
                    SkyShapes.Billboard(puffs, at, one * size, two * size, With(shell, light * 0.26 * thin * shows));
                }

                // the shell: arcs across the way it is going, a little apart in depth, brightest over the top
                Vec3d wing = Vec3d.Cross(centre.Normalized, out_);
                wing = wing.Length > 1e-3 ? wing.Normalized : across;
                Vec3d deep = Vec3d.Cross(out_, wing).Normalized;
                // along the line of sight the arcs would be bare lines crossing in one point
                double aside = SkyShapes.Smooth(0.45, 0.9, Vec3d.Cross(out_, (centre + out_ * (radius * front)).Normalized).Length);
                for (int a = 0; a < Arcs; a++)
                {
                    bool veil = a < Veils;
                    double own = SkyNoise.Hash(seed, 1400 + a), tilt = veil ? (a - 0.5 * (Veils - 1)) * 0.40 : (own - 0.5) * 0.35;
                    double scale = veil ? 1.02 - 0.03 * a : 1.07 - 0.17 * (a - Veils + 0.8 * own) / (Arcs - Veils);
                    Vec3d span = wing * Math.Cos(tilt) + deep * Math.Sin(tilt);
                    for (int i = 0; i < FrontPoints; i++)
                    {
                        double q = (double)i / (FrontPoints - 1), angle = (q - 0.5) * 1.55, off = angle / 0.775;
                        Vec3d direction = out_ * Math.Cos(angle) + span * Math.Sin(angle);
                        double bulge = 1 + 0.018 * Math.Sin(5.1 * q + 6.28 * own + 0.3 * age) + 0.010 * Math.Sin(9.3 * q + seed % 41 - 0.2 * age);
                        Vec3d at = centre + direction * (radius * Math.Max(1.0, front * scale * bulge * (1 - 0.24 * off * off)));
                        double patch = 0.30 + 1.0 * SkyNoise.Value(q * 4 + a * 5.1 + seed % 29, age * 0.25);
                        double half = Math.Min(radius * (veil ? 0.05 + 0.065 * front : (0.010 + 0.012 * front) * (0.6 + 0.8 * own)), 0.045 * at.Length);
                        double shine = light * aside * (veil ? 0.42 : 0.34) * patch * Math.Pow(Math.Sin(Math.PI * q), 1.2)
                                       * SkyShapes.Smooth(0.2, 1.5, at.Length / radius) * SkyShapes.Smooth(0.30, 0.85, at.Length / centre.Length)
                                       * Shows(at, centre, radius, 0.1, 0.88, half);
                        SkyGas.Line(i, at, half, 0.045, With(Rgba.Lerp(shell, White, veil ? 0f : 0.25f), shine));
                    }
                    Ribbon(soft, FrontPoints, true);
                }
            }
        }
    }
}
