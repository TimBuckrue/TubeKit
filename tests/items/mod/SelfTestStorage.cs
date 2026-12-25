// The self-test suite "items", its storage stage (called from SelfTestItems.cs): the package's rail light, which copies
// the game laser's grip, in the player's storage as the game's own laser:
//   - the laser, spawned as the control, is storable. The light has a Storable whose definition has the laser's pocket
//     size, grid size, harness, and view axis, no spawn lock on its own, and the laser's way out of storage by a grip;
//   - stored in one of the player's own pockets as a hand stores on letting go over it (Pocket.CanStore, then Store),
//     found there, and while it is there a save of the player holds that pocket as empty, a save of the item alone is
//     nothing, and neither that save nor a save of the scene names a content ID of this mod. The game's own scene save
//     throws in v200609, which one check states, and the scene is then saved compound by compound with its roots;
//   - taken out again by a hand (Pocket.GrabbedPocket), by its grip;
//   - the nodes its toggle shows (the lens glow, the beam) carry the game's HideInProxyRenderer, and stored while lit,
//     the pocket's picture has the light's body and none of its glow;
//   - in a storage grid of the level when it has one, the same: stored, saved with no contents, taken out;
//   - on a gun's rail, the gun's own storage questions read it without an error (a compound body's children).
// The game's classes are named here only to look at what TubeKit built. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitItemsTest
{
    public partial class ItemsTestMod
    {
        IEnumerator Storage(SelfTestRun run, ItemSpec lightSpec, Vector3 front, Vector3 fwd, GameObject gun, AttachmentMount mount)
        {
            run.Stage("the player's storage", 180f);
            var player = Singleton<Player>.I;
            var hand = player != null ? player.RightInteractionHand : null;
            string cid = Mod.ContentId("Item", "TestRailLight");
            string ours = cid.Substring(0, cid.LastIndexOf("/Item/", StringComparison.Ordinal) + 1);

            // the control: the game's own laser
            GameObject laser = null;
            yield return run.Spawn("extref://footlong.base/Laser_Nstar", front + fwd * 0.1f + Vector3.up * 0.3f, g => laser = g, 60f);
            var ls = laser != null ? laser.GetComponent<Storable>() : null;
            var lthr = laser != null ? laser.GetComponent<Throwable>() : null;
            run.Check("control: the game's laser is storable, with a storage definition", ls != null && ls.Def != null && lthr != null,
                      ls == null ? "no Storable" : Describe(ls));
            if (ls != null) run.Log($"the game's laser: {Describe(ls)}; grip out of storage {(lthr != null && lthr.preferredGrabPoint != null ? lthr.preferredGrabPoint.name : "none")}");

            var lit = Mod.Items.Build(lightSpec, front + fwd * 0.3f + Vector3.up * 0.2f, Quaternion.LookRotation(fwd));
            yield return run.WaitGame(0.3f);
            var s = lit != null ? lit.Root.GetComponent<Storable>() : null;
            var thr = lit != null ? lit.Root.GetComponent<Throwable>() : null;
            var inter = lit != null ? lit.Root.GetComponent<Interactable>() : null;
            run.Check("the rail light has a Storable with a storage definition, and is not a saved object",
                      s != null && s.Def != null && s.Def.Item != null && lit.Root.GetComponentInChildren<SerializableObjectRoot>(true) == null,
                      s == null ? "no Storable" : Describe(s));
            if (s == null || s.Def == null || ls == null || ls.Def == null || thr == null || inter == null)
            {
                lit?.Destroy();
                if (laser != null) Destroy(laser);
                yield break;
            }
            run.Check("stored as the game's laser: pockets allowed, the pocket size, the grid size, the harness, the view axis",
                      s.GetAllowPocket() == ls.GetAllowPocket() && s.GetPocketSize() == ls.GetPocketSize() && s.GetGridSize() == ls.GetGridSize() &&
                      s.Def.AllowHarness == ls.Def.AllowHarness && s.Def.ForceFaceForwardInGrid == ls.Def.ForceFaceForwardInGrid && s.GetGridFlatAxis() == ls.GetGridFlatAxis(),
                      $"ours {Describe(s)}; the laser's {Describe(ls)}");
            run.Check("no spawn lock on its own: the lock hands out a copy made through a save", !s.CanSpawnLock(), $"CanSpawnLock {s.CanSpawnLock()}");
            run.Check("taken out of storage by a grip when the laser is: the copy of the laser's",
                      (thr.preferredGrabPoint != null) == (lthr.preferredGrabPoint != null) && (thr.preferredGrabPoint == null || inter.GrabPoints.Contains(thr.preferredGrabPoint)),
                      $"ours {(thr.preferredGrabPoint != null ? thr.preferredGrabPoint.name : "none")}, the laser's {(lthr.preferredGrabPoint != null ? lthr.preferredGrabPoint.name : "none")}");

            // ---- one of the player's own pockets that takes the laser
            Pocket pocket = null;
            List<Pocket> all = new List<Pocket>();
            try { all = player.pockets.AllPockets().Where(p => p != null).ToList(); } catch (Exception e) { run.Log("the player's pockets: " + e.Message); }
            pocket = all.FirstOrDefault(p => !p.virtualPocket && p.isActiveAndEnabled && !p.Occupied && p.CanStore(ls) && p.CanStore(s));
            run.Check("a pocket of the player's takes the laser and the light", pocket != null,
                      $"{all.Count} pocket(s): " + string.Join(", ", all.Select(p => $"{p.name} {p.size}{(p.Occupied ? " full" : "")}{(p.isActiveAndEnabled ? "" : " off")} laser {p.CanStore(ls)} light {p.CanStore(s)}").ToArray()));
            if (pocket != null && hand != null)
            {
                run.Log($"the pocket {pocket.name}: size {pocket.size}, tag {pocket.tag}");
                // as a hand stores on letting go over a pocket (InteractionHand: CanStore, then Store with the player's input)
                try { hand.ForceGrab(inter, thr.preferredGrabPoint ?? inter.GrabPoints.FirstOrDefault()); } catch (Exception e) { run.Log("ForceGrab: " + e.Message); }
                yield return run.WaitGame(0.3f);
                bool held = hand.HoldingInteractable == inter;
                try { hand.ForceDrop(); } catch (Exception) { }
                bool can = pocket.CanStore(s);
                try { if (can) pocket.Store(s, true, false, true); } catch (Exception e) { run.Log("Store: " + e.Message); }
                yield return run.WaitGame(0.5f);
                run.Check("held, let go, and stored in the pocket: found there",
                          held && can && s.IsInStorage && ReferenceEquals(s.inStorage, pocket) && pocket.Occupied && pocket.GetMainStored() == s,
                          $"held {held}, CanStore {can}, in storage {s.IsInStorage}, the pocket holds {(pocket.GetMainStored() != null ? pocket.GetMainStored().name : "nothing")}");

                // saves while it is stored
                SavedPlayerState saved = null;
                CompoundObjectState alone = null;
                SavedSceneState scene = null;
                try { saved = player.SaveState(false); } catch (Exception e) { run.Log("Player.SaveState: " + e.Message); }
                try { alone = ObjectSerialization.SaveObjectState(lit.Root); } catch (Exception e) { run.Log("SaveObjectState: " + e.Message); }
                // the game's own scene save throws in v200609: the scene's compounds with their roots then
                scene = GameSceneSave(out string thrown, out int saveable);
                SceneSaveThrows(run, thrown, scene, saveable);
                if (scene == null) try { scene = SceneByRoots(); } catch (Exception e) { run.Log("the scene's save: " + e.Message); }
                var entry = saved?.Pockets?.FirstOrDefault(p => p != null && p.tag == pocket.tag);
                var named = Named(saved, ours).Concat(Named(scene, ours)).Distinct().ToList();
                run.Check("a save of the player while it is stored: the pocket is saved as empty, the item alone saves as nothing",
                          saved != null && entry != null && (entry.state == null || entry.state.contents == null) && alone == null,
                          saved == null ? "no save" : $"pocket entry {(entry == null ? "missing" : entry.state == null ? "no state" : entry.state.contents == null ? "empty" : "has contents")}, the item alone {(alone == null ? "nothing" : "saved")}");
                run.Check("no save names a content ID of this mod: the player's, the scene's", saved != null && scene != null && named.Count == 0,
                          named.Count == 0 ? $"none of {ours}" : string.Join(", ", named.Take(5).ToArray()));

                // taken out again by a hand
                try { pocket.GrabbedPocket(hand); } catch (Exception e) { run.Log("GrabbedPocket: " + e.Message); }
                yield return run.WaitGame(0.3f);
                run.Check("taken out of the pocket by the hand, by its grip",
                          !s.IsInStorage && !pocket.Occupied && lit.Root.activeInHierarchy && hand.HoldingInteractable == inter &&
                          (thr.preferredGrabPoint == null || hand.grabInfo.grabPoint == thr.preferredGrabPoint),
                          $"in storage {s.IsInStorage}, the pocket {(pocket.Occupied ? "full" : "empty")}, active {lit.Root.activeInHierarchy}, the hand holds {(hand.HoldingInteractable != null ? hand.HoldingInteractable.name : "nothing")} by {(hand.grabInfo.grabPoint != null ? hand.grabInfo.grabPoint.name : "no grip")}");
                try { hand.ForceDrop(); } catch (Exception) { }
                yield return run.WaitGame(0.3f);

                // switched on and stored again: the pocket's picture (made at store time) has the body, not the glow
                var hidden = lit.Root.GetComponentsInChildren<Renderer>(true).Where(r => Toggled(r.transform, lightSpec, lit.Root.transform)).ToList();
                var bare = hidden.Where(r => !UnderHide(r.transform, lit.Root.transform)).Select(r => r.name).ToList();
                run.Check("the nodes the toggle shows are under a HideInProxyRenderer", hidden.Count > 0 && bare.Count == 0,
                          hidden.Count == 0 ? "no renderer under a node the toggle shows" : bare.Count == 0 ? hidden.Count + " renderer(s), all hidden" : "not hidden: " + string.Join(", ", bare.ToArray()));
                bool lightOn = lit.SetToggle("Light", true);
                yield return null;
                bool stored = false;
                try { if (pocket.CanStore(s)) { pocket.Store(s, true, false, true); stored = true; } } catch (Exception e) { run.Log("Store, lit: " + e.Message); }
                yield return run.WaitGame(0.5f);
                var proxy = typeof(Pocket).GetField("proxyRenderer", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(pocket) as GameObject;
                var drawn = proxy != null ? proxy.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0];
                var glowMats = new HashSet<Material>(hidden.SelectMany(r => r.sharedMaterials).Where(m => m != null));
                int glow = drawn.Count(r => r.sharedMaterials.Any(m => m != null && glowMats.Contains(m)));
                run.Check("stored while lit: the pocket's picture shows the light without its glow or beam",
                          lightOn && stored && proxy != null && drawn.Length > 0 && glow == 0,
                          $"on {lightOn}, stored {stored}, picture {(proxy == null ? "none" : drawn.Length + " part(s)")}, glow parts {glow}");
                try { pocket.GrabbedPocket(hand); } catch (Exception e) { run.Log("GrabbedPocket, lit: " + e.Message); }
                yield return run.WaitGame(0.3f);
                try { hand.ForceDrop(); } catch (Exception) { }
                lit.SetToggle("Light", false);
                yield return run.WaitGame(0.3f);
            }

            // ---- a storage grid of the level, when it has one that takes the laser
            var grid = UnityEngine.Object.FindObjectsByType<GridStorage>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)
                .FirstOrDefault(g => g != null && g.isActiveAndEnabled && g.CanStore(ls, true) && g.CanStore(s, true));
            if (grid == null) run.Log("the level has no storage grid that takes the laser, so the grid is not tried.");
            else
            {
                try { grid.Store(s, false, true, true); } catch (Exception e) { run.Log("GridStorage.Store: " + e.Message); }
                yield return run.WaitGame(0.3f);
                bool inGrid = s.IsInStorage && ReferenceEquals(s.inStorage, grid);
                GridStorage.SavedState gs = null;
                try { gs = grid.SaveState(); } catch (Exception e) { run.Log("GridStorage.SaveState: " + e.Message); }
                var named = Named(gs, ours);
                run.Check($"stored in the grid {grid.name}, saved with no contents and no content ID of this mod",
                          inGrid && gs != null && gs.items != null && gs.items.All(i => i == null || i.contents == null || Named(i.contents, ours).Count == 0) && named.Count == 0,
                          $"in the grid {inGrid}, saved {(gs?.items == null ? "nothing" : gs.items.Count + " item(s)")}, names {named.Count}");
                try { if (s.IsInStorage) s.inStorage.Remove(s); } catch (Exception e) { run.Log("GridStorage.Remove: " + e.Message); }
                yield return run.WaitGame(0.3f);
                run.Check("taken out of the grid", !s.IsInStorage && lit.Root.activeInHierarchy, $"in storage {s.IsInStorage}, active {lit.Root.activeInHierarchy}");
            }

            // ---- on a gun's rail: the gun's storage questions read the light's definition without an error
            var att = lit.Root.GetComponent<Attachment>();
            if (gun != null && mount != null && att != null)
            {
                if (lit.Body != null) lit.Body.isKinematic = false;
                bool on = PutOnRail(lit.Root, att, mount, run);
                yield return null;
                yield return null;
                var vrb = lit.Root.GetComponent<VirtualRigidbody>();
                var cs = vrb != null && vrb.IsCompound && vrb.parent != null ? vrb.parent.storable : null;
                string answers = null, failed = null;
                try { if (cs != null) answers = $"pocket {cs.GetAllowPocket()} {cs.GetPocketSize()}, grid {cs.GetGridSize()}, spawn lock {cs.CanSpawnLock()}, harness {cs.CanHarness()}"; }
                catch (Exception e) { failed = e.GetType().Name + ": " + e.Message; }
                run.Check("on a gun's rail: the gun's storage reads the light without an error", on && cs != null && failed == null,
                          failed ?? (cs == null ? $"attached {on}, no compound storable" : answers));
                if (answers != null) run.Log("the gun with the light: " + answers);
                if (att.Attached) try { att.Detach(false); } catch (Exception e) { run.Log("Detach: " + e.Message); }
                yield return null;
            }
            lit.Destroy();
            if (laser != null) Destroy(laser);
            yield return null;
        }

        static string Describe(Storable s)
        {
            var d = s.Def;
            string def = d == null ? "no definition" : $"pocket {d.AllowPocket} {d.PocketSize}, spawn lock {d.AllowSpawnLock}, harness {d.AllowHarness}, grid {d.GridSize}, face forward {d.ForceFaceForwardInGrid}, view axis {(d.Item != null ? d.Item.ViewAxis.ToString() : "no item")}";
            var o = s.PocketOrigin;
            return def + (o == null ? "" : $", pocket origin {o.localPosition} {o.localRotation.eulerAngles}");
        }

        /// <summary>the transform is a node the spec shows by a toggle, or under one, below the root</summary>
        static bool Toggled(Transform t, ItemSpec spec, Transform root)
        {
            var names = new HashSet<string>(spec.Nodes.Where(n => n != null && n.ShowWhen != null).Select(n => n.Name));
            for (var x = t; x != null && x != root; x = x.parent) if (names.Contains(x.name)) return true;
            return false;
        }

        /// <summary>the transform or a parent below the root has a HideInProxyRenderer, as the game's picture maker checks</summary>
        static bool UnderHide(Transform t, Transform root)
        {
            for (var x = t; x != null && x != root; x = x.parent) if (x.GetComponent<HideInProxyRenderer>() != null) return true;
            return false;
        }

        /// <summary>every text in a save's object graph that starts with the prefix (a content ID of this mod)</summary>
        // ---- the scene's save. Game build v200609's own ObjectSerialization.SaveSceneState throws NullReferenceException
        // when the scene holds at least one object it saves: it serializes each compound with no root and reads that null root
        // before its fallback, in the game's own code, so the vault's scene save fails on Quest too. With nothing to save it
        // returns an empty save. The scene's loose items saved compound by compound with their roots (SaveObjectStates, the
        // path the Hub's loose-item store and RETUBED's save probe take) still works, through the same
        // SerializeObjectsInternal and TubeKit's guards. A save with a root stores each object's pose relative to that root,
        // so each compound's poses are turned back into the world's, as the scene save writes them and the scene load reads them

        /// <summary>the objects SaveSceneState saves: enabled save components, active, not in storage, not held or worn</summary>
        static List<SerializableObjectRoot> Saveable()
        {
            var list = new List<SerializableObjectRoot>();
            foreach (var x in UnityEngine.Object.FindObjectsByType<SerializableObjectRoot>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (x == null || !x.enabled || !x.gameObject.activeInHierarchy) continue;
                if (x.TryGetComponent<Footlong.Storable>(out var st) && st.IsInStorage) continue;
                if (Footlong.CompoundBodyUtility.IsPlayerWearingOrHoldingObject(x.gameObject)) continue;
                list.Add(x);
            }
            return list;
        }

        /// <summary>the game's own scene save: its state, or null with the exception's type name in thrown. saveable: how many objects it had to save</summary>
        static SavedSceneState GameSceneSave(out string thrown, out int saveable)
        {
            thrown = null;
            saveable = Saveable().Count;
            try { return ObjectSerialization.SaveSceneState(); }
            catch (Exception e) { thrown = e.GetType().Name; return null; }
        }

        /// <summary>the scene's loose items saved as SaveSceneState picks them, each compound once with its root, in world poses</summary>
        static SavedSceneState SceneByRoots()
        {
            var s = new SavedSceneState();
            if (Footlong.SceneSettings.Current != null && Footlong.SceneSettings.Current.SceneDef != null) s.SceneRef = Footlong.SceneSettings.Current.SceneDef.RefId;
            var done = new HashSet<GameObject>();
            foreach (var x in Saveable())
            {
                // one compound once: an item fixed onto another is saved with it
                var key = x.gameObject;
                if (x.TryGetComponent<Footlong.VirtualRigidbody>(out var vrb) && vrb.IsCompound && vrb.parent != null) key = vrb.parent.gameObject;
                if (!done.Add(key)) continue;
                var root = x.transform;
                foreach (var c in ObjectSerialization.SaveObjectStates(new List<GameObject> { x.gameObject }))
                {
                    if (c == null) continue;
                    foreach (var o in c.Objects)
                    {
                        var t = o.Transform;
                        t.Position = root.TransformPoint(t.Position);
                        t.Rotation = root.rotation * t.Rotation;
                        o.Transform = t;
                    }
                    s.ObjectsInScene.Add(c);
                }
            }
            return s;
        }

        /// <summary>
        /// the check every suite that saves a scene makes: with an object to save, the game's own scene save throws, as
        /// v200609's does, and with none it returns an empty save
        /// </summary>
        static void SceneSaveThrows(SelfTestRun run, string thrown, SavedSceneState state, int saveable)
        {
            if (saveable > 0)
                run.Check($"with {saveable} object(s) to save in the scene, the game's own scene save throws NullReferenceException, as game build v200609's does (when a game update fixes it, this check fails and says so)",
                          thrown == "NullReferenceException", thrown != null ? "threw " + thrown : state != null ? "it returned " + state.ObjectsInScene.Count + " group(s): the game fixed it" : "it returned nothing");
            else
                run.Check("with no object to save in the scene, the game's own scene save returns an empty save", thrown == null && state != null && state.ObjectsInScene.Count == 0,
                          thrown != null ? "threw " + thrown : state != null ? state.ObjectsInScene.Count + " group(s)" : "it returned nothing");
        }

        static List<string> Named(object save, string prefix)
        {
            var found = new List<string>();
            Walk(save, prefix, found, new HashSet<object>(new Same()), 0);
            return found;
        }

        static void Walk(object o, string prefix, List<string> found, HashSet<object> seen, int depth)
        {
            if (o == null || depth > 32) return;
            if (o is string text)
            {
                if (text.IndexOf(prefix, StringComparison.Ordinal) >= 0) found.Add(text);
                return;
            }
            var t = o.GetType();
            // a reference to a live object or asset, a type, or a handler is not save data
            if (t.IsPrimitive || t.IsEnum || o is UnityEngine.Object || o is Delegate || o is MemberInfo) return;
            if (!t.IsValueType && !seen.Add(o)) return;
            if (o is IEnumerable list)
            {
                foreach (var x in list) Walk(x, prefix, found, seen, depth + 1);
                return;
            }
            for (var x = t; x != null && x != typeof(object); x = x.BaseType)
                foreach (var f in x.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    Walk(f.GetValue(o), prefix, found, seen, depth + 1);
        }

        sealed class Same : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
