// The inspector of TubeKit Gloves: the template from the game's gloves (the content list and the hand sheet's glove
// models), the maps and values, a note when the pickup object is the template's, and with the hand sheet's model of the
// template a preview of the skin on its hands and the button that writes its UV layout picture.
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>The game gloves a glove's template may be.</summary>
    internal static class GlovePicks
    {
        internal const string Tip = "Choose from the game's gloves.";
        internal const string NoneTip = "No game content list with gloves, and no glove in the hand sheet. Refresh the list in the TubeKit window, or read a glove with python tubekit.py hands --gloves <ID>.";

        /// <summary>The content list's gloves that may be a template, then the hand sheet's glove models it does not list.</summary>
        internal static List<PickRow> Templates()
        {
            var rows = new List<PickRow>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in Ui.Try(() => ContentList.ItemsOfKind(ContentList.Gloves), null) ?? Array.Empty<string>())
            {
                // a refused glove is seen too, so its hand sheet model does not bring it back
                if (!seen.Add(id) || Ui.Try(() => ContentList.IsTemplate(id), null) == false) continue;
                rows.Add(new PickRow(id, Ui.Try(() => ContentList.Label(ContentList.Items, id), null) ?? ""));
            }
            foreach (var m in GloveLayout.Models())
                if (seen.Add(m.Id)) rows.Add(new PickRow(m.Id, (string.IsNullOrEmpty(m.Name) ? "" : m.Name + ", ") + "in the hand sheet"));
            return rows;
        }

        /// <summary>Why the content list says a game item cannot be a glove's template, or null (it can, or the list does not say).</summary>
        internal static string Refused(string id)
        {
            var listed = Ui.Try(() => ContentList.ItemsOfKind(ContentList.Gloves), null);
            if (listed == null || listed.Count == 0) return null;
            string kind = Ui.Try(() => ContentList.ItemField(id, "kind"), null);
            if (kind == ContentList.Gloves)
            {
                if (Ui.Try(() => ContentList.IsTemplate(id), null) != false) return null;
                string why = (Ui.Try(() => ContentList.ItemField(id, "templateWhy"), null) ?? "").Trim().TrimEnd('.');
                return "cannot be a glove's template" + (why.Length > 0 ? ": " + why : "");
            }
            if (kind != null || Ui.Try(() => ContentList.Label(ContentList.Items, id), null) != null) return "is not a glove item";
            return GloveLayout.Model(id) != null ? null : "is not in the game's content list";
        }
    }

    [CustomEditor(typeof(TubeKitGloves))]
    [CanEditMultipleObjects]
    internal sealed class TubeKitGlovesEditor : UnityEditor.Editor
    {
        GlovePreview preview;

        SerializedProperty P(string name) => serializedObject.FindProperty(name);

        void OnDisable()
        {
            preview?.Dispose();
            preview = null;
        }

        public override void OnInspectorGUI()
        {
            var g = target as TubeKitGloves;
            if (g == null) return;
            bool single = targets.Length == 1;
            serializedObject.Update();
            var t = P("template");
            PickField.Layout(t, new GUIContent("Template", t.tooltip), GlovePicks.Templates(), null, GlovePicks.Tip, GlovePicks.NoneTip);
            string id = t.hasMultipleDifferentValues ? "" : (t.stringValue ?? "").Trim();
            if (id.Length > 0)
            {
                string why = GlovePicks.Refused(id);
                if (why != null) EditorGUILayout.HelpBox(id + " " + why + ". Choose another game glove.", MessageType.Warning);
            }
            foreach (var name in new[] { "baseMap", "normalMap", "packedMap", "tint", "normalStrength", "mass" })
                EditorGUILayout.PropertyField(P(name), true);
            serializedObject.ApplyModifiedProperties();

            if (!single) return;
            if (!DrawsPickup(g)) PartGui.Help(ItemPass.TemplatePickupNote);
            PartGui.Help("Both hands share one texture, so text reads mirrored on one hand.");

            EditorGUILayout.Space(6f);
            GUILayout.Label("Hand Sheet", Ui.Header);
            if (id.Length == 0)
            {
                PartGui.Help("Choose a template to see the skin on its hands.");
                return;
            }
            var model = GloveLayout.Model(id);
            if (model == null)
            {
                EditorGUILayout.HelpBox(GloveLayout.ReadLine(id), MessageType.Info);
                using (new EditorGUI.DisabledScope(true)) GUILayout.Button(new GUIContent("Write UV Layout", GloveLayout.ReadLine(id)));
                return;
            }
            var mesh = GloveLayout.Mesh(model, out string bad);
            if (mesh == null)
            {
                EditorGUILayout.HelpBox("The hand sheet's model of " + id + " does not read: " + bad + ". Read it again with: python tubekit.py hands --gloves " + id, MessageType.Warning);
                return;
            }
            if (preview == null) preview = new GlovePreview();
            var rect = GUILayoutUtility.GetRect(10f, 260f, GUILayout.ExpandWidth(true));
            preview.Draw(rect, model.Id, mesh, g);
            PartGui.Help("Drag to turn the hands. They are drawn as the mesh holds them, not as the game bends them.");
            if (GUILayout.Button(new GUIContent("Write UV Layout", "A picture of where each part of the hands is on the texture, lines only, written to UserSettings\\TubeKit. Paint your base map over it.")))
            {
                string path = GloveLayout.Write(id, out string why);
                if (path != null) EditorUtility.RevealInFinder(path);
                else EditorUtility.DisplayDialog("TubeKit", why, "OK");
            }
        }

        /// <summary>True when a child of the item draws: the pickup object is then the item's own.</summary>
        static bool DrawsPickup(TubeKitGloves g)
        {
            foreach (var mr in g.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (mr == null || !mr.enabled || mr.gameObject == g.gameObject) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) return true;
            }
            return false;
        }
    }

    /// <summary>Both hands of a hand sheet model, drawn with a glove's maps in the inspector.</summary>
    internal sealed class GlovePreview : IDisposable
    {
        PreviewRenderUtility pru;
        string meshKey;
        Mesh left, right;
        Material material;
        Vector2 turn = new Vector2(150f, -20f);

        internal void Draw(Rect rect, string key, HandMesh mesh, TubeKitGloves g)
        {
            var e = Event.current;
            if (e.type == EventType.MouseDrag && rect.Contains(e.mousePosition))
            {
                turn += new Vector2(e.delta.x, -e.delta.y) * 0.5f;
                turn.y = Mathf.Clamp(turn.y, -80f, 80f);
                e.Use();
                GUI.changed = true;
            }
            if (e.type != EventType.Repaint) return;
            if (pru == null)
            {
                pru = new PreviewRenderUtility();
                pru.camera.fieldOfView = 30f;
                pru.camera.nearClipPlane = 0.01f;
                pru.camera.farClipPlane = 20f;
                pru.camera.clearFlags = CameraClearFlags.SolidColor;
                pru.camera.backgroundColor = new Color(0.18f, 0.18f, 0.2f, 1f);
            }
            if (meshKey != key)
            {
                Clear();
                meshKey = key;
                left = HandMeshBuild.Make(mesh.Left, key + " left");
                right = HandMeshBuild.Make(mesh.Right, key + " right");
            }
            if (material == null)
            {
                var shader = Shader.Find(MaterialBridge.UrpLit) ?? Shader.Find("Standard");
                if (shader == null) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            }
            Skin(material, g);

            if (left == null && right == null) return;
            // the two hands side by side, the left on the left, each centered on its own place
            float half = Mathf.Max(left != null ? left.bounds.extents.x : 0f, right != null ? right.bounds.extents.x : 0f) + 0.01f;
            var atLeft = left != null ? Matrix4x4.Translate(new Vector3(-half, 0f, 0f) - left.bounds.center) : Matrix4x4.identity;
            var atRight = right != null ? Matrix4x4.Translate(new Vector3(half, 0f, 0f) - right.bounds.center) : Matrix4x4.identity;
            float size = Mathf.Max(0.05f, half * 2f, left != null ? left.bounds.extents.magnitude : 0f, right != null ? right.bounds.extents.magnitude : 0f);
            var rot = Quaternion.Euler(turn.y, turn.x, 0f);
            pru.camera.transform.position = rot * (Vector3.forward * size * 3.2f);
            pru.camera.transform.LookAt(Vector3.zero);
            pru.lights[0].intensity = 1.2f;
            pru.lights[0].transform.rotation = pru.camera.transform.rotation * Quaternion.Euler(30f, 30f, 0f);
            pru.ambientColor = new Color(0.35f, 0.35f, 0.38f);
            pru.BeginPreview(rect, GUIStyle.none);
            if (left != null) for (int s = 0; s < left.subMeshCount; s++) pru.DrawMesh(left, atLeft, material, s);
            if (right != null) for (int s = 0; s < right.subMeshCount; s++) pru.DrawMesh(right, atRight, material, s);
            pru.camera.Render();
            var tex = pru.EndPreview();
            GUI.DrawTexture(rect, tex, ScaleMode.StretchToFill, false);
        }

        /// <summary>The glove's maps and values on the preview material, the rest left as URP Lit has them.</summary>
        static void Skin(Material m, TubeKitGloves g)
        {
            var c = g.tint.set ? g.tint.value : Color.white;
            m.SetColor("_BaseColor", c);
            m.SetTexture("_BaseMap", g.baseMap);
            if (g.normalMap != null)
            {
                m.SetTexture("_BumpMap", g.normalMap);
                m.SetFloat("_BumpScale", g.normalStrength.set ? g.normalStrength.value : 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.SetTexture("_BumpMap", null);
                m.DisableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", 0.3f);
        }

        void Clear()
        {
            if (left != null) UnityEngine.Object.DestroyImmediate(left);
            if (right != null) UnityEngine.Object.DestroyImmediate(right);
            left = right = null;
        }

        public void Dispose()
        {
            Clear();
            if (material != null) UnityEngine.Object.DestroyImmediate(material);
            material = null;
            pru?.Cleanup();
            pru = null;
        }
    }
}
