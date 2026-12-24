// The hand sheet (docs\HAND_SHEET.md, format tubekit.hand version 1) as plain data, and its readers: hand.json (the
// skeleton, the hand models, the items), <item>.handitem.json (a game item's grab points and shapes), and
// <model>.handmesh (a hand model's skinned meshes, binary). A hand sheet is read from the author's own game by
// `tubekit.py hands`. The data and the readers are Unity-free: the offline tests compile them on .NET with the shared
// JSON reader. HandMeshBuild.Make, the one part that needs Unity, makes a Unity Mesh with bone weights and bind poses
// from one hand of a model. Drawing is elsewhere.
//
// The readers follow python\tubekit_py\handsheet.py rule by rule, in the same order, with the same messages.
// tests\hands\test_handsheet.py runs both on the same vectors. Change a rule in both places, or neither.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;

namespace TubeKit.Unity.Editor
{
    /// <summary>One hand's 26 joints, each relative to its parent joint (the wrist's to the grab point).</summary>
    internal sealed class HandSheetSide
    {
        /// <summary>26 positions [x, y, z] and 26 rotations [x, y, z, w], by joint index (HandJoints).</summary>
        internal float[][] Pos = new float[HandJoints.Count][], Rot = new float[HandJoints.Count][];
    }

    internal sealed class HandSheetJoint
    {
        internal string Name, Game, Parent, Finger;
    }

    internal sealed class HandSheetMaterial
    {
        internal string Name, Shader, Texture;
        /// <summary>[r, g, b, a], or null.</summary>
        internal float[] Color;
        internal double? Metallic, Smoothness, NormalScale;
        /// <summary>PNG files beside the sheet, or null: the color map, the normal map (plain: x, y, z in red, green,
        /// blue), and the packed map as the game has it.</summary>
        internal string BaseMap, NormalMap, PackedMap;
        /// <summary>Where the game's normal map's x and y were read from, or null.</summary>
        internal string NormalFrom;
        /// <summary>What the packed map's red, green, blue, and alpha hold (occlusion, roughness, smoothness, metal, or
        /// null), or null without a packed map.</summary>
        internal string[] PackedChannels;
        /// <summary>The game's multiplier of the packed map's channels [r, g, b, a], or null.</summary>
        internal float[] PackedScale;
        /// <summary>The shader property each value was read from, such as color = _BaseColor.</summary>
        internal readonly List<KeyValuePair<string, string>> Properties = new List<KeyValuePair<string, string>>();
    }

    /// <summary>One hand of a model as hand.json describes it. The numbers are in its .handmesh file.</summary>
    internal sealed class HandSheetHand
    {
        internal string Mesh, Read;
        internal int Vertices, Triangles, Submeshes;
        /// <summary>Per bone of the mesh: its joint's name, or null for a bone that is no joint.</summary>
        internal readonly List<string> Bones = new List<string>();
        internal float[] RootScale;
        /// <summary>26 local scales, or null when every joint's is [1, 1, 1].</summary>
        internal float[][] JointScales;
        internal readonly List<HandSheetMaterial> Materials = new List<HandSheetMaterial>();
    }

    internal sealed class HandSheetModel
    {
        internal string Id, Name, Item, Worn, File;
        internal bool Bare;
        internal HandSheetHand Left, Right;
    }

    internal sealed class HandSheetItemEntry
    {
        internal string Id, ContentId, Name, File;
        internal int GrabPoints, Alternates;
    }

    internal sealed class HandSheet
    {
        internal const string FormatName = "tubekit.hand";
        internal const int ReaderVersion = 1;
        internal const string FileName = "hand.json";

        internal int Version, MinReader;
        internal string TubeKit, Retubed, Game, UnityVersion, Written;
        internal readonly List<HandSheetJoint> Joints = new List<HandSheetJoint>();
        internal HandSheetSide RestLeft, RestRight;
        internal int[] MirrorPos, MirrorRot;
        internal readonly List<HandSheetModel> Models = new List<HandSheetModel>();
        internal readonly List<HandSheetItemEntry> Items = new List<HandSheetItemEntry>();
        internal readonly List<string> Problems = new List<string>();

        internal HandSheetModel Model(string id)
        {
            foreach (var m in Models) if (m.Id == id) return m;
            return null;
        }
    }

    internal sealed class HandItemShape
    {
        internal string Asset;
        internal HandSheetSide Left, Right;
    }

    internal sealed class HandItemBlend
    {
        internal string Id, Hands, Type, InputKey;
        internal bool Enabled = true;
        internal double Value, Influence = 1, Smoothing, HoldPoseInfluence, HoldPoseSmoothing;
        /// <summary>The fingers the blend changes, or null for no mask.</summary>
        internal List<string> Mask;
    }

    internal sealed class HandItemAlternate
    {
        internal HandItemBlend Blend;
        internal bool Subpose;
        internal readonly List<int> Subposes = new List<int>();
        internal HandItemShape Shape;
    }

    internal sealed class HandItemGrabPoint
    {
        internal string Name, Path;
        /// <summary>The place in the item root's frame.</summary>
        internal float[] Pos, Rot, Scale;
        internal bool Active = true, Enabled = true, MainGrip;
        /// <summary>The grab point's own settings as the file has them, or null.</summary>
        internal JValue Settings;
        internal HandItemShape Main;
        internal readonly List<HandItemAlternate> Alternates = new List<HandItemAlternate>();
        /// <summary>A magazine's palming on this grab point, or null.</summary>
        internal HandItemPalm Palm;
        /// <summary>On an attachment, the place from its attach point, or null.</summary>
        internal HandItemPlace Attach;
        /// <summary>False for a sheet written before attach: it cannot say whether the item is an attachment.</summary>
        internal bool AttachKnown;
    }

    /// <summary>A place: a position and a rotation.</summary>
    internal sealed class HandItemPlace
    {
        internal float[] Pos, Rot;
    }

