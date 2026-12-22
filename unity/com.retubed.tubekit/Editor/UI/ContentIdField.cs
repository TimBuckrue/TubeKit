// ID fields with a search list of the game's content IDs. The text field always takes typed text. The small button
// beside it opens the list, read from the content list TubeKit made from the author's own game.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using VendoMath = TubeKit.Backend.VendoMath;

namespace TubeKit.Unity.Editor
{
    /// <summary>What an ID field names, and the form the value is written in.</summary>
    internal enum IdKind
    {
        /// <summary>A game item, short: Laser_Nstar.</summary>
        GameItem = 0,
        /// <summary>A game item, as a full content ID: extref://footlong.base/Laser_Nstar.</summary>
        GameItemFull,
        Surface,
        /// <summary>A mount type, as a full content ID.</summary>
        Mount,
        /// <summary>A VendO folder, short: ToolsAndToys.</summary>
        VendoFolder,
    }

    /// <summary>One row of a pick list: the value the field takes, what the list shows for it, and a label beside it.</summary>
    internal sealed class PickRow
    {
        internal string Value, Shown, Label;

        internal PickRow(string value, string label = null, string shown = null)
        {
            Value = value;
            Label = label;
            Shown = shown;
        }
    }

    internal static class ContentIdField
    {
        const float ButtonWidth = 26f;

        internal static string ListKind(IdKind kind)
        {
            switch (kind)
            {
                case IdKind.Surface: return ContentList.Surfaces;
                case IdKind.Mount: return ContentList.Mounts;
                case IdKind.VendoFolder: return ContentList.VendoFolders;
                default: return ContentList.Items;
            }
        }

        internal static string KindWords(IdKind kind)
        {
            switch (kind)
            {
                case IdKind.Surface: return "surfaces";
                case IdKind.Mount: return "mount types";
                case IdKind.VendoFolder: return "VendO folders";
                default: return "game items";
            }
        }

        /// <summary>The listing's IDs of a kind. Empty when there is no listing, or it cannot be read.</summary>
        internal static IReadOnlyList<string> Ids(IdKind kind)
        {
            return Ui.Try(() => ContentList.Ids(ListKind(kind)), null) ?? Array.Empty<string>();
        }

        internal static string Label(IdKind kind, string id)
        {
            return Ui.Try(() => ContentList.Label(ListKind(kind), id), null);
        }

        /// <summary>An ID from the listing in the form the field keeps.</summary>
        internal static string ToValue(IdKind kind, string id)
        {
            if (string.IsNullOrEmpty(id)) return "";
            switch (kind)
            {
                case IdKind.GameItem:
                    return id.StartsWith("extref://" + VendoMath.GameModule + "/", StringComparison.Ordinal) ? VendoMath.Tail(id) : id;
                case IdKind.GameItemFull:
                case IdKind.Mount:
                    return id.StartsWith("extref://", StringComparison.Ordinal) ? id : VendoMath.GameItemId(id);
                case IdKind.VendoFolder:
                    return id.StartsWith(VendoMath.FolderPrefix, StringComparison.Ordinal) ? id.Substring(VendoMath.FolderPrefix.Length) : id;
                default:
                    return id;
            }
        }

        static Texture searchIcon;
        static bool searchLooked;

        /// <summary>
        /// The small button that opens the search list: Unity's search icon drawn centered over a mini button, or "..."
        /// when this Unity has no such icon. Disabled, with a tooltip that says why, when there is no listing.
        /// </summary>
        internal static bool PickButton(Rect rect, IdKind kind)
        {
            bool listed = Ids(kind).Count > 0;
            var tip = listed
                ? "Choose from the game's " + KindWords(kind) + "."
                : "No game content list. Refresh it in the TubeKit window to choose from the game's " + KindWords(kind) + ".";
            return PickButton(rect, listed, tip);
        }

        /// <summary>The same button for a list of any source: enabled when listed, with its tooltip.</summary>
        internal static bool PickButton(Rect rect, bool listed, string tip)
        {
            if (!searchLooked)
            {
                searchLooked = true;
                var c = EditorGUIUtility.IconContent("Search Icon");
                searchIcon = c != null ? c.image : null;
            }
            bool clicked;
            using (new EditorGUI.DisabledScope(!listed))
            {
                clicked = GUI.Button(rect, new GUIContent(searchIcon != null ? "" : "...", tip), EditorStyles.miniButton);
                if (searchIcon != null && Event.current.type == EventType.Repaint)
                {
                    var color = GUI.color;
                    if (!listed) GUI.color = new Color(color.r, color.g, color.b, color.a * 0.5f);
                    var icon = new Rect(rect.center.x - 7f, rect.center.y - 7f, 14f, 14f);
                    GUI.DrawTexture(icon, searchIcon, ScaleMode.ScaleToFit);
                    GUI.color = color;
                }
            }
            return clicked && listed;
        }

