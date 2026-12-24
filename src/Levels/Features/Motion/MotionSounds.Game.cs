// A level's own sounds (the level feature "motion"; MotionSounds.cs reads them): their files are read from the package on
// a worker from BeforeNodes (LevelContext.ReadFiles), opened in the game's sound system in AfterNodes, and played through
// the Sounds module's entry for them (SoundGame.LevelVoice), so the game's volume settings and pause govern them. As a
// Unity Audio Source does: one that plays on load plays when the level is shown, and again whenever its node is shown;
// it stops when its node is hidden. A sound path the game lacks turns off the level's sounds alone, with one warning.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Backend
{
    internal sealed partial class LevelMotion
    {
        /// <summary>the longest the files of a level's sounds may take to read, in seconds of the black view</summary>
        internal const float SoundReadSeconds = 30f;

        readonly List<Voice> voices = new List<Voice>();
        LevelFiles.Read soundRead;
        static string soundsOff;
        static bool soundsProbed;

        /// <summary>BeforeNodes: starts reading the sounds' files</summary>
        internal void StartSounds()
        {
            var part = level != null ? level.Parts.Get<MotionPart>() : null;
            if (part == null || part.Sounds.Count == 0) return;
            if (!soundsProbed)
            {
                soundsProbed = true;
                try { soundsOff = SoundGame.LevelProbe(); }
                catch (Exception e) { soundsOff = e.GetType().Name + ": " + e.Message; }
            }
            if (soundsOff != null)
            {
                c.Log.WarningOnce("sounds-off", "the level's own sounds are off: " + soundsOff.TrimEnd('.') + ". The rest of the level plays.");
                return;
            }
            var paths = new List<string>();
            foreach (var s in part.Sounds) if (!paths.Contains(s.File)) paths.Add(s.File);
            try { soundRead = c.ReadFiles(paths); }
            catch (Exception e) { c.Log.Warning($"the level's own sounds are left out: their files could not be read ({e.GetType().Name}: {e.Message})."); }
        }

        /// <summary>AfterNodes, after Bind: opens each sound's file in the sound system</summary>
        internal IEnumerator BindSounds()
        {
            if (soundRead == null || !bound) yield break;
            Dictionary<string, byte[]> files = null;
            yield return c.WaitFiles(soundRead, SoundReadSeconds, f => files = f);
            soundRead = null;
            var part = level.Parts.Get<MotionPart>();
            foreach (var s in part.Sounds)
            {
                var go = nodes[s.Node];
                if (go == null || files == null || !files.TryGetValue(s.File, out var bytes)) continue;
                SoundGame.LevelVoice v = null;
                string why;
                try { v = SoundGame.LevelSound(s.File, bytes, out why); }
                catch (Exception e) { why = e.GetType().Name + ": " + e.Message; }
                if (v == null) { c.Log.Warning($"the sound {s.File} of {go.name} is left out: {why}."); continue; }
                v.Loop = s.Loop;
                v.Volume = s.Volume;
                v.Pitch = s.Pitch;
                v.Spatial = s.Spatial;
                v.Min = s.MinDistance;
                v.Max = s.MaxDistance;
                v.Linear = s.Rolloff == "linear";
                v.Spread = s.Spread;
                v.At = go.transform;
                voices.Add(new Voice { V = v, S = s, Go = go });
            }
            if (voices.Count > 0)
            {
                c.OnLeaving(ReleaseSounds);
                c.Log.Verbose($"{voices.Count} sounds of its own");
            }
        }

        void ReleaseSounds()
        {
            foreach (var v in voices)
                try { v.V.Release(); } catch (Exception) { }
            voices.Clear();
        }

        /// <summary>the level is shown or put back: the sounds that play on load play, where their node is shown</summary>
        void SoundsLoaded()
        {
            foreach (var v in voices)
            {
                v.V.Stop();
                v.WasShown = v.Go != null && v.Go.activeInHierarchy;
                if (v.S.PlayOnLoad && v.WasShown) Start(v);
            }
        }

        void Start(Voice v)
        {
            try
            {
                if (v.V.Play()) Note("sound plays " + v.S.Node + " " + v.Go.name);
            }
            catch (Exception e) { c.Log.Warning($"the sound of {v.Go.name} could not play: {e.GetType().Name}: {e.Message}"); }
        }

        /// <summary>each frame, the pause too: the volume settings, the listener, the nodes shown and hidden, the pause</summary>
        void SoundsTick()
        {
            if (voices.Count == 0 || !running) return;
            bool paused = false;
            try
            {
                SoundGame.LevelTick();
                paused = SoundGame.LevelPaused();
            }
            catch (Exception) { }
            foreach (var v in voices)
            {
                bool shown = v.Go != null && v.Go.activeInHierarchy;
                if (shown != v.WasShown)
                {
                    v.WasShown = shown;
                    if (!shown) { v.V.Stop(); Note("sound stops " + v.S.Node + " (hidden)"); }
                    else if (v.S.PlayOnLoad) Start(v);
                }
                v.V.Tick(paused);
            }
        }

        /// <summary>the actions playSound and stopSound</summary>
        void SoundDo(int node, bool play)
        {
            foreach (var v in voices)
            {
                if (v.S.Node != node) continue;
                if (!play) { v.V.Stop(); Note("sound stops " + node); }
                else if (v.Go.activeInHierarchy) Start(v);
            }
        }

        /// <summary>for the self-tests: whether the node's sound plays, how often it was started, and where it stands in its file</summary>
        internal bool SoundPlaying(int node, out int starts, out uint ms)
        {
            starts = 0;
            ms = 0;
            foreach (var v in voices)
            {
                if (v.S.Node != node) continue;
                starts = v.V.Starts;
                ms = v.V.Position();
                return v.V.Playing();
            }
            return false;
        }

        /// <summary>how many sounds of its own the level opened</summary>
        internal int SoundCount => voices.Count;

        sealed class Voice
        {
            internal SoundGame.LevelVoice V;
            internal LvlSound S;
            internal GameObject Go;
            internal bool WasShown;
        }
    }
}
