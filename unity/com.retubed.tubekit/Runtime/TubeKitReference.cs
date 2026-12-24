// A game item drawn in the Scene view beside the author's model, for comparing size, shape, and where parts sit. Data
// only: TubeKit for Unity draws it (Editor\UI\ReferenceItem.cs) from the item's sheet in UserSettings, and the exporter
// leaves this GameObject and everything under it out of the mod. It holds only the item's ID. Unity needs each
// component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>A game item drawn here in the Scene view, never part of the mod.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Reference")]
    public sealed class TubeKitReference : MonoBehaviour
    {
        [Tooltip("The game item drawn here, such as M1911A1.")]
        public string item = "";

        [Tooltip("On: drawn faint, so a model inside it shows.")]
        public bool seeThrough;

        void Reset()
        {
            // the author's own view: Unity's builds and TubeKit's export leave an EditorOnly object out
            gameObject.tag = "EditorOnly";
        }
    }
}
