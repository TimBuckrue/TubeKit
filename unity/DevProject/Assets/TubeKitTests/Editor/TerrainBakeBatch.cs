// A real bake of a terrain for the in-game suite levels-terrain-bake: a flat terrain built here with a red and a blue
// Baked lamp over it, baked by Unity's own lightmapper with Lightmapping.Bake, and exported by TubeKit for Unity as any
// maker's level would be. The Unity test JoinTests.TerrainChunksTakeTheTerrainsLightmap makes a bake up; this proves
// the game draws a terrain's chunks with the terrain's own lightmap.
//
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.TerrainBakeBatch.Make -tkOut <folder>
//
// It writes <folder>\terrain_bake: an item package with the level BakeTerrain, and reference.json beside levels.json:
// points on the terrain with the lightmap's own value there (read from the bake, in linear light), and the terrain's
// lightmap scale and offset. It exits with 0, or 1 with the reason in terrain_bake.txt. Copy terrain_bake into
// tests\levels\mod: build_mod.py puts it beside the Levels test mod's DLL.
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
    public static class TerrainBakeBatch
    {
        const string Folder = "Assets/_TkTerrainBake";
        /// <summary>the terrain's corner and size: flat at height 0, from x -16 to 16 and z -4 to 20</summary>
        static readonly Vector3 Corner = new Vector3(-16f, 0f, -4f), Size = new Vector3(32f, 4f, 24f);
        /// <summary>the points of reference.json, on the terrain</summary>
        internal static readonly Vector3[] Points =
        {
            new Vector3(-6f, 0f, 6f), new Vector3(-3f, 0f, 4f), new Vector3(0f, 0f, 8f), new Vector3(3f, 0f, 4f), new Vector3(6f, 0f, 6f),
        };

        public static void Make()
        {
            string outDir = Path.Combine(Cli.OutDir(), "terrain_bake");
            string log;
            int code = 1;
            try
            {
                if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "_TkTerrainBake");
                LightingBake.SetHighQualityEncoding();
                PlayerSettings.colorSpace = ColorSpace.Linear;
                log = Bake(outDir);
                code = 0;
            }
            catch (Exception e) { log = "failed: " + e; }
            try
            {
                Directory.CreateDirectory(Cli.OutDir());
                File.WriteAllText(Path.Combine(Cli.OutDir(), "terrain_bake.txt"), log + "\n");
            }
            catch (Exception) { }
            Debug.Log("[TubeKitTests] terrain bake: " + log);
            EditorApplication.Exit(code);
        }

        static string Bake(string outDir)
        {
            const string id = "BakeTerrain";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var pale = new Color(0.85f, 0.85f, 0.85f);
            var layer = LevelFixtures.Layer(Folder, "Bake pale", pale, pale, 4f);
            var t = LevelFixtures.MakeTerrain(scene, Folder, "Ground", Corner, Size, 33, (x, z) => 0f, layer);
            var look = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "Bake terrain" };
            AssetDatabase.CreateAsset(look, Folder + "/Bake terrain.mat");
            t.materialTemplate = look;
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);

            var levelGo = new GameObject("Level");
            var level = levelGo.AddComponent<TubeKitLevel>();
            level.id = id;
            level.displayName = "TubeKit Test Bake Terrain";
            level.defaultSurface = "Concrete_Solid";
            level.sky = LevelSky.Color;
            level.skyColor = new Color(0.1f, 0.1f, 0.12f);
            level.ambient = LevelAmbient.Color;
            level.ambientColor = new Color(0.04f, 0.04f, 0.04f);
            level.fog = LevelFog.None;
            var start = new GameObject("Player Start");
            start.transform.position = new Vector3(0f, 0f, -2f);
            start.AddComponent<TubeKitPlayerStart>();
            var vendo = new GameObject("VendO Place");
            vendo.transform.position = new Vector3(-10f, 0f, -2f);
            vendo.AddComponent<TubeKitVendoPlace>();

            var red = new GameObject("Red Lamp");
            red.transform.position = new Vector3(-6f, 1.5f, 6f);
            var rl = red.AddComponent<Light>();
            rl.type = LightType.Point; rl.color = new Color(1f, 0.15f, 0.1f); rl.intensity = 8f; rl.range = 8f;
            rl.lightmapBakeType = LightmapBakeType.Baked;
            var blue = new GameObject("Blue Lamp");
            blue.transform.position = new Vector3(6f, 1.5f, 6f);
            var bl = blue.AddComponent<Light>();
            bl.type = LightType.Point; bl.color = new Color(0.1f, 0.25f, 1f); bl.intensity = 12f; bl.range = 8f;
            bl.lightmapBakeType = LightmapBakeType.Baked;

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.ambientColor;
            RenderSettings.skybox = null;
            var ls = new LightingSettings
            {
                name = id + " lighting",
                lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
                directionalityMode = LightmapsMode.NonDirectional,
                mixedBakeMode = MixedLightingMode.IndirectOnly,
                realtimeGI = false,
                bakedGI = true,
                lightmapResolution = 4f,
                lightmapMaxSize = 512,
                directSampleCount = 32,
                indirectSampleCount = 64,
                environmentSampleCount = 32,
                maxBounces = 1,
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
            if (t.lightmapIndex < 0 || t.lightmapIndex >= maps.Length) throw new Exception(id + ": the terrain was not lightmapped (index " + t.lightmapIndex + ")");

            if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
            var r = ItemExporter.Export(new GameObject[0], outDir, new ExportOptions
            {
                Source = "TubeKit's terrain bake",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) },
            });
            foreach (var i in r.Issues)
                if (i.Level == IssueLevel.Error) throw new Exception(id + ": the export: " + i);
            File.WriteAllText(Path.Combine(outDir, "reference.json"), Reference(t, maps), new UTF8Encoding(false));
            return id + ": baked " + maps.Length + " lightmap(s), the terrain in lightmap " + t.lightmapIndex + " at " + t.lightmapScaleOffset.ToString("F4") + ", exported into " + outDir;
        }

        static string F(float f) => f.ToString("0.#####", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "[" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + "]";

        /// <summary>the lightmap's value at the points, through the terrain's own lightmap UV (0 to 1 over it) and its scale and offset</summary>
        static string Reference(Terrain t, LightmapData[] maps)
        {
            var tex = maps[t.lightmapIndex].lightmapColor;
            var px = LightingBake.Read(tex, true, out _);
            var so = t.lightmapScaleOffset;
            var sb = new StringBuilder("{\n");
            sb.Append("  \"terrain\": {\"scaleOffset\": [" + F(so.x) + ", " + F(so.y) + ", " + F(so.z) + ", " + F(so.w) + "]},\n  \"points\": [\n");
            var lines = new List<string>();
            foreach (var p in Points)
            {
                var uv1 = new Vector2((p.x - Corner.x) / Size.x, (p.z - Corner.z) / Size.z);
                var uv = new Vector2(uv1.x * so.x + so.z, uv1.y * so.y + so.w);
                var c = Bilinear(px, tex.width, tex.height, uv);
                lines.Add("    {\"object\": \"Ground\", \"pos\": " + V(p) + ", \"normal\": [0, 1, 0], \"lightmap\": " + V(new Vector3(c.r, c.g, c.b)) + "}");
            }
            sb.Append(string.Join(",\n", lines.ToArray())).Append("\n  ]\n}\n");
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
