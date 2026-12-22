// A mod profile: the checks of its fields, and Prepare, which writes the TubeKit project
// and runs no tool.
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ProfileTests
    {
        static TubeKitModProfile Good(string assembly = "TkTestProfile")
        {
            var item = Items.SavePrefab(Items.SimpleProp("ProfileProp"), Ctx.AssetDir + "/Items");
            var p = ScriptableObject.CreateInstance<TubeKitModProfile>();
            p.name = "Test Profile";
            p.guid = "tubekit.test.profile";
            p.modName = "Profile Test";
            p.version = "1.2.3";
            p.author = "TubeKit_Tests";
            p.description = "A mod made by TubeKit's tests.";
            p.zipNamespace = "TubeKit_Tests";
            p.assemblyName = assembly;
            p.tubeKitVersion = "0.9.0";
            p.items.Add(item);
            p.source = "TubeKit tests";
            p.code = ModCodeMode.Generated;
            AssetDatabase.CreateAsset(p, Ctx.AssetDir + "/Profile.asset");
            return p;
        }

        static void Bad(TubeKitModProfile p, string what, params string[] phrases)
        {
            var issues = ModBuild.Check(p);
            T.Need(issues != null, "Check returned a list");
            Issues.Expect(issues, IssueLevel.Error, what, phrases);
        }

        [TkTest]
        static void GoodProfileHasNoErrors()
        {
            var issues = ModBuild.Check(Good());
            T.Need(issues != null, "Check returned a list");
            Issues.NoErrors(issues, "a good profile");
        }

        [TkTest]
        static void GuidRule()
        {
            var p = Good();
            p.guid = "Profile Test";
            Bad(p, "a GUID with capitals and a space", "GUID");
            p.guid = "";
            Bad(p, "an empty GUID", "GUID");
        }

        [TkTest]
        static void VersionRule()
        {
            var p = Good();
            p.version = "1.0";
            Bad(p, "a version of two numbers", "version");
            p.version = "one";
            Bad(p, "a version that is not numbers", "version");
        }

        [TkTest]
        static void NameRule()
        {
            var p = Good();
            p.modName = "";
            Bad(p, "an empty mod name", "name");
        }

        [TkTest]
        static void AuthorRule()
        {
            var p = Good();
            p.zipNamespace = "";     // then the author is the first part of the zip's name
            p.author = "two words";
            Bad(p, "an author with a space, used as the zip's namespace", "author");
        }

        [TkTest]
        static void NamespaceRule()
        {
            var p = Good();
            p.zipNamespace = "bad-name";
            Bad(p, "a zip namespace with a hyphen", "namespace", "zip");
        }

        [TkTest]
        static void AssemblyRule()
        {
            var p = Good();
            p.assemblyName = "Bad Name";
            Bad(p, "an assembly name with a space", "assembly", "DLL");
        }

        [TkTest]
        static void TubeKitVersionRule()
        {
            var p = Good();
            p.tubeKitVersion = "latest";
            Bad(p, "a TubeKit version that is not numbers", "TubeKit");
        }

        [TkTest]
        static void ItemsRule()
        {
            var p = Good();
            p.items.Clear();
            Issues.ExpectWarningOrError(ModBuild.Check(p), "a profile with no items and generated code", "item");
            p.items.Add(null);
            Issues.ExpectWarningOrError(ModBuild.Check(p), "an empty slot in the item list", "item");
            p.items.Clear();
            var plain = PrefabUtility.SaveAsPrefabAsset(new GameObject("NotAnItem"), Ctx.AssetDir + "/NotAnItem.prefab");
            p.items.Add(plain);
            Bad(p, "a prefab without a TubeKit Item", "TubeKit Item", "item");
        }

        [TkTest]
        static void SameItemIdTwice()
        {
            var p = Good();
            var other = Items.SavePrefab(Items.SimpleProp("ProfileProp"), Ctx.AssetDir + "/Other");
            p.items.Add(other);
            var issues = ModBuild.Check(p);
            var r = issues != null && issues.HasErrors ? null : ModBuild.Prepare(p);
            T.True((issues != null && issues.HasErrors) || (r != null && !r.Ok), "two items with one ID stop the build at Check or Prepare");
        }

        [TkTest]
        static void OwnSourceRules()
        {
            var p = Good();
            p.code = ModCodeMode.OwnSource;
            p.sourceFolder = "";
            Bad(p, "own source with no folder", "source", "folder");
            p.sourceFolder = Ctx.Assets("ModSource");     // an empty folder: a .cs file inside Assets would be compiled
            Bad(p, "own source inside Assets", "inside Assets", "Assets");
            p.sourceFolder = "NoSuchFolderForTubeKitTests";
            Bad(p, "own source in a folder that is not there", "NoSuchFolderForTubeKitTests", "folder");
        }

        [TkTest]
        static void ExtraFilesRule()
        {
            var p = Good();
            p.extraFiles.Add("NoSuchFile.bundle");
            Bad(p, "an extra file that is not there", "NoSuchFile");
        }

        /// <summary>A picture asset in the test's folder, written as a file of this extension (.png, .jpg, or .tga).</summary>
        static Texture2D Picture(string name, string ext)
        {
            var t = new Texture2D(16, 4, TextureFormat.RGBA32, false);
            t.SetPixels32(Art.Fill(16, 4, new Color32(255, 255, 255, 255)));
            t.Apply();
            byte[] bytes = ext == ".png" ? t.EncodeToPNG() : ext == ".jpg" ? t.EncodeToJPG() : t.EncodeToTGA();
            Object.DestroyImmediate(t);
            string asset = Ctx.AssetDir + "/" + name + ext;
            File.WriteAllBytes(Files.Full(asset), bytes);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceSynchronousImport);
            return T.Need(AssetDatabase.LoadAssetAtPath<Texture2D>(asset), "the picture " + name + ext + " imported");
        }

        static TubeKitVendoButton Button(string id, GameObject item) =>
            new TubeKitVendoButton { id = id, name = id.ToUpperInvariant(), opens = VendoButtonOpens.Item, item = item };

        [TkTest]
        static void VendoButtonDefaults()
        {
            var b = new TubeKitVendoButton();
            T.True(b.sandboxOnly, "Sandbox Only is checked by default");
            T.Equal(VendoButtonOpens.Item, b.opens, "a press opens an item by default");
            T.Equal(0, ScriptableObject.CreateInstance<TubeKitModProfile>().vendoButtons.Count, "a new profile has no VendO buttons");
            var p = Good();
            p.vendoButtons.Add(Button("Crates", p.items[0]));
            p.vendoButtons.Add(new TubeKitVendoButton { id = "Shop", name = "SHOP", opens = VendoButtonOpens.Folder, folder = "game:ToolsAndToys", sandboxOnly = false });
            Issues.Expect(ModBuild.Check(p), IssueLevel.Warning, "buttons with TubeKit Version 0.9.0", "VendO buttons need TubeKit " + ItemExporter.VendoButtonsVersion);
            var old = Issues.Find(ModBuild.Check(p), IssueLevel.Warning, "VendO buttons need TubeKit");
            T.True(old != null && old.FixLabel == "Set TubeKit Version to " + ItemExporter.VendoButtonsVersion && old.Fix != null,
                   "the warning has the button that sets the version: " + (old?.FixLabel ?? "no warning"));
            old.Fix();
            T.Equal(ItemExporter.VendoButtonsVersion, p.tubeKitVersion, "the button sets TubeKit Version");
            p.tubeKitVersion = ItemExporter.VendoButtonsVersion;
            Issues.NoErrors(ModBuild.Check(p), "an item button and a folder button");
            T.Equal(null, Issues.Find(ModBuild.Check(p), IssueLevel.Warning, "VendO button"), "no warning about good buttons");
        }

        [TkTest]
        static void VendoButtonRules()
        {
            var p = Good();
            var prop = p.items[0];
            p.vendoButtons.Add(Button("bad id", prop));
            Bad(p, "a button ID with a space", "letters, digits, and underscores");
            p.vendoButtons.Clear();
            p.vendoButtons.Add(Button("Crates", prop));
            p.vendoButtons.Add(Button("Crates", prop));
            Bad(p, "two buttons with one ID", "Two VendO buttons use the ID Crates");
            p.vendoButtons.Clear();
            p.vendoButtons.Add(new TubeKitVendoButton { id = "Crates", name = " ", item = prop });
            Bad(p, "a button with no name", "has no name");
            p.vendoButtons.Clear();
            p.vendoButtons.Add(new TubeKitVendoButton { id = "Crates", name = "CRATES" });
            Bad(p, "an item button with no item", "names none");
            p.vendoButtons.Clear();
            p.vendoButtons.Add(new TubeKitVendoButton { id = "Shop", name = "SHOP", opens = VendoButtonOpens.Folder, folder = "" });
            Bad(p, "a folder button with no folder", "names none");
            p.vendoButtons.Clear();
            var stranger = Items.SavePrefab(Items.SimpleProp("NotInProfile"), Ctx.AssetDir + "/Stranger");
            p.vendoButtons.Add(Button("Crates", stranger));
            Bad(p, "a button that opens an item the profile does not list", "not in the profile's items");
            p.vendoButtons.Clear();
            var hidden = Items.SimpleProp("Hidden");
            hidden.GetComponent<TubeKitItem>().vendo.listed = false;
            var hiddenAsset = Items.SavePrefab(hidden, Ctx.AssetDir + "/Hidden");
            p.items.Add(hiddenAsset);
            p.vendoButtons.Add(Button("Crates", hiddenAsset));
            Bad(p, "a button that opens an item the VendO does not list", "does not list");
            p.items.Remove(hiddenAsset);
            p.vendoButtons.Clear();
            var tga = Button("Crates", prop);
            tga.picture = Picture("crates_tga", ".tga");
            p.vendoButtons.Add(tga);
            Bad(p, "a picture that is not a PNG or JPG", "PNG or JPG");
            p.vendoButtons.Clear();
            p.vendoButtons.Add(Button("Crates", prop));
            p.code = ModCodeMode.OwnSource;
            Issues.Expect(ModBuild.Check(p), IssueLevel.Warning, "VendO buttons in a profile with own source", "Own Source builds no VendO buttons");
        }

        [TkTest]
        static void PrepareWritesVendoButtons()
        {
            var p = Good("TkTestButtons");
            p.tubeKitVersion = ItemExporter.VendoButtonsVersion;
            var crates = Button("Crates", p.items[0]);
            crates.color = new Color(0.5f, 0.25f, 1f, 1f);
            p.vendoButtons.Add(crates);
            p.vendoButtons.Add(new TubeKitVendoButton
            {
                id = "Shop", name = "SHOP", opens = VendoButtonOpens.Folder, folder = "game:ToolsAndToys", sandboxOnly = false,
                picture = Picture("shop_button", ".png"),
            });
            string folder = ModBuild.BuildFolder(p);
            try
            {
                var r = ModBuild.Prepare(p);
                T.Need(r != null && r.Ok, "Prepare: " + Issues.Text(r?.Issues));
                string plugin = File.ReadAllText(Path.Combine(r.BuildFolder, "src", ModSource.PluginFile));
                T.False(plugin.Contains("{{"), "no placeholder is left in the plugin");
                T.True(plugin.Contains("Mod.Vendo.AddButton(new VendoButtonDefinition { Id = \"Crates\", Name = \"CRATES\", Color = new UnityEngine.Color(0.5f, 0.25f, 1f, 1f), Order = 0, SandboxOnly = true, Press = VendoButtonAction.OpenItem(ListedItem(\"ProfileProp\")) });"),
                       "the item button, Sandbox Only, in the plugin");
                T.True(plugin.Contains("Id = \"Shop\"") && plugin.Contains("PictureFile = Mod.Paths.InPlugin(\"button_Shop.png\"), Order = 1, SandboxOnly = false, Press = VendoButtonAction.OpenFolder(VendoFolderRef.Parse(\"game:ToolsAndToys\"))"),
                       "the folder button, shown everywhere, with its picture, in the plugin");
                T.True(File.Exists(Path.Combine(r.BuildFolder, "bundles", "button_Shop.png")), "the picture ships beside the DLL");
                var j = PackageJson.Parse(File.ReadAllText(Path.Combine(r.BuildFolder, "tubekit.json")));
                var bundles = j.Get("bundles");
                T.True(bundles != null && bundles.Kind == JKind.Array && bundles.Items.Any(v => v.Kind == JKind.String && v.String == "bundles/button_Shop.png"),
                       "tubekit.json lists the picture in bundles");
                string buttonsTest = Path.Combine(r.BuildFolder, "src", ModSource.ButtonsFile);
                T.True(File.Exists(buttonsTest) && File.ReadAllText(Path.Combine(r.BuildFolder, "src", ModSource.SuiteFile)).Contains("ButtonsInRange()"),
                       "the generated test looks for the buttons and presses them (SelfTestButtons.cs)");
                p.vendoButtons.Clear();
                r = ModBuild.Prepare(p);
                T.Need(r != null && r.Ok, "Prepare with no buttons: " + Issues.Text(r?.Issues));
                plugin = File.ReadAllText(Path.Combine(r.BuildFolder, "src", ModSource.PluginFile));
                T.True(plugin.Contains("// none: the profile has no VendO buttons") && !plugin.Contains("AddButton("), "no buttons: a comment in their place");
                T.False(File.Exists(Path.Combine(r.BuildFolder, "bundles", "button_Shop.png")), "an earlier picture is gone");
                T.False(File.Exists(buttonsTest) || File.ReadAllText(Path.Combine(r.BuildFolder, "src", ModSource.SuiteFile)).Contains("ButtonsInRange"),
                        "no buttons: the generated test has no part for them");
            }
            finally
            {
                if (!Cli.Has("-tkKeep") && Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [TkTest]
        static void BuildFolderIsPerAssembly()
        {
            var p = Good("TkTestFolder");
            string f = ModBuild.BuildFolder(p);
            T.Equal(Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "TubeKitBuild", "TkTestFolder")), f == null ? null : Path.GetFullPath(f), "TubeKitBuild\\(assembly)");
        }

        [TkTest]
        static void PrepareWritesProject()
        {
            var p = Good("TkTestPrepare");
            string folder = ModBuild.BuildFolder(p);
            try
            {
                var r = ModBuild.Prepare(p);
                T.Need(r != null, "Prepare returned a result");
                T.Need(r.Ok, "Prepare: failed at " + r.FailedAt + ": " + Issues.Text(r.Issues));
                T.Equal(Path.GetFullPath(folder), Path.GetFullPath(r.BuildFolder), "the build folder");
                string tk = Path.Combine(r.BuildFolder, "tubekit.json");
                T.Need(File.Exists(tk), "tubekit.json was written");
                var j = PackageJson.Parse(File.ReadAllText(tk));
                T.Need(j != null && j.Kind == JKind.Object, "tubekit.json holds one object");
                string S(string key) { var v = j.Get(key); return v != null && v.Kind == JKind.String ? v.String : null; }
                T.Equal(p.guid, S("guid"), "guid");
                T.Equal(p.modName, S("name"), "name");
                T.Equal(p.version, S("version"), "version");
                T.Equal(p.author, S("author"), "author");
                T.Equal(p.description, S("description"), "description");
                T.Equal(p.tubeKitVersion, S("tubekit"), "tubekit");
                T.Equal(p.assemblyName, S("assembly"), "assembly");
                T.Equal("items", S("items"), "items: the package's folder");
                string items = Path.Combine(r.BuildFolder, "items");
                T.Need(File.Exists(Path.Combine(items, "items.json")), "items\\items.json was written");
                var doc = Exp.ReadFolder(items);
                T.Equal(null, doc.Error, "the package reads with its files");
                T.Equal("ProfileProp", string.Join(",", doc.Items.Select(i => i.Id)), "the profile's items");
                T.Equal("TubeKit tests", doc.Source, "the profile's source");
                var sources = Directory.GetFiles(r.BuildFolder, "*.cs", SearchOption.AllDirectories)
                                       .Where(f => !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)).ToList();
                T.True(sources.Count > 0, "Generated code writes the plugin's source");
                T.True(sources.Any(f => File.ReadAllText(f).Contains("BepInPlugin") || File.ReadAllText(f).Contains("TubeMod")), "one source is the plugin");
                T.True(File.Exists(Path.Combine(r.BuildFolder, "README.md")), "README.md was written");
                T.Equal(0, r.TestsPassed + r.TestsFailed, "Prepare runs no test");
                var again = ModBuild.Prepare(p);
                T.True(again != null && again.Ok, "Prepare a second time over the first");
            }
            finally
            {
                if (!Cli.Has("-tkKeep") && Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [TkTest]
        static void PrepareStopsOnItemErrors()
        {
            var p = Good("TkTestPrepareBad");
            var bad = Items.SimpleProp("Bad-Item");
            p.items.Add(Items.SavePrefab(bad, Ctx.AssetDir + "/Bad"));
            string folder = ModBuild.BuildFolder(p);
            try
            {
                var r = ModBuild.Prepare(p);
                T.Need(r != null, "Prepare returned a result");
                T.False(r.Ok, "an item with an error stops Prepare");
                T.True(r.Issues.HasErrors, "the error is in the result's issues: " + Issues.Text(r.Issues));
                T.Equal(ModStep.Export, r.FailedAt, "the step that failed");
            }
            finally
            {
                if (!Cli.Has("-tkKeep") && Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [TkTest]
        static void PrepareOwnSource()
        {
            string rel = "Temp/TkScratch/" + Files.Safe(Ctx.Name) + "/ModSource";
            string src = Path.Combine(Ctx.ProjectFolder, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(src);
            File.WriteAllText(Path.Combine(src, "MyPlugin.cs"), "// an author's plugin\npublic class MyPlugin { }\n");
            var p = Good("TkTestOwnSource");
            p.code = ModCodeMode.OwnSource;
            p.sourceFolder = rel;
            string folder = ModBuild.BuildFolder(p);
            try
            {
                Issues.NoErrors(ModBuild.Check(p), "own source in a folder outside Assets");
                var r = ModBuild.Prepare(p);
                T.Need(r != null && r.Ok, "Prepare: " + Issues.Text(r?.Issues));
                T.True(File.Exists(Path.Combine(r.BuildFolder, "tubekit.json")), "tubekit.json was written");
                T.True(File.Exists(Path.Combine(r.BuildFolder, "items", "items.json")), "the package was written");
                var generated = Directory.GetFiles(r.BuildFolder, "*.cs", SearchOption.AllDirectories)
                    .Where(f => File.ReadAllText(f).Contains("BepInPlugin") && !File.ReadAllText(f).Contains("an author's plugin")).ToList();
                T.Empty(generated.Select(Path.GetFileName), "plugin sources TubeKit wrote for own source");
            }
            finally
            {
                if (!Cli.Has("-tkKeep") && Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
