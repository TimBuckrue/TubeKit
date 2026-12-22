// TubeKit's own save files: one companion per game file that holds
// mod items, at <data folder>\TubeKit\Saves\<the game file's relative path, .tubekit.json.gz for .json.gz>. The game
// never reads that folder, and RETUBED's headset tools never copy it. Stage 2a: the vault's three kinds.
//
//  write   after VaultSystem.SaveObject, SaveLoadout, and SaveScene have written the game's file: when the saved object
//          has a twin, its full form, stamped with the SHA-256 of the game file's decompressed bytes as just written
//  all-mod after the vault page's SaveObject wrote nothing because every part is a mod item: the
//          companion alone, with no game file and no stamp, under the name the game would have given
//  read    VaultSystem.GetSavedObject, GetSavedLoadout, GetSavedScene: the full form when the companion's stamp matches
//          the game file as it is now (the vault page only shows and loads an entry, it never writes one back). A full
//          form whose main item is not installed is not given: the game's own part is (until the vault page learns
//          such an entry in stage 2b)
//  list    VaultSystem.GetSavedObjects: the all-mod entries added
//  delete  the three deletes: the companion goes too
// A fault here is caught and logged: the game's file is written before and read as the game reads it.
//
// Game side (v200596): VaultSystem (Save*, GetSaved*, DeleteSaved*), VaultListItemSpawnerPage (SaveObject,
// SanitizeFilename, Refresh), ItemDef.TryGetProperty, ItemSpawnerDef.ItemName, RecompPaths.PersistentDataPath.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;
using NJObject = Newtonsoft.Json.Linq.JObject;
using NJToken = Newtonsoft.Json.Linq.JToken;

namespace TubeKit.Backend
{
    internal static class SaveCompanions
    {
        internal static Feature Status = new Feature("Items.SaveCompanions", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal const int Format = 1;
        internal const int MaxVersions = 8;
        internal const string Suffix = ".tubekit.json.gz";
        /// <summary>for the tests: companions written, full forms given to the game's reader, all-mod entries written</summary>
        internal static int Written, GivenFull, AllModWritten;
        [ThreadStatic] static bool vaultWrote;
        sealed class GameRead { internal object Value; }
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, GameRead> gameReads = new System.Runtime.CompilerServices.ConditionalWeakTable<object, GameRead>();

        /// <summary>true when this object is a full form TubeKit gave for a vault entry; gameRead is what the game itself read (null for all-mod)</summary>
        internal static bool IsFull(object o, out object gameRead)
        {
            gameRead = null;
            if (o == null || !gameReads.TryGetValue(o, out var g)) return false;
            gameRead = g.Value;
            return true;
        }

        /// <summary>while a vault page of a VendO that charges lists its entries: the all-mod entries are left out</summary>
        [ThreadStatic] internal static int Charging;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.SaveCompanions");
            try
            {
                var vs = typeof(VaultSystem);
                void Post(string name, string postfix, params Type[] args)
                {
                    var m = AccessTools.Method(vs, name, args);
                    if (m == null) throw new MissingMethodException("VaultSystem", name);
                    h.Patch(m, postfix: new HarmonyMethod(typeof(SaveCompanions), postfix));
                }
                Post(nameof(VaultSystem.SaveObject), nameof(AfterSaveObject), typeof(CompoundObjectState), typeof(string));
                Post(nameof(VaultSystem.SaveLoadout), nameof(AfterSaveLoadout), typeof(SavedPlayerState.SavedWearableSlot[]), typeof(string));
                Post(nameof(VaultSystem.SaveScene), nameof(AfterSaveScene), typeof(SavedSceneState), typeof(string));
                Post(nameof(VaultSystem.GetSavedObject), nameof(AfterGetObject), typeof(string));
                Post(nameof(VaultSystem.GetSavedLoadout), nameof(AfterGetLoadout), typeof(string));
                Post(nameof(VaultSystem.GetSavedScene), nameof(AfterGetScene), typeof(string));
                Post(nameof(VaultSystem.GetSavedObjects), nameof(AfterListObjects), Type.EmptyTypes);
                Post(nameof(VaultSystem.DeleteSavedObject), nameof(AfterDeleteObject), typeof(string));
                Post(nameof(VaultSystem.DeleteSavedLoadout), nameof(AfterDeleteLoadout), typeof(string));
                Post(nameof(VaultSystem.DeleteSavedScene), nameof(AfterDeleteScene), typeof(string));
                var page = AccessTools.Method(typeof(VaultListItemSpawnerPage), nameof(VaultListItemSpawnerPage.SaveObject), Type.EmptyTypes);
                if (page == null) throw new MissingMethodException("VaultListItemSpawnerPage", "SaveObject");
                h.Patch(page, prefix: new HarmonyMethod(typeof(SaveCompanions), nameof(BeforePageSave)),
                        postfix: new HarmonyMethod(typeof(SaveCompanions), nameof(AfterPageSave)));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.SaveCompanions is off: " + Status.Reason + ". Mod items are not kept in the vault.");
            }
        }

