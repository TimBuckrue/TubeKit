// Reads what a bundle file says about itself before Unity loads it, with no Unity type (tests\bundles\ runs it on .NET):
// its signature, the Unity version that built it, and the build target of its first serialized file. A clear reason
// for "built with another Unity" or "built for another platform" comes from here, not from Unity's error text.
//
// The UnityFS layout (all big-endian): signature "UnityFS\0", uint32 version, "5.x.x\0", the Unity revision
// ("6000.3.3f1\0"), int64 size, uint32 compressed and uncompressed size of the blocks info, uint32 flags. From version 7
// the header is padded to 16 bytes. Flags: 0x3F the blocks info's compression (0 none, 1 LZMA, 2 and 3 LZ4), 0x80 the
// blocks info sits at the end of the file, 0x200 the data starts on a 16-byte boundary. The blocks info: a 16-byte hash,
// int32 block count, per block uint32 uncompressed size, uint32 compressed size, uint16 flags (compression in 0x3F),
// int32 node count, per node int64 offset, int64 size, uint32 flags (4 = serialized file), the path. A serialized file
// starts with uint32 metadata size, uint32 file size, uint32 version, uint32 data offset (big-endian), from version 9 an
// endianness byte and 3 reserved bytes, from version 22 uint32, int64, int64, int64. Its metadata (little-endian when
// the endianness byte is 0) starts with the Unity version string and, from version 8, the int32 build target.
// LZMA-compressed data blocks are not read: the build target is then unknown, and Unity's own load decides.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    internal sealed class BundleHeader
    {
        internal const int StandaloneWindows64 = 19;

        /// <summary>"UnityFS", "UnityWeb", "UnityRaw", or what the file starts with</summary>
        internal string Signature = "";
        internal bool IsUnityFS;
        internal bool IsBundle;
        internal int FormatVersion;
        /// <summary>the Unity version that built it, such as "6000.3.3f1", or null when the build left it out</summary>
        internal string UnityRevision;
        /// <summary>the build target (Unity's BuildTarget number), or -1 when unknown</summary>
        internal int Platform = -1;
        /// <summary>why the deeper read stopped, for a debug line, or null</summary>
        internal string Note;

        internal static string PlatformName(int target)
        {
            switch (target)
            {
                case 2: return "macOS";
                case 5: return "32-bit Windows (StandaloneWindows)";
                case 9: return "iOS";
                case 13: return "Android";
                case 19: return "StandaloneWindows64";
                case 20: return "WebGL";
                case 21: return "the Windows Store";
                case 24: return "Linux";
                case 31: return "PlayStation 4";
                case 33: return "Xbox One";
                case 37: return "tvOS";
                case 38: return "Nintendo Switch";
                case 44: return "PlayStation 5";
                default: return "build target " + target;
            }
        }

        internal static BundleHeader Read(string path)
        {
            var h = new BundleHeader();
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    h.Parse(fs);
            }
            catch (Exception e)
            {
                h.Note = e.GetType().Name + ": " + e.Message;
            }
            return h;
        }

        void Parse(Stream s)
        {
            var r = new BigReader(s);
            Signature = r.CString(16);
            IsUnityFS = Signature == "UnityFS";
            IsBundle = IsUnityFS || Signature == "UnityWeb" || Signature == "UnityRaw" || Signature == "UnityArchive";
            if (!IsBundle) return;
            FormatVersion = (int)r.U32();
            r.CString(32);                       // "5.x.x"
            var rev = r.CString(64);
            UnityRevision = string.IsNullOrEmpty(rev) || rev == "0.0.0" ? null : rev;
            if (!IsUnityFS) return;
            r.I64();                             // size
            uint cInfo = r.U32(), uInfo = r.U32(), flags = r.U32();
            if (FormatVersion >= 7) r.Align(16);
            long infoAt = (flags & 0x80) != 0 ? s.Length - cInfo : s.Position;
            if (cInfo > 16 * 1024 * 1024 || uInfo > 64 * 1024 * 1024) { Note = "blocks info too large"; return; }
            s.Position = infoAt;
            var packed = r.Bytes((int)cInfo);
            var info = Unpack(packed, (int)uInfo, (int)(flags & 0x3F));
            if (info == null) { Note = "blocks info compressed with LZMA"; return; }
            long dataAt = infoAt + cInfo;
            if ((flags & 0x80) != 0)
            {
                // the data follows the header
                s.Position = 0;
                var r2 = new BigReader(s);
                r2.CString(16); r2.U32(); r2.CString(32); r2.CString(64); r2.I64(); r2.U32(); r2.U32(); r2.U32();
                if (FormatVersion >= 7) r2.Align(16);
                dataAt = s.Position;
            }
            if ((flags & 0x200) != 0) dataAt = (dataAt + 15) & ~15L;

            var ir = new BigReader(new MemoryStream(info));
            ir.Bytes(16);
            int blockCount = ir.I32();
            if (blockCount < 0 || blockCount > 1000000) { Note = "bad block count"; return; }
            var blocks = new List<(uint u, uint c, int f)>();
            for (int i = 0; i < blockCount; i++) blocks.Add((ir.U32(), ir.U32(), ir.U16()));
            int nodeCount = ir.I32();
            long nodeOffset = -1;
            for (int i = 0; i < nodeCount; i++)
            {
                long off = ir.I64();
                ir.I64();
                uint nf = ir.U32();
                ir.CString(1024);
                if (nodeOffset < 0 && (nf & 4) != 0) nodeOffset = off;
            }
            if (nodeOffset < 0) { Note = "no serialized file in the bundle"; return; }

            // unpack blocks until 4 KB past the serialized file's start
            var stream = new MemoryStream();
            long need = nodeOffset + 4096, packedAt = dataAt;
            foreach (var b in blocks)
            {
                if (stream.Length >= need) break;
                s.Position = packedAt;
                var raw = r.Bytes((int)b.c);
                packedAt += b.c;
                var un = Unpack(raw, (int)b.u, b.f & 0x3F);
                if (un == null) { Note = "data compressed with LZMA"; return; }
                stream.Write(un, 0, un.Length);
            }
            if (stream.Length < nodeOffset + 48) { Note = "the serialized file is cut short"; return; }
            stream.Position = nodeOffset;
            var sr = new BigReader(stream);
            sr.U32(); sr.U32();
            uint version = sr.U32();
            sr.U32();
            bool big = false;
            if (version >= 9) { big = sr.U8() != 0; sr.Bytes(3); }
            if (version >= 22) { sr.U32(); sr.I64(); sr.I64(); sr.I64(); }
            if (version < 8) { Note = "serialized file version " + version; return; }
            sr.CString(64);
            int target = sr.I32();
            if (!big) target = (int)Swap((uint)target);
            Platform = target;
        }

        static uint Swap(uint v) => (v >> 24) | ((v >> 8) & 0xFF00) | ((v << 8) & 0xFF0000) | (v << 24);

        static byte[] Unpack(byte[] packed, int size, int compression)
        {
            switch (compression)
            {
                case 0: return packed;
                case 2:
                case 3: return Lz4(packed, size);
                default: return null;
            }
        }

        /// <summary>an LZ4 block (no frame) into exactly size bytes</summary>
        internal static byte[] Lz4(byte[] src, int size)
        {
            var dst = new byte[size];
            int si = 0, di = 0;
            while (si < src.Length)
            {
                int token = src[si++];
                int lit = token >> 4;
                if (lit == 15) { int b; do { b = src[si++]; lit += b; } while (b == 255); }
                if (di + lit > size || si + lit > src.Length) throw new InvalidDataException("LZ4 literals out of range");
                Buffer.BlockCopy(src, si, dst, di, lit);
                si += lit;
                di += lit;
                if (si >= src.Length) break;
                int off = src[si] | (src[si + 1] << 8);
                si += 2;
                if (off == 0 || off > di) throw new InvalidDataException("LZ4 offset out of range");
                int len = token & 15;
                if (len == 15) { int b; do { b = src[si++]; len += b; } while (b == 255); }
                len += 4;
                if (di + len > size) throw new InvalidDataException("LZ4 match out of range");
                for (int k = 0; k < len; k++, di++) dst[di] = dst[di - off];
            }
            if (di != size) throw new InvalidDataException("LZ4 size mismatch");
            return dst;
        }

        sealed class BigReader
        {
            readonly Stream s;
            internal BigReader(Stream s) { this.s = s; }

            internal byte[] Bytes(int n)
            {
                var b = new byte[n];
                int got = 0;
                while (got < n)
                {
                    int k = s.Read(b, got, n - got);
                    if (k <= 0) throw new EndOfStreamException();
                    got += k;
                }
                return b;
            }

            internal int U8() { int b = s.ReadByte(); if (b < 0) throw new EndOfStreamException(); return b; }
            internal int U16() { var b = Bytes(2); return (b[0] << 8) | b[1]; }
            internal uint U32() { var b = Bytes(4); return ((uint)b[0] << 24) | ((uint)b[1] << 16) | ((uint)b[2] << 8) | b[3]; }
            internal int I32() => (int)U32();
            internal long I64() { long hi = U32(), lo = U32(); return (hi << 32) | lo; }

            internal string CString(int max)
            {
                var sb = new StringBuilder();
                for (int i = 0; i < max; i++)
                {
                    int b = s.ReadByte();
                    if (b <= 0) break;
                    sb.Append((char)b);
                }
                return sb.ToString();
            }

            internal void Align(int n)
            {
                long p = s.Position, a = (p + n - 1) / n * n;
                s.Position = a;
            }
        }
    }
}
