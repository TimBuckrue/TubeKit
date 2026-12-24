// The handles on the drawn hand:
//   - on the finger under the pointer, or the one last touched: quick rings (red turns a joint closed or open, green
//     turns a knuckle sideways) and a small dot on each joint. Click a joint's dot for Unity's own three-ring rotation
//     handle on that joint.
//   - a dot on each fingertip: drag it and the finger follows (HandSolve.Reach), bone lengths kept. Click it for
//     Unity's own three-arrow move handle on the tip, which the finger follows the same way.
//   - a square on the wrist: click it for the hand's move and turn handle. W moves, E turns, any other tool both.
// The three-ring and three-arrow handles are in the joint's own frame when the editor's handle rotation is Local, and
// in the world's when it is Global. Shift makes any drag ten times slower. Ctrl while dragging a fingertip's dot sets
// the tip down on the item's surface under the pointer (HandWrap.Settle), with a mark where it found the surface. One
// thing is picked at a time: Escape, or a click on empty space, lets go of it without changing the selection. On a state
// with a mask, only the fingers it moves have handles.
//
// Each handle is passed a place of its own that follows the drag, and what it gives back is taken as a step from
// there: whatever a handle does with its starting place, the step is the mouse's, so a joint held by a limit never
// pulls against it, and Shift scales the step.
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandHandles
    {
        enum Pick { None, Joint, Tip, Wrist }

        static readonly Color Flex = new Color(0.95f, 0.35f, 0.3f);
        static readonly Color Side = new Color(0.4f, 0.85f, 0.4f);
        static readonly Color Tip = new Color(1f, 0.85f, 0.3f);
        static readonly Color Dot = new Color(0.92f, 0.92f, 0.92f);
        static readonly Color Picked = new Color(1f, 0.92f, 0.2f);
        static readonly Color WristColor = new Color(0.35f, 0.7f, 1f);

        // the finger whose rings show: the one under the pointer, else the one last touched (finger index into HandFinger.All, -1 none)
        static int hoverFinger = -1, activeFinger = -1;
        static bool hoverLeft, activeLeft;
        // what is picked: a joint (its index), a fingertip (its finger's index into HandFinger.All), or the wrist
        static Pick pick = Pick.None;
        static int pickIndex = -1;
        static bool pickLeft;
        // each handle's own place during a drag, and a fingertip's target
        static readonly Dictionary<string, Q4> turns = new Dictionary<string, Q4>();
        static readonly Dictionary<string, V3> places = new Dictionary<string, V3>();
        static readonly Dictionary<string, V3> targets = new Dictionary<string, V3>();
        // a press on a fingertip's dot that has not moved it yet: a click picks the tip
        static int pressed;
        static bool pressMoved;

        internal static void Forget()
        {
            hoverFinger = activeFinger = -1;
            Unpick();
        }

        static void Unpick()
        {
            keepMark = false;
            snapping = false;
            pick = Pick.None;
            pickIndex = -1;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>The finger whose rings are shown on this hand, or -1.</summary>
        internal static int ShownFinger(bool left)
        {
            if (hoverFinger >= 0 && hoverLeft == left) return hoverFinger;
            if (activeFinger >= 0 && activeLeft == left) return activeFinger;
            if (pick == Pick.Joint && pickLeft == left) return System.Array.IndexOf(HandFinger.All, HandFinger.Of(pickIndex));
            return -1;
        }

        /// <summary>Picks the finger whose rings show, for tests and pictures.</summary>
        internal static void Show(int finger, bool left)
        {
            activeFinger = finger;
            activeLeft = left;
            hoverFinger = -1;
        }

        internal static void ShowWrist(bool on, bool left)
        {
            if (on) PickWrist(left);
            else if (pick == Pick.Wrist) Unpick();
        }

        internal static void PickJoint(int joint, bool left)
        {
            pick = Pick.Joint;
            pickIndex = joint;
            pickLeft = left;
            var f = HandFinger.Of(joint);
            if (f != null) Show(System.Array.IndexOf(HandFinger.All, f), left);
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        internal static void PickTip(int finger, bool left)
        {
            pick = Pick.Tip;
            pickIndex = finger;
            pickLeft = left;
            Show(finger, left);
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        internal static void PickWrist(bool left)
        {
            pick = Pick.Wrist;
            pickIndex = HandJoints.Wrist;
            pickLeft = left;
            SceneView.RepaintAll();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>The picked joint, for the inspector's angle fields. False when no joint is picked.</summary>
        internal static bool PickedJoint(out int joint, out bool left)
        {
            joint = pick == Pick.Joint ? pickIndex : -1;
            left = pickLeft;
            return pick == Pick.Joint;
        }

        static bool Local => Tools.pivotRotation == PivotRotation.Local;

        /// <summary>A drag's scale: ten times slower with Shift held.</summary>
        internal static double Slow => Event.current != null && Event.current.shift ? 0.1 : 1.0;

        static float Size(Vector3 at, float k, float min, float max) => Mathf.Clamp(HandleUtility.GetHandleSize(at) * k, min, max);

        // ------------------------------------------------------------------------------------------------ a handle's own place
        /// <summary>The rotation to hand a rotation handle: its natural one until a drag starts, then its own.</summary>
        static Quaternion Passed(string key, Q4 natural)
        {
            if (GUIUtility.hotControl == 0 || !turns.ContainsKey(key)) turns[key] = natural;
            return HandContext.Rot(turns[key]);
        }

        /// <summary>The step a rotation handle took from what it was handed, scaled by Slow.</summary>
        static Q4 Turned(string key, Quaternion got)
        {
            var was = turns.TryGetValue(key, out var w) ? w : Q4.Identity;
            var now = HandContext.Q(got);
            turns[key] = now;
            return HandSolve.Step(was, now, Slow);
        }

        static Vector3 PassedAt(string key, V3 natural)
        {
            if (GUIUtility.hotControl == 0 || !places.ContainsKey(key)) places[key] = natural;
            return HandContext.Vec(places[key]);
        }

        static V3 Moved(string key, Vector3 got)
        {
            var was = places.TryGetValue(key, out var w) ? w : HandContext.V(got);
            var now = HandContext.V(got);
            places[key] = now;
            return (now - was) * Slow;
        }

        /// <summary>A fingertip's target: the tip until a drag starts, then moved by each step.</summary>
        static V3 Target(string key, V3 tip, V3 step)
        {
            var t = (targets.TryGetValue(key, out var x) ? x : tip) + step;
            targets[key] = t;
            return t;
        }

        static void Rest(string key, V3 tip)
        {
            if (GUIUtility.hotControl == 0) targets[key] = tip;
        }

        // ------------------------------------------------------------------------------------------------ once per frame
        /// <summary>
        /// Before the hands: Escape and a click on empty space let go of what is picked, and a limit that stopped a turn
        /// is named near its joint for a moment.
        /// </summary>
        internal static void Begin()
        {
            var e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape && (pick != Pick.None || activeFinger >= 0))
            {
                Forget();
                e.Use();
                return;
            }
            if (pick != Pick.None)
            {
                // empty space is this control: a click there lets go, and selects nothing else
                int id = GUIUtility.GetControlID(FocusType.Passive);
                if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && HandleUtility.nearestControl == id)
                {
                    Unpick();
                    activeFinger = -1;
                    e.Use();
                }
            }
            if (e.type == EventType.Repaint && HandTool.StopShowing) StopLabel();
            SnapMark();
        }

        static GUIStyle stopStyle;

        static void StopLabel()
        {
            if (stopStyle == null)
            {
                stopStyle = new GUIStyle(EditorStyles.miniBoldLabel) { padding = new RectOffset(4, 4, 2, 2) };
                stopStyle.normal.textColor = new Color(1f, 0.75f, 0.3f);
            }
            var p = HandleUtility.WorldToGUIPoint(HandTool.StoppedAt);
            var content = new GUIContent(HandTool.Stopped);
            var size = stopStyle.CalcSize(content);
            var r = new Rect(p.x + 12f, p.y - size.y - 6f, size.x, size.y);
            Handles.BeginGUI();
            try
            {
                EditorGUI.DrawRect(r, new Color(0f, 0f, 0f, 0.7f));
                GUI.Label(r, content, stopStyle);
            }
            finally { Handles.EndGUI(); }
        }

        // ------------------------------------------------------------------------------------------------ one hand
        internal static void Do(HandContext ctx, bool left, HandPose pose, Frame[] world)
        {
            var e = Event.current;
            // the finger under the pointer, decided once per frame and kept through a drag
            if (e.type == EventType.Layout && GUIUtility.hotControl == 0) Hover(ctx, left, world, e.mousePosition);

            var oldColor = Handles.color;
            var oldZ = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            try
            {
                Rings(ctx, left, world);
                Joints(ctx, left, world);
                Tips(ctx, left, world);
                Wrist(ctx, left, world);
            }
            finally
            {
                Handles.color = oldColor;
                Handles.zTest = oldZ;
            }
        }

        static void Hover(HandContext ctx, bool left, Frame[] world, Vector2 mouse)
        {
            float best = 22f;
            int finger = -1;
            for (int f = 0; f < HandFinger.All.Length; f++)
            {
                var hf = HandFinger.All[f];
                if (!HandTool.CanTurn(ctx, hf.Chain[0])) continue;
                int from = HandJoints.Parents[hf.Chain[0]];
                var pts = new int[hf.Chain.Length + 2];
                pts[0] = from;
                for (int k = 0; k < hf.Chain.Length; k++) pts[k + 1] = hf.Chain[k];
                pts[pts.Length - 1] = hf.Tip;
                for (int k = 1; k < pts.Length; k++)
                {
                    var a = HandleUtility.WorldToGUIPoint(HandContext.Vec(world[pts[k - 1]].P));
                    var b = HandleUtility.WorldToGUIPoint(HandContext.Vec(world[pts[k]].P));
                    float d = HandleUtility.DistancePointToLineSegment(mouse, a, b);
                    if (d < best) { best = d; finger = f; }
                }
            }
            if (finger >= 0) { hoverFinger = finger; hoverLeft = left; }
            else if (hoverLeft == left) hoverFinger = -1;
        }

        static string Key(string what, bool left, int index) => what + (left ? "/L/" : "/R/") + index;

        /// <summary>The quick rings: red closes and opens a joint, green turns the knuckle sideways. Not on a picked joint.</summary>
        static void Rings(HandContext ctx, bool left, Frame[] world)
        {
            int f = ShownFinger(left);
            if (f < 0) return;
            var hf = HandFinger.All[f];
            if (!HandTool.CanTurn(ctx, hf.Chain[0])) return;
            foreach (int j in hf.Chain)
            {
                if (pick == Pick.Joint && pickIndex == j && pickLeft == left) continue;
                var at = HandContext.Vec(world[j].P);
                float r = Size(at, 0.11f, 0.006f, 0.02f);
                string kf = Key("flex", left, j), ks = Key("side", left, j);
                Handles.color = Flex;
                var rf = Passed(kf, world[j].R);
                EditorGUI.BeginChangeCheck();
                var turned = Handles.Disc(rf, at, rf * Vector3.right, r, false, 0f);
                if (EditorGUI.EndChangeCheck())
                {
                    Take(f, left);
                    HandTool.TurnJoint(ctx, left, j, Turned(kf, turned));
                }
                if (j != hf.Knuckle) continue;
                Handles.color = Side;
                var rs = Passed(ks, world[j].R);
                EditorGUI.BeginChangeCheck();
                turned = Handles.Disc(rs, at, rs * Vector3.up, r * 1.25f, false, 0f);
                if (EditorGUI.EndChangeCheck())
                {
                    Take(f, left);
                    HandTool.TurnJoint(ctx, left, j, Turned(ks, turned));
                }
            }
        }

        /// <summary>A dot on each joint of the shown finger: click one for the three rings. The picked joint has them.</summary>
        static void Joints(HandContext ctx, bool left, Frame[] world)
        {
            int f = ShownFinger(left);
            if (f >= 0 && HandTool.CanTurn(ctx, HandFinger.All[f].Chain[0]))
                foreach (int j in HandFinger.All[f].Chain)
                {
                    var at = HandContext.Vec(world[j].P);
                    float s = Size(at, 0.028f, 0.0015f, 0.005f);
                    bool picked = pick == Pick.Joint && pickIndex == j && pickLeft == left;
                    Handles.color = picked ? Picked : Dot;
                    if (Handles.Button(at, Quaternion.identity, s, s * 1.6f, Handles.SphereHandleCap)) PickJoint(j, left);
                }
            if (pick != Pick.Joint || pickLeft != left || pickIndex < 0 || !HandTool.CanTurn(ctx, pickIndex)) return;
            int pj = pickIndex;
            var p = HandContext.Vec(world[pj].P);
            string key = Key("joint", left, pj);
            var handed = Passed(key, Local ? world[pj].R : Q4.Identity);
            EditorGUI.BeginChangeCheck();
            var got = Handles.RotationHandle(handed, p);
            if (EditorGUI.EndChangeCheck()) HandTool.TurnJoint(ctx, left, pj, Turned(key, got));
        }

        static void Take(int finger, bool left)
        {
            activeFinger = finger;
            activeLeft = left;
        }

        static void Tips(HandContext ctx, bool left, Frame[] world)
        {
            var e = Event.current;
            for (int f = 0; f < HandFinger.All.Length; f++)
            {
                var hf = HandFinger.All[f];
                if (!HandTool.CanTurn(ctx, hf.Chain[0])) continue;
                var tip = world[hf.Tip].P;
                var at = HandContext.Vec(tip);
                string key = Key("dot", left, f);
                Rest(key, tip);
                // the dot: dragged freely, or clicked to pick the tip
                int id = GUIUtility.GetControlID(FocusType.Passive);
                if (e.type == EventType.MouseDown && e.button == 0 && !e.alt && HandleUtility.nearestControl == id) { pressed = id; pressMoved = false; }
                bool up = e.type == EventType.MouseUp && e.button == 0 && GUIUtility.hotControl == id;
                bool picked = pick == Pick.Tip && pickIndex == f && pickLeft == left;
                Handles.color = picked ? Picked : Tip;
                var handed = PassedAt(key, tip);
                EditorGUI.BeginChangeCheck();
                var to = Handles.FreeMoveHandle(id, handed, Size(at, 0.035f, 0.002f, 0.006f), Vector3.zero, Handles.SphereHandleCap);
                if (EditorGUI.EndChangeCheck())
                {
                    if (pressed == id) pressMoved = true;
                    Take(f, left);
                    var step = Moved(key, to);
                    if (!SnapDot(ctx, left, hf, key)) HandTool.Reach(ctx, left, hf, HandContext.Vec(Target(key, tip, step)));
                }
                if (up && pressed == id && !pressMoved) PickTip(f, left);
                if (up && pressed == id) pressed = 0;
            }
            if (pick != Pick.Tip || pickLeft != left || pickIndex < 0) return;
            var pf = HandFinger.All[pickIndex];
            if (!HandTool.CanTurn(ctx, pf.Chain[0])) return;
            var pt = world[pf.Tip];
            string ak = Key("arrows", left, pickIndex);
            Rest(ak, pt.P);
            var place = PassedAt(ak, pt.P);
            var rot = Passed(ak, Local ? pt.R : Q4.Identity);
            EditorGUI.BeginChangeCheck();
            var moved = Handles.PositionHandle(place, rot);
            if (EditorGUI.EndChangeCheck())
            {
                Take(pickIndex, left);
                HandTool.Reach(ctx, left, pf, HandContext.Vec(Target(ak, pt.P, Moved(ak, moved))));
            }
        }

        // ------------------------------------------------------------------------------------------------ Ctrl: onto the item
        // the item's surface for the drag, read once when Ctrl first snaps in it, and what the last snap found
        static ItemSurface snapSurface;
        static bool snapping;
        static V3 snapHit, snapNormal;

        /// <summary>
        /// With Ctrl held, a dragged fingertip dot sets the tip down on the item's surface under the pointer, the glove's
        /// skin touching it. True when it did. Over no part of the item, or without Ctrl, false: the tip follows freely.
        /// </summary>
        static bool SnapDot(HandContext ctx, bool left, HandFinger f, string key)
        {
            snapping = false;
            if (!EditorGUI.actionKey) return false;
            var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
            if (!Snap(ctx, left, f, ray.origin, ray.direction)) return false;
            // the free drag goes on from where the tip now is
            var pose = HandTool.Drawn(ctx, left);
            if (pose != null) targets[key] = pose.World(ctx.Place)[f.Tip].P;
            return true;
        }

        static bool Snap(HandContext ctx, bool left, HandFinger f, Vector3 origin, Vector3 direction)
        {
            if (snapSurface == null) snapSurface = HandTool.ItemSurfaceOf(ctx, out _);
            var at = HandWrap.Aim(snapSurface, HandContext.V(origin), HandContext.V(direction), V3.Zero, out bool hit, out V3 normal);
            if (!hit) return false;
            snapping = true;
            snapHit = at;
            snapNormal = normal;
            HandTool.SnapTip(ctx, left, f, at, normal);
            return true;
        }

        static bool keepMark;

        /// <summary>For pictures: a fingertip set down along a ray as a Ctrl drag would, its mark kept until the hand is let go.</summary>
        internal static bool SnapFor(HandContext ctx, bool left, int finger, Vector3 origin, Vector3 direction)
        {
            snapSurface = null;
            bool hit = Snap(ctx, left, HandFinger.All[finger], origin, direction);
            keepMark = hit;
            snapSurface = null;
            SceneView.RepaintAll();
            return hit;
        }

        /// <summary>While a Ctrl drag snaps: a ring on the surface at the point found, and a line along its normal.</summary>
        static void SnapMark()
        {
            if (GUIUtility.hotControl == 0 && !keepMark) { snapping = false; snapSurface = null; return; }
            if (!snapping || Event.current.type != EventType.Repaint) return;
            var p = HandContext.Vec(snapHit);
            var n = HandContext.Vec(snapNormal);
            float s = Size(p, 0.05f, 0.003f, 0.008f);
            var oldZ = Handles.zTest;
            Handles.zTest = UnityEngine.Rendering.CompareFunction.Always;
            Handles.color = new Color(0.3f, 1f, 0.9f);
            Handles.DrawWireDisc(p, n, s, 2f);
            Handles.DrawLine(p, p + n * s * 2.5f, 2f);
            Handles.zTest = oldZ;
        }

        static void Wrist(HandContext ctx, bool left, Frame[] world)
        {
            HandMoveWarning.Idle();
            if (!HandTool.CanTurn(ctx, HandJoints.Wrist)) return;
            var w = world[HandJoints.Wrist];
            var at = HandContext.Vec(w.P);
            float s = Size(at, 0.06f, 0.003f, 0.01f);
            bool picked = pick == Pick.Wrist && pickLeft == left;
            Handles.color = picked ? Picked : WristColor;
            if (Handles.Button(at, HandContext.Rot(w.R), s, s * 1.4f, Handles.CubeHandleCap))
            {
                if (picked) Unpick();
                else PickWrist(left);
            }
            if (!picked) return;
            string key = Key("wrist", left, 0);
            var place = PassedAt(key, w.P);
            var rot = Passed(key, Local ? w.R : Q4.Identity);
            var tool = Tools.current;
            Vector3 got = place;
            Quaternion turned = rot;
            EditorGUI.BeginChangeCheck();
            if (tool == Tool.Move) got = Handles.PositionHandle(place, rot);
            else if (tool == Tool.Rotate) turned = Handles.RotationHandle(rot, place);
            else Handles.TransformHandle(ref got, ref turned);
            if (EditorGUI.EndChangeCheck())
            {
                HandMoveWarning.Moving(ctx);
                var move = Moved(key, got);
                var turn = Turned(key, turned);
                HandTool.MoveWrist(ctx, left, HandContext.Vec(move), turn);
            }
        }
    }
}
