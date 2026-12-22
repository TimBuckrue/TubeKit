// One self-test run's record: its checks, stages, pictures, and how it ended, and the two results files the test runner
// reads, <GUID>.<suite>.selftest.json and .selftest.txt. Safe on any thread: the frame watchdog writes the results from
// its own thread, so nothing here calls Unity. The JSON file is written whole each time (to a .tmp file, then moved
// over the old one), so a reader never sees half a file. Its last member is "complete": true only when the run ended;
// a file without it is a run that was still going, or a game that was stopped from outside.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed class SelfTestCheck
    {
        internal int N;
        internal string Stage, What, Detail;
        internal bool Ok;
        internal double Seconds, At;
    }

    internal sealed class SelfTestPicture
    {
        internal string Name, File;
        internal double Brightness;
    }

    internal sealed class SelfTestSession
    {
        /// <summary>the results file's format number: the runner refuses a newer one</summary>
        internal const int Format = 1;

        internal const string EndRunning = "running", EndFinished = "finished", EndStageTimeout = "stage-timeout",
            EndFrozen = "frozen", EndNothingRan = "nothing-ran", EndQuit = "quit";

        readonly object gate = new object();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<SelfTestCheck> checks = new List<SelfTestCheck>();
        readonly List<SelfTestPicture> pictures = new List<SelfTestPicture>();
        readonly List<string> stages = new List<string>();
        readonly List<string> lines = new List<string>();
        readonly DateTime startedUtc = DateTime.UtcNow;
        double stageStart, lastCheckAt, suiteStart = -1;
        DateTime endedUtc;
        bool textBroken;

        internal readonly string Guid, Suite, OutFolder, JsonPath, TextPath;
        internal readonly string TubeKitVersion, RetubedVersion, GameBuild, UnityVersion;
        internal string ModName, ModVersion;
        internal string[] KnownSuites = new string[0];
        internal string[] Plugins = new string[0];
        internal int Passed, Failed, FocusUnpauses;
        internal string Stage = "starting";
        internal double StageLimit = double.MaxValue;
        internal double SuiteLimit = double.MaxValue;
        internal int Exit = -1;
        internal string End = EndRunning;
        internal string Reason = "";
        internal volatile bool Finished;

        internal SelfTestSession(string guid, string suite, string outFolder, string tubekit, string retubed, string game, string unity)
        {
            Guid = guid;
            Suite = suite;
            OutFolder = outFolder;
            string stem = FileStem(guid) + "." + FileStem(suite) + ".selftest";
            JsonPath = Path.Combine(outFolder, stem + ".json");
            TextPath = Path.Combine(outFolder, stem + ".txt");
            TubeKitVersion = tubekit;
            RetubedVersion = retubed;
            GameBuild = game;
            UnityVersion = unity;
        }

        /// <summary>a name safe in a file name: characters Windows refuses become underscores</summary>
        internal static string FileStem(string s)
        {
            if (string.IsNullOrEmpty(s)) return "_";
            var bad = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(s.Length);
            foreach (char c in s) sb.Append(Array.IndexOf(bad, c) >= 0 || c == ':' ? '_' : c);
            return sb.ToString();
        }

        /// <summary>seconds since the session began (real time, any thread)</summary>
        internal double Now => clock.Elapsed.TotalSeconds;

        internal double StageElapsed => Now - stageStart;

        internal double SuiteElapsed => suiteStart < 0 ? 0 : Now - suiteStart;

        internal bool SuiteStarted => suiteStart >= 0;

        internal int CheckCount { get { lock (gate) return checks.Count; } }

        /// <summary>removes the results of an earlier run of the same suite, so a reader never takes them for this one</summary>
        internal void Prepare()
        {
            Directory.CreateDirectory(OutFolder);
            foreach (var p in new[] { JsonPath, TextPath, JsonPath + ".tmp" })
            {
                try { if (File.Exists(p)) File.Delete(p); } catch (Exception) { }
            }
        }

        internal void MarkSuiteStart(double limit)
        {
            lock (gate)
            {
                suiteStart = Now;
                SuiteLimit = limit > 0 ? limit : double.MaxValue;
                lastCheckAt = suiteStart;
            }
        }

        internal void SetStage(string name, double limit)
        {
            lock (gate)
            {
                Stage = string.IsNullOrEmpty(name) ? "unnamed stage" : name;
                StageLimit = limit > 0 ? limit : double.MaxValue;
                stageStart = Now;
                lastCheckAt = Math.Max(lastCheckAt, stageStart);
                stages.Add(Stage);
            }
        }

        /// <summary>records one check and returns its line, or null when the run already ended</summary>
        internal string AddCheck(string what, bool ok, string detail)
        {
            lock (gate)
            {
                if (Finished) return null;
                double now = Now;
                var c = new SelfTestCheck
                {
                    N = checks.Count + 1, Stage = Stage, What = string.IsNullOrEmpty(what) ? "a check" : what,
                    Detail = detail ?? "", Ok = ok, At = now, Seconds = Math.Max(0, now - lastCheckAt),
                };
                lastCheckAt = now;
                checks.Add(c);
                if (ok) Passed++; else Failed++;
                return $"check {c.N:00} {(ok ? "PASS" : "FAIL")} {c.What}: {c.Detail}";
            }
        }

        internal void AddPicture(string name, string file, double brightness)
        {
            lock (gate) pictures.Add(new SelfTestPicture { Name = name, File = file, Brightness = brightness });
        }

        /// <summary>one line of the results text (the file grows as the run goes, so a stopped game leaves what it had)</summary>
        internal void Line(string text)
        {
            lock (gate)
            {
                lines.Add(text);
                if (textBroken) return;
                try { File.AppendAllText(TextPath, text + Environment.NewLine, new UTF8Encoding(false)); }
                catch (Exception) { textBroken = true; }
            }
        }

        /// <summary>sets how the run ended. Returns false when it had ended already</summary>
        internal bool MarkEnd(int exit, string end, string reason)
        {
            lock (gate)
            {
                if (Finished) return false;
                Exit = exit;
                End = end;
                Reason = reason ?? "";
                endedUtc = DateTime.UtcNow;
                Finished = true;
                return true;
            }
        }

        /// <summary>writes the JSON results (to a .tmp file, then over the old one). Never throws</summary>
        internal bool Write()
        {
            string json;
            lock (gate) json = ToJson();
            try
            {
                Directory.CreateDirectory(OutFolder);
                string tmp = JsonPath + ".tmp";
                File.WriteAllText(tmp, json, new UTF8Encoding(false));
                if (File.Exists(JsonPath))
                {
                    try { File.Replace(tmp, JsonPath, null); }
                    catch (Exception)
                    {
                        File.Delete(JsonPath);
                        File.Move(tmp, JsonPath);
                    }
                }
                else File.Move(tmp, JsonPath);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        string ToJson()
        {
            var j = new Json();
            j.Open();
            j.Num("format", Format);
            j.Str("kind", "tubekit-selftest");
            j.Str("request", Guid + ":" + Suite);
            j.Key("mod");
            j.Open();
            j.Str("guid", Guid);
            j.Str("name", ModName);
            j.Str("version", ModVersion);
            j.StrArray("suites", KnownSuites);
            j.Close();
            j.Str("suite", Suite);
            j.Str("tubekit", TubeKitVersion);
            j.Str("retubed", RetubedVersion);
            j.Str("game", GameBuild);
            j.Str("unity", UnityVersion);
            j.Str("started", startedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            j.Str("ended", Finished ? endedUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture) : null);
            j.Real("seconds", Now);
            j.Real("suite_seconds", SuiteElapsed);
            j.Num("passed", Passed);
            j.Num("failed", Failed);
            j.Num("exit", Exit);
            j.Str("end", End);
            j.Str("reason", Reason);
            j.Str("stage", Stage);
            j.Num("focus_unpauses", FocusUnpauses);
            j.StrArray("stages", stages);
            j.StrArray("plugins", Plugins);
            j.Key("checks");
            j.OpenArray();
            foreach (var c in checks)
            {
                j.Open();
                j.Num("n", c.N);
                j.Str("stage", c.Stage);
                j.Str("what", c.What);
                j.Bool("ok", c.Ok);
                j.Str("detail", c.Detail);
                j.Real("seconds", c.Seconds);
                j.Real("at", c.At);
                j.Close();
            }
            j.CloseArray();
            j.Key("pictures");
            j.OpenArray();
            foreach (var p in pictures)
            {
                j.Open();
                j.Str("name", p.Name);
                j.Str("file", p.File);
                j.Real("brightness", p.Brightness);
                j.Close();
            }
            j.CloseArray();
            j.Bool("complete", Finished);
            j.Close();
            return j.ToString();
        }

        /// <summary>a small JSON writer: no library, so the watchdog thread can use it</summary>
        sealed class Json
        {
            readonly StringBuilder sb = new StringBuilder(4096);
            readonly Stack<bool> first = new Stack<bool>();
            int depth;

            void Comma()
            {
                if (first.Count == 0) return;
                if (!first.Peek()) sb.Append(',');
                first.Pop();
                first.Push(false);
                sb.Append('\n').Append(' ', depth * 2);
            }

            internal void Open() { if (pendingKey) pendingKey = false; else Comma(); sb.Append('{'); first.Push(true); depth++; }
            internal void Close() { depth--; first.Pop(); sb.Append('\n').Append(' ', depth * 2).Append('}'); }
            internal void OpenArray() { if (pendingKey) pendingKey = false; else Comma(); sb.Append('['); first.Push(true); depth++; }
            internal void CloseArray() { depth--; first.Pop(); sb.Append(']'); }

            bool pendingKey;

            internal void Key(string k)
            {
                Comma();
                Quote(k);
                sb.Append(": ");
                pendingKey = true;
            }

            internal void Str(string k, string v)
            {
                Key(k);
                pendingKey = false;
                if (v == null) sb.Append("null"); else Quote(v);
            }

            internal void Num(string k, int v) { Key(k); pendingKey = false; sb.Append(v.ToString(CultureInfo.InvariantCulture)); }

            internal void Real(string k, double v)
            {
                Key(k);
                pendingKey = false;
                sb.Append(double.IsNaN(v) || double.IsInfinity(v) ? "null" : Math.Round(v, 3).ToString("0.###", CultureInfo.InvariantCulture));
            }

            internal void Bool(string k, bool v) { Key(k); pendingKey = false; sb.Append(v ? "true" : "false"); }

            internal void StrArray(string k, IEnumerable<string> items)
            {
                Key(k);
                pendingKey = false;
                sb.Append('[');
                bool f = true;
                foreach (var s in items ?? new string[0])
                {
                    if (!f) sb.Append(", ");
                    f = false;
                    if (s == null) sb.Append("null"); else Quote(s);
                }
                sb.Append(']');
            }

            void Quote(string s)
            {
                sb.Append('"');
                foreach (char c in s)
                {
                    switch (c)
                    {
                        case '"': sb.Append("\\\""); break;
                        case '\\': sb.Append("\\\\"); break;
                        case '\n': sb.Append("\\n"); break;
                        case '\r': sb.Append("\\r"); break;
                        case '\t': sb.Append("\\t"); break;
                        default:
                            if (c < 0x20 || c == (char)0x2028 || c == (char)0x2029) sb.Append("\\u").Append(((int)c).ToString("x4"));
                            else sb.Append(c);
                            break;
                    }
                }
                sb.Append('"');
            }

            public override string ToString() => sb.Append('\n').ToString();
        }
    }
}
