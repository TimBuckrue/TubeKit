// A melee weapon made from a game melee item as its template. Data only: the exporter (Editor\Export) reads it. Unity
// needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// Makes the item a melee weapon on a game melee item: a knife, a club, a tool, or brass knuckles that swings, cuts,
    /// stabs, and is thrown as the template does, drawn with the item's children. Put it on the root beside TubeKit Item.
    /// A node with a TubeKit Blade moves one of the template's blades, and a TubeKit Point with Grip moves the hold. Every
    /// value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Melee")]
    public sealed class TubeKitMelee : MonoBehaviour
    {
        /// <summary>The game melee item it is made from.</summary>
        [Tooltip("The game melee item it is made from, such as KitchenKnife. Not an enemy's weapon or a bayonet.")]
        public string template = "";

        /// <summary>Whose colliders it has.</summary>
        [Tooltip("Auto: the nodes' colliders when a node has one, else the template's. With the nodes' colliders, each TubeKit Blade needs Colliders From This Node.")]
        public ColliderSource colliders = ColliderSource.Auto;

        /// <summary>The blunt damage multiplier, or off for the template's.</summary>
        [Tooltip("How hard a blunt hit is, times the template's damage rule. Off: the template's.")]
        public OptionalFloat bluntDamage = OptionalFloat.Unset(1f);

        /// <summary>The mass in kilograms, or off for the template's.</summary>
        [Tooltip("The mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(0.3f);
    }
}
