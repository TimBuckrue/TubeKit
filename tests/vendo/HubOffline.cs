// The offline checks of mod items in the Hub and the Facility, compiled with src\Vendo\Backend\HubMath.cs and the item
// package reader (which need neither Unity nor the game) and run on RETUBED's .NET by test_hub.py.
// Usage: HubOffline <cases.json>     the draws and recycles test_hub.py asks for, as JSON lines
//        HubOffline checks          the checks of its own, one line each, and the exit code 0 only when all passed
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TubeKit.Backend;

static class HubOffline
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++; else failed++;
        Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {what}{(detail.Length > 0 ? ": " + detail : "")}");
    }

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 1 && args[0] != "checks") return Cases(args[0]);
        try
        {
            Limits();
            Draws();
            Levels();
            Unlock();
            Recycle();
            Options();
        }
        catch (Exception e) { Check("the checks ran to the end", false, e.ToString()); }
        Console.WriteLine($"hub offline: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>each case of the file answered as one JSON line: a draw, or a recycle</summary>
    static int Cases(string file)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        foreach (var c in doc.RootElement.GetProperty("draws").EnumerateArray())
        {
            int seed = c.GetProperty("seed").GetInt32();
            string id = c.GetProperty("id").GetString();
            float chance = c.GetProperty("chance").GetSingle();
            Console.WriteLine("{\"kind\":\"draw\",\"seed\":" + seed + ",\"id\":" + JsonSerializer.Serialize(id) + ",\"mixed\":\""
                              + HubMath.Mix(HubMath.Seed(seed, id)).ToString(CultureInfo.InvariantCulture) + "\",\"draw\":"
                              + HubMath.Draw(seed, id).ToString("R", CultureInfo.InvariantCulture) + ",\"wins\":"
                              + (HubMath.Wins(seed, id, chance) ? "true" : "false") + "}");
        }
        foreach (var c in doc.RootElement.GetProperty("recycles").EnumerateArray())
        {
            var p = c.GetProperty("price").EnumerateArray().Select(x => x.GetInt32()).ToArray();
            float eff = c.GetProperty("efficiency").GetSingle();
            var rounds = c.GetProperty("rounds").EnumerateArray().Select(r => r.EnumerateArray().Select(x => x.GetInt32()).ToArray()).ToList();
            var got = HubMath.Recycle(p[0], p[1], p[2], eff, rounds);
            Console.WriteLine("{\"kind\":\"recycle\",\"name\":" + JsonSerializer.Serialize(c.GetProperty("name").GetString()) + ",\"got\":[" + string.Join(",", got) + "]}");
        }
        return 0;
    }

    // ------------------------------------------------------------------------------------------------ the checks
    static void Limits()
    {
        Check("HubMath's limits are the package reader's", HubMath.MinUnlockLevel == PackageReader.MinUnlockLevel && HubMath.MaxUnlockLevel == PackageReader.MaxUnlockLevel
                                                             && HubMath.MaxPrice == PackageReader.MaxPrice && HubMath.All == PackageReader.AllLevels,
              $"{HubMath.MinUnlockLevel}-{HubMath.MaxUnlockLevel} {HubMath.MaxPrice} {HubMath.All}");
        Check("the hub block is format 5's, and the reader reads it", PackageReader.HubVersion == 5 && PackageReader.ReaderVersion >= 5,
              $"hub {PackageReader.HubVersion}, reader {PackageReader.ReaderVersion}");
        Check("the default chance is the reader's", new PkgHub().ChipChance == HubMath.DefaultChance);
    }

    static void Draws()
    {
        // the same seed and item give the same draw; another seed or item another
        double a = HubMath.Draw(12345, "extref://tubekit.test.hub/Item/HubMag");
        Check("a draw is the same for the same VendO seed and item", a == HubMath.Draw(12345, "extref://tubekit.test.hub/Item/HubMag"), a.ToString("R"));
        Check("a draw differs for another VendO seed", a != HubMath.Draw(12346, "extref://tubekit.test.hub/Item/HubMag"));
        Check("a draw differs for another item", a != HubMath.Draw(12345, "extref://tubekit.test.hub/Item/HubRound"));
        // the share of wins over many VendOs is the chance
        foreach (var chance in new[] { 0.01f, 0.25f, 0.3f, 0.5f, 0.9f })
        {
            int wins = 0, n = 40000;
            for (int s = 0; s < n; s++) if (HubMath.Wins(s * 7919 - 20000, "extref://tubekit.test.hub/Item/HubMag", chance)) wins++;
            double share = wins / (double)n;
            Check($"over {n} VendOs a chance of {chance} wins about that share", Math.Abs(share - chance) < 0.01, share.ToString("F4", CultureInfo.InvariantCulture));
        }
        bool all = true, none = true, range = true;
        for (int s = -5000; s < 5000; s++)
        {
            all &= HubMath.Wins(s, "x", 1f);
            none &= !HubMath.Wins(s, "x", 0f);
            double d = HubMath.Draw(s, "x");
            range &= d >= 0.0 && d < 1.0;
        }
        Check("a chance of 1 always wins, 0 never, and every draw is from 0 up to but not 1", all && none && range);
        // the draws of two items at one VendO are not tied together
        int both = 0, first = 0, second = 0, m = 40000;
        for (int s = 0; s < m; s++)
        {
            bool x = HubMath.Wins(s, "extref://a.mod/Item/A", 0.5f), y = HubMath.Wins(s, "extref://b.mod/Item/B", 0.5f);
            if (x) first++;
            if (y) second++;
            if (x && y) both++;
        }
        Check("two items' draws at the same VendOs are independent (both win about a quarter of the time)", Math.Abs(both / (double)m - 0.25) < 0.01,
              $"{first} {second} {both} of {m}");
    }

    static void Levels()
    {
        var game = new HashSet<string>(HubMath.CampaignLevels) { "FLevel_RotTest", "FLevel_Wishlist" };
        Check("an asset name names its level", HubMath.Names(new[] { "FLevel_Bunker2_Offices" }, "FLevel_Bunker2_Offices", "extref://footlong.base/FLevel_Bunker2_Offices"));
        Check("both content ID forms name the level",
              HubMath.Names(new[] { "extref://footlong.base/FLevel_Bunker2_Offices" }, "FLevel_Bunker2_Offices", "extref://footlong.base/FacilityLevel/FLevel_Bunker2_Offices")
              && HubMath.Names(new[] { "extref://footlong.base/FacilityLevel/FLevel_Bunker2_Offices" }, "FLevel_Bunker2_Offices", null));
        Check("another level is not named", !HubMath.Names(new[] { "FLevel_Bunker1_UpperReach" }, "FLevel_Bunker2_Offices", null));
        var withVendo = HubMath.CampaignLevels.Where(l => l != HubMath.NoVendoLevel).ToList();
        Check("all names the six campaign levels with a VendO", withVendo.Count == 6 && withVendo.All(l => HubMath.Names(new[] { "all" }, l, null)));
        Check("all does not name the Bridge or a test level", !HubMath.Names(new[] { "all" }, "FLevel_Bunker6_Bridge", null) && !HubMath.Names(new[] { "all" }, "FLevel_RotTest", null));
        Check("no level is named by an empty list or outside a run", !HubMath.Names(new string[0], "FLevel_Bunker2_Offices", null) && !HubMath.Names(new[] { "all" }, null, null));
        string Problem(string e) => HubMath.LevelProblem(e, game) ?? "-";
        Check("an unknown level is named in a warning", Problem("FLevel_Bunker9") == "names FLevel_Bunker9, which is not a Facility level of this game. It is left out.", Problem("FLevel_Bunker9"));
        Check("the Bridge is named in a warning", Problem("FLevel_Bunker6_Bridge") == "names FLevel_Bunker6_Bridge, which has no VendO, so no chip turns up there.", Problem("FLevel_Bunker6_Bridge"));
        Check("a test level is named in a warning", Problem("FLevel_RotTest") == "names FLevel_RotTest, which is not in the campaign.", Problem("FLevel_RotTest"));
        Check("campaign levels and all need no warning", Problem("all") == "-" && Problem("extref://footlong.base/FacilityLevel/FLevel_Bunker5_Stilts") == "-" && Problem("FLevel_Bunker1_InfectedReach") == "-");
    }

    static void Unlock()
    {
        Check("level 1 is no gate: listed at the game's least level and below it", HubMath.Unlocked(1, 1) && HubMath.Unlocked(1, 0) && HubMath.Unlocked(1, -3) && HubMath.Unlocked(1, 30));
        Check("level 6 is listed from level 6 on and not below", !HubMath.Unlocked(6, 5) && HubMath.Unlocked(6, 6) && HubMath.Unlocked(6, 31));
        Check("no unlock level is never listed by level", !HubMath.Unlocked(null, 1) && !HubMath.Unlocked(null, 99));
    }

    static void Recycle()
    {
        // the table of the RecyclR's shares, from the game's own prices
        void Is(string what, int[] got, params int[] want) => Check(what, got.SequenceEqual(want), string.Join(", ", got));
        Is("M1911A1 at 13.5 %", HubMath.Recycle(160, 0, 340, HubMath.StartEfficiency), 21, 0, 45);
        Is("M1911A1 at 50 %", HubMath.Recycle(160, 0, 340, HubMath.LastEfficiency), 80, 0, 170);
        Is("AK74 at 13.5 %", HubMath.Recycle(380, 0, 1900, HubMath.StartEfficiency), 51, 0, 256);
        Is("Laser_Nstar at 13.5 %", HubMath.Recycle(260, 300, 100, HubMath.StartEfficiency), 35, 40, 13);
        var rounds = Enumerable.Repeat(new[] { 0, 1, 1 }, 17).ToList();
        Is("a 17-round pistol magazine with 17 rounds of 0, 1, 1 at 13.5 %", HubMath.Recycle(50, 0, 50, HubMath.StartEfficiency, rounds), 6, 2, 9);
        Is("the same at 50 %", HubMath.Recycle(50, 0, 50, HubMath.LastEfficiency, rounds), 25, 8, 33);
        Is("a free item pays nothing", HubMath.Recycle(0, 0, 0, HubMath.StartEfficiency), 0, 0, 0);
        string line = HubMath.RecycleLine(90, 150, 60);
        Check("the profile's recycle line", line == "Recycles for 12, 20, 8 at the start and 45, 75, 30 at the last upgrade", line);
    }

    static void Options()
    {
        Check("code-made options that hold", HubMath.Check(60, 0, 70, 6, new[] { "FLevel_Bunker1_UpperReach" }, 0.3f) == null);
        Check("a free item at level 1 holds", HubMath.Check(0, 0, 0, 1, null, 0.25f) == null);
        Check("a price below 0", HubMath.Check(-1, null, null, null, null, 0.25f) == "Price.Meat: must be a whole number, 0 or more.", HubMath.Check(-1, null, null, null, null, 0.25f));
        Check("a price above 30000", (HubMath.Check(null, null, 30001, null, null, 0.25f) ?? "").StartsWith("Price.Metal: is above 30000"), HubMath.Check(null, null, 30001, null, null, 0.25f));
        Check("an unlock level of 0 and of 31", HubMath.Check(null, null, null, 0, null, 0.25f) != null && HubMath.Check(null, null, null, 31, null, 0.25f) != null);
        Check("a chance of 0 and above 1", HubMath.Check(null, null, null, null, null, 0f) != null && HubMath.Check(null, null, null, null, null, 1.5f) != null);
        Check("a level with a space", HubMath.Check(null, null, null, null, new[] { "Upper Reach" }, 0.5f) != null);
        // a prop or an attachment has no template: its price needs one resource at least, the rest are 0
        string none = HubMath.Check(null, null, null, 2, null, 0.25f, needsPrice: true);
        Check("a prop or an attachment with no price", none == "Price: is required for a prop or an attachment, with at least one of Meat, Mustard, and Metal.", none);
        Check("a template item with no price holds (its template's)", HubMath.Check(null, null, null, 2, null, 0.25f, needsPrice: false) == null);
        Check("a prop or an attachment with one resource holds, a free one too", HubMath.Check(null, 20, null, null, new[] { "all" }, 0.25f, needsPrice: true) == null
                                                                             && HubMath.Check(0, null, null, 1, null, 0.25f, needsPrice: true) == null);
        Check("the code's and the reader's words agree but for the case of the resources",
              HubMath.PriceRequired.ToLowerInvariant() == PackageReader.PriceRequired.ToLowerInvariant(), HubMath.PriceRequired + " | " + PackageReader.PriceRequired);
    }
}
