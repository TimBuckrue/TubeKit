// Terrains made in code for the terrain tests and the in-game suite levels-terrain: TerrainData with SetHeights,
// SetAlphamaps, and SetHoles, terrain layers with textures made here, all saved as assets so a saved scene keeps them.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    public static partial class LevelFixtures
    {
        /// <summary>a checkered texture of two colors, saved as a PNG asset in folder</summary>
        internal static Texture2D CheckerTexture(string folder, string name, Color a, Color b, int size = 64, int cells = 8)
        {
            Files.EnsureAssetFolder(folder);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    tex.SetPixel(x, y, ((x * cells / size) + (y * cells / size)) % 2 == 0 ? a : b);
            tex.Apply();
            string path = folder + "/" + name + ".png";
            File.WriteAllBytes(Files.Full(path), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// a soft natural-looking texture: smooth value noise of two octaves between two colors, tiling, with a fine grain,
        /// saved as a PNG asset in folder. For the docs pictures, where a checker would read as a test pattern
        /// </summary>
        internal static Texture2D NoiseTexture(string folder, string name, Color a, Color b, int seed, int size = 256)
        {
            Files.EnsureAssetFolder(folder);
            float Hash(int x, int y, int cells)
            {
                x = ((x % cells) + cells) % cells;
                y = ((y % cells) + cells) % cells;
                unchecked
                {
                    uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                    h = (h ^ (h >> 13)) * 1274126177u;
                    return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
                }
            }
            float Noise(float u, float v, int cells)
            {
                float x = u * cells, y = v * cells;
                int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
                float tx = x - x0, ty = y - y0;
                tx = tx * tx * (3f - 2f * tx);
                ty = ty * ty * (3f - 2f * ty);
                return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, cells), Hash(x0 + 1, y0, cells), tx), Mathf.Lerp(Hash(x0, y0 + 1, cells), Hash(x0 + 1, y0 + 1, cells), tx), ty);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size, v = (float)y / size;
                    float n = 0.6f * Noise(u, v, 6) + 0.3f * Noise(u, v, 24) + 0.1f * Hash(x, y, size);
                    tex.SetPixel(x, y, Color.Lerp(a, b, Mathf.Clamp01(n)));
                }
            tex.Apply();
            string path = folder + "/" + name + ".png";
            File.WriteAllBytes(Files.Full(path), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>a terrain layer of a texture made already, its tile size in meters, saved in folder</summary>
        internal static TerrainLayer LayerOf(string folder, string name, Texture2D tex, float tile)
        {
            var l = new TerrainLayer { name = name, diffuseTexture = tex, tileSize = new Vector2(tile, tile) };
            AssetDatabase.CreateAsset(l, folder + "/" + name + ".terrainlayer");
            return l;
        }

        /// <summary>paints a layer alone wherever a rule of the world's x and z says so</summary>
        internal static void PaintWhere(Terrain t, int layer, Func<float, float, bool> where)
        {
            var d = t.terrainData;
            int w = d.alphamapWidth, hgt = d.alphamapHeight, n = d.alphamapLayers;
            var a = d.GetAlphamaps(0, 0, w, hgt);
            var p = t.GetPosition();
            for (int z = 0; z < hgt; z++)
                for (int x = 0; x < w; x++)
                {
                    float wx = p.x + (x + 0.5f) * d.size.x / w, wz = p.z + (z + 0.5f) * d.size.z / hgt;
                    if (!where(wx, wz)) continue;
                    for (int l = 0; l < n; l++) a[z, x, l] = l == layer ? 1f : 0f;
                }
            d.SetAlphamaps(0, 0, a);
        }

        /// <summary>a terrain layer with a texture of its own, its tile size in meters, saved in folder</summary>
        internal static TerrainLayer Layer(string folder, string name, Color a, Color b, float tile)
        {
            var l = new TerrainLayer { name = name, diffuseTexture = CheckerTexture(folder, name + " Color", a, b), tileSize = new Vector2(tile, tile) };
            AssetDatabase.CreateAsset(l, folder + "/" + name + ".terrainlayer");
            return l;
        }

        /// <summary>
        /// A terrain in scene with its corner at pos, size, and res samples on a side, its heights from a function of
        /// the world's x and z (in meters, the world's y), its layers (the first painted everywhere), its Terrain
        /// Collider, its TerrainData saved in folder
        /// </summary>
        internal static Terrain MakeTerrain(Scene scene, string folder, string name, Vector3 pos, Vector3 size, int res, Func<float, float, float> worldHeight, params TerrainLayer[] layers)
        {
            Files.EnsureAssetFolder(folder);
            var d = new TerrainData { name = name + " Data" };
            d.heightmapResolution = res;
            d.size = size;
            var h = new float[res, res];
            for (int j = 0; j < res; j++)
                for (int i = 0; i < res; i++)
                {
                    float wx = pos.x + (float)((double)i * size.x / (res - 1)), wz = pos.z + (float)((double)j * size.z / (res - 1));
                    h[j, i] = Mathf.Clamp01((worldHeight(wx, wz) - pos.y) / size.y);
                }
            d.SetHeights(0, 0, h);
            if (layers != null && layers.Length > 0)
            {
                d.terrainLayers = layers;
                d.alphamapResolution = Mathf.Max(16, Mathf.NextPowerOfTwo((int)size.x));
                var a = new float[d.alphamapHeight, d.alphamapWidth, layers.Length];
                for (int z = 0; z < d.alphamapHeight; z++)
                    for (int x = 0; x < d.alphamapWidth; x++)
                        a[z, x, 0] = 1f;
                d.SetAlphamaps(0, 0, a);
            }
            AssetDatabase.CreateAsset(d, AssetDatabase.GenerateUniqueAssetPath(folder + "/" + Files.Safe(name) + ".asset"));
            var go = Terrain.CreateTerrainGameObject(d);
            go.name = name;
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.position = pos;
            return go.GetComponent<Terrain>();
        }

        /// <summary>paints a layer alone over a box of the world's x and z</summary>
        internal static void Paint(Terrain t, int layer, float x0, float x1, float z0, float z1)
        {
            var d = t.terrainData;
            int w = d.alphamapWidth, hgt = d.alphamapHeight, n = d.alphamapLayers;
            var a = d.GetAlphamaps(0, 0, w, hgt);
            var p = t.GetPosition();
            for (int z = 0; z < hgt; z++)
                for (int x = 0; x < w; x++)
                {
                    float wx = p.x + (x + 0.5f) * d.size.x / w, wz = p.z + (z + 0.5f) * d.size.z / hgt;
                    if (wx < x0 || wx > x1 || wz < z0 || wz > z1) continue;
                    for (int l = 0; l < n; l++) a[z, x, l] = l == layer ? 1f : 0f;
                }
            d.SetAlphamaps(0, 0, a);
        }

        /// <summary>cuts a hole over a box of the world's x and z (each hole cell whose middle is inside)</summary>
        internal static void Hole(Terrain t, float x0, float x1, float z0, float z1)
        {
            var d = t.terrainData;
            int r = d.holesResolution;
            var s = d.GetHoles(0, 0, r, r);
            var p = t.GetPosition();
            for (int z = 0; z < r; z++)
                for (int x = 0; x < r; x++)
                {
                    float wx = p.x + (x + 0.5f) * d.size.x / r, wz = p.z + (z + 0.5f) * d.size.z / r;
                    if (wx > x0 && wx < x1 && wz > z0 && wz < z1) s[z, x] = false;
                }
            d.SetHoles(0, 0, s);
        }

        // ------------------------------------------------------------------------------------------ the docs' game pictures
        /// <summary>
        /// The docs level Yard in the state "terrain" of level-terrain.md (PageLevelTerrain.cs), exported for the docs shot
        /// suite docs-levels-terrain into tests\docs\shotmod\items\yard_terrain (or -tkPackage). Run it after a change to
        /// the docs terrain, then retake the game pictures of level-terrain.md.
        /// </summary>
        public static void DocsTerrainLevel() => DocsTerrain("yard_terrain", "terrain");

        /// <summary>the same with Tint From Layers on (the state "terrain-tint"), into tests\docs\shotmod\items\yard_terrain_tint, for docs-levels-terrain-tint</summary>
        public static void DocsTerrainTintLevel() => DocsTerrain("yard_terrain_tint", "terrain-tint");

        static void DocsTerrain(string name, string state)
        {
            RunFixtureAt(() =>
            {
                string given = Cli.Get("-tkPackage");
                if (!string.IsNullOrEmpty(given)) return Path.GetFullPath(given);
                return Path.Combine(Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..")), "tests", "docs", "shotmod", "items", name);
            }, "docs_" + name + ".txt", (folder, log) =>
            {
                string path = FixtureFolder + "/DocsTerrain/Level.unity";
                Files.EnsureAssetFolder(FixtureFolder + "/DocsTerrain");
                AssetDatabase.DeleteAsset(FixtureFolder + "/DocsTerrain");
                Files.EnsureAssetFolder(FixtureFolder + "/DocsTerrain");
                return PageLevel.Make(path, state);
            });
        }

        // ------------------------------------------------------------------------------------------ the tint's level
        /// <summary>the tint level's three flat colors: the first layer Pale, then Moss and Soil (SelfTestLevelTint.cs has the same)</summary>
        internal static readonly Color TintPale = new Color(0.62f, 0.6f, 0.55f), TintMoss = new Color(0.25f, 0.55f, 0.2f), TintSoil = new Color(0.45f, 0.3f, 0.18f);
        /// <summary>a fourth layer lighter than Pale in every color: Tint From Layers can only darken, so it adds nothing</summary>
        internal static readonly Color TintChalk = new Color(0.86f, 0.84f, 0.78f);

        /// <summary>
        /// The level "Test Tint" (id TestTint) for the suite levels-tint: two flat terrains 32 x 32 m with 65 samples a side
        /// and the same four layers (Pale first, Moss, Soil, Chalk, each a texture of one color), painted alike: Moss over
        /// local x 4 to 12, Soil over local x 20 to 28, Chalk over local x 13 to 19 and z 24 to 32, Pale elsewhere. Chalk is
        /// lighter than Pale, so the export warns about it, and the suite checks that it adds nothing. Tinted at (-34, 0, 4) with Tint From Layers on, Plain at
        /// (2, 0, 4) without. The start at (18, 0, 10) and the VendO place at (30, 0, 32), both on Plain.
        /// </summary>
        public static void TintLevel()
        {
            RunFixture("tint", "levels_tint.txt", (folder, log) =>
            {
                var scene = FixtureScene("TestTint", "Test Tint", out var level);
                level.description = "Two terrains painted alike, one tinted from its layers, for TubeKit's level test.";
                level.defaultSurface = "Concrete_Solid";
                foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
                {
                    var g = In(scene, n);
                    if (g != null) UnityEngine.Object.DestroyImmediate(g);
                }
                string assets = FixtureFolder + "/TestTint Assets";
                AssetDatabase.DeleteAsset(assets);
                var pale = Layer(assets, "Pale", TintPale, TintPale, 2f);
                var moss = Layer(assets, "Moss", TintMoss, TintMoss, 2f);
                var soil = Layer(assets, "Soil", TintSoil, TintSoil, 2f);
                var chalk = Layer(assets, "Chalk", TintChalk, TintChalk, 2f);
                var size = new Vector3(32f, 10f, 32f);
                foreach (var (name, x, tint) in new[] { ("Tinted", -34f, true), ("Plain", 2f, false) })
                {
                    var t = MakeTerrain(scene, assets, name, new Vector3(x, 0f, 4f), size, 65, (wx, wz) => 0f, pale, moss, soil, chalk);
                    Paint(t, 1, x + 4f, x + 12f, 4f, 36f);
                    Paint(t, 2, x + 20f, x + 28f, 4f, 36f);
                    Paint(t, 3, x + 13f, x + 19f, 28f, 36f);
                    t.gameObject.AddComponent<TubeKitTerrain>().tintFromLayers = tint;
                }
                var start = In(scene, "Player Start");
                if (start != null) start.transform.position = new Vector3(18f, 0f, 10f);
                var place = In(scene, "VendO Place");
                if (place != null) place.transform.SetPositionAndRotation(new Vector3(30f, 0f, 32f), Quaternion.LookRotation(new Vector3(-12f, 0f, -22f)));
                EditorSceneManager.MarkSceneDirty(scene);
                return scene;
            });
        }

        // ------------------------------------------------------------------------------------------ the in-game suite's level
        /// <summary>the ground's height in the world of the level "Test Terrain" (SelfTestLevelTerrain.cs has the same)</summary>
        internal static float TerrainHeight(float x, float z) => 0.6f * Mathf.Sin(x * 0.12f) * Mathf.Cos(z * 0.09f) + 0.015f * x;

        /// <summary>
        /// The level "Test Terrain" (id TestTerrain) for the suite levels-terrain: two neighbor terrains, Ground West at
        /// (-64, -2, -20) and Ground East at (0, -2, -20), each 64 x 10 x 64 m with 129 samples on a side (2 x 2 chunks
        /// of 32 m at Mesh Detail Full), heights TerrainHeight, the layers Grass (Concrete_Solid) and Rock
        /// (MildSteel_10mm), Rock painted over x 8 to 20 and z 4 to 16, a hole over x 24 to 28 and z -4 to 0, the start
        /// at (2, h, 6), and no floor, walls, or pillar.
        /// </summary>
        public static void TerrainLevel()
        {
            RunFixture("terrain", "levels_terrain.txt", (folder, log) =>
            {
                var scene = FixtureScene("TestTerrain", "Test Terrain", out var level);
                level.description = "Two terrains with two surfaces and a hole, for TubeKit's level test.";
                foreach (var n in new[] { "Floor", "Concrete Wall", "Steel Wall", "Pillar" })
                {
                    var g = In(scene, n);
                    if (g != null) UnityEngine.Object.DestroyImmediate(g);
                }
                string assets = FixtureFolder + "/TestTerrain Assets";
                AssetDatabase.DeleteAsset(assets);
                var grass = Layer(assets, "Grass", new Color(0.35f, 0.55f, 0.2f), new Color(0.3f, 0.48f, 0.18f), 2f);
                var rock = Layer(assets, "Rock", new Color(0.55f, 0.55f, 0.55f), new Color(0.45f, 0.45f, 0.47f), 3f);
                var size = new Vector3(64f, 10f, 64f);
                var west = MakeTerrain(scene, assets, "Ground West", new Vector3(-64f, -2f, -20f), size, 129, TerrainHeight, grass, rock);
                var east = MakeTerrain(scene, assets, "Ground East", new Vector3(0f, -2f, -20f), size, 129, TerrainHeight, grass, rock);
                Paint(east, 1, 8f, 20f, 4f, 16f);
                Hole(east, 24f, 28f, -4f, 0f);
                foreach (var t in new[] { west, east })
                {
                    var tk = t.gameObject.AddComponent<TubeKitTerrain>();
                    tk.surfaces = new[] { "Concrete_Solid", "MildSteel_10mm" };
                }
                var start = In(scene, "Player Start");
                if (start != null) start.transform.position = new Vector3(2f, TerrainHeight(2f, 6f), 6f);
                var place = In(scene, "VendO Place");
                if (place != null) place.transform.position = new Vector3(-2.5f, TerrainHeight(-2.5f, 2.5f), 2.5f);
                EditorSceneManager.MarkSceneDirty(scene);
                return scene;
            });
        }
    }
}
