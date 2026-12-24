using System;
using System.Collections.Generic;
using System.Globalization;

// Engine-free maths for the Phoenix A sky drawing. No UnityEngine types, so it can be tested alone.
namespace PhoenixSky
{
    public struct Vec3d
    {
        public double x, y, z;
        public Vec3d(double x, double y, double z) { this.x = x; this.y = y; this.z = z; }
        public double Length { get { return Math.Sqrt(x * x + y * y + z * z); } }

        public Vec3d Normalized
        {
            get
            {
                double l = Length;
                return l > 0 ? new Vec3d(x / l, y / l, z / l) : new Vec3d();
            }
        }

        public bool IsBad
        {
            get
            {
                return double.IsNaN(x) || double.IsNaN(y) || double.IsNaN(z)
                    || double.IsInfinity(x) || double.IsInfinity(y) || double.IsInfinity(z);
            }
        }

        public static Vec3d operator +(Vec3d a, Vec3d b) { return new Vec3d(a.x + b.x, a.y + b.y, a.z + b.z); }
        public static Vec3d operator -(Vec3d a, Vec3d b) { return new Vec3d(a.x - b.x, a.y - b.y, a.z - b.z); }
        public static Vec3d operator *(Vec3d a, double s) { return new Vec3d(a.x * s, a.y * s, a.z * s); }
        public static double Dot(Vec3d a, Vec3d b) { return a.x * b.x + a.y * b.y + a.z * b.z; }
        public static Vec3d Cross(Vec3d a, Vec3d b)
        {
            return new Vec3d(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        }
    }

    public struct JetSample
    {
        public Vec3d Offset;       // from the black hole, metres
        public Vec3d Tangent;      // unit
        public double Distance;    // along the jet, metres
        public double Fraction;    // Distance / length
        public double HalfWidth;   // metres
        public double Spine;       // half-width of the bright line down its middle, metres
        public double Folds;       // how many times over (powers of e) it is farther out than where the jet is launched
    }

    // Counts frames that failed one after another. A single bad frame is forgiven; a run of them means the drawing
    // itself is broken and it should stop rather than flood the log.
    public sealed class ErrorStreak
    {
        readonly int limit;
        int run;

        public ErrorStreak(int limit) { this.limit = limit; }
        public int Run { get { return run; } }
        public void Succeeded() { run = 0; }

        // false once the run reaches the limit
        public bool Failed()
        {
            run++;
            return run < limit;
        }
    }

    public static class SkyMath
    {
        public const double MetresPerScaledUnit = 6000.0;

        // Kopernicus reads a star's light as it is at home's distance from its star, and every star of this pack was given
        // its light for stock Kerbin's orbit. How far a mod that makes the whole game larger has stretched this pack is read
        // off three of its own orbits, as the configs have them (HomeLight).
        public const double KerbinOrbit = 13599840256.0;
        public static readonly string[] Yardsticks = { "PHA_Ignavar", "PHA_Cinerath", "PHA_Brisael" };
        public static readonly double[] YardstickOrbits = { 1.7724e16, 2.8063e16, 1.36e10 };

        // The middle of the stretches found (found: the orbit's size in this game, 0 for a world not there), so that one
        // orbit changed by hand moves nothing. 0 when none is there.
        public static double Stretched(double[] found, double[] made)
        {
            List<double> ratios = new List<double>();
            for (int i = 0; i < found.Length && i < made.Length; i++)
                if (found[i] > 0 && made[i] > 0 && !double.IsInfinity(found[i])) ratios.Add(found[i] / made[i]);
            if (ratios.Count == 0) return 0;
            ratios.Sort();
            return ratios[(ratios.Count - 1) / 2];
        }

        // What a home switch, this pack's or another pack's, may be set to for home to stay on Kerbin.
        public static readonly string[] SwitchOffWords = { "", "False", "None", "Off", "No", "0", "Kerbin" };

