using System;
using System.Collections.Generic;
using PhoenixSky;

// Tests for the engine-free sky maths. Numbers are the ones the pack actually uses.
public static class SkyMathTests
{
    const double Soi = 3e17;                 // Phoenix A sphere of influence
    const double Virtual = 3e20;             // distance the far view is drawn at
    const double Physical = 3e18;            // where the body really sits
    const double NorthJet = 4.011e19;
    const double SouthJet = 6.171e19;

    public static void InsideSystemUsesTrueDistance()
    {
        Check.Near(SkyMath.EffectiveDistance(1.7724e16, Soi, Virtual), 1.7724e16, 1e6);
        Check.Near(SkyMath.EffectiveDistance(Soi, Soi, Virtual), Soi, Soi * 1e-9);
    }

    public static void FromKerbinUsesVirtualDistance()
    {
        Check.Near(SkyMath.EffectiveDistance(Physical, Soi, Virtual), Virtual, Virtual * 1e-9);
    }

    public static void DistanceBlendIsContinuousAndRising()
    {
        double last = 0;
        for (int i = 0; i <= 400; i++)   // the blend runs from 1 to 3 SOI; beyond that it is flat out to the far view
        {
            double d = Soi * Math.Pow(3.0, i / 400.0);
            double eff = SkyMath.EffectiveDistance(d, Soi, Virtual);
            Check.True(eff > last, "effective distance must keep rising at " + d);
            if (last > 0) Check.True(eff / last < 1.1, "no jumps in effective distance");
            last = eff;
        }
    }

    public static void JetAxisIsSquareToSightlineAndPointsNorth()
    {
        // Sun -> Phoenix A in world axes (y up) for inc 42.7, LAN 98, argPe 270
        Vec3d sight = new Vec3d(0.72776, -0.67816, 0.10228);
        Vec3d axis = SkyMath.JetAxis(sight, new Vec3d(0, 1, 0));
        Check.Near(axis.Length, 1, 1e-9);
        Check.Near(Vec3d.Dot(axis, sight.Normalized), 0, 1e-9);
        Check.True(axis.y > 0, "axis leans north");
        // must equal accretionDiskNormal written in the config
        Check.Near(axis.x, 0.67156, 1e-4);
        Check.Near(axis.y, 0.73492, 1e-4);
        Check.Near(axis.z, 0.09438, 1e-4);
    }

    public static void JetAxisSurvivesLookingStraightUp()
    {
        Vec3d axis = SkyMath.JetAxis(new Vec3d(0, 5, 0), new Vec3d(0, 1, 0));
        Check.Near(axis.Length, 1, 1e-9);
        Check.Near(axis.y, 0, 1e-9);
    }

    public static void ProxyKeepsDirectionAndStaysInsideRadius()
    {
        Vec3d near = SkyMath.ToProxy(new Vec3d(6000000, 0, 0), 1e9);
        Check.Near(near.x, 1000, 1e-9);                     // 6000 m per scaled unit
        Vec3d far = SkyMath.ToProxy(new Vec3d(3e20, 4e20, 0), 1e9);
        Check.Near(far.Length, 1e9, 1);
        Check.Near(far.x / far.Length, 0.6, 1e-9);
        // what is no place at all goes where nobody sees it: one such point in a mesh, and none of it is drawn
        foreach (Vec3d bad in new[] { new Vec3d(0, 0, 0), new Vec3d(double.NaN, 5, 5), new Vec3d(5, double.PositiveInfinity, 5), new Vec3d(5, 5, double.NegativeInfinity) })
        {
            Vec3d nowhere = SkyMath.ToProxy(bad, 1e9);
            Check.True(nowhere.x == 0 && nowhere.y == 0 && nowhere.z == 0 && SkyMath.ProxyScale(bad.x, bad.y, bad.z, 1e9) == 0, "a point at " + bad.x + ", " + bad.y + ", " + bad.z + " is drawn");
        }
    }

    public static void DecoratorPrefabsKeepTheirAngularSizeWhereverTheyArePlaced()
    {
        const double Rs = 2.954e13;
        foreach (double drawn in new double[] { 3e20, 1e17, 5e15 })
        {
            double scale = SkyMath.DecoratorScale(8.5e8 * 0.9, drawn, Rs);          // scaled units per authored unit
            Check.Near(scale / (8.5e8 * 0.9), Rs / drawn, Rs / drawn * 1e-9);        // same angle as the real thing
        }
        Check.Near(SkyMath.DecoratorScale(1, 0, Rs), 0, 0);
    }

