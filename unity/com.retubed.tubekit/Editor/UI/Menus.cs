// The TubeKit menu items that are not a window of their own: the content list, the selected item's check, the
// documentation (TubeKit 4 Weenies' index), and TubeKit for Unity's manual.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class Menus
    {
        [MenuItem("TubeKit/Refresh Game Content List", false, 41)]
        static void RefreshContent()
        {
            var w = TubeKitWindow.Open();
            Ui.Later(w.AskRefreshContent, w);
        }

        [MenuItem("TubeKit/Check Selected Item", false, 42)]
        static void CheckSelected()
        {
            var roots = new List<GameObject>();
            foreach (var go in Selection.gameObjects)
            {
                var it = Ui.ItemOf(go);
                if (it != null && !roots.Contains(it.gameObject)) roots.Add(it.gameObject);
            }
            if (roots.Count == 0) return;
            var profile = Ui.ProfileOf(Ui.PrefabAssetOf(roots[0])) ?? Ui.OpenProfile;
            var options = new ExportOptions
            {
                Source = profile != null ? profile.source ?? "" : "",
                ConvertedItemsAreMine = profile != null && profile.convertedItemsAreMine,
                Profile = profile,
            };
            IssueList issues;
            try
            {
                EditorUtility.DisplayProgressBar("TubeKit", "Checking", 0.5f);
                var result = ItemExporter.Build(roots, options);
                issues = result != null && result.Issues != null ? result.Issues : new IssueList();
            }
            catch (Exception e)
            {
                issues = new IssueList();
                issues.Error("The check could not run: " + e.Message, roots[0]);
            }
            finally { EditorUtility.ClearProgressBar(); }
            var w = TubeKitWindow.Open();
            var it0 = roots[0].GetComponent<TubeKitItem>();
            string what = roots.Count == 1 ? "Check of " + (it0 != null && !string.IsNullOrEmpty(it0.id) ? it0.id : roots[0].name) : "Check of " + roots.Count + " items";
            w.ShowIssues(what, issues);
        }

        [MenuItem("TubeKit/Check Selected Item", true)]
        static bool CheckSelectedValid()
        {
            return Ui.SelectedItem() != null;
        }

        /// <summary>TubeKit 4 Weenies, the beginner pages: their index.</summary>
        internal const string GuidePage = "weenies/README.md";
        /// <summary>TubeKit for Unity's manual: every button and field.</summary>
        internal const string ManualPage = "UNITY.md";

        [MenuItem("TubeKit/Documentation", false, 60)]
        static void Documentation()
        {
            Open(GuidePage, "TubeKit Documentation");
        }

        [MenuItem("TubeKit/Unity Manual", false, 61)]
        static void Manual()
        {
            Open(ManualPage, "TubeKit Unity Manual");
        }

        /// <summary>A page of docs in TubeKit's folder, with the default app. A box says where it should be when it is not found.</summary>
        static void Open(string page, string title)
        {
            var file = DocsFile(Ui.Try(() => TubeKitSettings.ToolScript, null), page);
            if (file != null)
            {
                EditorUtility.OpenWithDefaultApp(file);
                return;
            }
            EditorUtility.DisplayDialog(title,
                "The page is not found. It is docs\\" + page.Replace('/', '\\') + " in TubeKit's folder. Choose the RETUBED folder in the TubeKit window so TubeKit is found.",
                "OK");
        }

        /// <summary>
        /// The page in docs beside TubeKit's tools: tools\docs (an older layout), then docs beside tools, as TubeKit's zip
        /// and its repository have it. Null when none is there.
        /// </summary>
        internal static string DocsFile(string toolScript, string page)
        {
            if (string.IsNullOrEmpty(toolScript) || string.IsNullOrEmpty(page)) return null;
            var tools = Path.GetDirectoryName(toolScript) ?? "";
            var parts = page.Split('/');
            foreach (var docs in new[] { Path.Combine(tools, "docs"), Path.Combine(Path.GetDirectoryName(tools) ?? "", "docs") })
            {
                var candidate = docs;
                foreach (var p in parts) candidate = Path.Combine(candidate, p);
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }
    }
}
