// Offline test of the Tasks module (no Unity, no game): src\Tasks\TaskTypes.cs and src\Tasks\Backend\*.cs except
// TasksBackend.cs, with src\Core\GameInfo.cs and TubeKitInfo.cs, compiled with the game's Newtonsoft.Json and run on
// RETUBED's .NET by test_tasks.py.
//
//     dotnet TasksTest.dll <scratch folder> <python.exe> <tk_run.py> <fake_converter.py>
//     dotnet TasksTest.dll hold <cache folder> <seconds>      (a second "copy of the game" that holds the lock)
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using TubeKit;
using TubeKit.Backend;

static class TasksTest
{
    static int pass, fail;
    static string python, runner, converter;

    static bool Check(string what, bool ok, string detail = "")
    {
        detail = detail ?? "";
        if (ok) pass++; else fail++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
        return ok;
    }

    static int Main(string[] args)
    {
        if (args.Length >= 3 && args[0] == "hold") return Hold(args[1], double.Parse(args[2], System.Globalization.CultureInfo.InvariantCulture));
        string root = Path.GetFullPath(args.Length > 0 ? args[0] : "scratch");
        python = args.Length > 1 ? args[1] : null;
        runner = args.Length > 2 ? args[2] : null;
        converter = args.Length > 3 ? args[3] : null;
        Directory.CreateDirectory(root);
        try
        {
            CacheStates(Fresh(root, "states"));
            RunTimeFiles(Fresh(root, "runtime"));
            Ours(Fresh(root, "ours"));
            Locks(Fresh(root, "locks"));
            Leftovers(Fresh(root, "leftovers"));
            Commits(Fresh(root, "commit"));
            Moves(Fresh(root, "moves"));
            Relay();
            Quoting();
            Runs(Fresh(root, "runs"));
        }
        catch (Exception e)
        {
            Check("the test ran to the end", false, e.ToString());
        }
        Console.WriteLine($"{pass} passed, {fail} failed");
        return fail == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------------------------------------ helpers

    static string Fresh(string root, string name)
    {
        var d = Path.Combine(root, name);
        if (Directory.Exists(d)) Directory.Delete(d, true);
        Directory.CreateDirectory(d);
        return d;
    }

    const int Format = 8;
    const string Min = "2.11.0";
    static readonly List<string> Rt = new List<string> { "vendo_*.png", "runtime/*" };

    /// <summary>a cache as the original mod's extractor writes it (field names included)</summary>
    static void MakeCache(string dir, int format = Format, string producer = "2.11.0", bool complete = true, bool manifest = true,
                          Dictionary<string, int> extra = null)
    {
        Directory.CreateDirectory(Path.Combine(dir, "tex"));
        File.WriteAllText(Path.Combine(dir, "scene.json"), "{}");
        File.WriteAllBytes(Path.Combine(dir, "tex", "a.f45t"), new byte[123]);
        File.WriteAllText(Path.Combine(dir, "extract_log.txt"), "log");
        if (!manifest) return;
        var files = "\"scene.json\": {\"size\": 2, \"sha256\": \"x\"}, \"tex/a.f45t\": {\"size\": 123, \"sha256\": \"y\"}";
        if (extra != null)
            foreach (var kv in extra) files += $", \"{kv.Key}\": {{\"size\": {kv.Value}, \"sha256\": \"z\"}}";
        File.WriteAllText(Path.Combine(dir, "manifest.json"),
            "{\"format\": " + format + ", \"extractor\": \"" + producer + "\", \"complete\": " + (complete ? "true" : "false") +
            ", \"total_bytes\": 125, \"files\": {" + files + "}}");
    }

    static CacheFolder Folder(string path, int format = Format, string min = Min) =>
        Make(path, new CacheOptions { Format = format, MinProducer = min });

    static CacheFolder Make(string path, CacheOptions o) =>
        (CacheFolder)typeof(CacheFolder).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null, new[] { typeof(string), typeof(CacheOptions) }, null).Invoke(new object[] { path, o });

    // ------------------------------------------------------------------------------------------------ the check

    static void CacheStates(string b)
    {
        string c = Path.Combine(b, "Mod");
        var f = Folder(c);
        Check("missing cache", f.Check() == "there is no cache yet", f.Check());
        MakeCache(c, manifest: false);
        Check("partial cache: no manifest", f.Check() == "the cache is incomplete", f.Check());
        MakeCache(c, complete: false);
        Check("partial cache: manifest not complete", f.Check() == "the cache is incomplete", f.Check());
        File.WriteAllText(Path.Combine(c, "manifest.json"), "{\"format\": 8, \"compl");
        Check("partial cache: manifest cut short", f.Check() == "the cache is incomplete", f.Check());
        MakeCache(c, format: 7);
        Check("old format", f.Check()?.Contains("older version") == true, f.Check());
        MakeCache(c, format: 9);
        Check("newer format", f.Check()?.Contains("newer version") == true, f.Check());
        MakeCache(c, producer: "2.10.9");
        Check("old producer", f.Check()?.Contains("older version") == true, f.Check());
        MakeCache(c, producer: "2.11.0");
        Check("good cache (the original mod's manifest as it is)", f.Check() == null && f.IsGood, f.Check() ?? "");
        Check("any producer when MinProducer is null", Folder(c, Format, null).Check() == null);
        MakeCache(c, producer: "");
        Check("no producer with a minimum", f.Check()?.Contains("older version") == true, f.Check());
        MakeCache(c);
        File.WriteAllBytes(Path.Combine(c, "tex", "a.f45t"), new byte[122]);
        Check("damaged cache: wrong size", f.Check()?.Contains("damaged (tex/a.f45t") == true, f.Check());
        File.Delete(Path.Combine(c, "tex", "a.f45t"));
        Check("damaged cache: missing file", f.Check()?.Contains("damaged (tex/a.f45t") == true, f.Check());
        MakeCache(c);
        Check("total bytes", CacheStore.TotalBytes(c) == 125);
    }

