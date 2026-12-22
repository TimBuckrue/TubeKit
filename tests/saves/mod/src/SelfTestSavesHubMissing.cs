// Suite "hub-missing": the restart of a save made by hub-upload (tests\hub\mod) with TubeKit but without the mod whose
// item was uploaded (stage 5 of mod items in saves). Started by tests\saves\run_pair.py with
// --saves of that run's data folder and tests\hub\mod\config (mod items in saves on), this mod and TubeKit only:
//   TubeKit's record of the profile's uploads still keeps HubMag, and the upload is in memory, where it matches no item
//   the game's file of uploads names no mod item, read and written again
//   after the game writes the profile again, the record still keeps HubMag: it comes back when the mod does
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Content;
using TubeKit;
using UnityEngine;
using VendOsData = Footlong.VendOS.VendOS.VendOsSaveData;

namespace TubeKitSavesTest
{
    internal static class HubMissingSuite
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Assembly Kit = typeof(TubeMod).Assembly;

        static Type T(string n) => Kit.GetType("TubeKit.Backend." + n);
        static object Call(string type, string method, params object[] args) =>
            T(type).GetMethods(Any).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);

        static string GameFile()
        {
            try
            {
                string file = SaveManager.CurrentProfile.GetFilePath("footlong.base", "VendOS") + ".json.gz";
                if (!File.Exists(file)) return null;
                using (var fs = File.OpenRead(file))
                using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
                using (var sr = new StreamReader(gz)) return sr.ReadToEnd();
            }
            catch (Exception) { return null; }
        }

        static bool IsHubMag(string id) => id != null && id.StartsWith("extref://tubekit.test.hub", StringComparison.Ordinal) && id.EndsWith("/Item/HubMag", StringComparison.Ordinal);

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SavesSuite.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? "");
            if (why != null) yield break;
            run.Check("the Hub test mod is not loaded", !TubeMod.All.Any(m => m.Guid == "tubekit.test.hub"), string.Join(", ", TubeMod.All.Select(m => m.Guid)));

            run.Stage("the uploads without the mod", 120f);
            string record = (string)Call("HubSaves", "RecordFor", SaveManager.CurrentProfile.GetFilePath("footlong.base", "VendOS") + ".json.gz");
            var kept = record != null && File.Exists(record) ? (List<string>)Call("HubSaves", "ReadRecord", record) : new List<string>();
            run.Check("TubeKit's record of the profile's uploads still keeps HubMag", kept.Any(IsHubMag), record + ": " + string.Join(" ", kept));
            var data = SaveManager.CurrentProfile.GetOrCreateComponent<VendOsData>("footlong.base", "VendOS");
            var mine = data.UploadedItems.FirstOrDefault(r => IsHubMag(r.RefId));
            bool resolves = false;
            try { resolves = mine.RefId != null && ExternalReference<ItemDef>.Create(mine.RefId).GetAsset() != null; } catch (Exception) { }
            run.Check("the upload is in memory, where it matches no item", mine.RefId != null && !resolves, mine.RefId ?? "not in memory");
            string file = GameFile() ?? "";
            run.Check("the game's file of uploads names no mod item", file.Length > 0 && !file.Contains("tubekit.test."), file.Length > 300 ? file.Substring(0, 300) : file);

            data.SaveImmediate();
            yield return run.WaitGame(0.5f);
            file = GameFile() ?? "";
            kept = record != null && File.Exists(record) ? (List<string>)Call("HubSaves", "ReadRecord", record) : new List<string>();
            run.Check("written again without the mod: the game's file names no mod item, and the record still keeps HubMag",
                      file.Length > 0 && !file.Contains("tubekit.test.") && kept.Any(IsHubMag), string.Join(" ", kept));
        }

    }
}
