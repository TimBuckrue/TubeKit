// The suite "levels-walls": which walls stop the game's bullets, measured on "Test Walls" of package_walls
// (make_package_walls.py), a sandbox level of lanes, each a steel plate behind a wall of one kind of collider. Each
// lane takes many shots, from points spread across the wall and from two distances for the upright walls, every one
// aimed at the plate: a hit on the plate says that shot got through. After a hit the plate is set back up. Every shot's
// line is first traced: a line that meets anything but its lane's wall and plate is not counted, and is logged.
//   checked (what the guide states as a rule): the plate in the lane with no wall is hit (the aim works). A flat mesh of
//   one face shot on its face, a closed box mesh, a Box Collider, and a chunk of one face shot from above stop every
//   shot. A flat mesh of one face shot on its back and a chunk of one face shot from below let the shots through (at
//   least 90 %: 16 of 16 each on the first run). Every lane got its shots with clear lines
//   measured and logged as counts, near and far (no rule asked of them, as they leak now and then: 3 of 96 on the first
//   run): three walls with faces both ways at the same place, flat, a bulged terrain-like wall, and a chunk shot from
//   above. Every measured lane is also logged
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-walls
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    public partial class LevelsTestMod
    {
        const string WallsPlate = "extref://footlong.base/Item/Target_PopSteelPlate20cmNoReset";
        // the lanes and their x, as make_package_walls.py places them
        static readonly Dictionary<string, float> WallLanes = new Dictionary<string, float>
        {
            { "control", -14f }, { "front", -10f }, { "back", -6f }, { "both", -2f }, { "bothBulge", 2f }, { "closedMesh", 6f },
            { "box", 10f }, { "chunkAbove", 14f }, { "chunkBelow", 18f }, { "bothChunk", 22f },
        };
        // the passes of each lane's pattern: one pass is 8 shots
        static readonly Dictionary<string, int> WallPasses = new Dictionary<string, int>
        {
            { "control", 2 }, { "front", 1 }, { "back", 2 }, { "both", 4 }, { "bothBulge", 4 }, { "closedMesh", 1 },
            { "box", 1 }, { "chunkAbove", 1 }, { "chunkBelow", 2 }, { "bothChunk", 4 },
        };
        static readonly string[] WallsStop = { "front", "closedMesh", "box", "chunkAbove" };
        static readonly string[] WallsMeasured = { "back", "chunkBelow", "both", "bothBulge", "bothChunk" };

        internal ItemPackage WallsItems;
        internal LevelPackage WallsFile;

        void AddFeatureSuites_Walls()
        {
            if (!Mod.SelfTest.Requested) return;
            // levels-facing shares the package (SelfTestLevelFacing.cs): whichever comes first loads it
            if (WallsFile == null)
            {
                WallsItems = Mod.Items.LoadPackage("package_walls");
                WallsFile = Mod.Levels.AddPackage(WallsItems);
            }
            Mod.SelfTest.Suite("levels-walls", Walls, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        sealed class WallTally
        {
            internal int NearShots, NearThrough, FarShots, FarThrough, Blocked;
            internal readonly List<string> Blockers = new List<string>();
            internal int Shots => NearShots + FarShots;
            internal int Through => NearThrough + FarThrough;
            internal string Text(bool upright) => upright
                ? $"{Through} of {Shots} got through: {NearThrough} of {NearShots} from 2.5 m, {FarThrough} of {FarShots} from 5 m"
                : $"{Through} of {Shots} got through";
        }

        static bool WallsUpright(string lane) => !lane.StartsWith("chunk", StringComparison.Ordinal) && lane != "bothChunk";

        /// <summary>the shots of a lane: where the gun stands, whether that is the far distance, and the small offset of the aim on the plate</summary>
        static List<(Vector3 from, bool far, Vector2 jitter)> WallsPattern(string lane, Vector3 aim)
        {
            var list = new List<(Vector3, bool, Vector2)>();
            float x = WallLanes[lane];
            float[] dx = { -0.4f, -0.13f, 0.13f, 0.4f };
            for (int pass = 0; pass < WallPasses[lane]; pass++)
            {
                var jitter = new Vector2(pass % 2 == 0 ? 0.03f : -0.03f, pass / 2 % 2 == 0 ? 0.03f : -0.03f);
                for (int k = 0; k < 8; k++)
                {
                    var j = new Vector2(k % 2 == 0 ? jitter.x : -jitter.x, jitter.y);
                    if (WallsUpright(lane))
                    {
                        // 4 across and 2 heights, from 2.5 m before the wall and then from 5 m
                        bool far = k >= 4 ? pass % 2 == 0 : pass % 2 == 1;
                        float dy = k % 2 == 0 ? 0f : 0.4f;
                        list.Add((new Vector3(x + dx[k % 4], aim.y + dy, far ? -1.0f : 1.5f), far, j));
                    }
                    else
                    {
                        // 4 across and 2 depths, above the chunk's front edge (or below it)
                        float z = k < 4 ? 2.4f : 2.8f;
                        float y = lane == "chunkBelow" ? 0.3f : 3.8f;
                        list.Add((new Vector3(x + dx[k % 4], y, z), false, j));
                    }
                }
            }
            return list;
        }

        IEnumerator Walls(SelfTestRun run)
        {
            run.Stage("the Hub", 660f);
            yield return run.WaitForHub();
            var level = WallsFile != null ? WallsFile.Level("Walls") : null;
            if (!run.Check("the walls level was read", level != null, WallsFile != null ? WallsFile.Status.ToString() : "no package")) yield break;
            run.Stage("inside Test Walls", 1300f);
            yield return run.LoadLevel(level.ContentId, 300f);
            yield return Until(() => level.IsBuilt || level.FailReason != null, 30f);
            if (!run.Check("Test Walls is built", level.IsBuilt, level.FailReason ?? "")) yield break;
            // the plates are spawned after the build and settle: wait until every lane has one, at most 15 s
            var plates = new Dictionary<string, GameObject>();
            var extra = new List<string>();
            float waited = 0f;
            while (true)
            {
                plates.Clear();
                extra.Clear();
                foreach (var r in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsSortMode.None))
                {
                    string id = null;
                    try { id = r.ItemDef.RefId; } catch (Exception) { }
                    if (id != WallsPlate) continue;
                    var near = WallLanes.OrderBy(kv => Mathf.Abs(kv.Value - r.transform.position.x)).First();
                    if (Mathf.Abs(near.Value - r.transform.position.x) > 1.5f || plates.ContainsKey(near.Key)) { extra.Add($"a plate at {r.transform.position}"); continue; }
                    plates[near.Key] = r.gameObject;
                }
                if ((plates.Count == WallLanes.Count && waited >= 3f) || waited >= 15f) break;
                yield return run.WaitGame(0.5f);
                waited += 0.5f;
            }
            // a plate must be in its lane and standing (its up within 25° of the world's)
            var bad = new List<string>();
            foreach (var lane in WallLanes.Keys)
            {
                if (!plates.TryGetValue(lane, out var g) || g == null) { bad.Add(lane + ": no plate found in the lane"); continue; }
                if (Vector3.Angle(g.transform.up, Vector3.up) > 25f) bad.Add($"{lane}: the plate has fallen (tilted {Vector3.Angle(g.transform.up, Vector3.up):0}°, at {g.transform.position})");
            }
            if (!run.Check("a plate stands in every lane", bad.Count == 0, bad.Count == 0 ? plates.Count + " plates" : string.Join("; ", bad.Concat(extra).ToArray())))
            {
                yield return run.Picture("lanes", new Vector3(4f, 2.5f, -3f), new Vector3(4f, 0.8f, 5f), 75f);
                yield return run.ReturnToHub();
                yield break;
            }
            yield return CourseArm(run);
            if (!run.Check("the gun is armed", CourseGun != null, ""))
            {
                yield return run.ReturnToHub();
                yield break;
            }
            int sinceArm = 0;
            var tallies = new Dictionary<string, WallTally>();
            var unfinished = new List<string>();
            foreach (var lane in WallLanes.Keys)
            {
                var tally = tallies[lane] = new WallTally();
                var plate = plates[lane];
                var pop = plate.GetComponentInChildren<PopTarget>(true);
                var rend = plate.GetComponentsInChildren<Renderer>(true).OrderByDescending(r => r.bounds.max.y).FirstOrDefault();
                // the steel face is the top of the plate: its middle is about 9 cm below its highest point
                var face = rend != null ? new Vector3(rend.bounds.center.x, rend.bounds.max.y - 0.09f, rend.bounds.center.z) : plate.transform.position + Vector3.up * 0.1f;
                var parts = plate.GetComponentsInChildren<Transform>(true);
                var poses = parts.Select(t => (t.position, t.rotation)).ToArray();
                var bodies = plate.GetComponentsInChildren<Rigidbody>(true);
                string wallName = "Wall " + lane;
                foreach (var shot in WallsPattern(lane, face))
                {
                    if (CourseGun == null || sinceArm >= 14)
                    {
                        yield return CourseArm(run);
                        sinceArm = 0;
                        if (CourseGun == null) { unfinished.Add(lane + ": the gun could not be armed again"); break; }
                    }
                    var aim = face + new Vector3(shot.jitter.x, shot.jitter.y, 0f);
                    var line = (aim - shot.from).normalized;
                    Physics.SyncTransforms();
                    // the line from where the muzzle will be: its first collider must be the lane's wall or plate
                    string met = "nothing";
                    bool clear = true;
                    if (Physics.Raycast(shot.from + line * 0.7f, line, out var hit, 12f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        bool ours = hit.collider.name == wallName || hit.collider.GetComponentInParent<SerializableObjectRoot>()?.gameObject == plate;
                        met = $"{hit.collider.name} ({hit.collider.GetType().Name}), its face turned {(Vector3.Dot(hit.normal, line) < 0f ? "toward" : "away from")} the shot";
                        if (!ours) { clear = false; tally.Blocked++; tally.Blockers.Add(hit.collider.name); }
                    }
                    int before = pop != null ? pop.hits : 0;
                    bool Moved()
                    {
                        if (pop != null && pop.hits > before) return true;
                        for (int k = 0; k < parts.Length; k++)
                            if (parts[k] != null && (Vector3.Distance(parts[k].position, poses[k].position) > 0.002f || Quaternion.Angle(parts[k].rotation, poses[k].rotation) > 1f)) return true;
                        return false;
                    }
                    yield return CourseShoot(run, aim, $"lane {lane} {(shot.far ? "far" : "near")} shot {tally.Shots + tally.Blocked}", shot.from);
                    sinceArm++;
                    yield return run.WaitGame(0.5f);
                    bool through = Moved();
                    run.Log($"lane {lane}: the line meets {met} first; {(clear ? (through ? "got through to the plate" : "stopped") : "not counted, the line meets something else")}");
                    if (clear)
                    {
                        if (shot.far) { tally.FarShots++; if (through) tally.FarThrough++; }
                        else { tally.NearShots++; if (through) tally.NearThrough++; }
                    }
                    if (!through) continue;
                    // set the plate back up as it stood, and count it again from there
                    foreach (var b in bodies) { b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                    for (int k = 0; k < parts.Length; k++) if (parts[k] != null) parts[k].SetPositionAndRotation(poses[k].position, poses[k].rotation);
                    foreach (var b in bodies) { b.position = b.transform.position; b.rotation = b.transform.rotation; b.linearVelocity = Vector3.zero; b.angularVelocity = Vector3.zero; }
                    if (pop != null)
                    {
                        var scored = typeof(PopTarget).GetField("scored", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                        if (scored != null && scored.FieldType == typeof(bool)) scored.SetValue(pop, false);
                    }
                    Physics.SyncTransforms();
                    yield return run.WaitGame(0.5f);
                    if (Vector3.Angle(plate.transform.up, Vector3.up) > 25f || Vector3.Distance(plate.transform.position, poses[0].position) > 0.02f)
                    {
                        unfinished.Add($"{lane}: the plate did not stay up when set back (after {tally.Shots} shots)");
                        break;
                    }
                }
                run.Log($"lane {lane}: {tally.Text(WallsUpright(lane))}" + (tally.Blocked > 0 ? $", {tally.Blocked} not counted (lines met {string.Join(", ", tally.Blockers.Distinct().ToArray())})" : ""));
            }
            run.Check("every lane got its shots, each line meeting only its lane's wall and plate",
                unfinished.Count == 0 && tallies.Values.All(t => t.Blocked == 0),
                string.Join("; ", unfinished.Concat(tallies.Where(kv => kv.Value.Blocked > 0).Select(kv => $"{kv.Key}: {kv.Value.Blocked} lines met {string.Join(", ", kv.Value.Blockers.Distinct().ToArray())}")).ToArray()));
            var c = tallies["control"];
            run.Check("no wall: the shots hit the plate (at least 90 %)", c.Shots > 0 && c.Through * 10 >= c.Shots * 9, c.Text(true));
            var said = new Dictionary<string, string>
            {
                { "front", "a flat mesh of one face, shot on its face, stops every shot" },
                { "closedMesh", "a closed box mesh 2 cm thick stops every shot" },
                { "box", "a Box Collider 2 cm thick stops every shot" },
                { "chunkAbove", "a chunk of one face, shot from above, stops every shot" },
            };
            foreach (var lane in WallsStop)
                run.Check(said[lane], tallies[lane].Shots > 0 && tallies[lane].Through == 0, tallies[lane].Text(WallsUpright(lane)));
            var named = new Dictionary<string, string>
            {
                { "back", "a flat mesh of one face, shot on its back" },
                { "chunkBelow", "a chunk of one face, shot from below, the plate a meter above it" },
                { "both", "a flat mesh with faces both ways at the same place" },
                { "bothBulge", "a bulged terrain-like wall with faces both ways" },
                { "bothChunk", "a chunk with faces both ways, shot from above" },
            };
            // a face stops shots on its front only: measured 16 of 16 through on fb4d536 for both, checked here as most of them
            foreach (var lane in new[] { "back", "chunkBelow" })
                run.Check($"{named[lane]}: the shots get through (at least 90 %)", tallies[lane].Shots > 0 && tallies[lane].Through * 10 >= tallies[lane].Shots * 9, tallies[lane].Text(WallsUpright(lane)));
            foreach (var lane in WallsMeasured)
                run.Log($"measured: {named[lane]}: {tallies[lane].Text(WallsUpright(lane))}");
            yield return run.Picture("lanes", new Vector3(4f, 2.5f, -3f), new Vector3(4f, 0.8f, 5f), 75f);
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            yield return run.ReturnToHub();
        }
    }
}
