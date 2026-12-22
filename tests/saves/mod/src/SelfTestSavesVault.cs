// Suite "saves-vault", stage 2b of mod items in saves: the vault's red line, an entry whose main item is missing, and a
// VendO that charges (src\Items\Backend\Saves\VaultLines.cs, SaveNames.cs). Like "saves", it works only in the runner's
// private save folder.
//
// The entries are made from a game M4A1 with a laser and a magazine, saved by the game, and TubeKit's file beside each
// one written as TubeKit writes it, with parts that name mods not installed. The names come from TubeKit's record of mod
// names, which the suite fills as a mod that ran once would have:
//   One      the laser of a missing mod named "Gone Test Mod"
//   Many     thirty parts of thirty missing mods, each named with sixty characters
//   Long     one part of a missing mod whose name is two hundred characters with no space
//   Quest    the game's own file naming an item of a Quest mod that is gone, which no record names (the last
//            part of its ID)
//   NoMain   the gun itself of a missing mod: the page shows the entry's name and its parts, Load is on, and
//            Load spawns the laser and the magazine loose
//   AllMod   every part a mod item, kept in TubeKit's folder only
//   a scene and a loadout naming a missing mod (the same line on those tabs)
// Checks read the line back from the rows and the pages: the text, one line ending in an ellipsis on a row,
// a box that scrolls on a page past six lines, a long name wrapped whole. Pictures of the list and
// of each page, framed straight on. Then the range's VendO is made to charge (its sandbox mode off, as a Facility run's
// VendO): the page gets the game's own part and the all-mod entry is not listed, and with the switch off
// the page says the refusal line and Load is off. The VendO's mode is put back at the end.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.PortCompat;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.UI;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitSavesTest
{
    internal static class VaultSuite
    {
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static SelfTestRun R;
        static readonly Assembly Kit = typeof(TubeMod).Assembly;
        static string stamp;
        static readonly Dictionary<string, List<string>> Expected = new Dictionary<string, List<string>>();

        static Type T(string n) => Kit.GetType("TubeKit.Backend." + n);
        static object Call(string type, string method, params object[] args) =>
            T(type).GetMethods(Any).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);
        static object Field(string type, string name) => T(type)?.GetField(name, Any)?.GetValue(null);
        static void SetField(string type, string name, object v) => T(type).GetField(name, Any).SetValue(null, v);

        static object F(object o, string name)
        {
            for (var t = o?.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any);
                if (f != null) return f.GetValue(o);
                var p = t.GetProperty(name, Any);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(o);
            }
            return null;
        }

        static string Name(string what) => $"Vault_{what}_{stamp}";

        /// <summary>the line as the player reads it: the rich text without its noparse tags</summary>
        static string Plain(string rich) => rich == null ? null : rich.Replace("<noparse>", "").Replace("</noparse>", "");

        static string Line(IEnumerable<string> names) => "Missing mods: " + string.Join(", ", names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal));

        // ------------------------------------------------------------------------------------------------ the suite
        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            SavesSuite.R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SavesSuite.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) yield break;
            // the vault part is off by default (TubeKit's config, Saves.ModItemsInVault): on for this run
            Call("SaveSwitch", "TurnOnForTests");
            var st = new[] { "SaveCompanions", "SaveNames", "VaultLines" }.Select(n => n == "SaveNames" ? (T(n) != null ? "ok" : "missing") : (Field(n, "Status") as Feature)?.IsAvailable == true ? "ok" : n + " off").ToList();
            run.Check("the vault's companions and lines are on", st.All(x => x == "ok"), string.Join(", ", st));

            run.Stage("loading the Indoor Range", 420f);
            yield return run.LoadLevel(IndoorRange, 360f);
            yield return run.WaitGame(1f);
            run.ClearEverything();

            string gun = null;
            yield return run.Guard("a gun", SavesSuite.AGun(s => gun = s));
            if (gun == null) yield break;
            yield return run.Guard("entries", Entries(gun));
            ItemSpawner spawner = null;
            yield return run.Guard("the vault", Vault(s => spawner = s));
            if (spawner != null) yield return run.Guard("a VendO that charges", Charging(spawner));
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ the entries
        static IEnumerator Entries(string gun)
        {
            R.Stage("the entries", 120f);
            stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
            var game = JsonConvert.DeserializeObject<CompoundObjectState>(gun);
            string laser = (string)JObject.Parse(gun)["Objects"].Select(o => o["ItemDef"]).First(t => ((string)t).Contains("Laser"));

            // the record of names, as a mod that ran once leaves it
            Call("SaveNames", "Remember", "tubekit.test.gone.one", "Gone Test Mod");
            Call("SaveNames", "Remember", "tubekit.test.gone.main", "Gone Main Mod");
            var many = new List<string>();
            for (int i = 0; i < 30; i++)
            {
                string n = $"Gone Test Mod Number {i:00} With A Name Of Sixty Characters Long".Substring(0, 60);
                many.Add(n);
                Call("SaveNames", "Remember", $"tubekit.test.gone.m{i:00}", n);
            }
            string longName = "GoneTestModWithOneVeryLongNameAndNoSpace" + new string('X', 160);
            Call("SaveNames", "Remember", "tubekit.test.gone.long", longName);

            // One: the laser of a missing mod
            Save("One", gun, Swap(gun, laser, "extref://tubekit.test.gone.one/Item/Laser"));
            Expected["One"] = new List<string> { "Gone Test Mod" };
            // Many: thirty parts of thirty missing mods
            var jm = JObject.Parse(gun);
            for (int i = 0; i < 30; i++) ((JArray)jm["Objects"]).Add(Part($"extref://tubekit.test.gone.m{i:00}/Item/Part"));
            Save("Many", gun, jm.ToString(Formatting.None));
            Expected["Many"] = many;
            // Long: one part of a missing mod with a very long name
            var jl = JObject.Parse(gun);
            ((JArray)jl["Objects"]).Add(Part("extref://tubekit.test.gone.long/Item/Part"));
            Save("Long", gun, jl.ToString(Formatting.None));
            Expected["Long"] = new List<string> { longName };
            // Clean: the game gun alone, nothing missing: its row has no red line
            VaultSystem.SaveObject(game, Name("Clean"));
            // Quest: the game's own file names an item of a gone Quest mod, and no record names it
            string quest = Swap(gun, laser, "extref://footlong.base/Mod_TubeKitTestGravity");
            VaultSystem.SaveObject(JsonConvert.DeserializeObject<CompoundObjectState>(quest), Name("Quest"));
            Expected["Quest"] = new List<string> { "Mod_TubeKitTestGravity" };
            // NoMain: the gun itself of a missing mod
            string gunId = (string)JObject.Parse(gun)["Objects"][0]["ItemDef"];
            Save("NoMain", gun, Swap(gun, gunId, "extref://tubekit.test.gone.main/Item/Gun"));
            Expected["NoMain"] = new List<string> { "Gone Main Mod" };
            // AllMod: kept in TubeKit's folder only, every part a mod item (its mod installed: none here, so its parts are missing)
            Call("SaveCompanions", "Write", "vault-object", null, Name("AllMod"),
                 Swap(Swap(gun, gunId, "extref://tubekit.test.gone.one/Item/Gun"), laser, "extref://tubekit.test.gone.one/Item/Laser"));
            Expected["AllMod"] = new List<string> { "Gone Test Mod" };
            // a scene and a loadout naming a missing mod
            var scene = new SavedSceneState();
            scene.SceneRef = SceneSettings.Current.SceneDef.RefId;
            scene.ObjectsInScene.Add(game);
            VaultSystem.SaveScene(scene, Name("Scene"));
            var sceneFull = JObject.Parse(JsonConvert.SerializeObject(scene));
            sceneFull["ObjectsInScene"][0] = JObject.Parse(Swap(gun, laser, "extref://tubekit.test.gone.one/Item/Laser"));
            Call("SaveCompanions", "Write", "vault-scene", "Vault/Scenes/" + Name("Scene") + ".json.gz", null, sceneFull.ToString(Formatting.None));
            var loadout = new[] { new SavedPlayerState.SavedWearableSlot { State = game } };
            VaultSystem.SaveLoadout(loadout, Name("Loadout"));
            var loFull = JArray.Parse(JsonConvert.SerializeObject(loadout));
            loFull[0]["State"] = JObject.Parse(Swap(gun, laser, "extref://tubekit.test.gone.one/Item/Laser"));
            Call("SaveCompanions", "Write", "vault-loadout", "Vault/Loadouts/" + Name("Loadout") + ".json.gz", null, loFull.ToString(Formatting.None));
            R.Log("the entries are written: " + string.Join(", ", Expected.Keys.Select(Name)));

            // what TubeKit reads as missing, without the page
            foreach (var kv in Expected)
            {
                var got = (List<string>)Call("VaultLines", "Missing", "Objects", Name(kv.Key));
                R.Check($"{kv.Key}: TubeKit finds the mods the entry misses", got.SequenceEqual(kv.Value.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal)),
                        string.Join(", ", got.Take(4)) + (got.Count > 4 ? $" and {got.Count - 4} more" : ""));
            }
            foreach (var (folder, what) in new[] { ("Scenes", "Scene"), ("Loadouts", "Loadout") })
            {
                var got = (List<string>)Call("VaultLines", "Missing", folder, Name(what));
                R.Check($"{what}: TubeKit finds the mod the entry misses", got.SequenceEqual(new[] { "Gone Test Mod" }), string.Join(", ", got));
            }
            yield break;
        }

        static JObject Part(string id) => JObject.Parse("{\"ItemDef\":\"" + id + "\",\"Transform\":{\"Position\":[0.0,0.0,0.0],\"Rotation\":[0.0,0.0,0.0,1.0]},\"InstanceSeed\":1,\"Components\":[]}");

        static string Swap(string json, string from, string to) => json.Replace("\"" + from + "\"", "\"" + to + "\"");

        /// <summary>the game's file of the game gun, and TubeKit's file beside it with the full form given</summary>
        static void Save(string what, string game, string full)
        {
            VaultSystem.SaveObject(JsonConvert.DeserializeObject<CompoundObjectState>(game), Name(what));
            Call("SaveCompanions", "Write", "vault-object", "Vault/Objects/" + Name(what) + ".json.gz", null, full);
        }

        // ------------------------------------------------------------------------------------------------ the vault
        static IEnumerator Vault(Action<ItemSpawner> done)
        {
            R.Stage("the vault's rows and pages", 300f);
            ItemSpawner spawner = UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(v => v != null && v.gameObject.scene.isLoaded && v.AllApps != null)
                .Select(v => v.AllApps.OfType<ItemSpawner>().FirstOrDefault()).FirstOrDefault(s => s != null);
            if (!R.Check("the range's VendO has an item spawner", spawner != null)) yield break;
            done(spawner);
            var page = F(spawner, "_vaultListPage") as VaultListItemSpawnerPage;
            bool open = false;
            yield return Open(spawner, ItemSpawner.VaultFileType.Object, o => open = o);
            if (!R.Check("the vault list opened on the Items tab", open && page != null)) yield break;
            yield return new WaitForSecondsRealtime(1.5f);
            CheckRows(page, new[] { "One", "Many", "Long", "Quest", "NoMain", "AllMod" });
            yield return Picture("vault_rows_items", page.transform as RectTransform);
            RowPixels(page, new[] { "One", "Many", "Long", "Quest", "NoMain", "AllMod" }, "Clean");

            foreach (var what in new[] { "One", "Many", "Long", "Quest", "NoMain" })
            {
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name(what));
                var panel = F(page, "_loadItemPanel") as Component;
                CheckPage(what, panel, Expected[what]);
                yield return Picture("vault_page_" + what.ToLowerInvariant(), page.transform as RectTransform);
                PagePixels(what, panel);
            }
            // Clean: nothing missing, no line on its page
            {
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("Clean"));
                var panel = F(page, "_loadItemPanel") as Component;
                var comp = panel.GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "VaultPageLine");
                R.Check("Clean: its page has no red line", comp == null || F(comp, "Text") == null, comp == null ? "no line component" : "\"" + F(comp, "Text") + "\"");
                yield return Picture("vault_page_clean", page.transform as RectTransform);
                PageNoRed("Clean", panel);
            }
            // NoMain: the page shows the entry and its parts, and Load spawns them loose
            {
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("NoMain"));
                var panel = F(page, "_loadItemPanel") as Component;
                yield return new WaitForSecondsRealtime(1f);
                var output = F(panel, "_outputText") as TMP_Text;
                var load = F(panel, "_loadButton") as Button;
                string pretty = VaultListItemSpawnerPage.PrettifyFilename(Name("NoMain"));
                R.Check("NoMain: the page shows the entry's name and its parts, and Load is on",
                        output != null && output.text.StartsWith("<b>" + pretty + "</b>") && output.text.Contains("- ") && load != null && load.interactable,
                        $"\"{output?.text}\", Load {(load != null && load.interactable ? "on" : "off")}");
                int before = Field("VaultLines", "LoadedWithoutMain") is int n ? n : -1;
                string ex = null;
                try { load.onClick.Invoke(); } catch (Exception e) { ex = e.GetType().Name + ": " + e.Message; }
                yield return R.WaitGame(1f);
                int after = Field("VaultLines", "LoadedWithoutMain") is int m ? m : -1;
                var loose = UnityEngine.Object.FindObjectsByType<Attachment>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(a => a != null && a.name.Contains("Laser")).ToList();
                R.Check("NoMain: Load spawns the parts that are there, loose, without an exception",
                        ex == null && after == before + 1 && loose.Count > 0 && loose.All(a => a.AttachedMount == null),
                        $"{ex ?? "no exception"}; loaded {after - before}; lasers {loose.Count}, on a mount {loose.Count(a => a.AttachedMount != null)}");
                R.ClearEverything();
            }
            // the Scenes and Loadouts tabs
            foreach (var (kind, what) in new[] { (ItemSpawner.VaultFileType.Scene, "Scene"), (ItemSpawner.VaultFileType.Loadout, "Loadout") })
            {
                yield return Open(spawner, kind, o => open = o);
                yield return new WaitForSecondsRealtime(1.5f);
                CheckRows(page, new[] { what });
                yield return Picture("vault_rows_" + what.ToLowerInvariant() + "s", page.transform as RectTransform);
                RowPixels(page, new[] { what }, null);
                yield return Entry(spawner, kind, Name(what));
                var panel = F(page, kind == ItemSpawner.VaultFileType.Scene ? "_loadScenePanel" : "_loadLoadoutPanel") as Component;
                CheckPage(what, panel, new List<string> { "Gone Test Mod" });
                yield return Picture("vault_page_" + what.ToLowerInvariant(), page.transform as RectTransform);
                PagePixels(what, panel);
            }
        }

        static IEnumerator Open(ItemSpawner spawner, ItemSpawner.VaultFileType kind, Action<bool> done)
        {
            var v = spawner.VendOS;
            try { if (v.CurrentApp != spawner) v.NavigateAppState(spawner, null); } catch (Exception e) { R.Log("opening the item spawner: " + e.Message); }
            float end = Time.realtimeSinceStartup + 10f;
            while (v.CurrentApp != spawner && Time.realtimeSinceStartup < end) yield return null;
            yield return new WaitForSecondsRealtime(0.5f);
            try
            {
                spawner.State = ItemSpawner.ItemSpawnerState.Vault;
                v.NavigateAppState(spawner, new ItemSpawner.VaultAppState(kind, ""));
            }
            catch (Exception e) { R.Log("opening the vault: " + e.Message); }
            yield return new WaitForSecondsRealtime(1f);
            var page = F(spawner, "_vaultListPage") as VaultListItemSpawnerPage;
            done(page != null && page.isActiveAndEnabled);
        }

        static IEnumerator Entry(ItemSpawner spawner, ItemSpawner.VaultFileType kind, string file)
        {
            try { spawner.VendOS.NavigateAppState(spawner, new ItemSpawner.VaultAppState(kind, file)); }
            catch (Exception e) { R.Log("opening " + file + ": " + e.GetType().Name + ": " + e.Message); }
            yield return new WaitForSecondsRealtime(1.5f);
        }

        /// <summary>each row of the list that shows one of these entries: its red line's text, one line ending in an ellipsis</summary>
        static void CheckRows(VaultListItemSpawnerPage page, string[] whats)
        {
            var container = F(page, "_buttonContainer") as Transform;
            var rows = container != null ? container.GetComponentsInChildren<VaultListItem>(true) : new VaultListItem[0];
            foreach (var what in whats)
            {
                string pretty = VaultListItemSpawnerPage.PrettifyFilename(Name(what));
                var row = rows.FirstOrDefault(r => (F(r, "_buttonText") as TMP_Text)?.text == pretty);
                var line = row != null ? row.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "TubeKit missing mods") : null;
                if (line != null) line.ForceMeshUpdate();
                var want = what == "Scene" || what == "Loadout" ? new List<string> { "Gone Test Mod" } : Expected[what];
                string plain = Plain(line?.text);
                bool oneLine = line != null && line.textWrappingMode == TextWrappingModes.NoWrap && line.overflowMode == TextOverflowModes.Ellipsis && line.textInfo.lineCount <= 1;
                bool ends = what == "Many" || what == "Long" ? line != null && line.isTextTruncated : true;
                if (row != null && line != null)
                {
                    var rr = ((RectTransform)row.transform).rect;
                    var c = new Vector3[4];
                    line.rectTransform.GetWorldCorners(c);
                    var lo = row.transform.InverseTransformPoint(c[0]);
                    var hi = row.transform.InverseTransformPoint(c[2]);
                    var name = F(row, "_buttonText") as TMP_Text;
                    var nc = new Vector3[4];
                    name.rectTransform.GetWorldCorners(nc);
                    float nameBottom = row.transform.InverseTransformPoint(nc[0]).y;
                    bool inside = line.gameObject.activeInHierarchy && hi.x - lo.x > 20f && hi.y - lo.y > 5f && lo.y >= rr.yMin - 0.5f && hi.y <= nameBottom + 0.5f;
                    R.Check($"{what}: its row's red line is inside the row, under the name", inside,
                            $"line {lo.x:F0},{lo.y:F0} to {hi.x:F0},{hi.y:F0}; row {rr.yMin:F0} to {rr.yMax:F0}; name's bottom {nameBottom:F0}");
                }
                R.Check($"{what}: its row says the missing mods in red, on one line{(what == "Many" || what == "Long" ? " that ends in an ellipsis" : "")}",
                        row != null && plain == Line(want) && oneLine && ends,
                        row == null ? "no row for " + pretty : line == null ? "no red line" : $"\"{Short(plain)}\", lines {line.textInfo.lineCount}, cut {line.isTextTruncated}, color {line.color}");
            }
        }

        /// <summary>the page's red line: its text, plain within six lines, a box that scrolls past them, a long name whole</summary>
        static void CheckPage(string what, Component panel, List<string> want)
        {
            var comp = panel != null ? panel.GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "VaultPageLine") : null;
            string text = comp != null ? F(comp, "Text") as string : null;
            bool scrolls = comp != null && F(comp, "Scrolls") is bool b && b;
            int lines = comp != null && F(comp, "Lines") is int n ? n : -1;
            bool ok = comp != null && Plain(text) == Line(want);
            string shape = "";
            if (what == "Many") { ok &= scrolls; shape = ", in a box that scrolls"; }
            else if (what == "Long") { ok &= lines > 1 && Plain(text).Contains(want[0]); shape = ", the long name whole on more than one line"; }
            else { ok &= !scrolls && lines >= 1 && lines <= 6; shape = ", within six lines"; }
            R.Check($"{what}: its page says the missing mods in red{shape}", ok,
                    comp == null ? "no line on the page" : $"\"{Short(Plain(text))}\", lines {lines}, scrolls {scrolls}");
            string seen = Visible(panel, comp);
            R.Check($"{what}: the page's red line is where the player sees it", seen == null, seen ?? "");
        }

        /// <summary>
        /// null when the line's box is active, has a size, lies inside the panel, below the page's text and above its
        /// first row or button below, is the panel's last child (drawn on top), is not clipped away by a mask, and its text
        /// has drawn characters inside the box; else what is wrong
        /// </summary>
        static string Visible(Component panel, MonoBehaviour comp)
        {
            if (panel == null || comp == null) return "no panel or no line";
            var box = F(comp, "Box") as RectTransform;
            if (box == null) return "no box";
            if (!box.gameObject.activeInHierarchy) return "the box is not active";
            var me = (RectTransform)panel.transform;
            Rect Local(RectTransform r)
            {
                var c = new Vector3[4];
                r.GetWorldCorners(c);
                var a = me.InverseTransformPoint(c[0]);
                var b = me.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            var br = Local(box);
            var pr = me.rect;
            string where = $"box {br.xMin:F0},{br.yMin:F0} to {br.xMax:F0},{br.yMax:F0} in the panel {pr.xMin:F0},{pr.yMin:F0} to {pr.xMax:F0},{pr.yMax:F0}";
            if (br.width < 20f || br.height < 5f) return "the box has no size: " + where;
            if (br.xMin < pr.xMin - 0.5f || br.xMax > pr.xMax + 0.5f || br.yMin < pr.yMin - 0.5f || br.yMax > pr.yMax + 0.5f) return "the box is outside the panel: " + where;
            if (F(panel, "_outputText") is TMP_Text output)
            {
                var or = Local(output.rectTransform);
                float textBottom = or.yMax - output.preferredHeight;
                if (br.yMax > textBottom + 0.5f) return $"the box covers the page's text (its bottom {textBottom:F0}): " + where;
            }
            foreach (var n in new[] { "_loadButton", "_costContainer", "_fundsContainer", "_errorText" })
            {
                var o = F(panel, n);
                var rt = (o as Component)?.transform as RectTransform ?? (o as GameObject)?.transform as RectTransform;
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var r = Local(rt);
                if (r.Overlaps(br)) return $"the box covers {n} ({r.yMin:F0} to {r.yMax:F0}): " + where;
            }
            if (box.GetSiblingIndex() != box.parent.childCount - 1) return "the box is not drawn last on the panel";
            for (var t = box.parent; t != null; t = t.parent)
            {
                var m = t.GetComponent<RectMask2D>() ?? (Component)t.GetComponent<Mask>();
                if (m == null) continue;
                var mr = Local((RectTransform)t);
                if (!mr.Overlaps(br)) return "a mask above clips the box away: " + t.name;
            }
            var text = box.GetComponentInChildren<TMP_Text>(true);
            if (text == null || !text.isActiveAndEnabled) return "no text in the box";
            text.ForceMeshUpdate();
            if (text.textInfo.characterCount == 0 || text.color.a < 0.5f) return $"the text draws nothing (characters {text.textInfo.characterCount}, alpha {text.color.a})";
            var tr = Local(text.rectTransform);
            if (!tr.Overlaps(br)) return "the text lies outside its box";
            return null;
        }

        static string Short(string s) => s == null ? "null" : s.Length > 160 ? s.Substring(0, 160) + "..." : s;

        /// <summary>a picture of a part of the VendO's screen, straight on, the part filling the frame</summary>
        static IEnumerator Picture(string name, RectTransform part)
        {
            if (part == null) { R.Log("no screen part for the picture " + name); yield break; }
            yield return null;
            var c = new Vector3[4];
            part.GetWorldCorners(c);
            var center = (c[0] + c[2]) * 0.5f;
            float h = Vector3.Distance(c[0], c[1]), w = Vector3.Distance(c[1], c[2]);
            const float fov = 30f;
            float d = Mathf.Max(h, w * 9f / 16f) * 0.58f / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var normal = Vector3.Cross(c[1] - c[0], c[3] - c[0]).normalized;
            if (Vector3.Dot(normal, part.forward) < 0f) normal = -normal;
            lastFrom = center - normal * d;
            lastLook = center;
            lastFov = fov;
            lastName = name;
            yield return R.Picture(name, lastFrom, lastLook, fov);
        }

        // ------------------------------------------------------------------------------------------------ pixels
        static Vector3 lastFrom, lastLook;
        static float lastFov;
        static string lastName;

        /// <summary>a pixel of the line's red: well above its green and blue (the page's red is 0.96, 0.38, 0.38)</summary>
        static bool IsRed(Color32 c) => c.r >= 140 && c.r - c.g >= 50 && c.r - c.b >= 50;

        /// <summary>
        /// the last picture read back from its file, and the pixels of the line's red counted inside a rectangle of the
        /// world (its four corners), as the picture's camera saw it -> (red pixels, pixels, where)
        /// </summary>
        static (int red, int total, string where) RedPixels(Vector3[] corners)
        {
            string file = Path.Combine(R.OutputFolder, "saves-vault_" + lastName + ".png");
            if (!File.Exists(file)) return (-1, 0, "no picture " + file);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            var go = new GameObject("TubeKit test projection");
            try
            {
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(file))) return (-1, 0, "the picture does not read");
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.fieldOfView = lastFov;
                cam.aspect = (float)tex.width / tex.height;
                cam.nearClipPlane = 0.05f;
                go.transform.position = lastFrom;
                go.transform.LookAt(lastLook, Vector3.up);
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (var c in corners)
                {
                    var v = cam.WorldToViewportPoint(c);
                    x0 = Mathf.Min(x0, v.x * tex.width); x1 = Mathf.Max(x1, v.x * tex.width);
                    y0 = Mathf.Min(y0, v.y * tex.height); y1 = Mathf.Max(y1, v.y * tex.height);
                }
                int ix0 = Mathf.Clamp(Mathf.CeilToInt(x0) + 1, 0, tex.width), ix1 = Mathf.Clamp(Mathf.FloorToInt(x1) - 1, 0, tex.width);
                int iy0 = Mathf.Clamp(Mathf.CeilToInt(y0) + 1, 0, tex.height), iy1 = Mathf.Clamp(Mathf.FloorToInt(y1) - 1, 0, tex.height);
                string where = $"pixels {ix0},{iy0} to {ix1},{iy1} of {tex.width}x{tex.height} in {Path.GetFileName(file)}";
                if (ix1 <= ix0 || iy1 <= iy0) return (0, 0, "an empty rectangle: " + where);
                var px = tex.GetPixels32();
                int red = 0, total = 0;
                for (int y = iy0; y < iy1; y++)
                    for (int x = ix0; x < ix1; x++)
                    {
                        total++;
                        if (IsRed(px[y * tex.width + x])) red++;
                    }
                return (red, total, where);
            }
            finally
            {
                UnityEngine.Object.Destroy(go);
                UnityEngine.Object.Destroy(tex);
            }
        }

        static Vector3[] Corners(RectTransform r)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            return c;
        }

        /// <summary>the picture shows the line: a real share of its rectangle is red text</summary>
        static void SeenRed(string what, Vector3[] corners)
        {
            var (red, total, where) = RedPixels(corners);
            R.Check(what + ": the picture shows it in red", red >= 25 && red >= total * 0.02f, $"{red} red of {total}; {where}");
        }

        /// <summary>the picture shows no red there</summary>
        static void SeenNoRed(string what, Vector3[] corners)
        {
            var (red, total, where) = RedPixels(corners);
            R.Check(what + ": the picture shows no red there", red >= 0 && total > 0 && red <= Mathf.Max(3, total * 0.002f), $"{red} red of {total}; {where}");
        }

        /// <summary>the rows of the list in the last picture: each named one's red line seen, the clean one's row without red</summary>
        static void RowPixels(VaultListItemSpawnerPage page, string[] whats, string clean)
        {
            var container = F(page, "_buttonContainer") as Transform;
            var scroll = F(page, "_scrollRect") as UnityEngine.UI.ScrollRect;
            var view = scroll != null ? (scroll.viewport ?? (RectTransform)scroll.transform) : null;
            var rows = container != null ? container.GetComponentsInChildren<VaultListItem>(true) : new VaultListItem[0];
            bool Shown(RectTransform r)
            {
                if (view == null) return true;
                var a = Corners(r);
                var v = Corners(view);
                float vmin = Mathf.Min(v[0].y, v[2].y), vmax = Mathf.Max(v[0].y, v[2].y);
                return a.All(p => p.y >= vmin - 0.001f && p.y <= vmax + 0.001f);
            }
            foreach (var what in whats)
            {
                string pretty = VaultListItemSpawnerPage.PrettifyFilename(Name(what));
                var row = rows.FirstOrDefault(r => (F(r, "_buttonText") as TMP_Text)?.text == pretty);
                var line = row != null ? row.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "TubeKit missing mods") : null;
                if (line == null) { R.Check(what + ": its row's red line: the picture shows it in red", false, row == null ? "no row" : "no line"); continue; }
                if (!Shown(line.rectTransform)) { R.Log(what + ": its row is scrolled out of the list's view in this picture: not counted"); continue; }
                SeenRed(what + ": its row's red line", Corners(line.rectTransform));
            }
            if (clean != null)
            {
                string pretty = VaultListItemSpawnerPage.PrettifyFilename(Name(clean));
                var row = rows.FirstOrDefault(r => (F(r, "_buttonText") as TMP_Text)?.text == pretty);
                var select = row != null ? (F(row, "_selectButton") as Component)?.transform as RectTransform : null;
                if (select == null) R.Check(clean + ": its row", false, "no row");
                else if (Shown(select)) SeenNoRed(clean + ": its row, where nothing is missing", Corners(select));
                else R.Log(clean + ": its row is scrolled out of the list's view: not counted");
            }
        }

        /// <summary>the page's line box in the last picture</summary>
        static void PagePixels(string what, Component panel)
        {
            var comp = panel != null ? panel.GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "VaultPageLine") : null;
            var box = comp != null ? F(comp, "Box") as RectTransform : null;
            if (box == null || !box.gameObject.activeInHierarchy) { R.Check(what + ": its page's red line: the picture shows it in red", false, "no box"); return; }
            SeenRed(what + ": its page's red line", Corners(box));
        }

        /// <summary>
        /// the place under the page's text, down to the cost row or the Load button, where a line would be: in the last
        /// picture, no red there (the cost row and its error text are below it and not counted)
        /// </summary>
        static void PageNoRed(string what, Component panel)
        {
            var me = panel.transform as RectTransform;
            var output = F(panel, "_outputText") as TMP_Text;
            if (me == null || output == null) { R.Check(what + ": the page", false, "no page text"); return; }
            Rect Local(RectTransform r)
            {
                var c = Corners(r);
                var a = me.InverseTransformPoint(c[0]);
                var b = me.InverseTransformPoint(c[2]);
                return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            }
            var o = Local(output.rectTransform);
            float top = o.yMax - output.preferredHeight - 4f, bottom = me.rect.yMin + 4f;
            foreach (var n in new[] { "_costContainer", "_fundsContainer", "_errorText", "_loadButton" })
            {
                var x = F(panel, n);
                var rt = (x as Component)?.transform as RectTransform ?? (x as GameObject)?.transform as RectTransform;
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                var r = Local(rt);
                if (r.yMax < top) bottom = Mathf.Max(bottom, r.yMax + 3f);
            }
            if (top - bottom < 4f) { R.Check(what + ": the place where a line would be", false, $"no room ({top:F0} to {bottom:F0})"); return; }
            var corners = new[]
            {
                me.TransformPoint(new Vector3(o.xMin, bottom, 0f)), me.TransformPoint(new Vector3(o.xMin, top, 0f)),
                me.TransformPoint(new Vector3(o.xMax, top, 0f)), me.TransformPoint(new Vector3(o.xMax, bottom, 0f)),
            };
            SeenNoRed(what + ": under the page's text", corners);
        }

        // ------------------------------------------------------------------------------------------------ a VendO that charges
        static IEnumerator Charging(ItemSpawner spawner)
        {
            R.Stage("a VendO that charges", 180f);
            var v = spawner.VendOS;
            var prop = typeof(VendOSApp).GetProperty("InSandboxMode", Any);
            bool was = v.InSandboxMode;
            var page = F(spawner, "_vaultListPage") as VaultListItemSpawnerPage;
            try
            {
                prop.GetSetMethod(true).Invoke(v, new object[] { false });
                R.Log("the range's VendO now charges, as a Facility run's VendO: sandbox mode off");
                bool open = false;
                yield return Open(spawner, ItemSpawner.VaultFileType.Object, o => open = o);
                yield return new WaitForSecondsRealtime(1.5f);
                var container = F(page, "_buttonContainer") as Transform;
                var rows = container != null ? container.GetComponentsInChildren<VaultListItem>(true).Select(r => (F(r, "_buttonText") as TMP_Text)?.text).ToList() : new List<string>();
                R.Check("charging: the entry that is all mod items is not listed", open && !rows.Contains(VaultListItemSpawnerPage.PrettifyFilename(Name("AllMod"))) && rows.Contains(VaultListItemSpawnerPage.PrettifyFilename(Name("One"))),
                        $"{rows.Count} rows");
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("One"));
                var panel = F(page, "_loadItemPanel") as Component;
                var shown = F(panel, "_vaultObject") as CompoundObjectState;
                string shownJson = shown != null ? JsonConvert.SerializeObject(shown) : "";
                R.Check("charging: the page gets the game's own part of the entry (the switch on)",
                        shown != null && !shownJson.Contains("tubekit.test.gone") && shown.Objects.Count == 3, $"{shown?.Objects.Count} objects");
                // the Missing mods line is about the entry, true wherever the vault is: it shows here too; the refusal line, the
                // new text, waits behind the switch
                yield return new WaitForSecondsRealtime(0.5f);
                var lineComp = panel.GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "VaultPageLine");
                string lineText = lineComp != null ? Plain(F(lineComp, "Text") as string) : null;
                string refuse = (string)T("VaultLines").GetField("RefuseLine", Any).GetValue(null);
                R.Check("charging, the switch at its default: the page says the missing mods, and not the refusal line",
                        lineText == Line(Expected["One"]) && !lineText.Contains(refuse), $"\"{lineText}\"");
                string seenHere = Visible(panel, lineComp);
                R.Check("charging, the switch at its default: the line is where the player sees it, clear of the price rows", seenHere == null, seenHere ?? "");
                yield return Picture("vault_page_charging_game_items", page.transform as RectTransform);
                PagePixels("charging, the switch at its default", panel);

                // many missing mods on a page that charges: the box fits between the parts and the price rows
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("Many"));
                yield return new WaitForSecondsRealtime(0.5f);
                CheckPage("Many", panel, Expected["Many"]);
                yield return Picture("vault_page_charging_many", page.transform as RectTransform);
                PagePixels("charging, many missing mods", panel);

                // nothing missing on a page that charges: no red of TubeKit's (the game's own error text is not counted)
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("Clean"));
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Picture("vault_page_charging_clean", page.transform as RectTransform);
                PageNoRed("charging, an entry with nothing missing", panel);

                SetField("VaultLines", "LoadGameItemsOnly", false);
                yield return Entry(spawner, ItemSpawner.VaultFileType.Object, Name("One"));
                yield return new WaitForSecondsRealtime(1f);
                var comp = panel.GetComponents<MonoBehaviour>().FirstOrDefault(m => m.GetType().Name == "VaultPageLine");
                string text = comp != null ? Plain(F(comp, "Text") as string) : null;
                var load = F(panel, "_loadButton") as Button;
                R.Check("charging, the switch off: the page says the refusal line and Load is off",
                        text != null && text.EndsWith((string)T("VaultLines").GetField("RefuseLine", Any).GetValue(null)) && load != null && !load.interactable,
                        $"\"{text}\", Load {(load != null && load.interactable ? "on" : "off")}");
                string seen = Visible(panel, comp);
                R.Check("charging, the switch off: the refusal line is where the player sees it", seen == null, seen ?? "");
                yield return Picture("vault_page_charging_refused", page.transform as RectTransform);
                PagePixels("charging, the switch off: the refusal line", panel);
            }
            finally
            {
                SetField("VaultLines", "LoadGameItemsOnly", true);
                try { prop.GetSetMethod(true).Invoke(v, new object[] { was }); } catch (Exception) { }
            }
            try { v.NavigateAppState(spawner, null); } catch (Exception) { }
        }
    }
}
