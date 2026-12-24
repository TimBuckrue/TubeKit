// The TubeKit Level inspector: the fields in groups, only those that apply, the level's buttons, and its problems with
// their fixes. A field that names game content has the search button of the game content list, as TubeKit Item's. A change shows the level's ambient light and fog in the Scene view (LevelStarter.Preview).
// Each level feature draws its own fields in the group it names (LevelFeature.Inspector), after that group's own
// fields, and a group of its own after the inspector's groups. Its Scene view part draws while the level is selected.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitLevel))]
    internal sealed class TubeKitLevelEditor : UnityEditor.Editor
    {
        /// <summary>The fields drawn with a search button of the game content list, and what each names.</summary>
        internal static readonly Dictionary<string, IdKind> IdFields = new Dictionary<string, IdKind>
        {
            { "defaultSurface", IdKind.Surface },
        };

        public override void OnInspectorGUI()
        {
            var level = target as TubeKitLevel;
            if (level == null) return;
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();

            var features = new LevelInspector(serializedObject, level);
            Group(LevelInspector.Identity);
            Prop("id", "ID");
            Prop("displayName", "Display Name");
            Prop("description");
            Prop("gridDescription", "Grid Description");
            Prop("picture");
            Prop("contentId", "Content ID");
            Prop("sceneGuid", "Scene ID");
            Features(features, LevelInspector.Identity);

            Group(LevelInspector.SkyAndLight);
            Prop("sky");
            if (level.sky == LevelSky.Color) Indented("skyColor", "Sky Color");
            else if (level.sky == LevelSky.Skybox) Indented("skySize", "Sky Size");
            Prop("ambient");
            if (level.ambient == LevelAmbient.Color)
            {
                Indented("ambientColor", "Color");
                Indented("ambientIntensity", "Intensity");
            }
            Prop("fog");
            if (level.fog == LevelFog.Fog)
            {
                Indented("fogColor", "Color");
                Indented("fogDensity", "Density");
            }
            Features(features, LevelInspector.SkyAndLight);

            Group(LevelInspector.Surfaces);
            Prop("defaultSurface", "Default Surface");
            Features(features, LevelInspector.Surfaces);

            Group(LevelInspector.Game);
            Prop("drawDistance", "Draw Distance");
            Prop("returnToHub", "Return To Hub");
            Prop("soundTail", "Gunshot Tail");
            Prop("soundReverb", "Reverb");
            Prop("soundAmbience", "Ambience");
            Features(features, LevelInspector.Game);
            OwnGroups(features);

            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();
            if (changed) LevelStarter.Preview(level);

            EditorGUILayout.Space(8f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Check", "The level's checks. The TubeKit window's Check also runs the game's own reader on the export."))) ExportCache.Bump();
                if (GUILayout.Button(new GUIContent("Take Picture", "The Scene view as it looks now becomes the level's picture in the Hub's panel, 512 x 256.")))
                    Ui.Later(() => LevelStarter.TakePicture(level));
            }
            EditorGUILayout.Space(4f);
            // the level's problems as last checked: the check runs on the editor's update once changes settle, never here
            var issues = LevelChecks.For(level);
            if (issues == null) return;
            if (issues.Count == 0) EditorGUILayout.HelpBox("No problems. Test in Game in the TubeKit window loads the level in the game.", MessageType.None);
            else IssueView.Draw(issues, false, () => { ExportCache.Bump(); Repaint(); });
        }

        static readonly string[] OwnGroupNames = { LevelInspector.Identity, LevelInspector.SkyAndLight, LevelInspector.Surfaces, LevelInspector.Game };

        /// <summary>the fields of each feature that names this group, in the features' order</summary>
        static void Features(LevelInspector i, string group)
        {
            foreach (var f in LevelFeatureList.All)
                if (f.InspectorGroup == group) Draw(f, i);
        }

        /// <summary>the groups features name that the inspector does not have, each once, in the features' order</summary>
        static void OwnGroups(LevelInspector i)
        {
            var done = new HashSet<string>(OwnGroupNames, StringComparer.Ordinal);
            foreach (var f in LevelFeatureList.All)
            {
                string g = f.InspectorGroup;
                if (string.IsNullOrEmpty(g) || !done.Add(g)) continue;
                Group(g);
                Features(i, g);
            }
        }

        static void Draw(LevelFeature f, LevelInspector i)
        {
            try { f.Inspector(i); }
            catch (ExitGUIException) { throw; }
            catch (Exception e) { Debug.LogException(e); }
        }

        void OnSceneGUI()
        {
            var level = target as TubeKitLevel;
            if (level == null) return;
            foreach (var f in LevelFeatureList.All)
            {
                try { f.SceneGui(level); }
                catch (ExitGUIException) { throw; }
                catch (Exception e) { Debug.LogException(e); }
            }
        }

        static void Group(string name)
        {
            EditorGUILayout.Space(6f);
            EditorGUILayout.LabelField(name, EditorStyles.boldLabel);
        }

        void Prop(string name, string label = null)
        {
            var p = serializedObject.FindProperty(name);
            if (p == null) return;
            if (IdFields.TryGetValue(name, out var kind) && p.propertyType == SerializedPropertyType.String)
                ContentIdField.Layout(p, new GUIContent(label ?? p.displayName, p.tooltip), kind);
            else if (label != null) EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip), true);
            else EditorGUILayout.PropertyField(p, true);
        }

        void Indented(string name, string label)
        {
            using (new EditorGUI.IndentLevelScope()) Prop(name, label);
        }
    }
}
