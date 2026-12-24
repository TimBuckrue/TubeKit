// Format 8's own motion of a part in TubeKit for Unity: TubeKit Part's Own Motion exported as firearm.parts[].motion with
// all of the role's positions, the package's version, the warning on a role that takes none, the error on a value out
// of range, the template's motion line from a sheet, and the import's round trip. Made-up items only.
using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class PartMotionTests
    {
        static void WithoutSheets(Action body)
        {
            string was = TemplateSheets.FolderOverride;
            TemplateSheets.FolderOverride = Ctx.Disk("no_sheets");
            try { body(); }
            finally { TemplateSheets.FolderOverride = was; }
        }

        /// <summary>a pistol with a frame, a slide, and a safety lever that turns 22 degrees about its x to safe</summary>
        static GameObject Pistol(string id, out TubeKitPart safety)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "M1911A1";
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("F_" + id, Color.gray), new Vector3(0f, -0.035f, 0.085f), null, new Vector3(0.028f, 0.03f, 0.19f));
            Items.Box(frame, Vector3.zero, Vector3.one);
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var slide = Items.Prim(root, PrimitiveType.Cube, "Slide", Mats.Plain("S_" + id, Color.gray), new Vector3(0f, 0.0082f, 0.092f), null, new Vector3(0.0255f, 0.035f, 0.184f));
            slide.AddComponent<TubeKitPart>().role = PartRole.Slide;
            var lever = Items.Prim(root, PrimitiveType.Cube, "SafetyLever", Mats.Plain("L_" + id, Color.gray), new Vector3(-0.015f, -0.01f, 0.02f), null, Vector3.one * 0.006f);
            safety = lever.AddComponent<TubeKitPart>();
            safety.role = PartRole.Safety;
            safety.pivot = true;
            safety.ownMotion = true;
            safety.motionType = PartMotionType.Rotation;
            safety.motionAxis = PartMotionAxis.X;
            safety.motionAt = new[] { 0f, 22f, 0f, 0f };
            return root;
        }

        [TkTest]
        static void PositionsMatchTheReader()
        {
            foreach (PartRole role in Enum.GetValues(typeof(PartRole)))
            {
                string name = role == PartRole.ObjectName ? null : PackageReader.PartRoles[(int)role];
                var mine = TubeKitPart.MotionPositions(role);
                var reader = name != null ? PackageReader.PositionsOf(name) : null;
                T.Equal(reader == null ? "none" : string.Join(",", reader), mine == null ? "none" : string.Join(",", mine), role + ": the component's positions are the reader's");
                if (mine != null) T.True(mine.Length <= TubeKitPart.MotionSlots, role + ": its positions fit the slots");
            }
        }

        [TkTest]
        static void ExportWritesTheMotion()
        {
            WithoutSheets(() =>
            {
                var gun = Pistol("OwnSafety", out _);
                var it = Exp.One(gun, out var r);
                T.Equal(8, r.Checked.Version, "version 8");
                T.Equal(1, r.Checked.MinReader, "minReader stays: an older TubeKit moves the part as the template's");
                var part = T.Need(it.Firearm.Parts.FirstOrDefault(p => p.Node == "SafetyLever"), "the safety is bound");
                var m = T.Need(part.Motion, "the safety has its motion");
                T.Equal("rotation", m.Type, "type");
                T.Equal("x", m.Axis, "axis");
                T.Equal("0,22", string.Join(",", m.At.Select(v => v.ToString(System.Globalization.CultureInfo.InvariantCulture))), "fire 0 and safe 22, in the role's order");
                T.True(it.Firearm.Parts.Where(p => p.Node != "SafetyLever").All(p => p.Motion == null), "the other parts have none");
                string json = r.Build.ToJson();
                T.True(json.Contains("\"motion\": {") && json.Contains("\"fire\": 0") && json.Contains("\"safe\": 22"), "the text has the motion with both positions");

                var plain = Pistol("NoOwnMotion", out var ps);
                ps.ownMotion = false;
                var p0 = Exp.One(plain, out var r0);
                T.True(p0.Firearm.Parts.All(p => p.Motion == null), "Own Motion off: no motion");
                T.False(r0.Build.ToJson().Contains("\"motion\""), "the text says nothing of motion");
            });
        }

        [TkTest]
        static void RoleWithoutPositionsWritesNone()
        {
            WithoutSheets(() =>
            {
                var gun = Pistol("SlideMotion", out _);
                var sp = Items.Find(gun, "Slide").GetComponent<TubeKitPart>();
                sp.ownMotion = true;
                ExportCache.Bump();
                var v = ItemExporter.Validate(gun);
                Issues.NoErrors(v, "Own Motion on the slide is no error");
                var w = Issues.Expect(v, IssueLevel.Warning, "Own Motion on the slide", "the slide takes no own motion, so Own Motion is not written");
                T.Equal("Turn Own Motion off", w?.FixLabel, "the fix's button");
                var it = Exp.One(gun, out _);
                T.True(it.Firearm.Parts.First(p => p.Node == "Slide").Motion == null, "the slide's motion is not written");
                w?.Fix();
                T.False(sp.ownMotion, "the fix turns Own Motion off");

                var named = Pistol("NamedMotion", out var np);
                np.role = PartRole.ObjectName;
                np.objectName = "M1911A1_ThumbSafety";
                ExportCache.Bump();
                Issues.Expect(ItemExporter.Validate(named), IssueLevel.Warning, "Own Motion on a part bound by name", "a part bound by object name takes no own motion");

                var far = Pistol("FarMotion", out var fp);
                fp.motionType = PartMotionType.Linear;
                fp.motionAt = new[] { 0f, 0.6f };
                ExportCache.Bump();
                Issues.Expect(ItemExporter.Validate(far), IssueLevel.Error, "a move out of range", "Own Motion's Safe must be from -0.5 to 0.5 meters");
            });
        }

        [TkTest]
        static void ImportReadsTheMotionBack()
        {
            WithoutSheets(() =>
            {
                var gun = Pistol("MotionTrip", out _);
                var trig = Items.Prim(gun, PrimitiveType.Cube, "Trigger", Mats.Plain("T_MotionTrip", Color.gray), new Vector3(0f, -0.02f, 0.04f), null, Vector3.one * 0.01f);
                var tp = trig.AddComponent<TubeKitPart>();
                tp.role = PartRole.Trigger;
                tp.ownMotion = true;
                tp.motionType = PartMotionType.Linear;
                tp.motionAxis = PartMotionAxis.Z;
                tp.motionAt = new[] { 0f, -0.0096f, 0f, 0f };
                string pkg = Ctx.Disk("pkg");
                var e = ItemExporter.Export(new[] { gun }, pkg, new ExportOptions { Source = "TubeKit tests" });
                T.Need(e != null && e.Ok, "export: " + Issues.Text(e?.Issues));
                var imp = PackageImporter.Import(pkg, Ctx.AssetDir + "/Imported", new ImportOptions());
                T.Need(imp != null && imp.Ok && imp.Prefabs.Count == 1, "import: " + Issues.Text(imp?.Issues));
                var s = T.Need(Items.Find(imp.Prefabs[0], "SafetyLever")?.GetComponent<TubeKitPart>(), "the imported safety's part");
                T.True(s.ownMotion && s.motionType == PartMotionType.Rotation && s.motionAxis == PartMotionAxis.X, "the safety's motion is read back");
                T.True(Mathf.Approximately(s.MotionAt(0), 0f) && Mathf.Approximately(s.MotionAt(1), 22f), "fire 0 and safe 22");
                var t = T.Need(Items.Find(imp.Prefabs[0], "Trigger")?.GetComponent<TubeKitPart>(), "the imported trigger's part");
                T.True(t.ownMotion && t.motionType == PartMotionType.Linear && t.motionAxis == PartMotionAxis.Z, "the trigger's motion is read back");
                T.True(Mathf.Abs(t.MotionAt(1) + 0.0096f) < 1e-6f, "pulled -0.0096 m");
                T.False(Items.Find(imp.Prefabs[0], "Slide").GetComponent<TubeKitPart>().ownMotion, "the slide has none");
                T.Empty(PackageImporter.RoundTripDiff(pkg, Ctx.AssetDir + "/Again"), "round trip with own motions");
            });
        }

        [TkTest]
        static void TemplateMotionLine()
        {
            TemplateSheet Sheet(string role, params TemplateSheetMotion[] motions) => new TemplateSheet
            {
                Firearm = new TemplateSheetFirearm { Motions = new List<KeyValuePair<string, List<TemplateSheetMotion>>> { new KeyValuePair<string, List<TemplateSheetMotion>>(role, motions.ToList()) } },
            };
            var safety = new TemplateSheetMotion { Path = "Safety", Type = "rotation", End = new[] { 11f, 0f, 0f }, Positions = new List<string> { "safe", "fire" } };
            T.Equal("Template: turns 11° about X from safe to fire.", TubeKitPartEditor.TemplateMotionLine(Sheet("safety", safety), PartRole.Safety), "a turn");
            var trigger = new TemplateSheetMotion { Path = "Trigger", Type = "linear", End = new[] { 0f, 0f, -0.0025f } };
            T.Equal("Template: moves -2.5 mm along its parent's Z.", TubeKitPartEditor.TemplateMotionLine(Sheet("trigger", trigger), PartRole.Trigger), "a slide, no positions named");
            T.Equal("Template: the part does not move.", TubeKitPartEditor.TemplateMotionLine(Sheet("hammer"), PartRole.Hammer), "no motions");
            T.True(TubeKitPartEditor.TemplateMotionLine(new TemplateSheet { Firearm = new TemplateSheetFirearm() }, PartRole.Safety) == null, "a sheet older than motions: no line");
        }
    }
}
