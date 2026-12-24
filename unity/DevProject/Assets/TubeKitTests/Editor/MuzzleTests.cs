// Format 8's muzzle mounts and mount covers in TubeKit for Unity: TubeKit Firearm's Muzzle Mounts, Takes No Muzzle
// Device, and Muzzle Thread Length exported as firearm.muzzleMounts and firearm.muzzleThreadLength, TubeKit Mount
// Cover as its node's mountCover, the package's version, the checks with and without the sample sheets
// (tests\sheets\vectors), the TubeKit Version warning, and the import's round trip. Made-up items only.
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
    internal static class MuzzleTests
    {
        const string Narrow = "extref://footlong.base/MuzzleThreaded_Narrow", Ak = "extref://footlong.base/MountType_AKMuzzleThread";

        static string SampleSheets => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "sheets", "vectors"));

        static void WithSheets(string folder, Action body)
        {
            string was = TemplateSheets.FolderOverride;
            TemplateSheets.FolderOverride = folder;
            try { body(); }
            finally { TemplateSheets.FolderOverride = was; }
        }

        /// <summary>a pistol on the sample sheet's pistol, with a frame, a slide, a muzzle point, and a protector at the muzzle</summary>
        static GameObject Pistol(string id, bool protector = true)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("F_" + id, Color.gray), new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("S_" + id, Color.gray), new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            Items.Child(root, "Muzzle", new Vector3(0f, 0.028f, 0.096f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
            if (protector)
                Items.Prim(root, PrimitiveType.Cylinder, "Protector", Mats.Plain("P_" + id, Color.yellow), new Vector3(0f, 0.028f, 0.104f),
                           Quaternion.Euler(90f, 0f, 0f), new Vector3(0.013f, 0.008f, 0.013f)).AddComponent<TubeKitMountCover>();
            return root;
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        [TkTest]
        static void ExportWritesTheMuzzleMounts()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                // two chosen types and a thread length
                var two = Pistol("MuzzleTwo");
                var g = two.GetComponent<TubeKitFirearm>();
                g.muzzleMounts = new List<string> { Narrow, Ak, " ", Narrow };
                g.muzzleThreadLength = new OptionalFloat(0.013f);
                var it = Exp.One(two, out var r);
                T.Equal(8, r.Checked.Version, "version 8");
                T.Equal(1, r.Checked.MinReader, "minReader stays: an older TubeKit builds the gun with its template's muzzle");
                T.Equal(Narrow + "," + Ak, string.Join(",", it.Firearm.MuzzleMounts), "the two types, the empty line and the second Narrow left out");
                T.Near(0.013f, it.Firearm.MuzzleThreadLength ?? -1f, 1e-6f, "the thread length");
                var cover = Exp.Node(it, "Protector").MountCover;
                T.Need(cover != null, "the protector's mount cover");
                T.Equal("muzzle", cover.Mount, "the cover follows the muzzle");
                T.Equal("hide", cover.WhileMounted, "and hides while something is on it");
                string json = r.Build.ToJson();
                T.True(json.Contains("\"muzzleMounts\": [") && json.Contains("\"mountCover\": {"), "the text has both");

                // none: an empty list
                var none = Pistol("MuzzleNone", false);
                none.GetComponent<TubeKitFirearm>().noMuzzleDevice = true;
                var n = Exp.One(none, out var rn);
                T.True(n.Firearm.MuzzleMounts != null && n.Firearm.MuzzleMounts.Count == 0, "Takes No Muzzle Device is an empty list");
                T.True(rn.Build.ToJson().Contains("\"muzzleMounts\": []"), "written as an empty list");

                // nothing chosen: the template's, and nothing of format 8 in the package
                var plain = Pistol("MuzzlePlain", false);
                var p = Exp.One(plain, out var rp);
                T.True(p.Firearm.MuzzleMounts == null && !p.Firearm.MuzzleThreadLength.HasValue, "nothing chosen: the template's");
                T.True(rp.Checked.Version < 8, "a gun without format 8's fields keeps the lowest version: " + rp.Checked.Version);
                // a gun's points may name its Muzzle point: only the fields of the muzzle mounts and covers must be absent
                string plainJson = rp.Build.ToJson();
                T.False(plainJson.Contains("\"muzzleMounts\"") || plainJson.Contains("\"muzzleThreadLength\"") || plainJson.Contains("\"mountCover\""), "the text says nothing of muzzle mounts");

                // a cover that shows, on a rail of the gun's own
                var railed = Pistol("MuzzleRailCover", false);
                var rail = Items.Child(railed, "UnderRail", new Vector3(0f, -0.05f, 0.08f), Quaternion.Euler(0f, 0f, 180f));
                var rp2 = rail.AddComponent<TubeKitPoint>();
                rp2.role = PointRole.Rail;
                rp2.ownRail = true;
                rp2.railLength = 0.04f;
                var ring = Items.Prim(railed, PrimitiveType.Cube, "RailCap", Mats.Plain("R_RailCover", Color.gray), new Vector3(0f, -0.055f, 0.08f), null, new Vector3(0.02f, 0.01f, 0.04f));
                var mc = ring.AddComponent<TubeKitMountCover>();
                mc.mount = CoverMount.Rail;
                mc.railName = "UnderRail";
                mc.whileMounted = WhileMounted.Show;
                var rc = Exp.Node(Exp.One(railed), "RailCap").MountCover;
                T.True(rc != null && rc.Mount == "rail:UnderRail" && rc.WhileMounted == "show", "a rail cover that shows: " + (rc == null ? "none" : rc.Mount + " " + rc.WhileMounted));
            });
        }

        [TkTest]
        static void ChecksSayWhatToFix()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var own = Pistol("MuzzleOwnType", false);
                own.GetComponent<TubeKitFirearm>().muzzleMounts = new List<string> { "own:Thread" };
                Issues.Expect(Check(own), IssueLevel.Error, "a mount type of the mod's own", "must be a game mount type's ID or full content ID");

                var both = Pistol("MuzzleBoth", false);
                var bg = both.GetComponent<TubeKitFirearm>();
                bg.noMuzzleDevice = true;
                bg.muzzleMounts = new List<string> { Narrow };
                Issues.Expect(Check(both), IssueLevel.Warning, "none and a list", "Takes No Muzzle Device is on, so the checked Muzzle Mounts are not used");

                var longThread = Pistol("MuzzleLong", false);
                longThread.GetComponent<TubeKitFirearm>().muzzleThreadLength = new OptionalFloat(0.2f);
                Issues.Expect(Check(longThread), IssueLevel.Error, "a thread too long", "Muzzle Thread Length must be above 0 and at most 0.1 meters");

                var prop = Items.Root("CoveredProp");
                Items.Prim(prop, PrimitiveType.Cube, "Body", Mats.Plain("CoveredProp_Body", Color.gray)).AddComponent<TubeKitMountCover>();
                Issues.Expect(Check(prop), IssueLevel.Warning, "a cover on a prop", "works on a gun only, so the part is always drawn");

                var onRoot = Pistol("MuzzleCoverRoot", false);
                onRoot.AddComponent<TubeKitMountCover>();
                Issues.Expect(Check(onRoot), IssueLevel.Error, "a cover on the root", "works on a child of the gun, not on its root");

                var noName = Pistol("MuzzleCoverNoName");
                noName.transform.Find("Protector").GetComponent<TubeKitMountCover>().mount = CoverMount.Rail;
                Issues.Expect(Check(noName), IssueLevel.Error, "a rail cover with no name", "follows a rail with no name");

                var good = Pistol("MuzzleGood");
                good.GetComponent<TubeKitFirearm>().muzzleMounts = new List<string> { Narrow };
                T.False(Check(good).Any(i => i.Level == IssueLevel.Error), "a good gun passes: " + Issues.Text(Check(good)));
            });
        }

        [TkTest]
        static void SheetChecksKnowTheTemplatesMount()
        {
            WithSheets(SampleSheets, () =>
            {
                var sheet = T.Need(TemplateSheets.Get("SamplePistol", "firearm"), "the sample pistol's sheet");
                T.Equal(Narrow, sheet.Firearm.MuzzleMounts != null ? string.Join(",", sheet.Firearm.MuzzleMounts) : "none", "the sheet's muzzle mounts");
                var gun = Pistol("MuzzleSheet").GetComponent<TubeKitFirearm>();
                T.Equal(Narrow, string.Join(",", MuzzleMountsGui.TemplateTypes(gun, sheet)), "the inspector's default is the sheet's");

                var none = Pistol("MuzzleSheetNone");
                none.GetComponent<TubeKitFirearm>().noMuzzleDevice = true;
                Issues.Expect(Check(none), IssueLevel.Warning, "a protector on a gun that takes nothing", "The gun takes no muzzle device, so the TubeKit Mount Cover on");

                var rail = Pistol("MuzzleSheetRail");
                var mc = rail.transform.Find("Protector").GetComponent<TubeKitMountCover>();
                mc.mount = CoverMount.Rail;
                mc.railName = "NoSuchRail";
                Issues.Expect(Check(rail), IssueLevel.Warning, "a rail the gun does not have", "The gun has no rail NoSuchRail");

                var fine = Pistol("MuzzleSheetFine");
                T.False(Check(fine).Any(i => i.Message.Contains("Mount Cover")), "a protector on the template's own muzzle mount: no warning: " + Issues.Text(Check(fine)));
            });
        }

        [TkTest]
        static void MuzzleMountsNeedTheirTubeKit()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                string folder = Ctx.Assets("MuzzleMod");
                var gun = Items.SavePrefab(Pistol("OldTkMuzzle"), folder);
                var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.tubeKitVersion = "1.1.0";
                profile.items.Add(gun);
                AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
                AssetDatabase.SaveAssets();
                var r = Exp.Build(new ExportOptions { Profile = profile }, gun);
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than muzzle mounts need", "chooses its muzzle mounts or has a mount cover, which need TubeKit " + ItemExporter.MuzzleVersion);
                T.Equal("Set TubeKit Version to " + ItemExporter.MuzzleVersion, w?.FixLabel, "the fix's button");
                w?.Fix();
                T.Equal(ItemExporter.MuzzleVersion, profile.tubeKitVersion, "the fix sets the version");
            });
        }

        [TkTest]
        static void ImportRoundTrips()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var a = Pistol("MuzzleRtTwo");
                var ga = a.GetComponent<TubeKitFirearm>();
                ga.muzzleMounts = new List<string> { Narrow, Ak };
                ga.muzzleThreadLength = new OptionalFloat(0.0175f);
                a.transform.Find("Protector").GetComponent<TubeKitMountCover>().whileMounted = WhileMounted.Show;
                var b = Pistol("MuzzleRtNone", false);
                b.GetComponent<TubeKitFirearm>().noMuzzleDevice = true;
                string folder = Ctx.Disk("muzzle_roundtrip");
                var e = ItemExporter.Export(new[] { a, b }, folder, new ExportOptions { Source = "TubeKit tests: muzzle" });
                T.Need(e != null && e.Ok && e.Folder != null, "the guns export: " + Issues.Text(e?.Issues));
                var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/muzzle_roundtrip");
                T.Need(diffs != null, "RoundTripDiff returned a list");
                T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "differences between the package and the export of its import");
            });
        }
    }
}
