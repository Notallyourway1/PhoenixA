using System;
using System.Collections.Generic;

// Everything the sky draws around the black hole (galaxy glow, filaments, jets, core, stand-in disk),
// built as plain geometry in camera-relative metres. No engine types, so tests can look at the shapes
// from any camera position and the preview tool can draw them to a picture.
namespace PhoenixSky
{
    public struct Rgba
    {
        public float r, g, b, a;
        public Rgba(float r, float g, float b, float a) { this.r = r; this.g = g; this.b = b; this.a = a; }

        public static Rgba Lerp(Rgba x, Rgba y, float t)
        {
            t = Math.Max(0f, Math.Min(1f, t));
            return new Rgba(x.r + (y.r - x.r) * t, x.g + (y.g - x.g) * t, x.b + (y.b - x.b) * t, x.a + (y.a - x.a) * t);
        }
    }

    // Where shapes put their vertices. Positions are metres from the camera.
    public interface ISkyMesh
    {
        int Add(Vec3d fromCameraMetres, float u, float v, Rgba colour);
        // a-b is one end, c-d the other, with a and c on the same side
        void Quad(int a, int b, int c, int d);
    }

    public class SkyLook
    {
        public double HorizonRadius = 2.954e13, NorthJet = 4.011e19, SouthJet = 6.171e19;
        public double GalaxyRadius = 1.697e20, FilamentLength = 9e19, Opening = 0.018, Wobble = 0.035;
        public float JetLight = 1f, LobeLight = 1f, GalaxyLight = 1f, CoreLight = 1f;
        public double Collimation = 2.954e17;     // where the jet's parabola becomes a cone: 10,000 horizon radii
        public double NearHandover = 0;           // another renderer draws the jet out to this distance (0: none does)
        public bool Lobes = true;                 // radio lobes at the ends: a galaxy's jets have them, a small hole's not
        public double ThinAngle = 1;              // scales the least width a jet is drawn at, so a tiny one is not a blob
    }

    public class SkyLayers
    {
        public ISkyMesh Halo, Filaments, Lobes, HotSpots, DiskFar, Arc, Shadow, Ring, DiskNear, JetGlow, JetCore, Core;
        public ISkyMesh Spikes, Glints;      // star sprites: diffraction spikes, and the soft body of a star
        public ISkyMesh GalaxyArt, Sparks;   // the far galaxy's textured body and its globular clusters
    }

    public class SkyShapes
    {
        public const double ShadowRadii = 2.598;      // apparent shadow of a non-spinning hole, in horizon radii
        public const double DiskInnerRadii = 3, DiskOuterRadii = 50, LensRadii = 62;

        readonly SkyLook look;
        readonly List<JetSample> northShape, southShape;
        // what never changes along one point of a jet's thread: worked out once, not every frame
        struct ThreadPoint
        {
            public double Along, Across, Reach, Width;      // up the jet, sideways, radius of the winding, half-width
            public double Cos, Sin, PatchCos, PatchSin;     // where its winding and its patchiness start
            public Rgba Colour;                             // alpha: the part that does not change
        }

        const float Faint = 1f / 255;                       // dimmer than this does not show on screen
        const int JetSegments = 64;
        readonly ThreadPoint[][] northThreads, southThreads;
        readonly Vec3d[] strandPoints = new Vec3d[StrandSamples];
        readonly float[] strandAlpha = new float[StrandSamples];
        readonly float[] sideOn = new float[JetSegments + 1];

        public SkyShapes(SkyLook look)
        {
            this.look = look;
            // jet shapes are built once in a local frame: y along the jet, x sideways
            Vec3d up = new Vec3d(0, 1, 0), sideways = new Vec3d(1, 0, 0);
            double start = DiskInnerRadii * look.HorizonRadius;
            northShape = SkyMath.BuildJet(up, sideways, start, look.NorthJet, JetSegments, look.Opening, look.Wobble, look.Collimation);
            southShape = SkyMath.BuildJet(up, sideways, start, look.SouthJet, JetSegments, look.Opening, look.Wobble, look.Collimation);
            northThreads = BuildThreads(look.NorthJet);
            southThreads = BuildThreads(look.SouthJet);
        }

        public static void Billboard(ISkyMesh m, Vec3d centre, Vec3d halfU, Vec3d halfV, Rgba colour)
        {
            int a = m.Add(centre - halfU - halfV, 0f, 0f, colour);
            int b = m.Add(centre + halfU - halfV, 1f, 0f, colour);
            int c = m.Add(centre - halfU + halfV, 0f, 1f, colour);
            int d = m.Add(centre + halfU + halfV, 1f, 1f, colour);
            m.Quad(a, b, c, d);
        }

        static float Clamp01(float v) { return Math.Max(0f, Math.Min(1f, v)); }

        // A star: a soft round body, and for bright ones a sprite with long diffraction spikes. Angles are half-sizes.
        public static void StarSprite(SkyLayers layers, Vec3d centre, Vec3d right, Vec3d up, double glowAngle,
                                      double spikeAngle, Rgba colour, float strength)
        {
            double distance = centre.Length;
            double g = glowAngle * distance;
            Rgba body = colour;
            body.a = Clamp01(0.85f * strength);
            Billboard(layers.Glints, centre, right * g, up * g, body);
            if (spikeAngle > 0)
            {
                double s = spikeAngle * distance;
                Rgba spike = Rgba.Lerp(colour, new Rgba(1f, 1f, 1f, 1f), 0.35f);
                spike.a = Clamp01(0.9f * strength);
                Billboard(layers.Spikes, centre, right * s, up * s, spike);
            }
        }

