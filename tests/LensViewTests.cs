using System;
using PhoenixSky;

// How far round a ring of one-way gates the pictures are drawn, and which of them are then kept.
public static class LensViewTests
{
    // Singularity's own walk: drawing a gate's picture, once a frame, draws the one it shows too, and so on
    static int Drawn(ViewDepth depth, int ring, bool ours, int near)
    {
        bool[] done = new bool[ring];
        int count = 0;
        Draw(depth, done, ref count, near, ours);
        return count;
    }

    static void Draw(ViewDepth depth, bool[] done, ref int count, int lens, bool ours)
    {
        if (!depth.Enter(ours)) return;
        if (!done[lens])
        {
            done[lens] = true;
            count++;
            Draw(depth, done, ref count, (lens + 1) % done.Length, ours);
        }
        depth.Leave();
    }

    public static void NearAGateOfARingOnlyItAndTheOneItShowsAreDrawn()
    {
        Check.Near(Drawn(new ViewDepth(), 9, true, 0), 2, 0);
        Check.Near(Drawn(new ViewDepth(), 4, true, 3), 2, 0);
        Check.Near(Drawn(new ViewDepth(), 2, true, 1), 2, 0);
    }

    public static void TheNextFrameIsFollowedAfresh()
    {
        ViewDepth depth = new ViewDepth();
        Drawn(depth, 9, true, 0);
        Check.Near(Drawn(depth, 9, true, 0), 2, 0);
    }

    public static void AnotherModsWormholesAreLeftToRunTheirCourse()
    {
        ViewDepth depth = new ViewDepth();
        Check.Near(Drawn(depth, 5, false, 0), 5, 0);
        // one of ours just before it does not hold theirs back
        Drawn(depth, 9, true, 0);
        Check.Near(Drawn(depth, 5, false, 0), 5, 0);
    }

    public static void WhenOnlyOneStepIsDrawnOnlyThatStepsPictureIsKept()
    {
        int[] ring = { 1, 2, 3, 0 };
        bool[] wanted = new bool[4];
        SkyGate.MapsWanted(new[] { true, false, false, false }, ring, wanted, true);
        Check.True(wanted[0] && wanted[1] && !wanted[2] && !wanted[3], "A's and B's, and no others");
        SkyGate.MapsWanted(new[] { false, false, false, true }, ring, wanted, true);
        Check.True(wanted[3] && wanted[0] && !wanted[1] && !wanted[2], "D's and A's");
    }

    public static void WhileARingIsDrawnAllRoundEveryLensAheadIsTraced()
    {
        int[] looksInto = { -1, -1, -1, -1 };
        SkyGate.Trace(new[] { true, false, false, false }, looksInto, delegate(int i) { return (i + 1) % 4; }, false);
        Check.True(looksInto[0] == 1 && looksInto[1] == 2 && looksInto[2] == 3 && looksInto[3] == 0, "all the way round");
    }

    public static void OneDeepOnlyTheNearLensIsAsked()
    {
        int asked = 0;
        int[] looksInto = { -1, -1, -1, -1 };
        SkyGate.Trace(new[] { true, false, false, false }, looksInto, delegate(int i) { asked++; return (i + 1) % 4; }, true);
        Check.True(asked == 1 && looksInto[0] == 1 && looksInto[1] < 0, "one asked, one answered: " + asked);
    }

    public static void AOneWayRoadEndsWhereNothingIsShown()
    {
        int[] road = { 1, 2, -1 }, looksInto = { -1, -1, -1 };
        SkyGate.Trace(new[] { true, false, false }, looksInto, delegate(int i) { return road[i]; }, false);
        Check.True(looksInto[0] == 1 && looksInto[1] == 2 && looksInto[2] < 0, "to the end and no farther");
    }
}
