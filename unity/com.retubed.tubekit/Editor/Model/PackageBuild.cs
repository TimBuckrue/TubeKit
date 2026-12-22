// SEAM. Owner: the Model helper. The signatures are fixed: the exporter, the
// material bridge, the importer, and the tests call them. Replace each body, keep each signature.
//
// An item package being made, held in memory: the document (TubeKit's own PkgDoc), meshes.bin, and the files it names.
// Nothing touches the disk until WriteTo.
//
// PackageWriter is in PackageWriter.cs, Unity-free, so the offline tests compile it on plain .NET. The byte work of
// MeshBlob, F45T, and WavFile is in MeshBytes.cs and TextureBytes.cs for the same reason. This file is the Unity side.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    internal sealed class PackageBuild
    {
        internal readonly PkgDoc Doc = new PkgDoc { Version = 1 };
        internal readonly IssueList Issues;

        // the files, by relative path. Case is ignored, as on the Windows file system the game reads them from.
        readonly Dictionary<string, byte[]> files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        readonly MemoryStream bin = new MemoryStream();
        readonly Dictionary<Mesh, int> meshIds = new Dictionary<Mesh, int>();
        readonly Dictionary<string, string> textureByHash = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly Dictionary<AudioClip, string> soundIds = new Dictionary<AudioClip, string>();

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");

        internal PackageBuild(IssueList issues) { Issues = issues ?? new IssueList(); }

        /// <summary>Every file but items.json and meshes.bin: the relative path with forward slashes, and its bytes.</summary>
        internal IReadOnlyDictionary<string, byte[]> Files { get { return files; } }

        /// <summary>meshes.bin so far.</summary>
        internal byte[] MeshesBin { get { return bin.ToArray(); } }

        /// <summary>
        /// Adds a mesh once (the same Mesh object twice gives the same ID) and returns its ID in Doc.Meshes.
        /// Returns -1, with an error in Issues that names context, when the mesh cannot be written.
        /// </summary>
        internal int AddMesh(Mesh mesh, UnityEngine.Object context)
        {
            if (mesh == null)
            {
                Issues.Error("A mesh is missing. Assign the mesh or remove the empty Mesh Filter.", context);
                return -1;
            }
            if (meshIds.TryGetValue(mesh, out int have)) return have;
            var layout = new PkgMesh();
            var blob = MeshBlob.Pack(mesh, layout, out string why);
            if (blob == null)
            {
                Issues.Error("The mesh " + mesh.name + " cannot be exported: " + why + ".", context != null ? context : mesh);
                meshIds[mesh] = -1;
                return -1;
            }
            int id = 0;
            foreach (var m in Doc.Meshes) id = Math.Max(id, m.Id + 1);
            long off = (bin.Length + 15) / 16 * 16;
            while (bin.Length < off) bin.WriteByte(0);
            bin.Write(blob, 0, blob.Length);
            layout.Id = id;
            layout.Off = off;
            layout.Len = blob.Length;
            Doc.Meshes.Add(layout);
            meshIds[mesh] = id;
            return id;
        }

        /// <summary>
        /// Adds a texture file once (the same bytes twice give the same path). name is a file name without extension,
        /// made safe and unique here. Returns the path for items.json, such as "tex/canvas.f45t".
        /// </summary>
        internal string AddTextureFile(string name, byte[] f45t)
        {
            if (!ImportFiles.ReadTexture(f45t, out _, out string why))
            {
                Issues.Error("The texture " + (name ?? "") + " cannot be exported. " + why);
                return null;
            }
            string hash = Hash(f45t);
            if (textureByHash.TryGetValue(hash, out string path)) return path;
            string n = name ?? "";
            if (n.EndsWith(".f45t", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 5);
            path = UniquePath("tex/", SafeName(n, "texture"), ".f45t");
            files[path] = f45t;
            textureByHash[hash] = path;
            return path;
        }

        /// <summary>
        /// Adds a sound once per clip and returns its ID in Doc.Sounds. Returns null, with an error in Issues, when the
        /// clip cannot be written as a WAV file.
        /// </summary>
        internal string AddSound(AudioClip clip, UnityEngine.Object context)
        {
            if (clip == null)
            {
                Issues.Error("A sound is missing. Assign the audio clip or clear the field.", context);
                return null;
            }
            if (soundIds.TryGetValue(clip, out string have)) return have;
            byte[] wav = SourceWav(clip);
            if (wav == null)
            {
                wav = WavFile.FromClip(clip, out string why);
                if (wav == null)
                {
                    Issues.Error("The sound " + clip.name + " cannot be exported: " + why + ".", context != null ? context : clip);
                    soundIds[clip] = null;
                    return null;
                }
            }
            string baseId = SafeName(clip.name, "sound");
            string id = baseId;
            for (int k = 2; Doc.Sound(id) != null || files.ContainsKey("sfx/" + id + ".wav"); k++) id = baseId + "_" + k;
            string file = "sfx/" + id + ".wav";
            files[file] = wav;
            Doc.Sounds.Add(new PkgSound { Id = id, File = file });
            soundIds[clip] = id;
            return id;
        }

        /// <summary>
        /// Adds a VendO picture and returns its path, such as "icons/Canteen.png". Returns null, with an error in
        /// Issues, when the picture is not a 1024 x 512 picture that can be read.
        /// </summary>
        internal string AddIcon(string itemId, Texture2D icon, UnityEngine.Object context)
        {
            if (itemId == null || !IdChars.IsMatch(itemId))
            {
                Issues.Error("The item ID " + (itemId ?? "") + " is not valid, so its VendO picture cannot be named. Use letters, digits, and underscores.", context, itemId);
                return null;
            }
            if (icon == null)
            {
                Issues.Error("The VendO picture is missing. Assign a picture or clear the field.", context, itemId);
                return null;
            }
            if (icon.width != 1024 || icon.height != 512)
            {
                Issues.Error("The VendO picture " + icon.name + " is " + icon.width + " x " + icon.height + ". It must be 1024 x 512. Take a new picture or set the texture's Max Size and Non-Power of 2 so it imports at that size.", context != null ? context : icon, itemId);
                return null;
            }
            string why = null;
            byte[] png = SourcePng(icon) ?? EncodePng(icon, out why);
            if (png == null)
            {
                Issues.Error("The VendO picture " + icon.name + " cannot be exported: " + why + ".", context != null ? context : icon, itemId);
                return null;
            }
            string path = "icons/" + itemId + ".png";
            files[path] = png;
            return path;
        }

        /// <summary>Adds any other file, such as tubekit.origin.json.</summary>
        internal void AddFile(string relativePath, byte[] bytes)
        {
            string rel = (relativePath ?? "").Replace('\\', '/');
            if (!PackageReader.SafePath(rel) || string.Equals(rel, "items.json", StringComparison.OrdinalIgnoreCase)
                || string.Equals(rel, PackageReader.MeshFile, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The file name " + relativePath + " is not a file of its own inside the package.", nameof(relativePath));
            files[rel] = bytes ?? throw new ArgumentNullException(nameof(bytes));
        }

        /// <summary>items.json for Doc.</summary>
        internal string ToJson() { return PackageWriter.ToJson(Doc); }

        /// <summary>
        /// The game's own checks: writes items.json in memory and reads it back with TubeKit's PackageReader, with the
        /// sizes of the files held here. Returns what the reader made of it: its Error, Skipped, and Warnings are what
        /// the game would say.
        /// </summary>
        internal PkgDoc Check(out string json)
        {
            json = ToJson();
            return PackageReader.Read(json, FileSize);
        }

        /// <summary>
        /// The size of a file of the package as the game asks for it (Packages.cs): its length, or -1 when it is
        /// missing. meshes.bin exists once a mesh was added. WriteTo writes exactly these files.
        /// </summary>
        long FileSize(string rel)
        {
            if (rel == null) return -1;
            if (string.Equals(rel, PackageReader.MeshFile, StringComparison.OrdinalIgnoreCase)) return WritesMeshes ? bin.Length : -1;
            return files.TryGetValue(rel, out var b) ? b.LongLength : -1;
        }

        bool WritesMeshes => Doc.Meshes.Count > 0 || bin.Length > 0;

        /// <summary>
        /// Writes the package into folder, replacing what the folder held. Writes beside it first and swaps, so a
        /// failure leaves the old folder whole.
        /// </summary>
        internal void WriteTo(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) { Issues.Error("No folder was given for the item package."); return; }
            string full;
            try { full = Path.GetFullPath(folder).TrimEnd('\\', '/'); }
            catch (Exception e) { Issues.Error("The folder " + folder + " is not a valid path (" + e.Message + ")."); return; }
            string why = Refusal(full);
            if (why != null) { Issues.Error(why); return; }
            string parent = Path.GetDirectoryName(full);
            string name = Path.GetFileName(full);
            string tag = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tmp = Path.Combine(parent, "." + name + ".new-" + tag);
            try
            {
                Directory.CreateDirectory(tmp);
                File.WriteAllBytes(Path.Combine(tmp, "items.json"), new UTF8Encoding(false).GetBytes(ToJson()));
                if (WritesMeshes) File.WriteAllBytes(Path.Combine(tmp, PackageReader.MeshFile), bin.ToArray());
                foreach (var kv in files)
                {
                    string p = ImportFiles.InFolder(tmp, kv.Key, out string bad);
                    if (p == null) throw new IOException(bad);
                    Directory.CreateDirectory(Path.GetDirectoryName(p));
                    File.WriteAllBytes(p, kv.Value);
                }
            }
            catch (Exception e)
            {
                TryDelete(tmp);
                Issues.Error("The item package could not be written to " + full + " (" + e.Message + "). Nothing was changed there.");
                return;
            }
            string old = null;
            try
            {
                if (Directory.Exists(full))
                {
                    old = Path.Combine(parent, "." + name + ".old-" + tag);
                    Directory.Move(full, old);
                }
                try { Directory.Move(tmp, full); }
                catch
                {
                    if (old != null) Directory.Move(old, full);
                    old = null;
                    throw;
                }
            }
            catch (Exception e)
            {
                TryDelete(tmp);
                Issues.Error("The item package could not replace " + full + " (" + e.Message + "). Close any program that has a file of it open, then build again.");
                return;
            }
            if (old != null && !TryDelete(old))
                Issues.Warning("The previous item package was kept in " + old + ". Delete that folder by hand.");
        }

        /// <summary>why a folder must not be replaced, or null</summary>
        static string Refusal(string full)
        {
            string root = (Path.GetPathRoot(full) ?? "").TrimEnd('\\', '/');
            if (full.Length == 0 || string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
                return "The item package cannot replace the drive " + full + ". Choose a folder of its own.";
            string assets = Path.GetFullPath(Application.dataPath).TrimEnd('\\', '/');
            if (string.Equals(full, assets, StringComparison.OrdinalIgnoreCase)
                || assets.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || assets.StartsWith(full + "/", StringComparison.OrdinalIgnoreCase))
                return "The item package cannot replace " + full + ", which holds the project's Assets folder. Choose a folder of its own.";
            if (File.Exists(full)) return "The item package cannot be written to " + full + ", which is a file. Choose a folder.";
            if (Directory.Exists(full) && !File.Exists(Path.Combine(full, "items.json")))
            {
                bool empty;
                try { empty = Directory.GetFileSystemEntries(full).Length == 0; }
                catch (Exception) { empty = false; }
                if (!empty) return "The folder " + full + " holds files that are not an item package, so it was not replaced. Choose an empty folder or an earlier package's folder.";
            }
            return null;
        }

        static bool TryDelete(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                return true;
            }
            catch (Exception) { return false; }
        }

        // ------------------------------------------------------------------------------------------ helpers
        static string Hash(byte[] b)
        {
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(b);
                var sb = new StringBuilder(h.Length * 2);
                foreach (var x in h) sb.Append(x.ToString("x2"));
                return sb.ToString();
            }
        }

        /// <summary>letters, digits, '_', '-', and '.', with no '.' or '_' at either end (the converter's safe_file_name)</summary>
        internal static string SafeName(string name, string fallback)
        {
            var sb = new StringBuilder();
            foreach (char c in name ?? "")
                sb.Append((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.' ? c : '_');
            string s = sb.ToString().Trim('.', '_');
            return s.Length == 0 ? fallback : s;
        }

        string UniquePath(string folder, string baseName, string ext)
        {
            string n = baseName;
            for (int k = 2; files.ContainsKey(folder + n + ext); k++) n = baseName + "_" + k;
            return folder + n + ext;
        }

        /// <summary>the asset's own file on disk, or null</summary>
        static string AssetFile(UnityEngine.Object o, string ext)
        {
            string path = AssetDatabase.GetAssetPath(o);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(ext, StringComparison.OrdinalIgnoreCase)) return null;
            try
            {
                string full = FileUtil.GetPhysicalPath(path);
                if (string.IsNullOrEmpty(full)) full = path;
                full = Path.GetFullPath(full);
                return File.Exists(full) ? full : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>the clip's own .wav file when the game's WAV reader takes it, else null</summary>
        static byte[] SourceWav(AudioClip clip)
        {
            string f = AssetFile(clip, ".wav");
            if (f == null) return null;
            try
            {
                var b = File.ReadAllBytes(f);
                return WavReader.Decode(b, out _) != null ? b : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>the texture's own .png file when it is a 1024 x 512 PNG, else null</summary>
        static byte[] SourcePng(Texture2D icon)
        {
            string f = AssetFile(icon, ".png");
            if (f == null) return null;
            try
            {
                var b = File.ReadAllBytes(f);
                if (b.Length < 24 || b[0] != 0x89 || b[1] != (byte)'P' || b[2] != (byte)'N' || b[3] != (byte)'G') return null;
                if (b[12] != (byte)'I' || b[13] != (byte)'H' || b[14] != (byte)'D' || b[15] != (byte)'R') return null;
                int w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19];
                int h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
                return w == 1024 && h == 512 ? b : null;
            }
            catch (Exception) { return null; }
        }

        /// <summary>a texture as PNG: its own pixels when it is readable and uncompressed, else drawn into a copy</summary>
        static byte[] EncodePng(Texture2D tex, out string why)
        {
            why = null;
            if (tex.isReadable)
            {
                try
                {
                    var direct = tex.EncodeToPNG();
                    if (direct != null && direct.Length > 0) return direct;
                }
                catch (Exception) { }
            }
            RenderTexture rt = null;
            Texture2D copy = null;
            var prev = RenderTexture.active;
            try
            {
                rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0, false);
                copy.Apply(false, false);
                var png = copy.EncodeToPNG();
                if (png == null || png.Length == 0) why = "Unity could not encode it as PNG";
                return why == null ? png : null;
            }
            catch (Exception e)
            {
                why = "Unity could not read its pixels (" + e.Message + ")";
                return null;
            }
            finally
            {
                RenderTexture.active = prev;
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
            }
        }
    }

    /// <summary>Unity meshes and TubeKit's mesh blob (docs\ITEM_PACKAGE.md, "A mesh").</summary>
    internal static class MeshBlob
    {
        /// <summary>
        /// The mesh's bytes, with layout's V, I, Flags, Sub, Bounds, and Name filled in (Id, Off, and Len are the
        /// caller's). Null, with why, for a mesh the format cannot hold.
        /// </summary>
        internal static byte[] Pack(Mesh mesh, PkgMesh layout, out string why)
        {
            var arrays = Read(mesh, out why);
            if (arrays == null) return null;
            return MeshBytes.Pack(arrays, layout ?? new PkgMesh(), out why);
        }

        /// <summary>
        /// The mesh as arrays, with the simple accessors (vertices, normals, GetUVs, GetIndices). A mesh asset that is
        /// not marked readable can be read in the editor. Bone weights are not read: format 1 has no skinned meshes.
        /// </summary>
        internal static MeshArrays Read(Mesh mesh, out string why)
        {
            why = null;
            if (mesh == null) { why = "it is missing"; return null; }
            int v = mesh.vertexCount;
            if (v == 0) { why = "it has no vertices"; return null; }
            var pos = mesh.vertices;
            if (pos == null || pos.Length != v) { why = "Unity did not give its vertices. Turn on Read/Write in the model's import settings"; return null; }
            var m = new MeshArrays { Name = mesh.name };
            m.Positions = new float[3 * v];
            for (int k = 0; k < v; k++) { m.Positions[3 * k] = pos[k].x; m.Positions[3 * k + 1] = pos[k].y; m.Positions[3 * k + 2] = pos[k].z; }
            var nrm = mesh.normals;
            if (nrm != null && nrm.Length == v)
            {
                m.Normals = new float[3 * v];
                for (int k = 0; k < v; k++) { m.Normals[3 * k] = nrm[k].x; m.Normals[3 * k + 1] = nrm[k].y; m.Normals[3 * k + 2] = nrm[k].z; }
            }
            var tan = mesh.tangents;
            if (tan != null && tan.Length == v)
            {
                m.Tangents = new float[4 * v];
                for (int k = 0; k < v; k++) { m.Tangents[4 * k] = tan[k].x; m.Tangents[4 * k + 1] = tan[k].y; m.Tangents[4 * k + 2] = tan[k].z; m.Tangents[4 * k + 3] = tan[k].w; }
            }
            m.Uv0 = Uvs(mesh, 0, v);
            m.Uv1 = Uvs(mesh, 1, v);
            var col = mesh.colors;
            if (col != null && col.Length == v)
            {
                m.Colors = new float[4 * v];
                for (int k = 0; k < v; k++) { m.Colors[4 * k] = col[k].r; m.Colors[4 * k + 1] = col[k].g; m.Colors[4 * k + 2] = col[k].b; m.Colors[4 * k + 3] = col[k].a; }
            }
            // Flag 64 (tangents to compute) is never set here: packing what Unpack made gives the same bytes and the
            // same flags. The exporter sets it on the layout when a node's material has a normal map and the mesh
            // carries no tangents (ItemPass.DoMesh).
            m.ComputeTangents = false;
            int subs = mesh.subMeshCount;
            if (subs == 0) { why = "it has no triangles"; return null; }
            for (int s = 0; s < subs; s++)
            {
                var topo = mesh.GetTopology(s);
                if (topo != MeshTopology.Triangles) { why = "submesh " + s + " is made of " + topo + ", not triangles. Export the model with triangles"; return null; }
                m.Submeshes.Add(mesh.GetIndices(s, true));
            }
            return m;
        }

        static float[] Uvs(Mesh mesh, int channel, int v)
        {
            var list = new List<Vector2>();
            mesh.GetUVs(channel, list);
            if (list.Count != v) return null;
            var a = new float[2 * v];
            for (int k = 0; k < v; k++) { a[2 * k] = list[k].x; a[2 * k + 1] = list[k].y; }
            return a;
        }

        /// <summary>A new Unity mesh from meshes.bin and one of its layouts. Null, with why, when the bytes are damaged.</summary>
        internal static Mesh Unpack(byte[] meshesBin, PkgMesh layout, out string why)
        {
            var a = MeshBytes.Unpack(meshesBin, layout, out why);
            if (a == null) return null;
            int v = layout.V, ni = layout.I;
            bool big = (layout.Flags & ImportFiles.F_IDX32) != 0;
            var mesh = new Mesh { name = layout.Name ?? "Mesh", indexFormat = big ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            var pos = new Vector3[v];
            for (int k = 0; k < v; k++) pos[k] = new Vector3(a.Positions[3 * k], a.Positions[3 * k + 1], a.Positions[3 * k + 2]);
            mesh.SetVertices(pos);
            if (a.Normals != null)
            {
                var n = new Vector3[v];
                for (int k = 0; k < v; k++) n[k] = new Vector3(a.Normals[3 * k], a.Normals[3 * k + 1], a.Normals[3 * k + 2]);
                mesh.SetNormals(n);
            }
            if (a.Tangents != null)
            {
                var t = new Vector4[v];
                for (int k = 0; k < v; k++) t[k] = new Vector4(a.Tangents[4 * k], a.Tangents[4 * k + 1], a.Tangents[4 * k + 2], a.Tangents[4 * k + 3]);
                mesh.SetTangents(t);
            }
            if (a.Uv0 != null) mesh.SetUVs(0, Vec2(a.Uv0, v));
            if (a.Uv1 != null) mesh.SetUVs(1, Vec2(a.Uv1, v));
            if (a.Colors != null)
            {
                var c = new Color32[v];
                for (int k = 0; k < v; k++)
                    c[k] = new Color32(MeshBytes.Unorm8(a.Colors[4 * k]), MeshBytes.Unorm8(a.Colors[4 * k + 1]), MeshBytes.Unorm8(a.Colors[4 * k + 2]), MeshBytes.Unorm8(a.Colors[4 * k + 3]));
                mesh.SetColors(c);
            }
            // the index buffer as the file holds it, and the submeshes as ranges of it, as the game builds it
            var sec = ImportFiles.Sections(v, layout.Flags, ni);
            int io = (int)layout.Off + sec.Indices;
            var noCalc = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetIndexBufferParams(ni, big ? IndexFormat.UInt32 : IndexFormat.UInt16);
            if (big)
            {
                var idx = new uint[ni];
                for (int k = 0; k < ni; k++) idx[k] = BitConverter.ToUInt32(meshesBin, io + 4 * k);
                mesh.SetIndexBufferData(idx, 0, 0, ni, noCalc);
            }
            else
            {
                var idx = new ushort[ni];
                for (int k = 0; k < ni; k++) idx[k] = BitConverter.ToUInt16(meshesBin, io + 2 * k);
                mesh.SetIndexBufferData(idx, 0, 0, ni, noCalc);
            }
            var b = layout.Bounds;
            var bounds = new Bounds();
            bool haveBounds = b != null && b.Length == 6;
            if (haveBounds) bounds.SetMinMax(new Vector3(b[0], b[1], b[2]), new Vector3(b[3], b[4], b[5]));
            mesh.subMeshCount = layout.Sub.Count;
            for (int k = 0; k < layout.Sub.Count; k++)
            {
                var d = new SubMeshDescriptor(layout.Sub[k][0], layout.Sub[k][1], MeshTopology.Triangles) { firstVertex = 0, vertexCount = v };
                if (haveBounds) d.bounds = bounds;
                mesh.SetSubMesh(k, d, haveBounds ? noCalc : MeshUpdateFlags.DontValidateIndices);
            }
            if (haveBounds) mesh.bounds = bounds;
            else mesh.RecalculateBounds();
            // flag 64 (tangents to compute) is left as it is: the mesh keeps no tangents, so packing it again gives the
            // same bytes and the same flags. The game computes them when it loads the package.
            return mesh;
        }

        static Vector2[] Vec2(float[] f, int v)
        {
            var r = new Vector2[v];
            for (int k = 0; k < v; k++) r[k] = new Vector2(f[2 * k], f[2 * k + 1]);
            return r;
        }
    }

    /// <summary>TubeKit's texture file (docs\ITEM_PACKAGE.md, "The file formats").</summary>
    internal static class F45T
    {
        internal enum Kind
        {
            /// <summary>sRGB color without alpha</summary>
            Color,
            /// <summary>sRGB color with alpha (cutout, see-through)</summary>
            ColorAlpha,
            /// <summary>linear, the game's normal layout: y in RGB, x in alpha</summary>
            Normal,
            /// <summary>linear: occlusion in red, roughness in green, metal in blue</summary>
            Packed,
            /// <summary>sRGB emission color</summary>
            Emission,
            /// <summary>format 6: linear, a reticle's mask in both RGB and alpha, so a shader that reads either sees it</summary>
            Mask,
        }

        /// <summary>
        /// The Unity texture format a kind is written in, as the converter writes it: DXT5 where alpha matters (color
        /// with alpha, normal maps, which keep x in alpha, and a reticle's mask), DXT1 for the rest.
        /// </summary>
        internal static TextureFormat FormatOf(Kind kind) =>
            kind == Kind.ColorAlpha || kind == Kind.Normal || kind == Kind.Mask ? TextureFormat.DXT5 : TextureFormat.DXT1;

        internal static bool IsLinear(Kind kind) => kind == Kind.Normal || kind == Kind.Packed || kind == Kind.Mask;

        /// <summary>
        /// A texture file from pixels (bottom row first, as Unity's), with all mips, block compressed as the kind
        /// needs. Null, with why, when it cannot be made.
        /// </summary>
        internal static byte[] FromPixels(Color32[] pixels, int width, int height, Kind kind, out string why)
        {
            why = null;
            if (pixels == null || width < 1 || height < 1 || pixels.Length != width * height)
            { why = "its pixels do not fill a " + width + " x " + height + " picture"; return null; }
            bool linear = IsLinear(kind);
            bool keepAlpha = kind == Kind.ColorAlpha || kind == Kind.Normal || kind == Kind.Mask;
            var rgba = new byte[pixels.Length * 4];
            for (int k = 0; k < pixels.Length; k++)
            {
                rgba[4 * k] = pixels[k].r;
                rgba[4 * k + 1] = pixels[k].g;
                rgba[4 * k + 2] = pixels[k].b;
                rgba[4 * k + 3] = keepAlpha ? pixels[k].a : (byte)255;
            }
            int w = width % 4 == 0 ? width : TextureBytes.Up4(width);
            int h = height % 4 == 0 ? height : TextureBytes.Up4(height);
            if (w > 16384 || h > 16384) { why = "it is " + width + " x " + height + ", larger than 16384 on a side"; return null; }
            if (w != width || h != height) rgba = TextureBytes.Resize(rgba, width, height, w, h, !linear);
            var levels = TextureBytes.MipChain(rgba, w, h, !linear);
            var fmt = FormatOf(kind);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, levels.Length, linear);
            try
            {
                for (int i = 0; i < levels.Length; i++) tex.SetPixelData(levels[i], i);
                tex.Apply(false, false);
                EditorUtility.CompressTexture(tex, fmt, TextureCompressionQuality.Best);
                if (tex.format != fmt) { why = "Unity could not compress it to " + fmt; return null; }
                var data = tex.GetRawTextureData();
                long need = ImportFiles.ChainSize((int)fmt, w, h, levels.Length);
                if (data == null || data.LongLength != need)
                { why = "Unity's compressed data is " + (data?.Length ?? 0) + " bytes, and " + w + " x " + h + " " + fmt + " with " + levels.Length + " mips needs " + need; return null; }
                return TextureBytes.Pack((int)fmt, w, h, levels.Length, data, linear);
            }
            catch (Exception e)
            {
                why = "Unity could not compress it (" + e.Message + ")";
                return null;
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }
        }

        /// <summary>A texture from a texture file, with its mips, linear or sRGB as the file says. Null, with why.</summary>
        internal static Texture2D ToTexture(byte[] f45t, string name, out string why)
        {
            if (!ImportFiles.ReadTexture(f45t, out var h, out why)) return null;
            var fmt = (TextureFormat)h.Format;
            bool ok;
            try { ok = SystemInfo.SupportsTextureFormat(fmt); }
            catch (Exception) { ok = false; }
            if (!ok) { why = "This graphics card does not load " + ImportFiles.FormatName(h.Format) + " textures."; return null; }
            Texture2D tex = null;
            try
            {
                tex = new Texture2D(h.Width, h.Height, fmt, h.Mips, h.Linear) { name = name ?? "Texture" };
                var data = new byte[h.DataLength];
                Buffer.BlockCopy(f45t, h.DataOffset, data, 0, h.DataLength);
                tex.LoadRawTextureData(data);
                tex.wrapMode = TextureWrapMode.Repeat;
                tex.filterMode = h.Mips > 1 ? FilterMode.Trilinear : FilterMode.Bilinear;
                tex.anisoLevel = 8;
                // kept readable: the raw data stays equal to the file's, and an imported asset keeps its pixels
                tex.Apply(false, false);
                return tex;
            }
            catch (Exception e)
            {
                if (tex != null) UnityEngine.Object.DestroyImmediate(tex);
                why = "Unity did not take its data (" + e.Message + ").";
                return null;
            }
        }
    }

    internal static class WavFile
    {
        /// <summary>A 16-bit PCM WAV file of the clip. Null, with why, when the clip's samples cannot be read.</summary>
        internal static byte[] FromClip(AudioClip clip, out string why)
        {
            why = null;
            if (clip == null) { why = "it is missing"; return null; }
            if (clip.loadType != AudioClipLoadType.DecompressOnLoad)
            {
                why = "its samples cannot be read while its Load Type is " + LoadTypeName(clip.loadType) + ". Set Load Type to Decompress On Load in the clip's import settings and click Apply";
                return null;
            }
            if (clip.channels < 1 || clip.samples < 1) { why = "it has no samples"; return null; }
            if (clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            if (clip.loadState != AudioDataLoadState.Loaded)
            {
                why = "its samples are not loaded yet. Turn off Load In Background in the clip's import settings and click Apply";
                return null;
            }
            var samples = new float[(long)clip.samples * clip.channels];
            bool got;
            try { got = clip.GetData(samples, 0); }
            catch (Exception) { got = false; }
            if (!got)
            {
                why = "Unity did not give its samples. Set Load Type to Decompress On Load in the clip's import settings and click Apply";
                return null;
            }
            var wav = WavBytes.Pcm16(samples, clip.channels, clip.frequency);
            if (WavReader.Decode(wav, out string bad) == null) { why = "the game would not read it: " + bad; return null; }
            return wav;
        }

        static string LoadTypeName(AudioClipLoadType t)
        {
            switch (t)
            {
                case AudioClipLoadType.CompressedInMemory: return "Compressed In Memory";
                case AudioClipLoadType.Streaming: return "Streaming";
                default: return "Decompress On Load";
            }
        }
    }
}
