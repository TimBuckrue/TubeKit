// The suite "levels-terrain": a Unity terrain in a level. The level "Test Terrain" comes from the package terrain\ beside
// the DLL, which TubeKit for Unity's batch method TubeKit.Unity.DevTests.LevelFixtures.TerrainLevel exports
// (unity\DevProject\Assets\TubeKitTests\Editor\LevelFixturesTerrain.cs): two neighbor terrains, Ground West at
// (-64, -2, -20) and Ground East at (0, -2, -20), 64 x 64 m each, 129 samples a side (chunks of 32 m), heights
// TerrainHeight below, Grass (Concrete_Solid) everywhere and Rock (MildSteel_10mm) painted over x 8 to 20 and z 4 to 16,
// a hole over x 24 to 28 and z -4 to 0. The suite checks:
//   - the terrains became chunk nodes with Mesh Colliders on the layer the player walks on
//   - at three places the player stands on the ground at the heightmap's height, and a ray down meets it there
//   - a shot into the grass and a shot into the rock hit as their surfaces, with different impact effects
//   - the hole is a hole: a ray falls through it, and beside it does not
//   - no crack between chunks or between the two terrains: a grid of rays along every seam never falls through, and a
//     picture along the terrains' seam from low down shows ground, not sky, all along it
//   - navigation covers the terrain: its places are on the NavMesh, a path crosses from one terrain to the other, the
//     hole is not on it
//   - pictures from above and at eye height
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-terrain
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TubeKit;
using UnityEngine;
using UnityEngine.AI;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        internal ItemPackage TerrainItems;
        internal LevelPackage TerrainFile;
        internal LevelHandle TerrainLevel;

        /// <summary>the ground's height in the world (LevelFixtures.TerrainHeight)</summary>
        static float TerrainHeight(float x, float z) => 0.6f * Mathf.Sin(x * 0.12f) * Mathf.Cos(z * 0.09f) + 0.015f * x;

        static Vector3 OnGround(float x, float z) => new Vector3(x, TerrainHeight(x, z), z);

        void AddFeatureSuites_Terrain()
        {
            if (!Mod.SelfTest.Requested) return;
            if (Directory.Exists(Mod.Paths.InPlugin("terrain")))
            {
                TerrainItems = Mod.Items.LoadPackage("terrain");
                TerrainFile = Mod.Levels.AddPackage(TerrainItems);
                TerrainLevel = TerrainFile.Level("TestTerrain");
            }
            Mod.SelfTest.Suite("levels-terrain", TerrainSuite, new SelfTestOptions { TimeLimitSeconds = 1800f });
        }

        /// <summary>the first collider of the terrain (its name starts with "Ground ") straight below a point, or null</summary>
        static RaycastHit? GroundBelow(float x, float z)
        {
            RaycastHit? best = null;
            foreach (var h in Physics.RaycastAll(new Vector3(x, 20f, z), Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
                if (h.collider != null && h.collider.name.StartsWith("Ground ", StringComparison.Ordinal) && (best == null || h.distance < best.Value.distance))
                    best = h;
            return best;
        }

        IEnumerator TerrainSuite(SelfTestRun run)
        {
            run.Stage("listing", 660f);
            yield return run.WaitForHub();
            if (!run.Check("the package terrain is beside the DLL", TerrainLevel != null,
                           "make it with Unity: -executeMethod TubeKit.Unity.DevTests.LevelFixtures.TerrainLevel (it writes tests\\levels\\mod\\terrain)"))
                yield break;
            run.Check("its levels.json was read with nothing left out", TerrainFile.Status.IsAvailable && TerrainFile.Skipped.Count == 0, TerrainFile.Status.ToString());

            run.Stage("entering", 320f);
            bool built = false;
            float t0 = Time.realtimeSinceStartup;
            yield return EnterPackage(run, TerrainLevel, b => built = b);
            run.Log($"the level took {Time.realtimeSinceStartup - t0:F1} s from the load to 1.5 s after the build");
            if (!built) { yield return run.ReturnToHub(); yield break; }
            var root = LevelRoot(TerrainLevel);
            int chunks = 0, meshColliders = 0, wrongLayer = 0;
            if (root != null)
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name.StartsWith("Ground West Chunk ", StringComparison.Ordinal) || t.name.StartsWith("Ground East Chunk ", StringComparison.Ordinal))
                    {
                        if (t.GetComponent<MeshRenderer>() != null) chunks++;
                        foreach (var mc in t.GetComponents<MeshCollider>()) { meshColliders++; if (t.gameObject.layer != EnvironmentLayer) wrongLayer++; }
                    }
                }
            run.Check("each terrain became 2 x 2 drawn chunks", chunks == 8, chunks + " drawn chunks");
            run.Check("the chunks have Mesh Colliders, on the layer the player walks on", meshColliders >= 8 && wrongLayer == 0, $"{meshColliders} mesh colliders, {wrongLayer} on another layer");

            run.Stage("standing on the ground", 240f);
            var player = Footlong.Singleton<Footlong.Player>.I;
            foreach (var p in new[] { OnGround(-30f, 0f), OnGround(10f, -10f), OnGround(40f, 30f) })
            {
                var below = GroundBelow(p.x, p.z);
                run.Check($"a ray down at ({p.x}, {p.z}) meets the ground at the heightmap's height", below != null && Mathf.Abs(below.Value.point.y - p.y) < 0.01f,
                          below != null ? $"hit {below.Value.collider.name} at y {below.Value.point.y:F4}, the heightmap {p.y:F4}" : "nothing below");
                if (player == null) { run.Check("there is a player", false); break; }
                player.Teleport(p + Vector3.up * 0.3f, Vector3.forward);
                yield return run.WaitGame(1.5f);
                var feet = player.transform.position;
                run.Check($"the player stands on the ground at ({p.x}, {p.z})", Mathf.Abs(feet.y - p.y) < 0.05f && new Vector2(feet.x - p.x, feet.z - p.z).magnitude < 0.3f,
                          $"feet at {feet:F3}, the ground at {p.y:F3}");
            }
            var start = OnGround(2f, 6f);
            if (player != null) player.Teleport(start, Vector3.forward);
            yield return run.WaitGame(1f);

            run.Stage("a shot into each layer", 300f);
            var effects = new Dictionary<string, string>();
            foreach (var (label, at, surface) in new[] { ("grass", OnGround(-6f, 10f), "Concrete_Solid"), ("rock", OnGround(14f, 10f), "MildSteel_10mm") })
            {
                var below = GroundBelow(at.x, at.z);
                var sm = below != null ? below.Value.collider.GetComponent<Footlong.SurfaceMaterial>() : null;
                run.Check($"the {label} hits as {surface}", sm != null && sm.Def != null && sm.Def.name == surface,
                          below == null ? "nothing below" : $"{below.Value.collider.name}: {(sm != null && sm.Def != null ? sm.Def.name : "no surface")}");
                string effect = null;
                yield return run.Guard("the shot into the " + label, ShootGround(run, label, at, e => effect = e));
                run.Check($"a shot into the {label} leaves an impact effect", effect != null, effect ?? "none near the point");
                if (effect != null) effects[label] = effect;
            }
            if (effects.Count == 2)
                run.Check("the two layers' impact effects differ, as their surfaces do", effects["grass"] != effects["rock"], $"grass {effects["grass"]}, rock {effects["rock"]}");

            run.Stage("the hole and the seams", 240f);
            run.Check("a ray falls through the hole", GroundBelow(26f, -2f) == null);
            run.Check("beside the hole a ray meets the ground", GroundBelow(22f, -2f) != null);
            int rays = 0, misses = 0;
            var missed = new List<string>();
            void Ray(float x, float z)
            {
                rays++;
                if (GroundBelow(x, z) != null) return;
                misses++;
                if (missed.Count < 5) missed.Add($"({x}, {z})");
            }
            foreach (float sx in new[] { -32f, 0f, 32f })
                for (float z = -19.75f; z <= 43.75f; z += 0.25f)
                    foreach (float dx in new[] { -0.001f, 0f, 0.001f }) Ray(sx + dx, z);
            for (float x = -63.75f; x <= 63.75f; x += 0.25f)
                foreach (float dz in new[] { -0.001f, 0f, 0.001f }) Ray(x, 12f + dz);
            run.Check("no ray along the seams between chunks and terrains falls through", misses == 0, $"{misses} of {rays} rays fell through {string.Join(" ", missed.ToArray())}");

            var seamEye = OnGround(0.6f, -16f) + Vector3.up * 0.35f;
            var seamLook = OnGround(0f, 30f);
            yield return run.Picture("seam", seamEye, seamLook);
            var px = PicturePixels.Load(run, "seam");
            if (px != null)
            {
                int sky = 0, seen = 0;
                for (float z = -8f; z <= 40f; z += 4f)
                {
                    if (!px.Project(OnGround(0f, z), seamEye, seamLook, 60f, out var at)) continue;
                    seen++;
                    if (IsSky(px.Mean(at, 1), FixtureSky)) sky++;
                }
                run.Check("along the terrains' seam the picture shows ground, never the sky", seen >= 8 && sky == 0, $"{sky} of {seen} points on the seam show the sky");
            }

            run.Stage("navigation", 120f);
            int tris = NavTriangles();
            run.Check("the level has a NavMesh", tris > 0, tris + " triangles");
            foreach (var p in new[] { OnGround(-30f, 0f), OnGround(10f, -10f), OnGround(40f, 30f) })
                run.Check($"({p.x}, {p.z}) is on the NavMesh", OnNavMesh(p, 0.5f));
            var path = new NavMeshPath();
            bool found = NavMesh.CalculatePath(OnGround(-30f, 0f), OnGround(40f, 30f), NavMesh.AllAreas, path);
            run.Check("a path crosses from Ground West to Ground East", found && path.status == NavMeshPathStatus.PathComplete, $"{path.status}, {path.corners.Length} corners");
            run.Check("the hole's middle is not on the NavMesh", !OnNavMesh(OnGround(26f, -2f), 0.3f));

            run.Stage("pictures", 120f);
            yield return run.Picture("above", new Vector3(0f, 70f, -40f), new Vector3(0f, 0f, 12f));
            run.Check("the terrain from above is not black", run.LastPictureBrightness > 20f, $"brightness {run.LastPictureBrightness:F1}");
            yield return run.Picture("eye", start + Vector3.up * 1.7f, OnGround(14f, 10f));
            yield return run.Picture("hole", OnGround(20f, -10f) + Vector3.up * 3f, OnGround(26f, -2f));

            run.Stage("leaving", 180f);
            yield return run.ReturnToHub();
            yield return Until(() => !TerrainLevel.IsCurrent, 30f);
            run.Check("nothing of the level is left", Probe.Named("Ground West").Count == 0 && Probe.Named("Ground East").Count == 0 && Probe.Named(TerrainLevel.Definition.Name).Count == 0);
        }

        /// <summary>a game M4A1 held 1.2 m up and back from a point of the ground fires two shots down into it. done gets the impact effect within 1.5 m, or null</summary>
        IEnumerator ShootGround(SelfTestRun run, string label, Vector3 target, Action<string> done)
        {
            var at = target + new Vector3(0f, 1.2f, -1.2f);
            var facing = Quaternion.LookRotation(target - at, Vector3.up);
            GameObject gun = null, mag = null;
            string magId = run.Arms.MagazineFor(GunId);
            string roundId = magId != null ? run.Arms.RoundFor(GunId) : null;
            yield return run.Spawn(GunId, at, g => gun = g, 60f);
            if (magId != null) yield return run.Spawn(magId, at + Vector3.right * 0.4f, m => mag = m, 60f);
            if (!run.Check($"{label}: a gun and a magazine spawned", gun != null && mag != null && roundId != null, $"gun {gun}, magazine {magId}, round {roundId}"))
            {
                if (gun != null) Destroy(gun);
                if (mag != null) Destroy(mag);
                yield break;
            }
            Put(gun, at, facing);
            run.Arms.Steady(gun);
            yield return run.WaitGame(0.3f);
            bool seated = false, chambered = false, semi = false;
            run.Arms.Fill(mag, roundId, 5);
            yield return run.Arms.Insert(gun, mag, ok => seated = ok);
            yield return run.Arms.Chamber(gun, ok => chambered = ok);
            yield return run.Arms.Selector(gun, SelfTestFireMode.Semi, ok => semi = ok);
            if (!run.Check($"{label}: the gun is ready", seated && chambered && semi, $"seated {seated}, chambered {chambered}, semi {semi}"))
            {
                Destroy(gun);
                yield break;
            }
            var before = new HashSet<Footlong.ProjectileImpactEffect>(Effects(target));
            ShotReport report = null;
            yield return run.Arms.Fire(gun, 2, r => report = r);
            string found = null;
            float until = Time.realtimeSinceStartup + 1f;
            while (found == null && Time.realtimeSinceStartup < until)
            {
                foreach (var e in Effects(target))
                    if (!before.Contains(e)) { found = e.name.Replace("(Clone)", "").Trim(); break; }
                if (found == null) yield return null;
            }
            run.Log($"{label}: {report}");
            yield return run.Picture(label + "_hit", target + new Vector3(1.5f, 1f, -1.5f), target);
            Destroy(gun);
            if (mag != null) Destroy(mag);
            yield return run.WaitGame(0.3f);
            done(found);
        }
    }
}
