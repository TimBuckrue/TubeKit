// The docs level Yard as level-light-sky-fog.md's later steps leave it, for its Unity pictures (DocShots, PageLevel):
//   light-sky     steps 13 to 15: an evening Skybox/Procedural material in the Lighting window's Environment, Sky on
//                 Skybox with Sky Size 512, Ambient on Environment
//   light-probe   steps 16 and 17: a Reflection Probe in the middle of the yard at head height, around the yard, with
//                 Box Projection on
//   light-bake    step 19: Lighting Settings of the scene's own with Baked Indirect, no Realtime GI, and Directional
//   light-nobake  step 22: a lamp set to Baked, and no bake yet
// Developer only.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageLevelLight
    {
        internal static void Apply(Scene scene, TubeKitLevel level, string folder, string state)
        {
            switch (state)
            {
                case "light-sky":
                    RenderSettings.skybox = EveningSky(folder + "/Evening Sky.mat");
                    RenderSettings.ambientMode = AmbientMode.Skybox;
                    level.sky = LevelSky.Skybox;
                    level.skySize = LevelSkySize.Size512;
                    level.ambient = LevelAmbient.Environment;
                    break;
                case "light-probe":
                    var go = new GameObject("Reflection Probe");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = new Vector3(0f, 1.6f, 6f);
                    var rp = go.AddComponent<ReflectionProbe>();
                    rp.size = new Vector3(16f, 6f, 16f);
                    rp.center = new Vector3(0f, 1.4f, 0f);
                    rp.boxProjection = true;
                    break;
                case "light-bake":
                    var ls = new LightingSettings
                    {
                        name = "Yard Lighting",
                        mixedBakeMode = MixedLightingMode.IndirectOnly,
                        realtimeGI = false,
                        bakedGI = true,
                        directionalityMode = LightmapsMode.CombinedDirectional,
                        lightmapper = LightingSettings.Lightmapper.ProgressiveGPU,
                    };
                    AssetDatabase.CreateAsset(ls, folder + "/Yard Lighting.lighting");
                    Lightmapping.lightingSettings = ls;
                    break;
                case "light-nobake":
                    var lamp = new GameObject("Lamp");
                    SceneManager.MoveGameObjectToScene(lamp, scene);
                    lamp.transform.position = new Vector3(3f, 3f, 10f);
                    var l = lamp.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 8f;
                    l.intensity = 3f;
                    l.lightmapBakeType = LightmapBakeType.Baked;
                    l.shadows = LightShadows.None;
                    break;
                default:
                    throw new ArgumentException("the docs level has no state " + state);
            }
        }

        /// <summary>the docs' evening sky: Unity's Skybox/Procedural, a low sun, a warm horizon</summary>
        internal static Material EveningSky(string path)
        {
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have != null) return have;
            var m = new Material(Shader.Find("Skybox/Procedural")) { name = "Evening Sky" };
            m.SetFloat("_SunSize", 0.05f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", 1.45f);
            m.SetColor("_SkyTint", new Color(0.62f, 0.52f, 0.56f));
            m.SetColor("_GroundColor", new Color(0.36f, 0.34f, 0.33f));
            m.SetFloat("_Exposure", 1.2f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }
}
