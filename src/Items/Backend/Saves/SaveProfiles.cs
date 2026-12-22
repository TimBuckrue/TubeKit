// Stage 4 of mod items in saves: mod items in the player's own save
// (the hands, the worn belt and pouches, the player's own pockets) and in the InVentO's inventory pages, across a level
// change and a restart. The game's files stay exactly as the game writes them. The full forms live in TubeKit's own
// files beside them, as the vault's do (SaveCompanions.cs), keyed to the game file by its path and its SHA-256.
//
//  write    a postfix on the game's write of a profile file, for the three components that hold the player's state or
//           the inventory: the same component written again as the game writes it, with full mode on (SaveJson). A
//           twin written: a new version on top of the companion. None written while a companion exists: a version with
//           "full": null on top, which says the game's file is complete (an older version with the same stamp must not
//           bring back an item the player no longer has). Eight versions kept, newest first
//  read     a postfix on the game's read of the same files: the newest version whose stamp is the game file's now. A new
//           object of the component's type is filled from it, walked beside the game's by the scope's own contracts,
//           and each anchor (a SavedPlayerState, a storage grid's cell) whose JSON differs gets the full object as its
//           twin. The game's component is not changed
//  restore  Player.RestoreState: a copy of the game's state with the worn items, the pockets, and the hands of the twin,
//           the health and status effects of the game's object as they are now. GridStorage.RestoreState and
//           RestoreStateAsync: a copy of the page in which each cell with a twin is its twin. The game's objects are
//           never changed, and stage 1's guards then load each group (an item not installed is left out)
// The level change needs no file: the twin goes with the game's object into the next scene. A fault here is caught and
// logged: the game's own save is then used as it is, which is today's save without mod items.
//
// Game side (v200596): VersionedJsonSaveComponent (its ISaveComponent.SaveToFile and LoadFromFile, FilePath, Scope,
// Version), ISaveDataScope.JsonSerializerSettings, HubPlayerStateSaver+SavedPlayerHubState,
// InventoryManager+InventorySaveData, Facility+InProgressRunSaveData, Player.RestoreState, SavedPlayerState,
// GridStorage (RestoreState, RestoreStateAsync, SavedState, SavedItem), RecompPaths.PersistentDataPath.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using NJArray = Newtonsoft.Json.Linq.JArray;
using NJObject = Newtonsoft.Json.Linq.JObject;
using NJToken = Newtonsoft.Json.Linq.JToken;
using NJTokenType = Newtonsoft.Json.Linq.JTokenType;
using NJValue = Newtonsoft.Json.Linq.JValue;

namespace TubeKit.Backend
{
    internal static class SaveProfiles
    {
        internal static Feature Status = new Feature("Items.SaveProfiles", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal const string Kind = "component";

        /// <summary>the profile components whose files can hold the player's state or the inventory's pages</summary>
        internal static readonly string[] TypeNames =
        {
            "Footlong.HubPlayerStateSaver+SavedPlayerHubState",
            "Footlong.InventoryManager+InventorySaveData",
            "Footlong.Facility+InProgressRunSaveData",
        };

        static readonly HashSet<Type> types = new HashSet<Type>();
        static readonly HashSet<string> told = new HashSet<string>(StringComparer.Ordinal);
        static readonly MethodInfo memberwise = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>for the tests: versions written with mod items, versions written as complete, anchors paired at a read,
        /// player states and cells put back at a restore</summary>
        internal static int Written, Completed, Paired, PlayersPutBack, CellsPutBack;
        /// <summary>for the tests: what the last read of a companion found ("applies", "complete", "stale", ...)</summary>
        internal static string LastRead;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.SaveProfiles");
            try
            {
                var asm = typeof(Player).Assembly;
                foreach (var n in TypeNames)
                {
                    var t = asm.GetType(n, false);
                    if (t != null && typeof(VersionedJsonSaveComponent).IsAssignableFrom(t)) types.Add(t);
                    else KitLog.Info("items: the game has no save component " + n + ": its mod items are not kept");
                }
                if (types.Count == 0) throw new TypeLoadException("none of the player's and the inventory's save components");
                var c = typeof(VersionedJsonSaveComponent);
                var write = AccessTools.Method(c, "Footlong.Save.ISaveComponent.SaveToFile", Type.EmptyTypes);
                var read = AccessTools.Method(c, "Footlong.Save.ISaveComponent.LoadFromFile", Type.EmptyTypes);
                if (write == null || read == null) throw new MissingMethodException("VersionedJsonSaveComponent", "ISaveComponent.SaveToFile and LoadFromFile");
                if (AccessTools.Property(c, "Scope") == null) throw new MissingMemberException("VersionedJsonSaveComponent", "Scope");
                var player = AccessTools.Method(typeof(Player), nameof(Player.RestoreState), new[] { typeof(SavedPlayerState) });
                if (player == null) throw new MissingMethodException("Player", "RestoreState");
                var grid = AccessTools.Method(typeof(GridStorage), nameof(GridStorage.RestoreState), new[] { typeof(GridStorage.SavedState) });
                var gridAsync = AccessTools.Method(typeof(GridStorage), nameof(GridStorage.RestoreStateAsync), new[] { typeof(GridStorage.SavedState) });
                if (grid == null || gridAsync == null) throw new MissingMethodException("GridStorage", "RestoreState and RestoreStateAsync");
                h.Patch(write, postfix: new HarmonyMethod(typeof(SaveProfiles), nameof(AfterWrite)));
                h.Patch(read, postfix: new HarmonyMethod(typeof(SaveProfiles), nameof(AfterRead)));
                h.Patch(player, prefix: new HarmonyMethod(typeof(SaveProfiles), nameof(BeforePlayerRestore)));
                h.Patch(grid, prefix: new HarmonyMethod(typeof(SaveProfiles), nameof(BeforeGridRestore)));
                h.Patch(gridAsync, prefix: new HarmonyMethod(typeof(SaveProfiles), nameof(BeforeGridRestore)));
                Status.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                Status.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning("Items.SaveProfiles is off: " + Status.Reason + ". Mod items the player holds are not kept across a level change or a restart.");
            }
        }

