using System;

// What the star shader is given to draw one star: a square facing the camera, and the numbers that make that star
// what it is. Engine-free like SkyShapes, so that the tests and the Unity preview use exactly what the game does.
namespace PhoenixSky
{
    public class StarUniforms
    {
        public const int MostSpots = 16;

        // named as in PhoenixStar.shader, which says what each holds
        public readonly float[] Colour = new float[4], Tint = new float[4], Shape = new float[4], Face = new float[4], Corona = new float[4],
                                Motion = new float[4], Skins = new float[4], East = new float[4], Pole = new float[4], Front = new float[4];
        public readonly float[][] Spot = new float[MostSpots][];
        public int SpotCount;

        // the square: across and up it, and the way to the star (all unit); half its size as the tangent of the angle
        // from the star's middle; how far from the camera it stands, in metres
        public Vec3d Right, Up, Toward;
        public double Tan, Depth;

        public StarUniforms()
        {
            for (int i = 0; i < MostSpots; i++) Spot[i] = new float[4];
        }
    }

    public static class StarImpostor
    {
        const double WidestTan = 5.5;       // about 80 degrees each way: enough to fill any view from inside a corona

        // how far out, in radii, the square has to reach for this star
        public static double Reach(GlowStyle s) { return Math.Max(s.Reach * 1.15 + 0.2, 2.6); }

        static void Set(float[] to, double x, double y, double z, double w)
        {
            to[0] = (float)x;
            to[1] = (float)y;
            to[2] = (float)z;
            to[3] = (float)w;
        }

        // centre: the star from the camera, in metres. north: any direction, to say which way is up on the square.
        // pole: the axis the star turns on. face, corona: how much of each shows, 0..1.
        // False if there is nothing this can draw: no face, no size, or the camera inside the star.
        public static bool Fill(StarUniforms u, Vec3d centre, Vec3d north, Vec3d pole, double radius, GlowStyle s, Rgba colour,
                                double seconds, float face, float corona)
        {
            double distance = centre.Length;
            if (!(radius > 0) || !(distance > radius * 1.02) || double.IsInfinity(distance) || s.Surface == SkySurface.None) return false;
            if (!(face > 0) && !(corona > 0)) return false;

            double radii = distance / radius, sine = Reach(s) / radii;
            u.Toward = centre * (1 / distance);
            SkyShapes.Facing(centre, north, out u.Right, out u.Up);
            u.Tan = sine < 0.98 ? Math.Min(WidestTan, sine / Math.Sqrt(1 - sine * sine)) : WidestTan;
            u.Depth = distance - radius * 1.02;

            Vec3d east, front, axis = pole.Normalized;
            SkySurface.Frame(axis, out east, out front);
            Set(u.East, Vec3d.Dot(east, u.Right), Vec3d.Dot(east, u.Up), Vec3d.Dot(east, u.Toward), 0);
            Set(u.Pole, Vec3d.Dot(axis, u.Right), Vec3d.Dot(axis, u.Up), Vec3d.Dot(axis, u.Toward), 0);
            Set(u.Front, Vec3d.Dot(front, u.Right), Vec3d.Dot(front, u.Up), Vec3d.Dot(front, u.Toward), 0);

            double time = seconds % 36000;
            Set(u.Colour, colour.r, colour.g, colour.b, u.Tan);
            Set(u.Tint, s.TintR, s.TintG, s.TintB, s.Surface);
            Set(u.Shape, radii, time, 2 * Math.PI * (seconds * s.SurfaceTurn % 1.0), s.Seed % 97);
            Set(u.Face, s.LimbDarkening, s.Heat, s.Lumpy, Math.Max(0, Math.Min(1, face)));
            Set(u.Corona, s.Reach, s.Streamers, s.Uneven, Math.Max(0, Math.Min(1, corona)));
            Set(u.Motion, s.Flow, s.Spin, s.Twist, s.Breathe);
            Set(u.Skins, s.Rays, s.Wisps, s.Bloom, s.Fringe);
            Spots(u, s, seconds);
            return true;
        }

        // The same groups, in the same places, that SkySurface.Spots draws and the arches of gas stand on.
        static void Spots(StarUniforms u, GlowStyle s, double seconds)
        {
            u.SpotCount = 0;
            for (int g = 0; g < s.Spots && u.SpotCount < StarUniforms.MostSpots; g++)
            {
                double latitude, longitude, size;
                SkySurface.SpotPlace(s, g, seconds, out latitude, out longitude, out size);
                for (int k = 0; k < 3 && u.SpotCount < StarUniforms.MostSpots; k++)
                {
                    double trail = k == 0 ? 0 : size * (1.5 + 1.1 * k + SkyNoise.Hash(s.Seed, 580 + g * 3 + k));
                    double lat = latitude + (k == 0 ? 0 : size * (SkyNoise.Hash(s.Seed, 600 + g * 3 + k) - 0.5) * 2);
                    double part = k == 0 ? size : size * (0.25 + 0.3 * SkyNoise.Hash(s.Seed, 620 + g * 3 + k));
                    double lon = longitude - trail;
                    // east, pole, front: as SkySurface.Direction has it
                    Set(u.Spot[u.SpotCount++], Math.Cos(lat) * Math.Sin(lon), Math.Sin(lat), Math.Cos(lat) * Math.Cos(lon), part);
                }
            }
        }

        // the square's corners from the camera, in metres: 0 bottom left, 1 bottom right, 2 top left, 3 top right
        public static Vec3d Corner(StarUniforms u, int i)
        {
            double x = (i % 2 == 0 ? -1 : 1) * u.Tan, y = (i < 2 ? -1 : 1) * u.Tan;
            return (u.Toward + u.Right * x + u.Up * y) * u.Depth;
        }
    }
}
