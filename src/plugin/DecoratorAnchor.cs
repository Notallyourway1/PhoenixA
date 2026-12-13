using System.Collections.Generic;
using UnityEngine;

namespace PhoenixSky
{
    // Unity prefabs that the ScaledDecorator mod instantiates under Phoenix A's scaled body (named in
    // SkyMath.DecoratorPrefabs). That body is far beyond the camera's draw distance, so they would never show where
    // ScaledDecorator puts them: this moves each one in front of the camera every frame, at the size and
    // direction it would have at the sky's drawn distance. Prefabs are authored with 1 unit = 1 horizon radius,
    // +Y along the north jet, +X sideways.
    //
    // Each one is first taken out from under that body. A child's place is kept relative to its parent in single
    // precision, and under a body some 5e14 units off that put the jet dozens of pixels from where it was wanted,
    // somewhere else every frame. (unity\check-placement.ps1 measures this in a real engine.)
    //
    // A prefab is real 3D, and the camera cuts everything past its far plane with a straight edge. The sky's own meshes
    // are squeezed inside the far plane vertex by vertex, a prefab cannot be. So each one fades out as the camera comes
    // so close that its far side would pass the far plane (SkyMath.DecoratorFit), and the sky's own jets and disk
    // carry the view there.
    internal class DecoratorAnchor
    {
        class Prefab
        {
            public Transform Root;
            public ParticleSystemRenderer[] Renderers;
            public Color[] BaseTint;
            public float Shown = 1f;
        }

        readonly Dictionary<Transform, Prefab> known = new Dictionary<Transform, Prefab>();
        readonly List<Prefab> roots = new List<Prefab>();
        // each material's tint before any fade. A prefab built again shares the material, which may still be faded:
        // taking that as its own tint would leave it dimmer every time.
        readonly Dictionary<Material, Color> tints = new Dictionary<Material, Color>();
        static readonly string[] GameShaders = { "KSP/Particles/Additive", "Legacy Shaders/Particles/Additive", "Particles/Additive" };
        readonly List<Transform> gone = new List<Transform>(), found = new List<Transform>();
        float nextScan;
        bool logged, reportedPlacement;
        int appliedLayer = -1;

        public int Count { get { return roots.Count; } }

        public void Scan(CelestialBody body)
        {
            if (Time.realtimeSinceStartup < nextScan) return;
            nextScan = Time.realtimeSinceStartup + 3f;
            gone.Clear();
            foreach (Transform t in known.Keys) if (t == null) gone.Add(t);
            foreach (Transform t in gone) known.Remove(t);
            if (body != null && body.scaledBody != null)
            {
                // listed first: taking one out while walking the children would skip the next
                found.Clear();
                foreach (Transform t in body.scaledBody.transform)
                    if (SkyMath.IsDecoratorPrefab(t.name)) found.Add(t);
                foreach (Transform t in found) Adopt(t);
            }
            roots.Clear();
            roots.AddRange(known.Values);
            if (roots.Count > 0 && !logged && body != null)
            {
                logged = true;
                Debug.Log("[PhoenixSky] found " + roots.Count + " ScaledDecorator prefab(s) under " + body.bodyName);
            }
        }

        // Take a prefab from under the body and keep it: it is ours to place from now on, in every scene.
        void Adopt(Transform t)
        {
            t.SetParent(null, false);
            if (Application.isPlaying) Object.DontDestroyOnLoad(t.gameObject);
            // Shown -1: the first Place writes the fade, whatever state the material was left in
            Prefab p = new Prefab { Root = t, Renderers = t.GetComponentsInChildren<ParticleSystemRenderer>(true), Shown = -1f };
            p.BaseTint = new Color[p.Renderers.Length];
            for (int i = 0; i < p.Renderers.Length; i++)
            {
                Material m = p.Renderers[i].sharedMaterial;
                Color tint = Color.white;
                if (m != null)
                {
                    MakeDrawable(m);
                    string key = TintOf(m);
                    if (key != null && !tints.TryGetValue(m, out tint)) tints[m] = tint = m.GetColor(key);
                }
                p.BaseTint[i] = tint;
            }
            known[t] = p;
        }

        static string TintOf(Material m)
        {
            return m.HasProperty("_Tint") ? "_Tint" : m.HasProperty("_TintColor") ? "_TintColor" : null;
        }

