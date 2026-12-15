using System;

// The unnamed stars round the black hole: a galaxy's nucleus has millions, so the sky there should be crowded with
// them. A few thousand points at fixed places, seen with parallax as you cross the system. Engine-free.
namespace PhoenixSky
{
    public class StarField
    {
        public const int Count = 9000;
        const double Inner = 150, Outer = 16000;        // the cluster, in horizon radii

        struct Star
        {
            public Vec3d At;                // from the black hole: x across, y up the jets, z away from Kerbol
            public double Magnitude;        // log10 of its luminosity in Suns
            public Rgba Colour;
        }

        readonly Star[] stars = new Star[Count];

        public StarField(double horizonRadius, int seed)
        {
            for (int i = 0; i < Count; i++)
            {
                // radius spread evenly in its logarithm, so the stars crowd towards the middle
                double r = horizonRadius * Inner * Math.Pow(Outer / Inner, Math.Pow(SkyNoise.Hash(seed, i * 5), 0.85));
                double height = SkyNoise.Hash(seed, i * 5 + 1) * 2 - 1, round = SkyNoise.Hash(seed, i * 5 + 2) * 2 * Math.PI;
                double flat = Math.Sqrt(1 - height * height);
                Star s = new Star();
                s.At = new Vec3d(flat * Math.Cos(round) * r, height * r * 0.65, flat * Math.Sin(round) * r);     // a little squashed
                double rare = SkyNoise.Hash(seed, i * 5 + 3);
                s.Magnitude = -0.5 + 4.8 * rare * rare * rare * rare * rare;
                double kind = SkyNoise.Hash(seed, i * 5 + 4);
                // mostly old orange and red stars, as in any galaxy's heart, with a scatter of young blue ones
                s.Colour = kind < 0.50 ? new Rgba(1f, 0.78f, 0.52f, 1f) : kind < 0.70 ? new Rgba(1f, 0.58f, 0.40f, 1f)
                         : kind < 0.87 ? new Rgba(1f, 0.95f, 0.86f, 1f) : new Rgba(0.70f, 0.81f, 1f, 1f);
                stars[i] = s;
            }
        }

        // eye: the camera from the black hole, in the cluster's frame. Positions come out from the camera, same frame.
        // shadow: the radius round the hole that nothing behind it shines through.
        public void Draw(ISkyMesh mesh, Vec3d eye, double shadow, float strength)
        {
            if (!(strength > 0) || eye.IsBad) return;
            double toHole = eye.Length;
            double hidden = toHole > shadow ? Math.Asin(shadow / toHole) : Math.PI / 2;
            // a star takes the width of a few pixels to slide behind the edge
            const double Slide = 0.003;
            double edge = Math.Cos(hidden), clear = Math.Cos(hidden + Slide);
            Vec3d inward = eye.Normalized * -1, up0 = new Vec3d(0, 1, 0), other = new Vec3d(1, 0, 0);
            for (int i = 0; i < Count; i++)
            {
                Vec3d p = stars[i].At - eye;
                double d = p.Length;
                if (!(d > 0)) continue;
                Vec3d view = p * (1 / d);
                double near = d > toHole ? Vec3d.Dot(view, inward) : -1;
                if (near > edge) continue;
                // how bright it looks from here: 0 is one Sun at 2e16 m
                double bright = stars[i].Magnitude - 2 * Math.Log10(d / 2e16);
                double light = Math.Max(0.2, Math.Min(1.0, 0.68 + 0.2 * bright)) * strength;
                if (near > clear) light *= SkyShapes.Smooth(hidden, hidden + Slide, Math.Acos(near));
                // As the whole crowd fades the faint ones go first. Dropped all at one moment they would be missed: there
                // are thousands of them, and most lie round the middle.
                light *= SkyShapes.Smooth(0.01, 0.05, light);
                if (!(light > 0.0005)) continue;
                double half = 0.0019 * Math.Max(0.7, Math.Min(2.15, 1 + 0.24 * bright)) * d;
                Vec3d right = Vec3d.Cross(view, Math.Abs(view.y) < 0.99 ? up0 : other).Normalized;
                Vec3d up = Vec3d.Cross(right, view);
                Rgba c = stars[i].Colour;
                c.a = (float)light;
                SkyShapes.Billboard(mesh, p, right * half, up * half, c);
            }
        }
    }
}
