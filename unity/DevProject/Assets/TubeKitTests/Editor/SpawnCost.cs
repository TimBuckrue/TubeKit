// What a TubeKit Spawn costs the editor while it is selected, measured on a level of real size. Developer only. Run Unity
// with its window shown (not -batchmode: the windows must draw), with the project's game content list out of the way
// (the measurement gives its own):
//
//   Unity.exe -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.SpawnCost.Run [-tkOut <folder>] [-tkFrames 200]
//
// It builds a level in a new scene, saved as a maker's level is, under Assets/_TkScratch/SpawnCost (its terrain data and
// material beside it), and removed again at the end: a TubeKit Level and a Player Start, a 400 m floor,
// 3,000 boxes with a Mesh Renderer and a Box Collider each in 30 groups, a terrain of 513 x 513 heights, and 60 spawns:
// 20 items, 20 enemies (Guard, Wander, and Patrol with three points, two of each), and 20 course targets. A game content
// list of its own gives the items' sizes and the enemies' profiles. One spawn is selected, its inspector is drawn in a
// window of its own, and a Scene view of its own looks at the level.
//
// Then for each case, after 10 frames and, with an inspector open, once the selection settled (the level's first check
// done and the navigation overlay made, at most 5 s), it runs the frames (200 by default), one per editor update, so Unity's
// change events are delivered between them as when a maker works. Each frame it makes the case's change, then draws the
// inspector and the Scene view at once (EditorWindow.RepaintImmediately) and times each. The cases:
//   baseline          nothing selected, the Scene view with its gizmos off: what the scene itself costs
//   idle              the spawn selected, nothing changing
//   drag              the spawn selected and moved a little each frame, recorded as a handle's drag is
//   type              the spawn selected and its Respawn field changed each frame, as typing does
//   other             the spawn selected and another object of the level moved each frame
//   level-other       the TubeKit Level selected and another object moved each frame (its inspector checks the level too)
// Per case it writes the milliseconds per draw of the inspector and of the Scene view (mean, 95th percentile, most),
// and the counts over the frames (EditorCost): the level's check (LevelPass) runs, the check cache thrown away, the
// navigation's collider signatures and mesh builds, looks at the content list's file, reads of the mod's items, and
// searches for the TubeKit Level, the bytes allocated per frame, Unity's change events by kind, and the objects there
// are before and after. Then, with the inspector open, it stops changing and draws on until the level's problems on
// screen are current (LevelChecks), and counts the checks and navigation builds that took. At the end it weighs each
// case against its budget (no level check or navigation build during the draws, the inspector under 3 ms and the Scene
// view within 2 or 3 ms of the baseline, one check and at most one build after the changes settle) and writes PASS or
// FAIL for each. Written to <tkOut>\spawn_cost.txt (default <project>\TubeKitTestOut), then Unity quits.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.DevTests
{
    public static class SpawnCost
    {
        const int Settle = 10;
        static readonly string[] CaseNames = { "baseline", "idle", "drag", "type", "other", "level-other" };

        static int frames = 200, caseIndex, frame;
        static Scene scene;
        static TubeKitLevel level;
        static TubeKitSpawn selected;
        static Transform other;
        static SpawnCostInspector inspector;
        static SceneView view;
        static MethodInfo repaintNow;
        static global::Unity.Profiling.ProfilerRecorder gcRecorder;
        static long gcBytes;
        static int settleFrames, passesAtSettle, buildsAtSettle;
        static double settleStart, baselineView = -1, caseStart;
        static bool settling;
        static readonly List<string> verdicts = new List<string>();
        static readonly StringBuilder report = new StringBuilder();
        static readonly List<double> inspectorMs = new List<double>(), viewMs = new List<double>();
        static readonly Dictionary<string, int> events = new Dictionary<string, int>();
        static int objectsBefore;
        static string outFile;

        /// <summary>the batch entry: builds the level, then measures on the editor's updates, writes the file, and quits</summary>
        public static void Run()
        {
            try
            {
                int.TryParse(Cli.Get("-tkFrames") ?? "200", out frames);
                if (frames < 10) frames = 200;
                string dir = Cli.Get("-tkOut") ?? Path.Combine(Ctx.ProjectFolder, "TubeKitTestOut");
                Directory.CreateDirectory(dir);
                outFile = Path.Combine(dir, "spawn_cost.txt");
                repaintNow = typeof(EditorWindow).GetMethod("RepaintImmediately", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                // the managed bytes allocated in each editor frame, as Unity's profiler counts them
                gcRecorder = global::Unity.Profiling.ProfilerRecorder.StartNew(global::Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
                report.AppendLine("TubeKit Spawn: what the editor spends while a spawn is selected");
                report.AppendLine($"Unity {Application.unityVersion}, {DateTime.Now:yyyy-MM-dd HH:mm}, {frames} frames per case, allocations {(gcRecorder.Valid ? "by the profiler's GC Allocated In Frame" : "not measured (the profiler counter is not there)")}");
                var clock = Stopwatch.StartNew();
                Build(dir);
                report.AppendLine($"The level: built in {clock.ElapsedMilliseconds} ms: {Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Count(c => c.gameObject.scene == scene)} colliders, "
                                  + $"{Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Count(r => r.gameObject.scene == scene)} renderers, a terrain of 513 x 513, "
                                  + $"{Object.FindObjectsByType<TubeKitSpawn>(FindObjectsSortMode.None).Count(s => s.gameObject.scene == scene)} spawns");
                report.AppendLine();
                ObjectChangeEvents.changesPublished += OnChanges;
                caseIndex = 0;
                frame = -Settle;
                StartCase();
                EditorApplication.update += Tick;
            }
            catch (Exception e)
            {
                report.AppendLine("The measurement stopped: " + e);
                Finish(1);
            }
        }

        // ------------------------------------------------------------------------------------------------ the level
        const string Scratch = "Assets/_TkScratch/SpawnCost";

        static void Build(string dir)
        {
            // the editor starts on an untitled scene: a new scene alone, as the dev project's other batch methods do
            scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(Scratch)) AssetDatabase.DeleteAsset(Scratch);
            if (!AssetDatabase.IsValidFolder("Assets/_TkScratch")) AssetDatabase.CreateFolder("Assets", "_TkScratch");
            AssetDatabase.CreateFolder("Assets/_TkScratch", "SpawnCost");
            var rnd = new System.Random(7);
            var levelGo = new GameObject("Level");
            level = levelGo.AddComponent<TubeKitLevel>();
            level.id = "CostYard";
            level.displayName = "Cost Yard";
            new GameObject("Player Start").AddComponent<TubeKitPlayerStart>();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(400f, 1f, 400f);
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard")) { name = "Cost box" };
            AssetDatabase.CreateAsset(mat, Scratch + "/Cost box.mat");
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = cube.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(cube);
            for (int g = 0; g < 30; g++)
            {
                var group = new GameObject("Group " + (g + 1)).transform;
                for (int k = 0; k < 100; k++)
                {
                    var go = new GameObject("Box " + (g * 100 + k + 1));
                    go.transform.SetParent(group, false);
                    float x = -170f + (g % 6) * 60f + (k % 10) * 5.5f, z = -170f + (g / 6) * 60f + (k / 10) * 5.5f;
                    float h = 0.5f + (float)rnd.NextDouble() * 3f;
                    go.transform.position = new Vector3(x, h / 2f, z);
                    go.transform.localScale = new Vector3(1.5f, h, 1.5f);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    go.AddComponent<BoxCollider>();
                }
            }
            other = GameObject.Find("Box 1500").transform;
            var data = new TerrainData { heightmapResolution = 513, size = new Vector3(200f, 20f, 200f) };
            var heights = new float[513, 513];
            for (int y = 0; y < 513; y++)
                for (int x = 0; x < 513; x++) heights[y, x] = 0.1f * Mathf.PerlinNoise(x * 0.02f, y * 0.02f);
            data.SetHeights(0, 0, heights);
            AssetDatabase.CreateAsset(data, Scratch + "/Cost terrain.asset");
            var terrain = Terrain.CreateTerrainGameObject(data);
            terrain.transform.position = new Vector3(200f, 0f, -100f);

            var items = new[] { "extref://footlong.base/Item/Target_PopSteelPlate20cm", "extref://footlong.base/AK74", "extref://footlong.base/Item/Target_PopSteelPepper",
                                "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd" };
            var profiles = new[] { "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee", "extref://footlong.base/SosigProfile/SProfile_SoSecGuard_T0" };
            var listing = new StringBuilder("{\"format\": 1, \"kind\": \"tubekit-content\", \"kinds\": {\"items\": [");
            for (int k = 0; k < items.Length; k++)
                listing.Append(k > 0 ? ", " : "").Append("{\"id\": \"" + items[k] + "\", \"name\": \"" + items[k].Substring(items[k].LastIndexOf('/') + 1) + "\", \"source\": \"game\", \"bounds\": [0, 0.3, 0, 0.3, 0.6, 0.2]}");
            listing.Append("], \"sosig-profiles\": [");
            for (int k = 0; k < profiles.Length; k++)
                listing.Append(k > 0 ? ", " : "").Append("{\"id\": \"" + profiles[k] + "\", \"name\": \"P" + k + "\", \"source\": \"game\", \"family\": \"" + (k == 0 ? "Greydog" : "SoSec") + "\", \"spawnable\": true}");
            listing.Append("]}, \"complete\": true}");
            string listingFile = Path.Combine(dir, "spawn_cost_content.json");
            File.WriteAllText(listingFile, listing.ToString());
            SpawnContent.PathOverride = listingFile;
            SpawnContent.Reload();

            var spawns = new GameObject("Spawns").transform;
            string[] targetTypes = { "paper", "steel", "spinner", "animated", "noShoot", "plinth", "climb" };
            for (int k = 0; k < 60; k++)
            {
                var go = new GameObject("Spawn " + (k + 1));
                go.transform.SetParent(spawns, false);
                go.transform.position = new Vector3(-20f + (k % 10) * 4f, 0f, 20f + (k / 10) * 4f);
                var s = go.AddComponent<TubeKitSpawn>();
                if (k < 20)
                {
                    s.kind = "item";
                    s.item = items[k % items.Length];
                }
                else if (k < 40)
                {
                    s.kind = "enemy";
                    s.enemy = profiles[k % profiles.Length];
                    s.behavior = (SpawnBehavior)(k % 3);
                    s.count = 2;
                    if (s.behavior == SpawnBehavior.Patrol)
                        for (int p = 0; p < 3; p++)
                        {
                            var pt = new GameObject("Point " + (p + 1)).transform;
                            pt.SetParent(go.transform, false);
                            pt.localPosition = new Vector3(p * 2f, 0f, 3f);
                        }
                }
                else
                {
                    s.kind = "courseTarget";
                    s.targetType = targetTypes[k % targetTypes.Length];
                }
                if (k == 25) selected = s;
            }

            if (!EditorSceneManager.SaveScene(scene, Scratch + "/CostYard.unity")) throw new InvalidOperationException("the level's scene could not be saved");
            scene = SceneManager.GetSceneByPath(Scratch + "/CostYard.unity");

            inspector = ScriptableObject.CreateInstance<SpawnCostInspector>();
            inspector.titleContent = new GUIContent("Spawn cost");
            inspector.Show();
            inspector.position = new Rect(60, 60, 520, 800);
            view = ScriptableObject.CreateInstance<SceneView>();
            view.titleContent = new GUIContent("Scene");
            view.Show();
            view.position = new Rect(600, 60, 1000, 700);
            view.LookAt(new Vector3(0f, 0f, 30f), Quaternion.Euler(35f, 0f, 0f), 40f, false, true);
            ExportCache.Bump();
        }

        // ------------------------------------------------------------------------------------------------ the cases
        static string Case => CaseNames[caseIndex];

        static void StartCase()
        {
            caseStart = EditorApplication.timeSinceStartup;
            Object target = Case == "baseline" ? null : Case == "level-other" ? (Object)level : selected;
            Selection.activeObject = target is Component c ? c.gameObject : target;
            if (inspector.Inspector != null) Object.DestroyImmediate(inspector.Inspector);
            inspector.Inspector = target != null ? UnityEditor.Editor.CreateEditor(target) : null;
            view.drawGizmos = Case != "baseline";
        }

        static void Change()
        {
            switch (Case)
            {
                case "drag":
                    Undo.RecordObject(selected.transform, "Move");
                    selected.transform.position += new Vector3((frame % 2 == 0 ? 1f : -1f) * 0.05f, 0f, 0.01f);
                    break;
                case "type":
                    var so = new SerializedObject(selected);
                    so.FindProperty("respawn").floatValue = 5f + (frame % 50);
                    so.ApplyModifiedProperties();
                    break;
                case "other":
                case "level-other":
                    Undo.RecordObject(other, "Move");
                    other.position += new Vector3(0f, 0f, frame % 2 == 0 ? 0.05f : -0.05f);
                    break;
            }
        }

        static void Tick()
        {
            try
            {
                if (settling)
                {
                    // the changes stopped: the editor's own update runs the check once they settled, then the list is current
                    settleFrames++;
                    repaintNow.Invoke(view, null);
                    if (inspector.Inspector != null) repaintNow.Invoke(inspector, null);
                    double waited = EditorApplication.timeSinceStartup - settleStart;
                    if (!LevelChecks.Current(level) && waited < 3.0) return;
                    settling = false;
                    WriteSettle(waited);
                    NextCase();
                    return;
                }
                // a selection settles first: its first check and the navigation overlay made, before any frame is counted
                if (frame == 0 && inspector.Inspector != null && !(LevelChecks.Current(level) && NavOverlay.Current(scene))
                    && EditorApplication.timeSinceStartup - caseStart < 5.0)
                {
                    repaintNow.Invoke(inspector, null);
                    repaintNow.Invoke(view, null);
                    return;
                }
                if (frame == 0)
                {
                    EditorCost.Reset();
                    events.Clear();
                    inspectorMs.Clear();
                    viewMs.Clear();
                    objectsBefore = Resources.FindObjectsOfTypeAll<Object>().Length;
                    gcBytes = 0;
                }
                if (frame > 0 && gcRecorder.Valid) gcBytes += gcRecorder.LastValue;
                Change();
                if (inspector.Inspector != null)
                {
                    var t = Stopwatch.StartNew();
                    repaintNow.Invoke(inspector, null);
                    if (frame >= 0) inspectorMs.Add(t.Elapsed.TotalMilliseconds);
                }
                var v = Stopwatch.StartNew();
                repaintNow.Invoke(view, null);
                if (frame >= 0) viewMs.Add(v.Elapsed.TotalMilliseconds);
                frame++;
                if (frame < frames) return;
                Write();
                if (inspector.Inspector != null)
                {
                    settling = true;
                    settleFrames = 0;
                    settleStart = EditorApplication.timeSinceStartup;
                    passesAtSettle = EditorCost.LevelPasses;
                    buildsAtSettle = EditorCost.NavBuilds;
                    return;
                }
                NextCase();
            }
            catch (Exception e)
            {
                EditorApplication.update -= Tick;
                report.AppendLine("The measurement stopped in the case " + Case + ": " + (e.InnerException ?? e));
                Finish(1);
            }
        }

        static void NextCase()
        {
            caseIndex++;
            if (caseIndex >= CaseNames.Length)
            {
                EditorApplication.update -= Tick;
                report.AppendLine("== the budgets");
                foreach (var v in verdicts) report.AppendLine("  " + v);
                report.AppendLine(verdicts.Any(v => v.StartsWith("FAIL", StringComparison.Ordinal)) ? "Some budgets were missed." : "Every budget was kept.");
                Finish(0);
                return;
            }
            frame = -Settle;
            StartCase();
        }

        static void Budget(bool ok, string what) => verdicts.Add((ok ? "PASS " : "FAIL ") + Case + ": " + what);

        static void WriteSettle(double waited)
        {
            int passes = EditorCost.LevelPasses - passesAtSettle, builds = EditorCost.NavBuilds - buildsAtSettle;
            bool changed = Case != "idle";
            report.AppendLine($"  after the changes stopped: the list was current {waited:F2} s later ({settleFrames} frames), level checks {passes}, navigation mesh builds {builds}");
            report.AppendLine();
            if (changed)
            {
                Budget(passes == 1, $"one level check after the changes settled ({passes})");
                Budget(builds <= 1, $"at most one navigation build after the changes settled ({builds})");
                Budget(waited < 3.0, $"the list current after the changes settled ({waited:F2} s)");
            }
            else Budget(passes == 0, $"no level check with nothing changing ({passes})");
            File.WriteAllText(outFile, report.ToString());
        }

        static void OnChanges(ref ObjectChangeEventStream stream)
        {
            if (frame < 0) return;
            for (int i = 0; i < stream.length; i++)
            {
                string k = stream.GetEventType(i).ToString();
                events[k] = events.TryGetValue(k, out int n) ? n + 1 : 1;
            }
        }

        static string Ms(List<double> list)
        {
            if (list.Count == 0) return "not drawn";
            var s = list.OrderBy(x => x).ToList();
            return $"mean {list.Average():F2} ms, 95th percentile {s[(int)(s.Count * 0.95) - 1 < 0 ? 0 : (int)(s.Count * 0.95) - 1]:F2} ms, most {s[s.Count - 1]:F2} ms";
        }

        static void Write()
        {
            long bytes = gcBytes;
            int objectsAfter = Resources.FindObjectsOfTypeAll<Object>().Length;
            report.AppendLine("== " + Case + $" ({frames} frames)");
            report.AppendLine("  inspector draw: " + Ms(inspectorMs));
            report.AppendLine("  Scene view draw: " + Ms(viewMs));
            report.AppendLine($"  level checks (LevelPass) run: {EditorCost.LevelPasses}, check cache thrown away: {EditorCost.CacheBumps}");
            report.AppendLine($"  navigation: collider signatures {EditorCost.NavSignatures}, mesh builds {EditorCost.NavBuilds}");
            report.AppendLine($"  content list file looked at: {EditorCost.ContentFileChecks}, mod items read from the profiles: {EditorCost.OwnItemReads}, TubeKit Level searched for: {EditorCost.FindLevels}");
            if (gcRecorder.Valid) report.AppendLine($"  allocated: {bytes / 1024.0 / frames:F1} KB per frame ({bytes / 1024.0 / 1024.0:F1} MB in all)");
            report.AppendLine("  change events: " + (events.Count == 0 ? "none" : string.Join(", ", events.OrderBy(kv => kv.Key).Select(kv => kv.Key + " " + kv.Value))));
            report.AppendLine($"  objects: {objectsBefore} before, {objectsAfter} after ({objectsAfter - objectsBefore:+#;-#;0})");
            File.WriteAllText(outFile, report.ToString());
            double view = viewMs.Count > 0 ? viewMs.Average() : 0, insp = inspectorMs.Count > 0 ? inspectorMs.Average() : 0;
            if (Case == "baseline") { baselineView = view; report.AppendLine(); return; }
            Budget(EditorCost.LevelPasses == 0, $"no level check during the {frames} draws ({EditorCost.LevelPasses})");
            Budget(EditorCost.NavBuilds == 0, $"no navigation build during the draws ({EditorCost.NavBuilds})");
            if (Case == "idle")
            {
                Budget(view - baselineView <= 2.0, $"the Scene view within 2 ms of the baseline ({view:F2} ms, baseline {baselineView:F2})");
                Budget(EditorCost.NavSignatures == 0, $"no collider signature with nothing changing ({EditorCost.NavSignatures})");
                Budget(EditorCost.FindLevels == 0, $"no search for the TubeKit Level ({EditorCost.FindLevels})");
                Budget(EditorCost.ContentFileChecks <= frames / 10 + 2, $"the content list's file looked at about once a second at most ({EditorCost.ContentFileChecks})");
            }
            else
            {
                Budget(insp < 3.0, $"the inspector draw under 3 ms while the change goes on ({insp:F2} ms)");
                Budget(view - baselineView <= 3.0, $"the Scene view within 3 ms of the baseline while the change goes on ({view:F2} ms, baseline {baselineView:F2})");
            }
        }

        static void Finish(int code)
        {
            try
            {
                if (gcRecorder.Valid) gcRecorder.Dispose();
                ObjectChangeEvents.changesPublished -= OnChanges;
                SpawnContent.PathOverride = null;
                SpawnContent.Reload();
                File.WriteAllText(outFile ?? Path.Combine(Ctx.ProjectFolder, "spawn_cost.txt"), report.ToString());
                Debug.Log("[SpawnCost] written: " + outFile);
            }
            catch (Exception e) { Debug.LogException(e); }
            if (inspector != null) inspector.Close();
            if (view != null) view.Close();
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (AssetDatabase.IsValidFolder(Scratch)) AssetDatabase.DeleteAsset(Scratch);
            }
            catch (Exception e) { Debug.LogException(e); }
            if (!Cli.Has("-tkKeep")) EditorApplication.Exit(code);
        }
    }
}
