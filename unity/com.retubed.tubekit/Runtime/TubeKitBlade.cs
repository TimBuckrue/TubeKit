// One of the template's blades on a melee weapon's node. Data only: the exporter (Editor\Export) reads it. Unity needs
// each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Puts one of the template's blades on this node: the blade cuts and stabs from the node's origin along its blue (z)
    /// axis. The starter places it on the template's blade, so a model of about the template's size needs nothing changed
    /// here. Every value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Blade")]
    public sealed class TubeKitBlade : MonoBehaviour
    {
        /// <summary>The template's blade, as its sheet numbers it, from 0.</summary>
        [Tooltip("The template's blade, as its sheet numbers it. Most templates have one blade, 0.")]
        public int blade;

        /// <summary>How far the blade cuts along the node's z axis, or off for the template's.</summary>
        [Tooltip("Meters along the node's z axis the blade cuts. Off: the template's.")]
        public OptionalFloat length = OptionalFloat.Unset(0.1f);

        /// <summary>The blade's width, or off for the template's.</summary>
        [Tooltip("Meters. Off: the template's.")]
        public OptionalFloat width = OptionalFloat.Unset(0.02f);

        /// <summary>How easily it cuts, or off for the template's.</summary>
        [Tooltip("How easily it cuts, 0 or more. Off: the template's.")]
        public OptionalFloat sharpness = OptionalFloat.Unset(1f);

        /// <summary>On: the blade cuts with this node's colliders.</summary>
        [Tooltip("On: the blade cuts with the colliders of this node and its children. Needed when the item takes its colliders from its nodes.")]
        public bool collidersFromThisNode;
    }
}
