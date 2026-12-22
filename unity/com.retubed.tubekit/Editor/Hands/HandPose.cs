// A hand's shape, a grab point's game shapes, the author's changes, and how they make the drawn hand. Unity-free.
//
// - HandPose: 26 joints, each a position and a rotation relative to its parent joint, the wrist's relative to the grab
//   point (docs\HAND_SHEET.md).
// - HandEdit: one hand of one shape as the author changed it (TubeKit Hand Shapes, docs\ITEM_PACKAGE.md "Hand shapes").
// - HandGrip: a grab point's rest, main, and alternate shapes from the hand sheet, with each alternate's blend settings.
// - HandShapes.Resolve: a shape as the game builds it from the package (the rules of "Alternates follow the main shape").
// - HandShapes.Mix: the shapes mixed as the game's hand mixes them every frame: from the main shape, each alternate in
//   order, its weight its blend's value times its influence, on the fingers its mask names only. An alternate's
//   subposes are mixed into it first, each by its own weight and mask. An alternate for the other hand, a switched-off
//   one, and a subpose on its own are left out.
using System;
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal sealed class HandPose
    {
        internal const int Count = HandJoints.Count;
        internal readonly V3[] Pos = new V3[Count];
        internal readonly Q4[] Rot = new Q4[Count];

        internal HandPose()
        {
            for (int i = 0; i < Count; i++) Rot[i] = Q4.Identity;
        }

        internal static HandPose Of(HandSheetSide s)
        {
            if (s == null) return null;
            var p = new HandPose();
            for (int i = 0; i < Count; i++)
            {
                p.Pos[i] = V3.Of(s.Pos[i]);
                p.Rot[i] = Q4.Of(s.Rot[i]);
            }
            return p;
        }

        internal HandPose Clone()
        {
            var p = new HandPose();
            Array.Copy(Pos, p.Pos, Count);
            Array.Copy(Rot, p.Rot, Count);
            return p;
        }

        /// <summary>
        /// Each joint's place in the frame the grab point is in. The wrist hangs from the grab point, the palm and each
        /// finger's first joint from the wrist, and every other joint from the one before.
        /// </summary>
        internal Frame[] World(Frame grabPoint)
        {
            var w = new Frame[Count];
            w[HandJoints.Wrist] = grabPoint.Then(Pos[HandJoints.Wrist], Rot[HandJoints.Wrist]);
            for (int i = 0; i < Count; i++)
            {
                if (i == HandJoints.Wrist) continue;
                w[i] = w[HandJoints.Parents[i]].Then(Pos[i], Rot[i]);
            }
            return w;
        }

        /// <summary>The joint's parent's place, from the places World gives: the grab point for the wrist.</summary>
        internal static Frame ParentOf(Frame[] world, Frame grabPoint, int joint) =>
            HandJoints.Parents[joint] < 0 ? grabPoint : world[HandJoints.Parents[joint]];

        /// <summary>The other hand's shape by a mirror rule: each joint's position times mirrorPos, its rotation times mirrorRot.</summary>
        internal HandPose Mirror(int[] mirrorPos, int[] mirrorRot)
        {
            var mp = mirrorPos ?? new[] { -1, 1, 1 };
            var mr = mirrorRot ?? new[] { 1, -1, -1, 1 };
            var p = new HandPose();
            for (int i = 0; i < Count; i++)
            {
                p.Pos[i] = new V3(Pos[i].X * mp[0], Pos[i].Y * mp[1], Pos[i].Z * mp[2]);
                p.Rot[i] = new Q4(Rot[i].X * mr[0], Rot[i].Y * mr[1], Rot[i].Z * mr[2], Rot[i].W * mr[3]);
            }
            return p;
        }
    }

    /// <summary>One hand of one shape as the author changed it.</summary>
    internal sealed class HandEdit
    {
        /// <summary>The package says something of this hand.</summary>
        internal bool Given;
        /// <summary>The changes start from the open hand, not the game's shape.</summary>
        internal bool Rest;
        /// <summary>Joint index to its change: drawn = base * change. Never the wrist.</summary>
        internal readonly Dictionary<int, Q4> Joints = new Dictionary<int, Q4>();
        internal V3 Move = V3.Zero;
        internal Q4 Turn = Q4.Identity;

        internal HandEdit Clone()
        {
            var e = new HandEdit { Given = Given, Rest = Rest, Move = Move, Turn = Turn };
            foreach (var kv in Joints) e.Joints[kv.Key] = kv.Value;
            return e;
        }

        /// <summary>The base with these changes: each changed joint base * change, the wrist moved and turned.</summary>
        internal HandPose Apply(HandPose basePose)
        {
            var p = basePose.Clone();
            foreach (var kv in Joints)
                if (kv.Key >= 0 && kv.Key < HandPose.Count && kv.Key != HandJoints.Wrist)
                    p.Rot[kv.Key] = (p.Rot[kv.Key] * kv.Value).Normalized;
            int w = HandJoints.Wrist;
            p.Pos[w] = p.Pos[w] + Move;
            p.Rot[w] = (Turn * p.Rot[w]).Normalized;
            return p;
        }

        /// <summary>
        /// The changes that take basePose to drawn: change = inverse(base) * drawn per joint, the wrist's move and turn.
        /// A joint within minDegrees of the base is left out.
        /// </summary>
        internal static HandEdit Between(HandPose basePose, HandPose drawn, double minDegrees = 0.001)
        {
            var e = new HandEdit { Given = true };
            for (int i = 0; i < HandPose.Count; i++)
            {
                if (i == HandJoints.Wrist) continue;
                var c = (basePose.Rot[i].Inverse * drawn.Rot[i]).Normalized.Canonical;
                if (Q4.Angle(c, Q4.Identity) >= minDegrees) e.Joints[i] = c;
            }
            int w = HandJoints.Wrist;
            e.Move = drawn.Pos[w] - basePose.Pos[w];
            e.Turn = (drawn.Rot[w] * basePose.Rot[w].Inverse).Normalized.Canonical;
            return e;
        }
    }

    /// <summary>One alternate of a grab point: its blend settings and its game shapes.</summary>
    internal sealed class HandGripState
    {
        internal string Id;
        internal bool Enabled = true, Subpose;
        /// <summary>both, left, right, or none.</summary>
        internal string Hands = "both";
        internal double Influence = 1;
        /// <summary>Per finger of HandJoints.FingerNames: mixed in. Null: every joint.</summary>
        internal bool[] Mask;
        internal readonly List<int> Subposes = new List<int>();
        internal HandPose Left, Right;

        internal HandPose Pose(bool left) => left ? Left : Right;

        internal bool For(bool left) => Enabled && (Hands == "both" || Hands == (left ? "left" : "right"));

        internal bool Moves(int joint) => Mask == null || Mask[HandJoints.Fingers[joint]];
    }

    /// <summary>A grab point's shapes as the game has them: the rest shape, the main shape, and the alternates.</summary>
    internal sealed class HandGrip
    {
        internal HandPose RestLeft, RestRight, MainLeft, MainRight;
        internal readonly List<HandGripState> States = new List<HandGripState>();
        internal int[] MirrorPos = { -1, 1, 1 }, MirrorRot = { 1, -1, -1, 1 };

        internal HandPose Rest(bool left) => left ? RestLeft : RestRight;
        internal HandPose GameMain(bool left) => left ? MainLeft : MainRight;

        /// <summary>The grab point of a hand sheet, or only the sheet's rest shapes when point is null.</summary>
        internal static HandGrip Of(HandSheet sheet, HandItemGrabPoint point)
        {
            var g = new HandGrip { RestLeft = HandPose.Of(sheet.RestLeft), RestRight = HandPose.Of(sheet.RestRight) };
            if (sheet.MirrorPos != null) g.MirrorPos = (int[])sheet.MirrorPos.Clone();
            if (sheet.MirrorRot != null) g.MirrorRot = (int[])sheet.MirrorRot.Clone();
            if (point == null) return g;
            if (point.Main != null)
            {
                g.MainLeft = HandPose.Of(point.Main.Left);
                g.MainRight = HandPose.Of(point.Main.Right);
            }
            foreach (var a in point.Alternates)
            {
                var s = new HandGripState { Subpose = a.Subpose };
                if (a.Blend != null)
                {
                    s.Id = a.Blend.Id;
                    s.Enabled = a.Blend.Enabled;
                    s.Hands = a.Blend.Hands ?? "both";
                    s.Influence = a.Blend.Influence;
                    if (a.Blend.Mask != null)
                    {
                        s.Mask = new bool[HandJoints.FingerNames.Length];
                        foreach (var f in a.Blend.Mask)
                        {
                            int k = Array.IndexOf(HandJoints.FingerNames, f);
                            if (k >= 0) s.Mask[k] = true;
                        }
                    }
                }
                s.Subposes.AddRange(a.Subposes);
                if (a.Shape != null)
                {
                    s.Left = HandPose.Of(a.Shape.Left);
                    s.Right = HandPose.Of(a.Shape.Right);
                }
                g.States.Add(s);
            }
            return g;
        }

        /// <summary>The blend IDs of the alternates, each once, in order.</summary>
        internal List<string> BlendIds()
        {
            var ids = new List<string>();
            foreach (var s in States)
                if (!string.IsNullOrEmpty(s.Id) && !ids.Contains(s.Id)) ids.Add(s.Id);
            return ids;
        }

        /// <summary>The alternate an author edits for a blend ID: its first that is not a subpose, else its first. -1: none.</summary>
        internal int StateOf(string id)
        {
            int first = -1;
            for (int i = 0; i < States.Count; i++)
            {
                if (States[i].Id != id) continue;
                if (!States[i].Subpose) return i;
                if (first < 0) first = i;
            }
            return first;
        }

        /// <summary>The fingers a blend ID's alternates move, or null for every joint.</summary>
        internal bool[] MaskOf(string id)
        {
            int k = StateOf(id);
            return k < 0 ? null : States[k].Mask;
        }
    }

    /// <summary>The author's changes of a grab point, by shape ID and hand.</summary>
    internal delegate HandEdit HandEdits(string shapeId, bool left);

    internal static class HandShapes
    {
        internal const string Main = "main";

        /// <summary>A game shape's base: the shape, else the game's main shape, else the rest shape.</summary>
        static HandPose GameOr(HandGrip g, HandPose shape, bool left) => shape ?? g.GameMain(left) ?? g.Rest(left);

        /// <summary>What a hand of a shape starts from: the rest shape, or the game's shape of the main or that alternate.</summary>
        internal static HandPose Base(HandGrip g, int state, bool left, bool rest)
        {
            if (rest) return g.Rest(left);
            return GameOr(g, state < 0 ? null : g.States[state].Pose(left), left);
        }

        /// <summary>
        /// The main shape (state -1) or one alternate as the game builds it from the package:
        /// the main shape with a hand of its own is its base with its changes, else the game's.
        /// An alternate with a hand of its own: its base with its changes. Without one, when the main hand starts from the
        /// game's shape: the alternate's game shape with the main hand's changes. Else the game's alternate.
        /// </summary>
        internal static HandPose Resolve(HandGrip g, HandEdits edits, int state, bool left)
        {
            var main = edits != null ? edits(Main, left) : null;
            if (state < 0)
            {
                if (main != null && main.Given) return main.Apply(Base(g, -1, left, main.Rest));
                return Base(g, -1, left, false);
            }
            string id = g.States[state].Id;
            var own = edits != null && !string.IsNullOrEmpty(id) ? edits(id, left) : null;
            if (own != null && own.Given) return own.Apply(Base(g, state, left, own.Rest));
            var game = Base(g, state, left, false);
            if (main != null && main.Given && !main.Rest) return main.Apply(game);
            return game;
        }

        /// <summary>True when the blend ID's hand has changes of its own, false when it follows the main shape.</summary>
        internal static bool Own(HandEdits edits, string id, bool left)
        {
            var e = edits != null ? edits(id, left) : null;
            return e != null && e.Given;
        }

        /// <summary>a mixed toward b by w on the joints mask moves (all joints when mask is null).</summary>
        internal static HandPose Blend(HandPose a, HandPose b, double w, bool[] mask)
        {
            if (w <= 0) return a;
            var p = a.Clone();
            for (int i = 0; i < HandPose.Count; i++)
            {
                if (mask != null && !mask[HandJoints.Fingers[i]]) continue;
                p.Pos[i] = V3.Lerp(a.Pos[i], b.Pos[i], Math.Min(1, w));
                p.Rot[i] = Q4.Slerp(a.Rot[i], b.Rot[i], w);
            }
            return p;
        }

        static double Weight(HandGripState s, Func<string, double> value)
        {
            double v = value != null && !string.IsNullOrEmpty(s.Id) ? value(s.Id) : 0;
            double w = v * s.Influence;
            return w < 0 ? 0 : w > 1 ? 1 : w;
        }

        /// <summary>
        /// The drawn hand: the main shape with each alternate mixed in by its blend's value (value(id)) times its
        /// influence. With editing set to a blend ID, that ID's alternates are mixed in fully and nothing else, so the
        /// shape the handles change is the one shown.
        /// </summary>
        internal static HandPose Mix(HandGrip g, HandEdits edits, bool left, Func<string, double> value, string editing = null)
        {
            var result = Resolve(g, edits, -1, left);
            bool forced = !string.IsNullOrEmpty(editing) && editing != Main;
            for (int k = 0; k < g.States.Count; k++)
            {
                var s = g.States[k];
                if (s.Subpose || !s.For(left)) continue;
                double w = forced ? (s.Id == editing ? 1 : 0) : Weight(s, value);
                if (w <= 0) continue;
                var shape = Resolve(g, edits, k, left);
                if (!forced)
                    foreach (int j in s.Subposes)
                    {
                        if (j < 0 || j >= g.States.Count || j == k) continue;
                        var sub = g.States[j];
                        if (!sub.For(left)) continue;
                        double wj = Weight(sub, value);
                        if (wj > 0) shape = Blend(shape, Resolve(g, edits, j, left), wj, sub.Mask);
                    }
                result = Blend(result, shape, w, s.Mask);
            }
            return result;
        }

        /// <summary>
        /// One hand of a shape filled from the other's drawn shape by the grab point's mirror rule: the changes against
        /// the target's base that draw the mirror of the source. The target keeps the source's base.
        /// </summary>
        internal static HandEdit MirrorEdit(HandGrip g, HandEdits edits, string shapeId, bool toLeft)
        {
            var src = edits != null ? edits(shapeId, !toLeft) : null;
            int state = shapeId == Main ? -1 : g.StateOf(shapeId);
            if (shapeId != Main && state < 0) return null;
            bool rest = src != null && src.Given && src.Rest;
            var drawn = Resolve(g, edits, state, !toLeft).Mirror(g.MirrorPos, g.MirrorRot);
            var e = HandEdit.Between(Base(g, state, toLeft, rest), drawn);
            e.Rest = rest;
            return e;
        }
    }
}
