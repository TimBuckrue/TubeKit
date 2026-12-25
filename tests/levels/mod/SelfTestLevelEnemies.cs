// The suite "levels-enemies", of the level feature "spawns", kind Enemy, on the level "Test Enemy Arena" of
// package_spawns (make_package_spawns.py), in this order:
//   - each spawn that starts on load stands once: a friendly Wander, a friendly Patrol, a friendly one that respawns
//   - the Wander moves, and stays within its radius (sampled each second for 20 s)
//   - the Patrol visits its points in order (sampled for 60 s)
//   - the respawn: one is killed, none comes while the player is near, one comes after its time once the player is away
//   - a vault scene save holds no level enemy, and after the restore each spawn has its count again, once
//   - a Wander whose behavior asset is missing (its name changed for the test) falls back to Guard, with one log line
//   - a hostile Guard started by a signal stands and notices the player
//   - back in the Hub, none of the level's enemies is left
// The player is made invincible for the whole visit, as the research probe did, and put back afterwards, so the hostile
// Guard cannot end the run. Every measure is logged. Pictures: levels-enemies_arena.png, levels-enemies_guard.png.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-enemies
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string ProfileWander = "SProfile_Worker_Scientist", ProfilePatrol = "SProfile_SoSecGuard_T0", ProfileRespawn = "SProfile_Worker_Office",
                     ProfileFallback = "SProfile_Worker_Engineer", ProfileGuard = "SProfile_Greydog_Basic_Melee";
        static readonly Vector3 WanderAt = new Vector3(12f, 0f, 0f), RespawnAt = new Vector3(4f, 0f, 6f), GuardAt = new Vector3(0f, 0f, 14f);
        const float WanderRadius = 4f, RespawnSeconds = 5f;
        static readonly Vector3[] PatrolPoints = { new Vector3(-12f, 0f, 4f), new Vector3(-12f, 0f, 12f), new Vector3(-6f, 0f, 12f) };
        const int FallbackNode = 5, GuardNode = 6;

        internal LevelHandle EnemyArena;

        void AddFeatureSuites_Enemies()
        {
            if (!Mod.SelfTest.Requested) return;
            Mod.SelfTest.Suite("levels-enemies", Enemies, new SelfTestOptions { TimeLimitSeconds = 1800f });
        }

        /// <summary>the living Sosigs of a profile (by its asset name)</summary>
        static List<Sosig> Living(string profile)
        {
            var list = new List<Sosig>();
            var ai = Singleton<AIManager>.I;
            if (ai == null) return list;
            foreach (var s in ai.sosigs)
                if (s != null && s.profile != null && s.profile.name == profile && !s.Dead) list.Add(s);
            return list;
        }

        static int AnyOf(string profile)
        {
            int n = 0;
            var ai = Singleton<AIManager>.I;
            if (ai == null) return 0;
            foreach (var s in ai.sosigs) if (s != null && s.profile != null && s.profile.name == profile) n++;
            return n;
        }

        /// <summary>where a Sosig's body is (its middle link), else its root</summary>
        static Vector3 Where(Sosig s)
        {
            var links = s.body != null ? s.body.links : null;
            return links != null && links.Length > 1 && links[1] != null ? links[1].transform.position : s.transform.position;
        }

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        static string Behavior(Sosig s) => s.brain != null && s.brain.CurrentBehavior != null ? s.brain.CurrentBehavior.GetType().Name : "none";

        static void PlacePlayer(Vector3 at, Vector3 forward)
        {
            var p = Singleton<Player>.I;
            if (p != null) p.Teleport(at, forward);
        }

        IEnumerator Enemies(SelfTestRun run)
        {
            var log = new List<string>();
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            bool wasInvincible = false;
            var player = (Player)null;
            try
            {
                run.Stage("listing", 660f);
                yield return run.WaitForHub();
                yield return run.WaitGame(2f);
                EnemyArena = SpawnFile != null ? SpawnFile.Level("EnemyArena") : null;
                run.Check("the enemy arena is listed", EnemyArena != null, "");
                if (EnemyArena == null) yield break;
                var hub = new Dictionary<string, int>();
                foreach (var p in new[] { ProfileWander, ProfilePatrol, ProfileRespawn, ProfileFallback, ProfileGuard }) hub[p] = AnyOf(p);

                run.Stage("loading the arena", 320f);
                yield return run.LoadLevel(EnemyArena.ContentId);
                yield return Until(() => EnemyArena.IsBuilt || EnemyArena.FailReason != null, 30f);
                run.Check("the arena was built", EnemyArena.IsBuilt, EnemyArena.FailReason ?? "");
                if (!EnemyArena.IsBuilt) yield break;
                player = Singleton<Player>.I;
                if (player != null) { wasInvincible = player.invincible; player.invincible = true; }
                run.Log("the player is invincible while the arena stands, and put back at the end");
                yield return run.WaitGame(4f);
                foreach (var p in new[] { ProfileWander, ProfilePatrol, ProfileRespawn })
                    run.Check($"one {p} stands after the load", Living(p).Count == 1, Living(p).Count + " found");
                run.Check("the spawns that wait for a signal are not there yet", Living(ProfileFallback).Count == 0 && Living(ProfileGuard).Count == 0, "");
                yield return run.Picture("arena", new Vector3(0f, 6f, -12f), new Vector3(0f, 0f, 6f));

                run.Stage("the Wander", 120f);
                var wander = Living(ProfileWander);
                if (wander.Count == 1)
                {
                    var w = wander[0];
                    run.Log($"the Wander's behavior: {Behavior(w)}");
                    run.Check("the Wander wanders", Behavior(w) == "SosigBehaviorWander", Behavior(w));
                    float far = 0f, moved = 0f;
                    var last = Where(w);
                    for (int k = 0; k < 20 && w != null; k++)
                    {
                        yield return run.WaitGame(1f);
                        var now = Where(w);
                        moved += Flat(now, last);
                        last = now;
                        far = Mathf.Max(far, Flat(now, WanderAt));
                    }
                    run.Log($"the Wander walked {moved:F1} m in 20 s, at most {far:F1} m from its spawn");
                    run.Check("the Wander moves", moved > 1f, moved.ToString("F1") + " m");
                    run.Check("the Wander stays within its radius", far <= WanderRadius + 1.5f, $"{far:F1} m, radius {WanderRadius}");
                }

                run.Stage("the Patrol", 160f);
                var patrol = Living(ProfilePatrol);
                if (patrol.Count == 1)
                {
                    var pt = patrol[0];
                    run.Log($"the Patrol's behavior: {Behavior(pt)}");
                    run.Check("the Patrol patrols", Behavior(pt) == "SosigBehaviorPatrol", Behavior(pt));
                    var visits = new List<int>();
                    for (int k = 0; k < 120 && pt != null; k++)
                    {
                        yield return run.WaitGame(0.5f);
                        var now = Where(pt);
                        for (int i = 0; i < PatrolPoints.Length; i++)
                            if (Flat(now, PatrolPoints[i]) < 1.5f && (visits.Count == 0 || visits[visits.Count - 1] != i)) visits.Add(i);
                    }
                    run.Log("the Patrol's visits in order: " + string.Join(", ", visits.ConvertAll(i => (i + 1).ToString()).ToArray()));
                    bool inOrder = visits.Count >= 3;
                    for (int i = 1; i < visits.Count; i++) if (visits[i] != (visits[i - 1] + 1) % PatrolPoints.Length) inOrder = false;
                    run.Check("the Patrol visits its points in order", inOrder, visits.Count + " visits");
                }

                run.Stage("the respawn", 120f);
                var rs = Living(ProfileRespawn);
                if (rs.Count == 1)
                {
                    rs[0].body.Die(default(Footlong.Damage.DamageSummary));
                    run.Log("one of the respawning spawn's enemies was killed, the player at the start, " + Flat(Vector3.zero, RespawnAt).ToString("F1") + " m away");
                    yield return run.WaitGame(RespawnSeconds + 3f);
                    run.Check("no respawn comes while the player is near", Living(ProfileRespawn).Count == 0, Living(ProfileRespawn).Count + " living");
                    PlacePlayer(new Vector3(-15f, 0f, -15f), Vector3.forward);
                    float t0 = Time.time;
                    while (Living(ProfileRespawn).Count == 0 && Time.time - t0 < 6f) yield return null;
                    run.Log($"with the player away ({Flat(new Vector3(-15f, 0f, -15f), RespawnAt):F1} m), the respawn came after {Time.time - t0:F1} s");
                    run.Check("the respawn comes once the player is away", Living(ProfileRespawn).Count == 1, Living(ProfileRespawn).Count + " living");
                    PlacePlayer(Vector3.zero, Vector3.forward);
                    yield return run.WaitGame(1f);
                }

                run.Stage("a vault scene saved and restored", 200f);
                // the game's own scene save throws in v200609: the scene's compounds saved with their roots then
                SavedSceneState state = SceneSaves.Game(out string thrown, out int saveable);
                SceneSaves.Throws(run, thrown, state, saveable);
                // TubeKit keeps level enemies out of a scene save by its patch on the game's scene save: the same rule is put
                // around the save by roots, so the check below still proves it
                if (state == null)
                    try { state = SceneSaves.ByRootsWithEnemyRule(out string why); if (why != null) run.Log(why); }
                    catch (Exception e) { run.Log("saving failed: " + e.GetType().Name + ": " + e.Message); }
                run.Check("the vault scene was saved", state != null && state.ObjectsInScene.Count > 0, state != null ? state.ObjectsInScene.Count + " group(s)" : "");
                if (state != null)
                {
                    int bodies = 0, objects = 0;
                    foreach (var c in state.ObjectsInScene)
                        foreach (var o in c.Objects)
                        {
                            objects++;
                            string id = "";
                            try { id = o.ItemDef.RefId; } catch (Exception) { }
                            if (id.IndexOf("SosigBody", StringComparison.OrdinalIgnoreCase) >= 0) bodies++;
                        }
                    run.Log($"the save holds {objects} objects");
                    run.Check("the save holds no level enemy", bodies == 0, bodies + " Sosig bodies");
                    bool done = false;
                    try { RestoreScene(state, () => done = true); }
                    catch (Exception e) { run.Log("restoring failed: " + e.GetType().Name + ": " + e.Message); }
                    yield return Until(() => done, 30f);
                    yield return run.WaitGame(6f);
                    foreach (var p in new[] { ProfileWander, ProfilePatrol, ProfileRespawn })
                        run.Check($"after the restore, one {p} stands", Living(p).Count == 1, Living(p).Count + " found");
                }

                run.Stage("a missing behavior asset", 120f);
                var starter = Starter(run);
                var kit = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.EnemiesGame");
                var assetF = kit != null ? kit.GetField("WanderAsset", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public) : null;
                if (starter != null && assetF != null)
                {
                    var was = (string)assetF.GetValue(null);
                    assetF.SetValue(null, "TubeKit test no such behavior");
                    try
                    {
                        lock (log) log.Clear();
                        int n = StartSpawns(starter, FallbackNode);
                        run.Check("the fallback spawn started", n == 1, n + " started");
                        float t0 = Time.realtimeSinceStartup;
                        while (Living(ProfileFallback).Count == 0 && Time.realtimeSinceStartup - t0 < 20f) yield return null;
                        yield return run.WaitGame(1f);
                    }
                    finally { assetF.SetValue(null, was); }
                    var fb = Living(ProfileFallback);
                    run.Check("the enemy with a missing behavior stands", fb.Count == 1, fb.Count + " found");
                    if (fb.Count == 1) run.Check("it guards instead", fb[0].brain.HasBehavior<Footlong.AI.SosigBehaviorGuard>() && !fb[0].brain.HasBehavior<Footlong.AI.SosigBehaviorWander>(), Behavior(fb[0]));
                    int lines;
                    lock (log) lines = new List<string>(log).FindAll(l => l.Contains("TubeKit test no such behavior") && l.Contains("spawns")).Count;
                    run.Check("the fallback is one log line", lines == 1, lines + " lines");
                }
                else run.Check("the SpawnStarter and the behavior names were found", false, "");

                run.Stage("a hostile Guard", 120f);
                if (starter != null)
                {
                    int n = StartSpawns(starter, GuardNode);
                    run.Check("the Guard spawn started", n == 1, n + " started");
                    float t0 = Time.realtimeSinceStartup;
                    while (Living(ProfileGuard).Count == 0 && Time.realtimeSinceStartup - t0 < 20f) yield return null;
                    var g = Living(ProfileGuard);
                    run.Check("the Guard stands", g.Count == 1, g.Count + " found");
                    if (g.Count == 1)
                    {
                        var gs = g[0];
                        // the game's own spawn lists a Sosig as soon as its body stands, then adds its outfit, weapon, and the
                        // profile's behaviors over some frames: TubeKit adds the idle behavior the moment that spawn is done
                        float tb = Time.realtimeSinceStartup;
                        while (gs != null && !gs.brain.HasBehavior<Footlong.AI.SosigBehaviorGuard>() && Time.realtimeSinceStartup - tb < 5f) yield return null;
                        run.Log($"the Guard's Guard behavior came {Time.realtimeSinceStartup - tb:F2} s after it was listed; then: {Behavior(gs)}, {Flat(Where(gs), GuardAt):F2} m from its spawn");
                        run.Check("the Guard has its Guard behavior once the game's spawn is done", gs != null && gs.brain.HasBehavior<Footlong.AI.SosigBehaviorGuard>(), gs != null ? Behavior(gs) : "gone");
                        run.Check("the Guard stands at its spawn", Flat(Where(gs), GuardAt) < 1.5f, Flat(Where(gs), GuardAt).ToString("F2") + " m");
                        yield return run.Picture("guard", new Vector3(1.5f, 1.8f, 1f), GuardAt + Vector3.up);
                        float t1 = Time.time;
                        while (gs != null && !gs.brain.HasMainThreat && Time.time - t1 < 12f) yield return null;
                        run.Log($"the Guard noticed the player after {Time.time - t1:F1} s, now {(gs != null ? Behavior(gs) : "gone")}");
                        run.Check("the Guard notices the player", gs != null && gs.brain.HasMainThreat, "");
                        run.Check("the player came to no harm that ends the run", player == null || player.CurrentHealth > 0f, player != null ? player.CurrentHealth.ToString("F0") : "");
                    }
                }

                run.Stage("back to the Hub", 200f);
                if (player != null) player.invincible = wasInvincible;
                player = null;
                yield return run.ReturnToHub();
                yield return Until(() => !EnemyArena.IsCurrent, 30f);
                yield return run.WaitGame(3f);
                foreach (var kv in hub)
                    run.Check($"no {kv.Key} of the level is left in the Hub", AnyOf(kv.Key) == kv.Value, AnyOf(kv.Key) + " now, " + kv.Value + " before");
            }
            finally
            {
                if (player != null) player.invincible = wasInvincible;
                BepInEx.Logging.Logger.Listeners.Remove(listener);
            }
        }
    }
}
