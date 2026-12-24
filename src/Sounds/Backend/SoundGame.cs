// The game side of sound replacement. Every sound effect, voice line, and most UI sounds of the game go through one
// method, Audio.PlaySound(EventReference, SoundParams): the two other overloads build a SoundParams and call it. A
// prefix on it looks up the sound's GUID in the rule index (SoundSystem) and, when a replacement fits, plays the
// replacement through the game's own sound system (its core sound API, in two channel groups of TubeKit's under the
// master bus) and hands the caller an IPlayingSound of TubeKit's, so a caller that pauses, stops, or waits for the
// sound works with the replacement as with the game's own. The game's music (MusicController, MusicIntensityController),
// its ambience playlist (SoundZoneController), StudioEventEmitter components in scenes, and the one direct
// RuntimeManager.PlayOneShot (PauseMenu) do not go through Audio.PlaySound and are not replaced.
//
// What a replacement keeps of the game's sound: its place (the SoundParams' Transform, followed each frame, or its
// WorldPos), the delay of sound over distance (343 m/s, as Audio.PlaySound defers), its minimum and maximum distance
// (the event's description), 2D or 3D, looping or not (EventDescription.isOneshot), the occlusion the game computes for
// its occlusion group (Audio.GetOcclusionFromPlayer, applied as the channel's 3D occlusion), the pause of the game
// (Pause.GamePaused, unless ContinuePlayingWhilePaused), and the volume settings: the master bus is its parent, and the
// sound effects VCA's volume (the dialog VCA's for a voice line, a sound with a line key) is set on TubeKit's groups each
// frame. Not kept: the game's spatializer (direction comes from the sound system's own 3D panning), the reverb send, and
// the parameters the game sets on the event (intensity, surface, tail class); an impact's intensity sets the volume.
//
// Game side: Audio (PlaySound, GetOcclusionFromPlayer, private _busMaster, _vcaSoundEffects, _vcaDialog), Singleton<T>.I,
// SoundParams (Transform, WorldPos, SkipDistanceDelay, AdditionalDelay, OcclusionGroup, OcclusionInterval,
// ContinuePlayingWhilePaused, UserData), SoundParamsObjectImpact (Intensity, SurfaceType), SoundParamsProjectileImpact
// (Intensity), IPlayingSound, SoundState, AudioOcclusionGroup, Pause (GamePaused, GameUnpaused, IsPaused), Player.Head,
// SerializableObjectRoot.ItemDef, InteractionHand.HoldingInteractable. The sound system's Unity layer: RuntimeManager (IsInitialized,
// CoreSystem, StudioSystem, GetEventDescription), EventReference, EventNotFoundException, RuntimeUtils.ToFMODVector.
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using FMODUnity;
using Footlong;
using Footlong.Serialization;
using HarmonyLib;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static partial class SoundGame
    {
        const float SpeedOfSound = 343f;
        const long StreamBytes = 4L * 1024 * 1024;
        const double StreamSeconds = 20.0;
        static Harmony harmony;
        static readonly List<Playing> playing = new List<Playing>();
        static readonly Dictionary<SoundKey, EventInfo> events = new Dictionary<SoundKey, EventInfo>();
        static readonly Dictionary<SoundKey, string> names = new Dictionary<SoundKey, string>();
        static FMOD.ChannelGroup sfx, dx;
        static bool groupsTried, groupsMade, parentIsBus;
        static FieldInfo busField, vcaSfxField, vcaDxField;
        static int failures;

        // ------------------------------------------------------------------------------------------ start
        /// <summary>from SoundsBoot: every game member the module names, by touching it. Null when all are there</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Probe()
        {
            var m = typeof(global::Audio).GetMethod("PlaySound", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(EventReference), typeof(SoundParams) }, null);
            if (m == null || m.ReturnType != typeof(IPlayingSound)) return "Audio.PlaySound(EventReference, SoundParams)";
            if (typeof(global::Audio).GetMethod("GetOcclusionFromPlayer", new[] { typeof(Vector3), typeof(AudioOcclusionGroup) }) == null) return "Audio.GetOcclusionFromPlayer";
            foreach (var f in new[] { "Transform", "WorldPos", "SkipDistanceDelay", "AdditionalDelay", "OcclusionGroup", "OcclusionInterval", "ContinuePlayingWhilePaused", "UserData" })
                if (typeof(SoundParams).GetField(f) == null) return "SoundParams." + f;
            if (typeof(SoundParamsObjectImpact).GetField("SurfaceType") == null || typeof(SoundParamsObjectImpact).GetField("Intensity") == null) return "SoundParamsObjectImpact.SurfaceType";
            if (typeof(SoundParamsProjectileImpact).GetField("Intensity") == null) return "SoundParamsProjectileImpact.Intensity";
            if (typeof(Pause).GetEvent("GamePaused") == null || typeof(Pause).GetEvent("GameUnpaused") == null) return "Pause.GamePaused";
            const BindingFlags inst = BindingFlags.NonPublic | BindingFlags.Instance;
            busField = typeof(global::Audio).GetField("_busMaster", inst);
            vcaSfxField = typeof(global::Audio).GetField("_vcaSoundEffects", inst);
            vcaDxField = typeof(global::Audio).GetField("_vcaDialog", inst);
            if (vcaSfxField == null || vcaSfxField.FieldType != typeof(FMOD.Studio.VCA))
                KitLog.Warning("sounds: the game's sound effects volume is not where TubeKit knows it, so replaced sounds play at full volume whatever the setting.");
            return null;
        }

        /// <summary>the prefix on Audio.PlaySound and the pause handlers. Null when they went in, else what failed</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Install()
        {
            var target = typeof(global::Audio).GetMethod("PlaySound", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(EventReference), typeof(SoundParams) }, null);
            if (target == null) return "Audio.PlaySound(EventReference, SoundParams) was not found";
            harmony = new Harmony(TubeKitInfo.Guid + "/Sounds");
            try
            {
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(SoundGame).GetMethod(nameof(Prefix), BindingFlags.Static | BindingFlags.NonPublic)));
                Pause.GamePaused += OnGamePaused;
                Pause.GameUnpaused += OnGameUnpaused;
            }
            catch (Exception)
            {
                try { harmony.UnpatchSelf(); } catch (Exception) { }
                throw;
            }
            return null;
        }

        // ------------------------------------------------------------------------------------------ the prefix
        static bool Prefix(EventReference __0, SoundParams __1, ref IPlayingSound __result)
        {
            if (!SoundSystem.Active || __1 == null) return true;
            try { return Decide(__0, __1, ref __result); }
            catch (Exception e)
            {
                if (++failures <= 3)
                {
                    KitLog.Warning("sounds: a game sound could not be looked at (" + e.GetType().Name + ": " + e.Message + "). The game's own sound plays.");
                    KitLog.Debug(e.ToString());
                }
                return true;
            }
        }

        static bool Decide(EventReference e, SoundParams p, ref IPlayingSound result)
        {
            if (!Host.IsMainThread || e.IsNull) return true;
            var g = e.Guid;
            var key = new SoundKey(g.Data1, g.Data2, g.Data3, g.Data4);
            var rules = SoundSystem.RulesFor(key);
            bool rec = SoundSystem.Recording;
            if (rules == null && !rec) return true;
            var ctx = Context(p);
            SoundRule rule = null;
            if (rules != null)
            {
                rule = SoundRules.Choose(rules, ctx, out var a, out var b);
                if (a != null) SoundSystem.WarnTie(a, b, NameOf(key, g));
            }
            IPlayingSound mine = null;
            if (rule != null) mine = Play((SoundSystem.Entry)rule.Owner, rule, key, g, p);
            if (rec) SoundSystem.Heard(NameOf(key, g), IdOf(g), ctx, mine != null ? rule : null);
            if (mine == null) return true;
            SoundSystem.Played((SoundSystem.Entry)rule.Owner);
            if (rule.Spec.Mode == SoundSpec.Layer) return true;
            result = mine;
            return false;
        }

        static SoundContext Context(SoundParams p)
        {
            var c = new SoundContext { Line = p.UserData as string };
            if (p is SoundParamsObjectImpact oi) c.Surface = oi.SurfaceType.ToString();
            try { c.Level = TubeGame.CurrentScene?.ContentId; } catch (Exception) { }
            c.Item = ItemOf(p.Transform);
            return c;
        }

        /// <summary>
        /// the content ID of the item a sound plays on: the save component above its transform. A sound on a hand (a grab)
        /// is on the item the hand holds. Null for a sound on no item
        /// </summary>
        static string ItemOf(Transform t)
        {
            if (t == null) return null;
            var sor = t.GetComponentInParent<SerializableObjectRoot>(true);
            if (sor == null)
            {
                var hand = t.GetComponentInParent<InteractionHand>(true);
                var held = hand != null ? hand.HoldingInteractable : null;
                if (held != null) sor = held.GetComponentInParent<SerializableObjectRoot>(true);
            }
            if (sor == null) return null;
            string id = sor.ItemDef.RefId;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        static string IdOf(FMOD.GUID g) => ((Guid)g).ToString("B");

        /// <summary>"event:/..." when the game's sound system knows names, else the ID in braces</summary>
        static string NameOf(SoundKey key, FMOD.GUID g)
        {
            if (names.TryGetValue(key, out var n)) return n;
            string path = null;
            try { if (RuntimeManager.StudioSystem.lookupPath(g, out var p) == FMOD.RESULT.OK && !string.IsNullOrEmpty(p)) path = p; }
            catch (Exception) { }
            n = path ?? IdOf(g);
            names[key] = n;
            return n;
        }

        // ------------------------------------------------------------------------------------------ the event's own values
        sealed class EventInfo
        {
            internal bool Is3D = true, Loops;
            internal float Min = 1f, Max = 30f, Seconds;
        }

        static EventInfo InfoOf(SoundKey key, FMOD.GUID g)
        {
            if (events.TryGetValue(key, out var i)) return i;
            i = new EventInfo();
            try
            {
                var d = RuntimeManager.GetEventDescription(g);
                if (d.isValid())
                {
                    if (d.is3D(out bool is3d) == FMOD.RESULT.OK) i.Is3D = is3d;
                    if (d.isOneshot(out bool once) == FMOD.RESULT.OK) i.Loops = !once;
                    if (d.getMinMaxDistance(out float mn, out float mx) == FMOD.RESULT.OK && mx > 0f)
                    {
                        i.Min = Mathf.Max(0.01f, mn);
                        i.Max = Mathf.Max(i.Min + 0.01f, mx);
                    }
                    if (d.getLength(out int ms) == FMOD.RESULT.OK) i.Seconds = ms / 1000f;
                }
            }
            catch (EventNotFoundException) { }
            events[key] = i;
            return i;
        }

        // ------------------------------------------------------------------------------------------ playing
        static IPlayingSound Play(SoundSystem.Entry e, SoundRule rule, SoundKey key, FMOD.GUID g, SoundParams p)
        {
            var spec = rule.Spec;
            var info = InfoOf(key, g);
            var s = new Playing
            {
                Params = p, Entry = e, Is3D = info.Is3D,
                Loop = spec.Loop == SoundSpec.LoopOn || (spec.Loop == SoundSpec.LoopAuto && info.Loops),
                Dialog = p.UserData is string, FollowsPause = !p.ContinuePlayingWhilePaused, DelayLeft = Delay(p),
            };
            if (spec.Mode == SoundSpec.Mute)
            {
                s.Silent = true;
                s.Length = s.Loop ? -1f : info.Seconds;
            }
            else
            {
                int n = e.Audio.Length;
                if (n == 0) return null;
                var a = AudioOf(e, rule.PickFile(n));
                if (a == null) return null;
                s.Source = a;
                float intensity = p is SoundParamsObjectImpact oi ? SoundRules.ImpactVolume(oi.Intensity)
                    : p is SoundParamsProjectileImpact pi ? SoundRules.ImpactVolume(pi.Intensity) : 1f;
                s.Volume = rule.Pick(spec.VolumeMin, spec.VolumeMax) * intensity;
                s.Pitch = rule.Pick(spec.PitchMin, spec.PitchMax);
                s.Min = spec.MinDistance ?? info.Min;
                s.Max = spec.MaxDistance ?? info.Max;
                if (s.Max <= s.Min) s.Max = s.Min + 1f;
                s.Length = s.Loop ? -1f : a.Seconds / Mathf.Max(0.25f, s.Pitch);
            }
            if (s.DelayLeft > 1f / 30f) s.State = SoundState.Deferred;
            else if (!s.Begin()) return null;
            playing.Add(s);
            return s;
        }

        /// <summary>the game's delay of a sound over distance, as Audio.PlaySound computes it</summary>
        static float Delay(SoundParams p)
        {
            float d = p.AdditionalDelay;
            if (p.SkipDistanceDelay) return d;
            var pos = p.Transform != null ? p.Transform.position : p.WorldPos;
            var player = Singleton<Player>.I;
            var head = player != null && player.Head != null ? player.Head.position : Vector3.zero;
            return d + Vector3.Distance(pos, head) / SpeedOfSound;
        }

        /// <summary>a file or clip the sound system has opened, kept for the session</summary>
        internal sealed class Loaded
        {
            internal string Path;
            internal FMOD.Sound Sample;
            internal bool Stream;
            internal float Seconds;
        }

        /// <summary>the file or clip at index i, opened on first use. Null when the sound system refused it</summary>
        static Loaded AudioOf(SoundSystem.Entry e, int i)
        {
            if (e.Audio[i] is Loaded done) return done;
            if (e.Audio[i] is string) return null;
            var core = RuntimeManager.CoreSystem;
            var l = new Loaded();
            string what;
            FMOD.RESULT r;
            if (i < e.Paths.Count)
            {
                l.Path = e.Paths[i];
                what = l.Path;
                var info = SoundSystem.InspectFile(l.Path);
                l.Stream = info != null && (info.Bytes > StreamBytes || info.Seconds > StreamSeconds || (info.Kind == AudioInfo.Ogg && info.Bytes > StreamBytes / 4));
                if (l.Stream)
                {
                    // opened once to see that it opens. Each play opens a stream of its own
                    r = core.createSound(l.Path, FMOD.MODE.CREATESTREAM | FMOD.MODE._3D | FMOD.MODE.LOOP_OFF, out var probe);
                    if (r == FMOD.RESULT.OK)
                    {
                        l.Seconds = LengthOf(probe);
                        probe.release();
                    }
                }
                else
                {
                    r = core.createSound(l.Path, FMOD.MODE.CREATESAMPLE | FMOD.MODE._3D | FMOD.MODE.LOOP_OFF, out l.Sample);
                    if (r == FMOD.RESULT.OK) l.Seconds = LengthOf(l.Sample);
                }
            }
            else
            {
                var clip = e.Clips[i - e.Paths.Count];
                what = clip != null ? clip.name : "a clip";
                r = FromClip(core, clip, out l.Sample);
                if (r == FMOD.RESULT.OK) l.Seconds = LengthOf(l.Sample);
            }
            if (r != FMOD.RESULT.OK)
            {
                e.Audio[i] = "failed";
                SoundSystem.FileFailed(e, what, r.ToString());
                return null;
            }
            e.Audio[i] = l;
            return l;
        }

        static float LengthOf(FMOD.Sound s) => s.getLength(out uint ms, FMOD.TIMEUNIT.MS) == FMOD.RESULT.OK ? ms / 1000f : 0f;

        /// <summary>a clip's samples as raw float PCM in the sound system's memory</summary>
        static FMOD.RESULT FromClip(FMOD.System core, AudioClip clip, out FMOD.Sound sound)
        {
            sound = default;
            if (clip == null || clip.samples <= 0 || clip.channels <= 0) return FMOD.RESULT.ERR_INVALID_PARAM;
            var data = new float[clip.samples * clip.channels];
            if (!clip.GetData(data, 0)) return FMOD.RESULT.ERR_FILE_BAD;
            var bytes = new byte[data.Length * 4];
            Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
            var ex = new FMOD.CREATESOUNDEXINFO
            {
                cbsize = Marshal.SizeOf(typeof(FMOD.CREATESOUNDEXINFO)),
                length = (uint)bytes.Length,
                numchannels = clip.channels,
                defaultfrequency = clip.frequency,
                format = FMOD.SOUND_FORMAT.PCMFLOAT,
            };
            return core.createSound(bytes, FMOD.MODE.OPENMEMORY | FMOD.MODE.OPENRAW | FMOD.MODE.CREATESAMPLE | FMOD.MODE._3D | FMOD.MODE.LOOP_OFF, ref ex, out sound);
        }

        // ------------------------------------------------------------------------------------------ the mix
        /// <summary>TubeKit's two groups under the game's master bus, once</summary>
        static void EnsureGroups()
        {
            if (groupsTried) return;
            groupsTried = true;
            var core = RuntimeManager.CoreSystem;
            if (core.createChannelGroup("TubeKit sound effects", out sfx) != FMOD.RESULT.OK || core.createChannelGroup("TubeKit voice", out dx) != FMOD.RESULT.OK)
            {
                KitLog.Warning("sounds: TubeKit's sound groups could not be made, so replaced sounds do not follow the volume settings.");
                return;
            }
            FMOD.ChannelGroup parent = default;
            var audio = Singleton<global::Audio>.I;
            if (audio != null && busField != null && busField.GetValue(audio) is FMOD.Studio.Bus bus && bus.isValid() &&
                bus.lockChannelGroup() == FMOD.RESULT.OK && RuntimeManager.StudioSystem.flushCommands() == FMOD.RESULT.OK &&
                bus.getChannelGroup(out parent) == FMOD.RESULT.OK)
                parentIsBus = true;
            else
            {
                core.getMasterChannelGroup(out parent);
                parentIsBus = false;
                KitLog.Debug("sounds: TubeKit's groups are under the core master group, with the master volume applied by TubeKit");
            }
            parent.addGroup(sfx);
            parent.addGroup(dx);
            groupsMade = true;
        }

        static float Volume(FieldInfo f)
        {
            var audio = Singleton<global::Audio>.I;
            if (audio == null || f == null) return 1f;
            var v = f.GetValue(audio);
            if (v is FMOD.Studio.VCA vca && vca.isValid() && vca.getVolume(out float x) == FMOD.RESULT.OK) return x;
            if (v is FMOD.Studio.Bus bus && bus.isValid() && bus.getVolume(out float y) == FMOD.RESULT.OK) return y;
            return 1f;
        }

        static void UpdateGroups()
        {
            if (!groupsMade) return;
            float master = parentIsBus ? 1f : Volume(busField);
            sfx.setVolume(Volume(vcaSfxField) * master);
            dx.setVolume(Volume(vcaDxField) * master);
        }

        /// <summary>the core system's listener where the game's listener is, for TubeKit's 3D sounds</summary>
        static void SyncListener()
        {
            if (RuntimeManager.StudioSystem.getListenerAttributes(0, out FMOD.ATTRIBUTES_3D a) != FMOD.RESULT.OK) return;
            RuntimeManager.CoreSystem.set3DListenerAttributes(0, ref a.position, ref a.velocity, ref a.forward, ref a.up);
        }

        // ------------------------------------------------------------------------------------------ each frame
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Tick()
        {
            if (playing.Count == 0) return;
            UpdateGroups();
            bool any3D = false;
            foreach (var s in playing.ToArray())
            {
                s.Tick();
                if (s.State == SoundState.Finished) playing.Remove(s);
                else if (s.Is3D && !s.Silent) any3D = true;
            }
            if (any3D) SyncListener();
        }

        static void OnGamePaused()
        {
            foreach (var s in playing) if (s.FollowsPause) s.GamePause(true);
        }

        static void OnGameUnpaused()
        {
            foreach (var s in playing) s.GamePause(false);
        }

        /// <summary>one replacement as it plays: what the game's caller holds in place of the game's own sound</summary>
        internal sealed class Playing : IPlayingSound
        {
            internal SoundParams Params;
            internal SoundSystem.Entry Entry;
            internal Loaded Source;
            internal bool Is3D, Loop, Dialog, FollowsPause, Silent;
            internal float Volume = 1f, Pitch = 1f, Min = 1f, Max = 30f, DelayLeft, Length;
            FMOD.Channel channel;
            FMOD.Sound ownStream;
            bool hasChannel, hasStream, stopAsked, pausedByCaller, pausedByGame;
            float age, nextOcclusion;
            Vector3 lastPos;

            public SoundState State { get; internal set; } = SoundState.Playing;

            public event Action Stopped;

            /// <summary>starts it in the sound system. False when the sound system refused</summary>
            internal bool Begin()
            {
                State = SoundState.Playing;
                pausedByGame = FollowsPause && Pause.IsPaused;
                if (Silent) return true;
                EnsureGroups();
                var core = RuntimeManager.CoreSystem;
                var sound = Source.Sample;
                if (Source.Stream)
                {
                    var r0 = core.createSound(Source.Path, FMOD.MODE.CREATESTREAM | FMOD.MODE._3D | (Loop ? FMOD.MODE.LOOP_NORMAL : FMOD.MODE.LOOP_OFF), out ownStream);
                    if (r0 != FMOD.RESULT.OK) { Refused(r0); return false; }
                    hasStream = true;
                    sound = ownStream;
                }
                var r = core.playSound(sound, groupsMade ? (Dialog ? dx : sfx) : default, true, out channel);
                if (r != FMOD.RESULT.OK) { Refused(r); return false; }
                hasChannel = true;
                var mode = (Loop ? FMOD.MODE.LOOP_NORMAL : FMOD.MODE.LOOP_OFF) |
                           (Is3D ? FMOD.MODE._3D | FMOD.MODE._3D_WORLDRELATIVE | FMOD.MODE._3D_INVERSETAPEREDROLLOFF : FMOD.MODE._2D);
                channel.setMode(mode);
                if (Loop) channel.setLoopCount(-1);
                channel.setVolume(Volume);
                channel.setPitch(Pitch);
                if (Is3D)
                {
                    channel.set3DMinMaxDistance(Min, Max);
                    channel.set3DDopplerLevel(0f);
                    Place();
                    Occlude(true);
                    SyncListener();
                }
                channel.setPaused(pausedByGame || pausedByCaller);
                return true;
            }

            void Refused(FMOD.RESULT r)
            {
                if (hasStream) { ownStream.release(); hasStream = false; }
                SoundSystem.FileFailed(Entry, Source.Path ?? "a clip", r.ToString());
            }

            void Place()
            {
                var t = Params.Transform;
                if (t != null) lastPos = t.position;
                else if (age == 0f) lastPos = Params.WorldPos;
                var p = lastPos.ToFMODVector();
                var v = default(FMOD.VECTOR);
                channel.set3DAttributes(ref p, ref v);
            }

            void Occlude(bool now)
            {
                if (Params.OcclusionGroup == AudioOcclusionGroup.None) return;
                if (!now && Time.time < nextOcclusion) return;
                nextOcclusion = Time.time + Mathf.Max(0.05f, Params.OcclusionInterval);
                var audio = Singleton<global::Audio>.I;
                if (audio == null) return;
                float occ = Mathf.Clamp01(audio.GetOcclusionFromPlayer(lastPos, Params.OcclusionGroup));
                channel.set3DOcclusion(occ * 0.9f, occ);
            }

            internal void Tick()
            {
                if (State == SoundState.Finished) return;
                if (stopAsked) { Finish(); return; }
                if (State == SoundState.Deferred)
                {
                    if (pausedByGame) return;
                    DelayLeft -= Time.deltaTime;
                    if (DelayLeft > 0f) return;
                    if (!Begin()) { Finish(); return; }
                }
                if (!pausedByGame && !pausedByCaller) age += Time.deltaTime;
                if (Silent)
                {
                    if (Length >= 0f && age >= Length) Finish();
                    return;
                }
                if (!hasChannel || channel.isPlaying(out bool on) != FMOD.RESULT.OK || !on) { Finish(); return; }
                if (Is3D)
                {
                    Place();
                    Occlude(false);
                }
            }

            internal void GamePause(bool paused)
            {
                pausedByGame = paused;
                if (hasChannel && State != SoundState.Finished) channel.setPaused(pausedByGame || pausedByCaller);
            }

            void Finish()
            {
                if (State == SoundState.Finished) return;
                if (hasChannel) { channel.stop(); hasChannel = false; }
                if (hasStream) { ownStream.release(); hasStream = false; }
                State = SoundState.Finished;
                var h = Stopped;
                if (h == null) return;
                try { h(); }
                catch (Exception e) { KitLog.Warning("sounds: the game's handler of a replaced sound's end failed: " + e.GetType().Name + ": " + e.Message); }
            }

            public void SetPaused(bool paused)
            {
                if (State == SoundState.Finished || State == SoundState.Deferred) return;
                pausedByCaller = paused;
                State = paused ? SoundState.Paused : SoundState.Playing;
                if (hasChannel) channel.setPaused(pausedByGame || pausedByCaller);
            }

            /// <summary>stops it at once. It ends, and Stopped is raised, at the next frame, as the game's own sound does</summary>
            public void Stop()
            {
                if (State == SoundState.Finished) return;
                if (hasChannel) { channel.stop(); hasChannel = false; }
                stopAsked = true;
            }

            public void SetParameterByName(string name, float value) { }

            public float GetDuration() => Length > 0f ? Length : 0f;
        }

        // ------------------------------------------------------------------------------------------ the sound system's own lists
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool SystemUp()
        {
            if (!RuntimeManager.IsInitialized || Singleton<global::Audio>.I == null) return false;
            return RuntimeManager.StudioSystem.getBankCount(out int n) == FMOD.RESULT.OK && n > 0;
        }

        /// <summary>true when a loaded bank holds the sounds' names</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool KnowsNames()
        {
            if (RuntimeManager.StudioSystem.getBankList(out var banks) != FMOD.RESULT.OK) return false;
            foreach (var b in banks)
                if (b.getStringCount(out int n) == FMOD.RESULT.OK && n > 0) return true;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool TryKey(string path, out SoundKey key)
        {
            key = default;
            if (RuntimeManager.StudioSystem.lookupID(path, out FMOD.GUID g) != FMOD.RESULT.OK) return false;
            if (RuntimeManager.StudioSystem.getEventByID(g, out var d) != FMOD.RESULT.OK || !d.isValid()) return false;
            key = new SoundKey(g.Data1, g.Data2, g.Data3, g.Data4);
            return true;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool TryKeyFromId(string text, out SoundKey key)
        {
            key = default;
            if (!Guid.TryParse(text, out var sys)) return false;
            var g = new FMOD.GUID(sys);
            if (RuntimeManager.StudioSystem.getEventByID(g, out var d) != FMOD.RESULT.OK || !d.isValid()) return false;
            key = new SoundKey(g.Data1, g.Data2, g.Data3, g.Data4);
            return true;
        }

        /// <summary>one sound of the loaded banks, for the content listing</summary>
        internal sealed class EventRow
        {
            internal string Name, Id;
            internal SoundKey Key;
            internal float Seconds, MaxDistance;
            internal bool Loops, Is3D;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static List<EventRow> AllEvents()
        {
            var rows = new List<EventRow>();
            var seen = new HashSet<SoundKey>();
            if (RuntimeManager.StudioSystem.getBankList(out var banks) != FMOD.RESULT.OK) return rows;
            foreach (var b in banks)
            {
                if (b.getEventList(out var list) != FMOD.RESULT.OK || list == null) continue;
                foreach (var d in list)
                {
                    if (!d.isValid() || d.getID(out FMOD.GUID g) != FMOD.RESULT.OK) continue;
                    var key = new SoundKey(g.Data1, g.Data2, g.Data3, g.Data4);
                    if (!seen.Add(key)) continue;
                    var row = new EventRow { Key = key, Id = IdOf(g) };
                    row.Name = d.getPath(out var p) == FMOD.RESULT.OK && !string.IsNullOrEmpty(p) ? p : row.Id;
                    if (d.getLength(out int ms) == FMOD.RESULT.OK) row.Seconds = ms / 1000f;
                    if (d.isOneshot(out bool once) == FMOD.RESULT.OK) row.Loops = !once;
                    if (d.is3D(out bool is3d) == FMOD.RESULT.OK) row.Is3D = is3d;
                    if (d.getMinMaxDistance(out float mn, out float mx) == FMOD.RESULT.OK) row.MaxDistance = mx;
                    rows.Add(row);
                }
            }
            rows.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
            return rows;
        }

        internal static IReadOnlyList<string> AllNames()
        {
            var l = new List<string>();
            foreach (var r in AllEvents()) l.Add(r.Name);
            return l;
        }

        /// <summary>the key of an EventReference field's value, for the listing's "used by"</summary>
        internal static bool KeyOf(object eventReference, out SoundKey key)
        {
            key = default;
            if (!(eventReference is EventReference e) || e.IsNull) return false;
            key = new SoundKey(e.Guid.Data1, e.Guid.Data2, e.Guid.Data3, e.Guid.Data4);
            return true;
        }

        internal static bool IsEventReference(Type t) => t == typeof(EventReference);

        /// <summary>
        /// an EventReference field's value as a replacement names it: "event:/..." when the game's sound system knows its
        /// name, else its ID in braces. null for an empty reference. For the template sheets' sounds
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string NameOfReference(object eventReference)
        {
            if (!(eventReference is EventReference e) || e.IsNull) return null;
            var key = new SoundKey(e.Guid.Data1, e.Guid.Data2, e.Guid.Data3, e.Guid.Data4);
            try { return NameOf(key, e.Guid); }
            catch (Exception) { return IdOf(e.Guid); }
        }
    }
}
