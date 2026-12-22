// Lists of IDs in the inspectors: mount types, related items, and the VendO folders with their four forms.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VendoMath = TubeKit.Backend.VendoMath;

namespace TubeKit.Unity.Editor
{
    /// <summary>Reorderable lists of one inspector, made once per property.</summary>
    internal sealed class ListFields
    {
        readonly Dictionary<string, ReorderableList> lists = new Dictionary<string, ReorderableList>();

        /// <summary>A list of strings, each an ID field with the search list of its kind.</summary>
        internal void IdList(SerializedProperty property, GUIContent label, IdKind kind)
        {
            if (property == null || !property.isArray) return;
            var list = Get(property, label, (l, p) =>
            {
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    rect.y += 1f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    ContentIdField.Draw(rect, l.serializedProperty.GetArrayElementAtIndex(index), GUIContent.none, kind);
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    sp.GetArrayElementAtIndex(sp.arraySize - 1).stringValue = "";
                };
            });
            list.DoLayoutList();
        }

        /// <summary>A list of strings, each a field with a search list of the rows rows() gives when it is drawn.</summary>
        internal void RowList(SerializedProperty property, GUIContent label, Func<List<PickRow>> rows, string tip, string noneTip, string added = "")
        {
            if (property == null || !property.isArray) return;
            var now = rows != null ? rows() : null;
            current[property.propertyPath] = now;
            var list = Get(property, label, (l, p) =>
            {
                string key = p.propertyPath;
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    rect.y += 1f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    current.TryGetValue(key, out var r);
                    PickField.Draw(rect, l.serializedProperty.GetArrayElementAtIndex(index), GUIContent.none, r, null, tip, noneTip);
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    sp.GetArrayElementAtIndex(sp.arraySize - 1).stringValue = added ?? "";
                };
            });
            // the title may change with the list, such as "(template's)" while it is empty
            var title = new GUIContent(label ?? new GUIContent(property.displayName));
            list.drawHeaderCallback = r => EditorGUI.LabelField(r, title);
            list.DoLayoutList();
        }

        readonly Dictionary<string, List<PickRow>> current = new Dictionary<string, List<PickRow>>();

        /// <summary>
        /// A list of GameObject references: the nodes of a round's Live Nodes and Spent Nodes. Each line takes an object of
        /// the scene or the prefab.
        /// </summary>
        internal void ObjectList(SerializedProperty property, GUIContent label)
        {
            if (property == null || !property.isArray) return;
            var list = Get(property, label, (l, p) =>
            {
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    rect.y += 1f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    EditorGUI.PropertyField(rect, l.serializedProperty.GetArrayElementAtIndex(index), GUIContent.none);
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    sp.GetArrayElementAtIndex(sp.arraySize - 1).objectReferenceValue = null;
                };
            });
            list.DoLayoutList();
        }

        // ------------------------------------------------------------------------------------------------ definitions
        const int DefinitionLines = 4;

        /// <summary>The profile's calibers and magazine fits of the mod's own: kind and ID, name, template, and content ID.</summary>
        internal void Definitions(SerializedProperty property, GUIContent label)
        {
            if (property == null || !property.isArray) return;
            var calibers = TemplatePicks.GameDefs(DefinitionKind.Caliber);
            var fits = TemplatePicks.GameDefs(DefinitionKind.MagazineFit);
            var list = Get(property, label, (l, p) =>
            {
                float line = EditorGUIUtility.singleLineHeight, gap = EditorGUIUtility.standardVerticalSpacing;
                l.elementHeight = DefinitionLines * (line + gap) + 6f;
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    var e = l.serializedProperty.GetArrayElementAtIndex(index);
                    var kind = e.FindPropertyRelative("kind");
                    var id = e.FindPropertyRelative("id");
                    var name = e.FindPropertyRelative("displayName");
                    var template = e.FindPropertyRelative("template");
                    var cid = e.FindPropertyRelative("contentId");
                    float labelWidth = EditorGUIUtility.labelWidth;
                    int indent = EditorGUI.indentLevel;
                    EditorGUIUtility.labelWidth = 96f;
                    EditorGUI.indentLevel = 0;
                    try
                    {
                        var r = new Rect(rect.x, rect.y + 3f, rect.width, line);
                        // the kind's list with its label, as the docs name it
                        var kindLabel = new Rect(r.x, r.y, 32f, line);
                        EditorGUI.LabelField(kindLabel, new GUIContent("Kind", "Caliber or Magazine Fit."));
                        var kindRect = new Rect(kindLabel.xMax, r.y, 110f, line);
                        EditorGUI.PropertyField(kindRect, kind, GUIContent.none);
                        float w0 = EditorGUIUtility.labelWidth;
                        EditorGUIUtility.labelWidth = 22f;
                        EditorGUI.PropertyField(new Rect(kindRect.xMax + 6f, r.y, r.xMax - kindRect.xMax - 6f, line), id, new GUIContent("ID", id.tooltip));
                        EditorGUIUtility.labelWidth = w0;
                        r.y += line + gap;
                        EditorGUI.PropertyField(r, name, new GUIContent("Display Name", name.tooltip));
                        r.y += line + gap;
                        bool caliber = !kind.hasMultipleDifferentValues && kind.enumValueIndex == (int)DefinitionKind.Caliber;
                        PickField.Draw(r, template, new GUIContent("Template", template.tooltip), caliber ? calibersNow : fitsNow, null,
                                       caliber ? "Choose from the game's calibers." : "Choose from the game's magazine fits.",
                                       "No game content list. Refresh it in the TubeKit window to choose from the game's " + (caliber ? "calibers." : "magazine fits."));
                        r.y += line + gap;
                        EditorGUI.PropertyField(r, cid, new GUIContent("Content ID", cid.tooltip));
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = labelWidth;
                        EditorGUI.indentLevel = indent;
                    }
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    var e = sp.GetArrayElementAtIndex(sp.arraySize - 1);
                    e.FindPropertyRelative("kind").enumValueIndex = (int)DefinitionKind.Caliber;
                    e.FindPropertyRelative("id").stringValue = "";
                    e.FindPropertyRelative("displayName").stringValue = "";
                    e.FindPropertyRelative("template").stringValue = "";
                    e.FindPropertyRelative("contentId").stringValue = "";
                };
            });
            calibersNow = calibers;
            fitsNow = fits;
            list.DoLayoutList();
        }

        List<PickRow> calibersNow, fitsNow;

        // ------------------------------------------------------------------------------------------------ VendO folders
        static readonly string[] forms = { "game:", "item:", "own:", "path:" };
        static readonly GUIContent[] formNames =
        {
            new GUIContent("Game folder", "game: a folder of the game's VendO, such as ToolsAndToys."),
            new GUIContent("Item's folder", "item: the folder that holds a game item, such as Laser_Nstar."),
            new GUIContent("Mod folder", "own: a folder the mod's own code makes."),
            new GUIContent("Path", "path: folder names from the top, such as Tools and Toys/My Mod. Folders that are missing are made."),
        };

        internal static int FormOf(string value)
        {
            value = value ?? "";
            for (int i = 0; i < forms.Length; i++)
                if (value.StartsWith(forms[i], StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>The VendO's folders: each a form and its value, with the search list for game folders and items.</summary>
        internal void FolderList(SerializedProperty property, GUIContent label)
        {
            if (property == null || !property.isArray) return;
            var list = Get(property, label, (l, p) =>
            {
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    rect.y += 1f;
                    rect.height = EditorGUIUtility.singleLineHeight;
                    FolderElement(rect, l.serializedProperty.GetArrayElementAtIndex(index));
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    sp.GetArrayElementAtIndex(sp.arraySize - 1).stringValue = "game:ToolsAndToys";
                };
            });
            list.DoLayoutList();
        }

        static void FolderElement(Rect rect, SerializedProperty element)
        {
            var value = element.stringValue ?? "";
            int form = FormOf(value);
            var popup = new Rect(rect.x, rect.y, 96f, rect.height);
            var rest = new Rect(popup.xMax + 4f, rect.y, rect.width - popup.width - 4f, rect.height);

            EditorGUI.BeginChangeCheck();
            int chosen = EditorGUI.Popup(popup, form, formNames);
            if (EditorGUI.EndChangeCheck() && chosen != form && chosen >= 0)
            {
                string body = form >= 0 ? value.Substring(forms[form].Length) : value;
                element.stringValue = forms[chosen] + body.Trim();
                return;
            }

            if (form < 0)
            {
                // not one of the four forms: kept as typed, so nothing the author wrote is lost
                EditorGUI.BeginChangeCheck();
                var t = EditorGUI.DelayedTextField(rest, value);
                if (EditorGUI.EndChangeCheck()) element.stringValue = (t ?? "").Trim();
                return;
            }

            string prefix = forms[form];
            string inner = value.Substring(prefix.Length);
            bool pickable = form == 0 || form == 1;
            var field = pickable ? new Rect(rest.x, rest.y, rest.width - 28f, rest.height) : rest;
            EditorGUI.BeginChangeCheck();
            var text = EditorGUI.DelayedTextField(field, inner);
            if (EditorGUI.EndChangeCheck()) element.stringValue = prefix + (text ?? "").Trim();
            if (!pickable) return;

            var kind = form == 0 ? IdKind.VendoFolder : IdKind.GameItem;
            var btn = new Rect(field.xMax + 2f, rest.y, 26f, rest.height);
            if (ContentIdField.PickButton(btn, kind))
            {
                var targets = element.serializedObject.targetObjects;
                var path = element.propertyPath;
                ContentIdPicker.Show(btn, kind, inner, id => ContentIdField.Apply(targets, path, prefix + ContentIdField.ToValue(kind, id)));
            }
        }

        /// <summary>
        /// Where the Hub and the Facility list an item besides the sandbox levels, as the run time sells it (HubBackend):
        /// any item with In The Hub And Facility on. The Hub's VendO and the Facility's list it from its unlock level, and
        /// Facility VendOs carry it on a chip of the levels chosen. Empty when they do not.
        /// </summary>
        internal static string HubPlaces(bool inHub, bool byLevel, int level, int chipLevels)
        {
            if (!inHub) return "";
            if (byLevel) return level <= 1 ? ", and in the Hub and the Facility from the start" : ", and in the Hub and the Facility from level " + level;
            return chipLevels != 0 ? ", and on chips in Facility VendOs" : "";
        }

        /// <summary>
        /// One sentence that says where the VendO lists the item: the first folder that exists, in sandbox levels, and
        /// the Hub's and the Facility's places (HubPlaces) when it is sold there. A mod item without a Hub part is in the
        /// sandbox levels' VendOs only: the Hub's VendO lists unlocked items, and nothing unlocks it. A game folder or item
        /// the content list does not hold is passed over. Without a content list every game folder counts as found.
        /// byDefault: where the item is listed with no folder, such as a glove's "the game's Gloves folder" (null: Tools
        /// and Toys)
        /// </summary>
        internal static string WhereListed(IList<string> folders, string hubPlaces = "", string byDefault = null)
        {
            hubPlaces = hubPlaces ?? "";
            var gameFolders = ContentIdField.Ids(IdKind.VendoFolder);
            var gameItems = ContentIdField.Ids(IdKind.GameItem);
            var folderSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in gameFolders) folderSet.Add(VendoMath.GameFolderId(f));
            var itemSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var i in gameItems) itemSet.Add(VendoMath.GameItemId(i));

            var missing = new List<string>();
            if (folders != null)
                foreach (var raw in folders)
                {
                    var f = (raw ?? "").Trim();
                    if (f.Length == 0) continue;
                    int form = FormOf(f);
                    string v = form >= 0 ? f.Substring(forms[form].Length).Trim() : f;
                    switch (form)
                    {
                        case 0:
                        {
                            var id = VendoMath.GameFolderId(v);
                            if (folderSet.Count > 0 && (id == null || !folderSet.Contains(id))) { missing.Add(v); continue; }
                            var shown = ContentIdField.Label(IdKind.VendoFolder, id) ?? ContentIdField.Label(IdKind.VendoFolder, v) ?? v;
                            return Sentence("in the game folder " + shown, "", hubPlaces, missing);
                        }
                        case 1:
                        {
                            var id = VendoMath.GameItemId(v);
                            if (itemSet.Count > 0 && (id == null || !itemSet.Contains(id))) { missing.Add(v); continue; }
                            var shown = ContentIdField.Label(IdKind.GameItem, id) ?? ContentIdField.Label(IdKind.GameItem, v) ?? v;
                            return Sentence("in the folder of " + shown, "", hubPlaces, missing);
                        }
                        case 2:
                            return Sentence("in the mod's folder " + v, ", when the mod's code makes it", hubPlaces, missing);
                        case 3:
                            return Sentence("in " + string.Join(" > ", VendoMath.SplitPath(v).ToArray()), ", with missing folders made", hubPlaces, missing);
                        default:
                            missing.Add(f);
                            continue;
                    }
                }
            if (missing.Count > 0)
                return "None of these folders is in the game, so the VendO does not list the item.";
            return Sentence("in " + (byDefault ?? "Tools and Toys"), "", hubPlaces, missing);
        }

        static string Sentence(string where, string how, string hubPlaces, List<string> missing)
        {
            var s = "Listed " + where + " in sandbox levels" + how + hubPlaces + ".";
            if (missing.Count == 1) s += " " + missing[0] + " is not in the game.";
            else if (missing.Count > 1) s += " " + Join(missing) + " are not in the game.";
            return s;
        }

        internal static string Join(IList<string> words)
        {
            if (words.Count == 0) return "";
            if (words.Count == 1) return words[0];
            if (words.Count == 2) return words[0] + " and " + words[1];
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < words.Count; i++)
            {
                if (i > 0) sb.Append(i == words.Count - 1 ? ", and " : ", ");
                sb.Append(words[i]);
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------------------------------------------ sound replacements
        List<PickRow> soundsNow, soundItemsNow, surfacesNow;
        const string NoList = "No game content list with sounds. Refresh it in the TubeKit window to choose from the game's ";

        /// <summary>
        /// The profile's sound replacements: the game's sound with its search list, the clips, the items with a search list
        /// that adds to them, mode and loop, volume and pitch, and the rarer scopes. Each element is as tall as its clips.
        /// </summary>
        internal void SoundReplacements(SerializedProperty property, GUIContent label, TubeKitModProfile profile)
        {
            if (property == null || !property.isArray) return;
            soundsNow = SoundExport.SoundRows();
            soundItemsNow = SoundExport.ItemRows(profile);
            surfacesNow = SoundExport.SurfaceRows();
            var list = Get(property, label, (l, p) =>
            {
                float line = EditorGUIUtility.singleLineHeight, gap = EditorGUIUtility.standardVerticalSpacing;
                l.elementHeightCallback = index =>
                {
                    if (index >= l.serializedProperty.arraySize) return line + 4f;
                    var clips = l.serializedProperty.GetArrayElementAtIndex(index).FindPropertyRelative("clips");
                    return 9 * (line + gap) + (clips != null ? EditorGUI.GetPropertyHeight(clips, true) + gap : 0f) + 6f;
                };
                l.drawElementCallback = (rect, index, active, focused) =>
                {
                    if (index >= l.serializedProperty.arraySize) return;
                    var e = l.serializedProperty.GetArrayElementAtIndex(index);
                    float labelWidth = EditorGUIUtility.labelWidth;
                    int indent = EditorGUI.indentLevel;
                    EditorGUIUtility.labelWidth = 96f;
                    EditorGUI.indentLevel = 0;
                    try
                    {
                        var r = new Rect(rect.x, rect.y + 3f, rect.width, line);
                        var sound = e.FindPropertyRelative("sound");
                        PickField.Draw(r, sound, new GUIContent("Sound", sound.tooltip), soundsNow, null, "Choose from the game's sounds.", NoList + "sounds.");
                        r.y += line + gap;
                        var clips = e.FindPropertyRelative("clips");
                        float h = EditorGUI.GetPropertyHeight(clips, true);
                        EditorGUI.PropertyField(new Rect(r.x + 12f, r.y, r.width - 12f, h), clips, new GUIContent("Clips", clips.tooltip), true);
                        r.y += h + gap;
                        var items = e.FindPropertyRelative("items");
                        AddPick(r, items, new GUIContent("Items", items.tooltip), soundItemsNow, "Add one of your items or a game item.", "Add one of your items.");
                        r.y += line + gap;
                        float half = (r.width - 6f) / 2f;
                        EditorGUI.PropertyField(new Rect(r.x, r.y, half, line), e.FindPropertyRelative("mode"), new GUIContent("Mode", e.FindPropertyRelative("mode").tooltip));
                        float w0 = EditorGUIUtility.labelWidth;
                        EditorGUIUtility.labelWidth = 40f;
                        EditorGUI.PropertyField(new Rect(r.x + half + 6f, r.y, half, line), e.FindPropertyRelative("loop"), new GUIContent("Loop", e.FindPropertyRelative("loop").tooltip));
                        EditorGUIUtility.labelWidth = w0;
                        r.y += line + gap;
                        MinMax(r, e.FindPropertyRelative("volume"), "Volume");
                        r.y += line + gap;
                        MinMax(r, e.FindPropertyRelative("pitch"), "Pitch");
                        r.y += line + gap;
                        var levels = e.FindPropertyRelative("levels");
                        EditorGUI.PropertyField(r, levels, new GUIContent("Levels", levels.tooltip));
                        r.y += line + gap;
                        var surfaces = e.FindPropertyRelative("surfaces");
                        AddPick(r, surfaces, new GUIContent("Surfaces", surfaces.tooltip), surfacesNow, "Add an impact surface.", NoList.Replace(" with sounds", "") + "impact surfaces.");
                        r.y += line + gap;
                        var lineKey = e.FindPropertyRelative("line");
                        EditorGUI.PropertyField(r, lineKey, new GUIContent("Line", lineKey.tooltip));
                        r.y += line + gap;
                        var priority = e.FindPropertyRelative("priority");
                        EditorGUI.PropertyField(r, priority, new GUIContent("Priority", priority.tooltip));
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = labelWidth;
                        EditorGUI.indentLevel = indent;
                    }
                };
                l.onAddCallback = x =>
                {
                    var sp = x.serializedProperty;
                    sp.arraySize++;
                    var e = sp.GetArrayElementAtIndex(sp.arraySize - 1);
                    e.FindPropertyRelative("sound").stringValue = "";
                    e.FindPropertyRelative("clips").arraySize = 0;
                    foreach (var f in new[] { "items", "levels", "surfaces", "line" }) e.FindPropertyRelative(f).stringValue = "";
                    e.FindPropertyRelative("mode").enumValueIndex = (int)TubeKitSoundMode.Replace;
                    e.FindPropertyRelative("loop").enumValueIndex = (int)TubeKitSoundLoop.Auto;
                    e.FindPropertyRelative("volume").vector2Value = Vector2.one;
                    e.FindPropertyRelative("pitch").vector2Value = Vector2.one;
                    e.FindPropertyRelative("priority").intValue = 0;
                };
            });
            list.DoLayoutList();
        }

        /// <summary>a lowest and a highest value on one line, from a Vector2</summary>
        static void MinMax(Rect r, SerializedProperty p, string label)
        {
            if (p == null) return;
            var labelRect = new Rect(r.x, r.y, EditorGUIUtility.labelWidth, r.height);
            EditorGUI.LabelField(labelRect, new GUIContent(label, p.tooltip));
            float w = (r.width - labelRect.width - 8f) / 2f;
            var v = p.vector2Value;
            float w0 = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 52f;
            EditorGUI.BeginChangeCheck();
            float lo = EditorGUI.FloatField(new Rect(labelRect.xMax, r.y, w, r.height), "Lowest", v.x);
            float hi = EditorGUI.FloatField(new Rect(labelRect.xMax + w + 8f, r.y, w, r.height), "Highest", v.y);
            if (EditorGUI.EndChangeCheck()) p.vector2Value = new Vector2(lo, hi);
            EditorGUIUtility.labelWidth = w0;
        }

        /// <summary>a comma list as text, with a search button that adds the picked value to it</summary>
        static void AddPick(Rect position, SerializedProperty property, GUIContent label, List<PickRow> rows, string tip, string noneTip)
        {
            if (property == null) return;
            var field = new Rect(position.x, position.y, position.width - 28f, position.height);
            var btn = new Rect(field.xMax + 2f, position.y, 26f, position.height);
            EditorGUI.BeginChangeCheck();
            var text = EditorGUI.DelayedTextField(field, label, property.stringValue ?? "");
            if (EditorGUI.EndChangeCheck()) property.stringValue = string.Join(", ", SoundExport.Split(text).ToArray());
            bool any = rows != null && rows.Count > 0;
            if (ContentIdField.PickButton(btn, any, any ? tip : noneTip))
            {
                var targets = property.serializedObject.targetObjects;
                var path = property.propertyPath;
                string now = property.stringValue;
                ContentIdPicker.Show(btn, rows, null, v => ContentIdField.Apply(targets, path, SoundExport.Append(now, v)));
            }
        }

        // ------------------------------------------------------------------------------------------------ shared
        ReorderableList Get(SerializedProperty property, GUIContent label, Action<ReorderableList, SerializedProperty> setup)
        {
            string key = property.propertyPath;
            if (!lists.TryGetValue(key, out var list) || list.serializedProperty == null
                || list.serializedProperty.serializedObject != property.serializedObject)
            {
                list = new ReorderableList(property.serializedObject, property, true, true, true, true);
                var title = new GUIContent(label ?? new GUIContent(property.displayName));
                list.drawHeaderCallback = r => EditorGUI.LabelField(r, title);
                list.elementHeight = EditorGUIUtility.singleLineHeight + 4f;
                setup(list, property);
                lists[key] = list;
            }
            return list;
        }
    }
}
