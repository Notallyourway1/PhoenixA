using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// Near a wormhole the pack's stars, jets and black hole went out: Singularity's lens looks at the live picture of the sky only
// from farther off than four of its core's radii. These are the rules that keep it looking.
public static class LensSightTests
{
    const double Gate = 3.5355339;          // a gate's core as Singularity makes it, in the scaled space's units (gravity 0.5)

    public static void FarFromAGateItsLensIsAsSingularityMadeIt()
    {
        Check.Near(SkyGate.LensCore(Gate, 34.7), Gate, 0);
        Check.Near(SkyGate.LensCore(Gate, 14.4), Gate, 0);
    }

    // Singularity compares the two in single precision
    public static void NearAGateItsLensGoesOnLookingAtTheLivePicture()
    {
        for (double away = 14.5; away > 1.3; away -= 0.037)
            Check.True((float)away > 4 * (float)SkyGate.LensCore(Gate, away), "farther than four cores at " + away);
    }

    public static void NothingJumpsOnTheWayIn()
    {
        double last = SkyGate.LensCore(Gate, 15);
        for (double away = 15; away > 1.3; away -= 0.01)
        {
            double core = SkyGate.LensCore(Gate, away);
            Check.True(core <= last && last - core < 0.003, "the core shrinks little by little at " + away);
            last = core;
        }
    }

    public static void ALensThatIsNowhereIsLeftAsItIs()
    {
        Check.Near(SkyGate.LensCore(Gate, double.NaN), Gate, 0);
        Check.Near(SkyGate.LensCore(Gate, 0), Gate, 0);
        Check.Near(SkyGate.LensCore(Gate, double.PositiveInfinity), Gate, 0);
    }

    // The core is as big as the ring on which light goes round: what comes inside that falls in, however small the core. Followed
    // here the way the lens follows it: 35 steps, each a fifth of the way to the middle.
    public static void TheWindowKeepsItsSize()
    {
        foreach (double altitude in new double[] { 77, 60, 45, 35, 25, 20, 14 })
        {
            double away = (altitude + 8) / 6, was = Window(away, Gate), now = Window(away, SkyGate.LensCore(Gate, away));
            Check.True(Math.Abs(now / was - 1) < 0.02, "the window from " + altitude + " km: " + was + " degrees, now " + now);
        }
        // as measured in a picture from 60 km: 28.3 degrees
        Check.Near(Window(68 / 6.0, Gate), 28.3, 1.2);
    }

    static double Window(double away, double core)
    {
        double edge = 0;
        for (double off = 0; off < 180; off += 0.1) if (FallsIn(away, off * Math.PI / 180, core)) edge = off;
        return edge;
    }

    static bool FallsIn(double away, double off, double core)
    {
        double x = -away, y = 0, dx = Math.Cos(off), dy = Math.Sin(off);
        for (int i = 0; i < 35; i++)
        {
            double r = Math.Sqrt(x * x + y * y), step = 0.2 * (r - 0.05 * core), pull = 0.5 / (r * r);
            pull *= Math.Max(0, Math.Min(1, (pull - 0.001) / 0.001)) / 0.2;
            dx -= x / r * pull;
            dy -= y / r * pull;
            double n = Math.Sqrt(dx * dx + dy * dy);
            dx /= n;
            dy /= n;
            double along = -(x * dx + y * dy), beside = x * x + y * y - along * along;
            if (beside < core * core && along > 0 && along - Math.Sqrt(core * core - beside) <= step) return true;
            x += dx * step;
            y += dy * step;
        }
        return false;
    }

    // Singularity's own lens takes whatever has no solid thing behind it for empty sky, so a glow in its copy would only punch a
    // hole in the galaxy. GalacticDisk's version of it lays the two over each other.
    public static void OnlyALensThatKeepsGlowsIsGivenThem()
    {
        Check.True(!SkyGate.LensKeepsGlows("Singularity/BlackHoleAccretionDisk"), "Singularity's own drops them");
        Check.True(SkyGate.LensKeepsGlows("GalacticDisk/SingularityBackground"), "GalacticDisk's keeps them");
        Check.True(!SkyGate.LensKeepsGlows(null), "no lens, nothing to give");
    }

