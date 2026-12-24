using System;

// Crevane, the planet that is being torn apart inside the accretion disk, and Rhasken, the biggest piece it has lost.
// Everything about their shape is here: the side that faces the black hole is gone, cut to a molten heart that is drawn up
// to a peak; what is left has split into slabs, lifted and tipped near the wound, with chasms between them. Lengths are
// kilometres from the planet's middle until the last line, which turns them into the height map's 0..1.
namespace PhoenixTex
{
    public static partial class Worlds
    {
        // Where the ground's height counts from, how high it can reach, and about where it lies outside the wound.
        // Height 0 is under the lowest ground there is: the game takes what lies below it for the bottom of a sea.
        public const double CrevaneCore = 80, CrevaneReach = 150, CrevaneGround = 200;
        public const double RhaskenCore = 10, RhaskenReach = 16, RhaskenGround = 18;
        const double HeartLevel = 85;                   // the lake of lava at the bottom of the wound

        // The middle of the wound on the map: where the black hole stands in the planet's sky in the first years of a game
        // (measured in the game; Hole.cs says why it does not stay there)
        public const double WoundLatitude = -41, WoundLongitude = 178.7;
        public static readonly double[] Wound = OnTheMap(WoundLatitude, WoundLongitude);

        public static double[] OnTheMap(double latitude, double longitude)
        {
            double a = latitude * Math.PI / 180, o = longitude * Math.PI / 180;
            return new[] { Math.Cos(a) * Math.Cos(o), Math.Sin(a), Math.Cos(a) * Math.Sin(o) };
        }

        struct Torn
        {
            public double Radius;       // km from the middle
            public double Heat;         // 0 cold rock .. 1 lava
            public double Seams;        // 0..1: glowing cracks here, on ground that is not all molten
            public double Broken;       // 0 far from the wound .. 1 at its edge
            public double Chasm, Face;  // 0..1: on the floor of a chasm; on the torn face
            public double Slab;         // a number of its own for each slab
            public double Dust, Glassy, High;
        }

        // The slab this place is on: how far its edge is (a true distance, so that a chasm along it is as wide everywhere),
        // its middle and a number of its own.
        static void Slabs(double x, double y, double z, int seed, out double edge, out double id, out double cx, out double cy, out double cz)
        {
            int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
            double best = 1e9, bx = 0, by = 0, bz = 0;
            id = 0;
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    for (int k = -1; k <= 1; k++)
                    {
                        int px = ix + i, py = iy + j, pz = iz + k;
                        double dx = px + Noise.Unit(px, py, pz, seed) - x, dy = py + Noise.Unit(px, py, pz, seed + 1) - y, dz = pz + Noise.Unit(px, py, pz, seed + 2) - z;
                        double d = dx * dx + dy * dy + dz * dz;
                        if (d >= best) continue;
                        best = d; bx = dx; by = dy; bz = dz;
                        id = Noise.Unit(px, py, pz, seed + 3);
                    }
            cx = x + bx; cy = y + by; cz = z + bz;
            edge = 1e9;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                    for (int k = -2; k <= 2; k++)
                    {
                        int px = ix + i, py = iy + j, pz = iz + k;
                        double dx = px + Noise.Unit(px, py, pz, seed) - x, dy = py + Noise.Unit(px, py, pz, seed + 1) - y, dz = pz + Noise.Unit(px, py, pz, seed + 2) - z;
                        double ox = dx - bx, oy = dy - by, oz = dz - bz, apart = Math.Sqrt(ox * ox + oy * oy + oz * oz);
                        if (apart < 1e-9) continue;
                        edge = Math.Min(edge, ((bx + dx) * ox + (by + dy) * oy + (bz + dz) * oz) / (2 * apart));
                    }
        }

        // 1 in the middle of a crack of that half width, 0 outside it, with steep walls and a flat floor
        static double Cleft(double edge, double half) { return 1 - Step(half * 0.45, half, edge); }

