// The suite "levels-joins": the joins between level features, each through its seam (found by its method
// AddFeatureSuites_Joins). Its level is "Test Join Yard" (package_joins, made by make_package_joins.py).
//
// Spawns and motion: a TubeKit On Signal with the action word spawn starts the spawn that waits on its node.
//   - after the load, no plate stands at any of the four spots
//   - 2 s after the load the trigger sends Timed, and the plate of Timed Spot is placed
//   - the suite sends Drop: the plate of Drop Spot is placed, Empty Spot (no spawn) places nothing
//   - a second Drop places nothing more: a spawn starts once
//   - Quiet Spot, which no On Signal names, never starts
//   - after the leave no plate is left in the Hub
//
// Particles and motion: TubeKit On Signals with the action words playParticles and stopParticles on the Campfire, a
// system that does not play on awake.
//   - after the load it is not playing
//   - the suite sends Light: it plays and has particles
//   - the suite sends Douse: it stops emitting
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-joins
using System;
using System.Collections;
using System.Collections.Generic;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        // the join yard's spots, as make_package_joins.py writes them
        static readonly Vector3 JoinDropAt = new Vector3(-2f, 0.05f, 5f), JoinTimedAt = new Vector3(0f, 0.05f, 5f),
                                JoinQuietAt = new Vector3(2f, 0.05f, 5f), JoinEmptyAt = new Vector3(4f, 0.05f, 5f);
        const string JoinTarget = "extref://footlong.base/Item/Target_PopSteelPlate20cm";

        internal ItemPackage JoinItems;
        internal LevelHandle JoinYard;

        void AddFeatureSuites_Joins()
        {
            JoinItems = Mod.Items.LoadPackage("package_joins");
            JoinYard = Mod.Levels.AddPackage(JoinItems).Level("JoinYard");
            if (!Mod.SelfTest.Requested) return;
            Mod.SelfTest.Suite("levels-joins", Joins, new SelfTestOptions { TimeLimitSeconds = 1200f });
        }

        /// <summary>the join yard's Campfire, or null</summary>
        static ParticleSystem JoinCampfire()
        {
            foreach (var ps in UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (ps != null && ps.name == "Campfire" && ps.gameObject.scene.isLoaded) return ps;
            return null;
        }

        /// <summary>which of the four spots has a plate standing near it, as "drop timed quiet empty" marks</summary>
        static string JoinSpots(out int drop, out int timed, out int quiet, out int empty, out int all)
        {
            drop = timed = quiet = empty = 0;
            var plates = Placed(JoinTarget);
            all = plates.Count;
            var where = new List<string>();
            foreach (var p in plates)
            {
                if (Near(p, JoinDropAt, out string w)) drop++;
                else if (Near(p, JoinTimedAt, out w)) timed++;
                else if (Near(p, JoinQuietAt, out w)) quiet++;
                else if (Near(p, JoinEmptyAt, out w)) empty++;
                where.Add(w);
            }
            return all + " plates: " + string.Join("; ", where.ToArray());
        }

        IEnumerator Joins(SelfTestRun run)
        {
            var log = new List<string>();
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            try
            {
                run.Stage("listing", 660f);
                yield return run.WaitForHub();
                yield return run.WaitGame(2f);
                run.Check("the join package was read", JoinItems != null && JoinItems.Status.IsAvailable, JoinItems != null ? JoinItems.Status.ToString() : "null");
                if (!run.Check("the join yard is listed", JoinYard != null, "")) yield break;
                int hubPlates = Placed(JoinTarget).Count;
                run.Log($"in the Hub before: {hubPlates} plates");

                run.Stage("spawns started by signals", 300f);
                yield return run.LoadLevel(JoinYard.ContentId);
                yield return Until(() => JoinYard.IsBuilt || JoinYard.FailReason != null, 30f);
                if (!run.Check("the join yard was built", JoinYard.IsBuilt, JoinYard.FailReason ?? "")) yield break;
                if (!run.Check("its motion player stands", MotionNow() != null, "the level feature motion is off for this level: its warning in the log says why")) yield break;
                string what = JoinSpots(out int drop, out int timed, out int quiet, out int empty, out int all);
                run.Log("right after the load: " + what);
                run.Check("right after the load, the plate of Drop Spot is not there", drop == 0, what);
                run.Check("right after the load, the plate of Quiet Spot is not there", quiet == 0, what);

                // the trigger sends Timed 2 s after the level loads, on the game's clock
                yield return run.WaitGame(4f);
                what = JoinSpots(out drop, out timed, out quiet, out empty, out all);
                run.Log("4 s after the load: " + what);
                run.Check("the trigger's signal Timed placed the plate of Timed Spot", timed == 1, what);
                run.Check("Drop Spot still waits", drop == 0, what);

                SendSignal("Drop");
                yield return run.WaitGame(3f);
                what = JoinSpots(out drop, out timed, out quiet, out empty, out all);
                run.Log("3 s after Drop: " + what);
                run.Check("the signal Drop placed the plate of Drop Spot", drop == 1, what);
                run.Check("Empty Spot, where no spawn waits, has no plate", empty == 0, what);
                run.Check("Quiet Spot, which no On Signal names, has no plate", quiet == 0, what);
                yield return run.Picture("joins_spawned", new Vector3(1f, 1.7f, 1f), new Vector3(1f, 0.3f, 5f));

                SendSignal("Drop");
                yield return run.WaitGame(3f);
                what = JoinSpots(out drop, out timed, out quiet, out empty, out all);
                run.Check("a second Drop places nothing more: a spawn starts once", all == 2 && drop == 1 && timed == 1, what);

                List<string> lines;
                lock (log) lines = new List<string>(log);
                int unhandled = lines.FindAll(l => l.Contains("no level feature carries out the action spawn")).Count;
                foreach (var l in lines) if (l.Contains("spawn") && l.Contains("JoinYard")) run.Log("log: " + l);
                run.Check("the motion feature hands the word spawn to the spawns feature", unhandled == 0, unhandled + " lines say no feature carries it out");

                run.Stage("particles started and stopped by signals", 120f);
                var fire = JoinCampfire();
                if (run.Check("the Campfire has its particle system", fire != null, "no ParticleSystem named Campfire"))
                {
                    run.Check("before any signal, the Campfire does not play (Play On Awake is off)", !fire.isPlaying && fire.particleCount == 0,
                              $"playing {fire.isPlaying}, {fire.particleCount} particles");
                    SendSignal("Light");
                    yield return run.WaitGame(1.5f);
                    run.Check("the signal Light plays the Campfire", fire.isPlaying && fire.isEmitting && fire.particleCount > 0,
                              $"playing {fire.isPlaying}, emitting {fire.isEmitting}, {fire.particleCount} particles");
                    yield return run.Picture("joins_campfire", new Vector3(0f, 1.6f, 6f), new Vector3(0f, 0.6f, 9f));
                    SendSignal("Douse");
                    yield return run.WaitGame(0.5f);
                    run.Check("the signal Douse stops the Campfire emitting", !fire.isEmitting,
                              $"playing {fire.isPlaying}, emitting {fire.isEmitting}, {fire.particleCount} particles");
                    lock (log) lines = new List<string>(log);
                    int none = lines.FindAll(l => l.Contains("no level feature carries out the action") && l.Contains("Particles")).Count;
                    run.Check("the motion feature hands the particle words to the particles feature", none == 0, none + " lines say no feature carries them out");
                }

                run.Stage("the leave", 300f);
                yield return run.ReturnToHub();
                yield return run.WaitGame(2f);
                int after = Placed(JoinTarget).Count;
                run.Check("after the leave, no plate of the level is left in the Hub", after == hubPlates, $"{after} plates, {hubPlates} before");
            }
            finally
            {
                BepInEx.Logging.Logger.Listeners.Remove(listener);
            }
        }
    }
}
