// The content listing's file, content.json: the IDs a modder names (items, VendO folders, levels, mounts, surfaces,
// sound classes, attachment types, and the rest by type), each with its display name and where it comes from (the
// game, or an installed mod). Plain .NET: written whole to a .tmp file and moved over the old one, "complete": true
// last. tools\tubekit.py content writes a Markdown page per kind from it.
//
//   {"format": 1, "kind": "tubekit-content", "tubekit", "retubed", "game", "unity", "written", "prefabsRead"?, "prefabSeconds"?,
//    "kinds": {"items": [{"id", "name", "source", "parent"?, more fields?}], ...}, "types": [{"type", "count"}],
//    "problems": [text], "complete": true}
//
// The format number goes up only when an old reader would misread the file. New kinds, fields, and "problems" do not
// raise it: a reader skips what it does not know. ContentArms adds the calibers, magazine fits, and item fields.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed class ContentListFile
    {
        internal const int Format = 1;

        sealed class Entry
        {
            internal string Id, Name, Source, Parent;
            internal List<KeyValuePair<string, string>> Fields;     // name -> its JSON text, in the order set
        }

        readonly SortedDictionary<string, List<Entry>> kinds = new SortedDictionary<string, List<Entry>>(StringComparer.Ordinal);
        readonly SortedDictionary<string, int> types = new SortedDictionary<string, int>(StringComparer.Ordinal);
        readonly Dictionary<string, Entry> byId = new Dictionary<string, Entry>(StringComparer.Ordinal);
        readonly List<string> problems = new List<string>();
        readonly string tubekit, retubed, game, unity;

        internal ContentListFile(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        internal int Count
        {
            get
            {
                int n = 0;
                foreach (var k in kinds.Values) n += k.Count;
                return n;
            }
        }

        internal void Add(string kind, string id, string name, string source, string parent = null)
        {
            if (string.IsNullOrEmpty(kind) || string.IsNullOrEmpty(id)) return;
            if (!kinds.TryGetValue(kind, out var list)) kinds[kind] = list = new List<Entry>();
            var e = new Entry { Id = id, Name = name ?? "", Source = source ?? "game", Parent = parent };
            list.Add(e);
            string key = kind + "\n" + id;
            if (!byId.ContainsKey(key)) byId[key] = e;
        }

        /// <summary>a kind listed even when it holds no IDs</summary>
        internal void Kind(string kind)
        {
            if (!string.IsNullOrEmpty(kind) && !kinds.ContainsKey(kind)) kinds[kind] = new List<Entry>();
        }

        internal bool Has(string kind, string id) => kind != null && id != null && byId.ContainsKey(kind + "\n" + id);

        /// <summary>a text field on the first entry of the kind with the ID. False when there is no such entry</summary>
        internal bool Field(string kind, string id, string name, string value) => value != null && SetField(kind, id, name, Q(value));

        /// <summary>a number field. NaN and infinities are left out</summary>
        internal bool Field(string kind, string id, string name, double value) =>
            !double.IsNaN(value) && !double.IsInfinity(value) && SetField(kind, id, name, value.ToString("R", CultureInfo.InvariantCulture));

        /// <summary>a true or false field</summary>
        internal bool Field(string kind, string id, string name, bool value) => SetField(kind, id, name, value ? "true" : "false");

        /// <summary>a list of texts, in the order given (null entries left out)</summary>
        internal bool Field(string kind, string id, string name, IEnumerable<string> values)
        {
            if (values == null) return false;
            var sb = new StringBuilder("[");
            bool first = true;
            foreach (var v in values)
            {
                if (v == null) continue;
                if (!first) sb.Append(", ");
                sb.Append(Q(v));
                first = false;
            }
            return SetField(kind, id, name, sb.Append(']').ToString());
        }

        /// <summary>a list of numbers, in the order given. False, and nothing written, when one is NaN or infinite</summary>
        internal bool Field(string kind, string id, string name, IList<double> values)
        {
            if (values == null) return false;
            var parts = new string[values.Count];
            for (int i = 0; i < values.Count; i++)
            {
                if (double.IsNaN(values[i]) || double.IsInfinity(values[i])) return false;
                parts[i] = values[i].ToString("R", CultureInfo.InvariantCulture);
            }
            return SetField(kind, id, name, "[" + string.Join(", ", parts) + "]");
        }

        bool SetField(string kind, string id, string name, string json)
        {
            if (string.IsNullOrEmpty(name) || name == "id" || name == "name" || name == "source" || name == "parent") return false;
            if (kind == null || id == null || !byId.TryGetValue(kind + "\n" + id, out var e)) return false;
            if (e.Fields == null) e.Fields = new List<KeyValuePair<string, string>>();
            for (int i = 0; i < e.Fields.Count; i++)
                if (e.Fields[i].Key == name) { e.Fields[i] = new KeyValuePair<string, string>(name, json); return true; }
            e.Fields.Add(new KeyValuePair<string, string>(name, json));
            return true;
        }

        /// <summary>a note for the listing's reader: something the game names that could not be read or resolved</summary>
        internal void AddProblem(string text)
        {
            if (!string.IsNullOrEmpty(text)) problems.Add(text);
        }

        internal int ProblemCount => problems.Count;

        /// <summary>
        /// the prefab pass (ContentList): how many prefabs were read and in how many seconds, written as "prefabsRead" and
        /// "prefabSeconds". -1: the pass did not run, and neither field is written
        /// </summary>
        internal int PrefabsRead = -1;
        internal double PrefabSeconds;

        internal void AddType(string type, int count)
        {
            if (string.IsNullOrEmpty(type)) return;
            types.TryGetValue(type, out var n);
            types[type] = n + count;
        }

        /// <summary>writes the file whole, "complete": true last. Never throws: false on failure</summary>
        internal bool Write(string path)
        {
            try
            {
                var sb = new StringBuilder(1 << 16);
                sb.Append("{\n");
                Pair(sb, "format", Format.ToString(CultureInfo.InvariantCulture), false);
                Pair(sb, "kind", Q("tubekit-content"), true);
                Pair(sb, "tubekit", Q(tubekit), true);
                Pair(sb, "retubed", Q(retubed), true);
                Pair(sb, "game", Q(game), true);
                Pair(sb, "unity", Q(unity), true);
                Pair(sb, "written", Q(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)), true);
                if (PrefabsRead >= 0)
                {
                    Pair(sb, "prefabsRead", PrefabsRead.ToString(CultureInfo.InvariantCulture), true);
                    Pair(sb, "prefabSeconds", Math.Round(PrefabSeconds, 1).ToString("R", CultureInfo.InvariantCulture), true);
                }
                sb.Append(",\n  \"kinds\": {");
                bool firstKind = true;
                foreach (var kv in kinds)
                {
                    var list = kv.Value;
                    list.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
                    sb.Append(firstKind ? "\n" : ",\n").Append("    ").Append(Q(kv.Key)).Append(": [");
                    firstKind = false;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var e = list[i];
                        sb.Append(i == 0 ? "\n" : ",\n").Append("      {\"id\": ").Append(Q(e.Id)).Append(", \"name\": ").Append(Q(e.Name))
                          .Append(", \"source\": ").Append(Q(e.Source));
                        if (e.Parent != null) sb.Append(", \"parent\": ").Append(Q(e.Parent));
                        if (e.Fields != null)
                            foreach (var f in e.Fields) sb.Append(", ").Append(Q(f.Key)).Append(": ").Append(f.Value);
                        sb.Append('}');
                    }
                    sb.Append(list.Count > 0 ? "\n    ]" : "]");
                }
                sb.Append(kinds.Count > 0 ? "\n  }" : "}");
                sb.Append(",\n  \"types\": [");
                bool firstType = true;
                foreach (var kv in types)
                {
                    sb.Append(firstType ? "\n" : ",\n").Append("    {\"type\": ").Append(Q(kv.Key)).Append(", \"count\": ")
                      .Append(kv.Value.ToString(CultureInfo.InvariantCulture)).Append('}');
                    firstType = false;
                }
                sb.Append(types.Count > 0 ? "\n  ]" : "]");
                sb.Append(",\n  \"problems\": [");
                for (int i = 0; i < problems.Count; i++) sb.Append(i == 0 ? "\n    " : ",\n    ").Append(Q(problems[i]));
                sb.Append(problems.Count > 0 ? "\n  ]" : "]");
                sb.Append(",\n  \"complete\": true\n}\n");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, sb.ToString(), new UTF8Encoding(false));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>"game" for the game's own modules (footlong.*), else the TubeKit mod's name, else "mod: module"</summary>
        internal static string SourceOf(string contentId, IDictionary<string, string> modules)
        {
            string module = ModuleOf(contentId);
            if (module == null || module.StartsWith("footlong.", StringComparison.OrdinalIgnoreCase)) return "game";
            return modules != null && modules.TryGetValue(module, out var name) ? "mod: " + name : "mod: " + module;
        }

        internal static string ModuleOf(string contentId)
        {
            const string pre = "extref://";
            if (contentId == null || !contentId.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) return null;
            int end = contentId.IndexOf('/', pre.Length);
            return end > pre.Length ? contentId.Substring(pre.Length, end - pre.Length) : contentId.Substring(pre.Length);
        }

        static void Pair(StringBuilder sb, string key, string value, bool comma)
        {
            if (comma) sb.Append(",\n");
            sb.Append("  ").Append(Q(key)).Append(": ").Append(value);
        }

        static string Q(string s)
        {
            if (s == null) return "null";
            var sb = new StringBuilder(s.Length + 2);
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
            return sb.Append('"').ToString();
        }
    }
}
