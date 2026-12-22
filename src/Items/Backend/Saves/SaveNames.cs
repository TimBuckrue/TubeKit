// The names in the vault's red line: which mod a missing content ID belongs to.
//
//  record   the "mods" list of the version in TubeKit's own file for the entry, written at save time with each TubeKit
//           mod's Name: it travels with the entry
//  book     <data folder>\TubeKit\SaveNames.json, a record that never forgets: content module to name for every TubeKit
//           mod seen running, and item ID to name for every Quest mod item RETUBED compiled (its h3mods.json). It names
//           entries made before a mod was removed
//  ID       when nothing names it: the last part of the item ID, such as Mod_GravityGun
//
// The book also keeps each TubeKit mod round's base round (its template), seen while the mod ran: a saved mod round whose
// mod is missing loads as its base round (SaveGuards.cs).
//
// RETUBED's h3mods.json is <RETUBED>\recompdata\mods\quest\compiled\h3mods.json (recomp\release\modman.py,
// compiled_dir; recomp\h3mod.py, RECORD): expect.mods[] has each Quest mod's name and its items' refs. It is read beside
// BepInEx's folder first (recompdata\mods), then from RETUBED's folder.
//
// The line (section 9.3): exactly "Missing mods: " and the names joined by ", ". Each name has its control characters
// taken out, its white space made single, rich text made inert, and empty names left out; names the same but for case
// are one; the order is by ordinal ignoring case, then ordinal, so every PC shows the same line.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Footlong.PortCompat;
using Newtonsoft.Json;
using NJArray = Newtonsoft.Json.Linq.JArray;
using NJObject = Newtonsoft.Json.Linq.JObject;
using NJToken = Newtonsoft.Json.Linq.JToken;

namespace TubeKit.Backend
{
    internal static class SaveNames
    {
        internal const string Prefix = "Missing mods: ";
        static Dictionary<string, string> modules, items, rounds;
        static int refreshedAt = -1;
        static string loadedFrom;

        static string BookPath => Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "SaveNames.json");

