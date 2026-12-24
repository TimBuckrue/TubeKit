// The suite "levels-course-stuff", of the level feature "course" with the particles and surface features and terrain,
// on "Test Course Stuff" of package_course_stuff (make_package_course.py): on a course's stage
//   - the particle system "Smoke" plays, with particles alive
//   - the decal on the floor draws: its renderer is on, drawn after the opaque surfaces, and seen by a picture's camera
//   - the terrain chunk (a mesh with its mesh collider, as TubeKit for Unity writes a terrain) stands, and two shots at
//     the paper target behind it are stopped by it: the paper holds no hit
// Pictures: levels-course-stuff_stage.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-course-stuff
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.Challenge;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage StuffItems;
        internal LevelPackage StuffFile;

        void AddFeatureSuites_CourseStuff()
        {
            if (!Mod.SelfTest.Requested) return;
            StuffItems = Mod.Items.LoadPackage("package_course_stuff");
            StuffFile = Mod.Levels.AddPackage(StuffItems);
            Mod.SelfTest.Suite("levels-course-stuff", CourseStuff, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        IEnumerator CourseStuff(SelfTestRun run)
        {
            run.Stage("the Hub", 660f);
            yield return run.WaitForHub();
            run.Check("the stuff package was read with its course", StuffFile != null && StuffFile.Status.IsAvailable && StuffFile.Levels.Count == 1,
                StuffFile == null ? "no package" : StuffFile.Status + ", " + StuffFile.Levels.Count + " levels, left out: " + string.Join("; ", StuffFile.Skipped.Select(kv => kv.Key + ": " + kv.Value).ToArray()));
            yield return CourseLoad(run, "the stuff");
            var h = CourseHolo();
            var pack = CoursePacksShown(h).ChallengePacks.FirstOrDefault(p => Term(p.ID).EndsWith("/TubeKit Test Stuff", StringComparison.Ordinal));
            var def = pack.Challenges != null ? CourseDef(pack, "StuffCourse") : null;
            if (!run.Check("the stuff course is listed", def != null, "")) yield break;
            yield return CoursePick(run, h, pack, def);
            object shell = null;
            yield return CourseStart(run, h, "Test Course Stuff", 0, s => shell = s);
            if (!run.Check("the stage stands", shell != null, "")) yield break;
            yield return run.WaitGame(2f);

            var smoke = LinksNode("Smoke");
            var ps = smoke != null ? smoke.GetComponentInChildren<ParticleSystem>() : null;
            run.Check("on the stage the particle system plays", ps != null && ps.isPlaying && ps.particleCount > 0, ps != null ? $"playing {ps.isPlaying}, {ps.particleCount} particles" : "no particle system");

            var decal = LinksNode("Decal");
            var dr = decal != null ? decal.GetComponent<MeshRenderer>() : null;
            var spawn = (Transform)CourseGet(shell, "Spawn");
            yield return run.Picture("stage", spawn.position + Vector3.up * 1.6f, spawn.position + new Vector3(0f, 0.5f, 5f), 75f);
            // a decal of order 1 draws on the game's decal queue: after the cut-out surfaces (2450), before the transparent ones (3000)
            int queue = dr != null && dr.sharedMaterial != null ? dr.sharedMaterial.renderQueue : -1;
            run.Check("on the stage the decal draws", dr != null && dr.enabled && queue > 2450 && queue < 3000 && dr.isVisible,
                dr != null ? $"enabled {dr.enabled}, queue {queue} (wanted above 2450 and below 3000), seen by the picture's camera {dr.isVisible}" : "no decal");

            var chunk = LinksNode("Terrain Chunk 0 0");
            var mc = chunk != null ? chunk.GetComponent<MeshCollider>() : null;
            run.Check("on the stage the terrain chunk stands with its collider", mc != null && mc.enabled && mc.sharedMesh != null, "");
            var paper = CourseTarget(shell, 0)?.GetComponent<ComplexTarget>();
            if (paper == null || mc == null) yield break;
            ((GameObject)CourseGet(shell, "StartPanel")).GetComponent<PracticalChallengeHandPanel>().OnSuccessfulDrop.Invoke();
            yield return run.WaitGame(1f);
            yield return CourseArm(run);
            var aim = paper.transform.TransformPoint(new Vector3(0f, 0.09f, 0f));
            var head = CourseHeadPos();
            Physics.SyncTransforms();
            // the chunk faces the shooter, as a terrain's chunk faces up at a player who shoots down onto a hill: every hit on
            // it is on its front. A mesh that also has faces the other way at the same place is a pass of no thickness to
            // the game's bullets, which go through it
            var line = (aim - head).normalized;
            string first = Physics.Raycast(head, line, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.collider.name : "nothing";
            run.Log($"the line from the head to the paper meets {first} first, its face turned {(Vector3.Dot(hit.normal, line) < 0f ? "toward" : "away from")} the shooter");
            for (int k = 0; k < 2; k++) yield return CourseShoot(run, aim, "through the terrain chunk, shot " + (k + 1));
            yield return run.WaitGame(0.5f);
            run.Check("the terrain chunk stops the shots: the paper behind it holds no hit", first == chunk.name && paper.hits.Count == 0, $"first in the line {first}, the paper's zones [{string.Join(",", paper.hits.ToArray())}]");
            CourseManager().AbandonChallenge(CourseManager().currentID);
            yield return run.WaitGame(2.5f);
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            yield return run.ReturnToHub();
        }
    }
}
