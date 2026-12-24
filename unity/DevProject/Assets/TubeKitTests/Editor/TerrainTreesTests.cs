// A terrain's trees in a level: each tree instance a node of its prefab's first level of detail and its root's
// colliders, placed, turned, and scaled as Unity's terrain places it; every tree of a prototype on the same package
// mesh and material; the caps; a tree shader the game does not have; trees off. Run with -tkOnly Terrain or -tkOnly
// TerrainTrees.
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TubeKit.Unity.DevTests.LevelFixtures;

namespace TubeKit.Unity.DevTests
{
    internal static class TerrainTreesTests
    {
        static string Assets => Ctx.AssetDir + "/Trees";

        static Scene Level(string name, out TubeKitLevel level, out Terrain t)
        {
            var scene = Starter(Ctx.AssetDir + "/" + name + ".unity", name, out level);
            foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
            {
                var g = In(scene, n);
                if (g != null) Object.DestroyImmediate(g);
            }
            level.defaultSurface = "Concrete_Solid";
            t = MakeTerrain(scene, Assets, "Ground", new Vector3(-64f, 0f, -64f), new Vector3(128f, 10f, 128f), 65, (x, z) => 0f);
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

        /// <summary>three trees: each a node under the terrain's Trees node, at its place, turned and scaled, the trunk and its capsule on it, the crown below it</summary>
        [TkTest]
        static void EachTreeIsANode()
        {
            var scene = Level("Three", out var level, out var t);
            var pine = Pine(Assets);
            PlaceTrees(t, new[] { pine }, new List<(int, Vector3, float, float, float)>
            {
                (0, new Vector3(5f, 0f, 5f), 0f, 1f, 1f),
                (0, new Vector3(-10f, 0f, 20f), Mathf.PI / 2f, 1.5f, 2f),
                (0, new Vector3(30f, 0f, -12f), 1f, 0.8f, 0.8f),
            });
            Issues.NoErrors(Check(level), "three trees");
            var e = ExportOk(scene);
            var holder = e.Node("Ground Trees");
            T.Need(holder != null, "the terrain's Trees node");
            int hi = e.Level.Nodes.IndexOf(holder);
            var trees = e.Nodes(n => n.Parent == hi);
            T.Equal(3, trees.Count, "three tree nodes");
            T.True(trees.All(n => n.Name == "Pine"), "named after the prefab");
            var second = trees[1];
            T.Near(new[] { 54f, 0f, 84f }, second.Pos, 1e-3f, "the second stands at its place in the terrain's space (corner at -64, -64)");
            Exp.NearRot(Exp.Q(Quaternion.Euler(0f, 90f, 0f)), second.Rot, 1e-4f, "turned 90 degrees about the vertical");
            T.Near(new[] { 1.5f, 2f, 1.5f }, second.Scale, 1e-5f, "scaled by its width and height");
            T.True(second.Mesh.HasValue && second.Materials.Count == 1, "the trunk is drawn on the tree's node");
            T.True(second.Colliders.Count == 1 && second.Colliders[0].Shape == "capsule" && Mathf.Abs(second.Colliders[0].Radius - 0.25f) < 1e-5f, "with the root's Capsule Collider");
            int si = e.Level.Nodes.IndexOf(second);
            var crown = e.Nodes(n => n.Parent == si);
            T.True(crown.Count == 1 && crown[0].Name == "Crown" && crown[0].Mesh.HasValue, "the crown is a node below it");
            T.Near(new[] { 0f, 2f, 0f }, crown[0].Pos, 1e-5f, "at its place in the prefab");
        }

        /// <summary>2,000 trees of one prototype: one crown mesh and one material in the package, every tree naming them, and the warning above 500</summary>
        [TkTest]
        static void TwoThousandTreesShareOneMesh()
        {
            var scene = Level("Stand", out var level, out var t);
            var grid = TreeGrid().Select(g => (g.Item1, new Vector3(g.Item2.x, 0f, g.Item2.z - 60f), g.Item3, g.Item4, g.Item5)).ToList();
            PlaceTrees(t, new[] { Pine(Assets) }, grid);
            var issues = Check(level);
            Issues.NoErrors(issues, "2,000 trees");
            Issues.Expect(issues, IssueLevel.Warning, "above 500", "has 2,000 trees");
            var e = ExportOk(scene);
            var pines = e.Nodes(n => n.Name == "Pine");
            var crowns = e.Nodes(n => n.Name == "Crown");
            T.Equal(2000, pines.Count, "2,000 tree nodes");
            T.Equal(2000, crowns.Count, "2,000 crowns");
            T.Equal(1, crowns.Select(c => c.Mesh).Distinct().Count(), "every crown names the same mesh");
            T.Equal(1, pines.Select(c => c.Mesh).Distinct().Count(), "every trunk names the same mesh");
            T.Equal(1, crowns.Select(c => c.Materials[0]).Distinct().Count(), "and the same material");
            T.True(e.Items.Meshes.Count <= 3 + 4, "the package holds a handful of meshes, not thousands: " + e.Items.Meshes.Count);
        }

        /// <summary>above 2,000 trees: an error whose fix turns Trees off</summary>
        [TkTest]
        static void TooManyTreesHasAFix()
        {
            var scene = Level("Crowd", out var level, out var t);
            var grid = TreeGrid().Select(g => (g.Item1, new Vector3(g.Item2.x, 0f, g.Item2.z - 60f), g.Item3, g.Item4, g.Item5)).ToList();
            grid.Add((0, new Vector3(0f, 0f, -60f), 0f, 1f, 1f));
            PlaceTrees(t, new[] { Pine(Assets) }, grid);
            var err = Issues.Expect(Check(level), IssueLevel.Error, "2,001 trees", "has 2,001 trees");
            T.Need(err != null && err.Fix != null, "a fix");
            err.Fix();
            var tk = t.GetComponent<TubeKitTerrain>();
            T.True(tk != null && !tk.trees, "the fix turned Trees off");
            var issues = Check(level);
            Issues.NoErrors(issues, "trees off");
            Issues.Expect(issues, IssueLevel.Info, "trees off note", "trees are left out");
        }

        /// <summary>a tree material on a tree shader is an error that says to use URP Lit with Alpha Clipping</summary>
        [TkTest]
        static void TreeShaderIsAnError()
        {
            var shader = new[] { "Nature/Tree Soft Occlusion Leaves", "Nature/SpeedTree", "Nature/SpeedTree8", "Universal Render Pipeline/Nature/SpeedTree8_PBRLit", "Universal Render Pipeline/Nature/SpeedTree7" }
                         .Select(Shader.Find).FirstOrDefault(s => s != null);
            if (shader == null) T.Skip("the project has no tree shader to try");
            var scene = Level("Speed", out var level, out var t);
            var pine = Pine(Assets);
            var crown = pine.transform.Find("Crown").GetComponent<MeshRenderer>();
            crown.sharedMaterial.shader = shader;
            PlaceTrees(t, new[] { pine }, new List<(int, Vector3, float, float, float)> { (0, new Vector3(0f, 0f, 5f), 0f, 1f, 1f) });
            Issues.Expect(Check(level), IssueLevel.Error, "a tree shader", "Change it to URP Lit with Alpha Clipping.");
        }

        /// <summary>without a Terrain Collider the trees are drawn but not solid</summary>
        [TkTest]
        static void TreesCollideOnlyWithTheTerrain()
        {
            var scene = Level("Ghost", out var level, out var t);
            PlaceTrees(t, new[] { Pine(Assets) }, new List<(int, Vector3, float, float, float)> { (0, new Vector3(0f, 0f, 5f), 0f, 1f, 1f) });
            Object.DestroyImmediate(t.GetComponent<TerrainCollider>());
            // something under the start, as the terrain no longer is solid
            var floor = Add(scene, "Floor Collider", new Vector3(0f, -0.5f, 0f));
            floor.AddComponent<BoxCollider>().size = new Vector3(10f, 1f, 10f);
            var e = ExportOk(scene);
            var pine = e.Node("Pine");
            T.Need(pine != null, "the tree");
            T.True(pine.Mesh.HasValue && pine.Colliders.Count == 0, "drawn, with no collider");
        }
    }
}
