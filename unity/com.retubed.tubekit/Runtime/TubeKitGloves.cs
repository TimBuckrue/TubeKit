// A glove skin made from a game glove as its template. Data only: the exporter
// (Editor\Export) reads it. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Makes the item a glove skin: the game glove's hand mesh drawn with the maps below, on both hands, worn from the
    /// wrist menu's glove slots. Put it on the root beside TubeKit Item. A map or value left off keeps the template's.
    /// The item's children draw the pickup object. With none that draws, the pickup object is the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Gloves")]
    public sealed class TubeKitGloves : MonoBehaviour
    {
        /// <summary>The game glove it is made from.</summary>
        [Tooltip("The game glove it is made from, such as Gloves_Tactical_1. Its material must be on the game's standard shader.")]
        public string template = "";

        /// <summary>The color map, drawn on both hands on the template's UV layout. Required.</summary>
        [Tooltip("The color map, one texture for both hands, on the template's UV layout, and the whole of their color: a colorway glove's own colors are not drawn under it. Write UV Layout shows where each part goes.")]
        public Texture2D baseMap;

        /// <summary>The normal map, or none for the template's.</summary>
        [Tooltip("Optional. Imported as a normal map. Empty: the template's.")]
        public Texture2D normalMap;

        /// <summary>The packed map (occlusion, roughness, metal), or none for the template's.</summary>
        [Tooltip("Optional. Occlusion in red, roughness in green, metal in blue, imported with sRGB off. Empty: the template's.")]
        public Texture2D packedMap;

        /// <summary>The tint, or off for the template's.</summary>
        [Tooltip("On: the base map is multiplied by this color. Off: the template's tint.")]
        public OptionalColor tint = OptionalColor.Unset(Color.white);

        /// <summary>The normal map's strength, or off for the template's.</summary>
        [Tooltip("On: the normal map's strength. Off: the template's.")]
        public OptionalFloat normalStrength = OptionalFloat.Unset(1f);

        /// <summary>The pickup object's mass in kilograms, or off for the template's.</summary>
        [Tooltip("The pickup object's mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(0.2f);
    }
}
