// Materials and textures: URP materials to descriptions, the game's texture layouts,
// the preview and conversion shaders, the way back, and a render check.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class MaterialsTests
    {
        static PkgMaterial Export(Material m, out PackageBuild build)
        {
            build = new PackageBuild(new IssueList());
            var d = MaterialBridge.Export(m, m.name, build, m);
            T.Need(d != null, "MaterialBridge.Export never returns null");
            Issues.NoErrors(build.Issues, "export of " + m.name);
            return d;
        }

        static Texture2D Load(PackageBuild b, string path, string what)
        {
            T.Need(path != null, what + ": the slot is set");
            T.Need(b.Files.TryGetValue(path, out var bytes), what + ": the file " + path + " is held");
            T.Need(ImportFiles.ReadTexture(bytes, out _, out string why), what + ": the game's reader takes it: " + why);
            return T.Need(F45T.ToTexture(bytes, Path.GetFileNameWithoutExtension(path), out string why2), what + ": ToTexture: " + why2);
        }

        [TkTest]
        static void ShadersCompile()
        {
            var preview = Shader.Find(MaterialBridge.PreviewShader);
            T.True(preview != null, "Shader.Find(\"" + MaterialBridge.PreviewShader + "\")");
            if (preview) T.False(ShaderUtil.ShaderHasError(preview), "the preview shader has no error");
            var convert = Shader.Find("Hidden/TubeKit/Convert");
            T.True(convert != null, "Shader.Find(\"Hidden/TubeKit/Convert\")");
            if (convert) T.False(ShaderUtil.ShaderHasError(convert), "the conversion shader has no error");
        }

        [TkTest]
        static void SupportedShaders()
        {
            T.True(MaterialBridge.IsSupported(Shader.Find(MaterialBridge.PreviewShader)), "the preview shader");
            T.True(MaterialBridge.IsSupported(Shader.Find(Mats.Lit)), "URP Lit");
            T.True(MaterialBridge.IsSupported(Shader.Find(Mats.SimpleLit)), "URP Simple Lit");
            T.True(MaterialBridge.IsSupported(Shader.Find(Mats.Unlit)), "URP Unlit");
            T.False(MaterialBridge.IsSupported(Shader.Find("Sprites/Default")), "Sprites/Default");
        }

        [TkTest]
        static void LitWithEveryMap()
        {
            var art = Art.Shared;
            var m = Mats.LitAllMaps("Canvas", art, new Color(1f, 1f, 0f, 1f));
            var d = Export(m, out var b);
            T.Equal("Canvas", d.Id, "id");
            foreach (var (slot, path) in new[] { ("base", d.Base), ("normal", d.Normal), ("packed", d.Packed), ("emissionMap", d.EmissionMap) })
            {
                T.True(path != null && path.EndsWith(".f45t") && PackageReader.SafePath(path), slot + " is a .f45t path: " + path);
                T.True(path != null && b.Files.ContainsKey(path), slot + ": the file is held");
            }
            T.Near(new[] { 1f, 1f, 0f, 1f }, d.Color, 1e-3f, "color from _BaseColor");
            T.Near(0.8f, d.NormalScale, 1e-3f, "normalScale from _BumpScale");
            T.Near(new[] { 1f, 1f, 1f }, d.Emission.Take(3).ToArray(), 1e-3f, "emission from _EmissionColor");
            T.Equal("opaque", d.Blend, "blend");
            T.Near(0f, d.Cutout, 1e-4f, "cutout");
            T.Equal(false, d.TwoSided, "twoSided");
            var hd = default(ImportFiles.TexHeader);
            if (d.Base != null && b.Files.ContainsKey(d.Base) && ImportFiles.ReadTexture(b.Files[d.Base], out hd, out _))
            {
                T.Equal("256 x 256", hd.Width + " x " + hd.Height, "the base map keeps its size");
                T.Equal(false, hd.Linear, "the base map is sRGB");
                T.Equal(ImportFiles.FullMips(256, 256), hd.Mips, "the base map has every mip");
            }
            if (d.Normal != null && b.Files.ContainsKey(d.Normal) && ImportFiles.ReadTexture(b.Files[d.Normal], out hd, out _))
                T.Equal(true, hd.Linear, "the normal map is linear");
            if (d.Packed != null && b.Files.ContainsKey(d.Packed) && ImportFiles.ReadTexture(b.Files[d.Packed], out hd, out _))
                T.Equal(true, hd.Linear, "the packed map is linear");
        }

        [TkTest]
        static void LitScalarsWithoutMaps()
        {
            var m = Mats.Plain("Paint", new Color(0f, 1f, 0f, 1f), 0.25f, 0.5f);
            var d = Export(m, out var b);
            T.Equal(null, d.Base, "no base map");
            T.Equal(null, d.Normal, "no normal map");
            T.Equal(null, d.Packed, "no packed map: the scalars say it");
            T.Equal(null, d.EmissionMap, "no emission map");
            T.Near(0.75f, d.Roughness, 1e-3f, "roughness is 1 - smoothness");
            T.Near(0.5f, d.Metal, 1e-3f, "metal");
            T.Near(new[] { 0f, 1f, 0f, 1f }, d.Color, 1e-3f, "color");
            T.Equal(0, b.Files.Count, "no files");
        }

        [TkTest]
        static void NormalMapInGameLayout()
        {
            var art = Art.Shared;
            var m = Mats.Plain("Bumpy", Color.white);
            m.SetTexture("_BumpMap", art.NormalQuads);
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            var d = Export(m, out var b);
            var tex = Load(b, d.Normal, "normal map");
            try
            {
                T.Equal("64 x 64", tex.width + " x " + tex.height, "size");
                var px = Pixels.Read(tex, true, out int w, out int h);
                Pixels.SavePng(px, w, h, Path.Combine(Ctx.OutDir, "normal_game_layout.png"));
                // game layout: x in alpha, y in red, green, and blue, each as n * 0.5 + 0.5
                void Check(int cx, int cy, Vector3 n, string where)
                {
                    var c = Pixels.Mean(px, w, h, cx, cy, 4);
                    float x = n.x * 127.5f + 127.5f, y = n.y * 127.5f + 127.5f;
                    T.Near(x, c.w, 14f, where + ": x in alpha");
                    T.Near(y, c.x, 14f, where + ": y in red");
                    T.Near(y, c.y, 14f, where + ": y in green");
                    T.Near(y, c.z, 14f, where + ": y in blue");
                }
                Check(16, 16, Art.QuadFlat, "a flat region");
                Check(48, 16, Art.QuadXPlus, "a slope toward +x");
                Check(16, 48, Art.QuadYPlus, "a slope toward +y");
                Check(48, 48, Art.QuadXMinus, "a slope toward -x");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [TkTest]
        static void CanvasNormalMapConverts()
        {
            var art = Art.Shared;
            var m = Mats.Plain("Canvas", Color.white);
            m.SetTexture("_BumpMap", art.CanvasNormal);
            m.EnableKeyword("_NORMALMAP");
            var d = Export(m, out var b);
            var tex = Load(b, d.Normal, "normal map");
            try
            {
                T.Need(tex.width == 256 && tex.height == 256, "the converted map keeps the source's 256 x 256, got " + tex.width + " x " + tex.height);
                var px = Pixels.Read(tex, true, out int w, out int h);
                var src = Art.NormalFromHeight(256, 256, Art.CanvasHeight, 6f);
                // The height is 0.5 + 0.25 sin(x pi/4) sin(y pi/4): its x slope is steepest where x is a multiple of 4
                // (cos is +1 or -1) and y is 2 more than a multiple of 4 (sin is +1 or -1).
                int agree = 0, total = 0;
                for (int y = 2; y < h; y += 4)
                    for (int x = 0; x < w; x += 4)
                    {
                        int sx = src[y * 256 + x].r - 128, gx = px[y * w + x].a - 128;
                        if (Math.Abs(sx) < 40) continue;
                        total++;
                        if (Math.Sign(sx) == Math.Sign(gx)) agree++;
                    }
                T.True(total >= 1000, "points with a known steep x slope: " + total);
                T.True(agree >= total * 0.95f, "the x slope keeps its sign in alpha at " + agree + " of " + total + " points");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [TkTest]
        static void PackedMapLayout()
        {
            var art = Art.Shared;
            var m = Mats.Plain("Packed", Color.white);
            m.SetTexture("_MetallicGlossMap", art.MetalUniform);
            m.SetFloat("_Smoothness", 1f);
            m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetTexture("_OcclusionMap", art.OcclusionUniform);
            m.SetFloat("_OcclusionStrength", 1f);
            m.EnableKeyword("_OCCLUSIONMAP");
            var d = Export(m, out var b);
            var tex = Load(b, d.Packed, "packed map");
            try
            {
                var px = Pixels.Read(tex, true, out int w, out int h);
                var c = Pixels.Mean(px, w, h, w / 2, h / 2, 6);
                T.Near(128f, c.x, 12f, "occlusion in red");
                T.Near(255f - 64f, c.y, 12f, "roughness (1 - smoothness) in green");
                T.Near(200f, c.z, 12f, "metal in blue");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [TkTest]
        static void PackedMapFromMetalOnly()
        {
            var art = Art.Shared;
            var m = Mats.Plain("MetalOnly", Color.white);
            m.SetTexture("_MetallicGlossMap", art.MetalUniform);
            m.SetFloat("_Smoothness", 1f);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            var d = Export(m, out var b);
            var tex = Load(b, d.Packed, "packed map");
            try
            {
                var px = Pixels.Read(tex, true, out int w, out int h);
                var c = Pixels.Mean(px, w, h, w / 2, h / 2, 6);
                T.Near(255f, c.x, 12f, "no occlusion map: occlusion 1 in red");
                T.Near(191f, c.y, 12f, "roughness in green");
                T.Near(200f, c.z, 12f, "metal in blue");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        [TkTest]
        static void Cutout()
        {
            var m = Mats.Plain("Leaf", Color.white);
            m.SetTexture("_BaseMap", Art.Shared.CanvasColor);
            Mats.Cutout(m, 0.4f);
            var d = Export(m, out var b);
            T.Near(0.4f, d.Cutout, 1e-3f, "cutout from _Cutoff with alpha clipping on");
            T.Equal("opaque", d.Blend, "a cutout material is not see-through");
            var hd = default(ImportFiles.TexHeader);
            if (T.True(d.Base != null && b.Files.ContainsKey(d.Base) && ImportFiles.ReadTexture(b.Files[d.Base], out hd, out _), "the base map is written"))
                T.True(hd.Format == 4 || hd.Format == 12 || hd.Format == 25, "the base map keeps its alpha (RGBA32, DXT5, or BC7), got " + ImportFiles.FormatName(hd.Format));
            var plain = Mats.Plain("NoClip", Color.white);
            plain.SetFloat("_Cutoff", 0.7f);
            T.Near(0f, Export(plain, out _).Cutout, 1e-4f, "without alpha clipping, cutout is 0 whatever _Cutoff says");
        }

        [TkTest]
        static void TwoSided()
        {
            var m = Mats.Plain("Sheet", Color.white);
            Mats.TwoSided(m);
            T.Equal(true, Export(m, out _).TwoSided, "cull off is two-sided");
            var back = Mats.Plain("Solid", Color.white);
            back.SetFloat("_Cull", (float)CullMode.Back);
            T.Equal(false, Export(back, out _).TwoSided, "cull back is one-sided");
        }

        [TkTest]
        static void Transparent()
        {
            var m = Mats.Plain("Glass", new Color(1f, 1f, 1f, 0.5f));
            Mats.Transparent(m, 0);
            var d = Export(m, out _);
            T.Equal("transparent", d.Blend, "surface type Transparent with alpha blending");
            T.Near(0.5f, d.Color.Length == 4 ? d.Color[3] : -1f, 1e-3f, "the color keeps its alpha");
        }

        [TkTest]
        static void Additive()
        {
            var m = Mats.Plain("Glow", new Color(1f, 1f, 0f, 1f));
            Mats.Transparent(m, 2);
            T.Equal("additive", Export(m, out _).Blend, "surface type Transparent with additive blending");
            var u = new Material(Mats.Need(Mats.Unlit)) { name = "Lens" };
            u.SetColor("_BaseColor", new Color(1f, 0f, 1f, 1f));
            Mats.Transparent(u, 2);
            T.Equal("additive", Export(u, out _).Blend, "URP Unlit, additive");
        }

        [TkTest]
        static void SimpleLitAndUnlit()
        {
            var s = new Material(Mats.Need(Mats.SimpleLit)) { name = "Simple" };
            s.SetColor("_BaseColor", new Color(0f, 0f, 1f, 1f));
            s.SetTexture("_BaseMap", Art.Shared.CrateColor);
            var ds = Export(s, out var bs);
            T.Near(new[] { 0f, 0f, 1f, 1f }, ds.Color, 1e-3f, "Simple Lit color");
            T.True(ds.Base != null && bs.Files.ContainsKey(ds.Base), "Simple Lit base map");
            var hd = default(ImportFiles.TexHeader);
            if (ds.Base != null && bs.Files.ContainsKey(ds.Base) && ImportFiles.ReadTexture(bs.Files[ds.Base], out hd, out _))
                T.Equal("100 x 60", hd.Width + " x " + hd.Height, "a map whose size is not a multiple of 4 keeps its size");
            var u = new Material(Mats.Need(Mats.Unlit)) { name = "Flat" };
            u.SetColor("_BaseColor", new Color(1f, 0f, 0f, 1f));
            var du = Export(u, out _);
            T.Equal("Flat", du.Id, "Unlit exports");
        }

        [TkTest]
        static void UnsupportedShaderGivesGrayAndError()
        {
            var m = new Material(Shader.Find("Sprites/Default")) { name = "Sprite" };
            var b = new PackageBuild(new IssueList());
            var ctx = new GameObject("Holder");
            var d = MaterialBridge.Export(m, "Sprite", b, ctx);
            T.Need(d != null, "never null");
            var i = Issues.Expect(b.Issues, IssueLevel.Error, "an unsupported shader", "Sprite");
            Issues.ContextIs(i, ctx, "the issue names the context given");
            T.True(d.Color[0] == d.Color[1] && d.Color[1] == d.Color[2], "a plain gray description");
        }

        /// <summary>Writes .f45t files into the test's asset folder and loads them as the importer makes them.</summary>
        static Dictionary<string, Texture2D> ImportTextureFiles(Dictionary<string, byte[]> files)
        {
            var map = new Dictionary<string, Texture2D>();
            foreach (var kv in files)
            {
                string asset = Ctx.AssetDir + "/" + Path.GetFileName(kv.Key);
                File.WriteAllBytes(Files.Full(asset), kv.Value);
                AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
                map[kv.Key] = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
                T.Need(map[kv.Key] != null, "the .f45t file " + kv.Key + " imports as a texture");
            }
            return map;
        }

        [TkTest]
        static void ImportThenExportIsEqual()
        {
            var px = Art.CanvasColorPixels(64, 64);
            var files = new Dictionary<string, byte[]>
            {
                ["tex/canvas.f45t"] = F45T.FromPixels(px, 64, 64, F45T.Kind.ColorAlpha, out _),
                ["tex/canvas_n.f45t"] = F45T.FromPixels(Art.NormalFromHeight(64, 64, Art.CanvasHeight, 4f), 64, 64, F45T.Kind.Normal, out _),
                ["tex/canvas_p.f45t"] = F45T.FromPixels(Art.Fill(64, 64, new Color32(255, 100, 0, 255)), 64, 64, F45T.Kind.Packed, out _),
                ["tex/canvas_e.f45t"] = F45T.FromPixels(Art.EmissionPixels(64, 64), 64, 64, F45T.Kind.Emission, out _),
            };
            T.Need(files.Values.All(v => v != null), "the texture files were made");
            var textures = ImportTextureFiles(files);
            var d = new PkgMaterial
            {
                Id = "Canvas", Base = "tex/canvas.f45t", Normal = "tex/canvas_n.f45t", Packed = "tex/canvas_p.f45t", EmissionMap = "tex/canvas_e.f45t",
                Color = new[] { 0.9f, 0.8f, 0.7f, 1f }, NormalScale = 0.6f, Roughness = 0.4f, Metal = 0.2f, Emission = new[] { 2f, 1f, 0.5f, 1f },
                Cutout = 0.3f, TwoSided = true, Blend = "opaque", Tiling = new[] { 2f, 3f }, Offset = new[] { 0.25f, 0.5f },
            };
            var mat = MaterialBridge.Import(d, p => textures.TryGetValue(p, out var t) ? t : null);
            T.Need(mat != null, "Import made a material");
            T.Equal(MaterialBridge.PreviewShader, mat.shader.name, "on the preview shader");
            mat.name = "Canvas";
            var b = new PackageBuild(new IssueList());
            var e = MaterialBridge.Export(mat, "Canvas", b, mat);
            Issues.NoErrors(b.Issues, "export of the imported material");
            var diffs = DocDiff.Compare(Wrap(d), Wrap(e), 1e-4f, "Base", "Normal", "Packed", "EmissionMap");
            T.Empty(diffs, "differences in the description");
            foreach (var (slot, a, z) in new[] { ("base", d.Base, e.Base), ("normal", d.Normal, e.Normal), ("packed", d.Packed, e.Packed), ("emissionMap", d.EmissionMap, e.EmissionMap) })
            {
                if (!T.True(z != null && b.Files.ContainsKey(z), slot + ": the export names a file")) continue;
                T.True(Files.SameBytes(files[a], b.Files[z]), slot + ": a .f45t texture of the project is written back byte for byte");
            }
        }

        [TkTest]
        static void ImportThenExportEachBlend()
        {
            foreach (var blend in new[] { "opaque", "transparent", "additive" })
            {
                var d = new PkgMaterial { Id = "M_" + blend, Blend = blend, Color = new[] { 0.2f, 0.4f, 0.6f, 0.8f }, Roughness = 0.9f, Metal = 0.1f };
                var mat = MaterialBridge.Import(d, p => null);
                if (!T.True(mat != null, blend + ": Import")) continue;
                mat.name = d.Id;
                var b = new PackageBuild(new IssueList());
                var e = MaterialBridge.Export(mat, d.Id, b, mat);
                T.Empty(DocDiff.Compare(Wrap(d), Wrap(e), 1e-4f), blend + ": differences");
            }
        }

        static PkgDoc Wrap(PkgMaterial m)
        {
            var doc = new PkgDoc();
            doc.Materials.Add(m);
            return doc;
        }

        [TkTest]
        static void RenderCheck()
        {
            if (GraphicsSettings.defaultRenderPipeline == null)
            {
                var setup = Seam.ProjectSetupRunBatch();
                if (setup != null) Seam.Call(setup);
                T.Note(GraphicsSettings.defaultRenderPipeline == null ? "no render pipeline is assigned: drawn by the built-in renderer" : "Set Up Project assigned the render pipeline first");
            }
            var d = new PkgMaterial { Id = "Green", Color = new[] { 0.2f, 0.8f, 0.2f, 1f }, Roughness = 0.5f };
            var mat = T.Need(MaterialBridge.Import(d, p => null), "Import made a material");
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.GetComponent<MeshRenderer>().sharedMaterial = mat;
            var lightGo = new GameObject("Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.5f;
            lightGo.transform.rotation = Quaternion.Euler(40f, -30f, 0f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.2f, 0.2f, 0.2f);
            var camGo = new GameObject("Camera");
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 0f, -3f);
            cam.transform.LookAt(Vector3.zero);
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.fieldOfView = 30f;
            const int size = 256;
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            try
            {
                // shaders compile in the background, and a first draw uses a stand-in: the package's own way of drawing
                // with finished shaders is what the picture camera uses, so it is what is tested here
                FinalRender.Draw(cam, rt);
                T.Note("waited " + FinalRender.LastWait.ToString("F2") + " s for shader compiles");
                var px = Pixels.Read(rt, false, out int w, out int h);
                Pixels.SavePng(px, w, h, Path.Combine(Ctx.OutDir, "render_preview.png"));
                var c = Pixels.Mean(px, w, h, w / 2 - 10, h / 2 + 10, 6);
                T.Note("the sphere's color: " + c);
                T.True(c.x + c.y + c.z > 30f, "the sphere is not black: " + c);
                bool magenta = c.x > 200f && c.z > 200f && c.y < 60f;
                T.False(magenta, "the sphere is not magenta (a broken shader): " + c);
                T.True(c.y > c.x && c.y > c.z, "the sphere is green, as its material says: " + c);
                var corner = Pixels.Mean(px, w, h, 4, 4, 3);
                T.True(corner.x + corner.y + corner.z < 30f, "the background is the camera's black: " + corner);
            }
            finally
            {
                cam.targetTexture = null;
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