        static Torn Tear(int s, double x, double y, double z)
        {
            Torn t = new Torn();
            double toward = Dot(Wound, x, y, z), angle = Math.Acos(Math.Max(-1, Math.Min(1, toward)));
            double wide = Noise.Fbm(x * 2.3, y * 2.3, z * 2.3, 4, s + 1), ragged = Noise.Fbm(x * 9, y * 9, z * 9, 4, s + 2);
            t.Broken = Step(2.45, 1.05, angle + wide * 0.35);

            // ---- the crust that is left ----
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.2, 0.11, s + 3);
            double edge, id, cx, cy, cz;
            const double Big = 2.7;
            Slabs(px * Big, py * Big, pz * Big, s + 4, out edge, out id, out cx, out cy, out cz);
            t.Slab = id;
            // each slab has been lifted by its own measure and tipped its own way, the more the nearer the wound
            double tip = (px * Big - cx) * (Noise.Unit((int)(id * 9973), 1, 0, s) - 0.5) + (py * Big - cy) * (Noise.Unit((int)(id * 9973), 2, 0, s) - 0.5)
                       + (pz * Big - cz) * (Noise.Unit((int)(id * 9973), 3, 0, s) - 0.5);
            double lifted = ((id - 0.42) * 19 + tip * 34) * (0.12 + 0.88 * t.Broken);
            double inside;
            double old = Noise.Craters(x, y, z, 5.5, 0.35, s + 5, out inside) * 3.2 + Noise.Craters(x, y, z, 14, 0.4, s + 6, out inside) * 1.3;
            double ridge = Noise.Ridged(px * 5, py * 5, pz * 5, 5, s + 7);
            t.High = Step(0.02, 0.30, Noise.Fbm(x * 1.7 + 4, y * 1.7, z * 1.7, 4, s + 8)) * Step(1.5, 2.2, angle);
            t.Dust = Step(0.06, 0.26, Noise.Fbm(x * 2.1, y * 2.1 + 7, z * 2.1, 4, s + 9)) * (1 - t.High);
            double crust = CrevaneGround + lifted + old * (1 - 0.6 * t.Dust) + ridge * (2.2 + 9 * t.High) * (1 - 0.8 * t.Dust) + ragged * 1.6;

            // the great chasms between the slabs, then the smaller ones across them
            double uneven = 0.75 + 0.9 * Noise.Fbm(x * 4, y * 4 + 3, z * 4, 3, s + 10);
            double chasm = Cleft(edge / Big, (0.012 + 0.052 * t.Broken) * Math.Max(0.35, uneven));
            double depth = (7 + 74 * Math.Pow(t.Broken, 1.2)) * (0.75 + 0.5 * Noise.Unit((int)(id * 9973), 5, 0, s));
            const double Small = 8.5;
            double edge2, id2;
            Slabs(px * Small + 9, py * Small, pz * Small, s + 11, out edge2, out id2, out cx, out cy, out cz);
            double open = Step(0.05, 0.45, t.Broken + ragged * 0.5);
            double split = Cleft(edge2 / Small, 0.004 + 0.011 * t.Broken) * open;
            double left = crust + (id2 - 0.5) * 5 * t.Broken * open - split * (2.5 + 15 * t.Broken) * (1 - chasm) - chasm * depth;
            left += chasm * (2.5 * ragged + 4 * Noise.Ridged(x * 13, y * 13, z * 13, 3, s + 12));      // rubble on its floor

            // ---- the torn face: cut nearly flat, so that you look into the planet as into a broken stone ----
            double across = Math.Cos(Math.Min(1.45, angle * (1 + 0.10 * wide)));
            double cut = (HeartLevel - 3 + 22 * wide + 7 * ragged) / Math.Max(0.10, across);
            cut += (9 * Noise.Ridged(px * 7, py * 7, pz * 7, 4, s + 13) - 3) * Step(0.35, 0.8, angle);
            double steps = cut / 6.5 + 0.5 * ragged, whole = Math.Floor(steps);                          // it broke in ledges
            cut = Mixed(cut, (whole + Step(0.55, 1.0, steps - whole) - 0.5 * ragged) * 6.5, 0.55 * Step(0.5, 0.9, angle));
            // the ground beside it has sagged toward it
            double radius = Blend(left, cut, 7);
            t.Face = Step(1.5, 9, left - cut);
            t.Chasm = chasm * (1 - t.Face);

            // ---- the molten heart, and the peak it is drawn up to ----
            double swell = 0.7 * Noise.Fbm(x * 16, y * 16, z * 16, 3, s + 14);
            double drawn = Math.Pow(Math.Max(0, 1 - angle / (0.30 + 0.05 * wide)), 1.7) * 46 * (1 + 0.35 * ragged);
            double heart = HeartLevel + swell + drawn;
            double under = heart - radius;
            t.Radius = Math.Max(radius, heart);

