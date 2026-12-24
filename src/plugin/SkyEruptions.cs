using System;

// What a star throws off, and when. Eight kinds of eruption: a rope of gas behind a bright shell (SkyWind draws it),
// a loop that lifts off and snaps a leg free, a spray of clumps that rain back down, a column that climbs and drains
// back, a thin twisting jet near a pole, an eruption that fails and falls back, blobs sliding out along a streamer, and a
// swelling bubble with a dark hollow and a bright core. A rope or a lifting loop may leave a row of low loops on its feet.
// All of them are gas: soft veils with finer and finer strands and threads in them (SkyGas), thinning out to nothing at their ends.
// Each star leans to the kinds its own kind makes (GlowStyle.Mix), and is as busy as a real one: hours or years are run
// through in seconds here, but as many are on their way out at a time (GlowStyle.Eruptions) as round such a star. They are
// thrown in three lanes, in each one after another with rests of any length between them, so no star has more than three
// under way. Engine-free like SkyWind.
namespace PhoenixSky
{
    public struct Eruption
    {
        public int Kind, Seed;
        public double Age, Life, Duration;          // seconds since it began; 0..1 of its life; seconds it lasts
        public double Latitude, Longitude;          // where it leaves the star, in the wind's frame (SkyWind.Frame)
        public double Size, Speed, Lean, Warmth;    // times its kind's size and pace; radians it leans; -1 cooler .. 1 hotter
        public double Pace;                         // times as quick as an ordinary one round a star like the Sun
        public bool Arcade;                         // a rope or a lifting loop: a row of low loops is left on its feet
    }

    public static class SkyEruptions
    {
        public const int Rope = 0, Lift = 1, Spray = 2, Surge = 3, Jet = 4, Failed = 5, Blobs = 6, Bubble = 7, Kinds = 8, Lanes = 3;
        // the most that can be under way on average: with more, a lane would hardly ever rest, and never look like throwing
        public const double MostAtOnce = 2.55;
        // seconds each kind lasts at its own pace, round a star whose wind blows 0.7 radii a second (a rope: by its wind)
        static readonly double[] Lasting = { 0, 13, 9, 14, 9, 22, 11, 15 };
        const int Spell = 24;                       // about so many eruptions of a lane are made up from one start
        // the share of a rope's or lifting loop's life that is its own; its arcade stands on after it
        const double Before = 0.62;
        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        // drawn every frame on one thread, so the list is not made anew each time
        static readonly Eruption[] Now = new Eruption[Lanes];

        // the big ones: a rope, a lifting loop, a jet, blobs and a bubble reach far out; a spray, a surge and a failed one stay low
        public static bool IsBig(int kind) { return kind == Rope || kind == Lift || kind == Jet || kind == Blobs || kind == Bubble; }

        // How many are under way at a time round a star that throws one off every so many days, each gone in so many.
        public static double AtOnce(double every, double lasts)
        {
            return every > 0 && lasts > 0 && !double.IsInfinity(every) && !double.IsInfinity(lasts) ? lasts / every : 0;
        }

        // How much a kind of star leans to each kind of eruption. Hot winds let go of dense clumps, and only where there is a field
        // like the Sun's do ropes and loops leave; a red dwarf's own field holds most of its back; swollen stars puff.
        public static double[] Leanings(string kind)
        {
            switch (kind)
            {
                //                                    rope lift spray surge jet failed blobs bubble
                case "hot": return new[] { 1.0, 0.5, 0.4, 0.4, 2.0, 0.4, 5.0, 1.5 };
                case "blue": return new[] { 2.0, 1.2, 0.8, 0.5, 1.2, 0.6, 3.0, 1.5 };
                case "white": return new[] { 4.0, 1.5, 1.0, 1.0, 1.6, 1.0, 1.5, 1.0 };
                case "yellow": return new[] { 4.0, 1.6, 1.5, 1.5, 1.0, 1.4, 1.0, 1.0 };
                case "orange": return new[] { 4.0, 1.6, 1.6, 1.6, 0.8, 1.5, 0.7, 1.0 };
                case "ember": return new[] { 1.2, 0.8, 3.0, 3.0, 0.5, 4.0, 0.3, 0.3 };
                case "wolf": return new[] { 0.8, 0.3, 0.4, 0.3, 1.2, 0.3, 6.0, 1.7 };
                case "variable": return new[] { 1.0, 1.2, 0.4, 0.4, 0.5, 0.8, 1.5, 6.0 };
                case "red": return new[] { 1.5, 2.5, 0.4, 0.8, 0.3, 1.4, 1.2, 4.0 };
                case "carbon": return new[] { 0.5, 1.0, 0.2, 0.3, 0.3, 0.6, 3.0, 5.0 };
                case "supergiant": return new[] { 1.0, 2.5, 0.4, 0.8, 0.3, 1.4, 1.2, 4.5 };
            }
            return null;
        }

        static double H(int seed, int which) { return SkyNoise.Hash(seed, which); }
        static double Smooth(double a, double b, double x) { return SkyShapes.Smooth(a, b, x); }
        static double Clamp01(double v) { return v > 0 ? (v < 1 ? v : 1) : 0; }      // NaN gives 0
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        // A number spread like most things are, from one that may be anything from 0 to 1: about 0, two in three within 1 of it
        static double Bell(double u)
        {
            u = Math.Max(0.0005, Math.Min(0.9995, u));
            return 4.91 * (Math.Pow(u, 0.14) - Math.Pow(1 - u, 0.14));
        }

        // a kind the star leans to; -1 if it leans to none
        static int Pick(double[] mix, double u)
        {
            double total = 0;
            for (int k = 0; k < mix.Length; k++) if (mix[k] > 0) total += mix[k];
            if (!(total > 0)) return -1;
            double at = u * total;
            int last = -1;
            for (int k = 0; k < mix.Length; k++)
            {
                if (!(mix[k] > 0)) continue;
                last = k;
                at -= mix[k];
                if (at < 0) return k;
            }
            return last;
        }

        // One of a kind, from its seed: where it leaves the star, how big and quick it is. Age and life 0.
        public static Eruption Make(GlowStyle s, int kind, int seed)
        {
            Eruption e = new Eruption();
            e.Kind = kind;
            e.Seed = seed;
            e.Latitude = Math.Asin(1.6 * H(seed, 701) - 0.8);
            e.Longitude = 2 * Math.PI * H(seed, 702);
            e.Lean = Math.PI * H(seed, 703);
            double north = H(seed, 707) < 0.5 ? -1 : 1;
            if (kind == Jet) e.Latitude = north * (1.05 + 0.4 * H(seed, 708));                  // they open over the poles
            else if ((kind == Lift || kind == Spray || kind == Surge || kind == Failed) && s.Belt > 0)
                e.Latitude = north * (s.Belt + 0.3 * (H(seed, 708) - 0.5));                     // from the star's own belts
            // Most are middling, and a great one is rare. Those that get away leave as the Sun's do: most a little slower than the average, a few
            // at twice its speed or more, and the great ones are the faster. What falls back goes no faster than takes it up.
            double great = Bell(H(seed, 710));
            e.Size = Math.Max(0.5, Math.Min(1.8, 0.95 * Math.Exp(0.30 * great)));
            e.Speed = IsBig(kind) ? Math.Max(0.45, Math.Min(2.6, Math.Exp(0.41 * (0.6 * great + 0.8 * Bell(H(seed, 711))) - 0.084))) : 0.75 + 0.5 * H(seed, 711);
            // the big ones reach as far as the star's wind does, as a rope does by its wind
            if (IsBig(kind) && kind != Rope) e.Size *= Math.Min(1.6, Math.Sqrt(Math.Max(4, s.WindReach) / 11));
            e.Warmth = 2 * H(seed, 712) - 1;
            e.Arcade = (kind == Rope || kind == Lift) && H(seed, 713) < 0.6;
            e.Pace = Pace(s) * e.Speed;
            e.Duration = kind == Rope ? (RopeReach(s, e) - 1) / (Math.Max(0.05, s.WindSpeed) * 1.5 * e.Speed)
                                      : Lasting[kind] * (0.8 + 0.4 * e.Size) / e.Pace;
            if (e.Arcade) e.Duration /= Before;
            return e;
        }

