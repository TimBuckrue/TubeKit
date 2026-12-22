// A magnifying scope of the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// A magnifying scope, the game's own copied from a game item. Put it on the eyepiece lens: a node that draws a mesh,
    /// such as a Quad, with +z pointing from the eye to the target. An item has one sight.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Scope")]
    public sealed class TubeKitScope : MonoBehaviour
    {
        [Tooltip("The game item whose scope it copies, such as Scope_VRZ_1_6x24mm.")]
        public string copyFrom = "Scope_VRZ_1_6x24mm";

        [Tooltip("A node of the item that draws the front lens. Empty: none.")]
        public GameObject objective;

        [Tooltip("The lowest and highest zoom, the lowest above 0. Off: the game scope's.")]
        public OptionalRange zoom = OptionalRange.Unset(1f, 6f);

        [Tooltip("The view through the eyepiece at the lowest zoom, in degrees, above 0 and below 90. Off: the game scope's.")]
        public OptionalFloat fieldOfView = OptionalFloat.Unset(10f);

        [Tooltip("A node of the item a hand twists to zoom. It turns about its own z. Empty: none.")]
        public GameObject ring;

        [Tooltip("How far the ring turns from the lowest zoom to the highest, in degrees, not 0. Off: the game scope's.")]
        public OptionalFloat ringTurn = OptionalFloat.Unset(90f);

        [Tooltip("A picture of the reticle: white where it shows. Empty: the game scope's reticles.")]
        public Texture2D reticle;

        [Tooltip("How wide the whole reticle picture is seen at the lowest zoom, in degrees, above 0.")]
        public float reticleSize = 1f;
    }
}