            // ---- how hot: by how deep under the crust it was, and how near the heart ----
            double deep = CrevaneGround - t.Radius;
            t.Heat = Math.Max(Step(-3, 1.5, under), t.Face * Step(52, 116, deep + 16 * ragged) * 0.92);
            t.Heat = Math.Max(t.Heat, t.Chasm * Step(26, 62, deep + 9 * ragged));
            double vein = 1 - Step(0.0, 0.10, Math.Abs(Noise.Gradient(px * 21, py * 21, pz * 21, s + 15) + 0.35 * Noise.Gradient(px * 47, py * 47, pz * 47, s + 16)));
            t.Seams = vein * Math.Max(t.Face * Step(8, 60, deep), Math.Max(0.9 * t.Chasm, 0.55 * split * t.Broken));
            t.Glassy = Step(0.10, 0.28, Noise.Fbm(x * 3.1 + 2, y * 3.1, z * 3.1, 4, s + 17)) * Step(0.35, 0.75, t.Broken) * (1 - t.Face) * (1 - chasm);
            return t;
        }

        // rock laid down in beds, as they show on a broken face: thick and thin ones, no two alike. 0 dark .. 1 light
        static double Beds(double up, double x, double y, double z, int seed)
        {
            double bent = up + 0.9 * Noise.Fbm(x * 3, y * 3, z * 3, 3, seed), across = 0.35 * (x + z);
            return Clamp(0.5 + 0.95 * Noise.Gradient(across, bent * 1.9, 0.5 * y, seed + 1) + 0.6 * Noise.Gradient(across, bent * 5.3, 0.5 * y, seed + 2));
        }

        static double Mixed(double a, double b, double t) { return a + (b - a) * t; }

        // the lower of two, with the corner between them rounded off over that much
        static double Blend(double a, double b, double over)
        {
            double h = Math.Max(over - Math.Abs(a - b), 0) / over;
            return Math.Min(a, b) - h * h * over * 0.25;
        }

        // the colours of rock from red heat to white heat
        static Colour Molten(double heat, Colour deep, Colour bright)
        {
            Colour c = Mix(C(34, 14, 10), Shade(deep, 0.52), Step(0.0, 0.35, heat));
            c = Mix(c, deep, Step(0.30, 0.62, heat));
            c = Mix(c, bright, Step(0.60, 0.95, heat));
            return c;
        }

        // The same as the ground a visitor stands on. What glows there is drawn by the ground itself (Terrain.Glow) and, from
        // afar, by the layer Glow makes: this is only what the light of the disk shows, or lava would look like yellow sand.
        static Colour Skinned(double heat, Colour deep) { return Mix(C(50, 32, 27), Shade(deep, 0.66), Step(0.30, 0.95, heat)); }

        // Crusted lava: dark rafts afloat on it, small ones where it is hottest and great plates toward its shores, some of
        // them broken. 0 raft .. 1 open lava
        static double Skin(int s, double x, double y, double z)
        {
            double px = x, py = y, pz = z, f1, f2, id, g1, g2, id2;
            Warp(ref px, ref py, ref pz, 5, 0.10, s + 20);
            Warp(ref px, ref py, ref pz, 19, 0.018, s + 24);
            Noise.Cells(px * 9, py * 9, pz * 9, s + 21, out f1, out f2, out id);
            Noise.Cells(px * 31, py * 31, pz * 31, s + 25, out g1, out g2, out id2);
            double wide = 0.05 + 0.20 * Step(-0.25, 0.30, Noise.Fbm(x * 4, y * 4, z * 4, 3, s + 26));       // how far apart they have drifted
            double open = 1 - Step(wide * 0.35, wide, f2 - f1), small = 1 - Step(0.03, 0.16, g2 - g1);
            return Clamp(Math.Max(open, small * (0.25 + 0.75 * id)) * (0.75 + 0.5 * id2));
        }

        // ---- Shattered: palette: crust, dust, deep lava, bright lava ----
        static SurfacePoint Shattered(int s, Colour[] p, double x, double y, double z) { return Shattered(s, p, Tear(s, x, y, z), x, y, z); }

