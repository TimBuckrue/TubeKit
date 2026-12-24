// The inspector of TubeKit Skin: the ID, the name, the game items, and with an item's sheet (docs\ITEM_SHEET.md) the
// item's materials as rows that fill themselves, a preview of the item drawn with the skin (an overlay laid over the
// sheet's picture of the game's base map), Write UV Layout, and the skin's checks with their fix buttons. Without a sheet
// it offers Read Item. Nothing of a sheet is ever saved into the project's assets: the preview's textures live in memory.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitSkin))]
    internal sealed class TubeKitSkinEditor : UnityEditor.Editor
    {
        readonly ListFields lists = new ListFields();
        SkinPreview preview;
        int shown;
        readonly HashSet<int> open = new HashSet<int>();

        SerializedProperty P(string name) => serializedObject.FindProperty(name);

        void OnDisable()
        {
            preview?.Dispose();
            preview = null;
        }

        /// <summary>The skin's items that have a sheet in the project, in the skin's order.</summary>
        internal static List<KeyValuePair<string, ItemSheet>> Sheets(TubeKitSkin s)
        {
            var list = new List<KeyValuePair<string, ItemSheet>>();
            if (s == null || s.items == null) return list;
            foreach (var raw in s.items)
            {
                string id = (raw ?? "").Trim();
                if (id.Length == 0) continue;
                var sheet = Ui.Try(() => ItemSheets.Get(id), null);
                if (sheet != null) list.Add(new KeyValuePair<string, ItemSheet>(id, sheet));
            }
            return list;
        }

        /// <summary>The skin's items with no sheet in the project, by the IDs the sheets are named by.</summary>
        internal static List<string> Unread(TubeKitSkin s)
        {
            var list = new List<string>();
            if (s == null || s.items == null) return list;
            foreach (var raw in s.items)
            {
                string id = ItemSheets.IdOf(raw);
                if (id.Length > 0 && Ui.Try(() => ItemSheets.Read(id), null)?.Value == null && !list.Contains(id)) list.Add(id);
            }
            return list;
        }

        /// <summary>
        /// The rows the skin lacks for its items' own materials, in the sheets' order: added empty, so the Materials list
        /// fills itself after a read. Rows already there are kept as they are. Returns the names added.
        /// </summary>
        internal static List<string> Missing(TubeKitSkin s)
        {
            var have = new HashSet<string>(StringComparer.Ordinal);
            foreach (var m in s.materials ?? new List<TubeKitSkinMaterial>()) if (m != null) have.Add((m.material ?? "").Trim());
            var add = new List<string>();
            foreach (var kv in Sheets(s))
                foreach (var name in kv.Value.OwnMaterials())
                    if (!have.Contains(name) && !add.Contains(name)) add.Add(name);
            return add;
        }

        public override void OnInspectorGUI()
        {
            var s = target as TubeKitSkin;
            if (s == null) return;
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(P("id"), new GUIContent("ID", P("id").tooltip));
            EditorGUILayout.PropertyField(P("skinName"), new GUIContent("Name", P("skinName").tooltip));
            var items = P("items");
            lists.IdList(items, new GUIContent("Items", items.tooltip), IdKind.GameItem);
            if (EditorGUI.EndChangeCheck()) ExportCache.Bump();
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;

            // the item sheets: read, or the button that reads them
            EditorGUILayout.Space(6f);
            GUILayout.Label("Item Sheet", Ui.Header);
            var unread = Unread(s);
            if (unread.Count > 0)
                EditorGUILayout.HelpBox(unread.Count == 1 ? ItemSheets.ReadLine(unread[0]) : "No item sheet of " + ListFields.Join(unread) + " yet. Press Read Item.", MessageType.Info);
            using (new EditorGUILayout.HorizontalScope())
            {
                ItemRead.Button(() =>
                {
                    var ids = new List<string>();
                    foreach (var raw in s.items ?? new List<string>()) { string id = ItemSheets.IdOf(raw); if (id.Length > 0 && !ids.Contains(id)) ids.Add(id); }
                    return ids;
                });
            }
            ItemRead.Status();
            var sheets = Sheets(s);
            var add = Missing(s);
            if (add.Count > 0) Ui.Later(() => AddRows(s, add));

            Materials(s, sheets);

            if (sheets.Count > 0)
            {
                EditorGUILayout.Space(6f);
                GUILayout.Label("Preview", Ui.Header);
                if (shown >= sheets.Count) shown = 0;
                if (sheets.Count > 1)
                {
                    var names = new string[sheets.Count];
                    for (int i = 0; i < names.Length; i++) names[i] = sheets[i].Key;
                    shown = EditorGUILayout.Popup("Item", shown, names);
                }
                if (preview == null) preview = new SkinPreview();
                var rect = GUILayoutUtility.GetRect(10f, 280f, GUILayout.ExpandWidth(true));
                preview.Draw(rect, sheets[shown].Value, s);
                PartGui.Help("Drag to turn the item. Overlays are laid over the item sheet's picture of the game's texture, as the game lays them.");
                if (GUILayout.Button(new GUIContent("Write UV Layout", "A picture of where each part of " + sheets[shown].Key + " is on each of its textures, lines only, written to UserSettings\\TubeKit. Paint your Base Map over it.")))
                {
                    var paths = SkinLayout.WriteAll(sheets[shown].Value, null, out string why);
                    if (paths != null) EditorUtility.RevealInFinder(paths[0]);
                    else EditorUtility.DisplayDialog("TubeKit", why, "OK");
                }
            }

            // the checks, with their fix buttons
            var issues = Ui.Try(() => ItemExporter.Validate(s.gameObject), null);
            if (issues != null && issues.Count > 0)
            {
                EditorGUILayout.Space(4f);
                IssueView.Draw(issues, false, ExportCache.Bump);
            }
        }

        static void AddRows(TubeKitSkin s, List<string> names)
        {
            if (s == null || names == null || names.Count == 0) return;
            var still = Missing(s);
            if (still.Count == 0) return;
            ExportFix.Change("Fill the Materials", s, () =>
            {
                if (s.materials == null) s.materials = new List<TubeKitSkinMaterial>();
                foreach (var n in still) s.materials.Add(new TubeKitSkinMaterial { material = n });
            });
            ExportCache.Bump();
        }

        /// <summary>A material's note from the sheets: no base map, or not on the standard shader. Null when it takes maps.</summary>
        static string Note(string name, List<KeyValuePair<string, ItemSheet>> sheets)
        {
            foreach (var kv in sheets)
            {
                var m = kv.Value.OwnMaterials().Contains(name) ? kv.Value.Material(name) : null;
                if (m == null) return "not on " + kv.Key;
                if (!m.Standard) return "another shader, left as it is";
                if (m.Texture == null) return "no base map, tint only";
            }
            return null;
        }

        void Materials(TubeKitSkin s, List<KeyValuePair<string, ItemSheet>> sheets)
        {
            EditorGUILayout.Space(6f);
            GUILayout.Label("Materials", Ui.Header);
            var mats = P("materials");
            if (mats.arraySize == 0)
            {
                PartGui.Help(sheets.Count == 0 ? "Read the item to list its materials here." : "The item has no material a skin can change.");
            }
            var names = new List<string>();
            foreach (var kv in sheets) foreach (var n in kv.Value.OwnMaterials()) if (!names.Contains(n)) names.Add(n);
            int remove = -1;
            for (int i = 0; i < mats.arraySize; i++)
            {
                var row = mats.GetArrayElementAtIndex(i);
                var name = row.FindPropertyRelative("material");
                string n = (name.stringValue ?? "").Trim();
                var data = i < s.materials.Count ? s.materials[i] : null;
                string note = sheets.Count > 0 && n.Length > 0 ? Note(n, sheets) : null;
                string label = (n.Length == 0 ? "(no material)" : n) + (data != null && !SkinPass.Empty(data) ? "" : "   unchanged") + (note != null ? "   " + note : "");
                using (new EditorGUILayout.HorizontalScope())
                {
                    bool was = open.Contains(i);
                    bool now = EditorGUILayout.Foldout(was, label, true);
                    if (now != was) { if (now) open.Add(i); else open.Remove(i); }
                    var minus = Ui.Icon("Toolbar Minus");
                    if (GUILayout.Button(minus != null ? new GUIContent(minus, "Remove the line") : new GUIContent("Remove", "Remove the line"), EditorStyles.iconButton, GUILayout.Width(20f)))
                        remove = i;
                }
                if (!open.Contains(i)) continue;
                using (new EditorGUI.IndentLevelScope())
                {
                    EditorGUI.BeginChangeCheck();
                    if (names.Count > 0)
                    {
                        var rows = new List<PickRow>();
                        foreach (var x in names) rows.Add(new PickRow(x));
                        PickField.Layout(name, new GUIContent("Material", name.tooltip), rows, null, "Choose from the item's materials.", "The item sheet lists no material.");
                    }
                    else EditorGUILayout.PropertyField(name, new GUIContent("Material", name.tooltip));
                    var mode = row.FindPropertyRelative("mode");
                    EditorGUILayout.PropertyField(mode);
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("baseMap"));
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("normalMap"));
                    using (new EditorGUI.DisabledScope(mode.enumValueIndex != (int)SkinMode.Replace))
                        EditorGUILayout.PropertyField(row.FindPropertyRelative("packedMap"));
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("tint"), true);
                    EditorGUILayout.PropertyField(row.FindPropertyRelative("normalStrength"), true);
                    if (EditorGUI.EndChangeCheck()) ExportCache.Bump();
                    if (mode.enumValueIndex == (int)SkinMode.Overlay)
                        PartGui.Help("Overlay: paint only your own parts on a clear layer. Where it is clear, the game's texture shows.");
                }
            }
            if (remove >= 0)
            {
                mats.DeleteArrayElementAtIndex(remove);
                open.Clear();
                ExportCache.Bump();
            }
            if (GUILayout.Button(new GUIContent("Add Material", "A line for a material by its name, for an item you have not read.")))
            {
                mats.arraySize++;
                var r = mats.GetArrayElementAtIndex(mats.arraySize - 1);
                r.FindPropertyRelative("material").stringValue = "";
                r.FindPropertyRelative("baseMap").objectReferenceValue = null;
                r.FindPropertyRelative("normalMap").objectReferenceValue = null;
                r.FindPropertyRelative("packedMap").objectReferenceValue = null;
                r.FindPropertyRelative("tint").FindPropertyRelative("set").boolValue = false;
                r.FindPropertyRelative("normalStrength").FindPropertyRelative("set").boolValue = false;
                open.Add(mats.arraySize - 1);
                ExportCache.Bump();
            }
            serializedObject.ApplyModifiedProperties();
        }
    }

    /// <summary>
    /// The base map a skin's row draws with, as the game makes it: Replace is the row's Base Map, Overlay is the row's
    /// Base Map laid over the game's by its alpha in sRGB bytes with the game's alpha kept (as SkinMaps does in the game),
    /// none is the game's. Pixels only, so it is tested without a graphics device.
    /// </summary>
    internal static class SkinLook
    {
        /// <summary>The overlay of mine over game at game's size: mine's color by its alpha, the game's elsewhere, the game's alpha.</summary>
        internal static Color32[] Overlay(Color32[] game, int gw, int gh, Color32[] mine, int mw, int mh)
        {
            var o = new Color32[gw * gh];
            for (int y = 0; y < gh; y++)
                for (int x = 0; x < gw; x++)
                {
                    var g = game[y * gw + x];
                    var m = mine[Mathf.Min(mh - 1, y * mh / gh) * mw + Mathf.Min(mw - 1, x * mw / gw)];
                    int a = m.a;
                    o[y * gw + x] = new Color32((byte)((m.r * a + g.r * (255 - a) + 127) / 255), (byte)((m.g * a + g.g * (255 - a) + 127) / 255),
                                                (byte)((m.b * a + g.b * (255 - a) + 127) / 255), g.a);
                }
            return o;
        }
    }

    /// <summary>A game item of an item sheet drawn with a skin, in the inspector.</summary>
    internal sealed class SkinPreview : IDisposable
    {
        const int MaxPreview = 1024;
        PreviewRenderUtility pru;
        Vector2 turn = new Vector2(150f, -15f);
        readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        readonly Dictionary<string, Texture2D> made = new Dictionary<string, Texture2D>();

        internal void Draw(Rect rect, ItemSheet sheet, TubeKitSkin skin)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDrag && rect.Contains(e.mousePosition))
            {
                turn += new Vector2(e.delta.x, -e.delta.y) * 0.5f;
                turn.y = Mathf.Clamp(turn.y, -80f, 80f);
                e.Use();
                GUI.changed = true;
            }
            if (e.type != EventType.Repaint || sheet == null) return;
            if (pru == null)
            {
                pru = new PreviewRenderUtility();
                pru.camera.fieldOfView = 30f;
                pru.camera.nearClipPlane = 0.01f;
                pru.camera.farClipPlane = 50f;
                pru.camera.clearFlags = CameraClearFlags.SolidColor;
                pru.camera.backgroundColor = new Color(0.18f, 0.18f, 0.2f, 1f);
            }
            var draw = new List<int>();
            for (int i = 0; i < sheet.Renderers.Count; i++)
            {
                var r = sheet.Renderers[i];
                if (r.Enabled && Active(sheet, r.Object)) draw.Add(i);
            }
            if (!ItemSheets.Bounds(sheet, draw, r => ItemSheets.Place(sheet, r), out var b)) return;
            float size = Mathf.Max(0.05f, b.extents.magnitude);
            var rot = Quaternion.Euler(turn.y, turn.x, 0f);
            pru.camera.transform.position = b.center + rot * (Vector3.forward * size * 3.4f);
            pru.camera.transform.LookAt(b.center);
            pru.lights[0].intensity = 1.2f;
            pru.lights[0].transform.rotation = pru.camera.transform.rotation * Quaternion.Euler(30f, 30f, 0f);
            pru.ambientColor = new Color(0.4f, 0.4f, 0.42f);
            pru.BeginPreview(rect, GUIStyle.none);
            foreach (int i in draw)
            {
                var mesh = ItemSheets.Mesh(sheet, i, out _);
                if (mesh == null) continue;
                var r = sheet.Renderers[i];
                var m = ItemSheets.Place(sheet, r);
                for (int sub = 0; sub < mesh.subMeshCount && sub < r.Materials.Count; sub++)
                {
                    var mat = Look(sheet, r.Materials[sub], r.Own ? skin : null);
                    if (mat != null) pru.DrawMesh(mesh, m, mat, sub);
                }
            }
            pru.camera.Render();
            GUI.DrawTexture(rect, pru.EndPreview(), ScaleMode.StretchToFill, false);
        }

        static bool Active(ItemSheet sheet, int index)
        {
            for (int i = index; i >= 0; i = sheet.Objects[i].ParentIndex)
                if (!sheet.Objects[i].Active) return false;
            return true;
        }

        /// <summary>The preview material of a sheet material, with the skin's row when it changes it.</summary>
        Material Look(ItemSheet sheet, string name, TubeKitSkin skin)
        {
            var sm = name != null ? sheet.Material(name) : null;
            TubeKitSkinMaterial row = null;
            if (skin != null && sm != null && sm.Standard)
                foreach (var x in skin.materials ?? new List<TubeKitSkinMaterial>())
                    if (x != null && !SkinPass.Empty(x) && (x.material ?? "").Trim() == name) { row = x; break; }
            string key = (name ?? "(none)") + "|" + (row != null ? Key(row) : "game");
            if (mats.TryGetValue(key, out var have) && have != null) return have;
            var shader = Shader.Find(MaterialBridge.UrpLit) ?? Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var color = sm != null && sm.Color != null ? new Color(sm.Color[0], sm.Color[1], sm.Color[2], 1f) : new Color(0.6f, 0.6f, 0.6f, 1f);
            Texture baseMap = ItemSheets.Picture(sm);
            if (row != null)
            {
                if (row.tint.set) color = row.tint.value;
                if (row.baseMap != null)
                    baseMap = row.mode == SkinMode.Replace ? row.baseMap : (Texture)Composite(sm, row.baseMap) ?? baseMap;
                if (row.normalMap != null)
                {
                    mat.SetTexture("_BumpMap", row.normalMap);
                    mat.SetFloat("_BumpScale", row.normalStrength.set ? row.normalStrength.value : 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
            }
            mat.SetColor("_BaseColor", color);
            mat.SetTexture("_BaseMap", baseMap);
            mat.SetFloat("_Smoothness", 0.35f);
            mats[key] = mat;
            return mat;
        }

        static string Key(TubeKitSkinMaterial r) =>
            r.mode + "|" + (r.baseMap != null ? r.baseMap.GetInstanceID() + ":" + r.baseMap.imageContentsHash : "-") + "|" + (r.normalMap != null ? r.normalMap.GetInstanceID().ToString() : "-")
            + "|" + (r.tint.set ? r.tint.value.ToString() : "-") + "|" + (r.normalStrength.set ? r.normalStrength.value.ToString() : "-");

        /// <summary>The overlay laid over the sheet's picture, at most MaxPreview on a side, in memory. Null without the picture or the pixels.</summary>
        Texture2D Composite(ItemSheetMaterial sm, Texture2D mine)
        {
            var game = ItemSheets.Picture(sm);
            if (game == null || mine == null) return null;
            string key = sm.Name + "|" + game.GetInstanceID() + "|" + mine.GetInstanceID() + ":" + mine.imageContentsHash;
            if (made.TryGetValue(key, out var have) && have != null) return have;
            TextureConvert.Pixels px = null;
            try { if (mine.isReadable) px = new TextureConvert.Pixels { Data = mine.GetPixels32(), Width = mine.width, Height = mine.height }; }
            catch (Exception) { px = null; }
            if (px == null) px = TextureConvert.Copy(mine, true, out _);
            if (px == null) return null;
            int gw = game.width, gh = game.height;
            float k = Mathf.Min(1f, (float)MaxPreview / Mathf.Max(gw, gh));
            int w = Mathf.Max(1, Mathf.RoundToInt(gw * k)), h = Mathf.Max(1, Mathf.RoundToInt(gh * k));
            var g = game.GetPixels32();
            var small = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) small[y * w + x] = g[Mathf.Min(gh - 1, y * gh / h) * gw + Mathf.Min(gw - 1, x * gw / w)];
            var o = SkinLook.Overlay(small, w, h, px.Data, px.Width, px.Height);
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, false) { hideFlags = HideFlags.HideAndDontSave, name = sm.Name + " overlay" };
            t.SetPixels32(o);
            t.Apply(true);
            made[key] = t;
            return t;
        }

        public void Dispose()
        {
            foreach (var m in mats.Values) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            mats.Clear();
            foreach (var t in made.Values) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            made.Clear();
            pru?.Cleanup();
            pru = null;
        }
    }
}
