// The showcase level and its course, built (ShowcaseScene.cs), baked by Unity's own lightmapper with Lightmapping.Bake,
// pictured with Take Picture's own drawing, and exported by TubeKit for Unity as any maker's level would be:
//
//   Unity.exe -batchmode -projectPath <worktree>\unity\DevProject -executeMethod TubeKit.Unity.DevTests.ShowcaseBatch.Make
//
// MakeYard and MakeCourse do one of the two. The packages go into <worktree>\tests\levels\mod\showcase and
// \showcase_course (or into the folder after -tkPackage, as its subfolders showcase and showcase_course), where
// build_mod.py copies them beside the Levels test mod's DLL for the suites levels-showcase and levels-showcase-course.
// Each package has reference.json beside levels.json: points of the level with the lightmap's own value there (read from
// the bake, in linear light), and the light probes' light at three places. The scenes stay in
// Assets\_TkShowcase\Yard and \Course to look at. showcase.txt in the out folder (-tkOut, default
// <project>\TubeKitTestOut) lists every message of each export, the bake, and its time. Unity exits with 0, or 1 when a
// bake failed or an export had an error.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static class ShowcaseBatch
    {
        internal const string Folder = "Assets/_TkShowcase";

        public static void Make() => Run(true, true);
        public static void MakeYard() => Run(true, false);
        public static void MakeCourse() => Run(false, true);

        /// <summary>where a package goes: -tkPackage\name, else tests\levels\mod\name of the worktree</summary>
        static string PackageFolder(string name)
        {
            string given = Cli.Get("-tkPackage");
            if (!string.IsNullOrEmpty(given)) return Path.Combine(Path.GetFullPath(given), name);
            string worktree = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", ".."));
            return Path.Combine(worktree, "tests", "levels", "mod", name);
        }

        static void Run(bool yard, bool course)
        {
            int code = 1;
            var log = new List<string>();
            try
            {
                Files.EnsureAssetFolder(Folder);
                if (!LightingBake.SetHighQualityEncoding()) log.Add("note: the High Quality lightmap encoding could not be set through Unity's API; the project's own is used");
                PlayerSettings.colorSpace = ColorSpace.Linear;
                bool ok = true;
                if (yard)
                    ok &= One(log, Folder + "/Yard", f => ShowcaseScene.Yard(f), ShowcaseScene.YardId, true, PackageFolder("showcase"));
                if (course)
                    ok &= One(log, Folder + "/Course", ShowcaseScene.Course, ShowcaseScene.CourseId, false, PackageFolder("showcase_course"));
                code = ok ? 0 : 1;
            }
            catch (Exception e)
            {
                log.Add("failed: " + e);
                Debug.LogException(e);
            }
            finally
            {
                try
                {
                    string dir = Cli.OutDir();
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "showcase.txt"), string.Join("\n", log) + "\n", new UTF8Encoding(false));
                    Debug.Log("[TubeKitTests] showcase:\n" + string.Join("\n", log));
                }
                catch (Exception e) { Debug.LogException(e); }
                try { AssetDatabase.SaveAssets(); } catch (Exception) { }
                // an empty scene last, so the next start of Unity on this project does not open the showcase
                try { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); } catch (Exception) { }
                EditorApplication.Exit(code);
            }
        }

        /// <summary>the lighting settings of the showcase's bakes: modest, so a bake takes minutes, not hours</summary>
        internal static LightingSettings Settings(string name, bool directional) => new LightingSettings
        {
            name = name,
            lightmapper = LightingSettings.Lightmapper.ProgressiveCPU,
            directionalityMode = directional ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional,
            mixedBakeMode = MixedLightingMode.IndirectOnly,
            realtimeGI = false,
            bakedGI = true,
            lightmapResolution = 8f,
            lightmapMaxSize = 1024,
            lightmapPadding = 2,
            directSampleCount = 32,
            indirectSampleCount = 128,
            environmentSampleCount = 64,
            maxBounces = 2,
            lightmapCompression = LightmapCompression.None,
            ao = false,
        };

        static bool One(List<string> log, string folder, Func<string, Scene> build, string id, bool directional, string outDir)
        {
            var started = DateTime.UtcNow;
            var scene = build(folder);
            int objects = 0;
            foreach (var r in scene.GetRootGameObjects()) objects += r.GetComponentsInChildren<Transform>(true).Length;
            log.Add(id + ": built " + objects + " objects in " + Seconds(started));

            Scripts(log, id + " before the bake", scene);
            var baking = DateTime.UtcNow;
            if (!Bake(scene, folder, id, directional)) { log.Add(id + ": the bake did not run"); return false; }
            var maps = LightmapSettings.lightmaps;
            if (maps.Length == 0) { log.Add(id + ": the bake made no lightmap"); return false; }
            log.Add(id + ": baked " + maps.Length + " lightmap(s) of " + maps[0].lightmapColor.width + " x " + maps[0].lightmapColor.height + " ("
                    + maps[0].lightmapColor.format + "), " + (directional ? "Directional" : "Non-Directional") + ", "
                    + (LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0) + " light probes, in " + Seconds(baking));

            Scripts(log, id + " after the bake", scene);
            Diagnose(log, id, scene);

            // the level's picture, as Take Picture draws it, now with the bake
            ShowcaseScene.TakePicture(scene, folder);

            // Unity's own decal preview, in memory only, so the export has no note about the URP renderer's Decal feature
            PageStuff.DecalPreview();
            LevelFixtures.Exported e;
            try
            {
                if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
                e = LevelFixtures.Export(scene, outDir);
            }
            finally { PageStuff.EndDecalPreview(); }
            int errors = 0, warnings = 0, notes = 0;
            foreach (var i in e.Result.Issues)
            {
                if (i.Level == IssueLevel.Error) errors++;
                else if (i.Level == IssueLevel.Warning) warnings++;
                else notes++;
                log.Add("  " + i.Level + ": " + i.Message + (i.Context != null ? " (" + i.Context.name + ")" : ""));
            }
            bool ok = errors == 0 && e.Level != null;
            if (e.Level != null)
                log.Add(id + ": exported " + e.Level.Nodes.Count + " nodes, " + (e.Items != null ? e.Items.Meshes.Count + " meshes, " + e.Items.Materials.Count + " materials" : "")
                        + ", " + errors + " errors, " + warnings + " warnings, " + notes + " notes, into " + outDir);
            else log.Add(id + ": not exported");
            if (!ok) return false;
            File.WriteAllText(Path.Combine(outDir, "reference.json"), Reference(id, maps), new UTF8Encoding(false));
            log.Add(id + ": done in " + Seconds(started));
            return true;
        }

        /// <summary>the components of the scene that are scripts but not TubeKit's, by type: what the export's note "scripts" is about</summary>
        static void Scripts(List<string> log, string when, Scene scene)
        {
            var found = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var r in scene.GetRootGameObjects())
                foreach (var mb in r.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null) { Add(found, "(missing script)", r.name); continue; }
                    var t = mb.GetType();
                    if ((t.Namespace ?? "").StartsWith("TubeKit", StringComparison.Ordinal)) continue;
                    Add(found, t.FullName, mb.name);
                }
            log.Add(when + ": scripts other than TubeKit's: " + (found.Count == 0 ? "none"
                    : string.Join(", ", found.Select(kv => kv.Key + " on " + kv.Value.Count + " (" + string.Join(", ", kv.Value.Take(3)) + ")"))));
        }

        static void Add(SortedDictionary<string, List<string>> d, string key, string name)
        {
            if (!d.TryGetValue(key, out var l)) d[key] = l = new List<string>();
            l.Add(name);
        }

        /// <summary>what the probes' check compares, and what the editor's walkable ground says at each enemy spawn and patrol point</summary>
        static void Diagnose(List<string> log, string id, Scene scene)
        {
            int placed = 0, groups = 0, trees = 0, treeProbes = 0;
            foreach (var r in scene.GetRootGameObjects())
            {
                foreach (var g in r.GetComponentsInChildren<LightProbeGroup>(true))
                    if (g.enabled) { groups++; placed += g.probePositions.Length; }
                foreach (var t in r.GetComponentsInChildren<Terrain>(true))
                {
                    int n = t.terrainData != null ? t.terrainData.treeInstanceCount : 0;
                    trees += n;
                    if (t.bakeLightProbesForTrees) treeProbes += n;
                }
            }
            var lp = LightmapSettings.lightProbes;
            log.Add(id + ": light probes: " + placed + " placed in " + groups + " Light Probe Group(s), " + trees + " trees (" + treeProbes
                    + " with Bake Light Probes For Trees on), " + (lp != null ? lp.count : 0) + " in the bake");
            var nav = NavOverlay.Of(scene);
            foreach (var r in scene.GetRootGameObjects())
                foreach (var s in r.GetComponentsInChildren<TubeKitSpawn>(true))
                {
                    if (s.kind != "enemy") continue;
                    var at = new List<Transform> { s.transform };
                    foreach (Transform c in s.transform) at.Add(c);
                    foreach (var t in at)
                    {
                        var p = t.position;
                        string open = nav.Nearest(p, out var q, out float d) ? F(d) + " m to " + V(q) : "none";
                        string any = nav.NearestAny(p, out var q2, out float d2) ? F(d2) + " m to " + V(q2) : "none";
                        log.Add(id + ": walkable ground at " + s.name + (t == s.transform ? "" : " " + t.name) + " " + V(p) + ": open " + open + ", open or shut " + any);
                    }
                }
        }

        /// <summary>the scene baked with the showcase's lighting settings (saved beside it), saved before and after; false when the bake did not run</summary>
        internal static bool Bake(Scene scene, string folder, string id, bool directional)
        {
            var ls = Settings(id + " Lighting", directional);
            string path = folder + "/" + id + " Lighting.lighting";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(ls, path);
            Lightmapping.lightingSettings = ls;
            EditorSceneManager.SaveScene(scene);
            if (!Lightmapping.Bake()) return false;
            EditorSceneManager.SaveScene(scene);
            return true;
        }

        static string Seconds(DateTime since) => (DateTime.UtcNow - since).TotalSeconds.ToString("0", CultureInfo.InvariantCulture) + " s";

        static string F(float f) => f.ToString("0.#####", CultureInfo.InvariantCulture);
        static string V(Vector3 v) => "[" + F(v.x) + ", " + F(v.y) + ", " + F(v.z) + "]";

        /// <summary>the places reference.json reads, for the suites: (a name, an eye, the point it looks at)</summary>
        internal static (string name, Vector3 eye, Vector3 at)[] Points(string id)
        {
            if (id == ShowcaseScene.CourseId)
                return new[]
                {
                    ("bay floor", new Vector3(0f, 1.6f, 0f), new Vector3(1.5f, 0.1f, 3f)),
                    ("range floor", new Vector3(0f, 1.6f, 0f), new Vector3(-2f, 0f, 7f)),
                    ("backstop", new Vector3(0f, 1.6f, 0f), new Vector3(3f, 1.2f, 28f)),
                };
            return new[]
            {
                ("house wall", new Vector3(-4f, 1.6f, -2f), new Vector3(-10f, 1.6f, 6f)),
                ("pad", new Vector3(-4f, 1.6f, -2f), new Vector3(-9f, 0.15f, 4f)),
                ("room floor", new Vector3(-7.3f, 1.6f, 7.5f), new Vector3(-9f, 0.15f, 11f)),
                ("bay floor", new Vector3(11f, 1.6f, -8f), new Vector3(12f, 0.1f, -3f)),
                ("canopy post", new Vector3(11f, 1.6f, -8f), new Vector3(16.8f, 1.5f, -3.4f)),
            };
        }

        /// <summary>the places of the light probes' light in reference.json</summary>
        internal static Vector3[] ProbePoints(string id) => id == ShowcaseScene.CourseId
            ? new[] { new Vector3(0f, 1.2f, 0f), new Vector3(0f, 1.2f, 12f) }
            : new[] { new Vector3(-8f, 1.2f, 10f), new Vector3(0f, 1.2f, -14f), new Vector3(11f, 1.2f, -5f) };

        /// <summary>the lightmap's value at the points (the first lightmapped mesh each ray hits), and the light probes' light at the probe points</summary>
        static string Reference(string id, LightmapData[] maps)
        {
            Physics.SyncTransforms();
            var read = new Dictionary<int, float[]>();
            var points = new List<string>();
            foreach (var (name, eye, at) in Points(id))
            {
                if (!Physics.Raycast(eye, (at - eye).normalized, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var mr = hit.collider.GetComponent<MeshRenderer>();
                if (mr == null || mr.lightmapIndex < 0 || mr.lightmapIndex >= maps.Length) continue;
                if (!read.TryGetValue(mr.lightmapIndex, out var px)) read[mr.lightmapIndex] = px = LightingBake.Read(maps[mr.lightmapIndex].lightmapColor, true, out _);
                var tex = maps[mr.lightmapIndex].lightmapColor;
                var c = Bilinear(px, tex.width, tex.height, hit.lightmapCoord);
                points.Add("    {\"name\": \"" + name + "\", \"object\": \"" + hit.collider.name + "\", \"eye\": " + V(eye) + ", \"pos\": " + V(hit.point)
                           + ", \"normal\": " + V(hit.normal) + ", \"lightmap\": " + V(new Vector3(c.r, c.g, c.b)) + "}");
            }
            var probes = new List<string>();
            foreach (var at in ProbePoints(id))
            {
                LightProbes.GetInterpolatedProbe(at, null, out var sh);
                var n = new string[27];
                for (int ch = 0; ch < 3; ch++) for (int k = 0; k < 9; k++) n[ch * 9 + k] = F(sh[ch, k]);
                probes.Add("    {\"pos\": " + V(at) + ", \"sh\": [" + string.Join(", ", n) + "]}");
            }
            return "{\n  \"points\": [\n" + string.Join(",\n", points) + "\n  ],\n  \"probes\": [\n" + string.Join(",\n", probes) + "\n  ]\n}\n";
        }

        static Color Bilinear(float[] px, int w, int h, Vector2 uv)
        {
            float fx = uv.x * w - 0.5f, fy = uv.y * h - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, w - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, h - 1);
            int x1 = Mathf.Min(x0 + 1, w - 1), y1 = Mathf.Min(y0 + 1, h - 1);
            float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
            Color P(int x, int y) { int o = (y * w + x) * 4; return new Color(px[o], px[o + 1], px[o + 2]); }
            return Color.Lerp(Color.Lerp(P(x0, y0), P(x1, y0), tx), Color.Lerp(P(x0, y1), P(x1, y1), tx), ty);
        }
    }
}
