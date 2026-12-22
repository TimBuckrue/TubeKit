// COPY of src\Items\Backend\PackageJson.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// A small strict JSON reader for items.json. Unity-free: the offline test (tests\items\) compiles it on .NET.
// Strict: one value, no comments, no trailing commas, no duplicate keys in one object, finite numbers only. Every error
// names the line and column. Values keep their kind so the package checks can say "must be a number" and so on.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TubeKit.Backend
{
    internal enum JKind { Null, Bool, Number, String, Array, Object }

    internal sealed class JValue
    {
        internal JKind Kind;
        internal bool Bool;
        internal double Number;
        internal bool IsInteger;
        internal string String;
        internal List<JValue> Items;
        internal List<KeyValuePair<string, JValue>> Fields;

        internal bool IsNull => Kind == JKind.Null;

        /// <summary>the field's value, or null when the object has no such field (a JSON null is a JValue of kind Null)</summary>
        internal JValue Get(string key)
        {
            if (Fields == null) return null;
            foreach (var kv in Fields)
                if (kv.Key == key) return kv.Value;
            return null;
        }

        internal static string KindName(JKind k)
        {
            switch (k)
            {
                case JKind.Null: return "null";
                case JKind.Bool: return "true or false";
                case JKind.Number: return "a number";
                case JKind.String: return "text";
                case JKind.Array: return "a list";
                default: return "an object";
            }
        }
    }

    internal sealed class JsonFormatException : Exception
    {
        internal JsonFormatException(string message) : base(message) { }
    }

    internal static class PackageJson
    {
        internal const int MaxDepth = 64;

        internal static JValue Parse(string text)
        {
            var p = new Parser(text ?? "");
            p.SkipSpace();
            var v = p.Value(0);
            p.SkipSpace();
            if (!p.AtEnd) p.Fail("more text after the end of the JSON value");
            return v;
        }

        sealed class Parser
        {
            readonly string s;
            int i;

            internal Parser(string text)
            {
                s = text;
                if (s.Length > 0 && s[0] == '﻿') i = 1;
            }

            internal bool AtEnd => i >= s.Length;

            internal void Fail(string what)
            {
                int line = 1, col = 1;
                for (int k = 0; k < i && k < s.Length; k++)
                {
                    if (s[k] == '\n') { line++; col = 1; }
                    else col++;
                }
                throw new JsonFormatException($"not valid JSON at line {line}, column {col}: {what}.");
            }

            internal void SkipSpace()
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == '\t' || s[i] == '\r' || s[i] == '\n')) i++;
            }

            internal JValue Value(int depth)
            {
                if (depth > MaxDepth) Fail("too deeply nested");
                if (AtEnd) Fail("the text ends where a value should be");
                char c = s[i];
                switch (c)
                {
                    case '{': return Obj(depth);
                    case '[': return Arr(depth);
                    case '"': return new JValue { Kind = JKind.String, String = Str() };
                    case 't': Word("true"); return new JValue { Kind = JKind.Bool, Bool = true };
                    case 'f': Word("false"); return new JValue { Kind = JKind.Bool, Bool = false };
                    case 'n': Word("null"); return new JValue { Kind = JKind.Null };
                    default:
                        if (c == '-' || (c >= '0' && c <= '9')) return Num();
                        Fail("unexpected character '" + c + "'");
                        return null;
                }
            }

            void Word(string w)
            {
                if (string.CompareOrdinal(s, i, w, 0, w.Length) != 0) Fail("unexpected word");
                i += w.Length;
            }

            JValue Obj(int depth)
            {
                i++;
                var v = new JValue { Kind = JKind.Object, Fields = new List<KeyValuePair<string, JValue>>() };
                var seen = new HashSet<string>(StringComparer.Ordinal);
                SkipSpace();
                if (!AtEnd && s[i] == '}') { i++; return v; }
                while (true)
                {
                    SkipSpace();
                    if (AtEnd || s[i] != '"') Fail("a key in quotes was expected");
                    string key = Str();
                    if (!seen.Add(key)) Fail("the key \"" + key + "\" appears twice in one object");
                    SkipSpace();
                    if (AtEnd || s[i] != ':') Fail("':' was expected after a key");
                    i++;
                    SkipSpace();
                    v.Fields.Add(new KeyValuePair<string, JValue>(key, Value(depth + 1)));
                    SkipSpace();
                    if (AtEnd) Fail("the text ends inside an object");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == '}') { i++; return v; }
                    Fail("',' or '}' was expected");
                }
            }

            JValue Arr(int depth)
            {
                i++;
                var v = new JValue { Kind = JKind.Array, Items = new List<JValue>() };
                SkipSpace();
                if (!AtEnd && s[i] == ']') { i++; return v; }
                while (true)
                {
                    SkipSpace();
                    v.Items.Add(Value(depth + 1));
                    SkipSpace();
                    if (AtEnd) Fail("the text ends inside a list");
                    if (s[i] == ',') { i++; continue; }
                    if (s[i] == ']') { i++; return v; }
                    Fail("',' or ']' was expected");
                }
            }

            string Str()
            {
                i++;
                var sb = new StringBuilder();
                while (true)
                {
                    if (AtEnd) Fail("the text ends inside a string");
                    char c = s[i++];
                    if (c == '"') return sb.ToString();
                    if (c < 0x20) { i--; Fail("a control character inside a string"); }
                    if (c != '\\') { sb.Append(c); continue; }
                    if (AtEnd) Fail("the text ends inside a string");
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 > s.Length) Fail("a short \\u escape");
                            int code = 0;
                            for (int k = 0; k < 4; k++)
                            {
                                int h = Hex(s[i + k]);
                                if (h < 0) Fail("a bad \\u escape");
                                code = code * 16 + h;
                            }
                            i += 4;
                            sb.Append((char)code);
                            break;
                        default:
                            i--;
                            Fail("an unknown escape");
                            break;
                    }
                }
            }

            static int Hex(char c)
            {
                if (c >= '0' && c <= '9') return c - '0';
                if (c >= 'a' && c <= 'f') return c - 'a' + 10;
                if (c >= 'A' && c <= 'F') return c - 'A' + 10;
                return -1;
            }

            JValue Num()
            {
                int start = i;
                bool integer = true;
                if (s[i] == '-') i++;
                if (AtEnd || !char.IsDigit(s[i])) Fail("a digit was expected");
                if (s[i] == '0') i++;
                else while (!AtEnd && s[i] >= '0' && s[i] <= '9') i++;
                if (!AtEnd && s[i] == '.')
                {
                    integer = false;
                    i++;
                    if (AtEnd || !(s[i] >= '0' && s[i] <= '9')) Fail("a digit was expected after '.'");
                    while (!AtEnd && s[i] >= '0' && s[i] <= '9') i++;
                }
                if (!AtEnd && (s[i] == 'e' || s[i] == 'E'))
                {
                    integer = false;
                    i++;
                    if (!AtEnd && (s[i] == '+' || s[i] == '-')) i++;
                    if (AtEnd || !(s[i] >= '0' && s[i] <= '9')) Fail("a digit was expected in the exponent");
                    while (!AtEnd && s[i] >= '0' && s[i] <= '9') i++;
                }
                var text = s.Substring(start, i - start);
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || double.IsInfinity(d) || double.IsNaN(d))
                    Fail("a number out of range");
                // 1.0 counts as a whole number, as Python's json writes it for a float that is whole
                bool whole = integer || (Math.Floor(d) == d && Math.Abs(d) < 9e15);
                return new JValue { Kind = JKind.Number, Number = d, IsInteger = whole };
            }
        }
    }
}
