using System;
using System.Reflection;
using UnityEngine;

// Singularity draws the picture a wormhole shows by drawing the picture that one shows as well, and so on for as long as
// gates lead on: with this pack's rings, up to nine pictures redrawn every frame beside one gate, over a hundred megabytes
// each. What is seen from where you are is the gate's own and the one it looks out of; the rest belong to places other
// worlds away. This stops it after those two, for this pack's gates only (SkyGate.MapsWanted then keeps no others).
namespace PhoenixSky
{
    static class LensViews
    {
        static readonly ViewDepth depth = new ViewDepth();
        static FieldInfo owner, lensName;

        // true once the patch is in: pictures further round a ring are not drawn any more, and may be let go (LensMemory)
        public static bool OneDeep;

        public static void Hook()
        {
            Type lens = Patches.Class("Singularity.SingularityObject"), cube = Patches.Class("Singularity.SingularityCenteredCubeMap");
            if (lens == null || cube == null) throw new Exception("another kind of Singularity");
            lensName = Patches.Field(lens, "name", typeof(string));
            owner = Patches.Field(cube, "parentSingularity", lens);
            // the large method that draws, not the small one that goes on to the next: that one may be built into its caller
            MethodInfo draw = Patches.Method(cube, "UpdateCubeMapAndScreenBuffer", 0);
            // the finalizer first: alone it does nothing, while the prefix alone would stop every picture after two
            Patches.Finally(draw, typeof(LensViews), "Drawn");
            Patches.Before(draw, typeof(LensViews), "Draw");
            OneDeep = true;
            Debug.Log("[PhoenixSky] beside a wormhole only its own picture and the one it looks out of are drawn");
        }

        // false: leave this picture as it is
        static bool Draw(object __instance, out bool __state)
        {
            object lens = owner.GetValue(__instance);
            string name = lens == null ? null : lensName.GetValue(lens) as string;
            __state = depth.Enter(name != null && name.StartsWith("PHA_", StringComparison.Ordinal));
            return __state;
        }

        // run however the drawing went, even if it threw
        static void Drawn(bool __state)
        {
            if (__state) depth.Leave();
        }
    }
}
