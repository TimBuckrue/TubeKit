// Shows a node only while a toggle is on. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The node and everything under it are shown only while the named toggle is on.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Show When")]
    public sealed class TubeKitShowWhen : MonoBehaviour
    {
        [Tooltip("The name of a TubeKit Toggle on the item's root.")]
        public string toggleName = "Light";
    }
}
