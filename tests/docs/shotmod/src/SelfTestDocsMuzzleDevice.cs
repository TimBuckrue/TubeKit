// Suite "docs-muzzledevice": the game picture of gun-muzzle-device-own.md. Rail Kit's MuzzleDevice as the Muzzle Device
// starter makes it (items\muzzledevice: a body of shapes on the game's MuzzleDevice_A2FlashHider) on the game's M4A1. The
// package is read only for this suite (Register). In the Indoor Range the rifle is spawned 1.2 m above the floor, held
// still, the flash hider put on through the game's own attaching, and the two pictured by Docs.Frame from the side. Left
// out of a release build.
using System;
using System.Collections;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsMuzzleDevice
    {
        internal const string Suite = "docs-muzzledevice", Device = "MuzzleDevice", Gun = "M4A1";
        static ItemPackage pack;

        /// <summary>the suite, and its package when this start of the game runs it, read in Awake</summary>
        internal static void Register(RailKitPlugin plugin)
        {
            plugin.Mod.SelfTest.Suite(Suite, Run, new SelfTestOptions { TimeLimitSeconds = 900f });
            if (DocsCode.Suite() != Suite) return;
            try
            {
                string dir = System.IO.Path.GetDirectoryName(plugin.Info.Location) ?? "";
                var p = plugin.Mod.Items.LoadPackage(System.IO.Path.Combine(dir, "items", "muzzledevice"));
                if (!p.Status.IsAvailable) { plugin.Mod.Log.Warning("Rail Kit cannot read its docs-muzzledevice package: " + p.Status.Reason); return; }
                pack = p;
                plugin.Mod.Vendo.AddPackage(p);
            }
            catch (Exception e) { plugin.Mod.Log.Warning("Rail Kit's docs-muzzledevice package: " + e.Message); }
        }

        static IEnumerator Run(SelfTestRun run)
        {
            var it = pack != null ? pack.Item(Device) : null;
            if (!run.Check("Rail Kit's flash hider is read", it != null, pack == null ? "items\\muzzledevice was not read" : pack.Status.ToString())) yield break;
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

            GameObject gun = null, dev = null;
            yield return run.Spawn(Docs.Base + Gun, at, g => gun = g);
            yield return run.Spawn(it.ContentId, at + fwd * 0.2f + Vector3.down * 0.3f, g => dev = g);
            if (!run.Check("the rifle and the flash hider are spawned", gun != null && dev != null)) yield break;
            run.Arms.Steady(gun);
            gun.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.Cross(Vector3.up, fwd), Vector3.up));
            yield return run.WaitGame(0.5f);
            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, dev, ok => on = ok);
            run.Check("the flash hider goes on the rifle's muzzle", on);
            yield return run.WaitGame(1f);
            run.Stage("the picture", 300f);
            yield return Docs.Frame(run, "muzzle_device_own", new[] { gun, dev }, -gun.transform.right, new Docs.Look { Elevation = 10f, WidthShare = 0.7f, MinShare = 0.3f });
        }
    }
}
