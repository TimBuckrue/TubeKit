// Suite "docs-melee": the game picture of item-knife.md. Rail Kit's Knife as the Knife starter makes it (items\melee: a
// handle and a blade of shapes on the game's KitchenKnife, the blade on the template's blade). The package is read only
// for this suite (Register). In the Indoor Range the knife is spawned 1.2 m above the floor, held still, its blade
// checked, and pictured by Docs.Frame from its side. Left out of a release build.
using System;
using System.Collections;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsMelee
    {
        internal const string Suite = "docs-melee", Knife = "Knife";
        static ItemPackage pack;

        /// <summary>the suite, and its package when this start of the game runs it, read in Awake</summary>
        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            if (DocsCode.Suite() != Suite) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                var p = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", "melee"));
                if (!p.Status.IsAvailable) { plugin.Mod.Log.Warning("Rail Kit cannot read its docs-melee package: " + p.Status.Reason); return; }
                pack = p;
                plugin.Mod.Vendo.AddPackage(p);
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's docs-melee package: " + e.Message); }
        }

        static IEnumerator Run(SelfTestRun run)
        {
            var it = pack != null ? pack.Item(Knife) : null;
            if (!run.Check("Rail Kit's knife is read", it != null, pack == null ? "items\\melee was not read" : pack.Status.ToString())) yield break;
            run.Stage("loading the Indoor Range", 480f);
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            var p = Singleton<Player>.I;
            var head = p != null ? p.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            var hp = head != null ? head.position : Vector3.up * 1.6f;
            float floor = Docs.FloorUnder(hp + fwd * 0.6f) ?? hp.y;
            var at = new Vector3(hp.x, floor + 1.2f, hp.z) + fwd * 0.6f;

            GameObject knife = null;
            yield return run.Spawn(it.ContentId, at, g => knife = g);
            if (!run.Check("the knife is spawned", knife != null)) yield break;
            run.Arms.Steady(knife);
            knife.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up));
            yield return run.WaitGame(0.5f);
            var blades = run.Arms.Blades(knife);
            run.Check("the knife is a melee weapon with its blade", blades != null && blades.Count == 1, blades == null ? "not a melee weapon" : blades.Count + " blades");
            run.Stage("the picture", 300f);
            yield return Docs.Frame(run, "melee_knife", new[] { knife }, -knife.transform.right, new Docs.Look { Elevation = 12f, WidthShare = 0.7f, MinShare = 0.3f });
        }
    }
}
