// The game's part of the spawn kind "enemy" (EnemySpawnKind.cs reads it): the game's enemies (Sosigs), placed after the
// view fades in, the way the game's own spawner places them: AIManager's spawn of the profile (body, outfit, held
// weapon, inventory, and the profile's own behaviors), then an idle behavior of the game's own:
//   Guard   a new Guard behavior, as the VendO's Sosig spawner gun gives one: it stands at its spawn, facing its way
//   Wander  the game's "Wander Basic", inside a circle of the spawn's radius (a cylinder Volume on the level's root)
//   Patrol  the game's "Patrol Lazy", along a PatrolRoute of the spawn's points (on the level's root), in their order
// A behavior asset the game no longer has falls back to Guard, with one log line for the level.
//
// What lives with the level (EnemyRun, found as a service of the feature's context): the respawn timers (one of a
// spawn's enemies died, and its time passed with the player 15 m or more away), the rule that keeps level enemies out
// of vault scene saves, and their return after a vault scene restore (which destroys them), as at load. Two patches of
// the game's vault scene code, made once, serve whichever level stands: ObjectSerialization.SaveSceneState switches the
// save component of each level enemy, and of all that hangs on it (its outfit, held weapon, and inventory, found as the
// save finds them), off for the save and back on after it. ObjectSerialization.RestoreScene notes the restore. The
// enemies and their objects are in the level's scene and go with it.
//
// Every use of a game type is in EnemiesGame, each method its own, never inlined.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.AI;
using Footlong.Content;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace TubeKit.Backend
{
    internal sealed partial class EnemySpawnKind
    {
        /// <summary>the longest a spawn waits for its enemies to be made, in seconds</summary>
        internal const float SpawnSeconds = 20f;

        internal override bool WhileBlack => false;

        internal override string Probe() => EnemiesGame.Probe();

        internal override void Begin(SpawnRun run, List<SpawnState> mine)
        {
            var er = new EnemyRun(run);
            run.C.Provide(er);
            er.Begin();
        }

        internal override IEnumerator Place(SpawnRun run, SpawnState st)
        {
            var er = run.C.Find<EnemyRun>();
            if (er == null) yield break;
            while (run.C.ViewIsBlack && !run.Left) yield return null;
            yield return er.PlaceGroup(st);
        }

        internal override void Leaving(SpawnRun run, List<SpawnState> mine) => run.C.Find<EnemyRun>()?.Leave();
    }

    /// <summary>one level's enemies while it stands: each spawn's group, its respawns, and its return after a vault scene restore</summary>
    internal sealed class EnemyRun
    {
        internal sealed class Group
        {
            internal SpawnState State;
            internal EnemySpawn Enemy;
            internal UnityEngine.Object Profile;
            /// <summary>the living enemies, as their Sosig components</summary>
            internal readonly List<Component> Alive = new List<Component>();
            /// <summary>every enemy that still exists, living or dead: what vault scene saves leave out</summary>
            internal readonly List<Component> All = new List<Component>();
            /// <summary>when each respawn is due, game time</summary>
            internal readonly List<float> Due = new List<float>();
            /// <summary>enemies asked for and not made yet</summary>
            internal int Coming;
            internal Transform Wander, Route;
            internal Vector3 Position;
            internal Quaternion Rotation;
            internal string Behavior;
        }

        /// <summary>every level's EnemyRun that stands now (one, in practice), for the vault scene patches</summary>
        internal static readonly List<EnemyRun> Standing = new List<EnemyRun>();

        readonly SpawnRun run;
        readonly List<Group> groups = new List<Group>();
        float nextTick;
        int restoreSeen;
        bool left;

        internal EnemyRun(SpawnRun run)
        {
            this.run = run;
            restoreSeen = EnemiesGame.Restores;
        }

        internal IReadOnlyList<Group> Groups => groups;

        internal void Begin()
        {
            string why = EnemiesGame.Patch();
            if (why != null)
                run.Log.WarningOnce("vault-patch", "level enemies cannot be kept out of vault scene saves (" + why + "), so a vault scene saved in a level with enemies holds them too.");
            Standing.Add(this);
            run.C.OnUpdate(Tick);
            run.C.OnAfterHub(() => Standing.Remove(this));
        }

        internal void Leave()
        {
            left = true;
            Standing.Remove(this);
        }

        /// <summary>places a spawn's enemies: its count, spread on the navigation, each with its idle behavior</summary>
        internal IEnumerator PlaceGroup(SpawnState st)
        {
            var s = st.Spawn;
            var e = s.Parts.Get<EnemySpawn>();
            if (e == null) yield break;
            var profile = EnemiesGame.Profile(e.Id);
            if (profile == null)
            {
                run.Missing(e.Id, $"the game has no Sosig profile {e.Id}, so the enemies of {s.Path} are not placed.");
                yield break;
            }
            var g = new Group { State = st, Enemy = e, Profile = profile, Position = run.Position(s), Rotation = Flat(run.Rotation(s)), Behavior = e.Behavior };
            groups.Add(g);
            if (g.Behavior == "wander") g.Wander = EnemiesGame.WanderVolume(run.C.Root, g.Position, e.Radius);
            if (g.Behavior == "patrol")
            {
                var pts = new List<Vector3>();
                foreach (var p in e.Points) pts.Add(run.C.Root.TransformPoint(new Vector3(p[0], p[1], p[2])));
                g.Route = EnemiesGame.Route(run.C.Root, pts, e.Loop == "pingpong");
            }
            for (int k = 0; k < e.Count; k++) SpawnOne(g, k);
            float until = Time.realtimeSinceStartup + EnemySpawnKind.SpawnSeconds;
            while (g.Coming > 0 && Time.realtimeSinceStartup < until && !left) yield return null;
            if (g.Coming > 0 && !left) run.Log.Warning($"{s.Path}: {g.Coming} of its enemies were not made in {EnemySpawnKind.SpawnSeconds:0} s.");
            run.Log.Verbose($"{s.Path}: {g.Alive.Count} of {e.Count} enemies of {VendoMath.Tail(e.Id)} placed, {g.Behavior}");
        }

        static Quaternion Flat(Quaternion q)
        {
            var f = Vector3.ProjectOnPlane(q * Vector3.forward, Vector3.up);
            return f.sqrMagnitude < 1e-6f ? Quaternion.identity : Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        /// <summary>where the k-th enemy of a group stands: the first at the spawn, the others in a ring around it, each on the navigation when it is near</summary>
        Vector3 PlaceOf(Group g, int k)
        {
            var at = g.Position;
            if (k > 0)
            {
                int ring = System.Math.Max(1, g.Enemy.Count - 1);
                float a = (k - 1) * Mathf.PI * 2f / ring;
                at += g.Rotation * new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * EnemySpawnKind.Spread;
            }
            return EnemiesGame.OnNavigation(at, EnemySpawnKind.NavSearch, out var on) ? on : at;
        }

        void SpawnOne(Group g, int k)
        {
            g.Coming++;
            string why = null;
            try
            {
                why = EnemiesGame.Spawn(g.Profile, PlaceOf(g, k), g.Rotation, g.Enemy.Team, g.Enemy.NoLoot, sosig =>
                {
                    g.Coming--;
                    if (sosig == null) return;
                    if (left)
                    {
                        EnemiesGame.Destroy(sosig);
                        return;
                    }
                    string behavior = g.Behavior;
                    string fallback = EnemiesGame.Setup(sosig, ref behavior, g.Wander, g.Route, g.Enemy.Neutral);
                    if (fallback != null)
                    {
                        run.Missing("behavior:" + g.Behavior, $"{fallback}, so the {g.Behavior} enemies of this level guard their spawn instead.");
                        g.Behavior = behavior;
                    }
                    g.Alive.Add(sosig);
                    g.All.Add(sosig);
                });
            }
            catch (Exception x) { why = x.GetType().Name + ": " + x.Message; }
            if (why != null)
            {
                g.Coming--;
                run.Log.Warning($"{g.State.Spawn.Path}: an enemy could not be made ({why}).");
            }
        }

        /// <summary>four times a second: deaths start respawn timers, due respawns come when the player is away, and a vault scene restore brings the enemies back</summary>
        void Tick()
        {
            if (left || Time.time < nextTick) return;
            nextTick = Time.time + 0.25f;
            int restores = EnemiesGame.Restores;
            if (restores != restoreSeen)
            {
                // a restore destroys them a frame after it started: then the level's enemies come back as at load
                if (Time.frameCount < EnemiesGame.RestoreFrame + 2) return;
                restoreSeen = restores;
                Restored();
                return;
            }
            Vector3? player = LevelGame.PlayerPosition();
            foreach (var g in groups)
            {
                g.All.RemoveAll(c => c == null);
                for (int i = g.Alive.Count - 1; i >= 0; i--)
                {
                    var c = g.Alive[i];
                    if (c != null && !EnemiesGame.Dead(c)) continue;
                    g.Alive.RemoveAt(i);
                    if (g.Enemy.Respawn > 0f) g.Due.Add(Time.time + g.Enemy.Respawn);
                }
                if (g.Due.Count == 0) continue;
                g.Due.Sort();
                if (g.Due[0] > Time.time) continue;
                if (player.HasValue && Vector3.Distance(player.Value, g.Position) < EnemySpawnKind.RespawnAway) continue;
                if (g.Alive.Count + g.Coming >= g.Enemy.Count) { g.Due.RemoveAt(0); continue; }
                g.Due.RemoveAt(0);
                run.Log.Verbose($"{g.State.Spawn.Path}: an enemy respawns");
                SpawnOne(g, g.Alive.Count + g.Coming);
            }
        }

        /// <summary>after a vault scene restore: each started spawn gets its count back, and its timers start over</summary>
        void Restored()
        {
            int made = 0;
            foreach (var g in groups)
            {
                g.Alive.RemoveAll(c => c == null);
                g.All.RemoveAll(c => c == null);
                g.Due.Clear();
                for (int k = g.Alive.Count + g.Coming; k < g.Enemy.Count; k++)
                {
                    SpawnOne(g, k);
                    made++;
                }
            }
            run.Log.Verbose($"a vault scene was restored: {made} enemies of the level placed again");
        }

        /// <summary>every enemy of the level that still exists, for the vault scene save</summary>
        internal void Collect(List<Component> into)
        {
            if (left) return;
            foreach (var g in groups)
                foreach (var c in g.All)
                    if (c != null) into.Add(c);
        }
    }

    /// <summary>every use of a game type by the spawn kind "enemy", each in a method of its own</summary>
    internal static class EnemiesGame
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        /// <summary>the game's own behavior assets the idle behaviors start from, by name (a self-test changes them to prove the fallback)</summary>
        internal static string WanderAsset = "Wander Basic", PatrolAsset = "Patrol Lazy";

        static bool patched;
        static string patchFailed;
        static FieldInfo remapsF;
        static readonly List<Behaviour> switchedOff = new List<Behaviour>();

        /// <summary>vault scene restores seen since the game started, and the frame of the last</summary>
        internal static int Restores, RestoreFrame;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            if (typeof(AIManager).GetMethod("SpawnSosigAsync", Any) == null) return "AIManager.SpawnSosigAsync is missing";
            if (typeof(SosigBrain).GetMethod("AddBehavior", Any) == null) return "SosigBrain.AddBehavior is missing";
            if (typeof(SosigBehaviorWander).GetField("wanderVolume", Any) == null) return "SosigBehaviorWander.wanderVolume is missing";
            if (typeof(SosigBehaviorPatrol).GetField("patrolRoute", Any) == null) return "SosigBehaviorPatrol.patrolRoute is missing";
            _ = ContentTables.ByExtRef;
            remapsF = typeof(ContentLoadManager).GetField("ExtRefRemaps", Any);
            return null;
        }

        // ------------------------------------------------------------------------------------------ vault scenes
        /// <summary>the two patches of the game's vault scene code, once. Null when they are in, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Patch()
        {
            if (patched) return patchFailed;
            patched = true;
            try
            {
                var h = new Harmony(TubeKitInfo.Guid + "/levels.spawns");
                var save = AccessTools.Method(typeof(ObjectSerialization), nameof(ObjectSerialization.SaveSceneState), Type.EmptyTypes);
                var restore = AccessTools.Method(typeof(ObjectSerialization), nameof(ObjectSerialization.RestoreScene));
                if (save == null) return patchFailed = "ObjectSerialization.SaveSceneState is missing";
                if (restore == null) return patchFailed = "ObjectSerialization.RestoreScene is missing";
                h.Patch(save, prefix: new HarmonyMethod(typeof(EnemiesGame), nameof(BeforeSave)), finalizer: new HarmonyMethod(typeof(EnemiesGame), nameof(AfterSave)));
                h.Patch(restore, prefix: new HarmonyMethod(typeof(EnemiesGame), nameof(BeforeRestore)));
                return null;
            }
            catch (Exception e) { return patchFailed = e.GetType().Name + ": " + e.Message; }
        }

        static void BeforeSave()
        {
            try
            {
                switchedOff.Clear();
                var enemies = new List<Component>();
                foreach (var r in EnemyRun.Standing) r.Collect(enemies);
                var visited = new HashSet<GameObject>();
                foreach (var c in enemies) SwitchOff(c.gameObject, null, visited);
            }
            catch (Exception e) { KitLog.Warning("Level enemies could not be kept out of a vault scene save: " + e.Message); }
        }

        static Exception AfterSave(Exception __exception)
        {
            foreach (var b in switchedOff)
                if (b != null) b.enabled = true;
            switchedOff.Clear();
            return __exception;
        }

        /// <summary>
        /// switches off the save components of an object and of all that hangs on it, found as the game's save finds
        /// them (CollectObjectsRecursively): a compound body's child bodies, a body's affixed and jointed bodies
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void SwitchOff(GameObject go, VirtualRigidbody vrb, HashSet<GameObject> visited)
        {
            if (go == null || !visited.Add(go)) return;
            var root = go.GetComponent<SerializableObjectRoot>();
            if (root != null && root.enabled)
            {
                root.enabled = false;
                switchedOff.Add(root);
            }
            var compound = go.GetComponent<CompoundRigidbody>();
            if (compound != null)
            {
                foreach (var child in compound.childBodies)
                    if (child != null) SwitchOff(child.gameObject, child, visited);
                return;
            }
            var body = vrb != null ? vrb : go.GetComponent<VirtualRigidbody>();
            if (body == null) return;
            foreach (var b in body.affixedBodies.ToArray())
                if (b != null) SwitchOff(b.gameObject, b, visited);
            foreach (var b in body.jointedBodies.ToArray())
                if (b != null) SwitchOff(b.gameObject, b, visited);
        }

        static void BeforeRestore()
        {
            Restores++;
            RestoreFrame = Time.frameCount;
        }

        // ------------------------------------------------------------------------------------------ spawning
        /// <summary>a Sosig profile by its full content ID, as the game resolves it (a remapped ID too), or null. Logs nothing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static UnityEngine.Object Profile(string contentId)
        {
            var byExt = ContentTables.ByExtRef;
            if (byExt.TryGetValue(contentId, out var a) && a is SosigProfile p) return p;
            if (remapsF != null && remapsF.GetValue(null) is Dictionary<string, string> remaps && remaps.TryGetValue(contentId, out var to)
                && to != null && byExt.TryGetValue(to, out a) && a is SosigProfile r) return r;
            return null;
        }

        /// <summary>the team of a spawn's word: auto is Infected for the Greydog family, Friendly for the Hub's, else Hostile</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static AIManager.Team Team(SosigProfile p, string word)
        {
            switch (word)
            {
                case "hostile": return AIManager.Team.Hostile;
                case "friendly": return AIManager.Team.Friendly;
                case "infected": return AIManager.Team.Infected;
            }
            if (p.Family == SosigProfile.TagSosigFamily.Greydog) return AIManager.Team.Infected;
            if (p.Family == SosigProfile.TagSosigFamily.Hub) return AIManager.Team.Friendly;
            return AIManager.Team.Hostile;
        }

        /// <summary>starts the game's own spawn of a Sosig. done gets its Sosig component, or null. Null when started, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Spawn(UnityEngine.Object profile, Vector3 at, Quaternion rot, string team, bool noLoot, Action<Component> done)
        {
            var ai = Singleton<AIManager>.I;
            if (ai == null) return "the scene has no AIManager";
            var p = (SosigProfile)profile;
            Run(ai, p, at, rot, Team(p, team), noLoot, done);
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static async void Run(AIManager ai, SosigProfile p, Vector3 at, Quaternion rot, AIManager.Team team, bool noLoot, Action<Component> done)
        {
            // set up in the game's own onSpawned, in the frame its spawn ends, as the game's SosigSpawner does: no frame
            // passes between the profile's behaviors and the idle one
            bool called = false;
            Action<Sosig> setup = s =>
            {
                called = true;
                try { done(s); } catch (Exception e) { KitLog.Warning("A level enemy could not be set up: " + e.GetType().Name + ": " + e.Message); }
            };
            try { await ai.SpawnSosigAsync(p, at, rot, team, noLoot, UnityEngine.Random.Range(int.MinValue, int.MaxValue), setup); }
            catch (Exception e) { KitLog.Warning("A level enemy could not be made: " + e.GetType().Name + ": " + e.Message); }
            if (!called) try { done(null); } catch (Exception) { }
        }

        /// <summary>
        /// the idle behavior and Neutral Security. behavior is "guard", "wander", or "patrol", and comes back "guard" when
        /// the game's asset for it is missing: then the result says which, else it is null
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Setup(Component sosig, ref string behavior, Transform wander, Transform route, bool neutral)
        {
            var s = (Sosig)sosig;
            var brain = s.brain;
            brain.neutralSecurity = neutral;
            string fell = null;
            if (behavior == "wander")
            {
                var asset = Asset<SosigBehaviorWander>(WanderAsset);
                if (asset == null) fell = "the game has no behavior " + WanderAsset;
                else
                {
                    var w = brain.TryGetBehavior<SosigBehaviorWander>(out var have) ? have : brain.AddBehavior(asset) as SosigBehaviorWander;
                    if (w != null && wander != null) w.wanderVolume = wander.GetComponent<Volume>();
                }
            }
            else if (behavior == "patrol")
            {
                var asset = Asset<SosigBehaviorPatrol>(PatrolAsset);
                if (asset == null) fell = "the game has no behavior " + PatrolAsset;
                else
                {
                    var pb = brain.TryGetBehavior<SosigBehaviorPatrol>(out var have) ? have : brain.AddBehavior(asset) as SosigBehaviorPatrol;
                    if (pb != null && route != null) pb.patrolRoute = route.GetComponent<PatrolRoute>();
                }
            }
            if (fell != null) behavior = "guard";
            if (behavior == "guard" && !brain.HasBehavior<SosigBehaviorGuard>())
            {
                var g = brain.AddBehavior(ScriptableObject.CreateInstance<SosigBehaviorGuard>()) as SosigBehaviorGuard;
                if (g != null) g.talkAmount = 0f;
            }
            return fell;
        }

        /// <summary>the game's behavior asset of this type and name, or null</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static T Asset<T>(string name) where T : SosigBehavior
        {
            if (!ContentTables.ByType.TryGetValue(typeof(T), out var list) || list == null) return null;
            foreach (var a in list)
                if (a is T t && t != null && t.name == name) return t;
            return null;
        }

        /// <summary>a cylinder Volume of the radius, 4 m high, standing on the point: where a Wander goes</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform WanderVolume(Transform root, Vector3 at, float radius)
        {
            var go = new GameObject("TubeKit wander area");
            go.SetActive(false);
            go.transform.SetParent(root, false);
            go.transform.position = at;
            var v = go.AddComponent<Volume>();
            v.shape = Volume.Shape.Cylinder;
            v.shapeAxis = Footlong.Axis.Y;
            v.shapeRadius = radius;
            v.shapeHeight = 4f;
            v.shapeCenter = new Vector3(0f, 1f, 0f);
            go.SetActive(true);
            return go.transform;
        }

        /// <summary>a PatrolRoute through the points, in order, going round (Loop) or back and forth (PingPong), never in a random direction</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Transform Route(Transform root, List<Vector3> points, bool pingPong)
        {
            var go = new GameObject("TubeKit patrol route");
            go.SetActive(false);
            go.transform.SetParent(root, false);
            var r = go.AddComponent<PatrolRoute>();
            var pts = new LocalPoint[points.Count];
            for (int i = 0; i < points.Count; i++) pts[i] = new LocalPoint(go.transform.InverseTransformPoint(points[i]));
            r.points = pts;
            r.loopMode = pingPong ? PatrolRoute.LoopMode.PingPong : PatrolRoute.LoopMode.Loop;
            r.randomDirection = false;
            go.SetActive(true);
            return go.transform;
        }

        /// <summary>the nearest point of the navigation within the distance</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool OnNavigation(Vector3 at, float within, out Vector3 on)
        {
            on = at;
            if (!NavMesh.SamplePosition(at, out var hit, within, NavMesh.AllAreas)) return false;
            on = hit.position;
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool Dead(Component sosig) => sosig is Sosig s && s != null && s.Dead;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Destroy(Component sosig)
        {
            if (sosig is Sosig s && s != null && Singleton<AIManager>.I != null) Singleton<AIManager>.I.DestroySosig(s);
        }
    }
}
