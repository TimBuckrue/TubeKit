// The geometry of DocShots' pictures, with no Unity in it, so tests\docs\test_weenies_tools.py runs it offline
// (tests\docs\DocShotsGeometryTest.cs). Every number is measured, never assumed:
//
//   screen pixels   physical pixels of the virtual screen, as a GDI grab of the desktop gives them (DocShotsScreen)
//   position units  what EditorWindow.position is in
//   GUI points      what a window's layout is in: one point is EditorGUIUtility.pixelsPerPoint screen pixels
//
// A calibration shows a marker window of known color at two known positions and finds its content on a grab of the
// screen, which gives, per axis: screen pixels per position unit (from the move), the content's origin for a position
// (from the place), and its size for a position size (from the resize). The first picture run, at Unity's 150 percent
// on a display at Windows' 100 percent, showed why: UnityEditorInternal.InternalEditorUtility.ReadScreenPixel takes its
// place and size in points and samples the screen on the points' grid, so a place in pixels landed 1.5 times too far
// and the picture came out at point resolution (ReadPointGrid below reproduces that run).
using System;
using System.Globalization;

namespace TubeKit.Unity.DevTests
{
    /// <summary>a rectangle of screen pixels, top-left origin, y down</summary>
    internal struct PxRect
    {
        public int X, Y, W, H;
        public PxRect(int x, int y, int w, int h) { X = x; Y = y; W = w; H = h; }
        public int Right => X + W;
        public int Bottom => Y + H;
        public bool Empty => W <= 0 || H <= 0;
        public bool Inside(PxRect o) => X >= o.X && Y >= o.Y && Right <= o.Right && Bottom <= o.Bottom;
        public override string ToString() => $"{X}, {Y}, {W} x {H}";
    }

    /// <summary>a rectangle in EditorWindow.position units</summary>
    internal struct PosRect
    {
        public double X, Y, W, H;
        public PosRect(double x, double y, double w, double h) { X = x; Y = y; W = w; H = h; }
        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0:0.##}, {1:0.##}, {2:0.##} x {3:0.##}", X, Y, W, H);
    }

    /// <summary>where a window's content lands on the screen for a position, measured</summary>
    internal sealed class Calibration
    {
        public double ScaleX, ScaleY;          // screen pixels per position unit, from the move
        public double SizeScaleX, SizeScaleY;  // screen pixels of content per position unit of size, from the resize
        public double OffsetX, OffsetY;        // content origin = Offset + Scale * position
        public double SlackW, SlackH;          // content size = SizeScale * size + Slack
        public double UnityPixelsPerPoint;     // what Unity says
        public int Headroom;                   // screen pixels from the window's outer top to its content (title, tabs)
        public string Problem;                 // null when the measurements agree
        public string Note;                    // a measurement that differs from what Unity says, used as measured

        /// <summary>screen pixels per GUI point, as measured: screen pixels per unit of size times the units per point the marker drew</summary>
        public double PixelsPerPoint;

