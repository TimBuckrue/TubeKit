// The fields of TubeKit Spawn of the kind Enemy (Editor\Levels\Features\EnemySpawnKind.Editor.cs exports them). A
// Patrol's points are the spawn's child objects, in their order.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Which side the enemies of a spawn are on.</summary>
    public enum SpawnTeam
    {
        [InspectorName("Auto")] Auto = 0,
        Hostile = 1,
        Friendly = 2,
        Infected = 3,
    }

    /// <summary>What the enemies of a spawn do until they see the player.</summary>
    public enum SpawnBehavior
    {
        Guard = 0,
        Wander = 1,
        Patrol = 2,
    }

    /// <summary>How a Patrol goes round its points.</summary>
    public enum SpawnLoop
    {
        Loop = 0,
        [InspectorName("Back And Forth")] BackAndForth = 1,
    }

    public sealed partial class TubeKitSpawn
    {
        [Tooltip("The kind of enemy: a Sosig profile of the game. Choose it with the search button.")]
        public string enemy = "";

        [Tooltip("Auto: Infected for Greydogs, Friendly for the Hub's people, Hostile for the rest. Teams fight each other.")]
        public SpawnTeam team = SpawnTeam.Auto;

        [Tooltip("Guard stands at the spawn and looks around. Wander walks about inside a circle. Patrol walks along the spawn's child points, in order.")]
        public SpawnBehavior behavior = SpawnBehavior.Guard;

        [Tooltip("How many enemies of this kind stand here, 1 to 8. The others stand around the first.")]
        [Range(1, 8)]
        public int count = 1;

        [Tooltip("How far a Wander goes from the spawn, in meters.")]
        [Range(1f, 50f)]
        public float radius = 5f;

        [Tooltip("Loop goes from the last point back to the first. Back And Forth turns at each end.")]
        public SpawnLoop loop = SpawnLoop.Loop;

        [Tooltip("Seconds after one of them dies until another comes, while the player is 15 m or more away. 0 is never. 5 to 3600.")]
        [Min(0f)]
        public float respawn = 0f;

        [Tooltip("Security leaves the player alone until shot at.")]
        public bool neutral = false;

        [Tooltip("Only the held weapon, nothing in the inventory to loot.")]
        public bool noLoot = false;
    }
}
