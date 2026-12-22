// The rules of hand shapes on a PkgItem (docs\ITEM_PACKAGE.md, "Hand shapes"), shared by the exporter, the importer's
// round trip, and the checks. Unity-free: tests\unity\ compiles it on plain .NET with the shared reader and the hand
// sheet's reader.
//
// - What is written: a joint whose change is no turn, a wrist move of none, and a wrist turn of none are left out. A
//   hand of the main shape with base game and nothing else is left out: it is the game's hand, as no hand is. A hand
//   of a state with base game and nothing else is kept: it keeps the game's state, where no hand follows the main shape.
//   A shape left with no hand is not written.
// - The canonical order for comparing: shapes by grab point, the main shape first, then by blend ID.
// - A template's grab point as the game finds it, by object name, by path under the root, or "(root)", in a hand sheet.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal static class HandShapeModel
    {
        /// <summary>A turn closer than this to none, in degrees, is no change.</summary>
        internal const double SameDegrees = 0.01;
        /// <summary>A wrist move shorter than this, in meters, is none.</summary>
        internal const float SameMeters = 1e-6f;
        /// <summary>The reader takes a rotation whose length is within this of 1.</summary>
        internal const double LengthTolerance = 0.01;
        internal const string RootPoint = "(root)";

        static readonly Regex BlendIdChars = new Regex("^[A-Za-z0-9_.-]+$");
        static readonly float[] Identity = { 0f, 0f, 0f, 1f };

        /// <summary>main, or a blend ID the reader takes.</summary>
        internal static bool IsShapeId(string s) => s == PkgHandShape.Main || (!string.IsNullOrEmpty(s) && BlendIdChars.IsMatch(s));

        static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);

        /// <summary>4 finite numbers of length 1 within LengthTolerance, as the reader takes a rotation.</summary>
        internal static bool IsRotation(float[] q)
        {
            if (q == null || q.Length != 4) return false;
            foreach (var x in q) if (!Finite(x)) return false;
            double len = Math.Sqrt((double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3]);
            return Math.Abs(len - 1.0) <= LengthTolerance;
        }

        /// <summary>3 finite numbers.</summary>
        internal static bool IsMove(float[] v)
        {
            if (v == null || v.Length != 3) return false;
            foreach (var x in v) if (!Finite(x)) return false;
            return true;
        }

        /// <summary>A rotation that turns nothing, within SameDegrees.</summary>
        internal static bool IsNoTurn(float[] q) => q == null || HandChange.Angle(q, Identity) < SameDegrees;

        internal static bool IsNoMove(float[] v) =>
            v == null || Math.Sqrt((double)v[0] * v[0] + (double)v[1] * v[1] + (double)v[2] * v[2]) < SameMeters;

        /// <summary>The rotation at length 1, its sign kept, as the reader keeps it.</summary>
        internal static float[] Unit(float[] q)
        {
            double len = Math.Sqrt((double)q[0] * q[0] + (double)q[1] * q[1] + (double)q[2] * q[2] + (double)q[3] * q[3]);
            if (len < 1e-9) return (float[])Identity.Clone();
            return new[] { (float)(q[0] / len), (float)(q[1] / len), (float)(q[2] / len), (float)(q[3] / len) };
        }

        /// <summary>
        /// The hand as it is written: the joints of no change, a move of none, and a turn of none left out, the joints in
        /// TubeKit's order. Null when nothing is left to say: base game, no joint, no wrist, on the main shape.
        /// </summary>
        internal static PkgHand Clean(PkgHand h, bool main)
        {
            if (h == null) return null;
            var c = new PkgHand { Base = h.Base == PkgHand.Rest ? PkgHand.Rest : PkgHand.Game };
            foreach (var name in HandJoints.Names)
                foreach (var kv in h.Joints)
                    if (kv.Key == name && kv.Value != null && !IsNoTurn(kv.Value))
                    {
                        c.Joints.Add(new KeyValuePair<string, float[]>(name, Unit(kv.Value)));
                        break;
                    }
            if (!IsNoMove(h.WristMove)) c.WristMove = (float[])h.WristMove.Clone();
            if (!IsNoTurn(h.WristTurn)) c.WristTurn = Unit(h.WristTurn);
            if (main && c.Base == PkgHand.Game && c.Joints.Count == 0 && !c.HasWrist) return null;
            return c;
        }

        /// <summary>The shape as it is written, or null when it has no hand left.</summary>
        internal static PkgHandShape Clean(PkgHandShape s)
        {
            if (s == null) return null;
            string id = string.IsNullOrEmpty(s.Shape) ? PkgHandShape.Main : s.Shape;
            bool main = id == PkgHandShape.Main;
            var c = new PkgHandShape { GrabPoint = s.GrabPoint, Shape = id, Left = Clean(s.Left, main), Right = Clean(s.Right, main) };
            return c.Left == null && c.Right == null ? null : c;
        }

        /// <summary>Orders a shape list as the comparison wants it: by grab point, the main shape first, then by blend ID.</summary>
        internal static int Order(PkgHandShape a, PkgHandShape b)
        {
            int k = string.CompareOrdinal(a.GrabPoint, b.GrabPoint);
            if (k != 0) return k;
            if (a.IsMain != b.IsMain) return a.IsMain ? -1 : 1;
            return string.CompareOrdinal(a.Shape, b.Shape);
        }

        /// <summary>Every shape of the item as it is written, in the canonical order. For comparing two packages.</summary>
        internal static void Canonical(PkgItem it)
        {
            var list = new List<PkgHandShape>();
            foreach (var s in it.HandShapes)
            {
                var c = Clean(s);
                if (c != null) list.Add(c);
            }
            // a stable sort: List.Sort is not
            var keyed = new List<KeyValuePair<int, PkgHandShape>>();
            for (int k = 0; k < list.Count; k++) keyed.Add(new KeyValuePair<int, PkgHandShape>(k, list[k]));
            keyed.Sort((x, y) => { int o = Order(x.Value, y.Value); return o != 0 ? o : x.Key.CompareTo(y.Key); });
            it.HandShapes.Clear();
            foreach (var kv in keyed) it.HandShapes.Add(kv.Value);
        }

        // ------------------------------------------------------------------------------------------ the hand sheet
        /// <summary>A sheet path without the "#2" a second sibling of a name gets, as the game names the path.</summary>
        internal static string GamePath(string sheetPath)
        {
            if (string.IsNullOrEmpty(sheetPath)) return "";
            var parts = sheetPath.Split('/');
            for (int k = 0; k < parts.Length; k++)
            {
                int h = parts[k].LastIndexOf('#');
                if (h > 0)
                {
                    bool digits = h < parts[k].Length - 1;
                    for (int j = h + 1; j < parts[k].Length; j++) if (parts[k][j] < '0' || parts[k][j] > '9') digits = false;
                    if (digits) parts[k] = parts[k].Substring(0, h);
                }
            }
            return string.Join("/", parts);
        }

        /// <summary>
        /// The sheet's grab points a hand shape's grabPoint finds, as the game finds them: every grab point of that
        /// object name, or of that path under the root, "(root)" for the root's own. Empty when none.
        /// </summary>
        internal static List<HandItemGrabPoint> SheetPoints(HandItemSheet sheet, string grabPoint)
        {
            var r = new List<HandItemGrabPoint>();
            if (sheet == null || string.IsNullOrEmpty(grabPoint)) return r;
            foreach (var g in sheet.GrabPoints)
            {
                if (g == null) continue;
                string path = string.IsNullOrEmpty(g.Path) ? RootPoint : GamePath(g.Path);
                if (g.Name == grabPoint || path == grabPoint) r.Add(g);
            }
            return r;
        }

        /// <summary>The names a hand shape can give the sheet's grab points: each one's path, or "(root)".</summary>
        internal static List<string> SheetPointNames(HandItemSheet sheet)
        {
            var r = new List<string>();
            if (sheet == null) return r;
            foreach (var g in sheet.GrabPoints)
            {
                if (g == null) continue;
                string n = string.IsNullOrEmpty(g.Path) ? RootPoint : GamePath(g.Path);
                if (!r.Contains(n)) r.Add(n);
            }
            return r;
        }

        /// <summary>The blend IDs of the grab points' alternates, each once, in the sheet's order.</summary>
        internal static List<string> BlendIds(IEnumerable<HandItemGrabPoint> points)
        {
            var r = new List<string>();
            foreach (var g in points)
            {
                if (g == null) continue;
                foreach (var a in g.Alternates)
                {
                    string id = a?.Blend?.Id;
                    if (!string.IsNullOrEmpty(id) && !r.Contains(id)) r.Add(id);
                }
            }
            return r;
        }

        /// <summary>The grab point of a game item that a prop's grab point copies: copyPoint by object name, else the first.</summary>
        internal static HandItemGrabPoint CopiedPoint(HandItemSheet sheet, string copyPoint)
        {
            if (sheet == null || sheet.GrabPoints.Count == 0) return null;
            if (string.IsNullOrEmpty(copyPoint)) return sheet.GrabPoints[0];
            foreach (var g in sheet.GrabPoints) if (g != null && g.Name == copyPoint) return g;
            return null;
        }

        /// <summary>A list in words: "a", "a and b", "a, b, and c".</summary>
        internal static string Words(IList<string> items)
        {
            if (items == null || items.Count == 0) return "";
            if (items.Count == 1) return items[0];
            if (items.Count == 2) return items[0] + " and " + items[1];
            var head = new List<string>(items);
            head.RemoveAt(head.Count - 1);
            return string.Join(", ", head) + ", and " + items[items.Count - 1];
        }
    }
}
