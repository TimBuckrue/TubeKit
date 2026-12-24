// A skin's overlay laid over the game's base map. The game's texture is not readable on the CPU, so both are drawn into
// a render target of the game texture's size and read back (GameTextures.Read): the overlay scaled to that size, both
// through the same kind of target, sRGB for a color map, so where the overlay is clear the bytes are the game's own. Then,
// on the CPU, each pixel's color is the game's and the overlay's mixed by the overlay's alpha, and its alpha is the
// game's, which the standard shader reads. The result is a new texture with mip maps, uncompressed (about 21 MB at 2048
// x 2048), in RETUBED's Texture Quality group when it has one, as the mods' own textures are. No shader of TubeKit's own:
// the game build has no way to compile one.
using System;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SkinMaps
    {
        /// <summary>the game's base map with the overlay laid over it by the overlay's alpha: a new texture, the caller's</summary>
        internal static Texture2D Overlay(Texture game, Texture overlay, string name)
        {
            int w = game.width, h = game.height;
            bool linear = !GameTextures.IsSrgb(game);
            var under = GameTextures.Pixels(game, w, h, linear);
            var over = GameTextures.Pixels(overlay, w, h, linear);
            Blend(under, over);
            var tex = Make(w, h, linear, name);
            tex.SetPixels32(under);
            tex.wrapMode = game.wrapMode;
            tex.filterMode = game.filterMode;
            tex.anisoLevel = Mathf.Max(game.anisoLevel, 1);
            tex.Apply(true, true);
            return tex;
        }

        /// <summary>in place: under's color mixed with over's by over's alpha, under's alpha kept</summary>
        internal static void Blend(Color32[] under, Color32[] over)
        {
            int n = Math.Min(under.Length, over.Length);
            for (int i = 0; i < n; i++)
            {
                var o = over[i];
                int a = o.a;
                if (a == 0) continue;
                var u = under[i];
                if (a == 255) { under[i] = new Color32(o.r, o.g, o.b, u.a); continue; }
                int b = 255 - a;
                under[i] = new Color32((byte)((u.r * b + o.r * a + 127) / 255), (byte)((u.g * b + o.g * a + 127) / 255), (byte)((u.b * b + o.b * a + 127) / 255), u.a);
            }
        }

        static Texture2D Make(int w, int h, bool linear, string name)
        {
            if (ImportUnity.HasWorldGroup)
            {
                try
                {
                    return new Texture2D(w, h, TextureFormat.RGBA32, -1, linear, false, new MipmapLimitDescriptor(true, ImportUnity.WorldGroup)) { name = name };
                }
                catch (Exception) { }
            }
            return new Texture2D(w, h, TextureFormat.RGBA32, true, linear) { name = name };
        }
    }
}
