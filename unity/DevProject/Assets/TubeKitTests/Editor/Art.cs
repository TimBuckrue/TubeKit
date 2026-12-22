// Generated art for the tests and the test mods: procedural meshes, textures, and sounds, saved as assets and imported
// with the importer settings an author would use. Nothing here comes from a file someone else made.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    /// <summary>Builds a mesh from lathes and boxes, with up to several submeshes.</summary>
    internal sealed class MeshMaker
    {
        readonly List<Vector3> pos = new List<Vector3>();
        readonly List<Vector3> nrm = new List<Vector3>();
        readonly List<Vector2> uv0 = new List<Vector2>();
        readonly List<Vector2> uv1 = new List<Vector2>();
        readonly List<Color32> col = new List<Color32>();
        readonly List<List<int>> subs = new List<List<int>>();
        int faceCount;

        internal MeshMaker(int submeshes)
        {
            for (int i = 0; i < submeshes; i++) subs.Add(new List<int>());
        }

        int Vert(Vector3 p, Vector3 n, Vector2 uv, Vector2 uvB, Color32 c)
        {
            pos.Add(p); nrm.Add(n); uv0.Add(uv); uv1.Add(uvB); col.Add(c);
            return pos.Count - 1;
        }

        /// <summary>
        /// A surface of revolution about y: profile points are (radius, height), from bottom to top. rot and offset
        /// place it in the mesh.
        /// </summary>
        internal void Lathe(Vector2[] profile, int segments, int sub, Quaternion rot, Vector3 offset, Color32 color)
        {
            int p = profile.Length;
            var along = new float[p];
            for (int i = 1; i < p; i++) along[i] = along[i - 1] + Vector2.Distance(profile[i - 1], profile[i]);
            float total = Mathf.Max(1e-6f, along[p - 1]);
            int start = pos.Count;
            for (int i = 0; i < p; i++)
            {
                Vector2 a = profile[Mathf.Max(0, i - 1)], b = profile[Mathf.Min(p - 1, i + 1)];
                Vector2 t = (b - a).normalized;
                Vector2 n2 = new Vector2(t.y, -t.x);          // outward for a profile that goes up the outside
                for (int j = 0; j <= segments; j++)
                {
                    float ang = 2f * Mathf.PI * j / segments;
                    float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                    var v = new Vector3(profile[i].x * c, profile[i].y, profile[i].x * s);
                    var n = new Vector3(n2.x * c, n2.y, n2.x * s).normalized;
                    var uv = new Vector2((float)j / segments, along[i] / total);
                    Vert(rot * v + offset, rot * n, uv, uv * 0.5f, color);
                }
            }
            int row = segments + 1;
            for (int i = 0; i < p - 1; i++)
                for (int j = 0; j < segments; j++)
                {
                    int a = start + i * row + j, b = start + (i + 1) * row + j, c = b + 1, d = a + 1;
                    subs[sub].AddRange(new[] { a, b, c, a, c, d });
                }
        }

        /// <summary>A box from min to max, each face with its own vertices.</summary>
        internal void Box(Vector3 min, Vector3 max, int sub, Color32 color)
        {
            Vector3 ctr = (min + max) * 0.5f, h = (max - min) * 0.5f;
            var normals = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            foreach (var n in normals)
            {
                Vector3 up = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
                Vector3 r = Vector3.Cross(n, up);
                float hn = Mathf.Abs(Vector3.Dot(h, n)), hr = Mathf.Abs(Vector3.Dot(h, r)), hu = Mathf.Abs(Vector3.Dot(h, up));
                Vector3 c = ctr + n * hn;
                int k = faceCount++ % 6;
                var cell = new Vector2((k % 3) / 3f, (k / 3) / 2f);
                Vector2 Cell(float u, float v) => cell + new Vector2(u / 3f, v / 2f);
                int i0 = Vert(c - r * hr - up * hu, n, new Vector2(0, 0), Cell(0, 0), color);
                int i1 = Vert(c - r * hr + up * hu, n, new Vector2(0, 1), Cell(0, 1), color);
                int i2 = Vert(c + r * hr + up * hu, n, new Vector2(1, 1), Cell(1, 1), color);
                int i3 = Vert(c + r * hr - up * hu, n, new Vector2(1, 0), Cell(1, 0), color);
                subs[sub].AddRange(new[] { i0, i1, i2, i0, i2, i3 });
            }
        }

        /// <summary>A grid of n x n vertices on the xz plane, with a gentle wave.</summary>
        internal void Grid(int n, float size, int sub)
        {
            int start = pos.Count;
            for (int z = 0; z < n; z++)
                for (int x = 0; x < n; x++)
                {
                    float u = (float)x / (n - 1), v = (float)z / (n - 1);
                    float y = 0.01f * Mathf.Sin(u * 12f) * Mathf.Cos(v * 9f);
                    Vert(new Vector3((u - 0.5f) * size, y, (v - 0.5f) * size), Vector3.up, new Vector2(u, v), new Vector2(v, u), new Color32(255, 255, 255, 255));
                }
            for (int z = 0; z < n - 1; z++)
                for (int x = 0; x < n - 1; x++)
                {
                    int a = start + z * n + x, b = a + n, c = b + 1, d = a + 1;
                    subs[sub].AddRange(new[] { a, b, c, a, c, d });
                }
        }

        internal Mesh Make(string name, bool tangents, bool colors, bool secondUv, bool recalcNormals = false)
        {
            var m = new Mesh { name = name };
            m.indexFormat = pos.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            m.SetVertices(pos);
            m.SetNormals(nrm);
            m.SetUVs(0, uv0);
            if (secondUv) m.SetUVs(1, uv1);
            if (colors) m.SetColors(col);
            m.subMeshCount = subs.Count;
            for (int i = 0; i < subs.Count; i++) m.SetTriangles(subs[i], i, false);
            if (recalcNormals) m.RecalculateNormals();
            m.RecalculateBounds();
            if (tangents) m.RecalculateTangents();
            return m;
        }
    }

    internal enum TexUse { Color, Normal, Linear, Icon }

    /// <summary>The generated art, as assets.</summary>
    internal sealed class ArtSet
    {
        internal string Folder;
        // meshes
        internal Mesh CanteenBody;      // two submeshes (canvas, steel neck), normals, uv0, tangents
        internal Mesh CanteenCap;       // no tangents
        internal Mesh RailCover;        // a clamp that fits a Picatinny rail: 21.2 mm across the top
        internal Mesh Riser;
        internal Mesh LightBody;        // lathe along z
        internal Mesh LightLens;
        internal Mesh Crate;            // vertex colors and a second UV set
        internal Mesh Big;              // above 65,536 vertices: 32-bit indices
        // textures
        internal Texture2D CanvasColor;     // 256 x 256 with alpha
        internal Texture2D CanvasNormal;    // 256 x 256, imported as a normal map, made from a height field
        internal Texture2D SteelMetal;      // 128 x 64: metal in red, smoothness in alpha (linear)
        internal Texture2D SteelOcclusion;  // 128 x 64 (linear)
        internal Texture2D Emission;        // 100 x 60: not a multiple of 4, not square
        internal Texture2D CrateColor;      // 100 x 60
        internal Texture2D NormalQuads;     // 64 x 64: flat, +x slope, +y slope, -x slope (see Art.QuadNormals)
        internal Texture2D MetalUniform;    // 32 x 32: metal 200, smoothness 64 (linear)
        internal Texture2D OcclusionUniform;// 32 x 32: 128 (linear)
        internal Texture2D Icon;            // 1024 x 512, readable
        // sounds
        internal AudioClip Click;
        internal AudioClip Thud;

        internal IEnumerable<Mesh> Meshes()
        {
            return new[] { CanteenBody, CanteenCap, RailCover, Riser, LightBody, LightLens, Crate, Big };
        }
    }

    internal static class Art
    {
        internal const string TestFolder = "Assets/_TkArt";
        internal const float RailTop = 0.0212f;    // a Picatinny rail's width across the top

        static readonly Dictionary<string, ArtSet> made = new Dictionary<string, ArtSet>();

        /// <summary>The art the tests share, made once.</summary>
        internal static ArtSet Shared => Make(TestFolder);

        /// <summary>The art in folder: made when missing, loaded when there.</summary>
        internal static ArtSet Make(string folder)
        {
            if (made.TryGetValue(folder, out var cached) && cached.CanteenBody && cached.Click && cached.Icon) return cached;
            Files.EnsureAssetFolder(folder);
            var a = new ArtSet { Folder = folder };
            a.CanteenBody = SaveMesh(folder, "CanteenBody", MakeCanteenBody);
            a.CanteenCap = SaveMesh(folder, "CanteenCap", MakeCanteenCap);
            a.RailCover = SaveMesh(folder, "RailCover", MakeRailCover);
            a.Riser = SaveMesh(folder, "Riser", MakeRiser);
            a.LightBody = SaveMesh(folder, "LightBody", MakeLightBody);
            a.LightLens = SaveMesh(folder, "LightLens", MakeLightLens);
            a.Crate = SaveMesh(folder, "Crate", MakeCrate);
            a.Big = SaveMesh(folder, "BigGrid", MakeBig);

            a.CanvasColor = SaveTexture(folder, "canvas", 256, 256, CanvasColorPixels, TexUse.Color);
            a.CanvasNormal = SaveTexture(folder, "canvas_n", 256, 256, (w, h) => NormalFromHeight(w, h, CanvasHeight, 6f), TexUse.Normal);
            a.SteelMetal = SaveTexture(folder, "steel_ms", 128, 64, SteelMetalPixels, TexUse.Linear);
            a.SteelOcclusion = SaveTexture(folder, "steel_ao", 128, 64, OcclusionPixels, TexUse.Linear);
            a.Emission = SaveTexture(folder, "glow_e", 100, 60, EmissionPixels, TexUse.Color);
            a.CrateColor = SaveTexture(folder, "crate", 100, 60, CratePixels, TexUse.Color);
            a.NormalQuads = SaveTexture(folder, "quads_n", 64, 64, QuadNormals, TexUse.Normal);
            a.MetalUniform = SaveTexture(folder, "uniform_ms", 32, 32, (w, h) => Fill(w, h, new Color32(200, 0, 0, 64)), TexUse.Linear);
            a.OcclusionUniform = SaveTexture(folder, "uniform_ao", 32, 32, (w, h) => Fill(w, h, new Color32(128, 128, 128, 255)), TexUse.Linear);
            a.Icon = SaveTexture(folder, "icon", 1024, 512, IconPixels, TexUse.Icon);

            a.Click = SaveWav(folder, "click", ClickSamples(), 44100);
            a.Thud = SaveWav(folder, "thud", ThudSamples(), 44100);
            made[folder] = a;
            return a;
        }

        // ---------------------------------------------------------------------------------------------- meshes
        internal static Mesh MakeCanteenBody()
        {
            var mm = new MeshMaker(2);
            var body = new[]
            {
                new Vector2(0f, 0f), new Vector2(0.040f, 0f), new Vector2(0.048f, 0.006f), new Vector2(0.050f, 0.02f),
                new Vector2(0.050f, 0.16f), new Vector2(0.046f, 0.178f), new Vector2(0.032f, 0.19f), new Vector2(0.014f, 0.195f),
            };
            var neck = new[]
            {
                new Vector2(0.0135f, 0.19f), new Vector2(0.014f, 0.195f), new Vector2(0.014f, 0.214f), new Vector2(0.010f, 0.216f), new Vector2(0f, 0.216f),
            };
            mm.Lathe(body, 32, 0, Quaternion.identity, Vector3.zero, new Color32(255, 255, 255, 255));
            mm.Lathe(neck, 24, 1, Quaternion.identity, Vector3.zero, new Color32(255, 255, 255, 255));
            return mm.Make("CanteenBody", true, false, false);
        }

        internal static Mesh MakeCanteenCap()
        {
            var mm = new MeshMaker(1);
            mm.Lathe(new[] { new Vector2(0f, 0f), new Vector2(0.017f, 0f), new Vector2(0.017f, 0.015f), new Vector2(0.013f, 0.02f), new Vector2(0f, 0.02f) },
                     24, 0, Quaternion.identity, Vector3.zero, new Color32(255, 255, 255, 255));
            return mm.Make("CanteenCap", false, false, false);
        }

        /// <summary>A clamp over the rail: a top plate and two lips 21.2 mm apart, extruded along z.</summary>
        static void Clamp(MeshMaker mm, float halfLength, int sub)
        {
            float inner = RailTop * 0.5f, outer = inner + 0.002f;
            var c = new Color32(255, 255, 255, 255);
            mm.Box(new Vector3(-outer, 0f, -halfLength), new Vector3(outer, 0.004f, halfLength), sub, c);
            mm.Box(new Vector3(-outer, -0.004f, -halfLength), new Vector3(-inner, 0f, halfLength), sub, c);
            mm.Box(new Vector3(inner, -0.004f, -halfLength), new Vector3(outer, 0f, halfLength), sub, c);
        }

        internal static Mesh MakeRailCover()
        {
            var mm = new MeshMaker(1);
            Clamp(mm, 0.04f, 0);
            return mm.Make("RailCover", true, false, false);
        }

        internal static Mesh MakeRiser()
        {
            var mm = new MeshMaker(1);
            Clamp(mm, 0.03f, 0);
            float inner = RailTop * 0.5f;
            var c = new Color32(255, 255, 255, 255);
            mm.Box(new Vector3(-inner, 0.004f, -0.03f), new Vector3(inner, 0.02f, 0.03f), 0, c);
            for (int k = 0; k < 6; k++)
            {
                float z0 = -0.027f + k * 0.0095f;
                mm.Box(new Vector3(-inner, 0.02f, z0), new Vector3(inner, 0.023f, z0 + 0.0052f), 0, c);
            }
            return mm.Make("Riser", true, false, false);
        }

        internal static Mesh MakeLightBody()
        {
            var mm = new MeshMaker(1);
            var profile = new[]
            {
                new Vector2(0f, -0.05f), new Vector2(0.012f, -0.05f), new Vector2(0.013f, -0.046f), new Vector2(0.013f, 0.028f),
                new Vector2(0.016f, 0.036f), new Vector2(0.016f, 0.05f), new Vector2(0f, 0.05f),
            };
            mm.Lathe(profile, 24, 0, Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0.016f, 0f), new Color32(255, 255, 255, 255));
            return mm.Make("LightBody", true, false, false);
        }

        internal static Mesh MakeLightLens()
        {
            var mm = new MeshMaker(1);
            mm.Lathe(new[] { new Vector2(0f, -0.001f), new Vector2(0.0135f, -0.001f), new Vector2(0.0135f, 0.001f), new Vector2(0f, 0.001f) },
                     24, 0, Quaternion.Euler(90f, 0f, 0f), Vector3.zero, new Color32(255, 255, 255, 255));
            return mm.Make("LightLens", false, false, false);
        }

        internal static Mesh MakeCrate()
        {
            var mm = new MeshMaker(1);
            var wood = new Color32(176, 132, 84, 255);
            var dark = new Color32(120, 86, 52, 255);
            mm.Box(new Vector3(-0.2f, 0f, -0.15f), new Vector3(0.2f, 0.3f, 0.15f), 0, wood);
            mm.Box(new Vector3(-0.21f, 0.02f, -0.16f), new Vector3(0.21f, 0.06f, 0.16f), 0, dark);
            mm.Box(new Vector3(-0.21f, 0.24f, -0.16f), new Vector3(0.21f, 0.28f, 0.16f), 0, dark);
            mm.Box(new Vector3(-0.21f, 0.06f, -0.16f), new Vector3(-0.17f, 0.24f, 0.16f), 0, dark);
            mm.Box(new Vector3(0.17f, 0.06f, -0.16f), new Vector3(0.21f, 0.24f, 0.16f), 0, dark);
            return mm.Make("Crate", false, true, true);
        }

        internal static Mesh MakeBig()
        {
            var mm = new MeshMaker(1);
            mm.Grid(260, 1f, 0);       // 67,600 vertices
            return mm.Make("BigGrid", false, false, false);
        }

        static Mesh SaveMesh(string folder, string name, Func<Mesh> make)
        {
            string path = folder + "/" + name + ".asset";
            var have = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (have) return have;
            var m = make();
            AssetDatabase.CreateAsset(m, path);
            return AssetDatabase.LoadAssetAtPath<Mesh>(path);
        }

        // ---------------------------------------------------------------------------------------------- textures
        internal static Color32[] Fill(int w, int h, Color32 c)
        {
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            return px;
        }

        static byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);

        internal static Color32[] CanvasColorPixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float weave = 0.85f + 0.15f * Mathf.Sin(x * 0.8f) * Mathf.Sin(y * 0.8f);
                    // a cut in the top right corner: alpha 0, and a soft edge around it
                    float d = Vector2.Distance(new Vector2(x, y), new Vector2(w, h)) / (w * 0.25f);
                    float a = Mathf.Clamp01((d - 0.8f) * 5f);
                    px[y * w + x] = new Color32(B(0.58f * weave), B(0.54f * weave), B(0.38f * weave), B(a));
                }
            return px;
        }

        internal static float CanvasHeight(int x, int y) => 0.5f + 0.25f * Mathf.Sin(x * Mathf.PI / 4f) * Mathf.Sin(y * Mathf.PI / 4f);

        /// <summary>Unity's tangent-space normal map of a height field: x in red, y in green, z in blue.</summary>
        internal static Color32[] NormalFromHeight(int w, int h, Func<int, int, float> height, float strength)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (height((x + 1) % w, y) - height((x - 1 + w) % w, y)) * 0.5f;
                    float dy = (height(x, (y + 1) % h) - height(x, (y - 1 + h) % h)) * 0.5f;
                    var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                    px[y * w + x] = Encode(n);
                }
            return px;
        }

        internal static Color32 Encode(Vector3 n) => new Color32(B(n.x * 0.5f + 0.5f), B(n.y * 0.5f + 0.5f), B(n.z * 0.5f + 0.5f), 255);

        // The four quarters of NormalQuads, in Unity's tangent space. The bottom row comes first, as in Unity.
        internal static readonly Vector3 QuadFlat = new Vector3(0f, 0f, 1f);      // bottom left
        internal static readonly Vector3 QuadXPlus = new Vector3(0.6f, 0f, 0.8f); // bottom right
        internal static readonly Vector3 QuadYPlus = new Vector3(0f, 0.6f, 0.8f); // top left
        internal static readonly Vector3 QuadXMinus = new Vector3(-0.6f, 0f, 0.8f); // top right

        internal static Color32[] QuadNormals(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool right = x >= w / 2, top = y >= h / 2;
                    var n = !top ? (right ? QuadXPlus : QuadFlat) : (right ? QuadXMinus : QuadYPlus);
                    px[y * w + x] = Encode(n);
                }
            return px;
        }

        internal static Color32[] SteelMetalPixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool bare = ((x / 16) % 2) == 0;
                    float smooth = 0.3f + 0.5f * y / (float)(h - 1);
                    px[y * w + x] = new Color32(bare ? (byte)255 : (byte)20, 0, 0, B(smooth));
                }
            return px;
        }

        internal static Color32[] OcclusionPixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (float)(w - 1) - 0.5f, v = y / (float)(h - 1) - 0.5f;
                    byte g = B(1f - 0.6f * Mathf.Clamp01((u * u + v * v) * 3f));
                    px[y * w + x] = new Color32(g, g, g, 255);
                }
            return px;
        }

        internal static Color32[] EmissionPixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    bool bar = y > h / 3 && y < 2 * h / 3 && x > 8 && x < w - 8;
                    px[y * w + x] = bar ? new Color32(255, 170, 60, 255) : new Color32(0, 0, 0, 255);
                }
            return px;
        }

        internal static Color32[] CratePixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float grain = 0.8f + 0.2f * Mathf.Sin(x * 0.35f + Mathf.Sin(y * 0.2f) * 2f);
                    bool seam = y % 15 == 0;
                    float k = seam ? 0.45f : grain;
                    px[y * w + x] = new Color32(B(0.69f * k), B(0.52f * k), B(0.33f * k), 255);
                }
            return px;
        }

        internal static Color32[] IconPixels(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float d = Vector2.Distance(new Vector2(x / 1.5f, y), new Vector2(w / 3f, h / 2f));
                    bool shape = d < h * 0.3f;
                    px[y * w + x] = shape ? new Color32(70, 90, 60, 255) : new Color32(134, 134, 132, 255);
                }
            return px;
        }

        /// <summary>Writes a PNG into the project and imports it as an author would for its use.</summary>
        internal static Texture2D SaveTexture(string folder, string name, int w, int h, Func<int, int, Color32[]> pixels, TexUse use)
        {
            string path = folder + "/" + name + ".png";
            string full = Files.Full(path);
            if (!File.Exists(full))
            {
                File.WriteAllBytes(full, Png(pixels(w, h), w, h));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            SetImporter(path, use);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        internal static byte[] Png(Color32[] px, int w, int h)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            try
            {
                t.SetPixels32(px);
                t.Apply(false);
                return t.EncodeToPNG();
            }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }

        internal static void SetImporter(string path, TexUse use)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;
            bool changed = false;
            void Set<TV>(TV now, TV want, Action<TV> apply)
            {
                if (!EqualityComparer<TV>.Default.Equals(now, want)) { apply(want); changed = true; }
            }
            Set(ti.textureType, use == TexUse.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default, v => ti.textureType = v);
            Set(ti.sRGBTexture, use == TexUse.Color || use == TexUse.Icon, v => ti.sRGBTexture = v);
            Set(ti.npotScale, TextureImporterNPOTScale.None, v => ti.npotScale = v);
            Set(ti.isReadable, use == TexUse.Icon, v => ti.isReadable = v);
            Set(ti.mipmapEnabled, use != TexUse.Icon, v => ti.mipmapEnabled = v);
            Set(ti.textureCompression, use == TexUse.Icon ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed, v => ti.textureCompression = v);
            Set(ti.maxTextureSize, 2048, v => ti.maxTextureSize = v);
            Set(ti.alphaSource, use == TexUse.Normal ? ti.alphaSource : TextureImporterAlphaSource.FromInput, v => ti.alphaSource = v);
            if (changed) ti.SaveAndReimport();
        }

        // ---------------------------------------------------------------------------------------------- sounds
        static float[] ClickSamples()
        {
            int n = (int)(44100 * 0.03f);
            var s = new float[n];
            uint seed = 12345;
            for (int i = 0; i < n; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                float t = i / 44100f;
                s[i] = 0.8f * Mathf.Exp(-t * 300f) * (0.6f * noise + 0.4f * Mathf.Sin(2f * Mathf.PI * 2200f * t));
            }
            return s;
        }

        static float[] ThudSamples()
        {
            int n = (int)(44100 * 0.25f);
            var s = new float[n];
            uint seed = 777;
            for (int i = 0; i < n; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 8) / 16777216f) * 2f - 1f;
                float t = i / 44100f;
                s[i] = 0.9f * Mathf.Exp(-t * 18f) * (0.85f * Mathf.Sin(2f * Mathf.PI * 70f * t) + 0.15f * noise * Mathf.Exp(-t * 60f));
            }
            return s;
        }

        /// <summary>A 16-bit PCM WAV file, one channel.</summary>
        internal static byte[] Wav(float[] samples, int rate, int channels = 1)
        {
            int data = samples.Length * 2;
            using (var ms = new MemoryStream())
            using (var w = new BinaryWriter(ms))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + data);
                w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)channels);
                w.Write(rate);
                w.Write(rate * channels * 2);
                w.Write((short)(channels * 2));
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(data);
                foreach (var f in samples) w.Write((short)Mathf.Clamp(Mathf.RoundToInt(f * 32767f), -32768, 32767));
                w.Flush();
                return ms.ToArray();
            }
        }

        static AudioClip SaveWav(string folder, string name, float[] samples, int rate)
        {
            string path = folder + "/" + name + ".wav";
            string full = Files.Full(path);
            if (!File.Exists(full))
            {
                File.WriteAllBytes(full, Wav(samples, rate));
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            }
            var ai = AssetImporter.GetAtPath(path) as AudioImporter;
            if (ai != null)
            {
                var s = ai.defaultSampleSettings;
                if (s.loadType != AudioClipLoadType.DecompressOnLoad || s.compressionFormat != AudioCompressionFormat.PCM)
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = AudioCompressionFormat.PCM;
                    ai.defaultSampleSettings = s;
                    ai.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        /// <summary>A clip made in memory: two channels of a sine, for the WAV writer's test.</summary>
        internal static AudioClip SineClip(string name, int frames, int channels, int rate)
        {
            var clip = AudioClip.Create(name, frames, channels, rate, false);
            var data = new float[frames * channels];
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < channels; c++)
                    data[i * channels + c] = 0.5f * Mathf.Sin(2f * Mathf.PI * (440f + 220f * c) * i / rate);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
