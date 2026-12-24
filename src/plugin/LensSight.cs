using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

// Keeps the sky in the lenses of the wormholes. Singularity bends two pictures it takes for itself: one of what the game's
// camera sees, and one all round from the lens's own middle, for what comes in from beside and behind the view. This pack's
// sky was missing from them, so that on the way to a gate first the black hole and the near half of its jets went out, and
// then all the stars and jets as well:
//   nearer than four times its core's radius a lens looks only at the second picture, and there is nothing of ours in that:
//     the core is made smaller as you come in (SkyGate.LensCore), and our sky is painted into the second picture too;
//   what is painted late, over the finished picture, was in neither: the half of the jets before the black hole's disk, and
//     the hole itself where StellarEffects paints it. Both are painted into the first.
// And in the first picture the whole shell of a world's air counted as solid: it hid the galaxy, and stood round the world as a
// black ring.
// The settings and second pictures of other mods' lenses are left alone. Where Singularity is built differently all stays as
// it was. Its own lens shader shows no glows at all; GalacticDisk swaps it for one that does (SkyGate.LensKeepsGlows).
namespace PhoenixSky
{
    internal class LensSight
    {
        class Lens
        {
            public UnityEngine.Object Object;       // Singularity's; gone with its scene
            public Transform Place;
            public Renderer Drawn;
            public Material Material;
            public Shader Shader;                   // what Keeps was last asked of
            public Camera Middle;                   // takes the picture all round
            public float Own, Wide, Core;           // its core as Singularity made it, its whole width, and its core as it is now
            public bool Ours, Covered, Keeps, Shows, Round;
        }

        const CameraEvent BareAt = CameraEvent.AfterForwardAlpha;       // once the worlds and their air are drawn
        const CameraEvent AheadAt = CameraEvent.BeforeImageEffects;     // over all else, as on the game's camera
        const CameraEvent RoundAt = CameraEvent.AfterForwardOpaque;     // behind worlds and under their air
        const float LookAgain = 2f;

        readonly FieldInfo instance, loaded, taker, takerCamera, takerLight, name, core, wide, material, drawn, cube, other, cubeCamera, cubePicture, cubeLens;
        readonly MethodInfo hide, show;
        readonly int coreId = Shader.PropertyToID("blackHoleRadius");
        readonly CommandBuffer bare = new CommandBuffer(), ahead = new CommandBuffer(), round = new CommandBuffer();
        readonly Material nothing, solid;           // take the mark of something solid away, and make it
        readonly Mesh everywhere;
        readonly ICollection<string> covered;       // the bodies whose lens another mod covers (SkyGate.LensCovered)
        readonly List<Lens> lenses = new List<Lens>(), sudden = new List<Lens>();
        object singularity;                         // the one the lenses are of: a new one in every scene
        object takenBy;
        Camera taking;                              // takes the picture of what the game's camera sees
        int counted;
        float nextLook;
        bool painted, hole, said, broken;

        // A lens is on screen; one is big enough for its second picture to matter (and can show it); and one is so near that
        // the lens flares, laid this far before the camera, are behind it.
        public bool Shows { get; private set; }
        public bool Round { get; private set; }
        public double Nearest { get; private set; }

        public LensSight(ICollection<string> covered)
        {
            this.covered = covered;
            Type mod = Patches.Class("Singularity.Singularity"), lens = Patches.Class("Singularity.SingularityObject"),
                 view = Patches.Class("Singularity.ScaledSceneBufferRenderer"), map = Patches.Class("Singularity.SingularityCenteredCubeMap");
            if (mod == null || lens == null || view == null || map == null) throw new Exception("another kind of Singularity");
            instance = Patches.Field(mod, "instance", mod);
            loaded = Patches.Field(mod, "loadedObjects", typeof(IList));
            taker = Patches.Field(mod, "scaledSceneBufferRenderer", view);
            takerCamera = Patches.Field(view, "sceneCamera", typeof(Camera));
            takerLight = Patches.Field(view, "scaledAmbientLight", typeof(Color));
            name = Patches.Field(lens, "name", typeof(string));
            core = Patches.Field(lens, "scaledRadius", typeof(float));
            wide = Patches.Field(lens, "enclosingMeshRadius", typeof(float));
            material = Patches.Field(lens, "singularityMaterial", typeof(Material));
            drawn = Patches.Field(lens, "singularityMeshRenderer", typeof(Renderer));
            cube = Patches.Field(lens, "singularityCubeMap", map);
            other = Patches.Field(lens, "wormholeCubeMap", map);
            hide = Patches.Method(lens, "DisableForSceneOrCubemap", 0);
            show = Patches.Method(lens, "ReEnable", 0);
            cubeCamera = Patches.Field(map, "objectCamera", typeof(Camera));
            cubePicture = Patches.Field(map, "singularityCubemap", typeof(RenderTexture));
            cubeLens = Patches.Field(map, "parentSingularity", lens);
            bare.name = "PhoenixSky lets the galaxy through air";
            ahead.name = "PhoenixSky in what the lenses look at";
            round.name = "PhoenixSky all round a lens";
            Shader plain = Shader.Find("Hidden/Internal-Colored");
            if (plain == null) return;
            nothing = Ink(plain, BlendMode.Zero, BlendMode.SrcColor);
            solid = Ink(plain, BlendMode.SrcAlpha, BlendMode.One);
            // the whole picture, as far off as it goes: behind all that has depth
            everywhere = new Mesh();
            everywhere.vertices = new[] { new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(-1, 1, 1), new Vector3(1, 1, 1) };
            Color none = new Color(1, 1, 1, 0);
            everywhere.colors = new[] { none, none, none, none };
            everywhere.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        }

