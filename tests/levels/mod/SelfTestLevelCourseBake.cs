// The suite "levels-course-bake", of the level feature "course" with the lighting feature, on "Test Course Bake" of
// course_bake: a fixture only Unity can make, written by TubeKit.Unity.DevTests.CourseBakeBatch.Make into
// tests\levels\mod\course_bake. Without the folder the suite fails its one check "the bake fixture is there".
//   - the course's lightmaps come after the Dynamic Shooting scene's own, non-directional, and the stage's floor takes
//     one of them, while the scene's own renderers keep theirs
//   - the course's own light probes light the stage (no ambient lattice), red by the red lamp
//   - the start room's light does not change, and after the stage is taken down (another course starts) the scene's
//     lightmaps are its own again
// Pictures: levels-course-bake_stage.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-course-bake
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Footlong.Challenge;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage BakeItems;
        internal LevelPackage BakeFile;

        void AddFeatureSuites_CourseBake()
        {
            if (!Mod.SelfTest.Requested) return;
            if (Directory.Exists(Path.Combine(Path.GetDirectoryName(Info.Location), "course_bake")))
            {
                BakeItems = Mod.Items.LoadPackage("course_bake");
                BakeFile = Mod.Levels.AddPackage(BakeItems);
            }
            Mod.SelfTest.Suite("levels-course-bake", CourseBake, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        IEnumerator CourseBake(SelfTestRun run)
        {
            if (!run.Check("the bake fixture is there (TubeKit.Unity.DevTests.CourseBakeBatch.Make writes tests\\levels\\mod\\course_bake)", BakeFile != null && BakeFile.Status.IsAvailable, BakeFile != null ? BakeFile.Status.ToString() : "no folder"))
                yield break;
            run.Stage("the Hub", 660f);
            yield return run.WaitForHub();
            yield return CourseLoad(run, "the baked course");
            var h = CourseHolo();
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/TubeKit Test Bake", StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "BakeCourse") : null;
            run.Check("the baked course is listed", def != null, "");
            if (def == null) yield break;
            int sceneMaps = LightmapSettings.lightmaps != null ? LightmapSettings.lightmaps.Length : 0;
            // every lightmapped renderer of the scene, with its lightmap and its place in it, before the stage
            var before = new System.Collections.Generic.Dictionary<MeshRenderer, Vector4>();
            var beforeIndex = new System.Collections.Generic.Dictionary<MeshRenderer, int>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r == null || r.lightmapIndex < 0 || r.lightmapIndex >= 65534) continue;
                before[r] = r.lightmapScaleOffset;
                beforeIndex[r] = r.lightmapIndex;
            }
            var modeBefore = LightmapSettings.lightmapsMode;
            float roomBefore = DC(h.transform.position);
            run.Log($"before: {sceneMaps} lightmap(s) of the scene, mode {modeBefore}, the light at the picker {roomBefore:F4}");

            yield return CoursePick(run, h, pack, def);
            object shell = null;
            yield return CourseStart(run, h, "Test Course Bake", 0, s => shell = s);
            run.Check("the stage stands", shell != null, "");
            if (shell == null) yield break;
            int now = LightmapSettings.lightmaps.Length;
            run.Log($"with the stage: {now} lightmap(s), mode {LightmapSettings.lightmapsMode}");
            run.Check("the course's lightmaps come after the scene's own", now > sceneMaps, $"{sceneMaps} then {now}");
            run.Check("the mode stays non-directional", LightmapSettings.lightmapsMode == LightmapsMode.NonDirectional, LightmapSettings.lightmapsMode.ToString());
            var floor = LinksNode("Floor");
            var fr = floor != null ? floor.GetComponent<MeshRenderer>() : null;
            run.Check("the stage's floor takes a lightmap of the course", fr != null && fr.lightmapIndex >= sceneMaps && fr.lightmapIndex < now, fr != null ? fr.lightmapIndex.ToString() : "no floor");
            int kept = 0;
            var changed = new System.Collections.Generic.List<string>();
            foreach (var kv in before)
            {
                var r = kv.Key;
                if (r == null) { changed.Add("(gone)"); continue; }
                if (r.lightmapIndex == beforeIndex[r] && r.lightmapScaleOffset == kv.Value) { kept++; continue; }
                var path = r.name;
                for (var t = r.transform.parent; t != null; t = t.parent) path = t.name + "/" + path;
                changed.Add($"{path}: lightmap {beforeIndex[r]} then {r.lightmapIndex}, scale and offset {kv.Value} then {r.lightmapScaleOffset}, active {r.gameObject.activeInHierarchy}");
            }
            foreach (var l in changed.Take(40)) run.Log("changed: " + l);
            run.Check("the scene's own lightmapped renderers keep their lightmaps", before.Count > 0 && kept == before.Count, $"{kept} of {before.Count}; changed: {string.Join(" | ", changed.Take(5).ToArray())}");
            run.Check("the course's own probes light it: no lattice", CourseInt(shell, "LatticeProbes") == 0, CourseInt(shell, "LatticeProbes") + " lattice probes");
            var ball = LinksNode("Red Ball");
            if (ball != null)
            {
                LightProbes.GetInterpolatedProbe(ball.position, null, out var sh);
                run.Log($"the light at the red ball: red {sh[0, 0]:F4} green {sh[1, 0]:F4} blue {sh[2, 0]:F4}");
                run.Check("the probes by the red lamp are red", sh[0, 0] > sh[2, 0] * 1.5f && sh[0, 0] > 0.02f, "");
            }
            run.Check("the start room's light did not change", Mathf.Abs(DC(h.transform.position) - roomBefore) < 0.002f, "");
            var spawn = (Transform)CourseGet(shell, "Spawn");
            yield return run.Picture("stage", spawn.position + Vector3.up * 1.6f, spawn.position + Vector3.up * 1.2f + spawn.forward * 8f, 70f);
            run.Check("the stage's picture is not black", run.LastPictureBrightness > 0.05f, $"{run.LastPictureBrightness:F3}");
            CourseManager().AbandonChallenge(CourseManager().currentID);
            yield return run.WaitGame(2.5f);

            // another course takes the stage: the scene's lightmaps are its own again
            var other = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/" + CoursePack, StringComparison.Ordinal));
            var scoring = other.Challenges != null ? CourseDef(other, "TestCourseScoring") : null;
            if (scoring != null)
            {
                yield return CoursePick(run, h, other, scoring);
                object s2 = null;
                yield return CourseStart(run, h, CourseScoring, 0, s => s2 = s);
                run.Check("after the stage went, the scene has its own lightmaps again", LightmapSettings.lightmaps.Length == sceneMaps, $"{LightmapSettings.lightmaps.Length} of {sceneMaps}");
                CourseManager().AbandonChallenge(CourseManager().currentID);
                yield return run.WaitGame(2.5f);
            }
            yield return run.ReturnToHub();
        }
    }
}
