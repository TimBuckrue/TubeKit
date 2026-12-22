// What the handles and sliders do to a drawn hand, Unity-free: a finger's curl and spread, a fingertip followed by its
// finger (inverse kinematics), and the joint limits on each turn. Each works on the drawn local rotations of one hand
// (HandPose) and leaves bone lengths alone: only rotations change.
using System;
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>A finger: its joints from the hand outward, its tip, and how it closes.</summary>
    internal sealed class HandFinger
    {
        internal string Name;
        /// <summary>HandJoints.FingerNames index.</summary>
        internal int Finger;
        /// <summary>The joints that bend, from the hand outward.</summary>
        internal int[] Chain;
        internal int Tip;
        /// <summary>Degrees each joint of Chain closes for a curl of 1, in the proportions a finger closes.</summary>
        internal double[] Curl;
        /// <summary>The joint a spread turns sideways.</summary>
        internal int Knuckle;
        /// <summary>The finger whose tip a spread moves away from.</summary>
        internal int Away;
        /// <summary>How much of the hand's spread this finger takes.</summary>
        internal double Fan;

        // the curl: the knuckle most, the middle joint more, the end joint less, as the end joint follows the middle one.
        // The thumb closes mostly at its two outer joints, a little at its base.
        internal static readonly HandFinger[] All =
        {
            new HandFinger { Name = "Thumb", Finger = 1, Chain = new[] { 2, 3, 4 }, Tip = 5, Curl = new[] { 15.0, 55, 75 }, Knuckle = 2, Away = 1, Fan = 0 },
            new HandFinger { Name = "Index", Finger = 2, Chain = new[] { 7, 8, 9 }, Tip = 10, Curl = new[] { 80.0, 100, 70 }, Knuckle = 7, Away = 2, Fan = 1 },
            new HandFinger { Name = "Middle", Finger = 3, Chain = new[] { 12, 13, 14 }, Tip = 15, Curl = new[] { 80.0, 100, 70 }, Knuckle = 12, Away = 3, Fan = 0.2 },
            new HandFinger { Name = "Ring", Finger = 4, Chain = new[] { 17, 18, 19 }, Tip = 20, Curl = new[] { 80.0, 100, 70 }, Knuckle = 17, Away = 2, Fan = 0.6 },
            new HandFinger { Name = "Little", Finger = 5, Chain = new[] { 22, 23, 24 }, Tip = 25, Curl = new[] { 80.0, 100, 70 }, Knuckle = 22, Away = 3, Fan = 1 },
        };

        internal static HandFinger Of(int joint)
        {
            int f = joint >= 0 && joint < HandJoints.Count ? HandJoints.Fingers[joint] : -1;
            foreach (var x in All) if (x.Finger == f) return x;
            return null;
        }

        internal static HandFinger ByName(string name)
        {
            foreach (var x in All) if (string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)) return x;
            return null;
        }

        internal double CurlSum
        {
            get { double s = 0; foreach (var c in Curl) s += c; return s; }
        }
    }

    internal static class HandSolve
    {
        // ------------------------------------------------------------------------------------------------ one joint
        /// <summary>
        /// Sets a joint's drawn rotation, held within its limit when limits are on. True when the limit held it back.
        /// </summary>
        internal static bool Turn(HandPose drawn, HandPose rest, int joint, Q4 to, bool left, bool limits) =>
            Turn(drawn, rest, joint, to, left, limits, out _);

        /// <summary>The same, and which limit held it back (HandLimits.Hold), or null.</summary>
        internal static bool Turn(HandPose drawn, HandPose rest, int joint, Q4 to, bool left, bool limits, out string stopped)
        {
            stopped = null;
            bool held = false;
            if (limits) held = HandLimits.Hold(joint, left, rest.Rot[joint], drawn.Rot[joint], ref to, out stopped);
            drawn.Rot[joint] = to.Normalized;
            return held;
        }

        /// <summary>
        /// Turns a joint by a turn given in the frame the grab point is in (as a handle turns it): its world rotation
        /// becomes turn * world rotation. Held by the limits when they are on.
        /// </summary>
        internal static bool TurnBy(HandPose drawn, HandPose rest, int joint, Q4 worldTurn, Frame grabPoint, bool left, bool limits, out string stopped)
        {
            var world = drawn.World(grabPoint);
            var parent = HandPose.ParentOf(world, grabPoint, joint);
            var to = (parent.R.Inverse * (worldTurn * world[joint].R)).Normalized;
            return Turn(drawn, rest, joint, to, left, limits, out stopped);
        }

        /// <summary>Adds to a joint's flex, spread, or twist against the rest shape (degrees, right-hand signs).</summary>
        internal static void AddAngles(HandPose drawn, HandPose rest, int joint, double flex, double spread, double twist, bool left, bool limits)
        {
            var r = rest.Rot[joint];
            HandLimits.Angles(r.Inverse * drawn.Rot[joint], left, out double f, out double s, out double t);
            var to = (r * HandLimits.FromAngles(f + flex, s + spread, t + twist, left)).Normalized;
            Turn(drawn, rest, joint, to, left, limits);
        }

        /// <summary>A joint's flex, spread, and twist against the rest shape, in degrees.</summary>
        internal static void GetAngles(HandPose drawn, HandPose rest, int joint, bool left, out double flex, out double spread, out double twist) =>
            HandLimits.Angles(rest.Rot[joint].Inverse * drawn.Rot[joint], left, out flex, out spread, out twist);

        /// <summary>Sets a joint's flex, spread, and twist against the rest shape, as typed, held by the limits when on.</summary>
        internal static bool SetAngles(HandPose drawn, HandPose rest, int joint, double flex, double spread, double twist, bool left, bool limits, out string stopped)
        {
            var to = (rest.Rot[joint] * HandLimits.FromAngles(flex, spread, twist, left)).Normalized;
            return Turn(drawn, rest, joint, to, left, limits, out stopped);
        }

        /// <summary>A turn scaled down (or up) by k: the same axis, k times the angle. Shift makes a drag ten times slower with it.</summary>
        internal static Q4 Scale(Q4 turn, double k) => k == 1 ? turn.Normalized : Q4.FromVector(turn.ToVector() * k);

        /// <summary>
        /// The step a rotation handle took, in the world: from the rotation it was handed (was) to the one it gave back
        /// (now), scaled by k. Handing each handle back what it gave makes this the mouse's step whether the handle
        /// counts from its start or from what it is handed.
        /// </summary>
        internal static Q4 Step(Q4 was, Q4 now, double k) => Scale((now * was.Inverse).Normalized, k);

        // ------------------------------------------------------------------------------------------------ curl and spread
        /// <summary>A finger's curl: 0 the rest shape, 1 closed, from its joints' flex against the rest shape.</summary>
        internal static double Curl(HandPose drawn, HandPose rest, HandFinger f, bool left)
        {
            double s = 0;
            for (int k = 0; k < f.Chain.Length; k++)
            {
                HandLimits.Angles(rest.Rot[f.Chain[k]].Inverse * drawn.Rot[f.Chain[k]], left, out double fl, out _, out _);
                s += fl;
            }
            return s / f.CurlSum;
        }

        /// <summary>Sets a finger's curl: each joint's flex moves by its share of the difference.</summary>
        internal static void SetCurl(HandPose drawn, HandPose rest, HandFinger f, double curl, bool left, bool limits)
        {
            double d = curl - Curl(drawn, rest, f, left);
            if (Math.Abs(d) < 1e-9) return;
            for (int k = 0; k < f.Chain.Length; k++) AddAngles(drawn, rest, f.Chain[k], d * f.Curl[k], 0, 0, left, limits);
        }

        /// <summary>The sign of a spread that moves the finger's tip away from its neighbor's: +1 or -1.</summary>
        internal static double Outward(HandPose drawn, HandFinger f, bool left)
        {
            var other = HandFinger.All[f.Away];
            var w0 = drawn.World(Frame.Identity);
            double d0 = V3.Distance(w0[f.Tip].P, w0[other.Tip].P);
            var p = drawn.Clone();
            p.Rot[f.Knuckle] = (p.Rot[f.Knuckle] * Q4.Degrees(V3.Up, left ? -2 : 2)).Normalized;
            var w1 = p.World(Frame.Identity);
            return V3.Distance(w1[f.Tip].P, w1[other.Tip].P) >= d0 ? 1 : -1;
        }

        /// <summary>A finger's spread in degrees against the rest shape, positive away from its neighbor.</summary>
        internal static double Spread(HandPose drawn, HandPose rest, HandFinger f, bool left)
        {
            HandLimits.Angles(rest.Rot[f.Knuckle].Inverse * drawn.Rot[f.Knuckle], left, out _, out double s, out _);
            return s * Outward(rest, f, left);
        }

        internal static void SetSpread(HandPose drawn, HandPose rest, HandFinger f, double degrees, bool left, bool limits)
        {
            double d = degrees - Spread(drawn, rest, f, left);
            if (Math.Abs(d) < 1e-9) return;
            AddAngles(drawn, rest, f.Knuckle, 0, d * Outward(rest, f, left), 0, left, limits);
        }

        static readonly int[] Four = { 1, 2, 3, 4 };

        /// <summary>The hand's curl: the four fingers' average. The thumb has its own.</summary>
        internal static double HandCurl(HandPose drawn, HandPose rest, bool left)
        {
            double s = 0;
            foreach (int i in Four) s += Curl(drawn, rest, HandFinger.All[i], left);
            return s / Four.Length;
        }

        internal static void SetHandCurl(HandPose drawn, HandPose rest, double curl, bool left, bool limits)
        {
            double d = curl - HandCurl(drawn, rest, left);
            foreach (int i in Four)
            {
                var f = HandFinger.All[i];
                SetCurl(drawn, rest, f, Curl(drawn, rest, f, left) + d, left, limits);
            }
        }

        /// <summary>The hand's spread: how far the index and little fingers fan out, in degrees.</summary>
        internal static double HandSpread(HandPose drawn, HandPose rest, bool left) =>
            (Spread(drawn, rest, HandFinger.All[1], left) + Spread(drawn, rest, HandFinger.All[4], left)) * 0.5;

        internal static void SetHandSpread(HandPose drawn, HandPose rest, double degrees, bool left, bool limits)
        {
            double d = degrees - HandSpread(drawn, rest, left);
            foreach (int i in Four)
            {
                var f = HandFinger.All[i];
                SetSpread(drawn, rest, f, Spread(drawn, rest, f, left) + d * f.Fan, left, limits);
            }
        }

        // ------------------------------------------------------------------------------------------------ a fingertip
        /// <summary>
        /// Turns the finger's joints so its tip goes to target (in the grab point's frame, as World gives places), by
        /// cyclic coordinate descent: each joint, from the tip inward, turned so the tip points at the target, held by
        /// the limits when they are on. Returns how far the tip ends from the target, in meters.
        /// </summary>
        internal static double Reach(HandPose drawn, HandPose rest, HandFinger f, V3 target, Frame grabPoint, bool left, bool limits,
                                     int rounds = 200, double within = 0.00002) =>
            Reach(drawn, rest, f, target, grabPoint, left, limits, out _, rounds, within);

        /// <summary>The same, and the limit that last held a joint back while the tip did not reach the target, or null.</summary>
        internal static double Reach(HandPose drawn, HandPose rest, HandFinger f, V3 target, Frame grabPoint, bool left, bool limits,
                                     out string stopped, int rounds = 200, double within = 0.00002)
        {
            stopped = null;
            // first the least change of all the joints together that moves the tip toward the target (damped least
            // squares): the finger keeps its shape, and a straight move stays straight. Then the descent below for
            // what that leaves, as when a limit holds a joint.
            double dist = Least(drawn, rest, f, target, grabPoint, left, limits, ref stopped, within);
            var w = drawn.World(grabPoint);
            int still = 0;
            for (int round = 0; round < rounds && dist > within; round++)
            {
                // from the tip inward, and every other round outward, so a joint held by its limit hands the turn on
                for (int s = 0; s < f.Chain.Length; s++)
                {
                    int k = round % 2 == 0 ? f.Chain.Length - 1 - s : s;
                    int j = f.Chain[k];
                    var jw = w[j];
                    var toTip = w[f.Tip].P - jw.P;
                    var toTarget = target - jw.P;
                    if (toTip.Length < 1e-9 || toTarget.Length < 1e-9) continue;
                    var turn = Q4.FromTo(toTip, toTarget);
                    var parent = HandPose.ParentOf(w, grabPoint, j);
                    var local = (parent.R.Inverse * (turn * jw.R)).Normalized;
                    if (Turn(drawn, rest, j, local, left, limits, out string held)) stopped = held;
                    w = drawn.World(grabPoint);
                }
                double d = V3.Distance(w[f.Tip].P, target);
                still = d > dist - 1e-9 ? still + 1 : 0;
                dist = d;
                if (still >= 12) break;                                                     // no more progress
            }
            // a limit that held a joint on the way does not matter when the tip got there
            if (dist <= 0.0005) stopped = null;
            return dist;
        }

        /// <summary>
        /// Damped least squares on the chain's joints, each turning about any axis: per step, the turns of least size
        /// that move the tip by the error (at most 5 mm a step), J^T (J J^T + d^2 I)^-1 e, turned in from the tip inward.
        /// </summary>
        static double Least(HandPose drawn, HandPose rest, HandFinger f, V3 target, Frame grabPoint, bool left, bool limits, ref string stopped, double within)
        {
            const double damping = 0.004;
            var w = drawn.World(grabPoint);
            double dist = V3.Distance(w[f.Tip].P, target);
            int n = f.Chain.Length, still = 0;
            var r = new V3[n];
            for (int step = 0; step < 80 && dist > within; step++)
            {
                var tip = w[f.Tip].P;
                var e = target - tip;
                if (e.Length > 0.005) e = e * (0.005 / e.Length);
                for (int k = 0; k < n; k++) r[k] = tip - w[f.Chain[k]].P;
                // J J^T = sum over joints of [r]x^T [r]x = sum (|r|^2 I - r r^T), symmetric 3 x 3
                double a00 = damping * damping, a01 = 0, a02 = 0, a11 = damping * damping, a12 = 0, a22 = damping * damping;
                for (int k = 0; k < n; k++)
                {
                    var v = r[k];
                    double l2 = V3.Dot(v, v);
                    a00 += l2 - v.X * v.X; a11 += l2 - v.Y * v.Y; a22 += l2 - v.Z * v.Z;
                    a01 -= v.X * v.Y; a02 -= v.X * v.Z; a12 -= v.Y * v.Z;
                }
                // solve (J J^T + d^2 I) y = e
                double c00 = a11 * a22 - a12 * a12, c01 = a02 * a12 - a01 * a22, c02 = a01 * a12 - a02 * a11;
                double det = a00 * c00 + a01 * c01 + a02 * c02;
                if (Math.Abs(det) < 1e-30) break;
                double c11 = a00 * a22 - a02 * a02, c12 = a01 * a02 - a00 * a12, c22 = a00 * a11 - a01 * a01;
                var y = new V3((c00 * e.X + c01 * e.Y + c02 * e.Z) / det, (c01 * e.X + c11 * e.Y + c12 * e.Z) / det, (c02 * e.X + c12 * e.Y + c22 * e.Z) / det);
                // each joint's turn: J_k^T y = r_k x y, a rotation vector in the world
                for (int k = n - 1; k >= 0; k--)
                {
                    var turn = Q4.FromVector(V3.Cross(r[k], y));
                    int j = f.Chain[k];
                    var parent = HandPose.ParentOf(w, grabPoint, j);
                    var local = (parent.R.Inverse * (turn * w[j].R)).Normalized;
                    if (Turn(drawn, rest, j, local, left, limits, out string held)) stopped = held;
                }
                w = drawn.World(grabPoint);
                double d = V3.Distance(w[f.Tip].P, target);
                still = d > dist - 1e-9 ? still + 1 : 0;
                dist = d;
                if (still >= 4) break;
            }
            return dist;
        }

        /// <summary>The bone lengths of a pose: each joint's distance from its parent.</summary>
        internal static double[] BoneLengths(HandPose p)
        {
            var l = new double[HandPose.Count];
            for (int i = 0; i < HandPose.Count; i++) l[i] = p.Pos[i].Length;
            return l;
        }

        /// <summary>The joints a handle may turn on one hand: those of the fingers a mask moves, every joint when null.</summary>
        internal static List<int> Editable(bool[] mask)
        {
            var list = new List<int>();
            foreach (var f in HandFinger.All)
                if (mask == null || mask[f.Finger])
                    foreach (int j in f.Chain) list.Add(j);
            return list;
        }
    }
}
