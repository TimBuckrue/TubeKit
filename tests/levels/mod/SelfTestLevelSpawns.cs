// The suite "levels-spawns", of the level feature "spawns" (found by its method AddFeatureSuites_Spawns), on the level
// "Test Spawn Yard" of package_spawns (make_package_spawns.py):
//   - a game target and an item of the package stand where they were placed after the load, once each
//   - an ID the game does not have is skipped with one log line, and the level still loads
//   - the spawn that waits for a signal is not there until SpawnStarter starts it, then once, and a second start does
//     nothing
//   - after a reload of the level from inside it, and after a visit from the Hub, each placed item is there once
//   - a vault scene saved and restored in the level (the game's own scene save throws in v200609, which one check states,
//     and the scene is then saved compound by compound with its roots): the game's target is in the save once and there once after the
//     restore. The mod's crate is in the save only when TubeKit's Saves backend says vault scenes keep it (the vault part
//     on), else not, and either way it is there once after the restore: kept, or placed again by the level
//   - back in the Hub, nothing of the level's items is left
// Every measure is logged. Pictures: levels-spawns_yard.png, levels-spawns_after-restore.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-spawns
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string SpawnTarget = "extref://footlong.base/Item/Target_PopSteelPlate20cm";
        const string SpawnUnknown = "TubeKitTestNoSuchItem";
        static readonly Vector3 SpawnTargetAt = new Vector3(0f, 0.05f, 5f), SpawnCrateAt = new Vector3(2f, 0.26f, 4f), SpawnSignalAt = new Vector3(3f, 0.26f, 6f);
        /// <summary>the index of the node "Signal Crate", which the spawn that waits for a signal names</summary>
        const int SpawnSignalNode = 1;

        internal ItemPackage SpawnItems;
        internal LevelHandle SpawnYard;
        internal LevelPackage SpawnFile;

        void AddFeatureSuites_Spawns()
        {
            SpawnItems = Mod.Items.LoadPackage("package_spawns");
            // the VendO lists the package's items, as the code TubeKit for Unity writes does: only then the game knows them
            Mod.Vendo.AddPackage(SpawnItems);
            SpawnFile = Mod.Levels.AddPackage(SpawnItems);
            SpawnYard = SpawnFile.Level("SpawnYard");
            if (!Mod.SelfTest.Requested) return;
            Mod.SelfTest.Suite("levels-spawns", Spawns, new SelfTestOptions { TimeLimitSeconds = 1800f });
        }

        string CrateId => Mod.ContentId("Item", "Crate");

        /// <summary>the live objects of an item: the roots whose save component names it</summary>
        static List<GameObject> Placed(string contentId)
        {
            var list = new List<GameObject>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsSortMode.None))
            {
                if (r == null || !r.gameObject.activeInHierarchy || !r.gameObject.scene.isLoaded) continue;
                string id;
                try { id = r.ItemDef.RefId; } catch (Exception) { continue; }
                if (string.Equals(id, contentId, StringComparison.Ordinal)) list.Add(r.gameObject);
            }
            return list;
        }

        /// <summary>the item stands near where it was placed: within 0.4 m sideways and 0.6 m up or down (it drops and settles)</summary>
        static bool Near(GameObject go, Vector3 at, out string where)
        {
            var p = go.transform.position;
            float side = new Vector2(p.x - at.x, p.z - at.z).magnitude, up = p.y - at.y;
            where = $"at ({p.x:F2}, {p.y:F2}, {p.z:F2}), {side:F2} m sideways and {up:F2} m up from ({at.x:F2}, {at.y:F2}, {at.z:F2})";
            return side <= 0.4f && Mathf.Abs(up) <= 0.6f;
        }

        void CheckPlaced(SelfTestRun run, string when, bool signalStarted)
        {
            var targets = Placed(SpawnTarget);
            var crates = Placed(CrateId);
            run.Log($"{when}: {targets.Count} targets, {crates.Count} crates");
            run.Check($"{when}: the game target is there once", targets.Count == 1, targets.Count + " found");
            if (targets.Count == 1)
            {
                run.Check($"{when}: the game target stands where it was placed", Near(targets[0], SpawnTargetAt, out var w), w);
                run.Log($"{when}: the target's up is {targets[0].transform.up}");
            }
            int want = signalStarted ? 2 : 1;
            run.Check($"{when}: the crate of the package is there {(want == 1 ? "once" : "twice, the second started by the signal")}", crates.Count == want, crates.Count + " found");
            bool atCrate = false, atSignal = false;
            var ws = new List<string>();
            foreach (var c in crates)
            {
                if (Near(c, SpawnCrateAt, out var w1)) atCrate = true;
                else if (Near(c, SpawnSignalAt, out _)) atSignal = true;
                ws.Add(w1);
            }
            run.Check($"{when}: the crate stands where it was placed", atCrate, string.Join("; ", ws.ToArray()));
            if (signalStarted) run.Check($"{when}: the started crate stands at its spawn", atSignal, string.Join("; ", ws.ToArray()));
        }

        /// <summary>the level's SpawnStarter, found through TubeKit's internals by reflection (the suite's only way in), or null</summary>
        static object Starter(SelfTestRun run)
        {
            try
            {
                var asm = typeof(TubeMod).Assembly;
                var builderT = asm.GetType("TubeKit.Backend.LevelBuilder");
                var active = builderT.GetField("Active", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public).GetValue(null);
                var pipeline = builderT.GetProperty("Pipeline", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(active);
                var services = pipeline.GetType().GetField("Services", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).GetValue(pipeline) as System.Collections.IDictionary;
                foreach (System.Collections.DictionaryEntry kv in services)
                    if (((Type)kv.Key).Name == "SpawnStarter") return kv.Value;
                run.Log("no SpawnStarter among the level's services");
            }
            catch (Exception e) { run.Log("finding the SpawnStarter failed: " + e.GetType().Name + ": " + e.Message); }
            return null;
        }

        static int StartSpawns(object starter, int node) =>
            (int)starter.GetType().GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Invoke(starter, new object[] { node });

        IEnumerator EnterSpawnYard(SelfTestRun run, List<string> log)
        {
            log.Clear();
            yield return run.LoadLevel(SpawnYard.ContentId);
            yield return Until(() => SpawnYard.IsBuilt || SpawnYard.FailReason != null, 30f);
            // the items drop and settle
            yield return run.WaitGame(3f);
            run.Check("the spawn yard was built", SpawnYard.IsBuilt, SpawnYard.FailReason ?? "");
        }

        IEnumerator Spawns(SelfTestRun run)
        {
            var log = new List<string>();
            Application.LogCallback catcher = (text, stack, type) => { lock (log) log.Add(type + ": " + text); };
            Application.logMessageReceived += catcher;
            // TubeKit's own lines go to BepInEx's log, not Unity's
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            try
            {
                run.Stage("listing", 660f);
                yield return run.WaitForHub();
                yield return run.WaitGame(2f);
                run.Check("the spawn package was read", SpawnItems != null && SpawnItems.Status.IsAvailable, SpawnItems != null ? SpawnItems.Status.ToString() : "null");
                run.Check("the spawn yard is listed", SpawnYard != null, "");
                if (SpawnYard == null) yield break;
                int hubTargets = Placed(SpawnTarget).Count, hubCrates = Placed(CrateId).Count;
                run.Log($"in the Hub before: {hubTargets} targets, {hubCrates} crates");

                run.Stage("the first visit", 320f);
                yield return EnterSpawnYard(run, log);
                if (!SpawnYard.IsBuilt) yield break;
                CheckPlaced(run, "after the load", false);
                int unknownLines, contentErrors;
                // a copy: run.Log below writes lines of its own, which the listeners add to the list meanwhile
                List<string> lines;
                lock (log) lines = new List<string>(log);
                unknownLines = lines.FindAll(l => l.Contains(SpawnUnknown) && l.Contains("spawns")).Count;
                contentErrors = lines.FindAll(l => l.Contains("[Content]") && l.Contains(SpawnUnknown)).Count;
                foreach (var l in lines) if (l.Contains(SpawnUnknown) && !l.Contains("log: ")) run.Log("log: " + l);
                run.Check("the unknown ID is one log line of the level", unknownLines == 1, unknownLines + " lines");
                run.Check("the game logged no error of its own for it", contentErrors == 0, contentErrors + " lines");
                run.Check("nothing was placed at the unknown ID's spawn", Physics.OverlapSphere(new Vector3(-2f, 0.5f, 4f), 0.3f).Length == 0, "");
                yield return run.Picture("yard", new Vector3(0f, 1.7f, -1.5f), new Vector3(1f, 0.3f, 5f));

                run.Stage("a spawn started by a signal", 120f);
                var starter = Starter(run);
                run.Check("the level offers its SpawnStarter", starter != null, "");
                if (starter != null)
                {
                    int none = StartSpawns(starter, 0);
                    run.Check("a node with no waiting spawn starts nothing", none == 0, none + " started");
                    int one = StartSpawns(starter, SpawnSignalNode);
                    run.Check("the signal's node starts its one spawn", one == 1, one + " started");
                    int again = StartSpawns(starter, SpawnSignalNode);
                    run.Check("a second start does nothing", again == 0, again + " started");
                    yield return run.WaitGame(3f);
                    CheckPlaced(run, "after the signal", true);
                }

                run.Stage("a vault scene saved and restored", 200f);
                // the game's own scene save throws in v200609: the scene's compounds saved with their roots then
                SavedSceneState state = SceneSaves.Game(out string thrown, out int saveable);
                SceneSaves.Throws(run, thrown, state, saveable);
                if (state == null)
                    try { state = SceneSaves.ByRoots(); }
                    catch (Exception e) { run.Log("saving the scene failed: " + e.GetType().Name + ": " + e.Message); }
                run.Check("the vault scene was saved", state != null && state.ObjectsInScene.Count > 0, state != null ? state.ObjectsInScene.Count + " group(s)" : "");
                if (state != null)
                {
                    int inSave = 0, cratesInSave = 0;
                    foreach (var c in state.ObjectsInScene)
                        foreach (var o in c.Objects)
                        {
                            string id;
                            try { id = o.ItemDef.RefId; } catch (Exception) { continue; }
                            if (id == SpawnTarget) inSave++;
                            if (id == CrateId) cratesInSave++;
                        }
                    run.Check("the save holds the placed target once", inSave == 1, inSave + " in the save");
                    // what the Saves backend says of the crates: kept only with the vault part on ([Saves] ModItemsInVault), and
                    // then only by a save made through the vault page, which this suite does not drive
                    var crates = Placed(CrateId);
                    bool kept = crates.Count > 0 && KeptInVault(crates[0]);
                    bool targetKept = Placed(SpawnTarget).Count > 0 && KeptInVault(Placed(SpawnTarget)[0]);
                    run.Log($"the Saves backend: the game's target kept by vault scenes {targetKept}, the mod's crate {kept}");
                    run.Check("the Saves backend keeps the game's target", targetKept, "");
                    run.Check(kept ? "the save holds both crates" : "the save holds no crate: vault scenes do not keep this mod item here",
                              cratesInSave == (kept ? 2 : 0), cratesInSave + " in the save");
                    bool restored = false;
                    try { RestoreScene(state, () => restored = true); }
                    catch (Exception e) { run.Log("restoring the scene failed: " + e.GetType().Name + ": " + e.Message); }
                    yield return Until(() => restored, 30f);
                    yield return run.WaitGame(3f);
                    run.Check("the vault scene was restored", restored, "");
                    CheckPlaced(run, "after the restore", true);
                    yield return run.Picture("after-restore", new Vector3(0f, 1.7f, -1.5f), new Vector3(1f, 0.3f, 5f));
                }

                run.Stage("a reload from inside the level", 320f);
                yield return EnterSpawnYard(run, log);
                if (SpawnYard.IsBuilt) CheckPlaced(run, "after a reload", false);

                run.Stage("back to the Hub and a second visit", 400f);
                yield return run.ReturnToHub();
                yield return Until(() => !SpawnYard.IsCurrent, 30f);
                yield return run.WaitGame(2f);
                CheckHub(run, hubTargets, hubCrates, "after the first visit");
                yield return EnterSpawnYard(run, log);
                if (SpawnYard.IsBuilt) CheckPlaced(run, "on the second visit", false);
                yield return run.ReturnToHub();
                yield return Until(() => !SpawnYard.IsCurrent, 30f);
                yield return run.WaitGame(2f);
                CheckHub(run, hubTargets, hubCrates, "after the second visit");
            }
            finally
            {
                Application.logMessageReceived -= catcher;
                BepInEx.Logging.Logger.Listeners.Remove(listener);
            }
        }

        /// <summary>BepInEx's log lines into a list</summary>
        sealed class LogLines : BepInEx.Logging.ILogListener
        {
            readonly List<string> into;
            internal LogLines(List<string> into) { this.into = into; }
            public void LogEvent(object sender, BepInEx.Logging.LogEventArgs e)
            {
                lock (into) into.Add(e.Level + ": " + e.Data);
            }
            public void Dispose() { }
        }

        /// <summary>TubeKit's Saves backend: whether vault scenes keep this object</summary>
        static bool KeptInVault(GameObject go)
        {
            var m = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.SaveForms")?.GetMethod("KeptInVaultScenes", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
            return m != null && (bool)m.Invoke(null, new object[] { go });
        }

        static async void RestoreScene(SavedSceneState state, Action done)
        {
            try { await ObjectSerialization.RestoreScene(state); }
            finally { done(); }
        }

        void CheckHub(SelfTestRun run, int targets, int crates, string when)
        {
            int t = Placed(SpawnTarget).Count, c = Placed(CrateId).Count;
            run.Check($"{when}, no placed item is left in the Hub", t == targets && c == crates, $"{t} targets and {c} crates, {targets} and {crates} before");
        }
    }
}
