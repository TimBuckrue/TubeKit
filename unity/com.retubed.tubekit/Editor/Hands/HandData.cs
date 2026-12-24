// The tool's reads and writes of TubeKit Hand Shapes. Every write goes through Unity's undo and marks the object
// changed, in a scene, on a prefab instance, and in prefab mode alike.
//
// The handles and sliders change the drawn hand. What they did is written back as a turn in each joint's own frame
// after its present change (change = change * turn), and for the wrist as a move and a turn in the grab point's frame,
// so the hand the author sees is the hand they get, and a state that follows the main shape follows the new change too.
using System;
using System.Collections.Generic;
using System.Globalization;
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

        /// <summary>Resets a hand's changes (Reset): a state follows the main shape again, a main shape is the game's. A shape with no hand left goes.</summary>
        internal static void Drop(TubeKitHandShapes c, string shapeId, bool left)
        {
            if (c == null) return;
            Record(c, "Reset Hand Shape");
            c.ClearHand(shapeId, left);
            var s = c.Find(shapeId);
            if (s != null && (s.left == null || !s.left.given) && (s.right == null || !s.right.given)) c.Remove(shapeId);
            Changed(c);
        }

        // ------------------------------------------------------------------------------------------------ same as main
        /// <summary>What a state's hand must hold to draw the main shape, and how close it gets.</summary>
        internal sealed class SameResult
        {
            internal HandEdit Edit;
            /// <summary>The largest miss on the joints the state's alternates move, in degrees and in meters.</summary>
            internal double Degrees, Meters;
            internal bool Exact => Degrees < 0.01 && Meters < 1e-5;
        }

        /// <summary>The joints the alternates of a blend ID for that hand move, by finger: null when one of them moves all.</summary>
        static bool[] MaskFor(HandGrip g, string id, bool left, out List<int> states)
        {
            states = new List<int>();
            bool[] mask = new bool[HandJoints.FingerNames.Length];
            bool all = false;
            for (int k = 0; k < g.States.Count; k++)
            {
                var s = g.States[k];
                if (s.Id != id || !s.For(left)) continue;
                states.Add(k);
                if (s.Mask == null) all = true;
                else for (int f = 0; f < mask.Length && f < s.Mask.Length; f++) mask[f] |= s.Mask[f];
            }
            return all ? null : mask;
        }

        /// <summary>
        /// A state's hand as its own changes that draw exactly what the main shape draws, on the fingers the state moves,
        /// so the game's mix of it changes nothing. A state's changes are one set for all its alternates of that blend ID,
        /// each from its own base: the game's shape of that alternate, or the open hand. The base that draws the main
        /// shape closest for every alternate is taken, the game's when both are exact. A changed joint keeps the base's
        /// position, so where a base's joint positions differ from the main shape's, the result is the closest and not
        /// exact. Null when the state has no alternate for that hand.
        /// </summary>
        internal static SameResult SameAsMainEdit(HandGrip g, HandEdits edits, string id, bool left) =>
            g == null ? null : EditToDraw(g, id, left, HandShapes.Resolve(g, edits, -1, left));

        /// <summary>
        /// A state's hand as its own changes that draw the target hand on the fingers the state moves (its wrist too when
        /// it moves the palm), from the base of its alternates that draws it closest: the rule of Same as Main, for any
        /// target. Null when the state has no alternate for that hand.
        /// </summary>
        internal static SameResult EditToDraw(HandGrip g, string id, bool left, HandPose target)
        {
            if (g == null || string.IsNullOrEmpty(id) || id == HandShape.Main || target == null) return null;
            var mask = MaskFor(g, id, left, out var states);
            if (states.Count == 0) return null;
            bool palm = mask == null || mask[0];
            SameResult best = null;
            foreach (bool rest in new[] { false, true })
            {
                if (rest && g.Rest(left) == null) continue;
                var basePose = HandShapes.Base(g, states[0], left, rest);
                if (basePose == null) continue;
                var e = HandEdit.Between(basePose, target, 0);
                e.Rest = rest;
                for (int i = 0; i < HandPose.Count; i++)
                    if (mask != null && !mask[HandJoints.Fingers[i]]) e.Joints.Remove(i);
                if (!palm) { e.Move = V3.Zero; e.Turn = Q4.Identity; }
                var r = new SameResult { Edit = e };
                foreach (int k in states)
                {
                    var drawn = e.Apply(HandShapes.Base(g, k, left, rest));
                    for (int i = 0; i < HandPose.Count; i++)
                    {
                        if (mask != null && !mask[HandJoints.Fingers[i]]) continue;
                        r.Degrees = Math.Max(r.Degrees, Q4.Angle(drawn.Rot[i], target.Rot[i]));
                        r.Meters = Math.Max(r.Meters, V3.Distance(drawn.Pos[i], target.Pos[i]));
                    }
                }
                if (best == null || (!best.Exact && (r.Exact || r.Meters * 1000 + r.Degrees < best.Meters * 1000 + best.Degrees))) best = r;
            }
            return best;
        }

        /// <summary>
        /// The blend IDs Same as Main changes for a state: the state's, then those of the subposes the game mixes into
        /// its alternates first, so nothing mixed into it moves a finger either.
        /// </summary>
        internal static List<string> SameIds(HandGrip g, string id, IList<bool> hands)
        {
            var ids = new List<string> { id };
            for (int k = 0; k < g.States.Count; k++)
            {
                var s = g.States[k];
                if (s.Id != id) continue;
                foreach (int j in s.Subposes)
                {
                    if (j < 0 || j >= g.States.Count || j == k) continue;
                    var sub = g.States[j];
                    bool forHand = false;
                    foreach (bool left in hands) if (s.For(left) && sub.For(left)) forHand = true;
                    if (forHand && !string.IsNullOrEmpty(sub.Id) && sub.Id != HandShape.Main && !ids.Contains(sub.Id)) ids.Add(sub.Id);
                }
            }
            return ids;
        }

        /// <summary>
        /// Same as Main on the hands given, as one undo step: the state, and the subposes the game mixes into it, hold
        /// changes of their own that draw the main shape. Reset makes a state follow again. Null when it is exact and
        /// nothing else changed, else one line on what else changed and how close it is.
        /// </summary>
        internal static string SameAsMain(TubeKitHandShapes c, HandGrip g, string id, IList<bool> hands)
        {
            if (c == null || g == null || string.IsNullOrEmpty(id) || id == HandShape.Main) return null;
            var edits = Edits(c);
            var ids = SameIds(g, id, hands);
            var made = new List<KeyValuePair<string, KeyValuePair<bool, SameResult>>>();
            foreach (var sid in ids)
                foreach (bool left in hands)
                {
                    var r = SameAsMainEdit(g, edits, sid, left);
                    if (r != null) made.Add(new KeyValuePair<string, KeyValuePair<bool, SameResult>>(sid, new KeyValuePair<bool, SameResult>(left, r)));
                }
            if (made.Count == 0) return null;
            Record(c, "Same as Main");
            double deg = 0, m = 0;
            var also = new List<string>();
            foreach (var kv in made)
            {
                Put(c, kv.Key, kv.Value.Key, kv.Value.Value.Edit);
                deg = Math.Max(deg, kv.Value.Value.Degrees);
                m = Math.Max(m, kv.Value.Value.Meters);
                if (kv.Key != id && !also.Contains(kv.Key)) also.Add(kv.Key);
            }
            Changed(c);
            var lines = new List<string>();
            if (also.Count > 0)
                lines.Add(HandShapeModel.Words(also) + (also.Count == 1 ? " is" : " are") + " the same as Main too, as the game mixes "
                          + (also.Count == 1 ? "it" : "them") + " into " + id + ".");
            if (deg >= 0.01 || m >= 1e-5)
                lines.Add("Close to Main, not exact: up to " + (m * 1000).ToString("0.#", CultureInfo.InvariantCulture) + " mm and "
                          + deg.ToString("0.#", CultureInfo.InvariantCulture) + " degrees off, as the game's shapes of " + id + " place the joints differently.");
            return lines.Count == 0 ? null : string.Join(" ", lines);
        }

        // ------------------------------------------------------------------------------------------------ copy and paste
        /// <summary>
        /// The drawn hand of one shape, for the clipboard: the main shape, or a state at 1 with nothing else mixed in, each
        /// joint against its parent and the wrist in the grab point's frame. Null when the shape has no hand for that side.
        /// </summary>
        internal static HandPose PoseOf(TubeKitHandShapes c, HandGrip g, string shapeId, bool left)
        {
            if (c == null || g == null) return null;
            int k = shapeId == HandShape.Main ? -1 : g.StateOf(shapeId);
            if (shapeId != HandShape.Main && (k < 0 || !g.States[k].For(left))) return null;
            return HandShapes.Resolve(g, Edits(c), k, left);
        }

        internal static string Side(bool left) => left ? "left" : "right";

        /// <summary>
        /// Pastes the clipboard's hand onto one shape of the given hand, as one undo step: changes that draw the copied hand
        /// in this grab point's frame. The main shape takes every joint and the wrist, keeping its base (Game or Open Hand),
        /// and the states that follow it follow the new main shape. A state takes the fingers it moves, the wrist only when
        /// it moves the palm, and becomes own. Null when it is exact, else one line: a refusal, or how close it got.
        /// </summary>
        internal static string PastePose(TubeKitHandShapes c, HandGrip g, string shapeId, bool left, PoseClipboard.Entry copied)
        {
            if (c == null || g == null || copied == null || copied.Pose == null) return null;
            if (copied.Left != left)
                return "Paste a " + Side(copied.Left) + " hand's pose on the " + Side(copied.Left) + " hand. Mirror fills the other hand.";
            if (shapeId == HandShape.Main)
            {
                var now = Read(c, HandShape.Main, left);
                bool rest = now != null && now.Given && now.Rest;
                var basePose = HandShapes.Base(g, -1, left, rest);
                if (basePose == null) return null;
                var e = HandEdit.Between(basePose, copied.Pose, 0);
                e.Rest = rest;
                Write(c, HandShape.Main, left, e, "Paste Pose");
                return Closeness(e.Apply(basePose), copied.Pose, null, shapeId);
            }
            var r = EditToDraw(g, shapeId, left, copied.Pose);
            if (r == null) return null;
            Write(c, shapeId, left, r.Edit, "Paste Pose");
            return r.Exact ? null : CloseLine(r.Meters, r.Degrees, shapeId);
        }

        static string Closeness(HandPose drawn, HandPose target, bool[] mask, string id)
        {
            double deg = 0, m = 0;
            for (int i = 0; i < HandPose.Count; i++)
            {
                deg = Math.Max(deg, Q4.Angle(drawn.Rot[i], target.Rot[i]));
                m = Math.Max(m, V3.Distance(drawn.Pos[i], target.Pos[i]));
            }
            return deg < 0.01 && m < 1e-5 ? null : CloseLine(m, deg, id);
        }

        internal static string CloseLine(double meters, double degrees, string id) =>
            "Close to the copied pose, not exact: up to " + (meters * 1000).ToString("0.#", CultureInfo.InvariantCulture) + " mm and "
            + degrees.ToString("0.#", CultureInfo.InvariantCulture) + " degrees off, as the game's shapes of " + (id == HandShape.Main ? "Main" : id)
            + " place the joints differently.";

        /// <summary>Resets both hands of one shape as one undo step: a state follows the main shape again, the main shape is the game's.</summary>
        internal static void ResetBoth(TubeKitHandShapes c, string shapeId)
        {
            if (c == null) return;
            Record(c, "Reset Both Hands");
            c.ClearHand(shapeId, false);
            c.ClearHand(shapeId, true);
            c.Remove(shapeId);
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
