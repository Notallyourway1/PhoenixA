using System;
using System.Collections.Generic;
using KSP.UI.Screens;
using UnityEngine;

namespace PhoenixSky
{
    // The Wormhole Atlas, on the stock toolbar in flight and in the tracking station: pick a world and it says which
    // gates to fly into, in order, aims at the first of them, and says how deep in the black hole's pull you are.
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public class AtlasWindow : MonoBehaviour
    {
        sealed class Region
        {
            public string Key, Title;
            public int Order;
            public readonly List<CelestialBody> Worlds = new List<CelestialBody>();
        }

        const string Lock = "PhoenixAtlas";

        ApplicationLauncherButton button;
        Texture2D icon;
        bool open, hidden, locked;
        Rect window = new Rect(280, 80, 380, 100);
        RouteMap map;
        List<Region> regions;
        readonly List<CelestialBody> mouths = new List<CelestialBody>();      // the gates
        CelestialBody back;                                                  // the gate to make for first, if adrift
        string openRegion, chosen, from, to;
        List<Hop> road;
        Vector2 scroll;

        void Start()
        {
            if (!HighLogic.LoadedSceneIsFlight && HighLogic.LoadedScene != GameScenes.TRACKSTATION)
            {
                Destroy(this);
                return;
            }
            GameEvents.onGUIApplicationLauncherReady.Add(AddButton);
            GameEvents.onHideUI.Add(Hide);
            GameEvents.onShowUI.Add(Show);
            if (ApplicationLauncher.Ready) AddButton();
        }

        void Hide() { hidden = true; }
        void Show() { hidden = false; }
        void Open() { open = true; from = null; }
        void Close() { open = false; }

        void AddButton()
        {
            if (button != null || ApplicationLauncher.Instance == null || !Chart()) return;
            icon = Icon();
            button = ApplicationLauncher.Instance.AddModApplication(Open, Close, null, null, null, null,
                ApplicationLauncher.AppScenes.FLIGHT | ApplicationLauncher.AppScenes.MAPVIEW | ApplicationLauncher.AppScenes.TRACKSTATION, icon);
        }

        void OnDestroy()
        {
            GameEvents.onGUIApplicationLauncherReady.Remove(AddButton);
            GameEvents.onHideUI.Remove(Hide);
            GameEvents.onShowUI.Remove(Show);
            if (button != null && ApplicationLauncher.Instance != null) ApplicationLauncher.Instance.RemoveModApplication(button);
            if (icon != null) Destroy(icon);
            if (locked) InputLockManager.RemoveControlLock(Lock);
        }

        // the gates, and every world a road leads to, grouped by where you can fly about. False: no Phoenix A.
        bool Chart()
        {
            if (FlightGlobals.GetBodyByName(RouteMap.Hole) == null) return false;
            map = new RouteMap();
            foreach (CelestialBody b in FlightGlobals.Bodies)
                map.AddBody(b.bodyName, b.referenceBody == null || b.referenceBody == b ? null : b.referenceBody.bodyName);
            HashSet<string> gates = new HashSet<string>();
            mouths.Clear();
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_GATE"))
            {
                string body = n.GetValue("body"), partner = n.GetValue("partner");
                CelestialBody gate = body == null ? null : FlightGlobals.GetBodyByName(body);
                if (partner == null || gate == null) continue;
                map.AddGate(body, partner);
                gates.Add(body);
                mouths.Add(gate);
            }

            // With the Space Center moved to one of this pack's worlds (HomeSwitch.cfg) home is out here, and Kerbin one more
            // world to find the road to.
            string home = FlightGlobals.GetHomeBody().bodyName, homeKey = Heading(map.Region(home));
            Dictionary<string, Region> found = new Dictionary<string, Region>();
            foreach (CelestialBody b in FlightGlobals.Bodies)
            {
                bool ours = b.bodyName.StartsWith("PHA_") && !b.isStar && !gates.Contains(b.bodyName);
                if (!(ours || b.bodyName == home || b.bodyName == Kerbin) || map.Route(home, b.bodyName) == null) continue;
                string key = Heading(map.Region(b.bodyName));
                Region region;
                if (!found.TryGetValue(key, out region))
                {
                    region = new Region { Key = key };
                    region.Title = key == homeKey ? "Home" : key == RouteMap.Hole ? "By the black hole"
                        : Shown(FlightGlobals.GetBodyByName(key)) + " system";
                    // home first, then the black hole, then the stars by name
                    region.Order = key == homeKey ? 0 : key == RouteMap.Hole ? 1 : 2;
                    found.Add(key, region);
                }
                region.Worlds.Add(b);
            }
            regions = new List<Region>(found.Values);
            regions.Sort((a, b) => a.Order != b.Order ? a.Order.CompareTo(b.Order) : string.CompareOrdinal(a.Title, b.Title));
            foreach (Region r in regions)
                r.Worlds.Sort((a, b) => Outward(a, b, r.Key));
            return true;
        }

        const string Kerbin = "Kerbin";        // the game's own home, where the gate road begins

        // the heading a region is listed under: the worlds round the black hole itself share one
        static string Heading(string region)
        {
            if (region == null || region == RouteMap.Home || region == RouteMap.Hole) return region;
            CelestialBody centre = FlightGlobals.GetBodyByName(region);
            return centre != null && centre.isStar ? region : RouteMap.Hole;
        }

        // the order of the worlds under a heading: its middle first, then outward, each planet followed by its moons
        static int Outward(CelestialBody a, CelestialBody b, string centre)
        {
            double aPlanet, aMoon, bPlanet, bMoon;
            Place(a, centre, out aPlanet, out aMoon);
            Place(b, centre, out bPlanet, out bMoon);
            return aPlanet != bPlanet ? aPlanet.CompareTo(bPlanet) : aMoon.CompareTo(bMoon);
        }

        static void Place(CelestialBody b, string centre, out double planet, out double moon)
        {
            moon = 0;
            planet = -1;
            if (b.bodyName == centre || b.orbit == null) return;
            CelestialBody p = b;
            while (p.referenceBody.bodyName != centre && p.referenceBody.orbit != null) p = p.referenceBody;
            planet = p.orbit.semiMajorAxis;
            if (p != b) moon = b.orbit.semiMajorAxis;
        }

        static string Shown(CelestialBody b)
        {
            string name = b.bodyDisplayName;
            int tag = name.IndexOf('^');
            return tag < 0 ? name : name.Substring(0, tag);
        }

        // the craft the road starts from: the one being flown, or the one the tracking station looks at, if any
        static Vessel Craft()
        {
            if (HighLogic.LoadedSceneIsFlight) return FlightGlobals.ActiveVessel;
            MapObject focus = PlanetariumCamera.fetch != null ? PlanetariumCamera.fetch.target : null;
            return focus != null ? focus.vessel : null;
        }

        static CelestialBody Here()
        {
            Vessel craft = Craft();
            return craft != null ? craft.mainBody : FlightGlobals.GetHomeBody();
        }

        static Vector3d At(CelestialBody here)
        {
            Vessel craft = Craft();
            return craft != null ? craft.GetWorldPos3D() : here.position;
        }

        void OnGUI()
        {
            bool over = false;
            if (open && !hidden && map != null)
            {
                GUI.skin = HighLogic.Skin;
                window = GUILayout.Window(GetInstanceID(), window, Draw, "Wormhole Atlas", GUILayout.Width(380));
                over = window.Contains(new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y));
            }
            // the wheel scrolls the list, not the camera
            if (over == locked) return;
            locked = over;
            if (over) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.MAP_UI, Lock);
            else InputLockManager.RemoveControlLock(Lock);
        }

        void Draw(int id)
        {
            CelestialBody here = Here();
            GUILayout.Label("From " + Shown(here));
            NearTheHole(here);

            // what is drawn must not change between Unity's layout and drawing passes: a click shows from the next frame
            string expanded = openRegion, picked = chosen;
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(230));
            foreach (Region r in regions)
            {
                bool showing = r.Key == expanded;
                if (GUILayout.Button((showing ? "- " : "+ ") + r.Title)) openRegion = showing ? null : r.Key;
                if (!showing) continue;
                foreach (CelestialBody world in r.Worlds)
                    if (GUILayout.Button((world.bodyName == picked ? "> " : "    ") + Shown(world))) chosen = world.bodyName;
            }
            GUILayout.EndScrollView();

            if (picked != null) Road(here, picked);
            else GUILayout.Label("Pick a world to see the road to it.");
            if (GUILayout.Button("Close") && button != null) button.SetFalse();
            GUI.DragWindow();
        }

        void Road(CelestialBody here, string picked)
        {
            if (from != here.bodyName || to != picked)
            {
                from = here.bodyName;
                to = picked;
                // out in the black hole's own space there is no gate: the road starts at the nearest one
                back = map.Region(from) == RouteMap.Hole ? NearestGate(here) : null;
                road = map.Route(back == null ? from : back.bodyName, to);
                window.height = 0;              // the list of gates may be shorter than the last one
            }
            CelestialBody there = FlightGlobals.GetBodyByName(picked);
            if (road == null)
            {
                GUILayout.Label("No wormhole road leads to " + Shown(there) + " from here.");
                return;
            }
            if (back != null) GUILayout.Label("You are adrift round the black hole. Make for " + Shown(back.referenceBody) + " first.");
            if (road.Count == 0) GUILayout.Label(there == here ? "You are at " + Shown(there) + "." : Shown(there) + " is within reach: just fly there.");
            for (int i = 0; i < road.Count; i++)
            {
                CelestialBody gate = FlightGlobals.GetBodyByName(road[i].Enter);
                GUILayout.Label(i + 1 + ". Fly into the " + Shown(gate) + ", round " + Shown(gate.referenceBody));
            }
            if (road.Count > 0) GUILayout.Label("Then fly to " + Shown(there) + ".");

            CelestialBody aim = road.Count > 0 ? FlightGlobals.GetBodyByName(road[0].Enter) : there;
            GUILayout.BeginHorizontal();
            if (HighLogic.LoadedSceneIsFlight && FlightGlobals.ActiveVessel != null && map.CanTarget(here.bodyName, aim.bodyName)
                && GUILayout.Button(road.Count > 0 ? "Target first gate" : "Target " + Shown(there)))
                FlightGlobals.fetch.SetVesselTarget(aim);
            if (GUILayout.Button("Show on map")) ShowOnMap(aim);
            GUILayout.EndHorizontal();
        }

        CelestialBody NearestGate(CelestialBody here)
        {
            Vector3d at = At(here);
            CelestialBody nearest = null;
            double best = double.MaxValue;
            foreach (CelestialBody gate in mouths)
            {
                double d = (gate.position - at).sqrMagnitude;
                if (d < best) { best = d; nearest = gate; }
            }
            return nearest;
        }

        static void ShowOnMap(CelestialBody body)
        {
            // opened only to be turned to the world at once: no moving out for the craft first (MapOpens)
            if (HighLogic.LoadedSceneIsFlight && !MapView.MapIsEnabled)
            {
                MapOpens.Holding = true;
                try { MapView.EnterMapView(); }
                finally { MapOpens.Holding = false; }
            }
            if (PlanetariumCamera.fetch != null && body.MapObject != null) PlanetariumCamera.fetch.SetTarget(body.MapObject);
        }

        void NearTheHole(CelestialBody here)
        {
            if (map.Region(here.bodyName) == RouteMap.Home) return;
            CelestialBody hole = FlightGlobals.GetBodyByName(RouteMap.Hole);
            double radii = (At(here) - hole.position).magnitude / hole.Radius;
            GUILayout.Label(radii.ToString("N0") + " horizon radii from Phoenix A; clocks here run "
                            + (SkyMath.ClockSlowing(radii) * 100).ToString("0.###") + "% slow.");
        }

        // a small ring of light round a dark middle, drawn here so the pack carries no picture of it
        static Texture2D Icon()
        {
            const int n = 38;
            Texture2D picture = new Texture2D(n, n, TextureFormat.ARGB32, false);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = x - (n - 1) / 2f, dy = y - (n - 1) / 2f, r = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f);
                    float ring = Mathf.Exp(-(r - 0.64f) * (r - 0.64f) / 0.012f);
                    Color c = Color.Lerp(new Color(0.01f, 0.02f, 0.06f), new Color(0.60f, 0.78f, 1f), ring);
                    c.a = r > 0.98f ? 0f : Mathf.Clamp01(Mathf.Max(ring, r < 0.5f ? 0.9f : 0f));
                    picture.SetPixel(x, y, c);
                }
            picture.Apply();
            return picture;
        }
    }
}
