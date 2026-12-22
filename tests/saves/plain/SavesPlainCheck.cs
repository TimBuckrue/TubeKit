// The check of saves without TubeKit: a BepInEx plugin that does not reference TubeKit, run by
// "tubekit.py test --without-tubekit" on the save folder a run with TubeKit left (run_pair.py makes the pair one
// command). Started by -tubekit-selftest tubekit.test.saves.plain:plain, it:
//   - fails loudly when TubeKit is loaded after all (its assembly, or its plugin GUID);
//   - waits for the Hub, and checks the player the game restored there from the profile file: no exception from the
//     game's loading since the start, and no item outside the game's own module in the hands, pockets, or worn items;
//   - reads the profile's uploaded items (the ChipR's, footlong.base/VendOS) through the game's own save component: no
//     exception and no item outside the game's own module;
//   - loads the Indoor Range as the wrist menu does;
//   - reads every vault entry (items, loadouts, scenes) through the game's own VaultSystem, as the plain game does;
//   - checks that none names a content ID outside the game's own module, and restores each in front of the player,
//     recording what came back and every exception logged while it did, and the same for every item of the InVentO's
//     pages, read by the game's own save component;
//   - writes <out>\plain_check.json with each entry, and the results file TubeKit's runner reads
//     (<GUID>.<suite>.selftest.json, format 1), then quits.
// It changes nothing in the save folder: it only reads entries and restores them into the level.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using BepInEx.Bootstrap;
using Footlong;
using Footlong.Content;
using Footlong.Save;
using Footlong.Serialization;
using Newtonsoft.Json;
using UnityEngine;

namespace TubeKitSavesPlain
{
    [BepInPlugin(Guid, "TubeKit Saves Plain Check", "0.2.0")]
    public class SavesPlainCheck : BaseUnityPlugin
    {
        const string Guid = "tubekit.test.saves.plain";
        const string Suite = "plain";
        const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        string outDir, request, stage = "start";
        readonly List<Dictionary<string, object>> checks = new List<Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> entries = new List<Dictionary<string, object>>();
        readonly List<string> heard = new List<string>();
        int exceptions, unpauses;
        bool armed;

        void Update()
        {
            if (!armed || Application.isFocused) return;
            try
            {
                if (Pause.IsPaused && !Transitioning())
                {
                    Pause.ForceUnpauseGame();
                    unpauses++;
                    Logger.LogInfo($"the window lost focus and the game paused itself: unpaused ({unpauses} so far)");
                }
            }
            catch (Exception) { }
        }

        /// <summary>a scene change or its loading screen is up</summary>
        static bool Transitioning()
        {
            if (FLSceneManager.IsLoadingNewScene) return true;
            var ls = FLSceneManager._loadingScreen;
            return ls != null && ls.isActiveAndEnabled && ls.gameObject.activeInHierarchy;
        }
        float t0;
        string started;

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
            Logger.LogInfo("the check without TubeKit is armed: results to " + outDir);
            // a desktop run's window is put aside and loses focus: the game would pause itself and hold every scene
            // change at its fade (TubeKit's own self-test does the same two things, SelfTestRunner)
            Application.runInBackground = true;
            // the desktop run's hands made ready before the Hub restores what they held (DesktopHands.cs)
            DesktopHands.Install(Guid);
            armed = true;
            Write(false, -1, "running", null);
            StartCoroutine(Run());
        }

