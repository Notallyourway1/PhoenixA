using System;
using System.Collections.Generic;
using System.Reflection;
using Contracts;
using FinePrint.Utilities;
using UnityEngine;

namespace PhoenixSky
{
    // Keeps career contracts off the wormhole gates (GateWeights says why, and how). Kopernicus has a key for a world's weight
    // in contracts, but hands it to the game as each scene opens, and a frame later the game builds its weights afresh from
    // the save, every world it has no saved weight for at 30: the key does nothing. Nor would it be enough: Explore contracts
    // pick their world with no weight, and others often ask for the next world only, which round Kerbin is the gate as soon
    // as you have been to Mun and Minmus. Contracts already offered or taken are not changed.
    static class GateContracts
    {
        const BindingFlags Any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static List<string> named;          // the bodies the PHOENIX_GATE nodes name
        static HashSet<string> gates;       // those this game has
        static bool told;

        public static void Hook()
        {
            // Each search that does the work takes who has been there, or a world to look round, and a condition. The others of
            // the same name only call these.
            Patches.Fit("career contracts can send you to a wormhole gate", delegate
            {
                int fitted = 0;
                foreach (MethodInfo search in Named(typeof(ProgressUtilities), typeof(MannedStatus), "GetNextUnreached", "GetBodiesProgress")) { Before(search); fitted++; }
                foreach (MethodInfo search in Named(typeof(CelestialUtilities), typeof(CelestialBody), "GetNeighbors")) { Before(search); fitted++; }
                foreach (MethodInfo search in Named(typeof(Contract), typeof(Func<CelestialBody, bool>), "GetBodies_NextUnreached")) { Before(search); fitted++; }
                if (fitted < 6) throw new Exception("the game has only " + fitted + " of its searches for worlds");
            });
            Patches.Fit("the contract to escape Kerbin waits until you have been to the wormhole gate there", delegate
            {
                Patches.After(Patches.Method(typeof(ProgressUtilities), "ReachedHomeBodies", 0), typeof(GateContracts), "HomeReached");
            });
            Patches.Fit("a grand tour can call at a wormhole gate", delegate
            {
                int fitted = 0;
                foreach (MethodInfo list in Named(typeof(CelestialUtilities), typeof(CelestialBody), "ChildrenOf")) { After(list); fitted++; }
                foreach (MethodInfo list in Named(typeof(Contract), null, "GetBodies", "GetBodies_Reached", "GetBodies_NotReached", "GetBodies_InComplete", "GetBodies_Complete")) { After(list); fitted++; }
                if (fitted < 2) throw new Exception("the game has only " + fitted + " of its lists of worlds");
            });
            Patches.Fit("contracts of other mods can send you to a wormhole gate", delegate
            {
                Patches.After(Patches.Method(typeof(ContractSystem), "LoadContractWeights", 1), typeof(GateContracts), "Built");
                Patches.After(Patches.Method(typeof(ContractSystem), "WeightAdjustment", 3), typeof(GateContracts), "Adjusted");
            });
        }

        static void Before(MethodInfo search) { Patches.Before(search, typeof(GateContracts), "Asked"); }
        static void After(MethodInfo list) { Patches.After(list, typeof(GateContracts), "Listed"); }

        // the methods of these names that take one of "takes" and give a list of worlds
        static IEnumerable<MethodInfo> Named(Type type, Type takes, params string[] names)
        {
            foreach (MethodInfo m in type.GetMethods(Any))
            {
                if (Array.IndexOf(names, m.Name) < 0 || m.ReturnType != typeof(List<CelestialBody>)) continue;
                if (takes == null || Array.Exists(m.GetParameters(), delegate(ParameterInfo p) { return p.ParameterType == takes; })) yield return m;
            }
        }

        // The worlds are all there before the main menu, and stay the same.
        static HashSet<string> Gates()
        {
            if (gates != null) return gates;
            if (named == null)
            {
                named = new List<string>();
                foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_GATE")) named.Add(n.GetValue("body"));
            }
            HashSet<string> found = GateWeights.Present(named, delegate(string body) { return FlightGlobals.GetBodyByName(body) != null; });
            if (found.Count > 0) gates = found;      // none: asked before the worlds were made, so ask again next time
            return found;
        }

        static string Name(CelestialBody b) { return b == null ? null : b.bodyName; }

        // A mistake here must not stop the game making its contracts.
        static void Asked(ref Func<CelestialBody, bool> where)
        {
            try { where = GateWeights.Without(where, Name, Gates()); }
            catch (Exception e) { Failed(e); }
        }

        static void Listed(List<CelestialBody> __result)
        {
            try { GateWeights.TakeOut(__result, Name, Gates()); }
            catch (Exception e) { Failed(e); }
        }

        // Mun and Minmus will do: the game counts whatever goes round the home world, and no contract leads to a gate.
        static void HomeReached(ref bool __result)
        {
            try
            {
                CelestialBody home = Planetarium.fetch == null ? null : Planetarium.fetch.Home;
                if (__result || home == null || ProgressTracking.Instance == null || !Been(home)) return;
                __result = GateWeights.AllReached(home.orbitingBodies, Name, Gates(), Been);
            }
            catch (Exception e) { Failed(e); }
        }

        static bool Been(CelestialBody b)
        {
            KSPAchievements.CelestialBodySubtree tree = ProgressTracking.Instance.GetBodyTree(b);
            return tree != null && tree.IsReached;
        }

        static void Built()
        {
            try
            {
                int set = GateWeights.Zero(ContractSystem.ContractWeights, Gates());
                if (set == 0 || told) return;
                told = true;
                Debug.Log("[PhoenixSky] contracts: " + set + " wormhole gates left out");
            }
            catch (Exception e) { Failed(e); }
        }

        static void Adjusted(string __0)
        {
            try { GateWeights.Keep(ContractSystem.ContractWeights, __0, Gates()); }
            catch (Exception e) { Failed(e); }
        }

        static bool failed;

        static void Failed(Exception e)
        {
            if (failed) return;
            failed = true;
            Debug.LogWarning("[PhoenixSky] contracts may still name a wormhole gate: " + e.Message);
        }
    }
}