        public static Rgba Mix(Rgba a, Rgba b, double t)
        {
            return Rgba.Lerp(a, b, (float)t);
        }

        // 0 at "from", 1 at "to", smooth in between
        public static double Smooth(double from, double to, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        // Widest a ribbon may look, as the half-angle it covers on screen. A camera inside the nucleus can be
        // almost touching a ribbon that is thin from Kerbin; without a limit it fills the screen like a sheet.
        public const double FilamentMaxAngle = 0.09, JetGlowMaxAngle = 0.09, JetCoreMaxAngle = 0.025;

        // The two edges of a ribbon at point p (metres from the camera), turned to face the camera.
        // halfWidth is the real half-width; minAngle keeps it visible from far away, maxAngle keeps it tame up close.
        public static void RibbonEdges(Vec3d p, Vec3d tangent, double halfWidth, double minAngle, double maxAngle,
                                       out Vec3d left, out Vec3d right)
        {
            Vec3d none = new Vec3d();
            RibbonEdges(p, tangent, halfWidth, minAngle, maxAngle, ref none, out left, out right);
        }

        // previousSide is the unit width direction of the cross-section before this one (zero for the first). Where the
        // ribbon points straight at the camera the direction that faces the camera flips to the opposite side; keeping
        // each cross-section on the same side as the last stops the strip folding into a bow-tie there. It is updated.
        public static void RibbonEdges(Vec3d p, Vec3d tangent, double halfWidth, double minAngle, double maxAngle,
                                       ref Vec3d previousSide, out Vec3d left, out Vec3d right)
        {
            double distance = p.Length;
            double w = Math.Max(halfWidth, minAngle * distance);
            w = Math.Min(w, maxAngle * distance);
            Vec3d side = SkyMath.RibbonSide(p, tangent);
            if (previousSide.Length > 0.5 && Vec3d.Dot(side, previousSide) < 0) side = side * -1;
            previousSide = side;
            Vec3d n = side * w;
            left = p - n;
            right = p + n;
        }

        // Half-width of a filament at "along" (0 at the black hole, 1 at the far tip) and "tip" (0..1 over the
        // samples). It fans out from nothing: a filament that starts wide at the hole is a sheet from inside.
        public static double FilamentHalfWidth(double length, double along, double tip)
        {
            return length * 0.035 * (1 - 0.65 * tip) * Smooth(0, 0.25, along);
        }

        // two unit vectors square to the view direction, the second leaning towards "hint"
        public static void Facing(Vec3d view, Vec3d hint, out Vec3d right, out Vec3d up)
        {
            right = SkyMath.RibbonSide(view, hint);
            up = Vec3d.Cross(view.Normalized, right).Normalized;
            if (Vec3d.Dot(up, hint) < 0) up = up * -1;
        }

        public void Galaxy(SkyLayers layers, Vec3d hole, Vec3d axis, Vec3d side, float strength)
        {
            Vec3d right, up;
            Facing(hole, axis, out right, out up);
            // elliptical, tilted a little off the jet axis
            Vec3d major = (right * 0.42 + up * 0.91).Normalized;
            Vec3d minor = Vec3d.Cross(hole.Normalized, major).Normalized;
            // On the way out of the nucleus it is drawn nearer than it is: no larger on the screen than from far off, or
            // the camera sits inside its picture and the whole sky turns flat brown.
            double r = Math.Min(look.GalaxyRadius, hole.Length / 1.7);
            float k = look.GalaxyLight * strength;
            Billboard(layers.Halo, hole, minor * (r * 0.72), major * r, new Rgba(1f, 0.82f, 0.62f, 0.09f * k));
            Billboard(layers.Halo, hole, minor * (r * 0.30), major * (r * 0.42), new Rgba(1f, 0.86f, 0.66f, 0.13f * k));
            Billboard(layers.Halo, hole, minor * (r * 0.07), major * (r * 0.09), new Rgba(1f, 0.93f, 0.82f, 0.40f * k));
            if (!(k > 0)) return;
            if (layers.GalaxyArt != null)
            {
                // the body, in two layers turned against each other so it does not look like one flat picture
                Billboard(layers.GalaxyArt, hole, minor * (r * 0.66), major * (r * 0.95), new Rgba(1f, 0.86f, 0.68f, Clamp01(0.52f * k)));
                Vec3d turnedMajor = (major * 0.94 + minor * 0.34).Normalized, turnedMinor = Vec3d.Cross(hole.Normalized, turnedMajor).Normalized;
                Billboard(layers.GalaxyArt, hole, turnedMinor * (r * 0.42), turnedMajor * (r * 0.56), new Rgba(0.86f, 0.84f, 0.95f, Clamp01(0.22f * k)));
                // the other galaxies of its cluster
                for (int i = 0; i < Companions; i++)
                {
                    double angle = SkyNoise.Hash(501, i * 6) * 2 * Math.PI, reach = r * (0.95 + 0.95 * SkyNoise.Hash(501, i * 6 + 1));
                    Vec3d at = hole + (right * Math.Cos(angle) + up * Math.Sin(angle)) * reach;
                    double lean = SkyNoise.Hash(501, i * 6 + 2) * 2 * Math.PI;
                    Vec3d a = right * Math.Cos(lean) + up * Math.Sin(lean), b = up * Math.Cos(lean) - right * Math.Sin(lean);
                    double size = r * (0.025 + 0.075 * Math.Pow(SkyNoise.Hash(501, i * 6 + 3), 2));
                    Rgba c = SkyNoise.Hash(501, i * 6 + 4) < 0.7 ? new Rgba(1f, 0.82f, 0.64f, 1f) : new Rgba(0.72f, 0.82f, 1f, 1f);
                    c.a = Clamp01((0.3f + 0.35f * (float)SkyNoise.Hash(501, i * 6 + 5)) * k);
                    Billboard(layers.GalaxyArt, at, a * size, b * (size * (0.4 + 0.6 * SkyNoise.Hash(502, i))), c);
                }
            }
            if (layers.Sparks != null)
            {
                // globular clusters swarm round such a galaxy by the thousand: the brightest few hundred
                for (int i = 0; i < Globulars; i++)
                {
                    double u = SkyNoise.Hash(601, i * 4), reach = r * (0.04 + 0.96 * u * Math.Sqrt(u));
                    double angle = SkyNoise.Hash(601, i * 4 + 1) * 2 * Math.PI;
                    Vec3d at = hole + minor * (Math.Cos(angle) * reach * 0.72) + major * (Math.Sin(angle) * reach)
                               + hole.Normalized * ((SkyNoise.Hash(601, i * 4 + 2) - 0.5) * reach * 0.6);
                    double glimmer = SkyNoise.Hash(601, i * 4 + 3);
                    Rgba c = glimmer > 0.8 ? new Rgba(0.75f, 0.84f, 1f, 1f) : new Rgba(1f, 0.87f, 0.68f, 1f);
                    c.a = Clamp01((float)(0.25 + 0.45 * glimmer * glimmer) * k);
                    double half = at.Length * (0.0009 + 0.0009 * glimmer * glimmer);
                    Vec3d a, b;
                    Facing(at, axis, out a, out b);
                    Billboard(layers.Sparks, at, a * half, b * half, c);
                }
            }
        }

        const int Companions = 14, Globulars = 420;

        // from inside, the millions of stars too faint to show one by one: a soft light that thickens towards the hole
        public void Nucleus(SkyLayers layers, Vec3d hole, Vec3d axis, float strength)
        {
            if (!(strength > 0)) return;
            Vec3d right, up;
            Facing(hole, axis, out right, out up);
            // never so wide that it covers the whole view: that is a brown fog, not a thickening of stars
            double r = Math.Min(2200 * look.HorizonRadius, 0.15 * hole.Length);
            Billboard(layers.Halo, hole, right * (r * 3.2), up * (r * 2.1), new Rgba(1f, 0.76f, 0.54f, Clamp01(0.060f * look.GalaxyLight * strength)));
            Billboard(layers.Halo, hole, right * r, up * (r * 0.7), new Rgba(1f, 0.84f, 0.62f, Clamp01(0.090f * look.GalaxyLight * strength)));
        }

        // star-forming filaments: mostly northwards, as observed
        static readonly double[,] FilamentShapes =
        {
            // heading (degrees from the side axis), length share, depth, curl
            { 78, 1.00, 0.10, 0.28 }, { 104, 0.78, -0.18, -0.35 }, { 58, 0.55, 0.22, -0.22 },
            { 128, 0.46, 0.05, 0.40 }, { 262, 0.40, -0.12, 0.30 }, { 310, 0.30, 0.15, -0.45 }
        };

        public void Filaments(SkyLayers layers, Vec3d hole, Vec3d axis, Vec3d side, Vec3d depth, float day)
        {
            // A chain of round, camera-facing puffs of gas rather than a ribbon: a ribbon has a width direction, and where
            // a filament points at the camera that direction is undefined, so ribbons turned into pink bow-ties and
            // triangles. A round puff looks the same from every side.
            ISkyMesh mesh = layers.Filaments;
            const int Puffs = 36;
            for (int f = 0; f < FilamentShapes.GetLength(0); f++)
            {
                double a = FilamentShapes[f, 0] * Math.PI / 180;
                Vec3d heading = side * Math.Cos(a) + axis * Math.Sin(a) + depth * FilamentShapes[f, 2];
                Vec3d curl = (side * -Math.Sin(a) + axis * Math.Cos(a)) * FilamentShapes[f, 3];
                double length = look.FilamentLength * FilamentShapes[f, 1];
                for (int i = 0; i <= Puffs; i++)
                {
                    double s = (double)i / Puffs;
                    double along = 0.02 + s * 0.98;
                    Vec3d p = hole + (heading * along + curl * (along * along)) * length;
                    double distance = p.Length;
                    double radius = Math.Min(Math.Max(FilamentHalfWidth(length, along, s), 0.0012 * distance), FilamentMaxAngle * distance);
                    Vec3d right, up;
                    Facing(p, axis, out right, out up);
                    // each puff turned by its own angle, so the cloud texture does not repeat in a line
                    double turn = f * 2.1 + i * 2.399963;
                    Vec3d across = right * Math.Cos(turn) + up * Math.Sin(turn), along2 = up * Math.Cos(turn) - right * Math.Sin(turn);
                    Rgba c = Rgba.Lerp(new Rgba(1f, 0.45f, 0.55f, 1f), new Rgba(0.42f, 0.62f, 1f, 1f), (float)s * 2.2f);
                    c.a = 0.16f * (float)(1 - 0.8 * s) * look.GalaxyLight * day;
                    Billboard(mesh, p, across * radius, along2 * radius, c);
                }
            }
        }

        // "front", if given, takes the jet on the camera's side of the disk: nothing of that one can be behind the disk,
        // so it may be drawn over a renderer that paints its disk over the finished picture.
        public void Jets(SkyLayers layers, Vec3d hole, Vec3d toward, Vec3d axis, Vec3d side, double seconds, float day,
                         SkyLayers front = null)
        {
            bool northNear = Vec3d.Dot(axis, toward) < 0;           // "toward" runs from the camera to the hole
            SkyLayers north = front != null && northNear ? front : layers, south = front != null && !northNear ? front : layers;
            Jet(north, northShape, northThreads, hole, toward, axis, side, look.NorthJet, seconds, day);
            Jet(south, southShape, southThreads, hole, toward, axis * -1, side * -1, look.SouthJet, seconds, day);
        }

        // jets age like real ones: blue-white where they are launched, violet by the far end
        static readonly Rgba GlowYoung = new Rgba(0.52f, 0.72f, 1f, 1f), GlowOld = new Rgba(0.84f, 0.50f, 0.98f, 1f);
        static readonly Rgba WispYoung = new Rgba(0.34f, 0.52f, 1f, 1f);
        static readonly Rgba CoreYoung = new Rgba(0.92f, 0.97f, 1f, 1f), CoreOld = new Rgba(0.84f, 0.72f, 1f, 1f);
        static readonly Rgba StrandYoung = new Rgba(0.55f, 0.82f, 1f, 1f), StrandOld = new Rgba(0.80f, 0.60f, 1f, 1f);
        const int Knots = 6, StrandSamples = 160;
        const float ThreadV = 0.63f;                // the row of the spine texture a thread takes its cross-section from
        const double ThreadWidth = 0.16;            // half-width of a thread, as a share of the jet's

        // the share of its length over which a jet fades out at the end: long where no lobe sits over the tip
        float TipFade { get { return look.Lobes ? 0.12f : 0.5f; } }

        // how far a texture has slid outwards, in tiles
        static float Drift(double seconds, double tilesPerSecond) { return (float)(seconds * tilesPerSecond % 1.0); }

        void Jet(SkyLayers layers, List<JetSample> shape, ThreadPoint[][] threads, Vec3d hole, Vec3d toward, Vec3d axis, Vec3d side,
                 double length, double seconds, float day)
        {
            // Doppler beaming: the fast spine strongly favours whichever jet points at you, the slower sheath less
            double facing = -Vec3d.Dot(axis, toward);
            float spine = (float)SkyMath.JetDoppler(facing, 0.75), sheath = (float)SkyMath.JetDoppler(facing, 0.4);
            // how side-on the jet is at each sample: the same for every skin, so worked out once
            for (int i = 0; i < shape.Count; i++) sideOn[i] = AcrossView(shape, i, hole, axis, side);
            // three skins sliding past each other at their own speeds and scales: the pattern never visibly repeats
            Strip(layers.JetGlow, shape, hole, axis, side, 1.9, 0.003 * look.ThinAngle, JetGlowMaxAngle, GlowYoung, GlowOld,
                  0.42f * sheath, 1.1, Drift(seconds, 0.035), day);
            Strip(layers.JetGlow, shape, hole, axis, side, 3.0, 0.005 * look.ThinAngle, JetGlowMaxAngle, WispYoung, GlowOld,
                  0.13f * sheath, 0.7, Drift(seconds, 0.015) + 0.37f, day);
            Strip(layers.JetCore, shape, hole, axis, side, 1.05, 0.0014 * look.ThinAngle, JetCoreMaxAngle, CoreYoung, CoreOld,
                  0.95f * spine, 1.7, Drift(seconds, 0.09), day);
            Haze(layers.HotSpots, shape, hole, axis, side, sheath, day);
            Threads(layers.JetCore, threads, hole, axis, side, spine, seconds, day);
            KnotsAndShocks(layers.HotSpots, hole, axis, side, length, spine, seconds, day);
            if (!look.Lobes) return;

            // radio lobe near the end, with a hot spot where the jet strikes
            JetSample end = shape[shape.Count - 5];
            Vec3d centre = hole + axis * end.Offset.y + side * end.Offset.x;
            Vec3d right, up;
            Facing(centre, axis, out right, out up);
            double r = length * 0.30;
            float k = look.LobeLight * day;
            Billboard(layers.Lobes, centre, right * (r * 0.78), up * r, new Rgba(1f, 0.52f, 0.30f, Clamp01(0.34f * k)));
            Billboard(layers.Lobes, centre, up * (r * 0.55), right * (r * 0.5), new Rgba(0.75f, 0.42f, 1f, Clamp01(0.20f * k)));
            // the cocoon: gas that struck the end and flowed back, wrapping the outer half of the jet
            JetSample back = Along(length, length * 0.72);
            Vec3d cocoon = hole + axis * back.Offset.y + side * back.Offset.x;
            Facing(cocoon, axis, out right, out up);
            Billboard(layers.Lobes, cocoon, right * (length * 0.11), up * (length * 0.34), new Rgba(0.85f, 0.46f, 0.60f, Clamp01(0.11f * k)));
            JetSample tip = shape[shape.Count - 2];
            Vec3d spot = hole + axis * tip.Offset.y + side * tip.Offset.x;
            Facing(spot, axis, out right, out up);
            double h = Math.Max(length * 0.045, 0.004 * spot.Length);
            Billboard(layers.HotSpots, spot, right * h, up * h, new Rgba(0.9f, 0.85f, 1f, Clamp01(0.55f * sheath * k)));
        }

        // a point of the jet's centre line, in the local frame (y along it, x sideways)
        JetSample Along(double length, double d)
        {
            return SkyMath.JetAt(new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), DiskInnerRadii * look.HorizonRadius, length, d,
                                 look.Opening, look.Wobble, look.Collimation);
        }

