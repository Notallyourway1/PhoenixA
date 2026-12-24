using System;

namespace PhoenixSky
{
    // A world inside the disk stands in light that no craft lives through. The rubble, dust and gas it has lost lie round it and
    // take most of that: near the world only a small share of the light and the heat comes through, and it rises smoothly to all
    // of it where the cloud ends. Engine-free; HeatGuard.cs applies it to the heat a craft takes.
    public static class RubbleShade
    {
        // metres: from the world's middle. The whole shade reaches to "full", there is none from "none" on, least: the share that
        // comes through at the deepest.
        public static double Share(double metres, double full, double none, double least)
        {
            if (!(least >= 0)) return 1;
            if (least >= 1) return 1;
            if (!(full > 0) || !(none > full)) return metres < full ? least : 1;
            if (metres >= none) return 1;
            if (!(metres > full)) return least;         // and where the place is not known: a wrong night burns nobody
            double x = Math.Log(metres / full) / Math.Log(none / full);
            double s = x * x * (3 - 2 * x);
            return least + (1 - least) * s * s;
        }
    }
}
