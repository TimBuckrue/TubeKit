// A real bake for the in-game suite levels-lighting: two small rooms built here, baked by Unity's own lightmapper with
// Lightmapping.Bake, and exported by TubeKit for Unity as any maker's level would be. The Unity tests make a bake up (a
// bake cannot run inside a test); this is the one place a real bake runs.
//
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.LightingBakeBatch.Make -tkOut <folder>
//
// It writes <folder>\lighting_bake\flat and \directional: an item package each, with the level BakeFlat or
// BakeDirectional and reference.json beside levels.json: points on the walls and the floor with the lightmap's own
// value there (read from the bake, in linear light), and the light probes' light at two probes of the grid, one by
// each lamp. It exits with 0, or 1 with the reason in lighting_bake.txt. Copy lighting_bake beside the Levels test
// mod's DLL. Each room: a white floor and three white walls, a red Baked point light on the left, a stronger blue Baked
// point light on the right, a dark ambient light, a Light Probe Group over the room, a Reflection Probe, and two white balls
// that are not lightmapped (light probes light them).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static class LightingBakeBatch
    {
        const string Folder = "Assets/_TkLightingBake";
        /// <summary>the two balls lit by the light probes, near the red light and near the blue one</summary>
        internal static readonly Vector3 RedBall = new Vector3(-3f, 1f, 2f), BlueBall = new Vector3(3f, 1f, 2f);

        public static void Make()
        {
            string outDir = Path.Combine(Cli.OutDir(), "lighting_bake");
            var log = new List<string>();
            int code = 1;
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "_TkLightingBake");
                if (!LightingBake.SetHighQualityEncoding()) log.Add("note: the High Quality lightmap encoding could not be set through Unity's API; the project's own is used");
                PlayerSettings.colorSpace = ColorSpace.Linear;
                foreach (var dir in new[] { false, true })
                {
                    string name = dir ? "BakeDirectional" : "BakeFlat";
                    log.Add(Room(name, dir, Path.Combine(outDir, dir ? "directional" : "flat")));
                }
                code = 0;
            }
            catch (Exception e) { log.Add("failed: " + e); }
            try
            {
                Directory.CreateDirectory(Cli.OutDir());
                File.WriteAllText(Path.Combine(Cli.OutDir(), "lighting_bake.txt"), string.Join("\n", log) + "\n");
            }
            catch (Exception) { }
            Debug.Log("[TubeKitTests] lighting bake: " + string.Join(" | ", log));
            EditorApplication.Exit(code);
        }

        static Mesh SavedMesh(PrimitiveType type, string name)
        {
            string path = Folder + "/" + name + ".asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have != null) return have;
            var tmp = GameObject.CreatePrimitive(type);
            var mesh = UnityEngine.Object.Instantiate(tmp.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.DestroyImmediate(tmp);
            mesh.name = name;
            Unwrapping.GenerateSecondaryUVSet(mesh);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material SavedMaterial(string name, Color c)
        {
            string path = Folder + "/" + name + ".mat";
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have != null) return have;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static GameObject Part(Scene scene, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, bool baked)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (baked)
            {
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
                go.GetComponent<MeshRenderer>().receiveGI = ReceiveGI.Lightmaps;
            }
            return go;
        }

        static string Room(string id, bool directional, string outDir)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cube = SavedMesh(PrimitiveType.Cube, "Bake cube");
            var ball = SavedMesh(PrimitiveType.Sphere, "Bake ball");
            var white = SavedMaterial("Bake white", new Color(0.85f, 0.85f, 0.85f));
            // the balls: white and not metal, so a picture shows the light probes' light at full strength (the suite reckons
            // with this albedo, 0.85)
            var gray = SavedMaterial("Bake ball white", new Color(0.85f, 0.85f, 0.85f));

            var levelGo = new GameObject("Level");
            var level = levelGo.AddComponent<TubeKitLevel>();
            level.id = id;
            level.displayName = "TubeKit Test " + (directional ? "Bake Directional" : "Bake");
            level.sky = LevelSky.Color;
            level.skyColor = new Color(0.1f, 0.1f, 0.12f);
            level.ambient = LevelAmbient.Color;
            level.ambientColor = new Color(0.05f, 0.05f, 0.05f);
            level.fog = LevelFog.None;
            var start = new GameObject("Player Start");
            start.transform.position = new Vector3(0f, 0f, -4f);
            start.AddComponent<TubeKitPlayerStart>();
            var vendo = new GameObject("VendO Place");
            vendo.transform.position = new Vector3(-5f, 0f, -5f);
            vendo.AddComponent<TubeKitVendoPlace>();

            Part(scene, "Floor", cube, white, new Vector3(0f, -0.5f, 0f), new Vector3(12f, 1f, 12f), true);
            Part(scene, "Back Wall", cube, white, new Vector3(0f, 3f, 6.25f), new Vector3(12f, 6f, 0.5f), true);
            Part(scene, "Left Wall", cube, white, new Vector3(-6.25f, 3f, 0f), new Vector3(0.5f, 6f, 12f), true);
            Part(scene, "Right Wall", cube, white, new Vector3(6.25f, 3f, 0f), new Vector3(0.5f, 6f, 12f), true);
            Part(scene, "Red Ball", ball, gray, RedBall, Vector3.one, false);
            Part(scene, "Blue Ball", ball, gray, BlueBall, Vector3.one, false);

            var red = new GameObject("Red Lamp");
            red.transform.position = new Vector3(-3.5f, 2f, 4.5f);
            var rl = red.AddComponent<Light>();
            rl.type = LightType.Point; rl.color = new Color(1f, 0.15f, 0.1f); rl.intensity = 9f; rl.range = 9f;
            rl.lightmapBakeType = LightmapBakeType.Baked; rl.shadows = LightShadows.Soft;
            // the blue lamp mirrors the red one, and is stronger: blue carries little brightness, and each side must be led
            // by its own lamp (with a weak blue spot the red light led on the blue side too)
            var blue = new GameObject("Blue Lamp");
            blue.transform.position = new Vector3(3.5f, 2f, 4.5f);
            var bl = blue.AddComponent<Light>();
            bl.type = LightType.Point; bl.color = new Color(0.1f, 0.25f, 1f); bl.intensity = 14f; bl.range = 9f;
            bl.lightmapBakeType = LightmapBakeType.Baked; bl.shadows = LightShadows.Soft;

            var probes = new GameObject("Light Probes").AddComponent<LightProbeGroup>();
            var pos = new List<Vector3>();
            for (float x = -5f; x <= 5.01f; x += 2.5f)
                for (float y = 0.5f; y <= 4.6f; y += 2f)
                    for (float z = -5f; z <= 5.01f; z += 2.5f)
                        pos.Add(new Vector3(x, y, z));
            probes.probePositions = pos.ToArray();
            var rp = new GameObject("Reflection Probe").AddComponent<ReflectionProbe>();
            rp.transform.position = new Vector3(0f, 1.5f, 1f);
            rp.size = new Vector3(12f, 6f, 12f);
            rp.center = new Vector3(0f, 1.5f, -1f);
            rp.boxProjection = true;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.ambientColor;
            RenderSettings.skybox = null;
            var ls = new LightingSettings
            {
                name = id + " lighting",
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                directionalityMode = directional ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                realtimeGI = false,
                bakedGI = true,
                lightmapResolution = 8f,
                lightmapMaxSize = 512,
                directSampleCount = 32,
                indirectSampleCount = 128,
                environmentSampleCount = 64,
                maxBounces = 2,
                lightmapCompression = LightmapCompression.None,
            };
            AssetDatabase.CreateAsset(ls, Folder + "/" + id + " lighting.lighting");
            Lightmapping.lightingSettings = ls;
            string scenePath = Folder + "/" + id + ".unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            if (!Lightmapping.Bake()) throw new Exception(id + ": the bake did not run");
            EditorSceneManager.SaveScene(scene);
            var maps = LightmapSettings.lightmaps;
            if (maps.Length == 0) throw new Exception(id + ": the bake made no lightmap");

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = ItemExporter.Export(new GameObject[0], outDir, new ExportOptions
            {
                Source = "TubeKit's lighting bake",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) },
            });
            foreach (var i in r.Issues)
                if (i.Level == IssueLevel.Error) throw new Exception(id + ": the export: " + i);
            File.WriteAllText(Path.Combine(outDir, "reference.json"), Reference(maps), new UTF8Encoding(false));
            return id + ": baked " + maps.Length + " lightmap(s) of " + maps[0].lightmapColor.width + " (" + maps[0].lightmapColor.format + "), "
                   + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0) + " light probes, exported into " + outDir;
        }

        static string F(float f) => f.ToString("0.#####", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "[" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + "]";

        /// <summary>the lightmap's value at points of the walls and the floor, and the light probes' light at the balls</summary>
        static string Reference(LightmapData[] maps)
        {
            Physics.SyncTransforms();
            var read = new Dictionary<int, float[]>();
            var sb = new StringBuilder("{\n  \"points\": [\n");
            var points = new List<string>();
            // rays from the player's start toward the back wall and the floor
            var eye = new Vector3(0f, 1.6f, -4f);
            foreach (var target in new[]
            {
                new Vector3(-3.5f, 1.5f, 6f), new Vector3(-1.5f, 2.5f, 6f), new Vector3(0f, 1f, 6f), new Vector3(2f, 1.5f, 6f), new Vector3(3.5f, 2.5f, 6f),
                new Vector3(-3f, 0f, 3f), new Vector3(0f, 0f, 2f), new Vector3(3f, 0f, 3.5f),
            })
            {
                if (!Physics.Raycast(eye, (target - eye).normalized, out var hit, 30f)) continue;
                var mr = hit.collider.GetComponent<MeshRenderer>();
                if (mr == null || mr.lightmapIndex < 0 || mr.lightmapIndex >= maps.Length) continue;
                if (!read.TryGetValue(mr.lightmapIndex, out var px)) read[mr.lightmapIndex] = px = LightingBake.Read(maps[mr.lightmapIndex].lightmapColor, true, out _);
                var tex = maps[mr.lightmapIndex].lightmapColor;
                var c = Bilinear(px, tex.width, tex.height, hit.lightmapCoord);
                points.Add("    {\"object\": \"" + hit.collider.name + "\", \"pos\": " + V(hit.point) + ", \"normal\": " + V(hit.normal)
                           + ", \"lightmap\": " + V(new Vector3(c.r, c.g, c.b)) + "}");
            }
            sb.Append(string.Join(",\n", points.ToArray())).Append("\n  ],\n  \"probes\": [\n");
            var probes = new List<string>();
            // at two probes of the grid, by each lamp: the light there is the probe's own, however the game makes its
            // tetrahedra (a grid of probes can be cut into them in more than one way)
            foreach (var at in new[] { new Vector3(-2.5f, 2.5f, 2.5f), new Vector3(2.5f, 2.5f, 2.5f) })
            {
                LightProbes.GetInterpolatedProbe(at, null, out var sh);
                var n = new string[27];
                for (int ch = 0; ch < 3; ch++) for (int k = 0; k < 9; k++) n[ch * 9 + k] = F(sh[ch, k]);
                probes.Add("    {\"pos\": " + V(at) + ", \"sh\": [" + string.Join(", ", n) + "]}");
            }
            sb.Append(string.Join(",\n", probes.ToArray())).Append("\n  ]\n}\n");
            return sb.ToString();
        }

        static Color Bilinear(float[] px, int w, int h, Vector2 uv)
        {
            float fx = uv.x * w - 0.5f, fy = uv.y * h - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
            Color P(int x, int y) { int o = (y * w + x) * 4; return new Color(px[o], px[o + 1], px[o + 2]); }
            return Color.Lerp(Color.Lerp(P(x0, y0), P(x1, y0), tx), Color.Lerp(P(x0, y1), P(x1, y1), tx), ty);
        }
    }
}
