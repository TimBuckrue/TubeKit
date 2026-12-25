// The Settings module's rules that need neither Unity, BepInEx, nor the game: page keys, the order of tabs, the steps of
// a slider, the look of a choice row, and the config file's text. tests\settings\ compiles this file on plain .NET and
// runs it, so keep it free of every other reference (System only, C# 9).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    /// <summary>the widget a row is built from</summary>
    internal enum RowLook
    {
        /// <summary>the game's toggle row (VendOSToggle): index 0 off, 1 on</summary>
        Toggle,
        /// <summary>the game's few-option slider (FixedVendOSSlider): one label per index</summary>
        Labels,
        /// <summary>the game's free slider (FreeVendOSSlider) in whole steps 0..Count, its read-out written by TubeKit</summary>
        Steps,
        /// <summary>the game's setting button</summary>
        Button,
        /// <summary>the setting button with every reaction off</summary>
        Label,
    }

    internal static class SettingsRules
    {
        /// <summary>RETUBED's own tabs start with this (RecompPage.Key and the keys after it)</summary>
        internal const string ReservedPrefix = "recomp";

        /// <summary>RETUBED's look for a row that does not apply</summary>
        internal const float DimmedAlpha = 0.35f;

        /// <summary>how often the tab order is checked (RETUBED adds its PSVR2 tab later)</summary>
        internal const float PlaceEverySeconds = 0.5f;

        /// <summary>how long after the last change of a drag the config file is saved</summary>
        internal const float DragSaveSeconds = 0.5f;

        /// <summary>more options than this show as steps under ChoiceStyle.Auto</summary>
        internal const int MaxLabels = 4;

        /// <summary>the most steps a slider gets, whatever its range and step</summary>
        internal const int MaxSteps = 100000;

        internal static bool IsReserved(string key) =>
            key != null && key.StartsWith(ReservedPrefix, StringComparison.OrdinalIgnoreCase);

        /// <summary>letters, digits, and underscores only; null for an empty key</summary>
        internal static string Clean(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            var sb = new StringBuilder(key.Length);
            foreach (char c in key)
                sb.Append((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' ? c : '_');
            return sb.ToString();
        }

        /// <summary>the default key: mod_&lt;guid&gt;_&lt;title&gt;, lower case, other characters as underscores</summary>
        internal static string MakeKey(string guid, string title)
        {
            var sb = new StringBuilder("mod_");
            foreach (char c in ((guid ?? "") + "_" + (title ?? "")).ToLowerInvariant())
                sb.Append((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') ? c : '_');
            return sb.ToString();
        }

        /// <summary>the key itself when free, else key_2, key_3, and so on</summary>
        internal static string Unique(string key, Func<string, bool> taken)
        {
            if (!taken(key)) return key;
            for (int i = 2; ; i++)
            {
                string k = key + "_" + i.ToString(CultureInfo.InvariantCulture);
                if (!taken(k)) return k;
            }
        }

        /// <summary>pages sort by Order, then by the order they were added across every mod</summary>
        internal static int ComparePages(int orderA, long seqA, int orderB, long seqB)
        {
            int c = orderA.CompareTo(orderB);
            return c != 0 ? c : seqA.CompareTo(seqB);
        }

        /// <summary>
        /// a page is in ConfiguR when it asks to be (SettingsPageOptions.OnConfiguR), and also when the wrist cannot show it:
        /// it opted out of the wrist, or the wrist menu feature is unavailable. So no page is ever shown nowhere
        /// </summary>
        internal static bool InConfiguR(bool onConfiguR, bool onWristMenu, bool wristAvailable) => onConfiguR || !onWristMenu || !wristAvailable;

        /// <summary>the look of a choice row. style is the public ChoiceStyle as a number: 0 Auto, 1 Labels, 2 Steps, 3 Toggle</summary>
        internal static RowLook ChoiceLook(int style, int count)
        {
            if (style == 3 && count == 2) return RowLook.Toggle;
            if (style == 1) return RowLook.Labels;
            if (style == 2) return RowLook.Steps;
            return count <= MaxLabels ? RowLook.Labels : RowLook.Steps;
        }

        /// <summary>an enum value's name as a person reads it</summary>
        internal static string EnumLabel(string name) => (name ?? "").Replace('_', ' ');

        /// <summary>the index shown for a value: its place in the list, else the first option</summary>
        internal static int IndexOrFirst(int index, int count) => index >= 0 && index < count ? index : 0;
    }

    /// <summary>
    /// A slider's whole steps: index i stands for Min + i * Step, from 0 to Steps. The game's slider runs on the index, so
    /// the value a row writes is always a whole number of steps above Min.
    /// </summary>
    internal sealed class SliderScale
    {
        internal double Min { get; private set; }
        internal double Max { get; private set; }
        internal double Step { get; private set; }
        internal int Steps { get; private set; }
        internal bool IsInt { get; private set; }
        internal int Decimals { get; private set; }

        /// <param name="min">the row's own minimum, or null</param>
        /// <param name="max">the row's own maximum, or null</param>
        /// <param name="step">the row's own step, or 0</param>
        /// <param name="rangeMin">the entry's AcceptableValueRange minimum, or null</param>
        /// <param name="rangeMax">the entry's AcceptableValueRange maximum, or null</param>
        /// <param name="isInt">an int entry</param>
        internal static SliderScale For(double? min, double? max, double step, double? rangeMin, double? rangeMax, bool isInt)
        {
            double lo = Finite(min) ?? Finite(rangeMin) ?? 0d;
            double hi = Finite(max) ?? Finite(rangeMax) ?? (isInt ? 100d : 1d);
            if (hi < lo) { double t = lo; lo = hi; hi = t; }
            if (isInt) { lo = Math.Ceiling(lo - 1e-9); hi = Math.Floor(hi + 1e-9); if (hi < lo) hi = lo; }
            double range = hi - lo;
            double s = double.IsNaN(step) || double.IsInfinity(step) || step <= 0 ? (isInt ? 1d : range / 100d) : step;
            if (isInt) s = Math.Max(1d, Math.Round(s));
            if (s <= 0) s = 1d;
            double n = Math.Floor(range / s + 1e-6);
            if (n > SettingsRules.MaxSteps) { n = SettingsRules.MaxSteps; s = range / n; }
            int dec = isInt ? 0 : Math.Max(DecimalsOf(s), DecimalsOf(lo));
            return new SliderScale { Min = lo, Max = hi, Step = s, Steps = (int)Math.Max(0, n), IsInt = isInt, Decimals = dec };
        }

        static double? Finite(double? v) => v.HasValue && !double.IsNaN(v.Value) && !double.IsInfinity(v.Value) ? v : null;

        /// <summary>the decimals a number needs, up to 6</summary>
        internal static int DecimalsOf(double v)
        {
            v = Math.Abs(v);
            if (v == 0 || double.IsNaN(v) || double.IsInfinity(v)) return 0;
            for (int d = 0; d < 6; d++)
            {
                double scaled = v * Math.Pow(10, d);
                double whole = Math.Round(scaled);
                if (whole >= 1 && Math.Abs(scaled - whole) < 1e-6 * scaled) return d;
            }
            return 6;
        }

        /// <summary>the index nearest to the value, within 0..Steps (0 for a value that is not a number)</summary>
        internal int IndexOf(double value)
        {
            if (double.IsNaN(value) || Steps == 0) return 0;
            double i = Math.Round((value - Min) / Step);
            if (i < 0) return 0;
            if (i > Steps) return Steps;
            return (int)i;
        }

        /// <summary>the value of an index, rounded to the decimals the step needs</summary>
        internal double ValueAt(int index)
        {
            if (index < 0) index = 0;
            if (index > Steps) index = Steps;
            double v = Min + index * Step;
            v = IsInt ? Math.Round(v) : Math.Round(v, Math.Min(15, Decimals + 2));
            return v > Max ? Max : v;
        }

        /// <summary>true when the two values are the same step</summary>
        internal bool Same(double a, double b) => Math.Abs(a - b) < Step * 1e-3 + 1e-9;

        /// <summary>the number with the decimals the step needs, as the game writes numbers (invariant culture)</summary>
        internal string Text(double value) =>
            value.ToString("F" + Decimals.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }

    /// <summary>where each child of ConfiguR's tab list goes: mod tabs right after the last RETUBED tab, sorted</summary>
    internal static class TabPlan
    {
        internal struct Child
        {
            /// <summary>the tab's key, or null for a child that is not a tab</summary>
            internal string Key;
            /// <summary>a TubeKit page's tab</summary>
            internal bool IsMod;
            internal int Order;
            internal long Seq;
        }

        /// <summary>the children's indexes in their new order, or null when the order is already right</summary>
        internal static int[] Plan(IList<Child> children)
        {
            var rest = new List<int>();
            var mods = new List<int>();
            for (int i = 0; i < children.Count; i++)
                (children[i].IsMod ? mods : rest).Add(i);
            mods.Sort((a, b) =>
            {
                int c = SettingsRules.ComparePages(children[a].Order, children[a].Seq, children[b].Order, children[b].Seq);
                return c != 0 ? c : a.CompareTo(b);
            });
            int lastRecomp = -1;
            for (int i = 0; i < rest.Count; i++)
                if (SettingsRules.IsReserved(children[rest[i]].Key)) lastRecomp = i;
            int at = lastRecomp >= 0 ? lastRecomp + 1 : rest.Count;
            var order = new List<int>(children.Count);
            for (int i = 0; i < at; i++) order.Add(rest[i]);
            order.AddRange(mods);
            for (int i = at; i < rest.Count; i++) order.Add(rest[i]);
            for (int i = 0; i < order.Count; i++)
                if (order[i] != i) return order.ToArray();
            return null;
        }
    }

    /// <summary>the config file's text and the file itself, as the original mod learned to handle them</summary>
    internal static class ConfigUpkeep
    {
        /// <summary>a key's value as written in the file, trimmed; null when the section or key is not there</summary>
        internal static string RawValue(IEnumerable<string> lines, string section, string key)
        {
            if (lines == null || section == null || key == null) return null;
            string sec = null;
            foreach (var raw in lines)
            {
                var line = (raw ?? "").Trim();
                if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal)) continue;
                if (line.StartsWith("[", StringComparison.Ordinal) && line.EndsWith("]", StringComparison.Ordinal))
                {
                    sec = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }
                if (sec != section) continue;
                int eq = line.IndexOf('=');
                if (eq < 0) continue;
                if (line.Substring(0, eq).Trim() == key) return line.Substring(eq + 1).Trim();
            }
            return null;
        }

        /// <summary>the file's lines, or null when it is not there or cannot be read</summary>
        internal static string[] ReadLines(string path)
        {
            try { return !string.IsNullOrEmpty(path) && File.Exists(path) ? File.ReadAllLines(path) : null; }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// The old file becomes the new one when the new one is not there: a move, else a copy (the old file then stays).
        /// True when it was taken over. Throws when neither worked.
        /// </summary>
        internal static bool Adopt(string newPath, string oldPath)
        {
            if (string.IsNullOrEmpty(newPath) || string.IsNullOrEmpty(oldPath)) return false;
            if (File.Exists(newPath) || !File.Exists(oldPath)) return false;
            if (string.Equals(Path.GetFullPath(oldPath), Path.GetFullPath(newPath), StringComparison.OrdinalIgnoreCase)) return false;
            try { File.Move(oldPath, newPath); }
            catch (Exception)
            {
                if (File.Exists(newPath)) throw;
                File.Copy(oldPath, newPath, false);
            }
            return true;
        }

        /// <summary>the old file of a GUID next to the mod's file, or null when the GUID cannot be a file name</summary>
        internal static string OldPath(string newPath, string oldGuid)
        {
            if (string.IsNullOrEmpty(newPath) || string.IsNullOrEmpty(oldGuid)) return null;
            if (oldGuid.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || oldGuid.Contains("..")) return null;
            return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(newPath)) ?? ".", oldGuid + ".cfg");
        }

        /// <summary>
        /// Moves the unbound values of one section to another (BepInEx's orphaned entries, read from the file and not yet
        /// bound). A value the new section already has, bound or not, wins. Returns "key = value" for each value moved.
        /// </summary>
        internal static List<string> MoveSection<TDef>(IDictionary<TDef, string> orphans, string from, string to,
            Func<TDef, string> sectionOf, Func<TDef, string> keyOf, Func<string, string, TDef> make, Func<TDef, bool> bound)
        {
            var moved = new List<string>();
            if (orphans == null || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to) || from == to) return moved;
            var old = new List<KeyValuePair<TDef, string>>();
            foreach (var kv in orphans)
                if (sectionOf(kv.Key) == from) old.Add(kv);
            foreach (var kv in old)
            {
                orphans.Remove(kv.Key);
                var def = make(to, keyOf(kv.Key));
                if (orphans.ContainsKey(def) || bound(def)) continue;
                orphans[def] = kv.Value;
                moved.Add(keyOf(kv.Key) + " = " + kv.Value);
            }
            return moved;
        }

        /// <summary>"N settings" with the right plural</summary>
        internal static string Count(int n, string one, string many) =>
            n.ToString(CultureInfo.InvariantCulture) + " " + (n == 1 ? one : many);
    }
}
