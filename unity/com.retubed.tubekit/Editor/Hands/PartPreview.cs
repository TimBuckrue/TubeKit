// The gun's own trigger drawn pulled in the Scene view while the hand tool shows a trigger state: as far as the state's
// preview slider is up, and pulled through while the state is marked for shaping. The game sets a hand's TRIGGER_PRESS
// (a bolt action's TRIGGER) to the trigger's travel, so the two match. TRIGGER_TOUCH is the finger on the trigger at
// rest: nothing moves for it.
//
// How far the trigger moves is the template sheet's firearm.motions.trigger (docs\TEMPLATE_SHEET.md), the game's own
// animation entries, worked out here as the game works them out. Each node of the gun bound to a moving object of the
// template (TubeKit Part) goes with it, as the run time moves it, its children with it, from where the gun's points and
// pivots put the template's objects (TemplatePlaces). The template's own drawing (TemplateGhost) moves the same objects.
// A trigger node whose TubeKit Part has Own Motion on moves by that motion instead, from its Rest to its Pulled value,
// about or along its own axis, as the run time moves it (docs\ITEM_PACKAGE.md, "A part's own motion").
//
// Nothing of the author's is moved. The node's meshes are drawn at the pulled place with their own materials, before
// the camera draws, and its resting renderers are switched off by forceRenderingOff only while that one Scene view draws:
// on in beforeSceneGui, off again in duringSceneGui, which comes after the camera, and off at every editor update and
// before a domain reload, as a second guard. forceRenderingOff is not saved, so no save, undo, prefab, or export can
// see it. Wrap and the fingertip snap close on the pulled trigger (HandTool.ItemSurfaceOf).
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>What the part preview draws for a gun at one amount of the trigger's travel.</summary>
    internal sealed class PartPreviewPlan
    {
        /// <summary>Why the gun's own trigger is not drawn moved, or null.</summary>
        internal string Why;
        /// <summary>The trigger's travel drawn, 0 to 1.</summary>
        internal float Amount;
        /// <summary>Each template object a motion moves, by path: its move in the gun root's frame (pulled times rest inverted).</summary>
        internal readonly Dictionary<string, Matrix4x4> Template = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
        /// <summary>Each node of the gun bound to a moving object, and its move in the world.</summary>
        internal readonly List<KeyValuePair<TubeKitPart, Matrix4x4>> Nodes = new List<KeyValuePair<TubeKitPart, Matrix4x4>>();

        /// <summary>The world move of a renderer of a moved node (not one under another part of its own), or false.</summary>
        internal bool TryMove(Renderer r, out Matrix4x4 move)
        {
            move = Matrix4x4.identity;
            if (r == null || Nodes.Count == 0) return false;
            var owner = r.GetComponentInParent<TubeKitPart>();
            foreach (var kv in Nodes)
                if (kv.Key == owner) { move = kv.Value; return true; }
            return false;
        }
    }

    [InitializeOnLoad]
    internal static class PartPreview
    {
        const string OnKey = "TubeKit.Hands.PulledTrigger";
        internal const string Role = "trigger";
        internal const string SwitchTip = "Draws the trigger as far as TRIGGER_PRESS is previewed, and pulled through while it is marked. Nothing is moved, saved, or exported.";
        internal const string NoSheet = "The pulled trigger needs the template's sheet. Make Sheets reads it.";
        internal const string OldSheet = "The template's sheet is older than the pulled trigger. Make Sheets again.";
        internal const string NoMotion = "The template's sheet has no motion for its trigger.";
        internal const string NoNode = "No node is bound to the trigger.";

        /// <summary>The hand states that follow the trigger's travel, as the game sets them.</summary>
        static readonly string[] TriggerStates = { "TRIGGER_PRESS", "TRIGGER" };

        // the renderers switched off for one Scene view's picture, and put back after it
        static readonly List<Renderer> hidden = new List<Renderer>();

        static PartPreview()
        {
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            SceneView.duringSceneGui -= AfterCamera;
            SceneView.duringSceneGui += AfterCamera;
            EditorApplication.update -= ShowAll;
            EditorApplication.update += ShowAll;
            AssemblyReloadEvents.beforeAssemblyReload -= ShowAll;
            AssemblyReloadEvents.beforeAssemblyReload += ShowAll;
            EditorSceneManager.sceneSaving -= OnSaving;
            EditorSceneManager.sceneSaving += OnSaving;
            Selection.selectionChanged -= ShowAll;
            Selection.selectionChanged += ShowAll;
        }

        /// <summary>The switch, kept per user, on by default.</summary>
        internal static bool On
        {
            get { return EditorPrefs.GetBool(OnKey, true); }
            set
            {
                EditorPrefs.SetBool(OnKey, value);
                SceneView.RepaintAll();
            }
        }

        // ------------------------------------------------------------------------------------------------ the amount
        /// <summary>True for a blend ID that follows the trigger's travel.</summary>
        internal static bool IsTriggerState(string id) => Array.IndexOf(TriggerStates, id) >= 0;

        /// <summary>True when the grab point has a state that follows the trigger's travel.</summary>
        internal static bool HasTriggerState(IList<string> ids)
        {
            if (ids == null) return false;
            foreach (var id in ids) if (IsTriggerState(id)) return true;
            return false;
        }

        /// <summary>
        /// The trigger's travel the hand tool shows: 1 while a trigger state of ids is marked for shaping, else the
        /// highest preview of them, 0 for none.
        /// </summary>
        internal static float Amount(TubeKitHandShapes c, IList<string> ids)
        {
            if (c == null || ids == null) return 0f;
            string editing = HandTool.Editing(c);
            float a = 0f;
            foreach (var id in ids)
            {
                if (!IsTriggerState(id)) continue;
                a = Mathf.Max(a, editing == id ? 1f : HandTool.Preview(c, id));
            }
            return Mathf.Clamp01(a);
        }

        // ------------------------------------------------------------------------------------------------ the motion
        /// <summary>
        /// A motion's value at t of the travel, as the game works it out: from no motion at 0 through the points in
        /// between to the end at 1, in a straight line between each two. The point before t is the last one listed at or
        /// below t, and the next is the one listed after it, or the end.
        /// </summary>
        internal static Vector3 ValueAt(TemplateSheetMotion m, float t)
        {
            t = Mathf.Clamp01(t);
            var end = SheetMath.V(m.End);
            if (m.Keys.Count == 0) return end * t;
            int prev = -1;
            for (int i = 0; i < m.Keys.Count; i++) if (m.Keys[i].At <= t) prev = i;
            float fromAt = prev >= 0 ? m.Keys[prev].At : 0f;
            var from = prev >= 0 ? SheetMath.V(m.Keys[prev].Move) : Vector3.zero;
            int next = prev + 1;
            float toAt = next < m.Keys.Count ? m.Keys[next].At : 1f;
            var to = next < m.Keys.Count ? SheetMath.V(m.Keys[next].Move) : end;
            float k = toAt != fromAt ? Mathf.Clamp01((t - fromAt) / (toAt - fromAt)) : 0f;
            return from + (to - from) * k;
        }

        /// <summary>
        /// A motion's move of its object at t, in the gun root's frame: pulled times rest inverted, with the object at rest
        /// where the gun's points put it. A rotation turns the object about its own axes at its own origin, a linear motion
        /// moves it along its parent's axes, by the parent's scale. A scale is not drawn: the identity.
        /// </summary>
        internal static Matrix4x4 Move(TemplateSheet sheet, MovedTemplate moved, TemplateSheetMotion m, float t)
        {
            var o = sheet.ObjectAt(m.Path);
            if (o == null || !moved.Objects.TryGetValue(m.Path, out var rest)) return Matrix4x4.identity;
            var v = ValueAt(m, t);
            switch (m.Type)
            {
                case "rotation":
                {
                    var restM = Matrix4x4.TRS(rest.Pos, rest.Rot, Vector3.one);
                    var pulled = Matrix4x4.TRS(rest.Pos, rest.Rot * Quaternion.Euler(v), Vector3.one);
                    return pulled * restM.inverse;
                }
                case "linear":
                {
                    var parentRot = Quaternion.identity;
                    var parentScale = Vector3.one;
                    var parent = o.Parent != null ? sheet.ObjectAt(o.Parent) : null;
                    if (parent != null)
                    {
                        if (moved.Objects.TryGetValue(parent.Path, out var p)) parentRot = p.Rot;
                        if (parent.Scale != null) parentScale = SheetMath.V(parent.Scale);
                    }
                    return Matrix4x4.Translate(parentRot * Vector3.Scale(parentScale, v));
                }
                default:
                    return Matrix4x4.identity;
            }
        }

        static int Depth(string path) => string.IsNullOrEmpty(path) ? 0 : path.Split('/').Length;

        /// <summary>
        /// The move of every template object under a moving one, by path: the moves of the motions above it, the
        /// highest first, each worked out at rest (a motion below another rides on it).
        /// </summary>
        internal static Dictionary<string, Matrix4x4> TemplateMoves(TemplateSheet sheet, MovedTemplate moved, List<TemplateSheetMotion> motions, float t)
        {
            var result = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
            if (sheet == null || moved == null || motions == null || motions.Count == 0) return result;
            var drawn = new List<KeyValuePair<TemplateSheetMotion, Matrix4x4>>();
            foreach (var m in motions)
                if (m.Type != "scale" && sheet.ObjectAt(m.Path) != null && m.Path.Length > 0)
                    drawn.Add(new KeyValuePair<TemplateSheetMotion, Matrix4x4>(m, Move(sheet, moved, m, t)));
            // the highest first; motions of one object keep the sheet's order
            var order = new List<int>();
            for (int i = 0; i < drawn.Count; i++) order.Add(i);
            order.Sort((a, b) => Depth(drawn[a].Key.Path) != Depth(drawn[b].Key.Path) ? Depth(drawn[a].Key.Path).CompareTo(Depth(drawn[b].Key.Path)) : a.CompareTo(b));
            foreach (var o in sheet.Objects)
            {
                bool any = false;
                var total = Matrix4x4.identity;
                foreach (int i in order)
                    if (SheetMath.Under(o.Path, drawn[i].Key.Path)) { total = total * drawn[i].Value; any = true; }
                if (any) result[o.Path] = total;
            }
            return result;
        }

        // ------------------------------------------------------------------------------------------------ own motion
        /// <summary>True for a node bound to the trigger by role that moves by its own motion (TubeKit Part, Own Motion).</summary>
        internal static bool HasOwnMotion(TubeKitPart part) => part != null && part.role == PartRole.Trigger && part.ownMotion;

        /// <summary>
        /// A trigger node's move in the world by its own motion at t of the travel, as the run time moves it: the value
        /// goes from the motion's Rest (t 0) to its Pulled (t 1) in a straight line. Rotation turns the node about its
        /// own axis at its own origin, Linear moves it along its own axis. Both are measured from the node's pose as modeled.
        /// </summary>
        internal static Matrix4x4 OwnMove(TubeKitPart part, float t)
        {
            var tr = part.transform;
            float rest = part.MotionAt(0), pulled = part.MotionAt(1);
            float v = rest + Mathf.Clamp01(t) * (pulled - rest);
            var axis = part.motionAxis == PartMotionAxis.X ? Vector3.right : part.motionAxis == PartMotionAxis.Y ? Vector3.up : Vector3.forward;
            var pos = tr.localPosition;
            var rot = tr.localRotation;
            if (part.motionType == PartMotionType.Rotation) rot = rot * Quaternion.AngleAxis(v, axis);
            else pos = pos + rot * (axis * v);
            var parent = tr.parent != null ? tr.parent.localToWorldMatrix : Matrix4x4.identity;
            var moved = parent * Matrix4x4.TRS(pos, rot, tr.localScale);
            return moved * tr.localToWorldMatrix.inverse;
        }

        // ------------------------------------------------------------------------------------------------ the plan
        /// <summary>
        /// The gun's moved template objects and nodes at this amount of the trigger's travel, and why not when nothing of
        /// the gun's moves. A trigger node with its own motion moves by it, and needs no sheet. Every other node bound to a
        /// moving object of the template moves as the sheet's motions move that object.
        /// </summary>
        internal static PartPreviewPlan Plan(TubeKitFirearm gun, TemplateSheet sheet, float amount)
        {
            var plan = new PartPreviewPlan { Amount = Mathf.Clamp01(amount) };
            if (gun == null) return plan;
            foreach (var part in gun.GetComponentsInChildren<TubeKitPart>(false))
                if (part.gameObject != gun.gameObject && HasOwnMotion(part))
                    plan.Nodes.Add(new KeyValuePair<TubeKitPart, Matrix4x4>(part, OwnMove(part, plan.Amount)));
            string why = FromSheet(gun, sheet, plan);
            if (plan.Nodes.Count == 0) plan.Why = why ?? NoNode;
            return plan;
        }

        /// <summary>The template's moved objects and the nodes bound to them, from the sheet's motions. Returns why nothing moves, or null.</summary>
        static string FromSheet(TubeKitFirearm gun, TemplateSheet sheet, PartPreviewPlan plan)
        {
            if (sheet == null || sheet.Firearm == null) return NoSheet;
            var motions = sheet.Firearm.MotionsOf(Role);
            if (motions == null) return OldSheet;
            var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
            foreach (var kv in TemplateMoves(sheet, moved, motions, plan.Amount)) plan.Template[kv.Key] = kv.Value;
            if (plan.Template.Count == 0) return NoMotion;
            var root = gun.transform;
            var rootM = Matrix4x4.TRS(root.position, root.rotation, Vector3.one);
            var rootInv = rootM.inverse;
            foreach (var part in gun.GetComponentsInChildren<TubeKitPart>(false))
            {
                if (part.gameObject == gun.gameObject || HasOwnMotion(part)) continue;
                var o = SheetMath.Bound(sheet, part.role, part.objectName);
                if (o == null || !plan.Template.TryGetValue(o.Path, out var d)) continue;
                plan.Nodes.Add(new KeyValuePair<TubeKitPart, Matrix4x4>(part, rootM * d * rootInv));
            }
            return null;
        }

        /// <summary>The plan for the hand tool's context: null unless the switch is on, the item is a gun, and a trigger state is shown.</summary>
        internal static PartPreviewPlan For(HandContext ctx)
        {
            if (!On || ctx == null || !ctx.Ready || !(ctx.Kind is TubeKitFirearm gun)) return null;
            float amount = Amount(ctx.Shapes, ctx.Grip.BlendIds());
            if (amount <= 0f) return null;
            return Plan(gun, TemplateSheets.Get(gun.template, "firearm"), amount);
        }

        /// <summary>
        /// The template objects' moves for the Scene view's drawing of a gun's template, or null: while the selected hand
        /// shapes are on that gun and show a trigger state.
        /// </summary>
        internal static Dictionary<string, Matrix4x4> TemplateFor(Component kind)
        {
            if (!On || !(kind is TubeKitFirearm)) return null;
            var c = HandView.Target();
            if (c == null) return null;
            var ctx = Ui.Try(() => HandContext.Of(c), null);
            if (ctx == null || ctx.Kind != kind) return null;
            var plan = Ui.Try(() => For(ctx), null);
            return plan != null && plan.Template.Count > 0 ? plan.Template : null;
        }

        // ------------------------------------------------------------------------------------------------ drawing
        /// <summary>The renderers of a moved node that the preview draws in its place: drawn meshes not under another part.</summary>
        internal static List<MeshRenderer> Renderers(PartPreviewPlan plan)
        {
            var list = new List<MeshRenderer>();
            if (plan == null) return list;
            foreach (var kv in plan.Nodes)
            {
                if (kv.Key == null) continue;
                foreach (var mr in kv.Key.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!mr.enabled || mr.GetComponentInParent<TubeKitPart>() != kv.Key) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) list.Add(mr);
                }
            }
            return list;
        }

        /// <summary>Switches the resting renderers off for one picture. Only those that are on: ShowAll puts back exactly these.</summary>
        internal static void HideResting(IEnumerable<MeshRenderer> renderers)
        {
            foreach (var r in renderers)
            {
                if (r == null || r.forceRenderingOff || hidden.Contains(r)) continue;
                r.forceRenderingOff = true;
                hidden.Add(r);
            }
        }

        /// <summary>Puts back every renderer the preview switched off.</summary>
        internal static void ShowAll()
        {
            if (hidden.Count == 0) return;
            foreach (var r in hidden) if (r != null) r.forceRenderingOff = false;
            hidden.Clear();
        }

        /// <summary>True while the preview has renderers switched off.</summary>
        internal static bool Hiding => hidden.Count > 0;

        static void OnSaving(UnityEngine.SceneManagement.Scene scene, string path) => ShowAll();

        static PartPreviewPlan PlanFor(SceneView sv)
        {
            if (!On || sv == null || sv.camera == null) return null;
            var c = HandView.Target();
            if (c == null || !StageUtility.IsGameObjectRenderedByCamera(c.gameObject, sv.camera)) return null;
            var ctx = HandContext.Of(c);
            return For(ctx);
        }

        /// <summary>Before the camera draws: the moved nodes' meshes at the pulled place, the resting ones off for this picture.</summary>
        static void BeforeScene(SceneView sv)
        {
            ShowAll();
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            try
            {
                var plan = PlanFor(sv);
                if (plan == null || plan.Nodes.Count == 0) return;
                var renderers = Renderers(plan);
                foreach (var mr in renderers)
                {
                    if (!plan.TryMove(mr, out var move)) continue;
                    var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                    var mats = mr.sharedMaterials;
                    var at = move * mr.transform.localToWorldMatrix;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        var mat = mats.Length == 0 ? null : mats[Mathf.Min(s, mats.Length - 1)];
                        if (mat == null) continue;
                        Graphics.DrawMesh(mesh, at, mat, mr.gameObject.layer, sv.camera, s, null, mr.shadowCastingMode, mr.receiveShadows);
                    }
                }
                HideResting(renderers);
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                ShowAll();
                Debug.LogException(e);
            }
        }

        /// <summary>After the camera has drawn: the resting renderers back on.</summary>
        static void AfterCamera(SceneView sv) => ShowAll();
    }
}
