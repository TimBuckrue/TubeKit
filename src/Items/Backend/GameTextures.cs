// Textures the CPU cannot read, read anyway, and materials copied with some maps replaced. The game's textures are not
// readable by code, so a texture is drawn into a temporary render target of the size asked for and read back: a color
// map through an sRGB target, so the pixels hold the bytes the texture holds, a linear map through a linear one. The hand
// sheet's PNGs (HandTextures), the skin sheet's PNGs, and a skin's overlay (SkinMaps) read through here. A material copy
// with a skin's maps and values is made the same way for a glove (GloveTemplates) and a skin on a game item (SkinApply).
using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace TubeKit.Backend
{
    internal static class GameTextures
    {
        /// <summary>the material properties a skin sets, the game's standard shader's</summary>
        internal const string BaseMap = "_BaseMap", NormalMap = "_BumpMap", PackedMap = "_PbrMap", Tint = "_BaseColor", NormalScale = "_BumpScale", NormalKeyword = "_NORMALMAP";
        /// <summary>
        /// the tint map mode of the game's colorway gloves: the shader's keyword and the float of the same name that switches
        /// it. With it on, the colors come from a tint map and the base map is a blank under them, so a base map that is
        /// the whole color turns it off
        /// </summary>
        internal const string TintMapMode = "_USERGBTINTMAP";

        /// <summary>true when the texture holds sRGB colors (a color map), false for a linear one</summary>
        internal static bool IsSrgb(Texture t)
        {
            try { return GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat); }
            catch (Exception) { return true; }
        }

        /// <summary>
        /// the texture drawn at w x h into a readable RGBA32 texture of the caller's, which destroys it. linear: through
        /// a linear target (a normal or packed map), else an sRGB one (a color map). Throws when the graphics card refuses
        /// </summary>
        internal static Texture2D Read(Texture t, int w, int h, bool linear)
        {
            RenderTexture rt = null;
            var prev = RenderTexture.active;
            Texture2D tex = null;
            try
            {
                rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false, linear);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                var done = tex;
                tex = null;
                return done;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>the texture's pixels at w x h, rows bottom first, as Read gives them</summary>
        internal static Color32[] Pixels(Texture t, int w, int h, bool linear)
        {
            var tex = Read(t, w, h, linear);
            try { return tex.GetPixels32(); }
            finally { UnityEngine.Object.Destroy(tex); }
        }

        /// <summary>
        /// a copy of the material with only these maps and values replaced (null keeps the template's). wholeBase: the base
        /// map is the whole color, so a colorway's tint map mode is turned off
        /// </summary>
        internal static Material CopyWith(Material template, string name, Texture baseMap, Texture normal, Texture packed, float[] color, float? normalScale, bool wholeBase)
        {
            var m = new Material(template) { name = name };
            if (baseMap != null && m.HasProperty(BaseMap)) m.SetTexture(BaseMap, baseMap);
            if (baseMap != null && wholeBase)
            {
                if (m.HasProperty(TintMapMode)) m.SetFloat(TintMapMode, 0f);
                m.DisableKeyword(TintMapMode);
            }
            if (normal != null && m.HasProperty(NormalMap))
            {
                m.SetTexture(NormalMap, normal);
                m.EnableKeyword(NormalKeyword);
            }
            if (packed != null && m.HasProperty(PackedMap)) m.SetTexture(PackedMap, packed);
            if (color != null && m.HasProperty(Tint)) m.SetColor(Tint, new Color(color[0], color[1], color[2], color.Length > 3 ? color[3] : 1f));
            if (normalScale.HasValue && m.HasProperty(NormalScale)) m.SetFloat(NormalScale, normalScale.Value);
            return m;
        }
    }
}
