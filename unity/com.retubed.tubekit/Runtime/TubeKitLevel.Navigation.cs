// The TubeKit Level's field of the level feature "navigation" (Editor\Levels\Features\NavigationFeature.Editor.cs
// exports it). A scene saved before the field existed opens with it on.
using UnityEngine;

namespace TubeKit.Unity
{
    public sealed partial class TubeKitLevel
    {
        [Tooltip("Builds where enemies can walk from the level's colliders when it loads. The VendO's Sosig spawner needs it too.")]
        public bool enemyNavigation = true;
    }
}
