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
                                Motion = new float[4], Skins = new float[4], East = new float[4], Pole = new float[4], Front = new float[4],
                                Grain = new float[4], Marks = new float[4], Veil = new float[4], Spun = new float[4], Pull = new float[4];
        public readonly float[][] Spot = new float[MostSpots][];
        public int SpotCount;
        public float Shear;

        // the square: across and up it, and the way to the star (all unit); half its size as the tangent of the angle
        // from the star's middle; how far from the camera it stands, in metres
        public Vec3d Right, Up, Toward;
        public double Tan, Depth;

        public StarUniforms()
        {
            for (int i = 0; i < MostSpots; i++) Spot[i] = new float[4];
        }

        // the numbers for the shader once more, for when these are filled for the next star
        public void CopyTo(StarUniforms other)
        {
            float[][] mine = { Colour, Tint, Shape, Face, Corona, Motion, Skins, East, Pole, Front, Grain, Marks, Veil, Spun, Pull };
            float[][] theirs = { other.Colour, other.Tint, other.Shape, other.Face, other.Corona, other.Motion, other.Skins, other.East, other.Pole,
                                 other.Front, other.Grain, other.Marks, other.Veil, other.Spun, other.Pull };
            for (int i = 0; i < mine.Length; i++) mine[i].CopyTo(theirs[i], 0);
            for (int i = 0; i < MostSpots; i++) Spot[i].CopyTo(other.Spot[i], 0);
            other.SpotCount = SpotCount;
            other.Shear = Shear;
        }
    }

    // when a star's light is painted: in one go, or in two with other things in between
    public struct LightGoes
    {
        public int First, Last;             // render queues; First 0: it is all painted in the last
        public float Later;                 // how much of it is painted in the last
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
        // pole: the axis the star turns on. face, corona: how much of each shows, 0..1. dazzle: how much its own light burns its face out.
        // face 0: its light alone, as for a star whose ball something else draws.
        // False if there is nothing this can draw: no face where one is wanted, no size, or the camera inside the star.
        public static bool Fill(StarUniforms u, Vec3d centre, Vec3d north, Vec3d pole, double radius, GlowStyle s, Rgba colour,
                                double seconds, float face, float corona, double dazzle = 0)
        {
            double distance = centre.Length;
            if (!(radius > 0) || !(distance > radius * 1.02) || double.IsInfinity(distance)) return false;
            if (!(face > 0) && !(corona > 0) || face > 0 && s.Surface == SkySurface.None) return false;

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
            Set(u.Tint, s.TintR * s.CoolR, s.TintG * s.CoolG, s.TintB * s.CoolB, s.Surface);
            Set(u.Shape, radii, time, 2 * Math.PI * (seconds * s.SurfaceTurn % 1.0), s.Seed % 97);
            Set(u.Face, s.LimbDarkening, s.Heat, s.Lumpy, Math.Max(0, Math.Min(1, face)));
            Set(u.Corona, s.Reach, s.Streamers, s.Uneven, Math.Max(0, Math.Min(1, corona)));
            Set(u.Motion, s.Flow, 0, SkyCorona.Lag(s, axis, u.Toward), SkyCorona.Breath(s, seconds));
            Set(u.Skins, s.Rays, s.Wisps, s.Bloom, s.Fringe);
            Set(u.Grain, s.Grain, s.Lanes, s.Blotch, s.Stretch);
            Set(u.Marks, Math.Sin(s.Belt), s.BeltLight, s.Cap, s.Patchy);
            u.Shear = (float)(s.SurfaceTurn * s.Shear);
            Set(u.Veil, s.VeilReach, s.Veil, s.VeilGrain, s.VeilSpeed);
            Set(u.Spun, s.Flat, s.Poles, s.Waves, s.Exposed(dazzle));
            bool drawn = s.Pull > 0 && s.PulledTo.Length > 0.5;
            Vec3d to = drawn ? s.PulledTo.Normalized : new Vec3d(0, 0, 0);
            Set(u.Pull, Vec3d.Dot(to, u.Right), Vec3d.Dot(to, u.Up), Vec3d.Dot(to, u.Toward), drawn ? s.Pull : 0);
            Spots(u, s, seconds);
            return true;
        }

        // The same groups, in the same places, that SkySurface.Spots draws and the arches of gas stand on.
        static void Spots(StarUniforms u, GlowStyle s, double seconds)
        {
            u.SpotCount = 0;
            for (int g = 0; g < SkySurface.SpotGroups(s) && u.SpotCount < StarUniforms.MostSpots; g++)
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

        // Which of a few places, drawn one after another, each star's square goes in: the farthest first, so that a corona
        // lies over the stars behind it. The farthest share the first place where there are more stars than places.
        public static void Order(double[] away, int count, int places, int[] place)
        {
            for (int i = 0; i < count; i++)
            {
                int nearer = 0;
                for (int j = 0; j < count; j++) if (IsNearer(away, j, i)) nearer++;
                place[i] = Math.Max(0, Math.Min(count, places) - 1 - nearer);
            }
        }

        // (of two that are equally far off, the later one)
        static bool IsNearer(double[] away, int one, int other)
        {
            return away[one] < away[other] || (away[one] == away[other] && one > other);
        }

        // The light of a star lies over the one behind it in line: over its gas and its face, and dims both. But of two that stand about as
        // far off as each other now the one is the nearer and now the other, twice in every round of a close pair, and what had been dimmed
        // would change in one blow. So there the light goes under the other's gas and face, and as its star comes nearer it moves over them
        // bit by bit: part of it is painted in a first go, before them, and the rest in its own place. From .. to is how much nearer it is, in
        // the radii of both together: about where the pair comes to touch, as one sees it. No wider: two goes take twice the work of one.
        const double GoesOverFrom = 0.9, GoesOverTo = 1.35;

        public static void Goes(double[] away, double[] radius, bool[] faced, int count, int[] place, LightGoes[] goes)
        {
            for (int i = 0; i < count; i++)
            {
                goes[i] = new LightGoes { Last = StarOrder.Light(place[i]), Later = 1 };
                int behind = -1;                    // the star just behind it
                for (int j = 0; j < count; j++)
                    if (IsNearer(away, i, j) && (behind < 0 || IsNearer(away, j, behind))) behind = j;
                if (behind < 0 || place[behind] == place[i] || !faced[i] || !faced[behind]) continue;
                double over = SkyShapes.Smooth(GoesOverFrom, GoesOverTo, (away[behind] - away[i]) / (radius[i] + radius[behind]));
                int under = StarOrder.Light(place[i] - 1);
                if (over < 0.001) goes[i].Last = under;
                else if (over < 0.999)
                {
                    goes[i].First = under;
                    goes[i].Later = (float)over;
                }
            }
        }

        // Others hide what is behind a star by the depth on the screen: a black hole's disk, lenses, the air of worlds. It leaves its own
        // out to the edge of its face, which reaches past the game's ball, by drawing the square once more at its far side: there nothing
        // before the star is cut off. How many times as far off as it stands that is, reach being the farthest anything is drawn (in
        // scaled units). 0 for none: past that all stands at one distance; and round a ball that others draw there is no face.
        public static double Behind(StarUniforms u, double reach)
        {
            double away = u.Shape[0], stands = Corner(u, 3, FaceTan(u)).Length / SkyMath.MetresPerScaledUnit;
            double times = (away + 1) / (away - 1.02);
            if (!(u.Face[3] > 0) || !(u.Depth / SkyMath.MetresPerScaledUnit * times < reach)) return 0;
            return times * Math.Max(1, stands / reach);         // (its corners may be past it: the whole square is pulled in then)
        }

        // How far from a star's middle, in its radii, its face ends on the side on which a line of sight passes it: the middle of its soft edge.
        // Worked out as "covering" in the shader has it, with the bulges of a swollen star and the wind of a blazing one at their mean. For what is laid
        // over the whole picture, and has to know by itself whether the star is in its way. centre, direction: from the camera.
        public static double Edge(GlowStyle s, Vec3d centre, double radius, Vec3d pole, Vec3d direction)
        {
            Vec3d toward = centre.Normalized, aside = (direction - toward * Vec3d.Dot(direction, toward)).Normalized;
            double up = Vec3d.Dot(aside, pole.Normalized), most = Math.Max(1, 0.975 * centre.Length / radius);
            double drawn = s.Pull > 0 && s.PulledTo.Length > 0.5 ? s.Pull * StarBuild.Drawn(Vec3d.Dot(aside, s.PulledTo.Normalized)) : 0;
            double edge = Math.Min(1 + s.Flat * (1 - up * up) + drawn + 0.5 * s.Lumpy, (1 + most) / 2);
            return s.Veil > 0 ? edge + 0.75 * Math.Min(0.21 * Math.Min(1, s.Veil), (most - edge) / 1.48) : edge;
        }

        // Half the size, as a tangent, of the square that its face needs: out to where the soft edge of its farthest bulge ends, and some pixels of a
        // coarse picture more. All that is worked out for a face, and again for its depth, would otherwise be worked out for the whole wide square of
        // its light, which from near by is the whole view.
        public static double FaceTan(StarUniforms u)
        {
            double farthest = 1.022 + u.Spun[0] + u.Pull[3] + Math.Max(0, u.Face[2]) + 0.32 * Math.Max(0, Math.Min(1, u.Veil[1])), sine = Math.Min(0.999, farthest / u.Shape[0]);
            return Math.Min(u.Tan, sine / Math.Sqrt(1 - sine * sine) + 0.02);
        }

        // A square's corners from the camera, in metres: 0 bottom left, 1 bottom right, 2 top left, 3 top right. tan: half its size (the light's
        // needs u.Tan, the face's FaceTan).
        public static Vec3d Corner(StarUniforms u, int i, double tan)
        {
            double x = (i % 2 == 0 ? -1 : 1) * tan, y = (i < 2 ? -1 : 1) * tan;
            return (u.Toward + u.Right * x + u.Up * y) * u.Depth;
        }
    }
}
