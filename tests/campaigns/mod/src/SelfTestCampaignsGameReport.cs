// The game's own campaign and free play, written down as the player and the game see them: the report of suite
// "campaigns-game" with TubeKit and the test mod's campaigns, and of tests\campaigns\plain (the same file compiled
// without TubeKit). tests\campaigns\run_control.py runs both on fresh profiles and compares the two reports byte for
// byte. So this file names nothing of TubeKit's: it is compiled into a plugin that does not reference TubeKit.
//   the selector  the campaign screen's and free play's rows of the game's own campaigns, in order, with their names,
//                 descriptions, and pictures, the campaign picked when a screen opens, its loadout tiles, and free play's
//                 level tiles, as the panel draws them
//   the config    what the campaign screen's GetConfig gives for the game's campaign
//   the bake      the game's campaign's route (levels, level seeds, and weathers) for fixed run seeds, and free play's
//                 random level, seed, and weather for fixed seeds, made by the game's own FacilityRun
//   a level       the game's campaign started with run seed 4242 and its first level generated: every room by profile,
//                 grid position, layer, and rotation, and what the game spawned there (Floor): every loot roll's loot
//                 asset and item source and every item placed, from the game's own room reports, the VendOs' chips, the
//                 rooms' and halls' Sosigs by profile, and the civilians
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PCG;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TubeKitCampaignsReport
{
    internal static class GameReport
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        internal const string Module = "extref://footlong.base/";
        internal const string FileName = "game_report.json";
        static readonly int[] Seeds = { 0, 1, 777, 12345, -5, 2147483646 };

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

        static string T(object c, string field) => (F(c, field) as TMP_Text)?.text;
        static bool Game(ReferencableAsset a) => a != null && a.RefId.RefId != null && a.RefId.RefId.StartsWith(Module, StringComparison.Ordinal);
        static string Id(ReferencableAsset a) => a != null ? a.RefId.RefId : null;

        static List<object> Rows(Component screen)
        {
            var list = F(screen, "_campaignList");
            var c = F(list, "_campaignContainer") as Transform;
            var rows = new List<object>();
            for (int i = 0; c != null && i < c.childCount; i++)
            {
                var r = c.GetChild(i).GetComponent<CampaignItem>();
                if (r == null || !r.gameObject.activeSelf) continue;
                var camp = F(r, "_campaign") as FacilityCampaign;
                if (!Game(camp)) continue;
                var bg = F(r, "Background") as Image;
                rows.Add(new Dictionary<string, object>
                {
                    ["index"] = i, ["campaign"] = Id(camp), ["title"] = T(r, "TitleText"), ["description"] = T(r, "_descriptionText"),
                    ["picture"] = bg != null && bg.sprite != null && bg.gameObject.activeSelf ? bg.sprite.texture?.name : null,
                    ["ratio"] = bg != null && bg.GetComponent<AspectRatioFitter>() != null ? System.Math.Round(bg.GetComponent<AspectRatioFitter>().aspectRatio, 3) : -1,
                });
            }
            return rows;
        }

        static List<object> LoadoutTiles(Component screen)
        {
            var list = F(screen, "_loadoutList");
            var tiles = (F(list, "SpawnedItems") as IEnumerable)?.Cast<object>().Where(x => x is LoadoutGridItem g && g != null).ToList() ?? new List<object>();
            return tiles.Select(t =>
            {
                var root = F(t, "_costRoot") as GameObject;
                return (object)new Dictionary<string, object>
                {
                    ["loadout"] = Id(F(t, "_loadout") as FacilityLoadout), ["title"] = T(t, "TitleText"), ["locked"] = F(t, "_locked"),
                    ["cost"] = root != null && root.activeSelf ? T(t, "_costText") : null,
                };
            }).ToList();
        }

        static List<object> LevelTiles(Component screen)
        {
            var list = F(screen, "_levelList");
            var tiles = (F(list, "SpawnedItems") as IEnumerable)?.Cast<object>().Where(x => x is LevelGridItem g && g != null).ToList() ?? new List<object>();
            return tiles.Select(t => (object)new Dictionary<string, object>
            {
                ["level"] = Id(F(t, "_level") as FacilityLevel), ["title"] = T(t, "TitleText"), ["locked"] = F(t, "_locked"),
            }).ToList();
        }

        static string Route(FacilityRun run)
        {
            if (run.bakedCampaign != null)
                return string.Join(" ", run.bakedCampaign.SelectMany(b => b.levels).Select(l => l == null ? "null" : $"{l.GetLevel()?.name}:{l.seed}:{l.weather.RefId}"));
            var s = run.singleLevel;
            return s == null ? "none" : $"{s.GetLevel()?.name}:{s.seed}:{s.weather.RefId}";
        }

        static Dictionary<string, object> Config(FacilityRun.Config c) => new Dictionary<string, object>
        {
            ["mode"] = c.mode.RefId, ["campaign"] = c.campaign.RefId, ["loadout"] = c.loadout.RefId, ["multi"] = c.isMultiLevelRun,
            ["randomizeSeed"] = c.randomizeSeed, ["randomizeWeather"] = c.randomizeWeather, ["disableRepopulation"] = c.disableRepopulation,
        };

        // ------------------------------------------------------------------------------------------------ a floor
        static List<string> reports;

        static void OnLog(string message, string stack, LogType type)
        {
            if (reports != null && message != null && message.Contains("[LootGen] Room Report")) reports.Add(message);
        }

        /// <summary>starts collecting the game's room reports, which the loot spawner logs as each room fills</summary>
        internal static void WatchFloor()
        {
            reports = new List<string>();
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        /// <summary>
        /// what the game spawned on the floor now played, from the room reports collected since WatchFloor: "layout",
        /// "reports" (how many), "lootAssets" and "itemSources" (every roll's, in order), "placed" (every item placed,
        /// in order), "chips" (each VendO's chips' items), "sosigs" (the rooms' and halls' Sosigs by profile, in order),
        /// and "civilians" (how many live Sosigs have a profile of the level's civilian spawners). Items are named by
        /// their content path, as the room report names them
        /// </summary>
        internal static Dictionary<string, object> Floor()
        {
            Application.logMessageReceived -= OnLog;
            var got = reports ?? new List<string>();
            reports = null;
            var assets = new List<object>();
            var sources = new List<object>();
            var placed = new List<object>();
            foreach (var r in got)
                foreach (var raw in r.Split('\n'))
                {
                    var t = raw.Trim();
                    if (t.StartsWith("LootAsset: ", StringComparison.Ordinal)) assets.Add(t.Substring(11));
                    else if (t.StartsWith("ItemsSource: ", StringComparison.Ordinal)) sources.Add(t.Substring(13));
                    else if (t.StartsWith("Success: ", StringComparison.Ordinal))
                    {
                        var rest = t.Substring(9);
                        int cut = rest.IndexOf(" (", StringComparison.Ordinal);
                        placed.Add(cut >= 0 ? rest.Substring(0, cut) : rest);
                    }
                }
            var gen = Singleton<Facility>.I?.levelGen;
            var level = gen?.level;
            var rooms = level?.layout?.rooms;
            var chips = new List<object>();
            foreach (var v in UnityEngine.Object.FindObjectsByType<Vendo>(FindObjectsInactive.Include, FindObjectsSortMode.None).OrderBy(v => v.transform.position.x).ThenBy(v => v.transform.position.z))
            {
                var items = new List<string>();
                if (F(v, "_chipSockets") is CHIPSocket[] sockets)
                    foreach (var so in sockets)
                        if (so != null && so.CurrentChip != null)
                            items.AddRange(so.CurrentChip.StoredItems.Where(d => d != null).Select(d => d.RefId.ObjectPath));
                chips.Add(string.Join(" ", items));
            }
            var sosigs = level?.sosigs?.Select(x => (object)(x?.profile != null ? x.profile.name : "none")).ToList() ?? new List<object>();
            int civilians = 0;
            var creator = Facility.Run?.GetCurrentLevel()?.GetLevel()?.layout;
            var civ = new HashSet<SosigProfile>();
            for (var t = creator?.GetType(); t != null && t != typeof(ScriptableObject); t = t.BaseType)
                foreach (var f in t.GetFields(Any | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic || f.FieldType != typeof(LevelLayoutUtils.CivilianSpawner)) continue;
                    if (F(f.GetValue(creator), "profiles") is Array ps)
                        foreach (var p in ps)
                            if (F(p, "profile") is ExternalReference<SosigProfile> r && r.TryGetAsset(out var sp) && sp != null) civ.Add(sp);
                }
            var ai = Singleton<AIManager>.I;
            if (ai != null) civilians = ai.sosigs.Count(x => x != null && x.profile != null && civ.Contains(x.profile));
            return new Dictionary<string, object>
            {
                ["layout"] = rooms == null ? "no layout" : rooms.Count + " rooms: " + string.Join(" ", rooms.Select(r => $"{(r.profile != null ? r.profile.name : "none")}@{r.position.x},{r.position.y},{r.verticalPosition}r{r.rotation}")),
                ["reports"] = got.Count, ["lootAssets"] = assets, ["itemSources"] = sources, ["placed"] = placed, ["chips"] = chips,
                ["sosigs"] = sosigs, ["civilians"] = civilians,
            };
        }

        internal static IEnumerator Run(Action<string, bool, string> check, Action<string> log, Action<Dictionary<string, object>> done)
        {
            var report = new Dictionary<string, object> { ["format"] = 1, ["kind"] = "campaigns-game-report" };
            FacilityPanel panel = null;
            float t0 = Time.realtimeSinceStartup;
            while ((panel = UnityEngine.Object.FindFirstObjectByType<FacilityPanel>(FindObjectsInactive.Include)) == null && Time.realtimeSinceStartup - t0 < 120f) yield return null;
            check("the Hub has its Facility panel", panel != null, panel != null ? panel.name : "none");
            if (panel == null) { done(report); yield break; }
            for (var t = panel.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            for (int i = 0; i < 30; i++) yield return null;

            // the campaign screen
            panel.GoToCampaignScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var cs = F(panel, "_campaignScreen") as FacilityCampaignScreen;
            var gameCampaign = F(cs, "_campaign") as FacilityCampaign;
            report["campaignRows"] = Rows(cs);
            report["campaignPicked"] = Id(gameCampaign);
            report["campaignLoadouts"] = LoadoutTiles(cs);
            var config = cs.GetConfig();
            report["campaignConfig"] = Config(config);
            var campaignMode = config.mode;
            var loadout = config.loadout;
            check("the campaign screen opens on the game's campaign", Game(gameCampaign), Id(gameCampaign));

            // free play
            panel.GoToFreePlayScreen();
            for (int i = 0; i < 60; i++) yield return null;
            var fs = F(panel, "_freePlayScreen") as FacilityFreePlayScreen;
            report["freePlayRows"] = Rows(fs);
            report["freePlayPicked"] = Id(F(fs, "_campaign") as FacilityCampaign);
            report["freePlayLevels"] = LevelTiles(fs);
            report["freePlayLoadouts"] = LoadoutTiles(fs);
            var fconfig = fs.GetConfig();
            report["freePlayConfig"] = Config(fconfig);
            panel.GoToModeSelectionScreen();
            yield return null;

            // the game's own bake, for fixed seeds
            var routes = new List<object>();
            foreach (int seed in Seeds)
            {
                string r;
                try
                {
                    var c = new FacilityRun.Config { mode = campaignMode, isMultiLevelRun = true, campaign = ExternalReference.Create(gameCampaign.RefId.RefId),
                                                     loadout = loadout, randomizeSeed = false, seed = seed, randomizeWeather = true };
                    r = Route(new FacilityRun(c));
                }
                catch (Exception e) { r = "error: " + e.GetType().Name + ": " + e.Message; }
                routes.Add(seed + " " + r);
            }
            report["campaignRoutes"] = routes;
            var free = new List<object>();
            foreach (int seed in Seeds)
            {
                string r;
                try
                {
                    var c = new FacilityRun.Config { mode = fconfig.mode, isMultiLevelRun = false, campaign = ExternalReference.Create(gameCampaign.RefId.RefId),
                                                     loadout = fconfig.loadout, randomizeSeed = false, seed = seed, randomizeSingleLevel = true, randomizeWeather = true };
                    r = Route(new FacilityRun(c));
                }
                catch (Exception e) { r = "error: " + e.GetType().Name + ": " + e.Message; }
                free.Add(seed + " " + r);
            }
            report["freePlayRoutes"] = free;
            log("the game's campaign's routes: " + string.Join(" | ", routes));

            // the first level of the game's campaign, generated from run seed 4242
            var dest = F(panel, "_destination") as SceneDef;
            if (dest == null) { check("the panel names the Facility scene", false, "no _destination"); done(report); yield break; }
            var run = new FacilityRun.Config { mode = campaignMode, isMultiLevelRun = true, campaign = ExternalReference.Create(gameCampaign.RefId.RefId),
                                               loadout = loadout, randomizeSeed = false, seed = 4242, randomizeWeather = true };
            WatchFloor();
            Facility.StartRun(run);
            FLSceneManager.SceneTransitionAsync(dest, false, true);
            t0 = Time.realtimeSinceStartup;
            while (!(Singleton<Facility>.I != null && Singleton<Facility>.I.State == Facility.GameState.Playing) && Time.realtimeSinceStartup - t0 < 300f)
                yield return new WaitForSecondsRealtime(0.5f);
            bool playing = Singleton<Facility>.I != null && Singleton<Facility>.I.State == Facility.GameState.Playing;
            check("the game's campaign's first level is generated from run seed 4242", playing, playing ? $"{Time.realtimeSinceStartup - t0:F0} s" : "not in 300 s");
            if (playing)
            {
                var level = Facility.Run.GetCurrentLevel();
                var rooms = Singleton<Facility>.I.levelGen?.level?.layout?.rooms;
                var floor = Floor();
                report["level"] = new Dictionary<string, object>
                {
                    ["level"] = level.GetLevel()?.name, ["seed"] = level.seed, ["weather"] = level.weather.RefId,
                    ["rooms"] = rooms?.Select(r => $"{(r.profile != null ? r.profile.name : "none")}@{r.position.x},{r.position.y},{r.verticalPosition}r{r.rotation}").ToList(),
                    ["lootAssets"] = floor["lootAssets"], ["itemSources"] = floor["itemSources"], ["placed"] = floor["placed"],
                    ["chips"] = floor["chips"], ["sosigs"] = floor["sosigs"], ["civilians"] = floor["civilians"],
                };
                log($"the level of seed 4242: {level.GetLevel()?.name}, seed {level.seed}, {rooms?.Count ?? 0} rooms, {floor["reports"]} room reports, "
                    + $"{((List<object>)floor["placed"]).Count} items placed, {((List<object>)floor["sosigs"]).Count} Sosigs, {floor["civilians"]} civilians");
                check("the game's room reports of the level were read", (int)floor["reports"] > 0, floor["reports"] + " room reports");
            }
            done(report);
        }
    }
}
