// TubeKit's local board of mod courses: TubeKit\Saves\SaveData\Profile<N>\tubekit\Courses.json.gz in the game's data
// folder, beside the game's profile, as TubeKit's other records are. The game never reads it, and nothing in TubeKit
// sends it anywhere. The game's own save is never written for a mod course (CourseSystem.Game.cs skips the game's end).
//
// The file (gzip, UTF-8 JSON):
//   { "format": 1, "kind": "courses", "tubekit": "<version>",
//     "boards": { "<mod guid>/<course id>": { "name": "<the course's name when last run>",
//                 "layouts": { "<layout hash>": { "0": { "next": N, "runs": [ ... ] }, "1": { ... } } } } } }
// The modes are the picker's: "0" Open, "1" Predefined. A run: n (its number on this board, from 1), score (the hit
// factor times 1000, the game's score), hf, points, penalties, time (the last shot, seconds), a, c, d, misses (targets
// short of their hits), noShoot (hits on no-shoots), outside (shots from outside every area), shots, offTarget (shots
// that hit no target), steel (steel and props down), and date (UTC, ISO 8601). Kept: the best 50 and the last 20 of each
// layout and mode. A changed layout (CourseLayout) starts an empty board, and the old one stays in the file. A removed
// mod's boards stay too and come back with it.
//
// Every write goes to a temporary file that then replaces the file, and the file before it is kept as
// Courses.json.gz.bak. A file that is broken or empty is read from that copy, and when both are broken the broken file
// is kept aside as Courses.json.gz.broken and a new board starts. Every step is one log line, and the player's runs are
// never thrown away by TubeKit.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong;
using Footlong.PortCompat;
using Footlong.Save;
using Newtonsoft.Json;
using NJArray = Newtonsoft.Json.Linq.JArray;
using NJObject = Newtonsoft.Json.Linq.JObject;

namespace TubeKit.Backend
{
    internal static class CourseBoard
    {
        internal const string FileName = "Courses.json.gz", Kind = "courses";
        internal const int KeepBest = 50, KeepLast = 20;

        /// <summary>one run on the board</summary>
        internal sealed class Run
        {
            internal int Number, Score, Points, Penalties, A, C, D, Misses, NoShoot, Outside, Shots, OffTarget, Steel, Mode;
            internal float HitFactor, Time;
            internal string Date;

            /// <summary>what the score panel shows beside the score: the run's day and time, in the player's time zone</summary>
            internal string Label
            {
                get
                {
                    if (Date != null && DateTime.TryParse(Date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d))
                        return d.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                    return "Run " + Number.ToString(CultureInfo.InvariantCulture);
                }
            }

            internal NJObject Json() => new NJObject
            {
                ["n"] = Number, ["score"] = Score, ["hf"] = System.Math.Round(HitFactor, 4), ["points"] = Points, ["penalties"] = Penalties,
                ["time"] = System.Math.Round(Time, 3), ["a"] = A, ["c"] = C, ["d"] = D, ["misses"] = Misses, ["noShoot"] = NoShoot,
                ["outside"] = Outside, ["shots"] = Shots, ["offTarget"] = OffTarget, ["steel"] = Steel, ["date"] = Date,
            };

            internal static Run From(NJObject o) => new Run
            {
                Number = (int?)o["n"] ?? 0, Score = (int?)o["score"] ?? 0, HitFactor = (float?)o["hf"] ?? 0f, Points = (int?)o["points"] ?? 0,
                Penalties = (int?)o["penalties"] ?? 0, Time = (float?)o["time"] ?? 0f, A = (int?)o["a"] ?? 0, C = (int?)o["c"] ?? 0,
                D = (int?)o["d"] ?? 0, Misses = (int?)o["misses"] ?? 0, NoShoot = (int?)o["noShoot"] ?? 0, Outside = (int?)o["outside"] ?? 0,
                Shots = (int?)o["shots"] ?? 0, OffTarget = (int?)o["offTarget"] ?? 0, Steel = (int?)o["steel"] ?? 0, Date = (string)o["date"],
            };
        }

        static string cachedPath;
        static DateTime cachedTime;
        static NJObject cached;

