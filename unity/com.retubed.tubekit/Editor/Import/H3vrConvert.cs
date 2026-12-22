// Owner: the Import helper. A first-game mod through TubeKit's converter, then into the project.
//
// The mod's files are untrusted. This file never opens, unpacks, or loads them: it only checks that the path exists,
// names a sibling bundle by its file name, and hands the paths to the converter in a recipe. Two steps, both of the
// converter's own command line:
//
//   1. recipe.json in a new folder under <project>\Temp\TubeKit\, with one source (the mod) and "all" of it
//   2. tubekit.py convert <that folder>\recipe.json --out <that folder>\items [--choices <keep folder>\choices.json]
//      [--sheets <the project's sheets>] [--content <the project's content listing>]: the converter reads and writes the
//      kept choices itself, and the listing decides which game items exist and can be templates
//   3. report.json and HANDWORK.md copied to the keep folder, for the window
//
// The converter checks its own output (its verify step) before it exits 0. The items folder is then imported.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class H3vrConvert
    {
        internal const string TempRoot = "Temp/TubeKit";
        internal const string ChoicesFile = "choices.json", ReportFile = "report.json", HandworkFile = "HANDWORK.md";

        /// <summary>True when the folder holds a template sheet.</summary>
        internal static bool HasSheets(string folder)
        {
            try { return !string.IsNullOrEmpty(folder) && Directory.Exists(folder) && Directory.GetFiles(folder, "*" + TemplateSheet.Suffix).Length > 0; }
            catch (Exception) { return false; }
        }

        /// <summary>
        /// An asset folder and every folder above it, at any depth, such as Assets/A/B/C. A folder that is on disk but
        /// not yet known to the project is imported, not made again. False when one cannot be made, or a file has its name.
        /// </summary>
        internal static bool EnsureAssetFolder(string assetPath)
        {
            string f = (assetPath ?? "").Replace('\\', '/').Trim().TrimEnd('/');
            if (f != "Assets" && !f.StartsWith("Assets/", StringComparison.Ordinal)) return false;
            if (UnityEditor.AssetDatabase.IsValidFolder(f)) return true;
            var parts = f.Split('/');
            string cur = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = cur + "/" + parts[i];
                if (!UnityEditor.AssetDatabase.IsValidFolder(next))
                {
                    string disk = ImportRun.Disk(next);
                    if (File.Exists(disk)) return false;
                    if (Directory.Exists(disk)) UnityEditor.AssetDatabase.ImportAsset(next, UnityEditor.ImportAssetOptions.ForceSynchronousImport);
                    if (!UnityEditor.AssetDatabase.IsValidFolder(next)
                        && string.IsNullOrEmpty(UnityEditor.AssetDatabase.CreateFolder(cur, parts[i]))) return false;
                    // CreateFolder picks another name when the name is taken: that is not the folder asked for
                    if (!UnityEditor.AssetDatabase.IsValidFolder(next)) return false;
                }
                cur = next;
            }
            return true;
        }

        /// <summary>A disk folder: through the project when it is inside Assets, else made on disk. Never throws.</summary>
        internal static bool EnsureDiskFolder(string disk)
        {
            try
            {
                string project = Path.GetFullPath(Path.GetDirectoryName(Path.GetFullPath(Application.dataPath)) ?? "").TrimEnd('\\', '/');
                string full = Path.GetFullPath(disk).TrimEnd('\\', '/');
                string assets = project + Path.DirectorySeparatorChar + "Assets";
                if (full.Equals(assets, StringComparison.OrdinalIgnoreCase) || full.StartsWith(assets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return EnsureAssetFolder(full.Substring(project.Length + 1).Replace('\\', '/'));
                Directory.CreateDirectory(full);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("TubeKit: the folder " + disk + " could not be made: " + e.Message);
                return false;
            }
        }

        /// <summary>A file copied over another, when it exists. Never throws.</summary>
        static void Copy(string from, string to)
        {
            try { if (File.Exists(from)) File.Copy(from, to, true); }
            catch (Exception e) { Debug.LogWarning("TubeKit: " + from + " could not be copied: " + e.Message); }
        }

        internal static ImportResult Run(string modPath, string assetFolder, ImportOptions options, Action<string> onLine)
        {
            var result = new ImportResult();
            options = options ?? new ImportOptions();
            string tmp = null;
            try
            {
                if (!TubeKitSettings.Ready(out string notReady))
                {
                    result.Issues.Error(string.IsNullOrEmpty(notReady) ? "RETUBED or TubeKit's tools are not found. Choose the RETUBED folder in the TubeKit window." : notReady);
                    return result;
                }
                if (ImportRun.CheckAssetFolder(assetFolder, out string badFolder) == null)
                {
                    result.Issues.Error(badFolder);
                    return result;
                }
                if (string.IsNullOrWhiteSpace(modPath))
                {
                    result.Issues.Error("No mod was given. Choose a first-game mod: a zip, a folder, or a bundle file.");
                    return result;
                }
                string full = Path.GetFullPath(modPath.Trim()).TrimEnd('\\', '/');
                bool isDir = Directory.Exists(full);
                if (!isDir && !File.Exists(full))
                {
                    result.Issues.Error(ImportRun.NameOf(full) + " was not found. Choose a first-game mod: a zip, a folder, or a bundle file.");
                    return result;
                }

                string project = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N").Substring(0, 6);
                tmp = Path.Combine(project, TempRoot.Replace('/', Path.DirectorySeparatorChar), "Import " + stamp);
                Directory.CreateDirectory(tmp);
                string recipe = Path.Combine(tmp, "recipe.json");
                string outDir = Path.Combine(tmp, "items");
                File.WriteAllText(recipe, Recipe(full, isDir, options.ModIsMine, options.GrabCopyFrom, options.RailSoundsFrom), new UTF8Encoding(false));
                string keep = (options.KeepFolder ?? "").Trim();
                // made through the project before the converter writes there: a folder in Assets made on disk alone is one
                // the project does not know, and the import could then not make the asset folders around it
                if (keep.Length > 0 && !EnsureDiskFolder(keep)) keep = "";

                var args = new List<string> { "convert", recipe, "--out", outDir };
                if (keep.Length > 0) { args.Add("--choices"); args.Add(Path.Combine(keep, ChoicesFile)); }
                string sheets = (options.SheetsFolder ?? "").Trim();
                if (HasSheets(sheets)) { args.Add("--sheets"); args.Add(sheets); }
                string content = (options.ContentListing ?? "").Trim();
                if (content.Length > 0 && File.Exists(content)) { args.Add("--content"); args.Add(content); }
                var r = ToolRunner.Run(args, tmp, onLine);
                void Keep()
                {
                    if (keep.Length == 0 || !EnsureDiskFolder(keep)) return;
                    Copy(Path.Combine(outDir, ReportFile), Path.Combine(keep, ReportFile));
                    Copy(Path.Combine(outDir, HandworkFile), Path.Combine(keep, HandworkFile));
                }
                if (r == null || !r.Ok)
                {
                    Keep();
                    result.Issues.Error(Failed(r) + " The converter's lines say more.");
                    result.Issues.Info("The converter's files are in " + tmp + ".");
                    return result;
                }
                if (!File.Exists(Path.Combine(outDir, "items.json")))
                {
                    result.Issues.Error("The converter wrote no items.json. The converter's lines say more.");
                    result.Issues.Info("The converter's files are in " + tmp + ".");
                    return result;
                }

                result = ImportRun.Run(outDir, assetFolder, options, ImportRun.NameOf(full));
                Keep();
                if (result.Ok) Remove(tmp);
                else result.Issues.Info("The converted package is in " + outDir + ".");
                return result;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                result.Issues.Error("The import stopped (" + e.GetType().Name + ": " + e.Message.TrimEnd('.') + "). The console has the details.");
                if (tmp != null && Directory.Exists(tmp)) result.Issues.Info("The converter's files are in " + tmp + ".");
                return result;
            }
        }

        /// <summary>
        /// The recipe: one source and all of it. A folder, a zip, or a .deli file is a "mod" source, which the converter
        /// scans for its bundles. Any other file is a bundle: a "files" source with its partner bundle (data and
        /// "late_") when one lies beside it, the data bundle first.
        /// </summary>
        internal static string Recipe(string full, bool isDir, bool own, string grabCopyFrom = null, string railSoundsFrom = null)
        {
            grabCopyFrom = (grabCopyFrom ?? "").Trim();
            railSoundsFrom = (railSoundsFrom ?? "").Trim();
            string name = isDir ? ImportRun.NameOf(full) : Path.GetFileNameWithoutExtension(full);
            if (string.IsNullOrEmpty(name)) name = "H3VR mod";
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": \"tubekit.recipe\",\n  \"version\": 1,\n  \"name\": ").Append(Str(name)).Append(",\n");
            sb.Append("  \"sources\": [\n    { \"id\": \"mod\", ");
            string ext = isDir ? "" : Path.GetExtension(full).ToLowerInvariant();
            if (isDir || ext == ".zip" || ext == ".deli" || ext == ".h3mod" || ext == ".hotmod")
                sb.Append("\"mod\": ").Append(Str(Slash(full)));
            else
            {
                var files = new List<string>();
                string dir = Path.GetDirectoryName(full), file = Path.GetFileName(full);
                bool late = file.StartsWith("late_", StringComparison.OrdinalIgnoreCase);
                string partner = Path.Combine(dir, late ? file.Substring(5) : "late_" + file);
                bool hasPartner = (!late || file.Length > 5) && File.Exists(partner);
                if (late && hasPartner) files.Add(partner);
                files.Add(full);
                if (!late && hasPartner) files.Add(partner);
                sb.Append("\"files\": [");
                for (int i = 0; i < files.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Str(Slash(files[i])));
                sb.Append("]");
            }
            sb.Append(", \"own\": ").Append(own ? "true" : "false").Append(" }\n  ],\n");
            // the converter's defaults: one grab point named Grip on the item's top node, copying that game item's
            // first hold, and the rail clicks of an attachment (python\tubekit_py\convert.py)
            if (grabCopyFrom.Length > 0 || railSoundsFrom.Length > 0)
            {
                sb.Append("  \"defaults\": {");
                bool first = true;
                if (grabCopyFrom.Length > 0)
                {
                    sb.Append(" \"grab\": { \"copyFrom\": ").Append(Str(grabCopyFrom)).Append(", \"copyPoint\": null }");
                    first = false;
                }
                if (railSoundsFrom.Length > 0) sb.Append(first ? " " : ", ").Append("\"railSoundsFrom\": ").Append(Str(railSoundsFrom));
                sb.Append(" },\n");
            }
            // the converter keeps its choices for rounds, magazines, and guns here, and keeps the entries edited in it
            sb.Append("  \"choices\": ").Append(Str(ChoicesFile)).Append(",\n");
            sb.Append("  \"all\": [ { \"source\": \"mod\" } ]\n}\n");
            return sb.ToString();
        }

        static string Slash(string p) => p.Replace('\\', '/');

        /// <summary>A JSON string.</summary>
        internal static string Str(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s)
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

        /// <summary>The converter's exit, in one sentence (python\tubekit_py\cli.py lists the codes).</summary>
        static string Failed(ToolResult r)
        {
            if (r == null) return "The converter could not be started.";
            if (r.StartError != null) return "The converter could not be started (" + r.StartError.TrimEnd('.') + ").";
            if (r.TimedOut) return "The converter took too long and was stopped.";
            switch (r.ExitCode)
            {
                case 1: return "The converter refused the recipe.";
                case 2: return "The converter could not find the mod or a file it names.";
                case 3: return "The conversion failed.";
                case 4: return "The converted files did not pass their check.";
                case 6: return "The converter could not use its output folder.";
                case 7: return "Another program is writing the converter's output folder.";
                case 8: return "There is not enough free disk space for the conversion.";
                default: return "The converter stopped with exit code " + r.ExitCode.ToString(CultureInfo.InvariantCulture) + ".";
            }
        }

        static void Remove(string tmp)
        {
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); }
            catch (Exception) { }
        }
    }
}
