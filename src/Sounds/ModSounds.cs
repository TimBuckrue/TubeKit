using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;

namespace TubeKit
{
    /// <summary>
    /// The game's sounds replaced by sound files of the mod's own. Reach it as <c>mod.Sounds</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A replacement names one of the game's sounds and the files to play in its place. It can be kept to some items
    /// (a shot of the mod's own pistol only), some levels, the surfaces an impact hits, or one voice line. The sound
    /// names switch (<c>[Sounds] LogSoundNames</c> in TubeKit's config, or <see cref="TubeSounds.Recording"/>) writes
    /// the name of every sound as it plays, with the item it plays on.
    /// </para>
    /// <para>
    /// TubeKit reads a <c>sounds.json</c> beside the mod's DLL, or in its <c>items</c> folder, by itself when the mod
    /// registers. No code is needed for it. The file's format is docs\SOUNDS.md.
    /// </para>
    /// <para>
    /// A replacement plays through the game's sound system, at the place of the game's sound, at the volume of the
    /// game's sound effects setting (voice lines at the voice setting), and paused with the game. Nothing of it runs
    /// until a mod registers one or the sound names switch is on. A mistake leaves the replacement out with its
    /// <see cref="SoundReplacement.Status"/> and one line in the mod's log, and the game's own sound plays.
    /// </para>
    /// </remarks>
    /// <example>
    /// <code>
    /// mod.Sounds.Replace("event:/...", "sounds/click.wav");             // everywhere
    /// var shot = new SoundReplacementDefinition { Sound = "event:/..." };
    /// shot.Files.Add("sounds/shot.wav");
    /// shot.Items.Add("own:MyPistol");                                    // only on the mod's pistol
    /// mod.Sounds.Replace(shot);
    /// </code>
    /// </example>
    public sealed class ModSounds
    {
        readonly TubeMod mod;
        readonly List<SoundReplacement> all = new List<SoundReplacement>();
        readonly Dictionary<string, List<SoundReplacement>> files = new Dictionary<string, List<SoundReplacement>>(StringComparer.OrdinalIgnoreCase);

        internal ModSounds(TubeMod mod) { this.mod = mod; }

        /// <summary>The mod this belongs to.</summary>
        public TubeMod Mod => mod;

        /// <summary>Every replacement registered so far, removed ones left out, in order.</summary>
        public IReadOnlyList<SoundReplacement> All
        {
            get
            {
                lock (all)
                {
                    var l = new List<SoundReplacement>();
                    foreach (var r in all) if (!r.Removed) l.Add(r);
                    return l;
                }
            }
        }

        /// <summary>
        /// Registers a replacement. TubeKit reads the definition here, once: change it before. The files are checked
        /// now, and the sound's name when the game's sound system is up.
        /// </summary>
        /// <param name="definition">The sound, the files, and the scope.</param>
        /// <returns>The replacement. Never null. A mistake shows in its <see cref="SoundReplacement.Status"/>.</returns>
        public SoundReplacement Replace(SoundReplacementDefinition definition)
        {
            var d = (definition ?? new SoundReplacementDefinition()).Copy();
            var h = new SoundReplacement(mod, d, "code");
            lock (all) all.Add(h);
            SoundSystem.Register(mod, h, SoundConvert.ToSpec(d), mod.Paths.PluginFolder, null);
            return h;
        }

        /// <summary>Registers a replacement of one game sound by one or more files, everywhere.</summary>
        /// <param name="sound">The game's sound, "event:/" and the rest, or its ID in braces.</param>
        /// <param name="files">Sound files, .wav or .ogg, relative to the mod's folder. One is picked at random each time.</param>
        /// <returns>The replacement. Never null.</returns>
        public SoundReplacement Replace(string sound, params string[] files)
        {
            var d = new SoundReplacementDefinition { Sound = sound };
            if (files != null) foreach (var f in files) if (f != null) d.Files.Add(f);
            return Replace(d);
        }

        /// <summary>
        /// Reads a sounds.json file (docs\SOUNDS.md) and registers each replacement in it, in the file's order. Its
        /// files are relative to the sounds.json. Each mistake is one line in the mod's log. Reading the same file again
        /// returns what the first read registered. TubeKit already reads <c>sounds.json</c> and <c>items/sounds.json</c>
        /// by itself when the mod registers.
        /// </summary>
        /// <param name="path">The file, relative to the mod's folder, or a full path.</param>
        /// <returns>The replacements read, those a mistake leaves out included. Empty when the file cannot be read.</returns>
        public IReadOnlyList<SoundReplacement> LoadFile(string path = "items/" + SoundFile.FileName)
        {
            string full = Path.GetFullPath(Path.IsPathRooted(path ?? "") ? path : mod.Paths.InPlugin(path ?? SoundFile.FileName));
            lock (files)
                if (files.TryGetValue(full, out var done)) return done.ToArray();
            var added = new List<SoundReplacement>();
            lock (files) files[full] = added;
            string shown = ShownName(full);
            string text;
            try { text = File.ReadAllText(full); }
            catch (Exception e)
            {
                mod.Log.Error($"{shown}: the sound replacements cannot be read ({e.GetType().Name}: {e.Message}).");
                return added;
            }
            ReadText(text, full, shown, added);
            return added.ToArray();
        }