        static Vec3d Point(JetSample s, Vec3d hole, Vec3d axis, Vec3d side) { return hole + axis * s.Offset.y + side * s.Offset.x; }

        // How side-on a ribbon is seen at a sample (SkyMath.SideOn), judged by the pieces either side of it as they are
        // drawn: where samples lie far apart those differ from the curve's own direction. 0 at a ribbon's two ends.
        static float AcrossView(Vec3d before, Vec3d p, Vec3d after)
        {
            return (float)Math.Min(SkyMath.SideOn(p - before, p + before), SkyMath.SideOn(after - p, after + p));
        }

        static float AcrossView(List<JetSample> shape, int i, Vec3d hole, Vec3d axis, Vec3d side)
        {
            return AcrossView(Point(shape[Math.Max(i - 1, 0)], hole, axis, side), Point(shape[i], hole, axis, side),
                              Point(shape[Math.Min(i + 1, shape.Count - 1)], hole, axis, side));
        }

        // The texture runs along the jet by the logarithm of the distance, so it has detail at every scale: near the hole
        // as much as thousands of light years out.
        void Strip(ISkyMesh layer, List<JetSample> shape, Vec3d hole, Vec3d axis, Vec3d side,
                   double widthScale, double minimumAngle, double maximumAngle, Rgba young, Rgba old, float alpha,
                   double tiles, float drift, float day)
        {
            double launch = DiskInnerRadii * look.HorizonRadius;
            int previous = -1;
            float lastAlpha = 0f;
            Vec3d keep = new Vec3d();
            for (int i = 0; i < shape.Count; i++)
            {
                JetSample s = shape[i];
                Vec3d p = hole + axis * s.Offset.y + side * s.Offset.x;
                Vec3d tangent = axis * s.Tangent.y + side * s.Tangent.x;
                Vec3d edgeA, edgeB;
                RibbonEdges(p, tangent, s.HalfWidth * widthScale, minimumAngle, maximumAngle, ref keep, out edgeA, out edgeB);
                // drawn narrow where it is launched and where it turns away end-on: a wide ribbon that covers almost no length
                // on screen ends in a flat cut edge
                float across = sideOn[i];
                double narrow = (0.3 + 0.7 * across) * Math.Min(1.0, 0.12 + i / 9.0);
                Vec3d middle = (edgeA + edgeB) * 0.5;
                edgeA = middle + (edgeA - middle) * narrow;
                edgeB = middle + (edgeB - middle) * narrow;
                float f = (float)s.Fraction;
                Rgba c = Mix(young, old, Smooth(0.05, 0.9, s.Fraction));
                // held to a width on screen, a ribbon seen from close would be a flat-sided pipe: dim it as it is squeezed
                double wanted = s.HalfWidth * widthScale, limit = maximumAngle * p.Length;
                c.a = Clamp01(alpha * look.JetLight) * (1f - 0.5f * f) * (wanted > limit ? (float)Math.Sqrt(limit / wanted) : 1f)
                    * Clamp01((1f - f) / TipFade) * Clamp01(i / 6f) * day * (float)SkyMath.Handover(s.Distance, look.NearHandover)
                    * across;
                float v = (float)(tiles * Math.Log(s.Distance / launch)) - drift;
                int left = layer.Add(edgeA, 0f, v, c);
                layer.Add(edgeB, 1f, v, c);
                // a piece with nothing to show still costs the graphics card
                if (previous >= 0 && (c.a >= Faint || lastAlpha >= Faint)) layer.Quad(previous, previous + 1, left, left + 1);
                lastAlpha = c.a;
                previous = left;
            }
        }

