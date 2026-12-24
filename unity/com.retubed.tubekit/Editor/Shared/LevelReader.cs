// COPY of src\Levels\Backend\LevelReader.cs (TubeKit). Do not edit here: edit the original and run tools\sync_unity_shared.py.
// Reads and checks levels.json, level file format 2 (docs\LEVEL_PACKAGE.md): the sandbox levels of an item package,
// made in the Unity editor or written by any other tool. A format 1 file reads as it always did. Unity-free, with PackageJson.cs and PackageModel.cs: the offline
// test (tests\levels\test_levels.py) compiles it on .NET, and the Python reference validator
// (python\tubekit_py\levelpkg.py) follows the same rules and passes the same vectors (tests\levels\vectors\). Keep the
// two in step: a rule changed here is changed there. TubeKit for Unity runs this reader on what it exported, and the
// game runs it on what it loads, so the three never disagree.
//
// A level names the materials and meshes of items.json beside it, so levels.json is read after items.json. A mistake in
// the top level fails the whole file. A mistake in a level skips only that level. Each message is "<path>: <what>." with
// the path in JSON terms, such as "nodes[1].colliders[0].size".
//
// The level features (LevelFeatureList.cs) read their own fields here too: a level's after the level's own fields and
// before its nodes, a node's after the node's own fields, and their checks of the whole level after the last node, each
// in the features' order. Their parts go into LvlLevel.Parts and LvlNode.Parts. docs\LEVEL_FEATURES.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace TubeKit.Backend
{
    /// <summary>levels.json as plain data after the checks</summary>
    internal sealed class LvlDoc
    {
        internal int Version;
        internal int MinReader = 1;
        internal string Producer = "";
        internal readonly List<LvlLevel> Levels = new List<LvlLevel>();
        /// <summary>in file order: the level's ID (or levels[N]) and the reason</summary>
        internal readonly List<KeyValuePair<string, string>> Skipped = new List<KeyValuePair<string, string>>();
        /// <summary>things a level does without, each "id: path: what"</summary>
        internal readonly List<string> Warnings = new List<string>();
        /// <summary>null when the file was read, else the reason it was not (starts "levels.json: ")</summary>
        internal string Error;
        internal string ErrorPath;

        internal LvlLevel Level(string id) { foreach (var l in Levels) if (l.Id == id) return l; return null; }
    }

    internal sealed class LvlLevel
    {
        internal int Index;
        internal string Id, ContentId, SceneGuid, Name, Picture, Surface;
        internal string Description = "", GridDescription = LevelReader.DefaultGridDescription;
        /// <summary>the picture's file is missing: the panel shows none</summary>
        internal bool PictureMissing;
        internal float[] SpawnPos, SpawnRot;
        /// <summary>null: the VendO stays where the base scene has it</summary>
        internal float[] VendoPos, VendoRot;
        internal float DrawDistance;
        internal bool ReturnToHub = true;
        /// <summary>null: the base scene's sound</summary>
        internal string Tail, Reverb, Ambience;
        /// <summary>null: the base scene's sky. Else the sky's color, 4 numbers</summary>
        internal float[] Sky;
        /// <summary>null: the base scene's ambient light. Else its color, 4 numbers</summary>
        internal float[] Ambient;
        internal float AmbientIntensity = 1f;
        /// <summary>null: the base scene's fog. Else the fog's color, 4 numbers, with FogDensity (0 is none)</summary>
        internal float[] FogColor;
        internal float FogDensity;
        internal readonly List<LvlNode> Nodes = new List<LvlNode>();
        /// <summary>what the level features read of the level, by the part's type</summary>
        internal readonly LvlParts Parts = new LvlParts();
    }

    internal sealed class LvlNode
    {
        internal string Name = "Node";
        /// <summary>the index of an earlier node, or null for the level's root</summary>
        internal int? Parent;
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
        internal int? Mesh;
        internal string Primitive;
        internal readonly List<string> Materials = new List<string>();
        internal bool CastShadows;
        internal readonly List<LvlCollider> Colliders = new List<LvlCollider>();
        /// <summary>the surface of the node's colliders: its own, else the level's, else null for the game's default</summary>
        internal string Surface;
        internal LvlLight Light;
        /// <summary>what the level features read of the node, by the part's type</summary>
        internal readonly LvlParts Parts = new LvlParts();
    }

    internal sealed class LvlCollider
    {
        internal string Shape;
        internal float[] Center = { 0, 0, 0 };
        internal float[] Size;
        internal float Radius, Height;
        internal int Axis = 1;
        internal int? Mesh;
    }

    internal sealed class LvlLight
    {
        internal string Type;
        internal float[] Color = { 1, 1, 1, 1 };
        internal float Intensity = 1f, Range = 10f, SpotAngle = 30f;
        internal float? InnerAngle;
    }

    internal static class LevelReader
    {
        internal const string FormatName = "tubekit.levels";
        internal const string FileName = "levels.json";
        /// <summary>the newest level file format this reader knows. One number for a whole release of TubeKit: 2 for 1.2.0</summary>
        internal const int ReaderVersion = 2;
        internal const string DefaultGridDescription = "Sandbox Scene";
        /// <summary>the Indoor Range's scene ID: a level may not take it (LevelRules.IndoorRangeGuid)</summary>
        internal const string IndoorRangeGuid = "9970b863e61673f4cb1a96a8180fdb72";
        /// <summary>the brightest ambient light a level may ask for</summary>
        internal const float MaxAmbientIntensity = 8f;

        internal static readonly string[] Shapes = { "box", "sphere", "capsule", "convexMesh", "mesh" };
        internal static readonly string[] LightTypes = { "point", "spot", "directional" };
        internal static readonly string[] Primitives = { "sphere", "cube", "cylinder", "quad", "capsule" };

        static readonly Regex IdChars = new Regex("^[A-Za-z0-9_]+$");
        static readonly Regex HexGuid = new Regex("^[0-9A-Fa-f]{32}$");

        internal sealed class Mistake : Exception
        {
            internal readonly string Path;
            internal readonly string What;
            internal Mistake(string path, string what) : base(path + ": " + what) { Path = path; What = what; }
        }

        /// <summary>
        /// Reads levels.json. <paramref name="items"/> is items.json beside it as PackageReader read it: its materials and
        /// meshes are what the levels name. <paramref name="fileSize"/> gives a file's size by its relative path, or -1 when
        /// it is missing (null: files are not checked). Never throws.
        /// </summary>
        internal static LvlDoc Read(string json, PkgDoc items, Func<string, long> fileSize)
        {
            var doc = new LvlDoc();
            JValue root;
            try { root = PackageJson.Parse(json); }
            catch (JsonFormatException e) { return Fail(doc, "json", e.Message); }
            try { Top(doc, root, items); }
            catch (Mistake m) { return Fail(doc, m.Path, m.What); }
            var levels = root.Get("levels");
            var used = new HashSet<string>(StringComparer.Ordinal);
            var read = new LevelRead(doc, items, fileSize);
            for (int n = 0; n < levels.Items.Count; n++)
            {
                var jv = levels.Items[n];
                string key = "levels[" + n + "]";
                string id = null;
                if (jv.Kind == JKind.Object)
                {
                    var idv = jv.Get("id");
                    if (idv != null && idv.Kind == JKind.String && IdChars.IsMatch(idv.String)) id = idv.String;
                }
                if (id != null && !used.Add(id))
                {
                    doc.Skipped.Add(new KeyValuePair<string, string>(key, "id: another level already has the id " + id + "."));
                    continue;
                }
                try { doc.Levels.Add(Level(doc, read, jv, n, items, fileSize)); }
                catch (Mistake m) { doc.Skipped.Add(new KeyValuePair<string, string>(id ?? key, m.Path + ": " + m.What)); }
            }
            return doc;
        }

        static LvlDoc Fail(LvlDoc doc, string path, string what)
        {
            doc.Error = FileName + ": " + (path == "json" ? what : path + ": " + what);
            doc.ErrorPath = path;
            doc.Levels.Clear();
            doc.Skipped.Clear();
            doc.Warnings.Clear();
            return doc;
        }

        static void Top(LvlDoc doc, JValue root, PkgDoc items)
        {
            if (root.Kind != JKind.Object) throw new Mistake("json", "the file must hold one object.");
            var fmt = root.Get("format");
            if (fmt == null || fmt.IsNull) throw new Mistake("format", "is required.");
            if (fmt.Kind != JKind.String || fmt.String != FormatName) throw new Mistake("format", "must be \"" + FormatName + "\".");
            doc.Version = ReqInt(root, "version", "version", 1, int.MaxValue);
            doc.MinReader = OptInt(root, "minReader", "minReader", 1, int.MaxValue, 1);
            if (doc.MinReader > ReaderVersion)
                throw new Mistake("minReader", "This level file needs a newer TubeKit (level file format " + doc.MinReader + ").");
            doc.Producer = OptText(root, "producer", "producer") ?? "";
            var levels = root.Get("levels");
            if (levels == null || levels.IsNull) throw new Mistake("levels", "is required.");
            if (levels.Kind != JKind.Array) throw new Mistake("levels", "must be a list.");
            if (items == null || items.Error != null)
                throw new Mistake("items", "the levels need items.json beside them, read without an error.");
        }

        // ------------------------------------------------------------------------------------------ a level
        static LvlLevel Level(LvlDoc doc, LevelRead read, JValue v, int index, PkgDoc items, Func<string, long> fileSize)
        {
            if (v.Kind != JKind.Object) throw new Mistake("level", "must be an object.");
            var idv = v.Get("id");
            if (idv == null || idv.IsNull) throw new Mistake("id", "is required.");
            if (idv.Kind != JKind.String || !IdChars.IsMatch(idv.String)) throw new Mistake("id", "must be letters, digits, and underscores.");
            var l = new LvlLevel { Index = index, Id = idv.String };
            read.Level = l;
            l.ContentId = OptContentId(v, "contentId", "contentId");
            var g = OptText(v, "sceneGuid", "sceneGuid");
            if (g != null)
            {
                if (!HexGuid.IsMatch(g)) throw new Mistake("sceneGuid", "must be 32 hex digits.");
                if (string.Equals(g, IndoorRangeGuid, StringComparison.OrdinalIgnoreCase))
                    throw new Mistake("sceneGuid", "is the Indoor Range's own. Leave it out, or give the level its own.");
                l.SceneGuid = g.ToLowerInvariant();
            }
            l.Name = ReqText(v, "name", "name");
            l.Description = OptText(v, "description", "description") ?? "";
            l.GridDescription = OptText(v, "gridDescription", "gridDescription") ?? DefaultGridDescription;
            l.Picture = Picture(v, "picture", "picture");
            if (l.Picture != null && fileSize != null && fileSize(l.Picture) < 0)
            {
                l.PictureMissing = true;
                doc.Warnings.Add(l.Id + ": picture: the file " + l.Picture + " is missing, so the Hub's panel shows the level without a picture.");
            }

            var sp = Need(v, "spawn", "spawn");
            Obj(sp, "spawn");
            l.SpawnPos = ReqVec(sp, "pos", "spawn.pos", 3);
            l.SpawnRot = OptRot(sp, "rot", "spawn.rot", new float[] { 0, 0, 0, 1 });
            var vv = v.Get("vendo");
            if (vv != null && !vv.IsNull)
            {
                Obj(vv, "vendo");
                l.VendoPos = ReqVec(vv, "pos", "vendo.pos", 3);
                l.VendoRot = OptRot(vv, "rot", "vendo.rot", new float[] { 0, 0, 0, 1 });
            }
            l.DrawDistance = OptNum(v, "drawDistance", "drawDistance", 0f, float.MaxValue, 0f);
            l.ReturnToHub = OptBool(v, "returnToHub", "returnToHub", true);

            var sv = v.Get("sound");
            if (sv != null && !sv.IsNull)
            {
                Obj(sv, "sound");
                l.Tail = OptText(sv, "tail", "sound.tail");
                l.Reverb = OptText(sv, "reverb", "sound.reverb");
                l.Ambience = OptText(sv, "ambience", "sound.ambience");
            }
            var sky = v.Get("sky");
            if (sky != null && !sky.IsNull)
            {
                Obj(sky, "sky");
                l.Sky = ReqColor(sky, "color", "sky.color");
            }
            var amb = v.Get("ambient");
            if (amb != null && !amb.IsNull)
            {
                Obj(amb, "ambient");
                l.Ambient = ReqColor(amb, "color", "ambient.color");
                l.AmbientIntensity = OptNum(amb, "intensity", "ambient.intensity", 0f, MaxAmbientIntensity, 1f);
            }
            var fog = v.Get("fog");
            if (fog != null && !fog.IsNull)
            {
                Obj(fog, "fog");
                l.FogColor = ReqColor(fog, "color", "fog.color");
                l.FogDensity = ReqNum(fog, "density", "fog.density", 0f, 1f);
            }
            l.Surface = OptText(v, "surface", "surface");
            if (l.Surface != null && l.Surface.Length == 0) l.Surface = null;
            foreach (var f in LevelFeatureList.All) f.ReadLevel(read, v, l);

            var nodes = ReqList(v, "nodes", "nodes");
            if (nodes.Count == 0) throw new Mistake("nodes", "must have at least one node.");
            int directional = -1;
            for (int n = 0; n < nodes.Count; n++)
            {
                var node = Node(read, nodes[n], "nodes[" + n + "]", n, l, items);
                if (node.Light != null && node.Light.Type == "directional")
                {
                    if (directional >= 0)
                        throw new Mistake("nodes[" + n + "].light", "a level has at most one directional light, and nodes[" + directional + "] has one.");
                    directional = n;
                }
                l.Nodes.Add(node);
            }
            foreach (var f in LevelFeatureList.All) f.CheckLevel(read, l);
            return l;
        }

        static LvlNode Node(LevelRead read, JValue v, string p, int index, LvlLevel level, PkgDoc items)
        {
            Obj(v, p);
            var n = new LvlNode { Name = OptText(v, "name", p + ".name") ?? "Node" };
            var pv = v.Get("parent");
            if (pv != null && !pv.IsNull)
            {
                if (!IsWhole(pv) || pv.Number < 0 || pv.Number >= index)
                    throw new Mistake(p + ".parent", "must be the index of an earlier node.");
                n.Parent = (int)pv.Number;
            }
            n.Pos = OptVec(v, "pos", p + ".pos", 3, n.Pos);
            n.Rot = OptRot(v, "rot", p + ".rot", n.Rot);
            n.Scale = OptVec(v, "scale", p + ".scale", 3, n.Scale);
            if (n.Scale[0] == 0f || n.Scale[1] == 0f || n.Scale[2] == 0f) throw new Mistake(p + ".scale", "must have no 0.");

            var mv = v.Get("mesh");
            var prim = v.Get("primitive");
            bool hasMesh = mv != null && !mv.IsNull, hasPrim = prim != null && !prim.IsNull;
            if (hasMesh && hasPrim) throw new Mistake(p + ".primitive", "a node has a mesh or a primitive, not both.");
            if (hasMesh)
            {
                n.Mesh = Int(mv, p + ".mesh", 0, int.MaxValue);
                var m = items.Mesh(n.Mesh.Value);
                if (m == null) throw new Mistake(p + ".mesh", "items.json has no mesh " + n.Mesh.Value + ".");
                if (m.Broken != null) throw new Mistake(p + ".mesh", m.Broken);
            }
            if (hasPrim) n.Primitive = Enum(prim, p + ".primitive", Primitives);
            var mats = OptList(v, "materials", p + ".materials");
            for (int k = 0; k < mats.Count; k++)
            {
                var mp = p + ".materials[" + k + "]";
                if (mats[k].Kind != JKind.String) throw new Mistake(mp, "must be text.");
                var mat = items.Material(mats[k].String);
                if (mat == null) throw new Mistake(mp, "items.json has no material " + mats[k].String + ".");
                if (mat.Broken != null) throw new Mistake(mp, mat.Broken);
                n.Materials.Add(mats[k].String);
            }
            if (hasMesh)
            {
                int need = items.Mesh(n.Mesh.Value).Sub.Count;
                if (n.Materials.Count != need)
                    throw new Mistake(p + ".materials", "must name " + need + (need == 1 ? " material" : " materials") + ", one per submesh of mesh " + n.Mesh.Value + ".");
            }
            else if (hasPrim)
            {
                if (n.Materials.Count != 1) throw new Mistake(p + ".materials", "must name exactly 1 material for a primitive.");
            }
            else if (n.Materials.Count > 0) throw new Mistake(p + ".materials", "a node without a mesh or a primitive has no materials.");
            n.CastShadows = OptBool(v, "castShadows", p + ".castShadows", false);

            var cols = OptList(v, "colliders", p + ".colliders");
            for (int k = 0; k < cols.Count; k++) n.Colliders.Add(Collider(cols[k], p + ".colliders[" + k + "]", items));
            var surface = OptText(v, "surface", p + ".surface");
            n.Surface = !string.IsNullOrEmpty(surface) ? surface : level.Surface;

            var lv = v.Get("light");
            if (lv != null && !lv.IsNull) n.Light = Light(lv, p + ".light");
            foreach (var f in LevelFeatureList.All) f.ReadNode(read, v, p, index, level, n);
            return n;
        }

        static LvlCollider Collider(JValue v, string p, PkgDoc items)
        {
            Obj(v, p);
            var c = new LvlCollider { Shape = ReqEnum(v, "shape", p + ".shape", Shapes) };
            c.Center = OptVec(v, "center", p + ".center", 3, c.Center);
            switch (c.Shape)
            {
                case "box":
                    c.Size = ReqVec(v, "size", p + ".size", 3);
                    if (!(c.Size[0] > 0f && c.Size[1] > 0f && c.Size[2] > 0f)) throw new Mistake(p + ".size", "must be 3 numbers above 0.");
                    break;
                case "sphere":
                    c.Radius = ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    break;
                case "capsule":
                    c.Radius = ReqNum(v, "radius", p + ".radius", 0f, float.MaxValue, true);
                    c.Height = ReqNum(v, "height", p + ".height", 0f, float.MaxValue);
                    c.Axis = OptInt(v, "axis", p + ".axis", 0, 2, 1);
                    break;
                default:
                    c.Mesh = ReqInt(v, "mesh", p + ".mesh", 0, int.MaxValue);
                    var m = items.Mesh(c.Mesh.Value);
                    if (m == null) throw new Mistake(p + ".mesh", "items.json has no mesh " + c.Mesh.Value + ".");
                    if (m.Broken != null) throw new Mistake(p + ".mesh", m.Broken);
                    break;
            }
            return c;
        }

        static LvlLight Light(JValue v, string p)
        {
            Obj(v, p);
            var l = new LvlLight { Type = ReqEnum(v, "type", p + ".type", LightTypes) };
            l.Color = OptColor(v, "color", p + ".color", l.Color, float.MaxValue);
            l.Intensity = OptNum(v, "intensity", p + ".intensity", 0f, float.MaxValue, 1f);
            if (l.Type == "directional") return l;
            l.Range = OptNum(v, "range", p + ".range", 0f, float.MaxValue, 10f, true);
            if (l.Type != "spot") return l;
            l.SpotAngle = OptNum(v, "spotAngle", p + ".spotAngle", 0f, 179f, 30f, true);
            var iv = v.Get("innerAngle");
            if (iv != null && !iv.IsNull) l.InnerAngle = Num(iv, p + ".innerAngle", 0f, l.SpotAngle, false);
            return l;
        }

        internal static string Picture(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.String) throw new Mistake(p, "must be a path in the package.");
            var s = v.String;
            if (!PackageReader.SafePath(s)) throw new Mistake(p, "must be a path inside the package, with forward slashes.");
            if (!s.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && !s.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase))
                throw new Mistake(p, "must be a .png or .jpg file.");
            return s;
        }

        // ------------------------------------------------------------------------------------------ values
        // The same rules and words as PackageReader's helpers, so a message reads the same in both files.
        internal static void Obj(JValue v, string p)
        {
            if (v == null || v.Kind != JKind.Object) throw new Mistake(p, "must be an object.");
        }

        internal static bool IsWhole(JValue v) => v != null && v.Kind == JKind.Number && v.IsInteger;

        internal static JValue Need(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) throw new Mistake(p, "is required.");
            return v;
        }

        internal static string ReqText(JValue o, string key, string p)
        {
            var v = Need(o, key, p);
            if (v.Kind != JKind.String) throw new Mistake(p, "must be text.");
            if (v.String.Length == 0) throw new Mistake(p, "must not be empty.");
            return v.String;
        }

        internal static string OptText(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return null;
            if (v.Kind != JKind.String) throw new Mistake(p, "must be text.");
            return v.String;
        }

        internal static string OptContentId(JValue o, string key, string p)
        {
            var cid = o.Get(key);
            if (cid == null || cid.IsNull) return null;
            if (cid.Kind != JKind.String || !cid.String.StartsWith("extref://", StringComparison.Ordinal) || cid.String.Length <= 9 || cid.String.IndexOf(' ') >= 0)
                throw new Mistake(p, "must be a full content ID that starts with extref://.");
            return cid.String;
        }

        internal static int ReqInt(JValue o, string key, string p, int min, int max) => Int(Need(o, key, p), p, min, max);

        internal static int OptInt(JValue o, string key, string p, int min, int max, int dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return Int(v, p, min, max);
        }

        internal static int Int(JValue v, string p, int min, int max)
        {
            if (!IsWhole(v)) throw new Mistake(p, "must be a whole number.");
            if (v.Number < min || v.Number > max)
                throw new Mistake(p, max == int.MaxValue ? "must be " + min + " or more." : "must be from " + min + " to " + max + ".");
            return (int)v.Number;
        }

        internal static float ReqNum(JValue o, string key, string p, float min, float max, bool above = false) => Num(Need(o, key, p), p, min, max, above);

        internal static float OptNum(JValue o, string key, string p, float min, float max, float dflt, bool above = false)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            return Num(v, p, min, max, above);
        }

        internal static float Num(JValue v, string p, float min, float max, bool above)
        {
            if (v.Kind != JKind.Number) throw new Mistake(p, "must be a number.");
            double d = v.Number;
            if (d > float.MaxValue || d < -float.MaxValue) throw new Mistake(p, "is out of range.");
            if (above && !(d > min)) throw new Mistake(p, "must be above " + F(min) + ".");
            if (!above && min != float.MinValue && d < min)
                throw new Mistake(p, max == float.MaxValue ? "must be " + F(min) + " or more." : "must be from " + F(min) + " to " + F(max) + ".");
            if (max != float.MaxValue && d > max) throw new Mistake(p, "must be from " + F(min) + " to " + F(max) + ".");
            return (float)d;
        }

        internal static string F(float f) => f.ToString("0.###", CultureInfo.InvariantCulture);

        internal static bool OptBool(JValue o, string key, string p, bool dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return dflt;
            if (v.Kind != JKind.Bool) throw new Mistake(p, "must be true or false.");
            return v.Bool;
        }

        internal static string ReqEnum(JValue o, string key, string p, string[] choices) => Enum(Need(o, key, p), p, choices);

        internal static string Enum(JValue v, string p, string[] choices)
        {
            if (v.Kind != JKind.String || Array.IndexOf(choices, v.String) < 0) throw new Mistake(p, "must be one of " + PackageReader.Join(choices) + ".");
            return v.String;
        }

        internal static List<JValue> ReqList(JValue o, string key, string p)
        {
            var v = Need(o, key, p);
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            return v.Items;
        }

        internal static List<JValue> OptList(JValue o, string key, string p)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return new List<JValue>();
            if (v.Kind != JKind.Array) throw new Mistake(p, "must be a list.");
            return v.Items;
        }

        internal static float[] Vec(JValue v, string p, int n)
        {
            if (v.Kind != JKind.Array || v.Items.Count != n) throw new Mistake(p, "must be " + n + " numbers.");
            var r = new float[n];
            for (int k = 0; k < n; k++)
            {
                var e = v.Items[k];
                if (e.Kind != JKind.Number || e.Number > float.MaxValue || e.Number < -float.MaxValue) throw new Mistake(p, "must be " + n + " numbers.");
                r[k] = (float)e.Number;
            }
            return r;
        }

        internal static float[] ReqVec(JValue o, string key, string p, int n) => Vec(Need(o, key, p), p, n);

        internal static float[] OptVec(JValue o, string key, string p, int n, float[] dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            return Vec(v, p, n);
        }

        internal static float[] OptRot(JValue o, string key, string p, float[] dflt)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            var q = Vec(v, p, 4);
            double len = Math.Sqrt(q[0] * (double)q[0] + q[1] * (double)q[1] + q[2] * (double)q[2] + q[3] * (double)q[3]);
            if (Math.Abs(len - 1.0) > 0.01) throw new Mistake(p, "must be a rotation: 4 numbers of length 1.");
            for (int k = 0; k < 4; k++) q[k] = (float)(q[k] / len);
            return q;
        }

        /// <summary>3 or 4 numbers from 0 to max; a missing alpha is 1</summary>
        internal static float[] OptColor(JValue o, string key, string p, float[] dflt, float max)
        {
            var v = o.Get(key);
            if (v == null || v.IsNull) return (float[])dflt.Clone();
            return Color(v, p, max);
        }

        internal static float[] ReqColor(JValue o, string key, string p) => Color(Need(o, key, p), p, 1f);

        internal static float[] Color(JValue v, string p, float max)
        {
            if (v.Kind != JKind.Array || (v.Items.Count != 3 && v.Items.Count != 4)) throw new Mistake(p, "must be 3 or 4 numbers.");
            var c = Vec(v, p, v.Items.Count);
            for (int k = 0; k < c.Length; k++)
                if (c[k] < 0f || c[k] > max || (k == 3 && c[k] > 1f))
                    throw new Mistake(p, max == float.MaxValue ? "must be numbers, 0 or more." : "must be numbers from 0 to 1.");
            return c.Length == 4 ? c : new[] { c[0], c[1], c[2], 1f };
        }
    }
}
