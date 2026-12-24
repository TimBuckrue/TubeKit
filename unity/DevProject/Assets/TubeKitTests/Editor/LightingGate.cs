// The BC6H gate of the level feature "lighting": textures in BC6H made by Unity's own encoder, for the in-game suite
// levels-lighting, which draws them beside the same pattern in half floats made in the game and compares the pictures.
// No BC6H texture was ever seen drawing right in the game before, so lightmaps and the sky wait on this.
//
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.LightingGate.Make -tkOut <folder>
//
// It writes into <folder>\lighting_gate: sky_bc6h.f45c (64 x 64 a face) and lightmap_bc6h.f45t (64 x 64) of the
// pattern below (GatePattern in tests\levels\mod makes the same), and sky_package, an item package with the level
// "Gate Sky" exported by TubeKit for Unity with Sky on Skybox (the same pattern as its skybox) and Ambient on
// Environment. It exits with 0, or 1 with the reason in lighting_gate.txt. Copy the lighting_gate folder beside the
// Levels test mod's DLL.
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
    public static class LightingGate
    {
        internal const int Size = 64;

        /// <summary>the colors of the faces +X, -X, +Y, -Y, +Z, -Z: red, cyan, blue, yellow, green, magenta, in linear light</summary>
        internal static readonly Color[] FaceColors =
        {
            new Color(2f, 0.2f, 0.2f), new Color(0.2f, 2f, 2f), new Color(0.2f, 0.2f, 2f),
            new Color(2f, 2f, 0.2f), new Color(0.2f, 2f, 0.2f), new Color(2f, 0.2f, 2f),
        };

        /// <summary>a face of the gate's sky: its color, brighter to the right (0.25 to 2 times), and a white square of 4 at the start of the data</summary>
        internal static float[] SkyFace(int f)
        {
            var a = new float[Size * Size * 4];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float m = 0.25f + 1.75f * x / (Size - 1);
                    var c = x < Size / 4 && y < Size / 4 ? new Color(4f, 4f, 4f) : FaceColors[f] * m;
                    int o = (y * Size + x) * 4;
                    a[o] = c.r; a[o + 1] = c.g; a[o + 2] = c.b; a[o + 3] = 1f;
                }
            return a;
        }

        /// <summary>the gate's lightmap: red rises to 3 across, green to 3 up the data, blue 0.5</summary>
        internal static float[] Lightmap()
        {
            var a = new float[Size * Size * 4];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int o = (y * Size + x) * 4;
                    a[o] = 3f * x / (Size - 1); a[o + 1] = 3f * y / (Size - 1); a[o + 2] = 0.5f; a[o + 3] = 1f;
                }
            return a;
        }

        internal const string AssetFolder = "Assets/_TkLightingGate";

        /// <summary>the gate's sky as a level: a scene from the level starter with the pattern as its skybox, exported</summary>
        static string SkyPackage(string folder)
        {
            if (!AssetDatabase.IsValidFolder(AssetFolder)) AssetDatabase.CreateFolder("Assets", "_TkLightingGate");
            int n = Size;
            var source = new Cubemap(n, TextureFormat.RGBAHalf, false) { name = "Gate sky" };
            for (int f = 0; f < 6; f++)
            {
                var a = SkyFace(f);
                var half = new ushort[a.Length];
                for (int i = 0; i < a.Length; i++) half[i] = Mathf.FloatToHalf(a[i]);
                source.SetPixelData(half, 0, (CubemapFace)f);
            }
            source.Apply(false, false);
            AssetDatabase.CreateAsset(source, AssetFolder + "/Gate sky.cubemap");
            var mat = new Material(Shader.Find("Skybox/Cubemap")) { name = "Gate sky" };
            mat.SetTexture("_Tex", source);
            AssetDatabase.CreateAsset(mat, AssetFolder + "/Gate sky.mat");
            var scene = LevelStarter.Make(AssetFolder + "/GateSky.unity", "Gate Sky", null, false, out string why);
            if (!scene.IsValid()) throw new Exception("the sky level: " + why);
            SceneManager.SetActiveScene(scene);
            var level = LevelStarter.FindLevel(scene);
            level.id = "GateSky";
            level.displayName = "TubeKit Test Gate Sky";
            level.sky = LevelSky.Skybox;
            level.ambient = LevelAmbient.Environment;
            level.fog = LevelFog.None;
            RenderSettings.skybox = mat;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            DynamicGI.UpdateEnvironment();
            EditorSceneManager.SaveScene(scene);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions
            {
                Source = "TubeKit's lighting gate",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) },
            });
            foreach (var i in r.Issues)
                if (i.Level == IssueLevel.Error) throw new Exception("the sky level's export: " + i);
            return "exported the level GateSky into " + folder;
        }

        public static void Make()
        {
            string dir = Path.Combine(Cli.OutDir(), "lighting_gate");
            int code = 1;
            string note;
            try
            {
                Directory.CreateDirectory(dir);
                var faces = new float[6][];
                for (int f = 0; f < 6; f++) faces[f] = SkyFace(f);
                var cube = LightingSky.CubemapFile(faces, Size, out string why);
                if (cube == null) throw new Exception("the sky: " + why);
                File.WriteAllBytes(Path.Combine(dir, "sky_bc6h.f45c"), cube);
                var lm = LightingSky.Encode(Lightmap(), Size, Size, out why);
                if (lm == null) throw new Exception("the lightmap: " + why);
                File.WriteAllBytes(Path.Combine(dir, "lightmap_bc6h.f45t"), TextureBytes.Pack(LightingSky.BC6H, Size, Size, 1, lm, true));
                note = "made sky_bc6h.f45c (" + cube.Length + " bytes) and lightmap_bc6h.f45t (" + (lm.Length + TextureBytes.HeaderSize) + " bytes) in " + dir;
                note += "\n" + SkyPackage(Path.Combine(dir, "sky_package"));
                code = 0;
            }
            catch (Exception e) { note = "failed: " + e; }
            try { File.WriteAllText(Path.Combine(Cli.OutDir(), "lighting_gate.txt"), note + "\n"); } catch (Exception) { }
            Debug.Log("[TubeKitTests] lighting gate: " + note);
            EditorApplication.Exit(code);
        }
    }
}
