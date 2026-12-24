// The game's part of the level feature "spawns" (SpawnsFeature.cs reads the field): places the level's spawns, each by its
// kind (SpawnKind.Game.cs). Those that start on load are placed while the view is black, after the navigation, when
// their kind says so (items), or after the fade-in (enemies). Those that wait for a signal are placed when another
// feature starts them through SpawnStarter, the service this feature offers before the nodes.
//
// A spawn that cannot be placed (an ID the game does not have, a kind whose game members are missing) is one log line,
// and the level loads with the rest. The placing while the view is black waits at most PlaceSeconds: a spawn that is not
// there by then comes later, and the level opens.
//
// Every use of a game type is in SpawnsGame, each method its own, never inlined.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class SpawnsFeature
    {
        /// <summary>the longest the placing holds the view black, in seconds. Then the level opens and the rest come when they are ready</summary>
        internal const float PlaceSeconds = 12f;

        /// <summary>how many spawns are placed at once while the view is black</summary>
        internal const int Window = 16;

        internal override float StepSeconds => PlaceSeconds + 8f;

        internal override string Probe() => SpawnsGame.Probe();

        internal override void Steps(LevelSteps s)
        {
            s.Add(LevelPhase.BeforeNodes, c =>
            {
                if (Of(c.Package).Count == 0) return;
                var run = new SpawnRun(c);
                c.Provide(run);
                var starter = new SpawnStarter(run);
                c.Provide(starter);
                OnSignal(c, run, starter);
            });
            s.Add(LevelPhase.AfterNodes, c => c.Find<SpawnRun>()?.PlaceOnLoad(true));
            s.Add(LevelPhase.AfterFadeIn, c => c.Find<SpawnRun>()?.PlaceOnLoad(false));
            s.Add(LevelPhase.Leaving, c => c.Find<SpawnRun>()?.Leaving());
        }

        /// <summary>
        /// The action word "spawn" of a TubeKit On Signal: the motion feature carries out the level's listeners and hands
        /// this word to the spawns feature with the listener's node. Asked in BeforeNodes, as the motion feature (Order
        /// 150) provides its service there and binds the listeners in AfterNodes. Without the motion feature nothing
        /// sends a signal, so a spawn that waits never starts: one line says so
        /// </summary>
        static void OnSignal(LevelContext c, SpawnRun run, SpawnStarter starter)
        {
            int waiting = run.States.FindAll(st => st.Spawn.WaitsForSignal).Count;
            var motion = c.Find<LevelMotion>();
            if (motion == null)
            {
                if (waiting > 0)
                    c.Log.Warning($"the level feature motion is off, so nothing sends signals, and {waiting} {(waiting == 1 ? "spawn that waits for a signal never starts" : "spawns that wait for a signal never start")}.");
                return;
            }
            motion.AddAction(DoSpawn, (go, node, signal) =>
            {
                int n = starter.Start(node);
                c.Log.Verbose($"the signal {signal} started {n} {(n == 1 ? "spawn" : "spawns")} on {(go != null ? go.name : "node " + node)}");
            });
        }
    }

    /// <summary>
    /// The spawns feature's service to the other features of a level: starts the spawns that wait for a signal. The
    /// motion feature's "Spawn" reaction calls it with the node of the object it sits on.
    /// </summary>
    internal sealed class SpawnStarter
    {
        readonly SpawnRun run;

        internal SpawnStarter(SpawnRun run) { this.run = run; }

        /// <summary>
        /// Starts every spawn on this node that waits for a signal and was not started yet. Each starts once: a later
        /// call does nothing for it. Returns how many started.
        /// </summary>
        internal int Start(int node) => run.Start(node);
    }

    /// <summary>one level's spawns as the game runs them</summary>
    internal sealed class SpawnRun
    {
        internal readonly LevelContext C;
        internal readonly List<SpawnState> States = new List<SpawnState>();
        readonly Dictionary<SpawnKind, string> off = new Dictionary<SpawnKind, string>();
        readonly HashSet<SpawnKind> begun = new HashSet<SpawnKind>();
        readonly HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal);
        bool left;

        internal SpawnRun(LevelContext c)
        {
            C = c;
            foreach (var s in SpawnsFeature.Of(c.Package)) States.Add(new SpawnState(s));
        }

        internal LevelLog Log => C.Log;
        internal bool Left => left;

        /// <summary>where a spawn stands in the scene</summary>
        internal Vector3 Position(LvlSpawn s) => C.Root.TransformPoint(new Vector3(s.Pos[0], s.Pos[1], s.Pos[2]));

        /// <summary>how a spawn is turned in the scene</summary>
        internal Quaternion Rotation(LvlSpawn s) => C.Root.rotation * new Quaternion(s.Rot[0], s.Rot[1], s.Rot[2], s.Rot[3]);

        /// <summary>the states of one kind's spawns</summary>
        internal List<SpawnState> Of(SpawnKind k) => States.FindAll(st => st.Spawn.Kind == k);

        /// <summary>one warning per missing ID for as long as the level stands, such as an item the game does not have</summary>
        internal void Missing(string id, string line)
        {
            if (missing.Add(id)) Log.Warning(line);
        }

        /// <summary>why the kind places nothing on this game build (its Probe, checked once per level), or null</summary>
        string Off(SpawnKind k)
        {
            if (off.TryGetValue(k, out var why)) return why;
            try { why = k.Probe(); }
            catch (Exception x) { why = "the game is not as it knows it (" + x.GetType().Name + ": " + x.Message + ")"; }
            off[k] = why;
            if (why != null) Log.Warning("spawns of the kind " + k.Word + " are left out: " + why.TrimEnd('.') + ".");
            return why;
        }

        bool Ready(SpawnKind k)
        {
            if (Off(k) != null) return false;
            if (begun.Add(k)) k.Begin(this, Of(k));
            return true;
        }

        /// <summary>
        /// The spawns that start on load, of the kinds that place while the view is black (whileBlack) or after the
        /// fade-in. While black, it waits for them at most PlaceSeconds, Window at a time
        /// </summary>
        internal IEnumerator PlaceOnLoad(bool whileBlack)
        {
            var clock = Stopwatch.StartNew();
            var list = new List<SpawnState>();
            foreach (var st in States)
            {
                var k = st.Spawn.Kind;
                if (st.Started || st.Spawn.WaitsForSignal || k.WhileBlack != whileBlack || !Ready(k)) continue;
                st.Started = true;
                list.Add(st);
            }
            if (list.Count == 0) yield break;
            if (!whileBlack)
            {
                foreach (var st in list) C.Start(Guarded(st), "placing " + st.Spawn.Path);
                yield break;
            }
            var routines = new List<IEnumerator>();
            foreach (var st in list) routines.Add(Guarded(st));
            var unfinished = new List<IEnumerator>();
            yield return Parallel(routines, SpawnsFeature.Window, SpawnsFeature.PlaceSeconds, unfinished);
            foreach (var r in unfinished) C.Start(r, "placing a spawn after the level opened");
            int placed = 0;
            foreach (var st in list) if (st.Objects.Count > 0) placed++;
            int leftOut = list.Count - placed - unfinished.Count;
            Log.Verbose($"while the view was black, in {clock.ElapsedMilliseconds} ms: {placed} of {list.Count} spawns placed, {leftOut} left out"
                        + (unfinished.Count > 0 ? $", {unfinished.Count} not ready in {SpawnsFeature.PlaceSeconds:0} s and placed later" : ""));
        }

        /// <summary>a signal starts the waiting spawns on a node</summary>
        internal int Start(int node)
        {
            if (left) return 0;
            int n = 0;
            foreach (var st in States)
            {
                var s = st.Spawn;
                if (st.Started || !s.WaitsForSignal || s.Node != node || !Ready(s.Kind)) continue;
                st.Started = true;
                C.Start(Guarded(st), "placing " + s.Path);
                n++;
            }
            return n;
        }

        /// <summary>one spawn's Place, where a throw is one line for that spawn, not the end of the feature</summary>
        IEnumerator Guarded(SpawnState st)
        {
            IEnumerator r;
            try { r = st.Spawn.Kind.Place(this, st); }
            catch (Exception x)
            {
                Log.Warning($"{st.Spawn.Path} was not placed: {x.GetType().Name}: {x.Message}");
                yield break;
            }
            var stack = new Stack<IEnumerator>();
            stack.Push(r);
            while (stack.Count > 0 && !left)
            {
                bool moved;
                object cur = null;
                try
                {
                    moved = stack.Peek().MoveNext();
                    if (moved) cur = stack.Peek().Current;
                }
                catch (Exception x)
                {
                    Log.Warning($"{st.Spawn.Path} was not placed: {x.GetType().Name}: {x.Message}");
                    Log.Debug(x.ToString());
                    yield break;
                }
                if (!moved) { stack.Pop(); continue; }
                if (cur is IEnumerator inner) { stack.Push(inner); continue; }
                yield return null;
            }
        }

        /// <summary>runs the routines side by side, at most window at once, for at most seconds. What is not done is left in unfinished</summary>
        static IEnumerator Parallel(List<IEnumerator> routines, int window, float seconds, List<IEnumerator> unfinished)
        {
            float until = Time.realtimeSinceStartup + seconds;
            var active = new List<IEnumerator>();
            int next = 0;
            while (next < routines.Count || active.Count > 0)
            {
                while (active.Count < window && next < routines.Count) active.Add(routines[next++]);
                for (int i = active.Count - 1; i >= 0; i--)
                    if (!active[i].MoveNext()) active.RemoveAt(i);
                if (Time.realtimeSinceStartup >= until)
                {
                    unfinished.AddRange(active);
                    for (int i = next; i < routines.Count; i++) unfinished.Add(routines[i]);
                    yield break;
                }
                if (active.Count > 0 || next < routines.Count) yield return null;
            }
        }

        internal void Leaving()
        {
            if (left) return;
            left = true;
            foreach (var k in begun)
            {
                try { k.Leaving(this, Of(k)); }
                catch (Exception x) { Log.Warning($"the spawns of the kind {k.Word} could not stop everything: {x.GetType().Name}: {x.Message}"); }
            }
        }
    }

    /// <summary>every use of a game type by the spawns feature and its kinds "item", each in a method of its own</summary>
    internal static class SpawnsGame
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        static FieldInfo remapsF;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            if (typeof(Items).GetMethod("SpawnItemAsync", Any, null, new[] { typeof(ItemDef), typeof(Vector3), typeof(Quaternion) }, null) == null)
                return "Items.SpawnItemAsync is missing";
            _ = ContentTables.ByExtRef;
            remapsF = typeof(ContentLoadManager).GetField("ExtRefRemaps", Any);
            return null;
        }

        /// <summary>an item's definition by its full content ID, as the game resolves it (a remapped ID too), or null. Logs nothing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static UnityEngine.Object Item(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return null;
            var byExt = ContentTables.ByExtRef;
            if (byExt.TryGetValue(contentId, out var a) && a is ItemDef d) return d;
            if (remapsF != null && remapsF.GetValue(null) is Dictionary<string, string> remaps && remaps.TryGetValue(contentId, out var to)
                && to != null && byExt.TryGetValue(to, out a) && a is ItemDef r) return r;
            return null;
        }

        /// <summary>whether vault scenes keep this placed object (the Saves backend's answer), true when it cannot be asked</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool KeptInVaultScenes(GameObject go)
        {
            try { return SaveForms.KeptInVaultScenes(go); }
            catch (Exception) { return true; }
        }

        /// <summary>spawns an item through the game's own spawning, as the VendO does. done gets the object or null, and the error</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static async void SpawnItem(UnityEngine.Object def, Vector3 at, Quaternion rot, Action<GameObject, string> done)
        {
            GameObject g = null;
            string error = null;
            try { g = await Items.SpawnItemAsync((ItemDef)def, at, rot); }
            catch (Exception e) { error = e.GetType().Name + ": " + e.Message; }
            try { done(g, error); } catch (Exception) { }
        }
    }
}
