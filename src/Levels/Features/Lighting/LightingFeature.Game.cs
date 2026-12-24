// The game's part of the level feature "lighting" (LightingFeature.cs reads the fields). Its steps, in the Lighting
// phase, after the level's sun, sky, ambient light, and fog are set, while the view is black:
//
// The sky. The maker's skybox, rendered to a cubemap at export (lighting.sky), drawn by the game's own cubemap sky
// shader (Skybox/Cubemap, loaded in the Indoor Range, held through GameShaders when it is not), with the head camera
// clearing to it. The sky shader has no fog variant, so the sky is never fogged. A sky that cannot be loaded leaves the
// level's sky color, with one warning. The ambient light as Unity computed it (lighting.ambient) goes into the scene's
// ambient probe and into every light probe the scene has, as the level's ambient color does without it.
//
// Lightmaps. The bake of Unity's Lighting window: the color maps (full HDR, as the game's own lightmaps are) and the
// direction maps are loaded, appended after the base scene's own lightmaps as the Facility appends its, and each
// lightmapped node's renderer takes its index (offset by the scene's count) and its scale and offset. Directional mode is
// global: it is safe because nothing lightmapped of the base scene stays on, and the build says so when something does
// (such a renderer would draw white). A course keeps its scene's lightmap, which has no direction map, so it asks for
// non-directional only (LightingOptions), and the direction maps are then left out. When the level goes, the entries
// are taken out again if the next scene still has them, after it loaded, and the mode goes back: a scene loaded alone
// brings its own lightmaps anyway.
//
// Reflections. The level's reflection probes, and one more for every level, the environment probe, are rendered once
// from where they stand. No cubemap is carried in the package: the game's shaders never took a cubemap made at run time
// as a reflection (three probe runs, every size, format, and mip chain), while a Realtime probe rendered by script shows
// the level, its colors, and its sky. So each probe is a Realtime probe refreshed by script, rendered once with the
// game's quality setting for realtime probes switched on, and left as it is while the level stands. No game level has a
// Realtime probe, so the setting touches nothing of the game's. It goes back when the player leaves.
//   - The environment probe stands at the player's start, covers the whole level and far around it, and has the lowest
//     importance: it is what a surface outside every other probe reflects. Without it, that is a black cube (the game's
//     default reflection has no sky to take), and shiny metal looks black. A level built in code gets it too.
//   - A Reflection Probe a level built in code adds under its root, Realtime and refreshed by script, is rendered with
//     the others.
//   - A probe renders the layers of the level's own renderers. The player's own renderers on those layers are switched
//     off while the probes render, so no hand is caught in a reflection.
//   - A probe not done in RenderSeconds is switched off with a warning, and the level opens without it.
//
// The course feature builds a level in another game scene beside that scene's own lighting. It sets LightingOptions in
// its BeforeNodes step (Find, by type), and the steps here follow it.
using System;
using System.Collections;
using System.Collections.Generic;
using Footlong;
using UnityEngine;
using UnityEngine.Rendering;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace TubeKit.Backend
{
    internal sealed partial class LightingFeature
    {
        /// <summary>the longest the probes' render holds the view black, in seconds. Then the level opens without the probes not done</summary>
        internal const float RenderSeconds = 5f;
        /// <summary>the eye's height above the player's start, where the environment probe stands</summary>
        internal const float EyeHeight = 1.6f;
        /// <summary>how far beyond the level's own box the environment probe still counts, in meters: items thrown far, the VendO's</summary>
        internal const float EnvironmentMargin = 1000f;
        internal const string ProbeName = "TubeKit reflection probe", EnvironmentName = "TubeKit environment probe";

        internal override float StepSeconds => 20f;

        internal override void Steps(LevelSteps s)
        {
            // the files are read on a worker while the nodes are made
            s.Add(LevelPhase.BeforeNodes, c =>
            {
                var part = Of(c.Package);
                var paths = new List<string>();
                if (part.Sky != null) paths.Add(part.Sky.Cubemap);
                foreach (var m in part.Lightmaps)
                {
                    paths.Add(m.Color);
                    if (m.Dir != null) paths.Add(m.Dir);
                }
                if (part.Probes != null) paths.Add(part.Probes.File);
                if (paths.Count > 0) c.Provide(new LightingFiles { Read = c.ReadFiles(paths) });
            });
            // the sky and the lightmaps first: the probes then see them
            s.Add(LevelPhase.Lighting, SkyAndAmbient);
            s.Add(LevelPhase.Lighting, Lightmaps);
            s.Add(LevelPhase.Lighting, Probes);
            s.Add(LevelPhase.Lighting, Reflections);
            s.Add(LevelPhase.AfterHub, LightmapsGone);
        }

        // ------------------------------------------------------------------------------------------------ the sky

        /// <summary>the longest the sky's file may keep the view black once the nodes stand, in seconds</summary>
        internal const float FileSeconds = 15f;
        internal const string SkyShader = "Skybox/Cubemap";

        static IEnumerator SkyAndAmbient(LevelContext c)
        {
            var part = Of(c.Package);
            var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var read = c.Find<LightingFiles>();
            if (read != null)
            {
                yield return c.WaitFiles(read.Read, FileSeconds, f => files = f);
                read.Files = files;
            }
            if (part.Sky != null)
            {
                string why;
                try { why = Sky(c, part.Sky, files); }
                catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
                if (why != null) c.Log.Warning($"the sky could not be shown ({why.TrimEnd('.')}), so the level shows its sky color.");
            }
            if (part.AmbientProbe != null)
            {
                try { Ambient(c, part.AmbientProbe); }
                catch (Exception e) { c.Log.Warning($"the ambient light from the sky could not be set ({e.GetType().Name}: {e.Message}), so the level keeps its ambient color."); }
            }
        }

        /// <summary>the cubemap sky on the game's sky shader. Null when it shows, else why not</summary>
        static string Sky(LevelContext c, LvlSky sky, Dictionary<string, byte[]> files)
        {
            if (!files.TryGetValue(sky.Cubemap, out var bytes)) return "its file " + sky.Cubemap + " was not read";
            var cube = ImportUnity.Cubemap(bytes, "TubeKit sky " + c.Level.Label, out string why);
            if (cube == null) return "its file " + sky.Cubemap + ": " + why;
            c.Track(cube);
            var hold = GameShaders.Hold(SkyShader);
            if (hold.Shader == null)
            {
                hold.Release();
                return "the game's sky shader " + SkyShader + " is not loaded";
            }
            c.OnLeaving(() => hold.Release());
            var mat = c.Track(new Material(hold.Shader) { name = "TubeKit sky " + c.Level.Label });
            mat.SetTexture("_Tex", cube);
            if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", new Color(sky.Tint[0], sky.Tint[1], sky.Tint[2], 1f));
            if (mat.HasProperty("_Exposure")) mat.SetFloat("_Exposure", sky.Exposure);
            if (mat.HasProperty("_Rotation")) mat.SetFloat("_Rotation", sky.Rotation);
            RenderSettings.skybox = mat;
            var head = c.HeadCamera;
            if (head != null) head.clearFlags = CameraClearFlags.Skybox;
            c.Log.Verbose($"the sky {sky.Cubemap}: {cube.width} px a face, {cube.graphicsFormat}, exposure {sky.Exposure:0.##}");
            return null;
        }

        /// <summary>Unity's SphericalHarmonicsL2 from 27 numbers: 9 coefficients of red, then green, then blue</summary>
        internal static SphericalHarmonicsL2 SH(float[] a)
        {
            var sh = new SphericalHarmonicsL2();
            for (int ch = 0; ch < 3; ch++)
                for (int k = 0; k < 9; k++) sh[ch, k] = a[ch * 9 + k];
            return sh;
        }

        /// <summary>the ambient light from the sky: the scene's ambient probe, and the light probes unless the scene's own must stay</summary>
        static void Ambient(LevelContext c, float[] probe)
        {
            var sh = SH(probe);
            // Custom: Unity keeps the probe as it is given. In Flat it made the probe again from the flat color (the
            // fallback written before), and the sky's light was lost (levels-lighting, the gate's sky: flat white)
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.ambientProbe = sh;
            var options = c.Find<LightingOptions>();
            if (options != null && options.AppendProbesOnly) return;
            var probes = LightmapSettings.lightProbes;
            if (probes == null || probes.count == 0) return;
            var all = new SphericalHarmonicsL2[probes.count];
            for (int i = 0; i < all.Length; i++) all[i] = sh;
            probes.bakedProbes = all;
        }

        // ------------------------------------------------------------------------------------------------ lightmaps

        static void Lightmaps(LevelContext c)
        {
            var part = Of(c.Package);
            if (part.Lightmaps.Count == 0) return;
            var files = c.Find<LightingFiles>()?.Files ?? new Dictionary<string, byte[]>(StringComparer.Ordinal);
            var options = c.Find<LightingOptions>();
            bool directional = part.Directional && !(options != null && options.NonDirectionalOnly);
            if (part.Directional && !directional) c.Log.Warning("the lightmaps are directional, and this scene keeps lightmaps of its own without direction maps, so they are used without theirs.");
            var made = new LightmapData[part.Lightmaps.Count];
            var textures = new List<Texture2D>();
            for (int i = 0; i < made.Length; i++)
            {
                var m = part.Lightmaps[i];
                var color = LoadMap(c, files, m.Color, true, out string why);
                Texture2D dir = null;
                if (color != null && directional) dir = LoadMap(c, files, m.Dir, false, out why);
                if (color == null || (directional && dir == null))
                {
                    c.Log.Warning($"the lightmaps could not be loaded ({why.TrimEnd('.')}), so the level shows without its baked light.");
                    return;
                }
                textures.Add(color);
                if (dir != null) textures.Add(dir);
                made[i] = new LightmapData { lightmapColor = color, lightmapDir = dir };
            }
            var was = LightmapSettings.lightmaps ?? new LightmapData[0];
            var modeWas = LightmapSettings.lightmapsMode;
            var all = new LightmapData[was.Length + made.Length];
            Array.Copy(was, all, was.Length);
            Array.Copy(made, 0, all, was.Length, made.Length);
            LightmapSettings.lightmaps = all;
            LightmapSettings.lightmapsMode = directional ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional;
            c.Provide(new LightingLightmaps { Textures = textures, ModeWas = modeWas });
            // a build that fails puts the player back in the base scene until the Hub loads: its own lightmaps draw in
            // their own mode again meanwhile. A level that was built leaves the mode to the next scene (LevelTeardown)
            c.OnLeaving(() => { if (!c.Level.IsBuilt) LightmapSettings.lightmapsMode = modeWas; });
            int set = 0, missing = 0;
            for (int i = 0; i < c.NodeCount; i++)
            {
                var lm = c.Package.Nodes[i].Parts.Get<LvlNodeLightmap>();
                if (lm == null) continue;
                var go = c.Node(i);
                var r = go != null ? go.GetComponent<MeshRenderer>() : null;
                if (r == null) { missing++; continue; }
                r.lightmapIndex = was.Length + lm.Index;
                r.lightmapScaleOffset = new Vector4(lm.ScaleOffset[0], lm.ScaleOffset[1], lm.ScaleOffset[2], lm.ScaleOffset[3]);
                set++;
            }
            if (directional && was.Length > 0) WarnKeptLightmapped(c, was.Length);
            c.Log.Verbose($"{made.Length} lightmap(s){(directional ? " with direction maps" : "")} after the scene's {was.Length}, {set} renderer(s) lightmapped{(missing > 0 ? ", " + missing + " node(s) without a renderer" : "")}");
        }

        /// <summary>a lightmap file of the package as a texture: linear, no mips, never shrunk by the game's texture quality</summary>
        static Texture2D LoadMap(LevelContext c, Dictionary<string, byte[]> files, string path, bool hdr, out string why)
        {
            if (!files.TryGetValue(path, out var bytes)) { why = "the file " + path + " was not read"; return null; }
            var tex = ImportUnity.Texture(bytes, "TubeKit lightmap " + path, false, false, out why, out _);
            if (tex == null) { why = path + ": " + why; return null; }
            c.Track(tex);
            if (hdr && tex.format != TextureFormat.BC6H && tex.format != TextureFormat.RGBAHalf && tex.format != TextureFormat.RGBAFloat)
            {
                why = path + " is " + tex.format + ", and a lightmap's color needs full HDR (BC6H)";
                return null;
            }
            try { tex.ignoreMipmapLimit = true; } catch (Exception) { }
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 0;
            return tex;
        }

        /// <summary>a renderer of the base scene that is on and lightmapped draws white in directional mode: one warning names them</summary>
        static void WarnKeptLightmapped(LevelContext c, int sceneMaps)
        {
            var kept = new List<string>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.transform.IsChildOf(c.Root)) continue;
                if (r.lightmapIndex < 0 || r.lightmapIndex >= sceneMaps) continue;
                if (kept.Count < 5) kept.Add(r.name);
                else { kept.Add("..."); break; }
            }
            if (kept.Count > 0)
                c.Log.Warning("the lightmaps are directional, and objects of the base scene with lightmaps of their own are still on, so they may draw too bright: " + string.Join(", ", kept.ToArray()) + ". A game update may have changed the base scene.");
        }

        /// <summary>after the next scene loaded: the level's lightmaps out of it, should it still have them, and the mode back</summary>
        static void LightmapsGone(LevelContext c)
        {
            var state = c.Find<LightingLightmaps>();
            if (state == null) return;
            var now = LightmapSettings.lightmaps ?? new LightmapData[0];
            var keep = new List<LightmapData>();
            foreach (var d in now)
                if (d == null || !(state.Textures.Contains(d.lightmapColor) || (d.lightmapDir != null && state.Textures.Contains(d.lightmapDir)))) keep.Add(d);
            if (keep.Count == now.Length) return;
            LightmapSettings.lightmaps = keep.ToArray();
            LightmapSettings.lightmapsMode = state.ModeWas;
            c.Log.Verbose($"{now.Length - keep.Count} lightmap(s) of the level taken out of the scene that stays");
        }

        // ------------------------------------------------------------------------------------------------ reflections

        static IEnumerator Reflections(LevelContext c)
        {
            var clock = Stopwatch.StartNew();
            var part = Of(c.Package);
            bool was = QualitySettings.realtimeReflectionProbes;
            QualitySettings.realtimeReflectionProbes = true;
            c.OnLeaving(() => QualitySettings.realtimeReflectionProbes = was);

            var probes = new List<ReflectionProbe>();
            int mask = LevelMask(c);
            var head = c.HeadCamera;
            bool sky = RenderSettings.skybox != null;
            Color background = head != null ? head.backgroundColor : Color.black;

            // the environment probe first: the others then reflect it where they see shiny things
            var env = new GameObject(EnvironmentName);
            env.transform.SetParent(c.Root, false);
            env.transform.position = Start(c) + Vector3.up * EyeHeight;
            env.transform.rotation = Quaternion.identity;
            var ep = env.AddComponent<ReflectionProbe>();
            Setup(ep, mask, sky, background, EnvironmentResolution, 0.1f, Mathf.Max(1000f, head != null ? head.farClipPlane : 1000f));
            var box = LevelBox(c, env.transform.position);
            var options = c.Find<LightingOptions>();
            if (options != null && options.EnvironmentBox.HasValue)
            {
                // a level beside a scene's own lighting: the environment probe covers its space only
                ep.center = options.EnvironmentBox.Value.center - env.transform.position;
                ep.size = options.EnvironmentBox.Value.size;
            }
            else
            {
                ep.center = box.center - env.transform.position;
                ep.size = box.size + Vector3.one * (2f * EnvironmentMargin);
            }
            ep.boxProjection = false;
            ep.importance = 0;
            ep.blendDistance = 1f;
            ep.intensity = 1f;
            probes.Add(ep);

            for (int i = 0; i < part.Reflections.Count; i++)
            {
                var e = part.Reflections[i];
                var go = new GameObject(ProbeName + " " + i);
                go.transform.SetParent(c.Root, false);
                go.transform.localPosition = V3(e.Pos);
                go.transform.localRotation = Q(e.Rot);
                var rp = go.AddComponent<ReflectionProbe>();
                bool own = e.Background == null;
                Setup(rp, mask, own && sky, own ? background : new Color(e.Background[0], e.Background[1], e.Background[2], 1f), e.Resolution, e.Near, e.Far);
                rp.center = V3(e.Center);
                rp.size = V3(e.Size);
                rp.boxProjection = e.BoxProjection;
                rp.blendDistance = e.BlendDistance;
                rp.importance = e.Importance;
                rp.intensity = e.Intensity;
                probes.Add(rp);
            }

            // a level built in code may add its own: rendered as they are
            int theirs = 0;
            foreach (var rp in c.Root.GetComponentsInChildren<ReflectionProbe>(false))
            {
                if (probes.Contains(rp) || rp.mode != ReflectionProbeMode.Realtime || rp.refreshMode != ReflectionProbeRefreshMode.ViaScripting) continue;
                probes.Add(rp);
                theirs++;
            }

            // the player's own renderers stay out of the pictures
            // (and back at the leave too, should the player leave before the render is done)
            var hidden = HidePlayer(mask);
            c.OnLeaving(() => Show(hidden));
            var ids = new int[probes.Count];
            for (int i = 0; i < probes.Count; i++) ids[i] = probes[i].RenderProbe();
            float until = Time.realtimeSinceStartup + RenderSeconds;
            while (Time.realtimeSinceStartup < until && !AllDone(probes, ids)) yield return null;
            int hiddenCount = hidden.Count;
            Show(hidden);
            var late = new List<string>();
            for (int i = 0; i < probes.Count; i++)
            {
                if (Done(probes[i], ids[i])) continue;
                late.Add(probes[i].name);
                probes[i].enabled = false;
            }
            if (late.Count > 0)
                c.Log.Warning($"{late.Count} reflection probe(s) were not rendered in {RenderSeconds:0} s, so the level opens without them: {string.Join(", ", late.ToArray())}.");
            string lookup = UpdateLookup();
            c.Provide(new LightingReflections(probes));
            c.Log.Verbose($"{part.Reflections.Count} reflection probe(s) of the level, the environment probe{(theirs > 0 ? ", and " + theirs + " of the level's code" : "")} rendered in {clock.ElapsedMilliseconds} ms"
                          + $" (layers {mask:X8}, {(sky ? "the sky" : "the sky's color")}, {hiddenCount} renderer(s) of the player hidden meanwhile{(lookup != null ? ", the game's probe list not updated: " + lookup : "")})");
        }

        static void Setup(ReflectionProbe p, int mask, bool sky, Color background, int resolution, float near, float far)
        {
            p.mode = ReflectionProbeMode.Realtime;
            p.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            p.hdr = true;
            p.resolution = resolution;
            p.cullingMask = mask;
            p.clearFlags = sky ? ReflectionProbeClearFlags.Skybox : ReflectionProbeClearFlags.SolidColor;
            p.backgroundColor = background;
            p.nearClipPlane = near;
            p.farClipPlane = far;
            p.shadowDistance = 0f;
        }

        static bool Done(ReflectionProbe p, int id)
        {
            if (p == null) return true;
            try { return id >= 0 && p.IsFinishedRendering(id); }
            catch (Exception) { return false; }
        }

        static bool AllDone(List<ReflectionProbe> probes, int[] ids)
        {
            for (int i = 0; i < probes.Count; i++)
                if (!Done(probes[i], ids[i])) return false;
            return true;
        }

        /// <summary>
        /// the layers a probe renders: those of the level's own renderers that the head camera draws. The Environment layer
        /// when the level has no renderer
        /// </summary>
        static int LevelMask(LevelContext c)
        {
            int mask = 0;
            foreach (var r in c.Root.GetComponentsInChildren<Renderer>(false))
                if (r != null && r.enabled) mask |= 1 << r.gameObject.layer;
            if (mask == 0) mask = 1 << LevelPackages.EnvironmentLayer;
            var head = c.HeadCamera;
            if (head != null && (mask & head.cullingMask) != 0) mask &= head.cullingMask;
            return mask;
        }

        /// <summary>the player's renderers on the probes' layers, switched off until the probes are rendered</summary>
        static List<Renderer> HidePlayer(int mask)
        {
            var hidden = new List<Renderer>();
            Transform player = null;
            try { player = LevelGame.PlayerRoot(); } catch (Exception) { }
            if (player == null) return hidden;
            foreach (var r in player.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null || !r.enabled || (mask & (1 << r.gameObject.layer)) == 0) continue;
                r.enabled = false;
                hidden.Add(r);
            }
            return hidden;
        }

        static void Show(List<Renderer> hidden)
        {
            foreach (var r in hidden)
                if (r != null) r.enabled = true;
            hidden.Clear();
        }

        /// <summary>where the player starts, in the world: the package's start, else where the player stands, else the level's root</summary>
        static Vector3 Start(LevelContext c)
        {
            if (c.Package != null && c.Package.SpawnPos != null) return c.Root.TransformPoint(V3(c.Package.SpawnPos));
            Vector3? p = null;
            try { p = LevelGame.PlayerPosition(); } catch (Exception) { }
            return p ?? c.Root.position;
        }

        /// <summary>the box around the level's renderers and colliders, or 200 m around the point when it has none</summary>
        static Bounds LevelBox(LevelContext c, Vector3 at)
        {
            var r = c.RendererBounds();
            var k = c.ColliderBounds();
            if (r == null && k == null) return new Bounds(at, Vector3.one * 200f);
            var b = r ?? k.Value;
            if (r != null && k != null) b.Encapsulate(k.Value);
            b.Encapsulate(at);
            return b;
        }

        /// <summary>tells the game's probe list (used to pick a probe for a point) that probes were added. Null, or why not</summary>
        static string UpdateLookup()
        {
            try
            {
                LookupNow();
                return null;
            }
            catch (Exception e) { return e.GetType().Name + ": " + e.Message; }
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void LookupNow() => Singleton<ReflectionProbeLookup>.I?.UpdateProbes();

        static Vector3 V3(float[] a) => new Vector3(a[0], a[1], a[2]);
        static Quaternion Q(float[] a) => ItemBuilder.Norm(new Quaternion(a[0], a[1], a[2], a[3]));
    }

    /// <summary>the files the lighting feature started to read before the nodes</summary>
    internal sealed class LightingFiles
    {
        internal LevelFiles.Read Read;
        /// <summary>the files read, once the Lighting phase waited for them</summary>
        internal Dictionary<string, byte[]> Files;
    }

    /// <summary>the lightmaps the level added: its textures, and the mode before them</summary>
    internal sealed class LightingLightmaps
    {
        internal List<Texture2D> Textures;
        internal LightmapsMode ModeWas;
    }

    /// <summary>the lighting feature's reflection probes of the level, as rendered (the environment probe first)</summary>
    internal sealed class LightingReflections
    {
        internal readonly IReadOnlyList<ReflectionProbe> Probes;
        internal LightingReflections(List<ReflectionProbe> probes) { Probes = probes.ToArray(); }
    }

    /// <summary>
    /// What a feature that builds a level beside a game scene's own lighting asks of the lighting feature: set it in a
    /// BeforeNodes step with LevelContext.Provide. The course feature does, for its stage in the Dynamic Shooting scene.
    /// </summary>
    internal sealed class LightingOptions
    {
        /// <summary>the scene's own light probes stay where they are: the level's are added beside them, never moved</summary>
        internal bool AppendProbesOnly { get; set; }
        /// <summary>the scene keeps lightmaps of its own without a direction map, so the level's lightmaps are used without theirs</summary>
        internal bool NonDirectionalOnly { get; set; }
        /// <summary>the box, in the world, the environment probe covers, or null for the level's box and 1 km round it. A course gives its stage, so the probe never reaches into the scene's own space</summary>
        internal Bounds? EnvironmentBox { get; set; }
    }
}
