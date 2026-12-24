// Makes a level a dynamic shooting course: put it on the TubeKit Level's GameObject. Data only: the exporter
// (Editor\Levels\Features\CourseFeature.Editor.cs) reads it. The course's name, description, and picture are the TubeKit
// Level's, its start is the TubeKit Player Start, its areas are TubeKit Course Areas, and its targets are TubeKit Spawns
// of the kind Course Target. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The kit the player gets in the Predefined mode.</summary>
    public enum CourseKit
    {
        [InspectorName("None (eye protection, gloves, and the outfit)")] None = 0,
        [InspectorName("Glock")] Glock = 1,
        [InspectorName("1911")] Modern1911 = 2,
        [InspectorName("1911, Climbing")] Modern1911Climbing = 3,
        [InspectorName("1911, Light")] Modern1911Light = 4,
        [InspectorName("Mosin-Nagant")] MosinNagant = 5,
        [InspectorName("Python")] Python = 6,
    }

    /// <summary>Makes the level a dynamic shooting course, listed in the course picker of the game's Dynamic Shooting scene.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Course")]
    public sealed class TubeKitCourse : MonoBehaviour
    {
        [Tooltip("The pack the course is listed in, in the course picker. Empty: the mod's name. Courses of the mod with the same pack name share a pack.")]
        public string pack = "";

        [Tooltip("The pack's cover in the picker: a PNG or JPG about 600 x 900. Empty: the game's own cover.")]
        public Texture2D packPicture;

        [Tooltip("The score of the bronze medal: the hit factor times 1000. A hit factor is the points per second.")]
        public int bronze = 2000;

        [Tooltip("The score of the silver medal: the hit factor times 1000.")]
        public int silver = 4000;

        [Tooltip("The score of the gold medal: the hit factor times 1000.")]
        public int gold = 6000;

        [Tooltip("The kit the player gets in the Predefined mode. In the Open mode the player keeps their own items.")]
        public CourseKit kit = CourseKit.Glock;

        [Tooltip("The stop button: the run ends when it is pressed or shot. Place the object where the button's top is.")]
        public Transform stopButton;

        [Tooltip("A second stop button, or none.")]
        public Transform secondStopButton;
    }
}
