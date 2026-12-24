// TubeKit Spawn's inspector, its drawing in the Scene view, and its lines in the GameObject menu. The inspector shows
// Kind, then the kind's own fields (SpawnKind.Inspector), then Starts, then the level's problems that are about this
// spawn, with their fixes. The Scene view draws every spawn, selected or not, as its kind says (SpawnKind.Gizmo), and a
// click on the drawing selects it.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitSpawn))]
    [CanEditMultipleObjects]
    internal sealed class SpawnEditor : UnityEditor.Editor
    {
        static TubeKitSpawn pickerFor;
        static GUIStyle labelStyle;
        static bool gizmoFailed;

        /// <summary>a check's fix: selects the spawn and opens its search list in the inspector</summary>
        internal static void OpenPicker(TubeKitSpawn spawn)
        {
            if (spawn == null) return;
            pickerFor = spawn;
            Selection.activeGameObject = spawn.gameObject;
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>the Scene view's labels: white on a dark band, readable over any level</summary>
        internal static GUIStyle LabelStyle
        {
            get
            {
                if (labelStyle != null && labelStyle.normal.background != null) return labelStyle;
                var tex = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
                tex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.6f));
                tex.Apply();
                labelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(5, 5, 1, 2),
                    normal = { textColor = Color.white, background = tex },
                };
                return labelStyle;
            }
        }

        public override void OnInspectorGUI()
        {
            var spawn = target as TubeKitSpawn;
            if (spawn == null) return;
            serializedObject.Update();
            var kp = serializedObject.FindProperty("kind");
            var kinds = SpawnKinds.All;
            var labels = new List<string>();
            int cur = -1;
            for (int k = 0; k < kinds.Length; k++)
            {
                labels.Add(kinds[k].Label);
                if (kinds[k].Word == kp.stringValue) cur = k;
            }
            if (cur < 0)
            {
                labels.Add("Unknown (" + kp.stringValue + ")");
                cur = labels.Count - 1;
            }
            EditorGUI.showMixedValue = kp.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup(new GUIContent("Kind", kp.tooltip), cur, labels.ToArray());
            if (EditorGUI.EndChangeCheck() && next >= 0 && next < kinds.Length) kp.stringValue = kinds[next].Word;
            EditorGUI.showMixedValue = false;

            var kind = SpawnKinds.Of(kp.stringValue);
            if (kind != null && !kp.hasMultipleDifferentValues)
            {
                var i = new SpawnInspector(serializedObject, spawn) { OpenPicker = pickerFor == spawn };
                try { kind.Inspector(i); }
                catch (ExitGUIException) { throw; }
                catch (Exception e) { Debug.LogException(e); }
                if (i.OpenPicker && Event.current.type == EventType.Repaint) pickerFor = null;
            }
            var sp = serializedObject.FindProperty("starts");
            EditorGUILayout.PropertyField(sp, new GUIContent("Starts", sp.tooltip));
            serializedObject.ApplyModifiedProperties();

            if (targets.Length > 1) return;
            EditorGUILayout.Space(6f);
            var level = SceneCache.Level(spawn.gameObject.scene);
            if (level == null)
            {
                EditorGUILayout.HelpBox("This scene has no TubeKit Level, so the spawn is not part of a level. Make the level with TubeKit > Create > Level.", MessageType.Info);
                return;
            }
            // the level's problems as last checked: the check runs on the editor's update once changes settle, never here
            var issues = LevelChecks.For(level);
            if (issues == null) return;
            var mine = new List<Issue>();
            foreach (var issue in issues)
                if (About(issue, spawn)) mine.Add(issue);
            if (mine.Count > 0) IssueView.Draw(mine, false, () => { ExportCache.Bump(); Repaint(); });
        }

        static bool About(Issue issue, TubeKitSpawn spawn)
        {
            var c = issue != null ? issue.Context : null;
            return c != null && (c == spawn || c == spawn.gameObject || c == spawn.transform);
        }

        /// <summary>the F key frames what the spawn places</summary>
        bool HasFrameBounds() => target is TubeKitSpawn;

        Bounds OnGetFrameBounds()
        {
            var spawn = (TubeKitSpawn)target;
            var t = spawn.transform;
            var kind = SpawnKinds.Of(spawn.kind);
            var box = kind != null ? kind.Box(spawn) : null;
            var b = box ?? new Bounds(Vector3.up * 0.9f, new Vector3(1f, 1.8f, 1f));
            var center = t.position + t.rotation * b.center;
            return new Bounds(center, Vector3.one * Mathf.Max(b.size.x, b.size.y, b.size.z) * 1.5f);
        }

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
        static void Draw(TubeKitSpawn spawn, GizmoType type)
        {
            var kind = SpawnKinds.Of(spawn.kind);
            bool selected = (type & GizmoType.Selected) != 0;
            if (kind == null)
            {
                Gizmos.color = new Color(1f, 0.35f, 0.3f, 0.9f);
                Gizmos.DrawWireSphere(spawn.transform.position, 0.25f);
                return;
            }
            try { kind.Gizmo(spawn, selected); }
            catch (Exception e)
            {
                if (gizmoFailed) return;
                gizmoFailed = true;
                Debug.LogException(e);
            }
        }

        // ------------------------------------------------------------------------------------------ the menu
        [MenuItem("GameObject/TubeKit/Item Spawn", false, 52)]
        static void ItemMenu(MenuCommand c) => Make("item", "Item Spawn", c);

        [MenuItem("GameObject/TubeKit/Enemy Spawn", false, 53)]
        static void EnemyMenu(MenuCommand c) => Make("enemy", "Enemy Spawn", c);

        /// <summary>a new spawn of the kind at the Scene view's middle on the ground below, or under the selected object</summary>
        internal static TubeKitSpawn Make(string word, string name, MenuCommand c)
        {
            var go = new GameObject(name);
            var parent = c != null ? c.context as GameObject : null;
            GameObjectUtility.SetParentAndAlign(go, parent);
            if (parent == null && SceneView.lastActiveSceneView != null)
            {
                var at = SceneView.lastActiveSceneView.pivot;
                Physics.SyncTransforms();
                if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 50f, ~0, QueryTriggerInteraction.Ignore)) at = hit.point;
                go.transform.position = at;
            }
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = word;
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            Selection.activeGameObject = go;
            return s;
        }
    }
}
