// Reads a stage's loot and enemies blocks of campaigns.json (docs\CAMPAIGNS.md, "Loot" and "Enemies"), and checks
// them against the stage's levels. Unity-free and game-free: the offline test (tests\campaigns\) compiles it on .NET,
// and python\tubekit_py\campaignpkg.py follows it rule by rule with the same messages, on the same vectors. A campaign
// made in code (CampaignStage.Loot and Enemies) is written as the same JSON and read here, so it gets the same messages.
//
// A mistake in a block's own field (base, budget, weather, presets, rooms, halls, and the rest) leaves the whole block
// out, and the stage keeps the game's loot or enemies. A mistake in one entry of remove, weights, add, or replace leaves
// that entry out, and the stage keeps the rest. Warnings keep what they name. The names of the game's assets (loot
// assets, item sources, encounters, Sosig profiles, profile pools) are checked against the game in the game
// (CampaignStageGame), since only the game knows them.
//
// The place words stand for the game's loot classes (LootClass of build v200596): an added entry gets the word's flags,
// and a rule of remove or weights matches a game entry whose class has the word's key flag.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    /// <summary>an asset or item by name, with a weight</summary>
    internal sealed class WeightedName
    {
        internal string Id;
        internal double Weight = 1;
    }

    /// <summary>a rule of remove (no weight) or weights: the game's entries it matches</summary>
    internal sealed class LootRuleSpec
    {
        /// <summary>its index in the file's list, for messages</summary>
        internal int Index;
        internal List<string> Place = new List<string>();
        internal string Loot, Items;
        internal double Weight;
    }

    /// <summary>an entry added to the stage's loot table</summary>
    internal sealed class LootAddSpec
    {
        internal int Index;
        internal List<string> Place = new List<string>();
        internal double Weight = 1, BudgetTimes = 1;
        /// <summary>one item (game or mod), a game loot asset, and a game item source, by name; or null</summary>
        internal string Item, Loot, Source;
        /// <summary>a weighted list of items (game or mod): one is picked, alone or by the loot asset's pattern; or null</summary>
        internal List<WeightedName> Items;
    }

    internal sealed class LootSpec
    {
        internal string Base = CampaignStageFile.BaseGame;
        internal int? Total, PerRoll;
        internal double? TotalTimes, PerRollTimes;
        internal bool Weather = true;
        internal readonly List<string> Presets = new List<string>();
        internal readonly List<LootRuleSpec> Remove = new List<LootRuleSpec>(), Weights = new List<LootRuleSpec>();
        internal readonly List<LootAddSpec> Add = new List<LootAddSpec>();
    }

    internal sealed class SwapSpec
    {
        internal int Index;
        internal string From;
        internal List<WeightedName> To = new List<WeightedName>();
    }

    internal sealed class EnemySpec
    {
        internal double? RoomChance, HallDensity, CountTimes;
        internal int? HallMin, HallMax, AlertFirst;
        /// <summary>null: the level's own encounters</summary>
        internal List<WeightedName> Rooms, Halls;
        internal readonly List<SwapSpec> Replace = new List<SwapSpec>();
        internal bool? Civilians, Boss, Repopulate;
        internal string AlertPool;
    }

    internal static class CampaignStageFile
    {
        internal const string BaseGame = "game", BaseNone = "none";
        internal const int MaxBudget = 1000000, MaxEntries = 256, MaxItems = 64, MaxEncounters = 32, MaxSwaps = 32, MaxSwapTo = 16;
        internal const int MaxHall = 20, MaxFirst = 10;
        internal const double MaxWeight = 1000, MaxTimes = 100, MaxDensity = 10, MaxCountTimes = 10;
        internal static readonly string[] LootKeys = { "base", "budget", "weather", "presets", "remove", "weights", "add" };
        internal static readonly string[] BudgetKeys = { "total", "perRoll", "totalTimes", "perRollTimes" };
        internal static readonly string[] RuleKeys = { "place", "loot", "items" };
        internal static readonly string[] WeightKeys = { "place", "loot", "items", "weight" };
        internal static readonly string[] AddKeys = { "place", "weight", "budgetTimes", "item", "items", "loot" };
        internal static readonly string[] PickKeys = { "id", "weight" };
        internal static readonly string[] EnemyKeys = { "rooms", "halls", "countTimes", "replace", "civilians", "boss", "alert", "repopulate" };
        internal static readonly string[] RoomKeys = { "chance", "encounters" };
        internal static readonly string[] HallKeys = { "density", "min", "max", "encounters" };
        internal static readonly string[] AlertKeys = { "pool", "first" };
        internal static readonly string[] SwapKeys = { "from", "to" };
        internal static readonly string[] Presets = { "moreAmmo", "fewerGuns", "noExplosives", "noPowerups", "meleeOnly", "rich", "lean" };
        /// <summary>the presets that change the budget only</summary>
        internal static readonly string[] BudgetPresets = { "rich", "lean" };
        internal const string PresetRule = "presets must be a list of words from moreAmmo, fewerGuns, noExplosives, noPowerups, meleeOnly, rich, and lean.";
        internal const string PlaceRule = "place must be any, vendo, firearm, melee, ammunition, attachment, explosive, powerup, tool, resource, security, wearable, belt, chestRig, backpack, helmet, or cosmetic, or a list of them.";
        internal const string WeightRule = "weight must be a number above 0, up to 1000.";
        internal const string LootLeftOut = " The loot block is left out, so the stage keeps the game's loot.";
        internal const string EnemiesLeftOut = " The enemies block is left out, so the stage keeps the game's enemies.";
        internal const string EntryLeftOut = " The entry is left out.";

        // ------------------------------------------------------------------------------------------------ places
        // the game's LootClass flags (build v200596)
        internal const int Weapon = 0x1, Attachment = 0x2, Powerups = 0x4, Tool = 0x8, Security = 0x20, Firearm = 0x80,
            Melee = 0x100, Explosive = 0x200, Resource = 0x400, Ammunition = 0x800, Wearable = 0x1000, ChestRig = 0x2000,
            Backpack = 0x4000, BeltPouch = 0x8000, Helmet = 0x10000, Cosmetic = 0x40000, VendO = 0x40000000;

        internal static readonly string[] Places =
        {
            "any", "vendo", "firearm", "melee", "ammunition", "attachment", "explosive", "powerup", "tool", "resource",
            "security", "wearable", "belt", "chestRig", "backpack", "helmet", "cosmetic",
        };

        /// <summary>the flags an added entry of the place gets (any: none, the game's Any)</summary>
        internal static int AddFlags(string place)
        {
            switch (place)
            {
                case "vendo": return VendO;
                case "firearm": return Weapon | Firearm;
                case "melee": return Melee;
                case "ammunition": return Ammunition;
                case "attachment": return Attachment;
                case "explosive": return Explosive;
                case "powerup": return Powerups;
                case "tool": return Tool;
                case "resource": return Resource;
                case "security": return Security;
                case "wearable": return Wearable;
                case "belt": return Wearable | BeltPouch;
                case "chestRig": return Wearable | ChestRig;
                case "backpack": return Wearable | Backpack;
                case "helmet": return Wearable | Helmet;
                case "cosmetic": return Cosmetic;
                default: return 0;
            }
        }

        /// <summary>the flag that tells a game entry of the place (any: 0, every entry)</summary>
        internal static int KeyFlag(string place)
        {
            switch (place)
            {
                case "firearm": return Firearm;
                case "belt": return BeltPouch;
                case "chestRig": return ChestRig;
                case "backpack": return Backpack;
                case "helmet": return Helmet;
                default: return AddFlags(place);
            }
        }

        /// <summary>the flags of an added entry of these places together</summary>
        internal static int AddFlags(IEnumerable<string> places)
        {
            int f = 0;
            foreach (var p in places) f |= AddFlags(p);
            return f;
        }

        /// <summary>a game entry of this class is matched by a rule of these places (none: every entry)</summary>
        internal static bool Matches(IList<string> places, int entryClass)
        {
            if (places.Count == 0 || places.Contains("any")) return true;
            foreach (var p in places)
                if ((entryClass & KeyFlag(p)) != 0) return true;
            return false;
        }

        /// <summary>a roll of a VendO, or of a room, can pick an added entry of these places</summary>
        internal static bool ForVendo(IList<string> places) => places.Contains("vendo") || places.Contains("any");

        internal static bool ForRooms(IList<string> places) => places.Any(p => p != "vendo");

        // ------------------------------------------------------------------------------------------------ names
        static readonly Regex PathChars = new Regex("^[A-Za-z0-9_./-]+$");
        static readonly Regex ContentId = new Regex("^extref://[a-z0-9._-]+/[A-Za-z0-9_./-]+$");

        /// <summary>null when the text names a game asset as TubeKit reads it, else the rest of "&lt;field&gt; ..."</summary>
        internal static string GameNameProblem(string name)
        {
            if (name.StartsWith(CampaignRules.OwnPrefix, StringComparison.Ordinal)) return "names a mod item, which only item and items take.";
            if (name.StartsWith("extref://", StringComparison.Ordinal)) return ContentId.IsMatch(name) ? null : "is not a content ID.";
            return PathChars.IsMatch(name) && !name.StartsWith("/") && !name.EndsWith("/") ? null : "must be a game asset's name, content path, or content ID.";
        }

        // ------------------------------------------------------------------------------------------------ reading
        /// <summary>a mistake in the block's own fields: the block is left out</summary>
        sealed class Block : Exception
        {
            internal Block(string text) : base(text) { }
        }

        /// <summary>a mistake in one entry: the entry is left out</summary>
        sealed class Skip : Exception
        {
            internal Skip(string text) : base(text) { }
        }

        static CampaignMessage Err(string t) => new CampaignMessage(CampaignSeverity.Error, t);
        static CampaignMessage Warn(string t) => new CampaignMessage(CampaignSeverity.Warning, t);

        static void Unknown(List<CampaignMessage> msgs, JValue o, string[] known, string where)
        {
            foreach (var kv in o.Fields)
                if (Array.IndexOf(known, kv.Key) < 0)
                    msgs.Add(Warn($"{where}: {kv.Key} is not a field TubeKit reads, so it is left out."));
        }

        static bool Whole(JValue v) => v != null && v.Kind == JKind.Number && v.IsInteger;

        static bool Number(JValue v) => v != null && v.Kind == JKind.Number;

        static int? WholeIn(JValue o, string key, int min, int max, string rule)
        {
            var v = o.Get(key);
            if (v == null) return null;
            if (!Whole(v) || v.Number < min || v.Number > max) throw new Block(rule);
            return (int)v.Number;
        }

        static double? Times(JValue o, string key, string rule)
        {
            var v = o.Get(key);
            if (v == null) return null;
            if (!Number(v) || v.Number <= 0 || v.Number > MaxTimes) throw new Block(rule);
            return v.Number;
        }

        static List<string> Place(JValue v, string where)
        {
            var list = new List<string>();
            if (v.Kind == JKind.String && Array.IndexOf(Places, v.String) >= 0) list.Add(v.String);
            else if (v.Kind == JKind.Array && v.Items.Count >= 1 && v.Items.Count <= Places.Length
                     && v.Items.All(x => x.Kind == JKind.String && Array.IndexOf(Places, x.String) >= 0))
            {
                foreach (var x in v.Items) if (!list.Contains(x.String)) list.Add(x.String);
            }
            else throw new Skip(where + "." + PlaceRule);
            return list;
        }

        static string Name(JValue v, string where, bool own)
        {
            if (v.Kind != JKind.String) throw new Skip(where + " must be text.");
            if (v.String.Trim().Length == 0) throw new Skip(where + " is missing.");
            string bad = own ? CampaignRules.ItemNameProblem(v.String) : GameNameProblem(v.String);
            if (bad != null) throw new Skip(where + " " + bad);
            return v.String;
        }

        static double Weight(JValue v, string where)
        {
            if (!Number(v) || v.Number <= 0 || v.Number > MaxWeight) throw new Skip(where + "." + WeightRule);
            return v.Number;
        }

        /// <summary>a list of names with weights: items (own: allowed), encounters, or Sosig profiles. Throws Skip</summary>
        static List<WeightedName> Picks(JValue v, string path, int max, bool own, List<CampaignMessage> msgs)
        {
            if (v.Kind != JKind.Array || v.Items.Count < 1 || v.Items.Count > max) throw new Skip($"{path} must be a list of 1 to {max}.");
            var list = new List<WeightedName>();
            for (int j = 0; j < v.Items.Count; j++)
            {
                var x = v.Items[j];
                string where = $"{path}[{j}]";
                if (x.Kind != JKind.Object) throw new Skip(where + " must be an object.");
                var id = x.Get("id");
                if (id == null) throw new Skip(where + ".id is missing.");
                var p = new WeightedName { Id = Name(id, where + ".id", own) };
                var w = x.Get("weight");
                if (w != null) p.Weight = Weight(w, where);
                if (list.Any(y => y.Id == p.Id)) throw new Skip($"{path} lists {p.Id} twice.");
                Unknown(msgs, x, PickKeys, where);
                list.Add(p);
            }
            return list;
        }

        /// <summary>a stage's loot block, or null when a mistake leaves it out. Never throws</summary>
        internal static LootSpec ReadLoot(JValue v, string at, List<CampaignMessage> msgs)
        {
            string lat = at + ", loot";
            var l = new LootSpec();
            try
            {
                var b = v.Get("base");
                if (b != null)
                {
                    if (b.Kind != JKind.String || (b.String != BaseGame && b.String != BaseNone)) throw new Block(lat + ": base must be game or none.");
                    l.Base = b.String;
                }
                var bu = v.Get("budget");
                if (bu != null)
                {
                    if (bu.Kind != JKind.Object) throw new Block(lat + ": budget must be an object of total or totalTimes, and perRoll or perRollTimes.");
                    l.Total = WholeIn(bu, "total", 0, MaxBudget, lat + $": budget.total must be a whole number from 0 to {MaxBudget}.");
                    l.PerRoll = WholeIn(bu, "perRoll", 1, MaxBudget, lat + $": budget.perRoll must be a whole number from 1 to {MaxBudget}.");
                    l.TotalTimes = Times(bu, "totalTimes", lat + ": budget.totalTimes must be a number above 0, up to 100.");
                    l.PerRollTimes = Times(bu, "perRollTimes", lat + ": budget.perRollTimes must be a number above 0, up to 100.");
                    if (l.Total.HasValue && l.TotalTimes.HasValue) throw new Block(lat + ": budget has total and totalTimes. Write one of them.");
                    if (l.PerRoll.HasValue && l.PerRollTimes.HasValue) throw new Block(lat + ": budget has perRoll and perRollTimes. Write one of them.");
                    Unknown(msgs, bu, BudgetKeys, lat + ", budget");
                }
                var w = v.Get("weather");
                if (w != null)
                {
                    if (w.Kind != JKind.Bool) throw new Block(lat + ": weather must be true or false.");
                    l.Weather = w.Bool;
                }
                var ps = v.Get("presets");
                if (ps != null)
                {
                    if (ps.Kind != JKind.Array || ps.Items.Any(x => x.Kind != JKind.String || Array.IndexOf(Presets, x.String) < 0))
                        throw new Block(lat + ": " + PresetRule);
                    foreach (var x in ps.Items)
                    {
                        if (l.Presets.Contains(x.String)) msgs.Add(Warn(lat + $": preset {x.String} is in the list twice, so it counts once."));
                        else l.Presets.Add(x.String);
                    }
                }
                var lists = new Dictionary<string, JValue>();
                foreach (var key in new[] { "remove", "weights", "add" })
                {
                    var x = v.Get(key);
                    if (x == null) continue;
                    if (x.Kind != JKind.Array || x.Items.Count > MaxEntries) throw new Block(lat + $": {key} must be a list of at most {MaxEntries}.");
                    lists[key] = x;
                }
                if (lists.TryGetValue("remove", out var rl))
                    for (int i = 0; i < rl.Items.Count; i++) { var r = Rule(rl.Items[i], i, "remove", lat, msgs, false); if (r != null) l.Remove.Add(r); }
                if (lists.TryGetValue("weights", out var wl))
                    for (int i = 0; i < wl.Items.Count; i++) { var r = Rule(wl.Items[i], i, "weights", lat, msgs, true); if (r != null) l.Weights.Add(r); }
                if (lists.TryGetValue("add", out var al))
                    for (int i = 0; i < al.Items.Count; i++) { var a = Add(al.Items[i], i, lat, msgs); if (a != null) l.Add.Add(a); }
            }
            catch (Block bad)
            {
                msgs.Add(Err(bad.Message + LootLeftOut));
                return null;
            }
            if (l.Base == BaseNone)
            {
                if (l.Remove.Count + l.Weights.Count > 0)
                {
                    msgs.Add(Warn(lat + ": remove and weights change the game's loot table, and base none has none, so they are left out."));
                    l.Remove.Clear();
                    l.Weights.Clear();
                }
                foreach (var p in l.Presets)
                    if (Array.IndexOf(BudgetPresets, p) < 0)
                        msgs.Add(Warn(lat + $": preset {p} changes the game's loot table, and base none has none, so it does nothing."));
                if (!l.Add.Any(a => ForVendo(a.Place))) msgs.Add(Warn(lat + ": base none and no vendo entry, so the stage's VendOs stand empty."));
                if (!l.Add.Any(a => ForRooms(a.Place))) msgs.Add(Warn(lat + ": base none and no entry for the rooms, so they hold no loot but junk."));
            }
            Unknown(msgs, v, LootKeys, lat);
            return l;
        }

        static LootRuleSpec Rule(JValue v, int i, string list, string lat, List<CampaignMessage> msgs, bool weighted)
        {
            string where = $"{lat}: {list}[{i}]";
            try
            {
                if (v.Kind != JKind.Object) throw new Skip(where + " must be an object.");
                var r = new LootRuleSpec { Index = i };
                var pl = v.Get("place");
                if (pl != null) r.Place = Place(pl, where);
                var lo = v.Get("loot");
                if (lo == null) throw new Skip(where + ".loot is missing.");
                r.Loot = Name(lo, where + ".loot", false);
                var it = v.Get("items");
                if (it != null) r.Items = Name(it, where + ".items", false);
                if (weighted)
                {
                    var w = v.Get("weight");
                    if (w == null) throw new Skip(where + ".weight is missing.");
                    r.Weight = Weight(w, where);
                }
                Unknown(msgs, v, weighted ? WeightKeys : RuleKeys, where);
                return r;
            }
            catch (Skip s)
            {
                msgs.Add(Err(s.Message + EntryLeftOut));
                return null;
            }
        }

        static LootAddSpec Add(JValue v, int i, string lat, List<CampaignMessage> msgs)
        {
            string where = $"{lat}: add[{i}]";
            try
            {
                if (v.Kind != JKind.Object) throw new Skip(where + " must be an object.");
                var a = new LootAddSpec { Index = i };
                var pl = v.Get("place");
                if (pl == null) throw new Skip(where + ".place is missing.");
                a.Place = Place(pl, where);
                var w = v.Get("weight");
                if (w != null) a.Weight = Weight(w, where);
                var bt = v.Get("budgetTimes");
                if (bt != null)
                {
                    if (!Number(bt) || bt.Number <= 0 || bt.Number > MaxTimes) throw new Skip(where + ".budgetTimes must be a number above 0, up to 100.");
                    a.BudgetTimes = bt.Number;
                }
                var item = v.Get("item");
                var items = v.Get("items");
                var loot = v.Get("loot");
                if (item != null && loot != null) throw new Skip(where + " has item and loot. Write one of them.");
                if (item != null && items != null) throw new Skip(where + " has item and items. Write one of them.");
                if (item == null && items == null && loot == null) throw new Skip(where + " needs item, items, or loot.");
                if (item != null) a.Item = Name(item, where + ".item", true);
                if (loot != null) a.Loot = Name(loot, where + ".loot", false);
                if (items != null)
                {
                    if (items.Kind == JKind.String && loot != null) a.Source = Name(items, where + ".items", false);
                    else if (items.Kind == JKind.Array) a.Items = Picks(items, where + ".items", MaxItems, true, msgs);
                    else throw new Skip(where + ".items must be a list of items, or beside loot, the name of a game item source.");
                }
                Unknown(msgs, v, AddKeys, where);
                return a;
            }
            catch (Skip s)
            {
                msgs.Add(Err(s.Message + EntryLeftOut));
                return null;
            }
        }

        /// <summary>a stage's enemies block, or null when a mistake leaves it out. Never throws</summary>
        internal static EnemySpec ReadEnemies(JValue v, string at, List<CampaignMessage> msgs)
        {
            string eat = at + ", enemies";
            var e = new EnemySpec();
            try
            {
                JValue rooms = null, halls = null, swaps = null;
                var r = v.Get("rooms");
                if (r != null)
                {
                    if (r.Kind != JKind.Object) throw new Block(eat + ": rooms must be an object of chance and encounters.");
                    var c = r.Get("chance");
                    if (c != null)
                    {
                        if (!Number(c) || c.Number < 0 || c.Number > 1) throw new Block(eat + ": rooms.chance must be a number from 0 to 1.");
                        e.RoomChance = c.Number;
                    }
                    rooms = r.Get("encounters");
                    if (rooms != null && (rooms.Kind != JKind.Array || rooms.Items.Count < 1 || rooms.Items.Count > MaxEncounters))
                        throw new Block(eat + $": rooms.encounters must be a list of 1 to {MaxEncounters}.");
                    Unknown(msgs, r, RoomKeys, eat + ", rooms");
                }
                var h = v.Get("halls");
                if (h != null)
                {
                    if (h.Kind != JKind.Object) throw new Block(eat + ": halls must be an object of density, min, max, and encounters.");
                    var d = h.Get("density");
                    if (d != null)
                    {
                        if (!Number(d) || d.Number < 0 || d.Number > MaxDensity) throw new Block(eat + ": halls.density must be a number from 0 to 10.");
                        e.HallDensity = d.Number;
                    }
                    e.HallMin = WholeIn(h, "min", 0, MaxHall, eat + $": halls.min must be a whole number from 0 to {MaxHall}.");
                    e.HallMax = WholeIn(h, "max", 0, MaxHall, eat + $": halls.max must be a whole number from 0 to {MaxHall}.");
                    if (e.HallMin.HasValue && e.HallMax.HasValue && e.HallMax < e.HallMin) throw new Block(eat + ": halls.max must be at least halls.min.");
                    halls = h.Get("encounters");
                    if (halls != null && (halls.Kind != JKind.Array || halls.Items.Count < 1 || halls.Items.Count > MaxEncounters))
                        throw new Block(eat + $": halls.encounters must be a list of 1 to {MaxEncounters}.");
                    Unknown(msgs, h, HallKeys, eat + ", halls");
                }
                var ct = v.Get("countTimes");
                if (ct != null)
                {
                    if (!Number(ct) || ct.Number < 0 || ct.Number > MaxCountTimes) throw new Block(eat + ": countTimes must be a number from 0 to 10.");
                    e.CountTimes = ct.Number;
                }
                foreach (var key in new[] { "civilians", "boss", "repopulate" })
                {
                    var x = v.Get(key);
                    if (x == null) continue;
                    if (x.Kind != JKind.Bool) throw new Block(eat + $": {key} must be true or false.");
                    if (key == "civilians") e.Civilians = x.Bool;
                    else if (key == "boss") e.Boss = x.Bool;
                    else e.Repopulate = x.Bool;
                }
                var al = v.Get("alert");
                if (al != null)
                {
                    if (al.Kind != JKind.Object) throw new Block(eat + ": alert must be an object of pool and first.");
                    var pool = al.Get("pool");
                    if (pool != null)
                    {
                        try { e.AlertPool = Name(pool, eat + ": alert.pool", false); }
                        catch (Skip s) { throw new Block(s.Message); }
                    }
                    e.AlertFirst = WholeIn(al, "first", 0, MaxFirst, eat + $": alert.first must be a whole number from 0 to {MaxFirst}.");
                    Unknown(msgs, al, AlertKeys, eat + ", alert");
                }
                swaps = v.Get("replace");
                if (swaps != null && (swaps.Kind != JKind.Array || swaps.Items.Count > MaxSwaps))
                    throw new Block(eat + $": replace must be a list of at most {MaxSwaps}.");
                try
                {
                    if (rooms != null) e.Rooms = Picks(rooms, eat + ": rooms.encounters", MaxEncounters, false, msgs);
                    if (halls != null) e.Halls = Picks(halls, eat + ": halls.encounters", MaxEncounters, false, msgs);
                }
                catch (Skip s) { throw new Block(s.Message); }
                if (swaps != null)
                    for (int i = 0; i < swaps.Items.Count; i++)
                    {
                        var s = Swap(swaps.Items[i], i, eat, e.Replace, msgs);
                        if (s != null) e.Replace.Add(s);
                    }
            }
            catch (Block bad)
            {
                msgs.Add(Err(bad.Message + EnemiesLeftOut));
                return null;
            }
            Unknown(msgs, v, EnemyKeys, eat);
            return e;
        }

        static SwapSpec Swap(JValue v, int i, string eat, List<SwapSpec> before, List<CampaignMessage> msgs)
        {
            string where = $"{eat}: replace[{i}]";
            try
            {
                if (v.Kind != JKind.Object) throw new Skip(where + " must be an object.");
                var s = new SwapSpec { Index = i };
                var from = v.Get("from");
                if (from == null) throw new Skip(where + ".from is missing.");
                s.From = Name(from, where + ".from", false);
                if (before.Any(x => x.From == s.From)) throw new Skip($"{eat}: replace lists {s.From} twice.");
                var to = v.Get("to");
                if (to == null) throw new Skip(where + ".to is missing.");
                s.To = Picks(to, where + ".to", MaxSwapTo, false, msgs);
                Unknown(msgs, v, SwapKeys, where);
                return s;
            }
            catch (Skip s)
            {
                msgs.Add(Err(s.Message + EntryLeftOut));
                return null;
            }
        }

        // ------------------------------------------------------------------------------------------------ the levels
        /// <summary>the checks of a stage's blocks against its levels, for a campaign whose shape is right</summary>
        internal static void Check(StageSpec s, string sat, Action<CampaignSeverity, string> add)
        {
            bool bridgeOnly = s.Levels.Count > 0 && s.Levels.All(l => l == CampaignRules.Bridge);
            if (s.Loot != null && bridgeOnly)
                add(CampaignSeverity.Info, sat + ", loot: the Bridge has no VendO and no room loot, so loot does nothing there.");
            if (s.Enemies == null) return;
            if (bridgeOnly)
                add(CampaignSeverity.Info, sat + ", enemies: the Bridge has no room or hall enemies, so enemies does nothing there.");
            if (s.Enemies.Boss == false && s.Levels.Contains(CampaignRules.Warehouses))
                add(CampaignSeverity.Warning, sat + ", enemies: boss false takes out the Warehouses boss and the WRH key card it carries. Give the card another way, or the Warehouses end room stays locked.");
            else if (s.Enemies.Boss.HasValue && !s.Levels.Contains(CampaignRules.Warehouses))
                add(CampaignSeverity.Info, sat + ", enemies: only Warehouses has a boss, so boss does nothing here.");
        }

        /// <summary>a campaign made in code: its stage blocks, written as JSON by CampaignConvert, read as the file's are</summary>
        internal static void ReadPending(StageSpec s, string sat, List<CampaignMessage> msgs)
        {
            if (s.LootJson != null)
            {
                s.Loot = ReadLoot(PackageJson.Parse(s.LootJson), sat, msgs);
                s.LootJson = null;
            }
            if (s.EnemiesJson != null)
            {
                s.Enemies = ReadEnemies(PackageJson.Parse(s.EnemiesJson), sat, msgs);
                s.EnemiesJson = null;
            }
        }
    }
}
