// The game's own campaign and free play written down without TubeKit: a BepInEx plugin that does not reference TubeKit,
// run by "tubekit.py test --without-tubekit" (tests\campaigns\run_control.py makes the comparison one command). Started
// by -tubekit-selftest tubekit.test.campaigns.plain:game, it fails loudly when TubeKit is loaded after all, waits for the
// Hub, runs GameReport (tests\campaigns\mod\src\SelfTestCampaignsGameReport.cs, compiled in here too), writes
// <out>\game_report.json and the results file TubeKit's runner reads (<GUID>.<suite>.selftest.json, format 1), then quits.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using Footlong;
using Newtonsoft.Json;
using UnityEngine;

namespace TubeKitCampaignsReport
{
    [BepInPlugin(Guid, "TubeKit Campaigns Plain Report", "0.1.0")]
    public class CampaignsPlainReport : BaseUnityPlugin
    {
        const string Guid = "tubekit.test.campaigns.plain";
        const string Suite = "game";
        string outDir, request, stage = "start", started;
        readonly List<Dictionary<string, object>> checks = new List<Dictionary<string, object>>();
        float t0;
        bool armed;
        int unpauses;

        void Awake()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tubekit-selftest");
            int o = Array.IndexOf(args, "-tubekit-selftest-out");
            if (i < 0 || i + 1 >= args.Length || args[i + 1] != Guid + ":" + Suite) return;
            request = args[i + 1];
            outDir = o >= 0 && o + 1 < args.Length ? args[o + 1] : Path.Combine(Paths.BepInExRootPath, "selftest");
            t0 = Time.realtimeSinceStartup;
            started = DateTime.UtcNow.ToString("o");
            Application.runInBackground = true;
            armed = true;
            Write(false, -1, "running", null);
            StartCoroutine(Run());
        }

        void Update()
        {
            if (!armed || Application.isFocused) return;
            try
            {
                if (Pause.IsPaused && !FLSceneManager.IsLoadingNewScene)
                {
                    Pause.ForceUnpauseGame();
                    unpauses++;
                }
            }
            catch (Exception) { }
        }

        void Check(string what, bool ok, string detail = "")
        {
            checks.Add(new Dictionary<string, object> { ["n"] = checks.Count + 1, ["stage"] = stage, ["what"] = what, ["ok"] = ok, ["detail"] = detail ?? "",
                                                         ["seconds"] = 0, ["at"] = System.Math.Round(Time.realtimeSinceStartup - t0, 1) });
            Logger.LogInfo($"check {checks.Count:00} {(ok ? "PASS" : "FAIL")} {what}: {detail}");
        }

        void Write(bool complete, int exit, string end, string reason)
        {
            try
            {
                Directory.CreateDirectory(outDir);
                int passed = checks.Count(c => (bool)c["ok"]), failed = checks.Count - passed;
                var data = new Dictionary<string, object>
                {
                    ["format"] = 1, ["kind"] = "tubekit-selftest", ["request"] = request,
                    ["mod"] = new Dictionary<string, object> { ["guid"] = Guid, ["name"] = "TubeKit Campaigns Plain Report", ["version"] = "0.1.0", ["suites"] = new[] { Suite } },
                    ["suite"] = Suite, ["tubekit"] = null, ["started"] = started, ["ended"] = complete ? DateTime.UtcNow.ToString("o") : null,
                    ["seconds"] = System.Math.Round(Time.realtimeSinceStartup - t0, 1), ["passed"] = passed, ["failed"] = failed,
                    ["exit"] = exit, ["end"] = end, ["reason"] = reason, ["stage"] = stage, ["focus_unpauses"] = unpauses,
                    ["plugins"] = Chainloader.PluginInfos.Keys.ToArray(), ["checks"] = checks, ["pictures"] = new object[0], ["complete"] = complete,
                };
                string file = Path.Combine(outDir, Guid + "." + Suite + ".selftest.json");
                File.WriteAllText(file + ".tmp", JsonConvert.SerializeObject(data, Formatting.Indented), new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".tmp", file);
            }
            catch (Exception e) { Logger.LogError("writing the results: " + e); }
        }

        static bool Settled()
        {
            try { return Singleton<Player>.I != null && !FLSceneManager.IsLoadingNewScene && SceneSettings.Current != null; }
            catch (Exception) { return false; }
        }

        IEnumerator Run()
        {
            stage = "TubeKit is not loaded";
            var tk = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "TubeKit").ToList();
            bool tkPlugin = Chainloader.PluginInfos.ContainsKey("retubed.tubekit");
            Check("TubeKit is not loaded: no TubeKit assembly and no TubeKit plugin", tk.Count == 0 && !tkPlugin, string.Join(", ", Chainloader.PluginInfos.Keys.ToArray()));
            if (tk.Count > 0 || tkPlugin) { Finish(); yield break; }
            stage = "the Hub";
            float until = Time.realtimeSinceStartup + 600f;
            while (!Settled() && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(3f);
            Check("the game reached the Hub", Settled(), Settled() ? "settled" : "not settled in 600 s");
            stage = "the game's campaign and free play";
            Dictionary<string, object> report = null;
            yield return GameReport.Run(Check, t => Logger.LogInfo(t), r => report = r);
            if (report != null)
            {
                string path = Path.Combine(outDir, GameReport.FileName);
                File.WriteAllText(path, JsonConvert.SerializeObject(report, Formatting.Indented), new UTF8Encoding(false));
                Check("the report is written for run_control.py", File.Exists(path), path);
            }
            Finish();
        }

        void Finish()
        {
            stage = "done";
            bool ok = checks.Count > 0 && checks.All(c => (bool)c["ok"]);
            Write(true, ok ? 0 : 1, "finished", ok ? null : "a check failed");
            StartCoroutine(Quit());
        }

        IEnumerator Quit()
        {
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit(0);
        }
    }
}
