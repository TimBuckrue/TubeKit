// Builds a mod level inside its base scene once the scene has loaded: holds the view black and the player still,
// switches off the base scene's own level content before it starts, sets up the gameplay frame, runs the mod's Build
// routine one step per frame inside a guard, places the player, and fades in. When the player leaves, the mod's
// OnLeaving runs and the level's part is switched off. Its tracked assets are destroyed a few frames after the next scene
// has loaded (LevelTeardown says when, and why the base scene's lighting is left to the next scene). A failure anywhere
// puts the base scene's lighting back and sends the player back to the Hub with one error line, never into a black void.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    internal sealed class LevelBuilder : MonoBehaviour
    {
        internal static LevelBuilder Active;

        LevelEntry entry;
        LevelBuildContext ctx;
        GameObject rootGo;
        readonly LevelLighting lighting = new LevelLighting();
        readonly List<GameObject> stripped = new List<GameObject>();
        bool holding, failed, left, holdWarned;
        bool spawnSet;
        int destroyedAtLeaving;
        Vector3 spawnPos;
        float standY = float.NaN;
        Quaternion spawnRot;
        Camera head;
        float farClipWas = -1f;

        ModLog Log => entry.Mod.Log;
        string Label => entry.Label;

        internal static void Begin(LevelEntry e, Scene scene)
        {
            var h = e.Handle;
            var go = new GameObject("TubeKit level builder: " + h.ContentId);
            SceneManager.MoveGameObjectToScene(go, scene);
            var rootGo = new GameObject(h.Label);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            var b = go.AddComponent<LevelBuilder>();
            b.entry = e;
            b.rootGo = rootGo;
            b.ctx = new LevelBuildContext(h, scene, rootGo.transform) { Builder = b, Building = true };
            Active = b;
            e.Builds++;
            h.IsCurrent = true;
            h.IsBuilt = false;
            h.FailReason = null;
            b.holding = true;
            try { b.baseStart = LevelGame.PlayerPosition(); } catch (Exception) { }
            b.Hold();
            e.Mod.Log.Verbose($"{h.Label}: scene loaded ({scene.name}), building the level (entry #{e.Builds}), the player at {(b.baseStart.HasValue ? b.baseStart.Value.ToString() : "none")}");
            if (!LevelSystem.PickedPatched || !e.PickedThisTime) LevelSystem.RunPicked(e);
            e.PickedThisTime = false;
            try { b.lighting.Save(); e.Mod.Log.Verbose($"{h.Label}: the scene's lighting saved ({b.lighting.Describe()})"); }
            catch (Exception x) { b.Log.Warning($"{h.Label}: the scene's lighting could not be saved, so it may not be put back: {x.Message}"); }
            // the base scene's own content goes before its objects run Start
            try { b.Strip(scene); }
            catch (Exception x) { b.Fail("preparing the scene", "switching off the base scene's objects failed (" + x.GetType().Name + ": " + x.Message + ")", x); }
            if (!b.failed)
            {
                try
                {
                    b.head = LevelGame.HeadCamera();
                    b.ctx.HeadCamera = b.head;
                    var warnings = new List<string>();
                    b.farClipWas = LevelGame.SetupGameplay(e, rootGo.transform, b.head, warnings);
                    foreach (var w in warnings) b.Log.WarningOnce("tubekit-level-setup:" + h.ContentId + ":" + w, $"{h.Label}: {w}.");
                }
                catch (Exception x) { b.Fail("preparing the scene", "setting up the gameplay failed (" + x.GetType().Name + ": " + x.Message + ")", x); }
            }
            if (!b.failed) b.StartCoroutine(b.Run());
        }

        // ------------------------------------------------------------------------------------------------ build

        IEnumerator Run()
        {
            var total = Stopwatch.StartNew();
            var d = entry.Handle.Definition;
            IEnumerator routine = null;
            try { routine = d.Build(ctx); }
            catch (Exception x) { Fail("the Build routine", x.GetType().Name + ": " + x.Message, x); yield break; }
            if (routine == null) { Fail("the Build routine", "it returned no routine", null); yield break; }
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            while (stack.Count > 0)
            {
                Hold();
                bool moved;
                object cur = null;
                ctx.StartSlice();
                try
                {
                    moved = stack.Peek().MoveNext();
                    if (moved) cur = stack.Peek().Current;
                }
                catch (Exception x)
                {
                    ctx.StopSlice();
                    Fail(ctx.FailStep ?? "the Build routine", x.GetType().Name + ": " + x.Message, x);
                    yield break;
                }
                ctx.StopSlice();
                if (ctx.FailStep != null) { Fail(ctx.FailStep, ctx.FailText, null); yield break; }
                if (!moved) { stack.Pop(); continue; }
                // a nested routine runs as a step of this one, inside the same guard
                if (cur is IEnumerator inner) { stack.Push(inner); continue; }
                yield return cur;
            }
            // the player must have ground under them, or the level ends here instead of dropping them
            string noGround = GroundCheck();
            if (noGround != null) { Fail("placing the player", noGround, null); yield break; }
            ctx.Building = false;
            for (int i = 0; i < 2; i++) { Hold(); yield return null; }
            holding = false;
            try { LevelGame.FadeIn(0.6f); }
            catch (Exception x) { Log.Warning($"{Label}: the view could not fade in: {x.Message}"); }
            entry.Handle.IsBuilt = true;
            Log.Info($"{Label}: built in {total.Elapsed.TotalSeconds:F1} s ({ctx.Tracked.Count} tracked assets)");
            entry.Handle.RaiseBuilt();
            if (spawnSet) StartCoroutine(WatchStart());
            StartCoroutine(WatchFall());
        }

        /// <summary>
        /// Debug lines only: where the player stands 1, 30, and 120 frames after the build, against the start, so a log
        /// shows at once when something of the game moves the player off the level's start after it was built.
        /// </summary>
        IEnumerator WatchStart()
        {
            for (int frame = 1; frame <= 120; frame++)
            {
                yield return null;
                if (frame != 1 && frame != 30 && frame != 120) continue;
                Vector3? p = null;
                try { p = LevelGame.PlayerPosition(); } catch (Exception) { }
                if (p == null) yield break;
                Log.Verbose($"{Label}: {frame} frames after the build the player stands at {p.Value}, the start at {spawnPos}");
            }
        }

        /// <summary>where the player stood when the base scene had loaded, before the build placed them</summary>
        Vector3? baseStart;

        /// <summary>
        /// null when there is ground the player stands on below the spawn point (or the player, when the level set no
        /// spawn point), else why not. Places the player there once more, so ground made after SetSpawn counts.
        /// </summary>
        string GroundCheck()
        {
            try
            {
                Vector3 at;
                string where;
                if (spawnSet) { at = spawnPos; where = "the spawn point " + spawnPos; }
                else
                {
                    var p = LevelGame.PlayerPosition();
                    if (p == null) return null;
                    at = p.Value;
                    where = "the player at " + at + " (the level set no spawn point)";
                }
                if (!LevelGame.FindGround(at, out var ground, out var notGround))
                    return $"there is no ground the player can stand on below {where}. " +
                           (notGround != null ? notGround + ". " : "") +
                           "Put the level's ground on a layer the player walks on, such as the game's Environment layer (3)";
                standY = ground.y;
                if (spawnSet) Place(false);
                return null;
            }
            catch (Exception x)
            {
                Log.Warning($"{Label}: the ground under the player could not be checked: {x.GetType().Name}: {x.Message}");
                return null;
            }
        }

        /// <summary>two seconds after the build: one warning when the player is falling instead of standing</summary>
        IEnumerator WatchFall()
        {
            float until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until) yield return null;
            try
            {
                var p = LevelGame.PlayerPosition();
                if (p == null || float.IsNaN(standY)) yield break;
                float drop = standY - p.Value.y;
                if (drop > 2f)
                    Log.Warning($"{Label}: the player is falling, {drop:F1} m below the ground 2 s after the build. The ground under the spawn point does not hold the player.");
                else Log.Verbose($"{Label}: the player stands {(-drop):F2} m above the ground 2 s after the build");
            }
            catch (Exception x) { Log.Debug($"{Label}: watching the player after the build: {x.Message}"); }
        }

        void LateUpdate()
        {
            if (holding) Hold();
        }

        void Hold()
        {
            try { LevelGame.Hold(); }
            catch (Exception x)
            {
                if (holdWarned) return;
                holdWarned = true;
                Log.Warning($"{Label}: the view could not be held black while the level is built: {x.Message}");
            }
        }

        // ------------------------------------------------------------------------------------------------ spawn

        internal void SetSpawn(Vector3 position, Quaternion rotation)
        {
            spawnSet = true;
            spawnPos = position;
            spawnRot = rotation;
            Place(true);
        }

        void Place(bool first)
        {
            try
            {
                if (!LevelGame.PlacePlayer(spawnPos, spawnRot, out var placed, out var ground, out var notGround))
                    Log.WarningOnce("tubekit-level-noplayer:" + entry.Handle.ContentId, $"{Label}: there is no player to place.");
                else if (ground) Log.Verbose($"{Label}: the player stands at {placed}");
                else Log.Verbose($"{Label}: no ground the player stands on below {spawnPos} yet{(notGround != null ? " (" + notGround + ")" : "")}");
            }
            catch (Exception x) { Log.Warning($"{Label}: the player could not be placed: {x.GetType().Name}: {x.Message}"); }
        }

        // ------------------------------------------------------------------------------------------------ strip

        void Strip(Scene scene)
        {
            var d = entry.Handle.Definition;
            var roots = scene.GetRootGameObjects();
            var stripRoots = new List<string>(d.StripRoots ?? (IList<string>)LevelRules.IndoorRangeStripRoots);
            var stripPaths = new List<string>();
            if (d.StripRoots == null) stripPaths.AddRange(LevelRules.IndoorRangeStripPaths);
            if (d.StripPaths != null) stripPaths.AddRange(d.StripPaths);
            var done = new List<string>();
            var missing = new List<string>();
            foreach (var n in stripRoots)
            {
                if (string.IsNullOrEmpty(n)) continue;
                if (Array.IndexOf(LevelRules.AlwaysKept, n) >= 0)
                {
                    Log.WarningOnce("tubekit-level-kept:" + n, $"{Label}: {n} always stays, so it is not switched off.");
                    continue;
                }
                bool found = false;
                foreach (var r in roots)
                {
                    if (r == null || r.name != n || r == gameObject || r == rootGo) continue;
                    found = true;
                    if (!r.activeSelf) continue;
                    r.SetActive(false);
                    stripped.Add(r);
                }
                if (found) done.Add(n);
                else missing.Add(n);
            }
            foreach (var p in stripPaths)
            {
                if (string.IsNullOrEmpty(p)) continue;
                var t = Find(roots, p);
                if (t == null) { missing.Add(p); continue; }
                if (t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    stripped.Add(t.gameObject);
                }
                done.Add(p);
            }
            var unknown = new List<string>();
            foreach (var r in roots)
            {
                if (r == null || r == gameObject || r == rootGo || !r.activeSelf) continue;
                if (stripRoots.Contains(r.name) || Array.IndexOf(LevelRules.AlwaysKept, r.name) >= 0) continue;
                if (r.GetComponentInChildren<Renderer>(false) != null || r.GetComponentInChildren<Collider>(false) != null)
                    unknown.Add(r.name);
            }
            ctx.Stripped = done.ToArray();
            ctx.UnknownRoots = unknown.ToArray();
            if (missing.Count > 0 || unknown.Count > 0)
                Log.WarningOnce("tubekit-level-strip:" + entry.Handle.ContentId,
                    $"{Label}: the base scene is not as TubeKit knows it. Not found: {List(missing)}. Not known, left on: {List(unknown)}. A game update may have changed it.");
            Log.Verbose($"{Label}: switched off {string.Join(", ", done.ToArray())}");
        }

        static string List(List<string> l) => l.Count == 0 ? "none" : string.Join(", ", l.ToArray());

        static Transform Find(GameObject[] roots, string path)
        {
            var parts = path.Split('/');
            foreach (var r in roots)
            {
                if (r == null || r.name != parts[0]) continue;
                var t = r.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------------ failure

        void Fail(string step, string reason, Exception e)
        {
            if (failed) return;
            failed = true;
            ctx.Building = false;
            holding = false;
            entry.Handle.FailReason = step + ": " + reason;
            Log.Error($"{Label}: building the level failed at {step}: {reason}. Going back to the Hub.");
            if (e != null) Log.Debug(e.ToString());
            StartCoroutine(Escape());
        }

        /// <summary>never a black void: the level's part goes, the base scene comes back, then the Hub loads</summary>
        IEnumerator Escape()
        {
            try { if (rootGo != null) rootGo.SetActive(false); } catch (Exception) { }
            foreach (var go in stripped)
                try { if (go != null) go.SetActive(true); } catch (Exception) { }
            stripped.Clear();
            RestoreGlobal();
            try { LevelGame.FadeIn(0.3f); } catch (Exception) { }
            // the game refuses a transition while it is still loading this scene
            float until = Time.realtimeSinceStartup + 30f;
            while (Time.realtimeSinceStartup < until)
            {
                bool loading;
                try { loading = LevelGame.IsLoadingNewScene(); } catch (Exception) { loading = false; }
                if (!loading) break;
                yield return null;
            }
            yield return null;
            try { LevelGame.GoToHub(); }
            catch (Exception x)
            {
                Log.Error($"{Label}: the game did not go back to the Hub ({x.GetType().Name}: {x.Message}). The player stands in the Indoor Range. Use the pause menu to leave.");
            }
        }

        // ------------------------------------------------------------------------------------------------ leaving

        /// <summary>
        /// the player is about to leave (the game's BeforeSceneExit, or OnDestroy when that never came): the mod's
        /// OnLeaving, the level's part switched off, and the draw distance back. The lighting and the tracked assets go
        /// as LevelTeardown says
        /// </summary>
        internal void Leaving()
        {
            if (left) return;
            left = true;
            holding = false;
            ctx.Building = false;
            var cb = entry.Handle.Definition.OnLeaving;
            if (cb != null) Safe.Run(Log, Label + ": OnLeaving", () => cb(entry.Handle));
            // the level's part goes dark before any lighting goes back: with no sun saved, Unity takes the brightest
            // directional light that is on as the sun, so a level light still on would stay the sun
            try { if (rootGo != null) rootGo.SetActive(false); } catch (Exception) { }
            var mode = LevelTeardown.RestoreMode;
            if (mode == LevelTeardown.Restore.Leave || mode == LevelTeardown.Restore.LeaveNoProbes)
                RestoreGlobal(mode == LevelTeardown.Restore.Leave);
            else RestoreCamera();
            // nothing draws the assets any more: the level's part is off
            if (LevelTeardown.DestroyMode == LevelTeardown.DestroyAt.Leaving)
            {
                destroyedAtLeaving = DestroyAll(ctx.Tracked);
                ctx.Tracked.Clear();
            }
        }

        /// <summary>the base scene's lighting, and the draw distance. A failed build puts it all back: the player stands in the base scene</summary>
        void RestoreGlobal(bool probes = true)
        {
            try
            {
                bool was = lighting.Restored;
                lighting.Restore(probes);
                if (!was && lighting.Restored) Log.Verbose($"{Label}: the scene's lighting put back{(probes ? "" : " without its light probes")} ({lighting.Describe()}, now sun {LevelLighting.Name(RenderSettings.sun)})");
            }
            catch (Exception x) { Log.Warning($"{Label}: the scene's lighting could not be put back: {x.Message}"); }
            RestoreCamera();
        }

        /// <summary>the head camera's draw distance: the camera goes on to the next scene</summary>
        void RestoreCamera()
        {
            try
            {
                if (farClipWas > 0f && head != null) head.farClipPlane = farClipWas;
                farClipWas = -1f;
            }
            catch (Exception) { }
        }

        void OnDestroy()
        {
            if (entry == null) return;
            Leaving();
            entry.Handle.IsCurrent = false;
            entry.Handle.IsBuilt = false;
            if (Active == this) Active = null;
            var tracked = new List<UnityEngine.Object>(ctx.Tracked);
            ctx.Tracked.Clear();
            var e = entry;
            var l = lighting;
            int early = destroyedAtLeaving;
            if (LevelTeardown.DestroyMode == LevelTeardown.DestroyAt.Unload)
                // the old order: the first Host update after this, which in the frame of a scene activation is the same
                // frame as the scene's own teardown
                Host.Post(() => Finish(e, tracked, l, early, "at the unload"));
            else
                LevelTeardown.AfterNextScene(() => Finish(e, tracked, l, early, LevelTeardown.When()));
        }

        static int DestroyAll(List<UnityEngine.Object> list)
        {
            int n = 0;
            foreach (var o in list)
            {
                if (o == null) continue;
                try { Destroy(o); n++; } catch (Exception) { }
            }
            return n;
        }

        static void Finish(LevelEntry e, List<UnityEngine.Object> tracked, LevelLighting lighting, int early, string when)
        {
            int n = DestroyAll(tracked);
            string light;
            if (!lighting.Saved) light = "not saved";
            else if (lighting.Restored) light = "restored";
            else if (LevelTeardown.RestoreMode == LevelTeardown.Restore.After) light = lighting.RestoreProbesAfter();
            else light = "left to the next scene";
            e.Mod.Log.Info($"{e.Label}: level unloaded, {n + early} created assets destroyed {(early > 0 ? "at leaving" : when)}, lighting {light}");
            e.Handle.RaiseUnloaded();
        }
    }

    /// <summary>the global lighting a level may change, saved before its build and put back when it goes</summary>
    internal sealed class LevelLighting
    {
        bool fog;
        FogMode fogMode;
        Color fogColor;
        float fogDensity, fogStart, fogEnd;
        AmbientMode ambientMode;
        Color ambSky, ambEq, ambGround;
        float ambIntensity;
        SphericalHarmonicsL2 ambProbe;
        Material skybox;
        DefaultReflectionMode reflMode;
        Texture reflTex;
        float reflIntensity;
        int reflBounces;
        Light sun;
        LightProbes probes;
        SphericalHarmonicsL2[] probeSH;
        internal bool Saved, Restored;

        internal void Save()
        {
            fog = RenderSettings.fog; fogMode = RenderSettings.fogMode; fogColor = RenderSettings.fogColor;
            fogDensity = RenderSettings.fogDensity; fogStart = RenderSettings.fogStartDistance; fogEnd = RenderSettings.fogEndDistance;
            ambientMode = RenderSettings.ambientMode; ambSky = RenderSettings.ambientSkyColor; ambEq = RenderSettings.ambientEquatorColor;
            ambGround = RenderSettings.ambientGroundColor; ambIntensity = RenderSettings.ambientIntensity; ambProbe = RenderSettings.ambientProbe;
            skybox = RenderSettings.skybox; reflMode = RenderSettings.defaultReflectionMode; reflTex = RenderSettings.customReflectionTexture;
            reflIntensity = RenderSettings.reflectionIntensity; reflBounces = RenderSettings.reflectionBounces; sun = RenderSettings.sun;
            probes = LightmapSettings.lightProbes;
            probeSH = probes != null ? probes.bakedProbes : null;
            Saved = true;
        }

        internal static string Name(Light l) => l == null ? "none" : $"{l.name} ({(l.isActiveAndEnabled ? "on" : "off")})";

        /// <summary>what was saved, for a log line</summary>
        internal string Describe() => $"sun {Name(sun)}, ambient {ambientMode} {ambSky}, fog {(fog ? "on" : "off")}, skybox {(skybox != null ? skybox.name : "none")}";

        /// <summary>everything saved, into the scene's RenderSettings and (with probes) its LightProbes asset</summary>
        internal void Restore(bool withProbes = true)
        {
            if (!Saved || Restored) return;
            Restored = true;
            RenderSettings.fog = fog; RenderSettings.fogMode = fogMode; RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity; RenderSettings.fogStartDistance = fogStart; RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.ambientMode = ambientMode; RenderSettings.ambientSkyColor = ambSky; RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround; RenderSettings.ambientIntensity = ambIntensity; RenderSettings.ambientProbe = ambProbe;
            RenderSettings.skybox = skybox; RenderSettings.defaultReflectionMode = reflMode; RenderSettings.customReflectionTexture = reflTex;
            RenderSettings.reflectionIntensity = reflIntensity; RenderSettings.reflectionBounces = reflBounces; RenderSettings.sun = sun;
            if (withProbes && probes != null && probeSH != null)
            {
                try { probes.bakedProbes = probeSH; } catch (Exception) { }
            }
        }

        /// <summary>
        /// After the base scene unloaded: its RenderSettings went with it, so only its LightProbes asset can still be
        /// there, and only when something kept the scene's bundle loaded. Then the saved probes go back into it, so the
        /// next visit does not start with the level's. Says what happened, for the log line
        /// </summary>
        internal string RestoreProbesAfter()
        {
            if (!Saved) return "not saved";
            Restored = true;
            if (ReferenceEquals(probes, null) || probeSH == null) return "left to the next scene (the base scene had no light probes)";
            if (probes == null) return "left to the next scene (its light probes were unloaded with it)";
            try
            {
                probes.bakedProbes = probeSH;
                return "left to the next scene, its light probes put back after the unload (they were still loaded)";
            }
            catch (Exception x) { return "left to the next scene (its light probes, still loaded, could not be put back: " + x.Message + ")"; }
        }
    }
}
