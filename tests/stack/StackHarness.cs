// The stack rule's offline harness, compiled by test_stack.py with src\Items\Backend\Templates\MagazineStack.cs and
// the package model (src\Items\Backend\PackageModel.cs, PackageReader.cs, PackageJson.cs, Hands\HandJoints.cs: they
// need neither Unity nor the game) and run on RETUBED's .NET.
//   StackHarness <stack.json>    one JSON line per case: what MagazineStack.Apply leaves, and MagazineStack.Places for
//                                each count of rounds loaded
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TubeKit.Backend;

static class StackHarness
{
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        if (args.Length < 1) { Console.Error.WriteLine("usage: StackHarness <stack.json>"); return 2; }
        using (var doc = JsonDocument.Parse(File.ReadAllText(args[0])))
            foreach (var c in doc.RootElement.GetProperty("cases").EnumerateArray())
                Console.WriteLine(Case(c));
        return 0;
    }

    static string Case(JsonElement c)
    {
        var column = Column(c.GetProperty("column"));
        var m = Package(c.GetProperty("package"));
        var applied = MagazineStack.Apply(column, m, c.GetProperty("ownFit").GetBoolean(), out bool ignored, out string stepsNo);
        var sb = new StringBuilder("{\"name\": ").Append(S(c.GetProperty("name").GetString()));
        sb.Append(", \"topIgnored\": ").Append(ignored ? "true" : "false").Append(", \"stepsNo\": ").Append(S(stepsNo));
        sb.Append(", \"applied\": ").Append(Applied(applied)).Append(", \"places\": [");
        bool first = true;
        foreach (var p in c.GetProperty("places").EnumerateArray())
        {
            int n = p.GetProperty("loaded").GetInt32();
            var at = MagazineStack.Places(applied, n);
            sb.Append(first ? "" : ", ").Append("{\"loaded\": ").Append(n).Append(", \"at\": ").Append(Places(at)).Append('}');
            first = false;
        }
        return sb.Append("]}").ToString();
    }

    // ------------------------------------------------------------------------------------------------ in
    static float[] F(JsonElement o, string k)
    {
        var v = o.GetProperty(k);
        return v.ValueKind == JsonValueKind.Null ? null : v.EnumerateArray().Select(x => (float)x.GetDouble()).ToArray();
    }

    static float N(JsonElement o, string k) => (float)o.GetProperty(k).GetDouble();
    static int I(JsonElement o, string k) => o.GetProperty(k).GetInt32();
    static bool B(JsonElement o, string k) => o.GetProperty(k).GetBoolean();

    static StackColumn Column(JsonElement o) => new StackColumn
    {
        Arrangement = I(o, "arrangement"), Capacity = I(o, "capacity"), VisibleRounds = I(o, "visibleRounds"), Spacing = N(o, "spacing"),
        TopPos = F(o, "topPos"), TopRot = F(o, "topRot"), PerRoundPos = F(o, "perRoundPos"), PerRoundRot = F(o, "perRoundRot"),
        Axis = F(o, "axis"), CurveAxis = F(o, "curveAxis"), Curvature = N(o, "curvature"), Straight = N(o, "straight"), RoundLength = B(o, "roundLength"),
        DoubleAngle = N(o, "doubleAngle"), StartSide = B(o, "startSide"), StraightRounds = I(o, "straightRounds"), BlendRounds = I(o, "blendRounds"),
        FollowerMoves = B(o, "followerMoves"), FollowerRestPos = F(o, "followerRestPos"), FollowerRestRot = F(o, "followerRestRot"),
        FollowerParentPos = F(o, "followerParentPos"), FollowerParentRot = F(o, "followerParentRot"), FollowerOffset = N(o, "followerOffset"),
        FollowerPosePos = F(o, "followerPosePos"), FollowerPoseRot = F(o, "followerPoseRot"), FollowerByLastRound = B(o, "followerByLastRound"),
        Dummies = I(o, "dummies"), DummyStart = I(o, "dummyStart"), TopSteps = F(o, "topSteps"),
    };

    static float? NOpt(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null ? (float?)v.GetDouble() : null;
    static float[] FOpt(JsonElement o, string k) => o.TryGetProperty(k, out var v) && v.ValueKind != JsonValueKind.Null ? F(o, k) : null;

    static PkgMagazine Package(JsonElement o)
    {
        var m = new PkgMagazine();
        if (o.GetProperty("capacity").ValueKind != JsonValueKind.Null) m.Capacity = I(o, "capacity");
        if (o.GetProperty("visibleRounds").ValueKind != JsonValueKind.Null) m.VisibleRounds = I(o, "visibleRounds");
        var s = o.GetProperty("stack");
        if (s.ValueKind == JsonValueKind.Null) return m;
        m.Stack = new PkgStack
        {
            Spacing = NOpt(s, "spacing"), Straight = NOpt(s, "straight"), CurveRadius = NOpt(s, "curveRadius"),
            Straighten = s.TryGetProperty("straighten", out var st) && st.GetBoolean(),
            PerRoundPos = FOpt(s, "perRoundPos"), PerRoundRot = FOpt(s, "perRoundRot"), TopPos = FOpt(s, "topPos"), TopRot = FOpt(s, "topRot"),
            TopSteps = FOpt(s, "topSteps"),
            TopAnyFit = s.TryGetProperty("topAnyFit", out var any) && any.GetBoolean(),
            Lean = NOpt(s, "lean"),
        };
        return m;
    }

    // ------------------------------------------------------------------------------------------------ out
    static string S(string s) => s == null ? "null" : JsonSerializer.Serialize(s);
    static string Num(float x) => ((double)x).ToString("R", CultureInfo.InvariantCulture);
    static string V(float[] a) => a == null ? "null" : "[" + string.Join(", ", a.Select(Num)) + "]";

    static string Applied(StackColumn c)
    {
        var f = new List<string>
        {
            "\"arrangement\": " + c.Arrangement, "\"axis\": " + V(c.Axis), "\"blendRounds\": " + c.BlendRounds, "\"capacity\": " + c.Capacity,
            "\"curvature\": " + Num(c.Curvature), "\"curveAxis\": " + V(c.CurveAxis), "\"doubleAngle\": " + Num(c.DoubleAngle),
            "\"dummies\": " + c.Dummies, "\"dummyStart\": " + c.DummyStart, "\"followerByLastRound\": " + (c.FollowerByLastRound ? "true" : "false"),
            "\"followerMoves\": " + (c.FollowerMoves ? "true" : "false"), "\"followerOffset\": " + Num(c.FollowerOffset),
            "\"followerParentPos\": " + V(c.FollowerParentPos), "\"followerParentRot\": " + V(c.FollowerParentRot),
            "\"followerPosePos\": " + V(c.FollowerPosePos), "\"followerPoseRot\": " + V(c.FollowerPoseRot),
            "\"followerRestPos\": " + V(c.FollowerRestPos), "\"followerRestRot\": " + V(c.FollowerRestRot),
            "\"perRoundPos\": " + V(c.PerRoundPos), "\"perRoundRot\": " + V(c.PerRoundRot), "\"roundLength\": " + (c.RoundLength ? "true" : "false"),
            "\"spacing\": " + Num(c.Spacing), "\"startSide\": " + (c.StartSide ? "true" : "false"), "\"straight\": " + Num(c.Straight),
            "\"straightRounds\": " + c.StraightRounds, "\"topPos\": " + V(c.TopPos), "\"topRot\": " + V(c.TopRot), "\"topSteps\": " + V(c.TopSteps),
            "\"visibleRounds\": " + c.VisibleRounds,
        };
        return "{" + string.Join(", ", f) + "}";
    }

    static string Poses(float[][] pos, float[][] rot) =>
        "[" + string.Join(", ", Enumerable.Range(0, pos.Length).Select(i => "[" + V(pos[i]) + ", " + V(rot[i]) + "]")) + "]";

    static string Places(StackPlaces p)
    {
        if (p == null) return "null";
        return "{\"rounds\": " + Poses(p.RoundPos, p.RoundRot) + ", \"dummies\": " + Poses(p.DummyPos, p.DummyRot) + ", \"follower\": "
               + (p.FollowerPos == null ? "null" : "[" + V(p.FollowerPos) + ", " + V(p.FollowerRot) + "]") + "}";
    }
}
