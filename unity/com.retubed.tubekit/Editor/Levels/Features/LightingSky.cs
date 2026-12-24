// The level feature "lighting": the sky drawn into a cubemap for the game. Any skybox material draws, whatever its
// shader, because each face is a picture taken by a camera that clears to the skybox and draws nothing else: 90 degrees
// wide, one face of the cube each, in half floats with no tonemapping (the full light of the sky). Each face is then
// compressed by Unity's own BC6H encoder and written as TubeKit's cubemap file (F45C, docs\ITEM_PACKAGE.md), which the
// game loads face by face with SetPixelData.
//
// A face's rows go into the file top row first, the order a cubemap's face data has in Unity (a picture read back from
// the GPU has its bottom row first). LightingTests.SkyRoundTrip proves the order: the sky drawn back from the file
// matches the sky the maker set, face by face.
using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal static class LightingSky
    {
        /// <summary>BC6H: half floats in 16 bytes a block of 4 x 4, a quarter of RGBAHalf's size</summary>
        internal const int BC6H = 24;
        internal const int CubeHeaderSize = 24;

        /// <summary>where each face's camera looks and which way is up, in Unity's face order (+X, -X, +Y, -Y, +Z, -Z)</summary>
        internal static readonly Vector3[] Forward = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        internal static readonly Vector3[] Up = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

        /// <summary>the rows of a face go into the cubemap top row first</summary>
        internal static bool RowsTopFirst = true;

        /// <summary>
        /// The six faces of the skybox, each size x size RGBA in linear light, rows in the cubemap's order. Null with why
        /// when they cannot be drawn.
        /// </summary>
        internal static float[][] Faces(Material skybox, int size, out string why)
        {
            why = null;
            if (skybox == null) { why = "there is no skybox material"; return null; }
            var go = new GameObject("TubeKit sky capture") { hideFlags = HideFlags.HideAndDontSave };
            var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "TubeKit sky capture" };
            var read = new Texture2D(size, size, TextureFormat.RGBAFloat, false, true);
            var was = RenderTexture.active;
            try
            {
                rt.Create();
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.clearFlags = CameraClearFlags.Skybox;
                go.AddComponent<Skybox>().material = skybox;
                cam.cullingMask = 0;
                cam.fieldOfView = 90f;
                cam.aspect = 1f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 10f;
                cam.allowHDR = true;
                cam.allowMSAA = false;
                cam.targetTexture = rt;
                var faces = new float[6][];
                for (int f = 0; f < 6; f++)
                {
                    go.transform.rotation = Quaternion.LookRotation(Forward[f], Up[f]);
                    cam.Render();
                    RenderTexture.active = rt;
                    read.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
                    read.Apply(false);
                    var px = read.GetPixels();
                    var face = new float[size * size * 4];
                    for (int y = 0; y < size; y++)
                    {
                        int from = RowsTopFirst ? size - 1 - y : y;
                        for (int x = 0; x < size; x++)
                        {
                            var c = px[from * size + x];
                            int o = (y * size + x) * 4;
                            face[o] = Clean(c.r); face[o + 1] = Clean(c.g); face[o + 2] = Clean(c.b); face[o + 3] = 1f;
                        }
                    }
                    faces[f] = face;
                }
                return faces;
            }
            catch (Exception e)
            {
                why = "Unity could not draw it (" + e.Message.TrimEnd('.') + ")";
                return null;
            }
            finally
            {
                RenderTexture.active = was;
                UnityEngine.Object.DestroyImmediate(go);
                rt.Release();
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(read);
            }
        }

        /// <summary>BC6H holds no negative and no endless numbers</summary>
        static float Clean(float v) => float.IsNaN(v) || v < 0f ? 0f : Mathf.Min(v, 65000f);

        /// <summary>the cubemap file of six faces, each compressed by Unity's BC6H encoder, no mips. Null with why</summary>
        internal static byte[] CubemapFile(float[][] faces, int size, out string why)
        {
            why = null;
            long per = (long)((size + 3) / 4) * ((size + 3) / 4) * 16;
            var file = new byte[CubeHeaderSize + 6 * per];
            file[0] = (byte)'F'; file[1] = (byte)'4'; file[2] = (byte)'5'; file[3] = (byte)'C';
            Put16(file, 4, 1);
            Put16(file, 6, 1);
            Put32(file, 8, (uint)size);
            Put32(file, 12, BC6H);
            Put32(file, 16, 1);
            Put32(file, 20, (uint)per);
            for (int f = 0; f < 6; f++)
            {
                var data = Encode(faces[f], size, size, out why);
                if (data == null) return null;
                if (data.LongLength != per) { why = "Unity's BC6H data of a face is " + data.Length + " bytes, and " + per + " were expected"; return null; }
                Buffer.BlockCopy(data, 0, file, (int)(CubeHeaderSize + f * per), data.Length);
            }
            return file;
        }

        /// <summary>
        /// RGBA floats (rows in the order they are given) to BC6H by Unity's own encoder, one level. The rows keep the
        /// order given: the encoder works on the data as it lies. Null with why
        /// </summary>
        internal static byte[] Encode(float[] rgba, int w, int h, out string why)
        {
            why = null;
            var tex = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true);
            try
            {
                var half = new ushort[w * h * 4];
                for (int i = 0; i < half.Length; i++) half[i] = Mathf.FloatToHalf(rgba[i]);
                tex.SetPixelData(half, 0);
                tex.Apply(false, false);
                EditorUtility.CompressTexture(tex, TextureFormat.BC6H, TextureCompressionQuality.Best);
                if (tex.format != TextureFormat.BC6H) { why = "Unity could not compress it to BC6H"; return null; }
                return tex.GetRawTextureData();
            }
            catch (Exception e)
            {
                why = "Unity could not compress it (" + e.Message.TrimEnd('.') + ")";
                return null;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        /// <summary>the sky's mean color around the horizon, in linear light: the middle rows of the four side faces</summary>
        internal static Color Horizon(float[][] faces, int size)
        {
            double r = 0, g = 0, b = 0;
            int n = 0;
            foreach (int f in new[] { 0, 1, 4, 5 })
                for (int y = size / 2 - Math.Max(1, size / 16); y <= size / 2 + Math.Max(1, size / 16); y++)
                    for (int x = 0; x < size; x++)
                    {
                        if (y < 0 || y >= size) continue;
                        int o = (y * size + x) * 4;
                        r += faces[f][o]; g += faces[f][o + 1]; b += faces[f][o + 2]; n++;
                    }
            return n == 0 ? Color.black : new Color((float)(r / n), (float)(g / n), (float)(b / n), 1f);
        }

        /// <summary>a cubemap from a cubemap file, made as the game makes it (face by face with SetPixelData). Null with why</summary>
        internal static Cubemap Load(byte[] file, out string why)
        {
            why = null;
            if (!TubeKit.Backend.ImportFiles.ReadCubemap(file, out var h, out why)) return null;
            if (h.Format != BC6H) { why = "it is not BC6H"; return null; }
            var cube = new Cubemap(h.Size, GraphicsFormat.RGB_BC6H_UFloat, TextureCreationFlags.None, 1) { name = "TubeKit sky" };
            for (int f = 0; f < 6; f++) cube.SetPixelData(file, 0, (CubemapFace)f, h.DataOffset + f * h.FaceBytes);
            cube.Apply(false, false);
            return cube;
        }

        /// <summary>Unity's 27 numbers of an ambient probe: 9 coefficients of red, then green, then blue</summary>
        internal static float[] Numbers(SphericalHarmonicsL2 sh)
        {
            var a = new float[27];
            for (int ch = 0; ch < 3; ch++)
                for (int k = 0; k < 9; k++) a[ch * 9 + k] = sh[ch, k];
            return a;
        }

        /// <summary>the mean light of an ambient probe from six sides, in linear light</summary>
        internal static Color Mean(SphericalHarmonicsL2 sh)
        {
            var dirs = new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
            var res = new Color[6];
            sh.Evaluate(dirs, res);
            var c = Color.black;
            foreach (var x in res) c += x;
            c /= 6f;
            return new Color(Mathf.Max(0f, c.r), Mathf.Max(0f, c.g), Mathf.Max(0f, c.b), 1f);
        }

        static void Put16(byte[] b, int o, int v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
        static void Put32(byte[] b, int o, uint v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
    }
}
