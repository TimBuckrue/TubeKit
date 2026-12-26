// Suite "hub": the price, the level unlock, the level-up panel, and the RecyclR of mod items in a VendO that charges.
// It runs in the Indoor Range, whose VendO is made to charge as the Hub's (its sandbox mode off and its Hub mode on, as
// VendOS sets them at its start from the Hub's game mode): a fresh profile's Hub has no main VendO to buy from, so
// this is the lightest honest place. Everything the VendO decides is the
// game's own code: ShouldItemBeVisible, ShouldItemBeAccessible, its spawn's charge, the item page's price, the RecyclR.
//   off      as test-kit starts: mod items in saves off. Every Hub part does nothing: the template's price, no unlock,
//            and TubeKit says why in one line of the mod's log
//   price    the switch on: HubMag 60, 15, 70, the free HubRound 0, 0, 0, HubPistol its template's (G17Gen3), and
//            LootMag (no hub part) its template's. Both of the RecyclR's flags off
//   unlock   at level 1 the free round and the pistol (unlock level 1) are listed and HubMag is not, at level 5 still not,
//            at level 6 it is, and the game's rewards list of a level below 1 still has the level 1 items
//   buy      HubMag bought: each of the three resources goes down by its price. The free round: none does. The page
//            shows the price, counted on a picture, and shows none for the free round
//   panel    a level up to 6 queues HubMag on the game's level-up reward, and not the level 1 items
//   recycle  HubMag with 10 of the game's 9x19 rounds and an empty one, and HubPistol, in the RecyclR's chute: it pays
//            the game's rule on the price (worked out here) at the profile's efficiency, which is the starting 13.5 %
// Props and attachments (HubCrate, HubRail, HubBox) go through the same stages, and the VendO pictures are checked:
// SelfTestHubBuilt.cs. Gloves (HubGloves, HubPlainGloves) get their price and go through the RecyclR: SelfTestHubGloves.cs.
// The VendO's mode, the profile's level and resources are put back at the end. Only in the runner's private save folder.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.VendOS.ItemSpawner;
using Footlong.VendOS.RecyclR;
using TMPro;
using TubeKit;
using UnityEngine;

