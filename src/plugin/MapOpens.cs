using System;
using System.Globalization;
using UnityEngine;

namespace PhoenixSky
{
    // Opens the map far enough out to show the world a craft goes round, when the craft is very far from it.
    //
    // The game opens the map a few thousand kilometres from the craft, or where it was last left. With a craft 3.6 million
    // kilometres from a star, nothing on screen changes between there and as near as the map goes: the craft's mark keeps its
    // size, the sky stays put and the star is off to one side, so turning the wheel seemed to do nothing at all. So, when the
    // map opens on such a craft, the camera goes out to show the world and the orbit (SkyMath.MapOpening). MapMemory decides
    // whose a distance is: one the player zoomed to stays on that orbit, and one set here goes back to the game's own when the
    // craft is near a world again.
    static class MapOpens
    {
        static readonly MapMemory memory = new MapMemory();

        // set while the Atlas opens the map only to turn it to a world at once
        public static bool Holding;

        public static void Hook()
        {
            Patches.Fit("beside a craft far from any world the map may open where zooming shows nothing", delegate
            {
                GameEvents.OnMapEntered.Add(FarSpace.Here.MapOpened);
                GameEvents.OnMapExited.Add(FarSpace.Here.MapClosed);
                GameEvents.onGameSceneLoadRequested.Add(FarSpace.Here.SceneLeaving);
            });
            Patches.Fit("the first map of a game may open half an orbit from a far craft, where its world is not in view", delegate
            {
                Patches.After(Patches.Method(typeof(PlanetariumCamera), "Start", 0), typeof(MapOpens), "CameraStarted");
            });
        }

        // The map camera starts the first time a game uses it, the frame after the map opens, and puts its own distance back:
        // beside a craft, half its orbit. A move made here goes back on (MapMemory.Started).
        static void CameraStarted()
        {
            PlanetariumCamera cam = PlanetariumCamera.fetch;
            if (cam == null) return;
            double k = ScaledSpace.ScaleFactor, now = cam.Distance * k, want = memory.Started(now);
            if (double.IsNaN(want)) return;
            if (want != now && want > 0 && !double.IsInfinity(want))
            {
                cam.SetDistance((float)(want / k));
                Debug.Log(string.Format(CultureInfo.InvariantCulture, "[PhoenixSky] the map camera started; back out to {0:G3} m", cam.Distance * k));
            }
            memory.Settled(cam.Distance * k);
        }

        // a new flight opens the map at the game's own distance, not at one the player left
        public static void Forget()
        {
            memory.Forget();
        }

        static bool OnCraft(out PlanetariumCamera cam, out Vessel craft)
        {
            cam = PlanetariumCamera.fetch;
            craft = null;
            if (!HighLogic.LoadedSceneIsFlight || FlightGlobals.fetch == null || cam == null) return false;
            craft = FlightGlobals.ActiveVessel;
            return craft != null && craft.mainBody != null && cam.target != null && cam.target == craft.mapObject;
        }

        static double FromCentre(Vessel craft)
        {
            return (craft.GetWorldPos3D() - craft.mainBody.position).magnitude;
        }

        // the orbit's semi-major axis, which a coasting craft keeps all the way round; failing that, where it is now
        static double Size(Vessel craft, double fromCentre)
        {
            double a = craft.orbit != null ? Math.Abs(craft.orbit.semiMajorAxis) : double.NaN;
            return a > 0 && !double.IsInfinity(a) ? a : fromCentre;
        }

        // the game has set the camera's target and distance by now
        public static void Opened()
        {
            PlanetariumCamera cam;
            Vessel craft;
            bool onCraft = OnCraft(out cam, out craft);
            if (cam == null) return;
            double k = ScaledSpace.ScaleFactor, now = cam.Distance * k;
            double fromCentre = onCraft ? FromCentre(craft) : double.NaN;
            double height = onCraft ? fromCentre - craft.mainBody.Radius : double.NaN;
            string world = onCraft ? craft.mainBody.bodyName : null;
            double want = memory.Opened(now, onCraft, Holding, world, onCraft ? Size(craft, fromCentre) : double.NaN, height, fromCentre);
            if (want != now && want > 0 && !double.IsInfinity(want))
            {
                cam.SetDistance((float)(want / k));
                bool outward = onCraft && Math.Abs(want - SkyMath.OrbitView * fromCentre) <= 1e-6 * want;
                Debug.Log(outward
                    ? string.Format(CultureInfo.InvariantCulture, "[PhoenixSky] the map opens {0:G3} m out, to show {1} and the orbit round it ({2:G3} m below the craft)", cam.Distance * k, world, height)
                    : string.Format(CultureInfo.InvariantCulture, "[PhoenixSky] the map opens at the game's own {0:G3} m again", cam.Distance * k));
            }
            memory.Settled(cam.Distance * k);
        }

        // the game has not yet kept the camera's distance for next time
        public static void Closed()
        {
            PlanetariumCamera cam;
            Vessel craft;
            bool onCraft = OnCraft(out cam, out craft);
            if (cam == null)
            {
                memory.Forget();
                return;
            }
            double fromCentre = onCraft ? FromCentre(craft) : double.NaN;
            memory.Closed(cam.Distance * ScaledSpace.ScaleFactor, onCraft, onCraft ? craft.mainBody.bodyName : null,
                onCraft ? Size(craft, fromCentre) : double.NaN);
        }
    }
}
