// DocShots for the level pages of TubeKit 4 Weenies (docs\weenies\level-*.md) and Test in Game (test-in-game-unity.md):
// the docs level, Yard, in the states the pages leave it, the level's targets, a Scene view on the level, and Test in
// Game before a picture.
//
//   "level":  the docs level's state for the shot (DocShots.LevelFixture). The level is made again for each level shot
//             with TubeKit > Create > Level's own starter (LevelStarter.Make) as Assets/_TkDocs/Rail Kit/Levels/Level.unity,
//             open beside the other scenes, then set as the pages' steps set it:
//               new           as TubeKit > Create > Level makes it: ID Level, no picture
//               yard          level-first.md steps 3 to 7: ID and Display Name Yard, the description, and the picture
//               in-profile    yard, in the profile's Levels, with TubeKit Version 1.0.0 (put back after the shot)
//               dusk          yard, then level-light-sky-fog.md steps 2 to 9: an orange sky, a dark blue ambient light,
//                             fog of the sky's color at 0.02, the sun at 0.4 and orange, and a Point Light at (3, 3, 10)
//               lamp-shadows  dusk, with the lamp's Shadow Type on Hard Shadows (the note about shadows)
//               plate         yard, then level-floors-colliders.md steps 1 to 6: the Ramp and the Steel Plate with its
//                             TubeKit Surface MildSteel_10mm
//               moved-start   yard, then level-start-and-vendo.md steps 2 and 4: the start at (0, 0, -6), the VendO
//                             place at (-2.5, 0, -3.5) turned 135 degrees
//               broken        yard without its Player Start and its picture (the level-checks.md picture)
//               decal         yard, then level-decals.md: the arrow and the caution sign, each a Decal Projector, with
//                             Unity's Decal renderer feature on for the shot only (PageStuff.cs)
//               particles     yard, then level-particles.md: the campfire Particle System; particles-lights with its
//                             Lights module on
//               showcase      the showcase level of level-showcase.md (ShowcaseScene.Yard), baked, its decals drawn
//             A shot without "level" has the level closed and out of the profile.
//   "target": "level:<scene>" is the GameObject with the TubeKit Level, "level:<scene>/<root object>" one of the scene's
//             root objects by name, each with an optional ":<component type name>"
//   "open": "scene" on a level target frames the whole level from "view" [pitch, yaw], with nothing selected
//   "run":  "test" presses the TubeKit window's Test in Game and waits for it (it starts the game on the desktop)
using System;
using System.Collections;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        const string LevelFolder = Fixture + "/Levels", LevelScene = LevelFolder + "/Level.unity";
        const string LevelInProfile = "TubeKitTests.DocShots.LevelInProfile", LevelVersionWas = "TubeKitTests.DocShots.LevelVersion";
        /// <summary>seconds a Test in Game may take before the shot fails</summary>
        const int TestSeconds = 1500;

        /// <summary>the docs level in the shot's state (see the top of this file), or closed and out of the profile for null</summary>
        static void LevelFixture(string state)
        {
            var p = Profile();
            PageStuff.EndDecalPreview();
            var open = SceneManager.GetSceneByPath(LevelScene);
            if (open.IsValid() && open.isLoaded) EditorSceneManager.CloseScene(open, true);
            if (SessionState.GetBool(LevelInProfile, false))
            {
                p.levels.RemoveAll(o => o == null || AssetDatabase.GetAssetPath(o) == LevelScene);
                p.tubeKitVersion = SessionState.GetString(LevelVersionWas, p.tubeKitVersion);
                SessionState.SetBool(LevelInProfile, false);
                EditorUtility.SetDirty(p);
                AssetDatabase.SaveAssetIfDirty(p);
            }
            if (string.IsNullOrEmpty(state)) return;
            CloseOtherLevels();

            if (AssetDatabase.IsValidFolder(LevelFolder)) AssetDatabase.DeleteAsset(LevelFolder);
            // the showcase level of level-showcase.md, built and baked as ShowcaseBatch makes it, in the docs level's place
            if (state == "showcase")
            {
                var sc = ShowcaseScene.Yard(LevelFolder, Path.GetFileNameWithoutExtension(LevelScene));
                if (!ShowcaseBatch.Bake(sc, LevelFolder, ShowcaseScene.YardId, true)) throw new InvalidOperationException("the showcase's bake did not run");
                PageStuff.DecalPreview();
                ExportCache.Bump();
                return;
            }
            PageLevel.Make(LevelScene, state);
            // Unity draws a Decal Projector only with the Decal renderer feature: on for the decal shots, in memory only
            if (state == "decal") PageStuff.DecalPreview();
            if (state == "in-profile")
            {
                SessionState.SetString(LevelVersionWas, p.tubeKitVersion ?? "");
                SessionState.SetBool(LevelInProfile, true);
                p.levels.Add(AssetDatabase.LoadAssetAtPath<SceneAsset>(LevelScene));
                p.tubeKitVersion = LevelExporter.LevelsVersion;
                EditorUtility.SetDirty(p);
                AssetDatabase.SaveAssetIfDirty(p);
            }
            ExportCache.Bump();
        }

        /// <summary>
        /// the TubeKit window's big button for the shot (setup "action": "build", "build-install", or "zip"): the arrow's
        /// choice as the reader has it at that step. It is kept as BuildInstall keeps it and put back when DocShots ends,
        /// so an earlier shot's Make Zip does not show on a later shot's button
        /// </summary>
        static void ActionFixture(string action)
        {
            if (string.IsNullOrEmpty(action)) return;
            int v = action == "build" ? 0 : action == "build-install" ? 1 : action == "zip" ? 2 : -1;
            if (v < 0) throw new ArgumentException("setup.action is build, build-install, or zip, not " + action);
            if (!SessionState.GetBool(BuildActionSaved + ".Kept", false))
            {
                SessionState.SetBool(BuildActionSaved + ".Kept", true);
                SessionState.SetBool(BuildActionSaved + ".Had", EditorPrefs.HasKey(BuildActionKey));
                SessionState.SetInt(BuildActionSaved, EditorPrefs.GetInt(BuildActionKey, 0));
            }
            EditorPrefs.SetInt(BuildActionKey, v);
        }

        static GameObject In(Scene scene, string name) => PageLevel.In(scene, name);

        /// <summary>
        /// closes every other loaded scene that holds a level or a terrain, unsaved changes dropped: Unity opens at its
        /// start the scenes it had open last, such as a fixture's terrain level, and a Scene view draws every loaded
        /// scene, so that terrain lay under the docs level in each picture (first retake of the level pictures)
        /// </summary>
        static void CloseOtherLevels()
        {
            var close = new System.Collections.Generic.List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var s = SceneManager.GetSceneAt(i);
                if (!s.isLoaded || s.path == LevelScene) continue;
                if (s.GetRootGameObjects().Any(g => g.GetComponentInChildren<TubeKitLevel>(true) != null || g.GetComponentInChildren<Terrain>(true) != null))
                    close.Add(s);
            }
            if (close.Count == 0) return;
            if (close.Count >= SceneManager.sceneCount) EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            foreach (var s in close)
            {
                Note("closed the scene " + s.path + ", which holds a level or a terrain, so it draws in no picture");
                EditorSceneManager.CloseScene(s, true);
            }
        }

        /// <summary>Unity's 3D Icons setting as the run found it, while a level scene shot has it off</summary>
        static bool? iconsWere;

        /// <summary>Unity's 3D Icons setting put back, after a level scene shot and when the run ends</summary>
        static void PutBackIcons()
        {
            if (iconsWere == null) return;
            GizmoUtility.use3dIcons = iconsWere.Value;
            iconsWere = null;
        }

        /// <summary>"level:Level", "level:Level/Steel Plate", each with an optional ":Type" -> the object in the open docs level</summary>
        static UnityEngine.Object LevelTarget(string spec)
        {
            var scene = SceneManager.GetSceneByPath(LevelScene);
            if (!scene.IsValid() || !scene.isLoaded) throw new ArgumentException("a level target needs setup.level");
            string rest = spec.Substring("level:".Length), type = null;
            int colon = rest.IndexOf(':');
            if (colon >= 0) { type = rest.Substring(colon + 1); rest = rest.Substring(0, colon); }
            int slash = rest.IndexOf('/');
            GameObject go = slash < 0 ? LevelStarter.FindLevel(scene).gameObject : In(scene, rest.Substring(slash + 1));
            if (type == null) return go;
            foreach (var c in go.GetComponents<Component>())
                if (c != null && c.GetType().Name == type) return c;
            throw new ArgumentException(go.name + " has no " + type);
        }

        /// <summary>a Scene view of its own on the whole docs level, nothing selected, so its markers' gizmos show plain</summary>
        static EditorWindow SceneOnLevel(UnityEngine.Object target, float[] view, float[] frame = null)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            if (go == null) throw new ArgumentException("a level scene shot needs a level target");
            Selection.activeObject = null;
            if (shotScene != null) { try { shotScene.Close(); } catch (Exception) { } }
            var sv = ScriptableObject.CreateInstance<SceneView>();
            sv.titleContent = new GUIContent("Scene");
            sv.Show();
            shotScene = sv;
            sv.drawGizmos = true;
            // icons at one small size: with Unity's 3D icons, a light's icon near the camera covers what the page shows
            if (iconsWere == null) iconsWere = GizmoUtility.use3dIcons;
            GizmoUtility.use3dIcons = false;
            try
            {
                var oc = typeof(EditorWindow).GetProperty("overlayCanvas", Flags)?.GetValue(sv);
                oc?.GetType().GetProperty("overlaysEnabled", Flags)?.SetValue(oc, false);
            }
            catch (Exception) { }
            Bounds? b = null;
            foreach (var r in go.scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Renderer>()))
            {
                if (b == null) b = r.bounds;
                else { var x = b.Value; x.Encapsulate(r.bounds); b = x; }
            }
            sv.rotation = Quaternion.Euler(view != null ? view[0] : 35f, view != null && view.Length > 1 ? view[1] : -30f, 0f);
            // "levelFrame": [x, y, z, size] looks at that point from that far (Unity's Scene view size), for a part of the level
            if (frame != null && frame.Length == 4) sv.LookAt(new Vector3(frame[0], frame[1], frame[2]), sv.rotation, frame[3], false, true);
            else sv.LookAt(b?.center ?? Vector3.zero, sv.rotation, (b?.extents.magnitude ?? 15f) * 0.75f, false, true);
            return sv;
        }

        /// <summary>
        /// the TubeKit window's Test in Game, as the reader presses it: the window's own step, waited for. It refuses when
        /// the example mod has an error or a warning (a warning asks in a dialog box, and no script runs while one is open).
        /// It fails when the test did not end with 0 failed
        /// </summary>
        static IEnumerator RunTest(EditorWindow win, Action<string> failed)
        {
            var profile = Profile();
            var pre = new IssueList();
            pre.AddRange(ProfileGui.Check(profile));
            foreach (var go in profile.items.Where(g => g != null)) pre.AddRange(ItemExporter.Validate(go) ?? new IssueList());
            int errors = pre.CountOf(IssueLevel.Error), warnings = pre.CountOf(IssueLevel.Warning);
            if (errors + warnings > 0)
            {
                failed($"the example mod has {errors} error(s) and {warnings} warning(s), so Test in Game would stop or ask in a dialog box: " +
                       string.Join(" | ", pre.Select(i => i.ToString()).Take(4)));
                yield break;
            }
            var t = win.GetType();
            var outputField = t.GetField("output", Flags);
            var jobField = t.GetField("job", Flags);
            var lineField = t.GetField("testLine", Flags);
            var runStep = t.GetMethod("RunStep", Flags);
            if (outputField == null || jobField == null || lineField == null || runStep == null) { failed("the TubeKit window has no output, job, testLine, or RunStep as DocShots knows them"); yield break; }
            outputField.SetValue(win, "");
            runStep.Invoke(win, new[] { Enum.Parse(runStep.GetParameters()[0].ParameterType, "Test") });
            double start = EditorApplication.timeSinceStartup;
            yield return Frames(5, 0.3, win);
            while (jobField.GetValue(win) != null)
            {
                if (EditorApplication.timeSinceStartup - start > TestSeconds) { failed($"Test in Game did not end in {TestSeconds} s"); yield break; }
                win.Repaint();
                yield return null;
            }
            string line = lineField.GetValue(win) as string ?? "";
            if (!line.EndsWith(" 0 failed.", StringComparison.Ordinal))
                failed("Test in Game did not pass: " + (line.Length > 0 ? line : "no test line") + " | " + LastLines(outputField.GetValue(win) as string, 3));
            else
                Note($"  Test in Game: {Math.Round(EditorApplication.timeSinceStartup - start)} s, {line}");
        }

        static string LastLines(string text, int n)
        {
            var lines = (text ?? "").TrimEnd().Split('\n');
            return string.Join(" | ", lines.Skip(Math.Max(0, lines.Length - n)));
        }

        /// <summary>the seconds the whole run may take: fifteen minutes, and Test in Game's time for each shot that runs it</summary>
        static double RunLimit() => 900 + (shots ?? new System.Collections.Generic.List<Shot>()).Count(s => Str(s.Setup, "run") == "test") * TestSeconds;
    }
}
