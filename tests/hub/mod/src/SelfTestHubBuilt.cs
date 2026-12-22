// Props and attachments (built items) in the Hub and the Facility. This file is left out of a release build.
//
// The stages the suite "hub" runs for them (HubBuilt), in the Indoor Range with its VendO made to charge as the Hub's:
//   off       with the switch off, HubCrate has no price and no loot entry: a built item stays sandbox only
//   price     with it on: HubCrate costs 40, 10, 25 and HubRail 30, 0, 20 (its mustard left out is 0), both RecyclR
//             flags off, and each has a loot entry of incidence 0 at a level no loot pattern reaches. HubBox, with no hub
//             part, has neither
//   unlock    HubCrate is listed from level 3, HubRail (unlock level 1) at every level
//   buy       through the game's own buy dialog (SpawnModal): with 10 of each resource its Buy button is off for
//             HubCrate, with 400 it is on, and the buy charges exactly the price. HubRail charges no Mustard. Each bought
//             item has its save component, switched off, naming its content ID, and is drawn (counted on pictures). Each
//             item page shows the price
//   recycle   by the game's RecyclR at the profile's efficiency: HubCrate alone, HubRail on a game M4A1, HubRail on the
//             mod's HubCarbine (each object's share cut down on its own), HubBox for nothing, a HubCrate a mod built in
//             its own code (no save component: TubeKit's guard counts it among the not-recyclable and destroys it), and a
//             code-built HubRail on an M4A1. Nothing is left in the chute, and the resources go up by exactly the rule
//   pictures  the VendO pictures of HubPistol (the known gray card), HubCrate, and HubRail are drawn items, not the plain
//             card: counted against the plain card TubeKit's own composer makes from an empty picture. The item page
//             shows the drawn picture
//
// The pair "hub-built" and "hub-built-restart", saving stage 3, run only as steps of tests\saves\run_pair.py with
// tests\hub\mod\config (mod items in saves on from the start: the Hub restores the player at its start):
//   hub-built          in the Indoor Range: a game M4A1 with HubRail on its rail in the right hand, HubCrate in the left,
//                      and a second HubRail in a pocket. The player's save names no mod ID and its full form names both.
//                      A level change to the Hub keeping the player: everything is back where it was, the rail on its
//                      rail. The Hub's own write of the player: the game's file names no mod ID, TubeKit's file beside it
//                      names the crate and the rail
//   hub-built-restart  the game started again on that save folder: the Hub's own start put it all back
// run_pair.py then starts the same folder without TubeKit (the plain check), which must load with no error.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using Footlong.VendOS.RecyclR;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.UI;

namespace TubeKitHubTest
{
    internal static class HubBuilt
    {
        static SelfTestRun R;
        internal const int OutOfLootLevel = int.MaxValue;

        // ------------------------------------------------------------------------------------------------ off
        internal static IEnumerator Off(SelfTestRun run)
        {
            R = run;
            var crate = Hub.Def("HubCrate");
            R.Check("with the switch off, HubCrate (a prop) is listed with no price and no loot entry: sandbox only",
                    crate != null && Hub.Price(crate) == null && !crate.HasProperty<ItemLootDef>(),
                    crate == null ? "not listed" : $"price {Hub.Three(Hub.Price(crate))}, loot entry {crate.HasProperty<ItemLootDef>()}");
            yield break;
        }

        // ------------------------------------------------------------------------------------------------ price
        internal static IEnumerator Prices(SelfTestRun run)
        {
            R = run;
            R.Stage("the price of props and attachments", 60f);
            yield return null;
            void Is(string id, int[] want, string why)
            {
                var d = Hub.Def(id);
                var got = Hub.Price(d);
                bool flags = d != null && d.TryGetProperty<ItemVendableDef>(out var vd) && vd != null && !vd.IgnoresRecyclerEfficiency && !vd.UseRandomMultiplier;
                var loot = d != null && d.TryGetProperty<ItemLootDef>(out var l) ? l : null;
                R.Check($"{id} costs {Hub.Three(want)} ({why}), the RecyclR's flags off, and it stays out of the game's loot",
                        got != null && got.SequenceEqual(want) && flags && loot != null && loot.Incidence == 0f && loot.ItemLevel == OutOfLootLevel && !loot.Treasure,
                        $"{Hub.Three(got)}, flags off {flags}, loot {(loot == null ? "none" : $"incidence {loot.Incidence} level {loot.ItemLevel}")}");
            }
            Is("HubCrate", new[] { 40, 10, 25 }, "a prop's own price");
            Is("HubRail", new[] { 30, 0, 20 }, "an attachment's, its mustard left out is 0");
            var box = Hub.Def("HubBox");
            R.Check("HubBox, a prop with no hub part, has no price and no loot entry", box != null && Hub.Price(box) == null && !box.HasProperty<ItemLootDef>(),
                    box == null ? "not listed" : $"price {Hub.Three(Hub.Price(box))}");
        }

