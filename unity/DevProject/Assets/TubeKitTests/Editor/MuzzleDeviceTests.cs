// Format 10's muzzle devices in TubeKit for Unity: the Muzzle Device starter exported as it comes (a muzzle device on
// MuzzleDevice_A2FlashHider, no value set), its values, its muzzle and one of the template's mounts as points, a rail of
// its own, the checks (a fraction out of range, a Rail point without a name), the TubeKit Version warning, and the
// import's round trip. Made-up items only.
using System;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class MuzzleDeviceTests
    {
        static GameObject Device(string id)
        {
            string folder = Ctx.Assets("Device_" + id);
            var asset = Starters.Make(StarterKind.MuzzleDevice, folder + "/" + id + ".prefab", id, id, null, false, out string why);
            return T.Need(asset, "the Muzzle Device starter made " + id + ": " + why);
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        static GameObject Child(GameObject root, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pos;
            return go;
        }

        [TkTest]
        static void DeviceStarterExportsAsItComes()
        {
            var dev = Device("StarterHider");
            var it = Exp.One(dev, out var r);
            T.Equal(PackageReader.MuzzleDeviceKind, it.Kind, "a muzzle device");
            T.Equal(PackageReader.MeleeVersion, r.Checked.Version, "version 10");
            T.Equal(1, r.Checked.MinReader, "minReader stays 1: an older TubeKit skips the item");
            var m = it.MuzzleDevice;
            T.Equal(Starters.DeviceTemplate, m.Template, "on the A2 flash hider");
            T.True(m.Suppressed == null && m.FlashSuppression == null && m.SmokeSuppression == null && m.InaccuracyMOA == null && m.Points.Count == 0,
                   "every value the template's");
            T.Empty(Check(dev).Where(i => i.Level != IssueLevel.Info).Select(i => i.ToString()), "the starter has no error or warning");
        }

        [TkTest]
        static void ValuesPointsAndRail()
        {
            var src = Device("LongHider");
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(src));
            try
            {
                var d = root.GetComponent<TubeKitMuzzleDevice>();
                d.suppressed = new OptionalBool(true);
                d.flashSuppression = new OptionalFloat(0.9f);
                d.inaccuracy = new OptionalFloat(0.5f);
                Child(root, "Muzzle", new Vector3(0f, 0f, 0.06f)).AddComponent<TubeKitPoint>().role = PointRole.Muzzle;
                var qd = Child(root, "QD", new Vector3(0f, 0f, 0.01f)).AddComponent<TubeKitPoint>();
                qd.role = PointRole.Rail;
                qd.railName = "_QDMount";
                Child(root, "TopRail", new Vector3(0f, 0.012f, 0.03f)).AddComponent<TubeKitMount>().length = 0.03f;
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(src));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var m = Exp.One(src).MuzzleDevice;
            T.Equal("True 0.9 0.5", m.Suppressed + " " + m.FlashSuppression + " " + m.InaccuracyMOA, "the values");
            T.Equal("Muzzle QD", m.Points["muzzle"] + " " + m.Points["rail:_QDMount"], "the muzzle and the template's mount");
            var it = Exp.One(src);
            T.True(it.Nodes.Any(n => n.Name == "TopRail" && n.Mount != null && Math.Abs(n.Mount.Length - 0.03f) < 1e-6f), "a rail of its own on TopRail");
        }

        [TkTest]
        static void DeviceChecks()
        {
            var src = Device("BadHider");
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(src));
            try
            {
                root.GetComponent<TubeKitMuzzleDevice>().smokeSuppression = new OptionalFloat(2f);
                Child(root, "NoName", Vector3.zero).AddComponent<TubeKitPoint>().role = PointRole.Rail;
                var issues = Check(root);
                Issues.Expect(issues, IssueLevel.Error, "a fraction above 1", "The Smoke Suppression must be from 0 to 1");
                Issues.Expect(issues, IssueLevel.Error, "a Rail point with no name", "On a muzzle device a Rail point moves one of the template's mounts");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [TkTest]
        static void DeviceNeedsItsTubeKit()
        {
            string folder = Ctx.Assets("DeviceMod");
            var dev = Device("OldTkHider");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "1.2.1";
            profile.items.Add(dev);
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r = Exp.Build(new ExportOptions { Profile = profile }, dev);
            var w = Issues.Expect(r.Issues, IssueLevel.Warning, "a muzzle device on an older TubeKit", ItemExporter.MuzzleDeviceVersionText("OldTkHider"));
            T.Equal("Set TubeKit Version to " + ItemExporter.MuzzleDeviceVersion, w?.FixLabel, "the fix's button");
        }

        [TkTest]
        static void ImportRoundTrips()
        {
            var dev = Device("RoundTripHider");
            string folder = Ctx.Disk("device_roundtrip");
            var e = ItemExporter.Export(new[] { dev }, folder, new ExportOptions { Source = "TubeKit tests: muzzle devices" });
            T.Need(e != null && e.Ok && e.Folder != null, "the device exports: " + Issues.Text(e?.Issues));
            var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/device_roundtrip");
            T.Need(diffs != null, "RoundTripDiff returned a list");
            T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "differences between the package and the export of its import");
        }
    }
}
