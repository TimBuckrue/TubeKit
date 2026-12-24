// This copy of TubeKit for Unity: where its scripts are, the code templates beside them, and how it stands against the
// copy in TubeKit's folder in RETUBED, the one a project made by New Unity Project.cmd names and the only one that
// follows TubeKit's updates. The checklist's rows about the package, and Use RETUBED's Copy.
//
// The templates are read from the folder of the scripts that run, wherever Unity found them: a package named by the
// manifest, a package under Packages, or a copy under Assets. Never from another copy, so two versions never mix.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>A checklist row about the package: its mark, its text, and whether Use RETUBED's Copy goes beside it.</summary>
    internal sealed class CopyRow
    {
        internal Mark Mark;
        internal string Text;
        internal bool Button;
    }

    /// <summary>Where the copies of TubeKit for Unity are, read from the disk and the asset database.</summary>
    internal sealed class CopyState
    {
        internal string Project = "";
        /// <summary>The running copy's folder, the one with package.json, or null when it was not found.</summary>
        internal string Own;
        /// <summary>The running copy's Editor assembly definition, as an asset path such as Packages/com.retubed.tubekit/Editor/TubeKit.Unity.Editor.asmdef.</summary>
        internal string OwnAsset;
        internal string OwnVersion;
        internal bool OwnHasPackageJson;
        /// <summary>The chosen RETUBED folder, empty when none.</summary>
        internal string RetubedFolder = "";
        /// <summary>The copy in TubeKit's folder in RETUBED, or null when RETUBED has no TubeKit.</summary>
        internal string Retubed;
        internal string RetubedVersion;
        /// <summary>tubekit.py of TubeKit installed in RETUBED, the tool Use RETUBED's Copy runs.</summary>
        internal string RetubedScript;
        /// <summary>Every copy Unity imports in this project, the running one first.</summary>
        internal List<string> Copies = new List<string>();
        /// <summary>The templates the running copy lacks, of all nine.</summary>
        internal List<string> Missing = new List<string>();
        /// <summary>A script of the running copy has another GUID than the same script of RETUBED's copy.</summary>
        internal bool IdsDiffer;
    }

    internal static class PackageCopy
    {
        internal const string PackageName = "com.retubed.tubekit";
        internal const string EditorAssembly = "TubeKit.Unity.Editor";
        internal const string ButtonLabel = "Use RETUBED's Copy";
        internal const string DialogTitle = "Use RETUBED's copy of TubeKit for Unity";
        internal const string NoOwnFolder = "TubeKit for Unity's own folder was not found. Close Unity and open the project again.";

        /// <summary>Every template of the generated code, in Editor\Profile\Templates.</summary>
        internal static readonly string[] AllTemplates =
        {
            ModSource.PluginTemplate, ModSource.SuiteTemplate, ModSource.GunsTemplate, ModSource.HandsTemplate, ModSource.LevelsTemplate,
            ModSource.ButtonsTemplate, ModSource.GlovesTemplate, ModSource.SkinsTemplate, ModSource.GamePartsTemplate,
            ModSource.HubTemplate,
        };

        /// <summary>
        /// The templates a mod with these parts needs: the plugin and the items suite always, and each part's own only when
        /// the mod has the part, as ModBuild writes a part's file only then (ModSource.PartsOf).
        /// </summary>
        internal static List<string> Needed(ICollection<string> parts)
        {
            var list = new List<string> { ModSource.PluginTemplate, ModSource.SuiteTemplate };
            void Part(string part, string template) { if (parts != null && parts.Contains(part)) list.Add(template); }
            Part(ModSource.Guns, ModSource.GunsTemplate);
            Part(ModSource.Hands, ModSource.HandsTemplate);
            Part(ModSource.Levels, ModSource.LevelsTemplate);
            Part(ModSource.Buttons, ModSource.ButtonsTemplate);
            Part(ModSource.Gloves, ModSource.GlovesTemplate);
            Part(ModSource.Skins, ModSource.SkinsTemplate);
            Part(ModSource.GameParts, ModSource.GamePartsTemplate);
            Part(ModSource.Hub, ModSource.HubTemplate);
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the running copy
        /// <summary>The running Editor assembly's definition as an asset path, or null.</summary>
        internal static string OwnAsset
        {
            get
            {
                try
                {
                    string a = CompilationPipeline.GetAssemblyDefinitionFilePathFromAssemblyName(EditorAssembly);
                    return string.IsNullOrEmpty(a) ? null : a.Replace('\\', '/');
                }
                catch (Exception) { return null; }
            }
        }

        /// <summary>The running copy's folder on disk (the parent of its Editor folder), or null.</summary>
        internal static string OwnFolder
        {
            get
            {
                string a = OwnAsset;
                return a == null ? null : RootOfAsmdef(Physical(a));
            }
        }

        /// <summary>An asset path on disk: a package's path through Unity's own mapping, an Assets path from the project's folder.</summary>
        internal static string Physical(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string p = null;
            try { p = FileUtil.GetPhysicalPath(assetPath); }
            catch (Exception) { p = null; }
            if (string.IsNullOrEmpty(p)) p = assetPath;
            try { return Path.GetFullPath(Path.IsPathRooted(p) ? p : Path.Combine(TubeKitSettings.ProjectFolder, p)); }
            catch (Exception) { return null; }
        }

        /// <summary>The copy's folder from its Editor assembly definition's path: two folders up. Null for null.</summary>
        internal static string RootOfAsmdef(string asmdefPath)
        {
            if (string.IsNullOrEmpty(asmdefPath)) return null;
            string editor = Path.GetDirectoryName(asmdefPath);
            return string.IsNullOrEmpty(editor) ? null : Path.GetDirectoryName(editor);
        }

        internal static string TemplatesIn(string copy) => Path.Combine(copy, "Editor", "Profile", "Templates");

        /// <summary>The running copy's templates folder on disk, or null when the copy was not found.</summary>
        internal static string TemplatesFolder
        {
            get
            {
                string own = OwnFolder;
                return own == null ? null : TemplatesIn(own);
            }
        }

        /// <summary>
        /// A template's text from the running copy, or null when it is missing: the file in its folder on disk, then the
        /// asset Unity imported at the same place. Never from another copy.
        /// </summary>
        internal static string Template(string name)
        {
            string asset = OwnAsset;
            if (asset == null) return null;
            string root = RootOfAsmdef(Physical(asset));
            string text = root == null ? null : ReadTemplate(TemplatesIn(root), name);
            if (text != null) return text;
            string folder = asset.Substring(0, asset.LastIndexOf('/') + 1) + "Profile/Templates/";
            try
            {
                var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + name);
                return ta != null ? ta.text : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>A template's text from a templates folder on disk, or null.</summary>
        internal static string ReadTemplate(string folder, string name)
        {
            try
            {
                string p = Path.Combine(folder ?? "", name);
                return File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : null;
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ the build's message
        /// <summary>The build's error for a template the running copy lacks, with the one thing to do.</summary>
        internal static string MissingMessage(string name)
        {
            string own = OwnFolder;
            if (own == null) return NoOwnFolder;
            string retubed = RetubedCopy(TubeKitSettings.RetubedFolder, out _);
            return MissingMessage(name, TemplatesIn(own), retubed != null && Same(own, retubed));
        }

        /// <summary>The same from its parts: the file, the folder looked in, and whether that is RETUBED's own copy.</summary>
        internal static string MissingMessage(string name, string folder, bool retubedCopy) =>
            $"TubeKit for Unity is missing {name} in {folder}. "
            + (retubedCopy ? "Install TubeKit again on RETUBED's Mods page." : "Press " + ButtonLabel + " in the checklist.");

        // ------------------------------------------------------------------------------------------------ the state
        static CopyState cached;
        static double cachedAt = -100;

        /// <summary>Read again at the next State.</summary>
        internal static void Forget() => cachedAt = -100;

        /// <summary>The copies as they are now, read at most every ten seconds. Never throws.</summary>
        internal static CopyState State
        {
            get
            {
                double now = EditorApplication.timeSinceStartup;
                if (cached == null || now - cachedAt > 10.0)
                {
                    cached = Ui.Try(Read, new CopyState());
                    cachedAt = now;
                }
                return cached;
            }
        }

        /// <summary>The copies read now.</summary>
        internal static CopyState Read()
        {
            var s = new CopyState { Project = TubeKitSettings.ProjectFolder, RetubedFolder = TubeKitSettings.RetubedFolder ?? "" };
            s.OwnAsset = OwnAsset;
            s.Own = s.OwnAsset == null ? null : RootOfAsmdef(Physical(s.OwnAsset));
            if (s.Own != null)
            {
                s.Copies.Add(s.Own);
                s.OwnHasPackageJson = IsPackage(s.Own);
                s.OwnVersion = VersionOf(s.Own) ?? ProducerVersion;
                foreach (var t in AllTemplates) if (Template(t) == null) s.Missing.Add(t);
            }
            foreach (var g in AssetDatabase.FindAssets(EditorAssembly + " t:AssemblyDefinitionAsset"))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                if (!string.Equals(Path.GetFileName(path), EditorAssembly + ".asmdef", StringComparison.OrdinalIgnoreCase)) continue;
                string root = RootOfAsmdef(Physical(path));
                if (root != null && !s.Copies.Exists(c => Same(c, root))) s.Copies.Add(root);
            }
            s.Retubed = RetubedCopy(s.RetubedFolder, out s.RetubedScript);
            s.RetubedVersion = s.Retubed == null ? null : VersionOf(s.Retubed);
            s.IdsDiffer = s.Own != null && s.Retubed != null && !Same(s.Own, s.Retubed) && IdsDiffer(s.Own, s.Retubed);
            return s;
        }

        /// <summary>The version this code was made as, from the exporter's producer name.</summary>
        internal static string ProducerVersion
        {
            get
            {
                var m = Regex.Match(ItemExporter.Producer, @"(\d+\.\d+\.\d+)$");
                return m.Success ? m.Groups[1].Value : null;
            }
        }

        /// <summary>The copy in TubeKit's folder in a RETUBED folder, beside the tubekit.py RETUBED's TubeKit has, or null.</summary>
        internal static string RetubedCopy(string retubedFolder, out string script)
        {
            script = null;
            try
            {
                script = TubeKitSettings.InstalledScript(retubedFolder);
                if (script == null) return null;
                string copy = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(script), "..", "unity", PackageName));
                return IsPackage(copy) ? copy : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>True when the folder's package.json names com.retubed.tubekit.</summary>
        internal static bool IsPackage(string folder)
        {
            try
            {
                string p = Path.Combine(folder ?? "", "package.json");
                if (!File.Exists(p)) return false;
                var doc = PackageJson.Parse(File.ReadAllText(p, Encoding.UTF8));
                var n = doc.Kind == JKind.Object ? doc.Get("name") : null;
                return n != null && n.Kind == JKind.String && n.String == PackageName;
            }
            catch (Exception) { return false; }
        }

        /// <summary>The version a copy's package.json says, or null.</summary>
        internal static string VersionOf(string folder)
        {
            try
            {
                string p = Path.Combine(folder ?? "", "package.json");
                if (!File.Exists(p)) return null;
                var doc = PackageJson.Parse(File.ReadAllText(p, Encoding.UTF8));
                var v = doc.Kind == JKind.Object ? doc.Get("version") : null;
                return v != null && v.Kind == JKind.String && v.String.Trim().Length > 0 ? v.String.Trim() : null;
            }
            catch (Exception) { return null; }
        }

        static readonly Regex GuidRx = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);

        /// <summary>
        /// True when a script both copies have carries another GUID in one of them. Unity gives a copy new GUIDs when it
        /// meets a second copy with the same ones: the prefabs of that project then name the new GUIDs, which the other
        /// copy does not have.
        /// </summary>
        internal static bool IdsDiffer(string a, string b)
        {
            try
            {
                foreach (var sub in new[] { "Editor", "Runtime" })
                {
                    string root = Path.Combine(b, sub);
                    if (!Directory.Exists(root)) continue;
                    foreach (var meta in Directory.GetFiles(root, "*.cs.meta", SearchOption.AllDirectories))
                    {
                        string rel = meta.Substring(b.Length).TrimStart('\\', '/');
                        string other = Path.Combine(a, rel);
                        if (!File.Exists(other)) continue;
                        string g1 = GuidOf(meta), g2 = GuidOf(other);
                        if (g1 != null && g2 != null && !string.Equals(g1, g2, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch (Exception) { }
            return false;
        }

        static string GuidOf(string metaFile)
        {
            var m = GuidRx.Match(File.ReadAllText(metaFile, Encoding.UTF8));
            return m.Success ? m.Groups[1].Value : null;
        }

        internal static bool Same(string a, string b)
        {
            if (a == null || b == null) return false;
            try { return string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }

        static bool Inside(string path, string folder)
        {
            if (path == null || folder == null) return false;
            string p = Path.GetFullPath(path).TrimEnd('\\', '/') + "\\", f = Path.GetFullPath(folder).TrimEnd('\\', '/') + "\\";
            return p.StartsWith(f, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>-1, 0, or 1 as version a is older, the same, or newer than b. 0 when either cannot be read.</summary>
        internal static int Compare(string a, string b)
        {
            if (!Version.TryParse(a ?? "", out var va) || !Version.TryParse(b ?? "", out var vb)) return 0;
            return va.CompareTo(vb) < 0 ? -1 : va.CompareTo(vb) > 0 ? 1 : 0;
        }

        // ------------------------------------------------------------------------------------------------ the rows
        /// <summary>
        /// The old copy Use RETUBED's Copy sends to the Recycle Bin: the running copy when it sits under Assets or
        /// Packages in the project, with its package.json. Null when only the manifest's line changes (a package named by
        /// the manifest, from another folder or from Unity's package cache, which TubeKit never touches).
        /// </summary>
        internal static string OldCopy(CopyState s)
        {
            if (s == null || s.Own == null || s.Project.Length == 0) return null;
            if (Inside(s.Own, Path.Combine(s.Project, "Library"))) return null;
            bool inAssets = Inside(s.Own, Path.Combine(s.Project, "Assets"));
            bool embedded = Same(Path.GetDirectoryName(s.Own), Path.Combine(s.Project, "Packages"));
            return inAssets || embedded ? s.Own : null;
        }

        /// <summary>Why Use RETUBED's Copy cannot run, as words for the end of a row starting with a space, or null when it can.</summary>
        internal static string CannotSwitch(CopyState s)
        {
            if (s == null || s.Own == null) return " " + NoOwnFolder;
            if (s.Copies.Count > 1) return " Delete the other copies first.";
            if (s.RetubedFolder.Length == 0) return " Choose the RETUBED folder, then press " + ButtonLabel + " here.";
            if (s.Retubed == null) return " Install TubeKit on RETUBED's Mods page, then press " + ButtonLabel + " here.";
            if (Compare(s.RetubedVersion, s.OwnVersion) < 0) return " Update TubeKit on RETUBED's Mods page.";
            if (s.IdsDiffer)
                return " Your items use this copy's own script IDs, so it stays."
                       + (s.Missing.Count > 0 ? $" Copy the missing files from {TemplatesIn(s.Retubed)} into {TemplatesIn(s.Own)}." : "");
            bool underProject = Inside(s.Own, Path.Combine(s.Project, "Assets")) || Same(Path.GetDirectoryName(s.Own), Path.Combine(s.Project, "Packages"));
            if (underProject && !s.OwnHasPackageJson)
                return $" Its folder has no package.json. Delete {s.Own}, then add RETUBED's copy in Window > Package Manager with Install package from disk.";
            return null;
        }

        /// <summary>The checklist's rows about the package, only for what is wrong. Empty when all is well.</summary>
        internal static List<CopyRow> Rows(CopyState s)
        {
            var rows = new List<CopyRow>();
            if (s == null) return rows;
            if (s.Own == null)
            {
                rows.Add(new CopyRow { Mark = Mark.Error, Text = NoOwnFolder });
                return rows;
            }
            if (s.Copies.Count > 1)
            {
                rows.Add(new CopyRow { Mark = Mark.Error, Text = TwoCopiesLine(s.Copies, Keep(s)) });
                return rows;
            }
            bool isRetubed = s.Retubed != null && Same(s.Own, s.Retubed);
            if (s.Missing.Count > 0)
            {
                string text = $"TubeKit for Unity in this project is missing {Join(s.Missing)}.";
                if (isRetubed) rows.Add(new CopyRow { Mark = Mark.Error, Text = text + " Install TubeKit again on RETUBED's Mods page." });
                else
                {
                    string why = CannotSwitch(s);
                    rows.Add(new CopyRow { Mark = Mark.Error, Text = text + (why ?? ""), Button = why == null });
                }
                return rows;
            }
            if (!isRetubed && s.Retubed != null && s.OwnVersion != null && s.RetubedVersion != null && s.OwnVersion != s.RetubedVersion)
            {
                string why = CannotSwitch(s);
                rows.Add(new CopyRow { Mark = Mark.Warning, Text = VersionLine(s.OwnVersion, s.RetubedVersion) + (why ?? ""), Button = why == null });
            }
            return rows;
        }

        internal static string VersionLine(string project, string retubed) =>
            $"TubeKit for Unity in this project is {project}. TubeKit in RETUBED is {retubed}.";

        /// <summary>The copy to keep of several: RETUBED's when it is one of them, else the running one.</summary>
        internal static string Keep(CopyState s)
        {
            foreach (var c in s.Copies) if (s.Retubed != null && Same(c, s.Retubed)) return c;
            return s.Own ?? (s.Copies.Count > 0 ? s.Copies[0] : null);
        }

        internal static string TwoCopiesLine(IList<string> copies, string keep)
        {
            var others = new List<string>();
            foreach (var c in copies) if (!Same(c, keep)) others.Add(c);
            if (copies.Count == 2 && others.Count == 1)
                return $"Two copies of TubeKit for Unity are in this project, in {keep} and {others[0]}. Delete the one in {others[0]}.";
            var all = new List<string> { keep };
            all.AddRange(others);
            return $"{copies.Count} copies of TubeKit for Unity are in this project, in {Join(all)}. Keep the one in {keep} and delete the others.";
        }

        /// <summary>a, a and b, or a, b, and c.</summary>
        internal static string Join(IList<string> items)
        {
            if (items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            if (items.Count == 2) return items[0] + " and " + items[1];
            return string.Join(", ", new List<string>(items).GetRange(0, items.Count - 1)) + ", and " + items[items.Count - 1];
        }

        /// <summary>The question before the switch.</summary>
        internal static string DialogText(string oldCopy, string own, string retubedVersion) =>
            (oldCopy != null
                ? $"The copy in {oldCopy} goes to the Recycle Bin. This project then uses TubeKit for Unity {retubedVersion} from RETUBED"
                : $"This project then uses TubeKit for Unity {retubedVersion} from RETUBED instead of the one in {own}")
            + " and follows its updates. Your mods and items stay as they are.";

        // ------------------------------------------------------------------------------------------------ the switch
        /// <summary>
        /// Moves the project onto RETUBED's copy: tubekit.py unity-use of TubeKit installed in RETUBED writes TubeKit's
        /// line in Packages\manifest.json, the file: reference unity-new writes, then sends the old copy under Assets or
        /// Packages to the Recycle Bin. Interactive: asks first, then has Unity resolve its packages and refresh. Returns
        /// null when done, "" when cancelled, else why not. changed is false when the project already used RETUBED's copy.
        /// </summary>
        internal static string UseRetubedCopy(bool interactive, out bool changed)
        {
            changed = false;
            var s = Read();
            Forget();
            if (s.Own != null && s.Retubed != null && Same(s.Own, s.Retubed)) return null;
            string why = CannotSwitch(s);
            if (why != null) return why.Trim();
            string old = OldCopy(s);
            if (interactive && !EditorUtility.DisplayDialog(DialogTitle, DialogText(old, s.Own, s.RetubedVersion), ButtonLabel, "Cancel")) return "";
            var args = new List<string> { "unity-use", s.Project, "--package", s.Retubed };
            if (old != null) { args.Add("--old"); args.Add(old); }
            var res = ToolRunner.Run(args, s.Project, null, 120, s.RetubedScript);
            if (!res.Ok)
            {
                if (res.StartError != null) return res.StartError;
                if (res.TimedOut) return "TubeKit's tools took too long and were stopped.";
                string last = LastLine(res.Output);
                return last.Length > 0 ? last : "TubeKit's tools failed with exit code " + res.ExitCode.ToString(CultureInfo.InvariantCulture) + ".";
            }
            changed = true;
            if (interactive)
            {
                UnityEditor.PackageManager.Client.Resolve();
                AssetDatabase.Refresh();
            }
            return null;
        }

        static string LastLine(string output)
        {
            var lines = (output ?? "").Replace("\r\n", "\n").Trim().Split('\n');
            return lines.Length == 0 ? "" : lines[lines.Length - 1].Trim();
        }
    }
}
