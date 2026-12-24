// A built item at run time: its state (nodes, the game's components), the MonoBehaviour on a live item (attach events,
// rail clicks, late grab points, impact sounds, the attachment modifier), and one-shot sounds.
//
// Game side: Attachment (OnAttached, OnDetached, Attached, AttachedMount, RegisterAttachmentModifier,
// UnregisterAttachmentModifier, Detach, private _audioAttachmentDeserialized), IAttachmentModifier, Interactable
// (GetHoldingHand, IsBeingHeld, ForceDrop), GrabPoint (IsBeingHeld, MainHoldingHand), InteractionHand
// (IsHoldingSomething, grabInfo.grabPoint, HoldingInteractable, xrHand), Singleton<Player>.I (Right and
// LeftInteractionHand), Singleton<Input>.I (GetButton, GetButtonUp), AudioProfileAttachment.LoadSampleData, Storable
// and ItemStorableDef (ItemStorage.cs), Throwable (_audioProfile, private _colliderImpactSoundIndex).
//
// Impact sounds (ItemImpacts): the game plays an item's impact from its Throwable's audio profile, on each solid
// collider its Awake found, and a collider mapped to -1 plays none. A built item that a hand holds takes the audio
// profile of the game item its first grab point copies (the donor), so it lands, holsters, and unholsters as that item.
// A template item keeps its template's. When the package sets its own impact, the item plays that one alone: the
// game's impact on it is muted (every collider mapped to -1), and its holster sounds stay. A built item plays it from
// TubeKitItem, a template item from TemplateImpactSound.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;
using Input = Footlong.Input;

namespace TubeKit.Backend
{
    /// <summary>what TubeKit keeps about one built item</summary>
    internal sealed class ItemState
    {
        internal TubeMod Mod;
        internal BuiltItem Built;
        internal readonly Dictionary<string, Transform> Nodes = new Dictionary<string, Transform>(StringComparer.Ordinal);
        internal readonly Dictionary<string, Transform> Roles = new Dictionary<string, Transform>(StringComparer.Ordinal);
        internal Component Interactable;     // Footlong.Interactable
        internal Component Attachment;       // Footlong.Attachment
        internal TubeKitItem Behaviour;
        // the working parts (AttachmentParts.cs)
        internal readonly List<Component> Lasers = new List<Component>();            // Footlong.LaserAttachment
        internal readonly List<Component> LasersOnAtStart = new List<Component>();
        internal Component Reflex;           // Footlong.ReflexSight
        internal Component Scope;            // Footlong.Scope
        internal Component Wheel;            // Footlong.ScopeMagnificationWheel
        internal Component Foregrip;         // Footlong.Grip
        internal Renderer SightLens;
        internal float ZoomMin = 1f, ZoomMax = 1f;

        /// <summary>one toggle's state: its spec, whether it is on, the nodes that follow it, and its button press</summary>
        internal sealed class Toggle
        {
            internal ItemToggle Spec;
            internal bool On;
            internal readonly List<GameObject> Shown = new List<GameObject>();
            internal bool Pressed;
            internal float PressTime;
        }

        internal readonly Dictionary<string, Toggle> Toggles = new Dictionary<string, Toggle>(StringComparer.Ordinal);
        internal ItemSpec Spec;
        internal int ToggleFlips;

        internal bool IsOn(string name) => name != null && Toggles.TryGetValue(name, out var t) && t.On;

        /// <summary>sets a toggle, shows or hides its nodes, plays its sound, and raises Toggled when it changed</summary>
        internal bool SetToggle(string name, bool on, bool sound)
        {
            if (name == null || !Toggles.TryGetValue(name, out var t)) return false;
            if (t.On == on) return true;
            t.On = on;
            ToggleFlips++;
            Apply(t);
            if (sound)
            {
                var clip = on ? t.Spec.SoundOn : t.Spec.SoundOff;
                var root = Built?.Root;
                if (clip != null && root != null) Safe.Run(Mod?.Log, "playing a toggle's sound", () => ItemAudio.PlayAt(clip, root.transform.position, Spec?.SoundOptions));
            }
            if (Built != null) Safe.Run(Mod?.Log, (Built.Root != null ? Built.Root.name : "an item") + ": a Toggled handler", () => Built.RaiseToggled(name, on));
            return true;
        }

