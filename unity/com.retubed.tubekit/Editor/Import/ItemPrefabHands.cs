// An item's hand shapes, read backwards into TubeKit Hand Shapes (docs\ITEM_PACKAGE.md, "Hand shapes"), so an export
// writes them again. On a prop or an attachment the component goes on its grab point's GameObject, with Grab Point
// empty. On a round, a magazine, or a gun it goes on a child of the root of its own, one per grab point, named for it,
// placed where the item's hand sheet has the grab point, and at the root without a sheet.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static partial class ItemPrefab
    {
        /// <summary>The name of the child that holds a template grab point's hand shapes.</summary>
        internal static string HandHolderName(string grabPoint) =>
            "Hand Shapes " + (grabPoint == TubeKitHandShapes.RootPoint ? "root" : (grabPoint ?? "").Replace('/', ' '));

        static void HandShapes(GameObject root, PkgItem it, IssueList issues)
        {
            if (it.HandShapes.Count == 0) return;
            bool template = TemplateModel.IsTemplateKind(it.Kind);

            // a prop's grab points by the name the package gives them
            var points = new Dictionary<string, GameObject>(StringComparer.Ordinal);
            if (!template)
                foreach (var gp in root.GetComponentsInChildren<TubeKitGrabPoint>(true))
                {
                    string name = string.IsNullOrEmpty((gp.pointName ?? "").Trim()) ? gp.gameObject.name : gp.pointName;
                    if (!points.ContainsKey(name)) points[name] = gp.gameObject;
                }

            HandItemSheet sheet = null;
            if (template)
            {
                string t = it.Round != null ? it.Round.Template : it.Magazine != null ? it.Magazine.Template : it.Firearm != null ? it.Firearm.Template : null;
                try { sheet = HandItemSheets.Get(t); }
                catch (Exception e) { Debug.LogException(e); }
            }

            var made = new Dictionary<string, TubeKitHandShapes>(StringComparer.Ordinal);
            foreach (var s in it.HandShapes)
            {
                if (s == null || string.IsNullOrEmpty(s.GrabPoint)) continue;
                if (!made.TryGetValue(s.GrabPoint, out var c))
                {
                    GameObject go;
                    if (!template)
                    {
                        if (!points.TryGetValue(s.GrabPoint, out go))
                        {
                            issues.Warning("The hand shapes for the grab point " + s.GrabPoint + " were left out, as the item has no grab point of that name.", null, it.Id);
                            continue;
                        }
                    }
                    else
                    {
                        go = new GameObject(HandHolderName(s.GrabPoint));
                        go.transform.SetParent(root.transform, false);
                        var at = HandShapeModel.SheetPoints(sheet, s.GrabPoint);
                        if (at.Count > 0)
                        {
                            go.transform.localPosition = V3(at[0].Pos);
                            go.transform.localRotation = SheetMath.Q(at[0].Rot);
                        }
                    }
                    c = go.GetComponent<TubeKitHandShapes>();
                    if (c == null) c = go.AddComponent<TubeKitHandShapes>();
                    c.grabPoint = template ? s.GrabPoint : "";
                    c.shapes = new List<HandShape>();
                    made[s.GrabPoint] = c;
                }
                var shape = new HandShape(string.IsNullOrEmpty(s.Shape) ? HandShape.Main : s.Shape);
                SetHand(shape.left, s.Left);
                SetHand(shape.right, s.Right);
                c.shapes.Add(shape);
            }
        }

        static void SetHand(HandShapeHand h, PkgHand p)
        {
            h.Clear();
            if (p == null) return;
            h.given = true;
            h.baseShape = p.Base == PkgHand.Rest ? HandBase.Rest : HandBase.Game;
            foreach (var kv in p.Joints) h.joints.Add(new HandJointChange(kv.Key, Q(kv.Value)));
            h.wristMove = p.WristMove != null ? V3(p.WristMove) : Vector3.zero;
            h.wristTurn = p.WristTurn != null ? Q(p.WristTurn) : Quaternion.identity;
        }
    }
}
