// A new level scene from one menu command (TubeKit > Create > Level), the level's picture from the Scene view, and the
// Scene view's preview of the level's ambient light and fog.
using System;
using System.IO;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal static class LevelStarter
    {
        /// <summary>the picture's size: about twice as wide as high, as the panel shows it</summary>
        internal const int PictureWidth = 512, PictureHeight = 256;

        [MenuItem("TubeKit/Create/Level", false, 90)]
        static void CreateMenu()
        {
            Create(Ui.OpenProfile);
        }

        [MenuItem("GameObject/TubeKit/Player Start", false, 50)]
        static void StartMenu(MenuCommand c) { Marker<TubeKitPlayerStart>("Player Start", c); }

        [MenuItem("GameObject/TubeKit/VendO Place", false, 51)]
        static void VendoMenu(MenuCommand c) { Marker<TubeKitVendoPlace>("VendO Place", c); }

        static void Marker<T>(string name, MenuCommand c) where T : Component
        {
            var go = new GameObject(name);
            GameObjectUtility.SetParentAndAlign(go, c != null ? c.context as GameObject : null);
            go.AddComponent<T>();
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Selection.activeGameObject = go;
        }

        /// <summary>
        /// Asks to save the open scenes, makes a new level scene in the Levels folder beside the profile (or a folder
        /// the author chooses), opens it, and adds it to the profile.
        /// </summary>
        internal static void Create(TubeKitModProfile profile)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string folder;
            if (profile != null)
            {
                string p = AssetDatabase.GetAssetPath(profile);
                folder = (Path.GetDirectoryName(p) ?? "Assets").Replace('\\', '/') + "/Levels";
            }
            else
            {
                string chosen = EditorUtility.SaveFolderPanel("Folder for the level", Application.dataPath, "");
                if (string.IsNullOrEmpty(chosen)) return;
                folder = ToAssetPath(chosen);
                if (folder == null)
                {
                    EditorUtility.DisplayDialog("New Level", "Choose a folder inside the project's Assets folder.", "OK");
                    return;
                }
            }
            string name = "Level";
            for (int k = 2; File.Exists(Path.Combine(ProjectFolder, folder, name + ".unity")); k++) name = "Level " + k;
            var scene = Make(folder + "/" + name + ".unity", name, profile, false, out string why);
            if (!scene.IsValid())
            {
                EditorUtility.DisplayDialog("New Level", "The level could not be made: " + why, "OK");
                return;
            }
            var level = FindLevel(scene);
            if (level != null) Selection.activeGameObject = level.gameObject;
        }

        static string ProjectFolder => Path.GetDirectoryName(Application.dataPath);

        static string ToAssetPath(string full)
        {
            string assets = Path.GetFullPath(Application.dataPath).Replace('\\', '/');
            string f = Path.GetFullPath(full).Replace('\\', '/');
            if (f == assets) return "Assets";
            return f.StartsWith(assets + "/", StringComparison.OrdinalIgnoreCase) ? "Assets" + f.Substring(assets.Length) : null;
        }

        internal static TubeKitLevel FindLevel(Scene scene)
        {
            EditorCost.FindLevels++;
            if (!scene.IsValid()) return null;
            foreach (var r in scene.GetRootGameObjects())
            {
                var l = r.GetComponentInChildren<TubeKitLevel>(true);
                if (l != null) return l;
            }
            return null;
        }

        /// <summary>
        /// The starter level as a saved scene at scenePath: a floor, a concrete wall, a steel wall, a pillar, a sun, the
        /// player's start, and the VendO's place, of Unity's shapes with URP Lit materials saved beside the scene. With
        /// additive, the scene opens beside the open ones (the tests), else alone. Added to the profile when one is given.
        /// </summary>
        internal static Scene Make(string scenePath, string displayName, TubeKitModProfile profile, bool additive, out string why)
        {
            why = null;
            try
            {
                string folder = Path.GetDirectoryName(scenePath).Replace('\\', '/');
                Starters.EnsureFolder(folder);
                var active = SceneManager.GetActiveScene();
                var scene = additive ? NewAdditive(scenePath) : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                SceneManager.SetActiveScene(scene);
                string matFolder = folder + "/" + displayName + " Materials";
                Starters.EnsureFolder(matFolder);
                var ground = Mat(matFolder, "Ground", new Color(0.42f, 0.45f, 0.38f), 0f, 0.1f);
                var concrete = Mat(matFolder, "Concrete", new Color(0.62f, 0.62f, 0.6f), 0f, 0.15f);
                var steel = Mat(matFolder, "Steel", new Color(0.55f, 0.57f, 0.6f), 1f, 0.6f);

                var root = new GameObject("Level");
                var level = root.AddComponent<TubeKitLevel>();
                level.displayName = displayName;
                level.id = ExportText.MakeId(displayName);
                level.description = "A yard of Unity's shapes.";

                Shape("Floor", PrimitiveType.Cube, ground, new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
                Shape("Concrete Wall", PrimitiveType.Cube, concrete, new Vector3(-3f, 2f, 12f), new Vector3(5f, 4f, 0.5f));
                var wall = Shape("Steel Wall", PrimitiveType.Cube, steel, new Vector3(3f, 2f, 12f), new Vector3(5f, 4f, 0.5f));
                wall.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
                Shape("Pillar", PrimitiveType.Cylinder, concrete, new Vector3(-8f, 1.5f, 6f), new Vector3(1f, 1.5f, 1f));

                var sun = new GameObject("Sun").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.intensity = 1.1f;
                sun.color = new Color(1f, 0.96f, 0.9f);
                sun.lightmapBakeType = LightmapBakeType.Realtime;
                sun.shadows = LightShadows.None;
                sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

                var start = new GameObject("Player Start");
                start.AddComponent<TubeKitPlayerStart>();
                var place = new GameObject("VendO Place");
                place.transform.SetPositionAndRotation(new Vector3(-2.5f, 0f, 2.5f), Quaternion.LookRotation(new Vector3(2.5f, 0f, -2.5f), Vector3.up));
                place.AddComponent<TubeKitVendoPlace>();

                Preview(level);
                if (!EditorSceneManager.SaveScene(scene, scenePath))
                {
                    why = "the scene could not be saved to " + scenePath + ".";
                    return default;
                }
                if (additive && active.IsValid()) SceneManager.SetActiveScene(active);
                if (profile != null)
                {
                    var asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath);
                    Undo.RecordObject(profile, "Add Level");
                    if (profile.levels == null) profile.levels = new System.Collections.Generic.List<UnityEngine.Object>();
                    if (asset != null && !profile.levels.Contains(asset)) profile.levels.Add(asset);
                    EditorUtility.SetDirty(profile);
                    AssetDatabase.SaveAssets();
                }
                ExportCache.Bump();
                return scene;
            }
            catch (Exception e)
            {
                why = e.Message;
                Debug.LogException(e);
                return default;
            }
        }

        /// <summary>
        /// A new empty scene beside the open ones, saved at scenePath. Unity refuses a new scene added beside an untitled
        /// one ("Cannot create a new scene additively with an untitled scene unsaved"), as a fresh project or batch mode
        /// starts. Then the scene is written as an empty scene file at scenePath and opened beside the others, which
        /// Unity allows. Either way the open scenes stay as they are, their unsaved changes too.
        /// </summary>
        internal static Scene NewAdditive(string scenePath)
        {
            bool untitled = false;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.IsValid() && s.isLoaded && string.IsNullOrEmpty(s.path)) untitled = true;
            }
            if (!untitled) return EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            if (File.Exists(Path.Combine(ProjectFolder, scenePath))) throw new IOException("a file is already at " + scenePath + ".");
            File.WriteAllText(Path.Combine(ProjectFolder, scenePath), EmptySceneFile, new System.Text.UTF8Encoding(false));
            AssetDatabase.ImportAsset(scenePath, ImportAssetOptions.ForceSynchronousImport);
            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        }

        /// <summary>an empty scene file as Unity 6000.3 saves one: its four settings objects with their defaults, and no object</summary>
        const string EmptySceneFile = @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!29 &1
OcclusionCullingSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 2
  m_OcclusionBakeSettings:
    smallestOccluder: 5
    smallestHole: 0.25
    backfaceThreshold: 100
  m_SceneGUID: 00000000000000000000000000000000
  m_OcclusionCullingData: {fileID: 0}
--- !u!104 &2
RenderSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 10
  m_Fog: 0
  m_FogColor: {r: 0.5, g: 0.5, b: 0.5, a: 1}
  m_FogMode: 3
  m_FogDensity: 0.01
  m_LinearFogStart: 0
  m_LinearFogEnd: 300
  m_AmbientSkyColor: {r: 0.212, g: 0.227, b: 0.259, a: 1}
  m_AmbientEquatorColor: {r: 0.114, g: 0.125, b: 0.133, a: 1}
  m_AmbientGroundColor: {r: 0.047, g: 0.043, b: 0.035, a: 1}
  m_AmbientIntensity: 1
  m_AmbientMode: 0
  m_SubtractiveShadowColor: {r: 0.42, g: 0.478, b: 0.627, a: 1}
  m_SkyboxMaterial: {fileID: 10304, guid: 0000000000000000f000000000000000, type: 0}
  m_HaloStrength: 0.5
  m_FlareStrength: 1
  m_FlareFadeSpeed: 3
  m_HaloTexture: {fileID: 0}
  m_SpotCookie: {fileID: 10001, guid: 0000000000000000e000000000000000, type: 0}
  m_DefaultReflectionMode: 0
  m_DefaultReflectionResolution: 128
  m_ReflectionBounces: 1
  m_ReflectionIntensity: 1
  m_CustomReflection: {fileID: 0}
  m_Sun: {fileID: 0}
  m_IndirectSpecularColor: {r: 0.18028378, g: 0.22571412, b: 0.30692285, a: 1}
  m_UseRadianceAmbientProbe: 0
