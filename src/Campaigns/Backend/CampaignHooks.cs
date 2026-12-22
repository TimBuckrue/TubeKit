// The patches custom campaigns need, all in one Harmony instance: when one is missing on a game build, every one is taken
// out and campaigns are off with one warning (CampaignSystem.Boot). Every patch acts only on a row, a list, or a run of
// TubeKit's, and lets the game's own code run untouched otherwise.
//
//  the selector  CampaignList.SetCampaign: the game's never sets CurrentCampaign (build v200596), which never matters with
//                one campaign: a pick that involves a row of TubeKit's is made here, the game's own pick is the game's.
//                CampaignItem.Setup: the banner, drawn whole (the fitter at the picture's ratio), and "Unlocks at level N"
//  loadouts      LoadoutList.Refresh lists the campaign's own loadouts for a campaign of TubeKit's. LoadoutGridItem.Setup
//                and FreeplayLoadoutButton.SetLoadout: the loadout's picture. Its price is Money only, which the game's
//                own cost line shows and the game's own code checks and charges, as for its own loadouts
//  the lever     FacilityCampaignScreen.ReadyToGrind holds the lever back below the minimum level
//  the run      FacilityCampaignScreen.GetConfig and FacilityFreePlayScreen.GetConfig: TubeKit's mode, and in free play the
//                stage, its level, and its seed. FacilityRun's constructor: each fixed stage's seed, level pick, and weather
//  the route     FacilityRun.GetNextLevel: the stage's next. FacilityExtractRoom.Start: the Hub exit by the stage's extract
//                rule. ItemDestroyerGate.DestroyItems: off for everything. The key card door is the biome's own warp
//  labels        TitleCard.ShowCoroutine and FacilityLevelExit.GetLevelSignString: the stage's label
//  free play     LevelList.Refresh lists the stages, LevelGridItem.OnClick picks one, FreeplayLevelButton.SetLevel shows its
//                label and locks the seed box for a fixed stage (TextField.ShowKeypad), SavePrefs keeps the player's text
//  progress      PlayStatsManager.OnEventTracked and Facility.SaveRunHistory do nothing in a run of TubeKit's, and
//                Facility.SaveInProgressRun never saves one (CampaignSaves guards the files themselves)
//  loot, enemies a stage's loot table and enemies while it generates and plays (CampaignStageGame)
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TubeKit.Backend
{
    internal static class CampaignHooks
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        sealed class Box<T> { internal T Value; }

        static readonly ConditionalWeakTable<CampaignList, Box<FacilityCampaign>> selected = new ConditionalWeakTable<CampaignList, Box<FacilityCampaign>>();
        static readonly ConditionalWeakTable<LevelList, Box<int>> listStage = new ConditionalWeakTable<LevelList, Box<int>>();
        static readonly ConditionalWeakTable<LevelGridItem, Box<int>> itemStage = new ConditionalWeakTable<LevelGridItem, Box<int>>();
        static readonly ConditionalWeakTable<TextField, Box<string>> lockedSeed = new ConditionalWeakTable<TextField, Box<string>>();

        static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();
        static MethodInfo listInit, clearLoadouts, clearLevels, randomWeather, levelSetter, loadoutSetter;

        // ------------------------------------------------------------------------------------------------ reflection
        static FieldInfo Fld(Type t, string name)
        {
            string key = t.FullName + "." + name;
            if (fields.TryGetValue(key, out var f)) return f;
            for (var x = t; x != null && f == null; x = x.BaseType) f = x.GetField(name, Any | BindingFlags.DeclaredOnly);
            if (f == null) throw new MissingFieldException(t.Name, name);
            fields[key] = f;
            return f;
        }

        internal static T Get<T>(object o, string name) where T : class => o == null ? null : Fld(o.GetType(), name).GetValue(o) as T;

        static object GetValue(object o, string name) => Fld(o.GetType(), name).GetValue(o);

        static void SetValue(object o, string name, object v) => Fld(o.GetType(), name).SetValue(o, v);

        /// <summary>a panel screen's game mode (the game's field is protected internal)</summary>
        internal static FacilityGameMode ModeOf(FacilityPanelScreen screen)
        {
            if (screen == null) return null;
            var r = (ExternalReference<FacilityGameMode>)Fld(typeof(FacilityPanelScreen), "GameMode").GetValue(screen);
            return r.IsEmpty ? null : r.GetAsset();
        }

        // ------------------------------------------------------------------------------------------------ patching
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(Harmony h)
        {
            // every member the patches read, so a game update turns campaigns off here rather than mid-run
            var need = new (Type, string)[]
            {
                (typeof(CampaignItem), "_descriptionText"), (typeof(CampaignItem), "Background"), (typeof(CampaignItem), "TitleText"),
                (typeof(LoadoutList), "_screen"), (typeof(LoadoutList), "_loadoutPrefab"), (typeof(LoadoutList), "_loadoutContainer"),
                (typeof(LoadoutList), "SpawnedItems"), (typeof(LoadoutList), "showLockedItems"), (typeof(LoadoutList), "_campaignList"),
                (typeof(LoadoutGridItem), "_locked"),
                (typeof(FacilityCampaignScreen), "_campaignList"), (typeof(FacilityCampaignScreen), "_loadoutList"),
                (typeof(FacilityCampaignScreen), "_loadout"), (typeof(FacilityCampaignScreen), "_campaign"), (typeof(FacilityCampaignScreen), "_loadoutButton"),
                (typeof(FacilityFreePlayScreen), "_campaignList"), (typeof(FacilityFreePlayScreen), "_loadoutList"), (typeof(FacilityFreePlayScreen), "_levelList"),
                (typeof(FacilityFreePlayScreen), "_seedEntry"), (typeof(FacilityFreePlayScreen), "_campaign"), (typeof(FacilityFreePlayScreen), "_loadout"),
                (typeof(LevelList), "_screen"), (typeof(LevelList), "_levelPrefab"), (typeof(LevelList), "_levelContainer"),
                (typeof(LevelGridItem), "_list"), (typeof(LevelGridItem), "_locked"), (typeof(LevelGridItem), "TitleText"),
                (typeof(FreeplayLevelButton), "TitleText"), (typeof(TextField), "_valueText"),
                (typeof(FacilityExtractRoom), "hubExit"), (typeof(FacilityExtractRoom), "lockHubExitWhenNextLevelAvailable"), (typeof(FacilityExtractRoom), "roomType"),
            };
            foreach (var (t, n) in need) Fld(t, n);
            listInit = AccessTools.Method(typeof(CampaignList), "Init") ?? throw new MissingMethodException("CampaignList", "Init");
            clearLoadouts = AccessTools.Method(typeof(LoadoutList), "ClearOptions") ?? throw new MissingMethodException("SelectionList", "ClearOptions");
            clearLevels = AccessTools.Method(typeof(LevelList), "ClearOptions") ?? throw new MissingMethodException("SelectionList", "ClearOptions");
            Fld(typeof(FacilityPanelScreen), "GameMode");
            Fld(typeof(LoadoutList), "OnLoadoutChanged");
            Fld(typeof(LevelList), "OnLevelChanged");
            randomWeather = AccessTools.Method(typeof(FacilityRun), "GetRandomWeather", new[] { typeof(FacilityLevel), typeof(int) }) ?? throw new MissingMethodException("FacilityRun", "GetRandomWeather");
            levelSetter = AccessTools.PropertySetter(typeof(LevelList), nameof(LevelList.CurrentLevel)) ?? throw new MissingMethodException("LevelList", "CurrentLevel");
            loadoutSetter = AccessTools.PropertySetter(typeof(LoadoutList), nameof(LoadoutList.CurrentLoadout)) ?? throw new MissingMethodException("LoadoutList", "CurrentLoadout");

            void P(Type t, string method, Type[] args, string prefix = null, string postfix = null, string finalizer = null)
            {
                var m = args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
                if (m == null) throw new MissingMethodException(t.Name, method);
                h.Patch(m, prefix == null ? null : new HarmonyMethod(typeof(CampaignHooks), prefix),
                        postfix == null ? null : new HarmonyMethod(typeof(CampaignHooks), postfix),
                        finalizer: finalizer == null ? null : new HarmonyMethod(typeof(CampaignHooks), finalizer));
            }

            P(typeof(CampaignList), nameof(CampaignList.SetCampaign), new[] { typeof(FacilityCampaign) }, prefix: nameof(BeforeSetCampaign));
            P(typeof(CampaignItem), nameof(CampaignItem.Setup), new[] { typeof(FacilityCampaign), typeof(CampaignList) }, postfix: nameof(AfterCampaignItem));
            P(typeof(LoadoutList), nameof(LoadoutList.Refresh), Type.EmptyTypes, prefix: nameof(BeforeLoadoutRefresh));
            P(typeof(LoadoutGridItem), nameof(LoadoutGridItem.Setup), new[] { typeof(FacilityLoadout), typeof(FacilityGameMode), typeof(LoadoutList) }, postfix: nameof(AfterLoadoutItem));
            P(typeof(FreeplayLoadoutButton), nameof(FreeplayLoadoutButton.SetLoadout), new[] { typeof(FacilityLoadout), typeof(FacilityGameMode) }, postfix: nameof(AfterLoadoutButton));
            P(typeof(FacilityCampaignScreen), nameof(FacilityCampaignScreen.GetConfig), Type.EmptyTypes, postfix: nameof(AfterCampaignConfig));
            P(typeof(FacilityCampaignScreen), nameof(FacilityCampaignScreen.ReadyToGrind), Type.EmptyTypes, postfix: nameof(AfterCampaignReady));
            P(typeof(FacilityCampaignScreen), "Start", Type.EmptyTypes, postfix: nameof(AfterCampaignScreenStart));
            P(typeof(FacilityFreePlayScreen), nameof(FacilityFreePlayScreen.GetConfig), Type.EmptyTypes, postfix: nameof(AfterFreePlayConfig));
            P(typeof(FacilityFreePlayScreen), nameof(FacilityFreePlayScreen.ReadyToGrind), Type.EmptyTypes, postfix: nameof(AfterFreePlayReady));
            P(typeof(FacilityFreePlayScreen), "Start", Type.EmptyTypes, postfix: nameof(AfterFreePlayScreenStart));
            P(typeof(FacilityFreePlayScreen), "SavePrefs", Type.EmptyTypes, prefix: nameof(BeforeFreePlaySave), finalizer: nameof(AfterFreePlaySave));
            P(typeof(LevelList), nameof(LevelList.Refresh), Type.EmptyTypes, prefix: nameof(BeforeLevelRefresh));
            P(typeof(LevelGridItem), nameof(LevelGridItem.OnClick), Type.EmptyTypes, prefix: nameof(BeforeLevelClick));
            P(typeof(LevelGridItem), "CheckHighlight", new[] { typeof(FacilityLevel) }, postfix: nameof(AfterLevelHighlight));
            Fld(typeof(LevelGridItem), "_highlight");
            P(typeof(FreeplayLevelButton), nameof(FreeplayLevelButton.SetLevel), new[] { typeof(FacilityLevel) }, postfix: nameof(AfterLevelButton));
            P(typeof(TextField), nameof(TextField.ShowKeypad), Type.EmptyTypes, prefix: nameof(BeforeKeypad));
            var ctor = AccessTools.Constructor(typeof(FacilityRun), new[] { typeof(FacilityRun.Config) }) ?? throw new MissingMethodException("FacilityRun", ".ctor(Config)");
            h.Patch(ctor, postfix: new HarmonyMethod(typeof(CampaignHooks), nameof(AfterRunMade)));
            P(typeof(FacilityRun), nameof(FacilityRun.GetNextLevel), Type.EmptyTypes, postfix: nameof(AfterNextLevel));
            P(typeof(FacilityExtractRoom), "Start", Type.EmptyTypes, prefix: nameof(BeforeExtractRoom), postfix: nameof(AfterExtractRoom));
            P(typeof(ItemDestroyerGate), "DestroyItems", Type.EmptyTypes, prefix: nameof(BeforeDestroyItems));
            P(typeof(FacilityLevelExit), "GetLevelSignString", new[] { typeof(FacilityRun.Level) }, postfix: nameof(AfterSign));
            var titleCard = AccessTools.TypeByName("Footlong.TitleCard") ?? throw new TypeLoadException("Footlong.TitleCard is missing");
            P(titleCard, "ShowCoroutine", null, prefix: nameof(BeforeTitleCard));
            P(typeof(PlayStatsManager), "OnEventTracked", null, prefix: nameof(BeforeStats));
            P(typeof(PlayStatsManager), "Start", Type.EmptyTypes, prefix: nameof(BeforeStatsStart), postfix: nameof(AfterStatsStart));
            Fld(typeof(PlayStatsManager), "_gameModeStats");
            P(typeof(Facility), nameof(Facility.SaveRunHistory), null, prefix: nameof(BeforeRunHistory));
            P(typeof(Facility), nameof(Facility.SaveInProgressRun), Type.EmptyTypes, prefix: nameof(BeforeSaveInProgress));
            P(typeof(Facility), nameof(Facility.GetStartingEquipment), null, postfix: nameof(AfterStartingEquipment));
            CampaignSaves.Patch(h);
            CampaignStageGame.Patch(h);
        }

        // ------------------------------------------------------------------------------------------------ the scene
        static bool? scoreboardScene;

        internal static void SceneChanged() => scoreboardScene = null;

        /// <summary>the player is in the Facility, or at its scoreboard</summary>
        internal static bool InRunScene()
        {
            if (Facility.Run == null) return false;
            if (Singleton<Facility>.I != null) return true;
            if (scoreboardScene == null)
            {
                try { scoreboardScene = UnityEngine.Object.FindFirstObjectByType<FacilityScoreboard>(FindObjectsInactive.Include) != null; }
                catch (Exception) { scoreboardScene = false; }
            }
            return scoreboardScene.Value;
        }

        // ------------------------------------------------------------------------------------------------ the selector
        /// <summary>the campaign a list shows as picked</summary>
        internal static FacilityCampaign Selected(CampaignList list)
        {
            if (list == null) return null;
            return selected.TryGetValue(list, out var b) && b.Value != null ? b.Value : list.CurrentCampaign;
        }

        static void Remember(CampaignList list, FacilityCampaign c)
        {
            if (!selected.TryGetValue(list, out var b)) selected.Add(list, b = new Box<FacilityCampaign>());
            b.Value = c;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BeforeSetCampaign(CampaignList __instance, FacilityCampaign campaign)
        {
            try
            {
                var was = Selected(__instance);
                bool ours = CampaignSystem.IsOurs(campaign) || CampaignSystem.IsOurs(was);
                Remember(__instance, campaign);
                if (!ours) return true;
                listInit.Invoke(__instance, null);
                if (campaign != was) __instance.OnCampaignChanged?.Invoke(campaign);
                return false;
            }
            catch (Exception e)
            {
                KitLog.WarningOnce("tk-campaign-pick", "TubeKit could not pick a campaign on the panel: " + e.GetType().Name + ": " + e.Message);
                return true;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterCampaignItem(CampaignItem __instance, FacilityCampaign campaign)
        {
            try
            {
                var e = CampaignSystem.Of(campaign);
                if (e == null) return;
                var bg = Get<Image>(__instance, "Background");
                if (bg != null)
                {
                    var sprite = e.Banner ?? CampaignSystem.PlainBanner();
                    bg.sprite = sprite;
                    bg.enabled = true;
                    bg.gameObject.SetActive(true);
                    var fitter = bg.GetComponent<AspectRatioFitter>();
                    if (fitter != null && sprite.rect.height > 0) fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
                }
                int min = e.Spec.MinPlayerLevel;
                if (min > 1 && ExperienceManager.GetCurrentLevel() < min)
                {
                    var desc = Get<TMP_Text>(__instance, "_descriptionText");
                    if (desc != null) desc.text = "Unlocks at level " + min;
                }
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-row", "TubeKit could not draw a campaign's row: " + x.GetType().Name + ": " + x.Message); }
        }

        // ------------------------------------------------------------------------------------------------ loadouts
        static CampaignEntry CampaignOfList(object selectionList) => CampaignSystem.Of(Selected(Get<CampaignList>(selectionList, "_campaignList")));

        /// <summary>
        /// The tiles a refresh is about to clear stop listening for the list's pick. A tile made in a closed overlay was
        /// never active, so Unity never calls its OnDestroy, which is where the game takes its CheckHighlight off the
        /// list's event: the next pick would call it on a destroyed tile and throw (the game's own list refreshes once,
        /// so the game alone never meets this. Switching campaigns does). Only while a campaign of TubeKit's is listed
        /// </summary>
        static void Unhook<T>(object list, string evt, string spawned) where T : Component
        {
            if (CampaignSystem.Listed().Count == 0) return;
            var tiles = Get<List<T>>(list, spawned);
            var f = Fld(list.GetType(), evt);
            if (!(f.GetValue(list) is Delegate d) || tiles == null || tiles.Count == 0) return;
            var keep = d.GetInvocationList().Where(x => !(x.Target is T t) || !tiles.Contains(t) && t != null).ToArray();
            f.SetValue(list, keep.Length == 0 ? null : Delegate.Combine(keep));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BeforeLoadoutRefresh(LoadoutList __instance)
        {
            try { Unhook<LoadoutGridItem>(__instance, "OnLoadoutChanged", "SpawnedItems"); }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-unhook", "TubeKit could not clear a list's old tiles: " + x.GetType().Name + ": " + x.Message); }
            CampaignEntry e;
            try { e = CampaignOfList(__instance); }
            catch (Exception) { return true; }
            if (e == null) return true;
            try
            {
                var screen = Get<FacilityPanelScreen>(__instance, "_screen");
                var mode = ModeOf(screen);
                var prefab = Get<LoadoutGridItem>(__instance, "_loadoutPrefab");
                var container = Get<Transform>(__instance, "_loadoutContainer");
                var spawned = Get<List<LoadoutGridItem>>(__instance, "SpawnedItems");
                bool showLocked = (bool)GetValue(__instance, "showLockedItems");
                clearLoadouts.Invoke(__instance, null);
                FacilityLoadout first = null;
                foreach (var le in e.Loadouts)
                {
                    var a = le.Asset;
                    if (a == null) continue;
                    bool open = a.IsUnlocked();
                    if (!showLocked && !open) continue;
                    var item = UnityEngine.Object.Instantiate(prefab, container);
                    item.Setup(a, mode, __instance);
                    spawned.Add(item);
                    if (open && first == null) first = a;
                }
                // every loadout locked: none is picked, and the lever stays back (the game's own list would pick none
                // too, and its loadout button cannot show none)
                if (first != null) __instance.SetValue(first);
                else loadoutSetter.Invoke(__instance, new object[] { null });
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-loadouts", "TubeKit could not list a campaign's loadouts: " + x.GetType().Name + ": " + x.Message); }
            return false;
        }

        // a loadout's cost line is the game's own: the asset's paid and cost are its Money price (CampaignSystem.BuildLoadout),
        // so the game's tile and loadout button show it, and the game's screen checks and charges it, as for its own loadouts
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterLoadoutItem(LoadoutGridItem __instance, FacilityLoadout loadout, FacilityGameMode mode)
        {
            try
            {
                var le = CampaignSystem.Loadout(loadout);
                if (le == null) return;
                bool locked = (bool)GetValue(__instance, "_locked");
                if (!locked && le.Picture != null)
                {
                    var bg = Get<Image>(__instance, "Background");
                    if (bg != null) bg.sprite = le.Picture;
                }
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-tile", "TubeKit could not draw a loadout's tile: " + x.GetType().Name + ": " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterLoadoutButton(FreeplayLoadoutButton __instance, FacilityLoadout loadout, FacilityGameMode mode)
        {
            try
            {
                var le = CampaignSystem.Loadout(loadout);
                if (le == null || le.Picture == null) return;
                var bg = Get<Image>(__instance, "Background");
                if (bg != null) bg.sprite = le.Picture;
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-button", "TubeKit could not draw a loadout's button: " + x.GetType().Name + ": " + x.Message); }
        }

        // ------------------------------------------------------------------------------------------------ the campaign screen
        static bool LevelTooLow(CampaignEntry e) => e.Spec.MinPlayerLevel > 1 && ExperienceManager.GetCurrentLevel() < e.Spec.MinPlayerLevel;

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterCampaignConfig(FacilityCampaignScreen __instance, FacilityRun.Config __result)
        {
            try
            {
                var e = CampaignSystem.Of(Get<FacilityCampaign>(__instance, "_campaign"));
                if (e == null || __result == null) return;
                __result.mode = ExternalReference.Create(CampaignSystem.CampaignModeId);
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-config", "TubeKit could not set a campaign run's mode: " + x.GetType().Name + ": " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterCampaignReady(FacilityCampaignScreen __instance, ref bool __result)
        {
            try
            {
                var e = CampaignSystem.Of(Get<FacilityCampaign>(__instance, "_campaign"));
                if (e == null || !__result) return;
                if (LevelTooLow(e)) { __result = false; return; }
                if (CampaignSystem.Loadout(e, Get<FacilityLoadout>(__instance, "_loadout")) == null) __result = false;
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-ready", "TubeKit could not check a campaign's lever: " + x.GetType().Name + ": " + x.Message); }
        }

        // ------------------------------------------------------------------------------------------------ free play
        internal static int StageOf(LevelList list) => list != null && listStage.TryGetValue(list, out var b) ? b.Value : 0;

        static void SetStage(LevelList list, int stage)
        {
            if (!listStage.TryGetValue(list, out var b)) listStage.Add(list, b = new Box<int>());
            b.Value = stage;
        }

        /// <summary>a stage's level that free play may pick: available in level select and unlocked for the player</summary>
        internal static List<FacilityLevel> OpenLevels(StageSpec s, bool unlockedOnly)
        {
            var list = new List<FacilityLevel>();
            foreach (var n in s.Levels)
            {
                var l = CampaignSystem.LevelAsset(n);
                if (l == null || !l.availableInLevelSelect) continue;
                if (unlockedOnly && !l.IsUnlocked()) continue;
                list.Add(l);
            }
            return list;
        }

        /// <summary>a stage's name in free play's list: its number and its label, or its level's name</summary>
        internal static string StageTitle(CampaignEntry e, int n)
        {
            var s = e.Stage(n);
            if (s.Label != null) return n + " " + s.Label;
            var names = s.Levels.Select(x => CampaignSystem.LevelAsset(x)?.displayName ?? x).ToList();
            return n + " " + string.Join(" or ", names);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool BeforeLevelRefresh(LevelList __instance)
        {
            try { Unhook<LevelGridItem>(__instance, "OnLevelChanged", "SpawnedItems"); }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-unhook", "TubeKit could not clear a list's old tiles: " + x.GetType().Name + ": " + x.Message); }
            CampaignEntry e;
            try { e = CampaignOfList(__instance); }
            catch (Exception) { return true; }
            if (e == null) { SetStage(__instance, 0); return true; }
            try
            {
                var prefab = Get<LevelGridItem>(__instance, "_levelPrefab");
                var container = Get<Transform>(__instance, "_levelContainer");
                var spawned = Get<List<LevelGridItem>>(__instance, "SpawnedItems");
                bool showLocked = (bool)GetValue(__instance, "showLockedItems");
                clearLevels.Invoke(__instance, null);
                int first = 0;
                FacilityLevel firstLevel = null;
                for (int n = 1; n <= e.Spec.Stages.Count; n++)
                {
                    var all = OpenLevels(e.Stage(n), false);
                    if (all.Count == 0) continue;   // the Bridge: not in free play, as the game does
                    var open = all.Where(l => l.IsUnlocked()).ToList();
                    if (!showLocked && open.Count == 0) continue;
                    var shown = open.FirstOrDefault() ?? all[0];
                    var item = UnityEngine.Object.Instantiate(prefab, container);
                    itemStage.Remove(item);
                    itemStage.Add(item, new Box<int> { Value = n });
                    item.Setup(shown, __instance);
                    if (open.Count > 0)
                    {
                        var title = Get<TMP_Text>(item, "TitleText");
                        if (title != null) title.text = StageTitle(e, n);
                    }
                    spawned.Add(item);
                    if (open.Count > 0 && first == 0) { first = n; firstLevel = shown; }
                }
                SetStage(__instance, first);
                if (firstLevel != null) __instance.SetValue(firstLevel);
                else
                {
                    levelSetter.Invoke(__instance, new object[] { null });
                    var screen = Get<FacilityFreePlayScreen>(__instance, "_screen");
                    if (screen != null) UpdateSeed(screen);
                }
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-stages", "TubeKit could not list a campaign's stages: " + x.GetType().Name + ": " + x.Message); }
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeLevelClick(LevelGridItem __instance)
        {
            try
            {
                if (!itemStage.TryGetValue(__instance, out var b) || (bool)GetValue(__instance, "_locked")) return;
                var list = Get<LevelList>(__instance, "_list");
                if (list != null) SetStage(list, b.Value);
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-stagepick", "TubeKit could not pick a stage: " + x.GetType().Name + ": " + x.Message); }
        }

        /// <summary>two stages of one level: only the picked stage's tile is highlighted, not every tile of its level</summary>
        static void AfterLevelHighlight(LevelGridItem __instance)
        {
            try
            {
                if (!itemStage.TryGetValue(__instance, out var b)) return;
                var h = Get<GameObject>(__instance, "_highlight");
                if (h != null) h.SetActive(StageOf(Get<LevelList>(__instance, "_list")) == b.Value);
            }
            catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterLevelButton(FreeplayLevelButton __instance)
        {
            try
            {
                var screen = __instance.GetComponentInParent<FacilityFreePlayScreen>(true);
                if (screen == null) return;
                var (e, n) = FreePlayStage(screen);
                if (e != null && n > 0)
                {
                    var title = Get<TMP_Text>(__instance, "TitleText");
                    if (title != null) title.text = StageTitle(e, n);
                }
                UpdateSeed(screen);
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-levelbutton", "TubeKit could not show a stage: " + x.GetType().Name + ": " + x.Message); }
        }

        /// <summary>the free play screen's campaign of TubeKit's and its picked stage (0: none), or null</summary>
        internal static (CampaignEntry, int) FreePlayStage(FacilityFreePlayScreen screen)
        {
            var e = CampaignSystem.Of(Selected(Get<CampaignList>(screen, "_campaignList")));
            if (e == null) return (null, 0);
            return (e, StageOf(Get<LevelList>(screen, "_levelList")));
        }

        /// <summary>
        /// the seed box: locked and showing the creator's seed for a fixed stage, open with the player's own text otherwise
        /// (by design: the player chooses only where the creator left the seed random)
        /// </summary>
        internal static void UpdateSeed(FacilityFreePlayScreen screen)
        {
            var field = Get<TextField>(screen, "_seedEntry");
            if (field == null) return;
            var (e, n) = FreePlayStage(screen);
            var spec = e != null && n > 0 ? e.Stage(n) : null;
            bool isLocked = lockedSeed.TryGetValue(field, out var stash);
            if (spec != null && spec.Seed.HasValue)
            {
                if (!isLocked)
                {
                    stash = new Box<string> { Value = field.Value };
                    lockedSeed.Add(field, stash);
                }
                field.Value = spec.Seed.Value.ToString(CultureInfo.InvariantCulture);
                Lock(field, true);
            }
            else if (isLocked)
            {
                lockedSeed.Remove(field);
                field.Value = stash.Value;
                Lock(field, false);
            }
        }

        /// <summary>true while the box shows a fixed stage's seed</summary>
        internal static bool SeedLocked(TextField field) => field != null && lockedSeed.TryGetValue(field, out _);

        static void Lock(TextField field, bool locked)
        {
            foreach (var b in field.GetComponentsInChildren<Button>(true)) b.interactable = !locked;
            var text = Get<TMP_Text>(field, "_valueText");
            if (text != null) text.alpha = locked ? 0.55f : 1f;
        }

        static bool BeforeKeypad(TextField __instance) => !SeedLocked(__instance);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeFreePlaySave(FacilityFreePlayScreen __instance, out string __state)
        {
            __state = null;
            try
            {
                var field = Get<TextField>(__instance, "_seedEntry");
                if (field != null && lockedSeed.TryGetValue(field, out var stash))
                {
                    __state = field.Value;
                    field.Value = stash.Value;
                }
            }
            catch (Exception) { }
        }

        static Exception AfterFreePlaySave(FacilityFreePlayScreen __instance, string __state, Exception __exception)
        {
            try
            {
                if (__state != null) Get<TextField>(__instance, "_seedEntry").Value = __state;
            }
            catch (Exception) { }
            return __exception;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterFreePlayConfig(FacilityFreePlayScreen __instance, FacilityRun.Config __result)
        {
            try
            {
                if (__result == null) return;
                var (e, n) = FreePlayStage(__instance);
                if (e == null || n == 0) return;
                var spec = e.Stage(n);
                var open = OpenLevels(spec, true);
                if (open.Count == 0) return;
                __result.mode = ExternalReference.Create(CampaignSystem.FreePlayModeId);
                __result.isMultiLevelRun = false;
                __result.randomizeSingleLevel = false;
                __result.singleLevel = ExternalReference.Create(open[0].RefId.RefId);
                if (spec.Seed.HasValue)
                {
                    __result.randomizeSeed = false;
                    __result.seed = spec.Seed.Value;
                }
                CampaignSystem.SetFreePlayStage(__result, e, n);
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-freeconfig", "TubeKit could not set a free play stage: " + x.GetType().Name + ": " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterFreePlayReady(FacilityFreePlayScreen __instance, ref bool __result)
        {
            try
            {
                var e = CampaignSystem.Of(Selected(Get<CampaignList>(__instance, "_campaignList")));
                if (e == null || !__result) return;
                var (_, n) = FreePlayStage(__instance);
                if (LevelTooLow(e) || n == 0 || OpenLevels(e.Stage(n), true).Count == 0) __result = false;
                else if (CampaignSystem.Loadout(e, Get<FacilityLoadout>(__instance, "_loadout")) == null) __result = false;
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ the choice
        static void AfterCampaignScreenStart(FacilityCampaignScreen __instance)
        {
            try { __instance.StartCoroutine(RestoreChoice(__instance, false)); }
            catch (Exception) { }
        }

        static void AfterFreePlayScreenStart(FacilityFreePlayScreen __instance)
        {
            try { __instance.StartCoroutine(RestoreChoice(__instance, true)); }
            catch (Exception) { }
        }

        /// <summary>
        /// the player's last pick of a campaign of TubeKit's, from TubeKit's record, after the screen's own prefs (the game's
        /// file never names one)
        /// </summary>
        static IEnumerator RestoreChoice(FacilityPanelScreen screen, bool freePlay)
        {
            yield return null;
            yield return null;
            yield return null;
            try
            {
                var c = CampaignSaves.ReadChoice();
                if (c == null) yield break;
                var e = CampaignSystem.OfId(freePlay ? c.FreePlayCampaign : c.Campaign);
                if (e == null) yield break;
                var list = Get<CampaignList>(screen, "_campaignList");
                list.SetCampaign(e.Campaign);
                var loadouts = Get<LoadoutList>(screen, "_loadoutList");
                string lid = freePlay ? c.FreePlayLoadout : c.Loadout;
                var le = e.Loadouts.FirstOrDefault(x => x.Asset != null && x.Asset.RefId.RefId == lid);
                if (le != null && le.Asset.IsUnlocked())
                {
                    loadouts.SetValue(le.Asset);
                    if (!freePlay)
                        Get<FreeplayLoadoutButton>(screen, "_loadoutButton")?.SetLoadout(le.Asset, ModeOf(screen));
                }
                if (freePlay && c.FreePlayStage > 0 && c.FreePlayStage <= e.Spec.Stages.Count)
                {
                    var levels = Get<LevelList>(screen, "_levelList");
                    var open = OpenLevels(e.Stage(c.FreePlayStage), true);
                    if (open.Count > 0)
                    {
                        SetStage(levels, c.FreePlayStage);
                        levels.SetValue(open[0]);
                    }
                }
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-restore", "TubeKit could not restore the last campaign picked: " + x.GetType().Name + ": " + x.Message); }
        }

        /// <summary>
        /// the picks of TubeKit's campaigns on the panel's screens now in the scene, for TubeKit's record, or null when no
        /// screen is in the scene (a write after the Hub is gone keeps the record's picks)
        /// </summary>
        internal static CampaignSaves.Choice CurrentChoice()
        {
            var c = new CampaignSaves.Choice();
            var campaignScreens = UnityEngine.Object.FindObjectsByType<FacilityCampaignScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var freeScreens = UnityEngine.Object.FindObjectsByType<FacilityFreePlayScreen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (campaignScreens.Length == 0 && freeScreens.Length == 0) return null;
            foreach (var s in campaignScreens)
            {
                var e = CampaignSystem.Of(Selected(Get<CampaignList>(s, "_campaignList")));
                if (e == null) continue;
                c.Campaign = e.ContentId;
                c.Loadout = Get<LoadoutList>(s, "_loadoutList")?.CurrentLoadout?.RefId.RefId;
            }
            foreach (var s in freeScreens)
            {
                var (e, n) = FreePlayStage(s);
                if (e == null) continue;
                c.FreePlayCampaign = e.ContentId;
                c.FreePlayLoadout = Get<LoadoutList>(s, "_loadoutList")?.CurrentLoadout?.RefId.RefId;
                c.FreePlayStage = n;
            }
            return c;
        }

        // ------------------------------------------------------------------------------------------------ the run
        static ExternalReference Weather(FacilityRun run, FacilityLevel level, int seed)
        {
            if (!run.config.randomizeWeather) return run.config.weather;
            var w = randomWeather.Invoke(run, new object[] { level, seed });
            return w is ExternalReference<FacilityWeatherDef> r ? (ExternalReference)r : ExternalReference.Empty;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRunMade(FacilityRun __instance)
        {
            try
            {
                var ri = CampaignSystem.RunOf(__instance);
                if (ri == null) return;
                CampaignSystem.LastSeeds.Clear();
                var e = ri.Entry;
                if (!ri.FreePlay)
                {
                    var levels = __instance.bakedCampaign?.Length > 0 ? __instance.bakedCampaign[0].levels : null;
                    if (levels == null) return;
                    for (int n = 1; n <= levels.Length && n <= e.Spec.Stages.Count; n++)
                    {
                        var spec = e.Stage(n);
                        var lv = levels[n - 1];
                        if (lv == null) continue;
                        if (spec.Seed.HasValue)
                        {
                            int seed = spec.Seed.Value;
                            var pick = CampaignSystem.LevelAsset(spec.Levels[spec.Levels.Count > 1 ? new DeterministicRandom(seed).Range(0, spec.Levels.Count) : 0]);
                            if (pick != null)
                            {
                                lv.level = ExternalReference.Create(pick.RefId.RefId);
                                lv.seed = seed;
                                lv.weather = Weather(__instance, pick, seed);
                            }
                        }
                        CampaignSystem.LastSeeds.Add($"{n}:{lv.seed}:{lv.GetLevel()?.name}:{(spec.Seed.HasValue ? "fixed" : "random")}");
                    }
                    KitLog.Info("campaigns: the route of " + e.Spec.Id + ": " + string.Join(", ", CampaignSystem.LastSeeds));
                    return;
                }
                var stage = ri.Spec;
                var single = __instance.singleLevel;
                if (single == null) return;
                var open = OpenLevels(stage, true);
                if (open.Count > 1)
                {
                    var pick = open[new DeterministicRandom(__instance.seed).Range(0, open.Count)];
                    single.level = ExternalReference.Create(pick.RefId.RefId);
                    single.weather = Weather(__instance, pick, __instance.seed);
                }
                CampaignSystem.LastSeeds.Add($"{ri.Stage}:{single.seed}:{single.GetLevel()?.name}:{(stage.Seed.HasValue ? "fixed" : "random")}");
                KitLog.Info($"campaigns: free play of {e.Spec.Id} stage {ri.Stage}: {CampaignSystem.LastSeeds[0]}");
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-seeds", "TubeKit could not set a campaign's stage seeds: " + x.GetType().Name + ": " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterNextLevel(FacilityRun __instance, ref FacilityRun.Level __result)
        {
            try
            {
                var ri = CampaignSystem.RunOf(__instance);
                if (ri == null || ri.FreePlay) return;
                int next = CampaignRules.NextOf(ri.Entry.Spec, ri.Stage);
                var levels = __instance.bakedCampaign[0].levels;
                __result = next >= 1 && next <= levels.Length ? levels[next - 1] : null;
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-next", "TubeKit could not set a stage's next stage: " + x.GetType().Name + ": " + x.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeExtractRoom(FacilityExtractRoom __instance, out bool __state)
        {
            __state = false;
            try
            {
                __state = (bool)GetValue(__instance, "lockHubExitWhenNextLevelAvailable");
                var ri = CampaignSystem.RunOf(Facility.Run);
                if (ri == null || ri.FreePlay || (FacilityExtractRoom.RoomType)GetValue(__instance, "roomType") != FacilityExtractRoom.RoomType.Main) return;
                // the stage's extract rule decides the Hub exit, not the room's own lock
                SetValue(__instance, "lockHubExitWhenNextLevelAvailable", false);
            }
            catch (Exception) { }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterExtractRoom(FacilityExtractRoom __instance, bool __state)
        {
            try
            {
                var ri = CampaignSystem.RunOf(Facility.Run);
                if (ri == null || ri.FreePlay || (FacilityExtractRoom.RoomType)GetValue(__instance, "roomType") != FacilityExtractRoom.RoomType.Main) return;
                SetValue(__instance, "lockHubExitWhenNextLevelAvailable", __state);
                if (ri.Spec.Extract != CampaignRules.ExtractNone) return;
                var hub = Get<FacilityLevelExit>(__instance, "hubExit");
                if (hub == null) return;
                hub.SetUnused();
                CampaignSystem.HubExitsClosed++;
                KitLog.Info($"campaigns: stage {ri.Stage} of {ri.Entry.Spec.Id} has no way home (extract none)");
            }
            catch (Exception x) { KitLog.WarningOnce("tk-campaign-exit", "TubeKit could not set a stage's Hub exit: " + x.GetType().Name + ": " + x.Message); }
        }

        static bool BeforeDestroyItems()
        {
            try
            {
                var ri = CampaignSystem.Current();
                if (ri == null || ri.FreePlay || Singleton<Facility>.I == null || ri.Spec.Extract != CampaignRules.ExtractEverything) return true;
                CampaignSystem.GatesSkipped++;
                KitLog.Info($"campaigns: the gate keeps what the player carries (stage {ri.Stage} of {ri.Entry.Spec.Id}, extract everything)");
                return false;
            }
            catch (Exception) { return true; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterSign(FacilityRun.Level level, ref string __result)
        {
            try
            {
                var ri = CampaignSystem.RunOf(Facility.Run);
                if (ri == null || ri.FreePlay || level == null) return;
                var spec = ri.Entry.Stage(level.pointer.stage + 1);
                if (spec?.Label != null) __result = spec.Label + " - " + level.GetLevel()?.displayName;
            }
            catch (Exception) { }
        }

        static void BeforeTitleCard(ref string biome)
        {
            try
            {
                var ri = CampaignSystem.Current();
                if (ri == null || ri.FreePlay) return;
                if (ri.Spec?.Label != null) biome = ri.Spec.Label;
            }
            catch (Exception) { }
        }

        // ------------------------------------------------------------------------------------------------ progress
        static bool BeforeStats()
        {
            try
            {
                if (CampaignSystem.Current() == null) return true;
                CampaignSystem.StatsKeptOut++;
                return false;
            }
            catch (Exception) { return true; }
        }

        /// <summary>the game mode's entry in the statistics before the scene's own Start, so a run of TubeKit's adds none</summary>
        static void BeforeStatsStart(PlayStatsManager __instance, out bool __state)
        {
            __state = true;
            try
            {
                var def = SceneSettings.Current != null ? SceneSettings.Current.GameModeDef : null;
                if (def != null) __state = __instance.Stats.GameModes.ContainsKey(def.RefId);
            }
            catch (Exception) { }
        }

        static void AfterStatsStart(PlayStatsManager __instance, bool __state)
        {
            try
            {
                if (__state || CampaignSystem.Current() == null) return;
                var def = SceneSettings.Current.GameModeDef;
                __instance.Stats.GameModes.Remove(def.RefId);
                SetValue(__instance, "_gameModeStats", null);
                CampaignSystem.StatsKeptOut++;
            }
            catch (Exception) { }
        }

        static bool BeforeRunHistory()
        {
            try
            {
                if (CampaignSystem.RunOf(Facility.Run) == null) return true;
                CampaignSystem.HistoryKeptOut++;
                KitLog.Info("campaigns: a run of a custom campaign adds no line to the run history");
                return false;
            }
            catch (Exception) { return true; }
        }

        static bool BeforeSaveInProgress()
        {
            try
            {
                if (CampaignSystem.RunOf(Facility.Run) == null) return true;
                CampaignSystem.InProgressKeptOut++;
                KitLog.Info("campaigns: a run of a custom campaign is never saved to resume");
                return false;
            }
            catch (Exception) { return true; }
        }

        static void AfterStartingEquipment(FacilityRun run, FacilitySpawnRoom.StartingEquipment __result)
        {
            try
            {
                if (CampaignSystem.RunOf(run) == null) return;
                CampaignSystem.LastEquipment.Clear();
                if (__result?.itemDefs != null) CampaignSystem.LastEquipment.AddRange(__result.itemDefs.Where(d => d != null).Select(d => d.RefId.RefId));
                if (__result?.lootItems != null) CampaignSystem.LastEquipment.AddRange(__result.lootItems.Where(d => d?.ItemDef != null).Select(d => d.ItemDef.RefId.RefId));
                KitLog.Info($"campaigns: the starting equipment holds {CampaignSystem.LastEquipment.Count} item(s)");
            }
            catch (Exception) { }
        }
    }
}
