using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using PhoenixSky;

// The star shader itself only runs in Unity. What it is given, and the files it comes from, can be checked here.
public static class StarShaderTests
{
    const double Radius = 1e9;
    static readonly Rgba Gold = new Rgba(1f, 0.9f, 0.7f, 1f);
    static readonly Vec3d Pole = new Vec3d(0.25, 1, -0.3).Normalized, North = new Vec3d(0, 1, 0);
    static readonly string[] Faced = { "hot", "blue", "white", "yellow", "wolf", "variable", "orange", "ember", "red", "carbon", "supergiant", "dwarf" };

    static Vec3d At(double radiiAway) { return new Vec3d(0.1, -0.05, 1).Normalized * (radiiAway * Radius); }

    static StarUniforms Fill(string kind, double away, double seconds)
    {
        StarUniforms u = new StarUniforms();
        bool ok = StarImpostor.Fill(u, At(away), North, Pole, Radius, GlowStyles.For(kind, "PHA_" + kind), Gold, seconds, 1f, 1f);
        Check.True(ok, kind + " from " + away + " radii is drawn");
        return u;
    }

    public static void TheSquareCoversTheWholeCoronaAndStandsInFrontOfTheStar()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 1.05, 1.5, 3, 20, 400, 700 })
            {
                StarUniforms u = Fill(kind, away, 3);
                double reach = StarImpostor.Reach(GlowStyles.For(kind, "PHA_" + kind));
                if (reach < away * 0.9)
                    Check.True(u.Tan >= Math.Tan(Math.Asin(reach / away)) - 1e-9, kind + " from " + away + ": the square cuts the corona off");
                else Check.True(u.Tan >= 3, kind + " from inside its corona fills the view");
                Check.Near(u.Colour[3], u.Tan, 1e-4);        // the shader fades to the square's edge by this
                Check.True(u.Depth > 0 && u.Depth < (away - 1) * Radius, kind + " from " + away + " stands at " + u.Depth / Radius);
                foreach (double tan in new[] { u.Tan, StarImpostor.FaceTan(u) })
                    for (int i = 0; i < 4; i++)
                        Check.Near(StarImpostor.Corner(u, i, tan).Length, StarImpostor.Corner(u, 0, tan).Length, Radius * 1e-6);
                Check.Near(Vec3d.Dot(u.Right, u.Up), 0, 1e-9);
                Check.Near(Vec3d.Dot(u.Right, u.Toward), 0, 1e-9);
                Check.Near(Vec3d.Dot(u.Up, u.Toward), 0, 1e-9);
            }
    }

    public static void NoSquareWhereThereIsNoFaceOrNothingToSee()
    {
        StarUniforms u = new StarUniforms();
        foreach (string kind in new[] { "magnetar", "hole" })
            Check.True(!StarImpostor.Fill(u, At(5), North, Pole, Radius, GlowStyles.For(kind, "PHA_X"), Gold, 1, 1f, 1f), kind + " has no face");
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        Check.True(!StarImpostor.Fill(u, At(0.9), North, Pole, Radius, s, Gold, 1, 1f, 1f), "from inside the star");
        Check.True(!StarImpostor.Fill(u, At(5), North, Pole, Radius, s, Gold, 1, 0f, 0f), "with nothing to show");
        Check.True(!StarImpostor.Fill(u, At(5), North, Pole, 0, s, Gold, 1, 1f, 1f), "with no size");
    }

    public static void EveryNumberIsSoundFromAnywhereAtAnyTime()
    {
        foreach (string kind in Faced)
            foreach (double away in new[] { 1.021, 2, 50, 800, 1e6 })
                foreach (double seconds in new[] { 0.0, 12.5, 99999.0, 1e7 })
                {
                    StarUniforms u = Fill(kind, away, seconds);
                    foreach (float[] v in new[] { u.Colour, u.Tint, u.Shape, u.Face, u.Corona, u.Motion, u.Skins, u.East, u.Pole, u.Front, u.Grain, u.Marks, u.Veil, u.Spun })
                        foreach (float f in v) Check.True(!float.IsNaN(f) && !float.IsInfinity(f), kind + " has an unsound number");
                    Check.True(u.SpotCount >= 0 && u.SpotCount <= StarUniforms.MostSpots, kind + " spots " + u.SpotCount);
                    for (int i = 0; i < u.SpotCount; i++)
                    {
                        float[] p = u.Spot[i];
                        Check.Near(Math.Sqrt(p[0] * p[0] + p[1] * p[1] + p[2] * p[2]), 1, 1e-4);
                        Check.True(p[3] > 0, kind + " spot " + i + " has no size");
                    }
                    Check.True(u.Shape[1] >= 0 && u.Shape[1] <= 36000 && u.Shape[2] >= 0 && u.Shape[2] < 6.2832f, "time and turn stay small");
                    // the star's axes are still square to each other after being turned into the square's directions
                    Check.Near(u.East[0] * u.Pole[0] + u.East[1] * u.Pole[1] + u.East[2] * u.Pole[2], 0, 1e-5);
                    Check.Near(u.East[0] * u.Front[0] + u.East[1] * u.Front[1] + u.East[2] * u.Front[2], 0, 1e-5);
                    Check.Near(u.Pole[0] * u.Front[0] + u.Pole[1] * u.Front[1] + u.Pole[2] * u.Front[2], 0, 1e-5);
                }
    }

    // the arches of gas are drawn as geometry over the shader's face: their feet must be on its spots
    public static void TheSpotsAreWhereTheArchesStand()
    {
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        StarUniforms u = new StarUniforms();
        StarImpostor.Fill(u, At(4), North, Pole, Radius, s, Gold, 777, 1f, 1f);
        Vec3d east, front;
        SkySurface.Frame(Pole, out east, out front);
        double latitude, longitude, size;
        SkySurface.SpotPlace(s, 0, 777, out latitude, out longitude, out size);
        Vec3d want = SkySurface.Direction(Pole, east, front, latitude, longitude);
        Vec3d got = east * u.Spot[0][0] + Pole * u.Spot[0][1] + front * u.Spot[0][2];
        Check.True((want - got).Length < 1e-4, "the first spot is " + (want - got).Length + " from the arches' one");
        Check.Near(u.Spot[0][3], size, 1e-5);
        Check.True(u.SpotCount == Math.Min(StarUniforms.MostSpots, SkySurface.SpotGroups(s) * 3), "a large spot and two small ones in each group");
    }

    static string Source(params string[] path)
    {
        return File.ReadAllText(Path.Combine(TestPaths.Root, Path.Combine(path)));
    }

    // what makes each star's face its own reaches the shader
    public static void FillHandsOverTheTraits()
    {
        foreach (string kind in Faced)
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind + "7");
            StarUniforms u = new StarUniforms();
            Check.True(StarImpostor.Fill(u, At(5), North, Pole, Radius, s, Gold, 321, 1f, 1f), kind);
            Check.Near(u.Grain[0], s.Grain, 1e-6);
            Check.Near(u.Grain[1], s.Lanes, 1e-6);
            Check.Near(u.Grain[2], s.Blotch, 1e-6);
            Check.Near(u.Grain[3], s.Stretch, 1e-6);
            Check.Near(u.Marks[0], Math.Sin(s.Belt), 1e-6);
            Check.Near(u.Marks[1], s.BeltLight, 1e-6);
            Check.Near(u.Marks[2], s.Cap, 1e-6);
            Check.Near(u.Marks[3], s.Patchy, 1e-6);
            Check.Near(u.Shear, s.SurfaceTurn * s.Shear, 1e-9);
            Check.Near(u.Veil[0], s.VeilReach, 1e-6);
            Check.Near(u.Veil[1], s.Veil, 1e-6);
            Check.Near(u.Veil[2], s.VeilGrain, 1e-6);
            Check.Near(u.Veil[3], s.VeilSpeed, 1e-6);
            Check.Near(u.Spun[0], s.Flat, 1e-6);
            Check.Near(u.Spun[1], s.Poles, 1e-6);
            Check.Near(u.Spun[2], s.Waves, 1e-6);
            Check.Near(u.Tint[0], s.TintR * s.CoolR, 1e-6);
            Check.Near(u.Tint[1], s.TintG * s.CoolG, 1e-6);
            Check.Near(u.Tint[2], s.TintB * s.CoolB, 1e-6);
        }
    }

    // The shader tells a white-hot star from a cooler one by its heat alone (warmth() in it): one on the wrong side of the
    // line gets the other's lanes, rim and glow.
    public static void EveryStarIsOnItsOwnSideOfWhiteHot()
    {
        List<string> blazing = new List<string> { "hot", "blue", "white", "wolf", "variable", "dwarf" };
        Match line = Regex.Match(Source("unity", "Assets", "Shaders", "PhoenixStar.shader"), @"float warmth\(\) \{ return saturate\(\(([0-9.]+) - _Face\.y\) \* ([0-9.]+)\)");
        Check.True(line.Success, "warmth() is written another way now");
        double from = double.Parse(line.Groups[1].Value, CultureInfo.InvariantCulture), steep = double.Parse(line.Groups[2].Value, CultureInfo.InvariantCulture);
        foreach (string kind in Faced)
        {
            double warm = (from - GlowStyles.For(kind, "PHA_" + kind).Heat) * steep;
            Check.True(blazing.Contains(kind) ? warm < 1e-6 : warm > 1 - 1e-6, kind + " is " + warm + " warm");
        }
    }

    // a corona hides what is behind it as much as it shines, so it has to be drawn after the stars behind it
    public static void AStarIsDrawnAfterTheOnesBehindIt()
    {
        int[] slot = new int[6];
        StarImpostor.Order(new[] { 5e9 }, 1, 3, slot);
        Check.True(slot[0] == 0, "one alone stays in the first place, not " + slot[0]);
        StarImpostor.Order(new[] { 4e9, 7e9 }, 2, 3, slot);
        Check.True(slot[0] == 1 && slot[1] == 0, "near, far: " + slot[0] + ", " + slot[1]);
        StarImpostor.Order(new[] { 7e9, 4e9 }, 2, 3, slot);
        Check.True(slot[0] == 0 && slot[1] == 1, "far, near: " + slot[0] + ", " + slot[1]);
        StarImpostor.Order(new[] { 5e9, 5e9 }, 2, 3, slot);
        Check.True(slot[0] + slot[1] == 1, "two equally far: " + slot[0] + ", " + slot[1]);
        // more than there are places for: the nearest still come last, in their order
        StarImpostor.Order(new[] { 3e9, 9e9, 1e9, 8e9, 2e9, 7e9 }, 6, 3, slot);
        int[] want = { 0, 0, 2, 0, 1, 0 };
        for (int i = 0; i < want.Length; i++) Check.True(slot[i] == want[i], "six stars, " + i + " in place " + slot[i]);
    }

    // The light of a nearer star lies over the one behind it. But of two that stand about as far off as each other it goes under the other's
    // gas and face, and moves over them bit by bit as the one comes nearer: they change places all the time.
    public static void ALightMovesOverTheStarBehindItBitByBit()
    {
        int[] place = new int[4];
        LightGoes[] goes = new LightGoes[4];
        double was = -1;
        bool two = false, under = false;
        for (double nearer = 0; nearer < 2; nearer += 0.02)         // in sums of both radii
        {
            double[] away = { 5e9, 5e9 - nearer * 2.6e9 };
            StarImpostor.Order(away, 2, StarOrder.Places, place);
            StarImpostor.Goes(away, new[] { 1.4e9, 1.2e9 }, new[] { true, true }, 2, place, goes);
            Check.True(goes[0].First == 0 && goes[0].Later == 1 && goes[0].Last == StarOrder.Light(0), "the farther one's light is painted in one go, first of all");
            double over;
            if (goes[1].First != 0)
            {
                over = goes[1].Later;
                two = true;
                Check.True(goes[1].First == StarOrder.Light(0) && goes[1].Last == StarOrder.Light(1) && over > 0 && over < 1,
                           nearer + " nearer: in two goes, " + goes[1].First + " and " + goes[1].Last + ", " + over + " of it later");
            }
            else
            {
                Check.True(goes[1].Later == 1, nearer + " nearer: all of it in one go");
                over = goes[1].Last == StarOrder.Light(1) ? 1 : 0;
                under |= over == 0;
                Check.True(over == 1 || goes[1].Last == StarOrder.Light(0), nearer + " nearer: in the go " + goes[1].Last);
            }
            Check.True(over >= was && (was < 0 || over - was < 0.08), nearer + " nearer: " + over + " of it lies over the other star, " + was + " just before");
            was = over;
        }
        Check.True(under && two && was == 1, "it goes from under the other star to over it");

        // where there is nothing it could make jump it is painted in one go: a star alone, one without a face behind it or itself without one
        foreach (bool[] faced in new[] { new[] { true, false }, new[] { false, true } })
        {
            double[] away = { 5e9, 5e9 };
            StarImpostor.Order(away, 2, StarOrder.Places, place);
            StarImpostor.Goes(away, new[] { 1.4e9, 1.2e9 }, faced, 2, place, goes);
            for (int i = 0; i < 2; i++) Check.True(goes[i].First == 0 && goes[i].Last == StarOrder.Light(place[i]) && goes[i].Later == 1, "one of the two has no face");
        }
        // four: the farthest two share the first place, and the light of the next goes by the nearer of them
        double[] four = { 9.8e9, 5e9, 7.6e9, 5.4e9 };
        StarImpostor.Order(four, 4, StarOrder.Places, place);
        StarImpostor.Goes(four, new[] { 1e9, 1e9, 1e9, 1e9 }, new[] { true, true, true, true }, 4, place, goes);
        Check.True(goes[0].Last == StarOrder.Light(0) && goes[0].First == 0 && goes[2].Last == StarOrder.Light(0) && goes[2].First == 0, "the farthest two");
        Check.True(goes[3].First == StarOrder.Light(0) && goes[3].Last == StarOrder.Light(1), "the third, 2.2 nearer than the second: " + goes[3].First + ", " + goes[3].Last);
        Check.True(goes[1].First == 0 && goes[1].Last == StarOrder.Light(1), "the nearest, as far off as the third: " + goes[1].First + ", " + goes[1].Last);
    }

    // The numbers for a first go are those of the last one, kept while others are filled for the next star: none may be left behind.
    public static void TheNumbersOfAStarAreCopiedWhole()
    {
        Random random = new Random(8);
        StarUniforms from = new StarUniforms(), to = new StarUniforms();
        System.Reflection.FieldInfo[] fields = typeof(StarUniforms).GetFields();
        List<float[]> mine = new List<float[]>(), theirs = new List<float[]>();
        foreach (System.Reflection.FieldInfo f in fields)
        {
            if (f.FieldType == typeof(float[])) { mine.Add((float[])f.GetValue(from)); theirs.Add((float[])f.GetValue(to)); }
            else if (f.FieldType == typeof(float[][])) { mine.AddRange((float[][])f.GetValue(from)); theirs.AddRange((float[][])f.GetValue(to)); }
        }
        Check.True(mine.Count == 15 + StarUniforms.MostSpots, "it has " + mine.Count + " groups of numbers");
        foreach (float[] four in mine)
            for (int i = 0; i < 4; i++) four[i] = (float)random.NextDouble();
        from.SpotCount = 7;
        from.Shear = 0.3f;
        from.CopyTo(to);
        for (int k = 0; k < mine.Count; k++)
            for (int i = 0; i < 4; i++)
                Check.True(mine[k][i] == theirs[k][i] && !ReferenceEquals(mine[k], theirs[k]), "group " + k + ", number " + i + " is not copied");
        Check.True(to.SpotCount == 7 && to.Shear == 0.3f, "how many spots, and its shear");
        string game = Source("src", "plugin", "StarShaderPool.cs");
        Check.True(game.IndexOf("u.CopyTo(q.Numbers);") > 0 && game.Contains("Give(q.Early, q.Numbers);"), "the first go is given what was kept");
    }

    // what is worked out there is what the plugin paints, for the game's picture and for those the lenses look at
    public static void ThePluginPaintsTheLightInTheseGoes()
    {
        string game = Source("src", "plugin", "StarShaderPool.cs");
        Check.True(game.Contains("StarImpostor.Goes(away, radius, faced, used, place, goes);"), "it asks when each light is to be painted");
        Check.True(game.Contains("SetVector(\"_Other\", new Vector4(1 - goes[i].Later, 0, 0, 0))") && game.Contains("SetVector(\"_Other\", new Vector4(goes[i].Later, goes[i].Later, 0, 0))"),
                   "each go knows how much of the light the other has");
        string again = game.Substring(game.IndexOf("void AddTo("));
        Check.True(again.Contains("goes[i].First == turn") && again.Contains("goes[i].Last == turn") && !again.Contains("StarOrder.Light("), "for the lenses too");
    }

    public static void EverythingTheShaderAsksForIsGivenToIt()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        string game = Source("src", "plugin", "StarShaderPool.cs"), preview = Source("unity", "Assets", "Editor", "PhoenixStarKit.cs");
        int found = 0;
        foreach (Match line in Regex.Matches(shader, @"^\s*float4?\s+(_[A-Za-z]+[^;]*);", RegexOptions.Multiline))
            foreach (Match name in Regex.Matches(line.Groups[1].Value, @"_[A-Za-z]+"))
            {
                found++;
                Check.True(game.Contains("\"" + name.Value + "\""), "the plugin never sets " + name.Value);
                Check.True(preview.Contains("\"" + name.Value + "\""), "the preview never sets " + name.Value);
            }
        Check.True(found == 21, "found " + found + " settings in the shader");
    }

    // What is painted by command, for the lenses, is its first pass; and by the others it leaves its depth, once for what is painted after
    // it and once for the picture of all depths that the game takes, for which Unity asks for the pass that casts shadows.
    public static void ItsColourComesFirstAndThenItsDepth()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader"), passes = shader.Substring(shader.LastIndexOf("ENDCG", shader.IndexOf("Pass\r\n") > 0 ? shader.IndexOf("Pass\r\n") : shader.IndexOf("Pass\n")) + 5);
        string[] pass = Regex.Split(passes, @"^        Pass\s*$", RegexOptions.Multiline);
        Check.True(pass.Length == 4, "it has " + (pass.Length - 1) + " passes");
        Check.True(pass[1].Contains("Blend One OneMinusSrcAlpha") && pass[1].Contains("ZWrite Off") && pass[1].Contains("fragment frag"), "the first is its colour");
        for (int i = 2; i < 4; i++)
            Check.True(pass[i].Contains("ColorMask 0") && pass[i].Contains("ZWrite On") && pass[i].Contains("fragment hides") && pass[i].Contains("vertex behind"),
                       "pass " + i + " is its depth and nothing else");
        Check.True(pass[3].Contains("\"LightMode\" = \"ShadowCaster\"") && !pass[2].Contains("LightMode"), "the last one is for the picture of all depths");
    }

    // The rim's depth is that of the star's far side: what is behind the star is hidden by it, and no gas before it is cut off. In the game's
    // own measure, for by that the others are drawn; past the reach of it, where all stands at one distance, there is none.
    public static void ItsRimStandsAtItsFarSideInTheDepth()
    {
        double reach = SkyMath.ProxyRadius(1e9);
        foreach (string kind in Faced)
            foreach (double away in new[] { 1.05, 1.5, 3, 20, 400, 4000 })
            {
                StarUniforms u = Fill(kind, away, 3);
                double times = StarImpostor.Behind(u, reach);
                Vec3d corner = SkyMath.ToProxy(StarImpostor.Corner(u, 1, StarImpostor.FaceTan(u)), reach) * times;
                Check.Near(Vec3d.Dot(corner, u.Toward) * SkyMath.MetresPerScaledUnit / Radius, away + 1, 1e-5 * away);
            }
        Check.True(StarImpostor.Behind(Fill("blue", 5200, 3), reach) == 0, "past the game's reach there is none");
        // only where the corners of the face's own square are past it, not those of the wide one of its light, is it pulled in
        StarUniforms wide = Fill("blue", 3, 3);
        double front = wide.Depth / SkyMath.MetresPerScaledUnit;
        Check.Near(StarImpostor.Behind(wide, 3 * front), 4 / 1.98, 1e-9);
        Check.True(StarImpostor.Corner(wide, 3, wide.Tan).Length > 4 * wide.Depth, "whose corners are far past it here");
        StarUniforms light = new StarUniforms();
        Check.True(StarImpostor.Fill(light, At(5), North, Pole, Radius, GlowStyles.For("magnetar", "PHA_P1"), Gold, 1, 0f, 1f), "a light alone");
        Check.True(StarImpostor.Behind(light, reach) == 0, "and round a ball that others draw there is none");
    }

    // Laid out by the angle on the screen, its tongues stood still there while the face turned under them: each belongs to a
    // place on the star, as in the plugin's own geometry (CoronaPlaceTests), and turns by the same words as the face.
    public static void TheCoronaInTheShaderStandsOnTheStar()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        Match place = Regex.Match(shader, @"float3 (\w+) = onStar\(float3\(round2 \* wide, -low\)\)");
        Check.True(place.Success, "a place on the star for each direction of the corona");
        foreach (string part in new[] { "tongue", "fold" })
            Check.True(Regex.IsMatch(shader, @"float " + part + @" = [^;]*melting\(" + place.Groups[1].Value + @" \*"), "its " + part + " goes by that place");
        Check.True(Regex.IsMatch(shader, @"float hang = [^;]*melting\(onStar\(float3\(folded \* wide, -low\)\) \*"), "its curtains hang from a place");
        Check.True(!Regex.IsMatch(shader, @"_Motion\.y"), "and nothing in it slides round by itself");
        Check.True(Regex.Matches(shader, @"cos\(_Shape\.z\)").Count == 1 && Regex.IsMatch(shader, @"float3 turned = onStar\("), "the face turns by the same words");
        Check.True(shader.Contains("return float3(q.x * c - q.z * s, q.y, q.x * s + q.z * c);"), "and those are SkyCorona.Ground.Place's: its loops and spots go the same way round");
    }

    // Time added to a place on the star moves it: the whole corona crept south along its edge. What changes there melts from one pattern
    // into the next where it is (as SkyNoise.Ball does), and only what lies on the screen may stream.
    public static void NothingOfTheCoronaInTheShaderCreepsOverTheStar()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        string corona = shader.Substring(shader.IndexOf("---- the light over the edge, and the corona ----"));
        int places = 0;
        foreach (Match m in Regex.Matches(corona, @"(noise|fbm|melting)\((stands|onStar\(float3\(folded \* wide, -low\)\)) (\* [^;]*);"))
        {
            places++;
            int depth = 1, i = m.Groups[3].Index, from = i;
            for (; depth > 0 && !(depth == 1 && corona[i] == ','); i++) depth += corona[i] == '(' ? 1 : corona[i] == ')' ? -1 : 0;
            string where = corona.Substring(from, i - from);
            Check.True(!where.Contains("time"), "a place on the star that moves: " + where);
        }
        Check.True(places >= 3, "found " + places + " patterns that lie on the star");
        Match melting = Regex.Match(shader, @"float melting\(float3 p, float change\)\s*\{(.*?)\n            \}", RegexOptions.Singleline);
        Check.True(melting.Success && Regex.Matches(melting.Groups[1].Value, @"noise\(p \+ float3\(0, ").Count == 2, "one pattern melts into another");
    }

    // The corona of a cool star is as bright as the edge it stands on. The face's own light, which goes over into it so that there is no
    // dark ring, and the fine red hairs there were both added to it: together they drew a thin pale line round every orange and red star.
    // So that light fills up to the edge's brightness and no further, and the hairs stand in front of the corona instead of adding to it.
    public static void NoPaleLineIsDrawnRoundACoolStar()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        string corona = shader.Substring(shader.IndexOf("---- the light over the edge, and the corona ----"));
        Match fill = Regex.Match(corona, @"float3 fill = rim \* [^;]*exp\(-beyond / 0\.05\)");
        Check.True(fill.Success, "the face's own light goes over into the corona");
        Check.True(Regex.IsMatch(corona.Substring(fill.Success ? fill.Index : 0), @"glow = max\(glow, fill\)"), "and fills it up to there");
        Check.True(!Regex.IsMatch(corona, @"glow \+= (rim|fill)\b"), "it is not added to what is there");
        Match hairs = Regex.Match(corona, @"glow = lerp\(glow, [^;]*float3\(1, 0\.38, 0\.28\)[^;]*_Skins\.w \* warmth\(\)[^;]*exp\(-beyond / tall\)\);");
        Check.True(hairs.Success, "the hairs stand in front of the corona");
        Check.True(!Regex.IsMatch(corona, @"glow \+= [^;]*_Skins\.w"), "and are not added to it either");
    }

    // Rays that were half dark at their foot, and curtains that were all dark there, left a dark ring between a star and the brightest of its
    // corona, most of all round the yellow and the white ones.
    public static void TheCoronaIsLitFromTheEdgeOfTheStarOn()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        Match rays = Regex.Match(shader, @"float3 glow = gas \* fall \* shine( \* lerp\(lerp\(([0-9.]+), ([0-9.]+), crisp\), 1, smoothstep\(0, 0\.06, beyond\)\))?;");
        Check.True(rays.Success, "how bright the rays begin");
        if (rays.Groups[1].Success)
            for (int i = 2; i <= 3; i++)
                Check.True(double.Parse(rays.Groups[i].Value, CultureInfo.InvariantCulture) >= 0.8, "the rays begin at only " + rays.Groups[i].Value + " of their light");
        Match curtain = Regex.Match(shader, @"float curtain = hang \* pleat \* (\(([0-9.]+) \+ ([0-9.]+) \* )?smoothstep\(0, 0\.10, up1\)\)? \*");
        Check.True(curtain.Success, "how bright the curtains begin");
        double foot = curtain.Groups[1].Success ? double.Parse(curtain.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
        Check.True(foot >= 0.4, "the curtains begin at only " + foot + " of their light");
        if (curtain.Groups[1].Success) Check.Near(foot + double.Parse(curtain.Groups[3].Value, CultureInfo.InvariantCulture), 1, 1e-9);
    }

    // Its breath is its own: the shader had one of nine seconds for all of them, and the magnetar's glow no longer kept time with its flash.
    public static void AStarBreathesInItsOwnTimeInTheShaderToo()
    {
        foreach (string kind in new[] { "magnetar", "yellow", "wolf", "red", "supergiant" })
        {
            GlowStyle s = GlowStyles.For(kind, "PHA_" + kind);
            s.Uneven = s.Twist = 0;
            StarUniforms u = new StarUniforms();
            double most = 0, least = 9;
            for (int i = 0; i < 24; i++)
            {
                double t = 50 + s.BreathePeriod * i / 24, far = 0;
                Vec3d right, up;
                SkyShapes.Facing(At(8), out right, out up);
                RecordingMesh rays = new RecordingMesh();
                SkyCorona.Draw(rays, new RecordingMesh(), new RecordingMesh(), At(8), right, up, Pole, Radius, s, Gold, t, 1f);
                foreach (Vec3d p in rays.Positions) far = Math.Max(far, (p - At(8)).Length / Radius);
                double breath = (far - (s.Surface == SkySurface.None ? 0.97 : 1)) / (s.Reach - 1);
                Check.True(StarImpostor.Fill(u, At(8), North, Pole, Radius, s, Gold, t, s.Surface == SkySurface.None ? 0f : 1f, 1f), kind + " is drawn");
                Check.Near(u.Motion[3], breath, 1e-4);
                most = Math.Max(most, breath);
                least = Math.Min(least, breath);
            }
            Check.True(most - least > 1.8 * s.Breathe, kind + " breathes once in its time, from " + least + " to " + most);
        }
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        Check.True(Regex.IsMatch(shader, @"\(_Corona\.x - 1\) \* _Motion\.w \*") && !shader.Contains("breathe"), "and the shader takes it as it is given");
    }

    // The shader draws the magnetar's light now: with the plugin's own ring of light on it as well, it shone twice as bright for those
    // who do not have the mod that draws its ball.
    public static void TheMagnetarsLightIsNotDrawnTwice()
    {
        string plugin = Source("src", "plugin", "PhoenixSky.cs"), preview = Source("unity", "Assets", "Editor", "PhoenixStarKit.cs");
        Check.True(Regex.IsMatch(plugin, @"if \(!star\.Shaded\) SkyActivity\.Halo\(rim, rel, s\.Radius, star\.Glow,"), "only where the shader has not drawn it");
        Check.True(Regex.IsMatch(plugin, @"0f, Mathf\.Clamp01\(corona\)\)\)\s+star\.Shaded = starShaders\.Draw\("), "what the shader draws without a face is remembered");
        int glows = plugin.IndexOf("else Glows(star,"), magnetar = plugin.IndexOf("Magnetar(star, rel, distance, day);");
        Check.True(glows > 0 && magnetar > glows, "and only once that is known");
        Check.True(Regex.IsMatch(preview, @"if \(!shaded\) SkyActivity\.Halo\("), "the same in the preview");
    }

    // A streak from behind a star lay over the rim of its face: it was put out by the ball under that, which is smaller.
    public static void AStreakIsPutOutByThePaintedFaceNotByTheBallUnderIt()
    {
        string plugin = Source("src", "plugin", "PhoenixSky.cs");
        Match visible = Regex.Match(plugin, @"double Visible\(.*?\n        \}", RegexOptions.Singleline), hides = Regex.Match(plugin, @"double Hides\(.*?\n        \}", RegexOptions.Singleline);
        Check.True(visible.Success && Regex.IsMatch(visible.Value, @"Math\.Asin\(Math\.Min\(1\.0, Hides\(b, rel, d, direction\) / d\)\)") && !visible.Value.Contains("b.Radius"), "it asks how far each body hides");
        Check.True(hides.Success && Regex.IsMatch(hides.Value, @"star\.Faced \? b\.Radius \* StarImpostor\.Edge\(star\.Glow, rel, b\.Radius, V\(Pole\(star\.Glow\)\), direction\)"), "a star out to the edge of its face");
        // only of a star whose face is ours and painted by the shader this frame, not when it was some other frame
        int off = plugin.IndexOf("star.Faced = false;"), loop = plugin.IndexOf("void Stars("), skips = plugin.IndexOf("continue;", loop), on = plugin.IndexOf("star.Faced = true;"), face = plugin.IndexOf("float Face("), wasDrawn = plugin.IndexOf("&& starShaders.Draw(", face), fallback = plugin.IndexOf("SkySurface.Ball(", face);
        Check.True(off > loop && off < skips, "forgotten at the start of each frame, before any star is passed over");
        Check.True(on > wasDrawn && on < fallback && plugin.IndexOf("star.Faced = true;", on + 1) < 0, "and known once the shader has painted it");
    }

    // The magnetar's ball is drawn by something else, sharp at its edge. A face of ours melts away there, and the light comes up
    // as it goes; with no face to melt that left a dark line between the ball and its light.
    public static void LightOnItsOwnReachesTheBallItLiesRound()
    {
        string shader = Source("unity", "Assets", "Shaders", "PhoenixStar.shader");
        Match share = Regex.Match(shader, @"float share = _Face\.w > 0 \? (lerp\([^;]*saturate\(1 - cover\)\)) : ([^;]*);");
        Check.True(share.Success, "a share of its own for light without a face");
        Check.True(!share.Groups[2].Value.Contains("cover"), "that share does not wait for a face to melt away: " + share.Groups[2].Value);
        Check.True(Regex.IsMatch(shader, @"float over = smoothstep\(-0\.\d+, 0\.0, beyond\)") && share.Groups[2].Value == "over * over", "it is whole at the ball's edge and leans in over it");
    }

    public static void ThePluginAsksForTheBundlesTheBuildWrites()
    {
        string plugin = Source("src", "plugin", "StarShaderPool.cs"), build = Source("unity", "build-stars.ps1");
        Check.True(build.Contains("phoenixa-stars-$system.shaderbundle"), "the build's names");
        foreach (string system in new[] { "windows", "macosx", "linux" })
        {
            Check.True(plugin.Contains("phoenixa-stars-" + system + ".shaderbundle"), "the plugin asks for " + system);
            Check.True(build.Contains("'" + system + "'"), "the build makes " + system);
        }
    }

    public static void TheShaderBundlesThatAreThereWereBuiltWithKspsUnity()
    {
        string dir = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Shaders");
        foreach (string system in new[] { "windows", "macosx", "linux" })
        {
            string file = Path.Combine(dir, "phoenixa-stars-" + system + ".shaderbundle");
            Check.True(File.Exists(file), "the " + system + " bundle (run unity\\build-stars.ps1)");
            byte[] head = new byte[64];
            using (FileStream s = File.OpenRead(file)) s.Read(head, 0, head.Length);
            string text = System.Text.Encoding.ASCII.GetString(head);
            Check.True(text.StartsWith("UnityFS"), Path.GetFileName(file) + " is a bundle");
            Check.True(text.Contains("2019.4.18f1"), Path.GetFileName(file) + " was built with KSP's Unity");
        }
    }

    public static void TheStarsAreStillDrawnWhereThereIsNoShader()
    {
        string plugin = Source("src", "plugin", "PhoenixSky.cs");
        Check.True(plugin.Contains("starShaders.Ready") && plugin.Contains("SkySurface.Ball(") && plugin.Contains("!star.Shaded"),
                   "the geometry is still there to fall back on");
        // without the shader the corona has its two skins, with it only the loops and shells
        GlowStyle s = GlowStyles.For("yellow", "PHA_G1");
        RecordingMesh a = new RecordingMesh(), b = new RecordingMesh(), c = new RecordingMesh(), d = new RecordingMesh(), e = new RecordingMesh(),
                      f = new RecordingMesh();
        Vec3d right, up;
        SkyShapes.Facing(At(4), North, out right, out up);
        SkyCorona.Draw(a, b, c, At(4), right, up, Pole, Radius, s, Gold, 5, 1f);
        SkyCorona.Draw(d, e, f, At(4), right, up, Pole, Radius, s, Gold, 5, 1f, false);
        Check.True(a.Quads.Count > 0 && b.Quads.Count > 0, "both skins");
        Check.True(d.Quads.Count == 0 && e.Quads.Count == 0 && f.Quads.Count == c.Quads.Count, "loops only");
    }
}
