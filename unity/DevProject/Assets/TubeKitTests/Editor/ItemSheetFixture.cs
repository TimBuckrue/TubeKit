// A made-up item sheet (docs\ITEM_SHEET.md) written in code into the test's scratch folder, never game data: the item
// TkBox with a body of two submeshes, a lid under the body, a sight that is an item of its own, and an object that is
// switched off and draws nothing. Its materials: TkPaint with a 64 x 64 base map (left half red, right half blue), TkMetal
// with no base map, and TkLens on another shader. ItemSheets reads it while Use is in force.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ItemSheetFixture
    {
        internal const string Id = "TkBox";
        internal const int Size = 64;
        internal static readonly Color32 Red = new Color32(200, 40, 40, 255), Blue = new Color32(40, 60, 200, 255);

        /// <summary>The fixture's base map: the left half red, the right half blue.</summary>
        internal static Color32[] Paint(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = x < w / 2 ? Red : Blue;
            return px;
        }

        /// <summary>One mesh in the hand sheet's mesh format: one hand, side 0, one bone that is no joint, UVs, every weight 1 on bone 0.</summary>
        internal static byte[] Mesh(float[] pos, float[] uv, params int[][] subs)
        {
            int n = pos.Length / 3;
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(new[] { (byte)'T', (byte)'K', (byte)'H', (byte)'M' });
            w.Write(1u);
            w.Write(1u);
            w.Write(0u);
            w.Write((uint)n);
            w.Write(1u);
            w.Write((uint)subs.Length);
            w.Write(2u);
            w.Write(-1);
            foreach (var f in new float[] { 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 1 }) w.Write(f);
            foreach (var f in pos) w.Write(f);
            foreach (var f in uv) w.Write(f);
            for (int i = 0; i < n * 4; i++) w.Write((ushort)0);
            for (int i = 0; i < n; i++) { w.Write(1f); w.Write(0f); w.Write(0f); w.Write(0f); }
            foreach (var s in subs)
            {
                w.Write((uint)s.Length);
                foreach (int i in s) w.Write((uint)i);
            }
            w.Flush();
            return ms.ToArray();
        }

        internal static string Json => @"{
  ""format"": ""tubekit.item"",
  ""version"": 1,
  ""id"": ""TkBox"",
  ""contentId"": ""extref://footlong.base/TkBox"",
  ""name"": ""Test Box"",
  ""objects"": [
    { ""name"": ""TkBox"", ""path"": """", ""parent"": null },
    { ""name"": ""Body"", ""path"": ""Body"", ""parent"": """", ""pos"": [0, 0.05, 0] },
    { ""name"": ""Lid"", ""path"": ""Body/Lid"", ""parent"": ""Body"", ""pos"": [0, 0.11, 0] },
    { ""name"": ""Sight"", ""path"": ""Sight"", ""parent"": """", ""pos"": [0, 0.12, 0.02], ""item"": true },
    { ""name"": ""Body"", ""path"": ""Body#2"", ""parent"": """", ""pos"": [0.2, 0, 0] },
    { ""name"": ""Spare"", ""path"": ""Spare"", ""parent"": """", ""active"": false }
  ],
  ""renderers"": [
    { ""path"": ""Body"", ""file"": ""TkBox.0.itemmesh"", ""mesh"": ""TkBody"", ""vertices"": 4, ""triangles"": 2, ""submeshes"": 2, ""materials"": [""TkPaint"", ""TkMetal""] },
    { ""path"": ""Body/Lid"", ""file"": ""TkBox.1.itemmesh"", ""mesh"": ""TkLid"", ""vertices"": 3, ""triangles"": 1, ""submeshes"": 1, ""materials"": [""TkLens""] },
    { ""path"": ""Sight"", ""file"": ""TkBox.2.itemmesh"", ""mesh"": ""TkSight"", ""vertices"": 3, ""triangles"": 1, ""submeshes"": 1, ""materials"": [""TkPaint""] },
    { ""path"": ""Body#2"", ""file"": ""TkBox.3.itemmesh"", ""mesh"": ""TkBody2"", ""vertices"": 3, ""triangles"": 1, ""submeshes"": 1, ""materials"": [""TkPaint""] }
  ],
  ""materials"": [
    { ""name"": ""TkPaint"", ""shader"": ""Shader Graphs/Footlong Standard"", ""texture"": ""TkPaint_BC"", ""size"": [64, 64], ""baseMap"": ""TkBox.TkPaint_BC.item.png"", ""color"": [1, 1, 1, 1] },
    { ""name"": ""TkMetal"", ""shader"": ""Shader Graphs/Footlong Standard"", ""color"": [0.2, 0.2, 0.2, 1] },
    { ""name"": ""TkLens"", ""shader"": ""Made/Up Lens"", ""texture"": ""TkLens_BC"", ""size"": [32, 32] }
  ],
  ""problems"": []
}
";

        /// <summary>Writes the fixture into folder (made empty) and returns it.</summary>
        internal static string Write(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, Id + ".item.json"), Json, new UTF8Encoding(false));
            var quad = new float[] { 0, 0, 0, 0.1f, 0, 0, 0.1f, 0.1f, 0, 0, 0.1f, 0 };
            var quadUv = new float[] { 0, 0, 1, 0, 1, 1, 0, 1 };
            var tri = new float[] { 0, 0, 0, 0.05f, 0, 0, 0, 0.05f, 0 };
            var triUv = new float[] { 0, 0, 0.5f, 0, 0, 0.5f };
            File.WriteAllBytes(Path.Combine(folder, Id + ".0.itemmesh"), Mesh(quad, quadUv, new[] { 0, 1, 2 }, new[] { 0, 2, 3 }));
            File.WriteAllBytes(Path.Combine(folder, Id + ".1.itemmesh"), Mesh(tri, triUv, new[] { 0, 1, 2 }));
            File.WriteAllBytes(Path.Combine(folder, Id + ".2.itemmesh"), Mesh(tri, triUv, new[] { 0, 1, 2 }));
            File.WriteAllBytes(Path.Combine(folder, Id + ".3.itemmesh"), Mesh(tri, triUv, new[] { 0, 1, 2 }));
            File.WriteAllBytes(Path.Combine(folder, Id + ".TkPaint_BC.item.png"), Art.Png(Paint(Size, Size), Size, Size));
            return folder;
        }

        /// <summary>The fixture written into the test's scratch folder and made the project's item sheets until the scope ends.</summary>
        internal sealed class Use : IDisposable
        {
            internal readonly string Folder;

            internal Use()
            {
                Folder = Write(Ctx.Disk("items"));
                ItemSheets.FolderOverride = Folder;
                ExportCache.Bump();
            }

            public void Dispose()
            {
                ItemSheets.FolderOverride = "";
                ExportCache.Bump();
            }
        }
    }
}
