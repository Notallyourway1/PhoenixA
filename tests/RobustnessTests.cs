using System;
using System.Collections.Generic;
using System.IO;
using PhoenixSky;

// Behaviour that is easy to break without anyone noticing: state left over between frames, and what happens after errors.
public static class RobustnessTests
{
    public static void AFailedFrameIsForgivenButAStreakStopsTheSky()
    {
        ErrorStreak s = new ErrorStreak(5);
        for (int i = 0; i < 4; i++) Check.True(s.Failed(), "failure " + (i + 1) + " of 5 is forgiven");
        s.Succeeded();
        Check.True(s.Run == 0, "a good frame clears the streak");
        for (int i = 0; i < 4; i++) Check.True(s.Failed(), "the count starts again after a good frame");
        Check.True(!s.Failed(), "the fifth failure in a row stops it");
        Check.True(s.Run == 5, "run is 5, got " + s.Run);
    }

    // A star's glow and glint must sit on the ball the game draws. Seen in a recording: the halo, placed from the body's
    // world position, floated away from the ball and grew as the camera zoomed.
    public static void StarGlowsArePlacedOnTheDrawnBall()
    {
        Vec3d rel = SkyMath.FromCamera(new Vec3d(10, 20, 30), new Vec3d(10, 20, 0), 6000);
        Check.Near(rel.x, 0, 1e-9);
        Check.Near(rel.y, 0, 1e-9);
        Check.Near(rel.z, 180000, 1e-9);
        string code = File.ReadAllText(Path.Combine(TestPaths.Root, "src", "plugin", "PhoenixSky.cs"));
        Check.True(code.Contains("Vec3d rel = Seen(s, cam, camWorld);"), "star sprites are placed from the drawn object");
        Check.True(code.Contains("Vec3d toBody = Seen(body, cam, camWorld);"), "so is everything round the black hole");
        Check.True(code.Contains("b.scaledBody.transform.position"), "the drawn object is the body's scaled version");
    }

    // The status line is for lining a recording up with KSP.log; written every few seconds for ever it buries the log.
    public static void TheStatusLineIsWrittenOnChangeAndRarelyOtherwise()
    {
        Check.True(!SkyMath.StatusDue(103, 100, true), "not within five seconds of the last");
        Check.True(SkyMath.StatusDue(106, 100, true), "when something changed");
        Check.True(!SkyMath.StatusDue(130, 100, false), "not for half a minute of the same");
        Check.True(SkyMath.StatusDue(161, 100, false), "once a minute regardless");
        Check.True(SkyMath.StatusDue(0.5, double.NegativeInfinity, true), "the first one");
    }

    // A length or distance of zero in Sky.cfg would divide by it: such a value is ignored. A brightness of zero is fine.
    public static void SettingsThatCannotBeZeroKeepTheirDefaults()
    {
        Check.Near(SkyMath.Setting("0", 3e20, true), 3e20, 1);
        Check.Near(SkyMath.Setting("-5", 2, true), 2, 0);
        Check.Near(SkyMath.Setting("0", 1, false), 0, 0);
        Check.Near(SkyMath.Setting(" 2.5e13 ", 1, true), 2.5e13, 1);
        Check.Near(SkyMath.Setting("Infinity", 7, true), 7, 0);
        Check.Near(SkyMath.Setting("NaN", 7, false), 7, 0);
        Check.Near(SkyMath.Setting("pink", 7, false), 7, 0);
        Check.Near(SkyMath.Setting(null, 7, false), 7, 0);
    }

    public static void OnlyOurOwnPrefabsAreMoved()
    {
        foreach (string ours in new[] { "PhoenixA_Jets", "PhoenixA_Jets(Clone)", "PhoenixA_Dust", "PhoenixA_Dust(Clone)" })
            Check.True(SkyMath.IsDecoratorPrefab(ours), ours + " is ours");
        foreach (string other in new[] { "PhoenixA_atmosphere", "PhoenixA", "PhoenixA_", "PhoenixA_Jets2", "phoenixa_jets", "Singularity", "", null })
            Check.True(!SkyMath.IsDecoratorPrefab(other), (other ?? "null") + " is somebody else's");
    }

