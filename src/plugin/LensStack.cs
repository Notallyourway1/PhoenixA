using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

// Singularity lists the lenses it is about to draw, one over another and farthest first, by each one's distance from the
// camera as a single-precision number, and the list takes each distance once. Very far away two lenses come to the same
// number, adding the second throws, and it is left out of the frame: one error in the log for it every frame, tens of
// thousands in minutes. Such a one is given the next number up instead. Every mod's lenses, and only when two collide.
namespace PhoenixSky
{
    static class LensStack
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static FieldInfo current, listed, wanted;
        static ConstructorInfo pair;

        public static void Hook()
        {
            Type stack = Patches.Class("Singularity.StackedLensingRenderer"), made = Patches.Class("Singularity.RendererMaterialPair");
            if (stack == null || made == null) throw new Exception("another kind of Singularity");
            current = Patches.Field(stack, "lensingRenderer", stack);
            listed = Patches.Field(stack, "renderersAdded", typeof(IDictionary));
            wanted = Patches.Field(stack, "renderingEnabled", typeof(bool));
            pair = made.GetConstructor(Any, null, new[] { typeof(MeshRenderer), typeof(Material) }, null);
            if (pair == null) throw new Exception("no way to make its list entry");
            Patches.Before(Patches.Method(stack, "RenderForThisFrame", 2), typeof(LensStack), "Add");
        }

        // true: Singularity's own method runs, as it does for all but a lens whose distance is already listed
        static bool Add(MeshRenderer __0, Material __1)
        {
            object stack = current.GetValue(null);
            if (stack == null || __0 == null || ScaledCamera.Instance == null) return true;
            IDictionary list = listed.GetValue(stack) as IDictionary;
            if (list == null) return true;
            float away = (__0.gameObject.transform.position - ScaledCamera.Instance.cam.transform.position).magnitude;
            if (!list.Contains(away)) return true;
            float free = SkyGate.FreeDistance(away, list);
            if (list.Contains(free)) return true;
            list.Add(free, pair.Invoke(new object[] { __0, __1 }));
            wanted.SetValue(stack, true);
            return false;
        }
    }
}