        // Soft round glows strung along the jet. A ribbon cannot be drawn end-on, and from inside the nucleus one looks
        // straight down the jets; round glows look right from anywhere, so they take over exactly as the ribbons fade.
        void Haze(ISkyMesh layer, List<JetSample> shape, Vec3d hole, Vec3d axis, Vec3d side, float boost, float day)
        {
            for (int i = 1; i < shape.Count; i++)
            {
                JetSample s = shape[i], before = shape[i - 1];
                Vec3d p = hole + axis * s.Offset.y + side * s.Offset.x;
                float endOn = 1f - sideOn[i];
                if (endOn <= 0f) continue;
                double distance = p.Length;
                double size = Math.Min(Math.Max(s.HalfWidth * 2.4, 0.004 * distance), 0.06 * distance);
                // the glows crowd together where the jet recedes: each gives less light there, so their sum stays even
                Vec3d q = hole + axis * before.Offset.y + side * before.Offset.x;
                double step = Vec3d.Cross(p.Normalized, q.Normalized).Length;
                float crowd = Math.Max(0.06f, Clamp01((float)(step * distance / (0.5 * size))));
                float f = (float)s.Fraction;
                Rgba c = Mix(GlowYoung, GlowOld, Smooth(0.05, 0.9, s.Fraction));
                c.a = Clamp01(0.30f * boost * look.JetLight) * endOn * crowd * (1f - 0.5f * f) * Clamp01((1f - f) / TipFade)
                    * Clamp01(i / 6f) * day * (float)SkyMath.Handover(s.Distance, look.NearHandover);
                Vec3d right, up;
                Facing(p, axis, out right, out up);
                Billboard(layer, p, right * size, up * size, c);
            }
        }