    // Found in a review: StellarEffects switches everything on the small black hole off while it paints its own hole there, the
    // lens with it, and on again once that is out of view. So the lens counted as shown just when it was behind the camera: the
    // sky was painted into its pictures for nobody, and all six sides of one at once with each turn away from the hole.
    public static void ALensThatStellarEffectsCoversIsNotShownTheSky()
    {
        Check.True(SkyGate.LensCovered("true") && SkyGate.LensCovered(" True "), "switched off with all else on the body");
        Check.True(!SkyGate.LensCovered("false") && !SkyGate.LensCovered("False"), "left where it is");
        Check.True(SkyGate.LensCovered(null) && SkyGate.LensCovered("") && SkyGate.LensCovered("perhaps"), "what StellarEffects does unless told otherwise");
        Dictionary<string, bool> covered = new Dictionary<string, bool>();
        foreach (CfgNode n in ConfigTests.All("STELLAREFFECTS_BLACKHOLE:NEEDS[StellarEffects,Singularity,KopernicusExpansion]")) covered[n.Value("body")] = SkyGate.LensCovered(n.Value("hideBody"));
        Check.True(covered.Count == 2 && covered["PHA_X1"], "the small black hole's lens is covered");
        Check.True(!covered["PhoenixA"], "the big one's is seen round the hole");
        string plugin = Path.Combine(TestPaths.Root, Path.Combine("src", "plugin"));
        Check.True(File.ReadAllText(Path.Combine(plugin, "PhoenixSky.cs")).Contains("lensSight = new LensSight(coveredByStellarEffects);"), "the plugin tells which");
        Check.True(File.ReadAllText(Path.Combine(plugin, "LensSight.cs")).Contains("if (l.Covered || l.Object == null || l.Place == null || l.Material == null) continue;"), "and passes over them");
    }

    public static void ALensIsShownTheSkyWhileItIsBigEnoughToSee()
    {
        Check.True(!SkyGate.LensShows(2.5, false) && SkyGate.LensShows(3.5, false), "a few pixels across");
        Check.True(SkyGate.LensShows(2.5, true) && !SkyGate.LensShows(1.5, true), "and no wavering about the line");
        Check.True(!SkyGate.LensLooksRound(20, false) && SkyGate.LensLooksRound(30, false), "its own copy only once it is a sight");
        Check.True(SkyGate.LensLooksRound(20, true) && !SkyGate.LensLooksRound(15, true), "no wavering there either");
        Check.True(!SkyGate.LensShows(double.NaN, true) && !SkyGate.LensLooksRound(double.NaN, true), "nowhere is not on screen");
    }

    // Singularity takes one side of a lens's own copy a frame. Out of a wormhole, for six frames, the window behind showed the
    // sides of the old sky and of the new one with straight edges between them.
    public static void ALensThatIsSuddenlyThereHasAllItsSidesTakenAtOnce()
    {
        Check.True(SkyGate.LensAllAtOnce(500, false, true), "a jump: it fills the view from one frame to the next");
        Check.True(!SkyGate.LensAllAtOnce(30, false, true), "one that grew into view is taken side by side: nobody sees that");
        Check.True(!SkyGate.LensAllAtOnce(500, true, true), "and so is one that has been there");
        Check.True(!SkyGate.LensAllAtOnce(500, true, false) && !SkyGate.LensAllAtOnce(double.NaN, false, true), "nor for one that goes");
    }

    // The hole's flare comes from the corona over the pole on the near side. Seen from its equator, as from Kerbol, neither pole
    // is nearer, and a step up or down threw the flare across the hole.
    public static void TheHolesFlareCrossesItsEquatorWithoutAJump()
    {
        Check.Near(SkyCorona.LampSide(-0.5), 1, 1e-9);          // that end of the axis points at the camera
        Check.Near(SkyCorona.LampSide(0.5), -1, 1e-9);
        Check.Near(SkyCorona.LampSide(0), 0, 1e-9);             // from the equator it is the hole's own middle
        for (double a = -0.5; a < 0.5; a += 0.001)
        {
            double step = SkyCorona.LampSide(a) - SkyCorona.LampSide(a + 0.001);
            Check.True(step >= 0 && step < 0.04, "a jump of " + step + " at " + a);
        }
    }
}