        internal static bool Watched(Type t) => t != null && types.Contains(t);

        // ------------------------------------------------------------------------------------------------ paths
        /// <summary>a profile file's path relative to the data folder with forward slashes ("SaveData/...json.gz"), or null</summary>
        internal static string RelOf(string file)
        {
            if (string.IsNullOrEmpty(file)) return null;
            string root = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(file);
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            string rel = full.Substring(root.Length).Replace('\\', '/');
            if (!rel.StartsWith("SaveData/", StringComparison.Ordinal) || !rel.EndsWith(".json.gz", StringComparison.OrdinalIgnoreCase)) return null;
            return rel;
        }

        static int VersionOf(object component)
        {
            var p = AccessTools.Property(component.GetType(), "Version");
            return p != null && p.GetValue(component, null) is int v ? v : -1;
        }

        static JsonSerializerSettings ScopeSettings(VersionedJsonSaveComponent c) => c.Scope?.JsonSerializerSettings;

        static void Tell(string key, string line)
        {
            if (told.Add(key)) KitLog.Info(line);
            else KitLog.Debug(line);
        }

        // ------------------------------------------------------------------------------------------------ writing
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterWrite(VersionedJsonSaveComponent __instance)
        {
            try
            {
                if (!Status.IsAvailable || __instance == null || !Watched(__instance.GetType())) return;
                string rel = RelOf(((ISaveComponent)__instance).FilePath);
                var scope = ScopeSettings(__instance);
                if (rel == null || scope == null) return;
                var data = SaveJson.FullComponent(__instance, scope, out int swapped);
                string path = SaveCompanions.CompanionFor(rel);
                if (swapped == 0)
                {
                    if (!File.Exists(path)) return;
                    WriteVersion(rel, __instance.GetType().FullName, VersionOf(__instance), null);
                    Completed++;
                    Tell("complete " + rel, $"items: {rel} holds no mod item now: TubeKit's file says so");
                    return;
                }
                // the book keeps each mod round's base round, for a load after the mod is gone (SaveGuards)
                try { SaveNames.Refresh(); } catch (Exception) { }
                path = WriteVersion(rel, __instance.GetType().FullName, VersionOf(__instance), data);
                Written++;
                Tell("written " + rel, $"items: {rel} has mod items: their full form is in {path}");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-profilewrite", "TubeKit could not keep the mod items of a save file: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>
        /// a new version on top of the companion of a profile file (full null: the game's file is complete as it is). A
        /// kept version with the same stamp gives way to the new one, and at most SaveCompanions.MaxVersions are kept
        /// </summary>
        internal static string WriteVersion(string gameRel, string typeName, int dataVersion, NJToken full)
        {
            string path = SaveCompanions.CompanionFor(gameRel);
            string stamp = SaveCompanions.Stamp(SaveCompanions.GamePath(gameRel));
            if (stamp == null) throw new IOException("the game's file " + gameRel + " cannot be read back");
            var kept = new List<NJObject>();
            if (File.Exists(path))
            {
                try
                {
                    var old = ReadDoc(path);
                    if ((int?)old["format"] == SaveCompanions.Format && (string)old["kind"] == Kind && (string)old["game"] == gameRel && old["versions"] is NJArray a)
                        kept.AddRange(a.OfType<NJObject>().Where(v => (string)v["stamp"] != stamp));
                }
                catch (Exception e) { KitLog.Warning("TubeKit's file for " + gameRel + " could not be read, so it is written anew: " + e.Message); }
            }
            string fullJson = full != null && full.Type != NJTokenType.Null ? full.ToString(Formatting.None) : null;
            var mods = new NJArray();
            if (fullJson != null)
                foreach (var kv in SaveCompanions.ModsIn(fullJson))
                    mods.Add(new NJObject { ["key"] = kv.Key, ["name"] = kv.Value });
            var version = new NJObject
            {
                ["stamp"] = stamp,
                ["written"] = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                ["tubekit"] = TubeKitInfo.Version,
                ["dataVersion"] = dataVersion,
                ["mods"] = mods,
                ["full"] = fullJson != null ? full : NJValue.CreateNull(),
            };
            var versions = new NJArray { version };
            foreach (var v in kept.Take(SaveCompanions.MaxVersions - 1)) versions.Add(v);
            var doc = new NJObject
            {
                ["format"] = SaveCompanions.Format,
                ["kind"] = Kind,
                ["game"] = gameRel,
                ["name"] = SaveCompanions.NameOfRel(gameRel),
                ["type"] = typeName,
                ["versions"] = versions,
            };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionMode.Compress))
            {
                var bytes = new UTF8Encoding(false).GetBytes(doc.ToString(Formatting.None));
                gz.Write(bytes, 0, bytes.Length);
            }
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            return path;
        }

