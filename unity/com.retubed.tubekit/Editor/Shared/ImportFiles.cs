// COPY of src\Import\Backend\ImportFiles.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The converted file formats, read without Unity: texture files (F45T), cubemap files (F45C), mesh blobs, safe paths
// inside a package or cache folder, and the origin marker the converter writes. Kept free of Unity types so the
// offline test (tests\import\ImportFilesTest.cs) compiles it alone. Writers: python\tubekit_py\unity\textures.py and
// meshes.py. Owner: the Import module.
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    internal static class ImportFiles
    {
        internal const int F_NORMALS = 1, F_TANGENTS = 2, F_UV0 = 4, F_UV1 = 8, F_IDX32 = 16, F_COLOR = 32, F_RECALC_TAN = 64, F_SKIN = 128;
        internal const int KnownFlags = F_NORMALS | F_TANGENTS | F_UV0 | F_UV1 | F_IDX32 | F_COLOR | F_RECALC_TAN;
        internal const int TextureHeaderSize = 28, CubemapHeaderSize = 24;
        /// <summary>the largest file a reader takes (a texture of 16384 x 16384 RGBA32 with mips is about 1.4 GB)</summary>
        internal const long MaxFile = 1L << 31;

        internal struct TexHeader
        {
            public int Version, Width, Height, Format, Mips, DataLength, DataOffset;
            public bool Linear;
        }

        internal struct CubeHeader
        {
            public int Version, Size, Format, Mips, FaceBytes, DataOffset;
            public bool Linear;
        }

        internal struct MeshSections
        {
            public int Normals, Tangents, Uv0, Uv1, Colors, Indices, Length;
        }

        /// <summary>the Unity format's name, for messages</summary>
        internal static string FormatName(int fmt)
        {
            switch (fmt)
            {
                case 1: return "Alpha8";
                case 3: return "RGB24";
                case 4: return "RGBA32";
                case 10: return "DXT1";
                case 12: return "DXT5";
                case 24: return "BC6H";
                case 25: return "BC7";
                case 26: return "BC4";
                case 27: return "BC5";
                default: return "format " + fmt;
            }
        }

        /// <summary>bytes of one mip level, or -1 for a format the files never hold</summary>
        internal static long LevelSize(int fmt, int w, int h)
        {
            long bw = Math.Max(1, w), bh = Math.Max(1, h);
            switch (fmt)
            {
                case 10: case 26: return ((bw + 3) / 4) * ((bh + 3) / 4) * 8;
                case 12: case 24: case 25: case 27: return ((bw + 3) / 4) * ((bh + 3) / 4) * 16;
                case 1: return bw * bh;
                case 3: return bw * bh * 3;
                case 4: return bw * bh * 4;
                default: return -1;
            }
        }

        internal static long ChainSize(int fmt, int w, int h, int mips)
        {
            long n = 0;
            for (int i = 0; i < mips; i++)
            {
                long s = LevelSize(fmt, w >> i, h >> i);
                if (s < 0) return -1;
                n += s;
            }
            return n;
        }

        internal static int FullMips(int w, int h)
        {
            int n = 1, m = Math.Max(w, h);
            while (m > 1) { m >>= 1; n++; }
            return n;
        }

        static uint U32(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
        static int U16(byte[] b, int o) => b[o] | b[o + 1] << 8;

        /// <summary>a texture file's header, checked against its data. False with the reason in one sentence.</summary>
        internal static bool ReadTexture(byte[] b, out TexHeader h, out string why)
        {
            h = default;
            if (b == null || b.Length < TextureHeaderSize) { why = "It is not a converted texture file: it is too short."; return false; }
            if (b[0] != (byte)'F' || b[1] != (byte)'4' || b[2] != (byte)'5' || b[3] != (byte)'T') { why = "It is not a converted texture file."; return false; }
            h.Version = U16(b, 4);
            h.Linear = (U16(b, 6) & 1) != 0;
            uint w = U32(b, 8), hh = U32(b, 12), fmt = U32(b, 16), mips = U32(b, 20), len = U32(b, 24);
            if (h.Version != 1) { why = $"It is texture file version {h.Version}. This TubeKit reads version 1."; return false; }
            if (w < 1 || hh < 1 || w > 16384 || hh > 16384) { why = $"Its size {w} x {hh} is not one a texture can have."; return false; }
            h.Width = (int)w; h.Height = (int)hh; h.Format = (int)fmt; h.Mips = (int)mips; h.DataOffset = TextureHeaderSize;
            if (mips < 1 || mips > FullMips(h.Width, h.Height)) { why = $"Its mip count {mips} does not fit a {w} x {hh} texture."; return false; }
            long need = ChainSize(h.Format, h.Width, h.Height, h.Mips);
            if (need < 0) { why = $"Its {FormatName(h.Format)} is not a format the converter writes."; return false; }
            if (len != need) { why = $"Its data is {len} bytes, and {w} x {hh} {FormatName(h.Format)} with {mips} mips needs {need}."; return false; }
            if ((long)TextureHeaderSize + len > b.Length) { why = "The file is cut short."; return false; }
            h.DataLength = (int)len;
            why = null;
            return true;
        }

        /// <summary>a cubemap file's header, checked against its data. False with the reason.</summary>
        internal static bool ReadCubemap(byte[] b, out CubeHeader h, out string why)
        {
            h = default;
            if (b == null || b.Length < CubemapHeaderSize) { why = "It is not a converted cubemap file: it is too short."; return false; }
            if (b[0] != (byte)'F' || b[1] != (byte)'4' || b[2] != (byte)'5' || b[3] != (byte)'C') { why = "It is not a converted cubemap file."; return false; }
            h.Version = U16(b, 4);
            h.Linear = (U16(b, 6) & 1) != 0;
            uint size = U32(b, 8), fmt = U32(b, 12), mips = U32(b, 16), per = U32(b, 20);
            if (h.Version != 1) { why = $"It is cubemap file version {h.Version}. This TubeKit reads version 1."; return false; }
            if (size < 1 || size > 16384) { why = $"Its face size {size} is not one a cubemap can have."; return false; }
            h.Size = (int)size; h.Format = (int)fmt; h.Mips = (int)mips; h.DataOffset = CubemapHeaderSize;
            if (mips < 1 || mips > FullMips(h.Size, h.Size)) { why = $"Its mip count {mips} does not fit a {size} cubemap."; return false; }
            long need = ChainSize(h.Format, h.Size, h.Size, h.Mips);
            if (need < 0) { why = $"Its {FormatName(h.Format)} is not a format the converter writes."; return false; }
            if (per != need) { why = $"Each face is {per} bytes, and {size} {FormatName(h.Format)} with {mips} mips needs {need}."; return false; }
            if (CubemapHeaderSize + 6L * per > b.Length) { why = "The file is cut short."; return false; }
            h.FaceBytes = (int)per;
            why = null;
            return true;
        }

        /// <summary>where each section of a mesh blob starts, relative to the blob, and the blob's length</summary>
        internal static MeshSections Sections(int v, int flags, int indices)
        {
            var s = new MeshSections { Normals = -1, Tangents = -1, Uv0 = -1, Uv1 = -1, Colors = -1 };
            long o = 12L * v;
            if ((flags & F_NORMALS) != 0) { s.Normals = (int)o; o += 4L * v; }
            if ((flags & F_TANGENTS) != 0) { s.Tangents = (int)o; o += 4L * v; }
            if ((flags & F_UV0) != 0) { s.Uv0 = (int)o; o += 8L * v; }
            if ((flags & F_UV1) != 0) { s.Uv1 = (int)o; o += 8L * v; }
            if ((flags & F_COLOR) != 0) { s.Colors = (int)o; o += 4L * v; }
            s.Indices = (int)o;
            o += (long)indices * ((flags & F_IDX32) != 0 ? 4 : 2);
            s.Length = (int)Math.Min(int.MaxValue, o);
            return s;
        }

        /// <summary>
        /// Checks a mesh blob at <paramref name="offset"/> of <paramref name="bin"/> against its layout: the flags,
        /// the length, the submeshes, and every index below the vertex count. False with the reason.
        /// </summary>
        internal static bool CheckMesh(byte[] bin, int offset, int length, int v, int indices, int flags, int[][] subs,
                                       out MeshSections s, out string why)
        {
            s = default;
            if (bin == null) { why = "There is no mesh data."; return false; }
            if ((flags & F_SKIN) != 0) { why = "It is a skinned mesh, which this TubeKit does not read."; return false; }
            if ((flags & ~KnownFlags) != 0) { why = $"Its flags {flags} hold a part this TubeKit does not know."; return false; }
            if (v < 1 || indices < 1) { why = "It has no vertices or no indices."; return false; }
            if (v > 65536 && (flags & F_IDX32) == 0) { why = $"It has {v} vertices but 16-bit indices."; return false; }
            if (offset < 0 || length < 0 || (long)offset + length > bin.Length) { why = "Its data reaches past the end of the file."; return false; }
            s = Sections(v, flags, indices);
            if (s.Length > length) { why = $"Its data is {length} bytes, and its layout needs {s.Length}."; return false; }
            if (subs == null || subs.Length == 0) { why = "It has no submeshes."; return false; }
            foreach (var sm in subs)
            {
                if (sm == null || sm.Length != 2 || sm[0] < 0 || sm[1] < 0 || (long)sm[0] + sm[1] > indices || sm[1] % 3 != 0)
                { why = "A submesh is outside its indices or is not whole triangles."; return false; }
            }
            int io = offset + s.Indices;
            bool big = (flags & F_IDX32) != 0;
            for (int i = 0; i < indices; i++)
            {
                long x = big ? U32(bin, io + i * 4) : U16(bin, io + i * 2);
                if (x >= v) { why = $"Index {i} is {x}, not below its {v} vertices."; return false; }
            }
            why = null;
            return true;
        }

        /// <summary>
        /// The full path of a file named relative to a folder (forward or back slashes), or null with the reason when
        /// the name is empty, absolute, or leaves the folder.
        /// </summary>
        internal static string InFolder(string folder, string relative, out string why)
        {
            why = null;
            if (string.IsNullOrEmpty(folder)) { why = "No folder was given."; return null; }
            if (string.IsNullOrEmpty(relative)) { why = "No file name was given."; return null; }
            var rel = relative.Replace('\\', '/');
            if (rel.StartsWith("/") || rel.Contains(":") || Array.IndexOf(rel.Split('/'), "..") >= 0)
            { why = $"The name {relative} leaves its folder."; return null; }
            string root = Path.GetFullPath(folder).TrimEnd('\\', '/');
            string full = Path.GetFullPath(Path.Combine(root, rel.Replace('/', Path.DirectorySeparatorChar)));
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            { why = $"The name {relative} leaves its folder."; return null; }
            return full;
        }

        /// <summary>A file of a folder, read whole. Null with the reason in one sentence. Safe on any thread.</summary>
        internal static byte[] Read(string folder, string relative, out string why)
        {
            string p = InFolder(folder, relative, out why);
            if (p == null) return null;
            try
            {
                var fi = new FileInfo(p);
                if (!fi.Exists) { why = $"The file {relative} is missing."; return null; }
                if (fi.Length > MaxFile) { why = $"The file {relative} is too large to read."; return null; }
                return File.ReadAllBytes(p);
            }
            catch (Exception e) { why = $"The file {relative} could not be read ({e.Message})."; return null; }
        }

        internal const string OriginMarker = "tubekit.origin.json";

        /// <summary>
        /// The converter's origin marker of a folder: whether it has one, and whether it says the folder may be
        /// shipped. A folder converted from content that is not the mod author's own says false: it belongs in a
        /// player's cache, made at first start, never in a mod's own folder.
        /// </summary>
        internal static bool ReadOrigin(string folder, out bool shippable, out string reason)
        {
            shippable = true;
            reason = null;
            try
            {
                string p = Path.Combine(folder, OriginMarker);
                if (!File.Exists(p)) return false;
                string t = File.ReadAllText(p);
                var m = Regex.Match(t, "\"shippable\"\\s*:\\s*(true|false)");
                shippable = m.Success && m.Groups[1].Value == "true";
                var r = Regex.Match(t, "\"reason\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
                reason = r.Success ? Regex.Unescape(r.Groups[1].Value) : null;
                return true;
            }
            catch (Exception e)
            {
                shippable = false;
                reason = "Its origin marker could not be read (" + e.Message + ").";
                return true;
            }
        }

        /// <summary>
        /// True when a folder inside the game's plugins holds converted content the converter marked as not
        /// shippable: a sign that someone shipped it. The reader still loads it, with one warning.
        /// </summary>
        internal static bool ShippedButNotShippable(string folder, string pluginsRoot)
        {
            if (!ReadOrigin(folder, out bool ok, out _) || ok || string.IsNullOrEmpty(pluginsRoot)) return false;
            string f = Path.GetFullPath(folder), r = Path.GetFullPath(pluginsRoot).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
            return f.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }
    }
}
