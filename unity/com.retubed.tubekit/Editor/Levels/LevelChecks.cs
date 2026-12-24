// What the level inspectors and the Scene view's drawings of a level show, kept so that no draw does the costly work
// itself. A draw reads what was worked out last, at once. The work is done on the editor's update, once the editor's
// changes have settled (Settle seconds after the last one, and never while a mouse button is held on a handle), and then
// the views are drawn again. On a level of 3,000 colliders the whole level's check takes about a second: it never runs
// inside a draw, and a maker dragging, typing, or watching a preview never waits for it.
//
//   LevelChecks.For(level)     the level's problems as the last check found them (LevelExporter.Validate), or null
//                              before the first check. Asking marks the level as shown, and its check runs again after
//                              each settled change while it is shown
//   LevelChecks.Settled        true when no change came in the last Settle seconds and no handle is held
//   SceneCache.Find<T>(scene)  the first component of a type in a scene, such as its TubeKit Level, found once and kept
//                              while it stands and the hierarchy is unchanged, instead of a search of the scene per draw
// The checks themselves are unchanged: LevelExporter.Validate runs them as before, and the export and the tests call it
// directly.
using System;
using System.Collections.Generic;
using TubeKit.Unity;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    [InitializeOnLoad]
    internal static class LevelChecks
    {
        /// <summary>seconds after the last change before the work runs</summary>
        internal const double Settle = 0.3;
        /// <summary>a level not drawn for this long is not checked again until it is drawn</summary>
        const double Shown = 5.0;

        sealed class Entry
        {
            internal TubeKitLevel Level;
            internal IssueList Issues;
            internal int Version = -1;
            internal double AskedAt;
        }

        static readonly Dictionary<int, Entry> levels = new Dictionary<int, Entry>();

        static LevelChecks()
        {
            EditorApplication.update += Update;
        }

        /// <summary>no change in the last Settle seconds, and no mouse button held on a handle</summary>
        internal static bool Settled => GUIUtility.hotControl == 0 && EditorApplication.timeSinceStartup - ExportCache.LastChange >= Settle;

        /// <summary>the level's problems as last checked, or null before its first check, which then runs on the next update</summary>
        internal static IssueList For(TubeKitLevel level)
        {
            if (level == null) return null;
            int key = level.GetInstanceID();
            if (!levels.TryGetValue(key, out var e)) levels[key] = e = new Entry { Level = level };
            e.AskedAt = EditorApplication.timeSinceStartup;
            return e.Issues;
        }

        /// <summary>true when the level's list on screen is from the editor as it is now</summary>
        internal static bool Current(TubeKitLevel level) =>
            level != null && levels.TryGetValue(level.GetInstanceID(), out var e) && e.Version == ExportCache.Version && e.Issues != null;

        /// <summary>for the tests: checks the level now, as the update would once the changes settled</summary>
        internal static void RunNow(TubeKitLevel level)
        {
            For(level);
            Check(levels[level.GetInstanceID()]);
        }

        static void Update()
        {
            if (!Settled) return;
            double now = EditorApplication.timeSinceStartup;
            // one level per update: a second level shown at once waits a frame
            int gone = 0;
            foreach (var kv in levels)
            {
                var e = kv.Value;
                if (e.Level == null) { gone = kv.Key; continue; }
                if (e.Version == ExportCache.Version || now - e.AskedAt > Shown) continue;
                Check(e);
                UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                break;
            }
            if (gone != 0) levels.Remove(gone);
        }

        static void Check(Entry e)
        {
            if (e.Level == null || e.Version == ExportCache.Version) return;
            int version = ExportCache.Version;
            try { e.Issues = LevelExporter.Validate(e.Level); }
            catch (Exception x)
            {
                e.Issues = new IssueList();
                e.Issues.Error("The check stopped on an unexpected problem: " + x.Message.TrimEnd('.') + ". See the Console for details.", e.Level);
                Debug.LogException(x);
            }
            // a change the check made itself counts as checked: the next change runs it again
            e.Version = ExportCache.Version == version ? version : ExportCache.Version;
        }
    }

    /// <summary>components of a scene found once and kept, for draws that must not search the scene</summary>
    [InitializeOnLoad]
    internal static class SceneCache
    {
        static int structure;
        static readonly Dictionary<long, KeyValuePair<int, Component>> found = new Dictionary<long, KeyValuePair<int, Component>>();

        static SceneCache()
        {
            EditorApplication.hierarchyChanged += Changed;
            Undo.undoRedoPerformed += Changed;
            EditorSceneManager.sceneOpened += (s, m) => Changed();
            EditorSceneManager.sceneClosed += s => Changed();
        }

        static void Changed()
        {
            unchecked { structure++; }
        }

        /// <summary>
        /// the first component of the type in the scene (inactive objects too), or null. Kept while it stands in that
        /// scene, and while the hierarchy is unchanged when there is none
        /// </summary>
        internal static T Find<T>(Scene scene) where T : Component
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            long key = ((long)(int)scene.handle << 32) ^ typeof(T).GetHashCode();
            if (found.TryGetValue(key, out var hit))
            {
                var c = hit.Value as T;
                if (c != null && c.gameObject.scene == scene) return c;
                if (ReferenceEquals(hit.Value, null) && hit.Key == structure) return null;
            }
            T first = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                first = r.GetComponentInChildren<T>(true);
                if (first != null) break;
            }
            if (typeof(T) == typeof(TubeKitLevel)) EditorCost.FindLevels++;
            found[key] = new KeyValuePair<int, Component>(structure, first);
            return first;
        }

        /// <summary>the scene's TubeKit Level, or null</summary>
        internal static TubeKitLevel Level(Scene scene) => Find<TubeKitLevel>(scene);
    }
}
