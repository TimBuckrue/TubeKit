// Batch.GunsInGame and Batch.UnityModsInGame: Test in Game on mods made in the editor as TubeKit 4 Weenies' pages make
// them, through InGameRun.cs (the checks, the test, the pages' PASS lines, the result lines, and the clean-up). It starts
// the game. Developer only.
//
// GunsInGame, guns_in_game.txt: one scratch mod, TubeKit Guns In Game in Assets/_TkGunsInGame, with the Pistol, Magazine,
// and Round starters as they come (gun-first-pistol.md, gun-magazine.md, gun-round.md before their own steps) and the
// guns of PageGuns.cs: the Rifle, Shotgun, BoltRifle, BreakShotgun, BlockRifle, Revolver, Spas, Knife, and MuzzleDevice.
// Its test must print the PASS lines under "Check it worked" of nine gun pages, the knife's, and the muzzle device's. gun-round.md is left out: its round has a Velocity Scale of its
// own, which the starter has not.
//
// UnityModsInGame, unity_mods_in_game.txt: two scratch mods in Assets/_TkUnityModsInGame:
//   Crates      generated code: the Crate as start-first-mod.md makes it, the VendO button CRATES as
//               code-vendo-buttons.md, "A button made in Unity", makes it, and the level Yard as level-first.md makes
//               it (PageLevel.cs). Its test must print the PASS lines of that section and of level-first.md
//   Own Source  Code Own Source: the Crate, and the two files of code-with-unity.md, read from the page itself, in a
//               source folder outside Assets (Temp\TkOwnSourceInGame\RailKit). Its test must print that page's PASS line
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class PageGunsTest
    {
        internal const string Folder = "Assets/_TkGunsInGame", ModsFolder = "Assets/_TkUnityModsInGame";

        /// <summary>the pages whose PASS lines the guns' test must print, under "Check it worked"</summary>
        internal static readonly string[] Pages =
        {
            "gun-first-pistol.md", "gun-magazine.md", "gun-rifle.md", "gun-pump.md", "gun-bolt-action.md", "gun-break-action.md",
            "gun-rolling-block.md", "gun-revolver.md", "gun-spas12.md", "item-knife.md", "gun-muzzle-device-own.md",
        };

        /// <summary>Batch.GunsInGame: 0 when every check passed, the checks were clean, and every page line was printed</summary>
        internal static int Run()
        {
            var run = new InGameRun("GunsInGame", "guns_in_game");
            try
            {
                string items = run.AssetFolder(Folder) + "/Items";
                Starters.EnsureFolder(items);
                var p = run.Profile(Folder, "tubekit.test.gunsingame", "TubeKit Guns In Game", "TubeKitGunsInGame",
                                    "The guns of the gun pages, made as the pages make them, for Test in Game. Developer use only.");
                foreach (var (kind, name) in new[] { (StarterKind.Pistol, "Pistol"), (StarterKind.Magazine, "Magazine"), (StarterKind.Round, "Round") })
                    Starters.AddToProfile(p, Made(Starters.Make(kind, items + "/" + name + ".prefab", name, name, null, false, out string why), name, why));
                foreach (var g in PageGuns.All)
                    Starters.AddToProfile(p, Made(PageGuns.Make(items, g, out string why), g.Id, why));
                run.Say("made " + Folder + ": " + string.Join(", ", p.items.Select(g => g.GetComponent<TubeKitItem>().id)));
                if (p.items.Count != 12) run.Fail($"the scratch mod holds 12 items: it holds {p.items.Count}");
                run.Test(p, "Guns", Pages.Select(pg => (pg, "## Check it worked")).ToArray());
            }
            catch (Exception e) { run.Fail(e.ToString()); }
            return run.Finish();
        }

        /// <summary>Batch.UnityModsInGame: the Crates mod and the Own Source mod, each through the checks and Test in Game</summary>
        internal static int RunUnityMods()
        {
            var run = new InGameRun("UnityModsInGame", "unity_mods_in_game");
            try
            {
                run.AssetFolder(ModsFolder);
                var crates = CratesMod(run);
                var own = OwnSourceMod(run);
                if (crates != null)
                    run.Test(crates, "Crates", ("code-vendo-buttons.md", "## A button made in Unity"), ("level-first.md", null));
                if (own != null)
                    run.Test(own, "Own Source", ("code-with-unity.md", null));
            }
            catch (Exception e) { run.Fail(e.ToString()); }
            return run.Finish();
        }

        static GameObject Made(GameObject asset, string id, string why)
        {
            if (asset == null) throw new InvalidOperationException(id + " could not be made: " + why);
            return asset;
        }

        /// <summary>start-first-mod.md's Crate (GameObject > TubeKit > Prop, ID and Display Name Crate) in a new profile's items</summary>
        static GameObject Crate(string folder, TubeKitModProfile p)
        {
            string items = folder + "/Items";
            Starters.EnsureFolder(items);
            var crate = Made(Starters.Make(StarterKind.Prop, items + "/Crate.prefab", "Crate", "Crate", null, false, out string why), "Crate", why);
            Starters.AddToProfile(p, crate);
            return crate;
        }

        /// <summary>
        /// the Crates mod: the Crate, the button of code-vendo-buttons.md's "A button made in Unity" (steps 1 to 4: ID
        /// Crates, Name CRATES, Color and Picture as they are, Opens Item, Item the Crate, Sandbox Only on), and the Yard
        /// of level-first.md in its Levels
        /// </summary>
        static TubeKitModProfile CratesMod(InGameRun run)
        {
            string folder = ModsFolder + "/Crates";
            Starters.EnsureFolder(folder);
            var p = run.Profile(folder, "tubekit.test.cratesingame", "TubeKit Crates In Game", "TubeKitCratesInGame",
                                "A crate, a VendO button made in Unity, and a level made in Unity, for Test in Game. Developer use only.");
            var crate = Crate(folder, p);
            p.vendoButtons.Add(new TubeKitVendoButton { id = "Crates", name = "CRATES", opens = VendoButtonOpens.Item, item = crate });
            string scene = folder + "/Levels/Level.unity";
            PageLevel.Make(scene, "yard");
            p.levels.Add(AssetDatabase.LoadAssetAtPath<SceneAsset>(scene));
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            ExportCache.Bump();
            run.Say($"made {folder}: the Crate, the VendO button CRATES, and the level Yard");
            return p;
        }

        /// <summary>
        /// the Own Source mod: the Crate, Code Own Source, Source Folder with the two files of code-with-unity.md (steps 2
        /// and 5, as the page has them), and Test Suite empty
        /// </summary>
        static TubeKitModProfile OwnSourceMod(InGameRun run)
        {
            string text = run.Page("code-with-unity.md");
            if (text == null) return null;
            var blocks = PageText.CSharpBlocks(text);
            if (blocks.Count != 2)
            {
                run.Fail($"code-with-unity.md has {blocks.Count} C# blocks, not the two files of steps 2 and 5");
                return null;
            }
            const string source = "Temp/TkOwnSourceInGame/RailKit";
            string disk = run.DiskFolder(source);
            File.WriteAllText(Path.Combine(disk, "RailKit.cs"), blocks[0]);
            File.WriteAllText(Path.Combine(disk, "SelfTestRailKit.cs"), blocks[1]);

            string folder = ModsFolder + "/OwnSource";
            Starters.EnsureFolder(folder);
            var p = run.Profile(folder, "tubekit.test.ownsourceingame", "TubeKit Own Source In Game", "TubeKitOwnSourceInGame",
                                "A crate with the plugin and the self-test of code-with-unity.md, for Test in Game. Developer use only.");
            Crate(folder, p);
            p.code = ModCodeMode.OwnSource;
            p.sourceFolder = source;
            p.testSuite = "";
            EditorUtility.SetDirty(p);
            AssetDatabase.SaveAssets();
            run.Say($"made {folder}: the Crate, Code Own Source, Source Folder {source} with RailKit.cs and SelfTestRailKit.cs from code-with-unity.md");
            return p;
        }
    }
}
