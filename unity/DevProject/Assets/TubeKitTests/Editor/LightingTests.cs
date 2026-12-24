// The level feature "lighting" in TubeKit for Unity: what it reads of the maker's scene with Unity's own tools, what it
// writes into levels.json, and each check with its fix. Reflection probes so far: their placements are exported and read
// back, nothing of a probe's picture is, and the checks fire as they should. The sky: a skybox drawn into the cubemap
// file and drawn back from it matches face by face (the faces' order and the rows' order), the export writes it with the
// horizon's color beside it, and its checks. The ambient light from the Environment is written as Unity's probe.
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class LightingTests
    {
        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        static LvlLevel ExportAndRead(Scene scene, string folderName, out string json, out string folder)
        {
            EditorSceneManager.SaveScene(scene);
            folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new System.Collections.Generic.List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, items, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.Equal(0, doc.Warnings.Count, "the reader warns of nothing: " + string.Join(" | ", doc.Warnings));
            T.Need(doc.Levels.Count == 1, "one level read back");
            return doc.Levels[0];
        }

        static ReflectionProbe AddProbe(Scene scene, string name, Vector3 at)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            var rp = go.AddComponent<ReflectionProbe>();
            rp.size = new Vector3(8f, 4f, 8f);
            return rp;
        }

        /// <summary>
        /// Two Reflection Probes and one that is off: the two are written where they stand with what they cover, read
        /// back the same, no picture of theirs is in the package, minReader stays 1, and a level without one writes no
        /// "lighting" at all
        /// </summary>
        [TkTest]
        static void ReflectionProbesExport()
        {
            var scene = Starter("Reflections", out var level);
            var none = ExportAndRead(scene, "none", out string jsonNone, out _);
            T.False(jsonNone.Contains("\"lighting\""), "a level without probes writes no lighting");
            T.Equal(0, LightingFeature.Of(none).Reflections.Count, "and reads none back");

            var a = AddProbe(scene, "Probe A", new Vector3(1f, 1.5f, 2f));
            var b = AddProbe(scene, "Probe B", new Vector3(-6f, 2f, 0f));
            b.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            b.boxProjection = true;
            b.center = new Vector3(0f, 0.5f, 0f);
            b.size = new Vector3(6f, 3f, 12f);
            b.resolution = 256;
            b.importance = 4;
            b.blendDistance = 0.25f;
            b.intensity = 1.5f;
            b.nearClipPlane = 0.1f;
            b.farClipPlane = 60f;
            b.clearFlags = ReflectionProbeClearFlags.SolidColor;
            b.backgroundColor = new Color(0.2f, 0.3f, 0.4f, 1f);
            var off = AddProbe(scene, "Probe Off", Vector3.zero);
            off.enabled = false;
            var issues = Check(level);
            Issues.NoErrors(issues, "two probes");
            Issues.Expect(issues, IssueLevel.Info, "the probe that is off", "Probe Off", "is off, so it is left out");
            // (Issues.Find matches any one of its phrases, so the note is found by its own words)
            var leftOut = issues.FirstOrDefault(i => i.Message != null && i.Message.StartsWith("Left out, as the game's levels", System.StringComparison.Ordinal));
            T.True(leftOut == null || leftOut.Message.IndexOf("reflection", System.StringComparison.OrdinalIgnoreCase) < 0, "reflection probes are not in the left out note: " + (leftOut != null ? leftOut.Message : "no such note"));
            T.True(issues.All(i => i.Message == null || !i.Message.StartsWith("Light probe groups and reflection probes are left out", System.StringComparison.Ordinal)), "no note that reflection probes are left out");

            var l = ExportAndRead(scene, "two", out string json, out string folder);
            var refl = LightingFeature.Of(l).Reflections;
            T.Need(refl.Count == 2, "two probes read back, the one that is off left out");
            var ra = refl.First(r => r.Pos[0] == 1f);
            var rb = refl.First(r => r.Pos[0] == -6f);
            T.Near(new[] { 1f, 1.5f, 2f }, ra.Pos, 1e-5f, "probe A stands where it stood");
            T.Near(new[] { 8f, 4f, 8f }, ra.Size, 1e-5f, "probe A's box");
            T.False(ra.BoxProjection, "probe A has no box projection");
            T.Equal(128, ra.Resolution, "probe A: Unity's default resolution 128");
            T.True(ra.Background == null, "probe A sees the sky");
            T.True(rb.BoxProjection, "probe B has box projection");
            T.Near(new[] { 0f, 0.7071068f, 0f, 0.7071068f }, rb.Rot, 1e-4f, "probe B's turn");
            T.Near(new[] { 0f, 0.5f, 0f }, rb.Center, 1e-5f, "probe B's center");
            T.Near(new[] { 6f, 3f, 12f }, rb.Size, 1e-5f, "probe B's box");
            T.Equal(256, rb.Resolution, "probe B's resolution");
            T.Equal(4, rb.Importance, "probe B's importance");
            T.Near(0.25f, rb.BlendDistance, 1e-5f, "probe B's blend distance");
            T.Near(1.5f, rb.Intensity, 1e-5f, "probe B's intensity");
            T.Near(0.1f, rb.Near, 1e-5f, "probe B's near clip");
            T.Near(60f, rb.Far, 1e-5f, "probe B's far clip");
            T.Near(new[] { 0.2f, 0.3f, 0.4f, 1f }, rb.Background, 1e-5f, "probe B clears to its color");
            T.True(json.Contains("\"lighting\""), "levels.json has lighting");
            T.True(json.Contains("\"minReader\": 1,"), "minReader stays 1: an older TubeKit shows the level without its reflections");
            T.False(Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Any(f => f.EndsWith(".f45c")), "no cubemap is carried: the game renders the probes");
        }

        /// <summary>each check of a reflection probe fires on the probe it names, and its fix clears it</summary>
        [TkTest]
        static void ReflectionProbeChecks()
        {
            var scene = Starter("ReflectionChecks", out var level);
            var p = AddProbe(scene, "Flat Probe", new Vector3(0f, 1f, 0f));
            p.size = new Vector3(5f, 0f, 5f);
            var flat = Issues.Expect(Check(level), IssueLevel.Error, "a probe of size 0", "Flat Probe", "size of 0");
            T.Need(flat != null && flat.Fix != null, "a fix gives it a size");
            flat.Fix();
            T.True(p.size.y > 0f, "the fix gives it a size");
            Issues.NoErrors(Check(level), "after the size fix");

            p.resolution = 2048;
            var big = Issues.Expect(Check(level), IssueLevel.Error, "a resolution of 2048", "Flat Probe", "2048", "MB");
            T.Need(big != null && big.FixLabel == "Set Resolution to 512", "a fix sets 512");
            big.Fix();
            T.Equal(512, p.resolution, "512 after the fix");
            Issues.NoErrors(Check(level), "after the resolution fix");
            p.resolution = 1024;
            var large = Issues.Expect(Check(level), IssueLevel.Warning, "a resolution of 1024", "Flat Probe", "1024");
            T.Need(large != null && large.Fix != null, "a fix for 1024 too");
            large.Fix();
            T.Equal(512, p.resolution, "512 after that fix");

            p.mode = ReflectionProbeMode.Custom;
            T.True(Issues.Find(Check(level), IssueLevel.Info, "is Custom") == null, "a Custom probe without its own cubemap needs no note");
            var cube = new Cubemap(16, TextureFormat.RGBA32, false) { name = "Test cubemap" };
            p.customBakedTexture = cube;
            Issues.Expect(Check(level), IssueLevel.Info, "a Custom probe's own cubemap", "Flat Probe", "is Custom", "not used");
            p.customBakedTexture = null;
            Object.DestroyImmediate(cube);
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.EveryFrame;
            Issues.Expect(Check(level), IssueLevel.Info, "a probe Unity refreshes every frame", "Flat Probe", "renders it once");
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;

            for (int i = 0; i < 32; i++) AddProbe(scene, "Many " + i, new Vector3(i * 3f, 1f, 10f));
            Issues.Expect(Check(level), IssueLevel.Warning, "more probes than the game blends", "33 Reflection Probes", "at most 32");
            for (int i = 32; i < 64; i++) AddProbe(scene, "Many " + i, new Vector3(i * 3f, 1f, 10f));
            Issues.Expect(Check(level), IssueLevel.Error, "more probes than a level may have", "65 Reflection Probes", "at most 64");
        }

        // ------------------------------------------------------------------------------------------------ the sky

        /// <summary>a skybox on Unity's Skybox/Cubemap with the gate's faces, made in RGBAHalf, rows as the data lies</summary>
        static Material GateSky(out Cubemap source)
        {
            int n = LightingGate.Size;
            source = new Cubemap(n, TextureFormat.RGBAHalf, false) { name = "Gate sky" };
            for (int f = 0; f < 6; f++)
            {
                var a = LightingGate.SkyFace(f);
                var half = new ushort[a.Length];
                for (int i = 0; i < a.Length; i++) half[i] = Mathf.FloatToHalf(a[i]);
                source.SetPixelData(half, 0, (CubemapFace)f);
            }
            source.Apply(false, false);
            var shader = Shader.Find("Skybox/Cubemap");
            T.Need(shader != null, "Unity has Skybox/Cubemap");
            var m = new Material(shader) { name = "Gate sky" };
            m.SetTexture("_Tex", source);
            return m;
        }

        static float MeanDiff(float[] a, float[] b, bool flipB, int n)
        {
            double d = 0, sum = 0;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    for (int ch = 0; ch < 3; ch++)
                    {
                        int oa = (y * n + x) * 4 + ch, ob = ((flipB ? n - 1 - y : y) * n + x) * 4 + ch;
                        d += Mathf.Abs(a[oa] - b[ob]);
                        sum += Mathf.Abs(a[oa]);
                    }
            return (float)(d / System.Math.Max(1e-6, sum));
        }

        /// <summary>
        /// The gate's sky drawn into faces: each face has its own color (the faces' order), the white square lies where the
        /// cubemap's data starts (the rows' order), and the faces drawn back from the BC6H file match the first ones
        /// </summary>
        [TkTest]
        static void SkyRoundTrip()
        {
            int n = LightingGate.Size;
            var mat = GateSky(out var source);
            try
            {
                var faces = LightingSky.Faces(mat, n, out string why);
                T.Need(faces != null, "the sky is drawn: " + why);
                for (int f = 0; f < 6; f++)
                {
                    // the middle of the face's right half: the face's own color, at least 1.2 times (0.25 + 1.75 x 0.75)
                    int o = ((n / 2) * n + n * 3 / 4) * 4;
                    var got = new Color(faces[f][o], faces[f][o + 1], faces[f][o + 2]);
                    var want = LightingGate.FaceColors[f] * (0.25f + 1.75f * (n * 3 / 4) / (n - 1f));
                    T.Near(new[] { want.r, want.g, want.b }, new[] { got.r, got.g, got.b }, 0.15f * Mathf.Max(want.r, want.g, want.b), "face " + f + " has its own color");
                    int corner = (2 * n + 2) * 4, other = ((n - 3) * n + 2) * 4;
                    T.True(faces[f][corner] > 3f && faces[f][corner + 2] > 3f, "face " + f + ": the white square is where the data starts (" + faces[f][corner] + "), the rows go into the cubemap in its order");
                    T.True(faces[f][other] < 3f, "face " + f + ": and not at the other end of the rows (" + faces[f][other] + ")");
                }
                var file = LightingSky.CubemapFile(faces, n, out why);
                T.Need(file != null, "the cubemap file is written: " + why);
                T.Equal(24 + 6 * (n / 4) * (n / 4) * 16, file.Length, "the file holds six BC6H faces with no mips");
                var back = LightingSky.Load(file, out why);
                T.Need(back != null, "the file loads as the game loads it: " + why);
                var mat2 = new Material(mat.shader);
                mat2.SetTexture("_Tex", back);
                var again = LightingSky.Faces(mat2, n, out why);
                T.Need(again != null, "the sky is drawn from the file: " + why);
                for (int f = 0; f < 6; f++)
                {
                    float same = MeanDiff(faces[f], again[f], false, n), flipped = MeanDiff(faces[f], again[f], true, n);
                    T.True(same < 0.06f, "face " + f + " drawn from the BC6H file matches the skybox: " + same.ToString("0.000") + " apart (" + flipped.ToString("0.000") + " with the rows the other way)");
                }
                Object.DestroyImmediate(mat2);
                Object.DestroyImmediate(back);
            }
            finally
            {
                Object.DestroyImmediate(mat);
                Object.DestroyImmediate(source);
            }
        }

        /// <summary>
        /// Sky on Skybox and Ambient on Environment: the cubemap file is written at the Sky Size, the horizon's color and
        /// the Environment's mean color stand beside them, minReader stays 1, and the checks for no skybox, a fog far from
        /// the horizon, and a black Environment fire with their fixes
        /// </summary>
        [TkTest]
        static void SkyExportsAndChecks()
        {
            var scene = Starter("SkyLevel", out var level);
            SceneManager.SetActiveScene(scene);
            var mat = GateSky(out var source);
            try
            {
                level.sky = LevelSky.Skybox;
                RenderSettings.skybox = null;
                var none = Issues.Expect(Check(level), IssueLevel.Error, "Skybox with no skybox", "no Skybox Material");
                T.Need(none != null && none.FixLabel == "Use Color", "a fix sets Sky to Color");
                RenderSettings.skybox = mat;
                level.fog = LevelFog.Fog;
                level.fogColor = Color.black;
                var fog = Issues.Expect(Check(level), IssueLevel.Warning, "a fog far from the horizon", "never draws fog over the sky");
                T.Need(fog != null && fog.Fix != null, "a fix sets the fog's color");
                fog.Fix();
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "never draws fog over the sky") == null, "no warning after the fix");
                level.fog = LevelFog.None;

                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = new Color(0.6f, 0.7f, 0.9f);
                RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.4f);
                RenderSettings.ambientGroundColor = new Color(0.2f, 0.15f, 0.1f);
                level.ambient = LevelAmbient.Environment;
                level.skySize = LevelSkySize.Size512;
                var l = ExportAndRead(scene, "sky", out string json, out string folder);
                var part = LightingFeature.Of(l);
                T.Need(part.Sky != null, "the sky is read back");
                string file = Path.Combine(folder, part.Sky.Cubemap.Replace('/', Path.DirectorySeparatorChar));
                T.True(File.Exists(file), "its cubemap file is in the package: " + part.Sky.Cubemap);
                T.Equal((long)(24 + 6 * 128 * 128 * 16), new FileInfo(file).Length, "512 x 512 a face in BC6H");
                T.True(l.Sky != null && l.Sky[0] >= 0f && l.Sky[0] <= 1f, "the horizon's color stands beside it as the sky color");
                T.True(part.AmbientProbe != null && part.AmbientProbe.Length == 27, "the Environment's light is written as 27 numbers");
                T.True(l.Ambient != null && l.Ambient[1] > 0.05f, "its mean color stands beside it as the ambient color");
                T.True(json.Contains("\"minReader\": 1,"), "minReader stays 1: an older TubeKit shows the sky color");

                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                RenderSettings.ambientProbe = new SphericalHarmonicsL2();
                Issues.Expect(Check(level), IssueLevel.Warning, "a black Environment", "Environment Lighting is black");
            }
            finally
            {
                RenderSettings.skybox = null;
                Object.DestroyImmediate(mat);
                Object.DestroyImmediate(source);
            }
        }

        // ------------------------------------------------------------------------------------------------ lightmaps

        /// <summary>
        /// the worst difference of two pictures' colors, relative with a floor of 0.25 (as an eye sees a lightmap), and
        /// where: the texel, the channel, and both values
        /// </summary>
        static double Worst(float[] a, float[] b, int n, out string where)
        {
            double worst = 0;
            where = "none";
            for (int i = 0; i < a.Length; i++)
            {
                if (i % 4 == 3) continue;
                double e = System.Math.Abs(a[i] - b[i]) / System.Math.Max(0.25, a[i]);
                if (e <= worst) continue;
                worst = e;
                int t = i / 4;
                where = "texel (" + (t % n) + ", " + (t / n) + ") " + "rgb"[i % 4] + ": " + a[i].ToString("0.000") + " and " + b[i].ToString("0.000");
            }
            return worst;
        }

        /// <summary>
        /// a lightmap in half floats as a bake gives it: light of two colors, warm on the left and cool on the right, each
        /// fading with distance (up to 3), so within a few texels the color changes along one line, as BC6H stores it
        /// </summary>
        static Texture2D FakeLightmap(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBAHalf, false, true) { name = "Fake lightmap" };
            var a = new ushort[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f), v = y / (n - 1f);
                    float warm = 3f / (1f + 12f * ((u - 0.2f) * (u - 0.2f) + (v - 0.5f) * (v - 0.5f)));
                    float cool = 2f / (1f + 12f * ((u - 0.8f) * (u - 0.8f) + (v - 0.6f) * (v - 0.6f)));
                    int o = (y * n + x) * 4;
                    a[o] = Mathf.FloatToHalf(0.05f + warm * 1f + cool * 0.1f);
                    a[o + 1] = Mathf.FloatToHalf(0.05f + warm * 0.3f + cool * 0.3f);
                    a[o + 2] = Mathf.FloatToHalf(0.05f + warm * 0.05f + cool * 1f);
                    a[o + 3] = Mathf.FloatToHalf(1f);
                }
            t.SetPixelData(a, 0);
            t.Apply(false, false);
            return t;
        }

        /// <summary>a cube that a bake lightmapped: its own mesh with second UVs, its place in lightmap 0</summary>
        static MeshRenderer LitCube(Scene scene, string name, Vector3 at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            var mf = go.GetComponent<MeshFilter>();
            var mesh = Object.Instantiate(mf.sharedMesh);
            mesh.name = name + " mesh";
            var uv = new System.Collections.Generic.List<Vector2>();
            mesh.GetUVs(0, uv);
            mesh.SetUVs(1, uv);
            mf.sharedMesh = mesh;
            var mr = go.GetComponent<MeshRenderer>();
            mr.lightmapIndex = 0;
            mr.lightmapScaleOffset = new Vector4(0.5f, 0.5f, 0.25f, 0.25f);
            return mr;
        }

        static void NoBake()
        {
            LightmapSettings.lightmaps = new LightmapData[0];
            LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
        }

        /// <summary>
        /// A bake made up in the editor (a half float lightmap set on the scene and a cube's place in it): the cube goes as a
        /// mesh with its second UVs and its place, the lightmap as BC6H that draws back within a few percent of the
        /// lightmap's own values, minReader is 2, and a Baked light is not a light of the level
        /// </summary>
        [TkTest]
        static void LightmapsExport()
        {
            var scene = Starter("Baked", out var level);
            SceneManager.SetActiveScene(scene);
            var map = FakeLightmap(64);
            try
            {
                var mr = LitCube(scene, "Lit Cube", new Vector3(0f, 0.5f, 3f));
                var lamp = new GameObject("Baked Lamp");
                SceneManager.MoveGameObjectToScene(lamp, scene);
                var light = lamp.AddComponent<Light>();
                light.type = LightType.Point;
                light.lightmapBakeType = LightmapBakeType.Baked;
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = map } };
                LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
                var issues = Check(level);
                Issues.NoErrors(issues, "a level with a bake");
                T.True(Issues.Find(issues, IssueLevel.Warning, "baked lightmaps") == null, "no warning that the game does not load lightmaps");
                T.True(Issues.Find(issues, IssueLevel.Error, "is Baked") == null, "a Baked light is no error");
                var l = ExportAndRead(scene, "baked", out string json, out string folder);
                var part = LightingFeature.Of(l);
                T.Need(part.Lightmaps.Count == 1, "one lightmap read back");
                T.False(part.Directional, "non-directional");
                T.True(json.Contains("\"minReader\": 2,"), "minReader 2: without its lightmaps the level is dark");
                var node = l.Nodes.FirstOrDefault(n => n.Name == "Lit Cube");
                T.Need(node != null, "the cube is a node");
                var lm = node.Parts.Get<LvlNodeLightmap>();
                T.Need(lm != null, "the cube has its place in the lightmap");
                T.Equal(0, lm.Index, "in lightmap 0");
                T.Near(new[] { 0.5f, 0.5f, 0.25f, 0.25f }, lm.ScaleOffset, 1e-6f, "with Unity's scale and offset");
                T.True(node.Mesh.HasValue && node.Primitive == null, "the cube goes as a mesh, not as the game's shape");
                T.False(l.Nodes.Any(n => n.Name == "Baked Lamp" && n.Light != null), "the Baked light is not a light of the level");
                var bytes = File.ReadAllBytes(Path.Combine(folder, part.Lightmaps[0].Color.Replace('/', Path.DirectorySeparatorChar)));
                T.True(ImportFiles.ReadTexture(bytes, out var h, out string why) && h.Format == 24 && h.Width == 64 && h.Mips == 1 && h.Linear, "BC6H, 64 x 64, linear, no mips: " + why);
                var back = F45T.ToTexture(bytes, "back", out why);
                T.Need(back != null, "the file loads: " + why);
                var a = LightingBake.Read(map, true, out _);
                var b = LightingBake.Read(back, true, out _);
                // Unity's own BC6H of the same pixels, with no file between: the file must draw exactly as it does
                var direct = Object.Instantiate(map);
                EditorUtility.CompressTexture(direct, TextureFormat.BC6H, TextureCompressionQuality.Best);
                var d = LightingBake.Read(direct, true, out _);
                Object.DestroyImmediate(direct);
                T.True(Worst(b, d, 64, out _) < 1e-3, "the file draws exactly as Unity's own BC6H of the lightmap: the file is packed right (" + Worst(b, d, 64, out string same) + " apart, " + same + ")");
                T.True(Worst(a, b, 64, out string at) < 0.08, "the BC6H lightmap draws back within 8 percent of every value (a floor of 0.25): " + Worst(a, b, 64, out _).ToString("0.000") + " at " + at);
                Object.DestroyImmediate(back);
            }
            finally
            {
                NoBake();
                Object.DestroyImmediate(map);
            }
        }

        /// <summary>Directional mode: each lightmap goes with its direction map in BC7</summary>
        [TkTest]
        static void LightmapsDirectional()
        {
            var scene = Starter("BakedDir", out var level);
            SceneManager.SetActiveScene(scene);
            var map = FakeLightmap(64);
            var dir = new Texture2D(64, 64, TextureFormat.RGBA32, false, true) { name = "Fake direction" };
            try
            {
                var px = new Color32[64 * 64];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(128, 255, 128, 200);
                dir.SetPixels32(px);
                dir.Apply(false, false);
                LitCube(scene, "Lit Cube", new Vector3(0f, 0.5f, 3f));
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = map, lightmapDir = dir } };
                LightmapSettings.lightmapsMode = LightmapsMode.CombinedDirectional;
                var l = ExportAndRead(scene, "dir", out string json, out string folder);
                var part = LightingFeature.Of(l);
                T.True(part.Directional, "directional");
                T.Need(part.Lightmaps.Count == 1 && part.Lightmaps[0].Dir != null, "with a direction map");
                var bytes = File.ReadAllBytes(Path.Combine(folder, part.Lightmaps[0].Dir.Replace('/', Path.DirectorySeparatorChar)));
                T.True(ImportFiles.ReadTexture(bytes, out var h, out _) && h.Format == 25 && h.Linear, "the direction map is BC7 and linear");
                T.True(json.Contains("\"mode\": \"directional\""), "levels.json says directional");
            }
            finally
            {
                NoBake();
                Object.DestroyImmediate(map);
                Object.DestroyImmediate(dir);
            }
        }

        /// <summary>the checks of a bake: not full HDR, a lightmapped object that moves, a mesh without second UVs, and a Baked light with no bake</summary>
        [TkTest]
        static void LightmapChecks()
        {
            var scene = Starter("BakeChecks", out var level);
            SceneManager.SetActiveScene(scene);
            var map = FakeLightmap(64);
            var ldr = new Texture2D(64, 64, TextureFormat.RGBA32, false, true) { name = "Low quality lightmap" };
            try
            {
                var lamp = new GameObject("Baked Lamp");
                SceneManager.MoveGameObjectToScene(lamp, scene);
                var light = lamp.AddComponent<Light>();
                light.lightmapBakeType = LightmapBakeType.Baked;
                var nobake = Issues.Expect(Check(level), IssueLevel.Warning, "a Baked light with no bake", "Baked Lamp", "no bake yet");
                T.Need(nobake != null && nobake.FixLabel == "Set to Realtime", "a fix sets it to Realtime");

                var mr = LitCube(scene, "Lit Cube", new Vector3(0f, 0.5f, 3f));
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = ldr } };
                Issues.Expect(Check(level), IssueLevel.Error, "a lightmap that is not full HDR", "not full HDR", "High Quality");
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = map } };
                Issues.NoErrors(Check(level), "with a full HDR lightmap");

                var mover = new GameObject("Door");
                SceneManager.MoveGameObjectToScene(mover, scene);
                mover.AddComponent<Animator>();
                mr.transform.SetParent(mover.transform, true);
                var moves = Issues.Expect(Check(level), IssueLevel.Error, "a lightmapped object that moves", "Lit Cube", "moves in the game");
                T.Need(moves != null && moves.FixLabel == "Clear Contribute GI", "a fix clears Contribute GI");
                mr.transform.SetParent(null, true);

                mr.GetComponent<MeshFilter>().sharedMesh.uv2 = null;
                mr.lightmapIndex = 0;
                Issues.Expect(Check(level), IssueLevel.Error, "a lightmapped mesh without second UVs", "no second UVs");
                mr.lightmapIndex = 3;
                Issues.Expect(Check(level), IssueLevel.Error, "a bake out of date", "out of date");
            }
            finally
            {
                NoBake();
                Object.DestroyImmediate(map);
                Object.DestroyImmediate(ldr);
            }
        }

        // ------------------------------------------------------------------------------------------------ light probes

        /// <summary>a Light Probe Group with no bake: a warning with a Bake fix, and the group is not in the left out note</summary>
        [TkTest]
        static void LightProbesWithoutBake()
        {
            var scene = Starter("Probes", out var level);
            SceneManager.SetActiveScene(scene);
            NoBake();
            var go = new GameObject("Probe Grid");
            SceneManager.MoveGameObjectToScene(go, scene);
            var g = go.AddComponent<LightProbeGroup>();
            g.probePositions = new[] { Vector3.zero, Vector3.one, new Vector3(2f, 0f, 0f), new Vector3(0f, 2f, 1f) };
            var issues = Check(level);
            if (LightmapSettings.lightProbes == null || LightmapSettings.lightProbes.count == 0)
            {
                var w = Issues.Expect(issues, IssueLevel.Warning, "a Light Probe Group with no bake", "no bake yet");
                T.Need(w != null && w.FixLabel == "Bake", "a fix bakes");
            }
            else T.Note("the project has light probes of another bake loaded, so the no-bake warning is not checked");
            T.True(issues.All(i => i.Message == null || !i.Message.StartsWith("Light probe groups and reflection probes are left out", System.StringComparison.Ordinal)), "Light Probe Groups are not left out");
        }

        // ------------------------------------------------------------------------------------------------ URP's own data

        /// <summary>
        /// URP adds its data component to every Light a bake or the inspector touches, and to Cameras: it is not a script
        /// of the maker's, so the left out note does not name "scripts" for it (a Camera is still named as a camera)
        /// </summary>
        [TkTest]
        static void PipelineDataIsNoScript()
        {
            var scene = Starter("PipelineData", out var level);
            SceneManager.SetActiveScene(scene);
            System.Type lightData = null, cameraData = null;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                lightData = lightData ?? a.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalLightData");
                cameraData = cameraData ?? a.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");
            }
            if (lightData == null || cameraData == null) T.Skip("URP is not in the project");
            var lamp = new GameObject("Lamp");
            SceneManager.MoveGameObjectToScene(lamp, scene);
            lamp.transform.position = new Vector3(0f, 3f, 3f);
            lamp.AddComponent<Light>().type = LightType.Point;
            if (lamp.GetComponent(lightData) == null) lamp.AddComponent(lightData);
            var cam = new GameObject("Spare Camera");
            SceneManager.MoveGameObjectToScene(cam, scene);
            cam.AddComponent<Camera>();
            if (cam.GetComponent(cameraData) == null) cam.AddComponent(cameraData);
            cam.AddComponent<BoxCollider>();
            T.True(LevelPass.IsPipelineData(lamp.GetComponent(lightData)) && LevelPass.IsPipelineData(cam.GetComponent(cameraData)), "both are URP's own data");
            var note = Check(level).FirstOrDefault(i => i.Message != null && i.Message.StartsWith("Left out, as the game's levels", System.StringComparison.Ordinal));
            T.True(note != null && note.Message.Contains("cameras"), "the camera is still left out by name: " + (note != null ? note.Message : "no note"));
            T.False(note != null && note.Message.Contains("scripts"), "URP's data of the Light and the Camera are not scripts: " + (note != null ? note.Message : "no note"));
        }

        /// <summary>a float one step above or below, as a round trip through Unity may leave it</summary>
        static float Step(float f, int steps)
        {
            if (f == 0f) return steps * float.Epsilon;
            return System.BitConverter.Int32BitsToSingle(System.BitConverter.SingleToInt32Bits(f) + (f > 0f ? steps : -steps));
        }

        static Vector3 Step(Vector3 v, int steps) => new Vector3(Step(v.x, steps), Step(v.y, steps), Step(v.z, steps));

        /// <summary>
        /// a position as Unity 6000.3 bakes a light probe's: cut to whole centimeters, per axis, toward zero, in floats,
        /// (int)(x * 100f) * 0.01f. It gives every measured case to the last bit (2.6 stays 2.5999999, -10.1 becomes
        /// -10.0999994, 8.9 becomes 8.889999)
        /// </summary>
        static float Cut(float f)
        {
            // each product rounded to a float by hand: the product of two floats is exact in a double, so rounding it to
            // a float gives the float product, whatever precision the JIT carries a float expression in (Unity's Mono
            // kept 2.6f * 100f above the float's 260 and cut it to 259)
            float hundred = (float)((double)f * 100.0);
            int whole = (int)hundred;
            return (float)((double)whole * (double)0.01f);
        }

        static Vector3 Cut(Vector3 v) => new Vector3(Cut(v.x), Cut(v.y), Cut(v.z));

        /// <summary>
        /// Whether a bake is current, as a set of baked places against the placed ones. Unity cuts each baked probe to whole
        /// centimeters toward zero, so the cases are the real ones measured on the showcase's bake: 8.9 (the float 8.8999996,
        /// cut a full centimeter to 8.89), 1.04992747, -10.1 (toward zero, not down), and 5.07981348. Tree probes (more
        /// baked than placed) and two placed probes cut to one (fewer) are current. A probe moved 2 cm, or 5 mm across a
        /// centimeter line, is missing, with its distance to the nearest baked probe. Round coordinates one float step off,
        /// and a lattice of 1,220 probes on a slope, baked as Unity bakes them, are all found
        /// </summary>
        [TkTest]
        static void LightProbesAgainstTheBake()
        {
            // the measured cases, word for word: placed, and as Unity baked it
            var real = new[]
            {
                (new Vector3(0f, 1.04992747f, -35f), new Vector3(0f, 1.04f, -35f)),
                (new Vector3(-40f, 5.07981348f, 10f), new Vector3(-40f, 5.06999969f, 10f)),
                (new Vector3(-8f, 2.6f, 8.9f), new Vector3(-8f, 2.6f, 8.889999f)),
                (new Vector3(-10.1f, 1f, 8.9f), new Vector3(-10.0999994f, 1f, 8.889999f)),
                (new Vector3(5.5f, 1.2f, -9f), new Vector3(5.5f, 1.19999993f, -9f)),
            };
            foreach (var (pl, bk) in real)
            {
                T.Near(new[] { bk.x, bk.y, bk.z }, new[] { Cut(pl).x, Cut(pl).y, Cut(pl).z }, 1e-6f, "the cut of " + pl.ToString("F8") + " is Unity's " + bk.ToString("F8"));
                T.Equal(0, LightingFeature.MissingProbes(new[] { pl }, new[] { bk }, out _, out float n, out _), "the probe at " + pl.ToString("F8") + " is found in Unity's bake of it (" + n + " m)");
            }

            var placed = new System.Collections.Generic.List<Vector3>();
            for (int x = 0; x < 4; x++) for (int z = 0; z < 3; z++) placed.Add(new Vector3(x * 2f + 0.007f, 1.0499f, z * 2f - 0.3333f));
            var baked = placed.Select(Cut).ToList();
            // trees: the bake holds every placed probe and 5 more
            var trees = new System.Collections.Generic.List<Vector3>(baked);
            for (int i = 0; i < 5; i++) trees.Add(new Vector3(10f + i, 0.5f, 10f));
            T.Equal(0, LightingFeature.MissingProbes(placed, trees, out _, out _, out int added), "a bake with tree probes is current");
            T.Equal(5, added, "its 5 tree probes are counted as Unity's own additions");
            // two placed probes that cut to one baked probe: both found, none added
            var pair = new[] { new Vector3(3.001f, 1.004f, 2.002f), new Vector3(3.008f, 1.009f, 2.006f) };
            var one = new[] { Cut(pair[0]) };
            T.True(Cut(pair[0]) == Cut(pair[1]), "the two cut to one place, " + Cut(pair[0]).ToString("F4"));
            T.Equal(0, LightingFeature.MissingProbes(pair, one, out _, out _, out added), "both are found in the one baked probe");
            T.Equal(0, added, "and nothing is counted as added");
            // moved 2 cm after the bake
            var moved = new[] { placed[0] + new Vector3(0f, 0.02f, 0f) };
            T.Equal(1, LightingFeature.MissingProbes(moved, baked, out var first, out float near, out _), "a probe moved 2 cm is missing");
            T.Near(new[] { moved[0].x, moved[0].y, moved[0].z }, new[] { first.x, first.y, first.z }, 1e-5f, "it is named");
            T.True(near > 0.015f && near < 0.04f, "with its distance to the nearest baked probe: " + near + " m");
            // moved 5 mm across a centimeter line: baked at 0.99 from 0.998, now at 1.003
            var across = new[] { new Vector3(0.998f + 0.005f, 2f, 3f) };
            T.Equal(1, LightingFeature.MissingProbes(across, new[] { Cut(new Vector3(0.998f, 2f, 3f)) }, out _, out near, out _),
                    "a probe moved 5 mm across a centimeter line is missing (" + near + " m from the nearest)");
            // a group moved 0.5 m
            var group = placed.Select(p => p + new Vector3(0.5f, 0f, 0f)).ToList();
            T.Equal(placed.Count, LightingFeature.MissingProbes(group, baked, out _, out near, out _), "a group moved 0.5 m is missing, every probe of it");
            T.True(near > 0.45f && near < 0.55f, "about 0.5 m from the nearest: " + near);

            // round coordinates with the bake one and three float steps off
            var round = new[]
            {
                new Vector3(2.5f, 1.3f, 0.77f), new Vector3(0.77f, 3f, 1.3f), new Vector3(1.3f, 0.77f, -2.5f),
                new Vector3(2.5f, 3f, 4.5f), new Vector3(-2.5f, -3f, -4.5f), new Vector3(-0.01f, 0.01f, 0f), new Vector3(30f, -30f, 0.5f),
            };
            foreach (int steps in new[] { 1, -1, 3, -3 })
                T.Equal(0, LightingFeature.MissingProbes(round, round.Select(p => Step(p, steps)).ToList(), out first, out near, out _),
                        "round places with the bake " + steps + " float step(s) off are all found (first missing at " + first + ", " + near + " m off)");
            // a lattice on a slope: x and z whole, y following the ground, 1,220 probes, baked as Unity bakes them, shuffled, with 32 trees
            var lattice = new System.Collections.Generic.List<Vector3>();
            for (int x = -30; x <= 30; x++) for (int z = -10; z <= 9; z++)
                    lattice.Add(new Vector3(x, 0.5f + 0.137f * x + 0.0731f * z * z / 7f, z));
            var rng = new System.Random(7);
            var bakedLattice = lattice.Select(Cut).OrderBy(_ => rng.Next()).ToList();
            for (int i = 0; i < 32; i++) bakedLattice.Add(new Vector3(-29.75f + i, -5f, 33.25f));
            T.Equal(0, LightingFeature.MissingProbes(lattice, bakedLattice, out first, out near, out added), "every probe of a lattice of " + lattice.Count + " on a slope is found (first missing at " + first + ", " + near + " m off)");
            T.Equal(32, added, "and the 32 trees are the bake's additions");
        }
    }
}
