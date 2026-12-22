// The two imports: an item package folder, and a first-game mod through TubeKit's converter. The result goes to the
// TubeKit window: its problems in the problem list, its lines in the output.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class Imports
    {
        [MenuItem("TubeKit/Import/Item Package...", false, 20)]
        static void ItemPackage()
        {
            var folder = EditorUtility.OpenFolderPanel("Item Package Folder", "", "");
            if (string.IsNullOrEmpty(folder)) return;
            if (!File.Exists(Path.Combine(folder, "items.json")))
            {
                EditorUtility.DisplayDialog("Import Item Package", "There is no items.json in " + folder + ". Choose the folder that holds it.", "OK");
                return;
            }
            var name = Path.GetFileName(folder.TrimEnd('/', '\\'));
            if (string.Equals(name, "items", StringComparison.OrdinalIgnoreCase))
                name = Path.GetFileName(Path.GetDirectoryName(folder.TrimEnd('/', '\\')) ?? name);
            var assetFolder = "Assets/" + SafeFolder(name);
            var window = TubeKitWindow.Open();
            var options = new ImportOptions { AddTo = Ui.OpenProfile };
            ImportResult result;
            try
            {
                EditorUtility.DisplayProgressBar("TubeKit", "Importing " + name, 0.5f);
                result = PackageImporter.Import(folder, assetFolder, options);
            }
            catch (Exception e)
            {
                window.Append("The import failed: " + e.Message);
                return;
            }
            finally { EditorUtility.ClearProgressBar(); }
            Show(window, result, false);
            KeepDefinitions(window, result, options.AddTo, name);
        }

        [MenuItem("TubeKit/Import/H3VR Mod...", false, 21)]
        static void FirstGameMod()
        {
            H3vrImportDialog.Open();
        }

        /// <summary>
        /// Converts a first-game mod and imports it, with the project's sheets and the choices kept from its last import.
        /// The result goes to the window: the lines, the problems, and, for rounds, magazines, and guns, the conversion's
        /// rows. Blocks, with a progress bar.
        /// </summary>
        internal static ImportResult Convert(ConversionSettings settings, TubeKitWindow window)
        {
            if (settings == null || window == null) return null;
            var options = new ImportOptions
            {
                AddTo = Ui.OpenProfile,
                ModIsMine = settings.Mine,
                GrabCopyFrom = settings.GrabCopyFrom ?? "",
                RailSoundsFrom = settings.RailSoundsFrom ?? "",
                SheetsFolder = TemplateSheets.Folder,
                KeepFolder = settings.KeepFolder,
                ContentListing = Ui.Try(() => ContentList.Path, ""),
            };
            int main = System.Threading.Thread.CurrentThread.ManagedThreadId;
            var lines = new List<string>();
            ImportResult result;
            try
            {
                EditorUtility.DisplayProgressBar("TubeKit", "Converting " + settings.Name, 0.1f);
                result = H3vrImport.ConvertAndImport(settings.ModPath, settings.AssetFolder, options, line =>
                {
                    lock (lines) lines.Add(line);
                    if (System.Threading.Thread.CurrentThread.ManagedThreadId == main)
                        EditorUtility.DisplayProgressBar("TubeKit", line ?? "", 0.5f);
                });
            }
            catch (Exception e)
            {
                window.AppendAll(lines);
                window.Append("The import failed: " + e.Message);
                return null;
            }
            finally { EditorUtility.ClearProgressBar(); }
            lock (lines) window.AppendAll(lines);
            Show(window, result, true, string.IsNullOrEmpty(settings.GrabCopyFrom));
            KeepDefinitions(window, result, options.AddTo, settings.Name);
            // rounds, magazines, and guns: their rows in the window, and what a Convert Again needs
            if (File.Exists(settings.ReportFile))
            {
                try { settings.Save(ConversionSettings.FileOf(settings.Name)); }
                catch (Exception e) { window.Append("The import's settings could not be kept: " + e.Message); }
                if (ConversionReport.Read(settings.ReportFile).Items.Count > 0) window.ShowConversion(settings.Name);
            }
            return result;
        }

        /// <summary>
        /// An import's own calibers and magazine fits are kept in a profile: the open one takes them during the import.
        /// With none open, a profile is made for the import, opened in the window, and named in one line.
        /// </summary>
        static void KeepDefinitions(TubeKitWindow window, ImportResult result, TubeKitModProfile open, string name)
        {
            if (open != null || result == null || result.Definitions.Count == 0) return;
            var p = ProfileForImport(result, name);
            if (p == null)
            {
                window.Append("The import's calibers and magazine fits of its own are in no profile. Open a profile and import again.");
                return;
            }
            window.SetProfile(p);
            window.Append("No profile was open, so the import's items and its " + Ui.Plural(result.Definitions.Count, "definition", "definitions")
                          + " went into a new profile, " + AssetDatabase.GetAssetPath(p) + ".");
        }

        /// <summary>
        /// A profile beside an import's items, named after the mod, with the items, the definitions, and the TubeKit Version
        /// they need. One already there of that name is filled again. Null when the import wrote no folder.
        /// </summary>
        internal static TubeKitModProfile ProfileForImport(ImportResult result, string name)
        {
            if (result == null || string.IsNullOrEmpty(result.AssetFolder) || !AssetDatabase.IsValidFolder(result.AssetFolder)) return null;
            string modName = string.IsNullOrWhiteSpace(name) ? "Imported" : name.Trim();
            string path = result.AssetFolder + "/" + SafeFolder(modName) + " Profile.asset";
            var p = AssetDatabase.LoadAssetAtPath<TubeKitModProfile>(path);
            bool made = p == null;
            if (made)
            {
                p = ScriptableObject.CreateInstance<TubeKitModProfile>();
                p.modName = modName;
                string id = Ui.IdFromName(modName).ToLowerInvariant();
                p.guid = "yourname." + (id.Length > 0 ? id : "mymod");
            }
            if (p.items == null) p.items = new List<GameObject>();
            foreach (var go in result.Prefabs) if (go != null && !p.items.Contains(go)) p.items.Add(go);
            if (p.definitions == null) p.definitions = new List<TubeKitDefinition>();
            foreach (var d in result.Definitions)
            {
                if (d == null) continue;
                p.definitions.RemoveAll(x => x != null && x.kind == d.kind && x.id == d.id);
                p.definitions.Add(d);
            }
            if (ItemExporter.OlderThan(p.tubeKitVersion, ItemExporter.TemplateKindsVersion)) p.tubeKitVersion = ItemExporter.TemplateKindsVersion;
            if (made) AssetDatabase.CreateAsset(p, path);
            else EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            return p;
        }

        internal static string SafeFolder(string name)
        {
            var s = Regex.Replace(name ?? "", "[^A-Za-z0-9 _-]", "").Trim();
            return s.Length == 0 ? "Imported" : s;
        }

        internal const string NoGrabPoints = "Converted props and attachments have no grab points yet. Add a Grab Point to each and choose a game item to copy.";

        /// <summary>The result in the TubeKit window: what was made, what was left out, and the problems.</summary>
        internal static void Show(TubeKitWindow window, ImportResult result, bool converted, bool noGrabCopy = true)
        {
            if (window == null) return;
            if (result == null)
            {
                window.Append("The import failed.");
                return;
            }
            window.Append("");
            window.Append("Imported " + Ui.Plural(result.Prefabs.Count, "item", "items") +
                          (string.IsNullOrEmpty(result.AssetFolder) ? "." : " into " + result.AssetFolder + "."));
            foreach (var s in result.Skipped) window.Append("  Not imported: " + s.Key + ". " + s.Value);
            var issues = result.Issues ?? new IssueList();
            bool said = false;
            foreach (var i in issues)
                if (i != null && (i.Message ?? "").IndexOf("no grab points", StringComparison.OrdinalIgnoreCase) >= 0) { said = true; break; }
            // rounds, magazines, and guns keep their template's grab points: the line is about props and attachments
            bool plain = false;
            foreach (var p in result.Prefabs)
                if (p != null && TemplateGhost.KindOf(p.GetComponent<TubeKitItem>()) == null) { plain = true; break; }
            if (converted && noGrabCopy && !said && plain)
                issues.Info(NoGrabPoints);
            window.ShowIssues("Import", issues);
            if (result.Prefabs.Count > 0)
            {
                Ui.Select(result.Prefabs[0]);
                AssetDatabase.Refresh();
            }
        }
    }

    /// <summary>The first-game mod import: the file or folder, whose work it is, then the import.</summary>
    internal sealed class H3vrImportDialog : EditorWindow
    {
        string path = "";
        bool mine;
        [SerializeField] string grabCopyFrom = "";
        [SerializeField] string railSoundsFrom = "";
        SerializedObject so;

        internal static void Open()
        {
            var w = CreateInstance<H3vrImportDialog>();
            w.titleContent = new GUIContent("Import H3VR Mod");
            var size = new Vector2(460f, 290f);
            w.minSize = w.maxSize = size;
            w.position = new Rect(new Vector2(200f, 200f), size);
            w.ShowUtility();
        }

        void OnGUI()
        {
            EditorGUILayout.Space(6f);
            GUILayout.Label("A zip, a folder, or a bundle of an H3VR mod.", Ui.Wrap);
            EditorGUILayout.Space(4f);
            using (new EditorGUILayout.HorizontalScope())
            {
                path = EditorGUILayout.TextField(path);
                if (GUILayout.Button("File...", EditorStyles.miniButtonLeft, GUILayout.ExpandWidth(false)))
                    Ui.Later(() =>
                    {
                        var f = EditorUtility.OpenFilePanel("H3VR Mod", "", "");
                        if (!string.IsNullOrEmpty(f)) path = f;
                    }, this);
                if (GUILayout.Button("Folder...", EditorStyles.miniButtonRight, GUILayout.ExpandWidth(false)))
                    Ui.Later(() =>
                    {
                        var f = EditorUtility.OpenFolderPanel("H3VR Mod", "", "");
                        if (!string.IsNullOrEmpty(f)) path = f;
                    }, this);
            }
            EditorGUILayout.Space(4f);
            mine = EditorGUILayout.ToggleLeft("This mod is my own work", mine);
            GUILayout.Label("Off: the items are marked as someone else's and cannot be shipped in a zip.", Ui.Mini);
            EditorGUILayout.Space(6f);
            if (so == null || so.targetObject != this) so = new SerializedObject(this);
            so.Update();
            float labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 130f;
            ContentIdField.Layout(so.FindProperty("grabCopyFrom"), new GUIContent("Grab Points Copy"), IdKind.GameItem);
            GUILayout.Label("Each converted prop and attachment gets a grab point that copies this game item's hold. Rounds, magazines, and guns keep their template's.", Ui.Mini);
            ContentIdField.Layout(so.FindProperty("railSoundsFrom"), new GUIContent("Rail Sounds From"), IdKind.GameItem);
            GUILayout.Label("For converted attachments.", Ui.Mini);
            EditorGUIUtility.labelWidth = labelWidth;
            so.ApplyModifiedPropertiesWithoutUndo();
            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Cancel", GUILayout.Width(80f))) Ui.Later(Close);
                bool exists = path.Length > 0 && (File.Exists(path) || Directory.Exists(path));
                using (new EditorGUI.DisabledScope(!exists))
                    if (GUILayout.Button("Import", GUILayout.Width(80f)))
                    {
                        var p = path;
                        var m = mine;
                        // the ID fields keep typed text when they lose focus, so they are read after this click
                        Ui.Later(() =>
                        {
                            var g = (grabCopyFrom ?? "").Trim();
                            var r = (railSoundsFrom ?? "").Trim();
                            Close();
                            Run(p, m, g, r);
                        });
                    }
            }
            EditorGUILayout.Space(6f);
        }

        static void Run(string modPath, bool mine, string grabCopyFrom, string railSoundsFrom)
        {
            var name = Path.GetFileNameWithoutExtension(modPath.TrimEnd('/', '\\'));
            var settings = new ConversionSettings
            {
                Name = name,
                ModPath = modPath,
                AssetFolder = "Assets/" + Imports.SafeFolder(name),
                Mine = mine,
                GrabCopyFrom = grabCopyFrom ?? "",
                RailSoundsFrom = railSoundsFrom ?? "",
            };
            Imports.Convert(settings, TubeKitWindow.Open());
        }
    }
}
