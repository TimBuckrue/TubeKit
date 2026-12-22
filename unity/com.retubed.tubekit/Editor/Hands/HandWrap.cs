// The hand model's surface posed by the joints (skinning on the processor, as Unity skins: each vertex moved by its
// bones' joint places times their bind poses, weighted), the item's surface as triangles, and Wrap: a finger closed
// from its present shape until the hand's surface touches the item's. Unity-free.
//
// Contact is found exactly for the hand's vertices: each step, each vertex of the finger moves along a short line, and
// the step stops where the first of those lines meets one of the item's triangles (every triangle of the item's meshes,
// no colliders). The step is then cut in half twelve times, so a joint stops within a thousandth of a degree of the
// touch. What it cannot see is an edge or corner of the item that pokes between the hand's vertices without one of them
// crossing it: the error there is the hand mesh's vertex spacing.
using System;
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>A hand model's mesh as bound, ready to pose: one hand of a .handmesh file.</summary>
    internal sealed class HandSkin
    {
        internal V3[] Bind;
        internal V3[] Normals;
        /// <summary>2 per vertex (UV 0), or null.</summary>
        internal float[] Uvs;
        /// <summary>4 per vertex: bone index and weight.</summary>
        internal int[] Bones;
        internal double[] Weights;
        /// <summary>Per bone: its joint, or -1.</summary>
        internal int[] BoneJoints;
        internal M4[] BindPoses;
        /// <summary>Per vertex: the joint that moves it most.</summary>
        internal int[] Main;
        /// <summary>All triangles, three vertex indices each, every submesh after the other.</summary>
        internal int[] Triangles;
        /// <summary>Per submesh: its first index into Triangles and its count.</summary>
        internal int[] SubStart, SubCount;

        internal int Count => Bind.Length;

        internal static HandSkin Of(HandMeshHand h)
        {
            if (h == null) return null;
            int n = h.Vertices;
            var s = new HandSkin { Bind = new V3[n], Bones = new int[n * 4], Weights = new double[n * 4], BoneJoints = (int[])h.Joints.Clone(), Main = new int[n], Uvs = h.Uvs };
            for (int i = 0; i < n; i++) s.Bind[i] = new V3(h.Positions[i * 3], h.Positions[i * 3 + 1], h.Positions[i * 3 + 2]);
            if (h.Normals != null)
            {
                s.Normals = new V3[n];
                for (int i = 0; i < n; i++) s.Normals[i] = new V3(h.Normals[i * 3], h.Normals[i * 3 + 1], h.Normals[i * 3 + 2]);
            }
            for (int i = 0; i < n * 4; i++)
            {
                s.Bones[i] = h.BoneIndices[i];
                s.Weights[i] = h.Weights[i];
            }
            s.BindPoses = new M4[h.Bones];
            for (int b = 0; b < h.Bones; b++) s.BindPoses[b] = M4.Of(h.BindPoses, b * 16);
            for (int i = 0; i < n; i++)
            {
                int best = -1;
                double bw = -1;
                for (int k = 0; k < 4; k++)
                {
                    double w = s.Weights[i * 4 + k];
                    if (w > bw) { bw = w; best = s.Bones[i * 4 + k]; }
                }
                s.Main[i] = best >= 0 && best < s.BoneJoints.Length ? s.BoneJoints[best] : -1;
            }
            int total = 0;
            foreach (var sm in h.Submeshes) total += sm.Length;
            s.Triangles = new int[total];
            s.SubStart = new int[h.Submeshes.Count];
            s.SubCount = new int[h.Submeshes.Count];
            int at = 0;
            for (int k = 0; k < h.Submeshes.Count; k++)
            {
                s.SubStart[k] = at;
                s.SubCount[k] = h.Submeshes[k].Length;
                Array.Copy(h.Submeshes[k], 0, s.Triangles, at, h.Submeshes[k].Length);
                at += h.Submeshes[k].Length;
            }
            return s;
        }

        /// <summary>
        /// Each bone's matrix for these joint places: the joint's place times its bind pose. A bone that is no joint
        /// goes with the wrist.
        /// </summary>
        internal M4[] Matrices(Frame[] joints)
        {
            var m = new M4[BoneJoints.Length];
            int wristBone = Array.IndexOf(BoneJoints, HandJoints.Wrist);
            for (int b = 0; b < m.Length; b++)
            {
                int j = BoneJoints[b];
                if (j >= 0) m[b] = joints[j].Matrix * BindPoses[b];
            }
            for (int b = 0; b < m.Length; b++)
                if (BoneJoints[b] < 0)
                    m[b] = wristBone >= 0 ? m[wristBone] : joints[HandJoints.Wrist].Matrix * BindPoses[b];
            return m;
        }

        /// <summary>The posed vertices (and normals when outNormals is given) of the vertices listed, or all when null.</summary>
        internal void Pose(Frame[] joints, V3[] outPos, V3[] outNormals = null, int[] only = null)
        {
            var m = Matrices(joints);
            int n = only != null ? only.Length : Count;
            for (int k = 0; k < n; k++)
            {
                int i = only != null ? only[k] : k;
                V3 p = V3.Zero, nn = V3.Zero;
                double wsum = 0;
                for (int q = 0; q < 4; q++)
                {
                    double w = Weights[i * 4 + q];
                    if (w <= 0) continue;
                    var b = m[Bones[i * 4 + q]];
                    p = p + b.Point(Bind[i]) * w;
                    if (outNormals != null && Normals != null) nn = nn + b.Direction(Normals[i]) * w;
                    wsum += w;
                }
                if (wsum > 1e-9 && Math.Abs(wsum - 1) > 1e-6) { p = p * (1 / wsum); }
                outPos[only != null ? k : i] = p;
                if (outNormals != null) outNormals[only != null ? k : i] = nn.Normalized;
            }
        }

        /// <summary>The vertices of a finger's end: those its last joint or its tip moves most.</summary>
        internal int[] PadVertices(HandFinger f)
        {
            var list = new List<int>();
            int last = f.Chain[f.Chain.Length - 1];
            for (int i = 0; i < Count; i++)
                if (Main[i] == last || Main[i] == f.Tip) list.Add(i);
            return list.ToArray();
        }

        readonly Dictionary<int, double> thickness = new Dictionary<int, double>();

        /// <summary>
        /// How far the model's surface is from a finger's tip joint, in meters: of the finger end's vertices in the rest
        /// shape, the distance from the tip joint that a tenth of them are nearer than. Measured once per model and finger.
        /// 0 when the finger's end has no vertex.
        /// </summary>
        internal double TipThickness(HandFinger f, HandPose rest)
        {
            if (thickness.TryGetValue(f.Finger, out double t)) return t;
            var pad = PadVertices(f);
            t = 0;
            if (pad.Length > 0 && rest != null)
            {
                var world = rest.World(Frame.Identity);
                var pos = new V3[pad.Length];
                Pose(world, pos, null, pad);
                var d = new double[pad.Length];
                for (int k = 0; k < pad.Length; k++) d[k] = V3.Distance(pos[k], world[f.Tip].P);
                Array.Sort(d);
                t = d[Math.Min(d.Length - 1, d.Length / 10)];
            }
            thickness[f.Finger] = t;
            return t;
        }

        /// <summary>The vertices a finger's joints move most, with the index in the finger's chain of the joint that moves each (the tip counts as the last).</summary>
        internal int[] FingerVertices(HandFinger f, out int[] segment)
        {
            var list = new List<int>();
            var seg = new List<int>();
            for (int i = 0; i < Count; i++)
            {
                int j = Main[i];
                int k = Array.IndexOf(f.Chain, j);
                if (j == f.Tip) k = f.Chain.Length - 1;
                if (k < 0) continue;
                list.Add(i);
                seg.Add(k);
            }
            segment = seg.ToArray();
            return list.ToArray();
        }
    }

    /// <summary>The item's surface as triangles in one frame, with a grid so a short line meets few of them.</summary>
    internal sealed class ItemSurface
    {
        readonly List<V3> a = new List<V3>(), b = new List<V3>(), c = new List<V3>();
        Dictionary<long, List<int>> grid;
        double cell = 0.01;
        V3 lo, hi;

        internal int Count => a.Count;

        internal void Add(V3 p0, V3 p1, V3 p2)
        {
            a.Add(p0);
            b.Add(p1);
            c.Add(p2);
            grid = null;
        }

        long Key(int x, int y, int z) => ((long)(x & 0x1FFFFF) << 42) | ((long)(y & 0x1FFFFF) << 21) | (long)(z & 0x1FFFFF);

        int Cell(double v) => (int)Math.Floor(v / cell);

        /// <summary>Puts the triangles that reach the box into cells of size meters. Others are not looked at.</summary>
        internal void Index(V3 boxLo, V3 boxHi, double size = 0.01)
        {
            cell = size;
            lo = boxLo;
            hi = boxHi;
            grid = new Dictionary<long, List<int>>();
            for (int t = 0; t < a.Count; t++)
            {
                var tlo = new V3(Math.Min(a[t].X, Math.Min(b[t].X, c[t].X)), Math.Min(a[t].Y, Math.Min(b[t].Y, c[t].Y)), Math.Min(a[t].Z, Math.Min(b[t].Z, c[t].Z)));
                var thi = new V3(Math.Max(a[t].X, Math.Max(b[t].X, c[t].X)), Math.Max(a[t].Y, Math.Max(b[t].Y, c[t].Y)), Math.Max(a[t].Z, Math.Max(b[t].Z, c[t].Z)));
                if (thi.X < lo.X || thi.Y < lo.Y || thi.Z < lo.Z || tlo.X > hi.X || tlo.Y > hi.Y || tlo.Z > hi.Z) continue;
                int x0 = Cell(Math.Max(tlo.X, lo.X)), x1 = Cell(Math.Min(thi.X, hi.X));
                int y0 = Cell(Math.Max(tlo.Y, lo.Y)), y1 = Cell(Math.Min(thi.Y, hi.Y));
                int z0 = Cell(Math.Max(tlo.Z, lo.Z)), z1 = Cell(Math.Min(thi.Z, hi.Z));
                for (int x = x0; x <= x1; x++)
                    for (int y = y0; y <= y1; y++)
                        for (int z = z0; z <= z1; z++)
                        {
                            long k = Key(x, y, z);
                            if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                            l.Add(t);
                        }
            }
        }

        /// <summary>True when the line from p to q meets a triangle (both ends included).</summary>
        internal bool Crosses(V3 p, V3 q)
        {
            if (grid == null) Index(new V3(-1e3, -1e3, -1e3), new V3(1e3, 1e3, 1e3), 0.05);
            int x0 = Cell(Math.Min(p.X, q.X)), x1 = Cell(Math.Max(p.X, q.X));
            int y0 = Cell(Math.Min(p.Y, q.Y)), y1 = Cell(Math.Max(p.Y, q.Y));
            int z0 = Cell(Math.Min(p.Z, q.Z)), z1 = Cell(Math.Max(p.Z, q.Z));
            if ((long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1) > 64) return CrossesAny(p, q);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    for (int z = z0; z <= z1; z++)
                        if (grid.TryGetValue(Key(x, y, z), out var l))
                            foreach (int t in l)
                                if (Segment(p, q, a[t], b[t], c[t])) return true;
            return false;
        }

        bool CrossesAny(V3 p, V3 q)
        {
            for (int t = 0; t < a.Count; t++) if (Segment(p, q, a[t], b[t], c[t])) return true;
            return false;
        }

        /// <summary>The line p..q against one triangle (Moller and Trumbore), both faces.</summary>
        internal static bool Segment(V3 p, V3 q, V3 v0, V3 v1, V3 v2)
        {
            var d = q - p;
            var e1 = v1 - v0;
            var e2 = v2 - v0;
            var h = V3.Cross(d, e2);
            double det = V3.Dot(e1, h);
            if (Math.Abs(det) < 1e-18) return false;
            double inv = 1.0 / det;
            var s = p - v0;
            double u = inv * V3.Dot(s, h);
            if (u < 0 || u > 1) return false;
            var qq = V3.Cross(s, e1);
            double v = inv * V3.Dot(d, qq);
            if (v < 0 || u + v > 1) return false;
            double t = inv * V3.Dot(e2, qq);
            return t >= 0 && t <= 1;
        }

        /// <summary>
        /// The nearest triangle a ray meets in front of its origin: where (hit) and the triangle's normal turned to face
        /// the ray's origin. False when it meets none.
        /// </summary>
        internal bool Raycast(V3 origin, V3 direction, out V3 hit, out V3 normal)
        {
            hit = V3.Zero;
            normal = V3.Zero;
            var d = direction.Normalized;
            if (d.Length < 0.5) return false;
            double best = double.MaxValue;
            int found = -1;
            for (int t = 0; t < a.Count; t++)
            {
                var e1 = b[t] - a[t];
                var e2 = c[t] - a[t];
                var h = V3.Cross(d, e2);
                double det = V3.Dot(e1, h);
                if (Math.Abs(det) < 1e-18) continue;
                double inv = 1.0 / det;
                var s = origin - a[t];
                double u = inv * V3.Dot(s, h);
                if (u < 0 || u > 1) continue;
                var q = V3.Cross(s, e1);
                double v = inv * V3.Dot(d, q);
                if (v < 0 || u + v > 1) continue;
                double dist = inv * V3.Dot(e2, q);
                if (dist > 1e-9 && dist < best) { best = dist; found = t; }
            }
            if (found < 0) return false;
            hit = origin + d * best;
            normal = V3.Cross(b[found] - a[found], c[found] - a[found]).Normalized;
            if (V3.Dot(normal, d) > 0) normal = -normal;
            return true;
        }

        /// <summary>The shortest distance from a point to the surface, in meters (for checks).</summary>
        internal double Distance(V3 p)
        {
            double best = double.MaxValue;
            for (int t = 0; t < a.Count; t++) best = Math.Min(best, V3.Distance(p, Closest(p, a[t], b[t], c[t])));
            return best;
        }

        static V3 Closest(V3 p, V3 a0, V3 b0, V3 c0)
        {
            // Ericson, Real-Time Collision Detection, 5.1.5
            var ab = b0 - a0; var ac = c0 - a0; var ap = p - a0;
            double d1 = V3.Dot(ab, ap), d2 = V3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a0;
            var bp = p - b0;
            double d3 = V3.Dot(ab, bp), d4 = V3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b0;
            double vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a0 + ab * (d1 / (d1 - d3));
            var cp = p - c0;
            double d5 = V3.Dot(ab, cp), d6 = V3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c0;
            double vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a0 + ac * (d2 / (d2 - d6));
            double va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b0 + (c0 - b0) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            double den = 1.0 / (va + vb + vc);
            return a0 + ab * (vb * den) + ac * (vc * den);
        }
    }

    /// <summary>What Wrap did to a finger.</summary>
    internal sealed class WrapResult
    {
        /// <summary>The finger touches the item.</summary>
        internal bool Touched;
        /// <summary>Degrees each joint of the chain closed.</summary>
        internal double[] Closed;
    }

    internal static class HandWrap
    {
        /// <summary>
        /// Closes a finger from its present shape until the hand's surface touches the item's, and stops there. The
        /// joints close together in the proportions of a curl. Where a part of the finger touches, the joints that move
        /// that part stop, and the joints beyond it go on closing. A joint also stops at its limit (when limits are off,
        /// at 150 degrees of its own). The surface and the grab point are in one frame.
        /// </summary>
        internal static WrapResult Close(HandPose drawn, HandPose rest, HandFinger f, HandSkin skin, ItemSurface item, Frame grabPoint, bool left, bool limits,
                                         double stepDegrees = 2)
        {
            var result = new WrapResult { Closed = new double[f.Chain.Length] };
            if (skin == null || item == null || item.Count == 0) return result;
            var verts = skin.FingerVertices(f, out int[] seg);
            if (verts.Length == 0) return result;
            var now = new V3[verts.Length];
            var next = new V3[verts.Length];
            skin.Pose(drawn.World(grabPoint), now, null, verts);

            // only the triangles near the finger matter: the box of the finger's reach
            var wrist = drawn.World(grabPoint)[HandJoints.Wrist].P;
            double reach = 0.25;
            item.Index(new V3(wrist.X - reach, wrist.Y - reach, wrist.Z - reach), new V3(wrist.X + reach, wrist.Y + reach, wrist.Z + reach), 0.006);

            var moving = new bool[f.Chain.Length];
            var cap = new double[f.Chain.Length];
            var start = new double[f.Chain.Length];
            for (int k = 0; k < moving.Length; k++)
            {
                int j = f.Chain[k];
                HandLimits.Angles(rest.Rot[j].Inverse * drawn.Rot[j], left, out start[k], out _, out _);
                cap[k] = limits ? Math.Max(HandLimits.Table[j].FlexMax, start[k]) : start[k] + 150;
                moving[k] = start[k] < cap[k] - 1e-9;
            }
            double most = 0;
            foreach (var c in f.Curl) most = Math.Max(most, c);
            double share = stepDegrees / most;

            for (int guard = 0; guard < 1000; guard++)
            {
                bool any = false;
                foreach (var m in moving) any |= m;
                if (!any) break;
                // one step: each moving joint closes its share
                var trial = drawn.Clone();
                var stuck = Step(trial, rest, f, moving, share, 1.0, left, cap);
                skin.Pose(trial.World(grabPoint), next, null, verts);
                if (FirstHit(item, now, next) < 0)
                {
                    Accept(drawn, trial, f);
                    var t = now; now = next; next = t;
                    for (int k = 0; k < moving.Length; k++) if (stuck[k]) moving[k] = false;
                    continue;
                }
                // a touch inside the step: halve the step until the touch is found
                double good = 0, bad = 1;
                for (int h = 0; h < 12; h++)
                {
                    double mid = (good + bad) * 0.5;
                    var probe = drawn.Clone();
                    Step(probe, rest, f, moving, share, mid, left, cap);
                    skin.Pose(probe.World(grabPoint), next, null, verts);
                    if (FirstHit(item, now, next) < 0) good = mid; else bad = mid;
                }
                var last = drawn.Clone();
                Step(last, rest, f, moving, share, good, left, cap);
                Accept(drawn, last, f);
                // the part that touched: the joints that move it stop, the ones beyond it go on
                var over = drawn.Clone();
                Step(over, rest, f, moving, share, bad - good, left, cap);
                skin.Pose(drawn.World(grabPoint), now, null, verts);
                skin.Pose(over.World(grabPoint), next, null, verts);
                int part = Touching(item, now, next, seg);
                bool stopped = false;
                for (int k = 0; k <= part && k < moving.Length; k++)
                    if (moving[k]) { moving[k] = false; stopped = true; }
                if (!stopped)
                    for (int k = 0; k < moving.Length; k++)
                        if (moving[k]) { moving[k] = false; break; }
                result.Touched = true;
            }
            for (int k = 0; k < f.Chain.Length; k++)
            {
                HandLimits.Angles(rest.Rot[f.Chain[k]].Inverse * drawn.Rot[f.Chain[k]], left, out double end, out _, out _);
                result.Closed[k] = end - start[k];
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------ snapping a tip
        /// <summary>
        /// Where a fingertip dragged with Ctrl goes: the point of the item under the pointer (the ray from origin along
        /// direction), with snapped true and the surface's normal. Over no part of the item, the free target.
        /// </summary>
        internal static V3 Aim(ItemSurface item, V3 origin, V3 direction, V3 free, out bool snapped, out V3 normal)
        {
            normal = V3.Zero;
            var hit = V3.Zero;
            snapped = item != null && item.Count > 0 && item.Raycast(origin, direction, out hit, out normal);
            return snapped ? hit : free;
        }

        /// <summary>
        /// Sets a fingertip down on the surface at hit: the finger reaches for hit pushed out along the normal by the
        /// glove's thickness at the tip, then for as much more or less as the finger end's skin is off the surface, until
        /// the nearest of its vertices is on it (a twentieth of a millimeter out, never through). Without a model the tip
        /// joint itself goes to hit. Returns the skin's gap to the surface in meters.
        /// </summary>
        internal static double Settle(HandPose drawn, HandPose rest, HandFinger f, HandSkin skin, V3 hit, V3 normal, Frame grabPoint, bool left, bool limits,
                                      out string stopped)
        {
            var n = normal.Normalized;
            var pad = skin != null ? skin.PadVertices(f) : null;
            double thick = pad != null && pad.Length > 0 ? skin.TipThickness(f, rest) : 0;
            var target = hit + n * thick;
            const double aim = 0.00005;
            double gap = 0;
            stopped = null;
            for (int round = 0; round < 6; round++)
            {
                HandSolve.Reach(drawn, rest, f, target, grabPoint, left, limits, out stopped, 60);
                var world = drawn.World(grabPoint);
                if (pad == null || pad.Length == 0) return V3.Dot(world[f.Tip].P - hit, n);
                var pos = new V3[pad.Length];
                skin.Pose(world, pos, null, pad);
                gap = double.MaxValue;
                foreach (var p in pos) gap = Math.Min(gap, V3.Dot(p - hit, n));
                if (Math.Abs(gap - aim) < 0.00004) break;
                target = target - n * (gap - aim);
            }
            return gap;
        }

        /// <summary>Closes each moving joint by share * its curl weight * fraction degrees, up to its cap. True per joint at its cap.</summary>
        static bool[] Step(HandPose p, HandPose rest, HandFinger f, bool[] moving, double share, double fraction, bool left, double[] cap)
        {
            var stuck = new bool[f.Chain.Length];
            for (int k = 0; k < f.Chain.Length; k++)
            {
                if (!moving[k]) continue;
                int j = f.Chain[k];
                HandLimits.Angles(rest.Rot[j].Inverse * p.Rot[j], left, out double fl, out double sp, out double tw);
                double to = Math.Min(fl + f.Curl[k] * share * fraction, cap[k]);
                if (to >= cap[k] - 1e-9) stuck[k] = true;
                p.Rot[j] = (rest.Rot[j] * HandLimits.FromAngles(to, sp, tw, left)).Normalized;
            }
            return stuck;
        }

        static void Accept(HandPose drawn, HandPose trial, HandFinger f)
        {
            foreach (int j in f.Chain) drawn.Rot[j] = trial.Rot[j];
        }

        /// <summary>The first vertex whose line from now to next meets the item, or -1.</summary>
        static int FirstHit(ItemSurface item, V3[] now, V3[] next)
        {
            for (int i = 0; i < now.Length; i++)
                if (item.Crosses(now[i], next[i])) return i;
            return -1;
        }

        /// <summary>The outermost part of the finger (chain index) whose vertices meet the item between now and next, or -1.</summary>
        static int Touching(ItemSurface item, V3[] now, V3[] next, int[] seg)
        {
            int part = -1;
            for (int i = 0; i < now.Length; i++)
                if (seg[i] > part && item.Crosses(now[i], next[i])) part = seg[i];
            return part;
        }
    }
}
