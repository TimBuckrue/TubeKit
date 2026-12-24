// COPY of src\Items\Backend\Hands\HandGrabTurn.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// Where a game item's grab point sits, carried to an item of a mod (TubeKit for Unity's Turn as the Game's). Unity-free:
// the hand sheet's reader in the game writes a grab point's place from an attachment's attach point with Relative, TubeKit
// for Unity sets a grab point with InOwnFrame, the in-game suite hand-sheet-turn checks both on the game's own items, and
// the Python reference (python\tubekit_py\handsheet.py, game_turn) follows the same rule. The Unity package has a copy
// (tools\sync_unity_shared.py).
//
// A rotation is a quaternion [x, y, z, w] in Unity's order, a place is [x, y, z] in meters.
//   An attachment: the hand lands where the game's does when the grab point sits, from the item's attach point, where the
//                  game's sits from its own: own = ownAttach * inverse(gameAttach) * gameGrab.
//   A prop:        the grab point keeps the game's place in the item's root frame: own = gameGrab.
using System;

namespace TubeKit.Backend
{
    internal static class HandGrabTurn
    {
        /// <summary>a grab point's place from an attach point: inverse(attach) * grab, both in the item root's frame</summary>
        internal static void Relative(float[] attachPos, float[] attachRot, float[] grabPos, float[] grabRot, out float[] pos, out float[] rot)
        {
            var inv = Conj(Norm(attachRot));
            pos = Rotate(inv, new[] { grabPos[0] - attachPos[0], grabPos[1] - attachPos[1], grabPos[2] - attachPos[2] });
            rot = Norm(Mul(inv, grabRot));
        }

        /// <summary>
        /// the grab point's place in the mod item's root frame. gamePos and gameRot: the game's grab point from its attach
        /// point (an attachment, with ownAttach the mod item's attach point in its root's frame), or in its root's frame
        /// (a prop, with ownAttach null)
        /// </summary>
        internal static void InOwnFrame(float[] gamePos, float[] gameRot, float[] ownAttachPos, float[] ownAttachRot, out float[] pos, out float[] rot)
        {
            if (ownAttachPos == null || ownAttachRot == null)
            {
                pos = new[] { gamePos[0], gamePos[1], gamePos[2] };
                rot = Norm(gameRot);
                return;
            }
            var a = Norm(ownAttachRot);
            var p = Rotate(a, gamePos);
            pos = new[] { ownAttachPos[0] + p[0], ownAttachPos[1] + p[1], ownAttachPos[2] + p[2] };
            rot = Norm(Mul(a, gameRot));
        }

        // ------------------------------------------------------------------------------------------------ math
        /// <summary>a * b, as Unity's Quaternion operator: b first, then a</summary>
        internal static float[] Mul(float[] a, float[] b) => new[]
        {
            a[3] * b[0] + a[0] * b[3] + a[1] * b[2] - a[2] * b[1],
            a[3] * b[1] + a[1] * b[3] + a[2] * b[0] - a[0] * b[2],
            a[3] * b[2] + a[2] * b[3] + a[0] * b[1] - a[1] * b[0],
            a[3] * b[3] - a[0] * b[0] - a[1] * b[1] - a[2] * b[2],
        };

        static float[] Conj(float[] q) => new[] { -q[0], -q[1], -q[2], q[3] };

        /// <summary>length 1, w at 0 or more; no rotation for a quaternion of almost no length</summary>
        internal static float[] Norm(float[] q)
        {
            float m = (float)Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
            if (m < 1e-6f) return new float[] { 0, 0, 0, 1 };
            float s = q[3] < 0f ? -1f / m : 1f / m;
            return new[] { q[0] * s, q[1] * s, q[2] * s, q[3] * s };
        }

        /// <summary>a vector turned by a quaternion, as Unity's Quaternion * Vector3</summary>
        static float[] Rotate(float[] q, float[] v)
        {
            float x = q[0] * 2f, y = q[1] * 2f, z = q[2] * 2f;
            float xx = q[0] * x, yy = q[1] * y, zz = q[2] * z, xy = q[0] * y, xz = q[0] * z, yz = q[1] * z;
            float wx = q[3] * x, wy = q[3] * y, wz = q[3] * z;
            return new[]
            {
                (1f - (yy + zz)) * v[0] + (xy - wz) * v[1] + (xz + wy) * v[2],
                (xy + wz) * v[0] + (1f - (xx + zz)) * v[1] + (yz - wx) * v[2],
                (xz - wy) * v[0] + (yz + wx) * v[1] + (1f - (xx + yy)) * v[2],
            };
        }
    }
}
