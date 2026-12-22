// The leave-and-enter loop of the Levels test mod, for a crash seen twice while a level built at run time was left for
// the Hub (Unity's graphics thread in tlsf_free, inside GfxVersionManager::GarbageCollect). One start of the game enters
// a level and leaves it again, over and over. Every step of every cycle is one line with the cycle's number and the
// time of day, in the results text (written line by line, so a crash leaves the last step on disk) and in the log.
//
//   levels-loop        the floor level, built at run time in the Indoor Range's scene, and the Hub
//   levels-loop-plain  the game's own Indoor Range and the Hub, nothing built: what a player without mods does
//
// The suites are named through constants: test-kit finds suites by the pattern Suite("name") and runs every one it
// finds, and these run for an hour or more, so only a request by name starts them:
//
//   python tests\levels\mod\build_mod.py --retubed <RETUBED>
//   python tools\tubekit.py test --retubed <RETUBED> --tubekit build\levels_test\TubeKit\TubeKit.dll
//       --mod build\levels_test\TubeKitLevelsTest --suite tubekit.test.levels:levels-loop --timeout 14400
//       [--game-arg=-tubekit-loop-cycles=100] [--game-arg=-tubekit-loop-no-picture] [--game-arg=-tubekit-levels-teardown=today]
//
// Give each game argument as one token with "=" (--game-arg=-x=y): the runner's parser takes a value that starts with a
// hyphen only that way. Read here:
//   -tubekit-loop-cycles=N     cycles (default 100)
//   -tubekit-loop-stay=S       real seconds in the level before leaving (default 1)
//   -tubekit-loop-no-picture   no picture before leaving (default: one, as the levels suite takes)
// TubeKit's own teardown switches (-tubekit-levels-*) are read by TubeKit: src\Levels\Backend\LevelTeardown.cs.
using System;
using System.Collections;
using System.Diagnostics;
using System.Globalization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string LoopSuite = "levels-loop", LoopPlainSuite = "levels-loop-plain";
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";

        void AddLoopSuites()
        {
            var options = new SelfTestOptions { TimeLimitSeconds = 86400f };
            Mod.SelfTest.Suite(LoopSuite, run => Loop(run, false), options);
            Mod.SelfTest.Suite(LoopPlainSuite, run => Loop(run, true), options);
        }

        static string LoopArg(string name)
        {
            foreach (var a in Environment.GetCommandLineArgs())
            {
                if (a == null || !a.StartsWith(name, StringComparison.OrdinalIgnoreCase)) continue;
                if (a.Length == name.Length) return "";
                if (a[name.Length] == '=') return a.Substring(name.Length + 1).Trim();
            }
            return null;
        }

        static string Now() => DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture);

        static void Mark(SelfTestRun run, int cycle, string step) => run.Log($"{Now()} cycle {cycle:000} {step}");

        IEnumerator Loop(SelfTestRun run, bool plain)
        {
            int cycles = int.TryParse(LoopArg("-tubekit-loop-cycles"), out var c) && c > 0 ? c : 100;
            float stay = float.TryParse(LoopArg("-tubekit-loop-stay"), NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0f ? s : 1f;
            bool picture = LoopArg("-tubekit-loop-no-picture") == null;
            string level = plain ? IndoorRange : Floor.ContentId;
            string what = plain ? "the game's Indoor Range" : "the floor level";

            run.Stage("waiting for the Hub", 660f);
            yield return run.WaitForHub();
            var given = new System.Collections.Generic.List<string>();
            foreach (var a in Environment.GetCommandLineArgs())
                if (a != null && (a.StartsWith("-tubekit-loop", StringComparison.OrdinalIgnoreCase) || a.StartsWith("-tubekit-levels-", StringComparison.OrdinalIgnoreCase) || a == "-force-gfx-direct"))
                    given.Add(a);
            run.Log($"{Now()} loop: {cycles} cycles of {what} and the Hub, {stay:F1} s in the level, picture {(picture ? "on" : "off")}, " +
                    $"arguments: {(given.Count > 0 ? string.Join(" ", given.ToArray()) : "none")} (TubeKit's log says how it takes a level down)");

            var total = Stopwatch.StartNew();
            int done = 0;
            for (int i = 1; i <= cycles; i++)
            {
                var one = Stopwatch.StartNew();
                int failed = run.Failed, unloaded = FloorUnloaded;

                run.Stage($"cycle {i}: entering", 300f);
                Mark(run, i, "entering " + what);
                yield return run.LoadLevel(level);
                if (!plain) yield return Until(() => Floor.IsBuilt || Floor.FailReason != null, 30f);
                bool there = plain
                    ? TubeGame.CurrentScene != null && TubeGame.CurrentScene.ContentId == IndoorRange
                    : Floor.IsBuilt && Floor.IsCurrent;
                if (!there || run.Failed > failed)
                {
                    run.Check($"cycle {i}: in {what}", false, plain ? (TubeGame.CurrentScene != null ? TubeGame.CurrentScene.ToString() : "no scene") : $"built {Floor.IsBuilt}, fail {Floor.FailReason}");
                    break;
                }
                Mark(run, i, $"in the level after {one.Elapsed.TotalSeconds:F1} s");
                float until = Time.realtimeSinceStartup + stay;
                while (Time.realtimeSinceStartup < until) yield return null;
                if (picture)
                {
                    Mark(run, i, "picture");
                    var head = Head();
                    var from = head != null ? head.position + Vector3.up * 0.3f : new Vector3(0f, 1.9f, -4f);
                    var toward = head != null ? head.position + head.forward * 10f : new Vector3(0f, 1f, 6f);
                    yield return run.Picture("loop", from, toward);
                }

                run.Stage($"cycle {i}: leaving", 300f);
                Mark(run, i, "leaving for the Hub");
                yield return run.ReturnToHub();
                if (run.Failed > failed)
                {
                    Mark(run, i, "not back in the Hub, the loop ends");
                    break;
                }
                if (!plain)
                {
                    yield return Until(() => FloorUnloaded > unloaded, 60f);
                    if (FloorUnloaded == unloaded)
                    {
                        run.Check($"cycle {i}: the level was taken down within 60 s of the Hub", false, "no Unloaded event");
                        break;
                    }
                }
                done++;
                Mark(run, i, $"back in the Hub{(plain ? "" : ", the level taken down")}, the cycle took {one.Elapsed.TotalSeconds:F1} s");
            }
            double each = done > 0 ? total.Elapsed.TotalSeconds / done : 0;
            run.Check($"{cycles} cycles of {what} and the Hub ran", done == cycles,
                $"{done} cycles in {total.Elapsed.TotalSeconds:F0} s, {each:F1} s each");
        }
    }
}
