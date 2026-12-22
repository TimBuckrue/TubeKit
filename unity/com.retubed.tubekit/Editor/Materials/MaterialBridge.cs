// SEAM. Owner: the Materials helper. Keep each signature, replace each body.
//
// Unity materials and the package's material descriptions, both ways.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class MaterialBridge
    {
        /// <summary>The package's preview shader: its properties are a material description, one to one.</summary>
        internal const string PreviewShader = "TubeKit/Item Preview";

        internal const string UrpLit = "Universal Render Pipeline/Lit";
        internal const string UrpSimpleLit = "Universal Render Pipeline/Simple Lit";
        internal const string UrpUnlit = "Universal Render Pipeline/Unlit";
        const string PreviewShaderAsset = "Packages/com.retubed.tubekit/Shaders/TubeKitItemPreview.shader";

        /// <summary>True for a shader Export understands: the preview shader, and URP's Lit, Simple Lit, and Unlit.</summary>
        internal static bool IsSupported(Shader shader)
        {
            if (shader == null) return false;
            string n = shader.name;
            return n == PreviewShader || n == UrpLit || n == UrpSimpleLit || n == UrpUnlit;
        }

        /// <summary>
        /// The description of a material, with its textures converted and added to build. Never null: a material that
        /// cannot be read gives a plain gray description and an issue in build.Issues that names context.
        /// </summary>
        internal static PkgMaterial Export(Material material, string id, PackageBuild build, UnityEngine.Object context)
        {
            var job = new ExportJob(material, build, context);
            if (material == null)
            {
                job.Error("A material slot is empty. Assign a material.");
                return Gray(id);
            }
            Shader shader = material.shader;
            string shaderName = shader != null ? shader.name : "(no shader)";
            switch (shaderName)
            {
                case PreviewShader: return job.FromPreview(id);
                case UrpLit: return job.FromLit(id);
                case UrpSimpleLit: return job.FromSimple(id, "Simple Lit", true);
                case UrpUnlit: return job.FromSimple(id, "Unlit", false);
            }
            job.Error($"The material {material.name} uses the shader {shaderName}, which TubeKit cannot export. Change it to URP Lit, Simple Lit, or Unlit, or to {PreviewShader}.");
            return Gray(id);
        }

        /// <summary>
        /// format 7: a glove's map, converted as its kind (a color, normal, or packed map) and added to build once, or
        /// byte for byte when it is an imported .f45t file. Its path in the package, or null without a build or with an
        /// error in build.Issues that names context. label names the map's owner in a message, such as "the glove".
        /// </summary>
        internal static string ExportMap(Texture texture, F45T.Kind kind, PackageBuild build, UnityEngine.Object context, string label)
        {
            if (texture == null || build == null) return null;
            return new ExportJob(null, build, context) { Label = label }.Map(texture, kind);
        }

        /// <summary>
        /// A new material on the preview shader from a description. textureAt gives the texture of a path the
        /// description names (such as "tex/canvas.f45t"), or null. The material is not saved as an asset here.
        /// </summary>
        internal static Material Import(PkgMaterial description, Func<string, Texture2D> textureAt)
        {
            Shader shader = Shader.Find(PreviewShader);
            if (shader == null) shader = AssetDatabase.LoadAssetAtPath<Shader>(PreviewShaderAsset);
            if (shader == null) throw new InvalidOperationException("The shader " + PreviewShader + " is missing. Reinstall the TubeKit package.");
            var d = description ?? new PkgMaterial();
            var m = new Material(shader) { name = string.IsNullOrEmpty(d.Id) ? "Material" : d.Id };

            Texture2D Tex(string path) => string.IsNullOrEmpty(path) || textureAt == null ? null : textureAt(path);
            m.SetTexture("_BaseMap", Tex(d.Base));
            m.SetTexture("_NormalMap", Tex(d.Normal));
            m.SetTexture("_PackedMap", Tex(d.Packed));
            m.SetTexture("_EmissionMap", Tex(d.EmissionMap));

            m.SetColor("_BaseColor", ToColor(d.Color, Color.white));
            Color e = ToColor(d.Emission, Color.black);
            m.SetColor("_EmissionColor", new Color(e.r, e.g, e.b, 1f));
            m.SetFloat("_NormalScale", d.NormalScale);
            m.SetFloat("_Roughness", Mathf.Clamp01(d.Roughness));
            m.SetFloat("_Metal", Mathf.Clamp01(d.Metal));
            m.SetFloat("_Cutout", Mathf.Clamp01(d.Cutout));
            m.SetFloat("_TwoSided", d.TwoSided ? 1f : 0f);
            m.SetFloat("_Blend", d.Blend == "additive" ? 2f : d.Blend == "transparent" ? 1f : 0f);
            m.SetTextureScale("_BaseMap", ToVector(d.Tiling, Vector2.one));
            m.SetTextureOffset("_BaseMap", ToVector(d.Offset, Vector2.zero));
            TubeKitItemPreviewGUI.Apply(m);
            return m;
        }

        static PkgMaterial Gray(string id)
        {
            return new PkgMaterial { Id = id, Color = new[] { 0.5f, 0.5f, 0.5f, 1f } };
        }

        static Color ToColor(float[] v, Color fallback)
        {
            if (v == null || v.Length < 3) return fallback;
            return new Color(v[0], v[1], v[2], v.Length >= 4 ? v[3] : 1f);
        }

        static Vector2 ToVector(float[] v, Vector2 fallback)
        {
            return v == null || v.Length < 2 ? fallback : new Vector2(v[0], v[1]);
        }

        // ---------------------------------------------------------------------------------------------------------------
        // Export of one material

        /// <summary>Textures already written in one build: the same texture read the same way is converted once.</summary>
        static readonly ConditionalWeakTable<PackageBuild, Dictionary<(UnityEngine.Object, UnityEngine.Object, UnityEngine.Object, string), string>> written =
            new ConditionalWeakTable<PackageBuild, Dictionary<(UnityEngine.Object, UnityEngine.Object, UnityEngine.Object, string), string>>();

        sealed class ExportJob
        {
            readonly Material material;
            readonly PackageBuild build;
            readonly UnityEngine.Object context;
            readonly Dictionary<(UnityEngine.Object, UnityEngine.Object, UnityEngine.Object, string), string> cache;

            internal ExportJob(Material material, PackageBuild build, UnityEngine.Object context)
            {
                this.material = material;
                this.build = build;
                this.context = context != null ? context : material;
                cache = written.GetOrCreateValue(build);
            }

            string Name => material != null ? material.name : Label;
            /// <summary>Who a texture belongs to, in a message: "the material (name)", or the label of a glove's map.</summary>
            string Of => material != null ? "the material " + material.name : Label;
            /// <summary>format 7: the owner of a map that is not on a material, such as "the glove".</summary>
            internal string Label = "the item";

            /// <summary>format 7: a glove's map, as its kind.</summary>
            internal string Map(Texture texture, F45T.Kind kind)
            {
                if (IsF45T(texture)) return Shipped(texture);
                switch (kind)
                {
                    case F45T.Kind.Normal:
                        return Converted(texture, null, F45T.Kind.Normal, "normal", null,
                            () => { var p = TextureConvert.Normal(texture, out string w); return (p, w); });
                    case F45T.Kind.Packed:
                        return Converted(texture, null, F45T.Kind.Packed, "copy", null,
                            () => { var p = TextureConvert.Copy(texture, false, out string w); return (p, w); });
                    default:
                        return ColorTexture(texture, F45T.Kind.Color);
                }
            }

            internal void Error(string message) { build.Issues.Error(message, context); }
            void Warning(string message) { build.Issues.Warning(message, context); }
            void Info(string message) { build.Issues.Info(message, context); }

            // ---- TubeKit/Item Preview: one to one

            internal PkgMaterial FromPreview(string id)
            {
                var d = new PkgMaterial { Id = id };
                int blend = Mathf.Clamp(Mathf.RoundToInt(material.GetFloat("_Blend")), 0, 2);
                d.Blend = blend == 2 ? "additive" : blend == 1 ? "transparent" : "opaque";
                d.Cutout = Mathf.Clamp01(material.GetFloat("_Cutout"));
                d.TwoSided = material.GetFloat("_TwoSided") > 0.5f;
                d.Color = ClampColor(material.GetColor("_BaseColor"));
                d.NormalScale = material.GetFloat("_NormalScale");
                d.Roughness = Mathf.Clamp01(material.GetFloat("_Roughness"));
                d.Metal = Mathf.Clamp01(material.GetFloat("_Metal"));
                d.Emission = EmissionOf(material.GetColor("_EmissionColor"));
                SetTiling(d);

                bool alpha = d.Cutout > 0f || d.Blend != "opaque";
                d.Base = AsIs(material.GetTexture("_BaseMap"), alpha ? F45T.Kind.ColorAlpha : F45T.Kind.Color);
                d.Normal = AsIs(material.GetTexture("_NormalMap"), F45T.Kind.Normal);
                d.Packed = AsIs(material.GetTexture("_PackedMap"), F45T.Kind.Packed);
                if (TubeKitItemPreviewGUI.Emissive(material.GetColor("_EmissionColor")))
                    d.EmissionMap = AsIs(material.GetTexture("_EmissionMap"), F45T.Kind.Emission);
                CheckRules(d);
                return d;
            }

            // ---- URP Lit

            internal PkgMaterial FromLit(string id)
            {
                if (Float("_WorkflowMode", 1f) < 0.5f)
                {
                    Error($"The material {Name} uses the specular workflow. Set its Workflow Mode to Metallic.");
                    return Gray(id);
                }
                var d = new PkgMaterial { Id = id };
                bool smoothnessFromBase = Float("_SmoothnessTextureChannel", 0f) > 0.5f;
                Texture baseMap = Tex("_BaseMap");
                ReadSurface(d);
                d.Color = ClampColor(ColorOf("_BaseColor"));
                SetTiling(d);

                bool alpha = d.Cutout > 0f || d.Blend != "opaque";
                if (smoothnessFromBase && baseMap != null)
                    // URP takes the alpha from the color alone when the base alpha holds smoothness
                    d.Base = Converted(baseMap, null, F45T.Kind.Color, "copy-alpha-1", null,
                        () => { var p = TextureConvert.CopyAlpha(baseMap, null, Vector4.zero, 1f, out string w); return (p, w); });
                else
                    d.Base = ColorTexture(baseMap, alpha ? F45T.Kind.ColorAlpha : F45T.Kind.Color);

                Texture bump = Tex("_BumpMap");
                if (bump != null)
                {
                    d.Normal = NormalTexture(bump);
                    d.NormalScale = Float("_BumpScale", 1f);
                }

                Texture metalMap = Tex("_MetallicGlossMap");
                Texture occlusionMap = Tex("_OcclusionMap");
                Texture smoothSource = smoothnessFromBase ? baseMap : null;
                float metal = Mathf.Clamp01(Float("_Metallic", 0f));
                float smoothness = Mathf.Clamp01(Float("_Smoothness", 0.5f));
                float occlusionStrength = Mathf.Clamp01(Float("_OcclusionStrength", 1f));
                if (metalMap != null || occlusionMap != null || smoothSource != null)
                {
                    var input = new TextureConvert.PackInput
                    {
                        MetalMap = metalMap,
                        OcclusionMap = occlusionMap,
                        SmoothnessFromBase = smoothSource,
                        Metal = metal,
                        Smoothness = smoothness,
                        OcclusionStrength = occlusionStrength,
                    };
                    string key = "pack " + metal.ToString("R") + " " + smoothness.ToString("R") + " " + occlusionStrength.ToString("R");
                    string label = metalMap != null ? metalMap.name : occlusionMap != null ? occlusionMap.name : Name;
                    d.Packed = Converted(metalMap, occlusionMap, F45T.Kind.Packed, key, smoothSource,
                        () => { var p = TextureConvert.Pack(input, out string w); return (p, w); }, Name + "_packed", label);
                }
                d.Roughness = 1f - smoothness;
                d.Metal = metal;

                if (material.IsKeywordEnabled("_EMISSION"))
                {
                    Color e = ColorOf("_EmissionColor");
                    d.Emission = EmissionOf(e);
                    if (TubeKitItemPreviewGUI.Emissive(e))
                        d.EmissionMap = ColorTexture(Tex("_EmissionMap"), F45T.Kind.Emission);
                }

                bool detail = (material.IsKeywordEnabled("_DETAIL_MULX2") || material.IsKeywordEnabled("_DETAIL_SCALED"))
                              && (Tex("_DetailAlbedoMap") != null || Tex("_DetailNormalMap") != null);
                bool height = material.IsKeywordEnabled("_PARALLAXMAP") && Tex("_ParallaxMap") != null;
                if (detail || height)
                    Info($"The game has no detail or height maps, so those of the material {Name} are left out.");
                if (d.Blend != "opaque")
                    Info($"The material {Name} is transparent. The game draws it as an unlit glow.");
                CheckRules(d);
                return d;
            }

            // ---- URP Simple Lit and Unlit: base map, color, cutout, cull, and blend

            internal PkgMaterial FromSimple(string id, string label, bool lit)
            {
                var d = new PkgMaterial { Id = id };
                ReadSurface(d);
                d.Color = ClampColor(ColorOf("_BaseColor"));
                SetTiling(d);
                if (lit) d.Roughness = 1f - Mathf.Clamp01(Float("_Smoothness", 0.5f));
                bool alpha = d.Cutout > 0f || d.Blend != "opaque";
                d.Base = ColorTexture(Tex("_BaseMap"), alpha ? F45T.Kind.ColorAlpha : F45T.Kind.Color);
                if (d.Blend != "opaque")
                    Info($"The material {Name} uses {label} and is transparent. The game draws it as an unlit glow.");
                else
                    Info($"The material {Name} uses {label}. The game lights every item with its standard shader, so it can look different there.");
                CheckRules(d);
                return d;
            }

            /// <summary>URP's surface type, blend, alpha clipping, and render face.</summary>
            void ReadSurface(PkgMaterial d)
            {
                bool transparent = Float("_Surface", 0f) > 0.5f;
                if (transparent)
                    d.Blend = Mathf.RoundToInt(Float("_Blend", 0f)) == 2 ? "additive" : "transparent";
                else if (Float("_AlphaClip", 0f) > 0.5f)
                    d.Cutout = Mathf.Clamp01(Float("_Cutoff", 0.5f));
                int cull = Mathf.RoundToInt(Float("_Cull", 2f));
                d.TwoSided = cull == 0;
                if (cull == 1)
                    Warning($"The material {Name} renders back faces only, which the game cannot. Set Render Face to Front or Both.");
            }

            void SetTiling(PkgMaterial d)
            {
                Vector2 s = material.GetTextureScale("_BaseMap");
                Vector2 o = material.GetTextureOffset("_BaseMap");
                d.Tiling = new[] { s.x, s.y };
                d.Offset = new[] { o.x, o.y };
            }

            /// <summary>The game's own limits, warned as the game warns.</summary>
            void CheckRules(PkgMaterial d)
            {
                var plan = MaterialRules.Decide(new MaterialInput
                {
                    HasBase = d.Base != null,
                    HasNormal = d.Normal != null,
                    HasPacked = d.Packed != null,
                    HasEmissionMap = d.EmissionMap != null,
                    Emission = new[] { d.Emission[0], d.Emission[1], d.Emission[2] },
                    Cutout = d.Cutout,
                    TwoSided = d.TwoSided,
                    Blend = d.Blend,
                });
                if (plan.DroppedEmission)
                    Warning($"The material {Name} is cut out and emissive. The game has no such variant, so it does not glow.");
            }

            // ---- textures

            /// <summary>A texture on the preview shader: already in the game's layout.</summary>
            string AsIs(Texture texture, F45T.Kind kind)
            {
                if (texture == null) return null;
                if (IsF45T(texture)) return Shipped(texture);
                bool linear = kind == F45T.Kind.Normal || kind == F45T.Kind.Packed;
                if (linear && TextureConvert.IsSrgb(texture))
                    Warning($"The texture {texture.name} on the material {Name} holds linear data but is imported as sRGB. Turn off sRGB (Color Texture) in its import settings.");
                return Converted(texture, null, kind, "copy", null,
                    () => { var p = TextureConvert.Copy(texture, !linear, out string w); return (p, w); });
            }

            /// <summary>A color or emission texture of a URP material.</summary>
            string ColorTexture(Texture texture, F45T.Kind kind)
            {
                if (texture == null) return null;
                if (IsF45T(texture)) return Shipped(texture);
                return Converted(texture, null, kind, "copy", null,
                    () => { var p = TextureConvert.Copy(texture, true, out string w); return (p, w); });
            }

            /// <summary>A URP normal map into the game's layout.</summary>
            string NormalTexture(Texture texture)
            {
                if (IsF45T(texture)) return Shipped(texture);
                if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) is TextureImporter importer
                    && importer.textureType != TextureImporterType.NormalMap && importer.sRGBTexture)
                    Warning($"The texture {texture.name} on the material {Name} is not imported as a normal map. Set its Texture Type to Normal map.");
                return Converted(texture, null, F45T.Kind.Normal, "normal", null,
                    () => { var p = TextureConvert.Normal(texture, out string w); return (p, w); });
            }

            static bool IsF45T(Texture texture)
            {
                string path = AssetDatabase.GetAssetPath(texture);
                return !string.IsNullOrEmpty(path) && path.EndsWith(".f45t", StringComparison.OrdinalIgnoreCase);
            }

            /// <summary>An imported .f45t file, byte for byte.</summary>
            string Shipped(Texture texture)
            {
                string path = AssetDatabase.GetAssetPath(texture);
                var key = ((UnityEngine.Object)texture, (UnityEngine.Object)null, (UnityEngine.Object)null, "file");
                if (cache.TryGetValue(key, out string done)) return done;
                string result = null;
                try
                {
                    byte[] bytes = File.ReadAllBytes(Path.GetFullPath(path));
                    result = build.AddTextureFile(Path.GetFileNameWithoutExtension(path), bytes);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Error($"The texture file {path} of {Of} could not be read ({e.Message}). Reimport it.");
                }
                cache[key] = result;
                return result;
            }

            /// <summary>A texture read through the conversion shader, compressed, and added once per build.</summary>
            string Converted(Texture a, Texture b, F45T.Kind kind, string mode, Texture c,
                Func<(TextureConvert.Pixels, string)> read, string fileName = null, string label = null)
            {
                var key = ((UnityEngine.Object)a, (UnityEngine.Object)b, (UnityEngine.Object)c, mode + " " + kind);
                if (cache.TryGetValue(key, out string done)) return done;
                string name = fileName ?? (a != null ? FileNameOf(a) : Name);
                string shown = label ?? (a != null ? a.name : Name);
                string result = null;
                var (pixels, why) = read();
                if (pixels == null)
                    Error($"The texture {shown} on {Of} could not be read ({why}).");
                else
                {
                    if (kind == F45T.Kind.Color)
                        for (int i = 0; i < pixels.Data.Length; i++) pixels.Data[i].a = 255;
                    byte[] file = F45T.FromPixels(pixels.Data, pixels.Width, pixels.Height, kind, out string fail);
                    if (file == null)
                        Error($"The texture {shown} on {Of} could not be converted ({fail}).");
                    else
                        result = build.AddTextureFile(name, file);
                }
                cache[key] = result;
                return result;
            }

            static string FileNameOf(Texture texture)
            {
                string path = AssetDatabase.GetAssetPath(texture);
                string name = string.IsNullOrEmpty(path) ? texture.name : Path.GetFileNameWithoutExtension(path);
                return string.IsNullOrEmpty(name) ? "texture" : name;
            }

            // ---- material values

            Texture Tex(string property) => material.HasProperty(property) ? material.GetTexture(property) : null;
            float Float(string property, float fallback) => material.HasProperty(property) ? material.GetFloat(property) : fallback;
            Color ColorOf(string property) => material.HasProperty(property) ? material.GetColor(property) : UnityEngine.Color.white;

            static float[] ClampColor(Color c)
            {
                return new[] { Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(c.a) };
            }

            static float[] EmissionOf(Color c)
            {
                return new[] { Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b), 1f };
            }
        }
    }
}
