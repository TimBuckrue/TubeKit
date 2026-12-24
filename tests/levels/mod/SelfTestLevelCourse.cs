// The suite "levels-course", of the level feature "course" (found by its method AddFeatureSuites_Course), on the courses
// of package_course and package_course_fail (make_package_course.py, written by hand as an editor would write them):
//   1. Dynamic Shooting: the picker lists the pack "TubeKit Test Courses" with its cover, and the course "Test Course"
//      with its name, description, and picture. Its start builds the stage: the targets of every kind in the shell, the
//      ambient lattice of light probes (the stage is not black), the light of the start room unchanged
//   2. "Test Course Scoring": a start (a new stage, the light probes of the first made whole again), hits on paper in
//      zones A, C, and D by aimed shots, a steel shot down, the animated target the steel starts (the gate: it moves and
//      then scores), the end by the stop button, the card's numbers against the targets' own state, the run on the board
//      and on the score panel. A second, better run and a third, worse one: the board's order, the picker's best. A
//      fourth start ended by Return To Menu
//   3. the game's own save byte for byte the same over the mod course runs (PlayStats aside: the game's shot counter,
//      written for any shot anywhere, logged), then the game's own Rapid Fire still starts and scores. Its save entries
//      are taken out again afterwards
//   4. the Hub: nothing of the course left
//   5. "Test Course Breaks" fails half way through its build: the player stays at the picker, one error line
//   6. the shell's template named missing (as after a game update): one warning, no mod pack in the picker, and the
//      game's own course still starts
// On the desktop the self-test's head stands near the feet. The scoring course's area is wide, so the head is inside
// it. The suite measures whether it is, and checks the card's penalties for shots from outside by that measure, with
// the game's own rule. Every measure is logged. Pictures: levels-course_*.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-course
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Footlong;
using Footlong.Challenge;
using Footlong.Challenge.ChallengeSelection;
using Footlong.Save;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string CourseSceneId = "extref://footlong.base/Scene/ChallengesRangeLarge";
        const string CoursePack = "TubeKit Test Courses", CourseName = "Test Course", CourseScoring = "Test Course Scoring", CourseBreaks = "Test Course Breaks";
        const string CourseDescription = "Every element of a dynamic shooting course, for TubeKit's course test.";
        const BindingFlags CourseAny = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        internal ItemPackage CourseItems, CourseFailItems;
        internal LevelPackage CourseFile, CourseFailFile;

        void AddFeatureSuites_Course()
        {
            CourseItems = Mod.Items.LoadPackage("package_course");
            CourseFile = Mod.Levels.AddPackage(CourseItems);
            if (!Mod.SelfTest.Requested) return;
            CourseFailItems = Mod.Items.LoadPackage("package_course_fail");
            CourseFailFile = Mod.Levels.AddPackage(CourseFailItems);
            Mod.SelfTest.Suite("levels-course", Course, new SelfTestOptions { TimeLimitSeconds = 2700f });
        }

        // ------------------------------------------------------------------------------------------------ TubeKit's insides, by reflection

        static Type CourseType(string name) => typeof(TubeMod).Assembly.GetType("TubeKit.Backend." + name);

        static object CourseGet(object o, string member)
        {
            if (o == null) return null;
            var t = o as Type ?? o.GetType();
            var target = o is Type ? null : o;
            var f = t.GetField(member, CourseAny);
            if (f != null) return f.GetValue(target);
            var p = t.GetProperty(member, CourseAny);
            return p != null ? p.GetValue(target) : null;
        }

        static void CourseSet(Type t, string field, object value) => t.GetField(field, CourseAny).SetValue(null, value);

        static object CourseShellNow() => CourseGet(CourseType("CourseShell"), "Current");

        static int CourseInt(object o, string member) => o == null ? -1 : Convert.ToInt32(CourseGet(o, member));

        static Challenge_Manager CourseManager() => UnityEngine.Object.FindAnyObjectByType<Challenge_Manager>(FindObjectsInactive.Include);

        static ChallengeHoloPanel CourseHolo() => UnityEngine.Object.FindAnyObjectByType<ChallengeHoloPanel>(FindObjectsInactive.Include);

        static object CourseField(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, CourseAny | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static ChallengePackSO CoursePacksShown(ChallengeHoloPanel h) => CourseField(CourseField(h, "_challengePackPanel"), "_challengePacks") as ChallengePackSO;

        /// <summary>the term of one of the game's localized strings, through its field</summary>
        static string Term(object localized) => Convert.ToString(CourseGet(localized, "mTerm"));

        /// <summary>a live object of the scene by its exact name (names with a slash cannot go through GameObject.Find)</summary>
        static GameObject CourseNamed(string name)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.name == name && t.gameObject.scene.isLoaded) return t.gameObject;
            return null;
        }

        static ChallengeDefinition CourseDef(ChallengePackSO.ChallengePack pack, string name)
        {
            foreach (var d in pack.Challenges ?? new ChallengeDefinition[0])
                if (d != null && Term(d.id).EndsWith("/" + name.Replace(" ", ""), StringComparison.Ordinal)) return d;
            return null;
        }

        // ------------------------------------------------------------------------------------------------ the save

        /// <summary>every file of the game's profile folder and its SHA-256: the game's own save</summary>
        static Dictionary<string, string> GameSave(SelfTestRun run)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string file = SaveManager.CurrentProfile.GetFilePath("footlong.base", "Challenges");
                string folder = Path.GetDirectoryName(file);
                // the profile folder: SaveData\ProfileN, above footlong.base
                string profile = Path.GetFileName(folder).StartsWith("Profile", StringComparison.Ordinal) ? folder : Path.GetDirectoryName(folder);
                using (var sha = SHA256.Create())
                    foreach (var f in Directory.GetFiles(profile, "*", SearchOption.AllDirectories))
                        d[f.Substring(profile.Length)] = BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(f))).Replace("-", "").Substring(0, 16);
                run.Log($"the game's save {profile}: {d.Count} files");
            }
            catch (Exception e) { run.Log("reading the game's save failed: " + e.GetType().Name + ": " + e.Message); }
            return d;
        }

        static List<string> SaveChanges(Dictionary<string, string> before, Dictionary<string, string> after)
        {
            var l = new List<string>();
            foreach (var kv in after)
                if (!before.TryGetValue(kv.Key, out var old)) l.Add("new " + kv.Key);
                else if (old != kv.Value) l.Add("changed " + kv.Key);
            foreach (var k in before.Keys) if (!after.ContainsKey(k)) l.Add("gone " + k);
            return l;
        }

        // ------------------------------------------------------------------------------------------------ helpers

        static Vector3 CourseHeadPos() => Singleton<Player>.I != null ? Singleton<Player>.I.Head.position : Vector3.zero;

        static Vector3 CourseFeet() => Singleton<Player>.I != null ? Singleton<Player>.I.transform.position : Vector3.zero;

        static float DC(Vector3 at)
        {
            LightProbes.GetInterpolatedProbe(at, null, out var sh);
            return (sh[0, 0] + sh[1, 0] + sh[2, 0]) / 3f;
        }

        static string Texts(Component root) =>
            root == null ? "" : string.Join(" | ", root.GetComponentsInChildren<TMP_Text>(false).Select(t => t.text.Replace("\n", " ")).Where(t => t.Length > 0).ToArray());

        IEnumerator CourseLoad(SelfTestRun run, string why)
        {
            run.Stage("loading Dynamic Shooting: " + why, 480f);
            yield return run.LoadLevel(CourseSceneId, 420f);
            yield return run.WaitGame(2f);
            run.Check($"Dynamic Shooting loaded ({why})", CourseManager() != null && CourseHolo() != null, "");
        }

        /// <summary>the picker's path: the pack, the course, Start in the Predefined mode</summary>
        IEnumerator CoursePick(SelfTestRun run, ChallengeHoloPanel h, ChallengePackSO.ChallengePack pack, ChallengeDefinition def)
        {
            var sel = h.ChallengeSelectionPanel;
            h.GoHome();
            h.SelectPack(pack);
            yield return run.WaitGame(1.5f);
            sel.UpdateChallenge(def, 1);
            yield return run.WaitGame(1.5f);
        }

        /// <summary>Start, then wait for the stage and the game's setup. Returns through done the shell, or null</summary>
        IEnumerator CourseStart(SelfTestRun run, ChallengeHoloPanel h, string name, int setupsBefore, Action<object> done)
        {
            h.ChallengeSelectionPanel.StartChallenge();
            object shell = null;
            yield return Until(() =>
            {
                shell = CourseShellNow();
                return shell != null && Convert.ToString(CourseGet(CourseGet(shell, "Course"), "Name")) == name && CourseInt(shell, "Setups") > setupsBefore;
            }, 90f);
            yield return run.WaitGame(1.5f);
            done(shell);
        }

        static GameObject CourseGun, CourseMag;

        IEnumerator CourseArm(SelfTestRun run)
        {
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            CourseGun = CourseMag = null;
            var head = CourseHeadPos();
            yield return run.Spawn("G17Gen3", head + Vector3.up * 0.5f, g => CourseGun = g, 60f);
            yield return run.Spawn(run.Arms.MagazineFor("G17Gen3"), head + Vector3.up * 0.7f, g => CourseMag = g, 60f);
            if (CourseGun == null || CourseMag == null) { run.Log("no gun"); yield break; }
            run.Arms.Fill(CourseMag, run.Arms.RoundFor("G17Gen3"), -1);
            run.Arms.Carry(CourseGun, head + Vector3.up * 0.5f, Quaternion.identity);
            yield return run.Arms.Insert(CourseGun, CourseMag);
            yield return run.Arms.Chamber(CourseGun);
        }

        /// <summary>one shot from near the head at a point, the muzzle turned onto it</summary>
        IEnumerator CourseShoot(SelfTestRun run, Vector3 aim, string tag, Vector3? from = null)
        {
            if (CourseGun == null) yield break;
            var head = from ?? CourseHeadPos();
            var dir = (aim - head).normalized;
            var spot = head + dir * 0.5f;
            run.Arms.Carry(CourseGun, spot, Quaternion.LookRotation(dir, Vector3.up));
            yield return run.WaitGame(0.25f);
            var barrel = CourseGun.GetComponentInChildren<Footlong.FirearmModules.Barrel>(true);
            var muzzle = barrel != null ? barrel.MuzzleTransform : null;
            if (muzzle != null)
            {
                var fix = Quaternion.FromToRotation(muzzle.forward, (aim - muzzle.position).normalized);
                run.Arms.Carry(CourseGun, spot, fix * CourseGun.transform.rotation);
                yield return run.WaitGame(0.25f);
            }
            Physics.SyncTransforms();
            ShotReport r = null;
            yield return run.Arms.Fire(CourseGun, 1, x => r = x);
            run.Log($"{tag}: {r?.ToString() ?? "no report"}");
            yield return run.WaitGame(0.4f);
        }

        static List<ComplexTarget> CoursePaper(object shell) =>
            ((GameObject)CourseGet(shell, "Root")).GetComponentsInChildren<ComplexTarget>(true).ToList();

        /// <summary>the course's targets of the spawn of this index, by the name TubeKit gives them</summary>
        static GameObject CourseTarget(object shell, int index)
        {
            var root = (GameObject)CourseGet(shell, "Root");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("TubeKit course target " + index + " ", StringComparison.Ordinal)) return t.gameObject;
            return null;
        }

        /// <summary>the game's rule, from the targets' own state: points and penalties of the shell's targets now</summary>
        static void CourseExpected(object shell, int outside, out int points, out int penalties, out int a, out int c, out int d)
        {
            points = penalties = a = c = d = 0;
            var root = (GameObject)CourseGet(shell, "Root");
            foreach (var t in root.GetComponentsInChildren<ComplexTarget>(false))
            {
                foreach (var h in t.hits)
                {
                    if (h == "A") { points += 5; a++; }
                    else if (h == "C") { points += 4; c++; }
                    else if (h == "D") { points += 2; d++; }
                }
                penalties += t.isNoShoot ? t.totalNoShoot * 10 : (2 - t.hits.Count) * 10;
            }
            foreach (var p in root.GetComponentsInChildren<PopTarget>(false)) { if (p.scored) points += 5; else penalties += 10; }
            foreach (var b in root.GetComponentsInChildren<BreakableProp>(false)) { if (b.Broken) points += 5; else penalties += 10; }
            penalties += outside * 10;
        }

        static bool CourseHeadInArea(object shell)
        {
            var head = CourseHeadPos();
            foreach (var go in (IEnumerable<GameObject>)CourseGet(shell, "Areas"))
            {
                var b = go != null ? go.GetComponent<ChallengeBounds>() : null;
                if (b != null && b.IsInside(head)) return true;
            }
            return false;
        }

        /// <summary>the board's runs of the shell's course, layout, and mode: the best first, or the last first</summary>
        static List<object> CourseBoardRuns(object shell, int mode, bool best)
        {
            var c = CourseGet(shell, "Course");
            var board = CourseType("CourseBoard");
            var m = board.GetMethod(best ? "Best" : "Last", CourseAny, null, new[] { typeof(string), typeof(string), typeof(int), typeof(int) }, null);
            var list = (IEnumerable)m.Invoke(null, new object[] { CourseGet(c, "Key"), CourseGet(c, "Layout"), mode, 10 });
            return list.Cast<object>().ToList();
        }

        static string RunText(object r) => r == null ? "none" :
            $"#{CourseInt(r, "Number")} score {CourseInt(r, "Score")} points {CourseInt(r, "Points")} penalties {CourseInt(r, "Penalties")} time {Convert.ToSingle(CourseGet(r, "Time")):0.00} A {CourseInt(r, "A")} C {CourseInt(r, "C")} D {CourseInt(r, "D")} outside {CourseInt(r, "Outside")} shots {CourseInt(r, "Shots")}";

        // ------------------------------------------------------------------------------------------------ the suite

        IEnumerator Course(SelfTestRun run)
        {
            var log = new List<string>();
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            var tk = CourseType("CourseGame");
            try
            {
                run.Stage("the Hub", 660f);
                yield return run.WaitForHub();
                run.Check("the course package was read", CourseFile != null && CourseFile.Status.IsAvailable, CourseFile != null ? CourseFile.Status.ToString() : "null");
                run.Check("its two courses were read", CourseFile != null && CourseFile.Levels.Count == 2, CourseFile != null ? CourseFile.Levels.Count + " levels" : "");
                run.Check("a course is not in the Hub's sandbox panel", CourseNamed("TubeKit level: " + (CourseFile?.Level("TestCourse")?.ContentId ?? "?")) == null, "");

                yield return CourseLoad(run, "the first visit");
                yield return run.Guard("the picker and the catalog course", Catalog(run));
                yield return run.Guard("the runs", Runs(run, log));
                run.Stage("back to the Hub", 300f);
                yield return run.ReturnToHub();
                yield return run.WaitGame(3f);
                int left = 0;
                foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t != null && t.name.StartsWith("TubeKit course", StringComparison.Ordinal)) left++;
                run.Check("in the Hub nothing of the course is left", left == 0 && CourseShellNow() == null, left + " objects, shell " + (CourseShellNow() != null ? "alive" : "gone"));
                foreach (var l in CourseFile.Levels) run.Check($"{l.Definition.Name} is not current in the Hub", !l.IsCurrent, "");

                yield return CourseLoad(run, "the course that breaks");
                yield return run.Guard("a course that fails half way", Breaks(run, log));

                CourseSet(tk, "TestMissing", "shell");
                lock (log) log.Clear();
                yield return CourseLoad(run, "the shell's template missing");
                yield return run.Guard("the template missing", Missing(run, log));
            }
            finally
            {
                try { CourseSet(tk, "TestMissing", null); } catch (Exception) { }
                if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
                if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
                BepInEx.Logging.Logger.Listeners.Remove(listener);
            }
        }

        // 1. the picker, and the course with every element
        IEnumerator Catalog(SelfTestRun run)
        {
            var h = CourseHolo();
            var packs = CoursePacksShown(h);
            run.Check("the picker shows a pack asset", packs != null, "");
            if (packs == null) yield break;
            run.Log("packs shown: " + string.Join(", ", packs.ChallengePacks.Select(p => Term(p.ID) + " (" + (p.Challenges?.Length ?? 0) + ")").ToArray()));
            var mine = packs.ChallengePacks.Where(p => Term(p.ID).StartsWith("TubeKit/pack/", StringComparison.Ordinal) && Term(p.ID).EndsWith("/" + CoursePack, StringComparison.Ordinal)).ToList();
            run.Check("the picker lists the test courses' pack once", mine.Count == 1, mine.Count + " packs of that name");
            if (mine.Count != 1) yield break;
            var pack = mine[0];
            run.Check("the mod pack is named after the maker's pack", Term(pack.ID).EndsWith("/" + CoursePack, StringComparison.Ordinal), Term(pack.ID));
            run.Check("the mod pack holds the three test courses", pack.Challenges.Length == 3, pack.Challenges.Length + " courses");
            run.Check("the pack's cover is the maker's", pack.Cover != null && pack.Cover.name.Contains("pack picture"), pack.Cover != null ? pack.Cover.name : "none");
            int gamePacks = packs.ChallengePacks.Count(p => !Term(p.ID).StartsWith("TubeKit/pack/", StringComparison.Ordinal));
            var gameAsset = CourseField(h, "_challengePacks") as ChallengePackSO;
            run.Check("the game's own pack asset is unchanged", gameAsset != null && gameAsset != packs && gameAsset.ChallengePacks.Length == gamePacks, $"{gameAsset?.ChallengePacks.Length} packs in the game's asset, {gamePacks} shown");
            var buttons = CourseField(h, "_challengePackPanel") is Component pp ? pp.GetComponentsInChildren<ChallengePackButton>(true) : new ChallengePackButton[0];
            var named = buttons.Select(b => (CourseField(b, "_nameText") as TMP_Text)?.text).ToList();
            run.Check("a pack button shows the pack's name", named.Contains(CoursePack), string.Join(", ", named.ToArray()));
            var def = CourseDef(pack, "TestCourse");
            run.Check("the course has its definition", def != null, "");
            if (def == null) yield break;
            yield return CoursePick(run, h, pack, def);
            var sel = h.ChallengeSelectionPanel;
            run.Check("the selection panel shows the pack's name", (CourseField(sel, "_challengePackName") as TMP_Text)?.text == CoursePack, (CourseField(sel, "_challengePackName") as TMP_Text)?.text);
            var panel = sel.ChallengePanel;
            string shownName = (CourseField(panel, "_challengeName") as TMP_Text)?.text, shownDesc = (CourseField(panel, "_challengeDescription") as TMP_Text)?.text;
            run.Check("the course panel shows the course's name", shownName == CourseName, shownName);
            run.Check("the course panel shows the course's description", shownDesc == CourseDescription, shownDesc);
            var cb = sel.GetComponentsInChildren<ChallengeSelectionButton>(true).FirstOrDefault(b => b.Challenge == def);
            run.Check("the course's button shows its name", cb != null && (CourseField(cb, "_title") as TMP_Text)?.text == CourseName, cb != null ? (CourseField(cb, "_title") as TMP_Text)?.text : "no button");
            run.Check("the course's button shows its picture", def.image != null && def.image.name.Contains("picture TestCourse"), def.image != null ? def.image.name : "none");
            run.Check("its medals are the maker's", def.bronzeScore == 2000 && def.silverScore == 4000 && def.goldScore == 6000, $"{def.bronzeScore} {def.silverScore} {def.goldScore}");
            yield return run.Picture("picker", CourseHeadPos(), h.transform.position, 60f);

            // the start room's light before the stage
            var picker = h.transform.position;
            float roomBefore = DC(picker);
            int probesBefore = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
            run.Log($"before the stage: the light at the picker {roomBefore:F4}, {probesBefore} light probes in the scene");

            run.Stage("the catalog course's stage", 200f);
            object shell = null;
            yield return CourseStart(run, h, CourseName, 0, s => shell = s);
            run.Check("Start built the course's stage, and the game set it up", shell != null, "");
            if (shell == null) yield break;
            var spawn = (Transform)CourseGet(shell, "Spawn");
            run.Check("the player stands at the course's start", Vector3.Distance(CourseFeet(), spawn.position) < 0.6f, $"feet {CourseFeet()}, start {spawn.position}");
            run.Check("the stage stands above the hall", spawn.position.y > 140f, spawn.position.ToString());
            int placed = CourseInt(shell, "Placed");
            run.Check("every course target was placed (14 of 14)", placed == 14, placed + " placed");
            var names = new List<string>();
            foreach (Transform t in ((GameObject)CourseGet(shell, "Root")).GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith("TubeKit course target ", StringComparison.Ordinal)) names.Add(t.name.Substring("TubeKit course target ".Length));
            run.Log("placed: " + string.Join(", ", names.ToArray()));
            run.Check("the game's setup found the paper (10 with the animated ones and the tuxedo's)", CoursePaper(shell).Count >= 7, CoursePaper(shell).Count + " paper targets");
            int stops = ((IList)CourseGet(shell, "Stops")).Count, areas = ((IList)CourseGet(shell, "Areas")).Count;
            run.Check("two stop buttons and one area", stops == 2 && areas == 1, $"{stops} stops, {areas} areas");
            // the gate of the light: the lattice, and the stage not black
            int lattice = CourseInt(shell, "LatticeProbes");
            float stageLight = DC(spawn.position + Vector3.up * 1.5f);
            run.Check("the ambient lattice stands over the stage", lattice >= 100, lattice + " probes");
            run.Check("the light probes on the stage are not black", stageLight > 0.05f, $"{stageLight:F4}");
            float roomAfter = DC(picker);
            run.Check("the start room's light did not change", Mathf.Abs(roomAfter - roomBefore) < 0.002f, $"{roomBefore:F4} then {roomAfter:F4}");
            yield return run.Picture("catalog_start", spawn.position + Vector3.up * 1.6f, spawn.position + Vector3.up * 1.2f + spawn.forward * 10f, 70f);
            run.Log($"the picture's brightness {run.LastPictureBrightness:F3}");
            run.Check("the stage's picture is not black", run.LastPictureBrightness > 0.12f, $"{run.LastPictureBrightness:F3}");
            yield return run.Picture("catalog_above", spawn.position + new Vector3(0f, 12f, -8f), spawn.position + spawn.forward * 10f, 60f);
            // the staged item stands on its table
            int staged = 0;
            foreach (var r in UnityEngine.Object.FindObjectsByType<Footlong.Serialization.SerializableObjectRoot>(FindObjectsSortMode.None))
            {
                string id = null;
                try { id = r.ItemDef.RefId; } catch (Exception) { }
                if (id == "extref://footlong.base/Item/Target_PopSteelPlate20cm" && r.transform.position.y > 140f) staged++;
            }
            run.Check("the staged item stands on the stage once", staged == 1, staged + " found");
            // the end by the second stop button: its wiring calls the course's end
            var panelGo = (GameObject)CourseGet(shell, "StartPanel");
            panelGo.GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(1f);
            var signals = (IList<string>)CourseGet(shell, "Signals");
            run.Check("the run started, and the course sent \"run started\"", CourseInt(shell, "RunsStarted") == 1 && signals.Contains("run started"), string.Join(", ", signals.ToArray()));
            var stop2 = ((IList)CourseGet(shell, "Stops"))[1] as GameObject;
            stop2.GetComponent<PhysicsButton>().OnPress.Invoke();
            yield return run.WaitGame(1.5f);
            run.Check("the second stop button ended the run", CourseInt(shell, "RunsEnded") == 1, "");
            var m = CourseManager();
            if (m.scoreCard != null) m.scoreCard.DismissCard();
            yield return run.WaitGame(3f);
            run.Check("after the card the player is back at the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
        }

        // 2. the scored runs
        IEnumerator Runs(SelfTestRun run, List<string> log)
        {
            var h = CourseHolo();
            var m = CourseManager();
            var pack = CoursePacksShown(h).ChallengePacks.First(p => Term(p.ID).EndsWith("/" + CoursePack, StringComparison.Ordinal));
            var def = CourseDef(pack, "TestCourseScoring");
            run.Check("the scoring course is listed", def != null, "");
            if (def == null) yield break;
            var saveBefore = GameSave(run);
            int probesBefore = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
            var runs = new List<object>();
            object shell = null;
            for (int pass = 1; pass <= 4; pass++)
            {
                run.Stage("run " + pass, 300f);
                yield return CoursePick(run, h, pack, def);
                int setups = shell != null ? CourseInt(shell, "Setups") : 0;
                var before = shell;
                yield return CourseStart(run, h, CourseScoring, setups, s => shell = s);
                run.Check($"run {pass}: the stage stands and the game set it up", shell != null, "");
                if (shell == null) yield break;
                if (pass == 1)
                {
                    // the first stage went: its light probes and its lattice with it, the scene's made whole again
                    yield return run.WaitGame(2f);
                    int now = LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0;
                    run.Log($"light probes in the scene: {probesBefore} with the catalog's stage, {now} with the scoring one's");
                    run.Check("one stage at a time: the catalog course's stage is gone", CourseNamed("TubeKit course " + Guid + "/TestCourse") == null, "");
                }
                else run.Check($"run {pass}: the same stage, not built again", before == shell, "");
                var spawn = (Transform)CourseGet(shell, "Spawn");
                var panelGo = (GameObject)CourseGet(shell, "StartPanel");
                panelGo.GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
                yield return run.WaitGame(1f);
                if (pass == 4)
                {
                    // Return To Menu, the pause menu's button
                    m.AbandonChallenge(m.currentID);
                    yield return run.WaitGame(2.5f);
                    run.Check("Return To Menu brings the player back to the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
                    break;
                }
                bool inside = CourseHeadInArea(shell);
                run.Log($"run {pass}: head {CourseHeadPos()}, feet {CourseFeet()}, in an area {inside}");
                yield return CourseArm(run);
                var p0 = CourseTarget(shell, 0).GetComponent<ComplexTarget>();
                var p1 = CourseTarget(shell, 1).GetComponent<ComplexTarget>();
                var steel = CourseTarget(shell, 2);
                var anim = CourseTarget(shell, 3);
                var animPaper = anim.GetComponentInChildren<ComplexTarget>(true);
                Vector3 A(ComplexTarget t) => t.transform.TransformPoint(new Vector3(0f, 0.09f, 0f));
                Vector3 C(ComplexTarget t) => t.transform.TransformPoint(new Vector3(0.11f, 0.06f, 0f));
                Vector3 D(ComplexTarget t) => t.transform.TransformPoint(new Vector3(0.19f, 0f, 0f));
                if (pass == 3)
                {
                    // the worse run: one shot in D, every other target missed
                    yield return CourseShoot(run, D(p0), "run 3 paper 0 D");
                }
                else
                {
                    yield return CourseShoot(run, A(p0), $"run {pass} paper 0 A");
                    yield return CourseShoot(run, A(p0), $"run {pass} paper 0 A");
                    if (pass == 1)
                    {
                        yield return CourseShoot(run, C(p1), "run 1 paper 1 C");
                        yield return CourseShoot(run, D(p1), "run 1 paper 1 D");
                    }
                    else
                    {
                        yield return CourseShoot(run, A(p1), "run 2 paper 1 A");
                        yield return CourseShoot(run, A(p1), "run 2 paper 1 A");
                    }
                    // the steel, from 3 m before it, and the animated target it starts
                    var animBefore = animPaper.transform.position;
                    var pop = steel.GetComponentInChildren<PopTarget>(true);
                    // the face the shooter sees, from 3 m before it, until it falls (at most 4 shots): each hit and where it landed is logged
                    var sr = pop.GetComponentInChildren<Renderer>().bounds;
                    var sb = sr.center;
                    int steelShots = 0;
                    run.Log($"run {pass}: the steel's plate {pop.name} at {pop.transform.position}, its front {pop.transform.forward}, bounds {sr.center} size {sr.size}, rigidbody kinematic {pop.GetComponent<Rigidbody>()?.isKinematic} sleeping {pop.GetComponent<Rigidbody>()?.IsSleeping()}");
                    while (!pop.scored && steelShots < 4)
                    {
                        steelShots++;
                        var from = sb + (CourseHeadPos() - sb).normalized * 3f;
                        Physics.SyncTransforms();
                        string where = Physics.Raycast(from, (sb - from).normalized, out var sh, 4f, ~0, QueryTriggerInteraction.Ignore)
                            ? $"{sh.collider.name} at {pop.transform.InverseTransformPoint(sh.point)} in the plate's space" : "nothing";
                        yield return CourseShoot(run, sb, $"run {pass} steel shot {steelShots}, the line meets {where}", from);
                        yield return run.WaitGame(1.5f);
                        run.Log($"run {pass}: after shot {steelShots} the steel has hits {pop.hits}, scored {pop.scored}, euler {pop.transform.eulerAngles}");
                    }
                    yield return run.WaitGame(2.5f);
                    var animAfter = animPaper.transform.position;
                    var animated = ((IList)CourseGet(shell, "Animated"))[0];
                    run.Log($"run {pass}: steel scored {pop.scored}, hits {pop.hits}; the animated target {animBefore} then {animAfter}, started {CourseInt(animated, "Started")}; signals {string.Join(", ", ((IList<string>)CourseGet(shell, "Signals")).ToArray())}");
                    if (pass == 1)
                    {
                        run.Check("the steel fell", pop.scored, $"hits {pop.hits}");
                        run.Check("the steel sent its signal", ((IList<string>)CourseGet(shell, "Signals")).Contains("steel down"), "");
                        run.Check("the gate: the steel started the animated target once", CourseInt(animated, "Started") == 1, CourseInt(animated, "Started") + " starts");
                        run.Check("the gate: the animated target moved", Vector3.Distance(animBefore, animAfter) > 0.05f, $"{Vector3.Distance(animBefore, animAfter):F3} m");
                        yield return run.Picture("animated_after", CourseHeadPos() + Vector3.up * 0.2f, animAfter, 50f);
                    }
                    yield return CourseShoot(run, A(animPaper), $"run {pass} animated A");
                    yield return CourseShoot(run, A(animPaper), $"run {pass} animated A");
                    if (pass == 1)
                    {
                        run.Check("paper 0 holds A and A", p0.hits.Count == 2 && p0.hits.All(x => x == "A"), string.Join(",", p0.hits.ToArray()));
                        run.Check("paper 1 holds C and D", p1.hits.Contains("C") && p1.hits.Contains("D"), string.Join(",", p1.hits.ToArray()));
                        run.Check("the gate: the animated target scores where it moved to", animPaper.hits.Count == 2, string.Join(",", animPaper.hits.ToArray()));
                        yield return run.Picture("paper_hits", CourseHeadPos() + Vector3.up * 0.2f, (p0.transform.position + p1.transform.position) * 0.5f, 40f);
                    }
                }
                int outsideShots = Convert.ToInt32(CourseField(CourseGet(shell, "Challenge"), "shotsOOB"));
                CourseExpected(shell, outsideShots, out int points, out int penalties, out int ea, out int ec, out int ed);
                run.Check($"run {pass}: shots from outside every area follow where the head is", inside ? outsideShots == 0 : outsideShots > 0, $"head in an area {inside}, {outsideShots} shots from outside");
                int ended = CourseInt(shell, "RunsEnded");
                // the end by the first stop button
                (((IList)CourseGet(shell, "Stops"))[0] as GameObject).GetComponent<PhysicsButton>().OnPress.Invoke();
                yield return run.WaitGame(1.5f);
                run.Check($"run {pass}: the stop button ended the run", CourseInt(shell, "RunsEnded") == ended + 1, "");
                var last = CourseGet(shell, "LastRun");
                runs.Add(last);
                run.Log($"run {pass}: {RunText(last)}; expected points {points}, penalties {penalties}, A {ea} C {ec} D {ed}");
                run.Check($"run {pass}: the run's points and penalties are the game's rule over the targets", last != null && CourseInt(last, "Points") == points && CourseInt(last, "Penalties") == penalties, RunText(last));
                run.Check($"run {pass}: A, C, and D as shot", last != null && CourseInt(last, "A") == ea && CourseInt(last, "C") == ec && CourseInt(last, "D") == ed, "");
                float time = last != null ? Convert.ToSingle(CourseGet(last, "Time")) : 0f;
                int score = time > 0f ? System.Math.Max(0, (int)((points - penalties) / time * 1000f)) : 0;
                run.Check($"run {pass}: the score is the hit factor times 1000", last != null && System.Math.Abs(CourseInt(last, "Score") - score) <= 1, $"{CourseInt(last, "Score")} against {score}");
                var card = m.scoreCard;
                string total = card != null && card.totalScoreText != null ? card.totalScoreText.text : null;
                run.Log($"run {pass}: the card: {Texts(card)}");
                run.Check($"run {pass}: the card shows the run's score", card != null && card.gameObject.activeInHierarchy && total == CourseInt(last, "Score").ToString(), total);
                run.Check($"run {pass}: the card shows the A hits", card != null && card.apointsText != null && card.apointsText.text.StartsWith(ea + " = " + ea * 5 + " pts", StringComparison.Ordinal), card?.apointsText?.text);
                if (pass == 1) yield return run.Picture("card", CourseHeadPos() - Singleton<Player>.I.Head.forward * 0.3f, card.transform.position, 60f);
                card.DismissCard();
                yield return run.WaitGame(3f);
                run.Check($"run {pass}: back at the start room after the card", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
            }
            // the board
            run.Stage("the board", 120f);
            var best = CourseBoardRuns(shell, 1, true);
            var lastRuns = CourseBoardRuns(shell, 1, false);
            run.Log("best: " + string.Join("; ", best.Select(RunText).ToArray()));
            run.Log("last: " + string.Join("; ", lastRuns.Select(RunText).ToArray()));
            run.Check("the board holds the three runs", best.Count == 3 && lastRuns.Count == 3, best.Count + " runs");
            if (runs.Count == 3 && best.Count == 3)
            {
                int s1 = CourseInt(runs[0], "Score"), s2 = CourseInt(runs[1], "Score"), s3 = CourseInt(runs[2], "Score");
                run.Check("the second run scored better than the first, the third worse", s2 > s1 && s3 < s1, $"{s1}, {s2}, {s3}");
                run.Check("the board's best come in order of score", CourseInt(best[0], "Score") >= CourseInt(best[1], "Score") && CourseInt(best[1], "Score") >= CourseInt(best[2], "Score"), "");
                run.Check("the board's last come newest first", CourseInt(lastRuns[0], "Number") > CourseInt(lastRuns[1], "Number") && CourseInt(lastRuns[1], "Number") > CourseInt(lastRuns[2], "Number"), "");
                int button = m.GetChallengeScore(def, 1);
                run.Check("the picker's best score is the board's best", button == CourseInt(best[0], "Score"), $"{button}");
                run.Check("the Open mode has no runs", m.GetChallengeScore(def, 0) == 0, "");
            }
            var sel = h.ChallengeSelectionPanel;
            sel.ChallengePanel.ScorePanel.SetChallenge(def, 1);
            yield return run.WaitGame(1.5f);
            var sp = sel.ChallengePanel.ScorePanel;
            var bestRows = CourseField(sp, "_globalLeaderboardEntries") as ChallengeLeaderboardEntry[] ?? new ChallengeLeaderboardEntry[0];
            var latestRows = CourseField(sp, "_friendsLeaderboardEntries") as ChallengeLeaderboardEntry[] ?? new ChallengeLeaderboardEntry[0];
            var rows = bestRows.Where(r => r != null && r.gameObject.activeSelf).ToArray();
            var latest = latestRows.Where(r => r != null && r.gameObject.activeSelf).ToArray();
            string hBest = sp.transform.Find("Global/Text (TMP)")?.GetComponent<TMP_Text>()?.text, hLatest = sp.transform.Find("Friends/Text (TMP)")?.GetComponent<TMP_Text>()?.text;
            run.Check("a mod course's board is headed Best and Latest", hBest == "Best" && hLatest == "Latest", $"{hBest} / {hLatest}");
            run.Log("latest rows: " + string.Join(" / ", latest.Select(r => Texts(r)).ToArray()));
            run.Check("the latest rows come newest first", latest.Length >= 3 && lastRuns.Count >= 3 && Texts(latest[0]).Contains(CourseInt(lastRuns[0], "Score").ToString()), latest.Length > 0 ? Texts(latest[0]) : "");
            run.Log("best rows: " + string.Join(" / ", rows.Select(r => Texts(r)).ToArray()));
            run.Check("the score panel shows the board's runs", rows.Length >= 3, rows.Length + " rows");
            run.Check("its first row is the best run", rows.Length > 0 && best.Count > 0 && Texts(rows[0]).Contains(CourseInt(best[0], "Score").ToString()), rows.Length > 0 ? Texts(rows[0]) : "");
            yield return run.Picture("board", CourseHeadPos(), h.transform.position, 60f);
            string file = (string)CourseType("CourseBoard").GetMethod("PathNow", CourseAny).Invoke(null, null);
            run.Check("the board is TubeKit's own file", file != null && File.Exists(file) && file.Replace('/', '\\').Contains("\\TubeKit\\Saves\\SaveData\\Profile"), file);

            // the headings both ways: a mod course, the game's course, a mod course, the game's course
            run.Stage("the headings both ways", 120f);
            ChallengeDefinition gameDef = null;
            ChallengePackSO.ChallengePack gamePack = default;
            foreach (var p in CoursePacksShown(h).ChallengePacks)
                foreach (var d in p.Challenges ?? new ChallengeDefinition[0])
                    if (d != null && Term(d.id).EndsWith("IPSCBeginner", StringComparison.Ordinal)) { gameDef = d; gamePack = p; }
            for (int k = 0; k < 2 && gameDef != null; k++)
            {
                yield return CoursePick(run, h, pack, def);
                string a1 = sp.transform.Find("Global/Text (TMP)")?.GetComponent<TMP_Text>()?.text, a2 = sp.transform.Find("Friends/Text (TMP)")?.GetComponent<TMP_Text>()?.text;
                run.Check($"headings, round {k + 1}: a mod course shows Best and Latest", a1 == "Best" && a2 == "Latest", $"{a1} / {a2}");
                yield return CoursePick(run, h, gamePack, gameDef);
                string b1 = sp.transform.Find("Global/Text (TMP)")?.GetComponent<TMP_Text>()?.text, b2 = sp.transform.Find("Friends/Text (TMP)")?.GetComponent<TMP_Text>()?.text;
                run.Check($"headings, round {k + 1}: the game's course shows the game's own headings", b1 == "Global" && b2 == "Friends", $"{b1} / {b2}");
            }

            // the three ways a run ends unfinished: each leaves the board as it was, the stage clean, and no error line
            yield return run.Guard("runs that do not finish", Unfinished(run, log, h, pack, def, shell));

            // 3. the game's save, then the game's own course
            run.Stage("the game's save and the game's course", 400f);
            var saveAfter = GameSave(run);
            var changes = SaveChanges(saveBefore, saveAfter);
            var notStats = changes.Where(c => !c.EndsWith("PlayStats.json.gz", StringComparison.OrdinalIgnoreCase)).ToList();
            run.Log("the game's save over the mod course runs: " + (changes.Count == 0 ? "no change" : string.Join(", ", changes.ToArray())));
            run.Check("the game's save is byte for byte the same over the mod course runs (PlayStats aside)", notStats.Count == 0, string.Join(", ", notStats.ToArray()));
            yield return GameCourse(run, true);
        }

        /// <summary>
        /// a fall off the stage in a run, Return To Menu in a run, and Restart Challenge in a run: none keeps a run on the
        /// board, the same stage serves the next start (or the next setup), and no error line is written
        /// </summary>
        IEnumerator Unfinished(SelfTestRun run, List<string> log, ChallengeHoloPanel h, ChallengePackSO.ChallengePack pack, ChallengeDefinition def, object shell)
        {
            var m = CourseManager();
            int boardRuns = CourseBoardRuns(shell, 1, false).Count;
            // the error lines of these three cases only, each with its source
            var errors = new List<string>();
            var catcher = new CourseErrors(errors);
            foreach (var way in new[] { "a fall off the stage", "Return To Menu", "Restart Challenge" })
            {
                run.Stage(way + " in a run", 240f);
                // the pick goes outside the listener, as for the game's own course below: the cases are compared from the start on
                yield return CoursePick(run, h, pack, def);
                catcher.Tag = way;
                BepInEx.Logging.Logger.Listeners.Add(catcher);
                try
                {
                int setups = CourseInt(shell, "Setups");
                object now = null;
                yield return CourseStart(run, h, CourseScoring, setups, s => now = s);
                run.Check($"{way}: the same stage serves the start", now == shell, "");
                if (now != shell) yield break;
                ((GameObject)CourseGet(shell, "StartPanel")).GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
                yield return run.WaitGame(1f);
                var course = (PracticalShootingChallenge)CourseGet(shell, "Challenge");
                run.Check($"{way}: the run is on", course.running, "");
                int ended = CourseInt(shell, "RunsEnded");
                var spawn = (Transform)CourseGet(shell, "Spawn");
                if (way == "a fall off the stage")
                {
                    int falls = CourseInt(shell, "Falls");
                    Singleton<Player>.I.Teleport(spawn.position - Vector3.up * 12f, spawn.forward);
                    yield return run.WaitGame(1.5f);
                    run.Check("a fall: TubeKit saw it", CourseInt(shell, "Falls") == falls + 1, CourseInt(shell, "Falls") + " falls");
                    run.Check("a fall: the player is back at the start", Vector3.Distance(CourseFeet(), spawn.position) < 1f, CourseFeet().ToString());
                    run.Check("a fall: the run failed, the game's failed card shows", !course.running && m.scoreCard != null && m.scoreCard.failedCard != null && m.scoreCard.failedCard.activeSelf, $"running {course.running}");
                    m.scoreCard.DismissCard();
                    yield return run.WaitGame(3f);
                    run.Check("a fall: after the card the player is back at the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
                }
                else if (way == "Return To Menu")
                {
                    m.AbandonChallenge(m.currentID);
                    yield return run.WaitGame(2.5f);
                    run.Check("Return To Menu: the player is back at the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
                }
                else
                {
                    m.RestartCurrentChallenge();
                    yield return run.WaitGame(2f);
                    run.Check("Restart Challenge: the course is set up again, on the same stage", CourseInt(shell, "Setups") > setups + 1 && CourseShellNow() == shell, CourseInt(shell, "Setups") + " setups");
                    run.Check("Restart Challenge: the player stands at the course's start", Vector3.Distance(CourseFeet(), spawn.position) < 1f, CourseFeet().ToString());
                    run.Check("Restart Challenge: the run waits for the start panel", !course.running, $"running {course.running}");
                    m.AbandonChallenge(m.currentID);
                    yield return run.WaitGame(2.5f);
                }
                run.Check($"{way}: no run was kept", CourseInt(shell, "RunsEnded") == ended && CourseBoardRuns(shell, 1, false).Count == boardRuns, $"{CourseBoardRuns(shell, 1, false).Count} runs on the board, {boardRuns} before");
                }
                finally { BepInEx.Logging.Logger.Listeners.Remove(catcher); }
            }
            List<string> all;
            lock (errors) all = new List<string>(errors);
            foreach (var l in all) run.Log("error line, mod course: " + l);
            var ours = all.Where(l => l.Contains("TubeKit") || l.Contains(CourseScoring)).ToList();
            run.Check("the unfinished runs wrote no error line of TubeKit's", ours.Count == 0, ours.Count == 0 ? "none" : string.Join(" | ", ours.ToArray()));

            // the baseline: the same two ends with one of the game's own courses, nothing of a mod selected. The game's
            // lines of its own panels counted there are its own; a mod course may write no more of them
            var gameErrors = new List<string>();
            var gameCatcher = new CourseErrors(gameErrors);
            yield return GameUnfinished(run, h, gameCatcher);
            List<string> baseline;
            lock (gameErrors) baseline = new List<string>(gameErrors);
            foreach (var l in baseline) run.Log("error line, the game's own course: " + l);
            foreach (var panel in new[] { "SelectionInfo", "HighScores" })
            {
                string q = "'" + panel + "'";
                int modFail = all.Count(l => l.StartsWith("a fall off the stage|") && l.Contains(q)), modBack = all.Count(l => l.StartsWith("Return To Menu|") && l.Contains(q)),
                    modRestart = all.Count(l => l.StartsWith("Restart Challenge|") && l.Contains(q));
                int gameFail = baseline.Count(l => l.StartsWith("a failed run|") && l.Contains(q)), gameBack = baseline.Count(l => l.StartsWith("Return To Menu|") && l.Contains(q));
                run.Log($"the inactive panel {panel}: mod course fall {modFail}, Return To Menu {modBack}, Restart then Return To Menu {modRestart}; the game's Rapid Fire failed run {gameFail}, Return To Menu {gameBack}");
                run.Check($"the inactive panel {panel}: a failed run of a mod course writes no more of its error than a failed run of the game's own", modFail <= gameFail, $"{modFail} against {gameFail}");
                run.Check($"the inactive panel {panel}: Return To Menu in a mod course writes no more of its error than in the game's own", modBack <= gameBack && modRestart <= gameBack, $"{modBack} and {modRestart} (after a restart) against {gameBack}");
            }
            int other = all.Count(l => !l.Contains("'SelectionInfo'") && !l.Contains("'HighScores'"));
            run.Check("the unfinished runs wrote no other error line", other == 0, string.Join(" | ", all.Where(l => !l.Contains("'SelectionInfo'") && !l.Contains("'HighScores'")).ToArray()));
        }

        /// <summary>the game's Rapid Fire, a failed run (the game's own failure, as a death calls it) and Return To Menu in a run, under the listener</summary>
        IEnumerator GameUnfinished(SelfTestRun run, ChallengeHoloPanel h, CourseErrors catcher)
        {
            var m = CourseManager();
            ChallengeDefinition def = null;
            ChallengePackSO.ChallengePack pack = default;
            foreach (var p in CoursePacksShown(h).ChallengePacks)
                foreach (var d in p.Challenges ?? new ChallengeDefinition[0])
                    if (d != null && Term(d.id).EndsWith("IPSCBeginner", StringComparison.Ordinal)) { def = d; pack = p; }
            var course = UnityEngine.Object.FindObjectsByType<PracticalShootingChallenge>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.challengeDefinition == def);
            if (!run.Check("the baseline: the game's Rapid Fire is there", def != null && course != null, "")) yield break;
            foreach (var way in new[] { "a failed run", "Return To Menu" })
            {
                run.Stage("the game's own course: " + way, 240f);
                // the pick goes outside the listener, as for the mod course's cases
                yield return CoursePick(run, h, pack, def);
                catcher.Tag = way;
                BepInEx.Logging.Logger.Listeners.Add(catcher);
                try
                {
                    h.ChallengeSelectionPanel.StartChallenge();
                    yield return run.WaitGame(3f);
                    course.GetComponentInChildren<PracticalChallengeHandPanel>(true).OnSuccessfulDrop.Invoke();
                    yield return run.WaitGame(1f);
                    run.Check($"the game's own course: {way}: the run is on", course.running, "");
                    if (way == "a failed run")
                    {
                        m.challengeSceneRunner.FailChallenge();
                        yield return run.WaitGame(1.5f);
                        m.scoreCard.DismissCard();
                        yield return run.WaitGame(3f);
                    }
                    else
                    {
                        m.AbandonChallenge(m.currentID);
                        yield return run.WaitGame(2.5f);
                    }
                    run.Check($"the game's own course: {way}: the player is back at the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
                }
                finally { BepInEx.Logging.Logger.Listeners.Remove(catcher); }
            }
        }

        /// <summary>BepInEx's error lines into a list, each with its source</summary>
        sealed class CourseErrors : BepInEx.Logging.ILogListener
        {
            readonly List<string> into;
            /// <summary>the case the lines belong to, written before each line and a bar</summary>
            internal string Tag = "";
            internal CourseErrors(List<string> into) { this.into = into; }
            public void LogEvent(object sender, BepInEx.Logging.LogEventArgs e)
            {
                if ((e.Level & (BepInEx.Logging.LogLevel.Error | BepInEx.Logging.LogLevel.Fatal)) == 0) return;
                lock (into) into.Add(Tag + "|" + e.Source.SourceName + ": " + e.Data);
            }
            public void Dispose() { }
        }

        /// <summary>the game's own Rapid Fire: it starts, and with scored true, two shots score and the card shows. Its save entries go again</summary>
        IEnumerator GameCourse(SelfTestRun run, bool scored)
        {
            var h = CourseHolo();
            var m = CourseManager();
            ChallengeDefinition def = null;
            ChallengePackSO.ChallengePack pack = default;
            foreach (var p in CoursePacksShown(h).ChallengePacks)
                foreach (var d in p.Challenges ?? new ChallengeDefinition[0])
                    if (d != null && Term(d.id).EndsWith("IPSCBeginner", StringComparison.Ordinal)) { def = d; pack = p; }
            var course = UnityEngine.Object.FindObjectsByType<PracticalShootingChallenge>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(c => c.challengeDefinition == def);
            run.Check("the game's Rapid Fire is listed", def != null && course != null, "");
            if (def == null || course == null) yield break;
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<Footlong.Challenge.ChallengesSaveData>("footlong.base", "Challenges");
            var keys = new HashSet<string>(data.Scores.Keys);
            var medals = new HashSet<string>(data.Medals.Keys);
            yield return CoursePick(run, h, pack, def);
            var sp = h.ChallengeSelectionPanel.ChallengePanel.ScorePanel;
            string hg = sp.transform.Find("Global/Text (TMP)")?.GetComponent<TMP_Text>()?.text, hf = sp.transform.Find("Friends/Text (TMP)")?.GetComponent<TMP_Text>()?.text;
            run.Check("the game's own course keeps the game's headings", hg == "Global" && hf == "Friends", $"{hg} / {hf}");
            h.ChallengeSelectionPanel.StartChallenge();
            yield return run.WaitGame(3f);
            var panel = course.GetComponentInChildren<PracticalChallengeHandPanel>(true);
            run.Check("the game's course started: its targets are on", course.gosToEnable.All(g => g.activeInHierarchy || g == panel.gameObject), string.Join(", ", course.gosToEnable.Select(g => g.name + (g.activeInHierarchy ? " on" : " off")).ToArray()));
            if (!scored)
            {
                m.AbandonChallenge(m.currentID);
                yield return run.WaitGame(2.5f);
                yield break;
            }
            panel.OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(1f);
            yield return CourseArm(run);
            var head = CourseHeadPos();
            var paper = course.GetComponentsInChildren<ComplexTarget>(false).Where(t => !t.isNoShoot).OrderBy(t => Vector3.Distance(t.transform.position, head)).ToList();
            ComplexTarget hit = null;
            foreach (var t in paper)
            {
                var c = t.GetComponent<Renderer>().bounds.center;
                if (Physics.Raycast(head, (c - head).normalized, out var rh, Vector3.Distance(head, c) + 1f, ~0, QueryTriggerInteraction.Ignore) && rh.collider.GetComponentInParent<ComplexTarget>() == t) { hit = t; break; }
            }
            if (hit != null)
            {
                var aim = hit.transform.TransformPoint(new Vector3(0f, 0.09f, 0f));
                yield return CourseShoot(run, aim, "the game's course A");
                yield return CourseShoot(run, aim, "the game's course A");
            }
            run.Check("the game's course scores after a mod course ran", hit != null && hit.hits.Count == 2, hit != null ? string.Join(",", hit.hits.ToArray()) : "no paper in view");
            course.EndChallenge();
            yield return run.WaitGame(1.5f);
            run.Check("the game's card shows for its own course", m.scoreCard != null && m.scoreCard.gameObject.activeInHierarchy, "");
            m.scoreCard.DismissCard();
            yield return run.WaitGame(3f);
            // the game wrote its own save for its own course: its new score and medal go again
            bool removed = false;
            foreach (var k in data.Scores.Keys.ToList()) if (!keys.Contains(k)) { data.Scores.Remove(k); removed = true; }
            foreach (var k in data.Medals.Keys.ToList()) if (!medals.Contains(k)) { data.Medals.Remove(k); removed = true; }
            if (removed) data.SetDirtyAndSave();
            run.Log("the game's own course run's save entries taken out again: " + removed);
        }

        // 5. a course whose build fails half way
        IEnumerator Breaks(SelfTestRun run, List<string> log)
        {
            var h = CourseHolo();
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/" + CoursePack, StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "BreaksCourse") : null;
            run.Check("the course that breaks is listed", def != null, "");
            if (def == null) yield break;
            yield return CoursePick(run, h, pack, def);
            var at = CourseFeet();
            lock (log) log.Clear();
            h.ChallengeSelectionPanel.StartChallenge();
            yield return run.WaitGame(6f);
            List<string> lines;
            lock (log) lines = new List<string>(log);
            var errors = lines.Where(l => l.StartsWith("Error", StringComparison.Ordinal) && l.Contains(CourseBreaks)).ToList();
            foreach (var l in lines.Where(x => x.Contains(CourseBreaks))) run.Log("log: " + l);
            run.Check("one error line names the course and the step", errors.Count == 1 && errors[0].Contains("building the level failed at"), errors.Count + " error lines");
            run.Check("the player stays at the picker", Vector3.Distance(CourseFeet(), at) < 1f, $"{at} then {CourseFeet()}");
            run.Check("no stage is left", CourseShellNow() == null && CourseNamed(CourseBreaks) == null, "");
            yield return run.Picture("after_breaks", CourseHeadPos(), h.transform.position, 60f);
            run.Check("the view is not black after the failure", run.LastPictureBrightness > 0.05f, $"{run.LastPictureBrightness:F3}");
        }

        // 6. the shell's template missing
        IEnumerator Missing(SelfTestRun run, List<string> log)
        {
            var h = CourseHolo();
            var packs = CoursePacksShown(h);
            int mine = packs != null ? packs.ChallengePacks.Count(p => Term(p.ID).StartsWith("TubeKit/pack/", StringComparison.Ordinal)) : -1;
            run.Check("with the template missing the picker lists no mod pack", mine == 0, mine + " mod packs");
            List<string> lines;
            lock (log) lines = new List<string>(log);
            var off = lines.Where(l => l.Contains("Mod courses are off")).ToList();
            foreach (var l in off) run.Log("log: " + l);
            run.Check("one warning says mod courses are off, and why", off.Count == 1 && off[0].Contains("IPSCOnboarding1"), off.Count + " lines");
            yield return GameCourse(run, false);
        }
    }
}
