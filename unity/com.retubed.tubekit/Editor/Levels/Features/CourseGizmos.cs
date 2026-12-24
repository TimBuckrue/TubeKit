// TubeKit Course's inspector and what the Scene view draws of a course (CourseFeature.Editor.cs exports it).
//   - TubeKit Course: its fields, buttons that create the stop buttons, the course at a glance (targets by type, the
//     fewest rounds, the most points, and the time each medal allows at the most points), and Suggest Medals, which sets
//     the medals from the most points and a par time the maker types.
//   - In the Scene view, always: each area as a translucent green box with its fault line on its floor, the start with
//     the start panel, a player's height, and the facing, each stop button in red, and the stage's limit in gray.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>what a course holds: its targets, the fewest rounds, and the most points</summary>
    internal sealed class CourseTally
    {
        internal readonly SortedDictionary<string, int> ByType = new SortedDictionary<string, int>(StringComparer.Ordinal);
        internal int Rounds, Points, Uncounted;

        internal static CourseTally Of(UnityEngine.SceneManagement.Scene scene)
        {
            var t = new CourseTally();
            foreach (var r in scene.GetRootGameObjects())
                foreach (var s in r.GetComponentsInChildren<TubeKitSpawn>(false))
                {
                    if (s.kind != "courseTarget") continue;
                    int ti = Math.Max(0, Array.IndexOf(CourseTargetKind.Types, s.targetType));
                    string type = CourseTargetKind.Types[ti];
                    string label = CourseTargetKind.TypeLabels[ti];
                    t.ByType[label] = t.ByType.TryGetValue(label, out var n) ? n + 1 : 1;
                    switch (type)
                    {
                        case "paper":
                        case "animated": t.Rounds += 2; t.Points += 10; break;
                        case "steel": t.Rounds += 1; t.Points += 5; break;
                        case "spinner":
                            string v = s.targetVariant ?? "texasStar4";
                            int plates = v.Length > 0 && char.IsDigit(v[v.Length - 1]) ? v[v.Length - 1] - '0' : 4;
                            t.Rounds += plates;
                            t.Points += plates * 5;
                            break;
                        case "plateRack": t.Uncounted++; break;
                    }
                }
            return t;
        }

        static readonly Dictionary<int, KeyValuePair<int, CourseTally>> shown = new Dictionary<int, KeyValuePair<int, CourseTally>>();

        /// <summary>
        /// the same for an inspector draw: worked out the first time, then again after a change only once the changes
        /// settled (LevelChecks.Settled), so a draw while a maker drags or types never walks the scene
        /// </summary>
        internal static CourseTally Shown(UnityEngine.SceneManagement.Scene scene)
        {
            if (shown.TryGetValue(scene.handle, out var hit) && (hit.Key == ExportCache.Version || !LevelChecks.Settled)) return hit.Value;
            var t = Of(scene);
            shown[scene.handle] = new KeyValuePair<int, CourseTally>(ExportCache.Version, t);
            return t;
        }

        /// <summary>the time a score allows at the most points, in seconds, or 0</summary>
        internal float TimeFor(int score) => score > 0 && Points > 0 ? Points * 1000f / score : 0f;
    }

    [CustomEditor(typeof(TubeKitCourse))]
    internal sealed class TubeKitCourseEditor : UnityEditor.Editor
    {
        const string ParKey = "TubeKit.Course.Par";

        public override void OnInspectorGUI()
        {
            var course = (TubeKitCourse)target;
            serializedObject.Update();
            EditorGUILayout.LabelField(" ", "Its name, description, and picture are the TubeKit Level's. Its start is the TubeKit Player Start.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("pack"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("packPicture"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("kit"));
            EditorGUILayout.Space(4);
            var tally = CourseTally.Shown(course.gameObject.scene);
            foreach (var m in new[] { "bronze", "silver", "gold" })
            {
                var p = serializedObject.FindProperty(m);
                EditorGUILayout.PropertyField(p, new GUIContent(char.ToUpperInvariant(m[0]) + m.Substring(1), p.tooltip));
                float time = tally.TimeFor(p.intValue);
                string hf = (p.intValue / 1000f).ToString("0.###");
                EditorGUILayout.LabelField(" ", "Hit factor " + hf + (time > 0f ? $", {time:0.0} s at the most points" : ""), EditorStyles.miniLabel);
            }
            Suggest(course, tally);
            EditorGUILayout.Space(4);
            Stop(course, "stopButton", "Stop Button", course.stopButton == null);
            Stop(course, "secondStopButton", "Second Stop Button", course.stopButton != null && course.secondStopButton == null);
            serializedObject.ApplyModifiedProperties();
            EditorGUILayout.Space(4);
            var lines = new List<string>();
            foreach (var kv in tally.ByType) lines.Add(kv.Value + " " + kv.Key.ToLowerInvariant());
            string summary = lines.Count == 0 ? "No targets yet. Add TubeKit Spawns of the kind Course Target."
                : string.Join(", ", lines.ToArray()) + ". At least " + tally.Rounds + " rounds, at most " + tally.Points + " points"
                  + (tally.Uncounted > 0 ? ", the stand plate racks' plates not counted." : ".");
            EditorGUILayout.HelpBox(summary, MessageType.None);
        }

        void Stop(TubeKitCourse course, string field, string label, bool offerCreate)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty(field), new GUIContent(label, serializedObject.FindProperty(field).tooltip));
                if (offerCreate && GUILayout.Button(new GUIContent("Create", "Adds the button beside the player start, at hand height."), GUILayout.Width(60f)))
                {
                    serializedObject.ApplyModifiedProperties();
                    CourseFeature.AddStop(course, CourseFeature.StartOf(course.gameObject.scene));
                    serializedObject.Update();
                }
            }
        }

        /// <summary>the medals from the most points and a par time: gold at par, silver at a third more time, bronze at twice the time</summary>
        void Suggest(TubeKitCourse course, CourseTally tally)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                float par = SessionState.GetFloat(ParKey, 20f);
                float next = EditorGUILayout.FloatField(new GUIContent("Par Time", "The seconds a good run takes at the most points. Suggest Medals sets gold at it."), par);
                if (!Mathf.Approximately(next, par)) SessionState.SetFloat(ParKey, Mathf.Max(1f, next));
                using (new EditorGUI.DisabledScope(tally.Points == 0))
                    if (GUILayout.Button(new GUIContent("Suggest Medals", "Gold at the par time, silver at a third more time, bronze at twice the time, all at the most points."), GUILayout.Width(120f)))
                    {
                        var m = Suggested(tally.Points, Mathf.Max(1f, next));
                        Undo.RecordObject(course, "Suggest Medals");
                        course.bronze = m[0];
                        course.silver = m[1];
                        course.gold = m[2];
                        EditorUtility.SetDirty(course);
                        ExportCache.Bump();
                        serializedObject.Update();
                    }
            }
        }

        /// <summary>bronze, silver, gold for the most points and a par time</summary>
        internal static int[] Suggested(int points, float par)
        {
            int gold = Mathf.Max(3, Mathf.RoundToInt(points * 1000f / par / 10f) * 10);
            int silver = Mathf.Max(2, Mathf.RoundToInt(points * 1000f / (par * 4f / 3f) / 10f) * 10);
            int bronze = Mathf.Max(1, Mathf.RoundToInt(points * 1000f / (par * 2f) / 10f) * 10);
            if (silver >= gold) silver = gold - 1;
            if (bronze >= silver) bronze = silver - 1;
            return new[] { bronze, silver, gold };
        }
    }

    internal static class CourseGizmos
    {
        [MenuItem("GameObject/TubeKit/Course Target", false, 54)]
        static void TargetMenu(MenuCommand c) => SpawnEditor.Make("courseTarget", "Course Target", c);

        [MenuItem("GameObject/TubeKit/Course Area", false, 55)]
        static void AreaMenu(MenuCommand c)
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            var a = CourseFeature.AddArea(scene, CourseFeature.StartOf(scene));
            Selection.activeGameObject = a.gameObject;
        }

        static readonly Color AreaColor = new Color(0.25f, 0.9f, 0.4f, 1f), StopColor = new Color(0.95f, 0.2f, 0.2f, 1f), StageColor = new Color(0.6f, 0.6f, 0.6f, 0.6f),
            StartColor = new Color(0.3f, 0.75f, 1f, 1f);

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Pickable)]
        static void Area(TubeKitCourseArea a, GizmoType type)
        {
            var b = a.GetComponent<BoxCollider>();
            if (b == null) return;
            bool selected = (type & GizmoType.Selected) != 0;
            var t = a.transform;
            var size = Vector3.Scale(b.size, t.lossyScale);
            var m = Matrix4x4.TRS(t.TransformPoint(b.center), Quaternion.Euler(0f, t.eulerAngles.y, 0f), Vector3.one);
            Gizmos.matrix = m;
            Gizmos.color = new Color(AreaColor.r, AreaColor.g, AreaColor.b, selected ? 0.18f : 0.08f);
            Gizmos.DrawCube(Vector3.zero, size);
            Gizmos.color = new Color(AreaColor.r, AreaColor.g, AreaColor.b, 0.6f);
            Gizmos.DrawWireCube(Vector3.zero, size);
            Gizmos.matrix = Matrix4x4.identity;
            // the fault line on the floor
            float y = -size.y / 2 + 0.01f, x = size.x / 2, z = size.z / 2;
            Handles.color = AreaColor;
            Handles.DrawAAPolyLine(5f, m.MultiplyPoint3x4(new Vector3(-x, y, -z)), m.MultiplyPoint3x4(new Vector3(x, y, -z)), m.MultiplyPoint3x4(new Vector3(x, y, z)),
                m.MultiplyPoint3x4(new Vector3(-x, y, z)), m.MultiplyPoint3x4(new Vector3(-x, y, -z)));
        }

        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected)]
        static void Course(TubeKitCourse c, GizmoType type)
        {
            bool selected = (type & GizmoType.Selected) != 0;
            var start = CourseFeature.StartShown(c.gameObject.scene);
            var m = Matrix4x4.TRS(start.position, start.rotation, Vector3.one);
            // the start: a player's height and facing, and the start panel in front of it
            Handles.color = StartColor;
            Handles.DrawWireDisc(start.position, Vector3.up, 0.3f);
            Handles.DrawWireDisc(start.position + Vector3.up * 1.8f, Vector3.up, 0.3f);
            Handles.DrawLine(start.position + start.rotation * new Vector3(0.3f, 0f, 0f), start.position + start.rotation * new Vector3(0.3f, 1.8f, 0f));
            Handles.DrawLine(start.position + start.rotation * new Vector3(-0.3f, 0f, 0f), start.position + start.rotation * new Vector3(-0.3f, 1.8f, 0f));
            Handles.ArrowHandleCap(0, start.position + Vector3.up * 0.05f, start.rotation, 1f, EventType.Repaint);
            var panel = new[] { new Vector3(-0.35f, 1.1f, 1.7f), new Vector3(0.35f, 1.1f, 1.7f), new Vector3(0.35f, 1.5f, 1.9f), new Vector3(-0.35f, 1.5f, 1.9f) };
            var pw = new Vector3[4];
            for (int k = 0; k < 4; k++) pw[k] = m.MultiplyPoint3x4(panel[k]);
            Handles.color = new Color(StartColor.r, StartColor.g, StartColor.b, 0.3f);
            Handles.DrawAAConvexPolygon(pw);
            Handles.Label(start.position + Vector3.up * 2.1f, "Course start", SpawnEditor.LabelStyle);
            // the stop buttons
            foreach (var s in new[] { c.stopButton, c.secondStopButton })
            {
                if (s == null) continue;
                Gizmos.color = StopColor;
                Gizmos.DrawWireCube(s.position - Vector3.up * 0.5f, new Vector3(0.5f, 1f, 0.5f));
                Handles.color = StopColor;
                Handles.DrawSolidDisc(s.position, Vector3.up, 0.12f);
                Handles.Label(s.position + Vector3.up * 0.25f, "Stop", SpawnEditor.LabelStyle);
            }
            // the stage's limit
            if (!selected) return;
            var stage = new Bounds();
            stage.SetMinMax(new Vector3(-CourseFeature.StageHalfWidth, CourseFeature.StageBottom, -CourseFeature.StageHalfWidth),
                new Vector3(CourseFeature.StageHalfWidth, CourseFeature.StageTop, CourseFeature.StageHalfWidth));
            Gizmos.color = StageColor;
            Gizmos.DrawWireCube(stage.center, stage.size);
        }
    }
}
