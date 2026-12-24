// The rows under Shapes in TubeKit Hand Shapes' inspector, laid out by hand so a state's name is never cut: the name
// column is as wide as the grip's longest name, the middle control (a state's slider, Main's popup) takes what is left,
// and the fixed parts (a state's mark, the Own or Reset button, the options button) keep their widths. When the name and
// the rest do not fit on one line, the row takes two: the name alone, then the rest under it, indented. A pure function of
// the row's width, so a test measures it without a window.
using System;
using UnityEditor;
using UnityEngine;

namespace TubeKit.Unity.Editor
{
    internal sealed class ShapeRowRects
    {
        internal Rect Name, Middle, Mark, Button, Menu;
        internal int Lines = 1;
        internal float Height;
    }

    internal static class ShapeRowLayout
    {
        internal const float Gap = 4f, Indent = 18f, MinName = 110f, MinSlider = 60f, MinPopup = 80f;
        internal const float MarkWidth = 46f, ButtonWidth = 56f, MenuWidth = 18f;

        /// <summary>The name column's width: the widest name of the rows, as measure gives it, plus the checkbox, at least MinName.</summary>
        internal static float NameWidth(System.Collections.Generic.IEnumerable<string> names, Func<string, float> measure)
        {
            float w = 0f;
            foreach (var n in names) w = Mathf.Max(w, measure(n));
            return Mathf.Max(MinName, w + Indent + 2f);
        }

        /// <summary>
        /// A name's width without a GUI: a generous width per character of Unity's default label font (capitals, digits,
        /// and underscores 8, other letters 7). Used where no style can measure, such as a batch run.
        /// </summary>
        internal static float Estimate(string name)
        {
            float w = 0f;
            foreach (char ch in name ?? "") w += char.IsUpper(ch) || char.IsDigit(ch) || ch == '_' ? 8f : 7f;
            return w;
        }

        /// <summary>
        /// A name's width in the label style when Unity's GUI can measure it (inside OnGUI), else the estimate. Never
        /// throws: a style that is not there yet, as before an inspector's first draw, gives the estimate.
        /// </summary>
        internal static float Measure(string name)
        {
            try
            {
                var style = EditorStyles.label;
                if (style != null) return Mathf.Max(style.CalcSize(new GUIContent(name)).x, 1f);
            }
            catch (Exception) { }
            return Estimate(name);
        }

        /// <summary>
        /// The rects of one row in a row of that width, from x 0 and y 0. withMark: a state's row (slider, mark), else
        /// Main's (popup, no mark). line: one line's height.
        /// </summary>
        internal static ShapeRowRects Rects(float width, float nameWidth, bool withMark, float line)
        {
            var r = new ShapeRowRects();
            float fixedRest = (withMark ? MarkWidth + Gap : 0f) + ButtonWidth + Gap + MenuWidth;
            float minMiddle = withMark ? MinSlider : MinPopup;
            bool oneLine = nameWidth + Gap + minMiddle + Gap + fixedRest <= width;
            float x, y;
            if (oneLine)
            {
                r.Name = new Rect(0f, 0f, nameWidth, line);
                x = nameWidth + Gap;
                y = 0f;
            }
            else
            {
                r.Lines = 2;
                r.Name = new Rect(0f, 0f, width, line);
                x = Indent;
                y = line + 2f;
            }
            float middle = Mathf.Max(minMiddle, width - x - Gap - fixedRest);
            r.Middle = new Rect(x, y, middle, line);
            x += middle + Gap;
            if (withMark)
            {
                r.Mark = new Rect(x, y, MarkWidth, line);
                x += MarkWidth + Gap;
            }
            r.Button = new Rect(x, y, ButtonWidth, line);
            x += ButtonWidth + Gap;
            r.Menu = new Rect(x, y, MenuWidth, line);
            r.Height = y + line;
            return r;
        }

        /// <summary>The rects moved to where the row was laid out.</summary>
        internal static Rect At(Rect r, Rect row) => new Rect(row.x + r.x, row.y + r.y, r.width, r.height);
    }
}
