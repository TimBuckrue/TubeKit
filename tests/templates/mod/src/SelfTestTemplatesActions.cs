// Suites "templates-pump", "templates-bolt", "templates-break", "templates-rollingblock", and "templates-revolver": a gun
// of each kind of action that does not load itself, from the package items\actions, worked as a hand works it, each
// against the game's own gun as the control. Every gun is spawned in front of the player and held still, then:
//   loaded       loose rounds one at a time (Arms.LoadRounds): a pump's tube with the action closed, a bolt action's
//                magazine with the bolt open, a break action's, a rolling block's, and a revolver's chambers open
//   worked       the action opened and closed (Arms.OpenAction, CloseAction, Cycle), as a hand does between shots, and
//                the box bound to the moving part must move with it (the bolt back, the barrels down, the block back,
//                the cylinder out)
//   fired        one pull at a time (Arms.Fire): a projectile leaves, faster than 0 m/s
//   emptied      the spent case leaves (Cycle's or Unload's count) and the next round feeds (Cycle's Chambered), until
//                the gun is empty and the next pull is dry
// The mod gun must fire as many shots as the control, at the control's velocity within 3 %. Pictures: each mod gun at
// rest and with its action open. This file is left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class ActionSuites
    {
        internal const string Buck = "Round_12GA_2_75_00Buck", M80 = "Round_762x51mm_FMJ_M80", Ball8 = "Round_8x50mmR_FMJ_BalleM",
                              Magnum = "Round_357Magnum_JSP_158gr";

        /// <summary>what a gun did in a suite: shots, their mean velocity, the cases that left, and whether each step held</summary>
        internal sealed class Run
        {
            public int Loaded, Shots, Cases, Dry;
            public float Velocity;
            public bool Ok = true;
            public override string ToString() => $"{Loaded} loaded, {Shots} shots at {Velocity:F1} m/s, {Cases} cases out, {Dry} dry pulls";
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var x = Find(t.GetChild(i), name); if (x != null) return x; }
            return null;
        }

        /// <summary>
        /// a node's place and turn in the gun's frame, or null when the gun has no such node. A break action's barrels are
        /// a body of their own the game takes out from under the gun when it wakes, so a node bound to them is looked for
        /// there too
        /// </summary>
        static Pose? Local(GameObject gun, string node)
        {
            var n = node != null && gun != null ? Find(gun.transform, node) : null;
            var barrels = gun != null ? gun.GetComponent<BreachLoadingFirearm>()?.breakActionHinge?.BarrelGameObject : null;
            if (n == null && node != null && barrels != null) n = Find(barrels.transform, node);
            if (n == null) return null;
            return new Pose(gun.transform.InverseTransformPoint(n.position), Quaternion.Inverse(gun.transform.rotation) * n.rotation);
        }

        /// <summary>the node moved with its part: by at least minMeters, or turned by at least minDegrees</summary>
        static void Moved(SelfTestRun run, string label, string node, Pose? before, Pose? after, float minMeters, float minDegrees)
        {
            if (node == null) return;
            if (!run.Check(label + ": the box bound to the part is on the gun", before.HasValue && after.HasValue, node)) return;
            float m = Vector3.Distance(before.Value.position, after.Value.position), d = Quaternion.Angle(before.Value.rotation, after.Value.rotation);
            run.Check(label + ": " + node + " moves with its part as the action opens", m >= minMeters || d >= minDegrees,
                      $"moved {m * 1000f:F0} mm, turned {d:F1} degrees (at least {minMeters * 1000f:F0} mm or {minDegrees:F0} degrees)");
        }

        internal static void AddShot(Run r, ShotReport s)
        {
            if (s == null) { r.Ok = false; return; }
            r.Shots += s.ShotsFired;
            r.Dry += s.DryPulls;
            if (s.ShotsFired > 0 && s.MeanVelocity > 0f) r.Velocity = r.Velocity <= 0f ? s.MeanVelocity : (r.Velocity + s.MeanVelocity) * 0.5f;
            if (s.Problem != null) r.Ok = false;
        }

        internal static IEnumerator Spawn(SelfTestRun run, Place place, string label, string gunId, string kind, Action<GameObject> done)
        {
            run.Stage(label, 300f);
            GameObject gun = null;
            yield return Kit.Spawn(run, gunId, place.Front(1.0f), place.Facing, g => gun = g);
            if (!run.Check(label + ": the gun spawned", gun != null, gun != null ? gun.name : "nothing spawned")) { done(null); yield break; }
            yield return run.WaitGame(0.3f);
            string k = run.Arms.ActionKind(gun);
            run.Check(label + ": its action is " + kind, k == kind, k ?? "none");
            done(gun);
        }

        /// <summary>
        /// a magazine-fed manual action (a pump or a bolt action): rounds into its magazine, then shot by shot, the action
        /// worked between shots, until it is empty. open: the action must be open to load (a bolt action)
        /// </summary>
        static IEnumerator Repeater(SelfTestRun run, Place place, string label, string gunId, string kind, string round, int count, bool open,
                                    string node, float minMeters, Action<Run> done)
        {
            var r = new Run();
            GameObject gun = null;
            yield return Spawn(run, place, label, gunId, kind, g => gun = g);
            if (gun == null) { done(null); yield break; }
            var arms = run.Arms;
            if (open)
            {
                var rest = Local(gun, node);
                bool opened = false;
                yield return arms.OpenAction(gun, ok => opened = ok);
                run.Check(label + ": the action opens", opened, $"open {opened}, at {arms.ActionPosition(gun):F2} of the way (the log says why when it is not)");
                Moved(run, label, node, rest, Local(gun, node), minMeters, 10f);
                if (node != null) yield return Kit.Picture(run, gunId + "_open", gun);
            }
            yield return arms.LoadRounds(gun, Kit.Id(round), count, n => r.Loaded = n);
            run.Check(label + ": loose rounds go into its magazine one at a time", r.Loaded >= 2, $"{r.Loaded} of {count} went in");
            bool closed = !open;
            if (open) yield return arms.CloseAction(gun, ok => closed = ok);
            else
            {
                // a pump: one stroke chambers the first round. A cocked hammer holds the fore-end locked, so the trigger
                // is pulled once on the empty chamber first, as the action release is pressed by a hand
                bool safeOff = false;
                yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => safeOff = ok);
                ShotReport drop = null;
                yield return arms.Fire(gun, 1, x => drop = x);
                run.Check(label + ": a pull on the empty chamber fires nothing", safeOff && drop != null && drop.ShotsFired == 0, drop?.ToString() ?? "no report");
                var rest = Local(gun, node);
                bool opened = false;
                yield return arms.OpenAction(gun, ok => opened = ok);
                Moved(run, label, node, rest, Local(gun, node), minMeters, 10f);
                if (opened && node != null) yield return Kit.Picture(run, gunId + "_open", gun);
                float back = arms.ActionPosition(gun);
                yield return arms.CloseAction(gun, ok => closed = ok);
                run.Check(label + ": the fore-end goes back and forward", opened && closed,
                          $"back {opened} (at {back:F2}), forward {closed} (at {arms.ActionPosition(gun):F2}); the log says why when one is false");
            }
            run.Check(label + ": closing the action chambers a round", closed && arms.IsChambered(gun) && arms.LiveRounds(gun) == r.Loaded,
                      $"closed {closed}, a round chambered {arms.IsChambered(gun)}, {arms.LiveRounds(gun)} live rounds in the gun (on a carrier too)");
            bool semi = false;
            yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            run.Check(label + ": the safety goes off", semi, $"safety off {semi}");
            if (node != null) yield return Kit.Picture(run, gunId + "_rest", gun);
            for (int i = 0; i < r.Loaded; i++)
            {
                bool cockedBefore = arms.IsCocked(gun);
                float posBefore = arms.ActionPosition(gun);
                ShotReport s = null;
                yield return arms.Fire(gun, 1, x => s = x);
                AddShot(r, s);
                if (s == null || s.ShotsFired != 1)
                {
                    run.Log($"{label}: shot {i + 1}: {s}; before it: cocked {cockedBefore}, the action at {posBefore:F2} (Arms.Fire's line above says what the pull met)");
                    r.Ok = false;
                    break;
                }
                ActionReport c = null;
                yield return arms.Cycle(gun, x => c = x);
                if (c == null || c.Problem != null) { run.Log($"{label}: the action after shot {i + 1}: {c}"); r.Ok = false; break; }
                r.Cases += c.CasesOut;
                bool last = i == r.Loaded - 1;
                if (c.CasesOut != 1 || c.LiveRoundsOut != 0 || c.Chambered == last)
                {
                    run.Log($"{label}: the action after shot {i + 1}: {c}");
                    r.Ok = false;
                    break;
                }
            }
            ShotReport dry = null;
            yield return arms.Fire(gun, 1, x => dry = x);
            AddShot(r, dry);
            run.Check(label + ": every round fires, a case leaves after each, and the next round feeds", r.Ok && r.Shots == r.Loaded && r.Cases == r.Loaded, r.ToString());
            run.Check(label + ": empty, the next pull is dry", dry != null && dry.ShotsFired == 0 && dry.DryPulls == 1, dry?.ToString() ?? "no report");
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        /// <summary>
        /// a single shot or a double: open, load every chamber, close, cock, fire each barrel, open again, and every case
        /// leaves (thrown out by the opening, or pulled out as a hand does with Unload)
        /// </summary>
        internal static IEnumerator Breech(SelfTestRun run, Place place, string label, string gunId, string kind, string round, int barrels,
                                  string node, float minMeters, float minDegrees, Action<Run> done)
        {
            var r = new Run();
            GameObject gun = null;
            yield return Spawn(run, place, label, gunId, kind, g => gun = g);
            if (gun == null) { done(null); yield break; }
            var arms = run.Arms;
            var rest = Local(gun, node);
            bool opened = false, closed = false, semi = false, cocked = false;
            yield return arms.OpenAction(gun, ok => opened = ok);
            run.Check(label + ": the action opens", opened, $"open {opened}, at {arms.ActionPosition(gun):F2} of the way (the log says why when it is not)");
            Moved(run, label, node, rest, Local(gun, node), minMeters, minDegrees);
            if (node != null) yield return Kit.Picture(run, gunId + "_open", gun);
            yield return arms.LoadRounds(gun, Kit.Id(round), barrels, n => r.Loaded = n);
            run.Check(label + ": a round goes into each chamber", r.Loaded == barrels, $"{r.Loaded} of {barrels}");
            yield return arms.CloseAction(gun, ok => closed = ok);
            yield return arms.Cock(gun, ok => cocked = ok);
            yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            run.Check(label + ": closed, cocked, and the safety off", closed && cocked && semi, $"closed {closed}, cocked {cocked}, safety off {semi}");
            if (node != null) yield return Kit.Picture(run, gunId + "_rest", gun);
            for (int i = 0; i < barrels + 2 && arms.LiveRounds(gun) > 0; i++)
            {
                yield return arms.Cock(gun);
                ShotReport s = null;
                yield return arms.Fire(gun, 1, x => s = x);
                AddShot(r, s);
            }
            run.Check(label + ": every chamber fires", arms.LiveRounds(gun) == 0 && r.Shots >= 1 && r.Velocity > 0f, r.ToString());
            ActionReport c = null, u = null;
            yield return arms.Cycle(gun, x => c = x);
            yield return arms.OpenAction(gun);
            yield return arms.Unload(gun, x => u = x);
            r.Cases = (c?.CasesOut ?? 0) + (u?.CasesOut ?? 0);
            run.Log($"{label}: opening threw out {c}, the hand took out {u}");
            run.Check(label + ": every case leaves the gun, and nothing live", r.Cases == barrels && (c?.LiveRoundsOut ?? 0) + (u?.LiveRoundsOut ?? 0) == 0,
                      $"{r.Cases} cases out of {barrels}");
            yield return arms.CloseAction(gun);
            // a break action's lever puts its safety on as it opens, on some guns: a hand takes it off again
            yield return arms.Selector(gun, SelfTestFireMode.Semi);
            ShotReport dry = null;
            yield return arms.Cock(gun);
            yield return arms.Fire(gun, 1, x => dry = x);
            run.Check(label + ": empty, the next pull is dry", dry != null && dry.ShotsFired == 0 && dry.DryPulls == 1, dry?.ToString() ?? "no report");
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        /// <summary>a revolver: the cylinder out, six rounds in, in again, six double-action pulls, out, the cases pushed out</summary>
        static IEnumerator Wheel(SelfTestRun run, Place place, string label, string gunId, string round, string node, Action<Run> done)
        {
            var r = new Run();
            GameObject gun = null;
            yield return Spawn(run, place, label, gunId, "revolver", g => gun = g);
            if (gun == null) { done(null); yield break; }
            var arms = run.Arms;
            var rest = Local(gun, node);
            bool opened = false, closed = false;
            yield return arms.OpenAction(gun, ok => opened = ok);
            run.Check(label + ": the cylinder swings out", opened, $"out {opened}, the crane at {arms.ActionPosition(gun):F2} of its swing");
            Moved(run, label, node, rest, Local(gun, node), 0.005f, 20f);
            if (node != null) yield return Kit.Picture(run, gunId + "_open", gun);
            yield return arms.LoadRounds(gun, Kit.Id(round), 6, n => r.Loaded = n);
            run.Check(label + ": a round goes into each chamber", r.Loaded >= 5, $"{r.Loaded} of 6");
            yield return arms.CloseAction(gun, ok => closed = ok);
            run.Check(label + ": the cylinder closes", closed, $"in {closed}, the crane at {arms.ActionPosition(gun):F2} of its swing");
            if (node != null) yield return Kit.Picture(run, gunId + "_rest", gun);
            ShotReport s = null;
            yield return arms.Fire(gun, r.Loaded + 1, x => s = x);
            AddShot(r, s);
            run.Check(label + ": a double-action pull fires each round, then one dry", s != null && s.ShotsFired == r.Loaded && s.DryPulls == 1 && arms.LiveRounds(gun) == 0,
                      s?.ToString() ?? "no report");
            ActionReport u = null;
            yield return arms.OpenAction(gun);
            yield return arms.Unload(gun, x => u = x);
            r.Cases = u?.CasesOut ?? 0;
            run.Check(label + ": the ejector throws every case out", r.Cases == r.Loaded && u?.LiveRoundsOut == 0, u?.ToString() ?? "no report");
            // single action is left out: a revolver's hammer stays back only under a thumb on it, which a desktop run has not
            // (Arms.Cock says so). The double-action pulls above are the revolver's whole fire control
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        static readonly string[] Ids = { "TestPumpGun", "TestBoltRifle", "TestBreakShotgun", "TestDoubleShotgun", "TestRollingBlock", "TestRevolver" };

        /// <summary>the package was read, every gun in it, nothing skipped, and the guns' feature is on</summary>
        static bool Read(SelfTestRun run)
        {
            var pkg = Kit.Plugin.Actions;
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            run.Check("TubeKit makes guns on this game build", ItemFeatures.Firearms.IsAvailable, ItemFeatures.Firearms.ToString());
            return run.Check("the actions package was read: its six guns, nothing skipped",
                             pkg != null && pkg.Status.IsAvailable && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                             pkg == null ? "not loaded" : $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        /// <summary>the mod gun against the control: the same shots and cases, the velocity within 3 %</summary>
        internal static void Compare(SelfTestRun run, string label, Run control, Run mod)
        {
            if (control == null || mod == null) { run.Check(label + ": compared with the control", false, "a report is missing"); return; }
            run.Check(label + ": fires and ejects as the control", mod.Shots == control.Shots && mod.Cases == control.Cases, $"{mod} (control: {control})");
            run.Check(label + ": the muzzle velocity is the control's within 3 %", control.Velocity > 0f && Mathf.Abs(mod.Velocity - control.Velocity) <= 0.03f * control.Velocity,
                      $"{mod.Velocity:F1} m/s, control {control.Velocity:F1}");
        }

        public static IEnumerator Pump(SelfTestRun run)
        {
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Run c = null, m = null;
            yield return Repeater(run, place, "control: Model37", "Model37", "pump", Buck, 4, false, null, 0f, x => c = x);
            yield return Repeater(run, place, "TestPumpGun", "TestPumpGun", "pump", Buck, 4, false, "ForeEnd", 0.04f, x => m = x);
            Compare(run, "TestPumpGun", c, m);
        }

        public static IEnumerator Bolt(SelfTestRun run)
        {
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Run c = null, m = null;
            yield return Repeater(run, place, "control: M24A1", "M24A1", "boltAction", M80, 5, true, null, 0f, x => c = x);
            yield return Repeater(run, place, "TestBoltRifle", "TestBoltRifle", "boltAction", M80, 5, true, "BoltBox", 0.04f, x => m = x);
            Compare(run, "TestBoltRifle", c, m);
        }

        public static IEnumerator Break(SelfTestRun run)
        {
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Run c = null, m = null;
            yield return Breech(run, place, "control: ThrowbackSingleShotgun_12Gauge", "ThrowbackSingleShotgun_12Gauge", "breakAction", Buck, 1, null, 0f, 0f, x => c = x);
            yield return Breech(run, place, "TestBreakShotgun", "TestBreakShotgun", "breakAction", Buck, 1, "BarrelBox", 0.01f, 10f, x => m = x);
            Compare(run, "TestBreakShotgun", c, m);
            yield return Breech(run, place, "control: CoachGun12g", "CoachGun12g", "breakAction", Buck, 2, null, 0f, 0f, x => c = x);
            yield return Breech(run, place, "TestDoubleShotgun", "TestDoubleShotgun", "breakAction", Buck, 2, "BarrelsBox", 0.01f, 10f, x => m = x);
            Compare(run, "TestDoubleShotgun", c, m);
        }

        public static IEnumerator Rolling(SelfTestRun run)
        {
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Run c = null, m = null;
            yield return Breech(run, place, "control: RollingBlockRifle8x50", "RollingBlockRifle8x50", "rollingBlock", Ball8, 1, null, 0f, 0f, x => c = x);
            yield return Breech(run, place, "TestRollingBlock", "TestRollingBlock", "rollingBlock", Ball8, 1, "BlockBox", 0.005f, 10f, x => m = x);
            Compare(run, "TestRollingBlock", c, m);
        }

        public static IEnumerator Revolver(SelfTestRun run)
        {
            if (!Read(run)) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            Run c = null, m = null;
            yield return Wheel(run, place, "control: PythonRevolver", "PythonRevolver", Magnum, null, x => c = x);
            yield return Wheel(run, place, "TestRevolver", "TestRevolver", Magnum, "CylinderBox", x => m = x);
            Compare(run, "TestRevolver", c, m);
        }
    }
}
