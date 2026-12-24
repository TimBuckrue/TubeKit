// DocShots for the hand pages of TubeKit 4 Weenies (hand-read-hands.md, hand-shape-prop.md, hand-shape-gun.md), and the
// run's own housekeeping: the repository's folder, stray windows, and what a failed picture check leaves to look at.
// DocShots.cs calls in here. Developer only.
//
// The hand setups (tools\docs\shots.json):
//   "hands": "none"    the shot is taken with no hand sheet: the hand folder is an empty one for the shot
//   "hands": "sheet"   the hand sheet of -tkHands <folder>, else the project's own (UserSettings\TubeKit\hands). The shot
//                      fails, with the command that reads one, when there is none
//   A target "item:<ID>/<child>:TubeKitHandShapes" gets its TubeKit Hand Shapes for the shot, as Shape Hands adds it: on
//   the child's grab point (a prop's Grip), or, for a child named "Hands <grab point>" of a round, a magazine, or a gun,
//   the child Shape Hands makes (HandMenus.AddFor, called). Taken off the prefab again after the shot
//   "copy": true       a Properties window shot on the component of a copy of the item in the scene, not the prefab's
//   "model": "bare"    the bare hand, the right hand shown (HandTool.ModelChoice and Shown, put back after the shot)
//   "wrap": true       Wrap on every finger of the right hand, on the copy, before the picture
//   "rings": "index"   the index finger's rings shown (HandHandles.Show)
//   "state": "<ID>"    that state marked and its preview at 1 (HandTool.SetEditing and SetPreview)
//   "grip": "<point>"  for a "Hands <grab point>" child Shape Hands does not make: Add Another Grip's own code for that
//                      grab point of the template (HandMenus.AddFor)
//   "wrist": [x, y, z] the right hand's main shape moved by that many meters, on the copy, before the picture
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        // ------------------------------------------------------------------------------------------------ the repository
        /// <summary>
        /// The repository's folder: two up from the shot list -docShots (tools\docs\shots.json), which is an absolute path
        /// into it, else two up from the project. A project opened through a folder link (C:\RailKit) has no repository
        /// two up from it, so the shot list comes first
        /// </summary>
        static string RepoRoot()
        {
            string shotsFile = Cli.Get("-docShots");
            if (!string.IsNullOrEmpty(shotsFile))
            {
                string fromShots = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(shotsFile)) ?? "", "..", ".."));
                if (Directory.Exists(Path.Combine(fromShots, "tests"))) return fromShots;
            }
            return Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", ".."));
        }

        const string ImportedKey = "TubeKitTests.DocShots.Imported";
        const string ImportFolder = "Assets/_TkDocs/Converted";

        /// <summary>
        /// "import": the window after TubeKit > Import > H3VR Mod... on the docs' first-game mod OldPistol, with This mod
        /// is my own work on. A first-game mod is a set of Unity 5.6 bundles nothing here can write, so the converter's
        /// part is done ahead: tests\docs\shotmod\h3vr\make_oldpistol.py runs TubeKit's own converter on made-up
        /// prefabs and keeps its out folder (the path given, from the repository's folder). Here the rest runs as
        /// H3vrConvert.Run and Imports.Convert run it once the converter has exited: the package imported into the open
        /// profile, report.json, HANDWORK.md, and choices.json in the keep folder, the import's settings kept, and the
        /// window's rows shown. Everything is taken off again after the shot (PutBackImport)
        /// </summary>
        static void ImportFirstGameMod(string relative, TubeKitWindow w)
        {
            string pkg = Path.GetFullPath(Path.Combine(RepoRoot(), relative));
            if (!File.Exists(Path.Combine(pkg, "items.json")) || !File.Exists(Path.Combine(pkg, H3vrConvert.ReportFile)))
                throw new FileNotFoundException("the converter's output of the docs' first-game mod is not at " + pkg
                                                + ". Make it: python tests\\docs\\shotmod\\h3vr\\make_oldpistol.py");
            PutBackImport();
            var p = Profile();
            string name = Path.GetFileName(pkg.TrimEnd('/', '\\'));
            var settings = new ConversionSettings
            {
                Name = name, ModPath = "C:\\H3VRMods\\" + name, AssetFolder = ImportFolder + "/" + Imports.SafeFolder(name), Mine = true,
            };
            SessionState.SetString(ImportedKey, name + "\n" + (p.tubeKitVersion ?? "") + "\n" + string.Join(",", (p.definitions ?? new List<TubeKitDefinition>()).Select(d => d.id)));
            Starters.EnsureFolder(ImportFolder);
            var options = new ImportOptions
            {
                AddTo = p, ModIsMine = true, GrabCopyFrom = "", RailSoundsFrom = "",
                SheetsFolder = TemplateSheets.Folder, KeepFolder = settings.KeepFolder, ContentListing = Ui.Try(() => ContentList.Path, ""),
            };
            if (!H3vrConvert.EnsureDiskFolder(settings.KeepFolder)) throw new IOException("the keep folder " + settings.KeepFolder + " could not be made");
            var result = ImportRun.Run(pkg, settings.AssetFolder, options, name);
            foreach (var f in new[] { H3vrConvert.ReportFile, H3vrConvert.HandworkFile, H3vrConvert.ChoicesFile })
                if (File.Exists(Path.Combine(pkg, f))) File.Copy(Path.Combine(pkg, f), Path.Combine(settings.KeepFolder, f), true);
            if (result == null || !result.Ok) throw new InvalidOperationException("the import of " + pkg + " failed: " + (result != null ? string.Join(" | ", result.Issues.Select(i => i.ToString()).Take(3)) : "no result"));
            Imports.Show(w, result, true, true);
            settings.Save(ConversionSettings.FileOf(settings.Name));
            w.ShowConversion(settings.Name);
            Note("  import: " + result.Prefabs.Count + " item(s) of " + name + " into Rail Kit");
        }

        /// <summary>an "import" shot's items, definitions, folder, and settings taken off the fixture again</summary>
        static void PutBackImport()
        {
            string was = SessionState.GetString(ImportedKey, "");
            if (was.Length == 0) return;
            SessionState.SetString(ImportedKey, "");
            var v = was.Split('\n');
            var p = Profile();
            p.items.RemoveAll(g => g == null || AssetDatabase.GetAssetPath(g).StartsWith(ImportFolder + "/", StringComparison.Ordinal));
            if (v.Length >= 3)
            {
                var keep = new HashSet<string>(v[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                if (p.definitions != null) p.definitions.RemoveAll(d => d == null || !keep.Contains(d.id));
                p.tubeKitVersion = v[1];
                try { File.Delete(ConversionSettings.FileOf(v[0])); } catch (Exception) { }
            }
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssetIfDirty(p);
            if (AssetDatabase.IsValidFolder(ImportFolder)) AssetDatabase.DeleteAsset(ImportFolder);
        }

        // ------------------------------------------------------------------------------------------------ the hands
        /// <summary>a scene shot that shows the index finger's rings: shown again once the shot's selection is made</summary>
        static bool handRings;

        const string HandsWas = "TubeKitTests.DocShots.HandsWas", HandsAdded = "TubeKitTests.DocShots.HandsAdded";

        static bool HandKeys(JValue s) =>
            s != null && (s.Get("hands") != null || s.Get("copy") != null || s.Get("model") != null || s.Get("wrap") != null
                          || s.Get("rings") != null || s.Get("state") != null);

        /// <summary>the hand setups before the window opens (GunSetup calls it). Null when all is set, else why not</summary>
        static string HandSetup(JValue s, string target)
        {
            if (!HandKeys(s)) return null;
            SessionState.SetString(HandsWas, string.Join("\n", new[]
            {
                HandSheets.FolderOverride ?? "", HandTool.ModelChoice ?? "", ((int)HandTool.Shown).ToString(), HandTool.SeeThrough ? "1" : "0",
            }));
            string hands = Str(s, "hands");
            if (hands == "none")
            {
                string empty = Path.Combine(Ctx.ProjectFolder, "Temp", "DocShotsNoHands");
                Directory.CreateDirectory(empty);
                foreach (var f in Directory.GetFiles(empty)) File.Delete(f);
                HandSheets.FolderOverride = empty;
            }
            else if (hands == "sheet")
            {
                string given = Cli.Get("-tkHands");
                HandSheets.FolderOverride = string.IsNullOrEmpty(given) ? "" : Path.GetFullPath(given);
                var r = HandSheets.Sheet();
                if (r == null || r.Value == null)
                    return "no hand sheet in " + HandSheets.Folder + ". Read one first: python tools\\tubekit.py hands --items Laser_Nstar,G17Gen3 "
                           + "--out unity\\DevProject\\UserSettings\\TubeKit\\hands --retubed C:\\RETUBED (or give -tkHands)";
            }
            else if (hands != null) return "setup.hands is \"none\" or \"sheet\"";
            if (Str(s, "model") == "bare")
            {
                HandTool.ModelChoice = HandTool.Bare;
                HandTool.Shown = HandsShown.Right;
                HandTool.SeeThrough = false;
            }
            HandHandles.Forget();
            return AddHandShapes(target, Str(s, "grip"));
        }

        /// <summary>the TubeKit Hand Shapes a target names, put on the prefab for the shot when it has none</summary>
        static string AddHandShapes(string target, string grip = null)
        {
            if (string.IsNullOrEmpty(target) || !target.StartsWith("item:", StringComparison.Ordinal) || !target.EndsWith(":TubeKitHandShapes", StringComparison.Ordinal)) return null;
            string rest = target.Substring(5, target.Length - 5 - ":TubeKitHandShapes".Length);
            int slash = rest.IndexOf('/');
            if (slash < 0) return null;
            string id = rest.Substring(0, slash), child = rest.Substring(slash + 1);
            var prefab = ItemPrefab(Profile(), id);
            if (prefab == null) return "Rail Kit has no item " + id;
            var have = prefab.transform.Find(child);
            if (have != null && have.GetComponent<TubeKitHandShapes>() != null) return null;
            string path = AssetDatabase.GetAssetPath(prefab);
            var root = PrefabUtility.LoadPrefabContents(path);
            bool made = false;
            try
            {
                var node = root.transform.Find(child);
                if (node == null)
                {
                    var kind = (Component)root.GetComponent<TubeKitFirearm>() ?? (Component)root.GetComponent<TubeKitMagazine>() ?? root.GetComponent<TubeKitRound>();
                    if (kind == null || !child.StartsWith("Hands ", StringComparison.Ordinal) || child.Contains("/"))
                        return id + " has no child " + child + " to put hand shapes on";
                    // Shape Hands on the kind's component, the menu's own code: a child named for the template's main grab
                    // point in the hand sheet, its TubeKit Hand Shapes naming that point
                    var added = HandMenus.AddFor(kind, string.IsNullOrEmpty(grip) ? null : grip);
                    if (added == null || added.gameObject.name != child)
                        return "Shape Hands on " + id + " made " + (added == null ? "nothing" : added.gameObject.name) + ", not " + child;
                    made = true;
                }
                else
                {
                    if (node.GetComponent<TubeKitGrabPoint>() == null) return id + "/" + child + " has no TubeKit Grab Point to shape the hands on";
                    node.gameObject.AddComponent<TubeKitHandShapes>();
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            SessionState.SetString(HandsAdded, path + "\t" + child + "\t" + (made ? "child" : "component"));
            return null;
        }

        /// <summary>the hand setups taken off: the prefab as it was, the folder, the model, and the handles</summary>
        static void PutBackHands()
        {
            handRings = false;
            string was = SessionState.GetString(HandsWas, "");
            if (was.Length > 0)
            {
                var v = was.Split('\n');
                if (v.Length >= 4)
                {
                    HandSheets.FolderOverride = v[0];
                    HandTool.ModelChoice = v[1];
                    if (int.TryParse(v[2], out int shown)) HandTool.Shown = (HandsShown)shown;
                    HandTool.SeeThrough = v[3] == "1";
                }
                HandHandles.Forget();
                SessionState.SetString(HandsWas, "");
            }
            string added = SessionState.GetString(HandsAdded, "");
            if (added.Length == 0) return;
            SessionState.SetString(HandsAdded, "");
            var a = added.Split('\t');
            if (a.Length != 3 || AssetDatabase.LoadAssetAtPath<GameObject>(a[0]) == null) return;
            var root = PrefabUtility.LoadPrefabContents(a[0]);
            try
            {
                var node = root.transform.Find(a[1]);
                if (node != null)
                {
                    if (a[2] == "child") UnityEngine.Object.DestroyImmediate(node.gameObject);
                    else { var c = node.GetComponent<TubeKitHandShapes>(); if (c != null) UnityEngine.Object.DestroyImmediate(c); }
                    PrefabUtility.SaveAsPrefabAsset(root, a[0]);
                }
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// a Properties window's target: with "copy", the same component on a copy of the item in the scene, with the hand
        /// setups done on it. Else the target itself
        /// </summary>
        static UnityEngine.Object HandTarget(JValue s, UnityEngine.Object target)
        {
            var copyKey = s != null ? s.Get("copy") : null;
            if (copyKey == null || copyKey.Kind != JKind.Bool || !copyKey.Bool) return target;
            var c = target as Component;
            if (c == null) throw new ArgumentException("setup.copy needs a component target");
            var item = c.GetComponentInParent<TubeKitItem>(true);
            if (item == null) throw new ArgumentException("setup.copy needs an item's component");
            string path = RelPath(item.transform, c.transform);
            if (sceneCopy != null) UnityEngine.Object.DestroyImmediate(sceneCopy);
            sceneCopy = (GameObject)PrefabUtility.InstantiatePrefab(item.gameObject);
            sceneCopy.transform.position = Vector3.zero;
            sceneCopy.transform.rotation = Quaternion.identity;
            var on = path.Length == 0 ? sceneCopy.transform : sceneCopy.transform.Find(path);
            var mine = on != null ? on.GetComponent(c.GetType()) : null;
            if (mine == null) throw new ArgumentException("the copy has no " + c.GetType().Name + " at " + path);
            HandExtras(s, mine as TubeKitHandShapes);
            return mine;
        }

        /// <summary>a scene shot's copy: the hand setups on the TubeKit Hand Shapes its target names</summary>
        static void HandScene(JValue s, GameObject copy)
        {
            if (!HandKeys(s)) return;
            string target = Str(s, "target", "");
            if (!target.EndsWith(":TubeKitHandShapes", StringComparison.Ordinal)) return;
            string rest = target.Substring(5, target.Length - 5 - ":TubeKitHandShapes".Length);
            int slash = rest.IndexOf('/');
            var on = slash < 0 ? copy.transform : copy.transform.Find(rest.Substring(slash + 1));
            var c = on != null ? on.GetComponent<TubeKitHandShapes>() : null;
            HandExtras(s, c);
            // framed on the hand and the item, as HandShots.Scene frames it: the hand is drawn by handles, no renderer
            var ctx = c != null ? HandContext.Of(c) : null;
            if (ctx == null || !ctx.Ready) return;
            var drawn = HandTool.Drawn(ctx, false);
            if (drawn == null) return;
            var world = drawn.World(ctx.Place);
            var b = new Bounds(HandContext.Vec(world[HandJoints.Wrist].P), Vector3.zero);
            foreach (var f in HandFinger.All) b.Encapsulate(HandContext.Vec(world[f.Tip].P));
            frameOverride = b;
        }

        static void HandExtras(JValue s, TubeKitHandShapes c)
        {
            if (c == null) return;
            var wrap = s.Get("wrap");
            if (wrap != null && wrap.Kind == JKind.Bool && wrap.Bool)
            {
                string line = HandTool.Wrap(HandContext.Of(c), false, null);
                if (!string.IsNullOrEmpty(line)) Note("  wrap: " + line);
            }
            var wrist = Nums(s, "wrist");
            if (wrist != null && wrist.Length == 3)
                c.Hand(HandShape.Main, false).SetWrist(new Vector3(wrist[0], wrist[1], wrist[2]), Quaternion.identity);
            string state = Str(s, "state");
            if (!string.IsNullOrEmpty(state))
            {
                HandTool.SetEditing(c, state);
                HandTool.SetPreview(c, state, 1f);
            }
            if (Str(s, "rings") == "index") { HandHandles.Show(1, false); handRings = true; }
            SceneView.RepaintAll();
        }

        static string RelPath(Transform root, Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) parts.Insert(0, x.name);
            return string.Join("/", parts);
        }

        // ------------------------------------------------------------------------------------------------ stray windows
        static readonly string[] ShotWindowTypes = { "PropertyEditor", "SceneView", "TubeKitWindow", "PictureWindow", "H3vrImportDialog", "DocShotsMarker" };

        /// <summary>every window a shot opens that is still floating before the next shot, closed, each with a note</summary>
        static void CloseStrays(string id)
        {
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (w == null || w.docked || Array.IndexOf(ShotWindowTypes, w.GetType().Name) < 0) continue;
                Note($"{id}: note: closed a {w.GetType().Name} left floating at {w.position} before the shot");
                Close(w);
            }
        }

        /// <summary>the floating windows and the window in front, for a failed check</summary>
        static string Windows()
        {
            var sb = new StringBuilder();
            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
                if (w != null && !w.docked) sb.Append(w.GetType().Name).Append(" at ").Append(w.position).Append(w.hasFocus ? " (focused)" : "").Append("; ");
            return "floating windows: " + (sb.Length > 0 ? sb.ToString() : "none; ") + "in front: " + DocShotsScreen.ForegroundWindow();
        }

        /// <summary>a grab saved as a PNG in the output folder, for a check that failed</summary>
        static void SaveGrab(string name, byte[] bgra, PxRect rect)
        {
            if (bgra == null) return;
            var px = new Color32[rect.W * rect.H];
            for (int y = 0; y < rect.H; y++)
            {
                int src = y * rect.W * 4, dst = (rect.H - 1 - y) * rect.W;
                for (int x = 0; x < rect.W; x++, src += 4) px[dst + x] = new Color32(bgra[src + 2], bgra[src + 1], bgra[src], 255);
            }
            var tex = new Texture2D(rect.W, rect.H, TextureFormat.RGB24, false);
            try
            {
                tex.SetPixels32(px);
                tex.Apply(false);
                Directory.CreateDirectory(OutDir());
                File.WriteAllBytes(Path.Combine(OutDir(), name + ".png"), tex.EncodeToPNG());
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }
    }

}