namespace TubeKitHubTest
{
    internal static class HubSuite
    {
        static SelfTestRun R;
        static List<string> gameRewards;

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = Hub.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: the level and resources may change", why == null, why ?? "");
            if (why != null) yield break;

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(Hub.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            yield return run.Guard("the switch off", Off());
            yield return run.Guard("the switch off, props and attachments", HubBuilt.Off(run));
            Hub.SwitchOn(run);
            yield return null;
            yield return run.Guard("the price", Prices());
            yield return run.Guard("the price of props and attachments", HubBuilt.Prices(run));
            yield return run.Guard("the price of gloves", HubGloves.Prices(run));
            var spawner = Hub.RangeSpawner();
            if (!run.Check("the range has a VendO with an item spawner", spawner != null, spawner == null ? "no VendO with an item spawner in the range" : spawner.VendOS.name)) yield break;
            var v = spawner.VendOS;
            var mode = Hub.Mode(v, false, true);
            var wallet = Hub.Wallet();
            try { Hub.SetLevel(1); } catch (Exception e) { run.Log("level: " + e.Message); }
            yield return run.Guard("the unlock", Unlock(spawner));
            yield return run.Guard("the unlock of props and attachments", HubBuilt.Unlock(run, spawner));
            yield return run.Guard("buying", Buy(spawner));
            yield return run.Guard("buying props and attachments", HubBuilt.Buy(run, spawner));
            yield return run.Guard("the level-up panel", Panel());
            yield return run.Guard("the RecyclR", Recycle(spawner));
            yield return run.Guard("the RecyclR with props and attachments", HubBuilt.Recycle(run, spawner));
            yield return run.Guard("the RecyclR with gloves", HubGloves.Recycle(run, spawner));
            yield return run.Guard("the VendO pictures", HubBuilt.Pictures(run, spawner));
            Hub.Mode(v, mode.sandbox, mode.hub);
            Hub.SetLevel(1);
            Hub.Wallet(wallet[0], wallet[1], wallet[2]);
            try { v.NavigateAppState(spawner, null); } catch (Exception) { }
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ off
        static IEnumerator Off()
        {
            R.Stage("mod items in saves off", 60f);
            bool selling = (bool)Hub.Static("HubBackend", "Selling");
            R.Check("as test-kit starts, mod items in saves are off and nothing is sold", !selling, $"Selling {selling}");
            var mag = Hub.Def("HubMag");
            var tpl = Hub.Def("GPistol_9mm_17rd_Magazine");
            R.Check("HubMag costs its template's price while the switch is off", mag != null && Hub.Three(Hub.Price(mag)) == Hub.Three(Hub.Price(tpl)),
                    $"HubMag {Hub.Three(Hub.Price(mag))}, its template {Hub.Three(Hub.Price(tpl))}");
            var rewards = Rewards();
            var all = rewards != null ? rewards.GetTotalItemsForLevel(30) : null;
            gameRewards = rewards != null ? rewards.GetTotalItemsForLevel(30).Select(d => d.RefId.RefId).ToList() : null;
            R.Check("no mod item is in the game's rewards of level 30 while the switch is off", all != null && !all.Any(d => Hub.IsMod(d.RefId.RefId)),
                    all == null ? "no rewards asset" : $"{all.Count} items");
            var told = Hub.Static("HubBackend", "told") as HashSet<string>;
            R.Check("TubeKit said in the mod's log why the Hub parts do nothing", told != null && told.Contains("off " + Hub.Mod.Guid),
                    told == null ? "unreadable" : string.Join(" | ", told));
            yield break;
        }

        static string IdOf(ItemDef d) => d != null ? d.RefId.RefId : "null";

        static LevelUpRewardsSO Rewards()
        {
            var em = Singleton<ExperienceManager>.I;
            return em != null ? em.levelUpRewards : null;
        }

        // ------------------------------------------------------------------------------------------------ price
        static IEnumerator Prices()
        {
            R.Stage("the price on the definitions", 60f);
            yield return null;
            void Is(string id, int[] want, string why)
            {
                var d = Hub.Def(id);
                var got = Hub.Price(d);
                bool flags = d != null && d.TryGetProperty<ItemVendableDef>(out var vd) && vd != null && !vd.IgnoresRecyclerEfficiency && !vd.UseRandomMultiplier;
                R.Check($"{id} costs {Hub.Three(want)} ({why})", got != null && got.SequenceEqual(want) && (flags || want == null), $"{Hub.Three(got)}, flags off {flags}");
            }
            Is("HubMag", new[] { 60, 15, 70 }, "the hub part's price");
            Is("HubRound", new[] { 0, 0, 0 }, "free");
            Is("HubPistol", Hub.Price(Hub.Def("G17Gen3")), "its template's, the hub part gives none");
            Is("LootMag", Hub.Price(Hub.Def("GPistol_9mm_17rd_Magazine")), "its template's, it has no hub part");
        }

        // ------------------------------------------------------------------------------------------------ unlock
        static IEnumerator Unlock(ItemSpawner s)
        {
            R.Stage("the level unlock", 60f);
            var rewards = Rewards();
            var mag = Hub.Def("HubMag");
            var round = Hub.Def("HubRound");
            var pistol = Hub.Def("HubPistol");
            var half = Hub.Def("HubHalf");
            if (!R.Check("the rewards asset and the items are there", rewards != null && mag != null && round != null && pistol != null && half != null, $"rewards {rewards != null}, HubMag {mag != null}, HubRound {round != null}, HubPistol {pistol != null}, HubHalf {half != null}")) yield break;
            var l0 = rewards.GetTotalItemsForLevel(0);
            var l1 = rewards.GetTotalItemsForLevel(1);
            var l5 = rewards.GetTotalItemsForLevel(5);
            var l6 = rewards.GetTotalItemsForLevel(6);
            R.Check("level 1 is no gate: the level 1 items are in the rewards of level 1, and of a level below it",
                    l1.Contains(round) && l1.Contains(pistol) && l0.Contains(round) && l0.Contains(pistol) && !l1.Contains(mag), $"{l1.Count} items at level 1");
            R.Check("HubMag is in the rewards from level 6, not at 5", !l5.Contains(mag) && l6.Contains(mag), $"level 5 has HubMag {l5.Contains(mag)}, level 6 {l6.Contains(mag)}");
            R.Check("HubHalf, with no unlock level, is never in the rewards", !rewards.GetTotalItemsForLevel(30).Contains(half), $"level 30 has HubHalf {rewards.GetTotalItemsForLevel(30).Contains(half)}");
            var game30 = rewards.GetTotalItemsForLevel(30).Select(d => d.RefId.RefId).Where(x => !Hub.IsMod(x)).ToList();
            R.Check("the game's own rewards of level 30 are the same, in the same order, with the switch off and on", gameRewards != null && game30.SequenceEqual(gameRewards),
                    $"{game30.Count} and {gameRewards?.Count}");

            // the VendO's own rule, as the Hub's VendO, at the player's level
            foreach (var (level, magListed) in new[] { (1, false), (5, false), (6, true) })
            {
                Hub.SetLevel(level);
                Hub.Rewards(s);
                yield return null;
                bool m = s.ShouldItemBeVisible(Hub.Spawner(mag)) && s.ShouldItemBeAccessible(Hub.Spawner(mag));
                bool r = s.ShouldItemBeVisible(Hub.Spawner(round)) && s.ShouldItemBeAccessible(Hub.Spawner(round));
                bool p = s.ShouldItemBeVisible(Hub.Spawner(pistol));
                bool h = s.ShouldItemBeVisible(Hub.Spawner(half));
                R.Check($"the Hub's VendO at level {level}: HubMag {(magListed ? "listed and sold" : "not listed")}, the level 1 items listed, HubHalf not",
                        m == magListed && r && p && !h, $"HubMag {m}, HubRound {r}, HubPistol {p}, HubHalf {h}");
            }
        }

        // ------------------------------------------------------------------------------------------------ buy
        static IEnumerator Buy(ItemSpawner s)
        {
            R.Stage("buying in the Hub's VendO", 180f);
            Hub.SetLevel(6);
            Hub.Rewards(s);
            Hub.Wallet(400, 400, 400);
            var before = Hub.Wallet();
            GameObject made = null;
            yield return Hub.SpawnFromVendo(R, s, "HubMag", g => made = g);
            yield return null;
            var after = Hub.Wallet();
            R.Check("HubMag bought in the Hub's VendO", made != null, made != null ? made.name : "nothing spawned in 60 s");
            R.Check("the price is charged in all three resources: 60 Meat, 15 Mustard, 70 Metal",
                    before[0] - after[0] == 60 && before[1] - after[1] == 15 && before[2] - after[2] == 70, $"{Hub.Three(before)} to {Hub.Three(after)}");
            if (made != null) UnityEngine.Object.Destroy(made);

            before = Hub.Wallet();
            made = null;
            yield return Hub.SpawnFromVendo(R, s, "HubRound", g => made = g);
            yield return null;
            after = Hub.Wallet();
            R.Check("the free HubRound is handed out and costs nothing", made != null && before.SequenceEqual(after), $"made {made != null}, {Hub.Three(before)} to {Hub.Three(after)}");
            if (made != null) UnityEngine.Object.Destroy(made);

            // the item page shows the price, and the free item's shows none
            yield return Page(s, "HubMag", new[] { "60", "15", "70" });
            yield return Page(s, "HubRound", null);
        }

        static IEnumerator Page(ItemSpawner s, string id, string[] want)
        {
            var def = Hub.Def(id);
            ItemItemSpawnerPage page = null;
            string how = null;
            yield return Hub.OpenItemPage(R, s, def, (p, w) => { page = p; how = w; });
            var price = page != null ? Hub.F(page, "_itemPrice") as ItemPrice : null;
            if (!R.Check(id + ": the VendO opens its page with its price row", page != null && price != null,
                         $"page {(page != null ? "open" : "not open")}, price row {(price != null ? "there" : "not there")}; {how}")) yield break;
            var texts = new[] { "_meatText", "_mustardText", "_metalText" }.Select(n => Hub.F(price, n) as TMP_Text).ToArray();
            yield return Hub.ScreenPicture(R, "page_" + id, page.transform as RectTransform);
            if (want == null)
            {
                bool none = texts.All(t => t == null || !t.isActiveAndEnabled);
                R.Check(id + ": its page shows no price", none, string.Join(", ", texts.Select(t => t == null ? "none" : (t.isActiveAndEnabled ? "shown " + t.text : "hidden"))));
                var area = price.transform as RectTransform;
                int n = area != null ? R.PixelsIn(price) : -1;
                R.Check(id + ": the picture shows nothing in the price row", n >= 0 && n < 15 || !price.gameObject.activeInHierarchy, $"{n} pixels stand out");
                yield break;
            }
            for (int i = 0; i < 3; i++)
            {
                var t = texts[i];
                bool shown = t != null && t.isActiveAndEnabled;
                if (want[i] == "0")
                {
                    R.Check($"{id}: the page leaves out the resource it does not charge", !shown, shown ? t.text : "hidden");
                    continue;
                }
                R.Check($"{id}: the page says {want[i]} for the {new[] { "Meat", "Mustard", "Metal" }[i]}", shown && t.text == want[i], shown ? t.text : "hidden");
                int px = shown ? R.PixelsIn(t) : -1;
                R.Check($"{id}: the picture shows the {new[] { "Meat", "Mustard", "Metal" }[i]} price", px > 20, $"{px} pixels stand out");
            }
        }

        // ------------------------------------------------------------------------------------------------ the level-up panel
        static IEnumerator Panel()
        {
            R.Stage("the level-up panel", 60f);
            var at = Singleton<ActivityTracker>.I;
            if (!R.Check("the game's activity tracker is there", at != null, at != null ? at.name : "no ActivityTracker")) yield break;
            var queue = Hub.F(at, "levelRewardQueue") as IEnumerable;
            Hub.SetLevel(5);
            int was = queue != null ? queue.Cast<object>().Count() : -1;
            ExperienceManager.AwardExperience(125 * 6 * 5 - 125 * 5 * 4);
            var items = queue != null ? queue.Cast<object>().Skip(System.Math.Max(0, was)).Select(r => Hub.F(r, "items") as List<ItemDef>).LastOrDefault() : null;
            bool mag = items != null && items.Contains(Hub.Def("HubMag"));
            bool ones = items != null && (items.Contains(Hub.Def("HubRound")) || items.Contains(Hub.Def("HubPistol")));
            R.Check("the level up to 6 queues HubMag on the game's level-up reward, and not the level 1 items", mag && !ones && ExperienceManager.GetCurrentLevel() == 6,
                    items == null ? "no reward queued" : $"level {ExperienceManager.GetCurrentLevel()}, {items.Count} items: {string.Join(", ", items.Select(x => Hub.Tail(IdOf(x))))}");
            yield return R.WaitGame(1f);
        }

        // ------------------------------------------------------------------------------------------------ the RecyclR
        static IEnumerator Recycle(ItemSpawner s)
        {
            R.Stage("the RecyclR", 180f);
            var rec = UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.VendOS == s.VendOS)
                      ?? UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (!R.Check("the range's VendO has a RecyclR", rec != null, rec != null ? rec.name : "no RecyclR in the scene")) yield break;
            // the efficiency as the RecyclR reads it
            float eff = -1f;
            try
            {
                var up = Hub.Invoke(Hub.F(rec, "_recyclerEfficiencyUpgrade"), "GetAsset") as BaseUpgradeDef;
                eff = up.GetValue(FlagManager.GetFlagValue(up.Flag));
            }
            catch (Exception e) { R.Log("efficiency: " + e.Message); }
            R.Check("the profile's recycler efficiency is the starting one, 13.5 %", Mathf.Abs(eff - 0.135f) < 1e-6f, eff.ToString("R"));
            var place = Place();
            GameObject mag = null, empty = null, pistol = null;
            yield return R.Spawn(Hub.Id("HubMag"), place, g => mag = g);
            yield return R.Spawn(Hub.Id("HubMag"), place + Vector3.right * 0.2f, g => empty = g);
            yield return R.Spawn(Hub.Id("HubPistol"), place + Vector3.left * 0.2f, g => pistol = g);
            if (!R.Check("HubMag twice and HubPistol spawned", mag != null && empty != null && pistol != null, $"HubMag {mag != null}, HubMag empty {empty != null}, HubPistol {pistol != null}")) yield break;
            int loaded = R.Arms.Fill(mag, Hub.Base + "Round_9x19mm_FMJ_115gr", 10);
            yield return R.WaitGame(0.3f);
            var roundPrice = Hub.Price(Hub.Def("Round_9x19mm_FMJ_115gr")) ?? new[] { 0, 0, 0 };
            var gun = Hub.Price(Hub.Def("HubPistol"));
            int[] Rule(int[] p, int rounds)
            {
                int[] t = { p[0] + roundPrice[0] * rounds, p[1] + roundPrice[1] * rounds, p[2] + roundPrice[2] * rounds };
                return t.Select(x => (int)(eff * (float)x)).ToArray();
            }
            foreach (var (what, go, want) in new[] { ($"HubMag with {loaded} unfired rounds of {Hub.Three(roundPrice)}", mag, Rule(new[] { 60, 15, 70 }, loaded)),
                                                    ("HubMag empty", empty, Rule(new[] { 60, 15, 70 }, 0)),
                                                    ("HubPistol at its template's price " + Hub.Three(gun), pistol, Rule(gun, 0)) })
            {
                var body = go.GetComponent<VirtualRigidbody>();
                Currencies total = default;
                try
                {
                    Hub.Invoke(rec, "UpdateItems", new List<VirtualRigidbody[]> { new[] { body } });
                    total = (Currencies)Hub.F(rec, "_total");
                }
                catch (Exception e) { R.Log("the RecyclR's scan: " + e.GetType().Name + ": " + e.Message); }
                R.Check($"the RecyclR pays the game's rule for {what}: {Hub.Three(want)}",
                        total.Meat == want[0] && total.Mustard == want[1] && total.Metal == want[2], $"{total.Meat}, {total.Mustard}, {total.Metal}");
                var mine = (int[])Hub.Call("HubMath", "Recycle", go == pistol ? gun[0] : 60, go == pistol ? gun[1] : 15, go == pistol ? gun[2] : 70, eff,
                                           Enumerable.Repeat(roundPrice, go == mag ? loaded : 0).ToList());
                R.Check($"TubeKit's recycle line for authors works out the same for {what}", mine.SequenceEqual(want), Hub.Three(mine));
            }
            // and the chute pays it into the player's resources, through the game's own recycle
            Hub.Wallet(0, 0, 0);
            Hub.Invoke(rec, "UpdateItems", new List<VirtualRigidbody[]> { new[] { mag.GetComponent<VirtualRigidbody>() } });
            var expect = Rule(new[] { 60, 15, 70 }, loaded);
            rec.DoRecycle();
            yield return R.WaitGame(0.3f);
            var got = Hub.Wallet();
            R.Check("recycled in the Hub's VendO, the player's resources go up by that much", got.SequenceEqual(expect) && mag == null, $"{Hub.Three(got)}, the magazine {(mag == null ? "gone" : "still there")}");
            foreach (var g in new[] { mag, empty, pistol }) if (g != null) UnityEngine.Object.Destroy(g);
        }

        static Vector3 Place()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            return (head != null ? head.position : Vector3.up * 1.6f) + fwd * 0.8f + Vector3.down * 0.4f;
        }
    }
}
