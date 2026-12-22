// Suite "campaigns": the Hub's Facility panel with the test mod's three campaigns, without starting a run.
//   the selector  the campaign screen lists the game's campaign first, as the game lists it and picked by default, then
//                 Gauntlet, Proving, and Locked. Each of ours is drawn: Gauntlet's magenta and green banner, Proving's
//                 plain banner, counted on pictures of the rows. Locked says "Unlocks at level 20"
//   loadouts      Gauntlet lists its three loadouts: Breacher with its picture (counted on a picture) and its price of
//                 100 Money in the game's own cost line, Bare with no cost, and the game's Scavenger with the game's own
//                 cost. TubeKit adds nothing to the tiles or the loadout button. Picking the game's campaign again lists the
//                 game's loadouts as before (the game's own pick never sets CurrentCampaign: TubeKit's pick must undo)
//   the lever     held back below Breacher's 100 Money (the game's own check) whatever Meat, Mustard, and Metal the
//                 player has, and ready with exactly 100 Money and nothing else. Locked is held back below level 20
//   free play     the same rows. Gauntlet's stages are the level choices, "1 Gauntlet Gate" and so on, each open by its
//                 level's own unlock flag. The seed box shows stage 1's fixed seed and is locked (the keypad does not
//                 open), and stage 2's is open with the player's own text. Entry is free and no price is shown. The
//                 config names TubeKit's free play mode with the stage's level and seed. The game's file of the panel's
//                 picks names no mod and keeps the player's own seed text, and TubeKit's record keeps the pick
// The level, resources, and flags are changed only in the runner's private save folder. This file is left out of a
// release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.UI;

namespace TubeKitCampaignsTest
{
    internal static class PanelSuite
    {
        static SelfTestRun R;

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            string why = K.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: the level and resources may change", why == null, why ?? "");
            if (why != null) yield break;
            K.SwitchOn(run);
            K.SetLevel(1);
            FacilityPanel panel = null;
            yield return K.FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            bool shown = false;
            yield return K.StandAtPanel(run, panel, x => shown = x);
            yield return run.Guard("the campaign screen", CampaignScreen(panel));
            yield return run.Guard("free play", FreePlay(panel));
            K.SetLevel(1);
            K.Wallet(0, 0, 0, 0);
        }

