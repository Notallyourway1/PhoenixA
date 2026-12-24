using System;
using PhoenixSky;

// Zooming the map far out and back in: the hole must shrink like everything else once the camera is truly farther than the
// far view, and a world's least zoom distance must not stay behind when the map turns to a craft.
public static class ZoomTests
{
    const double Soi = 3e17, Virtual = 3e20;
    const double SouthJet = 6.171e19;                  // the longer jet, metres
    const float Own = 3f;                               // the game's own least distance, scaled units
    const float HoleFloor = 2e14f / 6000f;              // Phoenix A's maxZoom as Kopernicus keeps it

    public static void FromFartherThanTheFarViewTheHoleIsWhereItIs()
    {
        // from Kerbin and anywhere within the far view nothing changes
        Check.Near(SkyMath.EffectiveDistance(3e18, Soi, Virtual), Virtual, Virtual * 1e-12);
        Check.Near(SkyMath.EffectiveDistance(Virtual, Soi, Virtual), Virtual, Virtual * 1e-12);
        // the map goes out to 7.7e20 metres in a big install
        Check.Near(SkyMath.EffectiveDistance(7.69e20, Soi, Virtual), 7.69e20, 1e6);
        Check.Near(SkyMath.EffectiveDistance(3e21, Soi, Virtual), 3e21, 1e6);
        double last = 0;
        for (double d = 1e15; d < 1e23; d *= 1.05)
        {
            double e = SkyMath.EffectiveDistance(d, Soi, Virtual);
            Check.True(e >= d * (1 - 1e-12), "drawn no nearer than it is at " + d);
            Check.True(e >= last, "never nearer as the camera goes out, at " + d);
            last = e;
        }
        // a far view set below three SOI still meets the outer side without a jump
        double below = SkyMath.EffectiveDistance(3 * Soi * (1 - 1e-9), Soi, 5e17), above = SkyMath.EffectiveDistance(3 * Soi, Soi, 5e17);
        Check.True(Math.Abs(below - above) < 1e-6 * above, "no jump at three SOI with a near far view");
    }

    public static void TheJetsNeverGrowAsTheCameraGoesOut()
    {
        Vec3d sight = new Vec3d(0.72776, -0.67816, 0.10228).Normalized;
        Vec3d axis = SkyMath.JetAxis(sight, new Vec3d(0, 1, 0)), side = Vec3d.Cross(axis, sight).Normalized;
        SkyShapes shapes = new SkyShapes(new SkyLook());
        double last = double.MaxValue;
        for (double d = 9e17; d < 1.1e22; d *= 1.25)
        {
            RecordingMesh[] m;
            SkyLayers l = ShapeTests.Layers(out m);
            Vec3d hole = sight * SkyMath.EffectiveDistance(d, Soi, Virtual);
            shapes.Jets(l, hole, sight, axis, side, 40, 1f);
            double reach = 0;
            foreach (int k in new[] { 9, 10 })
                for (int i = 0; i < m[k].Positions.Count; i++)
                    if (m[k].Colours[i].a >= 1f / 255) reach = Math.Max(reach, RecordingMesh.Angle(m[k].Positions[i], hole));
            Check.True(reach <= last * (1 + 1e-9), "the jets reach " + reach + " rad at " + d + " m, more than nearer in");
            // and once the camera is beyond the far view, no bigger than they really are, but for the least width
            if (d >= Virtual) Check.True(reach <= Math.Atan(SouthJet / d) * 1.05 + 0.006, "no bigger than the truth at " + d);
            last = reach;
        }
    }

    public static void AWorldsZoomLimitDoesNotStayWithACraft()
    {
        // after a look at Phoenix A in the tracking station the map turns to a craft: it may come as near as the game allows
        Check.Near(SkyMath.MapFloor(HoleFloor, Own, false, true, HoleFloor), Own, 0);
        Check.Near(SkyMath.MapFloor(HoleFloor, Own, false, false, HoleFloor), Own, 0);
        // nor does it wait for the map: closed, the next time it opens it is not held far out
        Check.Near(SkyMath.MapFloor(HoleFloor, Own, true, false, HoleFloor), Own, 0);
        // a far limit goes even when it was never seen being set (the game started in the tracking station on that world)
        Check.Near(SkyMath.MapFloor(HoleFloor, Own, false, true, float.NaN), Own, 0);
        // and a world that lets the camera nearer than the game's own (a world of 1 metre maxZoom) does not take that along
        float tiny = 1f / 6000f;
        Check.Near(SkyMath.MapFloor(tiny, Own, false, true, tiny), Own, 0);
    }

    public static void AWorldKeepsItsOwnZoomLimit()
    {
        // looking at a world in the map or the tracking station, its own limit holds: Kopernicus sets it, the pack leaves it
        Check.Near(SkyMath.MapFloor(HoleFloor, Own, true, true, HoleFloor), HoleFloor, HoleFloor * 1e-6);
        Check.Near(SkyMath.MapFloor(10f, Own, true, true, 10f), 10f, 0);
        Check.Near(SkyMath.MapFloor(0.5f, Own, true, true, 0.5f), 0.5f, 0);
        // nearer than the game's own and not a world's leftover: left as another mod set it
        Check.Near(SkyMath.MapFloor(1f, Own, false, true, float.NaN), 1f, 0);
        Check.Near(SkyMath.MapFloor(1f, Own, false, true, 0.5f), 1f, 0);
        Check.Near(SkyMath.MapFloor(Own, Own, false, true, HoleFloor), Own, 0);
    }

    public static void TheCameraGoesOutToAWorldsLimit()
    {
        // Phoenix A looked at again after a craft: the game puts the camera two horizon radii out, nearer than the hole's
        // limit, until the next turn of the wheel jumps it out; it goes out at once instead
        float twoRadii = (float)(2 * 2.954e13 / 6000);
        Check.True(SkyMath.MapTooNear(twoRadii, HoleFloor, true, true), "out to the hole's limit");
        Check.True(!SkyMath.MapTooNear(HoleFloor, HoleFloor, true, true), "at the limit it stays");
        Check.True(!SkyMath.MapTooNear(HoleFloor * 2, HoleFloor, true, true), "farther out it stays");
        // a craft, or a closed map, is never pushed
        Check.True(!SkyMath.MapTooNear(twoRadii, HoleFloor, false, true), "not for a craft");
        Check.True(!SkyMath.MapTooNear(twoRadii, HoleFloor, true, false), "not with the map closed");
        Check.True(!SkyMath.MapTooNear(float.NaN, HoleFloor, true, true), "nothing on nonsense");
    }

    public static void TheGamesOwnZoomLimitIsSane()
    {
        Check.Near(SkyMath.OwnMapFloor(3f), 3f, 0);
        Check.Near(SkyMath.OwnMapFloor(10f), 10f, 0);
        // nothing read, or nonsense: the game's own number from its code
        foreach (float bad in new[] { float.NaN, float.PositiveInfinity, 0f, -5f, 1e9f })
            Check.Near(SkyMath.OwnMapFloor(bad), 3f, 0);
    }
}
