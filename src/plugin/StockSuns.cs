using System;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Two places where the game itself knows only Kerbol and its planets.
    static class StockSuns
    {
        static FieldInfo tracked, trackedModel;

        public static void Hook()
        {
            Patches.Fit("contracts may ask for orbits round Kerbol that reach as far as Phoenix A", delegate
            {
                Type contracts = Patches.Class("FinePrint.Utilities.CelestialUtilities");
                if (contracts == null) throw new Exception("no contracts of the known kind");
                Patches.After(Patches.Method(contracts, "GetSolarExtents", 0), typeof(StockSuns), "KerbolsOwn");
            });
            Patches.Fit("solar panels of ground experiments follow Kerbol at every star", delegate
            {
                Type panel = typeof(ModuleGroundSciencePart);
                tracked = Patches.Field(panel, "trackingBody", typeof(CelestialBody));
                trackedModel = Patches.Field(panel, "trackingTransformScaled", typeof(Transform));
                Patches.After(Patches.Method(panel, "OnStart", 1), typeof(StockSuns), "FollowTheStar");
            });
            Patches.Fit("the ground of airless moons that turn backwards has no temperature", delegate
            {
                Patches.After(Patches.Method(typeof(CelestialBody), "CBUpdate", 0), typeof(StockSuns), "ForwardDay");
            });
        }

        // A moon that goes round its planet backwards turns backwards, to keep one face to it, and the game then counts its
        // day as less than nothing. The temperature of an airless ground is worked out from the root of the day's length:
        // "not a number", and so was the heat it gave a craft. Only how long the day is matters there.
        static void ForwardDay(CelestialBody __instance)
        {
            if (__instance.solarDayLength < 0 && Worlds.Ours(__instance)) __instance.solarDayLength = -__instance.solarDayLength;
        }

        // How far out a contract for an orbit round Kerbol may go: as far as its outermost planet. The game takes whatever goes
        // round Kerbol for one, and so asked for orbits that take a trillion years.
        static void KerbolsOwn(ref double __result)
        {
            double far = 0;
            foreach (CelestialBody b in Planetarium.fetch.Sun.orbitingBodies)
                if (b != null && b.orbit != null && b.orbit.ApR < 1e14 && b.orbit.ApR > far) far = b.orbit.ApR;
            if (far > 0 && far < __result) __result = far;
        }

        static void FollowTheStar(PartModule __instance)
        {
            if (!HighLogic.LoadedSceneIsFlight || __instance.vessel == null || !Worlds.Ours(__instance.vessel.mainBody)) return;
            Sun star = Worlds.StarOf(__instance.vessel.mainBody);
            if (star == null || star.sun == null || star.sun.scaledBody == null) return;
            tracked.SetValue(__instance, star.sun);
            trackedModel.SetValue(__instance, star.sun.scaledBody.transform);
        }
    }
}
