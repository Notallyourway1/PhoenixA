namespace PhoenixSky
{
    // Keeps the game's transfer planner from freezing it. With the map open, the Maneuver Tool works out when the next
    // transfer from the craft's world to its neighbours opens (TransferMath.AlignmentTime). For a craft round Phoenix A,
    // three billion billion metres from Kerbol, the angle that gives is thousands of billions of radians, and the game's
    // UtilMath.ClampRadians tidies it one turn at a time: the game stood still for hours. ClampRadiansPI works the same way.
    // Before either runs, a huge angle loses its whole turns at once (SkyMath.FewTurns); every other angle is left alone.
    static class AngleGuard
    {
        public static void Hook()
        {
            Patches.Fit("the game may freeze for hours with the map open round Phoenix A", delegate
            {
                Patches.Before(Patches.Method(typeof(UtilMath), "ClampRadians", 1), typeof(AngleGuard), "FewTurns");
                Patches.Before(Patches.Method(typeof(UtilMath), "ClampRadiansPI", 1), typeof(AngleGuard), "FewTurns");
            });
        }

        // Harmony hands the angle over as __0, by reference, before the game's own loop sees it.
        static void FewTurns(ref double __0) { __0 = SkyMath.FewTurns(__0); }
    }
}
