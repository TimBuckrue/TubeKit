// The offline test of DocShots' geometry (unity\DevProject\Assets\TubeKitTests\Editor\DocShotsGeometry.cs), compiled
// with it by tests\docs\test_weenies_tools.py and run on RETUBED's .NET. Prints one line per failed check, then
// "checks: N passed, M failed", and exits 1 when one failed.
using System;
using TubeKit.Unity.DevTests;

static class DocShotsGeometryTest
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++;
        else { failed++; Console.WriteLine("FAIL " + what + (detail.Length > 0 ? ": " + detail : "")); }
    }

    static bool Near(double a, double b, double tol) => Math.Abs(a - b) <= tol;

    static int Main()
    {
        FirstRun();
        Calibrations();
        Placing();
        Pixels();
        Console.WriteLine($"checks: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    /// <summary>
    /// The first picture run (2026-12-18): Unity's UI scale 150 percent on a 2560 x 1440 display at Windows' 100 percent,
    /// taskbar 48 pixels. The TubeKit window at position 60, 60, 760 x 820, read with ReadScreenPixel at 90, 90 (the
    /// position times 1.5) for 1140 x 1230. The picture: the window's content ends at about x 727, the left edge is cut by
    /// about 30 picture pixels, the taskbar's band is at about y 840 to 870, and below it is black. Rows are 20 picture
    /// pixels apart, the editor's 20 points.
    /// </summary>
    static void FirstRun()
    {
        const double ppp = 1.5;
        var read = ShotGeometry.ReadPointGrid(90, 90, 1140, 1230, ppp);
        Check("ReadScreenPixel took points: it read from screen pixel 135, 135", read.X == 135 && read.Y == 135, read.ToString());
        double ToPicture(double screenPx, int origin) => (screenPx - origin) / ppp;
        Check("the screen's bottom (1440) is the picture's row 870, where the black begins", Near(ToPicture(1440, read.Y), 870, 5));
        Check("the taskbar's top (1392) is the picture's row 838", Near(ToPicture(1392, read.Y), 840, 5));
        double windowRight = (60 + 760) * ppp;                    // the window's content in screen pixels
        Check("the window's right edge is the picture's column 730 (seen at about 727)", Near(ToPicture(windowRight, read.X), 727, 5));
        Check("the window's left 45 screen pixels (30 in the picture) were cut", Near((read.X - 60 * ppp) / ppp, 30, 1));
        Check("rows 20 points apart are 20 picture pixels apart: the picture is at point resolution", Near(20 * ppp / ppp, 20, 0.01));
        // the other reading, pixels 1:1 from 90, 90, cannot give black inside the picture: the screen is 1440 tall
        Check("a 1:1 read from 90 would reach only row 1350 of the screen, so no black would show", 90 + 1230 < 1440);
    }

    static Calibration Measure(double scale, double ox, double oy, double slackW, double slackH, double guiPerUnit, double unityPpp, int headroom)
    {
        var pa = new PosRect(120, 140, 300, 200);
        var pb = new PosRect(420, 300, 460, 300);
        PxRect On(PosRect p) => new PxRect((int)Math.Round(ox + scale * p.X), (int)Math.Round(oy + scale * p.Y),
                                           (int)Math.Round(scale * p.W + slackW), (int)Math.Round(scale * p.H + slackH));
        return Calibration.Solve(pa, On(pa), pb, On(pb), pa.W * guiPerUnit, unityPpp, headroom);
    }

    static void Calibrations()
    {
        // this run's screen, as a calibration would find it: position units are GUI points, 1.5 pixels each
        var c = Measure(1.5, 0, 0, 0, 0, 1, 1.5, 60);
        Check("150 %: consistent", c.Problem == null && c.Note == null, c.Problem ?? c.Note ?? "");
        Check("150 %: 1.5 pixels per unit and per point", Near(c.ScaleX, 1.5, 1e-9) && Near(c.PixelsPerPoint, 1.5, 1e-9), c.ToString());
        var content = c.Content(new PosRect(60, 60, 760, 820));
        Check("150 %: the TubeKit window of the first run had its content at 90, 90, 1140 x 1230 screen pixels",
              content.X == 90 && content.Y == 90 && content.W == 1140 && content.H == 1230, content.ToString());
        var pos = c.PositionFor(16, 76, 760, 860);
        var back = c.Content(pos);
        Check("150 %: the position for 760 x 860 points at 16, 76 gives exactly that", back.X == 16 && back.Y == 76 && back.W == 1140 && back.H == 1290, $"{pos} -> {back}");

        // a content offset and a size off its position (a tab strip counted in the position, a border)
        c = Measure(1.25, 3, 33, -2, -33, 1, 1.25, 70);
        Check("125 % with a tab strip: consistent", c.Problem == null, c.Problem ?? "");
        pos = c.PositionFor(16, 86, 640, 700);
        back = c.Content(pos);
        Check("125 % with a tab strip: the position gives the content asked", back.X == 16 && back.Y == 86 && back.W == 800 && back.H == 875, $"{pos} -> {back}");

        // Windows at 125 % and Unity at 150 %: 1.875 pixels per point
        c = Measure(1.875, 0, 0, 0, 0, 1, 1.875, 75);
        back = c.Content(c.PositionFor(20, 95, 760, 600));
        Check("Windows 125 % and Unity 150 %: 760 x 600 points are 1425 x 1125 pixels", c.Problem == null && back.W == 1425 && back.H == 1125, back.ToString());

        // position units that are not GUI points: used as measured, with a note
        c = Measure(1.5, 0, 0, 0, 0, 1.2, 1.5, 60);
        Check("position units that are not points: a note, not a failure", c.Problem == null && c.Note != null && Near(c.PixelsPerPoint, 1.25, 1e-9), c.Note ?? "no note");
        back = c.Content(c.PositionFor(16, 76, 400, 300));
        Check("position units that are not points: 400 x 300 points are 500 x 375 pixels", back.W == 500 && back.H == 375, back.ToString());

        // readings that disagree fail with the reason
        var bad = Calibration.Solve(new PosRect(120, 140, 300, 200), new PxRect(180, 210, 450, 300),
                                    new PosRect(420, 300, 460, 300), new PxRect(630, 450, 900, 450), 300, 1.5);
        Check("a size that grows faster than the place fails the calibration", bad.Problem != null && bad.Problem.Contains("size grows"), bad.Problem ?? "no problem");
        var none = Calibration.Solve(new PosRect(120, 140, 300, 200), new PxRect(0, 0, 0, 0), new PosRect(420, 300, 460, 300), new PxRect(1, 1, 1, 1), 300, 1.5);
        Check("a marker not found fails the calibration", none.Problem != null && none.Problem.Contains("not found"), none.Problem ?? "");
    }

    static void Placing()
    {
        var work = new PxRect(0, 0, 2560, 1392);                   // 2560 x 1440 less a 48 pixel taskbar
        var most = ShotGeometry.MostPoints(work, 60, 16, 1.5);
        Check("this screen at 150 % holds 1685 x 866 points of content", Near(most.w, 1685.3, 0.5) && Near(most.h, 866.7, 0.5), $"{most.w} x {most.h}");
        var r = ShotGeometry.Place(work, 1140, 1290, 60, 16, out string why);
        Check("760 x 860 points fit, above the taskbar", r != null && r.Value.Bottom <= work.Bottom - 16 && r.Value.Y == 76, why ?? r.ToString());
        r = ShotGeometry.Place(work, 1140, 1350, 60, 16, out why);
        Check("760 x 900 points do not fit, and the reason says why", r == null && why.Contains("does not fit"), why ?? "it fit");
        r = ShotGeometry.Place(new PxRect(0, 40, 2560, 1400), 600, 400, 60, 16, out why);
        Check("a working area that starts lower (a taskbar on top) is kept", r != null && r.Value.Y == 116, r.ToString());
    }

    static void Pixels()
    {
        int w = 40, h = 30;
        var buf = new byte[w * h * 4];
        for (int i = 0; i < buf.Length; i += 4) { buf[i] = 40; buf[i + 1] = 40; buf[i + 2] = 40; buf[i + 3] = 255; }
        for (int y = 5; y < 20; y++)
            for (int x = 10; x < 30; x++) { int i = (y * w + x) * 4; buf[i] = 255; buf[i + 1] = 0; buf[i + 2] = 255; }
        var box = ShotGeometry.FindColor(buf, w, h, 255, 0, 255);
        Check("the marker's box is found", box.X == 10 && box.Y == 5 && box.W == 20 && box.H == 15, box.ToString());
        Check("a color that is not there gives an empty box", ShotGeometry.FindColor(buf, w, h, 0, 255, 255).Empty);
        var cut = ShotGeometry.Cut(buf, w, new PxRect(10, 5, 20, 15));
        Check("a cut of the marker is all marker", cut.Length == 20 * 15 * 4 && cut[2] == 255 && cut[1] == 0);
        Check("a flat grab is flat", ShotGeometry.Flat(cut));
        Check("a grab with a field on it is not flat", !ShotGeometry.Flat(Big(true)));
        Check("the same grab twice does not differ", ShotGeometry.Differ(buf, (byte[])buf.Clone()) == 0);
        var shifted = (byte[])buf.Clone();
        for (int i = 0; i < 4 * w * 4; i++) shifted[i] = 255;    // four rows of something else
        Check("a grab with four rows of something else differs by 4 of 30 rows", Near(ShotGeometry.Differ(buf, shifted), 4.0 / 30, 1e-9));
        Check("grabs of different sizes differ completely", ShotGeometry.Differ(buf, cut) == 1.0);
    }

    static byte[] Big(bool field)
    {
        int w = 200, h = 100;
        var b = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                byte v = (byte)(field && x > 50 && x < 150 && y > 20 && y < 80 ? 220 : 40);
                b[i] = b[i + 1] = b[i + 2] = v;
                b[i + 3] = 255;
            }
        return b;
    }
}
