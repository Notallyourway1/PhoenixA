using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Keeps the right star in charge at this pack's worlds. Kopernicus gives the heat, the light of the sky, the radiators and
    // the local time to whichever star is nearest. Among Phoenix A's that is often just one that passes by: the worlds
    // of the black hole itself never had their own. There the star that a world goes round is picked instead.
    static class LocalSun
    {
        static MonoBehaviour switcher;
        static Type switcherType;
        static FieldInfo choices, current;
        static PropertyInfo bodyOf;
        static MethodInfo choose;
        static CelestialBody lent;          // given to the game's heat code in place of Kerbol
        static bool fitted;
        static float nextLook;

        public static void Hook()
        {
            fitted = Patches.Fit("worlds of the black hole may have the wrong star in charge", delegate
            {
                Type star = Patches.Class("Kopernicus.Components.KopernicusStar"), choice = Patches.Class("Kopernicus.RuntimeUtility.StarComponent");
                switcherType = Patches.Class("Kopernicus.RuntimeUtility.StarLightSwitcher");
                if (star == null || choice == null || switcherType == null) throw new Exception("another kind of Kopernicus");
                current = Patches.Field(star, "Current", typeof(Sun));
                choices = Patches.Field(switcherType, "stars", typeof(System.Collections.IList));
                choose = Patches.Method(choice, "SetAsActive", 0);
                bodyOf = choice.GetProperty("CelestialBody");
                if (bodyOf == null) throw new Exception("no CelestialBody in StarComponent");
            });
        }

        // The world you are at: the craft's, the one the map of the tracking station looks at, or home.
        public static CelestialBody Here()
        {
            if (HighLogic.LoadedSceneIsFlight) return FlightGlobals.ActiveVessel == null ? null : FlightGlobals.ActiveVessel.mainBody;
            if (HighLogic.LoadedScene == GameScenes.SPACECENTER) return FlightGlobals.GetHomeBody();
            if (HighLogic.LoadedScene != GameScenes.TRACKSTATION) return null;
            MapObject seen = PlanetariumCamera.fetch == null ? null : PlanetariumCamera.fetch.target;
            if (seen == null) return null;
            if (seen.celestialBody != null) return seen.celestialBody;
            return seen.vessel != null ? seen.vessel.mainBody : seen.GetReferenceBody();
        }

        public static void EachFrame(CelestialBody here)
        {
            if (!fitted) return;
            bool ours = here != null && Worlds.Ours(here);
            if (switcher == null)
            {
                if (!ours || Time.realtimeSinceStartup < nextLook) return;
                nextLook = Time.realtimeSinceStartup + 5f;
                switcher = UnityEngine.Object.FindObjectOfType(switcherType) as MonoBehaviour;
                if (switcher == null) return;
            }
            if (switcher.enabled == ours) switcher.enabled = !ours;
            if (!ours) return;
            Sun star = Worlds.StarOf(here), now = current.GetValue(null) as Sun;
            if (star == null || now == star) return;
            foreach (object choice in (System.Collections.IEnumerable)choices.GetValue(switcher))
            {
                if (choice == null || !ReferenceEquals(bodyOf.GetValue(choice, null), star.sun)) continue;
                choose.Invoke(choice, null);
                return;
            }
        }

        // The game's heat code knows one sun, Kerbol, and Kopernicus gives it the brightness of the star in charge. So a
        // craft at a star of this pack had that star's light as if from Kerbol, more than three hundred light years away:
        // warmed only while Kerbol was up in its sky, and its world's ground gave off no heat. Worse, the star in charge is
        // picked once a frame, after the physics. A craft moved from the black hole's worlds to Kerbin had the black hole's
        // brightness at Kerbol's distance for a step: two million billion watts on each square metre, and it was gone.
        // So whenever the star in charge is one of this pack's, it is the heat code's sun as well, and its light is right
        // wherever the craft is. Kopernicus adds all the others, Kerbol too.
        //
        // The game's code asks one thing of its sun. For a world with air (Kerbol, Phoenix A and nearly every star of this pack
        // have it too) it looks for the one of that world and the worlds it goes round, in turn, that goes round the sun, and reads
        // its orbit. A sun that is none of these leads it up to Kerbol, which has no orbit, and it throws, and the craft's
        // physics step with it. So the star in charge is lent only to a world that goes round it; otherwise Kerbol stands in,
        // with the light of the star in charge. Where that star is the nearer of the two, as Kopernicus picks it in Kerbol's own
        // space out by Phoenix A, the stand-in's light is weaker than the star's own, and the numbers are kept. Where Kerbol is
        // the nearer, the star in charge is one the craft has just left (for one frame after a jump: 2 of 11355 sunlight sums in
        // a test of every kind of move). Its light would come as many times too strong as Kerbol is nearer, squared, so the
        // answer is false: those numbers are not to be kept. "world" is the one the heat code works with, "at" the craft's place.
        public static bool Warm(CelestialBody world, Vector3d at)
        {
            CelestialBody sun = Planetarium.fetch.Sun, wanted = sun;
            // only ever in place of Kerbol, so that nobody else's choice is undone
            if (FlightIntegrator.sunBody != sun && FlightIntegrator.sunBody != lent) return true;
            Sun now = fitted ? current.GetValue(null) as Sun : null;
            bool keep = true;
            if (now != null && now.sun != null && Worlds.Ours(now.sun))
            {
                if (!Throws(world, now.sun)) wanted = now.sun;
                else keep = (now.sun.position - at).sqrMagnitude <= (sun.position - at).sqrMagnitude;
            }
            if (FlightIntegrator.sunBody != wanted)
            {
                FlightIntegrator.sunBody = wanted;
                lent = wanted == sun ? null : wanted;
            }
            return keep;
        }

        // Would the game's CelestialBody.GetAtmoThermalStats throw with this world and this sun? Its own steps.
        static bool Throws(CelestialBody world, CelestialBody sun)
        {
            if (world == null || world == sun || !world.atmosphere) return false;
            CelestialBody b = world;
            while (b.orbit != null && b.orbit.referenceBody != null && b.orbit.referenceBody != sun) b = b.orbit.referenceBody;
            return b.orbit == null;
        }
    }
}
