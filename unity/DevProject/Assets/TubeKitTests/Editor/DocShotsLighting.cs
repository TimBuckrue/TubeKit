// DocShots for level-light-sky-fog.md: the windows of Unity's own lighting tools a shot opens (setup "open"):
//   "lighting-window"   Unity's Lighting window (Window > Rendering > Lighting), on the tab it last showed: the Scene tab
//                       in a fresh project, with the docs level's Lighting Settings (setup "level": "light-bake")
using System;
using TubeKit.Backend;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    public static partial class DocShots
    {
        /// <summary>a window of a level feature's shot, or null when the open is not one of them</summary>
        static EditorWindow OpenOfFeature(string open, JValue s, out float[] size)
        {
            size = null;
            if (open != "lighting-window") return null;
            size = Size(s, 520f, 840f);
            var t = typeof(EditorWindow).Assembly.GetType("UnityEditor.LightingWindow");
            if (t == null) throw new MissingMemberException("Unity has no UnityEditor.LightingWindow");
            CloseAll(t);
            var w = EditorWindow.GetWindow(t, false, "Lighting", true);
            w.Repaint();
            return w;
        }
    }
}
