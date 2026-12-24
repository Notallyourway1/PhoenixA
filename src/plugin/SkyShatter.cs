using System;
using System.Collections.Generic;

// What Crevane loses to the black hole: chunks of its crust hanging beside the wound, rocks that leave it in two long
// streams, and the glowing gas and the dust between them. Engine-free like SkyShapes; ShatteredWorld.cs puts it on screen.
//
// Lengths are in parts of the planet's own radius, its middle at 0. x points to the hole, y off the plane of the disk, z the
// way the planet goes. What leaves on the side of the hole falls ahead of the planet, for what is nearer goes round faster; what
// leaves on the other side falls behind.
namespace PhoenixSky
{
    public struct ShatterPiece
    {
        public int Shape;           // which of the models
        public Vec3d At, Axis;
        public double Size;         // its half breadth
        public double Turned;       // radians, to begin with, round its axis
        public double Pace;         // radians a second
        public double Heat;         // 0..1: how much its broken underside glows
        public Vec3d Side;          // for one that goes round the planet: a quarter of its way on from At, as far out
        public double Round;        // radians a second; 0 for one that hangs where it is
    }

    public enum ShatterWay { In, Out, Round }

    public struct ShatterRock
    {
        public ShatterWay Way;
        public int Shape;
        public double Start, Lasts;             // how far on it is at first (0..1), and the seconds from one end to the other
        public double Aside, Angle, Rise;       // where in its stream it is; round the planet: how far out, where, how far off the plane
        public double Size, Turned, Pace;
        public Vec3d Axis;
    }

    // Seconds for all that drifts and turns. They run with the game's, but in time warp no faster than the eye can follow, and
    // they do not leap when a save is loaded or the game stands still for a while.
    public sealed class ShatterClock
    {
        double game, real;
        bool runs;
        public double Seconds { get; private set; }

        public void Tick(double gameTime, double realTime)
        {
            double went = gameTime - game, waited = Math.Min(0.25, Math.Max(0, realTime - real));
            if (runs && went > 0) Seconds += Math.Min(went, waited * SkyShatter.MostPace);
            game = gameTime;
            real = realTime;
            runs = true;
        }
    }

    public static class SkyShatter
    {
        public const double MostPace = 40;      // times real time
        public const double Bob = 0.015;        // how far a piece sways about its place
        public const int RockCount = 230;
        const int Falling = 130, Flung = 45;    // the rest go round
        const double InLong = 9, InBend = 3.0, OutLong = 7, OutBend = 2.6;

        static double R(int k, int of) { return SkyNoise.Hash(k * 31 + of, 7717 + of); }
        static double Clamp01(double v) { return v > 0 ? (v < 1 ? v : 1) : 0; }     // NaN gives 0

        static Vec3d Axis(int k)
        {
            double y = 2 * R(k, 1) - 1, a = 2 * Math.PI * R(k, 2), flat = Math.Sqrt(Math.Max(0, 1 - y * y));
            return new Vec3d(flat * Math.Cos(a), y, flat * Math.Sin(a));
        }

        // ---- the big pieces ----
        static ShatterPiece[] islands;

        // how far from the way to the hole, where round it (0: ahead, 90: off the plane), how far out, and how big: the five that
        // make the picture. The rest are strewn among them.
        static readonly double[] Placed = {
            50, 25, 1.52, 0.23,
            64, 200, 1.46, 0.19,
            36, 112, 1.86, 0.17,
            74, 305, 1.36, 0.11,
            24, 258, 2.35, 0.14 };

