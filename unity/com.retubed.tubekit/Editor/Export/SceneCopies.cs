// A copy of an item in the open scenes with changes its prefab does not have. The build reads the prefab, so an edit made
// on the copy is not in the mod: the check says so, and its buttons apply the changes to the prefab or revert them. A
// change counts when Unity lists it as an override that is not one of its defaults (the root's place, turn, and name are
// defaults: a copy may stand anywhere), or as an added or removed component or object.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TubeKit.Unity.Editor
{
    internal static class SceneCopies
    {
        internal const string ApplyLabel = "Apply to Prefab", RevertLabel = "Revert";

        /// <summary>The scene copies of these prefabs with changes, one warning each. Never throws.</summary>
        internal static IssueList Check(IEnumerable<GameObject> prefabs)
        {
            var list = new IssueList();
            var wanted = new HashSet<GameObject>();
            if (prefabs != null)
                foreach (var p in prefabs)
                    if (p != null) wanted.Add(p);
            if (wanted.Count == 0) return list;
            try
            {
                foreach (var root in Copies())
                {
                    var asset = Ui.PrefabAssetOf(root);
                    if (asset != null && wanted.Contains(asset)) Add(list, root, asset);
                }
            }
            catch (System.Exception) { }
            return list;
        }

        /// <summary>The issue of one item, for its inspector: the copy's own warning when it is a scene copy with changes, else null.</summary>
        internal static Issue Of(GameObject go)
        {
            try
            {
                if (go == null || EditorUtility.IsPersistent(go) || !PrefabUtility.IsAnyPrefabInstanceRoot(go)) return null;
                if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(go) != null) return null;
                var asset = Ui.PrefabAssetOf(go);
                if (asset == null || asset.GetComponent<TubeKitItem>() == null) return null;
                var list = new IssueList();
                Add(list, go, asset);
                return list.Count > 0 ? list[0] : null;
            }
            catch (System.Exception) { return null; }
        }

        /// <summary>True when the copy has a change the build would not see.</summary>
        internal static bool Changed(GameObject root)
        {
            if (root == null || !PrefabUtility.IsAnyPrefabInstanceRoot(root)) return false;
            if (PrefabUtility.GetObjectOverrides(root, false).Count > 0) return true;
            if (PrefabUtility.GetAddedComponents(root).Count > 0) return true;
            if (PrefabUtility.GetRemovedComponents(root).Count > 0) return true;
            if (PrefabUtility.GetAddedGameObjects(root).Count > 0) return true;
            return PrefabUtility.GetRemovedGameObjects(root).Count > 0;
        }

        static void Add(IssueList list, GameObject root, GameObject asset)
        {
            if (!Changed(root)) return;
            var item = asset.GetComponent<TubeKitItem>();
            string id = item != null ? item.id : null;
            var i = list.Warning("The scene copy of " + asset.name + " has changes its prefab does not have. Only the prefab goes into the mod.", root, id);
            var copy = root;
            i.FixLabel = ApplyLabel;
            i.Fix = () => { if (copy != null) PrefabUtility.ApplyPrefabInstance(copy, InteractionMode.UserAction); };
            i.Fix2Label = RevertLabel;
            i.Fix2 = () => { if (copy != null) PrefabUtility.RevertPrefabInstance(copy, InteractionMode.UserAction); };
        }

        /// <summary>Every outermost item root in the loaded scenes that is a prefab's copy.</summary>
        static IEnumerable<GameObject> Copies()
        {
            for (int s = 0; s < SceneManager.sceneCount; s++)
            {
                var scene = SceneManager.GetSceneAt(s);
                if (!scene.isLoaded) continue;
                foreach (var top in scene.GetRootGameObjects())
                    foreach (var item in top.GetComponentsInChildren<TubeKitItem>(true))
                    {
                        var go = item.gameObject;
                        if (PrefabUtility.IsAnyPrefabInstanceRoot(go)) yield return go;
                    }
            }
        }
    }
}
