// TubeKit for Unity's own copy: the templates read from the folder of the scripts that run, the templates a mod needs
// by its parts, the build's message for a missing one, and the checklist's rows about the package with the cases Use
// RETUBED's Copy refuses. Run them alone with -tkOnly PackageCopy. The switch itself is checked in a scratch project
// (tests\tools\switch_check.py), since it moves the package this project runs on.
using System.Collections.Generic;
using System.IO;
using TubeKit.Unity.Editor;

namespace TubeKit.Unity.DevTests
{
    internal static class PackageCopyTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        static string RepoPackage => Repo("unity", "com.retubed.tubekit");

        [TkTest]
        static void TemplatesOfTheRunningCopy()
        {
            string asset = T.Need(PackageCopy.OwnAsset, "the running Editor assembly's definition is found");
            T.Equal("Packages/com.retubed.tubekit/Editor/TubeKit.Unity.Editor.asmdef", asset, "its asset path in the development project");
            string own = T.Need(PackageCopy.OwnFolder, "the running copy's folder is found");
            T.True(PackageCopy.Same(RepoPackage, own), "the running copy is the repository's package: " + own);
            T.True(PackageCopy.IsPackage(own), "its package.json names com.retubed.tubekit");
            T.True(PackageCopy.Same(Path.Combine(RepoPackage, "Editor", "Profile", "Templates"), PackageCopy.TemplatesFolder), "the templates folder beside its scripts");
            foreach (var t in PackageCopy.AllTemplates)
                T.True(!string.IsNullOrEmpty(PackageCopy.Template(t)), t + " is read");
            T.Equal(10, PackageCopy.AllTemplates.Length, "ten templates");
            T.True(PackageCopy.Template("NoSuchTemplate.cs.txt") == null, "a missing template is null");
            var s = PackageCopy.Read();
            T.Empty(s.Missing, "the running copy lacks no template");
            T.Equal(1, s.Copies.Count, "one copy in the development project");
            T.Equal(PackageCopy.ProducerVersion, s.OwnVersion, "package.json and the exporter say the same version");
        }

