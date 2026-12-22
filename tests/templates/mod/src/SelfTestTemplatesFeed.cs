// Checks the suites "templates-pistol" and "templates-well" share: the feed of a magazine seated on a closed slide
// (Arms.Feed: no round leaves it while a hand moves the gun, and the slide picks the top round up inside its travel, so
// a slow rack shows it riding into the chamber), and the muzzle devices the VendO lists with a gun (Arms.MuzzleDevicesFor),
// each of which must go on its muzzle (Arms.AttachToMuzzle). Each on guns of its own. This file is left out of a release
// build.
using System.Collections;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class FeedChecks
    {
        const int MostDevices = 6;

        /// <summary>the gun with a filled magazine seated on its closed slide, nothing chambered, and Arms.Feed's checks</summary>
        internal static IEnumerator Feed(SelfTestRun run, Place place, string label, string gunId, string magId, string roundId)
        {
            run.Stage(label + ": the feed", 300f);
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, magId, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(label + ": the gun and the magazine spawned for the feed", gun != null && mag != null))
            {
                Kit.Remove(gun, mag);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            int held = run.Arms.Fill(mag, Kit.Id(roundId), -1);
            bool seated = false;
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            FeedReport f = null;
            if (run.Check(label + ": the magazine is filled and seated on the closed slide", held > 0 && seated, $"it holds {held}, seated {seated}"))
            {
                yield return run.Arms.Feed(gun, x => f = x);
                run.Log(label + ": the feed: " + f);
                if (run.Check(label + ": the feed can be measured", f.Problem == null, f.ToString()))
                {
                    run.Check(label + ": no round leaves the magazine while a hand moves the gun", !f.TakenAtRest, f.ToString());
                    run.Check(label + ": the slide picks the top round up inside its travel", f.FeedsInView, f.ToString());
                }
            }
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>a magazine filled with five rounds and held still, and the box of its first drawn round (Arms.DrawnRounds)</summary>
        static IEnumerator DrawnIn(SelfTestRun run, Place place, string magId, string roundId, System.Action<Bounds?> done)
        {
            GameObject mag = null;
            yield return Kit.Spawn(run, magId, place.Front(0.8f), place.Facing, m => mag = m);
            Bounds? box = null;
            if (mag != null)
            {
                yield return run.WaitGame(0.3f);
                run.Arms.Fill(mag, Kit.Id(roundId), 5);
                yield return run.WaitGame(0.3f);
                var d = run.Arms.DrawnRounds(mag);
                if (d.Count > 0) box = d[0];
                run.Log($"{roundId} in {magId}: {d.Count} round(s) drawn, the first {(box.HasValue ? Box(box.Value) : "none")}");
            }
            Kit.Remove(mag);
            yield return run.WaitGame(0.3f);
            done(box);
        }

        static string Box(Bounds b) =>
            $"({b.min.x * 1000f:F1}, {b.min.y * 1000f:F1}, {b.min.z * 1000f:F1}) to ({b.max.x * 1000f:F1}, {b.max.y * 1000f:F1}, {b.max.z * 1000f:F1}) mm";

        /// <summary>
        /// a mod round drawn in a magazine fits the box its template round has drawn in the same magazine, each side within
        /// 1.5 mm (the template's box is 10.0 by 29.6 mm, and a model of the Round starter's is 9.9 by 29.6 mm)
        /// </summary>
        internal static IEnumerator Drawn(SelfTestRun run, Place place, string label, string magId, string roundId, string templateRound)
        {
            run.Stage(label + ": the round as the magazine draws it", 120f);
            Bounds? have = null, want = null;
            yield return DrawnIn(run, place, magId, templateRound, x => want = x);
            yield return DrawnIn(run, place, magId, roundId, x => have = x);
            string check = $"{label}: drawn in {magId}, it fits the box of {templateRound} (1.5 mm)";
            if (have == null || want == null) { run.Check(check, false, $"drawn: {(have != null ? "yes" : "none")}, the template's: {(want != null ? "yes" : "none")}"); yield break; }
            run.Check(check, Within(have.Value, want.Value), $"drawn {Box(have.Value)}, {templateRound}'s {Box(want.Value)}");
        }

        /// <summary>
        /// a round as the game draws it as an item of its own (on the floor, in a hand, and in the VendO's picture, all
        /// copies of its prefab): the box of its drawn meshes in its own frame, against its template round's, 1.5 mm
        /// </summary>
        internal static IEnumerator DrawnItem(SelfTestRun run, Place place, string label, string roundId, string templateRound)
        {
            run.Stage(label + ": the round as an item", 120f);
            Bounds? have = null, want = null;
            yield return ItemBox(run, place, templateRound, x => want = x);
            yield return ItemBox(run, place, roundId, x => have = x);
            string check = $"{label}: drawn as an item, it fits the box of {templateRound} (1.5 mm)";
            if (have == null || want == null) { run.Check(check, false, $"drawn: {(have != null ? "yes" : "none")}, the template's: {(want != null ? "yes" : "none")}"); yield break; }
            run.Check(check, Within(have.Value, want.Value), $"drawn {Box(have.Value)}, {templateRound}'s {Box(want.Value)}");
        }

        /// <summary>a round chambered in the gun as the game draws it there, the magazine out, against its template round's, 1.5 mm</summary>
        internal static IEnumerator DrawnChambered(SelfTestRun run, Place place, string label, string gunId, string magId, string roundId, string templateRound)
        {
            run.Stage(label + ": the round in the chamber", 180f);
            Bounds? have = null, want = null;
            yield return ChamberBox(run, place, gunId, magId, templateRound, x => want = x);
            yield return ChamberBox(run, place, gunId, magId, roundId, x => have = x);
            string check = $"{label}: drawn in the chamber of {gunId}, it fits the box of {templateRound} (1.5 mm)";
            if (have == null || want == null) { run.Check(check, false, $"drawn: {(have != null ? "yes" : "none")}, the template's: {(want != null ? "yes" : "none")}"); yield break; }
            run.Check(check, Within(have.Value, want.Value), $"drawn {Box(have.Value)}, {templateRound}'s {Box(want.Value)}");
        }

        static IEnumerator ChamberBox(SelfTestRun run, Place place, string gunId, string magId, string roundId, System.Action<Bounds?> done)
        {
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, magId, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            Bounds? box = null;
            if (gun != null && mag != null)
            {
                yield return run.WaitGame(0.3f);
                bool ready = false;
                yield return Kit.Ready(run, "the chamber of " + gunId + " with " + roundId, gun, mag, roundId, 3, false, ok => ready = ok);
                GameObject back = null;
                yield return run.Arms.Release(gun, x => back = x);
                Kit.Remove(back);
                yield return run.WaitGame(0.3f);
                var d = run.Arms.DrawnRounds(gun);
                if (d.Count > 0) box = d[0];
                run.Log($"{roundId} in the chamber of {gunId}: {d.Count} round(s) drawn, the first {(box.HasValue ? Box(box.Value) : "none")}");
            }
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
            done(box);
        }

        static bool Within(Bounds a, Bounds b)
        {
            bool ok = true;
            for (int i = 0; i < 3; i++) ok &= Mathf.Abs(a.min[i] - b.min[i]) <= 0.0015f && Mathf.Abs(a.max[i] - b.max[i]) <= 0.0015f;
            return ok;
        }

        static IEnumerator ItemBox(SelfTestRun run, Place place, string roundId, System.Action<Bounds?> done)
        {
            GameObject g = null;
            yield return Kit.Spawn(run, roundId, place.Front(0.8f), place.Facing, x => g = x);
            Bounds? box = null;
            if (g != null)
            {
                yield return run.WaitGame(0.3f);
                foreach (var mf in g.GetComponentsInChildren<MeshFilter>(false))
                {
                    var r = mf.GetComponent<MeshRenderer>();
                    if (mf.sharedMesh == null || r == null || !r.enabled) continue;
                    var mb = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                        var p = g.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                        if (box == null) box = new Bounds(p, Vector3.zero);
                        else { var b = box.Value; b.Encapsulate(p); box = b; }
                    }
                }
                run.Log($"{roundId} as an item: {(box.HasValue ? Box(box.Value) : "nothing drawn")}");
            }
            Kit.Remove(g);
            yield return run.WaitGame(0.3f);
            done(box);
        }

        /// <summary>each muzzle device the VendO lists with the gun goes on its muzzle, each on a gun of its own</summary>
        internal static IEnumerator Muzzle(SelfTestRun run, Place place, string label, string gunId)
        {
            run.Stage(label + ": muzzle devices", 600f);
            var devices = run.Arms.MuzzleDevicesFor(Kit.Id(gunId));
            if (!run.Check(label + ": the muzzle devices the VendO lists with it can be read", devices != null, "the log says why")) yield break;
            run.Log($"{label}: the VendO lists {devices.Count} muzzle device(s) with it" + (devices.Count > 0 ? ": " + string.Join(", ", devices.ToArray()) : ""));
            foreach (var dev in devices.Take(MostDevices))
            {
                GameObject gun = null, d = null;
                yield return Kit.Spawn(run, gunId, place.Front(0.9f), place.Facing, g => gun = g);
                yield return Kit.Spawn(run, dev, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => d = x, false);
                string name = dev.Substring(dev.LastIndexOf('/') + 1);
                string check = $"{label}: {name}, which the VendO lists with it, goes on its muzzle";
                if (gun == null || d == null) run.Check(check, false, "the gun or the device did not spawn");
                else
                {
                    yield return run.WaitGame(0.3f);
                    bool on = false;
                    yield return run.Arms.AttachToMuzzle(gun, d, ok => on = ok);
                    run.Check(check, on, on ? "on and screwed home" : "the log says why");
                }
                Kit.Remove(gun, d);
                yield return run.WaitGame(0.3f);
            }
        }
    }
}