    static void RunTimeFiles(string b)
    {
        Check("pattern: top-level vendo_*.png", CacheStore.IsRunTimeFile("vendo_thing_3x1.png", Rt));
        Check("pattern: vendo_*.png only at the top", !CacheStore.IsRunTimeFile("sub/vendo_thing.png", Rt));
        Check("pattern: runtime/ anything below", CacheStore.IsRunTimeFile("runtime/a/b/c.bin", Rt) && CacheStore.IsRunTimeFile("runtime\\x.png", Rt));
        Check("pattern: not runtime2/", !CacheStore.IsRunTimeFile("runtime2/x.png", Rt));
        Check("pattern: any case", CacheStore.IsRunTimeFile("VENDO_A.PNG", Rt));
        Check("pattern: not other files", !CacheStore.IsRunTimeFile("scene.json", Rt) && !CacheStore.IsRunTimeFile("vendo_a.jpg", Rt));
        Check("pattern: no patterns", !CacheStore.IsRunTimeFile("vendo_a.png", new List<string>()) && !CacheStore.IsRunTimeFile("vendo_a.png", null));

        string c = Path.Combine(b, "Mod");
        var extra = new Dictionary<string, int> { ["vendo_light_1.png"] = 500, ["runtime/icons/x.png"] = 300 };
        var f = Folder(c);
        MakeCache(c, extra: extra);
        Check("run-time files absent", f.Check() == null, f.Check() ?? "");
        File.WriteAllBytes(Path.Combine(c, "vendo_light_1.png"), new byte[500]);
        Directory.CreateDirectory(Path.Combine(c, "runtime", "icons"));
        File.WriteAllBytes(Path.Combine(c, "runtime", "icons", "x.png"), new byte[300]);
        Check("run-time files present", f.Check() == null, f.Check() ?? "");
        File.WriteAllBytes(Path.Combine(c, "vendo_light_1.png"), new byte[17]);
        File.WriteAllBytes(Path.Combine(c, "runtime", "icons", "x.png"), new byte[3]);
        Check("run-time files truncated", f.Check() == null, f.Check() ?? "");
        File.WriteAllBytes(Path.Combine(c, "vendo_light_1.png"), new byte[0]);
        File.WriteAllBytes(Path.Combine(c, "runtime", "icons", "x.png"), new byte[0]);
        Check("run-time files empty", f.Check() == null, f.Check() ?? "");
        var strict = Make(c, new CacheOptions { Format = Format, MinProducer = Min, RunTimeFiles = new List<string>() });
        Check("without run-time patterns the same files count", strict.Check()?.Contains("damaged") == true, strict.Check());
        string d = Path.Combine(b, "Nested");
        MakeCache(d, extra: new Dictionary<string, int> { ["sub/vendo_a.png"] = 5 });
        Check("a nested vendo_ file is data", Folder(d).Check()?.Contains("damaged (sub/vendo_a.png") == true, Folder(d).Check());
    }

    static void Ours(string b)
    {
        string c = Path.Combine(b, "Mod");
        Check("ours: missing", Folder(c).IsOurs);
        Directory.CreateDirectory(c);
        Check("ours: empty", Folder(c).IsOurs);
        File.WriteAllText(Path.Combine(c, "manifest.json"), "{}");
        Check("ours: a manifest", Folder(c).IsOurs);
        File.Delete(Path.Combine(c, "manifest.json"));
        File.WriteAllText(Path.Combine(c, "extract_log.txt"), "x");
        Check("ours: a converter's log", Folder(c).IsOurs);
        File.Delete(Path.Combine(c, "extract_log.txt"));
        File.WriteAllText(Path.Combine(c, "my photos.txt"), "x");
        Check("not ours: other files", !Folder(c).IsOurs);
    }

    // ------------------------------------------------------------------------------------------------ the lock

    static void Locks(string b)
    {
        string c = Path.Combine(b, "Mod");
        var f = Folder(c);
        var l1 = f.TryLock();
        Check("lock taken", l1 != null && File.Exists(c + ".lock"));
        Check("a second lock in the same game is refused", f.TryLock() == null);
        l1.Dispose();
        var l2 = f.TryLock();
        Check("lock taken again after release", l2 != null);
        l2?.Dispose();
        Check("a lock file left over (stale) is taken", File.Exists(c + ".lock") && Folder(c).TryLock() is IDisposable l3 && Dispose(l3));
        using (var other = HoldElsewhere(c, 3))
        {
            Check("another process holds the lock", other != null);
            Check("lock refused while another process holds it", f.TryLock() == null);
            other?.WaitForExit(10000);
        }
        var l4 = f.TryLock();
        Check("lock free after the other process ended", l4 != null);
        l4?.Dispose();
    }

    static bool Dispose(IDisposable d) { d.Dispose(); return true; }

    /// <summary>this test program again, as a second copy of the game holding the lock for some seconds</summary>
    static Process HoldElsewhere(string cache, double seconds)
    {
        var self = typeof(TasksTest).Assembly.Location;
        var dotnet = Process.GetCurrentProcess().MainModule.FileName;
        var psi = new ProcessStartInfo(dotnet, ChildProcess.Quote(new[] { self, "hold", cache, seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) }))
        { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        var p = Process.Start(psi);
        var line = p.StandardOutput.ReadLine();
        if (line != "held") { try { p.Kill(); } catch (Exception) { } return null; }
        return p;
    }

    static int Hold(string cache, double seconds)
    {
        var l = CacheStore.TryLock(cache);
        if (l == null) { Console.WriteLine("busy"); return 1; }
        Console.WriteLine("held");
        Console.Out.Flush();
        Thread.Sleep(TimeSpan.FromSeconds(seconds));
        l.Dispose();
        return 0;
    }

    // ------------------------------------------------------------------------------------------------ folders