        // a giant's gas is slow, a hot star's quick
        static double Pace(GlowStyle s) { return Math.Sqrt(Math.Max(0.1, s.WindSpeed) / 0.7); }

        // the same, "life" of the way through
        public static Eruption At(Eruption e, double life)
        {
            e.Life = Clamp01(life);
            e.Age = e.Life * e.Duration;
            return e;
        }

        // how far out a rope's front gets, in radii from the star's middle
        internal static double RopeReach(GlowStyle s, Eruption e) { return 1 + (s.WindReach * 1.1 - 1) * (0.8 + 0.2 * e.Size); }

        // The eruptions under way at "seconds", into "into"; how many there are.
        public static int Under(GlowStyle s, double seconds, Eruption[] into)
        {
            if (!(s.Eruptions > 0) || s.Mix == null || into == null) return 0;
            int n = 0;
            for (int lane = 0; lane < Lanes && n < into.Length; lane++)
                if (InLane(s, lane, seconds, out into[n])) n++;
            return n;
        }

        // The one under way in a lane, if there is one. A lane rests before each, for any time at all, on average so long that a third of all
        // the star has under way are in it. So that any moment can be looked up, its time is cut into spells, and each spell made up from its
        // start; one that would run on past the end of its spell is not thrown.
        static bool InLane(GlowStyle s, int lane, double seconds, out Eruption e)
        {
            double busy = Math.Min(s.Eruptions, MostAtOnce) / Lanes, spell = Spell * 16 / (Pace(s) * busy);
            double at = seconds / spell + H(s.Seed, 3010 + lane), index = Math.Floor(at), now = (at - index) * spell, begins = 0;
            int seed = unchecked(s.Seed * 31 + lane * 104729 + (int)(index % 1000003) * 7919);
            e = new Eruption();
            for (int k = 0; k < 20 * Spell; k++)
            {
                int own = unchecked(seed + k * 40503) & 0x3FFFFFF, kind = Pick(s.Mix, H(own, 2));
                if (kind < 0) return false;
                e = Make(s, kind, own);
                begins -= (1 - busy) / busy * e.Duration * Math.Log(1 - H(own, 3));
                if (!(now >= begins) || !(begins + e.Duration <= spell)) return false;
                if (now < begins + e.Duration)
                {
                    e = At(e, (now - begins) / e.Duration);
                    return true;
                }
                begins += e.Duration;
            }
            return false;
        }

        // All that are under way. soft: a soft dot, whose middle row is a line with soft sides; puffs: a ragged cloud.
        internal static void Draw(ISkyMesh soft, ISkyMesh puffs, SkyWind.Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, double seconds, double strength)
        {
            int n = Under(s, seconds, Now);
            for (int i = 0; i < n; i++) One(soft, puffs, f, centre, radius, s, colour, Now[i], strength);
        }

        // One eruption, as it is at its own age. pole and meridian: as SkyWind.Draw has them.
        public static void Draw(ISkyMesh soft, ISkyMesh puffs, Vec3d centre, Vec3d pole, Vec3d meridian, double radius, GlowStyle s, Rgba colour, Eruption e, double strength)
        {
            if (!(strength > 0) || !(radius > 0) || !(centre.Length > 0)) return;
            One(soft, puffs, new SkyWind.Frame(pole, meridian), centre, radius, s, colour, e, strength);
        }

        static void One(ISkyMesh soft, ISkyMesh puffs, SkyWind.Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, Eruption e, double strength)
        {
            double own = e.Arcade ? e.Life / Before : e.Life;               // of its own life, before the arcade has it
            // what runs and falls and turns inside it goes by these two: as slow as all else round a giant, as quick as all else round a hot star
            e.Age *= e.Pace;
            e.Duration *= e.Pace;
            switch (e.Kind)
            {
                case Rope: if (own < 1) SkyWind.Rope(soft, puffs, f, centre, radius, s, colour, e, own, strength); break;
                case Lift: if (own < 1) LiftOff(soft, puffs, f, centre, radius, colour, e, own, strength); break;
                case Spray: SprayUp(soft, f, centre, radius, colour, e, strength); break;
                case Surge: SurgeUp(soft, f, centre, radius, colour, e, strength); break;
                case Jet: JetOut(soft, f, centre, radius, colour, e, strength); break;
                case Failed: FallBack(soft, f, centre, radius, colour, e, strength); break;
                case Blobs: BlobsOut(soft, f, centre, radius, s, colour, e, strength); break;
                case Bubble: Swell(soft, puffs, f, centre, radius, colour, e, strength); break;
            }
            if (e.Arcade) Arcade(soft, f, centre, radius, colour, e, strength);
        }

        // ---- shared ----

        // its way out of the star, and two ways across it: "along" from one foot to the other, "third" square to both
        static void Basis(SkyWind.Frame f, Eruption e, out Vec3d up, out Vec3d along, out Vec3d third)
        {
            up = f.Direction(e.Latitude, e.Longitude);
            Vec3d across = Vec3d.Cross(up, Math.Abs(Vec3d.Dot(up, f.Pole)) < 0.9 ? f.Pole : f.One).Normalized;
            along = across * Math.Cos(e.Lean) + Vec3d.Cross(up, across).Normalized * Math.Sin(e.Lean);
            third = Vec3d.Cross(up, along).Normalized;
        }

        // a direction a little way from "up": a along, b third (radians, near enough)
        static Vec3d Dir(Vec3d up, Vec3d along, Vec3d third, double a, double b) { return (up + along * a + third * b).Normalized; }

        // How much of a point shows: none at the camera, none of gas thrown straight at it, and behind the star none.
        // across: how much shows in front of the star's face.
        // (half: of its breadth, for a broad light: it goes behind the star's edge as slowly as it is broad)
        static double Seen(Vec3d at, Vec3d centre, double radius, double across, double rim = 0.88, double half = 0)
        {
            double away = at.Length;
            return SkyShapes.Smooth(0.2, 1.5, away / radius) * SkyShapes.Smooth(0.30, 0.85, away / centre.Length) * SkyWind.Shows(at, centre, radius, across, rim, half);
        }

