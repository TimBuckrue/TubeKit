// Glove skins (item package format 7): TubeKit Gloves exported into format 7 with its material block and maps of the
// right kinds, the editor's checks and the version gate, the import and its round trip, the starter, and the UV layout
// picture drawn from a made-up mesh. Made-up textures and meshes only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class GloveTests
    {
        const string Template = "Gloves_Tactical_1";

        /// <summary>A glove with the shared art's maps, no node: the template's pickup object.</summary>
        static GameObject Glove(string id, bool maps = true)
        {
            var root = Items.Root(id);
            var g = root.AddComponent<TubeKitGloves>();
            g.template = Template;
            if (maps)
            {
                var art = Art.Shared;
                g.baseMap = art.CanvasColor;
                g.normalMap = art.CanvasNormal;
                g.packedMap = art.SteelMetal;
            }
            return root;
        }

        static Issue ExpectError(GameObject root, string what, params string[] phrases)
        {
            ExportCache.Bump();
            var v = ItemExporter.Validate(root);
            var i = Issues.Expect(v, IssueLevel.Error, what + " (Validate)", phrases);
            var r = Exp.Build(root);
            T.False(r.Ok, what + ": Build does not pass it");
            Issues.Expect(r.Issues, IssueLevel.Error, what + " (Build)", phrases);
            return i;
        }

        static bool Linear(ExportResult r, string path)
        {
            T.Need(path != null && r.Build.Files.ContainsKey(path), "the package has the file " + path);
            T.Need(ImportFiles.ReadTexture(r.Build.Files[path], out var h, out string why), path + " reads: " + why);
            return h.Linear;
        }

        [TkTest]
        static void ExportWritesFormatSevenAndTheMaps()
        {
            var root = Glove("TestGlove");
            var g = root.GetComponent<TubeKitGloves>();
            g.tint = new OptionalColor(new Color(1f, 0.8f, 0.8f, 1f));
            g.normalStrength = new OptionalFloat(0.7f);
            var it = Exp.One(root, out var r);
            T.Equal(PackageReader.GlovesKind, it.Kind, "kind");
            T.Equal(PackageReader.GlovesVersion, r.Checked.Version, "version 7");
            T.Equal(1, r.Checked.MinReader, "minReader stays 1: an older reader skips the kind");
            T.NotNull(it.Gloves, "the gloves object");
            T.Equal(Template, it.Gloves.Template, "template");
            T.False(Linear(r, it.Gloves.Base), "the base map is a color map");
            T.True(Linear(r, it.Gloves.Normal), "the normal map is linear");
            T.True(Linear(r, it.Gloves.Packed), "the packed map is linear");
            T.Near(new[] { 1f, 0.8f, 0.8f, 1f }, it.Gloves.Color, 1e-4f, "the tint");
            T.True(it.Gloves.NormalScale.HasValue && Mathf.Abs(it.Gloves.NormalScale.Value - 0.7f) < 1e-4f, "the normal strength");
            T.False(it.HasMass, "no mass: the template's");
            T.Equal(0, it.Nodes.Count, "no node: the template's pickup object");
            string json = r.Build.ToJson();
            T.True(json.Contains("\"kind\": \"gloves\""), "the text names the kind");
            T.True(json.Contains("\"material\": {"), "the text has the material block: " + json);
            Issues.Expect(r.Issues, IssueLevel.Info, "the note on the template's pickup object", "pickup object is the template's");
            T.Empty(r.Issues.Where(i => i.Level == IssueLevel.Warning).Select(i => i.Message), "warnings");

            // the least: a base map, nothing else written
            var least = Glove("LeastGlove", false);
            least.GetComponent<TubeKitGloves>().baseMap = Art.Shared.CanvasColor;
            var l = Exp.One(least, out var rl).Gloves;
            T.True(l.Normal == null && l.Packed == null && l.Color == null && !l.NormalScale.HasValue, "the template's normal, packed, tint, and strength");
            T.False(rl.Build.ToJson().Contains("\"normal\""), "no normal map in the text");
        }

        [TkTest]
        static void ChecksSayWhatToFix()
        {
            var noBase = Glove("NoBaseGlove", false);
            var i = ExpectError(noBase, "no base map", "no Base Map");
            T.True(i != null && i.Context == noBase.GetComponent<TubeKitGloves>(), "the error selects TubeKit Gloves");

            var noTemplate = Glove("NoTemplateGlove");
            noTemplate.GetComponent<TubeKitGloves>().template = "";
            ExpectError(noTemplate, "no template", "has no template", "Gloves_Tactical_1");

            var two = Glove("TwoKindsGlove");
            two.AddComponent<TubeKitRound>().template = "Round_9x19mm_FMJ_115gr";
            ExpectError(two, "a glove and a round on one root", "one kind");

            // a color texture as the normal map, and an sRGB one as the packed map: warnings, each with its fix
            var wrong = Glove("WrongMapsGlove");
            wrong.GetComponent<TubeKitGloves>().normalMap = Art.Shared.CrateColor;
            wrong.GetComponent<TubeKitGloves>().packedMap = Art.Shared.CanvasColor;
            ExportCache.Bump();
            var v = ItemExporter.Validate(wrong);
            var n = Issues.Expect(v, IssueLevel.Warning, "a normal map not imported as one", "not imported as a normal map");
            T.Equal("Import as a normal map", n?.FixLabel, "its fix's button");
            var p = Issues.Expect(v, IssueLevel.Warning, "an sRGB packed map", "imported as sRGB");
            T.Equal("Turn off sRGB", p?.FixLabel, "its fix's button");

            // a node that draws: the pickup object is the glove's own, and the note is gone
            var drawn = Glove("DrawnPickupGlove");
            Items.Prim(drawn, PrimitiveType.Cube, "Pickup", Mats.Plain("Pickup_Drawn", Color.gray), Vector3.zero, null, new Vector3(0.08f, 0.03f, 0.1f));
            var it = Exp.One(drawn, out var rd);
            T.Equal(1, it.Nodes.Count, "the pickup's node");
            T.False(rd.Issues.Any(x => x.Message.Contains("pickup object is the template's")), "no note");
        }

        [TkTest]
        static void GlovesNeedTheirTubeKit()
        {
            string folder = Ctx.Assets("GloveMod");
            var glove = Items.SavePrefab(Glove("OldTkGlove"), folder);
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "0.9.0";
            profile.items.Add(glove);
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r = Exp.Build(new ExportOptions { Profile = profile }, glove);
            Issues.NoErrors(r.Issues, "the mod builds");
            var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than a glove needs", "glove", ItemExporter.GlovesVersion);
            T.Equal("tubeKitVersion", w?.Path, "it is about the profile's TubeKit Version");
            T.Equal("Set TubeKit Version to " + ItemExporter.GlovesVersion, w?.FixLabel, "the fix's button");
            w.Fix();
            T.Equal(ItemExporter.GlovesVersion, profile.tubeKitVersion, "the fix sets the version");
            var again = Exp.Build(new ExportOptions { Profile = profile }, glove);
            T.False(again.Issues.Any(i => i.Message.Contains("needs TubeKit")), "no version warning at the version");
        }

        [TkTest]
        static void ImportRoundTrip()
        {
            var root = Glove("RoundTripGlove");
            root.GetComponent<TubeKitGloves>().tint = new OptionalColor(new Color(0.9f, 0.9f, 1f, 1f));
            string pkg = Ctx.Disk("pkg");
            var e = ItemExporter.Export(new[] { root }, pkg, new ExportOptions { Source = "TubeKit tests" });
            T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
            var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
            var g = imp.Prefabs[0].GetComponent<TubeKitGloves>();
            T.Need(g != null, "the imported prefab has TubeKit Gloves");
            T.Equal(Template, g.template, "template");
            T.True(g.baseMap != null && g.normalMap != null && g.packedMap != null, "the three maps are the imported textures");
            T.True(g.tint.set && !g.normalStrength.set && !g.mass.set, "the tint set, the rest the template's");
            T.Empty(PackageImporter.RoundTripDiff(pkg, Ctx.AssetDir + "/Again"), "round trip of a glove");

            // the format's own vector: every field of a glove, the least, and an empty node list
            string vector = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "items", "vectors", "ok_gloves"));
            T.Need(File.Exists(Path.Combine(vector, "items.json")), "the vector is at " + vector);
            T.Empty(PackageImporter.RoundTripDiff(vector, Ctx.AssetDir + "/Vector"), "round trip of the ok_gloves vector");
        }

        [TkTest]
        static void StarterMakesAGlove()
        {
            string folder = Ctx.AssetDir + "/Starter";
            Files.EnsureAssetFolder(folder);
            var asset = Starters.Make(StarterKind.Gloves, folder + "/Gloves.prefab", "StarterGloves", "Starter Gloves", null, false, out string why);
            T.Need(asset != null, "the starter made a prefab: " + why);
            var g = asset.GetComponent<TubeKitGloves>();
            T.Need(g != null, "it has TubeKit Gloves");
            T.Equal(Starters.GloveTemplate, g.template, "the template");
            T.NotNull(g.baseMap, "a base map of its own");
            T.True(AssetDatabase.GetAssetPath(g.baseMap).StartsWith(folder + "/"), "saved beside the prefab");
            var it = Exp.One(asset, out _);
            T.Equal(PackageReader.GlovesKind, it.Kind, "it exports as a glove");
        }

        [TkTest]
        static void UvLayoutIsLinesOnly()
        {
            // two triangles that fill the UV square, as a hand's mesh holds them
            var hand = new HandMeshHand { Vertices = 4, Uvs = new[] { 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f } };
            hand.Submeshes.Add(new[] { 0, 1, 2, 0, 2, 3 });
            const int size = 64;
            var px = GloveLayout.Draw(new[] { hand, null }, size);
            int lines = 0, clear = 0, other = 0;
            foreach (var c in px)
            {
                if (c.a == 0) clear++;
                else if (c.r == 0 && c.g == 0 && c.b == 0 && c.a == 255) lines++;
                else other++;
            }
            T.Equal(0, other, "only black lines on a clear background");
            T.True(lines >= 4 * size - 4, "the square's edges and its diagonal are drawn: " + lines);
            T.True(clear > size * size / 2, "most of the picture is clear: " + clear);
            T.Equal((byte)255, px[0].a, "UV (0, 0) is the bottom left pixel, on a line");
            T.Equal((byte)0, px[(size / 4) * size + 3 * size / 4].a, "inside a triangle nothing is drawn");

            string file = GloveLayout.FileFor("TkTest:Glove");
            string settings = Path.Combine(Ctx.ProjectFolder, "UserSettings", "TubeKit");
            T.True(file.StartsWith(settings, StringComparison.OrdinalIgnoreCase), "it goes to UserSettings\\TubeKit: " + file);
            T.False(file.StartsWith(Path.Combine(Ctx.ProjectFolder, "Assets"), StringComparison.OrdinalIgnoreCase), "never into the project's assets");
            T.True(Path.GetFileName(file) == "UV Layout TkTest_Glove.png", "its name: " + Path.GetFileName(file));
            try
            {
                T.Equal(file, GloveLayout.WritePixels(px, size, file, out string why), "written: " + why);
                var back = Pixels.DecodePng(File.ReadAllBytes(file), out int w, out int h);
                T.True(back != null && w == size && h == size, "it reads back as a " + size + " pixel square");
            }
            finally { if (File.Exists(file)) File.Delete(file); }

            // a glove the hand sheet does not have: the line that says how to read it
            T.Equal("The hand sheet has no model of Gloves_Nope. Read it with: python tubekit.py hands --gloves Gloves_Nope", GloveLayout.ReadLine("Gloves_Nope"), "the read line");
            T.True(GloveLayout.Write("Gloves_Nope_" + Guid.NewGuid().ToString("N"), out string no) == null && no.StartsWith("The hand sheet has no model of"), "no picture without the model");
        }
    }
}
