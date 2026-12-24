// A template's sounds for its sheet (TemplateSheetFile.Sounds): every sound set of the game's (an AudioProfile) that the
// template's components name, where it is named, and the sound each of its fields plays. TubeKit's converter reads them
// to give a converted gun its own sounds by sound replacements kept to that gun (docs\PORTING_H3VR.md). Names only: no
// sound data is read.
//
// The walk: each MonoBehaviour under the root, then its fields and the fields of the plain objects it holds (the gun's
// modules, such as its fire control group), three levels deep, in the game's own assembly only. A field whose type is
// an external reference to a sound set, or a sound set, is a sound set named there. Each sound set's fields that hold a
// sound (EventReference) give its sounds by field name, the leading underscore left out, as the content listing's
// "used by" names them.
//
// Game side: Footlong.Content.AudioProfile and its subclasses, ExternalReference<T>.TryGetAsset, FMODUnity.EventReference.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong;
using Footlong.Content;
using UnityEngine;

namespace TubeKit.Backend
{
    internal static class TemplateSheetSounds
    {
        const int Depth = 3;
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Read(TemplateSheetFile f, GameObject root, Dictionary<Transform, string> paths)
        {
            var game = typeof(AudioProfile).Assembly;
            var gameCode = typeof(FirearmBase).Assembly;
            var seen = new HashSet<object>(new RefEq());
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null) continue;
                var t = mb.GetType();
                if (t.Assembly != gameCode && t.Assembly != game) continue;
                string path = paths.TryGetValue(mb.transform, out var p) ? p : null;
                if (path == null) continue;
                Visit(f, mb, t, path, t.Name, "", 0, seen, gameCode, game);
            }
        }

        static void Visit(TemplateSheetFile f, object obj, Type type, string path, string component, string prefix, int depth,
                          HashSet<object> seen, Assembly gameCode, Assembly game)
        {
            if (obj == null || (!type.IsValueType && !seen.Add(obj))) return;
            for (var t = type; t != null && t != typeof(object) && t != typeof(MonoBehaviour) && t != typeof(Behaviour); t = t.BaseType)
            {
                foreach (var fi in t.GetFields(Fields))
                {
                    object v;
                    try { v = fi.GetValue(obj); } catch (Exception) { continue; }
                    if (v == null) continue;
                    var ft = fi.FieldType;
                    string name = prefix.Length == 0 ? fi.Name : prefix + "." + fi.Name;
                    var profile = ProfileOf(v, ft);
                    if (profile != null) { Add(f, profile, path, component, name); continue; }
                    if (depth >= Depth || ft.IsPrimitive || ft.IsEnum || ft == typeof(string) || typeof(UnityEngine.Object).IsAssignableFrom(ft)) continue;
                    if (v is IList list && !(v is string))
                    {
                        var et = ft.IsArray ? ft.GetElementType() : ft.IsGenericType ? ft.GetGenericArguments()[0] : null;
                        if (et == null || !Ours(et, gameCode, game)) continue;
                        for (int i = 0; i < list.Count && i < 32; i++)
                        {
                            var e = list[i];
                            if (e == null) continue;
                            var ep = ProfileOf(e, e.GetType());
                            if (ep != null) Add(f, ep, path, component, name + "[" + i + "]");
                            else if (!(e is UnityEngine.Object)) Visit(f, e, e.GetType(), path, component, name + "[" + i + "]", depth + 1, seen, gameCode, game);
                        }
                        continue;
                    }
                    var vt = v.GetType();
                    if (Ours(vt, gameCode, game)) Visit(f, v, vt, path, component, name, depth + 1, seen, gameCode, game);
                }
            }
        }

        static bool Ours(Type t, Assembly gameCode, Assembly game) =>
            t != null && !t.IsPrimitive && !t.IsEnum && t != typeof(string) && !typeof(UnityEngine.Object).IsAssignableFrom(t)
            && (t.Assembly == gameCode || t.Assembly == game);

        /// <summary>the sound set a field's value names: an external reference to one, or one itself, else null</summary>
        static AudioProfile ProfileOf(object v, Type ft)
        {
            if (v is AudioProfile direct) return direct;
            if (!ft.IsValueType || !ft.IsGenericType || ft.GetGenericTypeDefinition() != typeof(ExternalReference<>)) return null;
            if (!typeof(AudioProfile).IsAssignableFrom(ft.GetGenericArguments()[0])) return null;
            try
            {
                var m = ft.GetMethod("TryGetAsset", BindingFlags.Instance | BindingFlags.Public);
                var args = new object[] { null };
                if (m != null && m.Invoke(v, args) is bool ok && ok) return args[0] as AudioProfile;
            }
            catch (Exception) { }
            return null;
        }

        static void Add(TemplateSheetFile f, AudioProfile profile, string path, string component, string field)
        {
            var s = new SheetSound { Path = path, Component = component, Field = field, Kind = profile.GetType().Name };
            try { s.Profile = profile.name; } catch (Exception) { s.Profile = ""; }
            for (var t = profile.GetType(); t != null && t != typeof(object) && t != typeof(ScriptableObject); t = t.BaseType)
                foreach (var fi in t.GetFields(Fields))
                {
                    if (!SoundGame.IsEventReference(fi.FieldType)) continue;
                    string ev;
                    try { ev = SoundGame.NameOfReference(fi.GetValue(profile)); } catch (Exception) { continue; }
                    if (ev != null) s.Events.Add(new KeyValuePair<string, string>(fi.Name.TrimStart('_'), ev));
                }
            if (s.Events.Count > 0) f.Sounds.Add(s);
        }

        sealed class RefEq : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => RuntimeHelpers.GetHashCode(o);
        }
    }
}
