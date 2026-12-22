// Suite "docs-hub": the Rail Kit's Magazine for sale (gun-hub-facility.md).
//   magazine_page   the VendO's page of the Magazine with its price, 40 Meat, 10 Mustard, and 25 Metal, and its text
// A fresh profile's Hub has no VendO to buy from, so it runs in the Indoor Range with the range's VendO charging as the
// Hub's does (its sandbox mode off and its Hub mode on, as the game sets them from the Hub's game mode), the way the hub
// test mod proves the price (tests\hub\mod). The player has 500 of each resource, so the price shows as affordable.
// Needs [Saves] ModItemsInVault on (shots.py passes tests\docs\shotmod\config). Left out of a release build.
using System;
using System.Collections;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.VendOS.ItemSpawner;
using TMPro;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsHub
    {
        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the save folder", 600f);
            yield return run.WaitForHub();
            string why = Docs.SafeFolder(run);
            if (!run.Check("the game's data folder is the runner's private one: the resources may change", why == null, why ?? "")) yield break;
            bool selling = Docs.Static("HubBackend", "Selling") is bool b && b;
            if (!run.Check("TubeKit sells mod items in the Hub", selling,
                           "it does only with [Saves] ModItemsInVault = true in retubed.tubekit.cfg: run the suite with --config tests\\docs\\shotmod\\config")) yield break;

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            run.Stage("the Magazine's page with its price", 120f);
            var s = Docs.RangeSpawner();
            var mag = Docs.Def("Magazine");
            if (!run.Check("the range has a VendO, and the Rail Kit's Magazine is an item of the game", s != null && mag != null, $"VendO {s != null}, Magazine {mag != null}")) yield break;
            var v = s.VendOS;
            var mode = Docs.Mode(v, false, true);
            // the screen as the Hub's VendO shows it: no "Sandbox Mode Enabled" notice, the player's resources shown (the
            // game sets both from the scene's mode when the VendO starts, so they are set here as it would)
            var banner = Docs.F(v, "_sandboxMode") as GameObject;
            var wallet = Docs.F(v, "_resourcesContainer") as GameObject;
            bool bannerWas = banner != null && banner.activeSelf, walletWas = wallet != null && wallet.activeSelf;
            if (banner != null) banner.SetActive(false);
            if (wallet != null) wallet.SetActive(true);
            // and the item spawner's own notice of sandbox mode, a panel with that text
            var notices = v.GetComponentsInChildren<TMP_Text>(false).Where(t => t.text.Contains("Sandbox Mode")).Select(t => t.transform.parent.gameObject).Distinct().ToList();
            foreach (var n in notices) n.SetActive(false);
            var c = EconomyManager.GetCurrencies();
            var purse = new[] { c.Meat, c.Mustard, c.Metal };
            Wallet(500, 500, 500);
            try
            {
                Docs.Set(s, "_lastExperience", -1);
                Docs.Set(s, "_lastLevel", -1);
                Docs.Invoke(s, "UpdateLevelUpRewards", false);
            }
            catch (Exception e) { run.Log("the level's rewards: " + (e.InnerException ?? e).Message); }
            yield return null;
            var sp = Docs.Spawner(mag);
            run.Check("the VendO, charging as the Hub's, lists the Magazine and sells it (unlock level 1)", sp != null && s.ShouldItemBeVisible(sp) && s.ShouldItemBeAccessible(sp),
                      sp == null ? "no VendO entry" : $"listed {s.ShouldItemBeVisible(sp)}, sold {s.ShouldItemBeAccessible(sp)}");

            ItemItemSpawnerPage page = null;
            string how = null;
            yield return Docs.OpenItemPage(s, mag, (p, w) => { page = p; how = w; });
            var price = page != null ? Docs.F(page, "_itemPrice") as ItemPrice : null;
            if (run.Check("the VendO opens the Magazine's page with its price row", page != null && price != null, how))
            {
                yield return new WaitForSecondsRealtime(0.5f);
                var texts = new[] { "_meatText", "_mustardText", "_metalText" }.Select(n => Docs.F(price, n) as TMP_Text).ToArray();
                var shown = texts.Select(t => t != null && t.isActiveAndEnabled ? t.text : "hidden").ToArray();
                run.Check("the page says 40 Meat, 10 Mustard, and 25 Metal", shown.SequenceEqual(new[] { "40", "10", "25" }), string.Join(", ", shown));
                string text = Docs.Text(page, "_description");
                run.Check("the page shows the Magazine's text", text != null && text.StartsWith("Seventeen rounds"), text ?? "none");
                foreach (var n in v.GetComponentsInChildren<TMP_Text>(false).Where(t => t.text.Contains("Sandbox Mode")).Select(t => t.transform.parent.gameObject).Distinct().ToList())
                {
                    n.SetActive(false);
                    if (!notices.Contains(n)) notices.Add(n);
                }
                yield return null;
                var still = v.GetComponentsInChildren<TMP_Text>(false).Where(t => t.isActiveAndEnabled && t.text.Contains("Sandbox Mode")).Select(t => t.name).ToList();
                run.Check("the screen shows no sandbox notice, as the Hub's VendO", still.Count == 0,
                          still.Count == 0 ? $"{notices.Count} notice(s) and the mode's banner hidden for the picture" : "still shown: " + string.Join(", ", still));
                yield return Docs.VendoPicture(run, "magazine_page", v);
                foreach (var t in texts.Where(t => t != null && t.isActiveAndEnabled))
                {
                    int px = run.PixelsIn(t);
                    run.Check($"the picture shows the price {t.text}", px > 20, $"{px} pixels stand out");
                }
            }
            Docs.Mode(v, mode.sandbox, mode.hub);
            if (banner != null) banner.SetActive(bannerWas);
            foreach (var n in notices) if (n != null) n.SetActive(true);
            if (wallet != null) wallet.SetActive(walletWas);
            Wallet(purse[0], purse[1], purse[2]);
            try { v.NavigateHome(); } catch (Exception) { }
        }

        static void Wallet(int meat, int mustard, int metal)
        {
            EconomyManager.SubtractCurrency(EconomyManager.GetCurrencies());
            EconomyManager.AddCurrency(new Currencies { Meat = meat, Mustard = mustard, Metal = metal });
        }
    }
}
