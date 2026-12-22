// Suite "campaigns-free": Gauntlet's stage 2 played in free play, started from the Hub's own Facility panel, and then
// the game's own free play of the game's campaign on the same profile, measured the same way. Stage 2 has a random
// seed, so the player's own seed text is used, as the game hashes it, and its extract rule (none) and its next stage do
// not apply in free play: the Hub exit is open and there is no next exit or key card door. The run is free play's:
// TubeKit's copy of the game's free play mode (no Hub kit, free loadouts, nothing kept, no run experience).
// What a run leaves behind is measured, not assumed. The game's Facility work orders count in free play too (by
// design), and they pay experience, resources, and items when they complete. So for each run:
// the change in experience, resources, and the InVentO's items, against the rewards of the work orders completed
// meanwhile (seen in the game's own CompleteWorkOrder), and the level-up rewards the game pays when that experience
// crosses a level (seen in the game's own ShowLevelReward: in run 3 a work order's 100 experience took the profile from
// 150 to 250, level 2, whose reward is 200 Money). The run itself must add nothing beyond those, for Gauntlet's stage as
// for the game's own free play. The exit is the exit's own PlayerEntered and the scoreboard's Continue, as in
// "campaigns-run". Only in the runner's private save folder. This file is left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitCampaignsTest
{
    internal static class FreeSuite
    {
        static SelfTestRun R;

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
            K.Wallet(500, 50, 50, 50);
            yield return run.WaitGame(1f);
            string history = K.History();
            int runs = (int)K.F(K.Call("CampaignSaves", "ReadTally", K.CampaignId("Gauntlet")), "Runs");
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;

            int[] gauntlet = null, game = null;
            yield return run.Guard("Gauntlet's stage 2 in free play", Gauntlet(panel, r => gauntlet = r));
            run.Check("the run history has no line of it", K.History() == history, K.History());
            int after = (int)K.F(K.Call("CampaignSaves", "ReadTally", K.CampaignId("Gauntlet")), "Runs");
            run.Check("TubeKit's record counts campaign runs only, not free play", after == runs, $"{runs} to {after}");
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            yield return run.Guard("the game's own free play", GameFreePlay(panel, r => game = r));
            if (gauntlet != null && game != null)
                run.Check("as the game does: the run itself left the same, nothing, in Gauntlet's free play as in the game's own",
                          gauntlet.SequenceEqual(game) && gauntlet.All(x => x == 0), $"beyond the work orders: Gauntlet {string.Join(", ", gauntlet)}, the game's {string.Join(", ", game)} (experience, Money, Meat, Mustard, Metal, items)");
        }

        /// <summary>what a run left beyond the work orders' rewards: experience, Money, Meat, Mustard, Metal, InVentO items</summary>
        static IEnumerator Measure(string what, Func<IEnumerator> play, Action<int[]> done)
        {
            int xp = K.Experience(), items = K.InventoryItems();
            var wallet = K.Wallet();
            K.WatchWorkOrders(R);
            bool ok = false;
            yield return Wrap(play(), x => ok = x);
            if (!ok) { done(null); yield break; }
            var w = K.Wallet();
            int[] left =
            {
                K.Experience() - xp - K.WoXp, w[0] - wallet[0] - K.WoMoney - K.LvMoney, w[1] - wallet[1] - K.WoMeat, w[2] - wallet[2] - K.WoMustard - K.LvMustard,
                w[3] - wallet[3] - K.WoMetal, K.InventoryItems() - items - K.WoItems,
            };
            R.Check($"{what}: no experience, resources, or items beyond the work orders' rewards and the level-up rewards their experience reached",
                    left.All(x => x == 0),
                    $"experience {xp} to {K.Experience()}, {K.Four(wallet)} to {K.Four(w)}, InVentO items {items} to {K.InventoryItems()}; {K.WorkOrders()}");
            done(left);
        }

        static IEnumerator Wrap(IEnumerator e, Action<bool> done)
        {
            bool ok = false;
            while (true)
            {
                object cur;
                try
                {
                    if (!e.MoveNext()) break;
                    cur = e.Current;
                }
                catch (Exception x) { R.Log("the run: " + x); done(false); yield break; }
                if (cur is bool b) { ok = b; continue; }
                yield return cur;
            }
            done(ok);
        }

        /// <summary>a free play run started from the panel's free play screen, left by the Hub exit; yields true when home</summary>
        static IEnumerator Home(FacilityPanel panel, string what)
        {
            bool ok = false;
            yield return K.Start(R, panel, what + " is generated and played", x => ok = x);
            if (!ok) { yield return false; yield break; }
            var room = K.MainRoom();
            FacilityScoreboard board = null;
            yield return K.Leave(R, K.HubExit(room), what + ": the Hub exit ends the level at the scoreboard", b => board = b);
            if (board == null) { yield return false; yield break; }
            try { board.ButtonContinue(); } catch (Exception e) { R.Log("Continue: " + e.Message); }
            yield return R.WaitForHub(300f);
            yield return R.WaitGame(2f);
            yield return true;
        }

        // ------------------------------------------------------------------------------------------------ Gauntlet
        static IEnumerator Gauntlet(FacilityPanel panel, Action<int[]> done)
        {
            R.Stage("Gauntlet's stage 2 in free play, from the panel", 900f);
            panel.GoToFreePlayScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.FreePlayScreen(panel);
            var row = K.Row(K.Campaigns(screen), "Gauntlet");
            if (!R.Check("Gauntlet is in free play", row != null, string.Join(", ", K.Rows(K.Campaigns(screen)).Select(K.Title)))) yield break;
            row.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var tiles = K.Tiles(K.Levels(screen));
            if (!R.Check("Gauntlet's stages are listed", tiles.Count == 4, string.Join(" | ", tiles.Select(K.Title)))) yield break;
            tiles[1].OnClick();
            yield return null;
            var field = K.F(screen, "_seedEntry") as TextField;
            field.Value = "tubekit";
            var wallet = K.Wallet();
            R.Check("free play is ready with its loadout, at no price", screen.ReadyToGrind(), K.Four(K.Wallet()));
            yield return Measure("Gauntlet's stage 2 in free play", () => Checked(panel, wallet), done);
        }

        static IEnumerator Checked(FacilityPanel panel, int[] wallet)
        {
            bool ok = false;
            yield return K.Start(R, panel, "stage 2 is generated and played in free play", x => ok = x);
            if (!ok) { yield return false; yield break; }
            R.Stage("the free play run", 300f);
            var r = K.Run;
            var mode = r.config.GetMode();
            R.Check("the run's config names TubeKit's free play mode, one level, free play's rules",
                    r.config.mode.RefId == K.FreePlayMode && !r.config.isMultiLevelRun && mode != null && !mode.canBringEquipment && !mode.payForLoadouts
                    && !mode.keepExtractedLoot && !mode.campaignProgress && !mode.earnXP,
                    $"{r.config.mode.RefId}, multi {r.config.isMultiLevelRun}, kit {mode?.canBringEquipment}, pay {mode?.payForLoadouts}, keep {mode?.keepExtractedLoot}, xp {mode?.earnXP}");
            R.Check("entry is free: no resource was charged at the start", K.Wallet().SequenceEqual(wallet.Select((x, i) => x + new[] { K.WoMoney, K.WoMeat, K.WoMustard, K.WoMetal }[i])),
                    $"{K.Four(wallet)} to {K.Four(K.Wallet())}; {K.WorkOrders()}");
            R.Check("the level is one of stage 2's, with the player's seed as the game hashes it",
                    (K.LevelName() == K.UpperReach || K.LevelName() == K.InfectedReach) && K.Current().seed == "tubekit".DeterministicHash(),
                    $"{K.LevelName()}, seed {K.Current().seed}, the hash {"tubekit".DeterministicHash()}");
            var room = K.MainRoom();
            R.Log("the exits: " + K.Exits(room));
            R.Check("stage 2's extract none does not apply in free play: the Hub exit is open", room != null && !K.Locked(K.HubExit(room)), K.Exits(room));
            R.Check("nor its next stage or a key card door", room != null && (K.NextExit(room) == null || K.Locked(K.NextExit(room)))
                    && K.Warps(room).All(w => K.Locked(w)), K.Exits(room));
            R.Stage("home from free play", 600f);
            FacilityScoreboard board = null;
            yield return K.Leave(R, K.HubExit(room), "the Hub exit ends the level at the scoreboard", b => board = b);
            if (board == null) { yield return false; yield break; }
            try { board.ButtonContinue(); } catch (Exception e) { R.Log("Continue: " + e.Message); }
            yield return R.WaitForHub(300f);
            yield return R.WaitGame(2f);
            yield return true;
        }

        // ------------------------------------------------------------------------------------------------ the game's own
        static IEnumerator GameFreePlay(FacilityPanel panel, Action<int[]> done)
        {
            R.Stage("the game's own free play, measured the same way", 900f);
            panel.GoToFreePlayScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.FreePlayScreen(panel);
            var rows = K.Rows(K.Campaigns(screen));
            var row = rows.FirstOrDefault(x => K.IdOf(K.Of(x)).StartsWith(K.Base, StringComparison.Ordinal));
            if (!R.Check("the game's campaign is in free play", row != null, string.Join(", ", rows.Select(K.Title)))) yield break;
            row.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var tile = K.Tiles(K.Levels(screen)).FirstOrDefault(t => (K.F(t, "_level") as FacilityLevel)?.name == K.InfectedReach && !(bool)K.F(t, "_locked"))
                       ?? K.Tiles(K.Levels(screen)).FirstOrDefault(t => !(bool)K.F(t, "_locked"));
            if (!R.Check("a level of the game's campaign is open in free play", tile != null, string.Join(" | ", K.Tiles(K.Levels(screen)).Select(K.Title)))) yield break;
            tile.OnClick();
            yield return null;
            (K.F(screen, "_seedEntry") as TextField).Value = "tubekit";
            R.Check("the game's free play runs in the game's own mode", screen.GetConfig().mode.RefId.StartsWith(K.Base, StringComparison.Ordinal), screen.GetConfig().mode.RefId);
            yield return Measure("the game's own free play", () => Home(panel, "the game's own free play"), done);
        }
    }
}
