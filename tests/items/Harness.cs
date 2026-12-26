// The offline harness of the Items module: compiled on .NET with the module's Unity-free files (PackageJson.cs,
// PackageModel.cs, PackageReader.cs, MaterialRules.cs, WavReader.cs, Hands\HandJoints.cs, Hands\HandChange.cs) by
// tests\items\test_items.py, which compares its output with the vectors' expectations and with the Python reference
// validator.
//
//   Harness packages <folder>...      one JSON line per package folder
//   Harness materials <materials.json>  one JSON line per case
//   Harness wav <vectors folder> <wav.json>   one JSON line per case
//   Harness hands <hands.json>        one JSON line per case: a hand shape's change applied and found again
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using TubeKit.Backend;

static class Harness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 2) { Console.Error.WriteLine("usage: Harness packages|materials|wav|hands ..."); return 2; }
        switch (args[0])
        {
            case "packages": foreach (var f in args.Skip(1)) Console.WriteLine(Package(f)); return 0;
            case "materials": Materials(args[1]); return 0;
            case "wav": Wav(args[1], args[2]); return 0;
            case "hands": Hands(args[1]); return 0;
        }
        return 2;
    }

    static string Package(string folder)
    {
        string text = File.ReadAllText(Path.Combine(folder, "items.json"));
        var doc = PackageReader.Read(text, rel =>
        {
            var p = Path.Combine(folder, rel.Replace('/', Path.DirectorySeparatorChar));
            return File.Exists(p) ? new FileInfo(p).Length : -1;
        });
        var sb = new StringBuilder("{");
        sb.Append("\"name\":").Append(S(Path.GetFileName(folder.TrimEnd('\\', '/'))));
        sb.Append(",\"error\":").Append(S(doc.Error));
        sb.Append(",\"errorPath\":").Append(S(doc.ErrorPath));
        sb.Append(",\"version\":").Append(doc.Version);
        sb.Append(",\"items\":[").Append(string.Join(",", doc.Items.Select(i => S(i.Id)))).Append("]");
        sb.Append(",\"skipped\":[").Append(string.Join(",", doc.Skipped.Select(kv => "[" + S(kv.Key) + "," + S(kv.Value) + "]"))).Append("]");
        sb.Append(",\"warnings\":[").Append(string.Join(",", doc.Warnings.Select(S))).Append("]");
        // a digest of what was read, so the two readers' defaults are compared too
        sb.Append(",\"digest\":[").Append(string.Join(",", doc.Items.Select(Digest))).Append("]");
        sb.Append(",\"materials\":[").Append(string.Join(",", doc.Materials.Select(m => S(MaterialDigest(m))))).Append("]");
        sb.Append(",\"definitions\":[").Append(string.Join(",", doc.Definitions.Select(d => S(d.Kind + " " + d.Id + " " + d.Name + " " + d.Template + " " + (d.ContentId ?? "null"))))).Append("]");
        sb.Append(",\"skins\":[").Append(string.Join(",", doc.Skins.Select(s => S(Skin(s))))).Append("]");
        sb.Append(",\"skippedSkins\":[").Append(string.Join(",", doc.SkippedSkins.Select(kv => "[" + S(kv.Key) + "," + S(kv.Value) + "]"))).Append("]");
        return sb.Append("}").ToString();
    }

    /// <summary>format 8: a skin as test_items.py's digest_skin writes it</summary>
    static string Skin(PkgSkin s)
    {
        var parts = new List<string> { s.Id + " " + s.Name + " [" + string.Join(" ", s.Items) + "]" };
        foreach (var m in s.Materials)
            parts.Add(m.Material + " " + m.Mode + " " + (m.Base ?? "-") + " " + (m.Normal ?? "-") + " " + (m.Packed ?? "-") + " "
                      + (m.Color != null ? V(m.Color) : "-") + " " + O(m.NormalScale));
        return string.Join("\n", parts);
    }

    /// <summary>a material as test_items.py's digest_material writes it (format 9's fields included)</summary>
    static string MaterialDigest(PkgMaterial m)
    {
        var pl = m.Particle;
        return m.Id + " " + (m.Base ?? "-") + " " + (m.Normal ?? "-") + " " + (m.Packed ?? "-") + " " + (m.EmissionMap ?? "-") + " " + V(m.Color) + " "
               + N(m.NormalScale) + " " + N(m.Roughness) + " " + N(m.Metal) + " " + V(m.Emission) + " " + N(m.Cutout) + " " + B(m.TwoSided) + " " + m.Blend + " "
               + V(m.Tiling) + " " + V(m.Offset) + " " + B(m.Lit) + " " + N(m.VertexColors) + " " + O(m.Decal) + " "
               + (pl == null ? "-" : "particle " + B(pl.FlipbookBlending) + " " + (pl.CameraFade != null ? V(pl.CameraFade) : "-"));
    }

    static string O(float? f) => f.HasValue ? N(f.Value) : "-";
    static string O(int? i) => i.HasValue ? i.Value.ToString(CultureInfo.InvariantCulture) : "-";
    static string O(bool? b) => b.HasValue ? B(b.Value) : "-";
    static string L(List<string> l) => l == null ? "null" : "[" + string.Join(" ", l) + "]";

    /// <summary>format 2: the kind's own object, as test_items.py's digest_template writes it</summary>
    static void Template(PkgItem it, List<string> parts)
    {
        parts.Add("hasMass " + B(it.HasMass));
        if (it.Round != null)
        {
            var r = it.Round;
            var p = r.Projectile;
            parts.Add("round " + r.Template + " " + r.Caliber + " " + L(r.LiveNodes) + " " + L(r.SpentNodes) + " " + O(r.Projectiles) + " " + O(r.Velocity) + " "
                      + O(r.VelocityScale) + " " + O(r.PressureScale) + " " + O(r.RecoilScale) + " " + O(r.Spread) + " " + O(r.Inaccuracy) + " "
                      + (p == null ? "-" : "projectile " + O(p.Mass) + " " + O(p.Diameter) + " " + O(p.Length) + " " + O(p.DamageScale) + " " + O(p.DragScale)) + " " + B(r.InLoot));
        }
        if (it.Magazine != null)
        {
            var m = it.Magazine;
            var s = m.Stack;
            parts.Add("magazine " + m.Template + " " + m.Fit + " " + O(m.Capacity) + " " + O(m.VisibleRounds) + " " + (m.HideTemplate ?? "-") + " " + L(m.HideTemplateNames) + " "
                      + (m.Follower ?? "-") + " " + O(m.Spring) + " "
                      + (s == null ? "-" : "stack " + O(s.Spacing) + " " + O(s.Straight) + " " + O(s.CurveRadius) + " " + B(s.Straighten) + " "
                         + (s.PerRoundPos != null ? V(s.PerRoundPos) : "-") + " " + (s.PerRoundRot != null ? V(s.PerRoundRot) : "-") + " "
                         + (s.TopPos != null ? V(s.TopPos) : "-") + " " + (s.TopRot != null ? V(s.TopRot) : "-") + " "
                         + (s.TopSteps != null ? V(s.TopSteps) : "-") + " " + B(s.TopAnyFit) + " " + O(s.Lean))
                      + " " + (m.Colliders ?? "-") + " " + B(m.InLoot) + " " + L(m.Calibers));
        }
        if (it.Firearm != null)
        {
            var f = it.Firearm;
            parts.Add("firearm " + f.Template + " " + f.HideTemplate + " " + L(f.HideTemplateNames) + " " + (f.Colliders ?? "-") + " " + O(f.SlideTravel) + " "
                      + O(f.RecoilFactor) + " " + O(f.InaccuracyMOA) + " " + (f.ShotSoundFrom ?? "-") + " " + B(f.KeepTags) + " " + L(f.Calibers) + " " + L(f.Fits));
            foreach (var p in f.Parts)
            {
                parts.Add("part " + (p.Part ?? "-") + " " + (p.Role ?? "-") + " " + p.Node + " " + B(p.Pivot));
                if (p.Motion != null) parts.Add("motion " + p.Motion.Type + " " + p.Motion.Axis + " " + string.Join(" ", p.Motion.At.Select(N)));
            }
            foreach (var kv in f.Points.OrderBy(k => k.Key, StringComparer.Ordinal)) parts.Add("fpoint " + kv.Key + " " + kv.Value);
            foreach (var r in f.Rails) parts.Add("rail " + r.Name + " " + r.Node + " " + O(r.Length) + " " + r.Type);
            if (f.MuzzleMounts != null || f.MuzzleThreadLength.HasValue) parts.Add("muzzleMounts " + L(f.MuzzleMounts) + " " + O(f.MuzzleThreadLength));
            if (f.Hands != null) parts.Add("hands " + string.Join(",", PackageReader.HandControls.Where(f.Hands.ContainsKey).Select(k => k + "=" + f.Hands[k])));
        }
        if (it.Melee != null)
        {
            var m = it.Melee;
            parts.Add("melee " + m.Template + " " + m.HideTemplate + " " + (m.Colliders ?? "-") + " " + O(m.BluntDamage) + " " + (m.Grip ?? "-"));
            foreach (var b in m.Blades)
                parts.Add("blade " + b.Index + " " + (b.Node ?? "-") + " " + O(b.Length) + " " + O(b.Width) + " " + O(b.Sharpness) + " " + (b.Colliders ?? "-"));
        }
        if (it.MuzzleDevice != null)
        {
            var d = it.MuzzleDevice;
            parts.Add("muzzleDevice " + d.Template + " " + d.HideTemplate + " " + (d.Colliders ?? "-") + " " + (d.Suppressed.HasValue ? B(d.Suppressed.Value) : "-") + " "
                      + O(d.FlashSuppression) + " " + O(d.SmokeSuppression) + " " + O(d.InaccuracyMOA));
            foreach (var kv in d.Points.OrderBy(k => k.Key, StringComparer.Ordinal)) parts.Add("dpoint " + kv.Key + " " + kv.Value);
        }
    }

    /// <summary>format 6: a node's laser, sight, scope, or mount, as test_items.py's working_part writes it; null when it has none</summary>
    static string Part(PkgNode n)
    {
        if (n.Laser != null)
        {
            var z = n.Laser;
            return "laser " + z.CopyFrom + " " + (z.Color != null ? V(z.Color) : "-") + " " + O(z.Range) + " " + B(z.On);
        }
        if (n.Reflex != null)
        {
            var r = n.Reflex;
            return "reflex " + r.CopyFrom + " " + O(r.Holographic) + " " + O(r.Distance) + " " + (r.Reticle ?? "-") + " " + N(r.ReticleSize) + " "
                   + (r.Colors == null ? "-" : "[" + string.Join(" ", r.Colors.Select(V)) + "]") + " "
                   + (r.Brightness != null ? V(r.Brightness.ToArray()) : "-");
        }
        if (n.Scope != null)
        {
            var s = n.Scope;
            return "scope " + s.CopyFrom + " " + (s.Objective ?? "-") + " " + (s.Ring ?? "-") + " " + (s.Zoom != null ? V(s.Zoom) : "-") + " "
                   + O(s.FieldOfView) + " " + O(s.RingTurn) + " " + (s.Reticle ?? "-") + " " + N(s.ReticleSize);
        }
        if (n.Mount != null) return "mount " + n.Mount.Type + " " + N(n.Mount.Length);
        return null;
    }

    /// <summary>format 3: one hand of a hand shape, as test_items.py's hand writes it</summary>
    static string Hand(PkgHand h)
    {
        if (h == null) return "-";
        return "[" + h.Base + " " + string.Join(" ", h.Joints.Select(kv => kv.Key + V(kv.Value))) + " "
               + (h.WristMove != null ? V(h.WristMove) : "-") + " " + (h.WristTurn != null ? V(h.WristTurn) : "-") + "]";
    }

    static string Digest(PkgItem it)
    {
        var parts = new List<string>
        {
            it.Id, it.Kind, it.Name, N(it.Mass), it.RecoilMass.HasValue ? N(it.RecoilMass.Value) : "null", N(it.Drag), N(it.AngularDrag),
            it.Gravity ? "1" : "0", it.Kinematic ? "1" : "0", it.ContentId ?? "null",
        };
        foreach (var n in it.Nodes)
        {
            parts.Add("node " + n.Name + " " + (n.Parent ?? "-") + " " + V(n.Pos) + " " + V(n.Rot) + " " + V(n.Scale) + " " + (n.Mesh.HasValue ? n.Mesh.Value.ToString() : "-")
                      + " [" + string.Join(" ", n.Materials) + "] " + (n.CastShadows ? "1" : "0") + " " + (n.Role ?? "-") + " "
                      + string.Join(";", n.Colliders.Select(c => c.Shape + " " + V(c.Center) + " " + (c.Size != null ? V(c.Size) : "-") + " " + N(c.Radius) + " " + N(c.Height) + " " + c.Axis + " " + (c.Mesh.HasValue ? c.Mesh.Value.ToString() : "-") + " " + (c.Surface ?? "-")))
                      + " " + (n.Primitive ?? "-") + " " + (n.ShowWhen ?? "-") + " "
                      + (n.Light == null ? "-" : "light " + n.Light.Type + " " + V(n.Light.Color) + " " + N(n.Light.Intensity) + " " + N(n.Light.Range) + " " + N(n.Light.SpotAngle) + " "
                         + (n.Light.InnerAngle.HasValue ? N(n.Light.InnerAngle.Value) : "-") + " " + B(n.Light.Shadows)));
            var wp = Part(n);
            if (wp != null) parts.Add(wp);
            if (n.GamePart != null) parts.Add("gamePart " + n.GamePart.Item + " [" + n.GamePart.Part + "] " + (n.GamePart.Colliders ? "1" : "0"));
            if (n.MountCover != null) parts.Add("mountCover " + n.MountCover.Mount + " " + n.MountCover.WhileMounted);
        }
        foreach (var t in it.Toggles)
            parts.Add("toggle " + t.Name + " " + t.Button + " " + B(t.On) + B(t.WhileAttached) + " " + N(t.MaxPress) + " " + (t.SoundOn ?? "-") + " " + (t.SoundOff ?? "-"));
        if (it.Grab == null) parts.Add("grab none");
        else
        {
            var g = it.Grab;
            parts.Add($"grab {B(g.Distance)}{B(g.DistanceWhileKinematic)}{B(g.TwoHanded)}{B(g.Volume)}{B(g.PullToPalm)}");
            foreach (var p in g.Points)
                parts.Add("point " + p.Name + " " + (p.Node ?? "-") + " " + p.CopyFrom + " " + (p.CopyPoint ?? "-") + " " + V(p.Pos) + " " + V(p.Rot) + " " + p.Shape + " " + N(p.EdgeLength)
                          + " " + B(p.Slide) + B(p.NearOnly) + " " + p.Hands + " " + N(p.DistanceMultiplier) + " " + p.CopiesAround + " " + V(p.CopiesAxis));
        }
        if (it.Attachment != null)
        {
            var a = it.Attachment;
            parts.Add("attachment " + a.Kind + " [" + string.Join(" ", a.Mounts) + "] " + (a.RailFootprint != null ? V(a.RailFootprint) : "-") + " " + B(a.AllowDirectGrab) + " " + (a.RailSoundsFrom ?? "-"));
        }
        foreach (var kv in it.Sounds.OrderBy(k => k.Key, StringComparer.Ordinal)) parts.Add("sound " + kv.Key + " " + kv.Value);
        if (it.Vendo != null)
        {
            var v = it.Vendo;
            parts.Add("vendo " + v.Name + " | " + v.Type + " | " + v.Description + " | " + (v.Icon ?? "-") + " " + B(v.IconMissing) + " [" + string.Join(" ", v.Folders) + "] [" + string.Join(" ", v.Related) + "]");
        }
        if (Array.IndexOf(PackageReader.TemplateKinds, it.Kind) >= 0) Template(it, parts);
        foreach (var h in it.HandShapes) parts.Add("hand " + h.GrabPoint + " " + h.Shape + " " + Hand(h.Left) + " " + Hand(h.Right));
        if (it.Hub != null)
            parts.Add("hub " + O(it.Hub.Meat) + " " + O(it.Hub.Mustard) + " " + O(it.Hub.Metal) + " " + O(it.Hub.UnlockLevel) + " [" + string.Join(" ", it.Hub.ChipLevels) + "] " + N(it.Hub.ChipChance));
        return S(string.Join("\n", parts));
    }

    static void Materials(string file)
    {
        var root = PackageJson.Parse(File.ReadAllText(file));
        foreach (var c in root.Get("cases").Items)
        {
            var i = c.Get("input");
            var input = new MaterialInput
            {
                HasBase = Bool(i, "hasBase"), HasNormal = Bool(i, "hasNormal"), HasPacked = Bool(i, "hasPacked"), HasEmissionMap = Bool(i, "hasEmissionMap"),
                Cutout = (float)Num(i, "cutout", 0), TwoSided = Bool(i, "twoSided"), Blend = i.Get("blend")?.String ?? "opaque",
                Lit = Bool(i, "lit"), VertexColors = (float)Num(i, "vertexColors", 0), Decal = (int)Num(i, "decal", -1),
            };
            var pl = i.Get("particle");
            if (pl != null && pl.Kind == JKind.Object)
            {
                input.Particle = true;
                input.FlipbookBlending = Bool(pl, "flipbookBlending");
                var cf = pl.Get("cameraFade");
                if (cf != null && cf.Kind == JKind.Array) input.CameraFade = cf.Items.Select(x => (float)x.Number).ToArray();
            }
            var e = i.Get("emission");
            if (e != null) input.Emission = e.Items.Select(x => (float)x.Number).ToArray();
            var p = MaterialRules.Decide(input);
            var sb = new StringBuilder("{");
            sb.Append("\"name\":").Append(S(c.Get("name").String));
            sb.Append(",\"shader\":").Append(S(p.Shader));
            sb.Append(",\"keywords\":[").Append(string.Join(",", p.Keywords.Select(S))).Append("]");
            sb.Append(",\"queue\":").Append(p.Queue);
            sb.Append(",\"renderType\":").Append(S(p.RenderType));
            sb.Append(",\"flatNormal\":").Append(p.FlatNormal ? "true" : "false");
            sb.Append(",\"madePacked\":").Append(p.MadePacked ? "true" : "false");
            sb.Append(",\"droppedEmission\":").Append(p.DroppedEmission ? "true" : "false");
            sb.Append(",\"roughMetalVector\":").Append(p.RoughMetalVector ? "true" : "false");
            sb.Append(",\"floats\":{").Append(string.Join(",", p.Floats.Select(kv => S(kv.Key) + ":" + N(kv.Value)))).Append("}");
            Console.WriteLine(sb.Append("}").ToString());
        }
    }

    static void Wav(string folder, string file)
    {
        var root = PackageJson.Parse(File.ReadAllText(file));
        foreach (var c in root.Get("cases").Items)
        {
            var bytes = File.ReadAllBytes(Path.Combine(folder, c.Get("file").String.Replace('/', Path.DirectorySeparatorChar)));
            var d = WavReader.Decode(bytes, out var why);
            var sb = new StringBuilder("{\"name\":" + S(c.Get("name").String));
            if (d == null) sb.Append(",\"error\":").Append(S(why));
            else sb.Append($",\"channels\":{d.Channels},\"rate\":{d.Rate},\"frames\":{d.Frames},\"samples\":[").Append(string.Join(",", d.Samples.Select(x => N(x)))).Append("]");
            Console.WriteLine(sb.Append("}").ToString());
        }
    }

    /// <summary>format 3: each case's joint and wrist through HandChange, both ways</summary>
    static void Hands(string file)
    {
        var root = PackageJson.Parse(File.ReadAllText(file));
        foreach (var c in root.Get("cases").Items)
        {
            float[] F(string k) => c.Get(k).Items.Select(x => (float)x.Number).ToArray();
            var joint = HandChange.Joint(F("baseRot"), F("change"));
            var back = HandChange.JointChange(F("baseRot"), joint);
            HandChange.Wrist(F("basePos"), F("baseRot"), F("move"), F("turn"), out var pos, out var rot);
            HandChange.WristChange(F("basePos"), F("baseRot"), pos, rot, out var move, out var turn);
            string A(float[] a) => "[" + string.Join(",", a.Select(x => x.ToString("R", CultureInfo.InvariantCulture))) + "]";
            Console.WriteLine("{\"name\":" + S(c.Get("name").String) + ",\"joint\":" + A(joint) + ",\"jointChange\":" + A(back)
                              + ",\"wristPos\":" + A(pos) + ",\"wristRot\":" + A(rot) + ",\"move\":" + A(move) + ",\"turn\":" + A(turn) + "}");
        }
    }

    static bool Bool(JValue o, string k) => o.Get(k) != null && o.Get(k).Kind == JKind.Bool && o.Get(k).Bool;
    static double Num(JValue o, string k, double d) => o.Get(k) != null && o.Get(k).Kind == JKind.Number ? o.Get(k).Number : d;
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
