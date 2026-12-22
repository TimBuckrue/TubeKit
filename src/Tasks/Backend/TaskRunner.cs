// One task from its start to its end, on a thread of its own. No Unity or BepInEx type: ModTasks gives it the mod's log,
// the main-thread post, and the guard as delegates (TaskEnv), so tests\tasks\ runs the whole flow outside the game.
//
// The flow, generalized from the original mod's FirstRun:
//   1. With a cache: its lock. A second copy of the game says so once, waits, and then takes the cache the first one
//      made when it is good. Leftovers of earlier runs (<cache>.new-*, <cache>.old) are deleted. A folder that is not
//      ours is never replaced. The work gets <cache>.new-<pid>.
//   2. The work: a Python script on RETUBED's Python through tk_run.py, or the mod's C# work on a worker thread.
//      Progress lines go to the mod's log, detail to <cache>.task_log.txt.
//   3. Success: the new folder takes the cache's place, the cache is checked, and OnSucceeded runs on the main thread.
//      Failure: one error line, the work folder deleted, OnFailed on the main thread. The game goes on.
//   4. The game quitting stops the work and the child process. Nothing half-written is ever named <cache>.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text;
using System.Threading;

namespace TubeKit.Backend
{
    /// <summary>what a task needs from the game, as delegates (the offline test gives its own)</summary>
    internal sealed class TaskEnv
    {
        internal Action<string> Info = _ => { }, Warning = _ => { }, Error = _ => { }, Debug = _ => { };
        /// <summary>runs on the main thread at the next frame</summary>
        internal Action<Action> Post = a => a();
        /// <summary>runs mod code: an exception becomes one line in the mod's log</summary>
        internal Func<string, Action, bool> Guard = (what, a) => { try { a(); return true; } catch (Exception) { return false; } };
        /// <summary>RETUBED's python.exe, or null</summary>
        internal string Python;
        /// <summary>the reason when Python is null</summary>
        internal string PythonMissing = "it needs the Python that comes with RETUBED";
        /// <summary>TubeKit's python\tk_run.py</summary>
        internal string Runner;
        /// <summary>the mod's folder, for a script named relative to it</summary>
        internal string PluginFolder = ".";
        /// <summary>the log file of a task without a cache</summary>
        internal string LogFile;
        internal int ProcessId = Process.GetCurrentProcess().Id;
        /// <summary>on the main thread, before OnSucceeded or OnFailed: the tile goes</summary>
        internal Action Finishing;
        internal double LockRetrySeconds = 3;
        internal int TickMilliseconds = 250;
    }

    internal sealed class TaskRunner
    {
        readonly TubeTask task;
        readonly TaskEnv env;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly Stopwatch clock = new Stopwatch();
        readonly ProgressRelay relay;
        readonly object logGate = new object();
        StreamWriter log;
        ChildProcess child;
        Thread thread;
        bool sentence;          // the failure reason is the mod's own sentence (an exit message), shown as it is
        string work;            // the work folder <cache>.new-<pid>, until it is committed or deleted
        int finished;

        static readonly List<TaskRunner> active = new List<TaskRunner>();

        internal TaskRunner(TubeTask task, TaskEnv env)
        {
            this.task = task;
            this.env = env;
            var d = task.Definition;
            relay = new ProgressRelay(d.Name, d.Python?.Tag ?? ProgressRelay.DefaultTag, d.ProgressEvery);
            Progress = new TaskProgress(stop.Token) { Runner = this };
        }

        internal TaskProgress Progress { get; }
        internal CancellationToken Token => stop.Token;
        string Name => string.IsNullOrEmpty(task.Definition.Name) ? "Working" : task.Definition.Name;
        double Now() => clock.Elapsed.TotalSeconds;

        internal string LogPath => task.Definition.Cache != null ? CacheStore.LogPath(task.Definition.Cache.Path) : env.LogFile;

