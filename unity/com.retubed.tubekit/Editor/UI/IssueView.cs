// A list of problems: one line each with its mark, a click on the line selects the object it is about, and a button
// repairs it when the check offers a fix.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class IssueView
    {
        /// <summary>
        /// Draws the problems, errors first. withItemIds puts the item's ID before each line. afterFix runs after a fix,
        /// outside the GUI pass, so the caller can check again. Draws nothing for an empty list.
        /// </summary>
        internal static void Draw(IList<Issue> issues, bool withItemIds, Action afterFix, EditorWindow window = null)
        {
            if (issues == null || issues.Count == 0) return;
            foreach (var level in new[] { IssueLevel.Error, IssueLevel.Warning, IssueLevel.Info })
                foreach (var issue in issues)
                    if (issue != null && issue.Level == level) Line(issue, withItemIds, afterFix, window);
        }

        internal static void Line(Issue issue, bool withItemId, Action afterFix, EditorWindow window = null)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Ui.MarkBox(Ui.MarkOf(issue.Level));
                string text = (withItemId && !string.IsNullOrEmpty(issue.ItemId) ? issue.ItemId + ": " : "") + (issue.Message ?? "");
                var content = new GUIContent(text, issue.Context != null ? "Select " + issue.Context.name : null);
                var context = issue.Context;
                if (GUILayout.Button(content, context != null ? Ui.WrapLink : Ui.Wrap, GUILayout.ExpandWidth(true)) && context != null)
                    Ui.Later(() => Ui.Select(context), window);
                FixButton(issue.FixLabel, issue.Fix, afterFix, window);
                FixButton(issue.Fix2Label, issue.Fix2, afterFix, window);
            }
        }

        static void FixButton(string label, Action fix, Action afterFix, EditorWindow window)
        {
            if (string.IsNullOrEmpty(label) || fix == null) return;
            if (GUILayout.Button(label, EditorStyles.miniButton, GUILayout.ExpandWidth(false)))
                Ui.Later(() =>
                {
                    fix();
                    AssetDatabase.SaveAssets();
                    if (afterFix != null) afterFix();
                }, window);
        }

        /// <summary>The issues of one field: those whose path names it. The rest stay in left.</summary>
        internal static List<Issue> For(IList<Issue> issues, ICollection<Issue> left, params string[] names)
        {
            var list = new List<Issue>();
            if (issues == null) return list;
            foreach (var i in issues)
            {
                if (i == null || string.IsNullOrEmpty(i.Path)) continue;
                foreach (var n in names)
                    if (PathNames(i.Path, n))
                    {
                        list.Add(i);
                        if (left != null) left.Remove(i);
                        break;
                    }
            }
            return list;
        }

        /// <summary>True when a check's path is about this field: "guid", "profile.guid", or "guid[2]".</summary>
        static bool PathNames(string path, string field)
        {
            var p = path.Trim();
            int dot = p.LastIndexOf('.');
            if (dot >= 0) p = p.Substring(dot + 1);
            int br = p.IndexOf('[');
            if (br >= 0) p = p.Substring(0, br);
            return string.Equals(p, field, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Messages right under a field, one per issue.</summary>
        internal static void UnderField(List<Issue> issues)
        {
            if (issues == null) return;
            foreach (var i in issues)
            {
                var type = i.Level == IssueLevel.Error ? MessageType.Error : i.Level == IssueLevel.Warning ? MessageType.Warning : MessageType.Info;
                EditorGUILayout.HelpBox(i.Message ?? "", type);
                bool one = !string.IsNullOrEmpty(i.FixLabel) && i.Fix != null, two = !string.IsNullOrEmpty(i.Fix2Label) && i.Fix2 != null;
                if (one || two)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        FixButton(i.FixLabel, i.Fix, null, null);
                        FixButton(i.Fix2Label, i.Fix2, null, null);
                    }
            }
        }

        /// <summary>The issues as plain text lines, for the output and the clipboard.</summary>
        internal static IEnumerable<string> Lines(IEnumerable<Issue> issues)
        {
            if (issues == null) yield break;
            foreach (var i in issues) if (i != null) yield return i.ToString();
        }
    }
}
