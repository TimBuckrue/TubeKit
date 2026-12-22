// What a beginner meets first: the starters select the prefab, a scene copy with changes is a warning with Apply to
// Prefab and Revert, the checklist line of the content list names an old game build, one name for each step, the
// content refresh's words, the VendO line's places, and the documentation's pages.
using System.Collections.Generic;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class BeginnerFixesTests
    {
        [TkTest]
        static void StarterSelectsThePrefab()
        {
            var asset = Starters.Make(StarterKind.Prop, Ctx.AssetDir + "/Prop.prefab", "Prop", "Prop", null, true, out string why);
            T.Need(asset != null, "the starter made the item: " + why);
            T.True(!EditorUtility.IsPersistent(asset), "with inScene the starter returns the scene copy");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Ctx.AssetDir + "/Prop.prefab");
            T.Need(prefab != null, "the prefab is saved");
            Starters.SelectMade(asset, prefab);
            T.True(Selection.activeObject == prefab, "the prefab asset is selected, not the copy");
            Starters.SelectMade(asset, null);
            T.True(Selection.activeGameObject == asset, "without a prefab, the copy is selected");
            T.Equal(0, SceneCopies.Check(new[] { prefab }).Count, "a fresh copy has no changes");
        }

        [TkTest]
        static void SceneCopyWithChangesIsAWarning()
        {
            var prefab = Items.SavePrefab(Items.SimpleProp("Copied"), Ctx.AssetDir);
            var copy = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            copy.transform.position = new Vector3(3f, 1f, 2f);
            copy.transform.rotation = Quaternion.Euler(0f, 40f, 0f);
            T.Equal(0, SceneCopies.Check(new[] { prefab }).Count, "the copy's own place and turn do not count");

            var item = copy.GetComponent<TubeKitItem>();
            item.mass = 7.5f;
            PrefabUtility.RecordPrefabInstancePropertyModifications(item);
            var list = SceneCopies.Check(new[] { prefab });
            T.Equal(1, list.Count, "one warning for the changed copy");
            var i = list.Count > 0 ? list[0] : null;
            T.Need(i != null, "the issue");
            T.Equal(IssueLevel.Warning, i.Level, "a warning");
            T.Equal("Copied", i.ItemId, "the item's ID");
            T.True(i.Context == copy, "a click selects the copy");
            T.Equal("The scene copy of Copied has changes its prefab does not have. Only the prefab goes into the mod.", i.Message, "the message");
            T.Equal(SceneCopies.ApplyLabel, i.FixLabel, "the first button");
            T.Equal(SceneCopies.RevertLabel, i.Fix2Label, "the second button");
            T.Need(SceneCopies.Of(copy) != null, "the copy's inspector shows it too");
            T.True(SceneCopies.Of(prefab) == null, "the prefab's own inspector does not");
            T.Equal(0, SceneCopies.Check(new GameObject[0]).Count, "only the mod's items count");

            i.Fix();
            T.Near(7.5f, prefab.GetComponent<TubeKitItem>().mass, 1e-5f, "Apply to Prefab puts the change into the prefab");
            T.Equal(0, SceneCopies.Check(new[] { prefab }).Count, "no warning after Apply to Prefab");

            Items.Child(copy, "Extra");
            var again = SceneCopies.Check(new[] { prefab });
            T.Equal(1, again.Count, "an added object counts");
            if (again.Count > 0) again[0].Fix2();
            T.True(copy.transform.Find("Extra") == null, "Revert takes the added object off the copy");
            T.Equal(0, SceneCopies.Check(new[] { prefab }).Count, "no warning after Revert");
        }

        [TkTest]
        static void UnityVersionLine()
        {
            T.True(TubeKitWindow.UnityLine("6000.3.3f1") == null, "the right Unity has no line");
            T.Equal("This is Unity 6000.3.31f1. TubeKit is made for Unity 6000.3.3f1.", TubeKitWindow.UnityLine("6000.3.31f1"), "the look-alike version");
            T.True(TubeKitWindow.UnityLine("6000.3.4f1") != null, "another patch has the line");
            T.True(TubeKitWindow.UnityLine(Application.unityVersion) == null, "this editor is the right one");
        }

        [TkTest]
        static void ContentListLine()
        {
            T.Equal("Game content list: 3 items", ContentList.ChecklistLine(3, "v200599", "v200599", out bool a), "the same build");
            T.False(a, "the same build is fine");
            T.Equal("Game content list: 3 items, from game build v200596. RETUBED now has v200599.",
                    ContentList.ChecklistLine(3, "v200596", "v200599", out bool b), "another build");
            T.True(b, "another build is marked");
            ContentList.ChecklistLine(1, null, "v200599", out bool c);
            T.False(c, "a list without a stamp is not marked");
            ContentList.ChecklistLine(1, "v200596", null, out bool d);
            T.False(d, "an unknown RETUBED build is not marked");
            T.Equal("v200599", TubeKitSettings.BuildIn("{\"version\": \"0.2.17\", \"game_build\": \"v200599\"}"), "release.json's build");
            T.True(TubeKitSettings.BuildIn("{\"version\": \"0.2.17\"}") == null, "no build in release.json");
            T.True(TubeKitSettings.BuildIn("not json") == null, "a broken release.json");
        }

        [TkTest]
        static void OneNamePerStep()
        {
            T.Equal("Build and Install", StepTools.StepName(ModStep.Install), "the install step is named as its button");
            T.Equal("Test in Game", StepTools.StepName(ModStep.Test), "the test step is named as its button");
            T.Equal("Make Zip", StepTools.StepName(ModStep.Package), "the zip step is named as its button");
            T.Equal("Build", StepTools.StepName(ModStep.Build), "the build step");
        }

        [TkTest]
        static void ContentRefreshWords()
        {
            T.True(ContentRefresh.Text.Contains("prefabs"), "the dialog says the prefabs are read");
            T.False(ContentRefresh.Text.Contains("20 seconds"), "no more 20 seconds");
            T.Equal("Refreshing the content list, 12 s of about 30", ContentRefresh.Running(12), "the running line");
            T.Equal("Refreshing the content list, 50 s. It stops at 15 minutes.", ContentRefresh.Running(50), "the running line after the usual time");
        }

        [TkTest]
        static void VendoLineSaysWhere()
        {
            T.Equal("Listed in Tools and Toys in sandbox levels.", ListFields.WhereListed(new List<string>()), "no folders");
            T.Equal("Listed in the game's Gloves folder in sandbox levels.", ListFields.WhereListed(new List<string>(), "", "the game's Gloves folder"), "a glove with no folders");
            T.Equal("Listed in Tools and Toys in sandbox levels, and in the Hub and the Facility from level 2.",
                    ListFields.WhereListed(new List<string>(), ListFields.HubPlaces(true, true, 2, 0)), "an item sold from level 2");
            T.Equal(", and in the Hub and the Facility from the start", ListFields.HubPlaces(true, true, 1, 0), "level 1 is the start");
            T.Equal(", and on chips in Facility VendOs", ListFields.HubPlaces(true, false, 2, 4), "chips only");
            T.Equal("", ListFields.HubPlaces(false, true, 2, 0), "the Hub part off");
            T.True(ListFields.WhereListed(new List<string> { "own:MyFolder" }).StartsWith("Listed in the mod's folder MyFolder in sandbox levels, when"), "an own folder");
        }

        [TkTest]
        static void DocumentationPages()
        {
            string root = Ctx.DiskDir;
            string tools = System.IO.Path.Combine(root, "tools");
            string docs = System.IO.Path.Combine(root, "docs");
            System.IO.Directory.CreateDirectory(tools);
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(docs, "weenies"));
            string script = System.IO.Path.Combine(tools, "tubekit.py");
            System.IO.File.WriteAllText(script, "");
            T.True(Menus.DocsFile(script, Menus.GuidePage) == null, "no page yet");
            System.IO.File.WriteAllText(System.IO.Path.Combine(docs, "weenies", "README.md"), "# TubeKit 4 Weenies\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(docs, "UNITY.md"), "# TubeKit for Unity\n");
            T.Equal(System.IO.Path.Combine(docs, "weenies", "README.md"), Menus.DocsFile(script, Menus.GuidePage), "Documentation opens the weenies index");
            T.Equal(System.IO.Path.Combine(docs, "UNITY.md"), Menus.DocsFile(script, Menus.ManualPage), "Unity Manual opens UNITY.md");
        }
    }
}
