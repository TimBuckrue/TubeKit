// The self-test runner in the game: armed only when the command line names a suite (-tubekit-selftest <GUID>:<suite>).
// It waits for the mod to add that suite and, by default, for the Hub; runs the suite; and ends the run in every case
// with a results file: a passed or failed suite, a stage past its time limit, a game that draws no frame for 120 s, a
// suite that never appeared, and a game closed from outside. Then it quits the game with the exit code, unless
// -tubekit-selftest-keep is given.
//
// Two watchdogs. Update (main thread): a stage or the whole suite past its limit. A background thread: no frame for
// 120 s, or a game that does not close within 30 s of being asked to. The thread calls nothing of Unity.
// The game pauses itself when its window loses focus (Footlong.Pause). The runner takes that pause off, outside scene
// transitions and its own return through the pause menu, and counts it.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>what the command line asks of the self-test</summary>
    internal static class SelfTestArgs
    {
        internal const string Run = "-tubekit-selftest", Out = "-tubekit-selftest-out", Keep = "-tubekit-selftest-keep";
        static bool read;
        static string guid, suite, outFolder, problem;
        static bool keep;

        static void Read()
        {
            if (read) return;
            read = true;
            string value = TubeGame.ArgValue(Run);
            if (!TubeGame.HasArg(Run)) return;
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("-"))
            {
                problem = $"{Run} needs <mod GUID>:<suite>";
                return;
            }
            int colon = value.LastIndexOf(':');
            if (colon <= 0 || colon == value.Length - 1)
            {
                problem = $"{Run} {value}: give <mod GUID>:<suite>, such as yourname.mymod:main";
                guid = colon > 0 ? value.Substring(0, colon) : value;
                suite = "main";
                return;
            }
            guid = value.Substring(0, colon).Trim();
            suite = value.Substring(colon + 1).Trim();
            outFolder = TubeGame.ArgValue(Out);
            if (outFolder != null && outFolder.StartsWith("-")) outFolder = null;
            keep = TubeGame.HasArg(Keep);
        }

        internal static bool Asked { get { Read(); return guid != null; } }
        internal static string Guid { get { Read(); return guid; } }
        internal static string Suite { get { Read(); return suite; } }
        internal static string OutFolder { get { Read(); return outFolder; } }
        internal static bool KeepOpen { get { Read(); return keep; } }
        internal static string Problem { get { Read(); return problem; } }

        internal static bool IsFor(string modGuid) => Asked && string.Equals(modGuid, guid, StringComparison.OrdinalIgnoreCase);
    }

    internal sealed class SelfTestRunner : MonoBehaviour
    {
        internal const float SuiteWaitAfterHub = 120f;     // a suite that is not there this long after the Hub: nothing ran
        internal const float FirstWait = 900f;              // the longest wait for the Hub and the suite at the start
        internal const int FrozenSeconds = 120;
        internal const int QuitGraceSeconds = 30;

        sealed class Offer
        {
            internal TubeMod Mod;
            internal string Name;
            internal Func<SelfTestRun, IEnumerator> Routine;
            internal SelfTestOptions Options;
        }

        internal static SelfTestRunner Instance;
        internal static SelfTestSession Session;
        static Offer offered;
        static volatile int beat;
        static volatile bool quitAsked;
        static int quitCode;
        static DateTime quitAskedUtc;

        internal static SelfTestRun Run;
        internal static bool DeliberatePause;       // ReturnToHub opens the pause menu on purpose
        string probeProblem;
        bool waitingForSuite = true;

        /// <summary>from SelfTestBoot: arms the runner when the command line asks for a suite. True when armed</summary>
        internal static bool Arm()
        {
            if (Instance != null) return true;
            if (!SelfTestArgs.Asked)
            {
                if (SelfTestArgs.Problem != null) KitLog.Warning("self-test not started: " + SelfTestArgs.Problem);
                return false;
            }
            string outFolder = SelfTestArgs.OutFolder;
            try
            {
                outFolder = string.IsNullOrEmpty(outFolder)
                    ? System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "selftest")
                    : System.IO.Path.GetFullPath(outFolder);
            }
            catch (Exception)
            {
                outFolder = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "selftest");
            }
            var info = TubeGame.Info;
            Session = new SelfTestSession(SelfTestArgs.Guid, SelfTestArgs.Suite, outFolder, TubeKitInfo.Version,
                                          info.RetubedVersion, info.GameBuild, info.UnityVersion);
            try { Session.Prepare(); }
            catch (Exception e) { KitLog.Warning($"self-test: the output folder {outFolder} cannot be written ({e.Message})"); }
            Application.runInBackground = true;
            var go = new GameObject("TubeKit self-test");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            Instance = go.AddComponent<SelfTestRunner>();
            Instance.probeProblem = SelfTestGame.Probe();
            string armed = $"self-test armed: {Session.Guid}:{Session.Suite}, results to {outFolder}" +
                           (SelfTestArgs.KeepOpen ? ", the game stays open after the run" : "");
            KitLog.Info(armed);
            Session.Line(armed);
            if (Instance.probeProblem != null)
            {
                string why = "the game is not as TubeKit's self-test knows it (" + Instance.probeProblem + "). Waits for the Hub and the pause handling do not work.";
                KitLog.Warning("self-test: " + why);
                Session.Line(why);
            }
            Session.SetStage("waiting for the suite and the Hub", FirstWait);
            Session.Write();
            StartThreadWatchdog();
            return true;
        }

        /// <summary>from ModSelfTest.Suite: the suite the command line names is offered to the runner</summary>
        internal static void OfferSuite(TubeMod mod, string name, Func<SelfTestRun, IEnumerator> routine, SelfTestOptions options)
        {
            if (Instance == null || offered != null || mod == null) return;
            if (!SelfTestArgs.IsFor(mod.Guid) || !string.Equals(name, SelfTestArgs.Suite, StringComparison.OrdinalIgnoreCase)) return;
            offered = new Offer { Mod = mod, Name = name, Routine = routine, Options = options ?? new SelfTestOptions() };
            Session.ModName = mod.Name;
            Session.ModVersion = mod.Version.ToString();
            Session.Line($"suite {name} of {mod.Name} {mod.Version} found");
        }

        void Start() => StartCoroutine(Main());

        IEnumerator Main()
        {
            float hubSince = -1f, settledSince = -1f, start = Time.realtimeSinceStartup;
            while (true)
            {
                float now = Time.realtimeSinceStartup;
                bool hub = Guarded(SelfTestGame.InHub) && Guarded(SelfTestGame.Settled);
                if (hub) { if (hubSince < 0) hubSince = now; if (settledSince < 0) settledSince = now; }
                else settledSince = -1f;
                var o = offered;
                if (o != null && (!o.Options.StartInHub || (settledSince >= 0 && now - settledSince >= 3f))) break;
                if (o != null && probeProblem != null && now - start > 30f)
                {
                    Line("the Hub cannot be told on this game build: the suite starts without waiting for it");
                    break;
                }
                if (o == null && hubSince >= 0 && now - hubSince > SuiteWaitAfterHub)
                {
                    NothingRan($"the suite was not there {SuiteWaitAfterHub:F0} s after the Hub came up");
                    yield break;
                }
                if (o == null && probeProblem != null && now - start > SuiteWaitAfterHub)
                {
                    NothingRan($"the suite was not there after {SuiteWaitAfterHub:F0} s");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.5f);
            }
            waitingForSuite = false;
            var offer = offered;
            Run = new SelfTestRun(offer.Mod, offer.Name, Session.OutFolder);
            Session.KnownSuites = ToArray(offer.Mod.SelfTest.Suites);
            Session.Plugins = LoadedPlugins();
            Session.MarkSuiteStart(offer.Options.TimeLimitSeconds);
            Session.SetStage(offer.Name, offer.Options.TimeLimitSeconds);
            Line($"suite {offer.Name} started (limit {offer.Options.TimeLimitSeconds:F0} s)" +
                 (offer.Options.StartInHub ? $", {Time.realtimeSinceStartup - start:F0} s after the game started" : ""));
            Session.Write();
            // a developer build made against a newer TubeKit fails at run time with little said: one clear line first
            List<string> missing = null;
            try { missing = SelfTestApiCheck.Missing(offer.Mod.Plugin.GetType().Assembly, TubeKitInfo.Name); }
            catch (Exception) { }
            if (missing != null && missing.Count > 0)
            {
                string why = $"{offer.Mod.Name} was built against a newer TubeKit than the one loaded ({TubeKitInfo.Version}): " +
                             $"{missing.Count} of its references to TubeKit are missing here, such as {missing[0]}. Build TubeKit again, or test with the TubeKit the mod was built against.";
                offer.Mod.Log.Error(why);
                AddCheck("the mod was built against this TubeKit", false, why);
            }
            if (offer.Options.FrameRate > 0) yield return Pace(offer.Options.FrameRate);
            IEnumerator routine = null;
            try { routine = offer.Routine(Run); }
            catch (Exception e)
            {
                Run.Fail("the suite ran to the end", e);
            }
            if (routine != null)
                yield return Flatten(routine, e => Run.Fail("the suite ran to the end", e), () => Session.Finished);
            Finish(Session.Failed > 0 ? SelfTestExit.Failed : SelfTestExit.Passed, SelfTestSession.EndFinished,
                   Session.Failed > 0 ? Session.Failed + " check(s) failed" : "");
        }

        // ------------------------------------------------------------------------------------------------ the pace
        static bool paced;
        static int vSyncWas, frameRateWas;

        /// <summary>
        /// SelfTestOptions.FrameRate: VSync off and the target frame rate set for the suite, then the pace measured over
        /// a second of real time, as the suite's first check. RETUBED sets QualitySettings.vSyncCount only when its own
        /// settings are applied (and leaves it as the build has it in an automated run) and never sets the target frame
        /// rate, and the game sets neither, so nothing puts them back during the suite
        /// </summary>
        IEnumerator Pace(int fps)
        {
            if (!paced)
            {
                vSyncWas = QualitySettings.vSyncCount;
                frameRateWas = Application.targetFrameRate;
                paced = true;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = fps;
            // a frame or two to take hold, then a second of frames counted
            yield return null;
            yield return null;
            int f0 = Time.frameCount;
            float r0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - r0 < 1f) yield return null;
            float measured = (Time.frameCount - f0) / Mathf.Max(1e-3f, Time.realtimeSinceStartup - r0);
            AddCheck($"the game runs at {fps} frames a second, as the suite asks", Mathf.Abs(measured - fps) <= 0.1f * fps,
                     $"{measured:F1} frames a second ({1000f / Mathf.Max(1e-3f, measured):F1} ms a frame), VSync {QualitySettings.vSyncCount}, target {Application.targetFrameRate}");
        }

        /// <summary>the pace a suite asked for put back as it was</summary>
        static void Unpace()
        {
            if (!paced) return;
            paced = false;
            QualitySettings.vSyncCount = vSyncWas;
            Application.targetFrameRate = frameRateWas;
        }

        static string[] ToArray(IReadOnlyList<string> list)
        {
            var a = new string[list.Count];
            for (int i = 0; i < a.Length; i++) a[i] = list[i];
            return a;
        }

        static string[] LoadedPlugins()
        {
            try
            {
                var outList = new List<string>();
                foreach (var kv in BepInEx.Bootstrap.Chainloader.PluginInfos)
                    outList.Add(kv.Key + " " + (kv.Value?.Metadata?.Version?.ToString() ?? "?"));
                outList.Sort(StringComparer.OrdinalIgnoreCase);
                return outList.ToArray();
            }
            catch (Exception) { return new string[0]; }
        }

        void NothingRan(string why)
        {
            string guid = Session.Guid;
            var plugins = LoadedPlugins();
            Session.Plugins = plugins;
            bool loaded = false;
            foreach (var p in plugins) if (p.StartsWith(guid + " ", StringComparison.OrdinalIgnoreCase)) loaded = true;
            TubeMod mod = null;
            foreach (var m in TubeMod.All) if (string.Equals(m.Guid, guid, StringComparison.OrdinalIgnoreCase)) mod = m;
            string detail;
            if (mod != null)
            {
                Session.ModName = mod.Name;
                Session.ModVersion = mod.Version.ToString();
                Session.KnownSuites = ToArray(mod.SelfTest.Suites);
                detail = mod.SelfTest.Suites.Count == 0
                    ? $"{mod.Name} registered with TubeKit but added no suite"
                    : $"{mod.Name} has the suite(s) {string.Join(", ", Session.KnownSuites)}, not {Session.Suite}";
            }
            else if (loaded) detail = $"the plugin {guid} loaded but never called TubeMod.Register";
            else detail = $"BepInEx did not load a plugin {guid} (see BepInEx\\LogOutput.log)";
            Line($"nothing ran: {why}. {detail}.");
            Finish(SelfTestExit.NothingRan, SelfTestSession.EndNothingRan, why + ". " + detail + ".");
        }

        /// <summary>SelfTestCoroutines.Flatten: a coroutine and the coroutines it yields, stepped with every exception
        /// handled here, and every finally block run when it stops early</summary>
        internal static IEnumerator Flatten(IEnumerator root, Action<Exception> failed, Func<bool> stop)
            => SelfTestCoroutines.Flatten(root, failed, stop);

        static bool Guarded(Func<bool> f)
        {
            try { return f(); } catch (Exception) { return false; }
        }

        internal static void Line(string text)
        {
            Session?.Line(text);
            if (Run != null) Run.Mod.Log.Info("self-test: " + text);
            else KitLog.Info("self-test: " + text);
        }

        /// <summary>a line in the results text and at the Debug level in the log: progress of a wait</summary>
        internal static void DebugLine(string text)
        {
            Session?.Line(text);
            if (Run != null) Run.Mod.Log.Debug("self-test: " + text);
            else KitLog.Debug("self-test: " + text);
        }

        void Update()
        {
            beat++;
            var s = Session;
            if (s == null || s.Finished) return;
            // the game pauses itself when its window loses focus: taken off again, outside transitions and the pause
            // menu the self-test opens itself
            if (probeProblem == null && !DeliberatePause && !Application.isFocused)
            {
                try
                {
                    if (SelfTestGame.IsPaused() && !SelfTestGame.Transitioning())
                    {
                        SelfTestGame.ForceUnpause();
                        s.FocusUnpauses++;
                        Line($"the window lost focus and the game paused itself during stage '{s.Stage}': unpaused ({s.FocusUnpauses} so far)");
                    }
                }
                catch (Exception) { }
            }
            if (s.StageElapsed > s.StageLimit)
            {
                if (waitingForSuite && offered == null) { NothingRan($"neither the suite nor the Hub came within {FirstWait:F0} s"); return; }
                Trip($"stage '{s.Stage}' took more than {s.StageLimit:F0} s");
            }
            else if (s.SuiteStarted && s.SuiteElapsed > s.SuiteLimit)
                Trip($"the suite took more than its limit of {s.SuiteLimit:F0} s");
        }

        void Trip(string what)
        {
            bool paused = false;
            try { paused = probeProblem == null && SelfTestGame.IsPaused(); } catch (Exception) { }
            string detail = $"{what} (time scale {Time.timeScale}, window focused {Application.isFocused}, paused {paused})";
            AddCheck("watchdog", false, detail);
            Finish(SelfTestExit.StageTimeout, SelfTestSession.EndStageTimeout, detail);
        }

        /// <summary>records a check of the run, with its line in the mod's log and the results text</summary>
        internal static bool AddCheck(string what, bool ok, string detail)
        {
            var s = Session;
            if (s == null) return ok;
            string line = s.AddCheck(what, ok, detail);
            if (line == null) return ok;
            s.Line(line);
            var log = Run?.Mod.Log;
            if (log != null) { if (ok) log.Info(line); else log.Warning(line); }
            else if (ok) KitLog.Info(line); else KitLog.Warning(line);
            s.Write();
            return ok;
        }

        /// <summary>ends the run: the results, the summary line, then quitting (unless kept open)</summary>
        internal static void Finish(int exit, string end, string reason, bool quit = true)
        {
            var s = Session;
            if (s == null || !s.MarkEnd(exit, end, reason)) return;
            // the suite's end: triggers let go, steadied items let go as they were (SelfTestArms)
            try { ArmsState.EndOfSuite(); } catch (Exception) { }
            // a hand shown on a grab point put back (SelfTestHands)
            try { HandsState.EndOfSuite(); } catch (Exception) { }
            // the wrist menu let go, the place the real one again (SelfTestWrist)
            try { SelfTestWrist.EndOfSuite(); } catch (Exception) { }
            // the frame rate a suite asked for put back (SelfTestOptions.FrameRate)
            try { Unpace(); } catch (Exception) { }
            string summary = $"self-test {s.Guid}:{s.Suite}: {s.Passed} passed, {s.Failed} failed";
            s.Line(summary + (end == SelfTestSession.EndFinished ? "" : $" ({end}: {reason})"));
            if (!s.Write()) KitLog.Warning($"self-test: the results could not be written to {s.JsonPath}");
            if (Run != null) Run.Mod.Log.Message(summary);
            else KitLog.Message(summary);
            if (!quit) return;
            if (SelfTestArgs.KeepOpen)
            {
                KitLog.Info("self-test: done, the game stays open (" + SelfTestArgs.Keep + ")");
                return;
            }
            quitCode = exit;
            quitAskedUtc = DateTime.UtcNow;
            quitAsked = true;
            if (Instance != null) Instance.StartCoroutine(Instance.QuitSoon(exit));
        }

        IEnumerator QuitSoon(int code)
        {
            yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit(code);
        }

        void OnApplicationQuit()
        {
            var s = Session;
            if (s == null || s.Finished) return;
            bool paused = false;
            try { paused = probeProblem == null && SelfTestGame.IsPaused(); } catch (Exception) { }
            string detail = $"the game was closed during stage '{s.Stage}' (window focused {Application.isFocused}, paused {paused}, {s.FocusUnpauses} focus pause(s) undone)";
            AddCheck("the self-test ran to its end", false, detail);
            Finish(s.SuiteStarted ? SelfTestExit.Failed : SelfTestExit.NothingRan, SelfTestSession.EndQuit, detail, quit: false);
        }

        static void StartThreadWatchdog()
        {
            var t = new Thread(() =>
            {
                int last = beat;
                var since = DateTime.UtcNow;
                while (true)
                {
                    Thread.Sleep(2000);
                    var s = Session;
                    if (s == null) return;
                    if (quitAsked)
                    {
                        if ((DateTime.UtcNow - quitAskedUtc).TotalSeconds > QuitGraceSeconds) Exit(quitCode);
                        continue;
                    }
                    if (s.Finished) return;
                    if (beat != last) { last = beat; since = DateTime.UtcNow; continue; }
                    if ((DateTime.UtcNow - since).TotalSeconds <= FrozenSeconds) continue;
                    // no frame: no Unity calls from here, only the session's own files
                    string detail = $"no frame for {FrozenSeconds} s during stage '{s.Stage}'";
                    string line = s.AddCheck("watchdog", false, detail);
                    if (line != null) s.Line(line);
                    if (s.MarkEnd(SelfTestExit.Frozen, SelfTestSession.EndFrozen, detail))
                    {
                        s.Line($"self-test {s.Guid}:{s.Suite}: {s.Passed} passed, {s.Failed} failed ({SelfTestSession.EndFrozen}: {detail})");
                        s.Write();
                    }
                    try { KitLog.Error("self-test: " + detail + ". The game is ended."); } catch (Exception) { }
                    Exit(SelfTestExit.Frozen);
                    return;
                }
            }) { IsBackground = true, Name = "TubeKit self-test watchdog" };
            t.Start();
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetCurrentProcess();

        [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
        static extern bool TerminateProcess(IntPtr process, uint exitCode);

        /// <summary>
        /// ends the process from the watchdog thread, the results already written. Environment.Exit waits on a stuck
        /// main thread under Mono (a frozen run stayed alive for minutes), so the process ends at once with Windows'
        /// TerminateProcess on itself, with the exit code. Process.Kill and Environment.Exit are the fallbacks.
        /// </summary>
        static void Exit(int code)
        {
            try { TerminateProcess(GetCurrentProcess(), unchecked((uint)code)); } catch (Exception) { }
            try { System.Diagnostics.Process.GetCurrentProcess().Kill(); } catch (Exception) { }
            try { Environment.Exit(code); } catch (Exception) { }
        }
    }
}