        static SurfacePoint Shattered(int s, Colour[] p, Torn t, double x, double y, double z)
        {
            double grain = 1 + Noise.Fbm(x * 52, y * 52, z * 52, 4, s + 22) * 0.34;
            Colour c = Mix(Shade(p[0], 0.78 + 0.5 * t.Slab), p[1], 0.75 * t.Dust + 0.25 * t.High);
            c = Mix(c, C(26, 24, 30), 0.8 * t.Glassy);
            // the torn face shows its beds, darker and lighter by turns, and is scorched
            double bed = Beds(t.Radius * 0.42, x, y, z, s + 23);
            c = Mix(c, Mix(C(58, 40, 34), C(112, 74, 54), bed), t.Face * 0.9);
            c = Mix(c, C(46, 34, 32), t.Chasm * 0.8);
            c = Shade(c, grain);
            double skin = Skin(s, x, y, z), hot = t.Heat * (0.42 + 0.58 * Math.Max(skin, Step(0.93, 1.0, t.Heat) * 0.35));
            if (t.Heat > 0) c = Mix(c, Skinned(hot, p[2]), Step(0.02, 0.4, t.Heat));
            if (t.Seams > 0) c = Mix(c, Skinned(0.55 + 0.35 * t.Seams, p[2]), t.Seams * (1 - t.Heat));

            int biome = 0;                                          // Slab Plains
            if (t.Broken > 0.62) biome = 3;                         // Broken Rim
            if (t.High > 0.5) biome = 1;                            // Far Highlands
            else if (t.Dust > 0.5) biome = 2;                       // Dust Seas
            if (t.Glassy > 0.5) biome = 4;                          // Glass Fields
            if (t.Chasm > 0.5) biome = 5;                           // Burning Chasms
            if (t.Face > 0.5) biome = 6;                            // Torn Face
            if (t.Radius < CrevaneGround - 60 && t.Heat > 0.93) biome = 7;       // Molten Heart
            return Point((t.Radius - CrevaneCore) / CrevaneReach, c, biome);
        }

        // How brightly a place of a broken world glows of itself, 0..255 each: what the plugin lays over it seen from space
        public static void Glow(PlanetSpec p, double x, double y, double z, out byte r, out byte g, out byte b)
        {
            Glow(p, false, x, y, z, out r, out g, out b);
        }

        // The disk it is in: a sky that glows amber on every side, so that no part of it is ever quite dark
        static readonly Colour DiskLight = new Colour(0.21, 0.106, 0.040);

        // inDisk: with what it throws back of that light
        public static void Glow(PlanetSpec p, bool inDisk, double x, double y, double z, out byte r, out byte g, out byte b)
        {
            Colour ground;
            double heat, light;
            if (p.Kind == "Shattered")
            {
                Colour[] own = { Pal(p.Palette, 0), Pal(p.Palette, 1), Pal(p.Palette, 2), Pal(p.Palette, 3) };
                Torn t = Tear(p.Seed, x, y, z);
                SurfacePoint s = Shattered(p.Seed, own, t, x, y, z);
                ground = new Colour(s.R, s.G, s.B);
                double hot = t.Heat * (0.25 + 0.75 * Skin(p.Seed, x, y, z));
                light = Math.Max(Math.Pow(hot, 1.6), 0.55 * t.Seams * t.Seams);
                heat = Math.Max(hot, 0.62 * t.Seams);
            }
            else
            {
                SurfacePoint s = Shard(p.Seed, new[] { Pal(p.Palette, 0), Pal(p.Palette, 1), Pal(p.Palette, 2), Pal(p.Palette, 3) }, x, y, z, out light);
                ground = new Colour(s.R, s.G, s.B);
                heat = 0.40 + 0.45 * light;
            }
            Colour c = Shade(Molten(heat, Pal(p.Palette, 2), Pal(p.Palette, 3)), Clamp(light * 1.15));
            if (inDisk) c = new Colour(c.R + ground.R * DiskLight.R, c.G + ground.G * DiskLight.G, c.B + ground.B * DiskLight.B);
            r = Byte(c.R); g = Byte(c.G); b = Byte(c.B);
        }

