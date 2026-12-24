// COPY of src\Items\Backend\MaterialRules.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The decisions of ModItems.GameMaterial(MaterialDescription): which shader, keyword set, render-state floats, queue,
// and generated maps a material description gets. Unity-free: the
// offline test runs it on tests\items\vectors\materials.json, and the converter's Python side follows the same rules.
//
// The keyword sets and floats are those of the game's own "Shader Graphs/Footlong Standard" materials, so every
// material uses a shader variant that exists in the game's content (the original mod, src\Materials.cs: PBR_N, PBR_N_EMIT,
// CUT_PBR_N, and the opaque floats of the game's Modern1911 material).
using System.Collections.Generic;

namespace TubeKit.Backend
{
    internal sealed class MaterialInput
    {
        internal bool HasBase, HasNormal, HasPacked, HasEmissionMap;
        internal float[] Emission = { 0, 0, 0 };
        internal float Cutout;
        internal bool TwoSided;
        /// <summary>opaque, transparent, or additive</summary>
        internal string Blend = "opaque";
        /// <summary>format 9: with Blend transparent, lit transparent on the standard shader in place of a glow</summary>
        internal bool Lit;
        /// <summary>format 9: how much the mesh's vertex colors tint a material of the standard shader, 0 to 1</summary>
        internal float VertexColors;
        /// <summary>format 9: a decal's draw order, 0 to 30, or -1 for none</summary>
        internal int Decal = -1;
        /// <summary>format 9: a material of a particle system, on the game's particle shader</summary>
        internal bool Particle;
        internal bool FlipbookBlending;
        /// <summary>[near, far] in meters, or null: no fading near the camera</summary>
        internal float[] CameraFade;
    }

    internal sealed class MaterialPlan
    {
        /// <summary>
        /// "standard" (Footlong Standard), "glow" (the URP particle shader the game has loaded), or "particle" (the same
        /// shader with a particle material's modes, format 9)
        /// </summary>
        internal string Shader;
        internal string[] Keywords;
        /// <summary>every float to set, in order (the shader's own defaults for the rest)</summary>
        internal readonly List<KeyValuePair<string, float>> Floats = new List<KeyValuePair<string, float>>();
        internal string RenderType;
        internal int Queue;
        /// <summary>a flat normal map is made (no normal map given)</summary>
        internal bool FlatNormal;
        /// <summary>a packed map of (1, roughness, metal) is made (no packed map given)</summary>
        internal bool MadePacked;
        /// <summary>cut-out or lit transparent, and emission: emission was dropped (the game has no such variant)</summary>
        internal bool DroppedEmission;
        internal bool Emissive;
        internal bool Cutout;
        /// <summary>the MotionVectors pass is switched off</summary>
        internal bool MotionVectorsOff;
        /// <summary>
        /// format 9, a lit decal: the shader reads no packed map, so _OccRoughMetal is (1, roughness, metal) of the
        /// material's own values (the base alpha scales the roughness). Otherwise it is (1, 1, 1): the packed map as it is
        /// </summary>
        internal bool RoughMetalVector;

        internal float Float(string name)
        {
            for (int i = Floats.Count - 1; i >= 0; i--) if (Floats[i].Key == name) return Floats[i].Value;
            return float.NaN;
        }

        internal void Set(string name, float value)
        {
            for (int i = 0; i < Floats.Count; i++)
                if (Floats[i].Key == name) { Floats[i] = new KeyValuePair<string, float>(name, value); return; }
            Floats.Add(new KeyValuePair<string, float>(name, value));
        }
    }

    internal static class MaterialRules
    {
        internal const string StandardShader = "Shader Graphs/Footlong Standard";
        internal const int QueueOpaque = 2000, QueueCutout = 2450, QueueTransparent = 3000;
        /// <summary>format 9: a decal's queue is this plus its draw order, after the opaque and cut-out surfaces</summary>
        internal const int QueueDecal = 2460;

        /// <summary>
        /// format 9: the keywords of the game's own lit transparent material on Footlong Standard (a gun's see-through
        /// part): the base alpha as opacity, premultiplied, with the normal and packed maps of an opaque material
        /// </summary>
        internal static readonly string[] LitTransparentKeywords = { "_ALPHAPREMULTIPLY_ON", "_BASEALPHAMODE_PBRMAP", "_NORMALMAP", "_SURFACE_TYPE_TRANSPARENT" };

        /// <summary>
        /// format 9: the keywords of a lit decal: plain alpha blending, with the base alpha as opacity (and as roughness).
        /// The premultiplied set above keeps its shine and reflection where the alpha is 0, as glass must: on a decal that
        /// is a light film over the clear part. With SrcAlpha blending all the pixel adds scales with its alpha, so a clear
        /// texel leaves the surface as it was. This set drew lit and clean in the stuff probe (a decal at queue 2460), and the
        /// game's own coin lock decals use it. It has no normal map and no packed map: a decal is drawn without either, its
        /// roughness and metal set by _OccRoughMetal (RoughMetalVector). Left at (1, 1, 1) that is a fully metal decal, pale
        /// as a mirror at a flat angle
        /// </summary>
        internal static readonly string[] LitDecalKeywords = { "_BASEALPHAMODE_ALPHAROUGH", "_SURFACE_TYPE_TRANSPARENT" };

