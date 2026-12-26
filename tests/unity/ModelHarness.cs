// The offline harness of the Unity package's Model folder: compiled on .NET by tests\unity\test_unity_model.py with the
// Unity-free files (Editor\Model\PackageWriter.cs, PkgCompare.cs, MeshBytes.cs, TextureBytes.cs, TemplateModel.cs) and the shared reader
// copies in Editor\Shared. Each command prints one JSON line per case.
//
//   ModelHarness roundtrip <out folder> <items.json>...   read, write, read again, compare; the written text is kept
//   ModelHarness strings                                  the writer's escaping of hard text
//   ModelHarness mesh <cases.json>                        the mesh byte core against the converter's bytes
//   ModelHarness wav                                      16-bit WAV files through the shared WAV reader
//   ModelHarness texture                                  the texture header and the mip chain
//   ModelHarness templates <items.json>...                TemplateModel against the reader: versions, unused definitions,
//                                                         the canonical order, and then one line on references
//   ModelHarness hands <vector items.json> <test mod items.json> <handitem.json>
//                                                         HandShapeModel: what is written, the canonical order, and how a
//                                                         hand sheet's grab points and blend IDs are found; one line per case
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;
using TubeKit.Unity.Editor;

static class ModelHarness
{
    const float Tolerance = 1e-6f;

    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 1) { Console.Error.WriteLine("usage: ModelHarness roundtrip|strings|mesh|wav|texture ..."); return 2; }
        switch (args[0])
        {
            case "roundtrip": for (int k = 2; k < args.Length; k++) Console.WriteLine(RoundTrip(args[1], args[k], k - 2)); return 0;
            case "strings": Console.WriteLine(Strings()); return 0;
            case "mesh": Mesh(args[1]); return 0;
            case "wav": Wav(); return 0;
            case "texture": Texture(); return 0;
            case "templates":
                for (int k = 1; k < args.Length; k++) Console.WriteLine(Templates(args[k]));
                Console.WriteLine(Refs());
                return 0;
            case "hands": Hands(args[1], args[2], args[3]); return 0;
            case "numbers":
                // each float (given as its 32 bits in hex) as the package writer writes it, one per line
                for (int k = 1; k < args.Length; k++)
                    Console.WriteLine(JsonOut.Float(BitConverter.Int32BitsToSingle(int.Parse(args[k], System.Globalization.NumberStyles.HexNumber))));
                return 0;
        }
        return 2;
    }

    static string RoundTrip(string outDir, string file, int n)
    {
        string text = File.ReadAllText(file, Encoding.UTF8);
        var a = PackageReader.Read(text, null);
        var o = new StringBuilder("{\"file\":" + S(file) + ",\"error\":" + S(a.Error));
        if (a.Error == null)
        {
            string json = PackageWriter.ToJson(a);
            string outFile = Path.Combine(outDir, n + ".json");
            File.WriteAllText(outFile, json, new UTF8Encoding(false));
            var b = PackageReader.Read(json, null);
            var diffs = b.Error != null ? new List<string> { "second read: " + b.Error } : PkgCompare.Diff(a, b, Tolerance);
            // writing what was read back gives the same text
            bool stable = b.Error == null && PackageWriter.ToJson(b) == json;
            o.Append(",\"out\":").Append(S(outFile));
            o.Append(",\"diffs\":[").Append(string.Join(",", diffs.Select(S))).Append("]");
            o.Append(",\"stable\":").Append(stable ? "true" : "false");
            o.Append(",\"items\":").Append(a.Items.Count);
            // a change is seen: one value moved must give a difference with its path
            if (a.Items.Count > 0)
            {
                var c = PackageReader.Read(json, null);
                c.Items[0].Mass += 1f;
                var d = PkgCompare.Diff(a, c, Tolerance);
                o.Append(",\"seen\":").Append(S(d.Count == 1 ? d[0] : string.Join(" | ", d)));
            }
        }
        return o.Append("}").ToString();
    }

    // ------------------------------------------------------------------------------------------ TemplateModel
    static string Templates(string file)
    {
        string text = File.ReadAllText(file, Encoding.UTF8);
        var a = PackageReader.Read(text, null);
        var o = new StringBuilder("{\"file\":" + S(file) + ",\"error\":" + S(a.Error));
        if (a.Error != null) return o.Append("}").ToString();

        // the unused definitions in the reader's own words
        var reader = a.Warnings.Where(w => w.StartsWith("definitions[", StringComparison.Ordinal)).ToList();
        var mine = TemplateModel.UnusedDefinitions(a).Select(TemplateModel.ReaderWarning).ToList();
        o.Append(",\"unusedSame\":").Append(reader.SequenceEqual(mine) ? "true" : "false");
        o.Append(",\"unused\":").Append(mine.Count);

        // the least version the content needs, and the package still reads the same with it
        bool v2 = a.Definitions.Count > 0 || a.Items.Any(i => TemplateModel.IsTemplateKind(i.Kind));
        var b = PackageReader.Read(text, null);
        TemplateModel.SetVersion(b);
        o.Append(",\"version\":").Append(b.Version).Append(",\"minReader\":").Append(b.MinReader);
        // format 4, written out here rather than through TemplateModel.NeedsFormatFour, so a field the model forgets fails
        bool v4 = a.Items.Any(i => (i.Magazine != null && i.Magazine.Stack != null && i.Magazine.Stack.TopSteps != null)
                                   || (i.Firearm != null && (i.Firearm.Rails.Count > 0 || i.Firearm.Points.ContainsKey("wellEntry"))));
        // format 5, the hub block
        bool v5 = a.Items.Any(i => i.Hub != null);
        // format 6, a node's laser, sight, scope, or mount, or a mountType definition, which also needs minReader 6
        bool mountTypes = a.Definitions.Any(d => d.Kind == "mountType");
        bool v6 = mountTypes || a.Items.Any(i => i.Nodes.Any(n => n.Laser != null || n.Reflex != null || n.Scope != null || n.Mount != null));
        // format 7, a glove
        bool v7 = a.Items.Any(i => i.Kind == "gloves");
        // format 8, a skin or a game part, which also needs minReader 8, or a gun's muzzle mounts or hands or a node's mount cover
        bool parts = a.Items.Any(i => i.Nodes.Any(n => n.GamePart != null));
        bool muzzle = a.Items.Any(i => (i.Firearm != null && (i.Firearm.MuzzleMounts != null || i.Firearm.MuzzleThreadLength.HasValue || (i.Firearm.Hands != null && i.Firearm.Hands.Count > 0) || i.Firearm.Parts.Any(p => p.Motion != null))) || i.Nodes.Any(n => n.MountCover != null));
        bool v8 = parts || muzzle || a.Skins.Count > 0;
        // format 9, a material's lit, vertexColors, decal, or particle
        bool v9 = a.Materials.Any(m => m.Lit || m.VertexColors != 0f || m.Decal.HasValue || m.Particle != null)
                  || a.Items.Any(i => i.Magazine?.Stack != null && (i.Magazine.Stack.Lean.HasValue
                                      || (i.Magazine.Stack.TopAnyFit && (i.Magazine.Stack.TopPos != null || i.Magazine.Stack.TopRot != null) && !(i.Magazine.Fit ?? "").StartsWith("own:"))));
        // format 10, a melee weapon
        bool v10 = a.Items.Any(i => i.Kind == "melee" || i.Kind == "muzzleDevice");
        int least = v10 ? 10 : v9 ? 9 : v8 ? 8 : v7 ? 7 : v6 ? 6 : v5 ? 5 : v4 ? 4 : a.Items.Any(i => i.HandShapes.Count > 0) ? 3 : v2 ? 2 : 1;
        int minReader = parts ? 8 : mountTypes ? 6 : a.Definitions.Count > 0 ? 2 : 1;
        o.Append(",\"versionRight\":").Append(b.Version == least && b.MinReader == minReader ? "true" : "false");
        var c = PackageReader.Read(PackageWriter.ToJson(b), null);
        b.Version = a.Version;
        b.MinReader = a.MinReader;
        var vd = c.Error != null ? new List<string> { c.Error } : PkgCompare.Diff(b, Restore(c, a), Tolerance);
        o.Append(",\"versionDiffs\":[").Append(string.Join(",", vd.Select(S))).Append("]");

        // the canonical order: meshes numbered from 0, every reference to one, the same twice, and it reads back
        var d = PackageReader.Read(text, null);
        TemplateModel.Canonical(d);
        bool numbered = true;
        for (int k = 0; k < d.Meshes.Count; k++) if (d.Meshes[k].Id != k || d.Meshes[k].Off != 0) numbered = false;
        bool refs = d.Items.All(it => it.Nodes.All(n => (!n.Mesh.HasValue || d.Mesh(n.Mesh.Value) != null)
                                                        && n.Materials.All(m => d.Material(m) != null)
                                                        && n.Colliders.All(x => !x.Mesh.HasValue || d.Mesh(x.Mesh.Value) != null)));
        var e = PackageReader.Read(text, null);
        TemplateModel.Canonical(e);
        TemplateModel.Canonical(e);
        var again = PkgCompare.Diff(d, e, 0f);
        var f = PackageReader.Read(PackageWriter.ToJson(d), null);
        if (f.Error == null) TemplateModel.Canonical(f);
        var back = f.Error != null ? new List<string> { f.Error } : PkgCompare.Diff(d, f, Tolerance);
        o.Append(",\"numbered\":").Append(numbered ? "true" : "false");
        o.Append(",\"refs\":").Append(refs ? "true" : "false");
        o.Append(",\"idempotent\":[").Append(string.Join(",", again.Select(S))).Append("]");
        o.Append(",\"canonicalReads\":[").Append(string.Join(",", back.Select(S))).Append("]");
        o.Append(",\"meshesUsed\":").Append(d.Meshes.Count);
        return o.Append("}").ToString();
    }

    // ------------------------------------------------------------------------------------------ HandShapeModel
    static void Case(string name, bool ok, string got = null) =>
        Console.WriteLine("{\"case\":" + S(name) + ",\"ok\":" + (ok ? "true" : "false") + ",\"got\":" + S(got) + "}");

    static float[] Turn(double degrees, int axis, double sign = 1)
    {
        double h = degrees * Math.PI / 360.0;
        var q = new float[] { 0, 0, 0, (float)(Math.Cos(h) * sign) };
        q[axis] = (float)(Math.Sin(h) * sign);
        return q;
    }

    static PkgHand Hand(string b, params (string, float[])[] joints)
    {
        var h = new PkgHand { Base = b };
        foreach (var (n, q) in joints) h.Joints.Add(new KeyValuePair<string, float[]>(n, q));
        return h;
    }

    static string Names(PkgHand h) => h == null ? "null" : string.Join(",", h.Joints.Select(kv => kv.Key)) + (h.HasWrist ? "+wrist" : "");

    static void Hands(string vectorFile, string modFile, string handItemFile)
    {
        var id = new float[] { 0, 0, 0, 1 };

        // what is written
        var h1 = HandShapeModel.Clean(Hand("game", ("middle2", Turn(5, 2)), ("index2", (float[])id.Clone()), ("little2", Turn(0.001, 2))), true);
        Case("identity joints are left out, the rest in TubeKit's order", Names(h1) == "middle2", Names(h1));
        var h2 = HandShapeModel.Clean(Hand("game", ("little2", Turn(5, 2)), ("index2", Turn(5, 2))), true);
        Case("joints in TubeKit's order", Names(h2) == "index2,little2", Names(h2));
        var empty = Hand("game");
        empty.WristMove = new float[] { 0, 0, 0 };
        empty.WristTurn = (float[])id.Clone();
        Case("an empty game hand of the main shape is left out", HandShapeModel.Clean(empty, true) == null);
        var kept = HandShapeModel.Clean(empty, false);
        Case("an empty game hand of a state is kept", kept != null && kept.Joints.Count == 0 && !kept.HasWrist && kept.Base == "game");
        var rest = HandShapeModel.Clean(Hand("rest"), true);
        Case("an empty rest hand is kept", rest != null && rest.Base == "rest");
        var tiny = Hand("game");
        tiny.WristMove = new float[] { 1e-7f, 0, 0 };
        Case("a move of none is left out", HandShapeModel.Clean(tiny, true) == null);
        var small = Hand("game");
        small.WristMove = new float[] { 1e-4f, 0, 0 };
        var sm = HandShapeModel.Clean(small, true);
        Case("a move of 0.1 mm is kept", sm != null && sm.WristMove != null && sm.WristTurn == null);
        var neg = HandShapeModel.Unit(Turn(10, 2, -2));
        Case("a rotation at length 1 keeps its sign", neg[3] < 0 && Math.Abs(neg[3] * neg[3] + neg[2] * neg[2] - 1) < 1e-5, string.Join(",", neg));
        Case("rotation: length 1.009 is one", HandShapeModel.IsRotation(new float[] { 0, 0, 0, 1.009f }));
        Case("rotation: length 1.02 is not", !HandShapeModel.IsRotation(new float[] { 0, 0, 0, 1.02f }));
        Case("rotation: zero is not", !HandShapeModel.IsRotation(new float[] { 0, 0, 0, 0 }));
        Case("rotation: NaN is not", !HandShapeModel.IsRotation(new float[] { float.NaN, 0, 0, 1 }));
        Case("rotation: 3 numbers is not", !HandShapeModel.IsRotation(new float[] { 0, 0, 1 }));
        Case("move: infinity is not", !HandShapeModel.IsMove(new float[] { float.PositiveInfinity, 0, 0 }));
        Case("shape IDs", HandShapeModel.IsShapeId("main") && HandShapeModel.IsShapeId("TRIGGER_PRESS") && HandShapeModel.IsShapeId("x.y-z")
                          && !HandShapeModel.IsShapeId("a b") && !HandShapeModel.IsShapeId("") && !HandShapeModel.IsShapeId(null));
        var noHands = HandShapeModel.Clean(new PkgHandShape { GrabPoint = "Grip", Left = empty, Right = null });
        Case("a main shape with nothing left is not written", noHands == null);

        // the reader takes what Clean writes, and reads it back the same
        var doc = new PkgDoc { Version = 3, MinReader = 1 };
        var it = new PkgItem { Id = "Cube", Kind = "prop", Name = "Cube", Mass = 1, Grab = new PkgGrab() };
        it.Nodes.Add(new PkgNode { Name = "Body" });
        it.Grab.Points.Add(new PkgGrabPoint { Name = "Grip", Node = "Body", CopyFrom = "LootItem_JuiceGlass" });
        var raw = new List<PkgHandShape>
        {
            new PkgHandShape { GrabPoint = "Grip", Shape = "TRIGGER_PRESS", Left = empty, Right = Hand("game", ("index3", Turn(10, 2))) },
            new PkgHandShape { GrabPoint = "Grip", Right = Hand("rest", ("little2", Turn(7, 0, -1)), ("thumb2", Turn(3, 1))), Left = small },
            new PkgHandShape { GrabPoint = "Grip", Shape = "SAFETY", Left = empty },
        };
        foreach (var s in raw) { var c = HandShapeModel.Clean(s); if (c != null) it.HandShapes.Add(c); }
        doc.Items.Add(it);
        string json = PackageWriter.ToJson(doc);
        var back = PackageReader.Read(json, null);
        var diffs = back.Error != null ? new List<string> { back.Error } : PkgCompare.Diff(doc, back, Tolerance);
        Case("the reader takes what is written and reads it back the same", back.Error == null && back.Skipped.Count == 0 && diffs.Count == 0,
             string.Join(" | ", diffs) + string.Join(" | ", back.Skipped.Select(kv => kv.Key + ": " + kv.Value)));
        Case("a state that keeps the game's hand is written", json.Contains("\"SAFETY\"") && it.HandShapes.Count == 3);

        // the canonical order, the same twice
        var order = new PkgItem { Id = "O", Kind = "prop" };
        order.HandShapes.Add(new PkgHandShape { GrabPoint = "B", Right = Hand("rest") });
        order.HandShapes.Add(new PkgHandShape { GrabPoint = "A", Shape = "TRIGGER_PRESS", Right = Hand("rest") });
        order.HandShapes.Add(new PkgHandShape { GrabPoint = "A", Shape = "MAG", Right = Hand("rest") });
        order.HandShapes.Add(new PkgHandShape { GrabPoint = "A", Right = Hand("rest") });
        order.HandShapes.Add(new PkgHandShape { GrabPoint = "A", Shape = "X", Right = Hand("game") });
        HandShapeModel.Canonical(order);
        string o1 = string.Join(" ", order.HandShapes.Select(s => s.GrabPoint + ":" + s.Shape));
        HandShapeModel.Canonical(order);
        string o2 = string.Join(" ", order.HandShapes.Select(s => s.GrabPoint + ":" + s.Shape));
        Case("canonical order: grab point, main first, then blend ID", o1 == "A:main A:MAG A:TRIGGER_PRESS A:X B:main" && o1 == o2, o1);

        // the vectors
        var v = PackageReader.Read(File.ReadAllText(vectorFile, Encoding.UTF8), null);
        var pistol = v.Items.FirstOrDefault(x => x.Id == "ShapedPistol");
        int before = pistol != null ? pistol.HandShapes.Count : -1;
        if (pistol != null) HandShapeModel.Canonical(pistol);
        Case("ok_hand_shapes: the slide's main shape that only keeps the game's hand is not written",
             before == 3 && pistol.HandShapes.Count == 2 && pistol.HandShapes.All(s => s.GrabPoint == "_MainGrip"), before + " to " + (pistol?.HandShapes.Count ?? -1));
        var mod = PackageReader.Read(File.ReadAllText(modFile, Encoding.UTF8), null);
        int all = mod.Error == null ? mod.Items.Sum(x => x.HandShapes.Count) : -1;
        foreach (var x in mod.Items) HandShapeModel.Canonical(x);
        int after = mod.Error == null ? mod.Items.Sum(x => x.HandShapes.Count) : -1;
        Case("the hands test mod: every shape is written", mod.Error == null && all == 3 && after == 3, all + " to " + after);

        // the hand sheet: grab points as the game finds them
        Case("game path", HandShapeModel.GamePath("A#2/_Grip") == "A/_Grip" && HandShapeModel.GamePath("A#b/x") == "A#b/x"
                          && HandShapeModel.GamePath("#2") == "#2" && HandShapeModel.GamePath("") == "" && HandShapeModel.GamePath("A/B#10") == "A/B");
        var hr = HandSheetReader.ReadItemFile(handItemFile);
        var sheet = hr.Value;
        Case("the sample sheet reads", hr.Error == null && sheet != null, hr.Error);
        if (sheet != null)
        {
            Case("by object name", HandShapeModel.SheetPoints(sheet, "_MainGrip").Count == 1 && HandShapeModel.SheetPoints(sheet, "_SlideGrip").Count == 1);
            Case("by path", HandShapeModel.SheetPoints(sheet, "Slide/_SlideGrip").Count == 1 && HandShapeModel.SheetPoints(sheet, "Slide").Count == 0
                            && HandShapeModel.SheetPoints(sheet, "(root)").Count == 0);
            string ids = string.Join(",", HandShapeModel.BlendIds(HandShapeModel.SheetPoints(sheet, "_MainGrip")));
            Case("blend IDs in the sheet's order", ids == "TRIGGER_TOUCH,TRIGGER_PRESS,MAGRELEASE_TOUCH", ids);
            Case("no blend IDs", HandShapeModel.BlendIds(HandShapeModel.SheetPoints(sheet, "_SlideGrip")).Count == 0);
            string names = string.Join(",", HandShapeModel.SheetPointNames(sheet));
            Case("the names of the grab points", names == "_MainGrip,Slide/_SlideGrip", names);
            Case("a prop's copied grab point", HandShapeModel.CopiedPoint(sheet, "")?.Name == "_MainGrip"
                                               && HandShapeModel.CopiedPoint(sheet, "_SlideGrip")?.Name == "_SlideGrip"
                                               && HandShapeModel.CopiedPoint(sheet, "Nope") == null);
        }
        var made = new HandItemSheet { Id = "Made" };
        made.GrabPoints.Add(new HandItemGrabPoint { Name = "Round", Path = "" });
        var a1 = new HandItemGrabPoint { Name = "_Grip", Path = "A/_Grip" };
        a1.Alternates.Add(new HandItemAlternate { Blend = new HandItemBlend { Id = "ONE" } });
        var a2 = new HandItemGrabPoint { Name = "_Grip", Path = "A#2/_Grip" };
        a2.Alternates.Add(new HandItemAlternate { Blend = new HandItemBlend { Id = "TWO" } });
        a2.Alternates.Add(new HandItemAlternate { Blend = new HandItemBlend { Id = "ONE" } });
        made.GrabPoints.Add(a1);
        made.GrabPoints.Add(a2);
        Case("(root) and the root's name", HandShapeModel.SheetPoints(made, "(root)").Count == 1 && HandShapeModel.SheetPoints(made, "Round").Count == 1);
        Case("every grab point of a name or a path", HandShapeModel.SheetPoints(made, "_Grip").Count == 2 && HandShapeModel.SheetPoints(made, "A/_Grip").Count == 2);
        string union = string.Join(",", HandShapeModel.BlendIds(HandShapeModel.SheetPoints(made, "_Grip")));
        Case("blend IDs of every grab point found, each once", union == "ONE,TWO", union);
        Case("words", HandShapeModel.Words(new[] { "a" }) == "a" && HandShapeModel.Words(new[] { "a", "b" }) == "a and b"
                      && HandShapeModel.Words(new[] { "a", "b", "c" }) == "a, b, and c");
    }

    /// <summary>c with a's version numbers, for comparing what else SetVersion's text holds</summary>
    static PkgDoc Restore(PkgDoc c, PkgDoc a)
    {
        c.Version = a.Version;
        c.MinReader = a.MinReader;
        return c;
    }

    /// <summary>TemplateModel.Classify against the reader on entries of magazine.calibers</summary>
    static string Refs()
    {
        string[] cases =
        {
            "template", "own:X", "own:", "own:a b", "own:x.y", "RoundType_9x19mmParabellum", "extref://footlong.base/RoundType/Test",
            "extref://", "extref://a b", "a b", "", "x.y-z", "caf\u00e9", "own:X ", "Template",
        };
        var wrong = new List<string>();
        foreach (var c in cases)
        {
            var sb = new StringBuilder();
            JsonOut.Quote(sb, c);
            string json = "{\"format\":\"tubekit.items\",\"version\":2,\"minReader\":2,"
                          + "\"definitions\":[{\"kind\":\"caliber\",\"id\":\"X\",\"name\":\"X\",\"template\":\"RoundType_9x19mmParabellum\"}],"
                          + "\"items\":[{\"id\":\"M\",\"kind\":\"magazine\",\"name\":\"M\",\"nodes\":[{\"name\":\"Body\"}],"
                          + "\"magazine\":{\"template\":\"GPistol_9mm_17rd_Magazine\",\"calibers\":[" + sb + "]}}]}";
            var doc = PackageReader.Read(json, null);
            bool readerTakesForm = doc.Error == null && !doc.Skipped.Any(s => s.Value.Contains("must be template, own:<id>"));
            bool mineTakesForm = TemplateModel.Classify(c, out _) != RefForm.Bad;
            if (readerTakesForm != mineTakesForm) wrong.Add(c + ": reader " + readerTakesForm + ", TemplateModel " + mineTakesForm);
        }
        return "{\"refs\":" + cases.Length + ",\"wrong\":[" + string.Join(",", wrong.Select(S)) + "]}";
    }

    static string Strings()
    {
        var doc = new PkgDoc { Version = 1 };
        string hard = "quote \" back \\ slash / tab \t line \n ret \r nul \u0001 del \u007f ls " + (char)0x2028 + " ps " + (char)0x2029
                      + " eé snow ☃ pair 😀 lone " + (char)0xD800 + " end";
        doc.Producer = hard;
        doc.Source = "Source " + (char)0xDC00;
        doc.Materials.Add(new PkgMaterial { Id = hard, Color = new[] { 0.1f, 0.2f, 0.3f, 0.5f }, Roughness = 0.123456789f, Metal = 1e-7f });
        doc.Items.Add(new PkgItem
        {
            Id = "Thing", Kind = "prop", Name = hard, Mass = 3.4028235e38f,
            Vendo = new PkgVendo { Name = "Vendo " + hard, Description = hard, Type = "misc" },
        });
        doc.Items[0].Nodes.Add(new PkgNode { Name = "Root", Pos = new[] { -0f, 1e-30f, -123456.79f } });
        string json = PackageWriter.ToJson(doc);
        bool noLiteral = json.IndexOf((char)0x2028) < 0 && json.IndexOf((char)0x2029) < 0 && json.IndexOf((char)0xD800) < 0;
        bool noControl = json.All(ch => ch >= 0x20 || ch == '\n');
        var back = PackageReader.Read(json, null);
        var diffs = back.Error != null ? new List<string> { back.Error } : PkgCompare.Diff(doc, back, 0f);
        return "{\"noLiteralSeparators\":" + (noLiteral ? "true" : "false") + ",\"noControl\":" + (noControl ? "true" : "false")
               + ",\"producer\":" + S(back.Producer) + ",\"want\":" + S(hard)
               + ",\"diffs\":[" + string.Join(",", diffs.Select(S)) + "],\"json\":" + S(json) + "}";
    }

    // ------------------------------------------------------------------------------------------ meshes
    static void Mesh(string casesFile)
    {
        var root = PackageJson.Parse(File.ReadAllText(casesFile));
        foreach (var c in root.Get("cases").Items)
        {
            var m = new MeshArrays
            {
                Name = c.Get("name").String,
                Positions = Floats(c.Get("pos")),
                Normals = Floats(c.Get("nrm")),
                Tangents = Floats(c.Get("tan")),
                Uv0 = Floats(c.Get("uv0")),
                Uv1 = Floats(c.Get("uv1")),
                Colors = Floats(c.Get("col")),
                ComputeTangents = c.Get("recalc") != null && c.Get("recalc").Bool,
            };
            foreach (var s in c.Get("subs").Items) m.Submeshes.Add(s.Items.Select(x => (int)x.Number).ToArray());
            var layout = new PkgMesh();
            var blob = MeshBytes.Pack(m, layout, out string why);
            var o = new StringBuilder("{\"name\":" + S(m.Name));
            if (blob == null) { Console.WriteLine(o.Append(",\"error\":").Append(S(why)).Append("}")); continue; }
            o.Append(",\"flags\":").Append(layout.Flags).Append(",\"v\":").Append(layout.V).Append(",\"i\":").Append(layout.I);
            o.Append(",\"sub\":[").Append(string.Join(",", layout.Sub.Select(s => "[" + s[0] + "," + s[1] + "]"))).Append("]");
            o.Append(",\"bounds\":[").Append(string.Join(",", layout.Bounds.Select(JsonOut.Float))).Append("]");
            o.Append(",\"name2\":").Append(S(layout.Name));
            o.Append(",\"hex\":").Append(S(Hex(blob)));

            // the converter's own bytes, unpacked as the game reads them and packed again, inside a larger meshes.bin
            var py = FromHex(c.Get("pyHex").String);
            var bin = new byte[32 + py.Length + 5];
            Buffer.BlockCopy(py, 0, bin, 32, py.Length);
            var pl = new PkgMesh { Id = 0, Name = m.Name, Off = 32, Len = py.Length, V = (int)c.Get("pyV").Number, I = (int)c.Get("pyI").Number, Flags = (int)c.Get("pyFlags").Number };
            foreach (var s in c.Get("pySub").Items) pl.Sub.Add(new[] { (int)s.Items[0].Number, (int)s.Items[1].Number });
            var back = MeshBytes.Unpack(bin, pl, out string uwhy);
            if (back == null) o.Append(",\"unpackError\":").Append(S(uwhy));
            else
            {
                var l2 = new PkgMesh();
                var again = MeshBytes.Pack(back, l2, out string pwhy);
                if (again == null) o.Append(",\"repackError\":").Append(S(pwhy));
                else
                {
                    o.Append(",\"repackHex\":").Append(S(Hex(again)));
                    o.Append(",\"repackFlags\":").Append(l2.Flags);
                    o.Append(",\"repackSub\":[").Append(string.Join(",", l2.Sub.Select(s => "[" + s[0] + "," + s[1] + "]"))).Append("]");
                }
            }
            // damage is found: an index past the vertices
            var broken = (byte[])bin.Clone();
            var sec = ImportFiles.Sections(pl.V, pl.Flags, pl.I);
            int at = 32 + sec.Indices;
            if ((pl.Flags & 16) != 0) { broken[at] = 0xFF; broken[at + 1] = 0xFF; broken[at + 2] = 0xFF; broken[at + 3] = 0x7F; }
            else { broken[at] = 0xFF; broken[at + 1] = 0xFF; }
            bool caught = MeshBytes.Unpack(broken, pl, out _) == null;
            o.Append(",\"damageCaught\":").Append(caught ? "true" : "false");
            Console.WriteLine(o.Append("}"));
        }
        // refusals
        Refuse("empty", new MeshArrays { Positions = new float[0] });
        var noTris = new MeshArrays { Positions = new float[9] };
        Refuse("no triangles", noTris);
        var emptySub = new MeshArrays { Positions = new float[9] };
        emptySub.Submeshes.Add(new[] { 0, 1, 2 });
        emptySub.Submeshes.Add(new int[0]);
        Refuse("empty submesh", emptySub);
        var badIndex = new MeshArrays { Positions = new float[9] };
        badIndex.Submeshes.Add(new[] { 0, 1, 3 });
        Refuse("index past vertices", badIndex);
        var nan = new MeshArrays { Positions = new[] { 0f, float.NaN, 0f, 1f, 0f, 0f, 0f, 1f, 0f } };
        nan.Submeshes.Add(new[] { 0, 1, 2 });
        Refuse("not finite", nan);
    }

    static void Refuse(string name, MeshArrays m)
    {
        var b = MeshBytes.Pack(m, new PkgMesh(), out string why);
        Console.WriteLine("{\"refuse\":" + S(name) + ",\"refused\":" + (b == null ? "true" : "false") + ",\"why\":" + S(why) + "}");
    }

    static float[] Floats(JValue v)
    {
        if (v == null || v.IsNull) return null;
        var r = new float[v.Items.Count];
        for (int k = 0; k < r.Length; k++) r[k] = (float)v.Items[k].Number;
        return r;
    }

    // ------------------------------------------------------------------------------------------ sounds
    static void Wav()
    {
        foreach (var (channels, rate, frames) in new[] { (1, 8000, 1), (2, 44100, 1000), (6, 48000, 257) })
        {
            var s = new float[channels * frames];
            for (int k = 0; k < s.Length; k++) s[k] = (float)Math.Sin(k * 0.37) * 1.2f;     // past 1 on purpose: clamped
            var wav = WavBytes.Pcm16(s, channels, rate);
            var d = WavReader.Decode(wav, out string why);
            double worst = 0;
            if (d != null)
                for (int k = 0; k < s.Length; k++) worst = Math.Max(worst, Math.Abs(d.Samples[k] - Math.Max(-1f, Math.Min(1f, s[k]))));
            Console.WriteLine("{\"channels\":" + channels + ",\"rate\":" + rate + ",\"frames\":" + frames + ",\"error\":" + S(why)
                              + (d == null ? "" : ",\"gotChannels\":" + d.Channels + ",\"gotRate\":" + d.Rate + ",\"gotFrames\":" + d.Frames
                                                  + ",\"worst\":" + worst.ToString("R", CultureInfo.InvariantCulture)) + "}");
        }
    }

    // ------------------------------------------------------------------------------------------ textures
    static void Texture()
    {
        foreach (var (fmt, w, h, linear) in new[] { (10, 8, 8, false), (12, 16, 4, true), (10, 1024, 512, true), (12, 12, 20, false) })
        {
            int mips = TextureBytes.FullMips(w, h);
            long need = ImportFiles.ChainSize(fmt, w, h, mips);
            var data = new byte[need];
            for (int k = 0; k < data.Length; k++) data[k] = (byte)(k * 7 + 3);
            var file = TextureBytes.Pack(fmt, w, h, mips, data, linear);
            bool ok = ImportFiles.ReadTexture(file, out var hd, out string why);
            var rgba = new byte[w * h * 4];
            for (int k = 0; k < rgba.Length; k++) rgba[k] = (byte)((k * 31) ^ (k >> 5));
            var chain = TextureBytes.MipChain(rgba, w, h, !linear);
            bool sizes = chain.Length == mips;
            for (int i = 0; i < chain.Length; i++) sizes &= chain[i].Length == Math.Max(1, w >> i) * Math.Max(1, h >> i) * 4;
            Console.WriteLine("{\"fmt\":" + fmt + ",\"w\":" + w + ",\"h\":" + h + ",\"linear\":" + (linear ? "true" : "false") + ",\"mips\":" + mips
                              + ",\"read\":" + (ok ? "true" : "false") + ",\"why\":" + S(why) + ",\"headerHex\":" + S(Hex(file.Take(28).ToArray()))
                              + ",\"dataLen\":" + data.Length + ",\"chainSizes\":" + (sizes ? "true" : "false") + "}");
        }
        // the size rule: up to the next multiple of 4, and a flat picture stays flat when resampled
        var flat = new byte[6 * 3 * 4];
        for (int k = 0; k < flat.Length; k += 4) { flat[k] = 200; flat[k + 1] = 100; flat[k + 2] = 50; flat[k + 3] = 255; }
        var big = TextureBytes.Resize(flat, 6, 3, TextureBytes.Up4(6), TextureBytes.Up4(3), true);
        bool same = big.Length == 8 * 4 * 4;
        for (int k = 0; k < big.Length && same; k += 4) same = big[k] == 200 && big[k + 1] == 100 && big[k + 2] == 50 && big[k + 3] == 255;
        var mipsOfFlat = TextureBytes.MipChain(big, 8, 4, true);
        bool flatMips = mipsOfFlat.All(l => l.Length >= 4 && l[0] == 200 && l[1] == 100 && l[2] == 50 && l[3] == 255);
        // sRGB averaging: black and white average to sRGB 188, not 128
        var bw = new byte[] { 0, 0, 0, 255, 255, 255, 255, 255 };
        var srgbMip = TextureBytes.MipChain(bw, 2, 1, true)[1];
        var linMip = TextureBytes.MipChain(bw, 2, 1, false)[1];
        Console.WriteLine("{\"up4\":[" + TextureBytes.Up4(1) + "," + TextureBytes.Up4(4) + "," + TextureBytes.Up4(6) + "," + TextureBytes.Up4(1023) + "]"
                          + ",\"flatResize\":" + (same ? "true" : "false") + ",\"flatMips\":" + (flatMips ? "true" : "false")
                          + ",\"srgbGray\":" + srgbMip[0] + ",\"linearGray\":" + linMip[0] + "}");
    }

    // ------------------------------------------------------------------------------------------ text
    static string Hex(byte[] b)
    {
        var sb = new StringBuilder(b.Length * 2);
        foreach (var x in b) sb.Append(x.ToString("x2"));
        return sb.ToString();
    }

    static byte[] FromHex(string s)
    {
        var b = new byte[s.Length / 2];
        for (int k = 0; k < b.Length; k++) b[k] = byte.Parse(s.Substring(2 * k, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return b;
    }

    static string S(string s)
    {
        if (s == null) return "null";
        var sb = new StringBuilder();
        JsonOut.Quote(sb, s);
        return sb.ToString();
    }
}
