// The item sheet (docs\ITEM_SHEET.md, format tubekit.item version 1) as plain data, and its readers: itemsheet.json (a
// run: the items it wrote and its problems), <ID>.item.json (one game item's objects, renderers, and materials), and the
// renderers' <ID>.<N>.itemmesh files, which are the hand sheet's mesh format (HandSheetReader.ReadMesh reads them). An
// item sheet is read from the author's own game by `tubekit.py items`, or by `templates` and `hands` with
// --item-sheets. The data and the readers are Unity-free: the offline tests compile them on .NET with the shared JSON
// reader and the hand sheet's reader.
//
// The readers follow python\tubekit_py\itemsheet.py rule by rule, in the same order, with the same messages.
// tests\itemsheet\test_itemsheet.py runs both on the same vectors. Change a rule in both places, or neither.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>One object of an item's prefab, its place in the item's root frame.</summary>
    internal sealed class ItemSheetObject
    {
        internal string Name, Path, Parent;
        internal float[] Pos, Rot, Scale;
        internal bool Active = true;
        /// <summary>An item of its own, such as a sight that comes on a gun. Never the root.</summary>
        internal bool Item;
        /// <summary>The index of the parent in the sheet's objects, -1 for the root.</summary>
        internal int ParentIndex = -1;
    }

    /// <summary>One renderer of the item and its mesh file.</summary>
    internal sealed class ItemSheetRenderer
    {
        internal string Path, File, Mesh;
        internal bool Skinned, Enabled = true;
        internal int Vertices, Triangles, Submeshes;
        /// <summary>Per submesh, a material's name, or null.</summary>
        internal readonly List<string> Materials = new List<string>();
        /// <summary>The index of its object in the sheet's objects.</summary>
        internal int Object;
        /// <summary>False when it is on an object that is an item of its own, or below one: a skin of the item leaves it.</summary>
        internal bool Own = true;
    }

    internal sealed class ItemSheetMaterial
    {
        internal string Name, Shader, Texture, BaseMap;
        /// <summary>The base map's width and height as the game has it, or null.</summary>
        internal int[] Size;
        internal float[] Color;

        /// <summary>True on the game's standard shader, whose maps a skin changes.</summary>
        internal bool Standard => Shader == ItemSheet.StandardShader;
    }

    internal sealed class ItemSheet
    {
        internal const string FormatName = "tubekit.item";
        internal const int ReaderVersion = 1;
        internal const string Suffix = ".item.json", MeshSuffix = ".itemmesh", PictureSuffix = ".item.png";
        /// <summary>The game's standard shader: a skin changes the maps of a material on it.</summary>
        internal const string StandardShader = "Shader Graphs/Footlong Standard";

        internal int Version, MinReader;
        internal string Id, ContentId, Name;
        internal string TubeKit, Retubed, Game, UnityVersion, Written;
        internal readonly List<ItemSheetObject> Objects = new List<ItemSheetObject>();
        internal readonly List<ItemSheetRenderer> Renderers = new List<ItemSheetRenderer>();
        internal readonly List<ItemSheetMaterial> Materials = new List<ItemSheetMaterial>();
        internal readonly List<string> Problems = new List<string>();

        internal ItemSheetMaterial Material(string name)
        {
            foreach (var m in Materials) if (m.Name == name) return m;
            return null;
        }

        internal ItemSheetObject Object(string path)
        {
            foreach (var o in Objects) if (o.Path == path) return o;
            return null;
        }

        /// <summary>The names of the materials the item's own renderers draw with, in the sheet's order of materials.</summary>
        internal List<string> OwnMaterials()
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in Renderers)
                if (r.Own) foreach (var m in r.Materials) if (m != null) used.Add(m);
            var list = new List<string>();
            foreach (var m in Materials) if (used.Contains(m.Name)) list.Add(m.Name);
            return list;
        }

        /// <summary>
        /// The paths a game part may name, in the sheet's order: "" for the whole item, then each object the game finds by
        /// its path (no "#" in it) with a renderer that is not skinned at it or below it.
        /// </summary>
        internal List<string> PartPaths()
        {
            var draws = new bool[Objects.Count];
            foreach (var r in Renderers)
                if (!r.Skinned)
                    for (int i = r.Object; i >= 0; i = Objects[i].ParentIndex) draws[i] = true;
            var list = new List<string>();
            for (int i = 0; i < Objects.Count; i++)
                if (draws[i] && Objects[i].Path.IndexOf('#') < 0) list.Add(Objects[i].Path);
            if (list.Count == 0 || list[0] != "") list.Insert(0, "");
            return list;
        }

        /// <summary>True when the object at index is the object at path or below it.</summary>
        internal bool Under(int index, string path)
        {
            for (int i = index; i >= 0; i = Objects[i].ParentIndex)
                if (Objects[i].Path == path) return true;
            return false;
        }
    }

    internal sealed class ItemSheetRunEntry
    {
        internal string Id, ContentId, Name, File;
    }

    /// <summary>itemsheet.json: what one run wrote.</summary>
    internal sealed class ItemSheetRun
    {
        internal const string FormatName = "tubekit.itemsheet";
        internal const string FileName = "itemsheet.json";

        internal int Version, MinReader;
        internal string TubeKit, Retubed, Game, UnityVersion, Written;
        internal readonly List<ItemSheetRunEntry> Items = new List<ItemSheetRunEntry>();
        internal readonly List<string> Problems = new List<string>();
    }

    internal static class ItemSheetReader
    {
        sealed class Fail : Exception
        {
            internal readonly string Path;
            internal Fail(string path, string what) : base(path + ": " + what + ".") { Path = path; }
        }

        // ------------------------------------------------------------------------------------------------ reading
        internal static HandSheetResult<ItemSheetRun> ReadRun(string text) => Json(text, CheckRun);
        internal static HandSheetResult<ItemSheet> Read(string text) => Json(text, CheckItem);
        internal static HandSheetResult<ItemSheetRun> ReadRunFile(string path) => FromFile(path, ReadRun);
        internal static HandSheetResult<ItemSheet> ReadFile(string path) => FromFile(path, Read);

        static HandSheetResult<T> Json<T>(string text, Func<JValue, T> check) where T : class
        {
            JValue top;
            try { top = PackageJson.Parse(text); }
            catch (JsonFormatException e) { return new HandSheetResult<T> { Error = e.Message, ErrorPath = "json" }; }
            try { return new HandSheetResult<T> { Value = check(top) }; }
            catch (Fail f) { return new HandSheetResult<T> { Error = f.Message, ErrorPath = f.Path }; }
        }

        static HandSheetResult<T> FromFile<T>(string path, Func<string, HandSheetResult<T>> read) where T : class
        {
            string text;
            try { text = System.IO.File.ReadAllText(path, new System.Text.UTF8Encoding(false, true)); }
            catch (System.Text.DecoderFallbackException) { return new HandSheetResult<T> { Error = "not valid JSON: the file is not UTF-8.", ErrorPath = "json" }; }
            catch (Exception e) { return new HandSheetResult<T> { Error = "file: cannot be read (" + e.Message + ").", ErrorPath = "file" }; }
            return read(text);
        }

        /// <summary>
        /// Null when renderers[index] of the sheet matches its mesh file, else the mistake; errorPath is its path. The file
        /// holds one hand (side 0) with one bone that is no joint.
        /// </summary>
        internal static string CheckRenderer(ItemSheet sheet, int index, HandMesh mesh, out string errorPath)
        {
            errorPath = null;
            var r = sheet.Renderers[index];
            string p = "renderers[" + index + "]";
            var f = mesh != null ? mesh.Left : null;
            if (f == null || mesh.Right != null) return Mismatch(p + ".file", "must hold one mesh", out errorPath);
            if (f.Bones != 1 || f.Joints[0] != -1) return Mismatch(p + ".file", "must have one bone that is no joint", out errorPath);
            if (r.Vertices != f.Vertices) return Mismatch(p + ".vertices", "does not match its file", out errorPath);
            if (r.Triangles != f.Triangles) return Mismatch(p + ".triangles", "does not match its file", out errorPath);
            if (r.Submeshes != f.Submeshes.Count) return Mismatch(p + ".submeshes", "does not match its file", out errorPath);
            return null;
        }

        static string Mismatch(string path, string what, out string errorPath)
        {
            errorPath = path;
            return path + ": " + what + ".";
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
            if (Missing(v)) return (float[])dflt.Clone();
            if (!Nums(v, n)) throw new Fail(path, "must be " + n + " numbers");
            return ToFloats(v);
        }

        static float[] Rot(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return new float[] { 0, 0, 0, 1 };
            bool ok = Nums(v, 4);
            if (ok)
            {
                double s = 0;
                foreach (var x in v.Items) s += x.Number * x.Number;
                ok = Math.Abs(Math.Sqrt(s) - 1.0) <= 0.01;
            }
            if (!ok) throw new Fail(path, "must be 4 numbers of length 1");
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

        static string TextRequired(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (v == null || v.Kind != JKind.String || v.String.Length == 0) throw new Fail(path, "must be text that is not empty");
            return v.String;
        }

        static int Whole(JValue o, string key, string path, int least)
        {
            var v = o.Get(key);
            if (!IsWhole(v) || v.Number < least) throw new Fail(path, "must be a whole number, " + least + " or more");
            return (int)v.Number;
        }

        static void Texts(JValue o, string key, string path, List<string> into)
        {
            var v = o.Get(key);
            if (Missing(v)) return;
            if (v.Kind != JKind.Array) throw new Fail(path, "must be a list of text");
            foreach (var x in v.Items) if (x.Kind != JKind.String) throw new Fail(path, "must be a list of text");
            foreach (var x in v.Items) into.Add(x.String);
        }

        static List<JValue> List(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return new List<JValue>();
            if (v.Kind != JKind.Array) throw new Fail(path, "must be a list");
            return v.Items;
        }

        static bool FileName(JValue v, string suffix)
        {
            if (v == null || v.Kind != JKind.String) return false;
            string s = v.String;
            return s.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && s.Length > suffix.Length && !s.StartsWith(".") &&
                   s.IndexOf('/') < 0 && s.IndexOf('\\') < 0 && s.IndexOf(':') < 0;
        }

        static void Head(JValue top, string format, out int version, out int minReader)
        {
            if (top == null || top.Kind != JKind.Object) throw new Fail("top", "the sheet must be a JSON object");
            var f = top.Get("format");
            if (f == null || f.Kind != JKind.String || f.String != format) throw new Fail("format", "must be \"" + format + "\"");
            var ver = top.Get("version");
            if (!IsWhole(ver) || ver.Number < 1) throw new Fail("version", "must be a whole number, 1 or more");
            var mr = top.Get("minReader");
            double m = 1;
            if (!Missing(mr))
            {
                if (!IsWhole(mr) || mr.Number < 1) throw new Fail("minReader", "must be a whole number, 1 or more");
                m = mr.Number;
            }
            if (m > ItemSheet.ReaderVersion) throw new Fail("minReader", "this sheet needs a newer TubeKit (item sheet format " + (long)m + ")");
            version = (int)ver.Number;
            minReader = (int)m;
        }

        // ------------------------------------------------------------------------------------------------ itemsheet.json
        static ItemSheetRun CheckRun(JValue top)
        {
            var s = new ItemSheetRun();
            Head(top, ItemSheetRun.FormatName, out s.Version, out s.MinReader);
            var c = top.Get("complete");
            if (c == null || c.Kind != JKind.Bool || !c.Bool) throw new Fail("complete", "must be true: the run that wrote the sheet did not finish");
            s.TubeKit = TextOrNull(top, "tubekit", "tubekit");
            s.Retubed = TextOrNull(top, "retubed", "retubed");
            s.Game = TextOrNull(top, "game", "game");
            s.UnityVersion = TextOrNull(top, "unity", "unity");
            s.Written = TextOrNull(top, "written", "written");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var list = List(top, "items", "items");
            for (int i = 0; i < list.Count; i++)
            {
                string p = "items[" + i + "]";
                var it = list[i];
                if (it.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var e = new ItemSheetRunEntry { Id = TextRequired(it, "id", p + ".id") };
                if (!ids.Add(e.Id)) throw new Fail(p + ".id", "appears twice");
                e.ContentId = TextOrNull(it, "contentId", p + ".contentId");
                e.Name = TextOrNull(it, "name", p + ".name") ?? "";
                if (!FileName(it.Get("file"), ItemSheet.Suffix)) throw new Fail(p + ".file", "must be a file name that ends with " + ItemSheet.Suffix);
                e.File = it.Get("file").String;
                s.Items.Add(e);
            }
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        // ------------------------------------------------------------------------------------------------ <ID>.item.json
        static ItemSheet CheckItem(JValue top)
        {
            var s = new ItemSheet();
            Head(top, ItemSheet.FormatName, out s.Version, out s.MinReader);
            s.Id = TextRequired(top, "id", "id");
            s.ContentId = TextRequired(top, "contentId", "contentId");
            s.Name = TextOrNull(top, "name", "name") ?? "";
            s.TubeKit = TextOrNull(top, "tubekit", "tubekit");
            s.Retubed = TextOrNull(top, "retubed", "retubed");
            s.Game = TextOrNull(top, "game", "game");
            s.UnityVersion = TextOrNull(top, "unity", "unity");
            s.Written = TextOrNull(top, "written", "written");
            Objects(top, s);
            Renderers(top, s);
            Materials(top, s);
            for (int i = 0; i < s.Renderers.Count; i++)
                for (int k = 0; k < s.Renderers[i].Materials.Count; k++)
                {
                    string m = s.Renderers[i].Materials[k];
                    if (m != null && s.Material(m) == null)
                        throw new Fail("renderers[" + i + "].materials[" + k + "]", "must name a material of the list or be null");
                }
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        static void Objects(JValue top, ItemSheet s)
        {
            var v = top.Get("objects");
            if (v == null || v.Kind != JKind.Array || v.Items.Count == 0) throw new Fail("objects", "must be a list, the root first");
            var index = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < v.Items.Count; i++)
            {
                string p = "objects[" + i + "]";
                var o = v.Items[i];
                if (o.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var name = o.Get("name");
                if (name == null || name.Kind != JKind.String) throw new Fail(p + ".name", "must be text");
                var path = o.Get("path");
                if (path == null || path.Kind != JKind.String) throw new Fail(p + ".path", "must be text");
                if (index.ContainsKey(path.String)) throw new Fail(p + ".path", "appears twice");
                var parent = o.Get("parent");
                var x = new ItemSheetObject { Name = name.String, Path = path.String };
                if (i == 0)
                {
                    if (path.String.Length != 0) throw new Fail(p + ".path", "must be \"\" for the root");
                    if (!Missing(parent)) throw new Fail(p + ".parent", "must be null for the root");
                }
                else
                {
                    if (path.String.Length == 0) throw new Fail(p + ".path", "must not be empty: only the root's is");
                    if (parent == null || parent.Kind != JKind.String || !index.ContainsKey(parent.String))
                        throw new Fail(p + ".parent", "must be the path of an object listed before it");
                    x.Parent = parent.String;
                    x.ParentIndex = index[parent.String];
                }
                x.Pos = Vec(o, "pos", p + ".pos", 3, new float[] { 0, 0, 0 });
                x.Rot = Rot(o, "rot", p + ".rot");
                x.Scale = Vec(o, "scale", p + ".scale", 3, new float[] { 1, 1, 1 });
                x.Active = Bool(o, "active", p + ".active", true);
                x.Item = Bool(o, "item", p + ".item", false);
                if (i == 0 && x.Item) throw new Fail(p + ".item", "must be false: the root is never an item of its own");
                index[x.Path] = i;
                s.Objects.Add(x);
            }
        }

        static void Renderers(JValue top, ItemSheet s)
        {
            var list = List(top, "renderers", "renderers");
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                string p = "renderers[" + i + "]";
                var o = list[i];
                if (o.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var path = o.Get("path");
                int at = -1;
                if (path != null && path.Kind == JKind.String)
                    for (int k = 0; k < s.Objects.Count; k++) if (s.Objects[k].Path == path.String) { at = k; break; }
                if (at < 0) throw new Fail(p + ".path", "must be the path of an object");
                if (!FileName(o.Get("file"), ItemSheet.MeshSuffix)) throw new Fail(p + ".file", "must be a file name that ends with " + ItemSheet.MeshSuffix);
                string file = o.Get("file").String;
                if (!files.Add(file)) throw new Fail(p + ".file", "appears twice");
                var r = new ItemSheetRenderer { Path = path.String, Object = at, File = file };
                r.Mesh = TextOrNull(o, "mesh", p + ".mesh");
                r.Skinned = Bool(o, "skinned", p + ".skinned", false);
                r.Enabled = Bool(o, "enabled", p + ".enabled", true);
                r.Vertices = Whole(o, "vertices", p + ".vertices", 1);
                r.Triangles = Whole(o, "triangles", p + ".triangles", 0);
                r.Submeshes = Whole(o, "submeshes", p + ".submeshes", 1);
                var mats = o.Get("materials");
                if (mats == null || mats.Kind != JKind.Array || mats.Items.Count != r.Submeshes) throw new Fail(p + ".materials", "must have one entry per submesh");
                foreach (var m in mats.Items)
                {
                    if (m.Kind == JKind.Null) r.Materials.Add(null);
                    else if (m.Kind == JKind.String && m.String.Length > 0) r.Materials.Add(m.String);
                    else throw new Fail(p + ".materials", "must be material names or null");
                }
                for (int k = at; k > 0; k = s.Objects[k].ParentIndex)
                    if (s.Objects[k].Item) { r.Own = false; break; }
                s.Renderers.Add(r);
            }
        }

        static void Materials(JValue top, ItemSheet s)
        {
            var list = List(top, "materials", "materials");
            var names = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < list.Count; i++)
            {
                string p = "materials[" + i + "]";
                var o = list[i];
                if (o.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var m = new ItemSheetMaterial { Name = TextRequired(o, "name", p + ".name") };
                if (!names.Add(m.Name)) throw new Fail(p + ".name", "appears twice");
                m.Shader = TextOrNull(o, "shader", p + ".shader");
                m.Texture = TextOrNull(o, "texture", p + ".texture");
                var size = o.Get("size");
                if (!Missing(size) || m.Texture != null)
                {
                    bool ok = Nums(size, 2) && size.Items[0].IsInteger && size.Items[1].IsInteger && size.Items[0].Number >= 1 && size.Items[1].Number >= 1;
                    if (!ok) throw new Fail(p + ".size", "must be 2 whole numbers, 1 or more");
                    m.Size = new[] { (int)size.Items[0].Number, (int)size.Items[1].Number };
                }
                var bm = o.Get("baseMap");
                if (!Missing(bm))
                {
                    if (!FileName(bm, ItemSheet.PictureSuffix)) throw new Fail(p + ".baseMap", "must be a file name that ends with " + ItemSheet.PictureSuffix + ", or null");
                    m.BaseMap = bm.String;
                }
                var c = o.Get("color");
                if (!Missing(c))
                {
                    if (!Nums(c, 4)) throw new Fail(p + ".color", "must be 4 numbers or null");
                    m.Color = ToFloats(c);
                }
                s.Materials.Add(m);
            }
        }
    }
}
