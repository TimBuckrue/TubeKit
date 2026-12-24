// The Sounds module's entry for sounds of a level's own (the level feature "motion" plays them, MotionSounds.Game.cs):
// a sound file of the package, opened from memory by the game's sound system and played in TubeKit's sound effects group
// under the game's master bus, the same group replaced sounds play in. So the game's volume settings govern it (the sound
// effects volume and the master volume), and the game's pause pauses it.
//
// What it honors of a Unity Audio Source: the clip, loop, volume, pitch, spatial blend (the sound system's 3D level),
// the minimum and maximum distance, logarithmic or linear rolloff, and spread. Not: the game's reverb and spatializer
// (replaced sounds do not get them either), Doppler, mixer groups, and effects. A file of more than 4 MB or 20 s streams
// from the sound system's copy, a shorter one is decoded once.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using FMODUnity;
using Footlong;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static partial class SoundGame
    {
        /// <summary>null when the game's sound system can play a level's sounds, else why not</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string LevelProbe()
        {
            if (!TubeFeatures.Sounds.IsAvailable) return "TubeKit's sounds are off (" + TubeFeatures.Sounds.Reason + ")";
            if (!RuntimeManager.IsInitialized) return "the game's sound system is not running";
            return null;
        }

        /// <summary>a sound file of a level opened in the sound system, or null with the reason</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static LevelVoice LevelSound(string name, byte[] bytes, out string why)
        {
            why = null;
            var info = SoundFile.Inspect(name, bytes, bytes.LongLength);
            if (info.Problem != null) { why = info.Problem; return null; }
            bool stream = bytes.LongLength > StreamBytes || info.Seconds > StreamSeconds || (info.Kind == AudioInfo.Ogg && bytes.LongLength > StreamBytes / 4);
            var ex = new FMOD.CREATESOUNDEXINFO { cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)), length = (uint)bytes.Length };
            var mode = FMOD.MODE.OPENMEMORY | (stream ? FMOD.MODE.CREATESTREAM : FMOD.MODE.CREATESAMPLE) | FMOD.MODE._3D | FMOD.MODE.LOOP_OFF;
            var r = RuntimeManager.CoreSystem.createSound(bytes, mode, ref ex, out var sound);
            if (r != FMOD.RESULT.OK) { why = "the game's sound system refused it (" + r + ")"; return null; }
            return new LevelVoice(sound, LengthOf(sound));
        }

        /// <summary>each frame while a level's sounds stand: the groups' volume from the game's settings, and the listener</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void LevelTick()
        {
            EnsureGroups();
            UpdateGroups();
            SyncListener();
        }

        /// <summary>true while the game is paused</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool LevelPaused() => Pause.IsPaused;

        /// <summary>one sound of a level: its file opened once, and the channel it plays on</summary>
        internal sealed class LevelVoice
        {
            FMOD.Sound sound;
            FMOD.Channel channel;
            bool hasSound, hasChannel, paused;
            internal readonly float Seconds;
            internal bool Loop;
            internal float Volume = 1f, Pitch = 1f, Spatial = 1f, Min = 1f, Max = 500f, Spread;
            internal bool Linear;
            /// <summary>where it plays: its node</summary>
            internal Transform At;
            /// <summary>how many times it was started</summary>
            internal int Starts;

            internal LevelVoice(FMOD.Sound s, float seconds)
            {
                sound = s;
                hasSound = true;
                Seconds = seconds;
            }

            /// <summary>plays it from its start, at its node, in TubeKit's sound effects group</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal bool Play()
            {
                if (!hasSound) return false;
                Stop();
                EnsureGroups();
                var r = RuntimeManager.CoreSystem.playSound(sound, groupsMade ? sfx : default, true, out channel);
                if (r != FMOD.RESULT.OK) return false;
                hasChannel = true;
                Starts++;
                bool is3D = Spatial > 0f;
                channel.setMode((Loop ? FMOD.MODE.LOOP_NORMAL : FMOD.MODE.LOOP_OFF) | (is3D
                    ? FMOD.MODE._3D | FMOD.MODE._3D_WORLDRELATIVE | (Linear ? FMOD.MODE._3D_LINEARROLLOFF : FMOD.MODE._3D_INVERSEROLLOFF)
                    : FMOD.MODE._2D));
                channel.setLoopCount(Loop ? -1 : 0);
                channel.setVolume(Volume);
                channel.setPitch(Pitch);
                if (is3D)
                {
                    channel.set3DMinMaxDistance(Min, Max);
                    channel.set3DLevel(Spatial);
                    channel.set3DSpread(Spread);
                    channel.set3DDopplerLevel(0f);
                    Place();
                    SyncListener();
                }
                paused = Pause.IsPaused;
                channel.setPaused(paused);
                return true;
            }

            void Place()
            {
                if (!hasChannel || At == null) return;
                var p = At.position.ToFMODVector();
                var v = default(FMOD.VECTOR);
                channel.set3DAttributes(ref p, ref v);
            }

            /// <summary>true while it plays (paused counts as playing)</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal bool Playing()
            {
                if (!hasChannel) return false;
                if (channel.isPlaying(out bool on) != FMOD.RESULT.OK || !on) { hasChannel = false; return false; }
                return true;
            }

            /// <summary>where it stands in its file, in milliseconds, or 0</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal uint Position() => Playing() && channel.getPosition(out uint ms, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK ? ms : 0u;

            /// <summary>each frame: it follows its node and the game's pause</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal void Tick(bool gamePaused)
            {
                if (!Playing()) return;
                if (gamePaused != paused)
                {
                    paused = gamePaused;
                    channel.setPaused(paused);
                }
                if (Spatial > 0f) Place();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            internal void Stop()
            {
                if (hasChannel) channel.stop();
                hasChannel = false;
            }

            /// <summary>stops it and frees its file in the sound system: the level goes</summary>
            [MethodImpl(MethodImplOptions.NoInlining)]
            internal void Release()
            {
                Stop();
                if (hasSound) sound.release();
                hasSound = false;
            }
        }
    }
}
