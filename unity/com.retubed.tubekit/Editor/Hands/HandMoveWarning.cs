// The warning after the hand is moved on a grip that has states (TubeKit Hand Shapes): the hand has one place on a
// grip, so a move of it on Main moves it in every pose of that grip. A box says so once the drag ends, with a box to
// tick before OK, a box that turns the warning off for the project, and Undo, which takes the move back.
using System;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal static class HandMoveWarning
    {
        const string OffKey = "TubeKit.Hands.MoveWarningOff";
        internal const string Title = "Moving the hand";
        internal const string Text = "Moving the hand's position changes every hand pose of this grip. Set the position once on Main, then adjust only the fingers.";
        internal const string Understand = "I understand that moving the hand changes every pose";
        internal const string NoReminder = "Do not remind me again in this project";
        internal const string Ok = "OK", UndoLabel = "Undo";

        static bool pending;
        static int group;

        /// <summary>Off for this project: kept in the project's own user settings, not in the mod.</summary>
        internal static bool Off
        {
            get { return EditorUserSettings.GetConfigValue(OffKey) == "1"; }
            set { EditorUserSettings.SetConfigValue(OffKey, value ? "1" : null); }
        }

        /// <summary>
        /// True when a move of the hand on this grip gets the warning: the grip has states the tool lists, and the project
        /// did not turn it off. An alternate with no blend ID, as the M4A1's handguard has, is no state.
        /// </summary>
        internal static bool Wanted(HandContext ctx) => ctx != null && ctx.Ready && ctx.Grip != null && ctx.Grip.BlendIds().Count > 0 && !Off;

        /// <summary>The hand is about to be moved by a handle: remembers the undo group the move starts in, once a drag.</summary>
        internal static void Moving(HandContext ctx)
        {
            if (pending || !Wanted(ctx)) return;
            pending = true;
            group = Undo.GetCurrentGroup();
        }

        /// <summary>Called while the Scene view draws: once the drag is over, the box is shown after this event.</summary>
        internal static void Idle()
        {
            if (!pending || GUIUtility.hotControl != 0) return;
            pending = false;
            if (Application.isBatchMode) return;
            int g = group;
            EditorApplication.delayCall += () => Ask(g);
        }

        static void Ask(int g)
        {
            var answer = HandMoveWarningWindow.Ask();
            if (answer == HandMoveAnswer.Undo) UndoMove(g);
            else if (answer == HandMoveAnswer.OkNoReminder) Off = true;
        }

        /// <summary>Takes back everything recorded since the move's undo group began: the hand is where it was before the move.</summary>
        internal static void UndoMove(int g)
        {
            Undo.RevertAllDownToGroup(g);
            SceneView.RepaintAll();
        }
    }

    internal enum HandMoveAnswer { Closed, Ok, OkNoReminder, Undo }

    internal sealed class HandMoveWarningWindow : EditorWindow
    {
        static HandMoveAnswer answer;
        bool understood, noReminder;

        /// <summary>Shows the box and waits for it. Closed by its title bar, the move stays and nothing is turned off.</summary>
        internal static HandMoveAnswer Ask()
        {
            answer = HandMoveAnswer.Closed;
            var w = CreateInstance<HandMoveWarningWindow>();
            w.titleContent = new GUIContent(HandMoveWarning.Title);
            var size = new Vector2(460f, 168f);
            w.minSize = size;
            w.maxSize = size;
            var main = EditorGUIUtility.GetMainWindowPosition();
            w.position = new Rect(main.x + (main.width - size.x) * 0.5f, main.y + (main.height - size.y) * 0.5f, size.x, size.y);
            w.ShowModalUtility();
            return answer;
        }

        void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(12, 12, 10, 10) }))
            {
                EditorGUILayout.LabelField(HandMoveWarning.Text, EditorStyles.wordWrappedLabel);
                GUILayout.Space(8f);
                understood = EditorGUILayout.ToggleLeft(HandMoveWarning.Understand, understood);
                noReminder = EditorGUILayout.ToggleLeft(HandMoveWarning.NoReminder, noReminder);
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    using (new EditorGUI.DisabledScope(!understood))
                        if (GUILayout.Button(HandMoveWarning.Ok, GUILayout.Width(90f)))
                        {
                            answer = noReminder ? HandMoveAnswer.OkNoReminder : HandMoveAnswer.Ok;
                            Close();
                        }
                    if (GUILayout.Button(HandMoveWarning.UndoLabel, GUILayout.Width(90f)))
                    {
                        answer = HandMoveAnswer.Undo;
                        Close();
                    }
                }
            }
        }
    }
}
