using System;

namespace PhoenixSky
{
    // Where the map opens beside a craft, as the game opens and closes it (MapOpens feeds it; distances in metres).
    //
    // SkyMath.MapOpening says when to open far out. This keeps track of whose a distance is, because the game keeps the
    // camera's distance from one opening to the next:
    // - a distance this set and the player never touched is this one's, and goes back to the game's own when the craft is
    //   near a world again (else a craft back in low orbit would open billions of metres out);
    // - a distance the player zoomed to is theirs, and stays on that orbit (SkyMath.SameOrbitAsLeft);
    // - a close the game makes while a new flight starts, or one with nothing seen open, is no choice at all (a quickload
    //   with the map open did that), and neither is an orbit changed while the map was open (the cheat menu, a gate).
    public sealed class MapMemory
    {
        bool entered;                       // the map was seen to open since the last close
        double openedAt = double.NaN;       // the distance it opened at, after any move
        double ours = double.NaN;           // the distance this set, while the player has not changed it
        double gameOwn = double.NaN;        // the game's own distance before that
        double pendingOurs = double.NaN, pendingOwn = double.NaN;
        string chosenWorld;                 // the orbit the player chose a distance on
        double chosenSize = double.NaN;

        static bool Valid(double d) { return d > 0 && !double.IsInfinity(d); }

        static bool Same(double a, double b)
        {
            return Valid(a) && Valid(b) && Math.Abs(a - b) <= 1e-4 * Math.Max(a, b);
        }

        // The game has set the camera's target and distance. Returns the distance wanted; the caller sets it if it differs,
        // then tells Settled what the camera holds. Holding: the map is about to be turned to something else (the Atlas's
        // 'Show on map'), so nothing moves out, though a distance of ours goes back to the game's own.
        public double Opened(double now, bool onCraft, bool holding, string world, double size, double height, double fromCentre)
        {
            entered = true;
            pendingOurs = pendingOwn = double.NaN;
            if (!Valid(now)) { Forget(); entered = true; return now; }
            bool untouched = Same(now, ours);
            double start = untouched ? gameOwn : now;
            if (!untouched) ours = gameOwn = double.NaN;
            if (!onCraft) return now;
            if (holding) return start;
            if (SkyMath.SameOrbitAsLeft(chosenWorld, chosenSize, world, size)) return now;
            double want = SkyMath.MapOpening(start, height, fromCentre, false);
            if (!Valid(want)) return now;
            if (want != start) { pendingOurs = want; pendingOwn = start; }
            return want;
        }

        // The map camera starts the first time a game uses it, the frame after the map opens: it puts its own distance back
        // and aims at the craft again, which pulls it to half the orbit. Returns the distance wanted then (a move made here
        // goes back on), or NaN with no map seen open. The caller sets it and tells Settled, so the start is no choice.
        public double Started(double now)
        {
            if (!entered) return double.NaN;
            return Valid(ours) ? ours : now;
        }

        // What the camera holds after Opened (the game clamps what it is given).
        public void Settled(double actual)
        {
            openedAt = actual;
            if (Valid(pendingOurs) && Valid(actual)) { ours = actual; gameOwn = pendingOwn; }
            else if (!Same(actual, ours)) ours = gameOwn = double.NaN;
            pendingOurs = pendingOwn = double.NaN;
        }

        // The map is closing; the game has not yet kept the camera's distance.
        public void Closed(double now, bool onCraft, string world, double size)
        {
            if (!entered || !onCraft || !Valid(now) || !Valid(openedAt))
            {
                Forget();
                return;
            }
            entered = false;
            if (!Same(now, openedAt))
            {
                // zoomed while it was open: theirs, on the orbit the craft is on now
                ours = gameOwn = double.NaN;
                chosenWorld = world;
                chosenSize = size;
            }
            else if (!SkyMath.SameOrbitAsLeft(chosenWorld, chosenSize, world, size))
            {
                // untouched, and the craft is no longer on the orbit a distance was chosen on
                chosenWorld = null;
                chosenSize = double.NaN;
            }
        }

        // a new flight opens the map at the game's own distance
        public void Forget()
        {
            entered = false;
            openedAt = ours = gameOwn = pendingOurs = pendingOwn = chosenSize = double.NaN;
            chosenWorld = null;
        }
    }
}
