// Suite "docs-muzzle": the game picture of gun-muzzle-devices.md. Rail Kit's pistol as that page leaves it (items\muzzle,
// ID ThreadedPistol beside the main package's Pistol: the Pistol starter's shapes on the G17Gen3, whose muzzle takes its
// template's narrow thread and the large pistol thread, with a thread protector that hides while something is on the
// muzzle) with the game's Magma 45 suppressor screwed on. The package is
// read only for this suite (Register). In the Indoor Range the pistol is spawned 1.2 m above the floor, held still, the
// suppressor put on through the game's own attaching, the protector checked hidden, and the two pictured by Docs.Frame.
// Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsMuzzle
    {
        internal const string Suite = "docs-muzzle", Gun = "ThreadedPistol", Suppressor = "Suppressor_Magma45", Protector = "Protector";
        static ItemPackage pack;

        /// <summary>the suite, and its package when this start of the game runs it, read in Awake</summary>
        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            if (DocsCode.Suite() != Suite) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                var p = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", "muzzle"));
                if (!p.Status.IsAvailable) { plugin.Mod.Log.Warning("Rail Kit cannot read its docs-muzzle package: " + p.Status.Reason); return; }
                pack = p;
                plugin.Mod.Vendo.AddPackage(p);
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's docs-muzzle package: " + e.Message); }
        }

        static IEnumerator Run(SelfTestRun run)
        {
            var it = pack != null ? pack.Item(Gun) : null;
            if (!run.Check("Rail Kit's threaded pistol is read", it != null, pack == null ? "items\\muzzle was not read" : pack.Status.ToString())) yield break;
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

            GameObject gun = null, sup = null;
            yield return run.Spawn(it.ContentId, at, g => gun = g);
            yield return run.Spawn(Docs.Base + Suppressor, at + fwd * 0.2f + Vector3.down * 0.3f, g => sup = g);
            if (!run.Check("the pistol and the suppressor are spawned", gun != null && sup != null)) yield break;
            run.Arms.Steady(gun);
            gun.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up));
            yield return run.WaitGame(0.5f);
            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, sup, ok => on = ok);
            run.Check("the suppressor goes on the pistol's muzzle", on);
            yield return run.WaitGame(1f);
            var node = gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == Protector);
            var rs = node != null ? node.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            run.Check("the thread protector is hidden with the suppressor on", rs.Length > 0 && rs.All(r => r.forceRenderingOff || !r.enabled),
                      node == null ? "no node Protector" : rs.Length + " renderers");
            run.Stage("the picture", 300f);
            yield return Docs.Frame(run, "muzzle_suppressor", new[] { gun, sup }, -gun.transform.right, new Docs.Look { Elevation = 10f, WidthShare = 0.7f, MinShare = 0.3f });
        }
    }
}
