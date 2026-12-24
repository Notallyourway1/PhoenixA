using System;

// The gas a star loses to the hole it goes round. It leaves the star on the side of its partner, falls over to it in one long bend,
// runs into the rim of a flat disk and winds in round the hole, brighter and hotter the deeper it gets. Engine-free like SkyShapes.
//
// All of it has its place in space. The falling part is a rope of bands that turn to the camera where they lie, round a soft glow that
// goes on where the gas runs at the camera and no band can be laid; what winds in is laid flat in the plane of the orbit. (Set out side by
// side across the screen, the bands all changed sides at once where the gas ran at the camera, and crossed there in one bright point; and
// round the hole they stood up like the staves of a barrel.)
//
// It is meant for paint that covers what is behind it just as much as it shows itself. Light alone, laid over the bright star or over its
// rays, burnt out to white, and the star behind the disk seemed to stand before it.
namespace PhoenixSky
{
    public static class SkyStream
    {
        // the points it is laid along: down to the ring, then round in it. Seven and a half degrees apart no corner shows
        const int Fall = 34, Wind = 150, Whole = Fall + Wind;
        const double Round = 3.1 * 2 * Math.PI, Pitch = 0.138;      // how far round it goes (radians), and how fast it draws in: a share of its distance for each radian
        const double FallRun = 1.9;                                 // how often the picture repeats on the way down
        const int Broad = 4, Strands = 2, Sheets = 3, SheetRows = 4;
        const int DiskRings = 12, DiskRound = 48;
        const double Back = 0.17, Ahead = 0.16;                     // where it runs into the ring: so far before the hole, and so far to its side, of the way between the two
        static readonly double JointAt = Math.Sqrt(Back * Back + Ahead * Ahead);
        const double DiskIn = 0.03, DiskOut = 1.22;                 // the disk's edges, in distances of the ring's beginning from the hole
        // and what is seen of it from its edge, from the outside in: half as long and as tall in the same distances, how near the hole its colour is, and its light
        static readonly double[] EdgeLong = { 1.30, 0.75, 0.32 }, EdgeTall = { 0.050, 0.044, 0.036 }, EdgeHeat = { 1.0, 0.45, 0.15 }, EdgeLight = { 0.50, 0.45, 0.45 };
        // About half the breadth of a point on the screen, in parts of how far off it is. What is thinner flickers as the view moves: it is drawn that broad, and as much fainter.
        const double Thinnest = 0.0008;

        // What is the same for every pair. For each point: how much of the picture lies behind it; how near the hole it is (1 where the
        // ring begins) and which way from it; half its width, to its distance from the hole (on the way down: to the star's radius); how
        // far it is laid flat already; how much brighter it is for running into the ring; and how the sheets and the strands come and go.
        static readonly double[] run = new double[Whole], near = new double[Whole], cos = new double[Whole], sin = new double[Whole], girth = new double[Whole],
                                 flat = new double[Whole], level = new double[Whole], hit = new double[Whole], sheetShows = new double[Whole], strandShows = new double[Whole];
        static readonly int laid, winds;                            // the point from which on it is quite flat, and the first one of the sheets
        static readonly double[] ringAt = new double[DiskRings], ringThin = new double[DiskRings], ringThick = new double[DiskRings], ringCover = new double[DiskRings];
        static readonly double[] roundCos = new double[DiskRound + 1], roundSin = new double[DiskRound + 1];

        // and what is worked out anew each frame, but not made anew (the game draws on one thread)
        static readonly Vec3d[] path = new Vec3d[Whole], aside = new Vec3d[Whole];      // where the gas runs, and the way across it in the plane of the orbit
        static readonly double[] wide = new double[Whole], shows = new double[Whole];   // half its width in metres; how much of its light it has there
        static readonly Vec3d[] seen = new Vec3d[Whole];                                // which way the middle of the falling gas is seen, one step ahead,
        static readonly double[] glow = new double[Whole], cut = new double[Whole];    // half the breadth of its soft glow there, and whether it is drawn narrower than it is (0 to 1)
        static readonly Rgba[] tone = new Rgba[Whole], ringTone = new Rgba[DiskRings];

