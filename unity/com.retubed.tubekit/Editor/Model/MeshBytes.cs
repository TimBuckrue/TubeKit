// TubeKit's mesh blob as plain arrays (docs\ITEM_PACKAGE.md, "A mesh"). Unity-free: tests\unity\ compiles it on plain
// .NET and compares its bytes with python\tubekit_py\unity\meshes.py's pack, which the converter writes with. Keep the
// two in step: the same sections in the same order, the same quantization (Python's round, half to even), the same
// 4-byte padding, and the same bounds (the positions' minimum and maximum, rounded to 6 decimals).
using System;
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>A mesh as arrays. Optional parts are null. Each submesh is a flat list of triangle indices.</summary>
    internal sealed class MeshArrays
    {
        internal string Name = "Mesh";
        /// <summary>x, y, z per vertex</summary>
        internal float[] Positions;
        /// <summary>x, y, z per vertex</summary>
        internal float[] Normals;
        /// <summary>x, y, z, w per vertex</summary>
        internal float[] Tangents;
        /// <summary>u, v per vertex</summary>
        internal float[] Uv0, Uv1;
        /// <summary>r, g, b, a per vertex, 0 to 1</summary>
        internal float[] Colors;
        internal readonly List<int[]> Submeshes = new List<int[]>();
        /// <summary>flag 64: the reader computes the tangents</summary>
        internal bool ComputeTangents;

        internal int VertexCount => Positions == null ? 0 : Positions.Length / 3;
    }

    internal static class MeshBytes
    {
        /// <summary>
        /// The blob, and its layout's V, I, Flags, Sub, Bounds, and Name. Null, with why, for a mesh the format cannot
        /// hold. A part whose length does not fit the vertex count is left out, as the converter does.
        /// </summary>
        internal static byte[] Pack(MeshArrays m, PkgMesh layout, out string why)
        {
            why = null;
            if (m == null || m.Positions == null || m.Positions.Length < 3) { why = "it has no vertices"; return null; }
            if (m.Positions.Length % 3 != 0) { why = "its positions are not whole vertices"; return null; }
            int v = m.VertexCount;
            foreach (var x in m.Positions)
                if (float.IsNaN(x) || float.IsInfinity(x)) { why = "a vertex position is not a finite number"; return null; }
            if (m.Submeshes.Count == 0) { why = "it has no triangles"; return null; }
            long total = 0;
            for (int s = 0; s < m.Submeshes.Count; s++)
            {
                var idx = m.Submeshes[s];
                if (idx == null || idx.Length == 0) { why = "submesh " + s + " has no triangles"; return null; }
                if (idx.Length % 3 != 0) { why = "submesh " + s + " is not whole triangles"; return null; }
                foreach (int i in idx)
                    if (i < 0 || i >= v) { why = "submesh " + s + " has the index " + i + ", not below its " + v + " vertices"; return null; }
                total += idx.Length;
            }
            if (total > int.MaxValue / 4) { why = "it has too many indices"; return null; }

            int flags = 0;
            bool nrm = m.Normals != null && m.Normals.Length == 3 * v;
            bool tan = m.Tangents != null && m.Tangents.Length == 4 * v;
            bool uv0 = m.Uv0 != null && m.Uv0.Length == 2 * v;
            bool uv1 = m.Uv1 != null && m.Uv1.Length == 2 * v;
            bool col = m.Colors != null && m.Colors.Length == 4 * v;
            if (nrm) flags |= ImportFiles.F_NORMALS;
            if (tan) flags |= ImportFiles.F_TANGENTS;
            if (uv0) flags |= ImportFiles.F_UV0;
            if (uv1) flags |= ImportFiles.F_UV1;
            if (col) flags |= ImportFiles.F_COLOR;
            if (m.ComputeTangents) flags |= ImportFiles.F_RECALC_TAN;
            bool big = v > 65535;
            if (big) flags |= ImportFiles.F_IDX32;

            var sec = ImportFiles.Sections(v, flags, (int)total);
            long len = sec.Indices + total * (big ? 4 : 2);
            len += (4 - len % 4) % 4;
            if (len > int.MaxValue) { why = "it is too large"; return null; }
            var b = new byte[len];
            for (int k = 0; k < m.Positions.Length; k++) PutFloat(b, 4 * k, m.Positions[k]);
            if (nrm)
                for (int k = 0; k < v; k++)
                {
                    int o = sec.Normals + 4 * k;
                    b[o] = Snorm8(m.Normals[3 * k]);
                    b[o + 1] = Snorm8(m.Normals[3 * k + 1]);
                    b[o + 2] = Snorm8(m.Normals[3 * k + 2]);
                    b[o + 3] = 0;
                }
            if (tan)
                for (int k = 0; k < v; k++)
                {
                    int o = sec.Tangents + 4 * k;
                    b[o] = Snorm8(m.Tangents[4 * k]);
                    b[o + 1] = Snorm8(m.Tangents[4 * k + 1]);
                    b[o + 2] = Snorm8(m.Tangents[4 * k + 2]);
                    b[o + 3] = Snorm8(m.Tangents[4 * k + 3] >= 0f ? 1f : -1f);
                }
            if (uv0) for (int k = 0; k < 2 * v; k++) PutFloat(b, sec.Uv0 + 4 * k, m.Uv0[k]);
            if (uv1) for (int k = 0; k < 2 * v; k++) PutFloat(b, sec.Uv1 + 4 * k, m.Uv1[k]);
            if (col) for (int k = 0; k < 4 * v; k++) b[sec.Colors + k] = Unorm8(m.Colors[k]);

            if (layout != null)
            {
                layout.Sub.Clear();
                layout.Name = string.IsNullOrEmpty(m.Name) ? "Mesh" : m.Name;
                layout.V = v;
                layout.I = (int)total;
                layout.Flags = flags;
            }
            int at = 0, io = sec.Indices;
            foreach (var idx in m.Submeshes)
            {
                layout?.Sub.Add(new[] { at, idx.Length });
                foreach (int i in idx)
                {
                    if (big) { PutU32(b, io, (uint)i); io += 4; }
                    else { b[io] = (byte)i; b[io + 1] = (byte)(i >> 8); io += 2; }
                }
                at += idx.Length;
            }
            if (layout != null) layout.Bounds = Bounds(m.Positions);
            return b;
        }

        /// <summary>
        /// The arrays of one mesh of meshes.bin, checked as the game checks it (ImportFiles.CheckMesh). Normals and
        /// tangents come back as the game reads them (each byte over 127, a tangent's w as 1 or -1), colors as bytes
        /// over 255. Null, with why, when the bytes are damaged.
        /// </summary>
        internal static MeshArrays Unpack(byte[] meshesBin, PkgMesh layout, out string why)
        {
            why = null;
            if (layout == null) { why = "no layout was given"; return null; }
            if (meshesBin == null) { why = "there is no mesh data"; return null; }
            if (layout.Off < 0 || layout.Len < 0 || layout.Off + layout.Len > meshesBin.Length)
            { why = "its data reaches past the end of meshes.bin"; return null; }
            var subs = layout.Sub.ToArray();
            if (!ImportFiles.CheckMesh(meshesBin, (int)layout.Off, (int)layout.Len, layout.V, layout.I, layout.Flags, subs, out var s, out why))
            {
                why = Lower(why);
                return null;
            }
            int v = layout.V, off = (int)layout.Off;
            var m = new MeshArrays { Name = layout.Name ?? "Mesh", ComputeTangents = (layout.Flags & ImportFiles.F_RECALC_TAN) != 0 };
            m.Positions = new float[3 * v];
            for (int k = 0; k < 3 * v; k++) m.Positions[k] = GetFloat(meshesBin, off + 4 * k);
            if (s.Normals >= 0)
            {
                m.Normals = new float[3 * v];
                for (int k = 0; k < v; k++)
                    for (int c = 0; c < 3; c++) m.Normals[3 * k + c] = (sbyte)meshesBin[off + s.Normals + 4 * k + c] / 127f;
            }
            if (s.Tangents >= 0)
            {
                m.Tangents = new float[4 * v];
                for (int k = 0; k < v; k++)
                {
                    int o = off + s.Tangents + 4 * k;
                    for (int c = 0; c < 3; c++) m.Tangents[4 * k + c] = (sbyte)meshesBin[o + c] / 127f;
                    m.Tangents[4 * k + 3] = (sbyte)meshesBin[o + 3] < 0 ? -1f : 1f;
                }
            }
            if (s.Uv0 >= 0)
            {
                m.Uv0 = new float[2 * v];
                for (int k = 0; k < 2 * v; k++) m.Uv0[k] = GetFloat(meshesBin, off + s.Uv0 + 4 * k);
            }
            if (s.Uv1 >= 0)
            {
                m.Uv1 = new float[2 * v];
                for (int k = 0; k < 2 * v; k++) m.Uv1[k] = GetFloat(meshesBin, off + s.Uv1 + 4 * k);
            }
            if (s.Colors >= 0)
            {
                m.Colors = new float[4 * v];
                for (int k = 0; k < 4 * v; k++) m.Colors[k] = meshesBin[off + s.Colors + k] / 255f;
            }
            bool big = (layout.Flags & ImportFiles.F_IDX32) != 0;
            int io = off + s.Indices;
            foreach (var sm in subs)
            {
                var idx = new int[sm[1]];
                for (int k = 0; k < idx.Length; k++)
                {
                    int at = io + (sm[0] + k) * (big ? 4 : 2);
                    idx[k] = big ? (int)GetU32(meshesBin, at) : meshesBin[at] | meshesBin[at + 1] << 8;
                }
                m.Submeshes.Add(idx);
            }
            return m;
        }

        /// <summary>the positions' minimum and maximum, each rounded to 6 decimals as the converter's r6</summary>
        internal static float[] Bounds(float[] pos)
        {
            var r = new float[6];
            if (pos == null || pos.Length < 3) return r;
            double[] lo = { pos[0], pos[1], pos[2] }, hi = { pos[0], pos[1], pos[2] };
            for (int k = 3; k + 2 < pos.Length; k += 3)
                for (int c = 0; c < 3; c++)
                {
                    double x = pos[k + c];
                    if (x < lo[c]) lo[c] = x;
                    if (x > hi[c]) hi[c] = x;
                }
            for (int c = 0; c < 3; c++)
            {
                r[c] = (float)Math.Round(lo[c], 6, MidpointRounding.ToEven);
                r[c + 3] = (float)Math.Round(hi[c], 6, MidpointRounding.ToEven);
            }
            return r;
        }

        /// <summary>Python's int(round(x * 127.0)) clamped to -127..127, as a signed byte</summary>
        internal static byte Snorm8(float x)
        {
            double q = Math.Round(x * 127.0, MidpointRounding.ToEven);
            if (double.IsNaN(q)) q = 0;
            if (q > 127) q = 127;
            if (q < -127) q = -127;
            return unchecked((byte)(sbyte)q);
        }

        /// <summary>Python's max(0, min(255, int(round(c * 255))))</summary>
        internal static byte Unorm8(float c)
        {
            double q = Math.Round(c * 255.0, MidpointRounding.ToEven);
            if (double.IsNaN(q) || q < 0) q = 0;
            if (q > 255) q = 255;
            return (byte)q;
        }

        static string Lower(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            s = s.TrimEnd('.');
            return char.ToLowerInvariant(s[0]) + s.Substring(1);
        }

        static void PutFloat(byte[] b, int o, float f) => PutU32(b, o, (uint)BitConverter.SingleToInt32Bits(f));

        static float GetFloat(byte[] b, int o) => BitConverter.Int32BitsToSingle((int)GetU32(b, o));

        static void PutU32(byte[] b, int o, uint x)
        {
            b[o] = (byte)x;
            b[o + 1] = (byte)(x >> 8);
            b[o + 2] = (byte)(x >> 16);
            b[o + 3] = (byte)(x >> 24);
        }

        static uint GetU32(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
    }
}
