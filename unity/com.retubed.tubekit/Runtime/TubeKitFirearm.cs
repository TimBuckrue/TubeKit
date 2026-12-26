// A gun made from a game gun as its template. Data only: the exporter
// (Editor\Export) reads it. Its parts are TubeKit Part components on the nodes, and its points are TubeKit Point
// components. Unity needs each component in a file of its own name.
using System;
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

    /// <summary>Which hand works a control of the gun, by the hand that holds the gun where the control is worked from.</summary>
    public enum ControlHand
    {
        [Tooltip("The template's.")]
        [InspectorName("As the template")]
        Template = 0,
        [Tooltip("Either hand works it.")]
        [InspectorName("Either hand")]
        Both = 1,
        [Tooltip("Only the left hand works it.")]
        [InspectorName("Left hand only")]
        Left = 2,
        [Tooltip("Only the right hand works it.")]
        [InspectorName("Right hand only")]
        Right = 3,
        [Tooltip("No hand works it by its button.")]
        [InspectorName("No hand")]
        None = 4,
    }

    /// <summary>
    /// Which hand works each control a hand works by a button. The hand is the one that holds the gun where the control
    /// is worked from, the main grip for most controls. A hand pose is only a look: this decides which hand works it.
    /// </summary>
    [Serializable]
    public sealed class FirearmHands
    {
        [Tooltip("The magazine release.")]
        public ControlHand magazineRelease;

        [Tooltip("Dropping the slide or bolt from its catch.")]
        public ControlHand slideRelease;

        [Tooltip("Locking the slide or bolt back on its catch.")]
        public ControlHand slideLock;

        [Tooltip("Letting a pump gun's round carrier down from where it is held up, such as the SPAS-12's.")]
        public ControlHand carrierRelease;

        [Tooltip("A selector with a safe position and one way to fire, such as a thumb safety.")]
        public ControlHand safety;

        [Tooltip("Any other fire selector.")]
        public ControlHand selector;

        [Tooltip("An action lock worked by a button, such as the SPAS-12's.")]
        public ControlHand actionLock;

        [Tooltip("A revolver's cylinder release.")]
        public ControlHand cylinderRelease;

        [Tooltip("A revolver's ejector worked by a button.")]
        public ControlHand ejector;

        [Tooltip("A revolver's hammer cocked by a button.")]
        public ControlHand hammer;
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

        [Tooltip("The muzzle mount types it takes, which decide the muzzle devices that go on, as full content IDs. Empty: the template's.")]
        public List<string> muzzleMounts = new List<string>();

        [Tooltip("On: it takes no muzzle device at all.")]
        public bool noMuzzleDevice;

        [Tooltip("Meters, above 0 and at most 0.1: the length of each thread of its muzzle mount. Off: the template's, or 15.75 mm.")]
        public OptionalFloat muzzleThreadLength = OptionalFloat.Unset(0.01575f);

        [Tooltip("Which hand works each control. As the template: the template's.")]
        public FirearmHands hands = new FirearmHands();
    }
}
