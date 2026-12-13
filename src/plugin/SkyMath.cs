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

        // True distance inside the sphere of influence; virtualDistance from three SOI outwards.
        public static double EffectiveDistance(double trueDistance, double soi, double virtualDistance)
        {
            if (trueDistance <= soi) return trueDistance;
            if (trueDistance >= 3 * soi) return virtualDistance;
            double t = Math.Log(trueDistance / soi) / Math.Log(3);
            return Math.Exp((1 - t) * Math.Log(trueDistance) + t * Math.Log(virtualDistance));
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
            double len = relativeMetres.Length;
            if (!(len > 0) || double.IsInfinity(len)) return new Vec3d();
            double d = Math.Min(len / MetresPerScaledUnit, radius);
            return relativeMetres * (d / len);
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

        // The jet's half-width at distance d: the gas around it squeezes it into a parabola near the hole (the shape
        // resolved in M87's jet), and from "collimation" on it is a plain cone. 0 leaves it a cone all the way.
        public static double JetHalfWidth(double d, double baseDistance, double opening, double collimation)
        {
            double spread = collimation > d ? Math.Sqrt(d * collimation) : d;
            return baseDistance * 0.15 + opening * spread;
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
            s.Offset = axis * d + side * (wobble * d * Math.Sin(Turns * f));
            s.Tangent = (axis + side * (wobble * (Math.Sin(Turns * f) + f * Turns * Math.Cos(Turns * f)))).Normalized;
            s.HalfWidth = JetHalfWidth(d, baseDistance, opening, collimation);
            return s;
        }

        // Unit vector that turns a ribbon to face the camera.
        public static Vec3d RibbonSide(Vec3d pointFromCamera, Vec3d tangent)
        {
            Vec3d t = tangent.Normalized;
            Vec3d s = Vec3d.Cross(t, pointFromCamera.Normalized);
            if (s.Length < 1e-6)
            {
                s = Vec3d.Cross(t, new Vec3d(1, 0, 0));
                if (s.Length < 1e-6) s = Vec3d.Cross(t, new Vec3d(0, 0, 1));
            }
            return s.Normalized;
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

        // The dust sparks are part of the plugin's own disk: off when another renderer draws the disk. The jets stay.
        public static bool DecoratorShown(string name, bool otherDrawsHole)
        {
            return !(otherDrawsHole && name != null && name.StartsWith("PhoenixA_Dust"));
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
    }
}