        static double SeenBroad(Vec3d at, Vec3d centre, double radius, double across, double half) { return Seen(at, centre, radius, across, 0.88, half); }

        static double Half(double wanted, Vec3d at, double most) { return Math.Min(wanted, most * at.Length); }

        // gas cooler than the face: rose on a yellow star, violet on a blue one, as the rope is
        internal static Rgba Cool(Rgba colour) { return Rgba.Lerp(new Rgba(colour.r, colour.g * colour.g * 0.72f, colour.b * colour.b * 0.95f, 1f), White, 0.12f); }

        // Hot gas in the star's own light, whiter by this much. A blue star's colour is so pale that gas in it burns out to
        // white where it is thick and is grey where it is thin, so that is taken deeper.
        internal static Rgba Hot(Rgba colour, double whiter)
        {
            double blue = Smooth(0, 0.1, colour.b - colour.r), deep = 1 + 2 * blue;
            Rgba own = new Rgba((float)Math.Pow(colour.r, deep), (float)Math.Pow(colour.g, deep), (float)Math.Pow(colour.b, deep), 1f);
            return Rgba.Lerp(own, White, (float)(whiter - 0.15 * blue));
        }

        // a little hotter (whiter) or cooler (redder) than its kind's
        internal static Rgba Warm(Rgba c, double warmth)
        {
            return warmth >= 0 ? Rgba.Lerp(c, White, (float)(0.35 * warmth)) : Rgba.Lerp(c, new Rgba(c.r, c.g * 0.65f, c.b * 0.6f, c.a), (float)-warmth);
        }

        static void Glow(ISkyMesh mesh, Vec3d at, Vec3d hint, double size, Rgba colour)
        {
            if (!(at.Length > 0)) return;
            Vec3d right, up;
            SkyShapes.Facing(at, hint, out right, out up);
            SkyShapes.Billboard(mesh, at, right * size, up * size, colour);
        }

        // ---- the row of loops left standing where a rope or a loop has gone ----
        static void Arcade(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double from = Before * 0.68, life = (e.Life - from) / (1 - from);
            if (!(life > 0)) return;
            double light = strength * Smooth(0, 0.15, life) * Smooth(0, 0.3, 1 - life);
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            const int Loops = 9, Nested = 3, Points = 18;
            double span = 0.34 * e.Size;
            Rgba hot = Rgba.Lerp(colour, White, 0.55f), cool = Warm(Cool(colour), 0.4 * e.Warmth);
            Rgba tone = Rgba.Lerp(hot, cool, (float)Smooth(0.2, 0.9, life));          // they cool as they stand
            for (int j = 0; j < Loops; j++)
            {
                double x = (double)j / (Loops - 1) - 0.5, own = H(e.Seed, 1500 + j);
                double grow = Smooth(0, 0.35, life - 0.3 * Math.Abs(x));             // the middle first, the ends after
                double foot = (0.045 + 0.030 * own) * (0.8 + 0.4 * e.Size), tall = (0.07 + 0.08 * H(e.Seed, 1520 + j)) * e.Size * (0.5 + 0.5 * grow);
                double skew = 0.5 * (H(e.Seed, 1540 + j) - 0.5) * foot, lean = 0.35 * (H(e.Seed, 1560 + j) - 0.5) * tall;
                // each a broad soft loop with finer ones in it
                for (int n = 0; n < Nested; n++)
                {
                    double size = n == 0 ? 0.90 : 0.70 + 0.20 * n + 0.06 * own, half = radius * (n == 0 ? 0.042 : 0.012) * (0.8 + 0.4 * e.Size);
                    for (int i = 0; i < Points; i++)
                    {
                        double q = (double)i / (Points - 1), arch = Math.Sin(Math.PI * q), side = -Math.Cos(Math.PI * q);
                        Vec3d at = centre + Dir(up, along, third, x * span + skew * side + lean * arch, foot * size * side) * (radius * (1.001 + tall * size * arch));
                        double run = SkyNoise.Value(q * 3 - e.Age * 0.5, j * 3.7 + n * 1.9 + e.Seed % 53);
                        double bright = light * grow * (n == 0 ? 0.20 : 0.22) * (0.35 + 0.9 * run) * Smooth(0, 0.18, Math.Min(q, 1 - q)) * Seen(at, centre, radius, 0.6);
                        SkyGas.Line(i, at, half * (0.6 + 0.4 * arch), 0.02, With(Rgba.Lerp(tone, White, (float)(0.2 * run)), bright));
                    }
                    SkyWind.Ribbon(soft, Points, true);
                }
            }
        }