        /// <summary>
        /// from two placements of the marker window (a at pa, b at pb, both found on the screen as ga and gb) and the GUI
        /// width the marker drew at a (its own position.width in OnGUI, in points)
        /// </summary>
        public static Calibration Solve(PosRect pa, PxRect ga, PosRect pb, PxRect gb, double guiWidthA, double unityPpp, int headroom = 0)
        {
            var c = new Calibration { UnityPixelsPerPoint = unityPpp, Headroom = headroom };
            if (ga.Empty || gb.Empty) { c.Problem = "the marker was not found on the screen at both places"; return c; }
            if (Math.Abs(pb.X - pa.X) < 1 || Math.Abs(pb.Y - pa.Y) < 1 || Math.Abs(pb.W - pa.W) < 1 || Math.Abs(pb.H - pa.H) < 1)
                throw new ArgumentException("the two placements must differ in place and size");
            c.ScaleX = (gb.X - ga.X) / (pb.X - pa.X);
            c.ScaleY = (gb.Y - ga.Y) / (pb.Y - pa.Y);
            c.SizeScaleX = (gb.W - ga.W) / (pb.W - pa.W);
            c.SizeScaleY = (gb.H - ga.H) / (pb.H - pa.H);
            c.OffsetX = ga.X - c.ScaleX * pa.X;
            c.OffsetY = ga.Y - c.ScaleY * pa.Y;
            c.SlackW = ga.W - c.SizeScaleX * pa.W;
            c.SlackH = ga.H - c.SizeScaleY * pa.H;
            // the marker drew guiWidthA points across pa.W position units
            c.PixelsPerPoint = guiWidthA > 0 ? c.SizeScaleX * pa.W / guiWidthA : 0;
            var bad = new System.Collections.Generic.List<string>();
            if (c.ScaleX <= 0.2 || c.ScaleY <= 0.2) bad.Add("the marker did not move with its position");
            if (Math.Abs(c.ScaleX - c.ScaleY) > 0.03 * c.ScaleX) bad.Add(F("the scale differs across and down ({0:0.###}, {1:0.###})", c.ScaleX, c.ScaleY));
            if (Math.Abs(c.SizeScaleX - c.ScaleX) > 0.03 * c.ScaleX || Math.Abs(c.SizeScaleY - c.ScaleY) > 0.03 * c.ScaleY)
                bad.Add(F("the size grows by {0:0.###} pixels per unit, the place by {1:0.###}", c.SizeScaleX, c.ScaleX));
            if (Math.Abs(c.SlackW) > 200 || Math.Abs(c.SlackH) > 200) bad.Add(F("the content is {0:0} x {1:0} pixels off its size", c.SlackW, c.SlackH));
            if (c.PixelsPerPoint <= 0) bad.Add("the marker drew no width");
            else if (Math.Abs(c.PixelsPerPoint - unityPpp) > 0.03 * unityPpp)
                c.Note = F("a GUI point is {0:0.###} pixels on the screen, Unity says {1:0.###}: the measured number is used", c.PixelsPerPoint, unityPpp);
            c.Problem = bad.Count == 0 ? null : string.Join("; ", bad);
            return c;
        }

        /// <summary>the screen pixels a window's content takes at a position</summary>
        public PxRect Content(PosRect p) =>
            new PxRect((int)Math.Round(OffsetX + ScaleX * p.X), (int)Math.Round(OffsetY + ScaleY * p.Y),
                       (int)Math.Round(SizeScaleX * p.W + SlackW), (int)Math.Round(SizeScaleY * p.H + SlackH));

        /// <summary>the position that puts a window's content at a screen place, with a size in GUI points</summary>
        public PosRect PositionFor(int screenX, int screenY, double wPoints, double hPoints)
        {
            double ppp = PixelsPerPoint > 0 ? PixelsPerPoint : UnityPixelsPerPoint;
            return new PosRect((screenX - OffsetX) / ScaleX, (screenY - OffsetY) / ScaleY,
                               (wPoints * ppp - SlackW) / SizeScaleX, (hPoints * ppp - SlackH) / SizeScaleY);
        }

        /// <summary>the position of a window whose size is fixed (a utility window), its content's corner at a screen place</summary>
        public PosRect PlaceFor(int screenX, int screenY, double wUnits, double hUnits) =>
            new PosRect((screenX - OffsetX) / ScaleX, (screenY - OffsetY) / ScaleY, wUnits, hUnits);

        public override string ToString() =>
            F("{0:0.###} x {1:0.###} screen pixels per position unit, a GUI point {2:0.###} pixels (Unity says {3:0.###}), content at {4:0.#} + scale x position, {5:0.#} + scale x position down, its size {7:0.#} x {8:0.#} pixels off scale x size, {6} pixels of title above it{9}",
              ScaleX, ScaleY, PixelsPerPoint, UnityPixelsPerPoint, OffsetX, OffsetY, Headroom, SlackW, SlackH, Note != null ? ". Note: " + Note : "");

