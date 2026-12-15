using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace PhoenixSky
{
    // Dims Kerbol's flare with distance. Some flare packs hold it at the same size and brightness however far away the
    // camera is, so that from another system it blazes like a nearby sun. Handles Scatterer's flare (found by
    // reflection: no dependency) and the stock one. What it changes it remembers, and puts back when you come home.
    internal class KerbolDimmer
    {
        const string Colour = "flareColor";
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        class Scattered
        {
            public Component Flare;
            public FieldInfo Material, Object;
            public Material Dimmed;         // the material "own" and "written" belong to
            public Vector4 Own, Written;
            public MeshRenderer Switched;   // a mesh switched off here, and so to be switched back on
        }

        readonly List<Scattered> scattered = new List<Scattered>();
        readonly Dictionary<SunFlare, float> stock = new Dictionary<SunFlare, float>();
        float nextScan;
        int scans;
        GameScenes scene = GameScenes.LOADING;
        bool reported;

        public void Apply(Camera cam, CelestialBody kerbol, float keep)
        {
            if (HighLogic.LoadedScene != scene)
            {
                scene = HighLogic.LoadedScene;
                scans = 0;
                nextScan = 0;
            }
            if (Time.realtimeSinceStartup >= nextScan)
            {
                // Scatterer's hang on the camera: quick to look for, and in a well modded game half a minute in coming.
                // Finding the game's own walks through everything it has loaded, which there is a hitch: often while a
                // scene settles, then every half minute.
                nextScan = Time.realtimeSinceStartup + 2f;
                FindScatterers(cam, kerbol);
                if (scans < 5 || scans % 15 == 0) FindStock(kerbol);
                scans++;
                Report(kerbol);
            }
            foreach (Scattered s in scattered) Dim(s, keep);
            foreach (KeyValuePair<SunFlare, float> f in stock)
                if (f.Key != null) f.Key.brightnessMultiplier = f.Value * keep;
        }

        // Every flare as it was found, for when nothing will look after them any more.
        public void Restore()
        {
            foreach (Scattered s in scattered) Dim(s, 1f);
            foreach (KeyValuePair<SunFlare, float> f in stock)
                if (f.Key != null) f.Key.brightnessMultiplier = f.Value;
        }

        // flares come and go with the scene: look now and then
        void FindScatterers(Camera cam, CelestialBody kerbol)
        {
            scattered.RemoveAll(s => s.Flare == null);
            Camera scaled = ScaledCamera.Instance != null ? ScaledCamera.Instance.cam : cam;
            foreach (MonoBehaviour c in scaled.GetComponents<MonoBehaviour>())
            {
                if (c == null || c.GetType().FullName != "Scatterer.SunFlare" || scattered.Exists(s => s.Flare == c)) continue;
                Type type = c.GetType();
                FieldInfo source = type.GetField("source", Any), material = type.GetField("sunglareMaterial", Any);
                if (source == null || material == null || source.GetValue(c) as CelestialBody != kerbol) continue;
                scattered.Add(new Scattered { Flare = c, Material = material, Object = type.GetField("sunflareGameObject", Any) });
            }
        }

        void FindStock(CelestialBody kerbol)
        {
            List<SunFlare> gone = new List<SunFlare>();
            foreach (SunFlare f in stock.Keys) if (f == null) gone.Add(f);
            foreach (SunFlare f in gone) stock.Remove(f);
            // FindObjectsOfTypeAll is in both KSP 1.12.5's Unity and newer ones. It also lists templates and
            // switched-off flares, so only those standing in the scene are taken.
            foreach (UnityEngine.Object found in Resources.FindObjectsOfTypeAll(typeof(SunFlare)))
            {
                SunFlare f = found as SunFlare;
                if (f != null && f.gameObject.activeInHierarchy && f.sun == kerbol && !stock.ContainsKey(f)) stock[f] = f.brightnessMultiplier;
            }
        }

        void Report(CelestialBody kerbol)
        {
            if (reported || (scattered.Count == 0 && stock.Count == 0)) return;
            reported = true;
            Debug.Log("[PhoenixSky] dimming " + kerbol.bodyName + "'s flare with distance: " + scattered.Count + " Scatterer, "
                      + stock.Count + " stock");
        }

        static void Dim(Scattered s, float keep)
        {
            if (s.Flare == null) return;
            Material m = s.Material.GetValue(s.Flare) as Material;
            if (m == null || !m.HasProperty(Colour)) return;
            Vector4 now = m.GetVector(Colour);
            // a new material, or one the flare has set again (its settings window does): that is its own colour. With a
            // tolerance, so that a value not read back to the last bit is never mistaken for that and dimmed twice.
            if (m != s.Dimmed || (now - s.Written).sqrMagnitude > 1e-6f) { s.Dimmed = m; s.Own = now; }
            s.Written = s.Own * keep;
            m.SetVector(Colour, s.Written);

            GameObject go = s.Object != null ? s.Object.GetValue(s.Flare) as GameObject : null;
            MeshRenderer mesh = go != null ? go.GetComponent<MeshRenderer>() : null;
            if (mesh == null) return;
            if (keep <= 0.002f && mesh.enabled) { mesh.enabled = false; s.Switched = mesh; }
            else if (keep > 0.002f && s.Switched == mesh) { mesh.enabled = true; s.Switched = null; }
        }
    }
}
