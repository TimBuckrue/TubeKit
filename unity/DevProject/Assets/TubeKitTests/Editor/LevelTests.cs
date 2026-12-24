// Levels made as scenes: the starter scene, the components, the checks with their fixes, the export into levels.json
// beside items.json (read back with TubeKit's own readers), the profile's levels list, and a level and an item sharing
// one material.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class LevelTests
    {
        /// <summary>the starter level, saved in the test's folder and open beside the test's scene</summary>
        static Scene Starter(string name, out TubeKitLevel level, TubeKitModProfile profile = null)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, profile, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        static GameObject In(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t.gameObject;
            return null;
        }

        static T Add<T>(Scene scene, string name, Vector3 at) where T : Component
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            return go.AddComponent<T>();
        }

        static SceneAsset Asset(Scene scene) => AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path);

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        [TkTest]
        static void StarterLevelIsReady()
        {
            var scene = Starter("Yard", out var level);
            T.Equal("Yard", level.id, "the ID is made from the name");
            T.Equal("Yard", level.displayName, "the name");
            T.Equal(LevelSky.Color, level.sky, "the sky is a color");
            var start = In(scene, "Player Start");
            var place = In(scene, "VendO Place");
            T.Need(start != null && start.GetComponent<TubeKitPlayerStart>() != null, "a player start");
            T.Need(place != null && place.GetComponent<TubeKitVendoPlace>() != null, "a VendO place");
            var toStart = Vector3.ProjectOnPlane(start.transform.position - place.transform.position, Vector3.up).normalized;
            T.True(Vector3.Dot(place.transform.forward, toStart) > 0.99f, "the VendO place faces the start");
            T.NotNull(In(scene, "Floor") != null ? In(scene, "Floor").GetComponent<BoxCollider>() : null, "the floor has a collider");
            var steel = In(scene, "Steel Wall");
            T.Equal("MildSteel_10mm", steel != null && steel.GetComponent<TubeKitSurface>() != null ? steel.GetComponent<TubeKitSurface>().surface : null, "the steel wall's surface");
            var sun = In(scene, "Sun") != null ? In(scene, "Sun").GetComponent<Light>() : null;
            T.True(sun != null && sun.type == LightType.Directional && sun.lightmapBakeType == LightmapBakeType.Realtime, "a real-time sun");
            var issues = Check(level);
            Issues.NoErrors(issues, "the starter level");
            Issues.Expect(issues, IssueLevel.Warning, "no picture yet", "no picture");
            T.Equal(1, issues.Count(i => i.Level == IssueLevel.Warning), "the picture is the only warning: " + Issues.Text(issues));
        }

        /// <summary>The inspector draws Default Surface with the game content list's search button, as TubeKit Item's and TubeKit Surface's are</summary>
        [TkTest]
        static void InspectorSurfaceHasSearch()
        {
            Starter("SurfacePick", out var level);
            T.True(TubeKitLevelEditor.IdFields.TryGetValue("defaultSurface", out var kind) && kind == IdKind.Surface, "Default Surface lists the game's surfaces");
            var so = new SerializedObject(level);
            foreach (var name in TubeKitLevelEditor.IdFields.Keys)
            {
                var p = so.FindProperty(name);
                T.True(p != null && p.propertyType == SerializedPropertyType.String, name + " is a text field of TubeKit Level, so the inspector draws it with the button");
            }
            // what a pick from the list writes, with undo, as on an item
            ContentIdField.Apply(new Object[] { level }, "defaultSurface", ContentIdField.ToValue(IdKind.Surface, "MildSteel_10mm"));
            T.Equal("MildSteel_10mm", level.defaultSurface, "a pick sets the level's Default Surface");
            T.Empty(Check(level).Where(i => i.Message.IndexOf("surface", System.StringComparison.OrdinalIgnoreCase) >= 0).Select(i => i.Message), "no surface problem after the pick");
        }

        [TkTest]
        static void StarterKeepsAnUntitledSceneAsItIs()
        {
            // the test's own scene is untitled, as a fresh project and batch mode start: Unity refuses a new scene added
            // beside it, so the starter writes the level's scene file and opens it beside the untitled one
            var untitled = SceneManager.GetActiveScene();
            T.Need(string.IsNullOrEmpty(untitled.path), "the test starts on an untitled scene");
            var mine = new GameObject("Unsaved Work");
            EditorSceneManager.MarkSceneDirty(untitled);
            var scene = Starter("BesideUntitled", out _);
            T.Equal(Ctx.AssetDir + "/BesideUntitled.unity", scene.path, "the level's scene is saved in its folder");
            T.True(untitled.IsValid() && untitled.isLoaded && untitled.isDirty, "the untitled scene is still open, with its unsaved changes");
            T.True(mine != null && mine.scene == untitled, "its object is still there");
            T.True(SceneManager.GetActiveScene() == untitled, "the untitled scene is still the active one");
        }

        [TkTest]
        static void StarterIsAddedToTheProfile()
        {
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            AssetDatabase.CreateAsset(profile, Ctx.AssetDir + "/Profile.asset");
            var scene = Starter("Listed", out _, profile);
            T.Equal(1, profile.levels.Count, "one level in the profile");
            T.True(profile.levels[0] == Asset(scene), "the level's scene");
            var issues = ModBuild.Check(profile);
            T.True(issues.All(i => i.Message.IndexOf("at least one item", System.StringComparison.Ordinal) < 0), "a mod of levels alone needs no item: " + Issues.Text(issues));
        }

        [TkTest]
        static void ProfileLevelsList()
        {
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            var mat = Mats.Save(Mats.Plain("NotAScene", Color.white), Ctx.AssetDir);
            profile.levels = new List<Object> { null, mat };
            var issues = ModBuild.Check(profile);
            var empty = Issues.Expect(issues, IssueLevel.Error, "an empty line", "Line 1 of the levels list is empty");
            T.Equal("levels", empty != null ? empty.Path : null, "it is under the levels field");
            Issues.Expect(issues, IssueLevel.Error, "a material is not a scene", "is not a scene");
            Object.DestroyImmediate(profile);
        }

        [TkTest]
        static void MissingStartAndFloor()
        {
            var scene = Starter("NoStart", out var level);
            Object.DestroyImmediate(In(scene, "Player Start"));
            var i = Issues.Expect(Check(level), IssueLevel.Error, "no start", "no TubeKit Player Start");
            T.Need(i != null && i.Fix != null, "a fix adds one");
            i.Fix();
            var start = In(scene, "Player Start");
            T.True(start != null && start.GetComponent<TubeKitPlayerStart>() != null, "the fix added a player start");
            T.True(Issues.Find(Check(level), IssueLevel.Error, "Player Start") == null, "no error after the fix");

            start.transform.position = new Vector3(100f, 0f, 100f);
            var hole = Issues.Expect(Check(level), IssueLevel.Error, "nothing under the start", "Nothing below the TubeKit Player Start");
            T.Need(hole != null && hole.Fix != null, "a fix adds a floor");
            hole.Fix();
            T.True(Issues.Find(Check(level), IssueLevel.Error, "Nothing below") == null, "the floor holds the player after the fix: " + Issues.Text(Check(level)));

            start.transform.position = new Vector3(0f, 3f, 0f);
            Issues.Expect(Check(level), IssueLevel.Warning, "a start in the air", "above the floor");

            Object.DestroyImmediate(In(scene, "VendO Place"));
            var v = Issues.Expect(Check(level), IssueLevel.Warning, "no VendO place", "no TubeKit VendO Place");
            T.Need(v != null && v.Fix != null, "a fix adds one");
            v.Fix();
            T.True(In(scene, "VendO Place") != null, "the fix added a VendO place");
        }

        [TkTest]
        static void LightRules()
        {
            var scene = Starter("Lights", out var level);
            var sun2 = Add<Light>(scene, "Second Sun", Vector3.zero);
            sun2.type = LightType.Directional;
            Issues.Expect(Check(level), IssueLevel.Error, "two suns", "2 directional lights");
            Object.DestroyImmediate(sun2.gameObject);

            // a Baked light is the lighting feature's: before a bake, a warning with a fix, and with a bake, no message
            var baked = Add<Light>(scene, "Baked Lamp", new Vector3(0f, 3f, 0f));
            baked.type = LightType.Point;
            baked.lightmapBakeType = LightmapBakeType.Baked;
            var before = LightmapSettings.lightmaps;
            var mode = LightmapSettings.lightmapsMode;
            var map = new Texture2D(4, 4, TextureFormat.RGBAHalf, false, true) { name = "Fake lightmap" };
            try
            {
                LightmapSettings.lightmaps = new LightmapData[0];
                var issues = Check(level);
                T.True(Issues.Find(issues, IssueLevel.Error, "is Baked") == null, "a Baked light is no error: " + Issues.Text(issues));
                var b = Issues.Expect(issues, IssueLevel.Warning, "a baked light with no bake", "Baked Lamp is Baked, and the scene has no bake yet");
                T.Need(b != null && b.Fix != null && b.FixLabel == "Set to Realtime", "a fix sets it to Realtime");
                b.Fix();
                T.Equal(LightmapBakeType.Realtime, baked.lightmapBakeType, "Realtime after the fix");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "is Baked") == null, "no message once it is Realtime");

                baked.lightmapBakeType = LightmapBakeType.Baked;
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = map } };
                LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
                var withBake = Check(level);
                T.True(!withBake.Any(i => i.Message.Contains("Baked Lamp")), "with a bake, a Baked light gives no message: " + Issues.Text(withBake));
            }
            finally
            {
                LightmapSettings.lightmaps = before;
                LightmapSettings.lightmapsMode = mode;
                Object.DestroyImmediate(map);
            }
            Object.DestroyImmediate(baked.gameObject);

            for (int k = 0; k < LevelPass.MostLevelLights + 1; k++)
            {
                var l = Add<Light>(scene, "Lamp " + k, new Vector3(k - 12f, 2f, 0f));
                l.type = LightType.Point;
                l.range = 3f;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                if (k == LevelPass.MostLevelLights - 1)
                    T.True(Issues.Find(Check(level), IssueLevel.Warning, "point and spot lights") == null, "24 lights leave room for the game's own");
            }
            var many = Issues.Expect(Check(level), IssueLevel.Warning, "25 lights", "at most 32");
            T.True(many != null && many.Message.StartsWith("The level has 25 point and spot lights."), "the count is in the message");

            var area = Add<Light>(scene, "Area", Vector3.up);
            area.type = LightType.Rectangle;
            Issues.Expect(Check(level), IssueLevel.Error, "an area light", "area light");
        }

        [TkTest]
        static void ShadersSurfacesAndLeftOut()
        {
            var scene = Starter("Rules", out var level);
            var wall = In(scene, "Concrete Wall");
            var bad = new Material(Mats.Need("Unlit/Color")) { name = "Builtin Unlit" };
            wall.GetComponent<MeshRenderer>().sharedMaterial = bad;
            Issues.Expect(Check(level), IssueLevel.Error, "a shader the game does not have", "which TubeKit cannot export");
            wall.GetComponent<MeshRenderer>().sharedMaterial = Mats.Plain("Concrete Again", Color.gray);

            level.defaultSurface = "";
            var s = Issues.Expect(Check(level), IssueLevel.Warning, "colliders without a surface", "no surface");
            T.Need(s != null && s.Fix != null, "a fix sets a default surface");
            s.Fix();
            T.Equal("Concrete_Solid", level.defaultSurface, "the default after the fix");

            var trigger = wall.AddComponent<SphereCollider>();
            trigger.isTrigger = true;
            Issues.Expect(Check(level), IssueLevel.Warning, "a trigger", "Is Trigger");
            Object.DestroyImmediate(trigger);
            wall.AddComponent<Rigidbody>();
            Issues.Expect(Check(level), IssueLevel.Info, "a rigidbody is left out", "rigidbodies");

            var skinned = new GameObject("Skinned");
            SceneManager.MoveGameObjectToScene(skinned, scene);
            skinned.AddComponent<SkinnedMeshRenderer>();
            // a skinned mesh is exported in its scene pose (LevelPassSkinned.cs, SkinnedTests): one with no mesh is the error
            Issues.Expect(Check(level), IssueLevel.Error, "a skinned mesh with no mesh", "has a Skinned Mesh Renderer but no mesh");
            T.True(Issues.Find(Check(level), IssueLevel.Error, "which a level cannot have") == null, "nothing says a level cannot have a skinned mesh");
            Object.DestroyImmediate(skinned);

            level.id = "Bad Id";
            var id = Issues.Expect(Check(level), IssueLevel.Error, "a bad ID", "letters, digits, and underscores");
            T.Need(id != null && id.Fix != null, "a fix");
            id.Fix();
            T.Equal("BadId", level.id, "the ID after the fix");
            level.sceneGuid = LevelReader.IndoorRangeGuid;
            Issues.Expect(Check(level), IssueLevel.Error, "the Indoor Range's scene ID", "Indoor Range's own");
        }

        [TkTest]
        static void ExportWritesLevelsJson()
        {
            var scene = Starter("Export", out var level);
            level.fog = LevelFog.Fog;
            level.fogDensity = 0.01f;
            // a picture: a PNG asset beside the scene
            var px = new Texture2D(64, 32, TextureFormat.RGB24, false);
            File.WriteAllBytes(Files.Full(Ctx.AssetDir + "/Export Picture.png"), px.EncodeToPNG());
            Object.DestroyImmediate(px);
            AssetDatabase.ImportAsset(Ctx.AssetDir + "/Export Picture.png");
            level.picture = AssetDatabase.LoadAssetAtPath<Texture2D>(Ctx.AssetDir + "/Export Picture.png");
            EditorSceneManager.SaveScene(scene);

            string folder = Path.Combine(Ctx.DiskDir, "items");
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new List<Object> { Asset(scene) } });
            Issues.NoErrors(r.Issues, "the export");
            T.Need(r.Ok && r.CheckedLevels != null, "the export ran the level reader: " + Issues.Text(r.Issues));
            T.Equal(1, r.CheckedLevels.Levels.Count, "one level read back");
            T.Equal(0, r.CheckedLevels.Skipped.Count, "nothing left out");
            foreach (var f in new[] { "items.json", "levels.json", "levels/Export.png" })
                T.True(File.Exists(Path.Combine(folder, f.Replace('/', Path.DirectorySeparatorChar))), f + " is written");

            // read back from the disk as the game reads it
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            T.True(items.Error == null, "items.json reads: " + items.Error);
            T.Equal(0, items.Items.Count, "no item");
            T.Equal(3, items.Materials.Count, "the level's three materials are in items.json");
            var doc = LevelReader.Read(File.ReadAllText(Path.Combine(folder, "levels.json")), items, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            var l = doc.Levels.Count == 1 ? doc.Levels[0] : null;
            T.Need(l != null, "the level");
            T.Equal("Export", l.Id, "its ID");
            T.Equal("levels/Export.png", l.Picture, "its picture");
            T.Near(new[] { 0f, 0f, 0f }, l.SpawnPos, 1e-4f, "the start");
            T.Near(new[] { -2.5f, 0f, 2.5f }, l.VendoPos, 1e-4f, "the VendO place");
            T.Near(new[] { level.skyColor.r, level.skyColor.g, level.skyColor.b, 1f }, l.Sky, 1e-4f, "the sky");
            T.Near(0.01f, l.FogDensity, 1e-5f, "the fog");
            T.Equal("Concrete_Solid", l.Surface, "the default surface");
            var floor = l.Nodes.FirstOrDefault(n => n.Name == "Floor");
            T.Need(floor != null, "the floor is a node");
            T.Equal("cube", floor.Primitive, "a cube is drawn by the game's own cube");
            T.Equal("box", floor.Colliders.Count == 1 ? floor.Colliders[0].Shape : null, "with its box collider");
            var steel = l.Nodes.FirstOrDefault(n => n.Name == "Steel Wall");
            T.Equal("MildSteel_10mm", steel != null ? steel.Surface : null, "the steel wall's own surface");
            T.Equal(1, l.Nodes.Count(n => n.Light != null && n.Light.Type == "directional"), "the sun");
            T.True(l.Nodes.All(n => n.Name != "Player Start" && n.Name != "VendO Place" && n.Name != "Level"), "markers with nothing to draw are not nodes");
        }

        [TkTest]
        static void MeshCollidersAndSharedMaterials()
        {
            var scene = Starter("Shared", out var level);
            var steel = In(scene, "Steel Wall").GetComponent<MeshRenderer>().sharedMaterial;
            // a mesh of its own with a mesh collider that is not convex: a level may have it, an item may not
            var ramp = new GameObject("Ramp");
            SceneManager.MoveGameObjectToScene(ramp, scene);
            var mesh = Object.Instantiate(Items.PrimitiveMesh(PrimitiveType.Cube));
            mesh.name = "Ramp Mesh";
            AssetDatabase.CreateAsset(mesh, Ctx.AssetDir + "/Ramp Mesh.asset");
            Items.Draw(ramp, mesh, steel);
            ramp.AddComponent<MeshCollider>().sharedMesh = mesh;
            EditorSceneManager.SaveScene(scene);
            // an item that uses the steel wall's material
            var item = Items.SimpleProp("SteelBox");
            item.GetComponentInChildren<MeshRenderer>().sharedMaterial = steel;
            var prefab = Items.SavePrefab(item, Ctx.AssetDir);

            var r = ItemExporter.Build(new[] { prefab }, new ExportOptions { Levels = new List<Object> { Asset(scene) } });
            Issues.NoErrors(r.Issues, "the export");
            T.Need(r.Build != null && r.CheckedLevels != null && r.CheckedLevels.Levels.Count == 1, "the level was read back: " + Issues.Text(r.Issues));
            T.Equal(1, r.Build.Doc.Materials.Count(m => m.Id == steel.name), "the item and the level share the steel material once");
            var node = r.CheckedLevels.Levels[0].Nodes.First(n => n.Name == "Ramp");
            T.Equal("mesh", node.Colliders.Count == 1 ? node.Colliders[0].Shape : null, "the ramp's collider is a mesh collider that is not convex");
            T.True(node.Mesh.HasValue && node.Colliders[0].Mesh == node.Mesh, "the drawn mesh and the collider's mesh are one mesh in meshes.bin");
            T.Equal(1, r.ItemIds.Count, "the item was written too");
        }
    }
}
