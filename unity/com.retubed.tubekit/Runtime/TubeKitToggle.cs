// A switch of the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    public enum ToggleButton { Secondary = 0, Primary = 1, Trigger = 2 }

    /// <summary>
    /// A switch of the item, flipped by a button of the hand that holds it. Put it on the item's root. Nodes with a
    /// TubeKit Show When of the same name are shown only while it is on.
    /// </summary>
    [AddComponentMenu("TubeKit/TubeKit Toggle")]
    public sealed class TubeKitToggle : MonoBehaviour
    {
        [Tooltip("Unique among the item's toggles.")]
        public string toggleName = "Light";

        [Tooltip("Secondary is B or Y. Primary is A or X. On an attachment, Primary also takes a held attachment off its mount, so use Secondary or Trigger.")]
        public ToggleButton button = ToggleButton.Secondary;

        [Tooltip("Its state when the item is built.")]
        public bool startsOn;

        [Tooltip("It works while the item is mounted.")]
        public bool worksWhileAttached = true;

        [Tooltip("Seconds. A longer press does not flip it.")]
        [Min(0.01f)] public float maxPress = 0.6f;

        public AudioClip soundOn;

        public AudioClip soundOff;
    }
}
