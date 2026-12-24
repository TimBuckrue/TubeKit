// A TubeKit Grab Point on an item made from a template (Editor\Hands\GunGrips.cs): the inspector's words and the
// buttons it offers, each replacement with one undo step and the GameObject's children kept, the check's line and its
// fixes, and Same as Main on a state (HandData.SameAsMain) with Drop bringing the state back to following. On the
// made-up hand sheet in tests\hands\vectors.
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
    internal static class GunGripTests
    {
        static string Vectors => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "hands", "vectors"));

        /// <summary>A gun on the sample pistol, with a TubeKit Grab Point named name that has a child.</summary>
        static GameObject Gun(string id, string name, out TubeKitGrabPoint gp)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
            var go = Items.Child(root, name, new Vector3(0f, 0f, 0.1f));
            Items.Child(go, "Stub");
            gp = go.AddComponent<TubeKitGrabPoint>();
            return root;
        }

        static bool HasChild(GameObject go) => go.transform.childCount == 1 && go.transform.GetChild(0).name == "Stub";

        [TkTest]
        static void GrabPointOnAGunOffersTheWayOut()
        {
            HandSheets.FolderOverride = Vectors;
            try
            {
                var root = Gun("GripsGun", "Fore Grip Here", out var gp);
                var go = gp.gameObject;
                string text = GunGrips.Warning(gp);
                T.Need(text != null, "a grab point on a gun has the warning");
                T.True(text.Contains("left out") && text.Contains("TubeKit Hand Shapes") && text.Contains("TubeKit Point"), "it says what to use instead: " + text);
                var roles = GunGrips.Roles(GunGrips.KindOf(gp));
                T.True(roles.SequenceEqual(new[] { PointRole.ForeGrip, PointRole.MainGrip }), "a gun with no grip points is offered Fore Grip and Main Grip");

                // to a Fore Grip point, and back with one undo
                Undo.IncrementCurrentGroup();
                var p = GunGrips.ToPoint(gp, PointRole.ForeGrip);
                T.Need(p != null, "ToPoint made a TubeKit Point");
                T.True(go.GetComponent<TubeKitGrabPoint>() == null, "the TubeKit Grab Point is gone");
                T.Equal(PointRole.ForeGrip, go.GetComponent<TubeKitPoint>().role, "the point's role is Fore Grip");
                T.True(HasChild(go), "the child is kept");
                Undo.PerformUndo();
                T.True(go.GetComponent<TubeKitGrabPoint>() != null && go.GetComponent<TubeKitPoint>() == null, "one undo brings the grab point back");
                T.True(HasChild(go), "the child is still there after undo");
                gp = go.GetComponent<TubeKitGrabPoint>();

                // a role the gun has already is not offered, and not made
                Items.Child(root, "Grip").AddComponent<TubeKitPoint>().role = PointRole.MainGrip;
                roles = GunGrips.Roles(GunGrips.KindOf(gp));
                T.True(roles.SequenceEqual(new[] { PointRole.ForeGrip }), "with a Main Grip point, only Fore Grip is offered");
                T.True(GunGrips.ToPoint(gp, PointRole.MainGrip) == null && go.GetComponent<TubeKitGrabPoint>() != null, "no Main Grip point is made");

                // to hand shapes: the name matches no grab point of the sample, so Grip is left to choose
                Undo.IncrementCurrentGroup();
                var c = GunGrips.ToHandShapes(gp);
                T.Need(c != null, "ToHandShapes made a TubeKit Hand Shapes");
                T.True(go.GetComponent<TubeKitGrabPoint>() == null, "the TubeKit Grab Point is gone");
                T.Equal("", c.grabPoint, "Grip is left for the maker to choose");
                T.True(HasChild(go), "the child is kept");
                Undo.PerformUndo();
                T.True(go.GetComponent<TubeKitGrabPoint>() != null && go.GetComponent<TubeKitHandShapes>() == null, "one undo brings the grab point back");

                // a name that matches one grab point of the template sets Grip to it, unless other hand shapes have it
                Gun("GripsGun2", "Main Grip", out var named);
                var c2 = GunGrips.ToHandShapes(named);
                T.Equal("_MainGrip", c2.grabPoint, "Main Grip matches _MainGrip");
                var gun3 = Gun("GripsGun3", "Main Grip", out var taken);
                Items.Child(gun3, "Hands MainGrip").AddComponent<TubeKitHandShapes>().grabPoint = "_MainGrip";
                T.Equal("", GunGrips.ToHandShapes(taken).grabPoint, "a grab point other hand shapes have is not set");

                // a magazine takes no grip point, a prop has no warning
                var mag = Items.Root("GripsMag");
                mag.AddComponent<TubeKitMagazine>().template = "SamplePistol";
                var mgp = Items.Grab(mag, "Grip", "");
                T.True(GunGrips.Roles(GunGrips.KindOf(mgp)).Count == 0, "a magazine is offered no TubeKit Point");
                T.True(GunGrips.Warning(mgp) != null && !GunGrips.Warning(mgp).Contains("TubeKit Point"), "a magazine's warning names only TubeKit Hand Shapes");
                var prop = Items.SimpleProp("GripsProp");
                var pgp = Items.Grab(Items.Find(prop, "Body"), "Grip", "LootItem_JuiceGlass");
                T.True(GunGrips.Warning(pgp) == null, "a prop's TubeKit Grab Point has no warning");
            }
            finally { HandSheets.FolderOverride = ""; }
        }

        [TkTest]
        static void TheCheckLineAndItsFixes()
        {
            HandSheets.FolderOverride = Vectors;
            try
            {
                var root = Gun("GripsCheckGun", "Off Hand", out var gp);
                var go = gp.gameObject;
                ExportCache.Bump();
                var v = ItemExporter.Validate(root);
                var i = Issues.Expect(v, IssueLevel.Warning, "the grab point on a gun",
                                      "A gun keeps the template's grab points, so the TubeKit Grab Point Off Hand is left out.",
                                      "Use TubeKit Hand Shapes to shape the hand on one of them, or TubeKit Point to move a grip.");
                T.Need(i != null, "the line is there");
                T.Equal(GunGrips.HandShapesLabel, i.FixLabel, "the first fix is Hand Shapes");
                T.Equal("Replace With Fore Grip Point", i.Fix2Label, "the second fix is a Fore Grip point");
                Undo.IncrementCurrentGroup();
                i.Fix2();
                T.True(go.GetComponent<TubeKitGrabPoint>() == null && go.GetComponent<TubeKitPoint>().role == PointRole.ForeGrip, "the second fix made a Fore Grip point");
                Undo.PerformUndo();
                T.True(go.GetComponent<TubeKitGrabPoint>() != null && go.GetComponent<TubeKitPoint>() == null, "one undo takes it back");
                ExportCache.Bump();
                v = ItemExporter.Validate(root);
                i = Issues.Expect(v, IssueLevel.Warning, "the grab point on a gun, again", "keeps the template's grab points");
                Undo.IncrementCurrentGroup();
                i.Fix();
                T.True(go.GetComponent<TubeKitGrabPoint>() == null && go.GetComponent<TubeKitHandShapes>() != null, "the first fix made hand shapes");
                T.True(HasChild(go), "the child is kept");
                ExportCache.Bump();
                T.True(Issues.Find(ItemExporter.Validate(root), IssueLevel.Warning, "keeps the template's grab points") == null, "the line is gone");

                // a magazine's line names only Hand Shapes, with one fix
                var mag = Items.Root("GripsCheckMag");
                mag.AddComponent<TubeKitMagazine>().template = "SamplePistol";
                Items.Grab(mag, "Grip", "");
                ExportCache.Bump();
                var m = Issues.Expect(ItemExporter.Validate(mag), IssueLevel.Warning, "the grab point on a magazine",
                                      "A magazine keeps the template's grab points", "Use TubeKit Hand Shapes to shape the hand on one of them.");
                T.True(m != null && m.FixLabel == GunGrips.HandShapesLabel && m.Fix2Label == null, "one fix: Hand Shapes");
            }
            finally { HandSheets.FolderOverride = ""; }
        }

        // ------------------------------------------------------------------------------------------------ same as main
        static TubeKitHandShapes Shaped(out HandContext ctx, bool restMain)
        {
            HandSheets.FolderOverride = Vectors;
            var root = Items.Root("SameProp");
            var gp = Items.Grab(root, "Grip", "SamplePistol");
            gp.copyPoint = "_MainGrip";
            var c = gp.gameObject.AddComponent<TubeKitHandShapes>();
            ctx = HandContext.Of(c);
            T.Need(ctx.Ready, "the tool is ready: " + (ctx.Missing ?? ctx.Note));
            foreach (bool left in new[] { false, true })
            {
                c.SetJoint(HandShape.Main, left, "index2", Quaternion.Euler(25f, 0f, 0f));
                c.SetJoint(HandShape.Main, left, "index3", Quaternion.Euler(10f, 4f, 0f));
                c.SetJoint(HandShape.Main, left, "middle3", Quaternion.Euler(30f, 0f, 0f));
                c.Hand(HandShape.Main, left).SetWrist(new Vector3(0.003f, -0.002f, 0.001f), Quaternion.Euler(0f, 6f, 2f));
                if (restMain) c.Hand(HandShape.Main, left).baseShape = HandBase.Rest;
            }
            return c;
        }

        static void StillWhenPlayed(HandContext ctx, TubeKitHandShapes c, string what, params string[] playing)
        {
            foreach (bool left in new[] { false, true })
            {
                var main = HandShapes.Resolve(ctx.Grip, HandData.Edits(c), -1, left);
                var mixed = HandShapes.Mix(ctx.Grip, HandData.Edits(c), left, id => playing.Contains(id) ? 1.0 : 0.0);
                double deg = 0, m = 0;
                for (int i = 0; i < HandJoints.Count; i++)
                {
                    deg = Math.Max(deg, Q4.Angle(mixed.Rot[i], main.Rot[i]));
                    m = Math.Max(m, V3.Distance(mixed.Pos[i], main.Pos[i]));
                }
                T.True(deg < 0.01 && m < 1e-5, what + (left ? ", left" : ", right") + ": the hand stays the main shape, worst "
                       + deg.ToString("0.0000") + " degrees and " + (m * 1000).ToString("0.0000") + " mm");
            }
        }

        [TkTest]
        static void SameAsMainKeepsTheHandStill()
        {
            try
            {
                foreach (bool restMain in new[] { false, true })
                {
                    string how = restMain ? "main from the open hand" : "main from the game's shape";
                    var c = Shaped(out var ctx, restMain);
                    var both = new List<bool> { false, true };
                    T.True(HandData.SameIds(ctx.Grip, "TRIGGER_PRESS", both).SequenceEqual(new[] { "TRIGGER_PRESS", "TRIGGER_TOUCH" }),
                           how + ": the subpose mixed into the press is changed with it");

                    Undo.IncrementCurrentGroup();
                    string line = HandData.SameAsMain(c, ctx.Grip, "TRIGGER_PRESS", both);
                    Undo.IncrementCurrentGroup();
                    T.Equal("TRIGGER_TOUCH is the same as Main too, as the game mixes it into TRIGGER_PRESS.", line, how + ": the line says what else changed, and nothing about being close");
                    foreach (bool left in both)
                    {
                        T.True(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", left), how + ": the press has its own shape");
                        var r = HandData.SameAsMainEdit(ctx.Grip, HandData.Edits(c), "TRIGGER_PRESS", left);
                        T.True(r != null && r.Exact, how + ": exact");
                    }
                    StillWhenPlayed(ctx, c, how + ", trigger pressed", "TRIGGER_TOUCH", "TRIGGER_PRESS");
                    StillWhenPlayed(ctx, c, how + ", trigger touched", "TRIGGER_TOUCH");

                    // a state with every finger and no shape of its own
                    T.True(HandData.SameAsMain(c, ctx.Grip, "MAGRELEASE_TOUCH", both) == null, how + ": nothing to say for the magazine release");
                    StillWhenPlayed(ctx, c, how + ", all three", "TRIGGER_TOUCH", "TRIGGER_PRESS", "MAGRELEASE_TOUCH");

                    // one undo takes back the press and its subpose, Reset makes a state follow again
                    Undo.PerformUndo();
                    Undo.PerformUndo();
                    T.False(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", false) || HandShapes.Own(HandData.Edits(c), "TRIGGER_TOUCH", false),
                            how + ": undo takes the press and the touch back");
                    Undo.PerformRedo();
                    T.True(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", true), how + ": redo");
                    HandData.Drop(c, "TRIGGER_PRESS", false);
                    T.False(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", false), how + ": Drop, the press follows again");
                    T.True(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", true), how + ": the other hand keeps its shape");
                    UnityEngine.Object.DestroyImmediate(c.transform.root.gameObject);
                }

                // only the hands given change
                var one = Shaped(out var ctx1, false);
                HandData.SameAsMain(one, ctx1.Grip, "TRIGGER_TOUCH", new List<bool> { true });
                T.True(HandShapes.Own(HandData.Edits(one), "TRIGGER_TOUCH", true) && !HandShapes.Own(HandData.Edits(one), "TRIGGER_TOUCH", false), "only the left hand changed");
            }
            finally { HandSheets.FolderOverride = ""; }
        }
    }
}
