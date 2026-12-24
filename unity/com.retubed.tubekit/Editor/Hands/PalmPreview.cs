// A second magazine drawn in the hand while the hand tool shows a magazine's palm grip: the game's magazine palming,
// where one hand holds two magazines. The hand holds the first magazine by this grab point, and the game puts the
// second magazine's palming component at the first one's component times the first one's secondary point times the
// inverse of the second one's reference point, each point per hand (MagazinePalming.MagPalmInteraction): the second
// magazine's reference point lands on the first one's secondary point. Both magazines are the same item, so both use the hand sheet's points of this
// grab point (docs\HAND_SHEET.md, "palm"). The second magazine is drawn where it rests in the hand, before either
// magazine goes into a gun.
//
// Palmed Magazine: Yours draws the item's own meshes there, Template's the template's real model from its item sheet,
// Off nothing. Nothing is selectable, saved, or exported: the meshes are drawn for one Scene view picture at a time.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal enum PalmShow { Yours = 0, Template = 1, Off = 2 }

    [InitializeOnLoad]
    internal static class PalmPreview
    {
        const string ShowKey = "TubeKit.Hands.PalmedMagazine";
        internal const string Label = "Palmed Magazine";
        internal const string Tip = "A second magazine held in the same hand, drawn where the game puts it.";
        internal const string OldSheet = "The hand sheet is older than Palmed Magazine. Read Hands again.";
        internal static readonly string[] Names = { "Yours", "Template's", "Off" };
        /// <summary>The first TubeKit that writes the palming points into the hand sheet.</summary>
        internal const string FirstVersion = "1.2.0";

        static PalmPreview()
        {
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
        }

        /// <summary>What is drawn, kept per user: Yours by default.</summary>
        internal static PalmShow Show
        {
            get
            {
                int v = EditorPrefs.GetInt(ShowKey, (int)PalmShow.Yours);
                return v >= 0 && v <= 2 ? (PalmShow)v : PalmShow.Yours;
            }
            set
            {
                EditorPrefs.SetInt(ShowKey, (int)value);
                SceneView.RepaintAll();
            }
        }

        /// <summary>True when the hand tool's grab point is one a magazine's palming uses: the popup is shown.</summary>
        internal static bool Applies(HandContext ctx) =>
            ctx != null && ctx.Ready && ctx.Kind is TubeKitMagazine && ctx.SheetPoint != null && ctx.SheetPoint.Palm != null;

        /// <summary>
        /// True on a magazine's palm grip whose hand sheet a TubeKit older than 1.2.0 wrote: the sheet has no palming
        /// points yet. The game names those grips with "Palm".
        /// </summary>
        internal static bool SheetTooOld(HandContext ctx)
        {
            if (ctx == null || !ctx.Ready || !(ctx.Kind is TubeKitMagazine) || ctx.SheetPoint == null || ctx.SheetPoint.Palm != null) return false;
            if (ctx.ItemSheet == null || (ctx.SheetPoint.Name ?? "").IndexOf("palm", StringComparison.OrdinalIgnoreCase) < 0) return false;
            string v = ctx.ItemSheet.TubeKit;
            return string.IsNullOrEmpty(v) || ItemExporter.OlderThan(v, FirstVersion);
        }

        static Matrix4x4 M(HandItemPlace p) => Matrix4x4.TRS(SheetMath.V(p.Pos), SheetMath.Q(p.Rot), Vector3.one);

        /// <summary>
        /// The second magazine's root in the first one's root frame, for one hand: frame * secondary * inverse(reference)
        /// * inverse(frame), so the second component sits where the game puts it and its root where it is from its component.
        /// </summary>
        internal static Matrix4x4 SecondRoot(HandItemPalm p, bool left)
        {
            if (p == null) return Matrix4x4.identity;
            var f = M(p.Frame);
            var r = M(left ? p.ReferenceLeft : p.ReferenceRight);
            var s = M(left ? p.SecondaryLeft : p.SecondaryRight);
            return f * s * r.inverse * f.inverse;
        }

        /// <summary>The line under the popup, or null: why Template's draws nothing.</summary>
        internal static string Why(HandContext ctx)
        {
            if (!Applies(ctx) || Show != PalmShow.Template) return null;
            if (TemplateGhost.RealSheet(ctx.Kind) != null) return null;
            return "Template's needs the item sheet of " + TemplateSheets.IdOf(TemplateSheets.TemplateOf(ctx.Kind)) + ". Make Sheets reads it.";
        }

        /// <summary>The item's own meshes that Yours draws a second time: drawn, switched on, with a mesh.</summary>
        internal static List<MeshRenderer> Renderers(TubeKitItem item)
        {
            var list = new List<MeshRenderer>();
            if (item == null) return list;
            foreach (var mr in item.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (!mr.enabled) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null) list.Add(mr);
            }
            return list;
        }

        static void BeforeScene(SceneView sv)
        {
            if (Show == PalmShow.Off || Event.current == null || Event.current.type != EventType.Repaint || sv == null || sv.camera == null) return;
            try
            {
                var c = HandView.Target();
                if (c == null || !StageUtility.IsGameObjectRenderedByCamera(c.gameObject, sv.camera)) return;
                var ctx = HandContext.Of(c);
                if (!Applies(ctx)) return;
                var root = ctx.Item.transform;
                var rootW = Matrix4x4.TRS(root.position, root.rotation, Vector3.one);
                foreach (bool left in new[] { false, true })
                {
                    if (!HandTool.Visible(left)) continue;
                    var second = rootW * SecondRoot(ctx.SheetPoint.Palm, left);
                    if (Show == PalmShow.Yours) DrawYours(ctx.Item, second * rootW.inverse, sv.camera);
                    else DrawTemplate(ctx.Kind, second, sv.camera);
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        static void DrawYours(TubeKitItem item, Matrix4x4 move, Camera cam)
        {
            foreach (var mr in Renderers(item))
            {
                var mesh = mr.GetComponent<MeshFilter>().sharedMesh;
                var mats = mr.sharedMaterials;
                var at = move * mr.transform.localToWorldMatrix;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var mat = mats.Length == 0 ? null : mats[Mathf.Min(s, mats.Length - 1)];
                    if (mat == null) continue;
                    Graphics.DrawMesh(mesh, at, mat, mr.gameObject.layer, cam, s, null, mr.shadowCastingMode, mr.receiveShadows);
                }
            }
        }

        static void DrawTemplate(Component kind, Matrix4x4 secondRoot, Camera cam)
        {
            var real = TemplateGhost.RealSheet(kind);
            if (real == null) return;
            var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(kind), TemplateSheets.KindOf(kind));
            foreach (var kv in TemplateGhost.RealModel(kind, real, sheet))
                ItemDraw.Draw(real, kv.Key, secondRoot * kv.Value.Key, ItemDraw.Part, cam);
        }
    }
}