        public static ShatterPiece[] Islands()
        {
            if (islands != null) return islands;
            const int all = 15, first = 5;
            ShatterPiece[] made = new ShatterPiece[all];
            for (int i = 0, k = 0; i < all; k++)
            {
                double from, round, away, size;
                if (i < first) { from = Placed[i * 4]; round = Placed[i * 4 + 1]; away = Placed[i * 4 + 2]; size = Placed[i * 4 + 3]; }
                else
                {
                    from = 8 + 74 * R(k, 11);
                    round = 360 * R(k, 12);
                    away = 1.35 + 2.2 * R(k, 13);
                    size = 0.035 + 0.065 * R(k, 14);
                }
                from *= Math.PI / 180;
                round *= Math.PI / 180;
                ShatterPiece p = new ShatterPiece();
                p.At = new Vec3d(Math.Cos(from), Math.Sin(from) * Math.Sin(round), Math.Sin(from) * Math.Cos(round)) * away;
                p.Size = size;
                bool free = true;
                for (int o = 0; o < i; o++) if ((made[o].At - p.At).Length < 1.15 * (made[o].Size + size) + 2 * Bob) free = false;
                if (!free) continue;
                p.Shape = i % 5;
                p.Axis = Axis(k + 100);
                p.Turned = 0.9 * (R(k, 15) - 0.5);
                p.Pace = 2 * Math.PI / (3600 * (0.8 + 2.2 * R(k, 16) + 9 * size));
                p.Heat = 0.45 + 0.55 * R(k, 17);
                made[i++] = p;
            }
            return islands = made;
        }

        // where a piece is now: it goes round, or sways a little, never far
        public static Vec3d Where(ShatterPiece p, double seconds)
        {
            if (p.Round > 0)
            {
                double a = seconds * p.Round % (2 * Math.PI);
                return p.At * Math.Cos(a) + p.Side * Math.Sin(a);
            }
            return p.At + p.Axis * (Bob * Math.Sin(seconds * p.Pace * 0.7 + p.Heat * 9));
        }

        // ---- the chunks that drift round it ----
        const int Rings = 8, InRing = 5;
        const double FirstRing = 1.42, Apart = 0.32;        // farther apart than two of the biggest are broad
        const double Pull = 4.8955e10;                      // the planet's, for its own radius of 200 km (metres, seconds)
        static ShatterPiece[] drifters;

        // Each ring is tilted its own way and has one speed, that of things in orbit there: so two chunks of one ring keep their
        // distance, and those of two rings never come near enough to touch. No ring passes through a piece that hangs.
        public static ShatterPiece[] Drifters()
        {
            if (drifters != null) return drifters;
            List<ShatterPiece> made = new List<ShatterPiece>();
            for (int ring = 0; ring < Rings; ring++)
            {
                double far = FirstRing + Apart * ring, metres = far * 200000, round = Math.Sqrt(Pull / (metres * metres * metres));
                Vec3d first = new Vec3d(), second = new Vec3d();
                double room = 0;
                for (int k = 0; k < 400 && room < 0.13; k++)
                {
                    double tilt = (0.05 + 0.65 * R(k + 1000 * ring, 81)), node = 2 * Math.PI * R(k + 1000 * ring, 82);
                    Vec3d a = new Vec3d(Math.Cos(node), 0, Math.Sin(node)), b = new Vec3d(-Math.Sin(node) * Math.Cos(tilt), Math.Sin(tilt), Math.Cos(node) * Math.Cos(tilt));
                    double free = 9;
                    foreach (ShatterPiece p in Islands())
                        for (int i = 0; i < 180; i++)
                        {
                            double t = Math.PI * i / 90;
                            free = Math.Min(free, ((a * Math.Cos(t) + b * Math.Sin(t)) * far - p.At).Length - p.Size - 2 * Bob);
                        }
                    if (free <= room) continue;
                    room = free;
                    first = a;
                    second = b;
                }
                for (int i = 0; i < InRing; i++)
                {
                    int k = 500 + ring * InRing + i;
                    double angle = 2 * Math.PI * (i + 0.55 * R(k, 83)) / InRing, s = R(k, 84);
                    ShatterPiece p = new ShatterPiece();
                    p.Size = Math.Min(0.025 + 0.095 * s * s, 0.9 * room);
                    p.Shape = 5 + (ring + i) % 4;
                    p.At = (first * Math.Cos(angle) + second * Math.Sin(angle)) * far;
                    p.Side = (second * Math.Cos(angle) - first * Math.Sin(angle)) * far;
                    p.Round = round;
                    p.Axis = Axis(k);
                    p.Turned = 6.28 * R(k, 85);
                    p.Pace = 2 * Math.PI / (420 + 1500 * R(k, 86) + 9000 * p.Size);
                    p.Heat = R(k, 87);
                    made.Add(p);
                }
            }
            return drifters = made.ToArray();
        }

