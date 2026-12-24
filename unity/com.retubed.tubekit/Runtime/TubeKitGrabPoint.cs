// A place a hand holds the item. Data only: the exporter (Editor\Export) reads it.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    public enum GrabShape { Point = 0, Edge = 1 }

    public enum GrabHands { Both = 0, Left = 1, Right = 2 }

    /// <summary>
    /// A place a hand holds the item. It copies the hold of a game item. Put it on an empty child of the node it hangs
    /// on. Its own position and rotation place it. It is not a node: it has no mesh, collider, or children. It is for a prop
    /// or an attachment. A round, a magazine, or a gun made from a template keeps the template's grab points.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Grab Point")]
    public sealed class TubeKitGrabPoint : MonoBehaviour
    {
        [Tooltip("Unique among the item's grab points. Empty: the GameObject's name.")]
        public string pointName = "";

        [Tooltip("The game item whose hold it copies, such as Laser_Nstar.")]
        public string copyFrom = "";

        [Tooltip("The name of that item's grab point. Empty: its first one.")]
        public string copyPoint = "";

        public GrabShape shape = GrabShape.Point;

        [Tooltip("An edge's length in meters.")]
        [Min(0f)] public float edgeLength;

        public bool slide;

        public bool nearOnly;

        public GrabHands hands = GrabHands.Both;

        [Min(0.0001f)] public float distanceMultiplier = 1f;

        [Tooltip("Copies of the grab point turned about the axis below.")]
        [Range(0, 64)] public int copiesAround;

        public Vector3 copiesAxis = Vector3.up;
    }
}
