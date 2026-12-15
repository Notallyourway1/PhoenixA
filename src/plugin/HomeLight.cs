using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Keeps every star as strong as it was made, wherever home is. Kopernicus works out the power of a star from the light
    // its config gives "at home" and the size of home's orbit round its star. Every star's config, this pack's, every other
    // pack's and Kerbol's own, counts on Kerbin's 13.6 million km.
    //
    // With the Space Center on one of this pack's worlds (HomeSwitch.cfg), every star in the game would shine stronger or
    // weaker by the square of the difference, Kerbol on Kerbin too: from Nidelle, which counts from Ignavar's orbit round the
    // black hole, 1.7e12 times as strong. So the count stays Kerbin's. Kopernicus keeps it twice: once for the heat code
    // (KopernicusStar.HomeBodySMA), and once, worked out the first time it is needed, for its solar panels
    // (LightShifter.SolarIntensityAtHomeMultiplier). The panels also write the world's reflected light straight into their
    // craft's heat code, and a new craft's first step uses it: with home on Nidelle or Aubrin a rocket with solar panels
    // lost its engines on the launch pad to 6.2e14 W/m2 of light from the ground.
    //
    // With home on another pack's world (Cosmic Serenity and Kcalbeloh have switches of their own), the stars of that pack
    // are its own business: Kcalbeloh corrects its own for each of its homes. Ours are scaled back so that they shine as they
    // were made. Otherwise, with home on Poseidon, 3.1e10 m from its star, crafts by every one of them would take 5.3 times
    // the sunlight and solar panels give 5.3 times the power; on Hundun 0.13 times; on Kcalbeloh's Efil, which that switch
    // renames Kerbin, 26 times (some 300 kW/m2 at Aubrin); on its Mehtna a 630th.
    static class HomeLight
    {
        static FieldInfo reference;     // Kopernicus' KopernicusStar.HomeBodySMA
        static FieldInfo panels;        // its LightShifter.SolarIntensityAtHomeMultiplier: 4 pi times that squared, 0 till first needed
        static FieldInfo stars, shifter, power;
        static readonly Dictionary<object, double> made = new Dictionary<object, double>();    // our stars' own strengths

        public static void Hook()
        {
            Patches.Fit("with home on another world than Kerbin, stars may shine with another strength", delegate
            {
                Type star = Patches.Class("Kopernicus.Components.KopernicusStar"), runtime = Patches.Class("Kopernicus.RuntimeUtility.RuntimeUtility");
                Type light = Patches.Class("Kopernicus.Components.LightShifter");
                if (star == null || runtime == null || light == null) throw new Exception("this Kopernicus keeps its stars another way");
                reference = Patches.Field(star, "HomeBodySMA", typeof(double));
                stars = Patches.Field(star, "Stars", typeof(IList));
                shifter = Patches.Field(star, "shifter", light);
                power = Patches.Field(light, "solarLuminosity", typeof(double));
                // not in every Kopernicus: without it only the heat code's count is set
                panels = light.GetField("SolarIntensityAtHomeMultiplier", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
                if (panels != null && panels.FieldType != typeof(double)) panels = null;
                Patches.After(Patches.Method(runtime, "CalculateHomeBodySMA", 0), typeof(HomeLight), "AsFromKerbin");
                AsFromKerbin();         // Kopernicus may have worked it out already
            });
            if (reference != null)
                Patches.Fit("with home out here, the game's own count of the stars' strength is far off for a moment as a flight starts", delegate
                {
                    gameCount = Patches.Field(typeof(PhysicsGlobals), "solarLuminosity", typeof(double));
                    Patches.After(Patches.Method(typeof(PhysicsGlobals), "CalculateValues", 0), typeof(HomeLight), "LikeKopernicus");
                });
            Unmoved();
        }

        // The game keeps a count of its own as well (PhysicsGlobals.CalculateValues, as each flight starts and on changing
        // crafts). It walks from home up to Kerbol itself, not to the first star, so from any of this pack's worlds it counts
        // from Phoenix A's orbit round Kerbol, 3e18 m: every star 4.9e16 times too strong, till Kopernicus counts again at the
        // next heat or solar panel step. In the test game nothing turned that into light in between (a new craft's first look
        // at the air takes only its temperature), but a mod reading it then would. So it is Kopernicus' count at once.
        static FieldInfo gameCount;     // PhysicsGlobals.solarLuminosity

        static void LikeKopernicus()
        {
            double sma = (double)reference.GetValue(null);
            CelestialBody home = FlightGlobals.GetHomeBody();
            if (!(sma > 0) || PhysicsGlobals.Instance == null || home == null || !Worlds.Ours(home)) return;
            double wanted = Math.Pow(sma, 2) * 4 * Math.PI * PhysicsGlobals.SolarLuminosityAtHome;      // as Kopernicus works it out
            if (PhysicsGlobals.SolarLuminosity != wanted) gameCount.SetValue(PhysicsGlobals.Instance, wanted);
        }

        static double back = 1, told = 1;               // what this pack's stars are to be scaled by; what the log last said
        static string countedFrom = "";
        static bool counted, scaledAll = true;          // the count done; every star of the pack at that strength
        static GameScenes scaledIn = GameScenes.LOADING;
        static float nextTry;
        static bool warnedPanels;

        // Kopernicus counts at the main menu before it has made its stars, so with home on another pack's world there were
        // none to scale yet, and this pack's stars kept the strength of the count: 26 times too strong with Kcalbeloh's home
        // on Efil. FarSpace asks every frame; until the stars are there, this tries again each second, and once more in each
        // new scene. Each star is scaled from its own strength, so nothing adds up.
        public static void Keep()
        {
            if (reference == null || Time.realtimeSinceStartup < nextTry) return;
            if (counted && scaledAll && HighLogic.LoadedScene == scaledIn) return;
            nextTry = Time.realtimeSinceStartup + 1f;
            if (!counted) AsFromKerbin();
            else Apply();
        }

        static void Apply()
        {
            scaledIn = HighLogic.LoadedScene;
            // at 1 the stars are left alone, unless some were scaled before and are to be put back
            scaledAll = (back == 1 && made.Count == 0) || Scale(back) || back == 1;
            if (scaledAll && back != told)
            {
                Debug.Log("[PhoenixSky] " + countedFrom + ": this pack's stars are scaled by " + back.ToString("G4") + " to shine as they were made");
                told = back;
            }
        }

        static void AsFromKerbin()
        {
            CelestialBody home = FlightGlobals.GetHomeBody();
            double kerbins = MadeFor(), was = (double)reference.GetValue(null);
            if (home == null || !(kerbins > 0) || !(was > 0)) return;
            counted = true;
            if (Worlds.Ours(home))
            {
                if (was != kerbins)
                {
                    reference.SetValue(null, kerbins);
                    Debug.Log("[PhoenixSky] home is " + home.bodyName + ": every star keeps the strength it was made with, counted from Kerbin's orbit ("
                              + kerbins.ToString("0") + " m, not " + was.ToString("0") + " m)");
                }
                was = kerbins;
                // set before Kopernicus works it out from home's own orbit, which it does only while it is 0; worked out as it does
                double wanted = Math.Pow(kerbins, 2) * 4 * Math.PI, had = panels == null ? wanted : (double)panels.GetValue(null);
                if (had != wanted)
                {
                    panels.SetValue(null, wanted);
                    if (had != 0) Debug.Log("[PhoenixSky] the solar panels counted from " + Math.Sqrt(had / (4 * Math.PI)).ToString("0") + " m: now from Kerbin's orbit too");
                }
                else if (panels == null && !warnedPanels)
                {
                    warnedPanels = true;
                    Debug.LogWarning("[PhoenixSky] this Kopernicus keeps the solar panels' count another way: with home on " + home.bodyName
                                     + ", crafts with solar panels may take the wrong light");
                }
            }
            back = (kerbins / was) * (kerbins / was);      // 1 with home on one of ours, or on a Kerbin of stock size
            if (Math.Abs(back - 1) < 1e-6) back = 1;        // not for a rounding of the orbits
            countedFrom = "home is " + home.bodyName + ", counted from " + was.ToString("0") + " m";
            Apply();
        }

        // What Kopernicus counted from when this pack's stars were given their light: stock Kerbin's orbit, stretched as far
        // as this game has stretched the pack (a mod that makes the whole game larger means the light to stay the same).
        // The light at a world goes with its distance from its star, so it is measured on orbits inside the pack: not on
        // whatever is called Kerbin (Kcalbeloh's home switch gives that name to a world of its own and keeps stock Kerbin as
        // Nibrek; packs that put a larger Kerbin in its place stretch only their own worlds), and not on Phoenix A's orbit
        // round Kerbol, which moves no star of the pack nearer to its worlds.
        static double MadeFor()
        {
            double[] found = new double[SkyMath.Yardsticks.Length];
            for (int i = 0; i < found.Length; i++)
            {
                CelestialBody b = FlightGlobals.GetBodyByName(SkyMath.Yardsticks[i]);
                found[i] = b == null || b.orbit == null ? 0 : b.orbit.semiMajorAxis;
            }
            double stretched = SkyMath.Stretched(found, SkyMath.YardstickOrbits);
            return stretched > 0 ? SkyMath.KerbinOrbit * stretched : FromStar(FlightGlobals.GetBodyByName("Kerbin"));
        }

        // The orbit Kopernicus counts from for a home on this body: its own, or that of the world it is a moon of.
        static double FromStar(CelestialBody b)
        {
            IList all = stars.GetValue(null) as IList;
            if (b == null || all == null) return 0;
            for (int up = 0; up < 8 && b.orbit != null && b.referenceBody != null; up++, b = b.referenceBody)
                foreach (object s in all)
                {
                    Sun sun = s as Sun;
                    if (sun != null && sun.sun == b.referenceBody) return b.orbit.semiMajorAxis;
                }
            return 0;
        }

        // every one of our stars at its own strength times this; again and again from what it was made with. False: none found.
        static bool Scale(double by)
        {
            IList all = stars.GetValue(null) as IList;
            if (all == null) return false;
            bool any = false;
            foreach (object s in all)
            {
                Sun sun = s as Sun;
                object light = sun == null || sun.sun == null || !Worlds.Ours(sun.sun) ? null : shifter.GetValue(s);
                if (light == null) continue;
                double own;
                if (!made.TryGetValue(s, out own)) made[s] = own = (double)power.GetValue(light);
                power.SetValue(light, own * by);
                any = true;
            }
            return any;
        }

        // For the player, once the Space Center is up: what is wrong with the home switch. Null: nothing.
        public static string Warning { get; private set; }

        public static void Say()
        {
            if (Warning == null || ScreenMessages.Instance == null) return;      // not yet: the message would be lost
            ScreenMessages.PostScreenMessage(Warning, 20f, ScreenMessageStyle.UPPER_CENTER);
            Warning = null;
        }

        // A home switch that moves nothing (a name that is none of the nine worlds) leaves the Space Center where it was
        // without a word, and one that is on together with another mod's leaves two worlds made ready for it. Say so.
        static void Unmoved()
        {
            try
            {
                CelestialBody home = FlightGlobals.GetHomeBody();
                ConfigNode[] set = GameDatabase.Instance.GetConfigNodes("PHOENIX_HOME");
                string wanted = set.Length == 0 ? "" : (set[0].GetValue("HomeSwitch") ?? "").Trim();     // the one the patches read
                if (home == null || SkyMath.SwitchOff(wanted)) return;       // False, or Kerbin and the like: nothing to move
                // another pack's own setting of that name, at the top or one node down. Cosmic Serenity and Kcalbeloh keep
                // theirs at the top (the copies their patches read inside Kopernicus' nodes are deleted at the end).
                // Kcalbeloh's moves the Space Center by renaming its world Kerbin, which nothing else here would show.
                List<string> theirs = new List<string>();
                foreach (UrlDir.UrlConfig c in GameDatabase.Instance.root.AllConfigs)
                {
                    TheirSwitch(c.config, theirs);
                    foreach (ConfigNode inner in c.config.GetNodes()) TheirSwitch(inner, theirs);
                }
                if (!Worlds.Ours(home))
                {
                    if (theirs.Count > 0)
                        Warn("HomeSwitch = " + wanted + " has not moved the Space Center: another mod's home switch has put it on " + Shown(home)
                             + " (" + string.Join(", ", theirs.ToArray()) + "). Use one home switch at a time: set this one to False, or turn the other off");
                    else
                        Warn("HomeSwitch = " + wanted + " has not moved the Space Center: home is " + Shown(home)
                             + ". Use one of the nine names in GameData/PhoenixA/HomeSwitch.cfg");
                    return;
                }
                // another world that calls itself home, or that another mod has given a Space Center
                List<string> others = new List<string>();
                foreach (CelestialBody b in FlightGlobals.Bodies)
                    if (b != null && b != home && b.isHomeWorld) others.Add(b.bodyName);
                foreach (ConfigNode root in GameDatabase.Instance.GetConfigNodes("Kopernicus"))
                    foreach (ConfigNode b in root.GetNodes("Body"))
                    {
                        string name = b.GetValue("name");
                        if (name != null && name != home.bodyName && b.HasNode("SpaceCenter") && !others.Contains(name)) others.Add(name);
                    }
                foreach (string s in theirs) if (!others.Contains(s)) others.Add(s);
                if (others.Count > 0)
                    Warn("the Space Center is on " + Shown(home) + ", but another mod's home switch is on as well (" + string.Join(", ", others.ToArray())
                         + "). Turn one of them off, then start a new game");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] could not read the home switch: " + e.Message);
            }
        }

        // Another pack's switch counts as on only where it moves something. Kcalbeloh's own patches mark it on
        // (HomeSwitchEnabled, for the four names they know); one without such a mark has to name a world of this game, as
        // Cosmic Serenity's do. So a value the other pack ignores itself ("True", a name in the wrong case) says nothing.
        static void TheirSwitch(ConfigNode node, List<string> found)
        {
            if (node == null || node.name == "PHOENIX_HOME") return;
            string set = (node.GetValue("HomeSwitch") ?? "").Trim();
            if (SkyMath.SwitchOff(set)) return;
            string on = node.GetValue("HomeSwitchEnabled");
            if (on != null ? !on.Trim().Equals("True", StringComparison.OrdinalIgnoreCase) : !AWorld(set)) return;
            string pack = node.name.EndsWith("Settings") && node.name.Length > 8 ? node.name.Substring(0, node.name.Length - 8) : node.name;
            string said = pack + "'s HomeSwitch = " + set;
            if (!found.Contains(said)) found.Add(said);
        }

        static bool AWorld(string name)
        {
            foreach (CelestialBody b in FlightGlobals.Bodies)
                if (b != null && string.Equals(b.bodyName, name, StringComparison.Ordinal)) return true;
            return false;
        }

        // a world's name as the game shows it
        static string Shown(CelestialBody b)
        {
            string s = b.displayName ?? b.bodyName;
            int tag = s.IndexOf('^');
            return tag < 0 ? s : s.Substring(0, tag);
        }

        static void Warn(string text)
        {
            Warning = "Phoenix A: " + text + ".";
            Debug.LogWarning("[PhoenixSky] " + Warning);
        }
    }
}
