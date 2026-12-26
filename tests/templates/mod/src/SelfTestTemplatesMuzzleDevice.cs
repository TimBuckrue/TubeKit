// Suite "templates-muzzledevice": format 10's muzzle devices (items\muzzledevice), each against the game's own.
//   TestHider    on MuzzleDevice_A2FlashHider: the template's renderers off, its muzzle on the node Muzzle, its flash
//                suppression 0.9, and a rail of its own on the node TopRail among its sub mounts, which takes a game laser
//   TestCan      on Suppressor_Magma45: suppressed, its smoke suppression 0.5 and inaccuracy 0.3, its meshes per host off
//   TestAdapter  on MuzzleDevice_RailAdapter_TopNormal: its rail _RailTop moved to the node Top, and a rail of its own
// Then each on a game gun whose VendO lists its template: the gun lists the mod's device too, the device goes on its
// muzzle through the game's own attaching, and a shot leaves the gun with it on. This file is left out of a release
// build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class MuzzleDeviceSuite
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly string[] Ids = { "TestHider", "TestCan", "TestAdapter" };
        static readonly string[] Guns = { Kit.M4, Kit.G17, "M1911A1", "AKM", "SCARL" };
        const string Laser = "Laser_Nstar";

        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Inst | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var x = Find(t.GetChild(i), name); if (x != null) return x; }
            return null;
        }

        static bool Same(Transform a, Transform b) =>
            a != null && b != null && Vector3.Distance(a.position, b.position) < 0.001f && Quaternion.Angle(a.rotation, b.rotation) < 0.5f;

        static bool Read(SelfTestRun run)
        {
            var pkg = Kit.Plugin.MuzzleDevices;
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            run.Check("TubeKit makes muzzle devices on this game build", ItemFeatures.MuzzleDevices.IsAvailable, ItemFeatures.MuzzleDevices.ToString());
            return run.Check("the muzzle device package was read: its three items, nothing skipped",
                             pkg != null && pkg.Status.IsAvailable && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                             pkg == null ? "not loaded" : $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        static IEnumerator Spawn(SelfTestRun run, Place place, string id, float side, Action<GameObject> done)
        {
            GameObject g = null;
            yield return Kit.Spawn(run, id, place.Front(0.8f, side), place.Facing, x => g = x);
            run.Check(id + " spawned, a muzzle device", g != null && g.GetComponent<MuzzleDevice>() != null, g != null ? g.name : "nothing spawned");
            yield return run.WaitGame(0.3f);
            done(g);
        }

        static object Props(GameObject g) => F(g.GetComponent<MuzzleDevice>(), "muzzleProperties");

        static float Num(object o, string name) => F(o, name) is float x ? x : float.NaN;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // ---------------------------------------------------------------------------------------- each device
            run.Stage("the devices", 300f);
            GameObject hider = null, can = null, adapter = null;
            yield return Spawn(run, place, "TestHider", -0.3f, g => hider = g);
            yield return Spawn(run, place, "TestCan", 0f, g => can = g);
            yield return Spawn(run, place, "TestAdapter", 0.3f, g => adapter = g);
            if (hider != null)
            {
                var own = Find(hider.transform, "Body");
                var lit = hider.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && (own == null || !(r.transform == own || r.transform.IsChildOf(own)))).Select(r => r.name).ToList();
                run.Check("TestHider: the template's renderers are off, its own draw", lit.Count == 0, lit.Count == 0 ? "only its own" : string.Join(", ", lit));
                var muzzle = F(hider.GetComponent<MuzzleDevice>(), "muzzleTransform") as Transform;
                run.Check("TestHider: its muzzle is the node Muzzle", Same(muzzle, Find(hider.transform, "Muzzle")),
                          muzzle == null ? "no muzzle" : $"{Vector3.Distance(muzzle.position, Find(hider.transform, "Muzzle").position) * 1000f:F1} mm");
                run.Check("TestHider: its flash suppression is 0.9", Mathf.Abs(Num(Props(hider), "flashSuppression") - 0.9f) < 1e-5f, Num(Props(hider), "flashSuppression").ToString());
                var att = hider.GetComponent<Attachment>();
                var rail = hider.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(m => m.name == "_Mount TopRail");
                run.Check("TestHider: a rail of its own on TopRail, among its sub mounts", rail != null && att != null && att.SubMounts != null && att.SubMounts.Contains(rail),
                          rail == null ? "no rail" : $"{att?.SubMounts?.Length ?? 0} sub mounts");
            }
            if (can != null)
            {
                var pr = Props(can);
                run.Check("TestCan: suppressed, its smoke suppression 0.5 and inaccuracy 0.3", F(pr, "isSuppressed") is bool sup && sup
                          && Mathf.Abs(Num(pr, "smokeSuppression") - 0.5f) < 1e-5f && Mathf.Abs(Num(pr, "inaccuracyMOA") - 0.3f) < 1e-5f,
                          $"suppressed {F(pr, "isSuppressed")}, smoke {Num(pr, "smokeSuppression")}, inaccuracy {Num(pr, "inaccuracyMOA")}");
                var per = can.GetComponentsInChildren<AttachmentMountBasedMesh>(true);
                run.Check("TestCan: its meshes per host are off", per.All(m => !m.enabled), per.Length + " found");
            }
            if (adapter != null)
            {
                var top = adapter.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(m => m.name == "_RailTop");
                run.Check("TestAdapter: its rail _RailTop is on the node Top", Same(top != null ? top.transform : null, Find(adapter.transform, "Top")), top == null ? "no _RailTop" : "");
                run.Check("TestAdapter: a rail of its own on Side", adapter.GetComponentsInChildren<AttachmentMount>(true).Any(m => m.name == "_Mount Side"));
            }
            Kit.Remove(hider, can, adapter);
            yield return run.WaitGame(0.3f);

            // ---------------------------------------------------------------------------------------- a laser on its own rail
            run.Stage("a laser on TestHider's rail", 120f);
            GameObject h2 = null, laser = null;
            yield return Kit.Spawn(run, "TestHider", place.Front(0.8f, 0f), place.Facing, g => h2 = g);
            yield return Kit.Spawn(run, Laser, place.Front(0.8f, 0.3f), place.Facing, g => laser = g, false);
            var mount = h2 != null ? h2.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(m => m.name == "_Mount TopRail") : null;
            var la = laser != null ? laser.GetComponent<Attachment>() : null;
            if (run.Check("TestHider and a game laser spawned", mount != null && la != null))
            {
                string why = RailsSuite.PutOn(la, mount);
                run.Check("a game laser goes on TestHider's rail of its own", why == null, why ?? "");
            }
            Kit.Remove(h2, laser);
            yield return run.WaitGame(0.3f);

            // ---------------------------------------------------------------------------------------- on a game gun
            foreach (var (id, template) in new[] { ("TestHider", "MuzzleDevice_A2FlashHider"), ("TestCan", "Suppressor_Magma45"), ("TestAdapter", "MuzzleDevice_RailAdapter_TopNormal") })
                yield return OnGun(run, place, id, template);
        }

        /// <summary>the mod's device on a game gun whose VendO lists its template: listed too, on its muzzle, and a shot with it on</summary>
        static IEnumerator OnGun(SelfTestRun run, Place place, string id, string template)
        {
            run.Stage(id + " on a gun", 300f);
            string gunId = null;
            foreach (var g in Guns)
            {
                var list = run.Arms.MuzzleDevicesFor(g);
                if (list != null && list.Any(x => x.EndsWith("/" + template, StringComparison.Ordinal))) { gunId = g; break; }
            }
            if (gunId == null) { run.Log($"{id}: none of {string.Join(", ", Guns)} lists {template}, so it is not put on a gun here"); yield break; }
            var listed = run.Arms.MuzzleDevicesFor(gunId);
            run.Check($"{id}: {gunId}'s VendO lists it with {template}", listed != null && listed.Contains(Kit.Id(id)), listed == null ? "not read" : string.Join(", ", listed.Select(x => x.Substring(x.LastIndexOf('/') + 1))));
            string mag = run.Arms.MagazineFor(gunId), round = mag != null ? run.Arms.RoundFor(gunId) : null;
            GameObject gun = null, dev = null, m = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, id, place.Front(0.7f, 0.3f), place.Facing, g => dev = g, false);
            if (mag != null) yield return Kit.Spawn(run, mag, place.Front(0.7f, -0.3f), place.Facing, g => m = g, false);
            if (!run.Check($"{id}: {gunId} and the device spawned", gun != null && dev != null)) { Kit.Remove(gun, dev, m); yield break; }
            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, dev, ok => on = ok);
            run.Check($"{id}: goes on {gunId}'s muzzle through the game's own attaching", on, "the log says why when it does not");
            if (on && m != null && round != null)
            {
                bool ready = false;
                yield return Kit.Ready(run, id + " on " + gunId, gun, m, round, 3, false, ok => ready = ok);
                ShotReport r = null;
                if (ready) yield return run.Arms.Fire(gun, 1, x => r = x);
                run.Check($"{id}: {gunId} fires a shot with it on", r != null && r.ShotsFired == 1, r?.ToString() ?? "the gun was not made ready");
                yield return Kit.Picture(run, id + "_on_" + gunId, gun);
            }
            Kit.Remove(gun, dev, m);
            yield return run.WaitGame(0.3f);
        }
    }
}
