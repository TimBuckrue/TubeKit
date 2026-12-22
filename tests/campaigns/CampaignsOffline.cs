// The offline checks of custom campaigns, compiled with src\Campaigns\Backend\CampaignFile.cs, CampaignRules.cs,
// CampaignSeeds.cs, CampaignStageFile.cs, CampaignStageJson.cs, src\Campaigns\CampaignStageTypes.cs, and the item
// package's JSON reader (none needs Unity or the game) and run on RETUBED's .NET by test_campaigns.py.
// Usage: CampaignsOffline read <vectors folder>    each *.campaigns.json read and checked, one JSON line each
//        CampaignsOffline seeds <cases.json>       each stage seed asked for, one JSON line each
//        CampaignsOffline checks                   the checks of its own, one line each, exit code 0 only when all passed
// A picture whose name has "missing" in it does not exist, as test_campaigns.py's checker is told too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TubeKit.Backend;

static class CampaignsOffline
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
    }

    static bool Exists(string rel) => !rel.Contains("missing");

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 2 && args[0] == "read") return Read(args[1]);
        if (args.Length == 2 && args[0] == "seeds") return Seeds(args[1]);
        try
        {
            CodeMatchesFile();
            Shape();
            Prices();
            Baking();
            Route();
            Places();
            CodeBlocks();
        }
        catch (Exception e) { Check("the checks ran to the end", false, e.ToString()); }
        Console.WriteLine($"campaigns offline: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------------------------------------ the vectors
    static int Read(string folder)
    {
        foreach (var path in Directory.GetFiles(folder, "*.campaigns.json").OrderBy(p => p, StringComparer.Ordinal))
        {
            var doc = CampaignRules.ReadAndCheck(File.ReadAllText(path), Exists);
            var line = new Dictionary<string, object>
            {
                ["name"] = Path.GetFileName(path).Replace(".campaigns.json", ""),
                ["error"] = doc.Error,
                ["messages"] = doc.Messages.Select(m => new[] { m.Word, m.Text }).ToList(),
                ["valid"] = doc.Campaigns.Where(c => c.Valid).Select(c => c.Id).ToList(),
                ["invalid"] = doc.Campaigns.Where(c => !c.Valid).Select(c => c.Id).ToList(),
                ["stages"] = doc.Campaigns.Where(c => c.Valid).Select(c => c.Stages.Select(s => new Dictionary<string, object>
                {
                    ["levels"] = s.Levels, ["seed"] = s.Seed, ["extract"] = s.Extract, ["next"] = CampaignRules.NextOf(c, c.Stages.IndexOf(s) + 1),
                    ["doorTo"] = s.DoorTo, ["doorCard"] = s.DoorCard, ["loot"] = Describe(s.Loot), ["enemies"] = Describe(s.Enemies),
                }).ToList()).ToList(),
            };
            Console.WriteLine(JsonSerializer.Serialize(line));
        }
        return 0;
    }

    static int Seeds(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        foreach (var c in doc.RootElement.GetProperty("seeds").EnumerateArray())
        {
            int seed = c.GetProperty("campaign").GetInt32();
            int n = c.GetProperty("stage").GetInt32();
            Console.WriteLine(JsonSerializer.Serialize(new { campaign = seed, stage = n, seed = CampaignSeeds.StageSeed(seed, n) }));
        }
        return 0;
    }

    // ------------------------------------------------------------------------------------------------ the blocks, described
    // as tubekit_py.campaignpkg reads them, key for key (make_vectors.py writes its dicts as they are)
    static object Picks(List<WeightedName> l) => l?.Select(p => new Dictionary<string, object> { ["id"] = p.Id, ["weight"] = p.Weight }).ToList();

    static object Describe(LootSpec l)
    {
        if (l == null) return null;
        object Rule(LootRuleSpec r, bool weighted) => new Dictionary<string, object>
        {
            ["index"] = r.Index, ["place"] = r.Place, ["loot"] = r.Loot, ["items"] = r.Items, ["weight"] = weighted ? r.Weight : (double?)null,
        };
        return new Dictionary<string, object>
        {
            ["base"] = l.Base, ["total"] = l.Total, ["perRoll"] = l.PerRoll, ["totalTimes"] = l.TotalTimes, ["perRollTimes"] = l.PerRollTimes,
            ["weather"] = l.Weather, ["presets"] = l.Presets,
            ["remove"] = l.Remove.Select(r => Rule(r, false)).ToList(), ["weights"] = l.Weights.Select(r => Rule(r, true)).ToList(),
            ["add"] = l.Add.Select(a => new Dictionary<string, object>
            {
                ["index"] = a.Index, ["place"] = a.Place, ["weight"] = a.Weight, ["budgetTimes"] = a.BudgetTimes, ["item"] = a.Item,
                ["loot"] = a.Loot, ["source"] = a.Source, ["items"] = Picks(a.Items),
            }).ToList(),
        };
    }

    static object Describe(EnemySpec e)
    {
        if (e == null) return null;
        return new Dictionary<string, object>
        {
            ["roomChance"] = e.RoomChance, ["rooms"] = Picks(e.Rooms), ["hallDensity"] = e.HallDensity, ["hallMin"] = e.HallMin,
            ["hallMax"] = e.HallMax, ["halls"] = Picks(e.Halls), ["countTimes"] = e.CountTimes,
            ["replace"] = e.Replace.Select(x => new Dictionary<string, object> { ["index"] = x.Index, ["from"] = x.From, ["to"] = Picks(x.To) }).ToList(),
            ["civilians"] = e.Civilians, ["boss"] = e.Boss, ["repopulate"] = e.Repopulate, ["alertPool"] = e.AlertPool, ["alertFirst"] = e.AlertFirst,
        };
    }

    // ------------------------------------------------------------------------------------------------ its own checks
    const string Full = @"{""format"":""tubekit.campaigns"",""version"":1,""campaigns"":[{""id"":""G"",""name"":""Gauntlet"",
""loadouts"":[{""id"":""A"",""name"":""A"",""price"":5,""items"":[{""item"":""G17Gen3"",""count"":2},{""item"":""own:Mag""}]},{""game"":""FLoadout_0_Scavenger""}],
""stages"":[{""level"":""FLevel_Bunker1_UpperReach"",""seed"":7,""keycardDoor"":{""to"":3,""card"":""L1""}},
{""level"":[""FLevel_Bunker1_UpperReach"",""FLevel_Bunker1_InfectedReach""],""extract"":""none"",""next"":4},
{""level"":""FLevel_Bunker5_Stilts"",""extract"":""everything"",""keycardDoor"":{""to"":4,""card"":""L2""}},
{""level"":""FLevel_Bunker1_UpperReach"",""seed"":7}]}]}";

    /// <summary>the same campaign made in code gets the same route messages as from the file</summary>
    static void CodeMatchesFile()
    {
        var file = CampaignRules.ReadAndCheck(Full, Exists);
        var c = new CampaignSpec { Id = "G", Name = "Gauntlet" };
        var a = new LoadoutSpec { Id = "A", Name = "A", Price = 5 };
        a.Items.Add(new LoadoutItemSpec { Item = "G17Gen3", Count = 2 });
        a.Items.Add(new LoadoutItemSpec { Item = "own:Mag" });
        c.Loadouts.Add(a);
        c.Loadouts.Add(new LoadoutSpec { Game = "FLoadout_0_Scavenger" });
        var s1 = new StageSpec { Seed = 7, DoorTo = 3, DoorCard = "L1" };
        s1.Levels.Add(CampaignRules.UpperReach);
        var s2 = new StageSpec { Extract = CampaignRules.ExtractNone, Next = 4 };
        s2.Levels.AddRange(new[] { CampaignRules.UpperReach, CampaignRules.InfectedReach });
        var s3 = new StageSpec { Extract = CampaignRules.ExtractEverything, DoorTo = 4, DoorCard = "L2" };
        s3.Levels.Add(CampaignRules.Stilts);
        var s4 = new StageSpec { Seed = 7 };
        s4.Levels.Add(CampaignRules.UpperReach);
        c.Stages.AddRange(new[] { s1, s2, s3, s4 });
        var msgs = new List<CampaignMessage>();
        CampaignRules.CheckShape(c, msgs);
        bool ok = CampaignRules.Check(c, null, msgs);
        string mine = string.Join(" | ", msgs.Select(m => m.ToString()));
        string theirs = string.Join(" | ", file.Messages.Select(m => m.ToString()));
        Check("a campaign made in code gets the file's messages", ok && file.Campaigns.Count == 1 && file.Campaigns[0].Valid && mine == theirs, mine + " || " + theirs);
        Check("the Stilts door is taken off in both", c.Stages[2].DoorTo == null && file.Campaigns[0].Stages[2].DoorTo == null);
        Check("stage 2 skips to 4, stage 4 ends the run", CampaignRules.NextOf(c, 2) == 4 && CampaignRules.NextOf(c, 4) == 0 && CampaignRules.NextOf(c, 1) == 2);
    }

    static void Shape()
    {
        var c = new CampaignSpec { Id = "bad id", Name = "x" };
        var msgs = new List<CampaignMessage>();
        CampaignRules.CheckShape(c, msgs);
        Check("an id with a space is an error", !c.Valid && msgs.Count == 1 && msgs[0].Text.Contains("id must be letters"), string.Join(" | ", msgs));

        c = new CampaignSpec { Id = "C", Name = "C" };
        c.Loadouts.Add(new LoadoutSpec { Id = "L", Name = "L", Price = -1 });
        c.Loadouts.Add(new LoadoutSpec { Id = "K", Name = "K", Price = 0 });
        c.Loadouts.Add(new LoadoutSpec { Game = "FLoadout_0_Scavenger", Price = -5 });
        c.Loadouts.Add(new LoadoutSpec { Id = "M", Name = "M", Price = int.MaxValue });
        c.Stages.Add(new StageSpec { Levels = { CampaignRules.Habs } });
        msgs.Clear();
        CampaignRules.CheckShape(c, msgs);
        Check("a price below 0 Money is left out with its loadout, and the campaign stays", c.Valid && c.Loadouts.Count == 2 && c.Loadouts[0].Id == "K" && c.Loadouts[1].Id == "M"
              && msgs.Count == 2 && msgs[0].Text == "campaign C, loadout L: " + CampaignRules.PriceRule + " The loadout is left out."
              && msgs[1].Text == "campaign C, loadout FLoadout_0_Scavenger: " + CampaignRules.PriceRule + " The loadout is left out.", string.Join(" | ", msgs));

        c = new CampaignSpec { Id = "D", Name = "D" };
        c.Loadouts.Add(new LoadoutSpec { Id = "K", Name = "K" });
        c.Stages.Add(new StageSpec { Seed = -1, Levels = { CampaignRules.Habs } });
        msgs.Clear();
        CampaignRules.CheckShape(c, msgs);
        Check("a seed below 0 is an error in code too", !c.Valid && msgs.Count == 1 && msgs[0].Text == "campaign D, stage 1: " + CampaignRules.SeedRule, string.Join(" | ", msgs));

        c = new CampaignSpec { Id = "E", Name = "E" };
        c.Loadouts.Add(new LoadoutSpec { Id = "K", Name = "K" });
        msgs.Clear();
        CampaignRules.CheckShape(c, msgs);
        Check("no stage is an error", !c.Valid && msgs.Any(m => m.Text == "campaign E: stages is empty."), string.Join(" | ", msgs));
    }

    /// <summary>a loadout's price is Money only, as a plain whole number: Meat, Mustard, or Metal is an error of its own</summary>
    static void Prices()
    {
        (int? price, string error) One(string price, bool game = false)
        {
            string lo = game ? @"{""game"":""FLoadout_0_Scavenger"",""price"":" + price + "}" : @"{""id"":""L"",""name"":""L"",""price"":" + price + "}";
            var doc = CampaignFile.Read(@"{""format"":""tubekit.campaigns"",""version"":1,""campaigns"":[{""id"":""C"",""name"":""C"",""loadouts"":["
                + lo + @",{""id"":""K"",""name"":""K""}],""stages"":[{""level"":""FLevel_Bunker1_UpperReach""}]}]}", null);
            var c = doc.Campaigns[0];
            var err = doc.Messages.Where(m => m.Severity == CampaignSeverity.Error).Select(m => m.Text).ToList();
            return (c.Loadouts.Count == 2 ? c.Loadouts[0].Price : null, string.Join(" | ", err));
        }
        string left = " The loadout is left out.";
        foreach (var (text, want) in new[] { ("0", 0), ("1500", 1500), ("2147483647", int.MaxValue), ("1500.0", 1500) })
        {
            var got = One(text);
            Check($"a price of {text} is {want} Money", got.price == want && got.error == "", $"{got.price}, {got.error}");
        }
        var g = One("250", true);
        Check("a game loadout's price of 250 is 250 Money", g.price == 250 && g.error == "", $"{g.price}, {g.error}");
        foreach (var text in new[] { @"{""meat"":10}", @"{""mustard"":1}", @"{""metal"":0}", @"{""money"":100,""meat"":5}" })
        {
            var got = One(text);
            Check($"a price of {text} is an error: Money only", got.price == null && got.error == "campaign C, loadout L: " + CampaignRules.MoneyOnlyRule + left, got.error);
        }
        g = One(@"{""metal"":5}", true);
        Check("a game loadout's price in Metal is an error: Money only", g.price == null && g.error == "campaign C, loadout FLoadout_0_Scavenger: " + CampaignRules.MoneyOnlyRule + left, g.error);
        foreach (var text in new[] { "-1", "1.5", @"""1500""", "[1500]", @"{""money"":1500}", "{}", "true", "null", "2147483648" })
        {
            var got = One(text);
            Check($"a price of {text} is an error", got.price == null && got.error == "campaign C, loadout L: " + CampaignRules.PriceRule + left, got.error);
        }
        Check("the price messages have no semicolon", !CampaignRules.PriceRule.Contains(";") && !CampaignRules.MoneyOnlyRule.Contains(";"));
    }

    static void Baking()
    {
        var seeds = CampaignSeeds.Bake(1234, 99);
        Check("baked seeds are in the game's range", seeds.All(s => s >= 0 && s <= CampaignRules.MaxSeed));
        Check("baked seeds differ between stages", seeds.Distinct().Count() == seeds.Length);
        Check("a stage's seed depends on its number only, not on the stages around it",
              CampaignSeeds.Bake(1234, 3)[2] == seeds[2] && CampaignSeeds.StageSeed(1234, 3) == seeds[2]);
        Check("another campaign seed gives other stage seeds", CampaignSeeds.StageSeed(1235, 1) != seeds[0]);
        var c = new CampaignSpec { Id = "B", Name = "B" };
        for (int i = 0; i < 4; i++) c.Stages.Add(new StageSpec { Levels = { CampaignRules.Habs } });
        c.Stages[1].Seed = 5;
        CampaignSeeds.BakeInto(c, 99, true);
        Check("baking only the random stages keeps a fixed one", c.Seed == 99 && c.Stages[1].Seed == 5 && c.Stages[0].Seed == CampaignSeeds.StageSeed(99, 1)
              && c.Stages[3].Seed == CampaignSeeds.StageSeed(99, 4));
        CampaignSeeds.BakeInto(c, 99, false);
        Check("baking every stage replaces it", c.Stages[1].Seed == CampaignSeeds.StageSeed(99, 2));
        // inserting a stage after baking moves no floor already chosen: the numbers are the stages' own
        int before = c.Stages[2].Seed.Value;
        c.Stages.Insert(0, new StageSpec { Levels = { CampaignRules.Habs } });
        Check("a stage inserted later moves no baked floor", c.Stages[3].Seed == before && c.Stages[0].Seed == null);
    }

    static void Route()
    {
        CampaignSpec Make(params StageSpec[] stages)
        {
            var c = new CampaignSpec { Id = "R", Name = "R" };
            c.Loadouts.Add(new LoadoutSpec { Id = "K", Name = "K" });
            c.Stages.AddRange(stages);
            return c;
        }
        StageSpec S(string level, string extract = CampaignRules.ExtractContainer, int? next = null) => new StageSpec { Levels = { level }, Extract = extract, Next = next };
        var msgs = new List<CampaignMessage>();
        var c = Make(S(CampaignRules.Habs, CampaignRules.ExtractContainer, 0), S(CampaignRules.Habs));
        bool ok = CampaignRules.Check(c, null, msgs);
        Check("next end leaves a later stage unreached, a warning only", ok && msgs.Count == 1 && msgs[0].Text == "campaign R: stage 2 can never be reached.", string.Join(" | ", msgs));
        msgs.Clear();
        c = Make(S(CampaignRules.Habs, CampaignRules.ExtractNone, 0), S(CampaignRules.Habs));
        ok = CampaignRules.Check(c, null, msgs);
        Check("extract none with next end is an error", !ok && msgs.Any(m => m.Text == "campaign R, stage 1: extract none with next end leaves no way home."), string.Join(" | ", msgs));
        msgs.Clear();
        c = Make(S(CampaignRules.Habs), S("FLevel_Somewhere"));
        ok = CampaignRules.Check(c, l => l == CampaignRules.Habs || l == "FLevel_Somewhere", msgs);
        Check("the game's content decides which levels exist", ok, string.Join(" | ", msgs));
    }

    // ------------------------------------------------------------------------------------------------ the blocks
    static void Places()
    {
        Check("firearm adds Weapon and Firearm, belt Wearable and BeltPouch", CampaignStageFile.AddFlags(new[] { "firearm" }) == 0x81 && CampaignStageFile.AddFlags(new[] { "belt" }) == 0x9000);
        Check("vendo and melee together add both flags", CampaignStageFile.AddFlags(new[] { "vendo", "melee" }) == (0x40000000 | 0x100));
        Check("a firearm rule matches a Weapon and Firearm entry, not a Weapon-only one", CampaignStageFile.Matches(new[] { "firearm" }, 0x81) && !CampaignStageFile.Matches(new[] { "firearm" }, 0x1));
        Check("a rule with no place, or any, matches every entry", CampaignStageFile.Matches(new string[0], 0) && CampaignStageFile.Matches(new[] { "any" }, 0x40000000));
        Check("a wearable rule matches a belt entry", CampaignStageFile.Matches(new[] { "wearable" }, 0x9000));
        Check("an any entry rolls in VendOs and rooms, a vendo entry in VendOs only",
              CampaignStageFile.ForVendo(new[] { "any" }) && CampaignStageFile.ForRooms(new[] { "any" }) && !CampaignStageFile.ForRooms(new[] { "vendo" }));
    }

    static string Json(object o) => JsonSerializer.Serialize(o);

    /// <summary>a stage's blocks made in code are read as the same JSON in a file: the same blocks and messages</summary>
    static void CodeBlocks()
    {
        const string fileLoot = @"{""base"":""game"",""budget"":{""totalTimes"":1.2,""perRoll"":3000},""weather"":false,""presets"":[""moreAmmo"",""rich""],
""remove"":[{""place"":""firearm"",""loot"":""LP_FIrearmBase_2-6_Sparse"",""items"":""LF_Revolvers""}],
""weights"":[{""place"":[""vendo""],""loot"":""LP_SoloItem"",""items"":""LF_GrenadeOffensiveStandard"",""weight"":0.5}],
""add"":[{""place"":""vendo"",""weight"":1.5,""loot"":""LP_FIrearmBase_2-6_Sparse"",""items"":[{""id"":""own:Hot9"",""weight"":2},{""id"":""G17Gen3""}]},
{""place"":[""ammunition"",""vendo""],""budgetTimes"":2,""item"":""own:Hot9Mag""},{""place"":""resource"",""loot"":""LT_Squlb""}]}";
        var loot = new TubeKit.StageLoot { TotalBudgetTimes = 1.2, PerRollBudget = 3000, WeatherLoot = false };
        loot.Presets.Add(TubeKit.LootPreset.MoreAmmo);
        loot.Presets.Add(TubeKit.LootPreset.Rich);
        var rm = new TubeKit.LootRule { Loot = "LP_FIrearmBase_2-6_Sparse", ItemSource = "LF_Revolvers" };
        rm.Places.Add("firearm");
        loot.Remove.Add(rm);
        var wt = new TubeKit.LootRule { Loot = "LP_SoloItem", ItemSource = "LF_GrenadeOffensiveStandard", Weight = 0.5 };
        wt.Places.Add(TubeKit.LootPlaces.VendO);
        loot.Weights.Add(wt);
        var gun = new TubeKit.LootEntry { Loot = "LP_FIrearmBase_2-6_Sparse", Weight = 1.5 };
        gun.Places.Add(TubeKit.LootPlaces.VendO);
        gun.Items.Add(TubeKit.WeightedId.Of("own:Hot9", 2));
        gun.Items.Add(TubeKit.WeightedId.Of("G17Gen3"));
        loot.Add.Add(gun);
        var mag = new TubeKit.LootEntry { Item = "own:Hot9Mag", BudgetTimes = 2 };
        mag.Places.Add(TubeKit.LootPlaces.Ammunition);
        mag.Places.Add(TubeKit.LootPlaces.VendO);
        loot.Add.Add(mag);
        var squlb = new TubeKit.LootEntry { Loot = "LT_Squlb" };
        squlb.Places.Add(TubeKit.LootPlaces.Resource);
        loot.Add.Add(squlb);
        var m1 = new List<CampaignMessage>();
        var m2 = new List<CampaignMessage>();
        var a = CampaignStageFile.ReadLoot(PackageJson.Parse(fileLoot), "campaign C, stage 1", m1);
        var b = CampaignStageFile.ReadLoot(PackageJson.Parse(StageJson.Loot(loot)), "campaign C, stage 1", m2);
        Check("a loot block made in code reads as the file's", a != null && Json(Describe(a)) == Json(Describe(b)) && m1.Count == 0 && m2.Count == 0,
              Json(Describe(a)) + " || " + Json(Describe(b)) + " || " + string.Join(" | ", m2));

        const string fileFoes = @"{""rooms"":{""chance"":0.5,""encounters"":[{""id"":""EE_A"",""weight"":2}]},""halls"":{""density"":0.2,""min"":1,""max"":3,""encounters"":[{""id"":""EE_B""}]},