        // ------------------------------------------------------------------------------------------------ unlock
        internal static IEnumerator Unlock(SelfTestRun run, ItemSpawner s)
        {
            R = run;
            R.Stage("the level unlock of props and attachments", 60f);
            var crate = Hub.Spawner(Hub.Def("HubCrate"));
            var rail = Hub.Spawner(Hub.Def("HubRail"));
            var box = Hub.Spawner(Hub.Def("HubBox"));
            if (!R.Check("HubCrate, HubRail, and HubBox are listed in the tables", crate != null && rail != null && box != null)) yield break;
            foreach (var (level, crateListed) in new[] { (1, false), (2, false), (3, true), (6, true) })
            {
                Hub.SetLevel(level);
                Hub.Rewards(s);
                yield return null;
                bool c = s.ShouldItemBeVisible(crate) && s.ShouldItemBeAccessible(crate);
                bool r = s.ShouldItemBeVisible(rail) && s.ShouldItemBeAccessible(rail);
                bool b = s.ShouldItemBeVisible(box);
                R.Check($"the Hub's VendO at level {level}: HubCrate {(crateListed ? "listed and sold" : "not listed")}, HubRail listed, HubBox not",
                        c == crateListed && r && !b, $"HubCrate {c}, HubRail {r}, HubBox {b}");
            }
        }

        // ------------------------------------------------------------------------------------------------ buy
        internal static IEnumerator Buy(SelfTestRun run, ItemSpawner s)
        {
            R = run;
            R.Stage("buying props and attachments in the Hub's VendO", 240f);
            Hub.SetLevel(6);
            Hub.Rewards(s);
            var modal = s.SpawnModal;
            if (!R.Check("the VendO has its buy dialog", modal != null)) yield break;
            foreach (var (id, price) in new[] { ("HubCrate", new[] { 40, 10, 25 }), ("HubRail", new[] { 30, 0, 20 }) })
            {
                var def = Hub.Def(id);
                // too little of each resource: the game's own dialog turns its Buy button off
                Hub.Wallet(10, 10, 10);
                bool poor = true;
                try { modal.SetItem(def, Hub.Spawner(def), 1); poor = BuyButton(modal); }
                catch (Exception e) { R.Log("the buy dialog: " + e.GetType().Name + ": " + e.Message); }
                R.Check($"{id}: with 10 of each resource the game's buy dialog will not sell it", !poor, "Buy button " + (poor ? "on" : "off"));
                try { modal.Cancel(); } catch (Exception) { }
                // enough: on, and the buy charges the price
                Hub.Wallet(400, 400, 400);
                bool rich = false;
                try { modal.SetItem(def, Hub.Spawner(def), 1); rich = BuyButton(modal); }
                catch (Exception e) { R.Log("the buy dialog: " + e.GetType().Name + ": " + e.Message); }
                R.Check($"{id}: with 400 of each resource its Buy button is on", rich, "Buy button " + (rich ? "on" : "off"));
                var before = Hub.Wallet();
                var had = new HashSet<GameObject>(Hub.OfItem(def.RefId.RefId));
                try { modal.DoSpawn(); } catch (Exception e) { R.Log("the buy: " + e.GetType().Name + ": " + e.Message); }
                GameObject made = null;
                float t0 = Time.realtimeSinceStartup;
                while (made == null && Time.realtimeSinceStartup - t0 < 60f)
                {
                    made = Hub.OfItem(def.RefId.RefId).FirstOrDefault(g => !had.Contains(g));
                    if (made == null) yield return null;
                }
                yield return null;
                var after = Hub.Wallet();
                R.Check($"{id} bought through the game's buy dialog", made != null, made != null ? made.name : "nothing came in 60 s");
                R.Check($"{id}: the price is charged, {Hub.Three(price)}", before[0] - after[0] == price[0] && before[1] - after[1] == price[1] && before[2] - after[2] == price[2],
                        $"{Hub.Three(before)} to {Hub.Three(after)}");
                var sor = made != null ? made.GetComponent<SerializableObjectRoot>() : null;
                R.Check($"{id}: the bought item has its save component, switched off, naming its content ID",
                        sor != null && !sor.enabled && sor.ItemDef.RefId == def.RefId.RefId, sor == null ? "none" : sor.ItemDef.RefId + (sor.enabled ? ", on" : ", off"));
                if (made != null)
                {
                    int n = -1, total = 0;
                    string d = "";
                    yield return Hub.Drawn(R, "bought_" + id, made, (a, b, x) => { n = a; total = b; d = x; });
                    R.Check($"{id}: the bought item is drawn", n > 40, $"{n} of {total} pixels; {d}");
                    UnityEngine.Object.Destroy(made);
                }
                yield return R.WaitGame(0.3f);
            }
            yield return PageOf(s, "HubCrate", new[] { "40", "10", "25" });
            yield return PageOf(s, "HubRail", new[] { "30", "0", "20" });
        }

        static bool BuyButton(SpawnModal modal)
        {
            var pr = Hub.F(modal, "_playerResources");
            var b = pr != null ? Hub.F(pr, "_buyButton") as Button : null;
            return b != null && b.interactable;
        }

