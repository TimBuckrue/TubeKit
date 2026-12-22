// Mod items in the Hub and the Facility: the price, the level
// unlock, the level-up panel, and the chip in a Facility VendO. Only items whose VendO definition has a Hub part take
// part: rounds, magazines, and guns made from a game item, and since saving stage 3 (BuiltRoots.cs) keeps built items,
// props and attachments too (sold only since saving keeps them). Everything here works only
// while TubeKit keeps mod items in saves (SaveSwitch, [Saves] ModItemsInVault): with it off the Hub parts do nothing and
// one line per mod says why.
//
//  the price    VendoBackend.Fill, at every listing: the template item's copied ItemVendableDef gets the Hub part's
//               numbers (each one left out is the template's), both of the RecyclR's flags off. The game's VendO shows and
//               charges it, the Facility's loot budget counts it, and the game's RecyclR pays its share of it with no code
//               of TubeKit's. Without a Hub part, or with the switch off, the template's numbers, as before. A built item
//               has no template: its Hub part must have a price (each resource left out is 0), and its definition gets an
//               ItemVendableDef of its own with it, beside an ItemLootDef of incidence 0 at an item level no loot pattern
//               reaches (the game's loot takes an item with no ItemLootDef at incidence 1 and level 0). Without a Hub
//               part, or with the switch off, it has neither, as before, and the RecyclR destroys it for nothing
//  the unlock   a postfix on LevelUpRewardsSO.GetTotalItemsForLevel adds the items whose unlock level is at most the
//               level asked: the VendO's own ShouldItemBeVisible and ShouldItemBeAccessible then list and sell them in the
//               Hub and in a Facility run, as the game's own rewards. The game's level is never below 1, so 1 is no gate
//  the panel    a prefix on ActivityTracker.ShowLevelReward adds the items of exactly the new level to the game's panel
//  the chip     LevelLayoutUtils.VendoSpawner.SpawnAt, after the game made the VendO and its chips: one draw per item whose
//               chip names the run's level (HubMath, never the game's random, and nothing of the level's loot budget).
//               The winners go onto one chip of the game's own item in a free socket, or onto the VendO's last game chip
//               when every socket is taken. That chip's save component is off, as a template copy's, so the game's part of
//               every save leaves it out and TubeKit's full pass keeps it (SaveForms, HubSaves)
//
// Game side (v200596): ItemVendableDef (_meat, _mustard, _metal, _ignoresRecyclerEfficiency, _useRandomMultiplier),
// ItemLootDef (_incidence, _itemLevel, _treasure), ItemDef (AddProperty, RemoveProperty),
// LevelUpRewardsSO.GetTotalItemsForLevel, ExperienceManager.GetCurrentLevel, ActivityTracker.ShowLevelReward,
// LevelLayoutUtils.VendoSpawner.SpawnAt, VendOPoint.SpawnVendo, Vendo.SpawnChip, CHIP.StoredItems, Facility.Run,
// FacilityRun (GetCurrentLevel, config.vendoIsSandbox), FacilityRun.Level.GetLevel, FacilityLevel.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class HubBackend
    {
        internal static Feature Status = new Feature("Vendo.Hub", FeatureState.NotImplemented, TubeFeatures.NotYet);

        // ------------------------------------------------------------------------------------------------ test hooks
        /// <summary>tests only: the Facility level to roll for outside a run, by asset name or content ID. Null: the run's</summary>
        internal static string LevelOverride { get; set; }
        /// <summary>tests only: true, no roll at all (the game's chips alone, for the seed check)</summary>
        internal static bool RollOff { get; set; }
        /// <summary>for the tests: draws made, items won, TubeKit chips made, wins put on a game chip</summary>
        internal static int Draws, Won, ChipsMade, Appended;
        /// <summary>for the tests: the last VendO's draws, "content ID, draw, chance, won", and its seed</summary>
        internal static readonly List<string> LastDraws = new List<string>();
        internal static int LastSeed;
        /// <summary>for the tests: the last TubeKit chip made, and the last game chip the wins went onto</summary>
        internal static CHIP LastChip, LastAppendedTo;
        /// <summary>for the tests: the VendOs the roll ran for (the game's SpawnAt made them in a level TubeKit rolls for), newest last</summary>
        internal static readonly List<Footlong.Vendo> RolledVendos = new List<Footlong.Vendo>();

        /// <summary>the Hub parts take effect: the module works and mod items are kept in saves</summary>
        internal static bool Selling => Status.IsAvailable && SaveSwitch.VaultBooted;

        [ThreadStatic] static int inSpawnAt;
        [ThreadStatic] static Footlong.Vendo spawned;
        [ThreadStatic] static List<CHIP> gameChips;
        [ThreadStatic] static bool making;
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);

        // ------------------------------------------------------------------------------------------------ boot
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Vendo.Hub");
            try
            {
                var rewards = AccessTools.Method(typeof(LevelUpRewardsSO), nameof(LevelUpRewardsSO.GetTotalItemsForLevel), new[] { typeof(int) });
                var panel = AccessTools.Method(typeof(ActivityTracker), nameof(ActivityTracker.ShowLevelReward), new[] { typeof(int), typeof(Currencies), typeof(List<ItemDef>) });
                var spawnAt = AccessTools.Method(typeof(LevelLayoutUtils.VendoSpawner), nameof(LevelLayoutUtils.VendoSpawner.SpawnAt),
                                                 new[] { typeof(VendOPoint), typeof(FacilityLootTableDef), typeof(Footlong.ProcGen.LootBudget), typeof(int) });
                var vendo = AccessTools.Method(typeof(VendOPoint), nameof(VendOPoint.SpawnVendo), new[] { typeof(ItemDef) });
                var chip = AccessTools.Method(typeof(Footlong.Vendo), nameof(Footlong.Vendo.SpawnChip), new[] { typeof(int) });
                if (rewards == null) throw new MissingMethodException("LevelUpRewardsSO", "GetTotalItemsForLevel");
                if (panel == null) throw new MissingMethodException("ActivityTracker", "ShowLevelReward");
                if (spawnAt == null) throw new MissingMethodException("LevelLayoutUtils.VendoSpawner", "SpawnAt");
                if (vendo == null) throw new MissingMethodException("VendOPoint", "SpawnVendo");
                if (chip == null) throw new MissingMethodException("Vendo", "SpawnChip");
                foreach (var f in new[] { "_meat", "_mustard", "_metal", "_ignoresRecyclerEfficiency", "_useRandomMultiplier" })
                    if (AccessTools.Field(typeof(ItemVendableDef), f) == null) throw new MissingFieldException("ItemVendableDef", f);
                foreach (var f in new[] { "_incidence", "_itemLevel", "_treasure" })
                    if (AccessTools.Field(typeof(ItemLootDef), f) == null) throw new MissingFieldException("ItemLootDef", f);
                _ = typeof(FacilityRun.Level).GetMethod(nameof(FacilityRun.Level.GetLevel)) ?? throw new MissingMethodException("FacilityRun.Level", "GetLevel");
                h.Patch(rewards, postfix: new HarmonyMethod(typeof(HubBackend), nameof(AfterRewards)));
                h.Patch(panel, prefix: new HarmonyMethod(typeof(HubBackend), nameof(BeforeLevelReward)));
                h.Patch(spawnAt, prefix: new HarmonyMethod(typeof(HubBackend), nameof(BeforeSpawnAt)),
                        postfix: new HarmonyMethod(typeof(HubBackend), nameof(AfterSpawnAt)),
                        finalizer: new HarmonyMethod(typeof(HubBackend), nameof(LeaveSpawnAt)));
                h.Patch(vendo, postfix: new HarmonyMethod(typeof(HubBackend), nameof(AfterSpawnVendo)));
                h.Patch(chip, postfix: new HarmonyMethod(typeof(HubBackend), nameof(AfterSpawnChip)));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Vendo.Hub is off: " + Status.Reason + ". Mod items stay out of the Hub and the Facility.");
            }
        }

        // ------------------------------------------------------------------------------------------------ the items
        /// <summary>a listed mod item with a Hub part that takes effect</summary>
        internal sealed class Sold
        {
            internal TubeMod Mod;
            internal VendoItem Item;
            internal ItemDef Def;
            internal HubOptions Hub;
            internal string ContentId => Item.ContentId;
        }

        /// <summary>
        /// the Hub part of a VendO item when it takes effect, else null. Each reason it does not is one line in the mod's
        /// log, once: the switch off (one line per mod), a mistake in code-made options (a built item with no price is one)
        /// </summary>
        internal static HubOptions Effective(TubeMod mod, VendoItemDefinition d)
        {
            var hub = d?.Hub;
            if (hub == null || mod == null) return null;
            if (!SaveSwitch.VaultBooted)
            {
                if (told.Add("off " + mod.Guid))
                    mod.Log.Info("This mod's items are not sold in the Hub or the Facility: TubeKit keeps mod items in saves only with [Saves] ModItemsInVault on in retubed.tubekit.cfg.");
                return null;
            }
            string bad = HubMath.Check(hub.Price?.Meat, hub.Price?.Mustard, hub.Price?.Metal, hub.UnlockLevel, hub.Chip?.Levels, hub.Chip != null ? hub.Chip.Chance : HubMath.DefaultChance,
                                       needsPrice: d.Template == null);
            if (bad != null)
            {
                if (told.Add("bad " + mod.Guid + " " + d.Id))
                    mod.Log.Warning($"{d.Name ?? d.Id} is not sold in the Hub or the Facility: Hub.{bad}");
                return null;
            }
            return hub;
        }

        /// <summary>every listed item whose Hub part takes effect, by content ID, so every pass sees them in the same order</summary>
        internal static List<Sold> All()
        {
            var list = new List<Sold>();
            if (!Selling) return list;
            foreach (var mod in TubeMod.All)
            {
                if (mod.Status.State == FeatureState.Off) continue;
                foreach (var it in mod.Vendo.Items)
                {
                    var hub = Effective(mod, it.Definition);
                    if (hub == null) continue;
                    var s = VendoBackend.StateOf(it);
                    if (s == null || !s.InTables || s.Def == null) continue;
                    list.Add(new Sold { Mod = mod, Item = it, Def = s.Def, Hub = hub });
                }
            }
            list.Sort((a, b) => string.CompareOrdinal(a.ContentId, b.ContentId));
            return list;
        }

        // ------------------------------------------------------------------------------------------------ the price
        /// <summary>
        /// from VendoBackend.Fill, for a template item: its ItemVendableDef holds the Hub part's price (each resource left
        /// out is the template's) with the RecyclR's flags off, or the template's own values when the Hub part does not
        /// take effect
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Price(TubeMod mod, VendoItemDefinition d, ItemDef def, ItemDef template)
        {
            if (def == null) return;
            ItemVendableDef tv = null;
            if (template != null) template.TryGetProperty(out tv);
            def.TryGetProperty<ItemVendableDef>(out var v);
            var hub = Effective(mod, d);
            var price = hub?.Price;
            if (hub == null)
            {
                // as before: the template's copy, put back when an earlier pass changed it
                if (v != null && tv != null) Copy(tv, v);
                return;
            }
            if (v == null)
            {
                v = def.AddProperty<ItemVendableDef>();
                v.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            ContentTables.SetField(v, "_meat", price?.Meat ?? tv?.Meat ?? 0);
            ContentTables.SetField(v, "_mustard", price?.Mustard ?? tv?.Mustard ?? 0);
            ContentTables.SetField(v, "_metal", price?.Metal ?? tv?.Metal ?? 0);
            ContentTables.SetField(v, "_ignoresRecyclerEfficiency", false);
            ContentTables.SetField(v, "_useRandomMultiplier", false);
        }

        /// <summary>the item level TubeKit gives a built item's ItemLootDef: above every loot pattern's highest</summary>
        internal const int OutOfLootLevel = int.MaxValue;

        /// <summary>
        /// from VendoBackend.Fill, for a built item (a prop or an attachment): its definition's ItemVendableDef holds the
        /// Hub part's price (each resource left out is 0) with the RecyclR's flags off, and an ItemLootDef of incidence 0
        /// keeps it out of the game's loot. Without a Hub part that takes effect, neither, as before
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void PriceBuilt(TubeMod mod, VendoItemDefinition d, ItemDef def)
        {
            if (def == null) return;
            var hub = Effective(mod, d);
            def.TryGetProperty<ItemVendableDef>(out var v);
            def.TryGetProperty<ItemLootDef>(out var loot);
            if (hub == null)
            {
                // the definition is TubeKit's own: a price an earlier pass gave it goes
                if (v != null) def.RemoveProperty<ItemVendableDef>();
                if (loot != null) def.RemoveProperty<ItemLootDef>();
                return;
            }
            if (v == null)
            {
                v = def.AddProperty<ItemVendableDef>();
                v.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            ContentTables.SetField(v, "_meat", hub.Price?.Meat ?? 0);
            ContentTables.SetField(v, "_mustard", hub.Price?.Mustard ?? 0);
            ContentTables.SetField(v, "_metal", hub.Price?.Metal ?? 0);
            ContentTables.SetField(v, "_ignoresRecyclerEfficiency", false);
            ContentTables.SetField(v, "_useRandomMultiplier", false);
            if (loot == null)
            {
                loot = def.AddProperty<ItemLootDef>();
                loot.hideFlags = HideFlags.DontUnloadUnusedAsset;
            }
            ContentTables.SetField(loot, "_incidence", 0f);
            ContentTables.SetField(loot, "_itemLevel", OutOfLootLevel);
            ContentTables.SetField(loot, "_treasure", false);
        }

        static void Copy(ItemVendableDef from, ItemVendableDef to)
        {
            ContentTables.SetField(to, "_meat", from.Meat);
            ContentTables.SetField(to, "_mustard", from.Mustard);
            ContentTables.SetField(to, "_metal", from.Metal);
            ContentTables.SetField(to, "_ignoresRecyclerEfficiency", from.IgnoresRecyclerEfficiency);
            ContentTables.SetField(to, "_useRandomMultiplier", from.UseRandomMultiplier);
        }

        // ------------------------------------------------------------------------------------------------ the unlock
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRewards(int level, List<ItemDef> __result)
        {
            try
            {
                if (__result == null || !Selling) return;
                foreach (var s in All())
                    if (HubMath.Unlocked(s.Hub.UnlockLevel, level) && !__result.Contains(s.Def)) __result.Add(s.Def);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-hub-unlock", "TubeKit could not add mod items to the level rewards: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>the game's level-up panel shows the mod items of exactly the new level beside the game's</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeLevelReward(ref List<ItemDef> items)
        {
            try
            {
                if (!Selling) return;
                int level = ExperienceManager.GetCurrentLevel();
                List<ItemDef> list = null;
                foreach (var s in All())
                {
                    if (s.Hub.UnlockLevel != level || level < 2) continue;
                    // the game hands each reward over into the panel's storage grid: a built item the game does not
                    // store would be left where it was made, so it is not on the panel (the VendOs list it all the same)
                    if (!Handed(s)) continue;
                    list = list ?? new List<ItemDef>(items ?? new List<ItemDef>());
                    if (!list.Contains(s.Def)) list.Add(s.Def);
                }
                if (list != null) items = list;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-hub-panel", "TubeKit could not show mod items on the level-up panel: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>true when the level-up panel can hand the item over: an item of a template kind, or a built one the game stores</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Handed(Sold s)
        {
            var pi = s.Item.Definition.Built;
            if (s.Item.Definition.Template != null || pi == null) return true;
            var spec = pi.Spec();
            if (spec == null || ItemStorage.WouldStore(spec)) return true;
            if (told.Add("panel " + s.ContentId))
                s.Mod.Log.Info($"{s.Item.Definition.Name ?? s.Item.Definition.Id} is not on the level-up panel: the game does not store the item its grab point copies, so the panel could not hand it over. The VendOs list it from that level all the same.");
            return false;
        }

        // ------------------------------------------------------------------------------------------------ the chip
        static void BeforeSpawnAt()
        {
            if (inSpawnAt++ == 0)
            {
                spawned = null;
                gameChips = new List<CHIP>();
            }
        }

        static void AfterSpawnVendo(Footlong.Vendo __result)
        {
            if (inSpawnAt > 0 && spawned == null) spawned = __result;
        }

        static void AfterSpawnChip(CHIP __result)
        {
            if (inSpawnAt > 0 && !making && __result != null) gameChips?.Add(__result);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterSpawnAt(int seed)
        {
            if (inSpawnAt != 1) return;
            try { Roll(spawned, seed, gameChips); }
            catch (Exception e) { KitLog.WarningOnce("tk-hub-chip", "TubeKit could not roll mod items for a Facility VendO: " + e.GetType().Name + ": " + e.Message); }
        }

        static Exception LeaveSpawnAt(Exception __exception)
        {
            if (inSpawnAt > 0) inSpawnAt--;
            if (inSpawnAt == 0)
            {
                spawned = null;
                gameChips = null;
            }
            return __exception;
        }

        /// <summary>the level the roll is for: its asset name and content ID, or null outside a run (or in its free play)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string RollLevel(out string contentId)
        {
            contentId = null;
            if (!string.IsNullOrEmpty(LevelOverride))
            {
                if (LevelOverride.StartsWith("extref://", StringComparison.Ordinal)) contentId = LevelOverride;
                return HubMath.AssetName(LevelOverride);
            }
            var run = Facility.Run;
            if (run == null || run.config == null || run.config.vendoIsSandbox) return null;
            var level = run.GetCurrentLevel()?.GetLevel();
            if (level == null) return null;
            contentId = level.RefId.RefId;
            return level.name;
        }

        /// <summary>one draw per item whose chip names the level, the winners onto one chip of the VendO</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Roll(Footlong.Vendo vendo, int seed, List<CHIP> chips)
        {
            if (!Selling || RollOff || vendo == null) return;
            string level = RollLevel(out string levelId);
            if (level == null) return;
            RolledVendos.RemoveAll(x => x == null);
            if (RolledVendos.Count >= 32) RolledVendos.RemoveAt(0);
            RolledVendos.Add(vendo);
            var winners = new List<ItemDef>();
            var drawn = new List<string>();
            foreach (var s in All())
            {
                var c = s.Hub.Chip;
                if (c == null || c.Levels == null || c.Levels.Count == 0 || !HubMath.Names(c.Levels, level, levelId)) continue;
                double draw = HubMath.Draw(seed, s.ContentId);
                bool won = HubMath.Wins(seed, s.ContentId, c.Chance);
                Draws++;
                drawn.Add(s.ContentId + " " + draw.ToString("R", CultureInfo.InvariantCulture) + " " + c.Chance.ToString("R", CultureInfo.InvariantCulture) + " " + (won ? "won" : "lost"));
                if (won && !winners.Contains(s.Def)) winners.Add(s.Def);
            }
            LastDraws.Clear();
            LastDraws.AddRange(drawn);
            LastSeed = seed;
            if (winners.Count == 0) return;
            Won += winners.Count;
            CHIP chip = null;
            making = true;
            try { chip = vendo.SpawnChip(); }
            finally { making = false; }
            if (chip != null)
            {
                chip.StoredItems.AddRange(winners);
                HubSaves.MarkChip(chip);
                LastChip = chip;
                ChipsMade++;
                KitLog.Detail($"hub: a VendO in {level} carries {winners.Count} mod item(s) on a chip of TubeKit's");
                return;
            }
            var last = chips?.LastOrDefault(x => x != null);
            if (last == null)
            {
                KitLog.Detail($"hub: a VendO in {level} has no free chip socket and no chip: its mod items are left out");
                return;
            }
            foreach (var w in winners) if (!last.StoredItems.Contains(w)) last.StoredItems.Add(w);
            LastAppendedTo = last;
            Appended += winners.Count;
            KitLog.Detail($"hub: a VendO in {level} carries {winners.Count} mod item(s) on its last game chip");
        }

        // ------------------------------------------------------------------------------------------------ the levels' names
        /// <summary>
        /// after the content is up: each chip level of every item checked against the game's Facility levels, a warning
        /// per name that is not one, has no VendO, or is not in the campaign (once each)
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void CheckLevels()
        {
            if (!Selling) return;
            var names = new HashSet<string>(StringComparer.Ordinal);
            if (ContentTables.ByType.TryGetValue(typeof(FacilityLevel), out var assets))
                foreach (var a in assets) if (a != null) names.Add(a.name);
            if (names.Count == 0) return;
            foreach (var s in All())
            {
                var c = s.Hub.Chip;
                if (c?.Levels == null) continue;
                foreach (var l in c.Levels)
                {
                    string why = HubMath.LevelProblem(l, names);
                    if (why != null && told.Add("level " + s.ContentId + " " + l))
                        s.Mod.Log.Warning($"{s.Item.Definition.Name ?? s.Item.Definition.Id}: hub.chip.levels {why}");
                }
            }
        }
    }
}
