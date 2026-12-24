// Skins on the game's items (item package format 8) and the item sheet (docs\ITEM_SHEET.md): the reader on a made-up item
// sheet written in code (ItemSheetFixture), TubeKit Skin exported into the package's skins list, its checks against the
// item sheet with their fix buttons, the game's-pixels check, the overlay as the preview lays it, the UV layout of one
// material, the Materials list filling itself, the starter, the import and its round trip, and the profile's version
// gate. Made-up textures and meshes only.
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
    internal static class SkinTests
    {
        static Texture2D Tex(string name, Func<int, int, Color32[]> px, int size = ItemSheetFixture.Size) =>
            Art.SaveTexture(Ctx.Assets("Tex"), name, size, size, px, TexUse.Icon);

        /// <summary>Paint of the author's own: a green stripe on clear.</summary>
        static Color32[] Stripe(int w, int h)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++) px[y * w + x] = y > h / 3 && y < h / 2 ? new Color32(30, 200, 60, 255) : new Color32(0, 0, 0, 0);
            return px;
        }

        static Color32[] Solid(int w, int h, Color32 c)
        {
            var px = new Color32[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = c;
            return px;
        }

        /// <summary>A skin prefab root: TubeKitBox's paint overlaid with a stripe, and its metal tinted.</summary>
        static GameObject Skin(string id, bool rows = true)
        {
            var go = new GameObject(id);
            var s = go.AddComponent<TubeKitSkin>();
            s.id = id;
            s.skinName = "Test " + id;
            s.items = new List<string> { ItemSheetFixture.Id };
            if (rows)
            {
                s.materials.Add(new TubeKitSkinMaterial { material = "TkPaint", baseMap = Tex("Stripe", Stripe) });
                s.materials.Add(new TubeKitSkinMaterial { material = "TkMetal", tint = new OptionalColor(new Color(0.8f, 0.2f, 0.2f, 1f)) });
            }
            return go;
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        [TkTest]
        static void ReaderReadsTheFixture()
        {
            using (var f = new ItemSheetFixture.Use())
            {
                var r = ItemSheets.Read(ItemSheetFixture.Id);
                T.Need(r != null && r.Value != null, "the fixture reads: " + r?.Error);
                var s = r.Value;
                T.Equal(4, s.Renderers.Count, "renderers");
                T.True(s.Renderers[0].Own && s.Renderers[1].Own && !s.Renderers[2].Own && s.Renderers[3].Own, "the sight's renderer is an item of its own's");
                T.Equal("TkPaint,TkMetal,TkLens", string.Join(",", s.OwnMaterials()), "the item's own materials, in the sheet's order");
                T.Equal("|Body|Body/Lid|Sight", string.Join("|", s.PartPaths()), "the parts: the whole item, then what the game finds by its path and draws");
                T.True(s.Material("TkPaint").Standard && !s.Material("TkLens").Standard, "the standard shader is told");
                var mesh = ItemSheets.Mesh(s, 0, out string why);
                T.Need(mesh != null, "the body's mesh reads: " + why);
                T.Equal(4, mesh.vertexCount, "its vertices");
                T.Equal(2, mesh.subMeshCount, "its submeshes");
                T.True((mesh.hideFlags & HideFlags.DontSave) != 0, "the mesh is never saved");
                var pic = ItemSheets.Picture(s.Material("TkPaint"));
                T.Need(pic != null, "the base map's picture loads");
                T.Equal(ItemSheetFixture.Size, pic.width, "its width");
                T.True((pic.hideFlags & HideFlags.DontSave) != 0, "the picture is never saved");
                T.Equal((Color32)ItemSheetFixture.Red, pic.GetPixels32()[0], "its bottom left pixel");

                // a renderer whose entry does not match its file
                string json = File.ReadAllText(Path.Combine(f.Folder, "TkBox.item.json")).Replace("\"vertices\": 4", "\"vertices\": 5");
                var bad = ItemSheetReader.Read(json);
                T.Need(bad.Value != null, "the changed text still reads");
                T.Equal("renderers[0].vertices: does not match its file.", ItemSheetReader.CheckRenderer(bad.Value, 0, HandSheetReader.ReadMeshFile(Path.Combine(f.Folder, "TkBox.0.itemmesh")).Value, out _), "the mismatch");

                // mistakes, each with its path and sentence
                T.Equal("objects: must be a list, the root first.", ItemSheetReader.Read("{\"format\": \"tubekit.item\", \"version\": 1, \"id\": \"A\", \"contentId\": \"B\"}").Error, "no objects");
                T.Equal("format", ItemSheetReader.Read("{\"format\": \"tubekit.hand\", \"version\": 1}").ErrorPath, "another format");
                T.Equal("renderers[0].materials[1]: must name a material of the list or be null.", ItemSheetReader.Read(json.Replace("\"TkPaint\", \"TkMetal\"", "\"TkPaint\", \"Nope\"")).Error, "a material the list does not have");
            }
            T.Equal(null, ItemSheets.Read(ItemSheetFixture.Id), "without the fixture the project has no sheet of it");
        }

        [TkTest]
        static void ExportWritesFormatEightSkins()
        {
            using (new ItemSheetFixture.Use())
            {
                var root = Skin("TestStripe");
                var r = Exp.Build(root);
                Issues.NoErrors(r.Issues, "the skin exports");
                T.Need(r.Checked != null, "the package was checked");
                T.Equal(PackageReader.SkinsVersion, r.Checked.Version, "version 8");
                T.Equal(1, r.Checked.MinReader, "minReader stays 1: an older reader ignores the skins");
                T.Equal(0, r.Checked.Items.Count, "no item");
                T.Need(r.Checked.Skins.Count == 1, "one skin");
                var s = r.Checked.Skins[0];
                T.Equal("TestStripe", s.Id, "id");
                T.Equal("Test TestStripe", s.Name, "name");
                T.Equal("TkBox", string.Join(",", s.Items), "items");
                T.Equal(2, s.Materials.Count, "two entries");
                T.Equal("TkPaint", s.Materials[0].Material, "the paint");
                T.True(s.Materials[0].IsOverlay && s.Materials[0].Base != null && s.Materials[0].Color == null, "overlay by default, a base map, the game's tint");
                T.Need(r.Build.Files.ContainsKey(s.Materials[0].Base), "the package has the overlay's file " + s.Materials[0].Base);
                T.Need(ImportFiles.ReadTexture(r.Build.Files[s.Materials[0].Base], out var head, out string bad), "the overlay's file reads: " + bad);
                T.Equal((int)TextureFormat.DXT5, head.Format, "an overlay keeps its alpha, the clear parts the game's");
                T.False(head.Linear, "an overlay is a color map");
                T.Near(new[] { 0.8f, 0.2f, 0.2f, 1f }, s.Materials[1].Color, 1e-4f, "the metal's tint");
                T.True(s.Materials[1].Base == null && !s.Materials[1].NormalScale.HasValue, "the metal: a tint only");
                string json = r.Build.ToJson();
                T.True(json.Contains("\"skins\": ["), "the text has the skins list");
                T.False(json.Contains("\"mode\""), "overlay, the default, is left out of the text");

                // a row that changes nothing is not exported
                root.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkLens" });
                var r2 = Exp.Build(root);
                T.Equal(2, r2.Checked.Skins[0].Materials.Count, "the empty row is left out");

                // two skins of one ID
                var twin = Skin("TestStripe");
                var r3 = Exp.Build(root, twin);
                Issues.Expect(r3.Issues, IssueLevel.Error, "two skins of one ID", "Another skin already has the ID TestStripe");
            }
        }

        [TkTest]
        static void ChecksSayWhatToFix()
        {
            using (new ItemSheetFixture.Use())
            {
                var plain = Skin("Plain", false);
                var ps = plain.GetComponent<TubeKitSkin>();
                ps.id = "";
                ps.skinName = "";
                var v = Check(plain);
                Issues.Expect(v, IssueLevel.Error, "no ID", "The skin has no ID");
                Issues.Expect(v, IssueLevel.Error, "no name", "The skin has no Name");
                // "changes nothing" is said only when nothing else is wrong, so a skin with its ID and Name and no row says it
                var bare = Skin("Bare", false);
                Issues.Expect(Check(bare), IssueLevel.Error, "nothing changed", "changes nothing");

                var none = Skin("NoItems");
                none.GetComponent<TubeKitSkin>().items.Clear();
                Issues.Expect(Check(none), IssueLevel.Error, "no item", "names no game item");

                // a material the item does not have: the message lists its own
                var nope = Skin("NopeMaterial");
                nope.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "Nope", tint = new OptionalColor(Color.red) });
                Issues.Expect(Check(nope), IssueLevel.Error, "a material the item does not have", "TkBox has no material Nope. Its materials: TkPaint, TkMetal, TkLens.");

                // another shader
                var lens = Skin("LensTint");
                lens.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkLens", tint = new OptionalColor(Color.red) });
                Issues.Expect(Check(lens), IssueLevel.Error, "a material on another shader", "is on the shader Made/Up Lens, not the game's standard shader");

                // a map on a material with no base map: the fix keeps only the tint
                var metal = Skin("MetalMap", false);
                var row = new TubeKitSkinMaterial { material = "TkMetal", baseMap = Tex("Stripe", Stripe), tint = new OptionalColor(Color.gray) };
                metal.GetComponent<TubeKitSkin>().materials.Add(row);
                var e = Issues.Expect(Check(metal), IssueLevel.Error, "a map on a material with no base map", "has no base map, so a skin can only tint it");
                T.Equal("Keep only the Tint", e?.FixLabel, "its fix's button");
                e?.Fix();
                T.True(row.baseMap == null && row.tint.set, "the fix keeps only the tint");
                T.False(Check(metal).Any(i => i.Message.Contains("has no base map")), "fixed");

                // Replace at another size than the game's
                var small = Skin("Small", false);
                small.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkPaint", mode = SkinMode.Replace, baseMap = Tex("Small", (w, h) => Solid(w, h, new Color32(10, 200, 10, 255)), 32) });
                Issues.Expect(Check(small), IssueLevel.Warning, "a replace map of another size", "is 32 x 32, and the game's is 64 x 64");

                // a packed map in overlay mode: left out, with a fix
                var packed = Skin("PackedOverlay", false);
                var prow = new TubeKitSkinMaterial { material = "TkPaint", baseMap = Tex("Stripe", Stripe), packedMap = Tex("Packed", (w, h) => Solid(w, h, new Color32(255, 128, 0, 255))) };
                packed.GetComponent<TubeKitSkin>().materials.Add(prow);
                var pw = Issues.Expect(Check(packed), IssueLevel.Warning, "a packed map in overlay mode", "used only in Replace mode");
                T.Equal("Remove the Packed Map", pw?.FixLabel, "its fix's button");

                // an item the project has no sheet of: the warning reads it
                var unread = Skin("Unread");
                unread.GetComponent<TubeKitSkin>().items.Add("TkNotRead");
                var u = Issues.Expect(Check(unread), IssueLevel.Warning, "an item not read yet", "No item sheet of TkNotRead yet");
                T.Equal(ItemRead.Label, u?.FixLabel, "its fix reads the item");

                // a skin is not an item, and does not go on one
                var both = Skin("Both");
                both.AddComponent<TubeKitItem>();
                Issues.Expect(Check(both), IssueLevel.Error, "a skin with TubeKit Item", "A skin is not an item");
                var item = Items.Root("SkinHolder");
                Items.Prim(item, PrimitiveType.Cube, "Body", Mats.Plain("SkinHolder_Body", Color.gray));
                var child = Items.Child(item, "Skin");
                child.AddComponent<TubeKitSkin>();
                Issues.Expect(Check(item), IssueLevel.Error, "a skin on a child of an item", "goes on the root of a prefab of its own");
            }
        }

        [TkTest]
        static void GamePixelsAreRefused()
        {
            using (new ItemSheetFixture.Use())
            {
                // the game's own texture as a Replace map
                var copied = Skin("Copied", false);
                copied.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkPaint", mode = SkinMode.Replace, baseMap = Tex("Copied", ItemSheetFixture.Paint) });
                Issues.Expect(Check(copied), IssueLevel.Error, "the game's texture replaced", "is mostly the game's own texture. A mod may not ship the game's art. Set Mode to Overlay");

                // the game's own texture as a solid overlay
                var solid = Skin("SolidCopy", false);
                solid.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkPaint", baseMap = Tex("Copied", ItemSheetFixture.Paint) });
                Issues.Expect(Check(solid), IssueLevel.Error, "the game's texture as an overlay", "mostly the game's own texture where it is solid");

                // paint of the author's own: no error, overlay or replace
                var own = Skin("OwnPaint");
                T.False(Check(own).Any(i => i.Message.Contains("the game's own texture")), "a stripe on clear passes");
                var green = Skin("Green", false);
                green.GetComponent<TubeKitSkin>().materials.Add(new TubeKitSkinMaterial { material = "TkPaint", mode = SkinMode.Replace, baseMap = Tex("Green", (w, h) => Solid(w, h, new Color32(20, 180, 30, 255))) });
                T.False(Check(green).Any(i => i.Message.Contains("the game's own texture")), "a texture of one's own in Replace passes");
            }

            // the share by itself
            int n = SkinPass.Grid;
            var game = ItemSheetFixture.Paint(n, n);
            float all = SkinPass.SameShare(game, n, n, game, n, n, false, out int counted);
            T.Near(1f, all, 1e-6f, "the game's texture is all the game's");
            T.Equal(n * n, counted, "replace counts every sample");
            var clear = Solid(n, n, new Color32(0, 0, 0, 0));
            SkinPass.SameShare(clear, n, n, game, n, n, true, out int none);
            T.Equal(0, none, "a clear overlay has nothing to count");
            T.False(SkinPass.MostlyGame(0f, 0, true), "a clear overlay is not the game's");
            T.False(SkinPass.MostlyGame(0.9f, n * n / 8, true), "a small solid patch is not enough to refuse");
            T.True(SkinPass.MostlyGame(0.9f, n * n / 2, true), "a half solid overlay of the game's pixels is refused");
            T.Equal(-1f, SkinPass.SameShare(null, n, n, game, n, n, false, out _), "no picture, no share");
        }

        [TkTest]
        static void OverlayAsTheGameLaysIt()
        {
            var game = new[] { new Color32(100, 100, 100, 77), new Color32(100, 100, 100, 77) };
            var mine = new[] { new Color32(255, 0, 0, 0), new Color32(255, 0, 0, 255) };
            var o = SkinLook.Overlay(game, 2, 1, mine, 2, 1);
            T.Equal(new Color32(100, 100, 100, 77), o[0], "clear: the game's");
            T.Equal(new Color32(255, 0, 0, 77), o[1], "solid: the overlay's color, the game's alpha");
            var half = SkinLook.Overlay(new[] { new Color32(0, 0, 0, 255) }, 1, 1, new[] { new Color32(255, 255, 255, 128) }, 1, 1);
            T.Equal((byte)128, half[0].r, "half: blended in sRGB bytes");
        }

        [TkTest]
        static void UvLayoutOfEachBaseMap()
        {
            using (new ItemSheetFixture.Use())
            {
                var sheet = ItemSheets.Get(ItemSheetFixture.Id);
                T.Need(sheet != null, "the fixture reads");
                var parts = SkinLayout.Parts(sheet, "TkPaint", out string why);
                T.Need(parts != null, "the paint's parts: " + why);
                T.Equal(2, parts.Count, "the body's paint submesh and the second body, not the sight, an item of its own");
                string file = SkinLayout.FileFor("TkBox", "TkPaint");
                string settings = Path.Combine(Ctx.ProjectFolder, "UserSettings", "TubeKit");
                T.True(file.StartsWith(settings, StringComparison.OrdinalIgnoreCase), "it goes to UserSettings\\TubeKit: " + file);
                T.False(file.StartsWith(Path.Combine(Ctx.ProjectFolder, "Assets"), StringComparison.OrdinalIgnoreCase), "never into the project's assets");
                T.Equal("UV Layout TkBox TkPaint.png", Path.GetFileName(file), "its name");
                try
                {
                    var paths = SkinLayout.WriteAll(sheet, null, out why);
                    T.Need(paths != null, "written: " + why);
                    T.Equal(1, paths.Count, "one picture: TkPaint, the only own material on the standard shader with a base map");
                    var back = Pixels.DecodePng(File.ReadAllBytes(file), out int w, out int h);
                    T.True(back != null && w == 64 && h == 64, "at the game's base map's size");
                    int other = back.Count(c => c.a != 0 && !(c.r == 0 && c.g == 0 && c.b == 0));
                    T.Equal(0, other, "lines only: black on clear");
                    T.True(back[0].a == 255, "UV (0, 0) is on a line");
                }
                finally
                {
                    foreach (var p in Directory.GetFiles(settings, "UV Layout TkBox *.png")) File.Delete(p);
                }
            }
        }

        [TkTest]
        static void MaterialsFillThemselves()
        {
            using (new ItemSheetFixture.Use())
            {
                var root = Skin("Fill", false);
                var s = root.GetComponent<TubeKitSkin>();
                T.Equal("TkPaint,TkMetal,TkLens", string.Join(",", TubeKitSkinEditor.Missing(s)), "every own material of the item, in the sheet's order");
                s.materials.Add(new TubeKitSkinMaterial { material = "TkMetal" });
                T.Equal("TkPaint,TkLens", string.Join(",", TubeKitSkinEditor.Missing(s)), "the rows already there are kept");
                T.Equal(0, TubeKitSkinEditor.Unread(s).Count, "the item is read");
                s.items.Add("TkNotRead");
                T.Equal("TkNotRead", string.Join(",", TubeKitSkinEditor.Unread(s)), "the item not read yet");
            }
        }

        [TkTest]
        static void SkinsNeedTheirTubeKit()
        {
            using (new ItemSheetFixture.Use())
            {
                string folder = Ctx.Assets("SkinMod");
                var skin = Items.SavePrefab(Skin("OldTkSkin"), folder);
                var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.tubeKitVersion = "1.1.0";
                profile.items.Add(skin);
                AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
                AssetDatabase.SaveAssets();
                var r = Exp.Build(new ExportOptions { Profile = profile }, skin);
                Issues.NoErrors(r.Issues, "the mod builds");
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than a skin needs", "The skin OldTkSkin needs TubeKit " + ItemExporter.SkinsVersion);
                T.Equal("Set TubeKit Version to " + ItemExporter.SkinsVersion, w?.FixLabel, "the fix's button");
                w?.Fix();
                T.Equal(ItemExporter.SkinsVersion, profile.tubeKitVersion, "the fix sets the version");
                T.False(Exp.Build(new ExportOptions { Profile = profile }, skin).Issues.Any(i => i.Message.Contains("needs TubeKit")), "no version warning at the version");
                T.Empty(ModBuild.Check(profile).Where(i => i.Message.Contains("has no TubeKit Item")), "the profile takes a skin prefab in its items");
                var parts = ModSource.PartsOf(profile, r.Checked, false);
                T.True(parts.Contains(ModSource.Skins), "the generated test has the skins' part");
            }
        }

        [TkTest]
        static void StarterMakesASkin()
        {
            string folder = Ctx.AssetDir + "/Starter";
            Files.EnsureAssetFolder(folder);
            var asset = Starters.MakeSkin(folder + "/Skin.prefab", "StarterSkin", "Starter Skin", out string why);
            T.Need(asset != null, "the starter made a prefab: " + why);
            var s = asset.GetComponent<TubeKitSkin>();
            T.Need(s != null, "it has TubeKit Skin");
            T.Equal(null, asset.GetComponent<TubeKitItem>(), "no TubeKit Item: a skin is not an item");
            T.Equal(Starters.SkinItem, string.Join(",", s.items), "the game's Glock 17");
            T.Equal(0, s.materials.Count, "the rows come from the item sheet");
            Issues.Expect(Check(asset), IssueLevel.Error, "nothing to export yet", "changes nothing");
        }

        [TkTest]
        static void ImportRoundTrip()
        {
            using (new ItemSheetFixture.Use())
            {
                var root = Skin("RoundTripSkin");
                // the fixture's third material, TkLens, is on another shader, which a skin cannot change: two rows
                string pkg = Ctx.Disk("pkg");
                var e = ItemExporter.Export(new[] { root }, pkg, new ExportOptions { Source = "TubeKit tests" });
                T.Need(e != null && e.Folder != null, "export: " + Issues.Text(e?.Issues));
                var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
                T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
                var s = imp.Prefabs[0].GetComponent<TubeKitSkin>();
                T.Need(s != null, "the imported prefab has TubeKit Skin");
                T.Equal("RoundTripSkin", s.id, "id");
                T.Equal(2, s.materials.Count, "its rows");
                T.True(s.materials[0].baseMap != null && s.materials[0].mode == SkinMode.Overlay, "the paint's overlay is the imported texture");
            }
            // the vectors name made-up materials of G17Gen3. With no item sheet they are taken as they are. A real sheet of
            // G17Gen3 in the project (read from the developer's game) would refuse them, so the sheets are an empty folder here
            string vector = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "items", "vectors", "ok_skins"));
            T.Need(File.Exists(Path.Combine(vector, "items.json")), "the vector is at " + vector);
            string was = ItemSheets.FolderOverride;
            try
            {
                ItemSheets.FolderOverride = Ctx.Disk("no-item-sheets");
                T.Empty(PackageImporter.RoundTripDiff(vector, Ctx.AssetDir + "/Vector"), "round trip of the ok_skins vector");
                string both = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "items", "vectors", "ok_skins_and_items"));
                T.Empty(PackageImporter.RoundTripDiff(both, Ctx.AssetDir + "/Both"), "round trip of the ok_skins_and_items vector");
            }
            finally { ItemSheets.FolderOverride = was; }
        }
    }
}
