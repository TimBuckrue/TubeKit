// What SelfTestArms.Feed, MuzzleDevicesFor, and AttachToMuzzle need of the game, each step in its own method that is
// never inlined, called inside a guard. Nothing here runs outside a self-test run.
//
// Feed: when a magazine locks, the game works out where the bolt picks up its top round (Breech.ConnectMagazine: the
// bolt position whose breech face meets the top round, minus the push feed offset, along the bore). A round outside the
// bolt's travel gives 0. The bolt then takes the round whenever a step of its own leaves it at or in front of that
// position while it was at or behind it before (CyclicBolt.MoveBoltTo and the cycling step), and with 0 that is true of
// every step of a closed bolt. A closed bolt at rest takes no step, so a gun held still never shows it, but a gun in a
// hand does: the hand's motion moves the bolt through MoveBoltTo every frame. Feed reads the pick-up point and makes
// those steps.
//
// The muzzle: the VendO's related items of a gun (VendOS.Extensions.GetAllRelatedItems, from its ItemMountDef's mount
// types) and its barrel's muzzle mount (Barrel.muzzleAttachmentMount, an AttachmentMount: its mounts' types and points
// and its trigger colliders, by which a device in a hand finds it). AttachToMuzzle checks what a hand would meet, then
// attaches through the game's own Attachment.TryAttach and screws a threaded device all the way on.
//
// Game side (v200596): SelfLoadingFirearm (GetCyclicBolt, GetMagazineWell, GetBarrel), CyclicBolt (PosNrm, VelNrm,
// MoveBoltTo, Breeches), CyclicBolt.Breech (ConnectedMagazine, HasConnectedRoundHolder, HasRoundOrChambered,
// ConnectedLoadThreshold, ConnectedExtractCartridgeThreshold), MagazineWell (CurrentMagazine, HasLockedMagazine),
// Magazine.RoundCount, Barrel.muzzleAttachmentMount, AttachmentMount (Mounts, triggerColliders, TryFit),
// AttachmentMount.Mount (MountType, Point, IsThreaded, ThreadTurns), Attachment (AttachPoints, TryAttach, Attached,
// AttachedMount, AttachedMountSlot, SetThreaded), VendOS.Extensions.GetAllRelatedItems, ItemMuzzleDeviceDef.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class ArmsFeed
    {
        // ------------------------------------------------------------------------------------------------ the feed
        /// <summary>the bolt and the breech that take rounds from the gun's seated magazine, or null</summary>
        static CyclicBolt.Breech BreechOf(SelfLoadingFirearm slf, Magazine mag, out CyclicBolt bolt)
        {
            bolt = slf.GetCyclicBolt(0);
            if (bolt == null || bolt.Breeches == null) return null;
            CyclicBolt.Breech any = null;
            for (int i = 0; i < bolt.Breeches.Count; i++)
            {
                var b = bolt.Breeches[i];
                if (b == null) continue;
                if (mag != null && b.ConnectedMagazine == mag) return b;
                if (any == null && b.HasConnectedRoundHolder) any = b;
            }
            return any;
        }

        /// <summary>the report's values before the steps, and its problem when the gun cannot be measured</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Before(GameObject gun, FeedReport r)
        {
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            var well = slf.GetMagazineWell(0);
            var mag = well != null ? well.CurrentMagazine : null;
            r.Seated = mag != null && well.HasLockedMagazine;
            r.RoundsBefore = mag != null ? mag.RoundCount() : -1;
            var breech = BreechOf(slf, mag, out var bolt);
            r.LoadedBefore = breech != null && breech.HasRoundOrChambered;
            if (!r.Seated) { r.Problem = $"{gun.name} holds no seated magazine"; return; }
            if (r.RoundsBefore <= 0) { r.Problem = "the magazine is empty"; return; }
            if (bolt == null || breech == null) { r.Problem = $"the bolt of {gun.name} takes no rounds from the magazine"; return; }
            r.PickUp = Threshold(breech.ConnectedLoadThreshold);
            r.Clear = Threshold(breech.ConnectedExtractCartridgeThreshold);
            if (r.LoadedBefore) { r.Problem = "a round was in the chamber before the call, so the feed cannot be seen"; return; }
            if (bolt.PosNrm > 0f) r.Problem = $"the slide or bolt of {gun.name} is not closed ({bolt.PosNrm:F3} of its travel)";
        }

        /// <summary>a threshold of the game's (float.MaxValue when it has none) as 0 to 1, or -1</summary>
        static float Threshold(float t) => t >= 0f && t <= 1f ? t : -1f;

        /// <summary>
        /// one step of a closed bolt that stays closed, as a hand's motion makes every frame. False when the bolt is not
        /// closed (nothing is done)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool StepClosed(GameObject gun, float dt)
        {
            var bolt = gun.GetComponent<SelfLoadingFirearm>().GetCyclicBolt(0);
            if (bolt == null || bolt.PosNrm > 0f) return false;
            bolt.MoveBoltTo(0f, dt > 0f ? dt : 0.011f);
            return true;
        }

        /// <summary>the report's values after the steps</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void After(GameObject gun, FeedReport r)
        {
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            var well = slf.GetMagazineWell(0);
            var mag = well != null ? well.CurrentMagazine : null;
            r.RoundsAfter = mag != null ? mag.RoundCount() : -1;
            var breech = BreechOf(slf, mag, out _);
            bool loaded = breech != null && breech.HasRoundOrChambered;
            r.TakenAtRest = (loaded && !r.LoadedBefore) || (r.RoundsAfter >= 0 && r.RoundsAfter < r.RoundsBefore);
        }

        // ------------------------------------------------------------------------------------------------ the muzzle
        /// <summary>the muzzle devices the VendO lists as related to the gun, as content IDs (else item names)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<string> MuzzleDevices(UnityEngine.Object gunDef)
        {
            var list = new List<string>();
            var def = gunDef as ItemDef;
            if (def == null) return list;
            foreach (var it in Footlong.VendOS.Extensions.GetAllRelatedItems(def, null) ?? new List<ItemDef>())
            {
                if (it == null || !it.HasProperty<ItemMuzzleDeviceDef>()) continue;
                string id = it.RefId.RefId;
                id = string.IsNullOrEmpty(id) ? it.name : id;
                if (!list.Contains(id)) list.Add(id);
            }
            return list;
        }

        static string Types(AttachmentMount mount)
        {
            var names = new List<string>();
            foreach (var m in mount.Mounts) names.Add(m?.MountType != null ? m.MountType.name : "none");
            return string.Join(", ", names.ToArray());
        }

        static string Types(Attachment att)
        {
            var names = new List<string>();
            foreach (var p in att.AttachPoints)
                foreach (var c in p.CompatibleMounts ?? new ExternalReference<MountTypeDef>[0])
                {
                    string n = c.RefId ?? "";
                    n = n.Substring(n.LastIndexOf('/') + 1);
                    if (!names.Contains(n)) names.Add(n);
                }
            return names.Count == 0 ? "none" : string.Join(", ", names.ToArray());
        }

        /// <summary>
        /// the device attached to the gun's muzzle mount, a threaded one screwed all the way on. Null when it is on, else
        /// why not: no mount, a mount a hand could not find (its triggers), a mount that does not take the device, or the
        /// game's refusal
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Attach(GameObject gun, GameObject device)
        {
            var barrel = gun.GetComponent<SelfLoadingFirearm>().GetBarrel(0);
            var mount = barrel != null ? barrel.muzzleAttachmentMount : null;
            if (mount == null) return $"{gun.name} has no muzzle mount";
            var att = device.GetComponent<Attachment>() ?? device.GetComponentInChildren<Attachment>();
            if (att == null) return $"{device.name} is not an attachment";
            if (!mount.isActiveAndEnabled) return $"the muzzle mount {mount.name} is switched off";
            if (mount.Mounts == null || mount.Mounts.Length == 0) return $"the muzzle mount {mount.name} has no mount";
            // a device in a hand finds the mount by the mount's triggers on the gun's body, near the mount's point
            var point = mount.transform.TransformPoint(mount.Mounts[0].Point.localPosition);
            bool found = false;
            float reach = float.MaxValue;
            foreach (var col in mount.triggerColliders ?? new Collider[0])
            {
                if (col == null || !col.enabled || !col.isTrigger || !col.gameObject.activeInHierarchy || col.attachedRigidbody == null
                    || col.GetComponent<AttachmentMount>() != mount)
                    continue;
                if ((col.ClosestPoint(point) - point).magnitude < 0.035f) found = true;
                // a hand brings the device to the muzzle: the mount's trigger must reach it. A mount may sit behind the
                // muzzle, as the M4A1's sits under its flash hider, 38 mm back, with its trigger reaching past the muzzle
                if (barrel.muzzle != null) reach = Mathf.Min(reach, (col.ClosestPoint(barrel.muzzle.position) - barrel.muzzle.position).magnitude);
            }
            if (!found) return $"a device held to the muzzle does not find the mount {mount.name}: none of its triggers is on, on the gun's body, and near its point";
            if (barrel.muzzle != null && reach > 0.035f)
                return $"the triggers of the muzzle mount {mount.name} are {reach * 1000f:F0} mm from the muzzle at the nearest, so a device held to the muzzle does not reach it";
            if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _))
                return $"the muzzle mount {mount.name} does not take {device.name}: the mount is {Types(mount)}, the device fits {Types(att)}";
            if (!att.TryAttach(mount)) return $"the game did not attach {device.name} to the mount {mount.name}";
            // screwed home: the game counts the turns still to go (Attachment.ThreadedTurns), so 0 is all the way on. A device
            // left at the thread's start sits a thread's length out from where the barrel puts the shot, and the shot's
            // pressure unthreads it (MuzzleDevice.Shot)
            if (att.Attached && att.AttachedMountSlot.IsThreaded) att.SetThreaded(0f);
            return att.Attached && att.AttachedMount == mount ? null : $"{device.name} did not stay on the mount {mount.name}";
        }

        /// <summary>
        /// each round the game draws under the holder: a round display's own object ("round display", made by the game for
        /// each drawn round) and the parts under it, which sit at its place. The box of their meshes in the display's frame,
        /// which is the round's own frame
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<Bounds> DrawnRounds(GameObject holder)
        {
            const string Display = "round display";
            var list = new List<Bounds>();
            foreach (var t in holder.GetComponentsInChildren<Transform>(false))
            {
                if (t.name != Display || (t.parent != null && t.parent.name == Display)) continue;
                bool any = false;
                var box = new Bounds();
                foreach (var mf in t.GetComponentsInChildren<MeshFilter>(false))
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (mf.sharedMesh == null || r == null || !r.enabled) continue;
                    var mb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                        var p = t.InverseTransformPoint(mf.transform.TransformPoint(corner));
                        if (!any) { box = new Bounds(p, Vector3.zero); any = true; }
                        else box.Encapsulate(p);
                    }
                }
                if (any) list.Add(box);
            }
            return list;
        }

        /// <summary>true while the device is attached to the gun's muzzle mount</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool OnMuzzle(GameObject gun, GameObject device)
        {
            var barrel = gun.GetComponent<SelfLoadingFirearm>().GetBarrel(0);
            var att = device.GetComponent<Attachment>() ?? device.GetComponentInChildren<Attachment>();
            return barrel != null && att != null && att.Attached && att.AttachedMount == barrel.muzzleAttachmentMount;
        }
    }
}
