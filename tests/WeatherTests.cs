using System;
using System.Collections.Generic;
using System.IO;
using PhoenixTex;

// Rain, snow, dust and ash under the clouds (Weather.cs), and the clouds as they are seen from space (CloudsFromSpace.cs).
public static class WeatherTests
{
    static string Folder { get { return Path.Combine(TestPaths.Root, "GameData", "PhoenixA"); } }

    static List<CfgNode> Named(string file, string top)
    {
        List<CfgNode> all = new List<CfgNode>();
        foreach (CfgNode n in CfgNode.Parse(File.ReadAllText(Path.Combine(Folder, "Configs", file)), file).Nodes)
            if (n.Name.StartsWith(top, StringComparison.Ordinal)) foreach (CfgNode o in n.Nodes) if (o.Name == "OBJECT") all.Add(o);
        return all;
    }

    static CfgNode In(CfgNode n, params string[] path)
    {
        foreach (string name in path)
        {
            CfgNode next = null;
            foreach (CfgNode c in n.Nodes) if (c.Name == name) next = c;
            Check.True(next != null, "no " + name + " in " + n.Name);
            n = next;
        }
        return n;
    }

    static string Map(CfgNode n) { return Path.Combine(TestPaths.Root, "GameData", n.Value("value").Replace('/', Path.DirectorySeparatorChar) + ".dds"); }

    static string Kind(string file)
    {
        byte[] f = File.ReadAllBytes(file);
        return System.Text.Encoding.ASCII.GetString(f, 84, 4) + " " + BitConverter.ToInt32(f, 16) + "x" + BitConverter.ToInt32(f, 12);
    }

    // every world with a sky and a surface has the weather its air is made for, with its own map and with particles that are described
    public static void EverySkyHasItsWeather()
    {
        HashSet<string> fields = new HashSet<string>(), used = new HashSet<string>();
        foreach (CfgNode f in Named("Weather.cfg", "EVE_PARTICLE_FIELD_CONFIG"))
        {
            Check.True(fields.Add(f.Value("name")), f.Value("name") + " is there twice");
            Check.True(Kind(Map(In(f, "particleTexture"))).StartsWith("DXT5"), f.Value("name") + "'s picture");
            Check.True(f.Number("fieldParticleCount") <= 200000 && f.Number("fieldParticleCount") >= 20000, f.Value("name") + " particles " + f.Number("fieldParticleCount"));
        }
        List<CfgNode> layers = Named("Weather.cfg", "EVE_CLOUDS");
        Check.True(layers.Count == Weather.All.Count && layers.Count == 29, "layers " + layers.Count);
        for (int i = 0; i < layers.Count; i++)
        {
            Fall fall = Weather.All[i];
            CfgNode volume = In(layers[i], "layerRaymarchedVolumeV5");
            Check.True(layers[i].Value("body") == "PHA_" + fall.World, layers[i].Value("name") + " is out of step: run build.ps1 textures");
            string field = In(volume, "particleField").Value("particleFieldConfig");
            Check.True(fields.Contains(field), layers[i].Value("name") + " wants " + field + ", which nothing describes");
            used.Add(field);
            CfgNode map = In(volume, "coverageMap");
            Check.True(map.Value("type") == "AlphaMap" && map.Value("alphaMask") == "ALPHAMAP_R", "how the map is read");
            int width = Weather.Width(fall.Kind);
            Check.True(Kind(Map(map)) == "BC4U " + width + "x" + width / 2, fall.Name + "'s map is " + Kind(Map(map)));
        }
        Check.True(used.Count == fields.Count, "fields nobody uses");
        foreach (CloudSpec c in Clouds.All)
            if (c.OverGround) Check.True(Weather.All.Exists(delegate(Fall f) { return f.World == c.Name; }), c.Name + " has no weather");
    }

    // It drifts with the clouds it falls from, and reaches up to them: or it would rain out of a clear sky
    public static void WeatherKeepsUpWithItsClouds()
    {
        Dictionary<string, string> speeds = new Dictionary<string, string>();
        foreach (string file in new[] { "Clouds.cfg", "Clouds_Outer.cfg" })
            foreach (CfgNode o in Named(file, "EVE_CLOUDS")) if (o.Value("name").EndsWith("-clouds")) speeds[o.Value("body")] = o.Value("speed");
        foreach (CfgNode o in Named("Weather.cfg", "EVE_CLOUDS"))
            Check.True(o.Value("speed") == speeds[o.Value("body")], o.Value("name") + " drifts at " + o.Value("speed") + ", its clouds at " + speeds[o.Value("body")]);
    }

