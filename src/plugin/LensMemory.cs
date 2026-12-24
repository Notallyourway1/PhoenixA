using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

// Singularity makes every lens a 2048 pixel cube map (over 100 MB of video memory) as a scene loads, and keeps it: with
// this pack's 35 gates that is several gigabytes, for windows nobody is near. Here the maps of the pack's gates and its
// small black hole are let go while their lenses are too small on screen to be drawn, and made again as they come into
// view. The lenses of other mods are left alone. saveLensMemory = false in Configs/Sky.cfg turns this off.
namespace PhoenixSky
{
    internal class LensMemory
    {
        class Lens
        {
            public string Body;
            public Component Object;                // Singularity's object on the body's scaled version
            public MeshRenderer Renderer;
            public RenderTexture Map;               // what it shows, drawn by Singularity
            public FieldInfo Through;               // the map of the lens it looks into, for a gate
            public float Radius;                    // that decides how near it has to be, in scaled space (SkyGate.KeptRadius)
            public float NextSearch;
            public bool Near, SwitchedOff;
        }

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        readonly Lens[] lenses;
        readonly bool[] near, wanted;
        readonly int[] looksInto;
        readonly Func<int, int> shown;      // kept: one made anew each frame would be garbage
        bool told, broken;

        public LensMemory(List<string> bodies)
        {
            lenses = new Lens[bodies.Count];
            for (int i = 0; i < lenses.Length; i++) lenses[i] = new Lens { Body = bodies[i] };
            near = new bool[lenses.Length];
            wanted = new bool[lenses.Length];
            looksInto = new int[lenses.Length];
            shown = Shown;
        }

        // which lens this one shows the inside of, or -1
        int Shown(int i)
        {
            Lens l = lenses[i];
            if (l.Object == null || l.Through == null) return -1;
            RenderTexture seen = MapOf(l.Through.GetValue(l.Object) as Component);
            if (seen == null) return -1;
            for (int j = 0; j < lenses.Length; j++)
                if (lenses[j].Map == seen) return j;
            return -1;
        }

        // Singularity reads its settings from the loaded configs anew in every scene it starts in, so making the size
        // smaller there, in memory only, is all it takes: call this at the main menu. It has one size for every mod's
        // lenses, so theirs get it too. Never makes a map bigger than it is set to. True if anything was changed.
        public static bool Shrink(int size)
        {
            bool changed = false;
            foreach (ConfigNode singularity in GameDatabase.Instance.GetConfigNodes("Singularity"))
                foreach (ConfigNode config in singularity.GetNodes("Singularity_config"))
                {
                    changed |= AtMost(config, "objectCubemapResolution", size);
                    changed |= AtMost(config, "galaxyCubemapResolution", size * 2);     // the sky behind them: one a scene
                }
            return changed;
        }

        static bool AtMost(ConfigNode node, string key, int size)
        {
            int now;
            if (!int.TryParse(node.GetValue(key), out now) || now <= size) return false;
            node.SetValue(key, size.ToString());
            return true;
        }

        // call before the scaled space camera draws: it is the one Singularity draws its maps for
        public void Update(Camera scaled)
        {
            if (broken || FlightGlobals.Bodies == null) return;
            try
            {
                Vector3 eye = scaled.transform.position;
                for (int i = 0; i < lenses.Length; i++)
                {
                    Lens l = lenses[i];
                    near[i] = false;
                    looksInto[i] = -1;
                    if (l.Object == null && !Find(l)) continue;
                    double pixels = SkyGate.LensPixels(l.Radius, (l.Object.transform.position - eye).magnitude, Screen.height, scaled.fieldOfView);
                    near[i] = l.Near = SkyGate.LensNear(pixels, l.Near);
                }
                SkyGate.Trace(near, looksInto, shown, LensViews.OneDeep);
                SkyGate.MapsWanted(near, looksInto, wanted, LensViews.OneDeep);

                int released = 0;
                for (int i = 0; i < lenses.Length; i++)
                {
                    Lens l = lenses[i];
                    if (l.Object == null) continue;
                    // a map that is wanted is made before the lens can be drawn with it
                    if (wanted[i] && !l.Map.IsCreated()) l.Map.Create();
                    // a lens under a pixel across shows nothing, and one left on would have its map made again
                    if (!near[i] && l.Renderer.enabled) { l.Renderer.enabled = false; l.SwitchedOff = true; }
                    else if (near[i] && l.SwitchedOff) { l.Renderer.enabled = true; l.SwitchedOff = false; }
                    if (!wanted[i] && l.Map.IsCreated()) { l.Map.Release(); released++; }
                }
                if (released > 0 && !told)
                {
                    told = true;
                    Debug.Log("[PhoenixSky] let go of " + released + " of Singularity's lens maps; each comes back as its lens comes into view");
                }
            }
            catch (Exception e)
            {
                broken = true;
                Restore();
                Debug.LogWarning("[PhoenixSky] leaving Singularity's lens maps alone: " + e.Message);
            }
        }

        // Every lens on again. Their maps need nothing: Unity makes one again as soon as Singularity draws into it.
        public void Restore()
        {
            foreach (Lens l in lenses)
                if (l.SwitchedOff && l.Renderer != null) { l.Renderer.enabled = true; l.SwitchedOff = false; }
        }

        static RenderTexture MapOf(Component cubeMap)
        {
            if (cubeMap == null) return null;
            FieldInfo field = cubeMap.GetType().GetField("singularityCubemap", Any);
            return field == null ? null : field.GetValue(cubeMap) as RenderTexture;
        }

        // Singularity sets its lenses up a moment after a scene has loaded, and anew in every scene
        bool Find(Lens l)
        {
            if (Time.realtimeSinceStartup < l.NextSearch) return false;
            l.NextSearch = Time.realtimeSinceStartup + 2f;
            CelestialBody body = FlightGlobals.Bodies.Find(b => b.bodyName == l.Body);
            if (body == null || body.scaledBody == null) return false;
            foreach (MonoBehaviour c in body.scaledBody.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (c == null || c.GetType().Name != "SingularityObject") continue;
                Type type = c.GetType();
                FieldInfo radius = type.GetField("enclosingMeshRadius", Any), renderer = type.GetField("singularityMeshRenderer", Any),
                          cube = type.GetField("singularityCubeMap", Any), gravity = type.GetField("gravity", Any),
                          target = type.GetField("wormholeTarget", Any);
                if (radius == null || renderer == null || cube == null || gravity == null || target == null)
                    throw new MissingFieldException("this Singularity is built differently");
                MeshRenderer drawn = renderer.GetValue(c) as MeshRenderer;
                RenderTexture map = MapOf(cube.GetValue(c) as Component);
                if (drawn == null || map == null) return false;         // still being set up
                l.Radius = (float)SkyGate.KeptRadius(Convert.ToDouble(radius.GetValue(c)), Convert.ToDouble(gravity.GetValue(c)),
                                                     !string.IsNullOrEmpty(target.GetValue(c) as string));
                l.Renderer = drawn;
                l.Map = map;
                l.Through = type.GetField("wormholeCubeMap", Any);
                l.Near = l.SwitchedOff = false;
                l.Object = c;
                return true;
            }
            return false;
        }
    }
}
