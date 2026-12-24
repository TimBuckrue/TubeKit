// The suite "levels-trees": a terrain's trees in a level. The level "Test Trees" comes from the package trees\ beside
// the DLL, which TubeKit for Unity's batch method TubeKit.Unity.DevTests.LevelFixtures.TreesLevel exports
// (unity\DevProject\Assets\TubeKitTests\Editor\LevelFixturesTrees.cs): a flat terrain with 2,000 pines in a grid of
// 50 x 40, x from -60 every 2.4 m and z from 8 every 2.4 m, each a trunk with a Capsule Collider and a crown of a cone
// mesh. The suite checks:
//   - 2,000 trees stand in the level, every crown on one Mesh and one material, every trunk on one Mesh
//   - each tree's collider is a capsule (no mesh cooked per tree), and how long the level took to build
//   - a shot at the pine in front of the start stops at its trunk: the ray meets it, and the impact plays there
//   - pictures of the stand from the start and from above
//
// Without the package folder the suite fails one check that names the command that makes it.
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-trees
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage TreesItems;
        internal LevelPackage TreesFile;
        internal LevelHandle TreesLevel;

        void AddFeatureSuites_Trees()
        {
            if (!Mod.SelfTest.Requested) return;
            if (Directory.Exists(Mod.Paths.InPlugin("trees")))
            {
                TreesItems = Mod.Items.LoadPackage("trees");
                TreesFile = Mod.Levels.AddPackage(TreesItems);
                TreesLevel = TreesFile.Level("TestTrees");
            }
            Mod.SelfTest.Suite("levels-trees", TreesSuite, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        IEnumerator TreesSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the package trees is beside the DLL", TreesLevel != null,
                           "make it with Unity: -executeMethod TubeKit.Unity.DevTests.LevelFixtures.TreesLevel"))
                yield break;
            run.Check("its levels.json was read with nothing left out", TreesFile.Status.IsAvailable && TreesFile.Skipped.Count == 0, TreesFile.Status.ToString());

            run.Stage("entering", 320f);
            float t0 = Time.realtimeSinceStartup;
            yield return run.LoadLevel(TreesLevel.ContentId);
            yield return Until(() => TreesLevel.IsBuilt || TreesLevel.FailReason != null, 60f);
            float took = Time.realtimeSinceStartup - t0;
            yield return run.WaitGame(1.5f);
            if (!run.Check("Test Trees was built", TreesLevel.IsBuilt && TreesLevel.FailReason == null, TreesLevel.FailReason ?? ""))
            {
                yield return run.ReturnToHub();
                yield break;
            }
            run.Log($"the level with 2,000 trees took {took:F1} s from the load to built");

            run.Stage("the trees", 120f);
            var root = LevelRoot(TreesLevel);
            int trees = 0, capsules = 0, meshColliders = 0;
            var crownMeshes = new HashSet<Mesh>();
            var crownMats = new HashSet<Material>();
            var trunkMeshes = new HashSet<Mesh>();
            if (root != null)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Pine")
                    {
                        trees++;
                        var mf = t.GetComponent<MeshFilter>();
                        if (mf != null) trunkMeshes.Add(mf.sharedMesh);
                        capsules += t.GetComponents<CapsuleCollider>().Length;
                        meshColliders += t.GetComponents<MeshCollider>().Length;
                    }
                    else if (t.name == "Crown")
                    {
                        var mf = t.GetComponent<MeshFilter>();
                        var mr = t.GetComponent<MeshRenderer>();
                        if (mf != null) crownMeshes.Add(mf.sharedMesh);
                        if (mr != null) crownMats.Add(mr.sharedMaterial);
                    }
                }
            run.Check("2,000 trees stand in the level", trees == 2000, trees + " trees");
            run.Check("every crown is one Mesh and one material", crownMeshes.Count == 1 && crownMats.Count == 1, $"{crownMeshes.Count} meshes, {crownMats.Count} materials");
            run.Check("every trunk is one Mesh", trunkMeshes.Count == 1, trunkMeshes.Count + " meshes");
            run.Check("each tree collides as a capsule, no mesh cooked per tree", capsules == 2000 && meshColliders == 0, $"{capsules} capsules, {meshColliders} mesh colliders");

            run.Stage("a shot at a trunk", 240f);
            var trunk = new Vector3(0f, 1.5f, 8f);
            run.Check("a ray from the start's side meets the pine in front of it", RayHits(new Vector3(0f, 1.5f, 2f), trunk, "Pine", out string ray), ray);
            string effect = null;
            yield return run.Guard("the shot at the trunk", ShootAt(run, "trunk", trunk, e => effect = e));
            run.Check("the shot stops at the trunk: its impact plays there", effect != null, effect ?? "none near the trunk");

            run.Stage("pictures", 120f);
            yield return run.Picture("stand", new Vector3(0f, 1.7f, 0f), new Vector3(0f, 2.5f, 20f));
            run.Check("the stand is not black", run.LastPictureBrightness > 20f, $"brightness {run.LastPictureBrightness:F1}");
            yield return run.Picture("above", new Vector3(-30f, 35f, -20f), new Vector3(0f, 0f, 40f));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !TreesLevel.IsCurrent, 30f);
            run.Check("nothing of the level is left", Probe.Named("Pine").Count == 0 && Probe.Named(TreesLevel.Definition.Name).Count == 0);
        }
    }
}
