// Format 8: GameObject > TubeKit > Skin and Game Part. Skin makes a prefab of its own with TubeKit Skin for the game's
// Glock 17, listed with the open profile's items: Read Item then fills its materials. Game Part adds a child with TubeKit
// Game Part to the selected object of an item, drawing the whole Glock 17 until the author chooses an item and a part.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.Editor
{
    internal static partial class Starters
    {
        /// <summary>The game item a new skin and a new game part start on.</summary>
        internal const string SkinItem = "G17Gen3";

        [MenuItem("GameObject/TubeKit/Skin", false, 35)]
        static void SkinMenu(MenuCommand c)
        {
            if (c != null && c.context != null && Selection.gameObjects.Length > 1 && c.context != Selection.activeGameObject) return;
            NewSkin();
        }

        [MenuItem("TubeKit/Create/Skin", false, 105)]
        static void SkinMenu2() { NewSkin(); }

        [MenuItem("GameObject/TubeKit/Game Part", false, 36)]
        static void GamePartMenu(MenuCommand c)
        {
            if (c != null && c.context != null && Selection.gameObjects.Length > 1 && c.context != Selection.activeGameObject) return;
            var go = AddGamePart(Selection.activeGameObject, out string why);
            if (go == null) { EditorUtility.DisplayDialog("TubeKit", why, "OK"); return; }
            Selection.activeGameObject = go;
        }

        static void NewSkin()
        {
            var folder = ItemFolder(true);
            if (folder == null) return;
            var profile = Ui.OpenProfile;
            var path = AssetDatabase.GenerateUniqueAssetPath(folder + "/Skin.prefab");
            string name = Path.GetFileNameWithoutExtension(path);
            var ids = new HashSet<string>();
            if (profile != null && profile.items != null)
                foreach (var go in profile.items)
                {
                    var s = go != null ? go.GetComponent<TubeKitSkin>() : null;
                    if (s != null && !string.IsNullOrEmpty(s.id)) ids.Add(s.id);
                }
            var id = Ui.Unique(Ui.IdFromName(name).Length > 0 ? Ui.IdFromName(name) : "Skin", ids, "");
            var asset = MakeSkin(path, id, Ui.NameFromId(name), out string why);
            if (asset == null)
            {
                if (why != null) EditorUtility.DisplayDialog("TubeKit", why, "OK");
                return;
            }
            if (profile != null) AddToProfile(profile, asset);
            SelectMade(null, asset);
        }

        /// <summary>A prefab with TubeKit Skin for the game's Glock 17 at prefabPath. The prefab asset, or null with why.</summary>
        internal static GameObject MakeSkin(string prefabPath, string id, string skinName, out string why)
        {
            why = null;
            string folder = Path.GetDirectoryName(prefabPath)?.Replace('\\', '/') ?? "Assets";
            EnsureFolder(folder);
            var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
            var s = root.AddComponent<TubeKitSkin>();
            s.id = id;
            s.skinName = skinName;
            s.items = new List<string> { SkinItem };
            var saved = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            if (saved == null) why = "Unity did not save " + prefabPath + ".";
            return saved;
        }

        /// <summary>
        /// A child named Game Part with TubeKit Game Part under an object of an item, in a scene or in prefab mode. Null
        /// with why when the object is not part of an item, or is a prefab asset that is not open.
        /// </summary>
        internal static GameObject AddGamePart(GameObject under, out string why)
        {
            why = null;
            if (under == null || EditorUtility.IsPersistent(under) || under.GetComponentInParent<TubeKitItem>(true) == null)
            {
                why = "Select an object of an item in the scene or in prefab mode, then add a game part to it.";
                return null;
            }
            var go = new GameObject("Game Part");
            Undo.RegisterCreatedObjectUndo(go, "Add Game Part");
            go.transform.SetParent(under.transform, false);
            var gp = go.AddComponent<TubeKitGamePart>();
            gp.item = SkinItem;
            gp.part = "";
            var item = under.GetComponentInParent<TubeKitItem>(true);
            var profile = Ui.ProfileOf(Ui.PrefabAssetOf(item.gameObject)) ?? Ui.OpenProfile;
            if (profile != null && ItemExporter.OlderThan(profile.tubeKitVersion, ItemExporter.GamePartsVersion))
            {
                Undo.RecordObject(profile, "Add Game Part");
                profile.tubeKitVersion = ItemExporter.GamePartsVersion;
                EditorUtility.SetDirty(profile);
                AssetDatabase.SaveAssetIfDirty(profile);
            }
            return go;
        }
    }
}
