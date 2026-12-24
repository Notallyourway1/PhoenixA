using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CameraFXModules;
using UnityEngine;

// Puts on screen what a planet that is being torn apart loses: chunks of crust, rocks, glowing gas and dust (shapes and places from
// SkyShatter.cs), and the glow of its own lava. All of it in scaled space, so it hangs in the sky over the ground too.
namespace PhoenixSky
{
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class ShatteredWorldLoader : MonoBehaviour
    {
        void Start()
        {
            foreach (ConfigNode n in GameDatabase.Instance.GetConfigNodes("PHOENIX_SHATTER"))
            {
                if (!n.HasValue("body")) continue;
                GameObject o = new GameObject("PhoenixSky shattered world " + n.GetValue("body"));
                DontDestroyOnLoad(o);
                o.AddComponent<ShatteredWorld>().Load(n);
            }
        }
    }

    public class ShatteredWorld : MonoBehaviour
    {
        const double ShowsWithin = 900, SolidWithin = 230;      // in the planet's radii, and for the gas and the pieces
        const float Lift = 1.0025f;                              // what is laid over a surface stands this much off it

        // glowing ground seen from space: the body's own shape again, a hair larger, with only its light on it
        class GlowShell
        {
            public string Body, Picture;
            public CelestialBody Found;
            public MeshRenderer Over;
            public Renderer Under;
            public Material Paint;
            public float NextSearch;
            public bool Missing;
        }

        class Solid
        {
            public Transform At;
            public MeshRenderer Rock, Light, Glow;
            public Material RockPaint, LightPaint, GlowPaint;
        }

        string bodyName, models, art, shapeFile;
        double ground = 200000, ballRadius;
        float gasLight = 1f;
        readonly List<GlowShell> shells = new List<GlowShell>();
        CelestialBody body;
        float nextSearch;
        readonly ShatterClock clock = new ShatterClock();
        readonly ErrorStreak errors = new ErrorStreak(30);
        bool ready, made, failedToMake;
        SkyLayer fire, strands, dust;
        SkyLayer[] gas;
        FrontPass afterTheDisk;                 // StellarEffects paints the hole's disk over all gas there is: this one's comes after it
        Solid[] islands, rocks;
        ShatterPiece[] places;
        Mesh[] shapes, heated;
        Texture2D colour, normal, veins;
        MaterialPropertyBlock tint;
        int tintId, opacityId;
        bool solidShown, gasShown;
        double shadeFull, shadeNone, shadeLeast = 1, shakes, shaken;
        CameraFX shaking;
        readonly Shake shake = new Shake();
        static readonly List<ShatteredWorld> all = new List<ShatteredWorld>();

        internal void Load(ConfigNode n)
        {
            bodyName = n.GetValue("body").Trim();
            ground = Read(n, "groundRadius", 200000);
            ballRadius = Read(n, "shadowRadius", 0);
            gasLight = (float)Read(n, "gasBrightness", 1);
            models = n.HasValue("models") ? n.GetValue("models").Trim() : "";
            art = n.HasValue("textures") ? n.GetValue("textures").Trim() : "";
            shapeFile = n.HasValue("shape") ? n.GetValue("shape").Trim() : "";
            shadeFull = Read(n, "shadeFull", 0);
            shadeNone = Read(n, "shadeNone", 0);
            shadeLeast = Read(n, "shadeLeast", 1);
            shakes = Math.Max(0, Math.Min(3, Read(n, "tremors", 1)));
            all.Add(this);
            foreach (ConfigNode g in n.GetNodes("GLOW"))
                if (g.HasValue("body") && g.HasValue("texture")) shells.Add(new GlowShell { Body = g.GetValue("body").Trim(), Picture = g.GetValue("texture").Trim() });
            tintId = Shader.PropertyToID("_TintColor");
            opacityId = Shader.PropertyToID("_Opacity");
            tint = new MaterialPropertyBlock();
            ready = true;
            Camera.onPreCull += BeforeCamera;
        }

        static double Read(ConfigNode n, string key, double fallback)
        {
            return SkyMath.Setting(n.HasValue(key) ? n.GetValue(key) : null, fallback, false);
        }

