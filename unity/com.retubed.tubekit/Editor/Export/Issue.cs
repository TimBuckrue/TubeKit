// What a check found: one line for the author, the object to select, and a fix when there is one.
// Used by the exporter, the importer, the profile checks, and every window that lists problems.
using System;
using System.Collections.Generic;

namespace TubeKit.Unity.Editor
{
    internal enum IssueLevel { Info = 0, Warning = 1, Error = 2 }

    internal sealed class Issue
    {
        internal IssueLevel Level;
        /// <summary>One or two plain sentences: what is wrong, and what to do.</summary>
        internal string Message;
        /// <summary>The item's ID, or null for a problem of the whole mod or package.</summary>
        internal string ItemId;
        /// <summary>The object to select when the author clicks the line. May be null.</summary>
        internal UnityEngine.Object Context;
        /// <summary>The place in items.json, such as "items[0].nodes[1].colliders[0].size", when the package checks found it.</summary>
        internal string Path;
        /// <summary>A button that repairs it, such as "Make names unique". Null: no automatic fix.</summary>
        internal string FixLabel;
        internal Action Fix;
        /// <summary>A second button beside the first, such as "Revert" beside "Apply to Prefab". Null: none.</summary>
        internal string Fix2Label;
        internal Action Fix2;

        public override string ToString()
        {
            return (Level == IssueLevel.Error ? "Error: " : Level == IssueLevel.Warning ? "Warning: " : "")
                   + (string.IsNullOrEmpty(ItemId) ? "" : ItemId + ": ") + Message;
        }
    }

    internal sealed class IssueList : List<Issue>
    {
        internal bool HasErrors
        {
            get { foreach (var i in this) if (i.Level == IssueLevel.Error) return true; return false; }
        }

        internal int CountOf(IssueLevel level)
        {
            int n = 0;
            foreach (var i in this) if (i.Level == level) n++;
            return n;
        }

        internal Issue Error(string message, UnityEngine.Object context = null, string itemId = null)
        {
            return Add(IssueLevel.Error, message, context, itemId);
        }

        internal Issue Warning(string message, UnityEngine.Object context = null, string itemId = null)
        {
            return Add(IssueLevel.Warning, message, context, itemId);
        }

        internal Issue Info(string message, UnityEngine.Object context = null, string itemId = null)
        {
            return Add(IssueLevel.Info, message, context, itemId);
        }

        internal Issue Add(IssueLevel level, string message, UnityEngine.Object context, string itemId)
        {
            var i = new Issue { Level = level, Message = message, Context = context, ItemId = itemId };
            Add(i);
            return i;
        }
    }
}
