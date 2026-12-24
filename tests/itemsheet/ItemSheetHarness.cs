// The offline harness of the item sheet: compiled on .NET by tests\itemsheet\test_itemsheet.py with the Unity package's
// reader (Editor\Model\ItemSheet.cs), the hand sheet's reader for the mesh files (Editor\Model\HandSheet.cs and
// HandJoints), and the shared JSON reader. Each command prints one JSON line per case.
//
//   ItemSheetHarness read <file>...       each file read by its kind (itemsheet.json, .item.json, .itemmesh):
//                                         {"file", "error", "errorPath", "digest": [lines]}
//   ItemSheetHarness check <file.item.json> each renderer's entry against its .itemmesh beside it: {"renderer", "error", "errorPath"}
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Unity.Editor;

static class ItemSheetHarness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 2) { Console.Error.WriteLine("usage: ItemSheetHarness read <file>... | check <file.item.json>"); return 2; }
        switch (args[0])
        {
            case "read":
                foreach (var f in args.Skip(1)) Console.WriteLine(Read(f));
                return 0;
            case "check":
                foreach (var line in Check(args[1])) Console.WriteLine(line);
                return 0;
        }
        return 2;
    }

    static string Read(string file)
    {
        string error, path;
        List<string> digest = null;
        string low = file.ToLowerInvariant();
        if (low.EndsWith(".itemmesh"))
        {
            var r = HandSheetReader.ReadMeshFile(file);
            error = r.Error; path = r.ErrorPath;
            if (r.Value != null) digest = new List<string> { "mesh " + (r.Value.Left != null ? r.Value.Left.Vertices : 0) };
        }
        else if (low.EndsWith(".item.json"))
        {
            var r = ItemSheetReader.ReadFile(file);
            error = r.Error; path = r.ErrorPath;
            if (r.Value != null) digest = Digest(r.Value);
        }
        else
        {
            var r = ItemSheetReader.ReadRunFile(file);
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
        var r = ItemSheetReader.ReadFile(file);
        if (r.Value == null) { yield return "{\"renderer\": null, \"error\": " + S(r.Error) + ", \"errorPath\": " + S(r.ErrorPath) + "}"; yield break; }
        for (int i = 0; i < r.Value.Renderers.Count; i++)
        {
            var mesh = HandSheetReader.ReadMeshFile(Path.Combine(Path.GetDirectoryName(file), r.Value.Renderers[i].File));
            string error, path;
            if (mesh.Value == null) { error = r.Value.Renderers[i].File + ": " + mesh.Error; path = mesh.ErrorPath; }
            else error = ItemSheetReader.CheckRenderer(r.Value, i, mesh.Value, out path);
            yield return "{\"renderer\": " + i + ", \"error\": " + S(error) + ", \"errorPath\": " + S(path) + "}";
        }
    }

    static List<string> Digest(ItemSheetRun s)
    {
        var o = new List<string> { "run " + s.Version + " " + s.MinReader + " " + T(s.TubeKit) + " " + T(s.Retubed) + " " + T(s.Game) + " " + T(s.UnityVersion) + " " + T(s.Written) };
        foreach (var i in s.Items) o.Add("item " + i.Id + " " + T(i.ContentId) + " " + i.Name + " " + i.File);
        foreach (var p in s.Problems) o.Add("problem " + p);
        return o;
    }

    static List<string> Digest(ItemSheet s)
    {
        var o = new List<string> { "item " + s.Version + " " + s.MinReader + " " + s.Id + " " + s.ContentId + " " + s.Name + " " + T(s.TubeKit) + " " + T(s.Retubed)
                                   + " " + T(s.Game) + " " + T(s.UnityVersion) + " " + T(s.Written) };
        foreach (var x in s.Objects)
            o.Add("object " + x.Path + "|" + x.Name + " " + T(x.Parent) + " " + x.ParentIndex + " " + V(x.Pos) + V(x.Rot) + V(x.Scale) + " " + B(x.Active) + B(x.Item));
        foreach (var r in s.Renderers)
            o.Add("renderer " + r.Path + " " + r.Object + " " + r.File + " " + T(r.Mesh) + " " + B(r.Skinned) + B(r.Enabled) + " " + r.Vertices + " " + r.Triangles + " "
                  + r.Submeshes + " [" + string.Join(" ", r.Materials.Select(T)) + "] " + B(r.Own));
        foreach (var m in s.Materials)
            o.Add("material " + m.Name + " " + T(m.Shader) + " " + T(m.Texture) + " " + (m.Size == null ? "-" : m.Size[0] + "x" + m.Size[1]) + " " + T(m.BaseMap) + " "
                  + (m.Color == null ? "-" : V(m.Color)) + " " + B(m.Standard));
        o.Add("own [" + string.Join(" ", s.OwnMaterials()) + "]");
        o.Add("parts [" + string.Join(" ", s.PartPaths().Select(p => p.Length == 0 ? "(whole)" : p)) + "]");
        foreach (var p in s.Problems) o.Add("problem " + p);
        return o;
    }

    static string T(string s) => s ?? "-";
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
