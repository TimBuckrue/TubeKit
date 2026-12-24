// The game's part of the lighting feature's light probes (LightingFeature.cs reads lighting.probes). Moving things, the
// player's hands, items, and enemies take their light from the scene's light probes: the game's renderers blend them.
//
// Unity cannot make light probes at run time, and a scene's probe set cannot grow. So a level's probes are the game's
// own, moved: first the base scene's (604 in the Indoor Range), then as many loads of the game's own probe scene
// (ProcGenDummyLightProbes, 200 probes each, the Facility's way) as the level needs, at most 20. Each probe is moved to
// one of the level's with SetPositionsSelf, the spares are parked at unique places far below (probes at one place are
// merged), Unity's tetrahedra are made once, and the light of every probe is written by its place, never by its index.
// Parked probes take the ambient light.
//
// A course builds beside the Dynamic Shooting scene's own probes, which must stay where they are (LightingOptions
// AppendProbesOnly): there only the probe scene's loads are moved. When the probe scene is gone after a game update,
// the level keeps as many of its probes as the base scene has, spread over its own, with one warning. The loads are
// unloaded, and their bundle released, when the player leaves.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Backend
{
    internal sealed partial class LightingFeature
    {
        /// <summary>the game's probe scene, loaded beside a scene for its 200 light probes</summary>
        internal const string ProbeSceneId = "ProcGenDummyLightProbes";
        internal const int ProbesPerLoad = 200, MostLoads = 20;
        /// <summary>the longest one load of the probe scene may take, in real seconds</summary>
        internal const float ProbeLoadSeconds = 10f;

        static IEnumerator Probes(LevelContext c)
        {
            var part = Of(c.Package);
            if (part.Probes == null) yield break;
            var files = c.Find<LightingFiles>()?.Files;
            if (files == null || !files.TryGetValue(part.Probes.File, out var bytes))
            {
                c.Log.Warning($"the light probes' file {part.Probes.File} was not read, so moving things take the ambient light.");
                yield break;
            }
            if (!ReadProbes(bytes, part.Probes.Count, c.Root, out var positions, out var light, out string why))
            {
                c.Log.Warning($"the light probes' file {part.Probes.File} {why}, so moving things take the ambient light.");
                yield break;
            }
            var options = c.Find<LightingOptions>();
            bool append = options != null && options.AppendProbesOnly;
            var sets = new List<LightProbes>();
            LightProbes own = null;
            if (!append)
            {
                own = LightProbes.GetInstantiatedLightProbesForScene(c.Scene);
                if (own != null && own.count > 0) sets.Add(own);
            }
            int have = own != null ? own.count : 0;
            int loads = System.Math.Min(MostLoads, System.Math.Max(0, (positions.Count - have + ProbesPerLoad - 1) / ProbesPerLoad));
            var scenes = new LightingProbeScenes();
            c.Provide(scenes);
            c.OnLeaving(scenes.Unload);
            for (int i = 0; i < loads; i++)
            {
                Scene added = default;
                string fail = null;
                yield return LoadProbeScene(scenes, s => added = s, f => fail = f);
                if (fail != null)
                {
                    c.Log.Warning($"the game's probe scene could not be loaded ({fail}), so the level keeps {SetCount(sets)} of its {positions.Count} light probes.");
                    break;
                }
                var inst = LightProbes.GetInstantiatedLightProbesForScene(added);
                if (inst == null || inst.count == 0)
                {
                    c.Log.Warning($"the game's probe scene has no light probes, so the level keeps {SetCount(sets)} of its {positions.Count} light probes.");
                    break;
                }
                sets.Add(inst);
            }
            int room = SetCount(sets);
            if (room == 0)
            {
                c.Log.Warning("there are no light probes to move, so moving things take the ambient light.");
                yield break;
            }
            if (room < positions.Count) Thin(positions, light, room);

            // each set's probes to the level's places, the rest parked far below, each at its own place
            var parked = new HashSet<Vector3>();
            int next = 0, park = 0;
            foreach (var set in sets)
            {
                var p = new Vector3[set.count];
                for (int k = 0; k < p.Length; k++)
                {
                    if (next < positions.Count) p[k] = positions[next++];
                    else
                    {
                        p[k] = new Vector3(1000f + (park % 64) * 4f, -10000f, (park / 64) * 4f);
                        parked.Add(p[k]);
                        park++;
                    }
                }
                set.SetPositionsSelf(p, true);
            }
            LightProbes.Tetrahedralize();
            var all = LightmapSettings.lightProbes;
            var at = all.positions;
            var sh = all.bakedProbes;
            var ambient = RenderSettings.ambientProbe;
            var mine = new Dictionary<Vector3, SphericalHarmonicsL2>();
            for (int i = 0; i < positions.Count; i++) mine[positions[i]] = light[i];
            int matched = 0;
            for (int i = 0; i < at.Length; i++)
            {
                if (mine.TryGetValue(at[i], out var l)) { sh[i] = l; matched++; }
                else if (parked.Contains(at[i])) sh[i] = ambient;
            }
            all.bakedProbes = sh;
            c.Log.Verbose($"{matched} of the level's {part.Probes.Count} light probes in place ({sets.Count - (own != null ? 1 : 0)} load(s) of the probe scene, {park} parked{(append ? ", the scene's own kept" : "")}), {at.Length} in the scene");
        }

        static int SetCount(List<LightProbes> sets)
        {
            int n = 0;
            foreach (var s in sets) n += s.count;
            return n;
        }

        /// <summary>keeps an even spread of the probes, so few still cover the level's space</summary>
        static void Thin(List<Vector3> positions, List<SphericalHarmonicsL2> light, int keep)
        {
            var p = new List<Vector3>(keep);
            var l = new List<SphericalHarmonicsL2>(keep);
            for (int i = 0; i < keep; i++)
            {
                int k = (int)((long)i * positions.Count / keep);
                p.Add(positions[k]);
                l.Add(light[k]);
            }
            positions.Clear(); positions.AddRange(p);
            light.Clear(); light.AddRange(l);
        }

        /// <summary>
        /// the probes file: "TKLP", version 1, the count, then per probe its place (in the level, made world here) and
        /// its 27 numbers. A place given twice keeps its first. False with why
        /// </summary>
        internal static bool ReadProbes(byte[] b, int count, Transform root, out List<Vector3> positions, out List<SphericalHarmonicsL2> light, out string why)
        {
            positions = new List<Vector3>();
            light = new List<SphericalHarmonicsL2>();
            why = null;
            if (b.Length < ProbeHeaderBytes || b[0] != 'T' || b[1] != 'K' || b[2] != 'L' || b[3] != 'P') { why = "is not a light probes file"; return false; }
            int version = BitConverter.ToInt32(b, 4), n = BitConverter.ToInt32(b, 8);
            if (version != 1) { why = "is version " + version + ", and this TubeKit reads version 1"; return false; }
            if (n != count || b.Length != ProbesFileBytes(n)) { why = "does not hold the " + count + " probes levels.json names"; return false; }
            var seen = new HashSet<Vector3>();
            var a = new float[27];
            for (int i = 0; i < n; i++)
            {
                int o = ProbeHeaderBytes + i * ProbeBytesEach;
                var p = root.TransformPoint(new Vector3(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8)));
                for (int k = 0; k < 27; k++) a[k] = BitConverter.ToSingle(b, o + 12 + 4 * k);
                bool bad = float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z);
                foreach (var x in a) if (float.IsNaN(x) || float.IsInfinity(x)) bad = true;
                if (bad) { why = "has a probe that is not a number"; return false; }
                if (!seen.Add(p)) continue;
                positions.Add(p);
                light.Add(SH(a));
            }
            return true;
        }

        /// <summary>one load of the game's probe scene beside the level's, as the Facility loads it</summary>
        static IEnumerator LoadProbeScene(LightingProbeScenes scenes, Action<Scene> done, Action<string> failed)
        {
            object def;
            try { def = LightingGame.ProbeSceneDef(); }
            catch (Exception e) { failed(e.GetType().Name + ": " + e.Message); yield break; }
            if (def == null) { failed("the game has no scene " + ProbeSceneId); yield break; }
            var before = new HashSet<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++) before.Add(SceneManager.GetSceneAt(i));
            Func<bool> ready;
            Func<AsyncOperation> result;
            try { LightingGame.StartLoad(def, out ready, out result); }
            catch (Exception e) { failed(e.GetType().Name + ": " + e.Message); yield break; }
            scenes.Def = def;
            float until = Time.realtimeSinceStartup + ProbeLoadSeconds;
            while (!ready() && Time.realtimeSinceStartup < until) yield return null;
            if (!ready()) { failed("it did not load in " + ProbeLoadSeconds + " s"); yield break; }
            AsyncOperation op;
            try { op = result(); }
            catch (Exception e) { failed(e.GetType().Name + ": " + e.Message); yield break; }
            if (op == null) { failed("no load was started"); yield break; }
            op.allowSceneActivation = true;
            while (!op.isDone && Time.realtimeSinceStartup < until) yield return null;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (before.Contains(s) || !s.isLoaded) continue;
                scenes.Loaded.Add(s);
                done(s);
                yield break;
            }
            failed("its scene did not appear");
        }
    }

    /// <summary>the loads of the game's probe scene a level made, unloaded when the player leaves</summary>
    internal sealed class LightingProbeScenes
    {
        internal readonly List<Scene> Loaded = new List<Scene>();
        internal object Def;

        /// <summary>unloads each load and releases the probe scene's bundle once for each, as the game does after its one</summary>
        internal void Unload()
        {
            int n = Loaded.Count;
            foreach (var s in Loaded)
                if (s.IsValid() && s.isLoaded) SceneManager.UnloadSceneAsync(s);
            Loaded.Clear();
            if (Def == null) return;
            for (int i = 0; i < n; i++)
                try { LightingGame.Release(Def); } catch (Exception) { }
            Def = null;
        }
    }

    /// <summary>every use of the game's types by the lighting feature's probes, each in a method of its own</summary>
    internal static class LightingGame
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static object ProbeSceneDef()
        {
            foreach (var d in ContentLoadManager.GetAssetsOfType<SceneDef>())
            {
                if (d == null) continue;
                string id = d.RefId != null ? d.RefId.RefId : "";
                if (id != null && id.EndsWith("/" + LightingFeature.ProbeSceneId, StringComparison.Ordinal)) return d;
            }
            return null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void StartLoad(object def, out Func<bool> ready, out Func<AsyncOperation> result)
        {
            var aw = FLSceneManager.GetSceneLoadOperationAsync((SceneDef)def, new LoadSceneParameters(LoadSceneMode.Additive)).GetAwaiter();
            ready = () => aw.IsCompleted;
            result = () => aw.GetResult();
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Release(object def) => ((SceneDef)def).ReleaseSceneBundle();
    }
}
