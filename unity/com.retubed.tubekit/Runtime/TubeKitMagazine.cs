// A magazine made from a game magazine as its template. Data only: the exporter
// (Editor\Export) reads it. Unity needs each component in a file of its own name.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>Which of the template magazine's renderers are hidden.</summary>
    public enum MagazineHide
    {
        [Tooltip("Body when a node draws, else None.")]
        Auto = 0,
        [Tooltip("Every renderer of the template but the follower, the spring, and the rounds.")]
        Body = 1,
        [Tooltip("Every renderer of the template.")]
        All = 2,
        [Tooltip("None: the template is drawn as it is.")]
        None = 3,
        [Tooltip("The template's objects named in the list.")]
        Listed = 4,
    }

    /// <summary>How the stack of rounds bends below the top round.</summary>
    public enum StackCurve
    {
        [Tooltip("The template's.")]
        Template = 0,
        [Tooltip("A straight stack.")]
        Straight = 1,
        [Tooltip("A curve of the radius below.")]
        Radius = 2,
    }

    /// <summary>The stack of a magazine of its own. Each value left off keeps the template's.</summary>
    [Serializable]
    public sealed class StackSettings
    {
        [Tooltip("Meters between rounds, above 0.")]
        public OptionalFloat spacing = OptionalFloat.Unset(0.01f);

        [Tooltip("Meters of straight stack before it curves, 0 or more.")]
        public OptionalFloat straight;

        [Tooltip("Template: the template's curve. Straight: no curve. Radius: the radius below.")]
        public StackCurve curve = StackCurve.Template;

        [Tooltip("Meters, above 0.")]
        [Min(0f)] public float curveRadius = 0.3f;

        [Tooltip("Moved once per round below the top round.")]
        public OptionalVector3 perRoundPosition;

        [Tooltip("Turned once per round below the top round. A turn lays a drum.")]
        public OptionalRotation perRoundRotation = OptionalRotation.Unset();

        [Tooltip("The top round's place in the magazine's own frame. The stack, the follower, and the feed move with it.")]
        public OptionalVector3 topPosition;

        [Tooltip("The top round's turn in the magazine's own frame. The stack turns with it.")]
        public OptionalRotation topRotation = OptionalRotation.Unset();

        [Tooltip("Degrees the stack's line leans from the template's, from -45 to 45. Above 0: the lower rounds sit further forward. The rounds keep their turn.")]
        public OptionalFloat lean = OptionalFloat.Unset(0f);

        [Tooltip("Meters along the stack from the top round to the next, then to the one after, and on, each above 0: the rounds just under the top one are drawn there, so a model's witness holes read right. The rounds below keep the game's steps. Empty: the game's steps.")]
        public List<float> topSteps = new List<float>();
    }

    /// <summary>
    /// Makes the item a magazine: another look, capacity, and stack on the fit of a game magazine. Put it on the root
    /// beside TubeKit Item. The root is the point that meets the well. Every value left off keeps the template's.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TubeKitItem))]
    [AddComponentMenu("TubeKit/TubeKit Magazine")]
    public sealed class TubeKitMagazine : MonoBehaviour
    {
        [Tooltip("The game magazine it is made from, such as GPistol_9mm_17rd_Magazine.")]
        public string template = "";

        [Tooltip("Empty: the template's fit. own:<ID>: a magazine fit of the mod's own, from the profile's definitions.")]
        public string fit = "";

        [Tooltip("The empty magazine's mass in kilograms. Off: the template's.")]
        public OptionalFloat mass = OptionalFloat.Unset(0.1f);

        [Tooltip("Rounds it holds, 1 or more.")]
        public OptionalInt capacity = OptionalInt.Unset(30);

        [Tooltip("Rounds drawn, from the top, from 0 to the capacity.")]
        public OptionalInt visibleRounds = OptionalInt.Unset(1);

        [Tooltip("Which of the template's renderers are hidden.")]
        public MagazineHide hideTemplate = MagazineHide.Auto;

        [Tooltip("For Listed: the names of the template's objects to hide.")]
        public List<string> hideTemplateNames = new List<string>();

        [Tooltip("The node drawn as the follower. Empty: the template's follower.")]
        public GameObject follower;

        [Tooltip("Whether the template's spring is kept. Not set: kept when no follower node is set.")]
        public OptionalBool spring = OptionalBool.Unset(true);

        [Tooltip("On: a stack of its own, with the values below. Off: the template's stack, lengthened to the capacity.")]
        public bool ownStack;

        public StackSettings stack = new StackSettings();

        [Tooltip("Whose colliders the magazine has.")]
        public ColliderSource colliders = ColliderSource.Auto;

        [Tooltip("The calibers it takes: template, own:<ID>, or a game caliber's ID. Empty: the template's.")]
        public List<string> calibers = new List<string>();

        [Tooltip("The magazine may turn up as loot.")]
        public bool inLoot;
    }
}