        /// <summary>The field for a string property, with its label, in a rect of one line.</summary>
        internal static void Draw(Rect position, SerializedProperty property, GUIContent label, IdKind kind)
        {
            if (property == null) return;
            label = EditorGUI.BeginProperty(position, label ?? GUIContent.none, property);
            try
            {
                var field = new Rect(position.x, position.y, position.width - ButtonWidth - 2f, EditorGUIUtility.singleLineHeight);
                var btn = new Rect(field.xMax + 2f, position.y, ButtonWidth, EditorGUIUtility.singleLineHeight);
                EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
                EditorGUI.BeginChangeCheck();
                var text = EditorGUI.DelayedTextField(field, label, property.stringValue ?? "");
                if (EditorGUI.EndChangeCheck()) property.stringValue = (text ?? "").Trim();
                EditorGUI.showMixedValue = false;

                if (PickButton(btn, kind))
                {
                    var targets = property.serializedObject.targetObjects;
                    var path = property.propertyPath;
                    ContentIdPicker.Show(btn, kind, property.stringValue, id => Apply(targets, path, ToValue(kind, id)));
                }
            }
            finally
            {
                EditorGUI.EndProperty();
            }
        }

        /// <summary>The same in the layout.</summary>
        internal static void Layout(SerializedProperty property, GUIContent label, IdKind kind)
        {
            var r = EditorGUILayout.GetControlRect(true, EditorGUIUtility.singleLineHeight);
            Draw(r, property, label, kind);
        }

        /// <summary>Writes a picked value into a property of these objects, with undo.</summary>
        internal static void Apply(Object[] targets, string path, string value)
        {
            if (targets == null || targets.Length == 0) return;
            foreach (var t in targets) if (t == null) return;
            var so = new SerializedObject(targets);
            var p = so.FindProperty(path);
            if (p == null || p.propertyType != SerializedPropertyType.String) return;
            p.stringValue = value ?? "";
            so.ApplyModifiedProperties();
        }
    }

    /// <summary>A searchable list of content IDs, opened under an ID field. Only the visible rows are drawn.</summary>
    internal sealed class ContentIdPicker : EditorWindow
    {
        struct Row
        {
            internal string Id, Shown, Label, Search;
        }

        const float RowHeight = 18f;
        readonly List<Row> all = new List<Row>();
        readonly List<int> shown = new List<int>();
        Action<string> pick;
        string search = "", lastSearch = null;
        int cursor;
        Vector2 scroll;
        bool focused;

        internal static void Show(Rect activator, IdKind kind, string current, Action<string> onPick)
        {
            var w = CreateInstance<ContentIdPicker>();
            w.pick = onPick;
            foreach (var id in ContentIdField.Ids(kind))
            {
                if (string.IsNullOrEmpty(id)) continue;
                var label = ContentIdField.Label(kind, id) ?? "";
                w.all.Add(new Row { Id = id, Shown = ContentIdField.ToValue(kind, id), Label = label, Search = (id + " " + label).ToLowerInvariant() });
            }
            w.Open(activator, current);
        }

        /// <summary>The list of given rows. onPick gets the row's value.</summary>
        internal static void Show(Rect activator, IList<PickRow> rows, string current, Action<string> onPick)
        {
            var w = CreateInstance<ContentIdPicker>();
            w.pick = onPick;
            if (rows != null)
                foreach (var r in rows)
                {
                    if (r == null || r.Value == null) continue;
                    string shown = string.IsNullOrEmpty(r.Shown) ? r.Value : r.Shown;
                    w.all.Add(new Row { Id = r.Value, Shown = shown, Label = r.Label ?? "", Search = (shown + " " + r.Value + " " + (r.Label ?? "")).ToLowerInvariant() });
                }
            w.Open(activator, current);
        }

        void Open(Rect activator, string current)
        {
            Filter();
            if (current != null)
                for (int i = 0; i < shown.Count; i++)
                {
                    var row = all[shown[i]];
                    if (row.Shown == current || row.Id == current) { cursor = i; scroll.y = Mathf.Max(0f, i * RowHeight - 120f); break; }
                }
            var screen = GUIUtility.GUIToScreenRect(activator);
            ShowAsDropDown(screen, new Vector2(Mathf.Max(360f, activator.width), 340f));
        }

