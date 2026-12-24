// Owner: the Import helper. One import of an item package into an asset folder.
//
// The order matters. Files are copied first and imported in one batch, then their importer settings are fixed (a
// second batch, only where they differ), and only then are they loaded as assets. Meshes, materials, the record, and
// the prefabs are made after that, outside any batch, because each refers to assets that must already exist. An asset
// of an earlier import at the same path is replaced in place, so its GUID and the references to it hold.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal sealed class ImportRun
    {
        internal const string RecordFile = "Import Record.asset";

        readonly string pkg;            // the package folder, full path
        readonly string folder;         // the asset folder, such as Assets/FieldKit
        readonly ImportOptions options;
        readonly ImportResult result;
        readonly IssueList issues;
        readonly string sourceName;
        PkgDoc doc;

        // what the import makes, by the package's own keys
        readonly Dictionary<string, string> texAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        readonly Dictionary<string, string> texBroken = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> soundAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        readonly Dictionary<string, string> soundBroken = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> iconAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>(StringComparer.Ordinal);
        readonly Dictionary<int, string> meshAsset = new Dictionary<int, string>();
        readonly Dictionary<int, Mesh> meshes = new Dictionary<int, Mesh>();
        readonly Dictionary<int, string> meshBroken = new Dictionary<int, string>();
        readonly Dictionary<string, string> matAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>(StringComparer.Ordinal);
        readonly Dictionary<string, string> matBroken = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> prefabAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        /// <summary>format 8: each skin's prefab, by its ID</summary>
        readonly Dictionary<string, string> skinAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<string> changedFiles = new List<string>();
        // the converter's sounds.json beside items.json: a converted gun's own sounds, which become the profile's sound
        // replacements, with their files copied in as clips
        SoundDoc replaceDoc;
        readonly Dictionary<string, string> replaceAsset = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<string, AudioClip> replaceClips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);

        ImportRun(string packageFolder, string assetFolder, ImportOptions options, string sourceName, ImportResult result)
        {
            pkg = packageFolder;
            folder = assetFolder;
            this.options = options ?? new ImportOptions();
            this.result = result;
            issues = result.Issues;
            this.sourceName = sourceName;
        }

        /// <summary>
        /// The import. sourceName is what the record keeps as the folder or file that was read: null means the package
        /// folder's own name. Never throws.
        /// </summary>
        internal static ImportResult Run(string packageFolder, string assetFolder, ImportOptions options, string sourceName)
        {
            var result = new ImportResult();
            try
            {
                string af = CheckAssetFolder(assetFolder, out string why);
                if (af == null) { result.Issues.Error(why); return result; }
                result.AssetFolder = af;
                string full = FullFolder(packageFolder, result.Issues);
                if (full == null) return result;
                new ImportRun(full, af, options, sourceName, result).Go();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                result.Issues.Error("The import stopped (" + e.GetType().Name + ": " + e.Message.TrimEnd('.') + "). The console has the details.");
            }
            return result;
        }

        void Go()
        {
            doc = ReadPackage(pkg, issues);
            if (doc == null) return;
            foreach (var kv in doc.Skipped) result.Skipped.Add(kv);
            foreach (var kv in doc.SkippedSkins) result.Skipped.Add(kv);
            foreach (var d in doc.Definitions)
                if (d.Kind == "mountType")          // format 6: the profile keeps them in a list of their own
                    result.MountTypes.Add(new TubeKitMountType { id = d.Id ?? "", displayName = d.Name ?? "", template = d.Template ?? "", contentId = d.ContentId ?? "" });
                else result.Definitions.Add(new TubeKitDefinition
                {
                    kind = d.Kind == "magazineFit" ? DefinitionKind.MagazineFit : DefinitionKind.Caliber,
                    id = d.Id ?? "",
                    displayName = d.Name ?? "",
                    template = d.Template ?? "",
                    contentId = d.ContentId ?? "",
                });
            foreach (var w in doc.Warnings) AddReaderWarning(w);
            if (doc.Version > PackageReader.ReaderVersion)
                issues.Info("This package is item package format " + doc.Version + ". This TubeKit reads format "
                            + PackageReader.ReaderVersion + ", so it skips kinds and ignores fields it does not know.");

            var items = new List<PkgItem>(doc.Items);
            if (items.Count == 0 && doc.Skins.Count == 0)
            {
                issues.Warning("The package has no item that can be imported.");
                return;
            }
            Plan(items);
            if (!options.Overwrite && !CheckFree()) return;
            if (!MakeFolders()) return;

            CopyFiles();
            ImportCopied();
            LoadCopied();
            UnpackMeshes(items);
            MakeMaterials(items);

            // the items that can be built, as the game would decide
            var keep = new List<PkgItem>();
            foreach (var it in items)
            {
                string why = WhyBroken(it);
                if (why == null) keep.Add(it);
                else result.Skipped.Add(new KeyValuePair<string, string>(it.Id, why));
            }
            if (keep.Count == 0 && doc.Skins.Count == 0)
            {
                issues.Warning("No item of the package could be imported. The skipped items list says why.");
                return;
            }

            SaveMeshes(keep);
            SaveMaterials(keep);
            result.Record = SaveRecord();
            foreach (var it in keep)
            {
                var prefab = ItemPrefab.Save(it, prefabAsset[it.Id], this, issues);
                if (prefab != null) result.Prefabs.Add(prefab);
            }
            // format 8: each skin on the game's items as a prefab of its own with TubeKit Skin
            foreach (var s in doc.Skins)
            {
                string why = WhyBroken(s);
                if (why != null) { result.Skipped.Add(new KeyValuePair<string, string>(s.Id, why)); continue; }
                var prefab = SkinPrefab(s, skinAsset[s.Id]);
                if (prefab != null) result.Prefabs.Add(prefab);
            }
            AddToProfile();
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------------------------------ reading
        /// <summary>items.json read exactly as the game reads it (Packages.Load). Null, with one error, when it cannot be read.</summary>
        internal static PkgDoc ReadPackage(string full, IssueList issues)
        {
            string json = Path.Combine(full, "items.json");
            if (!File.Exists(json))
            {
                issues.Error("The folder " + NameOf(full) + " has no items.json. Choose the folder of an item package.");
                return null;
            }
            string text;
            try { text = File.ReadAllText(json); }
            catch (Exception e)
            {
                issues.Error("items.json could not be read (" + e.Message.TrimEnd('.') + ").");
                return null;
            }
            var d = PackageReader.Read(text, rel =>
            {
                try
                {
                    var f = new FileInfo(FilePath(full, rel));
                    return f.Exists ? f.Length : -1;
                }
                catch (Exception) { return -1; }
            });
            if (d.Error != null)
            {
                var i = issues.Error(d.Error);
                i.Path = d.ErrorPath;
                return null;
            }
            return d;
        }

        static string FilePath(string folder, string rel) => Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));

        static string FullFolder(string packageFolder, IssueList issues)
        {
            if (string.IsNullOrWhiteSpace(packageFolder))
            {
                issues.Error("No package folder was given. Choose the folder of an item package.");
                return null;
            }
            string full;
            try { full = Path.GetFullPath(packageFolder.Trim()).TrimEnd('\\', '/'); }
            catch (Exception e)
            {
                issues.Error("The package folder is not a valid path (" + e.Message.TrimEnd('.') + ").");
                return null;
            }
            if (!Directory.Exists(full))
            {
                issues.Error("The folder " + NameOf(full) + " does not exist. Choose the folder of an item package.");
                return null;
            }
            return full;
        }

        internal static string NameOf(string path)
        {
            string n = Path.GetFileName((path ?? "").TrimEnd('\\', '/'));
            return string.IsNullOrEmpty(n) ? path : n;
        }

        void AddReaderWarning(string w)
        {
            string id = null, msg = w;
            int c = w.IndexOf(": ", StringComparison.Ordinal);
            if (c > 0)
            {
                string head = w.Substring(0, c);
                foreach (var it in doc.Items) if (it.Id == head) { id = head; msg = w.Substring(c + 2); break; }
            }
            issues.Warning(msg, null, id);
        }

        // ------------------------------------------------------------------------------------------ paths
        /// <summary>
        /// A project path inside Assets with forward slashes and no trailing slash, such as "Assets/FieldKit". Null,
        /// with why, for anything else.
        /// </summary>
        internal static string CheckAssetFolder(string assetFolder, out string why)
        {
            why = "The asset folder must be a folder inside Assets, such as Assets/FieldKit. Choose a folder inside Assets.";
            if (string.IsNullOrWhiteSpace(assetFolder)) return null;
            string f = assetFolder.Trim().Replace('\\', '/').TrimEnd('/');
            if (!f.StartsWith("Assets/", StringComparison.Ordinal) || f.Length <= 7) return null;
            foreach (var part in f.Split('/'))
            {
                if (part.Length == 0 || part == "." || part == ".." || part.Trim() != part || part.EndsWith(".", StringComparison.Ordinal)) return null;
                foreach (char ch in part) if (ch < 0x20 || "<>:\"|?*".IndexOf(ch) >= 0) return null;
            }
            try
            {
                string assets = Path.GetFullPath(Application.dataPath).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(Disk(f)) + Path.DirectorySeparatorChar;
                if (!full.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) return null;
            }
            catch (Exception) { return null; }
            why = null;
            return f;
        }

        /// <summary>The disk path of a project path.</summary>
        internal static string Disk(string assetPath)
        {
            string project = Path.GetDirectoryName(Path.GetFullPath(Application.dataPath));
            return Path.Combine(project, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        static readonly string[] Reserved =
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>A file name without extension made from text: no path characters, nothing Windows or Unity treats specially.</summary>
        internal static string SafeName(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") sb.Append(c < 0x20 || "<>:\"/\\|?*".IndexOf(c) >= 0 ? '_' : c);
            string r = sb.ToString().Trim().TrimEnd('.', ' ', '~');
            if (r.Length > 60) r = r.Substring(0, 60).TrimEnd('.', ' ', '~');
            if (r.Length == 0) r = "Unnamed";
            if (r[0] == '.') r = "_" + r.Substring(1);
            string stem = r.ToUpperInvariant();
            int dot = stem.IndexOf('.');
            if (dot >= 0) stem = stem.Substring(0, dot);
            if (Array.IndexOf(Reserved, stem.Trim()) >= 0) r = "_" + r;
            return r;
        }

        static string Unique(string name, HashSet<string> used)
        {
            string n = name;
            for (int k = 2; !used.Add(n); k++) n = name + "_" + k.ToString(CultureInfo.InvariantCulture);
            return n;
        }

        string Sub(string sub) => folder + "/" + sub;

        // ------------------------------------------------------------------------------------------ the plan
        /// <summary>Every asset path this import writes, from the package's order, so a second import of the same package names them alike.</summary>
        void Plan(List<PkgItem> items)
        {
            var usedMats = new HashSet<string>(StringComparer.Ordinal);
            var usedMeshes = new HashSet<int>();
            var usedSounds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var it in items)
            {
                foreach (var n in it.Nodes)
                {
                    if (n.Mesh.HasValue) usedMeshes.Add(n.Mesh.Value);
                    if (n.Mesh.HasValue || n.Primitive != null) foreach (var m in n.Materials) usedMats.Add(m);
                    foreach (var c in n.Colliders) if (c.Shape == "convexMesh" && c.Mesh.HasValue) usedMeshes.Add(c.Mesh.Value);
                }
                foreach (var kv in it.Sounds) usedSounds.Add(kv.Value);
                foreach (var t in it.Toggles)
                {
                    if (t.SoundOn != null) usedSounds.Add(t.SoundOn);
                    if (t.SoundOff != null) usedSounds.Add(t.SoundOff);
                }
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var m in doc.Materials)
            {
                if (!usedMats.Contains(m.Id)) continue;
                foreach (var p in Slots(m))
                    if (p != null && !texAsset.ContainsKey(p))
                        texAsset[p] = Sub("Textures") + "/" + Unique(SafeName(Path.GetFileNameWithoutExtension(p)), names) + ".f45t";
            }
            // format 6: the reticles of sights and scopes
            foreach (var it in items)
                foreach (var n in it.Nodes)
                    foreach (var p in Reticles(n))
                        if (!texAsset.ContainsKey(p))
                            texAsset[p] = Sub("Textures") + "/" + Unique(SafeName(Path.GetFileNameWithoutExtension(p)), names) + ".f45t";
            // format 7: a glove's maps
            foreach (var it in items)
                foreach (var p in GloveMaps(it))
                    if (!texAsset.ContainsKey(p))
                        texAsset[p] = Sub("Textures") + "/" + Unique(SafeName(Path.GetFileNameWithoutExtension(p)), names) + ".f45t";
            // format 8: a skin's maps
            foreach (var s in doc.Skins)
                foreach (var p in SkinMaps(s))
                    if (!texAsset.ContainsKey(p))
                        texAsset[p] = Sub("Textures") + "/" + Unique(SafeName(Path.GetFileNameWithoutExtension(p)), names) + ".f45t";
            names.Clear();
            foreach (var m in doc.Materials)
            {
                if (!usedMats.Contains(m.Id)) continue;
                string n = Unique(SafeName(m.Id), names);
                matAsset[m.Id] = Sub("Materials") + "/" + n + ".mat";
                if (n != m.Id)
                    issues.Warning("Material " + m.Id + " is saved as " + n + ".mat, so an export names it " + n + ".");
            }
            names.Clear();
            foreach (var m in doc.Meshes)
                if (usedMeshes.Contains(m.Id)) meshAsset[m.Id] = Sub("Meshes") + "/" + Unique(SafeName(m.Name), names) + ".asset";
            names.Clear();
            foreach (var s in doc.Sounds)
                if (usedSounds.Contains(s.Id)) soundAsset[s.Id] = Sub("Sounds") + "/" + Unique(SafeName(s.Id), names) + ".wav";
            PlanReplacements(names);
            names.Clear();
            var prefabNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var it in items)
            {
                if (it.Vendo != null && it.Vendo.Icon != null && !it.Vendo.IconMissing)
                    iconAsset[it.Id] = Sub("Icons") + "/" + Unique(SafeName(it.Id), names) + ".png";
                prefabAsset[it.Id] = Sub("Items") + "/" + Unique(SafeName(it.Id), prefabNames) + ".prefab";
            }
            foreach (var s in doc.Skins) skinAsset[s.Id] = Sub("Items") + "/" + Unique(SafeName(s.Id), prefabNames) + ".prefab";
        }

        /// <summary>
        /// The package's sounds.json, when it has one: read as TubeKit reads it, and each file a replacement names gets an
        /// asset path beside the package's sounds. A file that cannot be read leaves the replacements out, with a warning.
        /// </summary>
        void PlanReplacements(HashSet<string> names)
        {
            string path = Path.Combine(pkg, SoundFile.FileName);
            if (!File.Exists(path)) return;
            string text;
            try { text = File.ReadAllText(path); }
            catch (Exception e)
            {
                issues.Warning(SoundFile.FileName + " could not be read (" + e.Message.TrimEnd('.') + "), so its sound replacements are left out.");
                return;
            }
            var d = SoundFile.Read(text, rel =>
            {
                string full = FilePath(pkg, rel);
                if (!File.Exists(full)) return null;
                var all = File.ReadAllBytes(full);
                var head = new byte[Math.Min(all.Length, SoundFile.HeadBytes)];
                Array.Copy(all, head, head.Length);
                return SoundFile.Inspect(Path.GetFileName(full), head, all.LongLength);
            });
            if (d.Error != null)
            {
                issues.Warning(d.Error.TrimEnd('.') + ". Its sound replacements are left out.");
                return;
            }
            foreach (var m in d.Messages)
                if (m.Severity == SoundSeverity.Error) issues.Warning(SoundFile.FileName + ": " + m.Text);
            replaceDoc = d;
            foreach (var s in d.Specs)
                if (s.Valid)
                    foreach (var f in s.Files)
                        if (!replaceAsset.ContainsKey(f))
                            replaceAsset[f] = Sub("Sounds") + "/" + Unique(SafeName(Path.GetFileNameWithoutExtension(f)), names) + Path.GetExtension(f).ToLowerInvariant();
        }

        internal static string[] Slots(PkgMaterial m) => new[] { m.Base, m.Normal, m.Packed, m.EmissionMap };

        /// <summary>format 7: the map files a glove names, in the order base, normal, packed</summary>
        internal static List<string> GloveMaps(PkgItem it)
        {
            var list = new List<string>();
            if (it?.Gloves == null) return list;
            foreach (var p in new[] { it.Gloves.Base, it.Gloves.Normal, it.Gloves.Packed }) if (!string.IsNullOrEmpty(p)) list.Add(p);
            return list;
        }

        /// <summary>format 8: the map files a skin names, each once, in its materials' order</summary>
        internal static List<string> SkinMaps(PkgSkin s)
        {
            var list = new List<string>();
            if (s == null) return list;
            foreach (var m in s.Materials)
                foreach (var p in new[] { m.Base, m.Normal, m.Packed })
                    if (!string.IsNullOrEmpty(p) && !list.Contains(p)) list.Add(p);
            return list;
        }

        /// <summary>format 6: the reticle files a node's sight or scope names</summary>
        internal static List<string> Reticles(PkgNode n)
        {
            var list = new List<string>();
            if (n.Reflex != null && n.Reflex.Reticle != null) list.Add(n.Reflex.Reticle);
            if (n.Scope != null && n.Scope.Reticle != null) list.Add(n.Scope.Reticle);
            return list;
        }

        IEnumerable<string> AllTargets()
        {
            foreach (var p in texAsset.Values) yield return p;
            foreach (var p in soundAsset.Values) yield return p;
            foreach (var p in replaceAsset.Values) yield return p;
            foreach (var p in iconAsset.Values) yield return p;
            foreach (var p in meshAsset.Values) yield return p;
            foreach (var p in matAsset.Values) yield return p;
            foreach (var p in prefabAsset.Values) yield return p;
            foreach (var p in skinAsset.Values) yield return p;
            yield return Sub(RecordFile);
        }

        bool CheckFree()
        {
            foreach (var p in AllTargets())
                if (File.Exists(Disk(p)))
                {
                    issues.Error(p + " exists. Turn on Overwrite, or choose another asset folder.");
                    return false;
                }
            return true;
        }

        bool MakeFolders()
        {
            var want = new List<string> { folder };
            if (texAsset.Count > 0) want.Add(Sub("Textures"));
            if (meshAsset.Count > 0) want.Add(Sub("Meshes"));
            if (matAsset.Count > 0) want.Add(Sub("Materials"));
            if (soundAsset.Count > 0 || replaceAsset.Count > 0) want.Add(Sub("Sounds"));
            if (iconAsset.Count > 0) want.Add(Sub("Icons"));
            want.Add(Sub("Items"));
            foreach (var f in want)
            {
                if (EnsureFolder(f)) continue;
                issues.Error("The folder " + f + " could not be made. Check that the project's folder can be written.");
                return false;
            }
            return true;
        }

        static bool EnsureFolder(string f)
        {
            // any depth, and a folder already on disk that the project does not know yet
            return H3vrConvert.EnsureAssetFolder(f);
        }

        // ------------------------------------------------------------------------------------------ copied files
        void CopyFiles()
        {
            foreach (var kv in texAsset)
            {
                string why = CopyIn(kv.Key, kv.Value);
                if (why != null) texBroken[kv.Key] = "the texture " + kv.Key + " could not be copied (" + why.TrimEnd('.') + ")";
            }
            foreach (var kv in soundAsset)
            {
                var s = doc.Sound(kv.Key);
                string why = CopyIn(s.File, kv.Value);
                if (why != null) soundBroken[kv.Key] = "the sound " + s.File + " could not be copied (" + why.TrimEnd('.') + ")";
            }
            foreach (var kv in new Dictionary<string, string>(replaceAsset))
            {
                string why = CopyIn(kv.Key, kv.Value);
                if (why == null) continue;
                replaceAsset.Remove(kv.Key);
                issues.Warning("The sound " + kv.Key + " of " + SoundFile.FileName + " could not be copied (" + why.TrimEnd('.') + "), so the replacements that name it play without it.");
            }
            foreach (var kv in new Dictionary<string, string>(iconAsset))
            {
                var it = doc.Items.Find(x => x.Id == kv.Key);
                string why = CopyIn(it.Vendo.Icon, kv.Value);
                if (why != null)
                {
                    iconAsset.Remove(kv.Key);
                    issues.Warning("The picture " + it.Vendo.Icon + " could not be copied (" + why.TrimEnd('.') + "), so the game draws one.", null, it.Id);
                }
            }
        }

        /// <summary>Copies a package file over the asset path when its bytes differ. Null, or the reason it failed.</summary>
        string CopyIn(string rel, string assetPath)
        {
            var bytes = ImportFiles.Read(pkg, rel, out string why);
            if (bytes == null) return why ?? "it could not be read";
            string disk = Disk(assetPath);
            try
            {
                if (File.Exists(disk) && Same(File.ReadAllBytes(disk), bytes)) return null;
                File.WriteAllBytes(disk, bytes);
                changedFiles.Add(assetPath);
                return null;
            }
            catch (Exception e) { return e.Message; }
        }

        internal static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        void ImportCopied()
        {
            // the copied files become assets, in one batch
            if (changedFiles.Count > 0)
            {
                AssetDatabase.StartAssetEditing();
                try
                {
                    foreach (var p in changedFiles) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate);
                }
                finally { AssetDatabase.StopAssetEditing(); }
            }
            // then their importer settings, where they differ, in a second batch
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in iconAsset.Values) IconSettings(p);
                foreach (var p in soundAsset.Values) SoundSettings(p);
                foreach (var p in replaceAsset.Values) SoundSettings(p);
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        /// <summary>A VendO picture is kept as it is: readable, no mips, no compression, no resizing.</summary>
        static void IconSettings(string path)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            bool change = false;
            if (ti.textureType != TextureImporterType.Default) { ti.textureType = TextureImporterType.Default; change = true; }
            if (!ti.isReadable) { ti.isReadable = true; change = true; }
            if (ti.mipmapEnabled) { ti.mipmapEnabled = false; change = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; change = true; }
            if (ti.npotScale != TextureImporterNPOTScale.None) { ti.npotScale = TextureImporterNPOTScale.None; change = true; }
            if (!ti.sRGBTexture) { ti.sRGBTexture = true; change = true; }
            if (ti.maxTextureSize < 2048) { ti.maxTextureSize = 2048; change = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; change = true; }
            if (change) ti.SaveAndReimport();
        }

        /// <summary>A sound is kept as PCM, so its samples read back as they were written.</summary>
        static void SoundSettings(string path)
        {
            var ai = AssetImporter.GetAtPath(path) as AudioImporter;
            if (ai == null) return;
            var s = ai.defaultSampleSettings;
            if (s.compressionFormat == AudioCompressionFormat.PCM && s.loadType == AudioClipLoadType.DecompressOnLoad) return;
            s.compressionFormat = AudioCompressionFormat.PCM;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            ai.defaultSampleSettings = s;
            ai.SaveAndReimport();
        }

        void LoadCopied()
        {
            foreach (var kv in texAsset)
            {
                if (texBroken.ContainsKey(kv.Key)) continue;
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(kv.Value);
                if (t != null) textures[kv.Key] = t;
                else texBroken[kv.Key] = "the texture " + kv.Key + " could not be imported. Check that it is a converted texture file";
            }
            foreach (var kv in soundAsset)
            {
                if (soundBroken.ContainsKey(kv.Key)) continue;
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(kv.Value);
                if (c != null) clips[kv.Key] = c;
                else soundBroken[kv.Key] = "the sound " + doc.Sound(kv.Key).File + " could not be imported. Check that it is a WAV file";
            }
            foreach (var kv in replaceAsset)
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>(kv.Value);
                if (c != null) replaceClips[kv.Key] = c;
                else issues.Warning("The sound " + kv.Key + " of " + SoundFile.FileName + " could not be imported, so the replacements that name it play without it.");
            }
            foreach (var kv in iconAsset)
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(kv.Value);
                if (t != null) icons[kv.Key] = t;
                else issues.Warning("The picture " + kv.Value + " could not be imported, so the game draws one.", null, kv.Key);
            }
        }

        // ------------------------------------------------------------------------------------------ meshes and materials
        void UnpackMeshes(List<PkgItem> items)
        {
            if (meshAsset.Count == 0) return;
            var bin = ImportFiles.Read(pkg, PackageReader.MeshFile, out string why);
            foreach (var id in meshAsset.Keys)
            {
                var m = doc.Mesh(id);
                string what = "mesh " + id + " (" + m.Name + ")";
                if (bin == null) { meshBroken[id] = what + " could not be read: " + (why ?? "").TrimEnd('.'); continue; }
                try
                {
                    var mesh = MeshBlob.Unpack(bin, m, out string w);
                    if (mesh != null) meshes[id] = mesh;
                    else meshBroken[id] = what + " could not be read: " + (w ?? "the data is damaged").TrimEnd('.');
                }
                catch (Exception e)
                {
                    meshBroken[id] = what + " could not be read (" + e.GetType().Name + ": " + e.Message.TrimEnd('.') + ")";
                }
            }
        }

        void MakeMaterials(List<PkgItem> items)
        {
            foreach (var id in matAsset.Keys)
            {
                var m = doc.Material(id);
                string broken = null;
                foreach (var p in Slots(m))
                    if (p != null && texBroken.TryGetValue(p, out var w)) { broken = "material " + id + ": " + w; break; }
                if (broken != null) { matBroken[id] = broken; continue; }
                try
                {
                    var mat = MaterialBridge.Import(m, p => p != null && textures.TryGetValue(p, out var t) ? t : null);
                    if (mat != null) materials[id] = mat;
                    else matBroken[id] = "material " + id + " could not be made";
                }
                catch (Exception e)
                {
                    matBroken[id] = "material " + id + " could not be made (" + e.GetType().Name + ": " + e.Message.TrimEnd('.') + ")";
                }
            }
        }

        /// <summary>The first reason an item cannot be built from what this import made, as a path and a sentence, or null.</summary>
        string WhyBroken(PkgItem it)
        {
            for (int n = 0; n < it.Nodes.Count; n++)
            {
                var node = it.Nodes[n];
                string p = "nodes[" + n + "]";
                if (node.Mesh.HasValue && meshBroken.TryGetValue(node.Mesh.Value, out var mw)) return p + ".mesh: " + mw + ".";
                if (node.Mesh.HasValue || node.Primitive != null)
                    for (int k = 0; k < node.Materials.Count; k++)
                        if (matBroken.TryGetValue(node.Materials[k], out var why)) return p + ".materials[" + k + "]: " + why + ".";
                for (int k = 0; k < node.Colliders.Count; k++)
                {
                    var c = node.Colliders[k];
                    if (c.Shape == "convexMesh" && c.Mesh.HasValue && meshBroken.TryGetValue(c.Mesh.Value, out var cw))
                        return p + ".colliders[" + k + "].mesh: " + cw + ".";
                }
                foreach (var r in Reticles(node))
                    if (texBroken.TryGetValue(r, out var rw)) return p + "." + (node.Reflex != null ? "reflex" : "scope") + ".reticle: " + rw + ".";
            }
            if (it.Gloves != null)
                foreach (var kv in new[] { new KeyValuePair<string, string>("base", it.Gloves.Base), new KeyValuePair<string, string>("normal", it.Gloves.Normal), new KeyValuePair<string, string>("packed", it.Gloves.Packed) })
                    if (kv.Value != null && texBroken.TryGetValue(kv.Value, out var gw)) return "gloves.material." + kv.Key + ": " + gw + ".";
            foreach (var kv in it.Sounds)
                if (soundBroken.TryGetValue(kv.Value, out var sw)) return "sounds." + kv.Key + ": " + sw + ".";
            for (int k = 0; k < it.Toggles.Count; k++)
            {
                var t = it.Toggles[k];
                if (t.SoundOn != null && soundBroken.TryGetValue(t.SoundOn, out var a)) return "toggles[" + k + "].soundOn: " + a + ".";
                if (t.SoundOff != null && soundBroken.TryGetValue(t.SoundOff, out var b)) return "toggles[" + k + "].soundOff: " + b + ".";
            }
            return null;
        }

        /// <summary>format 8: the first reason a skin cannot be made from what this import made, or null</summary>
        string WhyBroken(PkgSkin s)
        {
            for (int k = 0; k < s.Materials.Count; k++)
            {
                var m = s.Materials[k];
                foreach (var kv in new[] { new KeyValuePair<string, string>("base", m.Base), new KeyValuePair<string, string>("normal", m.Normal), new KeyValuePair<string, string>("packed", m.Packed) })
                    if (kv.Value != null && texBroken.TryGetValue(kv.Value, out var why)) return "materials[" + k + "]." + kv.Key + ": " + why + ".";
            }
            return null;
        }

        /// <summary>format 8: a skin as a prefab with TubeKit Skin at path, its maps the textures this import made. Null on a failure, with one error</summary>
        GameObject SkinPrefab(PkgSkin s, string path)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var c = root.AddComponent<TubeKitSkin>();
                c.id = s.Id ?? "";
                c.skinName = s.Name ?? "";
                c.items = new List<string>(s.Items);
                foreach (var m in s.Materials)
                {
                    var row = new TubeKitSkinMaterial
                    {
                        material = m.Material ?? "",
                        mode = m.Mode == PackageReader.Replace ? SkinMode.Replace : SkinMode.Overlay,
                        baseMap = TextureOf(m.Base),
                        normalMap = TextureOf(m.Normal),
                        packedMap = TextureOf(m.Packed),
                    };
                    if (m.Color != null) row.tint = new OptionalColor(new Color(m.Color[0], m.Color[1], m.Color[2], m.Color.Length > 3 ? m.Color[3] : 1f));
                    if (m.NormalScale.HasValue) row.normalStrength = new OptionalFloat(m.NormalScale.Value);
                    c.materials.Add(row);
                }
                var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
                if (saved == null) issues.Error("The skin " + s.Id + " could not be saved at " + path + ".", null, s.Id);
                return saved;
            }
            finally { Object.DestroyImmediate(root); }
        }

        void SaveMeshes(List<PkgItem> keep)
        {
            var used = new HashSet<int>();
            foreach (var it in keep)
                foreach (var n in it.Nodes)
                {
                    if (n.Mesh.HasValue) used.Add(n.Mesh.Value);
                    foreach (var c in n.Colliders) if (c.Shape == "convexMesh" && c.Mesh.HasValue) used.Add(c.Mesh.Value);
                }
            foreach (var id in new List<int>(meshes.Keys))
            {
                if (!used.Contains(id)) { Object.DestroyImmediate(meshes[id]); meshes.Remove(id); continue; }
                meshes[id] = SaveAsset(meshes[id], meshAsset[id]);
            }
        }

        void SaveMaterials(List<PkgItem> keep)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var it in keep)
                foreach (var n in it.Nodes)
                    if (n.Mesh.HasValue || n.Primitive != null) foreach (var m in n.Materials) used.Add(m);
            foreach (var id in new List<string>(materials.Keys))
            {
                if (!used.Contains(id)) { Object.DestroyImmediate(materials[id]); materials.Remove(id); continue; }
                materials[id] = SaveAsset(materials[id], matAsset[id]);
            }
        }

        /// <summary>
        /// Saves a new object at a path. An asset of the same type there gets the new content in place and keeps its
        /// GUID: the new object is then destroyed and the old one returned.
        /// </summary>
        T SaveAsset<T>(T fresh, string path) where T : Object
        {
            fresh.name = Path.GetFileNameWithoutExtension(path);
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing is T old)
            {
                EditorUtility.CopySerialized(fresh, old);
                old.name = fresh.name;
                EditorUtility.SetDirty(old);
                Object.DestroyImmediate(fresh);
                return old;
            }
            if (existing != null || File.Exists(Disk(path)))
            {
                issues.Warning(path + " held something else, and was replaced.");
                AssetDatabase.DeleteAsset(path);
            }
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }

        TubeKitImportRecord SaveRecord()
        {
            string path = Sub(RecordFile);
            var rec = AssetDatabase.LoadAssetAtPath<TubeKitImportRecord>(path);
            bool isNew = rec == null;
            if (isNew) rec = ScriptableObject.CreateInstance<TubeKitImportRecord>();
            rec.source = doc.Source ?? "";
            rec.producer = doc.Producer ?? "";
            rec.originJson = "";
            rec.shippable = true;
            if (ImportFiles.ReadOrigin(pkg, out bool ship, out string reason))
            {
                var bytes = ImportFiles.Read(pkg, ImportFiles.OriginMarker, out _);
                rec.originJson = bytes != null ? new UTF8Encoding(false).GetString(bytes).TrimStart('﻿') : "";
                rec.shippable = ship;
                if (!ship)
                    issues.Info("The converter marked these items as not your own work. " + (reason ?? "")
                                + (string.IsNullOrEmpty(reason) || reason.EndsWith(".", StringComparison.Ordinal) ? "" : ".")
                                + " A profile makes a zip of them only when Converted Items Are Mine is on.");
            }
            rec.importedOn = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            rec.importedFromPath = string.IsNullOrEmpty(sourceName) ? NameOf(pkg) : NameOf(sourceName);
            if (isNew) return SaveAsset(rec, path);
            EditorUtility.SetDirty(rec);
            return rec;
        }

        void AddToProfile()
        {
            var p = options.AddTo;
            if (p == null && replaceDoc != null && replaceDoc.Specs.Count > 0)
                issues.Info("The package has " + replaceDoc.Specs.Count + " sound replacements in " + SoundFile.FileName
                            + ". Import it into a profile to add them to its Sound Replacements.");
            if (p == null || result.Prefabs.Count == 0) return;
            Undo.RecordObject(p, "Add imported items");
            if (p.items == null) p.items = new List<GameObject>();
            foreach (var go in result.Prefabs) if (go != null && !p.items.Contains(go)) p.items.Add(go);
            // the package's own calibers and fits: the items name them as own:<id>
            if (p.definitions == null) p.definitions = new List<TubeKitDefinition>();
            // format 6: the package's mount types: its attachments, mounts, and rails name them as own:<id>
            if (p.mountTypes == null) p.mountTypes = new List<TubeKitMountType>();
            foreach (var m in result.MountTypes)
            {
                int at = p.mountTypes.FindIndex(x => x != null && (x.id ?? "").Trim() == m.id);
                var copy = new TubeKitMountType { id = m.id, displayName = m.displayName, template = m.template, contentId = m.contentId };
                if (at >= 0)
                {
                    var old = p.mountTypes[at];
                    if (old.template != m.template || old.displayName != m.displayName || (old.contentId ?? "") != m.contentId)
                        issues.Warning("The profile's mount type " + m.id + " was replaced by the package's.", p);
                    p.mountTypes[at] = copy;
                }
                else p.mountTypes.Add(copy);
            }
            foreach (var d in result.Definitions)
            {
                int at = p.definitions.FindIndex(x => x != null && (x.id ?? "").Trim() == d.id);
                var copy = new TubeKitDefinition { kind = d.kind, id = d.id, displayName = d.displayName, template = d.template, contentId = d.contentId };
                if (at >= 0)
                {
                    var old = p.definitions[at];
                    if (old.kind != d.kind || old.template != d.template || old.displayName != d.displayName || (old.contentId ?? "") != d.contentId)
                        issues.Warning("The profile's definition " + d.id + " was replaced by the package's.", p);
                    p.definitions[at] = copy;
                }
                else p.definitions.Add(copy);
            }
            AddReplacements(p);
            EditorUtility.SetDirty(p);
        }

        /// <summary>
        /// The package's sound replacements as the profile's Sound Replacements, each with its clips. One of an earlier
        /// import, the same sound kept to the same items, is replaced in place, so importing again adds no second line.
        /// </summary>
        void AddReplacements(TubeKitModProfile p)
        {
            if (replaceDoc == null || replaceDoc.Specs.Count == 0) return;
            if (p.soundReplacements == null) p.soundReplacements = new List<TubeKitSoundReplacement>();
            int added = 0, replaced = 0;
            foreach (var s in replaceDoc.Specs)
            {
                if (!s.Valid) continue;
                var row = new TubeKitSoundReplacement
                {
                    sound = s.Sound ?? "",
                    items = string.Join(", ", s.Items.ToArray()),
                    levels = string.Join(", ", s.Levels.ToArray()),
                    surfaces = string.Join(", ", s.Surfaces.ToArray()),
                    line = s.Line ?? "",
                    mode = s.Mode == SoundSpec.Layer ? TubeKitSoundMode.Layer : s.Mode == SoundSpec.Mute ? TubeKitSoundMode.Mute : TubeKitSoundMode.Replace,
                    loop = s.Loop == SoundSpec.LoopOn ? TubeKitSoundLoop.Loop : s.Loop == SoundSpec.LoopOff ? TubeKitSoundLoop.Once : TubeKitSoundLoop.Auto,
                    volume = new Vector2(s.VolumeMin, s.VolumeMax),
                    pitch = new Vector2(s.PitchMin, s.PitchMax),
                    priority = s.Priority,
                };
                foreach (var f in s.Files) if (replaceClips.TryGetValue(f, out var c) && c != null) row.clips.Add(c);
                if (row.clips.Count == 0 && row.mode != TubeKitSoundMode.Mute) continue;
                string key = SameRowKey(row);
                int at = p.soundReplacements.FindIndex(x => x != null && SameRowKey(x) == key);
                if (at >= 0) { p.soundReplacements[at] = row; replaced++; }
                else { p.soundReplacements.Add(row); added++; }
            }
            if (added + replaced > 0)
                issues.Info("The profile's Sound Replacements have the converted items' own sounds: " + added + " added"
                            + (replaced > 0 ? ", " + replaced + " replaced from an earlier import" : "") + ".", p);
        }

        static string SameRowKey(TubeKitSoundReplacement r)
        {
            var items = SoundExport.Split(r.items);
            items.Sort(StringComparer.Ordinal);
            return (r.sound ?? "").Trim() + "|" + string.Join(",", items.ToArray());
        }

        // ------------------------------------------------------------------------------------------ for ItemPrefab
        internal Mesh MeshOf(int id) => meshes.TryGetValue(id, out var m) ? m : null;
        internal Material MaterialOf(string id) => id != null && materials.TryGetValue(id, out var m) ? m : null;
        internal AudioClip ClipOf(string soundId) => soundId != null && clips.TryGetValue(soundId, out var c) ? c : null;
        internal Texture2D IconOf(string itemId) => icons.TryGetValue(itemId, out var t) ? t : null;
        /// <summary>format 6: the imported texture of a package file, such as a reticle, or null</summary>
        internal Texture2D TextureOf(string rel) => rel != null && textures.TryGetValue(rel, out var t) ? t : null;
        internal TubeKitImportRecord Record => result.Record;
    }
}
