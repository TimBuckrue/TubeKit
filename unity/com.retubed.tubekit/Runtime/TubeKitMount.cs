// A mount of the item that attachments go on. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// A mount attachments go on, such as a rail on a prop or a second rail on an attachment. The rail's middle is this
    /// node's origin, it runs along +z, and attachments sit on its +y side.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Mount")]
    public sealed class TubeKitMount : MonoBehaviour
    {
        [Tooltip("The mount type: a game mount type's full content ID, or own:<ID> for one of the profile's Mount Types. Empty: the Picatinny rail.")]
        public string mountType = "";

        [Tooltip("Meters along z, centered on the node, 0 or more. 0 is one place.")]
        [Min(0f)] public float length = 0.1f;
    }
}