        // ------------------------------------------------------------------------------------------------ the selector
        static IEnumerator CampaignScreen(FacilityPanel panel)
        {
            R.Stage("the selector", 300f);
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.CampaignScreen(panel);
            var list = K.Campaigns(screen);
            var rows = K.Rows(list);
            var game = ContentLoadManager.GetAssetsOfType<FacilityCampaign>().Where(c => c != null && c.RefId.RefId.StartsWith(K.Base, StringComparison.Ordinal)).ToList();
            string names = string.Join(", ", rows.Select(r => K.Title(r) + " (" + K.IdOf(K.Of(r)) + ")"));
            if (!R.Check("the selector lists the game's campaigns first, in the game's order, then Gauntlet, Proving, and Locked",
                         rows.Count == game.Count + 3 && rows.Take(game.Count).Select(K.Of).SequenceEqual(game)
                         && rows.Skip(game.Count).Select(r => K.IdOf(K.Of(r))).SequenceEqual(new[] { K.CampaignId("Gauntlet"), K.CampaignId("Proving"), K.CampaignId("Locked") }), names))
                yield break;
            var first = rows[0];
            var g = K.Of(first);
            R.Check("the game's row shows the game's name and description", K.Title(first) == g.displayName && K.Text(first, "_descriptionText") == g.description,
                    $"{K.Title(first)} / {K.Text(first, "_descriptionText")}");
            R.Check("the game's campaign is picked when the screen opens", K.Picked(screen) == g, K.IdOf(K.Picked(screen)));
            var gauntlet = K.Row(list, "Gauntlet");
            var proving = K.Row(list, "Proving");
            var locked = K.Row(list, "Locked");
            R.Check("Locked says it unlocks at level 20", K.Text(locked, "_descriptionText") == "Unlocks at level 20", K.Text(locked, "_descriptionText"));
            var gb = K.F(gauntlet, "Background") as Image;
            var pb = K.F(proving, "Background") as Image;
            var fit = gb != null ? gb.GetComponent<AspectRatioFitter>() : null;
            R.Check("Gauntlet's row has its banner, drawn whole", gb != null && gb.isActiveAndEnabled && gb.sprite != null && gb.sprite.name.Contains("Gauntlet banner")
                    && (fit == null || Mathf.Abs(fit.aspectRatio - 1024f / 228f) < 0.01f),
                    $"{(gb != null && gb.sprite != null ? gb.sprite.name : "no sprite")}, ratio {(fit != null ? fit.aspectRatio.ToString("F3") : "no fitter")}");
            R.Check("Proving's row has TubeKit's plain banner", pb != null && pb.isActiveAndEnabled && pb.sprite != null && pb.sprite.name == "TubeKit plain banner",
                    pb != null && pb.sprite != null ? pb.sprite.name : "no sprite");

            // the rows drawn: a picture of each, and its banner's own colours counted inside the row's picture
            yield return K.ScreenPicture(R, "row_game", first.transform as RectTransform);
            int gameDrawn = R.PixelsIn(K.F(first, "TitleText") as TMP_Text);
            R.Check("the game's row is drawn: its name stands out", gameDrawn > 20, gameDrawn + " pixels");
            yield return K.ScreenPicture(R, "row_gauntlet", gauntlet.transform as RectTransform);
            int magenta = R.PixelsIn(gb, K.Hue("magenta")), green = R.PixelsIn(gb, K.Hue("green"));
            R.Check("Gauntlet's banner is drawn in its row: magenta at the sides and the green band in the middle", magenta > 400 && green > 150, $"magenta {magenta}, green {green}");
            int name = R.PixelsIn(K.F(gauntlet, "TitleText") as TMP_Text);
            R.Check("Gauntlet's name is drawn over its banner", name > 20, name + " pixels");
            yield return K.ScreenPicture(R, "row_proving", proving.transform as RectTransform);
            int slate = R.PixelsIn(pb, K.Near(38, 46, 54, 18));
            R.Check("Proving's plain banner is drawn in its row", slate > 400, slate + " slate pixels");

            // the loadouts
            R.Stage("the loadouts", 300f);
            var loadouts = K.Loadouts(screen);
            var gameTiles = K.Tiles(loadouts).Select(K.Describe).ToList();
            R.Log("the game's campaign's loadouts: " + string.Join(" | ", gameTiles));
            var gameShape = K.Tiles(loadouts).Select(K.Shape).FirstOrDefault();
            var scavenger = K.Tiles(loadouts).FirstOrDefault(t => (K.F(t, "_loadout") as FacilityLoadout)?.name == "FLoadout_0_Scavenger");
            string gameScavenger = scavenger != null ? K.Cost(scavenger) : null;
            var gameButton = K.F(screen, "_loadoutButton") as FreeplayLoadoutButton;
            string buttonShape = gameButton != null ? K.Shape(gameButton) : null;
            gauntlet.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var tiles = K.Tiles(loadouts);
            R.Check("picking Gauntlet picks it on the screen", K.Picked(screen) == K.Of(gauntlet), K.IdOf(K.Picked(screen)));
            R.Check("Gauntlet lists its own loadouts: Breacher, Bare, and the game's Scavenger",
                    tiles.Count == 3 && K.IdOf(K.F(tiles[0], "_loadout") as FacilityLoadout) == K.LoadoutId("Gauntlet", "Breacher")
                    && K.IdOf(K.F(tiles[1], "_loadout") as FacilityLoadout) == K.LoadoutId("Gauntlet", "Bare")
                    && (K.F(tiles[2], "_loadout") as FacilityLoadout)?.name == "FLoadout_0_Scavenger",
                    string.Join(" | ", tiles.Select(K.Describe)));
            if (tiles.Count < 3) yield break;
            var breacher = tiles[0];
            // the price is Money only, in the game's own cost line, as the game's own loadouts show theirs
            R.Check("Breacher's price shows in the game's own cost line: 100", K.Cost(breacher) == K.Money(100), K.Describe(breacher));
            R.Check("Bare is free: its tile shows no cost", K.Cost(tiles[1]) == null, K.Describe(tiles[1]));
            R.Check("the game's Scavenger shows the game's own cost, as in the game's campaign", K.Cost(tiles[2]) == gameScavenger, $"{K.Describe(tiles[2])}, in the game's campaign {gameScavenger ?? "none"}");
            R.Check("TubeKit adds nothing to a loadout tile: each has the game's tile's parts", gameShape != null && tiles.All(t => K.Shape(t) == gameShape),
                    $"the game's tile {gameShape}; " + string.Join(" | ", tiles.Select(K.Shape)));
            // the tiles are in the loadout overlay, closed until the player presses the loadout button: open it as they do
            var button = K.F(screen, "_loadoutButton") as FreeplayLoadoutButton;
            if (button != null) button.OnClick();
            for (int i = 0; i < 5; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            R.Check("the loadout button opens the loadout overlay", breacher.gameObject.activeInHierarchy, breacher.gameObject.activeInHierarchy ? "open" : "the tiles are not shown");
            var bb = K.F(breacher, "Background") as Image;
            R.Check("Breacher's tile has its own picture", bb != null && bb.sprite != null && bb.sprite.name.Contains("Breacher"), bb?.sprite != null ? bb.sprite.name : "none");
            yield return K.ScreenPicture(R, "tile_breacher", breacher.transform as RectTransform);
            int yellow = R.PixelsIn(bb, K.Hue("yellow")), blue = R.PixelsIn(bb, K.Hue("blue"));
            R.Check("Breacher's picture is drawn on its tile", yellow > 300 && blue > 300, $"yellow {yellow}, blue {blue}");
            int costPx = R.PixelsIn(K.F(breacher, "_costText") as TMP_Text), titlePx = R.PixelsIn(K.F(breacher, "TitleText") as TMP_Text);
            R.Check("on the picture, Breacher's cost and name are each drawn", costPx > 20 && titlePx > 20, $"cost {costPx}, name {titlePx} pixels");

            // the lever
            R.Stage("the price and the lever", 120f);
            breacher.OnClick();
            for (int i = 0; i < 3; i++) yield return null;
            R.Check("the loadout button shows Breacher's price in the game's own cost line", button != null && K.Cost(button) == K.Money(100) && K.Shape(button) == buttonShape,
                    button == null ? "no button" : $"cost {K.Cost(button) ?? "none"}, parts {K.Shape(button)}, before {buttonShape}");
            var lever = K.F(panel, "lever") as RetractableLever;
            foreach (var (w, ready, what) in new[]
            {
                (new[] { 99, 30000, 30000, 30000 }, false, "99 Money and plenty of Meat, Mustard, and Metal"),
                (new[] { 100, 0, 0, 0 }, true, "exactly 100 Money and nothing else"),
            })
            {
                K.Wallet(w[0], w[1], w[2], w[3]);
                for (int i = 0; i < 3; i++) yield return null;
                bool r = screen.ReadyToGrind();
                R.Check($"with {what}, Breacher's run {(ready ? "can start" : "cannot start")} and the lever is {(ready ? "out" : "held back")}",
                        r == ready && (lever == null || lever.retracted == !ready), $"ready {r}, lever {(lever == null ? "not found" : lever.retracted ? "back" : "out")}, {K.Four(K.Wallet())}");
            }
            tiles[1].OnClick();
            K.Wallet(0, 0, 0, 0);
            yield return null;
            R.Check("Bare is free: ready with nothing", screen.ReadyToGrind(), K.Four(K.Wallet()));
            R.Check("the loadout button shows no cost for Bare", button == null || K.Cost(button) == null, button == null ? "no button" : K.Cost(button) ?? "none");

            // back to the game's campaign
            first.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var back = K.Tiles(loadouts).Select(K.Describe).ToList();
            R.Check("picking the game's campaign again picks it and lists the game's loadouts as before", K.Picked(screen) == g && back.SequenceEqual(gameTiles),
                    string.Join(" | ", back));
            var config = screen.GetConfig();
            var own = (ExternalReference<FacilityGameMode>)K.F(screen, "GameMode");
            R.Check("the game's campaign's run config names the game's own mode", config.mode.RefId == own.RefId, $"{config.mode.RefId}, the screen's {own.RefId}");
            R.Check("the game's campaign's run config names no mod", K.ModIds(config.mode.RefId + " " + config.campaign.RefId + " " + config.loadout.RefId).Count == 0,
                    $"{config.mode.RefId} {config.campaign.RefId} {config.loadout.RefId}");

            // the minimum level
            locked.OnClick();
            for (int i = 0; i < 5; i++) yield return null;
            bool at1 = screen.ReadyToGrind();
            K.SetLevel(20);
            yield return null;
            bool at20 = screen.ReadyToGrind();
            K.SetLevel(1);
            R.Check("Locked cannot start at level 1 and can at level 20", !at1 && at20, $"level 1 {at1}, level 20 {at20}");
            gauntlet.OnClick();
            for (int i = 0; i < 5; i++) yield return null;
            var c2 = screen.GetConfig();
            R.Check("Gauntlet's run config names TubeKit's campaign mode and the campaign", c2.mode.RefId == K.CampaignMode && c2.campaign.RefId == K.CampaignId("Gauntlet") && c2.isMultiLevelRun,
                    $"{c2.mode.RefId} {c2.campaign.RefId} multi {c2.isMultiLevelRun}");
        }

        // ------------------------------------------------------------------------------------------------ free play
        static IEnumerator FreePlay(FacilityPanel panel)
        {
            R.Stage("free play", 300f);
            panel.GoToFreePlayScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = K.FreePlayScreen(panel);
            var list = K.Campaigns(screen);
            var rows = K.Rows(list);
            R.Check("free play lists the same rows: the game's first, then Gauntlet, Proving, and Locked",
                    rows.Skip(rows.Count - 3).Select(r => K.IdOf(K.Of(r))).SequenceEqual(new[] { K.CampaignId("Gauntlet"), K.CampaignId("Proving"), K.CampaignId("Locked") })
                    && K.IdOf(K.Of(rows[0])).StartsWith(K.Base, StringComparison.Ordinal), string.Join(", ", rows.Select(K.Title)));
            var gauntlet = K.Row(list, "Gauntlet");
            if (gauntlet == null) yield break;
            gauntlet.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var levels = K.Levels(screen);
            var tiles = K.Tiles(levels);
            bool Open(string n) => ContentLoadManager.GetAssetsOfType<FacilityLevel>().First(l => l.name == n).IsUnlocked();
            bool ur = Open(K.UpperReach), ir = Open(K.InfectedReach);
            R.Log($"on this profile Upper Reach is {(ur ? "open" : "locked")} and Infected Reach {(ir ? "open" : "locked")}");
            R.Check("Gauntlet's four stages are the level choices, each open by its level's own unlock flag",
                    tiles.Count == 4 && tiles.Select(t => !(bool)K.F(t, "_locked")).SequenceEqual(new[] { ur, ur || ir, ir, ur }),
                    string.Join(" | ", tiles.Select(t => K.Title(t) + ((bool)K.F(t, "_locked") ? " (locked)" : ""))));
            K.OpenLevels(K.UpperReach, K.InfectedReach);
            levels.Refresh();
            for (int i = 0; i < 5; i++) yield return null;
            tiles = K.Tiles(levels);
            R.Check("with both levels open, the stages read 1 Gauntlet Gate, 2 Upper Reach or Infected Reach, 3 Back Door (its label), 4 Upper Reach",
                    tiles.Select(K.Title).SequenceEqual(new[] { "1 Gauntlet Gate", "2 Upper Reach or Infected Reach", "3 Back Door", "4 Upper Reach" }),
                    string.Join(" | ", tiles.Select(K.Title)));
            if (tiles.Count < 4) yield break;
            var loadoutTiles = K.Tiles(K.Loadouts(screen));
            R.Check("free play lists Gauntlet's loadouts with no price on any", loadoutTiles.Count == 3 && loadoutTiles.All(t => !((K.F(t, "_costRoot") as GameObject)?.activeSelf ?? false)),
                    string.Join(" | ", loadoutTiles.Select(K.Describe)));

            // the seed box
            R.Stage("the seed box", 120f);
            var field = K.F(screen, "_seedEntry") as TextField;
            var keypad = field != null ? K.F(field, "_keypad") as VirtualKeypad : null;
            bool Locked() => (bool)K.Call("CampaignHooks", "SeedLocked", field);
            tiles[1].OnClick();
            yield return null;
            field.Value = "my seed";
            tiles[0].OnClick();
            for (int i = 0; i < 3; i++) yield return null;
            R.Check("stage 1 (fixed): the box shows the creator's seed and is locked", field.Value == K.GauntletSeed1.ToString() && Locked(), $"\"{field.Value}\", locked {Locked()}");
            if (keypad != null) keypad.gameObject.SetActive(false);
            field.ShowKeypad();
            yield return null;
            R.Check("stage 1: the keypad does not open", keypad == null || !keypad.gameObject.activeSelf, keypad == null ? "no keypad" : (keypad.gameObject.activeSelf ? "open" : "closed"));
            var valueText = K.F(field, "_valueText") as TMP_Text;
            yield return K.ScreenPicture(R, "seed_locked", field.transform as RectTransform);
            int seedPx = R.PixelsIn(valueText);
            R.Check("stage 1: the creator's seed is drawn in the box", seedPx > 20, seedPx + " pixels");
            K.Wallet(0, 0, 0, 0);
            yield return null;
            var c1 = screen.GetConfig();
            R.Check("stage 1 can start with nothing: free play's entry is free", screen.ReadyToGrind(), K.Four(K.Wallet()));
            R.Check("stage 1's config: TubeKit's free play mode, Upper Reach, and the creator's seed, not a random one",
                    c1.mode.RefId == K.FreePlayMode && !c1.isMultiLevelRun && c1.singleLevel.GetAsset<FacilityLevel>()?.name == K.UpperReach && !c1.randomizeSeed && c1.seed == K.GauntletSeed1,
                    $"{c1.mode.RefId}, multi {c1.isMultiLevelRun}, {c1.singleLevel.RefId}, random {c1.randomizeSeed}, seed {c1.seed}");
            tiles[1].OnClick();
            for (int i = 0; i < 3; i++) yield return null;
            R.Check("stage 2 (random): the box is open with the player's own text again", field.Value == "my seed" && !Locked(), $"\"{field.Value}\", locked {Locked()}");
            field.ShowKeypad();
            yield return null;
            R.Check("stage 2: the keypad opens", keypad == null || keypad.gameObject.activeSelf, keypad == null ? "no keypad" : (keypad.gameObject.activeSelf ? "open" : "closed"));
            if (keypad != null) keypad.gameObject.SetActive(false);
            var c2 = screen.GetConfig();
            R.Check("stage 2's config: the player's seed, as the game hashes it", c2.mode.RefId == K.FreePlayMode && !c2.randomizeSeed && c2.seed == "my seed".DeterministicHash(),
                    $"{c2.mode.RefId}, random {c2.randomizeSeed}, seed {c2.seed}");

            // the panel's own file, written as the game writes it when the screen closes
            R.Stage("the panel's file", 120f);
            tiles[0].OnClick();
            yield return null;
            panel.GoToModeSelectionScreen();
            yield return null;
            panel.SaveData.SaveImmediate();
            yield return R.WaitGame(0.5f);
            string file = K.ProfileFile("FacilityPrefs") ?? "";
            R.Check("the game's file of the panel's picks names no mod, and keeps the player's own seed text", file.Length > 0 && K.ModIds(file).Count == 0 && file.Contains("\"my seed\""),
                    file.Length > 400 ? file.Substring(0, 400) : file);
            R.Check("the picks in memory are as the player left them", panel.SaveData.freeplaySeed == "my seed", panel.SaveData.freeplaySeed);
            var choice = K.Call("CampaignSaves", "ReadChoice");
            string fc = choice != null ? (string)K.F(choice, "FreePlayCampaign") : null;
            int fs = choice != null ? (int)K.F(choice, "FreePlayStage") : 0;
            R.Check("TubeKit's record keeps the pick: Gauntlet, stage 1", fc == K.CampaignId("Gauntlet") && fs == 1, $"{fc} stage {fs}");
        }
    }
}