        static readonly Rgba White = new Rgba(1f, 1f, 1f, 1f);
        // the colour of the gas by how near the hole it is
        static readonly double[] HeatAt = { 1.0, 0.55, 0.28, 0.12, 0.03 };
        static readonly Rgba[] HeatTone = { new Rgba(1f, 0.39f, 0.13f, 1f), new Rgba(1f, 0.53f, 0.19f, 1f), new Rgba(1f, 0.70f, 0.33f, 1f),
                                            new Rgba(1f, 0.88f, 0.62f, 1f), new Rgba(0.80f, 0.90f, 1f, 1f) };

        static SkyStream()
        {
            double ran = FallRun;
            for (int i = 0; i < Whole; i++)
            {
                double turned = 0;
                near[i] = 1;
                if (i < Fall)
                {
                    double q = (double)i / Fall;
                    run[i] = FallRun * q;
                    girth[i] = 0.30 - 0.21 * Math.Sqrt(q);
                }
                else
                {
                    turned = Round * (i - Fall) / (Wind - 1);
                    near[i] = Math.Exp(-Pitch * turned);
                    girth[i] = 0.054 + 0.19 * SkyShapes.Smooth(0, 3.6, turned);
                    run[i] = ran;
                    ran += Round / (Wind - 1) / 2.6 * Math.Sqrt(near[i]);          // it goes round faster the nearer it is
                }
                cos[i] = Math.Cos(turned);
                sin[i] = Math.Sin(turned);
                double past = run[i] - FallRun, deep = turned / Round;
                flat[i] = SkyShapes.Smooth(-0.4, 0.95, past);
                level[i] = SkyShapes.Smooth(-1.9, -0.20, past);                    // all the way from the star, and done before the ring: like a funnel
                hit[i] = Math.Exp(-(past - 0.15) * (past - 0.15) / 0.22);
                sheetShows[i] = SkyShapes.Smooth(-0.4, 0.7, past) * (1 - SkyShapes.Smooth(0.66, 1, deep));
                strandShows[i] = SkyShapes.Smooth(0, 0.35, run[i]) * (1 - SkyShapes.Smooth(0.55, 1, deep));
            }
            while (flat[laid] < 1) laid++;
            while (!(sheetShows[winds + 1] > 0)) winds++;
            for (int i = 0; i < DiskRings; i++)
            {
                double x = ringAt[i] = DiskOut * Math.Pow(DiskIn / DiskOut, (double)i / (DiskRings - 1)), edge = SkyShapes.Smooth(DiskIn, 0.085, x);
                ringThin[i] = 0.12 * (1 - SkyShapes.Smooth(0.60, DiskOut, x)) * edge;
                ringThick[i] = 1.60 * Math.Exp(-x / 0.16) * edge;
                ringCover[i] = 0.92 * (1 - SkyShapes.Smooth(0.22, 0.98, x)) * edge;
            }
            for (int j = 0; j <= DiskRound; j++)
            {
                roundCos[j] = Math.Cos(2 * Math.PI * j / DiskRound);
                roundSin[j] = Math.Sin(2 * Math.PI * j / DiskRound);
            }
        }

        static double Clamp01(double v) { return v > 0 ? (v < 1 ? v : 1) : 0; }     // NaN gives 0
        static Rgba With(Rgba c, double alpha) { c.a = (float)Clamp01(alpha); return c; }

        static Rgba Heat(double x)
        {
            for (int i = 1; i < HeatAt.Length; i++)
                if (x > HeatAt[i]) return Rgba.Lerp(HeatTone[i], HeatTone[i - 1], (float)((x - HeatAt[i]) / (HeatAt[i - 1] - HeatAt[i])));
            return HeatTone[HeatAt.Length - 1];
        }

