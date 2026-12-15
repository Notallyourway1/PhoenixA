using UnityEngine;

namespace PhoenixSky
{
    // Sets a craft down exactly where it belongs after a jump across the sky, through a gate or with the cheat menu. The game
    // moves its origin to where the craft's Transform is, and that is in single precision: from one end of such a jump it is
    // up to a hundred million kilometres beside the craft's real place. The next physics step or two put that right, but
    // until then its height is nonsense. A gate passed low saw it go away and come back, and threw it back to where it had
    // come from. And the cheat menu, which works out the ground and which way is up at that moment, laid a craft on its
    // side, or let go of it in empty space.
    static class Arrivals
    {
        const double Beside = 1e6;      // metres: far more than the origin ever is from a craft otherwise

        public static void Hook()
        {
            GameEvents.onVesselSOIChanged.Add(FarSpace.Here.Arrived);
            Patches.Fit("crafts moved far with the cheat menu may arrive on their side", delegate
            {
                Patches.After(Patches.Method(typeof(FlightGlobals), "PrepForOrbitSet", 0), typeof(Arrivals), "BeforePlacing");
            });
        }

        // The game and the gates tell of the new world once the craft has its orbit there, but while all is still held.
        public static void Arrived(Vessel craft, CelestialBody world)
        {
            if (!FlightGlobals.overrideOrbit || craft == null || craft != FlightGlobals.ActiveVessel || !craft.packed) return;
            OrbitDriver driver = craft.orbitDriver;
            if (driver == null || driver.orbit == null || driver.orbit.referenceBody != world) return;
            Vector3d place = world.position + driver.pos;
            if (double.IsNaN(place.sqrMagnitude) || place.magnitude < Beside) return;
            FloatingOrigin.SetOffset(place);
            FloatingOrigin.ResetTerrainShaderOffset();
            driver.updateFromParameters();
        }

        // The cheat menu has picked the world, and is about to work out the place on it or the orbit round it: with that world
        // at the origin, all its sums are small.
        static void BeforePlacing()
        {
            CelestialBody world = FlightGlobals.currentMainBody;
            if (world != null && world.position.magnitude > 1e10) FloatingOrigin.SetOffset(world.position);
        }
    }
}
