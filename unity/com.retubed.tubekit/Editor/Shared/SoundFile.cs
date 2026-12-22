// COPY of src\Sounds\Backend\SoundFile.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// Reads sounds.json, format 1 (docs\SOUNDS.md), and checks a replacement made in code by the same rules. Unity-free and
// game-free: the offline test (tests\sounds\) compiles it on .NET with the item package's JSON reader, and
// python\tubekit_py\soundpkg.py is its reference twin, held to the same messages by the test's vectors.
//
//   {"format": "tubekit.sounds", "version": 1, "minReader"?: 1,
//    "replace": [{"sound": "event:/..." or "{guid}", "files": ["a.wav", ...], "items"?: [...], "levels"?: [...],
//                 "surfaces"?: [...], "line"?: "...", "mode"?: "replace" | "layer" | "mute",
//                 "volume"?: n or [min, max], "pitch"?: n or [min, max], "loop"?: "auto" | true | false,
//                 "minDistance"?: n, "maxDistance"?: n, "priority"?: n, "note"?: "..."}]}
//
// A mistake in one entry leaves that entry out, with one error that names it ("replace[2]: ..."). A mistake in the
// file's own fields leaves the whole file out (Error). Warnings keep the entry. Notes are advice.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal enum SoundSeverity { Error, Warning, Note }

    internal sealed class SoundMessage
    {
        internal readonly SoundSeverity Severity;
        internal readonly string Text;

        internal SoundMessage(SoundSeverity severity, string text)
        {
            Severity = severity;
            Text = text;
        }

        internal string Word => Severity == SoundSeverity.Error ? "error" : Severity == SoundSeverity.Warning ? "warning" : "note";

        public override string ToString() => Word + ": " + Text;
    }

    /// <summary>one replacement as data: what the file or the code asked for</summary>
    internal sealed class SoundSpec
    {
        internal const string Replace = "replace", Layer = "layer", Mute = "mute";
        internal const string LoopAuto = "auto", LoopOn = "on", LoopOff = "off";

        internal int Index = -1;                 // its place in the file, -1 for one made in code
        internal string Sound;                   // as written: event:/... or {guid}
        internal readonly List<string> Files = new List<string>();
        internal int Clips;                      // AudioClips given in code, beside the files
        internal readonly List<string> Items = new List<string>();
        internal readonly List<string> Levels = new List<string>();
        internal readonly List<string> Surfaces = new List<string>();
        internal string Line;
        internal string Mode = Replace;
        internal float VolumeMin = 1f, VolumeMax = 1f, PitchMin = 1f, PitchMax = 1f;
        internal string Loop = LoopAuto;
        internal float? MinDistance, MaxDistance;
        internal int Priority;
        internal bool Valid = true;
        internal readonly List<AudioInfo> FileInfo = new List<AudioInfo>();   // one per file, as the check read it

        /// <summary>"replace[2]" in a file, "the replacement of event:/x" in code</summary>
        internal string Label => Index >= 0 ? "replace[" + Index + "]" : "the replacement of " + (string.IsNullOrEmpty(Sound) ? "(no sound)" : Sound);

        /// <summary>how many kinds of scope it has: an item, a level, a surface, a line. More wins over fewer</summary>
        internal int Specificity => (Items.Count > 0 ? 1 : 0) + (Levels.Count > 0 ? 1 : 0) + (Surfaces.Count > 0 ? 1 : 0) + (Line != null ? 1 : 0);
    }

    internal sealed class SoundDoc
    {
        internal string Error;                   // the whole file is left out
        internal readonly List<SoundMessage> Messages = new List<SoundMessage>();
        internal readonly List<SoundSpec> Specs = new List<SoundSpec>();
    }

    /// <summary>what the header of a sound file says</summary>
    internal sealed class AudioInfo
    {
        internal const string Wav = "wav", Ogg = "ogg";
        internal string Path;
        internal string Kind;
        internal int Channels, Rate;
        internal double Seconds = -1;            // -1: not known from the header (an OGG file)
        internal long Bytes;
        internal string Problem;                 // null when the file can be played
    }

    internal static class SoundFile
    {
        internal const string FileName = "sounds.json";
        internal const string Format = "tubekit.sounds";
        internal const int Version = 1;
        internal const float MinVolume = 0f, MaxVolume = 4f, MinPitch = 0.25f, MaxPitch = 4f, MaxDistanceLimit = 10000f;
        internal const long BigFile = 20L * 1024 * 1024;

        static readonly Regex Guid = new Regex("^\\{[0-9A-Fa-f]{8}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{4}-[0-9A-Fa-f]{12}\\}$");
        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        static readonly Regex NameChars = new Regex("^[A-Za-z0-9_][A-Za-z0-9_.\\-/]*$");
        static readonly Regex ContentId = new Regex("^extref://[A-Za-z0-9_.\\-]+(/[A-Za-z0-9_.\\-]+)+$");
        static readonly string[] TopKeys = { "format", "version", "minReader", "producer", "note", "replace" };
        static readonly string[] EntryKeys = { "sound", "files", "items", "levels", "surfaces", "line", "mode", "volume", "pitch", "loop",
                                               "minDistance", "maxDistance", "priority", "note" };

        /// <summary>
        /// Reads the file's text. inspect gets a file's path as written (relative to the file) and returns what its
        /// header says, or null when the file does not exist.
        /// </summary>
        internal static SoundDoc Read(string text, Func<string, AudioInfo> inspect)
        {
            var doc = new SoundDoc();
            JValue root;
            try { root = PackageJson.Parse(text); }
            catch (JsonFormatException e) { doc.Error = FileName + ": " + e.Message; return doc; }
            if (root.Kind != JKind.Object) { doc.Error = FileName + ": the file must be one JSON object."; return doc; }
            var format = root.Get("format");
            if (format == null || format.Kind != JKind.String || format.String != Format)
            {
                doc.Error = FileName + ": \"format\" must be \"" + Format + "\".";
                return doc;
            }
            var version = root.Get("version");
            if (version == null || version.Kind != JKind.Number || !version.IsInteger || version.Number < 1)
            {
                doc.Error = FileName + ": \"version\" must be a whole number, 1 or more.";
                return doc;
            }
            var minReader = root.Get("minReader");
            if (minReader != null && !minReader.IsNull)
            {
                if (minReader.Kind != JKind.Number || !minReader.IsInteger || minReader.Number < 1)
                {
                    doc.Error = FileName + ": \"minReader\" must be a whole number, 1 or more.";
                    return doc;
                }
                if (minReader.Number > Version)
                {
                    doc.Error = FileName + ": this file needs a newer TubeKit (sound file format " + ((int)minReader.Number).ToString(CultureInfo.InvariantCulture) + ").";
                    return doc;
                }
            }
            var list = root.Get("replace");
            if (list == null || list.Kind != JKind.Array)
            {
                doc.Error = FileName + ": \"replace\" must be a list.";
                return doc;
            }
            foreach (var kv in root.Fields)
                if (Array.IndexOf(TopKeys, kv.Key) < 0)
                    doc.Messages.Add(new SoundMessage(SoundSeverity.Warning, FileName + ": the field \"" + kv.Key + "\" is not known and is ignored."));
            if (list.Items.Count == 0)
                doc.Messages.Add(new SoundMessage(SoundSeverity.Warning, FileName + ": \"replace\" is empty, so the file changes no sound."));
            for (int i = 0; i < list.Items.Count; i++)
            {
                var spec = new SoundSpec { Index = i };
                doc.Specs.Add(spec);
                ReadEntry(list.Items[i], spec, doc.Messages);
                if (spec.Valid) Check(spec, inspect, doc.Messages);
            }
            Duplicates(doc);
            return doc;
        }

        static void ReadEntry(JValue v, SoundSpec s, List<SoundMessage> msgs)
        {
            string at = s.Label;
            void Err(string t) { msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": " + t)); s.Valid = false; }
            if (v.Kind != JKind.Object) { Err("must be an object."); return; }
            foreach (var kv in v.Fields)
                if (Array.IndexOf(EntryKeys, kv.Key) < 0)
                    msgs.Add(new SoundMessage(SoundSeverity.Warning, at + ": the field \"" + kv.Key + "\" is not known and is ignored."));

            var sound = v.Get("sound");
            if (sound == null || sound.IsNull) { Err("\"sound\" is missing."); return; }
            if (sound.Kind != JKind.String) { Err("\"sound\" must be text."); return; }
            s.Sound = sound.String.Trim();

            if (!Texts(v, "files", s.Files, at, msgs)) s.Valid = false;
            if (!Texts(v, "items", s.Items, at, msgs)) s.Valid = false;
            if (!Texts(v, "levels", s.Levels, at, msgs)) s.Valid = false;
            if (!Texts(v, "surfaces", s.Surfaces, at, msgs)) s.Valid = false;

            var line = v.Get("line");
            if (line != null && !line.IsNull)
            {
                if (line.Kind != JKind.String) Err("\"line\" must be text.");
                else s.Line = line.String;
            }
            var mode = v.Get("mode");
            if (mode != null && !mode.IsNull)
            {
                if (mode.Kind != JKind.String || (mode.String != SoundSpec.Replace && mode.String != SoundSpec.Layer && mode.String != SoundSpec.Mute))
                    Err("\"mode\" must be \"replace\", \"layer\", or \"mute\".");
                else s.Mode = mode.String;
            }
            if (!Range(v, "volume", at, msgs, out s.VolumeMin, out s.VolumeMax)) s.Valid = false;
            if (!Range(v, "pitch", at, msgs, out s.PitchMin, out s.PitchMax)) s.Valid = false;
            var loop = v.Get("loop");
            if (loop != null && !loop.IsNull)
            {
                if (loop.Kind == JKind.Bool) s.Loop = loop.Bool ? SoundSpec.LoopOn : SoundSpec.LoopOff;
                else if (loop.Kind == JKind.String && loop.String == "auto") s.Loop = SoundSpec.LoopAuto;
                else Err("\"loop\" must be true, false, or \"auto\".");
            }
            s.MinDistance = Number(v, "minDistance", at, msgs, ref s.Valid);
            s.MaxDistance = Number(v, "maxDistance", at, msgs, ref s.Valid);
            var pri = v.Get("priority");
            if (pri != null && !pri.IsNull)
            {
                if (pri.Kind != JKind.Number || !pri.IsInteger || Math.Abs(pri.Number) > 1000000) Err("\"priority\" must be a whole number.");
                else s.Priority = (int)pri.Number;
            }
        }

        /// <summary>a list of texts, or one text standing for a list of one. False after an error</summary>
        static bool Texts(JValue v, string key, List<string> into, string at, List<SoundMessage> msgs)
        {
            var f = v.Get(key);
            if (f == null || f.IsNull) return true;
            if (f.Kind == JKind.String) { into.Add(f.String.Trim()); return true; }
            if (f.Kind != JKind.Array)
            {
                msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": \"" + key + "\" must be a list of texts."));
                return false;
            }
            foreach (var x in f.Items)
            {
                if (x.Kind != JKind.String)
                {
                    msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": \"" + key + "\" must be a list of texts."));
                    return false;
                }
                into.Add(x.String.Trim());
            }
            return true;
        }

        /// <summary>a number, or [min, max]. False after an error</summary>
        static bool Range(JValue v, string key, string at, List<SoundMessage> msgs, out float min, out float max)
        {
            min = max = 1f;
            var f = v.Get(key);
            if (f == null || f.IsNull) return true;
            if (f.Kind == JKind.Number) { min = max = (float)f.Number; return true; }
            if (f.Kind == JKind.Array && f.Items.Count == 2 && f.Items[0].Kind == JKind.Number && f.Items[1].Kind == JKind.Number)
            {
                min = (float)f.Items[0].Number;
                max = (float)f.Items[1].Number;
                return true;
            }
            msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": \"" + key + "\" must be a number, or a list of two numbers [lowest, highest]."));
            return false;
        }

        static float? Number(JValue v, string key, string at, List<SoundMessage> msgs, ref bool valid)
        {
            var f = v.Get(key);
            if (f == null || f.IsNull) return null;
            if (f.Kind != JKind.Number)
            {
                msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": \"" + key + "\" must be a number."));
                valid = false;
                return null;
            }
            return (float)f.Number;
        }

        /// <summary>
        /// The rules every replacement keeps, from a file or from code. Errors make it invalid. inspect may be null in
        /// code that has no files to look at.
        /// </summary>
        internal static void Check(SoundSpec s, Func<string, AudioInfo> inspect, List<SoundMessage> msgs)
        {
            string at = s.Label;
            void Err(string t) { msgs.Add(new SoundMessage(SoundSeverity.Error, at + ": " + t)); s.Valid = false; }
            void Warn(string t) => msgs.Add(new SoundMessage(SoundSeverity.Warning, at + ": " + t));
            void Note(string t) => msgs.Add(new SoundMessage(SoundSeverity.Note, at + ": " + t));

            if (string.IsNullOrEmpty(s.Sound)) Err("\"sound\" is missing.");
            else if (!IsSoundName(s.Sound))
                Err("\"sound\" must be a sound's name as the game names it, starting with event:/, or its ID in braces, such as {01234567-89ab-cdef-0123-456789abcdef}.");

            if (s.Mode == SoundSpec.Mute)
            {
                if (s.Files.Count > 0 || s.Clips > 0) Warn("mode \"mute\" plays nothing, so its files are ignored.");
            }
            else if (s.Files.Count == 0 && s.Clips == 0) Err("\"files\" must name at least one sound file, unless \"mode\" is \"mute\".");

            if (s.Mode != SoundSpec.Mute)
                foreach (var f in s.Files)
                {
                    // a file's entry names its files from the file's folder. Code may give full paths too
                    string why = s.Index >= 0 ? PathProblem(f) : ExtensionProblem(f);
                    if (why != null) { Err("the file \"" + f + "\" " + why); continue; }
                    if (inspect == null) continue;
                    var info = inspect(f);
                    if (info == null) { Err("the file \"" + f + "\" was not found. Put it beside " + FileName + ", or fix its path."); continue; }
                    s.FileInfo.Add(info);
                    if (info.Problem != null) { Err("the file \"" + f + "\" cannot be played: " + info.Problem + "."); continue; }
                    if (info.Bytes > BigFile) Warn("the file \"" + f + "\" is " + (info.Bytes / (1024 * 1024)).ToString(CultureInfo.InvariantCulture) + " MB. It is streamed from the disk as it plays. Use an OGG file to make it smaller.");
                    if (info.Channels > 1) Note("the file \"" + f + "\" has " + info.Channels.ToString(CultureInfo.InvariantCulture) + " channels. A sound in the world is placed best from one channel (mono).");
                }

            foreach (var it in s.Items)
            {
                string why = ItemProblem(it);
                if (why != null) Err("the item \"" + it + "\" " + why);
            }
            foreach (var lv in s.Levels)
                if (lv.Length == 0 || !(ContentId.IsMatch(lv) || NameChars.IsMatch(lv)))
                    Err("the level \"" + lv + "\" must be a level's ID, such as Sandbox_IndoorRange, or a content ID.");
            foreach (var su in s.Surfaces)
                if (su.Length == 0 || !IdChars.IsMatch(su))
                    Err("the surface \"" + su + "\" must be a surface sound's name, such as Metal.");
            if (s.Line != null && s.Line.Length == 0) Err("\"line\" must not be empty. Leave it out to replace every line.");

            if (s.VolumeMin < MinVolume || s.VolumeMax > MaxVolume || s.VolumeMin > s.VolumeMax)
                Err("\"volume\" must be from 0 to 4, and a range's lowest must not be above its highest.");
            if (s.PitchMin < MinPitch || s.PitchMax > MaxPitch || s.PitchMin > s.PitchMax)
                Err("\"pitch\" must be from 0.25 to 4, and a range's lowest must not be above its highest.");
            if (s.MinDistance.HasValue && (s.MinDistance.Value <= 0f || s.MinDistance.Value > MaxDistanceLimit))
                Err("\"minDistance\" must be above 0 and at most 10000 meters.");
            if (s.MaxDistance.HasValue && (s.MaxDistance.Value <= 0f || s.MaxDistance.Value > MaxDistanceLimit))
                Err("\"maxDistance\" must be above 0 and at most 10000 meters.");
            if (s.MinDistance.HasValue && s.MaxDistance.HasValue && s.MinDistance.Value >= s.MaxDistance.Value)
                Err("\"minDistance\" must be below \"maxDistance\".");
            if (s.Mode == SoundSpec.Mute && s.Loop != SoundSpec.LoopAuto) Warn("mode \"mute\" plays nothing, so \"loop\" is ignored.");
        }

        /// <summary>two entries of one file for the same sound and the same scope: the later one is used</summary>
        static void Duplicates(SoundDoc doc)
        {
            var seen = new Dictionary<string, SoundSpec>(StringComparer.Ordinal);
            foreach (var s in doc.Specs)
            {
                if (!s.Valid) continue;
                string key = ScopeKey(s);
                if (seen.TryGetValue(key, out var first))
                    doc.Messages.Add(new SoundMessage(SoundSeverity.Warning, s.Label + ": " + first.Label + " replaces the same sound for the same items, levels, surfaces, and line. " + s.Label + " is used."));
                seen[key] = s;
            }
        }

        internal static string ScopeKey(SoundSpec s)
        {
            var sb = new StringBuilder(s.Sound.ToLowerInvariant());
            void Add(List<string> l)
            {
                var c = new List<string>();
                foreach (var x in l) c.Add(x.ToLowerInvariant());
                c.Sort(StringComparer.Ordinal);
                sb.Append('\n').Append(string.Join(",", c.ToArray()));
            }
            Add(s.Items);
            Add(s.Levels);
            Add(s.Surfaces);
            sb.Append('\n').Append(s.Line ?? "\u0001");
            sb.Append('\n').Append(s.Priority.ToString(CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        internal static bool IsSoundName(string s) =>
            s != null && ((s.StartsWith("event:/", StringComparison.Ordinal) && s.Length > 7 && s.IndexOf('\n') < 0) || Guid.IsMatch(s));

        internal static bool IsGuid(string s) => s != null && Guid.IsMatch(s);

        /// <summary>null when the path is a sound file's path TubeKit reads: relative, forward slashes, inside the folder, .wav or .ogg</summary>
        internal static string PathProblem(string f)
        {
            if (string.IsNullOrEmpty(f)) return "is empty.";
            if (f.IndexOf('\\') >= 0) return "must use forward slashes (/).";
            if (f.StartsWith("/", StringComparison.Ordinal) || f.IndexOf(':') >= 0) return "must be a path from the folder of " + FileName + ", not a full path.";
            foreach (var part in f.Split('/'))
                if (part == ".." || part.Length == 0) return "must stay inside the folder of " + FileName + ".";
            return ExtensionProblem(f);
        }

        /// <summary>null for a .wav or .ogg file's name</summary>
        internal static string ExtensionProblem(string f)
        {
            if (string.IsNullOrEmpty(f)) return "is empty.";
            string ext = f.Length >= 4 ? f.Substring(f.Length - 4).ToLowerInvariant() : "";
            if (ext != ".wav" && ext != ".ogg") return "must be a .wav or .ogg file.";
            return null;
        }

        /// <summary>null when an item's name has a form TubeKit reads: own:&lt;id&gt;, a content ID, or a game item's ID</summary>
        internal static string ItemProblem(string it)
        {
            if (string.IsNullOrEmpty(it)) return "is empty.";
            if (it.StartsWith("own:", StringComparison.Ordinal))
                return IdChars.IsMatch(it.Substring(4)) ? null : "must name the mod's own item as own:<id>, with letters, digits, and underscores.";
            if (it.StartsWith("extref://", StringComparison.Ordinal)) return ContentId.IsMatch(it) ? null : "is not a content ID.";
            return NameChars.IsMatch(it) ? null : "must be a game item's ID, such as G17Gen3, own:<id> for the mod's own item, or a content ID.";
        }

        // ------------------------------------------------------------------------------------------------ sound files
        /// <summary>what a sound file's first bytes say: its kind, channels, rate, and length. Problem says why it cannot be played</summary>
        internal static AudioInfo Inspect(string path, byte[] head, long length)
        {
            var info = new AudioInfo { Path = path, Bytes = length };
            string ext = path != null && path.Length >= 4 ? path.Substring(path.Length - 4).ToLowerInvariant() : "";
            if (head == null || head.Length < 12) { info.Problem = "it is too short to be a sound file"; return info; }
            string magic = Encoding.ASCII.GetString(head, 0, 4);
            if (ext == ".ogg")
            {
                info.Kind = AudioInfo.Ogg;
                if (magic != "OggS") { info.Problem = "it is not an OGG file"; return info; }
                if (IndexOf(head, "vorbis") < 0) info.Problem = "it is an OGG file, but not OGG Vorbis";
                return info;
            }
            info.Kind = AudioInfo.Wav;
            if (magic != "RIFF" || Encoding.ASCII.GetString(head, 8, 4) != "WAVE") { info.Problem = "it is not a WAV file"; return info; }
            long p = 12;
            int fmt = -1, bits = 0, block = 0;
            long data = -1;
            while (p + 8 <= head.Length)
            {
                string id = Encoding.ASCII.GetString(head, (int)p, 4);
                long len = BitConverter.ToUInt32(head, (int)p + 4);
                long body = p + 8;
                if (id == "fmt ")
                {
                    if (len < 16 || body + 16 > head.Length) { info.Problem = "its format part is too short"; return info; }
                    fmt = BitConverter.ToUInt16(head, (int)body);
                    info.Channels = BitConverter.ToUInt16(head, (int)body + 2);
                    info.Rate = BitConverter.ToInt32(head, (int)body + 4);
                    block = BitConverter.ToUInt16(head, (int)body + 12);
                    bits = BitConverter.ToUInt16(head, (int)body + 14);
                    if (fmt == 0xFFFE && len >= 26 && body + 26 <= head.Length) fmt = BitConverter.ToUInt16(head, (int)body + 24);
                }
                else if (id == "data")
                {
                    data = Math.Min(len, Math.Max(0, length - body));
                    break;
                }
                p = body + len + (len & 1);
            }
            if (fmt < 0) { info.Problem = "it has no format part"; return info; }
            if (fmt != 1 && fmt != 3) { info.Problem = "its encoding is not PCM or float. Save it as 16-bit PCM"; return info; }
            if (info.Channels < 1 || info.Channels > 8) { info.Problem = "it has " + info.Channels.ToString(CultureInfo.InvariantCulture) + " channels. Use 1 or 2"; return info; }
            if (info.Rate < 8000 || info.Rate > 192000) { info.Problem = "its sample rate is " + info.Rate.ToString(CultureInfo.InvariantCulture) + ". Use 44100 or 48000"; return info; }
            if (bits != 8 && bits != 16 && bits != 24 && bits != 32) { info.Problem = "its sample size is " + bits.ToString(CultureInfo.InvariantCulture) + " bits. Use 16"; return info; }
            if (data < 0) { info.Problem = "it has no sound data in its first part. Save it again as a plain WAV file"; return info; }
            if (block <= 0) block = info.Channels * bits / 8;
            if (data < block) { info.Problem = "it holds no sound"; return info; }
            info.Seconds = (double)(data / block) / info.Rate;
            return info;
        }

        static int IndexOf(byte[] b, string what)
        {
            var w = Encoding.ASCII.GetBytes(what);
            for (int i = 0; i + w.Length <= b.Length; i++)
            {
                int k = 0;
                while (k < w.Length && b[i + k] == w[k]) k++;
                if (k == w.Length) return i;
            }
            return -1;
        }

        /// <summary>how many bytes of a sound file Inspect needs to see</summary>
        internal const int HeadBytes = 64 * 1024;
    }
}
