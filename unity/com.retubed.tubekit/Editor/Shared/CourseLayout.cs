// COPY of src\Levels\Features\Course\CourseLayout.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// The layout hash of a course: what keys its board (CourseBoard.Game.cs), so a course whose layout changed starts a new
// board and keeps the old one. Every reader computes it the same way, and so can any writer of levels.json, such as a
// course editor: the Python validator (python\tubekit_py\levelfeatures\course.py, layout_hash) and TubeKit for Unity (a
// copy of this file in Editor\Shared) give the same hash, and the offline test holds them to it. docs\COURSES.md says
// it in full.
//
// The text, one line each, joined with a line feed (\n), no line feed at the end:
//   course 1
//   kit <kit>
//   start <x> <y> <z> <yaw>
//   stop <x> <y> <z> <yaw>                          each stop button, in the file's order
//   area <x> <y> <z> <yaw> <sx> <sy> <sz>           each area, in the file's order
//   target <type> <variant> <motion> <x> <y> <z> <qx> <qy> <qz> <qw> <rides>   each courseTarget spawn, in the file's
//                                                   order. motion is "-" for every type but animated, rides "-" without
//   item <id> <x> <y> <z> <qx> <qy> <qz> <qw>       each item spawn, in the file's order
//   node <parent> <x> <y> <z> <qx> <qy> <qz> <qw> <sx> <sy> <sz>          each node, in the file's order. parent is "-"
//   collider <shape> <cx> <cy> <cz> <numbers>       each collider of the node above it, after its center: box: the size's
//                                                   3 numbers. sphere: the radius. capsule: radius, height, axis.
//                                                   convexMesh and mesh: the mesh's vertex count and index count, then
//                                                   the 6 numbers of its bounds in items.json (min x, y, z, max x, y, z).
//                                                   A mesh items.json does not have: "0 0"
// A number is the 32-bit float the file holds, rounded to 3 decimal places (a millimeter, and a thousandth of a degree),
// written with no trailing zeros and no "-" before a 0, as 0.###: "1.5", "-0.25", "0". The hash is the first 12 hex
// digits (lowercase) of the SHA-256 of the text in UTF-8.
//
// What changes the hash: anything about what is shot, from where, and what blocks a shot or a step. What does not: the
// names, texts, pictures, pack, medals, materials, lights, sounds, and sky.
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace TubeKit.Backend
{
    internal static class CourseLayout
    {
        /// <summary>the course's layout hash: 12 hex digits</summary>
        internal static string Hash(LvlLevel l, PkgDoc items)
        {
            var text = Text(l, items);
            using (var sha = SHA256.Create())
            {
                var h = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                var sb = new StringBuilder();
                for (int i = 0; i < 6; i++) sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
                return sb.ToString();
            }
        }

        /// <summary>the text the hash is made of (see the head of this file)</summary>
        internal static string Text(LvlLevel l, PkgDoc items)
        {
            var c = CourseFeature.Of(l);
            var lines = new List<string> { "course 1" };
            if (c != null)
            {
                lines.Add("kit " + c.Kit);
                lines.Add("start " + V(c.Start.Pos) + " " + N(c.Start.Yaw));
                foreach (var s in c.Stops) lines.Add("stop " + V(s.Pos) + " " + N(s.Yaw));
                foreach (var a in c.Areas) lines.Add("area " + V(a.Pos) + " " + N(a.Yaw) + " " + V(a.Size));
            }
            foreach (var s in SpawnsFeature.Of(l))
            {
                var t = s.Parts.Get<CourseTarget>();
                if (t != null)
                {
                    lines.Add("target " + t.Type + " " + t.Variant + " " + (t.Type == "animated" ? t.Motion : "-") + " " + V(s.Pos) + " " + V(s.Rot) + " " + (t.Rides.HasValue ? t.Rides.Value.ToString(CultureInfo.InvariantCulture) : "-"));
                    continue;
                }
                var i = s.Parts.Get<ItemSpawn>();
                if (i != null) lines.Add("item " + i.Id + " " + V(s.Pos) + " " + V(s.Rot));
            }
            foreach (var n in l.Nodes)
            {
                lines.Add("node " + (n.Parent.HasValue ? n.Parent.Value.ToString(CultureInfo.InvariantCulture) : "-") + " " + V(n.Pos) + " " + V(n.Rot) + " " + V(n.Scale));
                foreach (var k in n.Colliders) lines.Add("collider " + k.Shape + " " + V(k.Center) + " " + Shape(k, items));
            }
            return string.Join("\n", lines.ToArray());
        }

        /// <summary>a collider's numbers after its center (see the head of this file)</summary>
        static string Shape(LvlCollider k, PkgDoc items)
        {
            switch (k.Shape)
            {
                case "box": return V(k.Size);
                case "sphere": return N(k.Radius);
                case "capsule": return N(k.Radius) + " " + N(k.Height) + " " + k.Axis.ToString(CultureInfo.InvariantCulture);
                default:
                    var m = k.Mesh.HasValue && items != null ? items.Mesh(k.Mesh.Value) : null;
                    if (m == null) return "0 0";
                    return m.V.ToString(CultureInfo.InvariantCulture) + " " + m.I.ToString(CultureInfo.InvariantCulture) + (m.Bounds != null ? " " + V(m.Bounds) : "");
            }
        }

        /// <summary>a number as the hash writes it: the float rounded to 3 places, no trailing zeros, no -0</summary>
        internal static string N(float f)
        {
            double v = System.Math.Round((double)f, 3);
            if (v == 0) return "0";
            return v.ToString("0.###", CultureInfo.InvariantCulture);
        }

        static string V(float[] a)
        {
            var parts = new string[a.Length];
            for (int k = 0; k < a.Length; k++) parts[k] = N(a[k]);
            return string.Join(" ", parts);
        }
    }
}
