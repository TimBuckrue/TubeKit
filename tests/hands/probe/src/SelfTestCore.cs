// The probe's plumbing, the same as the template prototype's: an ordered JSON object and its writer, reflection with a
// report of missing members, steps that turn an exception into one failed check and go on, waits, the results file of
// a suite, and a reader of serialized fields. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using Footlong.Content;
using TubeKit;
using UnityEngine;

namespace TubeKitHandProbe
{
    /// <summary>an ordered JSON object</summary>
    internal sealed class J : List<KeyValuePair<string, object>>
    {
        public object this[string key]
        {
            get
            {
                foreach (var kv in this)
                    if (kv.Key == key) return kv.Value;
                return null;
            }
            set
            {
                int i = FindIndex(p => p.Key == key);
                var kv = new KeyValuePair<string, object>(key, value);
                if (i >= 0) base[i] = kv;
                else Add(kv);
            }
        }

        public J Obj(string key)
        {
            if (this[key] is J j) return j;
            j = new J();
            this[key] = j;
            return j;
        }

        public List<object> Arr(string key)
        {
            if (this[key] is List<object> l) return l;
            l = new List<object>();
            this[key] = l;
            return l;
        }
    }

    internal static class Json
    {
        public static string Write(object o)
        {
            var sb = new StringBuilder();
            W(sb, o, 0);
            sb.Append('\n');
            return sb.ToString();
        }

        static bool Simple(object o) => o == null || o is string || o is bool || o is IConvertible || o is Enum;

        static void W(StringBuilder sb, object o, int ind)
        {
            switch (o)
            {
                case null: sb.Append("null"); return;
                case string s: Str(sb, s); return;
                case bool b: sb.Append(b ? "true" : "false"); return;
                case float f: Num(sb, f); return;
                case double d: Num(sb, d); return;
                case int _: case long _: case short _: case byte _: case sbyte _: case uint _: case ulong _: case ushort _:
                    sb.Append(Convert.ToString(o, CultureInfo.InvariantCulture)); return;
                case decimal m: sb.Append(m.ToString(CultureInfo.InvariantCulture)); return;
                case Enum e: Str(sb, e.ToString()); return;
                case Vector3 v: W(sb, V(v), ind); return;
                case Vector2 v2: W(sb, new object[] { v2.x, v2.y }, ind); return;
                case Quaternion q: W(sb, Q(q), ind); return;
                case Matrix4x4 mx: W(sb, M(mx), ind); return;
                case J j: Obj(sb, j, ind); return;
                case IDictionary<string, object> dict: Obj(sb, dict.ToList(), ind); return;
                case IEnumerable en: Arr(sb, en, ind); return;
                default: Str(sb, o.ToString()); return;
            }
        }

        static void Obj(StringBuilder sb, IList<KeyValuePair<string, object>> kvs, int ind)
        {
            if (kvs.Count == 0) { sb.Append("{}"); return; }
            sb.Append("{\n");
            for (int i = 0; i < kvs.Count; i++)
            {
                sb.Append(' ', (ind + 1) * 2);
                Str(sb, kvs[i].Key);
                sb.Append(": ");
                W(sb, kvs[i].Value, ind + 1);
                if (i < kvs.Count - 1) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(' ', ind * 2).Append('}');
        }

        static void Arr(StringBuilder sb, IEnumerable en, int ind)
        {
            var items = en.Cast<object>().ToList();
            if (items.Count == 0) { sb.Append("[]"); return; }
            if (items.All(Simple))
            {
                sb.Append('[');
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    W(sb, items[i], ind);
                }
                sb.Append(']');
                return;
            }
            sb.Append("[\n");
            for (int i = 0; i < items.Count; i++)
            {
                sb.Append(' ', (ind + 1) * 2);
                W(sb, items[i], ind + 1);
                if (i < items.Count - 1) sb.Append(',');
                sb.Append('\n');
            }
            sb.Append(' ', ind * 2).Append(']');
        }

        static void Num(StringBuilder sb, double d)
        {
            if (double.IsNaN(d) || double.IsInfinity(d)) { Str(sb, d.ToString(CultureInfo.InvariantCulture)); return; }
            sb.Append(d.ToString("G9", CultureInfo.InvariantCulture));
        }

