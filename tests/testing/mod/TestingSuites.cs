// TubeKit's own test of the self-test harness, in the game. Run it with:
//   <RETUBED>\app\python\python.exe tools\tubekit.py test-kit --only testing --retubed <RETUBED>
// Suite "testing" must pass. The others end in a set way on purpose, which expect.json beside this file states:
//   testing-failures   a failing check, a guarded part that throws, then a stage over its limit (the watchdog)
//   testing-throws     the suite itself throws: one failed check, "the suite ran to the end", and a normal end
//   testing-frozen     the main thread stops for 130 s: the frame watchdog writes the results and ends the game
//   testing-nohub      starts without waiting for the Hub, then waits for it
//   testing-missing    no such suite: nothing ran
using System;
using System.Collections;
using System.IO;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("tubekit.tests.testing", "TubeKit test: testing", "0.1.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class TestingTestMod : BaseUnityPlugin
{
    const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

    void Awake()
    {
        var mod = TubeMod.Register(this);
        mod.SelfTest.Suite("testing", Main, new SelfTestOptions { TimeLimitSeconds = 900 });
        mod.SelfTest.Suite("testing-failures", Failures, new SelfTestOptions { TimeLimitSeconds = 300 });
        mod.SelfTest.Suite("testing-throws", Throws, new SelfTestOptions { TimeLimitSeconds = 120 });
        mod.SelfTest.Suite("testing-frozen", Frozen, new SelfTestOptions { TimeLimitSeconds = 600 });
        mod.SelfTest.Suite("testing-nohub", NoHub, new SelfTestOptions { StartInHub = false, TimeLimitSeconds = 900 });
        mod.SelfTest.Suite("testing", Main);                 // a second time: kept out, with a warning
        mod.SelfTest.Suite("not valid!", Main);              // a bad name: kept out, with a warning
    }

    static IEnumerator Main(SelfTestRun run)
    {
        run.Stage("basics", 30);
        run.Check("the SelfTest feature is available", TubeFeatures.SelfTest.IsAvailable, TubeFeatures.SelfTest.ToString());
        run.Check("the command line asks for this mod", run.Mod.SelfTest.Requested, run.Mod.Guid);
        var suites = run.Mod.SelfTest.Suites;
        run.Check("five suites, the repeated and the bad name left out", suites.Count == 5, string.Join(", ", suites));
        run.Check("the current stage", run.CurrentStage == "basics", run.CurrentStage);
        int before = run.Passed;
        run.Check("a check counts", true);
        run.Check("the count went up by one", run.Passed == before + 1, $"{before} then {run.Passed}");
        run.Check("no check failed so far", run.Failed == 0, run.Failed.ToString());
        string results = Path.Combine(run.OutputFolder, "tubekit.tests.testing.testing.selftest.json");
        bool there = File.Exists(results);
        string text = there ? File.ReadAllText(results) : "";
        run.Check("the results file is written while the suite runs, not marked complete", there && text.Contains("\"complete\": false"),
                  there ? text.Length + " characters" : "no file at " + results);

        run.Stage("coroutines", 30);
        bool inner = false, guarded = false;
        yield return Nested(() => inner = true);
        run.Check("a yielded coroutine runs to its end", inner);
        yield return run.Guard("a guarded part", Nested(() => guarded = true));
        run.Check("a guarded part runs to its end", guarded);
        float g0 = Time.time;
        yield return run.WaitGame(0.5f);
        run.Check("WaitGame waits game time", Time.time - g0 >= 0.49f, $"{Time.time - g0:F2} s");

        run.Stage("the Hub", 60);
        yield return run.WaitForHub(30);
        run.Check("in the Hub", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub, TubeGame.CurrentScene?.ToString() ?? "no scene");
        var cam = Camera.main;
        Vector3 from = cam != null ? cam.transform.position : new Vector3(0, 1.7f, 0);
        Vector3 to = cam != null ? from + cam.transform.forward * 5f : new Vector3(0, 1.5f, 5f);
        yield return run.Picture("hub", from, to);
        string png = Path.Combine(run.OutputFolder, "testing_hub.png");
        run.Check("a picture is saved and not black", File.Exists(png) && run.LastPictureBrightness > 2f,
                  $"{(File.Exists(png) ? new FileInfo(png).Length + " bytes" : "no file")}, brightness {run.LastPictureBrightness:F1}");

        run.Stage("spawning", 90);
        GameObject item = null;
        bool called = false;
        yield return run.Spawn("Laser_Nstar", from + (cam != null ? cam.transform.forward : Vector3.forward) * 0.8f,
                               g => { item = g; called = true; });
        run.Check("an item spawns through the game", called && item != null, item != null ? item.name : "nothing");
        run.ClearEverything();
        yield return run.WaitGame(1f, 10f);
        run.Check("Clear Everything removes it", item == null, item != null ? item.name + " is still there" : "gone");
        GameObject none = new GameObject();
        yield return run.Spawn("no_such_item_anywhere", Vector3.zero, g => none = g, 5);
        run.Check("an unknown item gives null", none == null);

        run.Stage("a level and back", 600);
        int failedBefore = run.Failed;
        yield return run.LoadLevel(IndoorRange);
        run.Check("the level is up", TubeGame.CurrentScene != null && TubeGame.CurrentScene.ContentId == IndoorRange,
                  TubeGame.CurrentScene?.ToString() ?? "no scene");
        yield return run.Picture("indoor_range", Camera.main != null ? Camera.main.transform.position : Vector3.up,
                                 Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward : Vector3.forward);
        yield return run.ReturnToHub();
        run.Check("LoadLevel and ReturnToHub recorded no failure", run.Failed == failedBefore, $"{run.Failed - failedBefore} failed");
        run.Log("the harness test ran to its end");
    }

    static IEnumerator Nested(Action done)
    {
        yield return null;
        yield return Deeper();
        yield return new WaitForSecondsRealtime(0.1f);
        done();
    }

    static IEnumerator Deeper()
    {
        yield return null;
        yield return new WaitForEndOfFrame();
    }

    static IEnumerator Failures(SelfTestRun run)
    {
        run.Stage("checks", 30);
        run.Check("a passing check", true);
        run.Check("a failing check on purpose", false, "expected");
        yield return run.Guard("a part that throws on purpose", ThrowLater());
        run.Stage("a stage that runs over its limit on purpose", 3);
        while (true) yield return null;
    }

    static IEnumerator ThrowLater()
    {
        yield return null;
        yield return Boom();
    }

    static IEnumerator Boom()
    {
        yield return null;
        throw new InvalidOperationException("thrown on purpose");
    }

    static IEnumerator Throws(SelfTestRun run)
    {
        run.Check("a passing check", true);
        yield return null;
        throw new InvalidOperationException("thrown on purpose");
    }

    static IEnumerator Frozen(SelfTestRun run)
    {
        run.Check("a passing check", true);
        yield return null;
        run.Stage("the main thread stops on purpose", 600);
        yield return null;
        System.Threading.Thread.Sleep(130000);
        run.Check("this is never recorded", false);
    }

    static IEnumerator NoHub(SelfTestRun run)
    {
        run.Check("the suite started", true, TubeGame.CurrentScene?.ToString() ?? "no scene yet");
        yield return run.WaitForHub(600);
        run.Check("then the Hub came up", TubeGame.CurrentScene != null && TubeGame.CurrentScene.IsHub);
    }
}