    static void Leftovers(string b)
    {
        string c = Path.Combine(b, "Mod");
        MakeCache(c);
        foreach (var n in new[] { ".new-123", ".new-456", ".old", ".other" })
        {
            Directory.CreateDirectory(c + n);
            File.WriteAllText(Path.Combine(c + n, "x.bin"), "half");
        }
        var left = CacheStore.CleanLeftovers(c);
        Check("leftovers deleted", left.Count == 0 && !Directory.Exists(c + ".new-123") && !Directory.Exists(c + ".new-456") && !Directory.Exists(c + ".old"));
        Check("other folders and the cache kept", Directory.Exists(c + ".other") && Folder(c).IsGood);
        Directory.CreateDirectory(c + ".new-789");
        using (File.Open(Path.Combine(c + ".new-789", "busy.bin"), FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var busy = CacheStore.CleanLeftovers(c);
            Check("a leftover in use is reported", busy.Count == 1 && busy[0].EndsWith(".new-789"));
        }
        CacheStore.CleanLeftovers(c);
        Check("temp folder name", CacheStore.TempDir(c, 42) == Path.GetFullPath(c) + ".new-42");
    }

    static void Commits(string b)
    {
        string c = Path.Combine(b, "Mod");
        string t = c + ".new-1";
        MakeCache(t);
        CacheStore.Commit(t, c);
        Check("commit with no old cache", Folder(c).IsGood && !Directory.Exists(t) && !Directory.Exists(c + ".old"));
        File.WriteAllText(Path.Combine(c, "marker_old.txt"), "old");
        MakeCache(t);
        File.WriteAllText(Path.Combine(t, "marker_new.txt"), "new");
        CacheStore.Commit(t, c);
        Check("commit replaces the old cache", File.Exists(Path.Combine(c, "marker_new.txt")) && !File.Exists(Path.Combine(c, "marker_old.txt")) && !Directory.Exists(c + ".old"));
        // the second move fails: the old cache comes back
        try { CacheStore.Commit(c + ".new-missing", c); Check("commit of a missing folder throws", false); }
        catch (Exception) { Check("commit rolls back when the move fails", Folder(c).IsGood && File.Exists(Path.Combine(c, "marker_new.txt")) && !Directory.Exists(c + ".old")); }
        string mine = Path.Combine(b, "Player");
        Directory.CreateDirectory(mine);
        File.WriteAllText(Path.Combine(mine, "my photos.txt"), "keep me");
        MakeCache(t);
        try { CacheStore.Commit(t, mine); Check("commit into a folder that is not ours throws", false); }
        catch (IOException e) { Check("a folder that is not ours is never replaced", e.Message == CacheStore.OtherFiles && File.Exists(Path.Combine(mine, "my photos.txt"))); }
    }

    static void Moves(string b)
    {
        var lines = new List<string>();
        string old = Path.Combine(b, "OldName"), now = Path.Combine(b, "NewName");
        MakeCache(old);
        File.WriteAllText(old + ".task_log.txt", "old log");
        File.WriteAllText(old + ".lock", "");
        var f = Folder(now);
        f.InfoLine = lines.Add;
        f.WarningLine = lines.Add;
        Check("migration moves an old cache", f.MoveFrom(old) && f.IsGood && !Directory.Exists(old));
        Check("migration moves the kept log and deletes the old lock", File.Exists(now + ".task_log.txt") && !File.Exists(old + ".lock"));
        Check("migration writes one line", lines.Count == 1 && lines[0].StartsWith("Moved the cache from "), string.Join(" | ", lines));
        MakeCache(old);
        Check("no migration when the new cache exists", !f.MoveFrom(old) && Directory.Exists(old));
        Directory.Delete(now, true);
        Directory.CreateDirectory(now);
        Check("migration into an empty folder", f.MoveFrom(old) && f.IsGood);
        Check("no migration from a missing folder", !f.MoveFrom(Path.Combine(b, "Nothing")));
        string notOurs = Path.Combine(b, "Photos");
        Directory.CreateDirectory(notOurs);
        File.WriteAllText(Path.Combine(notOurs, "a.jpg"), "x");
        Directory.Delete(now, true);
        Check("no migration from a folder that is not ours", !f.MoveFrom(notOurs) && File.Exists(Path.Combine(notOurs, "a.jpg")));
        MakeCache(old);
        lines.Clear();
        using (var other = HoldElsewhere(old, 2))
        {
            Check("migration fails while another program writes the old cache", other != null && !f.MoveFrom(old) && Directory.Exists(old));
            Check("one warning when it could not move", lines.Count == 1 && lines[0].Contains("could not be moved"), string.Join(" | ", lines));
            other?.WaitForExit(10000);
        }
        using (var held = f.TryLock())
            Check("migration while this game holds the new cache's lock", f.MoveFrom(old) && f.IsGood);
    }

    // ------------------------------------------------------------------------------------------------ relay

    static void Relay()
    {
        var r = new ProgressRelay("Converting the levels", "@@TK ", 2.0);
        Check("clock", ProgressRelay.Clock(5) == "5 s" && ProgressRelay.Clock(65) == "1 min 05 s" && ProgressRelay.Clock(600) == "10 min 00 s");
        Check("detail lines say nothing", r.Line("reading file 1", 0).Count == 0);
        var o = r.Line("@@TK say Found H3VR in D:\\Games", 0.1);
        Check("say", o.Count == 1 && o[0].Level == ProgressRelay.Level.Info && o[0].Text == "Found H3VR in D:\\Games");
        o = r.Line("@@TK warn Low disk space", 0.2);
        Check("warn", o.Count == 1 && o[0].Level == ProgressRelay.Level.Warning && o[0].Text == "Low disk space");
        o = r.Line("@@TK stage 0 50 10 reading textures", 1.0);
        Check("a stage gives a line at once", o.Count == 1 && o[0].Text == "Converting the levels: reading textures, 0%, 1 s", o.Count > 0 ? o[0].Text : "none");
        Check("no line before the gap", r.Tick(2.0).Count == 0);
        o = r.Tick(3.5);
        Check("the percent moves along the stage's time", o.Count == 1 && o[0].Text == "Converting the levels: reading textures, 12%, 4 s", o.Count > 0 ? o[0].Text : "none");
        Check("percent stops short of the stage's end", r.Percent(100) == 47, r.Percent(100).ToString());
        r.Tick(100);
        Check("no line when nothing moved, before 10 s", r.Tick(105).Count == 0);
        Check("a line at least every 10 s", r.Tick(110.1).Count == 1);
        o = r.Line("@@TK stage 50 100 5 writing", 111);
        Check("a new stage waits for the gap", o.Count == 0);
        o = r.Tick(112.2);
        Check("the next stage", o.Count == 1 && o[0].Text.StartsWith("Converting the levels: writing, 62%"), o.Count > 0 ? o[0].Text : "none");
        for (int i = 0; i < 30; i++) r.Line("detail " + i, 112);
        var tail = r.Tail;
        Check("the tail keeps the last 15 detail lines", tail.Count == 15 && tail[0] == "detail 15" && tail[14] == "detail 29");
        r.Line("@@TK done 81.5", 113);
        Check("done", r.DoneSeconds == 81.5 && r.Tick(130).Count == 0);
        var f = new ProgressRelay("X");
        f.Line("@@TK stage 0 100 5 a", 0);
        f.Line("@@TK fail H3VR was not found", 1);
        Check("fail", f.Failure == "H3VR was not found" && f.Tick(20).Count == 0);
        var g = new ProgressRelay("Y", "@@F45 ", 0.5);
        Check("a custom tag", g.Line("@@F45 say hello", 0).Count == 1 && g.Line("@@TK say hello", 0).Count == 0);
        var h = new ProgressRelay("Z", "@@TK ", 0.5);
        Check("a bad stage line is ignored", h.Line("@@TK stage x y z name", 0).Count == 0 && h.StageName == null);
        Check("a C# stage", h.Stage("baking", 10, 20, 4, 1).Count == 1 && h.Percent(3) == 15);
    }

    static void Quoting()
    {
        Check("quote: plain", ChildProcess.Quote(new[] { "a", "b" }) == "a b");
        Check("quote: spaces", ChildProcess.Quote(new[] { "C:\\RETUBED folder\\x.py" }) == "\"C:\\RETUBED folder\\x.py\"");
        Check("quote: trailing backslash", ChildProcess.Quote(new[] { "C:\\a b\\" }) == "\"C:\\a b\\\\\"");
        Check("quote: quote", ChildProcess.Quote(new[] { "say \"hi\"" }) == "\"say \\\"hi\\\"\"");
        Check("quote: empty", ChildProcess.Quote(new[] { "" }) == "\"\"");
        var a = ChildProcess.PythonArguments("tk_run.py", "conv.py", null, new[] { "--mode", "ok" }, "C:\\c.new-5", 5);
        Check("python arguments", string.Join(" ", a) == "-E -s -B -u -X utf8 tk_run.py conv.py --mode ok --out C:\\c.new-5 --parent-pid 5", string.Join(" ", a));
        a = ChildProcess.PythonArguments("tk_run.py", "conv.py", null, null, null, 7);
        Check("python arguments without a cache", string.Join(" ", a) == "-E -s -B -u -X utf8 tk_run.py conv.py --parent-pid 7");
        a = ChildProcess.PythonArguments("tk_run.py", null, "tubekit_py", new[] { "convert", "r.json", "--no-lock" }, "C:\\c.new-5", 5);
        Check("python arguments for a module", string.Join(" ", a) == "-E -s -B -u -X utf8 tk_run.py -m tubekit_py convert r.json --no-lock --out C:\\c.new-5 --parent-pid 5", string.Join(" ", a));
        a = ChildProcess.PythonArguments("tk_run.py", null, "tubekit_py", new[] { "find-h3vr" }, null, 5, false);
        Check("python arguments without --parent-pid", string.Join(" ", a) == "-E -s -B -u -X utf8 tk_run.py -m tubekit_py find-h3vr");
    }

    // ------------------------------------------------------------------------------------------------ whole tasks

    sealed class Game
    {
        internal readonly BlockingCollection<Action> main = new BlockingCollection<Action>();
        internal readonly List<string> log = new List<string>();
        internal int mainThread = Thread.CurrentThread.ManagedThreadId;
        internal bool callbacksOnMain = true;

        internal TaskEnv Env(string pluginFolder)
        {
            return new TaskEnv
            {
                Info = s => Add("info: " + s),
                Warning = s => Add("warning: " + s),
                Error = s => Add("error: " + s),
                Debug = s => Add("debug: " + s),
                Post = a => main.Add(a),
                Guard = (what, a) =>
                {
                    if (Thread.CurrentThread.ManagedThreadId != mainThread) callbacksOnMain = false;
                    try { a(); return true; } catch (Exception e) { Add($"error: {what} failed: {e.Message}"); return false; }
                },
                Python = python,
                Runner = runner,
                PluginFolder = pluginFolder,
                LockRetrySeconds = 0.3,
                TickMilliseconds = 50,
            };
        }

        void Add(string s) { lock (log) log.Add(s); }

        internal string[] Lines { get { lock (log) return log.ToArray(); } }

        /// <summary>pumps the "main thread" until every task has finished and its callbacks ran</summary>
        internal bool Pump(Func<bool> done, double seconds)
        {
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed.TotalSeconds < seconds)
            {
                if (main.TryTake(out var a, 20)) a();
                else if (done()) return true;
            }
            return done();
        }
    }

