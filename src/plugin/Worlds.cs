using System.Collections.Generic;
using UnityEngine;

namespace PhoenixSky
{
    // Which star gives a world its light, and which worlds are this pack's.
    static class Worlds
    {
        static readonly Dictionary<CelestialBody, Sun> stars = new Dictionary<CelestialBody, Sun>();
        static float nextLook;

        // All that shine. Empty until Kopernicus has made them, at the main menu.
        public static ICollection<CelestialBody> Stars
        {
            get
            {
                if (stars.Count == 0) Look();
                return stars.Keys;
            }
        }

        // Kerbol: the middle of the game, except under Kcalbeloh's home switch, which puts its own black hole there (named
        // Sun) and keeps Kerbol as a star of that name going round it. Looked up once the worlds are made.
        static CelestialBody kerbolNamed;
        static bool kerbolLooked;

        public static CelestialBody Kerbol()
        {
            if (!kerbolLooked && FlightGlobals.Bodies != null && FlightGlobals.Bodies.Count > 0)
            {
                kerbolLooked = true;
                CelestialBody named = FlightGlobals.Bodies.Find(b => b != null && b.bodyName == "Kerbol");
                if (named != null && named.isStar && Planetarium.fetch != null && named != Planetarium.fetch.Sun) kerbolNamed = named;
            }
            if (kerbolNamed != null) return kerbolNamed;
            return Planetarium.fetch == null ? null : Planetarium.fetch.Sun;
        }

        public static bool Ours(CelestialBody world)
        {
            for (CelestialBody b = world; b != null; b = b.referenceBody)
            {
                if (b.bodyName == RouteMap.Hole) return true;
                if (b.referenceBody == b) break;
            }
            return false;
        }

        // The star up the chain of parents, the world itself included: a planet of one of the nucleus stars has that star,
        // the black hole's own worlds have the black hole, Kerbin has Kerbol. Null as long as there is none.
        public static Sun StarOf(CelestialBody world)
        {
            if (stars.Count == 0) Look();
            Sun star = Up(world);
            if ((star == null || star.sun == Planetarium.fetch.Sun) && Ours(world) && Look()) star = Up(world);
            return star;
        }

        static Sun Up(CelestialBody world)
        {
            for (CelestialBody b = world; b != null; b = b.referenceBody)
            {
                Sun star;
                if (stars.TryGetValue(b, out star) && star != null) return star;
                if (b.referenceBody == b) break;
            }
            return null;
        }

        // This walks through everything the game has loaded: not again and again while there is nothing to find.
        static bool Look()
        {
            if (Time.realtimeSinceStartup < nextLook) return false;
            nextLook = Time.realtimeSinceStartup + 5f;
            foreach (Sun s in Resources.FindObjectsOfTypeAll<Sun>())
            {
                if (s.sun == null || !FlightGlobals.Bodies.Contains(s.sun)) continue;
                Sun other;      // Kopernicus puts its own in place of the game's, which may still be about
                if (stars.TryGetValue(s.sun, out other) && other != null && s.GetType() == typeof(Sun)) continue;
                stars[s.sun] = s;
            }
            return true;
        }
    }
}
