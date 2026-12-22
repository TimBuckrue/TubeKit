// Suites "campaigns-saves", "campaigns-quit", and "campaigns-quit-restart": a custom campaign and the game's own save
// files. They run only as steps of tests\saves\run_pair.py, with tests\campaigns\mod\config (mod items in saves on from
// the start), and the pair then starts the same save folder in the game without TubeKit (the plain check). Each run
// starts with a game magazine in the player's pocket, the Hub kit the player brings into the run:
//   campaigns-saves         a run of Proving from the Hub's panel, home by the Hub exit. The player's statistics (but their
//                           play time, which counts in the Hub too), the run history, and the levels' unlock flags are as
//                           before. The panel's own file names no mod with Proving picked, and TubeKit's record keeps the
//                           pick and the run
//   campaigns-quit          the statistics, the run history, and the unlock flags written down in the save folder
//                           (TubeKitTest\campaigns-quit.json, outside the game's files and TubeKit's), then a run of Proving
//                           started from the panel, and the game quit in the middle of the level
//   campaigns-quit-restart  the game started again on that save folder: it opens in the Hub with no run to resume, the
//                           game's files of a run in progress and of the panel's picks name no mod, and the statistics,
//                           run history, and unlock flags are as written down before the run
// This file is left out of a release build.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Newtonsoft.Json.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitCampaignsTest
{
    internal static class SavesSuite
    {
        static SelfTestRun R;
        static string Snapshot => Path.Combine(RecompPaths.PersistentDataPath, "TubeKitTest", "campaigns-quit.json");

        static IEnumerator Begin(SelfTestRun run, Action<bool> done)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = K.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? "");
            bool on = (bool)K.Static("SaveSwitch", "VaultBooted");
            run.Check("mod items in saves are on from the start (the pair's config)", on, "VaultBooted " + on);
            run.Check("TubeKit's custom campaigns are on", TubeFeatures.Campaigns.IsAvailable, TubeFeatures.Campaigns.ToString());
            done(why == null);
        }

        static IEnumerator StartProving(FacilityPanel panel, Action<bool> done)
        {
            R.Stage("Proving from the panel", 600f);
            // a game magazine in a pocket: the Hub kit the player brings, and the player's save the plain game loads after
            GameObject kit = null;
            yield return K.Pocketed(R, K.Base + "GPistol_9mm_17rd_Magazine", g => kit = g);
            R.Check("the player carries a game magazine in a pocket as their Hub kit", kit != null, kit != null ? kit.name : "none");
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.CampaignScreen(panel);
            var row = K.Row(K.Campaigns(screen), "Proving");
            if (!R.Check("Proving is on the panel", row != null, "")) { done(false); yield break; }
            row.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            bool ok = false;
            yield return K.Start(R, panel, "Proving's stage is generated and played", x => ok = x);
            if (ok) R.Check("the run is Proving's, in TubeKit's campaign mode", K.Run.config.campaign.RefId == K.CampaignId("Proving") && K.Run.config.mode.RefId == K.CampaignMode,
                            $"{K.Run.config.campaign.RefId} {K.Run.config.mode.RefId}");
            done(ok);
        }

        static void Files(string when)
        {
            string prefs = K.ProfileFile("FacilityPrefs");
            string progress = K.ProfileFile("FacilityRunInProgress");
            R.Check($"{when}: the game's file of the panel's picks names no mod", K.ModIds(prefs).Count == 0, prefs == null ? "no file" : string.Join(" ", K.ModIds(prefs)));
            R.Check($"{when}: the game's file of a run in progress names no mod and holds no run", K.ModIds(progress).Count == 0 && !Facility.IsRunInProgress(out _),
                    progress == null ? "no file" : (progress.Length > 300 ? progress.Substring(0, 300) : progress));
        }

        // ------------------------------------------------------------------------------------------------ a run home
        public static IEnumerator Run(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            K.SetLevel(1);
            string stats = K.Stats(), history = K.History(), unlocks = K.Unlocks();
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            yield return StartProving(panel, x => ok = x);
            if (!ok) yield break;
            run.Stage("home from Proving", 600f);
            var room = K.MainRoom();
            FacilityScoreboard board = null;
            yield return K.Leave(run, K.HubExit(room), "the Hub exit ends the run at the scoreboard", b => board = b);
            if (board == null) yield break;
            try { board.ButtonContinue(); } catch (Exception e) { run.Log("Continue: " + e.Message); }
            yield return run.WaitForHub(300f);
            yield return run.WaitGame(3f);
            run.Stage("the saves after the run", 300f);
            run.Check("the player's statistics are as before the run (but the play time)", K.Stats() == stats, K.Stats().Length > 600 ? K.Stats().Substring(0, 600) : K.Stats());
            run.Check("the run history is as before", K.History() == history, K.History());
            run.Check("no level was unlocked by the run", K.Unlocks() == unlocks, K.Unlocks());
            run.Check("TubeKit kept the run's events out of the statistics", K.Count("StatsKeptOut") > 0, K.Count("StatsKeptOut") + " kept out");
            // the panel's picks, written as the game writes them when the screen closes
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var row = K.Row(K.Campaigns(K.CampaignScreen(panel)), "Proving");
            if (row != null) row.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            panel.GoToModeSelectionScreen();
            yield return null;
            panel.SaveData.SaveImmediate();
            yield return run.WaitGame(0.5f);
            Files("after the run");
            var choice = K.Call("CampaignSaves", "ReadChoice");
            run.Check("TubeKit's record keeps the pick: Proving", choice != null && (string)K.F(choice, "Campaign") == K.CampaignId("Proving"),
                      choice == null ? "no record" : (string)K.F(choice, "Campaign"));
            var tally = K.Call("CampaignSaves", "ReadTally", K.CampaignId("Proving"));
            run.Check("TubeKit's record has Proving's run and its finish", (int)K.F(tally, "Runs") == 1 && (int)K.F(tally, "Finishes") == 1,
                      $"runs {K.F(tally, "Runs")}, finishes {K.F(tally, "Finishes")}");
        }

        // ------------------------------------------------------------------------------------------------ the quit
        public static IEnumerator Quit(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            K.SetLevel(1);
            var snap = new JObject { ["stats"] = K.Stats(), ["history"] = K.History(), ["unlocks"] = K.Unlocks() };
            Directory.CreateDirectory(Path.GetDirectoryName(Snapshot));
            File.WriteAllText(Snapshot, snap.ToString());
            run.Check("the statistics, run history, and unlock flags are written down for the restart", File.Exists(Snapshot), Snapshot);
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            yield return StartProving(panel, x => ok = x);
            if (!ok) yield break;
            yield return run.WaitGame(5f);
            run.Log("the suite ends in the middle of the level: the game quits as a player's game does");
        }

        public static IEnumerator QuitRestart(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            run.Stage("the restart after a quit mid-run", 300f);
            run.Check("the game opened in the Hub, not in a run", Singleton<Facility>.I == null, Singleton<Facility>.I != null ? "in the Facility" : "in the Hub");
            Files("after the quit");
            if (!run.Check("the record of before the run is there", File.Exists(Snapshot), Snapshot)) yield break;
            var snap = JObject.Parse(File.ReadAllText(Snapshot));
            run.Check("the player's statistics are as before the run (but the play time)", K.Stats() == (string)snap["stats"], K.Stats().Length > 600 ? K.Stats().Substring(0, 600) : K.Stats());
            run.Check("the run history is as before", K.History() == (string)snap["history"], K.History());
            run.Check("no level was unlocked by the run", K.Unlocks() == (string)snap["unlocks"], K.Unlocks());
            var tally = K.Call("CampaignSaves", "ReadTally", K.CampaignId("Proving"));
            run.Check("TubeKit's record has Proving's run, with no finish", (int)K.F(tally, "Runs") == 1 && (int)K.F(tally, "Finishes") == 0,
                      $"runs {K.F(tally, "Runs")}, finishes {K.F(tally, "Finishes")}");
        }
    }
}
