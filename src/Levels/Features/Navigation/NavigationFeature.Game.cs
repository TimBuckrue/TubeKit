// The game's part of the level feature "navigation" (NavigationFeature.cs reads the field): after the level's nodes, while
// the view is black, a NavMeshSurface on the level's root builds where enemies walk from the colliders under the root,
// with the numbers the game's Facility uses. The game's own enemies (Sosigs) and the VendO's Sosig spawner use it.
//
// The NavMesh lives only as the surface's data: the surface goes with the level's root, and its data with it. Nothing
// adds a NavMesh instance of its own (NavMesh.AddNavMeshData): such an instance outlived the level in the probe and
// merged into the Hub's NavMesh, where the Hub's people walk.
//
// The build is the async one, waited for inside the black view for at most BuildSeconds. When the async build cannot
// start, the build runs at once instead. When it is not done in time, the level opens and the build finishes on its own.
// A collider that is a trigger only, or a mesh collider whose mesh cannot be read, is left out, and so is every object
// another feature names through NavigationExclusions (a moving part, for one), so enemies never walk where a door stands.
//
// Unity.AI.Navigation is a package the game ships: every use of it is in NavigationGame, each method its own, never
// inlined, and Probe touches its types, so a game build without it turns this feature off with one log line.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace TubeKit.Backend
{
    internal sealed partial class NavigationFeature
    {
        /// <summary>the longest the async build holds the view black, in seconds. Then the level opens and the build goes on</summary>
        internal const float BuildSeconds = 10f;

        internal override float StepSeconds => BuildSeconds + 5f;

        internal override void Define(LvlLevel level, LevelDefinition definition) => definition.Navigation = IsOn(level);

        internal override string Probe() => NavigationGame.Probe();

        internal override void Steps(LevelSteps s)
        {
            // offered before the nodes, so a feature can name its objects in its AfterNodes step, with an Order below 200
            s.Add(LevelPhase.BeforeNodes, c =>
            {
                if (c.Definition.Navigation) c.Provide(new NavigationExclusions());
            });
            s.Add(LevelPhase.AfterNodes, Build);
            s.Add(LevelPhase.Leaving, c =>
            {
                var state = c.Find<NavigationState>();
                if (state != null) NavigationGame.Remove(state.Surface, state.Build, state.Data);
            });
        }

        static IEnumerator Build(LevelContext c)
        {
            if (!c.Definition.Navigation)
            {
                c.Log.Verbose("off for this level");
                yield break;
            }
            var clock = Stopwatch.StartNew();
            var state = new NavigationState();
            c.Provide(state);
            var leftOut = new List<string>();
            var ex = c.Find<NavigationExclusions>();
            NavigationGame.LeaveOut(c.Root, ex != null ? ex.Objects : null, leftOut);
            state.Surface = NavigationGame.AddSurface(c.Root.gameObject);
            string why = null;
            try { state.Build = NavigationGame.StartBuild(state.Surface, out state.Data); }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            if (state.Data != null) c.Track(state.Data);
            if (state.Build == null)
            {
                c.Log.Verbose("the async build did not start" + (why != null ? " (" + why + ")" : "") + ", so it is built at once");
                NavigationGame.BuildNow(state.Surface);
            }
            else
            {
                float until = Time.realtimeSinceStartup + BuildSeconds;
                while (!state.Build.isDone && Time.realtimeSinceStartup < until) yield return null;
                if (!state.Build.isDone)
                {
                    c.Log.Warning($"the enemies' navigation was not built in {BuildSeconds:0} s, so the level opens and it is finished meanwhile. Enemies stand still until then.");
                    yield break;
                }
            }
            c.Log.Verbose($"{NavigationGame.Triangles()} triangles in {clock.ElapsedMilliseconds} ms"
                          + (leftOut.Count > 0 ? ", left out: " + string.Join(", ", leftOut.ToArray()) : ""));
        }
    }

    /// <summary>
    /// The navigation feature's service to the other features of a level: objects that are left out of where enemies walk,
    /// such as a moving part. Name them in an AfterNodes step with an Order below the navigation's (200).
    /// </summary>
    internal sealed class NavigationExclusions
    {
        readonly List<GameObject> objects = new List<GameObject>();

        /// <summary>leaves the object and everything under it out of the enemies' navigation</summary>
        internal void LeaveOut(GameObject go)
        {
            if (go != null && !objects.Contains(go)) objects.Add(go);
        }

        internal IReadOnlyList<GameObject> Objects => objects;
    }

    /// <summary>one level's navigation, as built: the surface (a NavMeshSurface), the async build, and its data</summary>
    internal sealed class NavigationState
    {
        internal Behaviour Surface;
        internal AsyncOperation Build;
        internal UnityEngine.Object Data;
    }

    /// <summary>every use of Unity.AI.Navigation, each in a method of its own</summary>
    internal static class NavigationGame
    {
        /// <summary>the agent type of the game's enemies, "Humanoid"</summary>
        internal const int AgentType = 0;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            if (typeof(NavMeshSurface) == null || typeof(NavMeshModifier) == null) return "Unity.AI.Navigation is missing";
            if (NavMesh.GetSettingsByID(AgentType).agentTypeID != AgentType) return "the game has no agent type " + AgentType + " for its enemies";
            return null;
        }

        /// <summary>
        /// leaves out of the build what enemies must not walk on: the named objects with what is under them, and objects
        /// whose colliders are all triggers or have a mesh collider that cannot be read. Their names go into leftOut
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void LeaveOut(Transform root, IReadOnlyList<GameObject> named, List<string> leftOut)
        {
            if (named != null)
                foreach (var go in named)
                {
                    if (go == null) continue;
                    var m = go.AddComponent<NavMeshModifier>();
                    m.ignoreFromBuild = true;
                    m.applyToChildren = true;
                    leftOut.Add(go.name);
                }
            var seen = new HashSet<GameObject>();
            foreach (var col in root.GetComponentsInChildren<Collider>(true))
            {
                var go = col.gameObject;
                if (!seen.Add(go) || go.GetComponent<NavMeshModifier>() != null) continue;
                bool solid = false, unreadable = false;
                foreach (var c in go.GetComponents<Collider>())
                {
                    if (!c.isTrigger) solid = true;
                    if (c is MeshCollider mc && mc.sharedMesh != null && !mc.sharedMesh.isReadable) unreadable = true;
                }
                if (solid && !unreadable) continue;
                var m = go.AddComponent<NavMeshModifier>();
                m.ignoreFromBuild = true;
                m.applyToChildren = false;
                leftOut.Add(go.name + (unreadable ? " (its mesh cannot be read)" : " (a trigger)"));
            }
        }

        /// <summary>a NavMeshSurface on the level's root with the Facility's numbers: the root's children, their physics colliders, every layer</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Behaviour AddSurface(GameObject root)
        {
            var s = root.AddComponent<NavMeshSurface>();
            s.agentTypeID = AgentType;
            s.collectObjects = CollectObjects.Children;
            s.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            s.layerMask = ~0;
            s.defaultArea = 0;
            s.overrideVoxelSize = true;
            s.voxelSize = 0.1f;
            s.minRegionArea = 1f;
            s.ignoreNavMeshAgent = true;
            s.ignoreNavMeshObstacle = true;
            s.buildHeightMesh = false;
            return s;
        }

        /// <summary>starts the async build into new data the surface owns. Null when it did not start</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static AsyncOperation StartBuild(Behaviour surface, out UnityEngine.Object data)
        {
            var s = (NavMeshSurface)surface;
            var d = new NavMeshData(s.agentTypeID) { name = "TubeKit level navigation" };
            data = d;
            s.navMeshData = d;
            s.AddData();
            return s.UpdateNavMesh(d);
        }

        /// <summary>builds at once, in this frame</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void BuildNow(Behaviour surface) => ((NavMeshSurface)surface).BuildNavMesh();

        /// <summary>the triangles of every NavMesh the scenes have now</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int Triangles() => NavMesh.CalculateTriangulation().indices.Length / 3;

        /// <summary>the level goes: a build still under way is stopped, and the surface's data leaves the NavMesh</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Remove(Behaviour surface, AsyncOperation build, UnityEngine.Object data)
        {
            if (build != null && !build.isDone && data is NavMeshData d && d != null) NavMeshBuilder.Cancel(d);
            if (surface is NavMeshSurface s && s != null) s.RemoveData();
        }
    }
}
