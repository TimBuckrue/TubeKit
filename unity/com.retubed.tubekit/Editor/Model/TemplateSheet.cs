// A template sheet (docs\TEMPLATE_SHEET.md, format tubekit.template version 1) as plain data, and its reader. A sheet
// describes a game item that a package names as a template, read from the author's own game by `tubekit.py
// templates`. Unity-free: the offline tests compile it on .NET with the shared JSON reader. Drawing is elsewhere.
//
// The reader follows python\tubekit_py\sheet.py rule by rule, in the same order, with the same messages.
// tests\sheets\test_sheets.py runs both on the same vectors. Change a rule in both places, or neither.
using System;
using System.Collections.Generic;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    internal sealed class TemplateSheetBox
    {
        internal float[] Center, Size;
    }

    internal sealed class TemplateSheetCollider
    {
        /// <summary>box, sphere, capsule, or mesh.</summary>
        internal string Shape;
        internal float[] Center;
        /// <summary>A box's size, else null.</summary>
        internal float[] Size;
        internal float Radius, Height;
        internal int Axis = 1;
        /// <summary>A mesh collider's mesh bounds, or null.</summary>
        internal TemplateSheetBox Box;
        internal bool Convex, Trigger, Enabled = true;
    }

    internal sealed class TemplateSheetObject
    {
        internal string Name, Path, Parent;
        /// <summary>The place in the template root's frame.</summary>
        internal float[] Pos, Rot, Scale;
        internal bool Active = true, Drawn, ByName = true;
        /// <summary>The drawn mesh's bounds in the object's own frame, or null.</summary>
        internal TemplateSheetBox Box;
        internal readonly List<TemplateSheetCollider> Colliders = new List<TemplateSheetCollider>();
    }

    internal sealed class TemplateSheetPoint
    {
        /// <summary>The object at the point, or null.</summary>
        internal string Path;
        internal float[] Pos, Rot;
        internal bool Bindable;
    }

    internal sealed class TemplateSheetFirearm
    {
        /// <summary>The class, the definition's action, and TubeKit's kind of action (selfLoading, pump, boltAction, breakAction, rollingBlock, revolver), or null.</summary>
        internal string Class, Action, Kind;
        internal readonly List<string> FireModes = new List<string>(), Calibers = new List<string>(), Fits = new List<string>();
        /// <summary>The paths the action point moves by its offset (topmost), with the muzzle when no muzzle point is bound.</summary>
        internal readonly List<string> ActionMoves = new List<string>();
        /// <summary>The paths the muzzle point moves: the muzzle, then its mount.</summary>
        internal readonly List<string> MuzzleMoves = new List<string>();
    }

    internal sealed class TemplateSheetMagazine
    {
        internal string Fit, Container, Arrangement, Follower, Spring;
        internal readonly List<string> Calibers = new List<string>();
        internal int Containers = 1;
        /// <summary>Places with no object (Path null), or null.</summary>
        internal TemplateSheetPoint TopRound, PerRound;
        /// <summary>The paths of the template's shown rounds (the dummy rounds drawn in the magazine).</summary>
        internal readonly List<string> ShownRounds = new List<string>();
        /// <summary>Per round list: the places of its first rounds as the game computes them, top first (Path null).</summary>
        internal readonly List<List<TemplateSheetPoint>> Stacks = new List<List<TemplateSheetPoint>>();
    }

    internal sealed class TemplateSheetRound
    {
        internal string Caliber, Projectile;
        internal readonly List<string> Live = new List<string>(), Spent = new List<string>();
        internal TemplateSheetBox LiveBox, SpentBox;
        internal double? PressurePsi, RecoilMultiplier, DamageMultiplier, DragMultiplier;
    }

    internal sealed class TemplateSheet
    {
        internal const string FormatName = "tubekit.template";
        internal const int ReaderVersion = 1;
        internal const string Suffix = ".template.json";

        internal int Version, MinReader;
        internal string Id, ContentId, Kind, Name;
        internal string TubeKit, Retubed, Game, UnityVersion, Written;
        internal readonly List<TemplateSheetObject> Objects = new List<TemplateSheetObject>();
        /// <summary>Role to object path, in the file's order.</summary>
        internal readonly List<KeyValuePair<string, string>> Roles = new List<KeyValuePair<string, string>>();
        internal readonly List<KeyValuePair<string, TemplateSheetPoint>> Points = new List<KeyValuePair<string, TemplateSheetPoint>>();
        /// <summary>A package field to the template's present value, null when the template has none.</summary>
        internal readonly List<KeyValuePair<string, double?>> Values = new List<KeyValuePair<string, double?>>();
        internal TemplateSheetFirearm Firearm;
        internal TemplateSheetMagazine Magazine;
        internal TemplateSheetRound Round;
        internal readonly List<string> Problems = new List<string>();

        /// <summary>The object at a path, or null.</summary>
        internal TemplateSheetObject ObjectAt(string path)
        {
            foreach (var o in Objects) if (o.Path == path) return o;
            return null;
        }

        /// <summary>The roles whose object is at the path, in the sheet's order.</summary>
        internal List<string> RolesOf(string path)
        {
            var list = new List<string>();
            foreach (var kv in Roles) if (kv.Value == path) list.Add(kv.Key);
            return list;
        }

        internal TemplateSheetPoint Point(string name)
        {
            foreach (var kv in Points) if (kv.Key == name) return kv.Value;
            return null;
        }

        internal bool TryValue(string field, out double? value)
        {
            foreach (var kv in Values) if (kv.Key == field) { value = kv.Value; return true; }
            value = null;
            return false;
        }
    }

    /// <summary>What a sheet's text reads as: the sheet, or the first mistake ("path: what.") and its path.</summary>
    internal sealed class TemplateSheetResult
    {
        internal TemplateSheet Sheet;
        internal string Error, ErrorPath;
    }

    internal static class TemplateSheetReader
    {
        sealed class Fail : Exception
        {
            internal readonly string Path;
            internal Fail(string path, string what) : base(path + ": " + what + ".") { Path = path; }
        }

        static readonly string[] Kinds = { "firearm", "magazine", "round" };
        static readonly string[] Shapes = { "box", "sphere", "capsule", "mesh" };

        internal static TemplateSheetResult Read(string text)
        {
            JValue top;
            try { top = PackageJson.Parse(text); }
            catch (JsonFormatException e) { return new TemplateSheetResult { Error = e.Message, ErrorPath = "json" }; }
            try { return new TemplateSheetResult { Sheet = Check(top) }; }
            catch (Fail f) { return new TemplateSheetResult { Error = f.Message, ErrorPath = f.Path }; }
        }

        internal static TemplateSheetResult ReadFile(string path)
        {
            string text;
            try { text = System.IO.File.ReadAllText(path, new System.Text.UTF8Encoding(false, true)); }
            catch (System.Text.DecoderFallbackException) { return new TemplateSheetResult { Error = "not valid JSON: the file is not UTF-8.", ErrorPath = "json" }; }
            catch (Exception e) { return new TemplateSheetResult { Error = "file: cannot be read (" + e.Message + ").", ErrorPath = "file" }; }
            return Read(text);
        }

        // ------------------------------------------------------------------------------------------------ values
        static bool IsNum(JValue v) => v != null && v.Kind == JKind.Number;
        static bool IsWhole(JValue v) => IsNum(v) && v.IsInteger;
        static bool Missing(JValue v) => v == null || v.Kind == JKind.Null;

        static bool Nums(JValue v, int n)
        {
            if (v == null || v.Kind != JKind.Array || v.Items.Count != n) return false;
            foreach (var x in v.Items) if (x.Kind != JKind.Number) return false;
            return true;
        }

        static float[] ToFloats(JValue v)
        {
            var a = new float[v.Items.Count];
            for (int i = 0; i < a.Length; i++) a[i] = (float)v.Items[i].Number;
            return a;
        }

        static float[] Vec(JValue o, string key, string path, int n, float[] dflt)
        {
            var v = o.Get(key);
            if (Missing(v) && dflt != null) return (float[])dflt.Clone();
            if (!Nums(v, n)) throw new Fail(path, "must be " + n + " numbers");
            return ToFloats(v);
        }

        static float[] Rot(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return new float[] { 0, 0, 0, 1 };
            if (!Nums(v, 4)) throw new Fail(path, "must be 4 numbers of length 1");
            double s = 0;
            foreach (var x in v.Items) s += x.Number * x.Number;
            if (Math.Abs(Math.Sqrt(s) - 1.0) > 0.01) throw new Fail(path, "must be 4 numbers of length 1");
            return ToFloats(v);
        }

        static bool Bool(JValue o, string key, string path, bool dflt)
        {
            var v = o.Get(key);
            if (Missing(v)) return dflt;
            if (v.Kind != JKind.Bool) throw new Fail(path, "must be true or false");
            return v.Bool;
        }

        static string TextOrNull(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return null;
            if (v.Kind != JKind.String) throw new Fail(path, "must be text or null");
            return v.String;
        }

        static double? NumOrNull(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return null;
            if (v.Kind != JKind.Number) throw new Fail(path, "must be a number or null");
            return v.Number;
        }

        static void Texts(JValue o, string key, string path, List<string> into)
        {
            var v = o.Get(key);
            if (Missing(v)) return;
            if (v.Kind != JKind.Array) throw new Fail(path, "must be a list of text");
            foreach (var x in v.Items) if (x.Kind != JKind.String) throw new Fail(path, "must be a list of text");
            foreach (var x in v.Items) into.Add(x.String);
        }

        static float NonNeg(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (!IsNum(v) || v.Number < 0) throw new Fail(path, "must be a number, 0 or more");
            return (float)v.Number;
        }

        static float[] Size(JValue v, string path)
        {
            if (!Nums(v, 3)) throw new Fail(path, "must be 3 numbers, 0 or more");
            foreach (var x in v.Items) if (x.Number < 0) throw new Fail(path, "must be 3 numbers, 0 or more");
            return ToFloats(v);
        }

        static TemplateSheetBox Box(JValue v, string path)
        {
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var center = Vec(v, "center", path + ".center", 3, null);
            return new TemplateSheetBox { Center = center, Size = Size(v.Get("size"), path + ".size") };
        }

        static TemplateSheetPoint Place(JValue v, string path)
        {
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var pos = Vec(v, "pos", path + ".pos", 3, null);
            return new TemplateSheetPoint { Pos = pos, Rot = Rot(v, "rot", path + ".rot") };
        }

        static string PathOrNull(JValue o, string key, string path, HashSet<string> paths)
        {
            var v = o.Get(key);
            if (Missing(v)) return null;
            if (v.Kind != JKind.String || !paths.Contains(v.String)) throw new Fail(path, "must name an object's path or be null");
            return v.String;
        }

        static JValue ObjectMap(JValue top, string key)
        {
            var v = top.Get(key);
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(key, "must be an object");
            return v;
        }

        // ------------------------------------------------------------------------------------------------ the sheet
        static TemplateSheet Check(JValue top)
        {
            if (top.Kind != JKind.Object) throw new Fail("top", "the sheet must be a JSON object");
            var fmt = top.Get("format");
            if (fmt == null || fmt.Kind != JKind.String || fmt.String != TemplateSheet.FormatName) throw new Fail("format", "must be \"" + TemplateSheet.FormatName + "\"");
            var version = top.Get("version");
            if (!IsWhole(version) || version.Number < 1) throw new Fail("version", "must be a whole number, 1 or more");
            var mrv = top.Get("minReader");
            double mr = 1;
            if (!Missing(mrv))
            {
                if (!IsWhole(mrv) || mrv.Number < 1) throw new Fail("minReader", "must be a whole number, 1 or more");
                mr = mrv.Number;
            }
            if (mr > TemplateSheet.ReaderVersion) throw new Fail("minReader", "this sheet needs a newer TubeKit (template sheet format " + (long)mr + ")");
            var s = new TemplateSheet { Version = (int)version.Number, MinReader = (int)mr };
            foreach (var k in new[] { "id", "contentId" })
            {
                var v = top.Get(k);
                if (v == null || v.Kind != JKind.String || v.String.Length == 0) throw new Fail(k, "must be text that is not empty");
                if (k == "id") s.Id = v.String; else s.ContentId = v.String;
            }
            var kind = top.Get("kind");
            if (kind == null || kind.Kind != JKind.String || Array.IndexOf(Kinds, kind.String) < 0) throw new Fail("kind", "must be firearm, magazine, or round");
            s.Kind = kind.String;
            var name = top.Get("name");
            if (!Missing(name) && name.Kind != JKind.String) throw new Fail("name", "must be text");
            s.Name = Missing(name) ? "" : name.String;
            s.TubeKit = TextOrNull(top, "tubekit", "tubekit");
            s.Retubed = TextOrNull(top, "retubed", "retubed");
            s.Game = TextOrNull(top, "game", "game");
            s.UnityVersion = TextOrNull(top, "unity", "unity");
            s.Written = TextOrNull(top, "written", "written");

            var paths = Objects(top, s);

            var roles = ObjectMap(top, "roles");
            if (roles != null)
                foreach (var kv in roles.Fields)
                {
                    if (kv.Value.Kind != JKind.String || !paths.Contains(kv.Value.String)) throw new Fail("roles." + kv.Key, "must name an object's path");
                    s.Roles.Add(new KeyValuePair<string, string>(kv.Key, kv.Value.String));
                }
            var points = ObjectMap(top, "points");
            if (points != null)
                foreach (var kv in points.Fields)
                {
                    string p = "points." + kv.Key;
                    var v = kv.Value;
                    if (v.Kind != JKind.Object) throw new Fail(p, "must be an object");
                    var pt = new TemplateSheetPoint { Path = PathOrNull(v, "path", p + ".path", paths) };
                    pt.Pos = Vec(v, "pos", p + ".pos", 3, null);
                    pt.Rot = Rot(v, "rot", p + ".rot");
                    pt.Bindable = Bool(v, "bindable", p + ".bindable", false);
                    s.Points.Add(new KeyValuePair<string, TemplateSheetPoint>(kv.Key, pt));
                }
            var values = ObjectMap(top, "values");
            if (values != null)
                foreach (var kv in values.Fields)
                {
                    if (!Missing(kv.Value) && kv.Value.Kind != JKind.Number) throw new Fail("values." + kv.Key, "must be a number or null");
                    s.Values.Add(new KeyValuePair<string, double?>(kv.Key, Missing(kv.Value) ? (double?)null : kv.Value.Number));
                }

            var sec = top.Get(s.Kind);
            if (sec == null || sec.Kind != JKind.Object) throw new Fail(s.Kind, "must be an object for a " + s.Kind + " sheet");
            switch (s.Kind)
            {
                case "firearm": s.Firearm = Firearm(sec, paths); break;
                case "magazine": s.Magazine = Magazine(sec, paths); break;
                default: s.Round = Round(sec, paths); break;
            }
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        static HashSet<string> Objects(JValue top, TemplateSheet s)
        {
            var objs = top.Get("objects");
            if (objs == null || objs.Kind != JKind.Array || objs.Items.Count == 0) throw new Fail("objects", "must be a list with at least one object");
            var paths = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < objs.Items.Count; i++)
            {
                string p = "objects[" + i + "]";
                var o = objs.Items[i];
                if (o.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var name = o.Get("name");
                if (name == null || name.Kind != JKind.String) throw new Fail(p + ".name", "must be text");
                var path = o.Get("path");
                if (path == null || path.Kind != JKind.String) throw new Fail(p + ".path", "must be text");
                if (i == 0 && path.String != "") throw new Fail(p + ".path", "the first object is the root, with the path \"\"");
                if (i > 0 && path.String == "") throw new Fail(p + ".path", "must not be empty below the root");
                if (paths.Contains(path.String)) throw new Fail(p + ".path", "appears twice");
                var parent = o.Get("parent");
                if (i == 0 && !Missing(parent)) throw new Fail(p + ".parent", "the root has no parent");
                if (i > 0 && (parent == null || parent.Kind != JKind.String || !paths.Contains(parent.String))) throw new Fail(p + ".parent", "must name an object listed before it");
                var ob = new TemplateSheetObject { Name = name.String, Path = path.String, Parent = i == 0 ? null : parent.String };
                ob.Pos = Vec(o, "pos", p + ".pos", 3, new float[] { 0, 0, 0 });
                ob.Rot = Rot(o, "rot", p + ".rot");
                ob.Scale = Vec(o, "scale", p + ".scale", 3, new float[] { 1, 1, 1 });
                ob.Active = Bool(o, "active", p + ".active", true);
                ob.Drawn = Bool(o, "drawn", p + ".drawn", false);
                ob.ByName = Bool(o, "byName", p + ".byName", true);
                ob.Box = Box(o.Get("box"), p + ".box");
                var cols = o.Get("colliders");
                if (!Missing(cols))
                {
                    if (cols.Kind != JKind.Array) throw new Fail(p + ".colliders", "must be a list");
                    for (int j = 0; j < cols.Items.Count; j++) ob.Colliders.Add(Collider(cols.Items[j], p + ".colliders[" + j + "]"));
                }
                paths.Add(path.String);
                s.Objects.Add(ob);
            }
            return paths;
        }

        static TemplateSheetCollider Collider(JValue c, string path)
        {
            if (c.Kind != JKind.Object) throw new Fail(path, "must be an object");
            var shape = c.Get("shape");
            if (shape == null || shape.Kind != JKind.String || Array.IndexOf(Shapes, shape.String) < 0) throw new Fail(path + ".shape", "must be box, sphere, capsule, or mesh");
            var col = new TemplateSheetCollider { Shape = shape.String, Center = Vec(c, "center", path + ".center", 3, new float[] { 0, 0, 0 }) };
            switch (col.Shape)
            {
                case "box":
                    col.Size = Size(c.Get("size"), path + ".size");
                    break;
                case "sphere":
                    col.Radius = NonNeg(c, "radius", path + ".radius");
                    break;
                case "capsule":
                    col.Radius = NonNeg(c, "radius", path + ".radius");
                    col.Height = NonNeg(c, "height", path + ".height");
                    var axis = c.Get("axis");
                    if (!Missing(axis))
                    {
                        if (!IsWhole(axis) || axis.Number < 0 || axis.Number > 2) throw new Fail(path + ".axis", "must be 0, 1, or 2");
                        col.Axis = (int)axis.Number;
                    }
                    break;
                default:
                    col.Box = Box(c.Get("box"), path + ".box");
                    col.Convex = Bool(c, "convex", path + ".convex", false);
                    break;
            }
            col.Trigger = Bool(c, "trigger", path + ".trigger", false);
            col.Enabled = Bool(c, "enabled", path + ".enabled", true);
            return col;
        }

        static void PathList(JValue s, string key, string path, HashSet<string> paths, List<string> into)
        {
            var v = s.Get(key);
            if (Missing(v)) return;
            if (v.Kind != JKind.Array) throw new Fail(path, "must be a list of object paths");
            foreach (var x in v.Items) if (x.Kind != JKind.String || !paths.Contains(x.String)) throw new Fail(path, "must be a list of object paths");
            foreach (var x in v.Items) into.Add(x.String);
        }

        static TemplateSheetFirearm Firearm(JValue s, HashSet<string> paths)
        {
            var f = new TemplateSheetFirearm { Class = TextOrNull(s, "class", "firearm.class"), Action = TextOrNull(s, "action", "firearm.action"),
                                               Kind = TextOrNull(s, "kind", "firearm.kind") };
            Texts(s, "fireModes", "firearm.fireModes", f.FireModes);
            Texts(s, "calibers", "firearm.calibers", f.Calibers);
            Texts(s, "fits", "firearm.fits", f.Fits);
            PathList(s, "actionMoves", "firearm.actionMoves", paths, f.ActionMoves);
            PathList(s, "muzzleMoves", "firearm.muzzleMoves", paths, f.MuzzleMoves);
            return f;
        }

        static TemplateSheetMagazine Magazine(JValue s, HashSet<string> paths)
        {
            var m = new TemplateSheetMagazine { Fit = TextOrNull(s, "fit", "magazine.fit") };
            Texts(s, "calibers", "magazine.calibers", m.Calibers);
            m.Container = TextOrNull(s, "container", "magazine.container");
            m.Arrangement = TextOrNull(s, "arrangement", "magazine.arrangement");
            var n = s.Get("containers");
            if (!Missing(n))
            {
                if (!IsWhole(n) || n.Number < 0) throw new Fail("magazine.containers", "must be a whole number, 0 or more");
                m.Containers = (int)n.Number;
            }
            m.TopRound = Place(s.Get("topRound"), "magazine.topRound");
            m.PerRound = Place(s.Get("perRound"), "magazine.perRound");
            m.Follower = PathOrNull(s, "follower", "magazine.follower", paths);
            m.Spring = PathOrNull(s, "spring", "magazine.spring", paths);
            PathList(s, "shownRounds", "magazine.shownRounds", paths, m.ShownRounds);
            var stacks = s.Get("stacks");
            if (!Missing(stacks))
            {
                if (stacks.Kind != JKind.Array) throw new Fail("magazine.stacks", "must be a list of lists of places");
                for (int i = 0; i < stacks.Items.Count; i++)
                {
                    string p = "magazine.stacks[" + i + "]";
                    var st = stacks.Items[i];
                    if (st.Kind != JKind.Array) throw new Fail(p, "must be a list of places");
                    var places = new List<TemplateSheetPoint>();
                    for (int j = 0; j < st.Items.Count; j++)
                    {
                        if (st.Items[j].Kind != JKind.Object) throw new Fail(p + "[" + j + "]", "must be an object");
                        places.Add(Place(st.Items[j], p + "[" + j + "]"));
                    }
                    m.Stacks.Add(places);
                }
            }
            return m;
        }

        static TemplateSheetRound Round(JValue s, HashSet<string> paths)
        {
            var r = new TemplateSheetRound { Caliber = TextOrNull(s, "caliber", "round.caliber"), Projectile = TextOrNull(s, "projectile", "round.projectile") };
            foreach (var k in new[] { "live", "spent" })
            {
                var v = s.Get(k);
                var into = k == "live" ? r.Live : r.Spent;
                if (Missing(v)) continue;
                if (v.Kind != JKind.Array) throw new Fail("round." + k, "must be a list of object paths");
                foreach (var x in v.Items) if (x.Kind != JKind.String || !paths.Contains(x.String)) throw new Fail("round." + k, "must be a list of object paths");
                foreach (var x in v.Items) into.Add(x.String);
            }
            r.LiveBox = Box(s.Get("liveBox"), "round.liveBox");
            r.SpentBox = Box(s.Get("spentBox"), "round.spentBox");
            r.PressurePsi = NumOrNull(s, "pressurePSI", "round.pressurePSI");
            r.RecoilMultiplier = NumOrNull(s, "recoilMultiplier", "round.recoilMultiplier");
            r.DamageMultiplier = NumOrNull(s, "damageMultiplier", "round.damageMultiplier");
            r.DragMultiplier = NumOrNull(s, "dragMultiplier", "round.dragMultiplier");
            return r;
        }
    }
}