        static IEnumerator PageOf(ItemSpawner s, string id, string[] want)
        {
            var def = Hub.Def(id);
            ItemItemSpawnerPage page = null;
            string how = null;
            yield return Hub.OpenItemPage(R, s, def, (p, w) => { page = p; how = w; });
            var price = page != null ? Hub.F(page, "_itemPrice") as ItemPrice : null;
            if (!R.Check(id + ": the VendO opens its page with its price row", page != null && price != null, how)) yield break;
            var texts = new[] { "_meatText", "_mustardText", "_metalText" }.Select(n => Hub.F(price, n) as TMP_Text).ToArray();
            yield return Hub.ScreenPicture(R, "page_" + id, page.transform as RectTransform);
            for (int i = 0; i < 3; i++)
            {
                var t = texts[i];
                bool shown = t != null && t.isActiveAndEnabled;
                string res = new[] { "Meat", "Mustard", "Metal" }[i];
                if (want[i] == "0") { R.Check($"{id}: the page leaves out the {res} it does not charge", !shown, shown ? t.text : "hidden"); continue; }
                R.Check($"{id}: the page says {want[i]} for the {res}", shown && t.text == want[i], shown ? t.text : "hidden");
                int px = shown ? R.PixelsIn(t) : -1;
                R.Check($"{id}: the picture shows the {res} price", px > 20, $"{px} pixels stand out");
            }
        }

        // ------------------------------------------------------------------------------------------------ the RecyclR
        static RecyclR rec;
        static float eff;

        /// <summary>the game's rule on one object: its price and its unfired rounds' prices, times the efficiency (TubeKit's HubMath)</summary>
        static int[] Share(GameObject go)
        {
            var root = go != null ? go.GetComponent<SerializableObjectRoot>() : null;
            ItemDef def = null;
            if (root == null || !root.ItemDef.TryGetAsset(out def)) return new[] { 0, 0, 0 };
            var p = Hub.Price(def);
            if (p == null) return new[] { 0, 0, 0 };
            var rounds = new List<int[]>();
            foreach (var l in go.GetComponentsInChildren<ILoadable>())
                foreach (var r in l?.GetLoadedRounds() ?? new RoundData[0])
                    if (r != null && !r.fired && r.def != null && Hub.Price(r.def) is int[] rp) rounds.Add(rp);
            return (int[])Hub.Call("HubMath", "Recycle", p[0], p[1], p[2], eff, rounds);
        }

        static int[] Sum(params int[][] parts) => new[] { parts.Sum(x => x[0]), parts.Sum(x => x[1]), parts.Sum(x => x[2]) };

        static string Text(string field) => (Hub.F(rec, field) as TMP_Text)?.text ?? "";

        /// <summary>the RecyclR's scan of one group of bodies, as its chute sensor hands it over</summary>
        static Currencies Scan(params GameObject[] group)
        {
            var bodies = group.Where(g => g != null).Select(g => g.GetComponent<VirtualRigidbody>()).Where(b => b != null).ToArray();
            Hub.Invoke(rec, "UpdateItems", new List<VirtualRigidbody[]> { bodies });
            return (Currencies)Hub.F(rec, "_total");
        }

        static bool Mount(GameObject gun, GameObject attachment) => Carry.Mount(gun, attachment);

        static Vector3 Spot(float side) => Place() + Vector3.right * side;

        static Vector3 Place()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            return (head != null ? head.position : Vector3.up * 1.6f) + fwd * 0.8f + Vector3.down * 0.4f;
        }

        internal static IEnumerator Recycle(SelfTestRun run, ItemSpawner s)
        {
            R = run;
            R.Stage("the RecyclR with props and attachments", 300f);
            rec = UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.VendOS == s.VendOS)
                  ?? UnityEngine.Object.FindObjectsByType<RecyclR>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault();
            if (!R.Check("the range's VendO has a RecyclR", rec != null)) yield break;
            try
            {
                var up = Hub.Invoke(Hub.F(rec, "_recyclerEfficiencyUpgrade"), "GetAsset") as BaseUpgradeDef;
                eff = up.GetValue(FlagManager.GetFlagValue(up.Flag));
            }
            catch (Exception e) { R.Log("efficiency: " + e.Message); eff = 0.135f; }
            var guard = Hub.Static("RecycleStrays", "Status") as Feature;
            R.Check("TubeKit's RecyclR guard is on", guard != null && guard.IsAvailable, guard == null ? "missing" : guard.State + " " + guard.Reason);

            // HubCrate alone
            GameObject crate = null;
            yield return R.Spawn(Hub.Id("HubCrate"), Spot(0f), g => crate = g);
            yield return R.WaitGame(0.3f);
            if (R.Check("HubCrate spawned, with its save component", crate != null && crate.GetComponent<SerializableObjectRoot>() != null))
            {
                var want = Share(crate);
                Hub.Wallet(0, 0, 0);
                var got = Scan(crate);
                R.Check($"the RecyclR pays the game's rule for HubCrate alone: {Hub.Three(want)}", got.Meat == want[0] && got.Mustard == want[1] && got.Metal == want[2] && want.Sum() > 0,
                        $"{got.Meat}, {got.Mustard}, {got.Metal}; the screen: {Text("_contentsText").Replace("\n", " / ")}");
                rec.DoRecycle();
                yield return R.WaitGame(0.3f);
                R.Check("recycled: HubCrate is gone and the player's resources went up by that much", crate == null && Hub.Wallet().SequenceEqual(want), $"{Hub.Three(Hub.Wallet())}, the crate {(crate == null ? "gone" : "still there")}");
            }

