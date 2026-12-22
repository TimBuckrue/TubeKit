// Suite "templates-entry": format 4's wellEntry point (items\format4). TestEntryPistol is a pistol on the G17Gen3 whose
// well point is the G17's own, and whose wellEntry point sits 100 mm under it on a line 12 degrees from the gun's up,
// where the G17's well runs 18 degrees. The well's path must run from the entry node to the well node, in the well's
// own frame, at that length, and the well's triggers must stay at the mouth of the new path. The magazine must seat,
// feed, and fire as in the game's G17. The game's classes are named here only to look at what TubeKit built. This file
// is left out of a release build.
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class EntrySuite
    {
        const string Gun = "TestEntryPistol";

        static Transform Find(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // the control's well, for its path and its triggers
            run.Stage("the well's path", 200f);
            GameObject control = null, gun = null;
            yield return Kit.Spawn(run, Kit.G17, place.Front(0.9f, -0.2f), place.Facing, g => control = g);
            yield return Kit.Spawn(run, Gun, place.Front(0.9f, 0.2f), place.Facing, g => gun = g);
            if (!run.Check(Gun + " and the game's G17 spawned", gun != null && control != null)) { Kit.Remove(gun, control); yield break; }
            yield return run.WaitGame(0.3f);
            var cw = control.GetComponent<SelfLoadingFirearm>().GetMagazineWell(0);
            var w = gun.GetComponent<SelfLoadingFirearm>().GetMagazineWell(0);
            var wellNode = Find(gun.transform, "Well");
            var mouth = Find(gun.transform, "WellMouth");
            if (run.Check(Gun + ": the well, the well node, and the entry node", w != null && cw != null && wellNode != null && mouth != null))
            {
                run.Log($"the G17's path: {cw.LinearInsertionDistance * 1000f:F1} mm, {Vector3.Angle(cw.transform.rotation * cw.LinearInsertionDirection, control.transform.up):F1} degrees from the gun's up, type {cw.MagazineInsertionType}");
                var want = wellNode.position - mouth.position;
                var dir = w.transform.rotation * w.LinearInsertionDirection;
                float deg = Vector3.Angle(dir, want);
                float mm = Mathf.Abs(w.LinearInsertionDistance - want.magnitude) * 1000f;
                run.Check(Gun + ": the well's path runs from the entry node to the well node (0.5 degree, 0.5 mm)", deg <= 0.5f && mm <= 0.5f && w.MagazineInsertionType == MagazineWell.InsertionType.Linear,
                          $"{deg:F2} degrees and {mm:F2} mm off, {w.LinearInsertionDistance * 1000f:F1} mm long, {Vector3.Angle(dir, gun.transform.up):F1} degrees from the gun's up");
                run.Check(Gun + ": the well itself is at its node (1 mm, 1 degree)", (w.transform.position - wellNode.position).magnitude <= 0.001f && Quaternion.Angle(w.transform.rotation, wellNode.rotation) <= 1f);
                // each trigger of the well, against the path, where the G17's is against its own
                var ct = control.GetComponentsInChildren<MagazineWellTrigger>(true).Where(t => t.magazineWell == cw).ToList();
                var mt = gun.GetComponentsInChildren<MagazineWellTrigger>(true).Where(t => t.magazineWell == w).ToList();
                if (run.Check(Gun + ": the well has the G17's triggers", ct.Count == mt.Count && mt.Count > 0, $"{mt.Count}, the G17 {ct.Count}"))
                    for (int k = 0; k < mt.Count; k++)
                    {
                        var a = Along(ct[k].transform.position, cw);
                        var b = Along(mt[k].transform.position, w);
                        run.Check($"{Gun}: trigger {mt[k].name} as far along the path, as a part of its length, and as far from it as the G17's is on its own (0.05, 2 mm)",
                                  Mathf.Abs(a.x - b.x) <= 0.05f && Mathf.Abs(a.y - b.y) <= 0.002f,
                                  $"{b.x:F3} along, {b.y * 1000f:F1} mm from the line; the G17's {a.x:F3} and {a.y * 1000f:F1} mm");
                    }
            }
            Kit.Remove(gun, control);
            yield return run.WaitGame(0.3f);

            // the magazine seats, feeds, and fires as in the game's G17
            yield return FeedChecks.Feed(run, place, Gun + " with the G17's magazine", Gun, Kit.G17Mag, Kit.Round9);
            ShotReport c = null, r = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9, 17, false, 19, x => c = x);
            yield return PistolSuite.Shoot(run, place, Gun, Gun, Kit.G17Mag, Kit.Round9, 17, false, 19, x => r = x, "entry");
            Kit.Compare(run, Gun, c, r);
        }

        /// <summary>a point against a well's path: x its distance along the path from the entry as a part of the length, y its distance from the line in meters</summary>
        static Vector2 Along(Vector3 p, MagazineWell w)
        {
            var dir = (w.transform.rotation * w.LinearInsertionDirection).normalized;
            float len = Mathf.Max(1e-4f, w.LinearInsertionDistance);
            var entry = w.transform.position - dir * len;
            var rel = p - entry;
            float a = Vector3.Dot(rel, dir);
            return new Vector2(a / len, (rel - dir * a).magnitude);
        }
    }
}
