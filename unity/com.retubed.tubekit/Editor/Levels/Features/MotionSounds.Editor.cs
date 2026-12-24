// TubeKit for Unity's part of a level's own sounds (the reading part is Editor\Shared\MotionSounds.cs): each plain Audio
// Source with a .wav or .ogg clip becomes a sound of the level, its file copied into the package under snd/. The game
// plays it through its own sound system, under its sound effects volume. The checks say what of an Audio Source the game
// cannot honor: each such setting is named in one note per source, and a clip in another format is an error.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class MotionFeature
    {
        void Sounds(LevelExport e, MotionPart part)
        {
            var sources = e.Find<AudioSource>();
            int count = 0;
            foreach (var src in sources)
            {
                var s = Sound(e, src);
                if (s == null) continue;
                if (++count > MostSounds)
                {
                    e.Error("The level has more than " + MostSounds + " Audio Sources with a clip. A level plays at most " + MostSounds + ". Remove some.", src);
                    return;
                }
                s.Index = part.Sounds.Count;
                part.Sounds.Add(s);
            }
        }

        LvlSound Sound(LevelExport e, AudioSource a)
        {
            var go = a.gameObject;
            int node = e.NodeIndex(go);
            if (node < 0) return null;
            if (!a.enabled) { e.Note("The Audio Source on " + go.name + " is off, so it is left out.", a); return null; }
            if (a.mute) { e.Note("The Audio Source on " + go.name + " is muted, so it is left out.", a); return null; }
            var clip = a.clip;
            if (clip == null) { e.Warning("The Audio Source on " + go.name + " has no clip, so it is left out. Set its Audio Generator to a .wav or .ogg clip.", a); return null; }
            string path = AssetDatabase.GetAssetPath(clip);
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext != ".wav" && ext != ".ogg")
            {
                e.Error("The clip " + clip.name + " of " + go.name + " is a " + (ext.Length > 0 ? ext : "generated") + " file. The game plays .wav and .ogg files: save it as .wav or .ogg.", clip);
                return null;
            }
            var s = new LvlSound
            {
                Node = node,
                File = "snd/" + AssetDatabase.AssetPathToGUID(path).Substring(0, 8) + "_" + ExportText.MakeId(Path.GetFileNameWithoutExtension(path)) + ext,
                PlayOnLoad = a.playOnAwake,
                Loop = a.loop,
                Volume = Mathf.Clamp01(a.volume),
                Pitch = Mathf.Clamp(Mathf.Abs(a.pitch), LowestPitch, HighestPitch),
                Spatial = Mathf.Clamp01(a.spatialBlend),
                MinDistance = Mathf.Max(0.01f, a.minDistance),
                MaxDistance = a.maxDistance,
                Rolloff = a.rolloffMode == AudioRolloffMode.Linear ? "linear" : "logarithmic",
                Spread = Mathf.Clamp(a.spread, 0f, 360f),
            };
            if (!(s.MaxDistance > s.MinDistance))
            {
                e.Error("The Audio Source on " + go.name + " has a Max Distance of " + ExportText.Num(a.maxDistance) + ", not above its Min Distance. Raise it.", a);
                return null;
            }
            var ignored = new List<string>();
            if (a.pitch < 0f) ignored.Add("a pitch below 0 (it plays forward)");
            else if (a.pitch < LowestPitch || a.pitch > HighestPitch) ignored.Add("a pitch outside 0.1 to 3 (it plays at " + ExportText.Num(s.Pitch) + ")");
            if (a.outputAudioMixerGroup != null) ignored.Add("its mixer group");
            if (!Mathf.Approximately(a.reverbZoneMix, 1f)) ignored.Add("its Reverb Zone Mix");
            if (a.rolloffMode == AudioRolloffMode.Custom) ignored.Add("its custom rolloff (it fades as Logarithmic)");
            if (a.spatialize) ignored.Add("Spatialize");
            if (a.dopplerLevel > 1f) ignored.Add("its Doppler Level");
            if (go.GetComponent<AudioLowPassFilter>() != null || go.GetComponent<AudioHighPassFilter>() != null || go.GetComponent<AudioEchoFilter>() != null
                || go.GetComponent<AudioDistortionFilter>() != null || go.GetComponent<AudioReverbFilter>() != null || go.GetComponent<AudioChorusFilter>() != null)
                ignored.Add("its audio filters");
            if (ignored.Count > 0)
                e.Note("The game plays the Audio Source on " + go.name + " without " + ExportText.List(ignored) + ". It has no game reverb or Doppler either: bake room tone into the file.", a);
            byte[] bytes = null;
            try
            {
                var info = new FileInfo(Path.GetFullPath(path));
                if (info.Length > LevelFiles.MostFileBytes)
                {
                    e.Error("The clip " + clip.name + " is larger than 160 MB. Shorten it, or save it as .ogg.", clip);
                    return null;
                }
                s.Bytes = info.Length;
                if (e.Building) bytes = File.ReadAllBytes(info.FullName);
            }
            catch (Exception x)
            {
                e.Error("The clip " + clip.name + " could not be read: " + x.Message, clip);
                return null;
            }
            if (bytes != null) e.Build.AddFile(s.File, bytes);
            return s;
        }

        static void WriteSounds(JsonOut.Obj o, MotionPart part)
        {
            if (part.Sounds.Count == 0) return;
            var list = new JsonOut.Arr();
            foreach (var s in part.Sounds)
            {
                var so = new JsonOut.Obj();
                so.Add("node", JsonOut.Int(s.Node));
                so.Add("file", JsonOut.Text(s.File));
                if (s.PlayOnLoad) so.Add("playOnLoad", JsonOut.Bool(true));
                if (s.Loop) so.Add("loop", JsonOut.Bool(true));
                if (s.Volume != 1f) so.Add("volume", JsonOut.Num(s.Volume));
                if (s.Pitch != 1f) so.Add("pitch", JsonOut.Num(s.Pitch));
                if (s.Spatial != 1f) so.Add("spatial", JsonOut.Num(s.Spatial));
                if (s.MinDistance != 1f) so.Add("minDistance", JsonOut.Num(s.MinDistance));
                if (s.MaxDistance != 500f) so.Add("maxDistance", JsonOut.Num(s.MaxDistance));
                if (s.Rolloff != "logarithmic") so.Add("rolloff", JsonOut.Text(s.Rolloff));
                if (s.Spread != 0f) so.Add("spread", JsonOut.Num(s.Spread));
                list.Add(so);
            }
            o.Add("sounds", list);
        }

        internal override string OlderTubeKit(LvlLevel l)
        {
            var part = l.Parts.Get<MotionPart>();
            return part != null && part.Sounds.Count > 0 ? "builds it without its own sounds" : null;
        }
    }
}
