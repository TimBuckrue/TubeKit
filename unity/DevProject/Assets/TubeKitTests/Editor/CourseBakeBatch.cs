// A baked course for the in-game suite levels-course-bake: a small stage built here, baked Non-Directional by Unity's
// own lightmapper (a course is built beside the Dynamic Shooting scene's lightmap, which has no direction map), and
// exported by TubeKit for Unity as any maker's course would be.
//
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.CourseBakeBatch.Make -tkOut <folder>
//
// It writes <folder>\course_bake: an item package with the course "Test Course Bake" (pack "TubeKit Test Bake"): a white
// floor and three white walls, a red Baked point light on the left, a dark ambient light, a Light Probe Group over the
// stage, a gray ball lit by the probes, two paper targets, an area, and a stop button. It exits with 0, or 1 with the
// reason in course_bake.txt. Copy course_bake into tests\levels\mod (build_mod.py then copies it beside the test mod).
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static class CourseBakeBatch
    {
        const string Folder = "Assets/_TkCourseBake";
        /// <summary>the ball the light probes light, near the red lamp, in the level's own space</summary>
        internal static readonly Vector3 RedBall = new Vector3(-3f, 1f, 4f);

        public static void Make()
        {
            string outDir = Path.Combine(Cli.OutDir(), "course_bake");
            var log = new List<string>();
            int code = 1;
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "_TkCourseBake");
                LightingBake.SetHighQualityEncoding();
                PlayerSettings.colorSpace = ColorSpace.Linear;
                log.Add(Stage(outDir));
                code = 0;
            }
            catch (Exception e) { log.Add("failed: " + e); }
            try
            {
                Directory.CreateDirectory(Cli.OutDir());
                File.WriteAllText(Path.Combine(Cli.OutDir(), "course_bake.txt"), string.Join("\n", log) + "\n");
            }
            catch (Exception) { }
            Debug.Log("[TubeKitTests] course bake: " + string.Join(" | ", log));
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

        static string Stage(string outDir)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cube = SavedMesh(PrimitiveType.Cube, "Course bake cube");
            var ball = SavedMesh(PrimitiveType.Sphere, "Course bake ball");
            var white = SavedMaterial("Course bake white", new Color(0.85f, 0.85f, 0.85f));
            var gray = SavedMaterial("Course bake gray", new Color(0.6f, 0.6f, 0.6f));

            var levelGo = new GameObject("Level");
            SceneManager.MoveGameObjectToScene(levelGo, scene);
            var level = levelGo.AddComponent<TubeKitLevel>();
            level.id = "BakeCourse";
            level.displayName = "Test Course Bake";
            level.description = "A course baked Non-Directional, for TubeKit's test.";
            level.sky = LevelSky.Color;
            level.skyColor = new Color(0.1f, 0.1f, 0.12f);
            level.ambient = LevelAmbient.Color;
            level.ambientColor = new Color(0.05f, 0.05f, 0.05f);
            level.fog = LevelFog.None;
            var start = new GameObject("Player Start");
            SceneManager.MoveGameObjectToScene(start, scene);
            start.AddComponent<TubeKitPlayerStart>();

            Part(scene, "Floor", cube, white, new Vector3(0f, -0.5f, 4f), new Vector3(12f, 1f, 14f), true);
            Part(scene, "Back Wall", cube, white, new Vector3(0f, 3f, 11.25f), new Vector3(12f, 6f, 0.5f), true);
            Part(scene, "Left Wall", cube, white, new Vector3(-6.25f, 3f, 4f), new Vector3(0.5f, 6f, 14f), true);
            Part(scene, "Right Wall", cube, white, new Vector3(6.25f, 3f, 4f), new Vector3(0.5f, 6f, 14f), true);
            Part(scene, "Red Ball", ball, gray, RedBall, Vector3.one, false);

            var red = new GameObject("Red Lamp");
            SceneManager.MoveGameObjectToScene(red, scene);
            red.transform.position = new Vector3(-3.5f, 2f, 6f);
            var rl = red.AddComponent<Light>();
            rl.type = LightType.Point; rl.color = new Color(1f, 0.15f, 0.1f); rl.intensity = 6f; rl.range = 9f;
            rl.lightmapBakeType = LightmapBakeType.Baked; rl.shadows = LightShadows.Soft;

            var probes = new GameObject("Light Probes");
            SceneManager.MoveGameObjectToScene(probes, scene);
            var group = probes.AddComponent<LightProbeGroup>();
            var pos = new List<Vector3>();
            for (float x = -5f; x <= 5.01f; x += 2.5f)
                for (float y = 0.5f; y <= 4.6f; y += 2f)
                    for (float z = -2f; z <= 10.01f; z += 3f)
                        pos.Add(new Vector3(x, y, z));
            group.probePositions = pos.ToArray();

            var course = levelGo.AddComponent<TubeKitCourse>();
            course.pack = "TubeKit Test Bake";
            course.bronze = 500; course.silver = 1000; course.gold = 2000;
            CourseFeature.AddArea(scene, new Pose(Vector3.zero, Quaternion.identity));
            CourseFeature.AddStop(course, new Pose(Vector3.zero, Quaternion.identity));
            foreach (var x in new[] { -1f, 1f })
            {
                var go = new GameObject(x < 0 ? "Paper Left" : "Paper Right");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.SetPositionAndRotation(new Vector3(x, 1.3f, 7f), Quaternion.Euler(0f, 180f, 0f));
                var s = go.AddComponent<TubeKitSpawn>();
                s.kind = "courseTarget";
                s.targetType = "paper";
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.ambientColor;
            RenderSettings.skybox = null;
            var ls = new LightingSettings
            {
                name = "Course bake lighting",
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                directionalityMode = LightmapsMode.NonDirectional,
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
            AssetDatabase.CreateAsset(ls, Folder + "/Course bake lighting.lighting");
            Lightmapping.lightingSettings = ls;
            string scenePath = Folder + "/BakeCourse.unity";
            EditorSceneManager.SaveScene(scene, scenePath);
            if (!Lightmapping.Bake()) throw new Exception("the bake did not run");
            EditorSceneManager.SaveScene(scene);
            var maps = LightmapSettings.lightmaps;
            if (maps.Length == 0) throw new Exception("the bake made no lightmap");

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = ItemExporter.Export(new GameObject[0], outDir, new ExportOptions
            {
                Source = "TubeKit's course bake",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) },
            });
            foreach (var i in r.Issues)
                if (i.Level == IssueLevel.Error) throw new Exception("the export: " + i);
            LightProbes.GetInterpolatedProbe(RedBall, null, out var sh);
            return $"baked {maps.Length} lightmap(s), {(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)} light probes, the light at the ball red {sh[0, 0]:F3} blue {sh[2, 0]:F3}, exported into {outDir}";
        }
    }
}
