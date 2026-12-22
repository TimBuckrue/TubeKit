// TubeKit > Set Up Project: a URP asset and its renderer in Assets\Settings, assigned in Graphics and in every Quality
// level, linear color, and a sample mod (a profile and three items made of Unity's shapes) in Assets\<the project's name>. A second
// run changes nothing. On the first load of a project with no render pipeline, the editor offers it once.
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    [InitializeOnLoad]
    internal static class ProjectSetup
    {
        const string SettingsFolder = "Assets/Settings";
        const string PipelinePath = SettingsFolder + "/TubeKit URP.asset";
        const string RendererPath = SettingsFolder + "/TubeKit URP Renderer.asset";
        const string ProjectFile = "ProjectSettings/TubeKitProject.json";

        [Serializable]
        sealed class ProjectInfo
        {
            public string name = "";
        }

        /// <summary>The project's name from tubekit.py unity-new --name, else "Sample Mod".</summary>
        static string SampleName()
        {
            try
            {
                if (File.Exists(ProjectFile))
                {
                    var info = JsonUtility.FromJson<ProjectInfo>(File.ReadAllText(ProjectFile));
                    var n = info != null ? (info.name ?? "").Trim() : "";
                    if (n.Length > 0) return Imports.SafeFolder(n);
                }
            }
            catch (Exception) { }
            return "Sample Mod";
        }

        /// <summary>yourname. and the name's letters and digits in lowercase.</summary>
        static string SampleGuid(string name)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var c in (name ?? "").ToLowerInvariant())
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
            return "yourname." + (sb.Length > 0 ? sb.ToString() : "samplemod");
        }

        static ProjectSetup()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += Offer;
        }

        static string NotNowKey { get { return "TubeKit.SetupNotNow." + Ui.ProjectKey; } }

        static void Offer()
        {
            if (Application.isBatchMode || SessionState.GetBool("TubeKit.SetupOffered", false)) return;
            SessionState.SetBool("TubeKit.SetupOffered", true);
            if (GraphicsSettings.defaultRenderPipeline != null || EditorPrefs.GetBool(NotNowKey, false)) return;
            if (EditorUtility.DisplayDialog("TubeKit",
                    "This project has no render pipeline. Set Up Project makes a URP asset, sets linear color, and adds a sample mod.",
                    "Set Up Project", "Not Now"))
                Run(true);
            else
                EditorPrefs.SetBool(NotNowKey, true);
        }

        [MenuItem("TubeKit/Set Up Project", false, 2)]
        static void Menu()
        {
            Run(true);
        }

        /// <summary>For -executeMethod: the same as the menu, with no dialog. Leaves the editor running.</summary>
        public static void RunBatch()
        {
            Run(false);
        }

        internal static void Run(bool interactive)
        {
            if (Application.isBatchMode) interactive = false;
            var pipeline = Pipeline();
            if (GraphicsSettings.defaultRenderPipeline != pipeline && !(GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset))
                GraphicsSettings.defaultRenderPipeline = pipeline;
            QualityLevels(GraphicsSettings.defaultRenderPipeline ?? pipeline);
            if (PlayerSettings.colorSpace != ColorSpace.Linear) PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();

            var profile = Sample(out string why);
            AssetDatabase.SaveAssets();
            if (why != null)
            {
                if (interactive) EditorUtility.DisplayDialog("TubeKit", why, "OK");
                else Debug.LogWarning("TubeKit: " + why);
            }
            if (interactive)
            {
                var w = TubeKitWindow.Open();
                if (Ui.OpenProfile == null && profile != null) w.SetProfile(profile);
            }
        }

        /// <summary>The project's URP asset: the one Graphics has, else TubeKit's in Assets\Settings, made when missing.</summary>
        static UniversalRenderPipelineAsset Pipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset current) return current;
            var kept = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (kept != null) return kept;
            Starters.EnsureFolder(SettingsFolder);
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath) ?? MakeRenderer();
            var asset = UniversalRenderPipelineAsset.Create(data);
            asset.name = Path.GetFileNameWithoutExtension(PipelinePath);
            AssetDatabase.CreateAsset(asset, PipelinePath);
            return asset;
        }

        /// <summary>The renderer as URP's own Create menu makes it (with its post-processing data), else a plain one.</summary>
        static UniversalRendererData MakeRenderer()
        {
            try
            {
                var m = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public,
                                                                       null, new[] { typeof(string), typeof(RendererType), typeof(bool), typeof(string) }, null);
                if (m != null && m.Invoke(null, new object[] { RendererPath, RendererType.UniversalRenderer, false, "Renderer" }) is UniversalRendererData made)
                    return made;
            }
            catch (Exception) { }
            var data = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(data, RendererPath);
            return data;
        }

        /// <summary>Every Quality level with no URP asset gets this one.</summary>
        static void QualityLevels(RenderPipelineAsset pipeline)
        {
            if (pipeline == null) return;
            var all = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (all != null && all.Length > 0 && all[0] != null)
            {
                var so = new SerializedObject(all[0]);
                var levels = so.FindProperty("m_QualitySettings");
                bool done = levels != null && levels.isArray;
                if (done)
                {
                    for (int i = 0; i < levels.arraySize; i++)
                    {
                        var p = levels.GetArrayElementAtIndex(i).FindPropertyRelative("customRenderPipeline");
                        if (p == null) { done = false; break; }
                        if (!(p.objectReferenceValue is UniversalRenderPipelineAsset)) p.objectReferenceValue = pipeline;
                    }
                    if (done)
                    {
                        so.ApplyModifiedPropertiesWithoutUndo();
                        return;
                    }
                }
            }
            // the same through the Quality API, one level at a time
            int was = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                if (QualitySettings.GetRenderPipelineAssetAt(i) is UniversalRenderPipelineAsset) continue;
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(was, false);
        }

        /// <summary>The sample profile and its three items, each made only when missing.</summary>
        static TubeKitModProfile Sample(out string why)
        {
            why = null;
            string sampleName = SampleName();
            string sampleFolder = "Assets/" + sampleName;
            string sampleProfile = sampleFolder + "/" + sampleName + ".asset";
            string sampleItems = sampleFolder + "/Items";
            Starters.EnsureFolder(sampleItems);
            var items = new[]
            {
                (StarterKind.Prop, "Box", "Box"),
                (StarterKind.RailAttachment, "Rail Cover", "RailCover"),
                (StarterKind.RailLight, "Rail Light", "RailLight"),
            };
            var profile = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(sampleProfile);
            bool newProfile = profile == null;
            if (newProfile)
            {
                profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.guid = SampleGuid(sampleName);
                profile.modName = sampleName;
                profile.version = "1.0.0";
                profile.author = "yourname";
                profile.description = "A box, a rail cover, and a rail light.";
                AssetDatabase.CreateAsset(profile, sampleProfile);
            }
            foreach (var (kind, name, id) in items)
            {
                var path = sampleItems + "/" + name + ".prefab";
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null)
                {
                    Starters.Make(kind, path, id, name, null, false, out string fail);
                    if (fail != null) { why = fail; break; }
                    asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                }
                // a profile made now lists every sample. One the author changed is left as it is
                if (newProfile && asset != null && !profile.items.Contains(asset)) profile.items.Add(asset);
            }
            if (newProfile)
            {
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
            return profile;
        }
    }
}
