using System;

namespace PhoenixSky
{
    // The ground of a world that is being pulled apart shakes: now and then, never for long, mostly lightly. When and how is worked
    // out from the time alone. Engine-free; ShatteredWorld.cs moves the camera by it.
    public static class Tremors
    {
        public const double Every = 41;                 // seconds; each stretch of that length has one, somewhere in it
        public const double Degrees = 0.55, Metres = 0.05;      // the strongest there is, before the game's own setting for camera shake

        static double R(int k, int of) { return SkyNoise.Hash(k * 13 + of, 4441 + of); }

        // how strong it shakes, 0..1
        public static double Strength(double seconds)
        {
            if (!(seconds >= 0) || seconds > 1e8) return 0;
            int k = (int)(seconds / Every);
            double lasts = 4.5 + 9 * R(k, 1), start = 2 + (Every - 4 - lasts) * R(k, 2), x = (seconds - k * Every - start) / lasts;
            if (x <= 0 || x >= 1) return 0;
            double big = 0.22 + 0.78 * Math.Pow(R(k, 3), 2.5);
            // comes on within a second, dies away slowly, and swells once more on the way
            double body = Smooth(x / 0.13) * (1 - Smooth((x - 0.2) / 0.8)), swell = 0.75 + 0.25 * Math.Sin(2 * Math.PI * (2.2 * x + R(k, 4)));
            return big * body * swell;
        }

        // Which way it goes at the moment, each about -1..1. axis: 0 to 5, each its own way.
        public static double Sway(double seconds, int axis)
        {
            double t = seconds % 1000, sum = 0, all = 0;        // each pace comes out even in that time: no jump where it starts again
            for (int i = 0; i < 4; i++)
            {
                double pace = Math.Round(3.1 + 2.3 * i + 0.9 * R(axis, 10 + i), 3), much = 1.0 / (1 + 0.55 * i);
                sum += much * Math.Sin(2 * Math.PI * (pace * t + R(axis, 20 + i)));
                all += much;
            }
            return sum / all;
        }

        static double Smooth(double x)
        {
            x = x > 0 ? (x < 1 ? x : 1) : 0;
            return x * x * (3 - 2 * x);
        }
    }
}
