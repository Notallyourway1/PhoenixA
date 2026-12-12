using System;
using System.IO;
using PhoenixTex;

// The giants' weather in motion: the maps that say which way the cloud drifts, the great storms they turn round,
// and the sheet of lightning bolts. All of it is generated; these run the generator itself.
public static class StormTests
{
    static readonly string[] Giants = { "Ignavar", "Quillara", "Brevane", "Aldwen" };

    static GiantLook Look(string name)
    {
        GiantLook look = Worlds.LookOf(name);
        Check.True(look != null, name + " has a look");
        return look;
    }

    // the flow at a point, as a vector in space
    static double[] Drift(GiantLook look, double x, double y, double z)
    {
        double east, north;
        Worlds.Flow(look, x, y, z, out east, out north);
        double lon = Math.Atan2(z, x), lat = Math.Asin(Math.Max(-1.0, Math.Min(1.0, y)));
        return new double[] {
            -Math.Sin(lon) * east - Math.Sin(lat) * Math.Cos(lon) * north,
            Math.Cos(lat) * north,
            Math.Cos(lon) * east - Math.Sin(lat) * Math.Sin(lon) * north };
    }

    public static void OnlyTheGiantsHaveWeatherLooks()
    {
        Check.True(Worlds.LookOf("Nidelle") == null && Worlds.LookOf("Cinerath") == null, "the solid worlds have none");
        foreach (string name in Giants) Check.True(Worlds.GreatStorms(Look(name)).Length == 3, name + " has three great storms");
    }

    // round the pale ring of each great storm the cloud goes one way, against the way the paint was twisted, so the
    // arms trail behind
    public static void TheDriftCirclesEveryGreatStorm()
    {
        foreach (string name in Giants)
            foreach (double[] storm in Worlds.GreatStorms(Look(name)))
            {
                double cx = storm[0], cy = storm[1], cz = storm[2], size = storm[3];
                double lon = Math.Atan2(cz, cx), lat = Math.Asin(cy);
                double sum = 0;
                int with = 0;
                const int Around = 48;
                for (int k = 0; k < Around; k++)
                {
                    double a = k * 2 * Math.PI / Around, east = 0.6 * size * Math.Cos(a), north = 0.6 * size * Math.Sin(a) / 1.8;
                    double x = cx - Math.Sin(lon) * east - Math.Sin(lat) * Math.Cos(lon) * north;
                    double y = cy + Math.Cos(lat) * north;
                    double z = cz + Math.Cos(lon) * east - Math.Sin(lat) * Math.Sin(lon) * north;
                    double l = Math.Sqrt(x * x + y * y + z * z);
                    x /= l; y /= l; z /= l;
                    double[] v = Drift(Look(name), x, y, z);
                    double tx = cy * z - cz * y, ty = cz * x - cx * z, tz = cx * y - cy * x;       // counterclockwise round the centre
                    double along = (v[0] * tx + v[1] * ty + v[2] * tz) / Math.Sqrt(tx * tx + ty * ty + tz * tz);
                    sum += along;
                    if (along < 0) with++;
                }
                Check.True(sum / Around < -0.5 && with >= Around * 9 / 10,
                           name + " storm of size " + size.ToString("F2") + " circles, mean " + (sum / Around).ToString("F2"));
            }
    }

    public static void TheDriftRunsInOpposingJetsAndRestsAtThePoles()
    {
        foreach (string name in Giants)
        {
            GiantLook look = Look(name);
            int eastward = 0, westward = 0;
            for (int j = 0; j < 90; j++)
                for (int i = 0; i < 180; i++)
                {
                    double x, y, z, east, north;
                    Maps.Direction(i, j, 180, 90, out x, out y, out z);
                    Worlds.Flow(look, x, y, z, out east, out north);
                    Check.True(east * east + north * north <= 1.0000001, name + " drift stays within the map's range");
                    if (Math.Abs(y) > 0.97) Check.True(east * east + north * north < 0.01, name + " still at the poles");
                    if (Math.Abs(y) < 0.6 && east > 0.15) eastward++;
                    if (Math.Abs(y) < 0.6 && east < -0.15) westward++;
                }
            Check.True(eastward > 500 && westward > 500, name + " has jets both ways, " + eastward + " east, " + westward + " west");
        }
    }