            // HubRail on a game gun, and on the mod's gun
            foreach (var gunId in new[] { Hub.Base + "M4A1", Hub.Id("HubCarbine") })
            {
                GameObject gun = null, rail = null;
                yield return R.Spawn(gunId, Spot(0.3f), g => gun = g);
                yield return R.Spawn(Hub.Id("HubRail"), Spot(-0.3f), g => rail = g);
                yield return R.WaitGame(0.3f);
                bool on = Mount(gun, rail);
                yield return R.WaitGame(0.3f);
                string what = "HubRail on " + Hub.Tail(gunId);
                if (!R.Check(what + ": mounted", on, $"gun {gun != null}, rail {rail != null}")) { foreach (var g in new[] { gun, rail }) if (g != null) UnityEngine.Object.Destroy(g); continue; }
                var want = Sum(Share(gun), Share(rail));
                Hub.Wallet(0, 0, 0);
                var got = Scan(gun, rail);
                string screen = Text("_contentsText");
                R.Check($"{what}: the RecyclR pays each object's share by the game's rule, {Hub.Three(Share(gun))} and {Hub.Three(Share(rail))}",
                        got.Meat == want[0] && got.Mustard == want[1] && got.Metal == want[2] && Share(rail).Sum() > 0 && screen.Contains("Hub test rail block"),
                        $"{got.Meat}, {got.Mustard}, {got.Metal}; the screen: {screen.Replace("\n", " / ")}");
                rec.DoRecycle();
                yield return R.WaitGame(0.3f);
                R.Check($"{what}: recycled, both are gone, nothing is left in the chute, and the resources went up by the sum",
                        gun == null && rail == null && Hub.Wallet().SequenceEqual(want), $"{Hub.Three(Hub.Wallet())}, gun {(gun == null ? "gone" : "there")}, rail {(rail == null ? "gone" : "there")}");
            }

            // HubBox: no price, taken for nothing
            GameObject box = null;
            yield return R.Spawn(Hub.Id("HubBox"), Spot(0f), g => box = g);
            yield return R.WaitGame(0.3f);
            if (box != null)
            {
                Hub.Wallet(0, 0, 0);
                var got = Scan(box);
                string screen = Text("_contentsText"), button = Text("_recycleText");
                R.Check("HubBox, with no price, is not recyclable by the game's own words and pays nothing",
                        got.Meat == 0 && got.Mustard == 0 && got.Metal == 0 && screen.Contains("1 items not recyclable.") && button == "Recycle [1] Items",
                        $"{got.Meat}, {got.Mustard}, {got.Metal}; {button}; the screen: {screen.Replace("\n", " / ")}");
                rec.DoRecycle();
                yield return R.WaitGame(0.3f);
                R.Check("HubBox is destroyed for nothing, as the game's unpriced items are", box == null && Hub.Wallet().Sum() == 0, $"{Hub.Three(Hub.Wallet())}, the box {(box == null ? "gone" : "still there")}");
            }
            else R.Check("HubBox spawned", false);

            // a HubCrate a mod built in its own code: no save component, so the game cannot read it
            var pkg = HubTestMod.I.Package;
            var stray = Hub.Mod.Items.Build(pkg.Item("HubCrate"), Spot(0f), Quaternion.identity);
            yield return R.WaitGame(0.3f);
            if (R.Check("a HubCrate built in the mod's own code, with no save component", stray?.Root != null && stray.Root.GetComponent<SerializableObjectRoot>() == null))
            {
                int d0 = (int)Hub.Static("RecycleStrays", "Destroyed");
                Hub.Wallet(0, 0, 0);
                var got = Scan(stray.Root);
                string screen = Text("_contentsText"), button = Text("_recycleText");
                bool live = (Hub.F(rec, "_recycleButton") as Button)?.interactable == true;
                R.Check("the RecyclR counts it among the not-recyclable items, in the game's own words, with its Recycle button on",
                        got.Meat == 0 && got.Mustard == 0 && got.Metal == 0 && screen.Contains("1 items not recyclable.") && screen.Contains("Non-recyclable items will be destroyed!")
                        && button == "Recycle [1] Items" && live && (int)Hub.Static("RecycleStrays", "LastSeen") == 1,
                        $"{button}, button {(live ? "on" : "off")}; the screen: {screen.Replace("\n", " / ")}");
                var root = stray.Root;
                rec.DoRecycle();
                yield return R.WaitGame(0.3f);
                R.Check("it is destroyed for nothing: no mod item is left in the chute", root == null && Hub.Wallet().Sum() == 0 && (int)Hub.Static("RecycleStrays", "Destroyed") == d0 + 1,
                        $"{Hub.Three(Hub.Wallet())}, the crate {(root == null ? "gone" : "still there")}");
            }

