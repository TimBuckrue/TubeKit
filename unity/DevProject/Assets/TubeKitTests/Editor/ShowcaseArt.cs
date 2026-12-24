// What the showcase level is made of, all made here in code: textures (soft noise, wood planks, a target face, a flag,
// painted letters and digits), box meshes whose texture repeats by the meter, Unity's cylinder and sphere resized,
// URP Lit materials, and two sounds written as .wav files. Developer only: ShowcaseScene.cs builds the level from them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    internal static class ShowcaseArt
    {
        // ------------------------------------------------------------------------------------------ textures
        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
            }
        }

        /// <summary>smooth value noise that tiles over cells</summary>
        static float Noise(float u, float v, int cells, int seed)
        {
            float x = u * cells, y = v * cells;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            int W(int a) => ((a % cells) + cells) % cells;
            float H(int a, int b) => Hash(W(a), W(b), seed);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), tx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), tx), ty);
        }

        /// <summary>a texture of w x h from a pixel function, saved as a PNG asset; transparent ones clamp, the rest repeat</summary>
        internal static Texture2D Paint(string folder, string name, int w, int h, Func<int, int, Color> pixel, bool transparent = false)
        {
            Files.EnsureAssetFolder(folder);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = pixel(x, y);
            tex.SetPixels(px);
            tex.Apply();
            string asset = folder + "/" + name + ".png";
            File.WriteAllBytes(Files.Full(asset), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(asset) is TextureImporter ti)
            {
                ti.alphaIsTransparency = transparent;
                ti.wrapMode = transparent ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
        }

        /// <summary>a soft tiling noise between two colors, with a fine grain (as LevelFixtures.NoiseTexture)</summary>
        internal static Texture2D Noisy(string folder, string name, Color a, Color b, int seed, int size = 256)
        {
            return Paint(folder, name, size, size, (x, y) =>
            {
                float u = (float)x / size, v = (float)y / size;
                float n = 0.6f * Noise(u, v, 6, seed) + 0.3f * Noise(u, v, 24, seed + 1) + 0.1f * Hash(x, y, seed + 2);
                return Color.Lerp(a, b, Mathf.Clamp01(n));
            });
        }

        /// <summary>
        /// ground seen from a meter or two: the soft noise of Noisy with finer layers on top, blades and grit a few
        /// pixels wide, so it keeps a texture up close; 512 on a side
        /// </summary>
        internal static Texture2D Ground(string folder, string name, Color a, Color b, int seed)
        {
            const int size = 512;
            return Paint(folder, name, size, size, (x, y) =>
            {
                float u = (float)x / size, v = (float)y / size;
                float n = 0.38f * Noise(u, v, 6, seed) + 0.22f * Noise(u, v, 24, seed + 1) + 0.18f * Noise(u, v, 96, seed + 2)
                          + 0.12f * Noise(u, v, 192, seed + 3) + 0.1f * Hash(x, y, seed + 4);
                return Color.Lerp(a, b, Mathf.Clamp01((n - 0.5f) * 1.6f + 0.5f));
            });
        }

        /// <summary>wood planks across the texture: four boards of a little different shade, a grain along them, and dark seams</summary>
        internal static Texture2D Planks(string folder, string name, Color a, Color b, int seed, int size = 256)
        {
            const int boards = 4;
            return Paint(folder, name, size, size, (x, y) =>
            {
                float u = (float)x / size, v = (float)y / size;
                int board = Mathf.FloorToInt(v * boards);
                float inBoard = v * boards - board;
                float shade = Hash(board, 7, seed) * 0.5f;
                float grain = 0.55f * Noise(u * 1f, v * 8f, 32, seed + board) + 0.25f * Noise(u, v, 8, seed + 11) + 0.2f * Hash(x, y, seed + 3);
                var c = Color.Lerp(a, b, Mathf.Clamp01(shade + grain * 0.6f));
                float seam = Mathf.Min(inBoard, 1f - inBoard) * size / boards;
                if (seam < 1.5f) c *= 0.55f;
                return new Color(c.r, c.g, c.b, 1f);
            });
        }

        /// <summary>a paper target face: buff board, three black rings, a black middle</summary>
        internal static Texture2D TargetFace(string folder)
        {
            const int s = 256;
            return Paint(folder, "Target Face", s, s, (x, y) =>
            {
                float d = Mathf.Sqrt((x - 127.5f) * (x - 127.5f) + (y - 140f) * (y - 140f));
                var buff = new Color(0.86f, 0.8f, 0.64f);
                var ink = new Color(0.08f, 0.08f, 0.08f);
                float grain = 0.04f * (Hash(x, y, 91) - 0.5f);
                buff = new Color(buff.r + grain, buff.g + grain, buff.b + grain);
                if (d < 16f) return ink;
                foreach (float r in new[] { 40f, 70f, 100f })
                    if (Mathf.Abs(d - r) < 3f) return ink;
                return buff;
            });
        }

        /// <summary>a flag: deep orange with a white band across its middle</summary>
        internal static Texture2D Flag(string folder)
        {
            return Paint(folder, "Flag", 128, 128, (x, y) =>
            {
                float g = 0.03f * (Hash(x, y, 51) - 0.5f);
                bool band = y >= 52 && y < 76;
                return band ? new Color(0.93f + g, 0.92f + g, 0.88f + g) : new Color(0.86f + g, 0.33f + g, 0.08f + g);
            });
        }

        /// <summary>a soft round dot, white, its alpha falling off to the edge by the power given</summary>
        internal static Texture2D Dot(string folder, string name, float power)
        {
            return Paint(folder, name, 64, 64, (x, y) =>
            {
                float c = 31.5f, d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c)) / 32f;
                return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Max(0f, 1f - d), power));
            }, true);
        }

        // ------------------------------------------------------------------------------------------ painted letters
        static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { '1', new[] { "..#..", ".##..", "..#..", "..#..", "..#..", "..#..", ".###." } },
            { '2', new[] { ".###.", "#...#", "....#", "...#.", "..#..", ".#...", "#####" } },
            { '3', new[] { "#####", "...#.", "..#..", "...#.", "....#", "#...#", ".###." } },
            { 'R', new[] { "####.", "#...#", "#...#", "####.", "#.#..", "#..#.", "#...#" } },
            { 'A', new[] { ".###.", "#...#", "#...#", "#####", "#...#", "#...#", "#...#" } },
            { 'N', new[] { "#...#", "##..#", "#.#.#", "#.#.#", "#..##", "#...#", "#...#" } },
            { 'G', new[] { ".###.", "#...#", "#....", "#.###", "#...#", "#...#", ".####" } },
            { 'E', new[] { "#####", "#....", "#....", "####.", "#....", "#....", "#####" } },
        };

        /// <summary>
        /// how much of a pixel the text covers: the text's 5 x 7 cells, each cell px pixels, from (x0, y0) at its top left.
        /// Each lit cell is a box with rounded corners, a little grown so cells that touch at a corner join: painted
        /// letters with smooth edges and diagonals, not square pixels
        /// </summary>
        static float TextCover(string text, float x0, float y0, float cell, int x, int y, int h)
        {
            const float round = 0.3f, grow = 0.15f;
            float px = (x + 0.5f - x0) / cell, py = (h - 1 - y + 0.5f - y0) / cell;
            int c0 = Mathf.FloorToInt(px), r0 = Mathf.FloorToInt(py);
            float d = float.MaxValue;
            for (int row = r0 - 1; row <= r0 + 1; row++)
                for (int col = c0 - 1; col <= c0 + 1; col++)
                {
                    if (row < 0 || row >= 7 || col < 0) continue;
                    int k = col / 6, c = col % 6;
                    if (k >= text.Length || c >= 5) continue;
                    if (!Glyphs.TryGetValue(text[k], out var g) || g[row][c] != '#') continue;
                    float qx = Mathf.Abs(px - (col + 0.5f)) - (0.5f - round), qy = Mathf.Abs(py - (row + 0.5f)) - (0.5f - round);
                    float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude, inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                    d = Mathf.Min(d, outside + inside - round - grow);
                }
            return d == float.MaxValue ? 0f : Mathf.Clamp01(0.5f - d * cell);
        }

        /// <summary>a lane number painted on the floor: a yellow digit on transparent, 192 x 256</summary>
        internal static Texture2D LaneNumber(string folder, char digit)
        {
            const int w = 192, h = 256;
            const float cell = 28f;
            float x0 = (w - 5 * cell) / 2f, y0 = (h - 7 * cell) / 2f;
            var paint = new Color(1f, 0.8f, 0.18f);
            return Paint(folder, "Lane " + digit, w, h, (x, y) =>
            {
                float a = TextCover(digit.ToString(), x0, y0, cell, x, y, h);
                return new Color(paint.r, paint.g, paint.b, a);
            }, true);
        }

        /// <summary>the sign RANGE: black letters on yellow in a black edge, 1024 x 320, its corners clear</summary>
        internal static Texture2D RangeSign(string folder)
        {
            const int w = 1024, h = 320;
            const float cell = 28f;
            string text = "RANGE";
            float x0 = (w - (text.Length * 6 - 1) * cell) / 2f, y0 = (h - 7 * cell) / 2f;
            var yellow = new Color(0.98f, 0.76f, 0.12f);
            var black = new Color(0.07f, 0.07f, 0.07f);
            return Paint(folder, "Range Sign", w, h, (x, y) =>
            {
                if (x < 6 || x > w - 7 || y < 6 || y > h - 7) return new Color(0f, 0f, 0f, 0f);
                if (x < 28 || x > w - 29 || y < 28 || y > h - 29) return black;
                float a = TextCover(text, x0, y0, cell, x, y, h);
                return Color.Lerp(yellow, black, a);
            }, true);
        }

        // ------------------------------------------------------------------------------------------ meshes
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        internal static void Forget() => meshes.Clear();

        static string N(float f) => f.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// a box of the size, centered, whose UVs run in meters on each face as seen from outside (so a material's tiling
        /// says how many meters one repeat of its texture covers), with lightmap UVs; one mesh asset per size
        /// </summary>
        internal static Mesh Box(string folder, Vector3 size)
        {
            string name = "Box " + N(size.x) + "x" + N(size.y) + "x" + N(size.z);
            if (meshes.TryGetValue(name, out var have) && have != null) return have;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            var half = size * 0.5f;
            foreach (var normal in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
            {
                var up = Mathf.Abs(normal.y) > 0.5f ? Vector3.forward : Vector3.up;
                var right = Vector3.Cross(up, -normal);
                float hr = Mathf.Abs(Vector3.Dot(half, right)), hu = Mathf.Abs(Vector3.Dot(half, up)), hn = Mathf.Abs(Vector3.Dot(half, normal));
                var c = normal * hn;
                int b = v.Count;
                var corners = new[] { c - right * hr - up * hu, c - right * hr + up * hu, c + right * hr + up * hu, c + right * hr - up * hu };
                foreach (var p in corners)
                {
                    v.Add(p);
                    n.Add(normal);
                    uv.Add(new Vector2(Vector3.Dot(p, right) + hr, Vector3.Dot(p, up) + hu));
                }
                t.AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetNormals(n);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            m.RecalculateTangents();
            Unwrapping.GenerateSecondaryUVSet(m);
            return Save(folder, name, m);
        }

        /// <summary>Unity's cylinder resized to a radius and a height, standing on y 0, with lightmap UVs</summary>
        internal static Mesh Cylinder(string folder, float radius, float height)
        {
            string name = "Cylinder " + N(radius) + "x" + N(height);
            if (meshes.TryGetValue(name, out var have) && have != null) return have;
            var m = UnityEngine.Object.Instantiate(Items.PrimitiveMesh(PrimitiveType.Cylinder));
            m.name = name;
            var p = m.vertices;
            for (int k = 0; k < p.Length; k++) p[k] = new Vector3(p[k].x * radius * 2f, (p[k].y + 1f) * height * 0.5f, p[k].z * radius * 2f);
            m.vertices = p;
            m.RecalculateBounds();
            Unwrapping.GenerateSecondaryUVSet(m);
            return Save(folder, name, m);
        }

        /// <summary>Unity's sphere, 1 m across</summary>
        internal static Mesh Sphere(string folder)
        {
            const string name = "Sphere";
            if (meshes.TryGetValue(name, out var have) && have != null) return have;
            var m = UnityEngine.Object.Instantiate(Items.PrimitiveMesh(PrimitiveType.Sphere));
            m.name = name;
            return Save(folder, name, m);
        }

        /// <summary>
        /// the mesh saved as an asset, so the saved scene keeps it, and kept by its name for the next part of that size.
        /// Kept under the name given: CreateAsset renames the mesh after its file, so its own name no longer matches
        /// </summary>
        static Mesh Save(string folder, string name, Mesh m)
        {
            Files.EnsureAssetFolder(folder);
            string path = folder + "/" + Files.Safe(name) + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            meshes[name] = m;
            return m;
        }

        // ------------------------------------------------------------------------------------------ materials
        /// <summary>URP Lit with a color, a texture repeating every so many meters (on the Box meshes), smoothness, and metal</summary>
        internal static Material Lit(string folder, string name, Color color, Texture2D tex = null, float metersPerRepeat = 1f, float smooth = 0.2f, float metal = 0f)
        {
            var m = Mats.Plain(name, color, smooth, metal);
            if (tex != null)
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", Vector2.one / metersPerRepeat);
            }
            return Mats.Save(m, folder);
        }

        /// <summary>URP Lit that glows in a color, for a lamp's shade or a bulb</summary>
        internal static Material Glow(string folder, string name, Color color, Color glow)
        {
            var m = Mats.Plain(name, color, 0.5f);
            m.SetColor("_EmissionColor", glow);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return Mats.Save(m, folder);
        }

        /// <summary>a decal material on URP's Shader Graphs/Decal with its picture</summary>
        internal static Material Decal(string folder, string name, Texture2D tex)
        {
            var shader = Shader.Find("Shader Graphs/Decal");
            if (shader == null) throw new InvalidOperationException("URP's Shader Graphs/Decal is not in the project");
            var m = new Material(shader) { name = name };
            m.SetTexture("Base_Map", tex);
            return Mats.Save(m, folder);
        }

        /// <summary>a particle material on URP's Particles/Unlit: additive for fire, alpha for smoke</summary>
        internal static Material Particles(string folder, string name, Texture2D tex, Color color, bool additive)
        {
            var shader = Shader.Find(MaterialBridge.UrpParticlesUnlit);
            if (shader == null) throw new InvalidOperationException("URP's Particles/Unlit is not in the project");
            var m = new Material(shader) { name = name };
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
            return Mats.Save(m, folder);
        }

        // ------------------------------------------------------------------------------------------ sounds
        /// <summary>a mono 16-bit .wav of the samples (-1 to 1) at the rate, saved as an asset and imported</summary>
        internal static AudioClip Wav(string folder, string name, float[] s, int rate)
        {
            Files.EnsureAssetFolder(folder);
            var data = new MemoryStream();
            var w = new BinaryWriter(data);
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + s.Length * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(s.Length * 2);
            foreach (float f in s) w.Write((short)Mathf.RoundToInt(Mathf.Clamp(f, -1f, 1f) * 32000f));
            string path = folder + "/" + name + ".wav";
            File.WriteAllBytes(Files.Full(path), data.ToArray());
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        /// <summary>a generator's hum: 2 s that loop without a seam (every part a whole number of cycles), 50 Hz and its overtones with a slow throb</summary>
        internal static AudioClip Hum(string folder)
        {
            const int rate = 22050;
            var s = new float[rate * 2];
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / rate;
                float tone = 0.5f * Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.3f * Mathf.Sin(2f * Mathf.PI * 100f * t) + 0.15f * Mathf.Sin(2f * Mathf.PI * 150f * t)
                             + 0.08f * Mathf.Sin(2f * Mathf.PI * 300f * t);
                float throb = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 2f * t);
                s[i] = 0.45f * tone * throb;
            }
            return Wav(folder, "Generator Hum", s, rate);
        }

        /// <summary>a gate rolling: 2.5 s of low rumble that swells and fades, a clank at the start and at the end</summary>
        internal static AudioClip GateRoll(string folder)
        {
            const int rate = 22050;
            var s = new float[rate * 5 / 2];
            float lp = 0f;
            for (int i = 0; i < s.Length; i++)
            {
                float t = (float)i / rate;
                float noise = Hash(i, 3, 17) * 2f - 1f;
                lp += (noise - lp) * 0.06f;
                float env = Mathf.Clamp01(t / 0.3f) * Mathf.Clamp01((2.4f - t) / 0.4f);
                float rumble = lp * 2.2f * env * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 9f * t));
                float clank = 0f;
                foreach (float at in new[] { 0.02f, 2.38f })
                {
                    float d = t - at;
                    if (d < 0f || d > 0.35f) continue;
                    float e = Mathf.Exp(-d * 18f);
                    clank += e * (0.45f * Mathf.Sin(2f * Mathf.PI * 820f * d) + 0.3f * Mathf.Sin(2f * Mathf.PI * 1370f * d) + 0.2f * Mathf.Sin(2f * Mathf.PI * 2290f * d));
                }
                s[i] = 0.7f * rumble + 0.6f * clank;
            }
            return Wav(folder, "Gate Roll", s, rate);
        }
    }
}