        static NJObject ReadDoc(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(gz, Encoding.UTF8))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
                return NJObject.Load(jr);
        }

        // ------------------------------------------------------------------------------------------------ reading
        /// <summary>
        /// the version of a profile file's companion that applies to the game's file as it is now, or null and why: no
        /// companion, it cannot be read, or no version's stamp is the game file's
        /// </summary>
        internal static NJObject Applying(string gameRel, out string why)
        {
            why = null;
            string path = SaveCompanions.CompanionFor(gameRel);
            if (!File.Exists(path)) { why = "none"; return null; }
            NJObject doc;
            try { doc = ReadDoc(path); }
            catch (Exception e) { why = "unreadable (" + e.Message + ")"; return null; }
            if ((int?)doc["format"] != SaveCompanions.Format || (string)doc["kind"] != Kind || (string)doc["game"] != gameRel || !(doc["versions"] is NJArray versions))
            {
                why = "not a companion of " + gameRel;
                return null;
            }
            string now = SaveCompanions.Stamp(SaveCompanions.GamePath(gameRel));
            if (now == null) { why = "the game's file cannot be read"; return null; }
            foreach (var v in versions.OfType<NJObject>())
                if ((string)v["stamp"] == now) return v;
            why = "stale";
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRead(VersionedJsonSaveComponent __instance)
        {
            try
            {
                if (!Status.IsAvailable || __instance == null || !Watched(__instance.GetType())) return;
                string rel = RelOf(((ISaveComponent)__instance).FilePath);
                var scope = ScopeSettings(__instance);
                if (rel == null || scope == null) return;
                var v = Applying(rel, out string why);
                if (v == null)
                {
                    LastRead = why;
                    if (why != "none") KitLog.Info($"items: TubeKit's file for {rel} does not apply ({why}): the game's own save is used");
                    return;
                }
                var full = v["full"];
                if (full == null || full.Type == NJTokenType.Null) { LastRead = "complete"; return; }
                int dv = (int?)v["dataVersion"] ?? -1, now = VersionOf(__instance);
                if (dv != now)
                {
                    LastRead = "another data version";
                    KitLog.Info($"items: TubeKit's file for {rel} is of the game's data version {dv}, the game's file of {now}: the game's own save is used");
                    return;
                }
                var fresh = Activator.CreateInstance(__instance.GetType(), true);
                var ser = JsonSerializer.Create(scope);
                using (var r = full.CreateReader()) ser.Populate(r, fresh);
                int n = Pair(__instance, fresh, ser.ContractResolver, 0);
                Paired += n;
                LastRead = "applies";
                KitLog.Info($"items: TubeKit's file for {rel} applies: {n} part(s) of the save have mod items");
            }
            catch (Exception e)
            {
                LastRead = "failed";
                KitLog.Warning("TubeKit could not read its file for a save: " + e.GetType().Name + ": " + e.Message + ". The game's own save is used.");
            }
        }

        /// <summary>true for the objects a twin hangs on in a profile file</summary>
        internal static bool IsAnchor(object o) => o is SavedPlayerState || o is GridStorage.SavedState.SavedItem;

        /// <summary>
        /// the game's object and TubeKit's full one walked side by side by the scope's contracts: each anchor whose JSON
        /// differs gets the full object as its twin. Lists are walked when both have the same count. Returns the twins made
        /// </summary>
        internal static int Pair(object game, object full, IContractResolver resolver, int depth)
        {
            if (game == null || full == null || depth > 24) return 0;
            var t = game.GetType();
            if (t != full.GetType()) return 0;
            if (IsAnchor(game))
            {
                if (game is GridStorage.SavedState.SavedItem a && full is GridStorage.SavedState.SavedItem b && (a.rectMin != b.rectMin || a.rectSize != b.rectSize)) return 0;
                if (SaveJson.Same(game, full)) return 0;
                SaveForms.Twin(game, full);
                return 1;
            }
            if (t.IsPrimitive || t.IsEnum || t.IsValueType || game is string || game is NJToken || game is CompoundObjectState || game is IDictionary) return 0;
            int n = 0;
            if (game is IList gl && full is IList fl)
            {
                if (gl.Count != fl.Count) return 0;
                for (int i = 0; i < gl.Count; i++) n += Pair(gl[i], fl[i], resolver, depth + 1);
                return n;
            }
            if (!(resolver?.ResolveContract(t) is JsonObjectContract c)) return 0;
            foreach (var p in c.Properties)
            {
                if (p.Ignored || !p.Readable || p.ValueProvider == null) continue;
                object x, y;
                try { x = p.ValueProvider.GetValue(game); y = p.ValueProvider.GetValue(full); }
                catch (Exception) { continue; }
                n += Pair(x, y, resolver, depth + 1);
            }
            return n;
        }

        // ------------------------------------------------------------------------------------------------ restoring
        static T Clone<T>(T o) where T : class => (T)memberwise.Invoke(o, null);

        /// <summary>the player's restore: the worn items, the pockets, and the hands of the twin, the rest as the game holds it</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforePlayerRestore(ref SavedPlayerState state)
        {
            try
            {
                if (state == null || !SaveForms.TryTwin(state, out var t) || !(t is SavedPlayerState full)) return;
                var copy = Clone(state);
                copy.Wearables = full.Wearables ?? state.Wearables;
                copy.Pockets = full.Pockets ?? state.Pockets;
                copy.HoldingInHandLeft = full.HoldingInHandLeft;
                copy.HoldingInHandRight = full.HoldingInHandRight;
                state = copy;
                PlayersPutBack++;
                KitLog.Info("items: the player's mod items are put back with the player's save");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-playerrestore", "TubeKit could not put back the player's mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>a storage grid's restore: each cell that has a twin is the twin, in a copy of the page</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeGridRestore(ref GridStorage.SavedState state)
        {
            try
            {
                if (state?.items == null) return;
                List<GridStorage.SavedState.SavedItem> items = null;
                int n = 0;
                for (int i = 0; i < state.items.Count; i++)
                {
                    var it = state.items[i];
                    if (it == null || !SaveForms.TryTwin(it, out var t) || !(t is GridStorage.SavedState.SavedItem full)) continue;
                    if (items == null) items = new List<GridStorage.SavedState.SavedItem>(state.items);
                    items[i] = full;
                    n++;
                }
                if (items == null) return;
                var copy = Clone(state);
                copy.items = items;
                state = copy;
                CellsPutBack += n;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-gridrestore", "TubeKit could not put back the mod items of a storage grid: " + e.GetType().Name + ": " + e.Message); }
        }
    }
}