    static TubeTask NewTask(TaskDefinition d) =>
        (TubeTask)typeof(TubeTask).GetConstructor(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
            null, new[] { typeof(TaskDefinition) }, null).Invoke(new object[] { d });

    sealed class Started
    {
        internal TubeTask Task;
        internal TaskRunner Runner;
        internal bool Finished, Succeeded, Failed;
        internal int Order;
    }

    static Started Start(Game g, TaskDefinition d, string plugin)
    {
        var s = new Started();
        d.OnSucceeded = t => { s.Succeeded = true; s.Order = s.Order * 10 + 1; };
        d.OnFailed = t => { s.Failed = true; s.Order = s.Order * 10 + 1; };
        s.Task = NewTask(d);
        s.Task.Finished += t => { s.Finished = true; s.Order = s.Order * 10 + 2; };
        s.Runner = new TaskRunner(s.Task, g.Env(plugin));
        s.Task.Runner = s.Runner;
        s.Runner.Begin();
        return s;
    }

    static Started StartIn(Game g, TaskDefinition d, string plugin) => Start(g, d, plugin);

    static void WriteCache(string folder)
    {
        File.WriteAllBytes(Path.Combine(folder, "a.bin"), new byte[10]);
        File.WriteAllText(Path.Combine(folder, "manifest.json"), "{\"format\": 1, \"extractor\": \"1.0.0\", \"complete\": true, \"total_bytes\": 10, \"files\": {\"a.bin\": {\"size\": 10}}}");
    }

