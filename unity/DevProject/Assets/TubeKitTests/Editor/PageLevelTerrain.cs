// The docs level's terrain states, for the pictures of level-terrain.md (DocShots, PageLevel.Make) and the game
// pictures' level (LevelFixtures.DocsTerrainLevel). Developer only.
//
//   terrain              yard without its Floor, then level-terrain.md steps 1 to 9: a terrain 128 m on a side at
//                        (-64, 0, -64), 129 samples a side, hills away from the yard's middle, the layers Grass (a soft
//                        noise of two greens), Rock (painted on the north-east hill), Dry Soil (a path across that hill),
//                        and Moss (a patch beside the path), each darker than the grass in every color so its tint shows,
//                        TubeKit Terrain with Sand_Solid and Concrete_Solid, and a stand of 24 pines on the west side
//   terrain-big          terrain, its Heightmap Resolution 1025: over the budget (the error and its fix)
//   terrain-no-collider  terrain without its Terrain Collider (the note and its fix)
//   terrain-tint         terrain with Tint From Layers on (the game picture of the tint, LevelFixtures.DocsTerrainTintLevel)
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.DevTests
{
    internal static class PageLevelTerrain
    {
        /// <summary>the docs terrain's height in the world: flat around the yard, hills beyond 20 m</summary>
        internal static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float rise = Mathf.Clamp01((r - 20f) / 15f);
            return rise * (3f + 2.5f * Mathf.Sin(x * 0.09f) * Mathf.Cos(z * 0.07f) + 1.5f * Mathf.Sin((x + z) * 0.05f));
        }

        static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        /// <summary>the states above, for PageLevel.Make. Other states are left alone</summary>
        internal static void Apply(Scene scene, TubeKitLevel level, string folder, string state)
        {
            if (state != "terrain" && state != "terrain-big" && state != "terrain-no-collider" && state != "terrain-tint") return;
            var floor = PageLevel.In(scene, "Floor");
            if (floor != null) Object.DestroyImmediate(floor);
            string assets = folder + "/Terrain";
            // the ground: a soft grass of two greens. Tint From Layers can only darken, so every other layer is darker than it
            // in red, green, and blue, and its tint shows
            var grass = LevelFixtures.LayerOf(assets, "Grass", LevelFixtures.NoiseTexture(assets, "Grass Color", new Color(0.3f, 0.47f, 0.17f), new Color(0.42f, 0.58f, 0.24f), 7), 4f);
            var rock = LevelFixtures.LayerOf(assets, "Rock", LevelFixtures.NoiseTexture(assets, "Rock Color", new Color(0.24f, 0.23f, 0.18f), new Color(0.33f, 0.31f, 0.15f), 11), 3f);
            var soil = LevelFixtures.LayerOf(assets, "Dry Soil", LevelFixtures.NoiseTexture(assets, "Dry Soil Color", new Color(0.29f, 0.22f, 0.12f), new Color(0.36f, 0.28f, 0.15f), 13), 3f);
            var moss = LevelFixtures.LayerOf(assets, "Moss", LevelFixtures.NoiseTexture(assets, "Moss Color", new Color(0.12f, 0.28f, 0.08f), new Color(0.17f, 0.36f, 0.1f), 17), 3f);
            int res = state == "terrain-big" ? 1025 : 129;
            var t = LevelFixtures.MakeTerrain(scene, assets, "Terrain", new Vector3(-64f, 0f, -64f), new Vector3(128f, 20f, 128f), res, Height, grass, rock, soil, moss);
            LevelFixtures.Paint(t, 1, 25f, 64f, 25f, 64f);
            // a path of dry soil from the yard's edge up across the hill, and a patch of moss beside it
            LevelFixtures.PaintWhere(t, 2, (x, z) => DistanceToSegment(new Vector2(x, z), new Vector2(16f, 20f), new Vector2(58f, 46f)) < 2.2f);
            LevelFixtures.PaintWhere(t, 3, (x, z) => (new Vector2(x, z) - new Vector2(40f, 28f)).magnitude < 5f);
            var tk = t.gameObject.AddComponent<TubeKitTerrain>();
            tk.surfaces = new[] { "Sand_Solid", "Concrete_Solid" };
            tk.tintFromLayers = state == "terrain-tint";
            var pines = new List<(int, Vector3, float, float, float)>();
            for (int k = 0; k < 24; k++)
            {
                float x = -45f + (k % 6) * 4.5f + (k / 6 % 2) * 2f, z = -10f + (k / 6) * 6f;
                pines.Add((0, new Vector3(x, Height(x, z), z), k * 0.9f, 1f, 0.9f + (k % 4) * 0.1f));
            }
            LevelFixtures.PlaceTrees(t, new[] { LevelFixtures.Pine(assets) }, pines);
            if (state == "terrain-no-collider")
            {
                Object.DestroyImmediate(t.GetComponent<TerrainCollider>());
                // something under the start, so the picture shows only the note about the collider
                var pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
                pad.name = "Start Pad";
                SceneManager.MoveGameObjectToScene(pad, scene);
                pad.transform.position = new Vector3(0f, -0.05f, 0f);
                pad.transform.localScale = new Vector3(3f, 0.1f, 3f);
                var pillar = PageLevel.In(scene, "Pillar");
                if (pillar != null) pad.GetComponent<MeshRenderer>().sharedMaterial = pillar.GetComponent<MeshRenderer>().sharedMaterial;
            }
        }
    }
}
