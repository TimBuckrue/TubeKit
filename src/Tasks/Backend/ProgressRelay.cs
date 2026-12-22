// Turns a task's progress into a few readable log lines, with no Unity or BepInEx type (tested in tests\tasks\).
// Generalized from the original mod's ProgressRelay. A Python script writes lines that start with the tag ("@@TK " by default):
//   <tag>say <text>                          a step worth showing
//   <tag>warn <text>                         a warning worth showing
//   <tag>stage <from> <to> <seconds> <name>  a stage begins: percent at its start and end, its usual length
//   <tag>fail <text>                         why it stopped, in one sentence
//   <tag>done <seconds>                      finished
// A C# task calls Stage, Say, and Warn directly. Every other line is detail for the task's log file. The last 15 are kept
// for a failure report. Any thread may call every method: one lock guards the state.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace TubeKit.Backend
{
    internal sealed class ProgressRelay
    {
        internal enum Level { Info, Warning }

        internal struct Out
        {
            public Level Level;
            public string Text;
            public override string ToString() => Level + ": " + Text;
        }

        internal const string DefaultTag = "@@TK ";
        internal const int TailLines = 15;
        internal const double MaxGap = 10;

        readonly object gate = new object();
        readonly string name, tag;
        readonly double gap;
        double begun = double.NaN, stageAt, from, to, expect, lastAt = double.NegativeInfinity;
        string stage;
        int lastPct = -1;
        bool stageShown = true;
        string failure;
        double? doneSeconds;
        readonly List<string> tail = new List<string>();

        /// <param name="taskName">the task's name, the start of each progress line</param>
        /// <param name="tag">the protocol prefix, "@@TK " by default</param>
        /// <param name="secondsBetweenLines">the least time between two progress lines (at most 10)</param>
        internal ProgressRelay(string taskName, string tag = DefaultTag, double secondsBetweenLines = 2.0)
        {
            name = string.IsNullOrEmpty(taskName) ? "Working" : taskName;
            this.tag = string.IsNullOrEmpty(tag) ? DefaultTag : tag;
            gap = double.IsNaN(secondsBetweenLines) || secondsBetweenLines < 0 ? 2.0 : Math.Min(secondsBetweenLines, MaxGap);
        }

        internal string Failure { get { lock (gate) return failure; } }
        internal double? DoneSeconds { get { lock (gate) return doneSeconds; } }
        internal string StageName { get { lock (gate) return stage; } }
        internal int LastPercent { get { lock (gate) return Math.Max(0, lastPct); } }

        internal List<string> Tail { get { lock (gate) return new List<string>(tail); } }

        /// <summary>"42 s" or "1 min 05 s"</summary>
        internal static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)Math.Round(seconds));
            return s < 60 ? s + " s" : (s / 60) + " min " + (s % 60).ToString("00") + " s";
        }

        /// <summary>the clock starts (the first call of Line or Stage starts it too)</summary>
        internal void Begin(double now)
        {
            lock (gate) if (double.IsNaN(begun)) begun = now;
        }

        internal double Elapsed(double now)
        {
            lock (gate) return double.IsNaN(begun) ? 0 : now - begun;
        }

        int PercentLocked(double now)
        {
            if (stage == null) return 0;
            double f = expect > 0 ? Math.Min(0.95, Math.Max(0, (now - stageAt) / expect)) : 0;
            double a = Math.Max(0, Math.Min(100, from)), b = Math.Max(a, Math.Min(100, to));
            return (int)Math.Floor(a + (b - a) * f);
        }

        internal int Percent(double now)
        {
            lock (gate) return PercentLocked(now);
        }

        /// <summary>a detail line: kept in the tail</summary>
        internal void Keep(string line)
        {
            if (line == null || line.Trim().Length == 0) return;
            lock (gate)
            {
                tail.Add(line.TrimEnd());
                if (tail.Count > TailLines) tail.RemoveAt(0);
            }
        }

        /// <summary>true when the line is a protocol line (it then goes to the log file only through its outputs)</summary>
        internal bool IsProtocol(string line) => line != null && line.StartsWith(tag, StringComparison.Ordinal);

        /// <summary>one line of a script's output, read at time now (seconds, any clock)</summary>
        internal List<Out> Line(string line, double now)
        {
            var outs = new List<Out>();
            Begin(now);
            if (line == null) return outs;
            if (!IsProtocol(line))
            {
                Keep(line);
                return outs;
            }
            string rest = line.Substring(tag.Length).Trim();
            int sp = rest.IndexOf(' ');
            string verb = sp < 0 ? rest : rest.Substring(0, sp), arg = sp < 0 ? "" : rest.Substring(sp + 1).Trim();
            switch (verb)
            {
                case "say":
                    if (arg.Length > 0) outs.Add(new Out { Level = Level.Info, Text = arg });
                    break;
                case "warn":
                    if (arg.Length > 0) outs.Add(new Out { Level = Level.Warning, Text = arg });
                    break;
                case "fail":
                    lock (gate) failure = arg.Length > 0 ? arg : "the script gave no reason";
                    break;
                case "done":
                    lock (gate) doneSeconds = double.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : now - begun;
                    break;
                case "stage":
                    var p = arg.Split(new[] { ' ' }, 4, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 4 &&
                        double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var a) &&
                        double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var b) &&
                        double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var e))
                        outs.AddRange(Stage(p[3], a, b, e, now));
                    break;
            }
            return outs;
        }

        /// <summary>a stage begins (a C# task's TaskProgress.Stage, or a script's stage line)</summary>
        internal List<Out> Stage(string stageName, double fromPercent, double toPercent, double usualSeconds, double now)
        {
            Begin(now);
            lock (gate)
            {
                stage = string.IsNullOrEmpty(stageName) ? "working" : stageName.Trim();
                from = double.IsNaN(fromPercent) ? 0 : fromPercent;
                to = double.IsNaN(toPercent) ? from : toPercent;
                expect = double.IsNaN(usualSeconds) ? 0 : usualSeconds;
                stageAt = now;
                stageShown = false;
            }
            return Tick(now);
        }

        /// <summary>called often (a few times a second): a progress line when one is due</summary>
        internal List<Out> Tick(double now)
        {
            var outs = new List<Out>();
            lock (gate)
            {
                if (stage == null || doneSeconds != null || failure != null) return outs;
                int pct = PercentLocked(now);
                // a line when the percent moved or a stage began (no more often than the gap), and at least every 10 s
                bool due = now - lastAt >= gap && (pct != lastPct || !stageShown || now - lastAt >= MaxGap);
                if (!due) return outs;
                lastAt = now;
                lastPct = pct;
                stageShown = true;
                outs.Add(new Out { Level = Level.Info, Text = $"{name}: {stage}, {pct}%, {Clock(now - begun)}" });
            }
            return outs;
        }
    }
}
