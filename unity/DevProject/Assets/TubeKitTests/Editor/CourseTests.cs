// The level feature "course" in TubeKit for Unity: a sandbox level turned into a course with one button, its course block
// and its targets exported into levels.json and read back, the checks of a course with their fixes, and Suggest Medals.
// Each test makes a level with the starter (a 30 x 30 m floor whose top is at 0, the player start at the origin facing
// +z, two walls 12 m ahead).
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
    internal static class CourseTests
    {
        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        static TubeKitSpawn Target(Scene scene, string name, string type, Vector3 at, string variant = "")
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 180f, 0f));
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "courseTarget";
            s.targetType = type;
            s.targetVariant = variant;
            return s;
        }

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            Physics.SyncTransforms();
            return LevelExporter.Validate(level);
        }

        static LvlLevel ExportAndRead(Scene scene, string folderName, out string json)
        {
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var pkg = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, pkg, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.Need(doc.Levels.Count == 1, "one level read back");
            return doc.Levels[0];
        }

        /// <summary>Make It a Course adds TubeKit Course, an area at the start, and a stop button, and the level then checks clean but for its targets</summary>
        [TkTest]
        static void MakeItACourse()
        {
            var scene = Starter("CourseMake", out var level);
            T.False(CourseFeature.IsCourseScene(scene), "a sandbox level is no course");
            var course = CourseFeature.MakeCourse(level);
            T.Need(course != null && course.gameObject == level.gameObject, "TubeKit Course on the level's root");
            T.True(CourseFeature.IsCourseScene(scene), "the level is a course now");
            T.Equal(1, CourseFeature.Areas(scene).Count, "one area");
            T.True(course.stopButton != null, "a stop button");
            var list = Check(level);
            Issues.NoErrors(list, "a new course");
            Issues.Expect(list, IssueLevel.Warning, "no targets yet", "no targets");
            T.True(Issues.Find(list, IssueLevel.Warning, "VendO Place") == null, "no warning that a VendO place is missing: " + Issues.Text(list));
            Issues.Expect(list, IssueLevel.Info, "the VendO place does nothing", "has no VendO");
        }

        /// <summary>the course block and every type of target are written and read back with their values, and minReader is 2</summary>
        [TkTest]
        static void CourseExportsAndReadsBack()
        {
            var scene = Starter("CourseExport", out var level);
            var course = CourseFeature.MakeCourse(level);
            course.pack = "Test Pack";
            course.kit = CourseKit.Modern1911;
            course.bronze = 1000; course.silver = 2500; course.gold = 4000;
            CourseFeature.AddStop(course, CourseFeature.StartOf(scene));
            var a = Target(scene, "Paper A", "paper", new Vector3(-1f, 1.2f, 8f));
            var b = Target(scene, "Tux", "paper", new Vector3(1f, 1.2f, 8f), "tuxedo");
            var c = Target(scene, "Slider", "animated", new Vector3(2f, 1.2f, 9f));
            c.targetMotion = "swingRight";
            c.targetStartsOn = "steel down";
            var d = Target(scene, "Plate", "steel", new Vector3(-2f, 0f, 7f), "plate30");
            d.targetSends = "steel down";
            var e = Target(scene, "Plinth", "plinth", new Vector3(0.8f, 1.1f, 1.6f), "right");
            e.targetSends = "held";
            e.targetSendsOff = "let go";
            Issues.NoErrors(Check(level), "a course with targets");
            var l = ExportAndRead(scene, "course", out string json);
            var part = CourseFeature.Of(l);
            T.Need(part != null, "the course block read back");
            T.Equal("Test Pack", part.Pack, "the pack");
            T.Equal("modern1911", part.Kit, "the kit");
            T.True(part.Medals[0] == 1000 && part.Medals[1] == 2500 && part.Medals[2] == 4000, "the medals");
            T.Near(new[] { 0f, 0f, 0f }, part.Start.Pos, 1e-4f, "the start is the player start");
            T.Equal(2, part.Stops.Count, "two stop buttons");
            T.Equal(1, part.Areas.Count, "one area");
            T.Near(new[] { 0f, 1.5f, 0f }, part.Areas[0].Pos, 1e-4f, "the area's middle");
            T.Near(new[] { 3f, 3f, 3f }, part.Areas[0].Size, 1e-4f, "the area's size");
            T.True(part.Layout != null && part.Layout.Length == 12, "a layout hash: " + part.Layout);
            T.True(json.Contains("\"minReader\": 2,"), "minReader is 2");
            var ts = new Dictionary<string, CourseTarget>();
            foreach (var s in SpawnsFeature.Of(l)) { var t = s.Parts.Get<CourseTarget>(); if (t != null) ts[l.Nodes.Count > 0 ? t.Type + "/" + t.Variant : ""] = t; }
            T.Equal(5, ts.Count, "five targets read back");
            T.True(ts.ContainsKey("paper/full") && ts.ContainsKey("paper/tuxedo") && ts.ContainsKey("steel/plate30") && ts.ContainsKey("plinth/right"), "their types and shapes");
            T.True(ts.TryGetValue("animated/full", out var anim) && anim.Motion == "swingRight" && anim.On == "steel down", "the animated target's motion and signal");
            T.Equal("steel down", ts["steel/plate30"].Send, "the steel's signal");
            T.True(ts["plinth/right"].Send == "held" && ts["plinth/right"].SendOff == "let go", "the plinth's signals");
        }

        /// <summary>
        /// a course sends "run started" and "run ended" by itself: with no listener the export warns about no signal,
        /// and a listener for "run started" is not told that nothing sends it
        /// </summary>
        [TkTest]
        static void CourseSignalsNeedNoListener()
        {
            var scene = Starter("CourseSignals", out var level);
            CourseFeature.MakeCourse(level);
            Target(scene, "Paper", "paper", new Vector3(0f, 1.2f, 8f));
            var list = Check(level);
            Issues.NoErrors(list, "a course with no listeners");
            T.True(Issues.Find(list, IssueLevel.Warning, "signal") == null, "no signal warning with no listeners: " + Issues.Text(list));
            var sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sign.name = "Sign";
            SceneManager.MoveGameObjectToScene(sign, scene);
            sign.transform.position = new Vector3(3f, 1f, 6f);
            var on = sign.AddComponent<TubeKitOnSignal>();
            on.signal = "run started";
            on.action = "show";
            list = Check(level);
            Issues.NoErrors(list, "a course with a listener for run started");
            T.True(Issues.Find(list, IssueLevel.Warning, "signal") == null, "no signal warning with a listener for run started: " + Issues.Text(list));
        }

        /// <summary>no stop button, no area, the start outside the areas, medals that do not rise, an enemy: each an error with its fix</summary>
        [TkTest]
        static void CourseChecksAndFixes()
        {
            var scene = Starter("CourseChecks", out var level);
            var course = CourseFeature.MakeCourse(level);
            Target(scene, "Paper", "paper", new Vector3(0f, 1.2f, 8f));

            Object.DestroyImmediate(course.stopButton.gameObject);
            course.stopButton = null;
            var i = Issues.Expect(Check(level), IssueLevel.Error, "no stop button", "no stop button");
            T.Need(i != null && i.Fix != null && i.FixLabel == "Create a stop button", "the fix creates one");
            i.Fix();
            T.True(course.stopButton != null, "a stop button after the fix");

            var area = CourseFeature.Areas(scene)[0];
            area.transform.position = new Vector3(8f, 0f, 0f);
            i = Issues.Expect(Check(level), IssueLevel.Error, "the start outside the areas", "outside every course area");
            T.Need(i != null && i.Fix != null, "a fix");
            i.Fix();
            T.True(Issues.Find(Check(level), IssueLevel.Error, "outside every course area") == null, "the start stands in an area after the fix");

            foreach (var a in CourseFeature.Areas(scene)) Object.DestroyImmediate(a.gameObject);
            i = Issues.Expect(Check(level), IssueLevel.Error, "no area", "no TubeKit Course Area");
            T.Need(i != null && i.FixLabel == "Add an area at the start", "the fix adds one");
            i.Fix();
            T.Equal(1, CourseFeature.Areas(scene).Count, "an area after the fix");

            course.bronze = 5000; course.silver = 3000; course.gold = 3000;
            i = Issues.Expect(Check(level), IssueLevel.Error, "medals that do not rise", "medals must rise");
            T.Need(i != null && i.FixLabel == "Sort the medals", "the fix sorts them");
            i.Fix();
            T.True(course.bronze < course.silver && course.silver < course.gold, $"rising after the fix: {course.bronze} {course.silver} {course.gold}");

            var enemyGo = new GameObject("Greydog");
            SceneManager.MoveGameObjectToScene(enemyGo, scene);
            var enemy = enemyGo.AddComponent<TubeKitSpawn>();
            enemy.kind = "enemy";
            enemy.enemy = "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee";
            i = Issues.Expect(Check(level), IssueLevel.Error, "an enemy in a course", "Greydog", "no enemies");
            T.Need(i != null && i.FixLabel == "Remove it", "the fix removes it");
            i.Fix();
            T.True(enemyGo == null, "the enemy spawn is gone");

            var far = GameObject.CreatePrimitive(PrimitiveType.Cube);
            far.name = "Far Wall";
            SceneManager.MoveGameObjectToScene(far, scene);
            far.transform.position = new Vector3(0f, 1f, 90f);
            Issues.Expect(Check(level), IssueLevel.Error, "a wall outside the stage", "Far Wall", "outside the course's stage");
            Object.DestroyImmediate(far);

            var behind = GameObject.CreatePrimitive(PrimitiveType.Cube);
            behind.name = "Blind";
            SceneManager.MoveGameObjectToScene(behind, scene);
            behind.transform.position = new Vector3(0f, 1.4f, 4f);
            behind.transform.localScale = new Vector3(6f, 3f, 0.3f);
            Issues.Expect(Check(level), IssueLevel.Warning, "a target no area sees", "No course area can see");
        }

        /// <summary>a course target in a sandbox level: a warning whose fix makes the level a course</summary>
        [TkTest]
        static void TargetOutsideACourse()
        {
            var scene = Starter("CourseSandbox", out var level);
            Target(scene, "Paper", "paper", new Vector3(0f, 1.2f, 8f));
            var i = Issues.Expect(Check(level), IssueLevel.Warning, "a target in a sandbox level", "it is no course");
            T.Need(i != null && i.FixLabel == "Make It a Course", "the fix makes it a course");
            i.Fix();
            T.True(CourseFeature.IsCourseScene(scene), "a course after the fix");
        }

        /// <summary>Suggest Medals: gold at the par time, silver at a third more, bronze at twice the time, rising</summary>
        [TkTest]
        static void SuggestMedals()
        {
            var m = TubeKitCourseEditor.Suggested(60, 10f);
            T.Equal(6000, m[2], "gold: 60 points in 10 s is a hit factor of 6");
            T.Equal(4500, m[1], "silver: 60 points in 13.3 s");
            T.Equal(3000, m[0], "bronze: 60 points in 20 s");
            var small = TubeKitCourseEditor.Suggested(1, 1000f);
            T.True(small[0] < small[1] && small[1] < small[2] && small[0] >= 1, "always rising, from 1");
        }
    }
}
