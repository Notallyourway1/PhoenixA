using System;
using System.IO;
using UnityEngine;

// The star shader and the squares it draws stars on. A shader is built for one system at a time, so there is a bundle
// for each. Where there is none for this one, or it cannot run, Ready is false and the plugin draws the stars with
// its own geometry, as it did before.
namespace PhoenixSky
{
    internal class StarShaderPool
    {
        const int Most = 6;                    // faces on screen at once: a close pair is two
        const int Queue = 2493;                // where the plain faces go: over the game's ball, under wind and loops

        static Shader shader;                  // kept across scene changes: a bundle cannot be opened twice
        static bool looked;

        class Square
        {
            public GameObject Obj;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Material Material;
        }

        readonly Square[] squares = new Square[Most];
        readonly Vector3[] corners = new Vector3[4];
        readonly Vector2[] looks = new Vector2[4];
        readonly Vector4[] spots = new Vector4[StarUniforms.MostSpots];
        readonly Transform parent;
        int used;

        public StarShaderPool(Transform parent) { this.parent = parent; }

        public bool Ready { get { return shader != null; } }

        public static string BundleFor(RuntimePlatform platform)
        {
            if (platform == RuntimePlatform.WindowsPlayer) return "phoenixa-stars-windows.shaderbundle";
            if (platform == RuntimePlatform.OSXPlayer) return "phoenixa-stars-macosx.shaderbundle";
            if (platform == RuntimePlatform.LinuxPlayer) return "phoenixa-stars-linux.shaderbundle";
            return null;
        }

        public static void Load()
        {
            if (looked) return;
            looked = true;
            try
            {
                string name = BundleFor(Application.platform);
                string path = name == null ? null : KSPUtil.ApplicationRootPath + "GameData/PhoenixA/Shaders/" + name;
                if (path == null || !File.Exists(path))
                {
                    Debug.Log("[PhoenixSky] no star shader for " + Application.platform + ": stars drawn without it");
                    return;
                }
                AssetBundle bundle = AssetBundle.LoadFromFile(path);
                if (bundle == null)
                {
                    Debug.LogWarning("[PhoenixSky] could not open " + name + ": stars drawn without it");
                    return;
                }
                Shader[] found = bundle.LoadAllAssets<Shader>();
                bundle.Unload(false);
                if (found.Length == 0 || !found[0].isSupported)
                {
                    Debug.LogWarning("[PhoenixSky] the star shader cannot run here: stars drawn without it");
                    return;
                }
                shader = found[0];
                Debug.Log("[PhoenixSky] star shader " + shader.name + " from " + name);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] star shader not loaded: " + e.Message);
            }
        }

        public void Begin() { used = 0; }

        static Vector4 V4(float[] a) { return new Vector4(a[0], a[1], a[2], a[3]); }

        // False if there is no square to spare (or no shader): the caller then draws the star its other way.
        public bool Draw(StarUniforms u, double proxyRadius, Vector3 cameraPosition, int unityLayer)
        {
            if (shader == null || used >= Most) return false;
            Square q = squares[used] ?? (squares[used] = Make(used));
            used++;
            for (int i = 0; i < 4; i++)
            {
                // all four corners are equally far off, so pulling them inside the far plane leaves the square flat
                Vec3d p = SkyMath.ToProxy(StarImpostor.Corner(u, i), proxyRadius);
                corners[i] = new Vector3((float)p.x, (float)p.y, (float)p.z);
                looks[i] = new Vector2((float)((i % 2 == 0 ? -1 : 1) * u.Tan), (float)((i < 2 ? -1 : 1) * u.Tan));
            }
            q.Mesh.vertices = corners;
            q.Mesh.uv = looks;
            q.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (float)(proxyRadius * 4));

            Material m = q.Material;
            m.SetVector("_Colour", V4(u.Colour));
            m.SetVector("_Tint", V4(u.Tint));
            m.SetVector("_Shape", V4(u.Shape));
            m.SetVector("_Face", V4(u.Face));
            m.SetVector("_Corona", V4(u.Corona));
            m.SetVector("_Motion", V4(u.Motion));
            m.SetVector("_Skins", V4(u.Skins));
            m.SetVector("_East", V4(u.East));
            m.SetVector("_Pole", V4(u.Pole));
            m.SetVector("_Front", V4(u.Front));
            for (int i = 0; i < spots.Length; i++) spots[i] = V4(u.Spot[i]);
            m.SetVectorArray("_Spot", spots);
            m.SetFloat("_SpotCount", u.SpotCount);

            q.Obj.layer = unityLayer;
            q.Obj.transform.position = cameraPosition;
            q.Renderer.enabled = true;
            return true;
        }

        Square Make(int i)
        {
            Square q = new Square();
            q.Obj = new GameObject("PhoenixSky star " + i);
            q.Obj.transform.parent = parent;
            q.Mesh = new Mesh();
            q.Mesh.MarkDynamic();
            q.Mesh.vertices = new Vector3[4];                 // the corners move every frame; how they join never does
            q.Mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            q.Obj.AddComponent<MeshFilter>().sharedMesh = q.Mesh;
            q.Renderer = q.Obj.AddComponent<MeshRenderer>();
            q.Material = new Material(shader);
            q.Material.renderQueue = Queue;
            q.Renderer.sharedMaterial = q.Material;
            q.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.Renderer.receiveShadows = false;
            q.Renderer.enabled = false;
            return q;
        }

        // switch off whatever this frame did not use
        public void End()
        {
            for (int i = used; i < Most; i++)
                if (squares[i] != null) squares[i].Renderer.enabled = false;
        }

        public void Hide()
        {
            used = 0;
            End();
        }
    }
}
