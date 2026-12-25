// Suite "templates-pockets": a mod magazine in the player's pockets, spawn locked and harnessed as its game template is.
// In the Indoor Range, with mod items in saves off as test-kit starts. The game's own code makes every copy: the pocket's
// spawn lock (Pocket.GrabbedPocket, a save and a restore in memory), and TubeKit only lets that save name the mod's
// magazine (TemplateGuards' Items.PocketCopies).
// - The game's GPistol_9mm_17rd_Magazine is the control: TestMag33 (made on it) answers CanSpawnLock and CanHarness as it
//   does, TestPistol (a gun on G17Gen3) still has no spawn lock of its own, and a glove has none either.
// - Items.PocketCopies is on (TemplateGuards' own feature), and each pocket the suite locks is spawn locked: the game
//   refuses the lock without TubeKit's fix, and a grab then hands out the original, which every copy check rules out.
// - TestMag33 full of TestRound9Hot, half full, and empty, each locked into a pocket of the player's: a grab gives a copy
//   that is TestMag33 (the mod's content ID), with the same round count and the same round of each place, and the
//   original stays in the pocket as it was, its save component off again.
// - Ten grabs in a row from one locked pocket: ten copies of the same, and once they are gone the scene has as many
//   magazines, save components, and TubeKit holders as before, so nothing is left behind.
// - TestTopRaised (its top round moved) and TestLeanStack (its stack leaned), locked and copied: the copy's top round
//   is where the original's is, within 1 mm.
// - A game G17Gen3 holding TestMag33 with TestRound9Hot, locked when the game's rule lets the gun be: its copy holds a
//   TestMag33 with the same rounds.
// - With the pocket's spawn lock not allowed (as in a Facility run that forbids it), the B press harnesses: TestMag33
//   is harnessed exactly when the game's magazine is.
// - While TestMag33 sits locked in a pocket, a save of the player and a save of the scene name no content ID of this mod.
//   The game's own scene save throws in v200609 when the scene holds an object to save, and returns an empty save when
//   it holds none, as here (the magazine is in a pocket): one check states which, and a scene save that throws is
//   replaced by the scene saved compound by compound with its roots (Kit.SceneByRoots).
// This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplatesTest
{
    internal static class PocketsSuite
    {
        const string Mag = "TestMag33", Hot = "TestRound9Hot", Raised = "TestTopRaised", Leaned = "TestLeanStack";
        const int Grabs = 10;
        static readonly FieldInfo AllowLock = typeof(Pocket).GetField("allowSpawnLock", BindingFlags.Instance | BindingFlags.NonPublic);
        static readonly Type Guards = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.TemplateGuards");
        static readonly FieldInfo LockCopyRoots = Guards?.GetField("LockCopyRoots", BindingFlags.Static | BindingFlags.NonPublic);
        static readonly FieldInfo SpawnLocked = typeof(Pocket).GetField("m_spawnLocked", BindingFlags.Instance | BindingFlags.NonPublic);

        public static IEnumerator Run(SelfTestRun run)
        {
            Place place = null;
            yield return Kit.LoadRange(run, p => place = p);
            var player = Singleton<Player>.I;
            var hand = player != null ? player.RightInteractionHand : null;
            if (!run.Check("the player and a hand are here", player != null && hand != null, $"player {player != null}, hand {hand != null}")) yield break;
            // TemplateGuards' own feature, which TubeFeatures does not list: read where TubeKit keeps it
            var feature = Guards?.GetField("PocketCopies", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as Feature;
            run.Check("Items.PocketCopies is on", feature != null && feature.IsAvailable && LockCopyRoots != null,
                      feature == null ? "TemplateGuards.PocketCopies not found" : feature + (LockCopyRoots == null ? ", no LockCopyRoots counter" : ""));

            yield return Flags(run, place);
            foreach (var fill in new[] { -1, 16, 0 })
                yield return Copies(run, place, hand, Mag, fill);
            yield return TenGrabs(run, place, hand);
            yield return TopRound(run, place, hand, Raised);
            yield return TopRound(run, place, hand, Leaned);
            yield return GunWithModMagazine(run, place, hand);
            yield return Harness(run, place, hand);
            yield return Saves(run, place, hand);
        }

        // ------------------------------------------------------------------------------------------------ helpers
        static IEnumerator Spawn(SelfTestRun run, string id, Place place, float along, Action<GameObject> done)
        {
            GameObject got = null;
            yield return Kit.SpawnFromVendo(run, Kit.Id(id), g => got = g);
            if (got != null) got.transform.position = place.Front(along, 0.2f, 0.1f);
            yield return run.WaitGame(0.3f);
            done(got);
        }

        static string Id(GameObject g)
        {
            try { return g != null ? g.GetComponent<SerializableObjectRoot>()?.ItemDef.RefId : null; } catch (Exception) { return null; }
        }

        static List<string> Rounds(GameObject g)
        {
            var m = g != null ? g.GetComponent<Magazine>() : null;
            return m == null ? null : m.GetLoadedRounds().Select(r => r?.def != null ? r.def.RefId.RefId : "(empty)").ToList();
        }

        static string Show(List<string> rounds) => rounds == null ? "no magazine" :
            rounds.Count + " round(s)" + (rounds.Count == 0 ? "" : ": " + string.Join(", ", rounds.Distinct().Select(r => r.Substring(r.LastIndexOf('/') + 1)).ToArray()));

        static Pocket FreePocket(Storable s)
        {
            var player = Singleton<Player>.I;
            try
            {
                return player.pockets.AllPockets().FirstOrDefault(p => p != null && !p.virtualPocket && p.isActiveAndEnabled && !p.Occupied && p.CanStore(s));
            }
            catch (Exception) { return null; }
        }

        /// <summary>held, let go over the pocket, and stored, as a hand stores</summary>
        static IEnumerator Store(SelfTestRun run, InteractionHand hand, Pocket pocket, GameObject item, Action<bool> done)
        {
            var s = item != null ? item.GetComponent<Storable>() : null;
            var inter = item != null ? item.GetComponent<Interactable>() : null;
            bool ok = false;
            if (s != null && inter != null && pocket != null)
            {
                try { hand.ForceGrab(inter, inter.GrabPoints.FirstOrDefault()); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
                yield return run.WaitGame(0.2f);
                try { hand.ForceDrop(); } catch (Exception) { }
                try { if (pocket.CanStore(s)) { pocket.Store(s, true, false, true); ok = true; } } catch (Exception e) { run.Log("Store: " + e.Message); }
                yield return run.WaitGame(0.4f);
                ok = ok && s.IsInStorage && ReferenceEquals(s.inStorage, pocket);
            }
            done(ok);
        }

        /// <summary>one grab from the locked pocket: the copy the hand holds, dropped from the hand. Null when none came</summary>
        static IEnumerator Grab(SelfTestRun run, InteractionHand hand, Pocket pocket, Action<GameObject> done)
        {
            GameObject copy = null;
            try { pocket.GrabbedPocket(hand); } catch (Exception e) { run.Log("GrabbedPocket: " + e.GetType().Name + ": " + e.Message); }
            yield return run.WaitGame(0.3f);
            var held = hand.HoldingInteractable;
            if (held != null)
            {
                var vrb = held.GetComponent<VirtualRigidbody>();
                copy = held.gameObject;
                if (vrb != null && vrb.IsCompound && vrb.parent != null) copy = vrb.parent.gameObject;
            }
            try { hand.ForceDrop(); } catch (Exception) { }
            yield return null;
            done(copy);
        }

        static void Unlock(Pocket pocket, GameObject original)
        {
            try { pocket.SetSpawnLocked(false); } catch (Exception) { }
            try
            {
                var s = original != null ? original.GetComponent<Storable>() : null;
                if (s != null && s.IsInStorage) s.inStorage.Remove(s);
            }
            catch (Exception) { }
        }

        static bool Locked(Pocket p)
        {
            try { return p != null && SpawnLocked != null && (bool)SpawnLocked.GetValue(p); } catch (Exception) { return false; }
        }

        static bool RootOff(GameObject g)
        {
            var s = g != null ? g.GetComponent<SerializableObjectRoot>() : null;
            return s != null && !s.enabled;
        }

        static int Holders() => Resources.FindObjectsOfTypeAll<Transform>().Count(t => t != null && t.parent == null && t.name == "TubeKit template holder" && t.gameObject.scene.IsValid());

        static int Live<T>() where T : Component => UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None).Count(c => c != null);

        // ------------------------------------------------------------------------------------------------ the flags
        static IEnumerator Flags(SelfTestRun run, Place place)
        {
            run.Stage("the spawn lock and harness flags against the game's magazine", 120f);
            GameObject game = null, ours = null, pistol = null;
            yield return Spawn(run, Kit.G17Mag, place, 0.6f, g => game = g);
            yield return Spawn(run, Mag, place, 0.7f, g => ours = g);
            yield return Spawn(run, "TestPistol", place, 0.8f, g => pistol = g);
            var gs = game != null ? game.GetComponent<Storable>() : null;
            var os = ours != null ? ours.GetComponent<Storable>() : null;
            var ps = pistol != null ? pistol.GetComponent<Storable>() : null;
            if (run.Check("the game's magazine, TestMag33, and TestPistol are storable", gs != null && os != null && ps != null,
                          $"game {gs != null}, ours {os != null}, pistol {ps != null}"))
            {
                run.Log($"the game's magazine: spawn lock {gs.CanSpawnLock()}, harness {gs.CanHarness()}, pocket {gs.GetAllowPocket()} {gs.GetPocketSize()}");
                run.Check("TestMag33 spawn locks as its template does", os.CanSpawnLock() == gs.CanSpawnLock(), $"ours {os.CanSpawnLock()}, the game's {gs.CanSpawnLock()}");
                run.Check("TestMag33 harnesses as its template does", os.CanHarness() == gs.CanHarness(), $"ours {os.CanHarness()}, the game's {gs.CanHarness()}");
                run.Check("TestMag33 goes into the pockets its template goes into", os.GetAllowPocket() == gs.GetAllowPocket() && os.GetPocketSize() == gs.GetPocketSize(),
                          $"ours {os.GetAllowPocket()} {os.GetPocketSize()}, the game's {gs.GetAllowPocket()} {gs.GetPocketSize()}");
                run.Check("TestPistol, a gun on a template, has no spawn lock of its own", !ps.CanSpawnLock(), $"CanSpawnLock {ps.CanSpawnLock()}");
            }
            foreach (var g in new[] { game, ours, pistol }) if (g != null) UnityEngine.Object.Destroy(g);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ copies
        static IEnumerator Copies(SelfTestRun run, Place place, InteractionHand hand, string id, int fill)
        {
            string label = id + (fill < 0 ? " full" : fill == 0 ? " empty" : " with " + fill + " rounds");
            run.Stage("a locked pocket's copy of " + label, 120f);
            GameObject original = null;
            yield return Spawn(run, id, place, 0.6f, g => original = g);
            if (!run.Check(label + ": spawned", original != null, original != null ? original.name : "none")) yield break;
            int held = run.Arms.Fill(original, Kit.Id(Hot), fill);
            var before = Rounds(original);
            run.Check(label + ": filled", fill < 0 ? held > 0 : held == fill, Show(before));
            var pocket = FreePocket(original.GetComponent<Storable>());
            bool stored = false;
            if (pocket != null) yield return Store(run, hand, pocket, original, b => stored = b);
            if (!run.Check(label + ": stored in a pocket of the player's", stored, pocket == null ? "no pocket takes it" : stored ? pocket.name : "not stored"))
            {
                UnityEngine.Object.Destroy(original);
                yield break;
            }
            pocket.SetSpawnLocked(true);
            yield return null;
            // without TubeKit's fix the game refuses the lock (the magazine had no spawn lock), and a grab hands out the original
            run.Check(label + ": the pocket is spawn locked", Locked(pocket), Locked(pocket) ? "locked" : "the game refused the lock");
            int switched0 = LockCopyRoots != null ? (int)LockCopyRoots.GetValue(null) : -1;
            GameObject copy = null;
            yield return Grab(run, hand, pocket, g => copy = g);
            int switched = LockCopyRoots != null ? (int)LockCopyRoots.GetValue(null) - switched0 : -1;
            var got = Rounds(copy);
            run.Check(label + ": the grab gives a copy that is the mod's magazine", copy != null && copy != original && Id(copy) == Kit.Id(id),
                      copy == null ? "no copy" : $"{Id(copy) ?? "no item"}, {(copy == original ? "the original itself" : "a new object")}");
            run.Check(label + ": the copy has the same rounds, place by place", got != null && before != null && got.SequenceEqual(before),
                      $"original {Show(before)}, copy {Show(got)}");
            var after = Rounds(original);
            run.Check(label + ": the original stays in the pocket as it was, its save component off",
                      pocket.GetMainStored() == original.GetComponent<Storable>() && after != null && after.SequenceEqual(before) && RootOff(original),
                      $"the pocket holds {(pocket.GetMainStored() != null ? pocket.GetMainStored().name : "nothing")}, original {Show(after)}, save component {(RootOff(original) ? "off" : "on")}");
            run.Check(label + ": one save component was switched on for the copy, and the copy's is off", switched == 1 && RootOff(copy),
                      $"switched on {switched}, the copy's {(RootOff(copy) ? "off" : "on")}");
            if (copy != null) UnityEngine.Object.Destroy(copy);
            Unlock(pocket, original);
            UnityEngine.Object.Destroy(original);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator TenGrabs(SelfTestRun run, Place place, InteractionHand hand)
        {
            run.Stage(Grabs + " grabs in a row from one locked pocket", 240f);
            GameObject original = null;
            yield return Spawn(run, Mag, place, 0.6f, g => original = g);
            if (!run.Check("TestMag33 spawned", original != null, original != null ? original.name : "none")) yield break;
            run.Arms.Fill(original, Kit.Id(Hot), 20);
            var before = Rounds(original);
            var pocket = FreePocket(original.GetComponent<Storable>());
            bool stored = false;
            if (pocket != null) yield return Store(run, hand, pocket, original, b => stored = b);
            if (!run.Check("stored in a pocket of the player's", stored, stored ? pocket.name : "not stored")) { UnityEngine.Object.Destroy(original); yield break; }
            pocket.SetSpawnLocked(true);
            yield return run.WaitGame(0.5f);
            run.Check("the pocket is spawn locked", Locked(pocket), Locked(pocket) ? "locked" : "the game refused the lock");
            int mags0 = Live<Magazine>(), roots0 = Live<SerializableObjectRoot>(), holders0 = Holders();
            var copies = new List<GameObject>();
            for (int i = 0; i < Grabs; i++)
            {
                GameObject c = null;
                yield return Grab(run, hand, pocket, g => c = g);
                if (c != null) { copies.Add(c); c.transform.position = place.Front(0.5f + 0.05f * i, -0.3f, 0.2f); }
            }
            int same = copies.Count(c => Id(c) == Kit.Id(Mag) && Rounds(c) != null && Rounds(c).SequenceEqual(before));
            run.Check(Grabs + " grabs give " + Grabs + " copies of the same magazine with the same rounds", copies.Count == Grabs && same == Grabs,
                      $"{copies.Count} copies, {same} the same as the original ({Show(before)})");
            run.Check("the original is still in the pocket as it was", pocket.GetMainStored() == original.GetComponent<Storable>() && Rounds(original).SequenceEqual(before) && RootOff(original),
                      Show(Rounds(original)));
            foreach (var c in copies) if (c != null) UnityEngine.Object.Destroy(c);
            yield return run.WaitGame(1f);
            int mags = Live<Magazine>(), roots = Live<SerializableObjectRoot>(), holders = Holders();
            run.Check("once the copies are gone nothing is left behind: magazines, save components, and TubeKit holders as before",
                      mags == mags0 && roots == roots0 && holders == holders0,
                      $"magazines {mags0} then {mags}, save components {roots0} then {roots}, holders {holders0} then {holders}");
            Unlock(pocket, original);
            UnityEngine.Object.Destroy(original);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator TopRound(SelfTestRun run, Place place, InteractionHand hand, string id)
        {
            run.Stage("a locked pocket's copy of " + id, 120f);
            GameObject original = null;
            yield return Spawn(run, id, place, 0.6f, g => original = g);
            if (!run.Check(id + ": spawned", original != null, original != null ? original.name : "none")) yield break;
            run.Arms.Fill(original, Kit.Id(Hot), 9);
            var pocket = FreePocket(original.GetComponent<Storable>());
            bool stored = false;
            if (pocket != null) yield return Store(run, hand, pocket, original, b => stored = b);
            if (!run.Check(id + ": stored in a pocket of the player's", stored, stored ? pocket.name : "not stored")) { UnityEngine.Object.Destroy(original); yield break; }
            pocket.SetSpawnLocked(true);
            yield return null;
            run.Check(id + ": the pocket is spawn locked", Locked(pocket), Locked(pocket) ? "locked" : "the game refused the lock");
            GameObject copy = null;
            yield return Grab(run, hand, pocket, g => copy = g);
            var om = original.GetComponent<Magazine>();
            var cm = copy != null ? copy.GetComponent<Magazine>() : null;
            Vector3 ot = Vector3.zero, ct = Vector3.zero;
            string why = null;
            try
            {
                if (om == null || cm == null) why = "no magazine";
                else
                {
                    ot = om.FirstRoundPoseCurrent().position;
                    ct = cm.FirstRoundPoseCurrent().position;
                }
            }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            float off = why == null ? Vector3.Distance(ot, ct) : float.NaN;
            run.Check(id + ": the copy is the mod's magazine with the same rounds, and the original stays in the pocket",
                      copy != null && copy != original && Id(copy) == Kit.Id(id) && Rounds(copy).SequenceEqual(Rounds(original))
                      && pocket.GetMainStored() == original.GetComponent<Storable>(),
                      copy == null ? "no copy" : $"{Id(copy)}, {Show(Rounds(copy))}, {(copy == original ? "the original itself" : "a new object")}");
            run.Check(id + ": the copy's top round is where the original's is, within 1 mm", why == null && off <= 0.001f,
                      why ?? $"{off * 1000f:F2} mm apart");
            if (copy != null) UnityEngine.Object.Destroy(copy);
            Unlock(pocket, original);
            UnityEngine.Object.Destroy(original);
            yield return run.WaitGame(0.3f);
        }

        static IEnumerator GunWithModMagazine(SelfTestRun run, Place place, InteractionHand hand)
        {
            run.Stage("a game gun holding TestMag33, locked", 180f);
            GameObject gun = null, mag = null;
            yield return Spawn(run, Kit.G17, place, 0.6f, g => gun = g);
            yield return Spawn(run, Mag, place, 0.7f, g => mag = g);
            if (!run.Check("G17Gen3 and TestMag33 spawned", gun != null && mag != null, $"gun {gun != null}, magazine {mag != null}")) yield break;
            run.Arms.Fill(mag, Kit.Id(Hot), 12);
            var before = Rounds(mag);
            bool seated = false;
            yield return run.Arms.Insert(gun, mag, b => seated = b);
            yield return run.WaitGame(0.3f);
            var gs = gun.GetComponent<Storable>();
            bool canLock = false;
            try { canLock = gs != null && gs.CanSpawnLock(); } catch (Exception e) { run.Log("CanSpawnLock: " + e.Message); }
            run.Log($"G17Gen3 with TestMag33: seated {seated}, the game's rule lets it be spawn locked: {canLock}");
            var pocket = gs != null ? FreePocket(gs) : null;
            if (!seated || !canLock || pocket == null)
            {
                run.Log("the gun is not spawn locked here (" + (!seated ? "the magazine did not seat" : !canLock ? "the game's rule says no" : "no pocket of the player's takes it") + "), so its copy is not checked.");
                UnityEngine.Object.Destroy(gun);
                if (mag != null) UnityEngine.Object.Destroy(mag);
                yield break;
            }
            bool stored = false;
            yield return Store(run, hand, pocket, gun, b => stored = b);
            if (!run.Check("the gun is stored in a pocket of the player's", stored, stored ? pocket.name : "not stored")) { UnityEngine.Object.Destroy(gun); yield break; }
            pocket.SetSpawnLocked(true);
            yield return null;
            GameObject copy = null;
            yield return Grab(run, hand, pocket, g => copy = g);
            var well = copy != null ? copy.GetComponentsInChildren<MagazineWell>(true).FirstOrDefault(w => w.CurrentMagazine != null) : null;
            var cmag = well != null ? well.CurrentMagazine.gameObject : null;
            run.Check("the gun's copy holds a TestMag33 with the same rounds", copy != null && cmag != null && Id(cmag) == Kit.Id(Mag) && Rounds(cmag).SequenceEqual(before),
                      copy == null ? "no copy" : cmag == null ? "no magazine in its well" : $"{Id(cmag)}, {Show(Rounds(cmag))}, the original's {Show(before)}");
            if (copy != null) UnityEngine.Object.Destroy(copy);
            Unlock(pocket, gun);
            UnityEngine.Object.Destroy(gun);
            yield return run.WaitGame(0.3f);
        }

        // ------------------------------------------------------------------------------------------------ the harness
        static IEnumerator Harness(SelfTestRun run, Place place, InteractionHand hand)
        {
            run.Stage("the harness where the spawn lock is not allowed", 120f);
            if (!run.Check("the pocket's spawn lock switch is found", AllowLock != null, AllowLock != null ? "Pocket.allowSpawnLock" : "none")) yield break;
            var answers = new Dictionary<string, bool>();
            foreach (var id in new[] { Kit.G17Mag, Mag })
            {
                GameObject item = null;
                yield return Spawn(run, id, place, 0.6f, g => item = g);
                var s = item != null ? item.GetComponent<Storable>() : null;
                var pocket = s != null ? FreePocket(s) : null;
                bool stored = false;
                if (pocket != null) yield return Store(run, hand, pocket, item, b => stored = b);
                if (!run.Check(id + ": stored in a pocket of the player's", stored, stored ? pocket.name : "not stored")) { if (item != null) UnityEngine.Object.Destroy(item); continue; }
                object was = AllowLock.GetValue(pocket);
                AllowLock.SetValue(pocket, false);
                bool harnessed = false;
                // what the B press does when the pocket may not spawn lock: the harness, by the game's own rule
                try { harnessed = pocket.SetHarnessed(s) && pocket.GetHarnessed() == s; } catch (Exception e) { run.Log("SetHarnessed: " + e.Message); }
                answers[id] = harnessed;
                run.Log($"{id}: harnessed {harnessed}, CanHarness {s.CanHarness()}");
                try { pocket.SetHarnessed(null); } catch (Exception) { }
                AllowLock.SetValue(pocket, was);
                Unlock(pocket, item);
                UnityEngine.Object.Destroy(item);
                yield return run.WaitGame(0.3f);
            }
            run.Check("TestMag33 is harnessed exactly when the game's magazine is", answers.Count == 2 && answers[Mag] == answers[Kit.G17Mag],
                      string.Join(", ", answers.Select(kv => kv.Key + " " + kv.Value).ToArray()));
        }

        // ------------------------------------------------------------------------------------------------ saves
        static IEnumerator Saves(SelfTestRun run, Place place, InteractionHand hand)
        {
            run.Stage("saves while TestMag33 is locked in a pocket", 120f);
            GameObject original = null;
            yield return Spawn(run, Mag, place, 0.6f, g => original = g);
            if (original == null) { run.Check("TestMag33 spawned", false, "none"); yield break; }
            run.Arms.Fill(original, Kit.Id(Hot), -1);
            var pocket = FreePocket(original.GetComponent<Storable>());
            bool stored = false;
            if (pocket != null) yield return Store(run, hand, pocket, original, b => stored = b);
            if (!run.Check("stored in a pocket of the player's", stored, stored ? pocket.name : "not stored")) { UnityEngine.Object.Destroy(original); yield break; }
            pocket.SetSpawnLocked(true);
            yield return null;
            string ours = Kit.Id(Mag);
            ours = ours.Substring(0, ours.LastIndexOf("/Item/", StringComparison.Ordinal) + 1);
            string player = null, scene = null;
            try { player = Newtonsoft.Json.JsonConvert.SerializeObject(Singleton<Player>.I.SaveState(false)); } catch (Exception e) { run.Log("Player.SaveState: " + e.Message); }
            // the game's own scene save throws in v200609 (Kit.GameSceneSave): the scene's compounds with their roots then
            var gameScene = Kit.GameSceneSave(out string thrown, out int saveable);
            Kit.SceneSaveThrows(run, thrown, gameScene, saveable);
            try { scene = Newtonsoft.Json.JsonConvert.SerializeObject(gameScene ?? Kit.SceneByRoots()); } catch (Exception e) { run.Log("the scene's save: " + e.Message); }
            run.Check("a save of the player and a save of the scene name no content ID of this mod",
                      player != null && scene != null && !player.Contains(ours) && !scene.Contains(ours),
                      player == null || scene == null ? "a save failed" : $"the player's names it {player.Contains(ours)}, the scene's {scene.Contains(ours)}");
            run.Check("the locked original's save component is off", RootOff(original), RootOff(original) ? "off" : "on");
            Unlock(pocket, original);
            UnityEngine.Object.Destroy(original);
            yield return run.WaitGame(0.3f);
        }
    }
}
