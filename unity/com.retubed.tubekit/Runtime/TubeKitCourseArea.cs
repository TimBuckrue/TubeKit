// An area of a shooting course the player shoots from: the Box Collider on the same GameObject, with Is Trigger on, is its
// shape. A shot fired while the head is outside every area costs 10 points, the game's rule. Data only: the exporter
// (Editor\Levels\Features\CourseFeature.Editor.cs) reads it. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>An area of a shooting course the player shoots from: the Box Collider beside it is its shape.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    [AddComponentMenu("TubeKit/TubeKit Course Area")]
    public sealed class TubeKitCourseArea : MonoBehaviour
    {
        void Reset()
        {
            var b = GetComponent<BoxCollider>();
            if (b == null) return;
            b.isTrigger = true;
            b.center = new Vector3(0f, 1.5f, 0f);
            b.size = new Vector3(3f, 3f, 3f);
        }
    }
}
