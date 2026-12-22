// The trigger of an attachment that finds a mount. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The trigger of an attachment that finds a mount. Its box colliders are the trigger.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Mount Sensor")]
    public sealed class TubeKitMountSensor : MonoBehaviour
    {
    }
}
