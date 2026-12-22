// A stage's loot and enemies in the game (custom campaigns, part 2; docs\CAMPAIGNS.md, "Loot" and "Enemies"). Nothing
// of the game's own is changed: while a stage of TubeKit's generates, TubeKit hands the level generator objects of its
// own through method arguments, built anew for every generation, and the game's own campaign, free play, and daily run
// read the game's assets exactly as before.
//
//  which stage   CampaignSystem.StageOf(Facility.Run): the run's stage pointer, or free play's stage. Never the level
//                asset, so a level twice in a campaign gets each stage's own settings
//  loot          LevelLayoutCreator.PostGenerateLevel and every override of it: the lootTable and lootBudget arguments,
//                which feed the VendOs and the rooms alike. The stage's table is a FacilityLootTableDef of TubeKit's:
//                copies of the game's entries for the level (and the weather's own loot), changed by the presets,
//                remove, and weights, and the stage's own entries. A list of items is a StageItemList, an asset of
//                TubeKit's that the game's patterns use as an item source
//  rooms         LevelLayoutUtils.SpawnEnemyEncounter (the overload with the fudge): an encounter group of the
//                generating level's own (by reference) becomes the stage's
//  halls         LevelLayoutUtils.SpawnHallPatrol: the level's HallEnemies become the stage's (both of Habs' paths call it)
//  civilians     LevelLayoutUtils.CivilianSpawner.Spawn of the level's own spawners is skipped when civilians is false
//  boss          LevelLayoutUtils.SpawnSquad of the level's own boss squad is skipped when boss is false
//  swaps         FacilitySosig's two constructors (the rooms' and halls' Sosigs) and FacilitySosig.Override (what
//                repopulation brings back): the profile is drawn from the stage's list with the game's own
//                DeterministicRandom on the generation's seed, never Unity's or .NET's own random
//  alert         Facility.Start: the SecuritySystem's pool and first count after the game set the level's
//  repopulate    Facility.Start: the run's disableRepopulation for the Start call only, put back by a finalizer
// Every hook acts only while a stage of TubeKit's with the block generates or plays, and returns the game's own
// arguments otherwise. A hook missing on a game build turns every custom campaign off (CampaignHooks.Patch). A mistake
// while a stage is set up leaves the stage with the game's own loot and enemies, with one warning.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using Footlong.PCG;
using Footlong.ProcGen;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    /// <summary>
    /// TubeKit's own loot asset and item source: a weighted list of items. As a loot asset it gives one item that fits
    /// the roll's budget. As an item source (for a game pattern) it gives one item that passes the pattern's filter, or
    /// nothing, never an error
    /// </summary>
    internal sealed class StageItemList : ReferencableAsset, ILootItemSource, ILootAsset
    {
        internal readonly List<ItemDef> Items = new List<ItemDef>();
        internal readonly List<float> Weights = new List<float>();

        static int Cost(ItemDef i) => i.TryGetProperty<ItemVendableDef>(out var v) && v != null ? v.TotalMaterials : 0;

        ItemDef Pick(Func<ItemDef, bool> ok, System.Random random)
        {
            float total = 0f;
            for (int i = 0; i < Items.Count; i++) if (Items[i] != null && ok(Items[i])) total += Weights[i];
            if (total <= 0f) return null;
            float r = (float)random.NextDouble() * total;
            ItemDef last = null;
            for (int i = 0; i < Items.Count; i++)
            {
                if (Items[i] == null || !ok(Items[i])) continue;
                last = Items[i];
                r -= Weights[i];
                if (r < 0f) return Items[i];
            }
            return last;
        }

        public ItemDef GetRandomItemWeighted(Func<ItemDef, bool> predicate, System.Random random) =>
            Pick(i => predicate == null || predicate(i), random ?? new DeterministicRandom(0).random);

        public List<ItemDef> GetLoot(int seed)
        {
            var one = Pick(_ => true, new DeterministicRandom(seed).random);
            return one != null ? new List<ItemDef> { one } : new List<ItemDef>();
        }

        public void GenerateLoot(LootGenerationContext ctx)
        {
            int left = ctx.MaterialBudgetTotal - ctx.MaterialBudgetSpent;
            int budget = ctx.MaterialBudgetTarget < left ? ctx.MaterialBudgetTarget : left;
            // as the game's own item entry: the roll's budget must be above the item's cost
            var item = Pick(i => budget > Cost(i), ctx.Random);
            if (item != null) ctx.AddLootItem(new LootItem(item));
        }

        public List<ILootAsset> GetReferencedLootAssets() => Items.Where(i => i != null).Cast<ILootAsset>().ToList();
    }

    internal static class CampaignStageGame
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static FieldInfo tEntries, tTotal, tBase, tDensity, eClass, eLoot, eSource, eIncidence, eBudget, pMin, pMax;

        // ------------------------------------------------------------------------------------------------ for the tests
        /// <summary>for the tests: what the hooks did since the game started</summary>
        internal static int TablesBuilt, RoomGroupsSwapped, HallsSwapped, CiviliansSkipped, SquadsSkipped, SosigsSwapped, AlertsSet, RepopulationKeptOff;
        /// <summary>for the tests: the last stage table's entries, "place flags|loot|source|weight|budgetTimes", and its budgets</summary>
        internal static readonly List<string> LastEntries = new List<string>();
        internal static int LastTotal, LastPerRoll;
        /// <summary>for the tests: the last stage's profiles after each swap, "from>to"</summary>
        internal static readonly List<string> LastSwaps = new List<string>();

        // ------------------------------------------------------------------------------------------------ patching
        static FieldInfo Need(Type t, string name)
        {
            for (var x = t; x != null; x = x.BaseType)
            {
                var f = x.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            throw new MissingFieldException(t.Name, name);
        }

        /// <summary>the hooks and every field they read: a miss throws, and CampaignHooks.Patch turns campaigns off</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(Harmony h)
        {
            tEntries = Need(typeof(FacilityLootTableDef), "_entries");
            tTotal = Need(typeof(FacilityLootTableDef), "_totalBudget");
            tBase = Need(typeof(FacilityLootTableDef), "_baseBudgetValue");
            tDensity = Need(typeof(FacilityLootTableDef), "_lootDensity");
            var e = typeof(FacilityLootTableDef.LootTableEntry);
            eClass = Need(e, "_lootClass");
            eLoot = Need(e, "_loot");
            eSource = Need(e, "_itemSource");
            eIncidence = Need(e, "_incidence");
            eBudget = Need(e, "_budgetMultiplier");
            if (tEntries.FieldType != typeof(List<FacilityLootTableDef.LootTableEntry>)) throw new MissingFieldException("FacilityLootTableDef", "_entries as a list");
            // the pattern's item levels are read for the creator's warnings only: their absence silences those warnings
            pMin = typeof(LootPatternDef).GetField("_minItemLevel", Any);
            pMax = typeof(LootPatternDef).GetField("_maxItemLevel", Any);

            void P(MethodBase m, string what, string prefix = null, string postfix = null, string finalizer = null)
            {
                if (m == null) throw new MissingMethodException(what);
                h.Patch(m, prefix == null ? null : new HarmonyMethod(typeof(CampaignStageGame), prefix),
                        postfix == null ? null : new HarmonyMethod(typeof(CampaignStageGame), postfix),
                        finalizer: finalizer == null ? null : new HarmonyMethod(typeof(CampaignStageGame), finalizer));
            }

            var post = new[] { typeof(GeneratedLevel), typeof(FacilityLootTableDef), typeof(LootBudget), typeof(int), typeof(bool), typeof(IProgress<float>), typeof(System.Threading.CancellationToken) };
            Type[] all;
            try { all = typeof(LevelLayoutCreator).Assembly.GetTypes(); }
            catch (ReflectionTypeLoadException x) { all = x.Types.Where(t => t != null).ToArray(); }
            var creators = all.Where(t => typeof(LevelLayoutCreator).IsAssignableFrom(t)).ToList();
            int n = 0;
            foreach (var t in creators)
            {
                var m = t.GetMethod("PostGenerateLevel", Any | BindingFlags.DeclaredOnly, null, post, null);
                if (m == null || m.IsAbstract) continue;
                P(m, t.Name + ".PostGenerateLevel", prefix: nameof(BeforePostGenerate));
                n++;
            }
            if (typeof(LevelLayoutCreator).GetMethod("PostGenerateLevel", Any | BindingFlags.DeclaredOnly, null, post, null) == null)
                throw new MissingMethodException("LevelLayoutCreator", "PostGenerateLevel");
            KitLog.Debug($"campaigns: a stage's loot is set in {n} level generators");

            var lu = typeof(LevelLayoutUtils);
            P(AccessTools.Method(lu, "SpawnEnemyEncounter", new[] { typeof(LevelLayoutUtils.EnemyEncounterGroup), typeof(GameObject), typeof(float), typeof(bool), typeof(GeneratedLevel), typeof(int) }),
              "LevelLayoutUtils.SpawnEnemyEncounter", prefix: nameof(BeforeRoomEncounter));
            P(AccessTools.Method(lu, "SpawnHallPatrol", new[] { typeof(LevelLayoutUtils.PatrolHall), typeof(GeneratedLevel), typeof(LevelLayoutUtils.HallEnemies), typeof(int) }),
              "LevelLayoutUtils.SpawnHallPatrol", prefix: nameof(BeforeHallPatrol));
            P(AccessTools.Method(typeof(LevelLayoutUtils.CivilianSpawner), "Spawn", new[] { typeof(GeneratedLevel), typeof(int) }),
              "LevelLayoutUtils.CivilianSpawner.Spawn", prefix: nameof(BeforeCivilians));
            P(AccessTools.Method(lu, "SpawnSquad", new[] { typeof(SosigSquadDef), typeof(SosigBehaviorPatrol), typeof(Vector3[]), typeof(int) }),
              "LevelLayoutUtils.SpawnSquad", prefix: nameof(BeforeSquad));
            var ctors = typeof(FacilitySosig).GetConstructors(Any).Where(c => !c.IsStatic && c.GetParameters().Length > 0 && c.GetParameters()[0].ParameterType == typeof(SosigProfile)
                                                                             && c.GetParameters()[0].Name == "profile").ToList();
            if (ctors.Count != 2) throw new MissingMethodException("FacilitySosig", ".ctor(SosigProfile profile, ...) twice");
            foreach (var c in ctors) P(c, "FacilitySosig..ctor", prefix: nameof(BeforeSosig));
            P(AccessTools.Method(typeof(FacilitySosig), nameof(FacilitySosig.Override), new[] { typeof(SosigProfile), typeof(bool?), typeof(AIManager.Team?), typeof(bool?) }),
              "FacilitySosig.Override", prefix: nameof(BeforeSosig));
            P(AccessTools.Method(typeof(Facility), "Start", Type.EmptyTypes), "Facility.Start", prefix: nameof(BeforeFacilityStart),
              postfix: nameof(AfterFacilityStart), finalizer: nameof(FacilityStartDone));
            Need(typeof(SecuritySystem), "responseSosigs");
            Need(typeof(SecuritySystem), "firstResponderCount");
            Lifecycle.SceneLoaded += _ => active = null;
        }

        // ------------------------------------------------------------------------------------------------ names
        static Dictionary<string, List<ReferencableAsset>> names;
        static object namesFor;

        static List<ReferencableAsset> Named(string name)
        {
            var last = CampaignSystem.Last;
            if (names == null || !ReferenceEquals(namesFor, last))
            {
                names = new Dictionary<string, List<ReferencableAsset>>(StringComparer.Ordinal);
                foreach (var a in ContentTables.ByExtRef.Values)
                {
                    if (a == null) continue;
                    if (!names.TryGetValue(a.name, out var l)) names[a.name] = l = new List<ReferencableAsset>();
                    if (!l.Contains(a)) l.Add(a);
                }
                namesFor = last;
            }
            return names.TryGetValue(name, out var found) ? found : new List<ReferencableAsset>();
        }

        static bool IsGame(ReferencableAsset a) => a != null && (a.RefId.RefId ?? "").StartsWith("extref://footlong.", StringComparison.Ordinal);

        /// <summary>a game asset by asset name, content path, or content ID, of the kind T, or null</summary>
        internal static T Find<T>(string name) where T : class
        {
            if (string.IsNullOrEmpty(name)) return null;
            bool full = name.StartsWith("extref://", StringComparison.Ordinal);
            string id = full ? name : "extref://" + CampaignRules.GameModule + "/" + name;
            if (ContentTables.ByExtRef.TryGetValue(id, out var a) && a is T t) return t;
            if (full || name.Contains("/")) return null;
            T other = null;
            foreach (var x in Named(name))
            {
                if (!(x is T y)) continue;
                if (IsGame(x)) return y;
                other = other ?? y;
            }
            return other;
        }

        /// <summary>an item of a loot entry (a game item, own:&lt;id&gt;, or another mod's content ID), or null with one line</summary>
        static ItemDef Item(CampaignEntry e, string lat, string name)
        {
            ItemDef item = null;
            if (name.StartsWith(CampaignRules.OwnPrefix, StringComparison.Ordinal))
            {
                string own = name.Substring(CampaignRules.OwnPrefix.Length);
                var vi = e.Mod.Vendo.Items.FirstOrDefault(x => x.Definition != null && x.Definition.Id == own);
                if (vi == null)
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: {name} is not an item of this mod, so it is left out.");
                    return null;
                }
                if (!ExternalReference<ItemDef>.Create(vi.ContentId).TryGetAsset(out item) || item == null)
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: {name} is not in the game's content yet, so it is left out.");
                    return null;
                }
            }
            else
            {
                item = Find<ItemDef>(name);
                if (item == null)
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: {name} is not an item of this game or an installed mod, so it is left out.");
                    return null;
                }
            }
            if (!IsGame(item) && !SaveSwitch.VaultBooted)
            {
                e.Say(CampaignSeverity.Warning, $"{lat}: mod items need [Saves] ModItemsInVault, so {name} was left out.");
                return null;
            }
            return item;
        }

        static int Cost(ItemDef i) => i.TryGetProperty<ItemVendableDef>(out var v) && v != null ? v.TotalMaterials : 0;

        static int ItemLevel(ItemDef i) => i.TryGetProperty<ItemLootDef>(out var l) && l != null ? l.ItemLevel : 0;

        static bool Treasure(ItemDef i) => i.TryGetProperty<ItemLootDef>(out var l) && l != null && l.Treasure;

        /// <summary>a pattern's item levels (-1: no limit), or null when it is not a pattern or they cannot be read</summary>
        static (int min, int max)? Levels(ILootAsset loot)
        {
            if (!(loot is LootPatternDef p) || pMin == null || pMax == null) return null;
            try { return ((int)pMin.GetValue(p), (int)pMax.GetValue(p)); }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ one entry
        /// <summary>an added entry's game asset, source, and items, resolved, or null when it is left out</summary>
        sealed class Resolved
        {
            internal ILootAsset Loot;
            internal ILootItemSource Source;
            internal ItemDef Item;
            internal List<(ItemDef item, float weight, string name)> Items;
        }

        static Resolved Resolve(CampaignEntry e, string lat, LootAddSpec a)
        {
            var r = new Resolved();
            if (a.Loot != null)
            {
                r.Loot = Find<ILootAsset>(a.Loot);
                if (!(r.Loot is ReferencableAsset))
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: add[{a.Index}].loot {a.Loot} is not a loot asset of this game, so the entry is left out.");
                    return null;
                }
            }
            if (a.Source != null)
            {
                r.Source = Find<ILootItemSource>(a.Source);
                if (!(r.Source is ReferencableAsset))
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: add[{a.Index}].items {a.Source} is not an item source of this game, so the entry is left out.");
                    return null;
                }
            }
            if (a.Item != null && (r.Item = Item(e, lat, a.Item)) == null) return null;
            if (a.Items != null)
            {
                r.Items = new List<(ItemDef, float, string)>();
                foreach (var p in a.Items)
                {
                    var i = Item(e, lat, p.Id);
                    if (i != null) r.Items.Add((i, (float)p.Weight, p.Id));
                }
                if (r.Items.Count == 0)
                {
                    e.Say(CampaignSeverity.Warning, $"{lat}: add[{a.Index}] has no item left, so the entry is left out.");
                    return null;
                }
                var lv = Levels(r.Loot);
                if (lv.HasValue && !r.Items.Any(x => InLevels(ItemLevel(x.item), lv.Value)))
                {
                    e.Say(CampaignSeverity.Error, $"{lat}: add[{a.Index}]: no item of its list has an item level from {Word(lv.Value.min)} to {Word(lv.Value.max)}, the pattern's, so the entry is left out.");
                    return null;
                }
            }
            return r;
        }

        static bool InLevels(int level, (int min, int max) lv) => (lv.min == -1 || level >= lv.min) && (lv.max == -1 || level <= lv.max);

        static string Word(int level) => level == -1 ? "any" : level.ToString(CultureInfo.InvariantCulture);

        // ------------------------------------------------------------------------------------------------ the listing's checks
        /// <summary>
        /// once per campaign, when it is first listed: every name of its stages' blocks against the game, and the
        /// creator's warnings that need the game's data (costs, item levels, entries that match nothing). Each mistake
        /// one line
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Check(CampaignEntry e, CampaignSystem.Content content)
        {
            for (int n = 1; n <= e.Spec.Stages.Count; n++)
            {
                var s = e.Stage(n);
                string at = $"campaign {e.Spec.Id}, stage {n}";
                try
                {
                    if (s.Loot != null) CheckLoot(e, s, at + ", loot", content);
                    if (s.Enemies != null) CheckEnemies(e, s.Enemies, at + ", enemies");
                }
                catch (Exception x)
                {
                    e.Say(CampaignSeverity.Warning, $"{at}: its loot and enemies could not be checked against the game ({x.GetType().Name}: {x.Message}).");
                    KitLog.Debug(x.ToString());
                }
            }
        }

        static void CheckLoot(CampaignEntry e, StageSpec s, string lat, CampaignSystem.Content content)
        {
            var l = s.Loot;
            var tables = new List<(string level, FacilityLootTableDef table)>();
            foreach (var name in s.Levels)
                if (content.Levels.TryGetValue(name, out var lv) && lv.lootTable.TryGetAsset(out FacilityLootTableDef t) && t != null) tables.Add((name, t));
            foreach (var (list, key) in new[] { (l.Remove, "remove"), (l.Weights, "weights") })
                foreach (var r in list)
                {
                    var loot = Find<ILootAsset>(r.Loot);
                    if (loot == null)
                    {
                        e.Say(CampaignSeverity.Warning, $"{lat}: {key}[{r.Index}].loot {r.Loot} is not a loot asset of this game, so the entry is left out.");
                        continue;
                    }
                    ILootItemSource src = null;
                    if (r.Items != null && (src = Find<ILootItemSource>(r.Items)) == null)
                    {
                        e.Say(CampaignSeverity.Warning, $"{lat}: {key}[{r.Index}].items {r.Items} is not an item source of this game, so the entry is left out.");
                        continue;
                    }
                    foreach (var (level, t) in tables)
                        if (!t.Entries.Any(x => Matches(r, loot, src, x)))
                            e.Say(CampaignSeverity.Warning, $"{lat}: {key}[{r.Index}] matches no entry of the loot table of {CampaignRules.Short(level)}, so it does nothing.");
                }
            double rollTimes = (l.Presets.Contains("rich") ? 1.5 : 1) * (l.Presets.Contains("lean") ? 0.7 : 1);
            foreach (var a in l.Add)
            {
                var r = Resolve(e, lat, a);
                if (r == null) continue;
                var items = r.Item != null ? new List<(ItemDef item, string name)> { (r.Item, a.Item) }
                                           : r.Items?.Select(x => (x.item, x.name)).ToList() ?? new List<(ItemDef, string)>();
                var lv = Levels(r.Loot);
                foreach (var (i, name) in items)
                {
                    if (lv.HasValue && !InLevels(ItemLevel(i), lv.Value))
                        e.Say(CampaignSeverity.Warning, $"{lat}: {name} has item level {ItemLevel(i)}, outside the pattern's {Word(lv.Value.min)} to {Word(lv.Value.max)}, so it never spawns.");
                    if (Treasure(i))
                        e.Say(CampaignSeverity.Info, $"{lat}: {name} is treasure, and free play takes treasure out of the loot.");
                    if (r.Loot != null && !(r.Loot is LootPatternDef)) continue;
                    // a plain item needs a roll's budget above its cost, a pattern's item a budget of its cost at least
                    int cost = Cost(i);
                    foreach (var (level, t) in tables)
                    {
                        int per = l.PerRoll ?? (int)System.Math.Round(t.BaseBudgetValue * (l.PerRollTimes ?? 1));
                        int budget = (int)(a.BudgetTimes * per * rollTimes);
                        bool never = r.Loot == null ? budget <= cost : budget < cost;
                        if (!never || per <= 0) continue;
                        double need = System.Math.Ceiling((cost + (r.Loot == null ? 1 : 0)) * 10.0 / (per * rollTimes)) / 10.0;
                        string hint = need <= CampaignStageFile.MaxTimes ? $" A budgetTimes of {need.ToString("0.#", CultureInfo.InvariantCulture)} lets it." : "";
                        e.Say(CampaignSeverity.Warning, $"{lat}: {name} costs {cost}, more than a roll's budget of {budget} in {CampaignRules.Short(level)}, so it never spawns.{hint}");
                    }
                }
            }
        }

        static void CheckEnemies(CampaignEntry e, EnemySpec x, string eat)
        {
            foreach (var (list, key) in new[] { (x.Rooms, "rooms"), (x.Halls, "halls") })
            {
                if (list == null) continue;
                int left = 0;
                foreach (var p in list)
                {
                    if (Find<EnemyEncounter>(p.Id) != null) { left++; continue; }
                    e.Say(CampaignSeverity.Warning, $"{eat}: {key}.encounters {p.Id} is not an enemy encounter of this game, so it is left out.");
                }
                if (left == 0) e.Say(CampaignSeverity.Warning, $"{eat}: {key}.encounters has no encounter left, so the level's own are kept.");
            }
            foreach (var s in x.Replace)
            {
                if (Find<SosigProfile>(s.From) == null)
                {
                    e.Say(CampaignSeverity.Warning, $"{eat}: replace[{s.Index}].from {s.From} is not a Sosig profile of this game, so the entry is left out.");
                    continue;
                }
                int left = 0;
                foreach (var p in s.To)
                {
                    if (Find<SosigProfile>(p.Id) != null) { left++; continue; }
                    e.Say(CampaignSeverity.Warning, $"{eat}: replace[{s.Index}].to {p.Id} is not a Sosig profile of this game, so it is left out.");
                }
                if (left == 0) e.Say(CampaignSeverity.Warning, $"{eat}: replace[{s.Index}] has no profile left, so the entry is left out.");
            }
            if (x.AlertPool != null && Find<SosigProfilePool>(x.AlertPool) == null)
                e.Say(CampaignSeverity.Warning, $"{eat}: alert.pool {x.AlertPool} is not a Sosig profile pool of this game, so the level's own is kept.");
        }

        // ------------------------------------------------------------------------------------------------ the stage's table
        static bool Matches(LootRuleSpec r, ILootAsset loot, ILootItemSource src, FacilityLootTableDef.LootTableEntry x)
        {
            if (x == null || !CampaignStageFile.Matches(r.Place, (int)x.LootClass)) return false;
            ILootAsset xl;
            try { xl = x.Loot; } catch (Exception) { return false; }
            if (!ReferenceEquals(xl, loot)) return false;
            if (src == null) return true;
            try { return ReferenceEquals(x.ItemSource, src); } catch (Exception) { return false; }
        }

        static FacilityLootTableDef.LootTableEntry Copy(FacilityLootTableDef.LootTableEntry from)
        {
            var to = new FacilityLootTableDef.LootTableEntry();
            foreach (var f in new[] { eClass, eLoot, eSource, eIncidence, eBudget }) f.SetValue(to, f.GetValue(from));
            return to;
        }

        static float Incidence(FacilityLootTableDef.LootTableEntry x) => (float)eIncidence.GetValue(x);

        static void SetIncidence(FacilityLootTableDef.LootTableEntry x, float v) => eIncidence.SetValue(x, v);

        static readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();
        static readonly HashSet<FacilityLootTableDef> ours = new HashSet<FacilityLootTableDef>();

        /// <summary>the last stage's table and lists, made for one generation, destroyed at the next</summary>
        static void Release()
        {
            foreach (var o in made)
                try
                {
                    if (o == null) continue;
                    if (o is StageItemList list) ContentTables.Remove(list, typeof(StageItemList), list.RefId.RefId);
                    UnityEngine.Object.Destroy(o);
                }
                catch (Exception) { }
            made.Clear();
            ours.Clear();
        }

        static FacilityLootTableDef BuildTable(CampaignEntry e, int stage, LootSpec l, FacilityLootTableDef incoming)
        {
            string lat = $"campaign {e.Spec.Id}, stage {stage}, loot";
            var level = Facility.Run.GetCurrentLevel();
            var la = level?.GetLevel();
            FacilityLootTableDef game = null;
            if (la != null) la.lootTable.TryGetAsset(out game);
            var weather = level?.GetWeather();
            FacilityLootTableDef extra = null;
            if (weather != null && weather.InjectLoot) weather.InjectLootTable.TryGetAsset(out extra);
            var start = game ?? incoming;
            var entries = new List<FacilityLootTableDef.LootTableEntry>();
            if (l.Base == CampaignStageFile.BaseGame) entries.AddRange(start.Entries.Where(x => x != null).Select(Copy));
            if (l.Weather && extra != null && game != null) entries.AddRange(extra.Entries.Where(x => x != null).Select(Copy));
            // the presets, by the entries' loot classes
            void Times(int flag, float t) { foreach (var x in entries) if (((int)x.LootClass & flag) != 0) SetIncidence(x, Incidence(x) * t); }
            void Drop(int flag) => entries.RemoveAll(x => ((int)x.LootClass & flag) != 0);
            foreach (var p in l.Presets)
            {
                switch (p)
                {
                    case "moreAmmo": Times(CampaignStageFile.Ammunition, 2f); break;
                    case "fewerGuns": Times(CampaignStageFile.Firearm, 0.5f); break;
                    case "noExplosives": Drop(CampaignStageFile.Explosive); break;
                    case "noPowerups": Drop(CampaignStageFile.Powerups); break;
                    case "meleeOnly": Drop(CampaignStageFile.Firearm); Times(CampaignStageFile.Melee, 2f); break;
                }
            }
            foreach (var r in l.Remove)
            {
                var loot = Find<ILootAsset>(r.Loot);
                ILootItemSource src = r.Items != null ? Find<ILootItemSource>(r.Items) : null;
                if (loot == null || (r.Items != null && src == null)) continue;
                entries.RemoveAll(x => Matches(r, loot, src, x));
            }
            foreach (var r in l.Weights)
            {
                var loot = Find<ILootAsset>(r.Loot);
                ILootItemSource src = r.Items != null ? Find<ILootItemSource>(r.Items) : null;
                if (loot == null || (r.Items != null && src == null)) continue;
                foreach (var x in entries) if (Matches(r, loot, src, x)) SetIncidence(x, (float)r.Weight);
            }
            foreach (var a in l.Add)
            {
                var r = Resolve(e, lat, a);
                if (r == null) continue;
                ILootAsset loot = r.Loot ?? r.Item;
                ILootItemSource src = r.Source;
                if (r.Items != null)
                {
                    var list = ScriptableObject.CreateInstance<StageItemList>();
                    if (list == null)
                    {
                        e.Say(CampaignSeverity.Warning, $"{lat}: add[{a.Index}]: TubeKit could not make its item list, so the entry is left out.");
                        continue;
                    }
                    list.name = $"{e.Spec.Id}.{stage}.{a.Index}";
                    list.hideFlags = HideFlags.DontUnloadUnusedAsset;
                    string id = e.Mod.ContentId("LootTable", list.name);
                    list.RefId = ExternalReference.Create(id);
                    foreach (var (item, w, _) in r.Items) { list.Items.Add(item); list.Weights.Add(w); }
                    ContentTables.AddRef(list, id);
                    made.Add(list);
                    if (r.Loot != null) src = list; else loot = list;
                }
                var x = new FacilityLootTableDef.LootTableEntry();
                eClass.SetValue(x, (LootClass)CampaignStageFile.AddFlags(a.Place));
                eLoot.SetValue(x, ExternalReference<ILootAsset>.Create(((ReferencableAsset)loot).RefId.RefId));
                eSource.SetValue(x, src != null ? ExternalReference<ILootItemSource>.Create(((ReferencableAsset)src).RefId.RefId) : default(ExternalReference<ILootItemSource>));
                eIncidence.SetValue(x, (float)a.Weight);
                eBudget.SetValue(x, (float)a.BudgetTimes);
                entries.Add(x);
            }
            // as the game's pick: a VendO rolls an entry of class VendO or Any, a room one that shares a class with it or is Any
            string where = CampaignRules.Short(la != null ? la.name : "?");
            if (!entries.Any(x => (int)x.LootClass == 0 || ((int)x.LootClass & CampaignStageFile.VendO) != 0) && (l.Base == CampaignStageFile.BaseGame || l.Add.Any(a => CampaignStageFile.ForVendo(a.Place))))
                e.Say(CampaignSeverity.Warning, $"{lat}: no entry is left for the VendOs of {where}, so they stand empty.");
            if (!entries.Any(x => ((int)x.LootClass & ~CampaignStageFile.VendO) != 0 || (int)x.LootClass == 0) && (l.Base == CampaignStageFile.BaseGame || l.Add.Any(a => CampaignStageFile.ForRooms(a.Place))))
                e.Say(CampaignSeverity.Warning, $"{lat}: no entry is left for the rooms of {where}, so they hold no loot but junk.");
            double rollTimes = (l.Presets.Contains("rich") ? 1.5 : 1) * (l.Presets.Contains("lean") ? 0.7 : 1);
            int total = (int)System.Math.Round((l.Total ?? start.TotalBudget * (l.TotalTimes ?? 1)) * rollTimes, MidpointRounding.AwayFromZero);
            int per = (int)System.Math.Round((l.PerRoll ?? start.BaseBudgetValue * (l.PerRollTimes ?? 1)) * rollTimes, MidpointRounding.AwayFromZero);
            var table = ScriptableObject.CreateInstance<FacilityLootTableDef>();
            table.name = $"{e.Spec.Id}.{stage}";
            table.hideFlags = HideFlags.DontUnloadUnusedAsset;
            table.RefId = ExternalReference.Create(e.Mod.ContentId("FacilityLootTableDef", table.name));
            tEntries.SetValue(table, entries);
            tTotal.SetValue(table, System.Math.Max(0, total));
            tBase.SetValue(table, System.Math.Max(1, per));
            tDensity.SetValue(table, tDensity.GetValue(start));
            made.Add(table);
            ours.Add(table);
            TablesBuilt++;
            LastEntries.Clear();
            foreach (var x in entries)
            {
                string loot = null, src = null;
                try { loot = (x.Loot as ReferencableAsset)?.RefId.RefId; } catch (Exception) { }
                try { src = (x.ItemSource as ReferencableAsset)?.RefId.RefId; } catch (Exception) { }
                LastEntries.Add($"{(int)x.LootClass}|{loot}|{src ?? "none"}|{x.Incidence.ToString("R", CultureInfo.InvariantCulture)}|{x.BudgetMultiplier.ToString("R", CultureInfo.InvariantCulture)}");
            }
            LastTotal = table.TotalBudget;
            LastPerRoll = table.BaseBudgetValue;
            KitLog.Info($"campaigns: stage {stage} of {e.Spec.Id} rolls its own loot table: {entries.Count} entries, a budget of {LastTotal} and {LastPerRoll} a roll");
            return table;
        }

        // ------------------------------------------------------------------------------------------------ the stage's enemies
        /// <summary>what the hooks swap while one stage of TubeKit's generates and plays</summary>
        sealed class Plan
        {
            internal RunInfo Run;
            internal readonly Dictionary<LevelLayoutUtils.EnemyEncounterGroup, LevelLayoutUtils.EnemyEncounterGroup> Rooms =
                new Dictionary<LevelLayoutUtils.EnemyEncounterGroup, LevelLayoutUtils.EnemyEncounterGroup>();
            internal readonly List<(LevelLayoutUtils.HallEnemies from, LevelLayoutUtils.HallEnemies to)> Halls = new List<(LevelLayoutUtils.HallEnemies, LevelLayoutUtils.HallEnemies)>();
            internal readonly HashSet<object> NoCivilians = new HashSet<object>();
            internal readonly HashSet<SosigSquadDef> NoSquads = new HashSet<SosigSquadDef>();
            internal readonly Dictionary<SosigProfile, List<(SosigProfile to, float weight)>> Swaps = new Dictionary<SosigProfile, List<(SosigProfile, float)>>();
            internal DeterministicRandom SwapRandom;
        }

        static Plan active;

        static List<LevelLayoutUtils.EnemyEncounterGroup.Choice> Choices(List<WeightedName> list)
        {
            var out_ = new List<LevelLayoutUtils.EnemyEncounterGroup.Choice>();
            if (list == null) return out_;
            foreach (var p in list)
            {
                var enc = Find<EnemyEncounter>(p.Id);
                if (enc != null) out_.Add(new LevelLayoutUtils.EnemyEncounterGroup.Choice { encounter = ExternalReference<EnemyEncounter>.Create(enc.RefId.RefId), weight = (float)p.Weight });
            }
            return out_;
        }

        static void BuildEnemies(Plan plan, EnemySpec x, LevelLayoutCreator creator, int seed)
        {
            float times = (float)(x.CountTimes ?? 1);
            var rooms = Choices(x.Rooms);
            var halls = Choices(x.Halls);
            for (var t = creator.GetType(); t != null && t != typeof(ScriptableObject); t = t.BaseType)
                foreach (var f in t.GetFields(Any | BindingFlags.DeclaredOnly))
                {
                    if (f.IsStatic) continue;
                    var v = f.GetValue(creator);
                    if (v == null) continue;
                    if (f.FieldType == typeof(LevelLayoutUtils.EnemyEncounterGroup))
                    {
                        var g = (LevelLayoutUtils.EnemyEncounterGroup)v;
                        if (plan.Rooms.ContainsKey(g) || (x.RoomChance == null && x.Rooms == null && x.CountTimes == null)) continue;
                        float chance = (float)(x.RoomChance ?? g.spawnChance) * times;
                        plan.Rooms[g] = new LevelLayoutUtils.EnemyEncounterGroup
                        {
                            spawnChance = Mathf.Clamp01(chance),
                            choices = rooms.Count > 0 ? rooms.ToArray() : (g.choices ?? new LevelLayoutUtils.EnemyEncounterGroup.Choice[0]),
                        };
                    }
                    else if (f.FieldType == typeof(LevelLayoutUtils.HallEnemies))
                    {
                        var h = (LevelLayoutUtils.HallEnemies)v;
                        if (x.HallDensity == null && x.HallMin == null && x.HallMax == null && x.Halls == null && x.CountTimes == null) continue;
                        var to = h;
                        if (halls.Count > 0) to.enemies = new LevelLayoutUtils.EnemyEncounterGroup { spawnChance = h.enemies != null ? h.enemies.spawnChance : 1f, choices = halls.ToArray() };
                        to.density = (float)(x.HallDensity ?? h.density) * times;
                        if (x.HallMin.HasValue) to.minPerHall = x.HallMin.Value;
                        if (x.HallMax.HasValue) to.maxPerHall = x.HallMax.Value;
                        if (to.maxPerHall < to.minPerHall) to.maxPerHall = to.minPerHall;
                        plan.Halls.Add((h, to));
                    }
                    else if (f.FieldType == typeof(LevelLayoutUtils.CivilianSpawner))
                    {
                        if (x.Civilians == false) plan.NoCivilians.Add(v);
                    }
                    else if (f.FieldType == typeof(ExternalReference<SosigSquadDef>))
                    {
                        if (x.Boss == false && ((ExternalReference<SosigSquadDef>)v).TryGetAsset(out var sq) && sq != null) plan.NoSquads.Add(sq);
                    }
                }
            foreach (var s in x.Replace)
            {
                var from = Find<SosigProfile>(s.From);
                if (from == null) continue;
                var to = new List<(SosigProfile, float)>();
                foreach (var p in s.To)
                {
                    var q = Find<SosigProfile>(p.Id);
                    if (q != null) to.Add((q, (float)p.Weight));
                }
                if (to.Count > 0) plan.Swaps[from] = to;
            }
            plan.SwapRandom = new DeterministicRandom(unchecked(seed * 31 + 0x5A17));
        }

        static Plan Active(out RunInfo ri)
        {
            ri = null;
            var plan = active;
            if (plan == null) return null;
            ri = CampaignSystem.StageOf(Facility.Run);
            if (ri == null || ri.Entry != plan.Run.Entry || ri.Stage != plan.Run.Stage) return null;
            return plan;
        }

        // ------------------------------------------------------------------------------------------------ the hooks
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforePostGenerate(LevelLayoutCreator __instance, ref FacilityLootTableDef lootTable, ref LootBudget lootBudget, int seed)
        {
            try
            {
                if (lootTable != null && ours.Contains(lootTable)) return;   // an override calling its base: set once
                var ri = CampaignSystem.StageOf(Facility.Run);
                var spec = ri?.Spec;
                if (spec == null || (spec.Loot == null && spec.Enemies == null))
                {
                    active = null;
                    return;
                }
                Release();
                LastSwaps.Clear();
                var plan = new Plan { Run = ri };
                if (spec.Enemies != null) BuildEnemies(plan, spec.Enemies, __instance, seed);
                FacilityLootTableDef table = null;
                if (spec.Loot != null && lootTable != null) table = BuildTable(ri.Entry, ri.Stage, spec.Loot, lootTable);
                active = plan;
                if (table != null)
                {
                    lootTable = table;
                    lootBudget = new LootBudget { RemainingBudget = table.TotalBudget, BaseBudgetValue = table.BaseBudgetValue };
                }
                if (spec.Enemies != null)
                    KitLog.Info($"campaigns: stage {ri.Stage} of {ri.Entry.Spec.Id} spawns its own enemies: {plan.Rooms.Count} room group(s), {plan.Halls.Count} hall group(s), {plan.Swaps.Count} swap(s)"
                                + (plan.NoCivilians.Count > 0 ? ", no civilians" : "") + (plan.NoSquads.Count > 0 ? ", no boss" : ""));
            }
            catch (Exception x)
            {
                active = null;
                KitLog.WarningOnce("tk-campaign-stage", "TubeKit could not set a stage's loot and enemies, so the stage has the game's own: " + x.GetType().Name + ": " + x.Message);
                KitLog.Debug(x.ToString());
            }
        }

        static void BeforeRoomEncounter(ref LevelLayoutUtils.EnemyEncounterGroup encounterGroup)
        {
            try
            {
                var plan = Active(out _);
                if (plan == null || encounterGroup == null || !plan.Rooms.TryGetValue(encounterGroup, out var g)) return;
                encounterGroup = g;
                RoomGroupsSwapped++;
            }
            catch (Exception) { }
        }

        static void BeforeHallPatrol(ref LevelLayoutUtils.HallEnemies enemies)
        {
            try
            {
                var plan = Active(out _);
                if (plan == null) return;
                foreach (var (from, to) in plan.Halls)
                    if (ReferenceEquals(from.enemies, enemies.enemies) && from.density == enemies.density && from.minPerHall == enemies.minPerHall
                        && from.maxPerHall == enemies.maxPerHall && ReferenceEquals(from.customPatrolBehavior, enemies.customPatrolBehavior))
                    {
                        enemies = to;
                        HallsSwapped++;
                        return;
                    }
            }
            catch (Exception) { }
        }

        static bool BeforeCivilians(object __instance)
        {
            try
            {
                var plan = Active(out _);
                if (plan == null || !plan.NoCivilians.Contains(__instance)) return true;
                CiviliansSkipped++;
                return false;
            }
            catch (Exception) { return true; }
        }

        static bool BeforeSquad(SosigSquadDef squadDef)
        {
            try
            {
                var plan = Active(out var ri);
                if (plan == null || squadDef == null || !plan.NoSquads.Contains(squadDef)) return true;
                SquadsSkipped++;
                KitLog.Info($"campaigns: stage {ri.Stage} of {ri.Entry.Spec.Id} has no boss squad ({squadDef.name})");
                return false;
            }
            catch (Exception) { return true; }
        }

        static void BeforeSosig(ref SosigProfile profile)
        {
            try
            {
                var plan = Active(out _);
                if (plan == null || profile == null || plan.Swaps.Count == 0 || !plan.Swaps.TryGetValue(profile, out var to)) return;
                float total = 0f;
                foreach (var t in to) total += t.weight;
                float r = plan.SwapRandom.Value * total;
                var pick = to[to.Count - 1].to;
                foreach (var t in to)
                {
                    r -= t.weight;
                    if (r < 0f) { pick = t.to; break; }
                }
                LastSwaps.Add(profile.name + ">" + pick.name);
                profile = pick;
                SosigsSwapped++;
            }
            catch (Exception) { }
        }

        static void BeforeFacilityStart(out bool __state)
        {
            __state = false;
            try
            {
                var run = Facility.Run;
                var x = CampaignSystem.StageOf(run)?.Spec?.Enemies;
                if (x == null || x.Repopulate != false || run.config.disableRepopulation) return;
                run.config.disableRepopulation = true;
                __state = true;
                RepopulationKeptOff++;
            }
            catch (Exception) { }
        }

        static void AfterFacilityStart()
        {
            try
            {
                var ri = CampaignSystem.StageOf(Facility.Run);
                var x = ri?.Spec?.Enemies;
                if (x == null || (x.AlertPool == null && x.AlertFirst == null)) return;
                var sec = Singleton<SecuritySystem>.I;
                if (sec == null) return;
                var pool = x.AlertPool != null ? Find<SosigProfilePool>(x.AlertPool) : null;
                if (pool != null) sec.responseSosigs = ExternalReference<SosigProfilePool>.Create(pool.RefId.RefId);
                if (x.AlertFirst.HasValue) sec.firstResponderCount = x.AlertFirst.Value;
                AlertsSet++;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-campaign-alert", "TubeKit could not set a stage's alert responders: " + e.GetType().Name + ": " + e.Message); }
        }

        static Exception FacilityStartDone(bool __state, Exception __exception)
        {
            try { if (__state && Facility.Run != null) Facility.Run.config.disableRepopulation = false; }
            catch (Exception) { }
            return __exception;
        }
    }
}
