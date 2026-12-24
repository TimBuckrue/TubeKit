// A level's Unity terrains as plain meshes: chunks of 64 x 64 quads at the chosen Mesh Detail, heights from the
// heightmap, normals from the heights (across the edge into a neighbor terrain), UV0 in meters from the terrain's
// corner, UV1 0 to 1 over the whole terrain (Unity's own lightmap UV of a terrain, so the terrain's lightmap and its
// scale and offset fit every chunk), tangents along x, holes dropped, and each quad's surface from the layer painted
// most there. Vertices on an edge are made by the same arithmetic from the same sample, so chunks share them exactly.
// Neighbor terrains (same sample spacing, samples meeting along an edge) are joined first: each shared edge sample
// takes the mean of their heights, so no crack opens between them.
//
// Unity-free apart from its vector types and the TerrainData reads in Read, so the tests can feed it a heightmap.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class TerrainMesher
    {
        /// <summary>quads along a chunk's side</summary>
        internal const int ChunkQuads = 64;

        /// <summary>one terrain, read once for the export</summary>
        internal sealed class Source
        {
            internal Terrain Terrain;
            internal string Name;
            /// <summary>samples along a side, and the spacing of samples in meters along x and z</summary>
            internal int Res;
            internal Vector3 Size;
            /// <summary>the terrain's corner in the world (Unity draws it there, unturned and unscaled)</summary>
            internal Vector3 Position;
            /// <summary>heights in meters above Position.y, [z, x]</summary>
            internal float[,] H;
            /// <summary>false where a hole is, [z, x], Res - 1 on a side, or null for no holes</summary>
            internal bool[,] Solid;
            /// <summary>the layers' weights [z, x, layer], or null with no layers</summary>
            internal float[,,] Alpha;
            internal int AlphaW, AlphaH, Layers;
            /// <summary>1, 2, or 4: the sample step of the Mesh Detail</summary>
            internal int Step = 1;
            /// <summary>the game surface of each layer, or null for the level's default</summary>
            internal string[] LayerSurface = new string[0];
            /// <summary>the surface where no layer is painted (the terrain's own, or the level's)</summary>
            internal string DefaultSurface;
            /// <summary>Tint From Layers: each layer's color as a ratio to the first layer's (linear), or null for no tint</summary>
            internal Color[] LayerTint;

            internal float SpacingX => Size.x / (Res - 1);
            internal float SpacingZ => Size.z / (Res - 1);

            /// <summary>a sample's x or z in the terrain's own space, the same float for every chunk that asks</summary>
            internal float X(int i) => (float)((double)i * Size.x / (Res - 1));
            internal float Z(int j) => (float)((double)j * Size.z / (Res - 1));

            internal int Quads => (Res - 1) / Step;
            internal int ChunksPerSide => (Quads + ChunkQuads - 1) / ChunkQuads;
        }

        /// <summary>reads a terrain's heightmap, holes, and layer weights</summary>
        internal static Source Read(Terrain t, int step)
        {
            var d = t.terrainData;
            int res = d.heightmapResolution;
            var s = new Source { Terrain = t, Name = t.name, Res = res, Size = d.size, Position = t.GetPosition(), Step = step };
            var h = d.GetHeights(0, 0, res, res);
            s.H = new float[res, res];
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    s.H[z, x] = h[z, x] * d.size.y;
            int hr = d.holesResolution;
            if (hr == res - 1)
            {
                var solid = d.GetHoles(0, 0, hr, hr);
                bool any = false;
                foreach (var b in solid) if (!b) { any = true; break; }
                if (any) s.Solid = solid;
            }
            var layers = d.terrainLayers;
            s.Layers = layers != null ? layers.Length : 0;
            if (s.Layers > 0 && d.alphamapLayers == s.Layers)
            {
                s.AlphaW = d.alphamapWidth;
                s.AlphaH = d.alphamapHeight;
                s.Alpha = d.GetAlphamaps(0, 0, s.AlphaW, s.AlphaH);
            }
            return s;
        }

        /// <summary>a quad is dropped when at least half of the hole cells it covers are holes</summary>
        internal static bool IsHole(Source s, int i, int j)
        {
            if (s.Solid == null) return false;
            int holes = 0, n = s.Step * s.Step;
            for (int z = j; z < j + s.Step; z++)
                for (int x = i; x < i + s.Step; x++)
                    if (!s.Solid[z, x]) holes++;
            return holes * 2 >= n;
        }

        /// <summary>the triangles a terrain becomes at its Mesh Detail, holes left out</summary>
        internal static long Triangles(Source s)
        {
            long quads = 0;
            int q = s.Quads;
            for (int qz = 0; qz < q; qz++)
                for (int qx = 0; qx < q; qx++)
                    if (!IsHole(s, qx * s.Step, qz * s.Step)) quads++;
            return quads * 2;
        }

        /// <summary>the triangles of a terrain of this size at a step, with no holes</summary>
        internal static long Triangles(int res, int step)
        {
            long q = (res - 1) / step;
            return q * q * 2;
        }

        /// <summary>the layer painted most at a quad's middle, or -1</summary>
        internal static int Dominant(Source s, int i, int j)
        {
            if (s.Alpha == null || s.Layers == 0) return -1;
            float u = (i + s.Step * 0.5f) / (s.Res - 1), v = (j + s.Step * 0.5f) / (s.Res - 1);
            int ax = Mathf.Clamp((int)(u * s.AlphaW), 0, s.AlphaW - 1), az = Mathf.Clamp((int)(v * s.AlphaH), 0, s.AlphaH - 1);
            int best = -1;
            float w = 0f;
            for (int l = 0; l < s.Layers; l++)
                if (s.Alpha[az, ax, l] > w) { w = s.Alpha[az, ax, l]; best = l; }
            return best;
        }

        internal static string SurfaceAt(Source s, int i, int j)
        {
            int l = Dominant(s, i, j);
            string own = l >= 0 && l < s.LayerSurface.Length ? s.LayerSurface[l] : null;
            return own ?? s.DefaultSurface;
        }

        // ------------------------------------------------------------------------------------------ the tint
        /// <summary>
        /// Tint From Layers at a sample: the layers' weights there (read between the alphamap's texels, so the tint softens
        /// over about one of them) times each layer's ratio to the first layer, each channel at most 1. Where the first
        /// layer is painted alone it is white: the ground as without the tint
        /// </summary>
        internal static Color TintAt(Source s, int i, int j)
        {
            if (s.LayerTint == null || s.Alpha == null || s.Layers == 0) return Color.white;
            float fx = (float)i / (s.Res - 1) * s.AlphaW - 0.5f, fz = (float)j / (s.Res - 1) * s.AlphaH - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, s.AlphaW - 1), z0 = Mathf.Clamp(Mathf.FloorToInt(fz), 0, s.AlphaH - 1);
            int x1 = Mathf.Min(x0 + 1, s.AlphaW - 1), z1 = Mathf.Min(z0 + 1, s.AlphaH - 1);
            float tx = Mathf.Clamp01(fx - x0), tz = Mathf.Clamp01(fz - z0);
            float r = 0f, g = 0f, b = 0f, sum = 0f;
            for (int l = 0; l < s.Layers && l < s.LayerTint.Length; l++)
            {
                float w = Mathf.Lerp(Mathf.Lerp(s.Alpha[z0, x0, l], s.Alpha[z0, x1, l], tx), Mathf.Lerp(s.Alpha[z1, x0, l], s.Alpha[z1, x1, l], tx), tz);
                if (w <= 0f) continue;
                var t = s.LayerTint[l];
                r += w * t.r; g += w * t.g; b += w * t.b; sum += w;
            }
            if (sum <= 1e-6f) return Color.white;
            return new Color(Mathf.Clamp01(r / sum), Mathf.Clamp01(g / sum), Mathf.Clamp01(b / sum), 1f);
        }

        // ------------------------------------------------------------------------------------------ neighbors
        /// <summary>a pair of terrains that touch along an edge, and how far apart their heights were there</summary>
        internal sealed class Seam
        {
            internal Source A, B;
            internal float Apart;
            internal bool SameGrid;
        }

        static long Key(double x, double z) => (long)Math.Round(x * 1000.0) * 1000003L + (long)Math.Round(z * 1000.0);

        /// <summary>
        /// Joins neighbor terrains: every edge sample that lies on another terrain's edge sample (within 1 mm) takes the
        /// mean of their heights in the world. Returns the touching pairs with the largest gap seen. A pair whose
        /// sample spacing or Mesh Detail differ is returned with SameGrid false: their edges cannot share vertices.
        /// </summary>
        internal static List<Seam> Join(IList<Source> all)
        {
            var at = new Dictionary<long, List<(Source s, int i, int j)>>();
            foreach (var s in all)
            {
                int r = s.Res;
                for (int k = 0; k < r; k++)
                {
                    foreach (var (i, j) in new[] { (k, 0), (k, r - 1), (0, k), (r - 1, k) })
                    {
                        long key = Key(s.Position.x + (double)s.X(i), s.Position.z + (double)s.Z(j));
                        if (!at.TryGetValue(key, out var list)) at[key] = list = new List<(Source, int, int)>();
                        bool have = false;
                        foreach (var e in list) if (e.s == s && e.i == i && e.j == j) { have = true; break; }
                        if (!have) list.Add((s, i, j));
                    }
                }
            }
            var seams = new Dictionary<(Source, Source), Seam>();
            foreach (var list in at.Values)
            {
                if (list.Count < 2) continue;
                double sum = 0;
                float lo = float.MaxValue, hi = float.MinValue;
                foreach (var e in list)
                {
                    float w = e.s.Position.y + e.s.H[e.j, e.i];
                    sum += w;
                    lo = Math.Min(lo, w);
                    hi = Math.Max(hi, w);
                }
                float mean = (float)(sum / list.Count);
                foreach (var e in list) e.s.H[e.j, e.i] = mean - e.s.Position.y;
                for (int a = 0; a < list.Count; a++)
                    for (int b = a + 1; b < list.Count; b++)
                    {
                        var p = list[a].s;
                        var q = list[b].s;
                        if (p == q) continue;
                        var k = string.CompareOrdinal(p.Name, q.Name) <= 0 ? (p, q) : (q, p);
                        if (!seams.TryGetValue(k, out var seam))
                            seams[k] = seam = new Seam
                            {
                                A = k.Item1, B = k.Item2,
                                SameGrid = Mathf.Abs(p.SpacingX - q.SpacingX) < 1e-4f && Mathf.Abs(p.SpacingZ - q.SpacingZ) < 1e-4f && p.Step == q.Step,
                            };
                        seam.Apart = Math.Max(seam.Apart, hi - lo);
                    }
            }
            // a pair whose edges overlap but whose samples meet only now and then: one sample in common is enough to
            // count them as neighbors, and SameGrid says whether the rest of the edge meets too
            return new List<Seam>(seams.Values);
        }

        /// <summary>the height in the world at a sample of s, reaching into a neighbor when the sample is past s's edge</summary>
        static bool WorldHeight(Source s, int i, int j, IList<Source> all, out float y)
        {
            if (i >= 0 && j >= 0 && i < s.Res && j < s.Res) { y = s.Position.y + s.H[j, i]; return true; }
            double wx = s.Position.x + (double)i * s.Size.x / (s.Res - 1), wz = s.Position.z + (double)j * s.Size.z / (s.Res - 1);
            foreach (var o in all)
            {
                if (o == s) continue;
                double fi = (wx - o.Position.x) / o.SpacingX, fj = (wz - o.Position.z) / o.SpacingZ;
                int ni = (int)Math.Round(fi), nj = (int)Math.Round(fj);
                if (Math.Abs(fi - ni) > 1e-3 || Math.Abs(fj - nj) > 1e-3) continue;
                if (ni < 0 || nj < 0 || ni >= o.Res || nj >= o.Res) continue;
                y = o.Position.y + o.H[nj, ni];
                return true;
            }
            y = 0f;
            return false;
        }

        /// <summary>the normal at a sample, from the heights one step away on each side (one side at an open edge)</summary>
        internal static Vector3 Normal(Source s, int i, int j, IList<Source> all)
        {
            int st = s.Step;
            float c = s.Position.y + s.H[j, i];
            bool l = WorldHeight(s, i - st, j, all, out float hl), r = WorldHeight(s, i + st, j, all, out float hr);
            bool d = WorldHeight(s, i, j - st, all, out float hd), u = WorldHeight(s, i, j + st, all, out float hu);
            float dx = st * s.SpacingX, dz = st * s.SpacingZ;
            float gx = l && r ? (hr - hl) / (2f * dx) : r ? (hr - c) / dx : l ? (c - hl) / dx : 0f;
            float gz = d && u ? (hu - hd) / (2f * dz) : u ? (hu - c) / dz : d ? (c - hd) / dz : 0f;
            return new Vector3(-gx, 1f, -gz).normalized;
        }

        // ------------------------------------------------------------------------------------------ chunks
        /// <summary>one chunk: its mesh's arrays and its triangles by surface</summary>
        internal sealed class Chunk
        {
            internal int Cx, Cz;
            internal Vector3[] Positions, Normals;
            internal Vector4[] Tangents;
            internal Vector2[] Uv0, Uv1;
            /// <summary>Tint From Layers' vertex colors, or null</summary>
            internal Color[] Colors;
            internal readonly List<int> Triangles = new List<int>();
            /// <summary>the triangles of each surface (a null surface is the game's default), in the order first met</summary>
            internal readonly List<KeyValuePair<string, List<int>>> BySurface = new List<KeyValuePair<string, List<int>>>();
        }

        /// <summary>the chunks of a terrain, in its own space (its corner at 0), empty ones (all holes) left out</summary>
        internal static List<Chunk> Chunks(Source s, IList<Source> all)
        {
            var list = new List<Chunk>();
            int q = s.Quads, n = s.ChunksPerSide, st = s.Step;
            float inv = 1f / (s.Res - 1);
            for (int cz = 0; cz < n; cz++)
                for (int cx = 0; cx < n; cx++)
                {
                    int qx0 = cx * ChunkQuads, qz0 = cz * ChunkQuads;
                    int qw = Math.Min(ChunkQuads, q - qx0), qh = Math.Min(ChunkQuads, q - qz0);
                    int vw = qw + 1, vh = qh + 1, count = vw * vh;
                    var c = new Chunk
                    {
                        Cx = cx, Cz = cz,
                        Positions = new Vector3[count], Normals = new Vector3[count], Tangents = new Vector4[count],
                        Uv0 = new Vector2[count], Uv1 = new Vector2[count],
                        Colors = s.LayerTint != null ? new Color[count] : null,
                    };
                    for (int vz = 0; vz < vh; vz++)
                        for (int vx = 0; vx < vw; vx++)
                        {
                            int i = (qx0 + vx) * st, j = (qz0 + vz) * st;
                            int k = vz * vw + vx;
                            float x = s.X(i), z = s.Z(j);
                            c.Positions[k] = new Vector3(x, s.H[j, i], z);
                            var nrm = Normal(s, i, j, all);
                            c.Normals[k] = nrm;
                            var t = (Vector3.right - nrm * nrm.x).normalized;
                            c.Tangents[k] = new Vector4(t.x, t.y, t.z, -1f);
                            c.Uv0[k] = new Vector2(x, z);
                            c.Uv1[k] = new Vector2(i * inv, j * inv);
                            if (c.Colors != null) c.Colors[k] = TintAt(s, i, j);
                        }
                    var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
                    List<int> noSurface = null;
                    for (int qz = 0; qz < qh; qz++)
                        for (int qx = 0; qx < qw; qx++)
                        {
                            int i = (qx0 + qx) * st, j = (qz0 + qz) * st;
                            if (IsHole(s, i, j)) continue;
                            int v00 = qz * vw + qx, v10 = v00 + 1, v01 = v00 + vw, v11 = v01 + 1;
                            var tris = new[] { v00, v01, v11, v00, v11, v10 };
                            c.Triangles.AddRange(tris);
                            string surface = SurfaceAt(s, i, j);
                            List<int> g;
                            if (surface == null) g = noSurface ?? (noSurface = Group(c, null));
                            else if (!groups.TryGetValue(surface, out g)) groups[surface] = g = Group(c, surface);
                            g.AddRange(tris);
                        }
                    if (c.Triangles.Count > 0) list.Add(c);
                }
            return list;
        }

        static List<int> Group(Chunk c, string surface)
        {
            var g = new List<int>();
            c.BySurface.Add(new KeyValuePair<string, List<int>>(surface, g));
            return g;
        }

        /// <summary>a Unity mesh of a chunk's arrays, with the given triangles (all of them when null)</summary>
        internal static Mesh ToMesh(Chunk c, string name, List<int> triangles, bool full)
        {
            var m = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            if (c.Positions.Length > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(c.Positions);
            if (full)
            {
                m.SetNormals(c.Normals);
                m.SetTangents(c.Tangents);
                m.SetUVs(0, c.Uv0);
                m.SetUVs(1, c.Uv1);
                if (c.Colors != null) m.SetColors(c.Colors);
            }
            m.SetTriangles(triangles ?? c.Triangles, 0, true);
            return m;
        }
    }
}