        // ------------------------------------------------------------------------------------------------ paths and stamps
        internal static string DataFolder => RecompPaths.PersistentDataPath;

        /// <summary>a vault file's path relative to the data folder, with forward slashes</summary>
        internal static string VaultRel(string kind, string name) => "Vault/" + kind + "/" + name + ".json.gz";

        /// <summary>the longest file name stem a companion keeps whole: past it, a short stem and a hash (see Stem)</summary>
        internal const int MaxStem = 32;

        /// <summary>
        /// the companion's file name without its suffix: the game file's own name when it is at most MaxStem characters,
        /// else its first 20 characters, "~", and the first 12 hex digits of the SHA-256 of the game file's relative
        /// path. TubeKit's folder is deeper than the game's, and Windows paths stop at 259 characters for the game's
        /// runtime: a long vault name that fits the game's folder would not fit TubeKit's
        /// </summary>
        internal static string Stem(string gameRel)
        {
            string file = gameRel.Substring(gameRel.LastIndexOf('/') + 1);
            string stem = file.Substring(0, file.Length - ".json.gz".Length);
            if (stem.Length <= MaxStem) return stem;
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(gameRel));
                var sb = new StringBuilder(stem.Substring(0, 20)).Append('~');
                for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>the companion's full path for a game file's relative path</summary>
        internal static string CompanionFor(string gameRel)
        {
            string dir = gameRel.Substring(0, gameRel.LastIndexOf('/'));
            return Path.Combine(Path.Combine(DataFolder, "TubeKit", "Saves", dir.Replace('/', Path.DirectorySeparatorChar)), Stem(gameRel) + Suffix);
        }

        /// <summary>the entry name in a vault file's relative path ("Vault/Objects/Name.json.gz" is Name)</summary>
        internal static string NameOfRel(string gameRel)
        {
            string file = gameRel.Substring(gameRel.LastIndexOf('/') + 1);
            return file.Substring(0, file.Length - ".json.gz".Length);
        }

        internal static string GamePath(string gameRel) => Path.Combine(DataFolder, gameRel.Replace('/', Path.DirectorySeparatorChar));

        /// <summary>"sha256:" and the hash of the file's decompressed bytes, or null when it cannot be read</summary>
        internal static string Stamp(string file)
        {
            try
            {
                using (var fs = File.OpenRead(file))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var sha = SHA256.Create())
                {
                    var hash = sha.ComputeHash(gz);
                    var sb = new StringBuilder("sha256:", 71);
                    foreach (var b in hash) sb.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                    return sb.ToString();
                }
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ the mods named
        /// <summary>{key, name} of every TubeKit mod whose content module the full form names</summary>
        internal static List<KeyValuePair<string, string>> ModsIn(string fullJson)
        {
            var modules = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(fullJson, "extref://([^/\"\\\\]+)/"))
                if (m.Groups[1].Value != "footlong.base") modules.Add(m.Groups[1].Value);
            var list = new List<KeyValuePair<string, string>>();
            foreach (var module in modules.OrderBy(x => x, StringComparer.Ordinal))
            {
                var mod = TubeMod.All.FirstOrDefault(x => x != null && x.ContentModule == module);
                string name = mod != null ? mod.Name : SaveNames.NameOf("extref://" + module + "/", null);
                list.Add(new KeyValuePair<string, string>(module, string.IsNullOrEmpty(name) ? module : name));
            }
            return list;
        }

