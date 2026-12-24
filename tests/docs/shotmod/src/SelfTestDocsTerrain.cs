// Suite "docs-levels-terrain": the game pictures of level-terrain.md, of Rail Kit's level Yard with the docs terrain
// (PageLevelTerrain.cs, state "terrain"). TubeKit for Unity exports it into items\yard_terrain with
// -executeMethod TubeKit.Unity.DevTests.LevelFixtures.DocsTerrainLevel. Rail Kit adds that package for this suite only,
// so the Hub's sandbox panel lists one Yard.
//   terrain_view   the terrain from the place the Unity shot level-terrain-scene looks from: its Scene view at pitch 25,
//                  yaw 20, on (0, 2, 20) at size 40, which Unity's 60 degree Scene camera sees from 69.3 m back
//   terrain_trees  the stand of pines from the yard at standing eye height
//   tint_off       the rock hill from the yard's edge, with no tint
// Suite "docs-levels-terrain-tint": the same level with Tint From Layers on, from items\yard_terrain_tint
// (LevelFixtures.DocsTerrainTintLevel).
//   tint_on        the rock hill from the same place as tint_off, tinted
// Left out of a release build.
using System.Collections;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsTerrain
    {
        internal static LevelPackage Levels;

        /// <summary>the Scene view of the Unity shot: [pitch, yaw] and the point and size of its levelFrame</summary>
        internal static readonly Vector3 ViewAngles = new Vector3(25f, 20f, 0f), ViewPoint = new Vector3(0f, 2f, 20f);
        internal const float ViewSize = 40f;

        internal static void Register(TubeMod mod)
        {
            string suite = DocsCode.Suite();
            string folder = suite == "docs-levels-terrain" ? "yard_terrain" : suite == "docs-levels-terrain-tint" ? "yard_terrain_tint" : null;
            if (folder == null) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/" + folder));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read the level package " + folder + ": " + pack.Status.Reason); return; }
            Levels = mod.Levels.AddPackage(pack);
        }

        public static IEnumerator Run(SelfTestRun run) => Shots(run, false);

        public static IEnumerator RunTint(SelfTestRun run) => Shots(run, true);

        /// <summary>where the tint pictures look from and to: the rock hill north-east of the yard</summary>
        static readonly Vector3 TintFrom = new Vector3(18f, 8f, 18f), TintAt = new Vector3(44f, 5f, 44f);

        static IEnumerator Shots(SelfTestRun run, bool tint)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read the terrain level", Levels != null && Levels.Status.IsAvailable && Levels.Skipped.Count == 0,
                           Levels == null ? "no level package: make items\\yard_terrain with LevelFixtures.DocsTerrainLevel" : Levels.Status + ", " + Levels.Skipped.Count + " left out")) yield break;
            var level = Levels.Level("Yard");
            if (!run.Check("Yard is listed", level != null && level.Status.IsAvailable)) yield break;

            run.Stage("inside Yard", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            float t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return run.WaitGame(2f);
            if (!run.Check("Yard is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "")) yield break;

            if (tint)
            {
                yield return run.Picture("tint_on", TintFrom, TintAt, 50f);
                Docs.Bright(run, "tint_on");
                yield return run.ReturnToHub();
                yield break;
            }

            // the Unity Scene view's camera: back from its point along its turn, by its size over tan(30 degrees)
            var rot = Quaternion.Euler(ViewAngles);
            float back = ViewSize / Mathf.Tan(30f * Mathf.Deg2Rad);
            var from = ViewPoint + rot * new Vector3(0f, 0f, -back);
            yield return run.Picture("terrain_view", from, ViewPoint, 60f);
            Docs.Bright(run, "terrain_view");

            var eye = new Vector3(-6f, 1.65f, -4f);
            yield return run.Picture("terrain_trees", eye, new Vector3(-32f, 3f, 0f), 60f);
            Docs.Bright(run, "terrain_trees");
            yield return run.Picture("tint_off", TintFrom, TintAt, 50f);
            Docs.Bright(run, "tint_off");
            yield return run.ReturnToHub();
        }
    }
}
