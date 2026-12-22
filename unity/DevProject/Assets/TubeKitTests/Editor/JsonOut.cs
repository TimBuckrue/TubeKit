// A small JSON writer for the results files, and the command line's -tk arguments.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Unity.DevTests
{
    internal sealed class JsonOut
    {
        readonly StringBuilder sb = new StringBuilder();
        readonly Stack<bool> first = new Stack<bool>();
        int depth;
        bool afterKey;

        void Comma()
        {
            if (afterKey) { afterKey = false; return; }
            if (first.Count > 0)
            {
                if (!first.Peek()) sb.Append(',');
                first.Pop();
                first.Push(false);
                Line();
            }
        }

        void Line()
        {
            sb.Append('\n').Append(' ', depth * 2);
        }

        internal JsonOut Begin() { Comma(); sb.Append('{'); first.Push(true); depth++; return this; }

        internal JsonOut End()
        {
            depth--;
            bool empty = first.Pop();
            if (!empty) Line();
            sb.Append('}');
            return this;
        }

        internal JsonOut BeginList() { Comma(); sb.Append('['); first.Push(true); depth++; return this; }

        internal JsonOut EndList()
        {
            depth--;
            bool empty = first.Pop();
            if (!empty) Line();
            sb.Append(']');
            return this;
        }

        internal JsonOut Key(string k)
        {
            Comma();
            Quote(k);
            sb.Append(": ");
            afterKey = true;
            return this;
        }

        internal JsonOut Str(string s)
        {
            Comma();
            if (s == null) sb.Append("null"); else Quote(s);
            return this;
        }

        internal JsonOut Num(double d)
        {
            Comma();
            sb.Append(double.IsNaN(d) || double.IsInfinity(d) ? "null" : d.ToString("R", CultureInfo.InvariantCulture));
            return this;
        }

        internal JsonOut Bool(bool b)
        {
            Comma();
            sb.Append(b ? "true" : "false");
            return this;
        }

        internal JsonOut Strs(IEnumerable<string> list)
        {
            BeginList();
            if (list != null) foreach (var s in list) Str(s);
            return EndList();
        }

        void Quote(string s)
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
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }

        public override string ToString() => sb.ToString() + "\n";
    }

    /// <summary>The -tk arguments of Unity's command line.</summary>
    internal static class Cli
    {
        static string[] Args()
        {
            try { return Environment.GetCommandLineArgs(); } catch (Exception) { return new string[0]; }
        }

        /// <summary>The value after name, or null.</summary>
        internal static string Get(string name)
        {
            var a = Args();
            for (int i = 0; i < a.Length - 1; i++)
                if (string.Equals(a[i], name, StringComparison.OrdinalIgnoreCase)) return a[i + 1];
            return null;
        }

        internal static bool Has(string name)
        {
            foreach (var s in Args()) if (string.Equals(s, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static List<string> List(string name)
        {
            var r = new List<string>();
            var v = Get(name);
            if (string.IsNullOrEmpty(v)) return r;
            foreach (var p in v.Split(',')) if (p.Trim().Length > 0) r.Add(p.Trim());
            return r;
        }

        internal static string OutDir()
        {
            var v = Get("-tkOut");
            return string.IsNullOrEmpty(v) ? System.IO.Path.Combine(Ctx.ProjectFolder, "TubeKitTestOut") : System.IO.Path.GetFullPath(v);
        }
    }
}