        /// <summary>starts the task's thread</summary>
        internal void Begin()
        {
            lock (active) active.Add(this);
            clock.Start();
            thread = new Thread(Run) { IsBackground = true, Name = "TubeKit task: " + Name, Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        /// <summary>the game is closing: the work is told, the child process ends</summary>
        internal void Cancel()
        {
            try { stop.Cancel(); } catch (Exception) { }
            child?.Kill();
        }

        internal static void CancelAll()
        {
            TaskRunner[] all;
            lock (active) all = active.ToArray();
            foreach (var r in all) r.Cancel();
            ChildProcess.KillAll();
        }

        /// <summary>waits for the thread (the offline test)</summary>
        internal bool Join(int milliseconds) => thread == null || thread.Join(milliseconds);

        // ------------------------------------------------------------------------------------------------- the flow

        void Run()
        {
            var d = task.Definition;
            var cache = d.Cache;
            IDisposable held = null;
            try
            {
                if (cache != null)
                {
                    bool told = false;
                    while ((held = CacheStore.TryLock(cache.Path)) == null)
                    {
                        if (!told) env.Info($"{Name}: another copy of the game is working on {cache.Path}. Waiting for it to finish.");
                        told = true;
                        if (stop.Token.WaitHandle.WaitOne(TimeSpan.FromSeconds(env.LockRetrySeconds))) { Stopped(); return; }
                    }
                    if (told && cache.Check() == null)
                    {
                        Progress.Folder = CacheStore.Full(cache.Path);
                        if (RunAfterCommit()) Succeed(0, true);
                        return;
                    }
                }
                task.State = TaskState.Running;
                relay.Begin(Now());
                OpenLog();
                if (cache != null)
                {
                    if (!CacheStore.IsOurs(cache.Path)) { Fail(OtherFiles(cache.Path), true); return; }
                    foreach (var left in CacheStore.CleanLeftovers(cache.Path))
                        env.Info($"{Name}: unfinished work is still in {left} and could not be deleted.");
                    work = CacheStore.TempDir(cache.Path, env.ProcessId);
                    if (Directory.Exists(work)) Directory.Delete(work, true);
                    Directory.CreateDirectory(work);
                    Progress.Folder = work;
                    LogLine("# work folder " + work);
                }
                string why = d.Python != null ? RunPython(work) : RunWork();
                task.Tail = relay.Tail;
                if (stop.IsCancellationRequested) { Stopped(); return; }
                if (why != null) { Fail(why, sentence); return; }
                if (cache != null)
                {
                    // the result is checked where it was made: a bad one never takes a good cache's place
                    var o = cache.Options;
                    string bad = CacheStore.Check(work, o.Format, o.MinProducer, o.RunTimeFiles);
                    if (bad != null) { Fail("it finished, but " + bad, false); return; }
                    try { CacheStore.Commit(work, cache.Path); }
                    catch (Exception e)
                    {
                        bool other = e.Message == CacheStore.OtherFiles;
                        Fail(other ? OtherFiles(cache.Path) : "the result could not be put in place (" + e.Message.TrimEnd('.') + ")", other);
                        return;
                    }
                    work = null;
                    Progress.Folder = CacheStore.Full(cache.Path);
                    bad = cache.Check();
                    if (bad != null) { Fail("it finished, but " + bad, false); return; }
                    DropKeptLog();
                }
                double seconds = relay.DoneSeconds ?? Now();
                if (RunAfterCommit()) Succeed(seconds, false);
            }
            catch (Exception e)
            {
                env.Debug(e.ToString());
                if (stop.IsCancellationRequested) Stopped();
                else Fail(e.GetType().Name + ": " + e.Message.TrimEnd('.'), false);
            }
            finally
            {
                if (child != null)
                {
                    child.Kill();
                    child.Dispose();
                    child = null;
                }
                if (work != null)
                {
                    try { if (Directory.Exists(work)) Directory.Delete(work, true); } catch (Exception) { }
                }
                CloseLog();
                held?.Dispose();
                lock (active) active.Remove(this);
            }
        }

        string RunPython(string tmp)
        {
            var py = task.Definition.Python;
            if (string.IsNullOrEmpty(env.Python) || !File.Exists(env.Python))
            {
                sentence = true;
                return env.PythonMissing;
            }
            if (string.IsNullOrEmpty(env.Runner) || !File.Exists(env.Runner))
            {
                sentence = true;
                return $"TubeKit's Python runner is missing ({env.Runner}). Install TubeKit again.";
            }
            bool module = !string.IsNullOrEmpty(py.Module);
            string script = null, folder;
            if (module)
            {
                if (!ModuleName.IsMatch(py.Module))
                {
                    sentence = true;
                    return $"{Name} names the Python module \"{py.Module}\", which is not a module name. This is a fault in the mod.";
                }
                if (!string.IsNullOrEmpty(py.Script)) env.Debug($"{Name} names both a module and a script. The module runs.");
                folder = Path.GetFullPath(env.PluginFolder ?? ".");
            }
            else
            {
                if (string.IsNullOrEmpty(py.Script))
                {
                    sentence = true;
                    return $"{Name} names no Python script or module. This is a fault in the mod.";
                }
                script = Path.IsPathRooted(py.Script) ? py.Script : Path.Combine(env.PluginFolder ?? ".", py.Script);
                script = Path.GetFullPath(script);
                if (!File.Exists(script))
                {
                    sentence = true;
                    return $"{Name} cannot start because its script is missing ({script}). Install the mod again from its zip.";
                }
                folder = Path.GetDirectoryName(script);
            }
            var args = ChildProcess.PythonArguments(env.Runner, script, module ? py.Module : null, py.Arguments, tmp,
                                                    env.ProcessId, py.PassParentPid);
            var vars = new Dictionary<string, string>
            {
                ["TUBEKIT_TAG"] = string.IsNullOrEmpty(py.Tag) ? ProgressRelay.DefaultTag : py.Tag,
                ["TUBEKIT_GAME_PID"] = env.ProcessId.ToString(),
                ["TUBEKIT_TASK_LOG"] = LogPath ?? "",
            };
            LogLine("# " + env.Python + " " + ChildProcess.Quote(args));
            child = new ChildProcess();
            try { child.Start(env.Python, args, folder, vars); }
            catch (Exception e) { return $"its script could not start ({e.Message.TrimEnd('.')})"; }

            while (true)
            {
                bool exited = child.HasExited;
                Drain();
                if (exited) break;
                Emit(relay.Tick(Now()));
                task.Percent = relay.LastPercent;
                if (stop.Token.WaitHandle.WaitOne(env.TickMilliseconds))
                {
                    child.Kill();
                    return null;
                }
            }
            child.WaitForOutput();
            Drain();
            int code = child.ExitCode;
            LogLine("# exit code " + code);
            if (relay.Failure != null) return relay.Failure.TrimEnd('.');
            if (code == 0) return null;
            if (py.ExitMessages != null && py.ExitMessages.TryGetValue(code, out var m) && !string.IsNullOrEmpty(m))
            {
                sentence = true;
                return m;
            }
            foreach (var t in relay.Tail) env.Info("  " + t);
            return "the script stopped with code " + code;
        }

        void Drain()
        {
            while (child.TryRead(out var line))
            {
                LogLine(line);
                Emit(relay.Line(line, Now()));
            }
        }

        string RunWork()
        {
            var work = task.Definition.Work;
            Exception failed = null;
            bool done = false;
            var t = new Thread(() =>
            {
                try { work(Progress); }
                catch (Exception e) { failed = e; }
                finally { done = true; }
            }) { IsBackground = true, Name = "TubeKit task work: " + Name, Priority = ThreadPriority.BelowNormal };
            t.Start();
            while (!done)
            {
                Emit(relay.Tick(Now()));
                task.Percent = relay.LastPercent;
                if (stop.Token.WaitHandle.WaitOne(env.TickMilliseconds))
                {
                    t.Join(5000);   // the work should end soon after Stop. The game is closing anyway
                    return null;
                }
            }
            t.Join();
            if (failed == null) return null;
            if (failed is OperationCanceledException && stop.IsCancellationRequested) return null;
            var inner = failed is System.Reflection.TargetInvocationException && failed.InnerException != null ? failed.InnerException : failed;
            env.Debug(inner.ToString());
            LogLine(inner.ToString());
            string msg = (inner.Message ?? "").Trim().TrimEnd('.');
            return msg.Length > 0 ? msg : inner.GetType().Name;
        }

        // ------------------------------------------------------------------------------------------------- the ends

        void Succeed(double seconds, bool fromOther)
        {
            var cache = task.Definition.Cache;
            if (fromOther)
                env.Info($"{Name}: another copy of the game finished it.");
            else
            {
                long bytes = cache != null ? CacheStore.TotalBytes(cache.Path) : -1;
                env.Info(bytes >= 0
                    ? $"{Name}: done in {ProgressRelay.Clock(seconds)}. The cache takes {Math.Max(1, (bytes + 524288) / 1048576)} MB in {cache.Path}."
                    : $"{Name}: done in {ProgressRelay.Clock(seconds)}.");
            }
            LogLine("# done in " + ProgressRelay.Clock(seconds));
            Finish(TaskState.Succeeded, null, seconds);
        }

        void Fail(string reason, bool isSentence)
        {
            reason = string.IsNullOrEmpty(reason) ? "it stopped for an unknown reason" : reason.Trim();
            string kept = KeepLog();
            bool haveLog = LogPath != null && File.Exists(LogPath);
            string where = kept != null && haveLog ? $" Details are in {kept} and {LogPath}."
                : kept != null ? $" Details are in {kept}."
                : haveLog ? $" Details are in {LogPath}." : "";
            string line = isSentence ? EndSentence(reason) + where : $"{Name} failed: {reason.TrimEnd('.')}.{where}";
            env.Error(line);
            LogLine("# failed: " + reason);
            Finish(TaskState.Failed, isSentence ? EndSentence(reason) : $"{Name} failed: {reason.TrimEnd('.')}.", Now());
        }

        void Stopped()
        {
            LogLine("# stopped: the game is closing");
            Finish(TaskState.Stopped, "The game closed before the work finished. It runs again at the next start.", Now());
        }

        static readonly System.Text.RegularExpressions.Regex ModuleName =
            new System.Text.RegularExpressions.Regex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$");

        /// <summary>PythonRun.KeepLog as a path in the work folder, and where its copy goes beside the cache, or false</summary>
        bool KeptLogPaths(out string inWork, out string beside)
        {
            inWork = beside = null;
            var keep = task.Definition.Python?.KeepLog;
            var cache = task.Definition.Cache;
            if (string.IsNullOrEmpty(keep) || cache == null) return false;
            var rel = keep.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(rel) || rel.Split(Path.DirectorySeparatorChar).Any(x => x == "..")) return false;
            inWork = work != null ? Path.Combine(work, rel) : null;
            beside = CacheStore.Full(cache.Path) + "." + Path.GetFileName(rel);
            return true;
        }

        /// <summary>a failed run: the converter's own log is copied beside the cache before the work folder goes. The copy's
        /// path, or null</summary>
        string KeepLog()
        {
            if (!KeptLogPaths(out var from, out var to) || from == null) return null;
            try
            {
                if (!File.Exists(from)) return null;
                File.Copy(from, to, true);
                return to;
            }
            catch (Exception e)
            {
                env.Debug($"{Name}: its log {from} could not be kept: {e.Message}");
                return null;
            }
        }

        /// <summary>a successful run: the log is in the cache now, and a copy an earlier failure left beside it goes</summary>
        void DropKeptLog()
        {
            if (!KeptLogPaths(out _, out var beside)) return;
            try { if (File.Exists(beside)) File.Delete(beside); } catch (Exception) { }
        }

        /// <summary>the mod's AfterCommit on this thread, with the lock still held. False when it threw (the task failed)</summary>
        bool RunAfterCommit()
        {
            var after = task.Definition.AfterCommit;
            if (after == null) return true;
            try
            {
                LogLine("# after commit");
                after(task);
                return true;
            }
            catch (Exception e)
            {
                var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                env.Debug(inner.ToString());
                LogLine(inner.ToString());
                string msg = (inner.Message ?? "").Trim().TrimEnd('.');
                Fail("its result could not be used (" + (msg.Length > 0 ? msg : inner.GetType().Name) + ")", false);
                return false;
            }
        }

        static string OtherFiles(string path) => $"The cache folder {path} holds other files. Set the folder to an empty one, or clear it.";

        static string EndSentence(string s) => s.EndsWith(".") || s.EndsWith("!") || s.EndsWith("?") ? s : s + ".";

        void Finish(TaskState state, string reason, double seconds)
        {
            if (Interlocked.Exchange(ref finished, 1) != 0) return;
            task.Seconds = seconds;
            task.FailReason = reason;
            task.Tail = relay.Tail;
            if (state == TaskState.Stopped) task.State = TaskState.Stopped;   // the main thread may never run again
            var d = task.Definition;
            env.Post(() =>
            {
                if (state == TaskState.Succeeded) task.Percent = 100;
                task.State = state;
                if (env.Finishing != null) env.Guard(Name + ": removing its tile", env.Finishing);
                if (state == TaskState.Succeeded)
                {
                    if (d.OnSucceeded != null) env.Guard(Name + ": OnSucceeded", () => d.OnSucceeded(task));
                }
                else if (d.OnFailed != null) env.Guard(Name + ": OnFailed", () => d.OnFailed(task));
                env.Guard(Name + ": a Finished handler", task.RaiseFinished);
            });
        }

        // ------------------------------------------------------------------------------------------------- output

        void Emit(List<ProgressRelay.Out> outs)
        {
            foreach (var o in outs)
            {
                if (o.Level == ProgressRelay.Level.Warning) env.Warning(o.Text);
                else env.Info(o.Text);
            }
        }

        void OpenLog()
        {
            var path = LogPath;
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
                lock (logGate) log = new StreamWriter(fs, new UTF8Encoding(false)) { AutoFlush = true };
                LogLine($"# {Name}, {DateTime.Now:yyyy-MM-dd HH:mm:ss}, TubeKit {TubeKitInfo.Version}");
            }
            catch (Exception e)
            {
                env.Debug($"{Name}: its log file {path} could not be opened: {e.Message}");
            }
        }

        void CloseLog()
        {
            lock (logGate)
            {
                try { log?.Dispose(); } catch (Exception) { }
                log = null;
            }
        }

        void LogLine(string line)
        {
            lock (logGate)
            {
                if (log == null) return;
                try { log.WriteLine(line); } catch (Exception) { }
            }
        }

        // ------------------------------------------------------------------------------------------------- TaskProgress

        internal void OnStage(string name, double from, double to, double seconds)
        {
            if (finished != 0) return;
            LogLine($"# stage {name} {from} {to} {seconds}");
            Emit(relay.Stage(name, from, to, seconds, Now()));
            task.Percent = relay.LastPercent;
        }

        internal void OnSay(string text, bool warn)
        {
            if (finished != 0 || string.IsNullOrEmpty(text)) return;
            LogLine(text);
            if (warn) env.Warning(text);
            else env.Info(text);
        }

        internal void OnDetail(string text)
        {
            if (finished != 0 || text == null) return;
            LogLine(text);
            relay.Keep(text);
        }
    }
}
