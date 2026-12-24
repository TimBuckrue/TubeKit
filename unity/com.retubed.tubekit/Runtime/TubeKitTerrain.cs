// What a level's terrain needs that Unity's Terrain has no field for. Data only: the level export
// (Editor\Levels\LevelPassTerrain.cs) reads it. A terrain without it exports with the defaults written here.
// Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>How finely the game's ground follows the terrain's heightmap.</summary>
    public enum TerrainMeshDetail
    {
        /// <summary>every height sample</summary>
        Full = 1,
        /// <summary>every second sample</summary>
        Half = 2,
        /// <summary>every fourth sample</summary>
        Quarter = 4,
    }

    /// <summary>How the game builds a level's Unity terrain: its detail, its ground material and tint, its surfaces, and its trees.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Terrain))]
    [AddComponentMenu("TubeKit/TubeKit Terrain")]
    public sealed class TubeKitTerrain : MonoBehaviour
    {
        [Tooltip("How finely the game's ground follows the heightmap. Full uses every height sample, Half every second, and Quarter every fourth. Less detail draws and loads faster.")]
        public TerrainMeshDetail meshDetail = TerrainMeshDetail.Full;

        [Tooltip("The one material the whole terrain is drawn with, a URP Lit material. At Tiling 1 its texture repeats once a meter. Empty: a material made from the first terrain layer.")]
        public Material groundMaterial;

        [Tooltip("Tints the ground material with the colors of the painted terrain layers, each as it differs from the first layer's color, softened over a meter. Where the first layer is painted alone, the ground is as without the tint. It can only darken, so make the first layer the lightest.")]
        public bool tintFromLayers;

        [Tooltip("A game surface for each terrain layer, such as Concrete_Solid. Bullets hit the ground as the surface of the layer painted most there. Empty: the level's Default Surface.")]
        public string[] surfaces = new string[0];

        [Tooltip("Exports the terrain's trees, each as its prefab's meshes and colliders. Off leaves the trees out.")]
        public bool trees = true;
    }
}