        // Faint filaments wound round the jet along its magnetic field: three at different pitches, each broken into
        // patches that drift, so they never read as a regular twisted pair.
        ThreadPoint[][] BuildThreads(double length)
        {
            double baseDistance = DiskInnerRadii * look.HorizonRadius;
            double span = Math.Log(length / baseDistance);
            ThreadPoint[][] threads = new ThreadPoint[3][];
            for (int strand = 0; strand < 3; strand++)
            {
                double pitch = strand == 0 ? 0.22 : strand == 1 ? 0.34 : 0.52;      // turns per e-fold of distance
                threads[strand] = new ThreadPoint[StrandSamples];
                for (int i = 0; i < StrandSamples; i++)
                {
                    double along = span * i / (StrandSamples - 1);
                    double d = baseDistance * Math.Exp(along);
                    JetSample s = Along(length, d);
                    double phase = 2 * Math.PI * pitch * along + strand * 2.1;
                    double patch = along * (1.9 + 0.7 * strand) + 4.1 * strand;
                    float f = (float)s.Fraction;
                    Rgba c = Mix(StrandYoung, StrandOld, Smooth(0.05, 0.9, s.Fraction));
                    c.a = (1f - 0.7f * f) * Clamp01((1f - f) / 0.15f) * Clamp01((i - 8) / 40f) * (float)SkyMath.Handover(d, look.NearHandover);
                    threads[strand][i] = new ThreadPoint
                    {
                        Along = s.Offset.y, Across = s.Offset.x, Reach = s.HalfWidth * (0.42 + 0.12 * strand), Width = s.HalfWidth * ThreadWidth,
                        Cos = Math.Cos(phase), Sin = Math.Sin(phase), PatchCos = Math.Cos(patch), PatchSin = Math.Sin(patch), Colour = c
                    };
                }
            }
            return threads;
        }

