// Suite "templates-well": a pistol whose magazine well is a point of its own (items\well: 1 cm off the G17's and turned
// 4 degrees more) and a magazine of a fit of the package's own, its top round set with stack.top and the template's
// look hidden with hideTemplate all. The magazine must seat and lock with its root on the well node (within 1 mm and
// 1 degree), its rounds must start at stack.top and step down by a round's width, every round must be drawn inside the
// magazine (StackChecks), no renderer of the template magazine
// may be on, the slide must pick the top round up inside its travel with no round taken by a closed slide (Arms.Feed),
// and the gun must fire the whole magazine, hold open as the game's G17 does, and let the magazine go.
// Pictures from both sides. Then a pistol on the M1911A1 with its chamber and its muzzle moved by different steps: each
// muzzle device the VendO lists goes on a mount that sits at the muzzle. This file is left out of a release build.
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class WellSuite
    {
        const string Gun = "TestWellPistol", Mag = "TestWellMag";
        /// <summary>stack.top of items\well\items.json, in the magazine's frame</summary>
        static readonly Vector3 TopPos = new Vector3(0f, 0.0294635f, -0.0123154f);
        static readonly Quaternion TopRot = new Quaternion(-0.190809f, 0f, 0f, 0.981627f);
        /// <summary>the template magazine's round width (GPistol_9mm_17rd_Magazine's RoundDiameter)</summary>
        const float RoundWidth = 0.00996f;

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            ShotReport control = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9, 17, false, 19, x => control = x);

            // the control's drawn rounds: the game's magazine seated in the game's G17, measured as the mod's below
            run.Stage("control: where the game's magazine draws its rounds", 300f);
            Vector3? controlOffset = null;
            {
                GameObject cg = null, cm = null;
                yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f), place.Facing, g => cg = g);
                yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => cm = x, false);
                if (cg != null && cm != null)
                {
                    yield return run.WaitGame(0.3f);
                    yield return Kit.Ready(run, "control: G17Gen3 for the drawn rounds", cg, cm, Kit.Round9, 17, false, ok => { });
                    yield return run.WaitGame(0.3f);
                    controlOffset = DrawnOffset(cm);
                    run.Log($"control: the game's magazine draws its top round {Mm(controlOffset)} from round 0's place, in its frame");
                    // the stack checks hold on the game's own magazine, rounds inside its body
                    StackChecks.Check(run, "control: the game's magazine", cm, 0.0297f);
                }
                Kit.Remove(cg, cm);
                yield return run.WaitGame(0.3f);
            }

            // the feed from the moved well: the slide picks the top round up inside its travel, and a closed slide takes none
            yield return FeedChecks.Feed(run, place, Gun + " with " + Mag, Gun, Mag, Kit.Round9);

            run.Stage(Gun + " with " + Mag, 300f);
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, Gun, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(Gun + ": the gun and the magazine spawned", gun != null && mag != null, $"gun {(gun != null ? gun.name : "none")}, magazine {(mag != null ? mag.name : "none")}"))
            {
                Kit.Remove(gun, mag);
                yield break;
            }
            yield return run.WaitGame(0.3f);

            // no renderer of the template magazine is on: only the package's body (round displays come with rounds)
            var templateOn = mag.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled && r.name != "MagBody").Select(r => r.name).ToList();
            run.Check(Mag + ": no renderer of the template magazine is on", templateOn.Count == 0, templateOn.Count == 0 ? "only MagBody" : string.Join(", ", templateOn));

            bool ready = false;
            yield return Kit.Ready(run, Gun, gun, mag, Kit.Round9, 17, false, ok => ready = ok);
            yield return run.WaitGame(0.3f);

            // the seated magazine's root on the well node
            var well = Find(gun.transform, "Well");
            var m = mag.GetComponent<Magazine>();
            if (run.Check(Gun + ": the gun has the well node", well != null))
            {
                float mm = (mag.transform.position - well.position).magnitude * 1000f;
                float deg = Quaternion.Angle(mag.transform.rotation, well.rotation);
                run.Check(Gun + ": the magazine is seated and locked with its root on the well node (1 mm, 1 degree)",
                          m != null && m.IsInsertedAndLocked && mm <= 1f && deg <= 1f,
                          $"locked {(m != null && m.IsInsertedAndLocked)}, {mm:F2} mm and {deg:F2} degrees from the node");
            }

            // the rounds start at stack.top and step down by a round's width
            if (m != null && m.RoundCount() >= 2)
            {
                m.GetRound(0, out var p0);
                m.GetRound(1, out var p1);
                float topMm = (p0.position - TopPos).magnitude * 1000f;
                float topDeg = Quaternion.Angle(p0.rotation, TopRot);
                float step = (p1.position - p0.position).magnitude;
                run.Check(Mag + ": the top round sits at stack.top (1 mm, 1 degree)", topMm <= 1f && topDeg <= 1f, $"{topMm:F2} mm and {topDeg:F2} degrees from stack.top");
                run.Check(Mag + ": the next round is one round's width further (within 15 %)", Mathf.Abs(step - RoundWidth) <= 0.15f * RoundWidth,
                          $"{step * 1000f:F2} mm, a round is {RoundWidth * 1000f:F2} mm");
                // a seated magazine under a closed slide draws its rounds pressed down toward the next place (the game's
                // compressed poses), so a drawn round is not at round 0's own place: it must be off by what the game's
                // own magazine is off in the game's G17, measured in the top round's frame
                var mine = DrawnOffset(mag);
                bool same = mine.HasValue && controlOffset.HasValue && (mine.Value - controlOffset.Value).magnitude <= 0.001f;
                run.Check(Mag + ": the rounds are drawn from stack.top as the game's magazine draws them from its own (within 1 mm of the control's offset)", same,
                          $"drawn {Mm(mine)} from the top round in its frame, the control's {Mm(controlOffset)}");
            }
            else run.Check(Mag + ": the magazine holds rounds to look at", false, m != null ? m.RoundCount() + " rounds" : "no magazine component");
            // this magazine's top is moved and turned off the template's body, whose colliders it keeps, to prove
            // stack.top: its rounds are not held to that body
            StackChecks.Check(run, Mag, mag, 0.0297f, inBody: false);

            yield return Picture(run, "well_left", gun, -1f);
            yield return Picture(run, "well_right", gun, 1f);

            ShotReport r = null;
            yield return run.Arms.Fire(gun, 19, x => r = x);
            run.Log(Gun + ": " + r);
            Kit.Compare(run, Gun + " with " + Mag, control, r);

            GameObject back = null;
            yield return run.Arms.Release(gun, x => back = x);
            run.Check(Gun + ": the magazine comes out", back == mag, back != null ? back.name : "nothing came out");
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);

            // a gun on the M1911A1, whose muzzle mount is on its moving barrel, with the chamber and the muzzle moved by
            // different steps: the mount must end at the muzzle, where a hand brings a device (AttachToMuzzle says no
            // when it is not)
            yield return FeedChecks.Muzzle(run, place, "TestMountPistol", "TestMountPistol");
        }

        /// <summary>
        /// the drawn round nearest round 0's place, as an offset in round 0's frame (the magazine's frame turned by the top
        /// round's rotation), or null. A round display is two objects per round (the bullet and the case, the second a
        /// child of the first at the same place), so a magazine of 16 shows 32
        /// </summary>
        static Vector3? DrawnOffset(GameObject mag)
        {
            var m = mag != null ? mag.GetComponent<Magazine>() : null;
            if (m == null || m.RoundCount() < 1) return null;
            m.GetRound(0, out var p0);
            var shown = mag.GetComponentsInChildren<MeshRenderer>(false).Where(r => r.enabled && r.name.ToLowerInvariant().Contains("round display")).ToList();
            if (shown.Count == 0) return null;
            var top = mag.transform.TransformPoint(p0.position);
            var near = shown.OrderBy(r => (r.transform.position - top).sqrMagnitude).First();
            var local = mag.transform.InverseTransformPoint(near.transform.position);
            return Quaternion.Inverse(p0.rotation) * (local - p0.position);
        }

        static string Mm(Vector3? v) => v.HasValue ? $"({v.Value.x * 1000f:F2}, {v.Value.y * 1000f:F2}, {v.Value.z * 1000f:F2}) mm" : "none";

        /// <summary>a picture of the gun from its left (-1) or right (1) side</summary>
        static IEnumerator Picture(SelfTestRun run, string name, GameObject gun, float side)
        {
            if (gun == null) yield break;
            var b = new Bounds(gun.transform.position, Vector3.zero);
            foreach (var rd in gun.GetComponentsInChildren<Renderer>(false)) if (rd.enabled) b.Encapsulate(rd.bounds);
            var from = b.center + gun.transform.right * side * 0.35f + Vector3.up * 0.05f;
            yield return run.Picture(name, from, b.center, 40f);
            run.Check("picture " + name + " is not black", run.LastPictureBrightness > 5f, "brightness " + run.LastPictureBrightness.ToString("F1"));
        }
    }
}
