// Format 8 in the inspector: TubeKit Firearm's Muzzle Mounts as one checkbox for each of the game's muzzle mount types,
// by its shown name, the template's own marked and checked while nothing is chosen, with Takes No Muzzle Device and
// Muzzle Thread Length; and TubeKit Mount Cover's inspector. The types come from the game's content list, the template's
// own from its sheet (or the list).
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class MuzzleMountsGui
    {
        /// <summary>The template's muzzle mount types, from its sheet, else the content list. Null when neither says.</summary>
        internal static IReadOnlyList<string> TemplateTypes(TubeKitFirearm gun, TemplateSheet sheet)
        {
            if (sheet != null && sheet.Firearm != null && sheet.Firearm.MuzzleMounts != null) return sheet.Firearm.MuzzleMounts;
            string t = gun != null ? TemplateSheets.IdOf(gun.template ?? "") : "";
            return t.Length > 0 ? Ui.Try(() => ContentList.GunMuzzleMounts(t), null) : null;
        }

        /// <summary>A mount type's shown name, else the last part of its ID.</summary>
        internal static string Shown(string id)
        {
            string label = Ui.Try(() => ContentList.Label(ContentList.Mounts, id), null);
            return !string.IsNullOrEmpty(label) ? label : id.Substring(id.LastIndexOf('/') + 1);
        }

        /// <summary>The shown names of a list of types, joined with commas and a final and.</summary>
        internal static string Names(IReadOnlyList<string> ids)
        {
            var names = new List<string>();
            foreach (var id in ids) names.Add(Shown(id));
            return ExportText.List(names);
        }

        /// <summary>The Muzzle Mounts section of TubeKit Firearm.</summary>
        internal static void Draw(SerializedObject so, TubeKitFirearm gun, TemplateSheet sheet, bool single)
        {
            EditorGUILayout.Space(4f);
            GUILayout.Label(new GUIContent("Muzzle Mounts", "The muzzle devices the gun takes, by the mount types of its muzzle."), Ui.Header);
            var none = so.FindProperty("noMuzzleDevice");
            var list = so.FindProperty("muzzleMounts");
            EditorGUILayout.PropertyField(none, new GUIContent("Takes No Muzzle Device", none.tooltip));
            if (!single || list.hasMultipleDifferentValues)
            {
                EditorGUILayout.PropertyField(list, new GUIContent("Muzzle Mounts", list.tooltip), true);
            }
            else if (!none.boolValue)
            {
                var types = new List<string>(Ui.Try(() => ContentList.MuzzleMountTypes(), null) ?? new string[0]);
                var tpl = TemplateTypes(gun, sheet);
                var chosen = new List<string>();
                for (int i = 0; i < list.arraySize; i++) chosen.Add(list.GetArrayElementAtIndex(i).stringValue);
                foreach (var id in chosen) if (id.Length > 0 && !types.Contains(id)) types.Add(id);
                if (tpl != null) foreach (var id in tpl) if (!types.Contains(id)) types.Add(id);
                if (types.Count == 0)
                {
                    PartGui.Help("No game content list, or one older than TubeKit 1.2.0. Press Refresh in the TubeKit window to choose muzzle mounts. A full content ID typed here still works.");
                    EditorGUILayout.PropertyField(list, new GUIContent("Muzzle Mounts", list.tooltip), true);
                }
                else
                {
                    bool own = chosen.Count > 0;
                    foreach (var id in types)
                    {
                        bool isTpl = tpl != null && Contains(tpl, id);
                        bool on = own ? chosen.Contains(id) : isTpl;
                        string label = Shown(id) + (isTpl ? " (template's)" : "");
                        bool now = EditorGUILayout.ToggleLeft(new GUIContent(label, id), on);
                        if (now == on) continue;
                        // the first change starts from the template's, so the rest of them stay checked
                        var next = own ? new List<string>(chosen) : new List<string>(tpl ?? new string[0]);
                        if (now) { if (!next.Contains(id)) next.Add(id); }
                        else next.Remove(id);
                        if (next.Count == 0) { none.boolValue = true; next.Clear(); }
                        list.arraySize = next.Count;
                        for (int i = 0; i < next.Count; i++) list.GetArrayElementAtIndex(i).stringValue = next[i];
                        break;
                    }
                    if (!own)
                        PartGui.Help(tpl == null ? "Nothing checked: the template's. No sheet of the template says which, so Make Sheets reads them."
                                     : tpl.Count == 0 ? "Nothing checked: the template's, which has no muzzle mount, so the gun takes no muzzle device."
                                     : "template's: " + Names(tpl));
                    else if (GUILayout.Button(new GUIContent("Template's", "Clear the list: the gun takes the template's muzzle devices."), EditorStyles.miniButton, GUILayout.Width(90f)))
                        list.arraySize = 0;
                }
            }
            else PartGui.Help("No muzzle device goes on. A template's muzzle mount keeps no type.");
            var len = so.FindProperty("muzzleThreadLength");
            OptionalDrawer.Layout(len, new GUIContent("Muzzle Thread Length", len.tooltip), null);
        }

        static bool Contains(IReadOnlyList<string> list, string id)
        {
            foreach (var x in list) if (x == id) return true;
            return false;
        }
    }

    [CustomEditor(typeof(TubeKitMountCover))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitMountCoverEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var mount = serializedObject.FindProperty("mount");
            var rail = serializedObject.FindProperty("railName");
            var mc = (TubeKitMountCover)target;
            bool single = targets.Length == 1;
            var root = single ? Ui.ItemOf(mc.gameObject) : null;
            var gun = root != null ? root.GetComponent<TubeKitFirearm>() : null;
            var sheet = gun != null ? TemplateSheets.Get(gun.template, "firearm") : null;

            EditorGUILayout.PropertyField(mount, new GUIContent("Mount", mount.tooltip));
            if (mount.hasMultipleDifferentValues || mount.intValue == (int)CoverMount.Rail)
                using (new EditorGUI.IndentLevelScope())
                {
                    var rows = TemplatePicks.Rails(sheet);
                    if (gun != null)
                        foreach (var p in gun.GetComponentsInChildren<TubeKitPoint>(true))
                            if (p.role == PointRole.Rail && p.ownRail)
                            {
                                string n = (p.railName ?? "").Trim();
                                if (n.Length == 0) n = p.gameObject.name;
                                rows.Add(new PickRow(n, "a rail of the gun's own"));
                            }
                    PickField.Layout(rail, new GUIContent("Rail Name", rail.tooltip), rows, null, "Choose one of the template's rails or a rail of the gun's own.",
                                     gun != null ? "No sheet of the template and no rail of the gun's own. Make Sheets on the gun reads its rails." : "Rails are a gun's.");
                }
            var wm = serializedObject.FindProperty("whileMounted");
            EditorGUILayout.PropertyField(wm, new GUIContent("While Mounted", wm.tooltip));
            serializedObject.ApplyModifiedProperties();
            if (!single) return;

            if (root == null) { PartGui.RootOrMessage(mc); return; }
            if (root.gameObject == mc.gameObject)
            {
                EditorGUILayout.HelpBox("TubeKit Mount Cover works on a child of the gun, not on its root. Move it to the part it hides or shows.", MessageType.Error);
                return;
            }
            if (gun == null)
            {
                EditorGUILayout.HelpBox("A mount cover is only for a gun. Add a TubeKit Firearm to the item's root.", MessageType.Warning);
                return;
            }
            string what = mc.mount == CoverMount.Muzzle ? "the muzzle mount" : "the rail " + (mc.railName ?? "").Trim();
            PartGui.Help((mc.whileMounted == WhileMounted.Hide ? "Hidden" : "Drawn only") + " while something is on " + what + ", with everything under it. Its colliders stay.");
        }
    }
}
