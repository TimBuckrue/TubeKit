// Small pieces every TubeKit window and inspector shares: state marks, styles, deferred actions, the open profile, and
// names made from other names.
using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal enum Mark { None = 0, Ok, Info, Warning, Error }

    internal static class Ui
    {
        // ------------------------------------------------------------------------------------------------ marks
        static readonly Dictionary<string, Texture> icons = new Dictionary<string, Texture>();

        /// <summary>One of Unity's own editor icons, or null when this Unity has none of that name. Never logs.</summary>
        internal static Texture Icon(string name)
        {
            if (icons.TryGetValue(name, out var t) && t != null) return t;
            t = EditorGUIUtility.FindTexture(name);
            if (t == null && EditorGUIUtility.isProSkin) t = EditorGUIUtility.FindTexture("d_" + name);
            icons[name] = t;
            return t;
        }

        internal static Texture MarkIcon(Mark m)
        {
            switch (m)
            {
                case Mark.Ok: return Icon("TestPassed") ?? Icon("Installed");
                case Mark.Info: return Icon("console.infoicon.sml");
                case Mark.Warning: return Icon("console.warnicon.sml");
                case Mark.Error: return Icon("console.erroricon.sml");
                default: return null;
            }
        }

        internal static Mark MarkOf(IssueLevel level)
        {
            return level == IssueLevel.Error ? Mark.Error : level == IssueLevel.Warning ? Mark.Warning : Mark.Info;
        }

        internal static Mark MarkOf(IssueList issues)
        {
            if (issues == null) return Mark.None;
            if (issues.HasErrors) return Mark.Error;
            if (issues.CountOf(IssueLevel.Warning) > 0) return Mark.Warning;
            return Mark.Ok;
        }

        /// <summary>A state mark in a fixed 16 x 16 box, kept in the layout even when there is no mark.</summary>
        internal static void MarkBox(Mark m)
        {
            var r = GUILayoutUtility.GetRect(16f, 16f, GUILayout.Width(16f), GUILayout.Height(16f));
            r.y += 1f;
            var t = MarkIcon(m);
            if (t != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        }

        internal static void MarkBox(Rect r, Mark m)
        {
            var t = MarkIcon(m);
            if (t != null && Event.current.type == EventType.Repaint) GUI.DrawTexture(r, t, ScaleMode.ScaleToFit);
        }

        // ------------------------------------------------------------------------------------------------ styles
        static GUIStyle wrap, wrapLink, mini, bigButton, header, output;

        internal static GUIStyle Wrap
        {
            get { return wrap ?? (wrap = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false }); }
        }

        /// <summary>A wrapped label that reads as plain text and works as a button.</summary>
        internal static GUIStyle WrapLink
        {
            get
            {
                if (wrapLink == null)
                {
                    wrapLink = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = false };
                    wrapLink.hover.textColor = EditorGUIUtility.isProSkin ? new Color(0.55f, 0.75f, 1f) : new Color(0.1f, 0.3f, 0.7f);
                }
                return wrapLink;
            }
        }

        internal static GUIStyle Mini
        {
            get { return mini ?? (mini = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true }); }
        }

        internal static GUIStyle BigButton
        {
            get
            {
                return bigButton ?? (bigButton = new GUIStyle(GUI.skin.button)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    fixedHeight = 34f,
                });
            }
        }

        internal static GUIStyle Header
        {
            get { return header ?? (header = new GUIStyle(EditorStyles.boldLabel)); }
        }

        internal static GUIStyle Output
        {
            get
            {
                if (output == null)
                {
                    output = new GUIStyle(EditorStyles.label) { wordWrap = false, richText = false, alignment = TextAnchor.UpperLeft };
                    var mono = Font.CreateDynamicFontFromOSFont(new[] { "Consolas", "Courier New" }, 11);
                    if (mono != null) output.font = mono;
                    output.fontSize = 11;
                }
                return output;
            }
        }

        // ------------------------------------------------------------------------------------------------ deferred work
        /// <summary>
        /// Runs an action after the current GUI pass, then repaints. Every change that alters a window's layout, opens a
        /// dialog, or runs a long step goes through here, so the Layout and Repaint passes of one frame always match.
        /// </summary>
        internal static void Later(Action action, EditorWindow repaint = null)
        {
            if (action == null) return;
            EditorApplication.delayCall += () =>
            {
                try { action(); }
                catch (Exception e) { Debug.LogException(e); }
                if (repaint != null) repaint.Repaint();
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
            };
        }

        /// <summary>A call into another part of the package that must never break a window: the fallback on any exception.</summary>
        internal static T Try<T>(Func<T> f, T fallback)
        {
            try { return f(); }
            catch (Exception) { return fallback; }
        }

        // ------------------------------------------------------------------------------------------------ selection
        internal static void Select(Object o)
        {
            if (o == null) return;
            Selection.activeObject = o;
            EditorGUIUtility.PingObject(o);
        }

        /// <summary>The item root of a GameObject: the nearest TubeKit Item at or above it.</summary>
        internal static TubeKitItem ItemOf(GameObject go)
        {
            return go == null ? null : go.GetComponentInParent<TubeKitItem>(true);
        }

        internal static TubeKitItem SelectedItem()
        {
            return ItemOf(Selection.activeGameObject);
        }

        // ------------------------------------------------------------------------------------------------ the project
        /// <summary>A key that is the same for every session of this project and differs between projects.</summary>
        internal static string ProjectKey
        {
            get
            {
                var s = Application.dataPath ?? "";
                uint h = 2166136261;
                foreach (char c in s.ToLowerInvariant()) { h ^= c; h *= 16777619; }
                return h.ToString("x8");
            }
        }

        static List<TubeKitModProfile> profiles;
        static bool profilesHooked;

        /// <summary>Every mod profile in the project, by path. Kept until the project changes.</summary>
        internal static List<TubeKitModProfile> Profiles
        {
            get
            {
                if (!profilesHooked)
                {
                    profilesHooked = true;
                    EditorApplication.projectChanged += () => profiles = null;
                }
                if (profiles != null)
                {
                    profiles.RemoveAll(p => p == null);
                    return profiles;
                }
                profiles = new List<TubeKitModProfile>();
                foreach (var guid in AssetDatabase.FindAssets("t:TubeKitModProfile"))
                {
                    var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(AssetDatabase.GUIDToAssetPath(guid));
                    if (p != null) profiles.Add(p);
                }
                profiles.Sort((a, b) => string.CompareOrdinal(AssetDatabase.GetAssetPath(a), AssetDatabase.GetAssetPath(b)));
                return profiles;
            }
        }

        static string ProfileKey { get { return "TubeKit.Profile." + ProjectKey; } }

        /// <summary>The profile open in the TubeKit window, kept per project. Null when none is open.</summary>
        internal static TubeKitModProfile OpenProfile
        {
            get
            {
                var guid = EditorPrefs.GetString(ProfileKey, "");
                if (string.IsNullOrEmpty(guid)) return null;
                return AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(AssetDatabase.GUIDToAssetPath(guid));
            }
            set
            {
                if (value == null) { EditorPrefs.DeleteKey(ProfileKey); return; }
                var path = AssetDatabase.GetAssetPath(value);
                if (!string.IsNullOrEmpty(path)) EditorPrefs.SetString(ProfileKey, AssetDatabase.AssetPathToGUID(path));
            }
        }

        /// <summary>The profiles whose item list holds this prefab.</summary>
        internal static TubeKitModProfile ProfileOf(GameObject prefab)
        {
            if (prefab == null) return null;
            var open = OpenProfile;
            if (open != null && open.items != null && open.items.Contains(prefab)) return open;
            foreach (var p in Profiles)
                if (p != null && p.items != null && p.items.Contains(prefab)) return p;
            return null;
        }

        /// <summary>The prefab asset an item stands for: itself when it is an asset, else the prefab it is an instance of.</summary>
        internal static GameObject PrefabAssetOf(GameObject go)
        {
            if (go == null) return null;
            if (EditorUtility.IsPersistent(go)) return go.transform.root.gameObject;
            var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(go);
            if (stage != null) return AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath);
            var path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>The asset folder of an item: its prefab's folder, else Assets.</summary>
        internal static string AssetFolderOf(GameObject go)
        {
            var prefab = PrefabAssetOf(go);
            var path = prefab != null ? AssetDatabase.GetAssetPath(prefab) : null;
            if (string.IsNullOrEmpty(path)) return "Assets";
            var dir = System.IO.Path.GetDirectoryName(path);
            return string.IsNullOrEmpty(dir) ? "Assets" : dir.Replace('\\', '/');
        }

        // ------------------------------------------------------------------------------------------------ names
        /// <summary>An item ID from a shown name: letters, digits, and underscores. "Rail Light" gives "RailLight".</summary>
        internal static string IdFromName(string name)
        {
            var sb = new StringBuilder();
            foreach (var c in name ?? "")
                if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_') sb.Append(c);
            return sb.ToString();
        }

        /// <summary>A shown name from an ID: "RailLight" and "Rail_Light" give "Rail Light".</summary>
        internal static string NameFromId(string id)
        {
            return ObjectNames.NicifyVariableName((id ?? "").Replace('_', ' ')).Trim();
        }

        /// <summary>The content module TubeKit makes from a plugin GUID, as the game side does.</summary>
        internal static string ModuleOf(string guid)
        {
            var sb = new StringBuilder();
            foreach (var c in (guid ?? "").Trim().ToLowerInvariant())
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '.' || c == '_' || c == '-') sb.Append(c);
            var m = sb.Length == 0 ? "mod" : sb.ToString();
            return m.Contains(".") ? m : m + ".mod";
        }

        /// <summary>A name not in the set: the name, then "name 2", "name 3", and on.</summary>
        internal static string Unique(string name, ICollection<string> taken, string sep = " ")
        {
            if (!taken.Contains(name)) return name;
            for (int i = 2; ; i++)
            {
                var n = name + sep + i;
                if (!taken.Contains(n)) return n;
            }
        }

        internal static string Plural(int n, string one, string many)
        {
            return n + " " + (n == 1 ? one : many);
        }
    }
}
