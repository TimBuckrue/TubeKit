// Runs the level features' steps for one build of one level (LevelFeature.Game.cs): each phase's steps in the features'
// order, each inside a guard. The build phases run while LevelBuilder holds the view black, and it waits for their
// coroutines. A step that throws, or holds the view black longer than its feature's StepSeconds, is logged once with the
// level and the feature named, the feature's later steps and updates are skipped, and the level loads without it. Its
// teardown still runs. A feature whose Probe finds a game member missing is off for every level, with one log line.
//
// What a step works with is its LevelContext: one per feature and level, over the level's shared state here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    internal sealed class LevelPipeline
    {
        internal sealed class Entry
        {
            internal LevelFeature Feature;
            internal LevelContext Context;
            internal readonly LevelSteps Steps = new LevelSteps();
            internal bool Failed;
        }

        /// <summary>why a feature is off on this game build (its Probe), by name, checked once: null when it is on</summary>
        static readonly Dictionary<string, string> probed = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>the most iterations a teardown step may take: it runs at once, its yields are not waited for</summary>
        const int TeardownSteps = 100000;

        internal readonly List<Entry> Entries = new List<Entry>();
        internal readonly LevelBuilder Builder;
        internal readonly LevelEntry Level;
        internal readonly LevelBuildContext Build;
        internal readonly Dictionary<Type, object> Services = new Dictionary<Type, object>();
        internal readonly List<GameObject> Nodes = new List<GameObject>();
        internal IDictionary<string, byte[]> Files;
        /// <summary>the meshes, textures, and materials the package's build made, by their IDs (LevelContext.Material), or null</summary>
        internal LevelPackages.Assets Assets;
        /// <summary>boxes features add to where bullets fly (LevelContext.AddToBulletBox), beside the level's colliders</summary>
        internal readonly List<Bounds> BulletBounds = new List<Bounds>();
        readonly List<KeyValuePair<Entry, Action>> updates = new List<KeyValuePair<Entry, Action>>(), fixedUpdates = new List<KeyValuePair<Entry, Action>>();
        readonly List<KeyValuePair<Entry, Action>> leaving = new List<KeyValuePair<Entry, Action>>(), afterHub = new List<KeyValuePair<Entry, Action>>();
        bool leavingDone, afterHubDone;

        LevelPipeline(LevelBuilder builder, LevelEntry level, LevelBuildContext build)
        {
            Builder = builder;
            Level = level;
            Build = build;
        }

        internal string Label => Level.Label;
        internal ModLog Log => Level.Mod.Log;
        internal LvlLevel Package => Level.Handle.Definition.PackageLevel;
        internal PkgDoc Items => Level.Handle.Definition.PackageItems;
        internal bool Left => leavingDone;

        /// <summary>the pipeline of one build: every feature that is on, with the steps it adds. Never throws</summary>
        internal static LevelPipeline Make(LevelBuilder builder, LevelEntry level, LevelBuildContext build)
        {
            var p = new LevelPipeline(builder, level, build);
            foreach (var f in LevelFeatureList.All)
            {
                if (Off(f) != null) continue;
                var e = new Entry { Feature = f };
                e.Context = new LevelContext(p, e);
                try { f.Steps(e.Steps); }
                catch (Exception x)
                {
                    p.Failed(e, "adding its steps", x);
                    continue;
                }
                p.Entries.Add(e);
            }
            return p;
        }

        /// <summary>why the feature is off on this game build, or null. Its Probe runs once, and a missing member is one log line</summary>
        static string Off(LevelFeature f)
        {
            lock (probed)
                if (probed.TryGetValue(f.Name, out var known)) return known;
            string why;
            try { why = f.Probe(); }
            catch (Exception x) { why = "the game is not as it knows it (" + x.GetType().Name + ": " + x.Message + ")"; }
            lock (probed) probed[f.Name] = why;
            if (why != null) KitLog.Warning("The level feature " + f.Name + " is off: " + why.TrimEnd('.') + ". Levels load without it.");
            return why;
        }

        static string Words(LevelPhase p)
        {
            switch (p)
            {
                case LevelPhase.BeforeNodes: return "before the nodes";
                case LevelPhase.AfterNodes: return "after the nodes";
                case LevelPhase.Lighting: return "the lighting";
                case LevelPhase.AfterFadeIn: return "after the fade-in";
                case LevelPhase.Leaving: return "leaving";
                default: return "after the Hub loaded";
            }
        }

        // ------------------------------------------------------------------------------------------------ failures

        internal void Failed(Entry e, string when, Exception x)
        {
            bool first = !e.Failed;
            e.Failed = true;
            if (!first) return;
            Log.Error($"{Label}: the level feature {e.Feature.Name} failed {when} ({x.GetType().Name}: {x.Message}). The level loads without it.");
            Log.Debug(x.ToString());
        }

        void TimedOut(Entry e, LevelPhase phase, float seconds)
        {
            if (e.Failed) return;
            e.Failed = true;
            Log.Error($"{Label}: the level feature {e.Feature.Name} took more than {seconds:0.#} s {Words(phase)} and was stopped. The level loads without it.");
        }

        // ------------------------------------------------------------------------------------------------ the build

        /// <summary>
        /// Runs a build phase's steps, one feature after the other, and ends when the last is done. The caller holds the
        /// view black and yields what this yields. Never throws
        /// </summary>
        internal IEnumerator Phase(LevelPhase phase)
        {
            foreach (var e in Entries.ToArray())
                foreach (var s in e.Steps.List)
                {
                    if (s.Key != phase || e.Failed || leavingDone) continue;
                    var g = Guard(e, phase, s.Value, e.Feature.StepSeconds);
                    while (g.MoveNext()) yield return g.Current;
                }
        }

        /// <summary>starts the AfterFadeIn steps, each on its own, and does not wait for them</summary>
        internal void StartAfterFadeIn()
        {
            foreach (var e in Entries)
                foreach (var s in e.Steps.List)
                {
                    if (s.Key != LevelPhase.AfterFadeIn || e.Failed) continue;
                    try { Builder.StartCoroutine(Guard(e, LevelPhase.AfterFadeIn, s.Value, float.PositiveInfinity)); }
                    catch (Exception x) { Failed(e, Words(LevelPhase.AfterFadeIn), x); }
                }
        }

        /// <summary>one step inside the guard: nested routines run inside it, a throw or a time-out ends the feature</summary>
        IEnumerator Guard(Entry e, LevelPhase phase, Func<LevelContext, IEnumerator> step, float seconds)
        {
            IEnumerator routine;
            try { routine = step(e.Context); }
            catch (Exception x)
            {
                Failed(e, Words(phase), x);
                yield break;
            }
            if (routine == null) yield break;
            var clock = Stopwatch.StartNew();
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                if (e.Failed || leavingDone) yield break;
                if (clock.Elapsed.TotalSeconds > seconds)
                {
                    TimedOut(e, phase, seconds);
                    yield break;
                }
                bool moved;
                object cur = null;
                try
                {
                    moved = stack.Peek().MoveNext();
                    if (moved) cur = stack.Peek().Current;
                }
                catch (Exception x)
                {
                    Failed(e, Words(phase), x);
                    yield break;
                }
                if (!moved) { stack.Pop(); continue; }
                if (cur is IEnumerator inner) { stack.Push(inner); continue; }
                yield return cur;
            }
        }

        /// <summary>a coroutine a feature starts on the level (LevelContext.Start): guarded, no time limit, stopped when the player leaves</summary>
        internal void Background(Entry e, IEnumerator routine, string what)
        {
            if (routine == null || e.Failed || leavingDone) return;
            try { Builder.StartCoroutine(Guard(e, LevelPhase.AfterFadeIn, _ => routine, float.PositiveInfinity)); }
            catch (Exception x) { Failed(e, what, x); }
        }

        // ------------------------------------------------------------------------------------------------ each frame

        internal void OnUpdate(Entry e, Action a, bool physics)
        {
            if (a != null) (physics ? fixedUpdates : updates).Add(new KeyValuePair<Entry, Action>(e, a));
        }

        internal void Update() => Tick(updates, "in an update");

        internal void FixedUpdate() => Tick(fixedUpdates, "in a physics update");

        void Tick(List<KeyValuePair<Entry, Action>> list, string when)
        {
            if (leavingDone || list.Count == 0) return;
            for (int i = 0; i < list.Count; i++)
            {
                var kv = list[i];
                if (kv.Key.Failed) continue;
                try { kv.Value(); }
                catch (Exception x) { Failed(kv.Key, when, x); }
            }
        }

        // ------------------------------------------------------------------------------------------------ teardown

        internal void OnLeaving(Entry e, Action a, bool afterHubToo)
        {
            if (a != null) (afterHubToo ? afterHub : leaving).Add(new KeyValuePair<Entry, Action>(e, a));
        }

        /// <summary>
        /// The player leaves, or the build failed, while the level still stands: what features asked for with OnLeaving
        /// (the last asked first), then their Leaving steps in the reverse order. Once. Never throws
        /// </summary>
        internal void Leaving()
        {
            if (leavingDone) return;
            leavingDone = true;
            Teardown(leaving, LevelPhase.Leaving);
        }

        /// <summary>a few frames after the next scene loaded: OnAfterHub's, then the AfterHub steps in the reverse order. Once</summary>
        internal void AfterHub()
        {
            if (afterHubDone) return;
            afterHubDone = true;
            leavingDone = true;
            Teardown(afterHub, LevelPhase.AfterHub);
        }

        void Teardown(List<KeyValuePair<Entry, Action>> asked, LevelPhase phase)
        {
            for (int i = asked.Count - 1; i >= 0; i--)
            {
                var kv = asked[i];
                try { kv.Value(); }
                catch (Exception x) { Warn(kv.Key, phase, x); }
            }
            asked.Clear();
            for (int i = Entries.Count - 1; i >= 0; i--)
            {
                var e = Entries[i];
                foreach (var s in e.Steps.List)
                {
                    if (s.Key != phase) continue;
                    try
                    {
                        var stack = new Stack<IEnumerator>();
                        var r = s.Value(e.Context);
                        if (r != null) stack.Push(r);
                        int n = 0;
                        while (stack.Count > 0 && n++ < TeardownSteps)
                        {
                            if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                            if (stack.Peek().Current is IEnumerator inner) stack.Push(inner);
                        }
                    }
                    catch (Exception x) { Warn(e, phase, x); }
                }
            }
        }

        void Warn(Entry e, LevelPhase phase, Exception x)
        {
            Log.Warning($"{Label}: the level feature {e.Feature.Name} could not put everything back {Words(phase)} ({x.GetType().Name}: {x.Message}).");
            Log.Debug(x.ToString());
        }

        // ------------------------------------------------------------------------------------------------ the level

        /// <summary>the box around the enabled colliders under the level's root, or null when it has none</summary>
        internal Bounds? ColliderBounds()
        {
            Physics.SyncTransforms();
            bool any = false;
            var b = new Bounds();
            foreach (var c in Build.Root.GetComponentsInChildren<Collider>())
            {
                if (c == null || !c.enabled) continue;
                if (!any) { b = c.bounds; any = true; }
                else b.Encapsulate(c.bounds);
            }
            return any ? b : (Bounds?)null;
        }

        /// <summary>the box around the enabled renderers under the level's root, or null when it has none</summary>
        internal Bounds? RendererBounds()
        {
            bool any = false;
            var b = new Bounds();
            foreach (var r in Build.Root.GetComponentsInChildren<Renderer>())
            {
                if (r == null || !r.enabled) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return any ? b : (Bounds?)null;
        }
    }

    /// <summary>
    /// What one feature's steps work with for one level: the level, its root and nodes, its package, the black view, the
    /// level's own updates, its teardown, its log, and the typed services features offer each other.
    /// </summary>
    internal sealed class LevelContext
    {
        readonly LevelPipeline p;
        readonly LevelPipeline.Entry e;

        internal LevelContext(LevelPipeline pipeline, LevelPipeline.Entry entry)
        {
            p = pipeline;
            e = entry;
            Log = new LevelLog(pipeline, entry.Feature);
        }

        /// <summary>the feature these steps belong to</summary>
        internal LevelFeature Feature => e.Feature;

        /// <summary>the level</summary>
        internal LevelHandle Level => p.Level.Handle;

        /// <summary>what the mod (or the package) asked for</summary>
        internal LevelDefinition Definition => p.Level.Handle.Definition;

        /// <summary>the mod the level belongs to</summary>
        internal TubeMod Mod => p.Level.Mod;

        /// <summary>the build's public context, as a code level's Build routine has it</summary>
        internal LevelBuildContext Build => p.Build;

        /// <summary>the level's root: everything of the level is under it, and it goes with the scene</summary>
        internal Transform Root => p.Build.Root;

        /// <summary>the loaded base scene</summary>
        internal Scene Scene => p.Build.Scene;

        /// <summary>the player's head camera, or null</summary>
        internal Camera HeadCamera => p.Build.HeadCamera;

        /// <summary>the package's level as read (LvlLevel.Parts holds each feature's part), or null for a level built in code</summary>
        internal LvlLevel Package => p.Package;

        /// <summary>items.json beside the package's level, or null for a level built in code</summary>
        internal PkgDoc Items => p.Items;

        /// <summary>the package's files by path, once the build read them (from AfterNodes on), or null</summary>
        internal IDictionary<string, byte[]> Files => p.Files;

        /// <summary>
        /// A material of items.json by its ID, as the level's nodes have it: made once for the level and its features,
        /// tracked and destroyed with the level. From AfterNodes on. Null for a level built in code, an ID items.json
        /// lacks, or a material that could not be made
        /// </summary>
        internal Material Material(string id) => p.Assets?.Material(id);

        /// <summary>
        /// A mesh of items.json by its ID, made once for the level and its features, tracked and destroyed with the level.
        /// readable: the copy whose data can be read (a mesh collider's, a particle shape's). From AfterNodes on. Null as Material
        /// </summary>
        internal Mesh Mesh(int id, bool readable = false) => p.Assets?.Mesh(id, readable);

        /// <summary>A texture of the package by its file (as items.json names it), made once for the level and its features. From AfterNodes on. Null as Material</summary>
        internal Texture2D Texture(string file) => p.Assets?.Texture(file);

        /// <summary>the item package's folder, or null for a level built in code. A feature's own files are there: Files holds only those items.json names</summary>
        internal string PackageFolder => p.Level.Handle.Definition.PackageFolder;

        /// <summary>
        /// Starts reading the feature's own files of the package on a worker, by their paths in the package, from
        /// BeforeNodes on. Wait for them with WaitFiles in the same or a later step. A path that is not a safe path inside
        /// the package, a file that is missing, and a file above the size limits (LevelFiles) are left out, each with one
        /// warning in the feature's log when WaitFiles ends. A level built in code reads nothing, with no warning.
        /// </summary>
        internal LevelFiles.Read ReadFiles(IEnumerable<string> paths) => LevelFiles.Start(PackageFolder, paths);

        /// <summary>
        /// Waits for the files ReadFiles started, at most the given real seconds, then logs what was left out and gives
        /// the files read (an empty dictionary when the time ran out). Use it inside a step: yield return c.WaitFiles(...)
        /// </summary>
        internal IEnumerator WaitFiles(LevelFiles.Read read, float seconds, Action<Dictionary<string, byte[]>> done)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (read != null && !read.Task.IsCompleted && Time.realtimeSinceStartup < until) yield return null;
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            if (read != null)
            {
                if (!read.Task.IsCompleted) Log.Warning($"the package's files were not read in {seconds:0} s, so the feature goes on without them.");
                else
                {
                    files = read.Task.Result;
                    foreach (var w in read.Problems()) Log.Warning(w);
                }
            }
            done?.Invoke(files);
        }

        /// <summary>how many nodes the package's level built (0 for a level built in code)</summary>
        internal int NodeCount => p.Nodes.Count;

        /// <summary>the GameObject of the package's node with this index, from AfterNodes on, or null</summary>
        internal GameObject Node(int index) => index >= 0 && index < p.Nodes.Count ? p.Nodes[index] : null;

        /// <summary>the box around the level's enabled colliders, or null when it has none. Computed at each call</summary>
        internal Bounds? ColliderBounds() => p.ColliderBounds();

        /// <summary>the box around the level's enabled renderers, or null when it has none. Computed at each call</summary>
        internal Bounds? RendererBounds() => p.RendererBounds();

        /// <summary>
        /// adds a box, in world space, to where bullets fly, such as the space a moving part sweeps. Bullets fly over every
        /// collider of the level by themselves. Counts when added before the end of the Lighting phase
        /// </summary>
        internal void AddToBulletBox(Bounds box) => p.BulletBounds.Add(box);

        /// <summary>true while the view is held black and the player cannot move (the build phases)</summary>
        internal bool ViewIsBlack => p.Builder != null && p.Builder.Holding;

        /// <summary>the level's own MonoBehaviour: it lives in the level's scene and goes with it</summary>
        internal MonoBehaviour Runner => p.Builder;

        /// <summary>log lines that name the level and the feature</summary>
        internal LevelLog Log { get; }

        /// <summary>true once a step of this feature failed: its later steps and updates are skipped</summary>
        internal bool Failed => e.Failed;

        /// <summary>keeps an asset made for the level and destroys it after the Hub has loaded, as LevelBuildContext.Track</summary>
        internal T Track<T>(T asset) where T : UnityEngine.Object => p.Build.Track(asset);

        /// <summary>runs every frame while the level stands, from now on. An exception ends the feature, with one log line</summary>
        internal void OnUpdate(Action action) => p.OnUpdate(e, action, false);

        /// <summary>runs at every physics step while the level stands, from now on</summary>
        internal void OnFixedUpdate(Action action) => p.OnUpdate(e, action, true);

        /// <summary>runs when the player leaves (or the build fails) while the level still stands: put back what outlasts the scene. The last asked runs first</summary>
        internal void OnLeaving(Action action) => p.OnLeaving(e, action, false);

        /// <summary>runs a few frames after the next scene loaded, when the level is gone: free what is left. The last asked runs first</summary>
        internal void OnAfterHub(Action action) => p.OnLeaving(e, action, true);

        /// <summary>starts a coroutine on the level: guarded as a step, with no time limit, and stopped when the player leaves</summary>
        internal void Start(IEnumerator routine, string what) => p.Background(e, routine, what);

        /// <summary>offers a service to the other features of this level, such as the NavigationExclusions of the navigation feature</summary>
        internal void Provide<T>(T service) where T : class
        {
            if (service == null) p.Services.Remove(typeof(T));
            else p.Services[typeof(T)] = service;
        }

        /// <summary>the service another feature offered, or null when it did not (that feature is off, absent, or runs later)</summary>
        internal T Find<T>() where T : class => p.Services.TryGetValue(typeof(T), out var s) ? s as T : null;

        /// <summary>
        /// Waits until the game's own system is ready, at most the given seconds of real time. done gets whether it got
        /// ready. Use it inside a step: yield return c.WaitFor(...)
        /// </summary>
        internal IEnumerator WaitFor(Func<bool> ready, float seconds, Action<bool> done = null)
        {
            float until = Time.realtimeSinceStartup + seconds;
            bool ok = false;
            while (true)
            {
                try { ok = ready(); }
                catch (Exception) { ok = false; }
                if (ok || Time.realtimeSinceStartup >= until) break;
                yield return null;
            }
            done?.Invoke(ok);
        }
    }

    /// <summary>a feature's log lines: each starts with the level's name and the feature's</summary>
    internal sealed class LevelLog
    {
        readonly LevelPipeline p;
        readonly string feature;

        internal LevelLog(LevelPipeline pipeline, LevelFeature f)
        {
            p = pipeline;
            feature = f.Name;
        }

        string Line(string text) => p.Label + ": " + feature + ": " + text;

        internal void Info(string text) => p.Log.Info(Line(text));
        internal void Warning(string text) => p.Log.Warning(Line(text));
        internal void Error(string text) => p.Log.Error(Line(text));
        internal void Verbose(string text) => p.Log.Verbose(Line(text));
        internal void Debug(string text) => p.Log.Debug(Line(text));

        /// <summary>once per key for as long as the game runs</summary>
        internal void WarningOnce(string key, string text) => p.Log.WarningOnce("tubekit-level-" + feature + ":" + key, Line(text));
    }
}
