// Items in the Hub and the Facility (format 5): TubeKit Item's
// Hub and Facility settings, their export into the hub block and format 5, for every kind (a prop's and an attachment's
// price is their own and required), the editor's checks and their fixes, the profile's TubeKit Version, the recycle line
// by the game's rule, and the import back.
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class HubTests
    {
        static GameObject Magazine(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitMagazine>().template = "GPistol_9mm_17rd_Magazine";
            Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("Teal_" + id, new Color(0.1f, 0.55f, 0.55f)),
                       new Vector3(0f, -0.031f, 0.001f), null, new Vector3(0.024f, 0.124f, 0.034f));
            return root;
        }

        static PkgItem Built(GameObject root, out ExportResult r)
        {
            r = Exp.Build(root);
            Issues.NoErrors(r.Issues, "export of " + root.name);
            T.Need(r.Checked != null && r.Checked.Error == null, "the reader read the package: " + r.Checked?.Error + " " + Issues.Text(r.Issues));
            string id = root.GetComponent<TubeKitItem>().id;
            var it = r.Checked.Items.FirstOrDefault(i => i.Id == id);
            T.Need(it != null, "the package has the item " + id);
            return it;
        }

        static HubSettings On(GameObject root)
        {
            var h = root.GetComponent<TubeKitItem>().hub;
            h.inHubAndFacility = true;
            ExportCache.Bump();
            return h;
        }

        [TkTest]
        static void OffWritesNothing()
        {
            var mag = Magazine("HubOffMag");
            var it = Built(mag, out var r);
            T.Equal(null, it.Hub, "no hub block");
            T.False(r.Build.ToJson().Contains("\"hub\""), "the text has no hub");
            T.Equal(2, r.Checked.Version, "an item without the block writes the lowest version that fits");
        }

        [TkTest]
        static void EveryField()
        {
            var mag = Magazine("HubMagAll");
            var h = On(mag);
            h.meat = new OptionalInt(60);
            h.mustard = new OptionalInt(15);
            h.unlockByLevel = true;
            h.unlockLevel = 6;
            h.chipLevels = ChipLevel.UpperReach | ChipLevel.Offices;
            h.chipChance = 0.3f;
            var it = Built(mag, out var r);
            T.Need(it.Hub != null, "the hub block is read");
            T.Equal(60, it.Hub.Meat, "meat");
            T.Equal(15, it.Hub.Mustard, "mustard");
            T.False(it.Hub.Metal.HasValue, "metal left off: the template's");
            T.Equal(6, it.Hub.UnlockLevel, "unlockLevel");
            T.Equal("FLevel_Bunker1_UpperReach FLevel_Bunker2_Offices", string.Join(" ", it.Hub.ChipLevels), "chip levels by asset name");
            T.Near(0.3f, it.Hub.ChipChance, 1e-6f, "chance");
            T.Equal(5, r.Checked.Version, "format 5");
            T.Equal(1, r.Checked.MinReader, "minReader stays 1");
            T.Empty(r.Checked.Warnings, "the reader's warnings");
        }

        [TkTest]
        static void FreeAtLevelOne()
        {
            var mag = Magazine("HubFree");
            var h = On(mag);
            h.meat = new OptionalInt(0);
            h.mustard = new OptionalInt(0);
            h.metal = new OptionalInt(0);
            h.unlockByLevel = true;
            h.unlockLevel = 1;
            var it = Built(mag, out var r);
            T.True(it.Hub != null && it.Hub.Meat == 0 && it.Hub.Mustard == 0 && it.Hub.Metal == 0 && it.Hub.UnlockLevel == 1, "a free item from level 1");
            T.Empty(r.Issues.Where(i => i.Level == IssueLevel.Warning).Select(i => i.Message), "warnings");
            T.Equal("Recycles for 0, 0, 0 at the start and 0, 0, 0 at the last upgrade", HubMath.RecycleLine(0, 0, 0), "a free item recycles for nothing");
        }

        [TkTest]
        static void EveryLevelIsAll()
        {
            var mag = Magazine("HubEvery");
            var h = On(mag);
            h.unlockByLevel = false;
            h.chipLevels = ChipLevel.UpperReach | ChipLevel.InfectedReach | ChipLevel.Offices | ChipLevel.Warehouses | ChipLevel.Habs | ChipLevel.Stilts;
            var it = Built(mag, out _);
            T.Equal("all", string.Join(" ", it.Hub.ChipLevels), "every level with a VendO is written as all");
        }

        [TkTest]
        static void Checks()
        {
            var mag = Magazine("HubChecks");
            var h = On(mag);
            h.unlockByLevel = false;
            h.chipLevels = 0;
            Issues.Expect(Exp.Build(mag).Issues, IssueLevel.Warning, "no unlock and no chip", "can never be bought");
            h.unlockByLevel = true;
            h.metal = new OptionalInt(5001);
            ExportCache.Bump();
            Issues.Expect(Exp.Build(mag).Issues, IssueLevel.Warning, "above a Facility VendO's wallet", "Facility VendO holds");
            h.metal = new OptionalInt(30001);
            ExportCache.Bump();
            Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "above any player's capacity", "more than a player can ever hold");
            h.metal = new OptionalInt(-1);
            ExportCache.Bump();
            Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "below 0", "0 or more");
            h.metal = OptionalInt.Unset(0);
            mag.GetComponent<TubeKitItem>().vendo.listed = false;
            ExportCache.Bump();
            var noVendo = Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "no VendO part", "needs the VendO part");
            T.Need(noVendo != null && noVendo.Fix != null && noVendo.FixLabel == "Turn on Listed", "the VendO check offers its fix");
            noVendo.Fix();
            ExportCache.Bump();
            T.True(mag.GetComponent<TubeKitItem>().vendo.listed, "the fix turns Listed on");
            Issues.NoErrors(ItemExporter.Validate(mag), "after the VendO fix");

            h.metal = new OptionalInt(30001);
            ExportCache.Bump();
            var dear = Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "above any player's capacity, for its fix", "more than a player can ever hold");
            T.Need(dear != null && dear.Fix != null, "the capacity check offers its fix");
            dear.Fix();
            T.True(h.metal.set && h.metal.value == PackageReader.MaxPrice, "the fix lowers it to the most a player holds: " + h.metal.value);
            h.metal = new OptionalInt(-3);
            ExportCache.Bump();
            var below = Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Error, "below 0, for its fix", "0 or more");
            T.Need(below != null && below.Fix != null, "the check below 0 offers its fix");
            below.Fix();
            T.True(h.metal.set && h.metal.value == 0, "the fix sets it to 0: " + h.metal.value);
        }

        /// <summary>A prop with every field: written as a template kind's is, its price its own</summary>
        [TkTest]
        static void PropSold()
        {
            var prop = Items.SimpleProp("HubPropSold");
            var h = On(prop);
            h.meat = new OptionalInt(90);
            h.mustard = new OptionalInt(150);
            h.metal = new OptionalInt(60);
            h.unlockByLevel = true;
            h.unlockLevel = 5;
            h.chipLevels = ChipLevel.Offices;
            h.chipChance = 0.5f;
            var it = Built(prop, out var r);
            T.Need(it.Hub != null, "a prop's hub block is written and read");
            T.True(it.Hub.Meat == 90 && it.Hub.Mustard == 150 && it.Hub.Metal == 60, "the price");
            T.Equal(5, it.Hub.UnlockLevel, "unlockLevel");
            T.Equal("FLevel_Bunker2_Offices", string.Join(" ", it.Hub.ChipLevels), "the chip level");
            T.Equal(5, r.Checked.Version, "format 5");
            T.Empty(r.Checked.Warnings, "the reader's warnings");
            T.Empty(r.Issues.Where(i => i.Level == IssueLevel.Warning).Select(i => i.Message), "the editor's warnings");
            T.Equal("Recycles for 12, 20, 8 at the start and 45, 75, 30 at the last upgrade", HubMath.RecycleLine(90, 150, 60), "its recycle line");
        }

        /// <summary>An attachment with one price on: the others are 0, left out of the package as the reader reads them</summary>
        [TkTest]
        static void AttachmentOnePrice()
        {
            var att = Items.SimpleAttachment("HubRailSold");
            var h = On(att);
            h.mustard = new OptionalInt(20);
            h.unlockByLevel = false;
            h.chipLevels = ChipLevel.UpperReach | ChipLevel.InfectedReach | ChipLevel.Offices | ChipLevel.Warehouses | ChipLevel.Habs | ChipLevel.Stilts;
            var it = Built(att, out var r);
            T.Need(it.Hub != null, "an attachment's hub block is written and read");
            T.True(!it.Hub.Meat.HasValue && it.Hub.Mustard == 20 && !it.Hub.Metal.HasValue, "only the mustard is written");
            T.Equal("all", string.Join(" ", it.Hub.ChipLevels), "every level with a VendO");
            T.Empty(r.Checked.Warnings, "the reader's warnings");
        }

        /// <summary>A prop or an attachment with no price: an error with its fix, which makes it export</summary>
        [TkTest]
        static void PropNeedsPrice()
        {
            foreach (var root in new[] { Items.SimpleProp("HubPropNoPrice"), Items.SimpleAttachment("HubRailNoPrice") })
            {
                var h = On(root);
                h.unlockByLevel = true;
                h.unlockLevel = 2;
                var i = Issues.Expect(ItemExporter.Validate(root), IssueLevel.Error, root.name + " with no price", "needs a price");
                T.Need(i != null && i.Fix != null && i.FixLabel == "Turn on the three prices", root.name + ": the check offers its fix");
                i.Fix();
                ExportCache.Bump();
                T.True(h.meat.set && h.mustard.set && h.metal.set, root.name + ": the fix turns the three prices on");
                var it = Built(root, out _);
                T.True(it.Hub != null && it.Hub.Meat == 0 && it.Hub.Mustard == 0 && it.Hub.Metal == 0, root.name + ": free after the fix, until the author sets the price");
            }
        }

        /// <summary>A price box left off says what it is: the template's on a magazine, 0 on a prop or an attachment</summary>
        [TkTest]
        static void PriceOffSaysWhatItIs()
        {
            var mag = Magazine("HubMagOffWord");
            var prop = Items.SimpleProp("HubPropOffWord");
            var att = Items.SimpleAttachment("HubRailOffWord");
            foreach (var root in new[] { mag, prop, att })
            {
                On(root);
                bool templateKind = root == mag;
                var price = new UnityEditor.SerializedObject(root.GetComponent<TubeKitItem>()).FindProperty("hub").FindPropertyRelative("meat");
                T.Need(OptionalDrawer.IsOptional(price), root.name + ": the price is drawn by the drawer");
                string want = templateKind ? OptionalDrawer.TemplateWord : "0";
                T.Equal(want, OptionalDrawer.Shown(price, null, TubeKitItemEditor.PriceOffWord(templateKind)), root.name + ": Meat left off");
            }
        }

        /// <summary>The reader leaves out a prop's hub block with no price, in the words of the converter's checker</summary>
        [TkTest]
        static void ReaderNeedsPropPrice()
        {
            // a primitive needs its one material, or the item is skipped before its hub part is read
            const string json = "{\"format\":\"tubekit.items\",\"version\":5,\"materials\":[{\"id\":\"Gray\"}],\"items\":[{\"id\":\"Box\",\"kind\":\"prop\",\"name\":\"Box\"," +
                                "\"nodes\":[{\"name\":\"Body\",\"primitive\":\"cube\",\"materials\":[\"Gray\"]}],\"vendo\":{},\"hub\":{\"unlockLevel\":2}}]}";
            var doc = PackageReader.Read(json, null);
            T.Need(doc.Error == null && doc.Items.Count == 1, "the package is read: error " + (doc.Error ?? "none") + ", items " + doc.Items.Count
                   + ", skipped " + string.Join(" | ", doc.Skipped.Select(kv => kv.Key + ": " + kv.Value)) + ", warnings " + string.Join(" | ", doc.Warnings));
            T.Equal(null, doc.Items[0].Hub, "the hub block is left out");
            string want = "Box: hub.price: " + PackageReader.PriceRequired + " " + PackageReader.HubLeftOut;
            T.True(doc.Warnings.Contains(want), "the warning: " + string.Join(" | ", doc.Warnings));
        }

        [TkTest]
        static void ProfileVersion()
        {
            var mag = Magazine("HubVersion");
            On(mag).unlockLevel = 3;
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = ItemExporter.TemplateKindsVersion;
            var old = Issues.Expect(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "format 5 with TubeKit Version 0.2.0", "the Hub and the Facility");
            T.Equal("tubeKitVersion", old?.Path, "it is about the profile's TubeKit Version");
            // TubeKit 0.3.0 reads format 4 only: a profile there still gets the warning
            profile.tubeKitVersion = ItemExporter.FormatFourVersion;
            Issues.Expect(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "format 5 with TubeKit Version 0.3.0", "TubeKit " + ItemExporter.FormatFiveVersion);
            profile.tubeKitVersion = ItemExporter.FormatFiveVersion;
            T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = profile }, mag).Issues, IssueLevel.Warning, "TubeKit Version"), "no warning at " + ItemExporter.FormatFiveVersion);
            Object.DestroyImmediate(profile);
        }

        /// <summary>A prop or an attachment in the Hub needs the TubeKit that sells them, newer than format 5's: a warning with its button</summary>
        [TkTest]
        static void PropProfileVersion()
        {
            foreach (var root in new[] { Items.SimpleProp("HubPropVersion"), Items.SimpleAttachment("HubRailVersion") })
            {
                var h = On(root);
                h.meat = new OptionalInt(40);
                h.unlockLevel = 3;
                var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.tubeKitVersion = ItemExporter.FormatFiveVersion;
                var r = Exp.Build(new ExportOptions { Profile = profile }, root);
                Issues.NoErrors(r.Issues, root.name + " builds");
                T.Equal(PackageReader.HubVersion, r.Checked?.Version ?? 0, root.name + ": still format 5");
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, root.name + " at TubeKit " + ItemExporter.FormatFiveVersion, "props or attachments in the Hub");
                T.Equal("tubeKitVersion", w?.Path, root.name + ": it is about the profile's TubeKit Version");
                T.Equal("Set TubeKit Version to " + ItemExporter.HubPartsVersion, w?.FixLabel, root.name + ": the fix's button");
                T.True(ItemExporter.OlderThan(ItemExporter.FormatFiveVersion, ItemExporter.HubPartsVersion), "props and attachments in the Hub came after format 5");
                w.Fix();
                T.Equal(ItemExporter.HubPartsVersion, profile.tubeKitVersion, root.name + ": the fix sets the version");
                T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = profile }, root).Issues, IssueLevel.Warning, "TubeKit Version"),
                        root.name + ": no warning at " + ItemExporter.HubPartsVersion);
                Object.DestroyImmediate(profile);
            }
            // a magazine in the Hub still needs only format 5's TubeKit
            var mag = Magazine("HubMagVersion");
            On(mag).unlockLevel = 3;
            var mp = ScriptableObject.CreateInstance<TubeKitModProfile>();
            mp.tubeKitVersion = ItemExporter.FormatFiveVersion;
            T.Equal(null, Issues.Find(Exp.Build(new ExportOptions { Profile = mp }, mag).Issues, IssueLevel.Warning, "TubeKit Version"), "a magazine at " + ItemExporter.FormatFiveVersion);
            Object.DestroyImmediate(mp);
        }

        [TkTest]
        static void RecycleLine()
        {
            T.Equal("Recycles for 12, 20, 8 at the start and 45, 75, 30 at the last upgrade", HubMath.RecycleLine(90, 150, 60), "the worked example");
            T.Equal("Recycles for 21, 0, 45 at the start and 80, 0, 170 at the last upgrade", HubMath.RecycleLine(160, 0, 340), "the M1911A1's price");
        }

        [TkTest]
        static void ImportBack()
        {
            var h = new PkgHub { Meat = 60, Metal = 70, UnlockLevel = 6, ChipChance = 0.3f };
            h.ChipLevels.Add("extref://footlong.base/FLevel_Bunker2_Offices");
            h.ChipLevels.Add("FLevel_Bunker1_UpperReach");
            var s = ItemPrefab.HubOf(h);
            T.True(s.inHubAndFacility && s.meat.set && s.meat.value == 60 && !s.mustard.set && s.metal.set && s.metal.value == 70, "the price, the mustard left off");
            T.True(s.unlockByLevel && s.unlockLevel == 6, "the unlock level");
            T.Equal(ChipLevel.UpperReach | ChipLevel.Offices, s.chipLevels, "the levels, by either form");
            T.Near(0.3f, s.chipChance, 1e-6f, "the chance");
            var all = new PkgHub();
            all.ChipLevels.Add("all");
            T.Equal(ChipLevel.UpperReach | ChipLevel.InfectedReach | ChipLevel.Offices | ChipLevel.Warehouses | ChipLevel.Habs | ChipLevel.Stilts,
                    ItemPrefab.HubOf(all).chipLevels, "all sets every level with a VendO");
            T.False(ItemPrefab.HubOf(null).inHubAndFacility, "no block, off");
        }
    }
}
