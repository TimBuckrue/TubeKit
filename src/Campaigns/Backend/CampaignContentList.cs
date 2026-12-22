// The names a campaign's loot and enemies blocks take, for the content listing (tubekit.py content, ContentList): the
// game's loot assets, item sources, loot tables, Facility levels with their loot table and enemy groups, enemy encounters
// with their Sosig types, Sosig profiles, and profile pools. Each entry has "asset", the asset's name, which is what a
// campaign's file writes, and the facts a creator needs to choose. tubekit.py campaigns --content checks a file's names
// against these. Read from the content tables, never resolved through anything but the assets' own references.
//
// Game side (v200596): ILootAsset, ILootItemSource, ItemDef, LootPatternDef (_minItemLevel, _maxItemLevel),
// FacilityLootTableDef (Entries, TotalBudget, BaseBudgetValue), FacilityLevel (lootTable, layout, alertResponseSosigs,
// firstAlertResponderCount, repopulate), LevelLayoutUtils.EnemyEncounterGroup, HallEnemies, CivilianSpawner,
// SosigSquadDef, EnemyEncounter (enemies), SosigProfile (killPoints), SosigProfilePool.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.PCG;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class CampaignContentList
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        static string Name(object a) => a is UnityEngine.Object o && o != null ? o.name : null;

        static IEnumerable<object> Fields(object o, Type type)
        {
            for (var t = o?.GetType(); t != null && t != typeof(ScriptableObject) && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(Any | BindingFlags.DeclaredOnly))
                    if (f.FieldType == type) yield return f.GetValue(o);
        }

        static IEnumerable<string> Choices(LevelLayoutUtils.EnemyEncounterGroup g)
        {
            if (g?.choices == null) yield break;
            foreach (var c in g.choices)
            {
                if (c == null) continue;
                EnemyEncounter e = null;
                try { e = c.encounter.GetAsset(); } catch (Exception) { }
                yield return (e != null ? e.name : c.encounter.RefId) + " " + c.weight.ToString("0.##", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>adds the kinds to the listing. source tells where an ID comes from (the game or a mod)</summary>
        internal static void Collect(ContentListFile file, Func<string, string> source)
        {
            foreach (var a in ContentTables.ByExtRef.Values.Distinct().Where(x => x != null).OrderBy(x => x.RefId.RefId, StringComparer.Ordinal))
            {
                string id = a.RefId.RefId;
                if (string.IsNullOrEmpty(id)) continue;
                string src = source(id);
                try
                {
                    if (a is ILootAsset && !(a is ItemDef) && !(a is StageItemList))
                    {
                        file.Add("loot-assets", id, a.name, src);
                        file.Field("loot-assets", id, "asset", a.name);
                        file.Field("loot-assets", id, "type", a.GetType().Name);
                        if (a is LootPatternDef p)
                        {
                            var min = typeof(LootPatternDef).GetField("_minItemLevel", Any);
                            var max = typeof(LootPatternDef).GetField("_maxItemLevel", Any);
                            if (min != null && max != null)
                            {
                                file.Field("loot-assets", id, "minItemLevel", (int)min.GetValue(p));
                                file.Field("loot-assets", id, "maxItemLevel", (int)max.GetValue(p));
                            }
                        }
                    }
                    if (a is ILootItemSource && !(a is ItemDef) && !(a is StageItemList))
                    {
                        file.Add("item-sources", id, a.name, src);
                        file.Field("item-sources", id, "asset", a.name);
                        file.Field("item-sources", id, "type", a.GetType().Name);
                    }
                    if (a is FacilityLootTableDef t)
                    {
                        file.Add("loot-tables", id, a.name, src);
                        file.Field("loot-tables", id, "asset", a.name);
                        file.Field("loot-tables", id, "totalBudget", t.TotalBudget);
                        file.Field("loot-tables", id, "perRoll", t.BaseBudgetValue);
                        file.Field("loot-tables", id, "entries", t.Entries.Where(x => x != null).Select(x =>
                        {
                            string loot = null, items = null;
                            try { loot = Name(x.Loot); } catch (Exception) { }
                            try { items = Name(x.ItemSource); } catch (Exception) { }
                            return $"{x.LootClass} | {loot ?? "none"} | {items ?? "no source"} | weight {x.Incidence.ToString("0.###", CultureInfo.InvariantCulture)}"
                                   + $" | budget {x.BudgetMultiplier.ToString("0.###", CultureInfo.InvariantCulture)}";
                        }));
                    }
                    if (a is FacilityLevel l)
                    {
                        file.Add("facility-levels", id, string.IsNullOrEmpty(l.displayName) ? l.name : l.displayName, src);
                        file.Field("facility-levels", id, "asset", l.name);
                        if (l.lootTable.TryGetAsset(out FacilityLootTableDef lt) && lt != null) file.Field("facility-levels", id, "lootTable", lt.name);
                        var creator = l.layout;
                        file.Field("facility-levels", id, "roomEncounters", Fields(creator, typeof(LevelLayoutUtils.EnemyEncounterGroup))
                            .SelectMany(g => Choices(g as LevelLayoutUtils.EnemyEncounterGroup)).Distinct());
                        file.Field("facility-levels", id, "hallEncounters", Fields(creator, typeof(LevelLayoutUtils.HallEnemies))
                            .SelectMany(h => Choices(((LevelLayoutUtils.HallEnemies)h).enemies)).Distinct());
                        file.Field("facility-levels", id, "civilians", Fields(creator, typeof(LevelLayoutUtils.CivilianSpawner)).Any(x => x != null));
                        var boss = Fields(creator, typeof(ExternalReference<SosigSquadDef>)).Select(r => ((ExternalReference<SosigSquadDef>)r).TryGetAsset(out var sq) ? sq : null).FirstOrDefault(x => x != null);
                        if (boss != null) file.Field("facility-levels", id, "boss", boss.name);
                        if (l.alertResponseSosigs.TryGetAsset(out SosigProfilePool pool) && pool != null) file.Field("facility-levels", id, "alertPool", pool.name);
                        file.Field("facility-levels", id, "alertFirst", l.firstAlertResponderCount);
                        file.Field("facility-levels", id, "repopulate", l.repopulate);
                    }
                    if (a is EnemyEncounter enc)
                    {
                        file.Add("enemy-encounters", id, a.name, src);
                        file.Field("enemy-encounters", id, "asset", a.name);
                        var sosigs = new List<string>();
                        int weenies = 0;
                        foreach (var p in enc.enemies ?? new EnemyEncounter.PotentialEnemy[0])
                        {
                            if (p == null) continue;
                            var all = p.randomChoice ? (p.choices ?? new EnemyEncounter.PotentialEnemy.Choice[0]).Select(c => c?.enemy) : new[] { p.enemy };
                            foreach (var en in all)
                            {
                                if (en == null) continue;
                                if (en.type == EnemyEncounter.Enemy.Type.Weenie) { weenies++; continue; }
                                SosigProfile sp = null;
                                try { sp = en.sosig.GetAsset(); } catch (Exception) { }
                                sosigs.Add((sp != null ? sp.name : en.sosig.RefId) + (p.probability < 1f ? " " + p.probability.ToString("0.##", CultureInfo.InvariantCulture) : ""));
                            }
                        }
                        file.Field("enemy-encounters", id, "sosigs", sosigs);
                        file.Field("enemy-encounters", id, "weenies", weenies);
                    }
                    if (a is SosigProfile sosig)
                    {
                        file.Add("sosig-profiles", id, a.name, src);
                        file.Field("sosig-profiles", id, "asset", a.name);
                        file.Field("sosig-profiles", id, "killPoints", sosig.killPoints);
                    }
                    if (a is SosigProfilePool)
                    {
                        file.Add("sosig-pools", id, a.name, src);
                        file.Field("sosig-pools", id, "asset", a.name);
                    }
                }
                catch (Exception e) { file.AddProblem($"{id} could not be listed for campaigns: {e.GetType().Name}: {e.Message}"); }
            }
            foreach (var k in new[] { "loot-assets", "item-sources", "loot-tables", "facility-levels", "enemy-encounters", "sosig-profiles", "sosig-pools" }) file.Kind(k);
        }
    }
}
