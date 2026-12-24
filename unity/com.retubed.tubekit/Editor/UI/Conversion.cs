// A first-game mod's conversion as the TubeKit window shows it after an import: what each round, magazine, and gun
// became (python\tubekit_py\arms.py writes report.json, its "arms" object), the choices the converter keeps
// (choices.json, format tubekit.choices), and what a Convert Again needs to run the same import.
//
// - The choices file and the last report are kept with the import, in <asset folder>\Conversion, so a later import of
//   the same mod finds them. The converter keeps every entry of the choices file, edited or not.
// - The settings of the import (the mod's path among them) are the author's own: UserSettings\TubeKit\imports.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>What a Convert Again needs: the import as it was asked for.</summary>
    internal sealed class ConversionSettings
    {
        internal string Name = "", ModPath = "", AssetFolder = "", GrabCopyFrom = "", RailSoundsFrom = "";
        internal bool Mine;

        internal const string KeepName = "Conversion";

        /// <summary>The disk folder of the kept choices and report: &lt;asset folder&gt;\Conversion.</summary>
        internal string KeepFolder => Path.Combine(TubeKitSettings.ProjectFolder, (AssetFolder ?? "").Replace('/', Path.DirectorySeparatorChar), KeepName);

        internal string ReportFile => Path.Combine(KeepFolder, H3vrConvert.ReportFile);
        internal string ChoicesFile => Path.Combine(KeepFolder, H3vrConvert.ChoicesFile);
        internal string HandworkFile => Path.Combine(KeepFolder, H3vrConvert.HandworkFile);

        /// <summary>Where the settings of an import of this name are kept.</summary>
        internal static string FileOf(string name) =>
            Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit", "imports", Imports.SafeFolder(name) + ".json");

        internal void Save(string file)
        {
            var sb = new StringBuilder("{\n");
            sb.Append("  \"name\": ").Append(H3vrConvert.Str(Name ?? "")).Append(",\n");
            sb.Append("  \"mod\": ").Append(H3vrConvert.Str(ModPath ?? "")).Append(",\n");
            sb.Append("  \"assetFolder\": ").Append(H3vrConvert.Str(AssetFolder ?? "")).Append(",\n");
            sb.Append("  \"mine\": ").Append(Mine ? "true" : "false").Append(",\n");
            sb.Append("  \"grabCopyFrom\": ").Append(H3vrConvert.Str(GrabCopyFrom ?? "")).Append(",\n");
            sb.Append("  \"railSoundsFrom\": ").Append(H3vrConvert.Str(RailSoundsFrom ?? "")).Append("\n}\n");
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllText(file, sb.ToString(), new UTF8Encoding(false));
        }

        /// <summary>The settings in a file, or null when it is missing or does not read.</summary>
        internal static ConversionSettings Load(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var v = PackageJson.Parse(File.ReadAllText(file, Encoding.UTF8));
                if (v.Kind != JKind.Object) return null;
                string S(string k) { var x = v.Get(k); return x != null && x.Kind == JKind.String ? x.String : ""; }
                var mine = v.Get("mine");
                return new ConversionSettings
                {
                    Name = S("name"), ModPath = S("mod"), AssetFolder = S("assetFolder"),
                    GrabCopyFrom = S("grabCopyFrom"), RailSoundsFrom = S("railSoundsFrom"),
                    Mine = mine != null && mine.Kind == JKind.Bool && mine.Bool,
                };
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>One round, magazine, or gun the converter made.</summary>
    internal sealed class ConvertedItem
    {
        /// <summary>The converter's key, such as mod:MyPistol: the choices file names the item by it.</summary>
        internal string Key;
        /// <summary>The item's ID in the package.</summary>
        internal string Id;
        /// <summary>round, magazine, or firearm: the sheet's kind word.</summary>
        internal string Kind;
        internal string Template, Why, Placed;
        internal int PartsBound, PointsBound, NotBound;
        /// <summary>The report's lines about it: bound, not bound, dropped, and what to check in the game.</summary>
        internal readonly List<string> Lines = new List<string>();
    }

    internal sealed class ConversionReport
    {
        internal readonly List<ConvertedItem> Items = new List<ConvertedItem>();
        /// <summary>Items the converter did not convert: the recipe's label and the reason.</summary>
        internal readonly List<KeyValuePair<string, string>> NotConverted = new List<KeyValuePair<string, string>>();
        /// <summary>The templates whose sheets the converter would have used.</summary>
        internal readonly List<string> SheetsWanted = new List<string>();
        /// <summary>Why the report does not read, or null.</summary>
        internal string Error;

        static string Text(JValue v) => v != null && v.Kind == JKind.String ? v.String : null;

        static List<string> Texts(JValue v)
        {
            var list = new List<string>();
            if (v != null && v.Kind == JKind.Array)
                foreach (var x in v.Items) if (x.Kind == JKind.String) list.Add(x.String);
            return list;
        }

        /// <summary>A package item's ID from a converter key's item part, as the converter makes it.</summary>
        internal static string IdOfKey(string key)
        {
            string tail = key ?? "";
            int c = tail.IndexOf(':');
            if (c >= 0) tail = tail.Substring(c + 1);
            var sb = new StringBuilder();
            foreach (char ch in tail) sb.Append((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '_' ? ch : '_');
            string id = sb.ToString().Trim('_');
            return id.Length == 0 ? "Item" : id;
        }

        /// <summary>The report of a conversion: its rounds, magazines, and guns, what it did not convert, and the sheets it wanted.</summary>
        internal static ConversionReport Read(string file)
        {
            var r = new ConversionReport();
            JValue doc;
            try
            {
                if (!File.Exists(file)) { r.Error = "The conversion has no report."; return r; }
                doc = PackageJson.Parse(File.ReadAllText(file, Encoding.UTF8));
            }
            catch (Exception e)
            {
                r.Error = "The conversion's report does not read: " + e.Message.TrimEnd('.') + ".";
                return r;
            }
            if (doc.Kind != JKind.Object) { r.Error = "The conversion's report does not read."; return r; }

            var ids = new List<string>();
            var items = doc.Get("items");
            if (items != null && items.Kind == JKind.Array)
                foreach (var it in items.Items) { var id = Text(it.Get("id")); if (id != null) ids.Add(id); }
            var skipped = doc.Get("skipped");
            if (skipped != null && skipped.Kind == JKind.Object)
                foreach (var kv in skipped.Fields) r.NotConverted.Add(new KeyValuePair<string, string>(kv.Key, Text(kv.Value) ?? ""));

            var arms = doc.Get("arms");
            if (arms == null || arms.Kind != JKind.Object) return r;
            r.SheetsWanted.AddRange(Texts(arms.Get("sheetsWanted")));
            var made = arms.Get("items");
            if (made == null || made.Kind != JKind.Object) return r;
            var roles = new HashSet<string>(PackageReader.PartRoles);
            foreach (var kv in made.Fields)
            {
                var v = kv.Value;
                if (v.Kind != JKind.Object) continue;
                // the report names the package ID: an older report does not, and then it is made from the key as the converter makes it
                string id = Text(v.Get("id")) ?? IdOfKey(kv.Key);
                if (!ids.Contains(id)) continue;          // not converted: listed with its reason
                string kind = Text(v.Get("kind"));
                var it = new ConvertedItem
                {
                    Key = kv.Key,
                    Id = id,
                    Kind = kind == "gun" ? "firearm" : kind,
                    Template = Text(v.Get("template")) ?? "",
                    Why = Text(v.Get("why")) ?? "",
                    Placed = Text(v.Get("placed")),
                };
                foreach (var b in Texts(v.Get("bound")))
                {
                    int c = b.IndexOf(':');
                    if (c > 0 && roles.Contains(b.Substring(0, c))) it.PartsBound++;
                    else it.PointsBound++;
                    it.Lines.Add("bound " + b);
                }
                foreach (var b in Texts(v.Get("unbound"))) { it.NotBound++; it.Lines.Add("not bound: " + b); }
                foreach (var b in Texts(v.Get("dropped"))) it.Lines.Add("dropped: " + b);
                foreach (var b in Texts(v.Get("sounds"))) it.Lines.Add("sounds: " + b);
                foreach (var b in Texts(v.Get("check"))) it.Lines.Add("check in the game: " + b);
                r.Items.Add(it);
            }
            return r;
        }

        // ------------------------------------------------------------------------------------------------ the choices
        /// <summary>Every item's template in the choices file, by key. Empty when there is no file or it does not read.</summary>
        internal static Dictionary<string, string> Choices(string choicesFile)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            try
            {
                if (!File.Exists(choicesFile)) return map;
                var items = PackageJson.Parse(File.ReadAllText(choicesFile, Encoding.UTF8)).Get("items");
                if (items != null && items.Kind == JKind.Object)
                    foreach (var kv in items.Fields)
                    {
                        string t = kv.Value.Kind == JKind.Object ? Text(kv.Value.Get("template")) : null;
                        if (t != null) map[kv.Key] = t;
                    }
            }
            catch (Exception) { map.Clear(); }
            return map;
        }

        /// <summary>The template the choices file gives an item, or null.</summary>
        internal static string ChoiceOf(string choicesFile, string key)
        {
            try
            {
                if (!File.Exists(choicesFile)) return null;
                var doc = PackageJson.Parse(File.ReadAllText(choicesFile, Encoding.UTF8));
                var entry = doc.Get("items")?.Get(key);
                return entry != null ? Text(entry.Get("template")) : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// Sets an item's template in the choices file, every other entry kept. A new file when there is none. False
        /// with why when the file does not read or cannot be written.
        /// </summary>
        internal static bool SetTemplate(string choicesFile, string key, string template, out string why)
        {
            why = null;
            try
            {
                JValue doc;
                if (File.Exists(choicesFile)) doc = PackageJson.Parse(File.ReadAllText(choicesFile, Encoding.UTF8));
                else
                    doc = Obj(new KeyValuePair<string, JValue>("format", Str("tubekit.choices")), new KeyValuePair<string, JValue>("version", Num(1)));
                if (doc.Kind != JKind.Object) { why = "The choices file is not a JSON object."; return false; }
                var items = Field(doc, "items");
                var entry = Field(items, key);
                Put(entry, "template", Str((template ?? "").Trim()));
                if (!H3vrConvert.EnsureDiskFolder(Path.GetDirectoryName(choicesFile))) { why = "The folder of the choices file could not be made."; return false; }
                var sb = new StringBuilder();
                Write(doc, sb, 0);
                sb.Append('\n');
                File.WriteAllText(choicesFile, sb.ToString(), new UTF8Encoding(false));
                return true;
            }
            catch (Exception e)
            {
                why = "The choices file could not be changed: " + e.Message.TrimEnd('.') + ".";
                return false;
            }
        }

        static JValue Str(string s) => new JValue { Kind = JKind.String, String = s };
        static JValue Num(double d) => new JValue { Kind = JKind.Number, Number = d, IsInteger = Math.Floor(d) == d };

        static JValue Obj(params KeyValuePair<string, JValue>[] fields) =>
            new JValue { Kind = JKind.Object, Fields = new List<KeyValuePair<string, JValue>>(fields) };

        /// <summary>The object field of an object, made when it is missing or not an object.</summary>
        static JValue Field(JValue o, string key)
        {
            var v = o.Get(key);
            if (v != null && v.Kind == JKind.Object) return v;
            v = Obj();
            Put(o, key, v);
            return v;
        }

        static void Put(JValue o, string key, JValue v)
        {
            if (o.Fields == null) o.Fields = new List<KeyValuePair<string, JValue>>();
            for (int i = 0; i < o.Fields.Count; i++)
                if (o.Fields[i].Key == key) { o.Fields[i] = new KeyValuePair<string, JValue>(key, v); return; }
            o.Fields.Add(new KeyValuePair<string, JValue>(key, v));
        }

        /// <summary>JSON text, two spaces per level, as the converter writes the file.</summary>
        static void Write(JValue v, StringBuilder sb, int depth)
        {
            string pad = new string(' ', 2 * (depth + 1)), end = new string(' ', 2 * depth);
            switch (v.Kind)
            {
                case JKind.Null: sb.Append("null"); break;
                case JKind.Bool: sb.Append(v.Bool ? "true" : "false"); break;
                case JKind.Number:
                    sb.Append(v.IsInteger && Math.Abs(v.Number) < 1e15 ? ((long)v.Number).ToString(CultureInfo.InvariantCulture) : v.Number.ToString("R", CultureInfo.InvariantCulture));
                    break;
                case JKind.String: sb.Append(H3vrConvert.Str(v.String ?? "")); break;
                case JKind.Array:
                    if (v.Items == null || v.Items.Count == 0) { sb.Append("[]"); break; }
                    sb.Append("[\n");
                    for (int i = 0; i < v.Items.Count; i++)
                    {
                        sb.Append(pad);
                        Write(v.Items[i], sb, depth + 1);
                        sb.Append(i < v.Items.Count - 1 ? ",\n" : "\n");
                    }
                    sb.Append(end).Append(']');
                    break;
                default:
                    if (v.Fields == null || v.Fields.Count == 0) { sb.Append("{}"); break; }
                    sb.Append("{\n");
                    for (int i = 0; i < v.Fields.Count; i++)
                    {
                        sb.Append(pad).Append(H3vrConvert.Str(v.Fields[i].Key)).Append(": ");
                        Write(v.Fields[i].Value, sb, depth + 1);
                        sb.Append(i < v.Fields.Count - 1 ? ",\n" : "\n");
                    }
                    sb.Append(end).Append('}');
                    break;
            }
        }
    }
}