        // ---- a loop of gas that hangs, swells, snaps one leg free and leaves ----
        static void LiftOff(ISkyMesh soft, ISkyMesh puffs, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e,
                            double life, double strength)
        {
            double light = strength * Smooth(0, 0.12, life) * Smooth(0, 0.25, 1 - life) * (1 - 0.45 * Smooth(0.4, 1, life));
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            double span = (0.34 + 0.22 * H(e.Seed, 1600)) * Math.Min(1.3, e.Size);
            double stand = (0.22 + 0.13 * H(e.Seed, 1601)) * e.Size;
            double top = (4.0 + 3.0 * H(e.Seed, 1602)) * (0.6 + 0.4 * e.Size);
            double go = Math.Max(0, (life - 0.3) / 0.7);
            double height = stand * (0.6 + 0.4 * Smooth(0, 0.3, life)) + (top - stand) * Math.Pow(go, 1.2);
            double snap = 0.5 + 0.12 * H(e.Seed, 1603), loose = Math.Max(0, (life - snap) / (1 - snap));
            bool first = H(e.Seed, 1604) < 0.5;
            double writhe = 0.9 * (H(e.Seed, 1605) - 0.5), skew = 0.5 * (H(e.Seed, 1606) - 0.5);
            Rgba cool = Warm(Cool(colour), 0.4 * e.Warmth), hot = Rgba.Lerp(cool, White, 0.5f);
            const int Points = 48;
            SkyGas.Lay(Points, centre, radius, up, along, third, new SkyGas.Arch
            {
                Feet = 0.5 * span, Tall = height, Bulb = 0.05 * span + (0.27 + 0.22 * H(e.Seed, 1608)) * Math.Max(0, height - stand),
                Skew = 0.7 * skew, Turn = 0.8 * writhe * (0.3 + 0.7 * go),
                Lean = 0.3 * (H(e.Seed, 1607) - 0.5), Sway = 0.05, Age = e.Age, Loose = loose, First = first,
                Whip = 0.9 * Math.Sin(7 * loose) * Math.Exp(-2.5 * loose) * e.Size, Seed = e.Seed
            });
            for (int i = 0; i < Points; i++)
            {
                double q = (double)i / (Points - 1), risen = Risen(i, centre, radius, height), drain = 1 - (1 - risen) * 0.80 * Smooth(0.35, 0.85, life);
                SkyGas.Wide[i] = radius * (0.020 + 0.125 * Math.Pow(height, 0.75) * Math.Pow(risen, 0.7)) * (1 + 0.20 * Math.Sin(5 * q + e.Seed % 29 + 0.05 * e.Age));
                // the leg that has snapped frays out to nothing: cut off, it would look like the end of a cable
                double end = first ? q : 1 - q;
                SkyGas.Light[i] = drain * (0.7 + 0.3 * Smooth(0, 0.4, risen)) * Smooth(0, 0.08, Math.Min(q, 1 - q)) * Smooth(0, 0.02 + 0.45 * Math.Min(1, 3 * loose), end)
                                  * Seen(SkyGas.At[i], centre, radius, 0.45);
            }
            SkyGas.Across(Points, third);
            SkyGas.Weave(soft, Points, cool, hot, light * 1.25, new SkyGas.Make
            {
                Strands = 4, Threads = 18, Seed = e.Seed, Twist = 0.9 * (1 - 0.6 * loose), Phase = 0.10 * e.Age, Flow = 0.22 * e.Age, Drains = true, Broad = 0.10
            });

            // the faint front it drives ahead of it
            double ahead = light * 0.40 * Smooth(0.35, 0.6, life);
            if (ahead > 1.0 / 255)
            {
                Vec3d view = (centre + up * (radius * (1 + height))).Normalized;
                double aside = Smooth(0.35, 0.9, Vec3d.Cross(up, view).Length) * Smooth(0.25, 0.65, Vec3d.Cross(along, view).Length);      // from its end it would be a bundle of spikes
                for (int k = 0; k < 4; k++)
                {
                    bool veil = k < 2;
                    for (int i = 0; i < 26; i++)
                    {
                        double q = i / 25.0, a = (q - 0.5) * (1.1 + 0.15 * k) * (0.8 + 0.4 * e.Size), off = 2 * q - 1;
                        double bulge = 1 + 0.03 * Math.Sin(5 * q + 2.1 * k + e.Seed % 19 + 0.1 * e.Age);
                        Vec3d at = centre + Dir(up, along, third, a, 0.05 * (k - 1.5)) * (radius * (1 + height * (1.18 + 0.045 * k) * bulge * (1 - 0.32 * off * off)));
                        double patch = 0.4 + 0.9 * SkyNoise.Value(q * 3.5 + k * 3.3 + e.Seed % 29, e.Age * 0.12);
                        double half = Half(radius * height * (veil ? 0.10 : 0.022), at, 0.06);
                        double bright = ahead * (veil ? 0.55 : 0.50) * aside * patch * Math.Pow(Math.Sin(Math.PI * q), 1.3) * SeenBroad(at, centre, radius, 0.15, half);
                        SkyGas.Line(i, at, half, 0.06, With(Hot(colour, 0.3), bright));
                    }
                    SkyWind.Ribbon(soft, 26, true);
                }
            }

            // thin gas dragged out with it
            double cloud = light * 0.13 * Smooth(0.3, 0.65, life);
            for (int j = 0; j < 16 && cloud > 1.0 / 255; j++)
            {
                double q = 0.15 + 0.7 * H(e.Seed, 1660 + j);
                Vec3d at = OnLine(q, Points, 2.2 * (H(e.Seed, 1680 + j) - 0.5));
                double size = Half(radius * (0.10 + 0.17 * height) * (0.7 + 0.6 * H(e.Seed, 1720 + j)), at, 0.08);
                Tumble(puffs, at, f.Pole, size, 2 * Math.PI * H(e.Seed, 1700 + j) + 0.05 * e.Age,
                       With(Rgba.Lerp(cool, White, 0.2f), cloud * SeenBroad(at, centre, radius, 0.3, size)));
            }
        }

        // how high the line laid in SkyGas stands at a point, as a share of its height
        static double Risen(int i, Vec3d centre, double radius, double height)
        {
            return Clamp01(((SkyGas.At[i] - centre).Length / radius - 1) / Math.Max(0.02, height));
        }

        // a point on the line laid in SkyGas, "aside" half-widths across it
        static Vec3d OnLine(double q, int points, double aside)
        {
            double at = Clamp01(q) * (points - 1);
            int i = Math.Min(points - 2, (int)at);
            double part = at - i;
            double wide = SkyGas.Wide[i] * (1 - part) + SkyGas.Wide[i + 1] * part;
            return SkyGas.At[i] * (1 - part) + SkyGas.At[i + 1] * part + (SkyGas.Out[i] * (1 - part) + SkyGas.Out[i + 1] * part) * (aside * wide);
        }

        // a puff turned its own way
        static void Tumble(ISkyMesh mesh, Vec3d at, Vec3d hint, double size, double roll, Rgba colour)
        {
            if (!(at.Length > 0) || !(colour.a > 1f / 255)) return;
            Vec3d right, up;
            SkyShapes.Facing(at, hint, out right, out up);
            Vec3d one = right * Math.Cos(roll) + up * Math.Sin(roll), two = up * Math.Cos(roll) - right * Math.Sin(roll);
            SkyShapes.Billboard(mesh, at, one * size, two * size, colour);
        }

