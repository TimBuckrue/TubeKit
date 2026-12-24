// The hand tool (Editor\Hands) without a window, on the made-up hand sheet in tests\hands\vectors: the drawn joints
// are base times change, a fingertip drag reaches its target and keeps bone lengths, the joint limits hold, a mirror of
// a mirror is the original, the state mix is the rule, Wrap stops at contact, the item's meshes are read without
// colliders, and undo takes a change back.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class HandToolTests
    {
        static string Vectors => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "hands", "vectors"));

        static HandSheet Sheet()
        {
            var r = HandSheetReader.ReadFile(Path.Combine(Vectors, HandSheet.FileName));
            T.Need(r.Value != null, "the sample hand sheet reads: " + r.Error);
            return r.Value;
        }

        static HandGrip Grip(out HandSheet sheet)
        {
            sheet = Sheet();
            var r = HandSheetReader.ReadItemFile(Path.Combine(Vectors, "SamplePistol" + HandItemSheet.Suffix));
            T.Need(r.Value != null, "the sample item reads: " + r.Error);
            var g = HandGrip.Of(sheet, HandContext.Find(r.Value, "_MainGrip", false));
            T.Need(g.MainRight != null && g.States.Count > 0, "the sample's main grip has a main shape and alternates");
            return g;
        }

        static Quaternion U(Q4 q) => HandContext.Rot(q);

        static float Deg(Q4 a, Quaternion b) => Quaternion.Angle(U(a), b);

        /// <summary>A prop in the scene: a root, a grab point that copies the sample pistol's main grip, its hand shapes, and a cube.</summary>
        static TubeKitHandShapes Prop(out HandContext ctx)
        {
            HandSheets.FolderOverride = Vectors;
            var root = new GameObject("Hand Prop");
            root.AddComponent<TubeKitItem>();
            var grip = new GameObject("Grip");
            grip.transform.SetParent(root.transform, false);
            var gp = grip.AddComponent<TubeKitGrabPoint>();
            gp.copyFrom = "SamplePistol";
            gp.copyPoint = "_MainGrip";
            var c = grip.AddComponent<TubeKitHandShapes>();
            ctx = HandContext.Of(c);
            T.Need(ctx.Ready, "the tool is ready on the prop: " + (ctx.Missing ?? ctx.Note));
            T.Need(ctx.SheetPoint != null && ctx.SheetPoint.Name == "_MainGrip", "the prop's grab point is the sample's main grip");
            return c;
        }

        static void Done()
        {
            HandSheets.FolderOverride = "";
        }

        [TkTest]
        static void PosedJointsAreBaseTimesChange()
        {
            var g = Grip(out _);
            var rnd = new System.Random(3);
            foreach (bool left in new[] { false, true })
            {
                var e = new HandEdit { Given = true, Move = new V3(0.004, -0.002, 0.001), Turn = Q4.Degrees(new V3(1, 0.2, 0), 7) };
                for (int i = 0; i < HandJoints.Count; i++)
                    if (i != HandJoints.Wrist && rnd.NextDouble() < 0.6)
                        e.Joints[i] = Q4.Degrees(new V3(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5), rnd.NextDouble() * 45);
                var b = HandShapes.Base(g, -1, left, false);
                var drawn = e.Apply(b);
                for (int i = 0; i < HandJoints.Count; i++)
                {
                    if (i == HandJoints.Wrist) continue;
                    var change = e.Joints.TryGetValue(i, out var q) ? U(q) : Quaternion.identity;
                    T.True(Deg(drawn.Rot[i], U(b.Rot[i]) * change) < 0.01f, HandJoints.Names[i] + ": drawn = base * change");
                    T.True(V3.Distance(drawn.Pos[i], b.Pos[i]) < 1e-9, HandJoints.Names[i] + ": the place stays the base's");
                }
                int w = HandJoints.Wrist;
                T.True(V3.Distance(drawn.Pos[w], b.Pos[w] + e.Move) < 1e-9, "the wrist: base place + move");
                T.True(Deg(drawn.Rot[w], U(e.Turn) * U(b.Rot[w])) < 0.01f, "the wrist: turn * base rotation");
                // the same through the component
                var go = new GameObject("Shapes");
                var c = go.AddComponent<TubeKitHandShapes>();
                foreach (var kv in e.Joints) c.SetJoint(HandShape.Main, left, HandJoints.Names[kv.Key], U(kv.Value));
                c.Hand(HandShape.Main, left).SetWrist(HandContext.Vec(e.Move), U(e.Turn));
                var viaComponent = HandShapes.Resolve(g, HandData.Edits(c), -1, left);
                double worst = 0;
                for (int i = 0; i < HandJoints.Count; i++) worst = Math.Max(worst, Q4.Angle(viaComponent.Rot[i], drawn.Rot[i]));
                T.True(worst < 0.01, "the component's changes draw the same hand: worst " + worst.ToString("0.0000") + " degrees");
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [TkTest]
        static void FingertipReachesTarget()
        {
            var g = Grip(out _);
            var rnd = new System.Random(11);
            var place = new Frame(new V3(0.1, 0.2, 0.3), Q4.Degrees(new V3(0.3, 1, 0.2), 40));
            foreach (bool limits in new[] { false, true })
                foreach (bool left in new[] { false, true })
                {
                    var rest = g.Rest(left);
                    for (int n = 0; n < 20; n++)
                    {
                        var f = HandFinger.All[n % HandFinger.All.Length];
                        var goal = rest.Clone();
                        HandSolve.SetCurl(goal, rest, f, rnd.NextDouble() * 0.9, left, true);
                        HandSolve.SetSpread(goal, rest, f, rnd.NextDouble() * 16 - 8, left, true);
                        var target = goal.World(place)[f.Tip].P;
                        var p = rest.Clone();
                        HandSolve.SetCurl(p, rest, f, 0.2, left, true);
                        var before = HandSolve.BoneLengths(p);
                        HandSolve.Reach(p, rest, f, target, place, left, limits);
                        var after = HandSolve.BoneLengths(p);
                        double miss = V3.Distance(p.World(place)[f.Tip].P, target);
                        T.True(miss < 0.001, f.Name + (left ? " left" : " right") + (limits ? " with limits" : "") + ": the tip is within 1 mm of the target, " + (miss * 1000).ToString("0.000") + " mm");
                        for (int i = 0; i < HandJoints.Count; i++)
                            T.True(Math.Abs(before[i] - after[i]) < 1e-9, HandJoints.Names[i] + ": the bone length is kept");
                        // the world distances along the finger too
                        var w0 = goal.World(place);
                        var w1 = p.World(place);
                        foreach (int j in f.Chain)
                        {
                            int parent = HandJoints.Parents[j];
                            T.True(Math.Abs(V3.Distance(w0[j].P, w0[parent].P) - V3.Distance(w1[j].P, w1[parent].P)) < 1e-9, HandJoints.Names[j] + ": the world bone length is kept");
                        }
                    }
                }
        }

        [TkTest]
        static void LimitsHold()
        {
            var g = Grip(out _);
            var rnd = new System.Random(5);
            foreach (bool left in new[] { false, true })
            {
                var rest = g.Rest(left);
                var p = rest.Clone();
                int outside = 0;
                for (int n = 0; n < 1500; n++)
                {
                    var f = HandFinger.All[rnd.Next(HandFinger.All.Length)];
                    int j = f.Chain[rnd.Next(f.Chain.Length)];
                    var to = (p.Rot[j] * Q4.Degrees(new V3(rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5, rnd.NextDouble() - 0.5), rnd.NextDouble() * 120)).Normalized;
                    HandSolve.Turn(p, rest, j, to, left, true);
                    if (!HandLimits.Within(j, left, rest.Rot[j], p.Rot[j], 0.05)) outside++;
                }
                T.Equal(0, outside, (left ? "left" : "right") + ": joints outside their limits after random turns");
                // a joint bends one way: a turn backward past its limit stops at the limit
                var q = rest.Clone();
                int knuckle = HandFinger.All[1].Chain[0];
                HandSolve.AddAngles(q, rest, knuckle, -90, 0, 0, left, true);
                HandLimits.Angles(rest.Rot[knuckle].Inverse * q.Rot[knuckle], left, out double flex, out _, out _);
                T.Near((float)HandLimits.Table[knuckle].FlexMin, (float)flex, 0.01f, (left ? "left" : "right") + " index knuckle opened past its limit");
                // with the limits off, it goes there
                var free = rest.Clone();
                HandSolve.AddAngles(free, rest, knuckle, -90, 0, 0, left, false);
                HandLimits.Angles(rest.Rot[knuckle].Inverse * free.Rot[knuckle], left, out flex, out _, out _);
                T.Near(-90f, (float)flex, 0.01f, (left ? "left" : "right") + " index knuckle with the limits off");
                // a turn mirrored by the game's rule has the same angles in the other hand's signs
                var r = HandLimits.FromAngles(20, 5, 3, false);
                HandLimits.Angles(r, false, out double fr, out double sr, out double tr);
                HandLimits.Angles(new Q4(r.X, -r.Y, -r.Z, r.W), true, out double fl, out double sl, out double tl);
                T.True(Math.Abs(fr - fl) < 1e-6 && Math.Abs(sr - sl) < 1e-6 && Math.Abs(tr - tl) < 1e-6, "a mirrored turn has the same angles in left-hand signs");
            }
        }

        [TkTest]
        static void MirrorOfMirrorIsTheOriginal()
        {
            try
            {
                var c = Prop(out var ctx);
                c.SetJoint(HandShape.Main, false, "index2", Quaternion.Euler(20f, 0f, 0f));
                c.SetJoint(HandShape.Main, false, "middle3", Quaternion.Euler(33f, 6f, 0f));
                c.Hand(HandShape.Main, false).SetWrist(new Vector3(0.003f, 0.001f, -0.002f), Quaternion.Euler(0f, 9f, 3f));
                string state = ctx.Grip.BlendIds()[0];
                c.SetJoint(state, false, "index3", Quaternion.Euler(15f, 0f, 0f));
                var right = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), -1, false);
                var rightState = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), ctx.Grip.StateOf(state), false);

                HandData.Mirror(c, ctx.Grip, HandShape.Main, true, true);
                var left = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), -1, true);
                var mirrored = right.Mirror(ctx.Grip.MirrorPos, ctx.Grip.MirrorRot);
                double worst = 0;
                for (int i = 0; i < HandJoints.Count; i++) worst = Math.Max(worst, Q4.Angle(mirrored.Rot[i], left.Rot[i]));
                T.True(worst < 0.01, "the left hand is the mirror of the right: worst " + worst.ToString("0.0000") + " degrees");
                T.True(V3.Distance(mirrored.Pos[HandJoints.Wrist], left.Pos[HandJoints.Wrist]) < 1e-6, "the left wrist is the mirror of the right");
                T.True(HandShapes.Own(HandData.Edits(c), state, true), "Mirror All gave the state's left hand its own changes");

                // the right hand dropped, then filled back from the left
                HandData.Drop(c, HandShape.Main, false);
                HandData.Drop(c, state, false);
                HandData.Mirror(c, ctx.Grip, HandShape.Main, false, true);
                var back = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), -1, false);
                var backState = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), ctx.Grip.StateOf(state), false);
                worst = 0;
                for (int i = 0; i < HandJoints.Count; i++)
                    worst = Math.Max(worst, Math.Max(Q4.Angle(back.Rot[i], right.Rot[i]), Q4.Angle(backState.Rot[i], rightState.Rot[i])));
                T.True(worst < 0.01, "the mirror of the mirror is the original: worst " + worst.ToString("0.0000") + " degrees");
                T.True(V3.Distance(back.Pos[HandJoints.Wrist], right.Pos[HandJoints.Wrist]) < 1e-6, "the wrist comes back");
                var h = c.Find(HandShape.Main).right;
                T.True(Quaternion.Angle(h.GetJoint("index2"), Quaternion.Euler(20f, 0f, 0f)) < 0.01f, "index2's change comes back");
                T.True(Quaternion.Angle(h.GetJoint("middle3"), Quaternion.Euler(33f, 6f, 0f)) < 0.01f, "middle3's change comes back");
            }
            finally { Done(); }
        }

        [TkTest]
        static void StateMixIsTheRule()
        {
            var g = Grip(out _);
            var store = new Dictionary<string, HandEdit>();
            HandEdits edits = (id, l) => store.TryGetValue(id + (l ? "/L" : "/R"), out var e) ? e : null;
            var main = new HandEdit { Given = true };
            main.Joints[HandJoints.IndexOf("ring2")] = Q4.Degrees(V3.Right, 10);
            main.Joints[HandJoints.IndexOf("index3")] = Q4.Degrees(V3.Right, 15);
            store["main/R"] = main;
            var ids = g.BlendIds();
            var values = new Dictionary<string, double>();
            for (int k = 0; k < ids.Count; k++) values[ids[k]] = 0.3 + 0.25 * k;
            Func<string, double> value = id => values.TryGetValue(id, out var v) ? v : 0;

            var mixed = HandShapes.Mix(g, edits, false, value);
            // the rule, written out with Unity's own Slerp and Lerp
            var expect = HandShapes.Resolve(g, edits, -1, false);
            var rot = new Quaternion[HandJoints.Count];
            var pos = new Vector3[HandJoints.Count];
            for (int i = 0; i < HandJoints.Count; i++) { rot[i] = U(expect.Rot[i]); pos[i] = HandContext.Vec(expect.Pos[i]); }
            for (int k = 0; k < g.States.Count; k++)
            {
                var s = g.States[k];
                if (s.Subpose || !s.Enabled || !(s.Hands == "both" || s.Hands == "right")) continue;
                float w = Mathf.Clamp01((float)(value(s.Id) * s.Influence));
                if (w <= 0) continue;
                var alt = HandShapes.Resolve(g, edits, k, false);
                var ar = new Quaternion[HandJoints.Count];
                var ap = new Vector3[HandJoints.Count];
                for (int i = 0; i < HandJoints.Count; i++) { ar[i] = U(alt.Rot[i]); ap[i] = HandContext.Vec(alt.Pos[i]); }
                foreach (int j in s.Subposes)
                {
                    var sub = g.States[j];
                    if (!sub.Enabled || !(sub.Hands == "both" || sub.Hands == "right")) continue;
                    float wj = Mathf.Clamp01((float)(value(sub.Id) * sub.Influence));
                    var sp = HandShapes.Resolve(g, edits, j, false);
                    for (int i = 0; i < HandJoints.Count; i++)
                        if (sub.Mask == null || sub.Mask[HandJoints.Fingers[i]])
                        {
                            ar[i] = Quaternion.Slerp(ar[i], U(sp.Rot[i]), wj);
                            ap[i] = Vector3.Lerp(ap[i], HandContext.Vec(sp.Pos[i]), wj);
                        }
                }
                for (int i = 0; i < HandJoints.Count; i++)
                    if (s.Mask == null || s.Mask[HandJoints.Fingers[i]])
                    {
                        rot[i] = Quaternion.Slerp(rot[i], ar[i], w);
                        pos[i] = Vector3.Lerp(pos[i], ap[i], w);
                    }
            }
            float worst = 0, far = 0;
            for (int i = 0; i < HandJoints.Count; i++)
            {
                worst = Mathf.Max(worst, Deg(mixed.Rot[i], rot[i]));
                far = Mathf.Max(far, (HandContext.Vec(mixed.Pos[i]) - pos[i]).magnitude);
            }
            T.True(worst < 0.02f, "the mix equals the rule: worst " + worst.ToString("0.0000") + " degrees");
            T.True(far < 1e-5f, "the mix's places equal the rule's: worst " + far.ToString("0.000000") + " m");

            // a state without changes of its own follows the main shape's
            int k0 = g.StateOf(ids[0]);
            var follows = HandShapes.Resolve(g, edits, k0, false);
            var game = HandShapes.Base(g, k0, false, false);
            int ring2 = HandJoints.IndexOf("ring2");
            T.True(Q4.Angle(follows.Rot[ring2], (game.Rot[ring2] * main.Joints[ring2]).Normalized) < 0.01, "a state follows the main shape's changes");
            // editing a state shows it whole, nothing else mixed in
            var editing = HandShapes.Mix(g, edits, false, value, ids[0]);
            var mask = g.MaskOf(ids[0]);
            for (int i = 0; i < HandJoints.Count; i++)
                if (mask == null || mask[HandJoints.Fingers[i]])
                    T.True(Q4.Angle(editing.Rot[i], follows.Rot[i]) < 0.01, HandJoints.Names[i] + ": the state being edited is drawn whole");
        }

        [TkTest]
        static void WrapStopsAtContact()
        {
            var g = Grip(out _);
            foreach (bool left in new[] { false, true })
            {
                var rest = g.Rest(left);
                var f = HandFinger.All[1];
                var skin = FingerSkin(rest, f);
                var p = rest.Clone();
                var w0 = p.World(Frame.Identity);
                // a plane across the finger on its palm side, 15 mm below its middle joint
                var mid = w0[f.Chain[1]];
                var down = mid.R * new V3(0, -1, 0);
                var along = (w0[f.Tip].P - w0[f.Chain[0]].P).Normalized;
                var side = V3.Cross(along, down).Normalized;
                var c = mid.P + down * 0.015 + along * 0.02;
                var a0 = c + side * 0.1 + along * 0.1;
                var a1 = c - side * 0.1 + along * 0.1;
                var a2 = c - side * 0.1 - along * 0.1;
                var a3 = c + side * 0.1 - along * 0.1;
                var surface = new ItemSurface();
                surface.Add(a0, a1, a2);
                surface.Add(a0, a2, a3);
                var start = new V3[skin.Count];
                skin.Pose(w0, start);
                var r = HandWrap.Close(p, rest, f, skin, surface, Frame.Identity, left, false);
                T.True(r.Touched, (left ? "left" : "right") + ": the finger touched the plane");
                var end = new V3[skin.Count];
                skin.Pose(p.World(Frame.Identity), end);
                var n = V3.Cross(a1 - a0, a2 - a0).Normalized;
                double nearest = double.MaxValue;
                int through = 0;
                for (int i = 0; i < end.Length; i++)
                {
                    if (Math.Sign(V3.Dot(end[i] - a0, n)) != Math.Sign(V3.Dot(start[i] - a0, n)) && Math.Abs(V3.Dot(end[i] - a0, n)) > 1e-7) through++;
                    nearest = Math.Min(nearest, surface.Distance(end[i]));
                }
                T.Equal(0, through, (left ? "left" : "right") + ": vertices through the plane");
                T.True(nearest < 0.0001, (left ? "left" : "right") + ": the finger stops at the plane, nearest " + (nearest * 1000).ToString("0.0000") + " mm");
                double closed = 0;
                foreach (var x in r.Closed) closed += x;
                T.True(closed > 1, (left ? "left" : "right") + ": the finger closed before it touched");
            }
        }

        /// <summary>A skin of points along a finger's bones, 4 mm to the palm side, each moved by its bone only.</summary>
        static HandSkin FingerSkin(HandPose rest, HandFinger f)
        {
            var w = rest.World(Frame.Identity);
            var bind = new List<V3>();
            var bone = new List<int>();
            var joints = new List<int>();
            var poses = new List<M4>();
            for (int k = 0; k < f.Chain.Length; k++)
            {
                int j = f.Chain[k];
                int child = k + 1 < f.Chain.Length ? f.Chain[k + 1] : f.Tip;
                joints.Add(j);
                poses.Add(w[j].Inverse.Matrix);
                for (int s = 0; s <= 4; s++)
                {
                    bind.Add(V3.Lerp(w[j].P, w[child].P, s / 4.0) + w[j].R * new V3(0, -0.004, 0));
                    bone.Add(k);
                }
            }
            var skin = new HandSkin
            {
                Bind = bind.ToArray(), Bones = new int[bind.Count * 4], Weights = new double[bind.Count * 4], BoneJoints = joints.ToArray(),
                BindPoses = poses.ToArray(), Main = new int[bind.Count], Triangles = new int[0], SubStart = new int[0], SubCount = new int[0],
            };
            for (int i = 0; i < bind.Count; i++)
            {
                skin.Bones[i * 4] = bone[i];
                skin.Weights[i * 4] = 1;
                skin.Main[i] = joints[bone[i]];
            }
            return skin;
        }

        [TkTest]
        static void ItemMeshesWithoutColliders()
        {
            try
            {
                var c = Prop(out var ctx);
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(ctx.Item.transform, false);
                cube.transform.localScale = new Vector3(0.03f, 0.1f, 0.05f);
                var s = HandTool.ItemSurfaceOf(ctx, out int skipped);
                T.Equal(12, s.Count, "the cube's triangles");
                T.Equal(0, skipped, "meshes that could not be read");
                T.True(s.Crosses(new V3(-1, 0, 0), new V3(1, 0, 0)), "a line through the cube meets it");
                T.False(s.Crosses(new V3(-1, 1, 0), new V3(1, 1, 0)), "a line past the cube does not");
                // Wrap through the tool runs on the sample model and writes through the component
                HandTool.SetEditing(c, HandShape.Main);
                string line = HandTool.Wrap(ctx, false, HandFinger.All[1]);
                T.Note("wrap on the sample model: " + (line ?? "touched"));
            }
            finally { Done(); }
        }

        [TkTest]
        static void TypedAnglesGiveTheRotation()
        {
            var g = Grip(out _);
            foreach (bool left in new[] { false, true })
            {
                var rest = g.Rest(left);
                var p = rest.Clone();
                int j = HandJoints.IndexOf("index3");
                HandSolve.SetAngles(p, rest, j, 37.5, -6.25, 4.5, left, false, out _);
                HandSolve.GetAngles(p, rest, j, left, out double f, out double s, out double t);
                T.Near(37.5f, (float)f, 1e-4f, (left ? "left" : "right") + " flex as typed");
                T.Near(-6.25f, (float)s, 1e-4f, (left ? "left" : "right") + " spread as typed");
                T.Near(4.5f, (float)t, 1e-4f, (left ? "left" : "right") + " twist as typed");
                T.True(Q4.Angle(p.Rot[j], rest.Rot[j] * HandLimits.FromAngles(37.5, -6.25, 4.5, left)) < 1e-4, "the joint is rest * the typed angles");
                // typed past a limit with the limits on: held, and named
                var q = rest.Clone();
                HandSolve.SetAngles(q, rest, j, 10, 0, 60, left, true, out string stopped);
                T.Equal("index3 twist limit", stopped, "the limit that held a typed twist");
                HandSolve.GetAngles(q, rest, j, left, out _, out _, out double held);
                T.Near((float)HandLimits.Table[j].TwistMax, (float)held, 0.01f, "the twist stops at its limit");
            }
        }

        [TkTest]
        static void ThreeAxisTurnIsHeldAndNamed()
        {
            var g = Grip(out _);
            var place = new Frame(new V3(0.1, 0.2, 0.3), Q4.Degrees(new V3(0.3, 1, 0.2), 40));
            foreach (bool left in new[] { false, true })
            {
                var rest = g.Rest(left);
                int j = HandJoints.IndexOf("index3");
                // a twist of 60 degrees along the bone, as the blue ring of a joint's own frame turns it
                var p = rest.Clone();
                var bone = p.World(place)[j].R * V3.Forward;
                bool held = HandSolve.TurnBy(p, rest, j, Q4.Degrees(bone, 60), place, left, true, out string stopped);
                T.True(held, (left ? "left" : "right") + ": the twist is held");
                T.Equal("index3 twist limit", stopped, (left ? "left" : "right") + ": the limit named");
                T.True(HandLimits.Within(j, left, rest.Rot[j], p.Rot[j], 0.01), "the joint is within its limits");
                // about the world's x, y, and z at once
                var q = rest.Clone();
                HandSolve.TurnBy(q, rest, j, Q4.Degrees(new V3(1, 1, 1), 170), place, left, true, out string which);
                T.True(which != null && which.StartsWith("index3 ", StringComparison.Ordinal), "a three-axis turn names its limit: " + which);
                T.True(HandLimits.Within(j, left, rest.Rot[j], q.Rot[j], 0.01), "a three-axis turn stays within the limits");
                // with the limits off the whole turn goes in, and nothing is named
                var r = rest.Clone();
                HandSolve.TurnBy(r, rest, j, Q4.Degrees(bone, 60), place, left, false, out string none);
                HandSolve.GetAngles(r, rest, j, left, out _, out _, out double twist);
                T.True(none == null, "nothing is named with the limits off");
                T.Near(60f, Mathf.Abs((float)twist), 0.01f, "the twist with the limits off");
                // a turn within the limits is not held
                var s = rest.Clone();
                T.False(HandSolve.TurnBy(s, rest, j, Q4.Degrees(s.World(place)[j].R * V3.Right, 10), place, left, true, out _), "a 10 degree flex is not held");
            }
        }

        [TkTest]
        static void MoveAlongOneAxisKeepsTheOthers()
        {
            var g = Grip(out _);
            var place = new Frame(new V3(0.1, 0.2, 0.3), Q4.Degrees(new V3(0.3, 1, 0.2), 40));
            foreach (bool left in new[] { false, true })
            {
                var rest = g.Rest(left);
                foreach (var f in HandFinger.All)
                    foreach (var axis in new[] { V3.Right, V3.Up, V3.Forward })
                        foreach (bool local in new[] { true, false })
                        {
                            // bent enough that 4 mm any way is within the finger's reach
                            var p = rest.Clone();
                            HandSolve.SetCurl(p, rest, f, 0.7, left, true);
                            var tip = p.World(place)[f.Tip];
                            var dir = local ? tip.R * axis : axis;
                            HandSolve.Reach(p, rest, f, tip.P + dir * 0.004, place, left, false);
                            var d = p.World(place)[f.Tip].P - tip.P;
                            double along = V3.Dot(d, dir);
                            double off = (d - dir * along).Length;
                            string what = f.Name + (left ? " left" : " right") + ", " + (local ? "local " : "global ") + axis;
                            T.Near(4f, (float)(along * 1000), 0.1f, what + ": mm along the axis");
                            T.True(off < 0.0001, what + ": off the axis " + (off * 1000).ToString("0.0000") + " mm");
                        }
            }
        }

        [TkTest]
        static void ShiftSlowsAHandleByTen()
        {
            var start = Q4.Degrees(new V3(0.2, 1, 0.1), 30);
            var axis = new V3(0.3, 0.1, 1).Normalized;
            // a handle that counts from where its drag started, and one that counts from what it is handed
            foreach (bool fromStart in new[] { true, false })
            {
                var handed = start;
                var slow = Q4.Identity;
                var full = Q4.Identity;
                double was = 0;
                for (int n = 1; n <= 20; n++)
                {
                    double a = n * 3;
                    var got = fromStart ? Q4.Degrees(axis, a) * start : Q4.Degrees(axis, a - was) * handed;
                    was = a;
                    slow = HandSolve.Step(handed, got, 0.1) * slow;
                    full = HandSolve.Step(handed, got, 1) * full;
                    handed = got;
                }
                string how = fromStart ? "from its start" : "from what it is handed";
                T.Near(60f, (float)Q4.Angle(full, Q4.Identity), 1e-3f, how + ": 60 degrees of mouse");
                T.Near(6f, (float)Q4.Angle(slow, Q4.Identity), 1e-3f, how + ": 60 degrees of mouse with Shift");
            }
        }

        [TkTest]
        static void SnapSetsTheSkinOnASurface()
        {
            var g = Grip(out _);
            foreach (bool left in new[] { false, true })
            {
                string side = left ? "left" : "right";
                var rest = g.Rest(left);
                var f = HandFinger.All[1];
                var skin = FingerSkin(rest, f);
                // the thickness: the skin is 4 mm from the bone, so 4 mm from the tip joint
                T.Near(4f, (float)(skin.TipThickness(f, rest) * 1000), 0.001f, side + ": the tip's thickness in mm");
                var p = rest.Clone();
                HandSolve.SetCurl(p, rest, f, 0.5, left, true);
                var w = p.World(Frame.Identity);
                // a plane 6 mm under the pad, facing it
                var n = w[f.Chain[2]].R * new V3(0, 1, 0);
                var on = w[f.Tip].P - n * 0.006;
                var across = V3.Cross(n, V3.Right).Normalized;
                if (across.Length < 0.5) across = V3.Cross(n, V3.Up).Normalized;
                var other = V3.Cross(n, across);
                var plane = new ItemSurface();
                var q0 = on + across * 0.1 + other * 0.1;
                var q1 = on - across * 0.1 + other * 0.1;
                var q2 = on - across * 0.1 - other * 0.1;
                var q3 = on + across * 0.1 - other * 0.1;
                plane.Add(q0, q1, q2);
                plane.Add(q0, q2, q3);
                var free = new V3(9, 9, 9);
                var at = HandWrap.Aim(plane, on + n * 0.2 + across * 0.003, -n, free, out bool snapped, out V3 normal);
                T.True(snapped, side + ": the ray finds the plane");
                T.True(Math.Abs(V3.Dot(at - on, n)) < 1e-9 && V3.Dot(normal, n) > 0.999, side + ": the hit is on the plane, its normal toward the ray");
                HandWrap.Settle(p, rest, f, skin, at, normal, Frame.Identity, left, false, out _);
                var pad = skin.PadVertices(f);
                var pos = new V3[pad.Length];
                skin.Pose(p.World(Frame.Identity), pos, null, pad);
                double nearest = double.MaxValue;
                foreach (var v in pos) nearest = Math.Min(nearest, V3.Dot(v - on, n));
                T.True(nearest >= 0, side + ": the skin is not through the plane, " + (nearest * 1000).ToString("0.0000") + " mm");
                T.True(nearest <= 0.0005, side + ": the skin is on the plane within half a millimeter, " + (nearest * 1000).ToString("0.0000") + " mm");
                // over nothing: the free target
                var miss = HandWrap.Aim(plane, on + n * 0.2 + across * 1.0, -n, free, out bool hitAnything, out _);
                T.False(hitAnything, side + ": a ray past the plane finds nothing");
                T.True(V3.Distance(miss, free) < 1e-12, side + ": over nothing, the tip's target is the free one");
            }
            // the sample hand model: a measure that is a length, 0 for a finger whose end has no vertex
            var sheet = Sheet();
            var model = HandSheetReader.ReadMeshFile(Path.Combine(Vectors, "bare.handmesh"));
            T.Need(model.Value != null, "the sample bare hand reads: " + model.Error);
            var bare = HandSkin.Of(model.Value.Right);
            foreach (var finger in HandFinger.All)
            {
                double t = bare.TipThickness(finger, HandPose.Of(sheet.RestRight));
                T.True(t >= 0 && t < 0.05 && !double.IsNaN(t), finger.Name + ": the sample's tip thickness is a length, " + t);
                if (bare.PadVertices(finger).Length == 0) T.Equal(0.0, t, finger.Name + ": no vertex at the finger's end");
            }
        }

        [TkTest]
        static void HandMoveWarningAndItsUndo()
        {
            bool off = HandMoveWarning.Off;
            var shown = HandTool.Shown;
            try
            {
                HandTool.Shown = HandsShown.Right;
                var c = Prop(out var ctx);
                HandTool.SetEditing(c, HandShape.Main);
                HandMoveWarning.Off = false;
                T.Equal(ctx.Grip.BlendIds().Count > 0, HandMoveWarning.Wanted(ctx), "wanted on a grip with states, and only there");
                HandMoveWarning.Off = true;
                T.False(HandMoveWarning.Wanted(ctx), "not wanted once the project turned it off");
                T.True(HandMoveWarning.Off, "the project keeps the choice");
                HandMoveWarning.Off = false;
                T.False(HandMoveWarning.Off, "and gives it up again");
                T.False(HandMoveWarning.Wanted(null), "no grip, no warning");

                // Undo takes a move of the hand back, in as many steps as the drag made
                Undo.IncrementCurrentGroup();
                var before = HandTool.Drawn(ctx, false).World(ctx.Place)[HandJoints.Wrist].P;
                int group = Undo.GetCurrentGroup();
                HandTool.MoveWrist(ctx, false, new Vector3(0.01f, 0f, 0f), Q4.Identity);
                HandTool.MoveWrist(ctx, false, new Vector3(0f, 0.005f, 0f), Q4.Identity);
                var moved = HandTool.Drawn(ctx, false).World(ctx.Place)[HandJoints.Wrist].P;
                T.True((HandContext.Vec(moved) - HandContext.Vec(before)).magnitude > 0.009f, "the hand moved");
                Undo.IncrementCurrentGroup();
                HandMoveWarning.UndoMove(group);
                var back = HandTool.Drawn(ctx, false).World(ctx.Place)[HandJoints.Wrist].P;
                T.True((HandContext.Vec(back) - HandContext.Vec(before)).magnitude < 1e-5f, "Undo puts the hand where it was before the move");
            }
            finally
            {
                HandMoveWarning.Off = off;
                HandTool.Shown = shown;
            }
        }

        [TkTest]
        static void UndoRestores()
        {
            bool limits = HandTool.Limits;
            var shown = HandTool.Shown;
            try
            {
                // the limits have their own test: here the curl must land where the slider puts it
                HandTool.Limits = false;
                HandTool.Shown = HandsShown.Right;
                var c = Prop(out var ctx);
                HandTool.SetEditing(c, HandShape.Main);
                Undo.IncrementCurrentGroup();
                var index = HandFinger.All[1];
                var rest = ctx.Grip.Rest(false);
                double before = HandSolve.Curl(HandTool.Drawn(ctx, false), rest, index, false);
                HandTool.SetCurl(ctx, false, index, (float)before + 0.4f);
                Undo.IncrementCurrentGroup();
                var main = c.Find(HandShape.Main);
                T.Need(main != null && main.right != null && main.right.given && main.right.joints.Count > 0, "the curl wrote changes into the main shape");
                double after = HandSolve.Curl(HandTool.Drawn(ctx, false), rest, index, false);
                T.Near((float)(before + 0.4), (float)after, 0.01f, "the drawn curl after the slider");

                Undo.PerformUndo();
                var undone = c.Find(HandShape.Main);
                T.True(undone == null || undone.right == null || !undone.right.given || undone.right.joints.Count == 0, "undo takes the curl back");
                T.Near((float)before, (float)HandSolve.Curl(HandTool.Drawn(ctx, false), rest, index, false), 0.001f, "the drawn curl after undo");

                Undo.PerformRedo();
                T.Near((float)after, (float)HandSolve.Curl(HandTool.Drawn(ctx, false), rest, index, false), 0.001f, "the drawn curl after redo");

                // a state that follows is given its own changes from what is drawn when it is first changed
                string state = ctx.Grip.BlendIds()[0];
                int k = ctx.Grip.StateOf(state);
                var drawnBefore = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), k, false);
                HandData.Own(c, ctx.Grip, state, false);
                var drawnOwn = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), k, false);
                double moved = 0;
                for (int i = 0; i < HandJoints.Count; i++) moved = Math.Max(moved, Q4.Angle(drawnBefore.Rot[i], drawnOwn.Rot[i]));
                T.True(moved < 0.01, "Own starts from what is drawn: moved " + moved.ToString("0.0000") + " degrees");
                HandData.Drop(c, state, false);
                T.False(HandShapes.Own(HandData.Edits(c), state, false), "Drop: the state follows again");
            }
            finally
            {
                HandTool.Limits = limits;
                HandTool.Shown = shown;
                Done();
            }
        }
    }
}
