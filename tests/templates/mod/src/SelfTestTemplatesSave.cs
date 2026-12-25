// Suite "templates-save": mod items in the vault (stage 2a of mod items in saves).
// The rule now: no game file ever holds a mod's content ID, and TubeKit's own file beside it does. It saves only through
// the game's own calls (ObjectSerialization, VaultSystem, the vault page), and only after it checked that the game's
// data folder is the runner's private one (<output folder>\userdata, from -recomp-userdata). Otherwise it saves
// nothing and says why.
//
// The objects, each its own checks: a game G17Gen3 with a mod round chambered, a game G17Gen3 holding the mod magazine
// with mod rounds, a game magazine loaded with mod rounds, the mod pistol holding a game magazine, a loose mod round
// spawned through the VendO, a mod round the game itself let out live from a chamber, the rail pistol with a laser on a
// rail its template does not have, and the top-steps magazine with rounds. Each is saved as a vault object, as the
// vault page saves it. For each:
//   - the game's file holds no content ID of the mod, and is byte for byte what the game's pass alone writes for the same object
//     (the same save made again with the full pass off);
//   - TubeKit's file beside it is there, its stamp matches the game's file, and it names the mod;
//   - the vault reads the full form, and loading it gives the mod items back (the pistol, the magazine's mod rounds,
//     the laser back on the rail of its own).
// The mod pistol holding the mod magazine, every part a mod item, is saved through the vault page itself: the game
// writes nothing, TubeKit keeps the entry in its own folder, and the vault lists and loads it.
// All of them together are saved as a vault scene, and that is loaded back three times: the full form with the mod,
// the full form as a game without the mod (its IDs taken out of the content tables: no exception, no empty round), and
// the game's own file alone, read as the game reads it (no exception, no mod item).
// Game build v200609's own scene save throws (Kit.GameSceneSave), and one check says so. While it does, the scene is
// saved compound by compound with its roots (Kit.SceneByRoots), the game's file is checked as before, TubeKit's save
// scope is checked closed after the throw, no TubeKit file is made for the scene (only the game's scene save leads to
// one), and the scene loads from the game's file alone and without the mod's IDs. The load with the mod comes back
// with the game's fix.
// After the run, tests\saves\check_saves.py reads <output folder>\userdata. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.FirearmModules;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using Footlong.VendOS.ItemSpawner;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class SaveSuite
    {
        const string SceneName = "TubeKitTemplatesTest";
        static string prefix;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("where saves go", 30f);
            string why = SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) { run.Log("templates-save: nothing saved. " + why); yield break; }
            prefix = "extref://" + Kit.Mod.ContentModule + "/";

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);

            // ---- the objects
            run.Stage("the objects", 300f);
            var arms = run.Arms;
            var objects = new List<(string label, GameObject go)>();
            GameObject g1 = null, m1 = null, g2 = null, m2 = null, m3 = null, p4 = null, m4 = null, r5 = null, g6 = null, m6 = null;
            bool ok = false;

            // 1: a game G17 with a mod round chambered, its own magazine of game rounds seated
            yield return Kit.Spawn(run, Kit.G17, place.Front(1.0f, -0.6f), place.Facing, g => g1 = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.8f, -0.6f, -0.4f), place.Facing, m => m1 = m, false);
            if (g1 != null && m1 != null)
            {
                arms.Fill(m1, Kit.Id("TestRound9Hot"), 1);
                yield return arms.Insert(g1, m1, x => ok = x);
                yield return arms.Chamber(g1, x => ok = ok && x);
                arms.Fill(m1, Kit.Round9, 10);
                run.Check("save object: G17Gen3 with TestRound9Hot chambered is set up", ok && ChamberRound(g1) == Kit.Id("TestRound9Hot"), "chamber " + ChamberRound(g1));
            }
            objects.Add(("G17Gen3 with TestRound9Hot chambered", g1));

            // 2: a game G17 holding the mod magazine with mod rounds
            yield return Kit.Spawn(run, Kit.G17, place.Front(1.0f, -0.3f), place.Facing, g => g2 = g);
            yield return Kit.Spawn(run, "TestMag33", place.Front(0.8f, -0.3f, -0.4f), place.Facing, m => m2 = m, false);
            if (g2 != null && m2 != null)
            {
                int n = arms.Fill(m2, Kit.Id("TestRound9Hot"), 20);
                yield return arms.Insert(g2, m2, x => ok = x);
                run.Check("save object: G17Gen3 holding TestMag33 with TestRound9Hot is set up", ok && n == 20, $"{n} rounds, seated {ok}");
            }
            objects.Add(("G17Gen3 holding TestMag33 with TestRound9Hot", g2));

            // 3: a loose game magazine loaded with mod rounds
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(1.0f, 0f), place.Facing, m => m3 = m);
            int n3 = m3 != null ? arms.Fill(m3, Kit.Id("TestRound9Hot"), 10) : 0;
            run.Check("save object: GPistol_9mm_17rd_Magazine with TestRound9Hot is set up", n3 == 10, n3 + " rounds");
            objects.Add(("GPistol_9mm_17rd_Magazine with TestRound9Hot", m3));

            // 4: the mod pistol, with a game magazine of game rounds seated
            yield return Kit.Spawn(run, "TestPistol", place.Front(1.0f, 0.3f), place.Facing, g => p4 = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.8f, 0.3f, -0.4f), place.Facing, m => m4 = m, false);
            if (p4 != null && m4 != null)
            {
                arms.Fill(m4, Kit.Round9, 10);
                yield return arms.Insert(p4, m4, x => ok = x);
                run.Check("save object: TestPistol is set up", ok, "seated " + ok);
            }
            objects.Add(("TestPistol", p4));

            // 5: a loose mod round spawned through the VendO
            yield return Kit.SpawnFromVendo(run, Kit.Id("TestRound9Hot"), g => r5 = g);
            run.Check("save object: TestRound9Hot spawned through the VendO", r5 != null, r5 != null ? r5.name : "nothing came");
            objects.Add(("TestRound9Hot spawned through the VendO", r5));

            // 6: a mod round let out live from a chamber by the game itself
            yield return Kit.Spawn(run, Kit.G17, place.Front(1.0f, 0.6f), place.Facing, g => g6 = g);
            yield return Kit.Spawn(run, Kit.G17Mag, place.Front(0.8f, 0.6f, -0.4f), place.Facing, m => m6 = m, false);
            GameObject r6 = null;
            if (g6 != null && m6 != null)
            {
                arms.Fill(m6, Kit.Id("TestRound9Hot"), 1);
                yield return arms.Insert(g6, m6, x => ok = x);
                yield return arms.Chamber(g6, x => ok = ok && x);
                try { r6 = EjectLive(g6); } catch (Exception e) { run.Log("ejecting the chambered round: " + e.GetType().Name + ": " + e.Message); }
                yield return run.WaitGame(0.5f);
                if (r6 != null) Kit.Put(r6, place.Front(0.9f, 0.6f, -0.3f), Quaternion.identity);
                run.Check("save object: TestRound9Hot let out live from a chamber", r6 != null && RoundOf(r6) == Kit.Id("TestRound9Hot"), r6 != null ? RoundOf(r6) : "nothing came out");
                if (r6 != null) arms.Steady(r6);
            }
            objects.Add(("TestRound9Hot let out live from a chamber", r6));
            // 7: the rail pistol with the laser on a rail its template does not have
            GameObject p8 = null, l8 = null;
            yield return Kit.Spawn(run, "TestRailPistol", place.Front(1.3f, -0.3f), place.Facing, g => p8 = g);
            yield return Kit.Spawn(run, "Laser_Nstar", place.Front(1.2f, -0.1f), place.Facing, x => l8 = x, false);
            var rail8 = p8 != null ? p8.GetComponentsInChildren<AttachmentMount>(true).FirstOrDefault(m => m.name == "TopRail") : null;
            var att8 = l8 != null ? l8.GetComponent<Attachment>() ?? l8.GetComponentInChildren<Attachment>() : null;
            string put8 = rail8 == null ? "the pistol has no TopRail" : att8 == null ? "the laser is no attachment" : PutOn(att8, rail8);
            run.Check("save object: TestRailPistol with Laser_Nstar on its own TopRail is set up", put8 == null, put8 ?? "on " + rail8.name);
            objects.Add(("TestRailPistol with Laser_Nstar on its own TopRail", p8));

            // 8: the top-steps magazine with rounds
            GameObject s9 = null;
            yield return Kit.Spawn(run, "TestStepsMag", place.Front(1.3f, 0f), place.Facing, g => s9 = g);
            int n9 = s9 != null ? arms.Fill(s9, Kit.Round9, 10) : 0;
            run.Check("save object: TestStepsMag with 10 rounds is set up", n9 == 10, n9 + " rounds");
            // every part a mod item (the rounds inside are the game's): saved only through the vault page, below

            // 9: the mod pistol holding the mod magazine of mod rounds: every part a mod item, saved by the vault page
            GameObject p7 = null, m7 = null;
            yield return Kit.Spawn(run, "TestPistol", place.Front(1.3f, 0.3f), place.Facing, g => p7 = g);
            yield return Kit.Spawn(run, "TestMag33", place.Front(1.2f, 0.3f, -0.4f), place.Facing, m => m7 = m, false);
            if (p7 != null && m7 != null)
            {
                int n7 = arms.Fill(m7, Kit.Id("TestRound9Hot"), 20);
                yield return arms.Insert(p7, m7, x => ok = x);
                run.Check("save object: TestPistol holding TestMag33 with TestRound9Hot is set up", ok && n7 == 20, $"{n7} rounds, seated {ok}");
            }
            yield return run.WaitGame(1f);

            // ---- saving: one vault object per object
            run.Stage("the switch off", 60f);
            yield return SwitchOff(run, objects[0].go);
            Call("SaveSwitch", "TurnOnForTests");

            run.Stage("saving", 180f);
            string kitInfo = Features();
            run.Check("TubeKit saves mod items in its own files: the full pass, the JSON wrapper, and the companions are on", kitInfo == null, kitInfo ?? "");
            if (kitInfo != null) yield break;
            var saved = new Dictionary<string, string>();
            foreach (var (label, go) in objects)
            {
                string name = SceneName + "_" + Safe(label), note;
                string text = null, before = null;
                try { text = SaveObject(go, name, out note, out before); }
                catch (Exception e) { note = "saving threw " + e.GetType().Name + ": " + e.Message; }
                if (text != null) Write(run, "save_object_" + Safe(label) + ".json", text);
                var mods = ModIds(text);
                run.Check("save: " + label + ": the game's file holds no content ID of the mod", go != null && text != null && mods.Count == 0,
                          text == null ? note : mods.Count > 0 ? "it holds " + string.Join(", ", mods) : "it holds " + Holds(text));
                if (text == null) continue;
                run.Check("save: " + label + ": the game's file is byte for byte the game pass's save of the same object", text == before,
                          before == null ? "no save with the full pass off" : $"{text.Length} and {before.Length} characters" + (text == before ? "" : ", first difference at " + FirstDiff(text, before)));
                string full = Companion("Objects", name, out string cwhy);
                run.Check("save: " + label + ": TubeKit's file is there, matches the game's file, and names the mod", full != null && ModIds(full).Count > 0, cwhy ?? "it names " + string.Join(", ", ModIds(full)));
                if (full != null) Write(run, "save_object_" + Safe(label) + ".full.json", full);
                var read = VaultSystem.GetSavedObject(name);
                string readText = read != null ? JsonConvert.SerializeObject(read) : null;
                run.Check("save: " + label + ": the vault reads the full form", readText != null && ModIds(readText).Count > 0, readText == null ? "nothing read" : Holds(readText));
                saved[label] = name;
            }

            // ---- the scene, while every object is still in the level
            run.Stage("saving the scene", 120f);
            string thrown;
            int saveable;
            SavedSceneState gameScene;
            Call("SaveForms", "VaultIn");
            try { gameScene = Kit.GameSceneSave(out thrown, out saveable); }
            finally { Call("SaveForms", "VaultOut", new object[] { null }); }
            Kit.SceneSaveThrows(run, thrown, gameScene, saveable);
            bool byRoots = gameScene == null;
            if (byRoots)
                run.Check("TubeKit's save scope is closed after the game's scene save threw: no save under way, no vault save open",
                          Scope("depth") == 0 && Scope("vault") == 0 && Scope("full") == 0, $"depth {Scope("depth")}, vault {Scope("vault")}, full pass {Scope("full")}");
            string sceneText = null, sceneBefore = null;
            try { sceneText = SaveScene(gameScene, out sceneBefore); }
            catch (Exception e) { run.Log("the scene save threw " + e.GetType().Name + ": " + e.Message); }
            if (sceneText != null) Write(run, "save_scene.json", sceneText);
            var sceneMods = ModIds(sceneText);
            run.Check("save: the vault scene's game file holds no content ID of the mod", sceneText != null && sceneMods.Count == 0,
                      sceneText == null ? "no scene save" : sceneMods.Count > 0 ? "it holds " + string.Join(", ", sceneMods) + Lines(sceneText) : "it holds " + Holds(sceneText));
            if (sceneText == null) yield break;
            run.Check("save: the vault scene's game file holds the game pass's save of the same scene (its groups, in any order)",
                      sceneBefore != null && SameGroups(sceneText, sceneBefore), sceneBefore == null ? "no save with the full pass off" : $"{sceneText.Length} and {sceneBefore.Length} characters");
            int groups = JObject.Parse(sceneText)["ObjectsInScene"].Count();
            run.Check("save: the vault scene holds the level's objects (saved before the level was cleared)", groups > 0, groups + " group(s)");
            string sceneFull = Companion("Scenes", SceneName, out string sceneWhy);
            if (byRoots)
                run.Check("save: no TubeKit file for the vault scene, as only the game's own scene save leads to one", sceneFull == null && sceneWhy != null && sceneWhy.StartsWith("no file", StringComparison.Ordinal),
                          sceneWhy ?? "there is one: " + Holds(sceneFull));
            else
                run.Check("save: the vault scene's TubeKit file is there, matches, and names the mod", sceneFull != null && ModIds(sceneFull).Count > 0, sceneWhy ?? Holds(sceneFull));
            if (sceneFull != null) Write(run, "save_scene.full.json", sceneFull);

            // ---- every part a mod item, through the vault page: the steps magazine, the pistol
            run.Stage("entries that are all mod items", 120f);
            string stepsName = null, pistolName = null, stepsPath = null, pistolPath = null;
            yield return PageSave(run, "TestStepsMag with 10 rounds", s9, (n, f) => { stepsName = n; stepsPath = f; });
            yield return PageSave(run, "TestPistol holding TestMag33 with TestRound9Hot", p7, (n, f) => { pistolName = n; pistolPath = f; });

            // what the vault gives back: loaded as the vault page's Load does
            run.Stage("loading vault entries", 240f);
            run.ClearEverything();
            yield return run.WaitGame(1f);
            yield return LoadEntry(run, place, saved, "TestPistol", (got, l) =>
                got.Any(g => Id(g) == Kit.Id("TestPistol") && Well(g) != null), "the mod pistol back with its magazine in the well");
            yield return LoadEntry(run, place, saved, "G17Gen3 holding TestMag33", (got, l) =>
                got.Any(g => Id(g) == Kit.Id("TestMag33") && Rounds(g).Count(r => r == Kit.Id("TestRound9Hot")) == 20), "TestMag33 back with its 20 mod rounds");
            yield return LoadEntry(run, place, saved, "TestRailPistol", (got, l) =>
                got.Any(g => g.GetComponent<Attachment>() != null && g.GetComponent<Attachment>().AttachedMount != null && g.GetComponent<Attachment>().AttachedMount.name == "TopRail"),
                "the laser back on the rail of the pistol's own");
            // the top-steps magazine saves what the game's magazine saves, and no more
            if (stepsName != null && saved.TryGetValue("GPistol_9mm_17rd_Magazine with TestRound9Hot", out var magName))
            {
                var a1 = Keys(Companion("Objects", stepsName, out _));
                var a2 = Keys(ReadGame("Objects", magName));
                run.Check("save: TestStepsMag's saved state has the keys of the game magazine's, and no more", a1 != null && a2 != null && a1.SequenceEqual(a2),
                          $"{string.Join(", ", a1 ?? new List<string>())} and the game's {string.Join(", ", a2 ?? new List<string>())}");
            }
            yield return AllModLoad(run, place, "TestStepsMag with 10 rounds", stepsName, stepsPath,
                got => got.Any(g => g != null && Id(g) == Kit.Id("TestStepsMag") && Rounds(g).Count == 10), "the steps magazine with its 10 rounds");
            yield return AllModLoad(run, place, "TestPistol holding TestMag33 with TestRound9Hot", pistolName, pistolPath,
                got => got.Any(g => g != null && Id(g) == Kit.Id("TestPistol")) && got.Any(g => g != null && Id(g) == Kit.Id("TestMag33") && Rounds(g).Count(r => r == Kit.Id("TestRound9Hot")) == 20),
                "the pistol with TestMag33 and its 20 mod rounds");

            // ---- loading it back: the full form, the full form without the mod, the game's file alone
            var passes = byRoots ? new[] { "without the mod's IDs", "from the game's file alone" } : new[] { "with the mod", "without the mod's IDs", "from the game's file alone" };
            if (byRoots) run.Log("templates-save: the scene is not loaded with the mod: the game's own scene save throws, so it has no full form");
            foreach (var pass in passes)
            {
                run.Stage("loading the scene " + pass, 180f);
                run.ClearEverything();
                yield return run.WaitGame(1f);
                Dictionary<string, ReferencableAsset> removed = null;
                if (pass == "without the mod's IDs")
                {
                    try { removed = TakeOut(); }
                    catch (Exception e) { run.Log("taking the mod's IDs out: " + e.GetType().Name + ": " + e.Message); }
                    run.Log($"templates-save: {(removed != null ? removed.Count : 0)} content IDs of the mod taken out of the content tables");
                }
                string error = null;
                int restored = -1;
                Awaitable<GameObject[]> aw = null;
                try
                {
                    var state = pass == "from the game's file alone"
                        ? JsonConvert.DeserializeObject<SavedSceneState>(CompressionUtils.ReadCompressedFile(Path.Combine(RecompPaths.PersistentDataPath, "Vault/Scenes", SceneName + ".json.gz")))
                        : VaultSystem.GetSavedScene(SceneName);
                    aw = ObjectSerialization.RestoreScene(state);
                }
                catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                if (aw != null)
                {
                    var awaiter = aw.GetAwaiter();
                    float r0 = Time.realtimeSinceStartup;
                    while (!awaiter.IsCompleted && Time.realtimeSinceStartup - r0 < 30f) yield return null;
                    if (!awaiter.IsCompleted) error = "the load did not end within 30 s";
                    else
                    {
                        try { var objs = awaiter.GetResult(); restored = objs != null ? objs.Length : -1; }
                        catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
                    }
                }
                yield return run.WaitGame(1f);
                var world = World(out int emptyRounds);
                foreach (var line in world) run.Log("templates-save: loaded " + pass + ": " + line);
                run.Check("save: the scene loaded back " + pass + " without an exception", error == null, error ?? restored + " objects");
                run.Check("save: the scene loaded back " + pass + ": no empty round in any magazine or chamber", emptyRounds == 0, emptyRounds + " empty rounds; " + world.Count + " saved objects in the level");
                if (pass == "with the mod")
                    run.Check("save: the scene loaded back with the mod: the mod pistols, the mod magazine's rounds, and the laser on the rail of its own",
                              world.Any(l => l.StartsWith(Kit.Id("TestPistol"))) && world.Any(l => l.StartsWith(Kit.Id("TestRailPistol"))) &&
                              world.Any(l => l.StartsWith(Kit.Id("TestMag33")) && l.Contains(Kit.Id("TestRound9Hot"))) && Attached("TopRail"),
                              string.Join(" | ", world.Where(l => l.Contains(prefix)).Take(8)));
                if (pass == "from the game's file alone")
                    run.Check("save: the scene loaded from the game's file alone holds no mod item", !world.Any(l => l.Contains(prefix)),
                              string.Join(" | ", world.Where(l => l.Contains(prefix)).Take(8)));
                if (removed != null) PutBack(removed);
            }
            run.ClearEverything();
        }

        // ------------------------------------------------------------------------------------------------ the folder
        /// <summary>null when the game's data folder is the runner's private one, else why saving is not allowed</summary>
        internal static string SafeFolder(SelfTestRun run)
        {
            try
            {
                string pdp = Path.GetFullPath(RecompPaths.PersistentDataPath).TrimEnd('\\', '/');
                string want = Path.GetFullPath(Path.Combine(run.OutputFolder ?? "", "userdata")).TrimEnd('\\', '/');
                string unity = Path.GetFullPath(Application.persistentDataPath).TrimEnd('\\', '/');
                var args = Environment.GetCommandLineArgs();
                int i = Array.FindIndex(args, a => string.Equals(a, RecompPaths.UserDataArg, StringComparison.OrdinalIgnoreCase));
                string arg = i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]).TrimEnd('\\', '/') : null;
                if (!RecompPaths.Redirected) return "the game's data folder is not redirected";
                if (arg == null) return "the game was not started with " + RecompPaths.UserDataArg;
                if (!string.Equals(pdp, want, StringComparison.OrdinalIgnoreCase) || !string.Equals(pdp, arg, StringComparison.OrdinalIgnoreCase))
                    return $"the data folder {pdp} is not the runner's {want}";
                if (string.Equals(pdp, unity, StringComparison.OrdinalIgnoreCase)) return "the data folder is the player's own";
                return null;
            }
            catch (Exception e) { return "the data folder cannot be read (" + e.GetType().Name + ": " + e.Message + ")"; }
        }

        // ------------------------------------------------------------------------------------------------ saving
        // ------------------------------------------------------------------------------------------------ TubeKit's side
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        static Type T(string name) => KitDll.GetType("TubeKit.Backend." + name);
        /// <summary>a static method of TubeKit's by its name and its number of parameters (one form of each is meant)</summary>
        static void Call(string type, string method, params object[] args) =>
            T(type).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);
        static object Field(string type, string name) =>
            T(type)?.GetField(name, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)?.GetValue(null);

        /// <summary>null when the three features are on and the wrapper is in place, else what is not</summary>
        static string Features()
        {
            var problems = new List<string>();
            foreach (var t in new[] { "SaveForms", "SaveJson", "SaveCompanions" })
                if (!(Field(t, "Status") is Feature f) || !f.IsAvailable) problems.Add(t + " " + (Field(t, "Status") as Feature)?.State);
            var wrapped = T("SaveJson")?.GetProperty("Wrapped", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
            if (!(wrapped is bool w && w)) problems.Add("the JSON wrapper is not in place");
            return problems.Count == 0 ? null : string.Join("; ", problems);
        }

        /// <summary>
        /// a vault object saved as the vault page saves it (TubeKit's vault flag on), the game's file read back as text;
        /// before: the same object's save with the full pass off, the game's pass alone
        /// </summary>
        static string SaveObject(GameObject go, string name, out string note, out string before)
        {
            note = null;
            before = null;
            if (go == null) { note = "no object to save"; return null; }
            Call("SaveForms", "VaultIn");
            CompoundObjectState state;
            try
            {
                state = ObjectSerialization.SaveObjectState(go);
                if (state == null) { note = "not saved at all (the game found nothing to save in it)"; return null; }
                VaultSystem.SaveObject(state, name);
            }
            finally { Call("SaveForms", "VaultOut", new object[] { null }); }
            Call("SaveForms", "SetOff", true);
            try { var old = ObjectSerialization.SaveObjectState(go); before = old != null ? JsonConvert.SerializeObject(old) : null; }
            finally { Call("SaveForms", "SetOff", false); }
            return ReadGame("Objects", name);
        }

        /// <summary>
        /// the scene written to the vault: the game's own scene save when it gave one, else the scene's compounds saved with
        /// their roots. before: the same save again with the full pass off
        /// </summary>
        static string SaveScene(SavedSceneState gameScene, out string before)
        {
            before = null;
            bool byRoots = gameScene == null;
            Call("SaveForms", "VaultIn");
            try
            {
                var state = gameScene ?? Kit.SceneByRoots();
                if (state == null) return null;
                VaultSystem.SaveScene(state, SceneName);
            }
            finally { Call("SaveForms", "VaultOut", new object[] { null }); }
            Call("SaveForms", "SetOff", true);
            try
            {
                var old = byRoots ? Kit.SceneByRoots() : ObjectSerialization.SaveSceneState();
                before = old != null ? JsonConvert.SerializeObject(old) : null;
            }
            finally { Call("SaveForms", "SetOff", false); }
            return ReadGame("Scenes", SceneName);
        }

        /// <summary>one of TubeKit's save counters (SaveForms' depth, vault, full), or -1 when it is not found</summary>
        static int Scope(string field)
        {
            var f = T("SaveForms").GetField(field, BindingFlags.Static | BindingFlags.NonPublic);
            return f != null && f.GetValue(null) is int n ? n : -1;
        }

        static string ReadGame(string kind, string name)
        {
            string p = Path.Combine(RecompPaths.PersistentDataPath, "Vault", kind, name + ".json.gz");
            return File.Exists(p) ? CompressionUtils.ReadCompressedFile(p) : null;
        }

        /// <summary>the full form in TubeKit's file for a vault entry when its stamp matches the game's file, else null and why</summary>
        static string Companion(string kind, string name, out string why)
        {
            why = null;
            string rel = "Vault/" + kind + "/" + name + ".json.gz";
            string path = (string)T("SaveCompanions").GetMethod("CompanionFor", BindingFlags.Static | BindingFlags.NonPublic, null,
                                                                 new[] { typeof(string) }, null).Invoke(null, new object[] { rel });
            if (!File.Exists(path)) { why = "no file " + path; return null; }
            var args = new object[] { rel, false };
            // ReadFull has two forms: the one with (string, out bool)
            var read = T("SaveCompanions").GetMethod("ReadFull", BindingFlags.Static | BindingFlags.NonPublic, null,
                                                       new[] { typeof(string), typeof(bool).MakeByRefType() }, null);
            var full = (string)read.Invoke(null, args);
            if (full == null) why = "its stamp does not match the game's file";
            return full;
        }

        /// <summary>the scene's groups as a sorted list of their JSON: the game finds the scene's objects in no set order</summary>
        static bool SameGroups(string a, string b)
        {
            try
            {
                List<string> G(string t) => JObject.Parse(t)["ObjectsInScene"].Select(x => x.ToString(Formatting.None)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var ja = JObject.Parse(a); var jb = JObject.Parse(b);
                ja.Remove("ObjectsInScene"); jb.Remove("ObjectsInScene");
                return JToken.DeepEquals(ja, jb) && G(a).SequenceEqual(G(b));
            }
            catch (Exception) { return false; }
        }

        static string FirstDiff(string a, string b)
        {
            int i = 0;
            while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
            int from = System.Math.Max(0, i - 40);
            return $"{i}: ...{a.Substring(from, System.Math.Min(80, a.Length - from))}... and ...{b.Substring(from, System.Math.Min(80, b.Length - from))}...";
        }

        /// <summary>the sorted keys of every component state of the first object of a saved group, as "Id.key"</summary>
        static List<string> Keys(string json)
        {
            if (json == null) return null;
            try
            {
                var o = JObject.Parse(json)["Objects"][0];
                return o["Components"].SelectMany(c => ((JObject)c["State"]).Properties().Select(p => (string)c["Id"] + "." + p.Name))
                    .OrderBy(x => x, StringComparer.Ordinal).ToList();
            }
            catch (Exception) { return null; }
        }

        static string Id(GameObject g)
        {
            try { return g.GetComponent<SerializableObjectRoot>()?.ItemDef.RefId; } catch (Exception) { return null; }
        }

        static MagazineWell Well(GameObject g) => g.GetComponentsInChildren<MagazineWell>(true).FirstOrDefault(w => w.CurrentMagazine != null);

        static List<string> Rounds(GameObject g)
        {
            var mag = g.GetComponent<Magazine>();
            return mag == null ? new List<string>() : mag.GetLoadedRounds().Select(r => r?.def != null ? r.def.RefId.RefId : "(empty)").ToList();
        }

        static bool Attached(string mount) =>
            UnityEngine.Object.FindObjectsByType<Attachment>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(a => a != null && a.AttachedMount != null && a.AttachedMount.name == mount);

        /// <summary>a vault entry read through the vault and loaded as the page's Load does: the check on what came</summary>
        static IEnumerator LoadEntry(SelfTestRun run, Place place, Dictionary<string, string> saved, string labelStart, Func<GameObject[], string, bool> ok, string what)
        {
            var kv = saved.FirstOrDefault(x => x.Key.StartsWith(labelStart, StringComparison.Ordinal));
            if (kv.Key == null) { run.Check("load: " + labelStart + ": " + what, false, "not saved"); yield break; }
            GameObject[] got = null;
            string error = null;
            try { got = ObjectSerialization.RestoreObjects(VaultSystem.GetSavedObject(kv.Value), place.Front(1.0f), place.Facing); }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            yield return run.WaitGame(1f);
            string desc = got == null ? "nothing" : string.Join(", ", got.Where(g => g != null).Select(g => Id(g) ?? g.name));
            run.Check("load: " + kv.Key + ": " + what, error == null && got != null && ok(got, kv.Key), error ?? desc);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);
        }

        /// <summary>an object whose every part is a mod item, saved by the vault page: no game file, TubeKit's entry -> (name, path)</summary>
        static IEnumerator PageSave(SelfTestRun run, string label, GameObject go, Action<string, string> done)
        {
            var page = UnityEngine.Object.FindObjectsByType<VaultListItemSpawnerPage>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.gameObject.scene.isLoaded);
            var spawner = page != null ? typeof(VaultListItemSpawnerPage).BaseType.GetField("ItemSpawner", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(page) as ItemSpawner : null;
            var sensed = spawner?.VendOS?.Vendo?.SpawnShelfSensor?.SensedObjects;
            var vrb = go != null ? go.GetComponent<VirtualRigidbody>() : null;
            if (!run.Check("all mod items: " + label + ": the vault page, its shelf's sensed list, and the object are there", page != null && sensed != null && vrb != null,
                           $"page {page != null}, sensed list {sensed != null}, object {vrb != null}")) yield break;
            var bodies = vrb.IsCompound ? vrb.parent.childBodies.ToArray() : new[] { vrb };
            int before = Field("SaveCompanions", "AllModWritten") is int n ? n : -1;
            var keep = sensed.ToList();
            string objects = Path.Combine(RecompPaths.PersistentDataPath, "Vault", "Objects");
            var gameBefore = new HashSet<string>(Directory.Exists(objects) ? Directory.GetFiles(objects) : new string[0]);
            string dir = Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", "Vault", "Objects");
            var compBefore = new HashSet<string>(Directory.Exists(dir) ? Directory.GetFiles(dir) : new string[0]);
            string error = null;
            try
            {
                sensed.Clear();
                sensed.Add(bodies);
                page.SaveObject();
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            finally { sensed.Clear(); sensed.AddRange(keep); }
            int after = Field("SaveCompanions", "AllModWritten") is int m ? m : -1;
            var gameNew = (Directory.Exists(objects) ? Directory.GetFiles(objects) : new string[0]).Where(f => !gameBefore.Contains(f)).ToList();
            var compNew = (Directory.Exists(dir) ? Directory.GetFiles(dir, "*.tubekit.json.gz") : new string[0]).Where(f => !compBefore.Contains(f)).ToList();
            string path = compNew.Count == 1 ? compNew[0] : null;
            string name = null;
            try { if (path != null) name = (string)JObject.Parse(CompressionUtils.ReadCompressedFile(path))["name"]; } catch (Exception) { }
            run.Check("all mod items: " + label + ": the vault page wrote no game file, and TubeKit kept the entry in its own folder",
                      error == null && after == before + 1 && gameNew.Count == 0 && name != null,
                      $"{error ?? "no exception"}; entries kept {after - before}; new game files {gameNew.Count}; new TubeKit files {compNew.Count}; {name ?? "no entry"}");
            if (name != null) run.Check("all mod items: " + label + ": the vault lists the entry", VaultSystem.GetSavedObjects().Contains(name), name);
            done(name, path);
        }

        /// <summary>an all-mod entry loaded as the page's Load does, then deleted: its TubeKit file goes too</summary>
        static IEnumerator AllModLoad(SelfTestRun run, Place place, string label, string name, string path, Func<GameObject[], bool> ok, string what)
        {
            if (name == null) { run.Check("all mod items: " + label + ": the entry loads: " + what, false, "not saved"); yield break; }
            GameObject[] got = null;
            string error = null;
            try { got = ObjectSerialization.RestoreObjects(VaultSystem.GetSavedObject(name), place.Front(1.0f), place.Facing); }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            yield return run.WaitGame(1f);
            run.Check("all mod items: " + label + ": the entry loads: " + what, error == null && got != null && ok(got),
                      error ?? (got == null ? "nothing" : string.Join(", ", got.Where(g => g != null).Select(g => Id(g) ?? g.name))));
            VaultSystem.DeleteSavedObject(name);
            run.Check("all mod items: " + label + ": deleting the entry deletes TubeKit's file", path != null && !File.Exists(path), path);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);
        }

        /// <summary>
        /// the switch off (TubeKit's default): no patch of the vault part is installed, the JSON wrapper is not in place,
        /// and a vault save of an object with a mod round writes the game's file only, naming no mod ID
        /// </summary>
        static IEnumerator SwitchOff(SelfTestRun run, GameObject go)
        {
            bool booted = T("SaveSwitch")?.GetProperty("VaultBooted", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is bool b && b;
            var owners = new List<string>();
            foreach (var m in new System.Reflection.MethodBase[]
            {
                typeof(VaultSystem).GetMethod(nameof(VaultSystem.SaveObject), new[] { typeof(CompoundObjectState), typeof(string) }),
                typeof(VaultSystem).GetMethod(nameof(VaultSystem.GetSavedObject), new[] { typeof(string) }),
                typeof(ObjectSerialization).GetMethod(nameof(ObjectSerialization.SaveObjectState), new[] { typeof(GameObject), typeof(bool) }),
                typeof(VaultListItem).GetMethod(nameof(VaultListItem.Setup), new[] { typeof(string), typeof(string), typeof(VaultListItemSpawnerPage), typeof(bool) }),
            })
            {
                var info = m != null ? HarmonyLib.Harmony.GetPatchInfo(m) : null;
                if (info != null) owners.AddRange(info.Owners.Where(o => o.Contains("Items.Saves") || o.Contains("Items.SaveCompanions") || o.Contains("Items.VaultLines") || o.Contains("Items.SaveJson")));
            }
            bool wrapped = T("SaveJson")?.GetProperty("Wrapped", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is bool w && w;
            run.Check("the switch off: no patch of the vault part is installed and the JSON wrapper is not in place",
                      !booted && owners.Count == 0 && !wrapped, $"booted {booted}, wrapper {wrapped}, patches by {string.Join(", ", owners.Distinct())}");
            string name = SceneName + "_SwitchOff";
            string tk = Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves");
            int before = Directory.Exists(tk) ? Directory.GetFiles(tk, "*", SearchOption.AllDirectories).Length : 0;
            string text = null, error = null;
            try
            {
                var state = ObjectSerialization.SaveObjectState(go);
                VaultSystem.SaveObject(state, name);
                text = ReadGame("Objects", name);
            }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            int after = Directory.Exists(tk) ? Directory.GetFiles(tk, "*", SearchOption.AllDirectories).Length : 0;
            run.Check("the switch off: a vault save writes the game's file only, naming no mod ID, and no file of TubeKit's",
                      error == null && text != null && ModIds(text).Count == 0 && after == before,
                      $"{error ?? "no exception"}; mod IDs {ModIds(text).Count}; TubeKit's files {before} then {after}");
            VaultSystem.DeleteSavedObject(name);
            yield break;
        }

        /// <summary>the attachment brought to the rail as a hand brings it, its attach point on the rail's point, and put on</summary>
        static string PutOn(Attachment att, AttachmentMount mount)
        {
            if (att.AttachPoints == null || att.AttachPoints.Length == 0) return att.name + " has no attach point";
            var p = att.AttachPoints[0].Point;
            var rot = mount.transform.rotation * Quaternion.Inverse(p.localRotation);
            var pos = mount.transform.position - rot * p.localPosition;
            Kit.Put(att.gameObject, pos, rot);
            if (!mount.TryFit(att, out _, out _, out _, out _, out _, out _, out _, out _))
                return $"the rail {mount.name} does not take {att.name}";
            if (!att.TryAttach(mount)) return $"the game did not put {att.name} on {mount.name}";
            return att.Attached && att.AttachedMount == mount ? null : $"{att.name} did not stay on {mount.name}";
        }

        static List<string> Ids(string text)
        {
            if (text == null) return new List<string>();
            return Regex.Matches(text, "extref://[^\"\\\\\\s]+").Cast<Match>().Select(m => m.Value).ToList();
        }

        static List<string> ModIds(string text) => Ids(text).Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Distinct().ToList();

        /// <summary>what a save holds, as its content IDs with their counts</summary>
        static string Holds(string text) =>
            string.Join(", ", Ids(text).GroupBy(x => x).OrderBy(g => g.Key).Select(g => g.Key + " x" + g.Count()));

        /// <summary>the lines of a save that name the mod, for a failed check</summary>
        static string Lines(string text)
        {
            var hits = text.Split(new[] { ',', '{', '}' }).Where(l => l.Contains(prefix)).Take(6).Select(l => l.Trim());
            return " (" + string.Join(" | ", hits) + ")";
        }

        static string Safe(string label) => Regex.Replace(label, "[^A-Za-z0-9]+", "_").Trim('_');

        static void Write(SelfTestRun run, string file, string text)
        {
            try { File.WriteAllText(Path.Combine(run.OutputFolder, file), text); }
            catch (Exception e) { run.Log("writing " + file + ": " + e.Message); }
        }

        // ------------------------------------------------------------------------------------------------ the game's objects
        static string ChamberRound(GameObject gun)
        {
            try { return gun.GetComponent<FirearmBase>().GetBarrel(0).chamber.LoadedRound()?.def?.RefId.RefId; }
            catch (Exception) { return null; }
        }

        static string RoundOf(GameObject go)
        {
            try { return go.GetComponent<Round>()?.roundData?.def?.RefId.RefId; }
            catch (Exception) { return null; }
        }

        /// <summary>the chambered round let out unfired, as the game does when the slide is racked: the game spawns it</summary>
        static GameObject EjectLive(GameObject gun)
        {
            var round = gun.GetComponent<FirearmBase>().GetBarrel(0).chamber.Eject(false);
            return round != null ? round.gameObject : null;
        }

        /// <summary>one line per saved object in the level, and the number of empty rounds in magazines and chambers</summary>
        static List<string> World(out int emptyRounds)
        {
            emptyRounds = 0;
            var lines = new List<string>();
            foreach (var s in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (s == null) continue;
                string line;
                try { line = s.ItemDef.RefId ?? "(no item)"; } catch (Exception) { line = "(no item)"; }
                var mag = s.GetComponent<Magazine>();
                if (mag != null)
                {
                    var rs = mag.GetLoadedRounds();
                    emptyRounds += rs.Count(r => r == null || r.def == null);
                    line += ": rounds " + string.Join(", ", rs.GroupBy(r => r == null || r.def == null ? "(empty)" : r.def.RefId.RefId).Select(g => g.Key + " x" + g.Count()));
                }
                var gun = s.GetComponent<FirearmBase>();
                if (gun != null)
                {
                    try
                    {
                        var ch = gun.GetBarrel(0)?.chamber;
                        var rd = ch != null && ch.Loaded() ? ch.LoadedRound() : null;
                        if (ch != null && ch.Loaded() && (rd == null || rd.def == null)) emptyRounds++;
                        line += ": chamber " + (ch == null || !ch.Loaded() ? "(empty)" : rd?.def != null ? rd.def.RefId.RefId : "(a round with no item)");
                        var w = gun.GetMagazineWell(0);
                        line += ", magazine " + (w != null && w.CurrentMagazine != null ? w.CurrentMagazine.name : "(none)");
                    }
                    catch (Exception e) { line += ": " + e.GetType().Name; }
                }
                var round = s.GetComponent<Round>();
                if (round != null) line += ": round " + (round.roundData?.def != null ? round.roundData.def.RefId.RefId : "(empty)");
                lines.Add(line);
            }
            return lines;
        }

        // ------------------------------------------------------------------------------------------------ a game without the mod
        static Dictionary<string, ReferencableAsset> Table() =>
            (Dictionary<string, ReferencableAsset>)typeof(ContentLoadManager).GetField("ReferencableAssetsByExtRef",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).GetValue(null);

        /// <summary>the mod's content IDs out of the content tables (modPrefix: "extref://module/", default this suite's)</summary>
        internal static Dictionary<string, ReferencableAsset> TakeOut(string modPrefix = null)
        {
            var t = Table();
            var removed = new Dictionary<string, ReferencableAsset>();
            string pre = modPrefix ?? prefix;
            if (string.IsNullOrEmpty(pre)) throw new ArgumentException("no content module to take out");
            foreach (var key in t.Keys.Where(k => k != null && k.StartsWith(pre, StringComparison.Ordinal)).ToList())
            {
                removed[key] = t[key];
                t.Remove(key);
            }
            return removed;
        }

        internal static void PutBack(Dictionary<string, ReferencableAsset> removed)
        {
            var t = Table();
            foreach (var kv in removed) t[kv.Key] = kv.Value;
        }
    }
}