        static Material Ink(Shader plain, BlendMode ours, BlendMode theirs)
        {
            Material m = new Material(plain);
            m.SetInt("_SrcBlend", (int)ours);
            m.SetInt("_DstBlend", (int)theirs);
            m.SetInt("_ZWrite", 0);
            m.SetInt("_ZTest", (int)CompareFunction.LessEqual);
            m.SetInt("_Cull", (int)CullMode.Off);
            return m;
        }

        // Call before the scaled camera draws, and before the sky is built for it.
        public void Look(Camera scaled)
        {
            if (broken) return;
            try
            {
                Find();
                Vector3 eye = scaled.transform.position;
                Shows = Round = false;
                Nearest = double.PositiveInfinity;
                foreach (Lens l in lenses)
                {
                    if (l.Covered || l.Object == null || l.Place == null || l.Material == null) continue;
                    float away = (l.Place.position - eye).magnitude;
                    double pixels = SkyGate.LensPixels(l.Wide, away, Screen.height, scaled.fieldOfView);
                    l.Shows = l.Drawn != null && l.Drawn.enabled && SkyGate.LensShows(pixels, l.Shows);
                    if (l.Shows)
                    {
                        Shows = true;
                        Nearest = Math.Min(Nearest, away - l.Wide / 2);
                    }
                    if (!l.Ours) continue;
                    float now = (float)SkyGate.LensCore(l.Own, away);
                    if (now != l.Core)
                    {
                        l.Core = now;
                        l.Material.SetFloat(coreId, now);
                    }
                    Shader shader = l.Material.shader;
                    if (!ReferenceEquals(shader, l.Shader))
                    {
                        l.Shader = shader;
                        l.Keeps = shader != null && SkyGate.LensKeepsGlows(shader.name);
                    }
                    bool did = l.Round;
                    Hang(l, l.Shows && l.Keeps && SkyGate.LensLooksRound(pixels, did));
                    if (l.Round) Round = true;
                    if (SkyGate.LensAllAtOnce(pixels, did, l.Round)) sudden.Add(l);
                }
                if (!said) Say();
            }
            catch (Exception e) { GiveUp(e); }
        }

        // Call once the sky is built for this camera. late: what is painted over the finished picture, and with it whatever is
        // laid between the camera and a near lens. sky, and then stars and over by their turns: all the rest. shade: the shadow of
        // a black hole in there, which is solid though it has no depth; or none.
        public void Fill(Camera scaled, SkyLayer[] late, SkyLayer[] flares, double flaresAt, SkyLayer[] sky, StarShaderPool stars,
                         SkyLayer[] over, StellarHole theirs, CelestialBody body, SkyLayer shade, List<SkyLayer> gas)
        {
            Clear();
            if (broken || !Shows) return;
            if (nothing != null)
            {
                bare.SetViewProjectionMatrices(Matrix4x4.identity, Matrix4x4.identity);
                bare.DrawMesh(everywhere, Matrix4x4.identity, nothing, 0, 0);
                bare.SetViewProjectionMatrices(scaled.worldToCameraMatrix, scaled.projectionMatrix);
                if (shade != null) shade.AddTo(bare, solid);
            }
            hole = theirs != null && theirs.Paint(scaled, body, ahead);      // first: it empties the buffer
            ahead.SetViewProjectionMatrices(scaled.worldToCameraMatrix, scaled.projectionMatrix);
            foreach (SkyLayer l in late) l.AddTo(ahead);
            foreach (SkyLayer l in gas) l.AddTo(ahead);
            if (Nearest < flaresAt) foreach (SkyLayer l in flares) l.AddTo(ahead);
            painted = true;
            if (!Round) return;
            // each side of it has a view of its own, which must be left as it is
            foreach (SkyLayer l in sky) l.AddTo(round);
            // by turns from here on: gas behind a star goes before its face
            for (int turn = StarOrder.First; turn <= 2500; turn++)
            {
                stars.AddTo(round, turn);
                foreach (SkyLayer l in over) l.AddTo(round, turn);
            }
            foreach (SkyLayer l in late) l.AddTo(round);
            foreach (SkyLayer l in gas) l.AddTo(round);
            if (sudden.Count == 0) return;
            try
            {
                foreach (Lens l in sudden)
                {
                    if (l.Object == null) continue;
                    TakeAllSides(cube.GetValue(l.Object));
                    TakeAllSides(other.GetValue(l.Object));     // the one its window looks out of
                }
            }
            catch (Exception e) { GiveUp(e); }
            sudden.Clear();
        }

