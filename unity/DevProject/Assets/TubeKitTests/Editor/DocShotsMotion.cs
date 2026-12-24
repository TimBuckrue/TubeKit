// DocShots for the moving parts page (docs\weenies\level-moving-parts.md): "open": "animation" shows Unity's Animation
// window on the target, as the reader has it after recording the door's keys. The window shows the clip of the selected
// object by itself, so the object is selected and the window opens floating, its timeline fitted to the clip. Developer
// only.
using System;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        /// <summary>Unity's Animation window on the target's clip, floating, with the target selected</summary>
        static EditorWindow AnimationOn(UnityEngine.Object target)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            if (go == null) throw new ArgumentException("an animation shot needs a GameObject target");
            var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.AnimationWindow");
            if (type == null) throw new MissingMemberException("Unity has no AnimationWindow");
            CloseAll(type);
            Selection.activeGameObject = go;
            var w = (EditorWindow)ScriptableObject.CreateInstance(type);
            w.Show();
            w.Focus();
            // frame the whole clip on the timeline (the window's own F key), when this Unity has it
            try { type.GetMethod("FrameAll", Flags)?.Invoke(w, null); } catch (Exception) { }
            w.Repaint();
            return w;
        }

        /// <summary>
        /// the timeline of an open Animation window fitted to the target's first clip, from a little before 0:00 to a
        /// little past its end, so every key of the page's step shows: the window's own time area, set as its F key sets
        /// it. A Unity without these members leaves the timeline as it is, with a note
        /// </summary>
        static void FitTimeline(EditorWindow w, UnityEngine.Object target)
        {
            var go = target as GameObject ?? (target as Component)?.gameObject;
            var clips = go != null ? AnimationUtility.GetAnimationClips(go) : null;
            if (clips == null || clips.Length == 0 || clips[0] == null) { Note("animation: the target has no clip to fit the timeline to"); return; }
            float end = Mathf.Max(clips[0].length, 1f / Mathf.Max(1f, clips[0].frameRate));
            try
            {
                var editor = w.GetType().GetField("m_AnimEditor", Flags)?.GetValue(w);
                var state = editor?.GetType().GetField("m_State", Flags)?.GetValue(editor);
                var area = state?.GetType().GetProperty("timeArea", Flags)?.GetValue(state);
                var set = area?.GetType().GetMethod("SetShownHRange", Flags, null, new[] { typeof(float), typeof(float) }, null);
                if (set == null) { Note("animation: this Unity's Animation window has no time area DocShots knows, so the timeline is left as it is"); return; }
                set.Invoke(area, new object[] { -end * 0.08f, end * 1.12f });
                w.Repaint();
            }
            catch (Exception e) { Note("animation: the timeline could not be fitted: " + (e.InnerException ?? e).Message); }
        }
    }
}
