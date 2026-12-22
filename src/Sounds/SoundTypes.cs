using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit
{
    /// <summary>What a replacement does with the game's sound.</summary>
    public enum SoundReplaceMode
    {
        /// <summary>Plays the replacement in place of the game's sound.</summary>
        Replace = 0,

        /// <summary>Plays the replacement and the game's sound together.</summary>
        Layer = 1,

        /// <summary>Plays nothing: the game's sound is silent where the replacement fits.</summary>
        Mute = 2,
    }

    /// <summary>Whether a replacement plays once or loops until the game stops it.</summary>
    public enum SoundLoop
    {
        /// <summary>Loops when the game's own sound loops, and plays once when it plays once. The default.</summary>
        Auto = 0,

        /// <summary>Always loops, until the game stops its sound.</summary>
        Loop = 1,

        /// <summary>Always plays once.</summary>
        Once = 2,
    }

    /// <summary>
    /// One of the game's sounds replaced by sound files of the mod's own, everywhere or only on some items, in some
    /// levels, on some surfaces, or for one voice line. Give it to <see cref="ModSounds.Replace(SoundReplacementDefinition)"/>,
    /// or write it in <c>sounds.json</c> (docs\SOUNDS.md).
    /// </summary>
    /// <example>
    /// <code>
    /// // the mod's own pistol gets a shot of its own. Every other gun keeps the game's
    /// var shot = new SoundReplacementDefinition { Sound = "event:/...", Volume = 0.9f, PitchTo = 1.05f, Pitch = 0.95f };
    /// shot.Files.Add("sounds/shot1.wav");
    /// shot.Files.Add("sounds/shot2.wav");
    /// shot.Items.Add("own:MyPistol");
    /// mod.Sounds.Replace(shot);
    /// </code>
    /// </example>
    public sealed class SoundReplacementDefinition
    {
        /// <summary>
        /// The game's sound, as the game names it ("event:/" and the rest, as the sound names switch writes it in the log),
        /// or its ID in braces. Required.
        /// </summary>
        public string Sound { get; set; }

        /// <summary>
        /// Sound files, .wav or .ogg, relative to the mod's folder (or full paths). One is picked at random each time the
        /// sound plays, never the same one twice in a row when there are three or more.
        /// </summary>
        public List<string> Files { get; } = new List<string>();

        /// <summary>Sounds made in code, picked at random together with <see cref="Files"/>.</summary>
        public List<AudioClip> Clips { get; } = new List<AudioClip>();

        /// <summary>
        /// Only on these items: <c>own:&lt;id&gt;</c> for the mod's own item, a game item's ID such as "G17Gen3", or a
        /// content ID. Empty: on every item, and where no item is involved.
        /// </summary>
        public List<string> Items { get; } = new List<string>();

        /// <summary>Only in these levels: a level's ID, such as "Sandbox_IndoorRange", or its content ID. Empty: everywhere.</summary>
        public List<string> Levels { get; } = new List<string>();

        /// <summary>Only for impacts on these surfaces, by the game's surface sound names such as "Metal". Empty: every surface.</summary>
        public List<string> Surfaces { get; } = new List<string>();

        /// <summary>Only for this voice line, by its key as the sound names switch writes it. Null: every line.</summary>
        public string Line { get; set; }

        /// <summary>Replace the game's sound, play both, or mute it. Default <see cref="SoundReplaceMode.Replace"/>.</summary>
        public SoundReplaceMode Mode { get; set; } = SoundReplaceMode.Replace;

        /// <summary>The volume, from 0 to 4, where 1 is the file as it is. Default 1.</summary>
        public float Volume { get; set; } = 1f;

        /// <summary>When set, the volume is picked at random from <see cref="Volume"/> to this, each time.</summary>
        public float? VolumeTo { get; set; }

        /// <summary>The pitch, from 0.25 to 4, where 1 is the file as it is. Default 1.</summary>
        public float Pitch { get; set; } = 1f;

        /// <summary>When set, the pitch is picked at random from <see cref="Pitch"/> to this, each time.</summary>
        public float? PitchTo { get; set; }

        /// <summary>Whether it loops. Default <see cref="SoundLoop.Auto"/>: as the game's own sound does.</summary>
        public SoundLoop Loop { get; set; } = SoundLoop.Auto;

        /// <summary>The distance in meters within which it is at full volume. Null: the game's sound's own.</summary>
        public float? MinDistance { get; set; }

        /// <summary>The distance in meters at which it can no longer be heard. Null: the game's sound's own.</summary>
        public float? MaxDistance { get; set; }

        /// <summary>
        /// Which of two replacements of the same sound wins when both fit with the same number of kinds of scope: the
        /// higher number. Default 0. With the same number, the one registered last wins.
        /// </summary>
        public int Priority { get; set; }

        /// <summary>A copy, so a registered replacement never changes when the definition is changed later.</summary>
        /// <returns>A new definition with the same values.</returns>
        public SoundReplacementDefinition Copy()
        {
            var c = new SoundReplacementDefinition
            {
                Sound = Sound, Line = Line, Mode = Mode, Volume = Volume, VolumeTo = VolumeTo, Pitch = Pitch, PitchTo = PitchTo,
                Loop = Loop, MinDistance = MinDistance, MaxDistance = MaxDistance, Priority = Priority,
            };
            c.Files.AddRange(Files);
            c.Clips.AddRange(Clips);
            c.Items.AddRange(Items);
            c.Levels.AddRange(Levels);
            c.Surfaces.AddRange(Surfaces);
            return c;
        }

        /// <summary>The sound and its scope, for a log line.</summary>
        public override string ToString()
        {
            var parts = new List<string> { Sound ?? "(no sound)" };
            if (Items.Count > 0) parts.Add("items " + string.Join(", ", Items.ToArray()));
            if (Levels.Count > 0) parts.Add("levels " + string.Join(", ", Levels.ToArray()));
            if (Surfaces.Count > 0) parts.Add("surfaces " + string.Join(", ", Surfaces.ToArray()));
            if (Line != null) parts.Add("line " + Line);
            return string.Join(", ", parts.ToArray());
        }
    }

    /// <summary>
    /// A registered replacement. Its <see cref="Status"/> is <see cref="FeatureState.Waiting"/> until the game's sound
    /// system is up and the sound's name is found, then <see cref="FeatureState.Available"/>, or
    /// <see cref="FeatureState.Unavailable"/> with the reason (no such sound in this game build, a file that cannot be
    /// played), or <see cref="FeatureState.Off"/> while it or its mod is switched off.
    /// </summary>
    public sealed class SoundReplacement
    {
        internal readonly object Gate = new object();
        bool enabled = true;
        internal int played;
        internal Action<SoundReplacement> OnChanged;

        internal SoundReplacement(TubeMod mod, SoundReplacementDefinition definition, string source)
        {
            Mod = mod;
            Definition = definition;
            Source = source;
            Status = new Feature("Sound " + (definition.Sound ?? "(no sound)"), FeatureState.Waiting, "the game's sound system is not up yet");
        }

        /// <summary>The mod it belongs to.</summary>
        public TubeMod Mod { get; }

        /// <summary>The definition, as it was registered. Changing it has no effect.</summary>
        public SoundReplacementDefinition Definition { get; }

        /// <summary>Where it came from: "code", or the sounds.json file and its entry, such as "sounds.json replace[2]".</summary>
        public string Source { get; }

        /// <summary>Whether it works, and why not.</summary>
        public Feature Status { get; }

        /// <summary>
        /// On by default. Off: the game's own sound plays again where this replacement fitted, until it is turned on again.
        /// Safe on the main thread at any time.
        /// </summary>
        public bool Enabled
        {
            get { lock (Gate) return enabled; }
            set
            {
                lock (Gate)
                {
                    if (enabled == value) return;
                    enabled = value;
                }
                OnChanged?.Invoke(this);
            }
        }

        /// <summary>How many times it has played in place of, or with, the game's sound in this session.</summary>
        public int TimesPlayed { get { lock (Gate) return played; } }

        /// <summary>Takes it out for good. The game's own sound plays again where it fitted.</summary>
        public void Remove()
        {
            lock (Gate)
            {
                if (Removed) return;
                Removed = true;
                enabled = false;
            }
            OnChanged?.Invoke(this);
        }

        internal bool Removed;

        /// <summary>The sound, its scope, and its state, for a log line.</summary>
        public override string ToString() => Definition + ": " + Status.State + (Status.Reason.Length > 0 ? " (" + Status.Reason + ")" : "");
    }

    /// <summary>A game sound heard while <see cref="TubeSounds.Recording"/> was on, with what it played on.</summary>
    public sealed class HeardSound
    {
        internal HeardSound() { }

        /// <summary>The sound's name ("event:/" and the rest), or its ID in braces when the game build names none.</summary>
        public string Sound { get; internal set; }

        /// <summary>The sound's ID in braces.</summary>
        public string Id { get; internal set; }

        /// <summary>
        /// The item it played on, as a replacement names it: a game item's ID such as "G17Gen3", or a content ID. Null
        /// when the game played it on no item.
        /// </summary>
        public string Item { get; internal set; }

        /// <summary>The surface sound name of an impact, such as "Metal", or null.</summary>
        public string Surface { get; internal set; }

        /// <summary>The voice line's key, or null.</summary>
        public string Line { get; internal set; }

        /// <summary>The content ID of the level it was first heard in, or null.</summary>
        public string Level { get; internal set; }

        /// <summary>How many times it was heard with this item, surface, and line.</summary>
        public int Count { get; internal set; }

        /// <summary>The name of the mod whose replacement played the last time, or null when the game's own sound played.</summary>
        public string ReplacedBy { get; internal set; }

        /// <summary>One line: the sound, the item, the surface, and the line.</summary>
        public override string ToString() =>
            Sound + (Item != null ? ", on " + Item : "") + (Surface != null ? ", surface " + Surface : "") + (Line != null ? ", line " + Line : "") +
            " (" + Count + (Count == 1 ? " time" : " times") + (ReplacedBy != null ? ", replaced by " + ReplacedBy : "") + ")";
    }
}