        [TkTest]
        static void PathsOfACopy()
        {
            T.Equal(@"C:\Proj\Assets\Kit\com.retubed.tubekit",
                    PackageCopy.RootOfAsmdef(@"C:\Proj\Assets\Kit\com.retubed.tubekit\Editor\TubeKit.Unity.Editor.asmdef"), "a copy under Assets");
            T.Equal(@"C:\Proj\Packages\com.retubed.tubekit",
                    PackageCopy.RootOfAsmdef(@"C:\Proj\Packages\com.retubed.tubekit\Editor\TubeKit.Unity.Editor.asmdef"), "an embedded copy");
            T.True(PackageCopy.RootOfAsmdef(null) == null, "none for none");
            T.True(PackageCopy.Same(Path.Combine(Ctx.ProjectFolder, "Assets", "Kit", "x.txt"), PackageCopy.Physical("Assets/Kit/x.txt")),
                   "an Assets path from the project's folder");
            T.True(PackageCopy.Same(Path.Combine(RepoPackage, "package.json"), PackageCopy.Physical("Packages/com.retubed.tubekit/package.json")),
                   "a package's path through Unity's mapping to its real folder");
            T.True(PackageCopy.Same(@"C:\A\b\", @"c:\a\B"), "the same folder in another case and with a trailing slash");
            T.False(PackageCopy.Same(@"C:\A\b", @"C:\A\bc"), "another folder");
        }

        [TkTest]
        static void ReadFromAFolderOnDisk()
        {
            string folder = Ctx.Disk("Templates Ä");
            File.WriteAllText(Path.Combine(folder, "Plugin.cs.txt"), "// plugin ü\n");
            T.Equal("// plugin ü\n", PackageCopy.ReadTemplate(folder, "Plugin.cs.txt"), "read from a folder with a space and a letter outside ASCII");
            T.True(PackageCopy.ReadTemplate(folder, "SelfTestGloves.cs.txt") == null, "a file the folder lacks is null");
            T.True(PackageCopy.ReadTemplate(Path.Combine(folder, "gone"), "Plugin.cs.txt") == null, "a missing folder is null");
        }

        static string L(IEnumerable<string> list) => string.Join(", ", list);

        [TkTest]
        static void TemplatesNeededByParts()
        {
            T.Equal("Plugin.cs.txt, SelfTestItems.cs.txt", L(PackageCopy.Needed(new HashSet<string>())), "a mod with no parts");
            T.Equal("Plugin.cs.txt, SelfTestItems.cs.txt", L(PackageCopy.Needed(null)), "no parts given");
            T.Equal("Plugin.cs.txt, SelfTestItems.cs.txt", L(PackageCopy.Needed(new HashSet<string> { "sounds" })), "sounds have no template");
            T.Equal("Plugin.cs.txt, SelfTestItems.cs.txt, SelfTestGuns.cs.txt, SelfTestGloves.cs.txt",
                    L(PackageCopy.Needed(new HashSet<string> { "gloves", "guns" })), "guns and gloves, in the build's order");
            var all = PackageCopy.Needed(new HashSet<string>(ModSource.Parts));
            T.Equal(10, all.Count, "every part needs all ten");
            foreach (var t in PackageCopy.AllTemplates) T.True(all.Contains(t), t + " is needed by some part");
        }

        [TkTest]
        static void HubSwitchInRetubedConfig()
        {
            string folder = Ctx.Disk("config");
            string cfg = Path.Combine(folder, "retubed.tubekit.cfg");
            T.False(TubeKitSettings.VaultOnIn(cfg), "no config file: off, as TubeKit reads it");
            File.WriteAllText(cfg, "## Settings file\n\n[Saves]\n\n## Keep mod items\n# Setting type: Boolean\nModItemsInVault = false\n");
            T.False(TubeKitSettings.VaultOnIn(cfg), "false: off");
            File.WriteAllText(cfg, "[Other]\nModItemsInVault = true\n\n[Saves]\nModItemsInVault = false\n");
            T.False(TubeKitSettings.VaultOnIn(cfg), "true only in another section: off");
            File.WriteAllText(cfg, "[Saves]\r\n\r\nModItemsInVault = True\r\n");
            T.True(TubeKitSettings.VaultOnIn(cfg), "true, any case, CRLF: on");
            File.WriteAllText(cfg, "[Saves]\n# ModItemsInVault = true\n");
            T.False(TubeKitSettings.VaultOnIn(cfg), "only in a comment: off");
            T.Equal("Unlock levels and prices act in the Hub and in Facility runs, with Mod Items in Hub and Facility turned on in the wrist menu's RETUBED tab. "
                    + "Your RETUBED has it off. Sandbox VendOs, such as the Indoor Range's, list every item free.", ModBuild.HubSwitchNote, "the note, word for word");
            T.False(ModBuild.HubSwitchNote.Contains(";"), "no semicolon");
            T.Equal("[Saves]\n\nModItemsInVault = true\n", ModSource.TestConfigText, "the test's own config turns it on");
            string own = Path.Combine(folder, "test.cfg");
            File.WriteAllText(own, ModSource.TestConfigText);
            T.True(TubeKitSettings.VaultOnIn(own), "the test's own config reads as on");
        }

        [TkTest]
        static void BuildMessages()
        {
            T.Equal(@"TubeKit for Unity is missing SelfTestGloves.cs.txt in C:\Proj\Assets\Kit\com.retubed.tubekit\Editor\Profile\Templates. Press Use RETUBED's Copy in the checklist.",
                    PackageCopy.MissingMessage("SelfTestGloves.cs.txt", @"C:\Proj\Assets\Kit\com.retubed.tubekit\Editor\Profile\Templates", false), "a copy in the project");
            T.Equal(@"TubeKit for Unity is missing SelfTestSkins.cs.txt in C:\RETUBED\Templates. Install TubeKit again on RETUBED's Mods page.",
                    PackageCopy.MissingMessage("SelfTestSkins.cs.txt", @"C:\RETUBED\Templates", true), "RETUBED's own copy");
            T.Equal("TubeKit for Unity's own folder was not found. Close Unity and open the project again.", PackageCopy.NoOwnFolder, "no folder");
            foreach (var m in new[] { PackageCopy.MissingMessage("a", "b", false), PackageCopy.MissingMessage("a", "b", true), PackageCopy.NoOwnFolder })
                T.False(m.Contains(";"), "no semicolon: " + m);
        }

        const string Project = @"C:\Proj", Ret = @"C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\unity\com.retubed.tubekit";
        const string InAssets = @"C:\Proj\Assets\Kit\com.retubed.tubekit";

        static CopyState State(string own, string ownVersion = "1.2.0", string retubedVersion = "1.2.0", bool hasRetubed = true)
        {
            var s = new CopyState
            {
                Project = Project, Own = own, OwnVersion = ownVersion, OwnHasPackageJson = true, RetubedFolder = @"C:\RETUBED",
                Retubed = hasRetubed ? Ret : null, RetubedVersion = hasRetubed ? retubedVersion : null,
            };
            if (own != null) s.Copies.Add(own);
            return s;
        }

        static void One(List<CopyRow> rows, Mark mark, string text, bool button, string what)
        {
            if (!T.Equal(1, rows.Count, what + ": one row")) return;
            T.Equal(mark, rows[0].Mark, what + ": the mark");
            T.Equal(text, rows[0].Text, what + ": the text");
            T.Equal(button, rows[0].Button, what + ": the button");
            T.False(rows[0].Text.Contains(";"), what + ": no semicolon");
        }

        [TkTest]
        static void RowsOnlyWhenWrong()
        {
            T.Empty(PackageCopy.Rows(State(Ret)), "RETUBED's copy with every template");
            T.Empty(PackageCopy.Rows(State(InAssets)), "a copy under Assets of RETUBED's version works and gets no row");
            T.Empty(PackageCopy.Rows(State(InAssets, hasRetubed: false)), "a copy under Assets and no TubeKit in RETUBED: nothing to compare");

            One(PackageCopy.Rows(State(InAssets, "1.1.1")), Mark.Warning,
                "TubeKit for Unity in this project is 1.1.1. TubeKit in RETUBED is 1.2.0.", true, "an older copy under Assets");
            One(PackageCopy.Rows(State(InAssets, "1.2.0", "1.1.1")), Mark.Warning,
                "TubeKit for Unity in this project is 1.2.0. TubeKit in RETUBED is 1.1.1. Update TubeKit on RETUBED's Mods page.", false, "RETUBED's is older");

            var missing = State(InAssets);
            missing.Missing.Add("SelfTestSkins.cs.txt");
            missing.Missing.Add("SelfTestGameParts.cs.txt");
            One(PackageCopy.Rows(missing), Mark.Error,
                "TubeKit for Unity in this project is missing SelfTestSkins.cs.txt and SelfTestGameParts.cs.txt.", true, "templates missing in a copy under Assets");

            var broken = State(Ret);
            broken.Missing.Add("SelfTestGloves.cs.txt");
            One(PackageCopy.Rows(broken), Mark.Error,
                "TubeKit for Unity in this project is missing SelfTestGloves.cs.txt. Install TubeKit again on RETUBED's Mods page.", false, "RETUBED's own copy broken");

            var two = State(InAssets);
            two.Copies.Add(Ret);
            One(PackageCopy.Rows(two), Mark.Error,
                $"Two copies of TubeKit for Unity are in this project, in {Ret} and {InAssets}. Delete the one in {InAssets}.", false, "two copies, RETUBED's kept");
            T.Equal(" Delete the other copies first.", PackageCopy.CannotSwitch(two), "the switch waits for one copy");

            var ids = State(InAssets, "1.1.1");
            ids.IdsDiffer = true;
            One(PackageCopy.Rows(ids), Mark.Warning,
                "TubeKit for Unity in this project is 1.1.1. TubeKit in RETUBED is 1.2.0. Your items use this copy's own script IDs, so it stays.", false, "new script IDs");
            ids.Missing.Add("SelfTestGloves.cs.txt");
            One(PackageCopy.Rows(ids), Mark.Error,
                $"TubeKit for Unity in this project is missing SelfTestGloves.cs.txt. Your items use this copy's own script IDs, so it stays. Copy the missing files from {Ret}\\Editor\\Profile\\Templates into {InAssets}\\Editor\\Profile\\Templates.",
                false, "new script IDs and a missing template");

            var noFolder = State(InAssets, "1.1.1");
            noFolder.RetubedFolder = "";
            noFolder.Missing.Add("Plugin.cs.txt");
            One(PackageCopy.Rows(noFolder), Mark.Error,
                "TubeKit for Unity in this project is missing Plugin.cs.txt. Choose the RETUBED folder, then press Use RETUBED's Copy here.", false, "no RETUBED folder");
            var noKit = State(InAssets, hasRetubed: false);
            noKit.Missing.Add("Plugin.cs.txt");
            One(PackageCopy.Rows(noKit), Mark.Error,
                "TubeKit for Unity in this project is missing Plugin.cs.txt. Install TubeKit on RETUBED's Mods page, then press Use RETUBED's Copy here.", false, "no TubeKit in RETUBED");

            var noJson = State(InAssets, "1.1.1");
            noJson.OwnHasPackageJson = false;
            One(PackageCopy.Rows(noJson), Mark.Warning,
                $"TubeKit for Unity in this project is 1.1.1. TubeKit in RETUBED is 1.2.0. Its folder has no package.json. Delete {InAssets}, then add RETUBED's copy in Window > Package Manager with Install package from disk.",
                false, "a copy without package.json");

            One(PackageCopy.Rows(new CopyState { Project = Project }), Mark.Error, PackageCopy.NoOwnFolder, false, "no running copy found");
        }

        [TkTest]
        static void WhatTheSwitchRemoves()
        {
            T.Equal(InAssets, PackageCopy.OldCopy(State(InAssets)), "a copy under Assets goes to the Recycle Bin");
            T.Equal(@"C:\Proj\Packages\com.retubed.tubekit", PackageCopy.OldCopy(State(@"C:\Proj\Packages\com.retubed.tubekit")), "an embedded copy too");
            T.True(PackageCopy.OldCopy(State(@"D:\Old\H3VR2-TubeKit\unity\com.retubed.tubekit")) == null, "a copy outside the project: only the manifest's line changes");
            T.True(PackageCopy.OldCopy(State(@"C:\Proj\Library\PackageCache\com.retubed.tubekit@1234")) == null, "Unity's package cache is never touched");
            T.True(PackageCopy.OldCopy(State(@"C:\Proj\Packages\com.retubed.tubekit\nested")) == null, "a folder deeper in Packages is not an embedded package");
            T.True(PackageCopy.CannotSwitch(State(@"D:\Old\H3VR2-TubeKit\unity\com.retubed.tubekit", "1.1.1")) == null, "an old install elsewhere can be switched");
            T.Equal($"The copy in {InAssets} goes to the Recycle Bin. This project then uses TubeKit for Unity 1.2.0 from RETUBED and follows its updates. Your mods and items stay as they are.",
                    PackageCopy.DialogText(InAssets, InAssets, "1.2.0"), "the question for a copy in the project");
            T.Equal(@"This project then uses TubeKit for Unity 1.2.0 from RETUBED instead of the one in D:\Old and follows its updates. Your mods and items stay as they are.",
                    PackageCopy.DialogText(null, @"D:\Old", "1.2.0"), "the question for an old install elsewhere");
            T.Equal("Use RETUBED's copy of TubeKit for Unity", PackageCopy.DialogTitle, "the question's title");
            T.Equal("Use RETUBED's Copy", PackageCopy.ButtonLabel, "the button");
        }

        static void Meta(string folder, string rel, string guid)
        {
            string p = Path.Combine(folder, rel + ".meta");
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, "fileFormatVersion: 2\nguid: " + guid + "\n");
        }

        [TkTest]
        static void ScriptIdsCompared()
        {
            string a = Ctx.Disk("a"), b = Ctx.Disk("b");
            Meta(a, @"Editor\X.cs", "0123456789abcdef0123456789abcdef");
            Meta(b, @"Editor\X.cs", "0123456789abcdef0123456789abcdef");
            Meta(b, @"Runtime\OnlyHere.cs", "ffffffffffffffffffffffffffffffff");
            T.False(PackageCopy.IdsDiffer(a, b), "the same IDs, and a script only one copy has");
            Meta(a, @"Runtime\Y.cs", "11111111111111111111111111111111");
            Meta(b, @"Runtime\Y.cs", "22222222222222222222222222222222");
            T.True(PackageCopy.IdsDiffer(a, b), "a script with another ID");
            // the repository's package against itself, and every script of it has its own ID
            T.False(PackageCopy.IdsDiffer(RepoPackage, RepoPackage), "the package against itself");
        }

        [TkTest]
        static void VersionsAndLists()
        {
            T.Equal(-1, PackageCopy.Compare("1.1.1", "1.2.0"), "older");
            T.Equal(1, PackageCopy.Compare("1.10.0", "1.9.0"), "newer by number, not by text");
            T.Equal(0, PackageCopy.Compare("1.2.0", "1.2.0"), "the same");
            T.Equal(0, PackageCopy.Compare(null, "1.2.0"), "unknown");
            T.Equal("a", PackageCopy.Join(new[] { "a" }), "one");
            T.Equal("a and b", PackageCopy.Join(new[] { "a", "b" }), "two");
            T.Equal("a, b, and c", PackageCopy.Join(new[] { "a", "b", "c" }), "three, with the Oxford comma");
            T.Equal(@"3 copies of TubeKit for Unity are in this project, in C:\K, C:\A, and C:\B. Keep the one in C:\K and delete the others.",
                    PackageCopy.TwoCopiesLine(new[] { @"C:\A", @"C:\K", @"C:\B" }, @"C:\K"), "three copies");
        }
    }
}
