// Where the level's VendO stands. Data only: the exporter reads its position and turn. The VendO's screen and tray face
// along the blue arrow, so point it toward where the player comes from. The Scene view draws the VendO's size.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Where the level's VendO stands: on this point, its screen facing the blue arrow.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit VendO Place")]
    public sealed class TubeKitVendoPlace : MonoBehaviour
    {
        /// <summary>about the size of the game's VendO, in its own space: width, height, depth</summary>
        public static readonly Vector3 Size = new Vector3(1.3f, 2.3f, 0.9f);

        void OnDrawGizmos()
        {
            var t = transform;
            Gizmos.matrix = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
            Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
            Gizmos.DrawWireCube(new Vector3(0f, Size.y / 2f, 0f), Size);
            Gizmos.color = new Color(0.2f, 0.5f, 1f, 1f);
            float front = Size.z / 2f;
            Gizmos.DrawLine(new Vector3(0f, 1.2f, front), new Vector3(0f, 1.2f, front + 0.8f));
            Gizmos.DrawLine(new Vector3(0f, 1.2f, front + 0.8f), new Vector3(0.15f, 1.2f, front + 0.6f));
            Gizmos.DrawLine(new Vector3(0f, 1.2f, front + 0.8f), new Vector3(-0.15f, 1.2f, front + 0.6f));
        }
    }
}
