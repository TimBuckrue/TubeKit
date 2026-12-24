// The level export's checks of flat Mesh Colliders (MeshFaces.cs): a double-faced quad gets the warning and its fix, a
// double-faced triangle gets the warning with no fix (a Box Collider would cover more than it), and an upright quad of
// one face gets a note with the fix, which a floor or a slope does not. Each test makes a level with the starter.
using TubeKit.Unity.Editor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class WallFacesTests
    {
        static Mesh Plane(bool both, bool triangle)
        {
            var m = new Mesh { name = "Test wall" };
            m.vertices = new[] { new Vector3(-1f, 0f, 0f), new Vector3(-1f, 2f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 2f, 0f) };
            var one = triangle ? new[] { 0, 1, 2 } : new[] { 0, 1, 2, 2, 1, 3 };
            if (!both) m.triangles = one;
            else
            {
                var t = new int[one.Length * 2];
                for (int i = 0; i < one.Length; i += 3)
                {
                    t[i] = one[i]; t[i + 1] = one[i + 1]; t[i + 2] = one[i + 2];
                    t[one.Length + i] = one[i]; t[one.Length + i + 1] = one[i + 2]; t[one.Length + i + 2] = one[i + 1];
                }
                m.triangles = t;
            }
            m.RecalculateBounds();
            return m;
        }

        static GameObject Wall(Scene scene, string name, Mesh mesh)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = new Vector3(0f, 0f, 5f);
            go.layer = 3;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            Physics.SyncTransforms();
            return LevelExporter.Validate(level);
        }

        [TkTest]
        static void CountsPairs()
        {
            T.Equal(0, MeshFaces.DoubledPairs(Plane(false, false)), "a quad of one face");
            T.Equal(2, MeshFaces.DoubledPairs(Plane(true, false)), "a quad with faces both ways: two pairs");
            T.Equal(1, MeshFaces.DoubledPairs(Plane(true, true)), "a triangle with faces both ways");
        }

        /// <summary>a flat wall of one face gets a note with the fix, and the same mesh laid down as a floor gets none</summary>
        [TkTest]
        static void NotesAWallOfOneFace()
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/WallOneFace.unity", "WallOneFace", null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            var level = LevelStarter.FindLevel(scene);
            var wall = Wall(scene, "Open Wall", Plane(false, false));
            var i = Issues.Expect(Check(level), IssueLevel.Info, "an upright wall of one face", "Open Wall", "flat wall of one face", "stops shots on its face only");
            T.True(i != null && i.Fix != null && i.FixLabel == "Use a Box Collider", "the note offers a Box Collider");
            T.True(Issues.Find(Check(level), IssueLevel.Warning, "Open Wall") == null, "a note, not a warning");
            wall.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Open Wall", "flat wall of one face") == null, "no note for the same face laid down as a floor");
            wall.transform.rotation = Quaternion.Euler(40f, 0f, 0f);
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Open Wall", "flat wall of one face") == null, "no note for a slope 50° from level");
            wall.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
            i = Issues.Find(Check(level), IssueLevel.Info, "Open Wall", "flat wall of one face");
            T.Need(i != null && i.Fix != null, "the note again when upright");
            i.Fix();
            T.True(wall.GetComponent<BoxCollider>() != null && wall.GetComponent<MeshCollider>() == null, "the fix puts a Box Collider in its place");
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Open Wall", "flat wall of one face") == null, "no note after the fix");
        }

        [TkTest]
        static void WarnsAndFixes()
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/WallFaces.unity", "WallFaces", null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            var level = LevelStarter.FindLevel(scene);
            var good = Wall(scene, "Good Wall", Plane(false, false));
            T.True(Issues.Find(Check(level), IssueLevel.Warning, "Good Wall", "faces both ways") == null, "no warning for a wall of one face");
            Object.DestroyImmediate(good);
            T.True(Issues.Find(Check(level), IssueLevel.Info, "flat wall of one face") == null, "no note for the starter's own walls and floor");

            var tri = Wall(scene, "Odd Wall", Plane(true, true));
            var i = Issues.Expect(Check(level), IssueLevel.Warning, "a double-faced triangle", "Odd Wall", "faces both ways at the same place (1 pair)");
            T.True(i != null && i.Fix == null, "no fix: a box would cover more than the triangle");
            Object.DestroyImmediate(tri);

            var wall = Wall(scene, "Thin Wall", Plane(true, false));
            i = Issues.Expect(Check(level), IssueLevel.Warning, "a double-faced quad", "Thin Wall", "faces both ways at the same place (2 pairs)");
            T.Need(i != null && i.Fix != null && i.FixLabel == "Use a Box Collider", "the fix uses a Box Collider");
            i.Fix();
            var bc = wall.GetComponent<BoxCollider>();
            T.True(wall.GetComponent<MeshCollider>() == null && bc != null, "the Mesh Collider is replaced");
            T.Near(new[] { 0f, 1f, 0f }, new[] { bc.center.x, bc.center.y, bc.center.z }, 1e-4f, "the box stands where the wall stood");
            T.Near(new[] { 2f, 2f, MeshFaces.BoxThickness }, new[] { bc.size.x, bc.size.y, bc.size.z }, 1e-4f, "the box is the wall's size, 2 cm deep");
            T.True(Issues.Find(Check(level), IssueLevel.Warning, "Thin Wall", "faces both ways") == null, "no warning after the fix");
        }
    }
}