        // donor, taker: the star's middle and the hole's, from the camera. heading: the way the star moves round the hole. colour: the
        // star's. gas: fine threads along u; sheet: billowing gas that repeats both ways; glows: a soft dot.
        public static void Draw(ISkyMesh gas, ISkyMesh sheet, ISkyMesh glows, Vec3d donor, Vec3d taker, double donorRadius, Vec3d heading, Rgba colour,
                                double seconds, float strength)
        {
            Vec3d apart = taker - donor;
            double length = apart.Length;
            if (!(strength > 0) || !(length > donorRadius)) return;
            Vec3d u = apart * (1 / length);
            Vec3d v = heading - u * Vec3d.Dot(heading, u);
            v = v.Length > 1e-9 ? v.Normalized : SkyMath.RibbonSide(u, new Vec3d(0, 1, 0));
            Vec3d n = Vec3d.Cross(u, v);
            // The star has moved on while the gas fell, and the gas with it: it passes the hole on that side, and goes round the same way.
            double back = length * Back, ahead = length * Ahead, from = length * JointAt;
            Vec3d first = u * (-back / from) + v * (ahead / from), next = u * (ahead / from) + v * (back / from);      // from the hole to where the ring begins, and a quarter turn on
            // From inside the ring its light is all round: it may not drown the hole and its own little disk. White light held down is
            // grey, so it keeps the colour of a fire that burns low.
            double within = 0.36 + 0.64 * SkyShapes.Smooth(0.06, 0.60, taker.Length / from), coolest = 1.1 * (1 - within);

            Vec3d leave = donor + u * (donorRadius * 0.97), joint = taker + first * from;
            Vec3d into = (next - first * Pitch).Normalized;
            double hold = 0.36 * (joint - leave).Length;
            Vec3d c1 = leave + u * hold, c2 = joint - into * hold;
            Rgba young = Rgba.Lerp(colour, White, 0.35f);
            for (int i = 0; i < Whole; i++)
            {
                if (i < Fall)
                {
                    double q = (double)i / Fall, p = 1 - q;
                    path[i] = leave * (p * p * p) + c1 * (3 * p * p * q) + c2 * (3 * p * q * q) + joint * (q * q * q);
                    aside[i] = Vec3d.Cross((c1 - leave) * (p * p) + (c2 - c1) * (2 * p * q) + (joint - c2) * (q * q), n).Normalized;
                    wide[i] = donorRadius * girth[i];
                    // It cools as it falls: by way of white and gold, for blue mixed with orange is a dull pink. The hotter it is the more it shines: dim gold is khaki.
                    tone[i] = Rgba.Lerp(young, Heat(0.10 + 0.90 * SkyShapes.Smooth(-0.1, 0.70, q)), (float)SkyShapes.Smooth(0.0, 0.24, q));
                    shows[i] = 1.4 - 0.4 * SkyShapes.Smooth(0.15, 0.60, q);
                }
                else
                {
                    Vec3d outwards = first * cos[i] + next * sin[i], onwards = next * cos[i] - first * sin[i];
                    path[i] = taker + outwards * (from * near[i]);
                    aside[i] = (outwards + onwards * Pitch) * (-1 / Math.Sqrt(1 + Pitch * Pitch));      // the same side as on the way down
                    wide[i] = from * near[i] * girth[i];
                    tone[i] = Heat(Math.Max(near[i], coolest));
                    shows[i] = 1;
                }
                tone[i] = Rgba.Lerp(tone[i], HeatTone[2], (float)(0.55 * hit[i]));
                shows[i] += (within - 1) * flat[i];
            }

            Disk(glows, taker, first, next, n, from, strength, within, coolest);
            // Seen from its edge a flat disk is nothing at all. What is seen there is how thick it is: a line of soft light, and in it two strands of gas that turn to
            // the camera. (Not from in it, where it is all round.)
            double facing = Math.Abs(Vec3d.Dot(taker, n)) / Math.Max(taker.Length, from);
            Edge(glows, taker, n, from, strength * (1 - SkyShapes.Smooth(0.012, 0.05, facing)) * SkyShapes.Smooth(1.3, 2.0, taker.Length / from));
            Rope(gas, glows, n, seconds, strength, 1 - SkyShapes.Smooth(0.06, 0.16, facing));
            Winding(sheet, n, seconds, strength, within);

            // the star is drawn out to a point towards its partner
            Vec3d nose = donor + u * donorRadius;
            Dot(glows, nose, v, Math.Min(donorRadius * 0.45, 0.1 * nose.Length), With(young, strength * 0.30));
            // from afar the middle of the disk is one point of light; nearer to, the hole itself is seen there
            double small = 1 - SkyShapes.Smooth(0.002, 0.009, from * DiskIn / taker.Length);
            if (small > 0) Dot(glows, taker, v, Math.Min(from * 0.20, 0.06 * taker.Length), With(HeatTone[3], strength * 0.8 * small));
        }

