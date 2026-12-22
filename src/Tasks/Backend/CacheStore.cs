// Where a cache lives and how it is replaced, with no Unity or BepInEx type, so tests\tasks\ runs the same code outside
// the game. Generalized from the original mod's CacheStore.
//
//   <cache>             the cache a mod reads
//   <cache>.lock        held open, unshared, by the game (or a converter run by hand) that writes the cache
//   <cache>.new-<pid>   work in progress. It becomes <cache> only when the work finished and the check passed
//   <cache>.old         the cache being replaced, for the moment of the swap
//   <cache>.task_log.txt the last task's log
//
// A cache is good only when its manifest.json (written last) says complete, has the mod's format, a new enough producer,
// and every file it lists at its size. A folder that is still being written is never named <cache>, so a crash or a
// second copy of the game can never make a half-written cache look good. The manifest's field names are the original mod's,
// so its cache is read as it is: {"format": 8, "extractor": "2.11.0", "complete": true, "total_bytes": N,
// "files": {"rel/path": {"size": N, ...}, ...}}.
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace TubeKit.Backend
{
    internal static class CacheStore
    {
        internal const string LockSuffix = ".lock", NewSuffix = ".new-", OldSuffix = ".old", LogSuffix = ".task_log.txt";
        internal const string ManifestName = "manifest.json";

        // the locks this process holds, by full path: a second TryLock in the same game is refused like one from another
        // copy of the game, and MoveFrom knows when the caller already holds the lock
        static readonly Dictionary<string, FileStream> held = new Dictionary<string, FileStream>(StringComparer.OrdinalIgnoreCase);

        internal static string Full(string dir) => Path.GetFullPath(dir).TrimEnd('\\', '/');

        internal static bool SamePath(string a, string b) =>
            string.Equals(Full(a), Full(b), StringComparison.OrdinalIgnoreCase);

        // ---------------------------------------------------------------------------------------------- the check

        /// <summary>null when the cache is good, else why not as a short sentence (no period). Reads files only</summary>
        internal static string Check(string dir, int format, string minProducer, IList<string> runTimeFiles)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return "there is no cache yet";
                string mp = Path.Combine(dir, ManifestName);
                if (!File.Exists(mp)) return "the cache is incomplete";
                JObject m;
                try { m = JObject.Parse(File.ReadAllText(mp)); }
                catch (Exception) { return "the cache is incomplete"; }
                if (m["complete"]?.Type != JTokenType.Boolean || !(bool)m["complete"]) return "the cache is incomplete";
                if (!(m["files"] is JObject files)) return "the cache is incomplete";
                int have = m["format"]?.Type == JTokenType.Integer ? (int)m["format"] : -1;
                if (have < format) return "the cache was made by an older version of the mod";
                if (have > format) return "the cache was made by a newer version of the mod";
                if (!string.IsNullOrEmpty(minProducer))
                {
                    string producer = m["extractor"]?.Type == JTokenType.String ? (string)m["extractor"] : null;
                    if (string.IsNullOrEmpty(producer) || Versions.Compare(producer, minProducer) < 0)
                        return "the cache was made by an older version of the mod";
                }
                foreach (var kv in files)
                {
                    if (IsRunTimeFile(kv.Key, runTimeFiles)) continue;
                    long size = -1;
                    var entry = kv.Value as JObject;
                    if (entry?["size"] != null && entry["size"].Type == JTokenType.Integer) size = (long)entry["size"];
                    var p = Path.Combine(dir, kv.Key.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(p) || (size >= 0 && new FileInfo(p).Length != size))
                        return "the cache is damaged (" + kv.Key + " is missing or the wrong size)";
                }
                return null;
            }
            catch (Exception e)
            {
                return "the cache could not be read (" + e.GetType().Name + ": " + e.Message + ")";
            }
        }

        /// <summary>
        /// a file the mod writes into the cache at run time, which the check skips. Patterns use "/" and match in any case.
        /// "*" matches any run of characters within one folder name. A pattern that ends in "/*" matches everything below
        /// that folder. "vendo_*.png" matches only at the top. Null or empty patterns match nothing
        /// </summary>
        internal static bool IsRunTimeFile(string rel, IList<string> patterns)
        {
            if (string.IsNullOrEmpty(rel) || patterns == null) return false;
            var r = rel.Replace('\\', '/').TrimStart('/');
            foreach (var raw in patterns)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                var p = raw.Replace('\\', '/').TrimStart('/');
                if (p.EndsWith("/*", StringComparison.Ordinal))
                {
                    var prefix = p.Substring(0, p.Length - 1);
                    if (prefix.IndexOf('*') < 0)
                    {
                        if (r.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
                        continue;
                    }
                }
                if (Glob(p, 0, r, 0)) return true;
            }
            return false;
        }

        static bool Glob(string p, int pi, string s, int si)
        {
            while (pi < p.Length)
            {
                char c = p[pi];
                if (c == '*')
                {
                    for (int k = si; k <= s.Length; k++)
                    {
                        if (Glob(p, pi + 1, s, k)) return true;
                        if (k < s.Length && s[k] == '/') break;
                    }
                    return false;
                }
                if (si >= s.Length || char.ToLowerInvariant(c) != char.ToLowerInvariant(s[si])) return false;
                pi++;
                si++;
            }
            return si == s.Length;
        }

        /// <summary>the manifest's total_bytes, or -1</summary>
        internal static long TotalBytes(string dir)
        {
            try
            {
                var m = JObject.Parse(File.ReadAllText(Path.Combine(dir, ManifestName)));
                return m["total_bytes"]?.Type == JTokenType.Integer ? (long)m["total_bytes"] : -1;
            }
            catch (Exception) { return -1; }
        }

        // ---------------------------------------------------------------------------------------------- the lock

        sealed class Held : IDisposable
        {
            readonly string key;
            FileStream stream;

            internal Held(string key, FileStream stream) { this.key = key; this.stream = stream; }

            public void Dispose()
            {
                FileStream s;
                lock (held)
                {
                    s = stream;
                    stream = null;
                    if (s != null && held.TryGetValue(key, out var mine) && mine == s) held.Remove(key);
                }
                try { s?.Dispose(); } catch (Exception) { }
            }
        }

        /// <summary>
        /// the lock for writing the cache, or null when another program (or another task of this game) holds it. Dispose
        /// it to let go. The system lets go too when the process ends, so a crash leaves no stale lock: a lock file that
        /// is left over but not held is simply taken
        /// </summary>
        internal static IDisposable TryLock(string cacheDir)
        {
            string key;
            try { key = Full(cacheDir); }
            catch (Exception) { return null; }
            lock (held)
            {
                if (held.ContainsKey(key)) return null;
                try
                {
                    var parent = Path.GetDirectoryName(key);
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    var fs = new FileStream(key + LockSuffix, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
                    held[key] = fs;
                    return new Held(key, fs);
                }
                catch (IOException) { return null; }
                catch (UnauthorizedAccessException) { return null; }
            }
        }

        /// <summary>true when this process holds the lock of cacheDir</summary>
        internal static bool HoldsLock(string cacheDir)
        {
            try { lock (held) return held.ContainsKey(Full(cacheDir)); }
            catch (Exception) { return false; }
        }

        // ---------------------------------------------------------------------------------------------- the folders

        internal static string TempDir(string cacheDir, int pid) => Full(cacheDir) + NewSuffix + pid;

        internal static string LogPath(string cacheDir) => Full(cacheDir) + LogSuffix;

        static bool IsEmpty(string dir) => Directory.GetFileSystemEntries(dir).Length == 0;

        /// <summary>a folder TubeKit may replace whole: missing, empty, or one that holds a manifest (or a converter's log
        /// from a cache that failed). A folder a player chose that holds other files is never replaced or deleted</summary>
        internal static bool IsOurs(string dir)
        {
            try
            {
                if (!Directory.Exists(dir) || IsEmpty(dir)) return true;
                foreach (var n in new[] { ManifestName, "extract_log.txt", "task_log.txt" })
                    if (File.Exists(Path.Combine(dir, n))) return true;
                return false;
            }
            catch (Exception) { return false; }
        }

        /// <summary>with the lock held: what earlier runs left (unfinished work, a swap cut short) is deleted. Returns the
        /// folders that could not be deleted (in use)</summary>
        internal static List<string> CleanLeftovers(string cacheDir)
        {
            var left = new List<string>();
            var full = Full(cacheDir);
            var parent = Path.GetDirectoryName(full);
            if (string.IsNullOrEmpty(parent) || !Directory.Exists(parent)) return left;
            var name = Path.GetFileName(full);
            foreach (var d in Directory.GetDirectories(parent, name + ".*"))
            {
                var n = Path.GetFileName(d);
                if (!n.StartsWith(name + NewSuffix, StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(n, name + OldSuffix, StringComparison.OrdinalIgnoreCase))
                    continue;
                try { Directory.Delete(d, true); }
                catch (Exception) { left.Add(d); }
            }
            return left;
        }

        /// <summary>with the lock held: the finished work in tmp becomes the cache. The old cache, if any, is moved aside
        /// first and deleted after. When the second move fails, the old cache is put back. Throws with the reason</summary>
        internal static void Commit(string tmp, string cacheDir)
        {
            if (!IsOurs(cacheDir))
                throw new IOException(OtherFiles);
            string full = Full(cacheDir), old = full + OldSuffix;
            if (Directory.Exists(old)) Directory.Delete(old, true);
            if (Directory.Exists(full)) Directory.Move(full, old);
            try { Directory.Move(tmp, full); }
            catch (Exception)
            {
                if (Directory.Exists(old) && !Directory.Exists(full)) Directory.Move(old, full);
                throw;
            }
            try { if (Directory.Exists(old)) Directory.Delete(old, true); } catch (Exception) { }
        }

        internal const string OtherFiles = "The cache folder holds other files. Set the folder to an empty one, or clear it.";

        internal enum Moved { Nothing, Moved, Failed }

        /// <summary>
        /// an earlier release's cache at oldDir becomes cacheDir, once, with its kept logs. Only when cacheDir is missing
        /// or empty and oldDir is ours and not empty. Takes both locks (cacheDir's only when this process does not hold
        /// it already). why says what went wrong when it Failed
        /// </summary>
        internal static Moved MoveFrom(string oldDir, string cacheDir, out string why)
        {
            why = null;
            IDisposable mine = null;
            try
            {
                if (string.IsNullOrEmpty(oldDir) || string.IsNullOrEmpty(cacheDir)) return Moved.Nothing;
                if (!Directory.Exists(oldDir) || IsEmpty(oldDir) || !IsOurs(oldDir)) return Moved.Nothing;
                if (SamePath(oldDir, cacheDir)) return Moved.Nothing;
                if (Directory.Exists(cacheDir) && !IsEmpty(cacheDir)) return Moved.Nothing;
                if (!HoldsLock(cacheDir))
                {
                    mine = TryLock(cacheDir);
                    if (mine == null)
                    {
                        why = "another copy of the game is writing " + cacheDir;
                        return Moved.Failed;
                    }
                }
                using (var theirs = TryLock(oldDir))
                {
                    if (theirs == null)
                    {
                        why = "another program is writing it";
                        return Moved.Failed;
                    }
                    CleanLeftovers(oldDir);
                    var parent = Path.GetDirectoryName(Full(cacheDir));
                    if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                    if (Directory.Exists(cacheDir)) Directory.Delete(cacheDir, false);
                    Directory.Move(Full(oldDir), Full(cacheDir));
                }
                foreach (var suffix in new[] { LogSuffix, ".extract_log.txt" })
                {
                    string log = Full(oldDir) + suffix, newLog = Full(cacheDir) + suffix;
                    try { if (File.Exists(log) && !File.Exists(newLog)) File.Move(log, newLog); } catch (Exception) { }
                }
                try { File.Delete(Full(oldDir) + LockSuffix); } catch (Exception) { }
                return Moved.Moved;
            }
            catch (Exception e)
            {
                why = e.Message;
                return Moved.Failed;
            }
            finally
            {
                mine?.Dispose();
            }
        }
    }
}