        // ------------------------------------------------------------------------------------------------ writing
        /// <summary>writes a companion with one new version on top of the kept ones (a vault entry keeps only its newest)</summary>
        internal static string Write(string kind, string gameRel, string allModName, string fullJson)
        {
            try { SaveNames.Refresh(); } catch (Exception) { }
            string path = gameRel != null ? CompanionFor(gameRel) : CompanionFor(VaultRel("Objects", allModName));
            string stamp = gameRel != null ? Stamp(GamePath(gameRel)) : null;
            if (gameRel != null && stamp == null) throw new IOException("the game's file " + gameRel + " cannot be read back");
            var sb = new StringBuilder();
            using (var sw = new StringWriter(sb, CultureInfo.InvariantCulture))
            using (var w = new JsonTextWriter(sw))
            {
                w.WriteStartObject();
                w.WritePropertyName("format"); w.WriteValue(Format);
                w.WritePropertyName("kind"); w.WriteValue(kind);
                w.WritePropertyName("game"); if (gameRel != null) w.WriteValue(gameRel); else w.WriteNull();
                w.WritePropertyName("name"); w.WriteValue(gameRel != null ? NameOfRel(gameRel) : allModName);
                w.WritePropertyName("versions");
                w.WriteStartArray();
                w.WriteStartObject();
                w.WritePropertyName("stamp"); if (stamp != null) w.WriteValue(stamp); else w.WriteNull();
                w.WritePropertyName("written"); w.WriteValue(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
                w.WritePropertyName("tubekit"); w.WriteValue(TubeKitInfo.Version);
                w.WritePropertyName("mods");
                w.WriteStartArray();
                foreach (var kv in ModsIn(fullJson))
                {
                    w.WriteStartObject();
                    w.WritePropertyName("key"); w.WriteValue(kv.Key);
                    w.WritePropertyName("name"); w.WriteValue(kv.Value);
                    w.WriteEndObject();
                }
                w.WriteEndArray();
                w.WritePropertyName("full"); w.WriteRawValue(fullJson);
                w.WriteEndObject();
                w.WriteEndArray();
                w.WriteEndObject();
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionMode.Compress))
            {
                var bytes = new UTF8Encoding(false).GetBytes(sb.ToString());
                gz.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            Written++;
            return path;
        }

        static void AfterWrite(string kind, string folder, string name, object state)
        {
            try
            {
                if (!Status.IsAvailable || string.IsNullOrEmpty(name)) return;
                string rel = VaultRel(folder, name);
                if (state != null && SaveForms.TryTwin(state, out _))
                {
                    string path = Write(kind, rel, null, SaveJson.Full(state));
                    vaultWrote = true;
                    KitLog.Info($"items: the vault entry {name} holds mod items: their full form is in {path}");
                }
                else Delete(rel);   // a game file written again without mod items: an older companion no longer belongs to it
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not keep the mod items of the vault entry " + name + ": " + e.GetType().Name + ": " + e.Message); }
        }

        static void AfterSaveObject(CompoundObjectState state, string filename)
        {
            AfterWrite("vault-object", "Objects", filename, state);
            vaultWrote = true;
        }

        static void AfterSaveLoadout(SavedPlayerState.SavedWearableSlot[] state, string filename) => AfterWrite("vault-loadout", "Loadouts", filename, state);

        static void AfterSaveScene(SavedSceneState state, string filename) => AfterWrite("vault-scene", "Scenes", filename, state);

        static void BeforePageSave() => vaultWrote = false;

        /// <summary>the vault page wrote nothing: every part it tried was a mod item. The entry goes into TubeKit's folder</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterPageSave(VaultListItemSpawnerPage __instance)
        {
            try
            {
                if (vaultWrote || !Status.IsAvailable) return;
                var tries = SaveForms.AllMod;
                if (tries.Count == 0) return;
                var first = tries[0];
                string arg = first.Key != null ? first.Key.name : "Item";
                try
                {
                    if (first.Key != null && first.Key.TryGetComponent<SerializableObjectRoot>(out var s) &&
                        ((ItemDef)s.ItemDef).TryGetProperty<ItemSpawnerDef>(out var sp) && !string.IsNullOrEmpty(sp.ItemName))
                        arg = sp.ItemName;
                }
                catch (Exception) { }
                string name = VaultListItemSpawnerPage.SanitizeFilename($"{arg}_{DateTime.Now:yyyyMMddHHmmss}");
                if (string.IsNullOrEmpty(name)) return;
                string path = Write("vault-object", null, name, SaveJson.Full(first.Value));
                AllModWritten++;
                KitLog.Info($"items: the vault entry {name} is all mod items: it is kept in {path}, and listed only with TubeKit");
                try { __instance.Refresh(); } catch (Exception) { }
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not keep a vault entry that is all mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ reading
        /// <summary>the full form's JSON of the version that applies, or null; allMod tells an entry with no game file</summary>
        internal static string ReadFull(string gameRel, out bool allMod) => ReadFull(gameRel, out allMod, out _);

        /// <summary>the same, with the version's record of mod names (content module to name)</summary>
        internal static string ReadFull(string gameRel, out bool allMod, out Dictionary<string, string> mods)
        {
            allMod = false;
            mods = null;
            string path = CompanionFor(gameRel);
            if (!File.Exists(path)) return null;
            NJObject doc;
            using (var fs = File.OpenRead(path))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(gz, Encoding.UTF8))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
                doc = NJObject.Load(jr);
            if ((int?)doc["format"] != Format) return null;
            var versions = doc["versions"] as Newtonsoft.Json.Linq.JArray;
            if (versions == null) return null;
            NJToken game = doc["game"];
            if (game == null || game.Type == Newtonsoft.Json.Linq.JTokenType.Null)
            {
                allMod = true;
                mods = Record(versions.FirstOrDefault());
                return versions.FirstOrDefault()?["full"]?.ToString(Formatting.None);
            }
            string now = Stamp(GamePath(gameRel));
            if (now == null) return null;
            foreach (var v in versions)
                if ((string)v["stamp"] == now)
                {
                    mods = Record(v);
                    return v["full"]?.ToString(Formatting.None);
                }
            KitLog.Info($"items: TubeKit's file for {gameRel} does not match the game's file now: the game's own part is used");
            return null;
        }

        static Dictionary<string, string> Record(NJToken version)
        {
            var d = new Dictionary<string, string>(StringComparer.Ordinal);
            if (version?["mods"] is Newtonsoft.Json.Linq.JArray a)
                foreach (var m in a)
                {
                    string k = (string)m["key"], n = (string)m["name"];
                    if (!string.IsNullOrEmpty(k) && n != null) d[k] = n;
                }
            return d;
        }

        /// <summary>the companion's full form for a vault file, read as the game reads its own, or null to keep the game's</summary>
        static T FullOf<T>(string kind, string name, T gameRead, Func<T, CompoundObjectState> mainOf) where T : class
        {
            try
            {
                if (!Status.IsAvailable || string.IsNullOrEmpty(name)) return null;
                string full = ReadFull(VaultRel(kind, name), out bool allMod);
                if (full == null) return null;
                if (!allMod && gameRead == null) return null;   // the game's file is gone: an orphan, not shown
                var f = JsonConvert.DeserializeObject<T>(full);
                if (f == null) return null;
                // what the game read from its own file (null for an entry that is all mod items): a VendO that charges
                // loads only that (VaultLines.cs)
                gameReads.Remove(f);
                gameReads.Add(f, new GameRead { Value = gameRead });
                GivenFull++;
                return f;
            }
            catch (Exception e)
            {
                KitLog.Warning("TubeKit could not read its file for the vault entry " + name + ": " + e.GetType().Name + ": " + e.Message);
                return null;
            }
        }

        static void AfterGetObject(string filename, ref CompoundObjectState __result)
        {
            var f = FullOf("Objects", filename, __result, x => x);
            if (f != null) __result = f;
        }

        static void AfterGetLoadout(string filename, ref SavedPlayerState.SavedWearableSlot[] __result)
        {
            var f = FullOf<SavedPlayerState.SavedWearableSlot[]>("Loadouts", filename, __result, null);
            if (f != null) __result = f;
        }

        static void AfterGetScene(string filename, ref SavedSceneState __result)
        {
            var f = FullOf<SavedSceneState>("Scenes", filename, __result, null);
            if (f != null) __result = f;
        }

        /// <summary>the vault list with the entries that are all mod items</summary>
        static void AfterListObjects(ref string[] __result)
        {
            try
            {
                if (!Status.IsAvailable || (Charging > 0 && VaultLines.LoadGameItemsOnly)) return;
                string dir = Path.Combine(DataFolder, "TubeKit", "Saves", "Vault", "Objects");
                if (!Directory.Exists(dir)) return;
                var names = new List<string>(__result ?? new string[0]);
                var have = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
                foreach (var f in Directory.GetFiles(dir, "*" + Suffix))
                {
                    // the entry's name is kept inside the file: a long name's file is named by a hash
                    string n = NameIn(f);
                    if (string.IsNullOrEmpty(n) || have.Contains(n) || File.Exists(GamePath(VaultRel("Objects", n)))) continue;
                    if (!string.Equals(CompanionFor(VaultRel("Objects", n)), f, StringComparison.OrdinalIgnoreCase)) continue;
                    ReadFull(VaultRel("Objects", n), out bool allMod);
                    if (allMod) { names.Add(n); have.Add(n); }
                }
                __result = names.ToArray();
            }
            catch (Exception e) { KitLog.WarningOnce("tk-vaultlist", "TubeKit could not list its vault entries: " + e.Message); }
        }

        /// <summary>the entry's name a companion holds, or null when it cannot be read</summary>
        static string NameIn(string path)
        {
            try
            {
                using (var fs = File.OpenRead(path))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var sr = new StreamReader(gz, Encoding.UTF8))
                using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
                    return (string)NJObject.Load(jr)["name"];
            }
            catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------------------------------------ deleting
        internal static void Delete(string gameRel)
        {
            try
            {
                string path = CompanionFor(gameRel);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) { KitLog.Warning("TubeKit could not delete its file for " + gameRel + ": " + e.Message); }
        }

        static void AfterDeleteObject(string filename) => Delete(VaultRel("Objects", filename));
        static void AfterDeleteLoadout(string filename) => Delete(VaultRel("Loadouts", filename));
        static void AfterDeleteScene(string filename) => Delete(VaultRel("Scenes", filename));
    }
}
