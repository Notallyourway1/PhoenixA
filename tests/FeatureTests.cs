using System;
using System.Collections.Generic;
using PhoenixTex;

// No two worlds are one recipe with new paint: each rocky one has its own two landmarks, each living one its own
// map of land and sea, each giant one thing in its sky that no other has.
public static class UniqueWorldTests
{
    public static void EveryRockyWorldHasItsOwnPairOfLandmarks()
    {
        Dictionary<string, string> taken = new Dictionary<string, string>();
        HashSet<Mark> used = new HashSet<Mark>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Kind == "Giant" || p.Kind == "Temperate" || Worlds.IsBroken(p.Kind)) continue;      // a broken world is landmark enough
            Mark[] marks = Worlds.SignatureOf(p.Name).Marks;
            Check.True(marks.Length == 2 && marks[0] != marks[1], p.Name + " has two landmarks");
            string pair = (int)marks[0] < (int)marks[1] ? marks[0] + "+" + marks[1] : marks[1] + "+" + marks[0];
            Check.True(!taken.ContainsKey(pair), p.Name + " has the same landmarks as " + (taken.ContainsKey(pair) ? taken[pair] : ""));
            taken[pair] = p.Name;
            used.Add(marks[0]);
            used.Add(marks[1]);
        }
        foreach (Mark m in Enum.GetValues(typeof(Mark))) Check.True(used.Contains(m), m + " is used somewhere");
    }

    public static void TheLandmarksCanBeSeen()
    {
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Kind == "Giant" || p.Kind == "Temperate" || Worlds.IsBroken(p.Kind)) continue;      // a broken world is landmark enough
            World marked = Worlds.Archetype(p), bare = Worlds.Archetype(p, false);
            int changed = 0, all = 0;
            double x, y, z;
            for (int j = 0; j < 48; j++)
                for (int i = 0; i < 96; i++)
                {
                    Maps.Direction(i, j, 96, 48, out x, out y, out z);
                    SurfacePoint a = marked.Sample(x, y, z), b = bare.Sample(x, y, z);
                    all++;
                    if (Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) > 30 || Math.Abs(a.Height - b.Height) > 0.03) changed++;
                    Check.True(a.Biome >= 0 && a.Biome < marked.Biomes.Length, p.Name + " biome index");
                }
            Check.True(changed > all / 25, p.Name + " landmarks cover only " + (100.0 * changed / all) + " percent");
        }
    }

    public static void EveryLivingWorldHasItsOwnMap()
    {
        HashSet<Geography> taken = new HashSet<Geography>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Kind != "Temperate") continue;
            Geography land = Worlds.SignatureOf(p.Name).Land;
            Check.True(land != Geography.Scattered && taken.Add(land), p.Name + " has a geography of its own");
            World w = Worlds.ByName(p.Name);
            int dry = 0, all = 0;
            double x, y, z;
            for (int j = 0; j < 48; j++)
                for (int i = 0; i < 96; i++)
                {
                    Maps.Direction(i, j, 96, 48, out x, out y, out z);
                    all++;
                    if (w.Sample(x, y, z).Height > Worlds.NidelleSeaLevel) dry++;
                }
            Check.True(dry > all / 40 && dry < all * 95 / 100, p.Name + " has both land and sea: land " + (100.0 * dry / all) + " percent");
        }
        Check.True(taken.Count == 9, "nine living worlds, got " + taken.Count);
    }

    public static void EveryGiantHasSomethingOfItsOwn()
    {
        HashSet<string> taken = new HashSet<string>();
        foreach (PlanetSpec p in Systems.Planets)
        {
            if (p.Kind != "Giant") continue;
            Check.True(p.Giant.Mark.Length > 0 && taken.Add(p.Giant.Mark), p.Name + " has a feature of its own: " + p.Giant.Mark);
            // and it is really drawn
            GiantLook plain = new GiantLook { Seed = p.Giant.Seed, BandScale = p.Giant.BandScale, Turbulence = p.Giant.Turbulence,
                                              Contrast = p.Giant.Contrast, Palette = p.Giant.Palette };
            int changed = 0;
            double x, y, z;
            byte r, g, b, r2, g2, b2;
            for (int j = 0; j < 96; j++)
                for (int i = 0; i < 192; i++)
                {
                    Maps.Direction(i, j, 192, 96, out x, out y, out z);
                    Worlds.Giant(p.Giant, x, y, z, out r, out g, out b);
                    Worlds.Giant(plain, x, y, z, out r2, out g2, out b2);
                    if (Math.Abs(r - r2) + Math.Abs(g - g2) + Math.Abs(b - b2) > 30) changed++;
                }
            Check.True(changed > 100, p.Name + " " + p.Giant.Mark + " changes only " + changed + " samples");
        }
    }
}
