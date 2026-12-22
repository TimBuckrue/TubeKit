// The tests' own comparison of two PkgDocs, field by field, independent of the package's PkgCompare. Walks every field
// of the package model by reflection, so a field added to the model is compared without a change here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using TubeKit.Backend;

namespace TubeKit.Unity.DevTests
{
    internal static class DocDiff
    {
        /// <summary>Fields that say how a reading went, not what the package holds.</summary>
        internal static readonly string[] ReadState = { "Skipped", "Warnings", "Error", "ErrorPath", "Broken", "IconMissing" };

        internal static List<string> Compare(PkgDoc a, PkgDoc b, float tol, params string[] ignore)
        {
            var diffs = new List<string>();
            var skip = new HashSet<string>(ReadState.Concat(ignore ?? new string[0]));
            Walk("doc", a, b, tol, skip, diffs);
            return diffs;
        }

        static void Walk(string path, object a, object b, float tol, HashSet<string> skip, List<string> diffs)
        {
            if (diffs.Count > 200) return;
            if (a == null || b == null)
            {
                if (!(a == null && b == null)) diffs.Add(path + ": " + Show(a) + " / " + Show(b));
                return;
            }
            var t = a.GetType();
            if (t != b.GetType()) { diffs.Add(path + ": type " + t.Name + " / " + b.GetType().Name); return; }
            if (a is float fa)
            {
                float fb = (float)b;
                if (!(Math.Abs(fa - fb) <= tol * Math.Max(1f, Math.Abs(fa)))) diffs.Add(path + ": " + Show(a) + " / " + Show(b));
                return;
            }
            if (a is double da)
            {
                double db = (double)b;
                if (!(Math.Abs(da - db) <= tol * Math.Max(1.0, Math.Abs(da)))) diffs.Add(path + ": " + Show(a) + " / " + Show(b));
                return;
            }
            if (t.IsPrimitive || a is string || t.IsEnum || a is decimal)
            {
                if (!a.Equals(b)) diffs.Add(path + ": " + Show(a) + " / " + Show(b));
                return;
            }
            if (a is IDictionary daDict)
            {
                var dbDict = (IDictionary)b;
                var keys = new SortedSet<string>(daDict.Keys.Cast<object>().Concat(dbDict.Keys.Cast<object>()).Select(k => Convert.ToString(k, CultureInfo.InvariantCulture)), StringComparer.Ordinal);
                foreach (var k in keys)
                    Walk(path + "[" + k + "]", daDict.Contains(k) ? daDict[k] : null, dbDict.Contains(k) ? dbDict[k] : null, tol, skip, diffs);
                return;
            }
            if (a is IList la)
            {
                var lb = (IList)b;
                if (la.Count != lb.Count) diffs.Add(path + ": " + la.Count + " entries / " + lb.Count);
                for (int i = 0; i < Math.Min(la.Count, lb.Count); i++) Walk(path + "[" + Label(la[i], i) + "]", la[i], lb[i], tol, skip, diffs);
                return;
            }
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                if (skip.Contains(f.Name)) continue;
                Walk(path + "." + f.Name, f.GetValue(a), f.GetValue(b), tol, skip, diffs);
            }
        }

        static string Label(object o, int i)
        {
            switch (o)
            {
                case PkgItem it: return it.Id;
                case PkgNode n: return n.Name;
                case PkgMaterial m: return m.Id;
                case PkgSound s: return s.Id;
                case PkgMesh m: return "mesh " + m.Id;
                case PkgToggle tg: return tg.Name;
                case PkgGrabPoint g: return g.Name;
                default: return i.ToString(CultureInfo.InvariantCulture);
            }
        }

        static string Show(object o)
        {
            if (o == null) return "null";
            if (o is float f) return f.ToString("R", CultureInfo.InvariantCulture);
            if (o is string s) return "\"" + s + "\"";
            if (o is IList l) return "[" + string.Join(", ", l.Cast<object>().Select(Show)) + "]";
            return Convert.ToString(o, CultureInfo.InvariantCulture);
        }
    }
}
