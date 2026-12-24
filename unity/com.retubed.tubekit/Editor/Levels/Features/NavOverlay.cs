// Where the game's enemies can walk in a level scene, worked out in the editor as the game works it out when the level
// loads (NavigationFeature.Game.cs): the solid colliders the level exports, the game's enemy agent (0.4 m round, 1.7 m
// high, 45 degree slopes, 0.55 m steps), a voxel of 0.1 m, and a least region of 1 square meter. Unity's own
// UnityEngine.AI.NavMeshBuilder does the work, so no package is needed.
//
// It serves two things: the overlay that TubeKit Level's Show Enemy Navigation draws in the Scene view, translucent blue,
// and the checks of the enemy spawns (is a spawn, a patrol point, on walkable ground). It is built again only when the
// level's colliders changed, so the checks stay fast. The built NavMesh is added to Unity's NavMesh only for the moment
// it takes to read its triangles, and never stays in the project.
//
// The build rasterizes surfaces, not solids, in the editor as in the game: inside a box taller than an enemy and larger
// than about 2 x 2 m it makes an island of walkable ground no enemy can reach. Such ground is "shut": a triangle is
// open only when an enemy's body standing on it (a capsule from 0.6 m, above any step it climbs, to 1.7 m) meets no
// solid collider of the level. Unity's physics treats box, sphere, capsule, and convex mesh colliders as solids, so
// the inside of each is shut. The checks use open ground only, so a spawn inside a pillar is never fine. The overlay
// draws every triangle, depth tested, so a solid object's own faces hide what lies inside it.
using System;
using System.Collections.Generic;
using TubeKit.Unity;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal sealed class NavOverlay
    {
        /// <summary>the game's enemy agent and build numbers (the Facility's, which NavigationFeature.Game.cs uses)</summary>
        internal const float AgentRadius = 0.4f, AgentHeight = 1.7f, AgentSlope = 45f, AgentClimb = 0.55f, Voxel = 0.1f, MinRegion = 1f;

        /// <summary>how far a point may be from walkable ground and still count as on it, in meters</summary>
        internal const float OnGround = 1f;

        static readonly Dictionary<int, NavOverlay> cache = new Dictionary<int, NavOverlay>();
        /// <summary>per scene: the change version (ExportCache.Version) its overlay was last made or confirmed at</summary>
        static readonly Dictionary<int, int> confirmed = new Dictionary<int, int>();
        /// <summary>scenes whose overlay a draw found older than the editor's last change, made again once changes settle</summary>
        static readonly HashSet<int> pending = new HashSet<int>();
        static Material material;

        /// <summary>an enemy's body for the open test: a capsule of this radius from Low to High above the ground</summary>
        internal const float BodyRadius = 0.2f, BodyLow = 0.6f, BodyHigh = 1.7f;

        readonly Vector3[] vertices;
        readonly int[] indices;
        readonly long signature;
        /// <summary>per triangle: true when an enemy's body fits on it (see the top of this file)</summary>
        bool[] open;
        /// <summary>per triangle: the island it belongs to (triangles that share a corner are one island)</summary>
        int[] island;
        Mesh mesh;
        Vector3[] outline;

        NavOverlay(Vector3[] v, int[] i, long sig)
        {
            vertices = v;
            indices = i;
            signature = sig;
            open = new bool[i.Length / 3];
            for (int k = 0; k < open.Length; k++) open[k] = true;
            Islands();
        }

        /// <summary>how many triangles enemies can walk on, open or shut</summary>
        internal int Triangles => indices.Length / 3;

        /// <summary>how many of them are open ground</summary>
        internal int OpenTriangles
        {
            get
            {
                int n = 0;
                foreach (bool b in open) if (b) n++;
                return n;
            }
        }

        /// <summary>marks shut each triangle where an enemy's body would stand inside a solid collider of these</summary>
        void Shut(List<Collider> solids)
        {
            var mine = new HashSet<Collider>(solids);
            for (int t = 0; t < open.Length; t++)
            {
                var c = (vertices[indices[3 * t]] + vertices[indices[3 * t + 1]] + vertices[indices[3 * t + 2]]) / 3f;
                foreach (var hit in Physics.OverlapCapsule(c + Vector3.up * (BodyLow + BodyRadius), c + Vector3.up * (BodyHigh - BodyRadius), BodyRadius, ~0, QueryTriggerInteraction.Ignore))
                    if (mine.Contains(hit)) { open[t] = false; break; }
            }
        }

        /// <summary>the islands: triangles that share a corner (within 1 mm) are one</summary>
        void Islands()
        {
            int n = open.Length;
            var parent = new int[n];
            for (int k = 0; k < n; k++) parent[k] = k;
            int Find(int x) { while (parent[x] != x) { parent[x] = parent[parent[x]]; x = parent[x]; } return x; }
            var byCorner = new Dictionary<Vector3Int, int>();
            for (int t = 0; t < n; t++)
                for (int e = 0; e < 3; e++)
                {
                    var v = vertices[indices[3 * t + e]];
                    var key = new Vector3Int(Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f));
                    if (byCorner.TryGetValue(key, out int other)) parent[Find(t)] = Find(other);
                    else byCorner[key] = t;
                }
            island = new int[n];
            for (int t = 0; t < n; t++) island[t] = Find(t);
        }

        /// <summary>the island of the walkable point nearest to p, open or shut, or -1 when there is no walkable ground</summary>
        internal int IslandAt(Vector3 p)
        {
            int t = NearestTriangle(p, false, out _, out _);
            return t < 0 ? -1 : island[t];
        }

        /// <summary>the walkable ground of a level scene, built again only when its colliders changed. Never null</summary>
        internal static NavOverlay Of(Scene scene)
        {
            int key = scene.IsValid() ? scene.handle : 0;
            long sig = Signature(scene, out var colliders);
            confirmed[key] = ExportCache.Version;
            if (cache.TryGetValue(key, out var have) && have.signature == sig) return have;
            var built = Build(scene, colliders, sig);
            if (have != null && have.mesh != null) UnityEngine.Object.DestroyImmediate(have.mesh);
            cache[key] = built;
            return built;
        }

        /// <summary>
        /// the overlay as last made, for the Scene view's drawings and the inspectors: never looks at the scene. When the
        /// editor changed since it was made, it is made again on the editor's update once the changes settle
        /// (LevelChecks.Settled), and the Scene views are drawn again. Null before the first is made
        /// </summary>
        internal static NavOverlay Recent(Scene scene)
        {
            int key = scene.IsValid() ? scene.handle : 0;
            cache.TryGetValue(key, out var have);
            if (have == null || !confirmed.TryGetValue(key, out int v) || v != ExportCache.Version) pending.Add(key);
            return have;
        }

        [InitializeOnLoadMethod]
        static void WatchPending() => EditorApplication.update += MakePending;

        /// <summary>on the editor's update: the overlays drawings asked for, made again once the changes settled</summary>
        static void MakePending()
        {
            if (pending.Count == 0 || !LevelChecks.Settled) return;
            var keys = new List<int>(pending);
            pending.Clear();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !keys.Contains(scene.handle)) continue;
                try { Of(scene); }
                catch (Exception e) { Debug.LogException(e); }
            }
            SceneView.RepaintAll();
        }

        /// <summary>true when the scene's overlay is made and nothing changed since, so a drawing asks for no new one</summary>
        internal static bool Current(Scene scene)
        {
            int key = scene.IsValid() ? scene.handle : 0;
            return cache.ContainsKey(key) && confirmed.TryGetValue(key, out int v) && v == ExportCache.Version && !pending.Contains(key);
        }

        /// <summary>for the tests and the cost measurement: makes now what the drawings asked for</summary>
        internal static void MakePendingNow()
        {
            foreach (int key in new List<int>(pending))
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (SceneManager.GetSceneAt(i).handle == key) Of(SceneManager.GetSceneAt(i));
            pending.Clear();
        }

        /// <summary>forgets every overlay built, so the next one is built again</summary>
        internal static void Forget()
        {
            foreach (var o in cache.Values) if (o.mesh != null) UnityEngine.Object.DestroyImmediate(o.mesh);
            cache.Clear();
            confirmed.Clear();
        }

        /// <summary>the colliders the game builds from: exported, solid, not under a spawn, and not on what the motion feature says moves (the game leaves those out through NavigationExclusions)</summary>
        static List<Collider> Solid(Scene scene)
        {
            var list = new List<Collider>();
            if (!scene.IsValid() || !scene.isLoaded) return list;
            foreach (var r in scene.GetRootGameObjects())
                foreach (var c in r.GetComponentsInChildren<Collider>())
                {
                    if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy || EditorOnly(c.transform)) continue;
                    if (c is MeshCollider mc && mc.sharedMesh == null) continue;
                    if (c.GetComponentInParent<TubeKitSpawn>() != null) continue;
                    if (TubeKit.Backend.MotionFeature.Moves(c.gameObject)) continue;
                    list.Add(c);
                }
            return list;
        }

        static bool EditorOnly(Transform t)
        {
            for (var p = t; p != null; p = p.parent) if (p.CompareTag("EditorOnly")) return true;
            return false;
        }

        /// <summary>a number that changes when a collider is added, removed, moved, or resized</summary>
        static long Signature(Scene scene, out List<Collider> colliders)
        {
            EditorCost.NavSignatures++;
            colliders = Solid(scene);
            unchecked
            {
                long h = 17 + colliders.Count;
                foreach (var c in colliders)
                {
                    var b = c.bounds;
                    h = h * 31 + c.GetInstanceID();
                    h = h * 31 + Mathf.RoundToInt(b.center.x * 1000f);
                    h = h * 31 + Mathf.RoundToInt(b.center.y * 1000f);
                    h = h * 31 + Mathf.RoundToInt(b.center.z * 1000f);
                    h = h * 31 + Mathf.RoundToInt(b.size.x * 1000f);
                    h = h * 31 + Mathf.RoundToInt(b.size.y * 1000f);
                    h = h * 31 + Mathf.RoundToInt(b.size.z * 1000f);
                    var r = c.transform.rotation;
                    h = h * 31 + Mathf.RoundToInt((r.x + 2f * r.y + 3f * r.z + 4f * r.w) * 10000f);
                }
                return h;
            }
        }

        static NavOverlay Build(Scene scene, List<Collider> colliders, long sig)
        {
            if (colliders.Count == 0) return new NavOverlay(new Vector3[0], new int[0], sig);
            var built = BuildMesh(scene, colliders, sig);
            built.Shut(colliders);
            return built;
        }

        static NavOverlay BuildMesh(Scene scene, List<Collider> colliders, long sig)
        {
            EditorCost.NavBuilds++;
            Physics.SyncTransforms();
            var bounds = colliders[0].bounds;
            foreach (var c in colliders) bounds.Encapsulate(c.bounds);
            bounds.Expand(2f);
            var sources = Sources(scene, colliders);
            // the game's agent, whole: never the agent types of this Unity project, which may have none
            var settings = new NavMeshBuildSettings
            {
                agentTypeID = 0, agentRadius = AgentRadius, agentHeight = AgentHeight, agentSlope = AgentSlope, agentClimb = AgentClimb,
                minRegionArea = MinRegion, overrideVoxelSize = true, voxelSize = Voxel, overrideTileSize = false, tileSize = 256,
            };
            NavMeshData data = null;
            var instance = default(NavMeshDataInstance);
            try
            {
                data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
                if (data == null) return new NavOverlay(new Vector3[0], new int[0], sig);
                // the triangles can only be read from Unity's NavMesh: added for this moment only, with what else it holds left out
                var before = NavMesh.CalculateTriangulation();
                instance = NavMesh.AddNavMeshData(data);
                var all = NavMesh.CalculateTriangulation();
                return Mine(before, all, sig);
            }
            catch (Exception e)
            {
                Debug.LogWarning("TubeKit could not work out where enemies walk: " + e.Message);
                return new NavOverlay(new Vector3[0], new int[0], sig);
            }
            finally
            {
                if (instance.valid) instance.Remove();
                if (data != null) UnityEngine.Object.DestroyImmediate(data);
            }
        }

        /// <summary>the triangles of the new data alone: those of all that were not there before</summary>
        static NavOverlay Mine(NavMeshTriangulation before, NavMeshTriangulation all, long sig)
        {
            if (before.indices == null || before.indices.Length == 0) return new NavOverlay(all.vertices, all.indices, sig);
            var old = new HashSet<Vector3>(before.vertices);
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var idx = new List<int>();
            for (int k = 0; k + 2 < all.indices.Length; k += 3)
            {
                int a = all.indices[k], b = all.indices[k + 1], c = all.indices[k + 2];
                if (old.Contains(all.vertices[a]) && old.Contains(all.vertices[b]) && old.Contains(all.vertices[c])) continue;
                foreach (int x in new[] { a, b, c })
                {
                    if (!map.TryGetValue(x, out int y)) { y = v.Count; v.Add(all.vertices[x]); map[x] = y; }
                    idx.Add(y);
                }
            }
            return new NavOverlay(v.ToArray(), idx.ToArray(), sig);
        }

        /// <summary>
        /// the sources as the game's NavMeshSurface collects them (CollectObjects.Children, physics colliders, every
        /// layer, area 0): Unity's own NavMeshBuilder.CollectSources over the scene's roots, with what the game leaves
        /// out marked out: objects whose colliders are all triggers or have an unreadable mesh (NavigationFeature.Game.cs),
        /// and what the export leaves out (EditorOnly, spawns)
        /// </summary>
        static List<NavMeshBuildSource> Sources(Scene scene, List<Collider> kept)
        {
            var keep = new HashSet<GameObject>();
            foreach (var c in kept) keep.Add(c.gameObject);
            var markups = new List<NavMeshBuildMarkup>();
            foreach (var r in scene.GetRootGameObjects())
                foreach (var c in r.GetComponentsInChildren<Collider>(true))
                    if (c != null && !keep.Contains(c.gameObject) && !markups.Exists(m => m.root == c.transform))
                        markups.Add(new NavMeshBuildMarkup { root = c.transform, ignoreFromBuild = true, applyToChildren = false });
            var sources = new List<NavMeshBuildSource>();
            foreach (var r in scene.GetRootGameObjects())
            {
                if (!r.activeInHierarchy) continue;
                var part = new List<NavMeshBuildSource>();
                NavMeshBuilder.CollectSources(r.transform, ~0, NavMeshCollectGeometry.PhysicsColliders, 0, markups, part);
                sources.AddRange(part);
            }
            // a collider the builder did not take (it ignores none the game takes): its own source, as a fallback
            if (sources.Count == 0)
                foreach (var c in kept)
                {
                    var s = Source(c);
                    if (s.HasValue) sources.Add(s.Value);
                }
            return sources;
        }

        static NavMeshBuildSource? Source(Collider c)
        {
            var t = c.transform;
            var s = new NavMeshBuildSource { area = 0, component = c };
            switch (c)
            {
                case BoxCollider b:
                    s.shape = NavMeshBuildSourceShape.Box;
                    s.transform = Matrix4x4.TRS(t.TransformPoint(b.center), t.rotation, t.lossyScale);
                    s.size = b.size;
                    return s;
                case SphereCollider sp:
                    s.shape = NavMeshBuildSourceShape.Sphere;
                    s.transform = Matrix4x4.TRS(t.TransformPoint(sp.center), t.rotation, t.lossyScale);
                    s.size = Vector3.one * sp.radius * 2f;
                    return s;
                case CapsuleCollider cp:
                    s.shape = NavMeshBuildSourceShape.Capsule;
                    var rot = t.rotation * (cp.direction == 0 ? Quaternion.Euler(0f, 0f, 90f) : cp.direction == 2 ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity);
                    s.transform = Matrix4x4.TRS(t.TransformPoint(cp.center), rot, t.lossyScale);
                    s.size = new Vector3(cp.radius * 2f, cp.height, cp.radius * 2f);
                    return s;
                case MeshCollider m when m.sharedMesh != null && m.sharedMesh.isReadable:
                    s.shape = NavMeshBuildSourceShape.Mesh;
                    s.sourceObject = m.sharedMesh;
                    s.transform = t.localToWorldMatrix;
                    return s;
                default:
                    return null;
            }
        }

        /// <summary>the point of open ground nearest to a point, and its distance. False when there is no open ground at all</summary>
        internal bool Nearest(Vector3 p, out Vector3 nearest, out float distance) => NearestTriangle(p, true, out nearest, out distance) >= 0;

        /// <summary>the same over every triangle the build made, open or shut (an island inside a solid object too)</summary>
        internal bool NearestAny(Vector3 p, out Vector3 nearest, out float distance) => NearestTriangle(p, false, out nearest, out distance) >= 0;

        int NearestTriangle(Vector3 p, bool openOnly, out Vector3 nearest, out float distance)
        {
            nearest = p;
            distance = float.MaxValue;
            int best = -1;
            for (int t = 0; 3 * t + 2 < indices.Length; t++)
            {
                if (openOnly && !open[t]) continue;
                var q = Closest(p, vertices[indices[3 * t]], vertices[indices[3 * t + 1]], vertices[indices[3 * t + 2]]);
                float d = (q - p).sqrMagnitude;
                if (d < distance) { distance = d; nearest = q; best = t; }
            }
            if (best < 0) return -1;
            distance = Mathf.Sqrt(distance);
            return best;
        }

        /// <summary>
        /// true when open ground, where an enemy can stand, is within OnGround of the point. Looks only at the triangles
        /// near the point (a grid of them, made at the first call), so a drawing may ask it for every spawn
        /// </summary>
        internal bool Walkable(Vector3 p)
        {
            if (grid == null) MakeGrid();
            int x0 = Cell(p.x - OnGround), x1 = Cell(p.x + OnGround), z0 = Cell(p.z - OnGround), z1 = Cell(p.z + OnGround);
            float best = OnGround * OnGround;
            for (int x = x0; x <= x1; x++)
                for (int z = z0; z <= z1; z++)
                {
                    if (!grid.TryGetValue(((long)x << 32) ^ (uint)z, out var list)) continue;
                    foreach (int t in list)
                    {
                        if (!open[t]) continue;
                        var q = Closest(p, vertices[indices[3 * t]], vertices[indices[3 * t + 1]], vertices[indices[3 * t + 2]]);
                        if ((q - p).sqrMagnitude <= best) return true;
                    }
                }
            return false;
        }

        /// <summary>the grid's cell size, in meters</summary>
        const float GridCell = 4f;
        Dictionary<long, List<int>> grid;

        static int Cell(float v) => Mathf.FloorToInt(v / GridCell);

        void MakeGrid()
        {
            grid = new Dictionary<long, List<int>>();
            for (int t = 0; 3 * t + 2 < indices.Length; t++)
            {
                Vector3 a = vertices[indices[3 * t]], b = vertices[indices[3 * t + 1]], c = vertices[indices[3 * t + 2]];
                int x0 = Cell(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), x1 = Cell(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                int z0 = Cell(Mathf.Min(a.z, Mathf.Min(b.z, c.z))), z1 = Cell(Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
                for (int x = x0; x <= x1; x++)
                    for (int z = z0; z <= z1; z++)
                    {
                        long key = ((long)x << 32) ^ (uint)z;
                        if (!grid.TryGetValue(key, out var list)) grid[key] = list = new List<int>();
                        list.Add(t);
                    }
            }
        }

        /// <summary>the point of a triangle nearest to p (Ericson, Real-Time Collision Detection, 5.1.5)</summary>
        static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            float denom = 1f / (va + vb + vc);
            float v = vb * denom, w = vc * denom;
            return a + ab * v + ac * w;
        }

        // ------------------------------------------------------------------------------------------ the overlay
        /// <summary>whether the Scene view shows where enemies walk in this scene (for this editor session)</summary>
        internal static bool Shown(Scene scene) => scene.IsValid() && SessionState.GetBool("TubeKit.ShowEnemyNavigation." + scene.path, false);

        internal static void Show(Scene scene, bool on)
        {
            if (!scene.IsValid()) return;
            SessionState.SetBool("TubeKit.ShowEnemyNavigation." + scene.path, on);
            SceneView.duringSceneGui -= Draw;
            if (on || AnyShown()) SceneView.duringSceneGui += Draw;
            SceneView.RepaintAll();
        }

        static bool AnyShown()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) if (Shown(SceneManager.GetSceneAt(i))) return true;
            return false;
        }

        [InitializeOnLoadMethod]
        static void AfterReload()
        {
            EditorApplication.delayCall += () => { if (AnyShown()) SceneView.duringSceneGui += Draw; };
        }

        static void Draw(SceneView view)
        {
            if (Event.current.type != EventType.Repaint) return;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !Shown(scene)) continue;
                var level = SceneCache.Level(scene);
                if (level == null || !level.enemyNavigation) continue;
                Recent(scene)?.DrawNow();
            }
        }

        /// <summary>draws the walkable ground, translucent blue, a little above itself so it shows over the floor</summary>
        internal void DrawNow()
        {
            if (indices.Length == 0) return;
            if (mesh == null)
            {
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, name = "TubeKit enemy navigation" };
                mesh.vertices = vertices;
                mesh.triangles = indices;
                mesh.RecalculateNormals();
            }
            if (material == null)
            {
                material = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Off);
                material.SetInt("_ZWrite", 0);
                // depth tested: a solid object's own faces hide the island the build makes inside it
                material.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.LessEqual);
                material.SetColor("_Color", new Color(0.2f, 0.55f, 1f, 0.35f));
            }
            material.SetPass(0);
            Graphics.DrawMeshNow(mesh, Matrix4x4.Translate(Vector3.up * 0.03f));
            Handles.color = new Color(0.35f, 0.7f, 1f, 0.55f);
            Handles.zTest = UnityEngine.Rendering.CompareFunction.LessEqual;
            if (outline == null) outline = Outline();
            if (outline.Length > 0) Handles.DrawLines(outline);
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
        }

        /// <summary>the edges that belong to one triangle only: the border of the walkable ground</summary>
        Vector3[] Outline()
        {
            var seg = new List<Vector3>();
            var edges = new Dictionary<long, int>();
            for (int k = 0; k + 2 < indices.Length; k += 3)
                for (int e = 0; e < 3; e++)
                {
                    int a = indices[k + e], b = indices[k + (e + 1) % 3];
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    edges[key] = edges.TryGetValue(key, out int n) ? n + 1 : 1;
                }
            foreach (var kv in edges)
            {
                if (kv.Value != 1) continue;
                seg.Add(vertices[(int)(kv.Key >> 32)] + Vector3.up * 0.04f);
                seg.Add(vertices[(int)(kv.Key & 0xffffffff)] + Vector3.up * 0.04f);
            }
            return seg.ToArray();
        }
    }
}
