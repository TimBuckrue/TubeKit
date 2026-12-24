// The offline harness of the hand sheet: compiled on .NET by tests\hands\test_handsheet.py with the Unity package's
// reader (Editor\Model\HandSheet.cs, the shared JSON reader, and HandJoints) and the game side's writer
// (src\Testing\Backend\HandSheetFile.cs and TemplateSheetFile.cs's JsonOut). Each command prints one JSON line per case.
//
//   HandSheetHarness read <file>...     each file read by its kind (hand.json, .handitem.json, .handmesh):
//                                       {"file", "error", "errorPath", "digest": [lines]}
//   HandSheetHarness check <hand.json>  each model's entry against its .handmesh beside it: {"model", "error", "errorPath"}
//   HandSheetHarness write <folder>     a made-up sheet written by the game side's writer: {"files": [...]}
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;

static class HandSheetHarness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 2) { Console.Error.WriteLine("usage: HandSheetHarness read <file>... | check <hand.json> | write <folder>"); return 2; }
        switch (args[0])
        {
            case "read":
                foreach (var f in args.Skip(1)) Console.WriteLine(Read(f));
                return 0;
            case "check":
                foreach (var line in Check(args[1])) Console.WriteLine(line);
                return 0;
            case "write":
                Console.WriteLine(Write(args[1]));
                return 0;
            case "turn":
                // each line of the file: 14 numbers, an attach point and a grab point (pos, rot) and an own attach point;
                // out: the place from the attach point, and the place in the own item's frame (InOwnFrame from it)
                foreach (var line in File.ReadAllLines(args[1]))
                {
                    if (line.Trim().Length == 0) continue;
                    var n = line.Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                    HandGrabTurn.Relative(n.Skip(0).Take(3).ToArray(), n.Skip(3).Take(4).ToArray(), n.Skip(7).Take(3).ToArray(), n.Skip(10).Take(4).ToArray(), out var rp, out var rr);
                    HandGrabTurn.InOwnFrame(rp, rr, n.Skip(14).Take(3).ToArray(), n.Skip(17).Take(4).ToArray(), out var op, out var or);
                    Console.WriteLine("[" + string.Join(", ", rp.Concat(rr).Concat(op).Concat(or).Select(x => ((double)x).ToString("R", CultureInfo.InvariantCulture))) + "]");
                }
                return 0;
        }
        return 2;
    }

    static string Read(string file)
    {
        string error, path;
        List<string> digest = null;
        string low = file.ToLowerInvariant();
        if (low.EndsWith(".handmesh"))
        {
            var r = HandSheetReader.ReadMeshFile(file);
            error = r.Error; path = r.ErrorPath;
            if (r.Value != null) digest = Digest(r.Value);
        }
        else if (low.EndsWith(".handitem.json"))
        {
            var r = HandSheetReader.ReadItemFile(file);
            error = r.Error; path = r.ErrorPath;
            if (r.Value != null) digest = Digest(r.Value);
        }
        else
        {
            var r = HandSheetReader.ReadFile(file);
            error = r.Error; path = r.ErrorPath;
            if (r.Value != null) digest = Digest(r.Value);
        }
        var sb = new StringBuilder("{\"file\": ").Append(S(file)).Append(", \"error\": ").Append(S(error))
            .Append(", \"errorPath\": ").Append(S(path)).Append(", \"digest\": [");
        if (digest != null) sb.Append(string.Join(", ", digest.Select(S)));
        return sb.Append("]}").ToString();
    }

    static IEnumerable<string> Check(string file)
    {
        var r = HandSheetReader.ReadFile(file);
        if (r.Value == null) { yield return "{\"model\": null, \"error\": " + S(r.Error) + ", \"errorPath\": " + S(r.ErrorPath) + "}"; yield break; }
        for (int i = 0; i < r.Value.Models.Count; i++)
        {
            var m = r.Value.Models[i];
            var mesh = HandSheetReader.ReadMeshFile(Path.Combine(Path.GetDirectoryName(file), m.File));
            string error, path;
            if (mesh.Value == null) { error = mesh.Error; path = mesh.ErrorPath; }
            else error = HandSheetReader.CheckModel(r.Value, i, mesh.Value, out path);
            yield return "{\"model\": " + S(m.Id) + ", \"error\": " + S(error) + ", \"errorPath\": " + S(path) + "}";
        }
    }

    // ------------------------------------------------------------------------------------------------ the digests
    // the same text as test_handsheet.py's digests, from the C# reader's data
    static List<string> Digest(HandSheet s)
    {
        var d = new List<string> { $"sheet {s.Version} {s.MinReader} {T(s.TubeKit)} {T(s.Retubed)} {T(s.Game)} {T(s.UnityVersion)} {T(s.Written)}" };
        foreach (var j in s.Joints) d.Add($"joint {j.Name} {T(j.Game)} {T(j.Parent)} {j.Finger}");
        d.Add("rest left " + Side(s.RestLeft));
        d.Add("rest right " + Side(s.RestRight));
        d.Add("mirror " + string.Join(" ", s.MirrorPos) + " " + string.Join(" ", s.MirrorRot));
        foreach (var m in s.Models)
        {
            d.Add($"model {m.Id} {T(m.Name)} {T(m.Item)} {B(m.Bare)} {T(m.Worn)} {m.File}");
            foreach (var h in new[] { m.Left, m.Right })
            {
                if (h == null) { d.Add("hand -"); continue; }
                d.Add($"hand {T(h.Mesh)} {h.Vertices} {h.Triangles} {h.Submeshes} [{string.Join(" ", h.Bones.Select(T))}] {V(h.RootScale)} " +
                      (h.JointScales == null ? "-" : string.Join(" ", h.JointScales.Select(V))) + " " + T(h.Read));
                foreach (var x in h.Materials)
                    d.Add($"material {T(x.Name)} {T(x.Shader)} {(x.Color == null ? "-" : V(x.Color))} {D(x.Metallic)} {D(x.Smoothness)} {T(x.Texture)} " +
                          $"{T(x.BaseMap)} {T(x.NormalMap)} {D(x.NormalScale)} {T(x.NormalFrom)} {T(x.PackedMap)} " +
                          (x.PackedChannels == null ? "-" : "[" + string.Join(" ", x.PackedChannels.Select(T)) + "]") + " " +
                          (x.PackedScale == null ? "-" : V(x.PackedScale)) + " {" + string.Join(" ", x.Properties.Select(kv => kv.Key + "=" + kv.Value)) + "}");
            }
        }
        foreach (var it in s.Items) d.Add($"item {it.Id} {T(it.ContentId)} {it.Name} {it.File} {it.GrabPoints} {it.Alternates}");
        foreach (var p in s.Problems) d.Add("problem " + p);
        return d;
    }

    static List<string> Digest(HandItemSheet s)
    {
        var d = new List<string> { $"item {s.Version} {s.MinReader} {s.Id} {s.ContentId} {s.Name} {T(s.TubeKit)} {T(s.Retubed)} {T(s.Game)} {T(s.UnityVersion)} {T(s.Written)}" };
        foreach (var g in s.GrabPoints)
        {
            d.Add($"grab {g.Path}|{g.Name} {V(g.Pos)} {V(g.Rot)} {V(g.Scale)} {B(g.Active)}{B(g.Enabled)}{B(g.MainGrip)}");
            d.Add("settings " + (g.Settings == null ? "-" : Canon(g.Settings)));
            d.Add("main " + Shape(g.Main));
            foreach (var a in g.Alternates)
            {
                var b = a.Blend;
                d.Add("blend " + (b == null ? "-" : $"{b.Id}|{B(b.Enabled)} {b.Hands} {T(b.Type)} {T(b.InputKey)} {D(b.Value)} {D(b.Influence)} {D(b.Smoothing)} " +
                                                    $"{D(b.HoldPoseInfluence)} {D(b.HoldPoseSmoothing)} {(b.Mask == null ? "-" : "[" + string.Join(" ", b.Mask) + "]")}"));
                d.Add($"alternate {B(a.Subpose)} [{string.Join(" ", a.Subposes)}] " + Shape(a.Shape));
            }
            var pm = g.Palm;
            d.Add("palm " + (pm == null ? "-" : string.Join(" ", new[] { pm.Frame, pm.ReferenceLeft, pm.ReferenceRight, pm.SecondaryLeft, pm.SecondaryRight }
                                                              .Select(x => V(x.Pos) + " " + V(x.Rot)))));
            d.Add("attach " + (!g.AttachKnown ? "?" : g.Attach == null ? "-" : V(g.Attach.Pos) + " " + V(g.Attach.Rot)));
        }
        foreach (var p in s.Problems) d.Add("problem " + p);
        return d;
    }

    static List<string> Digest(HandMesh m)
    {
        var d = new List<string> { "mesh " + m.Version };
        foreach (var h in new[] { m.Left, m.Right })
        {
            if (h == null) { d.Add("hand -"); continue; }
            d.Add($"hand {h.Side} {h.Vertices} {h.Bones} {h.Flags} [{string.Join(" ", h.Joints)}]");
            d.Add("bind " + F(h.BindPoses));
            d.Add("positions " + F(h.Positions));
            d.Add("normals " + (h.Normals == null ? "-" : F(h.Normals)));
            d.Add("uvs " + (h.Uvs == null ? "-" : F(h.Uvs)));
            d.Add("bones " + string.Join(" ", h.BoneIndices));
            d.Add("weights " + F(h.Weights));
            foreach (var s in h.Submeshes) d.Add("submesh " + string.Join(" ", s));
        }
        return d;
    }

    static string Side(HandSheetSide s)
    {
        if (s == null) return "-";
        var parts = new List<string>();
        for (int i = 0; i < 26; i++) parts.Add(V(s.Pos[i]) + V(s.Rot[i]));
        return string.Join(" ", parts);
    }

    static string Shape(HandItemShape s) => s == null ? "-" : T(s.Asset) + " " + Side(s.Left) + " / " + Side(s.Right);

    /// <summary>a JSON value as one line: the same text as test_handsheet.py's canon</summary>
    static string Canon(JValue v)
    {
        switch (v.Kind)
        {
            case JKind.Null: return "null";
            case JKind.Bool: return B(v.Bool);
            case JKind.Number: return D(v.Number);
            case JKind.String: return v.String;
            case JKind.Array: return "[" + string.Join(" ", v.Items.Select(Canon)) + "]";
            default: return "{" + string.Join(" ", v.Fields.Select(kv => kv.Key + "=" + Canon(kv.Value))) + "}";
        }
    }

    static string T(string s) => s ?? "-";
    static string B(bool b) => b ? "1" : "0";
    static string N(float f) => D((double)f);

    static string D(double? x)
    {
        if (x == null) return "null";
        double v = Math.Round(x.Value, 5);
        return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
    }

    static string V(float[] a) => "(" + string.Join(" ", a.Select(N)) + ")";
    static string F(float[] a) => string.Join(" ", a.Select(N));

    // ------------------------------------------------------------------------------------------------ the writer
    // a made-up sheet by the game side's writer: a model with both hands, a model with one, an item, and text to escape
    static string Write(string folder)
    {
        Directory.CreateDirectory(folder);
        var files = new List<string>();
        var run = new HandSheetRun("1.0.0", "0.2.15", "v000000", "6000.3.3f1");
        run.AskedGloves.Add("WrittenGlove");
        run.AskedItems.AddRange(new[] { "WrittenGun", "Nope" });
        run.RestRight = MadeSide(0.01f);
        run.RestLeft = MirrorOf(run.RestRight);

        var bare = new HandModelData { Id = "bare", Name = "the bare hand", Bare = true, Worn = "both", File = "bare.handmesh", Left = Tiny(0, true), Right = Tiny(1, false) };
        var skin = new HandMaterialData
        {
            Name = "Skin \"pale\"", Shader = "Made/Up", Color = new[] { 1f, 0.8f, 0.7f, 1f }, Texture = "skin_albedo",
            BaseMap = "skin_albedo.hand.png", NormalMap = "skin_normal.hand.png", NormalScale = 0.5, NormalFrom = "RGBA_DXT5_UNorm, x from alpha, y from green",
            PackedMap = "skin_pbr.hand.png", PackedChannels = new[] { "occlusion", "roughness", "metal", null }, PackedScale = new[] { 1f, 0.5f, 1f, 1f },
        };
        skin.Properties.Add(new KeyValuePair<string, string>("color", "_BaseColor"));
        skin.Properties.Add(new KeyValuePair<string, string>("packedMap", "_PbrMap"));
        bare.Right.Materials.Add(skin);
        bare.Right.Materials.Add(new HandMaterialData { Name = "Plain", Metallic = 0, Smoothness = 0.25 });
        bare.Left.Materials.Add(new HandMaterialData { Name = null, Shader = null, Color = null });
        bare.Left.JointScales = new float[26][];
        for (int i = 0; i < 26; i++) bare.Left.JointScales[i] = new[] { 1f, 1f, i == 7 ? 1.5f : 1f };
        bare.Left.RootScale = new[] { -1f, 1f, 1f };
        run.Models.Add(bare);
        var glove = new HandModelData { Id = "WrittenGlove", Name = "Written Glove", Item = "extref://footlong.base/Item/WrittenGlove", Worn = null, File = "WrittenGlove.handmesh", Right = Tiny(1, true) };
        run.Models.Add(glove);
        foreach (var m in run.Models)
        {
            string p = Path.Combine(folder, m.File);
            if (!HandMeshFile.Write(p, m)) throw new IOException("not written: " + p);
            files.Add(p);
        }

        var item = new HandItemFile("1.0.0", "0.2.15", "v000000", "6000.3.3f1")
        { Id = "WrittenGun", ContentId = "extref://footlong.base/WrittenGun", Name = "A gun\twith a tab", Written = "2026-12-16T00:00:00Z" };
        var gp = new HandGrabPointData { Name = "_MainGrip", Path = "_MainGrip", Pos = new[] { 0f, -0.02f, -0.03f }, Rot = new[] { 0.1305262f, 0f, 0f, 0.9914449f }, MainGrip = true };
        gp.Settings = new HandGrabSettings
        {
            Shape = "Point", Length = 0, AllowFlip = false, FlipAxis = "Y", AllowSliding = false, RotationRounding = 0, BoxSize = new[] { 0f, 0f, 0f },
            BoxMargin = double.NaN, Hands = "both", PoseMatching = "Wrist", HoldPoseInfluence = 1, ControllerReference = "Center",
            ControllerOffsetLeft = new HandPlace(), ControllerOffsetRight = null, TwoHanded = null, AdvancedEaseIn = false, RotationWeighting = true,
            GrabDistanceMul = 1, UseGrabVolume = false, GrabVolumeFilter = "Contextual", IsolateInteraction = false,
        };
        gp.Main = new HandShapeData { Asset = "Written_Main", Right = MadeSide(0.02f) };
        gp.Attach = new HandPlace { Pos = new[] { 0f, -0.01f, 0.02f }, Rot = new[] { 0f, 0.173648f, 0.984808f, 0f } };
        gp.Main.Left = MirrorOf(gp.Main.Right);
        var press = new HandAlternateData { Blend = new HandBlendData { Id = "TRIGGER_PRESS", Type = "Custom", InputKey = "Primary", Value = 0.25, Smoothing = 0.02, HoldPoseInfluence = 0.5, HoldPoseSmoothing = 0.03, Mask = new List<string> { "index" } } };
        press.Shape = new HandShapeData { Asset = "Written_Press", Left = MadeSide(0.03f), Right = MadeSide(0.04f) };
        var touch = new HandAlternateData { Blend = new HandBlendData { Id = "TRIGGER_TOUCH", Hands = "right", Enabled = false, Mask = null }, Subpose = true };
        touch.Subposes.Add(0);
        touch.Shape = new HandShapeData { Asset = null, Left = null, Right = MadeSide(0.05f) };
        gp.Alternates.Add(press);
        gp.Alternates.Add(touch);
        gp.Alternates.Add(new HandAlternateData { Blend = null, Shape = null });
        item.GrabPoints.Add(gp);
        item.GrabPoints.Add(new HandGrabPointData
        {
            Name = "_MainGrip", Path = "Slide/_MainGrip#2", Active = false, Enabled = false, Scale = new[] { 1f, 2f, 1f },
            Palm = new HandPalmData
            {
                Frame = new HandPlace { Pos = new[] { 0f, -0.05f, 0f } },
                ReferenceLeft = new HandPlace { Pos = new[] { 0.03f, -0.02f, 0.01f }, Rot = new[] { 0f, 0f, 0.1305262f, 0.9914449f } },
                ReferenceRight = new HandPlace { Pos = new[] { -0.03f, -0.02f, 0.01f } },
                SecondaryRight = new HandPlace { Rot = new[] { 0f, 0.0871557f, 0f, 0.9961947f } },
            },
        });
        item.Problem("a made-up note: \\ and \u2028");
        string ip = Path.Combine(folder, HandSheetJson.Stem(item.Id) + HandItemFile.Suffix);
        if (!item.Write(ip)) throw new IOException("not written: " + ip);
        files.Add(ip);
        run.Items.Add(new HandItemEntry { Id = item.Id, ContentId = item.ContentId, Name = item.Name, File = Path.GetFileName(ip), GrabPoints = item.GrabPoints.Count, Alternates = item.AlternateCount });
        run.Problem("Nope", "the game has no item Nope");

        string hp = Path.Combine(folder, HandSheetRun.FileName);
        if (!run.Write(hp)) throw new IOException("not written: " + hp);
        files.Add(hp);
        var stems = string.Join(", ", new[] { "Shooting Gloves", "extref://footlong.base/Item/Gloves_Camo_1" }.Select(x => S(HandSheetJson.Stem(x))));
        var problem = HandMeshFile.Problem(new HandMeshSide { Positions = new float[] { 0, 0, 0 }, BoneJoints = new[] { 1 }, BindPoses = new float[16], BoneIndices = new ushort[] { 3, 0, 0, 0 }, Weights = new float[4], Submeshes = { new[] { 0, 0, 0 } } });
        return "{\"files\": [" + string.Join(", ", files.Select(S)) + "], \"stems\": [" + stems + "], \"problem\": " + S(problem) +
               ", \"tmpLeft\": " + (Directory.GetFiles(folder, "*.tmp").Length > 0 ? "true" : "false") + "}";
    }

    /// <summary>a made-up hand: each joint a little ahead of its parent, turned a little about x</summary>
    static HandPoseSide MadeSide(float step)
    {
        var s = new HandPoseSide();
        for (int i = 0; i < 26; i++)
        {
            s.Pos[i] = i == 1 ? new[] { 0f, -step, -0.05f } : new[] { 0.002f * (i % 5) - 0.004f, 0f, step + 0.001f * i };
            float a = 0.05f * (i % 4);
            s.Rot[i] = new[] { (float)Math.Sin(a / 2), 0f, 0f, (float)Math.Cos(a / 2) };
        }
        return s;
    }

    static HandPoseSide MirrorOf(HandPoseSide r)
    {
        var s = new HandPoseSide();
        for (int i = 0; i < 26; i++)
        {
            s.Pos[i] = new[] { -r.Pos[i][0], r.Pos[i][1], r.Pos[i][2] };
            s.Rot[i] = new[] { r.Rot[i][0], -r.Rot[i][1], -r.Rot[i][2], r.Rot[i][3] };
        }
        return s;
    }

    /// <summary>a made-up mesh of 4 vertices, 2 triangles in two submeshes, 3 bones (the wrist, the palm, and one that is no joint)</summary>
    static HandMeshSide Tiny(int side, bool normals)
    {
        float x = side == 0 ? -1f : 1f;
        var s = new HandMeshSide
        {
            Side = side, Mesh = "TinyHand", Read = "made up",
            BoneJoints = new[] { 1, 0, -1 },
            BindPoses = new float[48],
            Positions = new[] { 0f, 0f, 0f, 0.01f * x, 0f, 0f, 0f, 0.01f, 0f, 0.01f * x, 0.01f, 0.02f },
            Normals = normals ? new[] { 0f, 1f, 0f, 0f, 1f, 0f, 0f, 1f, 0f, 0f, 0.6f, 0.8f } : null,
            Uvs = new[] { 0f, 0f, 1f, 0f, 0f, 1f, 1f, 1f },
            BoneIndices = new ushort[] { 0, 0, 0, 0, 0, 1, 0, 0, 1, 2, 0, 0, 2, 0, 0, 0 },
            Weights = new[] { 1f, 0, 0, 0, 0.5f, 0.5f, 0, 0, 0.75f, 0.25f, 0, 0, 1f, 0, 0, 0 },
        };
        for (int b = 0; b < 3; b++)
            for (int k = 0; k < 4; k++) s.BindPoses[b * 16 + k * 5] = 1f;
        s.BindPoses[1 * 16 + 11] = -0.04f;
        s.Submeshes.Add(new[] { 0, 1, 2 });
        s.Submeshes.Add(new[] { 1, 3, 2 });
        return s;
    }

    static string S(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder("\"");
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
                    if (c < 0x20 || c > 0x7e) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}
