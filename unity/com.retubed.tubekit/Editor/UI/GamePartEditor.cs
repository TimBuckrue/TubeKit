// The inspector of TubeKit Game Part and its drawing in the Scene view. The inspector: the game item, the part as a choice
// of the item's parts from its item sheet (docs\ITEM_SHEET.md) with Whole item first, Colliders, Read Item, and the
// node's checks. The Scene view draws the real part at the object's place from the item sheet, as the game puts it under
// the node, so the author lines a model of their own up with it. Without a sheet it draws a box of the part's size when
// the item's template sheet has one, else only the part's name. Nothing of it is selectable, saved, or exported.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitGamePart))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitGamePartEditor : UnityEditor.Editor
    {
        internal const string WholeItem = "Whole item";

        SerializedProperty P(string name) => serializedObject.FindProperty(name);

        /// <summary>The choices of a part from an item sheet: Whole item first, then each part that draws.</summary>
        internal static List<PickRow> Parts(ItemSheet sheet)
        {
            var rows = new List<PickRow> { new PickRow("", "the whole item", WholeItem) };
            if (sheet == null) return rows;
            foreach (var p in sheet.PartPaths())
                if (p.Length > 0) rows.Add(new PickRow(p));
            return rows;
        }

        public override void OnInspectorGUI()
        {
            var gp = target as TubeKitGamePart;
            if (gp == null) return;
            var root = PartGui.RootOrMessage(gp);
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            var item = P("item");
            ContentIdField.Layout(item, new GUIContent("Item", item.tooltip), IdKind.GameItem);
            string id = item.hasMultipleDifferentValues ? "" : (item.stringValue ?? "").Trim();
            var sheet = id.Length > 0 ? Ui.Try(() => ItemSheets.Get(id), null) : null;
            var part = P("part");
            PickField.Layout(part, new GUIContent("Part", part.tooltip), Parts(sheet), WholeItem,
                             "Choose one of the item's parts that draw.", "No item sheet of the item yet. Read Item lists its parts.");
            EditorGUILayout.PropertyField(P("colliders"));
            if (EditorGUI.EndChangeCheck())
            {
                ExportCache.Bump();
                SceneView.RepaintAll();
            }
            serializedObject.ApplyModifiedProperties();
            if (targets.Length != 1) return;

            if (gp.GetComponent<MeshRenderer>() != null)
                EditorGUILayout.HelpBox("This object draws a mesh of its own too. A node draws one of them. Move the game part to a child of its own, or remove the Mesh Renderer.", MessageType.Error);
            PartGui.Help("The mod holds only the reference. The game supplies the part when it runs, in the pose the item has it, at this object's place.");

            EditorGUILayout.Space(6f);
            GUILayout.Label("Item Sheet", Ui.Header);
            if (id.Length == 0) PartGui.Help("Choose a game item to see its part here and in the Scene view.");
            else
            {
                var r = Ui.Try(() => ItemSheets.Read(id), null);
                if (r == null) EditorGUILayout.HelpBox(ItemSheets.ReadLine(ItemSheets.IdOf(id)), MessageType.Info);
                else if (r.Value == null) EditorGUILayout.HelpBox("The item sheet of " + id + " does not read: " + r.Error + " Read the item again.", MessageType.Warning);
                else PartGui.Help("Drawn in the Scene view at this object, as the game puts it.");
                ItemRead.Button(() => new List<string> { ItemSheets.IdOf(id) });
                ItemRead.Status();
            }

            // the node's checks: those of the item that are about this game part
            if (root != null)
            {
                var all = Ui.Try(() => ItemExporter.Validate(root.gameObject), null);
                var mine = new List<Issue>();
                if (all != null) foreach (var i in all) if (i != null && i.Context == gp) mine.Add(i);
                if (mine.Count > 0)
                {
                    EditorGUILayout.Space(4f);
                    IssueView.Draw(mine, false, ExportCache.Bump);
                }
            }
        }
    }

    /// <summary>Every TubeKit Game Part in the Scene view: the real part from its item's sheet, else a box or its name.</summary>
    [InitializeOnLoad]
    internal static class GamePartView
    {
        static readonly Color BoxColor = new Color(0.45f, 0.8f, 1f, 0.85f);
        static List<TubeKitGamePart> found;

        static GamePartView()
        {
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            EditorApplication.hierarchyChanged -= Forget;
            EditorApplication.hierarchyChanged += Forget;
            PrefabStage.prefabStageOpened -= ForgetStage;
            PrefabStage.prefabStageOpened += ForgetStage;
            PrefabStage.prefabStageClosing -= ForgetStage;
            PrefabStage.prefabStageClosing += ForgetStage;
        }

        static void Forget() => found = null;
        static void ForgetStage(PrefabStage s) => found = null;

        /// <summary>The game parts of the open scenes, or of the open prefab: switched on, each found once a change.</summary>
        static List<TubeKitGamePart> All()
        {
            if (found != null) return found;
            found = new List<TubeKitGamePart>();
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage != null && stage.prefabContentsRoot != null)
                found.AddRange(stage.prefabContentsRoot.GetComponentsInChildren<TubeKitGamePart>(false));
            else
                found.AddRange(UnityEngine.Object.FindObjectsByType<TubeKitGamePart>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            return found;
        }

        /// <summary>
        /// The renderers of a game part as they are drawn: each with its place in the world, under the object as the game
        /// puts the part under its node. Empty without the item's sheet.
        /// </summary>
        internal static List<KeyValuePair<int, Matrix4x4>> Placed(TubeKitGamePart gp, ItemSheet sheet)
        {
            var list = new List<KeyValuePair<int, Matrix4x4>>();
            if (gp == null || sheet == null) return list;
            string part = (gp.part ?? "").Trim().Trim('/');
            if (sheet.Object(part) == null) return list;
            var at = gp.transform.localToWorldMatrix;
            foreach (int i in ItemSheets.PartRenderers(sheet, part))
            {
                var r = sheet.Renderers[i];
                if (!r.Enabled || !ActiveBelow(sheet, r.Object, part)) continue;
                list.Add(new KeyValuePair<int, Matrix4x4>(i, at * ItemSheets.PlaceInPart(sheet, r, part)));
            }
            return list;
        }

        /// <summary>True when every object from the part down to the renderer's is switched on (the part's own state is the node's).</summary>
        static bool ActiveBelow(ItemSheet sheet, int index, string part)
        {
            for (int i = index; i >= 0; i = sheet.Objects[i].ParentIndex)
            {
                if (sheet.Objects[i].Path == part) return true;
                if (!sheet.Objects[i].Active) return false;
            }
            return true;
        }

        static void BeforeScene(SceneView sv)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || sv == null || sv.camera == null) return;
            try
            {
                foreach (var gp in All())
                {
                    if (gp == null || !gp.isActiveAndEnabled || !StageUtility.IsGameObjectRenderedByCamera(gp.gameObject, sv.camera)) continue;
                    var sheet = Ui.Try(() => ItemSheets.Get(gp.item), null);
                    if (sheet == null) continue;
                    foreach (var kv in Placed(gp, sheet)) ItemDraw.Draw(sheet, kv.Key, kv.Value, ItemDraw.Part, sv.camera);
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        /// <summary>Without the item's sheet: a box of the part's size from the item's template sheet, else its name.</summary>
        static void OnScene(SceneView sv)
        {
            if (Event.current == null || Event.current.type != EventType.Repaint || sv == null || sv.camera == null) return;
            try
            {
                foreach (var gp in All())
                {
                    if (gp == null || !gp.isActiveAndEnabled || !StageUtility.IsGameObjectRenderedByCamera(gp.gameObject, sv.camera)) continue;
                    string id = ItemSheets.IdOf(gp.item);
                    if (id.Length == 0) continue;
                    var sheet = Ui.Try(() => ItemSheets.Get(id), null);
                    string part = (gp.part ?? "").Trim().Trim('/');
                    if (sheet != null && Placed(gp, sheet).Count > 0) continue;
                    string label = id + (part.Length > 0 ? "/" + part : "");
                    var box = BoxOf(id, part);
                    var old = Handles.matrix;
                    try
                    {
                        Handles.color = BoxColor;
                        if (box != null)
                        {
                            Handles.matrix = gp.transform.localToWorldMatrix;
                            Handles.DrawWireCube(SheetMath.V(box.Center), SheetMath.V(box.Size));
                        }
                    }
                    finally { Handles.matrix = old; }
                    Handles.Label(gp.transform.position, label + (sheet == null ? " (no item sheet)" : " (draws nothing)"), EditorStyles.miniLabel);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
        }

        /// <summary>The part's drawn box in its own frame from the item's template sheet, when it is one and has the object. Else null.</summary>
        internal static TemplateSheetBox BoxOf(string id, string part)
        {
            foreach (var kind in new[] { "firearm", "magazine", "round" })
            {
                var t = Ui.Try(() => TemplateSheets.Get(id, kind), null);
                var o = t != null ? t.ObjectAt(part ?? "") : null;
                if (o != null && o.Box != null) return o.Box;
            }
            return null;
        }
    }
}