    public static void ItRainsOnlyUnderTallThickCloudAndNeverOverIce()
    {
        Random random = new Random(5);
        foreach (string name in new[] { "Brisael", "Nidelle", "Aubrin" })
        {
            CloudSpec c = Array.Find(Clouds.All, delegate(CloudSpec s) { return s.Name == name; });
            Fall rain = Weather.All.Find(delegate(Fall f) { return f.Name == name + "_Rain"; }), snow = Weather.All.Find(delegate(Fall f) { return f.Name == name + "_Snow"; });
            int wet = 0, white = 0;
            const int Places = 6000;
            for (int i = 0; i < Places; i++)
            {
                double y = 2 * random.NextDouble() - 1, a = 2 * Math.PI * random.NextDouble(), r = Math.Sqrt(1 - y * y), x = r * Math.Cos(a), z = r * Math.Sin(a);
                double falls = Weather.At(rain, x, y, z), snows = Weather.At(snow, x, y, z);
                if (falls > 0.1)
                {
                    wet++;
                    Check.True(Clouds.Coverage(c, x, y, z) > 0.5 && Clouds.Kind(c, x, y, z) > 0.4, name + ": rain out of a thin cloud");
                    Check.True(Math.Abs(y) < 0.95, name + ": rain at the pole");
                }
                if (snows > 0.1) { white++; Check.True(Math.Abs(y) > 0.68, name + ": snow in the warm belt"); }
                Check.True(falls + snows <= 1.0001, name + ": both at once at full strength");
            }
            Check.True(wet > 0.05 * Places && wet < 0.2 * Places, name + ": it rains on " + 100.0 * wet / Places + "% of it");
            Check.True(white > 0.02 * Places && white < 0.15 * Places, name + ": it snows on " + 100.0 * white / Places + "% of it");
        }
    }

    // Whatever falls has to begin higher than the highest ground: a mountain top would stick out into clear air, and EVE lets nothing fall round a camera
    // above the layer's top. (Rain once ended at the clouds' underside: a tenth of the rainy ground on Brisael and Maubrel stayed dry.)
    public static void WeatherReachesOverTheMountains()
    {
        foreach (Fall f in Weather.All)
        {
            double top = Weather.Top(f);
            if (f.Kind != "Rain" && f.Kind != "Snow") { Check.True(top > Worlds.ByName(f.World).Deformity || f.World == "Cinerath" && top > 8000, f.Name + " reaches up to " + top); continue; }
            World w = Worlds.ByName(f.World);
            double highest = 0;
            for (int j = 2; j < 94; j++)
                for (int i = 0; i < 192; i++)
                {
                    double x, y, z;
                    Maps.Direction(i, j, 192, 96, out x, out y, out z);
                    highest = Math.Max(highest, Systems.SeaOffset(w.Deformity) + w.Deformity * w.Sample(x, y, z).Height);
                }
            Check.True(highest > 1200 && top > highest + 100, f.Name + " begins at " + top + " m, the ground reaches " + highest);
            // and inside the cloud, whose towers stand to 7200 m
            Check.True(top > Weather.Under && top < 5000, f.Name + " begins at " + top);
        }
    }

