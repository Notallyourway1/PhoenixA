using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// The star shader and the squares it draws stars on. A shader is built for one system at a time, so there is a bundle
// for each. Where there is none for this one, or it cannot run, Ready is false and the plugin draws the stars with
// its own geometry, as it did before.
namespace PhoenixSky
{
    internal class StarShaderPool
    {
        const int Most = 6;                    // faces on screen at once: a close pair is two

        static Shader shader, glow;            // kept across scene changes: a bundle cannot be opened twice
        static bool looked;

        class Square
        {
            public GameObject Obj;
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public Material Light, Face;       // it is painted in two turns, with the gas behind it in between
            public Material Early;             // and its light in two goes, now and then (StarImpostor.Goes)
            public Material[] Alone, Both, Three, Now;
            public readonly StarUniforms Numbers = new StarUniforms();
            public Vec3d Centre;
        }

        readonly Square[] squares = new Square[Most];
        readonly Vector3[] corners = new Vector3[8];        // of the square its light needs, and then of the smaller one for its face
        readonly Vector2[] looks = new Vector2[8];
        readonly Vector4[] spots = new Vector4[StarUniforms.MostSpots];
        readonly double[] away = new double[Most], radius = new double[Most];
        readonly bool[] faced = new bool[Most];             // it has a face, and not its light alone
        readonly int[] place = new int[Most];
        readonly LightGoes[] goes = new LightGoes[Most];
        readonly Transform parent;
        int used;
        Vec3d plain;
        double plainRadius;                                 // 0 while there is none

        // where this frame's stars are, for the gas about them; known after End
        public readonly StarOrder Order = new StarOrder();

        public StarShaderPool(Transform parent) { this.parent = parent; }

        public bool Ready { get { return shader != null; } }

