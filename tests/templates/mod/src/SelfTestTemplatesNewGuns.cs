// Suite "templates-newguns": the guns of game build v200609 as templates (items\newguns), each against the game's own
// gun as the control.
//   SPAS-12      what TubeKit reads of the game's: the hands of its controls (the carrier release and the action lock
//                each its own, no slide release or slide lock, the action lock's selector not the safety), its roles
//                (pump on the pump, safety and selector never the action lock's selector), and its kind (self-loading,
//                as its definition says). TestSpas: the boxes bound to the pump, the action lock, the stock, and the
//                safety sit under those parts, the carrier release works with the left hand only and the action lock
//                with the right hand only, and the safety keeps the template's hands. Both loaded with four shells,
//                worked once, and fired: the same shots, the velocity within 3 %
//   AKS-74U      the stock role on the part the folding stock folds, the box bound to it under that part, fired from
//                a magazine as the control
//   AR-15        the flattop's stock and selector boxes under their parts, fired from a magazine as the control
//   Cortari, sawed-off coach gun   break actions worked as a hand works them, as templates-break does
// TubeKit's internals and the game's v200609 classes are reached by reflection, so the mod builds on any game build.
// This file is left out of a release build.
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
    internal static class NewGunsSuite
    {
        const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags Stat = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        static readonly string[] Ids = { "TestSpas", "TestAksu", "TestFlattop", "TestCortari", "TestSawedOff" };

        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);
        static Type Game(string name) => typeof(FirearmBase).Assembly.GetType("Footlong." + name, false);

        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Inst | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
            }
            return null;
        }

        static Player.Handedness Hand(object o, string field) => F(o, field) is Player.Handedness h ? h : (Player.Handedness)(-1);

        static Transform Role(GameObject root, string role) =>
            T("FirearmTemplates").GetMethod("Role", Stat).Invoke(null, new object[] { root, role }) as Transform;

        static string Path(Transform t, GameObject root)
        {
            if (t == null) return "none";
            var names = new List<string>();
            for (var x = t; x != null && x != root.transform; x = x.parent) names.Insert(0, x.name);
            return string.Join("/", names);
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var x = Find(t.GetChild(i), name); if (x != null) return x; }
            return null;
        }

        static Dictionary<string, string> ReadHands(GameObject root) =>
            T("ControlHands").GetMethod("Read", Stat).Invoke(null, new object[] { root }) as Dictionary<string, string>;

        static string Text(Dictionary<string, string> d) => d == null ? "none" : string.Join(", ", d.Select(kv => kv.Key + " " + kv.Value));

        /// <summary>the selector interactions of the action lock's selectors, and the others</summary>
        static void Selectors(GameObject root, out List<Component> lockOnes, out List<Component> others)
        {
            var locks = (HashSet<int>)T("FirearmTemplates").GetMethod("LockSelectors", Stat).Invoke(null, new object[] { root });
            lockOnes = new List<Component>();
            others = new List<Component>();
            foreach (var s in root.GetComponentsInChildren<FCGSelectorInteraction>(true))
                (F(s, "_selectorIndex") is int i && locks.Contains(i) ? lockOnes : others).Add(s);
        }

        static List<Component> CarrierHolds(GameObject root) =>
            root.GetComponentsInChildren<BoltCatchInteraction>(true).Where(b => F(b, "_type")?.ToString() == "RoundCarrierHoldOpen").Cast<Component>().ToList();

        static void Under(SelfTestRun run, string label, GameObject gun, string node, string role)
        {
            var n = Find(gun.transform, node);
            var part = Role(gun, role);
            run.Check($"{label}: {node} is under the {role} ({Path(part, gun)})", n != null && part != null && n.IsChildOf(part),
                      $"{node} at {Path(n, gun)}");
        }

        static bool Read(SelfTestRun run)
        {
            var pkg = Kit.Plugin.NewGuns;
            var got = pkg != null ? pkg.Items.Select(i => i.Id).ToArray() : new string[0];
            run.Check("TubeKit makes guns on this game build", ItemFeatures.Firearms.IsAvailable, ItemFeatures.Firearms.ToString());
            return run.Check("the new guns package was read: its five guns, nothing skipped",
                             pkg != null && pkg.Status.IsAvailable && got.SequenceEqual(Ids) && pkg.Skipped.Count == 0,
                             pkg == null ? "not loaded" : $"{pkg.Status}; items {string.Join(", ", got)}; skipped {string.Join("; ", pkg.Skipped.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the package", 30f);
            if (!Read(run)) yield break;
            if (!run.Check("the game has the SPAS-12's classes", Game("SPASActionLock") != null && Game("SPASPumpHandle") != null, "a game build before v200609")) yield break;
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);

            yield return Spas(run, place);
            yield return Aksu(run, place);
            yield return Flattop(run, place);

            ActionSuites.Run c = null, m = null;
            yield return ActionSuites.Breech(run, place, "control: CortariShotgun_12Gauge", "CortariShotgun_12Gauge", "breakAction", ActionSuites.Buck, 2, null, 0f, 0f, x => c = x);
            yield return ActionSuites.Breech(run, place, "TestCortari", "TestCortari", "breakAction", ActionSuites.Buck, 2, "BarrelsBox", 0.01f, 10f, x => m = x);
            ActionSuites.Compare(run, "TestCortari", c, m);
            yield return ActionSuites.Breech(run, place, "control: CoachGun12g_SawedOff", "CoachGun12g_SawedOff", "breakAction", ActionSuites.Buck, 2, null, 0f, 0f, x => c = x);
            yield return ActionSuites.Breech(run, place, "TestSawedOff", "TestSawedOff", "breakAction", ActionSuites.Buck, 2, "BarrelsBox", 0.01f, 10f, x => m = x);
            ActionSuites.Compare(run, "TestSawedOff", c, m);
        }

        // ------------------------------------------------------------------------------------------------ SPAS-12
        static IEnumerator Spas(SelfTestRun run, Place place)
        {
            run.Stage("the game's SPAS-12", 120f);
            GameObject control = null;
            yield return Kit.Spawn(run, "SPAS12", place.Front(0.9f, -0.3f), place.Facing, g => control = g);
            if (!run.Check("control: SPAS12 spawned", control != null)) yield break;
            yield return run.WaitGame(0.3f);

            var hands = ReadHands(control);
            run.Log("control: SPAS12: hands " + Text(hands));
            run.Check("control: SPAS12: the carrier release and the action lock are controls of their own",
                      hands != null && hands.ContainsKey("carrierRelease") && hands.ContainsKey("actionLock"), Text(hands));
            run.Check("control: SPAS12: no slide release or slide lock is read off the carrier's hold",
                      hands != null && !hands.ContainsKey("slideRelease") && !hands.ContainsKey("slideLock"), Text(hands));
            Selectors(control, out var lockOnes, out var others);
            run.Check("control: SPAS12: the action lock owns a selector input, apart from the others", lockOnes.Count >= 1,
                      $"{lockOnes.Count} of the action lock, {others.Count} others");

            var lockSel = control.GetComponentsInChildren(Game("SPASActionLock"), true).Select(a => F(a, "_selectorIndex")).FirstOrDefault();
            var sels = F(F(((SelfLoadingFirearm)control.GetComponent<FirearmBase>()).FireControlGroup, "selectors"), "selectors") as IList;
            Transform lockPart = null;
            if (lockSel is int li && sels != null && li >= 0 && li < sels.Count && F(sels[li], "selectorTransforms") is IList trs)
                foreach (var x in trs) { lockPart = F(x, "transform") as Transform; if (lockPart != null) break; }
            var safety = Role(control, "safety");
            var selector = Role(control, "selector");
            run.Log($"control: SPAS12: roles safety {Path(safety, control)}, selector {Path(selector, control)}, actionLock {Path(Role(control, "actionLock"), control)}, "
                    + $"pump {Path(Role(control, "pump"), control)}, stock {Path(Role(control, "stock"), control)}; the action lock's selector draws {Path(lockPart, control)}");
            run.Check("control: SPAS12: the safety and the selector are never the action lock's part",
                      lockPart == null || (safety != lockPart && selector != lockPart), Path(lockPart, control));
            var pumpHandle = control.GetComponentsInChildren(Game("SPASPumpHandle"), true).FirstOrDefault();
            var pumpPart = pumpHandle != null ? F(pumpHandle, "_pumpHandleTransform") as Transform : null;
            run.Check("control: SPAS12: the pump role is the pump handle's part", pumpPart != null && Role(control, "pump") == pumpPart, Path(pumpPart, control));
            string kind = run.Arms.ActionKind(control);
            run.Check("control: SPAS12: its kind is self-loading, as its definition says", kind == "selfLoading", kind ?? "none");

            run.Stage("TestSpas", 120f);
            GameObject gun = null;
            yield return Kit.Spawn(run, "TestSpas", place.Front(0.9f, 0.1f), place.Facing, g => gun = g);
            if (run.Check("TestSpas spawned", gun != null && gun.activeInHierarchy))
            {
                yield return run.WaitGame(0.3f);
                Under(run, "TestSpas", gun, "PumpBox", "pump");
                Under(run, "TestSpas", gun, "StockBox", "stock");
                Under(run, "TestSpas", gun, "SafetyBox", "safety");
                if (Role(gun, "actionLock") != null) Under(run, "TestSpas", gun, "LockBox", "actionLock");
                else run.Log("TestSpas: the SPAS12 draws no action lock lever TubeKit can name, so LockBox stays on the frame");
                var holds = CarrierHolds(gun);
                run.Check("TestSpas: the carrier release works with the left hand only", holds.Count > 0 && holds.All(b => Hand(b, "disengageHandedness") == Player.Handedness.Left),
                          string.Join(", ", holds.Select(b => b.name + " " + Hand(b, "disengageHandedness"))));
                var cHolds = CarrierHolds(control);
                run.Check("TestSpas: holding the carrier keeps the template's hands", holds.Count == cHolds.Count
                          && holds.Select(b => Hand(b, "engageHandedness")).SequenceEqual(cHolds.Select(b => Hand(b, "engageHandedness"))),
                          string.Join(", ", holds.Select(b => b.name + " " + Hand(b, "engageHandedness"))));
                Selectors(gun, out var gLock, out var gOthers);
                run.Check("TestSpas: the action lock works with the right hand only", gLock.Count > 0 && gLock.All(s => Hand(s, "_handedness") == Player.Handedness.Right),
                          string.Join(", ", gLock.Select(s => s.name + " " + Hand(s, "_handedness"))));
                run.Check("TestSpas: the safety keeps the template's hands", gOthers.Select(s => Hand(s, "_handedness")).SequenceEqual(others.Select(s => Hand(s, "_handedness"))),
                          string.Join(", ", gOthers.Select(s => s.name + " " + Hand(s, "_handedness"))));
                yield return Kit.Picture(run, "TestSpas_rest", gun);
            }
            Kit.Remove(gun, control);
            yield return run.WaitGame(0.3f);

            ActionSuites.Run c = null, m = null;
            yield return Tube(run, place, "control: SPAS12", "SPAS12", x => c = x);
            yield return Tube(run, place, "TestSpas", "TestSpas", x => m = x);
            ActionSuites.Compare(run, "TestSpas", c, m);
        }

        /// <summary>a self-loading gun with a tube: four shells in, the action worked once, the safety off, fired until dry</summary>
        static IEnumerator Tube(SelfTestRun run, Place place, string label, string gunId, Action<ActionSuites.Run> done)
        {
            var r = new ActionSuites.Run();
            GameObject gun = null;
            yield return ActionSuites.Spawn(run, place, label, gunId, "selfLoading", g => gun = g);
            if (gun == null) { done(null); yield break; }
            var arms = run.Arms;
            yield return arms.LoadRounds(gun, Kit.Id(ActionSuites.Buck), 4, n => r.Loaded = n);
            run.Check(label + ": shells go into its tube one at a time", r.Loaded >= 2, $"{r.Loaded} of 4 went in");
            // the safety off first, as a hand takes it off before it works the action. The action lock (the Quick-Safety)
            // is put to safe by a falling hammer and to fire by the rising carrier, a closed bolt stays shut at its fire
            // position, and the game counts it as a safety: the safety is checked after the action is worked. In the
            // game the SPAS-12 does not always feed in semi-automatic (frangible buckshot never cycles it, and the hand-off
            // of a shell to the chamber depends on frame timing), so this suite fires 00 buckshot
            yield return arms.Selector(gun, SelfTestFireMode.Semi);
            ActionReport cy = null;
            yield return arms.Cycle(gun, x => cy = x);
            run.Check(label + ": working the action chambers a shell", cy != null && cy.Problem == null && arms.IsChambered(gun), cy?.ToString() ?? "no report");
            bool semi = false;
            yield return arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            run.Check(label + ": the safety goes off", semi, $"safety off {semi}");
            ShotReport s = null;
            yield return arms.Fire(gun, r.Loaded + 1, x => s = x);
            ActionSuites.AddShot(r, s);
            if (s != null) r.Cases = s.CasesEjected;
            run.Log(label + ": " + s);
            run.Check(label + ": it fires and loads the next shell itself, until it is dry", s != null && s.ShotsFired == r.Loaded && s.DryPulls >= 1, s?.ToString() ?? "no report");
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
            done(r);
        }

        // ------------------------------------------------------------------------------------------------ AKS-74U, AR-15
        static IEnumerator Aksu(SelfTestRun run, Place place)
        {
            run.Stage("the AKS-74U's stock", 120f);
            GameObject control = null, gun = null;
            yield return Kit.Spawn(run, "AKS74U", place.Front(0.9f, -0.3f), place.Facing, g => control = g);
            yield return Kit.Spawn(run, "TestAksu", place.Front(0.9f, 0.1f), place.Facing, g => gun = g);
            if (run.Check("AKS74U and TestAksu spawned", control != null && gun != null))
            {
                var folding = control.GetComponentInChildren<FoldingStock>(true);
                var moving = folding != null ? F(folding, "_stockTransform") as Transform : null;
                var stock = Role(control, "stock");
                run.Check("control: AKS74U: the stock role folds with the folding stock", stock != null && moving != null && stock.IsChildOf(moving),
                          $"stock {Path(stock, control)}, the part that folds {Path(moving, control)}");
                Under(run, "TestAksu", gun, "StockBox", "stock");
                Under(run, "TestAksu", gun, "SelectorBox", "selector");
                yield return Kit.Picture(run, "TestAksu_rest", gun);
            }
            Kit.Remove(gun, control);
            yield return run.WaitGame(0.3f);
            yield return Fire(run, place, "AKS74U", "TestAksu");
        }

        static IEnumerator Flattop(SelfTestRun run, Place place)
        {
            run.Stage("the flattop AR-15's parts", 120f);
            GameObject gun = null;
            yield return Kit.Spawn(run, "TestFlattop", place.Front(0.9f, 0.1f), place.Facing, g => gun = g);
            if (run.Check("TestFlattop spawned", gun != null))
            {
                Under(run, "TestFlattop", gun, "StockBox", "stock");
                Under(run, "TestFlattop", gun, "SelectorBox", "selector");
                yield return Kit.Picture(run, "TestFlattop_rest", gun);
            }
            Kit.Remove(gun);
            yield return run.WaitGame(0.3f);
            yield return Fire(run, place, "CivFlattopAR15", "TestFlattop");
        }

        /// <summary>the control and the mod gun each fired from a magazine the game lists for the control: the same shots, the velocity within 3 %</summary>
        static IEnumerator Fire(SelfTestRun run, Place place, string controlId, string modId)
        {
            string mag = run.Arms.MagazineFor(controlId), round = run.Arms.RoundFor(controlId);
            if (!run.Check(controlId + ": the game lists a magazine and a round for it", mag != null && round != null, $"magazine {mag ?? "none"}, round {round ?? "none"}")) yield break;
            ShotReport c = null, m = null;
            yield return PistolSuite.Shoot(run, place, "control: " + controlId, controlId, mag, round, 5, false, 3, x => c = x);
            yield return PistolSuite.Shoot(run, place, modId, modId, mag, round, 5, false, 3, x => m = x);
            run.Check(modId + ": fires as the control", c != null && m != null && c.ShotsFired == 3 && m.ShotsFired == c.ShotsFired, $"{m} (control: {c})");
            run.Check(modId + ": the muzzle velocity is the control's within 3 %", c != null && m != null && c.MeanVelocity > 0f && Mathf.Abs(m.MeanVelocity - c.MeanVelocity) <= 0.03f * c.MeanVelocity,
                      $"{m?.MeanVelocity:F1} m/s, control {c?.MeanVelocity:F1}");
        }
    }
}