        // ---- a spray: gas flung up from one spot in torn threads, each on a curve of its own that comes back down ----
        static void SprayUp(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double light = strength * Smooth(0, 0.05, e.Life) * Smooth(0, 0.1, 1 - e.Life);
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            Rgba cool = Warm(Cool(colour), 0.4 * e.Warmth), hot = Rgba.Lerp(colour, White, 0.6f);
            double cone = (0.65 + 0.35 * H(e.Seed, 1700)) * e.Size, lean = 0.35 * (H(e.Seed, 1701) - 0.5);
            // It leaves in torn sheets one after another, not in one volley, each a veil of gas with threads in it that fly almost together. A thread
            // is drawn out along the way it has come, and comes down at its end as it went up at its start; most stay low. The line it flies along stays
            // where it is, and the gas runs through it: if its points flew too, it would twinkle where they go over the top.
            const int Sheets = 16, Threads = 4, Drops = 20, Points = 24;
            for (int k = 0; k < Sheets * (1 + Threads) + Drops; k++)
            {
                bool drop = k >= Sheets * (1 + Threads), veil = !drop && k % (1 + Threads) == 0;
                int sheet = drop ? k : k / (1 + Threads);
                double s1 = H(e.Seed, 6200 + sheet), s2 = H(e.Seed, 6300 + sheet), s3 = H(e.Seed, 6400 + sheet), h1 = H(e.Seed, 6900 + k), h2 = H(e.Seed, 7100 + k);
                double loose = veil ? 0 : 1, start = 0.20 * s3 * s3 + loose * 0.05 * h1, last = 0.38 + 0.11 * s1 + loose * 0.05 * (h2 - 0.5), t = (e.Life - start) / last;
                // (none so long that its end would still hang in the air when it is all over)
                double length = drop ? 0.09 * Smooth(0, 0.4, t) : Math.Min(veil ? 0.62 : 0.50 + 0.30 * h2, (0.97 - start) / last - 0.98);
                double head = Math.Min(1, t), tail = Math.Max(0, t - length);
                if (!(t > 0) || !(tail < 1)) continue;
                double high = (0.32 + 1.10 * s1 * s1) * (1 + loose * 0.35 * (h1 - 0.5)) * e.Size, round = 2 * Math.PI * (sheet * 0.381966 + 0.2 * s2);
                double wide = Math.Max(0.34 * high, cone * Math.Sqrt(0.04 + 0.96 * H(e.Seed, 6500 + sheet)) * (1.15 - 0.4 * s1));      // (one that came down where it left would turn back on itself)
                double a = lean + wide * Math.Cos(round) + loose * 0.16 * cone * (h2 - 0.5), b = 0.8 * wide * Math.Sin(round) + loose * 0.16 * cone * (H(e.Seed, 7300 + k) - 0.5);
                double half = radius * (veil ? 0.085 + 0.070 * s2 : drop ? 0.010 + 0.018 * h2 * h2 : 0.013 + 0.030 * h1 * h1) * (0.6 + 0.4 * e.Size);
                if (drop)
                {
                    // one of those that fly after the sheets: a soft dot, drawn out along its way
                    Vec3d from = Clump(centre, radius, up, along, third, a, b, high, tail), to = Clump(centre, radius, up, along, third, a, b, high, head);
                    double now = 0.5 * (tail + head), clot = SkyNoise.Value(1.5 - e.Age * 0.3, k * 3.7 + e.Seed % 43);
                    double bright = light * 0.45 * (0.35 + 0.65 * h1) * (0.14 + 1.9 * clot * clot) * Smooth(0, 0.07, now) * Smooth(0, 0.07, 1 - now) * Seen((from + to) * 0.5, centre, radius, 0.5);
                    if (bright > 1.0 / 255) Drop(soft, from, to, half * (0.7 + 0.5 * now), With(Rgba.Lerp(cool, hot, (float)(0.75 * (1 - now) * (1 - now))), bright));
                    continue;
                }
                for (int i = 0; i < Points; i++)
                {
                    // (closest together over the top, where the line bends)
                    double x = 2.0 * i / (Points - 1) - 1, now = 0.5 + 0.5 * x * (0.62 + 0.38 * x * x), q = (now - tail) / (head - tail), bright = 0;
                    Vec3d at = Clump(centre, radius, up, along, third, a, b, high, now);
                    if (q > 0 && q < 1)
                    {
                        double clot = SkyNoise.Value(q * 3 - e.Age * 0.3, k * 3.7 + e.Seed % 43);
                        bright = light * (veil ? 0.55 : 0.40) * (0.35 + 0.65 * h1) * (veil ? 0.30 + 1.1 * clot : 0.14 + 1.9 * clot * clot)
                                 * Math.Pow(q, 0.8) * Smooth(0, 0.14, head - now) * Smooth(0, 0.07, now) * Smooth(0, 0.07, 1 - now) * Seen(at, centre, radius, 0.5);
                    }
                    SkyGas.Line(i, at, half * (veil ? 0.25 + 1.1 * now : 0.7 + 0.5 * now), veil ? 0.05 : 0.016, With(Rgba.Lerp(cool, hot, (float)(0.75 * (1 - now) * (1 - now))), bright));
                }
                SkyWind.Ribbon(soft, Points, true);
            }
            // the haze it all flies in, which goes up and comes down with it, and the flash where it leaves
            for (int j = 0; j < 9; j++)
            {
                double own = H(e.Seed, 7000 + j), start = 0.26 * H(e.Seed, 7030 + j), t = (e.Life - start) / (0.94 - start);
                if (!(t > 0) || !(t < 1)) continue;
                double a = lean + (H(e.Seed, 7010 + j) - 0.5) * 1.3 * cone, b = (H(e.Seed, 7020 + j) - 0.5) * cone, high = 0.35 + 0.55 * own, broad = 0.16 + 0.10 * own + 0.14 * t;
                Vec3d at = Clump(centre, radius, up, along, third, a, b, high * e.Size, t);
                // (it is there only where it is clear of the face: that would cut it in two)
                double thin = Smooth(0, 0.25, t) * Smooth(0, 0.6, 1 - t) * Smooth(0.2, 1, high * 4 * t * (1 - t) / broad);
                double half = Half(radius * broad * e.Size, at, 0.08);
                Glow(soft, at, f.Pole, half, With(cool, light * 0.13 * thin * SeenBroad(at, centre, radius, 0.4, half)));
            }
            // (it is drawn before all of the star, or half of it would lie in the face: behind the star's edge it has to go out soon)
            Vec3d foot = centre + up * (radius * 1.01);
            SkyActivity.Glow(soft, foot, centre, radius, f.Pole, Half(radius * 0.16 * e.Size, foot, 0.05),
                             With(hot, light * 0.45 * (1 - Smooth(0, 0.4, e.Life)) * Seen(foot, centre, radius, 0.6, 0.955)));
        }

        // A drop of gas on its way: a soft dot drawn out from the one place to the other. Seen as it comes straight at us it is round.
        static void Drop(ISkyMesh mesh, Vec3d from, Vec3d to, double half, Rgba colour)
        {
            Vec3d at = (from + to) * 0.5, run = to - from, right, up;
            if (!(at.Length > 0)) return;
            double least = SkyGas.Finest * at.Length;                 // (any finer and it would twinkle: it is dimmer instead)
            if (half < least) { colour.a *= (float)(half / least); half = least; }
            half = Half(half, at, 0.016);
            SkyShapes.Facing(at, run, out right, out up);
            SkyShapes.Billboard(mesh, at, right * half, up * (half + 0.5 * Vec3d.Cross(run, at).Length / at.Length), colour);
        }

        // where a clump is "t" of the way through its flight: up and down again, drifting off to land elsewhere
        static Vec3d Clump(Vec3d centre, double radius, Vec3d up, Vec3d along, Vec3d third, double a, double b, double high, double t)
        {
            return centre + Dir(up, along, third, a * t, b * t) * (radius * (1.0 + high * 4 * t * (1 - t)));
        }