    // A prefab is real 3D and the far plane cuts it with a straight edge. It must be shown whole from outside the nucleus
    // (where it is meant to be seen) and gone before it is cut badly inside it.
    public static void PrefabsFadeBeforeTheFarPlaneCutsThem()
    {
        const double Unit = 2.954e13, North = 4.011e19, South = 6.171e19, Far = 1e9, Proxy = 0.9 * 0.85 * Far;
        double jets = SkyMath.DecoratorExtent("PhoenixA_Jets(Clone)", Unit, North, South);
        double dust = SkyMath.DecoratorExtent("PhoenixA_Dust", Unit, North, South);
        Check.Near(jets, South / Unit, 1);
        Check.True(dust >= 40 && dust <= 45, "dust reaches about 40 units");
        Check.True(SkyMath.DecoratorExtent("PhoenixA_Other", Unit, North, South) == 0, "unknown prefab has no extent");

        double[] distances = { 3e20, 3e19, 3e18, 3e17, 1e17, 1e16, 1e15, 1e14 };
        double lastJets = 2, lastDust = 2;
        foreach (double drawn in distances)
        {
            double scale = SkyMath.DecoratorScale(Proxy, drawn, Unit);
            double j = SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, scale, jets, Far));
            double d = SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, scale, dust, Far));
            Check.True(j <= lastJets + 1e-9 && d <= lastDust + 1e-9, "closer never makes a prefab more visible, at " + drawn);
            lastJets = j; lastDust = d;
        }
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 3e20, Unit), jets, Far)) == 1.0, "jets whole from far away");
        // 3e20 m is the sky's far-view distance: scale 75 scaled units per unit, a 2e6-unit jet reaches 1.6e8 of the 2.2e8 to spare
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 3e20, Unit), jets, Far)) == 1.0, "jets whole at the far-view distance");
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 3e19, Unit), jets, Far)) == 0.0, "jets gone as soon as the camera is much nearer");
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 1e16, Unit), jets, Far)) == 0.0, "jets gone deep inside the nucleus");
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 3e16, Unit), dust, Far)) == 1.0, "dust ring whole at 3e16 m");
        Check.True(SkyMath.DecoratorOpacity(SkyMath.DecoratorFit(Proxy, SkyMath.DecoratorScale(Proxy, 1e14, Unit), dust, Far)) == 0.0, "dust gone right beside the hole");
        Check.True(SkyMath.DecoratorFit(Far, 1, 10, Far) == 0 && SkyMath.DecoratorFit(Proxy, 0, 10, Far) == 0, "degenerate input gives nothing");
    }

    // StellarEffects draws a real raymarched disk for Phoenix A when it is installed: the stand-in must not draw a second.
    public static void TheStandInStepsAsideForAnotherRenderer()
    {
        Check.True(SkyMath.StandInWanted("auto", true, false), "auto: stands in when needed and nothing else draws the hole");
        Check.True(!SkyMath.StandInWanted("auto", true, true), "auto: yields to another renderer");
        Check.True(!SkyMath.StandInWanted("auto", false, false), "auto: nothing to stand in for");
        Check.True(SkyMath.StandInWanted("always", false, true), "always: drawn whatever else there is");
        Check.True(!SkyMath.StandInWanted("never", true, false), "never: not drawn");
        Check.True(SkyMath.StandInWanted(null, true, false) && SkyMath.StandInWanted("nonsense", true, false), "unknown setting behaves as auto");
    }

    // When StellarEffects draws the disk, the plugin's dust sparks (part of its own stand-in disk) stay off.
    public static void DustSparksGoWhenAnotherDiskIsDrawn()
    {
        foreach (string dust in new[] { "PhoenixA_Dust", "PhoenixA_Dust(Clone)" })
        {
            Check.True(SkyMath.DecoratorShown(dust, false), dust + " shows with the plugin's own disk");
            Check.True(!SkyMath.DecoratorShown(dust, true), dust + " is off when another renderer draws the disk");
        }
        foreach (string jets in new[] { "PhoenixA_Jets", "PhoenixA_Jets(Clone)" })
            Check.True(SkyMath.DecoratorShown(jets, true) && SkyMath.DecoratorShown(jets, false), jets + " always show: the jets are the plugin's");
    }

    static Vec3d Sight { get { return new Vec3d(0.72776, -0.67816, 0.10228).Normalized; } }
    static Vec3d Axis { get { return SkyMath.JetAxis(Sight, new Vec3d(0, 1, 0)); } }
    static Vec3d Side { get { return Vec3d.Cross(Axis, Sight).Normalized; } }

    static List<Vec3d> Draw(SkyShapes shapes, double seconds)
    {
        RecordingMesh[] meshes;
        SkyLayers l = ShapeTests.Layers(out meshes);
        Vec3d hole = new Vec3d(3e15, -1e15, 2e15);
        Vec3d toward = hole.Normalized;
        shapes.Galaxy(l, hole, Axis, Side, 1f);
        shapes.Filaments(l, hole, Axis, Side, Sight, 1f);
        shapes.Jets(l, hole, toward, Axis, Side, seconds, 1f);
        shapes.Core(l, hole, Axis, hole.Length, 1f);
        shapes.StandIn(l, hole, toward, Axis, Side, seconds, 1f);
        List<Vec3d> all = new List<Vec3d>();
        foreach (RecordingMesh m in meshes) all.AddRange(m.Positions);
        return all;
    }

    // The jet strands reuse their work arrays between frames: nothing from an earlier frame may show in a later one.
    public static void DrawingAgainGivesTheSameShapeWhateverCameBefore()
    {
        SkyShapes shapes = new SkyShapes(new SkyLook());
        List<Vec3d> first = Draw(shapes, 12.5);
        Draw(shapes, 40.0);                                    // a different moment in between
        List<Vec3d> again = Draw(shapes, 12.5);
        Check.True(first.Count == again.Count && first.Count > 500, "same vertex count, got " + first.Count + " and " + again.Count);
        for (int i = 0; i < first.Count; i++)
            Check.True(first[i].x == again[i].x && first[i].y == again[i].y && first[i].z == again[i].z, "vertex " + i + " is unchanged");
    }

    public static void TwoShapeObjectsDoNotShareWorkArrays()
    {
        SkyShapes a = new SkyShapes(new SkyLook()), b = new SkyShapes(new SkyLook());
        List<Vec3d> one = Draw(a, 7.0);
        Draw(b, 50.0);
        List<Vec3d> two = Draw(a, 7.0);
        for (int i = 0; i < one.Count; i++) Check.True(one[i].x == two[i].x && one[i].y == two[i].y, "vertex " + i + " is unchanged");
    }
}
