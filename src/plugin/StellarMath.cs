using System;

// Engine-free maths for what the plugin does to StellarEffects' effects (StellarFix.cs).
namespace PhoenixSky
{
    public static class StellarMath
    {
        static readonly Vec3d Up = new Vec3d(0, 1, 0), Right = new Vec3d(1, 0, 0);

        // How much of an effect is kept at this many radii: "floor" from "near" inwards, all of it from "far" outwards,
        // easing between by the logarithm of the distance. Anything that makes no sense leaves the effect whole.
        public static double NearShare(double radii, double near, double far, double floor, double ease)
        {
            if (double.IsNaN(radii) || !(near > 0) || !(far > near)) return 1;
            double t = radii <= near ? 0 : radii >= far ? 1 : Math.Log(radii / near) / Math.Log(far / near);
            return floor + (1 - floor) * Math.Pow(t, ease);
        }

        // How big to draw something made to be seen from "whole" radii or farther: nearer than that smaller by as much, so
        // that it keeps its size on the screen and never closes round the camera, but at least the share "least" of its
        // size. Anything that makes no sense leaves it whole.
        public static double SizeShown(double radii, double whole, double least)
        {
            if (double.IsNaN(radii) || !(whole > 0) || !(least > 0) || !(least < 1)) return 1;
            return Math.Min(1, Math.Max(least, radii / whole));
        }

        // How much brighter to draw it then. Its light is gathered along the line of sight, so at a hundredth of its size it
        // gives a hundredth of its light. share: how much of that is made up for, 0 none .. 1 all.
        public static double LightFor(double size, double share)
        {
            return size > 0 && size < 1 && share > 0 ? Math.Pow(1 / size, Math.Min(1, share)) : 1;
        }

        // How long to draw a tail of length "whole", all in radii. StellarEffects takes a fixed number of steps along it, and
        // the steps of a very long one pass right over the haze round the body: it came out as grain. A tail this many
        // ("reach") times as long as the camera is far already runs to nearly the end of the sky, so it is drawn no longer,
        // but at least as long as "least". Anything that makes no sense leaves it whole.
        public static double TailShown(double whole, double radii, double least, double reach)
        {
            if (double.IsNaN(radii) || double.IsNaN(reach) || !(least > 0)) return whole;
            return Math.Min(whole, Math.Max(least, reach * radii));
        }

        // Where StellarEffects points a tail before it applies the tail's yaw and pitch: against the velocity it takes, and
        // with none (the craft flies round that very body) square to the line to the parent.
        public static Vec3d OtherAxis(Vec3d velocity, Vec3d toParent)
        {
            Vec3d axis = velocity * -1;
            if (Squared(axis) < 1e-10) axis = Squared(toParent) > 1e-10 ? Vec3d.Cross(toParent, Up) : Up;
            if (Squared(axis) < 1e-10) axis = Right;
            return axis.Normalized;
        }

        // The yaw and pitch, in degrees, with which StellarEffects turns its "axis" (of length one) into "want". It turns
        // by the yaw about the normal of the orbit (to the parent, crossed with the axis), then by the pitch about the line
        // square to both. False where that normal is not square to the axis (it stands in "up" for one it cannot work out).
        public static bool TurnTo(Vec3d axis, Vec3d toParent, Vec3d want, out double yaw, out double pitch)
        {
            yaw = 0;
            pitch = 0;
            Vec3d normal = Vec3d.Cross(toParent, axis);
            if (Squared(normal) < 1e-10) normal = Up;
            normal = normal.Normalized;
            if (Math.Abs(Vec3d.Dot(normal, axis)) > 1e-4) return false;
            Vec3d side = Vec3d.Cross(normal, axis), to = want.Normalized;
            double along = Vec3d.Dot(to, axis), across = Vec3d.Dot(to, side), out_ = Vec3d.Dot(to, normal);
            yaw = Math.Atan2(across, along) * 180 / Math.PI;
            pitch = -Math.Asin(Math.Max(-1, Math.Min(1, out_))) * 180 / Math.PI;
            return !to.IsBad && !double.IsNaN(yaw) && !double.IsNaN(pitch) && Squared(to) > 0;
        }

        // A tail's direction: away from the parent, leaning back along the orbit by "lag" degrees.
        public static Vec3d TailDirection(Vec3d fromParent, Vec3d velocity, double lag)
        {
            Vec3d outward = fromParent.Normalized;
            Vec3d along = velocity - outward * Vec3d.Dot(velocity, outward);
            if (!(along.Length > 1e-6 * velocity.Length)) return outward;
            double a = lag * Math.PI / 180;
            return outward * Math.Cos(a) - along.Normalized * Math.Sin(a);
        }

        static double Squared(Vec3d v) { return Vec3d.Dot(v, v); }
    }
}