        // ---- a surge: a column that climbs out of the face, torn at its top, and drains back down ----
        static void SurgeUp(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double life = e.Life, light = strength * Smooth(0, 0.08, life) * Smooth(0, 0.12, 1 - life);
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            double tallest = (0.7 + 1.0 * H(e.Seed, 2000)) * e.Size;
            double tilt = (0.12 + 0.35 * H(e.Seed, 2001)) * (H(e.Seed, 2002) < 0.5 ? -1 : 1), bend = 0.55 * (H(e.Seed, 2003) - 0.5);
            double rise = life < 0.45 ? 1 - (1 - life / 0.45) * (1 - life / 0.45) : 1 - Math.Pow((life - 0.45) / 0.55, 1.6);
            double length = Math.Max(0.02, tallest * rise);
            double turned = 0.45 * e.Duration, flow = e.Age < turned ? e.Age : 2 * turned - e.Age;
            Rgba cool = Warm(Cool(colour), 0.4 * e.Warmth), hot = Rgba.Lerp(cool, White, 0.55f);
            const int Points = 28, Tongues = 3;
            // (seen from where the three stand behind one another, they would burn out to white)
            double beside = 0.35 + 0.65 * Smooth(0.25, 0.75, Vec3d.Cross(along, centre.Normalized).Length);
            for (int k = 0; k < Tongues; k++)
            {
                // the longest in the middle, a shorter one leaning out on either side of it
                double own = H(e.Seed, 2010 + k), aim = tilt + (k == 0 ? 0 : k == 1 ? 0.13 + 0.10 * own : -0.10 - 0.10 * own), reach = length * (k == 0 ? 1 : 0.55 + 0.28 * own);
                Vec3d axis = (up * Math.Cos(aim) + along * Math.Sin(aim) + third * (0.16 * (H(e.Seed, 2020 + k) - 0.5))).Normalized;
                for (int i = 0; i < Points; i++)
                {
                    double q = (double)i / (Points - 1), run = q * reach;
                    // it leans over as it climbs, the way it leans already
                    SkyGas.At[i] = centre + (up * 0.995 + axis * run + along * ((bend + 0.35 * Math.Sign(tilt)) * run * run / Math.Max(0.3, tallest)) + third * (0.25 * bend * run * q)) * radius;
                    SkyGas.Wide[i] = radius * (0.024 + 0.135 * Math.Pow(run, 0.85)) * (k == 0 ? 1 : 0.8) * (0.6 + 0.4 * e.Size) * (1 + 0.15 * Math.Sin(6 * q + e.Seed % 23 + k));
                    // (it rises out of the face little by little: at full light its foot would be a straight cut. And at the foot all three are in one place.)
                    SkyGas.Light[i] = Math.Pow(1 - q, 0.8) * Smooth(0, 0.12, run) * (k == 0 ? 1 : 0.35 + 0.65 * Smooth(0, 0.45, q)) * Seen(SkyGas.At[i], centre, radius, 0.5);
                }
                SkyGas.Across(Points, third);
                SkyGas.Weave(soft, Points, cool, hot, light * (k == 0 ? 1.15 : 0.80 * beside), new SkyGas.Make
                {
                    Strands = 3, Threads = k == 0 ? 14 : 8, Seed = e.Seed + 71 * k, Twist = 0.30, Phase = 0.05 * e.Age, Flow = 0.5 * flow, Fray = 1, Broad = 0.06
                });
            }
        }

        // ---- a jet: a narrow twisting spire near a pole, out of a small dome of bright loops ----
        static void JetOut(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double life = e.Life, light = strength * Smooth(0, 0.1, life) * Smooth(0, 0.35, 1 - life);
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            double tallest = (3.0 + 3.0 * H(e.Seed, 2100)) * e.Size, length = tallest * (0.05 + 0.95 * Smooth(0, 0.35, life));
            double bend = 0.30 * (H(e.Seed, 2101) - 0.5), edge = 0.05 * e.Size;         // it leans over a little, and leaves from one side of its dome
            Rgba hot = Warm(Hot(colour, 0.35), 0.3 * e.Warmth), white = Rgba.Lerp(hot, White, 0.5f);
            const int Points = 44;
            for (int i = 0; i < Points; i++)
            {
                // its points lie close together at the foot, where it bends and comes out of the face
                double q = Math.Pow((double)i / (Points - 1), 1.5), run = q * length;
                double sway = 0.012 * run * Math.Sin(1.3 * run - 0.5 * e.Age), swing = 0.012 * run * Math.Cos(1.1 * run - 0.4 * e.Age + 1);        // it whips a little as it goes
                SkyGas.At[i] = centre + (up * (0.997 + run) + along * (edge * Math.Exp(-6 * run) + bend * run * run / Math.Max(1, tallest) + sway) + third * swing) * radius;
                SkyGas.Wide[i] = radius * (0.022 + 0.070 * Math.Pow(run, 0.75)) * e.Size;
                // brightest just above the foot, thinning away to nothing with no end to it
                SkyGas.Light[i] = (0.45 + 0.55 * Math.Exp(-2.6 * q)) * Smooth(0, 0.07, run) * Smooth(0, 0.6, 1 - q) * Seen(SkyGas.At[i], centre, radius, 0.5);
            }
            SkyGas.Across(Points, third);
            SkyGas.Weave(soft, Points, hot, white, light * 0.9, new SkyGas.Make
            {
                Strands = 6, Threads = 18, Seed = e.Seed, Twist = 1.1 * (1 - 0.5 * life), Phase = 0.5 * e.Age, Flow = 0.9 * e.Age, Fray = 0.9, Broad = 0.05, Soft = 0.45
            });
            // a broad faint veil of gas round it
            for (int i = 0; i < Points; i++)
            {
                double q = Math.Pow((double)i / (Points - 1), 1.5);
                double bright = light * 0.21 * Math.Exp(-1.3 * q) * Smooth(0, 0.08, q * length) * Smooth(0, 0.6, 1 - q) * Seen(SkyGas.At[i], centre, radius, 0.4);
                SkyGas.Line(i, SkyGas.At[i], SkyGas.Wide[i] * 3.0, 0.07, With(hot, bright));
            }
            SkyWind.Ribbon(soft, Points, true);
            // the dome it blows out of: a fan of small loops, and the bright point at its other side
            for (int j = 0; j < 9; j++)
            {
                double x = j / 8.0 - 0.5, own = H(e.Seed, 2140 + j), reach = (0.055 + 0.03 * own) * e.Size, tall = (0.05 + 0.05 * H(e.Seed, 2150 + j)) * e.Size;
                for (int i = 0; i < 14; i++)
                {
                    double q = i / 13.0, arch = Math.Sin(Math.PI * q);
                    Vec3d at = centre + Dir(up, along, third, -reach * Math.Cos(Math.PI * q), x * 0.16 * e.Size * (0.5 + 0.8 * arch)) * (radius * (1.001 + tall * arch));
                    double bright = light * 0.26 * (0.5 + 0.7 * SkyNoise.Value(q * 3 - e.Age * 0.6, j * 2.7)) * Smooth(0, 0.2, Math.Min(q, 1 - q))
                                    * Seen(at, centre, radius, 0.6);
                    SkyGas.Line(i, at, radius * (j % 3 == 1 ? 0.022 : 0.010) * e.Size, 0.012, With(white, bright * (j % 3 == 1 ? 0.5 : 1)));
                }
                SkyWind.Ribbon(soft, 14, true);
            }
            Vec3d foot = centre + Dir(up, along, third, -0.05 * e.Size, 0) * (radius * 1.01);
            SkyActivity.Glow(soft, foot, centre, radius, f.Pole, Half(radius * 0.09 * e.Size, foot, 0.03),
                             With(white, light * (0.45 + 0.25 * SkyNoise.Value(e.Age * 1.3, 3.3)) * Seen(foot, centre, radius, 0.6, 0.955)));
        }

