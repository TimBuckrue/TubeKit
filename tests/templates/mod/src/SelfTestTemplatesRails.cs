// Suite "templates-rails": format 4's firearm.rails (items\format4). TestRailPistol is a pistol on the M1911A1, which has
// no rail, with two rails of its own: UnderRail under the frame, 40 mm long, and TopRail on the slide, 20 mm long.
// TestNoRailPistol is the same pistol without them. Each rail must be a game attachment mount where its node is, of the
// Picatinny type and its length, with a trigger a hand's attachment finds on the gun's body, in the gun's body's mounts
// and its save component, fixed to the frame or moving with the slide. The game's laser must go on each rail as a hand
// puts it on, stay on while the gun is stored in one of the player's pockets and taken out again, and come off. The gun
// without rails must have the mounts and the saved components of the game's M1911A1, nothing more. Pictures of the
// laser on each rail. The control for the pocket: the game's G17 with the same laser on its own rail goes through the
// same steps. A gun with an attachment on is a compound body, and the pocket hands back the compound's interactable,
// not the gun's own, so "held" is the hand holding the compound the gun is in. The game's classes are named here only
// to look at what TubeKit built. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class RailsSuite
    {
        const string Gun = "TestRailPistol", Plain = "TestNoRailPistol", Laser = "Laser_Nstar";
        const string Picatinny = "extref://footlong.base/1913Rail";

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // ---- the game's M1911A1 and the pistol without rails: the same mounts and saved components
            run.Stage("the pistol without rails against the game's M1911A1", 200f);
            GameObject control = null, plain = null;
            yield return Kit.Spawn(run, "M1911A1", place.Front(0.9f, -0.2f), place.Facing, g => control = g);
            yield return Kit.Spawn(run, Plain, place.Front(0.9f, 0.2f), place.Facing, g => plain = g);
            if (run.Check("the game's M1911A1 and the pistol without rails spawned", control != null && plain != null))
            {
                var a = Mounts(control);
                var b = Mounts(plain);
                run.Check(Plain + ": the mounts of the game's M1911A1 and no more", a.SequenceEqual(b), $"{List(b)}, the game's {List(a)}");
                var sa = Saved(control);
                var sb = Saved(plain);
                run.Check(Plain + ": the saved components of the game's M1911A1 and no more", sa.SequenceEqual(sb), $"{sb.Count} and the game's {sa.Count}");
            }
            Kit.Remove(control, plain);
            yield return run.WaitGame(0.3f);

            // ---- the control for the pocket: the game's G17 with the laser on its own rail
            run.Stage("control: the game's G17 with the laser on its rail, in a pocket", 300f);
            GameObject g17 = null, l17 = null;
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.8f), place.Facing, g => g17 = g);
            yield return Kit.Spawn(run, Laser, place.Front(0.6f, 0.3f), place.Facing, x => l17 = x, false);
            // the G17's accessory rail: its sheet names the mount _RailMount. Its one mount may be a point rather than a
            // rail shape, so it is found by name, else as any mount but the barrel's muzzle mount that takes the laser
            var a17 = l17 != null ? l17.GetComponent<Attachment>() ?? l17.GetComponentInChildren<Attachment>() : null;
            var all17 = g17 != null ? g17.GetComponentsInChildren<AttachmentMount>(true).ToList() : new List<AttachmentMount>();
            var barrel17 = g17 != null ? g17.GetComponent<SelfLoadingFirearm>()?.GetBarrel(0) : null;
            run.Log("control: the G17's mounts: " + string.Join("; ", all17.Select(m => m.name + " " + string.Join(",", (m.Mounts ?? new AttachmentMount.Mount[0])
                .Select(s => s.Shape + " " + (s.MountType != null ? s.MountType.name : "no type")).ToArray())).ToArray()));
            var m17 = all17.FirstOrDefault(m => m.name == "_RailMount")
                      ?? all17.FirstOrDefault(m => (barrel17 == null || m != barrel17.muzzleAttachmentMount) && a17 != null
                                                   && m.TryFit(a17, out _, out _, out _, out _, out _, out _, out _, out _));
            if (run.Check("control: the game's G17, its accessory rail, and the laser", m17 != null && a17 != null,
                          a17 == null ? "the laser is no attachment" : m17 == null ? "no mount of the G17 takes the laser: " + string.Join(", ", all17.Select(m => m.name).ToArray()) : m17.name))
            {
                yield return run.WaitGame(0.2f);
                string why = PutOn(a17, m17);
                if (run.Check("control: the laser goes on the G17's rail " + m17.name, why == null, why ?? "on"))
                {
                    yield return run.WaitGame(0.3f);
                    yield return Store(run, g17, a17, m17, "control: ");
                }
            }
            Kit.Remove(g17, l17);
            yield return run.WaitGame(0.3f);

            // ---- the rails as built
            run.Stage("the rails of " + Gun, 200f);
            GameObject gun = null;
            yield return Kit.Spawn(run, Gun, place.Front(0.8f), place.Facing, g => gun = g);
            if (!run.Check(Gun + ": spawned", gun != null)) yield break;
            yield return run.WaitGame(0.3f);
            var slf = gun.GetComponent<SelfLoadingFirearm>();
            var slide = slf != null && slf.GetCyclicBolt(0) != null && slf.GetCyclicBolt(0).AnimTransform != null ? slf.GetCyclicBolt(0).AnimTransform.Transform : null;
            var under = Rail(run, gun, "UnderRail", "UnderRail", 0.04f, false, slide);
            var top = Rail(run, gun, "TopRail", "SlideRail", 0.02f, true, slide);

            // ---- the game's laser on each rail, stored with the gun, and off again
            foreach (var mount in new[] { under, top })
            {
                if (mount == null) continue;
                run.Stage("the game's laser on " + mount.name, 300f);
                GameObject laser = null;
                yield return Kit.Spawn(run, Laser, place.Front(0.6f, 0.3f), place.Facing, x => laser = x, false);
                var att = laser != null ? laser.GetComponent<Attachment>() ?? laser.GetComponentInChildren<Attachment>() : null;
                if (!run.Check("the game's laser spawned, an attachment", att != null)) { Kit.Remove(laser); continue; }
                yield return run.WaitGame(0.2f);
                string why = PutOn(att, mount);
                run.Check($"the game's laser goes on {mount.name} as a hand puts it on", why == null, why ?? "on");
                yield return run.WaitGame(0.3f);
                bool on = att.Attached && att.AttachedMount == mount;
                run.Check($"the laser stays on {mount.name}, the gun's body carries it", on && mount.MountedAttachments.Contains(att),
                          $"attached {att.Attached}, to {(att.AttachedMount != null ? att.AttachedMount.name : "nothing")}");
                if (on) yield return Kit.Picture(run, "rails_" + mount.name, gun);
                if (on) yield return Store(run, gun, att, mount);
                bool off = false;
                try { off = att.Detach(); } catch (Exception e) { run.Log("Detach: " + e.Message); }
                yield return run.WaitGame(0.3f);
                run.Check($"the laser comes off {mount.name}", off && !att.Attached && mount.MountedAttachments.Count == 0,
                          $"detached {off}, attached {att.Attached}, the rail holds {mount.MountedAttachments.Count}");
                Kit.Remove(laser);
                yield return run.WaitGame(0.3f);
            }
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
        }

        static List<string> Mounts(GameObject g) =>
            g.GetComponentsInChildren<AttachmentMount>(true).Select(m => m.name).OrderBy(n => n, StringComparer.Ordinal).ToList();

        static List<string> Saved(GameObject g)
        {
            var sor = g.GetComponent<SerializableObjectRoot>();
            return sor == null ? new List<string>() : sor.Components.Select(e => e.Id).OrderBy(n => n, StringComparer.Ordinal).ToList();
        }

        /// <summary>a rail of the gun's own, checked as built, or null</summary>
        static AttachmentMount Rail(SelfTestRun run, GameObject gun, string name, string node, float length, bool moving, Transform slide)
        {
            var m = gun.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(x => x.name == name);
            if (!run.Check($"{Gun}: it has the rail {name}", m != null, "mounts: " + List(Mounts(gun)))) return null;
            var parent = m.transform.parent;
            run.Check($"{name}: on its node {node}, at its origin and along its axes", parent != null && parent.name == node
                      && m.transform.localPosition.magnitude < 1e-5f && Quaternion.Angle(m.transform.localRotation, Quaternion.identity) < 0.01f,
                      parent == null ? "no parent" : $"on {parent.name}, {m.transform.localPosition.magnitude * 1000f:F3} mm from its origin");
            var slot = m.Mounts != null && m.Mounts.Length == 1 ? m.Mounts[0] : null;
            MountTypeDef pic = null;
            try { pic = ExternalReference<MountTypeDef>.Create(Picatinny).GetAsset(); } catch (Exception) { }
            run.Check($"{name}: one Picatinny rail of {length * 1000f:F0} mm, its point at the node", slot != null && slot.IsRail && pic != null && slot.MountType == pic
                      && Mathf.Abs(slot.HalfRailLength * 2f - length) < 1e-5f && slot.Point.localPosition.magnitude < 1e-6f,
                      slot == null ? $"{(m.Mounts != null ? m.Mounts.Length : 0)} mounts" : $"rail {slot.IsRail}, type {(slot.MountType != null ? slot.MountType.name : "none")}, length {slot.HalfRailLength * 2000f:F1} mm");
            var body = gun.GetComponent<VirtualRigidbody>();
            run.Check($"{name}: in the gun's body's mounts", body != null && m.virtualRigidbody == body && body.attachmentMounts.Contains(m),
                      $"body {(m.virtualRigidbody != null ? m.virtualRigidbody.name : "none")}");
            var trig = (m.triggerColliders ?? new Collider[0]).Where(c => c != null && c.enabled && c.isTrigger && c.attachedRigidbody != null
                                                                     && c.GetComponent<AttachmentMount>() == m).ToList();
            var at = m.transform.TransformPoint(slot != null ? slot.Point.localPosition : Vector3.zero);
            run.Check($"{name}: a trigger an attachment's trigger finds, on the gun's body, over the rail", trig.Count > 0 && trig.Any(c => (c.ClosestPoint(at) - at).magnitude < 0.01f),
                      $"{trig.Count} trigger(s)");
            run.Check($"{name}: " + (moving ? "moves with the slide" : "fixed to the frame"),
                      moving ? slide != null && m.transform.IsChildOf(slide) && m.dynamic : (slide == null || !m.transform.IsChildOf(slide)) && !m.dynamic,
                      $"under the slide {(slide != null && m.transform.IsChildOf(slide))}, dynamic {m.dynamic}");
            run.Check($"{name}: listed in the gun's save component, so a save of the gun would write what is on it",
                      Saved(gun).Contains("TubeKit.Rail." + name), List(Saved(gun)));
            return m;
        }

        /// <summary>the attachment brought to the rail as a hand brings it, its attach point on the rail's point, and put on</summary>
        internal static string PutOn(Attachment att, AttachmentMount mount)
        {
            if (att.AttachPoints == null || att.AttachPoints.Length == 0) return att.name + " has no attach point";
            // the attachment's point on the mount's own point (a rail of the gun's own has it at the mount's origin)
            var p = att.AttachPoints[0].Point;
            var mp = mount.Mounts != null && mount.Mounts.Length > 0 ? mount.Mounts[0].Point : null;
            var at = mp != null ? mp.WorldPosition(mount.transform) : mount.transform.position;
            var turn = mp != null ? mp.WorldRotation(mount.transform) : mount.transform.rotation;
            var rot = turn * Quaternion.Inverse(p.localRotation);
            var pos = at - rot * p.localPosition;
            Kit.Put(att.gameObject, pos, rot);
            if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _))
                return $"the rail {mount.name} does not take {att.name}";
            if (!att.TryAttach(mount)) return $"the game did not put {att.name} on {mount.name}";
            return att.Attached && att.AttachedMount == mount ? null : $"{att.name} did not stay on {mount.name}";
        }

        /// <summary>the gun, with the laser on, stored in one of the player's pockets as a hand stores it, and taken out</summary>
        static IEnumerator Store(SelfTestRun run, GameObject gun, Attachment att, AttachmentMount mount, string who = "")
        {
            var player = Singleton<Player>.I;
            var hand = player != null ? player.RightInteractionHand : null;
            var s = gun.GetComponent<Storable>();
            var inter = gun.GetComponent<Interactable>();
            var thr = gun.GetComponent<Throwable>();
            List<Pocket> all = new List<Pocket>();
            try { all = player.pockets.AllPockets().Where(p => p != null).ToList(); } catch (Exception e) { run.Log("the player's pockets: " + e.Message); }
            var pocket = s != null ? all.FirstOrDefault(p => !p.virtualPocket && p.isActiveAndEnabled && !p.Occupied && p.CanStore(s)) : null;
            if (!run.Check($"{who}a pocket of the player's takes the gun with the laser on {mount.name}", pocket != null && hand != null && inter != null,
                           s == null ? "the gun has no Storable" : $"{all.Count} pocket(s): " + string.Join(", ", all.Select(p => $"{p.name} {p.size}{(p.Occupied ? " full" : "")} takes it {p.CanStore(s)}").ToArray())))
                yield break;
            try { hand.ForceGrab(inter, thr != null ? thr.preferredGrabPoint ?? inter.GrabPoints.FirstOrDefault() : inter.GrabPoints.FirstOrDefault()); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
            yield return run.WaitGame(0.3f);
            bool held = hand.HoldingInteractable == inter;
            try { hand.ForceDrop(); } catch (Exception) { }
            bool stored = false;
            try { if (pocket.CanStore(s)) { pocket.Store(s, true, false, true); stored = true; } } catch (Exception e) { run.Log("Store: " + e.Message); }
            yield return run.WaitGame(0.5f);
            run.Check($"{who}held, let go, and stored in the pocket {pocket.name} with the laser on {mount.name}",
                      held && stored && s.IsInStorage && ReferenceEquals(s.inStorage, pocket) && att.Attached && att.AttachedMount == mount,
                      $"held {held}, stored {stored}, in storage {s.IsInStorage}, laser on {att.Attached && att.AttachedMount == mount}");
            try { pocket.GrabbedPocket(hand); } catch (Exception e) { run.Log("GrabbedPocket: " + e.Message); }
            yield return run.WaitGame(0.3f);
            // the pocket gives the hand the compound body's interactable when the gun has an attachment on
            var body = gun.GetComponent<VirtualRigidbody>();
            var compound = body != null && body.IsCompound ? body.parent.interactable : null;
            var holding = hand.HoldingInteractable;
            bool heldGun = holding != null && (holding == inter || holding == compound);
            run.Check($"{who}taken out of the pocket by the hand, the laser still on {mount.name}",
                      !s.IsInStorage && gun.activeInHierarchy && heldGun && att.Attached && att.AttachedMount == mount,
                      $"in storage {s.IsInStorage}, active {gun.activeInHierarchy}, the hand holds {(holding == null ? "nothing" : holding.name + (holding == inter ? " (the gun)" : holding == compound ? " (the gun's compound body)" : ""))}, laser on {att.Attached && att.AttachedMount == mount}");
            try { hand.ForceDrop(); } catch (Exception) { }
            yield return run.WaitGame(0.3f);
            run.Arms.Steady(gun);
        }

        static string List(List<string> a) => a.Count == 0 ? "none" : string.Join(", ", a.ToArray());
    }
}
