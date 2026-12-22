// TubeKit's Levels test mod: a BepInEx plugin that depends on TubeKit and adds sandbox levels through mod.Levels only.
//
// - "TubeKit Test Floor": listed at start. Its Build routine makes a floor, a light, and a few objects, tracks the
//   assets it makes, changes the scene's lighting, and sets the spawn point. Its picture is drawn in code.
// - "TubeKit Test Slow": takes several seconds to prepare. A placeholder tile shows in the Hub's sandbox panel
//   meanwhile, then the level takes its place in the same frame. Its picture is a PNG file it writes, and its grid shows
//   its Description (GridDescription null).
// - "TubeKit Test Fails": only when a self-test runs. Its Build routine throws, so the player must land in the Hub.
// - "Test Shape Yard": a level made in the Unity editor, from package\levels.json beside the DLL (make_package.py),
//   added with mod.Levels.AddPackage. Its suite is in SelfTestLevelsPackage.cs.
//
// The self-test suites are in SelfTestLevels.cs. Build and install with build_mod.py next to this file.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    [BepInPlugin(Guid, "TubeKit Levels Test", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "0.1.0")]
    public partial class LevelsTestMod : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.levels";
        public const string FloorName = "TubeKit test floor";
        public const string TileText = "TubeKit level test preparing,\nplease wait...";
        public const float PrepareSeconds = 8f;
        public const int EnvironmentLayer = 3;
        internal Shader ShaderUsed;
        internal static readonly Color TestAmbient = new Color(0.9f, 0.2f, 0.7f, 1f);

        internal TubeMod Mod;
        internal LevelHandle Floor, Slow, Fails;
        internal Sprite FloorPicture;
        internal PreparingTile Tile;
        internal bool Preparing, Prepared;

        // what the self-test reads
        internal int FloorBuilds, FloorBuilt, FloorUnloaded, SlowBuilt, FailsUnloaded;
        internal Camera HeadCamera;
        internal readonly List<UnityEngine.Object> FloorAssets = new List<UnityEngine.Object>();
        internal LightingSnapshot HostLighting;
        internal bool? LightingBackAtLeave;
        internal string LightingDifference = "";
        internal bool? TileGoneSameFrame, SlowItemSameFrame;
        internal IReadOnlyList<string> Stripped = new string[0], UnknownRoots = new string[0];

        void Awake()
        {
            Mod = TubeMod.Register(this);
            FloorPicture = MakePicture(256, 128, new Color(0.15f, 0.45f, 0.8f), new Color(0.95f, 0.8f, 0.2f), "TubeKit test floor picture");
            Floor = Mod.Levels.Add(new LevelDefinition
            {
                Id = "TestFloor",
                Name = "TubeKit Test Floor",
                Description = "A gray floor, a light, and three boxes, built by TubeKit's level test.",
                Thumbnail = FloorPicture,
                Build = BuildFloor,
                OnLeaving = h => Mod.Log.Info("self-test mod: leaving " + h.Definition.Name),
                Sound = new LevelSound { Tail = "OutsideOpen" },
                DrawDistance = 500f,
            });
            Floor.Built += h => FloorBuilt++;
            Floor.Unloaded += h => FloorUnloaded++;
            TubeGame.SceneLeaving += OnSceneLeaving;
            if (Mod.SelfTest.Requested)
            {
                Fails = Mod.Levels.Add(new LevelDefinition
                {
                    Id = "TestFails",
                    Name = "TubeKit Test Fails",
                    Description = "Its build throws on purpose. The player must land in the Hub.",
                    Build = BuildFails,
                });
                Fails.Unloaded += h => FailsUnloaded++;
            }
            else
                TubeGame.SceneLoaded += PrepareAfterFirstHub;
            AddSuites();
            AddPackageLevel();
            Mod.Log.Info("TubeKit Levels Test is on.");
        }

        // ------------------------------------------------------------------------------------------------ the floor

        IEnumerator BuildFloor(LevelBuildContext ctx)
        {
            FloorBuilds++;
            HeadCamera = ctx.HeadCamera;
            Stripped = ctx.Stripped;
            UnknownRoots = ctx.UnknownRoots;
            FloorAssets.Clear();
            // the lighting as the host scene has it, before this level changes it
            HostLighting = LightingSnapshot.Take();
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = FloorName;
            floor.transform.SetParent(ctx.Root, false);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);
            // the player stands only on layers it collides with: the game's Environment layer, as its own floors
            floor.layer = EnvironmentLayer;
            // Unity's built-in shaders draw pink here, and Shader.Find finds none of the game's: ask TubeKit for the
            // game's own lit shader, else the shader the VendO draws with
            ShaderUsed = Mod.Bundles.GameShader("Shader Graphs/Footlong Standard");
            if (ShaderUsed == null) ShaderUsed = Mod.Bundles.ShaderOf(GameObject.Find("Functional Items"));
            if (ShaderUsed == null)
            {
                ctx.Fail("making the materials", "neither the game's lit shader nor the VendO's shader was found");
                yield break;
            }
            var tex = ctx.Track(MakeTexture(64, 64, new Color(0.45f, 0.45f, 0.45f), new Color(0.6f, 0.6f, 0.6f), "TubeKit test floor texture"));
            var mat = ctx.Track(new Material(ShaderUsed) { name = "TubeKit test floor material" });
            Paint(mat, new Color(0.7f, 0.7f, 0.7f), tex);
            var boxMat = ctx.Track(new Material(ShaderUsed) { name = "TubeKit test box material" });
            Paint(boxMat, new Color(0.8f, 0.3f, 0.2f), null);
            FloorAssets.Add(tex);
            FloorAssets.Add(mat);
            FloorAssets.Add(boxMat);
            floor.GetComponent<Renderer>().sharedMaterial = mat;
            ctx.SetSpawn(new Vector3(0f, 0f, -4f), Quaternion.identity);
            yield return null;

            // a mesh made in code, tracked
            var mesh = ctx.Track(MakeWedge());
            FloorAssets.Add(mesh);
            for (int i = 0; i < 3; i++)
            {
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.name = "TubeKit test box " + i;
                box.transform.SetParent(ctx.Root, false);
                box.transform.position = new Vector3(-2f + 2f * i, 0.5f, 3f);
                box.layer = EnvironmentLayer;
                box.GetComponent<Renderer>().sharedMaterial = boxMat;
                if (ctx.TimeUp) yield return null;
            }
            var wedge = new GameObject("TubeKit test wedge", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
            wedge.transform.SetParent(ctx.Root, false);
            wedge.transform.position = new Vector3(0f, 0f, 6f);
            wedge.layer = EnvironmentLayer;
            wedge.GetComponent<MeshFilter>().sharedMesh = mesh;
            wedge.GetComponent<MeshRenderer>().sharedMaterial = boxMat;
            wedge.GetComponent<MeshCollider>().sharedMesh = mesh;
            yield return null;

            var sun = new GameObject("TubeKit test sun").AddComponent<Light>();
            sun.transform.SetParent(ctx.Root, false);
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, 30f, 0f);
            RenderSettings.sun = sun;
            // global lighting the level changes: TubeKit puts it back when the player leaves
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = TestAmbient;
            RenderSettings.fog = true;
            RenderSettings.fogColor = TestAmbient;
            RenderSettings.fogDensity = 0.001f;
            yield return Pause(0.2f);   // a nested routine runs as a step of this one
        }

        static IEnumerator Pause(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        void OnSceneLeaving(SceneInfo info)
        {
            // TubeKit's own handler ran first: OnLeaving, the level's part off, and the lighting as LevelTeardown says
            // (put back only with -tubekit-levels-restore=leave, or -tubekit-levels-teardown=today). The suite logs it
            if (Floor == null || !Floor.IsCurrent || HostLighting == null) return;
            LightingBackAtLeave = HostLighting.Matches(LightingSnapshot.Take(), out LightingDifference);
        }

        // ------------------------------------------------------------------------------------------------ the slow one

        void PrepareAfterFirstHub(SceneInfo info)
        {
            if (!info.IsHub) return;
            TubeGame.SceneLoaded -= PrepareAfterFirstHub;
            StartPreparing();
        }

        /// <summary>shows the placeholder tile, prepares for a few seconds, then adds the level in its place</summary>
        internal void StartPreparing()
        {
            if (Preparing || Prepared) return;
            Preparing = true;
            Tile = Mod.Levels.ShowPreparingTile(TileText);
            Mod.Run(Prepare(), "preparing the slow test level");
        }

        IEnumerator Prepare()
        {
            float until = Time.realtimeSinceStartup + PrepareSeconds;
            while (Time.realtimeSinceStartup < until) yield return null;
            // the picture is a file the mod writes, as a converted level's would be
            var tex = MakeTexture(200, 100, new Color(0.1f, 0.6f, 0.3f), new Color(0.9f, 0.9f, 0.9f), "TubeKit test slow picture");
            string file = Path.Combine(Mod.Paths.EnsureCacheFolder(), "levels_test_slow.png");
            File.WriteAllBytes(file, tex.EncodeToPNG());
            Destroy(tex);
            // the tile goes and the level takes its place in the same frame
            Tile.Remove();
            Slow = Mod.Levels.Add(new LevelDefinition
            {
                Id = "TestSlow",
                Name = "TubeKit Test Slow",
                Description = "Prepared in the background",
                GridDescription = null,
                ThumbnailFile = file,
                Build = BuildSlow,
            });
            TileGoneSameFrame = Probe.CountActive(Probe.TileName) == 0;
            SlowItemSameFrame = Probe.GridItem(Slow.ContentId) != null;
            Slow.Built += h => SlowBuilt++;
            Preparing = false;
            Prepared = true;
            Mod.Log.Info($"self-test mod: the slow level is ready ({Slow.Status})");
        }

        IEnumerator BuildSlow(LevelBuildContext ctx)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "TubeKit test slow floor";
            floor.transform.SetParent(ctx.Root, false);
            floor.transform.localScale = new Vector3(3f, 1f, 3f);
            floor.layer = EnvironmentLayer;
            ctx.SetSpawn(Vector3.zero, Quaternion.identity);
            yield return null;
        }

        // ------------------------------------------------------------------------------------------------ the failing one

        IEnumerator BuildFails(LevelBuildContext ctx)
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "TubeKit test fails floor";
            floor.transform.SetParent(ctx.Root, false);
            yield return null;
            throw new InvalidOperationException("the test failure");
        }

        // ------------------------------------------------------------------------------------------------ helpers

        static void Paint(Material m, Color c, Texture t)
        {
            foreach (var p in new[] { "_BaseColor", "_Color" })
                if (m.HasProperty(p)) m.SetColor(p, c);
            if (t == null) return;
            foreach (var p in new[] { "_BaseMap", "_MainTex" })
                if (m.HasProperty(p)) m.SetTexture(p, t);
        }

        static Texture2D MakeTexture(int w, int h, Color a, Color b, string name)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = name };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = ((x / 8 + y / 8) % 2 == 0) ? a : Color.Lerp(a, b, (float)x / w);
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return tex;
        }

        static Sprite MakePicture(int w, int h, Color a, Color b, string name)
        {
            var tex = MakeTexture(w, h, a, b, name);
            tex.hideFlags = HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = name;
            s.hideFlags = HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        static Mesh MakeWedge()
        {
            var m = new Mesh { name = "TubeKit test wedge" };
            m.vertices = new[]
            {
                new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(1, 0, 2), new Vector3(-1, 0, 2),
                new Vector3(-1, 1, 2), new Vector3(1, 1, 2),
            };
            m.triangles = new[] { 0, 4, 3, 0, 1, 5, 0, 5, 4, 1, 2, 5, 2, 3, 4, 2, 4, 5, 0, 3, 2, 0, 2, 1 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>the global lighting, to compare before and after a level</summary>
    internal sealed class LightingSnapshot
    {
        UnityEngine.Rendering.AmbientMode mode;
        Color ambient, fogColor;
        bool fog;
        Material skybox;
        Light sun;
        string skyboxName, sunName;

        static string Name(UnityEngine.Object o)
        {
            if (ReferenceEquals(o, null)) return "none";
            if (o == null) return "a destroyed object";
            var l = o as Light;
            return l != null ? $"{l.name} #{l.GetInstanceID()} ({(l.isActiveAndEnabled ? "on" : "off")}, scene {l.gameObject.scene.name})" : $"{o.name} #{o.GetInstanceID()}";
        }

        internal static LightingSnapshot Take() => new LightingSnapshot
        {
            mode = RenderSettings.ambientMode,
            ambient = RenderSettings.ambientLight,
            fog = RenderSettings.fog,
            fogColor = RenderSettings.fogColor,
            skybox = RenderSettings.skybox,
            sun = RenderSettings.sun,
            skyboxName = RenderSettings.skybox != null ? RenderSettings.skybox.name : "none",
            sunName = RenderSettings.sun != null ? RenderSettings.sun.name : "none",
        };

        /// <summary>
        /// the same values, with the skybox and the sun compared by name: a scene loaded again (the Hub after a level)
        /// has new objects of the same names
        /// </summary>
        internal bool SameValues(LightingSnapshot now, out string difference)
        {
            var d = new List<string>();
            if (mode != now.mode) d.Add($"ambient mode {mode} -> {now.mode}");
            if (ambient != now.ambient) d.Add($"ambient {ambient} -> {now.ambient}");
            if (fog != now.fog) d.Add($"fog {fog} -> {now.fog}");
            if (fogColor != now.fogColor) d.Add($"fog color {fogColor} -> {now.fogColor}");
            if (skyboxName != now.skyboxName) d.Add($"skybox {skyboxName} -> {now.skyboxName}");
            if (sunName != now.sunName) d.Add($"sun {sunName} -> {now.sunName}");
            difference = d.Count == 0 ? $"as before the level (ambient {now.mode} {now.ambient}, skybox {now.skyboxName}, sun {now.sunName})" : string.Join(", ", d.ToArray());
            return d.Count == 0;
        }

        internal bool Matches(LightingSnapshot now, out string difference)
        {
            var d = new List<string>();
            if (mode != now.mode) d.Add($"ambient mode {mode} -> {now.mode}");
            if (ambient != now.ambient) d.Add($"ambient {ambient} -> {now.ambient}");
            if (fog != now.fog) d.Add($"fog {fog} -> {now.fog}");
            if (fogColor != now.fogColor) d.Add($"fog color {fogColor} -> {now.fogColor}");
            if (skybox != now.skybox) d.Add($"skybox {Name(skybox)} -> {Name(now.skybox)}");
            if (sun != now.sun) d.Add($"sun {Name(sun)} -> {Name(now.sun)}");
            difference = d.Count == 0 ? "as before the build" : string.Join(", ", d.ToArray());
            return d.Count == 0;
        }
    }

    /// <summary>looks at the Hub's sandbox panel through Unity only, by the names TubeKit gives its objects</summary>
    internal static class Probe
    {
        public const string TileName = "TubeKit preparing tile";
        public const string GridItemPrefix = "TubeKit level: ";

        internal static List<GameObject> Named(string name)
        {
            var list = new List<GameObject>();
            foreach (var go in Resources.FindObjectsOfTypeAll<GameObject>())
                if (go != null && go.scene.IsValid() && go.name == name) list.Add(go);
            return list;
        }

        internal static int CountActive(string name)
        {
            int n = 0;
            foreach (var go in Named(name))
                if (go.activeInHierarchy) n++;
            return n;
        }

        internal static GameObject GridItem(string contentId)
        {
            foreach (var go in Named(GridItemPrefix + contentId))
                if (go.activeSelf) return go;
            return null;
        }

        internal static List<string> Texts(GameObject go)
        {
            var list = new List<string>();
            if (go == null) return list;
            foreach (var t in go.GetComponentsInChildren<TMPro.TMP_Text>(true))
                if (t != null) list.Add(t.text ?? "");
            return list;
        }

        internal static Sprite Picture(GameObject go)
        {
            if (go == null) return null;
            foreach (var img in go.GetComponentsInChildren<UnityEngine.UI.Image>(true))
                if (img != null && img.sprite != null && img.sprite.texture != null && img.sprite.texture.width >= 64) return img.sprite;
            return null;
        }
    }
}
