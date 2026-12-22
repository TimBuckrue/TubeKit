// Custom campaigns and the game's own save files: the game's
// files never name a campaign, a loadout, or a game mode of TubeKit's, and the plain game loads every save.
//
//  FacilityPrefs          the panel writes the picked campaign, loadout, and free play level when a screen closes. At the
//                         write, a content ID of a mod there is written empty (the plain game then picks its defaults, as
//                         for a new profile) and put back in memory after. TubeKit's record keeps the real pick, and
//                         CampaignHooks puts it back on the panel when a screen opens
//  FacilityRunInProgress  a custom run is never saved to resume (its mode has save and quit off, and CampaignHooks stops
//                         SaveInProgressRun). At the write, a run that names a mod's campaign or mode is written as none
//  FacilityRunHistory, PlayStats, Flags   CampaignHooks keeps runs of TubeKit's out, and the mode has campaign progress
//                         off
//  TubeKit's record       TubeKit\Saves\SaveData\Profile<N>\tubekit\Campaigns.json.gz: the last pick on each screen, and per
//                         campaign its runs, deaths, finishes, deepest stage, and best score. Never read by the game
//
// Game side (v200596): VersionedJsonSaveComponent (ISaveComponent.SaveToFile), FacilityPanel.FacilityPrefsSaveData,
// Facility.InProgressRunSaveData, SaveManager.CurrentProfile.GetFilePath.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using HarmonyLib;
using Newtonsoft.Json;
using NJObject = Newtonsoft.Json.Linq.JObject;

namespace TubeKit.Backend
{
    internal static class CampaignSaves
    {
        internal const string RecordName = "Campaigns.json.gz";
        internal const string RecordKind = "campaigns";
        static readonly string[] PrefsFields = { "campaignCampaign", "campaignLoadout", "freeplayCampaign", "freeplayLoadout", "freeplayLevel" };

        /// <summary>the player's last picks of TubeKit's campaigns, by content ID</summary>
        internal sealed class Choice
        {
            internal string Campaign, Loadout, FreePlayCampaign, FreePlayLoadout;
            internal int FreePlayStage;
        }

        /// <summary>a campaign's record</summary>
        internal sealed class Tally
        {
            internal int Runs, Deaths, Finishes, DeepestStage, BestScore;
        }

        // ------------------------------------------------------------------------------------------------ the guard
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(Harmony h)
        {
            var write = AccessTools.Method(typeof(VersionedJsonSaveComponent), "Footlong.Save.ISaveComponent.SaveToFile", Type.EmptyTypes)
                        ?? throw new MissingMethodException("VersionedJsonSaveComponent", "ISaveComponent.SaveToFile");
            foreach (var f in PrefsFields)
                if (typeof(FacilityPanel.FacilityPrefsSaveData).GetField(f) == null) throw new MissingFieldException("FacilityPrefsSaveData", f);
            if (typeof(Facility.InProgressRunSaveData).GetField(nameof(Facility.InProgressRunSaveData.run)) == null) throw new MissingFieldException("InProgressRunSaveData", "run");
            h.Patch(write, prefix: new HarmonyMethod(typeof(CampaignSaves), nameof(BeforeWrite)), finalizer: new HarmonyMethod(typeof(CampaignSaves), nameof(AfterWrite)));
        }