        static void Dot(ISkyMesh glows, Vec3d at, Vec3d up, double half, Rgba c)
        {
            Vec3d right, top;
            SkyShapes.Facing(at, up, out right, out top);
            double least = Thinnest * at.Length, small = Math.Min(1, half / least);
            SkyShapes.Billboard(glows, at, right * Math.Max(half, least), top * Math.Max(half, least), With(c, c.a * small * small));
        }

        // The disk itself: a smooth sheet of light, faint at its rim and brightest near the hole. It is the middle of the soft dot all over.
        // The deeper in, the less is seen through it; but not from right at the hole: it is all round there, and would lie over the star too.
        static void Disk(ISkyMesh glows, Vec3d taker, Vec3d first, Vec3d next, Vec3d n, double from, double strength, double within, double coolest)
        {
            double solid = SkyShapes.Smooth(0.05, 0.25, taker.Length / from);
            for (int i = 0; i < DiskRings; i++) ringTone[i] = Heat(Math.Max(ringAt[i], coolest));
            double high = Math.Abs(Vec3d.Dot(taker, n));
            int before = -1;
            for (int j = 0; j <= DiskRound; j++)
            {
                Vec3d outwards = (first * roundCos[j] + next * roundSin[j]) * from;
                int start = -1;
                for (int i = 0; i < DiskRings; i++)
                {
                    Vec3d at = taker + outwards * ringAt[i];
                    double away = Math.Max(1, at.Length), facing = high / away, edgeOn = SkyShapes.Smooth(0, 0.05, facing);
                    // thin gas shines brighter the flatter it is looked through; what is near the hole is too thick for that
                    double there = strength * edgeOn * SkyShapes.Smooth(0.1, 0.6, away / (from * ringAt[i]));
                    double light = Math.Min(1, within * (within * ringThin[i] / (0.25 + 0.75 * facing) + ringThick[i]));
                    // and the less is seen through it
                    double hides = solid * ringCover[i], cover = Math.Max(light, hides / (hides + (1 - hides) * (0.12 + 0.88 * facing)));
                    // what covers more than it shines is darker for it, and redder: dark yellow would be olive
                    Rgba c = ringTone[i];
                    float share = cover > 0 ? (float)(light / cover) : 1;
                    int index = glows.Add(at, 0.5f, 0.5f, With(new Rgba(c.r * share, c.g * share * (float)Math.Sqrt(share), c.b * share * share, 1f), there * cover));
                    if (start < 0) start = index;
                }
                if (before >= 0) for (int i = 0; i + 1 < DiskRings; i++) glows.Quad(before + i, before + i + 1, start + i, start + i + 1);
                before = start;
            }
        }

        // what is seen of the disk from its edge: soft lines of light in its plane, each inside the other
        static void Edge(ISkyMesh glows, Vec3d taker, Vec3d n, double from, double strength)
        {
            if (!(strength > 0)) return;
            Vec3d right, top;
            SkyShapes.Facing(taker, n, out right, out top);
            for (int i = 0; i < EdgeLong.Length; i++)
            {
                double tall = from * EdgeTall[i], least = Thinnest * taker.Length;
                SkyShapes.Billboard(glows, taker, right * (from * EdgeLong[i]), top * Math.Max(tall, least), With(Heat(EdgeHeat[i]), strength * EdgeLight[i] * Math.Min(1, tall / least)));
            }
        }

