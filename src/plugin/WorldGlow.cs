using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhoenixSky
{
    // Lava that glows by night. Neither the game nor Kopernicus has light that comes from the ground itself (KopernicusExpansion's
    // EmissiveOverlay paints the whole ball white here), so the night side of a molten world was as black as any other.
    //
    // A world is drawn twice by the game: far away as a ball in scaled space, near by as ground, in tiles, and for a stretch on the way
    // down as both, the one fading into the other. So is the light: over the ball it is a second ball of the same shape, over the ground
    // each tile that shows is drawn once more. The shader (unity/Assets/Shaders/PhoenixGlow.shader) only adds light. Configs/Glow.cfg says
    // which worlds glow, and with what map; a map is read when its world is first seen near enough, and let go when it is left.
    static class WorldGlow
    {
        class World
        {
            public string Name, Map;
            public float Strength;
            public CelestialBody Body;
            public bool Lost;                   // no such world, or no map: said once, then left alone
            public Texture2D Heat;
            public GameObject Ball;
            public MeshRenderer BallLight;
            public Renderer BallOwn;            // the game's own
            public ScaledSpaceFader Fader;
            public PQSMod_CelestialBodyTransform GroundFades;
            public Material Far, Near;
        }

        const string Folder = "GameData/";
        const float ByDay = 0.45f, ByDayNear = 0.2f;    // how much of the light is left to see in full sunlight: on the ball, and on the ground
        const float Lift = 0.12f;               // metres: Parallax raises its ground by up to that much
        const int GroundLayer = 15;

        static readonly List<World> worlds = new List<World>();
        static readonly Stack<PQ> tiles = new Stack<PQ>();
        static readonly Plane[] view = new Plane[6];
        static Texture2D seams;
        static Shader shader;
        static bool ready;

        public static void Hook()
        {
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_GLOW"))
            {
                if (!n.HasValue("body") || !n.HasValue("map")) continue;
                float strength = (float)SkyMath.Setting(n.HasValue("strength") ? n.GetValue("strength") : null, 1, false);
                if (strength > 0) worlds.Add(new World { Name = n.GetValue("body").Trim(), Map = n.GetValue("map").Trim(), Strength = strength });
            }
            if (worlds.Count == 0) return;
            StarShaderPool.Load();
            shader = StarShaderPool.Glow;
            if (shader == null) { Debug.Log("[PhoenixSky] no glow shader here: lava stays dark by night"); return; }
            ready = true;
            Camera.onPreCull += BeforeCamera;
            Debug.Log("[PhoenixSky] ground that glows: " + worlds.Count + " worlds");
        }

        // while no camera draws: the balls
        public static void EachFrame()
        {
            if (!ready) return;
            bool sky = HighLogic.LoadedSceneIsFlight || HighLogic.LoadedScene == GameScenes.TRACKSTATION || HighLogic.LoadedScene == GameScenes.SPACECENTER;
            Camera eye = sky && ScaledCamera.Instance != null ? ScaledCamera.Instance.cam : null;
            foreach (World w in worlds)
            {
                if (w.Lost) continue;
                try
                {
                    if (eye == null || FlightGlobals.Bodies == null || !Found(w)) { if (w.BallLight != null) w.BallLight.enabled = false; continue; }
                    Transform ball = w.Body.scaledBody.transform;
                    double away = (ball.position - eye.transform.position).magnitude * (double)ScaledSpace.ScaleFactor / w.Body.Radius;
                    // the map goes when its world is a dot, and comes back well before it is more
                    if (w.Heat == null && away < 400) Read(w);
                    else if (w.Heat != null && away > 900) Drop(w);
                    float share = w.Heat == null ? 0 : BallShare(w);
                    bool shows = share > 0 && w.BallOwn != null && w.BallOwn.enabled;
                    if (w.BallLight == null) { if (shows) Make(w); else continue; }
                    if (w.BallLight.enabled != shows) w.BallLight.enabled = shows;
                    if (!shows) continue;
                    w.Far.SetVector("_Glow", new Vector4(w.Strength * share, ByDay, 0, 0));
                    w.Far.SetVector("_Middle", ball.position);
                    w.Far.SetVector("_Sun", Sunward(w.Body));
                }
                catch (Exception e)
                {
                    Lose(w, e.Message);
                }
            }
        }

        static bool Found(World w)
        {
            if (w.Body != null && w.Body.scaledBody != null && w.BallOwn != null) return true;
            w.Body = FlightGlobals.Bodies.Find(b => b != null && b.bodyName == w.Name);
            if (w.Body == null) { if (FlightGlobals.Bodies.Count > 0) Lose(w, "no such world"); return false; }
            if (w.Body.scaledBody == null) return false;
            w.BallOwn = w.Body.scaledBody.GetComponent<Renderer>();
            w.Fader = w.Body.scaledBody.GetComponent<ScaledSpaceFader>();
            w.GroundFades = w.Body.pqsController == null ? null : w.Body.pqsController.GetComponentInChildren<PQSMod_CelestialBodyTransform>(true);
            return true;
        }

        static void Lose(World w, string why)
        {
            w.Lost = true;
            if (w.BallLight != null) w.BallLight.enabled = false;
            Debug.LogWarning("[PhoenixSky] " + w.Name + " will not glow: " + why);
        }

        // How much of its light the ball has: all of it, until the game fades the ball away on the last stretch down. Higher up the ground lies
        // over the ball, see-through at first and then solid, and covers as much of the ball's light as it brings of its own (Ground).
        static float BallShare(World w)
        {
            if (w.Body != FlightGlobals.currentMainBody || !HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled || w.Fader == null) return 1;
            PQS ground = w.Body.pqsController;
            if (ground == null || !ground.isActive) return 1;
            return SkyMath.GlowShare(ground.visibleAltitude, w.Fader.fadeStart, w.Fader.fadeEnd);
        }

        static Vector4 Sunward(CelestialBody world)
        {
            Sun star = Worlds.StarOf(world);
            if (star == null || star.sun == null || star.sun == world) return Vector4.zero;
            Vector3d way = (star.sun.position - world.position).normalized;
            return new Vector4((float)way.x, (float)way.y, (float)way.z, 0);
        }

        static void Read(World w)
        {
            string path = KSPUtil.ApplicationRootPath + Folder + w.Map;
            if (!File.Exists(path)) { Lose(w, "no " + w.Map); return; }
            w.Heat = Picture(path, "PhoenixSky heat of " + w.Name);
            if (w.Far != null) w.Far.mainTexture = w.Heat;
            if (w.Near != null) w.Near.mainTexture = w.Heat;
            if (seams == null) seams = Picture(Path.Combine(Path.GetDirectoryName(path), "Seams.dds"), "PhoenixSky seams");
        }

        static void Drop(World w)
        {
            UnityEngine.Object.Destroy(w.Heat);
            w.Heat = null;
        }

        // the two kinds of DDS the pack writes for this, with all their smaller copies
        static Texture2D Picture(string path, string name)
        {
            byte[] file = File.ReadAllBytes(path);
            int width, height, copies;
            string kind;
            if (!SkyMath.ReadDds(file, out width, out height, out copies, out kind)) throw new Exception("cannot read " + Path.GetFileName(path));
            Texture2D t = new Texture2D(width, height, kind == "DXT1" ? TextureFormat.DXT1 : TextureFormat.BC4, copies > 1);
            byte[] picture = new byte[file.Length - 128];
            Buffer.BlockCopy(file, 128, picture, 0, picture.Length);
            t.LoadRawTextureData(picture);
            t.name = name;
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = kind == "DXT1" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;      // a map ends at the poles, a tile goes on
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.Apply(false, true);
            return t;
        }

        // a second ball over the game's, a child of it: it turns, moves and goes with it
        static void Make(World w)
        {
            GameObject own = w.Body.scaledBody;
            MeshFilter shape = own.GetComponent<MeshFilter>();
            if (shape == null || shape.sharedMesh == null) throw new Exception("its ball has no shape");
            w.Ball = new GameObject("PhoenixSky glow");
            w.Ball.layer = own.layer;
            w.Ball.transform.SetParent(own.transform, false);
            w.Ball.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
            w.BallLight = w.Ball.AddComponent<MeshRenderer>();
            w.BallLight.shadowCastingMode = ShadowCastingMode.Off;
            w.BallLight.receiveShadows = false;
            w.Far = new Material(shader) { mainTexture = w.Heat };
            w.Far.SetVector("_Tiles", new Vector4(1, 1, 1, 1));
            w.BallLight.sharedMaterial = w.Far;
        }

        // The ground: each of its tiles that shows is drawn once more, for the cameras that see it.
        static void BeforeCamera(Camera cam)
        {
            if (!HighLogic.LoadedSceneIsFlight || cam == null || MapView.MapIsEnabled || (cam.cullingMask & (1 << GroundLayer)) == 0) return;
            FlightCamera flight = FlightCamera.fetch;
            if (flight == null || flight.cameras == null || Array.IndexOf(flight.cameras, cam) < 0) return;
            CelestialBody here = FlightGlobals.currentMainBody;
            if (here == null) return;
            foreach (World w in worlds)
            {
                if (w.Body != here || w.Lost || w.Heat == null) continue;
                try { Ground(w, cam); }
                catch (Exception e) { Lose(w, e.Message); }
                return;
            }
        }

        static void Ground(World w, Camera cam)
        {
            PQS ground = w.Body.pqsController;
            if (ground == null || !ground.isActive || ground.quads == null) return;
            var fades = w.GroundFades == null ? null : w.GroundFades.planetFade;
            float share = fades == null ? 1 : 1 - SkyMath.GlowShare(ground.visibleAltitude, fades.fadeStart, fades.fadeEnd);
            if (share <= 0) return;
            if (w.Near == null) w.Near = new Material(shader) { mainTexture = w.Heat };
            Transform turn = ground.transform;
            Vector3d middle = w.Body.position, eye = cam.transform.position;
            Quaternion back = Quaternion.Inverse(turn.rotation);
            Vector3d stands = (QuaternionD)back * (eye - middle);
            const double Small = 45, Middle = 630, Great = 5040;     // metres; each tiling fits into the next a whole number of times
            w.Near.SetTexture("_Seams", seams);
            w.Near.SetVector("_Glow", new Vector4(w.Strength * share, ByDayNear, 1, Lift));
            w.Near.SetVector("_Middle", new Vector4((float)middle.x, (float)middle.y, (float)middle.z, 0));
            w.Near.SetVector("_Sun", Sunward(w.Body));
            w.Near.SetMatrix("_Turn", Matrix4x4.Rotate(back));
            w.Near.SetVector("_Here", new Vector4((float)SkyMath.Rest(stands.x, Great), (float)SkyMath.Rest(stands.y, Great), (float)SkyMath.Rest(stands.z, Great), 0));
            w.Near.SetVector("_Tiles", new Vector4((float)Great, (float)Middle, (float)Small, SeamMean));

            // of the tiles above the horizon about a third is before the camera; the others need not be handed to Unity at all
            GeometryUtility.CalculateFrustumPlanes(cam, view);
            tiles.Clear();
            foreach (PQ q in ground.quads) if (q != null) tiles.Push(q);
            while (tiles.Count > 0)
            {
                PQ q = tiles.Pop();
                if (q.isSubdivided && q.subNodes != null)
                {
                    foreach (PQ part in q.subNodes) if (part != null) tiles.Push(part);
                    continue;
                }
                if (!q.isVisible || q.isForcedInvisible || q.mesh == null || q.meshRenderer == null || !GeometryUtility.TestPlanesAABB(view, q.meshRenderer.bounds)) continue;
                Graphics.DrawMesh(q.mesh, q.transform.localToWorldMatrix, w.Near, GroundLayer, cam, 0, null, false, false);
            }
        }

        // how bright the picture of the tears in the skin is on average (src/texgen/Glows.cs makes it; a test compares the two)
        const float SeamMean = 0.47f;
    }
}