        /// <summary>the floats shared by the game's opaque Footlong Standard materials</summary>
        internal static readonly KeyValuePair<string, float>[] OpaqueFloats =
        {
            F("_AddPrecomputedVelocity", 0), F("_AlphaClip", 0), F("_AlphaToMask", 0), F("_BASEALPHAMODE", 2), F("_Blend", 0),
            F("_BlendMode", 0), F("_BlendModePreserveSpecular", 1), F("_BumpScale", 1), F("_CastShadows", 1), F("_Cull", 2),
            F("_CustomQueue", 0), F("_Cutoff", 0.5f), F("_DecalUseUV1", 1), F("_DetailScale", 2), F("_DetailUseUV1", 0),
            F("_DstBlend", 0), F("_DstBlendAlpha", 0), F("_EMISSION", 0), F("_ENVIRONMENTREFLECTIONS_OFF", 0),
            F("_EmissionIntensity", 0), F("_EnableAdditiveFog", 0), F("_EnablePremultiplyFog", 0), F("_EnvironmentReflections", 1),
            F("_QueueControl", -1), F("_QueueOffset", 0), F("_ReceiveShadows", 1), F("_SPECULARHIGHLIGHTS_OFF", 0),
            F("_SimpleShade", 0), F("_SpecularHighlights", 1), F("_SrcBlend", 1), F("_SrcBlendAlpha", 1), F("_Surface", 0),
            F("_USECUSTOMLIGHTMAP", 0), F("_USEDECALMAP", 0), F("_USEDETAILMAP", 0), F("_USERGBTINTMAP", 0),
            F("_VertexColorStrength", 0), F("_WorkflowMode", 1), F("_XRMotionVectorsPass", 1), F("_ZTest", 4), F("_ZWrite", 1),
            F("_ZWriteControl", 0),
        };

        static KeyValuePair<string, float> F(string k, float v) => new KeyValuePair<string, float>(k, v);

        internal static MaterialPlan Decide(MaterialInput m)
        {
            var p = new MaterialPlan();
            bool emits = m.Emission != null && m.Emission.Length >= 3 && (m.Emission[0] > 0f || m.Emission[1] > 0f || m.Emission[2] > 0f);
            if (m.Particle) return Particle(m, p, emits);
            if (m.Blend == "transparent" && m.Lit) return LitTransparent(m, p, emits);
            if (m.Blend == "transparent" || m.Blend == "additive")
            {
                bool add = m.Blend == "additive";
                p.Shader = "glow";
                p.Keywords = new[] { "_SURFACE_TYPE_TRANSPARENT" };
                p.RenderType = "Transparent";
                p.Queue = QueueTransparent;
                p.Set("_Surface", 1);
                p.Set("_Blend", add ? 2 : 0);
                p.Set("_SrcBlend", 5);                    // BlendMode.SrcAlpha
                p.Set("_DstBlend", add ? 1 : 10);         // One, or OneMinusSrcAlpha
                p.Set("_SrcBlendAlpha", 1);
                p.Set("_DstBlendAlpha", add ? 1 : 10);
                p.Set("_ZWrite", 0);
                p.Set("_AlphaClip", 0);
                p.Set("_Cull", m.TwoSided ? 0 : 2);
                p.Set("_ColorMode", 0);
                p.Set("_CameraFadingEnabled", 0);
                p.Set("_SoftParticlesEnabled", 0);
                p.Set("_DistortionEnabled", 0);
                p.Set("_FlipbookBlending", 0);
                if (m.Decal >= 0) p.Queue = QueueDecal + m.Decal;
                return p;
            }
            p.Shader = "standard";
            p.MotionVectorsOff = true;
            foreach (var kv in OpaqueFloats) p.Set(kv.Key, kv.Value);
            bool emissive = emits;
            bool cut = m.Cutout > 0f;
            if (cut && emissive) { p.DroppedEmission = true; emissive = false; }
            p.Emissive = emissive;
            p.Cutout = cut;
            var kw = new List<string>();
            if (cut) kw.Add("_ALPHATEST_ON");
            kw.Add("_BASEALPHAMODE_PBRMAP");
            if (emissive) kw.Add("_EMISSION");
            kw.Add("_NORMALMAP");
            p.Keywords = kw.ToArray();
            p.Set("_BASEALPHAMODE", 2);
            p.Set("_Cull", m.TwoSided ? 0 : 2);
            if (emissive)
            {
                p.Set("_EMISSION", 1);
                p.Set("_EmissionIntensity", 1);
            }
            if (cut)
            {
                p.Set("_AlphaClip", 1);
                p.Set("_AlphaToMask", 1);
                p.Set("_QueueControl", 1);
                p.Set("_Cutoff", m.Cutout);
                p.RenderType = "TransparentCutout";
                p.Queue = QueueCutout;
            }
            else
            {
                p.RenderType = "Opaque";
                p.Queue = QueueOpaque;
            }
            p.Set("_VertexColorStrength", m.VertexColors);
            p.FlatNormal = !m.HasNormal;
            p.MadePacked = !m.HasPacked;
            return p;
        }

