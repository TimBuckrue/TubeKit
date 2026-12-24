// A gun template's motions for its sheet (SheetFirearm.Motions, "firearm.motions" of docs\TEMPLATE_SHEET.md): for each
// control TubeKit binds a motion of its own to (trigger, hammer, safety, selector, slideStop, magazineCatch), each
// animation entry the game moves it by, with the object it moves, how it moves it, the motion at the end of the travel,
// the motions at the points in between, and the names of the control's positions from 0 to 1. TubeKit for Unity draws a
// gun's own trigger pulled from them while the hand tool shows a trigger state, and shows the template's motion beside a
// part's own. Numbers only.
//
// The entries are PartMotions.Entries, the ones the role's object comes from (FirearmTemplates.Role, ActionTemplates.Role),
// so the first entry's object is the role's. A travel's 0 and 1 are the control's two ends, named as the package's
// motions name them: a trigger rest and pulled, a hammer down and back, a safety safe and fire, a slide stop down and up,
// a magazine catch rest and pressed. A selector's motion has a point for each of its positions, evenly spaced, in the
// selector's order.
//
// Game side: see PartMotions.cs.
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateSheetMotions
    {
        /// <summary>each role's entries into the sheet's motions, an empty list for a role the gun does not move</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Read(TemplateSheetFile f, GameObject root, Dictionary<Transform, string> paths)
        {
            var fs = f.Firearm;
            if (fs == null) return;
            if (fs.Motions == null) fs.Motions = new List<KeyValuePair<string, List<SheetMotion>>>();
            foreach (var kv in PackageReader.MotionPositions)
            {
                var list = new List<SheetMotion>();
                foreach (var e in PartMotions.Entries(root, kv.Key))
                {
                    var m = Motion(e, paths);
                    if (m != null) list.Add(m);
                }
                fs.Motions.Add(new KeyValuePair<string, List<SheetMotion>>(kv.Key, list));
            }
        }

        static SheetMotion Motion(PartMotions.Entry e, Dictionary<Transform, string> paths)
        {
            if (e.Transform == null || !paths.TryGetValue(e.Transform, out var path)) return null;
            var pts = PartMotions.Points(e);
            if (pts.Count == 0) return null;
            var m = new SheetMotion
            {
                Path = path,
                Type = PartMotions.TypeOf(e),
                End = V(pts[pts.Count - 1].Value),
                Additive = PartMotions.Additive(e),
                Positions = new List<string>(e.Positions),
            };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                // a selector's first position is a point only when it moves the object
                if (pts[i].Key <= 0f && e.Kind == PartMotions.Selector && pts[i].Value == Vector3.zero) continue;
                m.Keys.Add(new SheetMotionKey { At = pts[i].Key, Move = V(pts[i].Value) });
            }
            return m;
        }

        static float[] V(Vector3 v) => new[] { v.x, v.y, v.z };
    }
}
