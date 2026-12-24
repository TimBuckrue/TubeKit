// The pulled trigger of the hand tool (Editor\Hands\PartPreview.cs) on the sample sheets (tests\sheets\vectors, made-up
// numbers, nothing of the game): the trigger's motion is worked out as the game works it out, a node bound to the
// trigger goes where the template's trigger goes, a trigger node with its own motion moves by that instead, the preview is on only while a trigger press state is previewed or
// marked, nothing of the author's objects is changed by it, and a sheet older than motions says to make the sheets again.
using System;
using System.Collections.Generic;
using System.IO;
using TubeKit.Backend;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class PartPreviewTests
    {
        static string Repo(params string[] parts)
        {
            var all = new List<string> { Ctx.ProjectFolder, "..", ".." };
            all.AddRange(parts);
            return Path.GetFullPath(Path.Combine(all.ToArray()));
        }

        /// <summary>Runs body with the sample template and hand sheets and the switch on, and puts all three back.</summary>
        static void WithSamples(Action body)
        {
            string sheets = TemplateSheets.FolderOverride, hands = HandSheets.FolderOverride;
            bool on = PartPreview.On;
            TemplateSheets.FolderOverride = Repo("tests", "sheets", "vectors");
            HandSheets.FolderOverride = Repo("tests", "hands", "vectors");
            PartPreview.On = true;
            try { body(); }
            finally
            {
                PartPreview.ShowAll();
                TemplateSheets.FolderOverride = sheets;
                HandSheets.FolderOverride = hands;
                PartPreview.On = on;
            }
        }

        /// <summary>
        /// A gun on the sample pistol, turned and moved off the origin: a frame, a trigger blade bound by role 40 mm below
        /// the template trigger's pivot, and hand shapes of the main grip.
        /// </summary>
        static GameObject Gun(string id, string template, out TubeKitPart trigger, out TubeKitHandShapes hands)
        {
            var root = Items.Root(id);
            root.AddComponent<TubeKitFirearm>().template = template;
            root.transform.position = new Vector3(1f, 2f, 3f);
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var frame = Items.Prim(root, PrimitiveType.Cube, "Frame", Mats.Plain("Frame_" + id, Color.gray), new Vector3(0f, -0.02f, 0.01f), null, new Vector3(0.03f, 0.04f, 0.18f));
            frame.AddComponent<TubeKitPart>().role = PartRole.Frame;
            var blade = Items.Prim(root, PrimitiveType.Cube, "Trigger", Mats.Plain("Trigger_" + id, Color.red), new Vector3(0f, -0.05f, -0.005f), null, Vector3.one * 0.004f);
            trigger = blade.AddComponent<TubeKitPart>();
            trigger.role = PartRole.Trigger;
            hands = Items.Child(root, "Hands _MainGrip").AddComponent<TubeKitHandShapes>();
            hands.grabPoint = "_MainGrip";
            return root;
        }

        static TemplateSheet Sheet(string id) => T.Need(TemplateSheets.Get(id, "firearm"), "the sheet of " + id);

        static void Near(Vector3 want, Vector3 got, float tol, string what) =>
            T.True((want - got).magnitude <= tol, what + ": " + want.ToString("F5") + " against " + got.ToString("F5"));

        // ------------------------------------------------------------------------------------------ the pulled pose
        [TkTest]
        static void PulledPoseFromTheSampleSheet()
        {
            WithSamples(() =>
            {
                var root = Gun("PulledGun", "SamplePistol", out var trigger, out _);
                try
                {
                    var sheet = Sheet("SamplePistol");
                    var motions = T.Need(sheet.Firearm.MotionsOf("trigger"), "the sample's trigger motions");
                    T.Equal(2, motions.Count, "a turn of the trigger and a slide of its safety");
                    // 20 degrees about x at the end, 2 at a quarter: a straight line from 0 to the point and from it to the end
                    var turn = motions[0];
                    Near(Vector3.zero, PartPreview.ValueAt(turn, 0f), 1e-5f, "at rest");
                    Near(new Vector3(1f, 0f, 0f), PartPreview.ValueAt(turn, 0.125f), 1e-4f, "half way to the point");
                    Near(new Vector3(2f, 0f, 0f), PartPreview.ValueAt(turn, 0.25f), 1e-4f, "at the point");
                    Near(new Vector3(8f, 0f, 0f), PartPreview.ValueAt(turn, 0.5f), 1e-4f, "a third of the way from the point to the end");
                    Near(new Vector3(20f, 0f, 0f), PartPreview.ValueAt(turn, 1f), 1e-4f, "pulled through");
                    Near(new Vector3(0f, 0f, -0.001f), PartPreview.ValueAt(motions[1], 0.5f), 1e-6f, "a motion with no points goes straight to its end");

                    var gun = root.GetComponent<TubeKitFirearm>();
                    var plan = PartPreview.Plan(gun, sheet, 1f);
                    T.True(plan.Why == null, "nothing is missing: " + plan.Why);
                    T.Equal(1, plan.Nodes.Count, "the trigger node moves, the frame does not");
                    T.True(plan.Nodes.Count == 1 && plan.Nodes[0].Key == trigger, "the node bound to the trigger");
                    T.True(plan.Template.ContainsKey("Trigger") && plan.Template.ContainsKey("Trigger/Safety") && !plan.Template.ContainsKey("Frame"),
                           "the template's trigger and what is under it move");

                    // the template's trigger pivot is at (0, -0.01, -0.005) and turns about its own x, which is the root's x:
                    // the blade 40 mm below turns 20 degrees about that line, in the gun's frame
                    var pivot = new Vector3(0f, -0.01f, -0.005f);
                    var blade = new Vector3(0f, -0.05f, -0.005f);
                    var wantLocal = pivot + Quaternion.Euler(20f, 0f, 0f) * (blade - pivot);
                    var want = root.transform.TransformPoint(wantLocal);
                    Near(want, plan.Nodes[0].Value.MultiplyPoint3x4(trigger.transform.position), 1e-5f, "the blade pulled, in the world");
                    T.True(Quaternion.Angle(Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(20f, 0f, 0f), plan.Nodes[0].Value.rotation * trigger.transform.rotation) < 0.01f,
                           "the blade turned with it");
                    // half the travel: the motion's value at 0.5, 8 degrees
                    var half = PartPreview.Plan(gun, sheet, 0.5f);
                    var wantHalf = root.transform.TransformPoint(pivot + Quaternion.Euler(8f, 0f, 0f) * (blade - pivot));
                    Near(wantHalf, half.Nodes[0].Value.MultiplyPoint3x4(trigger.transform.position), 1e-5f, "the blade at half the travel");
                    // the safety under the trigger slides 2 mm back along the trigger's own z, then turns with the trigger
                    var safety = sheet.ObjectAt("Trigger/Safety");
                    var safetyAt = SheetMath.V(safety.Pos);
                    var slid = safetyAt + Quaternion.Euler(30f, 0f, 0f) * new Vector3(0f, 0f, -0.002f);
                    var wantSafety = pivot + Quaternion.Euler(20f, 0f, 0f) * (slid - pivot);
                    Near(wantSafety, plan.Template["Trigger/Safety"].MultiplyPoint3x4(safetyAt), 1e-5f, "the trigger's safety slides and turns with it");

                    // with Pivot on, the template's trigger turns about the node's own origin: the blade only turns
                    trigger.pivot = true;
                    var own = PartPreview.Plan(gun, sheet, 1f);
                    Near(trigger.transform.position, own.Nodes[0].Value.MultiplyPoint3x4(trigger.transform.position), 1e-5f, "with Pivot on the blade turns in place");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            });
        }

        // ------------------------------------------------------------------------------------------ when it is on
        [TkTest]
        static void OnOnlyWhileATriggerPressStateIsShown()
        {
            WithSamples(() =>
            {
                var root = Gun("PreviewGun", "SamplePistol", out _, out var hands);
                try
                {
                    var ctx = HandContext.Of(hands);
                    T.Need(ctx.Ready, "the tool is ready on the gun: " + (ctx.Missing ?? ctx.Note));
                    var ids = ctx.Grip.BlendIds();
                    T.True(ids.Contains("TRIGGER_PRESS") && ids.Contains("TRIGGER_TOUCH"), "the sample's main grip has both trigger states");
                    T.True(PartPreview.HasTriggerState(ids), "the switch is shown for this grab point");
                    HandTool.ClearPreviews(hands);
                    HandTool.SetEditing(hands, HandShape.Main);
                    T.True(PartPreview.For(ctx) == null, "nothing previewed: off");
                    HandTool.SetPreview(hands, "TRIGGER_TOUCH", 1f);
                    T.True(PartPreview.For(ctx) == null, "the finger on the trigger at rest: off");
                    HandTool.SetPreview(hands, "TRIGGER_PRESS", 0.4f);
                    var plan = PartPreview.For(ctx);
                    T.True(plan != null && Mathf.Abs(plan.Amount - 0.4f) < 1e-6f, "TRIGGER_PRESS previewed at 0.4: the trigger at 0.4 of its travel");
                    T.True(plan != null && plan.Nodes.Count == 1, "the gun's trigger node is drawn moved");
                    HandTool.SetPreview(hands, "TRIGGER_PRESS", 0f);
                    T.True(PartPreview.For(ctx) == null, "the slider back down: off");
                    HandTool.SetEditing(hands, "TRIGGER_PRESS");
                    plan = PartPreview.For(ctx);
                    T.True(plan != null && plan.Amount == 1f, "TRIGGER_PRESS marked for shaping: pulled through");
                    T.True(PartPreview.TemplateFor(root.GetComponent<TubeKitFirearm>()) == null, "the template's drawing moves only for the selected hand shapes");
                    PartPreview.On = false;
                    T.True(PartPreview.For(ctx) == null, "the switch off: off");
                    PartPreview.On = true;
                    HandTool.SetEditing(hands, "TRIGGER_TOUCH");
                    T.True(PartPreview.For(ctx) == null, "TRIGGER_TOUCH marked: the trigger stays at rest");

                    // a prop's grab point that copies the pistol's grip has no trigger of its own to draw
                    var prop = Items.Root("PreviewProp");
                    try
                    {
                        var gp = Items.Child(prop, "Grip").AddComponent<TubeKitGrabPoint>();
                        gp.copyFrom = "SamplePistol";
                        gp.copyPoint = "_MainGrip";
                        var ph = gp.gameObject.AddComponent<TubeKitHandShapes>();
                        var pctx = HandContext.Of(ph);
                        T.Need(pctx.Ready, "the tool is ready on the prop: " + (pctx.Missing ?? pctx.Note));
                        HandTool.SetEditing(ph, "TRIGGER_PRESS");
                        T.True(PartPreview.For(pctx) == null, "a prop: nothing to pull");
                        HandTool.SetEditing(ph, HandShape.Main);
                    }
                    finally { UnityEngine.Object.DestroyImmediate(prop); }
                }
                finally
                {
                    HandTool.ClearPreviews(hands);
                    HandTool.SetEditing(hands, HandShape.Main);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            });
        }

        // ------------------------------------------------------------------------------------------ nothing changes
        struct Was
        {
            internal Vector3 Pos, Scale;
            internal Quaternion Rot;
            internal Transform Parent;
            internal int Index;
        }

        static Dictionary<Transform, Was> Snapshot(GameObject root)
        {
            var d = new Dictionary<Transform, Was>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                d[t] = new Was { Pos = t.localPosition, Rot = t.localRotation, Scale = t.localScale, Parent = t.parent, Index = t.GetSiblingIndex() };
            return d;
        }

        [TkTest]
        static void NothingOfTheAuthorsChanges()
        {
            WithSamples(() =>
            {
                var root = Gun("UntouchedGun", "SamplePistol", out var trigger, out var hands);
                try
                {
                    var before = Snapshot(root);
                    var renderers = root.GetComponentsInChildren<MeshRenderer>(true);
                    var ctx = HandContext.Of(hands);
                    T.Need(ctx.Ready, "the tool is ready on the gun: " + (ctx.Missing ?? ctx.Note));
                    HandTool.SetEditing(hands, "TRIGGER_PRESS");
                    var plan = T.Need(PartPreview.For(ctx), "the preview is on while TRIGGER_PRESS is marked");

                    // the resting blade off for one picture, and back
                    var drawn = PartPreview.Renderers(plan);
                    var blade = trigger.GetComponent<MeshRenderer>();
                    T.True(drawn.Count == 1 && drawn[0] == blade, "the blade is drawn in its place, the frame is not");
                    PartPreview.HideResting(drawn);
                    T.True(blade.forceRenderingOff && PartPreview.Hiding, "the resting blade is off while its view draws");
                    PartPreview.ShowAll();
                    T.False(blade.forceRenderingOff || PartPreview.Hiding, "and back on after");
                    // a renderer switched off by something else stays as it was
                    blade.forceRenderingOff = true;
                    PartPreview.HideResting(drawn);
                    PartPreview.ShowAll();
                    T.True(blade.forceRenderingOff, "a renderer off before the preview stays off");
                    blade.forceRenderingOff = false;

                    // Wrap and the fingertip snap close on the pulled blade, not the resting one
                    var surface = HandTool.ItemSurfaceOf(ctx, out _);
                    var move = plan.Nodes[0].Value;
                    var restAt = trigger.transform.position;
                    var pulledAt = move.MultiplyPoint3x4(restAt);
                    T.True((pulledAt - restAt).magnitude > 0.008f, "the blade moves more than its own size");
                    var across = root.transform.right * 0.05f;
                    T.True(surface.Crosses(HandContext.V(pulledAt - across), HandContext.V(pulledAt + across)), "a line through the pulled blade meets the surface");
                    T.False(surface.Crosses(HandContext.V(restAt - across), HandContext.V(restAt + across)), "a line through the resting blade does not");

                    // the template's drawing and the plan again: still nothing moved
                    PartPreview.Plan(root.GetComponent<TubeKitFirearm>(), Sheet("SamplePistol"), 0.7f);
                    var after = Snapshot(root);
                    T.Equal(before.Count, after.Count, "no object added or taken away");
                    foreach (var kv in before)
                    {
                        T.True(after.TryGetValue(kv.Key, out var now), kv.Key.name + " is still there");
                        T.True(now.Pos == kv.Value.Pos && now.Rot == kv.Value.Rot && now.Scale == kv.Value.Scale, kv.Key.name + ": the same place, turn, and scale");
                        T.True(now.Parent == kv.Value.Parent && now.Index == kv.Value.Index, kv.Key.name + ": the same parent and order");
                    }
                    foreach (var r in renderers) T.True(r.enabled && !r.forceRenderingOff, r.name + ": still drawn");
                }
                finally
                {
                    HandTool.SetEditing(hands, HandShape.Main);
                    UnityEngine.Object.DestroyImmediate(root);
                }
            });
        }

        // ------------------------------------------------------------------------------------------ own motion
        [TkTest]
        static void ATriggerWithItsOwnMotionMovesByIt()
        {
            WithSamples(() =>
            {
                var root = Gun("OwnMotionGun", "SamplePistol", out var trigger, out _);
                try
                {
                    var gun = root.GetComponent<TubeKitFirearm>();
                    var sheet = Sheet("SamplePistol");
                    var restAt = trigger.transform.position;
                    var restRot = trigger.transform.rotation;
                    var before = Snapshot(root);

                    // a turn about the node's own x from 2 degrees at rest to 12 pulled: 7 at half the travel, in place
                    trigger.ownMotion = true;
                    trigger.motionType = PartMotionType.Rotation;
                    trigger.motionAxis = PartMotionAxis.X;
                    trigger.motionAt = new[] { 2f, 12f, 0f, 0f };
                    var half = PartPreview.Plan(gun, sheet, 0.5f);
                    T.True(half.Why == null, "nothing is missing: " + half.Why);
                    T.True(half.Nodes.Count == 1 && half.Nodes[0].Key == trigger, "the trigger node moves, once");
                    Near(restAt, half.Nodes[0].Value.MultiplyPoint3x4(restAt), 1e-5f, "a turn of its own keeps the blade's origin, not the template's pivot");
                    T.True(Quaternion.Angle(restRot * Quaternion.AngleAxis(7f, Vector3.right), half.Nodes[0].Value.rotation * restRot) < 0.01f,
                           "turned 7 degrees about its own x");
                    var full = PartPreview.Plan(gun, sheet, 1f);
                    T.True(Quaternion.Angle(restRot * Quaternion.AngleAxis(12f, Vector3.right), full.Nodes[0].Value.rotation * restRot) < 0.01f,
                           "pulled through: its Pulled value");
                    T.True(full.Template.ContainsKey("Trigger"), "the template's own trigger is still drawn by the sheet");

                    // a move along the node's own z, with the blade turned in the gun: along the turned axis, in meters
                    trigger.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
                    trigger.motionType = PartMotionType.Linear;
                    trigger.motionAxis = PartMotionAxis.Z;
                    trigger.motionAt = new[] { 0f, -0.004f, 0f, 0f };
                    var local = trigger.transform.localPosition;
                    var slid = PartPreview.Plan(gun, sheet, 0.5f);
                    var want = root.transform.TransformPoint(local + Quaternion.Euler(0f, 30f, 0f) * new Vector3(0f, 0f, -0.002f));
                    Near(want, slid.Nodes[0].Value.MultiplyPoint3x4(trigger.transform.position), 1e-6f, "2 mm back along its own z at half the travel");
                    T.True(Quaternion.Angle(trigger.transform.rotation, slid.Nodes[0].Value.rotation * trigger.transform.rotation) < 0.01f, "a move does not turn it");
                    trigger.transform.localRotation = Quaternion.identity;

                    // its own motion needs no sheet
                    var noSheet = PartPreview.Plan(gun, null, 1f);
                    T.True(noSheet.Why == null && noSheet.Nodes.Count == 1 && noSheet.Template.Count == 0, "drawn without a sheet, and no template object moves");

                    // own motion on another role is not the trigger's: the trigger node goes back to the template's motion
                    trigger.role = PartRole.Hammer;
                    T.True(PartPreview.Plan(gun, null, 1f).Nodes.Count == 0, "a hammer's own motion is not drawn for the trigger");
                    trigger.role = PartRole.Trigger;

                    // Own Motion off: the template's motion, as before
                    trigger.ownMotion = false;
                    var templ = PartPreview.Plan(gun, sheet, 1f);
                    var pivot = new Vector3(0f, -0.01f, -0.005f);
                    var blade = new Vector3(0f, -0.05f, -0.005f);
                    Near(root.transform.TransformPoint(pivot + Quaternion.Euler(20f, 0f, 0f) * (blade - pivot)),
                         templ.Nodes[0].Value.MultiplyPoint3x4(trigger.transform.position), 1e-5f, "off: the blade turns about the template's pivot");
                    T.Equal(PartPreview.NoSheet, PartPreview.Plan(gun, null, 1f).Why, "off and no sheet: the line says Make Sheets reads it");

                    var after = Snapshot(root);
                    foreach (var kv in before)
                    {
                        T.True(after.TryGetValue(kv.Key, out var now), kv.Key.name + " is still there");
                        T.True(now.Pos == kv.Value.Pos && now.Rot == kv.Value.Rot && now.Scale == kv.Value.Scale, kv.Key.name + ": the same place, turn, and scale");
                    }
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            });
        }

        // ------------------------------------------------------------------------------------------ older sheets
        [TkTest]
        static void AnOldSheetSaysToMakeTheSheetsAgain()
        {
            WithSamples(() =>
            {
                var root = Gun("OldSheetGun", "SampleBoltRifle", out _, out _);
                try
                {
                    var gun = root.GetComponent<TubeKitFirearm>();
                    var old = Sheet("SampleBoltRifle");
                    T.True(old.Firearm.Motions == null, "the bolt rifle's sample is a sheet of an older TubeKit");
                    var plan = PartPreview.Plan(gun, old, 1f);
                    T.Equal(PartPreview.OldSheet, plan.Why, "an older sheet says so");
                    T.True(plan.Why.Contains("Make Sheets again"), "and to make the sheets again");
                    T.True(plan.Nodes.Count == 0 && plan.Template.Count == 0, "and nothing is drawn moved");
                    T.Equal(PartPreview.NoSheet, PartPreview.Plan(gun, null, 1f).Why, "no sheet says Make Sheets reads it");

                    // a sheet whose trigger does not move
                    var still = T.Need(TemplateSheetReader.ReadFile(Repo("tests", "sheets", "vectors", "SamplePistol.template.json")).Sheet, "a copy of the pistol's sheet");
                    still.Firearm.Motions = new List<KeyValuePair<string, List<TemplateSheetMotion>>>
                        { new KeyValuePair<string, List<TemplateSheetMotion>>("trigger", new List<TemplateSheetMotion>()) };
                    T.Equal(PartPreview.NoMotion, PartPreview.Plan(gun, still, 1f).Why, "a trigger with no motion says so");
                    // a gun with no node on the trigger: the template's trigger still moves, and the line says why the gun's does not
                    UnityEngine.Object.DestroyImmediate(root.transform.Find("Trigger").GetComponent<TubeKitPart>());
                    var bare = PartPreview.Plan(gun, Sheet("SamplePistol"), 1f);
                    T.Equal(PartPreview.NoNode, bare.Why, "no node bound to the trigger says so");
                    T.True(bare.Template.ContainsKey("Trigger"), "the template's trigger is still drawn pulled");
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            });
        }
    }
}
