// The plain data of TubeKit Hand Shapes (docs\ITEM_PACKAGE.md, "Hand shapes").
// Data only: the exporter (Editor\Export) reads it, the importer and the Scene view tool write it. None of these is a
// component, so they share one file.
//
// A change is what the author turned and moved against the base, never the base's own numbers:
//   a joint:   drawn rotation = base rotation * change         (the change turns the joint in its own frame)
//   the wrist: drawn place = base place + wristMove, drawn rotation = wristTurn * base rotation   (grab point's frame)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>What a hand's changes start from.</summary>
    public enum HandBase
    {
        [Tooltip("The shape the grab point has from the game. For a state, that state's shape.")]
        Game = 0,
        [Tooltip("The game's rest shape, the open hand, for a shape made from nothing.")]
        Rest = 1,
    }

    /// <summary>One joint's change: a rotation in the joint's own frame, after the base's rotation.</summary>
    [Serializable]
    public sealed class HandJointChange
    {
        [Tooltip("TubeKit's name of the joint: palm, thumb1 to thumb4, index1 to index5, middle1 to middle5, ring1 to ring5, or little1 to little5. The wrist is not one of them.")]
        public string joint = "";

        [Tooltip("The turn added to the base's rotation, in the joint's own frame.")]
        public Quaternion rotation = Quaternion.identity;

        public HandJointChange() { }

        public HandJointChange(string joint, Quaternion rotation)
        {
            this.joint = joint;
            this.rotation = rotation;
        }
    }

    /// <summary>One hand of a shape: its base, the joints the author changed, and the wrist's move and turn.</summary>
    [Serializable]
    public sealed class HandShapeHand
    {
        [Tooltip("On: the shape changes this hand. Off: the package says nothing of it. A main shape then keeps the game's hand, and a state follows the main shape.")]
        public bool given;

        [Tooltip("What the changes start from: the game's shape of the grab point, or the open hand.")]
        public HandBase baseShape = HandBase.Game;

        [Tooltip("The joints the author changed. A joint left out is the base's.")]
        public List<HandJointChange> joints = new List<HandJointChange>();

        [Tooltip("Meters, in the grab point's frame, added to the base's wrist place.")]
        public Vector3 wristMove = Vector3.zero;

        [Tooltip("A turn in the grab point's frame, about the wrist's own place, before the base's wrist rotation.")]
        public Quaternion wristTurn = Quaternion.identity;

        /// <summary>The joint's change by name, or null.</summary>
        public HandJointChange FindJoint(string jointName)
        {
            if (joints == null) return null;
            foreach (var j in joints)
                if (j != null && j.joint == jointName) return j;
            return null;
        }

        /// <summary>The joint's change, or false and identity when the joint is the base's.</summary>
        public bool TryGetJoint(string jointName, out Quaternion rotation)
        {
            var j = FindJoint(jointName);
            rotation = j != null ? j.rotation : Quaternion.identity;
            return j != null;
        }

        /// <summary>The joint's change, identity when the joint is the base's.</summary>
        public Quaternion GetJoint(string jointName)
        {
            TryGetJoint(jointName, out var r);
            return r;
        }

        /// <summary>Sets the joint's change, adding the joint when it has none. Turns the hand on.</summary>
        public void SetJoint(string jointName, Quaternion rotation)
        {
            if (joints == null) joints = new List<HandJointChange>();
            given = true;
            var j = FindJoint(jointName);
            if (j != null) j.rotation = rotation;
            else joints.Add(new HandJointChange(jointName, rotation));
        }

        /// <summary>Takes the joint back to the base's. True when it had a change.</summary>
        public bool RemoveJoint(string jointName)
        {
            if (joints == null) return false;
            return joints.RemoveAll(j => j != null && j.joint == jointName) > 0;
        }

        /// <summary>Sets the wrist's move and turn. Turns the hand on.</summary>
        public void SetWrist(Vector3 move, Quaternion turn)
        {
            given = true;
            wristMove = move;
            wristTurn = turn;
        }

        /// <summary>Back to nothing: off, base Game, no joints, the wrist where the base has it.</summary>
        public void Clear()
        {
            given = false;
            baseShape = HandBase.Game;
            if (joints == null) joints = new List<HandJointChange>();
            joints.Clear();
            wristMove = Vector3.zero;
            wristTurn = Quaternion.identity;
        }

        /// <summary>Copies another hand's values into this one, joints included.</summary>
        public void CopyFrom(HandShapeHand other)
        {
            if (other == null) { Clear(); return; }
            given = other.given;
            baseShape = other.baseShape;
            if (joints == null) joints = new List<HandJointChange>();
            joints.Clear();
            if (other.joints != null)
                foreach (var j in other.joints)
                    if (j != null) joints.Add(new HandJointChange(j.joint, j.rotation));
            wristMove = other.wristMove;
            wristTurn = other.wristTurn;
        }
    }

    /// <summary>A shape of one grab point: the main shape or one state, for the left and the right hand.</summary>
    [Serializable]
    public sealed class HandShape
    {
        /// <summary>The ID of the main shape.</summary>
        public const string Main = "main";

        [Tooltip("main, or the blend ID of the state it shapes, such as TRIGGER_PRESS. The hand sheet lists a grab point's blend IDs.")]
        public string shape = Main;

        [Tooltip("The left hand's changes.")]
        public HandShapeHand left = new HandShapeHand();

        [Tooltip("The right hand's changes.")]
        public HandShapeHand right = new HandShapeHand();

        public HandShape() { }

        public HandShape(string shape) { this.shape = shape; }

        public bool IsMain => shape == Main;

        /// <summary>The left or the right hand, made when it is missing.</summary>
        public HandShapeHand Hand(bool isLeft)
        {
            if (isLeft) return left ?? (left = new HandShapeHand());
            return right ?? (right = new HandShapeHand());
        }
    }
}