            // a code-built HubRail on a game gun: the gun pays, the rail goes with it for nothing
            GameObject m4 = null;
            yield return R.Spawn(Hub.Base + "M4A1", Spot(0.3f), g => m4 = g);
            var strayRail = Hub.Mod.Items.Build(pkg.Item("HubRail"), Spot(-0.3f), Quaternion.identity);
            yield return R.WaitGame(0.3f);
            bool mounted = Mount(m4, strayRail?.Root);
            yield return R.WaitGame(0.3f);
            if (R.Check("a code-built HubRail mounted on an M4A1", mounted))
            {
                var want = Share(m4);
                Hub.Wallet(0, 0, 0);
                var got = Scan(m4, strayRail.Root);
                string screen = Text("_contentsText");
                R.Check("the RecyclR pays the gun's share and counts the rail among the not-recyclable items",
                        got.Meat == want[0] && got.Mustard == want[1] && got.Metal == want[2] && screen.Contains("1 items not recyclable."),
                        $"{got.Meat}, {got.Mustard}, {got.Metal}; the screen: {screen.Replace("\n", " / ")}");
                var railGo = strayRail.Root;
                rec.DoRecycle();
                yield return R.WaitGame(0.3f);
                R.Check("recycled: the gun and the rail are both gone, and the resources went up by the gun's share",
                        m4 == null && railGo == null && Hub.Wallet().SequenceEqual(want), $"{Hub.Three(Hub.Wallet())}, gun {(m4 == null ? "gone" : "there")}, rail {(railGo == null ? "gone" : "there")}");
            }
            else
            {
                if (m4 != null) UnityEngine.Object.Destroy(m4);
                strayRail?.Destroy();
            }
        }

        // ------------------------------------------------------------------------------------------------ VendO pictures
        /// <summary>
        /// the drawn VendO pictures of HubPistol, HubCrate, and HubRail: each item's page opened (the first showing draws
        /// it), then the kept PNG compared with the plain card TubeKit's own composer makes from an empty picture
        /// </summary>
        internal static IEnumerator Pictures(SelfTestRun run, ItemSpawner s)
        {
            R = run;
            R.Stage("the VendO pictures", 300f);
            int w = (int)Hub.Static("VendoMath", "IconW"), h = (int)Hub.Static("VendoMath", "IconH");
            var args = new object[] { new byte[w * h * 4], w, h, null };
            var card = (byte[])Hub.T("VendoMath").GetMethod("Compose", Hub.Any).Invoke(null, args);
            foreach (var id in new[] { "HubPistol", "HubCrate", "HubRail" })
            {
                var item = Hub.Mod.Vendo.Items.FirstOrDefault(i => i.ContentId == Hub.Id(id));
                if (!R.Check(id + " is a VendO item of the mod", item != null)) continue;
                ItemItemSpawnerPage page = null;
                string how = null;
                yield return Hub.OpenItemPage(R, s, Hub.Def(id), (p, x) => { page = p; how = x; });
                float t0 = Time.realtimeSinceStartup;
                while (item.Icon == null && Time.realtimeSinceStartup - t0 < 60f) yield return null;
                yield return R.WaitGame(0.5f);
                string path = null;
                try { path = (string)Hub.Call("VendoIcons", "CachePath", Hub.Call("VendoBackend", "StateOf", item), item.Definition.Icon); }
                catch (Exception e) { R.Log("the picture's file: " + (e.InnerException ?? e).Message); }
                int differ = -1;
                if (path != null && File.Exists(path))
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    try
                    {
                        if (ImageConversion.LoadImage(tex, File.ReadAllBytes(path), false) && tex.width == w && tex.height == h)
                        {
                            var px = tex.GetPixels32();
                            differ = 0;
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++)
                                {
                                    var a = px[y * w + x];
                                    int k = (y * w + x) * 4;
                                    if (System.Math.Abs(a.r - card[k]) + System.Math.Abs(a.g - card[k + 1]) + System.Math.Abs(a.b - card[k + 2]) > 24) differ++;
                                }
                            File.WriteAllBytes(Path.Combine(R.OutputFolder, R.Suite + "_vendo_picture_" + id + ".png"), tex.EncodeToPNG());
                        }
                    }
                    catch (Exception e) { R.Log("reading the picture: " + e.Message); }
                    UnityEngine.Object.Destroy(tex);
                }
                R.Check($"{id}: its VendO picture shows the item, not a plain gray card", differ > 5000,
                        $"{differ} of {w * h} pixels differ from the plain card; {item.IconState}; {path ?? "no file"}");
                var img = page != null ? Hub.F(page, "_image") as Image : null;
                R.Check($"{id}: its item page shows that picture", img != null && item.Icon != null && img.sprite == item.Icon,
                        img == null ? "no page image; " + how : $"page sprite {(img.sprite != null ? img.sprite.name : "none")}, the item's {(item.Icon != null ? item.Icon.name : "none")}");
                if (page != null) yield return Hub.ScreenPicture(R, "page_picture_" + id, page.transform as RectTransform);
            }
        }
    }

    // ================================================================================================ hub-built, the pair
    internal static class BuiltSuite
    {
        static SelfTestRun R;
        static string ExpectedFile => Path.Combine(RecompPaths.PersistentDataPath, "TubeKitTests", "hub_built_expected.json");

        static IEnumerator Begin(SelfTestRun run, Action<bool> done)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = Hub.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? "");
            bool on = (bool)Hub.Static("HubBackend", "Selling") && (Hub.Static("SaveProfiles", "Status") as Feature)?.IsAvailable == true;
            run.Check("mod items in saves are on from the start (the pair's config), the player's part with them", on, "Selling " + Hub.Static("HubBackend", "Selling"));
            done(why == null && on);
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            yield return run.LoadLevel(Hub.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);

            List<string> expected = null;
            yield return run.Guard("setup", Setup(e => expected = e));
            if (expected == null) yield break;
            yield return run.Guard("the game's part", GamePart());
            yield return run.Guard("level change", LevelChange(expected));
            yield return run.Guard("profile", Profile());
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ExpectedFile));
                File.WriteAllText(ExpectedFile, JsonConvert.SerializeObject(Carry.Possessions(), Formatting.Indented));
            }
            catch (Exception e) { run.Log("writing what the restart expects: " + e.Message); }
            run.Log("hub-built: the player ends with " + string.Join(" | ", Carry.Possessions()));
        }

        static IEnumerator Setup(Action<List<string>> done)
        {
            R.Stage("the setup", 300f);
            var player = Singleton<Player>.I;
            var place = Carry.Front(0.8f);
            GameObject gun = null, rail = null, crate = null, pocketRail = null;
            yield return R.Spawn(Hub.Base + "M4A1", place, g => gun = g);
            yield return R.Spawn(Hub.Id("HubRail"), place + Vector3.right * 0.3f, g => rail = g);
            yield return R.Spawn(Hub.Id("HubCrate"), place + Vector3.left * 0.3f, g => crate = g);
            yield return R.Spawn(Hub.Id("HubRail"), place + Vector3.up * 0.3f, g => pocketRail = g);
            yield return R.WaitGame(0.5f);
            bool mounted = Carry.Mount(gun, rail);
            yield return R.WaitGame(0.3f);
            R.Check("setup: HubRail on the M4A1's rail", mounted, $"gun {gun != null}, rail {rail != null}");
            bool right = Carry.Grab(player.RightInteractionHand, gun), left = Carry.Grab(player.LeftInteractionHand, crate);
            yield return R.WaitGame(0.3f);
            R.Check("setup: the M4A1 in the right hand and HubCrate in the left", right && left, $"right {right}, left {left}");
            string where = Carry.StoreAnywhere(pocketRail);
            yield return R.WaitGame(0.5f);
            R.Check("setup: the second HubRail in a pocket", where != null, where ?? "no pocket took it");
            var have = Carry.Possessions();
            R.Log("hub-built: the setup is " + string.Join(" | ", have));
            bool all = have.Contains("right hand: M4A1 with HubRail") && have.Contains("left hand: HubCrate") && have.Any(l => l.StartsWith("pocket ") && l.EndsWith(": HubRail"));
            R.Check("setup: the player has it all", all, string.Join(" | ", have));
            done(all ? have : null);
        }

        static IEnumerator GamePart()
        {
            R.Stage("the game's part of the player's save", 60f);
            var now = Singleton<Player>.I.SaveState(false);
            string a = now != null ? JsonConvert.SerializeObject(now) : null;
            R.Check("the player's save names no mod ID", a != null && Carry.ModIds(a).Count == 0, a == null ? "no save" : string.Join(", ", Carry.ModIds(a)));
            var twin = Carry.TwinOf(now);
            var named = Carry.ModIds(twin != null ? JsonConvert.SerializeObject(twin) : null);
            R.Check("its full form names HubRail and HubCrate", named.Contains(Hub.Id("HubRail")) && named.Contains(Hub.Id("HubCrate")),
                    twin == null ? "no full form" : string.Join(", ", named));
            yield break;
        }

        static IEnumerator LevelChange(List<string> expected)
        {
            R.Stage("a level change that keeps the player", 400f);
            string error = null;
            try { FLSceneManager.SceneTransitionAsync(CommonSceneDefs.Hub, SceneTransitionPlayerState.Keep, true); }
            catch (Exception e) { error = e.ToString(); }
            yield return R.WaitGame(2f, 10f);
            yield return R.WaitForHub(300f);
            yield return R.WaitGame(1f);
            var have = Carry.Possessions();
            R.Check("the level change to the Hub: the M4A1 with HubRail on its rail, HubCrate, and the pocket's HubRail are back where they were",
                    error == null && have.SequenceEqual(expected), (error ?? "") + $" Now: {string.Join(" | ", have)}. Expected: {string.Join(" | ", expected)}");
        }

        static IEnumerator Profile()
        {
            R.Stage("the Hub's own write of the player", 60f);
            string error = null;
            try
            {
                typeof(HubPlayerStateSaver).GetMethod("SaveHubPlayerState", Hub.Any).Invoke(null, null);
                SaveManager.CurrentProfile.Save(true);
            }
            catch (Exception e) { error = (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message; }
            string rel = "SaveData/Profile" + SaveManager.CurrentProfileIndex + "/footlong.base/PlayerHubState.json.gz";
            string p = Path.Combine(RecompPaths.PersistentDataPath, rel.Replace('/', Path.DirectorySeparatorChar));
            string game = File.Exists(p) ? CompressionUtils.ReadCompressedFile(p) : null;
            R.Check("the Hub writes the player's file, and it names no mod ID", error == null && game != null && Carry.ModIds(game).Count == 0,
                    error ?? (game == null ? "no file " + rel : string.Join(", ", Carry.ModIds(game))));
            var a = new object[] { rel, null };
            var v = Hub.T("SaveProfiles").GetMethod("Applying", Hub.Any).Invoke(null, a) as JObject;
            var named = Carry.ModIds(v?["full"]?.ToString(Formatting.None));
            R.Check("TubeKit's file beside it applies to it and names HubRail and HubCrate", named.Contains(Hub.Id("HubRail")) && named.Contains(Hub.Id("HubCrate")),
                    v == null ? a[1] as string : string.Join(", ", named));
            yield break;
        }

        // ------------------------------------------------------------------------------------------------ the restart
        public static IEnumerator Restart(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            List<string> want = null;
            try { want = JsonConvert.DeserializeObject<List<string>>(File.ReadAllText(ExpectedFile)); } catch (Exception e) { run.Log("what the first run expects: " + e.Message); }
            if (!run.Check("the save folder is the first run's (hub-built), with what it expects", want != null, ExpectedFile)) yield break;
            yield return run.WaitGame(2f);
            run.Stage("the Hub's own start", 120f);
            var have = Carry.Possessions();
            run.Check("the restart: TubeKit put the player's mod items back at the start", (int)Hub.Static("SaveProfiles", "PlayersPutBack") >= 1,
                      "put back " + Hub.Static("SaveProfiles", "PlayersPutBack") + ", last read " + Hub.Static("SaveProfiles", "LastRead"));
            run.Check("the restart: the M4A1 with HubRail on its rail, HubCrate, and the pocket's HubRail are where they were", have.SequenceEqual(want),
                      $"now: {string.Join(" | ", have)}. Expected: {string.Join(" | ", want)}");
            var rail = Hub.OfItem(Hub.Id("HubRail")).FirstOrDefault(g => g.GetComponent<Attachment>()?.AttachedMount != null);
            if (rail != null)
            {
                // where it is: on a mount of the M4A1 the right hand holds, at the hand
                var player = Singleton<Player>.I;
                var att = rail.GetComponent<Attachment>();
                var held = player?.RightInteractionHand?.HoldingInteractable;
                var gun = att.AttachedMount.GetComponentInParent<FirearmBase>()?.gameObject;
                float toHand = player?.RightInteractionHand != null ? Vector3.Distance(rail.transform.position, player.RightInteractionHand.transform.position) : -1f;
                bool inHand = gun != null && held != null && (held.gameObject == gun || gun.transform.IsChildOf(held.transform) || held.transform.IsChildOf(gun.transform.parent ?? gun.transform));
                run.Check("the restart: HubRail is on the rail of the M4A1 in the right hand, at the hand", gun != null && Hub.Tail(Carry.Id(gun)) == "M4A1" && inHand && toHand >= 0f && toHand < 0.6f,
                          $"gun {(gun != null ? Hub.Tail(Carry.Id(gun)) : "none")}, held {(held != null ? held.name : "nothing")}, {toHand:F2} m from the right hand");
                // held, every side of it is inside the player's own colliders, which draw nothing: they and the gun do not
                // count as hiding a side
                int n = -1, total = 0;
                string d = "";
                yield return Hub.Drawn(run, "restart_rail_on_gun", rail, (x, y, z) => { n = x; total = y; d = z; },
                                       clear: new[] { player != null ? player.gameObject : null, gun });
                run.Check("the restart: HubRail on the gun is drawn", n > 40, $"{n} of {total} pixels; {d}");
            }
        }
    }

    // ================================================================================================ what the player carries
    /// <summary>the player's hands and pockets as lines, and the hands' and pockets' own ways to hold and store</summary>
    internal static class Carry
    {
        internal static string Id(GameObject g)
        {
            try { return g != null ? g.GetComponent<SerializableObjectRoot>()?.ItemDef.RefId : null; } catch (Exception) { return null; }
        }

        /// <summary>the object a hand or a pocket holds that is saved as an item: a gun's of a gun and what is on it</summary>
        static GameObject MainOf(Component c)
        {
            if (c == null) return null;
            var go = c.gameObject;
            if (go.GetComponent<SerializableObjectRoot>() != null) return go;
            var comp = go.GetComponent<CompoundRigidbody>();
            if (comp != null && comp.childBodies != null)
            {
                var bodies = comp.childBodies.Where(b => b != null).Select(b => b.gameObject).ToList();
                return bodies.FirstOrDefault(b => b.GetComponent<FirearmBase>() != null) ?? bodies.FirstOrDefault(b => b.GetComponent<SerializableObjectRoot>() != null) ?? go;
            }
            var root = go.GetComponent<Interactable>()?.Root;
            return root != null && root.gameObject != go ? MainOf(root) : go;
        }

        /// <summary>an item as one line: its ID's last part, and for a gun what is mounted on it</summary>
        static string What(GameObject g)
        {
            if (g == null) return "nothing";
            string id = Hub.Tail(Id(g) ?? "(no item)");
            if (g.GetComponent<FirearmBase>() == null) return id;
            var on = UnityEngine.Object.FindObjectsByType<Attachment>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(a => a != null && a.AttachedMount != null && a.AttachedMount.transform.IsChildOf(g.transform))
                .Select(a => Hub.Tail(Id(a.gameObject) ?? a.name)).OrderBy(x => x, StringComparer.Ordinal).ToList();
            return on.Count == 0 ? id : id + " with " + string.Join(", ", on);
        }

        static IEnumerable<KeyValuePair<string, Pocket>> Pockets()
        {
            var p = Singleton<Player>.I;
            if (p == null) yield break;
            List<Pocket> own;
            try { own = p.pockets.AllPockets().Where(x => x != null && !x.virtualPocket).ToList(); } catch (Exception) { own = new List<Pocket>(); }
            int i = 0;
            foreach (var q in own) yield return new KeyValuePair<string, Pocket>("own " + q.name + "#" + i++, q);
            if (p.wearableSlots == null) yield break;
            foreach (var slot in p.wearableSlots.NonCosmeticSlots())
            {
                if (slot == null || !slot.Occupied) continue;
                GameObject worn = null;
                try { worn = slot.Storage.GetObjectToSerialize(); } catch (Exception) { }
                if (worn == null) continue;
                int k = 0;
                foreach (var q in worn.GetComponentsInChildren<Pocket>(true))
                    if (q != null && !q.virtualPocket) yield return new KeyValuePair<string, Pocket>($"worn {slot.slot} {q.name}#{k++}", q);
            }
        }

        /// <summary>what the player has, one sorted line per hand or pocket that holds something</summary>
        internal static List<string> Possessions()
        {
            var lines = new List<string>();
            var p = Singleton<Player>.I;
            if (p == null) return lines;
            foreach (var (name, hand) in new[] { ("left hand", p.LeftInteractionHand), ("right hand", p.RightInteractionHand) })
            {
                var i = hand != null ? hand.HoldingInteractable : null;
                if (i != null) lines.Add(name + ": " + What(MainOf(i)));
            }
            foreach (var kv in Pockets())
                if (kv.Value.Occupied) lines.Add("pocket " + kv.Key + ": " + What(MainOf(kv.Value.GetMainStored())));
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        internal static bool Grab(InteractionHand hand, GameObject g)
        {
            var i = g != null ? g.GetComponent<Interactable>() : null;
            if (hand == null || i == null) return false;
            try { hand.ForceGrab(i); } catch (Exception) { return false; }
            return hand.HoldingInteractable == i || hand.HoldingInteractable == i.Root;
        }

        /// <summary>stores the item in the first pocket of the player's that takes it, as a hand lets go over it. The pocket, or null</summary>
        internal static string StoreAnywhere(GameObject g)
        {
            var s = g != null ? g.GetComponent<Storable>() : null;
            if (s == null) return null;
            foreach (var kv in Pockets())
            {
                var q = kv.Value;
                if (q.Occupied || !q.CanStore(s)) continue;
                try { q.Store(s, false, false, true); } catch (Exception) { continue; }
                if (q.Occupied) return kv.Key;
            }
            return null;
        }

        internal static bool Mount(GameObject gun, GameObject attachment)
        {
            var att = attachment != null ? attachment.GetComponent<Attachment>() : null;
            if (gun == null || att == null) return false;
            foreach (var m in gun.GetComponentsInChildren<AttachmentMount>(true))
                foreach (float pos in new[] { 0.5f, 0.25f, 0.75f, 0.1f, 0.9f })
                {
                    bool on = false;
                    try { on = att.DirectAttach(m, 0, 0, pos, false, 0f); } catch (Exception) { }
                    if (on && att.AttachedMount != null) return true;
                }
            return false;
        }

        internal static Vector3 Front(float along)
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            if (fwd.sqrMagnitude < 0.5f) fwd = Vector3.forward;
            return (head != null ? head.position : Vector3.up * 1.6f) + fwd * along + Vector3.down * 0.4f;
        }

        internal static object TwinOf(object o)
        {
            var a = new object[] { o, null };
            var m = Hub.T("SaveForms").GetMethod("TryTwin", Hub.Any);
            return m != null && (bool)m.Invoke(null, a) ? a[1] : null;
        }

        /// <summary>this mod's content IDs in a text</summary>
        internal static List<string> ModIds(string text)
        {
            if (text == null) return new List<string>();
            string prefix = "extref://" + Hub.Mod.ContentModule + "/";
            return Regex.Matches(text, "extref://[^\"\\\\\\s]+").Cast<Match>().Select(m => m.Value).Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Distinct().ToList();
        }
    }
}
