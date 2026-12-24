using System;
using System.Reflection;
using UnityEngine;

// Singularity takes its own picture of the sky, for its lenses to bend: it paints the six sides of the game's sky with the
// block the game keeps their colour in, set to white, and photographs them. The 2012 game keeps only a colour there. The
// Unity 6 build also writes each side's picture into that block, one side after another, so it is left holding the last
// one, and Singularity's copy showed that one picture on all six sides: square patches inside a wormhole and a dark ball
// round every lens. Emptied first, the block leaves each side its own picture. The game fills it again the next frame.
namespace PhoenixSky
{
    static class LensSky
    {
        static FieldInfo block;

        public static void Hook()
        {
            Type singularity = Patches.Class("Singularity.Singularity");
            if (singularity == null) throw new Exception("another kind of Singularity");
            block = Patches.Field(typeof(GalaxyCubeControl), "mpb", typeof(MaterialPropertyBlock));
            Patches.Before(Patches.Method(singularity, "SetupCubemap", 0), typeof(LensSky), "OwnPictures");
            Debug.Log("[PhoenixSky] Singularity's copy of the sky keeps each side its own picture");
        }

        static void OwnPictures()
        {
            GalaxyCubeControl sky = GalaxyCubeControl.Instance;
            MaterialPropertyBlock shared = sky == null ? null : block.GetValue(sky) as MaterialPropertyBlock;
            if (shared != null) shared.Clear();
        }
    }
}
