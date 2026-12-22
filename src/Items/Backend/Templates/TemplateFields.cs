// Reflection helpers for the template kinds: the serialized fields of a type,
// private fields read and written by name through the base classes, the content IDs an object holds, and the
// transforms a component's data points at. No game type is named here.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateFields
    {
        internal const BindingFlags Inst = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        static readonly Dictionary<Type, List<FieldInfo>> serialized = new Dictionary<Type, List<FieldInfo>>();

        /// <summary>a field by name on the type or a base class, or null</summary>
        internal static FieldInfo Field(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Any | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            return null;
        }

        internal static object Get(object o, string name)
        {
            if (o == null) return null;
            var f = Field(o.GetType(), name);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            return f.GetValue(o);
        }

        internal static T Get<T>(object o, string name, T fallback)
        {
            try { return Get(o, name) is T v ? v : fallback; }
            catch (MissingFieldException) { return fallback; }
        }

        internal static void Set(object o, string name, object value)
        {
            var f = Field(o.GetType(), name);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            f.SetValue(o, value);
        }

        /// <summary>
        /// the fields Unity serializes on the type, the base classes up to (not including) stopAt: public ones that are
        /// not NonSerialized, and private ones marked SerializeField or SerializeReference
        /// </summary>
        internal static List<FieldInfo> Serialized(Type type, Type stopAt = null)
        {
            lock (serialized)
            {
                if (stopAt == null && serialized.TryGetValue(type, out var have)) return have;
                var list = new List<FieldInfo>();
                for (var t = type; t != null && t != stopAt && t != typeof(object) && t != typeof(MonoBehaviour) && t != typeof(ScriptableObject); t = t.BaseType)
                    foreach (var f in t.GetFields(Inst))
                    {
                        if (f.IsLiteral || f.IsInitOnly && !f.IsPublic) continue;
                        if (f.IsDefined(typeof(NonSerializedAttribute), false)) continue;
                        bool marked = f.IsDefined(typeof(SerializeField), false) || f.IsDefined(typeof(SerializeReference), false);
                        if (f.IsPublic || marked) list.Add(f);
                    }
                if (stopAt == null) serialized[type] = list;
                return list;
            }
        }

        /// <summary>every serialized field copied (arrays and lists copied, their elements shared)</summary>
        internal static void CopySerialized(object from, object to, Type stopAt)
        {
            foreach (var f in Serialized(from.GetType(), stopAt))
            {
                var v = f.GetValue(from);
                if (v is Array arr) v = arr.Clone();
                else if (v is IList list && v.GetType().IsGenericType)
                {
                    var copy = (IList)Activator.CreateInstance(v.GetType());
                    foreach (var x in list) copy.Add(x);
                    v = copy;
                }
                f.SetValue(to, v);
            }
        }

        // ------------------------------------------------------------------------------------------ content IDs
        /// <summary>true for the game's reference structs: ExternalReference and ExternalReference&lt;T&gt;</summary>
        internal static bool IsRefType(Type t) => t != null && t.IsValueType && t.Name.StartsWith("ExternalReference", StringComparison.Ordinal);

        /// <summary>the ID a reference struct holds, or null</summary>
        internal static string RefIdOf(object reference)
        {
            if (reference == null) return null;
            var p = reference.GetType().GetProperty("RefId", BindingFlags.Public | BindingFlags.Instance);
            return p?.GetValue(reference) as string;
        }

        /// <summary>every non-empty content ID the object's serialized fields hold, with the field's path, one level of arrays deep</summary>
        internal static IEnumerable<KeyValuePair<string, string>> RefIds(object o, Type stopAt)
        {
            foreach (var f in Serialized(o.GetType(), stopAt))
            {
                var v = f.GetValue(o);
                if (v == null) continue;
                if (IsRefType(f.FieldType))
                {
                    var id = RefIdOf(v);
                    if (!string.IsNullOrEmpty(id)) yield return new KeyValuePair<string, string>(f.Name, id);
                }
                else if (v is Array arr && IsRefType(f.FieldType.GetElementType()))
                    for (int i = 0; i < arr.Length; i++)
                    {
                        var id = RefIdOf(arr.GetValue(i));
                        if (!string.IsNullOrEmpty(id)) yield return new KeyValuePair<string, string>(f.Name + "[" + i + "]", id);
                    }
            }
        }

        /// <summary>
        /// replaces, in the object graph of a saved state, every reference struct whose ID is a key of the map by one of
        /// the value's ID. Returns the object (a boxed struct comes back changed). Plain data only: no Unity objects are
        /// walked into. made makes the replacement reference for the field's type from an ID
        /// </summary>
        internal static object Rewrite(object o, IDictionary<string, string> map, Func<Type, string, object> made, int depth, ref int changed)
        {
            if (o == null || depth > 12) return o;
            var t = o.GetType();
            if (o is string || t.IsPrimitive || t.IsEnum || o is UnityEngine.Object) return o;
            if (IsRefType(t))
            {
                var id = RefIdOf(o);
                if (id != null && map.TryGetValue(id, out var to))
                {
                    var r = made(t, to);
                    if (r != null) { changed++; return r; }
                }
                return o;
            }
            if (o is Array arr)
            {
                var et = t.GetElementType();
                if (et == null || et.IsPrimitive || et.IsEnum || et == typeof(string)) return o;
                for (int i = 0; i < arr.Length; i++)
                {
                    var e = arr.GetValue(i);
                    var n = Rewrite(e, map, made, depth + 1, ref changed);
                    if (!ReferenceEquals(n, e) || (e != null && e.GetType().IsValueType)) arr.SetValue(n, i);
                }
                return o;
            }
            if (o is IList list)
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var e = list[i];
                    if (e == null) continue;
                    var et = e.GetType();
                    if (et.IsPrimitive || et.IsEnum || e is string || e is UnityEngine.Object) continue;
                    var n = Rewrite(e, map, made, depth + 1, ref changed);
                    if (!ReferenceEquals(n, e) || et.IsValueType) list[i] = n;
                }
                return o;
            }
            string ns = t.Namespace ?? "";
            if (!ns.StartsWith("Footlong", StringComparison.Ordinal) && !t.IsSerializable) return o;
            for (var bt = t; bt != null && bt != typeof(object); bt = bt.BaseType)
                foreach (var f in bt.GetFields(Inst))
                {
                    if (f.IsLiteral || f.IsStatic) continue;
                    var ft = f.FieldType;
                    if (ft.IsPrimitive || ft.IsEnum || ft == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(ft) || typeof(Delegate).IsAssignableFrom(ft)) continue;
                    var v = f.GetValue(o);
                    if (v == null) continue;
                    var n = Rewrite(v, map, made, depth + 1, ref changed);
                    if (!ReferenceEquals(n, v) || v.GetType().IsValueType) f.SetValue(o, n);
                }
            return o;
        }

        // ------------------------------------------------------------------------------------------ transforms
        /// <summary>every transform a component's serialized data names (fields of serializable classes followed)</summary>
        internal static void CollectTransforms(object o, HashSet<Transform> set, HashSet<object> seen, int depth)
        {
            if (o == null || depth > 8) return;
            if (o is UnityEngine.Object uo)
            {
                if (uo == null) return;
                if (uo is Transform tr) set.Add(tr);
                else if (uo is GameObject g) set.Add(g.transform);
                else if (uo is Component c) set.Add(c.transform);
                return;
            }
            var t = o.GetType();
            if (o is string || t.IsPrimitive || t.IsEnum || IsRefType(t)) return;
            if (o is IList list)
            {
                foreach (var x in list) CollectTransforms(x, set, seen, depth + 1);
                return;
            }
            if (!t.IsValueType)
            {
                if (seen.Contains(o)) return;
                seen.Add(o);
            }
            if (!(t.IsSerializable || (t.Namespace ?? "").StartsWith("Footlong", StringComparison.Ordinal))) return;
            foreach (var f in Serialized(t))
            {
                object v;
                try { v = f.GetValue(o); } catch (Exception) { continue; }
                CollectTransforms(v, set, seen, depth + 1);
            }
        }

        /// <summary>the transforms the game's components on the object name, the root left out (the prototype's part finder)</summary>
        internal static HashSet<Transform> Referenced(GameObject root)
        {
            var set = new HashSet<Transform>();
            var seen = new HashSet<object>(new RefEq());
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !(mb.GetType().Namespace ?? "").StartsWith("Footlong", StringComparison.Ordinal)) continue;
                if (mb.transform != root.transform) set.Add(mb.transform);
                foreach (var f in Serialized(mb.GetType()))
                {
                    object v;
                    try { v = f.GetValue(mb); } catch (Exception) { continue; }
                    CollectTransforms(v, set, seen, 1);
                }
            }
            set.Remove(root.transform);
            return set;
        }

        /// <summary>the nearest transform at or above t (below the root) that is in the set, or null for the frame</summary>
        internal static Transform Owner(Transform t, Transform root, HashSet<Transform> parts)
        {
            for (var x = t; x != null && x != root; x = x.parent)
                if (parts.Contains(x)) return x;
            return null;
        }

        /// <summary>the transforms of the list that have no ancestor in the list</summary>
        internal static List<Transform> Topmost(IEnumerable<Transform> ts)
        {
            var set = new HashSet<Transform>();
            foreach (var t in ts) if (t != null) set.Add(t);
            var outp = new List<Transform>();
            foreach (var t in set)
            {
                bool under = false;
                for (var x = t.parent; x != null && !under; x = x.parent) under = set.Contains(x);
                if (!under) outp.Add(t);
            }
            return outp;
        }

        /// <summary>the first object below the root (the root included) with that name, breadth first</summary>
        internal static Transform FindByName(Transform root, string name)
        {
            var q = new Queue<Transform>();
            q.Enqueue(root);
            while (q.Count > 0)
            {
                var t = q.Dequeue();
                if (t.name == name) return t;
                for (int i = 0; i < t.childCount; i++) q.Enqueue(t.GetChild(i));
            }
            return null;
        }

        sealed class RefEq : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }
    }
}