        /// <summary>the board's file of the current profile, or null outside a profile</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string PathNow()
        {
            string game;
            try { game = SaveManager.CurrentProfile.GetFilePath("footlong.base", "Challenges") + ".json.gz"; }
            catch (Exception) { return null; }
            string profile = SaveBackups.ProfileFolder(game, out string rel);
            if (profile == null) return null;
            return Path.Combine(RecompPaths.PersistentDataPath, "TubeKit", "Saves", rel, "tubekit", FileName);
        }

        // ------------------------------------------------------------------------------------------------ reading

        static NJObject Fresh() => new NJObject { ["format"] = 1, ["kind"] = Kind, ["tubekit"] = TubeKitInfo.Version, ["boards"] = new NJObject() };

        static NJObject ReadFile(string path)
        {
            using (var fs = File.OpenRead(path))
            using (var gz = new GZipStream(fs, CompressionMode.Decompress))
            using (var sr = new StreamReader(gz, Encoding.UTF8))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
            {
                var doc = NJObject.Load(jr);
                if ((int?)doc["format"] != 1 || (string)doc["kind"] != Kind || !(doc["boards"] is NJObject))
                    throw new InvalidDataException("it is not TubeKit's board of courses");
                return doc;
            }
        }

        /// <summary>the board of the current profile: the file, else its copy, else a new one. Never throws</summary>
        internal static NJObject Load(string path)
        {
            if (path == null) return Fresh();
            DateTime time = DateTime.MinValue;
            try { if (File.Exists(path)) time = File.GetLastWriteTimeUtc(path); } catch (Exception) { }
            if (cached != null && cachedPath == path && cachedTime == time) return cached;
            NJObject doc = null;
            if (File.Exists(path))
            {
                try { doc = ReadFile(path); }
                catch (Exception e)
                {
                    string bak = path + ".bak";
                    try
                    {
                        doc = File.Exists(bak) ? ReadFile(bak) : null;
                        if (doc != null) KitLog.Warning($"TubeKit's board of courses ({path}) could not be read ({e.Message.TrimEnd('.')}), so its copy from before the last run is used.");
                    }
                    catch (Exception) { doc = null; }
                    if (doc == null)
                    {
                        string aside = path + ".broken";
                        try { File.Copy(path, aside, true); } catch (Exception) { aside = null; }
                        KitLog.Warning($"TubeKit's board of courses ({path}) could not be read ({e.Message.TrimEnd('.')}), and it has no good copy, so a new board starts{(aside != null ? ". The broken file is kept as " + aside : "")}.");
                    }
                }
            }
            doc = doc ?? Fresh();
            cached = doc;
            cachedPath = path;
            cachedTime = time;
            return doc;
        }

        static NJObject Slot(NJObject doc, string key, string layout, int mode, bool make, string name = null)
        {
            var boards = doc["boards"] as NJObject;
            if (boards == null) { if (!make) return null; doc["boards"] = boards = new NJObject(); }
            var b = boards[key] as NJObject;
            if (b == null) { if (!make) return null; boards[key] = b = new NJObject { ["name"] = name ?? key, ["layouts"] = new NJObject() }; }
            if (make && name != null) b["name"] = name;
            var layouts = b["layouts"] as NJObject;
            if (layouts == null) { if (!make) return null; b["layouts"] = layouts = new NJObject(); }
            var l = layouts[layout] as NJObject;
            if (l == null) { if (!make) return null; layouts[layout] = l = new NJObject(); }
            string m = mode.ToString(CultureInfo.InvariantCulture);
            var s = l[m] as NJObject;
            if (s == null) { if (!make) return null; l[m] = s = new NJObject { ["next"] = 1, ["runs"] = new NJArray() }; }
            return s;
        }

        static List<Run> Runs(NJObject slot)
        {
            var list = new List<Run>();
            if (slot != null && slot["runs"] is NJArray a)
                foreach (var t in a) if (t is NJObject o) list.Add(Run.From(o));
            return list;
        }

        static List<Run> RunsOf(string key, string layout, int mode) => Runs(Slot(Load(PathNow()), key, layout, mode, false));

