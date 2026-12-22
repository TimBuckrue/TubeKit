// The Sounds module's state: every registered replacement, the index the game side looks a sound up in, the names of
// the sounds found when the game's sound system is up, the sounds heard while recording, and the per-frame runner.
// Nothing here touches the game's types: SoundGame.cs does, each call in a method of its own, inside a guard.
//
// Nothing runs until a mod registers a replacement or the sound names switch is on: then the patch on the game's one
// entry for sound effects goes in (SoundGame.Install), once, and a runner object starts. With no replacement that fits a
// sound, the game plays its own sound unchanged.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class SoundSystem
    {
        internal const int MaxHeard = 5000;
        static readonly object gate = new object();
        static readonly List<Entry> entries = new List<Entry>();
        static Dictionary<SoundKey, List<SoundRule>> index = new Dictionary<SoundKey, List<SoundRule>>();
        static readonly HashSet<TubeMod> watched = new HashSet<TubeMod>();
        static long order;
        static bool installTried;
        static float firstUp = -1f, lastTry = -10f;
        static GameObject runner;

        /// <summary>a rule fits some sound, or recording is on: the game side looks at each sound</summary>
        internal static volatile bool Active;
        internal static bool Recording { get; private set; }
        internal static bool LogNames;

        /// <summary>one registered replacement and what TubeKit keeps of it</summary>
        internal sealed class Entry
        {
            internal TubeMod Mod;
            internal SoundReplacement Handle;
            internal SoundSpec Spec;
            internal SoundRule Rule;
            internal readonly List<string> Paths = new List<string>();
            internal readonly List<AudioClip> Clips = new List<AudioClip>();
            internal SoundKey Key;
            internal bool Resolved, Failed;
            internal string Shown;                           // "sounds.json replace[2]" or "code"
            internal object[] Audio;                         // the game side's loaded sound per file and clip
        }

        // ------------------------------------------------------------------------------------------ registering
        internal static void Register(TubeMod mod, SoundReplacement h, SoundSpec spec, string folder, List<SoundMessage> msgs, string shown = null)
        {
            bool fromFile = msgs != null;
            if (!fromFile)
            {
                msgs = new List<SoundMessage>();
                string root = folder ?? mod.Paths.PluginFolder;
                SoundFile.Check(spec, f => InspectFile(Path.Combine(root, f.Replace('/', Path.DirectorySeparatorChar))), msgs);
            }
            string prefix = shown != null ? shown + " " : "";
            string firstError = null;
            foreach (var m in msgs)
            {
                if (m.Severity == SoundSeverity.Error) { if (firstError == null) firstError = m.Text; mod.Log.Error(prefix + m.Text); }
                else if (m.Severity == SoundSeverity.Warning) mod.Log.Warning(prefix + m.Text);
                else mod.Log.Info(prefix + m.Text);
            }
            if (!spec.Valid)
            {
                h.Status.SetUnavailable(firstError ?? "the replacement has a mistake");
                return;
            }
            if (!TubeFeatures.Sounds.IsAvailable)
            {
                h.Status.SetUnavailable("TubeKit's sound replacement is off on this game build (" + TubeFeatures.Sounds.Reason + ")");
                mod.Log.WarningOnce("tk-sounds-off", "Sound replacements are not used: " + h.Status.Reason + ". The game's own sounds play.");
                return;
            }
            var e = new Entry { Mod = mod, Handle = h, Spec = spec, Shown = shown ?? "code" };
            foreach (var f in spec.Files) e.Paths.Add(Path.Combine(folder ?? mod.Paths.PluginFolder, f.Replace('/', Path.DirectorySeparatorChar)));
            foreach (var c in h.Definition.Clips) if (c != null) e.Clips.Add(c);
            e.Audio = new object[e.Paths.Count + e.Clips.Count];
            var m2 = mod;
            e.Rule = new SoundRule
            {
                Spec = spec, ModName = mod.Name, ModModule = mod.ContentModule, Owner = e,
                OwnItem = id => Packages.OwnItemContentId(m2, id),
            };
            h.OnChanged = _ => Reindex();
            lock (gate)
            {
                e.Rule.Order = ++order;
                entries.Add(e);
                if (watched.Add(mod)) mod.Status.Changed += _ => Reindex();
            }
            Start();
            TryResolve(true);
        }

        /// <summary>a sound file's header as the checks read it, or null when the file does not exist</summary>
        internal static AudioInfo InspectFile(string full)
        {
            try
            {
                var fi = new FileInfo(full);
                if (!fi.Exists) return null;
                var head = new byte[(int)Math.Min(fi.Length, SoundFile.HeadBytes)];
                using (var s = fi.OpenRead())
                {
                    int got = 0;
                    while (got < head.Length)
                    {
                        int n = s.Read(head, got, head.Length - got);
                        if (n <= 0) break;
                        got += n;
                    }
                }
                return SoundFile.Inspect(fi.Name, head, fi.Length);
            }
            catch (Exception e)
            {
                return new AudioInfo { Path = full, Problem = "it cannot be read (" + e.Message + ")" };
            }
        }

        // ------------------------------------------------------------------------------------------ running
        /// <summary>the patch and the runner, once: from the first replacement or the sound names switch</summary>
        static void Start()
        {
            if (!installTried)
            {
                installTried = true;
                string why = null;
                try { why = SoundGame.Install(); }
                catch (Exception ex) { why = ex.GetType().Name + ": " + ex.Message; }
                if (why != null)
                {
                    TubeFeatures.Sounds.SetUnavailable("the game's sound entry could not be patched (" + why + ")");
                    KitLog.Warning("TubeKit's sound replacement is off: " + TubeFeatures.Sounds.Reason + ". The game's own sounds play.");
                    lock (gate)
                        foreach (var e in entries) e.Handle.Status.SetUnavailable("TubeKit's sound replacement is off (" + TubeFeatures.Sounds.Reason + ")");
                    Active = false;
                    return;
                }
                KitLog.Info("sounds: TubeKit now looks at the game's sound effects as they play");
            }
            if (runner == null && TubeGame.IsMainThread)
            {
                runner = new GameObject("TubeKit sounds");
                UnityEngine.Object.DontDestroyOnLoad(runner);
                runner.hideFlags = HideFlags.HideAndDontSave;
                runner.AddComponent<SoundRunner>();
            }
            else if (runner == null) Host.Post(Start);
        }

        internal static void SetRecording(bool on)
        {
            if (Recording == on) return;
            Recording = on;
            if (on && TubeFeatures.Sounds.IsAvailable) Start();
            Reindex();
        }

        /// <summary>each frame, from the runner: the names found, the sounds playing</summary>
        internal static void Tick()
        {
            bool pending;
            lock (gate) pending = entries.Exists(e => !e.Resolved && !e.Failed && !e.Handle.Removed);
            if (pending && Time.realtimeSinceStartup - lastTry >= 1f) TryResolve(false);
            SoundGame.Tick();
        }

        /// <summary>
        /// finds each waiting replacement's sound by its name or ID. A name the game's sound system does not know 20 s after
        /// it came up is not in this game build
        /// </summary>
        static void TryResolve(bool now)
        {
            lastTry = Time.realtimeSinceStartup;
            bool up;
            try { up = SoundGame.SystemUp(); }
            catch (Exception) { up = false; }
            if (!up) return;
            if (firstUp < 0f) firstUp = Time.realtimeSinceStartup;
            bool late = Time.realtimeSinceStartup - firstUp >= 20f;
            var changed = false;
            List<Entry> todo;
            lock (gate) todo = entries.FindAll(e => !e.Resolved && !e.Failed && !e.Handle.Removed);
            bool named = SoundGame.KnowsNames();
            foreach (var e in todo)
            {
                bool found;
                string why = null;
                try
                {
                    found = SoundFile.IsGuid(e.Spec.Sound) ? SoundGame.TryKeyFromId(e.Spec.Sound, out e.Key) : SoundGame.TryKey(e.Spec.Sound, out e.Key);
                }
                catch (Exception ex) { found = false; why = ex.GetType().Name + ": " + ex.Message; }
                if (found)
                {
                    e.Resolved = true;
                    changed = true;
                    continue;
                }
                if (!late && why == null) continue;
                e.Failed = true;
                changed = true;
                string reason = why != null ? "the game's sound system could not be asked for it (" + why + ")"
                    : SoundFile.IsGuid(e.Spec.Sound) ? "this game build has no sound with the ID " + e.Spec.Sound
                    : !named ? "this game build does not name its sounds, so name it by its ID in braces as the sound names switch writes it"
                    : "this game build has no sound named " + e.Spec.Sound + ". Check the name with the sound names switch";
                e.Handle.Status.SetUnavailable(reason);
                e.Mod.Log.Warning($"{(e.Shown != "code" ? e.Shown + ": " : "")}the sound {e.Spec.Sound} is not replaced: {reason}.");
            }
            if (changed) Reindex();
        }

        /// <summary>the index again, from every resolved replacement that is on, and each one's state</summary>
        internal static void Reindex()
        {
            var next = new Dictionary<SoundKey, List<SoundRule>>();
            lock (gate)
            {
                foreach (var e in entries)
                {
                    bool removed = e.Handle.Removed, modOff = e.Mod.Status.State == FeatureState.Off;
                    bool on = !removed && e.Handle.Enabled && !modOff;
                    e.Rule.On = on;
                    if (!e.Resolved || e.Failed) continue;
                    if (removed) e.Handle.Status.Set(FeatureState.Off, "it was removed");
                    else if (modOff) e.Handle.Status.Set(FeatureState.Off, e.Mod.Name + " is off");
                    else if (!e.Handle.Enabled) e.Handle.Status.Set(FeatureState.Off, "it is switched off");
                    else if (e.Handle.Status.State != FeatureState.Unavailable) e.Handle.Status.SetAvailable();
                    if (!on || removed) continue;
                    if (!next.TryGetValue(e.Key, out var list)) next[e.Key] = list = new List<SoundRule>();
                    list.Add(e.Rule);
                }
                index = next;
                Active = next.Count > 0 || Recording;
            }
        }

        /// <summary>the rules of one sound, or null. Main thread</summary>
        internal static List<SoundRule> RulesFor(SoundKey key) => index.TryGetValue(key, out var l) ? l : null;

        static readonly HashSet<string> ties = new HashSet<string>();

        internal static void WarnTie(SoundRule a, SoundRule b, string sound)
        {
            string key = sound + "\n" + a.ModName + "\n" + b.ModName;
            lock (ties) if (!ties.Add(key)) return;
            KitLog.Warning($"sounds: {a.ModName} and {b.ModName} both replace {sound} in the same way. {a.ModName}'s replacement is used, because it was registered later. A mod chooses with \"priority\".");
        }

        /// <summary>a replacement whose file the game's sound system refused: off for the session, with one line</summary>
        internal static void FileFailed(Entry e, string file, string why)
        {
            e.Handle.Status.SetUnavailable("the game's sound system cannot play " + Path.GetFileName(file) + " (" + why + ")");
            e.Mod.Log.WarningOnce("tk-soundfile:" + file, $"{(e.Shown != "code" ? e.Shown + ": " : "")}{Path.GetFileName(file)} cannot be played ({why}). The game's own sound plays instead.");
        }

        internal static void Played(Entry e)
        {
            lock (e.Handle.Gate) e.Handle.played++;
        }

        // ------------------------------------------------------------------------------------------ heard sounds
        static readonly Dictionary<string, HeardSound> heard = new Dictionary<string, HeardSound>(StringComparer.Ordinal);
        static readonly List<HeardSound> heardOrder = new List<HeardSound>();

        internal static void Heard(string sound, string id, SoundContext c, SoundRule rule)
        {
            string item = SoundRules.ItemName(c.Item);
            string key = id + "\n" + (item ?? "") + "\n" + (c.Surface ?? "") + "\n" + (c.Line ?? "");
            HeardSound h;
            bool first = false;
            lock (heard)
            {
                if (!heard.TryGetValue(key, out h))
                {
                    if (heardOrder.Count >= MaxHeard) return;
                    h = new HeardSound { Sound = sound, Id = id, Item = item, Surface = c.Surface, Line = c.Line, Level = c.Level };
                    heard[key] = h;
                    heardOrder.Add(h);
                    first = true;
                }
                h.Count++;
                h.ReplacedBy = rule?.ModName;
            }
            if (first && LogNames) KitLog.Info(SoundRules.HeardLine(sound, c, rule?.ModName));
        }

        internal static IReadOnlyList<HeardSound> HeardList()
        {
            lock (heard) return heardOrder.ToArray();
        }

        internal static void ClearHeard()
        {
            lock (heard)
            {
                heard.Clear();
                heardOrder.Clear();
            }
        }

        internal static IReadOnlyList<string> AllNames()
        {
            try { return SoundGame.SystemUp() ? SoundGame.AllNames() : new string[0]; }
            catch (Exception e)
            {
                KitLog.Debug("sounds: the names could not be listed: " + e.Message);
                return new string[0];
            }
        }
    }

    /// <summary>the per-frame part: names found, sounds started, followed, and finished</summary>
    internal sealed class SoundRunner : MonoBehaviour
    {
        float lastWarn = -100f;

        void Update()
        {
            try { SoundSystem.Tick(); }
            catch (Exception e)
            {
                if (Time.realtimeSinceStartup - lastWarn < 60f) return;
                lastWarn = Time.realtimeSinceStartup;
                KitLog.Warning("sounds: the sound runner failed: " + e.GetType().Name + ": " + e.Message);
                KitLog.Debug(e.ToString());
            }
        }
    }
}
