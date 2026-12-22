// A round made from a game round as its template. Data only: the exporter
// (Editor\Export) reads it. Unity needs each component in a file of its own name.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>The projectile of a round of its own. Each value left off keeps the template's projectile's.</summary>
    [Serializable]
    public sealed class ProjectileSettings
    {
        [Tooltip("Kilograms, above 0.")]
        public OptionalFloat mass;

        [Tooltip("Meters, above 0.")]
        public OptionalFloat diameter;

        [Tooltip("Meters, above 0.")]
        public OptionalFloat length;

        [Tooltip("A factor on the template's damage, above 0.")]
        public OptionalFloat damageScale = OptionalFloat.Unset(1f);

        [Tooltip("A factor on the template's drag, above 0.")]
        public OptionalFloat dragScale = OptionalFloat.Unset(1f);
    }

    /// <summary>
    /// Makes the item a round: a new load copied from a game round. Put it on the root beside TubeKit Item. The nodes are
    /// the look, with the origin at the case head and +z toward the bullet. Every value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Round")]
    public sealed class TubeKitRound : MonoBehaviour
    {
        [Tooltip("The game round it is made from, such as Round_9x19mm_FMJ_115gr.")]
        public string template = "";

        [Tooltip("Empty: the template's caliber. own:<ID>: a caliber of the mod's own, from the profile's definitions.")]
        public string caliber = "";

        [Tooltip("The live round's mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(0.01f);

        [Tooltip("The nodes drawn on a live round. Empty: every drawn node not in Spent Nodes.")]
        public List<GameObject> liveNodes = new List<GameObject>();

        [Tooltip("The nodes drawn on a spent case. Empty: the template's spent case.")]
        public List<GameObject> spentNodes = new List<GameObject>();

        [Tooltip("Projectiles per shot, 0 or more. 0 is a blank.")]
        public OptionalInt projectiles = OptionalInt.Unset(1);

        [Tooltip("The base muzzle velocity in m/s, above 0. Not with Velocity Scale.")]
        public OptionalFloat velocity = OptionalFloat.Unset(350f);

        [Tooltip("A factor on the template's velocity, above 0. Not with Velocity.")]
        public OptionalFloat velocityScale = OptionalFloat.Unset(1f);

        [Tooltip("A factor on the template's peak pressure, above 0. It changes how gas guns cycle.")]
        public OptionalFloat pressureScale = OptionalFloat.Unset(1f);

        [Tooltip("A factor on the template's recoil, above 0.")]
        public OptionalFloat recoilScale = OptionalFloat.Unset(1f);

        [Tooltip("The pattern's spread in MOA, 0 or more.")]
        public OptionalFloat spread;

        [Tooltip("MOA added to the gun's. It may be below 0.")]
        public OptionalFloat inaccuracy;

        [Tooltip("On: a projectile of its own, with the values below. Off: the template's projectile, shared.")]
        public bool ownProjectile;

        public ProjectileSettings projectile = new ProjectileSettings();

        [Tooltip("The load may turn up as loot.")]
        public bool inLoot;
    }
}
