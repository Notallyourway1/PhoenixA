using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using PhoenixSky;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// The star shader: builds its bundle for each system Unity can build for, and draws pictures of stars with it, so
// that it can be looked at without the game. unity/build-stars.ps1 runs both, after copying the engine-free plugin
// code this draws with into Assets/Editor/Plugin.
public static class PhoenixStarKit
{
    const string Source = "Assets/Shaders/PhoenixStar.shader";
    const string Glow = "Assets/Shaders/PhoenixGlow.shader";        // the light of molten ground: the same bundle
    const string BundleName = "phoenixa-stars";
    const double Radius = 1e9;

    class Platform
    {
        public BuildTarget Target;
        public string Name;
        public GraphicsDeviceType[] Apis;
    }

    public static void Build()
    {
        string root = Argument("phoenixOut", "Assets/Bundles/Stars");
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Source);
        if (shader == null || !shader.isSupported) throw new Exception("PhoenixStar.shader did not compile; read the log for 'Shader error'");
        Shader glow = AssetDatabase.LoadAssetAtPath<Shader>(Glow);
        if (glow == null || !glow.isSupported) throw new Exception("PhoenixGlow.shader did not compile; read the log for 'Shader error'");

        Platform[] platforms =
        {
            new Platform { Target = BuildTarget.StandaloneWindows64, Name = "windows", Apis = new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.OpenGLCore } },
            new Platform { Target = BuildTarget.StandaloneOSX, Name = "macosx", Apis = new[] { GraphicsDeviceType.Metal, GraphicsDeviceType.OpenGLCore } },
            new Platform { Target = BuildTarget.StandaloneLinux64, Name = "linux", Apis = new[] { GraphicsDeviceType.OpenGLCore } }
        };
        foreach (Platform p in platforms)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, p.Target))
            {
                Debug.Log("[PhoenixStarKit] SKIPPED " + p.Name + ": Unity's build support for it is not installed");
                continue;
            }
            PlayerSettings.SetUseDefaultGraphicsAPIs(p.Target, false);
            PlayerSettings.SetGraphicsAPIs(p.Target, p.Apis);
            string dir = root + "/" + p.Name;
            Directory.CreateDirectory(dir);
            AssetBundleBuild[] builds = { new AssetBundleBuild { assetBundleName = BundleName, assetNames = new[] { Source, Glow } } };
            BuildPipeline.BuildAssetBundles(dir, builds, BuildAssetBundleOptions.ForceRebuildAssetBundle, p.Target);
            if (!File.Exists(dir + "/" + BundleName)) throw new Exception("no bundle for " + p.Name);
            Debug.Log("[PhoenixStarKit] BUILT " + p.Name);
        }
    }

    // ---- pictures ----
    // -phoenixPoses "kind:name:seconds:radiiAway[:flare];..." -phoenixPicture out.png -phoenixSource <repo root>
    public static void Preview()
    {
        string picture = Argument("phoenixPicture", "stars.png");
        string source = Argument("phoenixSource", "..");
        string[] poses = Argument("phoenixPoses", "yellow:Yul:10:4").Split(';');
        int width = (int)Number("phoenixWidth", 480), height = (int)Number("phoenixHeight", 360);
        int columns = Math.Min(3, poses.Length), rows = (poses.Length + columns - 1) / columns;

        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Source);
        if (shader == null || !shader.isSupported) throw new Exception("PhoenixStar.shader did not compile");

        Texture2D sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
        RenderTexture target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        for (int i = 0; i < poses.Length; i++)
        {
            List<UnityEngine.Object> made = new List<UnityEngine.Object>();
            GameObject eye = new GameObject("eye");
            made.Add(eye);
            Camera cam = eye.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 60;
            cam.nearClipPlane = 1e-4f;
            cam.farClipPlane = 1e5f;
            cam.allowHDR = false;
            cam.allowMSAA = false;
            cam.targetTexture = target;
            cam.aspect = (float)width / height;
            Scene(poses[i], shader, source, (double)width / height, made);
            cam.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, width, height), (i % columns) * width, (rows - 1 - i / columns) * height);
            RenderTexture.active = null;
            cam.targetTexture = null;
            foreach (UnityEngine.Object o in made) UnityEngine.Object.DestroyImmediate(o);
        }
        sheet.Apply();
        File.WriteAllBytes(picture, sheet.EncodeToPNG());
        Debug.Log("[PhoenixStarKit] PICTURE " + picture);
    }

    static Rgba Tint(string kind)
    {
        switch (kind)
        {
            case "hot": return new Rgba(0.62f, 0.74f, 1f, 1f);
            case "blue": return new Rgba(0.74f, 0.84f, 1f, 1f);
            case "wolf": return new Rgba(0.72f, 0.64f, 1f, 1f);
            case "variable": return new Rgba(0.86f, 0.90f, 1f, 1f);
            case "yellow": return new Rgba(1f, 0.90f, 0.70f, 1f);
            case "orange": return new Rgba(1f, 0.72f, 0.40f, 1f);
            case "ember": return new Rgba(1f, 0.56f, 0.30f, 1f);
            case "dust": return new Rgba(1f, 0.42f, 0.26f, 1f);
            case "red":
            case "supergiant": return new Rgba(1f, 0.50f, 0.24f, 1f);
            case "carbon": return new Rgba(1f, 0.34f, 0.14f, 1f);
            case "white": return new Rgba(1f, 0.95f, 0.86f, 1f);
            default: return new Rgba(0.87f, 0.91f, 1f, 1f);
        }
    }

    // The colour a star of the pack has in the game, from its settings; for any other name, that of its kind. Drawn in its
    // kind's colour here, a paler one looked fine and came out burnt white in the game.
    static Rgba Colour(string source, string name, string kind)
    {
        if (!name.StartsWith("PHA_")) return Tint(kind);
        string body = null;
        foreach (string line in File.ReadAllLines(Path.Combine(source, "GameData/PhoenixA/Configs/Stars.cfg")))
        {
            string[] p = line.Split('=');
            if (p.Length != 2) continue;
            if (p[0].Trim() == "body") body = p[1].Trim();
            if (p[0].Trim() != "colour" || body != name) continue;
            string[] c = p[1].Split(',');
            return new Rgba(float.Parse(c[0], CultureInfo.InvariantCulture), float.Parse(c[1], CultureInfo.InvariantCulture),
                            float.Parse(c[2], CultureInfo.InvariantCulture), 1f);
        }
        throw new Exception("no star " + name + " in Stars.cfg");
    }

    static Vector4 V4(float[] a) { return new Vector4(a[0], a[1], a[2], a[3]); }

    static Vector3 At(Vec3d metres) { return new Vector3((float)(metres.x / Radius), (float)(metres.y / Radius), (float)(metres.z / Radius)); }

    static void Show(Mesh mesh, Material material, List<UnityEngine.Object> made)
    {
        GameObject o = new GameObject("layer");
        o.AddComponent<MeshFilter>().sharedMesh = mesh;
        o.AddComponent<MeshRenderer>().sharedMaterial = material;
        made.Add(o);
        made.Add(mesh);
        made.Add(material);
    }

    // One layer of the geometry the plugin builds, with the game's kind of particle shader. order: where the star is, for gas: what of
    // it is behind the star is painted before its face, as in the game (SkyLayer).
    static void Layer(RecordingMesh r, Texture2D texture, int queue, List<UnityEngine.Object> made, StarOrder order = null)
    {
        made.Add(texture);
        if (r.Quads.Count == 0) return;
        List<int> triangles = new List<int>();
        foreach (int[] q in r.Quads) triangles.AddRange(new[] { q[0], q[2], q[1], q[1], q[2], q[3] });
        if (order == null) order = new StarOrder();         // no star: all in one part
        order.Sort(r.Positions, triangles);
        Vector3[] vertices = new Vector3[r.Positions.Count + order.CopyOf.Count];
        Color[] colours = new Color[vertices.Length];
        Vector2[] uvs = new Vector2[vertices.Length];
        for (int k = 0; k < vertices.Length; k++)
        {
            int copy = k - r.Positions.Count, i = copy < 0 ? k : order.CopyOf[copy];
            vertices[k] = At(r.Positions[i]);
            colours[k] = new Color(r.Colours[i].r, r.Colours[i].g, r.Colours[i].b, r.Colours[i].a * (copy < 0 ? 1 : order.CopyShare[copy]));
            uvs[k] = new Vector2(r.Us[i], r.Vs[i]);
        }
        Shader add = Shader.Find("Legacy Shaders/Particles/Additive");
        if (add == null) throw new Exception("no additive particle shader in this Unity");
        for (int part = 0; part <= StarOrder.Places; part++)
        {
            if (order.Parts[part].Count == 0) continue;
            Mesh mesh = new Mesh();
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = vertices;
            mesh.colors = colours;
            mesh.uv = uvs;
            mesh.triangles = order.Parts[part].ToArray();
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            Material m = new Material(add);
            m.mainTexture = texture;
            m.SetColor("_TintColor", new Color(0.5f, 0.5f, 0.5f, 0.5f));
            m.renderQueue = part < StarOrder.Places ? StarOrder.Behind(part) : queue;
            Show(mesh, m, made);
        }
    }

    static void Scene(string pose, Shader shader, string source, double aspect, List<UnityEngine.Object> made)
    {
        string[] p = pose.Split(':');
        string kind = p[0], name = p[1];
        double seconds = double.Parse(p[2], CultureInfo.InvariantCulture), away = double.Parse(p[3], CultureInfo.InvariantCulture);
        float flare = p.Length > 4 ? float.Parse(p[4], CultureInfo.InvariantCulture) : 0f;

        GlowStyle style = GlowStyles.For(kind, name);
        Rgba tint = Colour(source, name, kind);
        double tan = Math.Tan(30 * Math.PI / 180);
        Vec3d rel = new Vec3d(-0.2 * tan, 0.08 * tan, 1).Normalized * (away * Radius);
        Vec3d pole = new Vec3d(0.25, 1, -0.3).Normalized, north = new Vec3d(0, 1, 0), right, up;
        SkyShapes.Facing(rel, north, out right, out up);

        double angle = Math.Asin(Math.Min(1.0, 1 / away));
        bool faced = style.Surface != SkySurface.None && angle > 0.0012;
        StarUniforms u = new StarUniforms();
        // as in the game: a star without a face of its own (the magnetar) has its light from the shader too
        // and as far as it glares in the lens, its face is burnt out from afar
        double dazzle = SkyFlare.Dazzle(SkyFlare.Size(Radius, rel.Length, tan), flare);
        bool shaded = (faced || style.Surface == SkySurface.None && kind != "hole") && StarImpostor.Fill(u, rel, north, pole, Radius, style, tint, seconds, faced ? 1f : 0f, 1f, dazzle);
        StarOrder order = new StarOrder();
        if (shaded && faced) order.Add(rel, Radius, 0);
        for (int turn = 1; shaded && turn <= (faced ? 2 : 1); turn++)       // the light round it, then its face: the gas behind it goes in between
        {
            Mesh quad = new Mesh();
            Vector3[] corners = new Vector3[4];
            Vector2[] looks = new Vector2[4];
            double half = turn == 1 ? u.Tan : StarImpostor.FaceTan(u);
            for (int i = 0; i < 4; i++)
            {
                corners[i] = At(StarImpostor.Corner(u, i, half));
                looks[i] = new Vector2((float)((i % 2 == 0 ? -1 : 1) * half), (float)((i < 2 ? -1 : 1) * half));
            }
            quad.vertices = corners;
            quad.uv = looks;
            quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
            Material m = new Material(shader);
            string[] names = { "_Colour", "_Tint", "_Shape", "_Face", "_Corona", "_Motion", "_Skins", "_East", "_Pole", "_Front", "_Grain", "_Marks",
                               "_Veil", "_Spun", "_Pull" };
            float[][] values = { u.Colour, u.Tint, u.Shape, u.Face, u.Corona, u.Motion, u.Skins, u.East, u.Pole, u.Front, u.Grain, u.Marks, u.Veil, u.Spun, u.Pull };
            for (int i = 0; i < names.Length; i++) m.SetVector(names[i], V4(values[i]));
            Vector4[] spots = new Vector4[StarUniforms.MostSpots];
            for (int i = 0; i < spots.Length; i++) spots[i] = V4(u.Spot[i]);
            m.SetVectorArray("_Spot", spots);
            m.SetFloat("_SpotCount", u.SpotCount);
            m.SetFloat("_Shear", u.Shear);
            m.SetFloat("_Part", turn);
            m.SetFloat("_Behind", turn == 2 ? (float)StarImpostor.Behind(u, 1e12) : 0);
            m.SetVector("_Other", Vector4.zero);                // one star: its light in one go
            m.renderQueue = turn == 1 ? StarOrder.Light(0) : StarOrder.Face(0);
            Show(quad, m, made);
        }

        RecordingMesh rays = new RecordingMesh(), wisps = new RecordingMesh(), loops = new RecordingMesh(), rim = new RecordingMesh(), gas = new RecordingMesh();
        SkyCorona.Draw(rays, wisps, loops, rel, right, up, pole, Radius, style, tint, seconds, 1f, !shaded);
        if (faced)
        {
            SkyActivity.Arches(loops, rel, pole, Radius, style, tint, seconds, 1f);
            SkyActivity.Flares(loops, rel, pole, Radius, style, tint, seconds, 1f);
        }
        if (kind == "magnetar")
        {
            if (!shaded) SkyActivity.Halo(rim, rel, Radius, style, tint, seconds, 1f);
            SkyActivity.Magnet(gas, loops, rel, pole, new Vec3d(1, 0, 0), Radius, style, tint, seconds, 1f);
        }
        RecordingMesh streaks = new RecordingMesh(), puffs = new RecordingMesh();
        SkyWind.Draw(streaks, puffs, rel, pole, new Vec3d(1, 0, 0), Radius, style, tint, seconds, 1f);

        Layer(rim, SkyArt.White(), StarOrder.Front, made, order);
        Layer(loops, SkyArt.Glow(), StarOrder.Front, made, order);
        Layer(gas, SkyArt.Fibre(), StarOrder.Front, made, order);
        Layer(streaks, SkyArt.Glow(), StarOrder.Front, made, order);
        Layer(puffs, SkyArt.Puff(), StarOrder.Front, made, order);
        Layer(rays, SkyArt.Rays(), StarOrder.Front, made, order);
        Layer(wisps, SkyArt.Wisp(), StarOrder.Front, made, order);

        if (flare > 0)
        {
            RecordingMesh[] l = { new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh(), new RecordingMesh() };
            FlareLayers lens = new FlareLayers { Glow = l[0], Needle = l[1], Hex = l[2], Disc = l[3], Ring = l[4], Burst = l[5] };
            FlareView view = new FlareView
            {
                Forward = new Vec3d(0, 0, 1), Right = new Vec3d(1, 0, 0), Up = new Vec3d(0, 1, 0), TanHalfHeight = tan, Aspect = aspect
            };
            SkyFlare.Draw(lens, view, rel, style, tint, seconds, flare, 0.5 * Radius, Radius);
            Texture2D[] art = { SkyArt.Glow(), SkyArt.Needle(), SkyArt.Hex(), SkyArt.Disc(), SkyArt.RingGhost(), SkyArt.Burst() };
            for (int i = 0; i < l.Length; i++) Layer(l[i], art[i], 4000, made);
        }
    }

    static double Number(string name, double fallback)
    {
        return double.Parse(Argument(name, fallback.ToString(CultureInfo.InvariantCulture)), CultureInfo.InvariantCulture);
    }

    static string Argument(string name, string fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
            if (args[i] == "-" + name) return args[i + 1];
        return fallback;
    }
}
