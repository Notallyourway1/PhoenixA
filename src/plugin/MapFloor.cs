using UnityEngine;

namespace PhoenixSky
{
    // Keeps the map able to come near a craft after a look at Phoenix A.
    //
    // Kopernicus lets each world say how near the map may come to it, and Phoenix A keeps the camera 2e14 metres out. But the
    // number is set on the camera, which lasts from scene to scene, and nothing takes it back when the map turns to a craft:
    // after the hole was looked at in the tracking station, the map in flight opened 2e14 metres out and scrolling in stopped
    // there. The pack's stars do the same on a smaller scale, and so may other packs' worlds. See SkyMath.MapFloor. And when
    // the map turns back to such a world, the camera goes out to its limit at once (SkyMath.MapTooNear).
    static class MapFloor
    {
        static float own = SkyMath.GameMapFloor;
        static float lastWorldSet = float.NaN;      // what the last world looked at had set
        static bool hooked;

        public static void Hook()
        {
            Patches.Fit("after a look at Phoenix A the map may not come near a craft", delegate
            {
                // read now, at the main menu, before any world has had its say
                PlanetariumCamera cam = PlanetariumCamera.fetch;
                own = SkyMath.OwnMapFloor(cam != null ? cam.minDistance : float.NaN);
                hooked = true;
                Debug.Log("[PhoenixSky] the map may come " + own.ToString("G3") + " scaled units near a craft");
            });
        }

        public static void Keep()
        {
            if (!hooked) return;
            PlanetariumCamera cam = PlanetariumCamera.fetch;
            if (cam == null) return;
            bool world = cam.target != null && cam.target.celestialBody != null;
            bool worldLimitOn = HighLogic.LoadedScene == GameScenes.TRACKSTATION || MapView.MapIsEnabled;
            if (world && worldLimitOn)
            {
                lastWorldSet = cam.minDistance;
                // the world's limit was set last frame, after the camera had come to it: out to the limit now
                if (SkyMath.MapTooNear(cam.Distance, cam.minDistance, world, worldLimitOn)) cam.SetDistance(cam.minDistance);
                return;
            }
            float floor = SkyMath.MapFloor(cam.minDistance, own, world, worldLimitOn, lastWorldSet);
            if (floor != cam.minDistance) cam.minDistance = floor;
        }
    }
}
