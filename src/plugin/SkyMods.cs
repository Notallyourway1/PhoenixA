using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Gives the mods that draw air, seas, clouds and rings the right sun at this pack's worlds. Scatterer and Kopernicus'
    // rings take its direction from single precision places, which on a world seen from another star's system point anywhere.
    // EVE, Deferred and Realistic Volumetric Aurorae take Kerbol for the sun of every world there is. And Singularity's lenses keep the game's sunlight from failing.
    static class SkyMods
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Hook()
        {
            if (Patches.Class("Scatterer.Scatterer") != null)
            {
                Patches.Fit("air and seas seen from another system may be lit from the wrong side", HookAir);
                Patches.Fit("the picture may smear after a jump", HookSmoothing);
            }
            if (Patches.Class("Atmosphere.CloudsManager") != null)
            {
                Patches.Fit("clouds are lit from Kerbol's side", HookClouds);
                Patches.Fit("thick clouds are lit from Kerbol's side", HookThickClouds);
                Patches.Fit("the shadows of clouds fall away from Kerbol", HookGround);
                Patches.Fit("eclipses are Kerbol's", HookEclipses);
            }
            if (Patches.Class("Deferred.Deferred") != null)
                Patches.Fit("crystals, ice and leaves glow as if Kerbol were their sun", HookDrawn);
            if (Patches.Class("RVA.ScaledAuroraInstance") != null)
                Patches.Fit("auroras fade in Kerbol's daylight", HookAuroras);
            Patches.Fit("the shadow on rings seen from another system may be wrong", HookRings);
            if (Patches.Class("Singularity.SingularityObject") != null)
            {
                Patches.Fit("as a flight starts, the game's sunlight may fail for crafts with a lens before their star", HookLenses);
                Patches.Fit("beside a wormhole every picture round its ring is drawn each frame", LensViews.Hook);
                Patches.Fit("wormholes and black holes may show one side of the sky on every side", LensSky.Hook);
                Patches.Fit("very far off, a lens may be left out of the picture, with an error every frame", LensStack.Hook);
            }
        }

        // ---- Singularity ----

        // Singularity makes each lens from one of Unity's ready-made spheres, on the map's layer, as a child of the body's
        // model, and has the sphere's collider destroyed. Unity does that only at the end of the frame. For that frame the
        // game's own sun ray, from every craft whose star stands behind a lens, stops at a collider that belongs to no body,
        // and the game's sunlight code fails on it: seen at every flight start on Nidelle and Aubrin, where the ray to Phoenix A
        // meets its lens (no sunlight for that step, and an error in the log). The collider is switched off at once instead;
        // Singularity's destroying of it goes on as before.
        static FieldInfo lensObject;

        static void HookLenses()
        {
            Type lens = Patches.Class("Singularity.SingularityObject");
            lensObject = Patches.Field(lens, "singularityGO", typeof(GameObject));
            Patches.After(Patches.Method(lens, "SetupGameObject", 0), typeof(SkyMods), "LensMade");
        }

        static void LensMade(object __instance)
        {
            GameObject made = lensObject.GetValue(__instance) as GameObject;
            Collider shape = made == null ? null : made.GetComponent<Collider>();
            if (shape != null) shape.enabled = false;
        }

        public static void EachFrame(CelestialBody here)
        {
            if (smoothing != null && jumped) Forget();
            if (ground != null || volume != null || drawnLight != null) LightGround(here);
        }

        // ---- Scatterer ----

        static FieldInfo airSun, airWorld, airCasters, airOf, sunPlace, firstCasters, lastCasters;

        static void HookAir()
        {
            Type manager = Patches.Class("Scatterer.ProlandManager"), sky = Patches.Class("Scatterer.SkyNode");
            if (manager == null || sky == null) throw new Exception("another kind of Scatterer");
            airSun = Patches.Field(manager, "sunCelestialBody", typeof(CelestialBody));
            airWorld = Patches.Field(manager, "parentCelestialBody", typeof(CelestialBody));
            airCasters = Patches.Field(manager, "eclipseCasters", typeof(List<CelestialBody>));
            airOf = Patches.Field(sky, "prolandManager", manager);
            sunPlace = Patches.Field(sky, "sunPosRelPlanet", typeof(Vector3));
            firstCasters = Patches.Field(sky, "castersMatrix1", typeof(Matrix4x4));
            lastCasters = Patches.Field(sky, "castersMatrix2", typeof(Matrix4x4));
            MethodInfo toSun = Patches.Method(manager, "getDirectionToMainSun", 0), shadows = Patches.Method(sky, "UpdateEclipseCasters", 0);
            // Both or neither: with the right direction but the wrong places, the moons would seem to stand before the sun.
            Patches.After(shadows, typeof(SkyMods), "AirShadows");
            Patches.After(toSun, typeof(SkyMods), "AirToSun");
        }

        static void AirToSun(object __instance, ref Vector3 __result)
        {
            if (HighLogic.LoadedScene == GameScenes.MAINMENU) return;      // there the worlds are only models
            CelestialBody sun = airSun.GetValue(__instance) as CelestialBody, world = airWorld.GetValue(__instance) as CelestialBody;
            if (sun != null && world != null) __result = (sun.position - world.position).normalized;
        }

        // Only for the map: in flight the game's origin is at the craft, and the places are right.
        static void AirShadows(object __instance)
        {
            if (!MapView.MapIsEnabled) return;
            object air = airOf.GetValue(__instance);
            CelestialBody sun = airSun.GetValue(air) as CelestialBody, world = airWorld.GetValue(air) as CelestialBody;
            List<CelestialBody> casters = airCasters.GetValue(air) as List<CelestialBody>;
            if (sun == null || world == null || world.scaledBody == null || casters == null) return;
            // Scatterer wants metres from the middle of the map's space: from there to where the world stands, and on
            Vector3d middle = (Vector3d)world.scaledBody.transform.position * ScaledSpace.ScaleFactor - world.position;
            Matrix4x4 first = Matrix4x4.zero, last = Matrix4x4.zero;
            for (int i = 0; i < casters.Count && i < 8; i++)
            {
                if (casters[i] == null) continue;
                Vector4 row = (Vector3)(middle + casters[i].position);
                row.w = (float)casters[i].Radius;
                if (i < 4) first.SetRow(i, row);
                else last.SetRow(i - 4, row);
            }
            sunPlace.SetValue(__instance, (Vector3)(middle + sun.position));
            firstCasters.SetValue(__instance, first);
            lastCasters.SetValue(__instance, last);
        }

        // Scatterer smooths edges with what it drew before, moved as the camera has. It adds up how far the origin has gone,
        // and after a jump to another system that sum is too big to tell one frame's way from none: the picture smears
        // until the next scene. It is told to begin anew.
        static Type smoothing;
        static FieldInfo gone, lastFrame, first;
        static bool jumped;

        static void HookSmoothing()
        {
            Type taa = Patches.Class("Scatterer.TemporalAntiAliasing");
            if (taa == null || taa.GetField("accumulatedFloatingOriginOffset", Any) == null) return;       // older ones do not add up
            gone = Patches.Field(taa, "accumulatedFloatingOriginOffset", typeof(Vector3d));
            lastFrame = Patches.Field(taa, "previousCameraFrame", typeof(int));
            first = Patches.Field(taa, "firstFrame", typeof(bool));
            smoothing = taa;
            GameEvents.onFloatingOriginShift.Add(FarSpace.Here.Shifted);
        }

        public static void Shifted(Vector3d by)
        {
            if (by.magnitude > 1e14) jumped = true;
        }

        static void Forget()
        {
            jumped = false;
            foreach (Camera cam in Camera.allCameras)
                foreach (Component taa in cam.GetComponents(smoothing))
                {
                    gone.SetValue(taa, Vector3d.zero);
                    lastFrame.SetValue(taa, -1);
                    first.SetValue(taa, true);
                }
        }

        // ---- Deferred ----

        // Deferred tells the shaders that fill its buffers which way the sun stands, and Parallax lights by that whatever
        // glows of itself: ice, leaves and the insides of crystals. It looks for a light named SunLight, once, as its camera
        // is made. That is Kerbol's: the crystals of another star's world were dark, or lit on their night side.
        static FieldInfo drawnLight, drawnBy;
        static Light nearSun;

        static void HookDrawn()
        {
            Type light = Patches.Class("Deferred.ForwardRenderingCompatibility");
            if (light == null) return;          // older ones do not tell them
            FieldInfo sun = Patches.Field(light, "targetLight", typeof(Light));
            drawnBy = Patches.Field(light, "targetCamera", typeof(Camera));
            Patches.Before(Patches.Method(light, "OnPreRender", 0), typeof(SkyMods), "BeforeDrawn");
            drawnLight = sun;
        }

        // Only for cameras that draw the ground: the map's space, the editors and the menu have lights of their own.
        static void BeforeDrawn(object __instance)
        {
            if (nearSun == null || (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.SPACECENTER)) return;
            Camera by = drawnBy.GetValue(__instance) as Camera;
            if (by == null || (by.cullingMask & (1 << 15)) == 0) return;
            if (!ReferenceEquals(drawnLight.GetValue(__instance), nearSun)) drawnLight.SetValue(__instance, nearSun);
        }

        // ---- Realistic Volumetric Aurorae ----

        // An aurora fades where the sun stands in its sky, and comes back while the world's parent hides that sun. The mod takes
        // Kerbol for it on every world. On Faruna, whose star stood 69 degrees from there, a storm shone at its night strength over
        // sunlit ground. So the world's own star is lent to it as the game's sun while it works that out, once a frame for what the
        // map shows of each world and once for the world you are at, and nothing else runs in between.
        static FieldInfo farAurora, nearAurora;
        static CelestialBody gamesSun;

        static void HookAuroras()
        {
            Type far = Patches.Class("RVA.ScaledAuroraInstance"), near = Patches.Class("RVA.RVAFlightSetup");
            if (near == null) throw new Exception("another kind of Realistic Volumetric Aurorae");
            farAurora = Patches.Field(far, "body", typeof(CelestialBody));
            nearAurora = Patches.Field(near, "body", typeof(CelestialBody));
            MethodInfo farDrawn = Patches.Method(far, "LateUpdate", 0), nearDrawn = Patches.Method(near, "LateUpdate", 0);
            // the way back first: alone it does nothing, while a sun lent without it would stay
            Patches.Finally(farDrawn, typeof(SkyMods), "SunBack");
            Patches.Before(farDrawn, typeof(SkyMods), "LendSun");
            Patches.Finally(nearDrawn, typeof(SkyMods), "SunBack");
            Patches.Before(nearDrawn, typeof(SkyMods), "LendSun");
        }

        static void LendSun(object __instance)
        {
            if (gamesSun != null || Planetarium.fetch == null || Planetarium.fetch.Sun == null) return;
            FieldInfo of = farAurora.DeclaringType.IsInstanceOfType(__instance) ? farAurora : nearAurora;
            Sun star = StarFor(of.GetValue(__instance) as CelestialBody);
            if (star == null || star.sun == Planetarium.fetch.Sun) return;
            gamesSun = Planetarium.fetch.Sun;
            Planetarium.fetch.Sun = star.sun;
        }

        // run however that went, even if it threw
        static void SunBack()
        {
            if (gamesSun == null) return;
            if (Planetarium.fetch != null) Planetarium.fetch.Sun = gamesSun;
            gamesSun = null;
        }

        // ---- EVE ----

        static readonly FieldInfo MapLight = typeof(Sun).GetField("scaledSunLight", Any);

        static FieldInfo flatLight, flatWorld, thickLight, thickWorld, volume, volumeLight, ground, groundLight, groundCameras, cameraLight;

        static void HookClouds()
        {
            Type flat = Patches.Class("Atmosphere.Clouds2D");
            if (flat == null) throw new Exception("another kind of EVE");
            if (MapLight == null) throw new Exception("no light of the map");
            flatLight = Patches.Field(flat, "Sunlight", typeof(Light));
            flatWorld = Patches.Field(flat, "celestialBody", typeof(CelestialBody));
            Patches.After(Patches.Method(flat, "Reassign", 4), typeof(SkyMods), "FlatClouds");
        }

        // EVE has just given these clouds one of Kerbol's two lights: the world's, or the map's
        static void FlatClouds(object __instance)
        {
            Sun star = StarFor(flatWorld.GetValue(__instance) as CelestialBody);
            if (star == null) return;
            Light given = flatLight.GetValue(__instance) as Light, near = star.GetComponent<Light>(), far = MapLight.GetValue(star) as Light;
            bool map = given != null && Sun.Instance != null && given != Sun.Instance.GetComponent<Light>();
            Light right = map && far != null ? far : near;
            if (right != null) flatLight.SetValue(__instance, right);
        }

        static void HookThickClouds()
        {
            Type thick = Patches.Class("Atmosphere.CloudsRaymarchedVolume");
            if (thick == null) return;          // the free EVE has none
            thickLight = Patches.Field(thick, "sunlight", typeof(Light));
            thickWorld = Patches.Field(thick, "parentCelestialBody", typeof(CelestialBody));
            MethodInfo apply = null;
            foreach (MethodInfo m in thick.GetMethods(Any)) if (m.Name == "Apply") apply = m;
            if (apply == null) throw new Exception("no Apply in " + thick.Name);
            Patches.After(apply, typeof(SkyMods), "ThickClouds");
            Type light = Patches.Class("Atmosphere.LightVolume");
            if (light == null) return;
            volumeLight = Patches.Field(light, "sunlight", typeof(Light));
            volume = Patches.Field(light, "instance", light);
        }

        static void ThickClouds(object __instance)
        {
            Sun star = StarFor(thickWorld.GetValue(__instance) as CelestialBody);
            Light right = star == null ? null : star.GetComponent<Light>();
            if (right != null) thickLight.SetValue(__instance, right);
        }

        static void HookGround()
        {
            Type manager = Patches.Class("Atmosphere.ScreenSpaceShadowsManager"), renderer = Patches.Class("Atmosphere.ScreenSpaceShadowsRenderer");
            if (manager == null || renderer == null) return;        // older ones cast no such shadows
            groundLight = Patches.Field(manager, "sunLight", typeof(Light));
            groundCameras = Patches.Field(manager, "cameraToShadowsRenderer", typeof(IDictionary));
            cameraLight = Patches.Field(renderer, "light", typeof(Light));
            ground = Patches.Field(manager, "instance", manager);
        }

        // There is one of each of these for wherever you are. Their light is changed while no camera draws: they add their
        // work to that light before and take it away after, and have to find the same one.
        static void LightGround(CelestialBody here)
        {
            Sun star = StarFor(here);
            if (star == null) star = Sun.Instance;
            Light right = star == null ? null : star.GetComponent<Light>();
            if (right == null) return;
            nearSun = right;
            object lit = volume == null ? null : volume.GetValue(null);
            if (lit != null && !ReferenceEquals(volumeLight.GetValue(lit), right)) volumeLight.SetValue(lit, right);
            object manager = ground == null ? null : ground.GetValue(null);
            if (manager == null) return;
            Light old = groundLight.GetValue(manager) as Light;
            if (ReferenceEquals(old, right)) return;
            groundLight.SetValue(manager, right);
            IDictionary cameras = groundCameras.GetValue(manager) as IDictionary;
            if (cameras == null) return;
            foreach (object shadows in cameras.Values)
                if (shadows != null && ReferenceEquals(cameraLight.GetValue(shadows), old)) cameraLight.SetValue(shadows, right);
        }

        static readonly int SunPos = Shader.PropertyToID("_SunPos"), SunRadius = Shader.PropertyToID("_SunRadius");
        static FieldInfo mapShadow, mapWorld, localShadow, localWorld;

        static void HookEclipses()
        {
            Type map = Patches.Class("CelestialShadows.ScaledShadowComponent"), local = Patches.Class("CelestialShadows.LocalShadowComponent");
            if (map == null || local == null) return;
            mapShadow = Patches.Field(map, "shadowMat", typeof(Material));
            mapWorld = Patches.Field(map, "body", typeof(CelestialBody));
            localShadow = Patches.Field(local, "shadowMaterial", typeof(Material));
            localWorld = Patches.Field(local, "body", typeof(CelestialBody));
            Patches.After(Patches.Method(map, "OnWillRenderObject", 0), typeof(SkyMods), "MapEclipse");
            Patches.After(Patches.Method(local, "OnPreCull", 0), typeof(SkyMods), "LocalEclipse");
        }

        static void MapEclipse(object __instance)
        {
            if (HighLogic.LoadedScene == GameScenes.MAINMENU) return;
            CelestialBody world = mapWorld.GetValue(__instance) as CelestialBody;
            Sun star = StarFor(world);
            if (star == null || star.sun.scaledBody == null || world.scaledBody == null) return;
            Vector4 place = star.sun.scaledBody.transform.position;
            float size = (float)(star.sun.Radius * ScaledSpace.InverseScaleFactor);
            Eclipse(mapShadow.GetValue(__instance) as Material, place, size);
            foreach (Transform layer in world.scaledBody.transform)
            {
                Renderer drawn = layer.GetComponent<Renderer>();
                if (drawn != null) Eclipse(drawn.sharedMaterial, place, size);
            }
        }

        static void LocalEclipse(object __instance)
        {
            if (HighLogic.LoadedScene == GameScenes.MAINMENU) return;
            Sun star = StarFor(localWorld.GetValue(__instance) as CelestialBody);
            if (star != null) Eclipse(localShadow.GetValue(__instance) as Material, star.sun.transform.position, (float)star.sun.Radius);
        }

        static void Eclipse(Material shadow, Vector4 sun, float radius)
        {
            if (shadow == null) return;
            shadow.SetVector(SunPos, sun);
            shadow.SetFloat(SunRadius, radius);
        }

        // ---- Kopernicus' rings ----

        static readonly int RingSun = Shader.PropertyToID("sunPosRelativeToPlanet");
        static FieldInfo ringWorld, ringStar, ringMesh;

        static void HookRings()
        {
            Type ring = Patches.Class("Kopernicus.Components.Ring");
            if (ring == null) throw new Exception("another kind of Kopernicus");
            ringWorld = Patches.Field(ring, "referenceBody", typeof(CelestialBody));
            ringStar = Patches.Field(ring, "brightestStar", typeof(Sun));
            ringMesh = Patches.Field(ring, "ringMr", typeof(MeshRenderer));
            Patches.After(Patches.Method(ring, "Update", 0), typeof(SkyMods), "RingToSun");
        }

        static void RingToSun(object __instance)
        {
            CelestialBody world = ringWorld.GetValue(__instance) as CelestialBody;
            Sun star = ringStar.GetValue(__instance) as Sun;
            MeshRenderer mesh = ringMesh.GetValue(__instance) as MeshRenderer;
            if (world == null || star == null || star.sun == null || mesh == null || mesh.sharedMaterial == null || !Worlds.Ours(world)) return;
            mesh.sharedMaterial.SetVector(RingSun, (Vector3)(star.sun.position - world.position));
        }

        // the star of one of this pack's worlds; null for all others, which stay as they are
        static Sun StarFor(CelestialBody world)
        {
            if (world == null || !Worlds.Ours(world)) return null;
            Sun star = Worlds.StarOf(world);
            return star != null && star.sun != null ? star : null;
        }
    }
}
