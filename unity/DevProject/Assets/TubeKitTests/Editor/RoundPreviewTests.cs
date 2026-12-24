// Preview Rounds on TubeKit Magazine (RoundPreview.cs): the Unity copy of the run time's stack rule gives the numbers
// pinned in tests\stack\vectors, the preview places rounds as that rule does on what the export writes for the same
// magazine (straight, curved, a step per round, top steps, fewer rounds than the capacity), the template's follower and
// dummy rounds go where the rule puts them, and the switch and the count are saved in no prefab and change no export.
// On the sample sheets (tests\sheets\vectors): made-up numbers, nothing of the game.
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
    internal static class RoundPreviewTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        /// <summary>Runs body with the sample sheets and the preview's switch and count as given, and puts all three back.</summary>
        static void WithSamples(bool on, int loaded, Action body)
        {
            string was = TemplateSheets.FolderOverride;
            bool wasOn = RoundPreview.On;
            int wasLoaded = RoundPreview.Loaded;
            TemplateSheets.FolderOverride = Repo("tests", "sheets", "vectors");
            RoundPreview.On = on;
            RoundPreview.Loaded = loaded;
            try { body(); }
            finally
            {
                TemplateSheets.FolderOverride = was;
                RoundPreview.On = wasOn;
                RoundPreview.Loaded = wasLoaded;
            }
        }

        static GameObject Magazine(string id)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitMagazine>().template = "SampleMagazine";
            Items.Prim(root, PrimitiveType.Cube, "Body", Mats.Plain("B_" + id, Color.gray), new Vector3(0f, -0.031f, 0.001f), null, new Vector3(0.024f, 0.124f, 0.034f));
            return root;
        }

        static TemplateSheet Sheet() => T.Need(TemplateSheets.Get("SampleMagazine", "magazine"), "the sample magazine's sheet");

        /// <summary>Every place of a and b alike, within tol.</summary>
        static void Same(StackPlaces want, StackPlaces got, float tol, string what)
        {
            T.Need(want != null && got != null, what + ": both place rounds");
            T.Equal(want.RoundPos.Length, got.RoundPos.Length, what + ": rounds drawn");
            T.Equal(want.DummyPos.Length, got.DummyPos.Length, what + ": dummy rounds");
            for (int k = 0; k < Math.Min(want.RoundPos.Length, got.RoundPos.Length); k++)
            {
                T.Near(want.RoundPos[k], got.RoundPos[k], tol, what + ": round " + (k + 1) + "'s place");
                T.Near(want.RoundRot[k], got.RoundRot[k], tol, what + ": round " + (k + 1) + "'s turn");
            }
            for (int k = 0; k < Math.Min(want.DummyPos.Length, got.DummyPos.Length); k++)
                T.Near(want.DummyPos[k], got.DummyPos[k], tol, what + ": dummy round " + (k + 1));
            T.Equal(want.FollowerPos == null, got.FollowerPos == null, what + ": the follower moves in both or neither");
            if (want.FollowerPos != null && got.FollowerPos != null)
            {
                T.Near(want.FollowerPos, got.FollowerPos, tol, what + ": the follower's place");
                T.Near(want.FollowerRot, got.FollowerRot, tol, what + ": the follower's turn");
            }
        }

        // ------------------------------------------------------------------------------------------ the rule's copy
        static float[] F(JValue o, string k)
        {
            var v = o.Get(k);
            return v == null || v.Kind == JKind.Null ? null : v.Items.Select(x => (float)x.Number).ToArray();
        }

        static float N(JValue o, string k) => (float)o.Get(k).Number;
        static int I(JValue o, string k) => (int)o.Get(k).Number;
        static bool B(JValue o, string k) => o.Get(k).Bool;
        static float? NOpt(JValue o, string k) => o.Get(k) == null || o.Get(k).Kind == JKind.Null ? (float?)null : N(o, k);

        [TkTest]
        static void TheUnityCopyGivesTheVectors()
        {
            string file = Repo("tests", "stack", "vectors", "stack.json");
            T.Need(File.Exists(file), "the vectors at " + file);
            var cases = PackageJson.Parse(File.ReadAllText(file)).Get("cases").Items;
            T.True(cases.Count >= 10, "the vectors have their cases: " + cases.Count);
            foreach (var c in cases)
            {
                string name = c.Get("name").String;
                var o = c.Get("column");
                var column = new StackColumn
                {
                    Arrangement = I(o, "arrangement"), Capacity = I(o, "capacity"), VisibleRounds = I(o, "visibleRounds"), Spacing = N(o, "spacing"),
                    TopPos = F(o, "topPos"), TopRot = F(o, "topRot"), PerRoundPos = F(o, "perRoundPos"), PerRoundRot = F(o, "perRoundRot"),
                    Axis = F(o, "axis"), CurveAxis = F(o, "curveAxis"), Curvature = N(o, "curvature"), Straight = N(o, "straight"), RoundLength = B(o, "roundLength"),
                    DoubleAngle = N(o, "doubleAngle"), StartSide = B(o, "startSide"), StraightRounds = I(o, "straightRounds"), BlendRounds = I(o, "blendRounds"),
                    FollowerMoves = B(o, "followerMoves"), FollowerRestPos = F(o, "followerRestPos"), FollowerRestRot = F(o, "followerRestRot"),
                    FollowerParentPos = F(o, "followerParentPos"), FollowerParentRot = F(o, "followerParentRot"), FollowerOffset = N(o, "followerOffset"),
                    FollowerPosePos = F(o, "followerPosePos"), FollowerPoseRot = F(o, "followerPoseRot"), FollowerByLastRound = B(o, "followerByLastRound"),
                    Dummies = I(o, "dummies"), DummyStart = I(o, "dummyStart"), TopSteps = F(o, "topSteps"),
                };
                var p = c.Get("package");
                var m = new PkgMagazine();
                if (p.Get("capacity").Kind != JKind.Null) m.Capacity = I(p, "capacity");
                if (p.Get("visibleRounds").Kind != JKind.Null) m.VisibleRounds = I(p, "visibleRounds");
                var s = p.Get("stack");
                if (s.Kind != JKind.Null)
                    m.Stack = new PkgStack
                    {
                        Spacing = NOpt(s, "spacing"), Straight = NOpt(s, "straight"), CurveRadius = NOpt(s, "curveRadius"),
                        Straighten = s.Get("straighten") != null && s.Get("straighten").Bool,
                        PerRoundPos = F(s, "perRoundPos"), PerRoundRot = F(s, "perRoundRot"), TopPos = F(s, "topPos"), TopRot = F(s, "topRot"), TopSteps = F(s, "topSteps"),
                        TopAnyFit = s.Get("topAnyFit") != null && s.Get("topAnyFit").Bool, Lean = NOpt(s, "lean"),
                    };
                var applied = MagazineStack.Apply(column, m, B(c, "ownFit"), out bool ignored, out string stepsNo);
                T.Equal(B(c, "topIgnored"), ignored, name + ": a top round ignored");
                var wantNo = c.Get("stepsNo");
                T.Equal(wantNo.Kind == JKind.Null ? null : wantNo.String, stepsNo, name + ": why top steps are left out");
                var a = c.Get("applied");
                T.Near(N(a, "straight"), applied.Straight, 1e-5f, name + ": the straight length");
                T.Near(N(a, "curvature"), applied.Curvature, 1e-4f, name + ": the curvature");
                T.Equal(I(a, "visibleRounds"), applied.VisibleRounds, name + ": rounds drawn");
                T.Near(F(a, "topPos"), applied.TopPos, 1e-5f, name + ": the top round");
                T.Near(F(a, "axis"), applied.Axis, 1e-5f, name + ": the stack's direction");
                foreach (var at in c.Get("places").Items)
                {
                    int n = I(at, "loaded");
                    var got = MagazineStack.Places(applied, n);
                    var w = at.Get("at");
                    if (w.Kind == JKind.Null) { T.True(got == null, name + " with " + n + ": nothing placed"); continue; }
                    T.Need(got != null, name + " with " + n + ": placed");
                    var rounds = w.Get("rounds").Items;
                    T.Equal(rounds.Count, got.RoundPos.Length, name + " with " + n + ": rounds drawn");
                    for (int k = 0; k < Math.Min(rounds.Count, got.RoundPos.Length); k++)
                    {
                        T.Near(rounds[k].Items[0].Items.Select(x => (float)x.Number).ToArray(), got.RoundPos[k], 1e-5f, name + " with " + n + ": round " + (k + 1));
                        T.Near(rounds[k].Items[1].Items.Select(x => (float)x.Number).ToArray(), got.RoundRot[k], 1e-4f, name + " with " + n + ": round " + (k + 1) + "'s turn");
                    }
                    var f = w.Get("follower");
                    T.Equal(f.Kind == JKind.Null, got.FollowerPos == null, name + " with " + n + ": the follower moves");
                    if (f.Kind != JKind.Null && got.FollowerPos != null)
                        T.Near(f.Items[0].Items.Select(x => (float)x.Number).ToArray(), got.FollowerPos, 1e-5f, name + " with " + n + ": the follower");
                }
            }
        }

        // ------------------------------------------------------------------------------------------ the preview against the export
        /// <summary>The magazine's places as the run time's rule makes them from what the export writes for it.</summary>
        static StackPlaces FromExport(GameObject root, TemplateSheet sheet, bool ownFit, int loaded)
        {
            var it = Exp.One(root);
            T.Need(it.Magazine != null, root.name + ": the export writes a magazine");
            var template = T.Need(RoundPreview.ColumnOf(sheet, out string why), "the sample sheet's stack numbers (" + why + ")");
            return MagazineStack.Places(MagazineStack.Apply(template, it.Magazine, ownFit, out _, out _), loaded);
        }

        static void PreviewIsExport(GameObject root, int[] counts, string what)
        {
            var sheet = Sheet();
            var m = root.GetComponent<TubeKitMagazine>();
            foreach (int n in counts)
            {
                var plan = RoundPreview.Plan(m, sheet, n);
                T.Need(plan.Why == null, what + ": the preview draws (" + plan.Why + ")");
                T.Equal(n, plan.Loaded, what + ": the rounds loaded");
                Same(FromExport(root, sheet, false, n), plan.Places, 1e-6f, what + " with " + n + " rounds");
            }
        }

        [TkTest]
        static void PreviewPlacesRoundsAsTheRunTimeRule()
        {
            WithSamples(true, -1, () =>
            {
                var sheet = Sheet();
                // the template's stack, full and partly loaded
                var plain = Magazine("PreviewPlain");
                PreviewIsExport(plain, new[] { 17, 5, 1, 0 }, "the template's stack");
                var full = RoundPreview.Plan(plain.GetComponent<TubeKitMagazine>(), sheet);
                T.Equal(17, full.Loaded, "with no count kept, the preview loads the capacity");
                T.Equal(17, full.Places.RoundPos.Length, "and draws every round of a template that draws all it holds");
                T.Near(sheet.Magazine.TopRound.Pos, full.Places.RoundPos[0], 1e-6f, "the top round sits at the template's top round");
                T.True(full.Places.FollowerPos != null, "the sample's follower moves by the stack");

                // more rounds, fewer drawn
                var more = Magazine("PreviewMore");
                var mm = more.GetComponent<TubeKitMagazine>();
                mm.capacity = new OptionalInt(20);
                mm.visibleRounds = new OptionalInt(3);
                PreviewIsExport(more, new[] { 20, 2 }, "a capacity of 20 with 3 drawn");
                T.Equal(3, RoundPreview.Plan(mm, sheet, 20).Places.RoundPos.Length, "3 rounds drawn of 20");

                // a stack of its own: spacing, a curve, a step and a turn per round
                var curved = Magazine("PreviewCurved");
                var mc = curved.GetComponent<TubeKitMagazine>();
                mc.ownStack = true;
                mc.stack.spacing = new OptionalFloat(0.011f);
                mc.stack.straight = new OptionalFloat(0.02f);
                mc.stack.curve = StackCurve.Radius;
                mc.stack.curveRadius = 0.3f;
                mc.stack.perRoundPosition = new OptionalVector3(new Vector3(0f, 0f, 0.0004f));
                mc.stack.perRoundRotation = new OptionalRotation(Quaternion.Euler(1.5f, 0f, 0f));
                PreviewIsExport(curved, new[] { 17, 9 }, "a curved stack of its own with a step and a turn per round");

                // top steps on the straight template
                var steps = Magazine("PreviewSteps");
                var ms = steps.GetComponent<TubeKitMagazine>();
                ms.ownStack = true;
                ms.stack.topSteps = new List<float> { 0.002f, 0.002f, 0.004f };
                PreviewIsExport(steps, new[] { 17, 4 }, "top steps");
                var withSteps = RoundPreview.Plan(ms, sheet, 17).Places;
                var without = RoundPreview.Plan(plain.GetComponent<TubeKitMagazine>(), sheet, 17).Places;
                T.Near(without.RoundPos[0], withSteps.RoundPos[0], 1e-7f, "top steps leave the top round where it was");
                T.True(Vector3.Distance(SheetMath.V(withSteps.RoundPos[1]), SheetMath.V(without.RoundPos[1])) > 1e-4f, "top steps move the round under the top one");

                // a top round of its own on the template's fit: used, as the game does from format 9
                var topped = Magazine("PreviewTopTemplateFit");
                var mt = topped.GetComponent<TubeKitMagazine>();
                mt.ownStack = true;
                mt.stack.topPosition = new OptionalVector3(new Vector3(0f, 0.05f, 0f));
                var onTemplateFit = RoundPreview.Plan(mt, sheet, 17).Places;
                T.Near(new[] { 0f, 0.05f, 0f }, onTemplateFit.RoundPos[0], 1e-6f, "on the template's fit the top round is at Top Position");
                Same(FromExport(topped, sheet, false, 17), onTemplateFit, 1e-6f, "a top round on the template's fit, against the run time's rule");

                // and on a fit of its own the same
                mt.fit = "own:PreviewFit";
                T.True(RoundPreview.OwnFit(mt, sheet), "own:PreviewFit is a fit of the mod's own");
                var moved = RoundPreview.Plan(mt, sheet, 17).Places;
                Same(onTemplateFit, moved, 1e-7f, "the top round of its own on a fit of its own");
                mt.fit = "";
                T.False(RoundPreview.OwnFit(mt, sheet), "an empty fit is the template's");
                mt.fit = "template";
                T.False(RoundPreview.OwnFit(mt, sheet), "template is the template's fit");
                mt.fit = "RC_Magazine_Sample";
                T.False(RoundPreview.OwnFit(mt, sheet), "the template's own fit by its short ID is the template's");
            });
        }

        [TkTest]
        static void FollowerAndDummyRoundsGoWhereTheRulePutsThem()
        {
            WithSamples(true, 4, () =>
            {
                var sheet = Sheet();
                var root = Magazine("PreviewFollower");
                var m = root.GetComponent<TubeKitMagazine>();
                var plan = RoundPreview.Plan(m, sheet);
                T.Equal(4, plan.Loaded, "the count kept: 4");
                T.Equal(1, plan.Places.DummyPos.Length, "the sample's dummy round");
                var moved = RoundPreview.MovedObjects(sheet, plan);
                T.Need(moved.ContainsKey("Follower") && moved.ContainsKey("Follower/DummyRound"), "the follower and its dummy round move");
                T.Near(plan.Places.DummyPos[0], Exp.V(moved["Follower/DummyRound"].MultiplyPoint3x4(Vector3.zero)), 1e-6f, "the dummy round at its place");
                T.Near(plan.Places.FollowerPos, Exp.V(moved["Follower"].MultiplyPoint3x4(Vector3.zero)), 1e-6f, "the follower at its place");
                T.False(moved.ContainsKey("Spring") || moved.ContainsKey("Body"), "the spring and the body stay");
                // the follower rides lower with more rounds
                var full = RoundPreview.Plan(m, sheet, 17);
                T.True(full.Places.FollowerPos[1] < plan.Places.FollowerPos[1] - 0.01f, "with 17 rounds the follower is lower than with 4");
                // the template's drawing leaves out what the preview moves, and only while it is on
                T.True(RoundPreview.Moves(m, "Follower") && RoundPreview.Moves(m, "Follower/DummyRound"), "the template's follower and dummy round are left to the preview");
                T.False(RoundPreview.Moves(m, "Body") || RoundPreview.Moves(m, "Spring"), "the body and the spring are not");
                RoundPreview.On = false;
                T.False(RoundPreview.Moves(m, "Follower"), "with the preview off the template draws its follower");
            });
        }

        [TkTest]
        static void LinesSayWhatIsDrawn()
        {
            WithSamples(true, -1, () =>
            {
                var sheet = Sheet();
                var m = Magazine("PreviewLines").GetComponent<TubeKitMagazine>();
                m.calibers = new List<string> { "own:PreviewCal" };
                var plan = RoundPreview.Plan(m, sheet);
                T.Equal(RoundLook.Box, plan.Look, "a caliber of the mod's own: boxes");
                T.Equal("Rounds drawn as boxes of the stack's spacing, because the first caliber is the mod's own.", plan.LookLine, "its line");
                T.Equal("PreviewCal", RoundPreview.FirstCaliber(m, sheet, out bool own), "the first caliber");
                T.True(own, "own:PreviewCal is the mod's own");
                m.calibers = new List<string>();
                T.Equal("extref://footlong.base/RoundType_Sample9", RoundPreview.FirstCaliber(m, sheet, out own), "no calibers: the template's first");
                T.Equal(RoundLook.Box, RoundPreview.Plan(m, sheet).Look, "with no round of the caliber known: boxes");

                var old = new TemplateSheet { Magazine = new TemplateSheetMagazine() };
                T.Equal("The template's sheet is older than Preview Rounds. Make Sheets again.", RoundPreview.Plan(m, old).Why, "a sheet with no stack numbers");
                T.Equal("Preview Rounds needs the template's sheet. Make Sheets reads it.", RoundPreview.Plan(m, null).Why, "no sheet");
            });
        }

        // ------------------------------------------------------------------------------------------ inside the model
        [TkTest]
        static void RoundsInsideTheModelShowThroughIt()
        {
            var live = new TemplateSheetBox();
            T.True(RoundPreview.OutlineOf(new RoundPreviewPlan { Look = RoundLook.Model, RoundBox = live }) == live,
                   "a model round inside the magazine: outlined at the live round's size");
            T.True(RoundPreview.OutlineOf(new RoundPreviewPlan { Look = RoundLook.Size, RoundBox = live }) == live, "a round drawn at its size: the same cylinder");
            T.True(RoundPreview.OutlineOf(new RoundPreviewPlan { Look = RoundLook.Model }) == null, "a model round with no template sheet: a box of the spacing");
            T.True(RoundPreview.OutlineOf(new RoundPreviewPlan { Look = RoundLook.Box, RoundBox = live }) == null, "boxes stay boxes");
            T.True(RoundPreview.OutlineOf(null) == null, "no plan: nothing");
            T.True(RoundPreview.HiddenColor.a > 0.2f && RoundPreview.HiddenColor.a < 1f, "the outline through the model is faint, not gone");
        }

        // ------------------------------------------------------------------------------------------ the top round and the lean
        [TkTest]
        static void LeanLeansTheLineAndKeepsTheRoundsTurn()
        {
            WithSamples(true, -1, () =>
            {
                var sheet = Sheet();
                var plain = RoundPreview.Plan(Magazine("LeanPlain").GetComponent<TubeKitMagazine>(), sheet, 17).Places;
                var root = Magazine("LeanForward");
                var m = root.GetComponent<TubeKitMagazine>();
                m.ownStack = true;
                m.stack.lean = new OptionalFloat(6f);
                PreviewIsExport(root, new[] { 17, 9, 1 }, "a lean of 6 degrees");
                var leaned = RoundPreview.Plan(m, sheet, 17).Places;
                T.Near(plain.RoundPos[0], leaned.RoundPos[0], 1e-7f, "the top round stays");
                int last = leaned.RoundPos.Length - 1;
                var forward = SheetMath.Q(sheet.Magazine.TopRound.Rot) * Vector3.forward;
                float plainAt = Vector3.Dot(SheetMath.V(plain.RoundPos[last]), forward), leanAt = Vector3.Dot(SheetMath.V(leaned.RoundPos[last]), forward);
                T.True(leanAt > plainAt + 0.001f, "the lowest round sits further forward: " + plainAt + " to " + leanAt);
                for (int k = 0; k <= last; k++) T.Near(plain.RoundRot[k], leaned.RoundRot[k], 1e-6f, "round " + (k + 1) + " keeps its turn");
                // the follower rides as far under the last round as without the lean
                var gapPlain = SheetMath.V(plain.FollowerPos) - SheetMath.V(plain.RoundPos[last]);
                var gapLean = SheetMath.V(leaned.FollowerPos) - SheetMath.V(leaned.RoundPos[last]);
                T.True((gapPlain - gapLean).magnitude < 0.0006f, "the follower stays under the last round: " + gapPlain + " and " + gapLean);
                // a lean past 20 degrees, which TubeKit 1.2.1 reads, is drawn, and one past 45 is not, as the export refuses it
                m.stack.lean = new OptionalFloat(30f);
                var wide = RoundPreview.Plan(m, sheet, 17).Places;
                T.True(Vector3.Distance(SheetMath.V(wide.RoundPos[last]), SheetMath.V(plain.RoundPos[last])) > 0.01f, "a lean of 30 degrees is drawn");
                m.stack.lean = new OptionalFloat(50f);
                Same(plain, RoundPreview.Plan(m, sheet, 17).Places, 1e-7f, "a lean of 50 degrees");
            });
        }

        [TkTest]
        static void SquareToTheTopRoundFindsTheLean()
        {
            // a stack raked 17.5 degrees back under a round turned 4 degrees nose up, as a 1911's: made-up numbers of the
            // same shape, nothing of the game
            float r = 17.5f * Mathf.Deg2Rad;
            var nose = Quaternion.Euler(-4f, 0f, 0f);
            StackColumn Column() => new StackColumn
            {
                Arrangement = 0, Capacity = 7, VisibleRounds = 7, Spacing = 0.0115f,
                TopPos = new[] { 0f, 0.0487f, 0.001f }, TopRot = new[] { nose.x, nose.y, nose.z, nose.w },
                Axis = new[] { 0f, -Mathf.Cos(r), -Mathf.Sin(r) }, CurveAxis = new[] { 0f, -Mathf.Sin(r), Mathf.Cos(r) },
            };
            var c = Column();
            var d = RoundPreview.FromSquare(c);
            T.True(d.HasValue && Mathf.Abs(d.Value - 21.5f) < 0.01f, "the template's line runs 21.5 degrees back from square to the round: " + d);
            T.Equal("The stack runs 21.5 degrees back from square to the top round.", RoundPreview.SquareLine(d), "the line");
            MagazineStack.Lean(c, 17.5f);
            T.True(Mathf.Abs(c.Axis[2]) < 1e-5f, "a lean of 17.5 runs the line straight down");
            T.Equal("The stack runs 4.0 degrees back from square to the top round.", RoundPreview.SquareLine(RoundPreview.FromSquare(c)), "4 degrees back from square, the round's own turn");
            var sq = Column();
            MagazineStack.Lean(sq, 0f + 21.5f);
            T.Equal("The stack runs square to the top round.", RoundPreview.SquareLine(RoundPreview.FromSquare(sq)), "Square to the Top Round's lean, 21.5, past the old limit of 20");
            T.True(21.5f <= TubeKit.Backend.PackageReader.MaxLean, "inside the limit");
            var fwd = Column();
            MagazineStack.Lean(fwd, 30f);
            T.Equal("The stack runs 8.5 degrees forward from square to the top round.", RoundPreview.SquareLine(RoundPreview.FromSquare(fwd)), "a lean past square runs forward");
            var along = Column();
            along.Axis = new[] { 0f, Mathf.Sin(4f * Mathf.Deg2Rad), Mathf.Cos(4f * Mathf.Deg2Rad) };
            T.True(RoundPreview.FromSquare(along) == null && RoundPreview.SquareLine(null) == null, "a stack along the round says nothing");
        }

        [TkTest]
        static void FarTopRoundOnTheTemplatesFitWarns()
        {
            WithSamples(true, -1, () =>
            {
                var sheet = Sheet();
                var root = Magazine("FarTop");
                var m = root.GetComponent<TubeKitMagazine>();
                m.ownStack = true;
                var top = SheetMath.V(sheet.Magazine.TopRound.Pos);
                const string far = "from the template's, and every gun of the template's fit feeds it from there";
                m.stack.topPosition = new OptionalVector3(top + new Vector3(0f, 0.003f, 0.002f));
                ExportCache.Bump();
                var near = ItemExporter.Validate(root);
                Issues.NoErrors(near, "a near top round");
                T.False(near.Any(i => i.Message.Contains(far)), "3.6 mm says nothing: " + Issues.Text(near));
                m.stack.topPosition = new OptionalVector3(top + new Vector3(0f, 0.006f, 0f));
                ExportCache.Bump();
                Issues.Expect(ItemExporter.Validate(root), IssueLevel.Warning, "a top round 6 mm away", "The top round is 6", "mm " + far);
                m.stack.topPosition = new OptionalVector3(top);
                m.stack.topRotation = new OptionalRotation(SheetMath.Q(sheet.Magazine.TopRound.Rot) * Quaternion.Euler(-12f, 0f, 0f));
                ExportCache.Bump();
                Issues.Expect(ItemExporter.Validate(root), IssueLevel.Warning, "a top round turned 12 degrees", "The top round is 12 degrees " + far);
                // a fit of its own: only the mod's guns take it, so nothing is said
                m.fit = "own:FarFit";
                ExportCache.Bump();
                T.False(ItemExporter.Validate(root).Any(i => i.Message.Contains(far)), "a fit of its own says nothing");
            });
        }

        [TkTest]
        static void TopRoundHandleWritesWithUndoAndLeavesToolsAlone()
        {
            var was = Selection.objects;
            bool hiddenWas = Tools.hidden;
            WithSamples(false, -1, () =>
            {
                try
                {
                    var root = Magazine("HandleMag");
                    var m = root.GetComponent<TubeKitMagazine>();
                    var other = Magazine("HandleOther");
                    Selection.activeGameObject = root;
                    Tools.hidden = false;
                    T.True(TopRoundHandle.Target() == null, "Preview Rounds off: no handle");
                    RoundPreview.On = true;
                    T.True(TopRoundHandle.Target() == null, "Own Stack off: no handle");
                    m.ownStack = true;
                    T.True(TopRoundHandle.Target() == m, "both on: the handle is for the magazine");
                    Selection.objects = new UnityEngine.Object[] { root, other };
                    T.True(TopRoundHandle.Target() == null, "two objects selected: no handle");
                    Selection.activeGameObject = root;

                    // the box's place is the top round's, and picking it hides the root's handle until dropped
                    T.True(TopRoundHandle.TopOf(m, out var at, out _), "the top round is known");
                    T.Near(Sheet().Magazine.TopRound.Pos, Exp.V(at), 1e-6f, "the box is at the template's top round");
                    T.False(m.stack.topPosition.set || m.stack.topRotation.set, "a pick alone writes nothing");
                    TopRoundHandle.Pick(m);
                    T.True(TopRoundHandle.IsPicked(m) && Tools.hidden, "picked: Unity's tool is hidden");
                    T.False(m.stack.topPosition.set || m.stack.topRotation.set, "picking writes nothing");
                    TopRoundHandle.Drop();
                    T.False(TopRoundHandle.IsPicked(m) || Tools.hidden, "dropped: Unity's tool is back");
                    Tools.hidden = true;
                    TopRoundHandle.Pick(m);
                    TopRoundHandle.Drop();
                    T.True(Tools.hidden, "a tool hidden by someone else stays hidden");
                    Tools.hidden = false;

                    // a drag writes Top Position or Top Rotation with Undo
                    Undo.IncrementCurrentGroup();
                    var to = new Vector3(0f, 0.031f, -0.004f);
                    TopRoundHandle.MoveTo(m, to);
                    T.True(m.stack.topPosition.set && Vector3.Distance(m.stack.topPosition.value, to) < 1e-7f, "the move turns Top Position on at the place");
                    T.True(TopRoundHandle.TopOf(m, out at, out _) && Vector3.Distance(at, to) < 1e-6f, "the box follows");
                    Undo.IncrementCurrentGroup();
                    TopRoundHandle.TurnTo(m, Quaternion.Euler(-5f, 0f, 0f));
                    T.True(m.stack.topRotation.set && Quaternion.Angle(m.stack.topRotation.value, Quaternion.Euler(-5f, 0f, 0f)) < 0.01f, "the turn turns Top Rotation on");
                    Undo.PerformUndo();
                    T.False(m.stack.topRotation.set, "Undo takes the turn back");
                    Undo.PerformUndo();
                    T.False(m.stack.topPosition.set, "Undo takes the move back");
                }
                finally
                {
                    TopRoundHandle.Drop();
                    Tools.hidden = hiddenWas;
                    Selection.objects = was;
                }
            });
        }

        [TkTest]
        static void TopRotationShowsSignedAnglesAndKeepsNoDust()
        {
            // the field's angles: -180 to 180, rounded to a thousandth of a degree
            T.Equal(-22f, OptionalDrawer.Angle(338.0001f), "338.0001 shows as -22");
            T.Equal(0f, OptionalDrawer.Angle(359.99995f), "359.99995 shows as 0");
            T.Equal(0f, OptionalDrawer.Angle(-0.0001f), "a hair under 0 shows as 0, not -0");
            T.Equal(180f, OptionalDrawer.Angle(180f), "180 stays 180");
            T.Equal(180f, OptionalDrawer.Angle(-180f), "-180 shows as 180");
            T.Equal(-170f, OptionalDrawer.Angle(190f), "190 shows as -170");
            T.Equal(12.346f, OptionalDrawer.Angle(12.3456f), "a thousandth of a degree is kept");
            var nose = new Quaternion(0.190809f, 0f, 0f, -0.981627f);      // 22 degrees nose up, w below 0, as an older value may be
            var shown = OptionalDrawer.Angles(nose);
            T.True(Mathf.Abs(shown.x + 22f) < 0.0015f && shown.y == 0f && shown.z == 0f, "an older value reads as -22, 0, 0: " + shown);

            // what Top Position and Top Rotation keep: the sheet's six decimals, w at 0 or more
            var q = TopRoundHandle.Tidy(new Quaternion(0.156434f, 0f, 0f, -0.987688f));
            T.True(Mathf.Abs(q.x + 0.156434f) < 1.5e-6f && q.y == 0f && q.z == 0f && Mathf.Abs(q.w - 0.987688f) < 1.5e-6f, "a drag's turn kept as the same turn with w above 0: " + q.ToString("F7"));
            T.True((float)Math.Round(q.x, 6) == q.x && (float)Math.Round(q.w, 6) == q.w, "and at six decimals: " + q.ToString("F8"));
            var p = TopRoundHandle.Tidy(new Vector3(0.0269570007f, -0.0124369999f, 1e-9f));
            T.True(p.x == 0.026957f && p.y == -0.012437f && p.z == 0f, "a place rounded to a micrometer: " + p.ToString("F7"));
            WithSamples(true, -1, () =>
            {
                var top = Sheet().Magazine.TopRound;
                var sheetPos = SheetMath.V(top.Pos);
                T.True(TopRoundHandle.Tidy(sheetPos) == sheetPos, "the sheet's own place is kept as it is, not rounded further");
                // the pre-fill's turn: the sheet's numbers, seven decimals here, only with w at 0 or more
                var sheetRot = SheetMath.Q(top.Rot);
                var flipped = new Quaternion(-sheetRot.x, -sheetRot.y, -sheetRot.z, -sheetRot.w);
                var kept = TopRoundHandle.SameTurn(flipped);
                T.True(kept.x == sheetRot.x && kept.y == sheetRot.y && kept.z == sheetRot.z && kept.w == sheetRot.w && kept.w >= 0f,
                       "the sheet's turn is kept to its last decimal: " + kept.ToString("F8"));

                // the handle writes tidy values
                var m = Magazine("TidyTop").GetComponent<TubeKitMagazine>();
                m.ownStack = true;
                TopRoundHandle.MoveTo(m, new Vector3(0f, 0.03100004f, -0.0040000001f));
                T.True(m.stack.topPosition.value == new Vector3(0f, 0.031f, -0.004f), "a drag's place has no dust: " + m.stack.topPosition.value.ToString("F8"));
                TopRoundHandle.TurnTo(m, Quaternion.Euler(-22f, 0f, 0f));
                var v = m.stack.topRotation.value;
                T.True(v.w >= 0f, "a drag's turn has w at 0 or more");
                var a = OptionalDrawer.Angles(v);
                T.True(a.x == -22f && a.y == 0f && a.z == 0f, "a drag's turn shows as -22, 0, 0: " + a);
            });
        }

        // ------------------------------------------------------------------------------------------ nothing saved or exported
        [TkTest]
        static void SwitchAndCountAreNotSavedOrExported()
        {
            WithSamples(false, -1, () =>
            {
                // named without the word the last check looks for in the saved file
                var root = Magazine("SavedMagazine");
                var m = root.GetComponent<TubeKitMagazine>();
                m.capacity = new OptionalInt(12);
                string path = Ctx.AssetDir + "/SavedMagazine.prefab";
                string fieldsOff = EditorJsonUtility.ToJson(m);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                var off = File.ReadAllBytes(Files.Full(path));
                string dirOff = Path.Combine(Ctx.DiskDir, "export_off");
                var r1 = ItemExporter.Export(new[] { root }, dirOff, new ExportOptions { Source = "TubeKit tests" });
                T.Need(r1 != null && r1.Ok, "the export with the preview off: " + Issues.Text(r1?.Issues));

                RoundPreview.On = true;
                RoundPreview.Loaded = 5;
                var plan = RoundPreview.Plan(m, Sheet());
                T.Equal(5, plan.Places.RoundPos.Length, "the preview draws 5 rounds");
                T.Equal(fieldsOff, EditorJsonUtility.ToJson(m), "the magazine's fields are the same with the preview on");
                PrefabUtility.SaveAsPrefabAsset(root, path);
                var on = File.ReadAllBytes(Files.Full(path));
                T.True(off.SequenceEqual(on), "the prefab saved with the preview on is the same file, byte for byte");
                string text = File.ReadAllText(Files.Full(path));
                T.False(text.Contains("review"), "nothing of the preview is in the prefab");
                string dirOn = Path.Combine(Ctx.DiskDir, "export_on");
                var r2 = ItemExporter.Export(new[] { root }, dirOn, new ExportOptions { Source = "TubeKit tests" });
                T.Need(r2 != null && r2.Ok, "the export with the preview on: " + Issues.Text(r2?.Issues));
                var a = Directory.GetFiles(dirOff, "*", SearchOption.AllDirectories).Select(f => f.Substring(dirOff.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                var b = Directory.GetFiles(dirOn, "*", SearchOption.AllDirectories).Select(f => f.Substring(dirOn.Length)).OrderBy(x => x, StringComparer.Ordinal).ToList();
                T.Equal(string.Join(",", a), string.Join(",", b), "the same files are exported");
                foreach (var f in a.Intersect(b))
                    T.True(File.ReadAllBytes(dirOff + f).SequenceEqual(File.ReadAllBytes(dirOn + f)), f + " is the same, byte for byte");
            });
        }
    }
}