    // it is full up to the clouds' underside and thinner in them, and never gone below its top
    public static void RainIsThinnerInsideItsCloud()
    {
        foreach (CfgNode o in Named("Weather.cfg", "EVE_CLOUDS"))
        {
            if (!o.Value("name").EndsWith("-rain") && !o.Value("name").EndsWith("-snow")) continue;
            CfgNode type = In(o, "layerRaymarchedVolumeV5", "cloudTypes", "Item"), curve = In(type, "coverageCurve");
            double low = type.Number("minAltitude"), high = type.Number("maxAltitude");
            List<double[]> keys = new List<double[]>();
            foreach (KeyValuePair<string, string> k in curve.Values)
            {
                string[] v = k.Value.Split(' ');
                keys.Add(new[] { double.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture), double.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture) });
            }
            Check.True(keys.Count == 4 && keys[0][0] == 0 && keys[3][0] == 1, "keys");
            Check.Near(low + keys[1][0] * (high - low), Weather.Under, 5);
            Check.True(keys[0][1] == 1 && keys[1][1] == 1 && keys[2][1] == keys[3][1] && keys[3][1] > 0.3 && keys[3][1] < 0.7, "how much falls in the cloud");
            Check.True(o.Number("altitude") == high, "the layer's height");
        }
    }

    public static void WhatFallsHasSoftEdgesInItsPicture()
    {
        foreach (string name in Weather.Pictures)
        {
            int width, height;
            byte[] p = Weather.Picture(name, out width, out height);
            Check.True(p.Length == width * height * 4 && width == 256, name + " is " + width + " wide");
            for (int cell = 0; cell < width / 64 * (height / 64); cell++)
            {
                int x0 = cell % 4 * 64, y0 = cell / 4 * 64, most = 0;
                for (int j = 0; j < 64; j++)
                    for (int i = 0; i < 64; i++)
                    {
                        int a = p[((y0 + j) * width + x0 + i) * 4 + 3];
                        most = Math.Max(most, a);
                        // its neighbour's cell begins there
                        if (i == 0 || i == 63 || j == 0 || j == 63) Check.True(a < 12, name + " " + cell + " runs into the next one: " + a);
                    }
                Check.True(most > (name == "Splash" ? 5 : 150), name + " " + cell + " cannot be seen: " + most);
            }
        }
    }

    static void Paint(string name, out CloudSpec c, out float[] cover, out byte[] orbit, out byte[] relief)
    {
        const int W = 256, H = 128;
        CloudSpec spec = Array.Find(Clouds.All, delegate(CloudSpec s) { return s.Name == name; });
        float[] all = new float[W * H];
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                double x, y, z;
                Maps.Direction(i, j, W, H, out x, out y, out z);
                all[j * W + i] = (float)Clouds.Coverage(spec, x, y, z);
            }
        CloudsFromSpace.Paint(spec, all, W, H, out orbit, out relief);
        c = spec;
        cover = all;
    }

    public static void CloudsFromSpaceStandWhereTheVolumesAre()
    {
        foreach (string name in new[] { "Brisael", "Zephrine", "Cinerath", "Solvash" })
        {
            CloudSpec c;
            float[] cover;
            byte[] orbit, relief;
            Paint(name, out c, out cover, out orbit, out relief);
            double open = 0, opens = 0, thick = 0, thicks = 0, brightThick = 0, thin = 0, brightThin = 0;
            for (int i = 0; i < cover.Length; i++)
            {
                double a = orbit[i * 4 + 3] / 255.0, light = (orbit[i * 4] + orbit[i * 4 + 1] + orbit[i * 4 + 2]) / 3.0;
                if (cover[i] < 0.05) { open++; opens += a; }
                if (cover[i] > 0.85) { thick++; thicks += a; brightThick += light; }
                if (cover[i] > 0.15 && cover[i] < 0.4) { thin++; brightThin += light; }
            }
            if (open > 50) Check.True(opens / open < 0.12, name + ": cloud in a clear sky, " + opens / open);
            if (thick > 50)
            {
                Check.True(thicks / thick > (c.Style == "Dust" ? 0.45 : 0.6), name + ": a deck one sees through, " + thicks / thick);
                if (thin > 50) Check.True(brightThick / thick > 1.05 * brightThin / thin, name + ": thick cloud is no brighter than thin");
            }
        }
    }

    // The relief is flat on the mean (EVE would light a tilted one from the wrong side), closes round the world, and rises to a cloud from all sides
    public static void TheirReliefRisesTowardsTheCloud()
    {
        CloudSpec c;
        float[] cover;
        byte[] orbit, relief;
        Paint("Brisael", out c, out cover, out orbit, out relief);
        const int W = 128, H = 64;
        Check.True(relief.Length == W * H * 4, "half as large as the picture");
        double east = 0, north = 0, with_ = 0, against = 0;
        for (int j = 6; j < H - 6; j++)
            for (int i = 0; i < W; i++)
            {
                double dx = relief[(j * W + i) * 4] - 127.5, dy = relief[(j * W + i) * 4 + 1] - 127.5;
                east += dx; north += dy;
                double right = orbit[(2 * j * 256 + (2 * i + 4) % 256) * 4 + 3] - orbit[(2 * j * 256 + (2 * i + 252) % 256) * 4 + 3];
                double up = orbit[((2 * j - 4) * 256 + 2 * i) * 4 + 3] - orbit[((2 * j + 4) * 256 + 2 * i) * 4 + 3];
                if (dx * right + dy * up > 0) with_++; else against++;
            }
        int count = W * (H - 12);
        Check.True(Math.Abs(east / count) < 2 && Math.Abs(north / count) < 4, "it leans: " + east / count + ", " + north / count);
        Check.True(with_ > 2 * against, "it does not rise where cloud begins: " + with_ + " places do, " + against + " do not");
    }

    public static void EveryCloudPictureHasItsRelief()
    {
        int found = 0;
        foreach (string file in new[] { "Clouds.cfg", "Clouds_Outer.cfg" })
            foreach (CfgNode o in Named(file, "EVE_CLOUDS"))
            {
                if (!o.Value("name").EndsWith("-clouds")) continue;
                CfgNode settings = In(o, "settings");
                found++;
                Check.True(Kind(Map(In(settings, "_MainTex"))) == "DXT5 2048x1024" && Kind(Map(In(settings, "_BumpMap"))) == "BC5U 1024x512", o.Value("name") + "'s pictures");
                Check.True(settings.Value("_BumpScale") == "1" && settings.Value("_Color").StartsWith("320,320,320"), o.Value("name") + "'s light");
            }
        Check.True(found == 19, "worlds with clouds over ground: " + found);
    }
}
