// What Batch.GunsInGame and Batch.UnityModsInGame share: scratch mods made in the editor as TubeKit 4 Weenies' pages
// make them, the window's own checks on each, Test in Game as the window runs it, the PASS lines the pages list, one
// result line per check, and the project put back as it was. Developer only. It starts the game.
//
// For each scratch mod:
//   1. TubeKit Version as the checks ask: each warning on it that has a Set TubeKit Version button is fixed with that
//      button, as a reader presses it. -tkTubeKitVersion <version> sets it instead, and the warnings on it are then
//      printed as expected, not counted.
//   2. The window's own checks before Test in Game (TubeKitWindow.RunStep): the profile's, each item's, and the scene
//      copies', then the export's (ModBuild.Prepare). Each issue is a line, any error or warning fails the run, and an
//      error stops the mod's test, as the window does.
//   3. RETUBED's TubeKit.dll (TUBEKIT_RETUBED) must be the version the mod asks or newer, or BepInEx would not load it.
//   4. Test in Game (ModBuild.Run with ModStep.Test, waited for): one line per check, PASS or FAIL with its detail.
//   5. Each PASS line the pages list (the ```text blocks of a page, or of one of its sections) must be one of the test's
//      PASS lines, word for word up to its detail.
// Every line goes to the log as "[TubeKitTests] <name>: ..." and to <file>.txt in the out folder (-tkOut), with each
// test's results, pictures, and output in <file>\<mod>. The scratch folders, the build folders, and TubeKitBuild when
// the run made it are deleted at the end, unless -tkKeep. -tkRepo names the repository's folder when the project is not
// two folders under it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal sealed class InGameRun
    {
        readonly string name, file;
        readonly List<string> lines = new List<string>();
        readonly List<string> assetFolders = new List<string>(), diskFolders = new List<string>(), builds = new List<string>();
        readonly string buildRoot = Path.Combine(Ctx.ProjectFolder, ModBuild.BuildRoot);
        readonly bool rootWas;
        internal bool Ok = true;

        /// <summary>name: the batch entry's, for the log. file: the result file's name without .txt, and its folder's</summary>
        internal InGameRun(string name, string file)
        {
            this.name = name;
            this.file = file;
            rootWas = Directory.Exists(buildRoot);
        }

        internal void Say(string line)
        {
            lines.Add(line);
            Debug.Log("[TubeKitTests] " + name + ": " + line);
        }

        internal void Fail(string line)
        {
            Ok = false;
            Say("FAIL " + line);
        }

        /// <summary>an asset folder of the run, made empty: a folder left by a run that was stopped is the run's own</summary>
        internal string AssetFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                Say("note: " + folder + " was left by an earlier run and is made again");
                CloseScenesIn(folder);
                AssetDatabase.DeleteAsset(folder);
            }
            Starters.EnsureFolder(folder);
            assetFolders.Add(folder);
            return folder;
        }

        /// <summary>a folder of the run outside Assets, from the project's folder, made empty</summary>
        internal string DiskFolder(string relative)
        {
            string full = Path.Combine(Ctx.ProjectFolder, relative);
            if (Directory.Exists(full)) Directory.Delete(full, true);
            Directory.CreateDirectory(full);
            diskFolders.Add(full);
            return full;
        }

        /// <summary>a scratch mod's profile at folder/file.asset, with the fields a reader fills in first</summary>
        internal TubeKitModProfile Profile(string folder, string guid, string modName, string assembly, string description)
        {
            var p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.guid = guid;
            p.modName = modName;
            p.assemblyName = assembly;
            p.version = "1.0.0";
            p.author = "tubekit";
            p.description = description;
            AssetDatabase.CreateAsset(p, folder + "/" + modName + ".asset");
            builds.Add(ModBuild.BuildFolder(p));
            return p;
        }

        // ------------------------------------------------------------------------------------------------ one mod
        /// <summary>
        /// Steps 1 to 5 of the top of this file for one mod: label names it in the lines, pages are (page, section or
        /// null for the whole page) whose PASS lines its test must print
        /// </summary>
        internal void Test(TubeKitModProfile p, string label, params (string page, string section)[] pages)
        {
            try
            {
                string asked = Cli.Get("-tkTubeKitVersion");
                if (!string.IsNullOrEmpty(asked))
                {
                    Say($"{label}: TubeKit Version set to {asked} by -tkTubeKitVersion: the checks' warnings on it are expected");
                    p.tubeKitVersion = asked;
                    Save(p);
                }
                else VersionAsChecksAsk(p, label);

                var seen = new HashSet<string>();
                var issues = new List<Issue>();
                void Add(IEnumerable<Issue> list)
                {
                    foreach (var i in list ?? new IssueList())
                        if (i != null && i.Level != IssueLevel.Info && seen.Add(i.ToString())) issues.Add(i);
                }
                Add(ProfileGui.Check(p));
                foreach (var go in p.items) Add(ItemExporter.Validate(go));
                Add(SceneCopies.Check(p.items));
                var prep = ModBuild.Prepare(p);
                Add(prep.Issues);
                bool Expected(Issue i) => !string.IsNullOrEmpty(asked) && i.Level == IssueLevel.Warning && i.Path == "tubeKitVersion";
                foreach (var i in issues) Say(label + ": " + (Expected(i) ? "check (expected with -tkTubeKitVersion): " : "check: ") + i);
                issues.RemoveAll(Expected);
                int errors = issues.Count(i => i.Level == IssueLevel.Error), warnings = issues.Count(i => i.Level == IssueLevel.Warning);
                Say($"{(errors + warnings == 0 ? "PASS" : "FAIL")} {label}: the checks: {errors} error(s), {warnings} warning(s)");
                Ok &= errors + warnings == 0;
                if (errors > 0 || !prep.Ok)
                {
                    Fail(label + ": Test in Game does not run with an error, as the window refuses it");
                    return;
                }
                if (!KitReads(p.tubeKitVersion, label)) { Ok = false; return; }

                var t0 = DateTime.Now;
                var r = ModBuild.Run(p, ModStep.Test, l => Debug.Log("[tool] " + l));
                foreach (var l in r.TestLines) Say(label + ": " + l);
                Say($"{label}: Test in Game: {(r.Ok ? "ok" : "failed at " + r.FailedAt)}, {r.TestsPassed} passed, {r.TestsFailed} failed, in {Math.Round((DateTime.Now - t0).TotalSeconds)} s");
                if (!r.Ok) foreach (var i in r.Issues.Where(i => i.Level == IssueLevel.Error)) Say(label + ": error: " + i);
                Ok &= r.Ok && r.TestsFailed == 0 && r.TestsPassed > 0;
                if (r.TestLines.Count == 0) Fail(label + ": the test wrote no checks: the tool's lines in the log say why");
                PageLines(r.TestLines, label, pages);
                Keep(r, ModBuild.BuildFolder(p), label);
            }
            catch (Exception e)
            {
                Fail(label + ": " + e);
            }
        }

        static void Save(TubeKitModProfile p)
        {
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
        }

        /// <summary>each warning on TubeKit Version with a Set TubeKit Version button pressed, the newest first, as a reader does</summary>
        void VersionAsChecksAsk(TubeKitModProfile p, string label)
        {
            for (int round = 0; round < 5; round++)
            {
                var all = new IssueList();
                all.AddRange(ProfileGui.Check(p));
                all.AddRange(ModBuild.Prepare(p).Issues);
                var fix = all.Where(i => i.Level == IssueLevel.Warning && i.Path == "tubeKitVersion" && i.Fix != null && i.FixLabel != null)
                             .OrderByDescending(i => Version.TryParse(i.FixLabel.Substring(i.FixLabel.LastIndexOf(' ') + 1), out var v) ? v : new Version(0, 0))
                             .FirstOrDefault();
                if (fix == null) break;
                Say($"{label}: {fix.FixLabel}, as the check asks: {fix.Message}");
                fix.Fix();
                Save(p);
            }
            Say($"{label}: TubeKit Version {p.tubeKitVersion}");
        }

        /// <summary>
        /// whether RETUBED's TubeKit.dll (the newest under its BepInEx plugins) is the version the mod asks for or newer,
        /// else one line that says what to install. True when it cannot be read: the test then says what happened
        /// </summary>
        bool KitReads(string asked, string label)
        {
            string plugins = Path.Combine(TubeKitSettings.RetubedFolder ?? "", "recompdata", "mods", "BepInEx", "plugins");
            string dll = Directory.Exists(plugins)
                ? Directory.GetFiles(plugins, "TubeKit.dll", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault()
                : null;
            if (dll == null) { Say("note: no TubeKit.dll under " + plugins + ", so its version was not compared"); return true; }
            Version have;
            try { have = System.Reflection.AssemblyName.GetAssemblyName(dll).Version; }
            catch (Exception e) { Say("note: the version of " + dll + " could not be read: " + e.Message); return true; }
            if (!Version.TryParse(asked, out var want) || have >= want)
            {
                Say($"{label}: RETUBED's TubeKit is {have.ToString(3)}, the mod asks for {asked} or newer");
                return true;
            }
            Fail($"{label}: RETUBED's TubeKit is {have.ToString(3)} ({dll}), and the mod asks for {asked} or newer, so BepInEx would not load it. "
                 + $"Install a TubeKit numbered {asked} or newer, or run again with -tkTubeKitVersion {have.ToString(3)}");
            return false;
        }

        // ------------------------------------------------------------------------------------------------ the pages
        /// <summary>the repository's folder: -tkRepo, else two folders above the project</summary>
        internal static string Repo()
        {
            string given = Cli.Get("-tkRepo");
            return Path.GetFullPath(!string.IsNullOrEmpty(given) ? given : Path.Combine(Ctx.ProjectFolder, "..", ".."));
        }

        /// <summary>a page of docs\weenies, or null with a failed line</summary>
        internal string Page(string page)
        {
            string path = Path.Combine(Repo(), "docs", "weenies", page);
            if (File.Exists(path)) return File.ReadAllText(path, Encoding.UTF8);
            Fail($"{page}: not found in {Path.GetDirectoryName(path)}. Give -tkRepo <the repository's folder>");
            return null;
        }

        /// <summary>each page's PASS lines among the test's</summary>
        void PageLines(List<string> testLines, string label, (string page, string section)[] pages)
        {
            foreach (var (page, section) in pages)
            {
                string text = Page(page);
                if (text == null) continue;
                var listed = PageText.PassLines(text, section);
                string where = page + (section != null ? ", " + section.TrimStart('#', ' ') + "," : "");
                if (listed.Count == 0) { Fail($"{label}: {where} lists no PASS line"); continue; }
                foreach (var want in listed)
                {
                    bool found = testLines.Any(t => t == want || t.StartsWith(want + ": ", StringComparison.Ordinal));
                    if (!found) Ok = false;
                    Say($"{(found ? "PASS" : "FAIL")} {label}: {where} lists \"{want}\"" + (found ? "" : ", and the test printed no such line"));
                }
            }
        }

        // ------------------------------------------------------------------------------------------------ the end
        /// <summary>the test's results file and pictures, copied into the out folder's file\label</summary>
        void Keep(ModBuildResult r, string build, string label)
        {
            try
            {
                string to = Path.Combine(Cli.OutDir(), file, Files.Safe(label));
                if (Directory.Exists(to)) Directory.Delete(to, true);
                Directory.CreateDirectory(to);
                string from = build != null ? Path.Combine(build, "selftest_out") : null;
                if (from != null && Directory.Exists(from))
                    foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
                        if (f.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                            || f.EndsWith(".log", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                            File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
                File.WriteAllText(Path.Combine(to, "tool_output.txt"), r.Log ?? "", new UTF8Encoding(false));
                Say($"{label}: the test's results, pictures, and output: {to}");
            }
            catch (Exception e) { Say($"note: {label}: the test's files could not be copied: {e.Message}"); }
        }

        /// <summary>everything the run made put away (unless -tkKeep), the last line, and the result file. 0 when it passed</summary>
        internal int Finish()
        {
            if (Cli.Has("-tkKeep")) Say("kept: " + string.Join(", ", assetFolders.Concat(diskFolders).Concat(builds)));
            else PutAway();
            Say(Ok ? "passed" : "failed");
            try
            {
                string dir = Cli.OutDir();
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, file + ".txt"), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
            }
            catch (Exception e) { Debug.LogError(e); }
            return Ok ? 0 : 1;
        }

        static void CloseScenesIn(string folder)
        {
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s.IsValid() && s.path.StartsWith(folder + "/", StringComparison.Ordinal) && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(s, true);
            }
        }

        void PutAway()
        {
            foreach (var folder in assetFolders)
            {
                try
                {
                    CloseScenesIn(folder);
                    if (AssetDatabase.IsValidFolder(folder)) AssetDatabase.DeleteAsset(folder);
                }
                catch (Exception e) { Say("note: " + folder + " could not be deleted: " + e.Message); }
            }
            foreach (var d in diskFolders)
            {
                try { if (Directory.Exists(d)) Directory.Delete(d, true); }
                catch (Exception e) { Say("note: " + d + " could not be deleted: " + e.Message); }
            }
            foreach (var build in builds)
            {
                try
                {
                    // only a build folder of a scratch mod of this run, under the project's TubeKitBuild
                    if (build != null && Directory.Exists(build)
                        && Path.GetFullPath(Path.GetDirectoryName(build)) == Path.GetFullPath(buildRoot))
                        Directory.Delete(build, true);
                }
                catch (Exception e) { Say("note: " + build + " could not be deleted: " + e.Message); }
            }
            // TubeKitBuild itself when this run made it and left it empty
            try { if (!rootWas && Directory.Exists(buildRoot) && !Directory.EnumerateFileSystemEntries(buildRoot).Any()) Directory.Delete(buildRoot); }
            catch (Exception) { }
            AssetDatabase.SaveAssets();
        }
    }

    /// <summary>What TubeKit 4 Weenies' pages say, read from their Markdown</summary>
    internal static class PageText
    {
        static string[] Lines(string page) => (page ?? "").Replace("\r\n", "\n").Split('\n');

        /// <summary>the lines of a section: from its heading line to the next heading of the same level, or every line for null</summary>
        static IEnumerable<string> Section(string page, string section)
        {
            var all = Lines(page);
            if (section == null) return all;
            int at = Array.FindIndex(all, l => l.Trim() == section);
            if (at < 0) return new string[0];
            string level = section.Substring(0, section.IndexOf(' ') + 1);
            var r = new List<string>();
            for (int i = at + 1; i < all.Length && !all[i].StartsWith(level, StringComparison.Ordinal); i++) r.Add(all[i]);
            return r;
        }

        /// <summary>the PASS lines of the ```text blocks of a section ("## Check it worked"), or of the whole page for null</summary>
        internal static List<string> PassLines(string page, string section)
        {
            var r = new List<string>();
            bool inText = false;
            foreach (var raw in Section(page, section))
            {
                string l = raw.Trim();
                if (l.StartsWith("```", StringComparison.Ordinal)) { inText = !inText && l == "```text"; continue; }
                if (inText && l.StartsWith("PASS ", StringComparison.Ordinal)) r.Add(l);
            }
            return r;
        }

        /// <summary>the page's ```csharp blocks in order, each as a reader saves it: without the indent of its fence</summary>
        internal static List<string> CSharpBlocks(string page)
        {
            var r = new List<string>();
            StringBuilder sb = null;
            int indent = 0;
            foreach (var raw in Lines(page))
            {
                string l = raw.TrimStart();
                if (sb == null)
                {
                    if (l == "```csharp") { sb = new StringBuilder(); indent = raw.Length - l.Length; }
                    continue;
                }
                if (l == "```" && raw.Length - l.Length == indent) { r.Add(sb.ToString()); sb = null; continue; }
                sb.Append(raw.Length >= indent && raw.Substring(0, indent).Trim().Length == 0 ? raw.Substring(indent) : raw.TrimStart()).Append('\n');
            }
            return r;
        }
    }
}
