using System;
using System.IO;
using UnityEngine;

namespace PhoenixSky
{
    // Small textures made in memory from SkyTextures' shapes, plus the disk strip from the pack's texture folder.
    internal static class SkyArt
    {
        public static Texture2D Make(int width, int height, TextureWrapMode wrap, Func<float, float, float> alpha, bool mipmaps = false)
        {
            Texture2D t = new Texture2D(width, height, TextureFormat.RGBA32, mipmaps);
            Color32[] pixels = new Color32[width * height];
            for (int j = 0; j < height; j++)
                for (int i = 0; i < width; i++)
                {
                    float a = Mathf.Clamp01(alpha((i + 0.5f) / width, (j + 0.5f) / height));
                    pixels[j * width + i] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            t.SetPixels32(pixels);
            t.wrapMode = wrap;
            if (mipmaps)
            {
                // fine detail needs smaller copies of itself, or it crawls and sparkles when drawn small
                t.filterMode = FilterMode.Trilinear;
                t.anisoLevel = 8;
            }
            t.Apply(mipmaps, true);
            return t;
        }

        // across (u) a jet's texture stops at its edges; along it (v) it repeats
        static Texture2D Along(Func<float, float, float> alpha)
        {
            Texture2D t = Make(128, 512, TextureWrapMode.Repeat, alpha, true);
            t.wrapModeU = TextureWrapMode.Clamp;
            return t;
        }

        public static Texture2D White()
        {
            return Make(4, 4, TextureWrapMode.Clamp, delegate { return 1f; });
        }

        public static Texture2D Glow() { return Make(128, 128, TextureWrapMode.Clamp, SkyTextures.Glow); }
        // points of light and the far galaxy
        public static Texture2D Point() { return Make(32, 32, TextureWrapMode.Clamp, SkyTextures.Point, true); }
        public static Texture2D Galaxy() { return Make(512, 512, TextureWrapMode.Clamp, SkyTextures.Galaxy, true); }
        // corona textures repeat both ways: they slide round the star and outwards from it
        public static Texture2D Rays() { return Make(256, 256, TextureWrapMode.Repeat, SkyTextures.Rays, true); }
        public static Texture2D Wisp() { return Make(256, 256, TextureWrapMode.Repeat, SkyTextures.Wisp, true); }
        // blown-off gas: a band of fine threads that repeats along its length, and a ragged cloud
        public static Texture2D Fibre()
        {
            Texture2D t = Make(512, 256, TextureWrapMode.Repeat, SkyTextures.Fibre, true);
            t.wrapModeV = TextureWrapMode.Clamp;
            return t;
        }
        public static Texture2D Puff() { return Make(128, 128, TextureWrapMode.Clamp, SkyTextures.Puff, true); }
        // a bow shock's thin shell: only how squarely it is seen counts, so the picture is a strip
        public static Texture2D Shell() { return Make(512, 4, TextureWrapMode.Clamp, SkyTextures.Shell, true); }
        // the pieces of a lens flare
        public static Texture2D Burst() { return Make(384, 384, TextureWrapMode.Clamp, SkyTextures.Burst, true); }
        public static Texture2D Needle() { return Make(256, 64, TextureWrapMode.Clamp, SkyTextures.Needle, true); }
        public static Texture2D Hex() { return Make(128, 128, TextureWrapMode.Clamp, SkyTextures.Hex, true); }
        public static Texture2D Disc() { return Make(128, 128, TextureWrapMode.Clamp, SkyTextures.Disc, true); }
        public static Texture2D RingGhost() { return Make(256, 256, TextureWrapMode.Clamp, SkyTextures.RingGhost, true); }
        // thin spikes drawn small: without smaller copies they crawl and sparkle
        public static Texture2D Star() { return Make(256, 256, TextureWrapMode.Clamp, SkyTextures.Star, true); }
        public static Texture2D Beam() { return Along(SkyTextures.Beam); }
        public static Texture2D Sheath() { return Along(SkyTextures.Sheath); }
        public static Texture2D Lobe() { return Make(128, 128, TextureWrapMode.Clamp, SkyTextures.Lobe); }
        public static Texture2D JetLobe() { return Make(256, 256, TextureWrapMode.Clamp, SkyTextures.JetLobe, true); }

        // a star's grain, wrapped once round its ball (made by texgen)
        public static Texture2D Surface(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[PhoenixSky] star texture missing: " + path);
                return White();
            }
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, true);
            ImageConversion.LoadImage(t, File.ReadAllBytes(path), true);
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return t;
        }

        // the creeping network is added on to the face: without its picture it must add nothing, not wash the star out
        public static Texture2D Network(string path)
        {
            if (File.Exists(path)) return Surface(path);
            Debug.LogWarning("[PhoenixSky] star texture missing: " + path);
            return Make(4, 4, TextureWrapMode.Clamp, delegate { return 0f; });
        }

        public static Texture2D Disk(string path)
        {
            if (!File.Exists(path))
            {
                Debug.LogWarning("[PhoenixSky] disk texture missing: " + path);
                return White();
            }
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            ImageConversion.LoadImage(t, File.ReadAllBytes(path), true);
            t.wrapModeU = TextureWrapMode.Repeat;
            t.wrapModeV = TextureWrapMode.Clamp;
            // seen nearly edge-on more often than not: without this the streaks smear into a flat band
            t.filterMode = FilterMode.Trilinear;
            t.anisoLevel = 8;
            return t;
        }
    }
}
