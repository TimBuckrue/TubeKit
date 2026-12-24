// Test levels for the skinned mesh and terrain tests, and the batch methods that export them as item packages for the
// in-game suites of the Levels test mod (tests\levels\mod\SelfTestLevelSkinned.cs and SelfTestLevelTerrain.cs):
//
//   Unity.exe -batchmode -projectPath <worktree>\unity\DevProject -executeMethod TubeKit.Unity.DevTests.LevelFixtures.SkinnedLevel
//   Unity.exe -batchmode -projectPath <worktree>\unity\DevProject -executeMethod TubeKit.Unity.DevTests.LevelFixtures.TerrainLevel
//
//   Unity.exe -batchmode -projectPath <worktree>\unity\DevProject -executeMethod TubeKit.Unity.DevTests.LevelFixtures.TreesLevel
//
// Each one builds its scene in code, exports it, and writes the package into <worktree>\tests\levels\mod\<name> (or
// the folder after -tkPackage). The package is kept in the tree: build_mod.py copies every folder there beside the test
// mod's DLL, where its suite reads it. Remaking a fixture is the command and a commit. It writes <name>.txt with the export's messages into the out folder (-tkOut, default
// <project>\TubeKitTestOut) and exits Unity with 0, or 1 when the export had an error.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static partial class LevelFixtures
    {
        // ------------------------------------------------------------------------------------------ the bent strip
        /// <summary>the strip's segments along x, and its half width</summary>
        internal const int StripSegments = 10;
        internal const float StripHalfWidth = 0.08f;

        /// <summary>
        /// A strip from x 0 to 1 in go's space, 0.16 m wide, facing -z, skinned to two bones: bone0 at go's origin and
        /// bone1 0.5 along x under it. Weights blend from bone0 to bone1 between x 0.4 and 0.6, as the probe's strip.
        /// The bones go under bonesParent (go when null), placed where go's space puts them, so the strip is straight
        /// at bind time. Bend it afterwards by turning bone1. With twoSubmeshes the first half of the strip's
        /// triangles is submesh 0 and the rest submesh 1. With blendShape it has a shape "Lift" that moves every vertex
        /// 0.1 up along y.
        /// </summary>
        internal static SkinnedMeshRenderer Strip(GameObject go, Transform bonesParent, Material[] mats, bool twoSubmeshes = false, bool blendShape = false)
        {
            var b0 = new GameObject("bone0").transform;
            b0.SetParent(bonesParent != null ? bonesParent : go.transform, false);
            b0.SetPositionAndRotation(go.transform.position, go.transform.rotation);
            var b1 = new GameObject("bone1").transform;
            b1.SetParent(b0, false);
            b1.position = go.transform.TransformPoint(new Vector3(0.5f, 0f, 0f));
            b1.rotation = go.transform.rotation;

            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            for (int i = 0; i <= StripSegments; i++)
            {
                float x = i / (float)StripSegments;
                float w1 = Mathf.Clamp01((x - 0.4f) / 0.2f);
                foreach (float y in new[] { -StripHalfWidth, StripHalfWidth })
                {
                    verts.Add(new Vector3(x, y, 0f));
                    norms.Add(Vector3.back);
                    uvs.Add(new Vector2(x * 4f, y > 0 ? 1f : 0f));
                    weights.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1f - w1, boneIndex1 = 1, weight1 = w1 });
                }
            }
            var tris = new List<int>();
            for (int i = 0; i < StripSegments; i++) { int a = i * 2; tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            var mesh = new Mesh { name = "Bent Strip" };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            if (twoSubmeshes)
            {
                int half = tris.Count / 2 / 3 * 3;
                mesh.subMeshCount = 2;
                mesh.SetTriangles(tris.GetRange(0, half), 0);
                mesh.SetTriangles(tris.GetRange(half, tris.Count - half), 1);
            }
            else mesh.SetTriangles(tris, 0);
            mesh.boneWeights = weights.ToArray();
            var rendererToWorld = go.transform.localToWorldMatrix;
            mesh.bindposes = new[] { b0.worldToLocalMatrix * rendererToWorld, b1.worldToLocalMatrix * rendererToWorld };
            if (blendShape)
            {
                var d = new Vector3[verts.Count];
                for (int i = 0; i < d.Length; i++) d[i] = new Vector3(0f, 0.1f, 0f);
                mesh.AddBlendShapeFrame("Lift", 100f, d, null, null);
            }
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = new[] { b0, b1 };
            smr.rootBone = b0;
            smr.sharedMaterials = mats;
            smr.shadowCastingMode = ShadowCastingMode.Off;
            return smr;
        }

        /// <summary>the strip's second bone</summary>
        internal static Transform Bone1(SkinnedMeshRenderer smr) => smr.bones[1];

        /// <summary>
        /// The skinned positions worked out by hand: each vertex (with the blend shapes at the renderer's weights)
        /// through each bone's matrix times its bind pose, weighted, into the renderer's own space. With normals, the
        /// normals the same way (direction only), normalized.
        /// </summary>
        internal static Vector3[] ByHand(SkinnedMeshRenderer smr, bool normals = false)
        {
            var src = smr.sharedMesh;
            var v = normals ? src.normals : src.vertices;
            if (!normals)
                for (int k = 0; k < src.blendShapeCount; k++)
                {
                    float w = smr.GetBlendShapeWeight(k);
                    if (w == 0f) continue;
                    int last = src.GetBlendShapeFrameCount(k) - 1;
                    var d = new Vector3[v.Length];
                    src.GetBlendShapeFrameVertices(k, last, d, null, null);
                    float f = w / src.GetBlendShapeFrameWeight(k, last);
                    for (int i = 0; i < v.Length; i++) v[i] += d[i] * f;
                }
            var bp = src.bindposes;
            var bw = src.boneWeights;
            var bones = smr.bones;
            var toLocal = smr.transform.worldToLocalMatrix;
            var r = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var w = bw[i];
                var sum = Vector3.zero;
                void Add(int b, float weight)
                {
                    if (weight <= 0f) return;
                    var m = bones[b].localToWorldMatrix * bp[b];
                    sum += weight * (normals ? m.MultiplyVector(v[i]) : m.MultiplyPoint3x4(v[i]));
                }
                Add(w.boneIndex0, w.weight0);
                Add(w.boneIndex1, w.weight1);
                Add(w.boneIndex2, w.weight2);
                Add(w.boneIndex3, w.weight3);
                r[i] = normals ? toLocal.MultiplyVector(sum).normalized : toLocal.MultiplyPoint3x4(sum);
            }
            return r;
        }

        // ------------------------------------------------------------------------------------------ export and read back
        /// <summary>a level exported into a folder and read back from the disk as the game reads it</summary>
        internal sealed class Exported
        {
            internal string Folder;
            internal ExportResult Result;
            internal PkgDoc Items;
            internal LvlLevel Level;
            internal byte[] Bin;

            internal LvlNode Node(string name) => Level?.Nodes.FirstOrDefault(n => n.Name == name);

            internal List<LvlNode> Nodes(Func<LvlNode, bool> match) => Level == null ? new List<LvlNode>() : Level.Nodes.Where(match).ToList();

            /// <summary>a package mesh as a Unity mesh, or null</summary>
            internal Mesh Mesh(int? id)
            {
                if (!id.HasValue || Items == null || Bin == null) return null;
                var layout = Items.Mesh(id.Value);
                return layout == null ? null : MeshBlob.Unpack(Bin, layout, out _);
            }
        }

        /// <summary>saves the scene, exports it as the mod's only level into folder, and reads the package back. Null Level when it did not export</summary>
        internal static Exported Export(Scene scene, string folder)
        {
            EditorSceneManager.SaveScene(scene);
            ExportCache.Bump();
            var e = new Exported { Folder = folder };
            e.Result = ItemExporter.Export(new GameObject[0], folder, new ExportOptions
            {
                Source = "TubeKit tests",
                Levels = new List<UnityEngine.Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) },
            });
            if (e.Result == null || e.Result.Folder == null) return e;
            var size = Files.SizeIn(folder);
            e.Items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(File.ReadAllText(Path.Combine(folder, "levels.json")), e.Items, size);
            if (doc.Error == null && doc.Levels.Count == 1) e.Level = doc.Levels[0];
            string bin = Path.Combine(folder, "meshes.bin");
            if (File.Exists(bin)) e.Bin = File.ReadAllBytes(bin);
            return e;
        }

        /// <summary>the starter level (floor, walls, sun, start, VendO place), saved at path and open beside the others</summary>
        internal static Scene Starter(string path, string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(path, name, null, true, out string why);
            if (!scene.IsValid()) throw new InvalidOperationException("the starter level could not be made: " + why);
            level = LevelStarter.FindLevel(scene);
            ExportCache.Bump();
            return scene;
        }

        internal static GameObject In(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        internal static GameObject Add(Scene scene, string name, Vector3 at, Quaternion? rot = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, rot ?? Quaternion.identity);
            go.transform.localScale = scale ?? Vector3.one;
            return go;
        }

        // ------------------------------------------------------------------------------------------ the batch methods
        /// <summary>
        /// The level "Test Bent Strip" (id BentStrip) for the suite levels-skinned: the starter's floor, sun, start, and
        /// VendO place, its walls and pillar removed so the sky is behind the strip, and the strip at (-0.5, 1.5, 3),
        /// scale 2 (2 m long, 0.32 m wide), bent 70 degrees up at its middle (world x 0.5), orange, two-sided, with a
        /// Mesh Collider of its own mesh. The suite's numbers (SelfTestLevelSkinned.cs) are these.
        /// </summary>
        public static void SkinnedLevel()
        {
            RunFixture("skinned", "levels_skinned.txt", (folder, log) =>
            {
                var scene = FixtureScene("BentStrip", "Test Bent Strip", out var level);
                level.description = "A skinned strip, bent at its middle, for TubeKit's level test.";
                foreach (var n in new[] { "Concrete Wall", "Steel Wall", "Pillar" })
                {
                    var g = In(scene, n);
                    if (g != null) UnityEngine.Object.DestroyImmediate(g);
                }
                var mat = Mats.Plain("Strip Orange", new Color(1f, 0.42f, 0.05f), 0.3f);
                Mats.TwoSided(mat);
                mat = Mats.Save(mat, FixtureFolder + "/BentStrip Materials");
                var go = Add(scene, "Bent Strip", StripOrigin, null, Vector3.one * StripScale);
                var smr = Strip(go, null, new[] { mat });
                Bone1(smr).localRotation = Quaternion.Euler(0f, 0f, StripBend);
                go.AddComponent<MeshCollider>().sharedMesh = smr.sharedMesh;
                SaveMeshes(scene, FixtureFolder + "/BentStrip Meshes");
                return scene;
            });
        }

        internal static readonly Vector3 StripOrigin = new Vector3(-0.5f, 1.5f, 3f);
        internal const float StripScale = 2f, StripBend = 70f;

        internal const string FixtureFolder = "Assets/_TkFixtures";
        /// <summary>the fixtures' sky, the suites' background color</summary>
        internal static readonly Color FixtureSky = new Color(0.45f, 0.62f, 0.85f);

        /// <summary>a new starter scene in the fixture folder, alone, replacing an older one of the same name</summary>
        internal static Scene FixtureScene(string id, string name, out TubeKitLevel level)
        {
            Files.EnsureAssetFolder(FixtureFolder);
            string path = FixtureFolder + "/" + id + ".unity";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.DeleteAsset(FixtureFolder + "/" + name + " Materials");
            var scene = LevelStarter.Make(path, name, null, false, out string why);
            if (!scene.IsValid()) throw new InvalidOperationException("the level could not be made: " + why);
            level = LevelStarter.FindLevel(scene);
            level.id = id;
            level.sky = LevelSky.Color;
            level.skyColor = FixtureSky;
            return scene;
        }

        /// <summary>the meshes made in memory, saved as assets so the saved scene keeps them</summary>
        internal static void SaveMeshes(Scene scene, string folder)
        {
            Files.EnsureAssetFolder(folder);
            var done = new HashSet<Mesh>();
            void Keep(Mesh m)
            {
                if (m == null || AssetDatabase.Contains(m) || !done.Add(m)) return;
                AssetDatabase.CreateAsset(m, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Files.Safe(m.name) + ".asset"));
            }
            foreach (var r in scene.GetRootGameObjects())
            {
                foreach (var s in r.GetComponentsInChildren<SkinnedMeshRenderer>(true)) Keep(s.sharedMesh);
                foreach (var f in r.GetComponentsInChildren<MeshFilter>(true)) Keep(f.sharedMesh);
                foreach (var c in r.GetComponentsInChildren<MeshCollider>(true)) Keep(c.sharedMesh);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>where a fixture's package goes: -tkPackage, else tests\levels\mod\name of the worktree</summary>
        internal static string PackageFolder(string name)
        {
            string given = Cli.Get("-tkPackage");
            if (!string.IsNullOrEmpty(given)) return Path.GetFullPath(given);
            string worktree = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", ".."));
            return Path.Combine(worktree, "tests", "levels", "mod", name);
        }

        /// <summary>builds a scene, exports it into the package folder, writes the messages, and exits Unity</summary>
        static void RunFixture(string name, string report, Func<string, List<string>, Scene> make) => RunFixtureAt(() => PackageFolder(name), report, make);

        static void RunFixtureAt(Func<string> where, string report, Func<string, List<string>, Scene> make)
        {
            int code = 1;
            var log = new List<string>();
            try
            {
                string folder = where();
                var scene = make(folder, log);
                EditorSceneManager.SaveScene(scene);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                var e = Export(scene, folder);
                foreach (var i in e.Result.Issues) log.Add(i.Level + ": " + i.Message + (i.Context != null ? " (" + i.Context.name + ")" : ""));
                bool ok = e.Result.Issues.All(i => i.Level != IssueLevel.Error) && e.Level != null;
                if (e.Level != null) log.Add("Level " + e.Level.Id + ": " + e.Level.Nodes.Count + " nodes, " + (e.Items != null ? e.Items.Meshes.Count + " meshes, " + e.Items.Materials.Count + " materials" : ""));
                log.Add(ok ? "Written to " + folder : "Not written: the export had an error.");
                code = ok ? 0 : 1;
            }
            catch (Exception ex)
            {
                log.Add("The fixture failed: " + ex);
                Debug.LogException(ex);
            }
            finally
            {
                try
                {
                    string dir = Cli.OutDir();
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, report), string.Join("\n", log) + "\n", new UTF8Encoding(false));
                    Debug.Log("[TubeKitTests] " + report + ":\n" + string.Join("\n", log));
                }
                catch (Exception ex) { Debug.LogException(ex); }
                try { AssetDatabase.SaveAssets(); } catch (Exception) { }
                // an empty scene last, so the next start of Unity on this project does not open the fixture's level
                try { EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); } catch (Exception) { }
                EditorApplication.Exit(code);
            }
        }
    }
}