        /// <summary>
        /// format 9: a lit transparent surface, as the game's own see-through gun parts: lit like an opaque one, its base
        /// alpha its opacity, no depth write, its shine kept where it is clear (glass). A decal (a draw order) draws in its own
        /// queue with plain alpha blending instead, so its clear part adds nothing (LitDecalKeywords). Cut-out and emission
        /// do not apply
        /// </summary>
        static MaterialPlan LitTransparent(MaterialInput m, MaterialPlan p, bool emits)
        {
            bool decal = m.Decal >= 0;
            p.Shader = "standard";
            p.MotionVectorsOff = true;
            foreach (var kv in OpaqueFloats) p.Set(kv.Key, kv.Value);
            p.Keywords = (string[])(decal ? LitDecalKeywords : LitTransparentKeywords).Clone();
            p.DroppedEmission = emits;
            p.Set("_BASEALPHAMODE", 2);
            p.Set("_Surface", 1);
            p.Set("_SrcBlend", decal ? 5 : 1);            // SrcAlpha for a decal, One for glass (the shader multiplies by alpha)
            p.Set("_DstBlend", 10);                       // OneMinusSrcAlpha
            p.Set("_SrcBlendAlpha", 1);
            p.Set("_DstBlendAlpha", 10);
            p.Set("_ZWrite", 0);
            p.Set("_Cull", m.TwoSided ? 0 : 2);
            p.Set("_VertexColorStrength", m.VertexColors);
            p.RenderType = "Transparent";
            p.Queue = m.Decal >= 0 ? QueueDecal + m.Decal : QueueTransparent;
            p.FlatNormal = !m.HasNormal;
            p.MadePacked = !m.HasPacked;
            p.RoughMetalVector = decal;
            return p;
        }

        /// <summary>
        /// format 9: a particle system's material on the game's particle shader: opaque, alpha, or additive, with
        /// alpha clipping, emission, flip-book blending, and camera fading as the game's own particle materials have them
        /// </summary>
        static MaterialPlan Particle(MaterialInput m, MaterialPlan p, bool emits)
        {
            bool add = m.Blend == "additive", see = m.Blend != "opaque", cut = m.Cutout > 0f, fade = m.CameraFade != null && m.CameraFade.Length >= 2;
            p.Shader = "particle";
            var kw = new List<string>();
            if (cut) kw.Add("_ALPHATEST_ON");
            if (emits) kw.Add("_EMISSION");
            if (fade) kw.Add("_FADING_ON");
            if (m.FlipbookBlending) kw.Add("_FLIPBOOKBLENDING_ON");
            if (see) kw.Add("_SURFACE_TYPE_TRANSPARENT");
            p.Keywords = kw.ToArray();
            p.Emissive = emits;
            p.Cutout = cut;
            p.Set("_Surface", see ? 1 : 0);
            p.Set("_Blend", add ? 2 : 0);
            p.Set("_SrcBlend", see ? 5 : 1);              // SrcAlpha, or One
            p.Set("_DstBlend", !see ? 0 : add ? 1 : 10);  // Zero, One, or OneMinusSrcAlpha
            p.Set("_SrcBlendAlpha", 1);
            p.Set("_DstBlendAlpha", !see ? 0 : add ? 1 : 10);
            p.Set("_ZWrite", see ? 0 : 1);
            p.Set("_AlphaClip", cut ? 1 : 0);
            p.Set("_Cutoff", cut ? m.Cutout : 0.5f);
            p.Set("_Cull", m.TwoSided ? 0 : 2);
            p.Set("_ColorMode", 0);
            p.Set("_CameraFadingEnabled", fade ? 1 : 0);
            if (fade)
            {
                p.Set("_CameraNearFadeDistance", m.CameraFade[0]);
                p.Set("_CameraFarFadeDistance", m.CameraFade[1]);
            }
            p.Set("_SoftParticlesEnabled", 0);
            p.Set("_DistortionEnabled", 0);
            p.Set("_FlipbookBlending", m.FlipbookBlending ? 1 : 0);
            if (see)
            {
                p.RenderType = "Transparent";
                p.Queue = QueueTransparent;
            }
            else
            {
                p.RenderType = cut ? "TransparentCutout" : "Opaque";
                p.Queue = cut ? QueueCutout : QueueOpaque;
            }
            return p;
        }
    }
}
