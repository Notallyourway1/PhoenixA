using System;

namespace PhoenixTex
{
    // Six kinds of rocky world and a banded giant, each driven by a seed and a palette, so a dozen worlds
    // do not look like one world repeated. Written for this pack; nothing is read from any other work.
    public static partial class Worlds
    {
        // ---- the biome maps of each kind (key colours match the config the spec writes) ----
        public static Biome[] KindBiomes(string kind)
        {
            switch (kind)
            {
                case "Temperate":
                    return new Biome[] { new Biome("Ocean", 20, 40, 140), new Biome("Shore", 230, 210, 120), new Biome("Lowlands", 90, 170, 60),
                        new Biome("Forest", 20, 100, 70), new Biome("Drylands", 180, 80, 40), new Biome("Highlands", 130, 110, 100),
                        new Biome("Peaks", 200, 200, 200), new Biome("Ice Cap", 240, 250, 255) };
                case "Cratered":
                    return new Biome[] { new Biome("Highlands", 140, 138, 132), new Biome("Basins", 60, 62, 72),
                        new Biome("Craters", 60, 110, 190), new Biome("Bright Ejecta", 226, 220, 200), new Biome("Polar Ice", 200, 230, 255) };
                case "Dunes":
                    return new Biome[] { new Biome("Dune Sea", 214, 170, 100), new Biome("Salt Flats", 236, 228, 206),
                        new Biome("Canyons", 110, 60, 40), new Biome("Mesas", 190, 100, 60), new Biome("Polar Cap", 225, 232, 240) };
                case "Frozen":
                    return new Biome[] { new Biome("Smooth Ice", 200, 226, 244), new Biome("Chaos Terrain", 170, 120, 92),
                        new Biome("Lineae", 120, 84, 66), new Biome("Cryo Domes", 150, 230, 230), new Biome("Craters", 60, 110, 190) };
                case "Molten":
                    return new Biome[] { new Biome("Cooled Crust", 56, 46, 50), new Biome("Magma Cracks", 240, 150, 30),
                        new Biome("Lava Lakes", 222, 50, 20), new Biome("Ash Fields", 150, 140, 134), new Biome("Ridges", 90, 70, 60) };
                case "Carbon":
                    return new Biome[] { new Biome("Soot Plains", 40, 38, 40), new Biome("Graphite Ridges", 110, 112, 122),
                        new Biome("Frost Craters", 230, 236, 240), new Biome("Tar Pools", 30, 44, 80), new Biome("Rime", 190, 210, 230) };
                case "Shattered": return ShatteredBiomes();       // these two: Shattered.cs
                case "Shard": return ShardBiomes();
                case "Rust":
                    return new Biome[] { new Biome("Rust Plains", 160, 76, 44), new Biome("Canyons", 70, 34, 26),
                        new Biome("Banded Mesas", 210, 140, 76), new Biome("Dust Basins", 224, 198, 160), new Biome("Polar Frost", 226, 234, 240) };
            }
            throw new ArgumentException("no kind " + kind);
        }

        static Colour Pal(int[] palette, int n)
        {
            return new Colour(palette[n * 3], palette[n * 3 + 1], palette[n * 3 + 2]);
        }

        // Builds the world described by a planet spec (rocky kinds only).
        public static World Archetype(PlanetSpec p) { return Archetype(p, true); }

