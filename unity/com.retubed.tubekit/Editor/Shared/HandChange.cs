// COPY of src\Items\Backend\Hands\HandChange.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The rule of a hand shape's change, format 3 (docs\ITEM_PACKAGE.md, "Hand shapes"). Unity-free: the offline test
// compiles it on .NET, the Unity package has a copy (tools\sync_unity_shared.py), and the Python reference validator
// (python\tubekit_py\itempkg.py, hand_joint and hand_wrist) follows the same rule on the same vectors
// (tests\items\vectors\hands.json).
//
// A rotation is a quaternion [x, y, z, w] in Unity's order, a place is [x, y, z] in meters.
//   A joint:  drawn = base * change        the change turns the joint in its own frame, after the base rotation
//   The wrist: drawn place = base place + move, drawn rotation = turn * base rotation
//              the move and the turn are in the grab point's frame, and the turn is about the wrist's own place
// The change is the same numbers whatever the base: it is what the author turned and moved, never the base's own numbers.
using System;

namespace TubeKit.Backend
{
    internal static class HandChange
    {
        /// <summary>a joint's drawn rotation: the base rotation, then the change in the joint's own frame</summary>
        internal static float[] Joint(float[] baseRot, float[] change) => Norm(Mul(baseRot, change));

        /// <summary>the change that turns baseRot into drawn: inverse(base) * drawn</summary>
        internal static float[] JointChange(float[] baseRot, float[] drawn) => Norm(Mul(Inverse(baseRot), drawn));

        /// <summary>the wrist's drawn place and rotation, in the grab point's frame</summary>
        internal static void Wrist(float[] basePos, float[] baseRot, float[] move, float[] turn, out float[] pos, out float[] rot)
        {
            move = move ?? new float[] { 0, 0, 0 };
            turn = turn ?? new float[] { 0, 0, 0, 1 };
            pos = new[] { basePos[0] + move[0], basePos[1] + move[1], basePos[2] + move[2] };
            rot = Norm(Mul(turn, baseRot));
        }

        /// <summary>the move and the turn that take the base wrist to the drawn wrist</summary>
        internal static void WristChange(float[] basePos, float[] baseRot, float[] pos, float[] rot, out float[] move, out float[] turn)
        {
            move = new[] { pos[0] - basePos[0], pos[1] - basePos[1], pos[2] - basePos[2] };
            turn = Norm(Mul(rot, Inverse(baseRot)));
        }

        /// <summary>a * b, as Unity's Quaternion operator: b first, then a</summary>
        internal static float[] Mul(float[] a, float[] b)
        {
            double ax = a[0], ay = a[1], az = a[2], aw = a[3], bx = b[0], by = b[1], bz = b[2], bw = b[3];
            return new[]
            {
                (float)(aw * bx + ax * bw + ay * bz - az * by),
                (float)(aw * by + ay * bw + az * bx - ax * bz),
                (float)(aw * bz + az * bw + ax * by - ay * bx),
                (float)(aw * bw - ax * bx - ay * by - az * bz),
            };
        }

        internal static float[] Inverse(float[] q)
        {
            double n = (double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3];
            if (n < 1e-12) return new float[] { 0, 0, 0, 1 };
            return new[] { (float)(-q[0] / n), (float)(-q[1] / n), (float)(-q[2] / n), (float)(q[3] / n) };
        }

        /// <summary>length 1, w 0 or more (q and -q are the same rotation); a zero quaternion is no rotation</summary>
        internal static float[] Norm(float[] q)
        {
            double n = Math.Sqrt((double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3]);
            if (n < 1e-9) return new float[] { 0, 0, 0, 1 };
            double s = q[3] < 0 ? -1.0 / n : 1.0 / n;
            return new[] { (float)(q[0] * s), (float)(q[1] * s), (float)(q[2] * s), (float)(q[3] * s) };
        }

        /// <summary>the angle between two rotations in degrees, 0 to 180</summary>
        internal static double Angle(float[] a, float[] b)
        {
            double na = Math.Sqrt((double)a[0] * a[0] + (double)a[1] * a[1] + (double)a[2] * a[2] + (double)a[3] * a[3]);
            double nb = Math.Sqrt((double)b[0] * b[0] + (double)b[1] * b[1] + (double)b[2] * b[2] + (double)b[3] * b[3]);
            if (na < 1e-9 || nb < 1e-9) return double.NaN;
            double d = Math.Abs((double)a[0] * b[0] + (double)a[1] * b[1] + (double)a[2] * b[2] + (double)a[3] * b[3]) / (na * nb);
            return 2.0 * Math.Acos(Math.Min(1.0, d)) * 180.0 / Math.PI;
        }
    }
}
