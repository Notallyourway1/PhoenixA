using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds the Phoenix A ScaledDecorator prefabs and packs them into one AssetBundle.
//   Unity.exe -batchmode -quit -projectPath <this project> -executeMethod PhoenixBundleBuilder.Build
// or, in the editor, the menu Phoenix A > Build bundle. unity/build-bundles.ps1 does the first and then copies
// the bundle and its configs into GameData.
//
// Authoring convention (the PhoenixSky plugin places the prefabs at run time, see DecoratorAnchor.cs):
//   1 unit = 1 horizon radius of Phoenix A, +Y along the north jet, +X sideways, the disk plane is XZ.
//
// The prefabs are checked before the bundle is written (Verify): they are simulated here and their particles
// must lie where the plugin draws the jets and the disk. A failed check stops the build.
public static class PhoenixBundleBuilder
{
    const string BundleName = "phoenixa.unity3d";
    const string Generated = "Assets/Generated";
    const string Out = "Assets/Bundles";

    // Match GameData/PhoenixA/Configs/Sky.cfg (a test compares them); build-bundles.ps1 passes the live values.
    const double DefaultHorizon = 2.954e13, DefaultNorth = 4.011e19, DefaultSouth = 6.171e19;
    const double DefaultOpening = 0.018, DefaultWobble = 0.035;

    const float StartUnits = 3f;         // jets start at the disk's inner edge: SkyShapes.DiskInnerRadii
    const float JetLifetime = 40f;       // seconds for a knot to run the length of a jet
    const float JetRate = 20f;           // knots per second, per jet
    const float SizeFactor = 1.8f;       // the soft mote is mostly empty at its edges: draw it wider than the jet
    const float Brightness = 0.25f;      // how much light a jet's knots add along a line of sight (tuning knob)
    const float Coverage = 0.4f;         // average opacity of a mote over its square
    const float DustInner = 4f, DustOuter = 40f, DustThickness = 0.6f;

    static double horizon = DefaultHorizon, northMetres = DefaultNorth, southMetres = DefaultSouth;
    static double opening = DefaultOpening, wobble = DefaultWobble;

    static float NorthUnits { get { return (float)(northMetres / horizon); } }
    static float SouthUnits { get { return (float)(southMetres / horizon); } }

    [MenuItem("Phoenix A/Build bundle")]
    public static void Build()
    {
        ReadArguments();
        Directory.CreateDirectory(Generated);
        Directory.CreateDirectory(Out);
        AssetDatabase.Refresh();

        Texture2D glow = SaveTexture("PhoenixGlow", 128, delegate(float x, float y)
        {
            float r2 = x * x + y * y;
            return r2 >= 1f ? 0f : Mathf.Exp(-r2 * 4.5f) - Mathf.Exp(-4.5f);
        });
        Texture2D mote = SaveTexture("PhoenixMote", 64, delegate(float x, float y)
        {
            float r2 = x * x + y * y;
            return r2 >= 1f ? 0f : Mathf.Exp(-r2 * 9f) - Mathf.Exp(-9f);
        });

        Shader shader = Shader.Find("PhoenixA/ParticleAdd");
        if (shader == null) throw new Exception("shader PhoenixA/ParticleAdd not found; is Assets/Shaders imported?");
        Material plume = MakeMaterial("PhoenixPlume", shader, glow, new Color(1f, 1f, 1f, 1f));
        Material dust = MakeMaterial("PhoenixDust", shader, mote, new Color(1f, 0.85f, 0.65f, 1f));

        string jets = SavePrefab(MakeJets(plume), "PhoenixA_Jets");
        string haze = SavePrefab(MakeDust(dust), "PhoenixA_Dust");
        Verify(jets, haze);

        foreach (string path in new[] { jets, haze }) AssetImporter.GetAtPath(path).assetBundleName = BundleName;
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        BuildPipeline.BuildAssetBundles(Out, BuildAssetBundleOptions.None, BuildTarget.StandaloneWindows64);
        Debug.Log("[PhoenixBundleBuilder] built " + Out + "/" + BundleName);
    }

