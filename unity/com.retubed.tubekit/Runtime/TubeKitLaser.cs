// A laser of the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// A laser, the game's own copied from a game item: its beam leaves this node's origin along its +z. The hand on a
    /// grab point of the item switches it with the game's laser button, so the item needs a grab point.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Laser")]
    public sealed class TubeKitLaser : MonoBehaviour
    {
        [Tooltip("The game item whose laser it copies, such as Laser_Nstar.")]
        public string copyFrom = "Laser_Nstar";

        [Tooltip("The beam's color. Off: the game laser's. Above 1 is brighter.")]
        public OptionalColor color = OptionalColor.Unset(new Color(1f, 0f, 0f, 1f));

        [Tooltip("How far the beam reaches, in meters, above 0. Off: the game laser's.")]
        public OptionalFloat range = OptionalFloat.Unset(100f);

        [Tooltip("The laser is on when the item is built.")]
        public bool startsOn;
    }
}
