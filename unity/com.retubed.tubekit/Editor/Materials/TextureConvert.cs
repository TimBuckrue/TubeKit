// Reads a Unity texture, whatever its compression and import type, into pixels through Hidden/TubeKit/Convert.
// The render target's color space decides the bytes (see the comment at the top of TubeKitConvert.shader):
// color kinds are read into an sRGB target, the game's linear layouts (normal, packed) into a linear target.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal static class TextureConvert
    {
        internal const string ShaderName = "Hidden/TubeKit/Convert";
        const string ShaderAsset = "Packages/com.retubed.tubekit/Shaders/TubeKitConvert.shader";

        // the passes of the shader, in order
        const int PassCopy = 0, PassNormal = 1, PassPack = 2, PassCopyAlpha = 3;

        internal sealed class Pixels
        {
            /// <summary>bottom row first, as Unity's</summary>
            internal Color32[] Data;
            internal int Width, Height;
        }

        /// <summary>URP Lit's metal, smoothness, and occlusion, for the Pack pass.</summary>
        internal sealed class PackInput
        {
            internal Texture MetalMap, OcclusionMap, SmoothnessFromBase;
            internal float Metal, Smoothness = 0.5f, OcclusionStrength = 1f;
        }

        static Material material;

        static Material ConvertMaterial(out string why)
        {
            why = null;
            if (material != null) return material;
            Shader shader = Shader.Find(ShaderName);
            if (shader == null) shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);
            if (shader == null || !shader.isSupported)
            {
                why = "the shader " + ShaderName + " is missing or does not compile";
                return null;
            }
            material = new Material(shader) { name = "TubeKit Convert", hideFlags = HideFlags.HideAndDontSave };
            return material;
        }

        internal static bool IsSrgb(Texture texture)
        {
            return texture != null && GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat);
        }

        /// <summary>Pass 0. srgbTarget: true for color and emission, false for a texture in a linear layout.</summary>
        internal static Pixels Copy(Texture texture, bool srgbTarget, out string why)
        {
            if (!Usable(texture, out why)) return null;
            return Run(texture, PassCopy, texture.width, texture.height, srgbTarget, null, out why);
        }

        /// <summary>Pass 1: a Unity normal map into the game's layout, y in RGB and x in alpha. Linear.</summary>
        internal static Pixels Normal(Texture texture, out string why)
        {
            if (!Usable(texture, out why)) return null;
            return Run(texture, PassNormal, texture.width, texture.height, false, null, out why);
        }

        /// <summary>Pass 2: occlusion in red, roughness in green, metal in blue. Linear. Sized as the largest map.</summary>
        internal static Pixels Pack(PackInput input, out string why)
        {
            why = null;
            int w = 0, h = 0;
            foreach (Texture t in new[] { input.MetalMap, input.OcclusionMap, input.SmoothnessFromBase })
            {
                if (t == null) continue;
                if (!Usable(t, out why)) return null;
                w = Math.Max(w, t.width);
                h = Math.Max(h, t.height);
            }
            if (w == 0 || h == 0) { w = 4; h = 4; }
            Texture source = input.MetalMap != null ? input.MetalMap : Texture2D.whiteTexture;
            return Run(source, PassPack, w, h, false, m =>
            {
                m.SetFloat("_HasMetalMap", input.MetalMap != null ? 1f : 0f);
                m.SetFloat("_HasOcclusionMap", input.OcclusionMap != null ? 1f : 0f);
                m.SetFloat("_SmoothnessFromBase", input.SmoothnessFromBase != null ? 1f : 0f);
                m.SetTexture("_OcclusionTex", input.OcclusionMap != null ? input.OcclusionMap : Texture2D.whiteTexture);
                m.SetTexture("_SmoothnessTex", input.SmoothnessFromBase != null ? input.SmoothnessFromBase : Texture2D.whiteTexture);
                m.SetFloat("_Metallic", Mathf.Clamp01(input.Metal));
                m.SetFloat("_Smoothness", Mathf.Clamp01(input.Smoothness));
                m.SetFloat("_OcclusionStrength", Mathf.Clamp01(input.OcclusionStrength));
            }, out why);
        }

        /// <summary>
        /// Pass 3: color from color, alpha = dot(alpha texture, mask) + constant. A null alpha texture gives the constant.
        /// The target is sRGB.
        /// </summary>
        internal static Pixels CopyAlpha(Texture color, Texture alpha, Vector4 mask, float constant, out string why)
        {
            if (!Usable(color, out why)) return null;
            if (alpha != null && !Usable(alpha, out why)) return null;
            return Run(color, PassCopyAlpha, color.width, color.height, true, m =>
            {
                m.SetTexture("_AlphaTex", alpha != null ? alpha : Texture2D.whiteTexture);
                m.SetVector("_AlphaMask", alpha != null ? mask : Vector4.zero);
                m.SetFloat("_AlphaConst", constant);
            }, out why);
        }

        static bool Usable(Texture texture, out string why)
        {
            why = null;
            if (texture == null) { why = "the texture is missing"; return false; }
            if (texture.dimension != TextureDimension.Tex2D) { why = "it is not a 2D texture"; return false; }
            if (texture.width <= 0 || texture.height <= 0) { why = "it has no pixels"; return false; }
            return true;
        }

        static Pixels Run(Texture source, int pass, int width, int height, bool srgb, Action<Material> setup, out string why)
        {
            Material m = ConvertMaterial(out why);
            if (m == null) return null;
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            {
                why = "Unity runs without a graphics device";
                return null;
            }
            GraphicsFormat format = srgb ? GraphicsFormat.R8G8B8A8_SRGB : GraphicsFormat.R8G8B8A8_UNorm;
            var desc = new RenderTextureDescriptor(width, height, format, 0)
            {
                msaaSamples = 1,
                useMipMap = false,
                autoGenerateMips = false,
            };
            RenderTexture target = RenderTexture.GetTemporary(desc);
            RenderTexture previous = RenderTexture.active;
            Texture2D read = null;
            // Unity compiles a shader in the background and draws a placeholder until it is done. A texture read through
            // a placeholder would be wrong in the package, so the compile is waited for here.
            bool wasAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            try
            {
                setup?.Invoke(m);
                Graphics.Blit(source, target, m, pass);
                RenderTexture.active = target;
                // the same format as the target: ReadPixels copies the bytes without a color conversion
                read = new Texture2D(width, height, format, TextureCreationFlags.None);
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                read.Apply(false, false);
                return new Pixels { Data = read.GetPixels32(), Width = width, Height = height };
            }
            catch (Exception e)
            {
                why = e.Message;
                return null;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = wasAsync;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                if (read != null) UnityEngine.Object.DestroyImmediate(read);
            }
        }
    }
}
