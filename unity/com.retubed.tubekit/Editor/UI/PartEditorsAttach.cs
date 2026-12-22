// Format 6: the inspectors of a prop's or an attachment's working parts (TubeKit Laser, Reflex Sight, Scope, and Mount),
// in the style of PartEditors.cs, with the two optional values they add (a color and a lowest and highest pair).
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class AttachPartGui
    {
        /// <summary>A message when the part's item is a round, a magazine, a gun, or a glove, which leave the part out.</summary>
        internal static TubeKitItem RootOrMessage(Component part)
        {
            var root = PartGui.RootOrMessage(part);
            if (root != null && TemplateGhost.KindOf(root) != null)
                EditorGUILayout.HelpBox("A round, a magazine, a gun, or a glove leaves this out. Lasers, sights, scopes, and mounts are for props and attachments.", MessageType.Warning);
            else if (root != null && root.gameObject == part.gameObject)
                EditorGUILayout.HelpBox("This goes on a child node of the item, not on its root. Move it to a child.", MessageType.Error);
            return root;
        }

        /// <summary>A reticle picture with its size under it while one is set.</summary>
        internal static void Reticle(SerializedObject so, string sizeTip)
        {
            var reticle = so.FindProperty("reticle");
            EditorGUILayout.PropertyField(reticle, new GUIContent("Reticle", reticle.tooltip));
            if (reticle.hasMultipleDifferentValues || reticle.objectReferenceValue != null)
                using (new EditorGUI.IndentLevelScope())
                {
                    var size = so.FindProperty("reticleSize");
                    EditorGUILayout.PropertyField(size, new GUIContent("Reticle Size", sizeTip));
                    if (!size.hasMultipleDifferentValues && !(size.floatValue > 0f))
                        EditorGUILayout.HelpBox("Set Reticle Size above 0 degrees.", MessageType.Error);
                }
        }

        /// <summary>
        /// An optional number of a part: a switch, then the number, or "game item's" while it is off. A part copies a game
        /// item, which supplies the value, so the line does not say "template's".
        /// </summary>
        internal static void OptionalNumber(SerializedProperty property, string label)
        {
            if (property == null) return;
            var set = property.FindPropertyRelative("set");
            var value = property.FindPropertyRelative("value");
            var position = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            var content = EditorGUI.BeginProperty(position, new GUIContent(label, property.tooltip), property);
            int indent = EditorGUI.indentLevel;
            try
            {
                var rest = EditorGUI.PrefixLabel(position, content);
                EditorGUI.indentLevel = 0;
                var toggle = new Rect(rest.x, rest.y, 18f, rest.height);
                var field = new Rect(rest.x + 18f, rest.y, Mathf.Max(0f, rest.width - 18f), rest.height);
                EditorGUI.showMixedValue = set.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUI.Toggle(toggle, new GUIContent("", "On: the item's value. Off: the game item's."), set.boolValue);
                if (EditorGUI.EndChangeCheck()) set.boolValue = on;
                EditorGUI.showMixedValue = false;
                if (set.boolValue || set.hasMultipleDifferentValues)
                {
                    EditorGUI.showMixedValue = value.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    float f = EditorGUI.DelayedFloatField(field, value.floatValue);
                    if (EditorGUI.EndChangeCheck()) value.floatValue = f;
                }
                else EditorGUI.LabelField(field, "game item's", EditorStyles.miniLabel);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
            }
        }

        /// <summary>A sight's lens: a message when its node draws nothing.</summary>
        internal static void LensMessage(Component c)
        {
            var mr = c.GetComponent<MeshRenderer>();
            var mf = c.GetComponent<MeshFilter>();
            if (mr == null || mf == null || mf.sharedMesh == null)
                EditorGUILayout.HelpBox("This node draws the lens. Give it a Mesh Filter and a Mesh Renderer, such as a Quad.", MessageType.Error);
        }
    }

    [CustomEditor(typeof(TubeKitLaser))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitLaserEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            PartGui.Help("The beam leaves this node's origin along its z axis.");
            var copyFrom = so.FindProperty("copyFrom");
            ContentIdField.Layout(copyFrom, new GUIContent("Copy From", copyFrom.tooltip), IdKind.GameItem);
            var color = so.FindProperty("color");
            EditorGUILayout.PropertyField(color, new GUIContent("Color", color.tooltip));
            AttachPartGui.OptionalNumber(so.FindProperty("range"), "Range");
            var on = so.FindProperty("startsOn");
            EditorGUILayout.PropertyField(on, new GUIContent("Starts On", on.tooltip));
            so.ApplyModifiedProperties();

            if (targets.Length != 1) return;
            var l = (TubeKitLaser)target;
            var root = AttachPartGui.RootOrMessage(l);
            if (root == null || TemplateGhost.KindOf(root) != null) return;
            if (!root.grabbable || root.GetComponentInChildren<TubeKitGrabPoint>(true) == null)
            {
                EditorGUILayout.HelpBox("The game's laser switch reads the hand on a grab point, and the item has none, so the laser is left out. Add a grab point.", MessageType.Warning);
                if (GUILayout.Button("Add Grab Point"))
                    Ui.Later(() => Parts.Change(root, "Add Grab Point", it =>
                    {
                        it.grabbable = true;
                        return Parts.AddGrabPoint(it, Parts.LocalBounds(it.gameObject).center, Parts.RailDonor, Parts.RailDonorPoint);
                    }));
            }
        }
    }

    [CustomEditor(typeof(TubeKitReflexSight))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitReflexSightEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            PartGui.Help("Put it on the lens. Its z axis points from the eye to the target.");
            var copyFrom = so.FindProperty("copyFrom");
            ContentIdField.Layout(copyFrom, new GUIContent("Copy From", copyFrom.tooltip), IdKind.GameItem);
            var holo = so.FindProperty("holographic");
            EditorGUILayout.PropertyField(holo, new GUIContent("Holographic", holo.tooltip));
            AttachPartGui.OptionalNumber(so.FindProperty("distance"), "Distance");
            AttachPartGui.Reticle(so, "How wide the whole reticle picture is seen, in degrees, above 0.");
            var colors = so.FindProperty("colors");
            EditorGUILayout.PropertyField(colors, new GUIContent("Colors", colors.tooltip), true);
            var brightness = so.FindProperty("brightness");
            EditorGUILayout.PropertyField(brightness, new GUIContent("Brightness", brightness.tooltip), true);
            so.ApplyModifiedProperties();

            if (targets.Length != 1) return;
            var r = (TubeKitReflexSight)target;
            if (AttachPartGui.RootOrMessage(r) == null) return;
            AttachPartGui.LensMessage(r);
        }
    }

    [CustomEditor(typeof(TubeKitScope))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitScopeEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            PartGui.Help("Put it on the eyepiece lens. Its z axis points from the eye to the target.");
            var copyFrom = so.FindProperty("copyFrom");
            ContentIdField.Layout(copyFrom, new GUIContent("Copy From", copyFrom.tooltip), IdKind.GameItem);
            var objective = so.FindProperty("objective");
            EditorGUILayout.PropertyField(objective, new GUIContent("Objective", objective.tooltip));
            var zoom = so.FindProperty("zoom");
            EditorGUILayout.PropertyField(zoom, new GUIContent("Zoom", zoom.tooltip));
            AttachPartGui.OptionalNumber(so.FindProperty("fieldOfView"), "Field Of View");
            var ring = so.FindProperty("ring");
            EditorGUILayout.PropertyField(ring, new GUIContent("Ring", ring.tooltip));
            AttachPartGui.OptionalNumber(so.FindProperty("ringTurn"), "Ring Turn");
            AttachPartGui.Reticle(so, "How wide the whole reticle picture is seen at the lowest zoom, in degrees, above 0.");
            so.ApplyModifiedProperties();

            if (targets.Length != 1) return;
            var s = (TubeKitScope)target;
            var root = AttachPartGui.RootOrMessage(s);
            if (root == null) return;
            AttachPartGui.LensMessage(s);
            if (s.objective != null && (s.objective == s.gameObject || !s.objective.transform.IsChildOf(root.transform) || s.objective == root.gameObject))
                EditorGUILayout.HelpBox("Objective must be another node of this item.", MessageType.Error);
            if (s.ring != null && (s.ring == s.gameObject || !s.ring.transform.IsChildOf(root.transform) || s.ring == root.gameObject))
                EditorGUILayout.HelpBox("Ring must be another node of this item.", MessageType.Error);
            if (s.zoom.set && s.zoom.lowest > s.zoom.highest)
                EditorGUILayout.HelpBox("The lowest zoom is above the highest. Swap them.", MessageType.Error);
        }
    }

    [CustomEditor(typeof(TubeKitMount))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMountEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var so = serializedObject;
            PartGui.Help("The rail runs along z through this node's origin. Attachments sit on its y side.");
            var type = so.FindProperty("mountType");
            var profile = TemplatePicks.ProfileFor(((Component)target).gameObject);
            PickField.Layout(type, new GUIContent("Mount Type", type.tooltip), MountPicks.Rows(profile), "Picatinny rail", MountPicks.Tip, MountPicks.NoneTip);
            var length = so.FindProperty("length");
            EditorGUILayout.PropertyField(length, new GUIContent("Length", length.tooltip));
            so.ApplyModifiedProperties();

            if (targets.Length != 1) return;
            var m = (TubeKitMount)target;
            if (AttachPartGui.RootOrMessage(m) == null) return;
            string t = (m.mountType ?? "").Trim();
            string own = null;
            if (t.Length > 0 && !MountTypeRefs.IsRef(t, out own))
                EditorGUILayout.HelpBox("Mount Type must be a full content ID, such as " + Parts.Picatinny + ", or own:<ID>, or empty for the Picatinny rail.", MessageType.Error);
            else if (t.Length > 0 && own != null && profile != null && (profile.mountTypes == null || !profile.mountTypes.Exists(x => x != null && (x.id ?? "").Trim() == own)))
            {
                EditorGUILayout.HelpBox("The profile has no mount type with the ID " + own + ". Add it to the profile's Mount Types.", MessageType.Error);
                if (GUILayout.Button("Declare Mount Type"))
                    Ui.Later(() => MountTypeRefs.Declare(profile, own));
            }
        }
    }

    /// <summary>An optional color: a switch, then the color, HDR as the field asks.</summary>
    [CustomPropertyDrawer(typeof(OptionalColor))]
    internal sealed class OptionalColorDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var set = property.FindPropertyRelative("set");
            var value = property.FindPropertyRelative("value");
            label = EditorGUI.BeginProperty(position, label, property);
            int indent = EditorGUI.indentLevel;
            try
            {
                var rest = EditorGUI.PrefixLabel(position, label);
                EditorGUI.indentLevel = 0;
                var toggle = new Rect(rest.x, rest.y, 18f, rest.height);
                var field = new Rect(rest.x + 18f, rest.y, Mathf.Max(0f, rest.width - 18f), rest.height);
                EditorGUI.showMixedValue = set.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUI.Toggle(toggle, new GUIContent("", "On: the item's color. Off: the game item's."), set.boolValue);
                if (EditorGUI.EndChangeCheck()) set.boolValue = on;
                EditorGUI.showMixedValue = false;
                if (set.boolValue || set.hasMultipleDifferentValues)
                {
                    EditorGUI.showMixedValue = value.hasMultipleDifferentValues;
                    EditorGUI.BeginChangeCheck();
                    var c = EditorGUI.ColorField(field, GUIContent.none, value.colorValue, true, true, true);
                    if (EditorGUI.EndChangeCheck()) value.colorValue = c;
                }
                else EditorGUI.LabelField(field, "game item's", EditorStyles.miniLabel);
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
            }
        }
    }

    /// <summary>An optional lowest and highest pair: a switch, then the two numbers.</summary>
    [CustomPropertyDrawer(typeof(OptionalRange))]
    internal sealed class OptionalRangeDrawer : PropertyDrawer
    {
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label) => EditorGUIUtility.singleLineHeight;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var set = property.FindPropertyRelative("set");
            var lo = property.FindPropertyRelative("lowest");
            var hi = property.FindPropertyRelative("highest");
            label = EditorGUI.BeginProperty(position, label, property);
            int indent = EditorGUI.indentLevel;
            float w0 = EditorGUIUtility.labelWidth;
            try
            {
                var rest = EditorGUI.PrefixLabel(position, label);
                EditorGUI.indentLevel = 0;
                var toggle = new Rect(rest.x, rest.y, 18f, rest.height);
                var field = new Rect(rest.x + 18f, rest.y, Mathf.Max(0f, rest.width - 18f), rest.height);
                EditorGUI.showMixedValue = set.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                bool on = EditorGUI.Toggle(toggle, new GUIContent("", "On: the item's values. Off: the game item's."), set.boolValue);
                if (EditorGUI.EndChangeCheck()) set.boolValue = on;
                EditorGUI.showMixedValue = false;
                if (set.boolValue || set.hasMultipleDifferentValues)
                {
                    float w = (field.width - 6f) / 2f;
                    EditorGUIUtility.labelWidth = 52f;
                    EditorGUI.PropertyField(new Rect(field.x, field.y, w, field.height), lo, new GUIContent("Lowest"));
                    EditorGUI.PropertyField(new Rect(field.x + w + 6f, field.y, w, field.height), hi, new GUIContent("Highest"));
                }
                else EditorGUI.LabelField(field, "game item's", EditorStyles.miniLabel);
            }
            finally
            {
                EditorGUIUtility.labelWidth = w0;
                EditorGUI.indentLevel = indent;
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
            }
        }
    }

    /// <summary>The profile's Mount Types: ID, name, template with the game's mount types, and content ID.</summary>
    internal sealed class MountTypeList
    {
        UnityEditorInternal.ReorderableList list;
        const int Lines = 4;

        internal void Draw(SerializedProperty property, GUIContent label)
        {
            if (property == null || !property.isArray) return;
            if (list == null || list.serializedProperty == null || list.serializedProperty.serializedObject != property.serializedObject)
            {
                list = new UnityEditorInternal.ReorderableList(property.serializedObject, property, true, true, true, true);
                var title = new GUIContent(label ?? new GUIContent(property.displayName));
                list.drawHeaderCallback = r => EditorGUI.LabelField(r, title);
                float line = EditorGUIUtility.singleLineHeight, gap = EditorGUIUtility.standardVerticalSpacing;
                list.elementHeight = Lines * (line + gap) + 6f;
                list.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= list.serializedProperty.arraySize) return;
                    var e = list.serializedProperty.GetArrayElementAtIndex(index);
                    float labelWidth = EditorGUIUtility.labelWidth;
                    int indent = EditorGUI.indentLevel;
                    EditorGUIUtility.labelWidth = 96f;
                    EditorGUI.indentLevel = 0;
                    try
                    {
                        var r = new Rect(rect.x, rect.y + 3f, rect.width, line);
                        var id = e.FindPropertyRelative("id");
                        EditorGUI.PropertyField(r, id, new GUIContent("ID", id.tooltip));
                        r.y += line + gap;
                        var name = e.FindPropertyRelative("displayName");
                        EditorGUI.PropertyField(r, name, new GUIContent("Name", name.tooltip));
                        r.y += line + gap;
                        var template = e.FindPropertyRelative("template");
                        ContentIdField.Draw(r, template, new GUIContent("Template", template.tooltip), IdKind.Mount);
                        r.y += line + gap;
                        var cid = e.FindPropertyRelative("contentId");
                        EditorGUI.PropertyField(r, cid, new GUIContent("Content ID", cid.tooltip));
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = labelWidth;
                        EditorGUI.indentLevel = indent;
                    }
                };
                list.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    var e = sp.GetArrayElementAtIndex(sp.arraySize - 1);
                    e.FindPropertyRelative("id").stringValue = "";
                    e.FindPropertyRelative("displayName").stringValue = "";
                    e.FindPropertyRelative("template").stringValue = MountTypePass.DefaultTemplate;
                    e.FindPropertyRelative("contentId").stringValue = "";
                };
            }
            list.DoLayoutList();
        }
    }

    /// <summary>Format 6: adding a laser or a mount to an item, as Parts adds the other parts.</summary>
    internal static class AttachParts
    {
        /// <summary>A new child with a TubeKit Laser at the front of what the item draws, its z along the item's.</summary>
        internal static GameObject AddLaser(TubeKitItem item)
        {
            var b = Parts.LocalBounds(item.gameObject);
            var go = Parts.Child(item, "Laser", new Vector3(b.center.x, b.center.y, b.max.z));
            Parts.Add<TubeKitLaser>(go);
            return go;
        }

        /// <summary>A new child with a TubeKit Mount on top of what the item draws: a 10 cm Picatinny rail along the item's z.</summary>
        internal static GameObject AddMount(TubeKitItem item)
        {
            var b = Parts.LocalBounds(item.gameObject);
            var go = Parts.Child(item, "Mount", new Vector3(b.center.x, b.max.y, b.center.z));
            Parts.Add<TubeKitMount>(go);
            return go;
        }
    }
}
