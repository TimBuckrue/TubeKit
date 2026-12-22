// Suites "hub-chips" and "hub-leak". This file is left out of a release build.
//
// "hub-chips": the chip in a Facility VendO, by the game's own LevelLayoutUtils.VendoSpawner.SpawnAt on a VendO point
// made in the Indoor Range, with a level's own loot table, budget, and VendO spawner (Upper Reach's), and the run's level
// named through TubeKit's test hook (HubBackend.LevelOverride): a desktop self-test cannot start a Facility level and
// call SpawnAt again with a seed of its choosing, so this suite proves the roll by calling it, and "hub-facility" proves
// it in a real run.
//   seeds   for several seeds, SpawnAt with TubeKit's roll off and on: the game's chips hold the same items in the same
//           sockets. With the roll on, one more chip of the game's own item holds exactly the winners HubMath's draws
//           give: HubMag and HubCrate, a prop (stage 1, chance 1) always, HubHalf (every level, 0.5) by its draw, HubPistol
//           and HubRail, an attachment (Offices only) never. In Offices: HubPistol and HubRail, and not HubMag or HubCrate. On the Bridge and outside a run: no draw at all. With the switch
//           off (as test-kit starts): no draw either
//   chip    TubeKit's chip has its save component off: the game's part of a save leaves it out, and TubeKit's full pass
//           keeps it with its mod items and switches it off again. It is drawn in its socket (counted on two pictures)
//   listed  the VendO made to charge as a run's: its item spawner lists HubMag and HubCrate by the chip, below their unlock
//           levels
//   full    every socket taken: the wins go onto the VendO's last game chip, whose save keeps its game items only
//
// "hub-leak", stage 5a, with mod items in saves off as test-kit starts: LootMag has inLoot, so the game's loot can put it
// on a game chip and a player can upload it. A chip that holds it with a game item saves the game item only, and not
// LootMag's template either, and restores with the game item. The profile's uploads with LootMag are written without it,
// and the upload stays in memory for the session. TubeKit writes no file of its own while the switch is off, and keeps the
// upload in its record once the switch is on. Only in the runner's private save folder.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using Footlong.ProcGen;
using Footlong.Serialization;
using Newtonsoft.Json;
using TubeKit;
using UnityEngine;
using ItemSpawner = Footlong.VendOS.ItemSpawner.ItemSpawner;
using VendoSpawner = Footlong.LevelLayoutUtils.VendoSpawner;

