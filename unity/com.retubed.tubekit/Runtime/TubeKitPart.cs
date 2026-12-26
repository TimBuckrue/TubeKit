// Which part of the template gun a node is drawn as (firearm.parts). Data
// only: the exporter (Editor\Export) reads it. Unity needs each component in a file of its own name.
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// A part of the template gun. Every value but Object Name is a role: TubeKit finds the object the template's own
    /// data names for it. Each kind of action has its own roles: Slide, Bolt, Barrel, Selector, Slide Stop, Charging
    /// Handle, Dust Cover, Recoil Spring, Extractor, Action Lock, and Pump are a self-loading gun's, Bolt Handle a bolt action's, Barrel,
    /// Latch, and Ejector a break action's, Breech Block and Ejector a rolling block's, and Cylinder, Crane, Latch, and
    /// Ejector a revolver's. Frame, Trigger, Hammer, Safety, Magazine Catch, and Stock are any gun's that has them.
    /// </summary>
    public enum PartRole
    {
        Frame = 0,
        Slide = 1,
        Bolt = 2,
        Barrel = 3,
        Trigger = 4,
        Hammer = 5,
        Safety = 6,
        Selector = 7,
        SlideStop = 8,
        MagazineCatch = 9,
        ChargingHandle = 10,
        DustCover = 11,
        Stock = 12,
        RecoilSpring = 13,
        Extractor = 14,
        [Tooltip("A bolt action's bolt handle, when it turns apart from the bolt.")]
        BoltHandle = 15,
        [Tooltip("A break action's top lever, or a revolver's cylinder latch.")]
        Latch = 16,
        [Tooltip("A break action's or rolling block's ejector, or a revolver's ejector rod.")]
        Ejector = 17,
        [Tooltip("A rolling block's breech block.")]
        BreechBlock = 18,
        [Tooltip("A revolver's cylinder: it turns with every shot.")]
        Cylinder = 19,
        [Tooltip("A revolver's crane: it swings the cylinder out.")]
        Crane = 20,
        [Tooltip("A self-loading or pump gun's action lock lever, such as the SPAS-12's.")]
        ActionLock = 21,
        [Tooltip("A pump that slides apart from the bolt, such as the SPAS-12's.")]
        Pump = 22,
        [Tooltip("The template's object of the name below.")]
        ObjectName = 100,
    }

    /// <summary>How a part's own motion moves its node: Rotation turns it in degrees, Linear moves it in meters.</summary>
    public enum PartMotionType
    {
        Rotation = 0,
        Linear = 1,
    }

    /// <summary>The node's own axis a part's own motion turns it about or moves it along.</summary>
    public enum PartMotionAxis
    {
        X = 0,
        Y = 1,
        Z = 2,
    }

    /// <summary>
    /// Draws this node as a part of the template gun. The node is moved under the part, keeps where it was put in the
    /// gun's frame, and from then on moves with the part, its children with it. Nodes without one are fixed to the frame.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Part")]
    public sealed class TubeKitPart : MonoBehaviour
    {
        [Tooltip("The part of the template this node is drawn as. Object Name: the template's object of the name below.")]
        public PartRole role = PartRole.Frame;

        [Tooltip("For Object Name: the template's object, such as G17Gen3_Slide.")]
        public string objectName = "";

        [Tooltip("Off: the part turns about the template's own pivot, for a model built on the template's layout. On: it turns about this node's origin, for a model with a layout of its own. Not for Slide, Bolt, Barrel, Breech Block, Cylinder, or Crane.")]
        public bool pivot;

        [Tooltip("On: the node moves by the values below, not as the template's part moves. For Trigger, Hammer, Safety, Selector, Slide Stop, and Magazine Catch.")]
        public bool ownMotion;

        [Tooltip("Rotation: turns the node in degrees. Linear: moves it in meters.")]
        public PartMotionType motionType = PartMotionType.Rotation;

        [Tooltip("The node's own axis it turns about or moves along.")]
        public PartMotionAxis motionAxis = PartMotionAxis.X;

        [Tooltip("At each position of the role, the turn or move from the node's own pose.")]
        public float[] motionAt = new float[MotionSlots];

        /// <summary>The most positions a role has (a selector's four).</summary>
        public const int MotionSlots = 4;

        /// <summary>
        /// The positions of a role's own motion, in the package's order, as the package names them. Null for a role
        /// that takes none.
        /// </summary>
        public static string[] MotionPositions(PartRole role)
        {
            switch (role)
            {
                case PartRole.Trigger: return new[] { "rest", "pulled" };
                case PartRole.Hammer: return new[] { "down", "back" };
                case PartRole.Safety: return new[] { "fire", "safe" };
                case PartRole.Selector: return new[] { "safe", "semi", "burst", "auto" };
                case PartRole.SlideStop: return new[] { "down", "up" };
                case PartRole.MagazineCatch: return new[] { "rest", "pressed" };
            }
            return null;
        }

        /// <summary>The value at a position slot, 0 when the list is short.</summary>
        public float MotionAt(int slot) => motionAt != null && slot >= 0 && slot < motionAt.Length ? motionAt[slot] : 0f;
    }
}