""countTimes"":1.25,""replace"":[{""from"":""SP_A"",""to"":[{""id"":""SP_B""},{""id"":""SP_A"",""weight"":3}]}],""civilians"":false,""boss"":false,""alert"":{""pool"":""SPP_X"",""first"":2},""repopulate"":false}";
        var foes = new TubeKit.StageEnemies { RoomChance = 0.5, HallDensity = 0.2, HallMin = 1, HallMax = 3, CountTimes = 1.25, Civilians = false, Boss = false, AlertPool = "SPP_X", AlertFirst = 2, Repopulate = false };
        foes.RoomEncounters.Add(TubeKit.WeightedId.Of("EE_A", 2));
        foes.HallEncounters.Add(TubeKit.WeightedId.Of("EE_B"));
        var sw = new TubeKit.SosigSwap { From = "SP_A" };
        sw.To.Add(TubeKit.WeightedId.Of("SP_B"));
        sw.To.Add(TubeKit.WeightedId.Of("SP_A", 3));
        foes.Replace.Add(sw);
        m1.Clear();
        m2.Clear();
        var c = CampaignStageFile.ReadEnemies(PackageJson.Parse(fileFoes), "campaign C, stage 1", m1);
        var d = CampaignStageFile.ReadEnemies(PackageJson.Parse(StageJson.Enemies(foes)), "campaign C, stage 1", m2);
        Check("an enemies block made in code reads as the file's", c != null && Json(Describe(c)) == Json(Describe(d)) && m1.Count == 0 && m2.Count == 0,
              Json(Describe(c)) + " || " + Json(Describe(d)) + " || " + string.Join(" | ", m2));

        // mistakes made in code get the file's messages
        var bad = new TubeKit.StageLoot();
        var nan = new TubeKit.LootEntry { Item = "G17Gen3", Weight = double.NaN };
        nan.Places.Add("vendo");
        bad.Add.Add(nan);
        bad.Add.Add(new TubeKit.LootEntry { Item = "G17Gen3" });
        var both = new TubeKit.LootEntry { Loot = "LP_SoloItem", ItemSource = "LF_Revolvers" };
        both.Places.Add("vendo");
        both.Items.Add(TubeKit.WeightedId.Of("G17Gen3"));
        bad.Add.Add(both);
        var kitchen = new TubeKit.LootEntry { Item = "G17Gen3" };
        kitchen.Places.Add("kitchen");
        bad.Add.Add(kitchen);
        bad.Weights.Add(new TubeKit.LootRule { Loot = "LT_Squlb" });
        var spec = new CampaignSpec { Id = "K", Name = "K" };
        spec.Loadouts.Add(new LoadoutSpec { Id = "L", Name = "L" });
        spec.Stages.Add(new StageSpec { Levels = { CampaignRules.Offices }, LootJson = StageJson.Loot(bad) });
        var msgs = new List<CampaignMessage>();
        CampaignRules.CheckShape(spec, msgs);
        string at = "campaign K, stage 1, loot: ";
        var want = new[]
        {
            "error: " + at + "weights[0].weight is missing. The entry is left out.",
            "error: " + at + "add[0].weight must be a number above 0, up to 1000. The entry is left out.",
            "error: " + at + "add[1].place is missing. The entry is left out.",
            "error: " + at + "add[2].items must be a list of items, or beside loot, the name of a game item source. The entry is left out.",
            "error: " + at + "add[3]." + CampaignStageFile.PlaceRule + " The entry is left out.",
        };
        string got = string.Join(" | ", msgs.Select(m => m.ToString()));
        Check("mistakes made in code are named as in a file, and the stage keeps its block", spec.Valid && spec.Stages[0].Loot != null && spec.Stages[0].Loot.Add.Count == 0
              && got == string.Join(" | ", want), got);

        var boss = new CampaignSpec { Id = "B", Name = "B" };
        boss.Loadouts.Add(new LoadoutSpec { Id = "L", Name = "L" });
        boss.Stages.Add(new StageSpec { Levels = { CampaignRules.Warehouses }, EnemiesJson = StageJson.Enemies(new TubeKit.StageEnemies { Boss = false }) });
        msgs.Clear();
        CampaignRules.CheckShape(boss, msgs);
        bool ok = CampaignRules.Check(boss, null, msgs);
        Check("no Warehouses boss warns about its key card, in code too", ok && msgs.Count == 1 && msgs[0].Severity == CampaignSeverity.Warning && msgs[0].Text.Contains("WRH key card"),
              string.Join(" | ", msgs));
    }
}
