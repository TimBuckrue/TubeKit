// Move Grip to Hand: a hand moved far off its grip on the main shape becomes a move of the grip itself.
//
// The game holds an item at its grab point. On a grip that matches the controller (poseMatching Controller, as a gun's
// main and fore grips are) the hold comes from the controller's offsets, not from the hand shape, so a hand shape whose
// wrist is moved far off the grab point draws the hand far off the player's own hand, and a gun still aims from the
// grab point. The grip itself must move: on a gun its TubeKit Point (Main Grip or Fore Grip, TemplatePlaces), on a prop
// or an attachment, such as a foregrip, the TubeKit Grab Point's own GameObject.
//
// The press moves the grip by T, the move that takes the game's main wrist (or the open hand's, for a main shape made
// from nothing) onto the drawn main wrist, in the grab point's frame. The wrist of the hand the sliders change is then
// given back T's inverse on the main shape and on every state with changes of its own, so each of those draws where it
// did. States that follow the main shape follow it from the new grip. The other hand keeps its changes and moves with
// the grip. The children of a moved GameObject keep their place in the world. One undo step.
using System;
using System.Collections.Generic;
using System.Globalization;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class GripMove
    {
        internal const string Label = "Move Grip to Hand";
        internal const string Tip = "Moves the grip to where the hand is drawn, so the game holds the item there. The hand stays where it is.";
        internal const string RootLine = "Put the TubeKit Grab Point on a child of its own to move the grip.";
        /// <summary>A main shape's wrist this far off its grip gets the line: 2 cm, or 20 degrees.</summary>
        internal const double FarMeters = 0.02, FarDegrees = 20.0;

        /// <summary>The gun grip a TubeKit Point moves, for the hand shapes' grab point, or null.</summary>
        internal static PointRole? GunRole(HandContext ctx)
        {
            if (ctx == null || !ctx.Ready || !(ctx.Kind is TubeKitFirearm gun) || ctx.SheetPoint == null || !ctx.Shapes.NamesTemplatePoint) return null;
            if (ctx.SheetPoint.MainGrip) return PointRole.MainGrip;
            var t = TemplateSheets.Get(gun.template, "firearm");
            var at = t != null ? t.Point("foreGrip") : null;
            if (at != null && !string.IsNullOrEmpty(at.Path) && SheetMath.Under(ctx.SheetPoint.Path, at.Path)) return PointRole.ForeGrip;
            return null;
        }

        /// <summary>True when the press can move the grip: a gun grip a point moves, or a TubeKit Grab Point not on the item's root.</summary>
        internal static bool CanMove(HandContext ctx, out bool onRoot)
        {
            onRoot = false;
            if (ctx == null || !ctx.Ready) return false;
            // a gun's grip is placed by its template's sheet: without one, where the grip is cannot be known
            if (ctx.Kind is TubeKitFirearm gun) return GunRole(ctx) != null && TemplateSheets.Get(gun.template, "firearm") != null;
            if (ctx.Kind != null) return false;
            if (ctx.Point == null || ctx.Item == null) return false;
            onRoot = ctx.Point.transform == ctx.Item.transform;
            return !onRoot;
        }

        /// <summary>
        /// The grip's move for one hand, in the grab point's frame: it takes the main shape's base wrist onto the drawn main
        /// wrist. Identity when the main shape has no changes for that hand.
        /// </summary>
        internal static Frame Offset(HandContext ctx, bool left)
        {
            var e = ctx != null && ctx.Ready ? HandData.Read(ctx.Shapes, HandShape.Main, left) : null;
            if (e == null || !e.Given) return Frame.Identity;
            var b = HandShapes.Base(ctx.Grip, -1, left, e.Rest);
            if (b == null) return Frame.Identity;
            int w = HandJoints.Wrist;
            var rot = e.Turn.Normalized;
            return new Frame(b.Pos[w] + e.Move - rot * b.Pos[w], rot);
        }

        /// <summary>The line on a main shape moved far off its grip, or null: "The right hand is moved 31 cm off its grip."</summary>
        internal static string Line(HandContext ctx, bool left)
        {
            if (ctx == null || !ctx.Ready) return null;
            if (ctx.Kind != null && GunRole(ctx) == null) return null;
            if (ctx.Kind == null && ctx.Point == null) return null;
            var e = HandData.Read(ctx.Shapes, HandShape.Main, left);
            if (e == null || !e.Given) return null;
            double m = e.Move.Length, deg = Q4.Angle(e.Turn.Normalized, Q4.Identity);
            bool far = m >= FarMeters, turned = deg >= FarDegrees;
            if (!far && !turned) return null;
            string hand = left ? "The left hand" : "The right hand";
            string cm = (m * 100.0).ToString(m >= 0.1 ? "0" : "0.0", CultureInfo.InvariantCulture) + " cm";
            string d = Math.Round(deg).ToString("0", CultureInfo.InvariantCulture) + " degrees";
            if (far && turned) return hand + " is moved " + cm + " and turned " + d + " off its grip.";
            return far ? hand + " is moved " + cm + " off its grip." : hand + " is turned " + d + " on its grip.";
        }

        /// <summary>The line and the button, under Main in the hand shapes' inspector.</summary>
        internal static void Gui(HandContext ctx, bool left)
        {
            string line = Line(ctx, left);
            if (line == null) return;
            bool can = CanMove(ctx, out bool onRoot);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(line, Ui.Mini);
                if (can && GUILayout.Button(new GUIContent(Label, Tip), GUILayout.Width(130f)))
                    Ui.Later(() => Apply(ctx.Shapes, left));
            }
            if (onRoot) PartGui.Help(RootLine);
        }

        /// <summary>Moves the grip to the hand for one hand, as one undo step. False when nothing could move.</summary>
        internal static bool Apply(TubeKitHandShapes c, bool left)
        {
            var ctx = HandContext.Of(c);
            if (!CanMove(ctx, out _)) return false;
            var t = Offset(ctx, left);
            if (V3.Distance(t.P, V3.Zero) < 1e-7 && Q4.Angle(t.R, Q4.Identity) < 1e-5) return false;
            var g = ctx.Place;
            var moved = g.Then(t);
            var delta = moved.Then(g.Inverse);      // the world move: delta * g = moved

            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName(Label);
            if (ctx.Kind is TubeKitFirearm gun) MovePoint(gun, GunRole(ctx).Value, delta, ctx.Place);
            else MoveKeepingChildren(ctx.Point.transform, delta);
            Unmove(c, ctx.Grip, left, t);
            Undo.CollapseUndoOperations(group);
            ExportCache.Bump();
            SceneView.RepaintAll();
            return true;
        }

        static Frame WorldOf(Transform x) => HandContext.FrameOf(x);

        static void Set(Transform x, Frame f) => x.SetPositionAndRotation(HandContext.Vec(f.P), HandContext.Rot(f.R.Normalized));

        /// <summary>Moves a GameObject by a world move, its children staying where they are in the world.</summary>
        static void MoveKeepingChildren(Transform x, Frame delta)
        {
            var kids = new List<KeyValuePair<Transform, Frame>>();
            foreach (Transform k in x) kids.Add(new KeyValuePair<Transform, Frame>(k, WorldOf(k)));
            Undo.RecordObject(x, Label);
            foreach (var kv in kids) Undo.RecordObject(kv.Key, Label);
            Set(x, delta.Then(WorldOf(x)));
            foreach (var kv in kids) Set(kv.Key, kv.Value);
        }

        static string RoleName(PointRole role) => role == PointRole.ForeGrip ? "Fore Grip" : "Main Grip";

        /// <summary>
        /// The gun's point of the role moved by the world move, the first switched on as the run time takes it. One on a
        /// GameObject with other points goes to a GameObject of its own, so the others stay. With no point yet, a child
        /// of the gun's root gets one where the template's point is moved to.
        /// </summary>
        static void MovePoint(TubeKitFirearm gun, PointRole role, Frame delta, Frame grip)
        {
            TubeKitPoint found = null;
            foreach (var p in gun.GetComponentsInChildren<TubeKitPoint>(false))
                if (p.role == role) { found = p; break; }
            if (found != null && found.GetComponents<TubeKitPoint>().Length == 1)
            {
                MoveKeepingChildren(found.transform, delta);
                return;
            }
            Frame from;
            if (found != null) from = WorldOf(found.transform);
            else
            {
                var sheet = TemplateSheets.Get(gun.template, "firearm");
                var at = sheet != null ? sheet.Point(role == PointRole.ForeGrip ? "foreGrip" : "mainGrip") : null;
                var root = gun.transform;
                from = at != null ? WorldOf(root).Then(V3.Of(at.Pos), Q4.Of(at.Rot)) : grip;
            }
            var go = new GameObject(RoleName(role));
            Undo.RegisterCreatedObjectUndo(go, Label);
            Undo.SetTransformParent(go.transform, gun.transform, Label);
            go.transform.localScale = Vector3.one;
            Set(go.transform, delta.Then(from));
            var point = Undo.AddComponent<TubeKitPoint>(go);
            point.role = role;
            EditorUtility.SetDirty(point);
            if (found != null) Undo.DestroyObjectImmediate(found);
        }

        /// <summary>
        /// The hand's main shape and its states with changes of their own drawn where they were, on the grip moved by t:
        /// each wrist given t's inverse.
        /// </summary>
        static void Unmove(TubeKitHandShapes c, HandGrip grip, bool left, Frame t)
        {
            if (c.shapes == null) return;
            var ti = t.Inverse;
            int w = HandJoints.Wrist;
            var ids = new List<string>();
            foreach (var s in c.shapes) if (s != null && !ids.Contains(s.shape)) ids.Add(s.shape);
            foreach (var id in ids)
            {
                var e = HandData.Read(c, id, left);
                if (e == null || !e.Given) continue;
                int k = id == HandShape.Main ? -1 : grip.StateOf(id);
                if (id != HandShape.Main && k < 0) continue;
                var b = HandShapes.Base(grip, k, left, e.Rest);
                if (b == null) continue;
                var drawn = new Frame(b.Pos[w] + e.Move, (e.Turn * b.Rot[w]).Normalized);
                var now = ti.Then(drawn);
                e.Move = now.P - b.Pos[w];
                e.Turn = (now.R * b.Rot[w].Inverse).Normalized;
                HandData.Write(c, id, left, e, Label);
            }
        }
    }
}