        // ------------------------------------------------------------------------------------------------ results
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
                    ["mod"] = new Dictionary<string, object> { ["guid"] = Guid, ["name"] = "TubeKit Saves Plain Check", ["version"] = "0.2.0", ["suites"] = new[] { Suite } },
                    ["suite"] = Suite, ["tubekit"] = null, ["started"] = started, ["ended"] = complete ? DateTime.UtcNow.ToString("o") : null,
                    ["seconds"] = System.Math.Round(Time.realtimeSinceStartup - t0, 1), ["passed"] = passed, ["failed"] = failed,
                    ["exit"] = exit, ["end"] = end, ["reason"] = reason, ["stage"] = stage, ["focus_unpauses"] = unpauses,
                    ["plugins"] = Chainloader.PluginInfos.Keys.ToArray(), ["checks"] = checks, ["pictures"] = new object[0], ["complete"] = complete,
                };
                string file = Path.Combine(outDir, Guid + "." + Suite + ".selftest.json");
                File.WriteAllText(file + ".tmp", JsonConvert.SerializeObject(data, Formatting.Indented), new UTF8Encoding(false));
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".tmp", file);
                var txt = new StringBuilder();
                foreach (var c in checks) txt.AppendLine($"check {(int)c["n"]:00} {((bool)c["ok"] ? "PASS" : "FAIL")} {c["what"]}: {c["detail"]}");
                txt.AppendLine($"self-test {request}: {passed} passed, {failed} failed");
                File.WriteAllText(Path.Combine(outDir, Guid + "." + Suite + ".selftest.txt"), txt.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) { Logger.LogError("writing the results: " + e); }
        }

        readonly List<string> elsewhere = new List<string>();

        /// <summary>
        /// an exception counts against an entry only when its stack runs through the game's saving and loading (its
        /// Serialization, Save, and VaultSystem code): another object of the level throwing in its own Update at the same
        /// moment is not the entry's doing, and is listed apart
        /// </summary>
        internal static bool FromLoading(string stack) =>
            stack != null && (stack.Contains("Footlong.Serialization.") || stack.Contains("Footlong.VaultSystem") || stack.Contains("Footlong.Save.") ||
                              stack.Contains("Footlong.Player.Restore") || stack.Contains("Footlong.Player.Start") || stack.Contains("Footlong.HubPlayerStateSaver") ||
                              stack.Contains("Footlong.Pocket.RestoreState") || stack.Contains("Footlong.GridStorage.RestoreState") || stack.Contains("Footlong.InventoryManager"));

        void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Exception) return;
            string line = (text.Length > 300 ? text.Substring(0, 300) : text) + " @ " + (stack ?? "").Split('\n')[0].Trim();
            if (!FromLoading(stack))
            {
                if (elsewhere.Count < 20) elsewhere.Add(line);
                return;
            }
            exceptions++;
            if (heard.Count < 8) heard.Add(line);
        }

        // ------------------------------------------------------------------------------------------------ the run
        IEnumerator Run()
        {
            Application.logMessageReceived += OnLog;
            stage = "TubeKit is not loaded";
            var tk = AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "TubeKit").Select(a => a.Location).ToList();
            bool tkPlugin = Chainloader.PluginInfos.ContainsKey("retubed.tubekit");
            Check("TubeKit is not loaded: no TubeKit assembly and no TubeKit plugin", tk.Count == 0 && !tkPlugin,
                  tk.Count == 0 && !tkPlugin ? "plugins: " + string.Join(", ", Chainloader.PluginInfos.Keys.ToArray())
                                             : "TUBEKIT IS LOADED: " + string.Join(", ", tk) + (tkPlugin ? " (plugin retubed.tubekit)" : ""));
            if (tk.Count > 0 || tkPlugin)
            {
                Logger.LogError("TubeKit is loaded in a run that must be without it: this run proves nothing.");
                Finish();
                yield break;
            }

            stage = "the Hub";
            float until = Time.realtimeSinceStartup + 600f;
            while (!Settled() && Time.realtimeSinceStartup < until) yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(3f);
            Check("the game reached the Hub", Settled(), Settled() ? "settled" : "not settled in 600 s");

            // the player as the game alone restored it at the Hub's start (HubPlayerStateSaver, from the profile file)
            stage = "the player at the Hub's start";
            yield return PlayerAtStart();

            // the profile's uploads, read by the game's own save component (stage 5: TubeKit keeps mod uploads in its own record)
            stage = "the uploads";
            Uploads();

            stage = "the Indoor Range";
            SceneDef def = null;
            try { def = ExternalReference<SceneDef>.Create(IndoorRange).GetAsset(); } catch (Exception) { }
            var hub = SceneSettings.Current;
            if (def != null)
            {
                // as TubeKit's own LevelLoad: a pause left over would hold the level at time scale 0
                try { if (Pause.IsPaused) Pause.ForceUnpauseGame(); } catch (Exception) { }
                Logger.LogInfo("loading " + IndoorRange);
                FLSceneManager.SceneTransitionAsync(def, def.GameMode != null && def.GameMode.KeepPlayerStateFromHub, true);
                until = Time.realtimeSinceStartup + 300f;
                yield return new WaitForSecondsRealtime(2f);
                // the level's own SceneSettings names another SceneDef than the content ID asked for (the Indoor Range is
                // SceneDef_ProvingGrounds): a new SceneSettings, settled, is the level
                while (!(Settled() && SceneSettings.Current != null && SceneSettings.Current != hub) && Time.realtimeSinceStartup < until)
                    yield return new WaitForSecondsRealtime(0.5f);
                yield return new WaitForSecondsRealtime(2f);
            }
            bool inRange = def != null && Settled() && SceneSettings.Current != null && SceneSettings.Current != hub;
            string now = SceneSettings.Current != null && SceneSettings.Current.SceneDef != null ? SceneSettings.Current.SceneDef.RefId.RefId : "none";
            Check("the Indoor Range loaded", inRange, def == null ? "no such level" : (inRange ? "now " : "not loaded in 300 s, still ") + now);

            // the control: the same restore of a scene with nothing of the run's in it, as the game would write it here
            stage = "the control";
            yield return Control();

            stage = "the vault";
            var objects = VaultSystem.GetSavedObjects();
            var loadouts = VaultSystem.GetSavedLoadouts();
            var scenes = VaultSystem.GetSavedScenes();
            Check("the save folder has vault entries, a player's save, or uploads from the run with TubeKit", objects.Length + loadouts.Length + scenes.Length > 0 || playerSaved || uploadsSaved,
                  $"{objects.Length} item(s), {loadouts.Length} loadout(s), {scenes.Length} scene(s), a player's save {playerSaved}, uploads {uploadsSaved}");
            string tkFolder = Path.Combine(Footlong.PortCompat.RecompPaths.PersistentDataPath, "TubeKit");
            Logger.LogInfo("TubeKit's own folder " + (Directory.Exists(tkFolder) ? "is there, and nothing here reads it" : "is not there"));

            foreach (var name in objects) yield return Entry("Objects", name, () => VaultSystem.GetSavedObject(name),
                                                              x => Restore((CompoundObjectState)x));
            foreach (var name in loadouts) yield return Entry("Loadouts", name, () => VaultSystem.GetSavedLoadout(name),
                                                               x => Restore(((SavedPlayerState.SavedWearableSlot[])x).Where(s => s?.State != null).Select(s => s.State).ToArray()));
            foreach (var name in scenes) yield return Scene(name);

            // the InVentO's pages, read by the game's own save component, each stored item restored as an entry is
            stage = "the inventory";
            List<GridStorage.SavedState> pages = null;
            try { pages = SaveManager.CurrentProfile.GetOrCreateComponent<InventoryManager.InventorySaveData>("footlong.base", "Inventory").InventoryPages; }
            catch (Exception x) { Check("the inventory is read by the game alone", false, x.GetType().Name + ": " + x.Message); }
            if (pages != null)
                for (int p = 0; p < pages.Count; p++)
                {
                    var items = pages[p]?.items;
                    if (items == null) continue;
                    for (int i = 0; i < items.Count; i++)
                    {
                        var c = items[i]?.contents;
                        if (c == null) continue;
                        yield return Entry("Inventory", $"page {p} item {i}", () => c, x => Restore((CompoundObjectState)x));
                    }
                }

            if (elsewhere.Count > 0)
                Logger.LogInfo($"exceptions thrown meanwhile by other code (not counted against an entry): {string.Join(" || ", elsewhere)}");
            int bad = entries.Count(e => !(bool)e["ok"]);
            Check("every vault entry and inventory item is read and loaded by the game alone, with no exception and no mod content ID", (entries.Count > 0 || playerSaved || uploadsSaved) && bad == 0,
                  $"{entries.Count} entries, {bad} with a problem");
            try { File.WriteAllText(Path.Combine(outDir, "plain_check.json"), JsonConvert.SerializeObject(entries, Formatting.Indented), new UTF8Encoding(false)); }
            catch (Exception e) { Logger.LogError("plain_check.json: " + e.Message); }
            Finish();
        }

        void Finish()
        {
            Application.logMessageReceived -= OnLog;
            stage = "done";
            bool ok = checks.Count > 0 && checks.All(c => (bool)c["ok"]);
            Write(true, ok ? 0 : 1, "finished", ok ? null : "a check failed");
            Logger.LogInfo($"self-test {request}: {checks.Count(c => (bool)c["ok"])} passed, {checks.Count(c => !(bool)c["ok"])} failed");
            StartCoroutine(Quit());
        }

        IEnumerator Quit()
        {
            yield return new WaitForSecondsRealtime(2f);
            Application.Quit(0);
        }

        static bool Settled()
        {
            try
            {
                return Singleton<Player>.I != null && !Transitioning() && SceneSettings.Current != null;
            }
            catch (Exception) { return false; }
        }

        static Vector3 Front(float ahead)
        {
            var p = Singleton<Player>.I != null ? Singleton<Player>.I.transform : null;
            if (p == null) return new Vector3(0, 1.2f, ahead);
            var fwd = p.forward; fwd.y = 0; if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward; fwd.Normalize();
            return p.position + fwd * ahead + Vector3.up * 1.2f;
        }

        static List<string> ModIds(string json)
        {
            if (json == null) return new List<string>();
            return Regex.Matches(json, "extref://([^/\"\\\\]+)/[^\"\\\\\\s]*").Cast<Match>()
                .Where(m => m.Groups[1].Value != "footlong.base").Select(m => m.Value).Distinct().ToList();
        }

        List<string> Restore(params CompoundObjectState[] states)
        {
            var got = new List<string>();
            foreach (var st in states)
            {
                var objs = ObjectSerialization.RestoreObjects(st, Front(1.2f), Quaternion.identity);
                foreach (var g in objs ?? new GameObject[0])
                {
                    if (g == null) { got.Add("(null)"); continue; }
                    var s = g.GetComponent<SerializableObjectRoot>();
                    got.Add(s != null ? s.ItemDef.RefId : g.name);
                    UnityEngine.Object.Destroy(g, 1.5f);
                }
            }
            return got;
        }

        IEnumerator Entry(string kind, string name, Func<object> read, Func<object, List<string>> restore)
        {
            var e = new Dictionary<string, object> { ["kind"] = kind, ["name"] = name };
            exceptions = 0; heard.Clear();
            string error = null;
            List<string> mods = null, got = null;
            try
            {
                var state = read();
                if (state == null) error = "the game read nothing";
                else
                {
                    mods = ModIds(JsonConvert.SerializeObject(state));
                    got = restore(state);
                }
            }
            catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
            yield return new WaitForSecondsRealtime(1f);
            e["error"] = error;
            e["modIds"] = mods;
            e["restored"] = got;
            e["exceptionsLogged"] = exceptions;
            e["exceptions"] = heard.ToList();
            e["ok"] = error == null && exceptions == 0 && (mods == null || mods.Count == 0);
            entries.Add(e);
            Check($"{kind}\\{name}: read and loaded by the game alone", (bool)e["ok"],
                  error ?? $"{(got != null ? got.Count : 0)} object(s): {string.Join(", ", got ?? new List<string>())}; mod IDs {mods?.Count ?? 0}; exceptions {exceptions} {string.Join(" || ", heard)}");
        }

        bool playerSaved;

        /// <summary>every item the player holds, wears, or has in a pocket, by its content ID</summary>
        static List<string> PlayerItems()
        {
            var ids = new List<string>();
            var p = Singleton<Player>.I;
            if (p == null) return ids;
            var roots = new List<GameObject>();
            foreach (var hand in new[] { p.LeftInteractionHand, p.RightInteractionHand })
                if (hand != null && hand.HoldingInteractable != null) roots.Add(hand.HoldingInteractable.gameObject);
            try
            {
                foreach (var q in p.pockets.AllPockets())
                    if (q != null && !q.virtualPocket && q.Occupied && q.GetMainStored() != null) roots.Add(q.GetMainStored().gameObject);
                foreach (var slot in p.wearableSlots.NonCosmeticSlots())
                    if (slot != null && slot.Occupied)
                    {
                        var worn = slot.Storage.GetObjectToSerialize();
                        if (worn == null) continue;
                        roots.Add(worn);
                        foreach (var q in worn.GetComponentsInChildren<Pocket>(true))
                            if (q != null && !q.virtualPocket && q.Occupied && q.GetMainStored() != null) roots.Add(q.GetMainStored().gameObject);
                    }
            }
            catch (Exception) { }
            foreach (var r in roots)
            {
                var comp = r.GetComponent<CompoundRigidbody>();
                var all = comp != null && comp.childBodies != null ? comp.childBodies.Where(b => b != null).Select(b => b.gameObject) : new[] { r };
                foreach (var g in all)
                    foreach (var s in g.GetComponentsInChildren<SerializableObjectRoot>(true))
                        try { ids.Add(s.ItemDef.RefId); } catch (Exception) { ids.Add("(no item)"); }
            }
            ids.Sort(StringComparer.Ordinal);
            return ids;
        }

        /// <summary>
        /// the player as the game restored it at the Hub's start from the profile file a run with TubeKit wrote: no
        /// exception from the game's loading meanwhile, and no item outside the game's own module
        /// </summary>
        IEnumerator PlayerAtStart()
        {
            string file = null;
            try { file = SaveManager.CurrentProfile.GetFilePath("footlong.base", "PlayerHubState") + ".json.gz"; } catch (Exception) { }
            playerSaved = file != null && File.Exists(file);
            yield return new WaitForSecondsRealtime(1f);
            int start = exceptions;
            var startHeard = heard.ToList();
            exceptions = 0; heard.Clear();
            var ids = PlayerItems();
            var mods = ids.Where(x => x.StartsWith("extref://", StringComparison.Ordinal) && !x.StartsWith("extref://footlong.base/", StringComparison.Ordinal)).Distinct().ToList();
            Check("the Hub's start: the game alone read the player's save with no exception from its loading", start == 0,
                  $"a player's save {(playerSaved ? "is there" : "is not there")}, exceptions {start} {string.Join(" || ", startHeard)}");
            Check("the Hub's start: the player has no mod item", mods.Count == 0,
                  $"{ids.Count} item(s): {string.Join(", ", ids.Select(x => x.Substring(x.LastIndexOf('/') + 1)))}" + (mods.Count > 0 ? ". Mod items: " + string.Join(", ", mods) : ""));
            try { File.WriteAllText(Path.Combine(outDir, "plain_player.json"), JsonConvert.SerializeObject(ids, Formatting.Indented), new UTF8Encoding(false)); }
            catch (Exception e) { Logger.LogError("plain_player.json: " + e.Message); }
        }

        /// <summary>
        /// the profile's uploaded items as the game alone reads them (the ChipR's uploads, footlong.base/VendOS): no
        /// exception, and no item outside the game's own module. TubeKit's record beside it is not read here
        /// </summary>
        bool uploadsSaved;

        void Uploads()
        {
            try { uploadsSaved = File.Exists(SaveManager.CurrentProfile.GetFilePath("footlong.base", "VendOS") + ".json.gz"); } catch (Exception) { }
            string error = null;
            List<string> ids = null;
            int before = exceptions;
            try
            {
                var data = SaveManager.CurrentProfile.GetOrCreateComponent<Footlong.VendOS.VendOS.VendOsSaveData>("footlong.base", "VendOS");
                ids = data.UploadedItems.Select(r => r.RefId).Where(x => x != null).OrderBy(x => x, StringComparer.Ordinal).ToList();
            }
            catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
            var mods = ids?.Where(x => x.StartsWith("extref://", StringComparison.Ordinal) && !x.StartsWith("extref://footlong.base/", StringComparison.Ordinal)).ToList() ?? new List<string>();
            Check("the profile's uploads: the game alone reads them with no exception and no mod item", error == null && exceptions == before && mods.Count == 0,
                  error ?? $"{ids.Count} uploaded: {string.Join(", ", ids.Select(x => x.Substring(x.LastIndexOf('/') + 1)))}" + (mods.Count > 0 ? ". Mod items: " + string.Join(", ", mods) : ""));
            string record = Path.Combine(Footlong.PortCompat.RecompPaths.PersistentDataPath, "TubeKit", "Saves", "SaveData", "Profile" + SaveManager.CurrentProfileIndex, "tubekit", "Uploads.json.gz");
            Logger.LogInfo("TubeKit's record of uploads " + (File.Exists(record) ? "is there, and nothing here reads it" : "is not there"));
        }

        /// <summary>an empty scene of this level, restored as an entry is: it must throw nothing from the game's loading</summary>
        IEnumerator Control()
        {
            exceptions = 0; heard.Clear();
            string error = null;
            Awaitable<GameObject[]> aw = null;
            try
            {
                var state = new SavedSceneState();
                state.SceneRef = SceneSettings.Current.SceneDef.RefId;
                aw = ObjectSerialization.RestoreScene(state);
            }
            catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
            if (aw != null)
            {
                var awaiter = aw.GetAwaiter();
                float r0 = Time.realtimeSinceStartup;
                while (!awaiter.IsCompleted && Time.realtimeSinceStartup - r0 < 30f) yield return null;
                try { awaiter.GetResult(); } catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
            }
            yield return new WaitForSecondsRealtime(1f);
            Check("control: an empty scene of this level restores with no exception from the game's loading", error == null && exceptions == 0,
                  error ?? $"exceptions {exceptions} {string.Join(" || ", heard)}");
        }

        IEnumerator Scene(string name)
        {
            var e = new Dictionary<string, object> { ["kind"] = "Scenes", ["name"] = name };
            exceptions = 0; heard.Clear();
            string error = null;
            List<string> mods = null;
            Awaitable<GameObject[]> aw = null;
            try
            {
                var state = VaultSystem.GetSavedScene(name);
                if (state == null) error = "the game read nothing";
                else
                {
                    mods = ModIds(JsonConvert.SerializeObject(state));
                    aw = ObjectSerialization.RestoreScene(state);
                }
            }
            catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
            int n = -1;
            if (aw != null)
            {
                var awaiter = aw.GetAwaiter();
                float r0 = Time.realtimeSinceStartup;
                while (!awaiter.IsCompleted && Time.realtimeSinceStartup - r0 < 30f) yield return null;
                if (!awaiter.IsCompleted) error = "the load did not end in 30 s";
                else
                {
                    try { n = awaiter.GetResult()?.Length ?? -1; } catch (Exception x) { error = x.GetType().Name + ": " + x.Message; }
                }
            }
            yield return new WaitForSecondsRealtime(1f);
            e["error"] = error; e["modIds"] = mods; e["restored"] = n; e["exceptionsLogged"] = exceptions; e["exceptions"] = heard.ToList();
            e["ok"] = error == null && exceptions == 0 && (mods == null || mods.Count == 0);
            entries.Add(e);
            Check($"Scenes\\{name}: read and loaded by the game alone", (bool)e["ok"],
                  error ?? $"{n} object(s); mod IDs {mods?.Count ?? 0}; exceptions {exceptions} {string.Join(" || ", heard)}");
        }
    }
}
