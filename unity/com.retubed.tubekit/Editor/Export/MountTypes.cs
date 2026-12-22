// Format 6: the mount types of the mod's own. They live in the profile's Mount Types list, beside the calibers and
// magazine fits, and become the package's mountType definitions. Attachments (Mounts), mounts (TubeKit Mount), and a
// gun's own rails name one as own:<id>.
//
// - MountTypePass checks the list and puts each good one in the package.
// - MountTypeRefs checks an own:<id> reference against the list, with a fix that declares it.
// - MountPicks gives the search rows: the profile's own first, as own:<id>, then the game's mount types.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class MountTypePass
    {
        /// <summary>The game mount type a new mount type is made from.</summary>
        internal const string DefaultTemplate = "1913Rail";

        /// <summary>
        /// Checks every mount type of the list and adds each good one to doc.Definitions as a mountType definition, after
        /// the calibers and fits. An ID is unique among all the definitions, as the reader has it. Each problem selects
        /// context. Path is "mountTypes", the profile's field.
        /// </summary>
        internal static void Add(PkgDoc doc, List<TubeKitMountType> list, List<TubeKitDefinition> others, UnityEngine.Object context, IssueList issues)
        {
            if (list == null) return;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (others != null)
                foreach (var d in others)
                    if (d != null && TemplateModel.IsId((d.id ?? "").Trim())) ids.Add(d.id.Trim());
            for (int k = 0; k < list.Count; k++)
            {
                var m = list[k];
                string line = "Mount type " + (k + 1);
                Issue Err(string message)
                {
                    var i = issues.Error(message, context);
                    i.Path = "mountTypes";
                    return i;
                }
                if (m == null) { Err(line + " is empty. Fill it in, or remove it."); continue; }
                string id = (m.id ?? "").Trim(), name = (m.displayName ?? "").Trim(), template = (m.template ?? "").Trim(), cid = (m.contentId ?? "").Trim();
                string who = id.Length > 0 ? "The mount type " + id : line;
                bool ok = true;
                if (id.Length == 0) { Err(line + " has no ID. Set one with letters, digits, and underscores. Items name it as own:<ID>."); ok = false; }
                else if (!TemplateModel.IsId(id)) { Err("The mount type ID " + id + " may hold only letters, digits, and underscores. Change it."); ok = false; }
                else if (!ids.Add(id)) { Err("More than one definition or mount type has the ID " + id + ". Give each one a unique ID."); ok = false; }
                if (name.Length == 0) { Err(who + " has no display name. Set the name the game shows."); ok = false; }
                if (template.Length == 0) { Err(who + " has no template. Set the game mount type it is made from, such as " + DefaultTemplate + "."); ok = false; }
                if (cid.Length > 0 && (!cid.StartsWith("extref://", StringComparison.Ordinal) || cid.Length <= 9 || cid.IndexOf(' ') >= 0))
                {
                    Err("The content ID " + cid + " of the mount type " + id + " must be a full content ID that starts with extref://. Leave it empty for the default.");
                    ok = false;
                }
                if (!ok) continue;
                doc.Definitions.Add(new PkgDefinition
                {
                    Kind = "mountType",
                    Id = id,
                    Name = m.displayName,
                    Template = template,
                    ContentId = cid.Length > 0 ? cid : null,
                });
            }
        }
    }

    internal static class MountTypeRefs
    {
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        /// <summary>A mount type reference: a full content ID or own:&lt;id&gt;. False for anything else.</summary>
        internal static bool IsRef(string s, out string ownId)
        {
            ownId = null;
            if (string.IsNullOrEmpty(s)) return false;
            if (s.StartsWith("own:", StringComparison.Ordinal))
            {
                ownId = s.Substring(4);
                return IdChars.IsMatch(ownId);
            }
            return s.StartsWith("extref://", StringComparison.Ordinal) && s.Length > 9 && s.IndexOf(' ') < 0;
        }

        /// <summary>
        /// An own:&lt;id&gt; the mod does not declare: an error that says where it is used, with a fix that adds it to the
        /// profile's Mount Types, made from the game's Picatinny rail. Null when it is declared, or not known.
        /// </summary>
        internal static Issue Check(ItemPass pass, DefinitionSet defs, string ownId, string where, UnityEngine.Object context)
        {
            if (defs == null || defs.HasMountType(ownId)) return null;
            var profile = defs.Context as TubeKitModProfile;
            var i = pass.Error(where + " names the mount type own:" + ownId + ", and the profile has no mount type with the ID " + ownId
                               + ". Add it to the profile's Mount Types, or change the reference.", context);
            if (profile != null)
            {
                i.FixLabel = "Declare Mount Type";
                i.Fix = () => Declare(profile, ownId);
            }
            return i;
        }

        /// <summary>Adds a mount type of the ID to the profile, made from 1913Rail, named as its ID. Nothing when it has one.</summary>
        internal static void Declare(TubeKitModProfile profile, string id)
        {
            if (profile == null || string.IsNullOrEmpty(id)) return;
            ExportFix.Change("Declare Mount Type", profile, () =>
            {
                if (profile.mountTypes == null) profile.mountTypes = new List<TubeKitMountType>();
                foreach (var m in profile.mountTypes) if (m != null && (m.id ?? "").Trim() == id) return;
                profile.mountTypes.Add(new TubeKitMountType { id = id, displayName = ObjectNames.NicifyVariableName(id), template = MountTypePass.DefaultTemplate, contentId = "" });
            });
            AssetDatabase.SaveAssetIfDirty(profile);
        }
    }

    internal static class MountPicks
    {
        /// <summary>The search rows of a mount type field: the profile's own mount types first, as own:&lt;ID&gt;, then the game's, as full content IDs.</summary>
        internal static List<PickRow> Rows(TubeKitModProfile profile)
        {
            var rows = new List<PickRow>();
            if (profile != null && profile.mountTypes != null)
                foreach (var m in profile.mountTypes)
                {
                    string id = m != null ? (m.id ?? "").Trim() : "";
                    if (TemplateModel.IsId(id))
                        rows.Add(new PickRow("own:" + id, string.IsNullOrEmpty(m.displayName) ? "The mod's own" : m.displayName + ", the mod's own"));
                }
            foreach (var id in ContentIdField.Ids(IdKind.Mount))
            {
                if (string.IsNullOrEmpty(id)) continue;
                rows.Add(new PickRow(ContentIdField.ToValue(IdKind.Mount, id), ContentIdField.Label(IdKind.Mount, id) ?? ""));
            }
            return rows;
        }

        internal const string Tip = "Choose one of the mod's own mount types or one of the game's.";
        internal const string NoneTip = "No mount types to choose from. Add one to the profile's Mount Types, or refresh the game content list in the TubeKit window.";
    }
}
