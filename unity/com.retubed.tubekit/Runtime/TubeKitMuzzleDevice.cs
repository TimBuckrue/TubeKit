// A muzzle device made from a game muzzle device as its template. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Makes the item a muzzle device on a game muzzle device: a flash hider, a brake, a suppressor, or a rail adapter that
    /// threads on and suppresses as the template does, drawn with the item's children. Put it on the root beside TubeKit
    /// Item. The root is the end of the thread: build the model on the template's layout. A TubeKit Point with Muzzle moves
    /// where the shot leaves, one with Rail moves one of the template's mounts, and a TubeKit Mount adds a rail of its own.
    /// Every value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Muzzle Device")]
    public sealed class TubeKitMuzzleDevice : MonoBehaviour
    {
        /// <summary>The game muzzle device it is made from.</summary>
        [Tooltip("The game muzzle device it is made from, such as MuzzleDevice_A2FlashHider. Not the thread protector.")]
        public string template = "";

        /// <summary>Whose colliders it has.</summary>
        [Tooltip("Auto: the nodes' colliders when a node has one, else the template's.")]
        public ColliderSource colliders = ColliderSource.Auto;

        /// <summary>The mass in kilograms, or off for the template's.</summary>
        [Tooltip("The mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(0.1f);

        /// <summary>Whether it is a suppressor, or off for the template's.</summary>
        [Tooltip("On and checked: a suppressor. Off: the template's.")]
        public OptionalBool suppressed = OptionalBool.Unset(false);

        /// <summary>How much of the flash it takes away, or off for the template's.</summary>
        [Tooltip("From 0 to 1. Off: the template's.")]
        public OptionalFloat flashSuppression = OptionalFloat.Unset(0f);

        /// <summary>How much of the smoke it takes away, or off for the template's.</summary>
        [Tooltip("From 0 to 1. Off: the template's.")]
        public OptionalFloat smokeSuppression = OptionalFloat.Unset(0f);

        /// <summary>The inaccuracy it adds, or off for the template's.</summary>
        [Tooltip("MOA, 0 or more. Off: the template's.")]
        public OptionalFloat inaccuracy = OptionalFloat.Unset(0f);
    }
}