    // "-phoenixHorizon 2.954e13 -phoenixNorth ..." on the command line override the defaults above.
    static void ReadArguments()
    {
        horizon = Argument("phoenixHorizon", DefaultHorizon);
        northMetres = Argument("phoenixNorth", DefaultNorth);
        southMetres = Argument("phoenixSouth", DefaultSouth);
        opening = Argument("phoenixOpening", DefaultOpening);
        wobble = Argument("phoenixWobble", DefaultWobble);
        if (!(horizon > 0) || !(northMetres > horizon) || !(southMetres > horizon))
            throw new Exception("bad jet sizes: horizon " + horizon + " m, jets " + northMetres + " / " + southMetres + " m");
        Debug.Log("[PhoenixBundleBuilder] horizon " + horizon + " m, jets " + NorthUnits + " / " + SouthUnits
                  + " units, opening " + opening + ", wobble " + wobble);
    }

    static double Argument(string name, double fallback)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i + 1 < args.Length; i++)
        {
            double v;
            if (args[i] == "-" + name && double.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
        }
        return fallback;
    }

    // ---- helpers ----

    delegate float Alpha(float x, float y);       // x, y in -1..1

    static Texture2D SaveTexture(string name, int size, Alpha alpha)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float a = Mathf.Clamp01(alpha((i + 0.5f) / size * 2f - 1f, (j + 0.5f) / size * 2f - 1f));
                t.SetPixel(i, j, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        string path = Generated + "/" + name + ".png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MakeMaterial(string name, Shader shader, Texture2D texture, Color tint)
    {
        Material m = new Material(shader);
        m.SetTexture("_MainTex", texture);
        m.SetColor("_Tint", tint);
        string path = Generated + "/" + name + ".mat";
        AssetDatabase.CreateAsset(m, path);
        return AssetDatabase.LoadAssetAtPath<Material>(path);
    }

    static string SavePrefab(GameObject root, string name)
    {
        string path = Generated + "/" + name + ".prefab";
        PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return path;
    }

    static ParticleSystem Emitter(GameObject parent, string name, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.minParticleSize = 0f;
        r.maxParticleSize = 1f;            // the default of 0.5 caps a particle at half the screen
        return ps;
    }

    // The plugin moves these objects every frame; a system that pauses while "off screen" would then catch up in jumps.
    static void Steady(ParticleSystem.MainModule main)
    {
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        main.playOnAwake = true;
        main.loop = true;
        main.prewarm = true;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
    }

    // ---- the jets: plumes of glowing knots streaming out of both poles, widening and ageing from blue to violet ----

    // full width of a jet at fraction f of its length: the plugin's half-width is 0.15 * start + opening * distance
    static float JetWidth(float f, float length)
    {
        return 2f * (0.15f * StartUnits + (float)opening * (StartUnits + f * (length - StartUnits)));
    }

    // Knots overlap more the wider the jet gets, so each one gets fainter to keep the light along a line of sight even.
    static Gradient JetGradient(float length)
    {
        float spacing = length / (JetRate * JetLifetime);
        float[] at = { 0f, 0.01f, 0.04f, 0.12f, 0.3f, 0.6f, 0.9f, 1f };
        GradientAlphaKey[] alphas = new GradientAlphaKey[at.Length];
        for (int i = 0; i < at.Length; i++)
        {
            float a = Mathf.Clamp(Brightness * spacing / (JetWidth(at[i], length) * SizeFactor * Coverage), 0.004f, 0.6f);
            if (i == 0 || i == at.Length - 1) a = 0f;       // born and die invisible
            else if (at[i] >= 0.9f) a *= 0.5f;
            alphas[i] = new GradientAlphaKey(a, at[i]);
        }
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(0.65f, 0.82f, 1f), 0f), new GradientColorKey(new Color(0.85f, 0.55f, 0.98f), 1f) }, alphas);
        return g;
    }

    static ParticleSystem.MinMaxCurve ZeroCurve()
    {
        return new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(1f, 0f)));
    }

    // Sideways drift that makes a knot follow the plugin's precessing jet: its centre line is x = wobble * d * sin(turns * f).
    // Differentiated with respect to time (d = speed * t, f = t / lifetime) that is speed * wobble * (sin + f * turns * cos).
    static AnimationCurve WobbleVelocity(float sign)
    {
        const int Keys = 48;
        double turns = 2 * Math.PI * 0.9;
        Keyframe[] keys = new Keyframe[Keys];
        for (int i = 0; i < Keys; i++)
        {
            double f = i / (double)(Keys - 1);
            keys[i] = new Keyframe((float)f, (float)(sign * wobble * (Math.Sin(turns * f) + f * turns * Math.Cos(turns * f))));
        }
        AnimationCurve curve = new AnimationCurve(keys);
        for (int i = 0; i < Keys; i++) curve.SmoothTangents(i, 0f);
        return curve;
    }

    static GameObject MakeJets(Material material)
    {
        GameObject root = new GameObject("PhoenixA_Jets");
        float[] lengths = { NorthUnits, SouthUnits };
        string[] names = { "NorthJet", "SouthJet" };
        for (int k = 0; k < 2; k++)
        {
            float sign = k == 0 ? 1f : -1f;
            float length = lengths[k];
            float speed = (length - StartUnits) / JetLifetime;
            ParticleSystem ps = Emitter(root, names[k], material);
            // a particle system emits along its +Z; -90 about X turns that into +Y (north), +90 into -Y (south)
            ps.transform.localPosition = new Vector3(0f, sign * StartUnits, 0f);
            ps.transform.localEulerAngles = new Vector3(-90f * sign, 0f, 0f);

            ParticleSystem.MainModule main = ps.main;
            Steady(main);
            main.duration = JetLifetime;
            main.startLifetime = JetLifetime;
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startColor = Color.white;
            main.maxParticles = Mathf.CeilToInt(JetRate * JetLifetime * 1.3f);

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = JetRate;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = Mathf.Atan((float)opening) * Mathf.Rad2Deg;
            shape.radius = 0.15f * StartUnits;
            shape.radiusThickness = 1f;

            // size grows with the jet's width: start * curve = SizeFactor * width(f)
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            float tip = JetWidth(1f, length) * SizeFactor;
            size.size = new ParticleSystem.MinMaxCurve(tip, AnimationCurve.Linear(0f, JetWidth(0f, length) * SizeFactor / tip, 1f, 1f));

            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            // +X is sideways before and after the turn; the plugin draws the south jet mirrored (axis and side both reversed)
            velocity.x = new ParticleSystem.MinMaxCurve(speed, WobbleVelocity(sign));
            velocity.y = ZeroCurve();
            velocity.z = ZeroCurve();
            velocity.orbitalX = ZeroCurve(); velocity.orbitalY = ZeroCurve(); velocity.orbitalZ = ZeroCurve();
            velocity.orbitalOffsetX = ZeroCurve(); velocity.orbitalOffsetY = ZeroCurve(); velocity.orbitalOffsetZ = ZeroCurve();
            velocity.radial = ZeroCurve();
            velocity.speedModifier = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));

            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            color.color = JetGradient(length);
        }
        return root;
    }

    // ---- dust: sparks orbiting in the disk plane, between 4 and 40 horizon radii out ----
    static GameObject MakeDust(Material material)
    {
        GameObject root = new GameObject("PhoenixA_Dust");
        ParticleSystem ps = Emitter(root, "Dust", material);
        ps.transform.localEulerAngles = new Vector3(-90f, 0f, 0f);           // the circle ends up in the XZ plane

        ParticleSystem.MainModule main = ps.main;
        Steady(main);
        main.duration = 60f;
        main.startLifetime = 60f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
        main.startColor = Color.white;
        main.maxParticles = 1500;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 20f;

        // a thin disk: a flat circle from 4 to 40 radii, with a little scatter off the plane
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = DustOuter;
        shape.radiusThickness = 1f - DustInner / DustOuter;
        shape.arc = 360f;
        shape.randomPositionAmount = DustThickness;

        ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = 0f; velocity.y = 0f; velocity.z = 0f;
        velocity.orbitalZ = -0.12f;          // the circle lies in the system's XY plane before the -90 degree turn

        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.9f, 0.7f), 0f), new GradientColorKey(new Color(1f, 0.5f, 0.25f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.5f, 0.1f), new GradientAlphaKey(0.3f, 0.6f), new GradientAlphaKey(0f, 1f) });
        color.color = g;
        return root;
    }

    // ---- checks: simulate the prefabs and compare their particles with what the plugin draws ----

    class Snapshot
    {
        public readonly List<Vector3> Position = new List<Vector3>();   // in the prefab's own frame
        public readonly List<float> Size = new List<float>(), Alpha = new List<float>(), Age = new List<float>();
    }

    static Snapshot Simulate(GameObject instance, string child, float seconds)
    {
        ParticleSystem ps = instance.transform.Find(child).GetComponent<ParticleSystem>();
        ps.Simulate(seconds, true, true);
        ParticleSystem.Particle[] all = new ParticleSystem.Particle[ps.main.maxParticles];
        int n = ps.GetParticles(all);
        Snapshot s = new Snapshot();
        for (int i = 0; i < n; i++)
        {
            ParticleSystem.Particle p = all[i];
            s.Position.Add(ps.transform.TransformPoint(p.position));      // Local space: relative to the system, so lift it into the prefab's frame
            s.Size.Add(p.GetCurrentSize(ps));
            s.Alpha.Add(((Color)p.GetCurrentColor(ps)).a);
            s.Age.Add(1f - p.remainingLifetime / p.startLifetime);
        }
        return s;
    }

    static void Verify(string jetsPath, string dustPath)
    {
        List<string> problems = new List<string>();
        GameObject jets = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(jetsPath));
        GameObject dust = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(dustPath));
        try
        {
            VerifyJet(jets, "NorthJet", NorthUnits, 1f, problems);
            VerifyJet(jets, "SouthJet", SouthUnits, -1f, problems);
            VerifyDust(dust, problems);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(jets);
            UnityEngine.Object.DestroyImmediate(dust);
        }
        if (problems.Count > 0) throw new Exception("prefab check failed:\n  " + string.Join("\n  ", problems.ToArray()));
        Debug.Log("[PhoenixBundleBuilder] prefab checks passed");
    }

    static void VerifyJet(GameObject root, string child, float length, float sign, List<string> problems)
    {
        Snapshot s = Simulate(root, child, JetLifetime * 1.2f);
        int expected = Mathf.RoundToInt(JetRate * JetLifetime);
        if (s.Position.Count < expected * 0.6f || s.Position.Count > expected * 1.3f)
            problems.Add(child + ": " + s.Position.Count + " particles, expected about " + expected);
        if (s.Position.Count == 0) return;

        double turns = 2 * Math.PI * 0.9;
        float farthest = 0f, nearest = float.MaxValue, tipSize = 0f, youngSize = float.MaxValue;
        int onTheJet = 0, tipCount = 0;
        for (int i = 0; i < s.Position.Count; i++)
        {
            Vector3 p = s.Position[i];
            if (float.IsNaN(p.x + p.y + p.z) || float.IsInfinity(p.x + p.y + p.z)) { problems.Add(child + ": a particle is at " + p); continue; }
            float d = p.y * sign;
            farthest = Mathf.Max(farthest, d);
            nearest = Mathf.Min(nearest, d);
            // the plugin's centre line and half-width at this distance
            double f = Math.Max(0, d / length);
            double centre = sign * wobble * d * Math.Sin(turns * f);
            double half = 0.15 * StartUnits + opening * Math.Max(d, 0);
            if (Math.Abs(p.x - centre) <= 1.3 * half + 1 && Math.Abs(p.z) <= 1.3 * half + 1) onTheJet++;
            if (s.Age[i] > 0.9f) { tipSize += s.Size[i]; tipCount++; }
            if (s.Age[i] < 0.01f) youngSize = Mathf.Min(youngSize, s.Size[i]);
        }
        if (farthest < 0.85f * length || farthest > 1.05f * length)
            problems.Add(child + ": plume reaches " + farthest + " units, the jet is " + length + " long");
        if (nearest < StartUnits - 1f) problems.Add(child + ": particles start " + nearest + " units out, the jet starts at " + StartUnits);
        if (onTheJet < 0.9f * s.Position.Count)
            problems.Add(child + ": only " + onTheJet + " of " + s.Position.Count + " particles lie on the plugin's jet (side or sign of the sway is wrong)");

        float tipWidth = JetWidth(1f, length) * SizeFactor;
        if (tipCount > 0)
        {
            float mean = tipSize / tipCount;
            if (mean < 0.5f * tipWidth || mean > 1.5f * tipWidth) problems.Add(child + ": knots at the tip are " + mean + " wide, expected about " + tipWidth);
        }
        if (youngSize > 0.01f * tipWidth + 2f) problems.Add(child + ": a newborn knot is " + youngSize + " wide: it should start narrow");

        // light along a line of sight: opacity * width / spacing * coverage, in four stretches of the jet
        float spacing = length / (JetRate * JetLifetime);
        foreach (float centreAge in new[] { 0.15f, 0.35f, 0.6f, 0.8f })
        {
            float sum = 0f; int count = 0;
            for (int i = 0; i < s.Age.Count; i++)
                if (Mathf.Abs(s.Age[i] - centreAge) < 0.05f) { sum += s.Alpha[i] * s.Size[i]; count++; }
            if (count == 0) continue;
            float light = sum / count * Coverage / spacing;
            if (light < 0.03f || light > 1.2f) problems.Add(child + ": at " + centreAge + " of the length the knots add " + light + " of full light (want 0.03 to 1.2)");
        }
        Debug.Log("[PhoenixBundleBuilder] " + child + ": " + s.Position.Count + " particles, reach " + farthest + " of " + length + " units, "
                  + onTheJet + " on the jet, tip width " + (tipCount > 0 ? tipSize / tipCount : 0f));
    }

    // where each particle is, in the prefab's own frame
    static Dictionary<uint, Vector3> Places(ParticleSystem ps)
    {
        ParticleSystem.Particle[] all = new ParticleSystem.Particle[ps.main.maxParticles];
        int n = ps.GetParticles(all);
        Dictionary<uint, Vector3> places = new Dictionary<uint, Vector3>();
        for (int i = 0; i < n; i++) places[all[i].randomSeed] = ps.transform.TransformPoint(all[i].position);
        return places;
    }

    static void VerifyDust(GameObject root, List<string> problems)
    {
        Snapshot s = Simulate(root, "Dust", 70f);
        if (s.Position.Count < 600) problems.Add("Dust: only " + s.Position.Count + " particles");
        float flattest = 0f, nearest = float.MaxValue, farthest = 0f;
        foreach (Vector3 p in s.Position)
        {
            flattest = Mathf.Max(flattest, Mathf.Abs(p.y));
            float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
            nearest = Mathf.Min(nearest, r);
            farthest = Mathf.Max(farthest, r);
        }
        if (flattest > 4f * DustThickness + 1f) problems.Add("Dust: " + flattest + " units off the disk plane: it should be thin");
        if (nearest < DustInner - 1f || farthest > DustOuter + 1f)
            problems.Add("Dust: particles between " + nearest + " and " + farthest + " units out, expected " + DustInner + " to " + DustOuter);

        // the sparks circle the way the disk turns and the worlds go: backwards about +Y (tests/FlowTests.cs checks those two)
        ParticleSystem ps = root.transform.Find("Dust").GetComponent<ParticleSystem>();
        Dictionary<uint, Vector3> before = Places(ps);
        ps.Simulate(0.2f, true, false);
        int with = 0, against = 0;
        foreach (KeyValuePair<uint, Vector3> now in Places(ps))
        {
            Vector3 was;
            if (!before.TryGetValue(now.Key, out was)) continue;
            if (Vector3.Cross(was, now.Value).y < 0f) with++;
            else against++;
        }
        if (with < 500 || against > 0) problems.Add("Dust: " + against + " sparks circle against the disk, " + with + " with it");
        Debug.Log("[PhoenixBundleBuilder] Dust: " + s.Position.Count + " particles, radius " + nearest + " to " + farthest + ", at most " + flattest + " off the plane");
    }
}
