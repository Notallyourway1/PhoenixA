using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace PhoenixSky
{
    // StellarEffects' black hole once more, for a picture that its own drawing is not in (LensSight). Its renderer is asked to
    // do a frame's work with a list of just this one hole and a buffer of ours in place of its own, which it has back at once.
    internal class StellarHole
    {
        static readonly object Yes = true;

        readonly Type renderer;
        readonly FieldInfo holes, buffer, attached, failed, target;
        readonly MethodInfo build;
        readonly IList only;
        Component found;
        Action run;
        bool broken;

        public StellarHole()
        {
            Type hole = Patches.Class("StellarEffects.Blackholes.BlackHoleDefinition");
            renderer = Patches.Class("StellarEffects.Blackholes.BlackHoleRenderer");
            if (renderer == null || hole == null) throw new Exception("another kind of StellarEffects");
            holes = Patches.Field(renderer, "Holes", typeof(IList));
            buffer = Patches.Field(renderer, "commandBuffer", typeof(CommandBuffer));
            attached = Patches.Field(renderer, "isAttached", typeof(bool));
            failed = Patches.Field(renderer, "hasFailed", typeof(bool));
            target = Patches.Field(hole, "Target", typeof(CelestialBody));
            build = Patches.Method(renderer, "Build", 0);
            only = (IList)Activator.CreateInstance(holes.FieldType);
        }

        // Paints that body's hole as this camera sees it into the buffer, which is emptied first. False: there is none to see.
        public bool Paint(Camera scaled, CelestialBody body, CommandBuffer into)
        {
            into.Clear();
            if (broken || body == null) return false;
            try
            {
                if (found == null)
                {
                    found = scaled.GetComponent(renderer);
                    if (found == null) return false;
                    run = (Action)Delegate.CreateDelegate(typeof(Action), found, build);
                }
                IList theirs = holes.GetValue(found) as IList;
                if (theirs == null || (bool)failed.GetValue(found)) return false;
                object hole = null;
                for (int i = 0; i < theirs.Count && hole == null; i++)
                    if (theirs[i] != null && ReferenceEquals(target.GetValue(theirs[i]), body)) hole = theirs[i];
                if (hole == null) return false;
                if (only.Count != 1 || !ReferenceEquals(only[0], hole))
                {
                    only.Clear();
                    only.Add(hole);
                }
                object own = buffer.GetValue(found), hangs = attached.GetValue(found);
                try
                {
                    holes.SetValue(found, only);
                    buffer.SetValue(found, into);
                    attached.SetValue(found, Yes);      // or it would hang our buffer on the game's camera
                    run();
                }
                finally
                {
                    holes.SetValue(found, theirs);
                    buffer.SetValue(found, own);
                    attached.SetValue(found, hangs);
                }
                return into.sizeInBytes > 0;
            }
            catch (Exception e)
            {
                broken = true;
                into.Clear();
                Debug.LogWarning("[PhoenixSky] left as it is: no black hole in what a wormhole's lens shows (" + e.Message + ")");
                return false;
            }
        }
    }
}
