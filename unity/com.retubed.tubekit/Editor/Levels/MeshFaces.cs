// Faces both ways at the same place in a Mesh Collider's mesh: two triangles on the same three points, turned opposite
// ways, as a modeling tool makes a thin wall "double-sided". The game's bullets take such a pair as an entry and an exit
// of no thickness now and then, and fly on through it (its ResolveHitsJob drops coincident faces of one material turned
// opposite ways): 3 of 96 shots in the suite levels-walls. LevelPass's collider checks warn about it (level-checks.md), and offer to use a
// Box Collider in its place when that is safe: a flat mesh, square to the object's own axes, that fills its rectangle.
//
// A flat mesh of one face that stands as a wall gets a note: a face stops shots on its front only, so a shot from
// behind goes through it. A floor of one face, up, gets none.
//
// The search is cheap: each triangle's three corners, rounded to a tenth of a millimeter and sorted, are its key, and the
// order its corners come in says which way it is turned. A mesh of more than MostTriangles is not searched.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class MeshFaces
    {
        /// <summary>a mesh with more triangles than this is not searched, so the export never stalls</summary>
        internal const int MostTriangles = 300000;
        /// <summary>the thickness of the Box Collider the fix makes, in meters</summary>
        internal const float BoxThickness = 0.02f;

        struct Key : IEquatable<Key>
        {
            internal long A, B, C, D, E, F, G, H, I;
            public bool Equals(Key o) => A == o.A && B == o.B && C == o.C && D == o.D && E == o.E && F == o.F && G == o.G && H == o.H && I == o.I;
            public override bool Equals(object o) => o is Key k && Equals(k);
            public override int GetHashCode()
            {
                unchecked
                {
                    long h = A;
                    foreach (var x in new[] { B, C, D, E, F, G, H, I }) h = h * 1000003 ^ x;
                    return (int)(h ^ (h >> 32));
                }
            }
        }

        static long Q(float f) => (long)Math.Round(f * 10000.0);

        static int Compare(Vector3 a, Vector3 b)
        {
            long ax = Q(a.x), bx = Q(b.x);
            if (ax != bx) return ax.CompareTo(bx);
            long ay = Q(a.y), by = Q(b.y);
            if (ay != by) return ay.CompareTo(by);
            return Q(a.z).CompareTo(Q(b.z));
        }

        /// <summary>how many pairs of faces turned both ways at the same place the mesh has, or -1 when it is too large to search or cannot be read</summary>
        internal static int DoubledPairs(Mesh mesh)
        {
            if (mesh == null) return -1;
            Vector3[] v;
            int[] t;
            try
            {
                if (mesh.GetIndexCount(0) < 0) return -1;
                long count = 0;
                for (int s = 0; s < mesh.subMeshCount; s++) if (mesh.GetTopology(s) == MeshTopology.Triangles) count += mesh.GetIndexCount(s);
                if (count / 3 > MostTriangles) return -1;
                v = mesh.vertices;
                var all = new List<int>((int)count);
                for (int s = 0; s < mesh.subMeshCount; s++) if (mesh.GetTopology(s) == MeshTopology.Triangles) all.AddRange(mesh.GetTriangles(s));
                t = all.ToArray();
            }
            catch (Exception) { return -1; }
            var seen = new Dictionary<Key, int>();
            int pairs = 0;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                var p = new[] { v[t[i]], v[t[i + 1]], v[t[i + 2]] };
                // the corner that sorts first leads, the other two keep their turn: which comes next says the winding
                int lead = 0;
                if (Compare(p[1], p[lead]) < 0) lead = 1;
                if (Compare(p[2], p[lead]) < 0) lead = 2;
                var a = p[lead];
                var b = p[(lead + 1) % 3];
                var c = p[(lead + 2) % 3];
                int turn = Compare(b, c) < 0 ? 1 : 2;
                if (Compare(b, c) > 0) { var x = b; b = c; c = x; }
                var k = new Key { A = Q(a.x), B = Q(a.y), C = Q(a.z), D = Q(b.x), E = Q(b.y), F = Q(b.z), G = Q(c.x), H = Q(c.y), I = Q(c.z) };
                seen.TryGetValue(k, out int had);
                if ((had & turn) == 0 && (had & (3 - turn)) != 0) pairs++;
                seen[k] = had | turn;
            }
            return pairs;
        }

        /// <summary>
        /// The Box Collider that may take the mesh's place, in the mesh's own space, or null when it is not safe: the mesh
        /// must be flat (every corner within a millimeter of one plane), that plane square to one of its own axes, and its
        /// faces must fill the rectangle of its bounds in that plane (within 1 %), so the box covers what the mesh covered
        /// and no more. The box is BoxThickness deep across the plane
        /// </summary>
        internal static Bounds? BoxFor(Mesh mesh)
        {
            if (mesh == null) return null;
            Vector3[] v;
            int[] t;
            try { v = mesh.vertices; t = mesh.triangles; }
            catch (Exception) { return null; }
            if (v.Length < 3 || t.Length < 3) return null;
            var b = mesh.bounds;
            int axis = -1;
            for (int k = 0; k < 3; k++) if (b.size[k] <= 0.001f) axis = k;
            if (axis < 0) return null;
            int u = (axis + 1) % 3, w = (axis + 2) % 3;
            double rect = (double)b.size[u] * b.size[w];
            if (rect <= 1e-6) return null;
            // the area of the faces turned one way: each pair counted once
            double area = 0;
            var counted = new HashSet<string>();
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                var p0 = v[t[i]]; var p1 = v[t[i + 1]]; var p2 = v[t[i + 2]];
                var key = new[] { Key3(p0), Key3(p1), Key3(p2) };
                Array.Sort(key, StringComparer.Ordinal);
                if (!counted.Add(string.Join("|", key))) continue;
                area += Math.Abs(((double)(p1[u] - p0[u]) * (p2[w] - p0[w]) - (double)(p2[u] - p0[u]) * (p1[w] - p0[w])) * 0.5);
            }
            if (Math.Abs(area - rect) > rect * 0.01) return null;
            var size = b.size;
            size[axis] = BoxThickness;
            return new Bounds(b.center, size);
        }

        /// <summary>
        /// true for a flat mesh (under a millimeter thick on one of its own axes) that stands as a wall: its plane more
        /// than 60° from level in the world. A flat floor or a gentle slope is not one: a floor of one face, up, is normal
        /// </summary>
        internal static bool UprightFlat(Mesh mesh, Transform t)
        {
            if (mesh == null || t == null) return false;
            var b = mesh.bounds;
            int axis = -1;
            for (int k = 0; k < 3; k++) if (b.size[k] <= 0.001f) axis = k;
            if (axis < 0) return false;
            var n = Vector3.zero;
            n[axis] = 1f;
            // a normal through a scale: the inverse transpose, as Unity's own TransformDirection does not scale
            var w = t.localToWorldMatrix.inverse.transpose.MultiplyVector(n);
            if (w.sqrMagnitude < 1e-12f) return false;
            return Mathf.Abs(w.normalized.y) < 0.5f;
        }

        static string Key3(Vector3 p) => Q(p.x) + "," + Q(p.y) + "," + Q(p.z);
    }
}
