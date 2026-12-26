using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>Options for a self-test suite. All are optional.</summary>
    public sealed class SelfTestOptions
    {
        /// <summary>
        /// The longest the whole suite may take, in real seconds. Default 1800. The clock starts when the suite starts:
        /// the wait for the Hub before it (<see cref="StartInHub"/>) does not count. That wait has a limit of its own, 900
        /// seconds, for the Hub and the suite to appear.
        /// </summary>
        public float TimeLimitSeconds { get; set; } = 1800f;

        /// <summary>
        /// Waits until the player is in the Hub and it settled before the suite starts. Default true. The wait does not
        /// count toward <see cref="TimeLimitSeconds"/>.
        /// </summary>
        public bool StartInHub { get; set; } = true;

        /// <summary>
        /// The frames a second the game runs at for the whole suite, as a headset paces it, such as 90. Default 0: as
        /// the game runs, which on the desktop can be a thousand frames a second. Set it for a suite that works guns by
        /// hand: their strikers, hammers, and triggers were made for a headset's pace. The runner turns VSync off and sets
        /// the target frame rate when the suite starts, puts both back when it ends, and checks the pace a second in: the
        /// suite's first check fails when it is more than 10 % off.
        /// </summary>
        public int FrameRate { get; set; }
    }

    /// <summary>The exit codes of a self-test run. The test runner reads them, and the results file too.</summary>
    public static class SelfTestExit
    {
        /// <summary>Every check passed.</summary>
        public const int Passed = 0;

        /// <summary>At least one check failed.</summary>
        public const int Failed = 1;

        /// <summary>A stage went over its time limit.</summary>
        public const int StageTimeout = 3;

        /// <summary>The game drew no frame for 120 seconds.</summary>
        public const int Frozen = 4;

        /// <summary>Nothing ran: the mod or the suite was not found, or the mod did not register.</summary>
        public const int NothingRan = 5;
    }

    /// <summary>
    /// One run of a suite: stages, checks, waits, and pictures. Given to the suite's routine. Every member is for the main
    /// thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A check is one line, <c>check 12 PASS what: detail</c>, in the mod's log and in the results files. A stage has a
    /// time limit: past it, the run ends with <see cref="SelfTestExit.StageTimeout"/>. When the game window loses focus,
    /// the game pauses itself: the run takes the pause off again and logs it, so a run in the background still finishes.
    /// </para>
    /// <para>
    /// The waits record a failed check when they run out of time ("the Hub came up within 600 s"), and nothing when they
    /// succeed. <see cref="LoadLevel"/> and <see cref="ReturnToHub"/> record one check each, passed or failed. An
    /// exception in the suite, or in a coroutine it yields, is one failed check, "the suite ran to the end", and the run
    /// ends normally. Wrap a part in <see cref="Guard"/> to go on after it fails.
    /// </para>
    /// </remarks>
    public sealed class SelfTestRun
    {
        int passed, failed;
        string stage = "";

        internal SelfTestRun(TubeMod mod, string suite, string outputFolder)
        {
            Mod = mod;
            Suite = suite;
            OutputFolder = outputFolder;
        }

        internal bool Active => SelfTestRunner.Run == this && SelfTestRunner.Session != null;

        internal bool Ended => Active && SelfTestRunner.Session.Finished;

        SelfTestArms arms;

        /// <summary>
        /// Fires a gun without hands: holds it still, fills and seats a magazine, chambers a round, sets the selector, and
        /// pulls the trigger. See <see cref="SelfTestArms"/>.
        /// </summary>
        public SelfTestArms Arms => arms ?? (arms = new SelfTestArms(this));

        SelfTestHands hands;

        /// <summary>
        /// Puts the player's hand on an item's grab point as the game draws it, holds a blend, and reads the drawn joints.
        /// See <see cref="SelfTestHands"/>.
        /// </summary>
        public SelfTestHands Hands => hands ?? (hands = new SelfTestHands(this));

        /// <summary>The mod under test.</summary>
        public TubeMod Mod { get; }

        /// <summary>The suite's name.</summary>
        public string Suite { get; }

        /// <summary>Where pictures and results go.</summary>
        public string OutputFolder { get; }

        /// <summary>Checks passed so far.</summary>
        public int Passed => Active ? SelfTestRunner.Session.Passed : passed;

        /// <summary>Checks failed so far, the watchdog's included.</summary>
        public int Failed => Active ? SelfTestRunner.Session.Failed : failed;

        /// <summary>The current stage's name.</summary>
        public string CurrentStage => Active ? SelfTestRunner.Session.Stage : stage;

        /// <summary>Starts a stage with a time limit.</summary>
        /// <param name="name">The stage's name, such as "spawning from the VendO".</param>
        /// <param name="limitSeconds">The longest it may take, in real seconds. Past it, the run ends.</param>
        public void Stage(string name, float limitSeconds = 60f)
        {
            stage = string.IsNullOrEmpty(name) ? "unnamed stage" : name;
            // the wrist menu's hold ends with the stage it was asked in
            try { SelfTestWrist.Release(); } catch (Exception) { }
            if (!Active || Ended) return;
            SelfTestRunner.Session.SetStage(stage, limitSeconds);
            SelfTestRunner.Line($"stage: {stage} (limit {limitSeconds:F0} s)");
            SelfTestRunner.Session.Write();
        }

        /// <summary>Records one check.</summary>
        /// <param name="what">What is checked, the same text on every run.</param>
        /// <param name="ok">Whether it passed.</param>
        /// <param name="detail">The measured values, for the reader of a failure.</param>
        /// <returns><paramref name="ok"/>.</returns>
        public bool Check(string what, bool ok, string detail = "")
        {
            if (Active) return SelfTestRunner.AddCheck(what, ok, detail);
            if (ok) passed++; else failed++;
            Mod.Log.Info($"check {passed + failed:00} {(ok ? "PASS" : "FAIL")} {what}: {detail}");
            return ok;
        }

        /// <summary>A line in the mod's log and in the results text.</summary>
        /// <param name="text">The line.</param>
        public void Log(string text)
        {
            if (Active) SelfTestRunner.Line(text);
            else Mod.Log.Info("self-test: " + text);
        }

        internal void Fail(string what, Exception e)
        {
            var inner = e is System.Reflection.TargetInvocationException && e.InnerException != null ? e.InnerException : e;
            Mod.Log.Exception(Suite + ": " + what, inner);
            // the first frames, so a throw inside Unity names the code that called it
            string at = string.Join(" < ", (inner.StackTrace ?? "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(5)
                                                    .Select(l => l.StartsWith("at ") ? l.Substring(3) : l));
            Check(what, false, inner.GetType().Name + ": " + inner.Message + (at.Length > 0 ? " at " + at : ""));
        }

        /// <summary>
        /// Runs a part of the suite so that an exception in it, or in a coroutine it yields, is one failed check ("name
        /// ran to the end"), and the suite goes on. A finally block in the part runs however the part ends: at its end,
        /// on an exception, and when the run ends early, such as on a stage's time limit.
        /// </summary>
        /// <param name="name">The part's name.</param>
        /// <param name="part">The part.</param>
        public IEnumerator Guard(string name, IEnumerator part)
        {
            if (part == null) return Empty();
            return SelfTestRunner.Flatten(part, e => Fail((name ?? "a part") + " ran to the end", e), () => Ended);
        }

        static IEnumerator Empty() { yield break; }

        static bool Try(Func<bool> f)
        {
            try { return f(); } catch (Exception) { return false; }
        }

        static string SceneId()
        {
            try { return SelfTestGame.SceneId(); } catch (Exception) { return null; }
        }

        /// <summary>null when the scene is settled (and is the Hub, or the level, when asked), else every condition not
        /// yet met, for the wait's log line</summary>
        static string Unmet(bool hub, string level)
        {
            var why = new List<string>();
            try { var u = SelfTestGame.Unsettled(); if (u != null) why.Add(u); }
            catch (Exception e) { why.Add("the scene cannot be read (" + e.GetType().Name + ")"); }
            if (hub && !Try(SelfTestGame.InHub)) why.Add($"not the Hub (scene {SceneId() ?? "unknown"})");
            if (level != null)
            {
                bool there;
                try { there = SelfTestGame.IsScene(level); } catch (Exception) { there = false; }
                if (!there)
                {
                    string mgr = null;
                    try { mgr = SelfTestGame.ManagerSceneId(); } catch (Exception) { }
                    why.Add($"the scene is {SceneId() ?? "unknown"} (scene manager: {mgr ?? "unknown"}), not {level}");
                }
                string blocker = SelfTestHooks.Blocker(level);
                if (blocker != null) why.Add(blocker);
            }
            return why.Count == 0 ? null : string.Join("; ", why);
        }

        /// <summary>a wait's progress line, every 5 real seconds while it waits: what is not met yet, the pause, and
        /// the time scale</summary>
        void Waiting(string what, float t0, ref float lastReport, string unmet)
        {
            float now = Time.realtimeSinceStartup;
            if (unmet == null || now - lastReport < 5f) return;
            lastReport = now;
            bool paused = false;
            try { paused = SelfTestGame.IsPaused(); } catch (Exception) { }
            SelfTestRunner.DebugLine($"{what}: waiting {now - t0:F0} s: {unmet} (time scale {Time.timeScale}, paused {paused}, window focused {Application.isFocused})");
        }

        static void UnpauseIfPaused()
        {
            try { if (SelfTestGame.IsPaused()) SelfTestGame.ForceUnpause(); } catch (Exception) { }
        }

        /// <summary>real seconds a scene change may stand paused before the pause is taken off</summary>
        const float PausedInTransition = 8f;

        /// <summary>
        /// Takes off a pause that would hold a scene change: at once outside a transition, and inside one once it has
        /// stood paused for <see cref="PausedInTransition"/> real seconds. The game pauses itself when its window loses
        /// focus, in the middle of a transition too, and a transition does not go on at time scale 0.
        /// </summary>
        void UnpauseWhenHeld(ref float pausedSince, string what)
        {
            if (!Try(SelfTestGame.IsPaused)) { pausedSince = -1f; return; }
            if (!Try(SelfTestGame.Transitioning)) { UnpauseIfPaused(); pausedSince = -1f; return; }
            float now = Time.realtimeSinceStartup;
            if (pausedSince < 0f) { pausedSince = now; return; }
            if (now - pausedSince < PausedInTransition) return;
            // the game refuses to unpause while it loads a scene, so the plain call does nothing here
            try { SelfTestGame.ForceUnpauseInTransition(); } catch (Exception) { }
            pausedSince = -1f;
            Log($"{what}: the game stood paused inside the scene change for {PausedInTransition:F0} s (its window lost focus): unpaused" +
                (Try(SelfTestGame.IsPaused) ? ", and it is still paused" : ""));
        }

        /// <summary>Waits until a scene is loaded and settled: the player is there and no transition runs.</summary>
        /// <param name="seconds">The longest wait in real seconds. Past it, a failed check says so.</param>
        public IEnumerator WaitSettled(float seconds = 120f) => WaitFor(false, seconds);

        /// <summary>Waits until the player is in the Hub and it settled.</summary>
        /// <param name="seconds">The longest wait in real seconds. A first start that converts content can take minutes.</param>
        public IEnumerator WaitForHub(float seconds = 600f) => WaitFor(true, seconds);

        IEnumerator WaitFor(bool hub, float seconds)
        {
            float t0 = Time.realtimeSinceStartup, since = -1f, report = t0;
            while (!Ended)
            {
                float now = Time.realtimeSinceStartup;
                string unmet = Unmet(hub, null);
                bool ok = unmet == null;
                if (ok) { if (since < 0) since = now; if (now - since >= 2f) yield break; }
                else since = -1f;
                Waiting(hub ? "WaitForHub" : "WaitSettled", t0, ref report, unmet);
                if (now - t0 > seconds)
                {
                    Check(hub ? $"the Hub came up within {seconds:F0} s" : $"the scene settled within {seconds:F0} s", false,
                          unmet ?? "settled only just now");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        /// <summary>Waits a time in game seconds, at most <paramref name="realLimit"/> real seconds (the game may be paused).</summary>
        /// <param name="seconds">Game seconds.</param>
        /// <param name="realLimit">The longest wait in real seconds.</param>
        public IEnumerator WaitGame(float seconds, float realLimit = 30f)
        {
            float g0 = Time.time, r0 = Time.realtimeSinceStartup;
            while (Time.time - g0 < seconds && Time.realtimeSinceStartup - r0 < realLimit && !Ended) yield return null;
        }

        /// <summary>
        /// Loads a level by its content ID, the game's or a mod's, as the sandbox panel does, and waits until it settled.
        /// Records the check "level &lt;ID&gt; loaded", passed or failed.
        /// </summary>
        /// <remarks>
        /// When TubeKit learns that the level will never load (a mod level whose files are missing, for example), the
        /// wait ends at once with one log line, "LoadLevel &lt;ID&gt;: &lt;reason&gt;", and records no check: the suite
        /// judges it, so a suite that expects the failure can pass. Tell the three ends apart by the counts:
        /// <see cref="Passed"/> one higher means the level loaded, <see cref="Failed"/> one higher means it did not load
        /// in time, and neither changed means TubeKit reported the failure.
        /// </remarks>
        /// <param name="contentId">The level's content ID.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator LoadLevel(string contentId, float seconds = 300f)
        {
            string what = $"level {contentId} loaded";
            string why;
            UnpauseIfPaused();
            try { why = SelfTestGame.StartLevel(contentId); }
            catch (Exception e) { why = "the game's scene loading is not as TubeKit knows it (" + Err(e) + ")"; }
            if (why != null)
            {
                Check(what, false, why);
                yield break;
            }
            Log($"loading {contentId}");
            float t0 = Time.realtimeSinceStartup, since = -1f, report = t0, nextLook = t0 + 1f, pausedSince = -1f;
            while (!Ended)
            {
                // every frame: a module that knows the level will never load ends the wait at once, with no check
                string failure = SelfTestHooks.Failure(contentId);
                if (failure != null)
                {
                    Log($"LoadLevel {contentId}: {failure}");
                    yield break;
                }
                float now = Time.realtimeSinceStartup;
                if (now >= nextLook)
                {
                    nextLook = now + 0.25f;
                    // a pause left over would hold the level at time scale 0
                    UnpauseWhenHeld(ref pausedSince, "LoadLevel");
                    string unmet = Unmet(false, contentId);
                    if (unmet == null) { if (since < 0) since = now; if (now - since >= 2f) break; }
                    else since = -1f;
                    Waiting("LoadLevel " + contentId, t0, ref report, unmet);
                    if (now - t0 > seconds)
                    {
                        Check(what, false, $"not settled after {seconds:F0} s: {unmet ?? "settled only just now"}");
                        yield break;
                    }
                }
                yield return null;
            }
            if (!Ended) Check(what, true, $"{Time.realtimeSinceStartup - t0:F0} s");
        }

        /// <summary>
        /// Goes back to the Hub as the pause menu's first button does (or as the wrist menu does, in a level whose pause
        /// menu has no such button), and waits until it settled. Records the check "back in the Hub".
        /// </summary>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator ReturnToHub(float seconds = 120f)
        {
            const string what = "back in the Hub";
            if (Try(SelfTestGame.InHub) && Try(SelfTestGame.Settled))
            {
                Check(what, true, "already in the Hub");
                yield break;
            }
            // a pause left over from a focus loss would stop the transition at time scale 0
            UnpauseIfPaused();
            yield return null;
            float t0 = Time.realtimeSinceStartup;
            string how;
            if (Try(SelfTestGame.HasPauseButton))
            {
                how = "the pause menu's first button";
                SelfTestRunner.DeliberatePause = true;
                try { SelfTestGame.PauseGame(); } catch (Exception) { }
                yield return new WaitForSecondsRealtime(0.5f);
                try { SelfTestGame.PressPauseButton(); }
                catch (Exception e) { how += " (failed: " + e.GetType().Name + ")"; }
                SelfTestRunner.DeliberatePause = false;
                float tp = Time.realtimeSinceStartup;
                while (!Ended && Time.realtimeSinceStartup - tp < 5f && !Try(SelfTestGame.Transitioning) && !Try(SelfTestGame.InHub))
                    yield return new WaitForSecondsRealtime(0.25f);
                if (!Try(SelfTestGame.Transitioning) && !Try(SelfTestGame.InHub))
                {
                    UnpauseIfPaused();
                    how += ", which did not leave, then the wrist menu's transition";
                    try { SelfTestGame.StartHubTransition(); } catch (Exception e) { how += " (failed: " + e.GetType().Name + ")"; }
                }
            }
            else
            {
                how = "the wrist menu's transition";
                try { SelfTestGame.StartHubTransition(); }
                catch (Exception e)
                {
                    Check(what, false, "the game's scene loading is not as TubeKit knows it (" + Err(e) + ")");
                    yield break;
                }
            }
            Log("returning to the Hub through " + how);
            yield return new WaitForSecondsRealtime(1f);
            float since = -1f, elsewhere = -1f, report = Time.realtimeSinceStartup, pausedSince = -1f;
            bool fellBack = how.Contains("wrist menu");
            while (!Ended)
            {
                float now = Time.realtimeSinceStartup;
                UnpauseWhenHeld(ref pausedSince, "ReturnToHub");
                bool settled = Try(SelfTestGame.Settled), hub = Try(SelfTestGame.InHub);
                bool ok = settled && hub;
                Waiting("ReturnToHub", t0, ref report, ok ? null : Unmet(true, null));
                if (ok) { if (since < 0) since = now; if (now - since >= 2f) break; }
                else since = -1f;
                // the button led somewhere else (a level whose first button restarts it): the wrist menu's way then
                if (settled && !hub && !fellBack)
                {
                    if (elsewhere < 0) elsewhere = now;
                    if (now - elsewhere > 3f)
                    {
                        fellBack = true;
                        how += ", which led elsewhere, then the wrist menu's transition";
                        try { SelfTestGame.StartHubTransition(); } catch (Exception) { }
                    }
                }
                else elsewhere = -1f;
                if (now - t0 > seconds)
                {
                    Check(what, false, $"{how}: not in the Hub after {seconds:F0} s ({Unmet(true, null) ?? "settled only just now"})");
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
            if (!Ended) Check(what, true, $"{how}, {Time.realtimeSinceStartup - t0:F0} s");
        }

        /// <summary>
        /// Draws a picture from a point toward another and saves it as <c>&lt;suite&gt;_&lt;name&gt;.png</c> in the output
        /// folder: 1600 x 900, with the head camera's layers, background color, and post-processing, so a level's sky is
        /// the level's own. Its mean brightness is in
        /// <see cref="LastPictureBrightness"/>.
        /// </summary>
        /// <param name="name">The picture's name.</param>
        /// <param name="from">The camera's position.</param>
        /// <param name="lookAt">The point it looks at.</param>
        /// <param name="fieldOfView">The vertical field of view in degrees.</param>
        public IEnumerator Picture(string name, Vector3 from, Vector3 lookAt, float fieldOfView = 60f)
        {
            const int w = 1600, h = 900;
            LastPictureBrightness = -1f;
            lastPixels = null;
            name = string.IsNullOrEmpty(name) ? "picture" : name;
            RenderTexture rt = null;
            GameObject go = null;
            Camera cam;
            try
            {
                Camera head = null;
                try { head = SelfTestGame.HeadCamera(); } catch (Exception) { }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "TubeKit self-test " + name, antiAliasing = 2 };
                rt.Create();
                go = new GameObject("TubeKit self-test camera");
                cam = go.AddComponent<Camera>();
                cam.stereoTargetEye = StereoTargetEyeMask.None;
                cam.targetTexture = rt;
                cam.clearFlags = CameraClearFlags.Skybox;
                if (head != null)
                {
                    // the head camera's sky: a mod level clears it to one color (its sky), and with no skybox material the
                    // Skybox clear draws the background color, so a new camera's own default color would stand in for it
                    cam.backgroundColor = head.backgroundColor;
                    if (head.clearFlags == CameraClearFlags.SolidColor) cam.clearFlags = CameraClearFlags.SolidColor;
                }
                cam.cullingMask = head != null ? head.cullingMask : ~0;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = head != null ? Mathf.Max(head.farClipPlane, 100f) : 1000f;
                cam.fieldOfView = fieldOfView;
                cam.allowHDR = true;
                try { SelfTestGame.CopyPipelineData(cam, head); }
                catch (Exception e) { Mod.Log.Debug("self-test picture: no post-processing data (" + e.Message + ")"); }
                go.transform.position = from;
                go.transform.LookAt(lookAt, Vector3.up);
            }
            catch (Exception e)
            {
                Log($"picture {name} failed: {e.GetType().Name}: {e.Message}");
                Cleanup(go, rt, null);
                yield break;
            }
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            Texture2D tex = null;
            var prev = RenderTexture.active;
            try
            {
                tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                tex.Apply(false);
                double sum = 0;
                var px = tex.GetPixels32();
                lastPixels = px;
                lastViewProj = cam.projectionMatrix * cam.worldToCameraMatrix;
                foreach (var q in px) sum += 0.2126 * q.r + 0.7152 * q.g + 0.0722 * q.b;
                float mean = px.Length > 0 ? (float)(sum / px.Length) : 0f;
                Directory.CreateDirectory(OutputFolder);
                string file = SelfTestSession.FileStem(Suite + "_" + name) + ".png";
                string path = Path.Combine(OutputFolder, file);
                File.WriteAllBytes(path, tex.EncodeToPNG());
                LastPictureBrightness = mean;
                if (Active) SelfTestRunner.Session.AddPicture(name, file, mean);
                Log($"picture {name}: {file}, brightness {mean:F1} of 255, from {from} toward {lookAt}");
            }
            catch (Exception e)
            {
                Log($"picture {name} failed: {e.GetType().Name}: {e.Message}");
            }
            finally
            {
                RenderTexture.active = prev;
                Cleanup(go, rt, tex);
            }
            if (Active) SelfTestRunner.Session.Write();
        }

        static void Cleanup(GameObject go, RenderTexture rt, Texture2D tex)
        {
            try
            {
                if (go != null)
                {
                    var cam = go.GetComponent<Camera>();
                    if (cam != null) cam.targetTexture = null;
                    UnityEngine.Object.Destroy(go);
                }
                if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
                if (tex != null) UnityEngine.Object.Destroy(tex);
            }
            catch (Exception) { }
        }

        /// <summary>The last picture's mean brightness, 0 to 255, or -1 when it failed.</summary>
        public float LastPictureBrightness { get; private set; }

        Color32[] lastPixels;
        Matrix4x4 lastViewProj;
        const int PictureWidth = 1600, PictureHeight = 900;

        /// <summary>
        /// Counts the pixels of the last picture inside a UI element's rect as the picture's camera saw it, so a check can
        /// tell that something is really drawn there (a component check passes while nothing is drawn). One log line gives
        /// the count and the area on the picture.
        /// </summary>
        /// <param name="area">A UI element, such as a tab's text.</param>
        /// <param name="colorRule">Which pixels count. Null means those that stand out from the area's median brightness by
        /// more than 64 of 255: text and edges on a plain panel.</param>
        /// <returns>The count, or -1 when there is no picture or the area is not on it.</returns>
        /// <example>
        /// <code>
        /// yield return run.WristMenuPicture("tabs");
        /// run.Check("the RETUBED tab's text is drawn", run.PixelsIn(tabText) > 30);
        /// </code>
        /// </example>
        public int PixelsIn(Component area, Func<Color32, bool> colorRule = null)
        {
            int n;
            string where;
            try { n = SelfTestWrist.Count(lastPixels, PictureWidth, PictureHeight, lastViewProj, area, colorRule, out where); }
            catch (Exception e) { n = -1; where = Err(e); }
            Log($"pixels in {(area != null ? area.name : "nothing")}: {n} ({where})");
            return n;
        }

        // ---- the wrist menu

        /// <summary>
        /// Holds the scene's wrist menu open on the desktop, at full scale 0.45 m in front of the head camera and facing
        /// it, and records the check "the wrist menu is open". The hold skips the game's own wrist menu logic for that menu
        /// until the next <see cref="Stage"/>, <see cref="CloseWristMenu"/>, or the suite's end. The players' build has no
        /// hold: the check then fails with the reason.
        /// </summary>
        /// <param name="seconds">The longest wait in real seconds for the menu and its RETUBED tab.</param>
        public IEnumerator OpenWristMenu(float seconds = 30f)
        {
            string why = "the wrist menu did not open in time";
            yield return SelfTestRunner.Flatten(SelfTestWrist.Open(seconds, w => why = w, () => Ended),
                                                e => why = "opening it failed (" + Err(e) + ")", () => Ended);
            if (Ended) yield break;
            Check("the wrist menu is open", why == null, why ?? "held in front of the head camera");
        }

        /// <summary>an exception for a log line or a check's detail: its type, its message, and where it was thrown</summary>
        static string Err(Exception e)
        {
            while (e is System.Reflection.TargetInvocationException && e.InnerException != null) e = e.InnerException;
            var frames = new List<string>();
            foreach (var line in (e.StackTrace ?? "").Split('\n'))
            {
                var f = line.Trim();
                if (f.Length == 0) continue;
                if (f.StartsWith("at ", StringComparison.Ordinal)) f = f.Substring(3);
                frames.Add(f);
                if (frames.Count == 6) break;
            }
            return e.GetType().Name + ": " + e.Message + (frames.Count > 0 ? " (at " + string.Join(" < ", frames) + ")" : "");
        }

        /// <summary>Lets go of the wrist menu: the game's own wrist menu logic is back.</summary>
        public void CloseWristMenu() => SelfTestWrist.Release();

        /// <summary>
        /// True when RETUBED draws the wrist menu's RETUBED tab and TubeKit's pages and buttons are on it (a RETUBED with
        /// its own wrist page). False when TubeKit draws the tab itself. The wrist calls of this class work in both.
        /// </summary>
        public bool WristDrawnByRetubed => WristClient.Active;

        /// <summary>The text on the wrist menu's current tab, such as "RETUBED", or null when there is none.</summary>
        /// <returns>The text, or null.</returns>
        public string WristTab()
        {
            try { return SelfTestWrist.CurrentTab(); }
            catch (Exception e) { Log("reading the wrist menu: " + Err(e)); return null; }
        }

        /// <summary>
        /// Presses a tab of the wrist menu by its text, any mod's tab included, as the player does. Records no check.
        /// </summary>
        /// <param name="name">The tab's text, in any case, such as "RETUBED".</param>
        /// <returns>True when pressed, false when the menu shows no such tab (one log line names the tabs).</returns>
        public bool PressWristTab(string name)
        {
            string why;
            try { why = SelfTestWrist.PressTab(name); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("pressing a wrist tab: " + why);
            return why == null;
        }

        /// <summary>
        /// Presses a control of the RETUBED page that is shown, by its text: a page's or a button's entry, "Back",
        /// "Previous", or "Next". A dimmed control is not pressed. Records no check.
        /// </summary>
        /// <param name="text">The control's text.</param>
        /// <returns>True when pressed, false when it is not shown or dimmed (one log line).</returns>
        public bool PressWristControl(string text)
        {
            string why;
            try { why = SelfTestWrist.PressControl(text); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("pressing a wrist control: " + why);
            return why == null;
        }

        /// <summary>The texts of the RETUBED list's entries on the screen shown now, in order. Empty when the list is not shown.</summary>
        /// <returns>The texts.</returns>
        public IReadOnlyList<string> WristListShown()
        {
            try { return SelfTestWrist.ListShown(); }
            catch (Exception e) { Log("reading the RETUBED list: " + Err(e)); return new string[0]; }
        }

        /// <summary>
        /// Opens one of the mods' settings pages on the wrist menu as the player does (the RETUBED tab, Next or Previous to
        /// its entry, the entry), holding the menu open first, and records the check "the settings page &lt;title&gt; is
        /// shown on the wrist".
        /// </summary>
        /// <param name="page">The page.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator OpenWristSettings(SettingsPage page, float seconds = 30f)
        {
            if (page == null) { Check("the settings page is shown on the wrist", false, "no page given"); yield break; }
            string why = "the page did not open in time";
            yield return SelfTestRunner.Flatten(SelfTestWrist.OpenPage(page, seconds, w => why = w, () => Ended),
                                                e => why = "opening it failed (" + Err(e) + ")", () => Ended);
            if (Ended) yield break;
            Check($"the settings page {page.Title} is shown on the wrist", why == null, why ?? $"{page.Rows.Count} rows, shown on {page.ShownOnWrist} wrist menu(s)");
        }

        /// <summary>
        /// What a settings row's field shows now on the wrist menu, as the player reads it: the value's text, the reason of
        /// a locked row, a button's or label's text. Open the page first with <see cref="OpenWristSettings"/>.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The text, or null when the wrist menu does not show the row (one log line says why).</returns>
        public string WristSettingShown(SettingsRow row)
        {
            string text, why;
            try { text = SelfTestWrist.Shown(row, out why); }
            catch (Exception e) { text = null; why = Err(e); }
            if (text == null) Log("reading a wrist row: " + why);
            return text;
        }

        /// <summary>
        /// Sets a settings row on the wrist menu to the value it shows as <paramref name="shown"/>, through its field as
        /// the player's drag does: the field's own change event writes the entry. A row that looks dimmed is not touched.
        /// Records no check. Open the page first with <see cref="OpenWristSettings"/>.
        /// </summary>
        /// <param name="row">A toggle, choice, or slider row.</param>
        /// <param name="shown">The value as the row shows it, such as "On" or "75 %".</param>
        /// <returns>True when the field was set, false when it is not shown, dimmed, or has no such value (one log line).</returns>
        public bool SetWristSetting(SettingsRow row, string shown)
        {
            string why;
            try { why = SelfTestWrist.Set(row, shown); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("setting a wrist row: " + why);
            return why == null;
        }

        /// <summary>
        /// Presses a settings row on the wrist menu as the player does: a button's click, a toggle's other side. A row that
        /// looks dimmed is not touched. Records no check.
        /// </summary>
        /// <param name="row">A button or toggle row.</param>
        /// <returns>True when pressed, false when it is not shown, dimmed, or takes no press (one log line).</returns>
        public bool PressWristSetting(SettingsRow row)
        {
            string why;
            try { why = SelfTestWrist.Press(row); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("pressing a wrist row: " + why);
            return why == null;
        }

        /// <summary>Whether a settings row's field looks dimmed on the wrist menu: faded, not interactable, and not taking the pointer.</summary>
        /// <param name="row">The row.</param>
        /// <returns>True when it looks dimmed. False when not, or when the wrist menu does not show it (one log line).</returns>
        public bool WristSettingDimmed(SettingsRow row)
        {
            bool? dim;
            string why;
            try { dim = SelfTestWrist.Dimmed(row, out why); }
            catch (Exception e) { dim = null; why = Err(e); }
            if (dim == null) Log("reading a wrist row: " + why);
            return dim == true;
        }

        /// <summary>
        /// Presses one of the mod's wrist buttons as the player does (the RETUBED tab, its list, Next or Previous to the
        /// button) and records the check "the wrist button &lt;name&gt; did what it says": its code ran without an
        /// exception, or the settings page it opens is shown. <see cref="WristButtonPress.FromSelfTest"/> is true.
        /// </summary>
        /// <param name="button">The button, as <see cref="ModWristMenu.AddButton"/> returned it.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator PressWristButton(WristButton button, float seconds = 30f)
        {
            if (button == null) { Check("the wrist button did what it says", false, "no button given"); yield break; }
            string why = "the press did not finish in time";
            yield return SelfTestRunner.Flatten(SelfTestWrist.PressButton(button, seconds, w => why = w, () => Ended),
                                                e => why = "pressing it failed (" + Err(e) + ")", () => Ended);
            if (Ended) yield break;
            Check($"the wrist button {button.Definition.Name} did what it says", why == null, why ?? $"{button.Presses} press(es)");
        }

        /// <summary>
        /// Draws a picture of the wrist menu held open (<see cref="OpenWristMenu"/>), from the head camera toward the menu,
        /// as <see cref="Picture"/> does. Then <see cref="PixelsIn"/> counts what is drawn in a UI element's rect.
        /// </summary>
        /// <param name="name">The picture's name.</param>
        public IEnumerator WristMenuPicture(string name)
        {
            if (!SelfTestWrist.Pose(out var from, out var center))
            {
                Log($"picture {name}: the wrist menu is not held open");
                lastPixels = null;
                yield break;
            }
            yield return Picture(name, from, center, 60f);
        }

        /// <summary>
        /// What TubeKit measured of the scene's wrist menus, as plain lines for the log: each manager and handler and which
        /// is live, each tab with its state and place, the tab row (its layout, the step, the panel, where the RETUBED tab
        /// went or why not), and the Game page's groups with their buttons.
        /// </summary>
        /// <returns>The lines.</returns>
        public string WristMenuReport()
        {
            try { return WristClient.Active ? WristClient.Report() : WristMenus.Report(); }
            catch (Exception e) { return "the wrist menu could not be measured: " + Err(e); }
        }

        /// <summary>
        /// For the self-test only: TubeKit's settings rows (<see cref="SettingsRow.AllowedIn"/>) and wrist buttons read the
        /// scene as this place, so a suite checks a Facility run's rules in a sandbox level. Null goes back to the real
        /// place. The suite's end goes back too.
        /// </summary>
        /// <param name="place">Hub, Sandbox, or Facility, or null.</param>
        public void SetPlaceForTest(SettingsPlaces? place)
        {
            try { SelfTestWrist.SetPlace(place.HasValue ? (int?)(int)place.Value : null); }
            catch (Exception e) { Log("setting the place failed: " + Err(e)); }
        }

        /// <summary>
        /// Spawns an item through the game's own spawning, as the VendO does, and waits until it exists.
        /// </summary>
        /// <param name="contentId">The item's content ID, the game's or a mod's, or the game's item name such as "Laser_Nstar".</param>
        /// <param name="position">Where.</param>
        /// <param name="done">Gets the object, or null when it failed (the reason is in the log).</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        public IEnumerator Spawn(string contentId, Vector3 position, Action<GameObject> done, float seconds = 60f)
        {
            UnityEngine.Object def = null;
            try { def = SelfTestGame.FindItem(contentId); }
            catch (Exception e) { Log($"spawn {contentId}: the game's items are not as TubeKit knows them ({e.GetType().Name}: {e.Message})"); }
            GameObject got = null;
            if (def == null)
            {
                Log($"spawn {contentId}: no item has this ID");
            }
            else
            {
                bool finished = false;
                string error = null;
                try { SelfTestGame.SpawnAsync(def, position, (g, err) => { got = g; error = err; finished = true; }); }
                catch (Exception e) { error = Err(e); finished = true; }
                float t0 = Time.realtimeSinceStartup;
                while (!finished && !Ended && Time.realtimeSinceStartup - t0 < seconds) yield return null;
                if (!finished) Log($"spawn {contentId}: not there after {seconds:F0} s");
                else if (error != null) Log($"spawn {contentId} failed: {error}");
                else if (got == null) Log($"spawn {contentId}: the game gave no object");
            }
            var result = got;
            Backend.Safe.Run(Mod.Log, Suite + ": the Spawn callback", () => done?.Invoke(result));
        }

        /// <summary>
        /// Opens one of the mod's settings pages in the Hub's ConfiguR app, as the player does on the VendO, and records
        /// the check "the settings page &lt;title&gt; is shown". Call it in the Hub. Only a page that is in ConfiguR
        /// opens here (<see cref="SettingsPageOptions.OnConfiguR"/>). A page on the wrist only, the default, opens with
        /// <see cref="OpenWristSettings"/>.
        /// </summary>
        /// <param name="page">The page, as <see cref="SettingsPage"/> returned it.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        /// <example>
        /// <code>
        /// yield return run.OpenSettings(page);
        /// run.Check("the toggle shows On", run.SettingShown(row) == "On");
        /// run.Check("a press turns it off", run.PressSetting(row) &amp;&amp; !entry.Value);
        /// </code>
        /// </example>
        public IEnumerator OpenSettings(SettingsPage page, float seconds = 60f)
        {
            if (page == null)
            {
                Check("the settings page is shown", false, "no page given");
                yield break;
            }
            string what = $"the settings page {page.Title} is shown";
            if (!Backend.SettingsHub.InConfiguR(page))
            {
                Check(what, false, "the page is on the wrist only (OnConfiguR false): open it with OpenWristSettings");
                yield break;
            }
            string why = "the page did not open in time";
            bool finished = false;
            yield return SelfTestRunner.Flatten(SelfTestSettings.Open(page, seconds, w => { why = w; finished = true; }, () => Ended),
                                                e => { why = "opening it failed (" + Err(e) + ")"; finished = true; },
                                                () => Ended);
            if (Ended) yield break;
            if (!finished) why = "opening it ended early";
            if (why == null && page.ShownIn < 1) why = "the ConfiguR app shows the tab, but TubeKit built no rows for it";
            Check(what, why == null, why ?? $"{page.Rows.Count} rows, shown in {page.ShownIn} ConfiguR app(s)");
        }

        /// <summary>
        /// What a settings row's widget shows now in the ConfiguR app, as the player reads it: the toggle's side, the
        /// slider's value as written on it, the choice's label, a button's or label's text. Read from the widget itself,
        /// so a widget that did not follow its entry shows. Open the page first with <see cref="OpenSettings"/>.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>The text, or null when no app shows the row (one log line says why).</returns>
        public string SettingShown(SettingsRow row)
        {
            string text, why;
            try { text = SelfTestSettings.Shown(row, out why); }
            catch (Exception e) { text = null; why = Err(e); }
            if (text == null) Log("reading a settings row: " + why);
            return text;
        }

        /// <summary>
        /// Sets a settings row to the value it shows as <paramref name="shown"/> through its widget, as the player does:
        /// the toggle's side is pressed, or the slider is moved, and the widget's own change event writes the entry
        /// (SettingChanged and the row's Changed follow, and a slider saves once it is still). A row that looks dimmed is
        /// not touched, as the player cannot. Records no check: the return value and the entry say what happened.
        /// Open the page first with <see cref="OpenSettings"/>.
        /// </summary>
        /// <param name="row">A toggle, choice, or slider row.</param>
        /// <param name="shown">The value as the row shows it, such as "On", "High", or "75 %".</param>
        /// <returns>True when the widget was set, false when no app shows the row, it looks dimmed, or it shows no such
        /// value (one log line says which).</returns>
        public bool SetSetting(SettingsRow row, string shown)
        {
            string why;
            try { why = SelfTestSettings.Set(row, shown); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("setting a settings row: " + why);
            return why == null;
        }

        /// <summary>
        /// Presses a settings row's widget as the player does: a button's click, a toggle's other side. A row that looks
        /// dimmed is not touched. Records no check. Open the page first with <see cref="OpenSettings"/>.
        /// </summary>
        /// <param name="row">A button or toggle row.</param>
        /// <returns>True when the widget was pressed, false when no app shows the row, it looks dimmed, or it takes no
        /// press (one log line says which).</returns>
        public bool PressSetting(SettingsRow row)
        {
            string why;
            try { why = SelfTestSettings.Press(row); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log("pressing a settings row: " + why);
            return why == null;
        }

        /// <summary>
        /// Whether a settings row's widget looks dimmed in the ConfiguR app: faded, not interactable, and not taking the
        /// pointer, as a row whose <see cref="SettingsRow.Enabled"/> or <see cref="SettingsRow.EnabledWhen"/> says no.
        /// </summary>
        /// <param name="row">The row.</param>
        /// <returns>True when it looks dimmed. False when it does not, or when no app shows it (one log line).</returns>
        public bool SettingDimmed(SettingsRow row)
        {
            bool? dim;
            string why;
            try { dim = SelfTestSettings.Dimmed(row, out why); }
            catch (Exception e) { dim = null; why = Err(e); }
            if (dim == null) Log("reading a settings row: " + why);
            return dim == true;
        }

        /// <summary>The text on a settings page's tab in the ConfiguR app, or null when no app shows the page (one log line).</summary>
        /// <param name="page">The page.</param>
        /// <returns>The tab's text, or null.</returns>
        public string SettingsTabText(SettingsPage page)
        {
            string text, why;
            try { text = SelfTestSettings.TabText(page, out why); }
            catch (Exception e) { text = null; why = Err(e); }
            if (text == null) Log("reading a settings tab: " + why);
            return text;
        }

        /// <summary>
        /// How many of a settings page's rows the ConfiguR app built: <see cref="SettingsPage.Rows"/>' count when every
        /// row could be built. -1 when no app shows the page.
        /// </summary>
        /// <param name="page">The page.</param>
        /// <returns>The number of rows built, or -1.</returns>
        public int SettingsRowCount(SettingsPage page)
        {
            try { return SelfTestSettings.RowCount(page); }
            catch (Exception e) { Log("reading a settings page: " + Err(e)); return -1; }
        }

        /// <summary>
        /// Presses one of the mod's buttons on the main page of the scene's VendO, as the player does, and records the check
        /// "the VendO button &lt;name&gt; did what it says". The VendO is switched on when it is off and goes to its main
        /// page, the page scrolls to the button, and the button's own click runs. The check passes when the press's code
        /// ran without an exception, or the VendO shows what the press opens: the settings page's tab in the ConfiguR
        /// app, the folder, or the item in the item spawner. <see cref="VendoButtonPress.FromSelfTest"/> is true for the
        /// press.
        /// </summary>
        /// <param name="button">The button, as <see cref="ModVendo.AddButton"/> returned it.</param>
        /// <param name="seconds">The longest wait in real seconds.</param>
        /// <example>
        /// <code>
        /// yield return run.PressVendoButton(button);
        /// run.Check("one press", button.Presses == 1);
        /// </code>
        /// </example>
        public IEnumerator PressVendoButton(VendoButton button, float seconds = 60f)
        {
            if (button == null)
            {
                Check("the VendO button did what it says", false, "no button given");
                yield break;
            }
            string what = $"the VendO button {button.Definition.Name} did what it says";
            string why = "the press did not finish in time", detail = null;
            bool finished = false;
            yield return SelfTestRunner.Flatten(SelfTestVendoButtons.Press(button, seconds, (w, d) => { why = w; detail = d; finished = true; }, () => Ended),
                                                e => { why = "pressing it failed (" + Err(e) + ")"; finished = true; },
                                                () => Ended);
            if (Ended) yield break;
            if (!finished) why = "pressing it ended early";
            Check(what, why == null, why ?? detail ?? "");
        }

        /// <summary>
        /// Whether the main page of the scene's VendO has the button now, not hidden. A button the page shows only after a
        /// scroll counts as shown. Records no check.
        /// </summary>
        /// <param name="button">The button.</param>
        /// <returns>True when it is there. False when not (one log line says why).</returns>
        public bool VendoButtonShown(VendoButton button)
        {
            string why;
            try { why = button == null ? "no button given" : SelfTestVendoButtons.Shown(button); }
            catch (Exception e) { why = Err(e); }
            if (why != null) Log($"the VendO button {button?.Definition.Name}: {why}");
            return why == null;
        }

        /// <summary>
        /// The name of the app the scene's VendO shows now, as the game names it: "VendOS" for its main page, "ConfiguR",
        /// "Spawnr", and so on. Null when there is no VendO with a main page, or it shows nothing yet.
        /// </summary>
        /// <returns>The app's name, or null.</returns>
        public string VendoCurrentApp()
        {
            try { return SelfTestVendoButtons.CurrentApp(); }
            catch (Exception e) { Log("reading the VendO: " + Err(e)); return null; }
        }

        /// <summary>Runs the wrist menu's Clear Everything: every item no hand holds is removed.</summary>
        public void ClearEverything()
        {
            try { SelfTestGame.ClearUnequipped(); }
            catch (Exception e) { Log("Clear Everything failed: " + Err(e)); }
        }
    }

    /// <summary>
    /// A mod's desktop self-test: suites of checks that run in the game without a headset, started from the command line
    /// or by TubeKit's test runner. Reach it as <c>mod.SelfTest</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The game starts a suite when its command line has <c>-tubekit-selftest &lt;mod GUID&gt;:&lt;suite&gt;</c>. Add
    /// <c>-tubekit-selftest-out &lt;folder&gt;</c> for the pictures and results (default <c>BepInEx\selftest</c>), and
    /// <c>-tubekit-selftest-keep</c> to leave the game open after the run. Without them nothing of the self-test runs.
    /// </para>
    /// <para>
    /// The run writes <c>&lt;GUID&gt;.&lt;suite&gt;.selftest.json</c> and <c>.txt</c> in the output folder, and one summary
    /// line, <c>self-test &lt;GUID&gt;:&lt;suite&gt;: N passed, M failed</c>, then quits with a <see cref="SelfTestExit"/> code.
    /// </para>
    /// <para>
    /// Keep suites out of the players' build: put them in files the release build leaves out, as TubeKit's project
    /// template does with <c>SelfTest*.cs</c>.
    /// </para>
    /// </remarks>
    public sealed class ModSelfTest
    {
        readonly TubeMod mod;
        readonly List<string> suites = new List<string>();

        internal ModSelfTest(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>True when the command line asks for one of this mod's suites.</summary>
        public bool Requested => SelfTestArgs.IsFor(mod.Guid);

        /// <summary>The suites added so far.</summary>
        public IReadOnlyList<string> Suites
        {
            get { lock (suites) return suites.ToArray(); }
        }

        /// <summary>
        /// Adds a suite. When the command line names it, it starts after TubeKit started (and in the Hub, by default).
        /// Adding a name twice keeps the first.
        /// </summary>
        /// <param name="name">The suite's name, such as "vendo". Letters, digits, hyphens, and underscores.</param>
        /// <param name="routine">The suite.</param>
        /// <param name="options">Time limit and start. Null means the defaults.</param>
        public void Suite(string name, Func<SelfTestRun, IEnumerator> routine, SelfTestOptions options = null)
        {
            if (string.IsNullOrEmpty(name) || !ValidName(name))
            {
                mod.Log.Warning($"self-test suite \"{name}\" is not added: use letters, digits, hyphens, and underscores.");
                return;
            }
            if (routine == null)
            {
                mod.Log.Warning($"self-test suite {name} is not added: it has no routine.");
                return;
            }
            lock (suites)
            {
                foreach (var s in suites)
                    if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase))
                    {
                        mod.Log.Warning($"self-test suite {name} was added twice. The first stays.");
                        return;
                    }
                suites.Add(name);
            }
            SelfTestRunner.OfferSuite(mod, name, routine, options);
        }

        static bool ValidName(string name)
        {
            foreach (char c in name)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '-' || c == '_')) return false;
            return true;
        }
    }
}