        /// <summary>from TubeMod.Register: sounds.json beside the DLL, and items/sounds.json, when they are there</summary>
        internal void AutoLoad()
        {
            foreach (var rel in new[] { SoundFile.FileName, "items/" + SoundFile.FileName })
            {
                string full;
                try
                {
                    full = Path.GetFullPath(mod.Paths.InPlugin(rel));
                    if (!File.Exists(full)) continue;
                    // only a file of this format: another mod's own sounds.json is not TubeKit's to read
                    string head = File.ReadAllText(full);
                    if (head.IndexOf("\"" + SoundFile.Format + "\"", StringComparison.Ordinal) < 0)
                    {
                        mod.Log.Debug(rel + " is not a TubeKit sound file, so TubeKit leaves it alone.");
                        continue;
                    }
                }
                catch (Exception e)
                {
                    mod.Log.Debug("looking for " + rel + ": " + e.Message);
                    continue;
                }
                var got = LoadFile(full);
                int ok = 0;
                foreach (var h in got) if (h.Status.State != FeatureState.Unavailable) ok++;
                mod.Log.Info($"{rel}: {ok} of {got.Count} sound replacements registered.");
            }
        }

        void ReadText(string text, string full, string shown, List<SoundReplacement> added)
        {
            string folder = Path.GetDirectoryName(full) ?? mod.Paths.PluginFolder;
            var doc = SoundFile.Read(text, rel => SoundSystem.InspectFile(Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar))));
            if (doc.Error != null)
            {
                mod.Log.Error(Shown(doc.Error, shown) + " No sound of this file is replaced.");
                return;
            }
            foreach (var m in doc.Messages)
                if (m.Text.StartsWith(SoundFile.FileName + ":", StringComparison.Ordinal))
                    (m.Severity == SoundSeverity.Error ? (Action<string>)mod.Log.Error : m.Severity == SoundSeverity.Warning ? (Action<string>)mod.Log.Warning : mod.Log.Info)(Shown(m.Text, shown));
            foreach (var spec in doc.Specs)
            {
                var msgs = new List<SoundMessage>();
                foreach (var m in doc.Messages)
                    if (m.Text.StartsWith(spec.Label + ":", StringComparison.Ordinal)) msgs.Add(m);
                var d = SoundConvert.ToDefinition(spec, folder);
                var h = new SoundReplacement(mod, d, shown + " " + spec.Label);
                lock (all) all.Add(h);
                added.Add(h);
                SoundSystem.Register(mod, h, spec, folder, msgs, shown);
            }
        }

        /// <summary>the file's name as a log line shows it: from the mod's folder</summary>
        string ShownName(string full)
        {
            try
            {
                string root = Path.GetFullPath(mod.Paths.PluginFolder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return full.Substring(root.Length).Replace('\\', '/');
            }
            catch (Exception) { }
            return Path.GetFileName(full);
        }

        static string Shown(string text, string shown) =>
            text.StartsWith(SoundFile.FileName + ":", StringComparison.Ordinal) ? shown + text.Substring(SoundFile.FileName.Length) : text;
    }

    /// <summary>
    /// The game's sounds as they play: the sound names switch, for finding the name of a sound to replace. Safe on the
    /// main thread.
    /// </summary>
    public static class TubeSounds
    {
        /// <summary>
        /// Off by default. On: every game sound that plays is remembered in <see cref="Heard"/> with the item it plays on,
        /// the surface it hit, and its voice line. TubeKit's config <c>[Sounds] LogSoundNames</c> turns it on at start
        /// and also writes one log line the first time each is heard.
        /// </summary>
        public static bool Recording
        {
            get => SoundSystem.Recording;
            set => SoundSystem.SetRecording(value);
        }

        /// <summary>The sounds heard while <see cref="Recording"/> was on, in the order first heard. At most 5000.</summary>
        public static IReadOnlyList<HeardSound> Heard => SoundSystem.HeardList();

        /// <summary>Forgets the sounds heard so far.</summary>
        public static void ClearHeard() => SoundSystem.ClearHeard();

        /// <summary>
        /// Every sound in the game's loaded sound banks, by name, music and ambience included (which TubeKit cannot
        /// replace). Empty until the game's sound system is up.
        /// </summary>
        /// <returns>Every sound's name ("event:/" and the rest, or its ID in braces), sorted.</returns>
        public static IReadOnlyList<string> AllNames() => SoundSystem.AllNames();
    }
}
