// The inspector of TubeKit Hand Shapes: the grab point it is for, what is shown, the shapes and states with a preview
// of each blend, the fingers' curl and spread with Wrap, the limits, Mirror, and what each hand changed. The Scene view
// has the handles (HandHandles), and on a gun the trigger pulled for a trigger state (PartPreview).
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [CustomEditor(typeof(TubeKitHandShapes))]
    internal sealed class TubeKitHandShapesEditor : UnityEditor.Editor
    {
        static readonly string[] HandNames = { "Right", "Left", "Both" };
        static readonly string[] SideNames = { "Right", "Left" };
        static readonly string[] BaseNames = { "Game", "Open Hand" };
        string wrapLine;

        void OnEnable()
        {
            Undo.undoRedoPerformed -= Repaint;
            Undo.undoRedoPerformed += Repaint;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= Repaint;
        }

        public override bool RequiresConstantRepaint() => HandRun.Busy || HandTool.StopShowing;

        public override void OnInspectorGUI()
        {
            var c = (TubeKitHandShapes)target;
            if (c == null) return;
            if (targets.Length > 1)
            {
                PartGui.Help("Shape one grab point at a time.");
                return;
            }
            serializedObject.Update();
            var ctx = Ui.Try(() => HandContext.Of(c), null) ?? new HandContext { Shapes = c, Missing = "The hand sheet could not be read.", NeedsRun = true };
            GrabPoint(c, ctx);
            serializedObject.ApplyModifiedProperties();
            Sheet(ctx);
            if (!ctx.Ready)
            {
                Summary(c);
                return;
            }
            bool editable = !EditorUtility.IsPersistent(c);
            if (!editable) PartGui.Help("Open the prefab, or put it in a scene, to shape the hands.");
            View(ctx);
            using (new EditorGUI.DisabledScope(!editable))
            {
                Shapes(ctx);
                Fingers(ctx);
                Joint(ctx);
                Mirror(ctx);
            }
            Summary(c);
        }

        // ------------------------------------------------------------------------------------------------ the grab point
        void GrabPoint(TubeKitHandShapes c, HandContext ctx)
        {
            var p = serializedObject.FindProperty("grabPoint");
            bool template = ctx.Kind != null;
            if (!template && !c.NamesTemplatePoint) return;
            var label = new GUIContent("Grip", p.tooltip);
            if (ctx.ItemSheet == null || ctx.ItemSheet.GrabPoints.Count == 0)
            {
                EditorGUILayout.PropertyField(p, new GUIContent("Grip", p.tooltip));
                return;
            }
            // the item's grab points: by name, by path where two share a name, (root) for the root
            var values = new List<string>();
            var shown = new List<string>();
            var names = new Dictionary<string, int>();
            foreach (var g in ctx.ItemSheet.GrabPoints) names[g.Name] = names.TryGetValue(g.Name, out int n) ? n + 1 : 1;
            foreach (var g in ctx.ItemSheet.GrabPoints)
            {
                string v = g.Path.Length == 0 ? TubeKitHandShapes.RootPoint : names[g.Name] > 1 ? g.Path : g.Name;
                values.Add(v);
                shown.Add((g.MainGrip ? v + " (main grip)" : v).Replace("/", " › "));
            }
            int at = -1;
            var point = HandContext.Find(ctx.ItemSheet, p.stringValue.Trim(), false);
            if (point != null) at = ctx.ItemSheet.GrabPoints.IndexOf(point);
            if (at < 0 && p.stringValue.Trim().Length > 0)
            {
                values.Add(p.stringValue);
                shown.Add(p.stringValue + " (not in " + ctx.ItemId + ")");
                at = values.Count - 1;
            }
            EditorGUI.BeginChangeCheck();
            int pick = EditorGUILayout.Popup(label, at, shown.ToArray());
            if (EditorGUI.EndChangeCheck() && pick >= 0 && values[pick] != p.stringValue)
            {
                // these hand shapes stay their grab point's: a change that would leave poses behind is asked about first
                string to = values[pick];
                var lost = template ? HandMenus.PosesNotOf(c, ctx, to) : new List<string>();
                if (lost.Count == 0) p.stringValue = to;
                else
                {
                    var kind = ctx.Kind;
                    Ui.Later(() => HandMenus.AskChange(c, kind, to, lost));
                }
            }
            if (template) HandMenus.AnotherGripButton(ctx, values, shown);
        }

        // ------------------------------------------------------------------------------------------------ the sheet
        void Sheet(HandContext ctx)
        {
            if (ctx.Missing != null) EditorGUILayout.HelpBox(ctx.Missing, ctx.NeedsRun ? MessageType.Info : MessageType.Warning);
            else if (ctx.Note != null) PartGui.Help(ctx.Note);
            if (HandRun.Busy)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label("Reading: " + HandRun.Progress, Ui.Mini);
                    if (GUILayout.Button("Stop", GUILayout.Width(60f))) HandRun.Cancel();
                }
            }
            else if (HandRun.Result != null) EditorGUILayout.HelpBox(HandRun.Result, MessageType.Warning);
            if (ctx.NeedsRun || HandRun.Busy)
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    HandRun.Button(ctx.RunIds, GUILayout.Width(110f));
                }
        }

        // ------------------------------------------------------------------------------------------------ what is shown
        void View(HandContext ctx)
        {
            EditorGUILayout.Space(4f);
            EditorGUI.BeginChangeCheck();
            int shown = GUILayout.Toolbar((int)HandTool.Shown, HandNames);
            if (EditorGUI.EndChangeCheck()) { HandTool.Shown = (HandsShown)shown; SceneView.RepaintAll(); }

            var ids = new List<string> { HandTool.Worn, HandTool.Bare };
            var names = new List<string> { "Gloves Worn", "Bare Hand" };
            foreach (var m in ctx.Sheet.Models)
            {
                if (m.Bare || m.Worn != null) continue;
                ids.Add(m.Id);
                names.Add(HandSheets.NameOf(m));
            }
            int at = Mathf.Max(0, ids.IndexOf(HandTool.ModelChoice));
            EditorGUI.BeginChangeCheck();
            int pick = EditorGUILayout.Popup(new GUIContent("Model", "The hand model drawn. Gloves Worn: the gloves your hands wear in the game, else the bare hand."), at, names.ToArray());
            if (EditorGUI.EndChangeCheck()) { HandTool.ModelChoice = ids[pick]; SceneView.RepaintAll(); }
            var model = HandSheets.Model(ctx.Sheet, HandTool.ModelFor(ctx.Sheet, HandTool.EditLeft));
            if (model != null && model.Error != null) EditorGUILayout.HelpBox("The model does not read: " + model.Error, MessageType.Warning);

            EditorGUI.BeginChangeCheck();
            bool see = EditorGUILayout.Toggle(new GUIContent("See Through", "Draws the hand clear, so the item shows through it."), HandTool.SeeThrough);
            if (EditorGUI.EndChangeCheck()) { HandTool.SeeThrough = see; SceneView.RepaintAll(); }
            EditorGUI.BeginChangeCheck();
            bool lim = EditorGUILayout.Toggle(new GUIContent("Joint Limits", "Keeps each joint within the way a finger bends. Turn off for an odd grip."), HandTool.Limits);
            if (EditorGUI.EndChangeCheck()) HandTool.Limits = lim;
            if (ctx.Kind is TubeKitFirearm && PartPreview.HasTriggerState(ctx.Grip.BlendIds()))
            {
                EditorGUI.BeginChangeCheck();
                bool pulled = EditorGUILayout.Toggle(new GUIContent("Pulled Trigger", PartPreview.SwitchTip), PartPreview.On);
                if (EditorGUI.EndChangeCheck()) PartPreview.On = pulled;
            }
            if (PalmPreview.Applies(ctx))
            {
                EditorGUI.BeginChangeCheck();
                int palm = EditorGUILayout.Popup(new GUIContent(PalmPreview.Label, PalmPreview.Tip), (int)PalmPreview.Show, PalmPreview.Names);
                if (EditorGUI.EndChangeCheck()) PalmPreview.Show = (PalmShow)palm;
                string why = PalmPreview.Why(ctx);
                if (why != null) PartGui.Help(why);
            }
            else if (PalmPreview.SheetTooOld(ctx)) PartGui.Help(PalmPreview.OldSheet);
            if (HandTool.Shown == HandsShown.Both)
            {
                EditorGUI.BeginChangeCheck();
                int side = EditorGUILayout.Popup(new GUIContent("Sliders Change", "The hand the sliders, Wrap, and Mirror change. The handles change the hand they are on."), HandTool.EditLeft ? 1 : 0, SideNames);
                if (EditorGUI.EndChangeCheck()) HandTool.EditLeft = side == 1;
            }
        }

        // ------------------------------------------------------------------------------------------------ the shapes
        void Shapes(HandContext ctx)
        {
            var c = ctx.Shapes;
            bool left = HandTool.EditLeft;
            string editing = HandTool.Editing(c);
            var ids = ctx.Grip.BlendIds();
            if (editing != HandShape.Main && !ids.Contains(editing)) { HandTool.SetEditing(c, HandShape.Main); editing = HandShape.Main; }

            EditorGUILayout.Space(6f);
            GUILayout.Label(new GUIContent("Shapes", "The handles and sliders change the shape marked. Each state's slider previews the mix the game makes as the item's scripts set it."), Ui.Header);
            var names = new List<string> { "Main" };
            names.AddRange(ids);
            float nameWidth = ShapeRowLayout.NameWidth(names, ShapeRowLayout.Measure);
            {
                var main = c.Find(HandShape.Main);
                var h = main != null ? main.Hand(left) : null;
                var rr = Row(nameWidth, false, out var row);
                bool marked = EditorGUI.ToggleLeft(ShapeRowLayout.At(rr.Name, row), new GUIContent("Main", "The hand when no state is set."), editing == HandShape.Main);
                if (marked && editing != HandShape.Main) HandTool.SetEditing(c, HandShape.Main);
                int b = h != null && h.given && h.baseShape == HandBase.Rest ? 1 : 0;
                EditorGUI.BeginChangeCheck();
                b = EditorGUI.Popup(ShapeRowLayout.At(rr.Middle, row), b, BaseNames);
                if (EditorGUI.EndChangeCheck()) HandData.SetBase(c, HandShape.Main, left, b == 1);
                using (new EditorGUI.DisabledScope(h == null || !h.given))
                    if (GUI.Button(ShapeRowLayout.At(rr.Button, row), new GUIContent("Reset", "Removes Main's changes for the " + HandData.Side(left) + " hand: the game's main shape.")))
                        Ui.Later(() => HandData.Drop(c, HandShape.Main, left));
                Options(ctx, HandShape.Main, ShapeRowLayout.At(rr.Name, row), ShapeRowLayout.At(rr.Menu, row));
            }
            GripMove.Gui(ctx, left);
            if (pasteLine != null) PartGui.Help(pasteLine);
            if (ids.Count == 0) return;
            var edits = HandData.Edits(c);
            foreach (var id in ids)
            {
                var rr = Row(nameWidth, true, out var row);
                string mask = MaskWords(ctx.Grip.MaskOf(id));
                bool marked = EditorGUI.ToggleLeft(ShapeRowLayout.At(rr.Name, row), new GUIContent(id, mask.Length > 0 ? id + ". " + mask : id), editing == id);
                if (marked && editing != id) HandTool.SetEditing(c, id);
                EditorGUI.BeginChangeCheck();
                float v = EditorGUI.Slider(ShapeRowLayout.At(rr.Middle, row), HandTool.Preview(c, id), 0f, 1f);
                if (EditorGUI.EndChangeCheck()) HandTool.SetPreview(c, id, v);
                bool own = HandShapes.Own(edits, id, left);
                var mainHand = edits(HandShape.Main, left);
                bool follows = !own && mainHand != null && mainHand.Given && !mainHand.Rest;
                GUI.Label(ShapeRowLayout.At(rr.Mark, row), own ? new GUIContent("own", "This state has changes of its own.")
                                    : follows ? new GUIContent("follows", "This state takes the main shape's changes.")
                                              : new GUIContent("game's", "This state is the game's: the main shape has no changes it takes."), Ui.Mini);
                if (own)
                {
                    if (GUI.Button(ShapeRowLayout.At(rr.Button, row), new GUIContent("Reset", "Removes this state's own pose for the " + HandData.Side(left) + " hand: it follows Main again.")))
                        Ui.Later(() => HandData.Drop(c, id, left));
                }
                else if (GUI.Button(ShapeRowLayout.At(rr.Button, row), new GUIContent("Own", "Gives this state changes of its own, starting from what is drawn.")))
                    Ui.Later(() => HandData.Own(c, ctx.Grip, id, left));
                Options(ctx, id, ShapeRowLayout.At(rr.Name, row), ShapeRowLayout.At(rr.Menu, row));
            }
            // why the gun's own trigger is not drawn pulled, while a trigger state is shown
            var pulledPlan = Ui.Try(() => PartPreview.For(ctx), null);
            if (pulledPlan != null && pulledPlan.Why != null) PartGui.Help(pulledPlan.Why);
            if (editing != HandShape.Main)
            {
                string moves = MaskWords(ctx.Grip.MaskOf(editing));
                if (moves.Length > 0) PartGui.Help(editing + " " + moves.Substring(0, 1).ToLowerInvariant() + moves.Substring(1));
                SameAsMain(ctx, editing);
            }
            else sameLine = null;
        }

        // ------------------------------------------------------------------------------------------------ a shape's row
        /// <summary>One row of Shapes, laid out by ShapeRowLayout in the inspector's width.</summary>
        static ShapeRowRects Row(float nameWidth, bool withMark, out Rect row)
        {
            // the height is decided before the layout knows the row's width: from the inspector's width, the same in every
            // event, so the layout and the drawing agree. The drawing then fits the row's real width, on as many lines
            float line = EditorGUIUtility.singleLineHeight;
            var guess = ShapeRowLayout.Rects(EditorGUIUtility.currentViewWidth - InspectorMargin, nameWidth, withMark, line);
            row = GUILayoutUtility.GetRect(10f, guess.Height + 2f, GUILayout.ExpandWidth(true));
            row.height = guess.Height;
            if (Event.current.type == EventType.Layout || row.width < 10f) return guess;
            var rr = ShapeRowLayout.Rects(row.width, nameWidth, withMark, line);
            return rr.Lines == guess.Lines ? rr : guess;
        }

        internal const string MenuTip = "Copy Pose, Paste Pose, and Reset Both Hands.";
        /// <summary>The inspector's padding and scroll bar beside a row.</summary>
        const float InspectorMargin = 24f;
        string pasteLine;

        /// <summary>The options button at the row's end, and a right-click on the name, open the shape's menu.</summary>
        void Options(HandContext ctx, string shapeId, Rect name, Rect button)
        {
            var e = Event.current;
            bool open = GUI.Button(button, new GUIContent(EditorGUIUtility.IconContent("_Menu").image, MenuTip), EditorStyles.iconButton);
            if (!open && e.type == EventType.ContextClick && name.Contains(e.mousePosition)) { open = true; e.Use(); }
            if (!open) return;
            Menu(ctx, shapeId, HandTool.EditLeft, s => pasteLine = s).ShowAsContext();
        }

        /// <summary>A shape's menu: Copy Pose, Paste Pose (the clipboard's shape and hand), and Reset Both Hands.</summary>
        internal static GenericMenu Menu(HandContext ctx, string shapeId, bool left, Action<string> said)
        {
            var c = ctx.Shapes;
            var grip = ctx.Grip;
            var m = new GenericMenu();
            var pose = HandData.PoseOf(c, grip, shapeId, left);
            if (pose != null) m.AddItem(new GUIContent("Copy Pose"), false, () => { PoseClipboard.Set(pose, left, shapeId); said(null); });
            else m.AddDisabledItem(new GUIContent("Copy Pose"));
            var copied = PoseClipboard.Get();
            if (copied != null && copied.Left == left)
                m.AddItem(new GUIContent(PoseClipboard.PasteLabel(copied)), false, () => { said(HandData.PastePose(c, grip, shapeId, left, PoseClipboard.Get())); SceneView.RepaintAll(); });
            else m.AddDisabledItem(new GUIContent(PoseClipboard.PasteLabel(copied)));
            var shape = c.Find(shapeId);
            bool any = shape != null && ((shape.left != null && shape.left.given) || (shape.right != null && shape.right.given));
            if (any) m.AddItem(new GUIContent("Reset Both Hands"), false, () => { HandData.ResetBoth(c, shapeId); said(null); SceneView.RepaintAll(); });
            else m.AddDisabledItem(new GUIContent("Reset Both Hands"));
            return m;
        }

        // ------------------------------------------------------------------------------------------------ same as main
        internal const string SameHelp = "For a control your item does not have, Same as Main keeps the hand still when the game plays this state.";
        string sameLine;

        /// <summary>The hands Same as Main changes: those shown.</summary>
        internal static List<bool> ShownHands() =>
            HandTool.Shown == HandsShown.Both ? new List<bool> { false, true } : new List<bool> { HandTool.Shown == HandsShown.Left };

        void SameAsMain(HandContext ctx, string id)
        {
            var c = ctx.Shapes;
            var grip = ctx.Grip;
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(SameHelp, Ui.Mini);
                if (GUILayout.Button(new GUIContent("Same as Main", "Gives this state its own shape, equal to the main shape on the fingers it moves, for the hands shown. Reset makes it follow again."), GUILayout.Width(100f)))
                    Ui.Later(() => sameLine = HandData.SameAsMain(c, grip, id, ShownHands()));
            }
            if (!string.IsNullOrEmpty(sameLine)) PartGui.Help(sameLine);
        }

        /// <summary>"Moves the index finger." for a mask, "" for none.</summary>
        static string MaskWords(bool[] mask)
        {
            if (mask == null) return "";
            var parts = new List<string>();
            for (int i = 0; i < mask.Length; i++)
                if (mask[i]) parts.Add(i == 0 ? "the palm and wrist" : i == 1 ? "the thumb" : "the " + HandJoints.FingerNames[i] + " finger");
            if (parts.Count == 0) return "Moves nothing.";
            return "Moves " + ListFields.Join(parts) + ".";
        }

        // ------------------------------------------------------------------------------------------------ the fingers
        void Fingers(HandContext ctx)
        {
            bool left = HandTool.EditLeft;
            var pose = HandTool.Drawn(ctx, left);
            var rest = ctx.Grip.Rest(left);
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Fingers", Ui.Header, GUILayout.Width(60f));
                GUILayout.Label("Curl", Ui.Mini);
                GUILayout.Label("Spread", Ui.Mini);
                GUILayout.Space(60f);
            }
            foreach (var f in HandFinger.All)
            {
                using (new EditorGUI.DisabledScope(!HandTool.CanTurn(ctx, f.Chain[0])))
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(f.Name, GUILayout.Width(60f));
                    EditorGUI.BeginChangeCheck();
                    float curl = Slider("curl/" + f.Name, (float)HandSolve.Curl(pose, rest, f, left), -0.3f, 1.2f);
                    if (EditorGUI.EndChangeCheck()) HandTool.SetCurl(ctx, left, f, curl);
                    EditorGUI.BeginChangeCheck();
                    float spread = Slider("spread/" + f.Name, (float)HandSolve.Spread(pose, rest, f, left), -25f, 35f);
                    if (EditorGUI.EndChangeCheck()) HandTool.SetSpread(ctx, left, f, spread);
                    if (GUILayout.Button(new GUIContent("Wrap", "Closes the finger until it touches the item's model."), GUILayout.Width(56f)))
                    {
                        var finger = f;
                        Ui.Later(() => wrapLine = HandTool.Wrap(ctx, left, finger));
                    }
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("Hand", GUILayout.Width(60f));
                EditorGUI.BeginChangeCheck();
                float curl = Slider("curl/hand", (float)HandSolve.HandCurl(pose, rest, left), -0.3f, 1.2f);
                if (EditorGUI.EndChangeCheck()) HandTool.SetHandCurl(ctx, left, curl);
                EditorGUI.BeginChangeCheck();
                float spread = Slider("spread/hand", (float)HandSolve.HandSpread(pose, rest, left), -25f, 35f);
                if (EditorGUI.EndChangeCheck()) HandTool.SetHandSpread(ctx, left, spread);
                if (GUILayout.Button(new GUIContent("Wrap", "Closes every finger until it touches the item's model."), GUILayout.Width(56f)))
                    Ui.Later(() => wrapLine = HandTool.Wrap(ctx, left, null));
            }
            if (!string.IsNullOrEmpty(wrapLine)) PartGui.Help(wrapLine);
            if (HandTool.StopShowing) PartGui.Help("Held by the " + HandTool.Stopped + ". Turn Joint Limits off for an odd grip.");
        }

        // each slider's last value under the mouse in a drag, so Shift can take a tenth of each step
        static readonly Dictionary<string, float> sliderWas = new Dictionary<string, float>();

        static float Slider(string key, float v, float lo, float hi)
        {
            var r = GUILayoutUtility.GetRect(60f, 4000f, EditorGUIUtility.singleLineHeight, EditorGUIUtility.singleLineHeight);
            float shown = Mathf.Clamp(v, lo, hi);
            if (GUIUtility.hotControl == 0 || !sliderWas.ContainsKey(key)) sliderWas[key] = shown;
            float got = GUI.HorizontalSlider(new Rect(r.x, r.y + 2f, r.width, r.height - 2f), shown, lo, hi);
            if (got == shown) return v;
            float step = got - sliderWas[key];
            sliderWas[key] = got;
            return v + step * (float)HandHandles.Slow;
        }

        // ------------------------------------------------------------------------------------------------ the picked joint
        /// <summary>The joint picked in the Scene view: its flex, spread, and twist against the rest shape, typed.</summary>
        void Joint(HandContext ctx)
        {
            if (!HandHandles.PickedJoint(out int j, out bool left)) return;
            var pose = HandTool.Drawn(ctx, left);
            HandSolve.GetAngles(pose, ctx.Grip.Rest(left), j, left, out double flex, out double spread, out double twist);
            EditorGUILayout.Space(6f);
            GUILayout.Label(new GUIContent(HandJoints.Names[j] + (left ? ", left" : ", right"),
                "Degrees against the open hand. Flex closes the joint, spread turns it sideways, twist turns it along the bone."), Ui.Header);
            EditorGUI.BeginChangeCheck();
            double f = EditorGUILayout.DelayedDoubleField("Flex", Math.Round(flex, 2));
            double s = EditorGUILayout.DelayedDoubleField("Spread", Math.Round(spread, 2));
            double t = EditorGUILayout.DelayedDoubleField("Twist", Math.Round(twist, 2));
            if (EditorGUI.EndChangeCheck())
            {
                // a field left as it was keeps its exact angle
                if (f == Math.Round(flex, 2)) f = flex;
                if (s == Math.Round(spread, 2)) s = spread;
                if (t == Math.Round(twist, 2)) t = twist;
                HandTool.SetAngles(ctx, left, j, f, s, t);
            }
        }

        // ------------------------------------------------------------------------------------------------ mirror
        void Mirror(HandContext ctx)
        {
            bool left = HandTool.EditLeft;
            string other = left ? "Right" : "Left";
            EditorGUILayout.Space(6f);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Mirror to " + other, "Fills the " + other.ToLowerInvariant() + " hand of this shape from the " + (left ? "left" : "right") + " by the game's mirror rule.")))
                    Ui.Later(() => HandTool.Mirror(ctx, !left, false));
                if (GUILayout.Button(new GUIContent("Mirror All to " + other, "The same for every shape of the grab point.")))
                    Ui.Later(() => HandTool.Mirror(ctx, !left, true));
            }
        }

        // ------------------------------------------------------------------------------------------------ the changes
        static void Summary(TubeKitHandShapes c)
        {
            if (c.shapes == null || c.shapes.Count == 0) return;
            EditorGUILayout.Space(6f);
            GUILayout.Label("Changes", Ui.Header);
            foreach (var s in c.shapes)
            {
                if (s == null) continue;
                bool main = s.IsMain;
                PartGui.Help((main ? "Main" : s.shape) + ". Right: " + HandData.Words(s.right, main) + ". Left: " + HandData.Words(s.left, main) + ".");
            }
        }
    }
}
