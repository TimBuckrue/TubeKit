// Entry points for unattended runs:
//   Unity.exe -batchmode -projectPath <DevProject> -executeMethod TubeKit.Unity.DevTests.Batch.<name> [-tk arguments]
// Each one catches everything, writes what it found into the out folder (-tkOut, default <project>\TubeKitTestOut), and
// exits Unity with 0 or 1. Unity is never left running.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static class Batch
    {
        static void Exit(int code)
        {
            try { AssetDatabase.SaveAssets(); } catch (Exception) { }
            EditorApplication.Exit(code);
        }

        static void WriteLines(string file, IEnumerable<string> lines)
        {
            string dir = Cli.OutDir();
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, file), string.Join("\n", lines) + "\n", new UTF8Encoding(false));
        }

        /// <summary>Only proves that every assembly compiled: Unity does not get here when one did not.</summary>
        public static void CompileCheck()
        {
            Debug.Log("[TubeKitTests] compiled: " + typeof(TubeKit.Unity.TubeKitItem).Assembly.GetName().Name + ", "
                      + typeof(TubeKit.Unity.Editor.Issue).Assembly.GetName().Name);
            EditorApplication.Exit(0);
        }

        /// <summary>Every test. -tkOut folder, -tkOnly part[,part], -tkKeep, -tkFixture folder[,folder].</summary>
        public static void RunTests()
        {
            int code = 1;
            string outDir = Cli.OutDir();
            var results = new List<TestResult>();
            string runError = null;
            try
            {
                results = Runner.Run(outDir, Cli.List("-tkOnly"), Cli.Has("-tkKeep"));
                code = results.Count > 0 && results.All(r => r.Passed) ? 0 : 1;
                if (results.Count == 0) runError = "no test matched -tkOnly";
            }
            catch (Exception e)
            {
                runError = e.ToString();
                Debug.LogError("[TubeKitTests] the run failed: " + e);
                code = 1;
            }
            finally
            {
                try
                {
                    string summary = Runner.Write(outDir, results, runError);
                    Debug.Log("[TubeKitTests] " + summary);
                }
                catch (Exception e) { Debug.LogError("[TubeKitTests] the results could not be written: " + e); code = 1; }
                Exit(code);
            }
        }

        /// <summary>
        /// Makes Field Kit, Rail Bits, Work Light, Sidearm, Carbine, Own Cartridge, and Shaped Sidearm under
        /// Assets/_TkMods, each with its profile, and checks every profile and item. Shaped Sidearm's left hands are
        /// mirrored from the project's hand sheet: without it the run fails and says which command reads it. Writes
        /// make_test_mods.txt.
        /// </summary>
        public static void MakeTestMods()
        {
            var log = new List<string>();
            int code = 1;
            try
            {
                var profiles = TestMods.MakeAll(log);
                bool errors = TestMods.Failures.Count > 0;
                foreach (var p in profiles)
                {
                    var issues = ModBuild.Check(p);
                    foreach (var i in issues) log.Add(p.modName + ": profile: " + i);
                    errors |= issues.HasErrors;
                    foreach (var item in p.items)
                        errors |= item == null || ItemExporter.Validate(item).HasErrors;
                    log.Add(p.modName + ": " + AssetDatabase.GetAssetPath(p));
                }
                code = errors ? 1 : 0;
                log.Add(errors ? "made, with errors" : "made");
            }
            catch (Exception e)
            {
                log.Add("failed: " + e);
                Debug.LogError("[TubeKitTests] MakeTestMods failed: " + e);
            }
            finally
            {
                try { WriteLines("make_test_mods.txt", log); } catch (Exception e) { Debug.LogError(e); }
                Debug.Log("[TubeKitTests] MakeTestMods:\n" + string.Join("\n", log));
                Exit(code);
            }
        }

        /// <summary>-tkPackage folder (a converted package) or -tkFrom path (a first-game mod). Writes import_first_game.txt.</summary>
        public static void ImportFirstGame()
        {
            var log = new List<string>();
            int code = 1;
            try
            {
                string from = Cli.Get("-tkFrom"), package = Cli.Get("-tkPackage");
                if (string.IsNullOrEmpty(from) && string.IsNullOrEmpty(package))
                    throw new ArgumentException("Give -tkPackage <converted package folder> or -tkFrom <first-game mod>.");
                var p = TestMods.ImportFirstGame(from, package, log);
                var issues = ModBuild.Check(p);
                foreach (var i in issues) log.Add("profile: " + i);
                log.Add("profile: " + AssetDatabase.GetAssetPath(p));
                code = issues.HasErrors ? 1 : 0;
            }
            catch (Exception e)
            {
                log.Add("failed: " + e);
                Debug.LogError("[TubeKitTests] ImportFirstGame failed: " + e);
            }
            finally
            {
                try { WriteLines("import_first_game.txt", log); } catch (Exception e) { Debug.LogError(e); }
                Debug.Log("[TubeKitTests] ImportFirstGame:\n" + string.Join("\n", log));
                Exit(code);
            }
        }

        /// <summary>-tkProfile (asset path, file name, mod name, or GUID) -tkStep export|build|install|package|test.</summary>
        public static void RunProfile()
        {
            int code = 1;
            string name = Cli.Get("-tkProfile") ?? "";
            string stepText = (Cli.Get("-tkStep") ?? "build").ToLowerInvariant();
            string tag = Files.Safe(name.Length == 0 ? "none" : Path.GetFileNameWithoutExtension(name)).Replace(' ', '_') + "_" + stepText;
            var j = new JsonOut();
            var txt = new List<string>();
            j.Begin();
            j.Key("profile").Str(name);
            j.Key("step").Str(stepText);
            try
            {
                var profile = TestMods.Find(name);
                if (profile == null) throw new ArgumentException("No profile matches -tkProfile " + name + ".");
                tag = Files.Safe(profile.modName).Replace(' ', '_') + "_" + stepText;
                ModStep step;
                switch (stepText)
                {
                    case "export": step = ModStep.Export; break;
                    case "build": step = ModStep.Build; break;
                    case "install": step = ModStep.Install; break;
                    case "package": step = ModStep.Package; break;
                    case "test": step = ModStep.Test; break;
                    default: throw new ArgumentException("-tkStep is export, build, install, package, or test.");
                }
                var lines = new List<string>();
                var r = step == ModStep.Export ? ModBuild.Prepare(profile) : ModBuild.Run(profile, step, l => { lines.Add(l); Debug.Log("[tool] " + l); });
                if (r == null) throw new InvalidOperationException("ModBuild returned no result.");
                j.Key("asset").Str(AssetDatabase.GetAssetPath(profile));
                j.Key("ok").Bool(r.Ok);
                j.Key("failedAt").Str(r.Ok ? null : r.FailedAt.ToString());
                j.Key("buildFolder").Str(r.BuildFolder);
                j.Key("zip").Str(r.ZipPath);
                j.Key("issues").BeginList();
                foreach (var i in r.Issues)
                {
                    j.Begin();
                    j.Key("level").Str(i.Level.ToString());
                    j.Key("item").Str(i.ItemId);
                    j.Key("message").Str(i.Message);
                    j.Key("path").Str(i.Path);
                    j.Key("object").Str(i.Context ? i.Context.name : null);
                    j.End();
                }
                j.EndList();
                j.Key("testsPassed").Num(r.TestsPassed);
                j.Key("testsFailed").Num(r.TestsFailed);
                j.Key("testLines").Strs(r.TestLines);
                j.Key("log").Str(r.Log);
                txt.Add(profile.modName + " " + stepText + ": " + (r.Ok ? "ok" : "failed at " + r.FailedAt));
                txt.Add("build folder: " + r.BuildFolder);
                if (!string.IsNullOrEmpty(r.ZipPath)) txt.Add("zip: " + r.ZipPath);
                foreach (var i in r.Issues) txt.Add(i.ToString());
                if (step == ModStep.Test) txt.Add("tests: " + r.TestsPassed + " passed, " + r.TestsFailed + " failed");
                txt.AddRange(r.TestLines);
                txt.Add("---- log");
                txt.Add(r.Log ?? "");
                code = r.Ok ? 0 : 1;
            }
            catch (Exception e)
            {
                j.Key("ok").Bool(false);
                j.Key("exception").Str(e.ToString());
                txt.Add("failed: " + e);
                Debug.LogError("[TubeKitTests] RunProfile failed: " + e);
            }
            finally
            {
                j.End();
                try
                {
                    string dir = Cli.OutDir();
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "profile_" + tag + ".json"), j.ToString(), new UTF8Encoding(false));
                    File.WriteAllText(Path.Combine(dir, "profile_" + tag + ".txt"), string.Join("\n", txt) + "\n", new UTF8Encoding(false));
                }
                catch (Exception e) { Debug.LogError(e); }
                Debug.Log("[TubeKitTests] RunProfile " + tag + ": " + (code == 0 ? "ok" : "failed"));
                Exit(code);
            }
        }

        /// <summary>
        /// Test in Game on the gun pages' guns, made in the editor as the pages make them, in a scratch mod that is
        /// deleted again (PageGunsTest.cs). Starts the game. -tkOut folder, -tkKeep, -tkRepo folder. Writes
        /// guns_in_game.txt, one line per check, and exits 0 only when every check and every page's PASS line passed.
        /// </summary>
        public static void GunsInGame()
        {
            int code = 1;
            try { code = PageGunsTest.Run(); }
            catch (Exception e) { Debug.LogError("[TubeKitTests] GunsInGame failed: " + e); }
            finally
            {
                Debug.Log("[TubeKitTests] GunsInGame: exit " + code);
                Exit(code);
            }
        }

        /// <summary>
        /// Test in Game on mods made in Unity as the pages make them: a VendO button and a level of the profile, and Code
        /// Own Source (PageGunsTest.cs). Starts the game. -tkOut folder, -tkKeep, -tkRepo folder. Writes
        /// unity_mods_in_game.txt, one line per check, and exits 0 only when every check and every page's PASS line passed.
        /// </summary>
        public static void UnityModsInGame()
        {
            int code = 1;
            try { code = PageGunsTest.RunUnityMods(); }
            catch (Exception e) { Debug.LogError("[TubeKitTests] UnityModsInGame failed: " + e); }
            finally
            {
                Debug.Log("[TubeKitTests] UnityModsInGame: exit " + code);
                Exit(code);
            }
        }

        // ------------------------------------------------------------------------------------------ screenshots
        // For a run with a window (not -batchmode): PNGs of the TubeKit window, the inspectors, the picture window, the
        // import dialog, and the Scene view with an attachment's gizmos. Then a gun's: the TubeKit Firearm and TubeKit
        // Part inspectors of the starter pistol, the profile's definitions, and the Scene view with the template's sheet
        // drawn, from -tkSheets <folder> (default: the sample sheets in tests\sheets\vectors). Unity may reload its scripts after it called
        // the entry point, which empties every static field, so the place in the list is kept in SessionState and the
        // run is picked up again after a reload.
        const string ShotActive = "TubeKitTests.Shots.Active", ShotAt = "TubeKitTests.Shots.Index", ShotNotes = "TubeKitTests.Shots.Notes",
                     ShotT0 = "TubeKitTests.Shots.Start";

        sealed class Shot
        {
            internal string File;
            internal Func<EditorWindow> Open;
            /// <summary>When set: the picture is taken only once this says so (or after MaxWait seconds).</summary>
            internal Func<EditorWindow, bool> Ready;
            internal double MaxWait = 240;
        }

        static List<Shot> shots;
        static int frames;
        static EditorWindow current;
        static double shotStarted;
        static GameObject sceneCopy;
        static double readyAt = -1;

        static void ShotNote(string line)
        {
            SessionState.SetString(ShotNotes, SessionState.GetString(ShotNotes, "") + line + "\n");
        }

        public static void Screenshots()
        {
            SessionState.SetBool(ShotActive, true);
            SessionState.SetInt(ShotAt, 0);
            SessionState.SetString(ShotNotes, "");
            SessionState.SetFloat(ShotT0, (float)EditorApplication.timeSinceStartup);
            TemplateSheets.FolderOverride = TemplateShots.SheetFolder();
            ShotNote("sheets: " + TemplateSheets.Folder);
            if (Application.isBatchMode) ShotNote("note: Unity runs in batch mode, so the windows are not drawn and the pictures are empty");
            Debug.Log("[TubeKitTests] Screenshots: started");
            ArmShots();
        }

        [InitializeOnLoadMethod]
        static void ResumeShots()
        {
            if (SessionState.GetBool(ShotActive, false)) EditorApplication.delayCall += ArmShots;
        }

        static void ArmShots()
        {
            try
            {
                var fieldKit = TestMods.Find("tubekit.test.fieldkit");
                if (fieldKit == null)
                {
                    var made = new List<string>();
                    TestMods.MakeAll(made);
                    fieldKit = TestMods.Find("tubekit.test.fieldkit");
                }
                if (fieldKit == null) throw new InvalidOperationException("The Field Kit profile could not be made.");
                var workLight = TestMods.Find("tubekit.test.worklight");
                var railBits = TestMods.Find("tubekit.test.railbits");
                GameObject canteen = null, lamp = null, cover = null;
                foreach (var g in fieldKit.items) if (g != null && g.name == "Canteen") canteen = g;
                if (workLight != null) foreach (var g in workLight.items) if (g != null) lamp = g;
                if (railBits != null) foreach (var g in railBits.items) if (g != null && g.name == "RailCover") cover = g;
                Type inspector = typeof(EditorWindow).Assembly.GetType("UnityEditor.InspectorWindow");

                shots = new List<Shot>();
                shots.Add(new Shot { File = "window_tubekit.png", Open = () => { Selection.activeObject = fieldKit; return Place(TubeKitWindow.Open(fieldKit), 760, 980); } });
                // the first Properties window of a session is not on the screen yet when its picture is taken: one to warm up
                if (canteen != null) shots.Add(new Shot { File = "_warmup.png", Open = () => OpenProperties(canteen, 520, 600) });
                if (canteen != null) shots.Add(new Shot { File = "inspector_item_prop.png", Open = () => OpenProperties(canteen, 520, 1180) });
                if (lamp != null) shots.Add(new Shot { File = "inspector_item_rail_light.png", Open = () => OpenProperties(lamp, 520, 1300) });
                shots.Add(new Shot { File = "inspector_profile.png", Open = () => OpenProperties(fieldKit, 520, 760) });
                // the real thing: Test in Game pressed in the window, the game runs on the desktop, and the window shows
                // the result and the pictures the test took
                if (workLight != null && Cli.Has("-tkShotTest"))
                    shots.Add(new Shot
                    {
                        File = "window_tubekit_after_test.png", MaxWait = 300,
                        Open = () =>
                        {
                            var w = Place(TubeKitWindow.Open(workLight), 760, 1240);
                            var run = typeof(TubeKitWindow).GetMethod("RunStep", BindingFlags.Instance | BindingFlags.NonPublic);
                            EditorApplication.delayCall += () => run.Invoke(w, new object[] { ModStep.Test });
                            return w;
                        },
                        Ready = w =>
                        {
                            const BindingFlags f = BindingFlags.Instance | BindingFlags.NonPublic;
                            var job = typeof(TubeKitWindow).GetField("job", f).GetValue(w);
                            var pics = typeof(TubeKitWindow).GetField("pictures", f).GetValue(w) as List<string>;
                            bool done = job == null && pics != null && pics.Count > 0;
                            if (done) { w.Focus(); w.Repaint(); }
                            return done;
                        },
                    });
                if (canteen != null) shots.Add(new Shot { File = "window_picture.png", Open = () => { Selection.activeObject = canteen; return Place(PictureWindow.Open(canteen), 760, 620); } });
                shots.Add(new Shot { File = "dialog_import_h3vr.png", Open = () => OpenByName("H3vrImportDialog") });

                // a gun made from a template: the starter pistol on the sheet folder's gun
                var pistol = TemplateShots.Pistol(TemplateShots.GunTemplate(TemplateSheets.Folder));
                var shotProfile = TemplateShots.Profile(pistol);
                var firearm = pistol.GetComponent<TubeKitFirearm>();
                TubeKitPart slidePart = null;
                foreach (var part in pistol.GetComponentsInChildren<TubeKitPart>(true)) if (part.role == PartRole.Slide) slidePart = part;
                shots.Add(new Shot { File = "inspector_firearm.png", Open = () => OpenProperties(firearm, 520, 1040) });
                if (slidePart != null) shots.Add(new Shot { File = "inspector_part.png", Open = () => OpenProperties(slidePart, 520, 260) });
                shots.Add(new Shot { File = "inspector_profile_definitions.png", Open = () => OpenProperties(shotProfile, 520, 1400) });
                shots.Add(new Shot { File = "inspector_hand_shapes.png", Open = () => HandShots.Inspector(pistol, 520, 760) });
                // a first-game mod with guns, converted and imported: the window's rows of its rounds, magazines, and guns
                string gunMod = Cli.Get("-tkFrom");
                if (!string.IsNullOrEmpty(gunMod))
                    shots.Add(new Shot { File = "window_tubekit_import_guns.png", MaxWait = 600, Open = () => OpenGunImport(gunMod) });
                // the Scene view comes last: once the main window has the focus, a floating window opens behind it
                if (cover != null) shots.Add(new Shot { File = "scene_rail_cover_gizmos.png", Open = () => OpenScene(cover) });
                shots.Add(new Shot { File = "scene_template_sheet.png", Open = () => OpenTemplateScene(pistol) });
                if (!string.IsNullOrEmpty(gunMod))
                    shots.Add(new Shot
                    {
                        File = "scene_converted_gun.png",
                        Open = () =>
                        {
                            var gun = ConvertedGun(gunMod);
                            if (gun == null) ShotNote("scene_converted_gun.png: the import made no gun");
                            return gun != null ? OpenTemplateScene(gun) : null;
                        },
                    });
                shots.Add(new Shot { File = "scene_hand_bare.png", Open = () => HandShots.Scene(pistol, false, false, false, false) });
                shots.Add(new Shot { File = "scene_hand_glove.png", Open = () => HandShots.Scene(pistol, true, false, false, false) });
                shots.Add(new Shot { File = "scene_hand_rings.png", Open = () => HandShots.Scene(pistol, true, true, false, false) });
                shots.Add(new Shot { File = "scene_hand_tips.png", Open = () => HandShots.Scene(pistol, true, false, false, true) });
                shots.Add(new Shot { File = "scene_hand_wrist.png", Open = () => HandShots.Scene(pistol, true, false, true, false) });
                shots.Add(new Shot { File = "scene_hand_joint_rings.png", Open = () => HandShots.Picked(pistol, false) });
                shots.Add(new Shot { File = "scene_hand_tip_arrows.png", Open = () => HandShots.Picked(pistol, true) });
                shots.Add(new Shot { File = "scene_hand_snap.png", Open = () => HandShots.Snap(pistol) });
                Type unused = inspector;

                current = null;
                frames = 0;
                EditorApplication.update -= ShotTick;
                EditorApplication.update += ShotTick;
            }
            catch (Exception e)
            {
                ShotNote("failed: " + e);
                FinishShots(1);
            }
        }

        static EditorWindow Place(EditorWindow win, int w, int h)
        {
            if (win == null) return null;
            win.position = new Rect(60, 60, w, h);
            win.Focus();
            win.Repaint();
            return win;
        }

        /// <summary>Unity's own floating Properties window of one object: its inspector, in a window of its own.</summary>
        static EditorWindow OpenProperties(UnityEngine.Object target, int w, int h)
        {
            Selection.activeObject = target;
            Type type = typeof(EditorWindow).Assembly.GetType("UnityEditor.PropertyEditor");
            var before = new HashSet<UnityEngine.Object>(Resources.FindObjectsOfTypeAll(type));
            EditorUtility.OpenPropertyEditor(target);
            EditorWindow got = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(type))
                if (!before.Contains(o) && o.GetType() == type) got = (EditorWindow)o;
            return Place(got, w, h);
        }

        /// <summary>A window of the package found by its class name and opened by its static Open(), as the menu does.</summary>
        static EditorWindow OpenByName(string name)
        {
            foreach (var t in typeof(TubeKitWindow).Assembly.GetTypes())
            {
                if (t.Name != name) continue;
                var open = t.GetMethod("Open", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                var got = open != null ? open.Invoke(null, null) as EditorWindow : null;
                if (got == null) foreach (var o in Resources.FindObjectsOfTypeAll(t)) got = o as EditorWindow;
                if (got != null) { got.Focus(); got.Repaint(); }
                return got;
            }
            return null;
        }

        /// <summary>The Scene view on a copy of an item in the scene, with its attach point selected so the gizmos show.</summary>
        static EditorWindow OpenScene(GameObject prefab)
        {
            if (sceneCopy != null) UnityEngine.Object.DestroyImmediate(sceneCopy);
            sceneCopy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            sceneCopy.transform.position = Vector3.zero;
            var point = sceneCopy.GetComponentInChildren<TubeKitAttachPoint>();
            Selection.activeGameObject = point != null ? point.gameObject : sceneCopy;
            var sv = EditorWindow.GetWindow<SceneView>();      // the one docked in the main window
            sv.Focus();
            sv.drawGizmos = true;
            var b = new Bounds(sceneCopy.transform.position, Vector3.one * 0.12f);
            foreach (var r in sceneCopy.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            sv.rotation = Quaternion.Euler(18f, -35f, 0f);
            sv.Frame(b, true);
            return sv;
        }

        /// <summary>The Scene view on a copy of a gun in the scene, selected, with its template's sheet drawn behind it.</summary>
        /// <summary>
        /// The TubeKit window after a first-game mod was converted and imported into Assets/_TkShots/ImportGuns, with the
        /// sheet folder's sheets: its rows of rounds, magazines, and guns. The import blocks until it is done.
        /// </summary>
        static EditorWindow OpenGunImport(string mod)
        {
            string full = Path.GetFullPath(mod);
            string name = Path.GetFileNameWithoutExtension(full.TrimEnd('/', '\\'));
            // a profile of its own, so the import adds to it and not to the test mod that happens to be open
            const string importFolder = "Assets/_TkShots/ImportGuns";
            Files.EnsureAssetFolder(importFolder);
            var importProfile = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(importFolder + "/Converted Pistol.asset");
            if (importProfile == null)
            {
                importProfile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                importProfile.guid = "tubekit.test.converted";
                importProfile.modName = "Converted Pistol";
                importProfile.author = "tubekit";
                importProfile.description = "A first-game pistol mod, converted for a picture of the import.";
                importProfile.tubeKitVersion = ItemExporter.TemplateKindsVersion;
                AssetDatabase.CreateAsset(importProfile, importFolder + "/Converted Pistol.asset");
                AssetDatabase.SaveAssets();
            }
            Selection.activeObject = importProfile;
            var w = TubeKitWindow.Open(importProfile);
            var settings = new ConversionSettings
            {
                Name = name,
                ModPath = full,
                AssetFolder = "Assets/_TkShots/ImportGuns/" + Imports.SafeFolder(name),
                GrabCopyFrom = "Laser_Nstar",
                RailSoundsFrom = "Laser_Nstar",
            };
            var r = Imports.Convert(settings, w);
            ShotNote("window_tubekit_import_guns.png: " + (r == null ? "the import failed" : Ui.Plural(r.Prefabs.Count, "item", "items") + " imported"));
            // the first imported gun, for the Scene view shot at the end: kept across a reload of the scripts
            string gun = "";
            if (r != null)
                foreach (var p in r.Prefabs)
                    if (p != null && p.GetComponent<TubeKitFirearm>() != null) { gun = AssetDatabase.GetAssetPath(p); break; }
            SessionState.SetString(ShotGun, gun);
            return Place(w, 760, 1240);
        }

        const string ShotGun = "TubeKitTests.Shots.ConvertedGun";

        /// <summary>The first gun the import made: the one it named, else the first prefab with a TubeKit Firearm in its folder.</summary>
        static GameObject ConvertedGun(string mod)
        {
            var kept = SessionState.GetString(ShotGun, "");
            var gun = string.IsNullOrEmpty(kept) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(kept);
            if (gun != null) return gun;
            string name = Path.GetFileNameWithoutExtension(Path.GetFullPath(mod).TrimEnd('/', '\\'));
            string folder = "Assets/_TkShots/ImportGuns/" + Imports.SafeFolder(name);
            if (!AssetDatabase.IsValidFolder(folder)) return null;
            var paths = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { folder })) paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            paths.Sort(StringComparer.Ordinal);
            foreach (var p in paths)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go != null && go.GetComponent<TubeKitFirearm>() != null) return go;
            }
            return null;
        }

        static EditorWindow OpenTemplateScene(GameObject prefab)
        {
            if (sceneCopy != null) UnityEngine.Object.DestroyImmediate(sceneCopy);
            sceneCopy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            sceneCopy.transform.position = Vector3.zero;
            sceneCopy.transform.rotation = Quaternion.identity;
            TemplateGhost.Shown = true;
            Selection.activeGameObject = sceneCopy;
            var sv = EditorWindow.GetWindow<SceneView>();
            sv.Focus();
            sv.drawGizmos = true;
            var b = new Bounds(Vector3.zero, Vector3.one * 0.1f);
            foreach (var r in sceneCopy.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
            sv.rotation = Quaternion.Euler(15f, -65f, 0f);
            sv.Frame(b, true);
            return sv;
        }

        static void ShotTick()
        {
            try
            {
                int at = SessionState.GetInt(ShotAt, 0);
                if (EditorApplication.timeSinceStartup - SessionState.GetFloat(ShotT0, 0f) > 600) { ShotNote("stopped: ten minutes passed"); FinishShots(1); return; }
                if (shots == null || at >= shots.Count) { FinishShots(0); return; }
                if (current == null)
                {
                    frames = 0;
                    shotStarted = EditorApplication.timeSinceStartup;
                    try { current = shots[at].Open(); }
                    catch (Exception e) { ShotNote(shots[at].File + ": could not open: " + (e.InnerException ?? e).Message); current = null; }
                    if (current == null) { ShotNote(shots[at].File + ": skipped, no window"); SessionState.SetInt(ShotAt, at + 1); }
                    return;
                }
                current.Repaint();
                frames++;
                // an import selects what it made, which brings the main window forward a frame later: ask again
                if (frames == 25 && !(current is SceneView)) { try { current.Show(); current.Focus(); } catch (Exception) { } }
                if (frames < 40 || EditorApplication.timeSinceStartup - shotStarted < 2.5) return;
                var shot = shots[at];
                if (shot.Ready != null)
                {
                    bool ready = false;
                    try { ready = shot.Ready(current); } catch (Exception e) { ShotNote(shot.File + ": " + (e.InnerException ?? e).Message); ready = true; }
                    if (!ready && EditorApplication.timeSinceStartup - shotStarted < shot.MaxWait) return;
                    if (!ready) ShotNote(shot.File + ": taken after waiting " + shot.MaxWait + " s without the result");
                    if (readyAt < 0) { readyAt = EditorApplication.timeSinceStartup; return; }
                    if (EditorApplication.timeSinceStartup - readyAt < 1.5) return;       // let the window draw its result
                    readyAt = -1;
                }
                Capture(current, shot.File);
                if (!(current is SceneView)) try { current.Close(); } catch (Exception) { }
                current = null;
                SessionState.SetInt(ShotAt, at + 1);
            }
            catch (Exception e)
            {
                ShotNote("failed: " + e);
                FinishShots(1);
            }
        }

        static void Capture(EditorWindow win, string file)
        {
            var r = win.position;
            float ppp = EditorGUIUtility.pixelsPerPoint;
            int w = Mathf.RoundToInt(r.width * ppp), h = Mathf.RoundToInt(r.height * ppp);
            var colors = InternalEditorUtility.ReadScreenPixel(new Vector2(r.x * ppp, r.y * ppp), w, h);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            try
            {
                tex.SetPixels(colors);
                tex.Apply(false);
                string dir = Cli.OutDir();
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(Path.Combine(dir, file), tex.EncodeToPNG());
                ShotNote(file + ": " + w + " x " + h + " (" + win.GetType().Name + ")");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        static void FinishShots(int code)
        {
            EditorApplication.update -= ShotTick;
            SessionState.SetBool(ShotActive, false);
            TemplateSheets.FolderOverride = "";
            if (current != null) { try { current.Close(); } catch (Exception) { } current = null; }
            if (sceneCopy != null) { UnityEngine.Object.DestroyImmediate(sceneCopy); sceneCopy = null; }
            var lines = new List<string>(SessionState.GetString(ShotNotes, "").Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries));
            try { WriteLines("screenshots.txt", lines); } catch (Exception e) { Debug.LogError(e); }
            Debug.Log("[TubeKitTests] Screenshots:\n" + string.Join("\n", lines));
            Exit(code);
        }
    }
}
