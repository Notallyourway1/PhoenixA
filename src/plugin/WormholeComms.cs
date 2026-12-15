using System;
using System.Globalization;
using System.Reflection;
using CommNet;
using UnityEngine;

namespace PhoenixSky
{
    // Radio signals cross the wormholes (Configs/Comms.cfg). Every gate gets a relay just off its mouth, and the two
    // mouths of a gate are joined however far apart they are; to everything else each relay is an ordinary antenna. The
    // game's network is swapped for one that knows this, but only while it is the game's own: a mod that brings its own
    // network keeps it.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public class WormholeComms : MonoBehaviour
    {
        bool read, on, told;
        double power;

        void Update()
        {
            if (!read) Settings();
            if (!on || !CommNetNetwork.Initialized) return;
            CommNetNetwork network = CommNetNetwork.Instance;
            if (network == null || network.CommNet == null) return;
            CommNetwork current = network.CommNet;
            if (current is WormholeNetwork) return;
            if (current.GetType() != typeof(CommNetwork))
            {
                if (!told) Debug.Log("[PhoenixSky] another mod runs CommNet (" + current.GetType().Name + "): gates carry no signal");
                told = true;
                return;
            }
            try
            {
                network.CommNet = new WormholeNetwork();
                GameEvents.CommNet.OnNetworkInitialized.Fire();         // everything joins the new network as it did the old
                Debug.Log("[PhoenixSky] wormholes carry signals: " + AddRelays() + " gate relays"
                          + (GateRelay.Shaded ? " (each in its gate's shadow on its far side: this game keeps shadows another way)" : ""));
            }
            catch (Exception e)
            {
                on = false;
                Debug.LogError("[PhoenixSky] gates carry no signal: " + e);
            }
        }

        void Settings()
        {
            read = true;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_COMMS"))
            {
                on = bool.TryParse(n.GetValue("enabled") ?? "", out on) && on;
                if (!double.TryParse(n.GetValue("relayPower") ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out power)
                    || !(power > 0)) on = false;
            }
        }

        int AddRelays()
        {
            int added = 0;
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_GATE"))
            {
                CelestialBody gate = FlightGlobals.GetBodyByName(n.GetValue("body"));
                string partner = n.GetValue("partner");
                if (gate == null || partner == null) continue;
                CommNetNetwork.Add(new GateRelay(gate, partner, power));
                added++;
            }
            return added;
        }
    }

    // Puts the ground stations back where they stand. When the network starts, the game works out each station's latitude,
    // longitude and height from where its buildings are drawn, and keeps them for the whole scene. With a craft at one of
    // this pack's worlds, Kerbin is 3e18 m from the middle of the scene and that place is rounded to a hundred million
    // kilometres: the Space Center stood up to 8e10 m beside Kerbin, and a signal home through the Kerbin gate was weak or
    // lost. The same place is found from the station's own world, in small steps that need no rounding.
    static class GroundStations
    {
        const double Far = 1e9;         // metres from the middle: there a drawn place is good to about 100 metres
        static FieldInfo world, lat, lon, alt;

        public static void Hook()
        {
            Patches.Fit("signals home may miss the ground stations while a craft is far from Kerbin", delegate
            {
                Type home = typeof(CommNetHome);
                world = Patches.Field(home, "body", typeof(CelestialBody));
                lat = Patches.Field(home, "lat", typeof(double));
                lon = Patches.Field(home, "lon", typeof(double));
                alt = Patches.Field(home, "alt", typeof(double));
                Patches.After(Patches.Method(home, "CreateNode", 0), typeof(GroundStations), "InPlace");
            });
        }

