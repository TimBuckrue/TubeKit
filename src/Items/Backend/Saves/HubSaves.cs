// Stage 5 of mod items in saves: chips and uploads. The game's own
// files never name a mod's content ID, and the plain game loads every save with no error.
//
// Stage 5a, installed always, as stage 1's guards are (they close a leak packages have today: a mod round or magazine
// with inLoot can land on a game chip):
//  chips    a postfix on CHIP.SaveState leaves every mod ID out of a chip's saved items, outside TubeKit's full pass. The
//           game part of a mixed chip keeps the game's items. TemplateGuards' rewrite to the template's ID never meets a
//           chip's mod item after it, so a chip never hands the plain game a template item it did not carry
//  uploads  a prefix on the write of the profile component footlong.base/VendOS takes mod IDs out of the uploaded
//           items for the write, and a finalizer puts them back in memory, so the session goes on as the game would
//
// Stage 5, with [Saves] ModItemsInVault on (SaveSwitch):
//  record   TubeKit's own file per profile, TubeKit\Saves\SaveData\Profile<N>\tubekit\Uploads.json.gz: the mod IDs taken
//           out of the uploads, kept even when their mod is missing, so the upload comes back
//           with the mod. Read when the profile's VendOS component loads, and added to the game's list in memory. An ID
//           that no item has matches nothing, as in the game
//  reset    a profile whose footlong.base/VendOS file is missing while TubeKit's record exists (the game made the profile
//           anew): the record is copied to TubeKit\Backups and starts empty
//  TubeKit's chip  a chip HubBackend made for mod items has its save component off, as a template copy's: the game's
//           part of every save leaves it out, and SaveForms' full pass switches it on and keeps it. A chip restored from
//           a full form whose items are all mods' is TubeKit's chip again
//
// Game side (v200596): CHIP (SaveState, RestoreState, SavedState.StoredItems), VendOS+VendOsSaveData.UploadedItems,
// VersionedJsonSaveComponent (ISaveComponent.Initialize, SaveToFile, LoadFromFile, FilePath), ExternalReference,
// SerializableObjectRoot.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using HarmonyLib;
using Newtonsoft.Json;
using NJArray = Newtonsoft.Json.Linq.JArray;
using NJObject = Newtonsoft.Json.Linq.JObject;
using VendOsData = Footlong.VendOS.VendOS.VendOsSaveData;

namespace TubeKit.Backend
{
    internal static class HubSaves
    {
        internal static Feature Chips = new Feature("Items.ChipSaves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal static Feature Uploads = new Feature("Items.UploadSaves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal const string RecordName = "Uploads.json.gz";
        internal const string RecordKind = "uploads";

        /// <summary>for the tests: mod IDs left out of chips' states, out of the uploads' writes, put back at a load, record writes</summary>
        internal static int ChipIdsLeftOut, UploadIdsLeftOut, UploadsPutBack, RecordsWritten, RecordsReset;
        /// <summary>for the tests: the record file of the last load or write</summary>
        internal static string LastRecord;

        static readonly ConditionalWeakTable<SerializableObjectRoot, object> ownChips = new ConditionalWeakTable<SerializableObjectRoot, object>();
        [ThreadStatic] static List<ExternalReference> heldOut;

        // ------------------------------------------------------------------------------------------------ boot
        /// <summary>stage 5a: the chip and upload guards, from ItemsBoot, whatever the switch</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            Chips = Try("Items.ChipSaves", h =>
            {
                var save = AccessTools.Method(typeof(CHIP), nameof(CHIP.SaveState), new[] { typeof(SaveStateContext) });
                var restore = AccessTools.Method(typeof(CHIP), nameof(CHIP.RestoreState), new[] { typeof(SaveStateContext), typeof(SavedStateBase) });
                if (save == null || restore == null) throw new MissingMethodException("CHIP", "SaveState and RestoreState");
                h.Patch(save, postfix: new HarmonyMethod(typeof(HubSaves), nameof(AfterChipSave)));
                h.Patch(restore, postfix: new HarmonyMethod(typeof(HubSaves), nameof(AfterChipRestore)));
            });
            Uploads = Try("Items.UploadSaves", h =>
            {
                var c = typeof(VersionedJsonSaveComponent);
                var write = AccessTools.Method(c, "Footlong.Save.ISaveComponent.SaveToFile", Type.EmptyTypes);
                var read = AccessTools.Method(c, "Footlong.Save.ISaveComponent.LoadFromFile", Type.EmptyTypes);
                var init = AccessTools.Method(c, "Footlong.Save.ISaveComponent.Initialize", new[] { typeof(ISaveDataScope), typeof(string) });
                if (write == null || read == null || init == null) throw new MissingMethodException("VersionedJsonSaveComponent", "ISaveComponent.Initialize, SaveToFile, and LoadFromFile");
                if (typeof(VendOsData).GetProperty(nameof(VendOsData.UploadedItems)) == null) throw new MissingMemberException("VendOsSaveData", "UploadedItems");
                h.Patch(write, prefix: new HarmonyMethod(typeof(HubSaves), nameof(BeforeWrite)),
                        postfix: new HarmonyMethod(typeof(HubSaves), nameof(AfterWrite)),
                        finalizer: new HarmonyMethod(typeof(HubSaves), nameof(PutBackAfterWrite)));
                h.Patch(read, postfix: new HarmonyMethod(typeof(HubSaves), nameof(AfterRead)));
                h.Patch(init, postfix: new HarmonyMethod(typeof(HubSaves), nameof(AfterInit)));
            });
        }

