// Preview Rounds on TubeKit Magazine: while the magazine is selected or its prefab is open, the Scene view draws every
// round the game would draw for a number of rounds loaded, each at its place and turn, with the template's follower and
// dummy rounds where the game moves them. The places come from MagazineStack (Editor\Shared, the run time's own rule) on
// the template sheet's stack numbers (magazine.column) with the magazine's fields as the export writes them.
//
// A round is drawn as the game's round of the magazine's first caliber from its item sheet, else at the size of that
// round's live round from its template sheet, else as boxes of the stack's spacing. A round inside the magazine's own
// model, which hides it, shows as a faint outline through it: the live round's cylinder, or the box, and the follower
// and dummy rounds as their boxes. The switch and the count are the
// author's own view, kept in EditorPrefs: nothing of the preview is selectable, saved in a scene or a prefab, exported,
// or packed. While the switch is off, the Scene view handlers return at once.
using System;
using System.Collections.Generic;
using TubeKit.Backend;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TubeKit.Unity.Editor
{
    /// <summary>How the preview draws a round.</summary>
    internal enum RoundLook
    {
        /// <summary>The game round's model, from its item sheet.</summary>
        Model = 0,
        /// <summary>A cylinder of the live round's size, from the round's template sheet.</summary>
        Size = 1,
        /// <summary>A box of the stack's spacing.</summary>
        Box = 2,
    }

    /// <summary>What the preview draws for a magazine: the placed rounds, the round's look, and the lines that say why.</summary>
    internal sealed class RoundPreviewPlan
    {
        /// <summary>Why nothing is drawn, or null.</summary>
        internal string Why;
        /// <summary>The round list as the magazine's fields leave it.</summary>
        internal StackColumn Column;
        internal StackPlaces Places;
        internal int Loaded, Capacity;
        internal RoundLook Look = RoundLook.Box;
        /// <summary>The game round drawn, in field form, or null.</summary>
        internal string Round;
        internal ItemSheet RoundModel;
        internal TemplateSheetBox RoundBox;
        /// <summary>The line that says how the rounds are drawn and why.</summary>
        internal string LookLine;
        /// <summary>Lines about what the game leaves out, each a sentence.</summary>
        internal readonly List<string> Notes = new List<string>();
    }

    [InitializeOnLoad]
    internal static class RoundPreview
    {
        const string OnKey = "TubeKit.PreviewRounds", LoadedKey = "TubeKit.PreviewRoundsLoaded";
        internal const string SwitchTip = "Draws the rounds in the Scene view where the game puts them. Your own view: nothing of it is saved, exported, or packed.";
        internal const string RoundsTip = "Rounds loaded. The game draws the top Visible Rounds of them.";
        internal const string LeanAlongNote = "The game leaves Lean out: the stack runs along the top round.";

        static readonly Color RoundColor = new Color(0.95f, 0.85f, 0.35f);
        /// <summary>The outline of a round inside the magazine's own model, drawn through it, fainter than one in view.</summary>
        internal static readonly Color HiddenColor = new Color(0.95f, 0.85f, 0.35f, 0.45f);
        internal static readonly ItemLook RoundModelLook = new ItemLook(Color.white, 0.95f, 1f);
        static Material followerMaterial;
        static bool on;

        static RoundPreview()
        {
            on = EditorPrefs.GetBool(OnKey, false);
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            SceneView.beforeSceneGui -= BeforeScene;
            SceneView.beforeSceneGui += BeforeScene;
            AssemblyReloadEvents.beforeAssemblyReload -= Free;
            AssemblyReloadEvents.beforeAssemblyReload += Free;
        }

        static void Free()
        {
            if (followerMaterial != null) UnityEngine.Object.DestroyImmediate(followerMaterial);
            followerMaterial = null;
        }

        /// <summary>The switch, kept per user.</summary>
        internal static bool On
        {
            get { return on; }
            set
            {
                on = value;
                EditorPrefs.SetBool(OnKey, value);
                SceneView.RepaintAll();
            }
        }

        /// <summary>The rounds loaded, kept per user. -1: full.</summary>
        internal static int Loaded
        {
            get { return EditorPrefs.GetInt(LoadedKey, -1); }
            set
            {
                EditorPrefs.SetInt(LoadedKey, value);
                SceneView.RepaintAll();
            }
        }

        // ------------------------------------------------------------------------------------------------ the plan
        /// <summary>The magazine's fields as the export writes the ones that place rounds.</summary>
        internal static PkgMagazine Package(TubeKitMagazine m)
        {
            var pm = new PkgMagazine();
            if (m.capacity.set && m.capacity.value >= 1) pm.Capacity = m.capacity.value;
            if (m.visibleRounds.set) pm.VisibleRounds = Mathf.Max(0, m.visibleRounds.value);
            if (!m.ownStack) return pm;
            var s = m.stack ?? new StackSettings();
            var ps = new PkgStack
            {
                Spacing = s.spacing.set ? s.spacing.value : (float?)null,
                Straight = s.straight.set ? s.straight.value : (float?)null,
            };
            if (s.curve == StackCurve.Straight) ps.Straighten = true;
            else if (s.curve == StackCurve.Radius) ps.CurveRadius = s.curveRadius;
            if (s.perRoundPosition.set) ps.PerRoundPos = V3(s.perRoundPosition.value);
            if (s.perRoundRotation.set) ps.PerRoundRot = Rot(s.perRoundRotation.value);
            if (s.topPosition.set) ps.TopPos = V3(s.topPosition.value);
            if (s.topRotation.set) ps.TopRot = Rot(s.topRotation.value);
            // format 9: the export writes a top round on the template's fit as one the game uses
            ps.TopAnyFit = true;
            if (s.lean.set && s.lean.value >= -PackageReader.MaxLean && s.lean.value <= PackageReader.MaxLean) ps.Lean = s.lean.value;
            if (s.topSteps != null && s.topSteps.Count > 0)
            {
                bool ok = !(pm.Capacity.HasValue && s.topSteps.Count > pm.Capacity.Value - 1);
                foreach (var x in s.topSteps) ok &= x > 0f && !float.IsInfinity(x);
                if (ok) ps.TopSteps = s.topSteps.ToArray();
            }
            pm.Stack = ps;
            return pm;
        }

        static float[] V3(Vector3 v) => new[] { v.x, v.y, v.z };

        static float[] Rot(Quaternion q)
        {
            float m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return m < 1e-6f ? new float[] { 0, 0, 0, 1 } : new[] { q.x / m, q.y / m, q.z / m, q.w / m };
        }

        /// <summary>True when the magazine's fit is not the template's: a top round of its own is used.</summary>
        internal static bool OwnFit(TubeKitMagazine m, TemplateSheet sheet)
        {
            string fit = (m.fit ?? "").Trim();
            if (fit.Length == 0 || fit == "template") return false;
            if (fit.StartsWith("own:", StringComparison.Ordinal)) return true;
            string tpl = sheet?.Magazine?.Fit;
            return string.IsNullOrEmpty(tpl) || TemplateSheets.IdOf(fit) != TemplateSheets.IdOf(tpl);
        }

        /// <summary>The template's round list from its sheet, or null with why.</summary>
        internal static StackColumn ColumnOf(TemplateSheet sheet, out string why)
        {
            why = null;
            var sm = sheet?.Magazine;
            var c = sm?.Column;
            if (c == null)
            {
                why = sheet == null ? "Preview Rounds needs the template's sheet. Make Sheets reads it."
                                    : "The template's sheet is older than Preview Rounds. Make Sheets again.";
                return null;
            }
            int a = StackColumn.ArrangementOf(sm.Arrangement);
            if (a < 0 || a > 2)
            {
                why = "The template's rounds sit at places of its own, which Preview Rounds does not draw.";
                return null;
            }
            return new StackColumn
            {
                Arrangement = a, Capacity = c.Capacity, VisibleRounds = c.VisibleRounds, Spacing = c.Spacing,
                TopPos = sm.TopRound != null ? (float[])sm.TopRound.Pos.Clone() : new float[] { 0, 0, 0 },
                TopRot = sm.TopRound != null ? (float[])sm.TopRound.Rot.Clone() : new float[] { 0, 0, 0, 1 },
                PerRoundPos = sm.PerRound != null ? (float[])sm.PerRound.Pos.Clone() : new float[] { 0, 0, 0 },
                PerRoundRot = sm.PerRound != null ? (float[])sm.PerRound.Rot.Clone() : new float[] { 0, 0, 0, 1 },
                Axis = (float[])c.Axis.Clone(), CurveAxis = (float[])c.CurveAxis.Clone(), Curvature = c.Curvature, Straight = c.Straight,
                RoundLength = c.RoundLength, DoubleAngle = c.DoubleAngle, StartSide = c.StartSide, StraightRounds = c.StraightRounds,
                BlendRounds = c.BlendRounds, FollowerMoves = c.FollowerMoves,
                FollowerRestPos = c.FollowerRest != null ? (float[])c.FollowerRest.Pos.Clone() : null,
                FollowerRestRot = c.FollowerRest != null ? (float[])c.FollowerRest.Rot.Clone() : null,
                FollowerParentPos = c.FollowerParent != null ? (float[])c.FollowerParent.Pos.Clone() : null,
                FollowerParentRot = c.FollowerParent != null ? (float[])c.FollowerParent.Rot.Clone() : null,
                FollowerOffset = c.FollowerOffset, FollowerPosePos = (float[])c.FollowerPose.Pos.Clone(), FollowerPoseRot = (float[])c.FollowerPose.Rot.Clone(),
                FollowerByLastRound = c.FollowerByLastRound, Dummies = c.Dummies, DummyStart = c.DummyStart,
            };
        }

        /// <summary>The rounds the preview loads: the count kept, at most the capacity. -1 or more than the capacity: full.</summary>
        internal static int LoadedFor(int capacity)
        {
            int n = Loaded;
            return n < 0 || n > capacity ? capacity : n;
        }

        /// <summary>Everything the preview draws for a magazine with this many rounds loaded (-1: the count kept).</summary>
        internal static RoundPreviewPlan Plan(TubeKitMagazine m, TemplateSheet sheet, int loaded = -1)
        {
            var plan = new RoundPreviewPlan();
            var template = ColumnOf(sheet, out plan.Why);
            if (template == null) return plan;
            var pm = Package(m);
            if (pm.Stack?.Lean != null && pm.Stack.Lean.Value != 0f)
            {
                // the lean's side, after the top round's own turn
                var probe = MagazineStack.Apply(template, new PkgMagazine { Capacity = pm.Capacity, Stack = new PkgStack { TopPos = pm.Stack.TopPos, TopRot = pm.Stack.TopRot, TopAnyFit = true } }, true, out _, out _);
                if (MagazineStack.LeanTurn(probe.TopRot, probe.Axis, pm.Stack.Lean.Value) == null) plan.Notes.Add(LeanAlongNote);
            }
            var column = MagazineStack.Apply(template, pm, OwnFit(m, sheet), out _, out string stepsNo);
            plan.Column = column;
            plan.Capacity = Mathf.Max(0, column.Capacity);
            plan.Loaded = loaded < 0 ? LoadedFor(plan.Capacity) : Mathf.Min(loaded, plan.Capacity);
            plan.Places = MagazineStack.Places(column, plan.Loaded);
            if (stepsNo != null) plan.Notes.Add("The game leaves Top Steps out: " + stepsNo + ".");
            if (column.RoundLength) plan.Notes.Add("The template spaces its rounds by their length. The preview spaces them by the stack's spacing.");
            Look(m, sheet, plan);
            return plan;
        }

        /// <summary>
        /// Degrees the stack's line runs from square to the top round, as placed: above 0 back (the lower rounds further
        /// back than square), below 0 forward. Null when the stack runs along the round. The lean that squares it is the
        /// lean now plus this.
        /// </summary>
        internal static float? FromSquare(StackColumn c)
        {
            if (c == null) return null;
            var f = MagazineStack.Rotate(c.TopRot, new float[] { 0, 0, 1 });
            var a = c.Axis;
            float la = Mathf.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
            if (la < 1e-6f) return null;
            float dot = (a[0] * f[0] + a[1] * f[1] + a[2] * f[2]) / la;
            if (Mathf.Abs(dot) > 0.9998f) return null;
            return Mathf.Acos(Mathf.Clamp(dot, -1f, 1f)) * Mathf.Rad2Deg - 90f;
        }

        /// <summary>The line under Lean: where the stack's line runs against the top round. Null without a plan.</summary>
        internal static string SquareLine(float? fromSquare)
        {
            if (!fromSquare.HasValue) return null;
            float d = fromSquare.Value;
            if (Mathf.Abs(d) < 0.05f) return "The stack runs square to the top round.";
            return "The stack runs " + Mathf.Abs(d).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " degrees " + (d > 0f ? "back" : "forward") + " from square to the top round.";
        }

        /// <summary>The lean the magazine's stack takes now: Lean when it is on and inside the limit, else 0.</summary>
        internal static float LeanNow(TubeKitMagazine m)
        {
            var s = m.stack;
            return m.ownStack && s != null && s.lean.set && Mathf.Abs(s.lean.value) <= PackageReader.MaxLean ? s.lean.value : 0f;
        }

        /// <summary>The magazine's first caliber, as a full or short ID, or null. own is true for a caliber of the mod's own.</summary>
        internal static string FirstCaliber(TubeKitMagazine m, TemplateSheet sheet, out bool own)
        {
            own = false;
            string first = m.calibers != null && m.calibers.Count > 0 ? (m.calibers[0] ?? "").Trim() : "";
            if (first.StartsWith("own:", StringComparison.Ordinal)) { own = true; return first.Substring(4); }
            if (first.Length > 0 && first != "template") return first;
            var list = sheet?.Magazine?.Calibers;
            return list != null && list.Count > 0 ? list[0] : null;
        }

        /// <summary>The first game round of a caliber in the content list, in field form, or null.</summary>
        internal static string RoundOf(string caliber)
        {
            if (string.IsNullOrEmpty(caliber)) return null;
            string want = TemplateSheets.IdOf(caliber);
            foreach (var id in Ui.Try(() => ContentList.ItemsOfKind(ContentList.Round), null) ?? Array.Empty<string>())
            {
                string c = Ui.Try(() => ContentList.ItemField(id, "caliber"), null);
                if (c != null && TemplateSheets.IdOf(c) == want) return id;
            }
            return null;
        }

        static void Look(TubeKitMagazine m, TemplateSheet sheet, RoundPreviewPlan plan)
        {
            string caliber = FirstCaliber(m, sheet, out bool own);
            const string boxes = "Rounds drawn as boxes of the stack's spacing";
            if (own) { plan.LookLine = boxes + ", because the first caliber is the mod's own."; return; }
            if (caliber == null) { plan.LookLine = boxes + ". The template's sheet names no caliber."; return; }
            plan.Round = RoundOf(caliber);
            if (plan.Round == null)
            {
                plan.LookLine = boxes + (Ui.Try(() => ContentList.Loaded, false)
                    ? ". The game content list has no round of " + TemplateSheets.IdOf(caliber) + "."
                    : ". No game content list to find a round of " + TemplateSheets.IdOf(caliber) + " in.");
                return;
            }
            // the live round's size: the drawing at that size, and the outline of a model round inside the magazine
            var rs = Ui.Try(() => TemplateSheets.Get(plan.Round, "round"), null);
            plan.RoundBox = rs?.Round?.LiveBox;
            plan.RoundModel = Ui.Try(() => ItemSheets.Get(plan.Round), null);
            if (plan.RoundModel != null)
            {
                plan.Look = RoundLook.Model;
                plan.LookLine = "Rounds drawn as " + plan.Round + ", from its item sheet.";
                return;
            }
            if (plan.RoundBox != null)
            {
                plan.Look = RoundLook.Size;
                plan.LookLine = "Rounds drawn at the size of " + plan.Round + ". Read Item draws its model.";
                return;
            }
            plan.LookLine = boxes + ". No sheet of " + plan.Round + " yet. Read Item draws its model.";
        }

        // ------------------------------------------------------------------------------------------------ the inspector
        /// <summary>Preview Rounds on TubeKit Magazine's inspector: the switch, the count, and the lines that say what is drawn.</summary>
        internal static void Gui(TubeKitMagazine m, TemplateSheet sheet)
        {
            EditorGUILayout.Space(4f);
            EditorGUI.BeginChangeCheck();
            bool show = EditorGUILayout.ToggleLeft(new GUIContent("Preview Rounds", SwitchTip), On);
            if (EditorGUI.EndChangeCheck()) On = show;
            if (!On) return;
            using (new EditorGUI.IndentLevelScope())
            {
                var plan = Ui.Try(() => Plan(m, sheet), null);
                if (plan == null) return;
                if (plan.Why != null) { PartGui.Help(plan.Why); return; }
                EditorGUI.BeginChangeCheck();
                int n = EditorGUILayout.IntSlider(new GUIContent("Rounds", RoundsTip), plan.Loaded, 0, plan.Capacity);
                if (EditorGUI.EndChangeCheck()) Loaded = n >= plan.Capacity ? -1 : n;
                PartGui.Help(plan.LookLine);
                foreach (var note in plan.Notes) PartGui.Help(note);
                if (plan.Round != null && plan.Look != RoundLook.Model)
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        string id = plan.Round;
                        ItemRead.Button(() => new List<string> { id }, GUILayout.Width(110f));
                    }
                ItemRead.Status();
            }
        }

        // ------------------------------------------------------------------------------------------------ drawing
        /// <summary>The magazine the preview draws now: the selected one or the open prefab's, with its sheet. Null while off.</summary>
        static TubeKitMagazine Target(SceneView sv, out TemplateSheet sheet)
        {
            sheet = null;
            if (!on || sv == null || sv.camera == null || Event.current == null || Event.current.type != EventType.Repaint) return null;
            var m = TemplateGhost.Target() as TubeKitMagazine;
            if (m == null || !StageUtility.IsGameObjectRenderedByCamera(m.gameObject, sv.camera)) return null;
            sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(m), "magazine");
            return m;
        }

        /// <summary>
        /// True when the preview draws the template's object at this path where the game moves it (the follower and its
        /// dummy rounds), so the template's drawing leaves it out.
        /// </summary>
        internal static bool Moves(Component kind, string path)
        {
            if (!on || !(kind is TubeKitMagazine m) || path == null) return false;
            var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(m), "magazine");
            var sm = sheet?.Magazine;
            if (sm?.Column == null || !sm.Column.FollowerMoves) return false;
            if (sm.Follower != null && SheetMath.Under(path, sm.Follower)) return true;
            foreach (var d in sm.ShownRounds) if (SheetMath.Under(path, d)) return true;
            return false;
        }

        static Matrix4x4 M(float[] pos, float[] rot) => Matrix4x4.TRS(SheetMath.V(pos), SheetMath.Q(rot), Vector3.one);

        /// <summary>
        /// Where each moved object of the template is drawn, by path: under a dummy round, that dummy round's place, else
        /// under the follower, the follower's move. Empty when nothing moves.
        /// </summary>
        internal static Dictionary<string, Matrix4x4> MovedObjects(TemplateSheet sheet, RoundPreviewPlan plan)
        {
            var moved = new Dictionary<string, Matrix4x4>(StringComparer.Ordinal);
            var sm = sheet?.Magazine;
            var c = plan?.Column;
            if (sm == null || c == null || plan.Places == null || plan.Places.FollowerPos == null) return moved;
            var followerMove = FollowerMove(plan);
            foreach (var o in sheet.Objects)
            {
                string dummy = null;
                int index = -1;
                for (int j = 0; j < sm.ShownRounds.Count; j++)
                    if (SheetMath.Under(o.Path, sm.ShownRounds[j]) && (dummy == null || sm.ShownRounds[j].Length > dummy.Length)) { dummy = sm.ShownRounds[j]; index = j; }
                if (dummy != null && index < plan.Places.DummyPos.Length)
                {
                    var at = sheet.ObjectAt(dummy);
                    if (at == null) continue;
                    var move = M(plan.Places.DummyPos[index], plan.Places.DummyRot[index]) * Matrix4x4.TRS(SheetMath.V(at.Pos), SheetMath.Q(at.Rot), Vector3.one).inverse;
                    moved[o.Path] = move * SheetMath.Place(o);
                }
                else if (sm.Follower != null && SheetMath.Under(o.Path, sm.Follower)) moved[o.Path] = followerMove * SheetMath.Place(o);
            }
            return moved;
        }

        /// <summary>The follower's move in the magazine's frame, or the identity when it does not move.</summary>
        internal static Matrix4x4 FollowerMove(RoundPreviewPlan plan)
        {
            var c = plan?.Column;
            if (c == null || plan.Places == null || plan.Places.FollowerPos == null) return Matrix4x4.identity;
            var restRoot = M(c.FollowerRestPos, c.FollowerRestRot);
            if (c.FollowerParentPos != null) restRoot = M(c.FollowerParentPos, c.FollowerParentRot) * restRoot;
            return M(plan.Places.FollowerPos, plan.Places.FollowerRot) * restRoot.inverse;
        }

        /// <summary>Before the camera draws: the rounds' real model, the template's moved objects, and the author's follower node.</summary>
        static void BeforeScene(SceneView sv)
        {
            if (!on) return;
            try
            {
                var m = Target(sv, out var sheet);
                if (m == null) return;
                var plan = Plan(m, sheet);
                if (plan.Why != null || plan.Places == null) return;
                var rootM = Matrix4x4.TRS(m.transform.position, m.transform.rotation, Vector3.one);
                if (plan.Look == RoundLook.Model)
                    for (int k = 0; k < plan.Places.RoundPos.Length; k++)
                    {
                        var at = rootM * M(plan.Places.RoundPos[k], plan.Places.RoundRot[k]);
                        for (int i = 0; i < plan.RoundModel.Renderers.Count; i++)
                        {
                            var r = plan.RoundModel.Renderers[i];
                            if (!r.Enabled || r.Skinned || !ItemDraw.Active(plan.RoundModel, r.Object)) continue;
                            ItemDraw.Draw(plan.RoundModel, i, at * ItemSheets.Place(plan.RoundModel, r), RoundModelLook, sv.camera);
                        }
                    }
                // the template's follower and dummy rounds, from its item sheet, where the game moves them
                var real = TemplateGhost.RealSheet(m);
                if (real != null)
                {
                    var moved = MovedObjects(sheet, plan);
                    var states = TemplateGhost.States(m, sheet);
                    for (int i = 0; i < real.Renderers.Count; i++)
                    {
                        var r = real.Renderers[i];
                        if (!r.Enabled || !ItemDraw.Active(real, r.Object) || !moved.TryGetValue(r.Path, out var place)) continue;
                        var st = states.TryGetValue(r.Path, out var s) ? s : GhostState.Drawn;
                        if (st == GhostState.Drawn) ItemDraw.Draw(real, i, rootM * place, ItemDraw.Of(st), sv.camera);
                    }
                }
                // the author's follower node rides with the follower
                if (m.follower != null && plan.Places.FollowerPos != null)
                {
                    var move = rootM * FollowerMove(plan) * rootM.inverse;
                    var mat = FollowerMaterial();
                    if (mat != null)
                        foreach (var mr in m.follower.GetComponentsInChildren<MeshRenderer>(false))
                        {
                            var mf = mr.GetComponent<MeshFilter>();
                            if (!mr.enabled || mf == null || mf.sharedMesh == null) continue;
                            for (int s = 0; s < mf.sharedMesh.subMeshCount; s++)
                                Graphics.DrawMesh(mf.sharedMesh, move * mr.transform.localToWorldMatrix, mat, 0, sv.camera, s, null, ShadowCastingMode.Off, false);
                        }
                }
            }
            catch (Exception e)
            {
                // a drawing never breaks the Scene view
                Debug.LogException(e);
            }
        }

        static Material FollowerMaterial()
        {
            if (followerMaterial != null) return followerMaterial;
            var shader = Shader.Find(MaterialBridge.UrpLit) ?? Shader.Find("Standard");
            if (shader == null) return null;
            followerMaterial = new Material(shader) { name = "TubeKit preview follower", hideFlags = HideFlags.HideAndDontSave };
            followerMaterial.SetColor("_BaseColor", new Color(0.55f, 1f, 0.65f, 0.45f));
            ItemDraw.SeeThrough(followerMaterial);
            return followerMaterial;
        }

        /// <summary>In the Scene view: the rounds as cylinders or boxes, and the template's moved objects as wire boxes.</summary>
        static void OnScene(SceneView sv)
        {
            if (!on) return;
            var oldMatrix = Handles.matrix;
            var oldColor = Handles.color;
            var oldZ = Handles.zTest;
            try
            {
                var m = Target(sv, out var sheet);
                if (m == null) return;
                var plan = Plan(m, sheet);
                if (plan.Why != null || plan.Places == null) return;
                var rootM = Matrix4x4.TRS(m.transform.position, m.transform.rotation, Vector3.one);
                Handles.zTest = CompareFunction.LessEqual;
                Handles.color = RoundColor;
                for (int k = 0; k < plan.Places.RoundPos.Length; k++)
                {
                    Handles.matrix = rootM * M(plan.Places.RoundPos[k], plan.Places.RoundRot[k]);
                    if (plan.Look == RoundLook.Size) Cylinder(plan.RoundBox);
                    else if (plan.Look == RoundLook.Box) Box(plan);
                }
                // the rounds inside the magazine's own model, which hides them: their outlines, faint, through it
                Handles.zTest = CompareFunction.Greater;
                Handles.color = HiddenColor;
                for (int k = 0; k < plan.Places.RoundPos.Length; k++)
                {
                    Handles.matrix = rootM * M(plan.Places.RoundPos[k], plan.Places.RoundRot[k]);
                    if (OutlineOf(plan) != null) Cylinder(plan.RoundBox);
                    else Box(plan);
                }
                // and the template's follower and dummy rounds there, as boxes
                var hiddenStates = TemplateGhost.States(m, sheet);
                foreach (var kv in MovedObjects(sheet, plan))
                {
                    var o = sheet.ObjectAt(kv.Key);
                    if (o == null || !o.Drawn || o.Box == null) continue;
                    if (hiddenStates.TryGetValue(o.Path, out var hs) && hs == GhostState.Hidden) continue;
                    Handles.matrix = rootM * kv.Value;
                    Handles.DrawWireCube(SheetMath.V(o.Box.Center), SheetMath.V(o.Box.Size));
                }
                // the template's follower and dummy rounds as wire boxes, without its item sheet
                if (TemplateGhost.RealSheet(m) == null)
                {
                    var states = TemplateGhost.States(m, sheet);
                    foreach (var kv in MovedObjects(sheet, plan))
                    {
                        var o = sheet.ObjectAt(kv.Key);
                        if (o == null || !o.Drawn || o.Box == null) continue;
                        var st = states.TryGetValue(o.Path, out var s) ? s : GhostState.Drawn;
                        if (st == GhostState.Hidden) continue;
                        Handles.color = TemplateGhost.ColorOf(st);
                        Handles.matrix = rootM * kv.Value;
                        Handles.DrawWireCube(SheetMath.V(o.Box.Center), SheetMath.V(o.Box.Size));
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Handles.matrix = oldMatrix;
                Handles.color = oldColor;
                Handles.zTest = oldZ;
            }
        }

        /// <summary>The live round's box a round's outline is drawn around, or null for a box of the stack's spacing.</summary>
        internal static TemplateSheetBox OutlineOf(RoundPreviewPlan plan) => plan != null && plan.Look != RoundLook.Box ? plan.RoundBox : null;

        /// <summary>A wire box of the stack's spacing, in the round's frame.</summary>
        internal static void Box(RoundPreviewPlan plan)
        {
            float d = Mathf.Max(plan.Column.Spacing, 0.001f);
            Handles.DrawWireCube(new Vector3(0f, 0f, d * 0.5f), new Vector3(d, d, d));
        }

        /// <summary>A wire cylinder along z around a live round's box, in the round's frame.</summary>
        internal static void Cylinder(TemplateSheetBox b)
        {
            var c = SheetMath.V(b.Center);
            var s = SheetMath.V(b.Size);
            float r = Mathf.Max(s.x, s.y) * 0.5f;
            var back = c - new Vector3(0f, 0f, s.z * 0.5f);
            var front = c + new Vector3(0f, 0f, s.z * 0.5f);
            Handles.DrawWireDisc(back, Vector3.forward, r);
            Handles.DrawWireDisc(front, Vector3.forward, r);
            foreach (var side in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down })
                Handles.DrawLine(back + side * r, front + side * r);
        }
    }
}
