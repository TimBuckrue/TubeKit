// Format 8's hands in TubeKit for Unity: TubeKit Firearm's Hands exported as firearm.hands, the package's version, the
// inspector's rows and the template's own from the sample sheets (tests\sheets\vectors), the check of a control the
// template does not have with its fix, the TubeKit Version warnings (the hands, and the Carrier Release with the parts
// Action Lock and Pump), and the import's round trip. Made-up items only.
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
    internal static class ControlHandsTests
    {
        static string SampleSheets => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "sheets", "vectors"));

        static void WithSheets(string folder, Action body)
        {
            string was = TemplateSheets.FolderOverride;
            TemplateSheets.FolderOverride = folder;
            try { body(); }
            finally { TemplateSheets.FolderOverride = was; }
        }

        /// <summary>a pistol on the sample sheet's pistol, with a frame and a slide</summary>
        static GameObject Pistol(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("F_" + id, Color.gray), new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("S_" + id, Color.gray), new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            return root;
        }

        static IssueList Check(GameObject root)
        {
            ExportCache.Bump();
            return ItemExporter.Validate(root);
        }

        static string Text(Dictionary<string, string> hands) =>
            hands == null ? "none" : string.Join(",", PackageReader.HandControls.Where(hands.ContainsKey).Select(c => c + "=" + hands[c]));

        [TkTest]
        static void ExportWritesTheHands()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var one = Pistol("HandsRight");
                var h = one.GetComponent<TubeKitFirearm>().hands;
                h.magazineRelease = ControlHand.Right;
                h.slideLock = ControlHand.None;
                h.safety = ControlHand.Both;
                var it = Exp.One(one, out var r);
                T.Equal(8, r.Checked.Version, "version 8");
                T.Equal(1, r.Checked.MinReader, "minReader stays: an older TubeKit builds the gun with its template's hands");
                T.Equal("magazineRelease=right,slideLock=none,safety=both", Text(it.Firearm.Hands), "the three set controls, As the template left out");
                T.True(r.Build.ToJson().Contains("\"hands\": {"), "the text has the hands");

                var plain = Pistol("HandsPlain");
                var p = Exp.One(plain, out var rp);
                T.True(p.Firearm.Hands == null, "every control As the template: no hands: " + Text(p.Firearm.Hands));
                T.True(rp.Checked.Version < 8, "a gun without format 8's fields keeps the lowest version: " + rp.Checked.Version);
                T.False(rp.Build.ToJson().Contains("\"hands\""), "the text says nothing of hands");
            });
        }

        [TkTest]
        static void InspectorShowsTheTemplatesControls()
        {
            WithSheets(SampleSheets, () =>
            {
                var sheet = T.Need(TemplateSheets.Get("SamplePistol", "firearm"), "the sample pistol's sheet");
                var tpl = T.Need(ControlHandsGui.TemplateHands(sheet), "the sheet's hands");
                T.Equal("right", tpl["safety"], "the sheet's safety");
                var gun = Pistol("HandsRows").GetComponent<TubeKitFirearm>();
                T.Equal("magazineRelease,slideRelease,slideLock,safety", string.Join(",", ControlHandsGui.Rows(gun, sheet)), "a row for each control of the template");
                gun.hands.hammer = ControlHand.Left;
                T.Equal("magazineRelease,slideRelease,slideLock,safety,hammer", string.Join(",", ControlHandsGui.Rows(gun, sheet)), "and one for a set control it lacks");
                T.Equal("right hand only", ControlHandsGui.Words(tpl["safety"]), "the words As the template shows");
            });
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var gun = Pistol("HandsNoSheet").GetComponent<TubeKitFirearm>();
                T.Equal(string.Join(",", PackageReader.HandControls), string.Join(",", ControlHandsGui.Rows(gun, null)), "no sheet: every control has a row");
            });
        }

        [TkTest]
        static void SheetCheckFindsAControlTheTemplateLacks()
        {
            WithSheets(SampleSheets, () =>
            {
                var lacks = Pistol("HandsLacks");
                var g = lacks.GetComponent<TubeKitFirearm>();
                g.hands.hammer = ControlHand.Left;
                g.hands.safety = ControlHand.Left;
                var issues = Check(lacks);
                var w = Issues.Expect(issues, IssueLevel.Warning, "a control the template does not have", "The template SamplePistol has no hammer, so Hands: Hammer is not used. Set it to As the template.");
                T.False(issues.Any(i => i.Message.Contains("has no safety")), "the safety the template has: no warning: " + Issues.Text(issues));
                T.Equal("Set Hammer to As the template", w?.FixLabel, "the fix's button");
                w?.Fix();
                T.Equal(ControlHand.Template, g.hands.hammer, "the fix sets it to As the template");
                T.Equal(ControlHand.Left, g.hands.safety, "and leaves the others");
                T.False(Check(lacks).Any(i => i.Message.Contains("Hands:")), "after the fix: no warning: " + Issues.Text(Check(lacks)));
            });
        }

        [TkTest]
        static void HandsNeedTheirTubeKit()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                string folder = Ctx.Assets("HandsMod");
                var src = Pistol("OldTkHands");
                src.GetComponent<TubeKitFirearm>().hands.magazineRelease = ControlHand.Right;
                var gun = Items.SavePrefab(src, folder);
                var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                profile.tubeKitVersion = "1.1.0";
                profile.items.Add(gun);
                AssetDatabase.CreateAsset(profile, folder + "/Profile.asset");
                AssetDatabase.SaveAssets();
                var r = Exp.Build(new ExportOptions { Profile = profile }, gun);
                var w = Issues.Expect(r.Issues, IssueLevel.Warning, "an older TubeKit than hands need", "says which hand works its controls, which needs TubeKit " + ItemExporter.HandsVersion);
                T.Equal("Set TubeKit Version to " + ItemExporter.HandsVersion, w?.FixLabel, "the fix's button");
                w?.Fix();
                T.Equal(ItemExporter.HandsVersion, profile.tubeKitVersion, "the fix sets the version");
            });
        }

        [TkTest]
        static void LockAndPumpNeedTheirTubeKit()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                string folder = Ctx.Assets("LockPumpMod");
                // the carrier release's hand, and a part bound as the pump: each asks for the TubeKit that knows it
                var carrier = Pistol("OldTkCarrier");
                carrier.GetComponent<TubeKitFirearm>().hands.carrierRelease = ControlHand.Left;
                var pump = Pistol("OldTkPump");
                var fore = Items.Prim(pump, PrimitiveType.Cube, "Fore", Mats.Plain("P_OldTkPump", Color.gray), new Vector3(0f, -0.02f, 0.2f), null, new Vector3(0.03f, 0.03f, 0.1f));
                fore.AddComponent<TubeKitPart>().role = PartRole.Pump;
                foreach (var (src, what) in new[] { (carrier, "the carrier release's hand"), (pump, "a Pump part") })
                {
                    var gun = Items.SavePrefab(src, folder);
                    var profile = ScriptableObject.CreateInstance<TubeKitModProfile>();
                    profile.tubeKitVersion = "1.2.1";
                    profile.items.Add(gun);
                    AssetDatabase.CreateAsset(profile, folder + "/Profile_" + src.name + ".asset");
                    AssetDatabase.SaveAssets();
                    var r = Exp.Build(new ExportOptions { Profile = profile }, gun);
                    var w = Issues.Expect(r.Issues, IssueLevel.Warning, what + " on an older TubeKit", ItemExporter.LockAndPumpText(src.name));
                    T.Equal("Set TubeKit Version to " + ItemExporter.LockAndPumpVersion, w?.FixLabel, what + ": the fix's button");
                    w?.Fix();
                    T.Equal(ItemExporter.LockAndPumpVersion, profile.tubeKitVersion, what + ": the fix sets the version");
                }
                T.Equal("Carrier Release", ControlHandsGui.Label("carrierRelease"), "the inspector's row");
            });
        }

        [TkTest]
        static void ImportRoundTrips()
        {
            WithSheets(Ctx.Disk("no_sheets"), () =>
            {
                var a = Pistol("HandsRtLeft");
                var ha = a.GetComponent<TubeKitFirearm>().hands;
                ha.magazineRelease = ControlHand.Left;
                ha.slideRelease = ControlHand.Right;
                ha.selector = ControlHand.None;
                ha.cylinderRelease = ControlHand.Both;
                ha.carrierRelease = ControlHand.None;
                ha.actionLock = ControlHand.Right;
                var lever = Items.Prim(a, PrimitiveType.Cube, "Lever", Mats.Plain("L_HandsRtLeft", Color.gray), new Vector3(0.015f, -0.03f, 0.05f), null, new Vector3(0.004f, 0.01f, 0.02f));
                lever.AddComponent<TubeKitPart>().role = PartRole.ActionLock;
                var b = Pistol("HandsRtNone");
                string folder = Ctx.Disk("hands_roundtrip");
                var e = ItemExporter.Export(new[] { a, b }, folder, new ExportOptions { Source = "TubeKit tests: hands" });
                T.Need(e != null && e.Ok && e.Folder != null, "the guns export: " + Issues.Text(e?.Issues));
                var diffs = PackageImporter.RoundTripDiff(folder, Ctx.AssetDir + "/hands_roundtrip");
                T.Need(diffs != null, "RoundTripDiff returned a list");
                T.Empty(diffs.Where(d => !d.StartsWith("producer", StringComparison.Ordinal)), "differences between the package and the export of its import");
            });
        }
    }
}
