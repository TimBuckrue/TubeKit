// Suite "campaigns-run": real runs of Gauntlet, started from the Hub's own Facility panel as "hub-facility" starts the
// game's campaign (the panel's campaign screen, the rows and tiles clicked as the player clicks them, and GoToFacility,
// which grinds the player into the run). What is real: the panel, the price, the game's level generation from the run's
// seeds, its extraction rooms and exits, the scoreboard, its Continue and Restart, and the scene changes. What is called
// directly: an exit's own PlayerEntered (what the exit's grinder calls when it finishes with the player), the
// scoreboard's buttons, the gate's DestroyItems (what the gate does when the player stands in it), and the key card
// slot's own CanUnlockWith (what the slot asks of a card put in it).
//   run 1   stage 1, Upper Reach, its fixed seed: the price of 100 Money is charged once by the game's own code, and
//           no Meat, Mustard, or Metal, the Breacher's items
//           arrive (the game's own roll of the loadout's loot group, and the mod's magazines in the level), the Hub exit
//           is open with its gate armed (an item in a pocket is destroyed), the next exit leads to stage 2, and the key
//           card door to stage 3, signed "Back Door", refusing an L0 card and taking L1 and L2. Stage 2 (Upper Reach or
//           Infected Reach, random): no Hub exit, and the next exit leads to stage 4. Stage 4 (Upper Reach again,
//           random): the Hub exit's gate keeps an item in a pocket, no next exit, and a layout other than stage 1's
//   run 2   the scoreboard's Restart: charged once again, stage 1 has the very same layout as in run 1 (fixed), and the random
//           stages have other seeds. The key card door leads to stage 3, Infected Reach with its own fixed seed
// Then the suite returns to the Hub: no run is saved to resume, and TubeKit's record has the runs. Only in the runner's
// private save folder. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitCampaignsTest
{
    internal static class RunSuite
    {
        static SelfTestRun R;
        static string layout1, layout4;
        static int seed2, seed4;

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            string why = K.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: runs may be saved", why == null, why ?? "");
            if (why != null) yield break;
            K.SwitchOn(run);
            K.SetLevel(1);
            K.OpenLevels(K.UpperReach, K.InfectedReach);
            K.Wallet(1000, 100, 100, 100);
            string history = K.History();
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;

            run.Stage("Gauntlet with Breacher, from the panel", 600f);
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.CampaignScreen(panel);
            var row = K.Row(K.Campaigns(screen), "Gauntlet");
            if (!run.Check("Gauntlet is on the panel", row != null, string.Join(", ", K.Rows(K.Campaigns(screen)).Select(K.Title)))) yield break;
            row.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var tile = K.Tiles(K.Loadouts(screen)).FirstOrDefault(t => K.IdOf(K.F(t, "_loadout") as FacilityLoadout) == K.LoadoutId("Gauntlet", "Breacher"));
            if (!run.Check("Breacher is on the panel", tile != null, string.Join(" | ", K.Tiles(K.Loadouts(screen)).Select(K.Describe)))) yield break;
            tile.OnClick();
            yield return null;
            run.Check("the lever is ready for Breacher", screen.ReadyToGrind(), K.Four(K.Wallet()));
            var before = K.Wallet();
            bool ok = false;
            yield return K.Start(run, panel, "run 1, stage 1 is generated and played", x => ok = x);
            if (!ok) yield break;
            yield return run.Guard("run 1, stage 1", Stage1(before, true));
            yield return run.Guard("run 1, stage 2 and 4", Stages2And4());
            yield return run.Guard("run 2", Run2());
            run.Stage("back to the Hub", 300f);
            yield return run.ReturnToHub(240f);
            run.Check("no custom run is saved to resume", !Facility.IsRunInProgress(out _), "a run is in progress");
            run.Check("the run history has no line of the custom runs", K.History() == history, K.History());
            var tally = K.Call("CampaignSaves", "ReadTally", K.CampaignId("Gauntlet"));
            run.Check("TubeKit's record has Gauntlet's two runs, one finish, and stage 4 as its deepest",
                      (int)K.F(tally, "Runs") == 2 && (int)K.F(tally, "Finishes") == 1 && (int)K.F(tally, "DeepestStage") == 4,
                      $"runs {K.F(tally, "Runs")}, finishes {K.F(tally, "Finishes")}, deaths {K.F(tally, "Deaths")}, deepest {K.F(tally, "DeepestStage")}, best {K.F(tally, "BestScore")}");
        }

        static int[] Minus(int[] a, int money, int meat, int mustard, int metal) => new[] { a[0] - money, a[1] - meat, a[2] - mustard, a[3] - metal };

        // ------------------------------------------------------------------------------------------------ stage 1
        static IEnumerator Stage1(int[] before, bool first)
        {
            R.Stage(first ? "run 1, stage 1" : "run 2, stage 1", 600f);
            var run = K.Run;
            var mode = run.config.GetMode();
            R.Check("the run's config names TubeKit's campaign mode: campaign progress and save and quit off, the Hub kit brought",
                    run.config.mode.RefId == K.CampaignMode && mode != null && !mode.campaignProgress && !mode.canSaveAndQuit && mode.canBringEquipment && mode.payForLoadouts,
                    $"{run.config.mode.RefId}: progress {mode?.campaignProgress}, save and quit {mode?.canSaveAndQuit}, kit {mode?.canBringEquipment}");
            var after = K.Wallet();
            R.Check("the price is charged once: 100 Money, and no Meat, Mustard, or Metal", after.SequenceEqual(Minus(before, 100, 0, 0, 0)), $"{K.Four(before)} to {K.Four(after)}");
            var seeds = (List<string>)K.Static("CampaignSystem", "LastSeeds");
            R.Log("the route: " + string.Join(", ", seeds));
            R.Check("stage 1 is Upper Reach with its fixed seed", K.LevelName() == K.UpperReach && K.Current().seed == K.GauntletSeed1 && K.StageOf(K.Current()) == 1,
                    $"{K.LevelName()}, seed {K.Current().seed}, stage {K.StageOf(K.Current())}");
            var levels = run.bakedCampaign[0].levels;
            R.Check("the route has four stages: 3 is Infected Reach with its fixed seed, 4 Upper Reach",
                    levels.Length == 4 && levels[2].GetLevel()?.name == K.InfectedReach && levels[2].seed == K.GauntletSeed3 && levels[3].GetLevel()?.name == K.UpperReach,
                    string.Join(", ", levels.Select(l => $"{l.GetLevel()?.name}:{l.seed}")));
            if (first)
            {
                var eq = ((List<string>)K.Static("CampaignSystem", "LastEquipment")).ToList();
                string mag = CampaignsTestMod.I.Package.Item("CampMag").ContentId;
                var want = new[] { K.Base + "G17Gen3", K.Base + "GPistol_9mm_17rd_Magazine", K.Base + "GPistol_9mm_17rd_Magazine", mag, mag };
                R.Check("the starting equipment is Breacher's: a G17, two of its magazines, and two CampMag", eq.OrderBy(x => x).SequenceEqual(want.OrderBy(x => x)), string.Join(", ", eq));
                // the starting kit is in the pneumatic container, whose contents are inactive until it is opened: so every
                // object, active or not, and where it is
                int n = 0;
                float t0 = Time.realtimeSinceStartup;
                while ((n = Items(mag).Count) < 2 && Time.realtimeSinceStartup - t0 < 20f) yield return new WaitForSecondsRealtime(0.5f);
                var found = Items(mag);
                R.Check("both CampMag arrived in the loadout's pneumatic container", found.Count(x => x.inContainer) >= 2,
                        found.Count == 0 ? "none in the level" : string.Join(", ", found.Select(x => $"{x.path} ({(x.active ? "active" : "inactive")})")));
            }
            string layout = K.Layout();
            R.Log("stage 1's layout: " + layout);
            if (first) layout1 = layout;
            else R.Check("stage 1 has the very same layout as in run 1: the fixed seed holds", layout == layout1 && layout != "no layout", layout + " || " + layout1);
            var room = K.MainRoom();
            R.Log("stage 1's exits: " + K.Exits(room));
            if (!R.Check("stage 1 has its extraction room", room != null, room != null ? room.name : "none")) yield break;
            var hub = K.HubExit(room);
            var next = K.NextExit(room);
            var warps = K.Warps(room);
            R.Check("container: the Hub exit is open, with its gate", hub != null && !K.Locked(hub) && K.Gate(hub) != null, K.Exits(room) + "; " + K.GateOf(hub));
            R.Check("the next exit leads to stage 2", next != null && !K.Locked(next) && K.Dest(next) == levels[1], K.Exits(room));
            var door = warps.FirstOrDefault(w => K.Dest(w) != null);
            R.Check("the key card door leads to stage 3", door != null && K.Dest(door) == levels[2], K.Exits(room));
            if (door != null)
            {
                var signs = K.F(door, "signs") as LedSign[];
                string sign = signs != null && signs.Length > 0 ? signs[0].Text : null;
                R.Check("the key card door's sign reads stage 3's label and its level", sign == "Back Door - Infected Reach", sign ?? "no sign");
                Dictionary<string, bool> cards = null;
                yield return K.Cards(R, door, new[] { "SecCard_L0", "SecCard_L1", "SecCard_L2" }, c => cards = c);
                R.Check("the door refuses an L0 card and takes L1 and L2", cards != null && cards.TryGetValue("SecCard_L0", out var l0) && !l0
                        && cards.TryGetValue("SecCard_L1", out var l1) && l1 && cards.TryGetValue("SecCard_L2", out var l2) && l2,
                        cards == null ? "none" : string.Join(", ", cards.Select(kv => kv.Key + " " + kv.Value)));
            }
            if (first)
            {
                // the gate on the way home is the game's: it destroys what the player carries
                GameObject item = null;
                yield return K.Pocketed(R, K.Base + "GPistol_9mm_17rd_Magazine", g => item = g);
                int skipped = K.Count("GatesSkipped");
                bool had = item != null;
                if (had && K.Gate(hub) != null)
                {
                    K.Invoke(K.Gate(hub), "DestroyItems");
                    yield return R.WaitGame(0.5f);
                }
                R.Check("container: the gate destroys an item in the player's pocket, as the game's does", had && item == null,
                        !had ? "no item could be pocketed" : item == null ? "the item was destroyed" : "the item is still there");
                R.Check("TubeKit did not skip the gate", K.Count("GatesSkipped") == skipped, K.Count("GatesSkipped") + " skipped");
            }
        }

        static List<(string path, bool active, bool inContainer)> Items(string contentId)
        {
            var list = new List<(string, bool, bool)>();
            // the container keeps its items as stored storables (PneumaticContainer.GetStored), inactive roots of the scene
            // while it is closed, not as its children
            var stored = new HashSet<GameObject>();
            foreach (var c in UnityEngine.Object.FindObjectsByType<PneumaticContainer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                try { foreach (var st in c.GetStored()) if (st != null) stored.Add(st.gameObject); } catch (Exception) { }
            foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                try
                {
                    if (s == null || s.ItemDef.RefId != contentId) continue;
                    var parts = new List<string>();
                    for (var t = s.transform; t != null && parts.Count < 4; t = t.parent) parts.Insert(0, t.name);
                    bool inside = s.GetComponentInParent<PneumaticContainer>(true) != null;
                    for (var t = s.transform; t != null && !inside; t = t.parent) inside = stored.Contains(t.gameObject);
                    list.Add((string.Join("/", parts) + (inside ? " in the container" : " not stored in a container"), s.gameObject.activeInHierarchy, inside));
                }
                catch (Exception) { }
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ stages 2 and 4
        static IEnumerator Stages2And4()
        {
            R.Stage("run 1, to stage 2", 600f);
            var room = K.MainRoom();
            FacilityScoreboard board = null;
            yield return K.Leave(R, K.NextExit(room), "stage 1's next exit ends the level at the scoreboard", b => board = b);
            if (board == null) yield break;
            bool ok = false;
            yield return K.Continue(R, board, "the scoreboard's Continue leads to stage 2, generated and played", x => ok = x);
            if (!ok) yield break;
            var levels = K.Run.bakedCampaign[0].levels;
            seed2 = K.Current().seed;
            R.Check("stage 2 is Upper Reach or Infected Reach, with the run's own seed", K.StageOf(K.Current()) == 2 && (K.LevelName() == K.UpperReach || K.LevelName() == K.InfectedReach),
                    $"stage {K.StageOf(K.Current())}, {K.LevelName()}, seed {seed2}");
            room = K.MainRoom();
            R.Log("stage 2's exits: " + K.Exits(room));
            R.Check("none: stage 2 has no Hub exit", room != null && K.Locked(K.HubExit(room)) && K.Count("HubExitsClosed") >= 1, K.Exits(room));
            R.Check("stage 2's next exit skips stage 3 and leads to stage 4", room != null && K.Dest(K.NextExit(room)) == levels[3], K.Exits(room));
            R.Check("stage 2 has no key card door", room != null && K.Warps(room).All(w => K.Locked(w) || K.Dest(w) == null), K.Exits(room));

            R.Stage("run 1, to stage 4", 600f);
            yield return K.Leave(R, K.NextExit(room), "stage 2's next exit ends the level at the scoreboard", b => board = b);
            if (board == null) yield break;
            yield return K.Continue(R, board, "the scoreboard's Continue leads to stage 4, generated and played", x => ok = x);
            if (!ok) yield break;
            seed4 = K.Current().seed;
            layout4 = K.Layout();
            R.Log("stage 4's layout: " + layout4);
            R.Check("stage 4 is Upper Reach again, with a seed of its own", K.StageOf(K.Current()) == 4 && K.LevelName() == K.UpperReach && seed4 != K.GauntletSeed1,
                    $"stage {K.StageOf(K.Current())}, {K.LevelName()}, seed {seed4}");
            R.Check("the same level with another seed is another floor: stage 4's layout is not stage 1's", layout4 != layout1 && layout4 != "no layout", layout4);
            room = K.MainRoom();
            R.Log("stage 4's exits: " + K.Exits(room));
            var hub = K.HubExit(room);
            R.Check("everything: stage 4's Hub exit is open", hub != null && !K.Locked(hub), K.Exits(room));
            R.Check("the last stage has no next exit", room != null && (K.NextExit(room) == null || K.Locked(K.NextExit(room))), K.Exits(room));
            GameObject item = null;
            yield return K.Pocketed(R, K.Base + "GPistol_9mm_17rd_Magazine", g => item = g);
            int skipped = K.Count("GatesSkipped");
            bool had = item != null;
            if (had && K.Gate(hub) != null)
            {
                K.Invoke(K.Gate(hub), "DestroyItems");
                yield return R.WaitGame(0.5f);
            }
            R.Check("everything: the gate keeps the item in the player's pocket", had && item != null && K.Count("GatesSkipped") == skipped + 1,
                    $"{(!had ? "no item could be pocketed" : item != null ? "the item is kept" : "the item was destroyed")}, {K.Count("GatesSkipped")} skipped");
            if (item != null) UnityEngine.Object.Destroy(item);
        }

        // ------------------------------------------------------------------------------------------------ run 2
        static IEnumerator Run2()
        {
            R.Stage("run 1 home, run 2 from the scoreboard", 600f);
            var room = K.MainRoom();
            var first = K.Run;
            FacilityScoreboard board = null;
            yield return K.Leave(R, K.HubExit(room), "stage 4's Hub exit ends the run at the scoreboard", b => board = b);
            if (board == null) yield break;
            K.Wallet(1000, 100, 100, 100);
            var before = K.Wallet();
            try { board.ButtonRestartRun(); }
            catch (Exception e) { R.Check("the scoreboard's Restart starts run 2", false, e.Message); yield break; }
            bool ok = false;
            yield return K.WaitPlaying(R, "the scoreboard's Restart starts run 2, and its stage 1 is generated and played", x => ok = x);
            if (!ok) yield break;
            R.Check("run 2 is a new run of the same config", K.Run != first && K.Run.config == first.config, "");
            yield return Stage1(before, false);
            var levels = K.Run.bakedCampaign[0].levels;
            R.Check("the random stages have other seeds in run 2", levels[1].seed != seed2 && levels[3].seed != seed4,
                    $"stage 2: {seed2} then {levels[1].seed}, stage 4: {seed4} then {levels[3].seed}");

            R.Stage("run 2, the key card door to stage 3", 600f);
            room = K.MainRoom();
            var door = K.Warps(room).FirstOrDefault(w => K.Dest(w) != null);
            if (!R.Check("stage 1 has its key card door", door != null, K.Exits(room))) yield break;
            yield return K.Leave(R, door, "the key card door ends the level at the scoreboard", b => board = b);
            if (board == null) yield break;
            yield return K.Continue(R, board, "the scoreboard's Continue leads to stage 3, generated and played", x => ok = x);
            if (!ok) yield break;
            R.Check("stage 3 is Infected Reach with its fixed seed", K.StageOf(K.Current()) == 3 && K.LevelName() == K.InfectedReach && K.Current().seed == K.GauntletSeed3,
                    $"stage {K.StageOf(K.Current())}, {K.LevelName()}, seed {K.Current().seed}");
            room = K.MainRoom();
            R.Log("stage 3's exits: " + K.Exits(room));
            R.Check("stage 3's next exit leads to stage 4", room != null && K.Dest(K.NextExit(room)) == levels[3], K.Exits(room));
        }
    }
}