        // ---- Shard: one broken piece. Flat faces where it split, the old crust of the planet on one of them, and one side
        // still hot. palette: crust, broken rock, deep lava, bright lava ----
        static SurfacePoint Shard(int s, Colour[] p, double x, double y, double z, out double glow)
        {
            double radius = 1e9, second = 1e9;
            int face = 0;
            for (int k = 0; k < 15; k++)
            {
                // the faces look all ways, evenly: a spiral round the ball, each a little off its place
                double up = 1 - 2 * (k + 0.5) / 15, round = k * 2.39996 + 0.7 * Noise.Unit(k, 1, 0, s), flat = Math.Sqrt(1 - up * up);
                double nx = flat * Math.Cos(round), ny = up, nz = flat * Math.Sin(round);
                double long_ = 1 + 0.42 * nx * nx - 0.20 * ny * ny;                 // longer one way than the others
                double far = (14.2 + 3.4 * Noise.Unit(k, 2, 0, s)) * long_, along = nx * x + ny * y + nz * z;
                if (along <= 0.05) continue;
                double d = far / along;
                if (d < radius) { second = radius; radius = d; face = k; }
                else if (d < second) second = d;
            }
            double ragged = Noise.Fbm(x * 5, y * 5, z * 5, 5, s + 3), corner = second - radius;
            bool crusted = face == 4 || face == 7;                                 // what was the planet's surface
            double inside, craters = crusted ? Noise.Craters(x, y, z, 7, 0.5, s + 4, out inside) * 0.7 : 0;
            double ledge = crusted ? 0 : 0.45 * Noise.Ridged(x * 6, y * 6, z * 6, 4, s + 5);
            radius = Blend(radius, second, 0.9) + ragged * 0.9 + craters + ledge;
            double hot0 = Step(0.15, 0.75, -x * 0.8 + 0.5 * z);
            double edge, id, cx, cy, cz;
            Slabs(x * 3.4 + 0.5 * ragged, y * 3.4 - 0.4 * ragged, z * 3.4 + 0.3 * ragged, s + 6, out edge, out id, out cx, out cy, out cz);
            double crack = Cleft(edge / 3.4, 0.003 + 0.010 * Step(-0.15, 0.5, Noise.Fbm(x * 9, y * 9, z * 9, 3, s + 10) + 0.3 * hot0));
            radius -= crack * 0.8;
            double hot = Step(0.15, 0.75, -x * 0.8 + 0.5 * z + 0.6 * ragged);       // the side it broke off by
            double grain = 1 + Noise.Fbm(x * 40, y * 40, z * 40, 4, s + 7) * 0.32;
            Colour c = crusted ? Mix(p[0], Shade(p[0], 1.35), id) : Mix(Shade(p[1], 0.72), Shade(p[1], 1.25), Beds((0.8 * x + 0.5 * y - 0.3 * z) * 9, x, y, z, s + 8));
            c = Mix(c, C(52, 34, 30), hot * 0.6);
            c = Shade(c, grain);
            glow = Clamp(crack * hot * (0.12 + 1.1 * Step(-0.18, 0.30, Noise.Fbm(x * 7, y * 7, z * 7, 3, s + 9))));
            c = Mix(c, Skinned(0.40 + 0.45 * glow, p[2]), glow);
            int biome = crusted ? 0 : 1;                            // Old Crust, Broken Faces
            if (corner < 1.0) biome = 2;                            // Sharp Edges
            if (hot > 0.6) biome = 3;                               // Burnt Side
            return Point((radius - RhaskenCore) / RhaskenReach, c, biome);
        }

        public static bool IsBroken(string kind) { return kind == "Shattered" || kind == "Shard"; }

        static Biome[] ShatteredBiomes()
        {
            return new Biome[] { new Biome("Slab Plains", 120, 110, 104), new Biome("Far Highlands", 176, 160, 146), new Biome("Dust Seas", 214, 190, 150),
                new Biome("Broken Rim", 150, 76, 48), new Biome("Glass Fields", 40, 40, 70), new Biome("Burning Chasms", 230, 110, 20),
                new Biome("Torn Face", 110, 30, 24), new Biome("Molten Heart", 255, 214, 90) };
        }

        static Biome[] ShardBiomes()
        {
            return new Biome[] { new Biome("Old Crust", 130, 120, 112), new Biome("Broken Faces", 90, 62, 50), new Biome("Sharp Edges", 210, 196, 176),
                new Biome("Burnt Side", 220, 90, 30) };
        }
    }
}