        static string F(string f, params object[] a) => string.Format(CultureInfo.InvariantCulture, f, a);
    }

    internal static class ShotGeometry
    {
        /// <summary>the screen pixels ReadScreenPixel samples: it takes points and reads the points' grid (the first run)</summary>
        public static PxRect ReadPointGrid(double x, double y, int w, int h, double ppp) =>
            new PxRect((int)Math.Round(x * ppp), (int)Math.Round(y * ppp), (int)Math.Round(w * ppp), (int)Math.Round(h * ppp));

        /// <summary>
        /// where a shot's content goes: its corner at margin pixels from the working area's left and headroom + margin
        /// pixels from its top, so the window's title stays on the screen and the content above the taskbar. Null and why
        /// when it does not fit
        /// </summary>
        public static PxRect? Place(PxRect work, int contentW, int contentH, int headroom, int margin, out string why)
        {
            var r = new PxRect(work.X + margin, work.Y + margin + headroom, contentW, contentH);
            why = null;
            if (r.Right > work.Right - margin || r.Bottom > work.Bottom - margin)
            {
                why = $"its content of {contentW} x {contentH} pixels does not fit the working area {work} below {headroom} pixels of title " +
                      $"(at most {work.W - 2 * margin} x {work.H - 2 * margin - headroom} pixels)";
                return null;
            }
            return r;
        }

        /// <summary>the largest content, in GUI points, that fits the working area</summary>
        public static (double w, double h) MostPoints(PxRect work, int headroom, int margin, double ppp) =>
            ((work.W - 2 * margin) / ppp, (work.H - 2 * margin - headroom) / ppp);

        /// <summary>the box of the pixels near a color in a BGRA grab (top-down rows), or an empty one</summary>
        public static PxRect FindColor(byte[] bgra, int w, int h, byte r, byte g, byte b, int tolerance = 8)
        {
            int x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
            for (int y = 0; y < h; y++)
            {
                int row = y * w * 4;
                for (int x = 0; x < w; x++)
                {
                    int i = row + x * 4;
                    if (Math.Abs(bgra[i] - b) <= tolerance && Math.Abs(bgra[i + 1] - g) <= tolerance && Math.Abs(bgra[i + 2] - r) <= tolerance)
                    {
                        if (x < x0) x0 = x;
                        if (x > x1) x1 = x;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
                }
            }
            return x1 < 0 ? new PxRect(0, 0, 0, 0) : new PxRect(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        }

        /// <summary>the share of pixels that differ between two grabs of the same size</summary>
        public static double Differ(byte[] a, byte[] b, int tolerance = 30)
        {
            if (a == null || b == null || a.Length != b.Length || a.Length == 0) return 1.0;
            int n = 0, all = a.Length / 4;
            for (int i = 0; i < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > tolerance) n++;
            return (double)n / all;
        }

        /// <summary>whether a grab is one flat color (a window not drawn, or under another)</summary>
        public static bool Flat(byte[] bgra)
        {
            if (bgra == null || bgra.Length < 8) return true;
            int differ = 0;
            for (int i = 0; i < bgra.Length; i += 4 * 7)
                if (Math.Abs(bgra[i] - bgra[0]) + Math.Abs(bgra[i + 1] - bgra[1]) + Math.Abs(bgra[i + 2] - bgra[2]) > 15) differ++;
            return differ < 50;
        }

        /// <summary>a part of a grab (top-down BGRA rows) as its own grab</summary>
        public static byte[] Cut(byte[] bgra, int w, PxRect part)
        {
            var o = new byte[part.W * part.H * 4];
            for (int y = 0; y < part.H; y++)
                Buffer.BlockCopy(bgra, ((part.Y + y) * w + part.X) * 4, o, y * part.W * 4, part.W * 4);
            return o;
        }
    }
}
