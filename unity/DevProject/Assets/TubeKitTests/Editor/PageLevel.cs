// The level of TubeKit 4 Weenies' level pages, made as the pages make it, for DocShots (the pages' pictures,
// DocShotsLevels.cs) and UnityModsInGame (Test in Game on it, PageGunsTest.cs). Developer only.
//
// The states (DocShotsLevels.cs says which page leaves the level in which):
//   new           as TubeKit > Create > Level makes it: ID Level, no picture
//   yard          level-first.md steps 3 to 7: ID and Display Name Yard, the description, and the picture
//   in-profile    yard (the profile's Levels and TubeKit Version are the caller's)
//   dusk, lamp-shadows, plate, moved-start, broken, motion   yard, then the steps of the later level pages (motion: PageMotion.cs)
//   light-sky, light-probe, light-bake, light-nobake  yard, then level-light-sky-fog.md's steps (PageLevelLight.cs)
//   items, enemies, navigation                       yard, then the spawn pages' steps (DocShotsSpawns.cs)
//   terrain, terrain-big, terrain-no-collider   yard, then level-terrain.md's steps (PageLevelTerrain.cs)
//   decal         yard, then level-decals.md: an arrow on the floor and a caution sign on the concrete wall, each a URP
//                 Decal Projector with a material on Shader Graphs/Decal (PageStuff.cs)
//   particles, particles-lights   yard, then level-particles.md: a campfire Particle System by the pillar, and with
//                 its Lights module on (the check's warning)
using System;
using System.IO;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageLevel
    {
        /// <summary>the level made again at scenePath in the state, open beside the other scenes and saved</summary>
        internal static Scene Make(string scenePath, string state)
        {
            string folder = Path.GetDirectoryName(scenePath).Replace('\\', '/');
            var scene = LevelStarter.Make(scenePath, "Level", null, true, out string why);
            if (!scene.IsValid()) throw new InvalidOperationException("the starter level could not be made: " + why);
            var level = LevelStarter.FindLevel(scene);
            if (state != "new")
            {
                level.id = "Yard";
                level.displayName = "Yard";
                level.description = "A yard with a concrete wall and a steel wall.";
            }
            if (state == "dusk" || state == "lamp-shadows")
            {
                level.skyColor = Rgb(230, 140, 80);
                level.ambientColor = Rgb(70, 80, 120);
                level.ambientIntensity = 1f;
                level.fog = LevelFog.Fog;
                level.fogColor = Rgb(230, 140, 80);
                level.fogDensity = 0.02f;
                var sun = In(scene, "Sun").GetComponent<Light>();
                sun.intensity = 0.4f;
                sun.color = Rgb(255, 160, 90);
                var lamp = new GameObject("Point Light");
                SceneManager.MoveGameObjectToScene(lamp, scene);
                lamp.transform.position = new Vector3(3f, 3f, 10f);
                var l = lamp.AddComponent<Light>();
                l.type = LightType.Point;
                l.range = 8f;
                l.intensity = 3f;
                l.lightmapBakeType = LightmapBakeType.Realtime;
                l.shadows = state == "lamp-shadows" ? LightShadows.Hard : LightShadows.None;
            }
            if (state == "plate")
            {
                Cube(scene, "Ramp", new Vector3(6f, 0.6f, 4f), Quaternion.Euler(-15f, 0f, 0f), new Vector3(2f, 0.2f, 5f));
                var plate = Cube(scene, "Steel Plate", new Vector3(-3f, 1f, 8f), Quaternion.identity, new Vector3(1f, 1f, 0.05f));
                plate.AddComponent<TubeKitSurface>().surface = "MildSteel_10mm";
            }
            if (state == "moved-start")
            {
                In(scene, "Player Start").transform.SetPositionAndRotation(new Vector3(0f, 0f, -6f), Quaternion.identity);
                In(scene, "VendO Place").transform.SetPositionAndRotation(new Vector3(-2.5f, 0f, -3.5f), Quaternion.Euler(0f, 135f, 0f));
            }
            if (state == "broken")
                UnityEngine.Object.DestroyImmediate(In(scene, "Player Start"));
            // the states of level-light-sky-fog.md's later steps (light-sky, light-probe, light-bake, light-nobake)
            if (state.StartsWith("light-", StringComparison.Ordinal)) PageLevelLight.Apply(scene, level, folder, state);
            if (state == "motion") PageMotion.Add(scene, folder);
            // level-terrain.md's states: PageLevelTerrain.cs
            PageLevelTerrain.Apply(scene, level, folder, state);
            if (state == "decal") PageStuff.Decals(scene, folder);
            if (state == "particles" || state == "particles-lights") PageStuff.Campfire(scene, folder, state == "particles-lights");
            if (state != "new")
            {
                // Take Picture's own drawing, from where a reader frames the yard: behind the start, a little above. The
                // broken level has the file too, so the last level shot leaves it for make_docs_levels.py --picture
                string file = Path.Combine(Ctx.ProjectFolder, folder, "Level Picture.png");
                if (!LevelStarter.Render(new Vector3(0f, 5f, -14f), Quaternion.LookRotation(new Vector3(0f, -4f, 22f)), 60f, level, file, out string w))
                    throw new InvalidOperationException("the level's picture could not be drawn: " + w);
                AssetDatabase.ImportAsset(folder + "/Level Picture.png", ImportAssetOptions.ForceSynchronousImport);
                level.picture = state == "broken" ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(folder + "/Level Picture.png");
            }
            // the spawn pages' states: items, enemies, navigation (DocShotsSpawns.cs)
            PageLevelSpawns.Apply(scene, state);
            // the course pages' states: course-made, course, course-targets (DocShotsCourse.cs)
            PageLevelCourse.Apply(scene, level, state);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("the level's scene could not be saved");
            return scene;
        }

        static Color Rgb(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f, 1f);

        static GameObject Cube(Scene scene, string name, Vector3 at, Quaternion rot, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.SetPositionAndRotation(at, rot);
            go.transform.localScale = scale;
            return go;
        }

        internal static GameObject In(Scene scene, string name)
        {
            foreach (var r in scene.GetRootGameObjects())
                if (r.name == name) return r;
            throw new ArgumentException("the docs level has no " + name);
        }
    }
}
