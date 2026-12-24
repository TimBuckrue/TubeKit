// The suite "levels-course-links", of the level feature "course" with the motion feature, on "Test Course Links" of
// package_course_links (make_package_course.py):
//   - a paper target rides a moving part: it moves with the lift and keeps its place on it, and two shots at it score
//   - the run's start sends "run started": the flag that listens for it rises
//   - a steel that falls sends "steel down": the door that listens for it opens
//   - the next start of a run puts the level back as it loaded (the motion feature's ResetAll): the door and the flag stand
//     where they stood
//   - each animated paper stands at its authored place before the run (within 1 cm) and moves along its authored axis
//     (within 2 cm), faces the shooter as its spawn does at rest, 0.15 s after the start, and at the end (within 2°), and
//     the game's object stands unturned inside TubeKit's wrapper, even when the game's own targets the copies are made
//     from are put off their rest, and every object of the game's courses a copy could be made from is turned and moved
//     in its course and the templates found again from them (TurnEveryCandidate), as the stage is
//     built (FreezeSources: the pose a slow or uneven frame gives), and the shell's animated parts stand at their rest
//     when the game's course it is copied from is put off its rest the same way (FreezeShell)
// Every measure is logged. Pictures: levels-course-links_*.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-course-links
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Challenge;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string LinksPack = "TubeKit Test Links";

        internal ItemPackage LinksItems;
        internal LevelPackage LinksFile;

        void AddFeatureSuites_CourseLinks()
        {
            if (!Mod.SelfTest.Requested) return;
            LinksItems = Mod.Items.LoadPackage("package_course_links");
            LinksFile = Mod.Levels.AddPackage(LinksItems);
            Mod.SelfTest.Suite("levels-course-links", CourseLinks, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        /// <summary>a node of the stage by its name: the course's level stands far above the hall</summary>
        static Transform LinksNode(string name)
        {
            foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t != null && t.name == name && t.position.y > 140f) return t;
            return null;
        }

        IEnumerator CourseLinks(SelfTestRun run)
        {
            run.Stage("the Hub", 660f);
            yield return run.WaitForHub();
            run.Check("the links package was read with its two courses", LinksFile != null && LinksFile.Status.IsAvailable && LinksFile.Levels.Count == 2,
                LinksFile == null ? "no package" : !LinksFile.Status.IsAvailable ? LinksFile.Status.ToString() : LinksFile.Levels.Count + " levels, " + LinksFile.Skipped.Count + " left out: " + string.Join("; ", LinksFile.Skipped.Select(kv => kv.Key + ": " + kv.Value).ToArray()));
            yield return CourseLoad(run, "the links");
            var h = CourseHolo();
            var m = CourseManager();
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/" + LinksPack, StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "LinksCourse") : null;
            run.Check("the links course is listed", def != null, "");
            if (def == null) yield break;

            run.Stage("the first run", 400f);
            yield return CoursePick(run, h, pack, def);
            object shell = null;
            yield return CourseStart(run, h, "Test Course Links", 0, s => shell = s);
            run.Check("the stage stands and the game set it up", shell != null, "");
            if (shell == null) yield break;
            var lift = LinksNode("Lift");
            var door = LinksNode("Door");
            var flag = LinksNode("Flag");
            var paperGo = CourseTarget(shell, 0);
            run.Check("the lift, the door, the flag, and the riding paper stand on the stage", lift != null && door != null && flag != null && paperGo != null, "");
            if (lift == null || door == null || flag == null || paperGo == null) yield break;
            var paper = paperGo.GetComponent<ComplexTarget>();
            Vector3 doorFrom = door.position, flagFrom = flag.position;
            run.Log($"door at {doorFrom}, flag at {flagFrom}, lift at {lift.position}, paper at {paper.transform.position}");

            // the paper rides the lift
            var off0 = paper.transform.position - lift.position;
            var p0 = paper.transform.position;
            yield return run.WaitGame(1f);
            var off1 = paper.transform.position - lift.position;
            var p1 = paper.transform.position;
            run.Log($"after 1 s: lift at {lift.position}, paper at {p1}, its offset {off0} then {off1}");
            run.Check("the riding paper moves with the lift", Vector3.Distance(p0, p1) > 0.2f, $"{Vector3.Distance(p0, p1):F3} m");
            run.Check("the riding paper keeps its place on the lift", Vector3.Distance(off0, off1) < 0.02f, $"{Vector3.Distance(off0, off1):F4} m");
            yield return run.Picture("riding", CourseHeadPos() + Vector3.up * 0.2f, paper.transform.position, 50f);

            // the run's start raises the flag
            ((GameObject)CourseGet(shell, "StartPanel")).GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(2f);
            run.Log($"after the start: flag at {flag.position}");
            run.Check("\"run started\" raised the flag", flag.position.y - flagFrom.y > 1.5f, $"{flag.position.y - flagFrom.y:F2} m");

            // the steel opens the door
            yield return CourseArm(run);
            var pop = CourseTarget(shell, 1).GetComponentInChildren<PopTarget>(true);
            var sb = pop.GetComponentInChildren<Renderer>().bounds.center;
            int shots = 0;
            while (!pop.scored && shots < 4)
            {
                shots++;
                yield return CourseShoot(run, sb, "links steel shot " + shots, sb + (CourseHeadPos() - sb).normalized * 3f);
                yield return run.WaitGame(1.5f);
            }
            run.Check("the steel fell", pop.scored, $"{shots} shots, hits {pop.hits}");
            yield return run.WaitGame(2f);
            run.Log($"after the steel: door at {door.position}");
            run.Check("\"steel down\" opened the door", door.position.y - doorFrom.y > 2f, $"{door.position.y - doorFrom.y:F2} m");
            yield return run.Picture("door_open", CourseHeadPos() + Vector3.up * 0.2f, door.position, 60f);

            // two shots at the riding paper: the gun turns onto it again in the frame before each shot, as it moves
            for (int k = 0; k < 2; k++)
                yield return CourseShootMoving(run, () => paper.transform.TransformPoint(new Vector3(0f, 0.09f, 0f)), "riding paper shot " + (k + 1));
            yield return run.WaitGame(0.5f);
            run.Check("the riding paper scores", paper.hits.Count == 2, $"zones [{string.Join(",", paper.hits.ToArray())}], total hits {paper.totalHits}, misses {paper.totalMisses}, the paper at {paper.transform.position}");
            (((System.Collections.IList)CourseGet(shell, "Stops"))[0] as GameObject).GetComponent<PhysicsButton>().OnPress.Invoke();
            yield return run.WaitGame(1.5f);
            run.Check("the stop button ended the run", CourseInt(shell, "RunsEnded") == 1, "");
            m.scoreCard.DismissCard();
            yield return run.WaitGame(3f);

            // the next start puts the level back
            run.Stage("the next start", 300f);
            yield return CoursePick(run, h, pack, def);
            int setups = CourseInt(shell, "Setups");
            yield return CourseStart(run, h, "Test Course Links", setups, s => shell = s);
            yield return run.WaitGame(0.5f);
            run.Log($"at the next start: door at {door.position}, flag at {flag.position}");
            run.Check("the next start closed the door again", Vector3.Distance(door.position, doorFrom) < 0.05f, door.position.ToString());
            run.Check("the next start lowered the flag again", Vector3.Distance(flag.position, flagFrom) < 0.05f, flag.position.ToString());
            m.AbandonChallenge(m.currentID);
            yield return run.WaitGame(2.5f);
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            yield return run.ReturnToHub();
            yield return run.WaitGame(2f);
            run.Check("in the Hub nothing of the course is left", CourseShellNow() == null, "");

            yield return CourseLoad(run, "the five motions");
            yield return run.Guard("the five motions", Motions(run));
        }

        /// <summary>a shot at a moving point: the gun is turned onto the point as it is in the frame the shot is fired, and the line is logged</summary>
        IEnumerator CourseShootMoving(SelfTestRun run, Func<Vector3> aim, string tag)
        {
            if (CourseGun == null) yield break;
            var head = CourseHeadPos();
            for (int pass = 0; pass < 3; pass++)
            {
                var at = aim();
                var dir = (at - head).normalized;
                var spot = head + dir * 0.5f;
                run.Arms.Carry(CourseGun, spot, Quaternion.LookRotation(dir, Vector3.up));
                var barrel = CourseGun.GetComponentInChildren<Footlong.FirearmModules.Barrel>(true);
                var muzzle = barrel != null ? barrel.MuzzleTransform : null;
                if (muzzle != null) run.Arms.Carry(CourseGun, spot, Quaternion.FromToRotation(muzzle.forward, (at - muzzle.position).normalized) * CourseGun.transform.rotation);
                yield return null;
            }
            var mz = CourseGun.GetComponentInChildren<Footlong.FirearmModules.Barrel>(true)?.MuzzleTransform;
            var target = aim();
            Physics.SyncTransforms();
            string line = mz != null && Physics.Raycast(mz.position, mz.forward, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.name + " at " + hit.point + ", " + Vector3.Distance(hit.point, target).ToString("F3") + " m from the aim" : "nothing";
            ShotReport r = null;
            yield return run.Arms.Fire(CourseGun, 1, x => r = x);
            run.Log($"{tag}: the muzzle's line meets {line}; {r?.ToString() ?? "no report"}");
            yield return run.WaitGame(0.3f);
        }

        static readonly string[] MotionWords = { "slideUp", "slideLeft", "slideRight", "swingLeft", "swingRight" };

        /// <summary>
        /// the game's animated targets the course copies are made from (the templates TubeKit found), each put in the pose
        /// of a slow or uneven frame on purpose: a running Animator set going on its motion and stopped 0.3 s in (speed 0),
        /// one not running given its motion's clip at a third of its length. Each returns how to put it back
        /// </summary>
        System.Collections.Generic.List<Action> FreezeSources(SelfTestRun run)
        {
            var list = new System.Collections.Generic.List<Action>();
            var scene = CourseGet(CourseType("CourseSystem"), "Scene");
            var elements = CourseGet(CourseGet(scene, "Templates"), "Elements") as System.Collections.IDictionary;
            if (elements == null) { run.Log("no templates to put off their rest"); return list; }
            foreach (var m in MotionWords)
            {
                var go = elements.Contains("animated/" + m) ? elements["animated/" + m] as GameObject : null;
                var paper = go != null ? go.GetComponentInChildren<ComplexTarget>(true) : null;
                if (paper == null) { run.Log($"{m}: no source target"); continue; }
                var an = go.GetComponent<Animator>();
                bool running = an != null && an.isActiveAndEnabled;
                // every part's pose, to put back after
                var parts = go.GetComponentsInChildren<Transform>(true);
                var poses = parts.Select(x => (x.localPosition, x.localRotation, x.localScale)).ToArray();
                string how;
                if (running)
                {
                    an.SetTrigger(char.ToUpperInvariant(m[0]) + m.Substring(1));
                    an.Update(0f);
                    an.Update(0.3f);
                    an.speed = 0f;
                    how = "its Animator stopped 0.3 s into the motion";
                }
                else
                {
                    // an Animator not running: its motion's clip written at a third of its length, as a frame of it would
                    var clips = an != null && an.runtimeAnimatorController != null ? an.runtimeAnimatorController.animationClips : new AnimationClip[0];
                    string own = m.ToLowerInvariant();
                    var clip = clips.FirstOrDefault(c => c != null && new string(c.name.Where(char.IsLetter).ToArray()).ToLowerInvariant().Contains(own)) ?? clips.FirstOrDefault(c => c != null);
                    if (clip != null) clip.SampleAnimation(go, clip.length / 3f);
                    how = clip != null ? $"its clip {clip.name} written at {clip.length / 3f:F2} s" : "no clip to write";
                }
                var tr = paper.transform;
                run.Log($"{m}: the game's own target put off its rest ({how}), its paper at {tr.localPosition.ToString("F3")} in it, {poses[System.Array.IndexOf(parts, tr)].localPosition.ToString("F3")} at rest");
                list.Add(() =>
                {
                    for (int k = 0; k < parts.Length; k++)
                        if (parts[k] != null) { parts[k].localPosition = poses[k].localPosition; parts[k].localRotation = poses[k].localRotation; parts[k].localScale = poses[k].localScale; }
                    if (running && an != null) { an.speed = 1f; an.Rebind(); an.Update(0f); }
                });
            }
            return list;
        }

        static string Yaw(Vector3 v) => Mathf.Abs(v.x) + Mathf.Abs(v.z) < 1e-5f ? "none" : (Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg).ToString("F1") + "°";

        /// <summary>
        /// the game's own five animated targets as its courses have them, measured and logged: the root's and the paper's
        /// turns, the paper's turn in the root at rest and at the end of its motion's clip, the way the clip moves the
        /// paper in the root's space and in the world, and the way the course's shooter stands from the target (its bay's
        /// spawn point). Headings are yaws about the vertical, 0° along +z. Each target is put back as it stood
        /// </summary>
        void MeasureSources(SelfTestRun run)
        {
            var scene = CourseGet(CourseType("CourseSystem"), "Scene");
            var elements = CourseGet(CourseGet(scene, "Templates"), "Elements") as System.Collections.IDictionary;
            if (elements == null) { run.Log("measure: no templates"); return; }
            foreach (var m in MotionWords)
            {
                var go = elements.Contains("animated/" + m) ? elements["animated/" + m] as GameObject : null;
                var paper = go != null ? go.GetComponentInChildren<ComplexTarget>(true) : null;
                var an = go != null ? go.GetComponent<Animator>() : null;
                if (paper == null || an == null) { run.Log($"measure {m}: no source target"); continue; }
                var root = go.transform;
                var course = go.GetComponentInParent<PracticalShootingChallenge>(true);
                var bay = course != null ? course.GetComponentInChildren<ChallengeBay>(true) : null;
                var spawn = bay != null ? (bay.PlayerSpawnPoint != null ? bay.PlayerSpawnPoint : bay.transform) : null;
                var parts = go.GetComponentsInChildren<Transform>(true);
                var poses = parts.Select(x => (x.localPosition, x.localRotation, x.localScale)).ToArray();
                bool was = an.enabled;
                an.enabled = false;
                var clips = an.runtimeAnimatorController != null ? an.runtimeAnimatorController.animationClips : new AnimationClip[0];
                string own = m.ToLowerInvariant();
                var clip = clips.FirstOrDefault(c => c != null && new string(c.name.Where(char.IsLetter).ToArray()).ToLowerInvariant().Contains(own));
                run.Log($"measure {m}: {go.name} in {(course != null ? course.name : "no course")}, clips {string.Join(", ", clips.Where(c => c != null).Select(c => c.name + " " + c.length.ToString("F2") + " s").ToArray())}, its own {(clip != null ? clip.name : "not found by name")}");
                Vector3 restLocal = root.InverseTransformPoint(paper.transform.position), restWorld = paper.transform.position;
                Quaternion restIn = Quaternion.Inverse(root.rotation) * paper.transform.rotation;
                Vector3 restFwd = paper.transform.forward;
                if (clip != null) clip.SampleAnimation(go, 0f);
                Vector3 startLocal = root.InverseTransformPoint(paper.transform.position);
                Quaternion startIn = Quaternion.Inverse(root.rotation) * paper.transform.rotation;
                Vector3 endLocal = startLocal, endWorldMove = Vector3.zero;
                Quaternion endIn = startIn;
                Vector3 endFwd = paper.transform.forward;
                if (clip != null)
                {
                    var w0 = paper.transform.position;
                    clip.SampleAnimation(go, clip.length);
                    endLocal = root.InverseTransformPoint(paper.transform.position);
                    endIn = Quaternion.Inverse(root.rotation) * paper.transform.rotation;
                    endWorldMove = paper.transform.position - w0;
                    endFwd = paper.transform.forward;
                }
                for (int k = 0; k < parts.Length; k++)
                    if (parts[k] != null) { parts[k].localPosition = poses[k].localPosition; parts[k].localRotation = poses[k].localRotation; parts[k].localScale = poses[k].localScale; }
                an.enabled = was;
                if (an.isActiveAndEnabled) { an.Rebind(); an.Update(0f); }
                var toShooter = spawn != null ? spawn.position - restWorld : Vector3.zero;
                toShooter.y = 0f;
                var shooterRight = Vector3.Cross(Vector3.up, -toShooter).normalized;
                var move = endLocal - startLocal;
                run.Log($"measure {m}: root yaw {Yaw(root.forward)} (euler {root.eulerAngles.ToString("F1")}), paper yaw {Yaw(restFwd)} (euler {paper.transform.eulerAngles.ToString("F1")}); "
                    + $"the paper in the root at rest {restLocal.ToString("F3")} turned {restIn.eulerAngles.ToString("F1")}, at the clip's start {startLocal.ToString("F3")} turned {startIn.eulerAngles.ToString("F1")}, at its end {endLocal.ToString("F3")} turned {endIn.eulerAngles.ToString("F1")}");
                run.Log($"measure {m}: the clip moves the paper {move.ToString("F3")} in the root ({move.magnitude:F3} m), {endWorldMove.ToString("F3")} in the world (yaw {Yaw(endWorldMove)}); "
                    + $"the shooter stands from the target at yaw {Yaw(toShooter)} ({(spawn != null ? spawn.name : "no spawn")} at {(spawn != null ? spawn.position.ToString("F2") : "-")}); "
                    + $"the paper's forward is {Vector3.SignedAngle(Vector3.ProjectOnPlane(restFwd, Vector3.up), toShooter, Vector3.up):F1}° from the shooter at rest, {Vector3.SignedAngle(Vector3.ProjectOnPlane(endFwd, Vector3.up), toShooter, Vector3.up):F1}° at the end; "
                    + $"the move along the shooter's right {Vector3.Dot(endWorldMove, shooterRight):F3}, toward the shooter {Vector3.Dot(endWorldMove, toShooter.normalized):F3}, up {endWorldMove.y:F3}");
            }
        }

        /// <summary>
        /// every object of the game's courses that a copy could be made from, turned and moved in its course as the game's
        /// own targets are seen to stand, so no lucky pick hides a leak: each animated target (all of them, whichever motion
        /// its course's steel starts), each paper and no-shoot target, each plinth, and each climb handle. Animated targets
        /// get (0, -22.5, 0) or (22.5, 30, 0) in turn and move 23 cm, the others (0, 22.5, 0). Then the templates are found
        /// again from them, as a load of the scene would, and the stage is built from those. Adds how to put all back
        /// </summary>
        System.Collections.Generic.Dictionary<string, Quaternion> TurnEveryCandidate(SelfTestRun run, System.Collections.Generic.List<Action> backs)
        {
            var scene = CourseGet(CourseType("CourseSystem"), "Scene");
            var before = CourseGet(scene, "Templates");
            var turnsBefore = new System.Collections.Generic.Dictionary<string, Quaternion>();
            if (CourseGet(before, "Turns") is System.Collections.IDictionary tb) foreach (System.Collections.DictionaryEntry e in tb) turnsBefore[(string)e.Key] = (Quaternion)e.Value;
            var courses = UnityEngine.Object.FindObjectsByType<PracticalShootingChallenge>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var turned = new System.Collections.Generic.HashSet<Transform>();
            int animated = 0, still = 0;
            void Turn(Transform tr, Vector3 euler, Vector3 move)
            {
                if (tr == null || !turned.Add(tr)) return;
                var lp = tr.localPosition;
                var lr = tr.localRotation;
                tr.localRotation = Quaternion.Euler(euler) * lr;
                tr.localPosition = lp + move;
                backs.Add(() => { if (tr != null) { tr.localPosition = lp; tr.localRotation = lr; } });
            }
            // how many each motion could be copied from: the animated targets a steel of a course starts with it
            var perMotion = new System.Collections.Generic.Dictionary<string, int>();
            var names = new System.Collections.Generic.HashSet<string>();
            if (CourseGet(CourseType("CourseGame"), "ElementNames") is System.Collections.IDictionary en) foreach (System.Collections.DictionaryEntry e in en) names.Add((string)e.Value);
            var triggers = CourseType("CourseGame").GetMethod("Triggers", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (var c in courses)
            {
                if (c == null) continue;
                foreach (var pop in c.GetComponentsInChildren<PopTarget>(true))
                    if (triggers?.Invoke(null, new object[] { pop.OnScoredEvent }) is System.Collections.IEnumerable calls)
                        foreach (var call in calls)
                        {
                            var kv = (System.Collections.Generic.KeyValuePair<Animator, string>)call;
                            if (kv.Key == null || kv.Key.GetComponentInChildren<ComplexTarget>(true) == null) continue;
                            string m = char.ToLowerInvariant(kv.Value[0]) + kv.Value.Substring(1);
                            perMotion[m] = (perMotion.TryGetValue(m, out var n) ? n : 0) + 1;
                        }
                foreach (var an in c.GetComponentsInChildren<Animator>(true))
                    if (an.GetComponentInChildren<ComplexTarget>(true) != null)
                    {
                        Turn(an.transform, animated % 2 == 0 ? new Vector3(0f, -22.5f, 0f) : new Vector3(22.5f, 30f, 0f), new Vector3(-0.115f, 0.046f, -0.199f));
                        animated++;
                    }
                // the other elements: every object named as one of them (CourseGame.ElementNames), outside an animated target
                foreach (var tr in c.GetComponentsInChildren<Transform>(true))
                {
                    int cut = tr.name.IndexOf(" (", StringComparison.Ordinal);
                    if (!names.Contains(cut > 0 ? tr.name.Substring(0, cut) : tr.name) || tr.GetComponentInParent<Animator>(true) != null) continue;
                    Turn(tr, new Vector3(0f, 22.5f, 0f), Vector3.zero);
                    still++;
                }
            }
            run.Log($"every candidate turned: {animated} animated targets (by motion a steel starts them with: {string.Join(", ", perMotion.OrderBy(kv => kv.Key).Select(kv => kv.Key + " " + kv.Value).ToArray())}), {still} paper, no-shoot, plinth, and climb objects by their names");
            // the templates found again from the turned objects, and put back after
            var find = CourseType("CourseGame").GetMethod("FindTemplates", BindingFlags.NonPublic | BindingFlags.Static);
            var args = new object[] { null };
            var fresh = find?.Invoke(null, args);
            var field = scene?.GetType().GetField("Templates", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance);
            if (fresh != null && args[0] == null && field != null)
            {
                field.SetValue(scene, fresh);
                backs.Insert(0, () => field.SetValue(scene, before));
            }
            else run.Log($"the templates could not be found again: {args[0] ?? "no method"}");
            var after = new System.Collections.Generic.Dictionary<string, Quaternion>();
            if (CourseGet(fresh, "Turns") is System.Collections.IDictionary ta) foreach (System.Collections.DictionaryEntry e in ta) after[(string)e.Key] = (Quaternion)e.Value;
            // the animated targets' turns are left out: their heading comes from the spawn and the paper's turn alone (CopyElement)
            var moved = turnsBefore.Where(kv => !kv.Key.StartsWith("animated/", StringComparison.Ordinal))
                .Where(kv => !after.ContainsKey(kv.Key) || Quaternion.Angle(after[kv.Key], kv.Value) > 0.5f)
                .Select(kv => $"{kv.Key} {(after.ContainsKey(kv.Key) ? Quaternion.Angle(after[kv.Key], kv.Value).ToString("F1") + "°" : "missing")}").ToList();
            run.Check("every element's turn is the same when every object it could be copied from is turned", fresh != null && moved.Count == 0,
                $"{turnsBefore.Keys.Count(k => !k.StartsWith("animated/", StringComparison.Ordinal))} elements" + (moved.Count > 0 ? ", changed: " + string.Join("; ", moved.ToArray()) : ""));
            return after;
        }

        /// <summary>
        /// each animated paper's facing against its spawn's (its forward along -z, within 2°), and with slides, the game's
        /// object inside TubeKit's wrapper unturned (within 0.5°): a swing turns that object, as in the game
        /// </summary>
        void FacingAndRoot(SelfTestRun run, object shell, ComplexTarget[] papers, string when, bool roots)
        {
            for (int k = 0; k < 5; k++)
            {
                float facing = Vector3.Angle(papers[k].transform.forward, Vector3.back);
                run.Check($"{MotionWords[k]}: the paper faces the shooter as its spawn does, {when} (within 2°)", facing < 2f, $"{facing:F1}° off, the paper turned {papers[k].transform.eulerAngles.ToString("F1")}");
                if (!roots || k > 2) continue;
                var an = CourseTarget(shell, k).GetComponentInChildren<Animator>(true);
                float turn = an != null ? Quaternion.Angle(an.transform.localRotation, Quaternion.identity) : -1f;
                bool wrapped = an != null && an.transform != CourseTarget(shell, k).transform;
                run.Check($"{MotionWords[k]}: the game's object stands unturned in TubeKit's wrapper, {when}", wrapped && turn >= 0f && turn < 0.5f,
                    an == null ? "no Animator" : $"{(wrapped ? "in a wrapper" : "not in a wrapper")}, turned {an.transform.localEulerAngles.ToString("F1")} at {an.transform.localPosition.ToString("F3")}");
            }
        }

        /// <summary>
        /// logs every object from an animated target's root down to its paper with its local place and turn, and its
        /// Animator: each layer's weight, state, and the clips it plays with their weights, and whether it is in a
        /// transition
        /// </summary>
        void Chain(SelfTestRun run, string what, GameObject root, Transform paper)
        {
            if (root == null || paper == null) { run.Log($"chain of {what}: nothing"); return; }
            var links = new System.Collections.Generic.List<Transform>();
            for (var x = paper; x != null; x = x.parent) { links.Add(x); if (x == root.transform) break; }
            links.Reverse();
            run.Log($"chain of {what}: " + string.Join(" > ", links.Select(x => $"{x.name} at {x.localPosition.ToString("F3")} turned {x.localEulerAngles.ToString("F1")}").ToArray()) + $"; the root's world yaw {Yaw(root.transform.forward)}");
            run.Log($"chain of {what}: in the world, the root at {root.transform.position.ToString("F3")} turned {root.transform.eulerAngles.ToString("F1")}, the paper at {paper.position.ToString("F3")} turned {paper.eulerAngles.ToString("F1")}");
            if (what.EndsWith("at rest", StringComparison.Ordinal))
                foreach (var tr in root.GetComponentsInChildren<Transform>(true))
                    run.Log($"chain of {what}: parts of {tr.name}: {string.Join(", ", tr.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name + (c is Behaviour b && !b.enabled ? " (off)" : "")).ToArray())}");
            foreach (var rb in root.GetComponentsInChildren<Rigidbody>(true))
                run.Log($"chain of {what}: Rigidbody on {rb.name}: kinematic {rb.isKinematic}, gravity {rb.useGravity}, constraints {rb.constraints}, at {rb.position.ToString("F3")} turned {rb.rotation.eulerAngles.ToString("F1")}, velocity {rb.linearVelocity.ToString("F3")}, spin {rb.angularVelocity.ToString("F3")}");
            foreach (var j in root.GetComponentsInChildren<Joint>(true))
                run.Log($"chain of {what}: {j.GetType().Name} on {j.name}: connected to {(j.connectedBody != null ? j.connectedBody.name : "the world")}, axis {j.axis.ToString("F3")}, anchor {j.anchor.ToString("F3")}, connected anchor {j.connectedAnchor.ToString("F3")}");
            foreach (var an in root.GetComponentsInChildren<Animator>(true))
            {
                if (!an.isActiveAndEnabled) { run.Log($"chain of {what}: the Animator on {an.name} is not running"); continue; }
                for (int l = 0; l < an.layerCount; l++)
                {
                    var st = an.GetCurrentAnimatorStateInfo(l);
                    var clips = an.GetCurrentAnimatorClipInfo(l);
                    run.Log($"chain of {what}: Animator on {an.name}, layer {l} {an.GetLayerName(l)} weight {an.GetLayerWeight(l):F2}, state {st.shortNameHash} at {st.normalizedTime:F2}, clips {string.Join(", ", clips.Select(c => (c.clip != null ? c.clip.name : "none") + " " + c.weight.ToString("F2")).ToArray())}, in a transition {an.IsInTransition(l)}, root motion {an.applyRootMotion}");
                }
            }
        }

        /// <summary>
        /// for the game's own slideLeft target: what each clip of its controller writes at its start and at its end, as
        /// the objects of the root's chain it changes from where they stand, each put back after
        /// </summary>
        void ClipWrites(SelfTestRun run)
        {
            var scene = CourseGet(CourseType("CourseSystem"), "Scene");
            var elements = CourseGet(CourseGet(scene, "Templates"), "Elements") as System.Collections.IDictionary;
            var go = elements != null && elements.Contains("animated/slideLeft") ? elements["animated/slideLeft"] as GameObject : null;
            var an = go != null ? go.GetComponent<Animator>() : null;
            if (an == null || an.runtimeAnimatorController == null) { run.Log("clip writes: no source"); return; }
            var parts = go.GetComponentsInChildren<Transform>(true);
            var poses = parts.Select(x => (x.localPosition, x.localRotation, x.localScale)).ToArray();
            bool was = an.enabled;
            an.enabled = false;
            run.Log("clip writes: the source's chain at rest: " + string.Join(", ", parts.Select(x => $"{x.name} {x.localPosition.ToString("F3")} {x.localEulerAngles.ToString("F1")}").ToArray()));
            foreach (var clip in an.runtimeAnimatorController.animationClips)
            {
                if (clip == null) continue;
                foreach (var at in new[] { 0f, clip.length })
                {
                    for (int k = 0; k < parts.Length; k++) { parts[k].localPosition = poses[k].localPosition; parts[k].localRotation = poses[k].localRotation; parts[k].localScale = poses[k].localScale; }
                    clip.SampleAnimation(go, at);
                    var changed = new System.Collections.Generic.List<string>();
                    for (int k = 0; k < parts.Length; k++)
                    {
                        float d = Vector3.Distance(parts[k].localPosition, poses[k].localPosition), a = Quaternion.Angle(parts[k].localRotation, poses[k].localRotation);
                        if (d > 0.0005f || a > 0.05f) changed.Add($"{parts[k].name} to {parts[k].localPosition.ToString("F3")} turned {parts[k].localEulerAngles.ToString("F1")}");
                    }
                    run.Log($"clip writes: {clip.name} at {at:F2} s changes {(changed.Count == 0 ? "nothing" : string.Join("; ", changed.ToArray()))}");
                }
            }
            for (int k = 0; k < parts.Length; k++) { parts[k].localPosition = poses[k].localPosition; parts[k].localRotation = poses[k].localRotation; parts[k].localScale = poses[k].localScale; }
            an.enabled = was;
            if (an.isActiveAndEnabled) { an.Rebind(); an.Update(0f); }
        }

        /// <summary>
        /// the game's course the shell is copied from, put off its rest as FreezeSources does for targets: each running
        /// Animator in it turned off, and each clip of each Animator written at a third of its length. Gives the rest pose
        /// of every part under an Animator, by its path in the shell, and adds how to put it back to the list. Empty when
        /// the course has no Animator
        /// </summary>
        System.Collections.Generic.Dictionary<string, (Vector3 pos, Quaternion rot)> FreezeShell(SelfTestRun run, System.Collections.Generic.List<Action> backs)
        {
            var rest = new System.Collections.Generic.Dictionary<string, (Vector3 pos, Quaternion rot)>();
            var scene = CourseGet(CourseType("CourseSystem"), "Scene");
            var src = CourseGet(CourseGet(scene, "Templates"), "Shell") as GameObject;
            if (src == null) { run.Log("no shell template"); return rest; }
            var animators = src.GetComponentsInChildren<Animator>(true);
            run.Log($"the shell's source {src.name} has {animators.Length} Animators" + (animators.Length > 0 ? ": " + string.Join(", ", animators.Select(x => x.name).ToArray()) : ""));
            foreach (var an in animators)
            {
                var parts = an.GetComponentsInChildren<Transform>(true);
                var poses = parts.Select(x => (x.localPosition, x.localRotation, x.localScale)).ToArray();
                foreach (var tr in parts)
                {
                    var names = new System.Collections.Generic.List<string>();
                    for (var x = tr; x != null && x != src.transform; x = x.parent) names.Add(x.name);
                    names.Reverse();
                    rest[string.Join("/", names.ToArray())] = (tr.localPosition, tr.localRotation);
                }
                bool was = an.enabled;
                an.enabled = false;
                var clips = an.runtimeAnimatorController != null ? an.runtimeAnimatorController.animationClips : new AnimationClip[0];
                foreach (var clip in clips) if (clip != null && clip.length > 0f) clip.SampleAnimation(an.gameObject, clip.length / 3f);
                var anim = an;
                backs.Add(() =>
                {
                    for (int k = 0; k < parts.Length; k++)
                        if (parts[k] != null) { parts[k].localPosition = poses[k].localPosition; parts[k].localRotation = poses[k].localRotation; parts[k].localScale = poses[k].localScale; }
                    if (anim != null) { anim.enabled = was; if (anim.isActiveAndEnabled) { anim.Rebind(); anim.Update(0f); } }
                });
            }
            return rest;
        }

        /// <summary>each motion of animated paper: it starts with the run, it moves the way its name says, and it scores where it ends</summary>
        IEnumerator Motions(SelfTestRun run)
        {
            var h = CourseHolo();
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/" + LinksPack, StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "MotionsCourse") : null;
            run.Check("the motions course is listed", def != null, "");
            if (def == null) yield break;
            // the bad timing forced: the game's own animated targets the copies are made from are each put off their rest
            // (FreezeSources) while the stage is built. A copy must not take that pose: it starts at its authored place
            var frozen = FreezeSources(run);
            run.Check("the game's animated targets are put off their rest while the stage is built", frozen.Count == 5, frozen.Count + " of 5");
            TurnEveryCandidate(run, frozen);
            var shellRest = FreezeShell(run, frozen);
            yield return CoursePick(run, h, pack, def);
            object shell = null;
            yield return CourseStart(run, h, "Test Course Motions", 0, s => shell = s);
            // put back last first: the shell was put off its rest after the targets, which may lie inside it
            for (int k = frozen.Count - 1; k >= 0; k--) frozen[k]();
            if (!run.Check("the stage stands", shell != null, "")) yield break;
            // the shell's animated parts (the start panel, the bay, the stop button) stand at their rest, not at the pose
            // the game's course was put in
            var root = CourseGet(shell, "Root") as GameObject;
            var offRest = new System.Collections.Generic.List<string>();
            int compared = 0;
            foreach (var kv in shellRest)
            {
                var tr = root != null ? root.transform.Find(kv.Key) : null;
                if (tr == null) continue;
                compared++;
                float d = Vector3.Distance(tr.localPosition, kv.Value.pos), a = Quaternion.Angle(tr.localRotation, kv.Value.rot);
                if (d > 0.01f || a > 2f) offRest.Add($"{kv.Key} {d * 100f:F1} cm, {a:F1}°");
            }
            run.Check("the shell's animated parts stand at their rest", offRest.Count == 0,
                shellRest.Count == 0 ? "the game's course the shell is copied from has no Animator" : $"{compared} parts compared" + (offRest.Count > 0 ? ", off: " + string.Join("; ", offRest.ToArray()) : ""));
            var papers = new ComplexTarget[5];
            var from = new Vector3[5];
            var right = new Vector3[5];
            var away = new Vector3[5];
            for (int k = 0; k < 5; k++)
            {
                papers[k] = CourseTarget(shell, k).GetComponentInChildren<ComplexTarget>(true);
                from[k] = papers[k].transform.position;
                // the shooter's right and the way away from the shooter, from the paper itself: it faces the shooter, so its
                // own right is the shooter's left
                right[k] = -papers[k].transform.right;
                away[k] = -papers[k].transform.forward;
                var croot = CourseTarget(shell, k).transform;
                run.Log($"measure the copy of {MotionWords[k]}: root yaw {Yaw(croot.forward)}, paper yaw {Yaw(papers[k].transform.forward)} (the shooter stands at yaw 180.0°), the paper in the root turned {(Quaternion.Inverse(croot.rotation) * papers[k].transform.rotation).eulerAngles.ToString("F1")}");
            }
            // each paper before the run, at its authored place: (-6 + 3k, 1.3, 9) on the stage at (0, 150, 40), within 1 cm
            for (int k = 0; k < 5; k++)
            {
                var authored = new Vector3(-6f + 3f * k, 151.3f, 49f);
                run.Check($"{MotionWords[k]}: the paper stands at its authored place before the run (within 1 cm)", Vector3.Distance(from[k], authored) < 0.01f, $"at {from[k].x:F3}, {from[k].y:F3}, {from[k].z:F3}, {Vector3.Distance(from[k], authored) * 100f:F1} cm off");
            }
            for (int k = 1; k < 3; k++) Chain(run, $"the copy of {MotionWords[k]} at rest", CourseTarget(shell, k), papers[k].transform);
            // each paper faces the shooter as its spawn does (the spawn turned 180°: the paper's forward is -z), within 2°, and
            // the game's object inside TubeKit's wrapper stands unturned, at rest and while a slide plays
            FacingAndRoot(run, shell, papers, "at rest", true);
            ((GameObject)CourseGet(shell, "StartPanel")).GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
            var mid = new Vector3[5];
            yield return run.WaitGame(0.15f);
            for (int k = 1; k < 3; k++) Chain(run, $"the copy of {MotionWords[k]} 0.15 s after the start", CourseTarget(shell, k), papers[k].transform);
            FacingAndRoot(run, shell, papers, "0.15 s after the start", true);
            yield return run.WaitGame(1.85f);
            for (int k = 0; k < 5; k++) mid[k] = papers[k].transform.position;
            yield return run.WaitGame(9f);
            for (int k = 1; k < 3; k++) Chain(run, $"the copy of {MotionWords[k]} at the end", CourseTarget(shell, k), papers[k].transform);
            FacingAndRoot(run, shell, papers, "at the end", false);
            var anim = (System.Collections.IList)CourseGet(shell, "Animated");
            var sides = new float[5];
            var ups = new float[5];
            for (int k = 0; k < 5; k++)
            {
                var end = papers[k].transform.position;
                var d = end - from[k];
                ups[k] = d.y;
                sides[k] = Vector3.Dot(d, right[k]);
                float back = Vector3.Dot(d, away[k]);
                run.Log($"{MotionWords[k]}: the paper before the run {from[k]}, after 2 s {mid[k]}, after 11 s {end}; up {ups[k]:F2} m, to the shooter's right {sides[k]:F2} m, away from the shooter {back:F2} m, started {CourseInt(anim[k], "Started")}");
                run.Check($"{MotionWords[k]}: it started with the run", CourseInt(anim[k], "Started") == 1, "");
            }
            // each motion goes the way its name says, as the shooter sees it, by the sizes TubeKit for Unity's labels give
            // and along its authored axis, in the stage's own frame (the course faces +z, so the shooter's right is +x): each
            // move within 2 cm of what its name says
            var want = new[] { new Vector3(0f, 1f, 0f), new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-0.6f, -0.6f, 0f), new Vector3(0.6f, -0.6f, 0f) };
            var said = new[] { "slides 1 m up", "slides 1 m to the shooter's left", "slides 1 m to the shooter's right",
                "swings to the shooter's left, 0.6 m to the side and 0.6 m lower", "swings to the shooter's right, 0.6 m to the side and 0.6 m lower" };
            for (int k = 0; k < 5; k++)
            {
                var moved = papers[k].transform.position - from[k];
                float off = Vector3.Distance(moved, want[k]);
                run.Check($"{MotionWords[k]}: the paper {said[k]} (within 2 cm)", off < 0.02f, $"moved {moved.x:F3}, {moved.y:F3}, {moved.z:F3}, {off * 100f:F1} cm off");
            }
            yield return run.Picture("motions", CourseHeadPos() + Vector3.up * 0.3f, LinksNode("Floor").position + new Vector3(0f, 1.5f, 3f), 70f);
            yield return CourseArm(run);
            for (int k = 0; k < 5; k++)
            {
                for (int s = 0; s < 2; s++)
                {
                    int kk = k;
                    yield return CourseShootMoving(run, () => papers[kk].transform.TransformPoint(new Vector3(0f, 0.09f, 0f)), MotionWords[k] + " shot " + (s + 1));
                }
                yield return run.WaitGame(0.3f);
                run.Check($"{MotionWords[k]}: it scores where it moved to", papers[k].hits.Count == 2, $"zones [{string.Join(",", papers[k].hits.ToArray())}], the paper at {papers[k].transform.position}");
            }
            CourseManager().AbandonChallenge(CourseManager().currentID);
            yield return run.WaitGame(2.5f);
            // what writes to or rebinds the game's own targets comes last, after every measure of the copies
            MeasureSources(run);
            ClipWrites(run);
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            yield return run.ReturnToHub();
        }
    }
}
