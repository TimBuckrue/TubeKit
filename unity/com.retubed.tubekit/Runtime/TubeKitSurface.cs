// The game surface of the colliders on a GameObject. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The game surface of the colliders on this GameObject: bullet impacts and sounds follow it.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Surface")]
    public sealed class TubeKitSurface : MonoBehaviour
    {
        [Tooltip("A game surface's ID, such as MildSteel_10mm.")]
        public string surface = "";
    }
}