        // the one for ground that glows (WorldGlow), from the same bundle; null where it cannot run
        public static Shader Glow { get { return glow; } }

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
                foreach (Shader s in found)
                {
                    if (s == null || !s.isSupported) continue;
                    if (s.name == "PhoenixA/Star") shader = s;
                    else if (s.name == "PhoenixA/Glow") glow = s;
                }
                if (shader == null) Debug.LogWarning("[PhoenixSky] the star shader cannot run here: stars drawn without it");
                else Debug.Log("[PhoenixSky] star shader " + shader.name + " from " + name);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] star shader not loaded: " + e.Message);
            }
        }

        public void Begin()
        {
            used = 0;
            plainRadius = 0;
        }

        // A star that is drawn without the shader, and has gas about it that hides what it is painted over (SkyStream): what of all gas is
        // behind that star goes before its face, and hides nothing of its rays.
        public void Plain(Vec3d centre, double starRadius)
        {
            plain = centre;
            plainRadius = starRadius;
        }

        static Vector4 V4(float[] a) { return new Vector4(a[0], a[1], a[2], a[3]); }

        // False if there is no square to spare (or no shader): the caller then draws the star its other way.
        public bool Draw(StarUniforms u, double proxyRadius, Vector3 cameraPosition, int unityLayer)
        {
            if (shader == null || used >= Most) return false;
            Square q = squares[used] ?? (squares[used] = Make(used));
            away[used] = u.Depth;
            radius[used] = u.Depth / (u.Shape[0] - 1.02);
            faced[used] = u.Face[3] > 0;
            q.Centre = u.Toward * (u.Shape[0] * radius[used]);
            double face = StarImpostor.FaceTan(u);
            for (int i = 0; i < 8; i++)
            {
                // all four corners of one are equally far off, so pulling them inside the far plane leaves it flat
                double tan = i < 4 ? u.Tan : face;
                Vec3d p = SkyMath.ToProxy(StarImpostor.Corner(u, i % 4, tan), proxyRadius);
                corners[i] = new Vector3((float)p.x, (float)p.y, (float)p.z);
                looks[i] = new Vector2((float)((i % 2 == 0 ? -1 : 1) * tan), (float)((i % 4 < 2 ? -1 : 1) * tan));
            }
            q.Mesh.vertices = corners;
            q.Mesh.uv = looks;
            q.Mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (float)(proxyRadius * 4));

            Give(q.Light, u);
            if (faced[used])
            {
                Give(q.Face, u);
                q.Face.SetFloat("_Behind", (float)StarImpostor.Behind(u, proxyRadius));
            }
            u.CopyTo(q.Numbers);

            q.Obj.layer = unityLayer;
            q.Obj.transform.position = cameraPosition;
            q.Renderer.enabled = true;
            used++;
            return true;
        }

        void Give(Material m, StarUniforms u)
        {
            for (int i = 0; i < spots.Length; i++) spots[i] = V4(u.Spot[i]);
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
            m.SetVector("_Grain", V4(u.Grain));
            m.SetVector("_Marks", V4(u.Marks));
            m.SetVector("_Veil", V4(u.Veil));
            m.SetVector("_Spun", V4(u.Spun));
            m.SetVector("_Pull", V4(u.Pull));
            m.SetFloat("_Shear", u.Shear);
            m.SetVectorArray("_Spot", spots);
            m.SetFloat("_SpotCount", u.SpotCount);
        }

        Square Make(int i)
        {
            Square q = new Square();
            q.Obj = new GameObject("PhoenixSky star " + i);
            q.Obj.transform.parent = parent;
            q.Mesh = new Mesh();
            q.Mesh.MarkDynamic();
            q.Mesh.vertices = new Vector3[8];                 // the corners move every frame; how they join never does
            q.Mesh.subMeshCount = 3;                          // a square for each turn, and its light's again for a first go of it
            q.Mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            q.Mesh.SetTriangles(new[] { 4, 6, 5, 5, 6, 7 }, 1);
            q.Mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 2);
            q.Obj.AddComponent<MeshFilter>().sharedMesh = q.Mesh;
            q.Renderer = q.Obj.AddComponent<MeshRenderer>();
            q.Light = Lit();
            q.Early = Lit();
            q.Face = new Material(shader);
            q.Face.SetFloat("_Part", 2);
            q.Alone = new[] { q.Light };
            q.Both = new[] { q.Light, q.Face };
            q.Three = new[] { q.Light, q.Face, q.Early };
            q.Renderer.sharedMaterials = q.Now = q.Alone;
            q.Renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            q.Renderer.receiveShadows = false;
            q.Renderer.enabled = false;
            return q;
        }

        static Material Lit()
        {
            Material m = new Material(shader);
            m.SetFloat("_Part", 1);
            m.SetFloat("_Behind", 0);
            return m;
        }

        static void PaintAt(Material m, int queue)
        {
            if (m.renderQueue != queue) m.renderQueue = queue;
        }

        // put this frame's stars one behind the other, and switch off whatever it did not use
        public void End()
        {
            StarImpostor.Order(away, used, StarOrder.Places, place);
            StarImpostor.Goes(away, radius, faced, used, place, goes);
            Order.Clear();
            if (plainRadius > 0) Order.Add(plain, plainRadius, 0);
            for (int i = 0; i < used; i++)
            {
                Square q = squares[i];
                bool two = goes[i].First != 0;
                PaintAt(q.Light, goes[i].Last);
                PaintAt(q.Face, StarOrder.Face(place[i]));
                q.Light.SetVector("_Other", new Vector4(1 - goes[i].Later, 0, 0, 0));
                if (two)
                {
                    Give(q.Early, q.Numbers);
                    PaintAt(q.Early, goes[i].First);
                    q.Early.SetVector("_Other", new Vector4(goes[i].Later, goes[i].Later, 0, 0));
                }
                Material[] turns = two ? q.Three : faced[i] ? q.Both : q.Alone;
                if (q.Now != turns) q.Renderer.sharedMaterials = q.Now = turns;
                if (faced[i]) Order.Add(q.Centre, radius[i], place[i]);
            }
            for (int i = used; i < Most; i++)
                if (squares[i] != null) squares[i].Renderer.enabled = false;
        }

        // what of this frame's stars is drawn at this render queue once more, into a picture that another camera takes
        public void AddTo(CommandBuffer buffer, int turn)
        {
            for (int i = 0; i < used; i++)
            {
                Square q = squares[i];
                Matrix4x4 there = Matrix4x4.Translate(q.Obj.transform.position);
                if (goes[i].First == turn) buffer.DrawMesh(q.Mesh, there, q.Early, 2, 0);
                if (goes[i].Last == turn) buffer.DrawMesh(q.Mesh, there, q.Light, 0, 0);
                if (faced[i] && StarOrder.Face(place[i]) == turn) buffer.DrawMesh(q.Mesh, there, q.Face, 1, 0);
            }
        }

        public void Hide()
        {
            Begin();
            End();
        }
    }
}