    // EVE reads red as eastward, green as northward, blue as upward, with mid grey as still
    public static void TheFlowMapIsGreyWhereTheAirIsStill()
    {
        const int w = 128, h = 64;
        byte[] map = Worlds.FlowMap(Look("Ignavar"), w, h);
        Check.True(map.Length == w * h * 4, "size");
        for (int i = 0; i < w * h; i++) Check.True(map[i * 4 + 2] == 127, "nothing rises or sinks");
        for (int i = 0; i < w; i++) Check.True(map[i * 4] == 127 && map[i * 4 + 1] == 127, "the north pole is still");
        double x, y, z, east, north;
        int column = 37, row = 28;
        Maps.Direction(column, row, w, h, out x, out y, out z);
        Worlds.Flow(Look("Ignavar"), x, y, z, out east, out north);
        Check.Near(map[(row * w + column) * 4], 127.5 + 127.5 * east, 1.0);
        Check.Near(map[(row * w + column) * 4 + 1], 127.5 + 127.5 * north, 1.0);
    }

    // lightning strikes the tall cloud, so the great storms are where it stands tall and thick
    public static void TheGreatStormsStandTallAndThick()
    {
        int looked = 0;
        foreach (CloudSpec c in Clouds.All)
        {
            GiantLook look = Worlds.LookOf(c.Name);
            if (look == null) continue;
            foreach (double[] storm in Worlds.GreatStorms(look))
            {
                Check.True(Clouds.Coverage(c, storm[0], storm[1], storm[2]) > 0.95, c.Name + " storm is overcast");
                Check.True(Clouds.Kind(c, storm[0], storm[1], storm[2]) > 0.95, c.Name + " storm is towering cloud");
                looked++;
            }
        }
        Check.True(looked == 33, "three storms on each of eleven giants, " + looked);
    }

    // a bolt starts thick at the top of its cell, thins and forks downwards, and stays clear of its neighbours
    public static void EveryBoltRunsDownItsOwnCell()
    {
        const int cell = 256, columns = 4, rows = 3;
        byte[] sheet = Bolts.Sheet(cell, columns, rows, 5201);
        int width = cell * columns;
        Check.True(sheet.Length == width * cell * rows * 4, "size");
        long[] shapes = new long[columns * rows];
        for (int n = 0; n < columns * rows; n++)
        {
            int left = (n % columns) * cell, top = (n / columns) * cell, high = 0, low = 0;
            for (int y = 0; y < cell; y++)
            {
                bool core = false;
                for (int x = 0; x < cell; x++)
                {
                    int o = ((top + y) * width + left + x) * 4, a = sheet[o + 3];
                    Check.True(sheet[o] == 255 && sheet[o + 1] == 255 && sheet[o + 2] == 255, "the shape is in the transparency alone");
                    if (x < 2 || x >= cell - 2 || y < 2 || y >= cell - 2) Check.True(a == 0, "cell " + n + " edge is clear");
                    if (a > 200) { core = true; if (y < cell / 5) high++; if (y >= cell * 4 / 5) low++; }
                    shapes[n] = shapes[n] * 31 + a;
                }
                if (y > cell / 12 && y < cell * 11 / 12) Check.True(core, "cell " + n + " bolt is unbroken at row " + y);
            }
            Check.True(high > low, "cell " + n + " is thickest where it leaves the cloud, " + high + " against " + low);
            for (int k = 0; k < n; k++) Check.True(shapes[k] != shapes[n], "bolts " + k + " and " + n + " differ");
        }
    }

    // KSP reads a DDS from its bottom row up, so the file has to hold the bolt tip first
    public static void TheBoltFileIsStoredBottomRowFirst()
    {
        string path = Path.Combine(TestPaths.Root, "GameData", "PhoenixA", "Textures", "PluginData", "Clouds", "LightningBolts.dds");
        Check.True(File.Exists(path), "LightningBolts.dds exists");
        byte[] d = File.ReadAllBytes(path);
        int height = BitConverter.ToInt32(d, 12), width = BitConverter.ToInt32(d, 16), mips = BitConverter.ToInt32(d, 28);
        Check.True(width * 3 == height * 4 && mips > 1, "4 by 3 square cells with smaller copies, " + width + "x" + height);
        int across = width / 4, cellBlocks = width / 16;
        for (int n = 0; n < 12; n++)
        {
            int first = 0, last = 0;
            for (int by = 0; by < cellBlocks; by++)
                for (int bx = 0; bx < cellBlocks; bx++)
                {
                    int block = ((n / 4) * cellBlocks + by) * across + (n % 4) * cellBlocks + bx;
                    if (d[128 + block * 16] <= 200) continue;                    // the block's brightest alpha
                    if (by < cellBlocks / 5) first++;
                    if (by >= cellBlocks * 4 / 5) last++;
                }
            Check.True(last > first, "cell " + n + " thick end comes last in the file, " + last + " against " + first);
        }
    }
}
