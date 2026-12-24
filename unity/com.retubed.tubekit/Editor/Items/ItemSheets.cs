// The item sheets of the project (docs\ITEM_SHEET.md): UserSettings\TubeKit\items, where `tubekit.py items` writes in a
// Unity project (and `templates` and `hands` with --item-sheets), or another folder for this session. Each file is read
// again when it changes. The meshes and pictures made from a sheet live in memory only, hidden and never saved: nothing
// of a sheet is ever written into Assets or into a mod.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class ItemSheets
    {
        const string OverrideKey = "TubeKit.ItemFolder";

        sealed class Entry<T>
        {
            internal DateTime Stamp;
            internal double LookedAt;
            internal T Value;
        }

        static readonly Dictionary<string, Entry<HandSheetResult<ItemSheet>>> sheets = new Dictionary<string, Entry<HandSheetResult<ItemSheet>>>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, string> meshErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        static readonly Dictionary<string, Texture2D> pictures = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        static ItemSheets()
        {
            AssemblyReloadEvents.beforeAssemblyReload -= Free;
            AssemblyReloadEvents.beforeAssemblyReload += Free;
        }

        /// <summary>UserSettings\TubeKit\items in the project.</summary>
        internal static string DefaultFolder => Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "items");

        /// <summary>Another folder for this session, for tests and screenshots. Empty: the project's own.</summary>
        internal static string FolderOverride
        {
            get { return SessionState.GetString(OverrideKey, ""); }
            set
            {
                SessionState.SetString(OverrideKey, value ?? "");
                Changed();
            }
        }

        internal static string Folder
        {
            get
            {
                string o = FolderOverride;
                return string.IsNullOrEmpty(o) ? DefaultFolder : o;
            }
        }

        /// <summary>Called when every sheet read is forgotten, so what was made from them goes too.</summary>
        internal static event Action Cleared;

        /// <summary>Forgets every sheet read, and frees the meshes and pictures made from them.</summary>
        internal static void Changed()
        {
            sheets.Clear();
            Free();
            ExportCache.Bump();
            Cleared?.Invoke();
        }

        static void Free()
        {
            foreach (var m in meshes.Values) if (m != null) UnityEngine.Object.DestroyImmediate(m);
            meshes.Clear();
            meshErrors.Clear();
            foreach (var t in pictures.Values) if (t != null) UnityEngine.Object.DestroyImmediate(t);
            pictures.Clear();
        }

        /// <summary>An item field's value as the ID a sheet is named by: trimmed, the last part of a full content ID.</summary>
        internal static string IdOf(string item) => TemplateSheets.IdOf(item);

        static DateTime StampOf(string file)
        {
            try { return File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; }
            catch (Exception) { return DateTime.MinValue; }
        }

        /// <summary>What the item's sheet reads as, or null when there is no sheet file. Read again when the file changed.</summary>
        internal static HandSheetResult<ItemSheet> Read(string item)
        {
            string id = IdOf(item);
            if (id.Length == 0) return null;
            string file = Path.Combine(Folder, id + ItemSheet.Suffix);
            double now = EditorApplication.timeSinceStartup;
            if (sheets.TryGetValue(file, out var e) && now - e.LookedAt < 1.0) return e.Value;
            var stamp = StampOf(file);
            if (e != null && e.Stamp == stamp)
            {
                e.LookedAt = now;
                return e.Value;
            }
            if (e != null)
            {
                // the sheet changed: what was made from it is stale
                Free();
                ExportCache.Bump();
            }
            e = new Entry<HandSheetResult<ItemSheet>> { Stamp = stamp, LookedAt = now, Value = stamp == DateTime.MinValue ? null : ItemSheetReader.ReadFile(file) };
            sheets[file] = e;
            return e.Value;
        }

        /// <summary>The item's sheet when it reads, else null.</summary>
        internal static ItemSheet Get(string item)
        {
            var r = Read(item);
            return r != null ? r.Value : null;
        }

        /// <summary>The IDs of the items the folder has a sheet of, sorted.</summary>
        internal static List<string> Ids()
        {
            var ids = new List<string>();
            try
            {
                if (Directory.Exists(Folder))
                    foreach (var f in Directory.GetFiles(Folder, "*" + ItemSheet.Suffix))
                    {
                        string n = Path.GetFileName(f);
                        ids.Add(n.Substring(0, n.Length - ItemSheet.Suffix.Length));
                    }
            }
            catch (Exception) { }
            ids.Sort(StringComparer.OrdinalIgnoreCase);
            return ids;
        }

        /// <summary>The line that says how to read an item into its sheet.</summary>
        internal static string ReadLine(string id) =>
            "No item sheet of " + id + " yet. Press Read Item, or run: python tubekit.py items --ids " + id;

        /// <summary>
        /// A renderer's mesh as a Unity mesh in memory (hidden, never saved), checked against the sheet. Null with why when
        /// its file is missing, does not read, or does not match.
        /// </summary>
        internal static Mesh Mesh(ItemSheet sheet, int index, out string why)
        {
            why = null;
            if (sheet == null || index < 0 || index >= sheet.Renderers.Count) { why = "no such renderer"; return null; }
            var r = sheet.Renderers[index];
            string file = Path.Combine(Folder, r.File);
            string key = file + "|" + StampOf(file).Ticks;
            if (meshes.TryGetValue(key, out var have) && have != null) return have;
            if (meshErrors.TryGetValue(key, out why)) return null;
            var read = HandSheetReader.ReadMeshFile(file);
            if (read.Value == null) why = r.File + ": " + read.Error;
            else why = ItemSheetReader.CheckRenderer(sheet, index, read.Value, out _);
            if (why != null)
            {
                meshErrors[key] = why;
                return null;
            }
            var m = Build(read.Value.Left, r.Mesh ?? r.File);
            meshes[key] = m;
            return m;
        }

        /// <summary>A plain Unity mesh of one .itemmesh hand: vertices, normals (computed when the file has none), UV 0, and each submesh.</summary>
        internal static Mesh Build(HandMeshHand h, string name)
        {
            int n = h.Vertices;
            var m = new Mesh { name = name ?? "Item", hideFlags = HideFlags.HideAndDontSave };
            if (n > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var v = new Vector3[n];
            for (int i = 0; i < n; i++) v[i] = new Vector3(h.Positions[i * 3], h.Positions[i * 3 + 1], h.Positions[i * 3 + 2]);
            m.vertices = v;
            if (h.Normals != null)
            {
                var nm = new Vector3[n];
                for (int i = 0; i < n; i++) nm[i] = new Vector3(h.Normals[i * 3], h.Normals[i * 3 + 1], h.Normals[i * 3 + 2]);
                m.normals = nm;
            }
            if (h.Uvs != null)
            {
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = new Vector2(h.Uvs[i * 2], h.Uvs[i * 2 + 1]);
                m.uv = uv;
            }
            m.subMeshCount = h.Submeshes.Count;
            for (int s = 0; s < h.Submeshes.Count; s++) m.SetTriangles(h.Submeshes[s], s, false);
            if (h.Normals == null) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A material's base map picture as a readable texture in memory (hidden, never saved), or null.</summary>
        internal static Texture2D Picture(ItemSheetMaterial m)
        {
            if (m == null || string.IsNullOrEmpty(m.BaseMap)) return null;
            string file = Path.Combine(Folder, m.BaseMap);
            string key = file + "|" + StampOf(file).Ticks;
            if (pictures.TryGetValue(key, out var have)) return have;
            var t = HandMeshBuild.LoadTexture(Folder, m.BaseMap, false);
            if (t != null) t.hideFlags = HideFlags.HideAndDontSave;
            pictures[key] = t;
            return t;
        }

        /// <summary>
        /// The place of an object of the sheet in the item's root frame: its position, rotation, and scale. The root's is
        /// the identity.
        /// </summary>
        internal static Matrix4x4 Place(ItemSheetObject o)
        {
            if (o == null || o.ParentIndex < 0) return Matrix4x4.identity;
            var q = new Quaternion(o.Rot[0], o.Rot[1], o.Rot[2], o.Rot[3]);
            float n = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            if (n > 1e-6f) q = new Quaternion(q.x / n, q.y / n, q.z / n, q.w / n);
            return Matrix4x4.TRS(new Vector3(o.Pos[0], o.Pos[1], o.Pos[2]), q, new Vector3(o.Scale[0], o.Scale[1], o.Scale[2]));
        }

        /// <summary>A renderer's place in the item's root frame.</summary>
        internal static Matrix4x4 Place(ItemSheet sheet, ItemSheetRenderer r) => Place(sheet.Objects[r.Object]);

        /// <summary>
        /// A renderer's place in the frame of a part (an object's path, "" the whole item), as a game part puts it under a
        /// node: the part's own place left out, the objects below it in the pose the prefab has them.
        /// </summary>
        internal static Matrix4x4 PlaceInPart(ItemSheet sheet, ItemSheetRenderer r, string part)
        {
            var p = sheet.Object(part ?? "");
            var pm = p != null ? Place(p) : Matrix4x4.identity;
            return pm.inverse * Place(sheet, r);
        }

        /// <summary>The renderers of a part (an object's path, "" the whole item) a game part draws: not skinned, at it or below it.</summary>
        internal static List<int> PartRenderers(ItemSheet sheet, string part)
        {
            var list = new List<int>();
            if (sheet == null) return list;
            for (int i = 0; i < sheet.Renderers.Count; i++)
            {
                var r = sheet.Renderers[i];
                if (!r.Skinned && sheet.Under(r.Object, part ?? "")) list.Add(i);
            }
            return list;
        }

        /// <summary>The bounds of renderers in a frame, from their meshes. False when none of them reads.</summary>
        internal static bool Bounds(ItemSheet sheet, IEnumerable<int> renderers, Func<ItemSheetRenderer, Matrix4x4> place, out Bounds b)
        {
            b = default;
            bool any = false;
            foreach (int i in renderers)
            {
                var mesh = Mesh(sheet, i, out _);
                if (mesh == null) continue;
                var m = place(sheet.Renderers[i]);
                var mb = mesh.bounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((c & 1) == 0 ? -1 : 1, (c & 2) == 0 ? -1 : 1, (c & 4) == 0 ? -1 : 1));
                    var w = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(w, Vector3.zero); any = true; }
                    else b.Encapsulate(w);
                }
            }
            return any;
        }
    }
}
