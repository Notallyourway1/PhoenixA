using PhoenixSky;

// Singularity gives every lens a cube map of over 100 MB of video memory the moment a scene loads; with 35 gates that is
// gigabytes. These are the rules for letting one go while its lens is too small on screen to be drawn.
public static class LensMemoryTests
{
    // Singularity draws into a lens's map while the lens is more than a pixel across, by this formula of its own
    public static void APixelIsReckonedAsSingularityReckonsIt()
    {
        // a gate's lens (25.5 units of the scaled space) seen from 35000 units on a 1440-line screen, 60-degree view
        Check.Near(SkyGate.LensPixels(25.5, 35000, 1440, 60), 25.5 / 35000 * 57.29578 * 1440 / 60, 1e-9);
        Check.True(SkyGate.LensPixels(25.5, 0, 1440, 60) > 1e9, "sitting on it, it is as big as can be");
    }

    public static void ALensWakesBeforeSingularityWantsItAndSleepsWellAfter()
    {
        Check.True(!SkyGate.LensNear(0.1, false), "a tenth of a pixel is not near");
        Check.True(SkyGate.LensNear(0.6, false), "woken before it is a pixel across");
        Check.True(SkyGate.LensNear(0.3, true), "not dropped for wavering about the line");
        Check.True(!SkyGate.LensNear(0.2, true), "let go when well under");
    }

    // Singularity draws every lens's map 2048 pixels wide. On a smaller graphics card they are made smaller.
    public static void AWeakerComputerGetsSmallerLensMaps()
    {
        Check.True(SkyGate.LensMapSize("auto", 16191, 32000) == 0, "a 16 GB card is left as it is");
        Check.True(SkyGate.LensMapSize("auto", 12100, 16300) == 0, "so is a 12 GB one");
        Check.True(SkyGate.LensMapSize("auto", 8067, 16300) == 1024, "8 GB: half size");
        Check.True(SkyGate.LensMapSize("auto", 6023, 16300) == 1024, "6 GB: half size");
        Check.True(SkyGate.LensMapSize("auto", 4017, 16300) == 512, "4 GB: quarter size");
        Check.True(SkyGate.LensMapSize("auto", 8067, 8100) == 512, "a PC with 8 GB of memory: quarter size");
        Check.True(SkyGate.LensMapSize("auto", 8067, 11900) == 1024, "one with 12 GB goes by its card");
        Check.True(SkyGate.LensMapSize("auto", 0, 16300) == 0, "a card that will not say is left alone");
    }

    public static void TheSettingCanSayWhichSize()
    {
        Check.True(SkyGate.LensMapSize("high", 2000, 4000) == 0, "high: never smaller");
        Check.True(SkyGate.LensMapSize("medium", 16191, 32000) == 1024, "medium");
        Check.True(SkyGate.LensMapSize(" Low ", 16191, 32000) == 512, "low, however it is typed");
        Check.True(SkyGate.LensMapSize("lwo", 4017, 16300) == 512, "a misspelling is auto");
        Check.True(SkyGate.LensMapSize(null, 16191, 32000) == 0, "no setting is auto");
    }

    // A gate's lens is drawn wider than it was. Its map is kept no longer for that, or gates twice as far off would hold one.
    public static void AGateLensDrawnWiderHoldsItsMapNoLonger()
    {
        // as Singularity gives a lens's radius, in the scaled space's units; every gate has gravity 0.5
        double was = SkyGate.Lens(0.5, 0.3) / SkyMath.MetresPerScaledUnit, wide = SkyGate.Lens(0.5, 0.8) / SkyMath.MetresPerScaledUnit;
        Check.Near(SkyGate.KeptRadius(wide, 0.5, true), was, 1e-6);
        Check.Near(SkyGate.KeptRadius(was / 2, 0.5, true), was / 2, 1e-9);        // one drawn narrower keeps its own
        Check.Near(SkyGate.KeptRadius(144, 1, false), 144, 1e-9);                 // the small black hole is no gate
    }

    // the gates lead round in rings, not only in pairs: A looks into B, B into C, C into A; D into nothing
    public static void AMapIsKeptWhileSomethingNearLooksIntoIt()
    {
        int[] looksInto = { 1, 2, 0, -1 };
        bool[] wanted = new bool[4];
        SkyGate.MapsWanted(new[] { true, false, false, false }, looksInto, wanted);
        Check.True(wanted[0] && wanted[1] && wanted[2] && !wanted[3], "near A: A's own map, B's, which it shows, and C's, which B's is drawn with");
        SkyGate.MapsWanted(new[] { false, false, false, true }, looksInto, wanted);
        Check.True(!wanted[0] && !wanted[1] && !wanted[2] && wanted[3], "near D: only D's, and the others are let go again");
    }
}
