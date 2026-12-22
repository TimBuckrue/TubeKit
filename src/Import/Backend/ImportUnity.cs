// Unity objects from the converted files: textures, cubemaps, meshes, and pictures. Main thread. Each maker returns
// null with the reason when the file or the GPU cannot take it; ModImport writes the one warning. Generalized from
// the original mod's Assets.cs and WorldTextures.cs. Owner: the Import module.
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace TubeKit.Backend
{
    internal static class ImportUnity
    {
        /// <summary>RETUBED's Texture Quality group, the one the game's world textures follow</summary>
        internal const string WorldGroup = "RecompWorld";

        static int worldGroup = -1;      // -1 not checked, 0 no, 1 yes

        /// <summary>true when RETUBED's Texture Quality group exists (checked once)</summary>
        internal static bool HasWorldGroup
        {
            get
            {
                if (worldGroup < 0)
                {
                    try { worldGroup = TextureMipmapLimitGroups.HasGroup(WorldGroup) ? 1 : 0; }
                    catch (Exception) { worldGroup = 0; }
                }
                return worldGroup == 1;
            }
        }

        internal static void ResetChecks() => worldGroup = -1;

        static bool Supported(int fmt, out string why)
        {
            why = null;
            try
            {
                if (SystemInfo.SupportsTextureFormat((TextureFormat)fmt)) return true;
            }
            catch (Exception) { }
            why = $"This graphics card does not load {ImportFiles.FormatName(fmt)} textures.";
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Texture2D Texture(byte[] file, string name, bool followQuality, bool readable, out string why, out bool groupMissing)
        {
            groupMissing = false;
            if (!ImportFiles.ReadTexture(file, out var h, out why)) return null;
            if (!Supported(h.Format, out why)) return null;
            Texture2D tex = null;
            if (followQuality)
            {
                if (HasWorldGroup)
                {
                    try
                    {
                        tex = new Texture2D(h.Width, h.Height, (TextureFormat)h.Format, h.Mips, h.Linear, false,
                                            new MipmapLimitDescriptor(true, WorldGroup)) { name = name };
                    }
                    catch (Exception) { tex = null; groupMissing = true; }
                }
                else groupMissing = true;
            }
            if (tex == null) tex = new Texture2D(h.Width, h.Height, (TextureFormat)h.Format, h.Mips, h.Linear) { name = name };
            var pin = GCHandle.Alloc(file, GCHandleType.Pinned);
            try { tex.LoadRawTextureData(IntPtr.Add(pin.AddrOfPinnedObject(), h.DataOffset), h.DataLength); }
            catch (Exception e)
            {
                UnityEngine.Object.Destroy(tex);
                why = "The GPU did not take its data (" + e.Message + ").";
                return null;
            }
            finally { pin.Free(); }
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = h.Mips > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
            tex.anisoLevel = 8;
            tex.Apply(false, !readable);
            return tex;
        }

        static bool CubeFormat(int fmt, bool linear, out GraphicsFormat gf)
        {
            switch (fmt)
            {
                case 10: gf = linear ? GraphicsFormat.RGBA_DXT1_UNorm : GraphicsFormat.RGBA_DXT1_SRGB; return true;
                case 12: gf = linear ? GraphicsFormat.RGBA_DXT5_UNorm : GraphicsFormat.RGBA_DXT5_SRGB; return true;
                case 24: gf = GraphicsFormat.RGB_BC6H_UFloat; return true;
                case 25: gf = linear ? GraphicsFormat.RGBA_BC7_UNorm : GraphicsFormat.RGBA_BC7_SRGB; return true;
                case 4: gf = linear ? GraphicsFormat.R8G8B8A8_UNorm : GraphicsFormat.R8G8B8A8_SRGB; return true;
                default: gf = GraphicsFormat.None; return false;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Cubemap Cubemap(byte[] file, string name, out string why)
        {
            if (!ImportFiles.ReadCubemap(file, out var h, out why)) return null;
            if (!CubeFormat(h.Format, h.Linear, out var gf)) { why = $"A cubemap of {ImportFiles.FormatName(h.Format)} is not supported."; return null; }
            if (!SystemInfo.IsFormatSupported(gf, GraphicsFormatUsage.Sample)) { why = $"This graphics card does not load {ImportFiles.FormatName(h.Format)} cubemaps."; return null; }
            var cube = new Cubemap(h.Size, gf, h.Mips > 1 ? TextureCreationFlags.MipChain : TextureCreationFlags.None, h.Mips) { name = name };
            try
            {
                for (int f = 0; f < 6; f++)
                {
                    int off = h.DataOffset + f * h.FaceBytes;
                    for (int m = 0; m < h.Mips; m++)
                    {
                        int s = Math.Max(1, h.Size >> m);
                        cube.SetPixelData(file, m, (CubemapFace)f, off);
                        off += (int)ImportFiles.LevelSize(h.Format, s, s);
                    }
                }
            }
            catch (Exception e)
            {
                UnityEngine.Object.Destroy(cube);
                why = "The GPU did not take its data (" + e.Message + ").";
                return null;
            }
            cube.filterMode = FilterMode.Trilinear;
            cube.Apply(false, true);
            return cube;
        }

        static int[][] Subs(MeshLayout l)
        {
            if (l.Submeshes == null) return null;
            var a = new int[l.Submeshes.Count][];
            for (int i = 0; i < a.Length; i++) a[i] = l.Submeshes[i];
            return a;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Mesh Mesh(byte[] blob, MeshLayout layout, bool readable, out string why)
        {
            if (layout == null) { why = "No layout was given."; return null; }
            int v = layout.Vertices, ni = layout.Indices, flags = layout.Flags;
            var subs = Subs(layout);
            if (!ImportFiles.CheckMesh(blob, 0, blob?.Length ?? 0, v, ni, flags, subs, out var s, out why)) return null;
            bool big = (flags & ImportFiles.F_IDX32) != 0;
            var mesh = new Mesh { name = layout.Name ?? "Mesh", indexFormat = big ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(MemoryMarshal.Cast<byte, Vector3>(new ReadOnlySpan<byte>(blob, 0, v * 12)).ToArray());
            if (s.Normals >= 0)
            {
                var n = new Vector3[v];
                for (int i = 0; i < v; i++)
                {
                    int k = s.Normals + i * 4;
                    n[i] = new Vector3((sbyte)blob[k] / 127f, (sbyte)blob[k + 1] / 127f, (sbyte)blob[k + 2] / 127f);
                }
                mesh.SetNormals(n);
            }
            if (s.Tangents >= 0)
            {
                var t = new Vector4[v];
                for (int i = 0; i < v; i++)
                {
                    int k = s.Tangents + i * 4;
                    t[i] = new Vector4((sbyte)blob[k] / 127f, (sbyte)blob[k + 1] / 127f, (sbyte)blob[k + 2] / 127f, (sbyte)blob[k + 3] < 0 ? -1f : 1f);
                }
                mesh.SetTangents(t);
            }
            if (s.Uv0 >= 0) mesh.SetUVs(0, MemoryMarshal.Cast<byte, Vector2>(new ReadOnlySpan<byte>(blob, s.Uv0, v * 8)).ToArray());
            if (s.Uv1 >= 0) mesh.SetUVs(1, MemoryMarshal.Cast<byte, Vector2>(new ReadOnlySpan<byte>(blob, s.Uv1, v * 8)).ToArray());
            if (s.Colors >= 0)
            {
                var cols = new Color32[v];
                for (int i = 0; i < v; i++) { int k = s.Colors + i * 4; cols[i] = new Color32(blob[k], blob[k + 1], blob[k + 2], blob[k + 3]); }
                mesh.SetColors(cols);
            }
            var noCalc = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetIndexBufferParams(ni, big ? IndexFormat.UInt32 : IndexFormat.UInt16);
            if (big) mesh.SetIndexBufferData(MemoryMarshal.Cast<byte, uint>(new ReadOnlySpan<byte>(blob, s.Indices, ni * 4)).ToArray(), 0, 0, ni, noCalc);
            else mesh.SetIndexBufferData(MemoryMarshal.Cast<byte, ushort>(new ReadOnlySpan<byte>(blob, s.Indices, ni * 2)).ToArray(), 0, 0, ni, noCalc);
            var b = layout.Bounds;
            var bounds = new Bounds();
            bool haveBounds = b != null && b.Length == 6;
            if (haveBounds) bounds.SetMinMax(new Vector3(b[0], b[1], b[2]), new Vector3(b[3], b[4], b[5]));
            mesh.subMeshCount = subs.Length;
            for (int k = 0; k < subs.Length; k++)
            {
                var d = new SubMeshDescriptor(subs[k][0], subs[k][1], MeshTopology.Triangles) { firstVertex = 0, vertexCount = v };
                if (haveBounds) d.bounds = bounds;
                mesh.SetSubMesh(k, d, haveBounds ? noCalc : MeshUpdateFlags.DontValidateIndices);
            }
            if (haveBounds) mesh.bounds = bounds;
            else mesh.RecalculateBounds();
            if ((flags & ImportFiles.F_RECALC_TAN) != 0 && s.Normals >= 0 && s.Uv0 >= 0) mesh.RecalculateTangents();
            if (!readable) mesh.UploadMeshData(true);
            why = null;
            return mesh;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static Sprite Picture(byte[] file, string name, out string why)
        {
            why = null;
            if (file == null || file.Length < 8) { why = "It is not a picture file."; return null; }
            bool png = file[0] == 0x89 && file[1] == (byte)'P' && file[2] == (byte)'N' && file[3] == (byte)'G';
            bool jpg = file[0] == 0xFF && file[1] == 0xD8;
            if (!png && !jpg) { why = "It is not a PNG or JPG file."; return null; }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = name };
            if (!ImageConversion.LoadImage(tex, file, true))
            {
                UnityEngine.Object.Destroy(tex);
                why = "Unity could not read the picture.";
                return null;
            }
            tex.wrapMode = TextureWrapMode.Clamp;
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = name;
            return sp;
        }
    }
}
