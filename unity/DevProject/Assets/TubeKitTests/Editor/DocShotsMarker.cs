// DocShots' calibration window: its whole content magenta, with a cyan block in its top-left corner so a flipped
// reading shows. Colors no editor skin uses. It records the GUI width it drew, in points.
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal sealed class DocShotsMarker : EditorWindow
    {
        internal static readonly Color32 Field = new Color32(255, 0, 255, 255), Corner = new Color32(0, 255, 255, 255);
        internal float DrawnWidth, DrawnHeight, DrawnPixelsPerPoint;
        internal int Draws;

        void OnGUI()
        {
            var r = new Rect(0, 0, position.width, position.height);
            EditorGUI.DrawRect(r, Field);
            EditorGUI.DrawRect(new Rect(0, 0, 16, 16), Corner);
            DrawnWidth = r.width;
            DrawnHeight = r.height;
            DrawnPixelsPerPoint = EditorGUIUtility.pixelsPerPoint;
            Draws++;
        }
    }
}
