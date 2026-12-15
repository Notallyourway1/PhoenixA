using System;
using PhoenixSky;

// The game tidies angles one turn at a time. Its transfer planner, with a craft round Phoenix A and the map open, handed it
// an angle that took hours: the game stood still (seen on plain KSP 1.12.5, 2026-12-15). AngleGuard hands the game
// SkyMath.FewTurns of the angle instead. These copy the game's two loops, as read from its code.
public static class AngleTests
{
    const double Turn = 2 * Math.PI;

    // UtilMath.ClampRadians, counting its steps; gives up after "most"
    static double Clamp(double a, long most, out long steps)
    {
        steps = 0;
        while (a > Turn && steps < most) { a -= Turn; steps++; }
        while (a < 0 && steps < most) { a += Turn; steps++; }
        return a;
    }

    // UtilMath.ClampRadiansPI: it takes off half a turn at a time
    static double ClampPI(double a, long most, out long steps)
    {
        steps = 0;
        while (a > Math.PI && steps < most) { a -= Math.PI; steps++; }
        while (a < -Math.PI && steps < most) { a += Math.PI; steps++; }
        return a;
    }

    // the planner's target phase angle (TransferMath.AlignmentTime) from an orbit of radius "from" to one of "to"
    static double PlannerAngle(double from, double to) { return Math.PI * (1 - Math.Pow((from + to) / (2 * to), 1.5)); }

    const double PhoenixA = 3e18, Kerbin = 13599840256.0, Moho = 5263138304.0;

    public static void ThePlannerRoundPhoenixAGaveTheGameHoursOfWork()
    {
        foreach (double to in new[] { Kerbin, Moho })
        {
            double turns = Math.Abs(PlannerAngle(PhoenixA, to)) / Turn;
            Check.True(turns > 1e11, "about " + turns.ToString("G3") + " turns to take off one by one");
        }
    }

    public static void AfterFewTurnsTheGameHasAtMostOneOrTwoStepsLeft()
    {
        Random random = new Random(3);
        double[] fixedOnes = { PlannerAngle(PhoenixA, Kerbin), PlannerAngle(PhoenixA, Moho), 1000.0001, -1000.0001, 6e16, -6e16, 1e300, -1e300, double.MaxValue, -double.MaxValue };
        for (int i = 0; i < 2000 + fixedOnes.Length; i++)
        {
            double a = i < fixedOnes.Length ? fixedOnes[i] : (random.Next(2) == 0 ? 1 : -1) * Math.Pow(10, 3 + 297 * random.NextDouble());
            double small = SkyMath.FewTurns(a);
            long steps;
            double r = Clamp(small, 10, out steps);
            Check.True(steps <= 1 && r >= 0 && r <= Turn, a.ToString("R") + " tidied to " + r.ToString("R") + " in " + steps + " steps");
            r = ClampPI(small, 10, out steps);
            Check.True(steps <= 2 && r >= -Math.PI && r <= Math.PI, a.ToString("R") + " tidied to " + r.ToString("R") + " in " + steps + " half turns");
        }
    }

    public static void AnglesTheGameTidiesQuicklyAreLeftExactlyAsTheyAre()
    {
        Random random = new Random(5);
        for (int i = 0; i < 5000; i++)
        {
            double a = (random.NextDouble() * 2 - 1) * SkyMath.QuickTurns;
            Check.True(SkyMath.FewTurns(a).Equals(a), a.ToString("R") + " left alone");
        }
        foreach (double a in new[] { 0.0, -0.0, Turn, -Turn, Math.PI, SkyMath.QuickTurns, -SkyMath.QuickTurns })
            Check.True(SkyMath.FewTurns(a).Equals(a), a.ToString("R") + " left alone");
    }

    public static void WhereTheGameFinishesItGetsTheSameAnswer()
    {
        Random random = new Random(9);
        for (int i = 0; i < 300; i++)
        {
            double a = (random.Next(2) == 0 ? 1 : -1) * Math.Pow(10, 3 + 3 * random.NextDouble());    // up to a million
            long steps, none;
            double stock = Clamp(a, long.MaxValue, out steps), ours = Clamp(SkyMath.FewTurns(a), 10, out none);
            // the game's own loop rounds at every step, by up to the spacing of numbers as big as the angle: over many
            // steps its answer drifts that much from the exact one
            double drift = 1e-12 + steps * Math.Abs(a) * 2.3e-16, apart = Math.Abs(stock - ours);
            Check.True(Math.Min(apart, Turn - apart) < drift, a.ToString("R") + ": the game " + stock.ToString("R") + ", now " + ours.ToString("R"));
            stock = ClampPI(a, long.MaxValue, out steps); ours = ClampPI(SkyMath.FewTurns(a), 10, out none);
            drift = 1e-12 + steps * Math.Abs(a) * 2.3e-16; apart = Math.Abs(stock - ours);
            Check.True(Math.Min(apart, Turn - apart) < drift, a.ToString("R") + " in half turns: the game " + stock.ToString("R") + ", now " + ours.ToString("R"));
        }
    }

    public static void NeitherInfinityNorNotANumberHangsTheGame()
    {
        foreach (double a in new[] { double.PositiveInfinity, double.NegativeInfinity, double.NaN })
        {
            long steps;
            double r = Clamp(SkyMath.FewTurns(a), 10, out steps);
            Check.True(steps == 0 && double.IsNaN(r), a + " gives no number at once instead of a loop without end");
            r = ClampPI(SkyMath.FewTurns(a), 10, out steps);
            Check.True(steps == 0 && double.IsNaN(r), a + " in half turns too");
        }
    }
}