        static void Num(StringBuilder sb, float f)
        {
            if (float.IsNaN(f) || float.IsInfinity(f)) { Str(sb, f.ToString(CultureInfo.InvariantCulture)); return; }
            sb.Append(f.ToString("G7", CultureInfo.InvariantCulture));
        }

        static void Str(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public static object[] V(Vector3 v) => new object[] { v.x, v.y, v.z };
        public static object[] Q(Quaternion q) => new object[] { q.x, q.y, q.z, q.w };
        public static object[] Mm(Vector3 v) => new object[] { (float)Math.Round(v.x * 1000f, 3), (float)Math.Round(v.y * 1000f, 3), (float)Math.Round(v.z * 1000f, 3) };

        /// <summary>a matrix as its four rows</summary>
        public static object[] M(Matrix4x4 m) => new object[]
        {
            new object[] { m.m00, m.m01, m.m02, m.m03 }, new object[] { m.m10, m.m11, m.m12, m.m13 },
            new object[] { m.m20, m.m21, m.m22, m.m23 }, new object[] { m.m30, m.m31, m.m32, m.m33 },
        };

        public static float R3(float x) => (float)Math.Round(x, 3);
    }

    /// <summary>reference equality for dictionaries keyed by game objects that may override Equals</summary>
    internal sealed class RefEq<T> : IEqualityComparer<T> where T : class
    {
        public static readonly RefEq<T> I = new RefEq<T>();
        public bool Equals(T a, T b) => ReferenceEquals(a, b);
        public int GetHashCode(T o) => RuntimeHelpers.GetHashCode(o);
    }

    /// <summary>reflection: each member looked up once. A miss is reported once with the type's members of similar names</summary>
    internal static class R
    {
        public const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
        static readonly Dictionary<string, MemberInfo> cache = new Dictionary<string, MemberInfo>();
        public static readonly List<string> Misses = new List<string>();

        public static FieldInfo Field(Type t, string name)
        {
            string key = "F:" + t.FullName + "." + name;
            if (cache.TryGetValue(key, out var m)) return (FieldInfo)m;
            FieldInfo f = null;
            for (var x = t; x != null && f == null; x = x.BaseType) f = x.GetField(name, All | BindingFlags.DeclaredOnly);
            cache[key] = f;
            if (f == null) Miss(t, name, "field");
            return f;
        }

        public static PropertyInfo Prop(Type t, string name)
        {
            string key = "P:" + t.FullName + "." + name;
            if (cache.TryGetValue(key, out var m)) return (PropertyInfo)m;
            PropertyInfo p = null;
            for (var x = t; x != null && p == null; x = x.BaseType)
            {
                try { p = x.GetProperty(name, All | BindingFlags.DeclaredOnly); }
                catch (AmbiguousMatchException) { p = x.GetProperties(All | BindingFlags.DeclaredOnly).FirstOrDefault(q => q.Name == name); }
            }
            cache[key] = p;
            if (p == null) Miss(t, name, "property");
            return p;
        }

        public static MethodInfo Method(Type t, string name, Type[] args = null)
        {
            string key = "M:" + t.FullName + "." + name + (args == null ? "" : "(" + string.Join(",", args.Select(a => a.Name)) + ")");
            if (cache.TryGetValue(key, out var m)) return (MethodInfo)m;
            MethodInfo mi = null;
            for (var x = t; x != null && mi == null; x = x.BaseType)
            {
                var cands = x.GetMethods(All | BindingFlags.DeclaredOnly).Where(q => q.Name == name);
                if (args != null) cands = cands.Where(q => q.GetParameters().Select(p => p.ParameterType).SequenceEqual(args));
                mi = cands.FirstOrDefault();
            }
            cache[key] = mi;
            if (mi == null) Miss(t, name, "method");
            return mi;
        }

        /// <summary>a field's value, looked up on the object's own type. Null when the field is missing</summary>
        public static object Get(object o, string name) => o == null ? null : Field(o.GetType(), name)?.GetValue(o);

        public static T Get<T>(object o, string name, T otherwise)
        {
            var v = Get(o, name);
            return v is T t ? t : otherwise;
        }

        /// <summary>a property's value, looked up on the object's own type. Null when the property is missing</summary>
        public static object GetProp(object o, string name) => o == null ? null : Prop(o.GetType(), name)?.GetValue(o);