        void OnDestroy()
        {
            Camera.onPreCull -= BeforeCamera;
            if (afterTheDisk != null) afterTheDisk.Detach();
            all.Remove(this);
            StopShaking();
        }

        // How much of its star's light and heat reaches a craft: all of it, but for one inside the cloud of such a world.
        internal static double Shade(Vessel craft)
        {
            double share = 1;
            for (int i = 0; i < all.Count; i++)
            {
                ShatteredWorld w = all[i];
                CelestialBody there = craft.mainBody;
                if (w.shadeLeast >= 1 || there == null || (there.bodyName != w.bodyName && (there.referenceBody == null || there.referenceBody.bodyName != w.bodyName))) continue;
                CelestialBody middle = there.bodyName == w.bodyName ? there : there.referenceBody;
                share = Math.Min(share, RubbleShade.Share((craft.GetWorldPos3D() - middle.position).magnitude, w.shadeFull, w.shadeNone, w.shadeLeast));
            }
            return share;
        }

        // the gas that has no renderers of its own at the moment, in the order it is drawn: for what the lenses are shown
        static readonly List<SkyLayer> lateGas = new List<SkyLayer>();
        internal static List<SkyLayer> LateGas()
        {
            lateGas.Clear();
            foreach (ShatteredWorld w in all) if (w.gasShown && SkyRenderer.DiskPaintedOver) lateGas.AddRange(w.gas);
            return lateGas;
        }

        // ---- the ground shakes ----
        // what the game's own camera shake (engines, explosions) calls: it brings the player's setting for it with it
        sealed class Shake : CameraFXModule
        {
            public double Seconds, Strength;

            public Shake() : base("PhoenixSky tremor", Views.FlightExternal | Views.FlightInternal, 1f, 1f) { }

            public override void OnFXAdded(CameraFXCollection host) { }
            public override void OnFXRemoved(CameraFXCollection host) { }

            float Way(int axis, double most, float setting) { return (float)(Tremors.Sway(Seconds, axis) * Strength * most) * setting; }

            public override Vector3 UpdateLocalPosition(Vector3 usual, Vector3 now, float setting, Views view)
            {
                if ((view & views) == 0 || Strength <= 0) return now;
                double most = Tremors.Metres * ((view & Views.FlightInternal) != 0 ? 0.3 : 1);
                return now + new Vector3(Way(0, most, setting), Way(1, most, setting), Way(2, most, setting));
            }

            public override Quaternion UpdateLocalRotation(Quaternion usual, Quaternion now, float setting, Views view)
            {
                if ((view & views) == 0 || Strength <= 0) return now;
                return now * Quaternion.Euler(Way(3, Tremors.Degrees, setting), Way(4, Tremors.Degrees, setting), Way(5, 0.6 * Tremors.Degrees, setting));
            }
        }

        // the whole of it on the world itself, half on the piece of it that goes round it
        double Shaking()
        {
            if (shakes <= 0 || !HighLogic.LoadedSceneIsFlight || !FlightGlobals.ready || CameraFX.Instance == null) return 0;
            Vessel craft = FlightGlobals.ActiveVessel;
            if (craft == null || craft.mainBody == null || !craft.LandedOrSplashed) return 0;
            if (TimeWarp.WarpMode == TimeWarp.Modes.HIGH && TimeWarp.CurrentRateIndex > 0) return 0;
            if (craft.mainBody.bodyName == bodyName) return shakes;
            foreach (GlowShell s in shells) if (s.Body == craft.mainBody.bodyName) return 0.5 * shakes;
            return 0;
        }

        void Tremble()
        {
            double much = Shaking();
            if (much <= 0) { StopShaking(); return; }
            if (shaking != CameraFX.Instance)
            {
                StopShaking();
                shaking = CameraFX.Instance;
                shaking.FX.AddFX(shake);
            }
            if (Time.timeScale > 0f) shaken += Math.Min(0.1, Time.unscaledDeltaTime);
            shake.Seconds = shaken;
            shake.Strength = much * Tremors.Strength(shaken);
        }

        void StopShaking()
        {
            shake.Strength = 0;
            if (shaking != null) shaking.FX.RemoveFX(shake);
            shaking = null;
        }

        static CelestialBody Find(string name)
        {
            return FlightGlobals.Bodies == null ? null : FlightGlobals.Bodies.Find(b => b.bodyName == name);
        }

