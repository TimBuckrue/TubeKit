// What the game places at this point of a level: a game item, an item of the mod, or an enemy. Data only: the level's
// export reads it (Editor\Levels\Features\SpawnsFeature.Editor.cs), and the Scene view draws it (SpawnGizmos).
// The fields of each kind are in a file of their own (TubeKitSpawn.<Kind>.cs), so a later kind adds its file and
// changes none of these. Unity needs each component in a file of its own name: this is that file.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>When a spawn places what it names.</summary>
    public enum SpawnStarts
    {
        [InspectorName("When The Level Loads")] Load = 0,
        [InspectorName("Waits For A Signal")] Signal = 1,
    }

    /// <summary>Places a game item, an item of the mod, or an enemy at this point when the level loads.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Spawn")]
    public sealed partial class TubeKitSpawn : MonoBehaviour
    {
        [Tooltip("What this spawn places.")]
        public string kind = "item";

        [Tooltip("When the level loads, or when a TubeKit On Signal on this object starts it. It starts once.")]
        public SpawnStarts starts = SpawnStarts.Load;
    }
}
