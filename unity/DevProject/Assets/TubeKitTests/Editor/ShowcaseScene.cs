// The showcase level of TubeKit 4 Weenies (level-showcase.md), built in code as a maker would build it in Unity: one
// level that uses every level feature together, and the same yard's shooting bay as a dynamic shooting course.
// ShowcaseBatch.cs bakes and exports both, ShowcaseTests.cs exports them without a bake, and the in-game suites
// levels-showcase and levels-showcase-course (tests\levels\mod\SelfTestLevelShowcase*.cs) check them in the game with
// the numbers written here. Developer only.
//
// The yard "Training Yard" (ID Showcase), at golden hour. The world's +z is north. Everything stands on a terrain 128 m
// on a side, flat within 32 m of the middle, with hills beyond and 40 pines at its edge:
//   the start      (0, 0, -16) facing north, on a soil path. The VendO at (-4.5, 0, -17.5).
//   Range House    a building of plain boxes on a concrete pad (top 0.15), x -13 to -3, z 6 to 14, walls 3 m, a flat roof
//                  at 3.4 with a parapet. A door in its south wall slides open as the player walks up (Door Zone). Inside:
//                  a Baked ceiling lamp, a desk lamp in real time that the Light Switch by the door turns on and off, a
//                  chrome ball on a pedestal, and a Reflection Probe with Box Projection around the room. A chimney smokes.
//   Lift           outside the east wall, (-2.05, 0.225, 10.2): rises 3.1 m in 6 s to the roof when the player stands on it
//                  for 1 s, and comes down the same way.
//   Bay            the shooting bay east of the path, its firing line at (11, 0, -6): a concrete floor with lane numbers
//                  (decals), a bench with a G17, two magazines, an AK-74, and its magazine, a canopy with two Baked lamps,
//                  a classic popper and a plate downrange, a target running on a rail at z 15 (Ping Pong), and a backstop.
//   West wall      along x -24 with a gate at z 0. The red Gate Button on the north gate post rolls the gate open (with a
//                  sound) and starts two enemy spawns in the field beyond: three Greydogs wandering, one on patrol.
//   Also           a barrel fire at (3, 0, -3) with its glow baked, a generator that hums at (-15.6, 0, 9), a flag bent by
//                  two bones on a pole at (-1.2, 0, 3.6), and the sign RANGE on the house (a decal).
//   Light          a Baked sun low in the south-west, a Skybox/Procedural sky, ambient from the sky, six Baked lamps,
//                  lightmaps on everything that stands still (the terrain too), and light probes through the play space.
//
// The course "Training Yard Bay" (ID ShowcaseCourse): the same bay with its firing line at the origin, a floor and walls
// all round, two papers, a no-shoot, a popper that starts an animated paper, and the rail target. Baked Non-Directional.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal sealed class ShowcaseScene
    {
        internal const string YardId = "Showcase", CourseId = "ShowcaseCourse";

        // the numbers the in-game suites use (SelfTestLevelShowcase.cs has the same)
        internal static readonly Vector3 Start = new Vector3(0f, 0f, -16f);
        internal static readonly Vector3 Bay = new Vector3(11f, 0f, -6f);
        /// <summary>the course's start, on the bay's floor (its top is 0.1 above the firing line's middle)</summary>
        internal static readonly Vector3 CourseStart = new Vector3(0f, 0.1f, 0f);
        internal static readonly Vector3 DoorClosed = new Vector3(-7.3f, 1.275f, 5.95f);
        internal const float DoorSlide = 1.55f, DoorSeconds = 0.8f;
        internal static readonly Vector3 LiftDown = new Vector3(-2.05f, 0.225f, 10.2f);
        internal const float LiftRise = 3.1f, LiftSeconds = 6f;
        internal static readonly Vector3 GateClosed = new Vector3(-24.45f, 0f, 0f);
        internal const float GateSlide = 4.3f, GateSeconds = 2.5f;
        internal static readonly Vector3 GateButton = new Vector3(-23.74f, 1.15f, 2.25f);
        internal static readonly Vector3 LightSwitch = new Vector3(-6.2f, 1.3f, 6.265f);
        internal static readonly Vector3 Fire = new Vector3(3f, 0f, -3f);
        internal static readonly Vector3 Chimney = new Vector3(-5f, 5.3f, 12.5f);
        internal static readonly Vector3 FlagRoot = new Vector3(-1.15f, 5.2f, 3.6f);
        internal const float FlagLength = 1.4f, FlagHeight = 0.8f;
        internal static readonly Vector3 FlagBend = new Vector3(0f, 35f, -10f);

        internal const string Pistol = "extref://footlong.base/G17Gen3", PistolMag = "extref://footlong.base/GPistol_9mm_17rd_Magazine";
        internal const string Rifle = "extref://footlong.base/AK74", RifleMag = "extref://footlong.base/AK74Magazine_545x39_Bakelite30rd";
        internal const string Popper = "extref://footlong.base/Item/Target_PopSteelClassicNoReset";
        internal const string Greydog = "extref://footlong.base/SosigProfile/SProfile_Greydog_Basic_Melee";

        /// <summary>the ground's height: flat within 32 m of the middle, hills that rise over 18 m beyond</summary>
        internal static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float rise = Mathf.Clamp01((r - 32f) / 18f);
            rise = rise * rise * (3f - 2f * rise);
            return rise * (3.5f + 2.5f * Mathf.Sin(x * 0.09f) * Mathf.Cos(z * 0.07f) + 1.5f * Mathf.Sin((x + z) * 0.05f));
        }

        readonly Scene scene;
        readonly string art;
        Material concrete, plaster, planks, darkMetal, roofing, steel, chrome, redPaint, yellowPaint, offWhite, rubber, rust, warmGlow;

        ShowcaseScene(Scene scene, string art)
        {
            this.scene = scene;
            this.art = art;
        }

        // ------------------------------------------------------------------------------------------ the two scenes
        /// <summary>the yard, made again in folder (an asset folder) and saved as folder/Showcase.unity (or sceneName.unity), open alone</summary>
        internal static Scene Yard(string folder, string sceneName = null)
        {
            var b = Begin(folder, YardId, out var level);
            level.displayName = "Training Yard";
            level.description = "A training yard at golden hour: a range house with a lift to its roof, a shooting bay, and a gate to the field. TubeKit's showcase of every level feature.";
            level.sky = LevelSky.Skybox;
            level.skySize = LevelSkySize.Size512;
            level.ambient = LevelAmbient.Environment;
            level.ambientIntensity = 1f;
            level.fog = LevelFog.None;
            level.defaultSurface = "Concrete_Solid";
            level.enemyNavigation = true;
            b.Place("Player Start", Start, Quaternion.identity).AddComponent<TubeKitPlayerStart>();
            b.Place("VendO Place", new Vector3(-4.5f, 0f, -17.5f), Quaternion.LookRotation(new Vector3(0.6f, 0f, 0.8f))).AddComponent<TubeKitVendoPlace>();

            var sun = b.Sun();
            RenderSettings.skybox = b.GoldenSky(folder + "/Golden Sky.mat");
            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();

            b.Terrain(folder + "/Terrain");
            b.House();
            b.Lift();
            var bay = b.Group("Bay", Bay);
            b.BayParts(bay, false);
            b.BayItems();
            b.WestWall();
            b.Enemies();
            b.Yard();
            b.Flag(folder);
            b.YardProbes();
            return b.Finish(folder, sceneName ?? YardId);
        }

        /// <summary>the course, made again in folder and saved as folder/ShowcaseCourse.unity, open alone</summary>
        internal static Scene Course(string folder)
        {
            var b = Begin(folder, CourseId, out var level);
            level.displayName = "Training Yard Bay";
            level.description = "The training yard's shooting bay as a course: two papers, a no-shoot, a popper that starts a runner, and a target on a rail.";
            level.sky = LevelSky.Color;
            level.skyColor = new Color(0.56f, 0.63f, 0.76f);
            level.ambient = LevelAmbient.Color;
            level.ambientColor = new Color(0.34f, 0.36f, 0.43f);
            level.ambientIntensity = 1f;
            level.fog = LevelFog.None;
            level.defaultSurface = "Concrete_Solid";
            b.Place("Player Start", CourseStart, Quaternion.identity).AddComponent<TubeKitPlayerStart>();

            b.Sun();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = level.ambientColor;
            RenderSettings.fog = false;

            var bay = b.Group("Bay", Vector3.zero);
            b.BayParts(bay, true);
            b.CourseParts(level);
            b.CourseProbes();
            return b.Finish(folder, CourseId);
        }

        static ShowcaseScene Begin(string folder, string id, out TubeKitLevel level)
        {
            ShowcaseArt.Forget();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            // made again from nothing each time: the scene, its art, and an older bake's lighting data
            AssetDatabase.DeleteAsset(folder);
            Files.EnsureAssetFolder(folder);
            var b = new ShowcaseScene(scene, folder + "/Art");
            b.Materials();
            var go = b.Place("Level", Vector3.zero, Quaternion.identity);
            level = go.AddComponent<TubeKitLevel>();
            level.id = id;
            return b;
        }

        Scene Finish(string folder, string sceneName)
        {
            SaveMeshes();
            string path = folder + "/" + sceneName + ".unity";
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("the scene " + path + " could not be saved");
            TakePicture(scene, folder);
            return scene;
        }

        /// <summary>
        /// the level's picture for the Hub's panel, as Take Picture draws it: the yard from the south over the start, toward
        /// the house; the course from behind its start, downrange. Saved beside the scene, set on the level, scene saved
        /// </summary>
        internal static void TakePicture(Scene scene, string folder)
        {
            var level = LevelStarter.FindLevel(scene);
            bool course = level.id == CourseId;
            Vector3 eye = course ? new Vector3(0f, 2.2f, -3f) : new Vector3(6f, 3.2f, -24f);
            Vector3 look = course ? new Vector3(0f, 1.2f, 12f) : new Vector3(-5f, 2.2f, 8f);
            string asset = folder + "/" + level.id + " Picture.png";
            if (!LevelStarter.Render(eye, Quaternion.LookRotation(look - eye), 60f, level, System.IO.Path.Combine(Ctx.ProjectFolder, asset), out string why))
                throw new InvalidOperationException("the level's picture could not be drawn: " + why);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            level.picture = AssetDatabase.LoadAssetAtPath<Texture2D>(asset);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        void SaveMeshes()
        {
            // the skinned flag's mesh is made in memory: kept as an asset so the saved scene keeps it
            foreach (var r in scene.GetRootGameObjects())
                foreach (var s in r.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh != null && !AssetDatabase.Contains(s.sharedMesh))
                    {
                        Files.EnsureAssetFolder(art);
                        AssetDatabase.CreateAsset(s.sharedMesh, art + "/" + Files.Safe(s.sharedMesh.name) + ".asset");
                    }
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------------------------------ materials and parts
        void Materials()
        {
            string tex = art + "/Textures";
            concrete = ShowcaseArt.Lit(art, "Concrete", Color.white, ShowcaseArt.Noisy(tex, "Concrete", new Color(0.5f, 0.5f, 0.48f), new Color(0.64f, 0.63f, 0.6f), 3), 2f, 0.15f);
            plaster = ShowcaseArt.Lit(art, "Plaster", Color.white, ShowcaseArt.Noisy(tex, "Plaster", new Color(0.72f, 0.65f, 0.54f), new Color(0.8f, 0.74f, 0.63f), 5), 3f, 0.1f);
            planks = ShowcaseArt.Lit(art, "Planks", Color.white, ShowcaseArt.Planks(tex, "Planks", new Color(0.33f, 0.26f, 0.19f), new Color(0.5f, 0.42f, 0.32f), 9), 1.2f, 0.25f);
            roofing = ShowcaseArt.Lit(art, "Roofing", Color.white, ShowcaseArt.Noisy(tex, "Roofing", new Color(0.2f, 0.2f, 0.21f), new Color(0.28f, 0.28f, 0.29f), 13), 2f, 0.2f);
            rust = ShowcaseArt.Lit(art, "Rusty Steel", Color.white, ShowcaseArt.Noisy(tex, "Rust", new Color(0.3f, 0.17f, 0.1f), new Color(0.45f, 0.3f, 0.2f), 21), 0.8f, 0.3f, 0.4f);
            darkMetal = ShowcaseArt.Lit(art, "Dark Metal", new Color(0.17f, 0.18f, 0.19f), null, 1f, 0.45f, 0.7f);
            steel = ShowcaseArt.Lit(art, "Steel", new Color(0.5f, 0.52f, 0.55f), null, 1f, 0.55f, 0.85f);
            chrome = ShowcaseArt.Lit(art, "Chrome", new Color(0.92f, 0.92f, 0.94f), null, 1f, 0.95f, 1f);
            redPaint = ShowcaseArt.Lit(art, "Red Paint", new Color(0.75f, 0.07f, 0.05f), null, 1f, 0.5f);
            yellowPaint = ShowcaseArt.Lit(art, "Yellow Paint", new Color(0.95f, 0.72f, 0.1f), null, 1f, 0.4f);
            offWhite = ShowcaseArt.Lit(art, "Off White", new Color(0.86f, 0.85f, 0.8f), null, 1f, 0.3f);
            rubber = ShowcaseArt.Lit(art, "Green Shade", new Color(0.1f, 0.3f, 0.18f), null, 1f, 0.4f);
            warmGlow = ShowcaseArt.Glow(art, "Lamp Glow", new Color(1f, 0.95f, 0.85f), new Color(2.4f, 1.9f, 1.2f));
        }

        GameObject Place(string name, Vector3 at, Quaternion rot, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            else SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.localPosition = at;
            go.transform.localRotation = rot;
            return go;
        }

        Transform Group(string name, Vector3 at) => Place(name, at, Quaternion.identity).transform;

        static void Still(GameObject go)
        {
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.receiveGI = ReceiveGI.Lightmaps;
        }

        static void Surface(GameObject go, string surface)
        {
            if (!string.IsNullOrEmpty(surface)) go.AddComponent<TubeKitSurface>().surface = surface;
        }

        /// <summary>a box of plain mesh, its center and size in its parent's space: drawn, solid, and baked unless told otherwise</summary>
        GameObject Box(string name, Vector3 center, Vector3 size, Material mat, Transform parent = null, bool still = true, bool solid = true, string surface = null)
        {
            var go = Place(name, center, Quaternion.identity, parent);
            Items.Draw(go, ShowcaseArt.Box(art + "/Meshes", size), mat);
            if (solid) go.AddComponent<BoxCollider>().size = size;
            if (still) Still(go);
            if (solid) Surface(go, surface);
            return go;
        }

        /// <summary>a box from its lowest to its highest corner, in its parent's space</summary>
        GameObject Span(string name, Vector3 min, Vector3 max, Material mat, Transform parent = null, string surface = null)
            => Box(name, (min + max) * 0.5f, max - min, mat, parent, true, true, surface);

        GameObject Cylinder(string name, Vector3 foot, float radius, float height, Material mat, Transform parent = null, bool still = true, bool solid = true, string surface = null)
        {
            var go = Place(name, foot, Quaternion.identity, parent);
            Items.Draw(go, ShowcaseArt.Cylinder(art + "/Meshes", radius, height), mat);
            if (solid)
            {
                var c = go.AddComponent<CapsuleCollider>();
                c.radius = radius;
                c.height = Mathf.Max(height, radius * 2f);
                c.center = new Vector3(0f, height * 0.5f, 0f);
                Surface(go, surface);
            }
            if (still) Still(go);
            return go;
        }

        static void LightmapScale(UnityEngine.Object o, float scale)
        {
            var so = new SerializedObject(o);
            var p = so.FindProperty("m_ScaleInLightmap");
            if (p == null) return;
            p.floatValue = scale;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        Light Lamp(string name, Vector3 at, Color color, float intensity, float range, bool baked, Transform parent = null)
        {
            var go = Place(name, at, Quaternion.identity, parent);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.lightmapBakeType = baked ? LightmapBakeType.Baked : LightmapBakeType.Realtime;
            l.shadows = baked ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        Light Sun()
        {
            var go = Place("Sun", new Vector3(0f, 20f, 0f), Quaternion.Euler(22f, 48f, 0f));
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = new Color(1f, 0.84f, 0.66f);
            l.intensity = 1.5f;
            l.lightmapBakeType = LightmapBakeType.Baked;
            l.shadows = LightShadows.Soft;
            var so = new SerializedObject(l);
            var angle = so.FindProperty("m_ShadowAngle");
            if (angle != null) { angle.floatValue = 1.5f; so.ApplyModifiedPropertiesWithoutUndo(); }
            return l;
        }

        /// <summary>the yard's sky: Unity's Skybox/Procedural at golden hour, its sun the level's Sun</summary>
        Material GoldenSky(string path)
        {
            AssetDatabase.DeleteAsset(path);
            var m = new Material(Shader.Find("Skybox/Procedural")) { name = "Golden Sky" };
            m.SetFloat("_SunSize", 0.045f);
            m.SetFloat("_SunSizeConvergence", 5f);
            m.SetFloat("_AtmosphereThickness", 1.3f);
            m.SetColor("_SkyTint", new Color(0.55f, 0.56f, 0.64f));
            m.SetColor("_GroundColor", new Color(0.37f, 0.35f, 0.33f));
            m.SetFloat("_Exposure", 1.25f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------------------------------ motion
        static AnimationClip Clip(string folder, string name, GameObject go, Vector3 from, Vector3 to, float seconds, bool eased)
        {
            var clip = new AnimationClip { name = name };
            string[] axes = { "x", "y", "z" };
            for (int k = 0; k < 3; k++)
            {
                var c = eased ? AnimationCurve.EaseInOut(0f, from[k], seconds, to[k]) : AnimationCurve.Linear(0f, from[k], seconds, to[k]);
                AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalPosition." + axes[k]), c);
            }
            var s = AnimationUtility.GetAnimationClipSettings(clip);
            s.loopTime = false;
            AnimationUtility.SetAnimationClipSettings(clip, s);
            string path = folder + "/" + name + ".anim";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(clip, path);
            string ctrl = folder + "/" + name + ".controller";
            AssetDatabase.DeleteAsset(ctrl);
            var ac = AnimatorController.CreateAnimatorControllerAtPathWithClip(ctrl, clip);
            var a = go.AddComponent<Animator>();
            a.runtimeAnimatorController = ac;
            a.applyRootMotion = false;
            return clip;
        }

        static TubeKitMotion Motion(GameObject go, MotionStarts starts, MotionPlays plays)
        {
            var m = go.AddComponent<TubeKitMotion>();
            m.starts = starts;
            m.plays = plays;
            return m;
        }

        static void Trig(GameObject go, TriggerWhen when, string send, float delay = 0f)
        {
            var t = go.AddComponent<TubeKitTrigger>();
            t.when = when;
            t.send = send;
            t.delay = delay;
        }

        static void On(GameObject go, string signal, string action)
        {
            var s = go.AddComponent<TubeKitOnSignal>();
            s.signal = signal;
            s.action = action;
        }

        static BoxCollider Zone(GameObject go, Vector3 center, Vector3 size)
        {
            var b = go.AddComponent<BoxCollider>();
            b.isTrigger = true;
            b.center = center;
            b.size = size;
            return b;
        }

        // ------------------------------------------------------------------------------------------ the yard's parts
        void Terrain(string folder)
        {
            var grass = LevelFixtures.LayerOf(folder, "Grass", ShowcaseArt.Ground(folder, "Grass Color", new Color(0.3f, 0.47f, 0.17f), new Color(0.42f, 0.58f, 0.24f), 7), 2.5f);
            var soil = LevelFixtures.LayerOf(folder, "Soil", ShowcaseArt.Noisy(folder, "Soil Color", new Color(0.29f, 0.22f, 0.12f), new Color(0.36f, 0.28f, 0.15f), 13), 3f);
            var gravel = LevelFixtures.LayerOf(folder, "Gravel", ShowcaseArt.Noisy(folder, "Gravel Color", new Color(0.26f, 0.25f, 0.17f), new Color(0.33f, 0.32f, 0.2f), 17), 2f);
            var t = LevelFixtures.MakeTerrain(scene, folder, "Ground", new Vector3(-64f, 0f, -64f), new Vector3(128f, 20f, 128f), 129, Height, grass, soil, gravel);
            var look = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "Ground Look" };
            AssetDatabase.CreateAsset(look, folder + "/Ground Look.mat");
            t.materialTemplate = look;
            // the soil path: from the south edge past the start to the house's door, a branch to the bay, and one to the gate
            var path = new[]
            {
                new[] { new Vector2(0f, -40f), new Vector2(0f, -16f), new Vector2(-2f, -6f), new Vector2(-7.3f, 3f) },
                new[] { new Vector2(0f, -12f), new Vector2(5.5f, -7.5f) },
                new[] { new Vector2(-2f, -6f), new Vector2(-14f, -2f), new Vector2(-30f, 0f) },
            };
            LevelFixtures.PaintWhere(t, 1, (x, z) =>
            {
                var p = new Vector2(x, z);
                foreach (var line in path)
                    for (int k = 0; k + 1 < line.Length; k++)
                        if (ToSegment(p, line[k], line[k + 1]) < 1.8f) return true;
                return false;
            });
            // gravel downrange of the bay
            LevelFixtures.PaintWhere(t, 2, (x, z) => x > 5f && x < 17f && z > -2f && z < 23f);
            var tk = t.gameObject.AddComponent<TubeKitTerrain>();
            tk.tintFromLayers = true;
            tk.surfaces = new[] { "Sand_Solid", "Sand_Solid", "Sand_Solid" };
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic);
            LightmapScale(t, 0.25f);
            // pines in a ring at the yard's edge, none in front of the gate or behind the bay's backstop
            var pines = new List<(int, Vector3, float, float, float)>();
            for (int k = 0; k < 48; k++)
            {
                float a = k * Mathf.PI * 2f / 48f + 0.06f * Mathf.Sin(k * 2.3f);
                float r = 36f + 5f * Mathf.Sin(k * 1.7f) + 2f * Mathf.Cos(k * 3.1f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                // the field beyond the gate stays clear for the enemies
                if (x < -20f && Mathf.Abs(z) < 24f) continue;
                if (x > 2f && x < 20f && z > 18f && z < 40f) continue;
                pines.Add((0, new Vector3(x, Height(x, z), z), k * 0.83f, 0.9f + (k % 3) * 0.1f, 0.85f + (k % 5) * 0.08f));
            }
            LevelFixtures.PlaceTrees(t, new[] { LevelFixtures.Pine(folder + "/Pine") }, pines);
        }

        static float ToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        void House()
        {
            var h = Group("Range House", Vector3.zero).transform;
            // the pad, sunk 0.15 into the ground, its top at 0.15
            Span("Pad", new Vector3(-14f, -0.15f, 3f), new Vector3(-0.5f, 0.15f, 15f), concrete, h);
            const float y0 = 0.15f, y1 = 3.15f;
            // the south wall, z 6 to 6.25: a window at x -11.5 to -10, the door at x -8 to -6.6
            Span("South Wall West", new Vector3(-13f, y0, 6f), new Vector3(-11.5f, y1, 6.25f), plaster, h);
            Span("Under Window", new Vector3(-11.5f, y0, 6f), new Vector3(-10f, 1.15f, 6.25f), plaster, h);
            Span("Over Window", new Vector3(-11.5f, 2.15f, 6f), new Vector3(-10f, y1, 6.25f), plaster, h);
            Span("South Wall Middle", new Vector3(-10f, y0, 6f), new Vector3(-8f, y1, 6.25f), plaster, h);
            Span("Over Door", new Vector3(-8f, 2.35f, 6f), new Vector3(-6.6f, y1, 6.25f), plaster, h);
            Span("South Wall East", new Vector3(-6.6f, y0, 6f), new Vector3(-3f, y1, 6.25f), plaster, h);
            Span("North Wall", new Vector3(-13f, y0, 13.75f), new Vector3(-3f, y1, 14f), plaster, h);
            Span("West Wall", new Vector3(-13f, y0, 6.25f), new Vector3(-12.75f, y1, 13.75f), plaster, h);
            Span("East Wall", new Vector3(-3.25f, y0, 6.25f), new Vector3(-3f, y1, 13.75f), plaster, h);
            Span("Window Sill", new Vector3(-11.6f, 1.1f, 5.9f), new Vector3(-9.9f, 1.15f, 6.3f), offWhite, h);
            Span("Roof", new Vector3(-13.1f, y1, 5.9f), new Vector3(-2.9f, 3.4f, 14.1f), roofing, h);
            // the parapet, open on the east side where the lift arrives (z 9.35 to 11.05)
            Span("Parapet South", new Vector3(-13.1f, 3.4f, 5.9f), new Vector3(-2.9f, 3.8f, 6.1f), plaster, h);
            Span("Parapet North", new Vector3(-13.1f, 3.4f, 13.9f), new Vector3(-2.9f, 3.8f, 14.1f), plaster, h);
            Span("Parapet West", new Vector3(-13.1f, 3.4f, 6.1f), new Vector3(-12.9f, 3.8f, 13.9f), plaster, h);
            Span("Parapet East South", new Vector3(-3.1f, 3.4f, 6.1f), new Vector3(-2.9f, 3.8f, 9.35f), plaster, h);
            Span("Parapet East North", new Vector3(-3.1f, 3.4f, 11.05f), new Vector3(-2.9f, 3.8f, 13.9f), plaster, h);
            Span("Chimney", new Vector3(-5.35f, 3.4f, 12.15f), new Vector3(-4.65f, 5.2f, 12.85f), concrete, h);
            Span("Chimney Cap", new Vector3(-5.45f, 5.2f, 12.05f), new Vector3(-4.55f, 5.28f, 12.95f), darkMetal, h);

            // the door: slides 1.55 m east in 0.8 s when the player walks up, back when they walk away
            var door = Box("Door", DoorClosed, new Vector3(1.5f, 2.25f, 0.08f), planks, h, false, true, "WoodSpruce_48mm");
            Box("Door Handle", new Vector3(-0.6f, 0f, -0.07f), new Vector3(0.12f, 0.04f, 0.06f), darkMetal, door.transform, false, false);
            Clip(art, "Door Open", door, DoorClosed, DoorClosed + Vector3.right * DoorSlide, DoorSeconds, true);
            Motion(door, MotionStarts.WaitsForASignal, MotionPlays.AsTheClipSays);
            On(door, "door open", "play");
            On(door, "door close", "reverse");
            var zone = Place("Door Zone", new Vector3(-7.3f, 0.15f, 6.1f), Quaternion.identity, h);
            Zone(zone, new Vector3(0f, 1.25f, 0f), new Vector3(3f, 2.5f, 5f));
            Trig(zone, TriggerWhen.ThePlayerEnters, "door open");
            Trig(zone, TriggerWhen.ThePlayerLeaves, "door close");
            // a lamp over the door, Baked
            Box("Door Lamp Shade", new Vector3(-7.3f, 2.62f, 5.85f), new Vector3(0.36f, 0.12f, 0.22f), warmGlow, h, true, false);
            Lamp("Door Lamp", new Vector3(-7.3f, 2.5f, 5.55f), new Color(1f, 0.8f, 0.55f), 1.8f, 6f, true, h);

            // inside: a ceiling lamp (Baked), a desk with a lamp in real time and its switch, a chrome ball, a shelf
            Box("Ceiling Lamp Shade", new Vector3(-8f, 3.11f, 10.5f), new Vector3(0.6f, 0.08f, 0.6f), warmGlow, h, true, false);
            Lamp("Ceiling Lamp", new Vector3(-8f, 2.85f, 10.5f), new Color(1f, 0.9f, 0.75f), 2.6f, 8f, true, h);
            Span("Desk Top", new Vector3(-12.4f, 0.87f, 12.5f), new Vector3(-10.6f, 0.93f, 13.3f), planks, h, "WoodSpruce_24mm");
            foreach (var x in new[] { -12.3f, -10.7f })
                foreach (var z in new[] { 12.6f, 13.2f })
                    Box("Desk Leg", new Vector3(x, 0.51f, z), new Vector3(0.06f, 0.72f, 0.06f), darkMetal, h);
            var lamp = Place("Desk Lamp", new Vector3(-12f, 0.93f, 13.05f), Quaternion.identity, h);
            Cylinder("Lamp Base", Vector3.zero, 0.08f, 0.03f, darkMetal, lamp.transform, false, false);
            Cylinder("Lamp Stem", new Vector3(0f, 0.03f, 0f), 0.012f, 0.32f, darkMetal, lamp.transform, false, false);
            Box("Lamp Shade", new Vector3(0f, 0.38f, 0f), new Vector3(0.2f, 0.1f, 0.2f), rubber, lamp.transform, false, false);
            var bulb = Place("Lamp Bulb", new Vector3(0f, 0.32f, 0f), Quaternion.identity, lamp.transform);
            bulb.transform.localScale = Vector3.one * 0.07f;
            Items.Draw(bulb, ShowcaseArt.Sphere(art + "/Meshes"), warmGlow);
            Lamp("Lamp Light", new Vector3(0f, 0.28f, 0f), new Color(1f, 0.78f, 0.5f), 1.4f, 3.5f, false, lamp.transform);
            On(lamp, "lamp", "toggleShown");
            var sw = Box("Light Switch", LightSwitch, new Vector3(0.08f, 0.12f, 0.03f), offWhite, h, false, true, "Plastic_Solid");
            Trig(sw, TriggerWhen.AHandTouchesIt, "lamp");
            Span("Pedestal", new Vector3(-5.2f, 0.15f, 12.3f), new Vector3(-4.8f, 1.15f, 12.7f), concrete, h);
            var ball = Place("Chrome Ball", new Vector3(-5f, 1.33f, 12.5f), Quaternion.identity, h);
            ball.transform.localScale = Vector3.one * 0.35f;
            Items.Draw(ball, ShowcaseArt.Sphere(art + "/Meshes"), chrome);
            ball.AddComponent<SphereCollider>().radius = 0.5f;
            Surface(ball, "MildSteel_Solid");
            Span("Shelf", new Vector3(-12.7f, 0.15f, 7.2f), new Vector3(-12.3f, 1.9f, 9.6f), planks, h, "WoodSpruce_24mm");
            var rp = Place("Room Reflections", new Vector3(-8f, 1.65f, 10f), Quaternion.identity, h).AddComponent<ReflectionProbe>();
            rp.size = new Vector3(9.5f, 3f, 7.5f);
            rp.center = Vector3.zero;
            rp.boxProjection = true;
            rp.resolution = 256;

            // the generator by the west side, and its hum
            var gen = Group("Generator", new Vector3(-15.6f, 0f, 9f));
            Span("Generator Slab", new Vector3(-1.1f, -0.1f, -0.8f), new Vector3(1.1f, 0.15f, 0.8f), concrete, gen);
            Span("Generator Body", new Vector3(-0.8f, 0.15f, -0.45f), new Vector3(0.8f, 1.15f, 0.45f), yellowPaint, gen, "MildSteel_5mm");
            Span("Generator Grille", new Vector3(0.8f, 0.3f, -0.3f), new Vector3(0.83f, 1.0f, 0.3f), darkMetal, gen, "MildSteel_3mm");
            Cylinder("Muffler", new Vector3(-0.5f, 1.15f, -0.2f), 0.06f, 0.45f, darkMetal, gen);
            var hum = Place("Generator Hum", new Vector3(0f, 0.8f, 0f), Quaternion.identity, gen);
            var a = hum.AddComponent<AudioSource>();
            a.clip = ShowcaseArt.Hum(art + "/Sounds");
            a.playOnAwake = true;
            a.loop = true;
            a.volume = 0.8f;
            a.spatialBlend = 1f;
            a.minDistance = 1.5f;
            a.maxDistance = 25f;

            // the sign RANGE on the house, right of the door
            DecalAt("Range Sign", new Vector3(-3.95f, 2.05f, 5.92f), Quaternion.identity, new Vector3(1.6f, 0.5f, 0.3f),
                    ShowcaseArt.Decal(art, "Range Sign", ShowcaseArt.RangeSign(art + "/Textures")), h);
        }

        void DecalAt(string name, Vector3 at, Quaternion rot, Vector3 size, Material m, Transform parent)
        {
            var go = Place(name, at, rot, parent);
            var p = go.AddComponent<DecalProjector>();
            p.material = m;
            p.size = size;
            p.pivot = Vector3.zero;
        }

        void Lift()
        {
            var g = Group("Lift Shaft", Vector3.zero);
            // two posts and a beam on the open side: the house's wall is the other side
            foreach (var dz in new[] { -0.9f, 0.9f })
                Box("Lift Post", new Vector3(LiftDown.x + 0.9f, 2.05f, LiftDown.z + dz), new Vector3(0.1f, 3.8f, 0.1f), yellowPaint, g, true, true, "MildSteel_10mm");
            Box("Lift Beam East", new Vector3(LiftDown.x + 0.9f, 4f, LiftDown.z), new Vector3(0.1f, 0.1f, 1.9f), yellowPaint, g, true, true, "MildSteel_10mm");
            // the platform: stand on it for a second and it goes up or down
            var lift = Box("Lift", LiftDown, new Vector3(1.6f, 0.15f, 1.6f), steel, null, false, true, "MildSteel_10mm");
            Clip(art, "Lift Up", lift, LiftDown, LiftDown + Vector3.up * LiftRise, LiftSeconds, true);
            Motion(lift, MotionStarts.WaitsForASignal, MotionPlays.AsTheClipSays);
            On(lift, "lift", "toggle");
            var zone = Place("Lift Zone", Vector3.zero, Quaternion.identity, lift.transform);
            Zone(zone, new Vector3(0f, 1.05f, 0f), new Vector3(1.3f, 2f, 1.3f));
            Trig(zone, TriggerWhen.ThePlayerEnters, "lift", 1f);
        }

        /// <summary>the shooting bay, in the space of its firing line's middle; the course's has a back wall, side walls, and a floor downrange</summary>
        void BayParts(Transform bay, bool course)
        {
            Span("Bay Floor", new Vector3(-6f, -0.2f, -4f), new Vector3(6f, 0.1f, 4f), concrete, bay);
            Span("Bench Top", new Vector3(-4f, 0.8f, 0.8f), new Vector3(4f, 0.9f, 1.6f), planks, bay, "WoodSpruce_48mm");
            foreach (var x in new[] { -3.8f, 3.8f })
                foreach (var z in new[] { 0.9f, 1.5f })
                    Box("Bench Leg", new Vector3(x, 0.45f, z), new Vector3(0.08f, 0.7f, 0.08f), darkMetal, bay);
            foreach (var x in new[] { -5.8f, 5.8f })
                foreach (var z in new[] { -3.8f, 2.6f })
                    Box("Canopy Post", new Vector3(x, 1.55f, z), new Vector3(0.2f, 2.9f, 0.2f), darkMetal, bay, true, true, "MildSteel_10mm");
            Span("Canopy", new Vector3(-6.2f, 3f, -4.2f), new Vector3(6.2f, 3.15f, 3f), roofing, bay, "MildSteel_5mm");
            Span("Baffle West", new Vector3(-6.2f, 0.1f, -4f), new Vector3(-6f, 2.3f, 8f), planks, bay, "WoodSpruce_96mm");
            Span("Baffle East", new Vector3(6f, 0.1f, -4f), new Vector3(6.2f, 2.3f, 8f), planks, bay, "WoodSpruce_96mm");
            foreach (var x in new[] { -3f, 3f })
            {
                Box("Bay Lamp Shade", new Vector3(x, 2.95f, -0.2f), new Vector3(0.6f, 0.08f, 0.22f), warmGlow, bay, true, false);
                Lamp(x < 0 ? "Bay Lamp West" : "Bay Lamp East", new Vector3(x, 2.75f, -0.2f), new Color(1f, 0.88f, 0.7f), 2.2f, 7f, true, bay);
            }
            // the lane numbers, painted on the floor in front of the bench
            var lanes = new[] { '1', '2', '3' };
            for (int k = 0; k < 3; k++)
                DecalAt("Lane " + lanes[k], new Vector3(-2.5f + 2.5f * k, 0.1f, 2.5f), Quaternion.Euler(90f, 0f, 0f), new Vector3(0.45f, 0.6f, 0.3f),
                        ShowcaseArt.Decal(art, "Lane " + lanes[k], ShowcaseArt.LaneNumber(art + "/Textures", lanes[k])), bay);
            // the rail and its target, running from one end to the other and back (Ping Pong)
            foreach (var x in new[] { -5.2f, 5.2f })
                Box("Rail Post", new Vector3(x, 0.95f, 21f), new Vector3(0.1f, 1.9f, 0.1f), darkMetal, bay, true, true, "MildSteel_10mm");
            Box("Rail", new Vector3(0f, 1.86f, 21f), new Vector3(10.5f, 0.08f, 0.08f), steel, bay, true, true, "MildSteel_10mm");
            var from = new Vector3(-4.4f, 1.8f, 21f);
            var runner = Place("Rail Target", from, Quaternion.identity, bay);
            Box("Rail Hanger", new Vector3(0f, -0.15f, 0f), new Vector3(0.03f, 0.3f, 0.03f), darkMetal, runner.transform, false, false);
            var face = ShowcaseArt.Lit(art, "Target Face", Color.white, ShowcaseArt.TargetFace(art + "/Textures"), 1f, 0.1f);
            face.SetTextureScale("_BaseMap", new Vector2(1f / 0.5f, 1f / 0.6f));
            EditorUtility.SetDirty(face);
            Box("Rail Target Board", new Vector3(0f, -0.6f, 0f), new Vector3(0.5f, 0.6f, 0.03f), face, runner.transform, false, true, "Target_Cardboard");
            Clip(art, "Rail Run", runner, from, new Vector3(4.4f, 1.8f, 21f), 5f, false);
            Motion(runner, MotionStarts.WhenTheLevelLoads, MotionPlays.PingPong);
            // the backstop
            Span("Backstop", new Vector3(-6.5f, 0f, 28f), new Vector3(6.5f, 3.5f, 28.4f), planks, bay, "WoodSpruce_500mm");
            Span("Backstop Cap", new Vector3(-6.6f, 3.5f, 27.9f), new Vector3(6.6f, 3.65f, 28.5f), darkMetal, bay);
            if (!course) return;
            // the course's stage: a floor downrange, walls round it, a wall behind the bench
            // the side walls go on from the baffles' ends, so nobody walks off the stage beside them
            Span("Range Floor", new Vector3(-6.4f, -0.3f, 4f), new Vector3(6.4f, 0f, 28.5f), concrete, bay);
            Span("Side Wall West", new Vector3(-6.4f, 0f, 8f), new Vector3(-6.2f, 1.3f, 28.5f), planks, bay, "WoodSpruce_96mm");
            Span("Side Wall East", new Vector3(6.2f, 0f, 8f), new Vector3(6.4f, 1.3f, 28.5f), planks, bay, "WoodSpruce_96mm");
            Span("Back Wall", new Vector3(-6.2f, 0.1f, -4.2f), new Vector3(6.2f, 2.3f, -4f), planks, bay, "WoodSpruce_96mm");
        }

        /// <summary>the items on the yard's bench and the steel downrange, each a TubeKit Spawn of the kind Item</summary>
        void BayItems()
        {
            var g = Group("Bay Items", Vector3.zero);
            void Item(string name, string id, Vector3 at, Vector3 euler)
            {
                var s = Place(name, at, Quaternion.Euler(euler), g).AddComponent<TubeKitSpawn>();
                s.kind = "item";
                s.item = id;
            }
            // on the bench, its top at 0.9: each a little above it, lying on its side, so it settles when the level loads
            Item("Pistol", Pistol, new Vector3(9f, 0.93f, -4.85f), new Vector3(0f, 0f, 90f));
            Item("Pistol Magazine 1", PistolMag, new Vector3(9.5f, 0.93f, -4.95f), new Vector3(0f, 0f, 90f));
            Item("Pistol Magazine 2", PistolMag, new Vector3(9.7f, 0.93f, -4.95f), new Vector3(0f, 0f, 90f));
            Item("Rifle", Rifle, new Vector3(11.3f, 0.95f, -4.8f), new Vector3(0f, 90f, 90f));
            Item("Rifle Magazine", RifleMag, new Vector3(12.7f, 0.93f, -4.75f), new Vector3(0f, 0f, 90f));
            // steel downrange, on the ground, its front to the bench: the classic popper falls to a hit on its front, the
            // plate is a loose prop that swings when shot and stands again (level-items.md)
            Item("Steel Popper", Popper, new Vector3(9.5f, 0.01f, 7f), new Vector3(0f, 180f, 0f));
            Item("Steel Plate", "extref://footlong.base/Item/Target_PopSteelPlate20cm", new Vector3(12.5f, 0.01f, 8.5f), new Vector3(0f, 180f, 0f));
        }

        void WestWall()
        {
            var g = Group("West Wall", Vector3.zero);
            Span("Wall South", new Vector3(-24.15f, 0f, -18f), new Vector3(-23.85f, 1.4f, -2.45f), concrete, g);
            Span("Wall North", new Vector3(-24.15f, 0f, 2.45f), new Vector3(-23.85f, 1.4f, 18f), concrete, g);
            Span("Gate Post South", new Vector3(-24.2f, 0f, -2.45f), new Vector3(-23.8f, 1.8f, -2.05f), concrete, g);
            Span("Gate Post North", new Vector3(-24.2f, 0f, 2.05f), new Vector3(-23.8f, 1.8f, 2.45f), concrete, g);
            // a wall lamp on the yard's face of the south post: a dark housing with its glowing lens under it
            Box("Gate Lamp Housing", new Vector3(-23.72f, 1.62f, -2.25f), new Vector3(0.16f, 0.1f, 0.2f), darkMetal, g, true, false);
            Box("Gate Lamp Lens", new Vector3(-23.71f, 1.56f, -2.25f), new Vector3(0.12f, 0.02f, 0.16f), warmGlow, g, true, false);
            Lamp("Gate Lamp", new Vector3(-23.5f, 1.45f, -2.25f), new Color(1f, 0.8f, 0.55f), 1.6f, 6f, true, g);
            // the gate: rolls 4.3 m south behind the wall, with its sound, when the button is pressed, and back the next time
            var gate = Place("Gate", GateClosed, Quaternion.identity);
            var col = gate.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.85f, 0f);
            col.size = new Vector3(0.08f, 1.6f, 4.1f);
            Surface(gate, "MildSteel_10mm");
            Box("Gate Rail Top", new Vector3(0f, 1.6f, 0f), new Vector3(0.06f, 0.06f, 4.1f), darkMetal, gate.transform, false, false);
            Box("Gate Rail Bottom", new Vector3(0f, 0.12f, 0f), new Vector3(0.06f, 0.06f, 4.1f), darkMetal, gate.transform, false, false);
            for (int k = 0; k <= 10; k++)
                Box("Gate Bar", new Vector3(0f, 0.86f, -2f + 0.4f * k), new Vector3(0.03f, 1.44f, 0.03f), darkMetal, gate.transform, false, false);
            Clip(art, "Gate Open", gate, GateClosed, GateClosed + Vector3.back * GateSlide, GateSeconds, true);
            Motion(gate, MotionStarts.WaitsForASignal, MotionPlays.AsTheClipSays);
            On(gate, "gate", "toggle");
            var a = gate.AddComponent<AudioSource>();
            a.clip = ShowcaseArt.GateRoll(art + "/Sounds");
            a.playOnAwake = false;
            a.loop = false;
            a.spatialBlend = 1f;
            a.minDistance = 2f;
            a.maxDistance = 30f;
            On(gate, "gate", "playSound");
            // the button on the north post, on a yellow plate: pressed, it goes in and comes back
            Span("Button Plate", new Vector3(-23.8f, 1.04f, 2.14f), new Vector3(-23.77f, 1.26f, 2.36f), yellowPaint, g, "MildSteel_3mm");
            var button = Box("Gate Button", GateButton, new Vector3(0.05f, 0.1f, 0.1f), redPaint, g, false, true, "Plastic_Solid");
            Trig(button, TriggerWhen.AHandTouchesIt, "gate");
            Clip(art, "Button Press", button, GateButton, GateButton + Vector3.left * 0.02f, 0.12f, false);
            Motion(button, MotionStarts.WaitsForASignal, MotionPlays.ThereAndBack);
            On(button, "gate", "play");
        }

        /// <summary>two enemy spawns in the field beyond the gate, each started by the signal gate</summary>
        void Enemies()
        {
            var g = Group("Enemies", Vector3.zero);
            TubeKitSpawn Spawn(string name, Vector3 at, float yaw)
            {
                var go = Place(name, new Vector3(at.x, Height(at.x, at.z), at.z), Quaternion.Euler(0f, yaw, 0f), g);
                var s = go.AddComponent<TubeKitSpawn>();
                s.kind = "enemy";
                s.enemy = Greydog;
                s.starts = SpawnStarts.Signal;
                On(go, "gate", "spawn");
                return s;
            }
            var pack = Spawn("Greydog Pack", new Vector3(-31f, 0f, 5f), 90f);
            pack.behavior = SpawnBehavior.Wander;
            pack.radius = 5f;
            pack.count = 3;
            var patrol = Spawn("Greydog Patrol", new Vector3(-29f, 0f, 1f), 0f);
            patrol.behavior = SpawnBehavior.Patrol;
            patrol.loop = SpawnLoop.BackAndForth;
            int n = 0;
            foreach (var p in new[] { new Vector3(-29f, 0f, 1f), new Vector3(-33f, 0f, 7f), new Vector3(-29f, 0f, 13f) })
            {
                var pt = new GameObject("Point " + (++n));
                pt.transform.SetParent(patrol.transform, false);
                pt.transform.position = new Vector3(p.x, Height(p.x, p.z), p.z);
            }
        }

        /// <summary>the barrel fire with its baked glow</summary>
        void Yard()
        {
            var g = Group("Yard", Vector3.zero);
            Cylinder("Fire Barrel", Fire, 0.3f, 0.9f, rust, g, true, true, "MildSteel_3mm");
            Lamp("Fire Glow", Fire + new Vector3(0f, 1.4f, 0f), new Color(1f, 0.55f, 0.25f), 2.4f, 6f, true, g);
            string tex = art + "/Textures";
            var fire = Place("Barrel Fire", Fire + new Vector3(0f, 0.85f, 0f), Quaternion.Euler(-90f, 0f, 0f), g).AddComponent<ParticleSystem>();
            var main = fire.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.5f);
            main.maxParticles = 120;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = fire.emission;
            em.rateOverTime = 45f;
            var shape = fire.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.2f;
            var col = fire.colorOverLifetime;
            col.enabled = true;
            var fg = new Gradient();
            fg.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.5f), 0f), new GradientColorKey(new Color(1f, 0.35f, 0.1f), 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fg);
            var size = fire.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.3f));
            fire.GetComponent<ParticleSystemRenderer>().sharedMaterial = ShowcaseArt.Particles(art, "Fire", ShowcaseArt.Dot(tex, "Flame", 1.5f), new Color(1f, 0.55f, 0.2f, 1f), true);

            // smoke from the house's chimney, drifting north-east with the wind
            var smoke = Place("Chimney Smoke", Chimney, Quaternion.Euler(-90f, 0f, 0f), g).AddComponent<ParticleSystem>();
            var sm = smoke.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(4f, 6f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            sm.maxParticles = 50;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            var sem = smoke.emission;
            sem.rateOverTime = 8f;
            var ssh = smoke.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 8f;
            ssh.radius = 0.15f;
            var vel = smoke.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.35f);
            vel.y = new ParticleSystem.MinMaxCurve(0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.25f);
            var scol = smoke.colorOverLifetime;
            scol.enabled = true;
            var sg = new Gradient();
            sg.SetKeys(new[] { new GradientColorKey(new Color(0.75f, 0.73f, 0.7f), 0f), new GradientColorKey(new Color(0.6f, 0.6f, 0.62f), 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.55f, 0.12f), new GradientAlphaKey(0.3f, 0.6f), new GradientAlphaKey(0f, 1f) });
            scol.color = new ParticleSystem.MinMaxGradient(sg);
            var ssize = smoke.sizeOverLifetime;
            ssize.enabled = true;
            ssize.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));
            smoke.GetComponent<ParticleSystemRenderer>().sharedMaterial = ShowcaseArt.Particles(art, "Smoke", ShowcaseArt.Dot(tex, "Puff", 2.2f), new Color(0.7f, 0.7f, 0.7f, 1f), false);
        }

        /// <summary>the flag: a strip of cloth 1.4 x 0.8 m skinned to two bones, bent at its middle by turning the second</summary>
        void Flag(string folder)
        {
            Cylinder("Flag Pole", new Vector3(-1.2f, 0.15f, 3.6f), 0.05f, 6f, offWhite, null, true, true, "MildSteel_5mm");
            Cylinder("Flag Pole Top", new Vector3(-1.2f, 6.15f, 3.6f), 0.08f, 0.08f, darkMetal, null, true, false);
            var go = Place("Flag", FlagRoot, Quaternion.identity);
            var cloth = ShowcaseArt.Lit(art, "Flag Cloth", Color.white, ShowcaseArt.Flag(art + "/Textures"), 1f, 0.15f);
            cloth.SetTextureScale("_BaseMap", Vector2.one);
            Mats.TwoSided(cloth);
            EditorUtility.SetDirty(cloth);
            var smr = FlagStrip(go, cloth);
            smr.bones[1].localRotation = Quaternion.Euler(FlagBend);
        }

        /// <summary>the flag's mesh: 12 segments along x from 0 to FlagLength, y from -FlagHeight/2 to FlagHeight/2, facing -z, its weights blending from the first bone to the second between 35 and 65 percent of its length</summary>
        static SkinnedMeshRenderer FlagStrip(GameObject go, Material mat)
        {
            const int segments = 12;
            var b0 = new GameObject("Flag Bone 1").transform;
            b0.SetParent(go.transform, false);
            var b1 = new GameObject("Flag Bone 2").transform;
            b1.SetParent(b0, false);
            b1.localPosition = new Vector3(FlagLength * 0.5f, 0f, 0f);
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var w = new List<BoneWeight>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                float w1 = Mathf.Clamp01((t - 0.35f) / 0.3f);
                w1 = w1 * w1 * (3f - 2f * w1);
                foreach (float y in new[] { -FlagHeight * 0.5f, FlagHeight * 0.5f })
                {
                    v.Add(new Vector3(t * FlagLength, y, 0f));
                    n.Add(Vector3.back);
                    uv.Add(new Vector2(t, y > 0f ? 1f : 0f));
                    w.Add(new BoneWeight { boneIndex0 = 0, weight0 = 1f - w1, boneIndex1 = 1, weight1 = w1 });
                }
            }
            var tris = new List<int>();
            for (int i = 0; i < segments; i++) { int a = i * 2; tris.AddRange(new[] { a, a + 1, a + 2, a + 2, a + 1, a + 3 }); }
            var mesh = new Mesh { name = "Flag Cloth" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(tris, 0);
            mesh.boneWeights = w.ToArray();
            mesh.bindposes = new[] { b0.worldToLocalMatrix * go.transform.localToWorldMatrix, b1.worldToLocalMatrix * go.transform.localToWorldMatrix };
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = new[] { b0, b1 };
            smr.rootBone = b0;
            smr.sharedMaterials = new[] { mat };
            smr.shadowCastingMode = ShadowCastingMode.Off;
            return smr;
        }

        // ------------------------------------------------------------------------------------------ light probes
        /// <summary>a Light Probe Group of the points, without those inside a solid collider</summary>
        void Probes(string name, IEnumerable<Vector3> points)
        {
            Physics.SyncTransforms();
            var keep = new List<Vector3>();
            foreach (var p in points)
                if (!Physics.CheckSphere(p, 0.2f, ~0, QueryTriggerInteraction.Ignore)) keep.Add(p);
            var g = Place(name, Vector3.zero, Quaternion.identity).AddComponent<LightProbeGroup>();
            g.probePositions = keep.ToArray();
        }

        void YardProbes()
        {
            var pts = new List<Vector3>();
            // over the whole yard and its edge, every 5 m, at knee and above head height on the ground
            for (float x = -40f; x <= 40.01f; x += 5f)
                for (float z = -40f; z <= 40.01f; z += 5f)
                {
                    float h = Height(x, z);
                    pts.Add(new Vector3(x, h + 0.9f, z));
                    pts.Add(new Vector3(x, h + 3.6f, z));
                }
            // the room, closer, where the lamps change the light
            foreach (var x in new[] { -12.3f, -10.1f, -8f, -5.9f, -3.7f })
                foreach (var z in new[] { 6.7f, 8.9f, 11.1f, 13.3f })
                    foreach (var y in new[] { 1f, 2.6f })
                        pts.Add(new Vector3(x, y, z));
            // the roof, and under the bay's canopy
            foreach (var x in new[] { -12f, -9.3f, -6.6f, -3.9f })
                foreach (var z in new[] { 7f, 10f, 13f })
                    pts.Add(new Vector3(x, 4.3f, z));
            for (float x = 5.5f; x <= 16.6f; x += 2.75f)
                foreach (var z in new[] { -9f, -6.5f, -4f, -2.5f })
                    foreach (var y in new[] { 1.2f, 2.6f })
                        pts.Add(new Vector3(x, y, z));
            Probes("Light Probes", pts);
        }

        void CourseProbes()
        {
            var pts = new List<Vector3>();
            for (float x = -6f; x <= 6.01f; x += 2f)
                for (float z = -3.5f; z <= 28.01f; z += 3.5f)
                {
                    pts.Add(new Vector3(x, 0.9f, z));
                    pts.Add(new Vector3(x, 2.6f, z));
                }
            Probes("Light Probes", pts);
        }

        // ------------------------------------------------------------------------------------------ the course
        void CourseParts(TubeKitLevel level)
        {
            var course = level.gameObject.AddComponent<TubeKitCourse>();
            course.pack = "TubeKit Showcase";
            course.kit = CourseKit.Glock;
            CourseFeature.AddArea(scene, new Pose(CourseStart, Quaternion.identity));
            var stop = CourseFeature.AddStop(course, new Pose(CourseStart, Quaternion.identity));
            // the stop button stands on the bench, its top at hand height
            stop.position = new Vector3(1.6f, 1f, 1.2f);
            var g = Group("Course Targets", Vector3.zero);
            TubeKitSpawn Target(string name, string type, string variant, Vector3 at)
            {
                var s = Place(name, at, Quaternion.Euler(0f, 180f, 0f), g).AddComponent<TubeKitSpawn>();
                s.kind = "courseTarget";
                s.targetType = type;
                s.targetVariant = variant;
                return s;
            }
            Target("Paper Left", "paper", "", new Vector3(-2.4f, 1.3f, 9f));
            Target("No-Shoot", "noShoot", "", new Vector3(0f, 1.3f, 10f));
            Target("Paper Right", "paper", "", new Vector3(2.4f, 1.3f, 9f));
            Target("Popper", "steel", "popper", new Vector3(-1.6f, 0f, 14f)).targetSends = "popper down";
            var runner = Target("Runner", "animated", "", new Vector3(2f, 1.3f, 15f));
            runner.targetMotion = "slideUp";
            runner.targetStartsOn = "popper down";
            var m = TubeKitCourseEditor.Suggested(CourseTally.Of(scene).Points, 10f);
            course.bronze = m[0]; course.silver = m[1]; course.gold = m[2];
        }
    }
}