        // landmarks: false leaves the bare ground of its kind (the tests compare the two)
        public static World Archetype(PlanetSpec p, bool landmarks)
        {
            Colour[] c = { Pal(p.Palette, 0), Pal(p.Palette, 1), Pal(p.Palette, 2), Pal(p.Palette, 3) };
            int s = p.Seed;
            Signature g = SignatureOf(p.Name);
            Sampler sampler;
            switch (p.Kind)
            {
                case "Cratered": sampler = delegate(double x, double y, double z) { return Cratered(s, c, g, x, y, z); }; break;
                case "Dunes": sampler = delegate(double x, double y, double z) { return Dunes(s, c, g, x, y, z); }; break;
                case "Frozen": sampler = delegate(double x, double y, double z) { return Frozen(s, c, g, x, y, z); }; break;
                case "Molten": sampler = delegate(double x, double y, double z) { return Molten(s, c, g, x, y, z); }; break;
                case "Carbon": sampler = delegate(double x, double y, double z) { return Carbon(s, c, g, x, y, z); }; break;
                case "Rust": sampler = delegate(double x, double y, double z) { return Rust(s, c, g, x, y, z); }; break;
                case "Shattered": sampler = delegate(double x, double y, double z) { return Shattered(s, c, x, y, z); }; break;
                case "Shard": sampler = delegate(double x, double y, double z) { double glow; return Shard(s, c, x, y, z, out glow); }; break;
                case "Temperate": double level = p.Sea; sampler = delegate(double x, double y, double z) { return Temperate(s, c, level, g.Land, x, y, z); }; break;
                default: throw new ArgumentException(p.Name + " is a " + p.Kind + ", not a rocky kind");
            }
            // the torn planet and its shard are landmarks all over
            if (landmarks && !IsBroken(p.Kind)) sampler = Marked(p.Kind, c, g, s, sampler);
            World world = Make(p.Name, p.Width, p.Height, p.Radius, p.Deformity, sampler, KindBiomes(p.Kind));
            world.HeightWidth = p.Width * 2;       // the ground is finer than its picture: it is walked on
            if (p.Ground > 0) world.Ground = p.Ground;
            return world;
        }

        // Polar ice as it really lies: a ragged sheet with bays, outliers beyond it and bare patches in its fringe.
        // 0 bare .. 1 ice. reach: how near the pole it begins, as the sine of the latitude.
        static double Cap(double x, double y, double z, double reach, int seed)
        {
            double lat = Math.Abs(y);
            if (lat < reach - 0.12) return 0;
            double coarse = Noise.Fbm(x * 6, y * 6, z * 6, 4, seed), fine = Noise.Fbm(x * 23, y * 23, z * 23, 4, seed + 1);
            return Step(reach - 0.024, reach + 0.024, lat + coarse * 0.16 + fine * 0.09);
        }

        // the ice itself is not one white: old and dirty here, fresh and bright there
        static double Frosting(double x, double y, double z, int seed)
        {
            return 0.9 + 0.3 * Noise.Fbm(x * 18, y * 18, z * 18, 4, seed + 13);
        }

        // ---- Temperate: seas, continents, forests and snow, under air that carries clouds ----
        // palette: sea, plants, dry land, bare rock. sea: above 0 more water, below 0 more land
        static SurfacePoint Temperate(int s, Colour[] p, double sea, Geography land, double x, double y, double z)
        {
            double lat = Math.Abs(y);
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.1, 0.42, s);
            double continent = Noise.Fbm(px * 1.8, py * 1.8, pz * 1.8, 8, s + 1);
            double detail = Noise.Fbm(x * 14, y * 14, z * 14, 5, s + 2);
            double e = Shaped(land, continent, x, y, z, px, py, pz, s) + detail * 0.10 - 0.05 - sea;          // above zero is land
            double polar = Step(0.89, 0.96, lat + detail * 0.12);
            double grain = 1 + Noise.Fbm(x * 60, y * 60, z * 60, 3, s + 5) * 0.24;
            Colour snow = C(236, 240, 244);

            if (e <= 0)
            {
                double depth = Clamp(-e / 0.35);
                Colour water = Mix(Mix(p[0], C(70, 160, 160), 0.45), p[0], Step(0.0, 0.18, depth));      // shallows are paler
                water = Mix(water, Shade(p[0], 0.55), Step(0.18, 0.8, depth));
                if (polar > 0.5) return Point(NidelleSeaLevel + 0.006, C(222, 232, 238), 7);
                return Point(NidelleSeaLevel - 0.004 - depth * 0.34, Mix(water, C(150, 190, 200), polar), 0);
            }

            double rise = Clamp(e / 0.38);
            double ridge = Noise.Ridged(px * 5.5, py * 5.5, pz * 5.5, 6, s + 3);
            double mountains = Step(0.18, 0.7, rise) * Math.Pow(ridge, 2.2);
            double height = NidelleSeaLevel + 0.006 + rise * 0.13 + mountains * 0.5;
            double alt = Clamp((height - NidelleSeaLevel) / 0.5);
            double moisture = Noise.Fbm(x * 3.2, y * 3.2, z * 3.2, 5, s + 4) * 1.6 + 0.5 - Step(0.0, 0.6, rise) * 0.2;
            double heat = 1.08 - lat * 1.05 - alt * 0.7 + detail * 0.12;