    /// <summary>
    /// Where a magazine's palming puts a second magazine while the hand holds this grab point: the palming component's
    /// place in the root's frame, and its reference and secondary points per hand in that frame. The hand holds the first
    /// magazine, and the second one's component sits at the first one's times secondary times inverse(reference).
    /// </summary>
    internal sealed class HandItemPalm
    {
        internal HandItemPlace Frame, ReferenceLeft, ReferenceRight, SecondaryLeft, SecondaryRight;
    }

    internal sealed class HandItemSheet
    {
        internal const string FormatName = "tubekit.handitem";
        internal const string Suffix = ".handitem.json";

        internal int Version, MinReader;
        internal string Id, ContentId, Name;
        internal string TubeKit, Retubed, Game, UnityVersion, Written;
        internal readonly List<HandItemGrabPoint> GrabPoints = new List<HandItemGrabPoint>();
        internal readonly List<string> Problems = new List<string>();

        internal HandItemGrabPoint GrabPoint(string path)
        {
            foreach (var g in GrabPoints) if (g.Path == path) return g;
            return null;
        }
    }

    /// <summary>One hand of a .handmesh file.</summary>
    internal sealed class HandMeshHand
    {
        internal int Side, Vertices, Bones, Flags;
        /// <summary>Per bone: its joint index, or -1.</summary>
        internal int[] Joints;
        /// <summary>16 per bone, row by row.</summary>
        internal float[] BindPoses;
        internal float[] Positions;
        /// <summary>3 and 2 per vertex, or null.</summary>
        internal float[] Normals, Uvs;
        /// <summary>4 per vertex, into the bones.</summary>
        internal int[] BoneIndices;
        internal float[] Weights;
        internal readonly List<int[]> Submeshes = new List<int[]>();

        internal int Triangles
        {
            get { int n = 0; foreach (var s in Submeshes) n += s.Length / 3; return n; }
        }
    }

    internal sealed class HandMesh
    {
        internal const string Suffix = ".handmesh";
        internal const int ReaderVersion = 1;
        internal int Version;
        internal HandMeshHand Left, Right;
    }

    /// <summary>What a file reads as: the data, or the first mistake ("path: what.") and its path.</summary>
    internal sealed class HandSheetResult<T> where T : class
    {
        internal T Value;
        internal string Error, ErrorPath;
    }

    internal static class HandSheetReader
    {
        sealed class Fail : Exception
        {
            internal readonly string Path;
            internal Fail(string path, string what) : base(path + ": " + what + ".") { Path = path; }
        }

        static readonly string[] Hands = { "both", "left", "right", "none" };
        static readonly string[] Worn = { "left", "right", "both" };
        internal const int MaxVertices = 1000000, MaxBones = 256, MaxSubmeshes = 64;
        internal const int FlagNormals = 1, FlagUvs = 2;

        // ------------------------------------------------------------------------------------------------ reading
        internal static HandSheetResult<HandSheet> Read(string text) => Json(text, CheckSheet);
        internal static HandSheetResult<HandItemSheet> ReadItem(string text) => Json(text, CheckItem);
        internal static HandSheetResult<HandSheet> ReadFile(string path) => FromFile(path, Read);
        internal static HandSheetResult<HandItemSheet> ReadItemFile(string path) => FromFile(path, ReadItem);

        internal static HandSheetResult<HandMesh> ReadMesh(byte[] data)
        {
            try { return new HandSheetResult<HandMesh> { Value = CheckMesh(data ?? new byte[0]) }; }
            catch (Fail f) { return new HandSheetResult<HandMesh> { Error = f.Message, ErrorPath = f.Path }; }
        }

        internal static HandSheetResult<HandMesh> ReadMeshFile(string path)
        {
            byte[] data;
            try { data = File.ReadAllBytes(path); }
            catch (Exception e) { return new HandSheetResult<HandMesh> { Error = "file: cannot be read (" + e.Message + ").", ErrorPath = "file" }; }
            return ReadMesh(data);
        }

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
            try { text = File.ReadAllText(path, new System.Text.UTF8Encoding(false, true)); }
            catch (System.Text.DecoderFallbackException) { return new HandSheetResult<T> { Error = "not valid JSON: the file is not UTF-8.", ErrorPath = "json" }; }
            catch (Exception e) { return new HandSheetResult<T> { Error = "file: cannot be read (" + e.Message + ").", ErrorPath = "file" }; }
            return read(text);
        }