    public static void ProxyRadiusStaysInsideFarPlane()
    {
        Check.True(SkyMath.ProxyRadius(3e7) < 3e7, "inside far plane");
        Check.True(SkyMath.ProxyRadius(3e7) > 2e7, "but close to it");
        Check.Near(SkyMath.ProxyRadius(1e30), 1e12, 1);
    }

    public static void JetsSpanAboutNineteenDegreesFromKerbin()
    {
        Vec3d sight = new Vec3d(0.72776, -0.67816, 0.10228).Normalized;
        Vec3d axis = SkyMath.JetAxis(sight, new Vec3d(0, 1, 0));
        Vec3d bh = sight * SkyMath.EffectiveDistance(Physical, Soi, Virtual);
        Vec3d north = (bh + axis * NorthJet).Normalized;
        Vec3d south = (bh - axis * SouthJet).Normalized;
        double degrees = Math.Acos(Vec3d.Dot(north, south)) * 180 / Math.PI;
        Check.Near(degrees, 19.2, 0.5);
    }

    public static void JetSamplesRunFromBaseToTipAndWiden()
    {
        Vec3d axis = new Vec3d(0, 1, 0), side = new Vec3d(1, 0, 0);
        List<JetSample> s = SkyMath.BuildJet(axis, side, 1e14, NorthJet, 48, 0.02, 0.03);
        Check.True(s.Count == 49, "segments + 1 samples");
        Check.Near(s[0].Distance, 1e14, 1);
        Check.Near(s[48].Distance, NorthJet, NorthJet * 1e-9);
        Check.Near(s[48].Fraction, 1, 1e-9);
        for (int i = 1; i < s.Count; i++)
        {
            Check.True(s[i].Distance > s[i - 1].Distance, "distance rises");
            Check.True(s[i].HalfWidth > s[i - 1].HalfWidth, "width rises");
            Check.True(!s[i].Offset.IsBad && !s[i].Tangent.IsBad, "finite");
        }
        // precession bends it sideways, but only slightly
        double bend = 0;
        foreach (JetSample j in s) bend = Math.Max(bend, Math.Abs(j.Offset.x) / j.Distance);
        Check.True(bend > 0.005 && bend < 0.05, "gentle S bend, got " + bend);
    }

    public static void RibbonSideNeverCollapses()
    {
        Vec3d s = SkyMath.RibbonSide(new Vec3d(0, 1e18, 0), new Vec3d(0, 1, 0)); // looking down the jet
        Check.Near(s.Length, 1, 1e-9);
        Vec3d t = SkyMath.RibbonSide(new Vec3d(0, 0, 1e18), new Vec3d(0, 1, 0));
        Check.Near(Vec3d.Dot(t, new Vec3d(0, 1, 0)), 0, 1e-9);
        Check.Near(Vec3d.Dot(t, new Vec3d(0, 0, 1)), 0, 1e-9);
    }

    public static void StandInOnlyWhenRealBlackHoleCannotBeDrawn()
    {
        double enclosing = 1.842e15;
        Check.True(SkyMath.NeedsStandIn(1.7724e16, enclosing, 3e7), "planet distance, short far plane");
        Check.True(!SkyMath.NeedsStandIn(1.7724e16, enclosing, 1e30), "unlimited far plane");
        Check.True(SkyMath.NeedsStandIn(Physical, enclosing, 3e12), "from Kerbin");
    }

    // The map's camera goes as near to a body as twice its radius, and a craft nearer still. Switched off any sooner than
    // the horizon, the jets, the dust, the stars and the gates (and the hole, where the stand-in draws it) would all
    // vanish at once on the way in.
    public static void TheSkyIsThereAsCloseAsAnyCameraGets()
    {
        const double Rs = 2.954e13;
        Check.True(SkyMath.SkyShows(2 * Rs, Rs), "the map's camera, zoomed all the way in");
        Check.True(SkyMath.SkyShows(1.01 * Rs, Rs), "a craft just outside the horizon");
        Check.True(!SkyMath.SkyShows(0.5 * Rs, Rs), "not from inside it");
        Check.True(!SkyMath.SkyShows(double.NaN, Rs), "nor from nowhere");
    }

    public static void SkyFadesOnlyInDaylitAir()
    {
        Check.Near(SkyMath.DayFade(80000, 70000, 1), 1, 1e-9);      // above the air
        Check.True(SkyMath.DayFade(0, 70000, 1) < 0.5 && SkyMath.DayFade(0, 70000, 1) >= 0.3, "noon on the ground: dimmed but still there");
        Check.Near(SkyMath.DayFade(0, 70000, -1), 1, 1e-9);         // night
        Check.Near(SkyMath.DayFade(0, 0, 1), 1, 1e-9);              // airless
    }