        // As Singularity takes one side of it, each frame.
        void TakeAllSides(object map)
        {
            if (map as UnityEngine.Object == null) return;
            Camera middle = cubeCamera.GetValue(map) as Camera;
            RenderTexture picture = cubePicture.GetValue(map) as RenderTexture;
            object lens = cubeLens.GetValue(map);
            if (middle == null || picture == null || lens as UnityEngine.Object == null || takenBy == null) return;
            Color light = RenderSettings.ambientLight;
            hide.Invoke(lens, null);
            try
            {
                RenderSettings.ambientLight = (Color)takerLight.GetValue(takenBy);
                middle.RenderToCubemap(picture, 63);
            }
            finally
            {
                RenderSettings.ambientLight = light;
                show.Invoke(lens, null);
            }
        }

        // Call before any camera draws. True if it was the one that takes the picture of what the game's camera sees: it is made
        // the game's camera's double each time, and what hangs on it is lost with that.
        public bool Taking(Camera cam)
        {
            if (broken || taking == null || cam != taking) return false;
            cam.RemoveCommandBuffer(BareAt, bare);
            cam.RemoveCommandBuffer(AheadAt, ahead);
            if (!painted) return true;
            cam.AddCommandBuffer(BareAt, bare);
            cam.AddCommandBuffer(AheadAt, ahead);
            if (hole) cam.depthTextureMode |= DepthTextureMode.Depth;        // by which the hole hides behind worlds
            return true;
        }

        // Nothing of ours in the pictures until the next Fill.
        public void Clear()
        {
            if (painted)
            {
                bare.Clear();
                ahead.Clear();
                round.Clear();
            }
            painted = hole = false;
        }

        // All as Singularity made it.
        public void Restore()
        {
            Clear();
            Shows = Round = false;
            foreach (Lens l in lenses)
            {
                Hang(l, false);
                if (l.Material != null && l.Core != l.Own) l.Material.SetFloat(coreId, l.Own);
                l.Core = l.Own;
            }
        }

        void Hang(Lens l, bool wanted)
        {
            if (wanted == l.Round) return;
            l.Round = wanted;
            if (l.Middle == null) return;
            if (wanted) l.Middle.AddCommandBuffer(RoundAt, round);
            else l.Middle.RemoveCommandBuffer(RoundAt, round);
        }

        void GiveUp(Exception e)
        {
            broken = true;
            try { Restore(); } catch (Exception) { }
            Debug.LogWarning("[PhoenixSky] left as it is: beside a wormhole the stars, the jets and the black hole go out (" + e.Message + ")");
        }

        // Singularity makes its lenses a moment after a scene has loaded, all at once. Their sizes are read again now and then:
        // its own editor can change them.
        void Find()
        {
            object now = instance.GetValue(null);
            if (now is UnityEngine.Object && (UnityEngine.Object)now == null) now = null;
            IList all = now == null ? null : loaded.GetValue(now) as IList;
            int count = all == null ? 0 : all.Count;
            if (!ReferenceEquals(now, singularity) || count != counted)
            {
                Restore();
                lenses.Clear();
                sudden.Clear();
                singularity = now;
                counted = count;
                takenBy = now == null ? null : taker.GetValue(now);
                taking = takenBy == null ? null : takerCamera.GetValue(takenBy) as Camera;
                for (int i = 0; i < count; i++) if (all[i] as Component != null) lenses.Add(Read((Component)all[i]));
                nextLook = Time.realtimeSinceStartup + LookAgain;
            }
            else if (Time.realtimeSinceStartup >= nextLook)
            {
                nextLook = Time.realtimeSinceStartup + LookAgain;
                foreach (Lens l in lenses)
                {
                    if (l.Object == null) continue;
                    l.Own = (float)core.GetValue(l.Object);
                    l.Wide = (float)wide.GetValue(l.Object);
                }
            }
        }

        Lens Read(Component from)
        {
            object map = cube.GetValue(from);
            Lens l = new Lens
            {
                Object = from, Place = from.transform, Material = material.GetValue(from) as Material, Drawn = drawn.GetValue(from) as Renderer,
                Own = (float)core.GetValue(from), Wide = (float)wide.GetValue(from), Middle = map == null ? null : cubeCamera.GetValue(map) as Camera
            };
            string body = name.GetValue(from) as string;
            l.Ours = body != null && body.StartsWith("PHA_", StringComparison.Ordinal);
            l.Covered = body != null && covered.Contains(body);
            l.Core = l.Own;
            return l;
        }

        void Say()
        {
            int ours = 0;
            foreach (Lens l in lenses) if (l.Ours && l.Keeps) ours++;
            if (ours == 0) return;
            said = true;
            Debug.Log("[PhoenixSky] the stars, the jets and the black hole stay in the lenses of " + ours + " wormholes and small black holes");
        }
    }
}
