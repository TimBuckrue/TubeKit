// The inspectors of an item's parts: only the fields that apply, and one line of help where the meaning is not plain.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class PartGui
    {
        /// <summary>A message when the part is not under an item root.</summary>
        internal static TubeKitItem RootOrMessage(Component part)
        {
            var root = Ui.ItemOf(part.gameObject);
            if (root == null)
                EditorGUILayout.HelpBox("This is not part of an item. Put it under a GameObject with a TubeKit Item.", MessageType.Warning);
            return root;
        }

        internal static void Help(string text)
        {
            EditorGUILayout.LabelField(text, Ui.Mini);
        }
    }

    [CustomEditor(typeof(TubeKitAttachPoint))]
    internal sealed class TubeKitAttachPointEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var p = (TubeKitAttachPoint)target;
            PartGui.Help("Y points out of the mount. Z runs along it.");
            var root = PartGui.RootOrMessage(p);
            if (root != null && root.kind != ItemKind.Attachment)
                EditorGUILayout.HelpBox("The item is a prop, so this point does nothing. Set the item's kind to Attachment.", MessageType.Info);
        }
    }

    [CustomEditor(typeof(TubeKitMountSensor))]
    internal sealed class TubeKitMountSensorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var s = (TubeKitMountSensor)target;
            PartGui.Help("Its box colliders find the mount.");
            PartGui.RootOrMessage(s);
            if (s.GetComponent<BoxCollider>() == null)
            {
                EditorGUILayout.HelpBox("It has no box collider. Add one around the part that touches the mount.", MessageType.Error);
                if (GUILayout.Button("Add Box Collider"))
                    Ui.Later(() =>
                    {
                        if (s == null) return;
                        var box = Undo.AddComponent<BoxCollider>(s.gameObject);
                        box.size = new Vector3(0.02f, 0.008f, 0.05f);
                        box.isTrigger = true;
                    });
            }
        }
    }

    [CustomEditor(typeof(TubeKitSurface))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitSurfaceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var p = serializedObject.FindProperty("surface");
            ContentIdField.Layout(p, new GUIContent("Surface", p.tooltip), IdKind.Surface);
            serializedObject.ApplyModifiedProperties();
            var s = (TubeKitSurface)target;
            if (s != null && s.GetComponent<Collider>() == null)
                EditorGUILayout.HelpBox("This GameObject has no collider, so the surface is used for nothing. Put it beside a collider.", MessageType.Warning);
        }
    }

    [CustomEditor(typeof(TubeKitGrabPoint))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitGrabPointEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            // on a round, a magazine, a gun, or a glove skin made from a template: what to use instead, first
            bool onTemplate = targets.Length == 1 && GunGrips.Box((TubeKitGrabPoint)target);
            serializedObject.Update();
            var so = serializedObject;
            var name = so.FindProperty("pointName");
            EditorGUILayout.PropertyField(name, new GUIContent("Point Name", name.tooltip));
            var copyFrom = so.FindProperty("copyFrom");
            ContentIdField.Layout(copyFrom, new GUIContent("Copy From", copyFrom.tooltip), IdKind.GameItem);
            var copyPoint = so.FindProperty("copyPoint");
            EditorGUILayout.PropertyField(copyPoint, new GUIContent("Copy Point", copyPoint.tooltip));
            var shape = so.FindProperty("shape");
            EditorGUILayout.PropertyField(shape);
            if (shape.hasMultipleDifferentValues || shape.enumValueIndex == (int)GrabShape.Edge)
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.PropertyField(so.FindProperty("edgeLength"), new GUIContent("Edge Length", "An edge's length in meters."));
            EditorGUILayout.PropertyField(so.FindProperty("slide"));
            EditorGUILayout.PropertyField(so.FindProperty("nearOnly"));
            EditorGUILayout.PropertyField(so.FindProperty("hands"));
            EditorGUILayout.PropertyField(so.FindProperty("distanceMultiplier"));
            var copies = so.FindProperty("copiesAround");
            EditorGUILayout.PropertyField(copies);
            if (copies.hasMultipleDifferentValues || copies.intValue > 0)
                using (new EditorGUI.IndentLevelScope())
                    EditorGUILayout.PropertyField(so.FindProperty("copiesAxis"), new GUIContent("Copies Axis", "The axis the copies turn about, in the grab point's space."));
            so.ApplyModifiedProperties();

            if (targets.Length != 1 || onTemplate) return;
            var g = (TubeKitGrabPoint)target;
            var root = PartGui.RootOrMessage(g);
            if (root != null && g.gameObject == root.gameObject)
                EditorGUILayout.HelpBox("A grab point goes on an empty child of the item, not on its root. Move it to a child.", MessageType.Error);
            else if (g.transform.childCount > 0 || g.GetComponent<Renderer>() != null || g.GetComponent<Collider>() != null || g.GetComponent<Light>() != null)
                EditorGUILayout.HelpBox("A grab point's GameObject holds nothing else. Move its mesh, colliders, light, and children to another GameObject.", MessageType.Error);
            else if (g.transform.localScale != Vector3.one)
                EditorGUILayout.HelpBox("A grab point's scale must be 1.", MessageType.Error);
            if (root != null && g.gameObject != root.gameObject) GameGrabTurn.Gui(g, root);       // Turn as the Game's (GameGrabTurn.cs)
            HandMenus.GrabPointButton(g);
        }
    }

    [CustomEditor(typeof(TubeKitToggle))]
    internal sealed class TubeKitToggleEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            var name = so.FindProperty("toggleName");
            EditorGUILayout.PropertyField(name, new GUIContent("Toggle Name", name.tooltip));
            var button = so.FindProperty("button");
            EditorGUILayout.PropertyField(button);
            EditorGUILayout.PropertyField(so.FindProperty("startsOn"));
            EditorGUILayout.PropertyField(so.FindProperty("worksWhileAttached"));
            EditorGUILayout.PropertyField(so.FindProperty("maxPress"), new GUIContent("Max Press", "Seconds. A longer press does not flip it."));
            EditorGUILayout.PropertyField(so.FindProperty("soundOn"));
            EditorGUILayout.PropertyField(so.FindProperty("soundOff"));
            so.ApplyModifiedProperties();

            var t = (TubeKitToggle)target;
            var root = t.GetComponent<TubeKitItem>();
            if (root == null)
            {
                EditorGUILayout.HelpBox("A toggle goes on the item's root, beside its TubeKit Item. Move it there.", MessageType.Error);
                return;
            }
            if (root.kind == ItemKind.Attachment && t.button == ToggleButton.Primary)
                EditorGUILayout.HelpBox("Primary also takes a held attachment off its mount. Use Secondary or Trigger.", MessageType.Warning);
        }
    }

    [CustomEditor(typeof(TubeKitShowWhen))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitShowWhenEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var p = serializedObject.FindProperty("toggleName");
            var s = (TubeKitShowWhen)target;
            var root = PartGui.RootOrMessage(s);
            var names = new List<string>();
            if (root != null) foreach (var t in root.GetComponents<TubeKitToggle>()) if (!names.Contains(t.toggleName)) names.Add(t.toggleName);

            if (names.Count == 0 || p.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(p, new GUIContent("Toggle Name", p.tooltip));
                if (root != null && names.Count == 0)
                {
                    EditorGUILayout.HelpBox("The item has no toggle. Add one to its root.", MessageType.Error);
                    if (GUILayout.Button("Add Toggle"))
                        Ui.Later(() =>
                        {
                            if (root == null) return;
                            var t = Undo.AddComponent<TubeKitToggle>(root.gameObject);
                            t.toggleName = string.IsNullOrEmpty(s.toggleName) ? "Light" : s.toggleName;
                        });
                }
            }
            else
            {
                int index = names.IndexOf(p.stringValue);
                var options = new List<GUIContent>();
                foreach (var n in names) options.Add(new GUIContent(n));
                if (index < 0) options.Add(new GUIContent(string.IsNullOrEmpty(p.stringValue) ? "(none)" : p.stringValue + " (not on the item)"));
                int shown = index < 0 ? options.Count - 1 : index;
                EditorGUI.BeginChangeCheck();
                int chosen = EditorGUILayout.Popup(new GUIContent("Toggle Name", p.tooltip), shown, options.ToArray());
                if (EditorGUI.EndChangeCheck() && chosen < names.Count) p.stringValue = names[chosen];
                if (index < 0)
                    EditorGUILayout.HelpBox(string.IsNullOrEmpty(p.stringValue)
                        ? "Choose one of the item's toggles."
                        : "The item has no toggle named " + p.stringValue + ". Choose one of its toggles.", MessageType.Error);
            }
            serializedObject.ApplyModifiedProperties();
        }
    }
}
