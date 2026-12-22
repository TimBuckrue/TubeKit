// The tool's reads and writes of TubeKit Hand Shapes. Every write goes through Unity's undo and marks the object
// changed, in a scene, on a prefab instance, and in prefab mode alike.
//
// The handles and sliders change the drawn hand. What they did is written back as a turn in each joint's own frame
// after its present change (change = change * turn), and for the wrist as a move and a turn in the grab point's frame,
// so the hand the author sees is the hand they get, and a state that follows the main shape follows the new change too.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandData
    {
        /// <summary>The component's changes as the solver reads them.</summary>
        internal static HandEdits Edits(TubeKitHandShapes c) => (id, left) => Read(c, id, left);

        internal static HandEdit Read(TubeKitHandShapes c, string shapeId, bool left)
        {
            if (c == null) return null;
            var s = c.Find(shapeId);
            var h = s == null ? null : left ? s.left : s.right;
            if (h == null) return null;
            var e = new HandEdit { Given = h.given, Rest = h.baseShape == HandBase.Rest, Move = HandContext.V(h.wristMove), Turn = HandContext.Q(h.wristTurn) };
            if (h.joints != null)
                foreach (var j in h.joints)
                {
                    if (j == null) continue;
                    int i = HandJoints.IndexOf(j.joint);
                    if (i >= 0 && i != HandJoints.Wrist) e.Joints[i] = HandContext.Q(j.rotation);
                }
            return e;
        }

        /// <summary>Writes one hand of one shape, without undo: the callers record first.</summary>
        static void Put(TubeKitHandShapes c, string shapeId, bool left, HandEdit e)
        {
            var h = c.Hand(shapeId, left);
            h.given = e.Given;
            h.baseShape = e.Rest ? HandBase.Rest : HandBase.Game;
            if (h.joints == null) h.joints = new List<HandJointChange>();
            h.joints.Clear();
            for (int i = 0; i < HandJoints.Count; i++)
            {
                if (i == HandJoints.Wrist || !e.Joints.TryGetValue(i, out var q)) continue;
                q = q.Normalized.Canonical;
                if (Q4.Angle(q, Q4.Identity) < 0.0005) continue;
                h.joints.Add(new HandJointChange(HandJoints.Names[i], HandContext.Rot(q)));
            }
            h.wristMove = HandContext.Vec(e.Move);
            h.wristTurn = HandContext.Rot(e.Turn.Normalized.Canonical);
        }

        /// <summary>Records the component for undo under a name.</summary>
        internal static void Record(TubeKitHandShapes c, string what) => Undo.RecordObject(c, what);

        /// <summary>Marks the component changed so the scene or the prefab is saved with it.</summary>
        internal static void Changed(TubeKitHandShapes c)
        {
            if (c == null) return;
            EditorUtility.SetDirty(c);
            if (PrefabUtility.IsPartOfPrefabInstance(c)) PrefabUtility.RecordPrefabInstancePropertyModifications(c);
            var stage = PrefabStageUtility.GetPrefabStage(c.gameObject);
            if (stage != null) EditorSceneManager.MarkSceneDirty(stage.scene);
            else if (c.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(c)) EditorSceneManager.MarkSceneDirty(c.gameObject.scene);
        }

        internal static void Write(TubeKitHandShapes c, string shapeId, bool left, HandEdit e, string what)
        {
            Record(c, what);
            Put(c, shapeId, left, e);
            Changed(c);
        }

        /// <summary>
        /// What the handles did, written back: from the drawn hand before to the drawn hand after, on one hand of one
        /// shape. A state that follows the main shape is given changes of its own first, from what is drawn.
        /// </summary>
        internal static void Apply(TubeKitHandShapes c, HandGrip g, string shapeId, bool left, HandPose before, HandPose after, string what)
        {
            if (c == null || before == null || after == null) return;
            Record(c, what);
            var e = Read(c, shapeId, left);
            if (e == null || !e.Given) e = Start(c, g, shapeId, left);
            for (int i = 0; i < HandJoints.Count; i++)
            {
                if (i == HandJoints.Wrist) continue;
                if (Q4.Angle(before.Rot[i], after.Rot[i]) < 1e-6) continue;
                var turn = (before.Rot[i].Inverse * after.Rot[i]).Normalized;
                var now = e.Joints.TryGetValue(i, out var q) ? q : Q4.Identity;
                e.Joints[i] = (now * turn).Normalized;
            }
            int w = HandJoints.Wrist;
            e.Move = e.Move + (after.Pos[w] - before.Pos[w]);
            e.Turn = ((after.Rot[w] * before.Rot[w].Inverse) * e.Turn).Normalized;
            e.Given = true;
            Put(c, shapeId, left, e);
            Changed(c);
        }

        /// <summary>
        /// The changes a hand starts with when the author first changes it: for the main shape, none. For a state, the
        /// main shape's, so what is drawn does not move: the state's game shape with the main shape's changes.
        /// </summary>
        static HandEdit Start(TubeKitHandShapes c, HandGrip g, string shapeId, bool left)
        {
            if (shapeId == HandShape.Main) return new HandEdit { Given = true };
            var main = Read(c, HandShape.Main, left);
            if (main != null && main.Given && !main.Rest)
            {
                var e = main.Clone();
                e.Rest = false;
                e.Given = true;
                return e;
            }
            return new HandEdit { Given = true };
        }

        /// <summary>Gives a state's hand changes of its own, starting from what is drawn.</summary>
        internal static void Own(TubeKitHandShapes c, HandGrip g, string shapeId, bool left)
        {
            if (c == null || shapeId == HandShape.Main) return;
            Write(c, shapeId, left, Start(c, g, shapeId, left), "Own Hand Shape");
        }

        /// <summary>Drops a hand's changes: a state follows the main shape again, a main shape is the game's. A shape with no hand left goes.</summary>
        internal static void Drop(TubeKitHandShapes c, string shapeId, bool left)
        {
            if (c == null) return;
            Record(c, "Drop Hand Shape");
            c.ClearHand(shapeId, left);
            var s = c.Find(shapeId);
            if (s != null && (s.left == null || !s.left.given) && (s.right == null || !s.right.given)) c.Remove(shapeId);
            Changed(c);
        }

        /// <summary>Fills one hand from the other by the mirror rule, for one shape or for every shape of the grab point.</summary>
        internal static void Mirror(TubeKitHandShapes c, HandGrip g, string shapeId, bool toLeft, bool all)
        {
            if (c == null || g == null) return;
            Record(c, all ? "Mirror Hand Shapes" : "Mirror Hand Shape");
            var edits = Edits(c);
            var ids = new List<string>();
            if (all)
            {
                ids.Add(HandShape.Main);
                foreach (var id in g.BlendIds()) ids.Add(id);
                if (c.shapes != null)
                    foreach (var s in c.shapes) if (s != null && !ids.Contains(s.shape)) ids.Add(s.shape);
            }
            else ids.Add(shapeId);
            // each made from the source hand, which this does not change, then written
            var made = new Dictionary<string, HandEdit>();
            foreach (var id in ids)
            {
                var src = Read(c, id, !toLeft);
                if (src == null || !src.Given) { made[id] = null; continue; }
                if (id != HandShape.Main && g.StateOf(id) < 0) continue;
                made[id] = HandShapes.MirrorEdit(g, edits, id, toLeft);
            }
            foreach (var kv in made)
            {
                if (kv.Value != null) Put(c, kv.Key, toLeft, kv.Value);
                else if (c.Find(kv.Key) != null)
                {
                    c.ClearHand(kv.Key, toLeft);
                    var s = c.Find(kv.Key);
                    if (s != null && (s.left == null || !s.left.given) && (s.right == null || !s.right.given) && kv.Key != HandShape.Main) c.Remove(kv.Key);
                }
            }
            Changed(c);
        }

        /// <summary>Sets what a hand's changes start from. The changes stay as they are.</summary>
        internal static void SetBase(TubeKitHandShapes c, string shapeId, bool left, bool rest)
        {
            Record(c, "Hand Shape Base");
            var h = c.Hand(shapeId, left);
            h.baseShape = rest ? HandBase.Rest : HandBase.Game;
            h.given = true;
            Changed(c);
        }

        // ------------------------------------------------------------------------------------------------ words
        /// <summary>What a hand changed, in a few words: "3 joints, wrist moved 4 mm, turned 5 degrees", "from the open hand".</summary>
        internal static string Words(HandShapeHand h, bool main)
        {
            if (h == null || !h.given) return main ? "the game's" : "follows the main shape";
            var parts = new List<string>();
            if (h.baseShape == HandBase.Rest) parts.Add("from the open hand");
            int n = 0;
            if (h.joints != null) foreach (var j in h.joints) if (j != null && Quaternion.Angle(j.rotation, Quaternion.identity) > 0.05f) n++;
            if (n > 0) parts.Add(Ui.Plural(n, "joint", "joints"));
            float mm = h.wristMove.magnitude * 1000f;
            float deg = Quaternion.Angle(h.wristTurn, Quaternion.identity);
            if (mm >= 0.05f) parts.Add("wrist moved " + mm.ToString("0.#") + " mm");
            if (deg >= 0.05f) parts.Add((mm >= 0.05f ? "turned " : "wrist turned ") + deg.ToString("0.#") + " degrees");
            if (parts.Count == 0) return main ? "the game's" : "own, nothing changed yet";
            return string.Join(", ", parts);
        }
    }
}
