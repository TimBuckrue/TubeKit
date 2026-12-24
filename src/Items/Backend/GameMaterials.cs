// ModItems.GameMaterial: a MaterialDescription made into a material on the game's "Shader Graphs/Footlong Standard",
// or, for a glow or a particle material (format 9), on the URP particle shader the game has loaded. The decisions are MaterialRules.Decide (Unity-free,
// tested offline); this file applies them to a Unity material. No game type is named here: only the shader's name and
// its property names.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class GameMaterials
    {
        static Shader standard, glow;
        static Material glowTemplate;
        static string glowSource = "";

        internal static readonly string[] GlowKeywordsOff =
        {
            "_FADING_ON", "_SOFTPARTICLES_ON", "_DISTORTION_ON", "_FLIPBOOKBLENDING_ON", "_COLORADDSUBDIFF_ON",
            "_COLOROVERLAY_ON", "_COLORCOLOR_ON", "_NORMALMAP", "_ALPHAPREMULTIPLY_ON", "_ALPHAMODULATE_ON", "_ALPHATEST_ON", "_EMISSION",
        };

        /// <summary>the game's standard shader, from what is loaded, else from the Bundles module</summary>
        internal static Shader Standard(TubeMod mod)
        {
            if (standard != null) return standard;
            standard = Shader.Find(MaterialRules.StandardShader);
            if (standard == null)
                foreach (var s in Resources.FindObjectsOfTypeAll<Shader>())
                    if (s != null && s.name == MaterialRules.StandardShader) { standard = s; break; }
            if (standard == null && mod != null && TubeFeatures.Bundles.IsAvailable)
                standard = Safe.Run(mod.Log, "finding the game's standard shader", () => mod.Bundles.GameShader(MaterialRules.StandardShader), null);
            return standard;
        }

        /// <summary>an unlit transparent particle shader the game draws with (the original mod's ParticleShader, simplified)</summary>
        static Shader Glow()
        {
            if (glow != null) return glow;
            Material best = null;
            int bestScore = -1;
            foreach (var pr in Resources.FindObjectsOfTypeAll<ParticleSystemRenderer>())
            {
                var m = pr != null ? pr.sharedMaterial : null;
                if (m == null || m.shader == null || !m.shader.isSupported || !m.shader.name.StartsWith("Universal Render Pipeline/Particles/Unlit", StringComparison.Ordinal)) continue;
                int sc = 0;
                if (m.HasProperty("_Surface") && m.GetFloat("_Surface") == 1f) sc += 4;
                if (!m.IsKeywordEnabled("_ALPHATEST_ON")) sc += 2;
                bool view = false;
                foreach (var k in GlowKeywordsOff) view |= m.IsKeywordEnabled(k);
                if (!view) sc += 8;
                if (sc > bestScore || (sc == bestScore && best != null && string.CompareOrdinal(m.name, best.name) < 0)) { best = m; bestScore = sc; }
            }
            if (best != null)
            {
                glowTemplate = best;
                glow = best.shader;
                glowSource = "the game's material " + best.name;
                return glow;
            }
            try
            {
                var dm = GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.defaultParticleMaterial : null;
                if (dm != null && dm.shader != null && dm.shader.isSupported) { glow = dm.shader; glowSource = "the pipeline's particle material"; return glow; }
            }
            catch (Exception) { }
            foreach (var s in Resources.FindObjectsOfTypeAll<Shader>())
                if (s != null && s.isSupported && s.name == "Universal Render Pipeline/Particles/Unlit") { glow = s; glowSource = "a loaded shader"; return glow; }
            return null;
        }

        /// <summary>a package material's blend (format 9: lit, a transparent material drawn lit)</summary>
        internal static MaterialBlend BlendOf(PkgMaterial m) =>
            m.Blend == "additive" ? MaterialBlend.Additive : m.Blend != "transparent" ? MaterialBlend.Opaque : m.Lit ? MaterialBlend.LitTransparent : MaterialBlend.Transparent;

        internal static Material Make(TubeMod mod, MaterialDescription d)
        {
            if (d == null) return null;
            var input = new MaterialInput
            {
                HasBase = d.BaseMap != null,
                HasNormal = d.NormalMap != null,
                HasPacked = d.PackedMap != null,
                HasEmissionMap = d.EmissionMap != null,
                Emission = new[] { d.Emission.r, d.Emission.g, d.Emission.b },
                Cutout = d.Cutout,
                TwoSided = d.TwoSided,
                Blend = d.Blend == MaterialBlend.Additive ? "additive" : d.Blend == MaterialBlend.Opaque ? "opaque" : "transparent",
                Lit = d.Blend == MaterialBlend.LitTransparent,
                VertexColors = Mathf.Clamp01(d.VertexColors),
                Decal = d.DecalOrder.HasValue ? Mathf.Clamp(d.DecalOrder.Value, 0, PackageReader.MaxDecalOrder) : -1,
                Particle = d.Particle != null,
                FlipbookBlending = d.Particle != null && d.Particle.FlipbookBlending,
                CameraFade = d.Particle?.CameraFade,
            };
            var plan = MaterialRules.Decide(input);
            string name = string.IsNullOrEmpty(d.Name) ? "Material" : d.Name;
            if (plan.Shader == "glow" || plan.Shader == "particle")
            {
                var gs = Glow();
                if (gs != null) return SceneAssets.Track(MakeGlow(gs, plan, d, name));
                mod?.Log.WarningOnce("tk-noglow", $"The game's particle shader is not loaded in this scene, so the glow material {name} is drawn opaque.");
                input.Blend = "opaque";
                input.Particle = false;
                plan = MaterialRules.Decide(input);
            }
            var shader = Standard(mod);
            if (shader == null) return null;
            if (plan.DroppedEmission)
                mod?.Log.WarningOnce("tk-cutemit:" + name, input.Lit
                    ? $"The material {name} is lit transparent and emissive. The game has no such variant, so it does not glow."
                    : $"The material {name} is cut out and emissive. The game has no such variant, so it does not glow.");
            var mat = new Material(shader) { name = name };
            foreach (var kv in plan.Floats) if (mat.HasProperty(kv.Key)) mat.SetFloat(kv.Key, kv.Value);
            mat.shaderKeywords = plan.Keywords;
            mat.SetOverrideTag("RenderType", plan.RenderType);
            mat.renderQueue = plan.Queue;
            if (plan.MotionVectorsOff) mat.SetShaderPassEnabled("MotionVectors", false);
            mat.SetColor("_BaseColor", d.Color);
            mat.SetTexture("_BaseMap", d.BaseMap != null ? (Texture)d.BaseMap : Texture2D.whiteTexture);
            mat.SetTextureScale("_BaseMap", d.Tiling);
            mat.SetTextureOffset("_BaseMap", d.Offset);
            // the no-normal-map path lit wrongly: a flat map in the game's layout (y in RGB, x in alpha; 128 = 0)
            mat.SetTexture("_BumpMap", d.NormalMap != null ? d.NormalMap : SceneAssets.Solid("flat normal", new Color32(128, 128, 128, 128), true));
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", d.NormalScale);
            Texture2D packed = d.PackedMap;
            if (packed == null)
            {
                byte r = (byte)Mathf.RoundToInt(Mathf.Clamp01(d.Roughness) * 255f), m = (byte)Mathf.RoundToInt(Mathf.Clamp01(d.Metal) * 255f);
                packed = SceneAssets.Solid("packed " + r + " " + m, new Color32(255, r, m, 255), true);
            }
            mat.SetTexture("_PbrMap", packed);
            // a lit decal reads no packed map: its roughness and metal are the material's own values
            if (mat.HasProperty("_OccRoughMetal"))
                mat.SetColor("_OccRoughMetal", plan.RoughMetalVector ? new Color(1f, Mathf.Clamp01(d.Roughness), Mathf.Clamp01(d.Metal), 1f) : Color.white);
            if (plan.Emissive)
            {
                mat.SetColor("_EmissionColor", new Color(d.Emission.r, d.Emission.g, d.Emission.b, 1f));
                if (d.EmissionMap != null) mat.SetTexture("_EmissionMap", d.EmissionMap);
            }
            return SceneAssets.Track(mat);
        }

        static Material MakeGlow(Shader shader, MaterialPlan plan, MaterialDescription d, string name)
        {
            var m = glowTemplate != null && glowTemplate.shader == shader ? new Material(glowTemplate) : new Material(shader);
            m.name = name;
            var tex = d.BaseMap != null ? (Texture)d.BaseMap : Texture2D.whiteTexture;
            m.mainTexture = tex;
            if (m.HasProperty("_BaseMap")) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", d.Tiling); m.SetTextureOffset("_BaseMap", d.Offset); }
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", d.Color);
            if (m.HasProperty("_Color")) m.SetColor("_Color", d.Color);
            foreach (var k in GlowKeywordsOff) m.DisableKeyword(k);
            // format 9: an opaque particle material made from the game's transparent one
            m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            foreach (var kv in plan.Floats) if (m.HasProperty(kv.Key)) m.SetFloat(kv.Key, kv.Value);
            var fade = d.Particle?.CameraFade;
            if (m.HasProperty("_CameraFadeParams"))
                m.SetVector("_CameraFadeParams", fade != null && fade.Length >= 2 && fade[1] > fade[0]
                    ? new Vector4(fade[0], 1f / (fade[1] - fade[0]), 0f, 0f) : new Vector4(0f, 1e6f, 0f, 0f));
            if (m.HasProperty("_SoftParticleFadeParams")) m.SetVector("_SoftParticleFadeParams", Vector4.zero);
            if (plan.Emissive)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", new Color(d.Emission.r, d.Emission.g, d.Emission.b, 1f));
                if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", d.EmissionMap != null ? (Texture)d.EmissionMap : Texture2D.whiteTexture);
            }
            foreach (var k in plan.Keywords) m.EnableKeyword(k);
            m.SetOverrideTag("RenderType", plan.RenderType);
            m.renderQueue = plan.Queue;
            return m;
        }

        /// <summary>forgets the shaders found, at a scene change (a content bundle may have gone with the scene)</summary>
        internal static void Forget()
        {
            if (standard == null) standard = null;
            glow = null;
            glowTemplate = null;
            glowSource = "";
        }

        internal static string GlowSource => glowSource;
    }
}
