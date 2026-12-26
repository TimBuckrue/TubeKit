// Suite "docs-guns": the Rail Kit's guns and magazine in the Indoor Range, for the gun pages (gun-*.md). Each gun is
// spawned through the VendO's spawning, held level at chest height 1.4 m in front of the range's VendO with its right
// side toward the room (run.Arms.Steady), worked as a hand works it with run.Arms, checked, and pictured with
// Docs.Frame. The suite runs at 90 frames a second (SelfTestOptions.FrameRate in SelfTestDocsKit.cs), as TubeKit's own
// gun suites do: a gun worked by hand was made for a headset's pace.
//   pistol_fired     the Pistol after three shots from a full Rail Kit magazine, from its right side (gun-first-pistol.md)
//   pistol_page      SPAWNR on the Pistol's page, in the folder of the game's G17 (gun-first-pistol.md)
//   rifle_fired      the Rifle after three shots and a short burst from a full M4A1 magazine (gun-rifle.md)
//   magazine_seated  the Rail Kit Magazine seated in a game G17Gen3, from the left and below (gun-magazine.md)
//   pump_open        the Shotgun (Model37) with its fore-end drawn back (gun-pump.md)
//   bolt_open        the BoltRifle (M24A1) with its bolt open (gun-bolt-action.md)
//   break_open       the BreakShotgun (ThrowbackSingleShotgun_12Gauge) broken open (gun-break-action.md)
//   block_open       the BlockRifle (RollingBlockRifle8x50) with its block rolled open (gun-rolling-block.md)
//   revolver_open    the Revolver (PythonRevolver) with its cylinder out and loaded, from its left side (gun-revolver.md)
//   spas_fired       the Spas (SPAS12) after three shots from its tube, from its right side (gun-spas12.md)
// Before each picture the suite checks what it shows: the shots fired, the magazine seated, the action open, the plain
// box bound to the moving part moved with it. After each "open" picture the gun is loaded, closed, and fired once, so a
// gun that opens and does not fire fails its run. The game's guns are spawned in the game, never copied. Left out of a
// release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.VendOS.ItemSpawner;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsGuns
    {
        const string G17 = "extref://footlong.base/G17Gen3";
        /// <summary>the round the game's Python takes, as TubeKit's own revolver suite loads it</summary>
        const string Magnum = "Round_357Magnum_JSP_158gr";

        static Vector3 spot, along;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            var s = Docs.RangeSpawner();
            var screen = s != null ? s.VendOS.GetComponent<RectTransform>() : null;
            if (!run.Check("the range has a VendO to stand the guns in front of", screen != null)) yield break;
            var outward = Vector3.ProjectOnPlane(-screen.forward, Vector3.up).normalized;
            spot = screen.position + outward * 1.4f;
            float? floor = Docs.FloorUnder(spot);
            if (!run.Check("there is a floor in front of the VendO", floor != null, $"nothing under {spot}")) yield break;
            spot.y = floor.Value + 1.2f;
            // the guns point along the VendO's face, so their right side faces the room
            along = Vector3.Cross(outward, Vector3.up).normalized;

            run.Stage("the Pistol", 300f);
            yield return run.Guard("the Pistol", Pistol(run));
            run.Stage("the Pistol's page", 120f);
            yield return run.Guard("the Pistol's page", Page(run, s));
            run.Stage("the Rifle", 300f);
            yield return run.Guard("the Rifle", Rifle(run));
            run.Stage("the Magazine in a G17", 300f);
            yield return run.Guard("the Magazine", Magazine(run));
            run.Stage("the Shotgun", 300f);
            yield return run.Guard("the Shotgun", Pump(run));
            run.Stage("the BoltRifle", 300f);
            yield return run.Guard("the BoltRifle", Breech(run, "BoltRifle", "Bolt", "bolt_open", 5, 0.04f, 10f, false));
            run.Stage("the BreakShotgun", 300f);
            yield return run.Guard("the BreakShotgun", Breech(run, "BreakShotgun", "Barrel", "break_open", 1, 0.01f, 10f, true));
            run.Stage("the BlockRifle", 300f);
            yield return run.Guard("the BlockRifle", Breech(run, "BlockRifle", "BreechBlock", "block_open", 1, 0.005f, 10f, true));
            run.Stage("the Revolver", 300f);
            yield return run.Guard("the Revolver", Revolver(run));
            run.Stage("the Spas", 300f);
            yield return run.Guard("the Spas", Spas(run));
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ helpers
        static IEnumerator Spawn(SelfTestRun run, string id, Vector3 at, Action<GameObject> done)
        {
            GameObject g = null;
            yield return run.Spawn(id, at, x => g = x, 60f);
            if (g != null)
            {
                Docs.Put(g, at, Quaternion.LookRotation(along, Vector3.up));
                run.Arms.Steady(g);
                yield return run.WaitGame(0.3f);
            }
            done(g);
        }

        static void Remove(params GameObject[] gos)
        {
            foreach (var g in gos) if (g != null) UnityEngine.Object.Destroy(g);
        }

        static Docs.Look Side(float elevation = 8f) => new Docs.Look { Elevation = elevation, WidthShare = 0.7f, MinShare = 0.35f, MaxShare = 0.9f };

        /// <summary>a node of a spawned gun by name: under the gun, or under a break action's barrels, a body the game takes out from under it</summary>
        static Transform Node(GameObject gun, string name)
        {
            var t = gun.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name);
            if (t != null) return t;
            var barrels = gun.GetComponent<BreachLoadingFirearm>()?.breakActionHinge?.BarrelGameObject;
            return barrels != null ? barrels.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == name) : null;
        }

        static Pose? Local(GameObject gun, string name)
        {
            var n = Node(gun, name);
            if (n == null) return null;
            return new Pose(gun.transform.InverseTransformPoint(n.position), Quaternion.Inverse(gun.transform.rotation) * n.rotation);
        }

        /// <summary>the plain box bound to the moving part moved with it as the action opened</summary>
        static bool Moved(SelfTestRun run, string label, string node, Pose? before, Pose? after, float meters, float degrees)
        {
            if (!run.Check($"{label}: its {node} is on the gun", before.HasValue && after.HasValue, node)) return false;
            float m = Vector3.Distance(before.Value.position, after.Value.position), d = Quaternion.Angle(before.Value.rotation, after.Value.rotation);
            return run.Check($"{label}: its {node} moves with the part it is bound to as the action opens", m >= meters || d >= degrees,
                             $"moved {m * 1000f:F0} mm, turned {d:F1} degrees (at least {meters * 1000f:F0} mm or {degrees:F0} degrees)");
        }

        static IEnumerator FireOnce(SelfTestRun run, string label, GameObject gun)
        {
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 1, x => r = x);
            run.Check(label + ": one pull fires one shot", r != null && r.ShotsFired == 1 && r.MeanVelocity > 0f, r?.ToString() ?? "no report");
        }

        // ------------------------------------------------------------------------------------------------ the self-loading guns
        static IEnumerator Pistol(SelfTestRun run)
        {
            string gunId = Docs.Id("Pistol");
            var pkg = RailKitPlugin.I.Package;
            string mag = run.Arms.MagazineFor(gunId, pkg), round = run.Arms.RoundFor(gunId, pkg);
            if (!run.Check("the Pistol has a magazine and a round", mag != null && round != null, $"magazine {Docs.Tail(mag)}, round {Docs.Tail(round)}")) yield break;
            GameObject gun = null, m = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            yield return run.Spawn(mag, spot + along * 0.3f + Vector3.down * 0.1f, x => m = x, 60f);
            if (!run.Check("the Pistol and its magazine spawned", gun != null && m != null)) { Remove(gun, m); yield break; }
            bool seated = false, chambered = false, semi = false;
            int held = run.Arms.Fill(m, round, -1);
            yield return run.Arms.Insert(gun, m, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check("the Pistol is loaded and ready", held > 0 && seated && chambered && semi, $"{held} rounds, seated {seated}, chambered {chambered}, semi {semi}")) { Remove(gun, m); yield break; }
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 3, x => r = x);
            if (run.Check("the Pistol fires three shots and throws out three cases", r != null && r.ShotsFired == 3 && r.CasesEjected == 3, r?.ToString() ?? "no report"))
                yield return Docs.Frame(run, "pistol_fired", new[] { gun }, gun.transform.right - gun.transform.forward * 0.3f, Side());
            Remove(gun, m);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator Page(SelfTestRun run, ItemSpawner s)
        {
            var def = Docs.Def("Pistol");
            if (!run.Check("the Rail Kit's Pistol is an item of the game", def != null)) yield break;
            ItemItemSpawnerPage page = null;
            string how = null;
            yield return Docs.OpenItemPage(s, def, (p, w) => { page = p; how = w; });
            if (!run.Check("SPAWNR opens the Pistol's page", page != null, how)) { yield return Docs.FailedPicture(run, s.VendOS, "pistol_page"); yield break; }
            yield return new WaitForSecondsRealtime(0.5f);
            Docs.Describe(run, s.VendOS, "on the Pistol's page");
            yield return Docs.VendoPicture(run, "pistol_page", s.VendOS);
            try { s.VendOS.NavigateHome(); } catch (Exception) { }
        }

        static IEnumerator Rifle(SelfTestRun run)
        {
            string gunId = Docs.Id("Rifle");
            var pkg = RailKitPlugin.I.Package;
            string mag = run.Arms.MagazineFor(gunId, pkg), round = run.Arms.RoundFor(gunId, pkg);
            if (!run.Check("the Rifle has a magazine and a round", mag != null && round != null, $"magazine {Docs.Tail(mag)}, round {Docs.Tail(round)}")) yield break;
            GameObject gun = null, m = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            yield return run.Spawn(mag, spot + along * 0.4f + Vector3.down * 0.1f, x => m = x, 60f);
            if (!run.Check("the Rifle and its magazine spawned", gun != null && m != null)) { Remove(gun, m); yield break; }
            bool seated = false, chambered = false, semi = false;
            int held = run.Arms.Fill(m, round, -1);
            yield return run.Arms.Insert(gun, m, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check("the Rifle is loaded and ready", held > 0 && seated && chambered && semi, $"{held} rounds, seated {seated}, chambered {chambered}, semi {semi}")) { Remove(gun, m); yield break; }
            ShotReport r = null, a = null;
            yield return run.Arms.Fire(gun, 3, x => r = x);
            run.Check("the Rifle fires three shots", r != null && r.ShotsFired == 3, r?.ToString() ?? "no report");
            bool auto = false;
            yield return run.Arms.Selector(gun, SelfTestFireMode.Auto, ok => auto = ok);
            if (auto) yield return run.Arms.FireAutomatic(gun, 0.4f, x => a = x);
            if (run.Check("the Rifle fires more than one shot in a short held pull", a != null && a.ShotsFired > 1, a?.ToString() ?? "the selector does not take automatic"))
                yield return Docs.Frame(run, "rifle_fired", new[] { gun }, gun.transform.right - gun.transform.forward * 0.2f, Side());
            Remove(gun, m);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the SPAS-12: four shells into its tube, the action worked once, three shots that load the next by themselves</summary>
        static IEnumerator Spas(SelfTestRun run)
        {
            const string label = "the Spas";
            string gunId = Docs.Id("Spas");
            string round = run.Arms.RoundFor(gunId, RailKitPlugin.I.Package);
            GameObject gun = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            if (!run.Check(label + " spawned, with a shell it takes", gun != null && round != null, $"round {Docs.Tail(round)}")) { Remove(gun); yield break; }
            run.Check(label + " is a self-loading gun", run.Arms.ActionKind(gun) == "selfLoading", run.Arms.ActionKind(gun) ?? "none");
            int loaded = 0;
            yield return run.Arms.LoadRounds(gun, round, 4, n => loaded = n);
            // the safety off before the action is worked, as SelfTestArms.Cycle asks for the SPAS-12. Its action lock keeps
            // the safety on until the hammer is cocked, so the safety is read after
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi);
            ActionReport c = null;
            yield return run.Arms.Cycle(gun, x => c = x);
            bool semi = false;
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check(label + ": shells in its tube, one chambered, the safety off", loaded >= 3 && run.Arms.IsChambered(gun) && semi,
                           $"{loaded} of 4 in, {c}, safety off {semi}")) { Remove(gun); yield break; }
            ShotReport r = null;
            yield return run.Arms.Fire(gun, 3, x => r = x);
            if (run.Check(label + " fires three shots, loading each next shell itself", r != null && r.ShotsFired == 3, r?.ToString() ?? "no report"))
                yield return Docs.Frame(run, "spas_fired", new[] { gun }, gun.transform.right - gun.transform.forward * 0.3f, Side());
            Remove(gun);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator Magazine(SelfTestRun run)
        {
            string magId = Docs.Id("Magazine");
            string round = run.Arms.RoundFor(magId, RailKitPlugin.I.Package);
            GameObject gun = null, m = null;
            yield return Spawn(run, G17, spot, g => gun = g);
            yield return run.Spawn(magId, spot + along * 0.3f + Vector3.down * 0.1f, x => m = x, 60f);
            if (!run.Check("a game G17 and the Rail Kit's Magazine spawned", gun != null && m != null && round != null, $"round {Docs.Tail(round)}")) { Remove(gun, m); yield break; }
            bool seated = false;
            int held = run.Arms.Fill(m, round, -1);
            yield return run.Arms.Insert(gun, m, ok => seated = ok);
            yield return run.WaitGame(0.5f);
            if (run.Check("the Magazine is filled and seated in the G17", held > 0 && seated, $"{held} rounds, seated {seated}"))
                yield return Docs.Frame(run, "magazine_seated", new[] { gun, m }, -gun.transform.right, new Docs.Look { Elevation = -12f, WidthShare = 0.55f, MinShare = 0.3f, MaxShare = 0.85f });
            Remove(gun, m);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ the guns worked by hand
        /// <summary>the pump: shells into the tube, a dry pull to free the fore-end, the fore-end back (pictured), forward, one shot</summary>
        static IEnumerator Pump(SelfTestRun run)
        {
            const string label = "the Shotgun";
            string gunId = Docs.Id("Shotgun");
            string round = run.Arms.RoundFor(gunId, RailKitPlugin.I.Package);
            GameObject gun = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            if (!run.Check(label + " spawned, with a shell it takes", gun != null && round != null, $"round {Docs.Tail(round)}")) { Remove(gun); yield break; }
            run.Check(label + " is a pump gun", run.Arms.ActionKind(gun) == "pump", run.Arms.ActionKind(gun) ?? "none");
            int loaded = 0;
            yield return run.Arms.LoadRounds(gun, round, 4, n => loaded = n);
            run.Check(label + ": shells go into its tube", loaded >= 2, $"{loaded} of 4");
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi);
            yield return run.Arms.Fire(gun, 1, x => { });
            var rest = Local(gun, "ForeEnd");
            bool opened = false, closed = false;
            yield return run.Arms.OpenAction(gun, ok => opened = ok);
            run.Check(label + ": the fore-end goes back", opened, $"at {run.Arms.ActionPosition(gun):F2} of the way");
            if (Moved(run, label, "ForeEnd", rest, Local(gun, "ForeEnd"), 0.04f, 10f) && opened)
                yield return Docs.Frame(run, "pump_open", new[] { gun }, gun.transform.right, Side());
            yield return run.Arms.CloseAction(gun, ok => closed = ok);
            run.Check(label + ": forward again, it chambers a shell", closed && run.Arms.IsChambered(gun), $"closed {closed}, chambered {run.Arms.IsChambered(gun)}");
            yield return FireOnce(run, label, gun);
            Remove(gun);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>
        /// a bolt action, a break action, or a rolling block: the action open (pictured), rounds in, closed, cocked, one
        /// shot. A break action and a rolling block load one round, a bolt action its magazine
        /// </summary>
        static IEnumerator Breech(SelfTestRun run, string id, string node, string picture, int rounds, float meters, float degrees, bool single)
        {
            string label = "the " + id;
            string gunId = Docs.Id(id);
            string round = run.Arms.RoundFor(gunId, RailKitPlugin.I.Package);
            GameObject gun = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            if (!run.Check(label + " spawned, with a round it takes", gun != null && round != null, $"round {Docs.Tail(round)}")) { Remove(gun); yield break; }
            run.Log($"{label}: its action is {run.Arms.ActionKind(gun) ?? "not known"}");
            var rest = Local(gun, node);
            bool opened = false, closed = false, cocked = false, semi = false;
            yield return run.Arms.OpenAction(gun, ok => opened = ok);
            run.Check(label + ": the action opens", opened, $"at {run.Arms.ActionPosition(gun):F2} of the way");
            if (Moved(run, label, node, rest, Local(gun, node), meters, degrees) && opened)
            {
                // a break action's barrels are a body of their own, out from under the gun: framed with it. A rolling
                // block's block and hammer are small: framed close on them, so the open action shows
                var barrels = gun.GetComponent<BreachLoadingFirearm>()?.breakActionHinge?.BarrelGameObject;
                if (id == "BlockRifle")
                {
                    var parts = new[] { Node(gun, "BreechBlock"), Node(gun, "Hammer") }.Where(t => t != null).Select(t => t.gameObject).ToArray();
                    yield return Docs.Frame(run, picture, parts, gun.transform.right,
                                            new Docs.Look { Elevation = 8f, WidthShare = 0.3f, MinShare = 0.05f, MaxShare = 0.6f, MinBrightness = 40f });
                }
                else
                    yield return Docs.Frame(run, picture, barrels != null ? new[] { gun, barrels } : new[] { gun }, gun.transform.right, Side());
            }
            int loaded = 0;
            yield return run.Arms.LoadRounds(gun, round, rounds, n => loaded = n);
            run.Check(label + ": rounds go in with the action open", loaded >= 1, $"{loaded} of {rounds}");
            yield return run.Arms.CloseAction(gun, ok => closed = ok);
            yield return run.Arms.Cock(gun, ok => cocked = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            int live = run.Arms.LiveRounds(gun);
            run.Check(label + ": loaded, closed, and the safety off", closed && semi && live > 0,
                      $"closed {closed}, cocked {cocked}, safety off {semi}, {live} live rounds in it" + (single ? "" : $", chambered {run.Arms.IsChambered(gun)}"));
            yield return FireOnce(run, label, gun);
            Remove(gun);
            yield return run.WaitGame(0.3f);
        }

        /// <summary>the revolver: the cylinder out, six rounds in (pictured, from the left, where it swings), in again, one double-action pull</summary>
        static IEnumerator Revolver(SelfTestRun run)
        {
            const string label = "the Revolver";
            string gunId = Docs.Id("Revolver");
            // the Python's .357 Magnum load, named as TubeKit's own revolver suite names it (tests\templates, ActionSuites.Magnum):
            // Arms.RoundFor looks for a round through a box magazine of the gun's fits, and a revolver's fit is its speedloader's
            string round = run.Arms.RoundFor(gunId, RailKitPlugin.I.Package);
            if (round == null)
            {
                round = Docs.Id(Magnum);
                run.Log($"{label}: Arms.RoundFor found no round, so the Python's {Magnum} is loaded");
            }
            GameObject gun = null;
            yield return Spawn(run, gunId, spot, g => gun = g);
            if (!run.Check(label + " spawned, with a round it takes", gun != null && round != null, $"round {Docs.Tail(round)}")) { Remove(gun); yield break; }
            run.Check(label + " is a revolver", run.Arms.ActionKind(gun) == "revolver", run.Arms.ActionKind(gun) ?? "none");
            var rest = Local(gun, "Cylinder");
            bool opened = false, closed = false;
            yield return run.Arms.OpenAction(gun, ok => opened = ok);
            run.Check(label + ": the cylinder swings out", opened, $"the crane at {run.Arms.ActionPosition(gun):F2} of its swing");
            bool moved = Moved(run, label, "Cylinder", rest, Local(gun, "Cylinder"), 0.005f, 20f);
            int loaded = 0;
            yield return run.Arms.LoadRounds(gun, round, 6, n => loaded = n);
            run.Check(label + ": six rounds go into the cylinder", loaded == 6, $"{loaded} of 6");
            if (opened && moved && loaded > 0)
                yield return Docs.Frame(run, "revolver_open", new[] { gun }, -gun.transform.right, Side(10f));
            yield return run.Arms.CloseAction(gun, ok => closed = ok);
            run.Check(label + ": the cylinder swings in", closed, $"the crane at {run.Arms.ActionPosition(gun):F2} of its swing");
            yield return FireOnce(run, label, gun);
            Remove(gun);
            yield return run.WaitGame(0.3f);
        }
    }
}
