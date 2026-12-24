// The suite "levels-terrain-bake": the join of the terrain and lighting features in the game (found by its method
// AddFeatureSuites_TerrainBake). Its level is BakeTerrain, a flat terrain under a red and a blue Baked lamp, baked by
// Unity (terrain_bake, made by TubeKit.Unity.DevTests.TerrainBakeBatch.Make):
//   - every chunk of the terrain is drawn with one of the level's lightmaps, at the terrain's own scale and offset
//   - at each reference point on the ground, the picture's hue is the lightmap's own (in linear light)
//   - with a flat green lightmap in the level's lightmaps' place, every point turns green: the lightmap is what draws
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-terrain-bake
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal LevelHandle TerrainBake;
        string terrainBakeFolder;

        void AddFeatureSuites_TerrainBake()
        {
            if (!Mod.SelfTest.Requested) return;
            terrainBakeFolder = Path.Combine(Path.GetDirectoryName(typeof(LevelsTestMod).Assembly.Location) ?? "", "terrain_bake");
            if (File.Exists(Path.Combine(terrainBakeFolder, "levels.json")))
                TerrainBake = Mod.Levels.AddPackage(Mod.Items.LoadPackage(terrainBakeFolder)).Level("BakeTerrain");
            Mod.SelfTest.Suite("levels-terrain-bake", TerrainBakeSuite, new SelfTestOptions { TimeLimitSeconds = 900f });
        }

        IEnumerator TerrainBakeSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the baked terrain's package is beside the DLL", TerrainBake != null,
                           "no terrain_bake\\levels.json: make it with TubeKit.Unity.DevTests.TerrainBakeBatch.Make")) yield break;

            run.Stage("the baked terrain", 320f);
            yield return run.LoadLevel(TerrainBake.ContentId);
            yield return Until(() => TerrainBake.IsBuilt || TerrainBake.FailReason != null, 30f);
            yield return run.WaitGame(1f);
            if (!run.Check("BakeTerrain was built", TerrainBake.IsBuilt, TerrainBake.FailReason ?? "")) yield break;

            var maps = LightmapSettings.lightmaps ?? new LightmapData[0];
            var mine = new List<int>();
            for (int i = 0; i < maps.Length; i++)
                if (maps[i] != null && maps[i].lightmapColor != null && maps[i].lightmapColor.name.StartsWith("TubeKit lightmap", StringComparison.Ordinal)) mine.Add(i);
            run.Log($"lightmaps: {maps.Length} in the scene, {mine.Count} of the level's");
            float[] want = null;
            foreach (var line in File.ReadAllLines(Path.Combine(terrainBakeFolder, "reference.json")))
                if (line.Contains("\"terrain\"")) want = Numbers(line, "\"scaleOffset\": [");
            var chunks = new List<Renderer>();
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                if (r.name.StartsWith("Ground Chunk ", StringComparison.Ordinal) && r.gameObject.scene.isLoaded) chunks.Add(r);
            int inMine = 0, atScale = 0;
            var how = new List<string>();
            foreach (var r in chunks)
            {
                if (mine.Contains(r.lightmapIndex)) inMine++;
                var so = r.lightmapScaleOffset;
                if (want != null && Mathf.Abs(so.x - want[0]) < 1e-4f && Mathf.Abs(so.y - want[1]) < 1e-4f && Mathf.Abs(so.z - want[2]) < 1e-4f && Mathf.Abs(so.w - want[3]) < 1e-4f) atScale++;
                how.Add($"{r.name}: lightmap {r.lightmapIndex}, {so.x:F4} {so.y:F4} {so.z:F4} {so.w:F4}");
            }
            run.Log(string.Join("; ", how.ToArray()));
            run.Check("the terrain has its chunks", chunks.Count > 0, chunks.Count + " chunks");
            run.Check("every chunk is drawn with one of the level's lightmaps", chunks.Count > 0 && inMine == chunks.Count, $"{inMine} of {chunks.Count}");
            run.Check("every chunk has the terrain's own lightmap scale and offset", chunks.Count > 0 && atScale == chunks.Count,
                      $"{atScale} of {chunks.Count}, the terrain's {(want == null ? "unread" : string.Join(" ", Array.ConvertAll(want, f => f.ToString("F4"))))}");

            var points = BakePoints(terrainBakeFolder);
            run.Check("the bake's reference points were read", points.Count >= 4, points.Count + " points");
            var from = new Vector3(0f, 6f, -3f);
            var at = new Vector3(0f, 0f, 6f);
            const float fov = 75f;
            yield return run.Picture("terrain_on", from, at, fov);
            var on = new List<Color?>();
            foreach (var p in points)
            {
                var px = OnPicture(from, at, fov, p.Pos);
                on.Add(Region(run, "terrain_on", Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 4));
            }
            var green = new Texture2D(4, 4, TextureFormat.RGBAHalf, false, true) { name = "TubeKit test green lightmap" };
            var gpx = new ushort[4 * 4 * 4];
            for (int k = 0; k < 16; k++) { gpx[4 * k] = Mathf.FloatToHalf(0f); gpx[4 * k + 1] = Mathf.FloatToHalf(0.8f); gpx[4 * k + 2] = Mathf.FloatToHalf(0f); gpx[4 * k + 3] = Mathf.FloatToHalf(1f); }
            green.SetPixelData(gpx, 0);
            green.Apply(false, true);
            var real = new Dictionary<int, Texture2D>();
            foreach (int k in mine) { real[k] = maps[k].lightmapColor; maps[k].lightmapColor = green; }
            LightmapSettings.lightmaps = maps;
            yield return run.WaitGame(0.2f);
            yield return run.Picture("terrain_green", from, at, fov);
            var off = new List<Color?>();
            foreach (var p in points)
            {
                var px = OnPicture(from, at, fov, p.Pos);
                off.Add(Region(run, "terrain_green", Mathf.RoundToInt(px.x), Mathf.RoundToInt(px.y), 4));
            }
            foreach (var kv in real) maps[kv.Key].lightmapColor = kv.Value;
            LightmapSettings.lightmaps = maps;
            UnityEngine.Object.Destroy(green);

            int match = 0, turned = 0;
            var misses = new List<string>();
            for (int i = 0; i < points.Count; i++)
            {
                var p = points[i];
                if (!on[i].HasValue || !off[i].HasValue) continue;
                var hue = Chroma(p.Light);
                var got = Chroma(Linear(on[i].Value));
                float d = (hue - got).magnitude;
                run.Log($"point {i} at {p.Pos}: lightmap {p.Light.r:F2} {p.Light.g:F2} {p.Light.b:F2}, drawn {Rgb(on[i])}, with a green lightmap {Rgb(off[i])}, {d:F2} apart in hue");
                if (d <= 0.15f) match++;
                else misses.Add($"point {i}: {d:F2} apart");
                if (Lead(off[i].Value, 1) > ColorLead) turned++;
            }
            run.Check("at the reference points on the terrain the drawn hue is the lightmap's (within 0.15, in linear light)", points.Count > 0 && match >= points.Count - 1,
                      $"{match} of {points.Count}" + (misses.Count > 0 ? ": " + string.Join("; ", misses.ToArray()) : ""));
            run.Check("with a green lightmap in the level's lightmaps' place, every point on the terrain turns green", points.Count > 0 && turned == points.Count,
                      $"{turned} of {points.Count} green-led");

            run.Stage("the leave", 300f);
            yield return run.ReturnToHub();
        }
    }
}
