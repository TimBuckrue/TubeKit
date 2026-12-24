// The calibers and magazine fits of the mod's own. They live in the profile,
// as the package's other package-wide values do: one profile makes one package. An item names one as own:<id>.
//
// - DefinitionPass checks the list and puts each good one in the package.
// - ProfileLookup finds the profile that lists an item, so an item's checks see its mod's definitions.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>The definitions an item pass checks its own:&lt;id&gt; references against.</summary>
    internal sealed class DefinitionSet
    {
        /// <summary>The list, or null when it is not known: own:&lt;id&gt; references are then not checked.</summary>
        internal readonly List<TubeKitDefinition> List;
        /// <summary>The object to select for a problem of the list: the profile, when there is one.</summary>
        internal readonly UnityEngine.Object Context;

        internal DefinitionSet(List<TubeKitDefinition> list, UnityEngine.Object context)
        {
            List = list;
            Context = context;
        }

        internal bool Known => List != null;

        /// <summary>True when the package is built with no profile and no list given: no profile lists the items, so none has a definition of its own.</summary>
        internal bool NoProfile;

        /// <summary>format 6: the profile's mount types of the mod's own, or null when not known: own:&lt;id&gt; mount types are then not checked.</summary>
        internal List<TubeKitMountType> MountTypes;

        /// <summary>True when the mount types have one with the ID. True when they are not known.</summary>
        internal bool HasMountType(string id)
        {
            if (MountTypes == null) return true;
            foreach (var m in MountTypes)
                if (m != null && (m.id ?? "").Trim() == id) return true;
            return false;
        }

        /// <summary>True when the list has a definition of the kind with the ID. True when the list is not known.</summary>
        internal bool Has(DefinitionKind kind, string id)
        {
            if (List == null) return true;
            foreach (var d in List)
                if (d != null && d.kind == kind && (d.id ?? "").Trim() == id) return true;
            return false;
        }
    }

    internal static class DefinitionPass
    {
        internal static string KindWord(DefinitionKind k) => k == DefinitionKind.Caliber ? "caliber" : "magazine fit";

        /// <summary>
        /// Checks every definition of the list and adds each good one to doc.Definitions, in the list's order. Each
        /// problem names the line and selects context. Path is "definitions", the profile's field.
        /// </summary>
        internal static void Add(PkgDoc doc, List<TubeKitDefinition> list, UnityEngine.Object context, IssueList issues)
        {
            if (list == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int k = 0; k < list.Count; k++)
            {
                var d = list[k];
                string line = "Definition " + (k + 1);
                Issue Err(string message)
                {
                    var i = issues.Error(message, context);
                    i.Path = "definitions";
                    return i;
                }
                if (d == null) { Err(line + " is empty. Fill it in, or remove it."); continue; }
                string id = (d.id ?? "").Trim(), name = (d.displayName ?? "").Trim(), template = (d.template ?? "").Trim(), cid = (d.contentId ?? "").Trim();
                string word = KindWord(d.kind);
                bool ok = true;
                if (id.Length == 0) { Err(line + " has no ID. Set one with letters, digits, and underscores. Items name it as own:<ID>."); ok = false; }
                else if (!TemplateModel.IsId(id)) { Err("The " + word + " ID " + id + " may hold only letters, digits, and underscores. Change it."); ok = false; }
                else if (!ids.Add(id)) { Err("More than one definition has the ID " + id + ". Give each one a unique ID."); ok = false; }
                if (name.Length == 0) { Err("The " + word + " " + (id.Length > 0 ? id : "of " + line.ToLowerInvariant()) + " has no display name. Set the name the game shows."); ok = false; }
                if (template.Length == 0)
                {
                    Err("The " + word + " " + (id.Length > 0 ? id : "of " + line.ToLowerInvariant()) + " has no template. Set the game " + word + " it is made from, such as "
                        + (d.kind == DefinitionKind.Caliber ? "RoundType_9x19mmParabellum" : "RC_Magazine_GPistol_9mm_FullSize") + ".");
                    ok = false;
                }
                if (cid.Length > 0 && (!cid.StartsWith("extref://", StringComparison.Ordinal) || cid.Length <= 9 || cid.IndexOf(' ') >= 0))
                {
                    Err("The content ID " + cid + " of the " + word + " " + id + " must be a full content ID that starts with extref://. Leave it empty for the default.");
                    ok = false;
                }
                if (!ok) continue;
                doc.Definitions.Add(new PkgDefinition
                {
                    Kind = d.kind == DefinitionKind.Caliber ? "caliber" : "magazineFit",
                    Id = id,
                    Name = d.displayName,
                    Template = template,
                    ContentId = cid.Length > 0 ? cid : null,
                });
            }
        }

        /// <summary>
        /// The definitions nothing in the package could use, as warnings in the reader's own sentences, with the profile
        /// to select. Run after the items are in doc.
        /// </summary>
        internal static void Unused(PkgDoc doc, UnityEngine.Object context, IssueList issues)
        {
            foreach (var u in TemplateModel.UnusedDefinitions(doc))
            {
                string s = u.Value;
                var i = issues.Warning(char.ToUpperInvariant(s[0]) + s.Substring(1), context);
                i.Path = "definitions";
            }
        }
    }

    internal static class ProfileLookup
    {
        /// <summary>The prefab asset behind an item's root: the asset itself, the asset a prefab stage edits, or an instance's prefab.</summary>
        internal static GameObject AssetOf(GameObject root)
        {
            if (root == null) return null;
            if (EditorUtility.IsPersistent(root)) return root.transform.root.gameObject;
            var stage = PrefabStageUtility.GetPrefabStage(root);
            if (stage != null && !string.IsNullOrEmpty(stage.assetPath)) return AssetDatabase.LoadAssetAtPath<GameObject>(stage.assetPath);
            string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(root);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>The first profile of the project that lists one of the roots, or null.</summary>
        internal static TubeKitModProfile For(IEnumerable<GameObject> roots)
        {
            var assets = new List<GameObject>();
            foreach (var r in roots)
            {
                var a = AssetOf(r);
                if (a != null) assets.Add(a);
            }
            if (assets.Count == 0) return null;
            foreach (var g in AssetDatabase.FindAssets("t:" + nameof(TubeKitModProfile)))
            {
                var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(AssetDatabase.GUIDToAssetPath(g));
                if (p == null || p.items == null) continue;
                foreach (var a in assets)
                    if (p.items.Contains(a)) return p;
            }
            return null;
        }

        internal static TubeKitModProfile For(GameObject root) => For(new[] { root });
    }
}
