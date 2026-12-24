using System;
using PhoenixSky;

// The map opened beside a craft far from the world it goes round: the game opens it some thousands of kilometres from the
// craft, where a craft round a star 3.6 million kilometres off sees nothing that a turn of the wheel would change (the craft's
// mark keeps its size, the sky does not move, the star is off to the side). So there it opens far enough out to show the
// world and the orbit; anywhere a world is near, and any distance the player chose for the same orbit, stays as it was.
public static class MapOpeningTests
{
    const double Opens = 3.6e6;                         // where the game opens the map in a new flight, metres
    const double S1Radius = 3.48e8;                     // the blue star PHA_S1

    public static void BesideACraftFarFromItsStarTheMapShowsTheStar()
    {
        // the user's last flight: round PHA_S1, 3.64e9 m from its centre
        double fromCentre = 3.64e9, height = fromCentre - S1Radius;
        double opened = SkyMath.MapOpening(Opens, height, fromCentre, false);
        Check.Near(opened, SkyMath.OrbitView * fromCentre, 1);
        // the star then lies within 20 degrees of the middle of the screen, whichever way the camera looks
        Check.True(Math.Asin(fromCentre / opened) <= 20 * Math.PI / 180, "the star on screen");
        // round Kerbol as far out as Kerbin, and round Phoenix A itself, the same
        Check.Near(SkyMath.MapOpening(Opens, 1.36e10 - 2.6e8, 1.36e10, false), 3 * 1.36e10, 1e3);
        Check.Near(SkyMath.MapOpening(Opens, 2e15, 2e15 + 2.954e13, false), 3 * (2e15 + 2.954e13), 1e6);
        // and from as near as the player can come, 60 km
        Check.Near(SkyMath.MapOpening(60000, height, fromCentre, false), 3 * fromCentre, 1);
    }

    public static void NearAWorldTheMapOpensWhereItAlwaysHas()
    {
        // low Kerbin orbit, Minmus's height, the edge of Kerbin's reach: all as the game opens them
        Check.Near(SkyMath.MapOpening(Opens, 1e5, 7e5, false), Opens, 0);
        Check.Near(SkyMath.MapOpening(Opens, 4.66e7, 4.72e7, false), Opens, 0);
        Check.Near(SkyMath.MapOpening(Opens, 8.4e7, 8.46e7, false), Opens, 0);
        // high round Kerbin, the player having zoomed right in: still no change near home
        Check.Near(SkyMath.MapOpening(60000, 8e7, 8.06e7, false), 60000, 0);
        // the user's first try, 16,000 km over PHA_S1: the star fills the view, and a few notches out show it
        Check.Near(SkyMath.MapOpening(Opens, 1.6e7, 3.64e8, false), Opens, 0);
        // landed
        Check.Near(SkyMath.MapOpening(Opens, 70, 6e5 + 70, false), Opens, 0);
    }

    public static void ACameraAlreadyFarOutStays()
    {
        double fromCentre = 3.64e9, height = fromCentre - S1Radius;
        foreach (double d in new[] { height * SkyMath.NothingNear, 1e9, 3e10, 1e15 })
            Check.Near(SkyMath.MapOpening(d, height, fromCentre, false), d, 0);
    }

    public static void ADistanceThePlayerChoseIsLeftAlone()
    {
        // zoomed in to 60 km by choice (meeting another craft, say), the map closed and opened again: still 60 km
        double fromCentre = 3.64e9, height = fromCentre - S1Radius;
        Check.Near(SkyMath.MapOpening(60000, height, fromCentre, true), 60000, 0);
        Check.Near(SkyMath.MapOpening(Opens, height, fromCentre, true), Opens, 0);
    }

