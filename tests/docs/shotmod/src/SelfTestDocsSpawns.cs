// Suite "docs-spawns": the game pictures of the spawn pages (level-items.md, level-enemies.md), in Rail Kit's level
// Range (items\spawns, tests\docs\make_docs_spawns.py): Yard with a shooting table, an AK-74 and its magazine on it,
// two steel targets before the walls, three Greydogs wandering the far corner, and a SoSec guard on patrol, both on
// the Friendly team so they keep to their ways for the pictures. Rail Kit adds the package for this suite's run only.
//   items_table   the table from behind and a little above, through the lens: the rifle and the magazine sharp, the
//                 targets out of focus beyond
//   enemies       the far corner from past the table, raised: the wanderers and the patrol at their work
// Left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsSpawns
    {
        internal const string Suite = "docs-spawns";
        const string AK74 = "extref://footlong.base/AK74", Magazine = "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd";
        internal static LevelPackage Levels;

        /// <summary>Rail Kit's level package of this suite, for its run only</summary>
        internal static void Register(TubeMod mod)
        {
            if (DocsCode.Suite() != Suite) return;
            var pack = mod.Items.LoadPackage(mod.Paths.InPlugin("items/spawns"));
            if (!pack.Status.IsAvailable) { mod.Log.Error("Rail Kit cannot read the level package spawns: " + pack.Status.Reason); return; }
            Levels = mod.Levels.AddPackage(pack);
        }

        static GameObject Placed(string id)
        {
            foreach (var r in Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsSortMode.None))
            {
                string got = null;
                try { got = r.ItemDef.RefId; } catch (System.Exception) { }
                if (got == id && r.gameObject.activeInHierarchy) return r.gameObject;
            }
            return null;
        }

        static int Enemies()
        {
            var ai = Singleton<AIManager>.I;
            return ai != null ? ai.sosigs.Count(s => s != null && !s.Dead) : 0;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (!run.Check("Rail Kit read the spawn level", Levels != null && Levels.Status.IsAvailable, Levels == null ? "no level package: is items\\spawns staged?" : Levels.Status.ToString())) yield break;
            var level = Levels.Level("Range");
            if (!run.Check("Range is listed", level != null && level.Status.IsAvailable, level == null ? "no level Range" : level.Status.ToString())) yield break;

            run.Stage("inside Range", 360f);
            yield return run.LoadLevel(level.ContentId, 300f);
            float t0 = Time.realtimeSinceStartup;
            while (!level.IsBuilt && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            if (!run.Check("Range is built", level.IsBuilt && level.FailReason == null, level.FailReason ?? "")) yield break;
            var player = Singleton<Player>.I;
            bool was = player != null && player.invincible;
            if (player != null) player.invincible = true;
            try
            {
                // the items settle, the enemies come and take to their ways
                yield return run.WaitGame(8f);
                var gun = Placed(AK74);
                var mag = Placed(Magazine);
                run.Check("the AK-74 and the magazine lie on the table", gun != null && mag != null && gun.transform.position.y > 0.8f && mag.transform.position.y > 0.8f,
                          $"{(gun != null ? gun.transform.position.ToString() : "no AK-74")}, {(mag != null ? mag.transform.position.ToString() : "no magazine")}");
                if (gun != null && mag != null)
                    yield return Docs.Frame(run, "items_table", new[] { gun, mag }, new Vector3(0f, 0f, -1f),
                        new Docs.Look { Elevation = 18f, WidthShare = 0.66f, Fov = 40f });
                run.Check("four enemies stand in the level", Enemies() >= 4, Enemies() + " living");
                // past the table and the VendO, raised: the walls, the steel, the wanderers, and the patrol
                var eye = new Vector3(2f, 3f, 1f);
                yield return run.Picture("enemies", eye, new Vector3(2.5f, 0.6f, 11f), 62f);
                Docs.Bright(run, "enemies");
            }
            finally { if (player != null) player.invincible = was; }
            yield return run.ReturnToHub();
        }
    }
}
