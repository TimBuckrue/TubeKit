// Values the kinds made from a template share (TubeKit Round, TubeKit Magazine, TubeKit Firearm) and the profile's
// calibers and magazine fits of the mod's own. Data only: the exporter
// (Editor\Export) reads them. None of these is a component, so they share one file.
//
// A value the template supplies unless the item changes it is an Optional value: with "set" off, the package leaves the
// field out and the template's value holds. "value" is kept while "set" is off, so turning it on starts from it.
using System;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>A number the template supplies unless set is on.</summary>
    [Serializable]
    public struct OptionalFloat
    {
        [Tooltip("On: the item uses the value. Off: the template's value.")]
        public bool set;
        public float value;

        public OptionalFloat(float value) { set = true; this.value = value; }

        /// <summary>Off, with a value to start from when it is turned on.</summary>
        public static OptionalFloat Unset(float startValue) => new OptionalFloat { set = false, value = startValue };
    }

    /// <summary>A whole number the template supplies unless set is on.</summary>
    [Serializable]
    public struct OptionalInt
    {
        [Tooltip("On: the item uses the value. Off: the template's value.")]
        public bool set;
        public int value;

        public OptionalInt(int value) { set = true; this.value = value; }

        public static OptionalInt Unset(int startValue) => new OptionalInt { set = false, value = startValue };
    }

    /// <summary>A switch the template, or a rule of the format, decides unless set is on.</summary>
    [Serializable]
    public struct OptionalBool
    {
        [Tooltip("On: the item uses the value. Off: the default.")]
        public bool set;
        public bool value;

        public OptionalBool(bool value) { set = true; this.value = value; }

        public static OptionalBool Unset(bool startValue) => new OptionalBool { set = false, value = startValue };
    }

    /// <summary>A position the template supplies unless set is on.</summary>
    [Serializable]
    public struct OptionalVector3
    {
        [Tooltip("On: the item uses the value. Off: the template's value.")]
        public bool set;
        public Vector3 value;

        public OptionalVector3(Vector3 value) { set = true; this.value = value; }
    }

    /// <summary>A rotation the template supplies unless set is on.</summary>
    [Serializable]
    public struct OptionalRotation
    {
        [Tooltip("On: the item uses the value. Off: the template's value.")]
        public bool set;
        public Quaternion value;

        public OptionalRotation(Quaternion value) { set = true; this.value = value; }

        /// <summary>Off, with no turn to start from.</summary>
        public static OptionalRotation Unset() => new OptionalRotation { set = false, value = Quaternion.identity };
    }

    /// <summary>Whose colliders a magazine or a gun has.</summary>
    public enum ColliderSource
    {
        [Tooltip("The nodes' colliders when a node has one, else the template's.")]
        Auto = 0,
        [Tooltip("The nodes' colliders replace the template's solid ones.")]
        Nodes = 1,
        [Tooltip("The template's colliders. The nodes' colliders are left out.")]
        Template = 2,
    }

    public enum DefinitionKind
    {
        [Tooltip("A caliber: which chambers and magazines take a round.")]
        Caliber = 0,
        [Tooltip("A magazine fit: which wells take a magazine.")]
        MagazineFit = 1,
    }

    /// <summary>
    /// A caliber or a magazine fit of the mod's own, made from one of the game's. It goes in the profile's list, and the
    /// package's definitions are made from it. Rounds, magazines, and guns name it as own:&lt;id&gt;.
    /// </summary>
    [Serializable]
    public sealed class TubeKitDefinition
    {
        [Tooltip("Caliber or Magazine Fit.")]
        public DefinitionKind kind = DefinitionKind.Caliber;

        [Tooltip("Letters, digits, and underscores. Unique in the mod. Items name it as own:<ID>. Keep it between releases.")]
        public string id = "";

        [Tooltip("The name the game shows.")]
        public string displayName = "";

        [Tooltip("The game caliber or magazine fit it is made from, such as RoundType_9x19mmParabellum or RC_Magazine_GPistol_9mm_FullSize.")]
        public string template = "";

        [Tooltip("Only to keep the content ID of an earlier release. Empty: the default.")]
        public string contentId = "";
    }
}
