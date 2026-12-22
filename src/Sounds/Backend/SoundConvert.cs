// A replacement's definition (the public type a mod fills in) and its spec (the data the checks and the choice read),
// each from the other.
using System.Collections.Generic;
using System.IO;

namespace TubeKit.Backend
{
    internal static class SoundConvert
    {
        internal static SoundSpec ToSpec(SoundReplacementDefinition d)
        {
            var s = new SoundSpec
            {
                Sound = d.Sound != null ? d.Sound.Trim() : null,
                Line = d.Line,
                Mode = d.Mode == SoundReplaceMode.Layer ? SoundSpec.Layer : d.Mode == SoundReplaceMode.Mute ? SoundSpec.Mute : SoundSpec.Replace,
                VolumeMin = d.Volume, VolumeMax = d.VolumeTo ?? d.Volume,
                PitchMin = d.Pitch, PitchMax = d.PitchTo ?? d.Pitch,
                Loop = d.Loop == SoundLoop.Loop ? SoundSpec.LoopOn : d.Loop == SoundLoop.Once ? SoundSpec.LoopOff : SoundSpec.LoopAuto,
                MinDistance = d.MinDistance, MaxDistance = d.MaxDistance, Priority = d.Priority,
            };
            foreach (var f in d.Files) if (f != null) s.Files.Add(f.Replace('\\', '/'));
            foreach (var c in d.Clips) if (c != null) s.Clips++;
            Add(s.Items, d.Items);
            Add(s.Levels, d.Levels);
            Add(s.Surfaces, d.Surfaces);
            return s;
        }

        static void Add(List<string> into, List<string> from)
        {
            foreach (var x in from) if (x != null) into.Add(x.Trim());
        }

        /// <summary>a definition that says what the file's entry says, its files as paths from the mod's folder or full</summary>
        internal static SoundReplacementDefinition ToDefinition(SoundSpec s, string folder)
        {
            var d = new SoundReplacementDefinition
            {
                Sound = s.Sound,
                Line = s.Line,
                Mode = s.Mode == SoundSpec.Layer ? SoundReplaceMode.Layer : s.Mode == SoundSpec.Mute ? SoundReplaceMode.Mute : SoundReplaceMode.Replace,
                Volume = s.VolumeMin, VolumeTo = s.VolumeMax != s.VolumeMin ? s.VolumeMax : (float?)null,
                Pitch = s.PitchMin, PitchTo = s.PitchMax != s.PitchMin ? s.PitchMax : (float?)null,
                Loop = s.Loop == SoundSpec.LoopOn ? SoundLoop.Loop : s.Loop == SoundSpec.LoopOff ? SoundLoop.Once : SoundLoop.Auto,
                MinDistance = s.MinDistance, MaxDistance = s.MaxDistance, Priority = s.Priority,
            };
            foreach (var f in s.Files) d.Files.Add(Path.Combine(folder ?? "", f.Replace('/', Path.DirectorySeparatorChar)));
            d.Items.AddRange(s.Items);
            d.Levels.AddRange(s.Levels);
            d.Surfaces.AddRange(s.Surfaces);
            return d;
        }
    }
}