    public static void TheSameOrbitIsTheSameWorldAndSize()
    {
        // size is the orbit's semi-major axis, which a coasting craft keeps all the way round
        Check.True(SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_S1", 3.64e9), "unchanged");
        Check.True(SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_S1", 3.0e9), "a little lower");
        Check.True(SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_S1", 6.0e9), "a little higher");
        // the user's own case: left at 3.64e8, moved ten times out with the cheat menu
        Check.True(!SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e8, "PHA_S1", 3.64e9), "moved far out");
        Check.True(!SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_S1", 3.64e8), "moved far in");
        Check.True(!SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_R1", 3.64e9), "another world, through a gate");
        Check.True(!SkyMath.SameOrbitAsLeft(null, double.NaN, "PHA_S1", 3.64e9), "nothing remembered");
        Check.True(!SkyMath.SameOrbitAsLeft("PHA_S1", double.NaN, "PHA_S1", 3.64e9), "no size remembered");
        Check.True(!SkyMath.SameOrbitAsLeft("PHA_S1", 3.64e9, "PHA_S1", double.NaN), "no size now");
    }

    // The memory behind it, step by step as the game calls it. Distances in metres.
    const double SFar = 3.64e9, SFarHeight = 3.64e9 - S1Radius, Out = 3 * SFar;

    static double Open(MapMemory m, double now, string world, double size, double height, double fromCentre)
    {
        double want = m.Opened(now, true, false, world, size, height, fromCentre);
        m.Settled(want);
        return want;
    }

    public static void TheMapStillOpensFarOutBesideAFarCraft()
    {
        MapMemory m = new MapMemory();
        Check.Near(Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
        m.Closed(Out, true, "PHA_S1", SFar);
        // closed and opened again, untouched: still far out, and nothing to do
        Check.Near(Open(m, Out, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
    }

    public static void AFarDistanceThePlayerNeverTouchedDoesNotFollowTheCraftHome()
    {
        // far out round PHA_S1, never zoomed, then down to a low orbit round a planet: the game's own distance again
        MapMemory m = new MapMemory();
        Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar);
        m.Closed(Out, true, "PHA_S1", SFar);
        Check.Near(Open(m, Out, "PHA_Hollin", 3.4e5, 1e5, 3.4e5), Opens, 0);
        // and in stock: round Kerbol at Kerbin's distance, then low Kerbin orbit
        MapMemory k = new MapMemory();
        double kerbol = Open(k, Opens, "Sun", 1.36e10, 1.3338e10, 1.36e10);
        Check.Near(kerbol, 3 * 1.36e10, 1e3);
        k.Closed(kerbol, true, "Sun", 1.36e10);
        Check.Near(Open(k, kerbol, "Kerbin", 7e5, 1e5, 7e5), Opens, 0);
    }

    public static void AFarDistanceThePlayerZoomedToIsTheirs()
    {
        // zoomed out a little further from where the map opened: the game keeps that, as it always has
        MapMemory m = new MapMemory();
        Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar);
        m.Closed(2e10, true, "PHA_S1", SFar);
        Check.Near(Open(m, 2e10, "PHA_Hollin", 3.4e5, 1e5, 3.4e5), 2e10, 0);
    }

    public static void AStaleCloseAfterALoadIsNotThePlayersChoice()
    {
        // quickload with the map open: the new flight "closes" the map while starting, before it was ever opened
        MapMemory m = new MapMemory();
        m.Forget();
        m.Closed(Opens, true, "PHA_S1", SFar);
        Check.Near(Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
    }

    public static void AnOrbitChangedWhileTheMapWasOpenIsNotThePlayersChoice()
    {
        // low round PHA_S1 with the map open, moved ten times out with the cheat menu, map closed and opened again
        MapMemory m = new MapMemory();
        Check.Near(Open(m, Opens, "PHA_S1", 3.64e8, 1.6e7, 3.64e8), Opens, 0);
        m.Closed(Opens, true, "PHA_S1", SFar);
        Check.Near(Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
        // through a gate with the map open: the same
        MapMemory g = new MapMemory();
        Open(g, Opens, "PHA_Hollin", 3.4e5, 1e5, 3.4e5);
        g.Closed(Opens, true, "PHA_S1", SFar);
        Check.Near(Open(g, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
    }

    public static void TheDistanceThePlayerChoseStaysOnThatOrbit()
    {
        MapMemory m = new MapMemory();
        Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar);
        m.Closed(6e4, true, "PHA_S1", SFar);                         // zoomed right in, to meet another craft
        Check.Near(Open(m, 6e4, "PHA_S1", SFar, SFarHeight, SFar), 6e4, 0);
        m.Closed(6e4, true, "PHA_S1", SFar);                         // untouched this time: still theirs
        Check.Near(Open(m, 6e4, "PHA_S1", SFar, SFarHeight, SFar), 6e4, 0);
        // the other craft of the meeting, or a kerbal on EVA, on the same orbit: still theirs
        m.Closed(6e4, true, "PHA_S1", SFar);
        Check.Near(Open(m, 6e4, "PHA_S1", SFar * 1.01, SFarHeight, SFar), 6e4, 0);
        // round a long ellipse the craft coasts from periapsis to apoapsis: the same orbit, the same size
        m.Closed(6e4, true, "PHA_S1", SFar);
        Check.Near(Open(m, 6e4, "PHA_S1", SFar, 6e9 - S1Radius, 6e9), 6e4, 0);
        // then a big burn out to a far orbit, made with the map shut: a new orbit
        m.Closed(6e4, true, "PHA_S1", SFar);
        Check.Near(Open(m, 6e4, "PHA_S1", 3e10, 3e10, 3e10), 9e10, 1e3);
    }

    public static void TheAtlasShowsAWorldFromTheGamesOwnDistance()
    {
        // 'Show on map' opens the map on the craft, then turns it to a world: no moving out for the craft first
        MapMemory m = new MapMemory();
        double held = m.Opened(Opens, true, true, "PHA_S1", SFar, SFarHeight, SFar);
        Check.Near(held, Opens, 0);
        m.Settled(held);
        m.Closed(Opens, false, "PHA_S1", SFar);
        // and a far distance set earlier and never touched goes back to the game's own before the turn
        MapMemory n = new MapMemory();
        Open(n, Opens, "PHA_S1", SFar, SFarHeight, SFar);
        n.Closed(Out, true, "PHA_S1", SFar);
        Check.Near(n.Opened(Out, true, true, "PHA_S1", SFar, SFarHeight, SFar), Opens, 0);
    }

    public static void LookingAtSomethingElseChangesNothing()
    {
        // the map opened on a world or another craft: left alone, and nothing remembered when it closes
        MapMemory m = new MapMemory();
        Check.Near(m.Opened(Opens, false, false, "PHA_S1", SFar, SFarHeight, SFar), Opens, 0);
        m.Settled(Opens);
        m.Closed(2e9, false, "PHA_S1", SFar);
        Check.Near(Open(m, 2e9, "PHA_S1", SFar, SFarHeight, SFar), 2e9, 0);   // 2e9 is already far enough out
    }

    public static void TheMapCameraStartingUpDoesNotUndoTheMove()
    {
        // the first map of a game, opened beside the far craft: the camera starts the frame after and puts its own
        // distance back (half the orbit, 1.82e9 m); the move out is made again, and that start-up is no choice of the player's
        MapMemory m = new MapMemory();
        Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar);
        double again = m.Started(SFar / 2);
        Check.Near(again, Out, 1);
        m.Settled(again);
        m.Closed(Out, true, "PHA_S1", SFar);
        Check.Near(Open(m, Out, "PHA_Hollin", 3.4e5, 1e5, 3.4e5), Opens, 0);
        // the first map opened near a world: the camera's own start distance stays, and is still not a choice
        MapMemory n = new MapMemory();
        Open(n, Opens, "PHA_S1", 3.64e8, 1.6e7, 3.64e8);
        double own = n.Started(1.82e8);
        Check.Near(own, 1.82e8, 0);
        n.Settled(own);
        n.Closed(1.82e8, true, "PHA_S1", 3.64e8);
        Check.Near(Open(n, 1.82e8, "PHA_S1", SFar * 20, SFar * 20, SFar * 20), 3 * SFar * 20, 1e3);
        // started with no map seen open (the tracking station): nothing
        MapMemory s = new MapMemory();
        Check.True(double.IsNaN(s.Started(3.6e6)), "nothing to do");
        Check.Near(Open(s, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
    }

    public static void NonsenseInTheMemoryChangesNothing()
    {
        MapMemory m = new MapMemory();
        double d = m.Opened(double.NaN, true, false, "PHA_S1", SFar, SFarHeight, SFar);
        Check.True(double.IsNaN(d), "NaN stays NaN, and the camera is not set");
        m.Settled(d);
        m.Closed(double.NaN, true, "PHA_S1", SFar);
        Check.Near(Open(m, Opens, "PHA_S1", SFar, SFarHeight, SFar), Out, 1);
    }

    public static void NonsenseChangesNothing()
    {
        foreach (double bad in new[] { double.NaN, double.PositiveInfinity, 0, -1e9 })
        {
            Check.True(SkyMath.MapOpening(Opens, bad, 3.64e9, false) == Opens, "height " + bad);
            Check.True(SkyMath.MapOpening(Opens, 3.29e9, bad, false) == Opens, "centre " + bad);
            double d = SkyMath.MapOpening(bad, 3.29e9, 3.64e9, false);
            Check.True(d == bad || double.IsNaN(d) && double.IsNaN(bad), "distance " + bad);
        }
    }
}
