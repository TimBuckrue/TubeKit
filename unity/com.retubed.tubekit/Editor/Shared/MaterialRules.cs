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
    }

    internal sealed class MaterialPlan
    {
        /// <summary>"standard" (Footlong Standard) or "glow" (the URP particle shader the game has loaded)</summary>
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
        /// <summary>cut-out and emission together: emission was dropped (the game has no such variant)</summary>
        internal bool DroppedEmission;
        internal bool Emissive;
        internal bool Cutout;
        /// <summary>the MotionVectors pass is switched off</summary>
        internal bool MotionVectorsOff;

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
                return p;
            }
            p.Shader = "standard";
            p.MotionVectorsOff = true;
            foreach (var kv in OpaqueFloats) p.Set(kv.Key, kv.Value);
            bool emissive = m.Emission != null && m.Emission.Length >= 3 && (m.Emission[0] > 0f || m.Emission[1] > 0f || m.Emission[2] > 0f);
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
            p.FlatNormal = !m.HasNormal;
            p.MadePacked = !m.HasPacked;
            return p;
        }
    }
}