        void Update()
        {
            if (!ready) return;
            Tremble();
            if (!SkyRenderer.SceneHasSky()) { HideAll(); return; }
            clock.Tick(Planetarium.fetch != null ? Planetarium.GetUniversalTime() : 0, Time.realtimeSinceStartup);
        }

        void HideAll()
        {
            HideGas();
            HideSolids();
            foreach (GlowShell s in shells) if (s.Over != null) s.Over.enabled = false;
        }

        void HideGas()
        {
            if (!gasShown) return;
            gasShown = false;
            fire.Hide();
            strands.Hide();
            dust.Hide();
            afterTheDisk.Clear();
        }

        void HideSolids()
        {
            if (!solidShown) return;
            solidShown = false;
            foreach (Solid s in islands) Show(s, false, false);
            foreach (Solid s in rocks) Show(s, false, false);
        }

        static void Show(Solid s, bool shows, bool glows)
        {
            if (s.Rock.enabled != shows) s.Rock.enabled = shows;
            if (s.Light != null && s.Light.enabled != shows) s.Light.enabled = shows;
            if (s.Glow != null && s.Glow.enabled != (shows && glows)) s.Glow.enabled = shows && glows;
        }

        void BeforeCamera(Camera cam)
        {
            if (!ready || cam == null || !SkyRenderer.SceneHasSky() || !SkyRenderer.IsScaledCamera(cam)) return;
            try
            {
                if (SkyRenderer.AllOff) HideAll();
                else Draw(cam);
                errors.Succeeded();
            }
            catch (Exception e)
            {
                bool carryOn = errors.Failed();
                if (errors.Run <= 3) Debug.LogError("[PhoenixSky] error while drawing the broken world " + bodyName + " (" + errors.Run + "): " + e);
                try { HideAll(); } catch (Exception) { }
                if (!carryOn)
                {
                    ready = false;
                    StopShaking();
                    Debug.LogError("[PhoenixSky] stopped drawing the pieces of " + bodyName);
                }
            }
        }

        static Vec3d V(Vector3d v) { return new Vec3d(v.x, v.y, v.z); }

