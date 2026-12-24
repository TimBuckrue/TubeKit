// A part of a gun's model drawn or not by whether something is on a mount of the gun (item package format 8, a node's
// mountCover). Data only: the exporter (Editor\Export) reads it. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Which of the gun's mounts a TubeKit Mount Cover follows.</summary>
    public enum CoverMount
    {
        [Tooltip("The gun's muzzle mount, where muzzle devices go on.")]
        Muzzle = 0,
        [Tooltip("A rail by its name: the template's or a rail of the gun's own.")]
        Rail = 1,
    }

    /// <summary>What the part does while something is on the mount.</summary>
    public enum WhileMounted
    {
        [Tooltip("Hidden while something is on the mount, such as a thread protector.")]
        Hide = 0,
        [Tooltip("Drawn only while something is on the mount, such as bare threads or a longer barrel.")]
        Show = 1,
    }

    /// <summary>
    /// Draws this object and everything under it or not by whether something is on a mount of the gun: a thread protector
    /// that is gone while a muzzle device is on, or a part that shows only then. Put it on a child of a gun's item. Its
    /// colliders stay.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Mount Cover")]
    public sealed class TubeKitMountCover : MonoBehaviour
    {
        /// <summary>The mount it follows.</summary>
        [Tooltip("The mount it follows: the gun's muzzle mount, or a rail by its name.")]
        public CoverMount mount = CoverMount.Muzzle;

        /// <summary>For Rail: the rail's name.</summary>
        [Tooltip("For Rail: the name of the template's rail or of a rail of the gun's own.")]
        public string railName = "";

        /// <summary>What it does while something is on the mount.</summary>
        [Tooltip("Hide: hidden while something is on the mount. Show: drawn only then.")]
        public WhileMounted whileMounted = WhileMounted.Hide;
    }
}
