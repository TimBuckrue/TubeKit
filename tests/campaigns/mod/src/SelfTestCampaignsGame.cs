// Suite "campaigns-game": the game's own campaign and free play written down by GameReport
// (SelfTestCampaignsGameReport.cs) with TubeKit and the test mod's campaigns, those of items\stage_campaigns.json too,
// whose stages have loot and enemies blocks, as game_report.json in the suite's output folder.
// tests\campaigns\run_control.py compares it byte for byte with the same report made without TubeKit. This file is left
// out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace TubeKitCampaignsTest
{
    internal static class GameSuite
    {
        public static IEnumerator Run(TubeKit.SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            var stocked = CampaignsTestMod.I.Mod.Campaigns.LoadFile("items/stage_campaigns.json");
            for (int i = 0; i < 30; i++) yield return null;
            run.Check("Stocked, a campaign with loot and enemies blocks, is on the panel too", stocked.Count == 1 && stocked[0].Status.IsAvailable,
                      string.Join(", ", stocked.Select(h => h + " " + h.Status)));
            run.Stage("the game's campaign and free play", 900f);
            Dictionary<string, object> report = null;
            yield return TubeKitCampaignsReport.GameReport.Run((w, ok, d) => run.Check(w, ok, d), run.Log, r => report = r);
            if (report == null) yield break;
            string path = System.IO.Path.Combine(run.OutputFolder, TubeKitCampaignsReport.GameReport.FileName);
            System.IO.File.WriteAllText(path, Newtonsoft.Json.JsonConvert.SerializeObject(report, Newtonsoft.Json.Formatting.Indented), new System.Text.UTF8Encoding(false));
            run.Check("the report is written for run_control.py", System.IO.File.Exists(path), path);
            var rows = report.TryGetValue("campaignRows", out var x) ? x as List<object> : null;
            run.Check("the game's rows are the first rows", rows != null && rows.Count > 0 && rows.Select((r, i) => (int)((Dictionary<string, object>)r)["index"] == i).All(b => b), "");
        }
    }
}