        /// <summary>Null when models[index] of the sheet matches its mesh file, else the mistake; errorPath is its path.</summary>
        internal static string CheckModel(HandSheet sheet, int index, HandMesh mesh, out string errorPath)
        {
            errorPath = null;
            var m = sheet.Models[index];
            for (int k = 0; k < 2; k++)
            {
                var h = k == 0 ? m.Left : m.Right;
                if (h == null) continue;
                string key = k == 0 ? "left" : "right";
                string p = "models[" + index + "]." + key;
                var f = k == 0 ? mesh.Left : mesh.Right;
                if (f == null) return Mismatch(p, "its file has no " + key + " hand", out errorPath);
                if (h.Vertices != f.Vertices) return Mismatch(p + ".vertices", "does not match its file", out errorPath);
                if (h.Triangles != f.Triangles) return Mismatch(p + ".triangles", "does not match its file", out errorPath);
                if (h.Submeshes != f.Submeshes.Count) return Mismatch(p + ".submeshes", "does not match its file", out errorPath);
                bool same = h.Bones.Count == f.Joints.Length;
                for (int b = 0; same && b < h.Bones.Count; b++)
                    same = (h.Bones[b] == null ? -1 : HandJoints.IndexOf(h.Bones[b])) == f.Joints[b];
                if (!same) return Mismatch(p + ".bones", "does not match its file", out errorPath);
            }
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

        static bool Unit(JValue v)
        {
            if (!Nums(v, 4)) return false;
            double s = 0;
            foreach (var x in v.Items) s += x.Number * x.Number;
            return Math.Abs(Math.Sqrt(s) - 1.0) <= 0.01;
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
            if (!Unit(v)) throw new Fail(path, "must be 4 numbers of length 1");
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

        static double? NumOrNull(JValue o, string key, string path)
        {
            var v = o.Get(key);
            if (Missing(v)) return null;
            if (v.Kind != JKind.Number) throw new Fail(path, "must be a number or null");
            return v.Number;
        }

        static double Num(JValue o, string key, string path, double dflt)
        {
            var v = o.Get(key);
            if (Missing(v)) return dflt;
            if (v.Kind != JKind.Number) throw new Fail(path, "must be a number");
            return v.Number;
        }

        static int Whole(JValue o, string key, string path, int least, int? dflt = null)
        {
            var v = o.Get(key);
            if (Missing(v) && dflt != null) return dflt.Value;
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

        static HandSheetSide Side(JValue v, string path, bool required)
        {
            if (Missing(v) && !required) return null;
            if (v == null || v.Kind != JKind.Object) throw new Fail(path, required ? "must be an object" : "must be an object or null");
            var pos = v.Get("pos");
            var rot = v.Get("rot");
            bool ok = pos != null && pos.Kind == JKind.Array && pos.Items.Count == HandJoints.Count;
            for (int i = 0; ok && i < HandJoints.Count; i++) ok = Nums(pos.Items[i], 3);
            if (!ok) throw new Fail(path + ".pos", "must be 26 lists of 3 numbers");
            ok = rot != null && rot.Kind == JKind.Array && rot.Items.Count == HandJoints.Count;
            for (int i = 0; ok && i < HandJoints.Count; i++) ok = Unit(rot.Items[i]);
            if (!ok) throw new Fail(path + ".rot", "must be 26 lists of 4 numbers of length 1");
            var s = new HandSheetSide();
            for (int i = 0; i < HandJoints.Count; i++)
            {
                s.Pos[i] = ToFloats(pos.Items[i]);
                s.Rot[i] = ToFloats(rot.Items[i]);
            }
            return s;
        }

        static void Head(JValue top, string format, string what, string label, out int version, out int minReader)
        {
            if (top == null || top.Kind != JKind.Object) throw new Fail("top", "the " + what + " must be a JSON object");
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
            if (m > HandSheet.ReaderVersion) throw new Fail("minReader", "this " + what + " needs a newer TubeKit (" + label + " format " + (long)m + ")");
            version = (int)ver.Number;
            minReader = (int)m;
        }

        // ------------------------------------------------------------------------------------------------ hand.json
        static HandSheet CheckSheet(JValue top)
        {
            var s = new HandSheet();
            Head(top, HandSheet.FormatName, "sheet", "hand sheet", out s.Version, out s.MinReader);
            var c = top.Get("complete");
            if (c == null || c.Kind != JKind.Bool || !c.Bool) throw new Fail("complete", "must be true: the run that wrote the sheet did not finish");
            s.TubeKit = TextOrNull(top, "tubekit", "tubekit");
            s.Retubed = TextOrNull(top, "retubed", "retubed");
            s.Game = TextOrNull(top, "game", "game");
            s.UnityVersion = TextOrNull(top, "unity", "unity");
            s.Written = TextOrNull(top, "written", "written");
            Skeleton(top, s);
            Models(top, s);
            Items(top, s);
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        static void Skeleton(JValue top, HandSheet s)
        {
            var sk = top.Get("skeleton");
            if (sk == null || sk.Kind != JKind.Object) throw new Fail("skeleton", "must be an object");
            var joints = sk.Get("joints");
            if (joints == null || joints.Kind != JKind.Array || joints.Items.Count != HandJoints.Count) throw new Fail("skeleton.joints", "must be a list of 26 joints");
            for (int i = 0; i < HandJoints.Count; i++)
            {
                string p = "skeleton.joints[" + i + "]";
                var j = joints.Items[i];
                if (j.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var name = j.Get("name");
                if (name == null || name.Kind != JKind.String || name.String != HandJoints.Names[i]) throw new Fail(p + ".name", "must be \"" + HandJoints.Names[i] + "\"");
                string parent = HandJoints.NameOf(HandJoints.Parents[i]);
                var pv = j.Get("parent");
                bool parentOk = parent == null ? Missing(pv) : pv != null && pv.Kind == JKind.String && pv.String == parent;
                if (!parentOk) throw new Fail(p + ".parent", parent != null ? "must be \"" + parent + "\"" : "must be null");
                string finger = HandJoints.FingerOf(i);
                var fv = j.Get("finger");
                if (fv == null || fv.Kind != JKind.String || fv.String != finger) throw new Fail(p + ".finger", "must be \"" + finger + "\"");
                s.Joints.Add(new HandSheetJoint { Name = HandJoints.Names[i], Game = TextOrNull(j, "game", p + ".game"), Parent = parent, Finger = finger });
            }
            var rest = sk.Get("rest");
            if (rest == null || rest.Kind != JKind.Object) throw new Fail("skeleton.rest", "must be an object");
            s.RestLeft = Side(rest.Get("left"), "skeleton.rest.left", true);
            s.RestRight = Side(rest.Get("right"), "skeleton.rest.right", true);
            var mirror = sk.Get("mirror");
            if (mirror == null || mirror.Kind != JKind.Object) throw new Fail("skeleton.mirror", "must be an object");
            s.MirrorPos = Signs(mirror.Get("pos"), 3, "skeleton.mirror.pos");
            s.MirrorRot = Signs(mirror.Get("rot"), 4, "skeleton.mirror.rot");
        }

        static int[] Signs(JValue v, int n, string path)
        {
            bool ok = Nums(v, n);
            for (int i = 0; ok && i < n; i++) ok = v.Items[i].Number == 1 || v.Items[i].Number == -1;
            if (!ok) throw new Fail(path, "must be " + n + " numbers, each 1 or -1");
            var a = new int[n];
            for (int i = 0; i < n; i++) a[i] = (int)v.Items[i].Number;
            return a;
        }

        static HandSheetMaterial Material(JValue m, string path)
        {
            if (m.Kind != JKind.Object) throw new Fail(path, "must be an object");
            var o = new HandSheetMaterial { Name = TextOrNull(m, "name", path + ".name"), Shader = TextOrNull(m, "shader", path + ".shader") };
            var color = m.Get("color");
            if (!Missing(color) && !Nums(color, 4)) throw new Fail(path + ".color", "must be 4 numbers or null");
            o.Color = Missing(color) ? null : ToFloats(color);
            o.Metallic = NumOrNull(m, "metallic", path + ".metallic");
            o.Smoothness = NumOrNull(m, "smoothness", path + ".smoothness");
            o.Texture = TextOrNull(m, "texture", path + ".texture");
            o.BaseMap = TextureFile(m, "baseMap", path);
            o.NormalMap = TextureFile(m, "normalMap", path);
            o.NormalScale = NumOrNull(m, "normalScale", path + ".normalScale");
            o.NormalFrom = TextOrNull(m, "normalFrom", path + ".normalFrom");
            o.PackedMap = TextureFile(m, "packedMap", path);
            var ch = m.Get("packedChannels");
            if (!Missing(ch))
            {
                bool ok = ch.Kind == JKind.Array && ch.Items.Count == 4;
                for (int i = 0; ok && i < 4; i++)
                    ok = ch.Items[i].Kind == JKind.Null || (ch.Items[i].Kind == JKind.String && Array.IndexOf(Channels, ch.Items[i].String) >= 0);
                if (!ok) throw new Fail(path + ".packedChannels", "must be 4 of occlusion, roughness, smoothness, metal, or null, or null");
                o.PackedChannels = new string[4];
                for (int i = 0; i < 4; i++) o.PackedChannels[i] = ch.Items[i].Kind == JKind.Null ? null : ch.Items[i].String;
            }
            var ps = m.Get("packedScale");
            if (!Missing(ps) && !Nums(ps, 4)) throw new Fail(path + ".packedScale", "must be 4 numbers or null");
            o.PackedScale = Missing(ps) ? null : ToFloats(ps);
            var props = m.Get("properties");
            if (!Missing(props))
            {
                bool ok = props.Kind == JKind.Object;
                if (ok) foreach (var kv in props.Fields) if (kv.Value.Kind != JKind.String) { ok = false; break; }
                if (!ok) throw new Fail(path + ".properties", "must be an object of text or null");
                foreach (var kv in props.Fields) o.Properties.Add(new KeyValuePair<string, string>(kv.Key, kv.Value.String));
            }
            return o;
        }

        static readonly string[] Channels = { "occlusion", "roughness", "smoothness", "metal" };
        internal const string TextureSuffix = ".hand.png";

        static string TextureFile(JValue m, string key, string path)
        {
            var v = m.Get(key);
            if (Missing(v)) return null;
            if (!FileName(v, TextureSuffix)) throw new Fail(path + "." + key, "must be a file name that ends with " + TextureSuffix + ", or null");
            return v.String;
        }

        static HandSheetHand Hand(JValue h, string path)
        {
            if (Missing(h)) return null;
            if (h.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var o = new HandSheetHand { Mesh = TextOrNull(h, "mesh", path + ".mesh") };
            o.Vertices = Whole(h, "vertices", path + ".vertices", 1);
            o.Triangles = Whole(h, "triangles", path + ".triangles", 0);
            o.Submeshes = Whole(h, "submeshes", path + ".submeshes", 1);
            var bones = h.Get("bones");
            bool ok = bones != null && bones.Kind == JKind.Array && bones.Items.Count > 0;
            var seen = new HashSet<string>();
            for (int i = 0; ok && i < bones.Items.Count; i++)
            {
                var b = bones.Items[i];
                if (b.Kind == JKind.Null) continue;
                ok = b.Kind == JKind.String && Array.IndexOf(HandJoints.Names, b.String) >= 0 && seen.Add(b.String);
            }
            if (!ok) throw new Fail(path + ".bones", "must be a list of joint names or nulls, each joint once");
            foreach (var b in bones.Items) o.Bones.Add(b.Kind == JKind.Null ? null : b.String);
            o.RootScale = Vec(h, "rootScale", path + ".rootScale", 3, new float[] { 1, 1, 1 });
            var js = h.Get("jointScales");
            if (!Missing(js))
            {
                ok = js.Kind == JKind.Array && js.Items.Count == HandJoints.Count;
                for (int i = 0; ok && i < HandJoints.Count; i++) ok = Nums(js.Items[i], 3);
                if (!ok) throw new Fail(path + ".jointScales", "must be 26 lists of 3 numbers or null");
                o.JointScales = new float[HandJoints.Count][];
                for (int i = 0; i < HandJoints.Count; i++) o.JointScales[i] = ToFloats(js.Items[i]);
            }
            var mats = List(h, "materials", path + ".materials");
            for (int j = 0; j < mats.Count; j++) o.Materials.Add(Material(mats[j], path + ".materials[" + j + "]"));
            o.Read = TextOrNull(h, "read", path + ".read");
            return o;
        }

        static void Models(JValue top, HandSheet s)
        {
            var ids = new HashSet<string>();
            var list = List(top, "models", "models");
            for (int i = 0; i < list.Count; i++)
            {
                string p = "models[" + i + "]";
                var m = list[i];
                if (m.Kind != JKind.Object) throw new Fail(p, "must be an object");
                string id = TextRequired(m, "id", p + ".id");
                if (!ids.Add(id)) throw new Fail(p + ".id", "appears twice");
                var o = new HandSheetModel { Id = id, Name = TextOrNull(m, "name", p + ".name"), Item = TextOrNull(m, "item", p + ".item"), Bare = Bool(m, "bare", p + ".bare", false) };
                var worn = m.Get("worn");
                if (!Missing(worn) && (worn.Kind != JKind.String || Array.IndexOf(Worn, worn.String) < 0)) throw new Fail(p + ".worn", "must be left, right, both, or null");
                o.Worn = Missing(worn) ? null : worn.String;
                var file = m.Get("file");
                if (!FileName(file, HandMesh.Suffix)) throw new Fail(p + ".file", "must be a file name that ends with " + HandMesh.Suffix);
                o.File = file.String;
                o.Left = Hand(m.Get("left"), p + ".left");
                o.Right = Hand(m.Get("right"), p + ".right");
                if (o.Left == null && o.Right == null) throw new Fail(p, "must have a left or a right hand");
                s.Models.Add(o);
            }
        }

        static void Items(JValue top, HandSheet s)
        {
            var ids = new HashSet<string>();
            var list = List(top, "items", "items");
            for (int i = 0; i < list.Count; i++)
            {
                string p = "items[" + i + "]";
                var it = list[i];
                if (it.Kind != JKind.Object) throw new Fail(p, "must be an object");
                string id = TextRequired(it, "id", p + ".id");
                if (!ids.Add(id)) throw new Fail(p + ".id", "appears twice");
                var o = new HandSheetItemEntry { Id = id, ContentId = TextOrNull(it, "contentId", p + ".contentId"), Name = TextOrNull(it, "name", p + ".name") ?? "" };
                var file = it.Get("file");
                if (!FileName(file, HandItemSheet.Suffix)) throw new Fail(p + ".file", "must be a file name that ends with " + HandItemSheet.Suffix);
                o.File = file.String;
                o.GrabPoints = Whole(it, "grabPoints", p + ".grabPoints", 0, 0);
                o.Alternates = Whole(it, "alternates", p + ".alternates", 0, 0);
                s.Items.Add(o);
            }
        }

        // ------------------------------------------------------------------------------------------------ .handitem.json
        static HandItemSheet CheckItem(JValue top)
        {
            var s = new HandItemSheet();
            Head(top, HandItemSheet.FormatName, "file", "hand item", out s.Version, out s.MinReader);
            s.Id = TextRequired(top, "id", "id");
            s.ContentId = TextRequired(top, "contentId", "contentId");
            var name = top.Get("name");
            if (!Missing(name) && name.Kind != JKind.String) throw new Fail("name", "must be text");
            s.Name = Missing(name) ? "" : name.String;
            s.TubeKit = TextOrNull(top, "tubekit", "tubekit");
            s.Retubed = TextOrNull(top, "retubed", "retubed");
            s.Game = TextOrNull(top, "game", "game");
            s.UnityVersion = TextOrNull(top, "unity", "unity");
            s.Written = TextOrNull(top, "written", "written");
            GrabPoints(top, s);
            Texts(top, "problems", "problems", s.Problems);
            return s;
        }

        static void GrabPoints(JValue top, HandItemSheet s)
        {
            var paths = new HashSet<string>();
            var list = List(top, "grabPoints", "grabPoints");
            for (int i = 0; i < list.Count; i++)
            {
                string p = "grabPoints[" + i + "]";
                var g = list[i];
                if (g.Kind != JKind.Object) throw new Fail(p, "must be an object");
                var name = g.Get("name");
                if (name == null || name.Kind != JKind.String) throw new Fail(p + ".name", "must be text");
                var path = g.Get("path");
                if (path == null || path.Kind != JKind.String) throw new Fail(p + ".path", "must be text");
                if (!paths.Add(path.String)) throw new Fail(p + ".path", "appears twice");
                var o = new HandItemGrabPoint
                {
                    Name = name.String, Path = path.String,
                    Pos = Vec(g, "pos", p + ".pos", 3, new float[] { 0, 0, 0 }),
                    Rot = Rot(g, "rot", p + ".rot"),
                    Scale = Vec(g, "scale", p + ".scale", 3, new float[] { 1, 1, 1 }),
                    Active = Bool(g, "active", p + ".active", true),
                    Enabled = Bool(g, "enabled", p + ".enabled", true),
                    MainGrip = Bool(g, "mainGrip", p + ".mainGrip", false),
                };
                var settings = g.Get("settings");
                if (!Missing(settings) && settings.Kind != JKind.Object) throw new Fail(p + ".settings", "must be an object or null");
                o.Settings = Missing(settings) ? null : settings;
                o.Main = Shape(g.Get("main"), p + ".main");
                var alts = List(g, "alternates", p + ".alternates");
                for (int j = 0; j < alts.Count; j++)
                {
                    string pa = p + ".alternates[" + j + "]";
                    var a = alts[j];
                    if (a.Kind != JKind.Object) throw new Fail(pa, "must be an object");
                    var alt = new HandItemAlternate { Blend = Blend(a.Get("blend"), pa + ".blend"), Subpose = Bool(a, "subpose", pa + ".subpose", false) };
                    var subs = a.Get("subposes");
                    if (!Missing(subs))
                    {
                        bool ok = subs.Kind == JKind.Array;
                        if (ok)
                            foreach (var k in subs.Items)
                                if (!IsWhole(k) || k.Number < 0 || k.Number >= alts.Count || k.Number == j) { ok = false; break; }
                        if (!ok) throw new Fail(pa + ".subposes", "must be a list of the indices of other alternates");
                        foreach (var k in subs.Items) alt.Subposes.Add((int)k.Number);
                    }
                    alt.Shape = Shape(a.Get("shape"), pa + ".shape");
                    o.Alternates.Add(alt);
                }
                o.Palm = Palm(g.Get("palm"), p + ".palm");
                var at = g.Get("attach");
                o.AttachKnown = at != null;
                if (at != null && at.Kind != JKind.Null) o.Attach = Place(at, p + ".attach");
                s.GrabPoints.Add(o);
            }
        }

        static HandItemPlace Place(JValue v, string path)
        {
            if (v == null || v.Kind != JKind.Object) throw new Fail(path, "must be an object");
            if (!Nums(v.Get("pos"), 3)) throw new Fail(path + ".pos", "must be 3 numbers");
            if (!Unit(v.Get("rot"))) throw new Fail(path + ".rot", "must be 4 numbers of length 1");
            return new HandItemPlace { Pos = ToFloats(v.Get("pos")), Rot = ToFloats(v.Get("rot")) };
        }

        static HandItemPalm Palm(JValue v, string path)
        {
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var o = new HandItemPalm { Frame = Place(v.Get("frame"), path + ".frame") };
            var r = v.Get("reference");
            if (r == null || r.Kind != JKind.Object) throw new Fail(path + ".reference", "must be an object");
            o.ReferenceLeft = Place(r.Get("left"), path + ".reference.left");
            o.ReferenceRight = Place(r.Get("right"), path + ".reference.right");
            var sp = v.Get("secondary");
            if (sp == null || sp.Kind != JKind.Object) throw new Fail(path + ".secondary", "must be an object");
            o.SecondaryLeft = Place(sp.Get("left"), path + ".secondary.left");
            o.SecondaryRight = Place(sp.Get("right"), path + ".secondary.right");
            return o;
        }

        static HandItemShape Shape(JValue v, string path)
        {
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var o = new HandItemShape { Asset = TextOrNull(v, "asset", path + ".asset") };
            o.Left = Side(v.Get("left"), path + ".left", false);
            o.Right = Side(v.Get("right"), path + ".right", false);
            return o;
        }

        static HandItemBlend Blend(JValue v, string path)
        {
            if (Missing(v)) return null;
            if (v.Kind != JKind.Object) throw new Fail(path, "must be an object or null");
            var id = v.Get("id");
            if (id == null || id.Kind != JKind.String) throw new Fail(path + ".id", "must be text");
            var o = new HandItemBlend { Id = id.String, Enabled = Bool(v, "enabled", path + ".enabled", true) };
            var hands = v.Get("hands");
            string hv = Missing(hands) ? "both" : hands.Kind == JKind.String ? hands.String : null;
            if (hv == null || Array.IndexOf(Hands, hv) < 0) throw new Fail(path + ".hands", "must be both, left, right, or none");
            o.Hands = hv;
            o.Type = TextOrNull(v, "type", path + ".type");
            o.InputKey = TextOrNull(v, "inputKey", path + ".inputKey");
            o.Value = Num(v, "value", path + ".value", 0);
            o.Influence = Num(v, "influence", path + ".influence", 1);
            o.Smoothing = Num(v, "smoothing", path + ".smoothing", 0);
            o.HoldPoseInfluence = Num(v, "holdPoseInfluence", path + ".holdPoseInfluence", 0);
            o.HoldPoseSmoothing = Num(v, "holdPoseSmoothing", path + ".holdPoseSmoothing", 0);
            var mask = v.Get("mask");
            if (!Missing(mask))
            {
                bool ok = mask.Kind == JKind.Array;
                var seen = new HashSet<string>();
                if (ok)
                    foreach (var x in mask.Items)
                        if (x.Kind != JKind.String || Array.IndexOf(HandJoints.FingerNames, x.String) < 0 || !seen.Add(x.String)) { ok = false; break; }
                if (!ok) throw new Fail(path + ".mask", "must be a list of finger names, each once, or null");
                o.Mask = new List<string>();
                foreach (var x in mask.Items) o.Mask.Add(x.String);
            }
            return o;
        }

        // ------------------------------------------------------------------------------------------------ .handmesh
        sealed class Cursor
        {
            readonly byte[] d;
            internal int At;
            internal Cursor(byte[] data) { d = data; }

            void Need(long bytes, string path)
            {
                if (bytes < 0 || At + bytes > d.Length) throw new Fail(path, "the file ends early");
            }

            internal uint[] U32(int n, string path)
            {
                Need(4L * n, path);
                var a = new uint[n];
                for (int i = 0; i < n; i++) { a[i] = BitConverter.ToUInt32(d, At); At += 4; }
                return a;
            }

            internal int[] I32(int n, string path)
            {
                Need(4L * n, path);
                var a = new int[n];
                for (int i = 0; i < n; i++) { a[i] = BitConverter.ToInt32(d, At); At += 4; }
                return a;
            }

            internal int[] U16(int n, string path)
            {
                Need(2L * n, path);
                var a = new int[n];
                for (int i = 0; i < n; i++) { a[i] = BitConverter.ToUInt16(d, At); At += 2; }
                return a;
            }

            internal float[] F32(int n, string path)
            {
                Need(4L * n, path);
                var a = new float[n];
                for (int i = 0; i < n; i++) { a[i] = BitConverter.ToSingle(d, At); At += 4; }
                return a;
            }
        }

        static bool Finite(float[] a)
        {
            foreach (float f in a) if (float.IsNaN(f) || float.IsInfinity(f)) return false;
            return true;
        }

        static HandMesh CheckMesh(byte[] data)
        {
            if (data.Length < 12) throw new Fail("header", "the file is too short");
            if (data[0] != 'T' || data[1] != 'K' || data[2] != 'H' || data[3] != 'M') throw new Fail("header", "not a hand mesh file");
            var c = new Cursor(data) { At = 4 };
            var head = c.U32(2, "header");
            if (head[0] < 1) throw new Fail("header", "the version must be 1 or more");
            if (head[0] > HandMesh.ReaderVersion) throw new Fail("header", "this file needs a newer TubeKit (hand mesh format " + head[0] + ")");
            if (head[1] != 1 && head[1] != 2) throw new Fail("header", "must hold 1 or 2 hands");
            var mesh = new HandMesh { Version = (int)head[0] };
            for (int h = 0; h < head[1]; h++)
            {
                string p = "hands[" + h + "]";
                var f = c.U32(5, p);
                if (f[0] != 0 && f[0] != 1) throw new Fail(p + ".side", "must be 0 for the left hand or 1 for the right");
                if ((f[0] == 0 ? mesh.Left : mesh.Right) != null) throw new Fail(p + ".side", "the same hand twice");
                if (f[1] < 1 || f[1] > MaxVertices) throw new Fail(p + ".vertices", "must be from 1 to " + MaxVertices);
                if (f[2] < 1 || f[2] > MaxBones) throw new Fail(p + ".bones", "must be from 1 to " + MaxBones);
                if (f[3] < 1 || f[3] > MaxSubmeshes) throw new Fail(p + ".submeshes", "must be from 1 to " + MaxSubmeshes);
                if ((f[4] & ~(uint)(FlagNormals | FlagUvs)) != 0) throw new Fail(p + ".flags", "has bits this reader does not know");
                int nv = (int)f[1], nb = (int)f[2], ns = (int)f[3];
                var o = new HandMeshHand { Side = (int)f[0], Vertices = nv, Bones = nb, Flags = (int)f[4] };
                o.Joints = c.I32(nb, p + ".joints");
                var seen = new HashSet<int>();
                foreach (int j in o.Joints)
                    if (j < -1 || j > 25 || (j >= 0 && !seen.Add(j))) throw new Fail(p + ".joints", "must be joint indices from 0 to 25, or -1, each joint once");
                o.BindPoses = c.F32(nb * 16, p + ".bindPoses");
                if (!Finite(o.BindPoses)) throw new Fail(p + ".bindPoses", "must be finite numbers");
                o.Positions = c.F32(nv * 3, p + ".positions");
                if (!Finite(o.Positions)) throw new Fail(p + ".positions", "must be finite numbers");
                if ((o.Flags & FlagNormals) != 0)
                {
                    o.Normals = c.F32(nv * 3, p + ".normals");
                    if (!Finite(o.Normals)) throw new Fail(p + ".normals", "must be finite numbers");
                }
                if ((o.Flags & FlagUvs) != 0)
                {
                    o.Uvs = c.F32(nv * 2, p + ".uvs");
                    if (!Finite(o.Uvs)) throw new Fail(p + ".uvs", "must be finite numbers");
                }
                o.BoneIndices = c.U16(nv * 4, p + ".boneIndices");
                foreach (int b in o.BoneIndices) if (b >= nb) throw new Fail(p + ".boneIndices", "must be below the bone count");
                o.Weights = c.F32(nv * 4, p + ".weights");
                foreach (float w in o.Weights)
                    if (float.IsNaN(w) || float.IsInfinity(w) || w < -1e-4 || w > 1 + 1e-4) throw new Fail(p + ".weights", "must be numbers from 0 to 1");
                for (int s = 0; s < ns; s++)
                {
                    string ps = p + ".submeshes[" + s + "]";
                    uint n = c.U32(1, ps)[0];
                    if (n % 3 != 0) throw new Fail(ps, "the index count must be a multiple of 3");
                    if (n > (uint)(data.Length - c.At) / 4) throw new Fail(ps, "the file ends early");
                    var idx = c.I32((int)n, ps);
                    foreach (int i in idx) if (i < 0 || i >= nv) throw new Fail(ps, "an index is not below the vertex count");
                    o.Submeshes.Add(idx);
                }
                if (o.Side == 0) mesh.Left = o; else mesh.Right = o;
            }
            if (c.At != data.Length) throw new Fail("file", "there are bytes after the last hand");
            return mesh;
        }

        // ------------------------------------------------------------------------------------------------ mirroring
        /// <summary>A joint's place on the other hand, by the game's mirror rule (HandJoints.MirrorPosition and MirrorRotation).</summary>
        internal static void MirrorPlace(float[] pos, float[] rot, out float[] mpos, out float[] mrot)
        {
            mpos = new float[3];
            mrot = new float[4];
            for (int i = 0; i < 3; i++) mpos[i] = pos[i] * HandJoints.MirrorPosition[i];
            for (int i = 0; i < 4; i++) mrot[i] = rot[i] * HandJoints.MirrorRotation[i];
        }

        /// <summary>A whole hand filled from the other by the mirror rule.</summary>
        internal static HandSheetSide Mirror(HandSheetSide from)
        {
            if (from == null) return null;
            var s = new HandSheetSide();
            for (int i = 0; i < HandJoints.Count; i++) MirrorPlace(from.Pos[i], from.Rot[i], out s.Pos[i], out s.Rot[i]);
            return s;
        }
    }

#if UNITY_5_3_OR_NEWER
    internal static class HandMeshBuild
    {
        /// <summary>
        /// A Unity Mesh from one hand of a .handmesh file: vertices, normals (computed when the file has none), UV 0,
        /// each submesh's triangles, 4 bone weights per vertex, and the bind poses, in the file's bone order. Draw it
        /// with a SkinnedMeshRenderer whose bones are the joints named by HandSheetHand.Bones, in that order.
        /// </summary>
        internal static UnityEngine.Mesh Make(HandMeshHand h, string name)
        {
            if (h == null) return null;
            int n = h.Vertices;
            var m = new UnityEngine.Mesh { name = name ?? "Hand" };
            if (n > 65535) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var v = new UnityEngine.Vector3[n];
            for (int i = 0; i < n; i++) v[i] = new UnityEngine.Vector3(h.Positions[i * 3], h.Positions[i * 3 + 1], h.Positions[i * 3 + 2]);
            m.vertices = v;
            if (h.Normals != null)
            {
                var nm = new UnityEngine.Vector3[n];
                for (int i = 0; i < n; i++) nm[i] = new UnityEngine.Vector3(h.Normals[i * 3], h.Normals[i * 3 + 1], h.Normals[i * 3 + 2]);
                m.normals = nm;
            }
            if (h.Uvs != null)
            {
                var uv = new UnityEngine.Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = new UnityEngine.Vector2(h.Uvs[i * 2], h.Uvs[i * 2 + 1]);
                m.uv = uv;
            }
            m.subMeshCount = h.Submeshes.Count;
            for (int s = 0; s < h.Submeshes.Count; s++) m.SetTriangles(h.Submeshes[s], s, false);
            var bw = new UnityEngine.BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                int k = i * 4;
                bw[i] = new UnityEngine.BoneWeight
                {
                    boneIndex0 = h.BoneIndices[k], weight0 = h.Weights[k],
                    boneIndex1 = h.BoneIndices[k + 1], weight1 = h.Weights[k + 1],
                    boneIndex2 = h.BoneIndices[k + 2], weight2 = h.Weights[k + 2],
                    boneIndex3 = h.BoneIndices[k + 3], weight3 = h.Weights[k + 3],
                };
            }
            m.boneWeights = bw;
            var bind = new UnityEngine.Matrix4x4[h.Bones];
            for (int b = 0; b < h.Bones; b++)
            {
                var x = new UnityEngine.Matrix4x4();
                for (int r = 0; r < 4; r++)
                    for (int c = 0; c < 4; c++) x[r, c] = h.BindPoses[b * 16 + r * 4 + c];
                bind[b] = x;
            }
            m.bindposes = bind;
            if (h.Normals == null) m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A material on URP Lit (Standard when URP Lit is not found) from a model's material entry, its maps loaded from
        /// the sheet's folder: the color and the color map, the normal map with its scale, and from the packed map a
        /// metallic map (metal in red, smoothness in alpha) that is also the occlusion map (occlusion in green). Without a
        /// packed map, the entry's metallic and smoothness, else 0 and 0.5. A map that is missing is left out. The
        /// caller owns the material and its textures (Material.GetTexture finds them) and destroys them when done.
        /// </summary>
        internal static UnityEngine.Material MakeMaterial(HandSheetMaterial m, string folder)
        {
            if (m == null) return null;
            var shader = UnityEngine.Shader.Find("Universal Render Pipeline/Lit") ?? UnityEngine.Shader.Find("Standard");
            if (shader == null) return null;
            var mat = new UnityEngine.Material(shader) { name = m.Name ?? "Hand" };
            var c = m.Color != null ? new UnityEngine.Color(m.Color[0], m.Color[1], m.Color[2], m.Color[3]) : UnityEngine.Color.white;
            mat.SetColor("_BaseColor", c);
            mat.SetColor("_Color", c);
            var baseMap = LoadTexture(folder, m.BaseMap, false);
            if (baseMap != null)
            {
                mat.SetTexture("_BaseMap", baseMap);
                mat.SetTexture("_MainTex", baseMap);
            }
            var normal = LoadTexture(folder, m.NormalMap, true);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", (float)(m.NormalScale ?? 1.0));
                mat.EnableKeyword("_NORMALMAP");
            }
            var packed = m.PackedChannels != null ? LoadTexture(folder, m.PackedMap, true) : null;
            if (packed != null)
            {
                var px = packed.GetPixels32();
                int metal = Array.IndexOf(m.PackedChannels, "metal"), rough = Array.IndexOf(m.PackedChannels, "roughness");
                int smooth = Array.IndexOf(m.PackedChannels, "smoothness"), occ = Array.IndexOf(m.PackedChannels, "occlusion");
                for (int i = 0; i < px.Length; i++)
                {
                    var p = px[i];
                    float mv = Channel(p, metal, m.PackedScale, 0f);
                    float sv = smooth >= 0 ? Channel(p, smooth, m.PackedScale, 0.5f) : 1f - Channel(p, rough, m.PackedScale, 0.5f);
                    float ov = Channel(p, occ, m.PackedScale, 1f);
                    px[i] = new UnityEngine.Color32(Byte(mv), Byte(ov), 0, Byte(sv));
                }
                packed.SetPixels32(px);
                packed.Apply(true);
                packed.name = (m.Name ?? "Hand") + " metallic";
                mat.SetTexture("_MetallicGlossMap", packed);
                mat.SetTexture("_OcclusionMap", packed);
                mat.SetFloat("_Metallic", 1f);
                mat.SetFloat("_Smoothness", 1f);
                mat.SetFloat("_GlossMapScale", 1f);
                mat.SetFloat("_OcclusionStrength", 1f);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
            else
            {
                mat.SetFloat("_Metallic", (float)(m.Metallic ?? 0.0));
                mat.SetFloat("_Smoothness", (float)(m.Smoothness ?? 0.5));
                mat.SetFloat("_Glossiness", (float)(m.Smoothness ?? 0.5));
            }
            return mat;
        }

        static float Channel(UnityEngine.Color32 p, int index, float[] scale, float otherwise)
        {
            if (index < 0) return otherwise;
            float v = (index == 0 ? p.r : index == 1 ? p.g : index == 2 ? p.b : p.a) / 255f;
            if (scale != null) v *= scale[index];
            return UnityEngine.Mathf.Clamp01(v);
        }

        static byte Byte(float v) => (byte)UnityEngine.Mathf.RoundToInt(UnityEngine.Mathf.Clamp01(v) * 255f);

        /// <summary>
        /// A map of the sheet (a .hand.png file in its folder) as a readable texture with mipmaps: sRGB for a color map,
        /// linear for a normal or packed map. Null when the name is null or the file does not load.
        /// </summary>
        internal static UnityEngine.Texture2D LoadTexture(string folder, string file, bool linear)
        {
            if (string.IsNullOrEmpty(file)) return null;
            byte[] bytes;
            try { bytes = File.ReadAllBytes(Path.Combine(folder ?? "", file)); }
            catch (Exception) { return null; }
            var t = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, true, linear) { name = Path.GetFileNameWithoutExtension(file) };
            if (!UnityEngine.ImageConversion.LoadImage(t, bytes, false))
            {
                UnityEngine.Object.DestroyImmediate(t);
                return null;
            }
            return t;
        }
    }
#endif
}