        /// <summary>sets a field; false (and a reported miss) when it is missing. A wrong type throws</summary>
        public static bool Set(object o, string name, object value)
        {
            if (o == null) return false;
            var f = Field(o.GetType(), name);
            if (f == null) return false;
            f.SetValue(o, value);
            return true;
        }

        static void Miss(Type t, string name, string kind)
        {
            string msg = $"missing {kind} {t.FullName}.{name}; members with similar names: {Similar(t, name)}";
            if (Misses.Contains(msg)) return;
            Misses.Add(msg);
            try { HandProbe.Mod?.Log.Warning(msg); } catch (Exception) { }
        }

        public static string Similar(Type t, string name)
        {
            string n = name.TrimStart('_').ToLowerInvariant();
            var chunks = new List<string>();
            for (int i = 0; i + 4 <= n.Length; i += 2) chunks.Add(n.Substring(i, 4));
            if (chunks.Count == 0) chunks.Add(n);
            var names = new SortedSet<string>();
            for (var x = t; x != null && x != typeof(object) && x != typeof(MonoBehaviour) && x != typeof(ScriptableObject); x = x.BaseType)
                foreach (var m in x.GetMembers(All | BindingFlags.DeclaredOnly))
                {
                    string ml = m.Name.TrimStart('_').ToLowerInvariant();
                    if (ml.Contains("<")) continue;
                    if (chunks.Any(c => ml.Contains(c)) || n.Contains(ml) && ml.Length >= 4)
                        names.Add(m.MemberType + " " + m.Name);
                }
            return names.Count == 0 ? "(none)" : string.Join(", ", names.Take(30));
        }
    }

    /// <summary>the results of one suite: one JSON file, written again after every stage so a crash keeps what was measured</summary>
    internal sealed class Report
    {
        public readonly SelfTestRun Run;
        public readonly J Root = new J();
        public readonly List<object> Errors;
        public readonly List<object> Findings;
        readonly string file;

        public Report(SelfTestRun run, string name)
        {
            Run = run;
            file = Path.Combine(run.OutputFolder ?? ".", name);
            Root["suite"] = run.Suite;
            Root["started"] = DateTime.UtcNow.ToString("o");
            Root["unity"] = Application.unityVersion;
            Root["gameVersion"] = Application.version;
            Findings = Root.Arr("findings");
            Errors = Root.Arr("errors");
            Root["missingMembers"] = R.Misses;
            gameErrors = Root.Arr("gameLogErrors");
            Application.logMessageReceived += OnLog;
        }

        readonly List<object> gameErrors;
        int warnings;

        /// <summary>the game's own errors and exceptions while the suite runs, with the stage</summary>
        void OnLog(string message, string stack, LogType type)
        {
            if (type == LogType.Warning) { Root["gameLogWarnings"] = ++warnings; return; }
            if (type == LogType.Log) return;
            if (gameErrors.Count >= 400) { Root["gameLogErrorsCut"] = true; return; }
            gameErrors.Add(new J
            {
                ["stage"] = Run.CurrentStage, ["type"] = type.ToString(), ["message"] = message,
                ["stack"] = (stack ?? "").Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).Take(4).ToList(),
            });
        }

        /// <summary>one check: a line in the log, a line in the self-test's results, and one entry in this file's findings</summary>
        public bool Check(string what, bool ok, string detail = "")
        {
            Findings.Add(new J { ["stage"] = Run.CurrentStage, ["what"] = what, ["ok"] = ok, ["detail"] = detail });
            return Run.Check(what, ok, detail);
        }

        /// <summary>a finding that is a fact and not a pass or a fail: one log line and one entry in this file's findings</summary>
        public void Fact(string what, string detail)
        {
            Findings.Add(new J { ["stage"] = Run.CurrentStage, ["what"] = what, ["fact"] = detail });
            Run.Log("fact: " + what + ": " + detail);
        }

        public J Stage(string name)
        {
            var j = new J();
            Root.Obj("stages")[name] = j;
            return j;
        }

        public void Save()
        {
            try
            {
                Root["saved"] = DateTime.UtcNow.ToString("o");
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, Json.Write(Root));
            }
            catch (Exception e) { Run.Log("writing " + file + " failed: " + e.Message); }
        }

        public void Close()
        {
            Application.logMessageReceived -= OnLog;
            Save();
        }

