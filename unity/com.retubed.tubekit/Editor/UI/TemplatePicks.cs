// The pick lists of the kinds made from a template: templates of the right kind from the content listing, calibers and
// magazine fits (the template's, the profile's own, and the game's), and the objects and rails of a template's sheet.
// Every field still takes typed text.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal static class TemplatePicks
    {
        internal const string ClassNotListed = "class not in the content list";

        /// <summary>The listing's word for a sheet kind: round, magazine, or firearm.</summary>
        static string ListingKind(string kind) => kind == "round" ? ContentList.Round : kind == "magazine" ? ContentList.Magazine : kind == "melee" ? ContentList.Melee : kind == "muzzleDevice" ? ContentList.MuzzleDevice : ContentList.Firearm;

        internal static string KindWord(string kind) => kind == "firearm" ? "gun" : kind == "melee" ? "melee item" : kind == "muzzleDevice" ? "muzzle device" : kind;

        /// <summary>The game items a template of the kind may be, from the content listing. Empty without one.</summary>
        internal static List<PickRow> Templates(string kind)
        {
            var rows = new List<PickRow>();
            foreach (var id in Ui.Try(() => ContentList.ItemsOfKind(ListingKind(kind)), null) ?? Array.Empty<string>())
            {
                string why = Refused(kind, id, out string note);
                if (why != null) continue;
                string name = Ui.Try(() => ContentList.Label(ContentList.Items, id), null);
                string label = name ?? "";
                if (note != null) label = label.Length > 0 ? label + " (" + note + ")" : note;
                rows.Add(new PickRow(id, label));
            }
            return rows;
        }

        /// <summary>
        /// True when the listing says of its items of the kind whether each can be a template (a listing that has the field
        /// "template"). One without it says nothing, and the pickers fall back on the class and the sheet.
        /// </summary>
        internal static bool ListingKnowsTemplates(string kind)
        {
            foreach (var id in Ui.Try(() => ContentList.ItemsOfKind(ListingKind(kind)), null) ?? Array.Empty<string>())
                if (Ui.Try(() => ContentList.ItemField(id, "template"), null) != null) return true;
            return false;
        }

        /// <summary>True when the listing has items of the kind.</summary>
        internal static bool Listed(string kind) => (Ui.Try(() => ContentList.ItemsOfKind(ListingKind(kind)), null)?.Count ?? 0) > 0;

        /// <summary>
        /// Why a game item cannot be a template of the kind, from what the listing and the item's sheet say, or null when it
        /// can as far as they tell. note: what is not known, for the list.
        /// </summary>
        internal static string Refused(string kind, string id, out string note)
        {
            note = null;
            // a sheet read from the game says the class for certain
            var gunSheet = kind == "firearm" ? TemplateSheets.Get(id, "firearm") : null;
            if (gunSheet != null && gunSheet.Firearm != null && !string.IsNullOrEmpty(gunSheet.Firearm.Class))
                return TemplateSheets.GunRefused(gunSheet.Firearm.Class, gunSheet.Firearm.Action, gunSheet.Firearm.Kind);
            if (ListingKnowsTemplates(kind))
            {
                bool? can = Ui.Try(() => ContentList.IsTemplate(id), null);
                if (can != false) return null;
                string why = (Ui.Try(() => ContentList.ItemField(id, "templateWhy"), null) ?? "").Trim().TrimEnd('.');
                return "cannot be a template" + (why.Length > 0 ? ": " + why : "");
            }
            if (kind == "magazine")
            {
                // an internal magazine is measured by its length: TubeKit makes magazines that are their own item
                if (Ui.Try(() => ContentList.ItemField(id, "capacityLength"), null) != null) return "is a tube magazine, not a magazine of its own";
                return null;
            }
            if (kind != "firearm") return null;
            var sheet = TemplateSheets.Get(id, "firearm");
            string cls = sheet != null && sheet.Firearm != null && !string.IsNullOrEmpty(sheet.Firearm.Class)
                ? sheet.Firearm.Class
                : Ui.Try(() => ContentList.ItemField(id, "class"), null);
            if (string.IsNullOrEmpty(cls)) { note = ClassNotListed; return null; }
            return TemplateSheets.GunRefused(cls, Ui.Try(() => ContentList.ItemField(id, "action"), null), sheet?.Firearm?.Kind);
        }

        /// <summary>A game caliber or fit ID in the short form a field takes: the last part of the game's own IDs.</summary>
        internal static string Short(string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            return id.StartsWith("extref://" + VendoMath.GameModule + "/", StringComparison.Ordinal) ? VendoMath.Tail(id) : id;
        }

        /// <summary>The game's calibers or magazine fits from the listing, in the short form.</summary>
        internal static List<PickRow> GameDefs(DefinitionKind kind)
        {
            var rows = new List<PickRow>();
            string list = kind == DefinitionKind.Caliber ? ContentList.Calibers : ContentList.MagazineFits;
            foreach (var id in Ui.Try(() => ContentList.Ids(list), null) ?? Array.Empty<string>())
                rows.Add(new PickRow(Short(id), Ui.Try(() => ContentList.Label(list, id), null) ?? ""));
            return rows;
        }

        /// <summary>
        /// A caliber or fit reference: the template's, the profile's own of the kind, and, for a list entry, the game's.
        /// single: the field is empty for the template's. Else a list entry, template for the template's.
        /// </summary>
        internal static List<PickRow> Refs(DefinitionKind kind, TubeKitModProfile profile, bool single)
        {
            var rows = new List<PickRow> { new PickRow(single ? "" : "template", "The template's", single ? "(template's)" : "template") };
            if (profile != null && profile.definitions != null)
                foreach (var d in profile.definitions)
                {
                    if (d == null || d.kind != kind) continue;
                    string id = (d.id ?? "").Trim();
                    if (TemplateModel.IsId(id)) rows.Add(new PickRow("own:" + id, string.IsNullOrEmpty(d.displayName) ? "The mod's own" : d.displayName + ", the mod's own"));
                }
            if (!single) rows.AddRange(GameDefs(kind));
            return rows;
        }

        /// <summary>The template's objects, by name, each once: drawn ones first, with their roles.</summary>
        internal static List<PickRow> Objects(TemplateSheet sheet)
        {
            var rows = new List<PickRow>();
            if (sheet == null) return rows;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (bool drawn in new[] { true, false })
                foreach (var o in sheet.Objects)
                {
                    if (o.Drawn != drawn || string.IsNullOrEmpty(o.Name) || o.Path.Length == 0 || !seen.Add(o.Name)) continue;
                    var found = SheetMath.ByName(sheet, o.Name);
                    var roles = found != null ? sheet.RolesOf(found.Path) : new List<string>();
                    string label = (drawn ? "drawn" : "") + (roles.Count > 0 ? (drawn ? ", " : "") + string.Join(", ", roles.ToArray()) : "");
                    rows.Add(new PickRow(o.Name, label));
                }
            return rows;
        }

        /// <summary>The template's rails, by the name a Rail point takes.</summary>
        internal static List<PickRow> Rails(TemplateSheet sheet)
        {
            var rows = new List<PickRow>();
            if (sheet == null) return rows;
            foreach (var kv in sheet.Points)
                if (kv.Key.StartsWith(PackageReader.RailPoint, StringComparison.Ordinal))
                {
                    string name = kv.Key.Substring(PackageReader.RailPoint.Length);
                    rows.Add(new PickRow(name, IsMuzzleMount(sheet, name) ? MuzzleMountWords + ": " + (kv.Value.Path ?? "") : kv.Value.Path ?? ""));
                }
            return rows;
        }

        /// <summary>How the template's muzzle mount is named in the rail list and the Scene view.</summary>
        internal const string MuzzleMountWords = "muzzle mount, moved by a Muzzle point";

        /// <summary>
        /// True when the template's mount of this name is its muzzle mount, where muzzle devices thread on: the run time
        /// moves it with the muzzle (the sheet's muzzleMoves), so a Muzzle point places it and a Rail point should not.
        /// </summary>
        internal static bool IsMuzzleMount(TemplateSheet sheet, string railName)
        {
            if (sheet == null || sheet.Firearm == null || string.IsNullOrEmpty(railName)) return false;
            var p = sheet.Point(PackageReader.RailPoint + railName.Trim());
            if (p == null || string.IsNullOrEmpty(p.Path)) return false;
            foreach (var m in sheet.Firearm.MuzzleMoves)
                if (SheetMath.Under(p.Path, m)) return true;
            return false;
        }

        /// <summary>The profile of an item for its own:&lt;ID&gt; references: one that lists it, else the open profile.</summary>
        internal static TubeKitModProfile ProfileFor(GameObject go)
        {
            var item = Ui.ItemOf(go);
            if (item == null) return Ui.OpenProfile;
            var asset = Ui.PrefabAssetOf(item.gameObject);
            var p = Ui.ProfileOf(asset);
            if (p == null) p = Ui.Try(() => ProfileLookup.For(item.gameObject), null);
            return p != null ? p : Ui.OpenProfile;
        }
    }

    /// <summary>A text field with a search button over a list of rows.</summary>
    internal static class PickField
    {
        const float ButtonWidth = 26f;
        static GUIStyle hint;

        static GUIStyle Hint
        {
            get
            {
                if (hint == null)
                {
                    hint = new GUIStyle(EditorStyles.label) { fontStyle = FontStyle.Italic };
                    var c = hint.normal.textColor;
                    hint.normal.textColor = new Color(c.r, c.g, c.b, c.a * 0.5f);
                }
                return hint;
            }
        }

        /// <summary>
        /// The field in a rect of one line. rows is asked for when the list opens and to enable the button. empty: grayed
        /// text shown while the field is empty, such as template's. noneTip: the button's tooltip when there is nothing to
        /// choose from.
        /// </summary>
        internal static void Draw(Rect position, SerializedProperty property, GUIContent label, List<PickRow> rows, string empty, string tip, string noneTip)
        {
            if (property == null) return;
            label = EditorGUI.BeginProperty(position, label ?? GUIContent.none, property);
            try
            {
                position.height = EditorGUIUtility.singleLineHeight;
                var field = new Rect(position.x, position.y, position.width - ButtonWidth - 2f, position.height);
                var btn = new Rect(field.xMax + 2f, position.y, ButtonWidth, position.height);
                EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                var text = EditorGUI.DelayedTextField(field, label, property.stringValue ?? "");
                if (EditorGUI.EndChangeCheck()) property.stringValue = (text ?? "").Trim();
                EditorGUI.showMixedValue = false;
                if (!string.IsNullOrEmpty(empty) && string.IsNullOrEmpty(property.stringValue) && !property.hasMultipleDifferentValues
                    && Event.current.type == EventType.Repaint)
                {
                    float labelWidth = label == GUIContent.none || string.IsNullOrEmpty(label.text) ? 0f : EditorGUIUtility.labelWidth;
                    var inner = new Rect(field.x + labelWidth + 3f, field.y, Mathf.Max(0f, field.width - labelWidth - 3f), field.height);
                    if (GUIUtility.keyboardControl == 0 || !inner.Contains(Event.current.mousePosition)) Hint.Draw(inner, empty, false, false, false, false);
                }
                bool any = rows != null && rows.Count > 0;
                if (ContentIdField.PickButton(btn, any, any ? tip : noneTip))
                {
                    var targets = property.serializedObject.targetObjects;
                    var path = property.propertyPath;
                    ContentIdPicker.Show(btn, rows, property.stringValue, v => ContentIdField.Apply(targets, path, v));
                }
            }
            finally
            {
                EditorGUI.showMixedValue = false;
                EditorGUI.EndProperty();
            }
        }

        internal static void Layout(SerializedProperty property, GUIContent label, List<PickRow> rows, string empty, string tip, string noneTip)
        {
            var r = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            Draw(r, property, label, rows, empty, tip, noneTip);
        }
    }
}
