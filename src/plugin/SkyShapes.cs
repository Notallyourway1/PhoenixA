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
            t = t < 0f ? 0f : t > 1f ? 1f : t;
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
        public ISkyMesh Knots;               // the knots streaming out along the big jets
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
        const int JetSegments = 128;                // fine enough for the surges of gas to show along it
        const int Fine = JetSegments / 64;          // how many samples now stand where one did, for the fades by count
        const int MostPoints = 4 * JetSegments;     // a jet is drawn through, however close it passes the camera
        readonly ThreadPoint[][] northThreads, southThreads;
        // One puff of a lobe: where it lies from the hole (up the jet, sideways and the third way), how big it is, which way
        // round its picture is turned, and its colour. Alpha: its light, seen from the side.
        struct Puff
        {
            public double Along, Across, Third, Size, Cos, Sin;
            public Rgba Colour;
        }
        readonly Puff[] northLobe, southLobe;
        readonly JetKnots[] knots;                               // of the north jet and of the south
        readonly Vec3d[] strandPoints = new Vec3d[StrandSamples];
        readonly float[] strandAlpha = new float[StrandSamples], strandSideOn = new float[StrandSamples];
        // the jet being laid, as this camera sees it (reused: every frame, for each jet)
        readonly JetSample[] drawn = new JetSample[MostPoints];  // the points it is drawn through
        readonly Vec3d[] line = new Vec3d[MostPoints];           // where they lie from the camera
        readonly float[] sideOn = new float[MostPoints];         // how side-on it is seen there
        readonly float[] surging = new float[MostPoints];        // how much gas is coming up it there
        readonly Vec3d[] spine = new Vec3d[MostPoints];          // where its winding spine runs
        readonly float[] spineSideOn = new float[MostPoints];
        readonly int[] place = new int[JetSegments + 1];         // which of them are its own points, not added for the camera
        int points;                                              // how many there are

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
            if (look.Lobes)
            {
                northLobe = BuildLobe(look.NorthJet, NorthPart);
                southLobe = BuildLobe(look.SouthJet, SouthPart);
            }
            double unit = look.HorizonRadius;
            knots = new[]
            {
                new JetKnots(1, look.NorthJet / unit, look.Opening, look.Wobble, look.Collimation / unit),
                new JetKnots(-1, look.SouthJet / unit, look.Opening, look.Wobble, look.Collimation / unit)
            };
        }

        // which part of the noise each jet takes its surges, winding and lobe from: the two are not copies of each other
        const double NorthPart = 3.1, SouthPart = 11.7;

        // The knots streaming out along both big jets (JetKnots), each a soft round glow turned to the camera.
        // hole: from the camera, as drawn. light: what the daylight leaves of the sky.
        public void StreamingKnots(SkyLayers layers, Vec3d hole, Vec3d axis, Vec3d side, double seconds, float light)
        {
            double unit = look.HorizonRadius;
            Vec3d third = Vec3d.Cross(axis, side).Normalized;
            // the camera, seen from the hole in the knots' own frame and units
            Vec3d eye = new Vec3d(Vec3d.Dot(hole, side), Vec3d.Dot(hole, axis), Vec3d.Dot(hole, third)) * (-1 / unit);
            foreach (JetKnots jet in knots)
            {
                for (int i = 0; i < JetKnots.PerJet; i++)
                {
                    Knot k = jet.At(i, seconds);
                    float a = Clamp01(k.Colour.a * look.JetLight) * light * (float)JetKnots.Share(k.At, k.Size, eye)
                              * (float)SkyMath.Handover(Math.Abs(k.At.y) * unit, look.NearHandover);
                    if (a < Faint) continue;
                    Vec3d at = hole + (side * k.At.x + axis * k.At.y + third * k.At.z) * unit, right, up;
                    Facing(at, out right, out up);
                    Billboard(layers.Knots, at, right * (0.5 * k.Size * unit), up * (0.5 * k.Size * unit),
                              new Rgba(k.Colour.r, k.Colour.g, k.Colour.b, a));
                }
            }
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
            double t = (x - from) / (to - from);
            return t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
        }

        // Widest a filament's puff may look, as the half-angle it covers on screen: a camera inside the nucleus can be almost
        // touching one that is thin from Kerbin.
        public const double FilamentMaxAngle = 0.09;

        // A jet is never held to a width on the screen like that, or its edges would slide along it as the camera zooms.
        // What is so close that it covers more than this (half-width over distance) fades instead, and is gone at three times it.
        const double GlowCloseAngle = 0.10, WispCloseAngle = 0.16, SpineCloseAngle = 0.05, KnotCloseAngle = 0.06, HazeCloseAngle = 0.06;

        static float Clear(double halfWidth, double distance, double closeAngle)
        {
            return 1f - (float)Smooth(closeAngle, 3 * closeAngle, halfWidth / distance);
        }

        // The nearer the camera, the more of the view a jet lights up. Each skin is drawn fainter from closer than this many
        // hole radii, or nothing else by the hole could be seen.
        const double GlowFullLight = 580, WispFullLight = 1440, SpineFullLight = 2290;

        float Exposure(double distance, double fullLight)
        {
            return (float)Math.Min(1, Math.Sqrt(Math.Sqrt(distance / (fullLight * look.HorizonRadius))));
        }

        // The two edges of a ribbon at point p (metres from the camera), turned to face the camera. halfWidth is the real
        // half-width; minAngle keeps it visible from far away.
        // previousSide is the unit width direction of the cross-section before this one (zero for the first). Where the
        // ribbon points straight at the camera the direction that faces the camera flips to the opposite side; keeping
        // each cross-section on the same side as the last stops the strip folding into a bow-tie there. It is updated.
        static void RibbonEdges(Vec3d p, Vec3d tangent, double halfWidth, double minAngle,
                                ref Vec3d previousSide, out Vec3d left, out Vec3d right)
        {
            double w = Math.Max(halfWidth, minAngle * p.Length);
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

        // The way up on the screen of the game's map camera, whatever it looks at: it turns round this axis and no other.
        public static readonly Vec3d Upright = new Vec3d(0, 1, 0);

        // The same for a thing with no axis of its own to show. Hung on any other direction than this it would whirl
        // right round on the screen as the camera went past that direction.
        public static void Facing(Vec3d view, out Vec3d right, out Vec3d up)
        {
            Facing(view, Upright, out right, out up);
        }

        // How long something looks that reaches "along" an axis and "across" it, to someone who sees the axis at a slant:
        // "aside" is 1 from the side, and 0 from straight over its end, where the thing is round and points nowhere.
        public static double Foreshortened(double along, double across, double aside)
        {
            return Math.Sqrt(along * along * aside * aside + across * across * (1 - aside * aside));
        }

        static double Aside(Vec3d view, Vec3d axis) { return Math.Min(1, Vec3d.Cross(axis.Normalized, view.Normalized).Length); }

        public void Galaxy(SkyLayers layers, Vec3d hole, float strength)
        {
            Vec3d right, up;
            Facing(hole, out right, out up);
            // elliptical, tilted a little off the jets as they are seen from Kerbol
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
                    Facing(at, out a, out b);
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
            double r = Math.Min(2200 * look.HorizonRadius, 0.15 * hole.Length), aside = Aside(hole, axis);
            // the crowd is flattened along the jets
            Billboard(layers.Halo, hole, right * (r * 3.2), up * (r * Foreshortened(2.1, 3.2, aside)),
                      new Rgba(1f, 0.76f, 0.54f, Clamp01(0.060f * look.GalaxyLight * strength)));
            Billboard(layers.Halo, hole, right * r, up * (r * Foreshortened(0.7, 1, aside)),
                      new Rgba(1f, 0.84f, 0.62f, Clamp01(0.090f * look.GalaxyLight * strength)));
        }

        // star-forming filaments: mostly northwards, as observed
        public static readonly double[,] FilamentShapes =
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
                    Facing(p, out right, out up);
                    // each puff turned by its own angle, so the cloud texture does not repeat in a line
                    double turn = f * 2.1 + i * 2.399963;
                    Vec3d across = right * Math.Cos(turn) + up * Math.Sin(turn), along2 = up * Math.Cos(turn) - right * Math.Sin(turn);
                    Rgba c = Rgba.Lerp(new Rgba(1f, 0.45f, 0.55f, 1f), new Rgba(0.42f, 0.62f, 1f, 1f), (float)s * 2.2f);
                    // Seen along its line a filament's puffs lie one behind another, a bright pink head with a blue
                    // tail like a comet: each gives way as the sight comes to run along the filament there.
                    Vec3d running = heading + curl * (2 * along);
                    double sine = Vec3d.Cross(running.Normalized, p.Normalized).Length;
                    c.a = 0.16f * (float)(1 - 0.8 * s) * look.GalaxyLight * day * (float)(0.06 + 0.94 * Smooth(0.12, 0.5, sine));
                    Billboard(mesh, p, across * radius, along2 * radius, c);
                }
            }
        }

        // "front", if given, takes the jet on the camera's side of the disk: nothing of that one can be behind the disk,
        // so it may be drawn over a renderer that paints its disk over the finished picture.
        public void Jets(SkyLayers layers, Vec3d hole, Vec3d toward, Vec3d axis, Vec3d side, double seconds, float day,
                         SkyLayers front = null, double through = 0, double nearer = 0)
        {
            if (front != null && nearer > 0) front = before.Of(front, hole, look.HorizonRadius, nearer);
            bool northNear = Vec3d.Dot(axis, toward) < 0;           // "toward" runs from the camera to the hole
            // the near jet all in front; of the far one, the share that shows through the disk
            float north = front == null ? 0f : northNear ? 1f : (float)through, south = front == null ? 0f : !northNear ? 1f : (float)through;
            if (north < 1f) Jet(layers, northShape, northThreads, northLobe, hole, toward, axis, side, look.NorthJet, seconds, day * (1f - north), NorthPart);
            if (south < 1f) Jet(layers, southShape, southThreads, southLobe, hole, toward, axis * -1, side * -1, look.SouthJet, seconds, day * (1f - south), SouthPart);
            if (north > 0f) Jet(front, northShape, northThreads, northLobe, hole, toward, axis, side, look.NorthJet, seconds, day * north, NorthPart);
            if (south > 0f) Jet(front, southShape, southThreads, southLobe, hole, toward, axis * -1, side * -1, look.SouthJet, seconds, day * south, SouthPart);
        }

        // From inside the disk neither jet is behind it: both stand clear of the plane the eye is in. (StellarEffects paints a
        // region round the hole over what was there before. Seen from in there it has an edge right across the far jet, which
        // ended at it as if cut off.) All of the far jet shows through near the plane, none well above it or far outside the disk.
        // up: the sine of the eye's height over the plane, seen from the hole; radii: how far out it is, in the hole's own.
        public static double ShowsThrough(double up, double radii)
        {
            double off = Math.Abs(up);
            if (double.IsNaN(off) || double.IsNaN(radii)) return 0;
            return (1 - Smooth(0.05, 0.16, off)) * InTheDisk(radii);
        }

        // 1 for an eye as far from the hole as its disk reaches, 0 from half as far again
        public static double InTheDisk(double radii)
        {
            return double.IsNaN(radii) ? 0 : 1 - Smooth(DiskOuterRadii, 1.5 * DiskOuterRadii, radii);
        }

        // StellarEffects leaves its own depth all over the region it paints. For an eye in there that is nearer than the jets,
        // and what is drawn over the region was hidden by it all the same. So from in there the jets are laid on the way
        // to where they are, at a hundredth of the hole's radius: nearer than any of the region, farther than whatever goes
        // round a world down there. Seen from the eye nothing moves. Close to the hole they stay under its bright ring.
        sealed class BeforeTheRegion
        {
            public const double Reach = 0.01;
            readonly SkyLayers mine;
            readonly Nearer lobes = new Nearer(), hotSpots = new Nearer(), glow = new Nearer(), core = new Nearer();

            public BeforeTheRegion() { mine = new SkyLayers { Lobes = lobes, HotSpots = hotSpots, JetGlow = glow, JetCore = core }; }

            // much: 0 leaves everything where it is, 1 brings it all the way
            public SkyLayers Of(SkyLayers real, Vec3d hole, double unit, double much)
            {
                lobes.Set(real.Lobes, hole, unit, much);
                hotSpots.Set(real.HotSpots, hole, unit, much);
                glow.Set(real.JetGlow, hole, unit, much);
                core.Set(real.JetCore, hole, unit, much);
                return mine;
            }

            sealed class Nearer : ISkyMesh
            {
                ISkyMesh to;
                Vec3d hole;
                double unit, much;

                public void Set(ISkyMesh to, Vec3d hole, double unit, double much) { this.to = to; this.hole = hole; this.unit = unit; this.much = much; }

                public int Add(Vec3d p, float u, float v, Rgba c)
                {
                    c.a *= (float)(1 - much * (1 - Smooth(3.5, 8, (p - hole).Length / unit)));
                    double far = p.Length, near = Reach * unit;
                    return to.Add(far > near ? p * Math.Pow(near / far, much) : p, u, v, c);
                }

                public void Quad(int a, int b, int c, int d) { to.Quad(a, b, c, d); }
            }
        }
        readonly BeforeTheRegion before = new BeforeTheRegion();

        // jets age like real ones: blue-white where they are launched, violet by the far end
        static readonly Rgba GlowYoung = new Rgba(0.52f, 0.72f, 1f, 1f), GlowOld = new Rgba(0.84f, 0.50f, 0.98f, 1f);
        static readonly Rgba WispYoung = new Rgba(0.34f, 0.52f, 1f, 1f);
        static readonly Rgba CoreYoung = new Rgba(0.92f, 0.97f, 1f, 1f), CoreOld = new Rgba(0.84f, 0.72f, 1f, 1f);
        static readonly Rgba StrandYoung = new Rgba(0.55f, 0.82f, 1f, 1f), StrandOld = new Rgba(0.80f, 0.60f, 1f, 1f);
        const int Knots = 6, StrandSamples = 160;
        const float ThreadV = 0.63f;                // the row of the spine texture a thread takes its cross-section from
        const double ThreadWidth = 0.16;            // half-width of a thread, as a share of the jet's
        // Narrower than this (radians) a thread reads as a wire drawn on the jet: it is drawn this wide, and fainter
        // by as much as it was widened.
        const double ThreadMinAngle = 0.003;

        // the share of its length over which a jet fades out at the end: long where no lobe sits over the tip
        float TipFade { get { return look.Lobes ? 0.12f : 0.5f; } }

        // how far a texture has slid outwards, in tiles
        static float Drift(double seconds, double tilesPerSecond) { return (float)(seconds * tilesPerSecond % 1.0); }

        void Jet(SkyLayers layers, List<JetSample> shape, ThreadPoint[][] threads, Puff[] lobe, Vec3d hole, Vec3d toward, Vec3d axis, Vec3d side,
                 double length, double seconds, float day, double which)
        {
            // Doppler beaming: the fast spine strongly favours whichever jet points at you, the slower sheath less
            double facing = -Vec3d.Dot(axis, toward);
            float spine = (float)SkyMath.JetDoppler(facing, 0.75), sheath = (float)SkyMath.JetDoppler(facing, 0.4);
            // which points to draw it through, how side-on it is there and how its gas surges: the same for every skin, so
            // worked out once
            Divide(shape, hole, axis, side);
            AcrossView(line, points, sideOn);
            for (int i = 0; i < points; i++) surging[i] = (float)Surge(drawn[i].Folds, seconds, which);
            // three skins sliding past each other at their own speeds and scales: the pattern never visibly repeats. The
            // gas comes in surges that travel up the jet, the spine far more broken by them than the soft sheath round it,
            // and the spine corkscrews as it goes.
            double launched = shape[2 * Fine].Folds;
            Strip(layers.JetGlow, launched, axis, side, SheathWidth, 0.003 * look.ThinAngle, GlowCloseAngle, GlowFullLight, GlowYoung, GlowOld,
                  0.42f * sheath, 1.1, Drift(seconds, 0.035), day, seconds, 0.35, which);
            Strip(layers.JetGlow, launched, axis, side, WispWidth, 0.005 * look.ThinAngle, WispCloseAngle, WispFullLight, WispYoung, GlowOld,
                  0.13f * sheath, 0.7, Drift(seconds, 0.015) + 0.37f, day, seconds, 0.2, which);
            Strip(layers.JetCore, launched, axis, side, TheSpine, 0.0014 * look.ThinAngle, SpineCloseAngle, SpineFullLight, CoreYoung, CoreOld,
                  0.86f * spine, 1.7, Drift(seconds, 0.09), day, seconds, 0.55, which);
            Haze(layers.HotSpots, shape, axis, launched, sheath, day);
            Threads(layers.JetCore, threads, hole, axis, side, spine, seconds, day);
            KnotsAndShocks(layers.HotSpots, hole, axis, side, length, spine, seconds, day, which);
            if (!look.Lobes) return;

            Lobe(layers.Lobes, lobe, hole, axis, side, day);
            // the hot spot where the jet strikes
            JetSample tip = shape[shape.Count - 1 - Fine];
            Vec3d spot = hole + axis * tip.Offset.y + side * tip.Offset.x, right, up;
            Facing(spot, axis, out right, out up);
            double h = Math.Max(length * 0.045, 0.004 * spot.Length);
            Billboard(layers.HotSpots, spot, right * h, up * h,
                      new Rgba(0.9f, 0.85f, 1f, Clamp01(0.55f * DownTheJet(sheath, 0.45f, spot, axis) * look.LobeLight * day)));
        }

        // A radio lobe: the gas that struck the end of the jet and was thrown back. A cloud of round puffs, from a head round
        // the tip swept back towards the hole and wider there, white-violet at the head, pink in its body and dull red at
        // the back. Each puff has its place in space, worked out once; only how bright it is depends on where it is seen from.
        public const int LobePuffs = 40;
        const double LobeReach = 0.46;              // how far back from the tip it reaches, as a share of the jet's length
        static readonly Rgba LobeHead = new Rgba(0.90f, 0.84f, 1f, 1f), LobeBody = new Rgba(0.96f, 0.52f, 0.78f, 1f),
                             LobeBack = new Rgba(0.82f, 0.34f, 0.28f, 1f);

        Puff[] BuildLobe(double length, double which)
        {
            Puff[] puffs = new Puff[LobePuffs];
            int seed = (int)which * 977;
            for (int i = 0; i < LobePuffs; i++)
            {
                double u = (i + 0.5) / LobePuffs, back = LobeReach * Math.Pow(u, 1.2);
                double behind = back / LobeReach;                       // 0 at the head, 1 at the back
                // the cloud's width there, where in it this puff lies, and how it is turned: each its own way, so the puffs
                // are not copies of one picture
                double spread = length * (0.05 + 0.2 * Smooth(0, 0.6, behind));
                double out_ = spread * Math.Sqrt(SkyNoise.Hash(seed + i, 1)), round = 2 * Math.PI * SkyNoise.Hash(seed + i, 2);
                double turn = 2 * Math.PI * SkyNoise.Hash(seed + i, 4);
                JetSample s = Along(length, length * (1.01 - back));
                Rgba c = Mix(Mix(LobeHead, LobeBody, Smooth(0, 0.3, behind)), LobeBack, Smooth(0.35, 1, behind));
                c.a = (float)(0.24 * (1 - 0.5 * behind));
                puffs[i] = new Puff
                {
                    Along = s.Offset.y, Across = s.Offset.x + out_ * Math.Cos(round), Third = out_ * Math.Sin(round),
                    Size = length * (0.05 + 0.04 * SkyNoise.Hash(seed + i, 3)) * (0.85 + 1.0 * behind),
                    Cos = Math.Cos(turn), Sin = Math.Sin(turn), Colour = c
                };
            }
            return puffs;
        }

        void Lobe(ISkyMesh mesh, Puff[] puffs, Vec3d hole, Vec3d axis, Vec3d side, float day)
        {
            Vec3d third = Vec3d.Cross(axis, side).Normalized;
            float k = look.LobeLight * day;
            foreach (Puff p in puffs)
            {
                Vec3d centre = hole + axis * p.Along + side * p.Across + third * p.Third;
                // Seen down the jet, as from the worlds, the puffs lie one behind another: together they give no more
                // light than a few do from the side.
                Rgba c = p.Colour;
                c.a = Clamp01(k * c.a * DownTheJet(1f, 0.22f, centre, axis));
                if (c.a < Faint) continue;
                Vec3d right, up;
                Facing(centre, out right, out up);
                Billboard(mesh, centre, (right * p.Cos + up * p.Sin) * p.Size, (up * p.Cos - right * p.Sin) * p.Size, c);
            }
        }

        // How brightly a round glow of the jet is drawn. "boost" is what its gas's flight towards or away from the eye
        // makes of it, and it has all of that seen from the side. Seen down the jet, as the far end is from the worlds, it
        // comes down to "least" at most: everything far out lies behind one spot there, and brightened it was a white blob.
        static float DownTheJet(float boost, float least, Vec3d p, Vec3d axis)
        {
            double sine = Vec3d.Cross(axis, p.Normalized).Length;
            float floor = Math.Min(boost, least);
            return floor + (boost - floor) * (float)Smooth(0.03, 0.4, sine);
        }

        // a point of the jet's centre line, in the local frame (y along it, x sideways)
        JetSample Along(double length, double d)
        {
            return SkyMath.JetAt(new Vec3d(0, 1, 0), new Vec3d(1, 0, 0), DiskInnerRadii * look.HorizonRadius, length, d,
                                 look.Opening, look.Wobble, look.Collimation);
        }

        static Vec3d Point(JetSample s, Vec3d hole, Vec3d axis, Vec3d side) { return hole + axis * s.Offset.y + side * s.Offset.x; }

        // How side-on a ribbon is seen at each of its points (SkyMath.SideOn), judged by the pieces either side of it as they
        // are drawn: where points lie far apart those differ from the curve's own direction. 0 at a ribbon's two ends.
        static void AcrossView(Vec3d[] p, int count, float[] across)
        {
            float before = 0f;
            for (int i = 0; i < count; i++)
            {
                float after = i + 1 < count ? (float)SkyMath.SideOn(p[i + 1] - p[i], p[i + 1] + p[i]) : 0f;
                across[i] = Math.Min(before, after);
                before = after;
            }
        }

        // Longest a piece of a jet may look, in radians, with how much it widens counted in. Longer than this its straight
        // sides show corners, and the picture on it a zigzag: from near a jet's line a few pieces would cover half the view.
        const double PieceAngle = 0.03;

        // The jet's own points, and between them as many more as this camera needs.
        void Divide(List<JetSample> shape, Vec3d hole, Vec3d axis, Vec3d side)
        {
            points = 0;
            for (int i = 0; i < shape.Count; i++)
            {
                Vec3d p = Point(shape[i], hole, axis, side);
                if (i > 0) Between(shape[i - 1], line[points - 1], shape[i], p, 6);
                place[i] = points;
                Through(shape[i], p);
            }
        }

        void Through(JetSample s, Vec3d p)
        {
            drawn[points] = s;
            line[points++] = p;
        }

        // Halves the piece between two points until none of it looks too long. What is added lies on the straight piece
        // itself: the jet has the same shape in space however it is divided, or it would twitch as the camera moved.
        void Between(JetSample a, Vec3d from, JetSample b, Vec3d to, int halvings)
        {
            double near = from.Length, far = to.Length, wide = a.HalfWidth / near, narrow = b.HalfWidth / far;
            double looks = (from * (1 / near) - to * (1 / far)).Length + SheathWidth * Math.Abs(wide - narrow);
            if (looks < PieceAngle || halvings == 0 || points > MostPoints - JetSegments - 10) return;
            if (Math.Min(wide, narrow) * WispWidth > 3 * WispCloseAngle) return;        // too close to be drawn at all
            JetSample s = new JetSample
            {
                Offset = (a.Offset + b.Offset) * 0.5, Tangent = (a.Tangent + b.Tangent) * 0.5, Distance = (a.Distance + b.Distance) / 2,
                Fraction = (a.Fraction + b.Fraction) / 2, HalfWidth = (a.HalfWidth + b.HalfWidth) / 2, Spine = (a.Spine + b.Spine) / 2,
                Folds = (a.Folds + b.Folds) / 2
            };
            Vec3d p = (from + to) * 0.5;
            Between(a, from, s, p, halvings - 1);
            Through(s, p);
            Between(s, p, b, to, halvings - 1);
        }

        public const double SnakeShare = 0.45;      // how far the spine winds off the centre line, in half-widths

        // Gas does not stream out evenly: it comes in surges that travel outwards. 0..1, about a half on average. folds: how
        // far out (JetSample.Folds). which: keeps the two jets from surging in step.
        public static double Surge(double folds, double seconds, double which)
        {
            double slow = SkyNoise.Value(folds * 0.7 - seconds * 0.11, which);
            double quick = SkyNoise.Value(folds * 1.5 - seconds * 0.34, which + 7.3);
            return Smooth(0.22, 0.78, 0.5 * slow + 0.5 * quick);
        }

        // Where the spine lies off the jet's centre line, in metres: a slow corkscrew that grows from nothing where the jet
        // is launched. It winds unevenly, now tight, now drawn out, and swings now wide, now close in; it never winds back.
        // All of it is read at "place minus time", so the whole winding flows outwards with the gas.
        const double SnakeFlow = 0.107;             // folds a second
        public static Vec3d Snake(JetSample s, Vec3d axis, Vec3d side, double seconds, double which)
        {
            double flow = s.Folds - seconds * SnakeFlow;
            // the wander's pace stays below the corkscrew's own (2.6 radians a fold): value noise changes by at most 1.5 a cell
            double turn = 2 * Math.PI * 0.42 * flow + which + 2.0 * SkyNoise.Value(flow * 0.8, which + 5.1);
            double reach = 0.4 + 1.1 * SkyNoise.Value(flow * 0.9 + 17.3, which + 2.2);
            Vec3d third = Vec3d.Cross(axis, side).Normalized;
            return (side * Math.Cos(turn) + third * Math.Sin(turn)) * (Smooth(0.5, 3.5, s.Folds) * s.HalfWidth * SnakeShare * reach);
        }

        // The spine's light comes in beads, bright stretches and dim gaps between, that flow outwards. 0..1.
        const double BeadFlow = 0.1;                // folds a second
        public static double Beads(double folds, double seconds, double which)
        {
            double flow = folds - seconds * BeadFlow;
            double n = 0.65 * SkyNoise.Value(flow * 2.1, which + 31.7) + 0.35 * SkyNoise.Value(flow * 4.6, which + 47.1);
            return Smooth(0.36, 0.62, n);
        }

        // The texture runs along the jet by the logarithm of the distance, so it has detail at every scale: near the hole
        // as much as thousands of light years out. surge: how much of the brightness comes and goes with the surges.
        // widthScale: how wide the skin is in the jet's half-widths, or TheSpine, which has a width of its own and winds.
        // launched: how far out (JetSample.Folds) the jet has come up to its full light.
        const double SheathWidth = 1.9, WispWidth = 3.0, TheSpine = 0;

        void Strip(ISkyMesh layer, double launched, Vec3d axis, Vec3d side,
                   double widthScale, double minimumAngle, double closeAngle, double fullLight, Rgba young, Rgba old, float alpha,
                   double tiles, float drift, float day, double seconds, double surge, double which)
        {
            bool winds = widthScale == TheSpine;
            int previous = -1;
            float lastAlpha = 0f;
            Vec3d keep = new Vec3d();
            if (winds)
            {
                for (int i = 0; i < points; i++) spine[i] = line[i] + Snake(drawn[i], axis, side, seconds, which);
                AcrossView(spine, points, spineSideOn);
            }
            for (int i = 0; i < points; i++)
            {
                JetSample s = drawn[i];
                Vec3d p = winds ? spine[i] : line[i];
                Vec3d tangent = winds ? spine[Math.Min(i + 1, points - 1)] - spine[Math.Max(i - 1, 0)] : axis * s.Tangent.y + side * s.Tangent.x;
                double half = winds ? s.Spine : s.HalfWidth * widthScale, distance = p.Length;
                Vec3d edgeA, edgeB;
                RibbonEdges(p, tangent, half, minimumAngle, ref keep, out edgeA, out edgeB);
                // a winding spine can turn end-on where the jet itself does not: judged by both
                float across = winds ? Math.Min(sideOn[i], spineSideOn[i]) : sideOn[i];
                float f = (float)s.Fraction;
                Rgba c = Mix(young, old, Smooth(0.05, 0.9, s.Fraction));
                float pulse = (float)(1 - surge + 2 * surge * surging[i]);
                if (winds) pulse *= (float)(0.3 + 0.95 * Beads(s.Folds, seconds, which));
                c.a = Clamp01(Clamp01(alpha * look.JetLight) * pulse) * (1f - 0.5f * f)
                    * Exposure(distance, fullLight) * Clear(half, distance, closeAngle)
                    * Clamp01((1f - f) / TipFade) * Clamp01((float)(s.Folds / launched)) * day * (float)SkyMath.Handover(s.Distance, look.NearHandover)
                    * across;
                float v = (float)(tiles * s.Folds) - drift;
                // The edges change places all the way out from where a loop of the winding opens or closes on the screen.
                // The picture does not: which way round it lies goes by the jet's own line.
                float first = Vec3d.Dot(keep, SkyMath.RibbonSide(p, axis)) < 0 ? 1f : 0f;
                int left = layer.Add(edgeA, first, v, c);
                layer.Add(edgeB, 1f - first, v, c);
                // a piece with nothing to show still costs the graphics card
                if (previous >= 0 && (c.a >= Faint || lastAlpha >= Faint)) layer.Quad(previous, previous + 1, left, left + 1);
                lastAlpha = c.a;
                previous = left;
            }
        }

        // Soft round glows strung along the jet. A ribbon cannot be drawn end-on, and from inside the nucleus one looks
        // straight down the jets; round glows look right from anywhere, so they take over exactly as the ribbons fade.
        void Haze(ISkyMesh layer, List<JetSample> shape, Vec3d axis, double launched, float boost, float day)
        {
            for (int i = 1; i < shape.Count; i++)
            {
                JetSample s = shape[i];
                Vec3d p = line[place[i]];
                float endOn = 1f - sideOn[place[i]];
                if (endOn <= 0f) continue;
                double distance = p.Length, real = s.HalfWidth * 2.4;
                float clear = Clear(real, distance, HazeCloseAngle);
                if (clear <= 0f) continue;                  // all round the camera: there is nothing of it to see
                double size = Math.Max(real, 0.004 * distance);
                // the glows crowd together where the jet recedes: each gives less light there, so their sum stays even
                double step = Vec3d.Cross(p.Normalized, line[place[i - 1]].Normalized).Length;
                // the least is small: from the worlds dozens of them lie behind one spot, at the far end
                float crowd = Math.Max(0.01f, Clamp01((float)(step * distance / (0.5 * size))));
                float f = (float)s.Fraction;
                Rgba c = Mix(GlowYoung, GlowOld, Smooth(0.05, 0.9, s.Fraction));
                c.a = Clamp01(0.30f * DownTheJet(boost, 0.3f, p, axis) * look.JetLight) * endOn * crowd * clear * (1f - 0.5f * f) * Clamp01((1f - f) / TipFade)
                    * Clamp01((float)(s.Folds / launched)) * day * (float)SkyMath.Handover(s.Distance, look.NearHandover);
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
                AcrossView(points, StrandSamples, strandSideOn);
                for (int i = 0; i < StrandSamples; i++)
                {
                    if (alpha[i] < Faint) continue;         // in a dark patch already
                    double distance = points[i].Length;
                    float light = Exposure(distance, GlowFullLight);
                    alpha[i] *= light * light * Clear(t[i].Width / ThreadWidth * SheathWidth, distance, GlowCloseAngle);
                    double fine = t[i].Width / (ThreadMinAngle * distance);
                    if (fine < 1) alpha[i] *= (float)fine;
                    // by the jet's direction as well as the thread's own: a winding seen down its axis is a stray ring
                    alpha[i] *= strandSideOn[i] * (float)SkyMath.SideOn(axis, points[i]);
                }
                int previous = -1;
                Vec3d keep = new Vec3d();
                for (int i = 0; i < StrandSamples; i++)
                {
                    // the facing is followed all the way, shown or not, so a patch does not come back mirrored
                    Vec3d tangent = points[Math.Min(i + 1, StrandSamples - 1)] - points[Math.Max(i - 1, 0)];
                    Vec3d a, b;
                    RibbonEdges(points[i], tangent, t[i].Width, ThreadMinAngle, ref keep, out a, out b);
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
        void KnotsAndShocks(ISkyMesh layer, Vec3d hole, Vec3d axis, Vec3d side, double length, float boost, double seconds, float day,
                            double which)
        {
            double baseDistance = DiskInnerRadii * look.HorizonRadius;
            double span = Math.Log(length / baseDistance);
            // first the curved fronts the knots drive ahead of them, then the knots
            for (int pass = 0; pass < 2; pass++)
            for (int k = 0; k < Knots; k++)
            {
                double u = (k / (double)Knots + seconds * 0.017 + 0.07 * k * k + 0.01 * which) % 1.0;
                double d = baseDistance * Math.Exp(span * u);
                float a = 0.95f * look.JetLight * (float)Math.Pow(1 - u, 1.1) * (float)Smooth(0, 0.05, u) * day;
                double age = Smooth(0.05, 0.9, d / length);
                // straight down the jet a knot is a round blot over the disk: it goes as the jet itself does
                a *= (float)Smooth(0.35, 0.75, Vec3d.Cross(axis, Point(Along(length, d), hole, axis, side).Normalized).Length);
                Rgba pale = Mix(new Rgba(0.72f, 0.87f, 1f, 1f), new Rgba(0.86f, 0.66f, 1f, 1f), age);
                if (pass == 0)
                {
                    BowFront(layer, hole, axis, side, length, d * 1.035, 1.7, 0.0055, pale, a * 0.20f, boost, seconds, which);
                    continue;
                }
                // a blue bloom of lit gas, a paler body drawn out behind, and a small white heart: laid so that only the heart
                // burns out, or the whole knot is one flat white lump
                Rgba blue = Mix(new Rgba(0.42f, 0.66f, 1f, 1f), GlowOld, age);
                Spot(layer, hole, axis, side, length, d * 0.97, 2.4, 0.008, 2.2, blue, a * 0.26f, boost, seconds, which);
                Spot(layer, hole, axis, side, length, d * 0.985, 1.05, 0.0038, 3.4, pale, a * 0.40f, boost, seconds, which);
                Spot(layer, hole, axis, side, length, d, 0.5, 0.0018, 2.2, new Rgba(0.96f, 0.98f, 1f, 1f), a * 0.75f, boost, seconds, which);
            }
            for (int shock = 0; shock < 3; shock++)
            {
                double d = look.Collimation * (shock == 0 ? 1.0 : shock == 1 ? 3.2 : 11.0);
                float a = d < 0.8 * length ? 0.55f * look.JetLight * day : 0f;
                Spot(layer, hole, axis, side, length, Math.Min(d, 0.8 * length), 0.86, 0.0028, 2.8, new Rgba(0.92f, 0.96f, 1f, 1f), a, boost, seconds, which);
            }
            JetSample b0 = Along(length, baseDistance * 1.15);
            Vec3d pb = hole + axis * b0.Offset.y + side * b0.Offset.x;
            double flare = Math.Max(baseDistance * 0.35, 0.003 * pb.Length);
            Vec3d r2, u2;
            Facing(pb, axis, out r2, out u2);
            float glare = Clamp01(0.8f * boost * look.JetLight) * day * (float)SkyMath.Handover(baseDistance * 1.15, look.NearHandover)
                        * Clear(baseDistance * 0.35, pb.Length, KnotCloseAngle);
            Billboard(layer, pb, r2 * flare, u2 * flare, new Rgba(0.9f, 0.95f, 1f, glare));
        }

        // the shock a knot drives ahead of it: a curved front, its sides swept back, thinning out towards them
        void BowFront(ISkyMesh layer, Vec3d hole, Vec3d axis, Vec3d side, double length, double d, double widths, double minimumAngle,
                      Rgba colour, float alpha, float boost, double seconds, double which)
        {
            JetSample s = Along(length, d);
            Vec3d p = Point(s, hole, axis, side) + Snake(s, axis, side, seconds, which);
            double distance = p.Length, real = s.Spine * widths, seen = Vec3d.Cross(axis, p.Normalized).Length;
            colour.a = Clamp01(alpha * DownTheJet(boost, 0.25f, p, axis)) * (float)SkyMath.Handover(d, look.NearHandover)
                       * Clear(real, distance, KnotCloseAngle) * (float)Smooth(0.1, 0.5, seen);
            double wide = colour.a > 0f ? Math.Max(real, minimumAngle * distance) : 0;      // as in Spot: no room taken when not drawn
            Vec3d right, up;
            Facing(p, axis, out right, out up);
            const int Half = 7;
            float top = colour.a;
            for (int i = -Half; i <= Half; i++)
            {
                double x = (double)i / Half, away = Math.Abs(x);
                Vec3d at = p + right * (x * wide) - up * (0.85 * wide * x * x * seen);
                double lean = Math.Atan2(-1.7 * x * seen, 1);
                Vec3d along = right * Math.Cos(lean) + up * Math.Sin(lean), over = up * Math.Cos(lean) - right * Math.Sin(lean);
                Rgba c = colour;
                c.a = top * (float)((1 - away) * (1 - away));
                Billboard(layer, at, along * (wide * 0.24), over * (wide * 0.13), c);
            }
        }

        // one bright patch on the jet at distance d: so many of the spine's half-widths to each side, drawn out along it
        void Spot(ISkyMesh layer, Vec3d hole, Vec3d axis, Vec3d side, double length, double d, double widths,
                  double minimumAngle, double stretch, Rgba colour, float alpha, float boost, double seconds, double which)
        {
            JetSample s = Along(length, d);
            // it rides the spine, which winds off the centre line
            Vec3d p = Point(s, hole, axis, side) + Snake(s, axis, side, seconds, which);
            double distance = p.Length, real = s.Spine * widths;
            Vec3d right, up;
            Facing(p, axis, out right, out up);
            colour.a = Clamp01(alpha * DownTheJet(boost, 0.25f, p, axis)) * (float)SkyMath.Handover(d, look.NearHandover) * Clear(real, distance, KnotCloseAngle);
            // too close to be drawn it takes up no room either: an empty sheet across the view costs as much as a full one
            double size = colour.a > 0f ? Math.Max(real, minimumAngle * distance) : 0;
            // drawn out along the jet only as far as the jet is seen from the side
            double drawnOut = 1 + (stretch - 1) * Vec3d.Cross(axis, p.Normalized).Length;
            Billboard(layer, p, right * size, up * (size * drawnOut), colour);
        }

        // from outside, the galactic nucleus is a brilliant point with diffraction spikes
        public void Core(SkyLayers layers, Vec3d hole, double distance, float strength)
        {
            Vec3d right, up;
            Facing(hole, out right, out up);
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
                            // the gas goes backwards about the axis, as the worlds do, and so do its streaks
                            Vec3d motion = e1 * RingSin[a + end] - e2 * RingCos[a + end];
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
            // the lensed image of the disk, carrying the disk's own streaks: brightest over the poles, and on the side
            // turning towards us. Seen from over a pole it has no such sides, and is the same all round.
            float aside = (float)Aside(toward, axis);
            Annulus(layers.Arc, hole, right, up, 2.85 * rs, 7.5 * rs,
                    delegate(double angle)
                    {
                        float s = (float)Math.Sin(angle), poles = 0.65f + aside * (0.70f * s * s - 0.35f);
                        return new Rgba(1f, 1f, 1f, Clamp01(poles * (0.9f - 0.3f * aside * (float)Math.Cos(angle)) * day));
                    },
                    delegate { return new Rgba(1f, 1f, 1f, 0f); }, 4f);
        }

        // The ring of light that has gone round the hole, laid over another mod's picture of it: hair thin, brighter on the side
        // that comes towards us, dimmed where the near side of the disk passes in front.
        public void PhotonRing(ISkyMesh layer, Vec3d hole, Vec3d axis, double rs, double pixel, float strength)
        {
            if (!(strength > 0)) return;
            double distance = hole.Length, thin = Math.Max(0.05 * rs, 0.9 * pixel * distance), middle = (ShadowRadii + 0.03) * rs;
            Vec3d right, up, toward = hole.Normalized;
            Facing(hole, axis, out right, out up);
            Func<double, float> light = delegate(double angle)
            {
                Vec3d dir = right * Math.Cos(angle) + up * Math.Sin(angle), p = hole + dir * middle;
                float boost = (float)Math.Min(1.6, SkyMath.Beaming(-Vec3d.Dot(Vec3d.Cross(dir, axis), toward), 0.35));
                double along = Vec3d.Dot(p, axis);
                double t = Math.Abs(along) > 1e-9 * distance ? Vec3d.Dot(hole, axis) / along : 0;
                // where this line of sight goes through the disk before it gets to the ring
                double reach = t > 0 && t < 1 ? (p * t - hole).Length / rs : 0;
                float open = 1f - 0.8f * (float)Smooth(DiskInnerRadii - 0.3, DiskInnerRadii + 0.3, reach);
                return Clamp01(strength * (0.35f + 0.55f * boost) * open);
            };
            Func<double, Rgba> none = delegate { return new Rgba(1f, 0.75f, 0.45f, 0f); };
            Func<double, Rgba> full = delegate(double a) { return new Rgba(1f, 0.93f, 0.80f, light(a)); };
            Func<double, Rgba> soft = delegate(double a) { return new Rgba(1f, 0.80f, 0.52f, 0.30f * light(a)); };
            Annulus(layer, hole, right, up, middle - thin, middle, none, full, 0f);
            Annulus(layer, hole, right, up, middle, middle + thin, full, soft, 0f);
            Annulus(layer, hole, right, up, middle + thin, middle + thin + 0.45 * rs, soft, none, 0f);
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
