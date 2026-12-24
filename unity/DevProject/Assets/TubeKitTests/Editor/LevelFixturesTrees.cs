// Trees made in code for the tree tests and the in-game suite levels-trees: a pine prefab (a trunk on the root with a
// Capsule Collider, a crown of a cone mesh of its own under a LOD Group) and tree instances in a grid.
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.DevTests
{
    public static partial class LevelFixtures
    {
        /// <summary>a cone of a radius and a height, its base at y 0, saved as a mesh asset in folder</summary>
        internal static Mesh Cone(string folder, string name, float radius, float height, int sides = 12)
        {
            var v = new List<Vector3>();
            var tris = new List<int>();
            for (int k = 0; k < sides; k++)
            {
                float a0 = k * Mathf.PI * 2f / sides, a1 = (k + 1) * Mathf.PI * 2f / sides;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                int b = v.Count;
                v.Add(p0); v.Add(new Vector3(0f, height, 0f)); v.Add(p1);
                tris.AddRange(new[] { b, b + 1, b + 2 });
                b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(Vector3.zero);
                tris.AddRange(new[] { b, b + 1, b + 2 });
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            Files.EnsureAssetFolder(folder);
            AssetDatabase.CreateAsset(m, folder + "/" + name + ".asset");
            return m;
        }

        /// <summary>
        /// The pine: root "Pine" with the trunk (Unity's cylinder, 0.4 m wide and 3 m high) and a Capsule Collider of
        /// radius 0.25 and height 3, a LOD Group whose first level is the trunk and the crown "Crown" (a cone 1.4 m wide
        /// and 3.5 m high from y 2), saved as a prefab in folder
        /// </summary>
        internal static GameObject Pine(string folder)
        {
            Files.EnsureAssetFolder(folder);
            var bark = Mats.Save(Mats.Plain("Bark", new Color(0.4f, 0.27f, 0.15f), 0.2f), folder);
            var needles = Mats.Plain("Needles", new Color(0.15f, 0.4f, 0.18f), 0.2f);
            Mats.Cutout(needles, 0.5f);
            needles = Mats.Save(needles, folder);
            var root = new GameObject("Pine");
            var trunkMesh = Items.PrimitiveMesh(PrimitiveType.Cylinder);
            // the trunk on the root itself: Unity's cylinder is 2 high, so scale it in a mesh of its own
            var trunk = Object.Instantiate(trunkMesh);
            trunk.name = "Pine Trunk";
            var tv = trunk.vertices;
            for (int k = 0; k < tv.Length; k++) tv[k] = new Vector3(tv[k].x * 0.4f, (tv[k].y + 1f) * 1.5f, tv[k].z * 0.4f);
            trunk.vertices = tv;
            trunk.RecalculateBounds();
            AssetDatabase.CreateAsset(trunk, folder + "/Pine Trunk.asset");
            var mr = Items.Draw(root, trunk, bark);
            var cap = root.AddComponent<CapsuleCollider>();
            cap.radius = 0.25f;
            cap.height = 3f;
            cap.center = new Vector3(0f, 1.5f, 0f);
            var crownGo = new GameObject("Crown");
            crownGo.transform.SetParent(root.transform, false);
            crownGo.transform.localPosition = new Vector3(0f, 2f, 0f);
            var crown = Items.Draw(crownGo, Cone(folder, "Pine Crown", 0.7f, 3.5f), needles);
            var lod = root.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.1f, new Renderer[] { mr, crown }) });
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, folder + "/Pine.prefab");
            Object.DestroyImmediate(root);
            return prefab;
        }

        /// <summary>sets a terrain's tree prototypes and instances at world places, each turned and scaled as given</summary>
        internal static void PlaceTrees(Terrain t, GameObject[] prefabs, IList<(int proto, Vector3 world, float turn, float width, float height)> trees)
        {
            var d = t.terrainData;
            var protos = new TreePrototype[prefabs.Length];
            for (int k = 0; k < prefabs.Length; k++) protos[k] = new TreePrototype { prefab = prefabs[k] };
            d.treePrototypes = protos;
            var p = t.GetPosition();
            var list = new TreeInstance[trees.Count];
            for (int k = 0; k < trees.Count; k++)
            {
                var tr = trees[k];
                list[k] = new TreeInstance
                {
                    prototypeIndex = tr.proto,
                    position = new Vector3((tr.world.x - p.x) / d.size.x, (tr.world.y - p.y) / d.size.y, (tr.world.z - p.z) / d.size.z),
                    rotation = tr.turn,
                    widthScale = tr.width,
                    heightScale = tr.height,
                    color = Color.white,
                    lightmapColor = Color.white,
                };
            }
            d.SetTreeInstances(list, false);
        }

        /// <summary>the grid of the suite levels-trees: 50 x 40 = 2,000 trees, x from -60 every 2.4 m, z from 8 every 2.4 m</summary>
        internal static List<(int, Vector3, float, float, float)> TreeGrid()
        {
            var list = new List<(int, Vector3, float, float, float)>();
            for (int j = 0; j < 40; j++)
                for (int i = 0; i < 50; i++)
                    list.Add((0, new Vector3(-60f + 2.4f * i, 0f, 8f + 2.4f * j), (i * 7 + j * 3) % 10 * 0.6f, 1f, 0.9f + (i + j) % 5 * 0.05f));
            return list;
        }

        /// <summary>
        /// The level "Test Trees" (id TestTrees) for the suite levels-trees: a flat terrain 128 x 128 m at (-64, 0, -20)
        /// with a Terrain Collider, 2,000 pines in TreeGrid (one at (0, 0, 8), right in front of the start), the start at
        /// (0, 0, 0) facing +z, and no floor, walls, or pillar.
        /// </summary>
        public static void TreesLevel()
        {
            RunFixture("trees", "levels_trees.txt", (folder, log) =>
            {
                var scene = FixtureScene("TestTrees", "Test Trees", out var level);
                level.description = "A stand of 2,000 pines on a terrain, for TubeKit's level test.";
                level.defaultSurface = "Concrete_Solid";
                foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
                {
                    var g = In(scene, n);
                    if (g != null) Object.DestroyImmediate(g);
                }
                string assets = FixtureFolder + "/TestTrees Assets";
                AssetDatabase.DeleteAsset(assets);
                var grass = Layer(assets, "Meadow", new Color(0.35f, 0.5f, 0.22f), new Color(0.32f, 0.46f, 0.2f), 2f);
                var t = MakeTerrain(scene, assets, "Forest Ground", new Vector3(-64f, 0f, -20f), new Vector3(128f, 10f, 128f), 129, (x, z) => 0f, grass);
                PlaceTrees(t, new[] { Pine(assets) }, TreeGrid());
                EditorSceneManager.MarkSceneDirty(scene);
                return scene;
            });
        }
    }
}