        void Draw(Camera cam)
        {
            if (body == null)
            {
                if (Time.realtimeSinceStartup < nextSearch) return;
                nextSearch = Time.realtimeSinceStartup + 5f;
                body = Find(bodyName);
                if (body == null) return;
                CastItsWholeShadow();
                TakeFinerShape();
            }
            foreach (GlowShell s in shells) Glow(s, cam);
            if (body.scaledBody == null || body.orbit == null || body.referenceBody == null || body.referenceBody == body) { HideGas(); HideSolids(); return; }

            Vector3 eye = cam.transform.position, middle = body.scaledBody.transform.position;
            double unit = ScaledSpace.ScaleFactor;
            Vec3d planet = new Vec3d((middle.x - eye.x) * unit, (middle.y - eye.y) * unit, (middle.z - eye.z) * unit);
            double away = planet.Length / ground;
            if (!(away < ShowsWithin) || (!made && !Make())) { HideGas(); HideSolids(); return; }

            // toward what tears at it, along its way, and off the plane it moves in
            Vector3d toHole = (body.referenceBody.position - body.position).normalized;
            Vector3d ahead = body.orbit.getOrbitalVelocityAtUT(Planetarium.GetUniversalTime()).xzy;
            ahead = (ahead - toHole * Vector3d.Dot(ahead, toHole)).normalized;
            Vector3d off = Vector3d.Cross(toHole, ahead);
            if (!(off.sqrMagnitude > 0.5)) { HideGas(); HideSolids(); return; }

            int layer = body.scaledBody.layer;
            float strength = 0.6f * gasLight * (float)(1 - SkyShapes.Smooth(0.4 * ShowsWithin, ShowsWithin, away));
            if (strength > 0f)
            {
                double radius = SkyMath.ProxyRadius(cam.farClipPlane);
                bool late = SkyRenderer.DiskPaintedOver;
                foreach (SkyLayer l in gas) l.OnTop = late;
                fire.Begin(radius);
                strands.Begin(radius);
                dust.Begin(radius);
                SkyShatter.Gas(fire, strands, dust, planet, V(toHole), V(off), V(ahead), ground, clock.Seconds, strength);
                fire.End(eye, layer);
                strands.End(eye, layer);
                dust.End(eye, layer);
                if (late) afterTheDisk.Draw(cam, gas);
                gasShown = true;
            }
            else HideGas();

            if (away > SolidWithin) { HideSolids(); return; }
            solidShown = true;
            Quaternion frame = Quaternion.LookRotation((Vector3)ahead, (Vector3)off);     // x to the hole (or from it), y off the plane, z ahead
            float size = (float)(ground / unit), pixel = 2f * Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Max(1, cam.pixelHeight);
            for (int i = 0; i < islands.Length; i++)
            {
                ShatterPiece p = places[i];
                Vec3d at = SkyShatter.Where(p, clock.Seconds);
                Vector3 there = middle + ((Vector3)toHole * (float)at.x + (Vector3)off * (float)at.y + (Vector3)ahead * (float)at.z) * size;
                float big = (float)p.Size * size, far = (there - eye).magnitude;
                // it cannot be stood on: it fades like a mirage when a craft comes too near
                float solid = (float)SkyShapes.Smooth(1.25, 2.3, far / big);
                bool shows = solid > 0.004f && big > 0.4f * pixel * far;
                if (shows)
                {
                    Quaternion own = Quaternion.AngleAxis((float)((p.Turned + clock.Seconds * p.Pace) * 180 / Math.PI % 360), new Vector3((float)p.Axis.x, (float)p.Axis.y, (float)p.Axis.z));
                    Put(islands[i], there, frame * own, big, layer);
                    Fade(islands[i], solid, (float)p.Heat);
                }
                Show(islands[i], shows, true);
            }
            for (int i = 0; i < rocks.Length; i++)
            {
                ShatterRock r = SkyShatter.Rock(i);
                double share = SkyShatter.Share(r, clock.Seconds), grown, heat = SkyShatter.Glowing(r, share);
                Vec3d at;
                SkyShatter.Along(r, share, out at, out grown);
                Vector3 there = middle + ((Vector3)toHole * (float)at.x + (Vector3)off * (float)at.y + (Vector3)ahead * (float)at.z) * size;
                float far = (there - eye).magnitude, big = (float)(r.Size * grown * SkyShapes.Smooth(3, 9, far / (r.Size * size))) * size;
                bool shows = big > 0.35f * pixel * far;
                if (shows)
                {
                    Quaternion own = Quaternion.AngleAxis((float)((r.Turned + clock.Seconds * r.Pace) * 180 / Math.PI % 360), new Vector3((float)r.Axis.x, (float)r.Axis.y, (float)r.Axis.z));
                    Put(rocks[i], there, frame * own, big, layer);
                    if (heat > 0.01)
                    {
                        Rgba c = SkyShatter.Heat(0.15 + 0.75 * heat);
                        tint.SetColor(tintId, new Color(c.r * 0.5f, c.g * 0.5f, c.b * 0.5f, 0.5f * (float)heat));
                        rocks[i].Glow.SetPropertyBlock(tint);
                    }
                }
                Show(rocks[i], shows, heat > 0.01);
            }
        }