    // Singularity reflects only layer 10 (1024), so the sky goes on the atmosphere layer when it can.
    public static void SkyUsesALayerSingularityDoesNotReflect()
    {
        Check.True(SkyMath.SkyLayerFor((1 << 9) | (1 << 10)) == 9, "atmosphere layer when the camera draws it");
        Check.True(SkyMath.SkyLayerFor(1 << 10) == 10, "otherwise scaled scenery");
    }

    // As in M87's jet: launched narrow, widening as a parabola while the gas around squeezes it, then a plain cone.
    public static void JetsCollimateFromAParabolaIntoACone()
    {
        const double Rs = 2.954e13, Base = 3 * Rs, Opening = 0.018, Break = 1e4 * Rs;
        Check.True(SkyMath.JetHalfWidth(Base, Base, Opening, Break) < 4 * Rs, "narrow where it is launched");
        Check.True(SkyMath.JetHalfWidth(100 * Rs, Base, Opening, Break) > 3 * Opening * 100 * Rs, "flared near the hole");
        Check.Near(SkyMath.JetHalfWidth(100 * Break, Base, Opening, Break), Opening * 100 * Break, Opening * Break);
        double before = SkyMath.JetHalfWidth(Break * 0.999, Base, Opening, Break), after = SkyMath.JetHalfWidth(Break * 1.001, Base, Opening, Break);
        Check.True(after >= before && (after - before) / after < 0.01, "no step where the parabola ends");
        double last = 0;
        for (double d = Base; d < 1e6 * Rs; d *= 1.3)
        {
            double w = SkyMath.JetHalfWidth(d, Base, Opening, Break);
            Check.True(w > last, "always widening, at " + d);
            last = w;
        }
        Check.Near(SkyMath.JetHalfWidth(100 * Rs, Base, Opening, 0), Base * 0.15 + Opening * 100 * Rs, 1);   // no collimation asked
    }

    // Gas at three quarters of light speed: the jet coming towards you outshines the one going away many times over.
    public static void TheApproachingJetOutshinesTheOther()
    {
        double toward = SkyMath.JetDoppler(0.707, 0.75), away = SkyMath.JetDoppler(-0.707, 0.75);
        Check.True(toward / away > 4, "ratio " + toward / away);
        Check.Near(SkyMath.JetDoppler(0, 0.75), 1, 1e-9);
        Check.True(away >= 0.1 && toward <= 3, "still drawable");
        Check.True(SkyMath.JetDoppler(0.707, 0.4) < toward, "the slower sheath is boosted less");
    }

    // Near the hole another renderer draws the jet; ours fades in beyond it instead of doubling it.
    // A star pack gave Kerbol a flare that never dims: from Phoenix A it blazed like a nearby sun.
    public static void ADistantStarsFlareFadesAway()
    {
        const double Start = 2e12, End = 5e13;
        Check.Near(SkyMath.FarFade(1.36e10, Start, End), 1, 1e-12);       // from Kerbin: untouched
        Check.Near(SkyMath.FarFade(1.2e11, Start, End), 1, 1e-12);        // from Eeloo's distance: untouched
        Check.Near(SkyMath.FarFade(3e18, Start, End), 0, 1e-12);          // from Phoenix A: gone
        double last = 1;
        for (double d = 1e12; d < 1e14; d *= 1.3)
        {
            double f = SkyMath.FarFade(d, Start, End);
            Check.True(f <= last + 1e-12 && f >= 0 && f <= 1, "falls steadily, " + f + " at " + d);
            last = f;
        }
        Check.Near(SkyMath.FarFade(1e13, 2e12, 2e12), 0, 1e-12);          // a bad pair of settings still gives 0 or 1
    }

    public static void TheNearJetIsHandedOver()
    {
        Check.Near(SkyMath.Handover(1e15, 0), 1, 1e-9);          // nobody else draws it
        Check.Near(SkyMath.Handover(1e15, 1e16), 0, 1e-9);
        Check.Near(SkyMath.Handover(2e16, 1e16), 1, 1e-9);
        double half = SkyMath.Handover(5e15, 1e16);
        Check.True(half > 0.3 && half < 0.7, "fading between, " + half);
    }

    public static void ApproachingJetIsBrighter()
    {
        double toward = SkyMath.Beaming(0.8, 0.9);
        double side = SkyMath.Beaming(0.0, 0.9);
        double away = SkyMath.Beaming(-0.8, 0.9);
        Check.True(toward > side && side > away, "ordering");
        Check.Near(side, 1, 1e-9);
        Check.True(toward <= 2.5 && away >= 0.25, "clamped to something drawable");
    }
}
