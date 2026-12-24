using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Keeps a craft from burning up because of where the map camera is. The heat code (the game's and Kopernicus') reads how
    // far off the stars are from the small models of the bodies that the map shows. Those are placed from the camera, in
    // single precision. Zoom the map out to see the jets, or look at Phoenix A from a craft round Kerbin, and the craft's
    // world and its star stand on the very same spot: no distance, infinite light, no craft. So while the heat is worked out,
    // and only when it would come out wrong (a star out of place, a craft's night lost to the rounding, a world's collider
    // asleep), that space is laid out round the craft, and put back straight after.
    //
    // In the flight integrator's window only that heat code runs. The physics step's window holds every mod's physics code,
    // not only the solar panels', so there every model is placed as the game itself would place it with the middle of its
    // space at the craft: whatever another mod compares there agrees with itself, as in flight view. (Before, only the bodies
    // that matter for the heat moved, and a mod comparing a craft with another body's model, such as Distant Destinies' check
    // of Vidd's rings, could find the craft a long way off from where it was.)
    //
    // A craft that has just jumped to another system, through a gate or with the cheat menu, meets the same for one frame: the
    // heat code learns of its new world only at the next physics step, and till then works with the old one, which from the new
    // place is again one spot with its star. Kopernicus, too, may still have the old star in charge for a frame. Such a frame's
    // numbers are thrown away and the last good ones kept.
    //
    // Two things work out heat. The flight integrator, once a frame: ModularFlightIntegrator, which Kopernicus needs, calls out
    // just before and just after (found by reflection: no dependency). And Kopernicus' solar panels, in the physics step.
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class HeatGuard : MonoBehaviour
    {
        // how far the map's space has been moved to keep the camera at its middle; the game has no other way to it
        static readonly FieldInfo Offset = typeof(ScaledSpace).GetField("totalOffset", BindingFlags.Static | BindingFlags.NonPublic);
        // the world the heat code works with
        static readonly FieldInfo World = typeof(FlightIntegrator).GetField("currentMainBody", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        static readonly List<CelestialBody> near = new List<CelestialBody>();       // all that matter for the heat where the craft is
        static readonly HashSet<CelestialBody> nearSet = new HashSet<CelestialBody>();
        static readonly List<CelestialBody> others = new List<CelestialBody>();
        static readonly List<Transform> moved = new List<Transform>();
        static readonly List<Vector3> from = new List<Vector3>();
        // Kopernicus puts the collider of a body on the map to sleep when it is more than 1.1e7 from the middle of the map's
        // space, and wakes it within 1e7 of it. In map view that middle is the map's camera: zoomed out past 66 million
        // kilometres, a craft's own world had no collider left, the heat code's ray went through it, and the night side had
        // the full light of day (on Vardusk 48 kW/m2). Laid out round the craft, the world is near the middle again; for that
        // moment it gets a twin of its collider, switched off again at the end of the window (any code running inside the
        // window, and any ray cast there, meets it). Kopernicus decides about its own before.
        const double Awake = 1e7;
        static readonly List<CelestialBody> shading = new List<CelestialBody>();     // the near bodies that can stand in a star's light
        static readonly List<SphereCollider> shapes = new List<SphereCollider>();    // their colliders on the map
        static readonly Dictionary<SphereCollider, SphereCollider> twins = new Dictionary<SphereCollider, SphereCollider>();
        static readonly List<SphereCollider> standing = new List<SphereCollider>();  // twins switched on for this layout
        static MethodInfo stored;       // Kopernicus' Storage.Get<bool>: which bodies have no collider on purpose
        static CelestialBody known, star;
        static bool shadowless;         // the world has no model in use: see Placed
        static bool held, reported, timed;
        static object offset;
        static FlightIntegrator laidOut;        // the heat code this space was laid out for; null: for the whole physics step
        static FlightIntegrator jumped;         // heat code that still works with the world its craft has left
        static double light, reflected, ground, air;

        void Start()
        {
            string problem = Hook();
            if (problem == null) Debug.Log("[PhoenixSky] watching that the map's rounding does not heat crafts");
            else Debug.LogWarning("[PhoenixSky] crafts may overheat while the map is zoomed far out, or in a gate: " + problem);
            if (problem == null && stored == null)
                Debug.LogWarning("[PhoenixSky] a craft's night may be lost while the map is zoomed far out: this Kopernicus keeps its bodies another way");
        }

        static string Hook()
        {
            if (Offset == null || Offset.FieldType != typeof(Vector3d)) return "this game keeps its map another way";
            if (World == null) return "this game keeps a craft's world another way";
            Type flight = null;
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                if (a.name == "ModularFlightIntegrator") flight = a.assembly.GetType("ModularFI.ModularFlightIntegrator");
            if (flight == null) return "no ModularFlightIntegrator";
            MethodInfo before = flight.GetMethod("RegisterCalculateSunBodyFluxPre"), after = flight.GetMethod("RegisterCalculateSunBodyFluxPost");
            if (before == null || after == null) return "this ModularFlightIntegrator is too old";
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
            {
                Type store = a.name == "Kopernicus" ? a.assembly.GetType("Kopernicus.Storage") : null;
                if (store == null) continue;
                foreach (MethodInfo m in store.GetMethods(BindingFlags.Static | BindingFlags.Public))
                {
                    ParameterInfo[] p = m.GetParameters();
                    if (m.Name == "Get" && m.IsGenericMethodDefinition && p.Length == 3 && p[0].ParameterType == typeof(CelestialBody) && p[1].ParameterType == typeof(string))
                        stored = m.MakeGenericMethod(typeof(bool));
                }
            }
            BindingFlags ours = BindingFlags.Static | BindingFlags.NonPublic;
            Delegate start = Delegate.CreateDelegate(before.GetParameters()[0].ParameterType, typeof(HeatGuard).GetMethod("BeforeHeat", ours));
            Delegate end = Delegate.CreateDelegate(after.GetParameters()[0].ParameterType, typeof(HeatGuard).GetMethod("AfterHeat", ours));
            after.Invoke(null, new object[] { end });
            before.Invoke(null, new object[] { start });
            // the parts' own physics code runs between these two, and with it every other mod's that runs at the usual time
            TimingManager.FixedUpdateAdd(TimingManager.TimingStage.Earlyish, BeforeParts);
            TimingManager.FixedUpdateAdd(TimingManager.TimingStage.FashionablyLate, PutBack);
            // if any of that breaks off halfway, the map is still right before anything is drawn
            TimingManager.LateUpdateAdd(TimingManager.TimingStage.ObscenelyEarly, PutBack);
            return null;
        }

        static void BeforeHeat(FlightIntegrator heat)
        {
            jumped = null;
            Vessel craft = heat == null ? null : heat.Vessel;
            if (craft == null || craft.mainBody == null) return;
            CelestialBody world = World.GetValue(heat) as CelestialBody;
            bool keep = LocalSun.Warm(world, craft.GetWorldPos3D());
            if (!keep || !ReferenceEquals(world, craft.mainBody))
            {
                jumped = heat;
                light = heat.solarFlux;
                reflected = heat.bodyAlbedoFlux;
                ground = heat.bodyEmissiveFlux;
                air = heat.atmosphereTemperatureOffset;
                return;
            }
            if (held) return;
            LayOut(craft, false);
            laidOut = heat;
        }

        static void AfterHeat(FlightIntegrator heat)
        {
            if (jumped != null && jumped == heat)
            {
                heat.solarFlux = light;
                heat.bodyAlbedoFlux = reflected;
                heat.bodyEmissiveFlux = ground;
                heat.atmosphereTemperatureOffset = air;
            }
            else if (heat != null && heat.Vessel != null && heat.Vessel.mainBody != null)
            {
                // inside the cloud a broken world has round it, most of the light does not come through
                double share = ShatteredWorld.Shade(heat.Vessel);
                if (share < 1)
                {
                    heat.solarFlux *= share;
                    heat.bodyAlbedoFlux *= share;
                    heat.bodyEmissiveFlux *= share;
                }
            }
            jumped = null;
            if (laidOut != null) PutBack();
        }

        static void BeforeParts()
        {
            if (!HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready) return;
            PutBack();
            Vessel craft = FlightGlobals.ActiveVessel;
            if (craft != null) LocalSun.Warm(craft.mainBody, craft.GetWorldPos3D());
            // round the active craft: all that are loaded are so near it that one layout serves them all
            LayOut(craft, true);
        }

        static Vec3d V(Vector3d v) { return new Vec3d(v.x, v.y, v.z); }

        // physics: for the physics step's window, which every mod's physics code shares (see the top)
        static void LayOut(Vessel craft, bool physics)
        {
            if (craft == null || craft.mainBody == null || ScaledSpace.Instance == null) return;
            if (craft.mainBody != known) Learn(craft.mainBody);
            if (star == null || star.scaledBody == null || known.scaledBody == null) return;

            double scale = ScaledSpace.ScaleFactor;
            Vector3d at = craft.transform.position;
            if (!Finite(at)) return;        // a craft its own physics has torn apart: nothing to be done for it here
            if (!Needed(craft, at, scale, physics)) return;

            System.Diagnostics.Stopwatch watch = physics && !timed ? System.Diagnostics.Stopwatch.StartNew() : null;
            offset = Offset.GetValue(null);
            held = true;
            try
            {
                // the game's own sum, so that the craft is at the very middle
                Offset.SetValue(null, at * (double)ScaledSpace.InverseScaleFactor);
                foreach (CelestialBody b in near) Move(b);
                if (physics)
                {
                    foreach (CelestialBody b in others)
                        if (b != null && b.scaledBody != null && b.scaledBody.activeInHierarchy) Move(b);
                }
                else
                {
                    // The map's camera is at the middle of that space as well, and what it looks at close by: with the
                    // craft there now, a planet you look at would stand between the craft and its star. Whatever is nearer
                    // than the star goes where it belongs, too.
                    float reach = star.scaledBody.transform.position.magnitude;
                    foreach (CelestialBody b in others)
                        if (b != null && b.scaledBody != null && b.scaledBody.transform.position.magnitude < reach) Move(b);
                }
                for (int i = 0; i < shading.Count; i++)
                    if (Sleeps(i) && (shading[i].position - at).magnitude < Awake * scale) Stand(shapes[i]);
                Physics.SyncTransforms();       // what stands in the light is found with rays
                if (watch != null)
                {
                    timed = true;
                    Debug.Log("[PhoenixSky] the physics step's layout: " + moved.Count + " models in " + watch.Elapsed.TotalMilliseconds.ToString("0.00") + " ms");
                }
            }
            catch
            {
                PutBack();      // half laid out is worse than not at all
                throw;
            }
            if (reported) return;
            reported = true;
            Debug.Log("[PhoenixSky] the map's rounding would have given this craft the wrong heat: worked out round the craft instead");
        }

        // where the game puts a body's model (ScaledMovement), from the middle that has just been set
        static void Move(CelestialBody b)
        {
            if (b == null || b.scaledBody == null) return;
            Transform model = b.scaledBody.transform;
            moved.Add(model);
            from.Add(model.position);
            model.position = ScaledSpace.LocalToScaledSpace(b.position);
        }

        // Would the heat or the light come out wrong without a layout? The star of this world, the game's own sun (Kerbol, or
        // whatever is the middle of the game), and for a step after a craft has left one of this pack's stars that one: a
        // star in the wrong place burns crafts. Then the craft's night, and in the physics step that of every craft loaded
        // with it (their solar panels work there too).
        static bool Needed(Vessel craft, Vector3d at, double scale, bool physics)
        {
            if (Astray(star, at, scale) || Astray(Planetarium.fetch.Sun, at, scale) || Astray(FlightIntegrator.sunBody, at, scale)) return true;
            if (Asleep(at, scale) || NightLost(at, scale)) return true;
            if (!physics) return false;
            List<Vessel> loaded = FlightGlobals.VesselsLoaded;
            for (int i = 0; loaded != null && i < loaded.Count; i++)
            {
                Vessel v = loaded[i];
                if (v == null || v == craft || v.mainBody != known) continue;
                Vector3d there = v.transform.position;
                if (Finite(there) && NightLost(there, scale)) return true;
            }
            return false;
        }

        // does this star stand wrong, for the craft or for the world it is at?
        static bool Astray(CelestialBody sun, Vector3d craft, double scale)
        {
            if (sun == null || sun.scaledBody == null) return false;
            Vector3d seen = sun.scaledBody.transform.position;
            return SkyMath.Astray(V((seen - ScaledSpace.LocalToScaledSpace(craft)) * scale), V(sun.position - craft))
                || Placed() && SkyMath.Astray(V((seen - known.scaledBody.transform.position) * scale), V(sun.position - known.position));
        }

        // Does the game keep this body's model in place? Not that of a barycenter, or of a body made invisible: Kopernicus
        // switches those off for good, and what is left of them stands where it stood at the start.
        static bool Placed()
        {
            return !shadowless && known.scaledBody != null && known.scaledBody.activeInHierarchy;
        }

        // Could the craft lose its night? The heat code and the solar panels find it with a ray from the craft to its star,
        // which the craft's own world has to stop. The ray starts at the craft's place in the map's space, in single
        // precision, and the world's model is rounded as well: with the map zoomed out to 1e14 m the start was 235 km off and
        // inside the world, which a ray never hits. (While the map looks at another system the game also ties its space anew
        // before it places the models, and for a moment the craft was beside its world.)
        //
        // At or below the datum the ray starts inside the world's sphere, which a ray never hits: such a craft has no night
        // in the flight view either, and a layout cannot give it one. Only a world's model far out of place (2% of its
        // radius, which the map's rounding alone comes to only zoomed out very far) is worth one there. And a start
        // rounded off its place matters only with the star low: with it well up, a ray from anywhere that near leaves the
        // world, and one from inside it is never stopped by it either. So on the day side a landed craft in a zoomed-out
        // map needs no layout for that.
        static bool NightLost(Vector3d craft, double scale)
        {
            double away = (craft - known.position).magnitude, height = away - known.Radius;
            Vector3d exact = ScaledSpace.LocalToScaledSpace(craft);
            double model = Placed() ? (((Vector3d)known.scaledBody.transform.position - exact) * scale - (known.position - craft)).magnitude : 0;
            if (!(height > 0.5)) return !(model <= 0.02 * known.Radius);
            double start = ((Vector3d)(Vector3)exact - exact).magnitude * scale;
            double allowed = Math.Max(1, Math.Min(0.02 * known.Radius, 0.5 * height));
            if (!(model <= allowed)) return true;
            if (start + model <= allowed) return false;
            // how high the star stands, against how far the start may be off, seen from the world's middle, and 2 degrees more
            double up = Vector3d.Dot((craft - known.position) / away, (star.position - craft).normalized);
            return !(up > Math.Min(1, (start + model) / away) + 0.035);
        }

        // has Kopernicus put a body to sleep that would stand near the middle once the space is laid out round the craft?
        static bool Asleep(Vector3d craft, double scale)
        {
            for (int i = 0; i < shading.Count; i++)
                if (Sleeps(i) && (shading[i].position - craft).magnitude < Awake * scale) return true;
            return false;
        }

        static bool Sleeps(int i)
        {
            SphereCollider shape = shapes[i];
            return shape != null && !shape.enabled && shape.gameObject.activeInHierarchy;
        }

        // On the body's own model, so that whoever's ray hits it finds the body there, as with the real one.
        static void Stand(SphereCollider shape)
        {
            SphereCollider twin;
            if (!twins.TryGetValue(shape, out twin) || twin == null)
            {
                twin = shape.gameObject.AddComponent<SphereCollider>();
                twins[shape] = twin;
            }
            twin.center = shape.center;
            twin.radius = shape.radius;
            twin.isTrigger = shape.isTrigger;
            twin.enabled = true;
            standing.Add(twin);
        }

        // Kopernicus switches off every collider of a barycenter and of a body made invisible, for good
        static bool NoShadow(CelestialBody b)
        {
            if (stored == null) return true;
            try
            {
                return (bool)stored.Invoke(null, new object[] { b, "barycenter", false })
                    || (bool)stored.Invoke(null, new object[] { b, "invisibleScaledSpace", false });
            }
            catch (Exception)
            {
                return true;
            }
        }

        static bool Finite(Vector3d v)
        {
            return !double.IsNaN(v.x + v.y + v.z) && !double.IsInfinity(v.x + v.y + v.z);
        }

        static void PutBack()
        {
            laidOut = null;
            if (!held) return;
            held = false;
            for (int i = 0; i < standing.Count; i++)
                if (standing[i] != null) standing[i].enabled = false;
            standing.Clear();
            Offset.SetValue(null, offset);
            for (int i = 0; i < moved.Count; i++)
                if (moved[i] != null) moved[i].position = from[i];
            moved.Clear();
            from.Clear();
        }

        // The star of this world, and the bodies that can light it or stand in that light: every star, the world itself, what
        // it goes round, its moons and its sisters. Moving all there are would be slow in a game full of planet packs.
        static void Learn(CelestialBody main)
        {
            known = main;
            shadowless = stored != null && NoShadow(main);       // not knowing is not a reason to stop checking
            Sun shines = Worlds.StarOf(main);
            star = shines != null ? shines.sun : Planetarium.fetch.Sun;
            ICollection<CelestialBody> stars = Worlds.Stars;
            near.Clear();
            nearSet.Clear();
            foreach (CelestialBody s in stars) Add(s);
            for (CelestialBody b = main; b != null; b = b.referenceBody)
            {
                Add(b);
                if (b.referenceBody == b) break;
            }
            foreach (CelestialBody moon in main.orbitingBodies) Add(moon);
            if (main.referenceBody != null && main.referenceBody != main && !stars.Contains(main.referenceBody))
                foreach (CelestialBody sister in main.referenceBody.orbitingBodies) Add(sister);
            others.Clear();
            foreach (CelestialBody b in FlightGlobals.Bodies) if (!nearSet.Contains(b)) others.Add(b);
            shading.Clear();
            shapes.Clear();
            foreach (CelestialBody b in near)
            {
                if (stars.Contains(b) || b.scaledBody == null || NoShadow(b)) continue;
                SphereCollider shape = b.scaledBody.GetComponent<SphereCollider>();
                if (shape == null) continue;
                shading.Add(b);
                shapes.Add(shape);
            }
        }

        static void Add(CelestialBody b)
        {
            if (b != null && nearSet.Add(b)) near.Add(b);
        }
    }
}
