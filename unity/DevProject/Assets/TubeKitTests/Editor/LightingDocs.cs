// The two levels of level-light-sky-fog.md's game pictures, made, baked, and exported as a maker would:
//   light_bake   "Lit Hall": a hall of warm walls with a pillar, two crates, and a chrome ball on a pedestal, lit only by
//                three Baked lamps (directional lightmaps, soft shadows), with a Light Probe Group and a Reflection Probe
//                with box projection
//   light_sky    "Sky Yard": an open yard under the docs' evening Skybox/Procedural sky, Sky on Skybox, Ambient on
//                Environment, a low sun in real time
//
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.LightingDocs.Make
//
// It writes both item packages straight into tests\docs\shotmod\items (light_bake, light_sky), where the docs shot
// mod's suite docs-levels-light reads them, and lighting_docs.txt into the out folder. Run it again after a change to
// the export of lighting, then take the game pictures (tools\docs\shots.py game --only level-light-...).
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static class LightingDocs
    {
        const string Folder = "Assets/_TkLightingDocs";

        static string ItemsFolder(string name) => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "docs", "shotmod", "items", name));

        public static void Make()
        {
            var log = new List<string>();
            int code = 1;
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "_TkLightingDocs");
                LightingBake.SetHighQualityEncoding();
                PlayerSettings.colorSpace = ColorSpace.Linear;
                log.Add(Hall());
                log.Add(SkyYard());
                code = 0;
            }
            catch (Exception e) { log.Add("failed: " + e); }
            try
            {
                Directory.CreateDirectory(Cli.OutDir());
                File.WriteAllText(Path.Combine(Cli.OutDir(), "lighting_docs.txt"), string.Join("\n", log) + "\n");
            }
            catch (Exception) { }
            Debug.Log("[TubeKitTests] lighting docs: " + string.Join(" | ", log));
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

        static Material Mat(string name, Color c, float smooth = 0.1f, float metal = 0f, Color? glow = null)
        {
            string path = Folder + "/" + name + ".mat";
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have != null) return have;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            if (glow.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", glow.Value);
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static GameObject Part(Scene scene, string name, Mesh mesh, Material mat, Vector3 pos, Vector3 scale, bool still, bool collider = true)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>();
            if (still) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        static TubeKitLevel Markers(Scene scene, string id, string name, Vector3 start, Vector3 vendo)
        {
            var go = new GameObject("Level");
            SceneManager.MoveGameObjectToScene(go, scene);
            var level = go.AddComponent<TubeKitLevel>();
            level.id = id;
            level.displayName = name;
            level.description = "A level of TubeKit's guide to light, sky, and fog.";
            level.fog = LevelFog.None;
            var s = new GameObject("Player Start");
            SceneManager.MoveGameObjectToScene(s, scene);
            s.transform.position = start;
            s.AddComponent<TubeKitPlayerStart>();
            var v = new GameObject("VendO Place");
            SceneManager.MoveGameObjectToScene(v, scene);
            v.transform.SetPositionAndRotation(vendo, Quaternion.Euler(0f, 45f, 0f));
            v.AddComponent<TubeKitVendoPlace>();
            return level;
        }

        static string Export(Scene scene, string path, string name)
        {
            EditorSceneManager.SaveScene(scene, path);
            string outDir = ItemsFolder(name);
            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = ItemExporter.Export(new GameObject[0], outDir, new ExportOptions
            {
                Source = "TubeKit's guide",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(path) },
            });
            foreach (var i in r.Issues)
                if (i.Level == IssueLevel.Error) throw new Exception(name + ": the export: " + i);
            return name + ": exported into " + outDir;
        }

        /// <summary>the baked hall</summary>
        static string Hall()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cube = SavedMesh(PrimitiveType.Cube, "Docs cube");
            var cyl = SavedMesh(PrimitiveType.Cylinder, "Docs cylinder");
            var ball = SavedMesh(PrimitiveType.Sphere, "Docs ball");
            var floor = Mat("Hall floor", new Color(0.42f, 0.4f, 0.37f), 0.25f);
            var wall = Mat("Hall wall", new Color(0.82f, 0.78f, 0.7f), 0.05f);
            var wood = Mat("Hall crate", new Color(0.55f, 0.38f, 0.22f), 0.15f);
            var chrome = Mat("Hall chrome", new Color(0.95f, 0.95f, 0.95f), 0.95f, 1f);
            var fixture = Mat("Hall lamp", new Color(1f, 0.85f, 0.6f), 0.3f, 0f, new Color(4f, 3f, 1.8f));

            var level = Markers(scene, "LitHall", "Lit Hall", new Vector3(0f, 0f, -5f), new Vector3(-4f, 0f, -5.5f));
            level.sky = LevelSky.Color;
            level.skyColor = new Color(0.08f, 0.08f, 0.1f);
            level.ambient = LevelAmbient.Color;
            level.ambientColor = new Color(0.06f, 0.06f, 0.07f);
            level.defaultSurface = "Concrete_Solid";

            Part(scene, "Floor", cube, floor, new Vector3(0f, -0.5f, 2f), new Vector3(10f, 1f, 16f), true);
            Part(scene, "Ceiling", cube, wall, new Vector3(0f, 4.5f, 2f), new Vector3(10f, 1f, 16f), true);
            Part(scene, "Wall West", cube, wall, new Vector3(-5.25f, 2f, 2f), new Vector3(0.5f, 4f, 16f), true);
            Part(scene, "Wall East", cube, wall, new Vector3(5.25f, 2f, 2f), new Vector3(0.5f, 4f, 16f), true);
            Part(scene, "Wall North", cube, wall, new Vector3(0f, 2f, 10.25f), new Vector3(10f, 4f, 0.5f), true);
            Part(scene, "Wall South", cube, wall, new Vector3(0f, 2f, -6.25f), new Vector3(10f, 4f, 0.5f), true);
            Part(scene, "Pillar", cube, wall, new Vector3(-2.2f, 2f, 5f), new Vector3(0.8f, 4f, 0.8f), true);
            Part(scene, "Crate", cube, wood, new Vector3(2.4f, 0.5f, 4f), Vector3.one, true);
            Part(scene, "Crate Small", cube, wood, new Vector3(3.1f, 0.35f, 5.2f), Vector3.one * 0.7f, true);
            Part(scene, "Pedestal", cyl, wall, new Vector3(0f, 0.5f, 2f), new Vector3(0.6f, 0.5f, 0.6f), true);
            Part(scene, "Chrome Ball", ball, chrome, new Vector3(0f, 1.35f, 2f), Vector3.one * 0.7f, false);

            foreach (var at in new[] { new Vector3(-3f, 3.6f, 0.5f), new Vector3(3f, 3.6f, 6.5f), new Vector3(-1f, 3.6f, 8.5f) })
            {
                Part(scene, "Lamp Shade", ball, fixture, at + Vector3.up * 0.25f, Vector3.one * 0.3f, true, false);
                var go = new GameObject("Lamp");
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = at;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.78f, 0.52f);
                l.intensity = 5f;
                l.range = 9f;
                l.lightmapBakeType = LightmapBakeType.Baked;
                l.shadows = LightShadows.Soft;
                l.shadowRadius = 0.25f;
            }

            var probes = new GameObject("Light Probes");
            SceneManager.MoveGameObjectToScene(probes, scene);
            var pg = probes.AddComponent<LightProbeGroup>();
            var pos = new List<Vector3>();
            for (float x = -4.5f; x <= 4.51f; x += 1.5f)
                for (float y = 0.3f; y <= 3.4f; y += 1.5f)
                    for (float z = -5.5f; z <= 9.51f; z += 1.5f)
                        pos.Add(new Vector3(x, y, z));
            pg.probePositions = pos.ToArray();
            var rgo = new GameObject("Reflection Probe");
            SceneManager.MoveGameObjectToScene(rgo, scene);
            rgo.transform.position = new Vector3(0f, 1.5f, 2f);
            var rp = rgo.AddComponent<ReflectionProbe>();
            rp.size = new Vector3(10f, 4f, 16f);
            rp.center = new Vector3(0f, 0.5f, 0f);
            rp.boxProjection = true;
            rp.resolution = 256;

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.ambientColor;
            var ls = new LightingSettings
            {
                name = "Lit Hall lighting",
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                directionalityMode = LightmapsMode.CombinedDirectional,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                realtimeGI = false,
                bakedGI = true,
                lightmapResolution = 14f,
                lightmapMaxSize = 1024,
                directSampleCount = 64,
                indirectSampleCount = 256,
                environmentSampleCount = 64,
                maxBounces = 3,
                lightmapCompression = LightmapCompression.None,
            };
            AssetDatabase.CreateAsset(ls, Folder + "/Lit Hall lighting.lighting");
            Lightmapping.lightingSettings = ls;
            string path = Folder + "/Lit Hall.unity";
            EditorSceneManager.SaveScene(scene, path);
            if (!Lightmapping.Bake()) throw new Exception("Lit Hall: the bake did not run");
            return "Lit Hall: " + LightmapSettings.lightmaps.Length + " lightmap(s), " + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0) + " light probes; " + Export(scene, path, "light_bake");
        }

        /// <summary>the yard under the evening sky</summary>
        static string SkyYard()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cube = SavedMesh(PrimitiveType.Cube, "Docs cube");
            var ground = Mat("Yard ground", new Color(0.36f, 0.34f, 0.29f), 0.1f);
            var concrete = Mat("Yard concrete", new Color(0.62f, 0.61f, 0.58f), 0.1f);
            var level = Markers(scene, "SkyYard", "Sky Yard", new Vector3(0f, 0f, 0f), new Vector3(-4f, 0f, -2f));
            level.sky = LevelSky.Skybox;
            level.skySize = LevelSkySize.Size1024;
            level.ambient = LevelAmbient.Environment;
            level.defaultSurface = "Concrete_Solid";
            Part(scene, "Ground", cube, ground, new Vector3(0f, -0.5f, 0f), new Vector3(120f, 1f, 120f), false);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 0.9f;
                Part(scene, "Block " + i, cube, concrete, new Vector3(Mathf.Sin(a) * (8f + i * 2f), 0.75f + (i % 3) * 0.5f, 6f + Mathf.Cos(a) * (6f + i)),
                     new Vector3(1.5f, 1.5f + (i % 3), 1.5f), false);
            }
            var sun = new GameObject("Sun");
            SceneManager.MoveGameObjectToScene(sun, scene);
            sun.transform.rotation = Quaternion.Euler(9f, 200f, 0f);
            var l = sun.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.72f, 0.48f);
            l.intensity = 1.1f;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.shadows = LightShadows.None;
            RenderSettings.sun = l;
            RenderSettings.skybox = PageLevelLight.EveningSky(Folder + "/Evening Sky.mat");
            RenderSettings.ambientMode = AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
            return Export(scene, Folder + "/Sky Yard.unity", "light_sky");
        }
    }
}
