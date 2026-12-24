// A profile's steps from the command line, with no window and no code of the project's own:
//
//   Unity.exe -batchmode -projectPath <project> -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run
//             -tubekitProfile <asset path, file name, mod name, or GUID> -tubekitStep check|export|build|install|zip|test
//             [-tubekitSetup]
//
// Every line goes to Unity's log as "[TubeKit] <line>", without a stack trace, and the last line is the summary:
// "[TubeKit] <step>: ok" or "[TubeKit] <step>: failed at <step>, N errors". Unity exits with 0 when ok, 1 when not, and
// 2 for bad arguments. With -tubekitResult <file> the summary is also added to that file as a line of its own.
//
//   Unity.exe -batchmode -projectPath <project> -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.UseRetubedCopy
//             [-tubekitResult <file>]
//
// moves the project onto the copy of TubeKit for Unity in TubeKit's folder in RETUBED, as the TubeKit window's Use
// RETUBED's Copy does, without its question. The summary is "use-retubed-copy: ok", "use-retubed-copy: ok, already
// RETUBED's copy", or "use-retubed-copy: failed". Unity resolves the packages when it opens the project again.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    public static class TubeKitCommandLine
    {
        const string Prefix = "[TubeKit] ";
        static readonly string[] Steps = { "check", "export", "build", "install", "zip", "test" };
        static string current = "run";
        static string last = "";

        /// <summary>For -executeMethod. Ends Unity with the exit code: 0 ok, 1 failed, 2 bad arguments.</summary>
        public static void Run()
        {
            var old = Application.GetStackTraceLogType(LogType.Log);
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            int code = 1;
            try { code = Execute(Environment.GetCommandLineArgs()); }
            catch (Exception e)
            {
                Say("error: " + e.GetType().Name + ": " + e.Message);
                Say($"{current}: failed at {current}, 1 errors");
                code = 1;
            }
            finally { Application.SetStackTraceLogType(LogType.Log, old); }
            WriteResult();
            EditorApplication.Exit(code);
        }

        /// <summary>For -executeMethod: Use RETUBED's Copy without the question. Ends Unity with 0 when done, 1 when not.</summary>
        public static void UseRetubedCopy()
        {
            var old = Application.GetStackTraceLogType(LogType.Log);
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            int code = 1;
            current = "use-retubed-copy";
            try
            {
                var s = PackageCopy.Read();
                Say("this copy: " + (s.Own ?? "not found") + (s.OwnVersion != null ? " (" + s.OwnVersion + ")" : ""));
                Say("RETUBED's copy: " + (s.Retubed ?? "not found") + (s.RetubedVersion != null ? " (" + s.RetubedVersion + ")" : ""));
                string why = PackageCopy.UseRetubedCopy(false, out bool changed);
                if (why == null)
                {
                    Say(changed ? "use-retubed-copy: ok" : "use-retubed-copy: ok, already RETUBED's copy");
                    code = 0;
                }
                else
                {
                    Say(why);
                    Say("use-retubed-copy: failed");
                }
            }
            catch (Exception e)
            {
                Say("error: " + e.GetType().Name + ": " + e.Message);
                Say("use-retubed-copy: failed");
            }
            finally { Application.SetStackTraceLogType(LogType.Log, old); }
            WriteResult();
            EditorApplication.Exit(code);
        }

        /// <summary>The summary, the last line said, added to the file -tubekitResult names. Never throws.</summary>
        static void WriteResult()
        {
            try
            {
                string file = Arg(Environment.GetCommandLineArgs(), "-tubekitResult");
                if (string.IsNullOrWhiteSpace(file)) return;
                string dir = Path.GetDirectoryName(Path.GetFullPath(file));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(file, last + "\n", new System.Text.UTF8Encoding(false));
            }
            catch (Exception e) { Debug.Log(Prefix + "the result file could not be written: " + e.Message); }
        }

        static int Execute(string[] argv)
        {
            string step = Arg(argv, "-tubekitStep");
            string wanted = Arg(argv, "-tubekitProfile");
            bool setup = Has(argv, "-tubekitSetup");
            if (string.IsNullOrWhiteSpace(step) || Array.IndexOf(Steps, step.Trim().ToLowerInvariant()) < 0)
                return BadArguments(string.IsNullOrWhiteSpace(step) ? "-tubekitStep is missing." : $"-tubekitStep {step} is not a step.");
            step = current = step.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(wanted) && !setup)
                return BadArguments("-tubekitProfile is missing. Give the profile's asset path, file name, mod name, or GUID.");

            if (setup)
            {
                Say("setting up the project");
                ProjectSetup.RunBatch();
                AssetDatabase.Refresh();
            }

            var profile = Find(wanted, out string why);
            if (profile == null) return BadArguments(why);
            Say($"profile: {AssetDatabase.GetAssetPath(profile)} ({profile.modName} {profile.version})");

            if (step == "check") return Check(profile);

            ModStep upTo = step == "export" ? ModStep.Export : step == "build" ? ModStep.Build : step == "install" ? ModStep.Install
                : step == "zip" ? ModStep.Package : ModStep.Test;
            var res = ModBuild.Run(profile, upTo, Say);
            if (upTo == ModStep.Package && !string.IsNullOrEmpty(res.ZipPath)) Say("zip: " + res.ZipPath);
            if (upTo == ModStep.Test)
            {
                Say($"test: {res.TestsPassed} passed, {res.TestsFailed} failed");
                foreach (var pic in res.Pictures) Say("picture: " + pic);
            }
            int errors = res.Issues.CountOf(IssueLevel.Error);
            if (res.Ok)
            {
                Say(step + ": ok");
                return 0;
            }
            Say($"{step}: failed at {Name(res.FailedAt)}, {Math.Max(1, errors)} errors");
            return 1;
        }

        /// <summary>check: the profile's checks and the exporter's, which runs the game's own package checks. Writes nothing.</summary>
        static int Check(TubeKitModProfile profile)
        {
            var issues = new IssueList();
            issues.AddRange(ModBuild.Check(profile));
            var roots = new List<GameObject>();
            foreach (var go in profile.items ?? new List<GameObject>()) if (go != null) roots.Add(go);
            if (roots.Count > 0)
            {
                var built = ItemExporter.Build(roots, new ExportOptions { Source = profile.source ?? "", ConvertedItemsAreMine = profile.convertedItemsAreMine, Profile = profile });
                if (built != null && built.Issues != null) issues.AddRange(built.Issues);
            }
            foreach (var i in issues) Say(i.ToString());
            int errors = issues.CountOf(IssueLevel.Error);
            Say(errors == 0 ? "check: ok" : $"check: failed at check, {errors} errors");
            return errors == 0 ? 0 : 1;
        }

        /// <summary>The profile by asset path, file name, mod name, or GUID. With none asked for, the only one in the project.</summary>
        static TubeKitModProfile Find(string wanted, out string why)
        {
            var all = new List<KeyValuePair<string, TubeKitModProfile>>();
            foreach (var g in AssetDatabase.FindAssets("t:" + nameof(TubeKitModProfile)))
            {
                string path = AssetDatabase.GUIDToAssetPath(g);
                var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(path);
                if (p != null) all.Add(new KeyValuePair<string, TubeKitModProfile>(path, p));
            }
            why = null;
            if (string.IsNullOrWhiteSpace(wanted))
            {
                if (all.Count == 1) return all[0].Value;
                why = all.Count == 0 ? "The project has no mod profile." : $"The project has {all.Count} mod profiles. Give one with -tubekitProfile: {List(all)}.";
                return null;
            }
            string w = wanted.Trim().Replace('\\', '/');
            var hits = new List<KeyValuePair<string, TubeKitModProfile>>();
            foreach (var kv in all)
            {
                string file = Path.GetFileName(kv.Key);
                if (kv.Key.Equals(w, StringComparison.OrdinalIgnoreCase) || file.Equals(w, StringComparison.OrdinalIgnoreCase)
                    || Path.GetFileNameWithoutExtension(file).Equals(w, StringComparison.OrdinalIgnoreCase)
                    || (kv.Value.modName ?? "").Trim().Equals(w, StringComparison.OrdinalIgnoreCase)
                    || (kv.Value.guid ?? "").Trim().Equals(w, StringComparison.OrdinalIgnoreCase))
                    hits.Add(kv);
            }
            if (hits.Count == 1) return hits[0].Value;
            why = hits.Count == 0
                ? $"No mod profile matches {wanted}." + (all.Count > 0 ? $" The project has {List(all)}." : " The project has none.")
                : $"{hits.Count} mod profiles match {wanted}: {List(hits)}. Give the asset path.";
            return null;
        }

        static string List(List<KeyValuePair<string, TubeKitModProfile>> profiles)
        {
            var paths = new List<string>();
            foreach (var kv in profiles) paths.Add(kv.Key);
            return string.Join(", ", paths);
        }

        static int BadArguments(string what)
        {
            Say(what);
            Say("Valid steps: " + string.Join(", ", Steps) + ". Use: -executeMethod TubeKit.Unity.Editor.TubeKitCommandLine.Run -tubekitProfile <profile> -tubekitStep <step> [-tubekitSetup]");
            Say("arguments: failed, bad arguments");
            return 2;
        }

        static string Name(ModStep s)
        {
            switch (s)
            {
                case ModStep.Export: return "export";
                case ModStep.Build: return "build";
                case ModStep.Install: return "install";
                case ModStep.Package: return "zip";
                default: return "test";
            }
        }

        static string Arg(string[] argv, string name)
        {
            for (int i = 0; i < argv.Length - 1; i++)
                if (argv[i].Equals(name, StringComparison.OrdinalIgnoreCase)) return argv[i + 1];
            return null;
        }

        static bool Has(string[] argv, string name)
        {
            foreach (var a in argv) if (a.Equals(name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static void Say(string text)
        {
            foreach (var line in (text ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                Debug.Log(Prefix + line);
                last = line;
            }
        }
    }
}
