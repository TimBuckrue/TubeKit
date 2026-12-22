// A campaign's definition (the public API) and its spec (what the rules and the game side read), both ways. A stage's
// loot and enemies blocks made in code are written as campaigns.json writes them (StageJson) and read by the file's
// reader in CampaignRules.CheckShape, so a campaign made in code gets the file's messages.
using System;
using System.Collections.Generic;
using System.Linq;

namespace TubeKit.Backend
{
    internal static class CampaignConvert
    {
        static readonly string[] Extracts = { CampaignRules.ExtractContainer, CampaignRules.ExtractEverything, CampaignRules.ExtractNone };
        static readonly string[] Difficulties = { CampaignRules.DifficultyEasy, CampaignRules.DifficultyNormal, CampaignRules.DifficultyHard };

        internal static CampaignSpec ToSpec(CampaignDefinition d)
        {
            var c = new CampaignSpec
            {
                Id = d.Id,
                Name = d.Name,
                Description = d.Description ?? "",
                Banner = d.BannerFile,
                MinPlayerLevel = d.MinPlayerLevel,
                Difficulty = (int)d.Difficulty >= 0 && (int)d.Difficulty < Difficulties.Length ? Difficulties[(int)d.Difficulty] : "?",
                Seed = d.Seed,
                GameBuild = d.GameBuild,
            };
            foreach (var l in d.Loadouts)
            {
                if (l == null) { c.Loadouts.Add(null); continue; }
                var ls = new LoadoutSpec
                {
                    Id = l.Id,
                    Game = l.GameLoadout,
                    Name = l.Name,
                    Description = l.Description ?? "",
                    Picture = l.PictureFile,
                    Randomized = l.Randomized,
                    Price = l.Price,
                };
                foreach (var it in l.Items) ls.Items.Add(it == null ? null : new LoadoutItemSpec { Item = it.Item, Count = it.Count });
                c.Loadouts.Add(ls);
            }
            foreach (var s in d.Stages)
            {
                if (s == null) { c.Stages.Add(null); continue; }
                var ss = new StageSpec
                {
                    Label = s.Label,
                    Seed = s.Seed,
                    Extract = (int)s.Extract >= 0 && (int)s.Extract < Extracts.Length ? Extracts[(int)s.Extract] : "?",
                    Next = s.Next,
                    DoorTo = s.KeycardDoor?.To,
                    DoorCard = s.KeycardDoor == null ? null : ((int)s.KeycardDoor.Card >= 0 && (int)s.KeycardDoor.Card < CampaignRules.Cards.Length ? CampaignRules.Cards[(int)s.KeycardDoor.Card] : "?"),
                };
                ss.Levels.AddRange(s.Levels.Where(x => x != null));
                if (s.Levels.Any(x => x == null)) ss.Levels.Add(null);
                if (s.Loot != null) ss.LootJson = StageJson.Loot(s.Loot);
                if (s.Enemies != null) ss.EnemiesJson = StageJson.Enemies(s.Enemies);
                c.Stages.Add(ss);
            }
            return c;
        }

        internal static CampaignDefinition ToDefinition(CampaignSpec c)
        {
            var d = new CampaignDefinition
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description ?? "",
                BannerFile = c.Banner,
                MinPlayerLevel = c.MinPlayerLevel,
                Difficulty = (CampaignDifficulty)System.Math.Max(0, System.Array.IndexOf(Difficulties, c.Difficulty)),
                Seed = c.Seed,
                GameBuild = c.GameBuild,
            };
            foreach (var l in c.Loadouts)
            {
                var cl = new CampaignLoadout
                {
                    Id = l.Id,
                    GameLoadout = l.Game,
                    Name = l.Name,
                    Description = l.Description ?? "",
                    PictureFile = l.Picture,
                    Randomized = l.Randomized,
                    Price = l.Price,
                };
                foreach (var it in l.Items) cl.Items.Add(new LoadoutItem { Item = it.Item, Count = it.Count });
                d.Loadouts.Add(cl);
            }
            foreach (var s in c.Stages)
            {
                var cs = new CampaignStage
                {
                    Label = s.Label,
                    Seed = s.Seed,
                    Extract = (ExtractRule)System.Math.Max(0, System.Array.IndexOf(Extracts, s.Extract)),
                    Next = s.Next,
                    KeycardDoor = s.DoorTo.HasValue ? new KeycardDoor { To = s.DoorTo.Value, Card = (Keycard)System.Math.Max(0, System.Array.IndexOf(CampaignRules.Cards, s.DoorCard)) } : null,
                };
                foreach (var l in s.Levels) cs.Levels.Add(l);
                if (s.Loot != null) cs.Loot = ToLoot(s.Loot);
                if (s.Enemies != null) cs.Enemies = ToEnemies(s.Enemies);
                d.Stages.Add(cs);
            }
            return d;
        }

        static readonly LootPreset[] PresetValues =
        {
            LootPreset.MoreAmmo, LootPreset.FewerGuns, LootPreset.NoExplosives, LootPreset.NoPowerups, LootPreset.MeleeOnly, LootPreset.Rich, LootPreset.Lean,
        };

        static void Picks(IList<WeightedId> to, List<WeightedName> from)
        {
            if (from == null) return;
            foreach (var p in from) to.Add(WeightedId.Of(p.Id, p.Weight));
        }

        static StageLoot ToLoot(LootSpec l)
        {
            var o = new StageLoot
            {
                FromGame = l.Base != CampaignStageFile.BaseNone,
                TotalBudget = l.Total,
                PerRollBudget = l.PerRoll,
                TotalBudgetTimes = l.TotalTimes,
                PerRollBudgetTimes = l.PerRollTimes,
                WeatherLoot = l.Weather,
            };
            foreach (var p in l.Presets)
            {
                int i = Array.IndexOf(CampaignStageFile.Presets, p);
                if (i >= 0) o.Presets.Add(PresetValues[i]);
            }
            foreach (var (list, into) in new[] { (l.Remove, o.Remove), (l.Weights, o.Weights) })
                foreach (var r in list)
                {
                    var x = new LootRule { Loot = r.Loot, ItemSource = r.Items, Weight = into == o.Weights ? r.Weight : (double?)null };
                    foreach (var p in r.Place) x.Places.Add(p);
                    into.Add(x);
                }
            foreach (var a in l.Add)
            {
                var x = new LootEntry { Weight = a.Weight, BudgetTimes = a.BudgetTimes, Item = a.Item, Loot = a.Loot, ItemSource = a.Source };
                foreach (var p in a.Place) x.Places.Add(p);
                Picks(x.Items, a.Items);
                o.Add.Add(x);
            }
            return o;
        }

        static StageEnemies ToEnemies(EnemySpec e)
        {
            var o = new StageEnemies
            {
                RoomChance = e.RoomChance,
                HallDensity = e.HallDensity,
                HallMin = e.HallMin,
                HallMax = e.HallMax,
                CountTimes = e.CountTimes,
                Civilians = e.Civilians,
                Boss = e.Boss,
                AlertPool = e.AlertPool,
                AlertFirst = e.AlertFirst,
                Repopulate = e.Repopulate,
            };
            Picks(o.RoomEncounters, e.Rooms);
            Picks(o.HallEncounters, e.Halls);
            foreach (var s in e.Replace)
            {
                var x = new SosigSwap { From = s.From };
                Picks(x.To, s.To);
                o.Replace.Add(x);
            }
            return o;
        }
    }
}
