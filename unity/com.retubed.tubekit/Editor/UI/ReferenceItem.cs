// TubeKit Reference: a game item drawn in the Scene view beside the author's model, from its item sheet in UserSettings
// (Read Item, or tubekit.py items), to compare size, shape, and where parts sit. The GameObject's place and turn place
// the item's root, and Unity's own tools move it. Nothing of the game is written anywhere: the component holds only the
// item's ID, the meshes and pictures are drawn in memory (ItemDraw), the GameObject is tagged EditorOnly, and the export
// leaves it out with everything under it (ItemPass.Walk), whether its sheet is there or not. Drawn for every reference
// of the open scenes and the open prefab, found again when the hierarchy changes, never in the draw itself.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [InitializeOnLoad]
    internal static class ReferenceItem
    {
        internal const string MenuPath = "GameObject/TubeKit/Reference Item";
        static readonly ItemLook Solid = new ItemLook(Color.white, 0.9f, 1f);
        static readonly ItemLook Faint = new ItemLook(new Color(0.8f, 0.9f, 1f), 0.9f, 0.3f);
        static List<TubeKitReference> found;

        static ReferenceItem()
        {
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            EditorApplication.hierarchyChanged -= Forget;
            EditorApplication.hierarchyChanged += Forget;
            PrefabStage.prefabStageOpened -= Opened;
            PrefabStage.prefabStageOpened += Opened;
            PrefabStage.prefabStageClosing -= Opened;
            PrefabStage.prefabStageClosing += Opened;
        }

        static void Forget() => found = null;

        static void Opened(PrefabStage s) => found = null;

        /// <summary>The line of the export about a reference it leaves out.</summary>
        internal static string LeftOutLine(TubeKitReference r) =>
            "The reference " + (string.IsNullOrWhiteSpace(r.item) ? r.gameObject.name : TemplateSheets.IdOf(r.item)) + " is left out of the mod.";

        /// <summary>The item's sheet, or null.</summary>
        internal static ItemSheet SheetOf(TubeKitReference r)
        {
            string id = TemplateSheets.IdOf(r.item);
            return id.Length == 0 ? null : Ui.Try(() => ItemSheets.Get(id), null);
        }

        /// <summary>The line that says what is drawn.</summary>
        internal static string LookLine(TubeKitReference r)
        {
            string id = TemplateSheets.IdOf(r.item);
            if (id.Length == 0) return "Choose a game item to draw here.";
            return SheetOf(r) != null ? "Drawn as " + id + ", from its item sheet." : "No sheet of " + id + " yet. Read Item draws its model.";
        }

        /// <summary>The references of the open scenes and the open prefab: found once per hierarchy change.</summary>
        internal static List<TubeKitReference> All()
        {
            if (found != null)
            {
                found.RemoveAll(x => x == null);
                return found;
            }
            found = new List<TubeKitReference>();
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null) found.AddRange(stage.prefabContentsRoot.GetComponentsInChildren<TubeKitReference>(true));
            else found.AddRange(UnityEngine.Object.FindObjectsByType<TubeKitReference>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            return found;
        }

        /// <summary>Before the camera draws: each switched-on reference's item, at its GameObject, unscaled.</summary>
        static void BeforeScene(SceneView sv)
        {
            if (sv == null || sv.camera == null || Event.current == null || Event.current.type != EventType.Repaint) return;
            try
            {
                foreach (var r in All())
                {
                    if (r == null || !r.isActiveAndEnabled || !StageUtility.IsGameObjectRenderedByCamera(r.gameObject, sv.camera)) continue;
                    var sheet = SheetOf(r);
                    if (sheet == null) continue;
                    var at = Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one);
                    var look = r.seeThrough ? Faint : Solid;
                    for (int i = 0; i < sheet.Renderers.Count; i++)
                    {
                        var rr = sheet.Renderers[i];
                        if (!rr.Enabled || rr.Skinned || !ItemDraw.Active(sheet, rr.Object)) continue;
                        ItemDraw.Draw(sheet, i, at * ItemSheets.Place(sheet, rr), look, sv.camera);
                    }
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        /// <summary>A Reference GameObject, tagged EditorOnly: under the open prefab's root, else at the Scene view's pivot.</summary>
        [MenuItem(MenuPath, false, 60)]
        static void Make(MenuCommand cmd) => Create(cmd.context as GameObject);

        internal static GameObject Create(GameObject parent)
        {
            var go = new GameObject("Reference");
            go.tag = "EditorOnly";
            go.AddComponent<TubeKitReference>();
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (parent == null && stage != null) parent = stage.prefabContentsRoot;
            if (parent != null) GameObjectUtility.SetParentAndAlign(go, parent);
            else if (SceneView.lastActiveSceneView != null) go.transform.position = SceneView.lastActiveSceneView.pivot;
            Undo.RegisterCreatedObjectUndo(go, "Reference Item");
            Selection.activeGameObject = go;
            found = null;
            return go;
        }
    }

    [CustomEditor(typeof(TubeKitReference))]
    internal sealed class TubeKitReferenceEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var item = serializedObject.FindProperty("item");
            ContentIdField.Layout(item, new GUIContent("Item", item.tooltip), IdKind.GameItem);
            EditorGUILayout.PropertyField(serializedObject.FindProperty("seeThrough"), new GUIContent("See Through", serializedObject.FindProperty("seeThrough").tooltip));
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;
            var r = (TubeKitReference)target;
            PartGui.Help(ReferenceItem.LookLine(r));
            string id = TemplateSheets.IdOf(r.item);
            if (id.Length > 0 && ReferenceItem.SheetOf(r) == null)
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    ItemRead.Button(() => new List<string> { id }, GUILayout.Width(110f));
                }
            ItemRead.Status();
            if (!r.gameObject.CompareTag("EditorOnly"))
            {
                EditorGUILayout.HelpBox("The reference is not tagged EditorOnly. The export leaves it out anyway, and Unity's builds keep it.", MessageType.Info);
                if (GUILayout.Button("Tag It EditorOnly"))
                {
                    Undo.RecordObject(r.gameObject, "Tag It EditorOnly");
                    r.gameObject.tag = "EditorOnly";
                }
            }
        }
    }
}
