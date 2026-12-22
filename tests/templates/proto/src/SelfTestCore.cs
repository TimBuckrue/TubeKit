// The prototype's plumbing: an ordered JSON object and its writer, reflection with a report of missing members, steps
// that turn an exception into one failed check and go on, and the results file of a suite. Developer build only.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using TubeKit;
using UnityEngine;

namespace TubeKitTemplateProto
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

        /// <summary>sets a field; false (and a reported miss) when it is missing. A wrong type throws</summary>
        public static bool Set(object o, string name, object value)
        {
            if (o == null) return false;
            var f = Field(o.GetType(), name);
            if (f == null) return false;
            f.SetValue(o, value);
            return true;
        }

        public static object Static(Type t, string name) => Field(t, name)?.GetValue(null);

        static void Miss(Type t, string name, string kind)
        {
            string msg = $"missing {kind} {t.FullName}.{name}; members with similar names: {Similar(t, name)}";
            if (Misses.Contains(msg)) return;
            Misses.Add(msg);
            try { TemplateProto.Mod?.Log.Warning(msg); } catch (Exception) { }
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
        readonly string file;

        public Report(SelfTestRun run, string name)
        {
            Run = run;
            file = Path.Combine(run.OutputFolder ?? ".", name);
            Root["suite"] = run.Suite;
            Root["started"] = DateTime.UtcNow.ToString("o");
            Root["unity"] = Application.unityVersion;
            Root["gameVersion"] = Application.version;
            Errors = Root.Arr("errors");
            Root["missingMembers"] = R.Misses;
            gameErrors = Root.Arr("gameLogErrors");
            Application.logMessageReceived += OnLog;
        }

        readonly List<object> gameErrors;
        int warnings;

        /// <summary>the game's own errors and exceptions while the suite runs (Awake of a copy, Fire, ...), with the stage</summary>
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

        public static void WriteText(SelfTestRun run, string name, string text)
        {
            string p = Path.Combine(run.OutputFolder ?? ".", name);
            try { File.WriteAllText(p, text); run.Log("wrote " + p); }
            catch (Exception e) { run.Log("writing " + p + " failed: " + e.Message); }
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
            Run.Check("step without an exception: " + name, false, msg);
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
        /// <summary>game seconds, at most realCap real seconds (the game may be paused)</summary>
        public static IEnumerator Game(float seconds, float realCap = 30f)
        {
            float g = 0f, r0 = Time.realtimeSinceStartup;
            while (g < seconds && Time.realtimeSinceStartup - r0 < realCap)
            {
                yield return null;
                g += Time.deltaTime;
            }
        }

        /// <summary>until the condition holds, at most the game seconds and the real cap. done gets whether it held</summary>
        public static IEnumerator Until(Func<bool> cond, float seconds, Action<bool> done, float realCap = 30f)
        {
            float g = 0f, r0 = Time.realtimeSinceStartup;
            bool ok = false;
            while (true)
            {
                try { ok = cond(); } catch (Exception) { ok = false; }
                if (ok || g >= seconds || Time.realtimeSinceStartup - r0 >= realCap) break;
                yield return null;
                g += Time.deltaTime;
            }
            done?.Invoke(ok);
        }
    }

    internal static class Paths
    {
        public static string Of(Transform t, Transform root)
        {
            if (t == null) return null;
            if (root == null) return t.name;
            if (t == root) return "(root)";
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent)
            {
                if (x == root) { parts.Reverse(); return string.Join("/", parts); }
                parts.Add(x.name);
            }
            return "(outside) " + t.name;
        }
    }
}
