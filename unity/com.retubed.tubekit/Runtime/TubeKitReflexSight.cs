// A reflex or holographic sight of the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// A reflex or holographic sight, the game's own copied from a game item. Put it on the lens: a node that draws a mesh,
    /// such as a Quad, with +z pointing from the eye to the target. An item has one sight.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Reflex Sight")]
    public sealed class TubeKitReflexSight : MonoBehaviour
    {
        [Tooltip("The game item whose sight it copies, such as Reflex_MicroT2.")]
        public string copyFrom = "Reflex_MicroT2";

        [Tooltip("Game's: as the game sight. On: drawn as a holographic sight. Off: drawn as a reflex sight.")]
        public HolographicMode holographic = HolographicMode.Game;

        [Tooltip("How far away the reticle is seen, in meters, above 0. Off: the game sight's.")]
        public OptionalFloat distance = OptionalFloat.Unset(100f);

        [Tooltip("A picture of the reticle: white where it shows. Empty: the game sight's reticles.")]
        public Texture2D reticle;

        [Tooltip("How wide the whole reticle picture is seen, in degrees, above 0.")]
        public float reticleSize = 1f;

        [Tooltip("The reticle's colors the player steps through. Empty: the game sight's.")]
        public List<Color> colors = new List<Color>();

        [Tooltip("The reticle's brightness steps, each above 0. Empty: the game sight's.")]
        public List<float> brightness = new List<float>();
    }
}
