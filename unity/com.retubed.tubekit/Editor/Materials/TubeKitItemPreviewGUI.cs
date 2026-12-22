// The inspector of TubeKit/Item Preview, and the render state its fields give (Apply). The queue, blend, and keywords
// follow MaterialRules: opaque, cut out, or an unlit glow for transparent and additive.
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal sealed class TubeKitItemPreviewGUI : ShaderGUI
    {
        internal const string KeywordNormal = "_NORMALMAP";
        internal const string KeywordPacked = "_PACKEDMAP";
        internal const string KeywordEmission = "_EMISSION";
        internal const string KeywordCutout = "_ALPHATEST_ON";
        internal const string KeywordGlow = "_TUBEKIT_GLOW";

        static readonly GUIContent BaseLabel = new GUIContent("Base Map", "Color, and alpha for cutout and see-through blends");
        static readonly GUIContent NormalLabel = new GUIContent("Normal Map (game layout)");
        static readonly GUIContent PackedLabel = new GUIContent("Packed Map (occlusion, roughness, metal)");
        static readonly GUIContent RoughnessLabel = new GUIContent("Roughness", "Used when there is no packed map");
        static readonly GUIContent MetalLabel = new GUIContent("Metal", "Used when there is no packed map");
        static readonly GUIContent EmissionLabel = new GUIContent("Emission");
        static readonly GUIContent CutoutLabel = new GUIContent("Cutout", "Cuts away where the base alpha is below this. 0 is off.");
        static readonly GUIContent TwoSidedLabel = new GUIContent("Two Sided");
        static readonly GUIContent BlendLabel = new GUIContent("Blend");

        public override void OnGUI(MaterialEditor editor, MaterialProperty[] properties)
        {
            MaterialProperty baseMap = FindProperty("_BaseMap", properties);
            MaterialProperty baseColor = FindProperty("_BaseColor", properties);
            MaterialProperty normalMap = FindProperty("_NormalMap", properties);
            MaterialProperty normalScale = FindProperty("_NormalScale", properties);
            MaterialProperty packedMap = FindProperty("_PackedMap", properties);
            MaterialProperty roughness = FindProperty("_Roughness", properties);
            MaterialProperty metal = FindProperty("_Metal", properties);
            MaterialProperty emissionMap = FindProperty("_EmissionMap", properties);
            MaterialProperty emissionColor = FindProperty("_EmissionColor", properties);
            MaterialProperty cutout = FindProperty("_Cutout", properties);
            MaterialProperty twoSided = FindProperty("_TwoSided", properties);
            MaterialProperty blend = FindProperty("_Blend", properties);

            EditorGUI.BeginChangeCheck();

            editor.TexturePropertySingleLine(BaseLabel, baseMap, baseColor);
            editor.TexturePropertySingleLine(NormalLabel, normalMap, normalMap.textureValue != null ? normalScale : null);
            Note("Y in the color channels, X in alpha.");
            editor.TexturePropertySingleLine(PackedLabel, packedMap);
            using (new EditorGUI.DisabledScope(packedMap.textureValue != null && !packedMap.hasMixedValue))
            {
                editor.ShaderProperty(roughness, RoughnessLabel);
                editor.ShaderProperty(metal, MetalLabel);
            }
            editor.TexturePropertyWithHDRColor(EmissionLabel, emissionMap, emissionColor, false);
            editor.ShaderProperty(cutout, CutoutLabel);
            editor.ShaderProperty(twoSided, TwoSidedLabel);
            editor.ShaderProperty(blend, BlendLabel);
            editor.TextureScaleOffsetProperty(baseMap);

            if (EditorGUI.EndChangeCheck())
                foreach (Object target in editor.targets)
                    if (target is Material m) Apply(m);

            if (!blend.hasMixedValue && blend.floatValue > 0.5f)
                Note("Transparent and additive draw unlit, as in the game.");
            else if (!cutout.hasMixedValue && cutout.floatValue > 0f && Emissive(emissionColor.colorValue))
                Note("The game drops emission on a cut-out material.");
        }

        public override void ValidateMaterial(Material material)
        {
            Apply(material);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            Apply(material);
        }

        static void Note(string text)
        {
            EditorGUI.indentLevel++;
            EditorGUILayout.LabelField(text, EditorStyles.miniLabel);
            EditorGUI.indentLevel--;
        }

        internal static bool Emissive(Color c)
        {
            return c.r > 0f || c.g > 0f || c.b > 0f;
        }

        /// <summary>Sets the queue, blend, depth write, cull, keywords, and passes from the material's fields.</summary>
        internal static void Apply(Material m)
        {
            if (m == null || m.shader == null || m.shader.name != MaterialBridge.PreviewShader) return;
            int blend = Mathf.Clamp(Mathf.RoundToInt(m.GetFloat("_Blend")), 0, 2);
            bool twoSided = m.GetFloat("_TwoSided") > 0.5f;
            m.SetFloat("_Cull", twoSided ? (float)CullMode.Off : (float)CullMode.Back);

            if (blend != 0)
            {
                // an unlit glow: the game ignores cutout, emission, and the lit maps here
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", blend == 2 ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = MaterialRules.QueueTransparent;
                SetKeyword(m, KeywordGlow, true);
                SetKeyword(m, KeywordCutout, false);
                SetKeyword(m, KeywordEmission, false);
                SetKeyword(m, KeywordNormal, false);
                SetKeyword(m, KeywordPacked, false);
                m.SetShaderPassEnabled("ShadowCaster", false);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                return;
            }

            bool cut = m.GetFloat("_Cutout") > 0f;
            bool emissive = Emissive(m.GetColor("_EmissionColor")) && !cut;
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.Zero);
            m.SetFloat("_ZWrite", 1f);
            m.SetOverrideTag("RenderType", cut ? "TransparentCutout" : "Opaque");
            m.renderQueue = cut ? MaterialRules.QueueCutout : MaterialRules.QueueOpaque;
            SetKeyword(m, KeywordGlow, false);
            SetKeyword(m, KeywordCutout, cut);
            SetKeyword(m, KeywordEmission, emissive);
            SetKeyword(m, KeywordNormal, m.GetTexture("_NormalMap") != null);
            SetKeyword(m, KeywordPacked, m.GetTexture("_PackedMap") != null);
            m.SetShaderPassEnabled("ShadowCaster", true);
            m.globalIlluminationFlags = emissive ? MaterialGlobalIlluminationFlags.RealtimeEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }
    }
}
