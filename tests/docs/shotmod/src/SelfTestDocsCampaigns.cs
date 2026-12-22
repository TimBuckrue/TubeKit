// Suite "docs-campaigns": My Mod's campaign Deep Shift on the Hub's Facility panel (campaign-about.md, campaign-first.md,
// campaign-check-and-bake.md). My Mod reads tests\docs\shotmod\campaigns.json, the file campaign-first.md writes, for
// this suite only (DocsCode.Add), as the page's one line does: Mod.Campaigns.LoadFile("campaigns.json").
//   campaign_row   the campaign screen, Select Campaign: the game's campaign, Facility, first, Deep Shift under it on
//                  TubeKit's plain banner with its description, which fits its row on one line (the first trial's longer
//                  one ran out of the row)
//   loadouts       Deep Shift picked and its loadouts opened as the player opens them: Breacher with 1,500 in the
//                  game's own cost line, and the game's Scavenger with the game's own price
//   seed_locked    free play on Deep Shift, its first stage picked: the seed box shows the stage's fixed seed,
//                  1804289383, and is locked
// The Facility panel is reached and shown as the campaigns test mod does (tests\campaigns\mod: FindPanel, StandAtPanel,
// copied here, not TubeKit API): the player is put where a player stands to use it. The player's level, Money, and
// level unlocks are changed only in the runner's private save folder. Left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using TMPro;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsCampaigns
    {
        const string Id = "DeepShift", UpperReach = "FLevel_Bunker1_UpperReach";
        const int Stage1Seed = 1804289383, Price = 1500;
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

        static TubeMod My => MyModPlugin.I != null ? MyModPlugin.I.Mod : null;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            string why = Docs.SafeFolder(run);
            if (!run.Check("the game's data folder is the runner's private one: the level, Money, and unlocks may change", why == null, why ?? "")) yield break;
            if (!run.Check("TubeKit's custom campaigns are on", TubeFeatures.Campaigns.IsAvailable, TubeFeatures.Campaigns.ToString())) yield break;
            var handle = My != null ? My.Campaigns.All.FirstOrDefault(c => c.Definition != null && c.Definition.Id == Id) : null;
            if (!run.Check("My Mod read Deep Shift from campaigns.json, with no mistake", handle != null && handle.Status.IsAvailable,
                           handle == null ? "no campaign DeepShift: is campaigns.json staged beside the DLL?" : handle.Status.ToString())) yield break;
            SetLevel(1);
            Wallet(Price);
            OpenLevel(UpperReach);

            FacilityPanel panel = null;
            yield return FindPanel(run, p => panel = p);
            if (panel == null) yield break;
            bool shown = false;
            yield return StandAtPanel(run, panel, x => shown = x);
            if (!shown) yield break;
            yield return run.Guard("the campaign screen", CampaignScreen(run, panel, handle.ContentId));
            yield return run.Guard("free play", FreePlay(run, panel, handle.ContentId));
        }

        static IEnumerator CampaignScreen(SelfTestRun run, FacilityPanel panel, string contentId)
        {
            run.Stage("the campaign screen", 300f);
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = F(panel, "_campaignScreen") as FacilityCampaignScreen;
            var list = screen != null ? F(screen, "_campaignList") as CampaignList : null;
            var rows = Rows(list);
            var deep = rows.FirstOrDefault(r => IdOf(F(r, "_campaign") as FacilityCampaign) == contentId);
            if (!run.Check("the campaign screen lists Deep Shift after the game's campaign", deep != null && rows.IndexOf(deep) > 0,
                           string.Join(", ", rows.Select(Title)))) yield break;
            run.Check("Deep Shift's row shows its name and description", Title(deep) == "Deep Shift"
                      && (F(deep, "_descriptionText") as TMP_Text)?.text == "Three floors down. One way home.",
                      $"{Title(deep)} / {(F(deep, "_descriptionText") as TMP_Text)?.text}");
            yield return Docs.ScreenPicture(run, "campaign_row", screen.transform as RectTransform);
            int px = run.PixelsIn(F(deep, "TitleText") as TMP_Text);
            run.Check("the picture shows Deep Shift's name", px > 20, px + " pixels stand out");

            run.Stage("the loadouts", 120f);
            deep.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var loadouts = F(screen, "_loadoutList") as LoadoutList;
            var button = F(screen, "_loadoutButton") as FreeplayLoadoutButton;
            if (button != null) button.OnClick();
            for (int i = 0; i < 5; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            yield return null;
            var tiles = (F(loadouts, "SpawnedItems") as List<LoadoutGridItem>)?.Where(x => x != null).ToList() ?? new List<LoadoutGridItem>();
            run.Check("Deep Shift lists Breacher and the game's Scavenger", tiles.Count == 2 && Title(tiles[0]) == "Breacher"
                      && (F(tiles[1], "_loadout") as FacilityLoadout)?.name == "FLoadout_0_Scavenger", string.Join(" | ", tiles.Select(Title)));
            if (tiles.Count < 2) yield break;
            run.Check("Breacher's tile shows 1,500 in the game's own cost line", Cost(tiles[0]) == Price.ToString("N0"), Cost(tiles[0]) ?? "no cost shown");
            run.Check("the loadout overlay is open", tiles[0].gameObject.activeInHierarchy);
            yield return Docs.ScreenPicture(run, "loadouts", loadouts.transform as RectTransform);
            int cost = run.PixelsIn(F(tiles[0], "_costText") as TMP_Text);
            run.Check("the picture shows Breacher's price", cost > 20, cost + " pixels stand out");
            tiles[0].OnClick();
            for (int i = 0; i < 3; i++) yield return null;
            run.Check("with 1,500 Money, Breacher's run can start", screen.ReadyToGrind());
        }

        static IEnumerator FreePlay(SelfTestRun run, FacilityPanel panel, string contentId)
        {
            run.Stage("free play", 300f);
            panel.GoToFreePlayScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var screen = F(panel, "_freePlayScreen") as FacilityFreePlayScreen;
            var list = screen != null ? F(screen, "_campaignList") as CampaignList : null;
            var deep = Rows(list).FirstOrDefault(r => IdOf(F(r, "_campaign") as FacilityCampaign) == contentId);
            if (!run.Check("free play lists Deep Shift", deep != null, string.Join(", ", Rows(list).Select(Title)))) yield break;
            deep.OnClick();
            for (int i = 0; i < 10; i++) yield return null;
            var levels = F(screen, "_levelList") as LevelList;
            var tiles = (F(levels, "SpawnedItems") as List<LevelGridItem>)?.Where(x => x != null).ToList() ?? new List<LevelGridItem>();
            if (!run.Check("Deep Shift's three stages are the level choices", tiles.Count == 3, string.Join(" | ", tiles.Select(Title)))) yield break;
            tiles[0].OnClick();
            for (int i = 0; i < 5; i++) yield return null;
            var field = F(screen, "_seedEntry") as TextField;
            bool locked = field != null && (bool)Docs.T("CampaignHooks").GetMethods(Any).Single(m => m.Name == "SeedLocked" && m.GetParameters().Length == 1).Invoke(null, new object[] { field });
            run.Check("stage 1: the seed box shows 1804289383 and is locked", field != null && field.Value == Stage1Seed.ToString() && locked,
                      field == null ? "no seed box" : $"\"{field.Value}\", locked {locked}");
            yield return Docs.ScreenPicture(run, "seed_locked", screen.transform as RectTransform);
            int px = run.PixelsIn(F(field, "_valueText") as TMP_Text);
            run.Check("the picture shows the seed", px > 20, px + " pixels stand out");
            panel.GoToModeSelectionScreen();
        }

        // ------------------------------------------------------------------------------------------------ the panel
        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any | BindingFlags.DeclaredOnly);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }

        static string IdOf(ReferencableAsset a) => a != null ? a.RefId.RefId : "none";
        static string Title(Component c) => (F(c, "TitleText") as TMP_Text)?.text;

        static string Cost(Component t)
        {
            var root = F(t, "_costRoot") as GameObject;
            return root != null && root.activeSelf ? (F(t, "_costText") as TMP_Text)?.text : null;
        }

        static List<CampaignItem> Rows(CampaignList list)
        {
            var rows = new List<CampaignItem>();
            var c = list != null ? F(list, "_campaignContainer") as Transform : null;
            if (c == null) return rows;
            for (int i = 0; i < c.childCount; i++)
            {
                var r = c.GetChild(i).GetComponent<CampaignItem>();
                if (r != null && r.gameObject.activeSelf) rows.Add(r);
            }
            return rows;
        }

        static void SetLevel(int level)
        {
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<ExperienceManager.ExperienceSaveData>("footlong.base", "Experience");
            data.Experience = level > 1 ? 125 * level * (level - 1) : 0;
        }

        static void Wallet(int money)
        {
            EconomyManager.SubtractCurrency(EconomyManager.GetCurrencies());
            EconomyManager.AddCurrency(new Currencies { Money = money });
        }

        static void OpenLevel(string name)
        {
            foreach (var l in ContentLoadManager.GetAssetsOfType<FacilityLevel>())
                if (l.name == name && l.unlockFlag.TryGetAsset(out FacilityFlagDef f)) FlagManager.SetFlagValue(f, 1);
        }

        static IEnumerator FindPanel(SelfTestRun run, Action<FacilityPanel> done)
        {
            FacilityPanel panel = null;
            float t0 = Time.realtimeSinceStartup;
            while ((panel = UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include)) == null && Time.realtimeSinceStartup - t0 < 120f)
                yield return null;
            if (!run.Check("the Hub has its Facility panel", panel != null, panel != null ? panel.name : "no FacilityPanel in 120 s")) { done(null); yield break; }
            for (var t = panel.transform; t != null; t = t.parent)
                if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            for (int i = 0; i < 30; i++) yield return null;
            done(panel);
        }

        /// <summary>the player put where a player stands to use the panel, so the game's own UIVolume shows its canvas</summary>
        static IEnumerator StandAtPanel(SelfTestRun run, FacilityPanel panel, Action<bool> done)
        {
            UIVolume uv = null;
            foreach (var v in UnityEngine.Object.FindObjectsByType<UIVolume>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = F(v, "canvas") as Canvas;
                if (c != null && (panel.transform.IsChildOf(c.transform) || c.transform.IsChildOf(panel.transform))) { uv = v; break; }
            }
            if (!run.Check("the panel has the game's UIVolume that shows it to a player standing at it", uv != null)) { done(false); yield break; }
            var vol = uv.GetComponent<Volume>();
            var group = F(uv, "canvasGroup") as CanvasGroup;
            var target = vol.transform.TransformPoint(vol.shape == Volume.Shape.Box ? vol.boxBounds.center : vol.shapeCenter);
            var p = Singleton<Player>.I;
            var offset = p.Head.position - p.transform.position;
            var face = Vector3.ProjectOnPlane(panel.transform.position - target, Vector3.up);
            if (face.sqrMagnitude < 1e-4f) face = panel.transform.forward;
            try { p.Teleport(target - offset, face.normalized); } catch (Exception e) { run.Log("Teleport: " + e.Message); }
            float t0 = Time.realtimeSinceStartup;
            while (!(uv.canvasActive && (group == null || group.alpha > 0.99f)) && Time.realtimeSinceStartup - t0 < 10f) yield return null;
            for (int i = 0; i < 5; i++) yield return null;
            Canvas.ForceUpdateCanvases();
            bool shown = uv.canvasActive && (group == null || group.alpha > 0.99f);
            run.Check("standing at the panel, the game shows it", shown, $"alpha {(group != null ? group.alpha.ToString("F2") : "no group")}");
            done(shown);
        }
    }
}
