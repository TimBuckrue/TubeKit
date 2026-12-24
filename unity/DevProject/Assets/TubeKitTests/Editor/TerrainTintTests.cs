// Tint From Layers: each vertex of a tinted terrain gets the painted layers' colors as a ratio to the first layer's,
// white where the first layer is painted alone, on a copy of the ground material with Vertex Colors 1 (item package
// format 9). Off, nothing changes. Run with -tkOnly Terrain or -tkOnly TerrainTint.
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TubeKit.Unity.DevTests.LevelFixtures;

namespace TubeKit.Unity.DevTests
{
    internal static class TerrainTintTests
    {
        static string Assets => Ctx.AssetDir + "/Tint";

        // the two layers' colors, flat textures of one color each
        static readonly Color Sand = new Color(0.6f, 0.5f, 0.4f), Moss = new Color(0.3f, 0.6f, 0.2f);

        static Scene Level(string name, out TubeKitLevel level, out Terrain t)
        {
            var scene = Starter(Ctx.AssetDir + "/" + name + ".unity", name, out level);
            foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
            {
                var g = In(scene, n);
                if (g != null) Object.DestroyImmediate(g);
            }
            level.defaultSurface = "Concrete_Solid";
            var sand = Exact(Layer(Assets, "Sand", Sand, Sand, 2f));
            var moss = Exact(Layer(Assets, "Moss", Moss, Moss, 2f));
            t = MakeTerrain(scene, Assets, "Ground", new Vector3(-16f, 0f, -16f), new Vector3(32f, 10f, 32f), 65, (x, z) => 0f, sand, moss);
            Paint(t, 1, 0f, 16f, -16f, 16f);
            return scene;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        static Exported ExportOk(Scene scene)
        {
            var e = Export(scene, Ctx.Disk("pkg"));
            Issues.NoErrors(e.Result.Issues, "the export");
            T.Need(e.Level != null, "the level was written and read back: " + Issues.Text(e.Result.Issues));
            return e;
        }

        /// <summary>
        /// the layer's texture imported uncompressed: Unity's default compression (DXT1, 5 or 6 bits a channel) moves a flat
        /// color by a few steps, and the tint reads the imported texture, so the ratios worked out here from the colors
        /// written would be off by more than a vertex color's step (Unity's run: 0.0136 on Moss)
        /// </summary>
        static TerrainLayer Exact(TerrainLayer l)
        {
            var path = UnityEditor.AssetDatabase.GetAssetPath(l.diffuseTexture);
            var importer = (UnityEditor.TextureImporter)UnityEditor.AssetImporter.GetAtPath(path);
            importer.textureCompression = UnityEditor.TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return l;
        }

        /// <summary>a color of a texture as its PNG byte, then in linear light, as the export reads it</summary>
        static float Lin(float v) => Mathf.GammaToLinearSpace(Mathf.Round(v * 255f) / 255f);

        static TubeKitTerrain Tint(Terrain t)
        {
            var tk = t.gameObject.AddComponent<TubeKitTerrain>();
            tk.tintFromLayers = true;
            return tk;
        }

        /// <summary>white where the first layer is alone, the second layer's ratio to the first where it is alone, on a tinted copy of the ground material</summary>
        [TkTest]
        static void VerticesTakeTheLayersRatio()
        {
            var scene = Level("Tint", out var level, out var t);
            Tint(t);
            var e = ExportOk(scene);
            var c = e.Node("Ground Chunk 0 0");
            T.Need(c != null, "the chunk");
            var m = e.Mesh(c.Mesh);
            var colors = m.colors;
            T.Need(colors != null && colors.Length == m.vertexCount, "the chunk's mesh has a color for each vertex");
            var v = m.vertices;
            // west of the middle by more than a texel: Sand alone. East: Moss alone
            var west = Enumerable.Range(0, v.Length).Where(k => v[k].x < 14f).Select(k => colors[k]).ToList();
            var east = Enumerable.Range(0, v.Length).Where(k => v[k].x > 18f).Select(k => colors[k]).ToList();
            float worstWest = west.Max(x => Mathf.Max(1f - x.r, 1f - x.g, 1f - x.b));
            T.True(worstWest <= 1f / 255f + 1e-4f, "where the first layer is alone the tint is white, worst " + worstWest.ToString("F4"));
            var want = new Color(Mathf.Clamp01(Lin(Moss.r) / Lin(Sand.r)), Mathf.Clamp01(Lin(Moss.g) / Lin(Sand.g)), Mathf.Clamp01(Lin(Moss.b) / Lin(Sand.b)));
            float Off(Color x) => Mathf.Max(Mathf.Abs(x.r - want.r), Mathf.Abs(x.g - want.g), Mathf.Abs(x.b - want.b));
            var worstColor = east.OrderByDescending(Off).First();
            T.True(Off(worstColor) <= 2f / 255f, "where Moss is alone the tint is its ratio to Sand: expected " + want.ToString("F4") + ", the worst measured "
                                                + worstColor.ToString("F4") + ", " + Off(worstColor).ToString("F4") + " apart, at most 2 steps of 1/255");
            T.True(want.g > want.r && want.g > want.b, "so the moss side is greener: green kept, red and blue lowered");
            var mid = Enumerable.Range(0, v.Length).Where(k => Mathf.Abs(v[k].x - 16f) < 0.01f).Select(k => colors[k]).First();
            T.True(mid.r < 1f && mid.r > want.r, "the edge between them is between the two, softened: " + mid.ToString("F3"));

            var mat = e.Items.Material(c.Materials[0]);
            T.Need(mat != null, "the chunk's material");
            T.Equal(1f, mat.VertexColors, "the chunk's material draws the vertex colors");
            T.True(mat.Id.EndsWith(" Tinted"), "it is a tinted copy of the ground material: " + mat.Id);
            T.True(e.Items.Version >= PackageReader.MaterialsVersion, "the item package is format " + PackageReader.MaterialsVersion + " or newer: " + e.Items.Version);
        }

        /// <summary>off: no colors, the plain material, and the painted-layers note whose fix turns the tint on</summary>
        [TkTest]
        static void NewSurfaceRowsStartEmpty()
        {
            var go = new GameObject("Surfaces Test");
            try
            {
                var tk = go.AddComponent<TubeKitTerrain>();
                tk.surfaces = new[] { "Sand_Solid", "Concrete_Solid" };
                var so = new UnityEditor.SerializedObject(tk);
                TubeKitTerrainEditor.GrowSurfaces(so.FindProperty("surfaces"), 4);
                so.ApplyModifiedPropertiesWithoutUndo();
                T.Equal(4, tk.surfaces.Length, "a row for each of four layers");
                T.Equal("Sand_Solid", tk.surfaces[0], "the first row kept");
                T.Equal("Concrete_Solid", tk.surfaces[1], "the second row kept");
                T.Equal("", tk.surfaces[2], "a new row starts as the level's surface, not the last row's");
                T.Equal("", tk.surfaces[3], "so does the next");
                so.Update();
                TubeKitTerrainEditor.GrowSurfaces(so.FindProperty("surfaces"), 2);
                so.ApplyModifiedPropertiesWithoutUndo();
                T.Equal(4, tk.surfaces.Length, "fewer layers leave the rows as they are");
            }
            finally { Object.DestroyImmediate(go); }
        }

        [TkTest]
        static void OffChangesNothing()
        {
            var scene = Level("Plain", out var level, out var t);
            var e = ExportOk(scene);
            var c = e.Node("Ground Chunk 0 0");
            T.Equal(0, e.Items.Mesh(c.Mesh.Value).Flags & 32, "the chunk's mesh has no colors");
            T.Equal(0f, e.Items.Material(c.Materials[0]).VertexColors, "and its material does not draw any");
            var note = Issues.Expect(Check(level), IssueLevel.Info, "the painted-layers note", "and with Tint From Layers their colors");
            T.Need(note != null && note.Fix != null && note.FixLabel == "Turn on Tint From Layers", "a fix turns the tint on");
            note.Fix();
            var tk = t.GetComponent<TubeKitTerrain>();
            T.True(tk != null && tk.tintFromLayers, "the fix added TubeKit Terrain with Tint From Layers on");
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Tint From Layers their colors") == null, "no note once it is on");
        }

        /// <summary>a Ground Material that a plain mesh uses too: the mesh keeps the plain material, the terrain gets the tinted copy</summary>
        [TkTest]
        static void SharedGroundMaterialStaysPlain()
        {
            var scene = Level("Shared", out var level, out var t);
            var meadow = Mats.Save(Mats.Plain("Meadow", new Color(0.4f, 0.6f, 0.3f)), Assets);
            Tint(t).groundMaterial = meadow;
            var box = Add(scene, "Box", new Vector3(3f, 0.5f, 3f));
            Items.Draw(box, Items.PrimitiveMesh(PrimitiveType.Cube), meadow);
            var e = ExportOk(scene);
            T.Equal("Meadow", e.Node("Box").Materials[0], "the box keeps the plain material");
            T.Equal(0f, e.Items.Material("Meadow").VertexColors, "which draws no vertex colors");
            var tinted = e.Items.Material(e.Node("Ground Chunk 0 0").Materials[0]);
            T.True(tinted.Id == "Meadow Tinted" && tinted.VertexColors == 1f, "the terrain has Meadow Tinted with Vertex Colors 1: " + tinted.Id);
        }

        /// <summary>
        /// a painted layer lighter than the first: it adds nothing (its vertices stay white, the ground as without the
        /// tint), a warning names the layer and the colors, and its fix makes it the first layer with its painted weights and
        /// its surface, after which the darker layer tints and the warning is gone
        /// </summary>
        [TkTest]
        static void LighterLayerAddsNothingAndCanGoFirst()
        {
            var scene = Level("Lighter", out var level, out var t);
            var chalkColor = new Color(0.85f, 0.82f, 0.75f);
            var chalk = Exact(Layer(Assets, "Chalk", chalkColor, chalkColor, 2f));
            var d = t.terrainData;
            d.terrainLayers = new[] { d.terrainLayers[0], chalk };
            Paint(t, 0, -16f, 16f, -16f, 16f);
            Paint(t, 1, 0f, 16f, -16f, 16f);
            var tk = Tint(t);
            tk.surfaces = new[] { "Sand_Solid", "Concrete_Solid" };
            var warn = Issues.Expect(Check(level), IssueLevel.Warning, "a lighter layer", "is lighter than the first layer");
            T.True(warn != null && warn.Message.Contains("Chalk") && warn.Message.Contains("red, green, and blue") && warn.Message.Contains("adds nothing in those colors"),
                   "it names Chalk and the three colors: " + (warn != null ? warn.Message : ""));
            Issues.ContextIs(warn, t.gameObject, "the warning");
            var e = ExportOk(scene);
            var m = e.Mesh(e.Node("Ground Chunk 0 0").Mesh);
            var v = m.vertices;
            var colors = m.colors;
            float worst = Enumerable.Range(0, v.Length).Where(k => v[k].x > 18f).Max(k => Mathf.Max(1f - colors[k].r, 1f - colors[k].g, 1f - colors[k].b));
            T.True(worst <= 1f / 255f + 1e-4f, "where Chalk is painted the tint stays white: it adds nothing, worst " + worst.ToString("F4"));

            T.Need(warn != null && warn.Fix != null && warn.FixLabel == "Make Chalk the first layer", "a fix: " + (warn != null ? warn.FixLabel : ""));
            warn.Fix();
            T.True(d.terrainLayers[0] == chalk, "Chalk is the first layer now");
            var a = d.GetAlphamaps(0, 0, d.alphamapWidth, d.alphamapHeight);
            int east = d.alphamapWidth - 2, west = 1;
            T.True(a[5, east, 0] > 0.99f && a[5, west, 1] > 0.99f, "what was painted stays where it was: Chalk on the east, Sand on the west");
            T.Equal("Concrete_Solid", tk.surfaces[0], "Chalk's surface went with it");
            var after = Check(level);
            T.True(Issues.Find(after, IssueLevel.Warning, "is lighter than the first layer") == null, "no warning once the lightest layer is first: " + Issues.Text(after));
            e = ExportOk(scene);
            m = e.Mesh(e.Node("Ground Chunk 0 0").Mesh);
            v = m.vertices;
            colors = m.colors;
            var sandSide = Enumerable.Range(0, v.Length).Where(k => v[k].x < 14f).Select(k => colors[k]).First();
            T.True(sandSide.r < 0.9f && sandSide.g < 0.9f && sandSide.b < 0.9f, "Sand, darker than Chalk in every color, now tints its side: " + sandSide.ToString("F3"));
        }

        /// <summary>on with only the first layer painted: a note that it tints nothing</summary>
        [TkTest]
        static void NothingPaintedSaysSo()
        {
            var scene = Level("Bare", out var level, out var t);
            Paint(t, 0, -16f, 16f, -16f, 16f);
            Tint(t);
            Issues.Expect(Check(level), IssueLevel.Info, "nothing to tint", "so the ground is not tinted");
        }
    }
}
