using System;

// The shape of a world as it is seen from space, finer than the ball the game gives it: that has a corner every two or three
// degrees, which is plenty for hills and far too few for a planet that is torn open. Engine-free; ShatteredWorld.cs uses it.
namespace PhoenixSky
{
    public sealed class FarShape
    {
        // How far the ground is from the middle, in metres, on an even grid: Down + 1 rows from the north pole to the south, each of
        // Across + 1 places from the picture's left edge to its right, which is the same meridian again.
        public readonly int Across, Down;
        readonly double[] far;

        public Vec3d[] Points, Normals;
        public float[] Us, Vs;
        public int[] Triangles;

        public const int Mark = 0x46534850;         // "PHSF"
        public const double Step = 4;               // metres

        // the file texgen writes: the mark, the grid's size, and each distance in steps of four metres
        public FarShape(byte[] file)
        {
            if (file.Length < 12 || BitConverter.ToInt32(file, 0) != Mark) throw new ArgumentException("not a shape");
            Across = BitConverter.ToInt32(file, 4);
            Down = BitConverter.ToInt32(file, 8);
            if (Across < 8 || Down < 4 || (Across + 1) * (Down + 1) > 65000 || file.Length != 12 + 2 * (Across + 1) * (Down + 1)) throw new ArgumentException("a shape of the wrong size");
            far = new double[(Across + 1) * (Down + 1)];
            for (int i = 0; i < far.Length; i++) far[i] = BitConverter.ToUInt16(file, 12 + 2 * i) * Step;
        }

        // metres from the middle at a place in the picture: u from its left, v from its bottom, as a mesh counts them
        public double Reach(double u, double v)
        {
            u -= Math.Floor(u);
            double x = u * Across, y = Math.Max(0, Math.Min(1, 1 - v)) * Down;
            int i = Math.Min(Across - 1, (int)x), j = Math.Min(Down - 1, (int)y), a = j * (Across + 1) + i, b = a + Across + 1;
            x -= i;
            y -= j;
            return (far[a] * (1 - x) + far[a + 1] * x) * (1 - y) + (far[b] * (1 - x) + far[b + 1] * x) * y;
        }

        // How a mesh lays the picture round itself: longitude, in whole turns, is Way * u + Start. The game's own ball says it.
        public int Way { get; private set; }
        public double Start { get; private set; }

        // Learns that from the game's mesh, and checks that it is this very world: false if it is laid out some other way, or its ground
        // is not where this says. unit: metres to one of the mesh's own.
        public bool Fits(Vec3d[] points, float[] us, float[] vs, double unit, out string why)
        {
            why = null;
            foreach (int way in new[] { 1, -1 })
            {
                // the middle of all the starts, going round
                double c = 0, s = 0, seen = 0;
                for (int i = 0; i < points.Length; i++)
                {
                    double flat = Math.Sqrt(points[i].x * points[i].x + points[i].z * points[i].z), length = points[i].Length;
                    if (!(length > 0) || flat < 0.3 * length) continue;              // near a pole a corner has no longitude to speak of
                    double turns = Math.Atan2(points[i].z, points[i].x) - way * us[i] * 2 * Math.PI;
                    c += Math.Cos(turns);
                    s += Math.Sin(turns);
                    seen++;
                }
                if (seen < 50 || Math.Sqrt(c * c + s * s) < 0.98 * seen) continue;
                Way = way;
                Start = Math.Atan2(s, c) / (2 * Math.PI);
                double off = 0, tilt = 0;
                for (int i = 0; i < points.Length; i++)
                {
                    double length = points[i].Length;
                    off += Math.Abs(length * unit - Reach(us[i], vs[i])) / points.Length;
                    tilt += Math.Abs(Math.Asin(Math.Max(-1, Math.Min(1, points[i].y / length))) / Math.PI + 0.5 - vs[i]) / points.Length;
                }
                double mean = 0;
                foreach (double f in far) mean += f / far.Length;
                if (tilt > 0.02) { why = "its picture does not run from pole to pole"; return false; }
                if (off > 0.08 * mean) { why = "its ground is " + (off / 1000).ToString("F1", System.Globalization.CultureInfo.InvariantCulture) + " km off"; return false; }
                return true;
            }
            why = "its picture is not wrapped once round it";
            return false;
        }

        // The mesh itself, in units of so many metres. Its corners go round as the game's do: seen from outside, clockwise.
        public void Build(double unit)
        {
            int w = Across + 1, n = far.Length;
            Points = new Vec3d[n];
            Normals = new Vec3d[n];
            Us = new float[n];
            Vs = new float[n];
            for (int j = 0; j <= Down; j++)
                for (int i = 0; i <= Across; i++)
                {
                    int k = j * w + i;
                    double u = (double)i / Across, v = 1 - (double)j / Down;
                    Points[k] = Direction(u, v) * (far[k] / unit);
                    Us[k] = (float)u;
                    Vs[k] = (float)v;
                }
            for (int j = 0; j <= Down; j++)
                for (int i = 0; i <= Across; i++)
                {
                    int k = j * w + i;
                    Vec3d up = Direction((double)i / Across, 1 - (double)j / Down), normal = up;
                    if (j > 0 && j < Down)
                    {
                        // across the seam too: its two sides are one meridian
                        Vec3d along = Points[j * w + (i + 1) % Across] - Points[j * w + (i + Across - 1) % Across], down = Points[k + w] - Points[k - w];
                        normal = Vec3d.Cross(along, down).Normalized;
                        if (Vec3d.Dot(normal, up) < 0) normal = normal * -1;
                        if (!(normal.Length > 0.5)) normal = up;
                    }
                    Normals[k] = normal;
                }
            Triangles = new int[Across * (Down - 1) * 6];
            int t = 0;
            for (int j = 0; j < Down; j++)
                for (int i = 0; i < Across; i++)
                {
                    int a = j * w + i, b = a + 1, c = a + w, d = c + 1;
                    // at a pole one of the two has no width
                    if (j > 0) t = Face(t, a, b, d);
                    if (j < Down - 1) t = Face(t, a, d, c);
                }
        }

        int Face(int t, int a, int b, int c)
        {
            Vec3d turned = Vec3d.Cross(Points[b] - Points[a], Points[c] - Points[a]);
            bool outward = Vec3d.Dot(turned, Points[a]) > 0;
            Triangles[t] = a;
            Triangles[t + 1] = outward ? b : c;
            Triangles[t + 2] = outward ? c : b;
            return t + 3;
        }

        public Vec3d Direction(double u, double v)
        {
            double lat = (v - 0.5) * Math.PI, lon = 2 * Math.PI * (Way * u + Start), flat = Math.Cos(lat);
            return new Vec3d(flat * Math.Cos(lon), Math.Sin(lat), flat * Math.Sin(lon));
        }
    }
}
