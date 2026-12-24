// UV layout pictures: every triangle's edges of one or more meshes drawn in black, 1 pixel wide, on a clear background,
// for an author to paint over. A glove's (GloveLayout) and a skin's (SkinLayout) are drawn here. The pictures hold no
// texture of the game: lines only. They are written to the project's UserSettings\TubeKit, never into a mod.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>One mesh's UVs (2 per vertex) and the triangles to draw, as vertex indices in threes.</summary>
    internal struct UvPart
    {
        internal float[] Uvs;
        internal IEnumerable<int[]> Triangles;

        internal UvPart(float[] uvs, IEnumerable<int[]> triangles)
        {
            Uvs = uvs;
            Triangles = triangles;
        }
    }

    internal static class UvLayout
    {
        /// <summary>
        /// The UV layout of the parts as pixels, width by height, row 0 at the bottom as a Texture2D has it: every
        /// triangle's edges drawn in black, 1 pixel wide, on a clear background. UV (0, 0) is the bottom left corner. A UV
        /// outside 0 to 1 is drawn where it falls, and what falls outside the picture is left out.
        /// </summary>
        internal static Color32[] Draw(IEnumerable<UvPart> parts, int width, int height)
        {
            var px = new Color32[width * height];
            var line = new Color32(0, 0, 0, 255);
            foreach (var p in parts)
            {
                if (p.Uvs == null || p.Triangles == null) continue;
                foreach (var sub in p.Triangles)
                {
                    if (sub == null) continue;
                    for (int t = 0; t + 2 < sub.Length; t += 3)
                        for (int e = 0; e < 3; e++)
                        {
                            int a = sub[t + e], b = sub[t + (e + 1) % 3];
                            if (a < 0 || b < 0 || a * 2 + 1 >= p.Uvs.Length || b * 2 + 1 >= p.Uvs.Length) continue;
                            Line(px, width, height, p.Uvs[a * 2], p.Uvs[a * 2 + 1], p.Uvs[b * 2], p.Uvs[b * 2 + 1], line);
                        }
                }
            }
            return px;
        }

        static void Line(Color32[] px, int w, int h, float u0, float v0, float u1, float v1, Color32 c)
        {
            float sx0 = w - 1, sy0 = h - 1;
            int x0 = Mathf.RoundToInt(u0 * sx0), y0 = Mathf.RoundToInt(v0 * sy0), x1 = Mathf.RoundToInt(u1 * sx0), y1 = Mathf.RoundToInt(v1 * sy0);
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0), sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy;
            for (int guard = 0; guard < 2 * (w + h) + 8; guard++)
            {
                if (x0 >= 0 && y0 >= 0 && x0 < w && y0 < h) px[y0 * w + x0] = c;
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        /// <summary>The folder the pictures go to: the project's UserSettings\TubeKit, never the mod's.</summary>
        internal static string Folder => Path.Combine(TubeKitSettings.ProjectFolder, "UserSettings", "TubeKit");

        /// <summary>A picture's file in Folder: UV Layout &lt;name&gt;.png, with what a file name cannot hold as _.</summary>
        internal static string FileFor(string name)
        {
            string safe = name ?? "";
            foreach (char ch in Path.GetInvalidFileNameChars()) safe = safe.Replace(ch, '_');
            return Path.Combine(Folder, "UV Layout " + safe + ".png");
        }

        /// <summary>Pixels of Draw as a PNG at path, the folder made. The path, or null with why.</summary>
        internal static string WritePixels(Color32[] px, int width, int height, string path, out string why)
        {
            why = null;
            var t = new Texture2D(width, height, TextureFormat.RGBA32, false, false);
            try
            {
                t.SetPixels32(px);
                t.Apply(false);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, t.EncodeToPNG());
                return path;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                why = "The UV layout could not be written to " + path + " (" + e.Message.TrimEnd('.') + ").";
                return null;
            }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }
    }

    /// <summary>A skin's UV layout pictures: one for each base map of the item, from its item sheet.</summary>
    internal static class SkinLayout
    {
        /// <summary>The largest side of a layout picture.</summary>
        internal const int MaxSize = 4096;

        /// <summary>The picture's file: UV Layout &lt;item&gt; &lt;material&gt;.png in UserSettings\TubeKit.</summary>
        internal static string FileFor(string item, string material) => UvLayout.FileFor(item + " " + material);

        /// <summary>The picture's width and height: the game's base map's, else 2048 square, at most MaxSize on a side.</summary>
        internal static void SizeOf(ItemSheetMaterial m, out int width, out int height)
        {
            width = m != null && m.Size != null ? m.Size[0] : 2048;
            height = m != null && m.Size != null ? m.Size[1] : 2048;
            float k = Mathf.Min(1f, (float)MaxSize / Mathf.Max(width, height));
            width = Mathf.Max(1, Mathf.RoundToInt(width * k));
            height = Mathf.Max(1, Mathf.RoundToInt(height * k));
        }

        /// <summary>
        /// The parts that draw with a material: each of the item's own renderers' submeshes on it, as its mesh file has
        /// them. Null with why when a mesh file does not read.
        /// </summary>
        internal static List<UvPart> Parts(ItemSheet sheet, string material, out string why)
        {
            why = null;
            var parts = new List<UvPart>();
            for (int i = 0; i < sheet.Renderers.Count; i++)
            {
                var r = sheet.Renderers[i];
                if (!r.Own || !r.Materials.Contains(material)) continue;
                var read = HandSheetReader.ReadMeshFile(Path.Combine(ItemSheets.Folder, r.File));
                string bad = read.Value == null ? r.File + ": " + read.Error : ItemSheetReader.CheckRenderer(sheet, i, read.Value, out _);
                if (bad != null) { why = bad; return null; }
                var h = read.Value.Left;
                if (h.Uvs == null) continue;
                var subs = new List<int[]>();
                for (int s = 0; s < r.Materials.Count && s < h.Submeshes.Count; s++)
                    if (r.Materials[s] == material) subs.Add(h.Submeshes[s]);
                parts.Add(new UvPart(h.Uvs, subs));
            }
            return parts;
        }

        /// <summary>Writes one material's layout. The file's path, or null with why.</summary>
        internal static string Write(ItemSheet sheet, string material, out string why)
        {
            var m = sheet.Material(material);
            var parts = Parts(sheet, material, out why);
            if (parts == null) { why = "The item sheet of " + sheet.Id + " does not read: " + why + " Read it again."; return null; }
            SizeOf(m, out int w, out int h);
            return UvLayout.WritePixels(UvLayout.Draw(parts, w, h), w, h, FileFor(sheet.Id, material), out why);
        }

        /// <summary>
        /// Writes the layout of every material of the item's own renderers on the standard shader with a base map (the ones
        /// a skin paints), or of each named one when
        /// names is given. The files' paths, or null with why when none could be written.
        /// </summary>
        internal static List<string> WriteAll(ItemSheet sheet, IEnumerable<string> names, out string why)
        {
            why = null;
            var paths = new List<string>();
            foreach (var name in names ?? sheet.OwnMaterials())
            {
                var m = sheet.Material(name);
                if (m == null || m.Texture == null || !m.Standard) continue;
                string p = Write(sheet, name, out why);
                if (p == null) return null;
                paths.Add(p);
            }
            if (paths.Count == 0 && why == null) why = "No material of " + sheet.Id + " has a base map to paint on. A skin can only tint its materials.";
            return paths.Count > 0 ? paths : null;
        }
    }
}
