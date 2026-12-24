// The suite "levels-facing": which way the game's steel must be turned, placed as a plain item (a TubeKit Spawn of kind
// Item, not a course target), to fall to a shot from the shooter's side. On "Test Facing" of package_walls
// (make_package_walls.py): the 20 and 30 cm plates, the classic and mini poppers, and the pepper and mini pepper, each
// placed twice, its local forward away from the shooter and toward it. Each is shot from 4 m in front at the center of
// its steel's collider (the part that swings), up to four times. A shot fells it when the game's PopTarget scores it (the plain kinds have none), or
// any part of it turns past 30°, read every 20 ms through 2 s (the plain kinds stand up again by themselves). Each
// kind's parts, the line fired, and the point it meets in the item's space are logged.
//   checked: every item is placed and stands, every shot's line meets its item first, and the classic popper falls to
//   a shot on its front and not on its back. Nothing else is asked: the rest is logged
//   measured and logged: "<item>: falls when its local forward points toward | away from the shooter"
//
// Known facts, from the parts and lines this suite logged (run of 2026-12-23), not chased further:
//   - Target_PopSteelClassicNoReset is the only one of the six with a PopTarget (on its swinging part). It falls to one
//     9 mm hit on its front, and only counts hits on its back. ItemSpawnKind.ShotFrom draws its arrow, the only one
//   - the five plain kinds (both plates, the mini popper, the pepper popper, the mini pepper popper) have no PopTarget.
//     The whole item is a loose rigidbody (root Rigidbody, OverrideMassWhenHeld), and the steel a hinged part with
//     Interactable, Throwable, and grab points: a prop to pick up, which counts no hits
//   - a plain plate hit on its back turns 18° (20 cm) or 24° (30 cm) and swings back up; hit on its front it does not
//     turn. One 9 mm hit felled neither, and nor did four
//   - the plain pepper popper, hit at the middle of its steel on either side, did not turn (it fell once, toward the
//     shooter, on an earlier run aimed 12 cm below its top)
//   - the minis are not measured: as their root is a rigidbody, every collider counts as on a moving part, and the aim
//     went to the base, which the shots met
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.levels:levels-facing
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
        // the IDs as the game's content listing has them (make_package_walls.py): the classic popper is there only as NoReset
        static readonly string[] FacingItems = { "Target_PopSteelPlate20cm", "Target_PopSteelPlate30cm", "Target_PopSteelClassicNoReset", "Target_PopSteelClassicMini", "Target_PopSteelPepper", "Target_PopSteelPepperMini" };

        void AddFeatureSuites_Facing()
        {
            if (!Mod.SelfTest.Requested) return;
            // levels-walls shares the package: whichever comes first loads it
            if (WallsFile == null)
            {
                WallsItems = Mod.Items.LoadPackage("package_walls");
                WallsFile = Mod.Levels.AddPackage(WallsItems);
            }
            Mod.SelfTest.Suite("levels-facing", Facing, new SelfTestOptions { TimeLimitSeconds = 600f });
        }

        /// <summary>
        /// the level's log names a spawn's ID it could not place (the spawns feature's line, as the suite levels-spawns
        /// reads it): the game has no such item
        /// </summary>
        static bool FacingUnknown(List<string> log, string item)
        {
            var whole = new System.Text.RegularExpressions.Regex("Item/" + item + "(?![A-Za-z0-9_])");
            lock (log) return log.Exists(l => whole.IsMatch(l) && l.IndexOf("spawn", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static string FacingPath(Transform root, Transform t)
        {
            var names = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) names.Add(x.name);
            names.Add(root.name);
            names.Reverse();
            return string.Join("/", names.ToArray());
        }

        IEnumerator Facing(SelfTestRun run)
        {
            var log = new List<string>();
            // TubeKit's own lines go to BepInEx's log
            var listener = new LogLines(log);
            BepInEx.Logging.Logger.Listeners.Add(listener);
            try { yield return FacingRun(run, log); }
            finally { BepInEx.Logging.Logger.Listeners.Remove(listener); }
        }

        IEnumerator FacingRun(SelfTestRun run, List<string> log)
        {
            run.Stage("the Hub", 400f);
            yield return run.WaitForHub();
            var level = WallsFile != null ? WallsFile.Level("Facing") : null;
            if (!run.Check("the facing level was read", level != null, WallsFile != null ? WallsFile.Status.ToString() : "no package")) yield break;
            run.Stage("inside Test Facing", 400f);
            yield return run.LoadLevel(level.ContentId, 300f);
            yield return Until(() => level.IsBuilt || level.FailReason != null, 30f);
            if (!run.Check("Test Facing is built", level.IsBuilt, level.FailReason ?? "")) yield break;
            // the items: by their place, x -5 to 5 in the order the package writes them
            var found = new Dictionary<int, GameObject>();
            float waited = 0f;
            while (true)
            {
                found.Clear();
                foreach (var r in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsSortMode.None))
                {
                    string id = null;
                    try { id = r.ItemDef.RefId; } catch (Exception) { }
                    if (id == null || !FacingItems.Any(f => id == "extref://footlong.base/Item/" + f)) continue;
                    int slot = Mathf.RoundToInt((r.transform.position.x + 11f) / 2f);
                    if (slot >= 0 && slot < FacingItems.Length * 2 && Mathf.Abs(r.transform.position.z - 5f) < 1.5f && !found.ContainsKey(slot)) found[slot] = r.gameObject;
                }
                if ((found.Count == FacingItems.Length * 2 && waited >= 3f) || waited >= 15f) break;
                yield return run.WaitGame(0.5f);
                waited += 0.5f;
            }
            var bad = new List<string>();
            for (int slot = 0; slot < FacingItems.Length * 2; slot++)
            {
                string what = $"{FacingItems[slot / 2]} with its forward {(slot % 2 == 0 ? "away from" : "toward")} the shooter";
                if (!found.TryGetValue(slot, out var g))
                {
                    bad.Add(what + (FacingUnknown(log, FacingItems[slot / 2]) ? ": the game has no such item (the level's log names it)" : ": not placed where the package puts it (it moved, or the spawn failed)"));
                }
                else if (Vector3.Angle(g.transform.up, Vector3.up) > 25f) bad.Add($"{what}: fallen before a shot (tilted {Vector3.Angle(g.transform.up, Vector3.up):0}°)");
            }
            if (!run.Check("every item is placed and stands", bad.Count == 0, bad.Count == 0 ? found.Count + " items" : string.Join("; ", bad.ToArray())))
            {
                yield return run.Picture("items", new Vector3(0f, 2.5f, -4f), new Vector3(0f, 0.6f, 5f), 80f);
                yield return run.ReturnToHub();
                yield break;
            }
            yield return CourseArm(run);
            if (!run.Check("the gun is armed", CourseGun != null, ""))
            {
                yield return run.ReturnToHub();
                yield break;
            }
            var falls = new bool[FacingItems.Length * 2];
            var took = new int[falls.Length];
            var blocked = new List<string>();
            int sinceArm = 0;
            for (int slot = 0; slot < falls.Length; slot++)
            {
                var g = found[slot];
                string what = $"{FacingItems[slot / 2]} with its forward {(slot % 2 == 0 ? "away from" : "toward")} the shooter";
                var pop = g.GetComponentInChildren<PopTarget>(true);
                // what the placed item is made of, once a kind: each object by its path, with its parts
                if (slot % 2 == 0)
                    foreach (var tr in g.GetComponentsInChildren<Transform>(true))
                        run.Log($"parts of {FacingItems[slot / 2]}: {FacingPath(g.transform, tr)}: {string.Join(", ", tr.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name).ToArray())}");
                // the steel itself: a collider on a part that swings (it has a rigidbody), the largest if more than one.
                // With none, the highest solid collider of the item
                var solid = g.GetComponentsInChildren<Collider>(true).Where(c => c.enabled && !c.isTrigger).ToList();
                var plate = solid.Where(c => c.attachedRigidbody != null).OrderByDescending(c => c.bounds.size.sqrMagnitude).FirstOrDefault()
                    ?? solid.OrderByDescending(c => c.bounds.max.y).FirstOrDefault();
                if (plate == null) { blocked.Add($"{what}: no solid collider"); continue; }
                var moving = g.GetComponentsInChildren<Transform>(true);
                var aim = plate.bounds.center;
                var from = new Vector3(aim.x, aim.y, 1f);
                var line = (aim - from).normalized;
                run.Log($"{what}: aims at {FacingPath(g.transform, plate.transform)} ({plate.GetType().Name}{(plate.attachedRigidbody != null ? ", on the rigidbody of " + plate.attachedRigidbody.name : ", on no rigidbody")}), its center {aim}; a PopTarget {(pop != null ? "on " + FacingPath(g.transform, pop.transform) : "nowhere")}");
                // up to four shots: one 9 mm hit should do, the rest say what it took
                for (int shot = 1; shot <= 4 && !falls[slot]; shot++)
                {
                    if (CourseGun == null || sinceArm >= 14) { yield return CourseArm(run); sinceArm = 0; }
                    if (CourseGun == null) { blocked.Add(what + ": the gun could not be armed again"); break; }
                    Physics.SyncTransforms();
                    string met = "nothing";
                    if (Physics.Raycast(from + line * 0.7f, line, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        // which side of the item the shot meets: the side its forward points to, or its back
                        string side = Vector3.Dot(hit.normal, g.transform.forward) > 0f ? "the side its forward points to" : "its back";
                        met = $"{hit.collider.name} ({FacingPath(g.transform, hit.collider.transform)}) on {side}, at {g.transform.InverseTransformPoint(hit.point)} in the item's space";
                        if (hit.collider.GetComponentInParent<SerializableObjectRoot>()?.gameObject != g && shot == 1) blocked.Add($"{what}: the line meets {hit.collider.name}, not the item");
                    }
                    else if (shot == 1) blocked.Add(what + ": the line meets nothing");
                    if (shot == 1) run.Log($"{what}: the line starts at {from + line * 0.7f}, goes {line}, and meets {met} first");
                    int hitsBefore = pop != null ? pop.hits : 0;
                    var start = moving.Select(t => t != null ? t.rotation : Quaternion.identity).ToArray();
                    yield return CourseShoot(run, aim, $"{what}, shot {shot}", from);
                    sinceArm++;
                    // the largest turn of any part of the item from where it stood, and the game's PopTarget when it has
                    // one, read through 2 s: a plain kind stands up again by itself, so the fall is caught while it lasts
                    float most = 0f;
                    bool scored = false;
                    for (float t = 0f; t < 2f; t += 0.02f)
                    {
                        for (int k = 0; k < moving.Length; k++)
                            if (moving[k] != null) most = Mathf.Max(most, Quaternion.Angle(moving[k].rotation, start[k]));
                        if (pop != null) scored |= pop.scored;
                        yield return run.WaitGame(0.02f);
                    }
                    falls[slot] = scored || most > 30f;
                    took[slot] = shot;
                    run.Log($"{what}, shot {shot}: the line meets {met} first; {(pop != null ? $"the PopTarget's hits {hitsBefore} then {pop.hits}, scored {scored}" : "no PopTarget")}, a part turned at most {most:0}°, {(falls[slot] ? "fell" : "stood")}");
                }
            }
            run.Check("every shot's line meets its item first", blocked.Count == 0, string.Join("; ", blocked.ToArray()));
            for (int i = 0; i < FacingItems.Length; i++)
            {
                bool away = falls[i * 2], toward = falls[i * 2 + 1];
                if (FacingItems[i] == "Target_PopSteelClassicNoReset")
                    run.Check("the classic popper falls to a shot on its front and not on its back", toward && !away, $"away {away}, toward {toward}");
                string rule = away && toward ? "toward or away from the shooter (both)" : toward ? "toward the shooter" : away ? "away from the shooter" : "neither (it did not fall to 4 shots)";
                string shots = (away ? $", {took[i * 2]} shot(s) away" : "") + (toward ? $", {took[i * 2 + 1]} shot(s) toward" : "");
                run.Log($"measured: {FacingItems[i]}: falls when its local forward points {rule}{shots}");
            }
            yield return run.Picture("items", new Vector3(0f, 2.5f, -4f), new Vector3(0f, 0.6f, 5f), 80f);
            if (CourseGun != null) UnityEngine.Object.Destroy(CourseGun);
            if (CourseMag != null) UnityEngine.Object.Destroy(CourseMag);
            yield return run.ReturnToHub();
        }
    }
}
