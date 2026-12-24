// The hand shapes of one grab point. Data only: the exporter (Editor\Export) reads it, the importer and the Scene view
// tool (Editor\Hands) write it. Unity needs each component in a file of its own name.
//
// Which grab point it is for, one rule (the field grabPoint, shown as Grip):
//   Grip empty:       the TubeKit Grab Point on the same GameObject. This is the way on a prop and an attachment.
//   Grip set:         the template's grab point of that object name, path under the item's root, or "(root)". This is
//                     the way on a round, a magazine, and a gun made from a template, whose grab points are not objects
//                     of the prefab. The node it sits on does not change which grab point it is for.
// On a template kind it sits on a child node of the item made for it, one node per grab point. On a gun it may instead
// sit on the node of the TubeKit Point (Main Grip or Fore Grip) that moves that grab point, and that node's place is
// then where the grab point will be. On a plain node, the node's place is only where the tool shows the hand: it is
// not exported.
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity
{
    /// <summary>
    /// How the hands sit and close on one grab point, in the main shape and in each state the item's scripts blend in.
    /// Holds only the author's changes: the game supplies the hand. On a prop or an attachment, put it on the node of the
    /// TubeKit Grab Point and leave Grip empty. On a round, a magazine, or a gun made from a template, put it on a
    /// child node of its own, and choose the template's grab point in Grip.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("TubeKit/TubeKit Hand Shapes")]
    public sealed class TubeKitHandShapes : MonoBehaviour
    {
        /// <summary>The template's grab point on the item's root object.</summary>
        public const string RootPoint = "(root)";

        [Tooltip("The grip these hand shapes are for. Empty on a prop or an attachment: the TubeKit Grab Point on this GameObject. On a round, a magazine, or a gun: the template's grab point by its object name, such as _MainGrip, its path under the item's root, or (root).")]
        public string grabPoint = "";

        [Tooltip("The main shape and the states the author shaped. One entry per shape ID.")]
        public List<HandShape> shapes = new List<HandShape>();

        /// <summary>True when the component names a template's grab point, false when it is for the grab point on its own GameObject.</summary>
        public bool NamesTemplatePoint => !string.IsNullOrEmpty(grabPoint);

        /// <summary>The shape of that ID (main or a blend ID), or null.</summary>
        public HandShape Find(string shapeId)
        {
            if (shapes == null) return null;
            foreach (var s in shapes)
                if (s != null && s.shape == shapeId) return s;
            return null;
        }

        /// <summary>The shape of that ID, added when it has none. The main shape is kept first.</summary>
        public HandShape FindOrAdd(string shapeId)
        {
            var s = Find(shapeId);
            if (s != null) return s;
            if (shapes == null) shapes = new List<HandShape>();
            s = new HandShape(shapeId);
            if (shapeId == HandShape.Main) shapes.Insert(0, s);
            else shapes.Add(s);
            return s;
        }

        /// <summary>Removes the shape of that ID. True when there was one.</summary>
        public bool Remove(string shapeId)
        {
            if (shapes == null) return false;
            return shapes.RemoveAll(s => s != null && s.shape == shapeId) > 0;
        }

        /// <summary>One hand of the shape of that ID, the shape added when it has none.</summary>
        public HandShapeHand Hand(string shapeId, bool isLeft) => FindOrAdd(shapeId).Hand(isLeft);

        /// <summary>The joint's change in one hand of one shape, identity when the joint is the base's.</summary>
        public Quaternion GetJoint(string shapeId, bool isLeft, string jointName)
        {
            var s = Find(shapeId);
            if (s == null) return Quaternion.identity;
            var h = isLeft ? s.left : s.right;
            return h != null ? h.GetJoint(jointName) : Quaternion.identity;
        }

        /// <summary>Sets the joint's change in one hand of one shape, adding the shape and turning the hand on.</summary>
        public void SetJoint(string shapeId, bool isLeft, string jointName, Quaternion rotation) =>
            Hand(shapeId, isLeft).SetJoint(jointName, rotation);

        /// <summary>Clears one hand of one shape: off, base Game, no changes. The shape stays in the list.</summary>
        public void ClearHand(string shapeId, bool isLeft)
        {
            var s = Find(shapeId);
            if (s == null) return;
            var h = isLeft ? s.left : s.right;
            if (h != null) h.Clear();
        }
    }
}