    static TaskDefinition Py(string name, CacheFolder cache, params string[] args) => new TaskDefinition
    {
        Name = name,
        Cache = cache,
        Python = new PythonRun { Script = converter, Arguments = args.ToList() },
    };

    /// <summary>a folder named name.something beside the cache (Windows' "name.*" also matches "name" itself)</summary>
    static bool Leftover(string b, string name) =>
        Directory.GetDirectories(b).Any(d => Path.GetFileName(d).StartsWith(name + ".", StringComparison.OrdinalIgnoreCase));

    static bool Running(int pid)
    {
        try { var p = Process.GetProcessById(pid); return !p.HasExited; }
        catch (Exception) { return false; }
    }

    static void Runs(string b)
    {
        bool havePython = python != null && File.Exists(python) && runner != null && File.Exists(runner) && converter != null && File.Exists(converter);
        string plugin = Path.Combine(b, "plugin");
        string modFolder = converter != null ? Path.GetDirectoryName(Path.GetDirectoryName(Path.GetFullPath(converter))) : plugin;
        Directory.CreateDirectory(plugin);
        var opts = new CacheOptions { Format = 1, MinProducer = "1.0.0" };

        // a C# work with a cache: it writes into Cache.Path + ".new-" + pid
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "CSharp"), opts);
            int pid = Process.GetCurrentProcess().Id;
            string folderSeen = null;
            var d = new TaskDefinition
            {
                Name = "Baking",
                Cache = cache,
                ProgressEvery = 0.1,
                Work = p =>
                {
                    string tmp = p.Folder;
                    folderSeen = tmp;
                    p.Stage("cooking", 0, 100, 0.5);
                    p.Say("Cooking now.");
                    p.Detail("a detail only for the file");
                    Thread.Sleep(600);
                    File.WriteAllBytes(Path.Combine(tmp, "a.bin"), new byte[10]);
                    File.WriteAllText(Path.Combine(tmp, "manifest.json"), "{\"format\": 1, \"extractor\": \"1.0.0\", \"complete\": true, \"total_bytes\": 10, \"files\": {\"a.bin\": {\"size\": 10}}}");
                },
            };
            var s = Start(g, d, plugin);
            g.Pump(() => s.Finished, 20);
            var lines = g.Lines;
            Check("C# task succeeded", s.Task.State == TaskState.Succeeded && s.Succeeded && cache.IsGood, s.Task.FailReason ?? string.Join(" | ", lines));
            Check("C# task: OnSucceeded before Finished, on the main thread", s.Order == 12 && g.callbacksOnMain);
            Check("C# task: progress lines in the log", lines.Any(l => l.StartsWith("info: Baking: cooking, ")) && lines.Contains("info: Cooking now."), string.Join(" | ", lines));
            Check("C# task: detail only in its log file", !lines.Any(l => l.Contains("a detail only")) && File.ReadAllText(cache.Path + ".task_log.txt").Contains("a detail only for the file"));
            Check("C# task: done line", lines.Any(l => l.StartsWith("info: Baking: done in ")), string.Join(" | ", lines));
            Check("C# task: no leftovers", !Directory.Exists(cache.Path + ".new-" + pid) && !Directory.Exists(cache.Path + ".old"));
            Check("C# task: percent 100", s.Task.Percent == 100);
            Check("C# task: TaskProgress.Folder is the fresh work folder", folderSeen == Path.GetFullPath(cache.Path) + ".new-" + pid, folderSeen);
        }

        // TaskProgress.Folder is null without a cache
        {
            var g = new Game();
            string seen = "unset";
            var s = Start(g, new TaskDefinition { Name = "Counting", Work = p => seen = p.Folder }, plugin);
            g.Pump(() => s.Finished, 20);
            Check("TaskProgress.Folder is null without a cache", s.Task.State == TaskState.Succeeded && seen == null, seen);
        }

        // AfterCommit: on the worker thread, after the commit, with the lock held, before OnSucceeded
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "After"), opts);
            int pid = Process.GetCurrentProcess().Id;
            bool offMain = false, goodThen = false, lockedThen = false;
            string order = "";
            var d = new TaskDefinition
            {
                Name = "Baking",
                Cache = cache,
                Work = p => WriteCache(p.Folder),
                AfterCommit = t =>
                {
                    offMain = Thread.CurrentThread.ManagedThreadId != g.mainThread;
                    goodThen = Make(cache.Path, opts).IsGood;
                    var l = cache.TryLock();
                    lockedThen = l == null;
                    l?.Dispose();
                    lock (order) order += "a";
                },
            };
            var s = Start(g, d, plugin);
            var sOn = d.OnSucceeded;
            d.OnSucceeded = t => { order += "s"; sOn(t); };
            g.Pump(() => s.Finished, 20);
            Check("AfterCommit ran off the main thread, after the commit, with the lock held", offMain && goodThen && lockedThen, $"off main {offMain}, good {goodThen}, locked {lockedThen}");
            Check("AfterCommit ran before OnSucceeded, which ran on the main thread", order == "as" && g.callbacksOnMain && s.Task.State == TaskState.Succeeded, order);

            g = new Game();
            var cache2 = Make(Path.Combine(b, "AfterFail"), opts);
            var d2 = new TaskDefinition { Name = "Baking", Cache = cache2, Work = p => WriteCache(p.Folder), AfterCommit = t => throw new InvalidDataException("scene.json is cut short.") };
            var s2 = Start(g, d2, plugin);
            g.Pump(() => s2.Finished, 20);
            Check("AfterCommit throwing fails the task with the reason", s2.Task.State == TaskState.Failed && s2.Failed && !s2.Succeeded &&
                  s2.Task.FailReason == "Baking failed: its result could not be used (scene.json is cut short).", s2.Task.FailReason);
            Check("AfterCommit throwing: one error line, and the checked cache stays", g.Lines.Count(l => l.StartsWith("error: ")) == 1 && cache2.IsGood, string.Join(" | ", g.Lines));
        }

        // with no cache, AfterCommit runs after the work
        {
            var g = new Game();
            bool after = false;
            var s = Start(g, new TaskDefinition { Name = "Counting", Work = p => { }, AfterCommit = t => after = true }, plugin);
            g.Pump(() => s.Finished, 20);
            Check("AfterCommit runs after the work of a task without a cache", after && s.Task.State == TaskState.Succeeded);
        }

        // a C# work that throws
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "CSharpFail"), opts);
            var s = Start(g, new TaskDefinition { Name = "Baking", Cache = cache, Work = p => throw new InvalidOperationException("the oven is cold.") }, plugin);
            g.Pump(() => s.Finished, 20);
            Check("C# task failure: the message is the reason", s.Task.State == TaskState.Failed && s.Failed && s.Task.FailReason == "Baking failed: the oven is cold.", s.Task.FailReason);
            Check("C# task failure: one error line with the log file", g.Lines.Count(l => l.StartsWith("error: ")) == 1 && g.Lines.Any(l => l.StartsWith("error: Baking failed: the oven is cold. Details are in ")), string.Join(" | ", g.Lines));
            Check("C# task failure: no cache, no leftovers", !Directory.Exists(cache.Path) && !Leftover(b, "CSharpFail"));
        }

        // a folder that is not ours
        {
            var g = new Game();
            string p = Path.Combine(b, "Chosen");
            Directory.CreateDirectory(p);
            File.WriteAllText(Path.Combine(p, "photo.jpg"), "x");
            bool ran = false;
            var s = Start(g, new TaskDefinition { Name = "Baking", Cache = Make(p, opts), Work = _ => ran = true }, plugin);
            g.Pump(() => s.Finished, 20);
            Check("a folder that is not ours fails the task and is kept", s.Task.State == TaskState.Failed && !ran && File.Exists(Path.Combine(p, "photo.jpg")) &&
                  s.Task.FailReason.StartsWith("The cache folder ") && s.Task.FailReason.EndsWith("holds other files. Set the folder to an empty one, or clear it."), s.Task.FailReason);
        }

        // Python missing
        {
            var g = new Game();
            var env = g.Env(plugin);
            var t = NewTask(Py("Converting", null));
            t.Finished += _ => { };
            var r = new TaskRunner(t, new TaskEnv { Python = Path.Combine(b, "no", "python.exe"), PythonMissing = "Converting needs the Python that comes with RETUBED, and it is not at X. Update RETUBED.", Post = env.Post, Error = env.Error, Guard = env.Guard });
            r.Begin();
            r.Join(10000);
            g.Pump(() => t.State == TaskState.Failed, 5);
            Check("no Python: the sentence as it is", t.State == TaskState.Failed && t.FailReason == "Converting needs the Python that comes with RETUBED, and it is not at X. Update RETUBED.", t.FailReason);
        }

        if (!havePython)
        {
            Check("Python tasks (needs RETUBED's Python, tk_run.py, and the fake converter)", false, "not given");
            return;
        }

        // a Python task, first start, then the check of a second start
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Py"), opts);
            var d = Py("Converting", cache, "--mode", "ok", "--seconds", "1.5");
            d.ProgressEvery = 0.2;
            var s = Start(g, d, plugin);
            g.Pump(() => s.Finished, 60);
            var lines = g.Lines;
            Check("Python task succeeded", s.Task.State == TaskState.Succeeded && cache.IsGood, (s.Task.FailReason ?? "") + " | " + string.Join(" | ", lines));
            Check("Python task: say and warn relayed", lines.Contains("info: Found the made-up source.") && lines.Contains("warning: This is a made-up warning, for the test."), string.Join(" | ", lines));
            Check("Python task: progress lines", lines.Count(l => l.StartsWith("info: Converting: ")) >= 3, string.Join(" | ", lines));
            Check("Python task: detail lines only in the log file", !lines.Any(l => l.Contains("stage reading finished")) && File.ReadAllText(cache.Path + ".task_log.txt").Contains("stage reading finished"));
            Check("Python task: done line with the size", lines.Any(l => l.StartsWith("info: Converting: done in ") && l.Contains("The cache takes 1 MB in ")), string.Join(" | ", lines));
            Check("Python task: no leftovers", !Leftover(b, "Py"));
            Check("a second start finds the cache good", Make(cache.Path, opts).IsGood);
        }

        // a damaged cache is done again, and the old one stays until the new one is in place
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Py"), opts);
            File.WriteAllBytes(Path.Combine(cache.Path, "data", "part1.bin"), new byte[3]);
            Check("damaged cache found", cache.Check()?.Contains("damaged") == true, cache.Check());
            var s = Start(g, Py("Converting", cache, "--mode", "ok", "--seconds", "0.3"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("a damaged cache is made again", s.Task.State == TaskState.Succeeded && cache.IsGood, s.Task.FailReason);
        }

        // failures: fail line, exit message, unknown code, an exception, no manifest
        {
            var cache = Make(Path.Combine(b, "Py"), opts);
            var g = new Game();
            var s = Start(g, Py("Converting", cache, "--mode", "fail"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("fail line: the reason", s.Task.State == TaskState.Failed && s.Task.FailReason == "Converting failed: the made-up source was not found.", s.Task.FailReason);
            Check("fail line: the good cache is kept", cache.IsGood && !Leftover(b, "Py"));
            Check("fail line: one error line naming the log", g.Lines.Count(l => l.StartsWith("error: ")) == 1 && g.Lines.Any(l => l.Contains("Details are in ") && l.Contains("Py.task_log.txt")), string.Join(" | ", g.Lines));

            g = new Game();
            var d3 = Py("Converting", Make(Path.Combine(b, "Py3"), opts), "--mode", "exit3");
            d3.Python.ExitMessages[3] = "My Mod needs H3VR installed from Steam. It was not found.";
            s = Start(g, d3, plugin);
            g.Pump(() => s.Finished, 60);
            Check("exit message by code", s.Task.FailReason == "My Mod needs H3VR installed from Steam. It was not found.", s.Task.FailReason);

            g = new Game();
            s = Start(g, Py("Converting", Make(Path.Combine(b, "Py4"), opts), "--mode", "exit4"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("unknown exit code", s.Task.FailReason == "Converting failed: the script stopped with code 4.", s.Task.FailReason);
            Check("unknown exit code: the tail is kept and shown", s.Task.Tail.Count == 15 && s.Task.Tail[14] == "detail line 19" && g.Lines.Contains("info:   detail line 19"), string.Join(" | ", s.Task.Tail));

            g = new Game();
            s = Start(g, Py("Converting", Make(Path.Combine(b, "PyR"), opts), "--mode", "raise"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("an exception in the script", s.Task.FailReason == "Converting failed: ValueError: boom on purpose.", s.Task.FailReason);
            Check("an exception in the script: its traceback in the log file", File.ReadAllText(Path.Combine(b, "PyR") + ".task_log.txt").Contains("Traceback"));

            g = new Game();
            s = Start(g, Py("Converting", Make(Path.Combine(b, "PyN"), opts), "--mode", "nomanifest"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("finished without a manifest: the check fails it", s.Task.FailReason == "Converting failed: it finished, but the cache is incomplete." && !Directory.Exists(Path.Combine(b, "PyN")) && !Leftover(b, "PyN"), s.Task.FailReason);

            g = new Game();
            s = Start(g, Py("Converting", cache, "--mode", "nomanifest"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("a bad result never replaces a good cache", s.Task.State == TaskState.Failed && cache.IsGood && !Leftover(b, "Py"), s.Task.FailReason);

            g = new Game();
            var dm = Py("Converting", null);
            dm.Python.Script = "tools\\nothing.py";
            s = Start(g, dm, plugin);
            g.Pump(() => s.Finished, 30);
            Check("a missing script", s.Task.FailReason != null && s.Task.FailReason.StartsWith("Converting cannot start because its script is missing ("), s.Task.FailReason);
        }

        // stopping in the middle: the child and its own child end, nothing is committed, the next start redoes it
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Stop"), opts);
            var s = Start(g, Py("Converting", cache, "--mode", "grandchild"), plugin);
            int grand = 0;
            var sw = Stopwatch.StartNew();
            while (grand == 0 && sw.Elapsed.TotalSeconds < 30)
            {
                foreach (var l in g.Lines)
                    if (l.StartsWith("info: grandchild ")) grand = int.Parse(l.Substring("info: grandchild ".Length));
                Thread.Sleep(50);
            }
            Check("the script started its own child", grand != 0 && Running(grand));
            s.Runner.Cancel();
            s.Runner.Join(15000);
            g.Pump(() => s.Finished, 10);
            Thread.Sleep(500);
            Check("stopped: state and reason", s.Task.State == TaskState.Stopped && s.Failed, s.Task.State + " " + s.Task.FailReason);
            Check("stopped: the script's own child ended too", grand != 0 && !Running(grand));
            Check("stopped: nothing committed, no leftovers", !Directory.Exists(cache.Path) && !Leftover(b, "Stop"));
            Check("stopped: the lock is free", cache.TryLock() is IDisposable l2 && Dispose(l2));
        }

        // a kill in the middle: what a crashed game left (a half-written .new-<pid>, an .old) is cleaned and redone
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Crash"), opts);
            Directory.CreateDirectory(cache.Path + ".new-99999");
            File.WriteAllText(Path.Combine(cache.Path + ".new-99999", "manifest.json"), "{\"format\": 1, \"extractor\": \"1.0.0\", \"complete\": true, \"files\": {}}");
            Directory.CreateDirectory(cache.Path + ".old");
            File.WriteAllText(cache.Path + ".lock", "");
            Check("a crashed game's half-written folder is never the cache", !cache.IsGood);
            var s = Start(g, Py("Converting", cache, "--mode", "ok", "--seconds", "0.3"), plugin);
            g.Pump(() => s.Finished, 60);
            Check("after a crash: redone cleanly", s.Task.State == TaskState.Succeeded && cache.IsGood && !Leftover(b, "Crash"), s.Task.FailReason);
        }

        // the script ends when the game's process ends (tk_run.py watches --parent-pid)
        {
            var sleeper = Process.Start(new ProcessStartInfo(python, "-c \"import time; time.sleep(60)\"") { UseShellExecute = false, CreateNoWindow = true });
            var c = new ChildProcess();
            c.Start(python, new List<string> { "-E", "-s", "-B", "-u", runner, converter, "--mode", "sleep", "--seconds", "60", "--parent-pid", sleeper.Id.ToString() }, Path.GetDirectoryName(converter));
            Thread.Sleep(1500);
            Check("the script runs while the game runs", !c.HasExited);
            sleeper.Kill();
            var sw = Stopwatch.StartNew();
            while (!c.HasExited && sw.Elapsed.TotalSeconds < 10) Thread.Sleep(50);
            Check("the script ends with exit 5 when the game's process ends", c.HasExited && c.ExitCode == 5, c.HasExited ? c.ExitCode.ToString() : "still running");
            c.Dispose();
        }

        // a module run: the mod's own package beside its DLL, with a cache
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Module"), opts);
            var d = new TaskDefinition
            {
                Name = "Converting",
                Cache = cache,
                Python = new PythonRun { Module = "tkfake", Arguments = new List<string> { "--mode", "ok", "--seconds", "0.3" } },
            };
            var s = StartIn(g, d, modFolder);
            g.Pump(() => s.Finished, 60);
            Check("a module of the mod's own runs with a cache", s.Task.State == TaskState.Succeeded && cache.IsGood && g.Lines.Contains("info: Found the made-up source."), s.Task.FailReason ?? string.Join(" | ", g.Lines));
            Check("the module run's command line", File.ReadAllText(cache.Path + ".task_log.txt").Contains(" -m tkfake --mode ok"));
        }

        // TubeKit's own converter as a module: python -m tubekit_py find-h3vr --no-steam (exit 2, not found), no --parent-pid
        if (File.Exists(Path.Combine(Path.GetDirectoryName(runner), "tubekit_py", "__main__.py")))
        {
            var g = new Game();
            var d = new TaskDefinition
            {
                Name = "Finding H3VR",
                Python = new PythonRun
                {
                    Module = "tubekit_py",
                    Arguments = new List<string> { "find-h3vr", "--no-steam" },
                    PassParentPid = false,
                    ExitMessages = new Dictionary<int, string> { [2] = "H3VR was not found. Set its folder in the mod's settings." },
                },
            };
            var s = StartIn(g, d, modFolder);
            g.Pump(() => s.Finished, 60);
            Check("python -m tubekit_py find-h3vr runs through a task", s.Task.FailReason == "H3VR was not found. Set its folder in the mod's settings." &&
                  s.Task.Tail.Any(l => l.StartsWith("H3VR was not found.")), (s.Task.FailReason ?? "") + " | " + string.Join(" | ", s.Task.Tail));
        }
        else Check("python -m tubekit_py find-h3vr (python\\tubekit_py is missing)", false);

        // a module that does not exist, and a name that is not a module name
        {
            var g = new Game();
            var s = StartIn(g, new TaskDefinition { Name = "Converting", Python = new PythonRun { Module = "no_such_module_tk" } }, modFolder);
            g.Pump(() => s.Finished, 60);
            Check("a missing module fails with Python's reason", s.Task.State == TaskState.Failed && (s.Task.FailReason ?? "").Contains("No module named"), s.Task.FailReason);
            g = new Game();
            s = StartIn(g, new TaskDefinition { Name = "Converting", Python = new PythonRun { Module = "tkfake; rm" } }, modFolder);
            g.Pump(() => s.Finished, 20);
            Check("a module name that is not one is refused", (s.Task.FailReason ?? "").Contains("which is not a module name"), s.Task.FailReason);
        }

        // KeepLog: the converter's own log is kept beside the cache when the run fails, and stays in the cache when it succeeds
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Keep"), opts);
            var d = Py("Converting", cache, "--mode", "fail", "--log", "convert_log.txt");
            d.Python.KeepLog = "convert_log.txt";
            var s = Start(g, d, plugin);
            g.Pump(() => s.Finished, 60);
            string beside = Path.GetFullPath(cache.Path) + ".convert_log.txt";
            Check("a failed run keeps the converter's log beside the cache", s.Task.State == TaskState.Failed && File.Exists(beside) &&
                  File.ReadAllText(beside).Contains("fake converter's own log: mode fail") && !Leftover(b, "Keep"), beside);
            Check("the error line names the kept log and the task log", g.Lines.Any(l => l.StartsWith("error: ") && l.Contains("Details are in " + beside + " and ") && l.EndsWith("Keep.task_log.txt.")),
                  string.Join(" | ", g.Lines.Where(l => l.StartsWith("error: "))));
            g = new Game();
            d = Py("Converting", cache, "--mode", "ok", "--seconds", "0.3", "--log", "convert_log.txt");
            d.Python.KeepLog = "convert_log.txt";
            s = Start(g, d, plugin);
            g.Pump(() => s.Finished, 60);
            Check("a successful run leaves the log in the cache and deletes the old copy", s.Task.State == TaskState.Succeeded &&
                  File.Exists(Path.Combine(cache.Path, "convert_log.txt")) && !File.Exists(beside), s.Task.FailReason);
            g = new Game();
            d = Py("Converting", cache, "--mode", "fail");
            d.Python.KeepLog = "..\\..\\outside.txt";
            s = Start(g, d, plugin);
            g.Pump(() => s.Finished, 60);
            Check("a KeepLog that leaves the work folder is ignored", s.Task.State == TaskState.Failed && !File.Exists(Path.Combine(b, "outside.txt")));
        }

        // two starters on one cache: the second waits, then takes what the first made
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Two"), opts);
            var first = Start(g, Py("Converting", cache, "--mode", "ok", "--seconds", "2"), plugin);
            Thread.Sleep(300);
            bool secondRan = false;
            bool secondAfter = false;
            var d2 = new TaskDefinition { Name = "Converting", Cache = Make(cache.Path, opts), Work = _ => secondRan = true, AfterCommit = t => secondAfter = Make(cache.Path, opts).IsGood };
            var second = Start(g, d2, plugin);
            Thread.Sleep(500);
            Check("the second starter waits for the lock", second.Task.State == TaskState.Waiting, second.Task.State.ToString());
            g.Pump(() => first.Finished && second.Finished, 60);
            Check("the second starter takes the first one's cache without working", second.Task.State == TaskState.Succeeded && !secondRan && cache.IsGood, second.Task.FailReason);
            Check("the second starter's AfterCommit ran on the cache the first one made", secondAfter);
            Check("the waiting is said once", g.Lines.Count(l => l.Contains("another copy of the game is working on")) == 1 && g.Lines.Any(l => l.Contains("another copy of the game finished it")), string.Join(" | ", g.Lines));
        }

        // another process (a second copy of the game) holds the lock. Its work failed, so ours runs after it
        {
            var g = new Game();
            var cache = Make(Path.Combine(b, "Other"), opts);
            using (var other = HoldElsewhere(cache.Path, 1.5))
            {
                var s = Start(g, Py("Converting", cache, "--mode", "ok", "--seconds", "0.3"), plugin);
                Thread.Sleep(500);
                Check("another copy of the game holds the lock: waiting", other != null && s.Task.State == TaskState.Waiting, s.Task.State.ToString());
                g.Pump(() => s.Finished, 60);
                Check("after the other copy let go without a cache, the work runs", s.Task.State == TaskState.Succeeded && cache.IsGood, s.Task.FailReason);
            }
        }
    }
}
