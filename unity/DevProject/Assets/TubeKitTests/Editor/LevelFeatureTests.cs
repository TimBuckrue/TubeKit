// The levels of TubeKit 1.2.0: a scene saved before Game Default was named so opens as it was saved, levels.json is
// written as format 2, and the level features take part in the export (navigation: its checkbox, its field, its
// check).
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
    internal static class LevelFeatureTests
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

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            return LevelExporter.Validate(level);
        }

        /// <summary>exports the scene into a package folder and reads levels.json back from the disk as the game does</summary>
        static LvlLevel ExportAndRead(Scene scene, string folderName, out string json)
        {
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new System.Collections.Generic.List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, items, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.Need(doc.Levels.Count == 1, "one level read back");
            return doc.Levels[0];
        }

        /// <summary>
        /// A scene saved before 1.2.0 has Sky, Ambient, and Fog at 0, which was Base Scene and is Game Default now: it
        /// opens with Game Default, the level gets TubeKit's defaults, and nothing of them is written into levels.json.
        /// </summary>
        [TkTest]
        static void GameDefaultReadsAnOlderScene()
        {
            var scene = Starter("OldScene", out var level);
            level.sky = LevelSky.Color;
            level.ambient = LevelAmbient.Color;
            level.fog = LevelFog.None;
            EditorSceneManager.SaveScene(scene);
            string path = scene.path;
            EditorSceneManager.CloseScene(scene, true);
            // the scene file as an older TubeKit saved it: the three values at 0, and no field of 1.2.0
            string file = Files.Full(path);
            string text = File.ReadAllText(file);
            foreach (var field in new[] { "sky", "ambient", "fog" })
            {
                string now = "  " + field + ": 1";
                T.Need(text.Contains("\n" + now + "\n") || text.Contains("\n" + now + "\r\n"), "the saved scene has " + now.Trim());
                text = text.Replace("\n" + now + "\n", "\n  " + field + ": 0\n").Replace("\n" + now + "\r\n", "\n  " + field + ": 0\r\n");
            }
            text = string.Join("\n", text.Split('\n').Where(l => !l.TrimStart().StartsWith("enemyNavigation:")).ToArray());
            File.WriteAllText(file, text);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the older scene opens with its TubeKit Level");
            T.Equal(LevelSky.GameDefault, level.sky, "Sky 0 is Game Default");
            T.Equal(LevelAmbient.GameDefault, level.ambient, "Ambient 0 is Game Default");
            T.Equal(LevelFog.GameDefault, level.fog, "Fog 0 is Game Default");
            T.Equal("Game Default", ObjectNames.NicifyVariableName(LevelSky.GameDefault.ToString()), "the inspector says Game Default");
            T.True(level.enemyNavigation, "a scene saved before Enemy Navigation existed has it on");
            T.Near(new[] { 0.45f, 0.62f, 0.85f }, new[] { LevelStarter.SkyOf(level).r, LevelStarter.SkyOf(level).g, LevelStarter.SkyOf(level).b }, 1e-4f, "the picture's sky is TubeKit's default");
            Issues.NoErrors(Check(level), "the older scene");
            var l = ExportAndRead(scene, "items", out string json);
            T.True(l.Sky == null && l.Ambient == null && l.FogColor == null, "no sky, ambient, or fog is written: the game gives TubeKit's defaults");
            T.False(json.Contains("\"sky\"") || json.Contains("\"ambient\"") || json.Contains("\"fog\""), "levels.json names none of them");
        }

        /// <summary>
        /// Enemy Navigation: on by default and then not written (the reader's default), off written as "navigation":
        /// false and read back so, with a note whose fix turns it on again. minReader stays 1 either way
        /// </summary>
        [TkTest]
        static void EnemyNavigationExportsAndChecks()
        {
            var scene = Starter("Navigation", out var level);
            T.True(level.enemyNavigation, "a new level has Enemy Navigation on");
            var so = new SerializedObject(level);
            var p = so.FindProperty("enemyNavigation");
            T.True(p != null && p.propertyType == SerializedPropertyType.Boolean, "Enemy Navigation is a checkbox of TubeKit Level");
            T.True(LevelFeatureList.Find("navigation") != null && LevelFeatureList.Find("navigation").InspectorGroup == LevelInspector.Game, "it is drawn in the Game group");
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Enemy Navigation is off") == null, "no note while it is on");
            var on = ExportAndRead(scene, "on", out string jsonOn);
            T.False(jsonOn.Contains("\"navigation\""), "on is the default, so it is not written");
            T.True(NavigationFeature.IsOn(on), "read back on");

            level.enemyNavigation = false;
            var note = Issues.Expect(Check(level), IssueLevel.Info, "Enemy Navigation off", "Enemy Navigation is off", "Sosig spawner");
            T.Need(note != null && note.Fix != null && note.FixLabel == "Turn on Enemy Navigation", "a fix turns it on");
            var off = ExportAndRead(scene, "off", out string jsonOff);
            T.True(jsonOff.Contains("\"navigation\": false"), "off is written");
            T.True(jsonOff.Contains("\"minReader\": 1,"), "minReader stays 1: a TubeKit without navigation shows the level as before");
            T.False(NavigationFeature.IsOn(off), "read back off");
            note.Fix();
            T.True(level.enemyNavigation, "on after the fix");
            T.True(Issues.Find(Check(level), IssueLevel.Info, "Enemy Navigation is off") == null, "no note after the fix");
        }

        /// <summary>levels.json is format 2, and a level with nothing that needs format 2 keeps minReader 1</summary>
        [TkTest]
        static void LevelsJsonIsFormatTwo()
        {
            var scene = Starter("FormatTwo", out _);
            ExportAndRead(scene, "items", out string json);
            T.True(json.Contains("\"version\": 2,"), "version 2");
            T.True(json.Contains("\"minReader\": 1,"), "minReader 1: an older TubeKit still shows the level as meant");
        }
    }
}