        void Threads(ISkyMesh layer, ThreadPoint[][] threads, Vec3d hole, Vec3d axis, Vec3d side, float boost, double seconds, float day)
        {
            Vec3d third = Vec3d.Cross(axis, side).Normalized;
            // the winding turns and the patches drift with time: one rotation turns every stored angle
            double ct = Math.Cos(seconds * 0.25), st = Math.Sin(seconds * 0.25);
            double cp = Math.Cos(seconds * 0.12), sp = Math.Sin(seconds * 0.12);
            float strength = Clamp01(0.34f * boost * look.JetLight) * day;
            for (int strand = 0; strand < threads.Length; strand++)
            {
                ThreadPoint[] t = threads[strand];
                Vec3d[] points = strandPoints;           // reused: this runs every frame, twice per jet
                float[] alpha = strandAlpha;
                for (int i = 0; i < StrandSamples; i++)
                {
                    double c = t[i].Cos * ct + t[i].Sin * st, s = t[i].Sin * ct - t[i].Cos * st;
                    points[i] = hole + axis * t[i].Along + side * (t[i].Across + c * t[i].Reach) + third * (s * t[i].Reach);
                    double patch = t[i].PatchSin * cp - t[i].PatchCos * sp;
                    alpha[i] = patch > 0 ? strength * t[i].Colour.a * (float)Math.Sqrt(patch) : 0f;
                }
                // threads fade as the jet's skin does: end-on they would draw as loops round the tip, and close to the camera
                // they would be left hanging as bare wires round a jet too wide to draw
                for (int i = 0; i < StrandSamples; i++)
                {
                    double wanted = t[i].Width / ThreadWidth * 1.9, limit = JetGlowMaxAngle * points[i].Length;
                    if (wanted > limit) alpha[i] *= (float)(limit / wanted);
                    // by the jet's direction as well as the thread's own: a winding seen down its axis is a stray ring
                    alpha[i] *= AcrossView(points[Math.Max(i - 1, 0)], points[i], points[Math.Min(i + 1, StrandSamples - 1)])
                              * (float)SkyMath.SideOn(axis, points[i]);
                }
                int previous = -1;
                Vec3d keep = new Vec3d();
                for (int i = 0; i < StrandSamples; i++)
                {
                    // the facing is followed all the way, shown or not, so a patch does not come back mirrored
                    Vec3d tangent = points[Math.Min(i + 1, StrandSamples - 1)] - points[Math.Max(i - 1, 0)];
                    Vec3d a, b;
                    RibbonEdges(points[i], tangent, t[i].Width, 0.0012, 0.012, ref keep, out a, out b);
                    // a ribbon only where it or a neighbour shows: a blank quad still costs the graphics card
                    if (alpha[i] < Faint && (i == 0 || alpha[i - 1] < Faint) && (i == StrandSamples - 1 || alpha[i + 1] < Faint))
                    {
                        previous = -1;
                        continue;
                    }
                    Rgba colour = t[i].Colour;
                    colour.a = alpha[i];
                    int left = layer.Add(a, 0f, ThreadV, colour);
                    layer.Add(b, 1f, ThreadV, colour);
                    if (previous >= 0) layer.Quad(previous, previous + 1, left, left + 1);
                    previous = left;
                }
            }
        }
        // Blobs of gas that fly outwards, drawn out along the jet; fixed shock spots where the flow is pinched; and the
        // glare where it is launched.
        void KnotsAndShocks(ISkyMesh layer, Vec3d hole, Vec3d axis, Vec3d side, double length, float boost, double seconds, float day)
        {
            double baseDistance = DiskInnerRadii * look.HorizonRadius;
            double span = Math.Log(length / baseDistance);
            for (int k = 0; k < Knots; k++)
            {
                double u = (k / (double)Knots + seconds * 0.012 + 0.07 * k * k) % 1.0;
                double d = baseDistance * Math.Exp(span * u);
                float a = Clamp01(0.7f * boost * look.JetLight * (float)Math.Pow(1 - u, 1.3) * (float)Smooth(0, 0.05, u)) * day;
                Spot(layer, hole, axis, side, length, d, 1.2, 0.004, 0.026, 2.2,
                     Mix(new Rgba(0.85f, 0.93f, 1f, 1f), new Rgba(0.85f, 0.65f, 1f, 1f), Smooth(0.05, 0.9, d / length)), a);
            }
            for (int shock = 0; shock < 3; shock++)
            {
                double d = look.Collimation * (shock == 0 ? 1.0 : shock == 1 ? 3.2 : 11.0);
                float a = d < 0.8 * length ? Clamp01(0.55f * boost * look.JetLight) * day : 0f;
                Spot(layer, hole, axis, side, length, Math.Min(d, 0.8 * length), 0.9, 0.0028, 0.016, 2.8, new Rgba(0.92f, 0.96f, 1f, 1f), a);
            }
            JetSample b0 = Along(length, baseDistance * 1.15);
            Vec3d pb = hole + axis * b0.Offset.y + side * b0.Offset.x;
            double flare = Math.Min(Math.Max(baseDistance * 0.55, 0.003 * pb.Length), 0.05 * pb.Length);
            Vec3d r2, u2;
            Facing(pb, axis, out r2, out u2);
            float glare = Clamp01(0.8f * boost * look.JetLight) * day * (float)SkyMath.Handover(baseDistance * 1.15, look.NearHandover);
            Billboard(layer, pb, r2 * flare, u2 * flare, new Rgba(0.9f, 0.95f, 1f, glare));
        }

