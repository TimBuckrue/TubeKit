// The offline .NET side of the Import tests: src\Import\Backend\ImportFiles.cs (Unity-free) reads the files the Python
// converter wrote. test_dotnet.py writes the files and a cases.txt, runs this, and compares the lines.
//   ImportFilesTest <folder>
// cases.txt lines:  tex <file>  |  cube <file>  |  mesh <file> <v> <i> <flags> <first,count;...>  |  path <relative>
//                   |  origin <folder>  |  sections <v> <flags> <i>
// Output, one line per case: "ok <what> <details>" or "bad <what> <reason>".
using System;
using System.IO;
using System.Linq;
using TubeKit.Backend;

static class ImportFilesTest
{
    static int Main(string[] args)
    {
        string dir = args[0];
        foreach (var line in File.ReadAllLines(Path.Combine(dir, "cases.txt")))
        {
            var p = line.Split(' ');
            if (p.Length == 0 || p[0].Length == 0) continue;
            try { Console.WriteLine(Run(dir, p)); }
            catch (Exception e) { Console.WriteLine($"crash {line} {e.GetType().Name}: {e.Message}"); }
        }
        return 0;
    }

    static string Run(string dir, string[] p)
    {
        switch (p[0])
        {
            case "tex":
            {
                var b = File.ReadAllBytes(Path.Combine(dir, p[1]));
                return ImportFiles.ReadTexture(b, out var h, out var why)
                    ? $"ok {p[1]} {h.Width}x{h.Height} {h.Format} {h.Mips} {h.Linear} {h.DataLength} {h.DataOffset}"
                    : $"bad {p[1]} {why}";
            }
            case "cube":
            {
                var b = File.ReadAllBytes(Path.Combine(dir, p[1]));
                return ImportFiles.ReadCubemap(b, out var h, out var why)
                    ? $"ok {p[1]} {h.Size} {h.Format} {h.Mips} {h.FaceBytes}"
                    : $"bad {p[1]} {why}";
            }
            case "mesh":
            {
                var b = File.ReadAllBytes(Path.Combine(dir, p[1]));
                int v = int.Parse(p[2]), i = int.Parse(p[3]), flags = int.Parse(p[4]);
                var subs = p[5].Split(';').Select(s => s.Split(',').Select(int.Parse).ToArray()).ToArray();
                return ImportFiles.CheckMesh(b, 0, b.Length, v, i, flags, subs, out var s, out var why)
                    ? $"ok {p[1]} {s.Normals} {s.Tangents} {s.Uv0} {s.Uv1} {s.Colors} {s.Indices} {s.Length}"
                    : $"bad {p[1]} {why}";
            }
            case "sections":
            {
                var s = ImportFiles.Sections(int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3]));
                return $"ok sections {s.Normals} {s.Tangents} {s.Uv0} {s.Uv1} {s.Colors} {s.Indices} {s.Length}";
            }
            case "path":
            {
                var full = ImportFiles.InFolder(dir, p[1], out var why);
                return full != null ? $"ok path {Path.GetRelativePath(dir, full).Replace('\\', '/')}" : $"bad path {why}";
            }
            case "origin":
            {
                bool has = ImportFiles.ReadOrigin(Path.Combine(dir, p[1]), out bool ship, out string reason);
                return $"ok origin {has} {ship} {(reason ?? "").Length > 0}";
            }
            case "read":
            {
                var b = ImportFiles.Read(dir, p[1], out var why);
                return b != null ? $"ok read {b.Length}" : $"bad read {why}";
            }
            default:
                return "bad unknown case " + p[0];
        }
    }
}
