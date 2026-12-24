// The top round's handle in the Scene view, for TubeKit Magazine's Top Position and Top Rotation. While Preview Rounds
// and Own Stack are both on and one magazine is selected or its prefab is open, a small box marks the top round where
// the game puts it. A click on the box picks it, and a click again drops it: a click alone never moves the round. While
// it is picked, Unity's Move tool moves the top round and the Rotate tool turns it, the magazine's own handle is hidden,
// and each drag writes Top Position or Top Rotation with Undo, turning the field on. Preview Rounds draws the rounds
// from the new values as they change. Nothing is drawn, and nothing of Unity's tools is touched, otherwise.
using System;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    [InitializeOnLoad]
    internal static class TopRoundHandle
    {
        internal const string UndoName = "Move the top round";
        static readonly Color BoxColor = new Color(0.95f, 0.85f, 0.35f);
        static readonly Color PickedColor = new Color(1f, 0.55f, 0.15f);

        /// <summary>The magazine whose top round is picked, or null.</summary>
        static TubeKitMagazine picked;
        /// <summary>True while this handle hides Unity's own tool, so only this puts it back.</summary>
        static bool hidTools;

        static TopRoundHandle()
        {
            SceneView.duringSceneGui -= OnScene;
            SceneView.duringSceneGui += OnScene;
            Selection.selectionChanged -= OnSelection;
            Selection.selectionChanged += OnSelection;
            AssemblyReloadEvents.beforeAssemblyReload -= Drop;
            AssemblyReloadEvents.beforeAssemblyReload += Drop;
        }

        /// <summary>True when the top round of this magazine is picked.</summary>
        internal static bool IsPicked(TubeKitMagazine m) => m != null && picked == m;

        /// <summary>Drops the pick and gives Unity's tool back.</summary>
        internal static void Drop()
        {
            picked = null;
            if (hidTools) { Tools.hidden = false; hidTools = false; }
        }

        /// <summary>a new selection drops the pick unless the picked magazine is still the one the handle is for</summary>
        static void OnSelection()
        {
            if (picked != null && Target() != picked) Drop();
        }

        internal static void Pick(TubeKitMagazine m)
        {
            picked = m;
            if (!Tools.hidden) { Tools.hidden = true; hidTools = true; }
        }

        /// <summary>The magazine the handle is for now, or null: Preview Rounds and Own Stack on, one object selected at most.</summary>
        internal static TubeKitMagazine Target()
        {
            if (!RoundPreview.On || Selection.objects.Length > 1) return null;
            var m = TemplateGhost.Target() as TubeKitMagazine;
            return m != null && m.ownStack ? m : null;
        }

        /// <summary>The top round where the game puts it, in the magazine's own frame, or false without a plan.</summary>
        internal static bool TopOf(TubeKitMagazine m, out Vector3 pos, out Quaternion rot)
        {
            pos = Vector3.zero;
            rot = Quaternion.identity;
            var sheet = TemplateSheets.Get(TemplateSheets.TemplateOf(m), "magazine");
            var plan = RoundPreview.Plan(m, sheet);
            if (plan.Why != null || plan.Column == null) return false;
            pos = SheetMath.V(plan.Column.TopPos);
            rot = SheetMath.Q(plan.Column.TopRot);
            return true;
        }

        /// <summary>Top Position set to a place in the magazine's own frame, with Undo.</summary>
        internal static void MoveTo(TubeKitMagazine m, Vector3 local)
        {
            Undo.RecordObject(m, UndoName);
            m.stack.topPosition = new OptionalVector3(Tidy(local));
            Changed(m);
        }

        /// <summary>Top Rotation set to a turn in the magazine's own frame, with Undo.</summary>
        internal static void TurnTo(TubeKitMagazine m, Quaternion local)
        {
            Undo.RecordObject(m, UndoName);
            m.stack.topRotation = new OptionalRotation(Tidy(local));
            Changed(m);
        }

        /// <summary>
        /// A place a drag makes, as Top Position keeps it: each part rounded to a micrometer, the six decimals a template
        /// sheet holds of the game's top round, so a drag leaves no float dust.
        /// </summary>
        internal static Vector3 Tidy(Vector3 v) => new Vector3(Round6(v.x), Round6(v.y), Round6(v.z));

        /// <summary>
        /// A turn a drag makes, as Top Rotation keeps it: length 1, the same turn with w at 0 or more, each part rounded to
        /// the sheet's six decimals. The field shows it as angles from -180 to 180 (OptionalDrawer.Angles).
        /// </summary>
        internal static Quaternion Tidy(Quaternion q)
        {
            q = Quaternion.Normalize(q);
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            return new Quaternion(Round6(q.x), Round6(q.y), Round6(q.z), Round6(q.w));
        }

        /// <summary>
        /// The sheet's turn as Top Rotation starts from: the same numbers, only with w at 0 or more, so nothing the sheet
        /// holds is rounded away
        /// </summary>
        internal static Quaternion SameTurn(Quaternion q) => q.w < 0f ? new Quaternion(-q.x, -q.y, -q.z, -q.w) : q;

        static float Round6(float f)
        {
            float r = (float)Math.Round(f, 6);
            return r == 0f ? 0f : r;
        }

        static void Changed(TubeKitMagazine m)
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(m);
            EditorUtility.SetDirty(m);
            SceneView.RepaintAll();
        }

        static void OnScene(SceneView sv)
        {
            var m = Target();
            if (m == null || (picked != null && picked != m)) { if (picked != null || hidTools) Drop(); if (m == null) return; }
            try
            {
                if (!TopOf(m, out var local, out var localRot)) { if (picked != null) Drop(); return; }
                var root = m.transform;
                var rootRot = root.rotation;
                var place = root.position + rootRot * local;
                var turn = rootRot * localRot;
                float size = HandleUtility.GetHandleSize(place) * 0.08f;

                // the box: a click picks or drops, and never moves the round
                var oldColor = Handles.color;
                Handles.color = IsPicked(m) ? PickedColor : BoxColor;
                if (Handles.Button(place, turn, size, size * 1.5f, Handles.CubeHandleCap))
                {
                    if (IsPicked(m)) Drop();
                    else Pick(m);
                }
                Handles.color = oldColor;
                if (!IsPicked(m)) return;

                // a drag moves or turns it
                var handleRot = Tools.pivotRotation == PivotRotation.Local ? turn : Quaternion.identity;
                if (Tools.current == Tool.Rotate)
                {
                    EditorGUI.BeginChangeCheck();
                    var got = Handles.RotationHandle(turn, place);
                    if (EditorGUI.EndChangeCheck()) TurnTo(m, Quaternion.Inverse(rootRot) * got);
                }
                else
                {
                    EditorGUI.BeginChangeCheck();
                    var got = Handles.PositionHandle(place, handleRot);
                    if (EditorGUI.EndChangeCheck()) MoveTo(m, Quaternion.Inverse(rootRot) * (got - root.position));
                }
            }
            catch (Exception e)
            {
                // a handle never breaks the Scene view
                Drop();
                Debug.LogException(e);
            }
        }
    }
}