        // The falling gas: a smooth glow, and round it broad bands of threads that wind round one another, each torn thick and thin on its
        // own. Where it runs into the ring they are laid flat and end; the thin strands go on, nearly to the hole.
        static void Rope(ISkyMesh gas, ISkyMesh glows, Vec3d n, double seconds, double strength, double strands)
        {
            double slide = seconds * 0.10 - Math.Floor(seconds * 0.10);     // the picture repeats: a float has no digits to spare for the hours played
            for (int k = -1; k < Broad + (strands > 0 ? Strands : 0); k++)
            {
                bool smooth = k < 0, strand = k >= Broad;
                // the bands are spread evenly round the middle: by chance they would all cross in one place now and then, and the rope had a neck there
                double own = SkyNoise.Hash(k + 1, 90), place = (k - 1.0) / (Broad - 1), away = k <= 0 ? 0 : 0.95 + 0.3 * SkyNoise.Hash(k, 91), lane = strand ? 0.7 * (k - Broad - 0.5) : 0;
                double body = smooth ? 3.4 : k == 0 ? 2.4 : strand ? 0.34 : 1.3, light = strength * (smooth ? 0.46 : k == 0 ? 0.24 : strand ? 0.30 * strands : 0.28);
                int count = strand ? Whole : laid + 1;
                for (int i = 0; i < count; i++)
                {
                    double s = run[i], turn = 2 * Math.PI * (s * 0.55 + place) - seconds * 0.12;
                    double clump = SkyNoise.Value(s * 1.9 - seconds * 0.20, k * 3.5 + 9);
                    double off = away * Math.Cos(turn) * (1 - flat[i]) + lane * flat[i], up = away * Math.Sin(turn) * (1 - 0.92 * level[i]);
                    if (!smooth) off += 0.7 * (SkyNoise.Value(s * 1.7 - seconds * 0.12, own * 20 + 7) - 0.5);
                    Vec3d at = path[i] + aside[i] * (wide[i] * off) + n * (wide[i] * up);
                    double distance = Math.Max(1, at.Length), half = wide[i] * body * (0.75 + 0.5 * SkyNoise.Value(s * 1.3 - seconds * 0.12, own * 40));
                    if (k <= 0) half *= 0.45 + 0.55 * Math.Min(1, s / FallRun);     // the star is drawn out to a point: the middle of it starts slim
                    double bright = light * shows[i] * (1 + 0.7 * hit[i]) * (smooth ? 0.85 + 0.3 * clump : 0.35 + 1.1 * clump * clump);
                    // The threads are seen in the soft glow. Right beside the camera that is not drawn as broad as they are spread: what lies outside it would be loose wires.
                    if (!smooth && !strand && cut[i] > 0) bright *= 1 - cut[i] * SkyShapes.Smooth(0.4, 0.95, (at * (1 / distance) - seen[i]).Length / glow[i]);
                    // drawn large, a strand is a row of wires
                    bright *= strand ? strandShows[i] * (1 - 0.75 * SkyShapes.Smooth(0.015, 0.05, wide[i] * body / distance)) : SkyShapes.Smooth(0, 0.16, s) * (1 - flat[i]);
                    if (!strand)
                    {
                        // it sinks into the plane of the disk: from its edge it is seen to thin out, and is thicker for it, for all the gas is still there
                        double edgeOn = 1 - SkyShapes.Smooth(0.02, 0.45, Math.Abs(Vec3d.Dot(at, n)) / distance), thin = 1 - (0.80 * level[i] + (smooth ? 0.16 * flat[i] : 0)) * edgeOn;
                        half *= (1 - 0.4 * flat[i]) * thin;
                        bright = 1 - Math.Pow(1 - Clamp01(bright), 1 / Math.Max(0.6, thin));
                        // Where it turns round in the disk, as seen from there, it is the disk's by now, and goes out: it lies over itself there, and would end in a knob.
                        // It keeps a little, and its glow gets thinner instead: gone altogether, it left a dark neck before the camera.
                        double turns = SkyShapes.Smooth(0, 0.6, flat[i]) * edgeOn * (1 - SkyShapes.Smooth(0.1, 0.75, Math.Abs(Vec3d.Dot(at, aside[i])) / distance));
                        bright *= 1 - 0.85 * turns;
                        if (smooth) half *= 1 - 0.3 * turns;
                    }
                    // None may fill the view: near by it is drawn narrower than it is. That sets in little by little, or its outline had a corner there.
                    double whole = half / distance, most = smooth ? 0.13 : strand ? 0.05 : 0.09, over = whole / most * (whole / most), drawn = whole / Math.Sqrt(Math.Sqrt(1 + over * over));
                    if (smooth)
                    {
                        seen[i] = at * (1 / distance);
                        glow[i] = drawn;
                        cut[i] = SkyShapes.Smooth(0.11, 0.26, whole);
                    }
                    if (drawn < Thinnest)
                    {
                        bright *= drawn / Thinnest;
                        drawn = Thinnest;
                    }
                    SkyWind.Put(i, at, drawn * distance, With(Rgba.Lerp(tone[i], White, (float)(0.16 * clump * clump)), bright), (float)(s + own * 5 - slide));
                }
                if (smooth) SkyWind.Stroke(glows, count);
                else SkyWind.Ribbon(gas, count, strand);
            }
        }

