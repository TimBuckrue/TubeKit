// The point of an attachment that sits on a mount. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The point of an attachment that sits on a mount: y out of the mount, z along it.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Attach Point")]
    public sealed class TubeKitAttachPoint : MonoBehaviour
    {
    }
}
