// The scene's save for the levels suites that save a vault scene (levels-spawns, levels-enemies). Left out of a release
// build.
using System;
using System.Collections.Generic;
using Footlong.Serialization;
using TubeKit;
using UnityEngine;

namespace TubeKitLevelsTest
{
    internal static class SceneSaves
    {
        // ---- the scene's save. Game build v200609's own ObjectSerialization.SaveSceneState throws NullReferenceException
        // when the scene holds at least one object it saves: it serializes each compound with no root and reads that null root
        // before its fallback, in the game's own code, so the vault's scene save fails on Quest too. With nothing to save it
        // returns an empty save. The scene's loose items saved compound by compound with their roots (SaveObjectStates, the
        // path the Hub's loose-item store and RETUBED's save probe take) still works, through the same
        // SerializeObjectsInternal and TubeKit's guards. A save with a root stores each object's pose relative to that root,
        // so each compound's poses are turned back into the world's, as the scene save writes them and the scene load reads them

        /// <summary>the objects SaveSceneState saves: enabled save components, active, not in storage, not held or worn</summary>
        internal static List<SerializableObjectRoot> Saveable()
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
        internal static SavedSceneState Game(out string thrown, out int saveable)
        {
            thrown = null;
            saveable = Saveable().Count;
            try { return ObjectSerialization.SaveSceneState(); }
            catch (Exception e) { thrown = e.GetType().Name; return null; }
        }

        /// <summary>the scene's loose items saved as SaveSceneState picks them, each compound once with its root, in world poses</summary>
        internal static SavedSceneState ByRoots()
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
        internal static void Throws(SelfTestRun run, string thrown, SavedSceneState state, int saveable)
        {
            if (saveable > 0)
                run.Check($"with {saveable} object(s) to save in the scene, the game's own scene save throws NullReferenceException, as game build v200609's does (when a game update fixes it, this check fails and says so)",
                          thrown == "NullReferenceException", thrown != null ? "threw " + thrown : state != null ? "it returned " + state.ObjectsInScene.Count + " group(s): the game fixed it" : "it returned nothing");
            else
                run.Check("with no object to save in the scene, the game's own scene save returns an empty save", thrown == null && state != null && state.ObjectsInScene.Count == 0,
                          thrown != null ? "threw " + thrown : state != null ? state.ObjectsInScene.Count + " group(s)" : "it returned nothing");
        }

        /// <summary>
        /// ByRoots with TubeKit's rule for level enemies around it, as TubeKit puts it around the game's scene save (its
        /// prefix and finalizer on SaveSceneState, EnemiesGame.BeforeSave and AfterSave): their save components off for
        /// the save and back on after it. Null with why when TubeKit has no such rule
        /// </summary>
        internal static SavedSceneState ByRootsWithEnemyRule(out string why)
        {
            why = null;
            var t = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.EnemiesGame");
            const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var before = t?.GetMethod("BeforeSave", any);
            var after = t?.GetMethod("AfterSave", any);
            if (before == null || after == null) { why = "TubeKit's EnemiesGame.BeforeSave or AfterSave is missing"; return null; }
            before.Invoke(null, null);
            try { return ByRoots(); }
            finally { after.Invoke(null, new object[] { null }); }
        }
    }
}
