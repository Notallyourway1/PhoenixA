using System;
using System.Collections.Generic;
using PhoenixSky;

// The heat on a craft depends on how far off its star is, and the heat code reads that from the small models of the bodies
// the map is made of. Those are placed from the camera, in single precision: with the map zoomed far out (or looking at
// something far away) a world and its star end up on the same spot, the light becomes infinite, and the craft burns up.
public static class HeatGuardTests
{
    const double Unit = 6000;                // metres in one unit of the map's space

    // where a body's model stands, seen from a camera
    static Vec3d Model(Vec3d body, Vec3d camera)
    {
        Vec3d at = (body - camera) * (1 / Unit);
        return new Vec3d((float)at.x, (float)at.y, (float)at.z);
    }

    // the way from one body to another as the heat code gets it, in metres
    static Vec3d Seen(Vec3d from, Vec3d to, Vec3d camera) { return (Model(to, camera) - Model(from, camera)) * Unit; }

    static IEnumerable<Vec3d> Directions()
    {
        Random random = new Random(7);
        for (int i = 0; i < 200; i++)
        {
            double z = 2 * random.NextDouble() - 1, a = 2 * Math.PI * random.NextDouble(), r = Math.Sqrt(1 - z * z);
            yield return new Vec3d(r * Math.Cos(a), z, r * Math.Sin(a));
        }
    }

    // how far worlds are from their stars: Corrim, Brisael, Kerbin, Solvash, Ghorran, Vardusk
    static readonly double[] Orbits = { 1.29e9, 1.36e10, 13599840256.0, 5.7e9, 1.2e12, 3e15 };

    public static void ZoomedRightOutTheModelsFallTogether()
    {
        int together = 0;
        foreach (Vec3d way in Directions())
            if (Seen(new Vec3d(), new Vec3d(1.2e10, 1e8, 6.4e9), way * 1e18).Length == 0) together++;
        Check.True(together > 50, "Kerbin and Kerbol share one spot from " + together + " of 200 sides, 1e18 m out");
    }

    public static void EveryWrongDistanceIsNoticedAndCentringOnTheCraftCuresIt()
    {
        foreach (double orbit in Orbits)
            foreach (Vec3d way in Directions())
                for (double zoom = 1e7; zoom < 1e19; zoom *= 3)
                {
                    Vec3d world = new Vec3d(), star = new Vec3d(orbit * 0.8, orbit * 0.1, Math.Sqrt(1 - 0.65) * orbit), camera = new Vec3d(way.z, way.x, way.y) * zoom;
                    Vec3d seen = Seen(world, star, camera), real = star - world;
                    double light = real.Length / Math.Max(seen.Length, 1e-9);
                    light *= light;
                    if (light > 1.02 || light < 0.98)
                        Check.True(SkyMath.Astray(seen, real), "light " + light.ToString("G3") + " times too strong goes unnoticed at zoom " + zoom.ToString("G3"));
                    // with the craft as the middle of the map's space instead of the camera
                    Vec3d craft = new Vec3d(7e5, 2e5, -1e5);
                    Vec3d right = Seen(world, star, craft);
                    Check.True(!SkyMath.Astray(right, real), "centred on the craft all is well");
                    Check.Near(real.Length / right.Length, 1, 1e-4);
                }
    }

    // nearly always there is nothing to put right, and then nothing is touched
    public static void OrdinaryViewsAreLeftAlone()
    {
        foreach (double orbit in Orbits)
            foreach (Vec3d way in Directions())
                for (double zoom = 1; zoom < 1e12; zoom *= 5)
                {
                    Vec3d star = new Vec3d(orbit, 0, 0), camera = new Vec3d(way.x, way.y, way.z) * zoom;
                    Check.True(!SkyMath.Astray(Seen(new Vec3d(), star, camera), star), "zoom " + zoom.ToString("G3") + ", star " + orbit.ToString("G3") + " m away");
                }
    }

    public static void BrokenNumbersCountAsWrong()
    {
        Vec3d real = new Vec3d(1.36e10, 0, 0);
        Check.True(SkyMath.Astray(new Vec3d(double.NaN, 0, 0), real), "not a number");
        Check.True(SkyMath.Astray(new Vec3d(double.PositiveInfinity, 0, 0), real), "infinite");
        Check.True(SkyMath.Astray(new Vec3d(), real), "on the same spot");
        Check.True(!SkyMath.Astray(new Vec3d(), new Vec3d()), "a star and itself");
    }
}
