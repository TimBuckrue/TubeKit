// A gun made from a game gun as its template. Data only: the exporter
// (Editor\Export) reads it. Its parts are TubeKit Part components on the nodes, and its points are TubeKit Point
// components. Unity needs each component in a file of its own name.
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Which of the template gun's renderers are hidden.</summary>
    public enum FirearmHide
    {
        [Tooltip("Every renderer of the template.")]
        All = 0,
        [Tooltip("Only the parts a node is bound to.")]
        Bound = 1,
        [Tooltip("The template's objects named in the list.")]
        Listed = 2,
    }

    /// <summary>
    /// Makes the item a gun on a game gun: a self-loading gun, a pump gun, a bolt action, a break action, a rolling block,
    /// or a revolver. Put it on the root beside TubeKit Item. The root
    /// is the template's root: build the model in the template's frame, so the grip, the well, and the chamber line up.
    /// Every value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Firearm")]
    public sealed class TubeKitFirearm : MonoBehaviour
    {
        [Tooltip("The game gun it is made from, such as G17Gen3, Model37, M24A1, ThrowbackSingleShotgun_12Gauge, RollingBlockRifle8x50, or PythonRevolver.")]
        public string template = "";

        [Tooltip("The gun's mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(1f);

        [Tooltip("Which of the template's renderers are hidden.")]
        public FirearmHide hideTemplate = FirearmHide.All;

        [Tooltip("For Listed: the names of the template's objects to hide.")]
        public List<string> hideTemplateNames = new List<string>();

        [Tooltip("Whose colliders the gun has. The nodes' colliders move with the part their node is bound to.")]
        public ColliderSource colliders = ColliderSource.Auto;

        [Tooltip("Meters, 0 or more: the drawn travel of the slide or carrier. The simulated travel stays the template's. Only for a self-loading or pump gun.")]
        public OptionalFloat slideTravel;

        [Tooltip("A factor on the template's recoil, above 0.")]
        public OptionalFloat recoilFactor = OptionalFloat.Unset(1f);

        [Tooltip("The gun's inaccuracy in MOA, 0 or more.")]
        public OptionalFloat inaccuracyMOA;

        [Tooltip("A game gun whose shot sound it uses. Empty: the template's.")]
        public string shotSoundFrom = "";

        [Tooltip("On: the template's classification tags are copied, so goals that ask for its action count this gun.")]
        public bool keepTags;

        [Tooltip("The calibers its chamber takes: template, own:<ID>, or a game caliber's ID. Empty: the template's.")]
        public List<string> calibers = new List<string>();

        [Tooltip("The magazine fits its well takes: template, own:<ID>, or a game fit's ID. Empty: the template's.")]
        public List<string> fits = new List<string>();
    }
}