        // ---- a failed eruption: it rises, stalls and sinks back, its gas draining down its legs ----
        static void FallBack(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double life = e.Life, light = strength * Smooth(0, 0.06, life) * Smooth(0, 0.15, 1 - life);
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            double peak = (0.7 + 0.7 * H(e.Seed, 2200)) * e.Size;
            double height = Math.Max(0.02, life < 0.35 ? peak * (1 - (1 - life / 0.35) * (1 - life / 0.35))
                                                       : life < 0.55 ? peak : peak * (1 - Smooth(0.55, 1, life)));
            double skew = 0.6 * (H(e.Seed, 2202) - 0.5), kink = 2 * (H(e.Seed, 2203) - 0.5);
            double turned = 0.55 * e.Duration, flow = e.Age < turned ? 0.4 * e.Age : 0.4 * turned + (e.Age - turned);
            Rgba cool = Warm(Cool(colour), 0.4 * e.Warmth), hot = Rgba.Lerp(cool, White, 0.5f);
            const int Points = 48;
            SkyGas.Lay(Points, centre, radius, up, along, third, new SkyGas.Arch
            {
                Feet = 0.13 + 0.17 * H(e.Seed, 2205), Tall = height, Bulb = (0.24 + 0.25 * H(e.Seed, 2201)) * height, Skew = 0.55 * skew, Turn = 0.55 * kink * height / peak,
                Lean = 0.35 * (H(e.Seed, 2204) - 0.5), Sway = 0.05, Age = e.Age, Seed = e.Seed
            });
            for (int i = 0; i < Points; i++)
            {
                double q = (double)i / (Points - 1), risen = Risen(i, centre, radius, height), drained = Smooth(0.45, 0.95, life);   // it ends as gas lying at its feet
                SkyGas.Wide[i] = radius * (0.018 + 0.100 * height * Math.Pow(risen, 0.7)) * (0.7 + 0.3 * e.Size) * (1 + 0.20 * Math.Sin(5 * q + e.Seed % 29 + 0.05 * e.Age));
                SkyGas.Light[i] = (1 - drained * risen * 0.8) * (0.7 + 0.3 * Smooth(0, 0.4, risen)) * Smooth(0, 0.08, Math.Min(q, 1 - q)) * Seen(SkyGas.At[i], centre, radius, 0.4);
            }
            SkyGas.Across(Points, third);
            SkyGas.Weave(soft, Points, cool, hot, light * 1.1, new SkyGas.Make
            {
                Strands = 4, Threads = 18, Seed = e.Seed, Twist = 0.9, Phase = 0.06 * e.Age, Flow = 0.30 * flow, Drains = true, Broad = 0.08
            });
        }

        // ---- blobs let go one after another along a streamer, gathering speed ----
        static void BlobsOut(ISkyMesh soft, SkyWind.Frame f, Vec3d centre, double radius, GlowStyle s, Rgba colour, Eruption e, double strength)
        {
            double life = e.Life, light = strength * Smooth(0, 0.08, life) * Smooth(0, 0.15, 1 - life);
            if (!(light > 1.0 / 255)) return;
            double far = Math.Min(Math.Max(2.0, s.WindReach - 1), 12) * (0.55 + 0.4 * H(e.Seed, 2300)) * Math.Min(1.3, e.Size);
            Rgba pale = Warm(Hot(colour, 0.3), 0.3 * e.Warmth), hot = Rgba.Lerp(pale, White, 0.4f);
            Vec3d up = f.Direction(e.Latitude, e.Longitude), third = Vec3d.Cross(up, f.Pole).Length > 0.05 ? Vec3d.Cross(up, f.Pole).Normalized : f.One;
            // the streamer: broad over the star, drawn out to a thin stalk, as the Moon uncovers them
            const int Points = 40;
            for (int i = 0; i < Points; i++)
            {
                double q = Math.Pow((double)i / (Points - 1), 1.3), r = 1.0 + far * q;
                SkyGas.At[i] = centre + Along(f, e, s, r) * (radius * r);
                SkyGas.Wide[i] = radius * (0.08 + 0.30 * Math.Exp(-1.5 * (r - 1)) * Smooth(-0.15, 0.25, r - 1) + 0.014 * r) * (0.7 + 0.3 * e.Size);
                SkyGas.Light[i] = Math.Pow(1 - q, 1.6) * Smooth(0, 0.12, r - 1) * Seen(SkyGas.At[i], centre, radius, 0.2);
            }
            SkyGas.Across(Points, third);
            SkyGas.Weave(soft, Points, pale, hot, light * 0.60, new SkyGas.Make
            {
                Strands = 7, Threads = 7, Seed = e.Seed, Twist = 0.10, Phase = 0.03 * e.Age, Flow = 0.18 * e.Age, Fray = 0.7, Broad = 0.07, Soft = 0.6
            });
            const int Count = 7, Steps = 16, Lumps = 6;
            for (int j = 0; j < Count; j++)
            {
                double release = 0.03 + 0.55 * j / (Count - 1) + 0.06 * (H(e.Seed, 2310 + j) - 0.5), t = (life - release) / 0.42, now = Clamp01(t);
                double shows = light * Smooth(0, 0.12, t) * Smooth(0, 0.35, 1 - t) * (0.5 + 0.5 * H(e.Seed, 2320 + j));
                if (!(shows > 1.0 / 255)) continue;
                double r = 1.15 + far * Math.Pow(now, 1.4), big = (0.08 + 0.070 * r) * e.Size * (0.7 + 0.6 * H(e.Seed, 2330 + j));
                Vec3d on = Along(f, e, s, r), side = Vec3d.Cross(on, third).Normalized;
                // a clot of gas drawn out along the way it goes: a broad soft body, fullest near its prow, with brighter lumps in it
                // (as long as it is not all out of the star its line begins at the face: with some of its points held there, all in one place, it had no way to run)
                double tail = Math.Max(0, 0.66 - (r - 1) / (big * 5.0));
                for (int i = 0; i < Steps; i++)
                {
                    double q = Math.Min(1, tail + (1 - tail) * i / (Steps - 1)), at1 = r + (q - 0.66) * big * 5.0, full = Math.Pow(Math.Max(0, Math.Sin(Math.PI * Math.Pow(q, 1.4))), 1.2);
                    Vec3d at = centre + Along(f, e, s, at1) * (radius * at1);
                    double half = Half(radius * big * 1.25 * (0.30 + 0.70 * full), at, 0.06);
                    double bright = shows * 0.66 * Math.Pow(full, 0.8) * Smooth(1.0, 1.15, at1) * SeenBroad(at, centre, radius, 0.3, half);
                    SkyGas.Line(i, at, half, 0.06, With(pale, bright));
                }
                SkyWind.Ribbon(soft, Steps, false);           // (seen from its end it is all lumps: a line so near end on over all its length swings about with the least move)
                for (int lump = 0; lump < Lumps; lump++)
                {
                    int which = 2340 + 7 * j + lump;
                    double back = H(e.Seed, which), turn = 2 * Math.PI * (lump * 0.381966 + H(e.Seed, which + 60)), off = 0.42 * Math.Sqrt(H(e.Seed, which + 120)) * (1 - 0.6 * back);
                    double at1 = Math.Max(1.0, r + (0.75 - 2.6 * back) * big);
                    Vec3d at = centre + Along(f, e, s, at1) * (radius * at1) + (side * Math.Cos(turn) + third * Math.Sin(turn)) * (radius * big * off);
                    double half = Half(radius * big * (0.95 - 0.45 * back), at, 0.06);
                    Glow(soft, at, on, half, With(hot, shows * 0.25 * Smooth(1.0, 1.15, at1) * SeenBroad(at, centre, radius, 0.3, half)));
                }
            }
        }

