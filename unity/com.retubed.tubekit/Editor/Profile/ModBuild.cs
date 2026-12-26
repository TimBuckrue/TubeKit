// SEAM. Owner: the Toolchain helper. Keep each signature, replace each body.
//
// Where RETUBED and TubeKit's tools are, running the tools, the game's content IDs, and a profile's steps from
// export to a test in the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class TubeKitSettings
    {
        internal const string RetubedVariable = "TUBEKIT_RETUBED", ToolsVariable = "TUBEKIT_TOOLS";
        const string RetubedKey = "TubeKit.RetubedFolder", ToolsKey = "TubeKit.ToolsFolder";
        /// <summary>TubeKit's own folder in RETUBED's plugins, as its zip installs it.</summary>
        internal const string InstalledFolderName = "H3VR2-TubeKit";

        static string projectFolder, packageFolder;
        static bool packageLooked;

        /// <summary>
        /// The RETUBED folder (the one with RETUBED.exe). Kept per user, not in the project. The environment variable
        /// TUBEKIT_RETUBED wins when it is set.
        /// </summary>
        internal static string RetubedFolder
        {
            get
            {
                string env = Variable(RetubedVariable);
                return env != null ? Full(env) : Full(EditorPrefs.GetString(RetubedKey, ""));
            }
            set { EditorPrefs.SetString(RetubedKey, Full(value)); }
        }

        /// <summary>A folder with tubekit.py to use instead of the one found. Empty: none. TUBEKIT_TOOLS wins when it is set.</summary>
        internal static string ToolsOverride
        {
            get
            {
                string env = Variable(ToolsVariable);
                return env != null ? Full(env) : Full(EditorPrefs.GetString(ToolsKey, ""));
            }
            set { EditorPrefs.SetString(ToolsKey, Full(value)); }
        }

        /// <summary>RETUBED's own Python, or null.</summary>
        internal static string PythonExe
        {
            get
            {
                string r = RetubedFolder;
                if (r.Length == 0) return null;
                string p = Path.Combine(r, "app", "python", "python.exe");
                return File.Exists(p) ? p : null;
            }
        }

        /// <summary>
        /// tubekit.py: the override, then a TubeKit repository or installed TubeKit around this package (the package's
        /// real folder, then ..\..\tools: the developer's checkout wins over an installed copy), then TubeKit installed in
        /// RETUBED (plugins\*\tools\tubekit.py beside TubeKit.dll). Or null.
        /// </summary>
        internal static string ToolScript
        {
            get
            {
                string o = ToolsOverride;
                if (o.Length > 0) return ScriptIn(o);
                string pkg = PackageFolder;
                if (pkg != null)
                {
                    string beside = Path.GetFullPath(Path.Combine(pkg, "..", "..", "tools", "tubekit.py"));
                    if (File.Exists(beside)) return beside;
                }
                return InstalledScript(RetubedFolder);
            }
        }

        /// <summary>True when RETUBED, its Python, and TubeKit's tools are found. Else why says what is missing and what to do.</summary>
        internal static bool Ready(out string why)
        {
            string r = RetubedFolder;
            if (r.Length == 0) why = "Choose the RETUBED folder in the TubeKit window.";
            else if (!Directory.Exists(r)) why = $"The RETUBED folder {r} was not found. Choose it again in the TubeKit window.";
            else if (!Directory.Exists(Path.Combine(r, "app"))) why = $"{r} is not a RETUBED folder. Choose the folder with RETUBED.exe in the TubeKit window.";
            else if (PythonExe == null) why = $"RETUBED's Python is missing in {r}. Update RETUBED.";
            else if (ToolScript == null)
                why = ToolsOverride.Length > 0
                    ? $"TubeKit's tools are not in {ToolsOverride}. Choose the folder with tubekit.py, or clear it."
                    : "TubeKit is not installed in RETUBED. Install it on the Mods page.";
            else why = null;
            return why == null;
        }

        static string releaseFrom, releaseBuild;
        static DateTime releaseStamp;

        /// <summary>
        /// The game build the RETUBED folder runs, such as "v200609", from its app\release.json ("game_build"). Null when
        /// the folder or the file is missing or the file does not say. Read again when the file changes.
        /// </summary>
        internal static string GameBuild
        {
            get
            {
                try
                {
                    string r = RetubedFolder;
                    if (r.Length == 0) return null;
                    string p = Path.Combine(r, "app", "release.json");
                    DateTime stamp = File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue;
                    if (p == releaseFrom && stamp == releaseStamp) return releaseBuild;
                    releaseFrom = p;
                    releaseStamp = stamp;
                    releaseBuild = stamp == DateTime.MinValue ? null : BuildIn(File.ReadAllText(p, Encoding.UTF8));
                    return releaseBuild;
                }
                catch (Exception) { return null; }
            }
        }

        /// <summary>The game build a release.json names, or null.</summary>
        internal static string BuildIn(string releaseJson)
        {
            try
            {
                var doc = PackageJson.Parse(releaseJson ?? "");
                var b = doc.Kind == JKind.Object ? doc.Get("game_build") : null;
                return b != null && b.Kind == JKind.String && b.String.Trim().Length > 0 ? b.String.Trim() : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>The project's own folder (the parent of Assets).</summary>
        internal static string ProjectFolder
        {
            get
            {
                if (projectFolder == null) projectFolder = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
                return projectFolder;
            }
        }

        /// <summary>This package's real folder on disk, or null.</summary>
        internal static string PackageFolder
        {
            get
            {
                if (!packageLooked)
                {
                    packageLooked = true;
                    try
                    {
                        var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TubeKitSettings).Assembly);
                        if (info != null && Directory.Exists(info.resolvedPath)) packageFolder = Path.GetFullPath(info.resolvedPath);
                    }
                    catch (Exception) { packageFolder = null; }
                }
                return packageFolder;
            }
        }

        /// <summary>
        /// [Saves] ModItemsInVault in the RETUBED folder's BepInEx\config\retubed.tubekit.cfg: true or false (false when the
        /// file or the line is missing, as TubeKit reads it), or null when no RETUBED folder is chosen. Read only, never written.
        /// </summary>
        internal static bool? ModItemsInVault
        {
            get
            {
                string r = RetubedFolder;
                if (r.Length == 0 || !Directory.Exists(r)) return null;
                return VaultOnIn(Path.Combine(r, "recompdata", "mods", "BepInEx", "config", "retubed.tubekit.cfg"));
            }
        }

        /// <summary>true when a BepInEx config file says ModItemsInVault = true under [Saves]. False when it is missing or says otherwise</summary>
        internal static bool VaultOnIn(string cfgPath)
        {
            try
            {
                if (!File.Exists(cfgPath)) return false;
                string section = "";
                foreach (var raw in File.ReadAllLines(cfgPath))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Substring(1, line.Length - 2).Trim(); continue; }
                    if (line.StartsWith("#") || !section.Equals("Saves", StringComparison.OrdinalIgnoreCase)) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0 || !line.Substring(0, eq).Trim().Equals("ModItemsInVault", StringComparison.OrdinalIgnoreCase)) continue;
                    return line.Substring(eq + 1).Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch (Exception) { }
            return false;
        }

        /// <summary>RETUBED's BepInEx plugins folder, or null.</summary>
        internal static string PluginsFolder
        {
            get
            {
                string r = RetubedFolder;
                return r.Length == 0 ? null : Path.Combine(r, "recompdata", "mods", "BepInEx", "plugins");
            }
        }

        /// <summary>tubekit.py of TubeKit installed in a RETUBED folder: its own folder first, then any plugin folder that also holds TubeKit.dll.</summary>
        internal static string InstalledScript(string retubed)
        {
            if (string.IsNullOrEmpty(retubed)) return null;
            string plugins = Path.Combine(retubed, "recompdata", "mods", "BepInEx", "plugins");
            if (!Directory.Exists(plugins)) return null;
            var folders = new List<string> { Path.Combine(plugins, InstalledFolderName) };
            try
            {
                var all = Directory.GetDirectories(plugins);
                Array.Sort(all, StringComparer.OrdinalIgnoreCase);
                folders.AddRange(all);
            }
            catch (Exception) { }
            foreach (var d in folders)
            {
                string script = Path.Combine(d, "tools", "tubekit.py");
                if (File.Exists(script) && File.Exists(Path.Combine(d, "TubeKit.dll"))) return script;
            }
            return null;
        }

        static string ScriptIn(string folderOrFile)
        {
            if (File.Exists(folderOrFile) && Path.GetFileName(folderOrFile).Equals("tubekit.py", StringComparison.OrdinalIgnoreCase)) return folderOrFile;
            string p = Path.Combine(folderOrFile, "tubekit.py");
            if (File.Exists(p)) return p;
            p = Path.Combine(folderOrFile, "tools", "tubekit.py");
            return File.Exists(p) ? p : null;
        }

        static string Variable(string name)
        {
            string v = Environment.GetEnvironmentVariable(name);
            return string.IsNullOrWhiteSpace(v) ? null : v;
        }

        static string Full(string path)
        {
            string p = (path ?? "").Trim().Trim('"');
            if (p.Length == 0) return "";
            try { return Path.GetFullPath(p).TrimEnd('\\', '/'); }
            catch (Exception) { return p; }
        }
    }

    internal sealed class ToolResult
    {
        internal int ExitCode;
        internal string Output = "";
        internal bool TimedOut;
        /// <summary>The tool could not be started: the reason. Else null.</summary>
        internal string StartError;
        internal bool Ok { get { return StartError == null && !TimedOut && ExitCode == 0; } }
    }

    /// <summary>A tool run that does not block the editor. Poll Done from EditorApplication.update.</summary>
    internal sealed class ToolJob
    {
        readonly object gate = new object();
        readonly List<string> pending = new List<string>();
        readonly StringBuilder all = new StringBuilder();
        readonly ManualResetEvent outEnded = new ManualResetEvent(false), errEnded = new ManualResetEvent(false);
        Process process;
        int timeoutSeconds;
        volatile bool done, cancelled;
        ToolResult result;

        internal bool Done { get { return done; } }
        internal ToolResult Result { get { return done ? result : null; } }

        /// <summary>The lines printed since the last call, in order.</summary>
        internal List<string> TakeLines()
        {
            lock (gate)
            {
                var lines = new List<string>(pending);
                pending.Clear();
                return lines;
            }
        }

        internal void Cancel()
        {
            if (done) return;
            cancelled = true;
            var p = process;
            // taskkill may take a moment: never on the editor's thread
            if (p != null) ThreadPool.QueueUserWorkItem(_ => ToolRunner.KillTree(p));
        }

        void Add(string line)
        {
            lock (gate)
            {
                pending.Add(line);
                if (all.Length > 0) all.Append('\n');
                all.Append(line);
            }
        }

        internal static ToolJob Failed(string why)
        {
            var job = new ToolJob();
            job.Add(why);
            job.result = new ToolResult { ExitCode = -1, StartError = why, Output = why };
            job.done = true;
            return job;
        }

        /// <summary>Starts the process. Never throws: a failure is a finished job with StartError.</summary>
        internal static ToolJob Launch(ProcessStartInfo psi, int timeoutSeconds)
        {
            var job = new ToolJob { timeoutSeconds = Math.Max(1, timeoutSeconds) };
            var p = new Process { StartInfo = psi };
            p.OutputDataReceived += (s, e) => { if (e.Data == null) job.outEnded.Set(); else job.Add(e.Data); };
            p.ErrorDataReceived += (s, e) => { if (e.Data == null) job.errEnded.Set(); else job.Add(e.Data); };
            try
            {
                if (!p.Start()) return Failed("Python could not be started.");
                try { p.StandardInput.Close(); } catch (Exception) { }
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
            }
            catch (Exception e)
            {
                p.Dispose();
                return Failed("Python could not be started: " + e.Message);
            }
            job.process = p;
            var watch = new Thread(job.Watch) { IsBackground = true, Name = "TubeKit tool" };
            watch.Start();
            return job;
        }

        // the reader of the process's end, on its own thread: no Unity call here
        void Watch()
        {
            var p = process;
            bool timedOut = false;
            int code = -1;
            try
            {
                if (!p.WaitForExit(timeoutSeconds * 1000))
                {
                    timedOut = !cancelled;
                    ToolRunner.KillTree(p);
                    p.WaitForExit(10000);
                }
                // the last lines: the readers end with the pipes, which a left-over child may hold, so not forever
                WaitHandle.WaitAll(new WaitHandle[] { outEnded, errEnded }, 5000);
                if (p.HasExited) code = p.ExitCode;
            }
            catch (Exception e)
            {
                Add("The tool's run could not be followed: " + e.Message);
            }
            if (timedOut) Add($"Stopped after {timeoutSeconds} s: the tool took too long.");
            else if (cancelled) Add("Stopped.");
            string output;
            lock (gate) output = all.ToString();
            result = new ToolResult { ExitCode = timedOut || cancelled ? (code == 0 ? -1 : code) : code, TimedOut = timedOut, Output = output };
            try { p.Dispose(); } catch (Exception) { }
            done = true;
        }
    }

    internal static class ToolRunner
    {
        /// <summary>
        /// Runs "python tubekit.py args..." with RETUBED's Python in workingFolder and waits. onLine gets each line as
        /// it comes. Never throws: a tool that cannot start is a result with StartError.
        /// </summary>
        internal static ToolResult Run(IEnumerable<string> args, string workingFolder, Action<string> onLine = null, int timeoutSeconds = 900,
                                       string scriptOverride = null)
        {
            var job = Start(args, workingFolder, timeoutSeconds, scriptOverride);
            while (true)
            {
                bool finished = job.Done;
                foreach (var line in job.TakeLines())
                {
                    if (onLine == null) continue;
                    try { onLine(line); } catch (Exception) { }
                }
                if (finished) return job.Result;
                Thread.Sleep(20);
            }
        }

        /// <summary>The same, without waiting.</summary>
        internal static ToolJob Start(IEnumerable<string> args, string workingFolder)
        {
            var list = new List<string>(args ?? new string[0]);
            return Start(list, workingFolder, DefaultTimeout(list));
        }

        /// <summary>The same with a time limit: past it, the tool and everything it started are ended.</summary>
        internal static ToolJob Start(IEnumerable<string> args, string workingFolder, int timeoutSeconds) =>
            Start(args, workingFolder, timeoutSeconds, null);

        /// <summary>The same with another tubekit.py than ToolScript, such as the one of TubeKit installed in RETUBED. Null: ToolScript.</summary>
        internal static ToolJob Start(IEnumerable<string> args, string workingFolder, int timeoutSeconds, string scriptOverride)
        {
            try
            {
                string python = TubeKitSettings.PythonExe;
                string script = scriptOverride ?? TubeKitSettings.ToolScript;
                if (!TubeKitSettings.Ready(out string why)) return ToolJob.Failed(why);
                if (!File.Exists(script)) return ToolJob.Failed($"TubeKit's tools are not at {script}.");
                if (string.IsNullOrEmpty(workingFolder) || !Directory.Exists(workingFolder))
                    return ToolJob.Failed($"The folder {workingFolder} was not found.");
                var psi = new ProcessStartInfo
                {
                    FileName = python,
                    Arguments = CommandLine(script, args),
                    WorkingDirectory = workingFolder,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                    StandardErrorEncoding = new UTF8Encoding(false),
                };
                psi.EnvironmentVariables["PYTHONUTF8"] = "1";
                psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";
                psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
                psi.EnvironmentVariables[TubeKitSettings.RetubedVariable] = TubeKitSettings.RetubedFolder;
                return ToolJob.Launch(psi, timeoutSeconds);
            }
            catch (Exception e)
            {
                return ToolJob.Failed("TubeKit's tools could not be started: " + e.Message);
            }
        }

        /// <summary>
        /// The arguments after python.exe, as the template's tools.cmd starts the tools (-E -s: no PYTHON* variables, no
        /// user site), with -u and -X utf8 so every line comes at once and in UTF-8 (-E ignores PYTHONUTF8).
        /// </summary>
        internal static string CommandLine(string script, IEnumerable<string> args)
        {
            var sb = new StringBuilder("-E -s -u -X utf8 ");
            sb.Append(Quote(script));
            if (args != null) foreach (var a in args) sb.Append(' ').Append(Quote(a));
            return sb.ToString();
        }

        /// <summary>
        /// One argument quoted for a Windows command line, as the C runtime reads it back (CommandLineToArgvW): quotes
        /// around it when it is empty or holds a space, a tab, or a quote, a quote as \", and backslashes doubled only
        /// before a quote or the closing quote.
        /// </summary>
        internal static string Quote(string arg)
        {
            string a = arg ?? "";
            if (a.Length > 0 && a.IndexOfAny(new[] { ' ', '\t', '\n', '\v', '"' }) < 0) return a;
            var sb = new StringBuilder("\"");
            int slashes = 0;
            foreach (char c in a)
            {
                if (c == '\\') { slashes++; continue; }
                if (c == '"')
                {
                    sb.Append('\\', slashes * 2 + 1).Append('"');
                    slashes = 0;
                    continue;
                }
                sb.Append('\\', slashes).Append(c);
                slashes = 0;
            }
            sb.Append('\\', slashes * 2).Append('"');
            return sb.ToString();
        }

        /// <summary>The time limit of a command: a run of the game gets the runner's own limit and its start, others 15 minutes.</summary>
        internal static int DefaultTimeout(IList<string> args)
        {
            string cmd = args != null && args.Count > 0 ? args[0] : "";
            return cmd == "test" || cmd == "content" || cmd == "test-kit" ? 3000 : 900;
        }

        /// <summary>Ends a process and every process it started. Never throws.</summary>
        internal static void KillTree(Process p)
        {
            int pid;
            try
            {
                if (p.HasExited) return;
                pid = p.Id;
            }
            catch (Exception) { return; }
            try
            {
                var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + pid.ToString(CultureInfo.InvariantCulture) + " /T /F")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (var k = Process.Start(psi)) k?.WaitForExit(15000);
            }
            catch (Exception) { }
            try { if (!p.HasExited) p.Kill(); } catch (Exception) { }
        }
    }

    /// <summary>The game's content IDs, from the listing TubeKit's content command writes on the author's own PC.</summary>
    internal static class ContentList
    {
        internal const string Items = "items", VendoFolders = "vendo-folders", Mounts = "mounts", Surfaces = "surfaces";
        internal const string Calibers = "calibers", MagazineFits = "magazine-fits";
        /// <summary>The game's sounds, listed only by tubekit.py content --sounds, and the impact surfaces' sound names.</summary>
        internal const string Sounds = "sounds", SoundSurfaces = "sound-surfaces";
        /// <summary>The values of an item's kind field.</summary>
        internal const string Round = "round", Magazine = "magazine", Firearm = "firearm";
        /// <summary>format 7: the kind field of a game glove (its template field says whether a glove skin can be made from it).</summary>
        internal const string Gloves = "gloves";
        /// <summary>format 10: the kind field of a game melee item (its template field says whether a melee weapon can be made from it).</summary>
        internal const string Melee = "melee";
        /// <summary>format 10: the kind field of a game muzzle device.</summary>
        internal const string MuzzleDevice = "muzzleDevice";

        static readonly IReadOnlyList<string> None = new string[0];
        static Dictionary<string, List<string>> ids;
        static Dictionary<string, Dictionary<string, string>> labels;
        // item (field form) -> its single-value fields (kind, caliber, fit, container, class, action, capacity, template,
        // templateWhy), from a listing that has them
        static Dictionary<string, Dictionary<string, string>> itemFields;
        // format 8: the muzzle mount types (full ID -> threaded or point), and each gun's muzzle mount types (field form ->
        // full IDs), from a listing that has them
        static Dictionary<string, string> muzzleShapes;
        static Dictionary<string, List<string>> gunMuzzles;
        static string loadedFrom, gameBuild;
        static DateTime loadedStamp;

        /// <summary>The listing's file in this project: UserSettings\TubeKit\content.json.</summary>
        internal static string Path { get { return System.IO.Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "content.json"); } }

        internal static bool Loaded { get { Ensure(); return ids != null; } }

        /// <summary>The game build the listing was made on, from its own stamp ("game"), or null when it does not say.</summary>
        internal static string GameBuild { get { Ensure(); return ids != null ? gameBuild : null; } }

        /// <summary>
        /// The line of the TubeKit window's checklist about the listing: its count, and the game build it was made on when
        /// that is not the one RETUBED runs now (both known). Null with stale false when there is no listing.
        /// </summary>
        internal static string ChecklistLine(int count, string listedOn, string retubedRuns, out bool stale)
        {
            stale = !string.IsNullOrEmpty(listedOn) && !string.IsNullOrEmpty(retubedRuns)
                    && !string.Equals(listedOn.Trim(), retubedRuns.Trim(), StringComparison.OrdinalIgnoreCase);
            string line = "Game content list: " + Ui.Plural(count, "item", "items");
            return stale ? line + ", from game build " + listedOn.Trim() + ". RETUBED now has " + retubedRuns.Trim() + "." : line;
        }

        /// <summary>The IDs of a kind, sorted. Empty when there is no listing.</summary>
        internal static IReadOnlyList<string> Ids(string kind)
        {
            Ensure();
            return ids != null && kind != null && ids.TryGetValue(kind, out var list) ? list : None;
        }

        /// <summary>The name the game shows for an ID, or null when the listing has none.</summary>
        internal static string Label(string kind, string id)
        {
            Ensure();
            return labels != null && kind != null && id != null && labels.TryGetValue(kind, out var names) && names.TryGetValue(id, out var name) ? name : null;
        }

        /// <summary>
        /// The items of a kind (Round, Magazine, Firearm, or Gloves), sorted, in the form an item field takes (a game item by the
        /// last part of its ID). Empty when there is no listing or it is older than these fields.
        /// </summary>
        internal static IReadOnlyList<string> ItemsOfKind(string kind)
        {
            Ensure();
            if (itemFields == null || string.IsNullOrEmpty(kind)) return None;
            var list = new List<string>();
            foreach (var kv in itemFields)
                if (kv.Value.TryGetValue("kind", out var k) && k == kind) list.Add(kv.Key);
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        /// <summary>
        /// One field of an item: "kind", "caliber" (a round's), "fit" (a magazine's), "container" (a magazine's own
        /// container kind, such as Magazine, StripperClip, or Speedloader), "class" (a gun's component, when the listing
        /// could read it), "action", "capacity", "capacityLength", "template" ("true" or "false"), or "templateWhy" (why it
        /// cannot be a template). Calibers and fits are full content IDs. The item is its field form or its full content
        /// ID. Null when the listing has no such item or field.
        /// </summary>
        internal static string ItemField(string id, string field)
        {
            Ensure();
            if (itemFields == null || string.IsNullOrEmpty(id) || string.IsNullOrEmpty(field)) return null;
            string key = id.StartsWith("extref://", StringComparison.Ordinal) ? FieldForm(Items, id) : id;
            return key != null && itemFields.TryGetValue(key, out var fields) && fields.TryGetValue(field, out var v) ? v : null;
        }

        /// <summary>
        /// Whether TubeKit can make an item of a package from this game item as a template, by the run time's own checks:
        /// null when the listing does not know (an older listing, or one made without reading the prefabs).
        /// </summary>
        internal static bool? IsTemplate(string id)
        {
            string v = ItemField(id, "template");
            return v == "true" ? true : v == "false" ? (bool?)false : null;
        }

        /// <summary>The items of a kind (Round, Magazine, or Firearm) that can be templates, sorted, in field form.</summary>
        internal static IReadOnlyList<string> TemplatesOfKind(string kind)
        {
            var list = new List<string>();
            foreach (var id in ItemsOfKind(kind)) if (IsTemplate(id) == true) list.Add(id);
            return list;
        }

        /// <summary>
        /// The game's muzzle mount types, as full content IDs, sorted by their shown names: the ones a game gun's muzzle
        /// mount or a muzzle device has. Empty when there is no listing or it is older than TubeKit 1.2.0.
        /// </summary>
        internal static IReadOnlyList<string> MuzzleMountTypes()
        {
            Ensure();
            if (muzzleShapes == null) return None;
            var list = new List<string>(muzzleShapes.Keys);
            list.Sort((a, b) => string.Compare(Label(Mounts, a) ?? a, Label(Mounts, b) ?? b, StringComparison.OrdinalIgnoreCase));
            return list;
        }

        /// <summary>True when the listing says which mount types are a muzzle's (TubeKit 1.2.0 or newer).</summary>
        internal static bool KnowsMuzzleMounts { get { Ensure(); return muzzleShapes != null && muzzleShapes.Count > 0; } }

        /// <summary>A muzzle mount type's shape, threaded or point, or null when it is no muzzle mount type of the listing.</summary>
        internal static string MuzzleShape(string id)
        {
            Ensure();
            return muzzleShapes != null && id != null && muzzleShapes.TryGetValue(id, out var s) ? s : null;
        }

        /// <summary>A game gun's muzzle mount types as full content IDs, empty for none, or null when the listing does not say.</summary>
        internal static IReadOnlyList<string> GunMuzzleMounts(string gun)
        {
            Ensure();
            if (gunMuzzles == null || string.IsNullOrEmpty(gun)) return null;
            string key = gun.StartsWith("extref://", StringComparison.Ordinal) ? FieldForm(Items, gun) : gun;
            return key != null && gunMuzzles.TryGetValue(key, out var list) ? list : null;
        }

        internal static void Reload()
        {
            loadedFrom = null;
            Ensure();
        }

        /// <summary>
        /// The arguments of the content command that writes the listing, with the prefabs read. It starts the game on the
        /// desktop, without sound, for about half a minute (ContentRefresh), at most 900 s.
        /// </summary>
        internal static string[] RefreshArgs()
        {
            string folder = System.IO.Path.GetDirectoryName(Path);
            string r = TubeKitSettings.RetubedFolder;
            // with the game's sounds, for the sound replacements' search list, when the tools know --sounds (TubeKit
            // 1.0.0 or newer): the game plays its sound while it lists
            var args = new List<string> { "content" };
            if (ToolsListSounds(TubeKitSettings.ToolScript)) args.Add("--sounds");
            args.AddRange(new[] { "--out", folder });
            if (r.Length > 0) args.AddRange(new[] { "--retubed", r });
            return args.ToArray();
        }

        /// <summary>true when this tubekit.py has content --sounds (an older one refuses the switch)</summary>
        internal static bool ToolsListSounds(string script)
        {
            try { return !string.IsNullOrEmpty(script) && File.Exists(script) && File.ReadAllText(script).Contains("\"--sounds\""); }
            catch (Exception) { return false; }
        }

        const string GamePrefix = "extref://footlong.", GameFolderPrefix = "extref://footlong.base/ItemSpawnerFolder/";

        /// <summary>
        /// An ID of the listing (always a full content ID for these kinds) in the form a field of an item takes, as
        /// TubeKit resolves it in the game: a game item or surface by the last part of its ID ("Laser_Nstar",
        /// "MildSteel_10mm"), a game VendO folder by what follows ItemSpawnerFolder/ ("ToolsAndToys",
        /// "Attachments/MuzzleDevice", written after game:), a mount by its full ID. A mod's own IDs stay full. The
        /// root folder is left out. Null: leave the row out.
        /// </summary>
        internal static string FieldForm(string kind, string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            switch (kind)
            {
                case Items:
                case Surfaces:
                    return id.StartsWith(GamePrefix, StringComparison.Ordinal) ? id.Substring(id.LastIndexOf('/') + 1) : id;
                case VendoFolders:
                    if (!id.StartsWith(GameFolderPrefix, StringComparison.Ordinal)) return id;
                    string rest = id.Substring(GameFolderPrefix.Length).Trim('/');
                    return rest.Length == 0 || rest == "Root" ? null : rest;
                default:
                    return id;
            }
        }

        // read again when the file changed since the last read
        static void Ensure()
        {
            string p;
            try { p = Path; }
            catch (Exception) { return; }
            DateTime stamp = File.Exists(p) ? File.GetLastWriteTimeUtc(p) : DateTime.MinValue;
            if (loadedFrom == p && stamp == loadedStamp) return;
            loadedFrom = p;
            loadedStamp = stamp;
            ids = null;
            labels = null;
            itemFields = null;
            muzzleShapes = null;
            gunMuzzles = null;
            gameBuild = null;
            if (stamp == DateTime.MinValue) return;
            try
            {
                var doc = PackageJson.Parse(File.ReadAllText(p, Encoding.UTF8));
                if (doc.Kind != JKind.Object) return;
                var kindV = doc.Get("kind");
                var complete = doc.Get("complete");
                var kinds = doc.Get("kinds");
                if (kindV == null || kindV.Kind != JKind.String || kindV.String != "tubekit-content") return;
                if (complete == null || complete.Kind != JKind.Bool || !complete.Bool) return;
                if (kinds == null || kinds.Kind != JKind.Object) return;
                var newIds = new Dictionary<string, List<string>>();
                var newLabels = new Dictionary<string, Dictionary<string, string>>();
                var newFields = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
                var newShapes = new Dictionary<string, string>(StringComparer.Ordinal);
                var newGuns = new Dictionary<string, List<string>>(StringComparer.Ordinal);
                foreach (var kv in kinds.Fields)
                {
                    var list = new List<string>();
                    var names = new Dictionary<string, string>(StringComparer.Ordinal);
                    if (kv.Value.Kind == JKind.Array)
                        foreach (var row in kv.Value.Items)
                        {
                            if (row.Kind != JKind.Object) continue;
                            var idV = row.Get("id");
                            if (idV == null || idV.Kind != JKind.String) continue;
                            string id = FieldForm(kv.Key, idV.String);
                            if (string.IsNullOrEmpty(id) || names.ContainsKey(id)) continue;
                            var name = row.Get("name");
                            string label = name != null && name.Kind == JKind.String && name.String.Length > 0 && name.String != id ? name.String : null;
                            if (kv.Key == Sounds) label = SoundLabel(row) ?? label;
                            names[id] = label;
                            list.Add(id);
                            if (kv.Key == Items) ReadItemFields(row, id, newFields);
                            if (kv.Key == Items) ReadGunMuzzle(row, id, newGuns);
                            if (kv.Key == Mounts) ReadMuzzleShape(row, id, newShapes);
                        }
                    list.Sort(StringComparer.Ordinal);
                    newIds[kv.Key] = list;
                    newLabels[kv.Key] = names;
                }
                ids = newIds;
                labels = newLabels;
                itemFields = newFields;
                muzzleShapes = newShapes;
                gunMuzzles = newGuns;
                var game = doc.Get("game");
                gameBuild = game != null && game.Kind == JKind.String && game.String.Trim().Length > 0 ? game.String.Trim() : null;
            }
            catch (Exception)
            {
                ids = null;
                labels = null;
                itemFields = null;
            }
        }

        /// <summary>
        /// A sound row's label in the search list: its length, loops, and the game's sound sets that use it, such as
        /// "0.4 s, Audio_GunShot_G17.shots". Null when the row says none of them.
        /// </summary>
        internal static string SoundLabel(JValue row)
        {
            var parts = new List<string>();
            var s = row.Get("seconds");
            if (s != null && s.Kind == JKind.Number && s.Number > 0) parts.Add(s.Number.ToString("0.##", CultureInfo.InvariantCulture) + " s");
            var loops = row.Get("loops");
            if (loops != null && loops.Kind == JKind.Bool && loops.Bool) parts.Add("loops");
            var used = row.Get("usedBy");
            if (used != null && used.Kind == JKind.Array)
            {
                var names = new List<string>();
                foreach (var u in used.Items) if (u.Kind == JKind.String && u.String.Length > 0) names.Add(u.String);
                if (names.Count > 3) names = new List<string> { names[0], names[1], names[2], "and " + (names.Count - 3) + " more" };
                if (names.Count > 0) parts.Add(string.Join(", ", names.ToArray()));
            }
            return parts.Count > 0 ? string.Join(", ", parts.ToArray()) : null;
        }

        // an item row's text, number, and true or false fields beyond id, name, and source (lists are left out)
        static void ReadMuzzleShape(JValue row, string id, Dictionary<string, string> into)
        {
            var m = row.Get("muzzle");
            if (m == null || m.Kind != JKind.Bool || !m.Bool) return;
            var s = row.Get("shape");
            into[id] = s != null && s.Kind == JKind.String && s.String == "threaded" ? "threaded" : "point";
        }

        static void ReadGunMuzzle(JValue row, string id, Dictionary<string, List<string>> into)
        {
            var m = row.Get("muzzleMounts");
            if (m == null || m.Kind != JKind.Array) return;
            var list = new List<string>();
            foreach (var x in m.Items) if (x.Kind == JKind.String && !list.Contains(x.String)) list.Add(x.String);
            into[id] = list;
        }

        static void ReadItemFields(JValue row, string id, Dictionary<string, Dictionary<string, string>> into)
        {
            if (row.Fields == null) return;
            Dictionary<string, string> fields = null;
            foreach (var f in row.Fields)
            {
                if (f.Key == "id" || f.Key == "name" || f.Key == "source" || f.Key == "parent" || f.Value == null) continue;
                string v;
                if (f.Value.Kind == JKind.String) v = f.Value.String;
                else if (f.Value.Kind == JKind.Number) v = f.Value.Number.ToString("R", CultureInfo.InvariantCulture);
                else if (f.Value.Kind == JKind.Bool) v = f.Value.Bool ? "true" : "false";
                else continue;
                if (fields == null) into[id] = fields = new Dictionary<string, string>(StringComparer.Ordinal);
                fields[f.Key] = v;
            }
        }
    }

    internal enum ModStep { Export = 0, Build = 1, Install = 2, Package = 3, Test = 4 }

    internal sealed class ModBuildResult
    {
        internal bool Ok;
        /// <summary>The step that failed, when Ok is false.</summary>
        internal ModStep FailedAt;
        internal IssueList Issues = new IssueList();
        /// <summary>The TubeKit project that was written: the folder with tubekit.json.</summary>
        internal string BuildFolder;
        internal string ZipPath;
        /// <summary>Everything the tools printed.</summary>
        internal string Log = "";
        internal int TestsPassed, TestsFailed;
        /// <summary>The test's lines, one per check, as the game wrote them.</summary>
        internal readonly List<string> TestLines = new List<string>();
        /// <summary>The test's pictures, full paths in the order taken: (suite)_(name).png in the test's out folder.</summary>
        internal readonly List<string> Pictures = new List<string>();
    }

    internal static class ModBuild
    {
        internal const string BuildRoot = "TubeKitBuild", LastInstallFile = "last_install.json", LogFile = "build.log";
        const int PackageTimeout = 1200, TestTimeout = 3000;

        /// <summary>The TubeKit project of a profile: TubeKitBuild\(assembly name) in the project's folder.</summary>
        internal static string BuildFolder(TubeKit.Unity.TubeKitModProfile profile)
        {
            string asm = ModSource.AssemblyOf(profile);
            if (!ModSource.AssemblyRx.IsMatch(asm)) asm = ModSource.PlainName(asm);
            return Path.Combine(TubeKitSettings.ProjectFolder, BuildRoot, asm);
        }

        /// <summary>The checks of the profile's own fields: GUID, version, names, items listed. Writes nothing.</summary>
        internal static IssueList Check(TubeKit.Unity.TubeKitModProfile profile)
        {
            var issues = new IssueList();
            if (profile == null)
            {
                issues.Error("No mod profile was given.");
                return issues;
            }
            var p = profile;
            // every issue names the profile's field it is about (Issue.Path), so the inspector puts it under that field
            void Add(IssueLevel level, string field, string message, UnityEngine.Object context = null, string itemId = null)
            {
                issues.Add(level, message, context != null ? context : p, itemId).Path = field;
            }
            const IssueLevel E = IssueLevel.Error, W = IssueLevel.Warning;

            string guid = (p.guid ?? "").Trim(), name = (p.modName ?? "").Trim(), ns = ModSource.ZipNamespace(p), asm = ModSource.AssemblyOf(p);
            if (!ModSource.GuidRx.IsMatch(guid))
                Add(E, "guid", "The GUID must be 3 to 120 letters, digits, dots, hyphens, and underscores, such as yourname.mymod.");
            if (name.Length == 0)
                Add(E, "modName", "The mod has no name. Give it the name the Mods page shows.");
            else if (!Regex.IsMatch(name, "^[A-Za-z0-9 ]+$"))
                Add(W, "modName", $"No zip can be made with the name \"{name}\". Use only the letters A to Z, digits, and spaces in it. Build and Build and Install work as it is.");
            if (!ModSource.VersionRx.IsMatch((p.version ?? "").Trim()))
                Add(E, "version", "The version must be three numbers, such as 1.0.0.");
            if ((p.author ?? "").Trim().Length == 0)
                Add(E, "author", "The author is missing. The Mods page shows it.");
            if (!ModSource.NamePart.IsMatch(ns))
            {
                if (string.IsNullOrWhiteSpace(p.zipNamespace))
                {
                    if ((p.author ?? "").Trim().Length > 0)
                        Add(E, "author", "The author is also the first part of the zip's name, so it must be letters, digits, and underscores. Set the namespace to use another name there.");
                }
                else Add(E, "zipNamespace", "The namespace must be letters, digits, and underscores, such as yourname. It is the first part of the zip's name.");
            }
            if (!ModSource.VersionRx.IsMatch((p.tubeKitVersion ?? "").Trim()))
                Add(E, "tubeKitVersion", "The oldest TubeKit must be three numbers, such as 1.0.0.");
            string asmField = string.IsNullOrWhiteSpace(p.assemblyName) ? "modName" : "assemblyName";
            if (!ModSource.AssemblyRx.IsMatch(asm))
                Add(E, asmField, $"The DLL's name \"{asm}\" must start with a letter or an underscore and hold only letters, digits, dots, and underscores.");
            else if (ModSource.TakenDllNames.Contains(asm))
                Add(E, asmField, $"The DLL's name {asm} belongs to TubeKit, BepInEx, or the game. Set another DLL name.");
            if ((p.description ?? "").Trim().Length == 0)
                Add(W, "description", "The description is empty. The Mods page shows it, and Make Zip refuses a mod without one.");
            if (!string.IsNullOrWhiteSpace(p.retubedVersion) && !ModSource.VersionRx.IsMatch(p.retubedVersion.Trim()))
                Add(E, "retubedVersion", "The oldest RETUBED must be three numbers, such as 0.2.20. Leave it empty when any RETUBED with mods will do.");
            if (!string.IsNullOrWhiteSpace(p.github) && !ModSource.GithubRx.IsMatch(p.github.Trim()))
                Add(E, "github", "GitHub must be your repository as owner/repo, such as yourname/MyMod, without https://github.com/ or .git. Leave it empty for no updates from GitHub.");

            // the items
            var items = p.items ?? new List<GameObject>();
            // a mod of sound replacements alone needs no item
            bool soundsOnly = items.Count == 0 && p.soundReplacements != null && p.soundReplacements.Count > 0;
            bool levelsOnly = items.Count == 0 && p.levels != null && p.levels.Count > 0;
            if (items.Count == 0 && !soundsOnly && !levelsOnly) Add(E, "items", "List at least one item prefab, a level, or a sound replacement.");
            var byId = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            var seen = new HashSet<GameObject>();
            for (int i = 0; i < items.Count; i++)
            {
                var go = items[i];
                if (go == null)
                {
                    Add(E, "items", ReferenceEquals(go, null)
                        ? $"Line {i + 1} of the items list is empty. Choose a prefab or remove the line."
                        : $"Line {i + 1} of the items list points to a prefab that was deleted. Choose it again or remove the line.");
                    continue;
                }
                if (!seen.Add(go))
                {
                    Add(E, "items", $"{go.name} is listed twice. Remove one line.");
                    continue;
                }
                var item = go.GetComponent<TubeKitItem>();
                // format 8: a skin on the game's items is listed with the items, and the exporter checks it
                if (item == null && go.GetComponent<TubeKitSkin>() != null) continue;
                if (item == null)
                {
                    Add(E, "items", $"{go.name} has no TubeKit Item or TubeKit Skin on its root. Add one, or remove the prefab from the list.", go);
                    continue;
                }
                string id = (item.id ?? "").Trim();
                if (id.Length == 0) continue;           // the exporter says so, with the item
                if (byId.TryGetValue(id, out var other))
                    Add(E, "items", $"{other.name} and {go.name} both use the ID {id}. Give each its own ID.", go, id);
                else byId[id] = go;
            }

            // own source
            if (p.code == ModCodeMode.OwnSource)
            {
                string folder = ModSource.FromProject(p.sourceFolder);
                string assets = Path.Combine(TubeKitSettings.ProjectFolder, "Assets");
                if (folder.Length == 0)
                    Add(E, "sourceFolder", "Own Source needs the folder of your .cs files. Choose it in the profile.");
                else if (!Directory.Exists(folder))
                    Add(E, "sourceFolder", $"The source folder {p.sourceFolder} was not found.");
                else if (ModSource.IsInside(folder, assets))
                    Add(E, "sourceFolder", $"The source folder {p.sourceFolder} is inside Assets, so Unity would compile it. Move it outside Assets.");
                else if (ModSource.SourceFiles(folder).Count == 0)
                    Add(E, "sourceFolder", $"The source folder {p.sourceFolder} holds no .cs files.");
            }

            // extra files
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in p.extraFiles ?? new List<string>())
            {
                if (string.IsNullOrWhiteSpace(f)) continue;
                string full = ModSource.FromProject(f);
                if (!File.Exists(full)) Add(E, "extraFiles", $"The extra file {f} was not found.");
                else if (!names.Add(Path.GetFileName(full))) Add(E, "extraFiles", $"Two extra files are named {Path.GetFileName(full)}. The zip holds each name once.");
            }

            LevelList.Check(p, (level, message, context) => Add(level, "levels", message, context));
            CheckButtons(p, byId, names, Add);
            SoundExport.Check(p, byId.Keys, Add);
            // In The Hub And Facility does nothing in a RETUBED that keeps mod items out of saves: once, where it acts
            foreach (var kv in byId)
            {
                var ti = kv.Value != null ? kv.Value.GetComponent<TubeKit.Unity.TubeKitItem>() : null;
                if (ti == null || ti.hub == null || !ti.hub.inHubAndFacility) continue;
                if (TubeKitSettings.ModItemsInVault == false) Add(IssueLevel.Info, "items", HubSwitchNote, kv.Value, kv.Key);
                break;
            }
            // every warning that names the TubeKit Version to set gets the button that sets it
            ItemExporter.VersionFixes(issues, p);
            return issues;
        }

        /// <summary>The note for a mod with an item In The Hub And Facility while the RETUBED folder keeps mod items out of saves.</summary>
        internal const string HubSwitchNote = "Unlock levels and prices act in the Hub and in Facility runs, with Mod Items in Hub and Facility "
            + "turned on in the wrist menu's RETUBED tab. Your RETUBED has it off. Sandbox VendOs, such as the Indoor Range's, list every item free.";

        /// <summary>The profile's VendO buttons: IDs, names, what a press opens, and pictures. Issues are on vendoButtons.</summary>
        static void CheckButtons(TubeKitModProfile p, Dictionary<string, GameObject> itemsById, HashSet<string> shipped,
                                 Action<IssueLevel, string, string, UnityEngine.Object, string> add)
        {
            const IssueLevel E = IssueLevel.Error, W = IssueLevel.Warning;
            const string F = "vendoButtons";
            var buttons = p.vendoButtons ?? new List<TubeKitVendoButton>();
            if (buttons.Count == 0) return;
            if (p.code == ModCodeMode.OwnSource)
            {
                add(W, F, "Own Source builds no VendO buttons from the profile. Add them in your code with mod.Vendo.AddButton, or remove them here.", null, null);
                return;
            }
            if (ItemExporter.OlderThan(p.tubeKitVersion, ItemExporter.VendoButtonsVersion))
                add(W, "tubeKitVersion", "VendO buttons need TubeKit " + ItemExporter.VendoButtonsVersion + " or newer. Set TubeKit Version to "
                                         + ItemExporter.VendoButtonsVersion + ", or the mod does not load on an older TubeKit.", null, null);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                if (b == null) { add(E, F, $"Line {i + 1} of the VendO buttons is empty. Remove it.", null, null); continue; }
                string id = (b.id ?? "").Trim();
                string what = id.Length > 0 ? "the VendO button " + id : $"the VendO button on line {i + 1}";
                string who = "T" + what.Substring(1);
                if (!VendoMath.IsModId(id))
                    add(E, F, $"{who} needs an ID of letters, digits, and underscores, such as Crates.", null, null);
                else if (!ids.Add(id))
                    add(E, F, $"Two VendO buttons use the ID {id}. Give each its own ID.", null, null);
                if ((b.name ?? "").Trim().Length == 0)
                    add(E, F, $"{who} has no name. Give it the name the button shows.", null, null);
                if (b.opens == VendoButtonOpens.Folder)
                {
                    if ((b.folder ?? "").Trim().Length == 0)
                        add(E, F, $"{who} opens a folder but names none. Name one such as game:ToolsAndToys or own:<folder ID>.", null, null);
                }
                else if (b.item == null)
                    add(E, F, $"{who} opens an item but names none. Choose one of the profile's items.", null, null);
                else
                {
                    var it = b.item.GetComponent<TubeKitItem>();
                    string itemId = it != null ? (it.id ?? "").Trim() : "";
                    if (it == null || !itemsById.TryGetValue(itemId, out var listedGo) || listedGo != b.item)
                        add(E, F, $"{who} opens {b.item.name}, which is not in the profile's items. Add it to the items, or choose another.", b.item, null);
                    else if (it.vendo == null || !it.vendo.listed)
                        add(E, F, $"{who} opens {b.item.name}, which the VendO does not list. Turn on Listed in its VendO part, or choose another item.", b.item, null);
                }
                if (b.picture != null)
                {
                    string file = ModSource.ButtonPictureFile(b);
                    string ext = Path.GetExtension(file);
                    if (ext != ".png" && ext != ".jpg" && ext != ".jpeg")
                        add(E, F, $"The picture of {what} must be a PNG or JPG file.", b.picture, null);
                    else if (VendoMath.IsModId(id) && !shipped.Add(file))
                        add(E, F, $"An extra file is also named {file}. Rename it, as the picture of {what} ships under that name.", b.picture, null);
                }
            }
        }

        /// <summary>
        /// Checks the profile, exports its item package, and writes tubekit.json and the plugin's source into the
        /// build folder. Runs no tool.
        /// </summary>
        internal static ModBuildResult Prepare(TubeKit.Unity.TubeKitModProfile profile)
        {
            var res = new ModBuildResult { FailedAt = ModStep.Export };
            res.Issues.AddRange(Check(profile));
            if (profile == null) return res;
            var p = profile;
            string build = res.BuildFolder = BuildFolder(p);
            if (res.Issues.HasErrors) return res;
            try
            {
                Directory.CreateDirectory(build);

                // the item package
                string items = Path.Combine(build, "items");
                ModSource.DeleteInside(build, items);
                var roots = new List<GameObject>();
                foreach (var go in p.items) if (go != null) roots.Add(go);
                ExportResult ex = null;
                if (roots.Count > 0 || LevelList.Any(p))
                {
                    ex = ItemExporter.Export(roots, items, new ExportOptions { Source = p.source ?? "", ConvertedItemsAreMine = p.convertedItemsAreMine, Profile = p, Levels = p.levels });
                    if (ex != null && ex.Issues != null) res.Issues.AddRange(ex.Issues);
                    if (ex == null || !ex.Ok || !File.Exists(Path.Combine(items, "items.json")))
                    {
                        if (!res.Issues.HasErrors) res.Issues.Error("The item package was not written. Check the items, then build again.", p);
                        return res;
                    }
                }
                else Directory.CreateDirectory(items);      // a mod of sound replacements alone: the folder holds sounds.json

                // the sound replacements, beside the item package, read by TubeKit by itself in the game
                if (!SoundExport.Write(p, items, res.Issues))
                {
                    if (!res.Issues.HasErrors) res.Issues.Error("The sound replacements were not written. Check them, then build again.", p);
                    return res;
                }

                // files shipped beside the DLL
                string bundles = Path.Combine(build, "bundles");
                ModSource.DeleteInside(build, bundles);
                var bundleList = new List<string>();
                foreach (var f in p.extraFiles ?? new List<string>())
                {
                    if (string.IsNullOrWhiteSpace(f)) continue;
                    string src = ModSource.FromProject(f);
                    string fileName = Path.GetFileName(src);
                    ModSource.CopyInto(build, src, Path.Combine(bundles, fileName));
                    bundleList.Add("bundles/" + fileName);
                }
                // the VendO buttons' pictures, beside the DLL as the generated plugin names them
                if (p.code == ModCodeMode.Generated)
                    foreach (var b in p.vendoButtons ?? new List<TubeKitVendoButton>())
                    {
                        string fileName = ModSource.ButtonPictureFile(b);
                        if (fileName == null) continue;
                        ModSource.CopyInto(build, ModSource.FromProject(AssetDatabase.GetAssetPath(b.picture)), Path.Combine(bundles, fileName));
                        bundleList.Add("bundles/" + fileName);
                    }

                // the source
                string srcFolder = Path.Combine(build, "src");
                ModSource.DeleteInside(build, srcFolder);
                Directory.CreateDirectory(srcFolder);
                if (p.code == ModCodeMode.Generated)
                {
                    string code = ModSource.CodeName(ModSource.AssemblyOf(p));
                    // the parts the mod has: the generated code names a part's TubeKit types and calls only when the mod
                    // has it, so a mod without levels runs on a TubeKit without them (ModSource.Parts)
                    var shaped = ModSource.ShapedGrips(ex?.Checked);
                    var parts = ModSource.PartsOf(p, ex?.Checked, shaped.Count > 0);
                    // the templates of those parts only, from this copy of the package: a mod without gloves needs no gloves template
                    var templates = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (var name in PackageCopy.Needed(parts))
                    {
                        string text = PackageCopy.Template(name);
                        if (text == null) res.Issues.Error(PackageCopy.MissingMessage(name), p);
                        templates[name] = text;
                    }
                    if (templates.ContainsValue(null)) return res;
                    string Tpl(string name) => templates.TryGetValue(name, out string t) ? t : null;
                    string plugin = Tpl(ModSource.PluginTemplate), suite = Tpl(ModSource.SuiteTemplate), guns = Tpl(ModSource.GunsTemplate),
                           hands = Tpl(ModSource.HandsTemplate), levelsPart = Tpl(ModSource.LevelsTemplate), buttonsPart = Tpl(ModSource.ButtonsTemplate),
                           glovesPart = Tpl(ModSource.GlovesTemplate), skinsPart = Tpl(ModSource.SkinsTemplate), gamePartsPart = Tpl(ModSource.GamePartsTemplate),
                           hubPart = Tpl(ModSource.HubTemplate);
                    ModSource.WriteText(Path.Combine(srcFolder, ModSource.PluginFile), ModSource.Fill(plugin, code, null, ModSource.VendoButtons(p), parts));
                    ModSource.WriteText(Path.Combine(srcFolder, ModSource.SuiteFile), ModSource.Fill(suite, code, null, null, parts));
                    // the second part of the suite: rounds, magazines, and guns fired
                    if (parts.Contains(ModSource.Guns))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.GunsFile), ModSource.Fill(guns, code, null, null, parts));
                    // the third: each shaped grab point shown with each hand, from the package as the reader read it
                    if (parts.Contains(ModSource.Hands))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.HandsFile), ModSource.Fill(hands, code, shaped, null, parts));
                    // the fourth: the levels made in the editor, loaded from the Hub
                    if (parts.Contains(ModSource.Levels))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.LevelsFile), ModSource.Fill(levelsPart, code, null, null, parts));
                    // the fifth: the profile's VendO buttons, looked for in the Hub and pressed in the Indoor Range
                    if (parts.Contains(ModSource.Buttons))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.ButtonsFile), ModSource.Fill(buttonsPart, code, null, null, parts));
                    // the sixth: each glove worn on the player's hands, its skin checked on both, and pictured
                    if (parts.Contains(ModSource.Gloves))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.GlovesFile), ModSource.Fill(glovesPart, code, null, null, parts));
                    // the seventh: each game item a skin names, spawned and its materials checked
                    if (parts.Contains(ModSource.Skins))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.SkinsFile), ModSource.Fill(skinsPart, code, null, null, parts));
                    // the eighth: each node with a game part, from the package as the reader read it
                    if (parts.Contains(ModSource.GameParts))
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.GamePartsFile), ModSource.Fill(gamePartsPart, code, null, null, parts, ModSource.GamePartLines(ex?.Checked)));
                    // the ninth: each item In The Hub And Facility, its unlock level and price, with the test's own config
                    // turning ModItemsInVault on (Arguments passes it to the runner)
                    string testConfig = Path.Combine(build, ModSource.TestConfigFolder);
                    ModSource.DeleteInside(build, testConfig);
                    if (parts.Contains(ModSource.Hub))
                    {
                        ModSource.WriteText(Path.Combine(srcFolder, ModSource.HubFile), ModSource.Fill(hubPart, code, null, null, parts));
                        ModSource.WriteText(Path.Combine(testConfig, ModSource.TestConfigFile), ModSource.TestConfigText);
                    }
                }
                else
                {
                    foreach (var kv in ModSource.SourceFiles(ModSource.FromProject(p.sourceFolder)))
                        ModSource.CopyInto(build, kv.Key, Path.Combine(srcFolder, kv.Value));
                }

                // README.md, LICENSE, tubekit.json
                var files = new List<string> { "README.md" };
                if (p.readme != null) ModSource.WriteText(Path.Combine(build, "README.md"), p.readme.text);
                else
                {
                    var itemNames = new List<string>();
                    foreach (var go in roots)
                    {
                        var it = go.GetComponent<TubeKitItem>();
                        if (it != null) itemNames.Add(string.IsNullOrWhiteSpace(it.displayName) ? it.id : it.displayName.Trim());
                    }
                    ModSource.WriteText(Path.Combine(build, "README.md"), ModSource.Readme(p, itemNames));
                }
                if (p.license != null)
                {
                    ModSource.WriteText(Path.Combine(build, "LICENSE"), p.license.text);
                    files.Add("LICENSE");
                }
                else ModSource.DeleteInside(build, Path.Combine(build, "LICENSE"));
                ModSource.WriteText(Path.Combine(build, "tubekit.json"),
                                    ModSource.TubeKitJson(p, ModSource.AssemblyOf(p), TubeKitSettings.RetubedFolder, bundleList, files));
                res.Ok = true;
            }
            catch (Exception e)
            {
                res.Issues.Error($"The build folder could not be written: {e.Message} Close what uses {build}, then build again.", p);
                res.Ok = false;
            }
            return res;
        }

        /// <summary>
        /// Prepare, then TubeKit's tools up to a step, waiting for each: Build compiles, Install compiles and copies
        /// into RETUBED, Package makes the players' zip, Test installs nothing and runs the mod's self-test in the game
        /// on the desktop, without sound, with saves of its own.
        /// </summary>
        internal static ModBuildResult Run(TubeKit.Unity.TubeKitModProfile profile, ModStep upTo, Action<string> onLine = null)
        {
            return Wait(Begin(profile, upTo), onLine);
        }

        /// <summary>
        /// The same as Run without waiting for the tool. On the main thread: Prepare (it exports, so it blocks), then the
        /// clean install when the step installs, then the tool is started. Call Poll from EditorApplication.update until
        /// Done. When Prepare fails or the tools are not ready, and for ModStep.Export, the job comes back Done.
        /// </summary>
        internal static ModJob Begin(TubeKit.Unity.TubeKitModProfile profile, ModStep upTo)
        {
            var job = new ModJob(upTo);
            var res = job.Result;
            var log = job.LogText;
            Header(log, profile, upTo);
            try
            {
                var prep = Prepare(profile);
                res.Ok = prep.Ok;
                res.FailedAt = prep.FailedAt;
                res.BuildFolder = prep.BuildFolder;
                res.Issues.AddRange(prep.Issues);
            }
            catch (Exception e)
            {
                res.Ok = false;
                res.Issues.Error("The export stopped with an error: " + e.Message, profile);
            }
            string build = res.BuildFolder;
            log.Append("\nStep: check and export\n");
            foreach (var i in res.Issues) job.Say(i.ToString());
            if (!res.Ok)
            {
                res.FailedAt = ModStep.Export;
                job.Say("Stopped: the profile or its items have errors.");
                return job.Complete();
            }
            job.Say("Wrote the TubeKit project in " + build);
            if (upTo == ModStep.Export) return job.Complete();

            if (!TubeKitSettings.Ready(out string why))
            {
                res.Ok = false;
                res.FailedAt = upTo;
                res.Issues.Error(why, profile);
                job.Say(why);
                return job.Complete();
            }

            // what the end of the run needs, taken now: the profile may change while the tool runs
            string guid = (profile.guid ?? "").Trim(), asm = ModSource.AssemblyOf(profile);
            string testOut = TestOut(profile, build);
            string resultsFile = profile.code == ModCodeMode.Generated ? guid + "." + ModSource.SuiteName + ".selftest.json" : null;
            string zipName = $"{ModSource.ZipNamespace(profile)}-{ModSource.PackageName(profile.modName)}-{(profile.version ?? "").Trim()}.zip";

            var args = Arguments(profile, upTo, build);
            log.Append("\nStep: ").Append(upTo.ToString().ToLowerInvariant()).Append('\n');
            if (upTo == ModStep.Install) CleanOldInstall(profile, build, res, job.Say);
            if (upTo == ModStep.Test && Directory.Exists(testOut))
                foreach (var old in Directory.GetFiles(testOut, "*.selftest.json")) ModSource.DeleteInside(build, old);

            job.OnEnd = tr =>
            {
                if (upTo == ModStep.Package) res.ZipPath = ZipOf(build, zipName, res.Log);
                if (upTo == ModStep.Test) ReadResults(testOut, resultsFile, res);
                if (tr.Ok)
                {
                    res.Ok = true;
                    if (upTo == ModStep.Install) RememberInstall(asm, guid, build);
                    job.Say(upTo == ModStep.Test ? $"Passed: {res.TestsPassed} checks." : "Done.");
                }
                else
                {
                    res.Ok = false;
                    res.FailedAt = upTo;
                    string what = tr.StartError ?? (tr.TimedOut ? "TubeKit's tools took too long and were stopped." :
                        upTo == ModStep.Test && res.TestsFailed > 0 ? $"The test in the game failed {res.TestsFailed} of {res.TestsPassed + res.TestsFailed} checks. The output names each one." :
                        $"TubeKit's {args[0]} stopped with exit code {tr.ExitCode}. The output above says why.");
                    res.Issues.Error(what);
                    job.Say(what);
                }
            };
            job.StartTool(args, build, upTo == ModStep.Test ? TestTimeout : upTo == ModStep.Package ? PackageTimeout : 900, TubeKitSettings.RetubedFolder);
            return job;
        }

        /// <summary>
        /// The content command (ContentList.RefreshArgs) as a job, in the project's folder. It starts the game on the
        /// desktop, without sound. When it succeeded, Poll reloads ContentList. Its Step is Export and it writes no
        /// build.log.
        /// </summary>
        internal static ModJob BeginContentRefresh()
        {
            var job = new ModJob(ModStep.Export);
            var res = job.Result;
            if (!TubeKitSettings.Ready(out string why))
            {
                res.Ok = false;
                res.Issues.Error(why);
                job.Say(why);
                return job.Complete();
            }
            job.OnEnd = tr =>
            {
                ContentList.Reload();
                res.Ok = tr.Ok && ContentList.Loaded;
                if (res.Ok) job.Say($"The content list has {ContentList.Ids(ContentList.Items).Count} items.");
                else
                {
                    string what = tr.StartError ?? (tr.TimedOut ? "The game took too long and was stopped." :
                        $"TubeKit's content stopped with exit code {tr.ExitCode}. The output above says why.");
                    res.Issues.Error(what);
                    job.Say(what);
                }
            };
            job.StartTool(ContentList.RefreshArgs(), TubeKitSettings.ProjectFolder, ToolRunner.DefaultTimeout(new[] { "content" }), TubeKitSettings.RetubedFolder);
            return job;
        }

        /// <summary>Polls a job until it is Done, with each line to onLine. For unattended runs: it blocks.</summary>
        internal static ModBuildResult Wait(ModJob job, Action<string> onLine = null)
        {
            while (true)
            {
                job.Poll();
                foreach (var line in job.TakeLines())
                {
                    if (onLine == null) continue;
                    try { onLine(line); } catch (Exception) { }
                }
                if (job.Done) return job.Result;
                Thread.Sleep(20);
            }
        }

        // ---- the steps

        /// <summary>The arguments of tubekit.py for a step, run in the build folder.</summary>
        internal static List<string> Arguments(TubeKit.Unity.TubeKitModProfile profile, ModStep step, string build)
        {
            switch (step)
            {
                case ModStep.Install: return new List<string> { "build", "--install" };
                // the packager builds the release itself, checks it, and installs the zip once into a temporary folder
                case ModStep.Package: return new List<string> { "package", "--out", Path.Combine(build, "dist") };
                case ModStep.Test:
                    // the runner's defaults: the window aside, no sound, a new save folder, only TubeKit and this mod
                    var a = new List<string> { "test" };
                    if (profile.code == ModCodeMode.Generated) { a.Add("--suite"); a.Add(ModSource.SuiteName); }
                    else if (!string.IsNullOrWhiteSpace(profile.testSuite)) { a.Add("--suite"); a.Add(profile.testSuite.Trim()); }
                    a.Add("--out");
                    a.Add(TestOut(profile, build));
                    // a mod with a Hub part: ModItemsInVault on for the test, in the runner's own config (never the player's)
                    string cfg = Path.Combine(build, ModSource.TestConfigFolder, ModSource.TestConfigFile);
                    if (profile.code == ModCodeMode.Generated && File.Exists(cfg)) { a.Add("--config"); a.Add(cfg); }
                    return a;
                default: return new List<string> { "build" };
            }
        }

        static string TestOut(TubeKit.Unity.TubeKitModProfile profile, string build)
        {
            string suite = profile.code == ModCodeMode.Generated ? ModSource.SuiteName
                : !string.IsNullOrWhiteSpace(profile.testSuite) ? Regex.Replace(profile.testSuite.Trim(), "[^A-Za-z0-9_.-]", "_") : "test";
            return Path.Combine(build, "selftest_out", suite);
        }

        /// <summary>The zip's path: from the packager's last line ("path.zip: N files, ..."), else as package.py names it.</summary>
        static string ZipOf(string build, string zipName, string output)
        {
            string found = null;
            foreach (var line in (output ?? "").Split('\n'))
            {
                var m = Regex.Match(line.Trim(), @"^(.+\.zip): \d+ files");
                if (m.Success) found = m.Groups[1].Value;
            }
            if (found != null && File.Exists(found)) return found;
            string named = Path.Combine(build, "dist", zipName);
            return File.Exists(named) ? named : null;
        }

        /// <summary>
        /// The results file of the test (tools\tk\results.py, format 1) into the result's counts and lines: the file
        /// named, or else the newest results file in the folder.
        /// </summary>
        static void ReadResults(string folder, string wanted, ModBuildResult res)
        {
            if (!Directory.Exists(folder)) return;
            string path = null;
            if (wanted != null && File.Exists(Path.Combine(folder, wanted))) path = Path.Combine(folder, wanted);
            else
            {
                DateTime newest = DateTime.MinValue;
                foreach (var f in Directory.GetFiles(folder, "*.selftest.json"))
                    if (File.GetLastWriteTimeUtc(f) > newest) { newest = File.GetLastWriteTimeUtc(f); path = f; }
            }
            if (path == null) return;
            try
            {
                var doc = PackageJson.Parse(File.ReadAllText(path, Encoding.UTF8));
                var kind = doc.Get("kind");
                if (kind == null || kind.Kind != JKind.String || kind.String != "tubekit-selftest") return;
                // the pictures, in the order taken: "pictures": [{"name", "file", "brightness"}], files in the same folder
                var pictures = doc.Get("pictures");
                if (pictures != null && pictures.Kind == JKind.Array)
                    foreach (var pic in pictures.Items)
                    {
                        string file = pic.Kind == JKind.Object ? Text(pic.Get("file")) : "";
                        if (file.Length == 0 || file.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) continue;
                        string full = Path.Combine(folder, file);
                        if (File.Exists(full) && !res.Pictures.Contains(full)) res.Pictures.Add(full);
                    }
                var checks = doc.Get("checks");
                if (checks == null || checks.Kind != JKind.Array) return;
                foreach (var c in checks.Items)
                {
                    if (c.Kind != JKind.Object) continue;
                    var ok = c.Get("ok");
                    bool passed = ok != null && ok.Kind == JKind.Bool && ok.Bool;
                    if (passed) res.TestsPassed++;
                    else res.TestsFailed++;
                    string what = Text(c.Get("what")), detail = Text(c.Get("detail"));
                    res.TestLines.Add((passed ? "PASS " : "FAIL ") + what + (detail.Length > 0 ? ": " + detail : ""));
                }
            }
            catch (Exception)
            {
                res.TestLines.Add("The results file " + path + " cannot be read.");
            }
        }

        static string Text(JValue v)
        {
            if (v == null || v.IsNull) return "";
            if (v.Kind == JKind.String) return v.String;
            if (v.Kind == JKind.Number) return v.Number.ToString(CultureInfo.InvariantCulture);
            if (v.Kind == JKind.Bool) return v.Bool ? "true" : "false";
            return "";
        }

        // ---- a clean install

        /// <summary>
        /// tubekit.py install copies into plugins\(assembly) and refuses only another copy with the same DLL name. A
        /// profile whose DLL was renamed would leave its old copy beside the new one, so the old plugin folder, named in
        /// last_install.json, is removed first: only when it sits directly in the plugins folder and holds the old DLL.
        /// </summary>
        static void CleanOldInstall(TubeKit.Unity.TubeKitModProfile p, string build, ModBuildResult res, Action<string> say)
        {
            string record = Path.Combine(build, LastInstallFile);
            string plugins = TubeKitSettings.PluginsFolder;
            if (!File.Exists(record) || plugins == null) return;
            string oldFolder, oldDll;
            try
            {
                var doc = PackageJson.Parse(File.ReadAllText(record, Encoding.UTF8));
                oldFolder = Text(doc.Get("folder"));
                oldDll = Text(doc.Get("dll"));
            }
            catch (Exception) { return; }
            string asm = ModSource.AssemblyOf(p);
            if (oldFolder.Length == 0 || oldFolder.Equals(asm, StringComparison.OrdinalIgnoreCase)) return;
            if (oldFolder.IndexOfAny(new[] { '\\', '/', ':' }) >= 0 || oldFolder == "." || oldFolder == "..") return;
            if (oldDll.Length == 0 || oldDll.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return;
            string old = Path.Combine(plugins, oldFolder);
            if (!Directory.Exists(old)) return;
            if (!Path.GetFullPath(Path.GetDirectoryName(Path.GetFullPath(old))).Equals(Path.GetFullPath(plugins).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)) return;
            if (!File.Exists(Path.Combine(old, oldDll))) return;
            if ((File.GetAttributes(old) & FileAttributes.ReparsePoint) != 0) return;
            try
            {
                Directory.Delete(old, true);
                say($"Removed the earlier install of this mod: plugins\\{oldFolder}.");
            }
            catch (Exception e)
            {
                string msg = $"The earlier install in plugins\\{oldFolder} could not be removed ({e.Message}). Close the game, or uninstall it on the Mods page.";
                res.Issues.Warning(msg, p);
                say(msg);
            }
        }

        static void RememberInstall(string asm, string guid, string build)
        {
            try
            {
                ModSource.WriteText(Path.Combine(build, LastInstallFile),
                    "{\n  \"folder\": " + ModSource.Q(asm) + ",\n  \"dll\": " + ModSource.Q(asm + ".dll") + ",\n  \"guid\": " + ModSource.Q(guid)
                    + ",\n  \"installed\": " + ModSource.Q(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)) + "\n}\n");
            }
            catch (Exception) { }
        }

        // ---- the log

        static void Header(StringBuilder log, TubeKit.Unity.TubeKitModProfile p, ModStep upTo)
        {
            var head = new StringBuilder();
            head.Append("TubeKit for Unity: ").Append(upTo).Append('\n');
            head.Append("Date: ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\n');
            if (p != null)
            {
                head.Append("Profile: ").Append(AssetDatabase.GetAssetPath(p)).Append('\n');
                head.Append("GUID: ").Append(p.guid).Append('\n');
                head.Append("Name: ").Append(p.modName).Append('\n');
                head.Append("Version: ").Append(p.version).Append('\n');
                head.Append("Author: ").Append(p.author).Append('\n');
                head.Append("Namespace: ").Append(ModSource.ZipNamespace(p)).Append('\n');
                head.Append("Assembly: ").Append(ModSource.AssemblyOf(p)).Append('\n');
                head.Append("TubeKit: ").Append(p.tubeKitVersion).Append('\n');
                head.Append("Code: ").Append(p.code).Append(p.code == ModCodeMode.OwnSource ? " (" + p.sourceFolder + ")" : "").Append('\n');
                var names = new List<string>();
                foreach (var go in p.items ?? new List<GameObject>()) names.Add(go != null ? go.name : "(empty)");
                head.Append("Items: ").Append(string.Join(", ", names)).Append('\n');
                head.Append("Extra files: ").Append(string.Join(", ", p.extraFiles ?? new List<string>())).Append('\n');
                var buttons = new List<string>();
                foreach (var b in p.vendoButtons ?? new List<TubeKitVendoButton>())
                    if (b != null) buttons.Add(b.id + (b.sandboxOnly ? " (sandbox only)" : " (everywhere)"));
                head.Append("VendO buttons: ").Append(buttons.Count > 0 ? string.Join(", ", buttons) : "none").Append('\n');
                head.Append("Converted items are mine: ").Append(p.convertedItemsAreMine ? "yes" : "no").Append('\n');
            }
            head.Append("RETUBED: ").Append(TubeKitSettings.RetubedFolder).Append('\n');
            head.Append("Tools: ").Append(TubeKitSettings.ToolScript ?? "not found").Append('\n');
            log.Insert(0, head.ToString());
        }

        /// <summary>build.log in the build folder: the header, each step, every line, the test's checks, the result.</summary>
        internal static void WriteLog(ModBuildResult res, StringBuilder log)
        {
            if (res.TestLines.Count > 0)
            {
                log.Append("\nThe test's checks:\n");
                foreach (var l in res.TestLines) log.Append(l).Append('\n');
            }
            log.Append("\nResult: ").Append(res.Ok ? "done" : "failed at " + StepTools.StepName(res.FailedAt)).Append('\n');
            if (string.IsNullOrEmpty(res.BuildFolder)) return;
            try { ModSource.WriteText(Path.Combine(res.BuildFolder, LogFile), log.ToString()); }
            catch (Exception) { }
        }
    }

    /// <summary>
    /// A profile's steps (ModBuild.Begin) or the content refresh (ModBuild.BeginContentRefresh) without blocking the
    /// editor. Every member is for the main thread. Call Poll from EditorApplication.update until Done.
    /// </summary>
    internal sealed class ModJob
    {
        readonly List<string> pending = new List<string>();
        readonly StringBuilder toolOutput = new StringBuilder();
        ToolJob tool;
        bool cancelled;

        internal ModJob(ModStep step)
        {
            Step = step;
            Result = new ModBuildResult { FailedAt = step };
        }

        /// <summary>The step the job goes up to. A content refresh says Export.</summary>
        internal ModStep Step { get; }

        internal bool Done { get; private set; }

        /// <summary>Filled as the job goes. Complete once Done.</summary>
        internal ModBuildResult Result { get; }

        /// <summary>The tool's command line to show, without full paths, such as "tubekit.py build --install". Empty when no tool runs.</summary>
        internal string CommandLine { get; private set; } = "";

        /// <summary>True when Cancel stopped it.</summary>
        internal bool Cancelled { get { return cancelled; } }

        /// <summary>build.log as it grows.</summary>
        internal StringBuilder LogText { get; } = new StringBuilder();

        /// <summary>Runs once on the main thread when the tool ended, before Done, with its result.</summary>
        internal Action<ToolResult> OnEnd;

        /// <summary>The lines since the last call, in order: the steps, the issues, the tool's command line ("&gt; " first), and everything the tool printed.</summary>
        internal List<string> TakeLines()
        {
            var lines = new List<string>(pending);
            pending.Clear();
            return lines;
        }

        /// <summary>Main thread: takes the tool's new lines, and once it ended reads its results, writes build.log, and sets Done.</summary>
        internal void Poll()
        {
            if (Done || tool == null) return;
            ToolLines();
            if (!tool.Done) return;
            ToolLines();
            var tr = tool.Result ?? new ToolResult { ExitCode = -1, StartError = "The tool's result is missing." };
            Result.Log = toolOutput.ToString();
            try { OnEnd?.Invoke(tr); }
            catch (Exception e)
            {
                Result.Ok = false;
                Result.Issues.Error("The tool's results could not be read: " + e.Message);
            }
            Complete();
        }

        /// <summary>Ends the tool and everything it started. The result says stopped. Safe at any time, and more than once.</summary>
        internal void Cancel()
        {
            if (Done || cancelled) return;
            cancelled = true;
            try { tool?.Cancel(); } catch (Exception) { }
            try { ToolLines(); } catch (Exception) { }
            Result.Log = toolOutput.ToString();
            Result.Ok = false;
            Result.FailedAt = Step;
            Result.Issues.Error("Stopped before the end.");
            Say("Stopped.");
            Complete();
        }

        // ---- for ModBuild

        internal void Say(string line)
        {
            LogText.Append(line).Append('\n');
            pending.Add(line);
        }

        internal ModJob Complete()
        {
            if (Done) return this;
            if (Step != ModStep.Export || !string.IsNullOrEmpty(Result.BuildFolder)) ModBuild.WriteLog(Result, LogText);
            Done = true;
            return this;
        }

        internal void StartTool(IList<string> args, string folder, int timeoutSeconds, string retubed)
        {
            CommandLine = Shown(args, folder, retubed);
            Say("> " + CommandLine);
            tool = ToolRunner.Start(args, folder, timeoutSeconds);
        }

        void ToolLines()
        {
            foreach (var line in tool.TakeLines())
            {
                if (toolOutput.Length > 0) toolOutput.Append('\n');
                toolOutput.Append(line);
                Say(line);
            }
        }

        /// <summary>The command line for people: paths in the working folder relative to it, the RETUBED folder as &lt;RETUBED&gt;.</summary>
        static string Shown(IList<string> args, string folder, string retubed)
        {
            var sb = new StringBuilder("tubekit.py");
            foreach (var a in args)
            {
                string s = a;
                try
                {
                    if (!string.IsNullOrEmpty(retubed) && Path.IsPathRooted(a) && ModSource.IsInside(a, retubed) && !ModSource.IsInside(a, folder))
                        s = "<RETUBED>" + Path.GetFullPath(a).Substring(Path.GetFullPath(retubed).TrimEnd('\\', '/').Length);
                    else if (Path.IsPathRooted(a) && ModSource.IsInside(a, folder))
                        s = Path.GetFullPath(a).Substring(Path.GetFullPath(folder).TrimEnd('\\', '/').Length).TrimStart('\\', '/');
                    if (s.Length == 0) s = ".";
                }
                catch (Exception) { s = a; }
                sb.Append(' ').Append(ToolRunner.Quote(s));
            }
            return sb.ToString();
        }
    }
}
