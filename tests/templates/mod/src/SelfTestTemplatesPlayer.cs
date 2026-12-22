// Suites "templates-player" and "templates-player-restart": mod items in the player's own save (stage 4 of mod items in
// saves). Both run only in the runner's private save folder, and only
// when TubeKit's switch [Saves] ModItemsInVault was on from the start (tests\templates\mod\config\retubed.tubekit.cfg,
// given with --config): the Hub restores the player at its start, before a suite could turn anything on.
//
// templates-player, from a new save folder:
//   setup         in the Indoor Range: the mod pistol holding a game magazine of game rounds in the right hand, a game
//                 G17 holding the mod magazine of mod rounds in the left, the mod magazine and a game magazine of mod
//                 rounds in pockets of the worn belt (the quick belt), and the mod rifle in the player's own pocket
//                 when it takes one
//   game's part   the player's save names no mod ID and is byte for byte the game pass's save of the same player, and
//                 its full form names the mod's items
//   level change  to the Hub, keeping the player: everything is back where it was
//   profile       the Hub's own write of the player: the game's file names no mod ID, TubeKit's file beside it applies
//                 and names the mod
//   missing mod   the full form, with the mod's IDs taken out of the content tables, kept between scenes into the
//                 Indoor Range: no exception, the game's items as saved, the mod's rounds as base rounds, no mod item,
//                 no empty round, the left-out items named. Back in the Hub, the next write is preceded by a backup
//                 that holds TubeKit's files too, and has no mod item, so TubeKit's file says the game's file is complete
//   back          the save made at the start kept between scenes into the range: the setup is back, and still there
//                 after the Hub again, then written for the restart
// Every restore is the game's own at a new scene's start, into empty hands: a restore in the middle of a scene makes a
// hand let go first, and the game's drop throws in a desktop run (also without TubeKit).
//   inventory     when the Hub's InVentO is there: the mod magazine and a game magazine of mod rounds stored in its
//                 grid, the page saved by the game, the game's page with no mod ID, TubeKit's file for the inventory
// It ends with the player holding the setup in the Hub, and leaves what it expects in <data folder>\TubeKitTests.
//
// templates-player-restart, started with --saves of the first run's data folder: the Hub's own start put everything
// back where it was (the hands, the belt, the pocket), and the InVentO's page holds the mod items again.
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Footlong;
using Footlong.Content;
using Footlong.PortCompat;
using Footlong.Save;
using Footlong.Serialization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class PlayerSuite
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        static SelfTestRun R;
        static string prefix;

        // ------------------------------------------------------------------------------------------------ TubeKit's side
        static Type T(string n) => KitDll.GetType("TubeKit.Backend." + n);
        static object Call(string type, string method, params object[] args) =>
            T(type).GetMethods(Any).Single(m => m.Name == method && m.GetParameters().Length == args.Length).Invoke(null, args);
        static object Field(string type, string name) => T(type)?.GetField(name, Any)?.GetValue(null);
        static int Count(string type, string name) => Field(type, name) is int n ? n : -1;
        static object Prop(string type, string name) => T(type)?.GetProperty(name, Any)?.GetValue(null);

        static object TwinOf(object o)
        {
            var a = new object[] { o, null };
            var m = T("SaveForms").GetMethod("TryTwin", Any);
            return m != null && (bool)m.Invoke(null, a) ? a[1] : null;
        }

        /// <summary>the version of TubeKit's file that applies to a profile file now, or null and why</summary>
        static JObject Applying(string rel, out string why)
        {
            var a = new object[] { rel, null };
            var v = T("SaveProfiles").GetMethod("Applying", Any).Invoke(null, a) as JObject;
            why = a[1] as string;
            return v;
        }

        /// <summary>null when the switch was on from the start and the saving parts are on, else what is not</summary>
        static string SwitchedOn()
        {
            var problems = new List<string>();
            if (!(Prop("SaveSwitch", "VaultOn") is bool on && on))
                problems.Add("the switch [Saves] ModItemsInVault was off at start: run with --config tests\\templates\\mod\\config");
            foreach (var t in new[] { "SaveForms", "SaveJson", "SaveCompanions", "SaveProfiles" })
                if (!(Field(t, "Status") is Feature f) || !f.IsAvailable) problems.Add(t + " is " + ((Field(t, "Status") as Feature)?.State.ToString() ?? "missing"));
            return problems.Count == 0 ? null : string.Join(", ", problems);
        }

        // ------------------------------------------------------------------------------------------------ the game's side
        static string Id(GameObject g)
        {
            try { return g != null ? g.GetComponent<SerializableObjectRoot>()?.ItemDef.RefId : null; } catch (Exception) { return null; }
        }

        static string Short(string id) => id == null ? "(no item)" : id.Substring(id.LastIndexOf('/') + 1);

        /// <summary>the object a storable or a hand holds that is saved as an item: the gun of a gun and its magazine</summary>
        static GameObject MainOf(Component c)
        {
            if (c == null) return null;
            var go = c.gameObject;
            if (go.GetComponent<SerializableObjectRoot>() != null) return go;
            var comp = go.GetComponent<CompoundRigidbody>();
            if (comp != null && comp.childBodies != null)
            {
                var bodies = comp.childBodies.Where(b => b != null).Select(b => b.gameObject).ToList();
                return bodies.FirstOrDefault(b => b.GetComponent<FirearmBase>() != null) ?? bodies.FirstOrDefault(b => b.GetComponent<SerializableObjectRoot>() != null) ?? go;
            }
            var root = go.GetComponent<Interactable>()?.Root;
            return root != null && root.gameObject != go ? MainOf(root) : go;
        }

        static string Rounds(Magazine m)
        {
            var rs = m.GetLoadedRounds() ?? new RoundData[0];
            if (rs.Length == 0) return "no rounds";
            return string.Join(", ", rs.GroupBy(r => r?.def != null ? Short(r.def.RefId.RefId) : "a null round").OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " x" + g.Count()));
        }

        /// <summary>an item as one line: its ID, a gun's magazine, a magazine's rounds</summary>
        static string What(GameObject g)
        {
            if (g == null) return "nothing";
            string id = Short(Id(g));
            var mag = g.GetComponent<Magazine>();
            if (mag != null) return id + " (" + Rounds(mag) + ")";
            var gun = g.GetComponent<FirearmBase>();
            if (gun != null)
            {
                MagazineWell w = null;
                try { w = gun.GetMagazineWell(0); } catch (Exception) { }
                var m = w != null ? w.CurrentMagazine : null;
                return id + " with " + (m != null ? What(m.gameObject) : "no magazine");
            }
            return id;
        }

        /// <summary>the pockets of what the player wears, by the slot and the pocket's name</summary>
        static List<KeyValuePair<string, Pocket>> WornPockets()
        {
            var list = new List<KeyValuePair<string, Pocket>>();
            var p = Singleton<Player>.I;
            if (p == null || p.wearableSlots == null) return list;
            foreach (var slot in p.wearableSlots.NonCosmeticSlots())
            {
                if (slot == null || !slot.Occupied) continue;
                GameObject worn = null;
                try { worn = slot.Storage.GetObjectToSerialize(); } catch (Exception) { }
                if (worn == null) continue;
                int i = 0;
                foreach (var q in worn.GetComponentsInChildren<Pocket>(true))
                    if (q != null && !q.virtualPocket) list.Add(new KeyValuePair<string, Pocket>($"worn {slot.slot} {Short(Id(worn))} {q.name}#{i++}", q));
            }
            return list;
        }

        static List<Pocket> OwnPockets()
        {
            try { return Singleton<Player>.I.pockets.AllPockets().Where(x => x != null && !x.virtualPocket).ToList(); }
            catch (Exception) { return new List<Pocket>(); }
        }

        /// <summary>what the player has, one sorted line per holder that holds something</summary>
        static List<string> Possessions()
        {
            var lines = new List<string>();
            var p = Singleton<Player>.I;
            if (p == null) return lines;
            foreach (var (name, hand) in new[] { ("left hand", p.LeftInteractionHand), ("right hand", p.RightInteractionHand) })
            {
                var i = hand != null ? hand.HoldingInteractable : null;
                if (i != null) lines.Add(name + ": " + What(MainOf(i)));
            }
            foreach (var q in OwnPockets())
                if (q.Occupied) lines.Add("pocket " + q.tag + ": " + What(MainOf(q.GetMainStored())));
            foreach (var kv in WornPockets())
                if (kv.Value.Occupied) lines.Add(kv.Key + ": " + What(MainOf(kv.Value.GetMainStored())));
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        static readonly List<string> heard = new List<string>(), elsewhere = new List<string>();
        static int exceptions;

        /// <summary>
        /// an exception counts only when its stack runs through the saving and loading (the game's or TubeKit's): another
        /// object throwing in its own Update or in the old scene's teardown at the same moment is listed apart
        /// </summary>
        internal static bool FromLoading(string stack) =>
            stack != null && (stack.Contains("Footlong.Serialization.") || stack.Contains("Footlong.Save.") || stack.Contains("Footlong.Player.Restore") ||
                              stack.Contains("Footlong.Player.Start") || stack.Contains("Footlong.HubPlayerStateSaver") || stack.Contains("Footlong.Pocket.RestoreState") ||
                              stack.Contains("Footlong.GridStorage.Restore") || stack.Contains("TubeKit"));

        static void OnLog(string text, string stack, LogType type)
        {
            if (type != LogType.Exception) return;
            string line = (text.Length > 200 ? text.Substring(0, 200) : text) + " @ " + (stack ?? "").Split('\n')[0].Trim();
            if (!FromLoading(stack)) { if (elsewhere.Count < 10) elsewhere.Add(line); return; }
            exceptions++;
            if (heard.Count < 6) heard.Add(line);
        }
        static void Listen() { heard.Clear(); elsewhere.Clear(); exceptions = 0; Application.logMessageReceived += OnLog; }
        static string Heard()
        {
            Application.logMessageReceived -= OnLog;
            if (elsewhere.Count > 0) R.Log("exceptions meanwhile from other code, not counted: " + string.Join(" || ", elsewhere));
            return exceptions == 0 ? "no exception logged" : exceptions + " exception(s) logged: " + string.Join(" || ", heard);
        }

        static List<string> ModIds(string text) =>
            text == null ? new List<string>() : Regex.Matches(text, "extref://[^\"\\\\\\s]+").Cast<Match>().Select(m => m.Value).Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).Distinct().ToList();

        static string Json(object o) => JsonConvert.SerializeObject(o);

        static string ProfileRel(string name) =>
            "SaveData/Profile" + SaveManager.CurrentProfileIndex + "/footlong.base/" + name + ".json.gz";

        static string ReadGame(string rel)
        {
            string p = Path.Combine(RecompPaths.PersistentDataPath, rel.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? CompressionUtils.ReadCompressedFile(p) : null;
        }

        static string ExpectedFile => Path.Combine(RecompPaths.PersistentDataPath, "TubeKitTests", "player_expected.json");

        /// <summary>the Hub's own write of the player (HubPlayerStateSaver), then the profile written at once</summary>
        static string WriteHubPlayer()
        {
            try
            {
                typeof(HubPlayerStateSaver).GetMethod("SaveHubPlayerState", Any).Invoke(null, null);
                SaveManager.CurrentProfile.Save(true);
                return null;
            }
            catch (Exception e)
            {
                var inner = e is TargetInvocationException && e.InnerException != null ? e.InnerException : e;
                return inner.GetType().Name + ": " + inner.Message;
            }
        }

        static Storable StorableOf(GameObject g)
        {
            if (g == null) return null;
            var vrb = g.GetComponent<VirtualRigidbody>();
            if (vrb != null && vrb.IsCompound && vrb.parent != null && vrb.parent.storable != null) return vrb.parent.storable;
            return g.GetComponent<Storable>();
        }

        static bool Store(Pocket q, GameObject g)
        {
            var s = StorableOf(g);
            if (q == null || s == null || q.Occupied || !q.CanStore(s)) return false;
            try { q.Store(s, false, false, true); } catch (Exception e) { R.Log("Store in " + q.name + ": " + e.Message); return false; }
            return q.Occupied;
        }

        static bool Grab(InteractionHand hand, GameObject g)
        {
            var i = g != null ? g.GetComponent<Interactable>() : null;
            if (hand == null || i == null) return false;
            try { hand.ForceGrab(i); } catch (Exception e) { R.Log("ForceGrab: " + e.Message); return false; }
            return hand.HoldingInteractable == i;
        }

        // ------------------------------------------------------------------------------------------------ the first run
        public static IEnumerator Run(SelfTestRun run)
        {
            R = run;
            prefix = "extref://" + Kit.Mod.ContentModule + "/";
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SaveSuite.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one: saving is allowed", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) yield break;
            string off = SwitchedOn();
            if (!run.Check("the switch was on from the start, and the saving parts are on", off == null, off ?? "on")) yield break;

            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            run.ClearEverything();
            yield return run.WaitGame(0.5f);

            List<string> expected = null;
            yield return run.Guard("setup", Setup(place, e => expected = e));
            if (expected == null) yield break;

            SavedPlayerState saved = null;
            yield return run.Guard("the game's part", GamePart(s => saved = s));
            yield return run.Guard("level change", LevelChange(expected));
            yield return run.Guard("profile", Profile());
            if (saved != null)
            {
                yield return run.Guard("missing mod", MissingMod(saved));
                yield return run.Guard("back", Back(saved, expected));
            }
            yield return run.Guard("inventory", Inventory());

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ExpectedFile));
                File.WriteAllText(ExpectedFile, JsonConvert.SerializeObject(new Dictionary<string, object> { ["player"] = Possessions(), ["inventory"] = invExpected }, Formatting.Indented));
            }
            catch (Exception e) { run.Log("writing what the restart expects: " + e.Message); }
            run.Log("templates-player: the player ends with " + string.Join(" | ", Possessions()));
        }

        // ------------------------------------------------------------------------------------------------ setup
        static IEnumerator Setup(Place place, Action<List<string>> done)
        {
            R.Stage("the setup", 300f);
            var arms = R.Arms;
            var player = Singleton<Player>.I;
            GameObject pistol = null, pMag = null, g17 = null, tMag = null, beltMod = null, beltGame = null, rifle = null;
            bool ok1 = false, ok2 = false;

            // the right hand: the mod pistol holding a game magazine of game rounds
            yield return Kit.Spawn(R, "TestPistol", place.Front(0.8f, 0.4f), place.Facing, g => pistol = g);
            yield return Kit.Spawn(R, Kit.G17Mag, place.Front(0.7f, 0.4f, -0.4f), place.Facing, g => pMag = g, false);
            if (pistol != null && pMag != null) { arms.Fill(pMag, Kit.Round9, 10); yield return arms.Insert(pistol, pMag, x => ok1 = x); }
            // the left hand: a game G17 holding the mod magazine of mod rounds
            yield return Kit.Spawn(R, Kit.G17, place.Front(0.8f, -0.4f), place.Facing, g => g17 = g);
            yield return Kit.Spawn(R, "TestMag33", place.Front(0.7f, -0.4f, -0.4f), place.Facing, g => tMag = g, false);
            if (g17 != null && tMag != null) { arms.Fill(tMag, Kit.Id("TestRound9Hot"), 20); yield return arms.Insert(g17, tMag, x => ok2 = x); }
            // the belt: the mod magazine, and a game magazine of mod rounds
            yield return Kit.Spawn(R, "TestMag33", place.Front(1.0f, 0f), place.Facing, g => beltMod = g, false);
            if (beltMod != null) arms.Fill(beltMod, Kit.Id("TestRound9Hot"), 15);
            yield return Kit.Spawn(R, Kit.G17Mag, place.Front(1.0f, 0.2f), place.Facing, g => beltGame = g, false);
            if (beltGame != null) arms.Fill(beltGame, Kit.Id("TestRound9Hot"), 10);
            // the player's own pocket: the mod rifle
            yield return Kit.Spawn(R, "TestRifle", place.Front(1.2f, 0f), place.Facing, g => rifle = g, false);
            yield return R.WaitGame(0.5f);
            R.Check("setup: the mod pistol with a game magazine and the G17 with the mod magazine are made", ok1 && ok2, $"pistol seated {ok1}, G17 seated {ok2}");

            bool right = Grab(player.RightInteractionHand, pistol), left = Grab(player.LeftInteractionHand, g17);
            yield return R.WaitGame(0.3f);
            R.Check("setup: the mod pistol in the right hand and the G17 in the left", right && left, $"right {right}, left {left}");

            var worn = WornPockets();
            R.Log("the worn pockets: " + string.Join(", ", worn.Select(k => k.Key + (k.Value.Occupied ? " (full)" : "")).ToArray()));
            bool b1 = false, b2 = false;
            foreach (var kv in worn) if (!b1 && Store(kv.Value, beltMod)) { b1 = true; R.Log("the mod magazine is in " + kv.Key); }
            foreach (var kv in worn) if (!b2 && Store(kv.Value, beltGame)) { b2 = true; R.Log("the game magazine of mod rounds is in " + kv.Key); }
            yield return R.WaitGame(0.3f);
            R.Check("setup: the mod magazine and a game magazine of mod rounds in pockets of the worn belt", b1 && b2,
                    $"{worn.Count} worn pocket(s), mod magazine stored {b1}, game magazine stored {b2}");

            bool own = false;
            foreach (var q in OwnPockets()) if (!own && Store(q, rifle)) { own = true; R.Log("the mod rifle is in the player's pocket " + q.tag); }
            if (!own) { R.Log("no pocket of the player's own takes the mod rifle: that holder is not tried"); Kit.Remove(rifle); }
            yield return R.WaitGame(0.5f);

            var have = Possessions();
            R.Log("templates-player: the setup is " + string.Join(" | ", have));
            bool all = have.Any(l => l.StartsWith("right hand: TestPistol with GPistol_9mm_17rd_Magazine")) &&
                       have.Any(l => l.StartsWith("left hand: G17Gen3 with TestMag33 (TestRound9Hot x20)")) &&
                       have.Count(l => l.StartsWith("worn ")) >= 2;
            R.Check("setup: the player has it all", all, string.Join(" | ", have));
            done(all ? have : null);
        }

        // ------------------------------------------------------------------------------------------------ the game's part
        static IEnumerator GamePart(Action<SavedPlayerState> done)
        {
            R.Stage("the game's part of the player's save", 60f);
            var player = Singleton<Player>.I;
            SavedPlayerState old = null, now = null;
            int twins0 = Count("SaveForms", "PlayerTwins");
            Call("SaveForms", "SetOff", true);
            try { old = player.SaveState(false); }
            finally { Call("SaveForms", "SetOff", false); }
            now = player.SaveState(false);
            string a = now != null ? Json(now) : null, b = old != null ? Json(old) : null;
            R.Check("the player's save names no mod ID", a != null && ModIds(a).Count == 0, a == null ? "no save" : string.Join(", ", ModIds(a)));
            R.Check("the player's save is byte for byte the game pass's save of the same player", a != null && a == b, $"{a?.Length} and {b?.Length} characters");
            var twin = TwinOf(now);
            string full = twin != null ? Json(twin) : null;
            var named = ModIds(full);
            R.Check("its full form is kept beside it and names the mod pistol, the mod magazine, and the mod rounds",
                    Count("SaveForms", "PlayerTwins") == twins0 + 1 && named.Contains(Kit.Id("TestPistol")) && named.Contains(Kit.Id("TestMag33")) && named.Contains(Kit.Id("TestRound9Hot")),
                    full == null ? "no full form" : string.Join(", ", named));
            try
            {
                File.WriteAllText(Path.Combine(R.OutputFolder, "player_game.json"), JToken.Parse(a ?? "null").ToString(Formatting.Indented));
                if (full != null) File.WriteAllText(Path.Combine(R.OutputFolder, "player_full.json"), JToken.Parse(full).ToString(Formatting.Indented));
            }
            catch (Exception e) { R.Log("writing the saves: " + e.Message); }
            done(twin != null ? now : null);
            yield break;
        }

        // ------------------------------------------------------------------------------------------------ level change
        static IEnumerator LevelChange(List<string> expected)
        {
            R.Stage("a level change that keeps the player", 400f);
            int back0 = Count("SaveProfiles", "PlayersPutBack");
            Listen();
            string error = null;
            try { FLSceneManager.SceneTransitionAsync(CommonSceneDefs.Hub, SceneTransitionPlayerState.Keep, true); }
            catch (Exception e) { error = e.ToString(); }
            yield return R.WaitGame(2f, 10f);
            yield return R.WaitForHub(300f);
            yield return R.WaitGame(1f);
            string log = Heard();
            var have = Possessions();
            R.Log($"templates-player: after the level change {string.Join(" | ", have)} (desktop hands made ready {DesktopHands.Prepared} time(s))");
            R.Check("the level change to the Hub, keeping the player: no exception", error == null && !log.Contains("exception(s)"), error ?? log);
            R.Check("the level change: everything is back where it was, the mod items too", have.SequenceEqual(expected) && Count("SaveProfiles", "PlayersPutBack") > back0,
                    $"put back {Count("SaveProfiles", "PlayersPutBack") - back0} time(s). Now: {string.Join(" | ", have)}. Expected: {string.Join(" | ", expected)}");
        }

        // ------------------------------------------------------------------------------------------------ profile
        static IEnumerator Profile()
        {
            R.Stage("the Hub's own write of the player", 60f);
            int w0 = Count("SaveProfiles", "Written");
            string error = WriteHubPlayer();
            string rel = ProfileRel("PlayerHubState");
            string game = ReadGame(rel);
            R.Check("the Hub writes the player's file, and it names no mod ID", error == null && game != null && ModIds(game).Count == 0,
                    error ?? (game == null ? "no file " + rel : string.Join(", ", ModIds(game))));
            var v = Applying(rel, out string why);
            string full = v?["full"]?.ToString(Formatting.None);
            R.Check("TubeKit's file beside it applies to it and names the mod", v != null && ModIds(full).Count > 0 && Count("SaveProfiles", "Written") > w0,
                    v == null ? why : string.Join(", ", ModIds(full)));
            if (game != null) try { File.WriteAllText(Path.Combine(R.OutputFolder, "PlayerHubState.json"), JToken.Parse(game).ToString(Formatting.Indented)); } catch (Exception) { }
            yield break;
        }

        // ------------------------------------------------------------------------------------------------ restores as the game makes them
        // The game restores the player only at a new scene's Player.Start, into empty hands. A restore in the middle of a
        // scene makes each hand let go of what it holds first, and in a desktop run the game's own drop throws there
        // (Throwable.GetFinalThrowVelocity, which the plain game without TubeKit throws too when a hand lets go): the
        // restore stops in the first hand. So the suite restores a state the game's way: as the state kept between
        // scenes, through a level change that keeps the last one (SceneTransitionPlayerState.KeepLast).

        /// <summary>a level change to the scene with this state as the one kept between scenes (null: the game saves the player as it leaves)</summary>
        static IEnumerator Through(string sceneId, SavedPlayerState state, Action<string> done)
        {
            var before = SceneSettings.Current;
            string error = null;
            try
            {
                var def = sceneId == null ? CommonSceneDefs.Hub : ExternalReference<SceneDef>.Create(sceneId).GetAsset();
                if (state != null) FLSceneManager.PlayerStateBetweenScenes = state;
                FLSceneManager.SceneTransitionAsync(def, state != null ? SceneTransitionPlayerState.KeepLast : SceneTransitionPlayerState.Keep, true);
            }
            catch (Exception e) { error = e.ToString(); }
            float until = Time.realtimeSinceStartup + 300f;
            yield return new WaitForSecondsRealtime(2f);
            while (error == null && (SceneSettings.Current == null || SceneSettings.Current == before) && Time.realtimeSinceStartup < until)
                yield return new WaitForSecondsRealtime(0.5f);
            yield return R.WaitSettled(120f);
            yield return R.WaitGame(1f);
            if (error == null && SceneSettings.Current == before) error = "the level did not change in 300 s";
            done(error);
        }

        // ------------------------------------------------------------------------------------------------ missing mod
        static IEnumerator MissingMod(SavedPlayerState saved)
        {
            R.Stage("the player's save without the mod", 600f);
            string rel = ProfileRel("PlayerHubState");
            var v = Applying(rel, out string why);
            var fullTok = v?["full"]?["PlayerState"];
            if (!R.Check("TubeKit's file holds the player's full form", fullTok != null && fullTok.Type == JTokenType.Object, why)) yield break;
            var state = JsonConvert.DeserializeObject<SavedPlayerState>(fullTok.ToString(Formatting.None));
            Dictionary<string, ReferencableAsset> removed = null;
            try { removed = SaveSuite.TakeOut(prefix); } catch (Exception e) { R.Log("taking the mod's IDs out: " + e); }
            R.Log($"templates-player: {(removed != null ? removed.Count : 0)} content IDs of the mod taken out of the content tables");
            int g0 = Count("SaveGuards", "Guarded"), r0 = Count("SaveGuards", "RoundsReplaced");
            var b0 = (Field("SaveBackups", "Made") as List<string>)?.Count ?? -1;
            // into the Indoor Range with TubeKit's file's full form as the state kept between scenes, the mod's IDs out
            Listen();
            string error = null;
            yield return Through(Kit.IndoorRange, state, e => error = e);
            string log = Heard();
            var have = Possessions();
            if (removed != null) SaveSuite.PutBack(removed);
            R.Log("templates-player: without the mod " + string.Join(" | ", have));
            var unknown = Field("SaveGuards", "LastUnknown") as List<string> ?? new List<string>();
            // by design: everything else loads, the missing mod's items are left out, and a mod round whose mod
            // is missing comes as its base round (the belt's game magazine holds ten base rounds, not none)
            const string BaseMag = "GPistol_9mm_17rd_Magazine (Round_9x19mm_FMJ_115gr x10)";
            R.Check("without the mod: the player loads with no exception, and the game's items are where they were",
                    error == null && !log.Contains("exception(s)") && have.Any(l => l == "left hand: G17Gen3 with no magazine") &&
                    have.Any(l => l == "right hand: " + BaseMag) && have.Any(l => l.StartsWith("worn ") && l.EndsWith(": " + BaseMag)),
                    (error ?? log) + ". " + string.Join(" | ", have));
            R.Check("without the mod: no mod item, no mod round, and no empty round anywhere, the items left out are named, and the mod rounds came as base rounds",
                    !have.Any(l => l.Contains("Test") || l.Contains("a null round")) && Count("SaveGuards", "Guarded") > g0 && unknown.Any(x => x.StartsWith(prefix, StringComparison.Ordinal)) &&
                    Count("SaveGuards", "RoundsReplaced") >= r0 + 10,
                    $"guarded {Count("SaveGuards", "Guarded") - g0}, left out {string.Join(", ", unknown.Take(6))}, base rounds {Count("SaveGuards", "RoundsReplaced") - r0}");

            // back to the Hub keeping the player, then the next write: a backup first, with TubeKit's files, then a file
            // with no mod item, which TubeKit's file says
            Listen();
            yield return Through(null, null, e => error = e);
            log = Heard();
            R.Check("without the mod: back in the Hub, keeping the player, with no exception", error == null && !log.Contains("exception(s)"), error ?? log);
            int c0 = Count("SaveProfiles", "Completed");
            string error2 = WriteHubPlayer();
            var made = Field("SaveBackups", "Made") as List<string> ?? new List<string>();
            string companion = Path.Combine("TubeKit", "Saves", "SaveData", "Profile" + SaveManager.CurrentProfileIndex, "footlong.base", "PlayerHubState.tubekit.json.gz");
            string copy = b0 >= 0 ? made.Skip(b0).FirstOrDefault(m => File.Exists(Path.Combine(m, companion))) : null;
            R.Check("the next write is preceded by a backup that holds the game's files and TubeKit's", error2 == null && copy != null,
                    error2 ?? (made.Count <= b0 ? "no backup made" : copy ?? "no backup holds " + companion));
            var after = Applying(rel, out string why2);
            R.Check("that write has no mod item, and TubeKit's file says the game's file is complete",
                    after != null && after["full"] != null && after["full"].Type == JTokenType.Null && Count("SaveProfiles", "Completed") > c0, after == null ? why2 : after["full"]?.Type.ToString());
        }

        // ------------------------------------------------------------------------------------------------ back
        static IEnumerator Back(SavedPlayerState saved, List<string> expected)
        {
            R.Stage("the setup put back and written again", 600f);
            // the save made in the range at the start, with its full form beside it, kept between scenes into the range
            Listen();
            string error = null;
            yield return Through(Kit.IndoorRange, saved, e => error = e);
            string log = Heard();
            var have = Possessions();
            R.Check("the save made earlier puts the setup back, mod items too", error == null && !log.Contains("exception(s)") && have.SequenceEqual(expected),
                    (error ?? log) + ". Now: " + string.Join(" | ", have));
            Listen();
            yield return Through(null, null, e => error = e);
            log = Heard();
            have = Possessions();
            R.Check("back in the Hub keeping the player: the setup is still all there", error == null && !log.Contains("exception(s)") && have.SequenceEqual(expected),
                    (error ?? log) + ". Now: " + string.Join(" | ", have));
            string error2 = WriteHubPlayer();
            var v = Applying(ProfileRel("PlayerHubState"), out string why);
            R.Check("written again: TubeKit's file applies and names the mod", error2 == null && v != null && ModIds(v["full"]?.ToString(Formatting.None)).Count > 0, error2 ?? why);
        }

        // ------------------------------------------------------------------------------------------------ the InVentO
        static List<string> invExpected = new List<string>();

        static GridStorage InventoGrid(out InVentO inv)
        {
            inv = UnityEngine.Object.FindObjectsByType<InVentO>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(x => x != null && x.gameObject.scene.isLoaded);
            return inv != null ? typeof(InVentO).GetField("grid", Any)?.GetValue(inv) as GridStorage : null;
        }

        /// <summary>what a grid holds, one sorted line per item</summary>
        static List<string> GridItems(GridStorage grid)
        {
            var lines = new List<string>();
            if (grid == null) return lines;
            foreach (var s in UnityEngine.Object.FindObjectsByType<Storable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (s != null && ReferenceEquals(s.inStorage, grid)) lines.Add(What(MainOf(s)));
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        static IEnumerator Inventory()
        {
            R.Stage("the InVentO's inventory", 180f);
            var grid = InventoGrid(out var inv);
            if (grid == null || !grid.isActiveAndEnabled)
            {
                R.Log("the Hub's InVentO is not there in this profile" + (grid != null ? " (its grid is off)" : "") + ": the inventory is not tried");
                yield break;
            }
            var place = Place.Now();
            GameObject m1 = null, m2 = null;
            yield return Kit.Spawn(R, "TestMag33", place.Front(0.8f, 0f), place.Facing, g => m1 = g, false);
            if (m1 != null) R.Arms.Fill(m1, Kit.Id("TestRound9Hot"), 12);
            yield return Kit.Spawn(R, Kit.G17Mag, place.Front(0.8f, 0.2f), place.Facing, g => m2 = g, false);
            if (m2 != null) R.Arms.Fill(m2, Kit.Id("TestRound9Hot"), 7);
            yield return R.WaitGame(0.3f);
            foreach (var g in new[] { m1, m2 })
            {
                var s = StorableOf(g);
                try { if (s != null && grid.CanStore(s, true)) grid.Store(s, false, true, true); } catch (Exception e) { R.Log("the InVentO's grid: " + e.Message); }
            }
            yield return R.WaitGame(0.5f);
            var items = GridItems(grid);
            if (!R.Check("the inventory: the mod magazine and a game magazine of mod rounds in the InVentO's grid", items.Count(x => x.StartsWith("TestMag33") || x.StartsWith("GPistol")) >= 2, string.Join(" | ", items))) yield break;
            int cells0 = Count("SaveForms", "CellTwins");
            string error = null;
            try
            {
                typeof(InVentO).GetMethod("SaveCurrentPage", Any).Invoke(inv, null);
                SaveManager.CurrentProfile.GetOrCreateComponent<InventoryManager.InventorySaveData>("footlong.base", "Inventory").SaveImmediate();
            }
            catch (Exception e) { error = (e.InnerException ?? e).GetType().Name + ": " + (e.InnerException ?? e).Message; }
            string rel = ProfileRel("Inventory");
            string game = ReadGame(rel);
            R.Check("the inventory: the game saves the page, and its file names no mod ID", error == null && game != null && ModIds(game).Count == 0 && Count("SaveForms", "CellTwins") >= cells0 + 2,
                    error ?? $"cells with a full form {Count("SaveForms", "CellTwins") - cells0}, mod IDs {string.Join(", ", ModIds(game))}");
            var v = Applying(rel, out string why);
            R.Check("the inventory: TubeKit's file applies and names the mod", v != null && ModIds(v["full"]?.ToString(Formatting.None)).Count > 0, why ?? "applies");
            invExpected = items;
        }

        // ------------------------------------------------------------------------------------------------ the restart
        public static IEnumerator Restart(SelfTestRun run)
        {
            R = run;
            prefix = "extref://" + Kit.Mod.ContentModule + "/";
            run.Stage("where saves go", 600f);
            yield return run.WaitForHub();
            string why = SaveSuite.SafeFolder(run);
            run.Check("the game's data folder is the runner's private one", why == null, why ?? RecompPaths.PersistentDataPath);
            if (why != null) yield break;
            string off = SwitchedOn();
            if (!run.Check("the switch was on from the start, and the saving parts are on", off == null, off ?? "on")) yield break;
            JObject expect = null;
            try { expect = JObject.Parse(File.ReadAllText(ExpectedFile)); } catch (Exception e) { run.Log("what the first run expects: " + e.Message); }
            if (!run.Check("the save folder is the first run's (templates-player), with what it expects", expect != null, ExpectedFile)) yield break;
            yield return run.WaitGame(2f);

            run.Stage("the Hub's own start", 120f);
            var want = expect["player"]?.Select(t => (string)t).ToList() ?? new List<string>();
            var have = Possessions();
            run.Log("templates-player-restart: the player has " + string.Join(" | ", have));
            run.Check("the restart: TubeKit's file for the player applied, and the player's mod items were put back at the start",
                      (string)Field("SaveProfiles", "LastRead") != null && Count("SaveProfiles", "PlayersPutBack") >= 1,
                      $"last read {Field("SaveProfiles", "LastRead")}, put back {Count("SaveProfiles", "PlayersPutBack")}, pairs {Count("SaveProfiles", "Paired")}");
            run.Check("the restart: everything is where it was, in the hands, on the belt, and in the pocket", have.SequenceEqual(want),
                      $"now: {string.Join(" | ", have)}. Expected: {string.Join(" | ", want)}");

            var inv = expect["inventory"]?.Select(t => (string)t).ToList() ?? new List<string>();
            if (inv.Count == 0) { run.Log("the first run did not try the inventory"); yield break; }
            run.Stage("the InVentO's page", 120f);
            var grid = InventoGrid(out var io);
            if (!run.Check("the restart: the Hub's InVentO is there", grid != null)) yield break;
            var items = GridItems(grid);
            if (!inv.All(items.Contains))
            {
                // the page is shown when the InVentO goes to it: once more, as its page buttons do
                try { io.SetTargetPage(0, true); } catch (Exception e) { run.Log("the InVentO's first page: " + e.Message); }
                yield return run.WaitGame(3f);
                items = GridItems(grid);
            }
            run.Check("the restart: the InVentO's page holds the mod magazine and the game magazine of mod rounds again",
                      inv.All(items.Contains) && Count("SaveProfiles", "CellsPutBack") >= 2,
                      $"now: {string.Join(" | ", items)}. Expected: {string.Join(" | ", inv)}. Cells put back {Count("SaveProfiles", "CellsPutBack")}");
        }
    }
}