        internal static void Apply(Toggle t)
        {
            foreach (var go in t.Shown) if (go != null && go.activeSelf != t.On) go.SetActive(t.On);
        }

        internal Transform Node(string name) => name != null && Nodes.TryGetValue(name, out var t) && t != null ? t : null;
        internal Transform Point(string role) => role != null && Roles.TryGetValue(role, out var t) && t != null ? t : null;

        internal bool IsHeld => Safe.Run(null, "reading whether an item is held", HeldNow, false);
        internal bool IsAttached => Safe.Run(null, "reading whether an item is attached", AttachedNow, false);

        internal HandSide? HeldBy
        {
            get
            {
                return Safe.Run<HandSide?>(null, "reading the hand that holds an item", () =>
                {
                    int h = HandNow();
                    return h == 0 ? (HandSide?)null : h == 1 ? HandSide.Left : HandSide.Right;
                }, null);
            }
        }

        internal bool Button(ItemButton b, bool released) => Safe.Run(null, "reading an item's button", () => ButtonNow(b, released), false);

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool HeldNow()
        {
            var i = Interactable as Interactable;
            return i != null && i.GetHoldingHand() != null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool AttachedNow()
        {
            var a = Attachment as Attachment;
            return a != null && a.Attached;
        }

        /// <summary>0 none, 1 left, 2 right</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        int HandNow()
        {
            var h = Behaviour != null ? Behaviour.HoldingHand() : null;
            if (h == null) return 0;
            return h.xrHand == Input.XRHand.Left ? 1 : 2;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        bool ButtonNow(ItemButton b, bool released)
        {
            var hand = Behaviour != null ? Behaviour.HoldingHand() : null;
            var input = Singleton<Input>.I;
            if (hand == null || input == null) return false;
            var key = b == ItemButton.Primary ? Input.XRKeyCode.Primary : b == ItemButton.Trigger ? Input.XRKeyCode.Trigger : Input.XRKeyCode.Secondary;
            return released ? input.GetButtonUp(key, hand.xrHand) : input.GetButton(key, hand.xrHand);
        }

        /// <summary>lets go of it from any hand, off any mount, and destroys it</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal void Destroy(GameObject root)
        {
            try
            {
                var a = Attachment as Attachment;
                if (a != null && a.Attached) a.Detach(false);
                var i = Interactable as Interactable;
                if (i != null && i.IsBeingHeld) i.ForceDrop();
            }
            catch (Exception e) { Mod?.Log.Debug("letting go of an item before destroying it: " + e.Message); }
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }

    /// <summary>the component on every live item TubeKit builds</summary>
    internal sealed class TubeKitItem : MonoBehaviour, IAttachmentModifier
    {
        internal ItemState State;
        internal ItemSpec Spec;
        internal Attachment Att;
        internal Interactable Inter;
        internal readonly List<GrabPoint> Grips = new List<GrabPoint>();
        internal readonly List<GrabPoint> NearOnly = new List<GrabPoint>();
        /// <summary>a scope's zoom ring holds: usable while mounted, whatever the attachment allows</summary>
        internal readonly List<GrabPoint> Rings = new List<GrabPoint>();
        internal TemplateEntry RailTemplate;
        /// <summary>the item's Storable and its stand-in definition, when it is stored as its donor (ItemStorage.cs)</summary>
        internal Component Storable;             // Footlong.Storable
        internal ScriptableObject StorableDef;   // Footlong.Content.ItemStorableDef
        internal TemplateEntry StorableFrom;
        internal bool PreferredExact;
        internal int Attaches, Detaches, Impacts;
        bool railDone, hooked;
        float lastImpact = -10f;

        void Start()
        {
            if (Storable != null) Safe.Run(State?.Mod?.Log, name + ": its storage", () => ItemStorage.Fit(this));
            if (ItemImpacts.HasOwn(Spec)) Safe.Run(State?.Mod?.Log, name + ": muting the game's impact for its own", () => ItemImpacts.Mute(gameObject));
            if (Att != null && !hooked)
            {
                Att.RegisterAttachmentModifier(this);
                Att.OnAttached += OnAttached;
                Att.OnDetached += OnDetached;
                hooked = true;
            }
        }

        void OnDestroy()
        {
            if (Att != null && hooked)
            {
                try
                {
                    Att.UnregisterAttachmentModifier(this);
                    Att.OnAttached -= OnAttached;
                    Att.OnDetached -= OnDetached;
                }
                catch (Exception) { }
            }
            ModItems.Forget(State);
        }

        void Update()
        {
            if (State != null && State.Toggles.Count > 0)
            {
                try { ReadToggles(); }
                catch (Exception e) { State.Mod?.Log.WarningOnce("tk-toggles:" + name, $"{name}: its toggles failed: {e.Message}"); }
            }
            if (railDone || Att == null || RailTemplate == null) return;
            if (!RailTemplate.Done) return;
            railDone = true;
            try
            {
                var profile = SceneAssets.RailAudio(RailTemplate, out var why);
                if (profile == null)
                {
                    State?.Mod?.Log.WarningOnce("tk-railsound:" + RailTemplate.Asked, $"{name}: no rail clicks, because {why}.");
                    return;
                }
                // Attachment.Start reads its own (empty) profile reference, so the profile is given after it
                if (ItemsGame.AttAudioUsed.GetValue(Att) == null)
                {
                    ItemsGame.AttAudioUsed.SetValue(Att, profile);
                    profile.LoadSampleData();      // Attachment.OnDestroy releases it, once per item
                }
            }
            catch (Exception e) { State?.Mod?.Log.Warning($"{name}: the rail clicks could not be set: {e.Message}"); }
        }

        /// <summary>
        /// The first game's light switch (LaserLightAttachment's tap, which the original mod's lights follow): the hand holding
        /// the item by its own grab presses the button, and letting go before MaxPressSeconds flips the toggle.
        /// </summary>
        void ReadToggles()
        {
            var hand = HoldingHand();
            var input = Singleton<Input>.I;
            bool attached = Att != null && Att.Attached;
            foreach (var kv in State.Toggles)
            {
                var t = kv.Value;
                if (hand == null || input == null || (attached && !t.Spec.WhileAttached))
                {
                    t.Pressed = false;
                    t.PressTime = 0f;
                    continue;
                }
                var key = t.Spec.Button == ItemButton.Primary ? Input.XRKeyCode.Primary : t.Spec.Button == ItemButton.Trigger ? Input.XRKeyCode.Trigger : Input.XRKeyCode.Secondary;
                bool down = input.GetButton(key, hand.xrHand), up = input.GetButtonUp(key, hand.xrHand);
                if (down)
                {
                    if (!t.Pressed) { t.Pressed = true; t.PressTime = 0f; }
                    else t.PressTime += Time.unscaledDeltaTime;
                }
                if (up)
                {
                    if (t.Pressed && t.PressTime < Mathf.Max(0.01f, t.Spec.MaxPressSeconds)) State.SetToggle(kv.Key, !t.On, true);
                    t.Pressed = false;
                    t.PressTime = 0f;
                }
            }
        }

        void OnAttached(AttachmentMount mount, int index)
        {
            Attaches++;
            var go = mount != null ? mount.gameObject : null;
            Play(ItemSounds.Attach, 1f);
            if (State?.Built != null) Safe.Run(State.Mod?.Log, name + ": an Attached handler", () => State.Built.RaiseAttached(go));
        }

        void OnDetached(AttachmentMount mount, int index)
        {
            Detaches++;
            Play(ItemSounds.Detach, 1f);
            if (State?.Built != null) Safe.Run(State.Mod?.Log, name + ": a Detached handler", () => State.Built.RaiseDetached());
        }

        void OnCollisionEnter(Collision c)
        {
            try
            {
                if (ItemImpacts.Play(Spec, c, transform, ref lastImpact)) Impacts++;
            }
            catch (Exception) { }
        }

        void Play(string sound, float volume, Vector3? at = null)
        {
            if (Spec?.Sounds == null || !Spec.Sounds.TryGetValue(sound, out var clip) || clip == null) return;
            var o = Spec.SoundOptions ?? new SoundOptions();
            var opt = new SoundOptions { Volume = o.Volume * volume, Pitch = o.Pitch, MinDistance = o.MinDistance, MaxDistance = o.MaxDistance, SpeedOfSoundDelay = o.SpeedOfSoundDelay };
            ItemAudio.PlayAt(clip, at ?? transform.position, opt);
        }

        /// <summary>
        /// The hand holding this item by its own grab: its grab point is one of the item's, or, without one, it holds the
        /// item's Interactable. A hold carried through a snap onto a rail keeps counting (the original mod's HoldingHand).
        /// </summary>
        internal InteractionHand HoldingHand()
        {
            var p = Singleton<Player>.I;
            if (p != null)
                foreach (var h in new[] { p.RightInteractionHand, p.LeftInteractionHand })
                {
                    if (h == null || !h.IsHoldingSomething) continue;
                    var gp = h.grabInfo.grabPoint;
                    if (gp != null ? Grips.Contains(gp) : (Inter != null && h.HoldingInteractable == Inter)) return h;
                }
            foreach (var g in Grips)
                if (g != null && g.IsBeingHeld && g.MainHoldingHand != null) return g.MainHoldingHand;
            return null;
        }

        // ------------------------------------------------------------------------------------------ IAttachmentModifier
        public bool AllowDirectGrab(GrabPoint gp) => gp != null && (Rings.Contains(gp) || (Spec?.Attachment != null && Spec.Attachment.AllowDirectGrab && Grips.Contains(gp)));
        public bool DetachBlocked(Attachment attachment) => false;
        public bool AttachBlocked(Attachment attachment) => false;
    }

    /// <summary>an item's impact sounds: the donor's audio profile, the game's impact muted, and the package's own played</summary>
    internal static class ItemImpacts
    {
        static System.Reflection.FieldInfo indexField;
        static bool looked;
        /// <summary>for the tests: items whose game impact was muted, and donors' audio profiles given</summary>
        internal static int Muted, Given;

        static System.Reflection.FieldInfo IndexField
        {
            get
            {
                if (!looked)
                {
                    looked = true;
                    indexField = typeof(Throwable).GetField("_colliderImpactSoundIndex", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                    if (indexField == null || indexField.FieldType != typeof(Dictionary<Collider, int>))
                    {
                        indexField = null;
                        KitLog.WarningOnce("tk-impact-mute", "TubeKit cannot mute the game's impact sound of a mod item with its own, as this game build has no Throwable._colliderImpactSoundIndex: both play.");
                    }
                }
                return indexField;
            }
        }

        /// <summary>true when the package gives the item an impact sound of its own</summary>
        internal static bool HasOwn(ItemSpec spec) => spec?.Sounds != null && spec.Sounds.TryGetValue(ItemSounds.Impact, out var c) && c != null;

        /// <summary>the game's impact of the item muted: every collider its Throwable found mapped to no sound. After Awake</summary>
        internal static void Mute(GameObject root)
        {
            var thr = root != null ? root.GetComponent<Throwable>() : null;
            var f = IndexField;
            if (thr == null || f == null) return;
            if (!(f.GetValue(thr) is Dictionary<Collider, int> map)) return;
            foreach (var c in new List<Collider>(map.Keys)) map[c] = -1;
            Muted++;
        }

        /// <summary>a built item's Throwable gets the donor's audio profile: the game item its first grab point copies</summary>
        internal static void FromDonor(TubeMod mod, ItemSpec spec, Throwable thr)
        {
            if (thr == null || spec?.Grab == null) return;
            string from = null;
            foreach (var gs in spec.Grab.GrabPoints ?? new List<GrabPointSpec>())
                if (gs != null && !string.IsNullOrEmpty(gs.CopyFrom) && SceneAssets.FindItem(gs.CopyFrom) != null) { from = gs.CopyFrom; break; }
            if (from == null) return;
            var e = SceneAssets.Template(from);
            void Give()
            {
                if (thr == null || e.Prefab == null) return;
                var donor = e.Prefab.GetComponent<Throwable>();
                if (donor == null) return;
                thr._audioProfile = donor._audioProfile;
                Given++;
            }
            if (e.Done) Give();
            else e.WhenDone.Add(() => Safe.Run(mod?.Log, spec.Name + ": its sounds from " + from, Give));
        }

        /// <summary>the package's impact, played as the game plays one: at 1 m/s or more, at most every 0.1 s, louder when faster</summary>
        internal static bool Play(ItemSpec spec, Collision c, Transform at, ref float last)
        {
            if (!HasOwn(spec)) return false;
            float v = c.relativeVelocity.magnitude;
            if (v < 1f || Time.time - last < 0.1f) return false;
            last = Time.time;
            var clip = spec.Sounds[ItemSounds.Impact];
            var o = spec.SoundOptions ?? new SoundOptions();
            float volume = Mathf.Clamp01((v - 1f) / 5f) * 0.8f + 0.2f;
            var opt = new SoundOptions { Volume = o.Volume * volume, Pitch = o.Pitch, MinDistance = o.MinDistance, MaxDistance = o.MaxDistance, SpeedOfSoundDelay = o.SpeedOfSoundDelay };
            ItemAudio.PlayAt(clip, c.contactCount > 0 ? c.GetContact(0).point : at.position, opt);
            return true;
        }
    }

    /// <summary>
    /// on a template item whose package sets its own impact sound: the game's impact muted once Awake ran, and the
    /// package's played. Template items carry no TubeKitItem
    /// </summary>
    internal sealed class TemplateImpactSound : MonoBehaviour
    {
        internal ItemSpec Spec;
        internal int Impacts;
        float last = -10f;

        void Start()
        {
            try { ItemImpacts.Mute(gameObject); }
            catch (Exception) { }
        }

        void OnCollisionEnter(Collision c)
        {
            try { if (ItemImpacts.Play(Spec, c, transform, ref last)) Impacts++; }
            catch (Exception) { }
        }
    }

    /// <summary>one-shot sounds outside the game's mixer</summary>
    internal static class ItemAudio
    {
        const float SpeedOfSound = 343f;
        static AudioListener listener;

        internal static void PlayAt(AudioClip clip, Vector3 position, SoundOptions options)
        {
            if (clip == null) return;
            var o = options ?? new SoundOptions();
            var go = new GameObject("TubeKit sound " + clip.name);
            go.transform.position = position;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Mathf.Clamp01(o.Volume);
            src.pitch = Mathf.Approximately(o.Pitch, 0f) ? 1f : o.Pitch;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = Mathf.Max(0.01f, o.MinDistance);
            src.maxDistance = Mathf.Max(src.minDistance + 0.01f, o.MaxDistance);
            src.dopplerLevel = 0f;
            src.playOnAwake = false;
            float delay = 0f;
            if (o.SpeedOfSoundDelay)
            {
                if (listener == null || !listener.isActiveAndEnabled) listener = UnityEngine.Object.FindFirstObjectByType<AudioListener>();
                if (listener != null) delay = Vector3.Distance(listener.transform.position, position) / SpeedOfSound;
            }
            if (delay > 0.005f) src.PlayDelayed(delay);
            else src.Play();
            UnityEngine.Object.Destroy(go, delay + clip.length / Mathf.Max(0.05f, Mathf.Abs(src.pitch)) + 0.25f);
        }

        /// <summary>the original mod's Wav.ToClip, checked: null with the reason when the bytes are not a WAV file it reads</summary>
        internal static AudioClip Clip(byte[] wav, string name, out string why)
        {
            var d = WavReader.Decode(wav, out why);
            if (d == null) return null;
            var clip = AudioClip.Create(string.IsNullOrEmpty(name) ? "TubeKit sound" : name, d.Frames, d.Channels, d.Rate, false);
            clip.SetData(d.Samples, 0);
            return clip;
        }
    }
}
