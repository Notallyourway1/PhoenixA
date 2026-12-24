using PhoenixSky;

// A gate sends a craft on once it is climbing away without the mark of having come through. That mark is not saved, and a
// new craft has none: a quickload or a spacewalk just after arriving sent the craft, or only the kerbal, straight back.
public static class GateMarkTests
{
    public static void ACraftTakenOverOnItsWayUpIsMarkedAsAlreadyThrough()
    {
        GateMark w = new GateMark();
        w.TakenOver(false);
        Check.True(w.Look(4e6) == GateMark.Say.Wait, "the gate waits until the way it goes is sure");
        Check.True(w.Look(4e6) == GateMark.Say.Mark, "climbing: it has been through");
        Check.True(w.Look(4e6) == GateMark.Say.Nothing, "marked once");
    }

    public static void ACraftOnItsWayDownStillGoesThroughAtItsLowest()
    {
        GateMark w = new GateMark();
        w.TakenOver(false);
        w.Look(-4e6);
        Check.True(w.Look(-4e6) == GateMark.Say.Nothing, "going down: the gate does its work");
        Check.True(w.Look(4e6) == GateMark.Say.Nothing && w.Look(4e6) == GateMark.Say.Nothing, "and is not held up at the lowest point");
    }

    // a craft just loaded, or a kerbal just stepped out, may have no orbit yet, or one from before
    public static void TheGateWaitsForAnOrbitItCanTrust()
    {
        GateMark w = new GateMark();
        w.TakenOver(false);
        Check.True(w.Look(double.NaN) == GateMark.Say.Wait, "no orbit");
        Check.True(w.Look(0) == GateMark.Say.Wait, "nor going either way");
        Check.True(w.Look(-1) == GateMark.Say.Wait, "one frame of down");
        Check.True(w.Look(1) == GateMark.Say.Wait, "then up: not settled");
        Check.True(w.Look(1) == GateMark.Say.Mark, "up twice");
    }

    public static void ACraftNobodyJustTookOverIsLeftToTheGate()
    {
        GateMark w = new GateMark();
        Check.True(w.Look(5) == GateMark.Say.Nothing && w.Look(5) == GateMark.Say.Nothing, "flown all along");
        w.TakenOver(false);
        w.Forget();
        Check.True(w.Look(5) == GateMark.Say.Nothing && w.Look(5) == GateMark.Say.Nothing, "or no longer near a gate");
    }

    // saved with the craft, or handed on to a kerbal or a piece that has left it: true whichever way it is going, as on a low
    // orbit that never leaves the gate
    public static void ACraftKnownToHaveComeThroughIsMarkedAtOnce()
    {
        foreach (double along in new[] { -4e6, 4e6, 0, double.NaN })
        {
            GateMark w = new GateMark();
            w.TakenOver(true);
            Check.True(w.Look(along) == GateMark.Say.Mark, "at once, going " + along);
            Check.True(w.Look(along) == GateMark.Say.Nothing, "once, going " + along);
        }
    }

    public static void EachCraftTakenOverIsLookedAtAfresh()
    {
        GateMark w = new GateMark();
        w.TakenOver(false);
        w.Look(1);
        w.TakenOver(false);
        Check.True(w.Look(1) == GateMark.Say.Wait, "the look before was at another craft");
        Check.True(w.Look(1) == GateMark.Say.Mark, "then as ever");
    }
}