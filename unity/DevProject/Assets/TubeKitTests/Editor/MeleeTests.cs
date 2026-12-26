// Format 10's melee weapons in TubeKit for Unity: the Knife starter exported as it comes (a melee weapon on KitchenKnife
// with its blade on the template's blade, no value set), a TubeKit Blade's values and its colliders, the checks of a
// blade (on a prop, twice the same, without colliders while the item takes its nodes'), the grip, the TubeKit Version
// warning, and the import's round trip. Made-up items only.
using System;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class MeleeTests
    {
        static GameObject Knife(string id)
        {
            string folder = Ctx.Assets("Melee_" + id);
            var asset = Starters.Make(StarterKind.Knife, folder + "/" + id + ".prefab", id, id, null, false, out string why);
            return T.Need(asset, "the Knife starter made " + id + ": " + why);
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        [TkTest]
        static void KnifeStarterExportsAsItComes()
        {
            var knife = Knife("StarterKnife");
            var it = Exp.One(knife, out var r);
            T.Equal(PackageReader.MeleeKind, it.Kind, "a melee weapon");
            T.Equal(PackageReader.MeleeVersion, r.Checked.Version, "version 10");
            T.Equal(1, r.Checked.MinReader, "minReader stays 1: an older TubeKit skips the item");
            T.Equal(Starters.KnifeTemplate, it.Melee.Template, "on the kitchen knife");
            T.True(it.Melee.BluntDamage == null && it.Melee.Grip == null && it.Melee.Colliders == null, "every value the template's");
            T.Equal(1, it.Melee.Blades.Count, "one blade");
            var b = it.Melee.Blades[0];
            T.Equal("0 Blade Blade", b.Index + " " + b.Node + " " + b.Colliders, "blade 0 on the node Blade, cutting with its shape's collider");
            T.True(b.Length == null && b.Width == null && b.Sharpness == null, "the blade's numbers the template's");
            T.Empty(Check(knife).Where(i => i.Level != IssueLevel.Info).Select(i => i.ToString()), "the starter has no error or warning");
        }

        [TkTest]
        static void BladeValuesAndGrip()
        {
            var src = Knife("LongKnife");
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(src));
            try
            {
                var tb = root.GetComponentInChildren<TubeKitBlade>();
                tb.length = new OptionalFloat(0.25f);
                tb.sharpness = new OptionalFloat(1.5f);
                root.GetComponent<TubeKitMelee>().bluntDamage = new OptionalFloat(0.5f);
                var grip = new GameObject("Grip");
                grip.transform.SetParent(root.transform, false);
                grip.AddComponent<TubeKitPoint>().role = PointRole.MainGrip;
                PrefabUtility.SaveAsPrefabAsset(root, AssetDatabase.GetAssetPath(src));
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var it = Exp.One(src);
            T.Equal("0.25 1.5", it.Melee.Blades[0].Length + " " + it.Melee.Blades[0].Sharpness, "the blade's length and sharpness");
            T.Equal(0.5f, it.Melee.BluntDamage ?? -1f, "the blunt damage");
            T.Equal("Grip", it.Melee.Grip, "the grip");
        }

        [TkTest]
        static void BladeChecks()
        {
            // a blade on a prop
            var prop = Items.Root("BladeProp");
            var shape = Items.Prim(prop, PrimitiveType.Cube, "Shape", Mats.Plain("BP", Color.gray), Vector3.zero, null, new Vector3(0.05f, 0.05f, 0.2f));
            shape.AddComponent<TubeKitBlade>();
            Issues.Expect(Check(prop), IssueLevel.Error, "a blade on a prop", "TubeKit Blade, which is only for a melee weapon");

            var src = Knife("BadKnife");
            var root = PrefabUtility.LoadPrefabContents(AssetDatabase.GetAssetPath(src));
            try
            {
                var tb = root.GetComponentInChildren<TubeKitBlade>();
                tb.collidersFromThisNode = false;
                var second = new GameObject("Second");
                second.transform.SetParent(root.transform, false);
                second.AddComponent<TubeKitBlade>();
                var issues = Check(root);
                var w = Issues.Expect(issues, IssueLevel.Error, "a blade without its colliders", "needs Colliders From This Node");
                T.Equal("Turn on Colliders From This Node", w?.FixLabel, "the fix's button");
                Issues.Expect(issues, IssueLevel.Error, "two blades of one index", "are both the template's blade 0");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        [TkTest]
        static void MeleeNeedsItsTubeKit()
        {
            string folder = Ctx.Assets("MeleeMod");
            var knife = Knife("OldTkKnife");
            var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
            profile.tubeKitVersion = "1.2.1";
            profile.items.Add(knife);
            AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
            AssetDatabase.SaveAssets();
            var r = Exp.Build(new ExportOptions { Profile = profile }, knife);
            var w = Issues.Expect(r.Issues, IssueLevel.Warning, "a melee weapon on an older TubeKit", ItemExporter.MeleeVersionText("OldTkKnife"));
            T.Equal("Set TubeKit Version to " + ItemExporter.MeleeVersion, w?.FixLabel, "the fix's button");
        }

        [TkTest]
        static void ImportRoundTrips()
        {
            var knife = Knife("RoundTripKnife");
            string folder = Ctx.Disk("melee_roundtrip");
            var e = ItemExporter.Export(new[] { knife }, folder, new ExportOptions { Source = "TubeKit tests: melee" });
            T.Need(e != null && e.Ok && e.Folder != null, "the knife exports: " + Issues.Text(e?.Issues));
            var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/melee_roundtrip");
            T.Need(diffs != null, "RoundTripDiff returned a list");
            T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "differences between the package and the export of its import");
        }
    }
}
