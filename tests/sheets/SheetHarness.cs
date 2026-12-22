// The offline harness of the template sheets: compiled on .NET by tests\sheets\test_sheets.py with the Unity package's
// reader (Editor\Model\TemplateSheet.cs and the shared JSON reader) and the game side's writer
// (src\Testing\Backend\TemplateSheetFile.cs). Each command prints one JSON line per case.
//
//   SheetHarness read <file>...     each sheet read: {"file", "error", "errorPath", "digest": [lines]}
//   SheetHarness write <folder>     sheets written by the game side's writer, and a run file: {"files": [...]}
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;

static class SheetHarness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 2) { Console.Error.WriteLine("usage: SheetHarness read <file>... | write <folder>"); return 2; }
        switch (args[0])
        {
            case "read":
                foreach (var f in args.Skip(1)) Console.WriteLine(Read(f));
                return 0;
            case "write":
                Console.WriteLine(Write(args[1]));
                return 0;
        }
        return 2;
    }

    static string Read(string file)
    {
        var r = TemplateSheetReader.ReadFile(file);
        var sb = new StringBuilder("{\"file\": ").Append(S(file)).Append(", \"error\": ").Append(S(r.Error))
            .Append(", \"errorPath\": ").Append(S(r.ErrorPath)).Append(", \"digest\": [");
        if (r.Sheet != null) sb.Append(string.Join(", ", Digest(r.Sheet).Select(S)));
        return sb.Append("]}").ToString();
    }

    // ------------------------------------------------------------------------------------------------ the digest
    // the same text as test_sheets.py's digest, from the C# reader's sheet
    static List<string> Digest(TemplateSheet s)
    {
        var d = new List<string>
        {
            $"sheet {s.Version} {s.MinReader} {s.Id} {s.ContentId} {s.Kind} {s.Name} {T(s.TubeKit)} {T(s.Retubed)} {T(s.Game)} {T(s.UnityVersion)} {T(s.Written)}",
        };
        foreach (var o in s.Objects)
        {
            d.Add($"object {o.Path}|{o.Name}|{T(o.Parent)} {V(o.Pos)} {V(o.Rot)} {V(o.Scale)} {B(o.Active)}{B(o.Drawn)}{B(o.ByName)} {Box(o.Box)}");
            foreach (var c in o.Colliders)
                d.Add($"collider {c.Shape} {V(c.Center)} {(c.Size == null ? "-" : V(c.Size))} {N(c.Radius)} {N(c.Height)} {c.Axis} {Box(c.Box)} {B(c.Convex)}{B(c.Trigger)}{B(c.Enabled)}");
        }
        foreach (var kv in s.Roles) d.Add($"role {kv.Key} {kv.Value}");
        foreach (var kv in s.Points) d.Add($"point {kv.Key} {T(kv.Value.Path)} {V(kv.Value.Pos)} {V(kv.Value.Rot)} {B(kv.Value.Bindable)}");
        foreach (var kv in s.Values) d.Add($"value {kv.Key} {D(kv.Value)}");
        if (s.Firearm != null)
        {
            var f = s.Firearm;
            d.Add($"firearm {T(f.Class)} {T(f.Action)} {T(f.Kind)} {L(f.FireModes)} {L(f.Calibers)} {L(f.Fits)} {L(f.ActionMoves)} {L(f.MuzzleMoves)}");
        }
        if (s.Magazine != null)
        {
            var m = s.Magazine;
            d.Add($"magazine {T(m.Fit)} {L(m.Calibers)} {T(m.Container)} {T(m.Arrangement)} {m.Containers} {Place(m.TopRound)} {Place(m.PerRound)} {T(m.Follower)} {T(m.Spring)} {L(m.ShownRounds)}");
            for (int i = 0; i < m.Stacks.Count; i++) d.Add($"stack {i} " + string.Join(" ", m.Stacks[i].Select(Place)));
        }
        if (s.Round != null)
        {
            var r = s.Round;
            d.Add($"round {T(r.Caliber)} {T(r.Projectile)} {L(r.Live)} {L(r.Spent)} {Box(r.LiveBox)} {Box(r.SpentBox)} {D(r.PressurePsi)} {D(r.RecoilMultiplier)} {D(r.DamageMultiplier)} {D(r.DragMultiplier)}");
        }
        foreach (var p in s.Problems) d.Add("problem " + p);
        return d;
    }

    static string T(string s) => s ?? "-";
    static string B(bool b) => b ? "1" : "0";
    static string L(List<string> a) => "[" + string.Join(" ", a) + "]";

    static string N(float f) => D((double)f);

    static string D(double? x)
    {
        if (x == null) return "null";
        double v = Math.Round(x.Value, 5);
        return v == 0 ? "0" : v.ToString("0.#####", CultureInfo.InvariantCulture);
    }

    static string V(float[] a) => "(" + string.Join(" ", a.Select(N)) + ")";
    static string Box(TemplateSheetBox b) => b == null ? "-" : "box " + V(b.Center) + " " + V(b.Size);
    static string Place(TemplateSheetPoint p) => p == null ? "-" : "place " + V(p.Pos) + " " + V(p.Rot);

    // ------------------------------------------------------------------------------------------------ the writer
    // sheets of each kind written by the game side's writer: text that needs escaping, NaN values, a place with no object
    static string Write(string folder)
    {
        Directory.CreateDirectory(folder);
        var files = new List<string>();

        var gun = new TemplateSheetFile("0.2.0", "0.2.15", "v000000", "6000.3.3f1")
        { Id = "WrittenGun", ContentId = "extref://footlong.base/WrittenGun", Kind = "firearm", Name = "A \"quoted\" gun\nwith a line break", Written = "2026-12-16T00:00:00Z" };
        gun.Objects.Add(new SheetObject { Name = "WrittenGun", Path = "", Parent = null });
        var slide = new SheetObject { Name = "Slide", Path = "Slide", Parent = "", Pos = new[] { 0f, 0.03f, 0.0125f }, Drawn = true, Box = new SheetBox { Center = new[] { 0f, 0f, 0f }, Size = new[] { 0.026f, 0.03f, 0.19f } } };
        slide.Colliders.Add(new SheetCollider { Shape = "box", Center = new[] { 0f, 0.01f, 0f }, Size = new[] { 0.02f, 0.02f, 0.2f } });
        slide.Colliders.Add(new SheetCollider { Shape = "capsule", Radius = 0.01f, Height = 0.05f, Axis = 2, Trigger = true });
        slide.Colliders.Add(new SheetCollider { Shape = "sphere", Radius = 0.004f, Enabled = false });
        slide.Colliders.Add(new SheetCollider { Shape = "mesh", MeshBox = new SheetBox { Size = new[] { 0.01f, 0.01f, 0.01f } }, Convex = true });
        slide.Colliders.Add(new SheetCollider { Shape = "mesh" });
        gun.Objects.Add(slide);
        gun.Objects.Add(new SheetObject { Name = "Slide", Path = "Slide/Slide", Parent = "Slide", Rot = new[] { 0f, 0.7071068f, 0f, 0.7071068f }, Scale = new[] { 2f, 1f, 1f }, Active = false, ByName = false });
        gun.Objects.Add(new SheetObject { Name = "_Muzzle", Path = "_Muzzle", Parent = "", Pos = new[] { 0f, 0.03f, 0.1f } });
        gun.Role("frame", "");
        gun.Role("slide", "Slide");
        gun.Role("slide", "_Muzzle");                 // a role given twice keeps its first object
        gun.Point("muzzle", new SheetPoint { Path = "_Muzzle", Pos = new[] { 0f, 0.03f, 0.1f }, Bindable = true });
        gun.Point("well", new SheetPoint { Path = null, Pos = new[] { 0f, -0.03f, -0.03f } });
        gun.Value("mass", 0.7);
        gun.Value("firearm.slideTravel", 0.0300000011920929);
        gun.Value("firearm.recoilFactor", double.NaN);
        gun.Value("mass", 0.68);                     // set again: replaced in place
        gun.Firearm = new SheetFirearm { Class = "SelfLoadingFirearm", Action = null, ActionKind = "selfLoading" };
        gun.Firearm.FireModes.AddRange(new[] { "Safe", "SemiAuto" });
        gun.Firearm.Calibers.Add("extref://footlong.base/RoundType_Sample9");
        gun.Firearm.ActionMoves.AddRange(new[] { "Slide", "_Muzzle" });
        gun.Firearm.MuzzleMoves.Add("_Muzzle");
        gun.Problem("the role hammer could not be read (a test: \\ and \u2028)");
        files.Add(Put(folder, gun));

        var mag = new TemplateSheetFile("0.2.0", "0.2.15", "v000000", "6000.3.3f1")
        { Id = "WrittenMag", ContentId = "extref://footlong.base/WrittenMag", Kind = "magazine", Name = "", Written = "2026-12-16T00:00:00Z" };
        mag.Objects.Add(new SheetObject { Name = "WrittenMag", Path = "", Parent = null });
        mag.Objects.Add(new SheetObject { Name = "Follower", Path = "Follower", Parent = "", Pos = new[] { 0f, 0.02f, 0f }, Drawn = true });
        mag.Value("magazine.capacity", 33);
        mag.Value("magazine.stack.curveRadius", double.NaN);
        mag.Magazine = new SheetMagazine { Fit = "extref://footlong.base/RC_Sample", Container = "Magazine", Arrangement = "DoubleColumnSingleFeed", Containers = 2, Follower = "Follower", Spring = null };
        mag.Magazine.TopRound = new SheetPoint { Pos = new[] { 0f, 0.024f, -0.013f }, Rot = new[] { -0.1564345f, 0f, 0f, 0.9876883f } };
        mag.Objects.Add(new SheetObject { Name = "Dummy", Path = "Follower/Dummy", Parent = "Follower", Drawn = true });
        mag.Magazine.ShownRounds.Add("Follower/Dummy");
        mag.Magazine.Stacks.Add(new List<SheetPoint> { new SheetPoint { Pos = new[] { 0f, 0.024f, -0.013f } }, new SheetPoint { Pos = new[] { 0.004f, 0.016f, -0.013f } } });
        mag.Magazine.Stacks.Add(new List<SheetPoint>());
        mag.Magazine.PerRound = new SheetPoint { Pos = new[] { 0f, -0.001f, 0f }, Rot = new[] { 0.0436194f, 0f, 0f, 0.9990482f } };
        files.Add(Put(folder, mag));

        var round = new TemplateSheetFile(null, null, null, null)
        { Id = "WrittenRound", ContentId = "extref://footlong.base/WrittenRound", Kind = "round", Name = "Round", Written = "2026-12-16T00:00:00Z" };
        round.Objects.Add(new SheetObject { Name = "WrittenRound", Path = "", Parent = null });
        round.Objects.Add(new SheetObject { Name = "Live", Path = "Live", Parent = "", Drawn = true, Box = new SheetBox { Center = new[] { 0f, 0f, 0.0125f }, Size = new[] { 0.01f, 0.01f, 0.025f } } });
        round.Value("round.velocity", 344.0961);
        round.Value("round.projectiles", 1);
        round.Round = new SheetRound { Caliber = "extref://footlong.base/RoundType_Sample9", Projectile = null, LiveBox = new SheetBox { Center = new[] { 0f, 0f, 0.0125f }, Size = new[] { 0.01f, 0.01f, 0.025f } }, SpentBox = null, PressurePsi = 21664.62, RecoilMultiplier = 1 };
        round.Round.Live.Add("Live");
        files.Add(Put(folder, round));

        var run = new TemplateSheetRun("0.2.0", "0.2.15", "v000000", "6000.3.3f1");
        run.Asked.AddRange(new[] { "WrittenGun", "WrittenMag", "WrittenRound", "Nope" });
        run.Sheet("WrittenGun", "firearm", "WrittenGun.template.json");
        run.Sheet("WrittenMag", "magazine", "WrittenMag.template.json");
        run.Sheet("WrittenRound", "round", "WrittenRound.template.json");
        run.Problem("Nope", "the game has no item Nope. Name a game item's ID as the template");
        run.Write(Path.Combine(folder, TemplateSheetRun.FileName));

        var stems = string.Join(", ", new[] { "G17Gen3", "extref://footlong.base/M4A1", "a b:c", "..", "" }.Select(x => S(TemplateSheetFile.FileStem(x))));
        return "{\"files\": [" + string.Join(", ", files.Select(S)) + "], \"stems\": [" + stems + "], \"tmpLeft\": " +
               (Directory.GetFiles(folder, "*.tmp").Length > 0 ? "true" : "false") + "}";
    }

    static string Put(string folder, TemplateSheetFile f)
    {
        string path = Path.Combine(folder, TemplateSheetFile.FileStem(f.Id) + TemplateSheetFile.Suffix);
        if (!f.Write(path)) throw new IOException("not written: " + path);
        return path;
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