        static void InPlace(CommNetHome __instance)
        {
            CelestialBody body = world.GetValue(__instance) as CelestialBody;
            Transform node = __instance.nodeTransform;
            if (body == null || node == null || body.position.magnitude < Far) return;
            // from the station up to its world, each step relative to the one above, all of them small
            Vector3d place = (Vector3d)node.localPosition;
            Transform up = node.parent;
            for (; up != null && up != body.transform; up = up.parent)
            {
                Vector3 size = up.localScale;
                place = (Vector3d)(up.localRotation * new Vector3((float)(place.x * size.x), (float)(place.y * size.y), (float)(place.z * size.z)))
                    + (Vector3d)up.localPosition;
            }
            if (up == null) return;         // not on its world after all: leave it as the game has it
            // As the game's GetLatLonAlt works it out once it has taken the world's own place away; which it cannot do
            // itself out there, where a double steps by 512 metres.
            Vector3d r = body.BodyFrame.WorldToLocal(((Vector3d)(body.transform.rotation * (Vector3)place)).xzy);
            double far = r.magnitude;
            if (!(far > 0)) return;
            r /= far;
            double a = Math.Asin(r.z) * 57.2957795130823, b = Math.Atan2(r.y, r.x) * 57.2957795130823, c = far - body.Radius;
            if (double.IsNaN(a + b + c)) return;
            lat.SetValue(__instance, a);
            lon.SetValue(__instance, b);
            alt.SetValue(__instance, c);
        }
    }

    // the relay off a gate's mouth
    public sealed class GateRelay : CommNode
    {
        public readonly string Gate, Partner;
        // The gate's own shadow on the network. The relay stands 30 km off the middle of the mouth, and the mouth is a body
        // like any other: from there it hid 14 degrees of the sky on its far side, and a craft just out of the gate on that
        // side, 8 km from the middle, had no link within 78 degrees of straight behind it (on Normal, Moderate and Hard,
        // with CommNet on). The network leaves out the shadows of a link's own two ends, so the gate's is made the relay's.
        // Set straight, not with the game's Node.SetOccluder: that puts the node's old shadow (here none) on the network's
        // list in place of the new one, and with a null on that list no link at all is made, anywhere. The relay is never
        // taken off a network (that would take the gate's shadow off with it): a new network gets new relays.
        static readonly FieldInfo Shadow = typeof(CommNetBody).GetField("occluder", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly FieldInfo Mine = typeof(CommNode).BaseType == null ? null
            : typeof(CommNode).BaseType.GetField("<occluder>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        public static bool Shaded { get { return Shadow == null || Mine == null || !typeof(Occluder).IsAssignableFrom(Mine.FieldType); } }

        // The gate itself is given as the place: without one the game cannot draw a link on the map, and fails at it in
        // every frame. Its transform is rounded to a hundred million kilometres out there, so signals use precisePosition;
        // only the line drawn on the map may end beside the gate.
        public GateRelay(CelestialBody gate, string partner, double power) : base(gate.transform)
        {
            Gate = gate.bodyName;
            Partner = partner;
            string shown = gate.bodyDisplayName;
            int tag = shown.IndexOf('^');
            name = Gate;
            displayName = tag < 0 ? shown : shown.Substring(0, tag);
            isControlSourceMultiHop = false;
            DoubleCurve curve = GameVariables.Instance.GetDSNRangeCurve();
            antennaRelay.Update(power, curve, false);
            antennaTransmit.Update(0, curve, false);
            CelestialBody body = gate;
            CommNetBody own = gate.GetComponent<CommNetBody>();
            OnNetworkPreUpdate = delegate
            {
                precisePosition = body.position + new Vector3d(0, 30000, 0);    // clear of the mouth
                // the body makes itself a new shadow each time a network starts: follow it
                Occluder shadow = own == null || Shaded ? null : Shadow.GetValue(own) as Occluder;
                if (shadow != null && !ReferenceEquals(shadow, occluder)) Mine.SetValue(this, shadow);
            };
            precisePosition = body.position;
        }
    }

    // the game's network, with the two mouths of every gate joined
    public sealed class WormholeNetwork : CommNetwork
    {
        protected override bool SetNodeConnection(CommNode a, CommNode b)
        {
            GateRelay x = a as GateRelay, y = b as GateRelay;
            if (x != null && y != null && (x.Partner == y.Gate || y.Partner == x.Gate))       // through the throat
                return TryConnect(a, b, 1e-7, true, true, true);
            return base.SetNodeConnection(a, b);
        }
    }
}
