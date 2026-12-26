using System;
using System.Collections.Generic;

namespace TubeKit
{
    /// <summary>Where a feature stands.</summary>
    public enum FeatureState
    {
        /// <summary>This TubeKit does not have the feature yet.</summary>
        NotImplemented = 0,

        /// <summary>The feature waits for the game, such as its content system or a scene.</summary>
        Waiting = 1,

        /// <summary>The feature works.</summary>
        Available = 2,

        /// <summary>The feature cannot work here. <see cref="Feature.Reason"/> says why.</summary>
        Unavailable = 3,

        /// <summary>The feature was turned off, by a setting or by the mod.</summary>
        Off = 4,
    }

    /// <summary>
    /// One feature's state and the reason for it. TubeKit's modules have one each (<see cref="TubeFeatures"/>), and so has
    /// everything a mod registers (a settings page, a Vendo item, a level).
    /// </summary>
    /// <remarks>
    /// Nothing in TubeKit throws because a feature is unavailable. A call on an unavailable feature does nothing, and the
    /// state and reason say why. A game update that breaks a feature turns it to <see cref="FeatureState.Unavailable"/>
    /// with a reason, and the rest of the mod keeps working.
    /// </remarks>
    public sealed class Feature
    {
        readonly object gate = new object();
        FeatureState state;
        string reason;

        /// <summary>Makes a feature in the given state.</summary>
        /// <param name="name">A short name for the log, such as "Settings" or "Vendo item Thing Flinger".</param>
        /// <param name="state">The first state.</param>
        /// <param name="reason">Why, for a state other than <see cref="FeatureState.Available"/>.</param>
        public Feature(string name, FeatureState state = FeatureState.Waiting, string reason = null)
        {
            Name = name ?? "";
            this.state = state;
            this.reason = reason ?? "";
        }

        /// <summary>The feature's name.</summary>
        public string Name { get; }

        /// <summary>The current state.</summary>
        public FeatureState State { get { lock (gate) return state; } }

        /// <summary>Why the feature is in its state. Empty when it is available.</summary>
        public string Reason { get { lock (gate) return reason; } }

        /// <summary>True when the state is <see cref="FeatureState.Available"/>.</summary>
        public bool IsAvailable => State == FeatureState.Available;

        /// <summary>
        /// Raised on the main thread after the state or the reason changed. A handler that throws is logged and the
        /// others still run.
        /// </summary>
        public event Action<Feature> Changed;

        /// <summary>Sets the state and the reason. Raises <see cref="Changed"/> when either changed.</summary>
        /// <param name="newState">The new state.</param>
        /// <param name="newReason">Why. Ignored for <see cref="FeatureState.Available"/>.</param>
        public void Set(FeatureState newState, string newReason = null)
        {
            newReason = newState == FeatureState.Available ? "" : (newReason ?? "");
            lock (gate)
            {
                if (state == newState && reason == newReason) return;
                state = newState;
                reason = newReason;
            }
            var handlers = Changed;
            if (handlers == null) return;
            Backend.Host.Post(() =>
            {
                foreach (Action<Feature> h in handlers.GetInvocationList())
                {
                    try { h(this); }
                    catch (Exception e) { Backend.KitLog.Warning($"a handler of {Name} failed: {e.GetType().Name}: {e.Message}"); }
                }
            });
        }

        /// <summary>Sets <see cref="FeatureState.Available"/>.</summary>
        public void SetAvailable() => Set(FeatureState.Available);

        /// <summary>Sets <see cref="FeatureState.Unavailable"/> with a reason.</summary>
        /// <param name="why">One short sentence that says why.</param>
        public void SetUnavailable(string why) => Set(FeatureState.Unavailable, why);

        /// <summary>The name, the state, and the reason, for a log line.</summary>
        public override string ToString()
        {
            var s = State;
            var r = Reason;
            return r.Length == 0 ? $"{Name}: {s}" : $"{Name}: {s} ({r})";
        }
    }

    /// <summary>
    /// TubeKit's own features, one per module. Each says whether the module works on this game build and RETUBED.
    /// TubeKit sets them at start, after it checked what each module needs from the game.
    /// </summary>
    public static class TubeFeatures
    {
        /// <summary>The reason a module of this build has before it is written.</summary>
        public const string NotYet = "not implemented yet in TubeKit " + TubeKitInfo.Version;

        /// <summary>Hooking the game's content system, which every registration needs.</summary>
        public static readonly Feature Content = new Feature("Content", FeatureState.Waiting, "the game's content system is not up yet");

        /// <summary>Knowing which scene is loaded and when the player leaves it.</summary>
        public static readonly Feature Scenes = new Feature("Scenes", FeatureState.Waiting, "TubeKit has not started yet");

        /// <summary>Settings pages and rows on the wrist menu and in the ConfiguR app.</summary>
        public static readonly Feature Settings = new Feature("Settings", FeatureState.NotImplemented, NotYet);

        /// <summary>The RETUBED tab on the wrist menu: the mods' settings pages and buttons.</summary>
        public static readonly Feature WristMenu = new Feature("WristMenu", FeatureState.NotImplemented, NotYet);

        /// <summary>Items, folders, and icons in the VendO.</summary>
        public static readonly Feature Vendo = new Feature("Vendo", FeatureState.NotImplemented, NotYet);

        /// <summary>Sandbox levels in the Hub's panel.</summary>
        public static readonly Feature Levels = new Feature("Levels", FeatureState.NotImplemented, NotYet);

        /// <summary>Custom Facility campaigns on the Hub's Facility panel.</summary>
        public static readonly Feature Campaigns = new Feature("Campaigns", FeatureState.NotImplemented, NotYet);

        /// <summary>Items built at run time.</summary>
        public static readonly Feature Items = new Feature("Items", FeatureState.NotImplemented, NotYet);

        /// <summary>Asset bundles, shader bundles, and the game's own shaders.</summary>
        public static readonly Feature Bundles = new Feature("Bundles", FeatureState.NotImplemented, NotYet);

        /// <summary>Background work, caches, and RETUBED's Python.</summary>
        public static readonly Feature Tasks = new Feature("Tasks", FeatureState.NotImplemented, NotYet);

        /// <summary>Reading content converted from the first game.</summary>
        public static readonly Feature Import = new Feature("Import", FeatureState.NotImplemented, NotYet);

        /// <summary>The desktop self-test.</summary>
        public static readonly Feature SelfTest = new Feature("SelfTest", FeatureState.NotImplemented, NotYet);

        /// <summary>The game's sounds replaced by mods' own sound files, and the sound names switch.</summary>
        public static readonly Feature Sounds = new Feature("Sounds", FeatureState.NotImplemented, NotYet);

        /// <summary>Every feature above, in this order.</summary>
        public static IReadOnlyList<Feature> All { get; } = new[]
        {
            Content, Scenes, Settings, WristMenu, Vendo, Levels, Campaigns, Items, Bundles, Tasks, Import, SelfTest, Sounds,
            ItemFeatures.Rounds, ItemFeatures.Magazines, ItemFeatures.Firearms, ItemFeatures.Hands,
        };

        /// <summary>The feature of that name, or null.</summary>
        /// <param name="name">A name such as "Settings", in any case.</param>
        /// <returns>The feature, or null when none has that name.</returns>
        public static Feature Get(string name)
        {
            foreach (var f in All)
                if (string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase)) return f;
            return null;
        }
    }
}
