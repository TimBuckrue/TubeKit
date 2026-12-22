// The rules of a custom campaign that do not need the game: the limits, the game's Facility levels by name, which of
// them have a key card door, the route (next stages, key card doors, the way home), and the checks a campaign made in
// code gets that the file reader does for a file. Unity-free and game-free: the offline test compiles it on .NET, and
// python\tubekit_py\campaignpkg.py follows it rule by rule with the same messages. Change a rule in both places.
//
// Levels are named by asset name. Offline, and when the content is not up, the table below is the game build
// v200596's. In the game, the level's presence in the content tables decides, so a later build's new level is taken.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal static class CampaignRules
    {
        internal const int MinLevel = 1, MaxLevel = 30, MaxLoadouts = 12, MaxStages = 99, MaxItems = 64, MaxCount = 99;
        internal const int MaxLevelChoices = 8, MaxLabel = 40, MaxSeed = 2147483646;
        internal const string RandomWord = "random", EndWord = "end";
        internal const string ExtractContainer = "container", ExtractEverything = "everything", ExtractNone = "none";
        internal static readonly string[] ExtractRules = { ExtractContainer, ExtractEverything, ExtractNone };
        internal const string DifficultyEasy = "easy", DifficultyNormal = "normal", DifficultyHard = "hard";
        internal static readonly string[] Difficulties = { DifficultyEasy, DifficultyNormal, DifficultyHard };
        internal static readonly string[] Cards = { "L0", "L1", "L2", "L3", "L4", "L5", "L6", "L7", "WRH" };
        internal const string SeedRule = "seed must be a whole number from 0 to 2147483646, or random.";
        internal const string NextRule = "next must be a later stage or end.";
        internal const string DoorToRule = "keycardDoor.to must be a later stage.";
        internal const string CardRule = "keycardDoor.card must be L0 to L7 or WRH.";
        internal const string PriceRule = "price must be a whole number of Money from 0, such as 1500.";
        internal const string MoneyOnlyRule = "price is Money only, like the game's own loadouts, so Meat, Mustard, and Metal cannot be part of it. Write the Money alone, such as \"price\": 1500.";
        /// <summary>the resources a loadout's price never holds (a Hub item's price does)</summary>
        internal static readonly string[] OtherResources = { "meat", "mustard", "metal" };
        internal const string OwnPrefix = "own:";
        internal const string GameModule = "footlong.base";

        // ------------------------------------------------------------------------------------------------ the levels
        internal const string UpperReach = "FLevel_Bunker1_UpperReach", InfectedReach = "FLevel_Bunker1_InfectedReach",
            Offices = "FLevel_Bunker2_Offices", Warehouses = "FLevel_Bunker3_Warehouses", Habs = "FLevel_Bunker4_Habs",
            Stilts = "FLevel_Bunker5_Stilts", Bridge = "FLevel_Bunker6_Bridge";

        /// <summary>the game's seven campaign levels, in the campaign's order</summary>
        internal static readonly string[] CampaignLevels = { UpperReach, InfectedReach, Offices, Warehouses, Habs, Stilts, Bridge };

        /// <summary>the game's levels outside its campaign (build v200596)</summary>
        internal static readonly string[] TestLevels =
        {
            "FLevel_AntonTest1", "FLevel_RotTest", "FLevel_HallReflectionCap", "FLevel_Nathan_Test", "FLevel_Wishlist",
            "FLevel_Bunker_BigRandom", "FLevel_Bunker3_Warehouses_NoEnemies",
        };

        /// <summary>the levels whose extraction room has a key card door (a warp exit)</summary>
        internal static readonly string[] DoorLevels = { UpperReach, InfectedReach, Offices, Warehouses, Habs };

        /// <summary>a level's short name for messages, as the game shows it</summary>
        internal static string Short(string level)
        {
            switch (level)
            {
                case UpperReach: return "Upper Reach";
                case InfectedReach: return "Infected Reach";
                case Offices: return "Offices";
                case Warehouses: return "Warehouses";
                case Habs: return "Habs";
                case Stilts: return "Stilts";
                case Bridge: return "the Bridge";
                default: return level;
            }
        }

        /// <summary>words joined as a list: "a", "a and b", "a, b, and c"</summary>
        internal static string Join(IList<string> words)
        {
            if (words.Count == 0) return "";
            if (words.Count == 1) return words[0];
            if (words.Count == 2) return words[0] + " and " + words[1];
            return string.Join(", ", words.Take(words.Count - 1)) + ", and " + words[words.Count - 1];
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        // ------------------------------------------------------------------------------------------------ items
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        static readonly Regex PathChars = new Regex("^[A-Za-z0-9_./-]+$");
        static readonly Regex ContentId = new Regex("^extref://[a-z0-9._-]+/[A-Za-z0-9_./-]+$");

        /// <summary>null when a loadout item's name has a form TubeKit reads, else the rest of "items[n].item ..."</summary>
        internal static string ItemNameProblem(string item)
        {
            if (item.StartsWith(OwnPrefix, StringComparison.Ordinal))
                return IdChars.IsMatch(item.Substring(OwnPrefix.Length)) ? null : "must name the mod's item as own:<id>, with letters, digits, and underscores.";
            if (item.StartsWith("extref://", StringComparison.Ordinal))
                return ContentId.IsMatch(item) ? null : "is not a content ID.";
            return PathChars.IsMatch(item) && !item.StartsWith("/") && !item.EndsWith("/") ? null : "must be a game item's content path, a content ID, or own:<id>.";
        }

        /// <summary>the content ID a loadout item names, or null for own:&lt;id&gt; (the mod resolves those)</summary>
        internal static string ItemContentId(string item)
        {
            if (item.StartsWith(OwnPrefix, StringComparison.Ordinal)) return null;
            if (item.StartsWith("extref://", StringComparison.Ordinal)) return item;
            return "extref://" + GameModule + "/" + item;
        }

        // ------------------------------------------------------------------------------------------------ the shape
        /// <summary>
        /// the checks the file reader makes, for a campaign made in code: each mistake one error. A loadout with a mistake
        /// is left out of the list
        /// </summary>
        internal static void CheckShape(CampaignSpec c, List<CampaignMessage> outp)
        {
            void Err(string t) { outp.Add(new CampaignMessage(CampaignSeverity.Error, t)); c.Valid = false; }
            if (c.Id == null || !IdChars.IsMatch(c.Id)) { Err($"campaign {c.Id ?? "(no id)"}: id must be letters, digits, and underscores."); return; }
            string at = "campaign " + c.Id;
            if (string.IsNullOrWhiteSpace(c.Name)) Err(at + ": name is missing.");
            if (c.MinPlayerLevel < MinLevel || c.MinPlayerLevel > MaxLevel) Err(at + $": minPlayerLevel must be a whole number from {MinLevel} to {MaxLevel}.");
            if (Array.IndexOf(Difficulties, c.Difficulty) < 0) Err(at + ": difficulty must be easy, normal, or hard.");
            if (c.Seed.HasValue && (c.Seed < 0 || c.Seed > MaxSeed)) Err(at + $": seed must be a whole number from 0 to {MaxSeed}.");
            if (c.Loadouts.Count < 1 || c.Loadouts.Count > MaxLoadouts) Err(at + $": loadouts must be a list of 1 to {MaxLoadouts}.");
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var l in c.Loadouts.ToList())
            {
                string why = LoadoutProblem(l);
                string key = l?.Key;
                if (why == null && !keys.Add(key)) why = "it is in the list twice.";
                if (why == null) continue;
                outp.Add(new CampaignMessage(CampaignSeverity.Error, $"{at}, loadout {key ?? "(no id)"}: {why} The loadout is left out."));
                c.Loadouts.Remove(l);
            }
            if (c.Loadouts.Count == 0 && c.Valid) Err(at + ": no loadout is left.");
            if (c.Stages.Count == 0) Err(at + ": stages is empty.");
            else if (c.Stages.Count > MaxStages) Err(at + $": stages must be a list of 1 to {MaxStages}.");
            for (int i = 0; i < c.Stages.Count && c.Valid; i++)
            {
                var s = c.Stages[i];
                string sat = $"{at}, stage {i + 1}";
                if (s == null || s.Levels.Count < 1 || s.Levels.Count > MaxLevelChoices || s.Levels.Any(x => string.IsNullOrEmpty(x)))
                    Err(sat + $": level must be a level's asset name or a list of 1 to {MaxLevelChoices}.");
                else if (s.Levels.Distinct().Count() != s.Levels.Count) Err(sat + ": a level is in the level list twice.");
                else if (s.Label != null && (s.Label.Trim().Length == 0 || s.Label.Length > MaxLabel)) Err(sat + $": label must be 1 to {MaxLabel} characters.");
                else if (s.Seed.HasValue && (s.Seed < 0 || s.Seed > MaxSeed)) Err(sat + ": " + SeedRule);
                else if (Array.IndexOf(ExtractRules, s.Extract) < 0) Err(sat + ": extract must be container, everything, or none.");
                else if (s.Next.HasValue && (s.Next < 0 || s.Next > c.Stages.Count)) Err(sat + ": " + NextRule);
                else if (s.DoorTo.HasValue && (s.DoorTo < 1 || s.DoorTo > c.Stages.Count)) Err(sat + ": " + DoorToRule);
                else if (s.DoorTo.HasValue && Array.IndexOf(Cards, s.DoorCard) < 0) Err(sat + ": " + CardRule);
                else CampaignStageFile.ReadPending(s, sat, outp);
            }
        }

        static string LoadoutProblem(LoadoutSpec l)
        {
            if (l == null) return "it is missing.";
            if (l.Game != null)
                return IdChars.IsMatch(l.Game) ? PriceProblem(l.Price) : "game must be a game loadout's asset name.";
            if (l.Id == null || !IdChars.IsMatch(l.Id)) return "id must be letters, digits, and underscores.";
            if (string.IsNullOrWhiteSpace(l.Name)) return "name is missing.";
            if (l.Randomized && l.Items.Count > 0) return "a loadout has items or randomized true, not both.";
            if (l.Items.Count > MaxItems) return $"items must be a list of at most {MaxItems}.";
            for (int i = 0; i < l.Items.Count; i++)
            {
                var it = l.Items[i];
                if (it == null || string.IsNullOrWhiteSpace(it.Item)) return $"items[{i}].item is missing.";
                string bad = ItemNameProblem(it.Item);
                if (bad != null) return $"items[{i}].item {bad}";
                if (it.Count < 1 || it.Count > MaxCount) return $"items[{i}].count must be a whole number from 1 to {MaxCount}.";
            }
            return PriceProblem(l.Price);
        }

        static string PriceProblem(int? money) => money < 0 ? PriceRule : null;

        // ------------------------------------------------------------------------------------------------ the route
        /// <summary>the stage number a stage leads to by its next exit: 0 for none (the end of the run)</summary>
        internal static int NextOf(CampaignSpec c, int number)
        {
            var s = c.Stages[number - 1];
            if (s.Next.HasValue) return s.Next.Value;
            return number < c.Stages.Count ? number + 1 : 0;
        }

        /// <summary>
        /// the route rules, for a campaign whose shape is right: the levels, the Bridge last, later stages only, a way home
        /// from every stage, the key card door only where the level has one, stages never reached, and the same floor
        /// twice. <paramref name="levelKnown"/> says whether a level is in this game (null: the table of build v200596).
        /// A key card door on a level without one is taken off the stage (the warning says so). Returns false on an error
        /// </summary>
        internal static bool Check(CampaignSpec c, Func<string, bool> levelKnown, List<CampaignMessage> outp)
        {
            if (!c.Valid) return false;
            string at = "campaign " + c.Id;
            int count = c.Stages.Count;
            bool ok = true;
            void Add(CampaignSeverity sev, string t) { outp.Add(new CampaignMessage(sev, t)); if (sev == CampaignSeverity.Error) ok = false; }
            for (int n = 1; n <= count; n++)
            {
                var s = c.Stages[n - 1];
                string sat = $"{at}, stage {n}";
                foreach (var l in s.Levels)
                {
                    bool known = levelKnown != null ? levelKnown(l) : (Array.IndexOf(CampaignLevels, l) >= 0 || Array.IndexOf(TestLevels, l) >= 0);
                    if (!known) Add(CampaignSeverity.Error, $"{sat}: {l} is not a Facility level of this game.");
                    else if (Array.IndexOf(TestLevels, l) >= 0) Add(CampaignSeverity.Warning, $"{sat}: {l} is a test level. Use one of the seven campaign levels.");
                }
                if (s.Levels.Contains(Bridge) && n != count) Add(CampaignSeverity.Error, $"{sat}: the Bridge ends the run, so it must be the last stage.");
                if (s.Next.HasValue && s.Next.Value != 0 && s.Next.Value <= n) Add(CampaignSeverity.Error, $"{sat}: {NextRule}");
                if (s.DoorTo.HasValue && s.DoorTo.Value <= n) Add(CampaignSeverity.Error, $"{sat}: {DoorToRule}");
                int next = NextOf(c, n);
                if (s.Extract == ExtractNone && next == 0)
                    Add(CampaignSeverity.Error, s.Next == 0 ? $"{sat}: extract none with next end leaves no way home." : $"{sat}: extract none on the last stage leaves no way home.");
                if (s.DoorTo.HasValue && s.DoorTo.Value > n)
                {
                    var without = s.Levels.Where(l => Array.IndexOf(DoorLevels, l) < 0).ToList();
                    if (without.Count == s.Levels.Count)
                    {
                        Add(CampaignSeverity.Warning, $"{sat}: {Capital(Join(without.Select(Short).ToList()))} {(without.Count == 1 ? "has" : "have")} no key card door, so keycardDoor is left out.");
                        s.DoorTo = null;
                        s.DoorCard = null;
                    }
                    else if (without.Count > 0)
                        Add(CampaignSeverity.Warning, $"{sat}: {Capital(Join(without.Select(Short).ToList()))} {(without.Count == 1 ? "has" : "have")} no key card door, so the door is there only when another level is picked.");
                    if (s.DoorTo.HasValue && s.DoorTo.Value == next) Add(CampaignSeverity.Warning, $"{sat}: keycardDoor.to and next lead to the same stage.");
                }
                CampaignStageFile.Check(s, sat, Add);
            }
            if (!ok) return false;
            // stages never reached from the first, by next exits and key card doors
            var seen = new HashSet<int> { 1 };
            var todo = new Stack<int>();
            todo.Push(1);
            while (todo.Count > 0)
            {
                int n = todo.Pop();
                var s = c.Stages[n - 1];
                foreach (int to in new[] { NextOf(c, n), s.DoorTo ?? 0 })
                    if (to > 0 && seen.Add(to)) todo.Push(to);
            }
            for (int n = 1; n <= count; n++)
                if (!seen.Contains(n)) Add(CampaignSeverity.Warning, $"{at}: stage {n} can never be reached.");
            // the same floor twice: one level, the same fixed seed
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++)
                {
                    var x = c.Stages[a];
                    var y = c.Stages[b];
                    if (x.Seed.HasValue && y.Seed == x.Seed && x.Levels.Count == 1 && y.Levels.Count == 1 && x.Levels[0] == y.Levels[0])
                        Add(CampaignSeverity.Info, $"{at}: stages {a + 1} and {b + 1} are the same floor ({Short(x.Levels[0])}, seed {x.Seed.Value}).");
                }
            return ok;
        }

        /// <summary>a game build line for a campaign whose fixed floors were set on another build, or null</summary>
        internal static string BuildProblem(CampaignSpec c, string running)
        {
            if (c.GameBuild == null || running == null || c.GameBuild == running || !c.Stages.Any(s => s.Seed.HasValue)) return null;
            return $"campaign {c.Id}: its fixed floors were set on game build {c.GameBuild}. This is build {running}, so they may look different.";
        }

        /// <summary>the file read and every campaign's route checked with the table of levels, as the offline checker does</summary>
        internal static CampaignDoc ReadAndCheck(string json, Func<string, bool> fileExists)
        {
            var doc = CampaignFile.Read(json, fileExists);
            if (doc.Error != null) return doc;
            foreach (var c in doc.Campaigns)
                if (c.Valid && !Check(c, null, doc.Messages)) c.Valid = false;
            return doc;
        }
    }
}
