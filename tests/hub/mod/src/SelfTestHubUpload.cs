// Suites "hub-upload" and "hub-upload-restart", stage 5 of mod items in saves: an upload of a mod item, kept in
// TubeKit's own record and never in the game's file. They run only as steps of tests\saves\run_pair.py, with
// tests\hub\mod\config (mod items in saves on from the start, since the record is read when the profile loads):
//   hub-upload          the ChipR's upload as the game makes it (UploadPanel: each item's content ID added to the
//                       profile's VendOS component, then SetDirtyAndSave), for HubMag and a game item. The game's file
//                       keeps the game item and leaves HubMag out, TubeKit's record keeps HubMag, and both stay in memory
//   hub-upload-restart  the game started again on that save folder: the record is read with the profile, HubMag is
//                       uploaded again in memory, and the Hub's VendO (the range's made to charge as the Hub's) lists and
//                       sells it at level 1, below its unlock level, as an upload. HubHalf, not uploaded, is not listed.
//                       The item's page shows it with its price, counted on a picture
// run_pair.py then starts the same folder with TubeKit and without this mod (suite hub-missing of tests\saves\mod), and
// without TubeKit (the plain check). This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Footlong;
using Footlong.Content;
using Footlong.VendOS.ItemSpawner;
using TMPro;
using TubeKit;
using UnityEngine;
using VendOsData = Footlong.VendOS.VendOS.VendOsSaveData;

namespace TubeKitHubTest
{
    internal static class UploadSuite
    {
        static SelfTestRun R;

        static IEnumerator Begin(SelfTestRun run, Action<bool> done)
        {
            R = run;
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = Hub.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? "");
            bool on = (bool)Hub.Static("HubBackend", "Selling");
            run.Check("mod items in saves are on from the start (the pair's config)", on, "Selling " + on);
            done(why == null && on);
        }

        static string RecordPath() =>
            (string)Hub.Call("HubSaves", "RecordFor", SaveManager.CurrentProfile.GetFilePath("footlong.base", "VendOS") + ".json.gz");

        static VendOsData Data() => SaveManager.CurrentProfile.GetOrCreateComponent<VendOsData>("footlong.base", "VendOS");

        // ------------------------------------------------------------------------------------------------ the upload
        public static IEnumerator Run(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            run.Stage("the upload", 120f);
            var data = Data();
            var mag = Hub.Def("HubMag");
            var g17 = Hub.Def("G17Gen3");
            if (!run.Check("the profile's VendOS component and the items are there", data != null && mag != null && g17 != null, $"VendOS {data != null}, HubMag {mag != null}, G17Gen3 {g17 != null}")) yield break;
            // as UploadPanel does: the content IDs into the uploaded items, then the profile written
            data.UploadedItems.Add(mag.RefId);
            data.UploadedItems.Add(g17.RefId);
            data.SetDirtyAndSave();
            yield return run.WaitGame(1f);
            data.SaveImmediate();
            yield return run.WaitGame(0.5f);
            string file = Hub.ProfileFile("VendOS") ?? "";
            run.Check("the game's file of uploads keeps the game item and leaves HubMag out", file.Contains(g17.RefId.RefId) && !file.Contains(Hub.Id("HubMag")),
                      file.Length > 300 ? file.Substring(0, 300) : file);
            string record = RecordPath();
            var kept = record != null && File.Exists(record) ? (List<string>)Hub.Call("HubSaves", "ReadRecord", record) : new List<string>();
            run.Check("TubeKit's record of the profile's uploads keeps HubMag and not the game item", kept.Contains(Hub.Id("HubMag")) && !kept.Contains(g17.RefId.RefId),
                      record + ": " + string.Join(" ", kept));
            run.Check("both stay uploaded in memory", data.UploadedItems.Contains(mag.RefId) && data.UploadedItems.Contains(g17.RefId), string.Join(" ", data.UploadedItems.Select(r => Hub.Tail(r.RefId))));
        }

        // ------------------------------------------------------------------------------------------------ the restart
        public static IEnumerator Restart(SelfTestRun run)
        {
            bool ok = false;
            yield return Begin(run, x => ok = x);
            if (!ok) yield break;
            run.Stage("the uploads after a restart", 120f);
            var data = Data();
            var mag = Hub.Def("HubMag");
            var half = Hub.Def("HubHalf");
            var g17 = Hub.Def("G17Gen3");
            string file = Hub.ProfileFile("VendOS") ?? "";
            run.Check("the game's file of uploads, as the game read it: the game item, and no mod item", file.Contains(g17.RefId.RefId) && !file.Contains("tubekit.test."),
                      file.Length > 300 ? file.Substring(0, 300) : file);
            run.Check("HubMag is uploaded again in memory from TubeKit's record, and the game item from the game's file",
                      data != null && data.UploadedItems.Contains(mag.RefId) && data.UploadedItems.Contains(g17.RefId) && !data.UploadedItems.Contains(half.RefId),
                      data == null ? "no component" : string.Join(" ", data.UploadedItems.Select(r => Hub.Tail(r.RefId))));
            run.Check("TubeKit put the upload back as the profile loaded", (int)Hub.Static("HubSaves", "UploadsPutBack") >= 1, Hub.Static("HubSaves", "UploadsPutBack") + " put back");

            yield return run.LoadLevel(Hub.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            var s = Hub.RangeSpawner();
            if (!run.Check("the range has a VendO with an item spawner", s != null, "no VendO with an item spawner in the range")) yield break;
            var mode = Hub.Mode(s.VendOS, false, true);
            Hub.SetLevel(1);
            Hub.Rewards(s);
            yield return null;
            bool listed = s.ShouldItemBeVisible(Hub.Spawner(mag)) && s.ShouldItemBeAccessible(Hub.Spawner(mag));
            bool halfListed = s.ShouldItemBeVisible(Hub.Spawner(half));
            run.Check("the Hub's VendO lists and sells the uploaded HubMag at level 1, below its unlock level, and not HubHalf", listed && !halfListed,
                      $"HubMag {listed}, HubHalf {halfListed}");
            // its page, with its price, drawn
            ItemItemSpawnerPage page = null;
            string how = null;
            yield return Hub.OpenItemPage(run, s, mag, (p, w) => { page = p; how = w; });
            var price = page != null ? Hub.F(page, "_itemPrice") as ItemPrice : null;
            var meat = price != null ? Hub.F(price, "_meatText") as TMP_Text : null;
            if (run.Check("the VendO opens HubMag's page with its price", page != null && meat != null && meat.isActiveAndEnabled && meat.text == "60",
                          $"page {(page != null ? "open" : "not open")}, Meat {(meat == null ? "no text" : (meat.isActiveAndEnabled ? "says " + meat.text : "hidden"))}; {how}"))
            {
                yield return Hub.ScreenPicture(run, "uploaded_page", page.transform as RectTransform);
                int px = run.PixelsIn(meat);
                run.Check("the picture shows HubMag's Meat price on its page", px > 20, $"{px} pixels stand out");
            }
            Hub.Mode(s.VendOS, mode.sandbox, mode.hub);
            try { s.VendOS.NavigateAppState(s, null); } catch (Exception) { }
        }
    }
}
