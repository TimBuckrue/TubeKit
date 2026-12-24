// The inspectors of TubeKit Motion, TubeKit Trigger, and TubeKit On Signal, and what the Scene view draws for them. Motion:
// the clip it plays and how long it is, a button to the Animation window when it has none, and, while it is selected, the
// path its object takes over the clip. Trigger: only the fields its When uses, a menu of the scene's signal names, and a
// button that adds its zone, drawn translucent green. On Signal: the actions this object can take, other features' too.
using TubeKit.Backend;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitMotion))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMotionEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var m = target as TubeKitMotion;
            if (m == null) return;
            serializedObject.Update();
            var src = MotionSampler.Of(m.gameObject);
            if (src == null)
            {
                EditorGUILayout.HelpBox("No animation yet. Select this object, open the Animation window, and press Create to make its clip. TubeKit plays it in the game.", MessageType.Info);
                if (GUILayout.Button("Open the Animation Window")) EditorApplication.ExecuteMenuItem("Window/Animation/Animation");
            }
            else if (src.Clip == null || src.Refused != null)
                EditorGUILayout.HelpBox(m.name + " " + (src.Refused ?? src.Missing) + ".", src.Refused != null ? MessageType.Error : MessageType.Warning);
            else
                EditorGUILayout.LabelField("Clip", src.Clip.name + ", " + ExportText.Num(src.Clip.length) + " s" + (src.Loops ? ", Loop Time on" : ""));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("starts"));
            var plays = serializedObject.FindProperty("plays");
            EditorGUILayout.PropertyField(plays);
            if (!plays.hasMultipleDifferentValues && plays.enumValueIndex == (int)MotionPlays.AsTheClipSays && src != null && src.Clip != null)
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.LabelField(" ", src.Loops ? "Loop, as Loop Time is on" : "Once, as Loop Time is off", EditorStyles.miniLabel);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("speed"));
            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>a signal's name: a text field with a menu of the names the scene uses</summary>
    internal static class SignalField
    {
        internal static void Draw(SerializedProperty p, string label, Component on)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip));
                if (GUILayout.Button(new GUIContent("Names", "The signal names this scene uses"), EditorStyles.miniPullDown, GUILayout.Width(58f)))
                {
                    var menu = new GenericMenu();
                    var names = MotionFeature.NamesIn(on.gameObject.scene);
                    if (names.Count == 0) menu.AddDisabledItem(new GUIContent("No signals in the scene yet"));
                    foreach (var n in names)
                    {
                        string name = n;
                        menu.AddItem(new GUIContent(name), p.stringValue == name, () =>
                        {
                            p.serializedObject.Update();
                            p.stringValue = name;
                            p.serializedObject.ApplyModifiedProperties();
                        });
                    }
                    menu.ShowAsContext();
                }
            }
            if (!p.hasMultipleDifferentValues && p.stringValue.Length > 0 && !MotionFeature.IsSignalName(p.stringValue.Trim()))
                EditorGUILayout.HelpBox("A signal's name is 1 to 40 letters, digits, spaces, hyphens, or underscores.", MessageType.Warning);
        }
    }

    [CustomEditor(typeof(TubeKitTrigger))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitTriggerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var t = target as TubeKitTrigger;
            if (t == null) return;
            serializedObject.Update();
            var when = serializedObject.FindProperty("when");
            EditorGUILayout.PropertyField(when);
            var w = (TriggerWhen)when.enumValueIndex;
            bool one = !when.hasMultipleDifferentValues;
            if (one && w == TriggerWhen.ASignalArrives) SignalField.Draw(serializedObject.FindProperty("signalIn"), "Signal In", t);
            SignalField.Draw(serializedObject.FindProperty("send"), "Send", t);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("delay"), new GUIContent("Delay", "Seconds of game time before it sends, 0 to 3600."));
            if (one && (w == TriggerWhen.TheLevelLoads || w == TriggerWhen.ASignalArrives))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("repeatEvery"), new GUIContent("Repeat Every", serializedObject.FindProperty("repeatEvery").tooltip));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("onlyOnce"));
            serializedObject.ApplyModifiedProperties();
            if (!one) return;
            if ((w == TriggerWhen.ThePlayerEnters || w == TriggerWhen.ThePlayerLeaves) && MotionFeature.ZoneOf(t.gameObject) == null)
            {
                EditorGUILayout.HelpBox("The zone is a Box, Sphere, or Capsule Collider with Is Trigger on this object.", MessageType.Info);
                if (GUILayout.Button("Add a Box Zone"))
                {
                    var b = Undo.AddComponent<BoxCollider>(t.gameObject);
                    b.isTrigger = true;
                    b.center = new Vector3(0f, 1f, 0f);
                    b.size = new Vector3(2f, 2f, 2f);
                    ExportCache.Bump();
                }
            }
            if ((w == TriggerWhen.ItsMotionReachesTheEnd || w == TriggerWhen.ItsMotionReachesTheStart) && MotionSampler.Of(t.gameObject) == null)
                EditorGUILayout.HelpBox("This object has no animation. Animate it in the Animation window.", MessageType.Warning);
        }
    }

    [CustomEditor(typeof(TubeKitOnSignal))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitOnSignalEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var s = target as TubeKitOnSignal;
            if (s == null) return;
            serializedObject.Update();
            SignalField.Draw(serializedObject.FindProperty("signal"), "Signal", s);
            var action = serializedObject.FindProperty("action");
            var choices = MotionFeature.ActionsOf(s.gameObject);
            if (action.hasMultipleDifferentValues) EditorGUILayout.PropertyField(action, new GUIContent("Do"));
            else
            {
                int at = choices.FindIndex(c => c.Key == action.stringValue);
                var labels = choices.Select(c => c.Value).ToList();
                if (at < 0)
                {
                    labels.Insert(0, action.stringValue.Length == 0 ? "(choose)" : MotionFeature.Label(action.stringValue) + " (not on this object)");
                    choices.Insert(0, new System.Collections.Generic.KeyValuePair<string, string>(action.stringValue, labels[0]));
                    at = 0;
                }
                int pick = EditorGUILayout.Popup(new GUIContent("Do", action.tooltip), at, labels.ToArray());
                if (pick != at) action.stringValue = choices[pick].Key;
            }
            serializedObject.ApplyModifiedProperties();
            if (MotionSampler.Of(s.gameObject) == null)
                EditorGUILayout.HelpBox("Play, Play Backward, Toggle Direction, and Stop need an animation on this object, made in the Animation window. Play Sound and Stop Sound need an Audio Source.", MessageType.None);
        }
    }

    internal static class MotionGizmos
    {
        static readonly Color ZoneColor = new Color(0.25f, 0.85f, 0.45f, 0.16f), ZoneEdge = new Color(0.25f, 0.85f, 0.45f, 0.9f);

        /// <summary>a TubeKit Trigger's zone: a translucent green shape, with the signal it sends when selected</summary>
        [DrawGizmo(GizmoType.NonSelected | GizmoType.Selected | GizmoType.Active)]
        static void Zone(TubeKitTrigger t, GizmoType type)
        {
            if (t.when != TriggerWhen.ThePlayerEnters && t.when != TriggerWhen.ThePlayerLeaves) return;
            var col = MotionFeature.ZoneOf(t.gameObject);
            if (col == null) return;
            Gizmos.matrix = t.transform.localToWorldMatrix;
            switch (col)
            {
                case BoxCollider b:
                    Gizmos.color = ZoneColor; Gizmos.DrawCube(b.center, b.size);
                    Gizmos.color = ZoneEdge; Gizmos.DrawWireCube(b.center, b.size);
                    break;
                case SphereCollider s:
                    Gizmos.color = ZoneColor; Gizmos.DrawSphere(s.center, s.radius);
                    Gizmos.color = ZoneEdge; Gizmos.DrawWireSphere(s.center, s.radius);
                    break;
                case CapsuleCollider c:
                    var axis = c.direction == 0 ? Vector3.right : c.direction == 2 ? Vector3.forward : Vector3.up;
                    float half = Mathf.Max(0f, c.height * 0.5f - c.radius);
                    Gizmos.color = ZoneEdge;
                    Gizmos.DrawWireSphere(c.center + axis * half, c.radius);
                    Gizmos.DrawWireSphere(c.center - axis * half, c.radius);
                    break;
            }
            Gizmos.matrix = Matrix4x4.identity;
            if ((type & GizmoType.Selected) != 0 && !string.IsNullOrEmpty(t.send))
                Handles.Label(col.bounds.center + Vector3.up * (col.bounds.extents.y + 0.2f), (t.when == TriggerWhen.ThePlayerEnters ? "enter: " : "leave: ") + t.send);
        }

        static readonly Color PathColor = new Color(1f, 0.75f, 0.2f, 0.9f);

        /// <summary>while a moving part is selected: the path its object takes over its clip, from the clip's position curves</summary>
        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        static void Path(TubeKitMotion m, GizmoType type) => DrawPath(m.gameObject);

        [DrawGizmo(GizmoType.Selected | GizmoType.Active)]
        static void PathOfAnimator(Animator a, GizmoType type)
        {
            if (a.GetComponent<TubeKitMotion>() == null && a.GetComponentInParent<TubeKitLevel>() != null) DrawPath(a.gameObject);
        }

        static void DrawPath(GameObject go)
        {
            var src = MotionSampler.Of(go);
            if (src == null || src.Clip == null || src.Refused != null || AnimationMode.InAnimationMode()) return;
            var clip = src.Clip;
            AnimationCurve x = null, y = null, z = null;
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
            {
                if (b.path != "" || b.type != typeof(Transform)) continue;
                if (b.propertyName == "m_LocalPosition.x") x = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "m_LocalPosition.y") y = AnimationUtility.GetEditorCurve(clip, b);
                else if (b.propertyName == "m_LocalPosition.z") z = AnimationUtility.GetEditorCurve(clip, b);
            }
            if (x == null && y == null && z == null) return;
            var t = go.transform;
            var parent = t.parent != null ? t.parent.localToWorldMatrix : Matrix4x4.identity;
            var here = t.localPosition;
            const int n = 64;
            Gizmos.color = PathColor;
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= n; i++)
            {
                float time = clip.length * i / n;
                var p = new Vector3(x != null ? x.Evaluate(time) : here.x, y != null ? y.Evaluate(time) : here.y, z != null ? z.Evaluate(time) : here.z);
                var w = parent.MultiplyPoint3x4(p);
                if (i > 0) Gizmos.DrawLine(last, w);
                if (i == 0 || i == n) Gizmos.DrawWireSphere(w, 0.05f);
                last = w;
            }
        }
    }
}
