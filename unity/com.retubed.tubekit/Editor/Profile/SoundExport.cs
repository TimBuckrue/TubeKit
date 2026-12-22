// A profile's sound replacements (TubeKitModProfile.soundReplacements): the rows of their search lists, the checks the
// profile shows, and the export into the build folder's items\sounds.json and items\sounds\, read back with TubeKit's own
// reader (Shared\SoundFile.cs, the copy of src\Sounds\Backend\SoundFile.cs) before the build goes on. In the game TubeKit
// reads items\sounds.json by itself, so the generated plugin needs no line for it, and an Own Source plugin neither.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class SoundExport
    {
        /// <summary>The oldest TubeKit that reads sounds.json.</summary>
        internal const string SoundsVersion = "1.0.0";
        internal const string Field = "soundReplacements";
        internal const string Folder = "sounds";

        // ------------------------------------------------------------------------------------------------ search lists
        /// <summary>The game's sounds from the content list (tubekit.py content --sounds), with length and users as the label.</summary>
        internal static List<PickRow> SoundRows()
        {
            var rows = new List<PickRow>();
            foreach (var id in Ui.Try(() => ContentList.Ids(ContentList.Sounds), null) ?? Array.Empty<string>())
                rows.Add(new PickRow(id, Ui.Try(() => ContentList.Label(ContentList.Sounds, id), null) ?? ""));
            return rows;
        }

        /// <summary>The profile's own items as own:&lt;ID&gt; first, then the game's items in the form a scope takes.</summary>
        internal static List<PickRow> ItemRows(TubeKitModProfile profile)
        {
            var rows = new List<PickRow>();
            if (profile != null && profile.items != null)
                foreach (var go in profile.items)
                {
                    var it = go != null ? go.GetComponent<TubeKitItem>() : null;
                    string id = it != null ? (it.id ?? "").Trim() : "";
                    if (id.Length > 0) rows.Add(new PickRow("own:" + id, "this mod: " + (string.IsNullOrWhiteSpace(it.displayName) ? go.name : it.displayName.Trim())));
                }
            foreach (var id in Ui.Try(() => ContentList.Ids(ContentList.Items), null) ?? Array.Empty<string>())
                rows.Add(new PickRow(id, Ui.Try(() => ContentList.Label(ContentList.Items, id), null) ?? ""));
            return rows;
        }

        /// <summary>The surfaces an impact can name, from the content list.</summary>
        internal static List<PickRow> SurfaceRows()
        {
            var rows = new List<PickRow>();
            foreach (var id in Ui.Try(() => ContentList.Ids(ContentList.SoundSurfaces), null) ?? Array.Empty<string>())
                if (id != "None") rows.Add(new PickRow(id));
            return rows;
        }

        /// <summary>A comma list as its parts, trimmed, empty ones left out.</summary>
        internal static List<string> Split(string text)
        {
            var list = new List<string>();
            foreach (var part in (text ?? "").Split(','))
            {
                string t = part.Trim();
                if (t.Length > 0) list.Add(t);
            }
            return list;
        }

        /// <summary>A comma list with one more value, unless it is there already.</summary>
        internal static string Append(string text, string value)
        {
            var list = Split(text);
            if (!string.IsNullOrEmpty(value) && !list.Contains(value)) list.Add(value);
            return string.Join(", ", list.ToArray());
        }

        /// <summary>How the profile names a row in a message: "Sound replacement 2 (event:/...)".</summary>
        internal static string What(int index, TubeKitSoundReplacement r)
        {
            string s = r != null ? (r.sound ?? "").Trim() : "";
            return "Sound replacement " + (index + 1) + (s.Length > 0 ? " (" + s + ")" : "");
        }

        // ------------------------------------------------------------------------------------------------ checks
        /// <summary>The spec TubeKit's reader checks, made from a row: its clips counted, its files written later.</summary>
        internal static SoundSpec ToSpec(TubeKitSoundReplacement r)
        {
            var s = new SoundSpec
            {
                Sound = (r.sound ?? "").Trim(),
                Line = string.IsNullOrWhiteSpace(r.line) ? null : r.line.Trim(),
                Mode = r.mode == TubeKitSoundMode.Layer ? SoundSpec.Layer : r.mode == TubeKitSoundMode.Mute ? SoundSpec.Mute : SoundSpec.Replace,
                Loop = r.loop == TubeKitSoundLoop.Loop ? SoundSpec.LoopOn : r.loop == TubeKitSoundLoop.Once ? SoundSpec.LoopOff : SoundSpec.LoopAuto,
                VolumeMin = r.volume.x, VolumeMax = r.volume.y, PitchMin = r.pitch.x, PitchMax = r.pitch.y,
                Priority = r.priority,
            };
            foreach (var c in r.clips ?? new List<AudioClip>()) if (c != null) s.Clips++;
            s.Items.AddRange(Split(r.items));
            s.Levels.AddRange(Split(r.levels));
            s.Surfaces.AddRange(Split(r.surfaces));
            return s;
        }

        /// <summary>
        /// The profile's checks of its sound replacements, each issue on the field soundReplacements. itemIds: the IDs of
        /// the profile's items, for own:&lt;ID&gt;.
        /// </summary>
        internal static void Check(TubeKitModProfile p, ICollection<string> itemIds, Action<IssueLevel, string, string, UnityEngine.Object, string> add)
        {
            var rows = p.soundReplacements ?? new List<TubeKitSoundReplacement>();
            if (rows.Count == 0) return;
            if (ItemExporter.OlderThan(p.tubeKitVersion, SoundsVersion))
                add(IssueLevel.Warning, "tubeKitVersion", "Sound replacements need TubeKit " + SoundsVersion + " or newer. Set TubeKit Version to "
                                                         + SoundsVersion + ", or an older TubeKit plays the game's own sounds.", null, null);
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                if (r == null) { add(IssueLevel.Error, Field, $"Line {i + 1} of the sound replacements is empty. Remove it.", null, null); continue; }
                string what = What(i, r);
                var clips = r.clips ?? new List<AudioClip>();
                for (int k = 0; k < clips.Count; k++)
                {
                    var c = clips[k];
                    if (c == null) { add(IssueLevel.Error, Field, $"{what}: sound {k + 1} of its list is empty. Choose a sound or remove the line.", null, null); continue; }
                    string why = ClipProblem(c);
                    if (why != null) add(IssueLevel.Error, Field, $"{what}: the sound {c.name} {why}", c, null);
                }
                var spec = ToSpec(r);
                var msgs = new List<SoundMessage>();
                SoundFile.Check(spec, null, msgs);
                foreach (var m in msgs)
                {
                    if (m.Severity == SoundSeverity.Note) continue;
                    string text = Reword(m.Text, spec);
                    add(m.Severity == SoundSeverity.Error ? IssueLevel.Error : IssueLevel.Warning, Field, what + ": " + text, null, null);
                }
                foreach (var item in spec.Items)
                    if (item.StartsWith("own:", StringComparison.Ordinal) && itemIds != null && !itemIds.Contains(item.Substring(4)))
                        add(IssueLevel.Error, Field, $"{what}: {item} is not one of the profile's items. Choose it with the search button, or add the item to the profile.", null, null);
            }
        }

        /// <summary>a message of TubeKit's reader as the profile says it: the inspector's names in place of the file's fields</summary>
        internal static string Reword(string text, SoundSpec spec)
        {
            string t = text;
            string prefix = spec.Label + ": ";
            if (t.StartsWith(prefix, StringComparison.Ordinal)) t = t.Substring(prefix.Length);
            t = t.Replace("\"files\" must name at least one sound file, unless \"mode\" is \"mute\".", "Add at least one sound to Clips, or set Mode to Mute.")
                 .Replace("mode \"mute\" plays nothing, so its files are ignored.", "Mode Mute plays nothing, so its clips are not shipped.")
                 .Replace("mode \"mute\" plays nothing, so \"loop\" is ignored.", "Mode Mute plays nothing, so Loop does nothing.")
                 .Replace("\"sound\"", "Sound").Replace("\"volume\"", "Volume").Replace("\"pitch\"", "Pitch").Replace("\"line\"", "Line");
            return t;
        }

        /// <summary>null when the clip can be shipped: a .wav or .ogg file as it is, else its samples readable</summary>
        internal static string ClipProblem(AudioClip c)
        {
            string ext = SourceExtension(c);
            if (ext == ".wav" || ext == ".ogg") return null;
            if (c.loadType != AudioClipLoadType.DecompressOnLoad)
                return "is turned into a WAV file, which needs its Load Type set to Decompress On Load. Set it in the clip's import settings and click Apply.";
            return null;
        }

        static string SourceExtension(AudioClip c)
        {
            string path = c != null ? AssetDatabase.GetAssetPath(c) : null;
            return string.IsNullOrEmpty(path) ? "" : Path.GetExtension(path).ToLowerInvariant();
        }

        // ------------------------------------------------------------------------------------------------ export
        /// <summary>
        /// Writes items\sounds\ and items\sounds.json into the build folder's items folder, then reads them back with
        /// TubeKit's reader. True when there is nothing to write or the file reads with no error. Problems go to issues.
        /// </summary>
        internal static bool Write(TubeKitModProfile p, string itemsFolder, IssueList issues)
        {
            var rows = p.soundReplacements ?? new List<TubeKitSoundReplacement>();
            string json = Path.Combine(itemsFolder, SoundFile.FileName);
            string folder = Path.Combine(itemsFolder, Folder);
            if (File.Exists(json)) File.Delete(json);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            if (rows.Count == 0) return true;
            Directory.CreateDirectory(folder);
            var names = new Dictionary<AudioClip, string>();
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            bool ok = true;
            foreach (var r in rows)
            {
                if (r == null || r.mode == TubeKitSoundMode.Mute) continue;
                foreach (var c in r.clips ?? new List<AudioClip>())
                {
                    if (c == null || names.ContainsKey(c)) continue;
                    byte[] bytes = Bytes(c, out string ext, out string why);
                    if (bytes == null)
                    {
                        issues.Error("The sound " + c.name + " cannot be shipped: " + why + ".", c).Path = Field;
                        ok = false;
                        continue;
                    }
                    string baseName = FileName(c.name);
                    string file = baseName + ext;
                    for (int k = 2; !used.Add(file); k++) file = baseName + "_" + k + ext;
                    File.WriteAllBytes(Path.Combine(folder, file), bytes);
                    names[c] = Folder + "/" + file;
                }
            }
            if (!ok) return false;
            string text = Json(rows, c => names.TryGetValue(c, out var f) ? f : null);
            File.WriteAllText(json, text, new UTF8Encoding(false));
            // the game's own reader on what was written
            var doc = SoundFile.Read(text, rel =>
            {
                string full = Path.Combine(itemsFolder, rel.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full)) return null;
                var all = File.ReadAllBytes(full);
                var head = new byte[Math.Min(all.Length, SoundFile.HeadBytes)];
                Array.Copy(all, head, head.Length);
                return SoundFile.Inspect(Path.GetFileName(full), head, all.LongLength);
            });
            if (doc.Error != null)
            {
                issues.Error("The sound replacements were written wrong: " + doc.Error + " Report this to TubeKit.", p).Path = Field;
                return false;
            }
            foreach (var m in doc.Messages)
            {
                if (m.Severity == SoundSeverity.Note) continue;
                int i = IndexOf(m.Text);
                string what = i >= 0 && i < rows.Count ? What(i, rows[i]) : "A sound replacement";
                string t = m.Text.Substring(m.Text.IndexOf(':') + 1).Trim();
                var issue = m.Severity == SoundSeverity.Error ? issues.Error(what + ": " + t, p) : issues.Warning(what + ": " + t, p);
                issue.Path = Field;
                if (m.Severity == SoundSeverity.Error) ok = false;
            }
            return ok;
        }

        static readonly Regex Index = new Regex("^replace\\[(\\d+)\\]");

        static int IndexOf(string text)
        {
            var m = Index.Match(text ?? "");
            return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : -1;
        }

        /// <summary>a clip's file: its own .wav or .ogg as it is, else a 16-bit WAV of its samples</summary>
        static byte[] Bytes(AudioClip c, out string ext, out string why)
        {
            why = null;
            ext = SourceExtension(c);
            if (ext == ".wav" || ext == ".ogg")
            {
                try { return File.ReadAllBytes(Path.GetFullPath(AssetDatabase.GetAssetPath(c))); }
                catch (Exception e) { why = "its file cannot be read (" + e.Message + ")"; return null; }
            }
            ext = ".wav";
            return WavFile.FromClip(c, out why);
        }

        /// <summary>a file name from a clip's name: letters, digits, hyphens, and underscores</summary>
        internal static string FileName(string name)
        {
            var sb = new StringBuilder();
            foreach (char ch in name ?? "")
                sb.Append(char.IsLetterOrDigit(ch) && ch < 128 || ch == '-' || ch == '_' ? ch : '_');
            string s = sb.ToString().Trim('_');
            return s.Length > 0 ? s : "sound";
        }

        /// <summary>
        /// sounds.json for the rows: each row with its sound, its files as fileOf names them (a row whose clips are all
        /// missing gets no files, and the reader says so), and only the fields that differ from the defaults.
        /// </summary>
        internal static string Json(IList<TubeKitSoundReplacement> rows, Func<AudioClip, string> fileOf)
        {
            var sb = new StringBuilder();
            sb.Append("{\n  \"format\": \"").Append(SoundFile.Format).Append("\",\n  \"version\": ").Append(SoundFile.Version)
              .Append(",\n  \"producer\": ").Append(Q(ItemExporter.Producer)).Append(",\n  \"replace\": [");
            bool first = true;
            foreach (var r in rows)
            {
                if (r == null) continue;
                sb.Append(first ? "\n" : ",\n").Append("    {\"sound\": ").Append(Q((r.sound ?? "").Trim()));
                first = false;
                if (r.mode != TubeKitSoundMode.Mute)
                {
                    var files = new List<string>();
                    foreach (var c in r.clips ?? new List<AudioClip>())
                    {
                        string f = c != null ? fileOf(c) : null;
                        if (f != null && !files.Contains(f)) files.Add(f);
                    }
                    sb.Append(", \"files\": ").Append(List(files));
                }
                List(sb, "items", Split(r.items));
                List(sb, "levels", Split(r.levels));
                List(sb, "surfaces", Split(r.surfaces));
                if (!string.IsNullOrWhiteSpace(r.line)) sb.Append(", \"line\": ").Append(Q(r.line.Trim()));
                if (r.mode == TubeKitSoundMode.Layer) sb.Append(", \"mode\": \"layer\"");
                else if (r.mode == TubeKitSoundMode.Mute) sb.Append(", \"mode\": \"mute\"");
                if (r.loop == TubeKitSoundLoop.Loop) sb.Append(", \"loop\": true");
                else if (r.loop == TubeKitSoundLoop.Once) sb.Append(", \"loop\": false");
                Range(sb, "volume", r.volume);
                Range(sb, "pitch", r.pitch);
                if (r.priority != 0) sb.Append(", \"priority\": ").Append(r.priority.ToString(CultureInfo.InvariantCulture));
                sb.Append('}');
            }
            sb.Append(first ? "]\n}\n" : "\n  ]\n}\n");
            return sb.ToString();
        }

        static void List(StringBuilder sb, string key, List<string> values)
        {
            if (values.Count > 0) sb.Append(", ").Append(Q(key)).Append(": ").Append(List(values));
        }

        static string List(List<string> values)
        {
            var parts = new List<string>();
            foreach (var v in values) parts.Add(Q(v));
            return "[" + string.Join(", ", parts.ToArray()) + "]";
        }

        static void Range(StringBuilder sb, string key, Vector2 v)
        {
            if (v.x == 1f && v.y == 1f) return;
            if (v.x == v.y) sb.Append(", ").Append(Q(key)).Append(": ").Append(Num(v.x));
            else sb.Append(", ").Append(Q(key)).Append(": [").Append(Num(v.x)).Append(", ").Append(Num(v.y)).Append(']');
        }

        static string Num(float f) => JsonOut.Float(f);   // as the item and level files write numbers

        static string Q(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.Append('"').ToString();
        }
    }
}
