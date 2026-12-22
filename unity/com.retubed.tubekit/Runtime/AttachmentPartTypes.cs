// Values the working parts of props and attachments share (TubeKit Laser, TubeKit Reflex Sight, TubeKit Scope, TubeKit
// Mount), and the profile's mount types of the mod's own. Data only: the exporter (Editor\Export) reads them. None of
// these is a component, so they share one file.
using System;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>A color the game item supplies unless set is on. HDR: a laser's color may go above 1.</summary>
    [Serializable]
    public struct OptionalColor
    {
        [Tooltip("On: the item uses the color. Off: the game item's.")]
        public bool set;
        [ColorUsage(true, true)] public Color value;

        public OptionalColor(Color value) { set = true; this.value = value; }

        /// <summary>Off, with a color to start from when it is turned on.</summary>
        public static OptionalColor Unset(Color startValue) => new OptionalColor { set = false, value = startValue };
    }

    /// <summary>A lowest and a highest value the game item supplies unless set is on, such as a scope's zoom.</summary>
    [Serializable]
    public struct OptionalRange
    {
        [Tooltip("On: the item uses the range. Off: the game item's.")]
        public bool set;
        public float lowest;
        public float highest;

        public OptionalRange(float lowest, float highest) { set = true; this.lowest = lowest; this.highest = highest; }

        /// <summary>Off, with a range to start from when it is turned on.</summary>
        public static OptionalRange Unset(float lowest, float highest) => new OptionalRange { set = false, lowest = lowest, highest = highest };
    }

    /// <summary>Whether a reflex sight is holographic: its reticle seen far away instead of on the lens.</summary>
    public enum HolographicMode
    {
        [InspectorName("Game's")]
        [Tooltip("As the game sight it copies.")]
        Game = 0,
        [Tooltip("Holographic.")]
        On = 1,
        [Tooltip("Not holographic.")]
        Off = 2,
    }

    /// <summary>
    /// A mount type of the mod's own, made from one of the game's. It goes in the profile's Mount Types list, and the
    /// package's mountType definitions are made from it. Attachments, mounts, and a gun's own rails name it as
    /// own:&lt;id&gt;, and only attachments of that type fit its mounts.
    /// </summary>
    [Serializable]
    public sealed class TubeKitMountType
    {
        [Tooltip("Letters, digits, and underscores. Unique in the mod among its definitions. Items name it as own:<ID>. Keep it between releases.")]
        public string id = "";

        [Tooltip("The name the game shows.")]
        public string displayName = "";

        [Tooltip("The game mount type it is made from, such as 1913Rail, or a full content ID.")]
        public string template = "1913Rail";

        [Tooltip("Only to keep the content ID of an earlier release. Empty: the default.")]
        public string contentId = "";
    }
}