        // one bright patch on the jet at distance d: its half-width follows the jet's, within screen angles, drawn out along it
        void Spot(ISkyMesh layer, Vec3d hole, Vec3d axis, Vec3d side, double length, double d, double widths,
                  double minimumAngle, double maximumAngle, double stretch, Rgba colour, float alpha)
        {
            JetSample s = Along(length, d);
            Vec3d p = hole + axis * s.Offset.y + side * s.Offset.x;
            double size = Math.Min(Math.Max(s.HalfWidth * widths, minimumAngle * p.Length), maximumAngle * p.Length);
            Vec3d right, up;
            Facing(p, axis, out right, out up);
            colour.a = alpha * (float)SkyMath.Handover(d, look.NearHandover);
            // drawn out along the jet only as far as the jet is seen from the side
            double drawnOut = 1 + (stretch - 1) * Vec3d.Cross(axis, p.Normalized).Length;
            Billboard(layer, p, right * size, up * (size * drawnOut), colour);
        }

        // from outside, the galactic nucleus is a brilliant point with diffraction spikes
        public void Core(SkyLayers layers, Vec3d hole, Vec3d axis, double distance, float strength)
        {
            Vec3d right, up;
            Facing(hole, axis, out right, out up);
            float k = look.CoreLight * strength;
            double tight = distance * 0.006, wide = distance * 0.03;
            Billboard(layers.Core, hole, right * wide, up * wide, new Rgba(1f, 0.78f, 0.55f, Clamp01(0.5f * k)));
            Billboard(layers.Core, hole, right * tight, up * tight, new Rgba(1f, 0.97f, 0.92f, Clamp01(k)));
            Billboard(layers.Core, hole, right * (tight * 0.6), up * (tight * 0.6), new Rgba(1f, 1f, 1f, Clamp01(k)));
            double spike = distance * 0.05;
            Billboard(layers.Spikes, hole, right * spike, up * spike, new Rgba(1f, 0.93f, 0.8f, Clamp01(0.9f * k)));
        }

        const int Around = 96;                      // slices round the stand-in's disk and rings
        static readonly double[] RingCos = Ring(false), RingSin = Ring(true);

