using System.Collections.Generic;
using PhoenixSky;

// Singularity lists the lenses it is about to draw by their distance from the camera, as a single-precision number, and
// the list takes each distance once. Very far away two lenses come to the same one.
public static class LensStackTests
{
    public static void TwoLensesTheSameDistanceOffEachGetAPlace()
    {
        SortedList<float, int> list = new SortedList<float, int>();
        const float away = 5.841259e14f;          // as in the log that showed it
        for (int i = 0; i < 100; i++) list.Add(SkyGate.FreeDistance(away, list), i);
        Check.True(list.Count == 100, "all taken, got " + list.Count);
        // the list draws farthest first: the ones moved on stay as good as where they were
        Check.True(list.Keys[0] == away && list.Keys[99] - away <= away * 2e-5f, "moved on by " + (list.Keys[99] - away));
    }

    public static void ADistanceNotYetListedIsKeptAsItIs()
    {
        SortedList<float, int> list = new SortedList<float, int>();
        list.Add(12f, 0);
        Check.True(SkyGate.FreeDistance(13f, list) == 13f, "a free one");
        Check.True(SkyGate.FreeDistance(0f, list) == 0f, "at the camera");
    }

    // a lens at no sensible distance must not stop the game in an endless search
    public static void NoDistanceAtAllStillEnds()
    {
        SortedList<float, int> list = new SortedList<float, int>();
        list.Add(float.NaN, 0);
        list.Add(float.PositiveInfinity, 1);
        Check.True(float.IsNaN(SkyGate.FreeDistance(float.NaN, list)), "not a number is given back");
        Check.True(float.IsPositiveInfinity(SkyGate.FreeDistance(float.PositiveInfinity, list)), "so is infinity");
    }
}