namespace TubeKitHubTest
{
    internal static class ChipsSuite
    {
        static SelfTestRun R;
        const string UpperReach = "FLevel_Bunker1_UpperReach", Offices = "FLevel_Bunker2_Offices", Bridge = "FLevel_Bunker6_Bridge";
        static readonly int[] Seeds = { 11, 2024, -77, 123456, 987654321 };

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("loading the Indoor Range", 600f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Hub.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            var level = Level(UpperReach);
            var table = level != null ? level.lootTable.GetAsset() : null;
            // the level's own VendO spawner, else another campaign level's (the same VendO item, by its own layout)
            var spawner = level != null ? SpawnerOf(level.layout) : null;
            foreach (var other in new[] { Offices, "FLevel_Bunker3_Warehouses", "FLevel_Bunker4_Habs", "FLevel_Bunker5_Stilts" })
                if (spawner == null) spawner = SpawnerOf(Level(other)?.layout);
            if (!run.Check("Upper Reach, its loot table, and its VendO spawner are there", level != null && table != null && spawner != null,
                           $"level {level != null}, table {table != null}, spawner {spawner != null}")) yield break;

            // the switch off: no draw, whatever the level
            run.Stage("the switch off", 120f);
            Hub.SetStatic("HubBackend", "LevelOverride", UpperReach);
            int draws0 = (int)Hub.Static("HubBackend", "Draws");
            Spawned off = null;
            yield return Spawn(spawner, table, Seeds[0], s => off = s);
            run.Check("with mod items in saves off, no draw and no chip of TubeKit's", off != null && (int)Hub.Static("HubBackend", "Draws") == draws0 && off.Ours == null,
                      off == null ? "no VendO" : $"{off.Game.Count} game chips");
            off?.Destroy();

            Hub.SwitchOn(run);
            yield return run.Guard("the seeds", Seeds_(spawner, table));
            yield return run.Guard("TubeKit's chip", Ours(spawner, table));
            yield return run.Guard("every socket taken", Full(spawner, table));
            Hub.SetStatic("HubBackend", "LevelOverride", null);
            Hub.SetStatic("HubBackend", "RollOff", false);
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ the level's parts
        internal static FacilityLevel Level(string name)
        {
            var byType = Hub.Static("ContentTables", "ByType") as Dictionary<Type, List<ReferencableAsset>>;
            if (byType == null || !byType.TryGetValue(typeof(FacilityLevel), out var all)) return null;
            return all.OfType<FacilityLevel>().FirstOrDefault(l => l.name == name);
        }

        internal static VendoSpawner SpawnerOf(object layout)
        {
            for (var t = layout?.GetType(); t != null; t = t.BaseType)
                foreach (var f in t.GetFields(Hub.Any))
                    if (f.FieldType == typeof(VendoSpawner) && f.GetValue(layout) is VendoSpawner v) return v;
            return null;
        }

        internal sealed class Spawned
        {
            internal GameObject Point;
            internal Footlong.Vendo Vendo;
            internal List<CHIP> Game = new List<CHIP>();
            internal CHIP Ours;
            internal void Destroy()
            {
                foreach (var c in Game) if (c != null) UnityEngine.Object.Destroy(c.gameObject);
                if (Ours != null) UnityEngine.Object.Destroy(Ours.gameObject);
                if (Vendo != null) UnityEngine.Object.Destroy(Vendo.gameObject);
                if (Point != null) UnityEngine.Object.Destroy(Point);
            }
            internal List<List<string>> GameItems => Game.Select(c => Hub.Items(c).Where(x => !Hub.IsMod(x)).ToList()).ToList();
        }

        /// <summary>the game's SpawnAt on a VendO point of its own, a fresh budget of the level's numbers, and what came</summary>
        internal static IEnumerator Spawn(VendoSpawner spawner, FacilityLootTableDef table, int seed, Action<Spawned> done)
        {
            var place = Place();
            var go = new GameObject("TubeKit hub test VendO point");
            go.SetActive(false);
            var pt = go.AddComponent<VendOPoint>();
            pt.publicPoint = false;
            go.transform.SetPositionAndRotation(place, Quaternion.LookRotation(-Fwd(), Vector3.up));
            go.SetActive(true);
            var made = new Spawned { Point = go };
            var before = new HashSet<Footlong.Vendo>(UnityEngine.Object.FindObjectsByType<Footlong.Vendo>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            var lastOurs = Hub.Static("HubBackend", "LastChip") as CHIP;
            try { spawner.SpawnAt(pt, table, new LootBudget { RemainingBudget = table.TotalBudget, BaseBudgetValue = table.BaseBudgetValue }, seed); }
            catch (Exception e) { R.Log("SpawnAt: " + e.GetType().Name + ": " + e.Message); }
            yield return null;
            yield return null;
            made.Vendo = UnityEngine.Object.FindObjectsByType<Footlong.Vendo>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => !before.Contains(v));
            if (made.Vendo != null)
            {
                var ours = Hub.Static("HubBackend", "LastChip") as CHIP;
                foreach (var c in Hub.SocketChips(made.Vendo))
                {
                    if (c == ours && c != lastOurs) made.Ours = c;
                    else made.Game.Add(c);
                }
            }
            done(made);
        }

        static Vector3 Fwd()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var fwd = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized : Vector3.forward;
            return fwd.sqrMagnitude < 0.5f ? Vector3.forward : fwd;
        }

