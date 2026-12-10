using System;
using PhoenixSky;
using UnityEditor;
using UnityEngine;

// The little of KSP's CelestialBody that DecoratorAnchor looks at.
public class CelestialBody
{
    public GameObject scaledBody;
    public string bodyName;
}

// Runs the plugin's own DecoratorAnchor in a real engine, with Phoenix A as far off as the game has it.
// A prefab must end up where it was put, and stay there from one frame to the next. See ..\check-placement.ps1
public static class PlacementCheck
{
    const double ProxyDistance = 7.65e8, FarClip = 1e9, Drawn = 3e20, Unit = 2.954e13, North = 4.011e19, South = 6.171e19;
    const double PixelsPerRadian = 935;                  // 1080p, 60 degree view

    public static void Run()
    {
        double worst = 0, jump = 0, size = 0;
        // the body's distance in scaled units: from Kerbin, and from the far side of the Kerbol system
        foreach (float far in new[] { 5e14f, 1.5e15f })
            Measure(far, ref worst, ref jump, ref size);
        bool ok = worst < 0.5 && jump < 0.5 && size < 0.001;
        Debug.Log(string.Format("PLACEMENT {0}: off by up to {1:F3} px, jumps up to {2:F3} px a frame, size wrong by up to {3:P2}",
                                ok ? "OK" : "WRONG", worst, jump, size));
        EditorApplication.Exit(ok ? 0 : 1);
    }

    static void Measure(float far, ref double worst, ref double jump, ref double size)
    {
        System.Random rng = new System.Random(7);
        Vec3d toward = new Vec3d(0.72776, -0.67816, 0.10228).Normalized;
        Vec3d axis = SkyMath.JetAxis(toward, new Vec3d(0, 1, 0)), side = Vec3d.Cross(axis, toward).Normalized;
        Vector3 forward = new Vector3((float)toward.x, (float)toward.y, (float)toward.z);

        GameObject scaled = new GameObject("PhoenixA scaled body");
        scaled.transform.position = forward * far;
        GameObject prefab = new GameObject("PhoenixA_Jets(Clone)");      // as ScaledDecorator hangs it
        prefab.transform.SetParent(scaled.transform, false);
        new GameObject("NorthJet", typeof(ParticleSystem)).transform.SetParent(prefab.transform, false);

        DecoratorAnchor anchor = new DecoratorAnchor();
        anchor.Scan(new CelestialBody { scaledBody = scaled, bodyName = "PhoenixA" });
        if (anchor.Count != 1) throw new Exception("the prefab was not found: " + anchor.Count);

        Vector3 wanted = forward * (float)ProxyDistance, last = Vector3.zero;
        double scale = SkyMath.DecoratorScale(ProxyDistance, Drawn, Unit);
        for (int frame = 0; frame < 300; frame++)
        {
            // the body creeps and turns a little every frame, as it does in the map views
            Vector3 creep = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()) * (far * 1e-6f);
            scaled.transform.position = forward * far + creep;
            scaled.transform.rotation = Quaternion.Euler(0, 37 + frame * 0.01f, 0);
            anchor.Place(Vector3.zero, toward, ProxyDistance, Drawn, Unit, axis, side, 9, FarClip, North, South, false);

            Vector3 got = prefab.transform.position;
            worst = Math.Max(worst, (got - wanted).magnitude / ProxyDistance * PixelsPerRadian);
            size = Math.Max(size, Math.Abs(prefab.transform.lossyScale.x / scale - 1));
            if (frame > 0) jump = Math.Max(jump, (got - last).magnitude / ProxyDistance * PixelsPerRadian);
            last = got;
            if (!prefab.activeInHierarchy) throw new Exception("the prefab is switched off at frame " + frame);
        }
        UnityEngine.Object.DestroyImmediate(scaled);
        if (prefab != null) UnityEngine.Object.DestroyImmediate(prefab);
    }
}