        // ------------------------------------------------------------------------------------------------ the book
        static void Load()
        {
            string path = BookPath;
            if (modules != null && loadedFrom == path) return;
            modules = new Dictionary<string, string>(StringComparer.Ordinal);
            items = new Dictionary<string, string>(StringComparer.Ordinal);
            rounds = new Dictionary<string, string>(StringComparer.Ordinal);
            loadedFrom = path;
            refreshedAt = -1;
            try
            {
                if (!File.Exists(path)) return;
                var doc = NJObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                if (doc["modules"] is NJObject m) foreach (var p in m.Properties()) if (p.Value.Type == Newtonsoft.Json.Linq.JTokenType.String) modules[p.Name] = (string)p.Value;
                if (doc["items"] is NJObject i) foreach (var p in i.Properties()) if (p.Value.Type == Newtonsoft.Json.Linq.JTokenType.String) items[p.Name] = (string)p.Value;
                if (doc["rounds"] is NJObject r) foreach (var p in r.Properties()) if (p.Value.Type == Newtonsoft.Json.Linq.JTokenType.String) rounds[p.Name] = (string)p.Value;
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not read its record of mod names (" + path + "): " + e.Message); }
        }

        static void Save()
        {
            try
            {
                var doc = new NJObject
                {
                    ["format"] = 1,
                    ["about"] = "TubeKit's record of mod names, for the vault's line about missing mods",
                    ["modules"] = new NJObject(modules.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new Newtonsoft.Json.Linq.JProperty(k.Key, k.Value))),
                    ["items"] = new NJObject(items.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new Newtonsoft.Json.Linq.JProperty(k.Key, k.Value))),
                    ["rounds"] = new NJObject(rounds.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => new Newtonsoft.Json.Linq.JProperty(k.Key, k.Value))),
                };
                Directory.CreateDirectory(Path.GetDirectoryName(BookPath));
                File.WriteAllText(BookPath + ".tmp", doc.ToString(Formatting.Indented), new UTF8Encoding(false));
                if (File.Exists(BookPath)) File.Delete(BookPath);
                File.Move(BookPath + ".tmp", BookPath);
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not write its record of mod names: " + e.Message); }
        }

        /// <summary>the running TubeKit mods and RETUBED's compiled Quest mods into the book, once per content initialization</summary>
        internal static void Refresh(bool force = false)
        {
            Load();
            if (!force && refreshedAt == TubeGame.ContentInitCount) return;
            refreshedAt = TubeGame.ContentInitCount;
            bool changed = false;
            foreach (var mod in TubeMod.All)
                if (mod != null && !string.IsNullOrEmpty(mod.ContentModule) && !string.IsNullOrEmpty(mod.Name))
                    changed |= Put(modules, mod.ContentModule, mod.Name);
            foreach (var kv in QuestItems()) changed |= Put(items, kv.Key, kv.Value);
            foreach (var kv in LiveRoundBases()) changed |= Put(rounds, kv.Key, kv.Value);
            if (changed) Save();
        }

        /// <summary>every registered TubeKit mod round's content ID to its template round's</summary>
        static Dictionary<string, string> LiveRoundBases()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                foreach (var t in TemplateDefs.All())
                    if (t != null && t.Kind == ItemKind.Round && t.ContentId != null && t.TemplateDef != null)
                        d[t.ContentId] = t.TemplateDef.RefId.RefId;
            }
            catch (Exception) { }
            return d;
        }

        /// <summary>
        /// the base round (the template) of a mod round, from the running mods, else from the book, else null. It only
        /// reads: the book is written when TubeKit saves mod items (Refresh)
        /// </summary>
        internal static string RoundBase(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("extref://", StringComparison.Ordinal)) return null;
            if (LiveRoundBases().TryGetValue(id, out var live)) return live;
            Load();
            return rounds.TryGetValue(id, out var kept) && !string.IsNullOrEmpty(kept) ? kept : null;
        }

        static bool Put(Dictionary<string, string> d, string key, string name)
        {
            if (d.TryGetValue(key, out var had) && had == name) return false;
            d[key] = name;
            return true;
        }

        /// <summary>tests: a name the book keeps for a content module ("tubekit.test.x") or an item ID</summary>
        internal static void Remember(string moduleOrId, string name)
        {
            Load();
            if (moduleOrId.StartsWith("extref://", StringComparison.Ordinal)) Put(items, moduleOrId, name);
            else Put(modules, moduleOrId, name);
            Save();
        }

        /// <summary>where RETUBED's record of compiled Quest mods is: beside BepInEx's folder, else in RETUBED's folder</summary>
        internal static IEnumerable<string> QuestRecordPlaces()
        {
            string bep = null;
            try { bep = BepInEx.Paths.BepInExRootPath; } catch (Exception) { }
            if (!string.IsNullOrEmpty(bep))
            {
                var mods = Path.GetDirectoryName(bep.TrimEnd('\\', '/'));
                if (mods != null) yield return Path.Combine(mods, "quest", "compiled", "h3mods.json");
            }
            string root = null;
            try { root = TubeGame.Info?.RetubedFolder; } catch (Exception) { }
            if (!string.IsNullOrEmpty(root)) yield return Path.Combine(root, "recompdata", "mods", "quest", "compiled", "h3mods.json");
        }

        /// <summary>item ID to Quest mod name from RETUBED's h3mods.json, when there is one</summary>
        internal static Dictionary<string, string> QuestItems()
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var path in QuestRecordPlaces())
            {
                try
                {
                    if (!File.Exists(path)) continue;
                    var doc = NJObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                    if (doc["expect"]?["mods"] is NJArray mods)
                        foreach (var m in mods)
                        {
                            string name = (string)m["name"] ?? (string)m["id"];
                            if (string.IsNullOrEmpty(name) || !(m["items"] is NJArray its)) continue;
                            foreach (var it in its)
                            {
                                string r = (string)it["ref"];
                                if (!string.IsNullOrEmpty(r) && r.StartsWith("extref://", StringComparison.Ordinal)) d[r] = name;
                            }
                        }
                    break;
                }
                catch (Exception e) { KitLog.WarningOnce("tk-h3mods:" + path, "TubeKit could not read RETUBED's list of Quest mods (" + path + "): " + e.Message); }
            }
            return d;
        }

        // ------------------------------------------------------------------------------------------------ names
        /// <summary>the module of "extref://module/path"</summary>
        internal static string ModuleOf(string id)
        {
            if (id == null || !id.StartsWith("extref://", StringComparison.Ordinal)) return null;
            string rest = id.Substring("extref://".Length);
            int s = rest.IndexOf('/');
            return s < 0 ? rest : rest.Substring(0, s);
        }

        /// <summary>the last part of an item ID: extref://footlong.base/Mod_GravityGun is Mod_GravityGun</summary>
        internal static string Tail(string id)
        {
            string t = (id ?? "").TrimEnd('/');
            int s = t.LastIndexOf('/');
            return s < 0 ? t : t.Substring(s + 1);
        }

        /// <summary>the name shown for a missing content ID: the entry's record, the book, else the ID's last part</summary>
        internal static string NameOf(string id, IDictionary<string, string> record)
        {
            Refresh();
            string module = ModuleOf(id);
            if (items.TryGetValue(id, out var byItem) && !string.IsNullOrWhiteSpace(byItem)) return byItem;
            if (module != null && module != "footlong.base")
            {
                if (record != null && record.TryGetValue(module, out var rec) && !string.IsNullOrWhiteSpace(rec)) return rec;
                if (modules.TryGetValue(module, out var book) && !string.IsNullOrWhiteSpace(book)) return book;
            }
            return Tail(id);
        }

        // ------------------------------------------------------------------------------------------------ the line
        /// <summary>one name made safe for the line: no control characters, single spaces, rich text inert, or null</summary>
        internal static string Clean(string name)
        {
            if (name == null) return null;
            var sb = new StringBuilder(name.Length);
            foreach (char c in name) sb.Append(char.IsControl(c) ? ' ' : c);
            string s = Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
            return s.Length == 0 ? null : s;
        }

        /// <summary>the names cleaned, one per name ignoring case, in the order every PC shows</summary>
        internal static List<string> Order(IEnumerable<string> names)
        {
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var n in names ?? Enumerable.Empty<string>())
            {
                var c = Clean(n);
                if (c != null && !seen.ContainsKey(c)) seen[c] = c;
            }
            return seen.Values.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ThenBy(x => x, StringComparer.Ordinal).ToList();
        }

        /// <summary>the line's text as the player reads it ("Missing mods: A, B"), or null for no name</summary>
        internal static string Plain(IEnumerable<string> names)
        {
            var list = Order(names);
            return list.Count == 0 ? null : Prefix + string.Join(", ", list.ToArray());
        }

        /// <summary>the same line for a TMP text: each name inside noparse, so a name's own tags show as written</summary>
        internal static string Rich(IEnumerable<string> names)
        {
            var list = Order(names);
            if (list.Count == 0) return null;
            return Prefix + string.Join(", ", list.Select(n => "<noparse>" + n.Replace("</noparse>", "</no parse>") + "</noparse>").ToArray());
        }
    }
}
