// Template's Points and Parts on TubeKit Firearm (TemplatePointList.cs): on the sample pistol's sheet (tests\sheets\vectors),
// the rows give every point and every role's object where TemplatePlaces puts them for the gun, turns from -180 to 180,
// Copy's text, Add Point making the point exactly there in one undo step and only once, and a TubeKit Point's line with
// the template's turn. Made-up numbers, nothing of the game.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class TemplatePointListTests
    {
        static void WithSamples(System.Action body)
        {
            string was = TemplateSheets.FolderOverride;
            TemplateSheets.FolderOverride = Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "sheets", "vectors"));
            try { body(); }
            finally { TemplateSheets.FolderOverride = was; }
        }

        static TubeKitFirearm Pistol(string id)
        {
            var root = Items.Root(id);
            var gun = root.AddComponent<TubeKitFirearm>();
            gun.template = "SamplePistol";
            return gun;
        }

        static TemplatePointList.Row Row(List<TemplatePointList.Row> rows, string label) => rows.FirstOrDefault(r => r.Label == label);

        [TkTest]
        static void RowsAreWhereTheRunTimePutsThem()
        {
            WithSamples(() =>
            {
                var sheet = TemplateSheets.Get("SamplePistol", "firearm");
                T.Need(sheet != null, "the sample pistol's sheet");
                var gun = Pistol("ListPistol");
                var rows = TemplatePointList.Rows(gun, sheet);
                foreach (var key in new[] { "muzzle", "action", "mainGrip", "rail:_TopRail", "well" })
                    T.True(Row(rows, key) != null, "a row for the point " + key);
                var well = Row(rows, "well");
                T.True((well.Pos - new Vector3(0f, -0.03f, -0.035f)).magnitude < 1e-6f, "the well's place");
                T.Equal("0, -0.03, -0.035  -15, 0, 0", TemplatePointList.Text(well.Pos, well.Rot), "Copy's text, the turn from -180 to 180");
                var slide = Row(rows, "slide (Slide)");
                T.True(slide != null && slide.Point == null, "a part's row by its role, with its object's name");

                // an Action point moves what the action moves: the rows follow, as TemplatePlaces says
                var act = new GameObject("Action");
                act.transform.SetParent(gun.transform, false);
                act.transform.localPosition = new Vector3(0f, 0.031f, -0.02f);
                act.AddComponent<TubeKitPoint>().role = PointRole.Action;
                var moved = TemplatePlaces.Move(sheet, TemplatePlaces.ItemPoints(gun), TemplatePlaces.Pivots(gun, sheet));
                var after = TemplatePointList.Rows(gun, sheet);
                T.True((Row(after, "muzzle").Pos - moved.Points["muzzle"].Pos).magnitude < 1e-7f, "the muzzle's row where the run time puts it");
                T.True((Row(after, "muzzle").Pos - Row(rows, "muzzle").Pos - new Vector3(0f, 0.003f, 0.005f)).magnitude < 1e-6f, "moved with the action");
            });
        }

        [TkTest]
        static void AddPointLandsExactlyOnce()
        {
            WithSamples(() =>
            {
                var sheet = TemplateSheets.Get("SamplePistol", "firearm");
                var gun = Pistol("AddPointPistol");
                var well = Row(TemplatePointList.Rows(gun, sheet), "well");
                T.False(TemplatePointList.Has(gun, "well"), "no Well point yet");
                Undo.IncrementCurrentGroup();
                var made = TemplatePointList.AddPoint(gun, well);
                T.Need(made != null, "Add Point makes the point");
                var p = made.GetComponent<TubeKitPoint>();
                T.Equal(PointRole.Well, p.role, "of the row's role");
                T.True((made.transform.localPosition - well.Pos).magnitude < 1e-6f && Quaternion.Angle(made.transform.localRotation, well.Rot) < 0.01f, "exactly at the row's place and turn");
                T.True(TemplatePointList.Has(gun, "well"), "the gun has it now");
                T.True(TemplatePointList.AddPoint(gun, well) == null, "a second Add Point makes nothing");
                var rail = Row(TemplatePointList.Rows(gun, sheet), "rail:_TopRail");
                var r = TemplatePointList.AddPoint(gun, rail);
                T.True(r != null && r.GetComponent<TubeKitPoint>().role == PointRole.Rail && r.GetComponent<TubeKitPoint>().railName == "_TopRail", "a rail's point names its rail");
                Undo.PerformUndo();
                T.True(r == null && gun.GetComponentsInChildren<TubeKitPoint>(true).All(x => x.role != PointRole.Rail), "one undo takes the rail's point back");
                var part = Row(TemplatePointList.Rows(gun, sheet), "slide (Slide)");
                T.True(TemplatePointList.AddPoint(gun, part) == null, "a part's row adds no point");
            });
        }

        static bool Inside(Rect r, float width) => r.width > 0f && r.xMin >= -0.01f && r.xMax <= width + 0.01f;

        static bool Apart(Rect a, Rect b) => a.width <= 0f || b.width <= 0f || !a.Overlaps(b);

        [TkTest]
        static void NoNameOrNumberIsCut()
        {
            // the G17's longest names: parts with their objects, and the longest point names
            var rows = new[]
            {
                new[] { "magazineCatch", "(G17Gen3_MagazineCatch)" }, new[] { "recoilSpring", "(G17Gen3_RecoilSpring)" },
                new[] { "safety", "(G17Gen3_TriggerSafety)" }, new[] { "slideStop", "(G17Gen3_SlideCatch)" },
                new[] { "rail:_MuzzleMount", null }, new[] { "mainGrip", null },
            };
            System.Func<string, float> measure = t => ShapeRowLayout.Estimate(t) + 4f;
            TemplatePointList.FieldWidths(measure, out float pos, out float rot, out float label);
            T.True(pos >= measure(TemplatePointList.PosText(new Vector3(-0.1234f, -0.0586f, -0.0805f))), "the place field holds a long place");
            T.True(rot >= measure(TemplatePointList.RotText(Quaternion.Euler(-179.123f, -0.5f, 179.456f))), "the turn field holds a long turn");
            const float line = 18f;
            foreach (float width in new[] { 300f, 380f, 500f, 600f })
            {
                var heading = TemplatePointList.Heading(width, pos, rot, line);
                if (heading != null)
                    T.True(Inside(heading[0], width) && Inside(heading[1], width) && heading[0].width >= measure(TemplatePointList.PosHeading) && heading[1].width >= measure(TemplatePointList.RotHeading),
                           width + " px: the heading's labels fit over their columns");
                foreach (var n in rows)
                {
                    string what = width + " px, " + n[0];
                    float hw = measure(n[0]), ow = n[1] != null ? measure(n[1]) : 0f;
                    var r = TemplatePointList.Rects(width, hw, ow, pos, rot, label, line);
                    T.True(r.Head.width >= hw - 0.01f && Inside(r.Head, width), what + ": the name is whole");
                    if (n[1] != null) T.True(r.Of.width >= ow - 0.01f && Inside(r.Of, width), what + ": the object's name is whole");
                    T.True(Inside(r.Copy, width) && Inside(r.Add, width), what + ": Copy and Add Point are in view");
                    T.True(Inside(r.Pos, width) && r.Pos.width >= pos - 0.01f, what + ": the place shows every digit");
                    T.True(Inside(r.Rot, width) && r.Rot.width >= rot - 0.01f, what + ": the turn shows every digit");
                    var all = new[] { r.Head, r.Of, r.Copy, r.Add, r.Pos, r.Rot, r.PosLabel, r.RotLabel };
                    for (int i = 0; i < all.Length; i++)
                        for (int j = i + 1; j < all.Length; j++)
                            T.True(Apart(all[i], all[j]), what + ": rects " + i + " and " + j + " do not overlap");
                    if (!r.OneLine) T.True(r.PosLabel.width >= measure(TemplatePointList.PosHeading) - 0.01f && Inside(r.PosLabel, width), what + ": each number has its label");
                    T.True(r.Height >= r.Rot.yMax && r.Height >= r.Of.yMax, what + ": the row is as tall as its parts");
                }
            }
            T.True(TemplatePointList.Heading(300f, pos, rot, line) == null, "at 300 px the numbers take a line each, with their labels");
            T.True(TemplatePointList.Heading(600f, pos, rot, line) != null, "at 600 px they share a line under the heading");
        }

        [TkTest]
        static void PointLineGivesTheTurn()
        {
            var at = new Vector3(0f, -0.03f, -0.035f);
            var rot = Quaternion.Euler(-15f, 0f, 0f);
            T.Equal("The template's is at 0, -0.03, -0.035, turned -15, 0, 0, where this one is.", TemplatePointList.PointLine(at, rot, at, rot), "the same place");
            T.Equal("The template's is at 0, -0.03, -0.035, turned -15, 0, 0, 10 mm and 5 degrees from here.",
                    TemplatePointList.PointLine(at, rot, at + new Vector3(0f, 0.01f, 0f), Quaternion.Euler(-10f, 0f, 0f)), "10 mm and 5 degrees off");
        }
    }
}
