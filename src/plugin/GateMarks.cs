using System;
using System.Reflection;
using UnityEngine;

// KopernicusExpansion marks a craft that has come through a wormhole, so that the gate it came out of does not take it back
// while it climbs away. The mark is only on the craft's object: a quickload, or leaving and coming back, lost it, and a
// kerbal who stepped out or a piece that was undocked never had it. The gate threw all of them back to where they had come
// from, the kerbal without the ship. Here the mark is saved with the craft, handed on to what leaves it, and worked out from
// the way the craft is going where nothing else tells (see GateMark). For this pack's gates only.
namespace PhoenixSky
{
    static class GateMarks
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic;
        const double Together = 5000;       // metres: a craft this near the marked one it was flown after has come with it

        static readonly GateMark watch = new GateMark();
        static Type gates, mark;
        static FieldInfo lastHeight, highest;
        static Vessel flown;
        static Component gate;              // the one the craft was taken over beside, until it is known what to do

        public static void Hook()
        {
            Patches.Fit("a wormhole may throw a craft back after a load or a spacewalk beside it", delegate
            {
                gates = Patches.Class("KopernicusExpansion.Wormholes.WormholeComponent");
                if (gates == null) throw new Exception("no wormholes of KopernicusExpansion");
                lastHeight = Patches.Field(gates, "_lastAlt", typeof(double));
                highest = Patches.Field(gates, "jumpMaxAltitude", typeof(double));
                Type found = gates.GetNestedType("JumpMarker", Any);
                if (found == null || !typeof(Component).IsAssignableFrom(found)) throw new Exception("another kind of wormhole");
                GameEvents.onVesselChange.Add(FarSpace.Here.TookOver);
                mark = found;
            });
        }

        public static bool Marked(Vessel craft)
        {
            return mark != null && craft != null && craft.GetComponent(mark) != null;
        }

        // The game tells of this before the gate next looks at the craft.
        public static void TookOver(Vessel craft)
        {
            Vessel before = flown;
            flown = craft;
            gate = null;
            watch.Forget();
            if (mark == null || craft == null) return;
            PhoenixGateMark saved = craft.GetComponent<PhoenixGateMark>();
            bool through = saved != null && saved.Take();
            CelestialBody world = FlightGlobals.currentMainBody;
            if (world == null || !world.name.StartsWith("PHA_", StringComparison.Ordinal) || Marked(craft)) return;
            gate = world.GetComponent(gates);
            if (gate == null) return;
            // one that was left to itself may have been away from the gate and back since it was saved
            through = through && craft.orbit != null && craft.orbit.eccentricity < 1 && craft.orbit.ApA < (double)highest.GetValue(gate);
            through = through || (before != null && before != craft && before.mainBody == world && Marked(before)
                                  && (before.transform.position - craft.transform.position).magnitude < Together);
            watch.TakenOver(through);
            HoldGate();
        }

        // Every frame, after the gate has looked.
        public static void EachFrame()
        {
            if (gate == null) return;
            Vessel craft = FlightGlobals.ActiveVessel;
            CelestialBody world = FlightGlobals.currentMainBody;
            if (craft == null || craft != flown || world == null || world.gameObject != gate.gameObject)
            {
                gate = null;
                watch.Forget();
                return;
            }
            Orbit orbit = craft.orbit;
            double along = orbit != null && orbit.referenceBody == world ? Vector3d.Dot(orbit.pos, orbit.vel) : double.NaN;
            GateMark.Say say = watch.Look(along);
            if (say == GateMark.Say.Wait)
            {
                HoldGate();
                return;
            }
            if (say == GateMark.Say.Mark && !Marked(craft) && craft.altitude < (double)highest.GetValue(gate))
            {
                craft.gameObject.AddComponent(mark);
                Debug.Log("[PhoenixSky] " + craft.GetDisplayName() + " has come through " + world.name + " already: it is not sent back");
            }
            gate = null;
        }

        // It sends a craft on when that is higher than it was the frame before.
        static void HoldGate() { lastHeight.SetValue(gate, double.MaxValue); }
    }

    // Keeps the mark in the save. Its name is written there: it must stay as it is.
    public class PhoenixGateMark : VesselModule
    {
        bool through;       // as saved, until the craft is flown again

        public bool Take()
        {
            bool was = through;
            through = false;
            return was;
        }

        protected override void OnLoad(ConfigNode node)
        {
            bool.TryParse(node.GetValue("throughGate") ?? "", out through);
        }

        protected override void OnSave(ConfigNode node)
        {
            if (through || GateMarks.Marked(Vessel)) node.SetValue("throughGate", "True", true);
        }
    }
}