        public static void WriteFile(SelfTestRun run, string name, object content)
        {
            string p = Path.Combine(run.OutputFolder ?? ".", name);
            try
            {
                File.WriteAllText(p, Json.Write(content));
                run.Log("wrote " + p);
            }
            catch (Exception e) { run.Log("writing " + p + " failed: " + e.Message); }
        }
    }

    /// <summary>runs steps so that an exception is one failed check with its type, message, and the step's name</summary>
    internal sealed class Steps
    {
        readonly Report rep;
        SelfTestRun Run => rep.Run;

        public Steps(Report rep) { this.rep = rep; }

        public bool Do(string name, Action a)
        {
            try { a(); return true; }
            catch (Exception e) { Fail(name, e); return false; }
        }

        public T Do<T>(string name, Func<T> f, T otherwise)
        {
            try { return f(); }
            catch (Exception e) { Fail(name, e); return otherwise; }
        }

        public void Fail(string name, Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            string msg = e.GetType().Name + ": " + e.Message;
            var stack = (e.StackTrace ?? "").Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).Take(6).ToList();
            rep.Errors.Add(new J { ["step"] = name, ["stage"] = Run.CurrentStage, ["type"] = e.GetType().FullName, ["message"] = e.Message, ["stack"] = stack });
            rep.Check("step without an exception: " + name, false, msg);
            Run.Log("step '" + name + "' threw " + msg + " | " + string.Join(" | ", stack));
        }

        /// <summary>a coroutine whose exception (in it or in what it yields) is one failed check, and the caller goes on</summary>
        public IEnumerator Co(string name, IEnumerator body)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(body);
            while (stack.Count > 0)
            {
                object cur;
                bool moved;
                try
                {
                    moved = stack.Peek().MoveNext();
                    cur = moved ? stack.Peek().Current : null;
                }
                catch (Exception e)
                {
                    Fail(name, e);
                    yield break;
                }
                if (!moved) { stack.Pop(); continue; }
                if (cur is IEnumerator nested) { stack.Push(nested); continue; }
                yield return cur;
            }
        }
    }

    internal static class Wait
    {
        /// <summary>real seconds, whether or not the game is paused</summary>
        public static IEnumerator Real(float seconds)
        {
            float r0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - r0 < seconds) yield return null;
        }

        public static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }
    }

    internal static class Paths
    {
        public static string Of(Transform t, Transform root)
        {
            if (t == null) return null;
            if (root == null) return Full(t);
            if (t == root) return "(root)";
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent)
            {
                if (x == root) { parts.Reverse(); return string.Join("/", parts); }
                parts.Add(x.name);
            }
            return "(outside) " + Full(t);
        }

        public static string Full(Transform t)
        {
            if (t == null) return null;
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }

    /// <summary>reads what Unity serializes on a component or a plain object, as JSON</summary>
    internal static class Dumper
    {
        public const int MaxDepth = 6;
        public const int MaxList = 64;

        static readonly HashSet<Type> stopTypes = new HashSet<Type>
        {
            typeof(object), typeof(UnityEngine.Object), typeof(Component), typeof(Behaviour), typeof(MonoBehaviour), typeof(ScriptableObject),
        };

        /// <summary>the fields Unity serializes: public and not [NonSerialized], or marked [SerializeField] or [SerializeReference]; base types first</summary>
        public static List<FieldInfo> SerializedFieldsOf(Type t)
        {
            var chain = new List<Type>();
            for (var x = t; x != null && !stopTypes.Contains(x); x = x.BaseType) chain.Add(x);
            chain.Reverse();
            var list = new List<FieldInfo>();
            foreach (var x in chain)
                foreach (var f in x.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (f.IsNotSerialized) continue;
                    bool marked = f.IsDefined(typeof(SerializeField), true) || f.IsDefined(typeof(SerializeReference), true);
                    if (!f.IsPublic && !marked) continue;
                    if (f.Name.Contains("<") && !marked) continue;
                    list.Add(f);
                }
            return list;
        }

        /// <summary>every instance field of a type and its bases, serialized or not</summary>
        public static List<FieldInfo> AllFieldsOf(Type t)
        {
            var list = new List<FieldInfo>();
            for (var x = t; x != null && !stopTypes.Contains(x); x = x.BaseType)
                list.AddRange(x.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly));
            return list;
        }

        public static J Fields(object o, Transform root, int depth = 1, HashSet<object> seen = null)
        {
            seen = seen ?? new HashSet<object>(RefEq<object>.I);
            var j = new J();
            if (o == null) return j;
            if (!o.GetType().IsValueType) seen.Add(o);
            foreach (var f in SerializedFieldsOf(o.GetType()))
            {
                object v;
                try { v = f.GetValue(o); }
                catch (Exception e) { j[f.Name] = "(unreadable: " + e.GetType().Name + ")"; continue; }
                try { j[f.Name] = Value(v, root, depth, seen); }
                catch (Exception e) { j[f.Name] = "(error: " + e.GetType().Name + ": " + e.Message + ")"; }
            }
            return j;
        }

        static bool IsExternalRef(Type t) => !t.IsArray && t.Name.StartsWith("ExternalReference") && t.Namespace == "Footlong.Content";

        public static object Value(object v, Transform root, int depth, HashSet<object> seen)
        {
            if (v == null) return null;
            var t = v.GetType();
            if (v is UnityEngine.Object uo)
            {
                if (uo == null) return "(missing " + t.Name + ")";
                if (uo is Transform tr) return Paths.Of(tr, root);
                if (uo is GameObject go) return Paths.Of(go.transform, root);
                if (uo is Component c) return t.Name + " @ " + Paths.Of(c.transform, root);
                return t.Name + ":" + uo.name;
            }
            if (v is string s) return s;
            if (v is bool || v is float || v is double || v is int || v is long || v is short || v is byte || v is uint || v is ulong || v is ushort || v is sbyte) return v;
            if (v is char ch) return ch.ToString();
            if (v is Enum) return v.ToString();
            if (v is Vector3 v3) return Json.V(v3);
            if (v is Vector2 v2) return new object[] { v2.x, v2.y };
            if (v is Vector4 v4) return new object[] { v4.x, v4.y, v4.z, v4.w };
            if (v is Quaternion q) return new J { ["q"] = Json.Q(q), ["euler"] = Json.V(q.eulerAngles) };
            if (v is Color col) return new object[] { col.r, col.g, col.b, col.a };
            if (v is Bounds b) return new J { ["center"] = Json.V(b.center), ["size"] = Json.V(b.size) };
            if (v is Pose p) return new J { ["pos"] = Json.V(p.position), ["rot"] = Json.Q(p.rotation), ["euler"] = Json.V(p.rotation.eulerAngles) };
            if (v is LayerMask lm) return lm.value;
            if (v is AnimationCurve ac)
            {
                var keys = ac.keys;
                return new J { ["keys"] = keys.Length, ["points"] = keys.Take(16).Select(k => (object)new object[] { k.time, k.value }).ToList() };
            }
            if (v is Matrix4x4 mx) return Json.M(mx);
            if (v is Delegate) return "(delegate)";
            if (IsExternalRef(t))
            {
                var id = t.GetProperty("RefId")?.GetValue(v) as string;
                return new J { ["ref"] = id };
            }
            if (v is InternalReference ir) return new J { ["guid"] = ir.AssetGuid, ["sub"] = ir.SubAssetName, ["subType"] = ir.SubAssetType };
            if (v is IDictionary dict) return "(dictionary of " + dict.Count + ")";
            if (v is IList list)
            {
                if (depth >= MaxDepth) return "(depth limit) list of " + list.Count;
                var items = new List<object>();
                for (int i = 0; i < list.Count && i < MaxList; i++)
                {
                    object item;
                    try { item = Value(list[i], root, depth + 1, seen); }
                    catch (Exception e) { item = "(error: " + e.GetType().Name + ")"; }
                    items.Add(item);
                }
                if (list.Count > MaxList) return new J { ["count"] = list.Count, ["first"] = items };
                return items;
            }
            if (depth >= MaxDepth) return "(depth limit) " + t.Name;
            if (!t.IsValueType && seen.Contains(v)) return "(cycle) " + t.Name;
            if (t.IsSerializable || (t.Namespace ?? "").StartsWith("Footlong") || (t.Namespace ?? "").StartsWith("Unity"))
            {
                var j = Fields(v, root, depth + 1, seen);
                j.Insert(0, new KeyValuePair<string, object>("$type", t.FullName));
                return j;
            }
            return "(" + t.Name + ") " + v;
        }
    }
}