        static Vector3 Place()
        {
            var head = Singleton<Player>.I != null ? Singleton<Player>.I.Head : null;
            var feet = head != null ? new Vector3(head.position.x, Singleton<Player>.I.transform.position.y, head.position.z) : Vector3.zero;
            return feet + Fwd() * 2.2f;
        }

        static bool Wins(int seed, string id, float chance) => (bool)Hub.Call("HubMath", "Wins", seed, Hub.Id(id), chance);

        /// <summary>the winners HubMath's draws give for a seed and a level, sorted</summary>
        static List<string> Expected(int seed, string level)
        {
            var list = new List<string>();
            if (level == UpperReach && Wins(seed, "HubMag", 1f)) list.Add(Hub.Id("HubMag"));
            if (level == UpperReach && Wins(seed, "HubCrate", 1f)) list.Add(Hub.Id("HubCrate"));
            if (level == Offices && Wins(seed, "HubPistol", 1f)) list.Add(Hub.Id("HubPistol"));
            if (level == Offices && Wins(seed, "HubRail", 1f)) list.Add(Hub.Id("HubRail"));
            if (level != Bridge && Wins(seed, "HubHalf", 0.5f)) list.Add(Hub.Id("HubHalf"));
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        static string Show(List<List<string>> chips) => string.Join(" | ", chips.Select(c => string.Join(" ", c.Select(Hub.Tail))));

        // ------------------------------------------------------------------------------------------------ seeds
        static IEnumerator Seeds_(VendoSpawner spawner, FacilityLootTableDef table)
        {
            R.Stage("the game's chips with and without TubeKit's roll", 400f);
            int halfWins = 0;
            foreach (int seed in Seeds)
            {
                Spawned plain = null, rolled = null;
                Hub.SetStatic("HubBackend", "RollOff", true);
                yield return Spawn(spawner, table, seed, s => plain = s);
                Hub.SetStatic("HubBackend", "RollOff", false);
                Hub.SetStatic("HubBackend", "LevelOverride", UpperReach);
                yield return Spawn(spawner, table, seed, s => rolled = s);
                if (!R.Check($"seed {seed}: both VendOs spawned", plain?.Vendo != null && rolled?.Vendo != null, $"without the roll {(plain?.Vendo != null ? "spawned" : "none")}, with it {(rolled?.Vendo != null ? "spawned" : "none")}")) { plain?.Destroy(); rolled?.Destroy(); continue; }
                var a = plain.GameItems;
                var b = rolled.GameItems;
                R.Check($"seed {seed}: the game's chips hold the same items in the same sockets with and without TubeKit's roll",
                        a.Count == b.Count && a.Zip(b, (x, y) => x.SequenceEqual(y)).All(z => z), $"without: {Show(a)}; with: {Show(b)}");
                R.Check($"seed {seed}: without TubeKit's roll no chip holds a mod item", plain.Ours == null && plain.Game.All(c => !Hub.Items(c).Any(Hub.IsMod)), $"chip of TubeKit's {(plain.Ours != null ? "there" : "none")}; game chips: {Show(plain.Game.Select(Hub.Items).ToList())}");
                var want = Expected(seed, UpperReach);
                var got = rolled.Ours != null ? Hub.Items(rolled.Ours).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
                R.Check($"seed {seed}: in Upper Reach one more chip of the game's own item holds exactly the winners HubMath's draws give, HubCrate (a prop) and never HubRail",
                        rolled.Ours != null && got.SequenceEqual(want) && got.Contains(Hub.Id("HubCrate")) && !got.Contains(Hub.Id("HubRail")) && Hub.Items(rolled.Ours).All(Hub.IsMod)
                        && rolled.Ours.GetComponentInParent<SerializableObjectRoot>().ItemDef.RefId == Hub.Base + Hub.Chip,
                        $"want {string.Join(" ", want.Select(Hub.Tail))}; got {string.Join(" ", got.Select(Hub.Tail))}; draws {string.Join(" | ", (List<string>)Hub.Static("HubBackend", "LastDraws"))}");
                if (want.Contains(Hub.Id("HubHalf"))) halfWins++;
                plain.Destroy();
                rolled.Destroy();
                yield return R.WaitGame(0.2f);

                // Offices: the pistol, not HubMag
                Hub.SetStatic("HubBackend", "LevelOverride", Offices);
                Spawned office = null;
                yield return Spawn(spawner, table, seed, s => office = s);
                var wantO = Expected(seed, Offices);
                var gotO = office?.Ours != null ? Hub.Items(office.Ours).OrderBy(x => x, StringComparer.Ordinal).ToList() : new List<string>();
                R.Check($"seed {seed}: in Offices the chip holds the pistol and HubRail, and never HubMag or HubCrate",
                        gotO.SequenceEqual(wantO) && gotO.Contains(Hub.Id("HubRail")) && !gotO.Contains(Hub.Id("HubMag")) && !gotO.Contains(Hub.Id("HubCrate")),
                        $"want {string.Join(" ", wantO.Select(Hub.Tail))}; got {string.Join(" ", gotO.Select(Hub.Tail))}");
                office?.Destroy();
                yield return R.WaitGame(0.2f);
            }
            R.Log($"HubHalf won at {halfWins} of {Seeds.Length} VendOs");

            // the Bridge has no VendO in the game: no item names it but "all", which leaves it out. And outside a run, no roll
            foreach (var lvl in new[] { Bridge, null })
            {
                Hub.SetStatic("HubBackend", "LevelOverride", lvl);
                int d0 = (int)Hub.Static("HubBackend", "Draws");
                Spawned s = null;
                yield return Spawn(spawner, table, Seeds[1], x => s = x);
                R.Check(lvl == null ? "outside a Facility run, no draw and no chip of TubeKit's" : "on the Bridge, no draw and no chip of TubeKit's",
                        s?.Vendo != null && (int)Hub.Static("HubBackend", "Draws") == d0 && s.Ours == null, $"VendO {(s?.Vendo != null ? "spawned" : "none")}, draws {(int)Hub.Static("HubBackend", "Draws") - d0}, chip of TubeKit's {(s?.Ours != null ? "there" : "none")}");
                s?.Destroy();
                yield return R.WaitGame(0.2f);
            }
        }

        // ------------------------------------------------------------------------------------------------ TubeKit's chip
        static IEnumerator Ours(VendoSpawner spawner, FacilityLootTableDef table)
        {
            R.Stage("TubeKit's chip in its VendO", 300f);
            Hub.SetStatic("HubBackend", "LevelOverride", UpperReach);
            Spawned s = null;
            yield return Spawn(spawner, table, Seeds[0], x => s = x);
            if (!R.Check("a VendO with TubeKit's chip", s?.Ours != null, s?.Vendo == null ? "no VendO spawned" : "chips: " + Show(s.Game.Select(Hub.Items).ToList()))) { s?.Destroy(); yield break; }
            var chipGo = s.Ours.GetComponentInParent<SerializableObjectRoot>()?.gameObject;
            var sor = chipGo != null ? chipGo.GetComponent<SerializableObjectRoot>() : null;
            R.Check("TubeKit's chip has its save component off, as a template copy's", sor != null && !sor.enabled, sor == null ? "no save component" : (sor.enabled ? "on" : "off"));
            CompoundObjectState gamePart = null, full = null;
            try { gamePart = ObjectSerialization.SaveObjectState(chipGo, false); } catch (Exception e) { R.Log("the game's save: " + e.Message); }
            try
            {
                var pass = Hub.T("SaveForms").GetMethod("Pass", Hub.Any).MakeGenericMethod(typeof(CompoundObjectState));
                full = (CompoundObjectState)pass.Invoke(null, new object[] { (Func<CompoundObjectState>)(() => ObjectSerialization.SaveObjectState(chipGo, false)) });
            }
            catch (Exception e) { R.Log("the full pass: " + e.Message); }
            string fullJson = full != null ? JsonConvert.SerializeObject(full) : "";
            R.Check("the game's part of a save leaves TubeKit's chip out", gamePart == null, gamePart == null ? "null" : JsonConvert.SerializeObject(gamePart).Substring(0, System.Math.Min(200, JsonConvert.SerializeObject(gamePart).Length)));
            R.Check("TubeKit's full pass keeps the chip with HubMag and HubCrate, and switches it off again", fullJson.Contains(Hub.Id("HubMag")) && fullJson.Contains(Hub.Id("HubCrate")) && sor != null && !sor.enabled,
                    fullJson.Length > 200 ? fullJson.Substring(0, 200) : fullJson);

            // drawn in its socket
            int n = -1, total = 0;
            string seen = "";
            yield return Hub.Drawn(R, "tubekit_chip", chipGo, (a, b, d) => { n = a; total = b; seen = d; });
            R.Check("the picture shows TubeKit's chip in its socket", n > 40, $"{n} of {total} pixels; {seen}");

            // the VendO made to charge as a Facility run's: its item spawner lists HubMag by the chip, below its unlock level
            var items = s.Vendo.GetComponentInChildren<ItemSpawner>(true);
            if (R.Check("the VendO has its item spawner", items != null && items.VendOS != null, items == null ? "no item spawner below the VendO" : "no VendOS"))
            {
                var mode = Hub.Mode(items.VendOS, false, false);
                Hub.SetLevel(1);
                try
                {
                    Hub.Rewards(items);
                    Hub.Invoke(items, "UpdateChips");
                    var mag = Hub.Spawner(Hub.Def("HubMag"));
                    var pistol = Hub.Spawner(Hub.Def("HubPistol"));
                    R.Check("the VendO's own rule lists and sells HubMag by the chip, at level 1, below its unlock level 6",
                            items.ShouldItemBeVisible(mag) && items.ShouldItemBeAccessible(mag), $"listed {items.ShouldItemBeVisible(mag)}, sold {items.ShouldItemBeAccessible(mag)}, the chip holds {string.Join(" ", Hub.Items(s.Ours).Select(Hub.Tail))}");
                    var crate = Hub.Spawner(Hub.Def("HubCrate"));
                    R.Check("the VendO's own rule lists and sells HubCrate (a prop) by the chip, at level 1, below its unlock level 3",
                            items.ShouldItemBeVisible(crate) && items.ShouldItemBeAccessible(crate), $"listed {items.ShouldItemBeVisible(crate)}, sold {items.ShouldItemBeAccessible(crate)}");
                    bool half = Hub.Items(s.Ours).Contains(Hub.Id("HubHalf"));
                    var halfSp = Hub.Spawner(Hub.Def("HubHalf"));
                    R.Check($"HubHalf is listed exactly when its draw won ({(half ? "won" : "lost")})", items.ShouldItemBeVisible(halfSp) == half, $"listed {items.ShouldItemBeVisible(halfSp)}");
                }
                catch (Exception e) { R.Check("the VendO's rule could be asked", false, e.GetType().Name + ": " + e.Message); }
                Hub.Mode(items.VendOS, mode.sandbox, mode.hub);
            }
            s.Destroy();
            yield return R.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ every socket taken
        static IEnumerator Full(VendoSpawner spawner, FacilityLootTableDef table)
        {
            R.Stage("every socket taken", 200f);
            Hub.SetStatic("HubBackend", "RollOff", true);
            Spawned s = null;
            yield return Spawn(spawner, table, Seeds[2], x => s = x);
            Hub.SetStatic("HubBackend", "RollOff", false);
            if (!R.Check("a VendO with the game's chips", s?.Vendo != null && s.Game.Count > 0, s?.Vendo == null ? "no VendO spawned" : "no game chip")) { s?.Destroy(); yield break; }
            // the free sockets filled with empty game chips, as if the game had used them all
            for (int i = 0; i < 8; i++)
            {
                var extra = s.Vendo.SpawnChip();
                if (extra == null) break;
                s.Game.Add(extra);
            }
            yield return null;
            var last = s.Game.Last();
            var before = Hub.Items(last);
            Hub.SetStatic("HubBackend", "LevelOverride", UpperReach);
            try
            {
                var roll = Hub.T("HubBackend").GetMethod("Roll", Hub.Any);
                roll.Invoke(null, new object[] { s.Vendo, Seeds[2], s.Game.ToList() });
            }
            catch (Exception e) { R.Log("the roll: " + e.Message); }
            var after = Hub.Items(last);
            R.Check("with every socket taken, the wins go onto the VendO's last game chip after its own items",
                    after.Take(before.Count).SequenceEqual(before) && after.Skip(before.Count).Contains(Hub.Id("HubMag")) && Hub.SocketChips(s.Vendo).Count == s.Game.Count,
                    $"before {string.Join(" ", before.Select(Hub.Tail))}; after {string.Join(" ", after.Select(Hub.Tail))}");
            var go = last.GetComponentInParent<SerializableObjectRoot>().gameObject;
            string json = "";
            try { json = JsonConvert.SerializeObject(ObjectSerialization.SaveObjectState(go, false)); } catch (Exception e) { R.Log("the save: " + e.Message); }
            R.Check("that chip's save keeps its game items and leaves the mod items out", !json.Contains("tubekit.test.hub") && before.All(json.Contains),
                    json.Length > 300 ? json.Substring(0, 300) : json);
            s.Destroy();
            yield return R.WaitGame(0.3f);
        }
    }

    // ================================================================================================ hub-leak
    internal static class LeakSuite
    {
        static SelfTestRun R;

        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = Hub.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? "");
            if (why != null) yield break;
            run.Check("as test-kit starts, mod items in saves are off", !(bool)Hub.Static("HubBackend", "Selling"), "Selling " + Hub.Static("HubBackend", "Selling"));
            var guards = new[] { "ChipSaves", "UploadSaves" }.Select(n => (Hub.Static("HubSaves", n == "ChipSaves" ? "Chips" : "Uploads") as Feature)?.IsAvailable == true ? "ok" : n + " off").ToList();
            run.Check("stage 5a's guards are on whatever the switch", guards.All(x => x == "ok"), string.Join(", ", guards));
            yield return run.LoadLevel(Hub.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();
            yield return run.Guard("a chip", Chip());
            yield return run.Guard("the uploads", Uploads());
            run.ClearEverything();
        }

        static IEnumerator Chip()
        {
            R.Stage("a game chip with LootMag", 120f);
            var loot = Hub.Def("LootMag");
            var mag = Hub.Def("HubMag");
            float li = loot != null && loot.TryGetProperty<ItemLootDef>(out var a) && a != null ? a.Incidence : -1f;
            float mi = mag != null && mag.TryGetProperty<ItemLootDef>(out var b) && b != null ? b.Incidence : -1f;
            R.Check("LootMag (inLoot) is in the game's loot and HubMag (no inLoot) is not: the leak is there to close", li > 0f && mi == 0f, $"incidence {li} and {mi}");
            GameObject chip = null;
            yield return R.Spawn(Hub.Base + Hub.Chip, Vector3.zero, g => chip = g);
            var c = chip != null ? chip.GetComponentInChildren<CHIP>() : null;
            if (!R.Check("a game chip spawned", c != null, chip == null ? "nothing spawned" : chip.name + " has no CHIP")) yield break;
            var g17 = Hub.Def("G17Gen3");
            c.StoredItems.Clear();
            c.StoredItems.Add(g17);
            c.StoredItems.Add(loot);
            int left0 = (int)Hub.Static("HubSaves", "ChipIdsLeftOut");
            CompoundObjectState st = null;
            try { st = ObjectSerialization.SaveObjectState(chip, false); } catch (Exception e) { R.Log("save: " + e.Message); }
            string json = st != null ? JsonConvert.SerializeObject(st) : "";
            string tpl = Hub.Base + "GPistol_9mm_17rd_Magazine";
            R.Check("the chip's save keeps the game item and leaves LootMag out, its template too",
                    json.Contains(g17.RefId.RefId) && !json.Contains(Hub.Id("LootMag")) && !json.Contains(tpl) && (int)Hub.Static("HubSaves", "ChipIdsLeftOut") == left0 + 1,
                    json.Length > 300 ? json.Substring(0, 300) : json);
            R.Check("the live chip still holds LootMag: only its save leaves it out", c.StoredItems.Contains(loot), string.Join(" ", Hub.Items(c).Select(Hub.Tail)));
            GameObject[] back = null;
            try { back = ObjectSerialization.RestoreObjects(st, Vector3.up * 0.5f, Quaternion.identity); } catch (Exception e) { R.Log("restore: " + e.Message); }
            var bc = back?.FirstOrDefault(x => x != null)?.GetComponentInChildren<CHIP>();
            R.Check("the save restores as a chip with the game item only", bc != null && bc.StoredItems.Count == 1 && bc.StoredItems[0] == g17,
                    bc == null ? "nothing restored" : string.Join(" ", Hub.Items(bc).Select(Hub.Tail)));
            foreach (var g in back ?? new GameObject[0]) if (g != null) UnityEngine.Object.Destroy(g);
            UnityEngine.Object.Destroy(chip);
            yield return R.WaitGame(0.3f);
        }

        static IEnumerator Uploads()
        {
            R.Stage("the uploads", 120f);
            var spawner = Hub.RangeSpawner();
            var data = spawner?.VendOS?.SaveData;
            if (!R.Check("the profile's VendOS component is there", data != null, spawner == null ? "no VendO in the range" : "no SaveData")) yield break;
            var loot = ExternalReference.Create(Hub.Id("LootMag"));
            var g17 = ExternalReference.Create(Hub.Base + "G17Gen3");
            data.UploadedItems.Add(loot);
            data.UploadedItems.Add(g17);
            string record = (string)Hub.Call("HubSaves", "RecordFor", SaveManager.CurrentProfile.GetFilePath("footlong.base", "VendOS") + ".json.gz");
            data.SaveImmediate();
            yield return R.WaitGame(0.5f);
            string file = Hub.ProfileFile("VendOS") ?? "";
            R.Check("the game's file of uploads keeps the game item and leaves LootMag out", file.Contains(g17.RefId) && !file.Contains(Hub.Id("LootMag")), file.Length > 300 ? file.Substring(0, 300) : file);
            R.Check("the upload stays in memory for the session", data.UploadedItems.Contains(loot) && data.UploadedItems.Contains(g17), string.Join(" ", data.UploadedItems.Select(r => Hub.Tail(r.RefId))));
            R.Check("with mod items in saves off, TubeKit writes no record of its own", record != null && !File.Exists(record), record ?? "no record path");

            Hub.SwitchOn(R);
            data.SaveImmediate();
            yield return R.WaitGame(0.5f);
            file = Hub.ProfileFile("VendOS") ?? "";
            var kept = File.Exists(record) ? (List<string>)Hub.Call("HubSaves", "ReadRecord", record) : new List<string>();
            R.Check("with the switch on, TubeKit's record keeps LootMag, and the game's file still leaves it out",
                    kept.Contains(Hub.Id("LootMag")) && !kept.Contains(g17.RefId) && !file.Contains(Hub.Id("LootMag")), string.Join(" ", kept));
            data.UploadedItems.Remove(loot);
            data.UploadedItems.Remove(g17);
            data.SaveImmediate();
            yield return R.WaitGame(0.3f);
        }
    }
}
