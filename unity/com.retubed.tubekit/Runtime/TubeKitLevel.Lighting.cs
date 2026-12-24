// The TubeKit Level's field of the level feature "lighting" (Editor\Levels\Features\LightingFeature.Editor.cs exports
// it). Everything else of the feature is Unity's own: the Lighting window, Reflection Probes, Light Probe Groups, and the
// Environment's skybox.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>the size of a face of the level's sky cubemap</summary>
    public enum LevelSkySize
    {
        [InspectorName("512")]
        [Tooltip("512 x 512 a face. Sharp enough for most skies, 1.5 MB in the game.")]
        Size512 = 512,
        [InspectorName("1024")]
        [Tooltip("1024 x 1024 a face, for a sky with fine detail, such as stars or a skyline. 6 MB in the game.")]
        Size1024 = 1024,
    }

    public sealed partial class TubeKitLevel
    {
        [Tooltip("The size of each face of the sky's cubemap. 512 is sharp enough for most skies.")]
        public LevelSkySize skySize = LevelSkySize.Size512;
    }
}
