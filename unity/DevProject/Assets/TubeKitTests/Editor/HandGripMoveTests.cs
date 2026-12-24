// Move Grip to Hand (Editor\Hands\GripMove.cs), on the made-up sheets in tests\sheets\vectors and tests\hands\vectors:
// the line on a main shape moved far off its grip, the press on a gun's grip (a TubeKit Point made, or the one there
// moved) and on a prop's or a foregrip's TubeKit Grab Point, the drawn hand staying where it is in the world, the other
// hand moving with the grip, children of a moved GameObject staying put, and one undo. Also the "Moving the hand" box
// on a grip whose only alternate has no blend ID.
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
    internal static class HandGripMoveTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        static void WithSamples(Action body)
        {
            string sheets = TemplateSheets.FolderOverride, hands = HandSheets.FolderOverride;
            TemplateSheets.FolderOverride = Repo("tests", "sheets", "vectors");
            HandSheets.FolderOverride = Repo("tests", "hands", "vectors");
            try { body(); }
            finally
            {
                TemplateSheets.FolderOverride = sheets;
                HandSheets.FolderOverride = hands;
            }
        }

        /// <summary>One hand of one shape as the game builds it, each joint's place in the world.</summary>
        static Frame[] World(HandContext ctx, string id, bool left)
        {
            int k = id == HandShape.Main ? -1 : ctx.Grip.StateOf(id);
            return HandShapes.Resolve(ctx.Grip, HandData.Edits(ctx.Shapes), k, left).World(ctx.Place);
        }

        static void Same(Frame[] a, Frame[] b, string what)
        {
            double mm = 0, deg = 0;
            for (int i = 0; i < a.Length; i++)
            {
                mm = Math.Max(mm, V3.Distance(a[i].P, b[i].P) * 1000);
                deg = Math.Max(deg, Q4.Angle(a[i].R, b[i].R));
            }
            T.True(mm < 0.1 && deg < 0.05, what + ": every joint within 0.1 mm and 0.05 degrees, worst " + mm.ToString("0.000") + " mm, " + deg.ToString("0.000") + " degrees");
        }

        static Frame[] Moved(Frame delta, Frame[] a) => a.Select(f => delta.Then(f)).ToArray();

        static void Sets(TubeKitHandShapes c, bool left, Vector3 move, Quaternion turn)
        {
            c.SetJoint(HandShape.Main, left, "index2", Quaternion.Euler(0f, 0f, 10f));
            c.Hand(HandShape.Main, left).SetWrist(move, turn);
        }

        [TkTest]
        static void GunGripMovesToTheHand()
        {
            WithSamples(() =>
            {
                var root = Items.Root("MoveGripGun");
                root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
                root.transform.position = new Vector3(1f, 2f, 3f);
                root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                var c = Items.Child(root, "Hands MainGrip").AddComponent<TubeKitHandShapes>();
                c.grabPoint = "_MainGrip";
                // a bullpup's distance: the right hand 30 cm back and turned 80 degrees, the left a little
                Sets(c, false, new Vector3(0f, -0.04f, -0.30f), Quaternion.Euler(80f, 0f, 0f));
                c.Hand(HandShape.Main, true).SetWrist(new Vector3(0.001f, 0f, 0f), Quaternion.identity);
                var ctx = HandContext.Of(c);
                T.Need(ctx.Ready, "the tool is ready on the gun: " + ctx.Missing);
                HandData.Own(c, ctx.Grip, "TRIGGER_PRESS", false);
                c.SetJoint("TRIGGER_PRESS", false, "index3", Quaternion.Euler(0f, 0f, 20f));
                ctx = HandContext.Of(c);

                T.Equal(PointRole.MainGrip, GripMove.GunRole(ctx), "the main grip is the grip a Main Grip point moves");
                T.True(GripMove.CanMove(ctx, out bool onRoot) && !onRoot, "it can move");
                T.Equal("The right hand is moved 30 cm and turned 80 degrees off its grip.", GripMove.Line(ctx, false), "the line");
                T.True(GripMove.Line(ctx, true) == null, "no line for a hand moved 1 mm");

                var mainR = World(ctx, HandShape.Main, false);
                var pressR = World(ctx, "TRIGGER_PRESS", false);
                var mainL = World(ctx, HandShape.Main, true);
                var placeBefore = ctx.Place;
                Undo.IncrementCurrentGroup();
                T.Need(GripMove.Apply(c, false), "the press moved the grip");
                var points = root.GetComponentsInChildren<TubeKitPoint>(true);
                T.Need(points.Length == 1 && points[0].role == PointRole.MainGrip && points[0].name == "Main Grip", "a Main Grip point was made");
                var after = HandContext.Of(c);
                Same(mainR, World(after, HandShape.Main, false), "the right hand's main shape stays where it was drawn");
                Same(pressR, World(after, "TRIGGER_PRESS", false), "its own TRIGGER_PRESS stays too");
                var delta = after.Place.Then(placeBefore.Inverse);
                Same(Moved(delta, mainL), World(after, HandShape.Main, true), "the left hand moves with the grip");
                var e = HandData.Read(c, HandShape.Main, false);
                T.True(e.Move.Length < 1e-5 && Q4.Angle(e.Turn, Q4.Identity) < 0.01, "the main shape's wrist change is gone");
                T.True(e.Joints.Count == 1, "its finger change stays");
                T.True(GripMove.Line(after, false) == null, "no line once the grip is at the hand");
                T.True(V3.Distance(after.Place.P, placeBefore.P) > 0.25, "the grip moved about 30 cm");

                Undo.PerformUndo();
                T.True(root.GetComponentsInChildren<TubeKitPoint>(true).Length == 0, "one undo takes the point away");
                T.True(Math.Abs(HandData.Read(c, HandShape.Main, false).Move.Length - 0.3027) < 0.001, "and gives the wrist its move back");

                // a point there already is moved, not doubled
                var p = Items.Child(root, "Grip Point", new Vector3(0f, -0.04f, -0.05f), Quaternion.Euler(-15f, 0f, 0f)).AddComponent<TubeKitPoint>();
                p.role = PointRole.MainGrip;
                var kid = Items.Child(p.gameObject, "Kid", new Vector3(0f, 0.01f, 0f));
                var kidWas = kid.transform.position;
                ctx = HandContext.Of(c);
                mainR = World(ctx, HandShape.Main, false);
                T.Need(GripMove.Apply(c, false), "the press moved the point");
                T.True(root.GetComponentsInChildren<TubeKitPoint>(true).Length == 1, "still one point");
                Same(mainR, World(HandContext.Of(c), HandShape.Main, false), "the hand stays where it was drawn");
                T.True((kid.transform.position - kidWas).magnitude < 1e-5f, "the point's child stays where it was");

                // a point on a GameObject with another point: it goes to a GameObject of its own
                Undo.PerformUndo();
                var muzzle = p.gameObject.AddComponent<TubeKitPoint>();
                muzzle.role = PointRole.Muzzle;
                var muzzleWas = p.transform.position;
                ctx = HandContext.Of(c);
                mainR = World(ctx, HandShape.Main, false);
                T.Need(GripMove.Apply(c, false), "the press moved the grip");
                T.True(muzzle != null && muzzle.transform.position == muzzleWas, "the other point stays where it was");
                var grips = root.GetComponentsInChildren<TubeKitPoint>(true).Where(x => x.role == PointRole.MainGrip).ToArray();
                T.True(grips.Length == 1 && grips[0].gameObject != muzzle.gameObject, "the Main Grip point is on a GameObject of its own");
                Same(mainR, World(HandContext.Of(c), HandShape.Main, false), "the hand stays where it was drawn");
            });
        }

        [TkTest]
        static void ForegripGrabPointMovesToTheHand()
        {
            WithSamples(() =>
            {
                // a foregrip item: a post, its grip a TubeKit Grab Point that copies a hold, the hand shapes on it
                var root = Items.Root("MoveGripForegrip", ItemKind.Attachment);
                root.transform.rotation = Quaternion.Euler(180f, 0f, 0f);
                var grip = Items.Child(root, "Grip", new Vector3(0f, 0.05f, 0f));
                var kid = Items.Child(grip, "Stub", new Vector3(0f, 0.02f, 0f));
                var kidWas = kid.transform.position;
                var gp = grip.AddComponent<TubeKitGrabPoint>();
                gp.copyFrom = "SamplePistol";
                gp.copyPoint = "_MainGrip";
                var c = grip.AddComponent<TubeKitHandShapes>();
                Sets(c, false, new Vector3(0f, -0.12f, 0.05f), Quaternion.Euler(0f, 0f, 90f));
                var ctx = HandContext.Of(c);
                T.Need(ctx.Ready, "the tool is ready on the foregrip: " + ctx.Missing);
                T.True(GripMove.CanMove(ctx, out _), "a TubeKit Grab Point on a child can move");
                T.Equal("The right hand is moved 13 cm and turned 90 degrees off its grip.", GripMove.Line(ctx, false), "the line");
                var mainR = World(ctx, HandShape.Main, false);
                Undo.IncrementCurrentGroup();
                var gripWas = grip.transform.position;
                T.Need(GripMove.Apply(c, false), "the press moved the grip");
                T.True((grip.transform.position - gripWas).magnitude > 0.05f, "the grab point's GameObject moved");
                Same(mainR, World(HandContext.Of(c), HandShape.Main, false), "the hand stays where it was drawn");
                T.True((kid.transform.position - kidWas).magnitude < 1e-5f, "its child stays where it was");
                T.True(HandData.Read(c, HandShape.Main, false).Move.Length < 1e-5, "the main shape's wrist change is gone");
                Undo.PerformUndo();
                T.True((grip.transform.position - gripWas).magnitude < 1e-5f, "one undo puts the grab point back");

                // a grab point on the item's root cannot move: the line says what to do
                var root2 = Items.Root("MoveGripRootPoint", ItemKind.Attachment);
                var gp2 = root2.AddComponent<TubeKitGrabPoint>();
                gp2.copyFrom = "SamplePistol";
                gp2.copyPoint = "_MainGrip";
                var c2 = root2.AddComponent<TubeKitHandShapes>();
                Sets(c2, false, new Vector3(0f, 0f, 0.1f), Quaternion.identity);
                var ctx2 = HandContext.Of(c2);
                T.True(!GripMove.CanMove(ctx2, out bool onRoot) && onRoot, "a grab point on the root cannot move");
                T.True(GripMove.Line(ctx2, false) != null, "the line is still there");
                T.False(GripMove.Apply(c2, false), "the press does nothing");
            });
        }

        [TkTest]
        static void SmallMovesHaveNoLine()
        {
            WithSamples(() =>
            {
                var root = Items.Root("MoveGripSmall");
                root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
                var c = Items.Child(root, "Hands MainGrip").AddComponent<TubeKitHandShapes>();
                c.grabPoint = "_MainGrip";
                Sets(c, false, new Vector3(0f, 0.01f, 0.01f), Quaternion.Euler(10f, 0f, 0f));
                T.True(GripMove.Line(HandContext.Of(c), false) == null, "14 mm and 10 degrees: no line");
                c.Hand(HandShape.Main, false).SetWrist(Vector3.zero, Quaternion.Euler(0f, 25f, 0f));
                T.Equal("The right hand is turned 25 degrees on its grip.", GripMove.Line(HandContext.Of(c), false), "a turn alone");
                // a grip no point moves: the slide's
                var c2 = Items.Child(root, "Hands Slide").AddComponent<TubeKitHandShapes>();
                c2.grabPoint = "_SlideGrip";
                Sets(c2, false, new Vector3(0f, 0f, 0.2f), Quaternion.identity);
                var ctx2 = HandContext.Of(c2);
                T.Need(ctx2.Ready, "the tool is ready on the slide: " + ctx2.Missing);
                T.True(GripMove.GunRole(ctx2) == null && GripMove.Line(ctx2, false) == null, "no line on a grip no point moves");
            });
        }

        [TkTest]
        static void MoveBoxSkipsAnAlternateWithNoBlendId()
        {
            bool off = HandMoveWarning.Off;
            try
            {
                HandMoveWarning.Off = false;
                var g = new HandGrip();
                g.States.Add(new HandGripState { Id = "" });
                T.False(HandMoveWarning.Wanted(new HandContext { Grip = g }), "a grip whose only alternate has no blend ID gets no box");
                g.States.Add(new HandGripState { Id = "TRIGGER_PRESS" });
                T.True(HandMoveWarning.Wanted(new HandContext { Grip = g }), "a grip with a state gets it");
            }
            finally { HandMoveWarning.Off = off; }
        }
    }
}
