// Suite "templates-entry": format 4's wellEntry point (items\format4). TestEntryPistol is a pistol on the G17Gen3 whose
// well point is the G17's own, and whose wellEntry point sits 100 mm under it on a line 12 degrees from the gun's up,
// where the G17's well runs 18 degrees. The well's path must run from the entry node to the well node, in the well's
// own frame, at that length, and the well's triggers must be where a magazine at the new path's start meets them, as
// the G17's are for a magazine at its own path's start: that is where the game takes a magazine from the hand. A
// magazine brought to the path's start must be taken by the well, on the game's G17 and on the test pistol alike. The
// magazine must seat, feed, and fire as in the game's G17. The game's classes are named here only to look at what TubeKit built. This file
// is left out of a release build.
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.Ballistics.Content;
using Footlong.Content;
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
                        var a = FromStart(ct[k].transform.position, cw);
                        var b = FromStart(mt[k].transform.position, w);
                        run.Check($"{Gun}: trigger {mt[k].name} is where a magazine at the path's start meets it, as the G17's is on its own path (1 mm)",
                                  (a - b).magnitude <= 0.001f,
                                  $"{(a - b).magnitude * 1000f:F1} mm off: ({b.x * 1000f:F1}, {b.y * 1000f:F1}, {b.z * 1000f:F1}) mm from the magazine's root, the G17's ({a.x * 1000f:F1}, {a.y * 1000f:F1}, {a.z * 1000f:F1})");
                    }
            }
            // a magazine brought to the path's start is taken by the well, as a hand brings it
            run.Stage("the well takes a magazine", 120f);
            foreach (var (who, g, well) in new[] { ("control: G17Gen3", control, cw), (Gun, gun, w) })
            {
                if (g == null || well == null) continue;
                GameObject mag = null;
                yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.9f, 0.6f), place.Facing, m => mag = m);
                if (!run.Check(who + ": a magazine spawned", mag != null)) continue;
                run.Arms.Steady(g);
                yield return run.WaitGame(0.2f);
                var dir = (well.transform.rotation * well.LinearInsertionDirection).normalized;
                float len = well.LinearInsertionDistance;
                bool taken = false; float at = float.NaN;
                // from two lengths out up to the start, a step each physics frame, then held there
                for (int step = 0; step <= 60 && !taken; step++)
                {
                    float t = Mathf.Min(0f, -1f + step * 0.05f);
                    run.Arms.Carry(mag, well.transform.position - dir * ((1f - t) * len), well.transform.rotation);
                    Physics.SyncTransforms();
                    yield return new WaitForFixedUpdate();
                    yield return null;
                    if (well.CurrentMagazine != null && well.CurrentMagazine.gameObject == mag) { taken = true; at = t; }
                }
                if (!taken) run.Log($"{who}: the magazine is {(mag.transform.position - (well.transform.position - dir * len)).magnitude * 1000f:F1} mm from the path's start at the end");
                run.Check(who + ": the well takes a magazine brought to the path's start", taken, taken ? $"taken at {at:F2} of the path" : "not taken");
                Kit.Remove(mag);
                yield return run.WaitGame(1.0f);
            }
            Kit.Remove(gun, control);
            yield return run.WaitGame(0.3f);

            // a magazine of a game caliber its package has no round for: the game's round of that caliber is its default,
            // so the VendO gives it out full in a sandbox level
            run.Stage("a magazine's default round", 60f);
            {
                const string Mag = "TestGameCaliberMag";
                var item = Kit.Item(Mag);
                GameObject m = null;
                if (run.Check(Mag + " is in the package", item != null))
                    yield return Kit.Spawn(run, Mag, place.Front(0.9f, 0.6f), place.Facing, x => m = x);
                if (m != null)
                {
                    var def = ExternalReference<ItemDef>.Create(item.ContentId).GetAsset();
                    var cd = def != null && def.TryGetProperty<ItemRoundContainerDef>(out var c0) ? c0 : null;
                    var round = cd != null ? cd.DefaultRound : null;
                    string cal = round != null && round.TryGetProperty<ItemRoundDef>(out var rd) && rd.ParentType != null ? rd.ParentType.name : null;
                    run.Check(Mag + ": its default round is a round of the game in its caliber", round != null && cal != null && cal.Contains("45ACP"),
                              round == null ? "none" : round.name + " of " + cal);
                    bool ok = def != null && RoundContainerUtil.TryLoadRoundContainerWithDefaultRound(m, def);
                    yield return run.WaitGame(0.3f);
                    int n = run.Arms.DrawnRounds(m).Count;
                    run.Check(Mag + ": filled as the VendO fills it, it holds rounds", ok && n > 0, $"filled {ok}, {n} drawn");
                    Kit.Remove(m);
                    yield return run.WaitGame(0.3f);
                }
            }

            // a slide whose travel does not reach behind the magazine's top round: the game would take the round with the
            // slide closed. TubeKit sets where the slide pushes the round, so it is picked up inside the travel
            {
                const string Short = "TestShortSlidePistol";
                yield return FeedChecks.Feed(run, place, Short + " with the G17's magazine", Short, Kit.G17Mag, Kit.Round9);
                run.Stage(Short + ": three shots", 120f);
                GameObject sg = null, sm = null;
                yield return Kit.Spawn(run, Short, place.Front(0.9f), place.Facing, g => sg = g);
                yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => sm = m, false);
                if (run.Check(Short + ": the gun and the magazine spawned", sg != null && sm != null))
                {
                    run.Arms.Steady(sg);
                    run.Arms.Fill(sm, Kit.Id(Kit.Round9), -1);
                    bool seated = false, chambered = false;
                    yield return run.Arms.Insert(sg, sm, ok => seated = ok);
                    yield return run.WaitGame(0.5f);
                    run.Check(Short + ": nothing is chambered by the magazine going in", seated && !run.Arms.IsChambered(sg) && run.Arms.LiveRounds(sg) == 17, $"seated {seated}, chambered {run.Arms.IsChambered(sg)}, {run.Arms.LiveRounds(sg)} live rounds");
                    yield return run.Arms.Chamber(sg, ok => chambered = ok);
                    ShotReport sr = null;
                    yield return run.Arms.Fire(sg, 3, x => sr = x);
                    run.Check(Short + ": three pulls fire three shots, each fed by the slide", chambered && sr != null && sr.ShotsFired == 3 && sr.CasesEjected == 3,
                              sr == null ? "no report" : $"{sr.ShotsFired} fired, {sr.DryPulls} dry, {sr.CasesEjected} cases");
                }
                Kit.Remove(sg, sm);
                yield return run.WaitGame(0.3f);
            }

            // the magazine seats, feeds, and fires as in the game's G17
            yield return FeedChecks.Feed(run, place, Gun + " with the G17's magazine", Gun, Kit.G17Mag, Kit.Round9);
            ShotReport c = null, r = null;
            yield return PistolSuite.Shoot(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9, 17, false, 19, x => c = x);
            yield return PistolSuite.Shoot(run, place, Gun, Gun, Kit.G17Mag, Kit.Round9, 17, false, 19, x => r = x, "entry");
            Kit.Compare(run, Gun, c, r);
        }

        /// <summary>a point in the frame of a magazine at the start of a well's path: the well's frame, moved to the start</summary>
        static Vector3 FromStart(Vector3 p, MagazineWell w)
        {
            var dir = (w.transform.rotation * w.LinearInsertionDirection).normalized;
            var start = w.transform.position - dir * w.LinearInsertionDistance;
            return Quaternion.Inverse(w.transform.rotation) * (p - start);
        }
    }
}