        static void Put(Solid s, Vector3 there, Quaternion turned, float size, int layer)
        {
            s.At.position = there;
            s.At.rotation = turned;
            s.At.localScale = new Vector3(size, size, size);
            if (s.At.gameObject.layer == layer) return;
            foreach (Transform t in s.At.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        void Fade(Solid s, float solid, float heat)
        {
            if (s.RockPaint.HasProperty(opacityId)) s.RockPaint.SetFloat(opacityId, solid);
            s.LightPaint.SetColor(tintId, Amber(solid));
            s.GlowPaint.SetColor(tintId, new Color(0.5f, 0.5f, 0.5f, 0.5f * solid * (0.35f + 0.65f * heat)));
        }

        // the disk all round lights what the hole does not
        static Color Amber(float share) { return new Color(0.105f, 0.053f, 0.020f, 0.5f * share); }

        // ---- the ground's own light ----
        void Glow(GlowShell s, Camera cam)
        {
            if (s.Missing) return;
            if (s.Found == null || s.Under == null)
            {
                if (Time.realtimeSinceStartup < s.NextSearch) return;
                s.NextSearch = Time.realtimeSinceStartup + 5f;
                s.Found = Find(s.Body);
                if (s.Found == null || s.Found.scaledBody == null) return;
                s.Under = s.Found.scaledBody.GetComponent<Renderer>();
                if (s.Under == null) return;
            }
            GameObject ball = s.Found.scaledBody;
            float opacity = 0f;
            if (s.Under.enabled && ball.activeInHierarchy)
            {
                double size = s.Found.sphereOfInfluence > 0 ? Math.Max(s.Found.Radius, s.Under.bounds.extents.x * ScaledSpace.ScaleFactor) : s.Found.Radius;
                double far = (ball.transform.position - cam.transform.position).magnitude * ScaledSpace.ScaleFactor;
                Material m = s.Under.sharedMaterial;
                if (far < 1500 * size) opacity = m != null && m.HasProperty(opacityId) ? Mathf.Clamp01(m.GetFloat(opacityId)) : 1f;
            }
            if (opacity > 0f && s.Over == null)
            {
                MeshFilter shape = ball.GetComponent<MeshFilter>();
                if (shape == null || shape.sharedMesh == null) return;
                try { s.Paint = Additive(LoadDds(s.Picture, TextureWrapMode.Repeat), 3000); }
                catch (Exception e)
                {
                    s.Missing = true;
                    Debug.LogWarning("[PhoenixSky] " + s.Body + " does not glow: " + e.Message);
                    return;
                }
                GameObject o = new GameObject("PhoenixSky glow");
                o.layer = ball.layer;
                o.transform.SetParent(ball.transform, false);
                o.transform.localScale = Vector3.one * Lift;
                o.AddComponent<MeshFilter>().sharedMesh = shape.sharedMesh;
                s.Over = Plain(o, s.Paint);
            }
            if (s.Over == null) return;
            if (s.Over.enabled != opacity > 0f) s.Over.enabled = opacity > 0f;
            if (opacity > 0f) s.Paint.SetColor(tintId, new Color(0.5f, 0.5f, 0.5f, 0.5f * opacity));
        }

        // The game takes a body for a ball of its radius when it asks what stands before the sun. This one's reaches only to
        // the bottom of its wound.
        void CastItsWholeShadow()
        {
            SphereCollider ball = body.scaledBody != null ? body.scaledBody.GetComponent<SphereCollider>() : null;
            if (ball == null || !(ballRadius > body.Radius)) return;
            float wanted = (float)(ball.radius * ballRadius / body.Radius);
            Debug.Log("[PhoenixSky] " + bodyName + " casts a shadow " + (ballRadius / 1000).ToString("F0", CultureInfo.InvariantCulture) + " km wide each way");
            ball.radius = wanted;
        }

        // The game's ball has a corner every few degrees: a chasm falls between two of them. The pack's own has them finer, laid
        // under the same picture; it is taken only where it fits what the game has.
        void TakeFinerShape()
        {
            if (shapeFile.Length == 0 || body.scaledBody == null) return;
            try
            {
                MeshFilter f = body.scaledBody.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null || !f.sharedMesh.isReadable) return;
                Mesh theirs = f.sharedMesh;
                double unit = body.Radius / 1000;               // the game draws every body a thousand of these to its radius
                Vector3[] at = theirs.vertices;
                Vector2[] uv = theirs.uv;
                if (at.Length != uv.Length) return;
                Vec3d[] points = new Vec3d[at.Length];
                float[] us = new float[at.Length], vs = new float[at.Length];
                for (int i = 0; i < at.Length; i++)
                {
                    points[i] = new Vec3d(at[i].x, at[i].y, at[i].z);
                    us[i] = uv[i].x;
                    vs[i] = uv[i].y;
                }
                FarShape shape = new FarShape(File.ReadAllBytes(Path.Combine(KSPUtil.ApplicationRootPath, "GameData", shapeFile)));
                string why;
                if (!shape.Fits(points, us, vs, unit, out why))
                {
                    Debug.LogWarning("[PhoenixSky] " + bodyName + " keeps the game's own shape from afar: " + why);
                    return;
                }
                shape.Build(unit);
                int n = shape.Points.Length;
                Vector3[] corners = new Vector3[n], normals = new Vector3[n];
                Vector2[] picture = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    corners[i] = new Vector3((float)shape.Points[i].x, (float)shape.Points[i].y, (float)shape.Points[i].z);
                    normals[i] = new Vector3((float)shape.Normals[i].x, (float)shape.Normals[i].y, (float)shape.Normals[i].z);
                    picture[i] = new Vector2(shape.Us[i], shape.Vs[i]);
                }
                Mesh m = new Mesh();
                m.name = bodyName + " from afar";
                m.vertices = corners;
                m.normals = normals;
                m.uv = picture;
                m.triangles = shape.Triangles;
                m.RecalculateTangents();
                m.RecalculateBounds();
                f.sharedMesh = m;
                Debug.Log("[PhoenixSky] " + bodyName + " has " + n + " corners from afar instead of " + at.Length);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PhoenixSky] " + bodyName + " keeps the game's own shape from afar: " + e.Message);
            }
        }

