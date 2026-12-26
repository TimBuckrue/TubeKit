// Suite "templates-foregrips": extra fore grips (TubeKit 1.4.0, items\foregrips), each against the game's own gun.
//   TestGripsRifle   M4A1, foreGrip at the template's handguard hold and foreGrip2 10 cm ahead: an extra hold copied
//                    from the template's, at its node, with only its GrabPoint, Grip, and Volume, listed in the gun's
//                    aiming grips and grab points as the first is, its reach its own, and by the game's own distance a hand
//                    near either hold is nearer that one
//   TestOneGripRifle M4A1 with the one fore grip point: no extra hold, the game's grips and grab points as the M4A1's
//   TestGripsBolt    M24A1, an action template: the same as TestGripsRifle
//   TestGripsPistol  G17Gen3: the second hold is left out (a pistol's support hold), the game's grips as the Glock's
// Each check reads the built gun once it is spawned and still. Taking the holds by hand and two-handed aiming need a
// hand driver the self-test does not have: they are checked in the headset. This file is left out of a release build.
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
    internal static class ForeGripSuite
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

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

        static IEnumerator Spawn(SelfTestRun run, Place place, string id, float side, Action<GameObject> done)
        {
            GameObject g = null;
            yield return Kit.Spawn(run, id, place.Front(0.9f, side), place.Facing, x => g = x);
            run.Check(id + " spawned", g != null, g != null ? g.name : "nothing spawned");
            yield return run.WaitGame(0.3f);
            done(g);
        }

        static int Grips(GameObject g) => g.GetComponentsInChildren<Grip>(true).Length;

        static int AimGrips(GameObject g)
        {
            var aim = g.GetComponent<FirearmAiming>();
            return aim != null && F(aim, "builtInGrips") is IList<Grip> l ? l.Count : -1;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            var pkg = Kit.Plugin.ForeGrips;
            if (!run.Check("the fore grips package was read, nothing skipped", pkg != null && pkg.Status.IsAvailable && pkg.Skipped.Count == 0,
                           pkg == null ? "not loaded" : pkg.Status.ToString())) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            yield return Two(run, place, "TestGripsRifle", "M4A1", "_HandguardGrab");
            yield return Two(run, place, "TestGripsBolt", "M24A1", "_ForeGrip");

            run.Stage("one fore grip, as before", 120f);
            GameObject one = null, ctl = null;
            yield return Spawn(run, place, "TestOneGripRifle", 0.2f, g => one = g);
            yield return Spawn(run, place, "M4A1", -0.2f, g => ctl = g);
            if (one != null && ctl != null)
                run.Check("TestOneGripRifle: the M4A1's grips and grab points, no extra hold",
                          Grips(one) == Grips(ctl) && AimGrips(one) == AimGrips(ctl) && one.GetComponentsInChildren<GrabPoint>(true).Length == ctl.GetComponentsInChildren<GrabPoint>(true).Length
                          && Find(one.transform, "_HandguardGrab_foreGrip2") == null,
                          $"grips {Grips(one)} and {Grips(ctl)}, aiming grips {AimGrips(one)} and {AimGrips(ctl)}");
            Kit.Remove(one, ctl);
            yield return run.WaitGame(0.3f);

            run.Stage("a pistol's support hold", 120f);
            GameObject pistol = null, glock = null;
            yield return Spawn(run, place, "TestGripsPistol", 0.2f, g => pistol = g);
            yield return Spawn(run, place, "G17Gen3", -0.2f, g => glock = g);
            if (pistol != null && glock != null)
                run.Check("TestGripsPistol: the second hold is left out, the Glock's grips as they are",
                          Grips(pistol) == Grips(glock) && !pistol.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("_foreGrip2", StringComparison.Ordinal)),
                          $"grips {Grips(pistol)} and {Grips(glock)}");
            Kit.Remove(pistol, glock);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>a gun with foreGrip and foreGrip2 against its template: the extra hold made as the game makes a support hold</summary>
        static IEnumerator Two(SelfTestRun run, Place place, string id, string template, string hold)
        {
            run.Stage(id, 120f);
            GameObject gun = null, ctl = null;
            yield return Spawn(run, place, id, 0.2f, g => gun = g);
            yield return Spawn(run, place, template, -0.2f, g => ctl = g);
            if (gun == null || ctl == null) { Kit.Remove(gun, ctl); yield break; }
            var first = Find(gun.transform, hold);
            var extra = Find(gun.transform, hold + "_foreGrip2");
            var fore2 = Find(gun.transform, "Fore2");
            var fore = Find(gun.transform, "Fore");
            if (!run.Check($"{id}: an extra hold {hold}_foreGrip2 beside the template's {hold}", first != null && extra != null && extra.parent == first.parent,
                           extra == null ? "none" : "parent " + (extra.parent != null ? extra.parent.name : "none")))
            {
                Kit.Remove(gun, ctl);
                yield break;
            }
            run.Check($"{id}: the extra hold sits at the node Fore2", fore2 != null && Vector3.Distance(extra.position, fore2.position) < 0.001f && Quaternion.Angle(extra.rotation, fore2.rotation) < 0.5f,
                      fore2 == null ? "no node Fore2" : $"{Vector3.Distance(extra.position, fore2.position) * 1000f:F1} mm");
            var keep = new[] { "GrabPoint", "Grip", "Volume" };
            var kinds = extra.GetComponents<Component>().Select(c => c.GetType().Name).Where(n => n != "Transform" && n != "ExtraForeGrip").OrderBy(n => n).ToArray();
            var want = first.GetComponents<Component>().Select(c => c.GetType().Name).Where(n => keep.Contains(n)).OrderBy(n => n).ToArray();
            run.Check($"{id}: the extra hold has only the first's GrabPoint, Grip, and reach", kinds.SequenceEqual(want),
                      $"{string.Join(", ", kinds)}, the first's {string.Join(", ", first.GetComponents<Component>().Select(c => c.GetType().Name))}");
            var grip = extra.GetComponent<Grip>();
            var gp = extra.GetComponent<GrabPoint>();
            var firstGrip = first.GetComponent<Grip>();
            run.Check($"{id}: the extra hold's Grip is a support hold of its own, of the template's kind", grip != null && gp != null && grip.grabPoint == gp && !grip.IsMainGrip
                      && firstGrip != null && grip.type == firstGrip.type && grip.allowTwoHandGrip == firstGrip.allowTwoHandGrip,
                      grip == null ? "no Grip" : $"type {grip.type}, the template's {firstGrip?.type}");
            var aim = gun.GetComponent<FirearmAiming>();
            var aimGrips = aim != null ? F(aim, "builtInGrips") as IList<Grip> : null;
            run.Check($"{id}: the gun aims with the extra hold, as with the first", aimGrips != null && aimGrips.Contains(grip) && aimGrips.Contains(firstGrip) && aimGrips.Count == AimGrips(ctl) + 1,
                      aimGrips == null ? "no aiming grips" : $"{aimGrips.Count} aiming grips, the template's {AimGrips(ctl)}");
            var it = gun.GetComponent<Interactable>();
            run.Check($"{id}: the hand can take the extra hold", it != null && it.GrabPoints.Contains(gp) && gp.parentInteractables.Contains(it),
                      it == null ? "no Interactable" : $"{it.GrabPoints.Count} grab points");
            var vol = F(gp, "grabVolume") as Volume;
            var firstVol = F(first.GetComponent<GrabPoint>(), "grabVolume") as Volume;
            run.Check($"{id}: the extra hold's reach is its own", firstVol == null ? vol == null : vol != null && vol != firstVol && vol.transform.IsChildOf(extra),
                      $"reach {(vol != null ? vol.name : "none")}, the first's {(firstVol != null ? firstVol.name : "none")}");
            // the game's own scoring of a hold for a hand is first its distance: a hand at either node is nearer that hold
            var firstGp = first.GetComponent<GrabPoint>();
            if (fore != null && fore2 != null && firstGp != null)
            {
                float a1 = firstGp.GetNearestDistance(fore.position), a2 = gp.GetNearestDistance(fore.position);
                float b1 = firstGp.GetNearestDistance(fore2.position), b2 = gp.GetNearestDistance(fore2.position);
                run.Check($"{id}: a hand at Fore is nearer the first hold, at Fore2 nearer the extra one", a1 < a2 && b2 < b1,
                          $"at Fore {a1 * 1000f:F0} and {a2 * 1000f:F0} mm, at Fore2 {b1 * 1000f:F0} and {b2 * 1000f:F0} mm");
            }
            yield return Kit.Picture(run, id + "_holds", gun);
            Kit.Remove(gun, ctl);
            yield return run.WaitGame(0.3f);
        }
    }
}