        static double[] Ring(bool sine)
        {
            double[] values = new double[Around + 1];
            for (int i = 0; i <= Around; i++)
            {
                double angle = (double)i / Around * 2 * Math.PI;
                values[i] = sine ? Math.Sin(angle) : Math.Cos(angle);
            }
            return values;
        }

        // Drawn while the real black hole is beyond the far plane: flared disk, lensed arc, shadow, photon ring.
        public void StandIn(SkyLayers layers, Vec3d hole, Vec3d toward, Vec3d axis, Vec3d side, double seconds, float day)
        {
            const int Rings = 6;
            double rs = look.HorizonRadius;
            Vec3d e1 = side, e2 = Vec3d.Cross(axis, side).Normalized;
            float spin = (float)(seconds * 0.003 % 1.0);

            // two surfaces a little above and below the plane, so it still shows when seen edge-on
            for (int face = -1; face <= 1; face += 2)
            {
                for (int a = 0; a < Around; a++)
                {
                    double mid = (a + 0.5) / Around * 2 * Math.PI;
                    bool near = Vec3d.Dot(e1 * Math.Cos(mid) + e2 * Math.Sin(mid), toward) < 0;
                    ISkyMesh layer = near ? layers.DiskNear : layers.DiskFar;
                    int previous = -1;
                    for (int r = 0; r <= Rings; r++)
                    {
                        double share = (double)r / Rings;
                        double reach = (DiskInnerRadii + (DiskOuterRadii - DiskInnerRadii) * share) * rs;
                        int first = -1;
                        for (int end = 0; end < 2; end++)
                        {
                            Vec3d outward = e1 * RingCos[a + end] + e2 * RingSin[a + end];
                            Vec3d p = hole + outward * reach + axis * (face * 0.035 * reach);
                            Vec3d motion = e2 * RingCos[a + end] - e1 * RingSin[a + end];
                            float boost = (float)SkyMath.Beaming(-Vec3d.Dot(motion, p.Normalized), 0.35);
                            Rgba c = new Rgba(1f, 1f, 1f, Clamp01(0.55f * boost * day));
                            int index = layer.Add(p, (float)(a + end) / Around * 3f + spin, (float)share, c);
                            if (end == 0) first = index;
                        }
                        if (previous >= 0) layer.Quad(previous, previous + 1, first, first + 1);
                        previous = first;
                    }
                }
            }

            Vec3d right, up;
            Facing(hole, axis, out right, out up);
            // a soft glow of heated gas behind the hole (drawn first, so the shadow cuts a clean hole in it)
            Billboard(layers.Halo, hole, right * (16 * rs), up * (16 * rs), new Rgba(1f, 0.72f, 0.42f, Clamp01(0.22f * day)));
            Billboard(layers.Halo, hole, right * (7 * rs), up * (7 * rs), new Rgba(1f, 0.85f, 0.60f, Clamp01(0.30f * day)));

            // light from the far side of the disk bent over and under the hole
            Annulus(layers.Shadow, hole, right, up, 0, ShadowRadii * rs, delegate { return new Rgba(0f, 0f, 0f, 1f); },
                    delegate { return new Rgba(0f, 0f, 0f, 1f); }, 0f);
            // the photon ring: thin and bright
            Annulus(layers.Ring, hole, right, up, ShadowRadii * rs, 2.85 * rs,
                    delegate { return new Rgba(1f, 0.90f, 0.70f, Clamp01(1.0f * day)); },
                    delegate { return new Rgba(1f, 0.72f, 0.42f, Clamp01(0.30f * day)); }, 0f);
            // the lensed image of the disk, carrying the disk's own streaks: brightest over the poles, and on the side turning towards us
            Annulus(layers.Arc, hole, right, up, 2.85 * rs, 7.5 * rs,
                    delegate(double angle)
                    {
                        float s = (float)Math.Sin(angle);
                        return new Rgba(1f, 1f, 1f, Clamp01((0.30f + 0.70f * s * s) * (0.9f + 0.3f * (float)Math.Cos(angle)) * day));
                    },
                    delegate { return new Rgba(1f, 1f, 1f, 0f); }, 4f);
        }

        // uvScale 0 gives a flat (0.5, 0.5) lookup for plain colour; above 0 the ring reads the disk strip:
        // u runs round it that many times, v from the hot inner edge (0) to the cool outer edge (1)
        static void Annulus(ISkyMesh layer, Vec3d centre, Vec3d right, Vec3d up, double inner, double outer,
                            Func<double, Rgba> innerColour, Func<double, Rgba> outerColour, float uvScale)
        {
            int previous = -1;
            for (int i = 0; i <= Around; i++)
            {
                double angle = (double)i / Around * 2 * Math.PI;
                Vec3d dir = right * RingCos[i] + up * RingSin[i];
                float u = uvScale > 0 ? (float)i / Around * uvScale : 0.5f;
                int a = layer.Add(centre + dir * inner, u, uvScale > 0 ? 0f : 0.5f, innerColour(angle));
                layer.Add(centre + dir * outer, u, uvScale > 0 ? 1f : 0.5f, outerColour(angle));
                if (previous >= 0) layer.Quad(previous, previous + 1, a, a + 1);
                previous = a;
            }
        }
    }
}