        void Filter()
        {
            shown.Clear();
            var words = (search ?? "").ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < all.Count; i++)
            {
                bool ok = true;
                foreach (var w in words) if (all[i].Search.IndexOf(w, StringComparison.Ordinal) < 0) { ok = false; break; }
                if (ok) shown.Add(i);
            }
            cursor = Mathf.Clamp(cursor, 0, Mathf.Max(0, shown.Count - 1));
            lastSearch = search;
        }

        void Choose(int index)
        {
            if (index < 0 || index >= shown.Count) return;
            var id = all[shown[index]].Id;
            var cb = pick;
            pick = null;
            Close();
            if (cb != null) cb(id);
        }

        void OnGUI()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown)
            {
                switch (e.keyCode)
                {
                    case KeyCode.DownArrow: cursor = Mathf.Min(cursor + 1, shown.Count - 1); KeepVisible(); e.Use(); break;
                    case KeyCode.UpArrow: cursor = Mathf.Max(cursor - 1, 0); KeepVisible(); e.Use(); break;
                    case KeyCode.PageDown: cursor = Mathf.Min(cursor + 15, shown.Count - 1); KeepVisible(); e.Use(); break;
                    case KeyCode.PageUp: cursor = Mathf.Max(cursor - 15, 0); KeepVisible(); e.Use(); break;
                    case KeyCode.Return:
                    case KeyCode.KeypadEnter: e.Use(); Choose(cursor); return;
                    case KeyCode.Escape: e.Use(); Close(); return;
                }
            }

            var top = new Rect(4f, 4f, position.width - 8f, 20f);
            GUI.SetNextControlName("TubeKitIdSearch");
            search = EditorGUI.TextField(top, search, EditorStyles.toolbarSearchField);
            if (!focused)
            {
                EditorGUI.FocusTextInControl("TubeKitIdSearch");
                focused = true;
            }
            if (search != lastSearch)
            {
                Filter();
                scroll = Vector2.zero;
            }

            var listRect = new Rect(0f, 28f, position.width, position.height - 28f);
            if (shown.Count == 0)
            {
                GUI.Label(new Rect(8f, 32f, position.width - 16f, 20f), "Nothing matches.", EditorStyles.miniLabel);
                return;
            }
            var content = new Rect(0f, 0f, listRect.width - 16f, shown.Count * RowHeight);
            scroll = GUI.BeginScrollView(listRect, scroll, content);
            int first = Mathf.Max(0, Mathf.FloorToInt(scroll.y / RowHeight));
            int last = Mathf.Min(shown.Count - 1, first + Mathf.CeilToInt(listRect.height / RowHeight) + 1);
            for (int i = first; i <= last; i++)
            {
                var r = new Rect(0f, i * RowHeight, content.width, RowHeight);
                var row = all[shown[i]];
                if (e.type == EventType.Repaint)
                {
                    if (i == cursor) EditorGUI.DrawRect(r, EditorGUIUtility.isProSkin ? new Color(0.17f, 0.36f, 0.53f) : new Color(0.24f, 0.49f, 0.9f, 0.6f));
                    else if (r.Contains(e.mousePosition)) EditorGUI.DrawRect(r, new Color(0.5f, 0.5f, 0.5f, 0.15f));
                    var idRect = new Rect(r.x + 6f, r.y + 1f, r.width * 0.55f - 6f, r.height);
                    var labelRect = new Rect(idRect.xMax + 4f, r.y + 1f, r.width - idRect.width - 14f, r.height);
                    EditorStyles.label.Draw(idRect, row.Shown, false, false, false, false);
                    if (!string.IsNullOrEmpty(row.Label)) EditorStyles.miniLabel.Draw(labelRect, row.Label, false, false, false, false);
                }
                else if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition))
                {
                    cursor = i;
                    e.Use();
                    if (e.clickCount >= 1) Choose(i);
                    GUIUtility.ExitGUI();
                }
            }
            GUI.EndScrollView();
            if (e.type == EventType.MouseMove) Repaint();
        }

        void KeepVisible()
        {
            float h = position.height - 28f;
            float y = cursor * RowHeight;
            if (y < scroll.y) scroll.y = y;
            else if (y + RowHeight > scroll.y + h) scroll.y = y + RowHeight - h;
            Repaint();
        }

        void OnEnable()
        {
            wantsMouseMove = true;
        }

        void OnLostFocus()
        {
            Close();
        }
    }
}
