// A skin on the game's own items (item package format 8). Data only: the exporter (Editor\Export) reads it. Unity needs
// each component in a file of its own name.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>How a skin's Base Map meets the game's base map.</summary>
    public enum SkinMode
    {
        /// <summary>Laid over the game's base map by its alpha: clear shows the game's, solid shows yours.</summary>
        Overlay = 0,
        /// <summary>In the game's base map's place.</summary>
        Replace = 1,
    }

    /// <summary>One of the item's materials by the game's name, and what the skin changes on it.</summary>
    [Serializable]
    public sealed class TubeKitSkinMaterial
    {
        /// <summary>The game's name of the material, as the item sheet lists it.</summary>
        [Tooltip("The game's name of the material. Read the item to fill the list.")]
        public string material = "";

        /// <summary>Overlay lays the Base Map over the game's by its alpha. Replace puts it in the game's place.</summary>
        [Tooltip("Overlay: your Base Map is laid over the game's by its alpha. Replace: your Base Map is the base map.")]
        public SkinMode mode = SkinMode.Overlay;

        /// <summary>The color map on the item's UV layout, or none for the game's.</summary>
        [Tooltip("Optional. Your paint on the item's UV layout. Write UV Layout shows where each part goes.")]
        public Texture2D baseMap;

        /// <summary>The normal map, or none for the game's.</summary>
        [Tooltip("Optional. Imported as a normal map. Empty: the game's.")]
        public Texture2D normalMap;

        /// <summary>The packed map (occlusion, roughness, metal), Replace only, or none for the game's.</summary>
        [Tooltip("Optional, Replace only. Occlusion in red, roughness in green, metal in blue, imported with sRGB off. Empty: the game's.")]
        public Texture2D packedMap;

        /// <summary>The tint, or off for the game's.</summary>
        [Tooltip("On: the base map is tinted with this color. Off: the game's tint.")]
        public OptionalColor tint = OptionalColor.Unset(Color.white);

        /// <summary>The normal map's strength, or off for the game's.</summary>
        [Tooltip("On: the normal map's strength. Off: the game's.")]
        public OptionalFloat normalStrength = OptionalFloat.Unset(1f);
    }

    /// <summary>
    /// A skin on the game's own items: every copy of each item it names draws with it, found, bought, or brought back by a
    /// save. Put it on the root of a prefab of its own, with no TubeKit Item, and list the prefab with the mod's items.
    /// A material the skin leaves empty stays the game's.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Skin")]
    public sealed class TubeKitSkin : MonoBehaviour
    {
        /// <summary>The skin's ID, unique among the mod's skins.</summary>
        [Tooltip("Unique among the mod's skins. Letters, digits, and underscores.")]
        public string id = "";

        /// <summary>The name players see on the Skins page.</summary>
        [Tooltip("The name players see on the Skins page of the wrist menu.")]
        public string skinName = "";

        /// <summary>The game items it is for, by ID. Items that share a UV layout can share a skin.</summary>
        [Tooltip("The game items it is for, such as G17Gen3. Items that share a UV layout can share a skin.")]
        public List<string> items = new List<string>();

        /// <summary>The item's materials and what the skin changes on each.</summary>
        public List<TubeKitSkinMaterial> materials = new List<TubeKitSkinMaterial>();
    }
}
