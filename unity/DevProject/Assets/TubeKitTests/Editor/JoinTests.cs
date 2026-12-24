// The joins between level features in TubeKit for Unity, each through its seam and never through the other feature's
// fields: a TubeKit On Signal set to Spawn starts a TubeKit Spawn that waits (spawns and motion), what the motion
// feature says moves is left out of lightmaps, decals, and the navigation overlay (motion with lighting, surface, and
// spawns), and a terrain's chunks take the terrain's own lightmap (terrain and lighting).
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
    internal static class JoinTests
    {
        const string Steel = "extref://footlong.base/Item/Target_PopSteelPlate20cm";

        static Scene Starter(string name, out TubeKitLevel level)
        {
            var scene = LevelStarter.Make(Ctx.AssetDir + "/" + name + ".unity", name, null, true, out string why);
            T.Need(scene.IsValid(), "the starter made the level: " + why);
            level = LevelStarter.FindLevel(scene);
            T.Need(level != null, "the starter scene has a TubeKit Level");
            ExportCache.Bump();
            return scene;
        }

        /// <summary>a game content list of the steel plate, used until Done</summary>
        static void Listing()
        {
            string path = Path.Combine(Ctx.DiskDir, "content.json");
            Directory.CreateDirectory(Ctx.DiskDir);
            File.WriteAllText(path, "{\"format\": 1, \"kind\": \"tubekit-content\", \"kinds\": {"
                                    + "\"items\": [{\"id\": \"" + Steel + "\", \"name\": \"Target_PopSteelPlate20cm\", \"source\": \"game\", \"bounds\": [0, 0.3, 0, 0.3, 0.6, 0.2]}]"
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

        static IssueList Check(TubeKitLevel level)
        {
            ExportCache.Bump();
            Physics.SyncTransforms();
            return LevelExporter.Validate(level);
        }

        static LvlLevel ExportAndRead(Scene scene, string folderName)
        {
            EditorSceneManager.SaveScene(scene);
            string folder = Path.Combine(Ctx.DiskDir, folderName);
            var r = ItemExporter.Export(new GameObject[0], folder, new ExportOptions { Levels = new List<Object> { AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) } });
            Issues.NoErrors(r.Issues, "the export");
            string json = File.ReadAllText(Path.Combine(folder, "levels.json"));
            var size = Files.SizeIn(folder);
            var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
            var doc = LevelReader.Read(json, items, size);
            T.True(doc.Error == null, "levels.json reads: " + doc.Error);
            T.True(!doc.Warnings.Any(w => w.Contains("listeners")), "no listener is left out: " + string.Join(" | ", doc.Warnings));
            T.Need(doc.Levels.Count == 1, "one level read back");
            return doc.Levels[0];
        }

        static GameObject Empty(Scene scene, string name, Vector3 at)
        {
            var go = new GameObject(name);
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            return go;
        }

        static TubeKitSpawn WaitingSpawn(GameObject go)
        {
            var s = go.AddComponent<TubeKitSpawn>();
            s.kind = "item";
            s.item = Steel;
            s.starts = SpawnStarts.Signal;
            return s;
        }

        static TubeKitOnSignal On(GameObject go, string signal, string action)
        {
            var s = go.AddComponent<TubeKitOnSignal>();
            s.signal = signal;
            s.action = action;
            return s;
        }

        // ------------------------------------------------------------------------------------------ J1: Spawn on a signal

        /// <summary>
        /// TubeKit On Signal's menu offers Spawn on an object whose TubeKit Spawn waits, and nowhere else. The listener is
        /// written with the word spawn on the spawn's own node, and the level reads back with no warning
        /// </summary>
        [TkTest]
        static void SpawnIsAnActionOfAWaitingSpawn()
        {
            Listing();
            try
            {
                var scene = Starter("JoinSpawn", out var level);
                var crate = Empty(scene, "Drop Spot", new Vector3(2f, 0f, 4f));
                var spawn = WaitingSpawn(crate);
                var plain = Empty(scene, "Plain", new Vector3(-2f, 0f, 4f));
                var loaded = Empty(scene, "Loaded Spawn", new Vector3(0f, 0f, 6f));
                WaitingSpawn(loaded).starts = SpawnStarts.Load;

                T.Equal(SpawnsFeature.DoSpawn, "spawn", "the word");
                T.Equal("Spawn", MotionFeature.Label(SpawnsFeature.DoSpawn), "its label in the menu");
                T.True(MotionFeature.ActionsOf(crate).Any(a => a.Key == "spawn" && a.Value == "Spawn"), "a spawn that waits can Spawn");
                T.True(MotionFeature.ActionsOf(plain).All(a => a.Key != "spawn"), "an object with no spawn cannot");
                T.True(MotionFeature.ActionsOf(loaded).All(a => a.Key != "spawn"), "a spawn that starts with the level cannot");

                // a spawn that waits with no On Signal set to Spawn never starts: the motion feature's check says so, with a fix
                var w = Issues.Expect(Check(level), IssueLevel.Warning, "a waiting spawn with nothing to start it",
                                      "Drop Spot waits for a signal, but no TubeKit On Signal on it is set to Spawn, so it never starts");
                T.Need(w.Fix != null && w.FixLabel == "Add a TubeKit On Signal", "a fix adds the On Signal");
                w.Fix();
                var added = crate.GetComponent<TubeKitOnSignal>();
                T.Need(added != null && added.action == "spawn", "the fix added a TubeKit On Signal set to Spawn");
                Object.DestroyImmediate(added);
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "Loaded Spawn waits for a signal") == null, "a spawn that starts with the level needs none");

                var zone = Empty(scene, "Button", new Vector3(0f, 1f, 2f));
                var t = zone.AddComponent<TubeKitTrigger>();
                t.when = TriggerWhen.TheLevelLoads;
                t.send = "Drop";
                On(crate, "Drop", "spawn");
                Issues.NoErrors(Check(level), "a signal that starts a spawn");
                T.True(Issues.Find(Check(level), IssueLevel.Warning, "never starts") == null, "with its On Signal, the spawn has no warning");

                var l = ExportAndRead(scene, "joinspawn");
                int node = l.Nodes.FindIndex(n => n.Name == "Drop Spot");
                T.Need(node >= 0, "the spawn's object is a node");
                var spawns = SpawnsFeature.Of(l);
                T.Need(spawns.Count == 2, "two spawns: " + spawns.Count);
                var waits = spawns.First(s => s.WaitsForSignal);
                T.Equal(node, waits.Node.Value, "the spawn names its node");
                var part = l.Parts.Get<MotionPart>();
                T.Need(part != null && part.Listeners.Count == 1, "one listener");
                T.Equal("spawn", part.Listeners[0].Do, "it does spawn");
                T.Equal(node, part.Listeners[0].Node, "on the spawn's node");

                // Spawn on an object that cannot: the motion feature's check of a listener says so
                On(plain, "Drop", "spawn");
                Issues.Expect(Check(level), IssueLevel.Error, "Spawn on an object with no spawn", "on Plain is set to Spawn, which this object cannot do");
                Object.DestroyImmediate(spawn);
            }
            finally { Done(); }
        }

        /// <summary>
        /// TubeKit On Signal's menu offers Play Particles and Stop Particles on an object with a Particle System, and not
        /// elsewhere: the particles feature's words, through the same seam as Spawn
        /// </summary>
        [TkTest]
        static void ParticleWordsAreActionsOfAParticleSystem()
        {
            var scene = Starter("JoinParticles", out var level);
            var fire = Empty(scene, "Campfire", new Vector3(0f, 0.2f, 6f));
            fire.AddComponent<ParticleSystem>();
            var plain = Empty(scene, "Plain", new Vector3(3f, 0f, 6f));
            T.Equal("Play Particles", MotionFeature.Label(ParticlesFeature.DoPlayParticles), "the label of playParticles");
            T.Equal("Stop Particles", MotionFeature.Label(ParticlesFeature.DoStopParticles), "the label of stopParticles");
            var acts = MotionFeature.ActionsOf(fire);
            T.True(acts.Any(a => a.Key == "playParticles") && acts.Any(a => a.Key == "stopParticles"), "a Particle System can play and stop");
            T.True(MotionFeature.ActionsOf(plain).All(a => a.Key != "playParticles" && a.Key != "stopParticles"), "an object without one cannot");
            On(plain, "Light", "playParticles");
            Issues.Expect(Check(level), IssueLevel.Error, "Play Particles on an object with none", "on Plain is set to Play Particles, which this object cannot do");
        }

        // ------------------------------------------------------------------------------------------ J2: what moves

        static AnimationCurve Line(float t0, float v0, float t1, float v1)
        {
            float s = (v1 - v0) / (t1 - t0);
            return new AnimationCurve(new Keyframe(t0, v0, s, s), new Keyframe(t1, v1, s, s));
        }

        /// <summary>an Animator that plays a clip of one curve on the object, as the Animation window makes it</summary>
        static void Animate(GameObject go, string clipName, System.Type type, string prop, AnimationCurve curve)
        {
            var clip = new AnimationClip { name = clipName };
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", type, prop), curve);
            AssetDatabase.CreateAsset(clip, Ctx.AssetDir + "/" + clipName + ".anim");
            var ac = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPathWithClip(Ctx.AssetDir + "/" + clipName + ".controller", clip);
            var a = go.AddComponent<Animator>();
            a.runtimeAnimatorController = ac;
            a.applyRootMotion = false;
            go.AddComponent<TubeKitMotion>();
            ExportCache.Bump();
        }

        static GameObject Slab(Scene scene, string name, Vector3 at)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = at;
            go.transform.localScale = new Vector3(4f, 0.2f, 4f);
            return go;
        }

        /// <summary>
        /// The lighting feature, the decals, and the navigation overlay ask the motion feature what moves
        /// (MotionFeature.Moves), and keep their own reading of an Animator or an Animation: a platform a clip slides is
        /// left out of where enemies walk and named as moving, a still platform beside it is not, and a TubeKit Motion
        /// whose clip only dims a light is no longer taken for a mover by its name
        /// </summary>
        [TkTest]
        static void MovingPartsAreAskedOfTheMotionFeature()
        {
            var scene = Starter("JoinMoves", out var level);
            var moving = Slab(scene, "Moving Platform", new Vector3(-4f, 3f, 8f));
            var still = Slab(scene, "Still Platform", new Vector3(4f, 3f, 8f));
            var onMoving = Empty(scene, "Crate On It", new Vector3(-4f, 3.3f, 8f));
            onMoving.transform.SetParent(moving.transform, true);
            Vector3 movingTop = new Vector3(-4f, 3.1f, 8f), stillTop = new Vector3(4f, 3.1f, 8f);

            NavOverlay.Forget();
            Physics.SyncTransforms();
            var before = NavOverlay.Of(scene);
            T.True(before.Walkable(movingTop), "before it moves, enemies walk on the first platform");
            T.True(before.Walkable(stillTop), "and on the second");

            Animate(moving, "JoinSlide", typeof(Transform), "m_LocalPosition.x", Line(0f, -4f, 2f, -8f));
            T.True(MotionFeature.Moves(moving) && MotionFeature.Moves(onMoving), "the motion feature says the platform and what is under it move");
            T.False(MotionFeature.Moves(still), "and not the still one");
            NavOverlay.Forget();
            var after = NavOverlay.Of(scene);
            T.False(after.Walkable(movingTop), "the moving platform is left out of where enemies walk, as the game leaves it out");
            T.True(after.Walkable(stillTop), "the still platform stays in");

            var c = LightingFeature.OtherFeatureSaysMoves(onMoving);
            T.True(c is TubeKitMotion && c.gameObject == moving, "the lighting feature names the platform's TubeKit Motion as the mover");
            T.True(LightingFeature.OtherFeatureSaysMoves(still) == null, "the lighting feature finds nothing moving the still platform");
            T.True(SurfaceDecals.Mover(onMoving.transform) == moving, "the decals find the moving platform above");
            T.True(SurfaceDecals.Mover(still.transform) == null, "and nothing above the still one");

            // a clip that only dims a light: nothing moves, though the object has a TubeKit Motion and an Animator
            var lamp = Empty(scene, "Dimming Lamp", new Vector3(0f, 3f, 0f));
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Point;
            Animate(lamp, "JoinDim", typeof(Light), "m_Intensity", Line(0f, 1f, 1f, 0f));
            T.False(MotionFeature.Moves(lamp), "a clip that dims a light moves nothing");
            T.True(LightingFeature.OtherFeatureSaysMoves(lamp) == null, "the lighting feature asks the motion feature, not a component's name");
            // a TubeKit Motion with no clip at all: the decals no longer take it for a mover by its name
            var bare = Empty(scene, "Bare Motion", new Vector3(0f, 0f, 12f));
            bare.AddComponent<TubeKitMotion>();
            T.True(SurfaceDecals.Mover(bare.transform) == null, "a TubeKit Motion with nothing to play does not move");
            NavOverlay.Forget();
        }

        // ------------------------------------------------------------------------------------------ J3: terrain lightmaps

        static Texture2D FakeLightmap(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBAHalf, false, true) { name = "Fake terrain lightmap" };
            var a = new ushort[n * n * 4];
            for (int i = 0; i < n * n; i++)
            {
                a[i * 4] = Mathf.FloatToHalf(0.6f);
                a[i * 4 + 1] = Mathf.FloatToHalf(0.5f + 0.4f * (i % n) / n);
                a[i * 4 + 2] = Mathf.FloatToHalf(0.3f);
                a[i * 4 + 3] = Mathf.FloatToHalf(1f);
            }
            t.SetPixelData(a, 0);
            t.Apply(false, false);
            return t;
        }

        /// <summary>
        /// A baked terrain made up in the editor (a half float lightmap set on the scene and the terrain's place in it):
        /// every chunk node takes the terrain's lightmap index and scale and offset, its mesh has the second UVs that run
        /// 0 to 1 over the whole terrain, the lightmap is written, and the terrain's own node and its collider nodes have
        /// no place in a lightmap
        /// </summary>
        [TkTest]
        static void TerrainChunksTakeTheTerrainsLightmap()
        {
            var scene = Starter("JoinTerrainBake", out var level);
            foreach (var name in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
            {
                var g = LevelFixtures.In(scene, name);
                if (g != null) Object.DestroyImmediate(g);
            }
            level.defaultSurface = "Concrete_Solid";
            SceneManager.SetActiveScene(scene);
            string folder = Ctx.AssetDir + "/JoinTerrain";
            var grass = LevelFixtures.Layer(folder, "Grass", Color.green, new Color(0.2f, 0.6f, 0.2f), 2f);
            var t = LevelFixtures.MakeTerrain(scene, folder, "Ground", new Vector3(-32f, 0f, -32f), new Vector3(64f, 10f, 64f), 129, (x, z) => 1f, grass);
            var start = LevelFixtures.In(scene, "Player Start");
            if (start != null) start.transform.position = new Vector3(0f, 1f, 0f);
            var map = FakeLightmap(64);
            try
            {
                LightmapSettings.lightmaps = new[] { new LightmapData { lightmapColor = map } };
                LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
                t.lightmapIndex = 0;
                t.lightmapScaleOffset = new Vector4(0.5f, 0.5f, 0.25f, 0.125f);
                var e = LevelFixtures.Export(scene, Ctx.Disk("jointerrain"));
                Issues.NoErrors(e.Result.Issues, "the export of a baked terrain");
                T.Need(e.Level != null, "the level was written and read back: " + Issues.Text(e.Result.Issues));
                var chunks = e.Nodes(n => n.Name.StartsWith("Ground Chunk ") && n.Mesh.HasValue);
                T.Equal(4, chunks.Count, "2 x 2 chunks");
                foreach (var c in chunks)
                {
                    var lm = c.Parts.Get<LvlNodeLightmap>();
                    T.Need(lm != null, c.Name + " has its place in the lightmap");
                    T.Equal(0, lm.Index, c.Name + " is in lightmap 0");
                    T.Near(new[] { 0.5f, 0.5f, 0.25f, 0.125f }, lm.ScaleOffset, 1e-6f, c.Name + " has the terrain's scale and offset");
                    var mesh = e.Mesh(c.Mesh);
                    T.Need(mesh != null, c.Name + "'s mesh reads back");
                    var uv1 = new List<Vector2>();
                    mesh.GetUVs(1, uv1);
                    T.Need(uv1.Count == mesh.vertexCount, c.Name + " has second UVs");
                    T.True(uv1.All(u => u.x >= -1e-5f && u.x <= 1.00001f && u.y >= -1e-5f && u.y <= 1.00001f), c.Name + "'s second UVs lie within the terrain's 0 to 1");
                    Object.DestroyImmediate(mesh);
                }
                var all = chunks.SelectMany(c => { var m = e.Mesh(c.Mesh); var u = new List<Vector2>(); m.GetUVs(1, u); Object.DestroyImmediate(m); return u; }).ToList();
                T.True(all.Min(u => u.x) < 0.01f && all.Max(u => u.x) > 0.99f && all.Min(u => u.y) < 0.01f && all.Max(u => u.y) > 0.99f, "together the chunks' second UVs run 0 to 1 over the whole terrain");
                T.True(e.Node("Ground").Parts.Get<LvlNodeLightmap>() == null, "the terrain's own node has no lightmap");
                T.True(e.Nodes(n => n.Name.StartsWith("Ground Chunk ") && !n.Mesh.HasValue).All(n => n.Parts.Get<LvlNodeLightmap>() == null), "nor its collider nodes");
                T.Need(LightingFeature.Of(e.Level).Lightmaps.Count == 1, "the lightmap is written");

                // a terrain Unity did not lightmap: its chunks have none
                t.lightmapIndex = -1;
                var plain = LevelFixtures.Export(scene, Ctx.Disk("jointerrainplain"));
                T.Need(plain.Level != null, "the unbaked terrain exports");
                T.True(plain.Nodes(n => n.Name.StartsWith("Ground Chunk ")).All(n => n.Parts.Get<LvlNodeLightmap>() == null), "a terrain with no lightmap gives its chunks none");
            }
            finally
            {
                LightmapSettings.lightmaps = new LightmapData[0];
                LightmapSettings.lightmapsMode = LightmapsMode.NonDirectional;
                Object.DestroyImmediate(map);
            }
        }
    }
}
