// The level feature "surface": a URP Decal Projector made into a lit transparent decal mesh at export, and its checks.
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class SurfaceTests
    {
        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            return scene;
        }

        static Material DecalMaterial(string name, int priority = 0)
        {
            var shader = Shader.Find("Shader Graphs/Decal");
            T.Need(shader != null, "URP's Shader Graphs/Decal is in the project");
            var m = new Material(shader) { name = name };
            m.SetTexture("Base_Map", Art.Shared.CrateColor);
            if (m.HasProperty("_DrawOrder")) m.SetFloat("_DrawOrder", priority);
            return m;
        }

        /// <summary>a projector looking straight down at the floor in a corner of the starter, its box 0.6 m deep</summary>
        static DecalProjector Projector(Scene scene, TubeKitLevel level, Material m, Vector3 at, string name = "Decal")
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetParent(level.transform, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var p = go.AddComponent<DecalProjector>();
            p.material = m;
            p.size = new Vector3(0.5f, 0.5f, 0.6f);
            p.pivot = Vector3.zero;
            return p;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        [TkTest]
        static void DecalOnTheFloor()
        {
            var scene = Starter("DecalFloor", out var level);
            var p = Projector(scene, level, DecalMaterial("Arrow"), new Vector3(12f, 0.2f, 12f));
            var issues = Check(level);
            Issues.NoErrors(issues, "a decal on the floor");
            T.True(Issues.Find(issues, IssueLevel.Warning, "Decal Projector") == null, "no warning on the projector: " + Issues.Text(issues));
            var receivers = SurfaceDecals.Receivers(Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.gameObject.scene == scene).ToList());
            var start = SurfaceDecals.StartOf(Object.FindObjectsByType<TubeKitPlayerStart>(FindObjectsSortMode.None).ToList(), level);
            var g = SurfaceDecals.Clip(p, receivers, start, SurfaceFeature.MaxDecalTriangles);
            T.True(g.Triangles.Count >= 6, "the floor's top under the box is clipped into triangles: " + g.Triangles.Count / 3);
            float lift = SurfaceDecals.LiftAt(Vector3.Distance(start, p.transform.position));
            T.True(lift >= SurfaceDecals.MinLift && lift <= SurfaceDecals.MaxLift, "the lift is 2 to 10 mm: " + lift);
            var min = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var max = -min;
            for (int k = 0; k < g.Vertices.Count; k++)
            {
                var w = p.transform.TransformPoint(g.Vertices[k]);
                min = Vector3.Min(min, w);
                max = Vector3.Max(max, w);
                T.Near(lift, w.y, 1e-4f, "vertex " + k + " lies on the floor's top, lifted");
                var n = p.transform.TransformDirection(g.Normals[k]);
                T.True(Vector3.Dot(n, Vector3.up) > 0.999f, "vertex " + k + "'s normal faces up");
                T.True(g.Uvs[k].x > -1e-4f && g.Uvs[k].x < 1.0001f && g.Uvs[k].y > -1e-4f && g.Uvs[k].y < 1.0001f, "vertex " + k + "'s UV is inside the decal");
            }
            T.Near(11.75f, min.x, 1e-3f, "the decal ends at the box: left");
            T.Near(12.25f, max.x, 1e-3f, "the decal ends at the box: right");
            T.Near(11.75f, min.z, 1e-3f, "the decal ends at the box: near");
            T.Near(12.25f, max.z, 1e-3f, "the decal ends at the box: far");

            EditorSceneManager.SaveScene(scene);
            string folder = System.IO.Path.Combine(Ctx.DiskDir, "decal");
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new System.Collections.Generic.List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "items.json")), size);
            T.Equal(9, items.Version, "the package is format 9: it has a decal material");
            var doc = LevelReader.Read(System.IO.File.ReadAllText(System.IO.Path.Combine(folder, "levels.json")), items, size);
            T.Need(doc.Error == null && doc.Levels.Count == 1, "levels.json reads: " + doc.Error);
            var node = doc.Levels[0].Nodes.FirstOrDefault(x => x.Name == "Decal");
            T.Need(node != null && node.Mesh.HasValue && node.Materials.Count == 1, "the projector is a mesh node with one material");
            var mat = items.Material(node.Materials[0]);
            T.Need(mat != null, "its material is in items.json");
            T.True(mat.Lit && mat.Blend == "transparent" && mat.Decal == 0 && mat.Base != null, "lit transparent, draw order 0, with the base map");
            T.True(mat.Roughness == 1f && mat.Metal == 0f, "matte and not metal, as a Shader Graphs/Decal material has no Smoothness: roughness " + mat.Roughness + ", metal " + mat.Metal);
            T.Equal(g.Triangles.Count, items.Mesh(node.Mesh.Value).I, "the mesh has the clipped triangles");
        }

        [TkTest]
        static void PriorityAndLeftOutParts()
        {
            var scene = Starter("DecalPriority", out var level);
            var p = Projector(scene, level, DecalMaterial("High", 40), new Vector3(12f, 0.2f, 12f));
            p.startAngleFade = 30f;
            p.endAngleFade = 60f;
            var issues = Check(level);
            Issues.Expect(issues, IssueLevel.Info, "a Priority above 30", "Priority 40", "drawn as 30");
            Issues.Expect(issues, IssueLevel.Info, "Angle Fade", "Angle Fade");
            T.Equal(30, SurfaceDecals.Look(p, out _).Order, "the order is clamped to 30");
        }

        [TkTest]
        static void ProjectorProblems()
        {
            var scene = Starter("DecalProblems", out var level);
            Projector(scene, level, DecalMaterial("Air"), new Vector3(12f, 3f, 12f), "InTheAir");
            Issues.Expect(Check(level), IssueLevel.Warning, "a projector over nothing", "InTheAir touches no surface");

            var lit = new Material(Mats.Need(Mats.Lit)) { name = "NotADecal" };
            Projector(scene, level, lit, new Vector3(-12f, 0.2f, 12f), "WrongShader");
            Issues.Expect(Check(level), IssueLevel.Error, "a projector with a material TubeKit cannot read", "Shader Graphs/Decal");
            Object.DestroyImmediate(GameObject.Find("WrongShader"));

            var mover = new GameObject("Door");
            SceneManager.MoveGameObjectToScene(mover, scene);
            mover.transform.SetParent(level.transform, false);
            mover.AddComponent<Animator>();
            var moving = Projector(scene, level, DecalMaterial("Moves"), new Vector3(12f, 0.2f, -12f), "OnTheDoor");
            moving.transform.SetParent(mover.transform, true);
            Issues.Expect(Check(level), IssueLevel.Warning, "a projector that moves", "OnTheDoor moves with Door");
        }

        [TkTest]
        static void FloatingDecalMesh()
        {
            var scene = Starter("DecalFloat", out var level);
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Sticker";
            SceneManager.MoveGameObjectToScene(quad, scene);
            quad.transform.SetParent(level.transform, false);
            quad.transform.position = new Vector3(12f, 1.5f, 12f);
            var m = MaterialBridge.Import(new PkgMaterial { Id = "Sticker", Blend = "transparent", Lit = true, Decal = 2 }, x => null);
            quad.GetComponent<MeshRenderer>().sharedMaterial = m;
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            Issues.Expect(Check(level), IssueLevel.Warning, "a decal mesh in the air", "Sticker is drawn as a decal, but no surface");
            quad.transform.position = new Vector3(12f, 0.003f, 12f);
            quad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            T.True(Issues.Find(Check(level), IssueLevel.Warning, "Sticker is drawn as a decal") == null, "no warning once it lies on the floor");
        }
    }
}