        /// <summary>best first: the higher score, then the earlier run</summary>
        static int ByScore(Run x, Run y) => x.Score != y.Score ? y.Score.CompareTo(x.Score) : x.Number.CompareTo(y.Number);

        /// <summary>the best score of the layout and mode, 0 when there is none</summary>
        internal static int Best(string key, string layout, int mode)
        {
            int best = 0;
            foreach (var r in RunsOf(key, layout, mode)) if (r.Score > best) best = r.Score;
            return best;
        }

        /// <summary>the best runs of the layout and mode, at most n</summary>
        internal static List<Run> Best(string key, string layout, int mode, int n)
        {
            var l = RunsOf(key, layout, mode);
            l.Sort(ByScore);
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }

        /// <summary>the last runs of the layout and mode, the newest first, at most n</summary>
        internal static List<Run> Last(string key, string layout, int mode, int n)
        {
            var l = RunsOf(key, layout, mode);
            l.Sort((x, y) => y.Number.CompareTo(x.Number));
            if (l.Count > n) l.RemoveRange(n, l.Count - n);
            return l;
        }

        // ------------------------------------------------------------------------------------------------ writing

        /// <summary>keeps a run: numbered, dated, the board pruned to the best and the last, the file replaced. False with why</summary>
        internal static bool Add(string key, string name, string layout, int mode, Run r, out string why)
        {
            why = null;
            string path = PathNow();
            if (path == null) { why = "the game has no profile open"; return false; }
            try
            {
                var doc = (NJObject)Load(path).DeepClone();
                var slot = Slot(doc, key, layout, mode, true, name);
                int next = System.Math.Max(1, (int?)slot["next"] ?? 1);
                r.Number = next;
                r.Date = r.Date ?? DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                var runs = Runs(slot);
                runs.Add(r);
                slot["next"] = next + 1;
                var a = new NJArray();
                foreach (var k in Keep(runs)) a.Add(k.Json());
                slot["runs"] = a;
                doc["tubekit"] = TubeKitInfo.Version;
                Write(path, doc);
                cached = doc;
                cachedPath = path;
                try { cachedTime = File.GetLastWriteTimeUtc(path); } catch (Exception) { cachedTime = DateTime.MinValue; }
                return true;
            }
            catch (Exception e)
            {
                why = e.GetType().Name + ": " + e.Message;
                return false;
            }
        }

        /// <summary>the runs kept: the best KeepBest and the last KeepLast, in the order they were run</summary>
        internal static List<Run> Keep(List<Run> runs)
        {
            var best = new List<Run>(runs);
            best.Sort(ByScore);
            var last = new List<Run>(runs);
            last.Sort((x, y) => y.Number.CompareTo(x.Number));
            var keep = new HashSet<int>();
            for (int i = 0; i < best.Count && i < KeepBest; i++) keep.Add(best[i].Number);
            for (int i = 0; i < last.Count && i < KeepLast; i++) keep.Add(last[i].Number);
            var o = runs.FindAll(x => keep.Contains(x.Number));
            o.Sort((x, y) => x.Number.CompareTo(y.Number));
            return o;
        }

        /// <summary>the file replaced through a temporary file, the one before kept as .bak</summary>
        static void Write(string path, NJObject doc)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path + ".tmp";
            using (var fs = File.Create(tmp))
            using (var gz = new GZipStream(fs, CompressionMode.Compress))
            {
                var bytes = new UTF8Encoding(false).GetBytes(doc.ToString(Formatting.None));
                gz.Write(bytes, 0, bytes.Length);
            }
            // the new file must read back before it replaces the old one
            ReadFile(tmp);
            if (File.Exists(path))
            {
                bool good;
                try { ReadFile(path); good = true; } catch (Exception) { good = false; }
                // a broken file never replaces the good copy
                if (good) File.Copy(path, path + ".bak", true);
                File.Delete(path);
            }
            File.Move(tmp, path);
        }

        /// <summary>forgets what was read, so the next read goes to the file (the self-test changes the file under it)</summary>
        internal static void Forget()
        {
            cached = null;
            cachedPath = null;
        }
    }
}
