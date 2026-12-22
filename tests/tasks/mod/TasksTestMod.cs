// TubeKit's Tasks module in the game: a test mod with a first-start task (tools\fake_converter.py, about ten seconds on
// RETUBED's Python) started in Awake, the way a real mod converts content at its first start, and a self-test suite
// "tasks" that checks it once the game is in the Hub.
//
//   python tools\tubekit.py test-kit --only tasks --tubekit build\TubeKit.dll --retubed C:\RETUBED
//
// The test runner gives every start a fresh BepInEx folder, so each start is a first start. Started by hand with a
// BepInEx that keeps its cache, a second start finds the cache good and skips the work: the suite checks that instead.
// Add -tktasks-fresh to the game's command line to delete the cache in Awake and force a first start.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Logging;
using TubeKit;
using UnityEngine;

[BepInPlugin("tubekit.test.tasks", "TubeKit Tasks Test", "0.1.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class TasksTestMod : BaseUnityPlugin
{
    const string TaskName = "TubeKit test conversion";
    TubeMod mod;
    CacheFolder cache;
    Feature levels;                      // the mod's own feature that needs the converted content
    TubeTask first;
    bool cacheGoodAtStart, readyOnMain, readyRan;
    bool afterRan, afterOffMain, afterSawGoodCache, afterBeforeReady;
    int afterFiles;
    int readyFrame = -1, awakeFrame;
    int framesWhileRunning, sceneLoadsWhileRunning;
    float longestFrameWhileRunning;
    readonly LineCatcher lines = new LineCatcher();

    void Awake()
    {
        mod = TubeMod.Register(this);
        lines.Source = mod.Log.Source;
        BepInEx.Logging.Logger.Listeners.Add(lines);
        levels = new Feature("TubeKit test levels", FeatureState.Waiting, "the content is being converted");
        cache = mod.Tasks.Cache(null, new CacheOptions { Format = 1, MinProducer = "1.0.0" });
        if (TubeGame.HasArg("-tktasks-fresh")) DeleteCache();
        awakeFrame = Time.frameCount;
        cacheGoodAtStart = StartOrSkip(10) == null;
        TubeGame.SceneLoaded += s => { if (first != null && first.State == TaskState.Running) sceneLoadsWhileRunning++; };
        mod.SelfTest.Suite("tasks", Suite, new SelfTestOptions { TimeLimitSeconds = 900 });
    }

    /// <summary>the pattern every first-start mod follows: a good cache turns the feature on at once, else a task makes it.
    /// Returns the task, or null when the cache was good</summary>
    TubeTask StartOrSkip(double seconds)
    {
        if (cache.IsGood)
        {
            levels.SetAvailable();
            return null;
        }
        mod.Log.Info($"The test content is not ready ({cache.Check()}). Converting it now, in the background.");
        var t = mod.Tasks.Start(new TaskDefinition
        {
            Name = TaskName,
            Python = new PythonRun
            {
                Script = "tools\\fake_converter.py",
                Arguments = new List<string> { "--mode", "ok", "--seconds", seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) },
            },
            Cache = cache,
            HubTileText = "TubeKit test building,\nplease wait...",
            AfterCommit = task =>
            {
                // the worker-thread read of the new cache, before the ready callback
                afterOffMain = !TubeGame.IsMainThread;
                afterSawGoodCache = cache.IsGood;
                afterFiles = Directory.GetFiles(cache.Path, "*", SearchOption.AllDirectories).Length;
                afterBeforeReady = !readyRan;
                afterRan = true;
            },
            OnSucceeded = task =>
            {
                readyRan = true;
                readyOnMain = TubeGame.IsMainThread;
                readyFrame = Time.frameCount;
                levels.SetAvailable();
            },
            OnFailed = task => levels.SetUnavailable(task.FailReason),
        });
        if (first == null) first = t;
        return t;
    }

    void DeleteCache()
    {
        try { if (Directory.Exists(cache.Path)) Directory.Delete(cache.Path, true); }
        catch (Exception e) { mod.Log.Warning("could not delete the test cache: " + e.Message); }
    }

    void Update()
    {
        if (first == null || first.State != TaskState.Running) return;
        framesWhileRunning++;
        longestFrameWhileRunning = Mathf.Max(longestFrameWhileRunning, Time.unscaledDeltaTime);
    }

    IEnumerator Suite(SelfTestRun run)
    {
        run.Stage("first start", 300);
        run.Log($"cache {cache.Path}: good at start {cacheGoodAtStart}, Python {TubeGame.Info.PythonPath ?? "missing"}");
        if (first != null)
        {
            run.Check("the first-start task was started in Awake", mod.Tasks.All.Count >= 1 && mod.Tasks.All[0] == first);
            float t0 = Time.realtimeSinceStartup;
            yield return first.Wait();
            run.Log($"the task ended {first.State} after {first.Seconds:0.0} s, {framesWhileRunning} frames while it ran, " +
                    $"the longest {longestFrameWhileRunning * 1000:0} ms, {sceneLoadsWhileRunning} scene loads meanwhile, waited {Time.realtimeSinceStartup - t0:0.0} s in the Hub");
            run.Check("the first-start task succeeded", first.State == TaskState.Succeeded, first.FailReason ?? "");
            run.Check("it took about ten seconds", first.Seconds >= 8 && first.Seconds < 120, first.Seconds.ToString("0.0"));
            run.Check("the game kept running while it worked (frames went on)", framesWhileRunning > 30, framesWhileRunning + " frames");
            int progress = lines.Count(l => l.StartsWith(TaskName + ": ") && l.Contains("%, "));
            run.Check("progress lines reached the log", progress >= 3, progress + " lines");
            run.Check("the script's say line reached the log", lines.Contains("Found the made-up source."));
            run.Check("the script's warn line reached the log", lines.Contains("This is a made-up warning, for the test."));
            run.Check("a done line", lines.Any(l => l.StartsWith(TaskName + ": done in ")), lines.Last(TaskName));
            run.Check("detail lines stay out of the log", !lines.Any(l => l.Contains("stage reading finished")));
            run.Check("detail lines are in the task's log file", File.Exists(cache.Path + ".task_log.txt") &&
                      ReadShared(cache.Path + ".task_log.txt").Contains("stage reading finished"));
            run.Check("the ready callback ran on the main thread", readyRan && readyOnMain, $"ran {readyRan}, main {readyOnMain}");
            run.Check("the ready callback ran after Awake's frame", readyFrame > awakeFrame, $"Awake {awakeFrame}, ready {readyFrame}");
            run.Check("AfterCommit read the new cache off the main thread, before the ready callback", afterRan && afterOffMain && afterSawGoodCache && afterBeforeReady && afterFiles >= 4,
                      $"ran {afterRan}, off main {afterOffMain}, good {afterSawGoodCache}, before ready {afterBeforeReady}, {afterFiles} files");
            run.Check("the mod's feature is on", levels.IsAvailable, levels.ToString());
            run.Check("the cache is good", cache.IsGood, cache.Check() ?? "");
            run.Check("no leftovers beside the cache", Leftovers().Count == 0, string.Join(", ", Leftovers().ToArray()));
            run.Check("the lock is free again", TryLockOnce());
        }
        else
        {
            run.Check("a second start found the cache good and skipped the work", cacheGoodAtStart && mod.Tasks.All.Count == 0);
            run.Check("the mod's feature came on at once", levels.IsAvailable, levels.ToString());
        }

        run.Stage("second start", 30);
        int before = mod.Tasks.All.Count;
        run.Check("a second start skips the work (the cache is good)", StartOrSkip(2) == null && mod.Tasks.All.Count == before);

        run.Stage("damaged cache", 120);
        var part = Path.Combine(Path.Combine(cache.Path, "data"), "part0.bin");
        File.WriteAllBytes(part, new byte[3]);
        run.Check("a damaged cache is found", !cache.IsGood && (cache.Check() ?? "").Contains("damaged"), cache.Check() ?? "");
        var redo = StartOrSkip(2);
        run.Check("a damaged cache starts the work again", redo != null);
        if (redo != null)
        {
            yield return redo.Wait();
            run.Check("the damaged cache was made again", redo.State == TaskState.Succeeded && cache.IsGood, redo.FailReason ?? cache.Check() ?? "");
        }

        run.Stage("failing task", 120);
        var off = new Feature("TubeKit test failing feature", FeatureState.Waiting, "waiting");
        var failCache = mod.Tasks.Cache("TubeKitTasksTestFail", new CacheOptions { Format = 1 });
        int frameBefore = Time.frameCount;
        var failing = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test failing conversion",
            Python = new PythonRun { Script = "tools\\fake_converter.py", Arguments = new List<string> { "--mode", "fail" } },
            Cache = failCache,
            OnFailed = t => off.SetUnavailable(t.FailReason),
            OnSucceeded = t => off.SetAvailable(),
        });
        yield return failing.Wait();
        yield return null;
        run.Check("the failing task failed", failing.State == TaskState.Failed, failing.State.ToString());
        run.Check("its reason is the script's own", failing.FailReason == "TubeKit test failing conversion failed: the made-up source was not found.", failing.FailReason ?? "");
        run.Check("the feature that needs it is off, with the reason", off.State == FeatureState.Unavailable && off.Reason == failing.FailReason, off.ToString());
        run.Check("one error line that names the log file", lines.Errors.Count(l => l.StartsWith("TubeKit test failing conversion failed: ") && l.Contains("Details are in ")) == 1,
                  string.Join(" | ", lines.Errors.ToArray()));
        run.Check("a failed task leaves no cache and no leftovers", !Directory.Exists(failCache.Path) && Leftovers(failCache.Path).Count == 0);
        run.Check("the game goes on", Time.frameCount > frameBefore);

        run.Stage("exit message and C# work", 120);
        var exit3 = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test exit code",
            Python = new PythonRun
            {
                Script = "tools\\fake_converter.py",
                Arguments = new List<string> { "--mode", "exit3" },
                ExitMessages = new Dictionary<int, string> { [3] = "The test mod needs a made-up source. It was not found." },
            },
        });
        yield return exit3.Wait();
        run.Check("an exit code gives the mod's own sentence", exit3.FailReason == "The test mod needs a made-up source. It was not found.", exit3.FailReason ?? "");

        bool onMain = false;
        var work = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test C# work",
            ProgressEvery = 0.5,
            Work = p =>
            {
                p.Stage("counting", 0, 100, 2);
                p.Say("Counting in C#.");
                for (int i = 0; i < 20 && !p.Stop.IsCancellationRequested; i++)
                {
                    p.Detail("count " + i);
                    System.Threading.Thread.Sleep(100);
                }
            },
            OnSucceeded = t => onMain = TubeGame.IsMainThread,
        });
        yield return work.Wait();
        run.Check("C# work succeeded with its callback on the main thread", work.State == TaskState.Succeeded && onMain, work.FailReason ?? "");
        run.Check("C# work's progress reached the log", lines.Contains("Counting in C#.") && lines.Any(l => l.StartsWith("TubeKit test C# work: counting, ")));

        run.Stage("work folder, kept log, and module runs", 180);
        var csCache = mod.Tasks.Cache("TubeKitTasksTestCSharp", new CacheOptions { Format = 1 });
        string folderSeen = null;
        var csWork = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test C# cache",
            Cache = csCache,
            Work = p =>
            {
                folderSeen = p.Folder;
                File.WriteAllBytes(Path.Combine(p.Folder, "a.bin"), new byte[10]);
                File.WriteAllText(Path.Combine(p.Folder, "manifest.json"),
                    "{\"format\": 1, \"extractor\": \"1.0.0\", \"complete\": true, \"total_bytes\": 10, \"files\": {\"a.bin\": {\"size\": 10}}}");
            },
        });
        yield return csWork.Wait();
        run.Check("C# work writes its cache into TaskProgress.Folder", csWork.State == TaskState.Succeeded && csCache.IsGood &&
                  folderSeen == Path.GetFullPath(csCache.Path) + ".new-" + System.Diagnostics.Process.GetCurrentProcess().Id, folderSeen ?? csWork.FailReason ?? "");

        var keepCache = mod.Tasks.Cache("TubeKitTasksTestKeep", new CacheOptions { Format = 1 });
        var keep = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test kept log",
            Cache = keepCache,
            Python = new PythonRun
            {
                Script = "tools\\fake_converter.py",
                Arguments = new List<string> { "--mode", "fail", "--log", "convert_log.txt" },
                KeepLog = "convert_log.txt",
            },
        });
        yield return keep.Wait();
        string kept = Path.GetFullPath(keepCache.Path) + ".convert_log.txt";
        run.Check("a failed run keeps the converter's own log beside the cache", keep.State == TaskState.Failed && File.Exists(kept) &&
                  ReadShared(kept).Contains("fake converter's own log"), kept);
        run.Check("the error line names the kept log", lines.Errors.Any(l => l.StartsWith("TubeKit test kept log failed: ") && l.Contains(kept)),
                  string.Join(" | ", lines.Errors.ToArray()));

        var modCache = mod.Tasks.Cache("TubeKitTasksTestModule", new CacheOptions { Format = 1 });
        var asModule = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test module",
            Cache = modCache,
            Python = new PythonRun { Module = "tkfake", Arguments = new List<string> { "--mode", "ok", "--seconds", "1" } },
        });
        yield return asModule.Wait();
        run.Check("a module beside the mod's DLL runs as python -m, with a cache", asModule.State == TaskState.Succeeded && modCache.IsGood, asModule.FailReason ?? "");

        var find = mod.Tasks.Start(new TaskDefinition
        {
            Name = "TubeKit test find H3VR",
            Python = new PythonRun
            {
                Module = "tubekit_py",
                Arguments = new List<string> { "find-h3vr", "--no-steam" },
                PassParentPid = false,
                ExitMessages = new Dictionary<int, string> { [2] = "The test found no H3VR without Steam, as it should." },
            },
        });
        yield return find.Wait();
        run.Check("TubeKit's own tubekit_py runs as a module through a task", find.FailReason == "The test found no H3VR without Steam, as it should." &&
                  find.Tail.Any(l => l.StartsWith("H3VR was not found.")), (find.FailReason ?? "") + " | " + string.Join(" | ", find.Tail.ToArray()));
    }

    List<string> Leftovers(string path = null)
    {
        path = path ?? cache.Path;
        var parent = Path.GetDirectoryName(path);
        var name = Path.GetFileName(path);
        return Directory.Exists(parent)
            ? Directory.GetDirectories(parent).Where(d => Path.GetFileName(d).StartsWith(name + ".", StringComparison.OrdinalIgnoreCase)).ToList()
            : new List<string>();
    }

    bool TryLockOnce()
    {
        var l = cache.TryLock();
        if (l == null) return false;
        l.Dispose();
        return true;
    }

    static string ReadShared(string path)
    {
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var r = new StreamReader(fs)) return r.ReadToEnd();
    }

    /// <summary>keeps this mod's log lines, to check what a player sees</summary>
    sealed class LineCatcher : ILogListener
    {
        internal ILogSource Source;
        readonly List<string> all = new List<string>();
        readonly List<string> errors = new List<string>();

        public void LogEvent(object sender, LogEventArgs e)
        {
            if (Source == null || e.Source != Source) return;
            var text = e.Data?.ToString() ?? "";
            lock (all)
            {
                all.Add(text);
                if (e.Level == LogLevel.Error) errors.Add(text);
            }
        }

        public void Dispose() { }

        internal int Count(Func<string, bool> f) { lock (all) return all.Count(f); }
        internal bool Any(Func<string, bool> f) { lock (all) return all.Any(f); }
        internal bool Contains(string s) { lock (all) return all.Contains(s); }
        internal string Last(string prefix) { lock (all) return all.LastOrDefault(l => l.StartsWith(prefix)) ?? ""; }
        internal List<string> Errors { get { lock (all) return errors.ToList(); } }
    }
}
