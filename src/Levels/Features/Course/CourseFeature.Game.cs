// The game's part of the level feature "course" (CourseFeature.cs reads the field): what a course's build does on its
// stage of the Dynamic Shooting scene (LevelBuilder.BeginAt, from CourseSystem.Game.cs when the player starts it).
//
//   BeforeNodes  asks the lighting feature to keep the scene's own light probes and lightmaps (LightingOptions), adds the
//                stage's box to where bullets fly (no hit counts outside it), and copies the game's smallest course as
//                the shell, emptied, its root at the course's start. The spawns of the kind "courseTarget" are placed
//                into it after the nodes (CourseTargetKind.Game.cs)
//   AfterNodes   the stop buttons, the areas with their fault lines, the bay in the manager's list, and the shell awake
//   Lighting     the ambient lattice: when the level has no light probes of its own, 200 of the game's probes (one load
//                of its probe scene) stand in a lattice over the stage with the level's ambient light, so hands, guns,
//                and steel are never black up there (the scene's own probes give black at the stage). A fog of
//                nothing over the stage when the level has none, so the hall's fog stays in the hall. Then the switch:
//                the sky, the ambient light, the reflections, the sun, and the head camera's background are the level's
//                while the head is on the stage and the scene's elsewhere, checked each frame. The fall watch puts a
//                player who falls off the stage back at the start, and fails a run that was on
//   Leaving      the scene's settings and lights back, the bay out of the list, and the lattice's probe scene unloaded
//
// The game's own runner then runs the course: setup (CourseShell.Setup puts the level's moving parts back and places
// its staged items again), the start (the signal "run started", the animated targets that start with the run), and
// the end (the signal "run ended", the run on the board).
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace TubeKit.Backend
{
    internal sealed partial class CourseFeature
    {
        /// <summary>the stage's box in the level's own space</summary>
        internal static Bounds StageBounds() =>
            new Bounds(new Vector3(0f, (StageBottom + StageTop) * 0.5f, 0f), new Vector3(StageHalfWidth * 2f, StageTop - StageBottom, StageHalfWidth * 2f));

        /// <summary>how far below the stage's lowest collider the fall watch brings the player back, in meters</summary>
        internal const float FallMargin = 5f;

        internal override float StepSeconds => 20f;

        internal override void Define(LvlLevel level, LevelDefinition definition)
        {
            if (Of(level) == null) return;
            // a course is built on its stage, never as a sandbox level: no Hub panel, no navigation, no pause menu button
            definition.ListedInHub = false;
            definition.Navigation = false;
            definition.ReturnToHubButton = false;
            CourseSystem.Register(level, definition);
        }

        internal override void Steps(LevelSteps s)
        {
            s.Add(LevelPhase.BeforeNodes, Prepare);
            s.Add(LevelPhase.AfterNodes, Finish);
            s.Add(LevelPhase.Lighting, Light);
            s.Add(LevelPhase.Leaving, Leave);
        }

        static Vector3 V3(float[] a) => new Vector3(a[0], a[1], a[2]);

        static void Prepare(LevelContext c)
        {
            var part = Of(c.Package);
            if (part == null) return;
            var run = c.Build.Builder != null && c.Build.Builder.Stage != null ? c.Build.Builder.Stage.Owner as CourseRun : null;
            if (run == null)
            {
                c.Log.Warning("a course is built only on its stage, when the player starts it in the course picker of Dynamic Shooting.");
                return;
            }
            var box = StageBounds();
            var reach = box;
            reach.Expand(new Vector3(40f, 30f, 40f));
            c.Provide(new LightingOptions { AppendProbesOnly = true, NonDirectionalOnly = true, EnvironmentBox = new Bounds(c.Root.TransformPoint(reach.center), reach.size) });
            c.AddToBulletBox(new Bounds(c.Root.TransformPoint(box.center), box.size));
            var shell = new CourseShell { Course = run.Course, Run = run, C = c };
            run.Shell = shell;
            shell.Motion = c.Find<LevelMotion>();
            shell.ScenesBefore = LoadedScenes();
            shell.SceneState = CourseRenderState.Take(c.HeadCamera);
            var holder = new GameObject("TubeKit course shell");
            holder.SetActive(false);
            holder.transform.SetParent(c.Root, false);
            shell.Holder = holder;
            var start = c.Root.TransformPoint(V3(part.Start.Pos));
            var facing = c.Root.rotation * Quaternion.Euler(0f, part.Start.Yaw, 0f);
            CourseGame.MakeShell(shell, run.Scene.Templates, holder.transform, start, facing, run.Scene.DefinitionOf(run.Course), run.Course.Bay);
            c.Provide(shell);
            c.Log.Verbose($"the shell stands at {start}, facing {part.Start.Yaw:0.#} degrees");
        }

        static void Finish(LevelContext c)
        {
            var shell = c.Find<CourseShell>();
            var part = Of(c.Package);
            if (shell == null || part == null) return;
            var stops = new List<Pose>();
            foreach (var p in part.Stops) stops.Add(new Pose(c.Root.TransformPoint(V3(p.Pos)), c.Root.rotation * Quaternion.Euler(0f, p.Yaw, 0f)));
            var areas = new List<KeyValuePair<Pose, Vector3>>();
            foreach (var a in part.Areas)
                areas.Add(new KeyValuePair<Pose, Vector3>(new Pose(c.Root.TransformPoint(V3(a.Pos)), c.Root.rotation * Quaternion.Euler(0f, a.Yaw, 0f)), V3(a.Size)));
            CourseGame.Finish(shell, shell.Run.Scene.Templates, stops, areas);
            // the signals that start animated targets, heard through the level's signals when the motion feature is on
            if (shell.Motion != null)
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var t in shell.Animated) if (t.On != null && names.Add(t.On)) shell.Motion.Listen(t.On, shell.Fire);
            }
            shell.Holder.SetActive(true);
            CourseShell.Register(shell);
            c.Log.Verbose($"{shell.Placed} target(s) on the course, {stops.Count} stop button(s), {areas.Count} area(s)");
        }

        static IEnumerator Light(LevelContext c)
        {
            var shell = c.Find<CourseShell>();
            if (shell == null) yield break;
            yield return Lattice(c, shell);
            if (c.Package.FogColor == null)
            {
                // the hall's fog stays in the hall: a fog of nothing over the stage, above the hall's own
                try { LevelGame.AddFog(c.Root, Color.black, 0f, StageBounds()); }
                catch (Exception e) { c.Log.Warning($"the stage's fog could not be set, so the hall's fog shows on it ({e.GetType().Name}: {e.Message})."); }
            }
            shell.LevelState = CourseRenderState.Take(c.HeadCamera);
            foreach (var l in c.Root.GetComponentsInChildren<Light>(true))
                if (l != null && l.type == LightType.Directional && l.enabled) shell.LevelSuns.Add(l);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l != null && l.type == LightType.Directional && l.enabled && l.gameObject.activeInHierarchy && !l.transform.IsChildOf(c.Root)) shell.SceneSuns.Add(l);
            var cb = c.ColliderBounds();
            shell.LowestY = cb.HasValue ? cb.Value.min.y : c.Root.position.y;
            shell.Switch(false, true);
            c.OnUpdate(shell.Tick);
            c.OnFixedUpdate(shell.Follow);
            shell.Ready = true;
        }

        /// <summary>the light probes of a stage without its own: one load of the game's probe scene, 200 probes in a lattice with the level's ambient light</summary>
        static IEnumerator Lattice(LevelContext c, CourseShell shell)
        {
            if (LightingFeature.Of(c.Package).Probes != null)
            {
                c.Log.Verbose("the level's own light probes light the stage");
                yield break;
            }
            var area = StageArea(c);
            object def = null;
            string why = null;
            try { def = LightingGame.ProbeSceneDef(); } catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            if (def == null)
            {
                c.Log.Warning($"the game's probe scene is missing ({why ?? LightingFeature.ProbeSceneId}), so hands and items on the stage take the scene's light.");
                yield break;
            }
            var scenes = new LightingProbeScenes();
            shell.Lattice = scenes;
            var before = LoadedScenes();
            Func<bool> ready = null;
            Func<AsyncOperation> result = null;
            try { LightingGame.StartLoad(def, out ready, out result); scenes.Def = def; }
            catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
            float until = Time.realtimeSinceStartup + LightingFeature.ProbeLoadSeconds;
            while (why == null && !ready() && Time.realtimeSinceStartup < until) yield return null;
            AsyncOperation op = null;
            if (why == null && !ready()) why = "it did not load in " + LightingFeature.ProbeLoadSeconds + " s";
            if (why == null)
            {
                try { op = result(); } catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
                if (op == null && why == null) why = "no load was started";
            }
            if (op != null)
            {
                op.allowSceneActivation = true;
                while (!op.isDone && Time.realtimeSinceStartup < until) yield return null;
            }
            Scene added = default;
            if (why == null)
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var s = SceneManager.GetSceneAt(i);
                    if (!before.Contains(s) && s.isLoaded) { added = s; scenes.Loaded.Add(s); break; }
                }
            var inst = added.IsValid() ? LightProbes.GetInstantiatedLightProbesForScene(added) : null;
            if (why == null && (inst == null || inst.count == 0)) why = "it has no light probes";
            if (why != null)
            {
                c.Log.Warning($"the game's probe scene could not be loaded ({why}), so hands and items on the stage take the scene's light.");
                yield break;
            }
            var positions = LatticePoints(area, inst.count);
            inst.SetPositionsSelf(positions, true);
            LightProbes.Tetrahedralize();
            var all = LightmapSettings.lightProbes;
            var at = all.positions;
            var sh = all.bakedProbes;
            var mine = new HashSet<Vector3>(positions);
            var ambient = RenderSettings.ambientProbe;
            int set = 0;
            for (int i = 0; i < at.Length; i++)
                if (mine.Contains(at[i])) { sh[i] = ambient; set++; }
            all.bakedProbes = sh;
            shell.LatticeProbes = set;
            c.Log.Verbose($"the ambient lattice: {set} probes over {area.size} around {area.center}, {at.Length} in the scene");
        }

        /// <summary>the space the lattice covers: the level's renderers and colliders on the stage, a meter round</summary>
        static Bounds StageArea(LevelContext c)
        {
            var stage = StageBounds();
            var world = new Bounds(c.Root.TransformPoint(stage.center), stage.size);
            var r = c.RendererBounds();
            var k = c.ColliderBounds();
            Bounds b;
            if (r == null && k == null) b = new Bounds(c.Root.position + Vector3.up * 2f, new Vector3(20f, 6f, 20f));
            else
            {
                b = r ?? k.Value;
                if (r != null && k != null) b.Encapsulate(k.Value);
            }
            b.Expand(2f);
            var min = Vector3.Max(b.min, world.min);
            var max = Vector3.Min(b.max, world.max);
            if (max.y - min.y < 3f) max.y = min.y + 3f;
            var o = new Bounds();
            o.SetMinMax(min, max);
            return o;
        }

        /// <summary>count points in a lattice over the box: two layers, the rest of them on a third in between</summary>
        internal static Vector3[] LatticePoints(Bounds b, int count)
        {
            var p = new Vector3[count];
            int side = Math.Max(1, (int)Math.Floor(Math.Sqrt(count / 2.0)));
            int n = 0;
            for (int y = 0; y < 2; y++)
                for (int x = 0; x < side; x++)
                    for (int z = 0; z < side && n < count; z++)
                        p[n++] = Grid(b, x, z, side, y == 0 ? 0f : 1f);
            // what does not fit the two layers stands on a middle layer, each at its own place
            int k = 0;
            while (n < count)
            {
                int x = k % side, z = (k / side) % side, layer = k / (side * side);
                p[n++] = Grid(b, x, z, side, 0.5f) + new Vector3(0f, 0.01f * layer, 0f);
                k++;
            }
            return p;
        }

        static Vector3 Grid(Bounds b, int x, int z, int side, float y)
        {
            float fx = side > 1 ? x / (float)(side - 1) : 0.5f, fz = side > 1 ? z / (float)(side - 1) : 0.5f;
            return new Vector3(Mathf.Lerp(b.min.x, b.max.x, fx), Mathf.Lerp(b.min.y, b.max.y, y), Mathf.Lerp(b.min.z, b.max.z, fz));
        }

        static HashSet<Scene> LoadedScenes()
        {
            var set = new HashSet<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) set.Add(SceneManager.GetSceneAt(i));
            return set;
        }

        static void Leave(LevelContext c)
        {
            var shell = c.Find<CourseShell>();
            if (shell == null) return;
            shell.Leaving = true;
            shell.Switch(false, true);
            try { CourseGame.RemoveBay(shell.Bay); } catch (Exception e) { c.Log.Warning("the course's bay could not be taken out of the game's list: " + e.Message); }
            CourseShell.Unregister(shell);
            // the probe scenes go. When the scene stays (another mod course starts), its light probes are made whole again
            // once they are gone: the lattice's and the level's own (the lighting feature unloads those)
            bool stays = shell.Run != null && shell.Run.TornDown;
            if (shell.Lattice != null) shell.Lattice.Unload();
            if (stays && shell.ScenesBefore != null) Host.Run(Retetrahedralize(shell.ScenesBefore));
        }

        /// <summary>once every scene loaded for the stage is gone (at most 10 s), the scene's light probes are made whole again</summary>
        static IEnumerator Retetrahedralize(HashSet<Scene> before)
        {
            float until = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < until)
            {
                bool extra = false;
                for (int i = 0; i < SceneManager.sceneCount; i++)
                    if (!before.Contains(SceneManager.GetSceneAt(i))) { extra = true; break; }
                if (!extra) break;
                yield return null;
            }
            yield return null;
            try { LightProbes.Tetrahedralize(); } catch (Exception e) { KitLog.Debug("courses: the light probes after a stage: " + e.Message); }
        }
    }

    /// <summary>a paper target that rides a moving part: it stays under the shell, where the game's runner finds it, and follows the part's node</summary>
    internal sealed class CourseRider
    {
        internal readonly Transform Target, Node;
        readonly Vector3 pos;
        readonly Quaternion rot;

        internal CourseRider(Transform target, Transform node)
        {
            Target = target;
            Node = node;
            pos = node.InverseTransformPoint(target.position);
            rot = Quaternion.Inverse(node.rotation) * target.rotation;
        }

        internal void Follow()
        {
            if (Target == null || Node == null) return;
            Target.SetPositionAndRotation(Node.TransformPoint(pos), Node.rotation * rot);
        }
    }

    /// <summary>an animated target of a course: its motion, and the signal that starts it (null: the run's start)</summary>
    internal sealed class CourseAnimated
    {
        internal GameObject Target;
        internal string Motion, On;
        internal int Started;
    }

    /// <summary>
    /// A course's shell on its stage: the copy of the game's course and what hangs on it, the level's signals, the switch
    /// between the stage's look and the hall's, and the fall watch. One per build
    /// </summary>
    internal sealed class CourseShell
    {
        static readonly List<CourseShell> live = new List<CourseShell>();

        internal CourseEntry Course;
        internal CourseRun Run;
        internal LevelContext C;
        internal LevelMotion Motion;
        internal GameObject Holder, Root, StopTemplate, AreaTemplate, StartPanel;
        internal Object Challenge, Bay;
        internal Transform Spawn, Targets, Boundaries;
        internal readonly List<GameObject> Stops = new List<GameObject>(), Areas = new List<GameObject>();
        internal readonly List<CourseAnimated> Animated = new List<CourseAnimated>();
        internal readonly List<CourseRider> Riders = new List<CourseRider>();
        internal readonly List<Light> LevelSuns = new List<Light>(), SceneSuns = new List<Light>();
        internal CourseRenderState SceneState, LevelState;
        internal LightingProbeScenes Lattice;
        internal HashSet<Scene> ScenesBefore;
        internal bool Ready, Leaving, OnStage;
        internal float LowestY;
        float fallAt = -1f;

        // what the self-test reads
        internal int Placed, Setups, RunsStarted, RunsEnded, LatticeProbes, Falls;
        internal CourseBoard.Run LastRun;
        internal readonly List<string> Signals = new List<string>();

        /// <summary>the shell of the course the player stands on or last started, or null</summary>
        internal static CourseShell Current
        {
            get { lock (live) return live.Count > 0 ? live[live.Count - 1] : null; }
        }

        internal static void Register(CourseShell s) { lock (live) if (!live.Contains(s)) live.Add(s); }
        internal static void Unregister(CourseShell s) { lock (live) live.Remove(s); }

        /// <summary>the shell of a game course object (PracticalShootingChallenge), or null for the game's own</summary>
        internal static CourseShell Of(Object course)
        {
            if (course == null) return null;
            lock (live) foreach (var s in live) if (ReferenceEquals(s.Challenge, course)) return s;
            return null;
        }

        /// <summary>the game set the course up for a run (each start, and after a restart): the level's parts back, its staged items placed again</summary>
        internal void Setup()
        {
            Setups++;
            if (Motion != null) Motion.ResetAll();
            foreach (var a in Animated) a.Started = 0;
            var spawns = C.Find<SpawnRun>();
            if (spawns == null) return;
            // a course's items are per run: the game's setup took away every gun, magazine, and attachment of the scene
            foreach (var st in spawns.States)
            {
                if (!(st.Spawn.Kind is ItemSpawnKind)) continue;
                foreach (var o in st.Objects) if (o != null) Object.Destroy(o);
                st.Objects.Clear();
                C.Start(st.Spawn.Kind.Place(spawns, st), "placing " + st.Spawn.Path + " for the run");
            }
        }

        /// <summary>the run started (the start panel's drop): the animated targets that start with it, and the signal "run started"</summary>
        internal void RunStarted()
        {
            RunsStarted++;
            foreach (var a in Animated)
                if (a.On == null) Start(a);
            Signal(CourseFeature.RunStarted);
        }

        void Start(CourseAnimated a)
        {
            a.Started++;
            CourseGame.Trigger(a.Target, a.Motion);
        }

        /// <summary>sends a signal of the course: through the level's signals when the motion feature is on (it arrives the next frame), else to the animated targets at once</summary>
        internal void Signal(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            Signals.Add(name);
            if (Motion != null) Motion.Send(name, "course");
            else Fire(name);
        }

        /// <summary>a signal arrived: the animated targets waiting for it start</summary>
        internal void Fire(string name)
        {
            foreach (var a in Animated)
                if (a.On != null && string.Equals(a.On, name, StringComparison.OrdinalIgnoreCase)) Start(a);
        }

        /// <summary>each frame: the look of where the head is, and the fall watch</summary>
        internal void Tick()
        {
            if (Leaving) return;
            var head = CourseGame.Head();
            if (head == null) return;
            var box = CourseFeature.StageBounds();
            var local = C.Root.InverseTransformPoint(head.position);
            box.Expand(new Vector3(40f, 30f, 40f));
            bool on = box.Contains(local);
            if (on != OnStage) Switch(on, false);
            Watch(head);
            Follow();
        }

        /// <summary>the paper that rides moving parts follows them: each frame, and each physics step, after the motion feature moved them</summary>
        internal void Follow()
        {
            if (Leaving) return;
            foreach (var r in Riders) r.Follow();
        }

        /// <summary>the stage's look (on) or the hall's, the settings and the suns</summary>
        internal void Switch(bool on, bool force)
        {
            if (!force && on == OnStage) return;
            OnStage = on;
            var head = C.HeadCamera;
            (on ? LevelState : SceneState)?.Apply(head);
            foreach (var l in LevelSuns) if (l != null) l.enabled = on;
            foreach (var l in SceneSuns) if (l != null) l.enabled = !on;
        }

        /// <summary>a player below the stage's lowest collider by FallMargin is put back at the start, and a run that was on fails</summary>
        void Watch(Transform head)
        {
            Vector3? feet = null;
            try { feet = LevelGame.PlayerPosition(); } catch (Exception) { }
            if (feet == null) return;
            float y = feet.Value.y;
            if (y > LowestY - CourseFeature.FallMargin || y < CourseSystem.StageOrigin.y - 100f) return;
            if (fallAt >= 0f && Time.unscaledTime - fallAt < 1f) return;
            fallAt = Time.unscaledTime;
            Falls++;
            bool running = CourseGame.Running(Challenge);
            Course.Mod.Log.Info($"{Course.Name}: the player fell off the stage{(running ? ", so the run fails" : "")} and is put back at the start");
            CourseGame.TeleportPlayer(Spawn);
            if (running) CourseGame.FailRun(Challenge);
        }
    }

    /// <summary>the sky, the ambient light, the reflections, the sun, and the head camera's background, saved and put back as one</summary>
    internal sealed class CourseRenderState
    {
        AmbientMode ambientMode;
        Color ambSky, ambEq, ambGround;
        float ambIntensity, reflIntensity;
        SphericalHarmonicsL2 ambProbe;
        Material skybox;
        DefaultReflectionMode reflMode;
        Texture reflTex;
        Light sun;
        bool camera;
        CameraClearFlags clear;
        Color background;

        internal static CourseRenderState Take(Camera head)
        {
            var s = new CourseRenderState
            {
                ambientMode = RenderSettings.ambientMode, ambSky = RenderSettings.ambientSkyColor, ambEq = RenderSettings.ambientEquatorColor,
                ambGround = RenderSettings.ambientGroundColor, ambIntensity = RenderSettings.ambientIntensity, ambProbe = RenderSettings.ambientProbe,
                skybox = RenderSettings.skybox, reflMode = RenderSettings.defaultReflectionMode, reflTex = RenderSettings.customReflectionTexture,
                reflIntensity = RenderSettings.reflectionIntensity, sun = RenderSettings.sun,
            };
            if (head != null)
            {
                s.camera = true;
                s.clear = head.clearFlags;
                s.background = head.backgroundColor;
            }
            return s;
        }

        internal void Apply(Camera head)
        {
            RenderSettings.ambientMode = ambientMode;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            RenderSettings.ambientIntensity = ambIntensity;
            RenderSettings.ambientProbe = ambProbe;
            RenderSettings.skybox = skybox;
            RenderSettings.defaultReflectionMode = reflMode;
            RenderSettings.customReflectionTexture = reflTex;
            RenderSettings.reflectionIntensity = reflIntensity;
            RenderSettings.sun = sun;
            if (camera && head != null)
            {
                head.clearFlags = clear;
                head.backgroundColor = background;
            }
        }
    }
}
