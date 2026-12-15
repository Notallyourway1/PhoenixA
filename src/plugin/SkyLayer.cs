using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhoenixSky
{
    // One mesh in scaled space, rebuilt for the camera that is about to draw it.
    // Vertices are camera-relative: each keeps its true direction and is pulled inside the far plane.
    internal class SkyLayer : ISkyMesh
    {
        readonly GameObject obj;
        readonly Mesh mesh;
        readonly MeshRenderer renderer;
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Color> colours = new List<Color>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<int> triangles = new List<int>();
        double radius;
        readonly bool onTop;          // drawn by FrontPass after other effects, not by its own renderer
        bool built;
        Vector3 at;

        public SkyLayer(Transform parent, string name, Shader shader, Texture2D texture, int queue, bool onTop = false)
        {
            this.onTop = onTop;
            obj = new GameObject("PhoenixSky " + name);
            obj.transform.parent = parent;
            mesh = new Mesh();
            mesh.indexFormat = IndexFormat.UInt32;      // several stars' worth can share one layer
            mesh.MarkDynamic();
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = obj.AddComponent<MeshRenderer>();
            Material m = new Material(shader);
            m.mainTexture = texture;
            // legacy particle shaders double this tint, so 0.5 means "as authored"
            if (m.HasProperty("_TintColor")) m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.DisableKeyword("SOFTPARTICLES_ON");
            m.renderQueue = queue;
            renderer.sharedMaterial = m;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        // for a layer whose picture is only read once it is wanted
        public bool HasPicture { get { return renderer.sharedMaterial.mainTexture != null; } }
        public void Paint(Texture2D picture) { renderer.sharedMaterial.mainTexture = picture; }

        public void Begin(double proxyRadius)
        {
            radius = proxyRadius;
            built = false;
            vertices.Clear();
            colours.Clear();
            uvs.Clear();
            triangles.Clear();
        }

        public int Add(Vec3d fromCameraMetres, float u, float v, Color colour)
        {
            Vec3d p = SkyMath.ToProxy(fromCameraMetres, radius);
            if (p.IsBad) p = new Vec3d();
            vertices.Add(new Vector3((float)p.x, (float)p.y, (float)p.z));
            uvs.Add(new Vector2(u, v));
            colours.Add(colour);
            return vertices.Count - 1;
        }

        int ISkyMesh.Add(Vec3d fromCameraMetres, float u, float v, Rgba colour)
        {
            return Add(fromCameraMetres, u, v, new Color(colour.r, colour.g, colour.b, colour.a));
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
            Triangle(a, c, b);
            Triangle(b, c, d);
        }

        public void Billboard(Vec3d centre, Vec3d halfU, Vec3d halfV, Color colour)
        {
            int a = Add(centre - halfU - halfV, 0f, 0f, colour);
            int b = Add(centre + halfU - halfV, 1f, 0f, colour);
            int c = Add(centre - halfU + halfV, 0f, 1f, colour);
            int d = Add(centre + halfU + halfV, 1f, 1f, colour);
            Quad(a, b, c, d);
        }

        public void End(Vector3 cameraPosition, int unityLayer)
        {
            if (triangles.Count == 0)
            {
                renderer.enabled = false;
                return;
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * (float)(radius * 4));
            built = true;
            Show(cameraPosition, Quaternion.identity, unityLayer);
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
            renderer.enabled = !onTop;
        }

        public void AddTo(CommandBuffer buffer)
        {
            if (built) buffer.DrawMesh(mesh, Matrix4x4.TRS(at, Quaternion.identity, Vector3.one), renderer.sharedMaterial, 0, 0);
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

        public FrontPass() { buffer.name = "PhoenixSky jets in front of the disk"; }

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