        public static bool SwitchOff(string set)
        {
            string value = (set ?? "").Trim();
            foreach (string off in SwitchOffWords)
                if (value.Equals(off, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        // True distance inside the sphere of influence; virtualDistance from three SOI outwards. Never nearer than the truth:
        // from farther out than virtualDistance (the map zoomed far out) it is where it is, and shrinks like all else there.
        public static double EffectiveDistance(double trueDistance, double soi, double virtualDistance)
        {
            if (trueDistance <= soi) return trueDistance;
            double far = Math.Max(virtualDistance, trueDistance);
            if (trueDistance >= 3 * soi) return far;
            double t = Math.Log(trueDistance / soi) / Math.Log(3);
            return Math.Exp((1 - t) * Math.Log(trueDistance) + t * Math.Log(far));
        }

        // The least distance, in scaled units, the map camera may keep from what it looks at. Kopernicus gives each world its
        // own (its maxZoom) while the map or the tracking station looks at it, and leaves that number behind when the map
        // turns to a craft: after a look at Phoenix A the map could come no nearer a craft than 2e14 metres. So anywhere a
        // world's limit is not in force, the game's own comes back: in place of the last limit a world was seen to set, and
        // of any farther one. A nearer one that no world set is left as it is.
        public static float MapFloor(float now, float own, bool lookingAtWorld, bool worldLimitOn, float lastWorldSet)
        {
            if (lookingAtWorld && worldLimitOn) return now;
            if (now == lastWorldSet) return own;
            return now > own ? own : now;
        }

        // When the map turns to a world, the game puts the camera no nearer than two of its radii, and the world's own limit
        // is set only after that: the camera stayed nearer until the next turn of the wheel, which then jumped it out.
        public static bool MapTooNear(float distance, float floor, bool lookingAtWorld, bool worldLimitOn)
        {
            return lookingAtWorld && worldLimitOn && distance < floor;
        }

        // The game's own least map distance as read before any world changed it; failing that, the number in its code.
        public const float GameMapFloor = 3f;

        public static float OwnMapFloor(float seen)
        {
            return seen > 0 && seen < 1e6f ? seen : GameMapFloor;
        }

        // Where the map opens beside a craft, in metres. The game opens it a few thousand kilometres from the craft (or where
        // it was last left). Round a star millions of kilometres off nothing on screen changes from there to as near as it
        // goes: the craft's mark keeps its size, the sky stays put and the star is off to one side, so the wheel seemed to do
        // nothing. A craft that high over its world, seen from nearer than a hundredth of its height, gets the map opened
        // three times its distance from the world's centre away instead: the world then lies within about 20 degrees of the
        // middle of the screen whichever way the camera looks, and the orbit round it shows. Within 100,000 km of a world,
        // which takes in every orbit round Kerbin and its moons, and where the player chose a distance on this same orbit,
        // the game's own distance stays (MapMemory keeps track of which is which).
        public const double FarFromWorld = 1e8;     // metres over the world: higher than anything round Kerbin goes
        public const double NothingNear = 0.01;     // a camera nearer than this share of the height sees no change zooming
        public const double OrbitView = 3;          // times the distance from the world's centre

        public static double MapOpening(double distance, double height, double fromCentre, bool sameAsLeft)
        {
            if (sameAsLeft || !(height >= FarFromWorld) || double.IsInfinity(height) || !(fromCentre > 0) || double.IsInfinity(fromCentre)) return distance;
            if (!(distance > 0) || distance >= height * NothingNear) return distance;
            return fromCentre * OrbitView;
        }

        // The orbit a distance was chosen on: the same world, and a size (the semi-major axis, which a coasting craft keeps all
        // the way round even a long ellipse) no more than twice or half as big. Any craft counts, so the other craft of a
        // meeting or a kerbal on EVA keeps the zoom. A jump through a gate, a big burn or the cheat menu makes it another.
        public static bool SameOrbitAsLeft(string leftWorld, double leftSize, string world, double size)
        {
            if (leftWorld == null || leftWorld != world) return false;
            return leftSize > 0 && size > leftSize / 2 && size < leftSize * 2;
        }

        // Unit vector square to the Sun-to-black-hole line and as close to "up" as possible.
        public static Vec3d JetAxis(Vec3d sunToBody, Vec3d up)
        {
            Vec3d s = sunToBody.Normalized;
            Vec3d a = up - s * Vec3d.Dot(up, s);
            if (a.Length < 1e-6)
            {
                Vec3d other = new Vec3d(1, 0, 0);
                a = other - s * Vec3d.Dot(other, s);
                if (a.Length < 1e-6) a = new Vec3d(0, 0, 1);
            }
            return a.Normalized;
        }

        // From the camera to a body's own scaled-space object, in metres: where the renderer will really show it.
        // Anything that has to sit on the body (a star's halo) must be placed with this, not from its world position,
        // which was seen to disagree with the drawn ball by far more than the ball's own size.
        public static Vec3d FromCamera(Vec3d bodyScaled, Vec3d cameraScaled, double metresPerUnit)
        {
            return (bodyScaled - cameraScaled) * metresPerUnit;
        }

        // Same direction from the camera, in scaled units, never farther than radius.
        public static Vec3d ToProxy(Vec3d relativeMetres, double radius)
        {
            double scale = ProxyScale(relativeMetres.x, relativeMetres.y, relativeMetres.z, radius);
            return scale > 0 ? relativeMetres * scale : new Vec3d();
        }

        // What a point is brought nearer by for that; 0 if it is no place at all: right at the camera, or not a number.
        public static double ProxyScale(double x, double y, double z, double radius)
        {
            double len = Math.Sqrt(x * x + y * y + z * z);
            if (!(len > 0) || !(len <= double.MaxValue)) return 0;
            return len > radius * MetresPerScaledUnit ? radius / len : 1 / MetresPerScaledUnit;
        }

        public static double ProxyRadius(double farClip)
        {
            return Math.Min(0.85 * farClip, 1e12);
        }

        // First half of the samples is logarithmic (detail near the hole), second half even (detail at the tip).
        public static List<JetSample> BuildJet(Vec3d axis, Vec3d side, double baseDistance, double length,
                                               int segments, double opening, double wobble, double collimation = 0)
        {
            List<JetSample> list = new List<JetSample>(segments + 1);
            double knee = Math.Max(length / 20, baseDistance * 2);
            int logSegments = segments / 2;
            for (int i = 0; i <= segments; i++)
            {
                double d = i <= logSegments
                    ? baseDistance * Math.Pow(knee / baseDistance, (double)i / logSegments)
                    : knee + (length - knee) * (i - logSegments) / (segments - logSegments);
                list.Add(JetAt(axis, side, baseDistance, length, d, opening, wobble, collimation));
            }
            return list;
        }

        // The jet's half-width at distance d. It leaves the hole as from a nozzle and opens; the gas around it holds it to a
        // curve that widens ever more slowly (as resolved in M87's jet), and from "collimation" on it is a plain cone. 0
        // leaves it a cone all the way. This is its shape in space, and it is drawn just so from near and far. It was once
        // twice as fat by the hole and held to a width on the screen instead, so its edges slid along it with the zoom.
        public static double JetHalfWidth(double d, double baseDistance, double opening, double collimation)
        {
            double spread = collimation > d ? collimation * Math.Pow(d / collimation, 0.65) : d;
            double t = Math.Max(0, Math.Min(1, Math.Log(Math.Max(d, baseDistance) / baseDistance) / 2.6));      // open by 13 launch distances
            return (baseDistance * 0.15 + opening * spread) * (0.12 + 0.88 * t * t * (3 - 2 * t));
        }

        // A number of the jet's own: its length over where it is launched, the same in any units, so the plugin's knots
        // (counted in horizon radii) and its ribbons (in metres) find the same pinches.
        static double JetSeed(double baseDistance, double length)
        {
            return Math.Log(Math.Max(length, baseDistance) / baseDistance) * 7.7;
        }

        // Nothing of the pinching and bending where the jet is launched: it comes in over the next fold and a half out.
        static double Grown(double folds, out double growing)
        {
            double t = Math.Max(0, Math.Min(1, (folds - 1.0) / 1.5));
            growing = t > 0 && t < 1 ? 6 * t * (1 - t) / 1.5 : 0;
            return t * t * (3 - 2 * t);
        }

        // How far the width swells (above 1) or pinches (below), at most BreathShare either way: two slow waves along the
        // jet whose steps a jet's 128 points can still follow.
        public const double BreathShare = 0.17;

        public static double Breath(double folds, double seed)
        {
            double growing, grown = Grown(folds, out growing);
            double wave = 0.6 * Math.Sin(2 * Math.PI * 0.55 * folds + seed) + 0.4 * Math.Sin(2 * Math.PI * 0.95 * folds + 2.7 * seed + 1);
            return 1 + BreathShare * grown * wave;
        }

        // How far the centre line strays to the side, as a share of the distance out (BendShare at most), and how fast
        // that changes with the folds, for the jet's direction.
        const double BendShare = 0.012;

        static void Meander(double folds, double seed, out double bend, out double slope)
        {
            double growing, grown = Grown(folds, out growing);
            double a = 2 * Math.PI * 0.41 * folds + 1.3 * seed + 2, b = 2 * Math.PI * 0.93 * folds + 3.1 * seed;
            double wave = 0.65 * Math.Sin(a) + 0.35 * Math.Sin(b);
            double change = 0.65 * 2 * Math.PI * 0.41 * Math.Cos(a) + 0.35 * 2 * Math.PI * 0.93 * Math.Cos(b);
            bend = grown * wave;
            slope = growing * wave + grown * change;
        }

        // How much of a star's flare to keep at "distance": all of it up to "start", none from "end" on, falling smoothly
        // with the logarithm of the distance between.
        public static double FarFade(double distance, double start, double end)
        {
            if (!(distance > start)) return 1;
            if (!(end > start) || distance >= end) return 0;
            double t = Math.Log(distance / start) / Math.Log(end / start);
            return 1 - t * t * (3 - 2 * t);
        }

        // How much of a ribbon running along "tangent" can be drawn: all of it across the line of sight, none seen nearly
        // end-on, where it has no proper width direction and its pieces pile up into a hard-edged box.
        public static double SideOn(Vec3d tangent, Vec3d fromCamera)
        {
            double sine = Vec3d.Cross(tangent.Normalized, fromCamera.Normalized).Length;
            double t = Math.Max(0, Math.Min(1, (sine - 0.08) / 0.27));
            return t * t * (3 - 2 * t);
        }

        // Relativistic beaming for jet gas moving at beta (a share of light speed), relative to being seen side-on.
        public static double JetDoppler(double cosToViewer, double beta)
        {
            return Math.Max(0.12, Math.Min(2.8, Math.Pow(1.0 / (1.0 - beta * cosToViewer), 2.5)));
        }

        // When the diagnostic line is worth writing: soon after something changed, otherwise once a minute.
        public static bool StatusDue(double now, double last, bool changed)
        {
            return now - last >= (changed ? 5 : 60);
        }

        // A number from a settings file, or the default where it cannot be used. Lengths and distances cannot be zero.
        // How much of a glowing world's light its far ball has, and the rest its ground: as the game fades the one into the other
        // between these two heights (ScaledSpaceFader).
        public static float GlowShare(double height, double fadeStart, double fadeEnd)
        {
            if (!(height > fadeStart)) return 0;
            if (!(fadeEnd > fadeStart)) return 1;
            return (float)Math.Max(0, Math.Min(1, (height - fadeStart) / (fadeEnd - fadeStart)));
        }

        // what is left of a length after as many whole steps as go into it: 0 or more, and less than one step
        public static double Rest(double length, double step)
        {
            double rest = length - Math.Floor(length / step) * step;
            return rest >= step || rest < 0 ? 0 : rest;
        }

        // The head of a DDS file of one of the kinds this pack writes for itself (DXT1, BC4U), and whether the whole picture is there.
        public static bool ReadDds(byte[] file, out int width, out int height, out int copies, out string kind)
        {
            width = height = copies = 0;
            kind = null;
            if (file == null || file.Length < 136 || file[0] != 'D' || file[1] != 'D' || file[2] != 'S' || file[3] != ' ') return false;
            height = BitConverter.ToInt32(file, 12);
            width = BitConverter.ToInt32(file, 16);
            copies = Math.Max(1, BitConverter.ToInt32(file, 28));
            kind = "" + (char)file[84] + (char)file[85] + (char)file[86] + (char)file[87];
            if ((kind != "DXT1" && kind != "BC4U") || width < 4 || height < 4 || width > 8192 || height > 8192 || copies > 14) return false;
            long length = 128;
            for (int i = 0; i < copies; i++)
                length += 8L * ((Math.Max(1, width >> i) + 3) / 4) * ((Math.Max(1, height >> i) + 3) / 4);
            return file.Length == length;
        }

        public static double Setting(string text, double fallback, bool mustBePositive)
        {
            double v;
            if (text == null || !double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return fallback;
            if (double.IsNaN(v) || double.IsInfinity(v) || v < 0 || (mustBePositive && v == 0)) return fallback;
            return v;
        }

        // 0 close in, where another renderer draws the jet, rising to 1 where that one ends. 0 reach: nobody else does.
        public static double Handover(double d, double reach)
        {
            if (!(reach > 0)) return 1;
            double t = Math.Max(0, Math.Min(1, (d - 0.2 * reach) / (0.6 * reach)));     // overlaps its fading tip
            return t * t * (3 - 2 * t);
        }

        // The jet's centre line, direction and half-width at distance d along it.
        public static JetSample JetAt(Vec3d axis, Vec3d side, double baseDistance, double length, double d,
                                      double opening, double wobble, double collimation = 0)
        {
            const double Turns = 2 * Math.PI * 0.9;
            double f = d / length;
            JetSample s = new JetSample();
            s.Distance = d;
            s.Fraction = f;
            s.Folds = Math.Log(Math.Max(d, baseDistance) / baseDistance);
            // Gently bent and pinched along its length, as real jets are where the gas round them focuses them again. The
            // pattern goes by how far out, in folds, so it is there at every scale, and by the jet's own length, so the two
            // jets differ. Nothing of it depends on where it is seen from.
            double seed = JetSeed(baseDistance, length), bend, slope;
            Meander(s.Folds, seed, out bend, out slope);
            s.Offset = axis * d + side * (wobble * d * Math.Sin(Turns * f) + BendShare * d * bend);
            s.Tangent = (axis + side * (wobble * (Math.Sin(Turns * f) + f * Turns * Math.Cos(Turns * f)) + BendShare * (bend + slope))).Normalized;
            s.HalfWidth = JetHalfWidth(d, baseDistance, opening, collimation) * Breath(s.Folds, seed);
            // the bright line stays thinner than the rest of it near the hole
            s.Spine = s.HalfWidth * 1.05 * (collimation > d ? Math.Pow(d / collimation, 0.1) : 1);
            return s;
        }

        // Unit vector that turns a ribbon to face the camera.
        public static Vec3d RibbonSide(Vec3d pointFromCamera, Vec3d tangent)
        {
            // (written out in numbers: this runs for thousands of points a picture)
            double tx = tangent.x, ty = tangent.y, tz = tangent.z, px = pointFromCamera.x, py = pointFromCamera.y, pz = pointFromCamera.z;
            double x = ty * pz - tz * py, y = tz * px - tx * pz, z = tx * py - ty * px, across = x * x + y * y + z * z;
            if (across > 1e-12 * (tx * tx + ty * ty + tz * tz) * (px * px + py * py + pz * pz))
            {
                double one = 1 / Math.Sqrt(across);
                return new Vec3d(x * one, y * one, z * one);
            }
            Vec3d t = tangent.Normalized, s = Vec3d.Cross(t, new Vec3d(1, 0, 0));      // it runs straight at the camera: any side will do
            if (s.Length < 1e-6) s = Vec3d.Cross(t, new Vec3d(0, 0, 1));
            return s.Normalized;
        }

        // Whether there is a sky to draw from this far off the black hole's middle: all the way in to its horizon.
        public static bool SkyShows(double distance, double horizonRadius)
        {
            return distance > horizonRadius;
        }

        // The real (Singularity) black hole can only be drawn if all of it is inside the camera's far plane.
        public static bool NeedsStandIn(double distance, double enclosingRadius, double farClipScaled)
        {
            return (distance + enclosingRadius) / MetresPerScaledUnit > 0.9 * farClipScaled;
        }

        // Whether another mod's shader can run on this machine. If it is loaded, ask it; if it is not loaded yet, take
        // it for what it is today, a shader built for Windows only.
        public static bool OthersCanDraw(bool loaded, bool supported, bool windows)
        {
            return loaded ? supported : windows;
        }

        // Whether a black hole in StellarEffects' list is one of this pack's, whose disk our own config switched off.
        // Other packs' black holes are in the same list, and theirs are not ours to touch.
        public static bool DiskIsOurs(string hole, string body)
        {
            return body != null && (body == hole || body.StartsWith("PHA_", StringComparison.Ordinal));
        }

        // Our particle shader is compiled into a bundle built for Windows. Wherever that cannot run, the material has
        // to be given the game's own shader, or Unity paints the particles solid magenta.
        public static bool NeedsGameShader(bool supported, bool ours, bool windows)
        {
            return !supported || (ours && !windows);
        }

        // Whether to draw the stand-in black hole. "needed": the real one is beyond the far plane. "otherDraws": another
        // renderer (StellarEffects) already draws this hole, which "auto" yields to so there are never two disks.
        public static bool StandInWanted(string mode, bool needed, bool otherDraws)
        {
            if (mode == "never") return false;
            if (mode == "always") return true;
            return needed && !otherDraws;
        }

        // How much slower a clock runs this many horizon radii from the middle of a black hole: 0.01 is one per cent.
        public static double ClockSlowing(double radiiFromCentre)
        {
            return radiiFromCentre <= 1 ? 1 : 1 - Math.Sqrt(1 - 1 / radiiFromCentre);
        }

        public static double DayFade(double altitude, double atmosphereDepth, double sunElevationSine)
        {
            if (atmosphereDepth <= 0 || altitude >= atmosphereDepth) return 1;
            double density = Math.Min(1, 1 - altitude / atmosphereDepth);
            double day = Math.Max(0, Math.Min(1, (sunElevationSine + 0.2) / 0.4));
            day = day * day * (3 - 2 * day);
            return 1 - 0.65 * day * density;       // never below 0.35: Phoenix A is bright enough to see by day
        }

        // Layer 9 (atmosphere) if the camera draws it, else layer 10 (scaled scenery).
        public static int SkyLayerFor(int cameraMask)
        {
            return (cameraMask & (1 << 9)) != 0 ? 9 : 10;
        }

        // Half-width in radians of a star's glint: grows with how bright it appears.
        public static double GlintAngle(double luminosity, double distance)
        {
            if (!(distance > 0)) return 0.008;
            if (!(luminosity > 0)) return 0.0009;
            double near = 1.36e10 / distance;                    // distance of a Kerbin-like orbit, over ours
            double a = 0.0009 + (Math.Log10(luminosity * near * near) + 12) * (0.0041 / 6);
            return Math.Max(0.0009, Math.Min(0.008, a));
        }

        // 1 for a distant point, 0 once the star's real disk is as big as the glint.
        public static double GlintFade(double glintAngle, double trueAngle)
        {
            if (!(glintAngle > 0)) return 0;
            return Math.Max(0, Math.Min(1, 1 - trueAngle / glintAngle));
        }

        // Size and strength of a star's glint. It gives way to the real disk only when the camera can draw it.
        public static void StarGlint(double luminosity, double distance, double radius, double farClipScaled,
                                     out double angle, out double strength)
        {
            double real = Math.Asin(Math.Min(1.0, radius / Math.Max(distance, 1.0)));
            angle = GlintAngle(luminosity, distance);
            if (NeedsStandIn(distance, radius, farClipScaled))
            {
                angle = Math.Max(angle, real);
                strength = 1;
            }
            else strength = GlintFade(angle, real);
        }

        // Half-size in radians of a star's glint. Inside the nucleus it is the true size for its brightness; from outside
        // (Kerbin) every star is made big enough to see, and the brightest a little bigger.
        public static double StarSize(double luminosity, double distance, double outside)
        {
            double near = GlintAngle(luminosity, distance);
            double l = luminosity > 0 ? Math.Log10(luminosity) : -2;
            double far = Math.Max(near, 0.0025 + 0.003 * Math.Max(0, Math.Min(1, (l + 1) / 6)));
            double t = Math.Max(0, Math.Min(1, outside));
            return near + (far - near) * t;
        }

        // Half-length of a star's diffraction spikes: none for dim stars, growing to about eight glints for the brightest.
        public static double SpikeLength(double luminosity, double glintAngle)
        {
            if (!(luminosity > 100)) return 0;
            double k = Math.Max(0, Math.Min(1, (Math.Log10(luminosity) - 2) / 4));
            double fade = Math.Max(0, Math.Min(1, Math.Log10(luminosity) - 2));
            return glintAngle * (2.5 + 6 * k) * fade;
        }

        // The prefabs the Unity kit builds. Only objects with exactly these names are moved: other mods hang their own
        // objects under a body's scaled transform, and a loose "PhoenixA_*" match could grab and misplace one of them.
        public static readonly string[] DecoratorPrefabs = { "PhoenixA_Jets", "PhoenixA_Dust" };

        // ScaledDecorator instantiates a prefab, so its object may carry Unity's "(Clone)" suffix.
        public static bool IsDecoratorPrefab(string name)
        {
            if (name == null) return false;
            foreach (string prefab in DecoratorPrefabs)
                if (name == prefab || name == prefab + "(Clone)") return true;
            return false;
        }

        // The dust sparks are part of the plugin's own disk: off when another renderer draws the disk. The jets prefab is
        // always off: the plugin draws the knots along the jets itself (JetKnots), as Unity's particles piled up at the
        // jets' far ends and could not be moved from here without being drawn at the wrong size.
        public static bool DecoratorShown(string name, bool otherDrawsHole)
        {
            if (name == null) return true;
            if (name.StartsWith("PhoenixA_Jets")) return false;
            return !(otherDrawsHole && name.StartsWith("PhoenixA_Dust"));
        }

        // How far a prefab reaches from its centre, in its own units: the jets run out to their full length, the dust ring
        // to 40 units (PhoenixBundleBuilder.DustOuter) plus its scatter.
        public static double DecoratorExtent(string name, double unitMetres, double northJetMetres, double southJetMetres)
        {
            if (name == null || !(unitMetres > 0)) return 0;
            string n = name.EndsWith("(Clone)") ? name.Substring(0, name.Length - "(Clone)".Length) : name;
            if (n == "PhoenixA_Jets") return Math.Max(northJetMetres, southJetMetres) / unitMetres;
            if (n == "PhoenixA_Dust") return 41;
            return 0;
        }

        // 1 if the whole prefab, centred proxyDistance from the camera and drawn at "scale" scaled units per unit, stays inside
        // the far plane; smaller as more of its far side would be cut off by it.
        public static double DecoratorFit(double proxyDistance, double scale, double extentUnits, double farClip)
        {
            double reach = scale * extentUnits;
            if (!(reach > 0)) return 0;
            double room = 0.98 * farClip - proxyDistance;
            if (!(room > 0)) return 0;
            return Math.Max(0, Math.Min(1, room / reach));
        }

        // Fully drawn once at least all of it fits; fading out over the range where half or more is cut off.
        public static double DecoratorOpacity(double fit)
        {
            double t = Math.Max(0, Math.Min(1, (fit - 0.5) / 0.5));
            return t * t * (3 - 2 * t);
        }

        // Scale to give a Unity prefab authored in "units" (one unit = unitMetres) when it is placed proxyDistance scaled
        // units from the camera but should look as if it were drawnMetres away: its angular size is kept.
        public static double DecoratorScale(double proxyDistance, double drawnMetres, double unitMetres)
        {
            if (!(drawnMetres > 0)) return 0;
            return proxyDistance * unitMetres / drawnMetres;
        }

        // Has single precision spoilt the way from one body to another? seen: as the game's small models stand, real: as the
        // bodies do. Half a percent in the distance is one in the light.
        public static bool Astray(Vec3d seen, Vec3d real)
        {
            return !((seen - real).Length <= 0.005 * real.Length);
        }

        // Magnetar flash, once per 3.76 s spin.
        public static double Pulse(double seconds)
        {
            double phase = seconds / 3.76;
            double c = Math.Max(0, Math.Cos(2 * Math.PI * (phase - Math.Floor(phase))));
            return 0.3 + 0.7 * Math.Pow(c, 8);
        }

        // How far a dust cloud is drawn out: 1 at its farthest point, 7 at closest approach.
        public static double CloudStretch(double distance, double periapsis, double apoapsis)
        {
            if (!(apoapsis > periapsis)) return 1;
            double s = Math.Max(0, Math.Min(1, (apoapsis - distance) / (apoapsis - periapsis)));
            return 1 + 6 * s * s * s * s;
        }

        // Relativistic beaming relative to a side-on view, clamped to a drawable range.
        public static double Beaming(double cosToViewer, double beta)
        {
            double inverse = 1.0 / (1.0 - beta * cosToViewer), boost = inverse * inverse;
            return Math.Max(0.25, Math.Min(2.5, boost));
        }

        // The game tidies an angle into one turn by taking a whole turn off it, or adding one, again and again
        // (UtilMath.ClampRadians and ClampRadiansPI). The angle its transfer planner works out between Phoenix A and a planet
        // of Kerbol is thousands of billions of radians: that takes hours, and past about 6e16, where taking a turn off no
        // longer changes the number, it never ends; nor does it on an infinite angle. This takes the whole turns off at once,
        // exactly, so the game has at most one left to take. An angle the game tidies quickly anyway is left as it is.
        public const double QuickTurns = 1000;

        public static double FewTurns(double radians)
        {
            if (double.IsInfinity(radians)) return double.NaN;
            if (!(Math.Abs(radians) > QuickTurns)) return radians;
            return radians % (2 * Math.PI);
        }
    }
}
