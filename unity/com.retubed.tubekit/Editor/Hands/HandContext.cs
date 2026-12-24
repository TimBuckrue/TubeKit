// What the hand tool needs to know about one TubeKit Hand Shapes: the item, the game item its grab point comes from, the
// hand sheet and that item's file, the grab point in it, the game's shapes, and where the grab point is in the scene.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class HandContext
    {
        internal TubeKitHandShapes Shapes;
        internal TubeKitItem Item;
        /// <summary>The round, magazine, or gun the item is made from a template with, or null on a prop or an attachment.</summary>
        internal Component Kind;
        /// <summary>The TubeKit Grab Point on the component's GameObject, on a prop or an attachment.</summary>
        internal TubeKitGrabPoint Point;
        /// <summary>The game item whose hand shapes the grab point has: the template, or the item the grab point copies.</summary>
        internal string ItemId = "";
        /// <summary>The grab point's name, path, or (root) on a template; the copied point's name on a prop (empty: the first).</summary>
        internal string PointName = "";
        internal HandSheet Sheet;
        internal HandItemSheet ItemSheet;
        internal HandItemGrabPoint SheetPoint;
        internal HandGrip Grip;
        /// <summary>The grab point's place in the world.</summary>
        internal Frame Place = Frame.Identity;
        /// <summary>One line on what is missing to draw the hand, or null.</summary>
        internal string Missing;
        /// <summary>One line on what is missing to draw the game's shapes (the hand is drawn from the rest shape), or null.</summary>
        internal string Note;
        /// <summary>True when Read Hands would help: the sheet or the item's file is missing or does not read.</summary>
        internal bool NeedsRun;

        internal bool Ready => Grip != null;

        internal static Frame FrameOf(Transform t) =>
            new Frame(new V3(t.position.x, t.position.y, t.position.z), new Q4(t.rotation.x, t.rotation.y, t.rotation.z, t.rotation.w).Normalized);

        internal static Vector3 Vec(V3 v) => new Vector3((float)v.X, (float)v.Y, (float)v.Z);
        internal static Quaternion Rot(Q4 q) => new Quaternion((float)q.X, (float)q.Y, (float)q.Z, (float)q.W);
        internal static V3 V(Vector3 v) => new V3(v.x, v.y, v.z);
        internal static Q4 Q(Quaternion q) => new Q4(q.x, q.y, q.z, q.w).Normalized;

        internal static HandContext Of(TubeKitHandShapes shapes)
        {
            var c = new HandContext { Shapes = shapes };
            if (shapes == null) { c.Missing = "Nothing selected."; return c; }
            c.Item = Ui.ItemOf(shapes.gameObject);
            c.Kind = c.Item != null ? TemplateGhost.KindOf(c.Item) : null;
            c.Place = FrameOf(shapes.transform);
            // on a template kind without a TubeKit Grab Point here, the component names a template's grab point, or must
            bool template = shapes.NamesTemplatePoint || (c.Kind != null && shapes.GetComponent<TubeKitGrabPoint>() == null);
            if (template)
            {
                c.PointName = (shapes.grabPoint ?? "").Trim();
                if (c.Kind == null)
                {
                    c.Missing = c.Item == null ? "This is not part of an item. Put it under a GameObject with a TubeKit Item."
                                               : "The item is not made from a template. Leave Grip empty and put this on a TubeKit Grab Point.";
                    return c;
                }
                c.ItemId = TemplateSheets.IdOf(TemplateSheets.TemplateOf(c.Kind));
                if (c.ItemId.Length == 0) { c.Missing = "The item has no template yet."; return c; }
            }
            else
            {
                c.Point = shapes.GetComponent<TubeKitGrabPoint>();
                if (c.Point == null)
                {
                    c.Missing = "No TubeKit Grab Point on this GameObject. Add one, or name a template's grab point.";
                    return c;
                }
                c.ItemId = (c.Point.copyFrom ?? "").Trim();
                c.PointName = (c.Point.copyPoint ?? "").Trim();
            }

            var sr = HandSheets.Sheet();
            if (sr == null) { c.Missing = "No hand sheet in this project."; c.NeedsRun = true; return c; }
            if (sr.Value == null) { c.Missing = "The hand sheet does not read: " + sr.Error + " Read it again."; c.NeedsRun = true; return c; }
            c.Sheet = sr.Value;
            if (c.ItemId.Length == 0)
            {
                // a grab point that copies no game item: the rest shape only
                c.Grip = HandGrip.Of(c.Sheet, null);
                c.Note = "The grab point copies no game item, so the hand starts open.";
                return c;
            }
            // without the game's shapes a change would be made against the wrong hand: nothing is drawn
            var ir = HandSheets.Item(c.ItemId);
            if (ir == null || ir.Value == null)
            {
                c.Missing = ir == null ? "No hand sheet of " + c.ItemId + " in this project." : "The hand sheet of " + c.ItemId + " does not read: " + ir.Error + " Read it again.";
                c.NeedsRun = true;
                return c;
            }
            c.ItemSheet = ir.Value;
            c.SheetPoint = Find(c.ItemSheet, c.PointName, !template);
            if (c.SheetPoint == null)
            {
                c.Missing = template && c.PointName.Length == 0 ? "Choose one of the template's grab points in Grip."
                          : c.PointName.Length == 0 ? c.ItemId + " has no grab point." : c.ItemId + " has no grab point " + c.PointName + ".";
                return c;
            }
            c.Grip = HandGrip.Of(c.Sheet, c.SheetPoint);
            Placed(c);
            return c;
        }

        /// <summary>A grab point of the item's file by path, then by name. On a prop an empty name is the first grab point.</summary>
        internal static HandItemGrabPoint Find(HandItemSheet sheet, string name, bool firstWhenEmpty)
        {
            if (sheet == null) return null;
            if (string.IsNullOrEmpty(name)) return firstWhenEmpty && sheet.GrabPoints.Count > 0 ? sheet.GrabPoints[0] : null;
            string path = name == TubeKitHandShapes.RootPoint ? "" : name;
            var byPath = sheet.GrabPoint(path);
            if (byPath != null) return byPath;
            foreach (var g in sheet.GrabPoints) if (g.Name == name) return g;
            return null;
        }

        /// <summary>
        /// On a template kind, where the grab point is: its place in the item's file, in the root's frame, moved as the
        /// gun's points move the template's objects (TemplatePlaces). The component's own place when the file has none.
        /// </summary>
        static void Placed(HandContext c)
        {
            // a place that cannot be worked out leaves the hand on the component's own node
            try { PlaceOnTemplate(c); }
            catch (Exception) { }
        }

        static void PlaceOnTemplate(HandContext c)
        {
            if (c.Kind == null || !c.Shapes.NamesTemplatePoint || c.SheetPoint == null) return;
            var root = c.Item.transform;
            var rootFrame = new Frame(V(root.position), Q(root.rotation));
            var pos = SheetMath.V(c.SheetPoint.Pos);
            var rot = SheetMath.Q(c.SheetPoint.Rot);
            if (c.Kind is TubeKitFirearm gun)
            {
                var sheet = TemplateSheets.Get(gun.template, "firearm");
                if (sheet != null)
                {
                    var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
                    // the nearest object at or above the grab point's that the sheet has
                    string best = null;
                    foreach (var o in sheet.Objects)
                        if (SheetMath.Under(c.SheetPoint.Path, o.Path) && (best == null || o.Path.Length > best.Length)) best = o.Path;
                    if (best != null && moved.Objects.TryGetValue(best, out var now))
                    {
                        TemplateSheetObject was = null;
                        foreach (var o in sheet.Objects) if (o.Path == best) was = o;
                        var wasPos = SheetMath.V(was.Pos);
                        var turn = now.Rot * Quaternion.Inverse(SheetMath.Q(was.Rot));
                        pos = now.Pos + turn * (pos - wasPos);
                        rot = turn * rot;
                    }
                }
            }
            c.Place = rootFrame.Then(V(pos), Q(rot));
        }

        /// <summary>The item IDs Read Hands asks for: this one, then those the folder has a file of already.</summary>
        internal List<string> RunIds()
        {
            var ids = new List<string>();
            if (!string.IsNullOrEmpty(ItemId)) ids.Add(ItemId);
            foreach (var id in HandSheets.ItemIds()) if (!ids.Contains(id)) ids.Add(id);
            return ids;
        }
    }
}
