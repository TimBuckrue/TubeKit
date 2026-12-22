// The offline check of the Levels module's rules (src\Levels\Backend\LevelRules.cs), compiled with that file alone and
// run on RETUBED's .NET by test_levels.py. It prints one JSON object: the scene IDs it made, for the Python side to
// compare with its own MD5, and every assertion that failed.
using System;
using System.Collections.Generic;
using System.Text;
using TubeKit.Backend;

static class LevelRulesCheck
{
    static readonly List<string> failures = new List<string>();
    static int checks;

    static void Is(bool ok, string what)
    {
        checks++;
        if (!ok) failures.Add(what);
    }

    static string Q(string s)
    {
        var sb = new StringBuilder("\"");
        foreach (var c in s)
        {
            if (c == '"' || c == '\\') sb.Append('\\').Append(c);
            else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
            else sb.Append(c);
        }
        return sb.Append('"').ToString();
    }

    static int Main(string[] args)
    {
        // scene IDs: made from content IDs, stable, 32 lower-case hex digits
        var ids = new[]
        {
            "extref://yourname.railkit/Scene/RailKit_Range",
            "extref://yourname.mymod/Scene/Quarry",
            "extref://tubekit.test.levels/Scene/TestFloor",
            "extref://tubekit.test.levels/Scene/TestSlow",
            "",
        };
        var guids = new Dictionary<string, string>();
        foreach (var id in ids)
        {
            var g = LevelRules.MakeSceneGuid(id);
            guids[id] = g;
            Is(g.Length == 32 && g == g.ToLowerInvariant() && LevelRules.IsValidGuid(g), "a made scene ID is 32 lower-case hex digits: " + id);
            Is(LevelRules.MakeSceneGuid(id) == g, "the same content ID makes the same scene ID: " + id);
        }
        Is(guids[ids[1]] != guids[ids[2]], "two content IDs make two scene IDs");
        Is(LevelRules.MakeSceneGuid(null) == LevelRules.MakeSceneGuid(""), "a null content ID is read as empty");

        // level IDs
        Is(LevelRules.IsValidId("RailKit_Range"), "letters, digits, and underscores are an ID");
        Is(LevelRules.IsValidId("_1"), "an ID may start with an underscore or have digits");
        foreach (var bad in new[] { null, "", "my level", "a-b", "a.b", "a/b", "café", "x\n" })
            Is(!LevelRules.IsValidId(bad), "not an ID: " + (bad ?? "null"));

        // scene IDs given by a mod
        Is(LevelRules.IsValidGuid("9970b863e61673f4cb1a96a8180fdb72"), "the Indoor Range's guid is a guid");
        Is(LevelRules.IsValidGuid("9970B863E61673F4CB1A96A8180FDB72"), "upper case is a guid");
        Is(!LevelRules.IsValidGuid("9970b863e61673f4cb1a96a8180fdb7"), "31 digits are not a guid");
        Is(!LevelRules.IsValidGuid("9970b863-e616-73f4-cb1a-96a8180fdb72"), "a dashed form is not a guid");
        Is(!LevelRules.IsValidGuid("g970b863e61673f4cb1a96a8180fdb72"), "a g is not a hex digit");
        Is(!LevelRules.IsValidGuid(null), "null is not a guid");

        // content IDs
        Is(LevelRules.CheckContentId("extref://yourname.railkit/Scene/RailKit_Range") == null, "a mod's scene content ID is valid");
        Is(LevelRules.CheckContentId("extref://nodot/Scene/A") != null, "a module needs a dot");
        Is(LevelRules.CheckContentId("yourname.railkit/Scene/A") != null, "a content ID starts with extref://");
        Is(LevelRules.CheckContentId("extref://a.b") != null, "a content ID has a kind and an ID");
        Is(LevelRules.CheckContentId("extref://a.b/") != null, "a content ID has something after the module");
        Is(LevelRules.CheckContentId("extref://a.b/Scene/A B") != null, "a content ID has no spaces");
        Is(LevelRules.CheckContentId(null) != null, "null is not a content ID");

        // a whole definition
        string ok = "extref://yourname.mymod/Scene/Quarry", g1 = LevelRules.MakeSceneGuid(ok);
        Is(LevelRules.Validate("Quarry", "Quarry", true, ok, g1) == null, "a complete definition is valid");
        Is(LevelRules.Validate("Quarry", "", true, ok, g1) != null, "a definition needs a name");
        Is(LevelRules.Validate("Quarry", "Quarry", false, ok, g1) != null, "a definition needs a Build routine");
        Is(LevelRules.Validate("Bad Id", "Quarry", true, ok, g1) != null, "a definition needs a valid ID");
        Is(LevelRules.Validate("Quarry", "Quarry", true, "extref://x/Scene/Q", g1) != null, "a definition needs a valid content ID");
        Is(LevelRules.Validate("Quarry", "Quarry", true, ok, "1234") != null, "a definition needs a valid scene ID");
        Is(LevelRules.Validate("Quarry", "Quarry", true, ok, LevelRules.IndoorRangeGuid.ToUpperInvariant()) != null,
            "a level may not take the Indoor Range's scene ID");

        // the listing state machine: definition error, mod off, module unavailable, content not up, listing error, listed
        string r;
        Is(LevelRules.Decide("bad", true, "off", "no module", false, "err", out r) == LevelListing.Unavailable && r == "bad", "a definition error comes first");
        Is(LevelRules.Decide(null, true, "the mod is broken", "no module", false, "err", out r) == LevelListing.Off && r == "the mod is broken", "a mod that is off is Off with its reason");
        Is(LevelRules.Decide(null, true, "", null, true, null, out r) == LevelListing.Off && r.Length > 0, "Off always has a reason");
        Is(LevelRules.Decide(null, false, "", "no module", true, null, out r) == LevelListing.Unavailable && r == "no module", "an unavailable module makes the level unavailable");
        Is(LevelRules.Decide(null, false, "", null, false, null, out r) == LevelListing.Waiting && r.Length > 0, "before the content system is up a level waits");
        Is(LevelRules.Decide(null, false, "", null, false, "stale", out r) == LevelListing.Waiting, "an old listing error does not count before the content system is up");
        Is(LevelRules.Decide(null, false, "", null, true, "no Indoor Range", out r) == LevelListing.Unavailable && r == "no Indoor Range", "a listing error makes the level unavailable");
        Is(LevelRules.Decide(null, false, "", null, true, null, out r) == LevelListing.Listed && r == "", "otherwise the level is listed, with no reason");

        // which level owns an ID
        var claims = new LevelClaims();
        string holder;
        Is(claims.TryClaim("extref://a.b/Scene/X", "mod A's level X", out holder), "a free ID is claimed");
        Is(claims.TryClaim("extref://a.b/Scene/X", "mod A's level X", out holder), "the owner claims its ID again");
        Is(!claims.TryClaim("EXTREF://A.B/Scene/X", "mod B's level Y", out holder) && holder == "mod A's level X", "another level cannot take an ID, in any case, and learns the owner");
        Is(claims.Count == 1, "one ID is held once");

        // the placeholder tile: one copy per filled panel, gone for good after Remove
        var tile = new LevelTileState();
        Is(tile.IsShown, "a new tile is shown");
        Is(!tile.Needs(1, false), "a tile waits until the panel's own levels are in its grid");
        Is(tile.Needs(1, true), "a filled panel without a copy needs one");
        tile.Put(1);
        Is(!tile.Needs(1, true) && tile.Copies == 1 && tile.Placed == 1, "a panel gets one copy only");
        tile.Put(1);
        Is(tile.Placed == 1, "putting a copy twice counts once");
        Is(tile.Needs(2, true), "a panel built later needs a copy too");
        tile.Put(2);
        tile.Lost(1);
        Is(tile.Needs(1, true) && tile.Copies == 1, "a panel whose copy was destroyed gets a new one");
        Is(tile.Remove() == 1 && !tile.IsShown && tile.Copies == 0 && tile.Taken == 1, "Remove takes every copy");
        Is(tile.Remove() == 0, "a second Remove does nothing");
        Is(!tile.Needs(3, true), "a removed tile never comes back");
        tile.Put(3);
        Is(tile.Copies == 0, "a removed tile takes no new copy");

        // the ambient light in linear space: color x intensity, then sRGB to linear, as Unity's flat ambient light
        Func<float, float, bool> near = (a, b) => Math.Abs(a - b) < 1e-4f;
        var a1 = LevelRules.AmbientLinear(new[] { 0.5f, 0.5f, 0.55f }, 1f);
        Is(near(a1[0], 0.21404f) && near(a1[2], 0.26327f), "intensity 1: each channel of the color from sRGB to linear (0.5 is 0.21404)");
        var a2 = LevelRules.AmbientLinear(new[] { 0.25f, 0.25f, 0.25f }, 2f);
        Is(near(a2[0], 0.21404f), "intensity 2 doubles the color before the conversion, as the editor's RenderSettings.ambientLight does: 0.25 x 2 is 0.5, 0.21404 linear");
        Is(!near(a2[0], 2f * LevelRules.AmbientLinear(new[] { 0.25f, 0.25f, 0.25f }, 1f)[0]), "not the linear color times the intensity: that was the game's old ambient, darker than the editor above 1");
        var a3 = LevelRules.AmbientLinear(new[] { 0.02f, 0f, 1f }, 1f);
        Is(near(a3[0], 0.02f / 12.92f) && a3[1] == 0f && near(a3[2], 1f), "the linear part of the curve below 0.04045, 0 and 1 kept");
        Is(LevelRules.AmbientLinear(new[] { 0.5f, 0.5f, 0.5f }, 0f)[0] == 0f, "intensity 0 is no light");

        // the default strip lists
        Is(Array.IndexOf(LevelRules.IndoorRangeStripRoots, "Lighting") >= 0 && Array.IndexOf(LevelRules.IndoorRangeStripRoots, "Ground") >= 0, "the default strip list has the Indoor Range's lights and ground");
        foreach (var k in LevelRules.AlwaysKept)
            Is(Array.IndexOf(LevelRules.IndoorRangeStripRoots, k) < 0, "the default strip list never has " + k);

        var sb = new StringBuilder("{\"checks\": ").Append(checks).Append(", \"guids\": {");
        bool first = true;
        foreach (var kv in guids)
        {
            if (!first) sb.Append(", ");
            first = false;
            sb.Append(Q(kv.Key)).Append(": ").Append(Q(kv.Value));
        }
        sb.Append("}, \"failures\": [");
        for (int i = 0; i < failures.Count; i++) sb.Append(i > 0 ? ", " : "").Append(Q(failures[i]));
        sb.Append("]}");
        Console.WriteLine(sb.ToString());
        return failures.Count == 0 ? 0 : 1;
    }
}
