// The rows under Shapes (Editor\Hands\ShapeRowLayout.cs) at 300, 380, and 500 points wide, with the longest state names
// of the game's grips measured as a batch run can (ShapeRowLayout.Estimate: no GUI style measures outside OnGUI), and
// Measure, the inspector's own, giving a width there without throwing: the name is never cut, no part overlaps another, every part lies
// inside the row, a narrow row goes on two lines and a wide one stays on one, and Main's row the same.
using System.Collections.Generic;
using TubeKit.Unity.Editor;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.DevTests
{
    internal static class ShapeRowLayoutTests
    {
        static readonly string[] LongNames = { "Main", "TRIGGER_PRESS", "MAGRELEASE_REACH", "INSERTION_SECONDARY_END", "BOLTCATCH_DISENGAGE_PRESS" };

        static bool Overlap(Rect a, Rect b) => a.width > 0f && b.width > 0f && a.Overlaps(b);

        static bool Inside(Rect r, float width, float height) => r.width <= 0f || (r.xMin >= 0f && r.xMax <= width + 0.01f && r.yMin >= 0f && r.yMax <= height + 0.01f);

        [TkTest]
        static void NamesAreNeverCut()
        {
            float line = EditorGUIUtility.singleLineHeight;
            foreach (var n in LongNames)
                T.True(ShapeRowLayout.Measure(n) > 0f, n + ": Measure gives a width without a GUI, and does not throw");
            float nameWidth = ShapeRowLayout.NameWidth(LongNames, ShapeRowLayout.Estimate);
            foreach (var n in LongNames)
                T.True(nameWidth >= ShapeRowLayout.Estimate(n) + ShapeRowLayout.Indent, n + " fits the name column with its checkbox");
            var lines = new Dictionary<float, int>();
            foreach (float width in new[] { 300f, 380f, 500f })
                foreach (bool state in new[] { true, false })
                {
                    var r = ShapeRowLayout.Rects(width, nameWidth, state, line);
                    string at = (state ? "a state's row" : "Main's row") + " at " + width + ": ";
                    T.True(r.Name.width >= Mathf.Min(nameWidth, width), at + "the name has its whole width, " + r.Name.width.ToString("0") + " of " + nameWidth.ToString("0"));
                    var parts = new[] { r.Name, r.Middle, r.Mark, r.Button, r.Menu };
                    for (int i = 0; i < parts.Length; i++)
                    {
                        T.True(Inside(parts[i], width, r.Height), at + "part " + i + " lies inside the row: " + parts[i]);
                        for (int j = i + 1; j < parts.Length; j++)
                            T.False(Overlap(parts[i], parts[j]), at + "parts " + i + " and " + j + " do not overlap: " + parts[i] + ", " + parts[j]);
                    }
                    T.True(r.Middle.width >= (state ? ShapeRowLayout.MinSlider : ShapeRowLayout.MinPopup), at + "the slider or popup keeps its least width");
                    if (state) lines[width] = r.Lines;
                }
            T.Equal(2, lines[300f], "at 300 points a state's row goes on two lines");
            T.Equal(1, lines[500f], "at 500 points it stays on one");
        }
    }
}
