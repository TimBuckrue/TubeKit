// The muzzle suites. The game's classes are named here only to look at what TubeKit made. This file is left out of a
// release build.
//
// "muzzle-unknowns" prints what the design did not know, as UNKNOWN lines of the log, and checks what TubeKit relies on:
//   1. the trigger colliders of the game's muzzle mounts on seven guns (kind, center, size, and direction in the
//      mount's frame), beside the capsule TubeKit builds
//   2. that a mount TubeKit built or changed before the gun woke is the barrel's own: the barrel subscribed to its
//      attachments (Barrel.Init), took its place against the muzzle (MountRelativeTransform), and the bolt subscribed
//      to the barrel's muzzle changes (CyclicBolt.Init)
//   3. each game muzzle mount type's affixment style against the probe's table, each muzzle device's definition's
//      mount types, and whether the templates without a muzzle mount can be suppressed by their own data
//
// "muzzle": MuzzleNarrowPistol (a mount built on the HPoint380, the narrow thread), MuzzleTwoPistol (the G17Gen3's
// mount with the AK thread added), and MuzzleNonePistol (the G17Gen3's mount with no type), each against the game's
// G17Gen3 and MuzzleControlPistol (the G17Gen3 with nothing of format 8) as controls. For each: the mount as built,
// the VendO's list of its muzzle devices, a game muzzle device of a chosen type put on through the game's own attaching
// and taken off again, the shot leaving from the device's muzzle with the device taking part in it, a device of a type
// that was not chosen refused, pictures of the bare muzzle and of the device on, then a level change and a vault save
// and load with a device on.
//
// "muzzle-covers": the thread protector and the ring of MuzzleNarrowPistol (a mount TubeKit built) and the protector of
// MuzzleCoverPistol (its template's own mount, no muzzleMounts): drawn with nothing on, hidden with a device on, hidden
// with a suppressor on the flash hider on the muzzle, drawn again when it all comes off, right after a level change and
// after a vault load with a device on, and the ring the other way round. A picture of each state.
//
// "muzzle-control": the mod reads no package. The game's G17Gen3 and HPoint380 have their own muzzle mounts as the
// game made them, and no mount of TubeKit's is anywhere.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitMuzzleTest
{
    internal static class UnknownsSuite
    {
        static readonly string[] WithMounts = { "G17Gen3", "M4A1", "AKM", "SCARH", "M24A1", "Model37", "USAS12" };
        static readonly string[] WithoutMounts = { "HPoint380", "PythonRevolver", "SterlingMk4", "Vz61Skorpion", "Mosin9130" };
        static readonly string[] Threads = { "MuzzleThreaded_Narrow", "MuzzleThreaded_Medium", "MuzzleThreaded_LargePistol", "MountType_AKMuzzleThread",
                                             "MountType_AK74MuzzleThread", "MuzzleThreaded_Shotgun_12Gauge", "MuzzleThreaded_Shotgun_20Gauge" };
        static readonly string[] Points = { "MountType_QDMuzzle_M16Birdcage", "MountType_QDMuzzle_51T", "MountType_QDMuzzle_KM4QD", "MountType_QDMuzzle_SFQD",
                                            "MountType_QDMuzzle_P90FlashHider", "MountType_P90MuzzleAdapter" };
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static string V(Vector3 v) => $"({v.x:F4}, {v.y:F4}, {v.z:F4})";

        static string Collider(Collider c, Transform mount)
        {
            string s = $"{c.GetType().Name} trigger {c.isTrigger} on {(c.transform == mount ? "the mount" : c.name)} scale {V(c.transform.lossyScale)}";
            if (c is CapsuleCollider k) s += $" center {V(k.center)} radius {k.radius:F4} height {k.height:F4} direction {(k.direction == 0 ? "x" : k.direction == 1 ? "y" : "z")}";
            else if (c is SphereCollider sp) s += $" center {V(sp.center)} radius {sp.radius:F4}";
            else if (c is BoxCollider bx) s += $" center {V(bx.center)} size {V(bx.size)}";
            return s;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // ---- 1. the game's muzzle mount triggers
            run.Stage("the game's muzzle mount triggers", 400f);
            foreach (var id in WithMounts)
            {
                GameObject g = null;
                yield return Kit.Spawn(run, id, place.Front(0.9f), place.Facing, x => g = x);
                var m = Kit.MuzzleMount(g);
                if (m == null) { run.Log($"UNKNOWN trigger {id}: {(g == null ? "did not spawn" : "no muzzle mount")}"); Kit.Remove(g); continue; }
                foreach (var c in m.triggerColliders ?? new Collider[0])
                    if (c != null) run.Log($"UNKNOWN trigger {id}: {Collider(c, m.transform)}, layer {LayerMask.LayerToName(c.gameObject.layer)}");
                foreach (var s in m.Mounts) run.Log($"UNKNOWN trigger {id}:   mount {Kit.Describe(s)}");
                Kit.Remove(g);
                yield return run.WaitGame(0.2f);
            }

            // ---- 2. the barrel learns of the mount TubeKit built or changed
            foreach (var id in new[] { "MuzzleNarrowPistol", "MuzzleTwoPistol" })
            {
                run.Stage(id + ": the barrel's own mount", 200f);
                GameObject g = null;
                yield return Kit.Spawn(run, id, place.Front(0.9f), place.Facing, x => g = x);
                var b = Kit.Barrel(g);
                var m = b?.muzzleAttachmentMount;
                if (!run.Check(id + ": spawned with a muzzle mount", m != null, g == null ? "did not spawn" : "no muzzle mount")) { Kit.Remove(g); continue; }
                foreach (var c in m.triggerColliders ?? new Collider[0])
                    if (c != null) run.Log($"UNKNOWN trigger {id}: {Collider(c, m.transform)}, layer {LayerMask.LayerToName(c.gameObject.layer)}");
                var added = m.OnAttachmentAdded?.GetInvocationList() ?? new Delegate[0];
                var removed = m.OnAttachmentRemoved?.GetInvocationList() ?? new Delegate[0];
                bool byBarrel(Delegate d, string method) => ReferenceEquals(d.Target, b) && d.Method.Name == method;
                run.Log($"UNKNOWN subscription {id}: added by {string.Join(", ", added.Select(d => (d.Target?.GetType().Name ?? "static") + "." + d.Method.Name).ToArray())}; "
                        + $"removed by {string.Join(", ", removed.Select(d => (d.Target?.GetType().Name ?? "static") + "." + d.Method.Name).ToArray())}");
                run.Check(id + ": the barrel listens to its muzzle mount's attachments, as on a game gun (Barrel.Init)",
                          added.Any(d => byBarrel(d, "OnMuzzleAttachmentAdded")) && removed.Any(d => byBarrel(d, "OnMuzzleAttachmentRemoved")),
                          $"{added.Length} and {removed.Length} listener(s)");
                var rel = b.MountRelativeTransform;
                var want = b.muzzle.InverseTransformPoint(m.transform.position);
                run.Check(id + ": the barrel took the mount's place against the muzzle when it woke", (rel.position - want).magnitude < 0.0005f,
                          $"{V(rel.position)}, the mount is at {V(want)}");
                run.Check(id + ": the bolt listens to the barrel's muzzle changes (CyclicBolt.Init)", b.OnMuzzleAttachmentsUpdated != null,
                          b.OnMuzzleAttachmentsUpdated == null ? "nobody" : string.Join(", ", b.OnMuzzleAttachmentsUpdated.GetInvocationList().Select(d => d.Method.Name).ToArray()));
                run.Log($"UNKNOWN mount {id}: {m.name} under {(m.transform.parent != null ? m.transform.parent.name : "nothing")}, dynamic {m.dynamic}, "
                        + string.Join("; ", m.Mounts.Select(Kit.Describe).ToArray()) + $", canBeSuppressed {b.canBeSuppressed}");
                Kit.Remove(g);
                yield return run.WaitGame(0.2f);
            }

            // ---- 3. the types, the devices' definitions, and the templates without a mount
            run.Stage("the muzzle mount types and the muzzle devices' definitions", 120f);
            var types = new List<MountTypeDef>();
            try { types = ContentLoadManager.GetAssetsOfType<MountTypeDef>().Where(t => t != null).ToList(); } catch (Exception e) { run.Log("the mount types: " + e.Message); }
            int agree = 0, known = 0;
            foreach (var t in types)
            {
                string id = t.RefId.RefId ?? t.name, tail = id.Substring(id.LastIndexOf('/') + 1);
                string table = Array.IndexOf(Threads, tail) >= 0 ? "Threaded" : Array.IndexOf(Points, tail) >= 0 ? "Standard" : null;
                string style = null;
                try { style = t.AffixmentStyle.ToString(); } catch (Exception e) { style = "(" + e.GetType().Name + ")"; }
                run.Log($"UNKNOWN type {id}: shown {t.DisplayName}, affixment style {style}{(table != null ? ", the probe's table " + table : "")}");
                if (table != null) { known++; if (style == table) agree++; }
            }
            run.Log($"UNKNOWN types: {agree} of the {known} muzzle mount types of the table have the affixment style the table gives them");
            List<ItemDef> items = new List<ItemDef>();
            try { items = ContentLoadManager.GetAssetsOfType<ItemDef>().Where(d => d != null && d.HasProperty<ItemMuzzleDeviceDef>()).ToList(); } catch (Exception e) { run.Log("the items: " + e.Message); }
            var field = typeof(ItemAttachmentDef).GetField("_mountTypes", Any);
            foreach (var d in items)
            {
                string list = "(no attachment definition)";
                if (d.TryGetProperty<ItemAttachmentDef>(out var ad) && ad != null && field != null && field.GetValue(ad) is ExternalReference<MountTypeDef>[] refs)
                    list = string.Join(", ", refs.Select(r => r.RefId ?? "").ToArray());
                run.Log($"UNKNOWN device {d.RefId.RefId}: its definition's mount types {list}");
            }
            run.Stage("the templates without a muzzle mount", 300f);
            foreach (var id in WithoutMounts)
            {
                GameObject g = null;
                yield return Kit.Spawn(run, id, place.Front(0.9f), place.Facing, x => g = x);
                var bs = g != null ? g.GetComponent<FirearmBase>()?.GetBarrels() : null;
                run.Log($"UNKNOWN suppressed {id}: " + (bs == null ? "no barrels" : string.Join("; ", bs.Select((b, i) => $"barrel {i}: canBeSuppressed {b.canBeSuppressed}, hasDefaultMuzzle {b.hasDefaultMuzzle}, muzzle {(b.muzzle != null ? b.muzzle.name : "none")}, mount {(b.muzzleAttachmentMount != null ? b.muzzleAttachmentMount.name : "none")}").ToArray())));
                Kit.Remove(g);
                yield return run.WaitGame(0.2f);
            }
        }
    }

    internal static class MuzzleSuite
    {
        /// <summary>a gun's muzzle mount as built: its object, its types, its trigger, and where it sits</summary>
        static void MountAsBuilt(SelfTestRun run, string label, GameObject gun, string[] types, bool built)
        {
            var b = Kit.Barrel(gun);
            var m = b?.muzzleAttachmentMount;
            if (!run.Check(label + ": a muzzle mount", m != null, b == null ? "no barrel" : "none")) return;
            var have = Kit.Types(m);
            run.Check(label + ": its mount types are " + (types.Length == 0 ? "none" : string.Join(", ", types)), have.OrderBy(x => x).SequenceEqual(types.OrderBy(x => x)),
                      have.Count == 0 ? "none" : string.Join(", ", have.ToArray()));
            run.Log(label + ": " + string.Join("; ", m.Mounts.Select(Kit.Describe).ToArray()));
            foreach (var s in m.Mounts)
                if (s.IsThreaded)
                    run.Check($"{label}: the thread {Kit.Describe(s)} has three turns along +z", s.ThreadAxis == Vector3.forward && s.ThreadLength > 0f && Mathf.Abs(s.ThreadPitch * 3f - s.ThreadLength) < 0.01f);
            if (built)
            {
                run.Check(label + ": the mount is TubeKit's, at the muzzle, pointing its way", m.name == Kit.BuiltName && (m.transform.position - b.muzzle.position).magnitude < 0.0005f
                          && Quaternion.Angle(m.transform.rotation, b.muzzle.rotation) < 0.1f, $"{m.name}, {(m.transform.position - b.muzzle.position).magnitude * 1000f:F2} mm from the muzzle");
                var sor = gun.GetComponent<SerializableObjectRoot>();
                run.Check(label + ": the mount is listed in the gun's save component", sor != null && sor.Components.Any(e => e.Id == Kit.BuiltSaveId && e.Target == m));
                var body = gun.GetComponent<VirtualRigidbody>();
                run.Check(label + ": the mount is in the gun's body's mounts", body != null && m.virtualRigidbody == body && body.attachmentMounts.Contains(m));
            }
            var on = (m.triggerColliders ?? new Collider[0]).Where(c => c != null && c.enabled && c.isTrigger && c.attachedRigidbody != null).ToList();
            run.Check(label + (types.Length == 0 ? ": its triggers are off, so no device held to it finds it" : ": a trigger a device held to the muzzle finds"),
                      types.Length == 0 ? on.Count == 0 : on.Count > 0, on.Count + " trigger(s) on");
        }

        /// <summary>the VendO's muzzle devices of the gun hold each wanted one and none of the unwanted ones</summary>
        static void Vendo(SelfTestRun run, string label, string gunId, string[] want, string[] not)
        {
            var list = run.Arms.MuzzleDevicesFor(Kit.Id(gunId));
            if (!run.Check(label + ": the VendO's muzzle devices of it can be read", list != null)) return;
            var tails = list.Select(x => x.Substring(x.LastIndexOf('/') + 1)).ToList();
            run.Check(label + ": the VendO lists " + (want.Length == 0 ? "no muzzle device" : string.Join(", ", want)) + (not.Length > 0 ? " and not " + string.Join(", ", not) : ""),
                      want.All(tails.Contains) && !not.Any(tails.Contains) && (want.Length > 0 || tails.Count == 0), tails.Count == 0 ? "none" : string.Join(", ", tails.ToArray()));
        }

        /// <summary>a device of a chosen type on through the game's own attaching, the shot from its muzzle, and off again</summary>
        static IEnumerator OnAndOff(SelfTestRun run, Place place, string label, string gunId, string template, string device, bool fire, string picture)
        {
            run.Stage(label + ": " + device + " on and off", 400f);
            GameObject gun = null, d = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, device, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => d = x, false);
            if (!run.Check(label + ": the gun and " + device + " spawned", gun != null && d != null)) { Kit.Remove(gun, d); yield break; }
            yield return run.WaitGame(0.3f);
            if (picture != null) yield return Kit.Picture(run, picture + "_bare", gun);
            var mount = Kit.MuzzleMount(gun);
            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, d, ok => on = ok);
            if (run.Check($"{label}: {device} goes on its muzzle as a hand puts it on, and is screwed home", on, on ? "on" : "the log says why"))
            {
                yield return run.WaitGame(0.3f);
                Kit.DeviceIsTheMuzzle(run, label + " with " + device, gun, d);
                if (picture != null) yield return Kit.Picture(run, picture + "_" + device, gun);
                if (fire) yield return Kit.FireOnce(run, place, label + " with " + device, gun, template, d);
                var datt = Kit.AttachmentOf(d);
                bool wasOn = datt != null && datt.Attached;
                bool off = Kit.TakeOff(run, d, mount);
                yield return run.WaitGame(0.3f);
                run.Check($"{label}: {device} comes off", off, Kit.OffDetail(d, wasOn));
                Kit.BareMuzzle(run, label, gun);
            }
            Kit.Remove(gun, d);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>a device of a type that was not chosen: the mount does not take it, and it does not go on</summary>
        static IEnumerator Refused(SelfTestRun run, Place place, string label, string gunId, string device)
        {
            run.Stage(label + ": " + device + " refused", 200f);
            GameObject gun = null, d = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, device, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => d = x, false);
            if (!run.Check(label + ": the gun and " + device + " spawned", gun != null && d != null)) { Kit.Remove(gun, d); yield break; }
            yield return run.WaitGame(0.3f);
            var mount = Kit.MuzzleMount(gun);
            bool takes = Kit.Takes(mount, d);
            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, d, ok => on = ok);
            var att = Kit.AttachmentOf(d);
            run.Check($"{label}: {device}, of a type it does not take, does not go on", !takes && !on && att != null && !att.Attached,
                      $"the mount takes it {takes}, on {on}, attached {(att != null && att.Attached)}");
            Kit.Remove(gun, d);
            yield return run.WaitGame(0.3f);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // ---- the controls: the game's G17Gen3 and the G17Gen3 with nothing of format 8
            run.Stage("the controls as built", 200f);
            foreach (var id in new[] { "G17Gen3", "MuzzleControlPistol" })
            {
                GameObject g = null;
                yield return Kit.Spawn(run, id, place.Front(0.9f), place.Facing, x => g = x);
                if (run.Check("control " + id + ": spawned", g != null)) MountAsBuilt(run, "control " + id, g, new[] { Kit.Narrow }, false);
                Kit.Remove(g);
                yield return run.WaitGame(0.3f);
            }
            Vendo(run, "control G17Gen3", "G17Gen3", new[] { Kit.Magma }, new string[0]);
            Vendo(run, "control MuzzleControlPistol", "MuzzleControlPistol", new[] { Kit.Magma }, new string[0]);
            yield return OnAndOff(run, place, "control G17Gen3", "G17Gen3", "G17Gen3", Kit.Magma, true, "control_G17Gen3");
            yield return OnAndOff(run, place, "control MuzzleControlPistol", "MuzzleControlPistol", "G17Gen3", Kit.Magma, true, "control_MuzzleControlPistol");
            yield return Refused(run, place, "control G17Gen3", "G17Gen3", Kit.Pbs1);

            // ---- a mount built on a template without one: the narrow thread
            run.Stage("MuzzleNarrowPistol as built", 200f);
            GameObject n = null;
            yield return Kit.Spawn(run, "MuzzleNarrowPistol", place.Front(0.9f), place.Facing, x => n = x);
            if (run.Check("MuzzleNarrowPistol: spawned", n != null))
            {
                MountAsBuilt(run, "MuzzleNarrowPistol", n, new[] { Kit.Narrow }, true);
                var node = n.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Muzzle");
                var b = Kit.Barrel(n);
                run.Check("MuzzleNarrowPistol: the Muzzle point placed the muzzle and its mount", node != null && b != null && (b.muzzle.position - node.position).magnitude < 0.0005f
                          && (b.muzzleAttachmentMount.transform.position - node.position).magnitude < 0.0005f);
                run.Check("MuzzleNarrowPistol: its barrel can be suppressed", b != null && b.canBeSuppressed);
            }
            Kit.Remove(n);
            yield return run.WaitGame(0.3f);
            Vendo(run, "MuzzleNarrowPistol", "MuzzleNarrowPistol", new[] { Kit.Magma }, new[] { Kit.Pbs1 });
            yield return OnAndOff(run, place, "MuzzleNarrowPistol", "MuzzleNarrowPistol", "HPoint380", Kit.Magma, true, "MuzzleNarrowPistol");
            yield return Refused(run, place, "MuzzleNarrowPistol", "MuzzleNarrowPistol", Kit.Pbs1);

            // ---- the template's mount with a second type
            run.Stage("MuzzleTwoPistol as built", 200f);
            GameObject two = null;
            yield return Kit.Spawn(run, "MuzzleTwoPistol", place.Front(0.9f), place.Facing, x => two = x);
            if (run.Check("MuzzleTwoPistol: spawned", two != null)) MountAsBuilt(run, "MuzzleTwoPistol", two, new[] { Kit.Narrow, Kit.AkThread }, false);
            Kit.Remove(two);
            yield return run.WaitGame(0.3f);
            Vendo(run, "MuzzleTwoPistol", "MuzzleTwoPistol", new[] { Kit.Magma }, new[] { Kit.Choke12 });
            yield return OnAndOff(run, place, "MuzzleTwoPistol", "MuzzleTwoPistol", "G17Gen3", Kit.Magma, true, "MuzzleTwoPistol");
            // the AK thread's suppressor is narrower than a 9 mm bullet: on and off, never fired
            yield return OnAndOff(run, place, "MuzzleTwoPistol", "MuzzleTwoPistol", "G17Gen3", Kit.Pbs1, false, "MuzzleTwoPistol");
            yield return Refused(run, place, "MuzzleTwoPistol", "MuzzleTwoPistol", Kit.Choke12);

            // ---- no muzzle device at all
            run.Stage("MuzzleNonePistol as built", 200f);
            GameObject none = null;
            yield return Kit.Spawn(run, "MuzzleNonePistol", place.Front(0.9f), place.Facing, x => none = x);
            if (run.Check("MuzzleNonePistol: spawned", none != null))
            {
                MountAsBuilt(run, "MuzzleNonePistol", none, new string[0], false);
                yield return Kit.Picture(run, "MuzzleNonePistol_bare", none);
            }
            Kit.Remove(none);
            yield return run.WaitGame(0.3f);
            Vendo(run, "MuzzleNonePistol", "MuzzleNonePistol", new string[0], new[] { Kit.Magma });
            yield return Refused(run, place, "MuzzleNonePistol", "MuzzleNonePistol", Kit.Magma);
            yield return Refused(run, place, "MuzzleNonePistol", "MuzzleNonePistol", Kit.FlashHider);

            // ---- a level change: the built mount again, a device on, the shot from its muzzle
            run.Stage("a level change", 900f);
            run.ClearEverything();
            yield return Kit.Reload(run);
            place = Place.Now();
            yield return OnAndOff(run, place, "MuzzleNarrowPistol after the level change", "MuzzleNarrowPistol", "HPoint380", Kit.Magma, true, null);
            yield return Refused(run, place, "MuzzleNonePistol after the level change", "MuzzleNonePistol", Kit.Magma);

            // ---- a vault save and load with the device on the built mount
            run.Stage("a vault save and load", 400f);
            GameObject s = null, sd = null;
            yield return Kit.Spawn(run, "MuzzleNarrowPistol", place.Front(0.9f), place.Facing, x => s = x);
            yield return Kit.Spawn(run, Kit.Magma, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => sd = x, false);
            bool put = false;
            if (s != null && sd != null) yield return run.Arms.AttachToMuzzle(s, sd, ok => put = ok);
            if (run.Check("save: MuzzleNarrowPistol with " + Kit.Magma + " on is set up", put))
            {
                GameObject[] got = null;
                yield return Kit.SaveAndLoad(run, place, "MuzzleNarrowPistol with " + Kit.Magma, s, x => got = x);
                var gun = got?.FirstOrDefault(g => g != null && g.GetComponent<FirearmBase>() != null);
                var dev = got?.FirstOrDefault(g => g != null && Kit.DeviceOf(g) != null);
                var mount = Kit.MuzzleMount(gun);
                var att = Kit.AttachmentOf(dev);
                run.Check("load: MuzzleNarrowPistol is back with " + Kit.Magma + " on its built muzzle mount",
                          mount != null && mount.name == Kit.BuiltName && att != null && att.Attached && att.AttachedMount == mount,
                          gun == null ? "no gun came back" : dev == null ? "no device came back" : $"mount {(mount != null ? mount.name : "none")}, the device on {(att != null && att.AttachedMount != null ? att.AttachedMount.name : "nothing")}");
                if (gun != null && dev != null)
                {
                    Kit.DeviceIsTheMuzzle(run, "load: MuzzleNarrowPistol with " + Kit.Magma, gun, dev);
                    yield return Kit.Picture(run, "MuzzleNarrowPistol_loaded", gun);
                }
            }
            run.ClearEverything();
            yield return run.WaitGame(0.5f);
        }
    }

    internal static class CoversSuite
    {
        /// <summary>a gun's covers through every state: nothing on, a flash hider on, a suppressor on the flash hider, all off</summary>
        static IEnumerator States(SelfTestRun run, Place place, string gunId, bool ring)
        {
            run.Stage(gunId + ": its covers", 500f);
            GameObject gun = null, fh = null, sup = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Kit.FlashHider, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => fh = x, false);
            yield return Kit.Spawn(run, Kit.QdSuppressor, place.Front(0.7f, -0.3f, -0.35f), place.Facing, x => sup = x, false);
            if (!run.Check(gunId + ": the gun, the flash hider, and the suppressor spawned", gun != null && fh != null && sup != null)) { Kit.Remove(gun, fh, sup); yield break; }
            yield return run.WaitGame(0.3f);
            var mount = Kit.MuzzleMount(gun);

            Kit.Cover(run, gunId + " with nothing on", gun, "Protector", true);
            if (ring) Kit.Cover(run, gunId + " with nothing on", gun, "Threads", false);
            yield return Kit.Picture(run, gunId + "_cover_nothing", gun);

            bool on = false;
            yield return run.Arms.AttachToMuzzle(gun, fh, ok => on = ok);
            if (run.Check(gunId + ": the flash hider goes on its muzzle", on))
            {
                yield return run.WaitGame(0.2f);
                Kit.Cover(run, gunId + " with the flash hider on", gun, "Protector", false);
                if (ring) Kit.Cover(run, gunId + " with the flash hider on", gun, "Threads", true);
                yield return Kit.Picture(run, gunId + "_cover_flashhider", gun);

                var fhAtt = Kit.AttachmentOf(fh);
                var qd = fhAtt != null ? fhAtt.SubMounts.FirstOrDefault(m => Kit.Takes(m, sup)) : null;
                string why = qd == null ? "no mount of the flash hider takes " + Kit.QdSuppressor : Kit.PutOn(Kit.AttachmentOf(sup), qd);
                if (run.Check(gunId + ": the suppressor goes on the flash hider", why == null, why ?? "on " + qd.name))
                {
                    yield return run.WaitGame(0.2f);
                    run.Check(gunId + ": the muzzle mount still holds the flash hider, and only it", mount.MountedAttachments.Count == 1 && mount.MountedAttachments[0] == fhAtt);
                    Kit.Cover(run, gunId + " with the suppressor on the flash hider", gun, "Protector", false);
                    if (ring) Kit.Cover(run, gunId + " with the suppressor on the flash hider", gun, "Threads", true);
                    yield return Kit.Picture(run, gunId + "_cover_suppressor", gun);
                    run.Check(gunId + ": the suppressor comes off the flash hider", Kit.TakeOff(run, sup, qd));
                    yield return run.WaitGame(0.2f);
                    Kit.Cover(run, gunId + " with the suppressor off and the flash hider on", gun, "Protector", false);
                }
                run.Check(gunId + ": the flash hider comes off", Kit.TakeOff(run, fh, mount));
                yield return run.WaitGame(0.2f);
                Kit.Cover(run, gunId + " with everything off", gun, "Protector", true);
                if (ring) Kit.Cover(run, gunId + " with everything off", gun, "Threads", false);
                yield return Kit.Picture(run, gunId + "_cover_off", gun);
            }
            Kit.Remove(gun, fh, sup);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>a gun spawned with a device put straight on: the covers right from the first frame after</summary>
        static IEnumerator WithDevice(SelfTestRun run, Place place, string label, string gunId, bool ring)
        {
            GameObject gun = null, d = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Kit.Magma, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => d = x, false);
            bool on = false;
            if (gun != null && d != null) yield return run.Arms.AttachToMuzzle(gun, d, ok => on = ok);
            if (run.Check(label + ": " + Kit.Magma + " goes on", on))
            {
                Kit.Cover(run, label + " with " + Kit.Magma + " on", gun, "Protector", false);
                if (ring) Kit.Cover(run, label + " with " + Kit.Magma + " on", gun, "Threads", true);
                yield return Kit.Picture(run, Safe(label) + "_on", gun);
            }
            Kit.Remove(gun, d);
            yield return run.WaitGame(0.3f);
        }

        static string Safe(string s) => System.Text.RegularExpressions.Regex.Replace(s, "[^A-Za-z0-9]+", "_").Trim('_');

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // the control: the game's G17Gen3 draws its own muzzle as the game does, and the control pistol has no cover
            run.Stage("the controls", 120f);
            GameObject c = null;
            yield return Kit.Spawn(run, "MuzzleControlPistol", place.Front(0.9f), place.Facing, x => c = x);
            run.Check("control MuzzleControlPistol: no mount cover on it", c != null && Kit.Drawn(c, "Protector") == null);
            Kit.Remove(c);
            yield return run.WaitGame(0.3f);

            yield return States(run, place, "MuzzleNarrowPistol", true);
            yield return States(run, place, "MuzzleCoverPistol", false);

            run.Stage("a level change with a device on", 900f);
            run.ClearEverything();
            yield return Kit.Reload(run);
            place = Place.Now();
            yield return WithDevice(run, place, "MuzzleNarrowPistol after the level change", "MuzzleNarrowPistol", true);
            yield return WithDevice(run, place, "MuzzleCoverPistol after the level change", "MuzzleCoverPistol", false);
            GameObject bare = null;
            yield return Kit.Spawn(run, "MuzzleNarrowPistol", place.Front(0.9f), place.Facing, x => bare = x);
            Kit.Cover(run, "MuzzleNarrowPistol after the level change with nothing on", bare, "Protector", true);
            Kit.Cover(run, "MuzzleNarrowPistol after the level change with nothing on", bare, "Threads", false);
            Kit.Remove(bare);
            yield return run.WaitGame(0.3f);

            run.Stage("a vault load with a device on", 400f);
            foreach (var gunId in new[] { "MuzzleNarrowPistol", "MuzzleCoverPistol" })
            {
                GameObject gun = null, d = null;
                yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, x => gun = x);
                yield return Kit.Spawn(run, Kit.Magma, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => d = x, false);
                bool on = false;
                if (gun != null && d != null) yield return run.Arms.AttachToMuzzle(gun, d, ok => on = ok);
                if (!run.Check(gunId + " with " + Kit.Magma + " on is set up for the save", on)) { Kit.Remove(gun, d); continue; }
                GameObject[] got = null;
                yield return Kit.SaveAndLoad(run, place, gunId + " covers", gun, x => got = x);
                var back = got?.FirstOrDefault(g => g != null && g.GetComponent<FirearmBase>() != null);
                if (run.Check("load: " + gunId + " came back", back != null))
                {
                    var m = Kit.MuzzleMount(back);
                    run.Check("load: " + gunId + "'s muzzle mount holds the device", m != null && m.MountedAttachments.Count == 1);
                    Kit.Cover(run, "load: " + gunId + " with " + Kit.Magma + " on", back, "Protector", false);
                    if (gunId == "MuzzleNarrowPistol") Kit.Cover(run, "load: " + gunId + " with " + Kit.Magma + " on", back, "Threads", true);
                    yield return Kit.Picture(run, gunId + "_cover_loaded", back);
                }
                run.ClearEverything();
                yield return run.WaitGame(0.5f);
            }
        }
    }

    internal static class ControlSuite
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            run.Stage("the game's guns as the game made them", 200f);
            run.Check("the mod read no package", MuzzleTestMod.I.Package == null);
            GameObject g17 = null, hp = null;
            yield return Kit.Spawn(run, "G17Gen3", place.Front(0.9f, -0.2f), place.Facing, x => g17 = x);
            yield return Kit.Spawn(run, "HPoint380", place.Front(0.9f, 0.2f), place.Facing, x => hp = x);
            var m17 = Kit.MuzzleMount(g17);
            run.Check("control: the game's G17Gen3 has its narrow thread", m17 != null && Kit.Types(m17).SequenceEqual(new[] { Kit.Narrow }),
                      m17 == null ? "no muzzle mount" : string.Join(", ", Kit.Types(m17).ToArray()));
            run.Check("control: the game's HPoint380 has no muzzle mount", hp != null && Kit.MuzzleMount(hp) == null);
            var any = UnityEngine.Object.FindObjectsByType<AttachmentMount>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(m => m != null && m.name == Kit.BuiltName).ToList();
            run.Check("control: no muzzle mount of TubeKit's anywhere", any.Count == 0, any.Count + " found");
            var covers = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(b => b != null && b.GetType().Name == "MountCover");
            run.Check("control: no mount cover of TubeKit's anywhere", covers == 0, covers + " found");
            yield return Kit.Picture(run, "control_G17Gen3", g17);
            Kit.Remove(g17, hp);
        }
    }
}