        // ---- the two streams ----

        // The middle of a stream, from the ground (0) to where it is lost in the disk (1)
        public static Vec3d Path(bool toHole, double share)
        {
            return toHole ? new Vec3d(0.58 + InLong * Math.Pow(share, 1.12), 0, InBend * Math.Pow(share, 1.8))
                          : new Vec3d(-1.22 - OutLong * Math.Pow(share, 1.12), 0, -OutBend * Math.Pow(share, 1.8));
        }

        // half the breadth of a stream there
        static double Wide(bool toHole, double share) { return toHole ? 0.42 + 0.50 * share : 0.55 + 0.55 * share; }

        public static ShatterRock Rock(int i)
        {
            ShatterRock r = new ShatterRock();
            r.Way = i < Falling ? ShatterWay.In : i < Falling + Flung ? ShatterWay.Out : ShatterWay.Round;
            r.Shape = i % 3;
            r.Start = R(i, 21);
            r.Angle = 2 * Math.PI * R(i, 22);
            double small = Math.Pow(R(i, 23), 4);
            r.Size = 0.0035 + (r.Way == ShatterWay.In ? 0.030 : 0.016) * small;
            r.Aside = Math.Sqrt(R(i, 24));
            r.Rise = R(i, 25) - 0.5;
            r.Lasts = r.Way == ShatterWay.Round ? 3600 * (2 + 4 * R(i, 26)) : 60 * (20 + 18 * R(i, 26));
            r.Axis = Axis(i + 400);
            r.Turned = 6.28 * R(i, 27);
            r.Pace = 2 * Math.PI / (240 + 1900 * R(i, 28) + 30000 * r.Size);
            return r;
        }

        // how far on a rock is, 0..1
        public static double Share(ShatterRock r, double seconds)
        {
            double s = r.Start + seconds / r.Lasts;
            return s - Math.Floor(s);
        }

        // where it is then, and how much of its size it has
        public static void Along(ShatterRock r, double share, out Vec3d at, out double grown)
        {
            if (r.Way == ShatterWay.Round)
            {
                // a cloud round the planet, thickest in the plane it moves in
                double a = r.Angle + 2 * Math.PI * share, far = 1.30 + 1.9 * r.Aside * r.Aside;
                at = new Vec3d(Math.Cos(a) * far, r.Rise * 0.9 * Math.Sin(a + 9 * r.Start), Math.Sin(a) * far);
                grown = 1;
                return;
            }
            bool toHole = r.Way == ShatterWay.In;
            // it leaves from all over the wound, and is drawn together before the stream opens again
            double wide = Wide(toHole, share) * r.Aside * (toHole ? 1 : 0.8);
            Vec3d middle = Path(toHole, share);
            at = middle + new Vec3d(0, Math.Sin(r.Angle) * wide, Math.Cos(r.Angle) * wide);
            grown = SkyShapes.Smooth(0, 0.06, share) * (1 - SkyShapes.Smooth(0.82, 1, share));
        }

        // how hot a rock still is so far on, 0..1: only what comes out of the wound glows
        public static double Glowing(ShatterRock r, double share)
        {
            return r.Way == ShatterWay.In ? (0.35 + 0.65 * R((int)(r.Start * 4096), 31)) * (1 - SkyShapes.Smooth(0.05, 0.45, share)) : 0;
        }

        // the colour of something that hot: white-gold, orange, a deep red, dark
        public static Rgba Heat(double heat)
        {
            Rgba dark = new Rgba(0.10f, 0.02f, 0.01f, 1f), red = new Rgba(0.75f, 0.14f, 0.03f, 1f), orange = new Rgba(1f, 0.46f, 0.12f, 1f), gold = new Rgba(1f, 0.84f, 0.52f, 1f);
            if (heat < 0.35) return Rgba.Lerp(dark, red, (float)(heat / 0.35));
            if (heat < 0.70) return Rgba.Lerp(red, orange, (float)((heat - 0.35) / 0.35));
            return Rgba.Lerp(orange, gold, (float)((heat - 0.70) / 0.30));
        }

