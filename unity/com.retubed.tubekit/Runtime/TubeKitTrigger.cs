// Sends a signal when something happens to the level part it is on. Data only: the exporter
// (Editor\Levels\Features\MotionSignals.Editor.cs) reads it. For The player enters and The player leaves, the zone is a
// Box, Sphere, or Capsule Collider with Is Trigger on the same GameObject. Several may sit on one GameObject.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    public enum TriggerWhen
    {
        [Tooltip("The player's head or feet come into the zone: a Box, Sphere, or Capsule Collider with Is Trigger on this object.")]
        ThePlayerEnters = 0,
        [Tooltip("The player's head and feet are both out of the zone again.")]
        ThePlayerLeaves = 1,
        [Tooltip("A hand's fingertip touches this object's colliders, as the game's own buttons are pressed.")]
        AHandTouchesIt = 2,
        [Tooltip("A bullet hits this object's colliders.")]
        ItIsShot = 3,
        [Tooltip("The level is shown, at the start.")]
        TheLevelLoads = 4,
        [Tooltip("Another signal arrives.")]
        ASignalArrives = 5,
        [Tooltip("This object's motion (its TubeKit Motion and clip) gets to the end of its clip.")]
        ItsMotionReachesTheEnd = 6,
        [Tooltip("This object's motion gets back to the start of its clip.")]
        ItsMotionReachesTheStart = 7,
    }

    /// <summary>Sends a signal when something happens to this level part.</summary>
    [AddComponentMenu("TubeKit/TubeKit Trigger")]
    public sealed class TubeKitTrigger : MonoBehaviour
    {
        [Tooltip("What makes it send.")]
        public TriggerWhen when = TriggerWhen.ThePlayerEnters;

        [Tooltip("The signal it waits for.")]
        public string signalIn = "";

        [Tooltip("The signal it sends: a name of 1 to 40 letters, digits, spaces, hyphens, and underscores. Case does not count.")]
        public string send = "";

        [Tooltip("Seconds of game time before it sends, 0 to 3600.")]
        [Min(0f)] public float delay;

        [Tooltip("Sends again every so many seconds, for as long as the level stands. 0 is never. 0.1 to 3600.")]
        [Min(0f)] public float repeatEvery;

        [Tooltip("Sends only the first time. Off: it can send again, with half a second's rest between.")]
        public bool onlyOnce;
    }
}
