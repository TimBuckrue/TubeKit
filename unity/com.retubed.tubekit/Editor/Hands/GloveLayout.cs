// A glove's template on the author's own hand sheet (docs\HAND_SHEET.md, `tubekit.py hands --gloves <ID>`): the model of
// that glove, its meshes, and the UV layout picture drawn from them, wire lines only. The picture is the author's to
// paint over: it holds no texture of the game, and it is written to the project's UserSettings\TubeKit, never into a mod.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class GloveLayout
    {
        /// <summary>The UV layout picture's width and height in pixels.</summary>
        internal const int Size = 2048;

        /// <summary>The line that says how to read a glove into the hand sheet.</summary>
        internal static string ReadLine(string id) =>
            "The hand sheet has no model of " + id + ". Read it with: python tubekit.py hands --gloves " + id;

        /// <summary>The hand sheet's model of a game glove by its ID, or null (no sheet, or no such glove in it).</summary>
        internal static HandSheetModel Model(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var sheet = Ui.Try(() => HandSheets.Sheet(), null)?.Value;
            if (sheet == null) return null;
            foreach (var m in sheet.Models)
                if (m != null && !m.Bare && (m.Id == id || (m.Item != null && m.Item.EndsWith("/" + id, StringComparison.Ordinal)))) return m;
            return null;
        }

        /// <summary>The glove models of the hand sheet, by their IDs.</summary>
        internal static List<HandSheetModel> Models()
        {
            var list = new List<HandSheetModel>();
            var sheet = Ui.Try(() => HandSheets.Sheet(), null)?.Value;
            if (sheet != null) foreach (var m in sheet.Models) if (m != null && !m.Bare) list.Add(m);
            return list;
        }

        static readonly Dictionary<string, KeyValuePair<DateTime, HandMesh>> meshes = new Dictionary<string, KeyValuePair<DateTime, HandMesh>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The model's .handmesh file as it reads, or null with why.</summary>
        internal static HandMesh Mesh(HandSheetModel m, out string why)
        {
            why = null;
            if (m == null || string.IsNullOrEmpty(m.File)) { why = "the model names no mesh file"; return null; }
            string file = Path.Combine(HandSheets.Folder, m.File);
            DateTime stamp;
            try { stamp = File.Exists(file) ? File.GetLastWriteTimeUtc(file) : DateTime.MinValue; }
            catch (Exception) { stamp = DateTime.MinValue; }
            if (stamp == DateTime.MinValue) { why = "its file " + m.File + " is missing"; return null; }
            if (meshes.TryGetValue(file, out var have) && have.Key == stamp) return have.Value;
            var r = HandSheetReader.ReadMeshFile(file);
            if (r.Value == null) { why = r.Error; return null; }
            meshes[file] = new KeyValuePair<DateTime, HandMesh>(stamp, r.Value);
            return r.Value;
        }

        /// <summary>
        /// The UV layout of one or more hands as pixels, size by size, as UvLayout.Draw draws them: every triangle's
        /// edges in black, 1 pixel wide, on a clear background, row 0 at the bottom.
        /// </summary>
        internal static Color32[] Draw(IEnumerable<HandMeshHand> hands, int size)
        {
            var parts = new List<UvPart>();
            foreach (var h in hands)
                if (h != null && h.Uvs != null) parts.Add(new UvPart(h.Uvs, h.Submeshes));
            return UvLayout.Draw(parts, size, size);
        }

        /// <summary>The folder the picture goes to: the project's UserSettings\TubeKit, never the mod's.</summary>
        internal static string Folder => UvLayout.Folder;

        /// <summary>The picture's file for a glove: UV Layout &lt;ID&gt;.png in Folder.</summary>
        internal static string FileFor(string id) => UvLayout.FileFor(id);

        /// <summary>
        /// Writes the UV layout of a glove of the hand sheet to FileFor(id), both hands drawn (they share one layout).
        /// The file's path, or null with why.
        /// </summary>
        internal static string Write(string id, out string why)
        {
            why = null;
            var m = Model(id);
            if (m == null) { why = ReadLine(id); return null; }
            var mesh = Mesh(m, out why);
            if (mesh == null) { why = "The hand sheet's model of " + id + " does not read: " + why + ". Read it again with: python tubekit.py hands --gloves " + id; return null; }
            return WritePixels(Draw(new[] { mesh.Right, mesh.Left }, Size), Size, FileFor(id), out why);
        }

        /// <summary>Pixels of Draw as a PNG at path, the folder made. The path, or null with why.</summary>
        internal static string WritePixels(Color32[] px, int size, string path, out string why) => UvLayout.WritePixels(px, size, size, path, out why);
    }
}
