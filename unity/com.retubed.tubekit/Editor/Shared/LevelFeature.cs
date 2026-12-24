// COPY of src\Levels\Backend\LevelFeature.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// A level feature: one named part of a level, such as navigation for enemies, in files of its own, added with one line
// in LevelFeatureList.cs. docs\LEVEL_FEATURES.md says how to add one, with navigation as the worked example.
//
// A feature is one partial class in up to three files, one per place it runs:
//   src\Levels\Features\<Name>\<Name>Feature.cs          its part of levels.json: reading, rules, messages (this side)
//   src\Levels\Features\<Name>\<Name>Feature.Game.cs     its steps in the game (LevelFeature.Game.cs)
//   unity\...\Editor\Levels\Features\<Name>Feature.Editor.cs   its export, checks, and inspector (LevelFeature.Editor.cs)
// This file is the part every reader shares: the game, TubeKit for Unity (a copy in Editor\Shared, made by
// tools\sync_unity_shared.py), and the offline test (tests\levels\test_levels.py). It names no Unity or game type.
// The Python validator has its own list (python\tubekit_py\levelfeatures) with the same rules and messages.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit.Backend
{
    internal abstract partial class LevelFeature
    {
        /// <summary>the feature's name in lower camel case, as its log lines, docs, and Python module say it, such as "navigation"</summary>
        internal abstract string Name { get; }

        /// <summary>
        /// where the feature runs among the others, lower first: the readers read its fields in this order, and the game
        /// runs each phase's steps in this order and the teardown in the reverse. Each feature has its own number from the
        /// table in LevelFeatureList.cs. Never the file order
        /// </summary>
        internal abstract int Order { get; }

        /// <summary>
        /// Reads the feature's fields of a level, after the level's own fields and before its nodes. Throw a mistake
        /// (LevelReader's value helpers do) when the level would be wrong without the part: the level is left out with
        /// the message. Use r.Warn and leave the part out when the level is fine without it.
        /// </summary>
        internal virtual void ReadLevel(LevelRead r, JValue level, LvlLevel l) { }

        /// <summary>Reads the feature's fields of a node, after the node's own fields. path is "nodes[N]".</summary>
        internal virtual void ReadNode(LevelRead r, JValue node, string path, int index, LvlLevel l, LvlNode n) { }

        /// <summary>Checks what needs the whole level, after every node was read: node indexes, counts, and limits.</summary>
        internal virtual void CheckLevel(LevelRead r, LvlLevel l) { }

        /// <summary>
        /// The oldest level file format that shows this level correctly with the feature's part: 1 when a reader that
        /// ignores the fields still shows the level as meant (a missing extra), the format that brought the feature
        /// when the level is wrong without it. docs\LEVEL_FEATURES.md, "minReader".
        /// </summary>
        internal virtual int MinReader(LvlLevel l) => 1;

        /// <summary>what the level's part costs, for the checks that add up every feature's (LevelBudget)</summary>
        internal virtual void Budget(LvlLevel l, LevelBudget b) { }

        /// <summary>everything the feature read of a level, defaults included, as one text. Null: nothing. The offline test compares it with Python's digest</summary>
        internal virtual string Digest(LvlLevel l) => null;

        /// <summary>everything the feature read of a node, as Digest. Null: nothing</summary>
        internal virtual string DigestNode(LvlNode n) => null;

        /// <summary>
        /// The action words of a TubeKit On Signal that this feature carries out on a node, such as "spawn", or null.
        /// The motion feature's readers accept them in a level's listeners, and the game hands each to the feature that
        /// registered it (LevelMotion.AddAction). docs\LEVEL_FEATURES.md, "Signals".
        /// </summary>
        internal virtual string[] SignalWords => null;

        public override string ToString() => Name;
    }

    /// <summary>what a feature's reading works with: the file being read, the level, items.json beside it, and the files</summary>
    internal sealed class LevelRead
    {
        internal readonly LvlDoc Doc;
        internal readonly PkgDoc Items;
        readonly Func<string, long> fileSize;
        internal LvlLevel Level;

        internal LevelRead(LvlDoc doc, PkgDoc items, Func<string, long> fileSize)
        {
            Doc = doc;
            Items = items;
            this.fileSize = fileSize;
        }

        /// <summary>true when files are checked (the game and the export check them, a bare read does not)</summary>
        internal bool ChecksFiles => fileSize != null;

        /// <summary>a file's size in bytes by its path in the package, or -1 when it is missing (also when files are not checked)</summary>
        internal long FileSize(string rel) => fileSize != null ? fileSize(rel) : -1;

        /// <summary>a warning of the level, "id: path: what": the level is read, and the game and the export say it</summary>
        internal void Warn(string path, string what) => Doc.Warnings.Add(Level.Id + ": " + path + ": " + what);
    }

    /// <summary>
    /// What a level costs in all, its own part and every feature's: memory, triangles, and the time its build holds the
    /// view black. TubeKit for Unity warns when a total passes its limit. A feature adds its part in Budget.
    /// </summary>
    internal sealed class LevelBudget
    {
        internal enum Kind
        {
            /// <summary>bytes of textures, meshes, and other data the level keeps loaded</summary>
            Memory,
            /// <summary>triangles drawn</summary>
            Triangles,
            /// <summary>milliseconds the build adds while the view is black</summary>
            LoadTime,
        }

        /// <summary>the totals above which TubeKit for Unity warns</summary>
        internal const long MemoryLimit = 1024L * 1024 * 1024, TrianglesLimit = 3000000, LoadTimeLimit = 10000;

        readonly List<KeyValuePair<Kind, KeyValuePair<long, string>>> parts = new List<KeyValuePair<Kind, KeyValuePair<long, string>>>();

        /// <summary>adds a part, such as Add(Kind.Memory, 4194304, "lightmaps")</summary>
        internal void Add(Kind kind, long amount, string what)
        {
            if (amount <= 0) return;
            parts.Add(new KeyValuePair<Kind, KeyValuePair<long, string>>(kind, new KeyValuePair<long, string>(amount, what ?? "")));
        }

        internal long Total(Kind kind)
        {
            long t = 0;
            foreach (var p in parts) if (p.Key == kind) t += p.Value.Key;
            return t;
        }

        internal static long Limit(Kind kind) => kind == Kind.Memory ? MemoryLimit : kind == Kind.Triangles ? TrianglesLimit : LoadTimeLimit;

        /// <summary>one sentence per total above its limit, naming the largest parts, for TubeKit for Unity's warning</summary>
        internal List<string> Over()
        {
            var all = new List<string>();
            foreach (Kind k in new[] { Kind.Memory, Kind.Triangles, Kind.LoadTime })
            {
                var line = Over(k);
                if (line != null) all.Add(line);
            }
            return all;
        }

        /// <summary>the sentence of one total above its limit, or null when it is within</summary>
        internal string Over(Kind k)
        {
            long total = Total(k);
            if (total <= Limit(k)) return null;
            var mine = new List<KeyValuePair<long, string>>();
            foreach (var p in parts) if (p.Key == k) mine.Add(p.Value);
            mine.Sort((a, b) => b.Key.CompareTo(a.Key));
            var names = new List<string>();
            for (int i = 0; i < mine.Count && i < 3; i++) names.Add(mine[i].Value + " " + Amount(k, mine[i].Key));
            string most = string.Join(", ", names.ToArray());
            if (k == Kind.Memory) return "The level's data takes " + Amount(k, total) + " in all, above " + Amount(k, Limit(k)) + ". The most: " + most + ".";
            if (k == Kind.Triangles) return "The level has " + Amount(k, total) + " in all, above " + Amount(k, Limit(k)) + ". The most: " + most + ".";
            return "The level's build takes about " + Amount(k, total) + " while the view is black, above " + Amount(k, Limit(k)) + ". The most: " + most + ".";
        }

        internal static string Amount(Kind k, long v)
        {
            if (k == Kind.Memory) return (v / (1024.0 * 1024.0)).ToString("0", CultureInfo.InvariantCulture) + " MB";
            if (k == Kind.Triangles) return v.ToString("N0", CultureInfo.InvariantCulture) + " triangles";
            return (v / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + " s";
        }
    }

    /// <summary>
    /// A level feature's own files of the package (LevelContext.ReadFiles): the path rule, the size limits, and the read
    /// on a worker, which touches nothing of Unity and never throws. A path must be the item package's safe path
    /// (PackageReader.SafePath: forward slashes, no "..", not rooted, no drive) and still lie inside the package folder
    /// once made full.
    /// </summary>
    internal static class LevelFiles
    {
        /// <summary>
        /// the largest file a feature reads: a 4096 x 4096 lightmap in half floats with no mips is 128 MB (in BC6H it is
        /// 16 MB), the largest honest file of a level, with room
        /// </summary>
        internal const long MostFileBytes = 160L * 1024 * 1024;
        /// <summary>all files of one read: 32 lightmaps of 2048 x 2048 in half floats (32 MB each) with their direction maps, the most a level holds</summary>
        internal const long MostTotalBytes = 1536L * 1024 * 1024;

        /// <summary>null when the path may be read, else why not, in the item package reader's words. full is the file's full path</summary>
        internal static string Refusal(string folder, string rel, out string full)
        {
            full = null;
            if (!PackageReader.SafePath(rel)) return rel + ": must be a path inside the package, with forward slashes.";
            try
            {
                string root = System.IO.Path.GetFullPath(folder);
                if (!root.EndsWith(System.IO.Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)) root += System.IO.Path.DirectorySeparatorChar;
                full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, rel.Replace('/', System.IO.Path.DirectorySeparatorChar)));
                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) { full = null; return rel + ": must be a path inside the package, with forward slashes."; }
            }
            catch (Exception) { full = null; return rel + ": must be a path inside the package, with forward slashes."; }
            return null;
        }

        /// <summary>one read of files on a worker: the files, and what was left out</summary>
        internal sealed class Read
        {
            internal System.Threading.Tasks.Task<Dictionary<string, byte[]>> Task;
            readonly List<string> problems = new List<string>();
            internal void Problem(string p) { lock (problems) problems.Add(p); }
            internal string[] Problems() { lock (problems) return problems.ToArray(); }
        }

        /// <summary>starts the read. folder null (a level built in code): nothing is read, nothing is said</summary>
        internal static Read Start(string folder, IEnumerable<string> paths)
        {
            var read = new Read();
            var list = new List<string>();
            if (paths != null) foreach (var p in paths) if (p != null && !list.Contains(p)) list.Add(p);
            if (folder == null || list.Count == 0)
            {
                read.Task = System.Threading.Tasks.Task.FromResult(new Dictionary<string, byte[]>(StringComparer.Ordinal));
                return read;
            }
            read.Task = System.Threading.Tasks.Task.Run(() => ReadAll(folder, list, read));
            return read;
        }

        static Dictionary<string, byte[]> ReadAll(string folder, List<string> list, Read read)
        {
            var d = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            long total = 0;
            foreach (var rel in list)
            {
                try
                {
                    string why = Refusal(folder, rel, out string full);
                    if (why != null) { read.Problem("The file " + why + " It is left out."); continue; }
                    var info = new System.IO.FileInfo(full);
                    if (!info.Exists) { read.Problem("The file " + rel + " is missing, so it is left out."); continue; }
                    if (info.Length > MostFileBytes) { read.Problem("The file " + rel + " is " + (info.Length >> 20) + " MB, above the " + (MostFileBytes >> 20) + " MB a level's file may have, so it is left out."); continue; }
                    if (total + info.Length > MostTotalBytes) { read.Problem("The file " + rel + " would bring the level's files above " + (MostTotalBytes >> 20) + " MB, so it is left out."); continue; }
                    var bytes = System.IO.File.ReadAllBytes(full);
                    total += bytes.LongLength;
                    d[rel] = bytes;
                }
                catch (Exception e) { read.Problem("The file " + rel + " could not be read (" + e.Message.TrimEnd('.') + "), so it is left out."); }
            }
            return d;
        }
    }

    /// <summary>the parts features read of a level or a node, by their type</summary>
    internal sealed class LvlParts
    {
        readonly Dictionary<Type, object> map = new Dictionary<Type, object>();

        /// <summary>the part of this type, or null</summary>
        internal T Get<T>() where T : class => map.TryGetValue(typeof(T), out var v) ? (T)v : null;

        internal void Set<T>(T part) where T : class
        {
            if (part == null) map.Remove(typeof(T));
            else map[typeof(T)] = part;
        }

        internal int Count => map.Count;
    }
}