        // What winds in on the disk: billowing gas drawn out into long soft streaks, two arms and a wider one over both.
        static void Winding(ISkyMesh sheet, Vec3d n, double seconds, double strength, double within)
        {
            for (int k = 0; k < Sheets; k++)
            {
                bool over = k == 2;
                double own = SkyNoise.Hash(k, 95), body = over ? 2.6 : 1.9, middle = k == 0 ? 0.45 : k == 1 ? -0.45 : 0, repeats = over ? 0.5 : 0.3, light = strength * (over ? 0.24 : 0.36);
                double slide = seconds * 0.10 * repeats - Math.Floor(seconds * 0.10 * repeats);
                int previous = -1;
                for (int i = winds; i < Whole; i++)
                {
                    double s = run[i], clump = SkyNoise.Value(s * 1.5 - seconds * 0.15, k * 3.5 + 60), stray = SkyNoise.Value(s * 1.1 - seconds * 0.11, own * 20 + 37) - 0.5;
                    Vec3d at = path[i] + aside[i] * (wide[i] * (middle + 0.5 * stray)) + n * (wide[i] * 0.06 * (k - 1));
                    double away = Math.Max(1, at.Length), facing = Math.Abs(Vec3d.Dot(at, n)) / away, half = wide[i] * body;
                    // (thick near the hole, as the disk is)
                    double through = 1 + (0.65 * facing - 0.65) * SkyShapes.Smooth(0.12, 0.55, near[i]);
                    double bright = light * sheetShows[i] * shows[i] * (0.5 + 0.8 * clump) * SkyShapes.Smooth(0.0, 0.10, facing) / through * SkyShapes.Smooth(1, 3, away / half);
                    // the hottest streaks are near the hole
                    Rgba c = Rgba.Lerp(tone[i], White, (float)(0.12 * clump * clump + 0.45 * within * (1 - SkyShapes.Smooth(0.07, 0.34, near[i]))));
                    int index = -1;
                    for (int j = 0; j < SheetRows; j++)
                    {
                        double across = 2.0 * j / (SheetRows - 1) - 1, edge = 1 - across * across;
                        int one = sheet.Add(at + aside[i] * (half * across), (float)(s * repeats + own * 5 - slide), (float)((over ? 0.9 : 0.5) * across + own),
                                            With(c, bright * edge * edge));
                        if (index < 0) index = one;
                    }
                    if (previous >= 0) for (int j = 0; j + 1 < SheetRows; j++) sheet.Quad(previous + j, previous + j + 1, index + j, index + j + 1);
                    previous = index;
                }
            }
        }
    }
}
