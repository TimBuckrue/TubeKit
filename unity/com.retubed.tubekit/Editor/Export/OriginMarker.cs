// The converter's origin marker, carried into an exported package. Same format as python\tubekit_py\origin.py:
// format, version, producer, shippable, sources, and reason. TubeKit's packager refuses a zip that holds a folder whose
// marker says "shippable": false. The marker names no local path.
using System;
using System.Collections.Generic;
using System.Text;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class OriginMarker
    {
        internal const string FileName = "tubekit.origin.json";
        const string NotOwnReason = "It holds content converted from {0}, which is not the mod author's own. Convert it on each player's PC at first start. Never put it in a mod's zip or a repository.";
        const string MineReason = "The mod's profile says the converted items are the author's own work, so every source is marked as the author's own.";

        sealed class Source
        {
            internal string Id, Kind, What;
            internal bool Own;
        }

        /// <summary>An item that came from a converted package, with the record the importer kept.</summary>
        internal sealed class Entry
        {
            internal string ItemId;
            internal GameObject Root;
            internal TubeKitImportRecord Record;
        }

        /// <summary>
        /// Adds the marker to build when any entry's record is not shippable, with one warning that says what it means.
        /// Writes nothing when every record is shippable.
        /// </summary>
        internal static void Add(PackageBuild build, List<Entry> entries, bool convertedItemsAreMine, IssueList issues)
        {
            var notShippable = new List<Entry>();
            foreach (var e in entries) if (e.Record != null && !e.Record.shippable) notShippable.Add(e);
            if (notShippable.Count == 0) return;

            var sources = new List<Source>();
            var ids = new List<string>();
            foreach (var e in notShippable)
            {
                if (!ids.Contains(e.ItemId)) ids.Add(e.ItemId);
                var list = Read(e.Record);
                foreach (var s in list)
                    if (!sources.Exists(x => x.Id == s.Id && x.What == s.What)) sources.Add(s);
            }

            bool firstGame = false;
            if (convertedItemsAreMine)
                foreach (var s in sources)
                {
                    if (s.Kind == "h3vr") firstGame = true;
                    else s.Own = true;
                }
            bool shippable = convertedItemsAreMine && !firstGame && sources.Count > 0;
            string reason;
            if (shippable) reason = MineReason;
            else
            {
                var whats = new List<string>();
                foreach (var s in sources) if (!s.Own && !whats.Contains(s.What)) whats.Add(s.What);
                if (whats.Count == 0) whats.Add("an unmarked source");
                reason = string.Format(NotOwnReason, string.Join(", ", whats));
            }

            var sb = new StringBuilder();
            sb.Append("{\n");
            sb.Append("  \"format\": \"tubekit.origin\",\n");
            sb.Append("  \"version\": 1,\n");
            sb.Append("  \"producer\": ").Append(ExportText.Json(ItemExporter.Producer)).Append(",\n");
            sb.Append("  \"shippable\": ").Append(shippable ? "true" : "false").Append(",\n");
            sb.Append("  \"sources\": [");
            for (int i = 0; i < sources.Count; i++)
            {
                var s = sources[i];
                sb.Append(i == 0 ? "\n" : ",\n");
                sb.Append("    { \"id\": ").Append(ExportText.Json(s.Id))
                  .Append(", \"kind\": ").Append(ExportText.Json(s.Kind))
                  .Append(", \"own\": ").Append(s.Own ? "true" : "false")
                  .Append(", \"what\": ").Append(ExportText.Json(s.What)).Append(" }");
            }
            sb.Append(sources.Count > 0 ? "\n  ],\n" : "],\n");
            sb.Append("  \"reason\": ").Append(ExportText.Json(reason)).Append("\n");
            sb.Append("}\n");
            build.AddFile(FileName, new UTF8Encoding(false).GetBytes(sb.ToString()));

            string who = ExportText.List(ids);
            string them = ids.Count == 1 ? "It" : "They";
            UnityEngine.Object context = notShippable[0].Record;
            if (shippable)
                issues.Warning(who + " came from a converted mod that was not marked as yours. The profile says the converted items are your own work, so the package's origin marker lets the zip ship. Turn that setting off if they are not.", context);
            else if (convertedItemsAreMine)
                issues.Warning(who + (ids.Count == 1 ? " holds" : " hold") + " content from the first game's own files, which is never yours to ship. The package's origin marker stops TubeKit's packager from making the zip. Convert them on each player's PC instead.", context);
            else
                issues.Warning(who + " came from a converted mod that is not marked as yours. The package's origin marker stops TubeKit's packager from making the zip. " + them
                               + " must be converted on each player's PC. If they are your own work, turn on Converted Items Are Mine in the profile.", context);
        }

        /// <summary>the sources of a record's marker, or one unmarked source when it has none that can be read</summary>
        static List<Source> Read(TubeKitImportRecord record)
        {
            var list = new List<Source>();
            string json = record.originJson ?? "";
            if (json.Trim().Length > 0)
            {
                try
                {
                    var root = PackageJson.Parse(json);
                    var arr = root != null && root.Kind == JKind.Object ? root.Get("sources") : null;
                    if (arr != null && arr.Kind == JKind.Array)
                        foreach (var v in arr.Items)
                        {
                            if (v == null || v.Kind != JKind.Object) continue;
                            string id = Text(v, "id");
                            if (string.IsNullOrEmpty(id)) continue;
                            string kind = Text(v, "kind") ?? "bundle";
                            var own = v.Get("own");
                            list.Add(new Source
                            {
                                Id = id,
                                Kind = kind,
                                What = Text(v, "what") ?? id,
                                Own = own != null && own.Kind == JKind.Bool && own.Bool && kind != "h3vr",
                            });
                        }
                }
                catch (Exception) { list.Clear(); }
            }
            if (list.Count == 0)
            {
                string what = (record.source ?? "").Trim();
                list.Add(new Source { Id = "import", Kind = "bundle", Own = false, What = what.Length > 0 ? what : "a converted package" });
            }
            return list;
        }

        static string Text(JValue o, string key)
        {
            var v = o.Get(key);
            return v != null && v.Kind == JKind.String ? v.String : null;
        }
    }
}
