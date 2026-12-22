using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit
{
    /// <summary>
    /// One hand shape of a package item, as its package gives it (docs\ITEM_PACKAGE.md, "Hand shapes"): how the hands
    /// hold one grab point, in its main shape or in one of its states. Read only.
    /// </summary>
    public sealed class PackageHandShape
    {
        internal PackageHandShape(PkgHandShape s)
        {
            GrabPoint = s.GrabPoint;
            Shape = s.Shape;
            Left = s.Left != null ? new PackageHand(s.Left) : null;
            Right = s.Right != null ? new PackageHand(s.Right) : null;
        }

        /// <summary>The grab point it shapes: one of the item's own by its name, or a template's by its object's name or path.</summary>
        public string GrabPoint { get; }

        /// <summary><c>main</c> for the hold itself, or the blend ID of the states it shapes, such as <c>TRIGGER_PRESS</c>.</summary>
        public string Shape { get; }

        /// <summary>True for the main shape, the hold itself.</summary>
        public bool IsMain => Shape == PkgHandShape.Main;

        /// <summary>The left hand, or null when the shape leaves it as it is.</summary>
        public PackageHand Left { get; }

        /// <summary>The right hand, or null when the shape leaves it as it is.</summary>
        public PackageHand Right { get; }
    }

    /// <summary>One hand of a <see cref="PackageHandShape"/>, as its package gives it. Read only.</summary>
    public sealed class PackageHand
    {
        internal PackageHand(PkgHand h)
        {
            Base = h.Base;
            var joints = new Dictionary<string, Quaternion>();
            foreach (var kv in h.Joints) joints[kv.Key] = HandShapes.Q(kv.Value);
            Joints = joints;
            if (h.WristMove != null) WristMove = new Vector3(h.WristMove[0], h.WristMove[1], h.WristMove[2]);
            if (h.WristTurn != null) WristTurn = HandShapes.Q(h.WristTurn);
        }

        /// <summary>What the changes start from: <c>game</c>, the shape the grab point has in the game, or <c>rest</c>, the game's open hand.</summary>
        public string Base { get; }

        /// <summary>
        /// Each changed joint's turn, by TubeKit's joint name (<c>palm</c>, <c>thumb1</c> to <c>thumb4</c>, <c>index1</c>
        /// to <c>index5</c>, and so on). A joint not named keeps its base. The wrist is never here: see
        /// <see cref="WristMove"/> and <see cref="WristTurn"/>.
        /// </summary>
        public IReadOnlyDictionary<string, Quaternion> Joints { get; }

        /// <summary>The wrist's move in the grab point's frame, in meters, or null when it does not move.</summary>
        public Vector3? WristMove { get; }

        /// <summary>The wrist's turn in the grab point's frame, or null when it does not turn.</summary>
        public Quaternion? WristTurn { get; }
    }
}
