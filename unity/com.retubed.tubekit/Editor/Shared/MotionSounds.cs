// COPY of src\Levels\Features\Motion\MotionSounds.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The level feature "motion"'s sounds of a level's own: its part of levels.json, shared by every reader. In Unity they are
// plain Audio Sources with a clip. The game plays them through its own sound system, under its sound effects volume.
//
// A level's field "sounds": { node, file, playOnLoad, loop, volume, pitch, spatial, minDistance, maxDistance, rolloff,
// spread }.
//   file         a .wav or .ogg file of the package, such as snd/Alarm.wav
//   playOnLoad   it plays when the level loads, and again whenever its node is shown (Unity's Play On Awake). false
//   loop         false
//   volume       0 to 1, default 1
//   pitch        0.1 to 3, default 1. The game's slow motion does not change it
//   spatial      0 (the same everywhere) to 1 (placed at its node), default 1: Unity's Spatial Blend
//   minDistance  above 0, default 1: full volume within it
//   maxDistance  above minDistance, default 500
//   rolloff      logarithmic (default) or linear: how it fades between the two
//   spread       0 to 360 degrees, default 0
// A node has at most one sound. A file that is missing or too large is a warning, and that sound is left out: the level
// is fine without it, so minReader stays 1 for sounds alone.
using System;
using System.Collections.Generic;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        internal const int MostSounds = 64;
        internal const float LowestPitch = 0.1f, HighestPitch = 3f;
        internal static readonly string[] Rolloffs = { "logarithmic", "linear" };
        internal const string DoPlaySound = "playSound", DoStopSound = "stopSound";
        /// <summary>the words that play the node's sound, so the node needs one</summary>
        internal static readonly string[] SoundWords = { DoPlaySound, DoStopSound };

        static void ReadSounds(LevelRead r, JValue v, MotionPart part)
        {
            var list = LevelReader.OptList(v, "sounds", "sounds");
            if (list.Count > MostSounds)
                throw new LevelReader.Mistake("sounds", "a level has at most " + MostSounds + " sounds, and this one has " + list.Count + ".");
            for (int i = 0; i < list.Count; i++)
            {
                string p = "sounds[" + i + "]";
                var o = list[i];
                LevelReader.Obj(o, p);
                var s = new LvlSound { Index = i, Node = LevelReader.ReqInt(o, "node", p + ".node", 0, int.MaxValue) };
                var fv = LevelReader.Need(o, "file", p + ".file");
                if (fv.Kind != JKind.String || !PackageReader.SafePath(fv.String) ||
                    !(fv.String.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || fv.String.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)))
                    throw new LevelReader.Mistake(p + ".file", "must be a .wav or .ogg file inside the package, with forward slashes.");
                s.File = fv.String;
                s.PlayOnLoad = LevelReader.OptBool(o, "playOnLoad", p + ".playOnLoad", false);
                s.Loop = LevelReader.OptBool(o, "loop", p + ".loop", false);
                s.Volume = LevelReader.OptNum(o, "volume", p + ".volume", 0f, 1f, 1f);
                s.Pitch = LevelReader.OptNum(o, "pitch", p + ".pitch", LowestPitch, HighestPitch, 1f);
                s.Spatial = LevelReader.OptNum(o, "spatial", p + ".spatial", 0f, 1f, 1f);
                s.MinDistance = LevelReader.OptNum(o, "minDistance", p + ".minDistance", 0f, float.MaxValue, 1f, true);
                s.MaxDistance = LevelReader.OptNum(o, "maxDistance", p + ".maxDistance", 0f, float.MaxValue, 500f, true);
                if (!(s.MaxDistance > s.MinDistance)) throw new LevelReader.Mistake(p + ".maxDistance", "must be above minDistance, " + LevelReader.F(s.MinDistance) + ".");
                var rv = o.Get("rolloff");
                s.Rolloff = rv == null || rv.IsNull ? Rolloffs[0] : LevelReader.Enum(rv, p + ".rolloff", Rolloffs);
                s.Spread = LevelReader.OptNum(o, "spread", p + ".spread", 0f, 360f, 0f);
                if (r.ChecksFiles)
                {
                    long size = r.FileSize(s.File);
                    if (size < 0) { r.Warn(p + ".file", "the file " + s.File + " is missing, so this sound is left out."); continue; }
                    if (size > LevelFiles.MostFileBytes) { r.Warn(p + ".file", "the file " + s.File + " is larger than 160 MB, so this sound is left out."); continue; }
                    s.Bytes = size;
                }
                part.Sounds.Add(s);
            }
        }

        static void CheckSounds(LvlLevel l, MotionPart part)
        {
            var on = new Dictionary<int, int>();
            foreach (var s in part.Sounds)
            {
                string p = "sounds[" + s.Index + "]";
                if (s.Node >= l.Nodes.Count) throw new LevelReader.Mistake(p + ".node", "must be the index of a node.");
                if (on.TryGetValue(s.Node, out int other)) throw new LevelReader.Mistake(p + ".node", "nodes[" + s.Node + "] has a sound already, sounds[" + other + "].");
                on[s.Node] = s.Index;
            }
        }

        /// <summary>the sound on the node, or null</summary>
        internal static LvlSound SoundOn(MotionPart part, int node)
        {
            foreach (var s in part.Sounds) if (s.Node == node) return s;
            return null;
        }

        static void DigestSounds(StringBuilder sb, MotionPart part)
        {
            foreach (var s in part.Sounds)
                sb.Append("\n sound ").Append(s.Node).Append(' ').Append(s.File).Append(' ').Append(s.PlayOnLoad ? "onload" : "-").Append(' ').Append(s.Loop ? "loop" : "-")
                  .Append(' ').Append(N(s.Volume)).Append(' ').Append(N(s.Pitch)).Append(' ').Append(N(s.Spatial)).Append(' ').Append(N(s.MinDistance))
                  .Append(' ').Append(N(s.MaxDistance)).Append(' ').Append(s.Rolloff).Append(' ').Append(N(s.Spread));
        }
    }

    /// <summary>a sound of the level's own, on its node</summary>
    internal sealed class LvlSound
    {
        /// <summary>its place in the file's list, for messages</summary>
        internal int Index;
        internal int Node;
        internal string File, Rolloff = "logarithmic";
        internal bool PlayOnLoad, Loop;
        internal float Volume = 1f, Pitch = 1f, Spatial = 1f, MinDistance = 1f, MaxDistance = 500f, Spread;
        /// <summary>the file's size, when files were checked, else 0</summary>
        internal long Bytes;
    }
}