        /// <summary>true for a content ID the game's files must not name: of a module other than the game's own</summary>
        internal static bool IsModId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("extref://", StringComparison.Ordinal)) return false;
            string rest = id.Substring("extref://".Length);
            int slash = rest.IndexOf('/');
            string module = slash < 0 ? rest : rest.Substring(0, slash);
            return module != CampaignRules.GameModule;
        }

        sealed class Held
        {
            internal readonly List<KeyValuePair<string, ExternalReference>> Prefs = new List<KeyValuePair<string, ExternalReference>>();
            internal FacilityRun Run;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void BeforeWrite(VersionedJsonSaveComponent __instance, out object __state)
        {
            __state = null;
            try
            {
                if (__instance is FacilityPanel.FacilityPrefsSaveData p)
                {
                    Held held = null;
                    foreach (var f in PrefsFields)
                    {
                        var fi = typeof(FacilityPanel.FacilityPrefsSaveData).GetField(f);
                        var r = (ExternalReference)fi.GetValue(p);
                        if (!IsModId(r.RefId)) continue;
                        held = held ?? new Held();
                        held.Prefs.Add(new KeyValuePair<string, ExternalReference>(f, r));
                        fi.SetValue(p, ExternalReference.Empty);
                    }
                    if (held != null) CampaignSystem.PrefsGuarded++;
                    __state = held;
                    SaveChoice(((ISaveComponent)__instance).FilePath);
                }
                else if (__instance is Facility.InProgressRunSaveData d && d.run?.config != null)
                {
                    var c = d.run.config;
                    if (IsModId(c.campaign.RefId) || IsModId(c.mode.RefId) || IsModId(c.loadout.RefId))
                    {
                        __state = new Held { Run = d.run };
                        d.run = null;
                        CampaignSystem.InProgressKeptOut++;
                        KitLog.Info("campaigns: a run of a custom campaign is kept out of the game's file of a run in progress");
                    }
                }
            }
            catch (Exception e) { KitLog.WarningOnce("tk-campaign-prefs", "TubeKit could not check the Facility panel's save for custom campaigns: " + e.GetType().Name + ": " + e.Message); }
        }

        static Exception AfterWrite(VersionedJsonSaveComponent __instance, object __state, Exception __exception)
        {
            try
            {
                if (__state is Held held)
                {
                    if (__instance is FacilityPanel.FacilityPrefsSaveData p)
                        foreach (var kv in held.Prefs) typeof(FacilityPanel.FacilityPrefsSaveData).GetField(kv.Key).SetValue(p, kv.Value);
                    else if (__instance is Facility.InProgressRunSaveData d && held.Run != null) d.run = held.Run;
                }
            }
            catch (Exception e) { KitLog.WarningOnce("tk-campaign-prefsback", "TubeKit could not put the panel's picks back in memory: " + e.GetType().Name + ": " + e.Message); }
            return __exception;
        }

        // ------------------------------------------------------------------------------------------------ the record
        /// <summary>TubeKit's record for the profile of a game file, or null outside a profile folder</summary>
        internal static string RecordFor(string gameFile)
        {
            string profile = SaveBackups.ProfileFolder(gameFile, out string rel);
            if (profile == null) return null;
            return Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", rel, "tubekit", RecordName);
        }

        static string CurrentRecord()
        {
            try { return RecordFor(SaveManager.CurrentProfile.GetFilePath("footlong.base", "FacilityPrefs") + ".json.gz"); }
            catch (Exception) { return null; }
        }

        internal static NJObject ReadRecord(string path)
        {
            if (path == null || !File.Exists(path)) return null;
            using (var fs = File.OpenRead(path))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(gz, Encoding.UTF8))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
            {
                var doc = NJObject.Load(jr);
                if ((int?)doc["format"] != 1 || (string)doc["kind"] != RecordKind) throw new InvalidDataException(path + " is not TubeKit's record of campaigns");
                return doc;
            }
        }

        static void WriteRecord(string path, NJObject doc)
        {
            doc["format"] = 1;
            doc["kind"] = RecordKind;
            doc["tubekit"] = TubeKitInfo.Version;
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

        static NJObject Fresh() => new NJObject { ["format"] = 1, ["kind"] = RecordKind, ["tubekit"] = TubeKitInfo.Version, ["choice"] = new NJObject(), ["campaigns"] = new NJObject() };

        /// <summary>the picks on the panel now, kept in TubeKit's record (from the panel's write of its own prefs)</summary>
        static void SaveChoice(string gameFile)
        {
            var c = CampaignHooks.CurrentChoice();
            string path = RecordFor(gameFile);
            if (path == null || c == null) return;
            var doc = Safe.Run(null, "reading TubeKit's record of campaigns", () => ReadRecord(path), null);
            if (doc == null && c.Campaign == null && c.FreePlayCampaign == null) return;
            doc = doc ?? Fresh();
            var choice = new NJObject();
            if (c.Campaign != null) { choice["campaign"] = c.Campaign; choice["loadout"] = c.Loadout; }
            if (c.FreePlayCampaign != null) { choice["freePlayCampaign"] = c.FreePlayCampaign; choice["freePlayLoadout"] = c.FreePlayLoadout; choice["freePlayStage"] = c.FreePlayStage; }
            if (JToken(doc["choice"]) == choice.ToString(Formatting.None) && File.Exists(path)) return;
            doc["choice"] = choice;
            WriteRecord(path, doc);
        }

        static string JToken(object t) => t is Newtonsoft.Json.Linq.JToken j ? j.ToString(Formatting.None) : null;

        /// <summary>the last picks TubeKit's record holds for the current profile, or null</summary>
        internal static Choice ReadChoice()
        {
            var doc = Safe.Run(null, "reading TubeKit's record of campaigns", () => ReadRecord(CurrentRecord()), null);
            if (!(doc?["choice"] is NJObject o)) return null;
            return new Choice
            {
                Campaign = (string)o["campaign"],
                Loadout = (string)o["loadout"],
                FreePlayCampaign = (string)o["freePlayCampaign"],
                FreePlayLoadout = (string)o["freePlayLoadout"],
                FreePlayStage = (int?)o["freePlayStage"] ?? 0,
            };
        }

        /// <summary>a campaign's record for the current profile, or a new one</summary>
        internal static Tally ReadTally(string campaignId)
        {
            var doc = Safe.Run(null, "reading TubeKit's record of campaigns", () => ReadRecord(CurrentRecord()), null);
            var o = (doc?["campaigns"] as NJObject)?[campaignId] as NJObject;
            if (o == null) return new Tally();
            return new Tally { Runs = (int?)o["runs"] ?? 0, Deaths = (int?)o["deaths"] ?? 0, Finishes = (int?)o["finishes"] ?? 0,
                               DeepestStage = (int?)o["deepestStage"] ?? 0, BestScore = (int?)o["bestScore"] ?? 0 };
        }

        static void Update(string campaignId, Action<Tally> change)
        {
            Safe.Run(null, "keeping TubeKit's record of campaigns", () =>
            {
                string path = CurrentRecord();
                if (path == null) return;
                var doc = ReadRecord(path) ?? Fresh();
                var t = ReadTally(campaignId);
                change(t);
                var all = doc["campaigns"] as NJObject ?? new NJObject();
                all[campaignId] = new NJObject { ["runs"] = t.Runs, ["deaths"] = t.Deaths, ["finishes"] = t.Finishes, ["deepestStage"] = t.DeepestStage, ["bestScore"] = t.BestScore };
                doc["campaigns"] = all;
                WriteRecord(path, doc);
            });
        }

        internal static void CountRun(string campaignId) => Update(campaignId, t => t.Runs++);

        internal static void CountEnd(string campaignId, bool died, bool finished, int stage, int score) => Update(campaignId, t =>
        {
            if (died) t.Deaths++;
            if (finished) t.Finishes++;
            if (stage > t.DeepestStage) t.DeepestStage = stage;
            if (score > t.BestScore) t.BestScore = score;
        });
    }
}
