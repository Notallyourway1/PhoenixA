using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhoenixSky
{
    // One mesh in scaled space, rebuilt for the camera that is about to draw it.
    // Vertices are camera-relative: each keeps its true direction and is pulled inside the far plane.
    // Gas is drawn in parts: what is behind a star goes before that star's face (StarOrder).
    internal class SkyLayer : ISkyMesh
    {
        readonly GameObject obj;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly int queue;
        readonly bool gas;
        readonly Shader behind;       // paints what of gas is behind a star, if that is not its own shader
        readonly List<Vec3d> away = new List<Vec3d>();                              // of gas: where each vertex truly is, in metres
        readonly Material[] materials = new Material[StarOrder.Places + 1];         // for each part; the last is the layer's own
        readonly Material[][] sets = new Material[1 << (StarOrder.Places + 1)][];   // and for each choice of parts, so that none is made anew each frame
        readonly int[] shown = new int[StarOrder.Places + 1];                       // the parts there are now, in the order of the mesh's
        int parts = 1, chosen = 1 << StarOrder.Places;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        double radius;
        bool onTop;                   // drawn by FrontPass after other effects, not by its own renderer
        bool built;
        Vector3 at;
        Quaternion turn = Quaternion.identity;

        public SkyLayer(Transform parent, string name, Shader shader, Texture2D texture, int queue, bool onTop = false, bool gas = false, Shader behind = null)
        {
            this.onTop = onTop;
            this.queue = queue;
            this.gas = gas;
            this.behind = behind;
            obj = new GameObject("PhoenixSky " + name);
            obj.transform.parent = parent;
            mesh = new Mesh();
            mesh.indexFormat = IndexFormat.UInt32;      // several stars' worth can share one layer
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = obj.AddComponent<MeshRenderer>();
            Material m = Painting(shader, texture, queue);
            renderer.sharedMaterial = m;
            materials[StarOrder.Places] = m;
            shown[0] = StarOrder.Places;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        static Material Painting(Shader shader, Texture picture, int queue)
        {
            Material m = new Material(shader);
            m.mainTexture = picture;
            // legacy particle shaders double this tint, so 0.5 means "as authored"
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.DisableKeyword("SOFTPARTICLES_ON");
            m.renderQueue = queue;
            return m;
        }

        public int Queue { get { return queue; } }
        public bool OnTop { set { onTop = value; } }     // before End

        // for a layer whose picture is only read once it is wanted
        public bool HasPicture { get { return materials[StarOrder.Places].mainTexture != null; } }
        public void Paint(Texture2D picture) { materials[StarOrder.Places].mainTexture = picture; }

        public void Begin(double proxyRadius)
        {
            radius = proxyRadius;
            built = false;
            vertices.Clear();
            away.Clear();
            colours.Clear();
            uvs.Clear();
            triangles.Clear();
        }

        public int Add(Vec3d fromCameraMetres, float u, float v, Color colour)
        {
            return ((ISkyMesh)this).Add(fromCameraMetres, u, v, new Rgba(colour.r, colour.g, colour.b, colour.a));
        }

        // Every point the pack draws goes through here, ten thousand of them for a star near by: so all is written out, and handed on once.
        int ISkyMesh.Add(Vec3d fromCameraMetres, float u, float v, Rgba colour)
        {
            double scale = SkyMath.ProxyScale(fromCameraMetres.x, fromCameraMetres.y, fromCameraMetres.z, radius);
            int index = vertices.Count;
            vertices.Add(scale > 0 ? new Vector3((float)(fromCameraMetres.x * scale), (float)(fromCameraMetres.y * scale), (float)(fromCameraMetres.z * scale)) : new Vector3());
            if (gas) away.Add(fromCameraMetres);
            uvs.Add(new Vector2(u, v));
            colours.Add(new Color(colour.r, colour.g, colour.b, colour.a));
            return index;
        }

        public void Triangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        // a-b is one end, c-d the other, with a and c on the same side
        public void Quad(int a, int b, int c, int d)
        {
            List<int> t = triangles;
            t.Add(a);
            t.Add(c);
            t.Add(b);
            t.Add(b);
            t.Add(c);
            t.Add(d);
        }

        public void Billboard(Vec3d centre, Vec3d halfU, Vec3d halfV, Color colour)
        {
            int a = Add(centre - halfU - halfV, 0f, 0f, colour);
            int b = Add(centre + halfU - halfV, 1f, 0f, colour);
            int c = Add(centre - halfU + halfV, 0f, 1f, colour);
            int d = Add(centre + halfU + halfV, 1f, 1f, colour);
            Quad(a, b, c, d);
        }

        // order: where this frame's stars are; only gas is sorted by it
        public void End(Vector3 cameraPosition, int unityLayer, StarOrder order = null)
        {
            if (triangles.Count == 0)
            {
                renderer.enabled = false;
                return;
            }
            bool sorted = gas && order != null;
            if (sorted)
            {
                order.Sort(away, triangles);
                for (int i = 0; i < order.CopyOf.Count; i++)
                {
                    int of = order.CopyOf[i];
                    Color c = colours[of];
                    c.a *= order.CopyShare[i];
                    vertices.Add(vertices[of]);
                    uvs.Add(uvs[of]);
                    colours.Add(c);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            if (sorted)
            {
                int choice = 0;
                parts = 0;
                for (int p = 0; p <= StarOrder.Places; p++)
                    if (order.Parts[p].Count > 0)
                    {
                        choice |= 1 << p;
                        shown[parts++] = p;
                    }
                mesh.subMeshCount = parts;
                for (int i = 0; i < parts; i++) mesh.SetTriangles(order.Parts[shown[i]], i, false);
                Choose(choice);
            }
            else mesh.SetTriangles(triangles, 0, false);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (float)(radius * 4));
            built = true;
            Show(cameraPosition, Quaternion.identity, unityLayer);
        }

        // the materials of these parts: the same but for when they are drawn, and with what if there is another shader for behind the stars
        void Choose(int choice)
        {
            if (choice == chosen) return;
            chosen = choice;
            if (sets[choice] == null)
            {
                sets[choice] = new Material[parts];
                for (int i = 0; i < parts; i++)
                {
                    int p = shown[i];
                    Material own = materials[StarOrder.Places];
                    if (materials[p] == null) materials[p] = Painting(behind != null ? behind : own.shader, own.mainTexture, StarOrder.Behind(p));
                    sets[choice][i] = materials[p];
                }
            }
            renderer.sharedMaterials = sets[choice];
        }

        public bool Built { get { return built; } }

        // Puts up what was built last, again: for geometry that only needs turning, not rebuilding.
        public void Show(Vector3 cameraPosition, Quaternion rotation, int unityLayer)
        {
            if (!built) { renderer.enabled = false; return; }
            obj.layer = unityLayer;
            obj.transform.position = cameraPosition;
            obj.transform.rotation = rotation;
            at = cameraPosition;
            turn = rotation;
            renderer.enabled = !onTop;
        }

        public void AddTo(CommandBuffer buffer) { AddTo(buffer, null); }

        // material: another than its own, or none
        public void AddTo(CommandBuffer buffer, Material material)
        {
            if (!built) return;
            for (int i = 0; i < parts; i++)
                buffer.DrawMesh(mesh, Matrix4x4.TRS(at, turn, Vector3.one), material ?? materials[shown[i]], i, 0);
        }

        // only what of it is drawn at this render queue
        public void AddTo(CommandBuffer buffer, int turnOf)
        {
            if (!built) return;
            for (int i = 0; i < parts; i++)
                if (materials[shown[i]].renderQueue == turnOf)
                    buffer.DrawMesh(mesh, Matrix4x4.TRS(at, turn, Vector3.one), materials[shown[i]], i, 0);
        }

        public void Hide()
        {
            built = false;
            renderer.enabled = false;
        }
    }

    // Draws layers late: after everything transparent, which is when StellarEffects paints its black hole over the
    // picture. A jet that is in front of the disk would otherwise be buried under it.
    internal class FrontPass
    {
        const CameraEvent When = CameraEvent.BeforeImageEffects;
        readonly CommandBuffer buffer = new CommandBuffer();
        readonly List<Camera> attached = new List<Camera>();

        public FrontPass(string what = "PhoenixSky jets in front of the disk") { buffer.name = what; }

        // call from onPreCull, once the layers have been built for this camera
        public void Draw(Camera cam, SkyLayer[] layers)
        {
            buffer.Clear();
            buffer.SetViewProjectionMatrices(cam.worldToCameraMatrix, cam.projectionMatrix);   // theirs may have changed them
            foreach (SkyLayer l in layers) l.AddTo(buffer);
            if (!attached.Contains(cam))
            {
                attached.RemoveAll(c => c == null);
                cam.AddCommandBuffer(When, buffer);
                attached.Add(cam);
            }
        }

        public void Clear() { buffer.Clear(); }

        public void Detach()
        {
            foreach (Camera c in attached) if (c != null) c.RemoveCommandBuffer(When, buffer);
            attached.Clear();
        }
    }
}
