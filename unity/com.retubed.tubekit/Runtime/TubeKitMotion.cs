// How a level part's animation plays in the game: when it starts, how it plays, and how fast. Data only: the exporter
// (Editor\Levels\Features\MotionFeature.Editor.cs) reads it beside the Animator or Animation on the same GameObject, whose
// clip is made in Unity's Animation window. Without it, a clip plays when the level loads, in a loop when its Loop Time
// is on and once when it is off.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    public enum MotionStarts
    {
        [Tooltip("It plays as soon as the level is shown.")]
        WhenTheLevelLoads = 0,
        [Tooltip("It stands at the clip's start until a TubeKit On Signal plays it.")]
        WaitsForASignal = 1,
    }

    public enum MotionPlays
    {
        [Tooltip("As the clip's Loop Time says: Loop when it is on, Once when it is off.")]
        AsTheClipSays = 0,
        [Tooltip("To the end of the clip, then it stays there.")]
        Once = 1,
        [Tooltip("To the end, then back to the start, then it stays there. A button that is pressed and comes back.")]
        ThereAndBack = 2,
        [Tooltip("To the end, then from the start again, forever.")]
        Loop = 3,
        [Tooltip("To the end, back to the start, and so on, forever. A target on a rail.")]
        PingPong = 4,
    }

    /// <summary>How a level part's animation plays: when it starts, how it plays, and how fast.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Motion")]
    public sealed class TubeKitMotion : MonoBehaviour
    {
        [Tooltip("When the clip starts to play.")]
        public MotionStarts starts = MotionStarts.WhenTheLevelLoads;

        [Tooltip("How the clip plays.")]
        public MotionPlays plays = MotionPlays.AsTheClipSays;

        [Tooltip("How fast the clip plays, 0.05 to 20. 1 is the speed it was made at.")]
        [Range(0.05f, 20f)] public float speed = 1f;
    }
}