--- !u!157 &3
LightmapSettings:
  m_ObjectHideFlags: 0
  serializedVersion: 12
  m_GISettings:
    serializedVersion: 2
    m_BounceScale: 1
    m_IndirectOutputScale: 1
    m_AlbedoBoost: 1
    m_EnvironmentLightingMode: 0
    m_EnableBakedLightmaps: 1
    m_EnableRealtimeLightmaps: 0
  m_LightmapEditorSettings:
    serializedVersion: 12
    m_Resolution: 2
    m_BakeResolution: 40
    m_AtlasSize: 1024
    m_AO: 0
    m_AOMaxDistance: 1
    m_CompAOExponent: 1
    m_CompAOExponentDirect: 0
    m_ExtractAmbientOcclusion: 0
    m_Padding: 2
    m_LightmapParameters: {fileID: 0}
    m_LightmapsBakeMode: 1
    m_TextureCompression: 1
    m_ReflectionCompression: 2
    m_MixedBakeMode: 2
    m_BakeBackend: 1
    m_PVRSampling: 1
    m_PVRDirectSampleCount: 32
    m_PVRSampleCount: 512
    m_PVRBounces: 2
    m_PVREnvironmentSampleCount: 256
    m_PVREnvironmentReferencePointCount: 2048
    m_PVRFilteringMode: 1
    m_PVRDenoiserTypeDirect: 1
    m_PVRDenoiserTypeIndirect: 1
    m_PVRDenoiserTypeAO: 1
    m_PVRFilterTypeDirect: 0
    m_PVRFilterTypeIndirect: 0
    m_PVRFilterTypeAO: 0
    m_PVREnvironmentMIS: 1
    m_PVRCulling: 1
    m_PVRFilteringGaussRadiusDirect: 1
    m_PVRFilteringGaussRadiusIndirect: 5
    m_PVRFilteringGaussRadiusAO: 2
    m_PVRFilteringAtrousPositionSigmaDirect: 0.5
    m_PVRFilteringAtrousPositionSigmaIndirect: 2
    m_PVRFilteringAtrousPositionSigmaAO: 1
    m_ExportTrainingData: 0
    m_TrainingDataDestination: TrainingData
    m_LightProbeSampleCountMultiplier: 4
  m_LightingDataAsset: {fileID: 20201, guid: 0000000000000000f000000000000000, type: 0}
  m_LightingSettings: {fileID: 0}
--- !u!196 &4
NavMeshSettings:
  serializedVersion: 2
  m_ObjectHideFlags: 0
  m_BuildSettings:
    serializedVersion: 3
    agentTypeID: 0
    agentRadius: 0.5
    agentHeight: 2
    agentSlope: 45
    agentClimb: 0.4
    ledgeDropHeight: 0
    maxJumpAcrossDistance: 0
    minRegionArea: 2
    manualCellSize: 0
    cellSize: 0.16666667
    manualTileSize: 0
    tileSize: 256
    buildHeightMesh: 0
    maxJobWorkers: 0
    preserveTilesOutsideBounds: 0
    debug:
      m_Flags: 0
  m_NavMeshData: {fileID: 0}