        static Feature Try(string name, Action<Harmony> apply)
        {
            var f = new Feature(name, FeatureState.Waiting);
            var h = new Harmony(TubeKitInfo.Guid + "/" + name);
            try
            {
                apply(h);
                f.SetAvailable();
            }
            catch (Exception e)
            {
                try { h.UnpatchSelf(); } catch (Exception) { }
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                f.SetUnavailable("this game build is not as TubeKit knows it (" + inner.GetType().Name + ": " + inner.Message + ")");
                KitLog.Warning($"{name} is off: {f.Reason}. A chip or an upload of a mod item could name it in the game's save.");
            }
            return f;
        }

        /// <summary>stage 5 is on: TubeKit's own record of uploads is kept</summary>
        static bool Recording => SaveSwitch.VaultBooted;

        // ------------------------------------------------------------------------------------------------ mod IDs
        /// <summary>
        /// true for a content ID the game's files must not name: of a module other than the game's own, or of an item a
        /// TubeKit mod registered (a mod may keep a content ID of the game's module)
        /// </summary>
        internal static bool IsModId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("extref://", StringComparison.Ordinal)) return false;
            string module = SaveNames.ModuleOf(id);
            if (module != null && module != VendoMath.GameModule) return true;
            foreach (var t in TemplateDefs.All()) if (t?.Pi != null && t.ContentId == id) return true;
            foreach (var mod in TubeMod.All) foreach (var it in mod.Vendo.Items) if (it.ContentId == id) return true;
            return false;
        }

        // ------------------------------------------------------------------------------------------------ chips
        /// <summary>HubBackend made this chip for mod items: its save component off, and known as TubeKit's</summary>
        internal static void MarkChip(CHIP chip)
        {
            if (chip == null) return;
            var s = chip.GetComponentInParent<SerializableObjectRoot>();
            if (s == null) return;
            s.enabled = false;
            ownChips.Remove(s);
            ownChips.Add(s, null);
        }

        /// <summary>true for the save component of a chip of TubeKit's (SaveForms switches it on for the full pass)</summary>
        internal static bool IsOwnChip(SerializableObjectRoot s)
        {
            return s != null && ownChips.TryGetValue(s, out _);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterChipSave(SavedStateBase __result)
        {
            try
            {
                if (!(__result is CHIP.SavedState st) || st.StoredItems == null || SaveForms.InFullPass) return;
                int before = st.StoredItems.Length;
                var kept = st.StoredItems.Where(r => !IsModId(r.RefId)).ToArray();
                if (kept.Length == before) return;
                st.StoredItems = kept;
                ChipIdsLeftOut += before - kept.Length;
                SaveForms.MarkTouched();
                KitLog.Detail($"items: a chip's save leaves out {before - kept.Length} mod item(s)");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-chipsave", "TubeKit could not check a chip's save for mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>a chip restored with only mods' items in its state (TubeKit's chip, from a full form) is TubeKit's chip again</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterChipRestore(CHIP __instance, SavedStateBase obj)
        {
            try
            {
                if (!(obj is CHIP.SavedState st) || st.StoredItems == null || st.StoredItems.Length == 0 || __instance == null) return;
                if (!st.StoredItems.All(r => IsModId(r.RefId))) return;
                var chip = __instance;
                // after the game's restore of the group is done: its own steps still use the save component
                Host.Post(() => { if (chip != null) MarkChip(chip); });
            }
            catch (Exception e) { KitLog.WarningOnce("tk-chiprestore", "TubeKit could not check a restored chip: " + e.GetType().Name + ": " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ uploads
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeWrite(VersionedJsonSaveComponent __instance)
        {
            heldOut = null;
            try
            {
                if (!(__instance is VendOsData d) || d.UploadedItems == null) return;
                var mods = d.UploadedItems.Where(r => IsModId(r.RefId)).ToList();
                if (mods.Count == 0) return;
                foreach (var r in mods) d.UploadedItems.Remove(r);
                heldOut = mods;
                UploadIdsLeftOut += mods.Count;
            }
            catch (Exception e) { KitLog.WarningOnce("tk-uploadwrite", "TubeKit could not check the uploaded items for mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterWrite(VersionedJsonSaveComponent __instance)
        {
            try
            {
                if (!Recording || !(__instance is VendOsData)) return;
                string record = RecordFor(((ISaveComponent)__instance).FilePath);
                if (record == null) return;
                var ids = heldOut?.Select(r => r.RefId).ToList() ?? new List<string>();
                if (ids.Count == 0 && !File.Exists(record)) return;
                var have = ReadRecord(record);
                int before = have.Count;
                foreach (var id in ids) if (!have.Contains(id)) have.Add(id);
                LastRecord = record;
                if (have.Count == before && File.Exists(record)) return;
                WriteRecord(record, have);
                RecordsWritten++;
                KitLog.Info($"items: {have.Count - before} uploaded mod item(s) kept in {record}, out of the game's own file");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-uploadrecord", "TubeKit could not keep the uploaded mod items: " + e.GetType().Name + ": " + e.Message); }
        }

        static Exception PutBackAfterWrite(VersionedJsonSaveComponent __instance, Exception __exception)
        {
            try
            {
                if (heldOut != null && __instance is VendOsData d)
                    foreach (var r in heldOut) d.UploadedItems.Add(r);
            }
            catch (Exception e) { KitLog.WarningOnce("tk-uploadback", "TubeKit could not put the uploaded mod items back in memory: " + e.GetType().Name + ": " + e.Message); }
            heldOut = null;
            return __exception;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterRead(VersionedJsonSaveComponent __instance)
        {
            try
            {
                if (!Recording || !(__instance is VendOsData d) || d.UploadedItems == null) return;
                string record = RecordFor(((ISaveComponent)__instance).FilePath);
                if (record == null || !File.Exists(record)) return;
                LastRecord = record;
                int n = 0;
                foreach (var id in ReadRecord(record))
                    if (d.UploadedItems.Add(ExternalReference.Create(id))) n++;
                UploadsPutBack += n;
                KitLog.Info($"items: {n} uploaded mod item(s) put back from {record}");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-uploadread", "TubeKit could not read its record of uploaded mod items: " + e.GetType().Name + ": " + e.Message + ". The game's own uploads are used."); }
        }

        /// <summary>a profile the game makes anew: TubeKit's record of it is copied to the backups and starts empty</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void AfterInit(VersionedJsonSaveComponent __instance)
        {
            try
            {
                if (!Recording || !(__instance is VendOsData)) return;
                string file = ((ISaveComponent)__instance).FilePath;
                string record = RecordFor(file);
                if (record == null || File.Exists(file) || !File.Exists(record)) return;
                string profile = SaveBackups.ProfileFolder(file, out string rel);
                string dest = Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Backups", DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-uploads", "TubeKit", "Saves", rel, "tubekit");
                Directory.CreateDirectory(dest);
                File.Copy(record, Path.Combine(dest, RecordName), true);
                File.Delete(record);
                RecordsReset++;
                KitLog.Info($"items: the game made {rel} anew, so TubeKit's record of its uploaded mod items starts empty. The old one is in {dest}");
            }
            catch (Exception e) { KitLog.WarningOnce("tk-uploadreset", "TubeKit could not start its record of uploads anew: " + e.GetType().Name + ": " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ the record file
        /// <summary>TubeKit's record of a profile's uploads, for the game's VendOS file, or null outside a profile folder</summary>
        internal static string RecordFor(string gameFile)
        {
            string profile = SaveBackups.ProfileFolder(gameFile, out string rel);
            if (profile == null) return null;
            return Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", rel, "tubekit", RecordName);
        }

        /// <summary>the IDs a record holds, in its order; empty when it is missing. Throws when it cannot be read</summary>
        internal static List<string> ReadRecord(string path)
        {
            var list = new List<string>();
            if (!File.Exists(path)) return list;
            NJObject doc;
            using (var fs = File.OpenRead(path))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(gz, Encoding.UTF8))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
                doc = NJObject.Load(jr);
            if ((int?)doc["format"] != 1 || (string)doc["kind"] != RecordKind || !(doc["items"] is NJArray a))
                throw new InvalidDataException(path + " is not TubeKit's record of uploads");
            foreach (var t in a)
            {
                string id = (string)t;
                if (!string.IsNullOrEmpty(id) && !list.Contains(id)) list.Add(id);
            }
            return list;
        }

        internal static void WriteRecord(string path, List<string> ids)
        {
            var doc = new NJObject
            {
                ["format"] = 1,
                ["kind"] = RecordKind,
                ["tubekit"] = TubeKitInfo.Version,
                ["items"] = new NJArray(ids.Cast<object>().ToArray()),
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
        }
    }
}
