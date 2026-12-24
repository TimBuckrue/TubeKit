// The level feature "lighting": what TubeKit for Unity reads of a bake made in the Lighting window, and the settings a
// bake must have for the game. The game reads lightmaps as full HDR in linear light, so each color map is drawn into
// half floats (exact with the High Quality encoding) and compressed by Unity's BC6H encoder. A direction map is drawn as
// it is stored (linear) and compressed to BC7. Rows stay as Unity holds a texture's (bottom row first), the order the
// game loads a texture file in.
//
// The project settings are read through Unity's public API where it has one, and through reflection only for the two
// it keeps internal (the lightmap encoding of a platform, and URP's light probe system): when Unity changes those, the
// check says so in its own words instead of throwing.
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal static class LightingBake
    {
        internal const int BC7 = 25;

        /// <summary>the lighting settings of the active scene, or null when it has none of its own</summary>
        internal static LightingSettings Settings()
        {
            try { return Lightmapping.TryGetLightingSettings(out var s) ? s : null; }
            catch (Exception) { return null; }
        }

        /// <summary>true when a color map holds full HDR: the High Quality encoding gives BC6H or half floats</summary>
        internal static bool FullHdr(Texture2D t) =>
            t != null && (t.format == TextureFormat.BC6H || t.format == TextureFormat.RGBAHalf || t.format == TextureFormat.RGBAFloat);

        /// <summary>a texture's pixels drawn into floats as Unity samples them, rows bottom first (RGBA, 4 floats a pixel). Null with why</summary>
        internal static float[] Read(Texture src, bool hdr, out string why)
        {
            why = null;
            int w = src.width, h = src.height;
            var rt = RenderTexture.GetTemporary(w, h, 0, hdr ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var tex = new Texture2D(w, h, TextureFormat.RGBAFloat, false, true);
            var was = RenderTexture.active;
            try
            {
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                var px = tex.GetPixels();
                var a = new float[w * h * 4];
                for (int i = 0; i < px.Length; i++)
                {
                    a[4 * i] = px[i].r; a[4 * i + 1] = px[i].g; a[4 * i + 2] = px[i].b; a[4 * i + 3] = px[i].a;
                }
                return a;
            }
            catch (Exception e)
            {
                why = "Unity could not read it (" + e.Message.TrimEnd('.') + ")";
                return null;
            }
            finally
            {
                RenderTexture.active = was;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }

        /// <summary>a lightmap's color map as TubeKit's texture file: BC6H, linear, no mips. Null with why</summary>
        internal static byte[] ColorFile(Texture2D map, out string why)
        {
            var px = Read(map, true, out why);
            if (px == null) return null;
            for (int i = 0; i < px.Length; i++)
                if (float.IsNaN(px[i]) || px[i] < 0f) px[i] = 0f;
            int w = Up4(map.width), h = Up4(map.height);
            if (w != map.width || h != map.height) { why = "it is " + map.width + " x " + map.height + ", not a multiple of 4 on a side"; return null; }
            var data = LightingSky.Encode(px, w, h, out why);
            return data == null ? null : TextureBytes.Pack(LightingSky.BC6H, w, h, 1, data, true);
        }

        /// <summary>a lightmap's direction map as TubeKit's texture file: BC7, linear, no mips. Null with why</summary>
        internal static byte[] DirectionFile(Texture2D map, out string why)
        {
            var px = Read(map, false, out why);
            if (px == null) return null;
            int w = map.width, h = map.height;
            if (w % 4 != 0 || h % 4 != 0) { why = "it is " + w + " x " + h + ", not a multiple of 4 on a side"; return null; }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            try
            {
                var bytes = new byte[w * h * 4];
                for (int i = 0; i < bytes.Length; i++) bytes[i] = (byte)Mathf.Clamp(Mathf.RoundToInt(px[i] * 255f), 0, 255);
                tex.SetPixelData(bytes, 0);
                tex.Apply(false, false);
                EditorUtility.CompressTexture(tex, TextureFormat.BC7, TextureCompressionQuality.Best);
                if (tex.format != TextureFormat.BC7) { why = "Unity could not compress it to BC7"; return null; }
                return TextureBytes.Pack(BC7, w, h, 1, tex.GetRawTextureData(), true);
            }
            catch (Exception e)
            {
                why = "Unity could not compress it (" + e.Message.TrimEnd('.') + ")";
                return null;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static int Up4(int n) => (n + 3) / 4 * 4;

        /// <summary>the bytes a color map takes in the game: BC6H, one byte a pixel</summary>
        internal static long ColorBytes(int w, int h) => (long)Up4(w) * Up4(h);

        // ---------------------------------------------------------------------------------------------- settings

        /// <summary>sets the High Quality lightmap encoding for Windows. False when Unity has no way to</summary>
        internal static bool SetHighQualityEncoding()
        {
            try
            {
                var enumType = typeof(PlayerSettings).Assembly.GetType("UnityEditor.LightmapEncodingQuality");
                foreach (var m in typeof(PlayerSettings).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
                {
                    if (m.Name != "SetLightmapEncodingQualityForPlatformGroup" && m.Name != "SetLightmapEncodingQualityForPlatform") continue;
                    var ps = m.GetParameters();
                    if (ps.Length != 2 || enumType == null) continue;
                    object high = Enum.Parse(enumType, "High");
                    object target = ps[0].ParameterType == typeof(BuildTargetGroup) ? (object)BuildTargetGroup.Standalone
                        : ps[0].ParameterType == typeof(BuildTarget) ? (object)BuildTarget.StandaloneWindows64 : null;
                    if (target == null) continue;
                    m.Invoke(null, new[] { target, high });
                    return true;
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            return false;
        }

        /// <summary>URP's light probe system of the project's pipeline asset, as its name, or null when the project has none to read</summary>
        internal static string ProbeSystem(out UnityEngine.Object asset, out PropertyInfo property)
        {
            asset = GraphicsSettings.defaultRenderPipeline;
            property = asset != null ? asset.GetType().GetProperty("lightProbeSystem", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (property == null) return null;
            try { return property.GetValue(asset)?.ToString(); }
            catch (Exception) { return null; }
        }

        /// <summary>sets URP's light probe system to Light Probe Groups. False when it cannot</summary>
        internal static bool UseLightProbeGroups()
        {
            ProbeSystem(out var asset, out var p);
            if (p == null || !p.CanWrite) return false;
            try
            {
                foreach (var v in Enum.GetValues(p.PropertyType))
                    if (v.ToString().IndexOf("Legacy", StringComparison.OrdinalIgnoreCase) >= 0 || v.ToString().IndexOf("Group", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        Undo.RecordObject(asset, "Use Light Probe Groups");
                        p.SetValue(asset, v);
                        EditorUtility.SetDirty(asset);
                        return true;
                    }
            }
            catch (Exception e) { Debug.LogException(e); }
            return false;
        }

        /// <summary>starts a bake in the background, as Generate Lighting does</summary>
        internal static void Rebake()
        {
            try { Lightmapping.BakeAsync(); }
            catch (Exception e) { Debug.LogException(e); }
        }

        /// <summary>the Animator or Animation on the object or above it, which moves it in the game, or null</summary>
        internal static Component Mover(GameObject go)
        {
            for (var t = go.transform; t != null; t = t.parent)
                foreach (var c in t.GetComponents<Component>())
                    if (c is Animator || c is Animation) return c;
            return null;
        }
    }
}
