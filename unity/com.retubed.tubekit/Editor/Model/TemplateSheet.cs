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
        /// <summary>The mount types of the muzzle mount, as full content IDs, empty for none. Null in a sheet of an older TubeKit.</summary>
        internal List<string> MuzzleMounts;
        /// <summary>Each control the template has to the hand that may work it: both, left, right, or none. Null in a sheet of an older TubeKit.</summary>
        internal Dictionary<string, string> Hands;

        /// <summary>A role to how the game moves its objects, in the file's order. Null in a sheet of TubeKit 1.1.1 or older.</summary>
        internal List<KeyValuePair<string, List<TemplateSheetMotion>>> Motions;

        /// <summary>A role's motions: empty when the sheet has none for it, null when the sheet is older than motions.</summary>
        internal List<TemplateSheetMotion> MotionsOf(string role)
        {
            if (Motions == null) return null;
            foreach (var kv in Motions) if (kv.Key == role) return kv.Value;
            return new List<TemplateSheetMotion>();
        }
    }

    /// <summary>
    /// One way the game moves an object of a part, from 0 (at rest) to 1 (the full travel): rotation, in degrees about the
    /// object's own axes, linear, in meters along its parent's axes, or scale.
    /// </summary>
    internal sealed class TemplateSheetMotion
    {
        internal string Path, Type;
        internal float[] End;
        internal bool Additive;
        internal readonly List<TemplateSheetMotionKey> Keys = new List<TemplateSheetMotionKey>();
        /// <summary>
        /// The names of the part's positions, evenly spaced from 0 to 1, such as rest and pulled for a trigger, or safe,
        /// semi, and auto for a selector. Null in a sheet that does not name them.
        /// </summary>
        internal List<string> Positions;
    }

    internal sealed class TemplateSheetMotionKey
    {
        internal float At;
        internal float[] Move;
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
        /// <summary>The first round list's numbers that place its rounds and its follower. Null in a sheet of TubeKit 1.1 or older.</summary>
        internal TemplateSheetColumn Column;
    }

    /// <summary>
    /// A round list's numbers, as the game's round container has them: the round preview places rounds from them by
    /// MagazineStack's rule. Places in the magazine's frame, but FollowerRest, which is in FollowerParent's (null: the root).
    /// </summary>
    internal sealed class TemplateSheetColumn
    {
        internal float Spacing, Curvature, Straight, DoubleAngle, FollowerOffset;
        internal float[] Axis, CurveAxis;
        internal bool RoundLength, StartSide, FollowerMoves, FollowerByLastRound;
        internal int StraightRounds, BlendRounds, Capacity, VisibleRounds, Dummies, DummyStart;
        /// <summary>Places with no object (Path null). FollowerPose is never null.</summary>
        internal TemplateSheetPoint FollowerRest, FollowerParent, FollowerPose;
    }

    internal sealed class TemplateSheetRound
    {
        internal string Caliber, Projectile;
        internal readonly List<string> Live = new List<string>(), Spent = new List<string>();
        internal TemplateSheetBox LiveBox, SpentBox;
        internal double? PressurePsi, RecoilMultiplier, DamageMultiplier, DragMultiplier;
    }

    /// <summary>A muzzle device's thread, mounts, and suppression (format 10).</summary>
    internal sealed class TemplateSheetMuzzleDevice
    {
        internal readonly List<string> MountTypes = new List<string>(), Mounts = new List<string>();
        internal double? Bore;
        internal bool Suppressed;
    }

    /// <summary>A melee weapon's blades, grab points, and blunt parts (format 10).</summary>
    internal sealed class TemplateSheetMelee
    {
        internal readonly List<TemplateSheetBlade> Blades = new List<TemplateSheetBlade>();
        internal readonly List<string> GrabPoints = new List<string>();
        internal bool GripOnRoot;
        internal readonly List<List<string>> Blunts = new List<List<string>>();

        /// <summary>The blade of an index, or null.</summary>
        internal TemplateSheetBlade Blade(int index)
        {
            foreach (var b in Blades) if (b.Index == index) return b;
            return null;
        }
    }

    /// <summary>One of a melee weapon's blades: its object, its frame in the root's frame, its sizes, and its colliders.</summary>
    internal sealed class TemplateSheetBlade
    {
        internal int Index;
        internal string Path;
        internal float[] Pos, Rot;
        internal double? Length, Width, Sharpness;
        internal bool Point;
        internal readonly List<string> Colliders = new List<string>();
    }

    /// <summary>A sound set of the game's that a gun or magazine template names, and its sounds by field.</summary>
    internal sealed class TemplateSheetSound
    {
        internal string Path, Component, Field, Kind, Profile;
        internal readonly List<KeyValuePair<string, string>> Events = new List<KeyValuePair<string, string>>();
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
        internal TemplateSheetMelee Melee;
        internal TemplateSheetMuzzleDevice MuzzleDevice;
        /// <summary>A gun's or magazine's sound sets. Empty in a sheet of an older TubeKit.</summary>
        internal readonly List<TemplateSheetSound> Sounds = new List<TemplateSheetSound>();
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

        static readonly string[] Kinds = { "firearm", "magazine", "round", "melee", "muzzleDevice" };
        /// <summary>Which hand may work a control, as the item package's firearm.hands names it.</summary>
        static readonly string[] HandChoices = { "both", "left", "right", "none" };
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
            if (kind == null || kind.Kind != JKind.String || Array.IndexOf(Kinds, kind.String) < 0) throw new Fail("kind", "must be firearm, magazine, round, melee, or muzzleDevice");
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
                case "melee": s.Melee = Melee(sec, paths); break;
                case "muzzleDevice":
                    s.MuzzleDevice = new TemplateSheetMuzzleDevice { Bore = NumOrNull(sec, "bore", "muzzleDevice.bore"), Suppressed = Bool(sec, "suppressed", "muzzleDevice.suppressed", false) };
                    Texts(sec, "mountTypes", "muzzleDevice.mountTypes", s.MuzzleDevice.MountTypes);
                    Texts(sec, "mounts", "muzzleDevice.mounts", s.MuzzleDevice.Mounts);
                    break;
                default: s.Round = Round(sec, paths); break;
            }
            Sounds(top, paths, s.Sounds);
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        static void Sounds(JValue top, HashSet<string> paths, List<TemplateSheetSound> into)
        {
            var v = top.Get("sounds");
            if (Missing(v)) return;
            if (v.Kind != JKind.Array) throw new Fail("sounds", "must be a list");
            for (int i = 0; i < v.Items.Count; i++)
            {
                string p = "sounds[" + i + "]";
                var x = v.Items[i];
                if (x.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var path = x.Get("path");
                if (path == null || path.Kind != JKind.String || !paths.Contains(path.String)) throw new Fail(p + ".path", "must name an object's path");
                var snd = new TemplateSheetSound { Path = path.String };
                foreach (var k in new[] { "component", "field", "kind", "profile" })
                {
                    var tv = x.Get(k);
                    if (tv == null || tv.Kind != JKind.String) throw new Fail(p + "." + k, "must be text");
                    switch (k)
                    {
                        case "component": snd.Component = tv.String; break;
                        case "field": snd.Field = tv.String; break;
                        case "kind": snd.Kind = tv.String; break;
                        default: snd.Profile = tv.String; break;
                    }
                }
                var ev = x.Get("events");
                if (ev == null || ev.Kind != JKind.Object) throw new Fail(p + ".events", "must be an object");
                foreach (var kv in ev.Fields)
                {
                    if (kv.Value.Kind != JKind.String || kv.Value.String.Length == 0) throw new Fail(p + ".events." + kv.Key, "must be text that is not empty");
                    snd.Events.Add(new KeyValuePair<string, string>(kv.Key, kv.Value.String));
                }
                into.Add(snd);
            }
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
            if (!Missing(s.Get("muzzleMounts")))
            {
                f.MuzzleMounts = new List<string>();
                Texts(s, "muzzleMounts", "firearm.muzzleMounts", f.MuzzleMounts);
            }
            f.Motions = Motions(s, paths);
            var hands = s.Get("hands");
            if (!Missing(hands))
            {
                if (hands.Kind != JKind.Object) throw new Fail("firearm.hands", "must be an object");
                f.Hands = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (var kv in hands.Fields)
                {
                    if (kv.Value.Kind != JKind.String || Array.IndexOf(HandChoices, kv.Value.String) < 0)
                        throw new Fail("firearm.hands." + kv.Key, "must be both, left, right, or none");
                    f.Hands[kv.Key] = kv.Value.String;
                }
            }
            return f;
        }

        static readonly string[] MotionTypes = { "rotation", "linear", "scale" };

        static List<KeyValuePair<string, List<TemplateSheetMotion>>> Motions(JValue s, HashSet<string> paths)
        {
            var v = s.Get("motions");
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail("firearm.motions", "must be an object");
            var all = new List<KeyValuePair<string, List<TemplateSheetMotion>>>();
            foreach (var kv in v.Fields)
            {
                string p = "firearm.motions." + kv.Key;
                if (kv.Value.Kind != JKind.Array) throw new Fail(p, "must be a list");
                var list = new List<TemplateSheetMotion>();
                for (int i = 0; i < kv.Value.Items.Count; i++)
                {
                    string q = p + "[" + i + "]";
                    var x = kv.Value.Items[i];
                    if (x.Kind != JKind.Object) throw new Fail(q, "must be an object");
                    var path = x.Get("path");
                    if (path == null || path.Kind != JKind.String || !paths.Contains(path.String)) throw new Fail(q + ".path", "must name an object's path");
                    var type = x.Get("type");
                    if (type == null || type.Kind != JKind.String || Array.IndexOf(MotionTypes, type.String) < 0) throw new Fail(q + ".type", "must be rotation, linear, or scale");
                    var m = new TemplateSheetMotion { Path = path.String, Type = type.String, End = Vec(x, "end", q + ".end", 3, null) };
                    var keys = x.Get("keys");
                    if (!Missing(keys))
                    {
                        if (keys.Kind != JKind.Array) throw new Fail(q + ".keys", "must be a list");
                        for (int j = 0; j < keys.Items.Count; j++)
                        {
                            string r = q + ".keys[" + j + "]";
                            var k = keys.Items[j];
                            if (k.Kind != JKind.Object) throw new Fail(r, "must be an object");
                            var at = k.Get("at");
                            if (!IsNum(at) || at.Number < 0 || at.Number > 1) throw new Fail(r + ".at", "must be a number from 0 to 1");
                            m.Keys.Add(new TemplateSheetMotionKey { At = (float)at.Number, Move = Vec(k, "move", r + ".move", 3, null) });
                        }
                    }
                    m.Additive = Bool(x, "additive", q + ".additive", false);
                    var pos = x.Get("positions");
                    if (!Missing(pos))
                    {
                        if (pos.Kind != JKind.Array || pos.Items.Count < 2) throw new Fail(q + ".positions", "must be a list of two or more names");
                        m.Positions = new List<string>();
                        for (int j = 0; j < pos.Items.Count; j++)
                        {
                            var n = pos.Items[j];
                            if (n.Kind != JKind.String || n.String.Length == 0) throw new Fail(q + ".positions[" + j + "]", "must be a name");
                            m.Positions.Add(n.String);
                        }
                    }
                    list.Add(m);
                }
                all.Add(new KeyValuePair<string, List<TemplateSheetMotion>>(kv.Key, list));
            }
            return all;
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
            m.Column = Column(s.Get("column"));
            return m;
        }

        static float Num(JValue o, string key, string path, float dflt)
        {
            var v = o.Get(key);
            if (Missing(v)) return dflt;
            if (!IsNum(v)) throw new Fail(path, "must be a number");
            return (float)v.Number;
        }

        static int Count(JValue o, string key, string path, int dflt)
        {
            var v = o.Get(key);
            if (Missing(v)) return dflt;
            if (!IsWhole(v) || v.Number < 0) throw new Fail(path, "must be a whole number, 0 or more");
            return (int)v.Number;
        }

        static TemplateSheetColumn Column(JValue v)
        {
            if (Missing(v)) return null;
            const string p = "magazine.column";
            if (v.Kind != JKind.Object) throw new Fail(p, "must be an object or null");
            var c = new TemplateSheetColumn();
            c.Spacing = Num(v, "spacing", p + ".spacing", 0f);
            c.Axis = Vec(v, "axis", p + ".axis", 3, new float[] { 0, -1, 0 });
            c.CurveAxis = Vec(v, "curveAxis", p + ".curveAxis", 3, new float[] { 0, 0, 1 });
            c.Curvature = Num(v, "curvature", p + ".curvature", 0f);
            c.Straight = Num(v, "straight", p + ".straight", 0f);
            c.RoundLength = Bool(v, "roundLength", p + ".roundLength", false);
            c.DoubleAngle = Num(v, "doubleAngle", p + ".doubleAngle", 0f);
            c.StartSide = Bool(v, "startSide", p + ".startSide", false);
            c.StraightRounds = Count(v, "straightRounds", p + ".straightRounds", 0);
            c.BlendRounds = Count(v, "blendRounds", p + ".blendRounds", 1);
            c.Capacity = Count(v, "capacity", p + ".capacity", 0);
            c.VisibleRounds = Count(v, "visibleRounds", p + ".visibleRounds", 0);
            c.FollowerMoves = Bool(v, "followerMoves", p + ".followerMoves", false);
            c.FollowerRest = Place(v.Get("followerRest"), p + ".followerRest");
            c.FollowerParent = Place(v.Get("followerParent"), p + ".followerParent");
            c.FollowerOffset = Num(v, "followerOffset", p + ".followerOffset", 0f);
            c.FollowerPose = Place(v.Get("followerPose"), p + ".followerPose")
                             ?? new TemplateSheetPoint { Pos = new float[] { 0, 0, 0 }, Rot = new float[] { 0, 0, 0, 1 } };
            c.FollowerByLastRound = Bool(v, "followerByLastRound", p + ".followerByLastRound", false);
            c.Dummies = Count(v, "dummies", p + ".dummies", 0);
            c.DummyStart = Count(v, "dummyStart", p + ".dummyStart", 0);
            return c;
        }

        static TemplateSheetMelee Melee(JValue s, HashSet<string> paths)
        {
            var m = new TemplateSheetMelee();
            var bl = s.Get("blades");
            if (!Missing(bl))
            {
                if (bl.Kind != JKind.Array) throw new Fail("melee.blades", "must be a list of blades");
                for (int i = 0; i < bl.Items.Count; i++)
                {
                    string p = "melee.blades[" + i + "]";
                    var b = bl.Items[i];
                    if (b.Kind != JKind.Object) throw new Fail(p, "must be an object");
                    var n = b.Get("index");
                    if (!IsWhole(n) || n.Number < 0) throw new Fail(p + ".index", "must be a whole number, 0 or more");
                    var sb = new TemplateSheetBlade
                    {
                        Index = (int)n.Number,
                        Path = PathOrNull(b, "path", p + ".path", paths),
                        Pos = Vec(b, "pos", p + ".pos", 3, null),
                        Rot = Rot(b, "rot", p + ".rot"),
                        Length = NumOrNull(b, "length", p + ".length"),
                        Width = NumOrNull(b, "width", p + ".width"),
                        Sharpness = NumOrNull(b, "sharpness", p + ".sharpness"),
                        Point = Bool(b, "point", p + ".point", false),
                    };
                    PathList(b, "colliders", p + ".colliders", paths, sb.Colliders);
                    m.Blades.Add(sb);
                }
            }
            PathList(s, "grabPoints", "melee.grabPoints", paths, m.GrabPoints);
            m.GripOnRoot = Bool(s, "gripOnRoot", "melee.gripOnRoot", false);
            var bu = s.Get("blunts");
            if (!Missing(bu))
            {
                if (bu.Kind != JKind.Array) throw new Fail("melee.blunts", "must be a list of lists of object paths");
                for (int i = 0; i < bu.Items.Count; i++)
                {
                    var list = new List<string>();
                    PathListOf(bu.Items[i], "melee.blunts[" + i + "]", paths, list);
                    m.Blunts.Add(list);
                }
            }
            return m;
        }

        static void PathListOf(JValue v, string path, HashSet<string> paths, List<string> into)
        {
            if (Missing(v)) return;
            if (v.Kind != JKind.Array) throw new Fail(path, "must be a list of object paths");
            foreach (var x in v.Items) if (x.Kind != JKind.String || !paths.Contains(x.String)) throw new Fail(path, "must be a list of object paths");
            foreach (var x in v.Items) into.Add(x.String);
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
