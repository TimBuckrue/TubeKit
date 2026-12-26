// Extra fore grips (TubeKit 1.4.0) in TubeKit for Unity: Fore Grip points with Hold 1 and 2 exported as foreGrip and
// foreGrip2, a gun with one Fore Grip point unchanged, the checks of an extra hold with no Hold 1 and of two points of
// one hold, the TubeKit Version warning, and the import's round trip. Made-up items only.
using System;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace TubeKit.Unity.DevTests
{
    internal static class ForeGripTests
    {
        static GameObject Rifle(string id)
        {
            var asset = Starters.Make(StarterKind.Rifle, Ctx.Assets("ForeGrips_" + id) + "/" + id + ".prefab", id, id, null, false, out string why);
            T.Need(asset != null, "the Rifle starter made " + id + ": " + why);
            var gun = Object.Instantiate(asset);
            gun.name = id;
            return gun;
        }

        static TubeKitPoint Grip(GameObject gun, string name, float z, int hold)
        {
            var p = Items.Child(gun, name, new Vector3(0f, -0.02f, z)).AddComponent<TubeKitPoint>();
            p.role = PointRole.ForeGrip;
            p.hold = hold;
            return p;
        }

        [TkTest]
        static void HoldsExportAsNamedPoints()
        {
            var one = Rifle("OneGripRifle");
            Grip(one, "Fore", 0.12f, 1);
            var it1 = Exp.One(one);
            T.True(it1.Firearm.Points.ContainsKey("foreGrip") && !it1.Firearm.Points.Keys.Any(k => PackageReader.ExtraForeGrip(k) > 0),
                   "one Fore Grip point is foreGrip, as before");

            var two = Rifle("TwoGripRifle");
            Grip(two, "Fore", 0.12f, 1);
            Grip(two, "Fore2", 0.05f, 2);
            var it2 = Exp.One(two, out var r);
            T.Equal("Fore Fore2", it2.Firearm.Points["foreGrip"] + " " + it2.Firearm.Points["foreGrip2"], "Hold 1 is foreGrip, Hold 2 is foreGrip2");
            Issues.NoErrors(r.Issues, "two holds");
        }

        [TkTest]
        static void HoldChecks()
        {
            var alone = Rifle("LoneGripRifle");
            Grip(alone, "Fore2", 0.05f, 2);
            Issues.Expect(Exp.Build(alone).Issues, IssueLevel.Error, "an extra hold with no Hold 1", "has no Fore Grip Hold 1");

            var twice = Rifle("TwiceGripRifle");
            Grip(twice, "Fore", 0.12f, 1);
            Grip(twice, "ForeA", 0.05f, 2);
            Grip(twice, "ForeB", 0.0f, 2);
            Issues.Expect(Exp.Build(twice).Issues, IssueLevel.Error, "two points of one hold", "fore grip hold 2 point");
        }

        [TkTest]
        static void HoldsNeedTheirTubeKit()
        {
            string folder = Ctx.Assets("ForeGripMod");
            var asset = Starters.Make(StarterKind.Rifle, folder + "/OldTkRifle.prefab", "OldTkRifle", "OldTkRifle", null, false, out string why);
            T.Need(asset != null, "the Rifle starter: " + why);
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(asset));
            try
            {
                Grip(root, "Fore", 0.12f, 1);
                Grip(root, "Fore2", 0.05f, 2);
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(asset));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "1.3.0";
            profile.items.Add(asset);
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r = Exp.Build(new ExportOptions { Profile = profile }, asset);
            var w = Issues.Expect(r.Issues, IssueLevel.Warning, "extra holds on an older TubeKit", ItemExporter.ForeGripsText("OldTkRifle"));
            T.Equal("Set TubeKit Version to " + ItemExporter.ForeGripsVersion, w?.FixLabel, "the fix's button");

            string disk = Ctx.Disk("foregrip_roundtrip");
            var e = ItemExporter.Export(new[] { asset }, disk, new ExportOptions { Source = "TubeKit tests: fore grips" });
            T.Need(e != null && e.Ok && e.Folder != null, "the rifle exports: " + Issues.Text(e?.Issues));
            var diffs = PackageImporter.RoundTripDiff(disk, Ctx.AssetDir + "/foregrip_roundtrip");
            T.Need(diffs != null, "RoundTripDiff returned a list");
            T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "differences between the package and the export of its import");
        }
    }
}
