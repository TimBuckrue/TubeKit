// The hand sheet's files (docs\HAND_SHEET.md, format tubekit.hand version 1): hand.json (the skeleton, the hand models,
// the items, and the run's problems, written last with "complete": true), one <model>.handmesh per hand model (binary:
// the meshes of both hands), and one <item>.handitem.json per game item (its grab points and their shapes). Plain .NET:
// HandSheets fills them in the game, and the offline tests (tests\hands) write them without the game and read them back
// with both readers. Each file is written whole to a .tmp file and moved over the old one.
//
// JSON numbers are rounded to 6 decimals (TemplateSheetFile's JsonOut). The binary file keeps every float as it is.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TubeKit.Backend
{
    /// <summary>one hand's 26 joints: positions and rotations relative to each joint's parent (the wrist's to the grab point)</summary>
    internal sealed class HandPoseSide
    {
        internal float[][] Pos = new float[HandJoints.Count][];      // [x, y, z] each
        internal float[][] Rot = new float[HandJoints.Count][];      // [x, y, z, w] each
    }

    internal sealed class HandShapeData
    {
        internal string Asset;                         // the game's shape asset's name, or null
        internal HandPoseSide Left, Right;                 // null when the game's shape of that hand is not valid
    }

    internal sealed class HandBlendData
    {
        internal string Id = "", Hands = "both", Type, InputKey;
        internal bool Enabled = true;
        internal double Value, Influence = 1, Smoothing, HoldPoseInfluence, HoldPoseSmoothing;
        internal List<string> Mask;                    // the finger names the blend changes, or null for no mask
    }

    internal sealed class HandAlternateData
    {
        internal HandBlendData Blend;                  // null when the game has none
        internal bool Subpose;
        internal readonly List<int> Subposes = new List<int>();
        internal HandShapeData Shape;
    }

    internal sealed class HandPlace
    {
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 };
    }

    /// <summary>a grab point's own settings, as the game holds them. Text is an enum's name, null when unread</summary>
    internal sealed class HandGrabSettings
    {
        internal string Shape, FlipAxis, Hands, PoseMatching, ControllerReference, GrabVolumeFilter;
        internal double Length = double.NaN, BoxMargin = double.NaN, HoldPoseInfluence = double.NaN, GrabDistanceMul = double.NaN;
        internal bool? AllowFlip, AllowSliding, TwoHanded, AdvancedEaseIn, RotationWeighting, UseGrabVolume, IsolateInteraction;
        internal int? RotationRounding;
        internal float[] BoxSize;
        internal HandPlace ControllerOffsetLeft, ControllerOffsetRight;
    }

    internal sealed class HandGrabPointData
    {
        internal string Name, Path;
        internal float[] Pos = { 0, 0, 0 }, Rot = { 0, 0, 0, 1 }, Scale = { 1, 1, 1 };
        internal bool Active = true, Enabled = true, MainGrip;
        internal HandGrabSettings Settings;
        internal HandShapeData Main;
        internal readonly List<HandAlternateData> Alternates = new List<HandAlternateData>();
        internal HandPalmData Palm;                    // null unless a magazine's palming uses this grab point
        internal HandPlace Attach;                     // its place from an attachment's attach point, null for another kind
    }

    /// <summary>
    /// where a magazine's palming puts a second magazine when the hand holds this grab point: the palming component's
    /// place in the root's frame, and its two points per hand in that component's frame. The hand holds the first
    /// magazine, and the second one's component sits at the first one's times secondary times inverse(reference)
    /// </summary>
    internal sealed class HandPalmData
    {
        internal HandPlace Frame = new HandPlace();
        internal HandPlace ReferenceLeft = new HandPlace(), ReferenceRight = new HandPlace();
        internal HandPlace SecondaryLeft = new HandPlace(), SecondaryRight = new HandPlace();
    }

    /// <summary>one game item's grab points: &lt;item&gt;.handitem.json</summary>
    internal sealed class HandItemFile
    {
        internal const string FormatName = "tubekit.handitem";
        internal const int Version = 1;
        internal const string Suffix = ".handitem.json";

        internal string Id, ContentId, Name;
        readonly string tubekit, retubed, game, unity;
        internal string Written = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        internal readonly List<HandGrabPointData> GrabPoints = new List<HandGrabPointData>();
        internal readonly List<string> Problems = new List<string>();

        internal HandItemFile(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        internal void Problem(string text)
        {
            if (!string.IsNullOrEmpty(text)) Problems.Add(text);
        }

        internal int AlternateCount
        {
            get { int n = 0; foreach (var g in GrabPoints) n += g.Alternates.Count; return n; }
        }

        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Str(FormatName);
            w.Key("version").Int(Version);
            w.Key("id").Str(Id);
            w.Key("contentId").Str(ContentId);
            w.Key("name").Str(Name ?? "");
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(Written);
            w.Key("grabPoints").Open('[');
            foreach (var g in GrabPoints)
            {
                w.Item().Open('{');
                w.Key("name").Str(g.Name ?? "");
                w.Key("path").Str(g.Path ?? "");
                w.Key("pos").Vec(g.Pos);
                w.Key("rot").Vec(g.Rot);
                w.Key("scale").Vec(g.Scale);
                w.Key("active").Bool(g.Active);
                w.Key("enabled").Bool(g.Enabled);
                w.Key("mainGrip").Bool(g.MainGrip);
                w.Key("settings"); Settings(w, g.Settings);
                w.Key("main"); HandSheetJson.Shape(w, g.Main);
                w.Key("alternates").Open('[');
                foreach (var a in g.Alternates)
                {
                    w.Item().Open('{');
                    w.Key("blend"); Blend(w, a.Blend);
                    w.Key("subpose").Bool(a.Subpose);
                    w.Key("subposes").Inline('[');
                    foreach (int k in a.Subposes) w.Int(k);
                    w.Close(']');
                    w.Key("shape"); HandSheetJson.Shape(w, a.Shape);
                    w.Close('}');
                }
                w.Close(']');
                if (g.Palm != null) { w.Key("palm"); Palm(w, g.Palm); }
                w.Key("attach"); Place(w, g.Attach);
                w.Close('}');
            }
            w.Close(']');
            w.Key("problems").Strs(Problems);
            w.Close('}');
            return w.Text();
        }

        static void Blend(JsonOut w, HandBlendData b)
        {
            if (b == null) { w.Null(); return; }
            w.Inline('{');
            w.Key("id").Str(b.Id ?? "");
            w.Key("enabled").Bool(b.Enabled);
            w.Key("hands").Str(b.Hands ?? "both");
            w.Key("type").Str(b.Type);
            w.Key("inputKey").Str(b.InputKey);
            w.Key("value").Num(b.Value);
            w.Key("influence").Num(b.Influence);
            w.Key("smoothing").Num(b.Smoothing);
            w.Key("holdPoseInfluence").Num(b.HoldPoseInfluence);
            w.Key("holdPoseSmoothing").Num(b.HoldPoseSmoothing);
            w.Key("mask");
            if (b.Mask == null) w.Null(); else w.Strs(b.Mask);
            w.Close('}');
        }

        static void Settings(JsonOut w, HandGrabSettings s)
        {
            if (s == null) { w.Null(); return; }
            w.Inline('{');
            w.Key("shape").Str(s.Shape);
            w.Key("length").Num(s.Length);
            w.Key("allowFlip"); OptBool(w, s.AllowFlip);
            w.Key("flipAxis").Str(s.FlipAxis);
            w.Key("allowSliding"); OptBool(w, s.AllowSliding);
            w.Key("rotationRounding");
            if (s.RotationRounding == null) w.Null(); else w.Int(s.RotationRounding.Value);
            w.Key("boxSize").Vec(s.BoxSize);
            w.Key("boxMargin").Num(s.BoxMargin);
            w.Key("hands").Str(s.Hands);
            w.Key("poseMatching").Str(s.PoseMatching);
            w.Key("holdPoseInfluence").Num(s.HoldPoseInfluence);
            w.Key("controllerReference").Str(s.ControllerReference);
            w.Key("controllerOffsetLeft"); Place(w, s.ControllerOffsetLeft);
            w.Key("controllerOffsetRight"); Place(w, s.ControllerOffsetRight);
            w.Key("twoHanded"); OptBool(w, s.TwoHanded);
            w.Key("advancedEaseIn"); OptBool(w, s.AdvancedEaseIn);
            w.Key("rotationWeighting"); OptBool(w, s.RotationWeighting);
            w.Key("grabDistanceMul").Num(s.GrabDistanceMul);
            w.Key("useGrabVolume"); OptBool(w, s.UseGrabVolume);
            w.Key("grabVolumeFilter").Str(s.GrabVolumeFilter);
            w.Key("isolateInteraction"); OptBool(w, s.IsolateInteraction);
            w.Close('}');
        }

        static void Palm(JsonOut w, HandPalmData p)
        {
            w.Inline('{');
            w.Key("frame"); Place(w, p.Frame);
            w.Key("reference").Inline('{');
            w.Key("left"); Place(w, p.ReferenceLeft);
            w.Key("right"); Place(w, p.ReferenceRight);
            w.Close('}');
            w.Key("secondary").Inline('{');
            w.Key("left"); Place(w, p.SecondaryLeft);
            w.Key("right"); Place(w, p.SecondaryRight);
            w.Close('}');
            w.Close('}');
        }

        static void OptBool(JsonOut w, bool? b)
        {
            if (b == null) w.Null(); else w.Bool(b.Value);
        }

        static void Place(JsonOut w, HandPlace p)
        {
            if (p == null) { w.Null(); return; }
            w.Inline('{');
            w.Key("pos").Vec(p.Pos);
            w.Key("rot").Vec(p.Rot);
            w.Close('}');
        }

        internal bool Write(string path) => TemplateSheetFile.WriteText(path, ToJson());
    }

    internal sealed class HandMaterialData
    {
        internal string Name, Shader, Texture;
        internal float[] Color;                        // [r, g, b, a], or null
        internal double Metallic = double.NaN, Smoothness = double.NaN;
        /// <summary>the maps as PNG files beside the sheet (&lt;name&gt;.hand.png), or null: the color map, the normal map
        /// (written as a plain tangent-space map: x in red, y in green, z in blue), and the packed map as the game has it</summary>
        internal string BaseMap, NormalMap, PackedMap;
        /// <summary>what the packed map's red, green, blue, and alpha hold (occlusion, roughness, smoothness, metal, or
        /// null), and the game's multiplier of them [r, g, b, a], or null</summary>
        internal string[] PackedChannels;
        internal float[] PackedScale;
        internal double NormalScale = double.NaN;
        /// <summary>the game's normal map: its format and where x and y were read from, or null</summary>
        internal string NormalFrom;
        /// <summary>what each value was read from: the shader's property names, such as color = _BaseColor</summary>
        internal readonly List<KeyValuePair<string, string>> Properties = new List<KeyValuePair<string, string>>();
    }

    /// <summary>one hand of a hand model: its skinned mesh, read whole</summary>
    internal sealed class HandMeshSide
    {
        internal int Side;                             // 0 left, 1 right
        internal string Mesh, Read;
        internal int[] BoneJoints = new int[0];        // per bone of the mesh: its joint's index, or -1
        internal float[] BindPoses = new float[0];     // 16 per bone, row by row
        internal float[] Positions = new float[0];     // 3 per vertex
        internal float[] Normals, Uvs;                 // 3 and 2 per vertex, or null
        internal ushort[] BoneIndices = new ushort[0]; // 4 per vertex, into the mesh's bones
        internal float[] Weights = new float[0];       // 4 per vertex
        internal readonly List<int[]> Submeshes = new List<int[]>();
        internal readonly List<HandMaterialData> Materials = new List<HandMaterialData>();
        internal float[] RootScale;                    // the glove root's own scale, or null for [1, 1, 1]
        internal float[][] JointScales;                // 26 local scales, or null when every one is [1, 1, 1]

        internal int VertexCount => Positions.Length / 3;

        internal int Triangles
        {
            get { int n = 0; foreach (var s in Submeshes) n += s.Length / 3; return n; }
        }
    }

    internal sealed class HandModelData
    {
        internal string Id, Name, Item, Worn, File;    // Item: the glove item's content ID, null for the bare hand
        internal bool Bare;
        internal HandMeshSide Left, Right;
    }

    internal sealed class HandItemEntry
    {
        internal string Id, ContentId, Name, File;
        internal int GrabPoints, Alternates;
    }

    /// <summary>hand.json: the skeleton, the models, the items, and the run's problems, written last</summary>
    internal sealed class HandSheetRun
    {
        internal const string FormatName = "tubekit.hand";
        internal const int Version = 1;
        internal const string FileName = "hand.json";

        readonly string tubekit, retubed, game, unity;
        internal HandPoseSide RestLeft, RestRight;
        internal readonly List<string> AskedGloves = new List<string>(), AskedItems = new List<string>();
        internal readonly List<HandModelData> Models = new List<HandModelData>();
        internal readonly List<HandItemEntry> Items = new List<HandItemEntry>();
        internal readonly List<string> Problems = new List<string>();

        internal HandSheetRun(string tubekit, string retubed, string game, string unity)
        {
            this.tubekit = tubekit;
            this.retubed = retubed;
            this.game = game;
            this.unity = unity;
        }

        /// <summary>one line: "what: why"</summary>
        internal void Problem(string what, string why) => Problems.Add((what ?? "") + ": " + (why ?? "it could not be read"));

        internal string ToJson()
        {
            var w = new JsonOut();
            w.Open('{');
            w.Key("format").Str(FormatName);
            w.Key("version").Int(Version);
            w.Key("tubekit").Str(tubekit);
            w.Key("retubed").Str(retubed);
            w.Key("game").Str(game);
            w.Key("unity").Str(unity);
            w.Key("written").Str(DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture));
            w.Key("asked").Inline('{');
            w.Key("gloves").Strs(AskedGloves);
            w.Key("items").Strs(AskedItems);
            w.Close('}');

            w.Key("skeleton").Open('{');
            w.Key("joints").Open('[');
            for (int i = 0; i < HandJoints.Count; i++)
            {
                w.Item().Inline('{');
                w.Key("name").Str(HandJoints.Names[i]);
                w.Key("game").Str(HandJoints.GameNames[i]);
                w.Key("parent").Str(HandJoints.NameOf(HandJoints.Parents[i]));
                w.Key("finger").Str(HandJoints.FingerOf(i));
                w.Close('}');
            }
            w.Close(']');
            w.Key("rest").Open('{');
            w.Key("left"); HandSheetJson.Side(w, RestLeft);
            w.Key("right"); HandSheetJson.Side(w, RestRight);
            w.Close('}');
            w.Key("mirror").Inline('{');
            w.Key("pos").Vec(HandJoints.MirrorPosition);
            w.Key("rot").Vec(HandJoints.MirrorRotation);
            w.Close('}');
            w.Close('}');

            w.Key("models").Open('[');
            foreach (var m in Models)
            {
                w.Item().Open('{');
                w.Key("id").Str(m.Id);
                w.Key("name").Str(m.Name);
                w.Key("item").Str(m.Item);
                w.Key("bare").Bool(m.Bare);
                w.Key("worn").Str(m.Worn);
                w.Key("file").Str(m.File);
                w.Key("left"); Hand(w, m.Left);
                w.Key("right"); Hand(w, m.Right);
                w.Close('}');
            }
            w.Close(']');

            w.Key("items").Open('[');
            foreach (var it in Items)
            {
                w.Item().Inline('{');
                w.Key("id").Str(it.Id);
                w.Key("contentId").Str(it.ContentId);
                w.Key("name").Str(it.Name ?? "");
                w.Key("file").Str(it.File);
                w.Key("grabPoints").Int(it.GrabPoints);
                w.Key("alternates").Int(it.Alternates);
                w.Close('}');
            }
            w.Close(']');
            w.Key("problems").Strs(Problems);
            w.Key("complete").Bool(true);
            w.Close('}');
            return w.Text();
        }

        static void Hand(JsonOut w, HandMeshSide s)
        {
            if (s == null) { w.Null(); return; }
            w.Open('{');
            w.Key("mesh").Str(s.Mesh);
            w.Key("vertices").Int(s.VertexCount);
            w.Key("triangles").Int(s.Triangles);
            w.Key("submeshes").Int(s.Submeshes.Count);
            w.Key("bones").Inline('[');
            foreach (int j in s.BoneJoints) { if (j < 0) w.Null(); else w.Str(HandJoints.NameOf(j)); }
            w.Close(']');
            w.Key("rootScale").Vec(s.RootScale ?? new float[] { 1, 1, 1 });
            w.Key("jointScales");
            if (s.JointScales == null) w.Null();
            else
            {
                w.Inline('[');
                foreach (var v in s.JointScales) w.Vec(v);
                w.Close(']');
            }
            w.Key("materials").Open('[');
            foreach (var m in s.Materials)
            {
                w.Item().Inline('{');
                w.Key("name").Str(m.Name);
                w.Key("shader").Str(m.Shader);
                w.Key("color").Vec(m.Color);
                w.Key("metallic").Num(m.Metallic);
                w.Key("smoothness").Num(m.Smoothness);
                w.Key("texture").Str(m.Texture);
                w.Key("baseMap").Str(m.BaseMap);
                w.Key("normalMap").Str(m.NormalMap);
                w.Key("normalScale").Num(m.NormalScale);
                w.Key("normalFrom").Str(m.NormalFrom);
                w.Key("packedMap").Str(m.PackedMap);
                w.Key("packedChannels");
                if (m.PackedChannels == null) w.Null();
                else
                {
                    w.Inline('[');
                    foreach (var c in m.PackedChannels) { if (c == null) w.Null(); else w.Str(c); }
                    w.Close(']');
                }
                w.Key("packedScale").Vec(m.PackedScale);
                w.Key("properties").Inline('{');
                foreach (var kv in m.Properties) w.Key(kv.Key).Str(kv.Value);
                w.Close('}');
                w.Close('}');
            }
            w.Close(']');
            w.Key("read").Str(s.Read);
            w.Close('}');
        }

        internal bool Write(string path) => TemplateSheetFile.WriteText(path, ToJson());
    }

    internal static class HandSheetJson
    {
        internal static void Side(JsonOut w, HandPoseSide s)
        {
            if (s == null) { w.Null(); return; }
            w.Open('{');
            w.Key("pos").Inline('[');
            foreach (var p in s.Pos) w.Vec(p ?? new float[] { 0, 0, 0 });
            w.Close(']');
            w.Key("rot").Inline('[');
            foreach (var q in s.Rot) w.Vec(q ?? new float[] { 0, 0, 0, 1 });
            w.Close(']');
            w.Close('}');
        }

        internal static void Shape(JsonOut w, HandShapeData s)
        {
            if (s == null) { w.Null(); return; }
            w.Open('{');
            w.Key("asset").Str(s.Asset);
            w.Key("left"); Side(w, s.Left);
            w.Key("right"); Side(w, s.Right);
            w.Close('}');
        }

        /// <summary>a file name for an ID: its last part, with anything but letters, digits, '_', '.', and '-' as '_'</summary>
        internal static string Stem(string id) => TemplateSheetFile.FileStem(id);
    }

    /// <summary>
    /// a hand model's binary file, &lt;model&gt;.handmesh (docs\HAND_SHEET.md). Little-endian: "TKHM", the version, the
    /// number of hands, then per hand its side, counts, flags, bones' joints, bind poses, positions, normals, UVs, bone
    /// indices, weights, and each submesh's indices
    /// </summary>
    internal static class HandMeshFile
    {
        internal const string Suffix = ".handmesh";
        internal const int Version = 1;
        internal const uint FlagNormals = 1, FlagUvs = 2;
        static readonly byte[] Magic = { (byte)'T', (byte)'K', (byte)'H', (byte)'M' };

        internal static byte[] ToBytes(HandModelData m)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write(Magic);
            w.Write((uint)Version);
            var sides = new List<HandMeshSide>();
            if (m.Left != null) sides.Add(m.Left);
            if (m.Right != null) sides.Add(m.Right);
            w.Write((uint)sides.Count);
            foreach (var s in sides)
            {
                int v = s.VertexCount;
                w.Write((uint)s.Side);
                w.Write((uint)v);
                w.Write((uint)s.BoneJoints.Length);
                w.Write((uint)s.Submeshes.Count);
                w.Write((s.Normals != null ? FlagNormals : 0) | (s.Uvs != null ? FlagUvs : 0));
                foreach (int j in s.BoneJoints) w.Write(j);
                foreach (float f in s.BindPoses) w.Write(f);
                foreach (float f in s.Positions) w.Write(f);
                if (s.Normals != null) foreach (float f in s.Normals) w.Write(f);
                if (s.Uvs != null) foreach (float f in s.Uvs) w.Write(f);
                foreach (ushort b in s.BoneIndices) w.Write(b);
                foreach (float f in s.Weights) w.Write(f);
                foreach (var sub in s.Submeshes)
                {
                    w.Write((uint)sub.Length);
                    foreach (int i in sub) w.Write((uint)i);
                }
            }
            w.Flush();
            return ms.ToArray();
        }

        /// <summary>null when the model's hands are whole (the counts agree), else what is wrong</summary>
        internal static string Problem(HandMeshSide s)
        {
            if (s == null) return null;
            int v = s.VertexCount, b = s.BoneJoints.Length;
            if (v < 1 || s.Positions.Length != v * 3) return "no vertices";
            if (b < 1 || b > 256 || s.BindPoses.Length != b * 16) return "the bones and bind poses do not agree";
            if (s.Normals != null && s.Normals.Length != v * 3) return "the normals do not match the vertices";
            if (s.Uvs != null && s.Uvs.Length != v * 2) return "the UVs do not match the vertices";
            if (s.BoneIndices.Length != v * 4 || s.Weights.Length != v * 4) return "the bone weights do not match the vertices";
            if (s.Submeshes.Count < 1 || s.Submeshes.Count > 64) return "no triangles";
            foreach (var sub in s.Submeshes)
            {
                if (sub.Length % 3 != 0) return "a submesh's index count is not a multiple of 3";
                foreach (int i in sub) if (i < 0 || i >= v) return "an index is out of range";
            }
            foreach (ushort i in s.BoneIndices) if (i >= b) return "a bone index is out of range";
            return null;
        }

        /// <summary>writes the file whole. Never throws: false on failure</summary>
        internal static bool Write(string path, HandModelData m)
        {
            try
            {
                var bytes = ToBytes(m);
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                string tmp = path + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