        // ---- gas and dust ----
        const int Puffs = 64, DustPuffs = 40, CloudPuffs = 30, Strands = 9, StrandParts = 34;

        // fire: soft puffs of light; strands: fine threads along u, light too; dust: soft puffs that cover what is behind them.
        // planet: its middle from the camera, in metres; u, n, v: the ways to the hole, off the plane and ahead; radius in metres.
        public static void Gas(ISkyMesh fire, ISkyMesh strands, ISkyMesh dust, Vec3d planet, Vec3d u, Vec3d n, Vec3d v, double radius, double seconds, float strength)
        {
            if (!(strength > 0)) return;
            for (int i = 0; i < Puffs; i++)
            {
                double lasts = 1300 + 700 * R(i, 41), s = R(i, 42) + seconds / lasts;
                s -= Math.Floor(s);
                double wide = Wide(true, s) * 0.62 * Math.Sqrt(R(i, 43)), a = 2 * Math.PI * R(i, 44) + 1.6 * s;
                Vec3d at = Path(true, s) + new Vec3d(0, Math.Sin(a) * wide, Math.Cos(a) * wide);
                double hot = Math.Pow(1 - s, 1.7), size = 0.24 + 0.62 * s;
                double shows = 0.30 * SkyShapes.Smooth(0, 0.07, s) * (1 - SkyShapes.Smooth(0.55, 1, s)) * (0.55 + 0.45 * hot);
                Puff(fire, planet + (u * at.x + n * at.y + v * at.z) * radius, size * radius, a + seconds / 9000, Heat(0.18 + 0.72 * hot), shows * strength);
            }
            // the heart's own haze, in the wound
            for (int i = 0; i < 5; i++)
            {
                double beat = 0.82 + 0.18 * Math.Sin(seconds / 90 + i * 2.1);
                Vec3d at = new Vec3d(0.62 + 0.10 * i, 0.10 * Math.Sin(i * 2.4), 0.10 * Math.Cos(i * 2.4));
                Puff(fire, planet + (u * at.x + n * at.y + v * at.z) * radius, (0.62 - 0.05 * i) * radius, i * 1.3, Heat(0.62 + 0.05 * i), 0.13 * beat * strength);
            }
            for (int k = 0; k < Strands; k++) Strand(strands, k, planet, u, n, v, radius, seconds, strength);
            Rgba brown = new Rgba(0.27f, 0.155f, 0.085f, 1f), dim = new Rgba(0.15f, 0.085f, 0.05f, 1f);
            for (int i = 0; i < DustPuffs; i++)
            {
                double lasts = 2200 + 1300 * R(i, 51), s = R(i, 52) + seconds / lasts;
                s -= Math.Floor(s);
                double wide = Wide(false, s) * 0.8 * Math.Sqrt(R(i, 53)), a = 2 * Math.PI * R(i, 54);
                Vec3d at = Path(false, s) + new Vec3d(0, Math.Sin(a) * wide, Math.Cos(a) * wide);
                double shows = 0.20 * SkyShapes.Smooth(0, 0.10, s) * (1 - SkyShapes.Smooth(0.45, 1, s));
                Puff(dust, planet + (u * at.x + n * at.y + v * at.z) * radius, (0.40 + 0.75 * s) * radius, a + seconds / 15000, dim, shows * strength);
            }
            for (int i = 0; i < CloudPuffs; i++)
            {
                double a = 2 * Math.PI * (R(i, 61) + seconds / 14000), far = 1.45 + 1.5 * R(i, 62);
                Vec3d at = new Vec3d(Math.Cos(a) * far, 0.30 * (R(i, 63) - 0.5), Math.Sin(a) * far);
                // lit from the hole's side, and glowing a little with the wound's light before it
                double front = 0.5 + 0.5 * at.x / far;
                Puff(dust, planet + (u * at.x + n * at.y + v * at.z) * radius, (0.45 + 0.35 * R(i, 64)) * radius, 6.28 * R(i, 65), Rgba.Lerp(dim, brown, (float)front), 0.10 * strength);
            }
        }

