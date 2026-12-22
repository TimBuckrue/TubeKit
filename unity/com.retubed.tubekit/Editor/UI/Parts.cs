// Adds a part to an item: a child GameObject with a TubeKit component, or a component on the root. Works on an item in
// a scene, in prefab mode, and on a prefab asset (through its contents, saved back).
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class Parts
    {
        /// <summary>Recipe values: the game item whose hold and rail clicks a rail attachment copies.</summary>
        internal const string RailDonor = "Laser_Nstar";
        internal const string RailDonorPoint = "_MainGrip";
        internal const string Picatinny = "extref://footlong.base/1913Rail";
        internal const string Steel = "MildSteel_10mm";

        /// <summary>
        /// Changes an item with undo. For a prefab asset, the change is made on its contents and saved, and the asset is
        /// selected. Else the object the change returns is selected.
        /// </summary>
        internal static void Change(TubeKitItem item, string what, Func<TubeKitItem, GameObject> change)
        {
            if (item == null || change == null) return;
            if (EditorUtility.IsPersistent(item))
            {
                var path = AssetDatabase.GetAssetPath(item);
                if (string.IsNullOrEmpty(path)) return;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var it = root.GetComponent<TubeKitItem>();
                    if (it == null) return;
                    change(it);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                Ui.Select(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                return;
            }
            Undo.SetCurrentGroupName(what);
            var made = change(item);
            if (made != null) Selection.activeGameObject = made;
        }

        /// <summary>A new empty child of the root with a name not taken in the item.</summary>
        internal static GameObject Child(TubeKitItem item, string name, Vector3 localPosition)
        {
            var taken = new HashSet<string>();
            foreach (var t in item.GetComponentsInChildren<Transform>(true)) taken.Add(t.name);
            var go = new GameObject(Ui.Unique(name, taken, ""));
            go.layer = item.gameObject.layer;
            bool undo = !EditorUtility.IsPersistent(item) && !IsLoadedContents(item.gameObject);
            if (undo)
            {
                Undo.RegisterCreatedObjectUndo(go, "Add " + name);
                Undo.SetTransformParent(go.transform, item.transform, "Add " + name);
            }
            go.transform.SetParent(item.transform, false);
            go.transform.localPosition = localPosition;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go;
        }

        internal static T Add<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            if (c != null) return c;
            return EditorUtility.IsPersistent(go) || IsLoadedContents(go) ? go.AddComponent<T>() : Undo.AddComponent<T>(go);
        }

        static bool IsLoadedContents(GameObject go)
        {
            // the contents of LoadPrefabContents live in a preview scene of their own. Prefab mode does too, but has a stage
            return UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(go.scene)
                   && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(go) == null;
        }

        internal static GameObject AddAttachPoint(TubeKitItem item)
        {
            var existing = item.GetComponentInChildren<TubeKitAttachPoint>(true);
            if (existing != null) return existing.gameObject;
            var go = Child(item, "RailPoint", Vector3.zero);
            Add<TubeKitAttachPoint>(go);
            return go;
        }

        internal static GameObject AddMountSensor(TubeKitItem item, Vector3 size)
        {
            var existing = item.GetComponentInChildren<TubeKitMountSensor>(true);
            if (existing != null) return existing.gameObject;
            var go = Child(item, "Sensor", new Vector3(0f, 0.002f, 0f));
            Add<TubeKitMountSensor>(go);
            var box = Add<BoxCollider>(go);
            box.size = size;
            box.isTrigger = true;
            return go;
        }

        internal static GameObject AddGrabPoint(TubeKitItem item, Vector3 localPosition, string copyFrom, string copyPoint)
        {
            var go = Child(item, "Grip", localPosition);
            var g = Add<TubeKitGrabPoint>(go);
            g.copyFrom = copyFrom ?? "";
            g.copyPoint = copyPoint ?? "";
            return go;
        }

        internal static TubeKitToggle AddToggle(TubeKitItem item, string name)
        {
            var taken = new HashSet<string>();
            foreach (var t in item.GetComponents<TubeKitToggle>()) taken.Add(t.toggleName);
            var toggle = EditorUtility.IsPersistent(item) || IsLoadedContents(item.gameObject)
                ? item.gameObject.AddComponent<TubeKitToggle>()
                : Undo.AddComponent<TubeKitToggle>(item.gameObject);
            toggle.toggleName = Ui.Unique(name, taken, "");
            return toggle;
        }

        /// <summary>The middle of what the item draws, in the root's space. The root's origin when it draws nothing.</summary>
        internal static Bounds LocalBounds(GameObject root)
        {
            var b = new Bounds();
            bool any = false;
            var inv = root.transform.worldToLocalMatrix;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var wb = r.bounds;
                if (wb.size == Vector3.zero && !(r is MeshRenderer)) continue;
                for (int i = 0; i < 8; i++)
                {
                    var c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var lp = inv.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(lp, Vector3.zero); any = true; }
                    else b.Encapsulate(lp);
                }
            }
            return b;
        }
    }
}