        // ---- making it all ----
        bool Make()
        {
            if (failedToMake) return false;
            failedToMake = true;            // unless it comes through to the end
            Renderer under = body.scaledBody.GetComponent<Renderer>();
            if (under == null || under.sharedMaterial == null) throw new InvalidOperationException(bodyName + " has no picture seen from space");
            Shader additive = SkyRenderer.FindShader("KSP/Particles/Additive", "Legacy Shaders/Particles/Additive");
            Shader covering = SkyRenderer.FindShader("KSP/Particles/Alpha Blended", "Legacy Shaders/Particles/Alpha Blended");
            // the pieces first, then dust, then what gives light
            dust = new SkyLayer(transform, "dust of " + bodyName, covering, SkyArt.Puff(), 3010);
            fire = new SkyLayer(transform, "gas of " + bodyName, additive, SkyArt.Puff(), 3012);
            strands = new SkyLayer(transform, "threads of " + bodyName, additive, SkyArt.Fibre(), 3014);
            gas = new[] { dust, fire, strands };
            afterTheDisk = new FrontPass("PhoenixSky gas of " + bodyName);

            colour = LoadDds(art + "/Piece_Color.dds", TextureWrapMode.Repeat);
            normal = LoadDds(art + "/Piece_Normal.dds", TextureWrapMode.Repeat);
            veins = LoadDds(art + "/Piece_Glow.dds", TextureWrapMode.Repeat);
            List<ShatterPiece> every = new List<ShatterPiece>(SkyShatter.Islands());
            every.AddRange(SkyShatter.Drifters());
            places = every.ToArray();
            const int kinds = 12;
            shapes = new Mesh[kinds];
            heated = new Mesh[kinds];
            for (int k = 0; k < kinds; k++)
            {
                string file = models + (k < 5 ? "/Crevane_Piece" + (k + 1) : k < 9 ? "/Crevane_Chunk" + (k - 4) : "/Crevane_Rock" + (k - 8));
                GameObject prefab = GameDatabase.Instance.GetModelPrefab(file);
                MeshFilter f = prefab != null ? prefab.GetComponentInChildren<MeshFilter>(true) : null;
                if (f == null || f.sharedMesh == null) throw new InvalidOperationException("no model " + file);
                shapes[k] = f.sharedMesh;
                heated[k] = k < 9 ? Heated(f.sharedMesh, k) : f.sharedMesh;
            }
            islands = new Solid[places.Length];
            for (int i = 0; i < islands.Length; i++)
            {
                Solid s = islands[i] = Build("piece " + i, shapes[places[i].Shape], new Material(under.sharedMaterial));
                s.LightPaint = Additive(colour, 3001);
                s.LightPaint.SetColor(tintId, Amber(1f));
                s.Light = Shell(s, "light", shapes[places[i].Shape], s.LightPaint);
                s.GlowPaint = Additive(veins, 3002);
                s.Glow = Shell(s, "glow", heated[places[i].Shape], s.GlowPaint);
            }
            Material plain = new Material(under.sharedMaterial), amber = Additive(colour, 3001), hot = Additive(veins, 3002);
            amber.SetColor(tintId, Amber(1f));
            rocks = new Solid[SkyShatter.RockCount];
            for (int i = 0; i < rocks.Length; i++)
            {
                Mesh shape = shapes[9 + SkyShatter.Rock(i).Shape];
                Solid s = rocks[i] = Build("rock " + i, shape, plain);
                s.Light = Shell(s, "light", shape, amber);
                s.Glow = Shell(s, "glow", shape, hot);
            }
            made = true;
            failedToMake = false;
            Debug.Log("[PhoenixSky] " + bodyName + " is falling to pieces: " + islands.Length + " chunks of crust, " + rocks.Length + " rocks, painted with " + under.sharedMaterial.shader.name);
            return true;
        }

