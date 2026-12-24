using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hlsl;
using PhoenixSky;

// What the star shader draws, measured by running its own text (ShaderRun). The checks in StarShaderTests only read that text: six mistakes
// put into it on purpose went by them.
public static class ShaderRunTests
{
    const double Radius = 1e9;
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized, North = new Vec3d(0, 1, 0), Look = new Vec3d(0.1, -0.05, 1).Normalized;

    class Star { public string Body; public Rgba Colour; public GlowStyle Style; public bool Faced; }

    // every star of the pack that the shader draws, and the magnetar, whose light it draws without a face
    static List<Star> Stars()
    {
        string file = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Configs", "Stars.cfg");
        List<Star> stars = new List<Star>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(file), "Stars.cfg").Nodes)
        {
            if (n.Name != "PHOENIX_STAR" || n.Value("corona") == null || n.Value("corona") == "hole") continue;
            string[] c = n.Value("colour").Split(',');
            GlowStyle s = GlowStyles.For(n.Value("corona"), n.Value("body"));
            if (s.Pull > 0) s.PulledTo = new Vec3d(0.8, 0.35, 0.45).Normalized;      // mostly aside, as one looks at them here
            stars.Add(new Star { Body = n.Value("body"), Style = s, Faced = s.Surface != SkySurface.None, Colour = new Rgba(Number(c[0]), Number(c[1]), Number(c[2]), 1f) });
        }
        Check.True(stars.Count >= 31, "found " + stars.Count + " stars");
        return stars;
    }

    static float Number(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

    static StarUniforms Numbers(Star star, Vec3d way, double away, double seconds)
    {
        StarUniforms u = new StarUniforms();
        Check.True(StarImpostor.Fill(u, way * (away * Radius), North, Pole, Radius, star.Style, star.Colour, seconds, star.Faced ? 1f : 0f, 1f), star.Body + " is drawn");
        return u;
    }

    public static void EveryPixelIsSoundFromAnywhere()
    {
        ShaderRun shader = ShaderRun.Now;
        Random random = new Random(11);
        foreach (Star star in Stars())
            for (int k = 0; k < 16; k++)
            {
                double more = random.NextDouble(), away = k % 4 == 0 ? 1.03 + 0.3 * more : k % 4 == 1 ? 1.3 + 4 * more : k % 4 == 2 ? 5 + 100 * more : 100 + 700 * more;
                Vec3d way = new Vec3d(random.NextDouble() - 0.5, random.NextDouble() - 0.5, random.NextDouble() - 0.5).Normalized;
                shader.Give(Numbers(star, way, away, random.NextDouble() * 1e5));
                for (int j = 0; j < 30; j++)
                {
                    double impact = j == 0 ? 0 : j == 1 ? 1 : j < 15 ? 0.93 + 0.2 * random.NextDouble() : random.NextDouble() * Math.Min(away * 0.98, star.Style.Reach * 1.2);
                    Fn.Pixel = Math.Pow(10, -1 - 4 * random.NextDouble());
                    F4 c = shader.At(away, impact, 2 * Math.PI * random.NextDouble());
                    Check.True(c.x >= 0 && c.y >= 0 && c.z >= 0 && c.x + c.y + c.z < 30 && c.w >= 0 && c.w <= 1 + 1e-9,
                               star.Body + " from " + away + " radii, " + impact + " from its middle: " + c.x + ", " + c.y + ", " + c.z + ", " + c.w);
                }
            }
    }

    // One pattern goes over into the next where it is, as SkyNoise.Ball has it: each is whole at its time, nothing jumps there, not even
    // where the patterns begin again, and halfway it is no fainter.
    public static void ItsPatternsMeltIntoEachOther()
    {
        ShaderRun shader = ShaderRun.Now;
        Random random = new Random(5);
        double whole = 0, halfway = 0;
        foreach (int n in new[] { 1, 2, 7, 62, 63, 64, 65, 127, 128, 640 })
            for (int i = 0; i < 300; i++)
            {
                F3 p = new F3(20 * random.NextDouble(), 20 * random.NextDouble(), 20 * random.NextDouble());
                double at = shader.Melting(p, n), half = shader.Melting(p, n + 0.5);
                Check.Near(at, shader.Noise(p + new F3(0, 17.3 * (n % 64), 0)), 1e-6);
                Check.Near(shader.Melting(p, n - 1e-6), at, 1e-4);
                Check.Near(shader.Melting(p, n + 1e-6), at, 1e-4);
                whole += (at - 0.5) * (at - 0.5);
                halfway += (half - 0.5) * (half - 0.5);
            }
        Check.True(halfway > 0.85 * whole && halfway < 1.15 * whole, "halfway its patterns are " + Math.Sqrt(halfway / whole) + " times as strong");
    }

    // Outwards the corona trails behind the star's turning: at any place it shows what stands at the edge "lag" turns further on, by as much
    // of it as that place is on its way to the rim. (Which way that is, AStarsWindAndCoronaTrailBehindItsTurning in FlowTests looks after.)
    public static void ItsCoronaLagsAsFarAsItIsTold()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 0.002;
        int spirals = 0;
        foreach (Star star in Stars())
        {
            if (star.Style.Twist == 0) continue;
            spirals++;
            const int Places = 300;
            double away = 3 * star.Style.Reach, without = 0;
            StarUniforms u = Numbers(star, Pole * -1, away, 100);
            // a round edge, and neither the gas that streams off it nor the red hairs on it: those are no part of the corona
            u.Face[2] = u.Spun[0] = u.Pull[3] = u.Veil[1] = u.Skins[3] = 0;
            double lag = u.Motion[2];
            Check.Near(Math.Abs(lag), Math.Abs(star.Style.Twist), 1e-6);
            Random random = new Random(7);
            double[] share = new double[Places], angle = new double[Places];
            F4[] seen = new F4[Places];
            shader.Give(u);
            for (int i = 0; i < Places; i++)
            {
                share[i] = 0.05 + 0.6 * random.NextDouble();
                angle[i] = 2 * Math.PI * random.NextDouble();
                seen[i] = shader.At(away, 1 + share[i] * (star.Style.Reach - 1), angle[i]);
            }
            u.Motion[2] = 0;
            shader.Give(u);
            for (int i = 0; i < Places; i++)
            {
                double impact = 1 + share[i] * (star.Style.Reach - 1);
                F4 c = shader.At(away, impact, angle[i] + 2 * Math.PI * lag * share[i]), here = shader.At(away, impact, angle[i]);
                // (the shader takes 6.2831 for a whole turn)
                Check.True(Math.Abs(c.x - seen[i].x) + Math.Abs(c.y - seen[i].y) + Math.Abs(c.z - seen[i].z) < 5e-4,
                           star.Body + " " + share[i] + " of the way out does not lag by " + lag + " turns: " + ShaderRun.Light(seen[i]) + " and " + ShaderRun.Light(c));
                without += Math.Abs(ShaderRun.Light(here) - ShaderRun.Light(seen[i])) / Places;
            }
            Check.True(without > 0.01, star.Body + "'s corona is so even that this shows nothing: " + without);
        }
        Check.True(spirals >= 3, "found " + spirals + " stars whose corona is wound up");
    }

    // How bright it is outwards over the edge of a star, in hundredths of white, a stretch of the edge at a time. A thin line is brighter there
    // than what lies a little way to both sides of it. A dark ring is darker than the edge inside it and than the brightest light outside.
    // (The first try at coronas that go with their star had lines of 6 to 12 round the yellow, orange and ember ones, and what was there
    // before it rings of 5 to 10. A red star's own edge darkens by 3.)
    public static void NeitherAPaleLineNorADarkRingLiesRoundAStar()
    {
        const double Away = 8, From = 0.94, Step = 0.004;
        const int Stretches = 12, Across = 8, Rows = 60, Edge = 15, Beside = 7;
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 0.0036;                                      // a star some 550 pixels across
        foreach (Star star in Stars())
        {
            if (!star.Faced) continue;
            StarUniforms u = Numbers(star, Look, Away, 100);
            shader.Give(u);
            double line = 0, ring = 0;
            for (int g = 0; g < Stretches; g++)
            {
                double[] light = new double[Rows];
                for (int i = 0; i < Rows; i++)
                    for (int j = 0; j < Across; j++)
                    {
                        double angle = 2 * Math.PI * (g + (j + 0.5) / Across) / Stretches;
                        light[i] += 100 * ShaderRun.Light(shader.At(Away, From + OutOfRound(star, u, Away, angle) + i * Step, angle)) / Across;
                    }
                double most = 0, dip = 0, outside = 0;
                for (int i = Beside; i < Edge + 12; i++) most = Math.Max(most, light[i] - Math.Max(light[i - Beside], light[i + Beside]));
                for (int i = Rows - 1; i > Edge; i--)
                {
                    if (i <= Edge + 17) dip = Math.Max(dip, Math.Min(light[Edge - 4], outside) - light[i]);
                    outside = Math.Max(outside, light[i]);
                }
                line += most / Stretches;
                ring += dip / Stretches;
            }
            Check.True(line < 5.7, star.Body + " has a pale line round it, " + line.ToString("F1") + " hundredths of white");
            Check.True(ring < 3.8, star.Body + " has a dark ring round it, " + ring.ToString("F1") + " hundredths of white");
        }
    }

    // How much farther out than a ball's the edge of a star that has a shape of its own (StarBuild) lies on this side, in radii
    static double OutOfRound(Star star, StarUniforms u, double away, double angle)
    {
        if (StarBuild.Of(star.Body) == null) return 0;
        Vec3d aside = u.Right * Math.Cos(angle) + u.Up * Math.Sin(angle);
        return StarImpostor.Edge(star.Style, Look * (away * Radius), Radius, Pole, Look * away + aside) - 1;
    }

    // Where its rays were brightest they burnt out into flat white blobs. (The two Wolf-Rayet stars' own bright skin reaches out that far.)
    public static void ItsCoronaDoesNotBurnOut()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 0.0036;
        foreach (Star star in Stars())
        {
            int white = 0, all = 0;
            foreach (double seconds in new[] { 60.0, 7000 })
            {
                StarUniforms u = Numbers(star, Look, 8, seconds);
                shader.Give(u);
                for (int i = 0; i < 12; i++)
                    for (int j = 0; j < 120; j++, all++)
                    {
                        double angle = 2 * Math.PI * (j + 0.5 * (i % 2)) / 120;
                        F4 c = shader.At(8, 1.07 + OutOfRound(star, u, 8, angle) + 0.43 * i / 11, angle);
                        if (Math.Min(c.x, Math.Min(c.y, c.z)) >= 0.995) white++;
                    }
            }
            Check.True(white <= (star.Style.Veil > 0 ? 0.02 : 0.0005) * all, star.Body + "'s corona is burnt out at " + white + " places of " + all);
        }
    }

    // ---- a star in its two turns (StarOrder): first the light round it, then its face; the gas behind it is painted in between ----

    // "top" painted over "under", as the shader's blending does it
    static F4 Over(F4 top, F4 under)
    {
        double left = 1 - top.w;
        return new F4(top.x + left * under.x, top.y + left * under.y, top.z + left * under.z, 1 - left * (1 - under.w));
    }

    static readonly double[] Impacts = { 0, 0.5, 0.9, 0.96, 0.99, 1, 1.004, 1.01, 1.02, 1.035, 1.05, 1.06, 1.07, 1.09, 1.12, 1.16, 1.2, 1.24, 1.28, 1.4, 2, 3 };

    // Where there is nothing behind it the two together are the star as it was painted at once, whatever it stands in front of.
    public static void TheTwoTurnsMakeTheWholeStar()
    {
        ShaderRun shader = ShaderRun.Now;
        Random random = new Random(3);
        Fn.Pixel = 1e-3;
        foreach (Star star in Stars())
            foreach (double away in new[] { 1.4, 3.0, 25 })
            {
                shader.Give(Numbers(star, Look, away, 40 + 17 * away));
                foreach (double impact in Impacts)
                {
                    if (impact > 0.98 * away) continue;
                    double angle = 2 * Math.PI * random.NextDouble();
                    F4 sky = new F4(random.NextDouble(), random.NextDouble(), random.NextDouble(), 1);
                    shader.Part = 0;
                    F4 whole = Over(shader.At(away, impact, angle), sky);
                    shader.Part = 1;
                    F4 lit = Over(shader.At(away, impact, angle), sky);
                    shader.Part = 2;
                    F4 both = Over(shader.At(away, impact, angle), lit);
                    string where = star.Body + " from " + away + " radii, " + impact + " from its middle";
                    Check.True(Math.Abs(both.x - whole.x) < 1e-9 && Math.Abs(both.y - whole.y) < 1e-9 && Math.Abs(both.z - whole.z) < 1e-9,
                               where + ": " + both.x + ", " + both.y + ", " + both.z + " in two turns, " + whole.x + ", " + whole.y + ", " + whole.z + " at once");
                }
            }
    }

    // Its light may be painted in two goes, with other things in between: over all that is under both they make the same light as one.
    public static void TwoGoesMakeTheSameLight()
    {
        ShaderRun shader = ShaderRun.Now;
        Random random = new Random(4);
        Fn.Pixel = 1e-3;
        foreach (Star star in Stars())
            foreach (float later in new[] { 0.1f, 0.5f, 0.93f })
            {
                shader.Give(Numbers(star, Look, 5, 77));
                foreach (double impact in Impacts)
                {
                    double angle = 2 * Math.PI * random.NextDouble();
                    F4 sky = new F4(random.NextDouble(), random.NextDouble(), random.NextDouble(), 1);
                    shader.Part = 1;
                    shader.Go(new LightGoes { Later = 1 }, true);
                    F4 once = Over(shader.At(5, impact, angle), sky);
                    shader.Go(new LightGoes { Later = later }, false);
                    F4 first = shader.At(5, impact, angle), twice = Over(first, sky);
                    shader.Go(new LightGoes { Later = later }, true);
                    F4 last = shader.At(5, impact, angle);
                    twice = Over(last, twice);
                    string where = star.Body + ", " + impact + " from its middle, " + later + " of its light later";
                    Check.True(Math.Abs(twice.x - once.x) < 1e-6 && Math.Abs(twice.y - once.y) < 1e-6 && Math.Abs(twice.z - once.z) < 1e-6,
                               where + ": " + twice.x + ", " + twice.y + ", " + twice.z + " in two goes, " + once.x + ", " + once.y + ", " + once.z + " in one");
                    // and what lies between the two is dimmed by the last one only, by as much less as there is less in it
                    double whole = 1 - (1 - first.w) * (1 - last.w);
                    Check.True(Math.Abs(last.w - later * whole) < 1e-6, where + ": it dims what is between by " + last.w + ", all of it would by " + whole);
                }
            }
    }

    // two stars and a piece of gas, as they are painted one after another (StarShaderPool.End, SkyLayer.End)
    static F4 Painted(StarUniforms[] u, Vec3d[] centre, double[] radius, Vec3d gas, F4 shines)
    {
        ShaderRun shader = ShaderRun.Now;
        double[] away = { u[0].Depth, u[1].Depth };
        int[] place = new int[2];
        LightGoes[] goes = new LightGoes[2];
        StarImpostor.Order(away, 2, StarOrder.Places, place);
        StarImpostor.Goes(away, radius, new[] { true, true }, 2, place, goes);
        StarOrder order = new StarOrder();
        for (int i = 0; i < 2; i++) order.Add(centre[i], radius[i], place[i]);
        order.Sort(new List<Vec3d> { gas, gas, gas }, new List<int> { 0, 1, 2 });
        F4 c = new F4(0, 0, 0, 1);
        for (int turn = StarOrder.First; turn <= StarOrder.Front; turn++)
        {
            for (int i = 0; i < 2; i++)
            {
                double ahead = Vec3d.Dot(gas, u[i].Toward), right = Vec3d.Dot(gas, u[i].Right) / ahead, up = Vec3d.Dot(gas, u[i].Up) / ahead;
                double widest = Math.Max(Math.Abs(right), Math.Abs(up));
                if (!(ahead > 0) || widest > u[i].Tan) continue;            // beside its square
                shader.Give(u[i]);
                shader.Part = 1;
                shader.Go(goes[i], false);
                if (goes[i].First == turn) c = Over(shader.Aside(right, up), c);
                shader.Go(goes[i], true);
                if (goes[i].Last == turn) c = Over(shader.Aside(right, up), c);
                shader.Part = 2;
                if (StarOrder.Face(place[i]) == turn && widest <= StarImpostor.FaceTan(u[i])) c = Over(shader.Aside(right, up), c);
            }
            for (int part = 0; part <= StarOrder.Places; part++)
            {
                if ((part < StarOrder.Places ? StarOrder.Behind(part) : StarOrder.Front) != turn || order.Parts[part].Count == 0) continue;
                int v = order.Parts[part][0];
                c = c + shines * (v < 3 ? 1.0 : order.CopyShare[v - 3]);
            }
        }
        return c;
    }

    // Now one of a close pair is the nearer, now the other: twice in every round, and whenever one looks at it from another side. The light of the
    // nearer one lay over the gas behind the other, and as they changed places a third of that gas's brightness came or went from one picture to the next.
    public static void NothingJumpsWhenTwoStarsChangePlaces()
    {
        List<Star> all = Stars();
        Star[] pair = { all.Find(s => s.Body == "PHA_E1"), all.Find(s => s.Body == "PHA_E1b") };
        double[] radius = { 1.39e9, 1.25e9 };
        Fn.Pixel = 1e-3;
        double most = 0;
        foreach (double away in new[] { 5.0, 9, 30 })
        {
            StarUniforms[] before = new StarUniforms[2], after = new StarUniforms[2];
            Vec3d[] was = new Vec3d[2], now = new Vec3d[2];
            for (int i = 0; i < 2; i++)
            {
                // as far off as each other (their fronts), and 4.5 million km apart; then the one a hundred km nearer, then the other
                double far = away * 1.39e9 + 1.02 * (radius[i] - radius[0]), aside = (i == 0 ? -1 : 1) * 2.25e9;
                Vec3d way = new Vec3d(aside, 0.1 * aside, Math.Sqrt(far * far - 1.01 * aside * aside)) * (1 / far);
                was[i] = way * (far + (i == 0 ? 0 : 1e5));
                now[i] = way * (far - (i == 0 ? 0 : 1e5));
                before[i] = new StarUniforms();
                after[i] = new StarUniforms();
                Check.True(StarImpostor.Fill(before[i], was[i], North, Pole, radius[i], pair[i].Style, pair[i].Colour, 40, 1f, 1f)
                           && StarImpostor.Fill(after[i], now[i], North, Pole, radius[i], pair[i].Style, pair[i].Colour, 40, 1f, 1f), "both are drawn");
            }
            Check.True(before[0].Depth < before[1].Depth && after[0].Depth > after[1].Depth, "they change places");
            for (int i = 0; i < 2; i++)
                for (double angle = 0; angle < 6.28; angle += 0.21)
                    foreach (double impact in new[] { 0.6, 1.03, 1.1, 1.3, 1.6, 2.2 })
                    {
                        // gas a radius behind the plane of the star's edge
                        double sine = impact * radius[i] / was[i].Length, side = sine / Math.Sqrt(1 - sine * sine);
                        Vec3d sight = (before[i].Toward + (before[i].Right * Math.Cos(angle) + before[i].Up * Math.Sin(angle)) * side).Normalized;
                        Vec3d gas = sight * (was[i].Length + radius[i]);
                        F4 lit = new F4(0.45, 0.4, 0.6, 0), a = Painted(before, was, radius, gas, lit), b = Painted(after, now, radius, gas, lit);
                        double jump = Math.Max(Math.Abs(a.x - b.x), Math.Max(Math.Abs(a.y - b.y), Math.Abs(a.z - b.z)));
                        Check.True(jump < 0.02, "from " + away + " radii, gas behind " + pair[i].Body + " " + impact + " from its middle, " + angle + " round, jumps by " + jump);
                        most = Math.Max(most, jump);
                    }
        }
    }

    // The game's ball ends at one radius. From there on only the painted face can hide what is behind it, and it does, all the way to
    // its own edge: with the gas painted over the face that was cut off at the ball, inside the edge.
    public static void ItsFaceHidesTheGasBehindItToItsEdge()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 1e-3;
        int farther = 0;
        foreach (Star star in Stars())
        {
            if (!star.Faced) continue;
            double widest = 0;
            foreach (double away in new[] { 1.6, 4.0, 60 })
            {
                shader.Give(Numbers(star, Look, away, 31));
                for (double angle = 0.1; angle < 6.2; angle += 0.6)
                {
                    shader.Part = 2;
                    double was = 0;
                    foreach (double impact in Impacts)
                    {
                        F4 face = shader.At(away, impact, angle);
                        double shines = 1 - face.w;         // so much of the gas behind it is still seen
                        string where = star.Body + " from " + away + " radii, " + impact + " from its middle";
                        Check.True(impact > 1 || shines < 1e-4, where + ": " + shines + " of what is behind it shines through");
                        Check.True(shines > was - 0.25, where + ": it hides less nearer to its middle");       // (a wind is uneven)
                        if (shines < 0.1) widest = Math.Max(widest, impact);
                        was = shines;
                    }
                }
            }
            if (widest > 1.015) farther++;
        }
        Check.True(farther >= 10, "only " + farther + " faces reach out over the ball");
    }

    // What is worked out for a face, and again for its depth, is worked out on a square of its own: the light's fills the view from far off. None of the
    // face may lie outside it.
    public static void ItsFaceFitsOnItsOwnSquare()
    {
        ShaderRun shader = ShaderRun.Now;
        foreach (Star star in Stars())
        {
            if (!star.Faced) continue;
            foreach (double away in new[] { 1.05, 1.3, 2, 5.0, 60, 900 })
                foreach (double seconds in new[] { 12.0, 700 })
                {
                    StarUniforms u = Numbers(star, Look, away, seconds);
                    double tan = StarImpostor.FaceTan(u);
                    Check.True(tan <= u.Tan && tan > 0, star.Body + ": " + tan + " of " + u.Tan);
                    if (away == 5) Check.True(tan < 0.5 * u.Tan, star.Body + ": from 5 radii its face's square is " + tan + " of " + u.Tan);
                    if (tan == u.Tan) continue;
                    shader.Give(u);
                    shader.Part = 2;
                    for (double angle = 0; angle < 6.28; angle += 0.05)
                        foreach (double farther in new[] { 1.0, 1.02, 1.2 })
                        {
                            double side = Math.Min(u.Tan, tan * farther), far = Math.Sqrt(1 + side * side), impact = away * side / far;
                            foreach (double pixel in new[] { 0.001, 0.004 })        // a screen's, and one of the coarse pictures for the lenses
                            {
                                Fn.Pixel = 1.4142 * pixel * away / (far * far * far);
                                Check.True(shader.At(away, impact, angle).w <= 0 && !shader.Deep(away, impact, angle),
                                           star.Body + " from " + away + " radii: some of its face lies " + impact + " radii out, past its square");
                            }
                        }
                }
        }
    }

    // The streaks of a star or a black hole are laid over the whole picture, so whether they show is worked out (PhoenixSky.Visible). One
    // that stands behind another star goes out where the painted face ends, not where the ball under it does.
    public static void WhatShinesBehindAStarGoesOutAtTheEdgeOfItsFace()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 1e-3;
        double farthest = 1;
        foreach (Star star in Stars())
        {
            if (!star.Faced) continue;
            foreach (double away in new[] { 1.06, 1.15, 1.6, 4.0, 60 })
            {
                StarUniforms u = Numbers(star, Look, away, 53);
                shader.Give(u);
                shader.Part = 2;
                double side = 1 / Math.Sqrt(away * away - 1);       // where a line of sight that touches the ball goes, seen from here
                for (double angle = 0.1; angle < 6.2; angle += 0.4)
                {
                    double inside = 0.9, outside = Math.Min(1.5, 0.99 * away);
                    for (int i = 0; i < 24; i++)
                    {
                        double half = (inside + outside) / 2;
                        if (shader.At(away, half, angle).w > 0.5) inside = half; else outside = half;
                    }
                    Vec3d past = u.Toward + (u.Right * Math.Cos(angle) + u.Up * Math.Sin(angle)) * side;
                    double edge = StarImpostor.Edge(star.Style, Look * (away * Radius), Radius, Pole, past);
                    Check.True(Math.Abs(edge - inside) < (star.Style.Veil > 0 ? 0.06 : 0.03),
                               star.Body + " from " + away + " radii, " + angle + " round: its face ends at " + inside + ", worked out as " + edge);
                    farthest = Math.Max(farthest, edge);
                }
            }
        }
        Check.True(farthest > 1.1, "the farthest any reaches is " + farthest);
    }

    // Others go by the depth: a black hole's disk, lenses, the air of the worlds behind it. The face leaves its own where it hides
    // (all but) all, and nothing where it thins away. The light round it leaves none.
    public static void ItLeavesItsDepthWhereItsFaceHides()
    {
        ShaderRun shader = ShaderRun.Now;
        Fn.Pixel = 1e-3;
        int deep = 0, open = 0;
        foreach (Star star in Stars())
            foreach (double away in new[] { 1.6, 4.0, 60 })
            {
                shader.Give(Numbers(star, Look, away, 77));
                for (double angle = 0.2; angle < 6.2; angle += 0.9)
                    foreach (double impact in Impacts)
                    {
                        shader.Part = 2;
                        double hides = shader.At(away, impact, angle).w;
                        bool leaves = shader.Deep(away, impact, angle);
                        if (Math.Abs(hides - 0.9) > 1e-6)
                            Check.True(leaves == hides > 0.9, star.Body + " from " + away + " radii, " + impact + " from its middle: it hides " + hides + (leaves ? " and leaves" : " but leaves no") + " depth");
                        if (leaves && impact > 1) deep++;
                        if (!leaves) open++;
                    }
            }
        Check.True(deep > 100 && open > 1000, deep + " points of the rim, " + open + " beyond");
    }
}
