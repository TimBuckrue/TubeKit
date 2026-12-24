// The fields of TubeKit Spawn of the kind Course target (Editor\Levels\Features\CourseTargetKind.Editor.cs exports them).
using UnityEngine;

namespace TubeKit.Unity
{
    public sealed partial class TubeKitSpawn
    {
        [Tooltip("What the course target is: paper, a no-shoot, animated paper, steel, a spinner, a plate rack, a hand plinth, or a climb handle.")]
        public string targetType = "paper";

        [Tooltip("The target's shape. Each type has its own. A Tuxedo is paper with a no-shoot over it.")]
        public string targetVariant = "";

        [Tooltip("How animated paper moves when it starts.")]
        public string targetMotion = "slideUp";

        [Tooltip("The signal that starts animated paper. Empty: it starts when the run starts.")]
        public string targetStartsOn = "";

        [Tooltip("Steel: the signal it sends when it falls. Hand plinth: the signal it sends while a hand holds it.")]
        public string targetSends = "";

        [Tooltip("Hand plinth: the signal it sends when the hand lets go.")]
        public string targetSendsOff = "";
    }
}
