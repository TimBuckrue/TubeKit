// The suite "levels-showcase-course": the showcase's shooting bay as a dynamic shooting course, "Training Yard Bay" (ID
// ShowcaseCourse, pack "TubeKit Showcase") from the package showcase_course beside the DLL (made by
// TubeKit.Unity.DevTests.ShowcaseBatch.Make). In the game's Dynamic Shooting scene:
//   - the course is listed, starts, and stands on its stage with its bake: its lightmaps after the scene's own,
//     Non-Directional, the bay's floor in one of them, its own light probes (no lattice)
//   - the lane numbers are decal meshes on the stage, and the rail target runs
//   - a run: two shots at the left paper, the popper knocked down, which starts the runner (its signal sent once, the
//     runner moved), two shots at the runner, the stop button: the run's points and penalties are the game's rule
//   - a second start on the same stage works, and Return To Menu brings the player back
// Pictures: levels-showcase-course_*.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-showcase-course
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Footlong;
using Footlong.Challenge;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage ShowCourseItems;
        internal LevelPackage ShowCourseFile;

        void AddFeatureSuites_ShowcaseCourse()
        {
            if (!Mod.SelfTest.Requested) return;
            if (File.Exists(Path.Combine(Mod.Paths.InPlugin("showcase_course"), "levels.json")))
            {
                ShowCourseItems = Mod.Items.LoadPackage("showcase_course");
                ShowCourseFile = Mod.Levels.AddPackage(ShowCourseItems);
            }
            Mod.SelfTest.Suite("levels-showcase-course", ShowcaseCourseSuite, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        IEnumerator ShowcaseCourseSuite(SelfTestRun run)
        {
            if (!run.Check("the package showcase_course is beside the DLL", ShowCourseFile != null && ShowCourseFile.Status.IsAvailable && ShowCourseFile.Skipped.Count == 0,
                           ShowCourseFile != null ? ShowCourseFile.Status.ToString() : "make it with Unity: -executeMethod TubeKit.Unity.DevTests.ShowcaseBatch.Make (it writes tests\\levels\\mod\\showcase_course)"))
                yield break;
            run.Stage("the Hub", 660f);
            yield return run.WaitForHub();
            yield return CourseLoad(run, "the showcase's course");
            var h = CourseHolo();
            var m = CourseManager();
            if (h == null || m == null) yield break;
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/TubeKit Showcase", StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "ShowcaseCourse") : null;
            run.Check("the course is listed in its pack TubeKit Showcase", def != null, "");
            if (def == null) { yield return run.ReturnToHub(); yield break; }
            int sceneMaps = LightmapSettings.lightmaps != null ? LightmapSettings.lightmaps.Length : 0;

            run.Stage("the stage", 240f);
            yield return CoursePick(run, h, pack, def);
            object shell = null;
            yield return CourseStart(run, h, "Training Yard Bay", 0, s => shell = s);
            if (!run.Check("the stage stands and the game set it up", shell != null, "")) { yield return run.ReturnToHub(); yield break; }
            int now = LightmapSettings.lightmaps.Length;
            run.Check("the course's lightmaps come after the scene's own, Non-Directional", now > sceneMaps && LightmapSettings.lightmapsMode == LightmapsMode.NonDirectional,
                      $"{sceneMaps} then {now}, {LightmapSettings.lightmapsMode}");
            var floor = LinksNode("Bay Floor");
            var fr = floor != null ? floor.GetComponent<MeshRenderer>() : null;
            run.Check("the bay's floor takes a lightmap of the course", fr != null && fr.lightmapIndex >= sceneMaps && fr.lightmapIndex < now, fr != null ? fr.lightmapIndex.ToString() : "no floor");
            run.Check("the course's own probes light it: no lattice", CourseInt(shell, "LatticeProbes") == 0, CourseInt(shell, "LatticeProbes") + " lattice probes");
            int lanes = new[] { "Lane 1", "Lane 2", "Lane 3" }.Count(n => LinksNode(n)?.GetComponent<MeshRenderer>() != null);
            run.Check("the lane numbers are decal meshes on the stage", lanes == 3, lanes + " of 3");
            var rail = LinksNode("Rail Target");
            if (rail != null)
            {
                var a = rail.position;
                yield return run.WaitGame(1f);
                run.Check("the rail target runs on the stage", Mathf.Abs(rail.position.x - a.x) > 0.5f, $"{a} then {rail.position}");
            }
            else run.Check("the rail target is on the stage", false);
            var spawn = (Transform)CourseGet(shell, "Spawn");
            yield return run.Picture("stage", spawn.position + Vector3.up * 1.6f, spawn.position + Vector3.up * 1.2f + spawn.forward * 10f, 70f);
            run.Check("the stage's picture is not black", run.LastPictureBrightness > 0.05f, $"{run.LastPictureBrightness:F3}");

            run.Stage("a run", 300f);
            ((GameObject)CourseGet(shell, "StartPanel")).GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(1f);
            yield return CourseArm(run);
            // the targets by what they are: the papers, the popper, and the runner (the animated target)
            ComplexTarget left = null;
            PopTarget pop = null;
            var animated = ((IList)CourseGet(shell, "Animated")).Count > 0 ? ((IList)CourseGet(shell, "Animated"))[0] : null;
            var runnerGo = animated != null ? CourseGet(animated, "Target") as GameObject : null;
            var runner = runnerGo != null ? runnerGo.GetComponentInChildren<ComplexTarget>(true) : null;
            for (int i = 0; i < 5; i++)
            {
                var t = CourseTarget(shell, i);
                if (t == null) continue;
                run.Log($"course target {i}: {t.name} at {t.transform.position}");
                var p = t.GetComponentInChildren<PopTarget>(true);
                var c = t.GetComponentInChildren<ComplexTarget>(true);
                if (p != null) pop = p;
                else if (c != null && !c.isNoShoot && t != runnerGo && left == null) left = c;
            }
            run.Check("the papers, the popper, and the runner are on the stage", left != null && pop != null && runner != null, $"paper {left != null}, popper {pop != null}, runner {runner != null}");
            if (left == null || pop == null || runner == null) { m.AbandonChallenge(m.currentID); yield return run.WaitGame(2.5f); yield return run.ReturnToHub(); yield break; }
            Vector3 A(ComplexTarget t) => t.transform.TransformPoint(new Vector3(0f, 0.09f, 0f));
            yield return CourseShoot(run, A(left), "left paper A");
            yield return CourseShoot(run, A(left), "left paper A");
            var runnerBefore = runner.transform.position;
            var sb = pop.GetComponentInChildren<Renderer>().bounds.center;
            int shots = 0;
            while (!pop.scored && shots < 4)
            {
                shots++;
                yield return CourseShoot(run, sb, "popper shot " + shots, sb + (CourseHeadPos() - sb).normalized * 3f);
                yield return run.WaitGame(1.5f);
            }
            yield return run.WaitGame(2.5f);
            var signals = (IList<string>)CourseGet(shell, "Signals");
            run.Check("the popper falls", pop.scored, $"{shots} shots, hits {pop.hits}");
            run.Check("and sends popper down", signals.Contains("popper down"), string.Join(", ", signals.ToArray()));
            run.Check("which starts the runner once, and it moves", animated != null && CourseInt(animated, "Started") == 1 && Vector3.Distance(runnerBefore, runner.transform.position) > 0.05f,
                      $"started {CourseInt(animated, "Started")}, moved {Vector3.Distance(runnerBefore, runner.transform.position):F3} m");
            yield return run.Picture("runner", CourseHeadPos() + Vector3.up * 0.2f, runner.transform.position, 50f);
            yield return CourseShoot(run, A(runner), "runner A");
            yield return CourseShoot(run, A(runner), "runner A");
            int outside = Convert.ToInt32(CourseField(CourseGet(shell, "Challenge"), "shotsOOB"));
            CourseExpected(shell, outside, out int points, out int penalties, out _, out _, out _);
            int ended = CourseInt(shell, "RunsEnded");
            (((IList)CourseGet(shell, "Stops"))[0] as GameObject).GetComponent<PhysicsButton>().OnPress.Invoke();
            yield return run.WaitGame(1.5f);
            run.Check("the stop button ends the run", CourseInt(shell, "RunsEnded") == ended + 1, "");
            var last = CourseGet(shell, "LastRun");
            run.Log($"the run: {RunText(last)}; expected points {points}, penalties {penalties}");
            run.Check("the run's points and penalties are the game's rule over the targets", last != null && CourseInt(last, "Points") == points && CourseInt(last, "Penalties") == penalties, RunText(last));
            var card = m.scoreCard;
            if (card != null)
            {
                yield return run.Picture("card", CourseHeadPos() - Singleton<Player>.I.Head.forward * 0.3f, card.transform.position, 60f);
                card.DismissCard();
            }
            yield return run.WaitGame(3f);

            run.Stage("a second start", 200f);
            int setups = CourseInt(shell, "Setups");
            var first = shell;
            yield return CoursePick(run, h, pack, def);
            yield return CourseStart(run, h, "Training Yard Bay", setups, s => shell = s);
            run.Check("a second start sets up the same stage again", shell != null && shell == first && CourseInt(shell, "Setups") > setups, $"setups {setups} then {CourseInt(shell, "Setups")}");
            m.AbandonChallenge(m.currentID);
            yield return run.WaitGame(2.5f);
            run.Check("Return To Menu brings the player back to the start room", Vector3.Distance(CourseFeet(), m.playerStartPoint.position) < 3f, CourseFeet().ToString());
            yield return run.ReturnToHub();
        }
    }
}
