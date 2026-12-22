// A mod profile's fields, each with its message under it. Drawn by the profile's inspector and by the TubeKit window.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class ProfileGui
    {
        // a check's path may use the profile's field name or the tubekit.json name
        static readonly Dictionary<string, string[]> aliases = new Dictionary<string, string[]>
        {
            { "guid", new[] { "guid" } },
            { "modName", new[] { "modName", "name" } },
            { "version", new[] { "version" } },
            { "author", new[] { "author" } },
            { "description", new[] { "description" } },
            { "website", new[] { "website" } },
            { "github", new[] { "github" } },
            { "retubedVersion", new[] { "retubedVersion" } },
            { "zipNamespace", new[] { "zipNamespace", "namespace" } },
            { "assemblyName", new[] { "assemblyName", "assembly" } },
            { "tubeKitVersion", new[] { "tubeKitVersion", "tubekit" } },
            { "readme", new[] { "readme" } },
            { "license", new[] { "license" } },
            { "items", new[] { "items" } },
            { "levels", new[] { "levels" } },
            { "source", new[] { "source" } },
            { "code", new[] { "code" } },
            { "sourceFolder", new[] { "sourceFolder", "sources" } },
            { "extraFiles", new[] { "extraFiles", "bundles" } },
            { "convertedItemsAreMine", new[] { "convertedItemsAreMine" } },
            { "testSuite", new[] { "testSuite", "suite" } },
            { "definitions", new[] { "definitions" } },
            { "mountTypes", new[] { "mountTypes" } },
            { "vendoButtons", new[] { "vendoButtons" } },
            { "soundReplacements", new[] { "soundReplacements" } },
        };

        readonly ListFields lists = new ListFields();
        readonly MountTypeList mountTypes = new MountTypeList();

        /// <summary>
        /// Draws the profile's fields with the messages of the check under each. withItems draws the item list too (the
        /// window has its own). Returns true when a field changed. Issues no field claims are drawn at the end.
        /// </summary>
        internal bool Fields(SerializedObject so, IssueList issues, bool withItems)
        {
            if (so == null || so.targetObject == null) return false;
            so.Update();
            var left = issues != null ? new List<Issue>(issues) : new List<Issue>();
            // an issue of an item belongs to the item list, not to the profile's fields
            left.RemoveAll(i => i == null || !string.IsNullOrEmpty(i.ItemId));
            // without the item list here (the TubeKit window), the problems of one item stay in the window's problem list
            var profileObject = so.targetObject;
            if (!withItems)
                left.RemoveAll(i => string.Equals(i.Path, "items", StringComparison.Ordinal) && i.Context != null && i.Context != profileObject);
            EditorGUI.BeginChangeCheck();

            Field(so, "guid", "GUID", issues, left);
            Field(so, "modName", "Mod Name", issues, left);
            Field(so, "version", null, issues, left);
            Field(so, "author", null, issues, left);
            Field(so, "description", null, issues, left);
            Field(so, "website", null, issues, left);
            Field(so, "github", "GitHub", issues, left);
            Field(so, "zipNamespace", "Zip Namespace", issues, left);
            Field(so, "assemblyName", "Assembly Name", issues, left);
            NamesLine(so);
            Field(so, "tubeKitVersion", "TubeKit Version", issues, left);
            Field(so, "retubedVersion", "RETUBED Version", issues, left);
            Field(so, "readme", "README", issues, left);
            Field(so, "license", null, issues, left);
            if (withItems) Field(so, "items", null, issues, left);
            Levels(so, issues, left);
            Definitions(so, issues, left);
            MountTypes(so, issues, left);
            Field(so, "vendoButtons", "VendO Buttons", issues, left);
            SoundReplacements(so, issues, left);
            Field(so, "source", null, issues, left);
            var code = so.FindProperty("code");
            Field(so, "code", null, issues, left);
            if (code != null && (code.hasMultipleDifferentValues || code.enumValueIndex == (int)ModCodeMode.OwnSource))
                using (new EditorGUI.IndentLevelScope())
                {
                    Field(so, "sourceFolder", "Source Folder", issues, left);
                    Field(so, "testSuite", "Test Suite", issues, left);
                }
            Field(so, "extraFiles", "Extra Files", issues, left);
            Field(so, "convertedItemsAreMine", "Converted Items Are Mine", issues, left);

            bool changed = EditorGUI.EndChangeCheck();
            so.ApplyModifiedProperties();
            if (left.Count > 0) IssueView.UnderField(left);
            return changed;
        }

        /// <summary>The level scenes, with their problems under the list.</summary>
        void Levels(SerializedObject so, IssueList issues, List<Issue> left)
        {
            var p = so.FindProperty("levels");
            if (p == null) return;
            if (so.isEditingMultipleObjects) EditorGUILayout.PropertyField(p, true);
            else LevelList.Draw(p, so.targetObject as TubeKitModProfile);
            IssueView.UnderField(IssueView.For(issues, left, aliases["levels"]));
        }

        /// <summary>The calibers and magazine fits of the mod's own, with their problems under the list.</summary>
        void Definitions(SerializedObject so, IssueList issues, List<Issue> left)
        {
            var p = so.FindProperty("definitions");
            if (p == null) return;
            if (so.isEditingMultipleObjects) EditorGUILayout.PropertyField(p, true);
            else lists.Definitions(p, new GUIContent("Definitions", p.tooltip));
            IssueView.UnderField(IssueView.For(issues, left, aliases["definitions"]));
        }

        /// <summary>format 6: the mount types of the mod's own, with their problems under the list.</summary>
        void MountTypes(SerializedObject so, IssueList issues, List<Issue> left)
        {
            var p = so.FindProperty("mountTypes");
            if (p == null) return;
            if (so.isEditingMultipleObjects) EditorGUILayout.PropertyField(p, new GUIContent("Mount Types", p.tooltip), true);
            else mountTypes.Draw(p, new GUIContent("Mount Types", p.tooltip));
            IssueView.UnderField(IssueView.For(issues, left, aliases["mountTypes"]));
        }

        /// <summary>The game's sounds the mod replaces, with their problems under the list.</summary>
        void SoundReplacements(SerializedObject so, IssueList issues, List<Issue> left)
        {
            var p = so.FindProperty("soundReplacements");
            if (p == null) return;
            if (so.isEditingMultipleObjects) EditorGUILayout.PropertyField(p, new GUIContent("Sound Replacements", p.tooltip), true);
            else lists.SoundReplacements(p, new GUIContent("Sound Replacements", p.tooltip), so.targetObject as TubeKitModProfile);
            IssueView.UnderField(IssueView.For(issues, left, aliases["soundReplacements"]));
        }

        static void Field(SerializedObject so, string name, string label, IssueList issues, List<Issue> left)
        {
            var p = so.FindProperty(name);
            if (p == null) return;
            if (label != null) EditorGUILayout.PropertyField(p, new GUIContent(label, p.tooltip), true);
            else EditorGUILayout.PropertyField(p, true);
            IssueView.UnderField(IssueView.For(issues, left, aliases.TryGetValue(name, out var a) ? a : new[] { name }));
        }

        /// <summary>
        /// The zip's name and the plugins folder the Mods page installs it into, and the folder Build and Install copies
        /// into, as TubeKit's tools make them.
        /// </summary>
        static void NamesLine(SerializedObject so)
        {
            if (so.isEditingMultipleObjects) return;
            var profile = so.targetObject as TubeKitModProfile;
            if (profile == null) return;
            string folder = PluginFolder(profile);
            string zip = folder + "-" + (profile.version ?? "").Trim() + ".zip";
            string asm = Ui.Try(() => ModSource.AssemblyOf(profile), profile.assemblyName ?? "");
            EditorGUILayout.LabelField(" ", "The zip is " + zip + ". The Mods page installs it into plugins\\" + folder + ".", Ui.Mini);
            EditorGUILayout.LabelField(" ", "Build and Install copies into plugins\\" + asm + ".", Ui.Mini);
        }

        internal static string PluginFolder(TubeKitModProfile profile)
        {
            return Ui.Try(() => ModSource.ZipNamespace(profile) + "-" + ModSource.PackageName(profile.modName), "");
        }

        /// <summary>The profile's own checks, never throwing: a check that cannot run is one error.</summary>
        internal static IssueList Check(TubeKitModProfile profile)
        {
            if (profile == null) return new IssueList();
            try { return ModBuild.Check(profile) ?? new IssueList(); }
            catch (Exception e)
            {
                var list = new IssueList();
                list.Error("The profile's check could not run: " + e.Message, profile);
                return list;
            }
        }
    }

    [CustomEditor(typeof(TubeKitModProfile))]
    internal sealed class TubeKitModProfileEditor : UnityEditor.Editor
    {
        readonly ProfileGui gui = new ProfileGui();
        IssueList issues;
        bool stale = true;

        void OnEnable()
        {
            stale = true;
            Undo.undoRedoPerformed += MarkStale;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= MarkStale;
        }

        void MarkStale()
        {
            stale = true;
            Repaint();
        }

        /// <summary>The header with the type as TubeKit spells it, not as Unity splits the class name.</summary>
        protected override void OnHeaderGUI()
        {
            var r = GUILayoutUtility.GetRect(10f, 46f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                var back = GUI.skin.FindStyle("In BigTitle");
                if (back != null) back.Draw(r, false, false, false, false);
                var icon = AssetPreview.GetMiniThumbnail(target);
                if (icon != null) GUI.DrawTexture(new Rect(r.x + 8f, r.y + 7f, 32f, 32f), icon, ScaleMode.ScaleToFit);
            }
            string name = targets.Length > 1 ? targets.Length + " profiles" : (target != null ? target.name : "");
            GUI.Label(new Rect(r.x + 48f, r.y + 6f, r.width - 54f, 18f), name, EditorStyles.boldLabel);
            GUI.Label(new Rect(r.x + 48f, r.y + 24f, r.width - 54f, 16f), "TubeKit Mod Profile", EditorStyles.miniLabel);
        }

        public override void OnInspectorGUI()
        {
            var profile = target as TubeKitModProfile;
            if (profile == null) return;
            if (Event.current.type == EventType.Layout && stale)
            {
                stale = false;
                issues = ProfileGui.Check(profile);
            }
            if (gui.Fields(serializedObject, issues, true)) stale = true;
            EditorGUILayout.Space(8f);
            if (GUILayout.Button("Open in TubeKit Window", GUILayout.Height(24f)))
                Ui.Later(() => TubeKitWindow.Open(profile));
        }
    }
}
