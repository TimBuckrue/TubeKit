// The level feature "spawns" in TubeKit for Unity: TubeKit Spawn of the kind Item exported into levels.json and read back,
// a spawn that waits for a signal written with its node, and the item checks with their fixes. Each test makes a level
// with the starter (a 30 x 30 m floor whose top is at 0) and its own game content list, so the developer's own listing
// does not matter.
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class SpawnTests
    {
        const string Steel = "extref://footlong.base/Item/Target_PopSteelPlate20cm";
        const string Sosig = "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee";
        const string TestSosig = "extref://footlong.base/SosigProfile/Melee Test";
        // the steel plate's size in the test listing: 0.3 wide, 0.6 high, 0.2 deep, its root at the bottom
        static readonly Bounds SteelBox = new Bounds(new Vector3(0f, 0.3f, 0f), new Vector3(0.3f, 0.6f, 0.2f));

        /// <summary>a game content list of one item with its size and one Sosig profile, in the test's folder, used until the test ends</summary>
        static void Listing()
        {
            string path = Path.Combine(Ctx.DiskDir, "content.json");
            Directory.CreateDirectory(Ctx.DiskDir);
            File.WriteAllText(path, "{\"format\": 1, \"kind\": \"tubekit-content\", \"kinds\": {"
                                    + "\"items\": [{\"id\": \"" + Steel + "\", \"name\": \"Target_PopSteelPlate20cm\", \"source\": \"game\", \"bounds\": [0, 0.3, 0, 0.3, 0.6, 0.2]}],"
                                    + "\"sosig-profiles\": [{\"id\": \"" + Sosig + "\", \"name\": \"SProfile_Greydog_Basic_Melee\", \"source\": \"game\", \"displayName\": \"Greydog\", \"family\": \"Greydog\", \"role\": \"None\", \"spawnable\": true},"
                                    + "{\"id\": \"" + TestSosig + "\", \"name\": \"Melee Test\", \"source\": \"game\", \"family\": \"None\", \"spawnable\": false}]"
                                    + "}, \"complete\": true}");
            SpawnContent.PathOverride = path;
            SpawnContent.Reload();
            SpawnContent.ForgetOwnItems();
        }

        static void Done()
        {
            SpawnContent.PathOverride = null;
            SpawnContent.Reload();
            SpawnContent.ForgetOwnItems();
        }

        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        static TubeKitSpawn Spawn(Scene scene, string name, string item, Vector3 at)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "item";
            s.item = item;
            return s;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            Physics.SyncTransforms();
            return LevelExporter.Validate(level);
        }

        static LvlLevel ExportAndRead(Scene scene, string folderName, IList<GameObject> items, out string json)
        {
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(items ?? new GameObject[0], folder, new ExportOptions { Levels = new List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var pkg = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, pkg, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.Need(doc.Levels.Count == 1, "one level read back");
            return doc.Levels[0];
        }

        /// <summary>the kinds are found by themselves, and Item is first</summary>
        [TkTest]
        static void KindsAreFound()
        {
            T.Need(SpawnKinds.All.Length >= 1, "at least one kind of spawn");
            T.Equal("item", SpawnKinds.All[0].Word, "the first kind is Item");
            T.True(SpawnKinds.Of("item") is ItemSpawnKind, "item is ItemSpawnKind");
            T.True(LevelFeatureList.Find("spawns") != null, "the feature spawns is in the list");
        }

        /// <summary>the gizmo's arrow only where the shooting side is measured (levels-facing): the classic popper's front, no other item</summary>
        [TkTest]
        static void SteelShowsItsShootingSide()
        {
            const string game = "extref://footlong.base/Item/";
            T.Equal(Vector3.forward, ItemSpawnKind.ShotFrom(game + "Target_PopSteelClassicNoReset"), "the classic popper is shot on its front");
            foreach (var id in new[] { "Target_PopSteelPlate20cm", "Target_PopSteelPlate30cmNoReset", "Target_PopSteelClassicMini", "Target_PopSteelPepper", "Target_PopSteelPepperMiniNoReset", "Target_SpinnerTexasStar4Sandbox", "Crate" })
                T.True(ItemSpawnKind.ShotFrom(game + id) == null, "no arrow for " + id + ", whose side is not measured");
            T.True(ItemSpawnKind.ShotFrom("") == null && ItemSpawnKind.ShotFrom(null) == null, "no arrow with no item");
            // the arrow: from the box's middle height on the shooting side, as long as the box is tall, never under 0.5 m
            var (from, to) = ItemSpawnKind.Arrow(new Bounds(new Vector3(0f, 0.6f, 0f), new Vector3(0.4f, 1.2f, 0.3f)), Vector3.forward);
            T.Near(new[] { 0f, 0.6f, 0.15f }, new[] { from.x, from.y, from.z }, 1e-4f, "it starts on the front face at the middle height");
            T.Near(new[] { 0f, 0.6f, 1.35f }, new[] { to.x, to.y, to.z }, 1e-4f, "it is as long as the box is tall, straight out");
            (from, to) = ItemSpawnKind.Arrow(new Bounds(new Vector3(0f, 0.1f, 0f), new Vector3(0.2f, 0.2f, 0.1f)), Vector3.back);
            T.Near(new[] { 0f, 0.1f, -0.05f - ItemSpawnKind.ShortestArrow }, new[] { to.x, to.y, to.z }, 1e-4f, "a small box's arrow is 0.5 m, out of its back");
        }

        /// <summary>a game item and a spawn that waits for a signal are written and read back with their place, turn, start, and node</summary>
        [TkTest]
        static void ItemSpawnsExportAndReadBack()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnExport", out var level);
                var a = Spawn(scene, "Plate", Steel, new Vector3(1f, 0f, 4f));
                a.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var b = Spawn(scene, "Later Plate", Steel, new Vector3(-1f, 0f, 4f));
                b.starts = SpawnStarts.Signal;
                // what starts it: a TubeKit On Signal set to Spawn on it, and a trigger that sends its signal (JoinTests)
                var on = b.gameObject.AddComponent<TubeKitOnSignal>();
                on.signal = "Drop";
                on.action = SpawnsFeature.DoSpawn;
                var button = new GameObject("Button");
                SceneManager.MoveGameObjectToScene(button, scene);
                var press = button.AddComponent<TubeKitTrigger>();
                press.when = TriggerWhen.TheLevelLoads;
                press.send = "Drop";
                Issues.NoErrors(Check(level), "two item spawns on the floor");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "Plate") == null, "no warning about them: " + Issues.Text(Check(level)));
                var l = ExportAndRead(scene, "items", null, out string json);
                var spawns = SpawnsFeature.Of(l);
                T.Need(spawns.Count == 2, "two spawns read back");
                var sa = spawns.Find(s => !s.WaitsForSignal);
                var sb = spawns.Find(s => s.WaitsForSignal);
                T.Need(sa != null && sb != null, "one starts on load, one waits for a signal");
                T.Equal(Steel, sa.Parts.Get<ItemSpawn>().Id, "the item's ID");
                T.False(sa.Parts.Get<ItemSpawn>().Own, "a game item");
                T.Near(new[] { 1f, 0f, 4f }, sa.Pos, 1e-4f, "its place");
                T.Near(new[] { 0f, 0.7071068f, 0f, 0.7071068f }, sa.Rot, 1e-4f, "its turn");
                T.False(sa.Node.HasValue, "a spawn that starts on load names no node");
                T.True(sb.Node.HasValue && l.Nodes[sb.Node.Value].Name == "Later Plate", "the waiting spawn names the node of its object");
                T.True(json.Contains("\"starts\": \"signal\""), "starts is written for the waiting spawn");
                // the On Signal and the trigger that start the waiting spawn are the motion feature's listeners and
                // triggers: without them the spawn never appears, so the level is wrong for an older TubeKit and the
                // motion feature sets minReader 2 (docs\LEVEL_FEATURES.md, "minReader"). Spawns alone keep 1 (below)
                T.True(json.Contains("\"minReader\": 2,"), "minReader 2 with the signal's trigger and listener");
            }
            finally { Done(); }
        }

        /// <summary>
        /// a level whose spawns all start with the level keeps minReader 1: an older TubeKit builds it without them,
        /// as the level still is what it was meant to be
        /// </summary>
        [TkTest]
        static void LoadSpawnsKeepMinReaderOne()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnMinReader", out var level);
                Spawn(scene, "Plate", Steel, new Vector3(1f, 0f, 4f));
                Spawn(scene, "Second Plate", Steel, new Vector3(-1f, 0f, 4f));
                Issues.NoErrors(Check(level), "two item spawns that start with the level");
                ExportAndRead(scene, "minreader", null, out string json);
                T.True(json.Contains("\"spawns\""), "the spawns are written");
                T.True(json.Contains("\"minReader\": 1,"), "minReader stays 1 for spawns that start with the level");
            }
            finally { Done(); }
        }

        /// <summary>
        /// the first TubeKit VendO Place is the level's own VendO, and each further one is the game's VendO item placed
        /// there: no error, the level's vendo is the first place, and the others are item spawns that start with the level
        /// </summary>
        [TkTest]
        static void MoreVendoPlacesAreVendosOfTheirOwn()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnVendos", out var level);
                TubeKitVendoPlace first = null;
                foreach (var root in scene.GetRootGameObjects())
                    if (first == null) first = root.GetComponentInChildren<TubeKitVendoPlace>(false);
                T.Need(first != null, "the starter's VendO place");
                var l0 = ExportAndRead(scene, "vendos0", null, out string json0);
                T.Equal(0, SpawnsFeature.Of(l0).Count, "one place: no spawn");
                T.False(json0.Contains("\"spawns\""), "one place writes no spawns");
                foreach (var at in new[] { new Vector3(5f, 0f, 6f), new Vector3(-5f, 0f, 6f) })
                {
                    var go = new GameObject("VendO Place " + at.x);
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
                    go.AddComponent<TubeKitVendoPlace>();
                }
                var issues = Check(level);
                Issues.NoErrors(issues, "three VendO places");
                T.True(Issues.Find(issues, IssueLevel.Warning, "VendO") == null, "no warning about them: " + Issues.Text(issues));
                var l = ExportAndRead(scene, "vendos", null, out string json);
                var fp = first.transform.position;
                T.Near(new[] { fp.x, fp.y, fp.z }, l.VendoPos, 1e-4f, "the level's own VendO stands at the first place");
                var spawns = SpawnsFeature.Of(l);
                T.Need(spawns.Count == 2, "two further VendOs: " + spawns.Count);
                foreach (var sp in spawns)
                {
                    T.Equal(SpawnsFeature.VendoItem, sp.Parts.Get<ItemSpawn>().Id, "the game's VendO item");
                    T.False(sp.Parts.Get<ItemSpawn>().Own, "a game item");
                    T.False(sp.WaitsForSignal, "it starts with the level");
                    T.Near(new[] { 0f, 1f, 0f, 0f }, new[] { Mathf.Abs(sp.Rot[0]), Mathf.Abs(sp.Rot[1]), Mathf.Abs(sp.Rot[2]), Mathf.Abs(sp.Rot[3]) }, 1e-4f, "its turn");
                }
                T.True(spawns.Exists(sp => Mathf.Abs(sp.Pos[0] - 5f) < 1e-4f) && spawns.Exists(sp => Mathf.Abs(sp.Pos[0] + 5f) < 1e-4f), "each at its place");
                T.True(json.Contains("\"minReader\": 1,"), "minReader stays 1");
            }
            finally { Done(); }
        }

        /// <summary>no item, a name without extref://, an ID the listing lacks, and an enemy named as an item</summary>
        [TkTest]
        static void ItemIdChecks()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnIds", out var level);
                var empty = Spawn(scene, "Empty", "", new Vector3(0f, 0f, 3f));
                var e = Issues.Expect(Check(level), IssueLevel.Error, "no item", "Empty", "names no item");
                T.True(e != null && e.FixLabel == "Choose an item", "the fix opens the search list");
                Object.DestroyImmediate(empty.gameObject);

                var shortName = Spawn(scene, "Short", "Target_PopSteelPlate20cm", new Vector3(0f, 0f, 3f));
                var s = Issues.Expect(Check(level), IssueLevel.Error, "a game item's name", "Short", "not one of this mod's items");
                T.Need(s != null && s.Fix != null && s.FixLabel == "Use the game's Target_PopSteelPlate20cm", "the fix takes the game item");
                s.Fix();
                T.Equal(Steel, shortName.item, "the full content ID after the fix");
                Object.DestroyImmediate(shortName.gameObject);

                var unknown = Spawn(scene, "Unknown", "extref://footlong.base/NoSuchThing", new Vector3(0f, 0f, 3f));
                Issues.Expect(Check(level), IssueLevel.Warning, "an ID the listing lacks", "Unknown", "content list does not have");
                Object.DestroyImmediate(unknown.gameObject);

                var wrongPath = Spawn(scene, "WrongPath", "extref://footlong.base/Target_PopSteelPlate20cm", new Vector3(0f, 0f, 3f));
                var wp = Issues.Expect(Check(level), IssueLevel.Warning, "an ID under the wrong path", "WrongPath", "The game's item of that name is");
                T.Need(wp != null && wp.Fix != null && wp.FixLabel == "Use " + Steel, "the fix takes the listing's ID");
                wp.Fix();
                T.Equal(Steel, wrongPath.item, "the listing's ID after the fix");
                Object.DestroyImmediate(wrongPath.gameObject);

                Spawn(scene, "Enemy", Sosig, new Vector3(0f, 0f, 3f));
                Issues.Expect(Check(level), IssueLevel.Error, "an enemy as an item", "Enemy", "an enemy, not an item");
            }
            finally { Done(); }
        }

        /// <summary>an item high above the floor and one sunk into it: warnings whose fix sets the box on the floor</summary>
        [TkTest]
        static void PlacementChecksAndLift()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnPlace", out var level);
                var high = Spawn(scene, "High", Steel, new Vector3(2f, 8f, 3f));
                var w = Issues.Expect(Check(level), IssueLevel.Warning, "no ground below", "High", "no ground within 5 m");
                T.Need(w != null && w.Fix != null && w.FixLabel == "Lift it onto the ground below", "the fix lifts it");
                w.Fix();
                T.Near(0.005f, high.transform.position.y, 1e-3f, "the box's bottom rests on the floor's top");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "High", "no ground") == null, "no warning after the fix");

                var sunk = Spawn(scene, "Sunk", Steel, new Vector3(-2f, -0.3f, 3f));
                var i = Issues.Expect(Check(level), IssueLevel.Warning, "inside a collider", "Sunk", "stands inside");
                T.Need(i != null && i.Fix != null, "a fix");
                i.Fix();
                T.Near(0.005f, sunk.transform.position.y, 1e-3f, "lifted onto the floor's top");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "Sunk", "stands inside") == null, "no warning after the fix");
                T.True(SpawnContent.Item(Steel).Box.Value.size == SteelBox.size, "the listing's size is the box");
            }
            finally { Done(); }
        }

        /// <summary>an item of the mod: listed by a profile of the level, read back as own, and a warning with its fix when the VendO does not list it</summary>
        [TkTest]
        static void OwnItemSpawn()
        {
            Listing();
            try
            {
                var scene = Starter("SpawnOwn", out var level);
                EditorSceneManager.SaveScene(scene);
                var root = new GameObject("Crate");
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cube.transform.SetParent(root.transform, false);
                cube.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                cube.transform.localScale = Vector3.one * 0.5f;
                var it = root.AddComponent<TubeKitItem>();
                it.id = "Crate";
                it.displayName = "Test Crate";
                it.vendo.listed = false;
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, Ctx.AssetDir + "/Crate.prefab");
                Object.DestroyImmediate(root);
                var p = ScriptableObject.CreateInstance<TubeKitModProfile>();
                p.items.Add(prefab);
                p.levels.Add(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path));
                AssetDatabase.CreateAsset(p, Ctx.AssetDir + "/SpawnProfile.asset");
                SpawnContent.ForgetOwnItems();

                var s = Spawn(scene, "Own", "Crate", new Vector3(0f, 0f, 2f));
                var own = SpawnContent.OwnItems(scene).Find(o => o.Id == "Crate");
                T.Need(own != null, "the profile's item is one of the level's own items");
                T.Near(0.5f, own.Box.size.y, 1e-3f, "its box is its cube");
                var w = Issues.Expect(Check(level), IssueLevel.Warning, "not in the VendO", "Own", "VendO does not list");
                T.Need(w != null && w.FixLabel == "List it in the VendO", "the fix lists it");
                w.Fix();
                T.True(prefab.GetComponent<TubeKitItem>().vendo.listed, "listed after the fix");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "Own", "VendO") == null, "no warning after the fix");
                T.True(ItemSpawnKind.Rows(s).Exists(r => r.Value == "Crate" && r.Label.StartsWith("This mod")), "the search list offers it first as this mod's");
                var l = ExportAndRead(scene, "items", new[] { prefab }, out _);
                var read = SpawnsFeature.Of(l);
                T.Need(read.Count == 1, "one spawn read back");
                T.True(read[0].Parts.Get<ItemSpawn>().Own, "read back as an item of the package");
            }
            finally { Done(); }
        }

        static TubeKitSpawn EnemySpawn(Scene scene, string name, string profile, Vector3 at)
        {
            var s = Spawn(scene, name, "", at);
            s.kind = "enemy";
            s.enemy = profile;
            return s;
        }

        /// <summary>an enemy spawn of each behavior written and read back with every field, defaults left out of levels.json</summary>
        [TkTest]
        static void EnemySpawnsExportAndReadBack()
        {
            Listing();
            try
            {
                var scene = Starter("EnemyExport", out var level);
                var guard = EnemySpawn(scene, "Guard", Sosig, new Vector3(0f, 0f, 12f));
                guard.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var wander = EnemySpawn(scene, "Wander", Sosig, new Vector3(8f, 0f, 12f));
                wander.behavior = SpawnBehavior.Wander;
                wander.radius = 6f;
                wander.count = 3;
                wander.team = SpawnTeam.Hostile;
                wander.respawn = 30f;
                wander.noLoot = true;
                var patrol = EnemySpawn(scene, "Patrol", Sosig, new Vector3(-8f, 0f, 12f));
                patrol.behavior = SpawnBehavior.Patrol;
                patrol.loop = SpawnLoop.BackAndForth;
                var e = Issues.Expect(Check(level), IssueLevel.Error, "a patrol without points", "Patrol", "needs at least 2");
                T.Need(e != null && e.FixLabel == "Add points from the spawn", "the fix adds points");
                e.Fix();
                T.Equal(2, EnemySpawnKind.Points(patrol).Count, "two points after the fix");
                Issues.NoErrors(Check(level), "three enemy spawns");
                var l = ExportAndRead(scene, "items", null, out string json);
                var spawns = SpawnsFeature.Of(l);
                T.Need(spawns.Count == 3, "three spawns read back");
                var g = spawns.Find(x => x.Parts.Get<EnemySpawn>() != null && x.Parts.Get<EnemySpawn>().Behavior == "guard").Parts.Get<EnemySpawn>();
                var w = spawns.Find(x => x.Parts.Get<EnemySpawn>().Behavior == "wander").Parts.Get<EnemySpawn>();
                var p = spawns.Find(x => x.Parts.Get<EnemySpawn>().Behavior == "patrol").Parts.Get<EnemySpawn>();
                T.Equal(Sosig, g.Id, "the profile");
                T.Equal("auto", g.Team, "Auto by default");
                T.True(w.Team == "hostile" && w.Count == 3 && Mathf.Approximately(w.Radius, 6f) && Mathf.Approximately(w.Respawn, 30f) && w.NoLoot, "the Wander's fields");
                T.True(p.Loop == "pingpong" && p.Points.Count == 2, "the Patrol's loop and points");
                T.False(json.Contains("\"team\": \"auto\""), "Auto is not written");
                T.True(json.Contains("\"behavior\": \"patrol\""), "the patrol is written");
            }
            finally { Done(); }
        }

        /// <summary>no navigation, an item named as an enemy, a respawn out of range, a test profile, and a hostile beside the start</summary>
        [TkTest]
        static void EnemyChecks()
        {
            Listing();
            try
            {
                var scene = Starter("EnemyChecks", out var level);
                var far = EnemySpawn(scene, "Far", Sosig, new Vector3(0f, 0f, 14f));
                Issues.NoErrors(Check(level), "one enemy spawn");
                level.enemyNavigation = false;
                var nav = Issues.Expect(Check(level), IssueLevel.Error, "navigation off", "Far", "Enemy Navigation is off");
                T.Need(nav != null && nav.FixLabel == "Turn on Enemy Navigation", "the fix turns it on");
                nav.Fix();
                T.True(level.enemyNavigation, "on after the fix");

                far.enemy = Steel;
                var item = Issues.Expect(Check(level), IssueLevel.Error, "an item as an enemy", "Far", "an item, not an enemy");
                T.Need(item != null && item.Fix != null, "a fix");
                item.Fix();
                T.True(far.kind == "item" && far.item == Steel, "an Item spawn of the item after the fix");
                far.kind = "enemy";
                far.enemy = Sosig;
                far.item = "";

                far.respawn = 2f;
                var rs = Issues.Expect(Check(level), IssueLevel.Error, "a respawn too soon", "Far", "from 5 to 3600");
                T.Need(rs != null && rs.FixLabel == "Set it to 5 s", "the fix sets 5 s");
                rs.Fix();
                T.Near(5f, far.respawn, 1e-4f, "5 s after the fix");

                far.enemy = TestSosig;
                Issues.Expect(Check(level), IssueLevel.Info, "a test profile", "Far", "does not offer");
                far.enemy = Sosig;

                EnemySpawn(scene, "Near", Sosig, new Vector3(0f, 0f, 4f));
                Issues.Expect(Check(level), IssueLevel.Warning, "a hostile beside the start", "Near", "from the Player Start");
                T.True(EnemySpawnKind.Rows()[0].Value == Sosig, "the spawner's own profiles come first in the search list");
            }
            finally { Done(); }
        }
    
        /// <summary>
        /// where enemies walk, worked out in the editor: the starter's floor is walkable, the air above it and the inside
        /// of a pillar are not, the overlay is built again only when a collider changed, and Show Enemy Navigation is kept
        /// per scene
        /// </summary>
        [TkTest]
        static void NavigationOverlay()
        {
            var scene = Starter("NavOverlay", out var level);
            var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(pillar, scene);
            pillar.name = "Pillar";
            pillar.transform.position = new Vector3(5f, 1.5f, 5f);
            pillar.transform.localScale = new Vector3(2f, 3f, 2f);
            Physics.SyncTransforms();
            NavOverlay.Forget();
            var nav = NavOverlay.Of(scene);
            T.Note(nav.Triangles + " walkable triangles");
            T.Need(nav.Triangles > 0, "the floor gives walkable ground");
            T.True(nav.Walkable(new Vector3(-6f, 0f, -6f)), "a point on the floor is walkable");
            T.False(nav.Walkable(new Vector3(-6f, 5f, -6f)), "a point 5 m above it is not");
            // the build rasterizes surfaces: inside the 2 x 2 x 3 m pillar it makes an island, as the game's build does.
            // It is shut ground: no enemy's body fits there, and it is no part of the floor around the pillar
            var inside = new Vector3(5f, 0f, 5f);
            nav.NearestAny(inside, out var under, out float underD);
            nav.Nearest(inside, out var openNear, out float openD);
            T.Note($"inside the pillar: the build's nearest ground {under}, {underD:F2} m away; the nearest open ground {openNear}, {openD:F2} m away");
            T.False(nav.Walkable(inside), "the floor inside the pillar is not ground an enemy can stand on: " + openD.ToString("F2") + " m to open ground");
            T.True(nav.IslandAt(inside) != nav.IslandAt(new Vector3(-6f, 0f, -6f)), "the island inside the pillar, if the build made one, is not part of the floor around it");
            nav.Nearest(new Vector3(5f, 0f, 6.15f), out var ring, out float ringD);
            T.True(ringD > 0.05f, $"the floor within the agent's 0.4 m of the pillar's side is not walkable: the nearest is {ringD:F2} m from a point 0.15 m off the side");
            T.True(nav.Walkable(new Vector3(5f, 3f, 5f)), "the pillar's top, 2 x 2 m, is");
            // a pillar lower than an enemy: no island inside it, its top is the nearest ground
            var low = GameObject.CreatePrimitive(PrimitiveType.Cube);
            SceneManager.MoveGameObjectToScene(low, scene);
            low.name = "Low Block";
            low.transform.position = new Vector3(-6f, 0.5f, 10f);
            low.transform.localScale = new Vector3(2f, 1f, 2f);
            Physics.SyncTransforms();
            var withLow = NavOverlay.Of(scene);
            withLow.NearestAny(new Vector3(-6f, 0f, 10f), out var lowNear, out float lowD);
            T.True(lowNear.y > 0.5f, $"under a block 1 m high the build makes no island: the nearest ground is its top, at {lowNear}");
            Object.DestroyImmediate(low);
            Physics.SyncTransforms();
            nav = NavOverlay.Of(scene);
            T.True(ReferenceEquals(nav, NavOverlay.Of(scene)), "nothing changed: the same overlay");
            pillar.transform.position = new Vector3(-5f, 1.5f, 5f);
            Physics.SyncTransforms();
            var moved = NavOverlay.Of(scene);
            T.False(ReferenceEquals(nav, moved), "a moved collider: built again");
            T.True(moved.Walkable(new Vector3(5f, 0f, 5f)), "the floor where the pillar was is walkable now");
            T.False(NavOverlay.Shown(scene), "the overlay is off at first");
            NavOverlay.Show(scene, true);
            T.True(NavOverlay.Shown(scene), "Show Enemy Navigation turns it on");
            NavOverlay.Show(scene, false);
            T.False(NavOverlay.Shown(scene), "and off");
        }

        /// <summary>a spawn in the air and a patrol point inside a pillar: warnings whose fixes move them onto walkable ground</summary>
        [TkTest]
        static void WalkableChecks()
        {
            Listing();
            try
            {
                var scene = Starter("Walkable", out var level);
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                SceneManager.MoveGameObjectToScene(pillar, scene);
                pillar.name = "Pillar";
                pillar.transform.position = new Vector3(-6f, 1.5f, 12f);
                pillar.transform.localScale = new Vector3(2f, 3f, 2f);
                NavOverlay.Forget();
                var high = EnemySpawn(scene, "High", Sosig, new Vector3(6f, 6f, 12f));
                var w = Issues.Expect(Check(level), IssueLevel.Warning, "a spawn in the air", "High", "not on walkable ground");
                T.Need(w != null && w.FixLabel == "Move it onto the nearest walkable point", "the fix moves it");
                w.Fix();
                T.True(NavOverlay.Of(scene).Walkable(high.transform.position) && high.transform.position.y < 0.3f, "on the floor after the fix: " + high.transform.position);
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "High", "walkable") == null, "no warning after the fix");

                var patrol = EnemySpawn(scene, "Patrol", Sosig, new Vector3(-2f, 0f, 12f));
                patrol.behavior = SpawnBehavior.Patrol;
                var a = new GameObject("Point 1");
                a.transform.SetParent(patrol.transform, false);
                a.transform.position = new Vector3(-2f, 0f, 15f);
                var b = new GameObject("Point 2");
                b.transform.SetParent(patrol.transform, false);
                b.transform.position = new Vector3(-6f, 0f, 12f);
                var pw = Issues.Expect(Check(level), IssueLevel.Warning, "a point inside a pillar", "Patrol", "Point 2", "off walkable ground");
                T.Need(pw != null && pw.Fix != null, "a fix");
                pw.Fix();
                T.True(NavOverlay.Of(scene).Walkable(b.transform.position), "the point is on walkable ground after the fix: " + b.transform.position);
                T.True(Vector3.Distance(a.transform.position, new Vector3(-2f, 0f, 15f)) < 0.3f, "the point that was on it stays");

                // a spawn inside the pillar, on the island the build makes there: never fine, and its fix moves it out
                var walled = EnemySpawn(scene, "Walled", Sosig, new Vector3(-6f, 0f, 12f));
                var iw = Issues.ExpectWarningOrError(Check(level), "a spawn inside a pillar", "Walled", "walkable");
                T.Need(iw != null && iw.Fix != null, "a fix");
                iw.Fix();
                var at = walled.transform.position;
                T.True(Mathf.Abs(at.x + 6f) > 1f || Mathf.Abs(at.z - 12f) > 1f, "outside the pillar after the fix: " + at);
            }
            finally { Done(); }
        }
    
        // ---------------------------------------------------------------------------------------------- what draws cost
        /// <summary>
        /// a level for the cost budgets: the starter, 600 boxes with colliders, 10 item spawns, 10 enemy spawns (a third
        /// patrolling), and 5 course targets, with the test listing
        /// </summary>
        static List<TubeKitSpawn> CostLevel(Scene scene)
        {
            var group = new GameObject("Boxes").transform;
            SceneManager.MoveGameObjectToScene(group.gameObject, scene);
            for (int k = 0; k < 600; k++)
            {
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                b.transform.SetParent(group, false);
                b.transform.position = new Vector3(-60f + (k % 30) * 4f, 0.5f, 30f + (k / 30) * 4f);
            }
            var spawns = new List<TubeKitSpawn>();
            for (int k = 0; k < 25; k++)
            {
                var s = Spawn(scene, "Cost " + (k + 1), Steel, new Vector3(-12f + (k % 5) * 3f, 0f, 4f + (k / 5) * 3f));
                if (k >= 10 && k < 20)
                {
                    s.kind = "enemy";
                    s.enemy = Sosig;
                    s.item = "";
                    s.behavior = (SpawnBehavior)(k % 3);
                    if (s.behavior == SpawnBehavior.Patrol)
                        for (int p = 0; p < 2; p++)
                        {
                            var pt = new GameObject("Point " + (p + 1)).transform;
                            pt.SetParent(s.transform, false);
                            pt.localPosition = new Vector3(p * 1.5f, 0f, 1f);
                        }
                }
                else if (k >= 20)
                {
                    s.kind = "courseTarget";
                    s.item = "";
                }
                spawns.Add(s);
            }
            Physics.SyncTransforms();
            return spawns;
        }

        /// <summary>what an inspector draw and a Scene view draw of the spawns ask, short of drawing</summary>
        static void DrawLike(TubeKitLevel level, List<TubeKitSpawn> spawns)
        {
            LevelChecks.For(level);
            foreach (var s in spawns)
            {
                var kind = SpawnKinds.Of(s.kind);
                kind.Box(s);
                if (s.kind == "enemy")
                {
                    EnemySpawnKind.CannotWalk(s);
                    EnemySpawnKind.ColorOf(s);
                }
                SceneCache.Level(s.gameObject.scene);
            }
        }

        /// <summary>the level's first check and the overlay made, as the editor's update makes them once settled</summary>
        static void Settle(TubeKitLevel level, List<TubeKitSpawn> spawns)
        {
            DrawLike(level, spawns);
            LevelChecks.RunNow(level);
            NavOverlay.MakePendingNow();
        }

        /// <summary>
        /// 200 draws with nothing changing, then 200 while a spawn moves: no level check, no collider signature, no
        /// navigation build, no search for the TubeKit Level, no read of the mod's items, and the content list's file
        /// looked at once at most, in either case
        /// </summary>
        [TkTest]
        static void DrawsDoNoLevelWork()
        {
            Listing();
            try
            {
                var scene = Starter("DrawCost", out var level);
                var spawns = CostLevel(scene);
                Settle(level, spawns);
                T.Need(LevelChecks.For(level) != null, "the first check ran");
                foreach (bool moving in new[] { false, true })
                {
                    EditorCost.Reset();
                    for (int k = 0; k < 200; k++)
                    {
                        if (moving)
                        {
                            Undo.RecordObject(spawns[12].transform, "Move");
                            spawns[12].transform.position += new Vector3(0.01f, 0f, 0f);
                            ExportCache.Bump();
                        }
                        DrawLike(level, spawns);
                    }
                    string what = moving ? "while a spawn moves" : "with nothing changing";
                    T.Note($"200 draws {what}: checks {EditorCost.LevelPasses}, signatures {EditorCost.NavSignatures}, builds {EditorCost.NavBuilds}, level searches {EditorCost.FindLevels}, item reads {EditorCost.OwnItemReads}, file looks {EditorCost.ContentFileChecks}");
                    T.Equal(0, EditorCost.LevelPasses, "no level check in 200 draws " + what);
                    T.Equal(0, EditorCost.NavSignatures, "no collider signature in 200 draws " + what);
                    T.Equal(0, EditorCost.NavBuilds, "no navigation build in 200 draws " + what);
                    T.Equal(0, EditorCost.FindLevels, "no search for the TubeKit Level in 200 draws " + what);
                    T.Equal(0, EditorCost.OwnItemReads, "no read of the mod's items in 200 draws " + what);
                    T.True(EditorCost.ContentFileChecks <= 1, "the content list's file looked at once at most in 200 draws " + what + ": " + EditorCost.ContentFileChecks);
                }
                T.False(LevelChecks.Current(level), "after the moves the list on screen waits for its next check");
            }
            finally { Done(); }
        }

        /// <summary>
        /// a change, then the settled work: one level check, at most one navigation build, and the list shows the new
        /// problem at once, whose fix works, and the list after it is clean again
        /// </summary>
        [TkTest]
        static void SettledChangeChecksOnce()
        {
            Listing();
            try
            {
                var scene = Starter("SettledCheck", out var level);
                var spawns = CostLevel(scene);
                Settle(level, spawns);
                var enemy = spawns[10];
                string offGround = "The enemy spawn " + enemy.name + " is not on walkable ground";
                T.True(Issues.Find(LevelChecks.For(level), IssueLevel.Warning, offGround) == null, "the enemy stands on walkable ground at first");

                Undo.RecordObject(enemy.transform, "Move");
                enemy.transform.position += Vector3.up * 6f;
                Physics.SyncTransforms();
                ExportCache.Bump();
                EditorCost.Reset();
                DrawLike(level, spawns);
                LevelChecks.RunNow(level);
                NavOverlay.MakePendingNow();
                T.Note($"the settled work: checks {EditorCost.LevelPasses}, signatures {EditorCost.NavSignatures}, builds {EditorCost.NavBuilds}");
                T.Equal(1, EditorCost.LevelPasses, "one level check after the change settled");
                T.True(EditorCost.NavBuilds <= 1, "at most one navigation build after the change settled: " + EditorCost.NavBuilds);
                T.True(LevelChecks.Current(level), "the list on screen is current");
                var w = Issues.Expect(LevelChecks.For(level), IssueLevel.Warning, "the new problem on screen", offGround);
                T.Need(w != null && w.Fix != null, "its fix");
                w.Fix();
                Physics.SyncTransforms();
                ExportCache.Bump();
                LevelChecks.RunNow(level);
                T.True(Issues.Find(LevelChecks.For(level), IssueLevel.Warning, offGround) == null, "after the fix the list is clean of it");
            }
            finally { Done(); }
        }
    }
}
