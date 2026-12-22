// A worn glove of a TubeKit mod, worn again: after every Player.Start of the session, and after a restart. The game
// keeps the worn cosmetics in its profile's Cosmetics data (footlong.base/Cosmetics) as saved objects, and a template
// item's save component is off, so the game writes an empty entry for a mod glove and restores nothing at the next
// scene. TubeKit keeps the worn mod gloves in a record of its own instead, and the game's data never names one.
//
//  record  TubeKit\Saves\SaveData\Profile<N>\tubekit\Gloves.json beside the game's profile (SaveBackups.ProfileFolder),
//          and the same in memory for the session: each glove slot's content ID, left and right, or null. Never read by
//          the game
//  save    a postfix on Player.SaveCosmetics, which the wrist menu calls at each glove equipped or taken off: a slot that
//          holds a mod glove is written into the record, and its entry in the game's data (State null) is taken out. A
//          slot that holds a game glove clears the record's side. An empty slot clears it too, unless the record names a
//          glove whose mod is not installed now: that one comes back with its mod
//  load    a postfix on Player.LoadCosmetics, which Player.Start calls after the game emptied the cosmetic slots and
//          restored its own: each empty glove slot whose record names a mod glove that can be built gets a new one,
//          stored as the game stores a restored cosmetic (WearableSlot.Store, no ease, its transform ignored). The
//          GloveSwitchers and the wrist menu then dress the hands from the slot as for any glove. A glove whose mod is
//          gone: nothing, and no line in the log. One that is not registered yet is worn when it is, within 30 seconds
// A fault here is caught and logged once: the game's own cosmetics are then as the game keeps them.
//
// Game side (v200599): Player (SaveCosmetics, LoadCosmetics, wearableSlots, _cosmeticsSaveLocation,
// PlayerCosmeticsSaveData.EquippedCosmetics), Player.WearableSlots (gloveLeft, gloveRight), WearableSlot (Occupied,
// Storage, Store), SavedPlayerState.SavedWearableSlot (Slot, GloveHand, State), ISaveDataScope (GetOrCreateComponent,
// GetFilePath), VersionedJsonSaveComponent.SetDirty, Wearable (Def, storable), RecompPaths.PersistentDataPath.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
using UnityEngine;
using NJObject = Newtonsoft.Json.Linq.JObject;

namespace TubeKit.Backend
{
    internal static class GloveSaves
    {
        internal static readonly Feature Status = new Feature("Items.GloveSaves", FeatureState.NotImplemented, TubeFeatures.NotYet);
        internal const string RecordName = "Gloves.json", RecordKind = "gloves";
        internal const float WaitSeconds = 30f;
        /// <summary>for the tests: records written, gloves worn again, the game's entries taken out</summary>
        internal static int Saved, Worn, TakenOut;

        static Type dataType;
        static FieldInfo location;
        static PropertyInfo equipped;
        static MethodInfo getComponent;
        /// <summary>the record of each profile in memory, by its file's path ("" outside a profile): [left, right]</summary>
        static readonly Dictionary<string, string[]> records = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Boot()
        {
            var h = new Harmony(TubeKitInfo.Guid + "/Items.Gloves");
            var save = AccessTools.Method(typeof(Player), nameof(Player.SaveCosmetics), Type.EmptyTypes) ?? throw new MissingMethodException("Player", "SaveCosmetics");
            var load = AccessTools.Method(typeof(Player), nameof(Player.LoadCosmetics), Type.EmptyTypes) ?? throw new MissingMethodException("Player", "LoadCosmetics");
            if (AccessTools.Field(typeof(Player.WearableSlots), "gloveLeft") == null || AccessTools.Field(typeof(Player.WearableSlots), "gloveRight") == null)
                throw new MissingFieldException("Player.WearableSlots", "gloveLeft");
            // the game's Cosmetics data, found by shape: without it the game keeps an empty entry for a mod glove, which it
            // skips at a load with a warning of its own
            dataType = typeof(Player).GetNestedType("PlayerCosmeticsSaveData", BindingFlags.NonPublic | BindingFlags.Public);
            location = AccessTools.Field(typeof(Player), "_cosmeticsSaveLocation");
            equipped = dataType?.GetProperty("EquippedCosmetics");
            var gen = typeof(ISaveDataScope).GetMethod(nameof(ISaveDataScope.GetOrCreateComponent), new[] { typeof(string), typeof(string) });
            getComponent = dataType != null && gen != null && gen.IsGenericMethodDefinition ? gen.MakeGenericMethod(dataType) : null;
            if (location == null || equipped == null || getComponent == null)
                KitLog.Info("items: the game's Cosmetics data was not found, so it keeps an empty entry for a worn mod glove");
            h.Patch(save, postfix: new HarmonyMethod(typeof(GloveSaves), nameof(AfterSave)));
            h.Patch(load, postfix: new HarmonyMethod(typeof(GloveSaves), nameof(AfterLoad)));
            Status.SetAvailable();
        }