            int biome;
            Colour c;
            if (rise < 0.035 && mountains < 0.02) { c = Mix(p[2], C(214, 200, 160), 0.55); biome = 1; }
            else if (moisture < 0.38 && heat > 0.55) { c = Mix(p[2], Shade(p[2], 1.18), ridge); biome = 4; }
            else if (moisture > 0.62 && heat > 0.35) { c = Mix(Shade(p[1], 0.66), Shade(p[1], 0.48), (moisture - 0.62) * 2); biome = 3; }
            else { c = Mix(p[1], p[2], Clamp((0.62 - moisture) * 1.3)); biome = 2; }
            if (heat < 0.25) c = Mix(c, p[3], Step(0.25, 0.08, heat));
            if (alt > 0.30) { c = Mix(c, p[3], Step(0.30, 0.48, alt)); biome = 5; }
            if (alt > 0.55 || heat < 0.02) { c = Mix(c, snow, Step(0.52, 0.64, alt) + Step(0.06, -0.1, heat)); biome = 6; }
            c = Shade(c, grain);
            if (polar > 0.5) { c = C(228, 236, 242); biome = 7; }
            return Point(height, c, biome);
        }

        // ---- Cratered: an old airless crust of bright highlands, dark basins and layers of craters ----
        // palette: highland, basin floor, fresh ejecta, polar ice
        static SurfacePoint Cratered(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.4, 0.10, s);
            double ground = Noise.Fbm(px * 2.2, py * 2.2, pz * 2.2, 7, s + 1);
            double sunk = (g.B - 1) * 0.16;
            double basin = Step(0.06 + sunk, -0.08 + sunk, Noise.Fbm(x * 1.4, y * 1.4, z * 1.4, 4, s + 2));
            double f1c = 4.5 * g.C, f2c = 12 * g.C, f3c = 31 * g.C;
            double n1 = Math.Min(0.9, 0.42 * g.A), n2 = Math.Min(0.9, 0.5 * g.A), n3 = Math.Min(0.9, 0.55 * g.A);
            double i1, i2, i3;
            double c1 = Noise.Craters(x, y, z, f1c, n1, s + 3, out i1);
            double c2 = Noise.Craters(x, y, z, f2c, n2, s + 4, out i2);
            double c3 = Noise.Craters(x, y, z, f3c, n3, s + 5, out i3);
            double height = 0.5 + ground * 0.30 - basin * 0.16 + c1 * 0.15 + c2 * 0.07 + c3 * 0.03;
            double grain = 1 + Noise.Fbm(x * 48, y * 48, z * 48, 3, s + 6) * 0.22;
            Colour col = Mix(p[0], p[1], basin);
            double rim = Math.Max(0, Math.Max(c1, 0) * 2.2 + Math.Max(c2, 0) * 1.8 + Math.Max(c3, 0) * 1.2);
            col = Marked(col, x, y, z, f1c, n1, s + 3, true, p[2], 1.0);
            col = Marked(col, x, y, z, f2c, n2, s + 4, true, p[2], 0.85);
            col = Marked(col, x, y, z, f3c, n3, s + 5, false, p[2], 0.6);
            col = Shade(col, grain);
            int biome = 0;
            if (basin > 0.5) biome = 1;
            if (i1 > 0.35 || i2 > 0.45) biome = 2;
            if (rim > 0.45) biome = 3;
            double shaded = Step(0.80, 0.92, Math.Abs(y) + ground * 0.06) * Step(0.35, 0.7, Math.Max(i1, i2));
            double ice = Math.Max(Cap(x, y, z, 0.962, s + 11), shaded);
            if (ice > 0) col = Mix(col, Shade(p[3], grain * Frosting(x, y, z, s)), ice * 0.9);
            if (ice > 0.5) biome = 4;
            return Point(height, col, biome);
        }

        // ---- Dunes: wind-combed sand seas, salt flats in the lowest ground, mesas and cracks ----
        // palette: sand, dark sand, mesa rock, salt
        static SurfacePoint Dunes(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.0, 0.28, s);
            double land = Noise.Fbm(px * 2.0, py * 2.0, pz * 2.0, 8, s + 1);
            double raised = (g.B - 1) * 0.12, sunk = (g.C - 1) * 0.12;
            double mesa = Step(0.10 - raised, 0.14 - raised, land);
            double flat = Step(-0.22 + sunk, -0.30 + sunk, land);
            double region = Noise.Fbm(x * 2.6, y * 2.6, z * 2.6, 4, s + 2);
            double wind = 2 * Math.PI * Noise.Unit(3, 3, 3, s);          // each world's wind its own way
            double wave = Math.Sin((px * Math.Cos(wind) + pz * Math.Sin(wind)) * 95 * g.A + Noise.Fbm(x * 8, y * 8, z * 8, 3, s + 3) * 16);
            double dunes = Step(0.0, 0.18, region) * (1 - mesa) * (1 - flat);
            double canyon = (1 - Step(0.015, 0.06, Math.Abs(Noise.Gradient(x * 5.5 + 3, y * 5.5, z * 5.5, s + 4))))
                          * Step(0.05, 0.2, Noise.Fbm(x * 2, y * 2, z * 2, 3, s + 5));
            double height = 0.46 + land * 0.28 + mesa * 0.14 + dunes * wave * 0.014 - canyon * 0.20 - flat * 0.04;
            double grain = 1 + Noise.Fbm(x * 52, y * 52, z * 52, 4, s + 8) * 0.24;
            Colour col = Mix(p[0], p[1], Step(-0.2, 0.25, Noise.Fbm(x * 3.7, y * 3.7, z * 3.7, 4, s + 6)));
            int biome = 0;
            if (dunes > 0.5) col = Mix(col, Mix(p[0], p[1], wave * 0.5 + 0.5), 0.6);
            if (mesa > 0.5) { col = Mix(p[2], Shade(p[2], 0.78), Noise.Ridged(x * 10, y * 10, z * 10, 3, s + 7)); biome = 3; }
            if (flat > 0.5) { col = Mix(col, p[3], flat); biome = 1; }
            if (canyon > 0.4) { col = Mix(col, Shade(p[1], 0.42), canyon); biome = 2; }
            col = Shade(col, grain);
            double cap = Cap(x, y, z, 0.945, s + 11);
            if (cap > 0) col = Mix(col, Shade(C(225, 232, 240), grain * Frosting(x, y, z, s)), cap);
            if (cap > 0.5) biome = 4;
            return Point(height, col, biome);
        }

        // ---- Frozen: an ice shell broken into drifting blocks, with cracks, domes and a few craters ----
        // palette: ice, deep ice, chaos stain, crack stain
        static SurfacePoint Frozen(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 1.8, 0.10, s);
            double ground = Noise.Fbm(px * 3, py * 3, pz * 3, 6, s + 1);
            double f1, f2, id;
            Noise.Cells(px * 4.2 * g.C, py * 4.2 * g.C, pz * 4.2 * g.C, s + 2, out f1, out f2, out id);
            double chaos = g.B > 0 ? Step(0.05 - (g.B - 1) * 0.18, 0.25 - (g.B - 1) * 0.18, Noise.Fbm(x * 1.8, y * 1.8, z * 1.8, 4, s + 3)) * Math.Min(1, g.B * 1.4) : 0;
            double edge = 1 - Step(0.02, 0.10, f2 - f1);
            double lineae = 0;
            for (int k = 0; k < (int)g.A; k++)
            {
                double nx = Noise.Unit(k, 0, 0, s + 9) * 2 - 1, ny = Noise.Unit(k, 1, 0, s + 9) * 2 - 1, nz = Noise.Unit(k, 2, 0, s + 9) * 2 - 1;
                double l = Math.Sqrt(nx * nx + ny * ny + nz * nz) + 1e-9;
                double d = Math.Abs(px * nx + py * ny + pz * nz) / l;
                double width = 0.007 + Noise.Unit(k, 3, 0, s + 9) * 0.012;
                if (d > width * 2.5) continue;
                double alive = Step(-0.2, 0.05, Noise.Fbm(x * 2.5, y * 2.5, z * 2.5, 3, s + 20 + k));
                lineae = Math.Max(lineae, (1 - Step(width * 0.3, width * 1.6, d)) * alive);
            }
            double inside;
            double crater = Noise.Craters(x, y, z, 6, 0.18, s + 4, out inside);
            double g1, g2, gid;
            Noise.Cells(x * 2.6 + 11, y * 2.6, z * 2.6, s + 5, out g1, out g2, out gid);
            double dome = gid < 0.22 ? Math.Pow(Clamp(1 - g1 / 0.5), 1.5) : 0;

            double height = 0.5 + ground * 0.18 + chaos * (id - 0.5) * 0.20 - chaos * edge * 0.10 - lineae * 0.10 + dome * 0.16 + crater * 0.10;
            double grain = 1 + Noise.Fbm(x * 55, y * 55, z * 55, 3, s + 6) * 0.14;
            Colour col = Mix(p[0], p[1], Step(-0.2, 0.2, ground));
            col = Mix(col, p[2], chaos * (0.45 + 0.4 * id));
            col = Mix(col, p[3], Math.Max(lineae * 0.9, chaos * edge * 0.8));
            col = Mix(col, Shade(p[0], 1.1), dome * 0.5);
            int biome = 0;
            if (chaos > 0.5) biome = 1;
            if (lineae > 0.35) biome = 2;
            if (dome > 0.35) biome = 3;
            if (inside > 0.35) { col = Mix(col, Shade(p[1], 0.9), inside * 0.6); biome = 4; }
            return Point(height, Shade(col, grain), biome);
        }

        // ---- Molten: a thin dark crust in plates, rivers of lava between them, lakes in the low ground ----
        // palette: crust, bright lava, deep lava, ash
        static SurfacePoint Molten(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 3.0, 0.22, s);
            double f1, f2, id;
            Noise.Cells(px * 3.6 * g.A, py * 3.6 * g.A, pz * 3.6 * g.A, s + 1, out f1, out f2, out id);
            double crack = 1 - Step(0.0, 0.10, f2 - f1);
            double filled = (g.B - 1) * 0.14;
            double lake = Step(-0.12 + filled, -0.28 + filled, Noise.Fbm(x * 1.7, y * 1.7, z * 1.7, 5, s + 2));
            double ridge = Noise.Ridged(px * 6, py * 6, pz * 6, 5, s + 3);
            double fallen = (g.C - 1) * 0.18;
            double ash = Step(0.05 - fallen, 0.30 - fallen, Noise.Fbm(x * 2.3 + 5, y * 2.3, z * 2.3, 4, s + 4)) * (1 - lake);

            double solid = 1 - lake;
            double height = 0.5 + (id - 0.5) * 0.16 * solid - crack * 0.08 * solid + ridge * 0.14 * solid - lake * 0.22;
            double grain = 1 + Noise.Fbm(x * 44, y * 44, z * 44, 4, s + 6) * 0.3;
            Colour col = Mix(p[0], Shade(p[0], 1.7), id);
            col = Mix(col, p[3], ash * 0.7);
            Colour glow = Mix(p[2], p[1], Step(0.4, 1.0, crack));
            col = Mix(col, glow, Step(0.15, 0.7, crack) * solid);
            Colour lava = Mix(p[1], p[2], Step(0.45, 0.8, Noise.Ridged(px * 10, py * 10, pz * 10, 4, s + 5)));
            col = Mix(Shade(col, grain), lava, lake);
            int biome = 0;
            if (ridge > 0.62 && lake < 0.5) biome = 4;
            if (ash > 0.5) biome = 3;
            if (crack > 0.25 && lake < 0.5) biome = 1;
            if (lake > 0.5) biome = 2;
            return Point(height, col, biome);
        }

        // ---- Carbon: soot-black plains, graphite ridges, frost gathered in craters, pools of tar ----
        // palette: soot, graphite, frost, tar
        static SurfacePoint Carbon(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.2, 0.15, s);
            double ground = Noise.Fbm(px * 2.4, py * 2.4, pz * 2.4, 7, s + 1);
            double ridge = Noise.Ridged(px * 5, py * 5, pz * 5, 6, s + 2);
            double mount = Math.Min(1, Step(0.15, 0.65, Noise.Fbm(x * 1.6, y * 1.6, z * 1.6, 4, s + 3) + (g.C - 1) * 0.3) * Math.Pow(ridge, 2) * g.C);
            double i1, i2;
            double c1 = Noise.Craters(x, y, z, 7, 0.3, s + 4, out i1);
            double c2 = Noise.Craters(x, y, z, 15, 0.4, s + 5, out i2);
            double pooled = (g.B - 1) * 0.14;
            double tar = Step(-0.18 + pooled, -0.30 + pooled, Noise.Fbm(x * 2.0 + 7, y * 2.0, z * 2.0, 4, s + 6));
            double height = 0.48 + ground * 0.22 + mount * 0.35 + c1 * 0.12 + c2 * 0.05 - tar * 0.10;
            double grain = 1 + Noise.Fbm(x * 50, y * 50, z * 50, 4, s + 7) * 0.26;
            Colour col = Mix(p[0], p[1], Clamp(mount * 1.4 + ground * 0.15));
            double patch = 0.18 + 0.95 * Step(-0.12, 0.22, Noise.Fbm(px * 34, py * 34, pz * 34, 4, s + 9));
            col = Mix(col, p[2], Clamp((i1 * 1.3 + i2 * 0.8) * g.A) * patch);
            col = Marked(col, x, y, z, 7, 0.3, s + 4, true, p[2], 0.7 * Math.Min(1.3, g.A));
            col = Mix(col, p[3], tar);
            col = Shade(col, grain);
            int biome = 0;
            if (mount > 0.25) biome = 1;
            if (i1 > 0.4 || i2 > 0.55) biome = 2;
            if (tar > 0.5) biome = 3;
            double rime = Cap(x, y, z, 0.95, s + 11) * (1 - tar);
            if (rime > 0) col = Mix(col, Shade(C(205, 220, 236), grain * Frosting(x, y, z, s)), rime);
            if (rime > 0.5) biome = 4;
            return Point(height, col, biome);
        }

        // ---- Rust: terraced mesas in red and ochre bands, deep canyons, pale dust in the basins ----
        // palette: rust, ochre, canyon shadow, dust
        static SurfacePoint Rust(int s, Colour[] p, Signature g, double x, double y, double z)
        {
            double px = x, py = y, pz = z;
            Warp(ref px, ref py, ref pz, 2.0, 0.2, s);
            double land = Noise.Fbm(px * 1.8, py * 1.8, pz * 1.8, 7, s + 1);
            double steps = Math.Max(3, Math.Round(7 * g.A));
            double t = Clamp(land * 0.5 + 0.5) * steps;
            double whole = Math.Floor(t), frac = t - whole;
            double terrace = (whole + Step(0.7, 0.95, frac)) / steps;
            double canyon = (1 - Step(0.02 * g.B, 0.08 * g.B, Math.Abs(Noise.Gradient(x * 4.2, y * 4.2, z * 4.2, s + 2) + Noise.Fbm(x * 9, y * 9, z * 9, 3, s + 3) * 0.08)))
                          * Step(-0.1, 0.3, Noise.Fbm(x * 1.3, y * 1.3, z * 1.3, 3, s + 4));
            double sunk = (g.C - 1) * 0.14;
            double basin = Step(-0.25 + sunk, -0.35 + sunk, land);
            double height = 0.15 + terrace * 0.6 - canyon * 0.22;
            double grain = 1 + Noise.Fbm(x * 46, y * 46, z * 46, 4, s + 5) * 0.28;
            double band = (whole % 3) / 2.0;
            Colour col = Mix(p[0], p[1], Clamp(band * 0.85 + Noise.Fbm(x * 6, y * 6, z * 6, 3, s + 6) * 0.3));
            col = Mix(col, p[3], basin * 0.8);
            col = Mix(col, p[2], canyon);
            col = Shade(col, grain);
            int biome = 0;
            if (whole >= steps * 0.57) biome = 2;
            if (basin > 0.5) biome = 3;
            if (canyon > 0.4) biome = 1;
            double frost = Cap(x, y, z, 0.945, s + 11);
            if (frost > 0) col = Mix(col, Shade(C(226, 234, 240), grain * Frosting(x, y, z, s)), frost * (1 - canyon * 0.6));
            if (frost > 0.5) biome = 4;
            return Point(height, col, biome);
        }

    }
}
