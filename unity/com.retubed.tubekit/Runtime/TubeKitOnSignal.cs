// Does one thing to the level part it is on when a signal arrives. Data only: the exporter
// (Editor\Levels\Features\MotionSignals.Editor.cs) reads it, and its inspector offers the actions this object can take.
// Several may sit on one GameObject.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Does one thing to this level part when a signal arrives.</summary>
    [AddComponentMenu("TubeKit/TubeKit On Signal")]
    public sealed class TubeKitOnSignal : MonoBehaviour
    {
        [Tooltip("The signal it waits for. Case does not count.")]
        public string signal = "";

        [Tooltip("What it does: play its motion, show or hide it, and more. The menu lists what this object can do.")]
        public string action = "";

        void Reset()
        {
            action = GetComponent<Animator>() != null || GetComponent<Animation>() != null ? "play" : "toggleShown";
        }
    }
}
