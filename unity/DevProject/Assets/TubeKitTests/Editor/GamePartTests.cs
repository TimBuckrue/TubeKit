// Game parts by reference (item package format 8, a node's gamePart) and the real game item in the editor: TubeKit Game
// Part exported as the node's gamePart with minReader 8, its checks against a made-up item sheet (ItemSheetFixture), the
// place the Scene view draws a part at, the template's real model and its looks, the starter, the import and its round
// trip, and the generated test's lines. Made-up items only.
using System;
using System.IO;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class GamePartTests
    {
        /// <summary>A prop with a body of its own and a child that draws a part of the fixture's item.</summary>
        static GameObject Prop(string id, string item, string part, bool colliders = false)
        {
            var root = Items.Root(id);
            var body = Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain(id + "_Body", Color.gray), Vector3.zero, null, new Vector3(0.1f, 0.04f, 0.2f));
            body.AddComponent<BoxCollider>();
            var node = Items.Child(root, "Part", new Vector3(0f, 0.04f, 0f));
            var gp = node.AddComponent<TubeKitGamePart>();
            gp.item = item;
            gp.part = part;
            gp.colliders = colliders;
            return root;
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        [TkTest]
        static void ExportWritesTheNode()
        {
            using (new ItemSheetFixture.Use())
            {
                var root = Prop("TestPartProp", ItemSheetFixture.Id, "Body/Lid", true);
                var it = Exp.One(root, out var r);
                T.Equal(PackageReader.GamePartsVersion, r.Checked.Version, "version 8");
                T.Equal(PackageReader.GamePartsVersion, r.Checked.MinReader, "minReader 8: an older TubeKit must refuse the package");
                var n = Exp.Node(it, "Part");
                T.Need(n != null && n.GamePart != null, "the node has its game part");
                T.Equal(ItemSheetFixture.Id, n.GamePart.Item, "item");
                T.Equal("Body/Lid", n.GamePart.Part, "part");
                T.True(n.GamePart.Colliders, "colliders");
                T.True(!n.Mesh.HasValue && n.Primitive == null && n.Materials.Count == 0, "no mesh, primitive, or materials of its own");
                T.Near(new[] { 0f, 0.04f, 0f }, n.Pos, 1e-5f, "the node's place");
                string json = r.Build.ToJson();
                T.True(json.Contains("\"gamePart\": {"), "the text has the game part");

                // the whole item: no part in the text
                var whole = Prop("TestWholeProp", ItemSheetFixture.Id, "");
                var w = Exp.Node(Exp.One(whole, out var rw), "Part");
                T.True(w.GamePart != null && w.GamePart.Part == "" && !w.GamePart.Colliders, "the whole item");
                T.False(rw.Build.ToJson().Contains("\"part\""), "an empty part is left out of the text");
                var lines = ModSource.GamePartLines(rw.Checked);
                T.Equal("new[] { \"TestWholeProp\", \"Part\", \"TkBox\", \"\" },", lines.Count == 1 ? lines[0] : string.Join(" ", lines), "the generated test's line");
                T.True(ModSource.PartsOf(null, rw.Checked, false).Contains(ModSource.GameParts), "the generated test has the game parts' part");
            }
        }

        [TkTest]
        static void ChecksSayWhatToFix()
        {
            using (new ItemSheetFixture.Use())
            {
                var noItem = Prop("NoItemProp", "", "");
                Issues.Expect(Check(noItem), IssueLevel.Error, "no item", "has a TubeKit Game Part with no item");

                var nope = Prop("NopePartProp", ItemSheetFixture.Id, "Nope");
                Issues.Expect(Check(nope), IssueLevel.Error, "a part the item does not have", "TkBox has no part Nope. Its parts that draw: Body, Body/Lid, Sight.");

                var twin = Prop("TwinPartProp", ItemSheetFixture.Id, "Body#2");
                Issues.Expect(Check(twin), IssueLevel.Error, "a second object of one name", "which the game cannot find by its path");

                var spare = Prop("SparePartProp", ItemSheetFixture.Id, "Spare");
                Issues.Expect(Check(spare), IssueLevel.Error, "a part that draws nothing", "The part Spare of TkBox draws nothing");

                var unread = Prop("UnreadPartProp", "TkNotRead", "");
                var u = Issues.Expect(Check(unread), IssueLevel.Warning, "an item not read yet", "No item sheet of TkNotRead yet");
                T.Equal(ItemRead.Label, u?.FixLabel, "its fix reads the item");

                // a mesh of the author's own on the same object
                var mesh = Prop("MeshAndPartProp", ItemSheetFixture.Id, "");
                Items.Draw(mesh.transform.Find("Part").gameObject, Items.PrimitiveMesh(PrimitiveType.Cube), Mats.Plain("MeshAndPart_Body", Color.gray));
                Issues.Expect(Check(mesh), IssueLevel.Error, "a mesh and a game part", "draws a mesh of its own and has a TubeKit Game Part");

                // on the root
                var onRoot = Items.Root("RootPartProp");
                Items.Prim(onRoot, PrimitiveType.Cube, "Body", Mats.Plain("RootPart_Body", Color.gray));
                onRoot.AddComponent<TubeKitGamePart>().item = ItemSheetFixture.Id;
                Issues.Expect(Check(onRoot), IssueLevel.Error, "a game part on the root", "works on a child of the item, not on its root");

                // colliders on an item made from a template
                var gun = Items.Root("PartGun");
                gun.AddComponent<TubeKitFirearm>().template = "G17Gen3";
                var gn = Items.Child(gun, "Slide");
                var g = gn.AddComponent<TubeKitGamePart>();
                g.item = ItemSheetFixture.Id;
                g.colliders = true;
                Issues.Expect(Check(gun), IssueLevel.Warning, "colliders on a template kind", "so the colliders of the game part on");

                // a good part: no error about it
                var good = Prop("GoodPartProp", ItemSheetFixture.Id, "Body");
                T.False(Check(good).Any(i => i.Level == IssueLevel.Error), "a part the sheet has passes: " + Issues.Text(Check(good)));
            }
        }

        [TkTest]
        static void GamePartsNeedTheirTubeKit()
        {
            using (new ItemSheetFixture.Use())
            {
                string folder = Ctx.Assets("PartMod");
                var prop = Items.SavePrefab(Prop("OldTkPartProp", ItemSheetFixture.Id, "Body"), folder);
                var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.tubeKitVersion = "1.1.0";
                profile.items.Add(prop);
                AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
                AssetDatabase.SaveAssets();
                var r = Exp.Build(new ExportOptions { Profile = profile }, prop);
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than a game part needs", "draws a game part, which needs TubeKit " + ItemExporter.GamePartsVersion, "refuses the whole package");
                T.Equal("Set TubeKit Version to " + ItemExporter.GamePartsVersion, w?.FixLabel, "the fix's button");
                w?.Fix();
                T.Equal(ItemExporter.GamePartsVersion, profile.tubeKitVersion, "the fix sets the version");
            }
        }

        [TkTest]
        static void PartDrawnWhereTheGamePutsIt()
        {
            using (new ItemSheetFixture.Use())
            {
                var sheet = ItemSheets.Get(ItemSheetFixture.Id);
                T.Need(sheet != null, "the fixture reads");
                var root = Prop("PlacedProp", ItemSheetFixture.Id, "Body");
                root.transform.position = new Vector3(1f, 2f, 3f);
                var gp = root.GetComponentInChildren<TubeKitGamePart>();
                var placed = GamePartView.Placed(gp, sheet);
                T.Equal("0,1", string.Join(",", placed.Select(p => p.Key)), "the body and its lid, not the sight or the second body");
                var bodyAt = placed[0].Value.MultiplyPoint3x4(Vector3.zero);
                var lidAt = placed[1].Value.MultiplyPoint3x4(Vector3.zero);
                T.Near(new[] { 1f, 2.04f, 3f }, new[] { bodyAt.x, bodyAt.y, bodyAt.z }, 1e-4f, "the part's own place is the object's");
                T.Near(new[] { 1f, 2.1f, 3f }, new[] { lidAt.x, lidAt.y, lidAt.z }, 1e-4f, "the lid where the prefab has it below the body");

                gp.part = "";
                var all = GamePartView.Placed(gp, sheet);
                T.Equal("0,1,2,3", string.Join(",", all.Select(p => p.Key)), "the whole item: every renderer that is switched on");
                var body = all[0].Value.MultiplyPoint3x4(Vector3.zero);
                T.Near(new[] { 1f, 2.09f, 3f }, new[] { body.x, body.y, body.z }, 1e-4f, "the whole item: the body where the prefab has it below the root");

                gp.part = "Nope";
                T.Equal(0, GamePartView.Placed(gp, sheet).Count, "a part the sheet does not have draws nothing");

                var rows = TubeKitGamePartEditor.Parts(sheet);
                T.Equal("|Body|Body/Lid|Sight", string.Join("|", rows.Select(x => x.Value)), "the choices: Whole item first");
                T.Equal(TubeKitGamePartEditor.WholeItem, rows[0].Shown, "the first choice reads Whole item");
            }
            T.Equal(null, GamePartView.BoxOf("TkNoSheet", "Body"), "no template sheet: no box, only the name");
        }

        [TkTest]
        static void TemplateRealModel()
        {
            using (new ItemSheetFixture.Use())
            {
                var gun = Items.Root("RealGun");
                var f = gun.AddComponent<TubeKitFirearm>();
                f.template = ItemSheetFixture.Id;
                var real = TemplateGhost.RealSheet(f);
                T.Need(real != null, "the template's item sheet is found by its template");
                var model = TemplateGhost.RealModel(f, real, null);
                T.Equal(4, model.Count, "every renderer that is switched on");
                T.True(model.All(m => m.Value.Value == GhostState.Drawn), "without a template sheet every object is still drawn");
                var lid = model.First(m => m.Key == 1).Value.Key.MultiplyPoint3x4(Vector3.zero);
                T.Near(new[] { 0f, 0.11f, 0f }, new[] { lid.x, lid.y, lid.z }, 1e-5f, "the lid at its place in the item's frame");
                f.template = "TkNotRead";
                T.Equal(null, TemplateGhost.RealSheet(f), "no item sheet: the wire boxes stand alone");
            }
            var drawn = ItemDraw.Of(GhostState.Drawn);
            var replaced = ItemDraw.Of(GhostState.Replaced);
            var hidden = ItemDraw.Of(GhostState.Hidden);
            T.True(!drawn.SeeThrough && drawn.Bright < 1f, "still drawn: solid and dimmed");
            T.True(replaced.SeeThrough && replaced.Tint.g > replaced.Tint.r && replaced.Tint.g > replaced.Tint.b, "replaced: see-through green");
            T.True(hidden.SeeThrough && hidden.Alpha < replaced.Alpha, "hidden: fainter than replaced");
        }

        [TkTest]
        static void StarterAddsAGamePart()
        {
            var root = Items.Root("StarterPartProp");
            Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("StarterPart_Body", Color.gray));
            var go = Starters.AddGamePart(root.transform.Find("Body").gameObject, out string why);
            T.Need(go != null, "added: " + why);
            T.Equal(root.transform.Find("Body"), go.transform.parent, "under the selected object");
            var gp = go.GetComponent<TubeKitGamePart>();
            T.True(gp != null && gp.item == Starters.SkinItem && gp.part == "", "the whole Glock 17 to start");
            var loose = new GameObject("Loose");
            T.Equal(null, Starters.AddGamePart(loose, out why), "not under an item");
            T.True(why != null && why.StartsWith("Select an object of an item"), "says what to select: " + why);
        }

        [TkTest]
        static void ImportRoundTrip()
        {
            string vector = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "items", "vectors", "ok_game_parts"));
            T.Need(File.Exists(Path.Combine(vector, "items.json")), "the vector is at " + vector);
            var imp = PackageImporter.Import(vector, Ctx.AssetDir + "/Imported", new ImportOptions());
            T.Need(imp != null && imp.Ok && imp.Prefabs.Count > 0, "import: " + Issues.Text(imp?.Issues));
            T.True(imp.Prefabs.Any(p => p.GetComponentInChildren<TubeKitGamePart>(true) != null), "a node got TubeKit Game Part");
            T.Empty(PackageImporter.RoundTripDiff(vector, Ctx.AssetDir + "/Again"), "round trip of the ok_game_parts vector");
        }
    }
}