        Solid Build(string name, Mesh shape, Material paint)
        {
            Solid s = new Solid();
            GameObject o = new GameObject("PhoenixSky " + name + " of " + bodyName);
            o.transform.SetParent(transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = shape;
            if (paint.HasProperty("_MainTex")) { paint.SetTexture("_MainTex", colour); paint.SetTextureScale("_MainTex", Vector2.one); paint.SetTextureOffset("_MainTex", Vector2.zero); }
            if (paint.HasProperty("_BumpMap")) { paint.SetTexture("_BumpMap", normal); paint.SetTextureScale("_BumpMap", Vector2.one); paint.SetTextureOffset("_BumpMap", Vector2.zero); }
            if (paint.HasProperty(opacityId)) paint.SetFloat(opacityId, 1f);
            s.RockPaint = paint;
            s.Rock = Plain(o, paint);
            s.At = o.transform;
            return s;
        }

        static MeshRenderer Shell(Solid s, string name, Mesh shape, Material paint)
        {
            GameObject o = new GameObject(name);
            o.transform.SetParent(s.At, false);
            o.transform.localScale = Vector3.one * Lift;
            o.AddComponent<MeshFilter>().sharedMesh = shape;
            return Plain(o, paint);
        }

        static MeshRenderer Plain(GameObject o, Material paint)
        {
            MeshRenderer r = o.AddComponent<MeshRenderer>();
            r.sharedMaterial = paint;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;
            return r;
        }

        static Material Additive(Texture picture, int queue)
        {
            Material m = new Material(SkyRenderer.FindShader("KSP/Particles/Additive", "Legacy Shaders/Particles/Additive"));
            m.mainTexture = picture;
            m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.DisableKeyword("SOFTPARTICLES_ON");
            m.renderQueue = queue;
            return m;
        }

        // the same shape with how hot it is in its vertices' colours: the part that was deepest in the planet glows
        static Mesh Heated(Mesh from, int k)
        {
            if (!from.isReadable) return from;
            Vector3[] at = from.vertices;
            Color[] heat = new Color[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                double deep = SkyShapes.Smooth(0.16, -0.50, at[i].y + 0.16 * (SkyNoise.Value(at[i].x * 4 + k * 7, at[i].z * 4) - 0.5));
                Rgba c = SkyShatter.Heat(0.20 + 0.75 * deep);
                heat[i] = new Color(c.r, c.g, c.b, (float)(0.10 + 0.90 * deep));
            }
            Mesh m = Instantiate(from);
            m.colors = heat;
            return m;
        }

        // A DXT1 or DXT5 picture of the pack's own, with its smaller copies, as Kopernicus reads the maps beside it.
        static Texture2D LoadDds(string file, TextureWrapMode wrap)
        {
            string path = Path.Combine(KSPUtil.ApplicationRootPath, "GameData", file);
            byte[] all = File.ReadAllBytes(path);
            const int head = 128;
            if (all.Length <= head || all[0] != 'D' || all[1] != 'D' || all[2] != 'S') throw new InvalidDataException("not a DDS picture: " + file);
            int height = BitConverter.ToInt32(all, 12), width = BitConverter.ToInt32(all, 16), copies = BitConverter.ToInt32(all, 28);
            bool alpha = all[87] == '5';
            byte[] data = new byte[all.Length - head];
            Buffer.BlockCopy(all, head, data, 0, data.Length);
            Texture2D t = new Texture2D(width, height, alpha ? TextureFormat.DXT5 : TextureFormat.DXT1, copies > 1);
            t.LoadRawTextureData(data);
            t.wrapMode = wrap;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 4;
            t.Apply(false, true);
            return t;
        }
    }
}
