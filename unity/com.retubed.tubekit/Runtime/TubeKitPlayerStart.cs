// Where the player stands when the level loads, and where the game's reset puts them. Data only: the exporter reads
// its position and its turn about the vertical. The Scene view draws a person of 1.8 m and the way they face.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Where the player stands when the level loads: on the floor below this point, facing its blue arrow.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Player Start")]
    public sealed class TubeKitPlayerStart : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            var t = transform;
            var fwd = Vector3.ProjectOnPlane(t.forward, Vector3.up);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            Gizmos.matrix = Matrix4x4.TRS(t.position, Quaternion.LookRotation(fwd, Vector3.up), Vector3.one);
            Gizmos.color = new Color(0.2f, 0.9f, 0.3f, 0.9f);
            Gizmos.DrawWireCube(new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 1.8f, 0.3f));
            Gizmos.DrawWireSphere(new Vector3(0f, 1.65f, 0f), 0.12f);
            Gizmos.color = new Color(0.2f, 0.5f, 1f, 1f);
            Gizmos.DrawLine(new Vector3(0f, 0.05f, 0f), new Vector3(0f, 0.05f, 0.8f));
            Gizmos.DrawLine(new Vector3(0f, 0.05f, 0.8f), new Vector3(0.15f, 0.05f, 0.6f));
            Gizmos.DrawLine(new Vector3(0f, 0.05f, 0.8f), new Vector3(-0.15f, 0.05f, 0.6f));
        }
    }
}
