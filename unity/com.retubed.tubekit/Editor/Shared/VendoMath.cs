// COPY of src\Vendo\Backend\VendoMath.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The Vendo module's rules that need neither Unity nor the game: picture framing and composition, the squeeze for
// pictures drawn true to 3:1, picture file names and stamps, folder references and paths, and the listing state of an
// item.
// Kept free of Unity and game types (System only), so tests\vendo\ compiles this file alone and proves it offline.
//
// Pictures are RGBA bytes, 4 per pixel, rows from the bottom up, as Unity's Texture2D.GetPixels32 gives them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    /// <summary>where an item stands in the VendO, before it becomes a Feature state</summary>
    internal enum ListingState { Waiting, Listed, Off, Unavailable }

    /// <summary>one VendO folder as the path resolver sees it</summary>
    internal struct FolderNode
    {
        internal string Id;      // full content ID
        internal string Parent;  // full content ID of the parent, or null for the root
        internal string Name;    // the name the VendO shows
    }

    internal static class VendoMath
    {
        // ------------------------------------------------------------------------------------------------ pictures
        // The game's item pictures are 1024 x 512 sprites. The VendO shows them at 3:1 (the item page's header, and about
        // 2.67:1 in the list), stretched. So the game draws its items 1.5 times narrower than they are.
        internal const int IconW = 1024, IconH = 512;
        internal const float ShownAspect = 3f;
        internal const float Stretch = ShownAspect / ((float)IconW / IconH);   // 1.5
        internal const byte GroundR = 134, GroundG = 134, GroundB = 132;
        internal const float FirstFitMargin = 1.12f;

        /// <summary>the orthographic size that shows a box of half-extents hx, hy (camera space) whole at this aspect</summary>
        internal static float FirstFit(float hx, float hy, float aspect) => Math.Max(hy, hx / aspect) * FirstFitMargin;

        /// <summary>
        /// true when the picture kept no alpha (the pipeline wrote it opaque): the item is then what is not the clear
        /// color. Fewer than 1 % of the pixels below 250 alpha means keyed.
        /// </summary>
        internal static bool IsKeyed(byte[] rgba)
        {
            int n = rgba.Length / 4, partial = 0;
            for (int i = 0; i < n; i++) if (rgba[i * 4 + 3] < 250) partial++;
            return partial < n / 100;
        }

        /// <summary>the drawn item's box in pixels (x0, y0 inclusive, width, height), from the alpha or the color</summary>
        internal static bool Outline(byte[] rgba, int w, int h, out int x0, out int y0, out int width, out int height)
        {
            bool keyed = IsKeyed(rgba);
            int ax = w, ay = h, bx = -1, by = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int p = (y * w + x) * 4;
                    bool on = keyed ? (rgba[p] | rgba[p + 1] | rgba[p + 2]) > 2 : rgba[p + 3] > 8;
                    if (!on) continue;
                    if (x < ax) ax = x;
                    if (x > bx) bx = x;
                    if (y < ay) ay = y;
                    if (y > by) by = y;
                }
            bool any = bx >= ax;
            x0 = any ? ax : 0;
            y0 = any ? ay : 0;
            width = any ? bx - ax + 1 : 0;
            height = any ? by - ay + 1 : 0;
            return any;
        }

        /// <summary>
        /// The camera move and size that center the drawn outline and fill <paramref name="fill"/> of the picture's height,
        /// and at most <paramref name="fillWidth"/> of its width. shiftRight and shiftUp are in world units along the
        /// camera's right and up. size is the orthographic size the outline was drawn with.
        /// </summary>
        internal static void Refit(int x0, int y0, int bw, int bh, int w, int h, float size, float aspect, float fill, float fillWidth,
                                   out float shiftRight, out float shiftUp, out float newSize)
        {
            float uy = 2f * size / h, ux = 2f * size * aspect / w;
            float cx = (x0 + (x0 + bw - 1)) * 0.5f - (w - 1) * 0.5f, cy = (y0 + (y0 + bh - 1)) * 0.5f - (h - 1) * 0.5f;
            shiftRight = cx * ux;
            shiftUp = cy * uy;
            fill = Clamp(fill, 0.05f, 1f);
            fillWidth = Clamp(fillWidth, 0.05f, 1f);
            newSize = Math.Max(bh * uy / (2f * fill), bw * ux / (2f * aspect * fillWidth));
            if (newSize <= 0f) newSize = size;
        }

        /// <summary>
        /// the width to height ratio a square of the world has on screen when drawn with this camera aspect into a w x h
        /// picture that is shown at shownAspect. 1 means true to life.
        /// </summary>
        internal static float ShownRatioOfSquare(int w, int h, float cameraAspect, float shownAspect)
        {
            float pxW = w / (2f * cameraAspect), pxH = h / 2f;     // pixels per world unit, for an orthographic size of 1
            float shownStretch = shownAspect / ((float)w / h);
            return pxW * shownStretch / pxH;
        }

        /// <summary>
        /// The drawn item on the VendO's ground: gray (134, 134, 132) with a fine grain, a soft shadow below and to the
        /// right, and the item over it. The shadow's offset and blur are 1.5 times smaller across, because the VendO
        /// shows the picture 1.5 times wider. Returns opaque pixels.
        /// </summary>
        internal static byte[] Compose(byte[] src, int w, int h, out string how)
        {
            int n = w * h;
            var a = new float[n];
            bool keyed = IsKeyed(src);
            for (int i = 0; i < n; i++)
                a[i] = keyed ? ((src[i * 4] | src[i * 4 + 1] | src[i * 4 + 2]) > 2 ? 1f : 0f) : src[i * 4 + 3] / 255f;
            how = keyed ? "outline from the color" : "outline from the alpha";
            const int dx = 9, dy = -14, rad = 9, radX = 6;
            var sh = new float[n];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int sx = x - dx, sy = y - dy;
                    sh[y * w + x] = sx >= 0 && sy >= 0 && sx < w && sy < h ? a[sy * w + sx] : 0f;
                }
            var tmp = new float[n];
            for (int pass = 0; pass < 3; pass++)
            {
                BoxBlur(sh, tmp, w, h, radX, true);
                BoxBlur(tmp, sh, w, h, rad, false);
            }
            var outp = new byte[n * 4];
            const uint seed = 2166136261;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, p = i * 4;
                    float g = (Hash((uint)((x * 2 / 3) >> 2), (uint)(y >> 2), seed) - 0.5f) * 6f
                            + (Hash((uint)(x * 2 / 3), (uint)y, seed ^ 0x9E3779B9u) - 0.5f) * 3f;
                    float dark = 1f - 0.38f * Clamp(sh[i], 0f, 1f);
                    float br = (GroundR + g) * dark, bg = (GroundG + g) * dark, bb = (GroundB + g) * dark;
                    float ai = a[i], r, gg, bl;
                    if (keyed)
                    {
                        r = src[p] * ai + br * (1f - ai);
                        gg = src[p + 1] * ai + bg * (1f - ai);
                        bl = src[p + 2] * ai + bb * (1f - ai);
                    }
                    else
                    {
                        // premultiplied: the camera cleared to transparent black
                        r = src[p] + br * (1f - ai);
                        gg = src[p + 1] + bg * (1f - ai);
                        bl = src[p + 2] + bb * (1f - ai);
                    }
                    outp[p] = ToByte(r);
                    outp[p + 1] = ToByte(gg);
                    outp[p + 2] = ToByte(bl);
                    outp[p + 3] = 255;
                }
            return outp;
        }

        static byte ToByte(float v) => (byte)Math.Max(0, Math.Min(255, (int)Math.Round(v)));

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        static float Hash(uint x, uint y, uint s)
        {
            uint h = s ^ (x * 0x8DA6B343u) ^ (y * 0xD8163841u);
            h ^= h >> 13;
            h *= 0x5BD1E995u;
            h ^= h >> 15;
            return (h & 0xFFFF) / 65535f;
        }

        static void BoxBlur(float[] from, float[] to, int w, int h, int r, bool horizontal)
        {
            float inv = 1f / (2 * r + 1);
            if (horizontal)
                for (int y = 0; y < h; y++)
                {
                    float acc = 0f;
                    int row = y * w;
                    for (int k = -r; k <= r; k++) acc += from[row + Math.Max(0, Math.Min(w - 1, k))];
                    for (int x = 0; x < w; x++)
                    {
                        to[row + x] = acc * inv;
                        acc += from[row + Math.Min(x + r + 1, w - 1)] - from[row + Math.Max(x - r, 0)];
                    }
                }
            else
                for (int x = 0; x < w; x++)
                {
                    float acc = 0f;
                    for (int k = -r; k <= r; k++) acc += from[Math.Max(0, Math.Min(h - 1, k)) * w + x];
                    for (int y = 0; y < h; y++)
                    {
                        to[y * w + x] = acc * inv;
                        acc += from[Math.Min(y + r + 1, h - 1) * w + x] - from[Math.Max(y - r, 0) * w + x];
                    }
                }
        }

        /// <summary>the size a picture drawn true to 3:1 gets in the game's squeezed form: 1.5 times narrower, same height</summary>
        internal static void SqueezedSize(int w, int h, out int sw, out int sh)
        {
            sw = Math.Max(1, (int)Math.Round(w / Stretch));
            sh = Math.Max(1, h);
        }

        /// <summary>resamples RGBA pixels to a new size by area averaging (each output pixel is the mean of what it covers)</summary>
        internal static byte[] Resample(byte[] src, int w, int h, int nw, int nh)
        {
            var mid = new float[nw * h * 4];
            var px = new float[4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < nw; x++)
                {
                    Average(src, null, y * w * 4, 4, w, x, nw, px);
                    for (int c = 0; c < 4; c++) mid[(y * nw + x) * 4 + c] = px[c];
                }
            var outp = new byte[nw * nh * 4];
            for (int x = 0; x < nw; x++)
                for (int y = 0; y < nh; y++)
                {
                    Average(null, mid, x * 4, nw * 4, h, y, nh, px);
                    for (int c = 0; c < 4; c++) outp[(y * nw + x) * 4 + c] = ToByte(px[c]);
                }
            return outp;
        }

        /// <summary>averages source samples [i*len/count, (i+1)*len/count) along one row or column (start, stride) into dst</summary>
        static void Average(byte[] bsrc, float[] fsrc, int start, int stride, int len, int i, int count, float[] dst)
        {
            double a = (double)i * len / count, b = (double)(i + 1) * len / count;
            double s0 = 0, s1 = 0, s2 = 0, s3 = 0, wsum = 0;
            for (int k = (int)Math.Floor(a); k < Math.Ceiling(b) && k < len; k++)
            {
                double wgt = Math.Min(b, k + 1) - Math.Max(a, k);
                if (wgt <= 0) continue;
                int p = start + k * stride;
                if (bsrc != null) { s0 += wgt * bsrc[p]; s1 += wgt * bsrc[p + 1]; s2 += wgt * bsrc[p + 2]; s3 += wgt * bsrc[p + 3]; }
                else { s0 += wgt * fsrc[p]; s1 += wgt * fsrc[p + 1]; s2 += wgt * fsrc[p + 2]; s3 += wgt * fsrc[p + 3]; }
                wsum += wgt;
            }
            if (wsum <= 0) wsum = 1;
            dst[0] = (float)(s0 / wsum);
            dst[1] = (float)(s1 / wsum);
            dst[2] = (float)(s2 / wsum);
            dst[3] = (float)(s3 / wsum);
        }

        // ------------------------------------------------------------------------------------------------ picture files
        /// <summary>
        /// The pattern of the picture files TubeKit writes into a mod's cache folder: <c>vendo_*.png</c> at its top. The
        /// Tasks module's cache check skips files of this pattern (CacheOptions.RunTimeFiles), so a drawn picture is never
        /// taken for converted data.
        /// </summary>
        internal const string RunTimePattern = "vendo_*.png";

        /// <summary>an ID as it may stand in a file name</summary>
        internal static string SafeFilePart(string id) => Regex.Replace(string.IsNullOrEmpty(id) ? "item" : id, "[^A-Za-z0-9_.-]", "_");

        /// <summary>
        /// The full path of an item's drawn picture: <paramref name="option"/> as given when it is a full path, in the cache
        /// folder when it is a plain name, else <c>vendo_&lt;item id&gt;.png</c> in the cache folder.
        /// </summary>
        internal static string IconFilePath(string cacheFolder, string itemId, string option)
        {
            if (!string.IsNullOrEmpty(option))
                return Path.IsPathRooted(option) ? option : Path.Combine(cacheFolder ?? "", option);
            return Path.Combine(cacheFolder ?? "", "vendo_" + SafeFilePart(itemId) + ".png");
        }

        /// <summary>true for a file name at the top of a cache folder that matches <see cref="RunTimePattern"/></summary>
        internal static bool IsRunTimePicture(string relative)
        {
            if (string.IsNullOrEmpty(relative)) return false;
            var r = relative.Replace('\\', '/').TrimStart('/');
            return r.IndexOf('/') < 0 && r.Length >= "vendo_.png".Length
                   && r.StartsWith("vendo_", StringComparison.OrdinalIgnoreCase) && r.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// true when a picture kept at this path can never be taken for converted data of the cache folder: it is outside
        /// the folder, or at its top and named as a run-time picture
        /// </summary>
        internal static bool IsSkippedByCacheCheck(string cacheFolder, string picturePath)
        {
            if (string.IsNullOrEmpty(cacheFolder) || string.IsNullOrEmpty(picturePath)) return false;
            string full = Path.GetFullPath(picturePath), folder = Path.GetFullPath(cacheFolder).TrimEnd('\\', '/');
            string dir = (Path.GetDirectoryName(full) ?? "").TrimEnd('\\', '/');
            if (string.Equals(dir, folder, StringComparison.OrdinalIgnoreCase)) return IsRunTimePicture(Path.GetFileName(full));
            bool below = full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            return !below;
        }

        // ------------------------------------------------------------------------------------------------ picture stamps
        // A package item's drawn picture carries a stamp of what drew it (TubeKit's build and the package's files) in a
        // PNG text chunk. A kept picture whose stamp is not the item's own now was drawn from an earlier version of the
        // item, and is drawn again. The cache folder outlives updates, so without it a picture never follows its item.
        internal const string StampKey = "TubeKit picture of";

        /// <summary>the stamp of the parts that draw a picture: 16 hex digits of their SHA-256, in order</summary>
        internal static string Stamp(IEnumerable<string> parts)
        {
            var sb = new StringBuilder();
            foreach (var p in parts) sb.Append(p ?? "").Append('\n');
            using (var sha = System.Security.Cryptography.SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString()));
                var hex = new StringBuilder();
                for (int i = 0; i < 8; i++) hex.Append(h[i].ToString("x2"));
                return hex.ToString();
            }
        }

        /// <summary>
        /// the stamp of a package item's picture: the item, TubeKit's build, and the name, size, and time of every file
        /// of the package folder (its items.json, model, and textures)
        /// </summary>
        internal static string PackageStamp(string folder, string itemId, string build)
        {
            var parts = new List<string> { itemId, "TubeKit " + build };
            try
            {
                string root = Path.GetFullPath(folder);
                var files = new List<string>(Directory.GetFiles(root, "*", SearchOption.AllDirectories));
                files.Sort(StringComparer.Ordinal);
                foreach (var f in files)
                {
                    var fi = new FileInfo(f);
                    parts.Add(f.Substring(root.Length) + "|" + fi.Length + "|" + fi.LastWriteTimeUtc.Ticks);
                }
            }
            catch (Exception e) { parts.Add(folder + " " + e.GetType().Name); }
            return Stamp(parts);
        }

        static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        /// <summary>the PNG with a text chunk StampKey = stamp right after its header chunk. Null when it is not a PNG</summary>
        internal static byte[] WithStamp(byte[] png, string stamp)
        {
            if (!IsPng(png) || png.Length < 33) return null;
            int headerLength = ReadInt(png, 8);
            if (headerLength < 0 || 20 + headerLength > png.Length) return null;
            int afterHeader = 20 + headerLength;
            var data = Encoding.ASCII.GetBytes(StampKey + "\0" + (stamp ?? ""));
            var chunk = new byte[12 + data.Length];
            WriteInt(chunk, 0, data.Length);
            chunk[4] = (byte)'t'; chunk[5] = (byte)'E'; chunk[6] = (byte)'X'; chunk[7] = (byte)'t';
            Array.Copy(data, 0, chunk, 8, data.Length);
            WriteInt(chunk, 8 + data.Length, (int)Crc32(chunk, 4, 4 + data.Length));
            var outp = new byte[png.Length + chunk.Length];
            Array.Copy(png, 0, outp, 0, afterHeader);
            Array.Copy(chunk, 0, outp, afterHeader, chunk.Length);
            Array.Copy(png, afterHeader, outp, afterHeader + chunk.Length, png.Length - afterHeader);
            return outp;
        }

        /// <summary>the stamp a PNG carries (its first text chunk StampKey), or null</summary>
        internal static string StampOf(byte[] png)
        {
            if (!IsPng(png)) return null;
            int at = 8;
            while (at + 12 <= png.Length)
            {
                int len = ReadInt(png, at);
                if (len < 0 || at + 12 + len > png.Length) return null;
                string type = Encoding.ASCII.GetString(png, at + 4, 4);
                if (type == "IDAT" || type == "IEND") return null;
                if (type == "tEXt")
                {
                    var text = Encoding.ASCII.GetString(png, at + 8, len);
                    int zero = text.IndexOf('\0');
                    if (zero > 0 && text.Substring(0, zero) == StampKey) return text.Substring(zero + 1);
                }
                at += 12 + len;
            }
            return null;
        }

        static bool IsPng(byte[] b)
        {
            if (b == null || b.Length < PngSignature.Length) return false;
            for (int i = 0; i < PngSignature.Length; i++) if (b[i] != PngSignature[i]) return false;
            return true;
        }

        static int ReadInt(byte[] b, int at) => (b[at] << 24) | (b[at + 1] << 16) | (b[at + 2] << 8) | b[at + 3];

        static void WriteInt(byte[] b, int at, int v)
        {
            b[at] = (byte)(v >> 24); b[at + 1] = (byte)(v >> 16); b[at + 2] = (byte)(v >> 8); b[at + 3] = (byte)v;
        }

        /// <summary>the PNG chunk CRC (ISO 3309) of count bytes from start</summary>
        internal static uint Crc32(byte[] b, int start, int count)
        {
            uint c = 0xFFFFFFFFu;
            for (int i = start; i < start + count; i++)
            {
                c ^= b[i];
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }
            return c ^ 0xFFFFFFFFu;
        }

        // ------------------------------------------------------------------------------------------------ folders and IDs
        internal const string GameModule = "footlong.base";
        internal const string FolderPrefix = "extref://" + GameModule + "/ItemSpawnerFolder/";
        internal const string RootFolder = FolderPrefix + "Root";
        internal const string ToolsAndToys = FolderPrefix + "ToolsAndToys";

        /// <summary>a game folder's full content ID from "ToolsAndToys", "Props/Target", or a full ID</summary>
        internal static string GameFolderId(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            id = id.Trim();
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            return FolderPrefix + id.Trim('/');
        }

        /// <summary>a game item's full content ID from "Laser_Nstar" or a full ID (the game's items have no kind segment)</summary>
        internal static string GameItemId(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            id = id.Trim();
            if (id.StartsWith("extref://", StringComparison.Ordinal)) return id;
            return "extref://" + GameModule + "/" + id;
        }

        /// <summary>the part after the last "/" of a content ID</summary>
        internal static string Tail(string contentId)
        {
            if (string.IsNullOrEmpty(contentId)) return "";
            int i = contentId.LastIndexOf('/');
            return i >= 0 ? contentId.Substring(i + 1) : contentId;
        }

        static readonly Regex modId = new Regex("^[A-Za-z0-9_]+$");

        /// <summary>true for an ID a mod chooses: letters, digits, and underscores</summary>
        internal static bool IsModId(string id) => !string.IsNullOrEmpty(id) && modId.IsMatch(id);

        /// <summary>letters and digits only, for an ID made from a shown name ("Tools and Toys" gives "ToolsandToys")</summary>
        internal static string Compact(string name)
        {
            var sb = new StringBuilder();
            foreach (var c in name ?? "") if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9')) sb.Append(c);
            return sb.Length > 0 ? sb.ToString() : "Folder";
        }

        /// <summary>a folder path split into its names: "Tools and Toys / My Mod" gives "Tools and Toys", "My Mod"</summary>
        internal static List<string> SplitPath(string path)
        {
            var list = new List<string>();
            foreach (var part in (path ?? "").Replace('\\', '/').Split('/'))
            {
                var p = part.Trim();
                if (p.Length > 0) list.Add(p);
            }
            return list;
        }

        /// <summary>
        /// Walks a folder path from the root. Each name matches a child folder by its shown name, by the last part of its
        /// ID, or by its letters and digits, in any case. Returns the deepest folder found (the root when none) and the
        /// names still missing below it.
        /// </summary>
        internal static string ResolvePath(string path, IList<FolderNode> folders, string root, out List<string> missing)
        {
            var names = SplitPath(path);
            missing = new List<string>();
            string current = root;
            int i = 0;
            for (; i < names.Count; i++)
            {
                string found = null;
                foreach (var f in folders)
                {
                    if (f.Parent != current) continue;
                    if (string.Equals(f.Name, names[i], StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Tail(f.Id), names[i], StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(Compact(f.Name), Compact(names[i]), StringComparison.OrdinalIgnoreCase))
                    {
                        found = f.Id;
                        break;
                    }
                }
                if (found == null) break;
                current = found;
            }
            for (; i < names.Count; i++) missing.Add(names[i]);
            return current;
        }

        /// <summary>the content ID TubeKit gives a folder it creates for a path: the path's names compacted, under the mod's module</summary>
        internal static string PathFolderId(string contentModule, IList<string> namesFromRoot)
        {
            var parts = new List<string>();
            foreach (var n in namesFromRoot) parts.Add(Compact(n));
            return "extref://" + contentModule + "/ItemSpawnerFolder/Path/" + string.Join("/", parts.ToArray());
        }

        /// <summary>the folders' shown names from the root down to this folder, " > " between them, for a log line</summary>
        internal static string ShownPath(string id, IList<FolderNode> folders, string root)
        {
            var parts = new List<string>();
            int guard = 0;
            while (id != null && id != root && guard++ < 32)
            {
                FolderNode? node = null;
                foreach (var f in folders) if (f.Id == id) { node = f; break; }
                if (node == null) { parts.Insert(0, Tail(id)); break; }
                parts.Insert(0, node.Value.Name);
                id = node.Value.Parent;
            }
            return string.Join(" > ", parts.ToArray());
        }

        // ------------------------------------------------------------------------------------------------ the listing state
        /// <summary>
        /// Where an item or folder stands. The reasons win in this order: the module, the mod being off, the definition,
        /// the content system, AvailableWhen (null when it threw), its content ID, its folders.
        /// </summary>
        internal static ListingState Decide(string moduleProblem, bool contentUp, string modOffReason, string definitionProblem,
                                            bool? availableWhen, string idTakenBy, bool foldersFound, string folderList, out string reason)
        {
            if (moduleProblem != null) { reason = moduleProblem; return ListingState.Unavailable; }
            if (modOffReason != null) { reason = "the mod is off: " + modOffReason; return ListingState.Off; }
            if (definitionProblem != null) { reason = definitionProblem; return ListingState.Unavailable; }
            if (!contentUp) { reason = "the game's content system is not up yet"; return ListingState.Waiting; }
            if (availableWhen == null) { reason = "its AvailableWhen check failed"; return ListingState.Off; }
            if (availableWhen == false) { reason = "its AvailableWhen check is false"; return ListingState.Off; }
            if (idTakenBy != null) { reason = "its content ID is taken by " + idTakenBy; return ListingState.Unavailable; }
            if (!foldersFound) { reason = "none of its folders exists in this game build (" + folderList + ")"; return ListingState.Unavailable; }
            reason = "";
            return ListingState.Listed;
        }

        /// <summary>what is wrong with an item definition, or null</summary>
        internal static string CheckItem(string id, string name, bool hasSpawn, string contentId)
        {
            if (!IsModId(id)) return "its ID '" + (id ?? "") + "' must be letters, digits, and underscores";
            if (string.IsNullOrEmpty(name)) return "it has no name";
            if (!hasSpawn) return "it has no Spawn routine";
            if (!IsContentId(contentId)) return "its content ID '" + (contentId ?? "") + "' is not of the form extref://<module>/<kind>/<id>";
            return null;
        }

        /// <summary>what is wrong with a folder definition, or null</summary>
        internal static string CheckFolder(string id, string name, bool hasParent, string contentId)
        {
            if (!IsModId(id)) return "its ID '" + (id ?? "") + "' must be letters, digits, and underscores";
            if (string.IsNullOrEmpty(name)) return "it has no name";
            if (!hasParent) return "it has no parent folder";
            if (!IsContentId(contentId)) return "its content ID '" + (contentId ?? "") + "' is not of the form extref://<module>/<kind>/<id>";
            return null;
        }

        /// <summary>extref://module/kind/id, with a dot in the module (the content system needs one)</summary>
        internal static bool IsContentId(string id)
        {
            if (string.IsNullOrEmpty(id) || !id.StartsWith("extref://", StringComparison.Ordinal)) return false;
            var parts = id.Substring(9).Split('/');
            if (parts.Length < 3 || parts[0].IndexOf('.') < 0) return false;
            foreach (var p in parts) if (p.Length == 0) return false;
            return true;
        }

        /// <summary>the item's mass in grams for the game, at least 1 g; a missing or bad value is 1 kg</summary>
        internal static float Grams(float kg) => float.IsNaN(kg) || float.IsInfinity(kg) || kg <= 0f ? 1000f : Math.Max(1f, kg * 1000f);
    }
}
