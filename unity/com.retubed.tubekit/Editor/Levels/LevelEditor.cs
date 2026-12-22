// The TubeKit Level inspector: the fields in groups, only those that apply, the level's buttons, and its problems with
// their fixes. A field that names game content has the search button of the game content list, as TubeKit Item's. A change shows the level's ambient light and fog in the Scene view (LevelStarter.Preview).
using System.Collections.Generic;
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

            Group("Identity");
            Prop("id", "ID");
            Prop("displayName", "Display Name");
            Prop("description");
            Prop("gridDescription", "Grid Description");
            Prop("picture");
            Prop("contentId", "Content ID");
            Prop("sceneGuid", "Scene ID");

            Group("Sky and Light");
            Prop("sky");
            if (level.sky == LevelSky.Color) Indented("skyColor", "Sky Color");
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

            Group("Surfaces");
            Prop("defaultSurface", "Default Surface");

            Group("Game");
            Prop("drawDistance", "Draw Distance");
            Prop("returnToHub", "Return To Hub");
            Prop("soundTail", "Gunshot Tail");
            Prop("soundReverb", "Reverb");
            Prop("soundAmbience", "Ambience");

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
            var issues = LevelExporter.Validate(level);
            if (issues.Count == 0) EditorGUILayout.HelpBox("No problems. Test in Game in the TubeKit window loads the level in the game.", MessageType.None);
            else IssueView.Draw(issues, false, () => { ExportCache.Bump(); Repaint(); });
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
