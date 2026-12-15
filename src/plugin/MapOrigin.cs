using System;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Keeps the map steady and true when it looks at a world 3e18 metres from where you are.
    //
    // In the tracking station the game leaves its origin at the Space Center, whatever the map shows. What it works out in
    // double precision is still good to a few hundred metres, enough to make a small moon tremble; but a Transform is single
    // precision, and that far off it moves in steps of more than a hundred million kilometres. Whatever reads one finds a
    // world, its moons and its star on the same spot: the air, the clouds and the rings do not know where the light comes
    // from, signal lines lead nowhere and contract markers fade. So there the origin goes along with what the map looks at.
    //
    // In flight the origin has to stay with the craft. And low over a world the game turns all the others round that one: in
    // each physics step Phoenix A goes sideways by a thousand times the size of Kerbin's orbit, and everything on the map
    // with it, to be brought back before it is drawn. That threw its moons about by more than their own size, and whoever
    // read a place in between got the old one for one thing and the new one for another. So the map's space is tied anew to
    // what the map looks at, before anything else happens in a frame.
    static class MapOrigin
    {
        const double Far = 1e12;        // metres: a Transform is still good to 100 kilometres there

        // how far the map's space has been moved to keep the camera at its middle; the game has no other way to it
        static readonly FieldInfo Moved = typeof(ScaledSpace).GetField("totalOffset", BindingFlags.Static | BindingFlags.NonPublic);

        static bool away;

        public static void Hook()
        {
            Patches.Fit("maps of worlds far away may tremble", delegate
            {
                if (Moved == null || Moved.FieldType != typeof(Vector3d)) throw new Exception("this game keeps its map another way");
                TimingManager.UpdateAdd(TimingManager.TimingStage.ObscenelyEarly, EachFrame);
            });
            // The way from a place on the map back to metres. The game's own misses by one part in a hundred million, because
            // it multiplies by a number whose rounded inverse it used for the way there: 32 million kilometres between Kerbol
            // and Phoenix A, so that seen from Kerbin these worlds had no contract markers.
            Patches.Fit("contract markers of worlds far away may not show on the map", delegate
            {
                Patches.After(Patches.Method(typeof(ScaledSpace), "ScaledToLocalSpace", 1), typeof(MapOrigin), "Exactly");
            });
        }

        static void EachFrame()
        {
            bool station = HighLogic.LoadedScene == GameScenes.TRACKSTATION;
            if (!station) away = false;
            if (!station && !HighLogic.LoadedSceneIsFlight || !MapView.MapIsEnabled || ScaledSpace.Instance == null) return;
            MapObject seen = PlanetariumCamera.fetch == null ? null : PlanetariumCamera.fetch.target;
            if (seen == null) return;
            CelestialBody world = seen.celestialBody;
            if (world == null) world = seen.vessel != null ? seen.vessel.mainBody : seen.GetReferenceBody();
            if (world == null || world.scaledBody == null) return;
            Vector3d place = world.position, model = world.scaledBody.transform.position;
            if (seen.vessel != null)
            {
                place = seen.vessel.GetWorldPos3D();
                model = seen.transform.position;
            }
            if (double.IsNaN(place.sqrMagnitude) || place.magnitude < Far) return;
            if (station)
            {
                // this pack's worlds; with the Space Center moved to one of them, Kerbol's side is the far one
                if (!away && !Worlds.Ours(world) && !Worlds.Ours(FlightGlobals.GetHomeBody())) return;
                away = true;
                FloatingOrigin.SetOffset(place);
                FloatingOrigin.ResetTerrainShaderOffset();
                place = Vector3d.zero;
            }
            Moved.SetValue(null, place * ScaledSpace.InverseScaleFactor - model);
        }

        static void Exactly(ref Vector3d __result)
        {
            __result /= (double)ScaledSpace.ScaleFactor * ScaledSpace.InverseScaleFactor;
        }
    }
}
