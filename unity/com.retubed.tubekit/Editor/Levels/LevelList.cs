// The profile's levels list: its checks (ModBuild.Check) and how the profile's inspector and the TubeKit window draw it.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class LevelList
    {
        /// <summary>true when the profile lists a level scene</summary>
        internal static bool Any(TubeKitModProfile p)
        {
            if (p == null || p.levels == null) return false;
            foreach (var o in p.levels) if (o != null) return true;
            return false;
        }

        /// <summary>the list's own checks: empty lines, objects that are not scenes, a scene twice, and Own Source</summary>
        internal static void Check(TubeKitModProfile p, Action<IssueLevel, string, UnityEngine.Object> add)
        {
            var list = p.levels ?? new List<UnityEngine.Object>();
            if (list.Count == 0) return;
            var seen = new HashSet<UnityEngine.Object>();
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                if (o == null)
                {
                    add(IssueLevel.Error, ReferenceEquals(o, null)
                        ? $"Line {i + 1} of the levels list is empty. Choose a scene or remove the line."
                        : $"Line {i + 1} of the levels list points to a scene that was deleted. Choose it again or remove the line.", p);
                    continue;
                }
                if (LevelExporter.ScenePath(o) == null) { add(IssueLevel.Error, $"{o.name} is not a scene. The levels list takes scenes.", o); continue; }
                if (!seen.Add(o)) add(IssueLevel.Error, $"{o.name} is listed twice. Remove one line.", o);
            }
            if (p.code == ModCodeMode.OwnSource && Any(p))
                add(IssueLevel.Warning, "Own Source adds no levels by itself. Call mod.Levels.AddPackage on the item package in your code, or the levels are not in the game.", p);
        }

        /// <summary>the list in an inspector: one scene field per line, a remove button on each, and buttons to add one</summary>
        internal static void Draw(SerializedProperty list, TubeKitModProfile profile)
        {
            EditorGUILayout.LabelField(new GUIContent("Levels", list.tooltip));
            using (new EditorGUI.IndentLevelScope())
            {
                if (list.arraySize == 0) EditorGUILayout.LabelField(" ", "No levels. A mod may have none.", Ui.Mini);
                int remove = -1;
                for (int i = 0; i < list.arraySize; i++)
                {
                    var el = list.GetArrayElementAtIndex(i);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var now = EditorGUILayout.ObjectField(new GUIContent("Level " + (i + 1)), el.objectReferenceValue as SceneAsset, typeof(SceneAsset), false);
                        if (now != el.objectReferenceValue) el.objectReferenceValue = now;
                        if (GUILayout.Button(new GUIContent("-", "Take the level out of the mod. The scene stays."), GUILayout.Width(22f))) remove = i;
                    }
                }
                if (remove >= 0)
                {
                    list.GetArrayElementAtIndex(remove).objectReferenceValue = null;
                    list.DeleteArrayElementAtIndex(remove);
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(EditorGUI.indentLevel * 15f);
                    if (GUILayout.Button(new GUIContent("Add Scene", "Add a line, then choose a scene with a TubeKit Level.")))
                        list.InsertArrayElementAtIndex(list.arraySize);
                    if (profile != null && GUILayout.Button(new GUIContent("New Level", "Makes a new level scene of Unity's shapes and adds it here, as TubeKit > Create > Level does.")))
                        Ui.Later(() => LevelStarter.Create(profile));
                }
            }
        }
    }
}
