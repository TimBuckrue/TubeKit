// A part of a game item drawn by a node of the item (item package format 8, a node's gamePart). Data only: the exporter
// (Editor\Export) reads it. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Draws a part of a game item at this object, in place of a mesh of its own. The mod holds only the reference: the
    /// game supplies the meshes and materials when it runs. Put it on a child of the item, with no Mesh Renderer of its own.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Game Part")]
    public sealed class TubeKitGamePart : MonoBehaviour
    {
        /// <summary>The game item the part comes from, by ID.</summary>
        [Tooltip("The game item the part comes from, such as G17Gen3.")]
        public string item = "";

        /// <summary>The path of an object in the item, or empty for the whole item.</summary>
        [Tooltip("The part: the path of an object in the item, from its item sheet. Empty: the whole item.")]
        public string part = "";

        /// <summary>True: the part's own colliders come too.</summary>
        [Tooltip("On: the part's boxes, spheres, capsules, and mesh colliders come too. Off: only your own colliders.")]
        public bool colliders;
    }
}
