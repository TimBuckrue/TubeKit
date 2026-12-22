// Where the run time puts a gun template's objects and points once the item's points have moved them
// (src\Items\Backend\Templates\FirearmTemplates.cs, Edit, step 1), from the template's sheet:
//
// - action: the chamber, the slide, the bolt, the barrel, and the magazine well move by the offset from the
//   template's chamber to the item's action point, and the muzzle with them when the item has no muzzle point. Only
//   the position: the template's magazines still feed.
// - muzzle, mainGrip, foreGrip, stock, and each rail:<name>: the object at the template's point is set to the item's
//   point, and everything under it goes with it.
//
// - pivot: a part bound with Pivot on (not the slide, the bolt, or the barrel) is then moved to its node's origin,
//   keeping its own direction (step 2, the bindings).
//
// What the action and the muzzle move is the sheet's own list (firearm.actionMoves and muzzleMoves), from the run time.
// A sheet older than those lists gives a list made from its roles and points: the chamber, the slide, the bolt, the
// barrel, the first well, and the muzzle. What nothing moves stays where the sheet has it, in the template root's frame.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    /// <summary>A place in the template root's frame.</summary>
    internal struct SheetPlace
    {
        internal Vector3 Pos;
        internal Quaternion Rot;

        internal SheetPlace(Vector3 pos, Quaternion rot)
        {
            Pos = pos;
            Rot = rot;
        }
    }

    /// <summary>The template's objects and points after the item's points moved them.</summary>
    internal sealed class MovedTemplate
    {
        /// <summary>Each object by its path.</summary>
        internal readonly Dictionary<string, SheetPlace> Objects = new Dictionary<string, SheetPlace>(StringComparer.Ordinal);
        /// <summary>Each point by its name, where it ends up.</summary>
        internal readonly Dictionary<string, SheetPlace> Points = new Dictionary<string, SheetPlace>(StringComparer.Ordinal);
        /// <summary>Each point by its name, where the sheet has it.</summary>
        internal readonly Dictionary<string, SheetPlace> Original = new Dictionary<string, SheetPlace>(StringComparer.Ordinal);
        /// <summary>The paths of the objects a point or a pivot moved.</summary>
        internal readonly HashSet<string> Moved = new HashSet<string>(StringComparer.Ordinal);
    }

    internal static class TemplatePlaces
    {
        static readonly string[] Ordered = { "muzzle", "mainGrip", "foreGrip", "stock" };

        /// <summary>A gun's points in its root's frame, by the sheet's name of each: the first of each name, active ones only.</summary>
        internal static Dictionary<string, SheetPlace> ItemPoints(TubeKitFirearm gun)
        {
            var points = new Dictionary<string, SheetPlace>(StringComparer.Ordinal);
            if (gun == null) return points;
            var root = gun.transform;
            var inv = Quaternion.Inverse(root.rotation);
            foreach (var p in gun.GetComponentsInChildren<TubeKitPoint>(false))
            {
                string key = SheetMath.PointKey(p.role, p.railName);
                if (key == null || points.ContainsKey(key)) continue;
                if (p.role == PointRole.Rail && (p.railName ?? "").Trim().Length == 0) continue;
                points[key] = new SheetPlace(root.InverseTransformPoint(p.transform.position), inv * p.transform.rotation);
            }
            return points;
        }

        /// <summary>True for the parts the action point places: they take no pivot.</summary>
        internal static bool PlacedByAction(PartRole role) => role == PartRole.Slide || role == PartRole.Bolt || role == PartRole.Barrel ||
                                                              role == PartRole.BreechBlock || role == PartRole.Cylinder || role == PartRole.Crane;

        /// <summary>The template objects a gun's parts with Pivot on move to, with each node's origin in the root's frame.</summary>
        internal static List<KeyValuePair<string, Vector3>> Pivots(TubeKitFirearm gun, TemplateSheet sheet)
        {
            var list = new List<KeyValuePair<string, Vector3>>();
            if (gun == null || sheet == null) return list;
            foreach (var part in gun.GetComponentsInChildren<TubeKitPart>(false))
            {
                if (!part.pivot || PlacedByAction(part.role) || part.gameObject == gun.gameObject) continue;
                var o = SheetMath.Bound(sheet, part.role, part.objectName);
                if (o == null || o.Path.Length == 0) continue;
                list.Add(new KeyValuePair<string, Vector3>(o.Path, gun.transform.InverseTransformPoint(part.transform.position)));
            }
            return list;
        }

        /// <summary>The template of the sheet with the item's points and pivots applied, as the run time applies them.</summary>
        internal static MovedTemplate Move(TemplateSheet sheet, IDictionary<string, SheetPlace> item, IList<KeyValuePair<string, Vector3>> pivots = null)
        {
            var m = new MovedTemplate();
            if (sheet == null) return m;
            item = item ?? new Dictionary<string, SheetPlace>();
            var start = new Dictionary<string, SheetPlace>(StringComparer.Ordinal);
            foreach (var o in sheet.Objects)
            {
                var place = new SheetPlace(SheetMath.V(o.Pos), SheetMath.Q(o.Rot));
                start[o.Path] = place;
                m.Objects[o.Path] = place;
            }

            // the action: a move of position only, of the topmost of what it moves
            var action = sheet.Point("action");
            if (action != null && action.Path != null && item.TryGetValue("action", out var to) && m.Objects.ContainsKey(action.Path))
            {
                var offset = to.Pos - m.Objects[action.Path].Pos;
                var f = sheet.Firearm;
                List<string> moved;
                if (f != null && f.ActionMoves.Count > 0)
                {
                    // the run time's own list: the muzzle and its mount go to a muzzle point instead, when there is one
                    moved = new List<string>(f.ActionMoves);
                    if (item.ContainsKey("muzzle")) moved.RemoveAll(p => f.MuzzleMoves.Contains(p));
                }
                else
                {
                    moved = new List<string> { action.Path, RolePath(sheet, "slide"), RolePath(sheet, "bolt"), RolePath(sheet, "barrel") };
                    var well = sheet.Point("well");
                    if (well != null) moved.Add(well.Path);
                    if (!item.ContainsKey("muzzle"))
                    {
                        var muzzle = sheet.Point("muzzle");
                        if (muzzle != null) moved.Add(muzzle.Path);
                    }
                }
                foreach (var top in Topmost(moved))
                    foreach (var o in sheet.Objects)
                        if (SheetMath.Under(o.Path, top))
                        {
                            var p = m.Objects[o.Path];
                            m.Objects[o.Path] = new SheetPlace(p.Pos + offset, p.Rot);
                        }
            }

            // each other point: its object set to the item's point, with what is under it
            var keys = new List<string>(Ordered);
            foreach (var kv in sheet.Points)
                if (kv.Key.StartsWith(TubeKit.Backend.PackageReader.RailPoint, StringComparison.Ordinal)) keys.Add(kv.Key);
            foreach (var key in keys)
            {
                var sp = sheet.Point(key);
                if (sp == null || string.IsNullOrEmpty(sp.Path) || !item.TryGetValue(key, out var target) || !m.Objects.ContainsKey(sp.Path)) continue;
                // the muzzle's mount, when it is not under the muzzle, keeps its place against the muzzle
                var with = key == "muzzle" && sheet.Firearm != null && sheet.Firearm.MuzzleMoves.Count > 1
                    ? sheet.Firearm.MuzzleMoves.GetRange(1, sheet.Firearm.MuzzleMoves.Count - 1) : null;
                string path = key == "muzzle" && sheet.Firearm != null && sheet.Firearm.MuzzleMoves.Count > 0 && m.Objects.ContainsKey(sheet.Firearm.MuzzleMoves[0])
                    ? sheet.Firearm.MuzzleMoves[0] : sp.Path;
                SetRigid(sheet, m.Objects, path, target, with);
            }

            // the pivots: each part moved to its node's origin, keeping its own direction
            if (pivots != null)
                foreach (var kv in pivots)
                    if (m.Objects.TryGetValue(kv.Key, out var at)) SetRigid(sheet, m.Objects, kv.Key, new SheetPlace(kv.Value, at.Rot));

            foreach (var kv in m.Objects)
            {
                var was = start[kv.Key];
                if ((kv.Value.Pos - was.Pos).sqrMagnitude > 1e-12f || Quaternion.Angle(kv.Value.Rot, was.Rot) > 0.01f) m.Moved.Add(kv.Key);
            }

            // the points go with their objects
            foreach (var kv in sheet.Points)
            {
                var p = kv.Value;
                var orig = new SheetPlace(SheetMath.V(p.Pos), SheetMath.Q(p.Rot));
                m.Original[kv.Key] = orig;
                if (p.Path == null || !start.TryGetValue(p.Path, out var was) || !m.Objects.TryGetValue(p.Path, out var now))
                {
                    m.Points[kv.Key] = orig;
                    continue;
                }
                var turn = now.Rot * Quaternion.Inverse(was.Rot);
                m.Points[kv.Key] = new SheetPlace(now.Pos + turn * (orig.Pos - was.Pos), turn * orig.Rot);
            }
            return m;
        }

        static string RolePath(TemplateSheet sheet, string role)
        {
            foreach (var kv in sheet.Roles) if (kv.Key == role) return kv.Value;
            return null;
        }

        /// <summary>The paths not under another of the list, the root and empty ones left out: the root never moves.</summary>
        static List<string> Topmost(List<string> paths)
        {
            var set = new List<string>();
            foreach (var p in paths) if (!string.IsNullOrEmpty(p) && !set.Contains(p)) set.Add(p);
            var top = new List<string>();
            foreach (var p in set)
            {
                bool under = false;
                foreach (var q in set) if (q != p && SheetMath.Under(p, q)) { under = true; break; }
                if (!under) top.Add(p);
            }
            return top;
        }

        /// <summary>
        /// Sets the object at path to the place, and moves everything under it the same way, with the objects of also
        /// and what is under them, as if they hung from it.
        /// </summary>
        static void SetRigid(TemplateSheet sheet, Dictionary<string, SheetPlace> objects, string path, SheetPlace target, List<string> also = null)
        {
            if (path.Length == 0) return;
            var x = objects[path];
            var turn = target.Rot * Quaternion.Inverse(x.Rot);
            foreach (var o in sheet.Objects)
            {
                bool with = SheetMath.Under(o.Path, path);
                if (!with && also != null)
                    foreach (var a in also) if (a.Length > 0 && SheetMath.Under(o.Path, a)) { with = true; break; }
                if (!with) continue;
                var p = objects[o.Path];
                objects[o.Path] = new SheetPlace(target.Pos + turn * (p.Pos - x.Pos), turn * p.Rot);
            }
        }
    }
}
