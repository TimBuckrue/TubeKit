// Spawning, placing, and clearing the mods' VendO items. One set of patches for every mod, from the original mod's
// VendoFlinger (BeforeSpawnItemAsync, BeforeSpawnItem, SpawnRoutine, Place, AfterClearEverything).
//
// Game side (v200596):
//   Footlong.Items.SpawnItemAsync(ItemDef, Vector3, Quaternion) -> Awaitable<GameObject>   what the VendO awaits
//   Footlong.Items.SpawnItem(ItemDef, Vector3, Quaternion) -> GameObject                     the same, at once
//   Footlong.Items.ClearUnequippedItems()                                                    the wrist menu's Clear Everything
//   CompoundBodyUtility.IsPlayerWearingOrHoldingObject(GameObject)                           held, directly or on a held gun
//   Footlong.Vendo.SpawnPosition                                                              where the VendO puts items
// The prefixes answer only for TubeKit's ItemDefs and let every other item through untouched.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class VendoSpawning
    {
        internal const float TimeLimit = 60f;
        internal static string LastPlacement = "";

        // ------------------------------------------------------------------------------------------------ patches
        static bool BeforeSpawnItemAsync(ItemDef item, Vector3 position, Quaternion rotation, ref Awaitable<GameObject> __result)
        {
            VendoBackend.ItemState s;
            try
            {
                if (item == null) return true;
                // a mod round spawns from its prefab entry, the game's own way (ejection and saves too)
                if (TemplateDefs.IsRound(item)) return true;
                if (!VendoBackend.ByDef.TryGetValue(item, out s)) return BeforeTemplateAsync(item, position, rotation, ref __result);
            }
            catch (Exception) { return true; }
            try
            {
                var src = new AwaitableCompletionSource<GameObject>();
                __result = src.Awaitable;
                Start(s, position, rotation, go =>
                {
                    try { src.SetResult(go); }
                    catch (Exception e) { s.Mod.Log.Warning($"Handing {s.Item.Definition.Name} to the VendO failed: {e.Message}"); }
                });
                return false;
            }
            catch (Exception e)
            {
                Safe.Report(s.Mod.Log, "spawning " + s.Item.Definition.Name, e);
                return true;
            }
        }

        static bool BeforeSpawnItem(ItemDef item, Vector3 position, Quaternion rotation, ref GameObject __result)
        {
            VendoBackend.ItemState s;
            try
            {
                if (item == null || TemplateDefs.IsRound(item)) return true;
                if (!VendoBackend.ByDef.TryGetValue(item, out s)) return BeforeTemplate(item, position, rotation, ref __result);
            }
            catch (Exception) { return true; }
            __result = SpawnNow(s, position, rotation);
            return false;
        }

        /// <summary>a mod's magazine or gun of a template kind the VendO does not list: TubeKit makes the copy all the same</summary>
        static bool BeforeTemplate(ItemDef item, Vector3 position, Quaternion rotation, ref GameObject __result)
        {
            var t = TemplateDefs.SpawnedByCopy(item);
            if (t == null) return true;
            __result = TemplateCopy.SpawnNow(t, position, rotation, out var why);
            if (__result == null) t.Mod.Log.Error($"{t.What} could not be spawned: {Plain(why)}.");
            return false;
        }

        static bool BeforeTemplateAsync(ItemDef item, Vector3 position, Quaternion rotation, ref Awaitable<GameObject> __result)
        {
            var t = TemplateDefs.SpawnedByCopy(item);
            if (t == null) return true;
            var src = new AwaitableCompletionSource<GameObject>();
            __result = src.Awaitable;
            Host.Run(TemplateCopy.Spawn(t, position, rotation, false, (go, why) =>
            {
                if (go == null) t.Mod.Log.Error($"{t.What} could not be spawned: {Plain(why)}.");
                try { src.SetResult(go); }
                catch (Exception e) { t.Mod.Log.Warning($"Handing {t.What} to the game failed: {e.Message}"); }
            }));
            return false;
        }

        static string Plain(string why) => VendoBackend.Plain(why ?? "it was not made");

        static void AfterClearEverything()
        {
            int removed = 0;
            foreach (var mod in TubeMod.All)
                foreach (var item in mod.Vendo.Items)
                {
                    if (item.Definition.ClearEverything != ClearRule.RemoveUnlessHeld) continue;
                    foreach (var go in item.Live)
                    {
                        bool held = Safe.Run(mod.Log, "Clear Everything for " + item.Definition.Name, () => Held(go), true);
                        if (held) continue;
                        if (Safe.Run(mod.Log, "Clear Everything for " + item.Definition.Name, () => UnityEngine.Object.Destroy(go))) removed++;
                    }
                }
            if (removed > 0) KitLog.Detail($"Clear Everything removed {removed} mod items");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Held(GameObject go) => go != null && CompoundBodyUtility.IsPlayerWearingOrHoldingObject(go);

        /// <summary>true while the game restores saved objects (ObjectSerialization.RestoreObjects)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool Restoring()
        {
            try { return Footlong.Serialization.ObjectSerialization.IsDeserializing; }
            catch (Exception) { return false; }
        }

        /// <summary>from VendoBoot: patches every method once, for every mod. Throws when one is missing</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Patch(HarmonyLib.Harmony h)
        {
            var async = HarmonyLib.AccessTools.Method(typeof(Items), nameof(Items.SpawnItemAsync), new[] { typeof(ItemDef), typeof(Vector3), typeof(Quaternion) });
            var sync = HarmonyLib.AccessTools.Method(typeof(Items), nameof(Items.SpawnItem), new[] { typeof(ItemDef), typeof(Vector3), typeof(Quaternion) });
            var clear = HarmonyLib.AccessTools.Method(typeof(Items), nameof(Items.ClearUnequippedItems));
            if (async == null) throw new MissingMethodException("Footlong.Items", "SpawnItemAsync");
            if (sync == null) throw new MissingMethodException("Footlong.Items", "SpawnItem");
            if (clear == null) throw new MissingMethodException("Footlong.Items", "ClearUnequippedItems");
            h.Patch(async, prefix: new HarmonyLib.HarmonyMethod(typeof(VendoSpawning), nameof(BeforeSpawnItemAsync)));
            h.Patch(sync, prefix: new HarmonyLib.HarmonyMethod(typeof(VendoSpawning), nameof(BeforeSpawnItem)));
            h.Patch(clear, postfix: new HarmonyLib.HarmonyMethod(typeof(VendoSpawning), nameof(AfterClearEverything)));
        }

        // ------------------------------------------------------------------------------------------------ the spawn
        /// <summary>
        /// runs the mod's spawn routine on TubeKit's host. done gets the object, or null on a failure (one error line in
        /// the mod's log), as the game's own failed spawns give the VendO
        /// </summary>
        internal static void Start(VendoBackend.ItemState s, Vector3 pos, Quaternion rot, Action<GameObject> done)
        {
            var req = new VendoSpawnRequest(s.Item, pos, rot, false);
            if (s.Mod.Status.State == FeatureState.Off)
            {
                req.Fail("the mod is off");
                Finish(s, req, done);
                return;
            }
            Host.Run(Drive(s, req, done));
        }

        static IEnumerator Drive(VendoBackend.ItemState s, VendoSpawnRequest req, Action<GameObject> done)
        {
            var name = s.Item.Definition.Name;
            bool ended = false;
            IEnumerator routine = null;
            Safe.Run(s.Mod.Log, "the spawn routine of " + name, () => routine = s.Item.Definition.Spawn(req));
            Coroutine c = null;
            if (routine != null)
                c = Host.Run(Ended(Safe.Wrap(s.Mod.Log, "the spawn routine of " + name, routine, e => req.Fail(e.GetType().Name + ": " + e.Message)), () => ended = true));
            else ended = true;
            float t0 = Time.realtimeSinceStartup;
            while (!req.Finished && !ended && Time.realtimeSinceStartup - t0 < TimeLimit) yield return null;
            if (!req.Finished)
            {
                if (!ended && c != null && Host.Instance != null) Host.Instance.StopCoroutine(c);
                req.Fail(ended ? "its spawn routine ended without calling Done or Fail" : "the item was not made in time");
            }
            Finish(s, req, done);
        }

        static IEnumerator Ended(IEnumerator inner, Action ended)
        {
            yield return inner;
            ended();
        }

        /// <summary>Items.SpawnItem: the routine is run to its end at once. A wait it yields is skipped</summary>
        static GameObject SpawnNow(VendoBackend.ItemState s, Vector3 pos, Quaternion rot)
        {
            var req = new VendoSpawnRequest(s.Item, pos, rot, true);
            GameObject result = null;
            if (s.Mod.Status.State == FeatureState.Off) req.Fail("the mod is off");
            else
            {
                var name = s.Item.Definition.Name;
                IEnumerator routine = null;
                Safe.Run(s.Mod.Log, "the spawn routine of " + name, () => routine = s.Item.Definition.Spawn(req));
                if (routine != null)
                {
                    var r = RunToEnd(Safe.Wrap(s.Mod.Log, "the spawn routine of " + name, routine, e => req.Fail(e.GetType().Name + ": " + e.Message)), () => req.Finished);
                    if (!req.Finished) req.Fail(r ? "its spawn routine ended without calling Done or Fail" : "the item was not made in time");
                }
                else if (!req.Finished) req.Fail("its spawn routine is missing");
            }
            Finish(s, req, go => result = go);
            return result;
        }

        /// <summary>steps a routine and the routines it yields, with no frames between. False when it ran too long</summary>
        internal static bool RunToEnd(IEnumerator routine, Func<bool> stop)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            int steps = 0;
            while (stack.Count > 0)
            {
                if (stop()) return true;
                if (++steps > 100000) return false;
                var top = stack.Peek();
                if (!top.MoveNext()) { stack.Pop(); continue; }
                if (top.Current is IEnumerator nested) stack.Push(nested);
            }
            return true;
        }

        static void Finish(VendoBackend.ItemState s, VendoSpawnRequest req, Action<GameObject> done)
        {
            var item = s.Item;
            var go = req.Result;
            if (req.FailReason != null || go == null)
            {
                s.Mod.Log.Error($"{item.Definition.Name} could not be spawned: {(string.IsNullOrEmpty(req.FailReason) ? "its spawn routine gave no object" : req.FailReason)}.");
                Safe.Run(s.Mod.Log, "handing the failed spawn to the VendO", () => done(null));
                return;
            }
            // a save being restored puts the item where it was saved: no placing in front of a VendO
            if (item.Definition.Placement == VendoPlacement.InFrontOfVendo && !Restoring())
                Safe.Run(s.Mod.Log, "placing " + item.Definition.Name + " in front of the VendO", () => Place(go, req.Position, req.Rotation));
            // a built item: its switched-off save component, so saves and the RecyclR know it (BuiltRoots, saving stage 3)
            Safe.Run(s.Mod.Log, "giving " + item.Definition.Name + " its save component", () => BuiltRoots.Give(s, go));
            item.Track(go);
            item.Spawns++;
            s.Mod.Log.Debug($"{item.Definition.Name} spawned at {go.transform.position}." + (item.Definition.Placement == VendoPlacement.InFrontOfVendo ? " " + LastPlacement : ""));
            Safe.Run(s.Mod.Log, "a Spawned handler of " + item.Definition.Name, () => item.RaiseSpawned(go));
            Safe.Run(s.Mod.Log, "handing " + item.Definition.Name + " to the VendO", () => done(go));
        }

        // ------------------------------------------------------------------------------------------------ placing
        internal static float PlacedAlong;
        internal static bool PlacedOnGround;

        /// <summary>
        /// at a VendO (its spawn point within 1 m of the asked point): on the ground in front of it, facing its facing,
        /// clear of its colliders seen from above by 15 cm. Elsewhere: upright where asked
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Place(GameObject go, Vector3 pos, Quaternion rot)
        {
            var t = go.transform;
            var rb = go.GetComponent<Rigidbody>();
            Footlong.Vendo vendo = null;
            float best = 1f;
            foreach (var v in UnityEngine.Object.FindObjectsByType<Footlong.Vendo>(FindObjectsSortMode.None))
            {
                if (v == null || v.SpawnPosition == null) continue;
                float d = Vector3.Distance(v.SpawnPosition.position, pos);
                if (d < best) { best = d; vendo = v; }
            }
            var fwd = vendo != null ? vendo.transform.forward : rot * Vector3.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            fwd.Normalize();
            var up = Quaternion.LookRotation(fwd, Vector3.up);
            if (vendo == null)
            {
                Set(t, rb, pos, up);
                LastPlacement = "No VendO near: upright where asked.";
                PlacedOnGround = false;
                return;
            }
            var start = vendo.SpawnPosition.position;
            Set(t, rb, start, up);
            var tb = BoundsOf(go, rb);
            var vb = new Bounds(vendo.transform.position, Vector3.zero);
            bool any = false;
            // the VendO's spawn shelf slides out while its item spawner app is open and in again after: its colliders count
            // where they are and where they reach when fully out, so the shelf never strikes the item
            var shelf = ShelfReach(vendo, out Vector3 reach);
            foreach (var c in vendo.GetComponentsInChildren<Collider>(false))
            {
                if (c == null || c.isTrigger) continue;
                var cb = c.bounds;
                if (shelf != null && c.transform.IsChildOf(shelf)) { var moved = cb; moved.center += reach; cb.Encapsulate(moved); }
                if (!any) { vb = cb; any = true; }
                else vb.Encapsulate(cb);
            }
            // the first spot out from the spawn point that is clear of the VendO seen from above by 15 cm, has ground below,
            // and where the item, standing on that ground, overlaps nothing solid (the player's body, another item, a wall):
            // an overlap would push the item out and tip it over
            var player = Singleton<Player>.I != null ? Singleton<Player>.I.transform : null;
            float top = Mathf.Max(vendo.transform.position.y, start.y) + 1.5f;
            float along = 0f, ground = vendo.transform.position.y, firstAlong = -1f;
            bool found = false;
            string blocked = null;
            for (; along < 4f; along += 0.05f)
            {
                var c = tb.center + fwd * along;
                bool apartX = c.x - tb.extents.x > vb.max.x + 0.15f || c.x + tb.extents.x < vb.min.x - 0.15f;
                bool apartZ = c.z - tb.extents.z > vb.max.z + 0.15f || c.z + tb.extents.z < vb.min.z - 0.15f;
                if (any && !apartX && !apartZ) continue;
                if (firstAlong < 0f) firstAlong = along;
                var spot = start + fwd * along;
                found = Ground(spot, top, vendo.transform, t, player, out ground);
                if (!found) ground = vendo.transform.position.y;
                float lift = ground - tb.min.y + 0.01f;
                var center = c + Vector3.up * lift;
                var hit = Blocker(center, tb.extents, t);
                if (hit == null) break;
                blocked = hit.name;
            }
            if (along >= 4f)
            {
                along = firstAlong < 0f ? 0f : firstAlong;     // nothing clear within 4 m: the first spot clear of the VendO
                found = Ground(start + fwd * along, top, vendo.transform, t, player, out ground);
                if (!found) ground = vendo.transform.position.y;
            }
            var final = start + fwd * along;
            Set(t, rb, new Vector3(final.x, start.y + ground - tb.min.y + 0.01f, final.z), up);
            PlacedAlong = along;
            PlacedOnGround = found;
            LastPlacement = $"In front of the VendO, {along:F2} m out from its spawn point, {(found ? $"on the ground at {ground:F2}" : "at the VendO's foot (no ground found)")}"
                            + (blocked != null && firstAlong >= 0f && along > firstAlong ? $", moved on past {blocked}" : "") + $", clear of the {LastShelf}.";
        }

        internal static string LastShelf = "";

        /// <summary>
        /// the VendO's spawn shelf (private _spawnShelfTrans) and the world offset from where it is now to fully out: it
        /// moves along its parent's forward by _spawnShelfExtendDistance from _spawnShelfInitialPos. Null when this game
        /// build has no such shelf
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Transform ShelfReach(Footlong.Vendo vendo, out Vector3 reach)
        {
            reach = Vector3.zero;
            try
            {
                const System.Reflection.BindingFlags f = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var t = typeof(Footlong.Vendo);
                var shelf = t.GetField("_spawnShelfTrans", f)?.GetValue(vendo) as Transform;
                var dist = t.GetField("_spawnShelfExtendDistance", f)?.GetValue(vendo);
                var init = t.GetField("_spawnShelfInitialPos", f)?.GetValue(vendo);
                if (shelf == null || !(dist is float d) || !(init is Vector3 i0)) { LastShelf = "VendO (no spawn shelf known)"; return null; }
                var full = i0 + Vector3.forward * d;
                var local = full - shelf.localPosition;
                reach = shelf.parent != null ? shelf.parent.TransformVector(local) : local;
                LastShelf = $"spawn shelf fully out ({reach.magnitude:F2} m from where it was)";
                return shelf;
            }
            catch (Exception e)
            {
                LastShelf = "VendO (its spawn shelf could not be read: " + e.Message + ")";
                return null;
            }
        }

        /// <summary>the highest solid, still surface below the spot: not the VendO, the item, the player, or a loose item</summary>
        static bool Ground(Vector3 spot, float top, Transform vendo, Transform item, Transform player, out float ground)
        {
            ground = 0f;
            bool found = false;
            foreach (var h in Physics.RaycastAll(new Vector3(spot.x, top, spot.z), Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                var c = h.collider;
                if (c == null || c.transform.IsChildOf(vendo) || c.transform.IsChildOf(item) || c is CharacterController) continue;
                if (player != null && c.transform.IsChildOf(player)) continue;
                if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) continue;
                if (!found || h.point.y > ground) { ground = h.point.y; found = true; }
            }
            return found;
        }

        /// <summary>a solid collider (not the item's own) inside the item's box, shrunk 2 cm so the ground it stands on does not count</summary>
        static Collider Blocker(Vector3 center, Vector3 extents, Transform item)
        {
            var half = new Vector3(Mathf.Max(0.005f, extents.x - 0.02f), Mathf.Max(0.005f, extents.y - 0.02f), Mathf.Max(0.005f, extents.z - 0.02f));
            foreach (var c in Physics.OverlapBox(center, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                if (c != null && !c.transform.IsChildOf(item)) return c;
            return null;
        }

        static void Set(Transform t, Rigidbody rb, Vector3 p, Quaternion q)
        {
            t.SetPositionAndRotation(p, q);
            if (rb != null)
            {
                rb.position = p;
                rb.rotation = q;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
            Physics.SyncTransforms();
        }

        /// <summary>the solid colliders of the object (of its body when it has one), else its renderers, in world space</summary>
        internal static Bounds BoundsOf(GameObject go, Rigidbody rb)
        {
            bool any = false;
            var b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var c in go.GetComponentsInChildren<Collider>(false))
            {
                if (c == null || c.isTrigger || (rb != null && c.attachedRigidbody != rb)) continue;
                if (!any) { b = c.bounds; any = true; }
                else b.Encapsulate(c.bounds);
            }
            if (any) return b;
            foreach (var r in go.GetComponentsInChildren<Renderer>(false))
            {
                if (r == null) continue;
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }
    }
}
