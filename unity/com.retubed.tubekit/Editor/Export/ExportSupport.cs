// What the exporter's parts share: the change counter that keeps Validate fast on every inspector repaint, the one way a
// fix changes an object (Undo, dirty, prefab assets and instances), and short text helpers for the messages.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>
    /// Validate's results by object, kept while nothing in the editor changed. Any change to an object, the hierarchy,
    /// or the project, and any undo or redo, moves the counter on and drops the results.
    /// </summary>
    [InitializeOnLoad]
    internal static class ExportCache
    {
        static int counter;
        static readonly Dictionary<int, KeyValuePair<int, IssueList>> cache = new Dictionary<int, KeyValuePair<int, IssueList>>();

        static ExportCache()
        {
            ObjectChangeEvents.changesPublished += OnChanges;
            Undo.undoRedoPerformed += Bump;
            Undo.postprocessModifications += OnModifications;
            EditorApplication.hierarchyChanged += Bump;
            EditorApplication.projectChanged += Bump;
        }

        static void OnChanges(ref ObjectChangeEventStream stream) { Bump(); }

        static UndoPropertyModification[] OnModifications(UndoPropertyModification[] mods) { Bump(); return mods; }

        internal static void Bump()
        {
            EditorCost.CacheBumps++;
            unchecked { counter++; }
            cache.Clear();
            LastChange = EditorApplication.timeSinceStartup;
        }

        /// <summary>moves on with every change: a result computed at one version is current while it is unchanged</summary>
        internal static int Version => counter;

        /// <summary>when the last change came, in EditorApplication.timeSinceStartup</summary>
        internal static double LastChange { get; private set; }

        internal static IssueList Get(GameObject root, Func<IssueList> make)
        {
            int key = root.GetInstanceID();
            if (cache.TryGetValue(key, out var hit) && hit.Key == counter) return hit.Value;
            var list = make();
            if (cache.Count > 64) cache.Clear();
            cache[key] = new KeyValuePair<int, IssueList>(counter, list);
            return list;
        }
    }

    internal static class ExportFix
    {
        /// <summary>
        /// Changes objects with Undo, marks them dirty, records prefab instance changes, and saves a prefab asset that
        /// was changed in memory. Only property changes go through here: none of the fixes adds or removes an object.
        /// </summary>
        internal static void Change(string undoName, IList<UnityEngine.Object> targets, Action change)
        {
            var list = new List<UnityEngine.Object>();
            foreach (var t in targets) if (t != null) list.Add(t);
            if (list.Count == 0) return;
            Undo.RecordObjects(list.ToArray(), undoName);
            change();
            var assets = new HashSet<GameObject>();
            foreach (var t in list)
            {
                if (t == null) continue;
                EditorUtility.SetDirty(t);
                if (PrefabUtility.IsPartOfPrefabInstance(t)) PrefabUtility.RecordPrefabInstancePropertyModifications(t);
                var go = t as GameObject ?? (t as Component)?.gameObject;
                if (go == null) continue;
                if (EditorUtility.IsPersistent(go)) assets.Add(go.transform.root.gameObject);
                else if (go.scene.IsValid()) EditorSceneManager.MarkSceneDirty(go.scene);
            }
            foreach (var a in assets)
            {
                try { PrefabUtility.SavePrefabAsset(a); }
                catch (Exception) { AssetDatabase.SaveAssetIfDirty(a); }
            }
            ExportCache.Bump();
        }

        internal static void Change(string undoName, UnityEngine.Object target, Action change)
        {
            Change(undoName, new[] { target }, change);
        }
    }

    internal static class ExportText
    {
        /// <summary>The object's place under the item's root, such as Body/Cap. The root is its own name.</summary>
        internal static string Who(GameObject go, GameObject root)
        {
            if (go == null) return "(missing)";
            if (go == root || root == null) return go.name;
            var parts = new List<string>();
            for (var t = go.transform; t != null && t.gameObject != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        internal static string Num(float f)
        {
            return f.ToString("0.###", CultureInfo.InvariantCulture);
        }

        internal static string Vec(Vector3 v)
        {
            return "(" + Num(v.x) + ", " + Num(v.y) + ", " + Num(v.z) + ")";
        }

        /// <summary>a, b, and c</summary>
        internal static string List(IList<string> items)
        {
            if (items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            if (items.Count == 2) return items[0] + " and " + items[1];
            var sb = new StringBuilder();
            for (int i = 0; i < items.Count - 1; i++) sb.Append(items[i]).Append(", ");
            return sb.Append("and ").Append(items[items.Count - 1]).ToString();
        }

        internal static string Plural(int n, string one, string many)
        {
            return n + " " + (n == 1 ? one : many);
        }

        /// <summary>An item ID made from any text: letters, digits, and underscores.</summary>
        internal static string MakeId(string text)
        {
            var sb = new StringBuilder();
            foreach (char c in text ?? "")
            {
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_') sb.Append(c);
                else if (c == ' ' || c == '-' || c == '.') { }
                else sb.Append('_');
            }
            return sb.Length == 0 ? "Item" : sb.ToString();
        }

        /// <summary>JSON string escaping for the origin marker.</summary>
        internal static string Json(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