";

        static GameObject Shape(string name, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static Material Mat(string folder, string name, Color color, float metal, float smooth)
        {
            string path = folder + "/" + name + ".mat";
            var have = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (have != null) return have;
            var shader = Shader.Find(MaterialBridge.UrpLit);
            var m = new Material(shader != null ? shader : Shader.Find("Standard")) { name = name };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>the material the fix "Add a floor under the start" gives its floor: the starter's Ground beside the scene, else none</summary>
        internal static Material FloorMaterial(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path)) return null;
            string folder = Path.GetDirectoryName(scene.path).Replace('\\', '/');
            return AssetDatabase.LoadAssetAtPath<Material>(folder + "/" + scene.name + " Materials/Ground.mat");
        }

        /// <summary>TubeKit's default sky, as the game draws a level with Sky on Game Default (LevelRules.DefaultSky)</summary>
        internal static Color DefaultSky => new Color(LevelRules.DefaultSky[0], LevelRules.DefaultSky[1], LevelRules.DefaultSky[2], 1f);

        /// <summary>TubeKit's default ambient light, as the game gives a level with Ambient on Game Default</summary>
        internal static Color DefaultAmbient => new Color(LevelRules.DefaultAmbient[0], LevelRules.DefaultAmbient[1], LevelRules.DefaultAmbient[2], 1f) * LevelRules.DefaultAmbientIntensity;

        /// <summary>the sky color the game draws for the level</summary>
        internal static Color SkyOf(TubeKitLevel level) => level != null && level.sky == LevelSky.Color ? level.skyColor : DefaultSky;

        /// <summary>
        /// The level's ambient light, fog, and sky in the scene's own settings, so the Scene view shows them as the game
        /// will: the level's own, or TubeKit's defaults on Game Default. Only for the scene the level is in.
        /// </summary>
        internal static void Preview(TubeKitLevel level)
        {
            if (level == null || !level.gameObject.scene.IsValid()) return;
            var active = SceneManager.GetActiveScene();
            if (active != level.gameObject.scene) return;
            // the Lighting window's own Environment and skybox stay when the level takes them
            if (level.ambient != LevelAmbient.Environment)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = level.ambient == LevelAmbient.Color ? level.ambientColor * level.ambientIntensity : DefaultAmbient;
            }
            if (level.fog != LevelFog.GameDefault)
            {
                RenderSettings.fog = level.fog == LevelFog.Fog && level.fogDensity > 0f;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = level.fogColor;
                RenderSettings.fogDensity = level.fogDensity;
            }
            if (level.sky != LevelSky.Skybox) RenderSettings.skybox = null;
            foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.type == LightType.Directional && l.gameObject.scene == active) { RenderSettings.sun = l; break; }
        }

        /// <summary>
        /// The level's picture: the Scene view as it looks now, 512 x 256, with the level's sky color behind, saved as a
        /// PNG beside the scene and set on the level.
        /// </summary>
        internal static void TakePicture(TubeKitLevel level)
        {
            if (level == null) return;
            var view = SceneView.lastActiveSceneView;
            var from = view != null ? view.camera : null;
            string scenePath = level.gameObject.scene.path;
            if (from == null || string.IsNullOrEmpty(scenePath))
            {
                EditorUtility.DisplayDialog("Take Picture", from == null ? "Open a Scene view and frame the level in it first." : "Save the scene first.", "OK");
                return;
            }
            string path = Path.ChangeExtension(scenePath, null) + " Picture.png";
            if (!Render(from.transform.position, from.transform.rotation, from.fieldOfView, level, ProjectFolder + "/" + path, out string why))
            {
                EditorUtility.DisplayDialog("Take Picture", "The picture could not be taken: " + why, "OK");
                return;
            }
            AssetDatabase.ImportAsset(path);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) ExportFix.Change("Set level picture", level, () => level.picture = tex);
        }

        /// <summary>draws the level from a point into a PNG file. False with the reason when it could not</summary>
        internal static bool Render(Vector3 position, Quaternion rotation, float fieldOfView, TubeKitLevel level, string file, out string why)
        {
            why = null;
            var go = new GameObject("TubeKit level picture") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(PictureWidth, PictureHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var tex = new Texture2D(PictureWidth, PictureHeight, TextureFormat.RGB24, false);
            var was = RenderTexture.active;
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.transform.SetPositionAndRotation(position, rotation);
                cam.fieldOfView = Mathf.Clamp(fieldOfView, 20f, 100f);
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = level != null && level.drawDistance > 0f ? level.drawDistance : 1000f;
                cam.clearFlags = level != null && level.sky == LevelSky.Skybox && RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                cam.backgroundColor = SkyOf(level);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, PictureWidth, PictureHeight), 0, 0);
                tex.Apply();
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllBytes(file, tex.EncodeToPNG());
                return true;
            }
            catch (Exception e)
            {
                why = e.Message;
                return false;
            }
            finally
            {
                RenderTexture.active = was;
                UnityEngine.Object.DestroyImmediate(go);
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