        // On macOS and Linux (or Windows forced onto another graphics API) the bundle's shader cannot run and the
        // jets come out solid magenta: the material is given the game's own additive particle shader instead.
        void MakeDrawable(Material m)
        {
            Shader had = m.shader;
            bool windows = Application.platform == RuntimePlatform.WindowsPlayer || Application.platform == RuntimePlatform.WindowsEditor;
            if (had == null || !SkyMath.NeedsGameShader(had.isSupported, had.name == "PhoenixA/ParticleAdd", windows)) return;
            Shader game = null;
            foreach (string name in GameShaders)
                if (game == null) game = Shader.Find(name);
            if (game == null) return;
            Color tint = m.GetColor("_Tint");
            if (tint.a <= 0f) tint = Color.white;
            m.shader = game;
            m.renderQueue = 2497;                 // where ours sat: before Singularity's lensing
            m.DisableKeyword("SOFTPARTICLES_ON");
            // these shaders double their tint
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(tint.r * 0.5f, tint.g * 0.5f, tint.b * 0.5f, tint.a * 0.5f));
            Debug.Log("[PhoenixSky] " + m.name + ": its shader cannot run on this machine, using " + game.name);
        }

        public void Place(Vector3 cameraPosition, Vec3d toward, double proxyDistance, double drawnMetres,
                          double unitMetres, Vec3d axis, Vec3d side, int layer, double farClip, double northMetres, double southMetres,
                          bool otherDrawsHole)
        {
            double s = SkyMath.DecoratorScale(proxyDistance, drawnMetres, unitMetres);
            if (!(s > 0)) return;
            Vec3d z = Vec3d.Cross(side, axis).Normalized;
            Quaternion rotation = Quaternion.LookRotation(new Vector3((float)z.x, (float)z.y, (float)z.z),
                                                          new Vector3((float)axis.x, (float)axis.y, (float)axis.z));
            Vector3 position = cameraPosition + new Vector3((float)(toward.x * proxyDistance), (float)(toward.y * proxyDistance),
                                                            (float)(toward.z * proxyDistance));
            foreach (Prefab p in roots)
            {
                Transform t = p.Root;
                if (t == null) continue;
                double extent = SkyMath.DecoratorExtent(t.name, unitMetres, northMetres, southMetres);
                float shown = (float)SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(proxyDistance, s, extent, farClip));
                if (!SkyMath.DecoratorShown(t.name, otherDrawsHole)) shown = 0f;
                if (shown <= 0.002f)
                {
                    if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
                    p.Shown = 0f;
                    continue;
                }
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                if (Mathf.Abs(shown - p.Shown) > 0.004f) Fade(p, shown);
                Vector3 parent = t.parent != null ? t.parent.lossyScale : Vector3.one;
                t.position = position;
                t.rotation = rotation;
                t.localScale = new Vector3((float)s / Mathf.Max(parent.x, 1e-20f), (float)s / Mathf.Max(parent.y, 1e-20f),
                                           (float)s / Mathf.Max(parent.z, 1e-20f));
                // only when it changes: walking every child each frame costs allocations for nothing
                if (layer != appliedLayer || t.gameObject.layer != layer) SetLayer(t, layer);
                if (!reportedPlacement) Report(t, s, layer, Vector3.Distance(t.position, position) / proxyDistance);
            }
            appliedLayer = layer;
            if (roots.Count > 0) reportedPlacement = true;
        }

        // the materials' tint carries the fade; the particles' own colours are untouched
        static void Fade(Prefab p, float shown)
        {
            p.Shown = shown;
            for (int i = 0; i < p.Renderers.Length; i++)
            {
                if (p.Renderers[i] == null) continue;
                Material m = p.Renderers[i].sharedMaterial;
                if (m == null) continue;
                string key = TintOf(m);
                if (key == null) continue;
                Color c = p.BaseTint[i];
                c.a *= shown;
                m.SetColor(key, c);
            }
        }

        // Once, in the log: whether a prefab can draw at all. An inactive parent (the scaled body switched off) hides it.
        // off: how far from the wanted spot it ended up, in radians as the camera sees it
        static void Report(Transform t, double scale, int layer, double off)
        {
            ParticleSystem[] systems = t.GetComponentsInChildren<ParticleSystem>(true);
            int playing = 0;
            foreach (ParticleSystem ps in systems) if (ps.isPlaying) playing++;
            Debug.Log("[PhoenixSky] prefab " + t.name + ": " + systems.Length + " particle systems (" + playing + " playing), "
                      + "scale " + scale.ToString("G4") + ", layer " + layer + ", active in hierarchy " + t.gameObject.activeInHierarchy
                      + ", off its spot by " + off.ToString("G2") + " rad");
            if (off > 0.001) Debug.LogWarning("[PhoenixSky] prefab " + t.name + " is not where it was put: it will jitter");
            if (!t.gameObject.activeInHierarchy)
                Debug.LogWarning("[PhoenixSky] prefab " + t.name + " is switched off by its parent, so it will not draw");
            if (systems.Length == 0)
                Debug.LogWarning("[PhoenixSky] prefab " + t.name + " has no particle systems: is the bundle the right one?");
        }

        public void Hide()
        {
            foreach (Prefab p in roots)
                if (p.Root != null && p.Root.gameObject.activeSelf) p.Root.gameObject.SetActive(false);
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform child in t) SetLayer(child, layer);
        }
    }
}
