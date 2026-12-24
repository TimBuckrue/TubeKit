// Copy Pose, Paste Pose, and Reset Both Hands (Editor\Hands\HandData.cs, PoseClipboard.cs, the shape's menu in
// HandShapesEditor.cs), on the made-up hand sheet in tests\hands\vectors: a state's pose pasted on another state draws it
// on the fingers that state moves, a pose pasted on Main is drawn exactly and the states that follow follow it, a pose
// copied from a foregrip's grab point turned over (340, 0, 180) and pasted on a gun's main grip sits on the gun's grip as
// it sat on the foregrip's, the clipboard survives a new selection, a pose of the other hand is refused with its line,
// and each change is one undo.
using System;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class HandPoseCopyTests
    {
        static string Vectors => Path.GetFullPath(Path.Combine(Ctx.ProjectFolder, "..", "..", "tests", "hands", "vectors"));

        static void WithSheet(Action body)
        {
            string was = HandSheets.FolderOverride;
            HandSheets.FolderOverride = Vectors;
            try { body(); }
            finally { HandSheets.FolderOverride = was; PoseClipboard.Clear(); }
        }

        static TubeKitHandShapes Gun(string id, Quaternion turn, out HandContext ctx)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = "SamplePistol";
            root.transform.rotation = turn;
            var c = Items.Child(root, "Hands MainGrip").AddComponent<TubeKitHandShapes>();
            c.grabPoint = "_MainGrip";
            ctx = HandContext.Of(c);
            T.Need(ctx.Ready, "the tool is ready on the gun: " + ctx.Missing);
            return c;
        }

        static TubeKitHandShapes Foregrip(string id, out HandContext ctx)
        {
            var root = Items.Root(id, ItemKind.Attachment);
            var grip = Items.Child(root, "Grip", new Vector3(0f, -0.01f, 0.02f), Quaternion.Euler(340f, 0f, 180f));
            var gp = grip.AddComponent<TubeKitGrabPoint>();
            gp.copyFrom = "SamplePistol";
            gp.copyPoint = "_MainGrip";
            var c = grip.AddComponent<TubeKitHandShapes>();
            ctx = HandContext.Of(c);
            T.Need(ctx.Ready, "the tool is ready on the foregrip: " + ctx.Missing);
            return c;
        }

        static double WorstDeg(HandPose a, HandPose b, bool[] mask = null)
        {
            double d = 0;
            for (int i = 0; i < HandPose.Count; i++)
                if (mask == null || mask[HandJoints.Fingers[i]]) d = Math.Max(d, Q4.Angle(a.Rot[i], b.Rot[i]));
            return d;
        }

        [TkTest]
        static void PasteOnAStateDrawsTheCopiedFingers()
        {
            WithSheet(() =>
            {
                var c = Gun("PoseCopyGun", Quaternion.identity, out var ctx);
                c.SetJoint("TRIGGER_PRESS", false, "index3", Quaternion.Euler(0f, 0f, 25f));
                var copied = HandData.PoseOf(c, ctx.Grip, "TRIGGER_PRESS", false);
                T.Need(copied != null, "TRIGGER_PRESS has a right hand to copy");
                PoseClipboard.Set(copied, false, "TRIGGER_PRESS");
                Selection.activeObject = null;      // another selection: the clipboard stays
                var got = PoseClipboard.Get();
                T.Need(got != null && !got.Left && got.Shape == "TRIGGER_PRESS", "the clipboard keeps the pose, its hand, and its shape after a new selection");
                T.Equal("Paste Pose (TRIGGER_PRESS, right)", PoseClipboard.PasteLabel(got), "the menu's words");

                Undo.IncrementCurrentGroup();
                string line = HandData.PastePose(c, ctx.Grip, "TRIGGER_TOUCH", false, got);
                var drawn = HandData.PoseOf(c, ctx.Grip, "TRIGGER_TOUCH", false);
                var mask = ctx.Grip.MaskOf("TRIGGER_TOUCH");
                double worst = WorstDeg(drawn, copied, mask);
                T.True(worst < 0.01 || line != null, "TRIGGER_TOUCH draws the copied index finger, or says how close: " + worst.ToString("0.000") + " degrees, " + (line ?? "exact"));
                T.True(HandShapes.Own(HandData.Edits(c), "TRIGGER_TOUCH", false), "TRIGGER_TOUCH is own after the paste");
                Undo.PerformUndo();
                T.False(HandShapes.Own(HandData.Edits(c), "TRIGGER_TOUCH", false), "one undo takes the paste back");
            });
        }

        [TkTest]
        static void PasteOnMainAndTheStatesFollow()
        {
            WithSheet(() =>
            {
                var c = Gun("PoseCopyMain", Quaternion.identity, out var ctx);
                c.SetJoint(HandShape.Main, false, "ring2", Quaternion.Euler(0f, 0f, 15f));
                c.Hand(HandShape.Main, false).SetWrist(new Vector3(0.003f, 0f, 0f), Quaternion.Euler(4f, 0f, 0f));
                var copied = HandData.PoseOf(c, ctx.Grip, HandShape.Main, false);
                var c2 = Gun("PoseCopyMain2", Quaternion.identity, out var ctx2);
                Undo.IncrementCurrentGroup();
                string line = HandData.PastePose(c2, ctx2.Grip, HandShape.Main, false, new PoseClipboard.Entry { Pose = copied, Left = false, Shape = HandShape.Main });
                T.True(line == null, "Main takes the copied hand exactly: " + line);
                T.True(WorstDeg(HandData.PoseOf(c2, ctx2.Grip, HandShape.Main, false), copied) < 0.01, "Main draws the copied hand");
                var follows = HandData.PoseOf(c2, ctx2.Grip, "TRIGGER_PRESS", false);
                var follows1 = HandData.PoseOf(c, ctx.Grip, "TRIGGER_PRESS", false);
                T.True(WorstDeg(follows, follows1) < 0.01, "TRIGGER_PRESS, which follows, draws as it does on the gun the pose came from");
            });
        }

        [TkTest]
        static void PasteOnATurnedGripSitsOnTheTargetGrip()
        {
            WithSheet(() =>
            {
                // the source: a foregrip whose grab point is turned over, as the game's is
                var f = Foregrip("PoseCopyForegrip", out var fctx);
                f.SetJoint(HandShape.Main, false, "middle2", Quaternion.Euler(0f, 0f, 12f));
                f.Hand(HandShape.Main, false).SetWrist(new Vector3(0f, 0.004f, 0f), Quaternion.Euler(0f, 6f, 0f));
                var copied = HandData.PoseOf(f, fctx.Grip, HandShape.Main, false);
                // the target: a gun's main grip, turned otherwise in the world
                var g = Gun("PoseCopyTarget", Quaternion.Euler(0f, 90f, 0f), out var gctx);
                string line = HandData.PastePose(g, gctx.Grip, HandShape.Main, false, new PoseClipboard.Entry { Pose = copied, Left = false, Shape = HandShape.Main });
                T.True(line == null, "the gun's Main takes the copied hand exactly: " + line);
                var pasted = HandData.PoseOf(g, gctx.Grip, HandShape.Main, false);
                T.True(WorstDeg(pasted, copied) < 0.01, "in the gun grip's own frame the hand is the copied hand");
                int w = HandJoints.Wrist;
                var onGun = pasted.World(HandContext.Of(g).Place)[w];
                var want = HandContext.Of(g).Place.Then(copied.Pos[w], copied.Rot[w]);
                var onForegrip = copied.World(fctx.Place)[w];
                T.True(V3.Distance(onGun.P, want.P) < 1e-5 && Q4.Angle(onGun.R, want.R) < 0.01, "on the gun the wrist sits on the gun's grip as it sat on the foregrip's");
                T.True(Q4.Angle(onGun.R, onForegrip.R) > 1, "and not turned as the foregrip's grab point is in the world");
            });
        }

        [TkTest]
        static void OtherHandIsRefusedAndResetBothHandsIsOneUndo()
        {
            WithSheet(() =>
            {
                var c = Gun("PoseCopyHands", Quaternion.identity, out var ctx);
                c.SetJoint(HandShape.Main, true, "thumb2", Quaternion.Euler(0f, 10f, 0f));
                var copied = HandData.PoseOf(c, ctx.Grip, HandShape.Main, true);
                string line = HandData.PastePose(c, ctx.Grip, HandShape.Main, false, new PoseClipboard.Entry { Pose = copied, Left = true, Shape = HandShape.Main });
                T.Equal("Paste a left hand's pose on the left hand. Mirror fills the other hand.", line, "a left hand's pose on the right hand is refused");
                T.True(HandData.Read(c, HandShape.Main, false) == null || !HandData.Read(c, HandShape.Main, false).Given, "the right hand is unchanged");

                c.SetJoint("TRIGGER_PRESS", false, "index3", Quaternion.Euler(0f, 0f, 20f));
                c.SetJoint("TRIGGER_PRESS", true, "index3", Quaternion.Euler(0f, 0f, 20f));
                Undo.IncrementCurrentGroup();
                HandData.ResetBoth(c, "TRIGGER_PRESS");
                T.True(c.Find("TRIGGER_PRESS") == null, "Reset Both Hands takes both hands of TRIGGER_PRESS away");
                Undo.PerformUndo();
                T.True(HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", false) && HandShapes.Own(HandData.Edits(c), "TRIGGER_PRESS", true), "one undo brings both hands back");
            });
        }
    }
}