        // One soft picture that faces the camera. What is nearer than its own size fades: a craft flies into a haze, not a wall.
        static void Puff(ISkyMesh m, Vec3d at, double half, double turned, Rgba colour, double shows)
        {
            double away = at.Length;
            shows *= SkyShapes.Smooth(0.45, 1.7, away / half);
            if (!(shows > 0.0005))
            {
                shows = 0;                       // it keeps its place in the mesh, so that the next frame has the same pieces
                if (!(away > 0)) at = new Vec3d(0, 0, 1);
            }
            Vec3d right, up;
            SkyShapes.Facing(at, out right, out up);
            double c = Math.Cos(turned) * half, s = Math.Sin(turned) * half;
            colour.a = (float)Clamp01(shows);
            SkyShapes.Billboard(m, at, right * c + up * s, up * c - right * s, colour);
        }

        static readonly Vec3d[] line = new Vec3d[StrandParts + 1];

        // a thread of gas drawn out of the wound, winding round the stream's middle
        static void Strand(ISkyMesh m, int k, Vec3d planet, Vec3d u, Vec3d n, Vec3d v, double radius, double seconds, float strength)
        {
            double off = 0.10 + 0.30 * R(k, 71), turn = 2 * Math.PI * R(k, 72), wind = 1.2 + 2.4 * R(k, 73), ends = 0.55 + 0.45 * R(k, 74), broad = 0.050 + 0.075 * R(k, 75);
            double sway = seconds / (900 + 600 * R(k, 76));
            for (int i = 0; i <= StrandParts; i++)
            {
                double s = ends * i / StrandParts, a = turn + wind * s * 4 + 0.35 * Math.Sin(sway + 6 * s), wide = off * (1 - 0.55 * SkyShapes.Smooth(0, 0.25, s) + 1.3 * s);
                Vec3d at = Path(true, s) + new Vec3d(0, Math.Sin(a) * wide, Math.Cos(a) * wide);
                line[i] = planet + (u * at.x + n * at.y + v * at.z) * radius;
            }
            double run = 1.7 + R(k, 77), flows = seconds / 760 * (0.8 + 0.4 * R(k, 78));
            flows -= Math.Floor(flows);
            int left = -1, right = -1;
            for (int i = 0; i <= StrandParts; i++)
            {
                double s = (double)i / StrandParts;
                Vec3d along = (line[Math.Min(StrandParts, i + 1)] - line[Math.Max(0, i - 1)]).Normalized, view = line[i];
                double away = view.Length;
                Vec3d aside = Vec3d.Cross(along, view * (1 / Math.Max(1, away)));
                double seen = aside.Length;                                    // 1 from the side, 0 along it
                aside = seen > 1e-6 ? aside * (1 / seen) : SkyMath.RibbonSide(along, new Vec3d(0, 1, 0));
                double half = broad * radius * (0.75 + 1.6 * s), least = 0.0008 * away, thin = half < least ? half / least : 1;
                double shows = 0.62 * strength * thin * SkyShapes.Smooth(0, 0.05, s) * Math.Pow(1 - s, 1.2) * SkyShapes.Smooth(0.10, 0.45, seen) * SkyShapes.Smooth(1.2, 5, away / half);
                Rgba c = Heat(0.25 + 0.70 * Math.Pow(1 - s, 1.5));
                c.a = (float)Clamp01(shows);
                Vec3d w = aside * Math.Max(half, least);
                float along01 = (float)(run * s * 2 - flows);
                int a = m.Add(view - w, along01, 0f, c), b = m.Add(view + w, along01, 1f, c);
                if (i > 0) m.Quad(left, right, a, b);
                left = a;
                right = b;
            }
        }
    }
}
