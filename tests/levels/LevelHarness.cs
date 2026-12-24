// The offline harness of the level file: compiled on .NET with LevelReader.cs, the level features' shared files, and the
// Items module's Unity-free reader files by tests\levels\test_levels.py, which compares its output with the vectors'
// expectations and with the Python reference validator (python\tubekit_py\levelpkg.py).
//
//   LevelHarness <folder>...      one JSON line per vector folder (items.json and levels.json in it)
//   LevelHarness --features       one JSON line: the features in their order, with what MinReader and Budget say of
//                                 a few made-up levels
//   LevelHarness --files <folder> one JSON line: what LevelFiles reads of the folder for a list of good and bad paths
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;

static class LevelHarness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length == 1 && args[0] == "--features")
        {
            Console.WriteLine(Features());
            return 0;
        }
        if (args.Length == 2 && args[0] == "--files")
        {
            Console.WriteLine(FilesRead(args[1]));
            return 0;
        }
        foreach (var f in args) Console.WriteLine(Folder(f));
        return 0;
    }

    /// <summary>the features in their order, minReader of an empty level list, and the budget's sentences for made-up totals</summary>
    static string Features()
    {
        var sb = new StringBuilder("{\"features\":[");
        sb.Append(string.Join(",", LevelFeatureList.All.Select(f => "[" + S(f.Name) + "," + f.Order.ToString(CultureInfo.InvariantCulture) + "]")));
        sb.Append("],\"minReaderNone\":").Append(LevelFeatureList.MinReader(new LvlLevel[0]));
        var b = new LevelBudget();
        b.Add(LevelBudget.Kind.Memory, 700L * 1024 * 1024, "lightmaps");
        b.Add(LevelBudget.Kind.Memory, 400L * 1024 * 1024, "meshes");
        b.Add(LevelBudget.Kind.Triangles, 2900000, "meshes");
        b.Add(LevelBudget.Kind.LoadTime, 12500, "reflection probes");
        b.Add(LevelBudget.Kind.LoadTime, -5, "nothing");
        sb.Append(",\"budget\":[").Append(string.Join(",", b.Over().Select(S))).Append("]");
        sb.Append(",\"memory\":").Append(b.Total(LevelBudget.Kind.Memory).ToString(CultureInfo.InvariantCulture));
        return sb.Append("}").ToString();
    }

    /// <summary>a feature's own files read from the folder (LevelFiles), with paths a hostile package might give</summary>
    static string FilesRead(string folder)
    {
        var paths = new[] { "light/good.bin", "missing.bin", "../outside.bin", "light/../../outside.bin", "..\\outside.bin",
                            "C:/Windows/win.ini", "/etc/passwd", "light\\good.bin", "light//good.bin", "./light/good.bin" };
        var read = LevelFiles.Start(folder, paths);
        var files = read.Task.Result;
        var none = LevelFiles.Start(null, paths).Task.Result;
        var sb = new StringBuilder("{\"read\":[");
        sb.Append(string.Join(",", files.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(S)));
        sb.Append("],\"problems\":[").Append(string.Join(",", read.Problems().Select(S))).Append("]");
        sb.Append(",\"codeLevel\":").Append(none.Count.ToString(CultureInfo.InvariantCulture));
        return sb.Append("}").ToString();
    }

    static string Folder(string folder)
    {
        Func<string, long> size = rel =>
        {
            var p = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? new FileInfo(p).Length : -1;
        };
        var items = PackageReader.Read(File.ReadAllText(Path.Combine(folder, "items.json")), size);
        var doc = LevelReader.Read(File.ReadAllText(Path.Combine(folder, "levels.json")), items, size);
        var sb = new StringBuilder("{");
        sb.Append("\"name\":").Append(S(Path.GetFileName(folder.TrimEnd('\\', '/'))));
        sb.Append(",\"error\":").Append(S(doc.Error));
        sb.Append(",\"errorPath\":").Append(S(doc.ErrorPath));
        sb.Append(",\"version\":").Append(doc.Version);
        sb.Append(",\"levels\":[").Append(string.Join(",", doc.Levels.Select(l => S(l.Id)))).Append("]");
        sb.Append(",\"skipped\":[").Append(string.Join(",", doc.Skipped.Select(kv => "[" + S(kv.Key) + "," + S(kv.Value) + "]"))).Append("]");
        sb.Append(",\"warnings\":[").Append(string.Join(",", doc.Warnings.Select(S))).Append("]");
        sb.Append(",\"digest\":[").Append(string.Join(",", doc.Levels.Select(l => S(Digest(l))))).Append("]");
        return sb.Append("}").ToString();
    }

    /// <summary>everything read of a level, defaults included, as one text: the Python side writes the same</summary>
    static string Digest(LvlLevel l)
    {
        var parts = new List<string>
        {
            l.Id, l.Name, l.Description, l.GridDescription, l.ContentId ?? "-", l.SceneGuid ?? "-", l.Picture ?? "-", B(l.PictureMissing),
            V(l.SpawnPos), V(l.SpawnRot), l.VendoPos != null ? V(l.VendoPos) + " " + V(l.VendoRot) : "-", N(l.DrawDistance), B(l.ReturnToHub),
            (l.Tail ?? "-") + " " + (l.Reverb ?? "-") + " " + (l.Ambience ?? "-"),
            l.Sky != null ? V(l.Sky) : "-", l.Ambient != null ? V(l.Ambient) + " " + N(l.AmbientIntensity) : "-",
            l.FogColor != null ? V(l.FogColor) + " " + N(l.FogDensity) : "-", l.Surface ?? "-",
        };
        foreach (var n in l.Nodes)
        {
            var cols = string.Join(";", n.Colliders.Select(c => c.Shape + " " + V(c.Center) + " " + (c.Size != null ? V(c.Size) : "-") + " " + N(c.Radius) + " "
                                                                 + N(c.Height) + " " + c.Axis + " " + (c.Mesh.HasValue ? c.Mesh.Value.ToString(CultureInfo.InvariantCulture) : "-")));
            var lt = n.Light == null ? "-" : n.Light.Type + " " + V(n.Light.Color) + " " + N(n.Light.Intensity) + " " + N(n.Light.Range) + " " + N(n.Light.SpotAngle) + " "
                                              + (n.Light.InnerAngle.HasValue ? N(n.Light.InnerAngle.Value) : "-");
            parts.Add("node " + n.Name + " " + (n.Parent.HasValue ? n.Parent.Value.ToString(CultureInfo.InvariantCulture) : "-") + " " + V(n.Pos) + " " + V(n.Rot) + " " + V(n.Scale)
                      + " " + (n.Mesh.HasValue ? n.Mesh.Value.ToString(CultureInfo.InvariantCulture) : "-") + " " + (n.Primitive ?? "-") + " [" + string.Join(" ", n.Materials) + "] "
                      + B(n.CastShadows) + " " + (n.Surface ?? "-") + " {" + cols + "} " + lt);
            foreach (var f in LevelFeatureList.All)
            {
                var d = f.DigestNode(n);
                if (d != null) parts.Add("  " + f.Name + " " + d);
            }
        }
        foreach (var f in LevelFeatureList.All)
        {
            var d = f.Digest(l);
            if (d != null) parts.Add(f.Name + " " + d);
        }
        return string.Join("\n", parts);
    }

    static string B(bool b) => b ? "1" : "0";

    static string N(float f)
    {
        double v = Math.Round((double)f, 5);
        return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
    }

    static string V(float[] a) => "(" + string.Join(" ", a.Select(N)) + ")";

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
                    if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                    break;
            }
        }
        return sb.Append('"').ToString();
    }
}