        /// <summary>from ItemsBoot when Boot threw: gloves are worn until the next scene only</summary>
        internal static void Off(string why)
        {
            Status.SetUnavailable(why);
            KitLog.Warning("TubeKit cannot keep a worn mod glove on after a scene change (" + why + "). The glove comes off at the next level.");
        }

        // ------------------------------------------------------------------------------------------------ which glove
        /// <summary>the mod glove a slot holds, or null (empty, or a game glove)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static TemplateItem ModGlove(WearableSlot slot)
        {
            if (slot == null || !slot.Occupied) return null;
            var def = slot.Storage.storable?.wearable?.Def;
            var item = def != null ? def.Item : null;
            var t = TemplateDefs.Of(item);
            return t != null && t.Kind == ItemKind.Gloves ? t : null;
        }

        /// <summary>the template glove registered under a content ID, or null (its mod is not installed now)</summary>
        internal static TemplateItem ByContentId(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (var t in TemplateDefs.All())
                if (t.Kind == ItemKind.Gloves && t.ContentId == id) return t;
            return null;
        }

        static WearableSlot Slot(Player p, int side) => side == 0 ? p.wearableSlots.gloveLeft : p.wearableSlots.gloveRight;

        // ------------------------------------------------------------------------------------------------ save
        static void AfterSave(Player __instance)
        {
            try { Save(__instance); }
            catch (Exception e) { KitLog.WarningOnce("tk-glovesave", "TubeKit could not keep the worn mod gloves: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Save(Player p)
        {
            if (p == null || p.wearableSlots == null) return;
            string path = RecordPath();
            var rec = Read(path);
            var next = (string[])rec.Clone();
            var mods = new TemplateItem[2];
            for (int side = 0; side < 2; side++)
            {
                var slot = Slot(p, side);
                mods[side] = ModGlove(slot);
                if (mods[side] != null) next[side] = mods[side].ContentId;
                else if (slot != null && slot.Occupied) next[side] = null;           // a game glove
                else if (next[side] != null && ByContentId(next[side]) != null) next[side] = null;   // taken off
            }
            if (mods[0] != null || mods[1] != null) TakeOutOfGameData(mods);
            if (next[0] == rec[0] && next[1] == rec[1]) return;
            Write(path, next);
            Saved++;
        }

        /// <summary>the game's entries of the glove slots that hold a mod glove: their State is null, and they are taken out</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void TakeOutOfGameData(TemplateItem[] mods)
        {
            if (location == null || equipped == null || getComponent == null || SaveManager.CurrentProfile == null) return;
            var loc = (NamespacedName)location.GetValue(null);
            var data = getComponent.Invoke(SaveManager.CurrentProfile, new object[] { loc.Namespace, loc.Name });
            if (!(equipped.GetValue(data) is List<SavedPlayerState.SavedWearableSlot> list)) return;
            int n = list.RemoveAll(e => e != null && e.Slot == ItemWearableDef.Slot.Gloves && e.State == null
                                        && mods[e.GloveHand == Footlong.Input.XRHand.Left ? 0 : 1] != null);
            if (n == 0) return;
            TakenOut += n;
            (data as VersionedJsonSaveComponent)?.SetDirty();
        }

        // ------------------------------------------------------------------------------------------------ load
        static void AfterLoad(Player __instance)
        {
            try { Load(__instance); }
            catch (Exception e) { KitLog.WarningOnce("tk-gloveload", "TubeKit could not put the worn mod gloves back on: " + e.GetType().Name + ": " + e.Message); }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Load(Player p)
        {
            if (p == null || p.wearableSlots == null || !ItemFeatures.Gloves.IsAvailable) return;
            var rec = Read(RecordPath());
            for (int side = 0; side < 2; side++)
            {
                var t = ByContentId(rec[side]);
                if (t == null) continue;   // its mod is not installed now: the hand stays as the game left it
                if (!WearNow(p, side, t) && Waiting(t)) Host.Run(WearLater(p, side, t));
            }
        }

        /// <summary>true while the item is not up yet but can be (the content system, its registration, its skin)</summary>
        static bool Waiting(TemplateItem t) => t.Why == null && t.Mod.Status.State != FeatureState.Off && ItemFeatures.Gloves.IsAvailable && TemplateDefs.Problem(t) != null;

        static IEnumerator WearLater(Player p, int side, TemplateItem t)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < WaitSeconds)
            {
                yield return null;
                if (p == null) yield break;
                bool done = false;
                try { done = !Waiting(t) && (TemplateDefs.Problem(t) != null || WearNow(p, side, t)); }
                catch (Exception e) { t.Mod.Log.WarningOnce("tk-glovelater:" + t.Pi.Id, $"{t.What} could not be put back on: {e.GetType().Name}: {e.Message}."); yield break; }
                if (done) yield break;
            }
        }

        /// <summary>the glove into the empty slot, now. False when it cannot be built now or the slot is taken</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool WearNow(Player p, int side, TemplateItem t)
        {
            var slot = Slot(p, side);
            if (slot == null || slot.Occupied || TemplateDefs.Problem(t) != null) return false;
            var go = TemplateCopy.SpawnNow(t, p.transform.position, Quaternion.identity, out var why);
            if (go == null)
            {
                t.Mod.Log.WarningOnce("tk-glovewear:" + t.Pi.Id, $"{t.What} could not be put back on: {VendoBackend.Plain(why ?? "it was not made")}.");
                return true;
            }
            var w = go.GetComponent<Wearable>();
            if (w == null || w.storable == null)
            {
                UnityEngine.Object.Destroy(go);
                return true;
            }
            slot.Store(w.storable, false, true);
            if (!slot.Occupied || ModGlove(slot) != t)
            {
                if (go != null && !slot.Occupied) UnityEngine.Object.Destroy(go);
                t.Mod.Log.WarningOnce("tk-glovestore:" + t.Pi.Id, $"{t.What} could not be put back on: its glove slot did not take it.");
                return true;
            }
            Worn++;
            KitLog.Detail($"items: {t.What} is worn again on the {(side == 0 ? "left" : "right")} glove slot");
            return true;
        }

        // ------------------------------------------------------------------------------------------------ the record
        /// <summary>TubeKit's record of the current profile, or "" when there is no profile folder (memory only)</summary>
        internal static string RecordPath()
        {
            try
            {
                var scope = SaveManager.CurrentProfile;
                if (scope == null) return "";
                string game = scope.GetFilePath("footlong.base", "Cosmetics") + ".json.gz";
                string profile = SaveBackups.ProfileFolder(game, out string rel);
                if (profile == null) return "";
                return Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", rel, "tubekit", RecordName);
            }
            catch (Exception) { return ""; }
        }

        /// <summary>the record [left, right], from memory, else from its file, else empty. Never null</summary>
        internal static string[] Read(string path)
        {
            lock (records)
                if (records.TryGetValue(path, out var have)) return (string[])have.Clone();
            var rec = new string[2];
            if (path.Length > 0 && File.Exists(path))
            {
                try
                {
                    var doc = NJObject.Parse(File.ReadAllText(path, Encoding.UTF8));
                    if ((int?)doc["format"] == 1 && (string)doc["kind"] == RecordKind)
                    {
                        rec[0] = (string)doc["left"];
                        rec[1] = (string)doc["right"];
                    }
                }
                catch (Exception e) { KitLog.WarningOnce("tk-gloverecord", "TubeKit's record of worn mod gloves could not be read (" + e.Message + "), so none is put back on."); }
            }
            lock (records) records[path] = (string[])rec.Clone();
            return rec;
        }

        static void Write(string path, string[] rec)
        {
            lock (records) records[path] = (string[])rec.Clone();
            if (path.Length == 0) return;
            if (rec[0] == null && rec[1] == null && !File.Exists(path)) return;
            var doc = new NJObject { ["format"] = 1, ["kind"] = RecordKind, ["tubekit"] = TubeKitInfo.Version, ["left"] = rec[0], ["right"] = rec[1] };
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, doc.ToString(Formatting.Indented) + "\n", new UTF8Encoding(false));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>tests only: the record of the current profile in memory and in its file</summary>
        internal static void SetForTests(string left, string right) => Write(RecordPath(), new[] { left, right });
    }
}
