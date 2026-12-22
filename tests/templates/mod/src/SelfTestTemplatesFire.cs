// Suites "templates-pistol" and "templates-rifle": the package's guns, magazine, and round fired with SelfTestArms, each
// against the game's own gun as the control. Pistol: the game's G17Gen3 (control), the game's M1911A1 (a thumb safety
// and a grip safety: ready, fired empty, held open, the magazine out, the safety on and off), the feed of a magazine seated
// on a closed slide and the muzzle devices the VendO lists (the game's G17Gen3 and M1911A1, then the mod pistol, in
// SelfTestTemplatesFeed.cs), the mod pistol with the game's
// magazine and round, the mod pistol with the mod magazine and the mod round (33 + 1, 1.1 times the velocity), the game
// pistol with the mod magazine and round, the package's rounds as the game's magazine draws them (TestRound9Hot, and
// TestPartsRound of items\well, built as the Round starter builds a round) against the game's round, Clear Everything,
// and a level reload with one more shot. Rifle: the game's
// M4A1 and the mod rifle, semi-automatic and automatic, then the muzzle devices the VendO lists on the game's M4A1, on the
// mod rifle (the template's muzzle), and on TestMountRifle (items\well: a barrel 60 mm longer and its Muzzle point at its
// end), whose muzzle mount must sit at its own muzzle as the M4A1's sits at the M4A1's: 38 mm behind it, under the
// flash hider. This file is left out of a release build.
using System.Collections;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class PistolSuite
    {
        /// <summary>a gun and a magazine spawned, made ready, and fired; the report goes to done. The objects are removed after</summary>
        internal static IEnumerator Shoot(SelfTestRun run, Place place, string label, string gunId, string magId, string roundId, int count, bool topUp,
                                          int pulls, System.Action<ShotReport> done, string picture = null, bool keepMagazine = false, System.Action<GameObject> magOut = null)
        {
            run.Stage(label, 300f);
            GameObject gun = null, mag = null;
            var at = place.Front(0.9f);
            yield return Kit.Spawn(run, gunId, at, place.Facing, g => gun = g);
            yield return Kit.Spawn(run, magId, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(label + ": the gun and the magazine spawned", gun != null && mag != null, $"gun {(gun != null ? gun.name : "none")}, magazine {(mag != null ? mag.name : "none")}"))
            {
                Kit.Remove(gun, mag);
                done(null);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            bool ready = false;
            yield return Kit.Ready(run, label, gun, mag, roundId, count, topUp, ok => ready = ok);
            if (picture != null) yield return Kit.Picture(run, picture + "_rest", gun);
            ShotReport r = null;
            yield return run.Arms.Fire(gun, pulls, x => r = x);
            run.Log(label + ": " + r);
            run.Check(label + ": the shots were made and measured", r != null && r.Problem == null, r != null ? r.Problem ?? "fine" : "no report");
            if (picture != null) yield return Kit.Picture(run, picture + "_after", gun);
            if (keepMagazine)
            {
                GameObject back = null;
                yield return run.Arms.Release(gun, m => back = m);
                run.Check(label + ": the magazine comes out", back == mag, back != null ? back.name : "nothing came out");
            }
            magOut?.Invoke(mag);
            if (keepMagazine) Kit.Remove(gun);
            else Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        /// <summary>the game's M1911A1: a thumb safety (Safe, Fire) and a grip safety, a selector of its own</summary>
        static IEnumerator M1911(SelfTestRun run, Place place)
        {
            const string gun = "M1911A1", label = "control: M1911A1";
            var arms = run.Arms;
            string mag = arms.MagazineFor(gun), round = arms.RoundFor(gun);
            int cap = mag != null ? arms.Capacity(mag) : -1;
            bool semi = arms.HasMode(gun, SelfTestFireMode.Semi);
            if (!run.Check(label + ": the catalog has its magazine, round, capacity, and semi-automatic mode", mag != null && round != null && cap > 0 && semi,
                           $"magazine {mag ?? "none"}, round {round ?? "none"}, capacity {cap}, semi {semi}"))
                yield break;
            ShotReport r = null;
            yield return Shoot(run, place, label, gun, mag, round, cap, false, cap + 2, x => r = x, gun, true);
            run.Check(label + ": fires " + cap + " shots, 2 dry pulls, a case each, and holds open",
                      r != null && r.ShotsFired == cap && r.DryPulls == 2 && r.CasesEjected == cap && r.BoltHeldOpen && r.MeanVelocity > 0f,
                      r?.ToString() ?? "no report");
            Kit.Held(run, label, r);

            // the thumb safety on a loaded gun with the hammer cocked (a 1911's safety goes on only then): on, then off
            // again, and the gun reads it back each time
            GameObject g = null, m = null;
            bool safe = false, back = false;
            yield return Kit.Spawn(run, gun, place.Front(0.9f), place.Facing, x => g = x);
            yield return Kit.Spawn(run, mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, x => m = x, false);
            if (g != null && m != null)
            {
                yield return Kit.Ready(run, label + " for the safety", g, m, round, cap, false, ok => { });
                yield return arms.Selector(g, SelfTestFireMode.Safe, ok => safe = ok);
                yield return arms.Selector(g, SelfTestFireMode.Semi, ok => back = ok);
            }
            run.Check(label + ": the thumb safety goes on and off again", safe && back, $"safe {safe}, back {back}");
            Kit.Remove(g, m);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            // the control: the game's G17Gen3 with its magazine and round, 16 in the magazine and one chambered
            ShotReport control = null, r = null;
            yield return Shoot(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9, 17, false, 19, x => control = x, "G17Gen3");
            run.Check("control: G17Gen3 fires 17 shots and holds open", control != null && control.ShotsFired == 17 && control.BoltHeldOpen && control.MeanVelocity > 0f,
                      control?.ToString() ?? "no report");
            Kit.Held(run, "control: G17Gen3", control);

            // the control with a thumb safety and a grip safety: the game's M1911A1, its magazine and round as the
            // catalog picks them, one chambered from a full magazine, fired empty, held open, and the magazine out
            yield return M1911(run, place);

            // the feed and the muzzle devices: the game's guns as the controls, then the package's pistol
            yield return FeedChecks.Feed(run, place, "control: G17Gen3", Kit.G17, Kit.G17Mag, Kit.Round9);
            yield return FeedChecks.Feed(run, place, "TestPistol with the game's magazine", "TestPistol", Kit.G17Mag, Kit.Round9);
            yield return FeedChecks.Muzzle(run, place, "control: M1911A1", "M1911A1");
            yield return FeedChecks.Muzzle(run, place, "control: G17Gen3", Kit.G17);
            yield return FeedChecks.Muzzle(run, place, "TestPistol", "TestPistol");

            // the package's rounds as the game's magazine draws them: the one-part round, and the two-part round of the
            // Round starter (items\well), against the game's 9 mm round
            yield return FeedChecks.Drawn(run, place, "TestRound9Hot", Kit.G17Mag, "TestRound9Hot", Kit.Round9);
            yield return FeedChecks.Drawn(run, place, "TestPartsRound", Kit.G17Mag, "TestPartsRound", Kit.Round9);
            // a cube and a cylinder of other sizes (items\well): drawn right (-4.5, -4.5, 0.0) to (4.5, 4.5, 29.5) mm, with
            // a built-in cylinder twice the editor's width (-9.0, -9.0, 0.0) to (9.0, 9.0, 29.5), with a scale applied twice
            // a speck at the origin
            yield return FeedChecks.Drawn(run, place, "TestShapesRound", Kit.G17Mag, "TestShapesRound", Kit.Round9);
            // a sphere 9 mm across at the case head and a quad 9 by 29.5 mm along the bore (items\well): drawn right
            // (-4.5, -4.5, 0.0) to (4.5, 4.5, 29.5) mm. A sphere of another size than the editor's shows in x and y
            yield return FeedChecks.Drawn(run, place, "TestBallRound", Kit.G17Mag, "TestBallRound", Kit.Round9);
            // the same rounds as items of their own: on the floor, in a hand, and in the VendO's picture
            yield return FeedChecks.DrawnItem(run, place, "TestRound9Hot", "TestRound9Hot", Kit.Round9);
            yield return FeedChecks.DrawnItem(run, place, "TestPartsRound", "TestPartsRound", Kit.Round9);
            yield return FeedChecks.DrawnItem(run, place, "TestShapesRound", "TestShapesRound", Kit.Round9);
            yield return FeedChecks.DrawnItem(run, place, "TestBallRound", "TestBallRound", Kit.Round9);
            // and chambered in the game's G17, the magazine out
            yield return FeedChecks.DrawnChambered(run, place, "TestPartsRound", Kit.G17, Kit.G17Mag, "TestPartsRound", Kit.Round9);

            yield return Shoot(run, place, "TestPistol with the game's magazine and round", "TestPistol", Kit.G17Mag, Kit.Round9, 17, false, 19, x => r = x, "TestPistol");
            Kit.Compare(run, "TestPistol with the game's magazine and round", control, r);

            yield return Shoot(run, place, "TestPistol with TestMag33 and TestRound9Hot", "TestPistol", "TestMag33", "TestRound9Hot", 33, true, 36, x => r = x, "TestPistol_TestMag33");
            Kit.Compare(run, "TestPistol with TestMag33 and TestRound9Hot", control, r, 1.1f, 34);

            GameObject modMag = null;
            yield return Shoot(run, place, "G17Gen3 with TestMag33 and TestRound9Hot", Kit.G17, "TestMag33", "TestRound9Hot", 33, true, 36, x => r = x, null, true, m => modMag = m);
            Kit.Compare(run, "G17Gen3 with TestMag33 and TestRound9Hot", control, r, 1.1f, 34);

            run.Stage("Clear Everything and a level reload", 900f);
            run.Check("TestMag33: out of the gun before Clear Everything", modMag != null, modMag != null ? modMag.name : "gone already");
            run.ClearEverything();
            yield return run.WaitGame(1f);
            run.Check("TestMag33: removed by Clear Everything", modMag == null, modMag != null ? "still there" : "removed");
            yield return Kit.Reload(run);
            place = Place.Now();

            yield return Shoot(run, place, "TestPistol after the level reload", "TestPistol", Kit.G17Mag, Kit.Round9, 17, false, 1, x => r = x);
            run.Check("TestPistol after the level reload: one more shot", r != null && r.ShotsFired == 1 && r.MuzzleVelocities.Count == 1, r?.ToString() ?? "no report");
        }
    }

    internal static class RifleSuite
    {
        /// <summary>semi-automatic 5 shots, then an automatic half second: (semi, auto)</summary>
        static IEnumerator Both(SelfTestRun run, Place place, string label, string gunId, System.Action<ShotReport, ShotReport> done)
        {
            run.Stage(label, 300f);
            GameObject gun = null, mag = null;
            yield return Kit.Spawn(run, gunId, place.Front(1.0f), place.Facing, g => gun = g);
            yield return Kit.Spawn(run, Kit.M4Mag, place.Front(0.7f, 0.3f, -0.35f), place.Facing, m => mag = m, false);
            if (!run.Check(label + ": the gun and the magazine spawned", gun != null && mag != null))
            {
                Kit.Remove(gun, mag);
                done(null, null);
                yield break;
            }
            yield return run.WaitGame(0.3f);
            bool ready = false;
            yield return Kit.Ready(run, label, gun, mag, Kit.Round556, 30, false, ok => ready = ok);
            yield return Kit.Picture(run, gunId + "_rest", gun);
            ShotReport semi = null, auto = null;
            yield return run.Arms.Fire(gun, 5, x => semi = x);
            run.Log(label + " semi-automatic: " + semi);
            bool isAuto = false;
            yield return run.Arms.Selector(gun, SelfTestFireMode.Auto, ok => isAuto = ok);
            run.Check(label + ": the selector takes automatic", isAuto);
            yield return run.Arms.FireAutomatic(gun, 0.5f, x => auto = x);
            run.Log(label + " automatic: " + auto);
            Kit.Remove(gun, mag);
            yield return run.WaitGame(0.3f);
            done(semi, auto);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            ShotReport cs = null, ca = null, ms = null, ma = null;
            yield return Both(run, place, "control: M4A1", Kit.M4, (s, a) => { cs = s; ca = a; });
            run.Check("control: M4A1 fires 5 semi-automatic shots", cs != null && cs.ShotsFired == 5 && cs.Problem == null, cs?.ToString() ?? "no report");
            run.Check("control: M4A1 fires automatic", ca != null && ca.ShotsFired > 1 && ca.RoundsPerMinute > 0f, ca?.ToString() ?? "no report");
            Kit.Held(run, "control: M4A1 semi-automatic", cs);
            Kit.Held(run, "control: M4A1 automatic", ca);

            yield return Both(run, place, "TestRifle", "TestRifle", (s, a) => { ms = s; ma = a; });
            if (cs == null || ms == null || ca == null || ma == null)
            {
                run.Check("TestRifle: compared with the control", false, "a report is missing");
                yield break;
            }
            run.Check("TestRifle: 5 semi-automatic shots as the control, velocity within 3 %", ms.ShotsFired == cs.ShotsFired && ms.CasesEjected == cs.CasesEjected &&
                      Mathf.Abs(ms.MeanVelocity - cs.MeanVelocity) <= 0.03f * cs.MeanVelocity, $"{ms} (control: {cs})");
            run.Check("TestRifle: automatic shots and rate as the control (within 1 shot and 10 %)",
                      Mathf.Abs(ma.ShotsFired - ca.ShotsFired) <= 1 && ca.RoundsPerMinute > 0f && Mathf.Abs(ma.RoundsPerMinute - ca.RoundsPerMinute) <= 0.1f * ca.RoundsPerMinute,
                      $"{ma.ShotsFired} shots at {ma.RoundsPerMinute:F0} rounds a minute, control {ca.ShotsFired} at {ca.RoundsPerMinute:F0}");
            Kit.Held(run, "TestRifle semi-automatic", ms);
            Kit.Held(run, "TestRifle automatic", ma);

            // the muzzle devices: the game's rifle, the mod rifle on the template's muzzle, and one with its own muzzle
            yield return FeedChecks.Muzzle(run, place, "control: M4A1", Kit.M4);
            yield return FeedChecks.Muzzle(run, place, "TestRifle", "TestRifle");
            yield return MountAtMuzzle(run, place);
            yield return FeedChecks.Muzzle(run, place, "TestMountRifle", "TestMountRifle");
        }

        /// <summary>the muzzle and its mount in the gun's frame, and the mount in the muzzle's frame, or null</summary>
        static (Vector3 muzzle, Vector3 mount, Vector3 mountFromMuzzle)? Muzzle(GameObject gun)
        {
            var b = gun != null ? gun.GetComponent<SelfLoadingFirearm>()?.GetBarrel(0) : null;
            if (b == null || b.muzzle == null || b.muzzleAttachmentMount == null) return null;
            var m = b.muzzleAttachmentMount.transform.position;
            return (gun.transform.InverseTransformPoint(b.muzzle.position), gun.transform.InverseTransformPoint(m), b.muzzle.InverseTransformPoint(m));
        }

        static string Mm(Vector3 v) => $"({v.x * 1000f:F1}, {v.y * 1000f:F1}, {v.z * 1000f:F1}) mm";

        /// <summary>
        /// TestMountRifle's muzzle at its Muzzle node, (0, 0, 450) mm, and its muzzle mount where the M4A1's sits against
        /// the M4A1's muzzle, within 1 mm: a device a hand screws on then sits on the mod's own barrel
        /// </summary>
        static IEnumerator MountAtMuzzle(SelfTestRun run, Place place)
        {
            run.Stage("TestMountRifle: the muzzle mount at its own muzzle", 120f);
            GameObject control = null, gun = null;
            yield return Kit.Spawn(run, Kit.M4, place.Front(0.9f), place.Facing, g => control = g);
            yield return Kit.Spawn(run, "TestMountRifle", place.Front(0.9f, 0.4f), place.Facing, g => gun = g);
            yield return run.WaitGame(0.3f);
            var c = Muzzle(control);
            var m = Muzzle(gun);
            if (run.Check("TestMountRifle: its muzzle and muzzle mount can be read, and the M4A1's", c != null && m != null,
                          $"M4A1 {(c != null ? "read" : "none")}, TestMountRifle {(m != null ? "read" : "none")}"))
            {
                run.Log($"control: M4A1: muzzle {Mm(c.Value.muzzle)}, mount {Mm(c.Value.mount)}, the mount {Mm(c.Value.mountFromMuzzle)} from the muzzle");
                run.Check("TestMountRifle: its muzzle is at its Muzzle point", (m.Value.muzzle - new Vector3(0f, 0f, 0.45f)).magnitude <= 0.001f, "muzzle " + Mm(m.Value.muzzle));
                run.Check("TestMountRifle: its muzzle mount sits against its muzzle as the M4A1's does", (m.Value.mountFromMuzzle - c.Value.mountFromMuzzle).magnitude <= 0.001f,
                          $"mount {Mm(m.Value.mount)}, {Mm(m.Value.mountFromMuzzle)} from the muzzle, the M4A1's {Mm(c.Value.mountFromMuzzle)}");
            }
            Kit.Remove(control, gun);
            yield return run.WaitGame(0.3f);
        }
    }
}