        static Vec3d Along(SkyWind.Frame f, Eruption e, GlowStyle s, double r)
        {
            return f.Direction(e.Latitude, e.Longitude - s.WindWinding * (r - 1) * 0.6);
        }

        static readonly double[] RimAcross = new double[64], RimHigh = new double[64], RimNeck = new double[64], RimLight = new double[64];

        // ---- a bubble: a bright rim swelling away from the star round a dark hollow, the gas it carries low in it ----
        static void Swell(ISkyMesh soft, ISkyMesh puffs, SkyWind.Frame f, Vec3d centre, double radius, Rgba colour, Eruption e, double strength)
        {
            double life = e.Life, light = strength * Smooth(0, 0.1, life) * Smooth(0, 0.3, 1 - life);
            if (!(light > 1.0 / 255)) return;
            Vec3d up, along, third;
            Basis(f, e, out up, out along, out third);
            double most = (1.6 + 1.6 * H(e.Seed, 2400)) * e.Size, size = most * (0.15 + 0.85 * Math.Pow(life, 0.65));
            Vec3d middle = centre + up * (radius * (1.0 + 1.05 * size));
            if (!(middle.Length > 0)) return;
            Vec3d right, upward;
            SkyShapes.Facing(middle, up, out right, out upward);
            // It is a pear standing on the star. From the side its outline is a pear too, from its far end just a ring round the
            // star: what is "up" on the screen turns over there, and nothing may hang on it.
            double turnedAside = Vec3d.Cross(up, middle.Normalized).Length, aside = 0.5 + 0.5 * Smooth(0.2, 0.7, turnedAside), pear = Smooth(0.1, 0.75, turnedAside);
            Rgba pale = Warm(Hot(colour, 0.35), 0.3 * e.Warmth), cool = Warm(Cool(colour), 0.4 * e.Warmth), hot = Rgba.Lerp(cool, White, 0.5f);
            // the rim: a skin of thin gas seen edge on, brightest where it is thickest, with fine threads in it one inside another, open towards the star
            const int Rim = 53, Veils = 7, Lines = 8;
            for (int i = 0; i < Rim; i++)
            {
                double q = (double)i / (Rim - 1), turn = 2 * Math.PI * q, neck = Math.Sin(0.5 * turn);
                RimAcross[i] = 1.02 * Math.Sin(turn) * Math.Pow(neck, 1.35 * pear);                     // a point at the star, full and round at its far end
                RimHigh[i] = 1.02 * (1 - Math.Cos(turn));
                RimNeck[i] = neck;
                RimLight[i] = (1 - 0.95 * pear * (1 - Smooth(0.35, 0.95, neck))) * (1 - pear * (1 - Smooth(0, 0.08, Math.Min(q, 1 - q)))) * aside;
            }
            for (int ring = 0; ring < Veils + Lines; ring++)
            {
                bool veil = ring < Veils;
                double own = H(e.Seed, 2410 + ring), inner = veil ? ring / (Veils - 1.0) : Math.Pow((ring - Veils + 0.9 * own) / Lines, 1.3), scale = 1.05 - 0.22 * inner;
                double shine = light * (veil ? 0.21 * (1 - 0.5 * inner) : 0.21 * (1 - 0.6 * inner)), half = radius * size * (veil ? 0.07 + 0.09 * own : 0.020 + 0.034 * H(e.Seed, 2450 + ring));
                for (int i = 0; i < Rim; i++)
                {
                    double q = (double)i / (Rim - 1), turn = 2 * Math.PI * q;
                    double uneven = 1 + (0.030 * Math.Sin(2 * turn + 6.28 * own + 0.10 * e.Age) + 0.022 * Math.Sin(3 * turn + e.Seed % 31 - 0.12 * e.Age)) * RimNeck[i];
                    // from its middle; the point is on the star
                    double high = size * ((1.02 * scale + 0.02) * uneven * RimHigh[i] - 1.05), low = high < 0 ? pear * high * high / (1.05 * size * 1.05 * size) : 0;
                    Vec3d at = middle + right * (radius * size * scale * uneven * RimAcross[i]) + (upward * (1 - low) + up * low) * (radius * high);
                    double patch = 0.30 + 1.0 * SkyNoise.Loop(3.1 * ring + e.Seed % 31 + 0.10 * e.Age, q, veil ? 4 : 6, 1);
                    SkyGas.Line(i, at, half, 0.07, With(veil ? pale : Rgba.Lerp(pale, White, 0.25f), shine * patch * RimLight[i] * Seen(at, centre, radius, 0.3)));
                }
                SkyWind.Ribbon(soft, Rim, true);
            }
            // faint gas filling it out towards the rim, the hollow left darker
            for (int j = 0; j < 20; j++)
            {
                double angle = 2 * Math.PI * H(e.Seed, 2440 + j), down = pear * (0.5 - 0.5 * Math.Sin(angle)), deep = radius * size * (0.55 + 0.4 * H(e.Seed, 2460 + j));
                Vec3d at = middle + right * (deep * Math.Cos(angle) * (1 - 0.75 * down * down)) + upward * (deep * Math.Sin(angle));
                Tumble(puffs, at, f.Pole, Half(radius * (0.22 + 0.36 * size) * (0.8 + 0.4 * H(e.Seed, 2500 + j)), at, 0.10), 2 * Math.PI * H(e.Seed, 2520 + j),
                       With(pale, light * 0.085 * Smooth(0, 0.6, 1 - down) * aside * Seen(at, centre, radius, 0.3)));
            }
            // what it carries: the torn arch of cool gas that left the star with it, its legs still trailing back
            const int Points = 40;
            double tall = 0.05 + 0.65 * size;
            SkyGas.Lay(Points, centre, radius, up, along, third, new SkyGas.Arch
            {
                Feet = 0.06 + 0.10 * Math.Min(1, size), Tall = tall, Bulb = 0.40 * tall, Skew = 0.5 * (H(e.Seed, 2530) - 0.5), Turn = 0.8 * (H(e.Seed, 2531) - 0.5),
                Sway = 0.08, Age = e.Age, Seed = e.Seed
            });
            for (int i = 0; i < Points; i++)
            {
                double q = (double)i / (Points - 1), risen = Risen(i, centre, radius, tall);
                SkyGas.Wide[i] = radius * (0.015 + 0.10 * size * Math.Pow(risen, 1.3));
                SkyGas.Light[i] = (0.12 + 0.88 * Math.Pow(risen, 2)) * Smooth(0, 0.08, Math.Min(q, 1 - q)) * aside * Seen(SkyGas.At[i], centre, radius, 0.4);
            }
            SkyGas.Across(Points, third);
            SkyGas.Weave(soft, Points, cool, hot, light, new SkyGas.Make
            {
                Strands = 3, Threads = 14, Seed = e.Seed, Twist = 0.9, Phase = 0.08 * e.Age, Flow = 0.2 * e.Age, Drains = true, Broad = 0.09
            });
        }
    }
}
