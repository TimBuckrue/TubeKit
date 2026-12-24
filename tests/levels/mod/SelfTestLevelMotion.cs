// The suite "levels-motion", of the level feature "motion" (found by its method AddFeatureSuites_Motion). Its level is
// "Test Motion Yard", package_motion\levels.json beside the DLL (make_package_motion.py, the vector case ok_yard). Each
// check logs what it measured.
//   - poses against the package's keys over time, read at the motion's own clock (LevelMotion.TimeOf): Slider (Once, a
//     body: its Rigidbody's pose), Shuttle (There and back), Spinner (Loop, a rotation), Rail (Ping-pong, a body), and
//     Fast (speed 2), and the clocks against the game's time, also in the game's slow motion
//   - the lift: the test player and a magazine resting on it, through a rise and a sink at 1 m/s
//   - the hidden node is off, the bulb blinks, the lamp's intensity changes
//   - the bullets' box holds the Flyer's sweep, 150 m up
//   - shots: three at the Rail moving on its rail land on TubeKit's receiver and leave no impact effect, three at the
//     still Backstop leave theirs (the control), and pictures of the Rail after the shots
//   - ResetAll puts every part back at its start
//   - after the leave: no motion player, no node of the level
// The suite reads TubeKit's motion player by reflection (TubeKit.Backend.LevelMotion.Current): a self-test only.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-motion
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal LevelHandle MotionYard, SignalYard;

        // the yard's node indexes and values, as make_package_motion.py writes them (cases.py, YARD)
        const int NSlider = 1, NShuttle = 2, NSpinner = 3, NRail = 4, NFast = 5, NLift = 6, NBlinker = 8, NLamp = 10, NFlyer = 11;

        void AddFeatureSuites_Motion()
        {
            if (!Mod.SelfTest.Requested) return;
            var file = Mod.Levels.AddPackage(Mod.Items.LoadPackage("package_motion"));
            MotionYard = file.Level("MotionYard");
            SignalYard = file.Level("SignalYard");
            Mod.SelfTest.Suite("levels-motion", MotionSuite, new SelfTestOptions { TimeLimitSeconds = 1500f });
            Mod.SelfTest.Suite("levels-signals", SignalSuite, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        // ------------------------------------------------------------------------------------------------ the player, by reflection

        static readonly Type MotionType = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.LevelMotion");
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static object MotionNow() => MotionType?.GetField("Current", Any)?.GetValue(null);

        static float TimeOf(int node)
        {
            var m = MotionNow();
            return m == null ? -2f : (float)MotionType.GetMethod("TimeOf", Any).Invoke(m, new object[] { node });
        }

        static int Shots() => MotionNow() is object m ? (int)MotionType.GetProperty("Shots", Any).GetValue(m) : -1;

        static List<string> History() => MotionNow() is object m ? (List<string>)MotionType.GetField("History", Any).GetValue(m) : new List<string>();

        static void ResetAll()
        {
            var m = MotionNow();
            if (m != null) MotionType.GetMethod("ResetAll", Any).Invoke(m, null);
        }

        static GameObject Node(string name) => Probe.Named(name).FirstOrDefault(g => g.scene.IsValid());

        string yardRoot;

        /// <summary>the objects of these names still under a root of the level's root's name, with their scene and path, after the leave</summary>
        static List<string> LeftOf(string root, params string[] names)
        {
            var left = new List<string>();
            foreach (var n in names)
                foreach (var g in Probe.Named(n))
                {
                    if (g == null || !g.scene.IsValid()) continue;
                    if (root != null && g.transform.root.name != root) continue;
                    var path = new List<string>();
                    for (var t = g.transform; t != null; t = t.parent) path.Insert(0, t.name);
                    left.Add(string.Join("/", path.ToArray()) + " in " + g.scene.name + (g.activeInHierarchy ? "" : " (off)"));
                }
            return left;
        }

        /// <summary>the mean brightness, 0 to 255, of the middle of a picture the run saved, or -1</summary>
        static float MiddleBrightness(SelfTestRun run, string name)
        {
            try
            {
                var files = System.IO.Directory.GetFiles(run.OutputFolder, "*" + name + ".png", System.IO.SearchOption.AllDirectories);
                if (files.Length == 0) return -1f;
                var tex = new Texture2D(2, 2);
                tex.LoadImage(System.IO.File.ReadAllBytes(files[0]));
                int w = tex.width, h = tex.height, r = Mathf.Max(4, Mathf.Min(w, h) / 20);
                double sum = 0; int n = 0;
                for (int y = h / 2 - r; y < h / 2 + r; y++)
                    for (int x = w / 2 - r; x < w / 2 + r; x++) { var c = tex.GetPixel(x, y); sum += (c.r + c.g + c.b) / 3f * 255f; n++; }
                UnityEngine.Object.Destroy(tex);
                return n > 0 ? (float)(sum / n) : -1f;
            }
            catch (Exception) { return -1f; }
        }

        static string V(Vector3 v) => "(" + v.x.ToString("F3", CultureInfo.InvariantCulture) + ", " + v.y.ToString("F3", CultureInfo.InvariantCulture) + ", " + v.z.ToString("F3", CultureInfo.InvariantCulture) + ")";

        static string F(float f) => f.ToString("F3", CultureInfo.InvariantCulture);

        /// <summary>the pose a body is moved to (its Rigidbody's), else its transform's</summary>
        static Vector3 PosOf(GameObject go)
        {
            var rb = go.GetComponent<Rigidbody>();
            return rb != null ? rb.position : go.transform.position;
        }

        // ------------------------------------------------------------------------------------------------ the suite

        IEnumerator MotionSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the motion yard was read", MotionYard != null)) yield break;
            run.Check("its motion player type is there", MotionType != null);
            // every check holds at any frame rate: parts in the frame are read against the game's time of the same frame,
            // parts in the physics step against the fixed step. The rate is only logged
            run.Log($"the game runs at {F(1f / Mathf.Max(1e-4f, Time.smoothDeltaTime))} frames a second, the physics step {F(Time.fixedDeltaTime * 1000f)} ms");

            run.Stage("loading the motion yard", 320f);
            yield return run.LoadLevel(MotionYard.ContentId);
            yield return Until(() => MotionYard.IsBuilt || MotionYard.FailReason != null, 30f);
            if (!run.Check("the yard was built", MotionYard.IsBuilt, MotionYard.FailReason ?? "")) yield break;
            yield return run.WaitGame(0.5f);
            if (!run.Check("its motion player stands", MotionNow() != null, "the level feature motion is off for this level: its warning in the log says why")) yield break;
            yardRoot = Node("Slider") != null ? Node("Slider").transform.root.name : null;
            run.Log("the yard's root: " + (yardRoot ?? "none"));
            run.ClearEverything();

            run.Stage("parts follow their keys", 120f);
            yield return run.Guard("poses", Poses(run));
            run.Stage("speed and the game's clock", 120f);
            yield return run.Guard("clocks", Clocks(run));
            run.Stage("shown and hidden, the lamp", 60f);
            yield return run.Guard("shown", Shown(run));
            run.Stage("the bullets' box", 60f);
            yield return run.Guard("bullets", BulletBox(run));
            run.Stage("the lift", 180f);
            yield return run.Guard("lift", LiftRide(run));
            run.Stage("shots", 240f);
            yield return run.Guard("shots", MotionShots(run));
            run.Stage("the reset", 60f);
            yield return run.Guard("reset", Reset(run));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !MotionYard.IsCurrent, 30f);
            yield return run.WaitGame(1f);
            run.Check("after the leave, no motion player stands", MotionNow() == null);
            var left = LeftOf(yardRoot, "Slider", "Lift", "Rail", "Flyer", "Secret", "Bulb");
            run.Check("after the leave, no node of the yard is left", left.Count == 0, string.Join(", ", left.ToArray()));
            run.Check("after the leave, the game's clock runs at its own speed", Mathf.Abs(Time.timeScale - 1f) < 0.01f, "time scale " + F(Time.timeScale));
        }

        /// <summary>the parts' poses at their own clocks, against the keys, every 0.2 s of game time for 4.5 s from the start</summary>
        IEnumerator Poses(SelfTestRun run)
        {
            ResetAll();
            var slider = Node("Slider"); var shuttle = Node("Shuttle"); var spinner = Node("Spinner"); var rail = Node("Rail"); var fast = Node("Fast");
            if (!run.Check("the moving parts stand", slider && shuttle && spinner && rail && fast)) yield break;
            run.Check("Slider and Rail have colliders, so they are kinematic interpolated bodies",
                slider.GetComponent<Rigidbody>() is Rigidbody a && a.isKinematic && a.interpolation == RigidbodyInterpolation.Interpolate
                && rail.GetComponent<Rigidbody>() is Rigidbody b && b.isKinematic);
            run.Check("Shuttle has no collider, so no body", shuttle.GetComponent<Rigidbody>() == null);
            float worstSlider = 0f, worstShuttle = 0f, worstSpin = 0f, worstRail = 0f;
            bool shuttleWent = false, railTurned = false, spinWrapped = false;
            float lastSpin = -1f, lastRail = -1f;
            for (int i = 0; i < 23; i++)
            {
                yield return run.WaitGame(0.2f);
                float ts = TimeOf(NSlider), th = TimeOf(NShuttle), tn = TimeOf(NSpinner), tr = TimeOf(NRail);
                // Once, -6 to -4 over 2 s
                worstSlider = Mathf.Max(worstSlider, Mathf.Abs(PosOf(slider).x - (-6f + Mathf.Clamp(ts, 0f, 2f))));
                // There and back, 6 to 8 over 1 s
                worstShuttle = Mathf.Max(worstShuttle, Mathf.Abs(shuttle.transform.position.x - (6f + 2f * th)));
                if (th > 0.5f) shuttleWent = true;
                // Loop, 90 degrees a second about y
                float yaw = spinner.transform.eulerAngles.y;
                worstSpin = Mathf.Max(worstSpin, Mathf.Abs(Mathf.DeltaAngle(yaw, 90f * tn)));
                if (lastSpin >= 0f && tn < lastSpin) spinWrapped = true;
                lastSpin = tn;
                // Ping-pong, -1 to 1 over 2 s
                worstRail = Mathf.Max(worstRail, Mathf.Abs(PosOf(rail).x - (-1f + tr)));
                if (lastRail >= 0f && tr < lastRail) railTurned = true;
                lastRail = tr;
                if (i % 5 == 0) run.Log($"t {F(Time.time)}: Slider {F(ts)} {V(PosOf(slider))}, Shuttle {F(th)} {V(shuttle.transform.position)}, Spinner {F(tn)} yaw {F(yaw)}, Rail {F(tr)} {V(PosOf(rail))}");
            }
            run.Check("Slider (Once) followed its keys and stays at its end", worstSlider < 0.01f && Mathf.Abs(TimeOf(NSlider) - 2f) < 1e-4f && Mathf.Abs(PosOf(slider).x + 4f) < 0.005f, "worst " + F(worstSlider) + " m, at " + V(PosOf(slider)));
            run.Check("Shuttle (There and back) went out, came back, and stopped at its start", worstShuttle < 0.01f && shuttleWent && TimeOf(NShuttle) == 0f && Mathf.Abs(shuttle.transform.position.x - 6f) < 0.005f, "worst " + F(worstShuttle) + " m");
            run.Check("Spinner (Loop) turned with its keys and started over", worstSpin < 0.5f && spinWrapped, "worst " + F(worstSpin) + " degrees");
            run.Check("Rail (Ping-pong) followed its keys and turned back at its end", worstRail < 0.01f && railTurned, "worst " + F(worstRail) + " m");
            run.Check("History says Slider reached its end", History().Any(l => l.EndsWith(" motion " + NSlider + " end")), string.Join(" | ", History().Skip(System.Math.Max(0, History().Count - 8)).ToArray()));
        }

        /// <summary>the clocks against game time: speed 1 and 2, and both at half in the game's slow motion</summary>
        IEnumerator Clocks(SelfTestRun run)
        {
            ResetAll();
            yield return null;
            float t0 = Time.time, s0 = TimeOf(NSpinner), f0 = TimeOf(NFast);
            yield return run.WaitGame(0.5f);
            float dt = Time.time - t0, ds = TimeOf(NSpinner) - s0, df = TimeOf(NFast) - f0;
            run.Check("a speed of 1 runs with the game's time", Mathf.Abs(ds - dt) < 0.03f, $"{F(ds)} s of clip in {F(dt)} s of game time");
            run.Check("a speed of 2 runs twice as fast", Mathf.Abs(df - 2f * dt) < 0.05f, $"{F(df)} s of clip in {F(dt)} s of game time");

            TimeManager tm = null;
            try { tm = Singleton<TimeManager>.I; } catch (Exception) { }
            if (!run.Check("the game's time manager is there", tm != null)) yield break;
            tm.StartSlowdown(0.5f, 6f, 0f, 0f, false, "tubekit-motion-test");
            yield return new WaitForSecondsRealtime(0.5f);
            float r0 = Time.realtimeSinceStartup, g0 = Time.time, sp0 = TimeOf(NSpinner), ra0 = TimeOf(NRail);
            yield return new WaitForSecondsRealtime(1f);
            float real = Time.realtimeSinceStartup - r0, game = Time.time - g0;
            float sp = Mathf.Repeat(TimeOf(NSpinner) - sp0, 4f), ra = Mathf.Abs(TimeOf(NRail) - ra0);
            float scale = Time.timeScale;
            tm.StopAllSlowdowns();
            run.Log($"slow motion: time scale {F(scale)}, {F(game)} s of game time in {F(real)} s, Spinner {F(sp)} s, Rail {F(ra)} s (a turn at its end can shorten Rail's)");
            // the game's time against the wall clock says nothing on a busy PC (Unity caps a long frame's step): the time
            // scale is the game's slow motion, and the parts are checked against the game's time
            run.Check("in the game's slow motion, the time scale is a half", Mathf.Abs(scale - 0.5f) < 0.01f, F(scale));
            run.Check("a part in the frame (Spinner) slows with it", Mathf.Abs(sp - game) < 0.05f, $"{F(sp)} s of clip in {F(game)} s of game time");
            run.Check("a part in the physics step (Rail) slows with it", ra <= game + 0.05f + 2f * Time.fixedDeltaTime && ra > 0.2f, $"{F(ra)} s of clip in {F(game)} s of game time");
            yield return run.WaitGame(0.5f);
        }

        IEnumerator Shown(SelfTestRun run)
        {
            var secret = Probe.Named("Secret").FirstOrDefault();
            run.Check("the hidden node is there and off", secret != null && !secret.activeSelf);
            var bulb = Probe.Named("Bulb").FirstOrDefault();
            var lamp = Node("Lamp")?.GetComponent<Light>();
            if (!run.Check("the bulb and the lamp stand", bulb != null && lamp != null)) yield break;
            bool on = false, off = false;
            float lo = float.MaxValue, hi = 0f;
            for (int i = 0; i < 30; i++)
            {
                yield return run.WaitGame(0.1f);
                if (bulb.activeSelf) on = true; else off = true;
                lo = Mathf.Min(lo, lamp.intensity);
                hi = Mathf.Max(hi, lamp.intensity);
            }
            run.Check("the bulb blinks: seen on and off", on && off);
            run.Check("the lamp's intensity follows its keys, 1 to 5", lo < 1.6f && hi > 4.4f && hi <= 5.001f, $"from {F(lo)} to {F(hi)}");
        }

        IEnumerator BulletBox(SelfTestRun run)
        {
            Bounds? box = null;
            try
            {
                var lg = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.LevelGame");
                var m = lg.GetMethod("ProjectileBounds", Any);
                var args = new object[] { MotionYardScene(), null };
                box = (Bounds?)m.Invoke(null, args);
            }
            catch (Exception e) { run.Log("the bullets' box: " + e.GetType().Name + ": " + e.Message); }
            run.Check("the bullets' box holds the Flyer's sweep, 150 m up", box.HasValue && box.Value.Contains(new Vector3(12f, 150f, -12f)), box.HasValue ? $"box {V(box.Value.min)} to {V(box.Value.max)}" : "no box");
            yield break;
        }

        static UnityEngine.SceneManagement.Scene MotionYardScene()
        {
            var floor = Node("Floor");
            return floor != null ? floor.scene : UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        }

        /// <summary>the player and a magazine on the lift through a rise and a sink: the offset from the floor's top, and grounded</summary>
        IEnumerator LiftRide(SelfTestRun run)
        {
            var lift = Node("Lift");
            var p = Singleton<Player>.I;
            if (!run.Check("the lift and the player stand", lift != null && p != null)) yield break;
            GameObject mag = null;
            string magId = null;
            try { magId = run.Arms.MagazineFor("G17Gen3"); } catch (Exception) { }
            if (magId != null) yield return run.Spawn(magId, new Vector3(2f, 1f, -2f), g => mag = g, 30f);
            run.Check("a magazine to rest on the lift", mag != null);
            ResetAll();
            yield return run.WaitGame(0.1f);
            float Top() => lift.GetComponent<Rigidbody>().position.y + 0.1f;
            p.Teleport(new Vector3(8f, Top() + 0.05f, -6.5f), Vector3.forward, false);
            if (mag != null)
            {
                var rb = mag.GetComponent<Rigidbody>();
                mag.transform.SetPositionAndRotation(new Vector3(9f, Top() + 0.05f, -5.5f), Quaternion.Euler(0f, 0f, 90f));
                if (rb != null) { rb.position = mag.transform.position; rb.linearVelocity = Vector3.zero; }
            }
            var rise = new List<float>(); var sink = new List<float>(); var magRel = new List<float>();
            bool grounded = true;
            float playerStart = p.transform.position.y, topStart = Top(), playerHigh = playerStart;
            float t0 = TimeOf(NLift);
            run.Log($"lift at clock {F(t0)}, top {F(topStart)}, player feet {F(playerStart)}");
            while (TimeOf(NLift) < 7.8f && TimeOf(NLift) >= t0 - 0.01f)
            {
                yield return run.WaitGame(0.25f);
                float t = TimeOf(NLift), top = Top(), feet = p.transform.position.y;
                bool g = p.CharacterController != null && p.CharacterController.IsGrounded;
                playerHigh = Mathf.Max(playerHigh, feet);
                if (t > 2.5f && t < 3.5f) rise.Add(feet - top);
                if (t > 6.5f && t < 7.5f) sink.Add(feet - top);
                if (t > 2.2f && t < 7.8f && !g) grounded = false;
                if (mag != null) magRel.Add(mag.transform.position.y - top);
                run.Log($"  clock {F(t)}: top {F(top)} feet {F(feet)} off {F(feet - top)} grounded {g} magazine {(mag != null ? F(mag.transform.position.y - top) : "-")}");
            }
            string Stat(List<float> l) => l.Count == 0 ? "none" : $"{F(l.Average())} ({F(l.Min())} to {F(l.Max())}, {l.Count} samples)";
            run.Log($"rising: feet minus top {Stat(rise)}; sinking: {Stat(sink)}");
            run.Check("the player rose with the lift, 2 m", playerHigh - playerStart > 1.85f, F(playerHigh - playerStart) + " m");
            run.Check("rising, the player rode steadily (within 0.15 m of the top, spread under 0.04 m)", rise.Count > 2 && rise.All(x => Mathf.Abs(x) < 0.15f) && rise.Max() - rise.Min() < 0.04f, Stat(rise));
            run.Check("sinking, the player rode steadily", sink.Count > 2 && sink.All(x => Mathf.Abs(x) < 0.15f) && sink.Max() - sink.Min() < 0.04f, Stat(sink));
            run.Check("the player was grounded all the way", grounded);
            if (mag != null)
                run.Check("the magazine rested on the lift and never fell through", magRel.All(x => x > -0.05f && x < 0.5f), "from " + F(magRel.Min()) + " to " + F(magRel.Max()) + " above the top");
            if (mag != null) UnityEngine.Object.Destroy(mag);
            p.Teleport(Vector3.zero, Vector3.forward, false);
            yield return run.WaitGame(0.5f);
        }

        static int ImpactEffects() => UnityEngine.Object.FindObjectsByType<ProjectileImpactEffect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Length;

        IEnumerator MotionShots(SelfTestRun run)
        {
            var rail = Node("Rail");
            if (!run.Check("the rail stands", rail != null)) yield break;
            run.Check("the rail's collider has TubeKit's hit receiver", rail.GetComponent("MotionHit") != null);
            var surface = rail.GetComponent<SurfaceMaterial>();
            run.Check("the rail keeps its surface, its impact effect off", surface != null && surface.disableProjectileImpactVFX);

            GameObject gun = null, mag = null;
            string magId = run.Arms.MagazineFor("G17Gen3"), round = run.Arms.RoundFor("G17Gen3");
            yield return run.Spawn("G17Gen3", new Vector3(0f, 1.3f, 3f), g => gun = g, 60f);
            if (magId != null) yield return run.Spawn(magId, new Vector3(0.3f, 1.3f, 3f), g => mag = g, 60f);
            if (!run.Check("a pistol and magazine", gun != null && mag != null && round != null)) yield break;
            run.Arms.Carry(gun, new Vector3(14f, 1.3f, -3f), Quaternion.LookRotation(Vector3.forward));
            yield return run.WaitGame(0.3f);
            run.Arms.Fill(mag, round, -1);
            bool seated = false, ch = false;
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => ch = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi);
            if (!run.Check("the pistol is ready", seated && ch)) yield break;

            // the control: the still Backstop, with its surface, leaves impact effects
            int before = ImpactEffects();
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 3, x => r = x);
            yield return run.WaitGame(0.2f);
            int control = ImpactEffects() - before;
            run.Log("at the Backstop: " + (r?.ToString() ?? "no report") + $", {control} new impact effects");
            run.Check("the control: shots at the still Backstop leave impact effects", control > 0, control + " effects");
            yield return run.WaitGame(3f);

            // the rail moving on its rail
            run.Arms.Carry(gun, new Vector3(0f, 1.3f, 3f), Quaternion.LookRotation(Vector3.forward));
            yield return run.WaitGame(0.3f);
            int shots = Shots();
            before = ImpactEffects();
            r = null;
            yield return run.Arms.Fire(gun, 3, x => r = x);
            yield return run.WaitGame(0.2f);
            int hits = Shots() - shots, effects = ImpactEffects() - before;
            run.Log("at the Rail: " + (r?.ToString() ?? "no report") + $", {hits} hits on TubeKit's receiver, {effects} new impact effects");
            run.Check("shots at the moving Rail land on TubeKit's receiver", hits >= 3, hits + " hits");
            run.Check("and leave no impact effect that could hang in the air", effects == 0, effects + " effects");
            var at = PosOf(rail);
            yield return run.Guard("picture", run.Picture("motion_rail_after_shots", new Vector3(1.2f, 1.6f, 4.2f), new Vector3(0f, 1.3f, 6f)));
            yield return run.WaitGame(1f);
            yield return run.Guard("picture", run.Picture("motion_rail_moved_on", new Vector3(1.2f, 1.6f, 4.2f), new Vector3(0f, 1.3f, 6f)));
            run.Log($"the rail was at {V(at)} after the shots and is at {V(PosOf(rail))} a second later");
            float face = MiddleBrightness(run, "motion_rail_after_shots");
            run.Check("the Rail's face is drawn, not black, so a mark on it would show", face > 40f, "mean brightness " + F(face) + " of 255");
            UnityEngine.Object.Destroy(gun);
            UnityEngine.Object.Destroy(mag);
        }

        IEnumerator Reset(SelfTestRun run)
        {
            yield return run.WaitGame(1f);
            ResetAll();
            yield return null;
            var slider = Node("Slider");
            run.Check("after ResetAll, Slider is back at its start", slider != null && Mathf.Abs(PosOf(slider).x + 6f) < 0.05f, slider != null ? V(PosOf(slider)) : "none");
            run.Check("after ResetAll, the clocks start again", TimeOf(NSlider) < 0.1f && TimeOf(NLift) < 0.1f, $"Slider {F(TimeOf(NSlider))}, Lift {F(TimeOf(NLift))}");
            run.Check("History says reset", History().Any(l => l.EndsWith(" reset")));
        }
    }
}
