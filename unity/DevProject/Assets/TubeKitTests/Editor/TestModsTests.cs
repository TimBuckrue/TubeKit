// The test mods' own helpers: the import of a converted package into the Imported profile (Batch.ImportFirstGame
// -tkPackage) gives the profile the package's definitions and the TubeKit version its items need, so the profile exports.
// On a made-up package with a magazine fit of its own, in the test's scratch folder, never the project's Imported.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TestModsTests
    {
        const string Package = @"{""format"": ""tubekit.items"", ""version"": 2, ""minReader"": 2,
  ""definitions"": [ { ""kind"": ""magazineFit"", ""id"": ""MadeUpFit"", ""name"": ""Made-up fit"", ""template"": ""RC_Magazine_GPistol_9mm_FullSize"" } ],
  ""materials"": [ { ""id"": ""Grey"", ""color"": [0.4, 0.4, 0.4] } ],
  ""items"": [
    { ""id"": ""MadeUpMag"", ""kind"": ""magazine"", ""name"": ""Made-up magazine"",
      ""nodes"": [ { ""name"": ""Body"", ""primitive"": ""cube"", ""materials"": [""Grey""], ""pos"": [0, -0.04, 0], ""scale"": [0.028, 0.13, 0.038] } ],
      ""magazine"": { ""template"": ""GPistol_9mm_17rd_Magazine"", ""fit"": ""own:MadeUpFit"", ""colliders"": ""template"" } },
    { ""id"": ""MadeUpPistol"", ""kind"": ""firearm_from_template"", ""name"": ""Made-up pistol"",
      ""nodes"": [ { ""name"": ""Slide"", ""primitive"": ""cube"", ""materials"": [""Grey""], ""pos"": [0, 0.0082, 0.092], ""scale"": [0.0255, 0.035, 0.184] } ],
      ""firearm"": { ""template"": ""G17Gen3"", ""parts"": [ { ""role"": ""slide"", ""node"": ""Slide"" } ], ""hideTemplate"": ""bound"", ""fits"": [""own:MadeUpFit""] } }
  ]}";

        [TkTest]
        static void ImportedProfileGetsTheDefinitions()
        {
            string pkg = Ctx.Disk("pkg");
            File.WriteAllText(Path.Combine(pkg, "items.json"), Package);
            var log = new List<string>();
            var profile = TestMods.ImportFirstGame(null, pkg, log, Ctx.AssetDir + "/Imported", Ctx.AssetDir + "/Profile");
            T.Need(profile != null, "a profile: " + string.Join(" | ", log));
            T.Equal(2, profile.items.Count, "the two items: " + string.Join(" | ", log));
            T.Equal("magazineFit:MadeUpFit", string.Join(",", profile.definitions.Select(d => (d.kind == DefinitionKind.Caliber ? "caliber" : "magazineFit") + ":" + d.id)),
                    "the package's definition is the profile's");
            T.Equal(ItemExporter.TemplateKindsVersion, profile.tubeKitVersion, "the TubeKit version the items need");
            T.True(log.Any(l => l.Contains("definition magazine fit MadeUpFit")), "the log names the definition: " + string.Join(" | ", log));
            Issues.NoErrors(ModBuild.Check(profile), "the profile's checks");

            // the step that stopped before: the export of the profile's items with its definitions
            var r = Exp.Build(new ExportOptions { Profile = profile }, profile.items.ToArray());
            Issues.NoErrors(r.Issues, "the export with the profile's definitions");
            T.Need(r.Checked != null && r.Checked.Error == null, "the reader reads it: " + r.Checked?.Error);
            T.Equal(1, r.Checked.Definitions.Count, "one definition in the package");
            T.Empty(r.Checked.Skipped.Select(s => s.Key + ": " + s.Value), "items the reader skipped");

            // again: the definition replaces itself, not a second copy
            var again = TestMods.ImportFirstGame(null, pkg, new List<string>(), Ctx.AssetDir + "/Imported", Ctx.AssetDir + "/Profile");
            T.Equal(1, again.definitions.Count, "one definition after a second import");
            AssetDatabase.SaveAssets();
        }

        [TkTest]
        static void NeededVersion()
        {
            var prop = Items.SimpleProp("VersionProp");
            T.Equal("1.0.0", TestMods.NeededVersion(new[] { prop }, false), "props only");
            T.Equal(ItemExporter.TemplateKindsVersion, TestMods.NeededVersion(new[] { prop }, true), "props with definitions");
            var gun = Items.Root("VersionGun");
            gun.AddComponent<TubeKitFirearm>().template = "G17Gen3";
            T.Equal(ItemExporter.TemplateKindsVersion, TestMods.NeededVersion(new[] { prop, gun }, false), "with a gun");
        }
    }
}
