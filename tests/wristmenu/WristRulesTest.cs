// The wrist menu module's offline test: compiled with src\WristMenu\Backend\WristMenuRules.cs on plain .NET (no Unity,
// BepInEx, or game) by test_wristmenu.py, and run. Exit 0 when every check passed.
using System;
using System.Collections.Generic;
using System.Linq;
using TubeKit.Backend;

static class WristRulesTest
{
    static int passed, failed;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) passed++;
        else
        {
            failed++;
            Console.WriteLine("FAIL " + what + (detail.Length > 0 ? ": " + detail : ""));
        }
    }

    static void Eq<T>(string what, T want, T got) => Check(what, EqualityComparer<T>.Default.Equals(want, got), $"want {want}, got {got}");

    static int Main()
    {
        States();
        Paging();
        RowScreens();
        Fields();
        Places();
        Buttons();
        Slots();
        Fit();
        Console.WriteLine($"wrist menu rules: {passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    static void States()
    {
        Eq("no state taken: the base value", 0x54420000, WristMenuRules.PickState(new int[0]));
        Eq("the game's four and another mod's 57 taken: still the base value", 0x54420000, WristMenuRules.PickState(new[] { 0, 1, 2, 3, 57 }));
        Eq("the base value taken: the next one", 0x54420001, WristMenuRules.PickState(new[] { 0, 1, 2, 3, 0x54420000 }));
        Eq("a run of taken values: the first free one", 0x54420003, WristMenuRules.PickState(new[] { 0x54420000, 0x54420001, 0x54420002 }));
        int v = WristMenuRules.PickState(null);
        Check("never 57 nor a small number nor a game value", v != 57 && v >= 1000 && v >= WristMenuRules.GameStates);
        Eq("the same taken values give the same value, whatever their order",
           WristMenuRules.PickState(new[] { 57, 0x54420000, 2 }), WristMenuRules.PickState(new[] { 2, 57, 0x54420000 }));
    }

    static void Paging()
    {
        Eq("five a screen", 5, WristMenuRules.PerScreen);
        Eq("no entries: one screen", 1, WristMenuRules.Screens(0));
        Eq("five entries: one screen", 1, WristMenuRules.Screens(5));
        Eq("six entries: two screens", 2, WristMenuRules.Screens(6));
        Eq("eleven entries: three screens", 3, WristMenuRules.Screens(11));
        WristMenuRules.Slice(7, 0, out int f0, out int c0);
        WristMenuRules.Slice(7, 1, out int f1, out int c1);
        Check("seven entries: five, then two", f0 == 0 && c0 == 5 && f1 == 5 && c1 == 2, $"{f0}+{c0}, {f1}+{c1}");
        WristMenuRules.Slice(7, 9, out int f9, out int c9);
        Check("a screen past the end is the last one", f9 == 5 && c9 == 2);
        Eq("a screen before the start is the first", 0, WristMenuRules.ClampScreen(-1, 7));
        Eq("a list that shrank keeps a screen it has", 0, WristMenuRules.ClampScreen(1, 5));
        Eq("entry six is on the second screen", 1, WristMenuRules.ScreenOf(5));
        Eq("entry five is on the first", 0, WristMenuRules.ScreenOf(4));
        Eq("the counter", "2/3", WristMenuRules.ScreenText(1, 3));
    }

    static void RowScreens()
    {
        var s = WristMenuRules.RowScreens(new float[] { 30, 30, 30 }, 100, 4);
        Check("rows that fit share a screen", s.SequenceEqual(new[] { 0 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[] { 30, 30, 30, 30 }, 100, 4);
        Check("a row that does not fit starts the next screen", s.SequenceEqual(new[] { 0, 3 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[] { 150, 20 }, 100, 4);
        Check("a row taller than the room still gets a screen", s.SequenceEqual(new[] { 0, 1 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[0], 100, 4);
        Check("no rows: one screen", s.SequenceEqual(new[] { 0 }));
        s = WristMenuRules.RowScreens(new float[] { 30, 30, 30, 30 }, new[] { true, true, false, true }, 100, 4);
        Check("a hidden row takes no room", s.SequenceEqual(new[] { 0 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[] { 30, 30, 30, 30, 30 }, new[] { true, true, false, true, true }, 100, 4);
        Check("a screen starts at a row that shows, never at a hidden one", s.SequenceEqual(new[] { 0, 4 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[] { 30, 30, 30, 30 }, new[] { true, true, true, true }, 100, 4);
        Check("every row shown: the same screens as without a mask", s.SequenceEqual(new[] { 0, 3 }), string.Join(",", s));
        s = WristMenuRules.RowScreens(new float[] { 30, 30 }, new[] { false, false }, 100, 4);
        Check("no row shows: one screen", s.SequenceEqual(new[] { 0 }), string.Join(",", s));
        Eq("row 3 is on the second screen", 1, WristMenuRules.RowScreenOf(new[] { 0, 3 }, 3));
        Eq("row 2 is on the first", 0, WristMenuRules.RowScreenOf(new[] { 0, 3 }, 2));
    }

    static void Fields()
    {
        // RowLook: 0 Toggle, 1 Labels, 2 Steps, 3 Button, 4 Label
        Eq("a toggle is the few-option field", WristField.Options, WristMenuRules.FieldOf(0));
        Eq("a labeled choice is the few-option field", WristField.Options, WristMenuRules.FieldOf(1));
        Eq("steps are the free slider", WristField.Steps, WristMenuRules.FieldOf(2));
        Eq("a button is a game button", WristField.Button, WristMenuRules.FieldOf(3));
        Eq("a label is the wrist's label", WristField.Label, WristMenuRules.FieldOf(4));
        Eq("an index below the range", 0, WristMenuRules.ClampIndex(-3, 10));
        Eq("an index past the range", 10, WristMenuRules.ClampIndex(12, 10));
        Eq("an index within", 4, WristMenuRules.ClampIndex(4, 10));
        Check("the tab shows with a page or a button, not with neither",
              WristMenuRules.TabShows(1, 0) && WristMenuRules.TabShows(0, 1) && !WristMenuRules.TabShows(0, 0));
    }

    static void Places()
    {
        int everywhere = WristMenuRules.Everywhere, hubSandbox = WristMenuRules.Hub | WristMenuRules.Sandbox;
        Eq("the Hub", WristMenuRules.Hub, WristMenuRules.PlaceOf(true, false));
        Eq("a Facility run", WristMenuRules.Facility, WristMenuRules.PlaceOf(false, true));
        Eq("any other level is a sandbox", WristMenuRules.Sandbox, WristMenuRules.PlaceOf(false, false));
        Check("a row allowed everywhere is never locked", !WristMenuRules.Locked(everywhere, WristMenuRules.Facility) && !WristMenuRules.Locked(everywhere, WristMenuRules.Hub));
        Check("a row for the Hub and sandboxes is locked in a run only",
              WristMenuRules.Locked(hubSandbox, WristMenuRules.Facility) && !WristMenuRules.Locked(hubSandbox, WristMenuRules.Hub) && !WristMenuRules.Locked(hubSandbox, WristMenuRules.Sandbox));
        Check("a row of no place is not locked (a mistake shows the row rather than hiding it)", !WristMenuRules.Locked(0, WristMenuRules.Facility));
        Eq("the reason", "Not during a run", WristMenuRules.LockedText);
    }

    static void Buttons()
    {
        Check("Sandbox Only is the default", WristMenuRules.DefaultSandboxOnly && WristMenuRules.DefaultPlaces == WristMenuRules.Sandbox);
        Check("Sandbox Only on: sandboxes only", WristMenuRules.PlacesOf(true) == WristMenuRules.Sandbox && WristMenuRules.IsSandboxOnly(WristMenuRules.Sandbox));
        Check("Sandbox Only off: everywhere", WristMenuRules.PlacesOf(false) == WristMenuRules.Everywhere && !WristMenuRules.IsSandboxOnly(WristMenuRules.Everywhere));
        Check("a default button shows in a sandbox, not the Hub or a run",
              WristMenuRules.ShowsIn(WristMenuRules.DefaultPlaces, WristMenuRules.Sandbox) && !WristMenuRules.ShowsIn(WristMenuRules.DefaultPlaces, WristMenuRules.Hub)
              && !WristMenuRules.ShowsIn(WristMenuRules.DefaultPlaces, WristMenuRules.Facility));
        Eq("a good button", null, WristMenuRules.Check("Clear_1", "Clear", true, WristMenuRules.Sandbox));
        Check("a bad ID", WristMenuRules.Check("clear me", "Clear", true, WristMenuRules.Sandbox) != null);
        Check("no name", WristMenuRules.Check("a", " ", true, WristMenuRules.Sandbox) != null);
        Check("no press", WristMenuRules.Check("a", "A", false, WristMenuRules.Sandbox) != null);
        Check("no place", WristMenuRules.Check("a", "A", true, 0) != null);
        Check("buttons by Order, then as added", WristMenuRules.Compare(-1, 9, 0, 1) < 0 && WristMenuRules.Compare(0, 1, 0, 2) < 0 && WristMenuRules.Compare(2, 1, 1, 5) > 0);
    }

    static void Slots()
    {
        // as measured in the second run: the game's row 96 x 12, its tabs 10 high at y 3, the menu from -100 to 100
        var row = new Box(-48, 2, 96, 12);
        const float w = 30.7f, h = 10f, y = 3f, gap = 1f, min = -100f, max = 100f;
        Check("a game tab's natural width", Math.Abs(TabRow.NaturalWidth(96, 3, 1, 2) - 30.67f) < 0.01);
        Check("nothing in the way: to the right of the row, level with its tabs",
              TabRow.Find(row, w, h, y, gap, min, max, new List<Box>(), out var slot, out var side, out var why)
              && side == "right" && Math.Abs(slot.X - 49) < 0.01 && Math.Abs(slot.Y - 3) < 0.01 && Math.Abs(slot.H - 10) < 0.01, $"{side} {slot} {why}");
        Check("never on the game's row", !slot.Overlaps(row));
        // the second run's things in the way
        var toggle = new Box(51.3f, 3.7f, 20, 11.3f);           // the button right of the row
        var linkedTab = new Box(-39, -4.8f, 78, 8.9f);           // the hidden linked item tab, under the row
        var linkedBar = new Box(-50, -5.6f, 100, 10.9f);         // its bar
        var obstacles = new List<Box> { toggle, linkedTab, linkedBar };
        Check("the right side taken and the menu ends: to the left, past the linked item's bar",
              TabRow.Find(row, w, h, y, gap, min, max, obstacles, out slot, out side, out why)
              && side == "left" && slot.X + slot.W <= -51 + 0.01 && slot.X >= min && !slot.Overlaps(linkedBar), $"{side} {slot} {why}");
        Check("a tab in the first right slot: the next free one to the right",
              TabRow.Find(row, w, h, y, gap, min, 200, new List<Box> { new Box(49, 3, 30, 10) }, out slot, out side, out why)
              && side == "right" && Math.Abs(slot.X - 80) < 0.01, $"{side} {slot}");
        var leftFull = new Box(-100, 0, 51, 20);
        Check("both sides full: no tab, with the reason", !TabRow.Find(row, w, h, y, gap, min, max, new List<Box> { toggle, leftFull }, out slot, out side, out why)
              && why != null && why.Contains("no free slot"), why ?? "");
        Check("a menu too narrow for a side: no tab", !TabRow.Find(row, w, h, y, gap, -60, 60, null, out slot, out side, out why) && why != null);
        Check("decoration: a shadow larger than the row", TabRow.Decoration(new Box(-57.2f, 10.4f, 115.4f, 27.5f), row, 1f));
        Check("decoration: a picture nearly see-through", TabRow.Decoration(new Box(60, 3, 10, 10), row, 0.1f));
        Check("not decoration: a button's picture", !TabRow.Decoration(toggle, row, 1f));
        Check("not decoration: a bar as wide as the row but lower", !TabRow.Decoration(linkedBar, row, 1f));
        // a scene just loaded: the row's tabs measure 0 x 0 until its layout runs. That is "not laid out", not "no room"
        Check("a row whose tabs have no size is not laid out", !TabRow.LaidOut(new List<Box> { new Box(-48, 2, 0, 0), new Box(-48, -6, 0, 0), new Box(17.3f, 3, 29.7f, 10) }));
        Check("no tabs: not laid out", !TabRow.LaidOut(new List<Box>()) && !TabRow.LaidOut(null));
        Check("tabs with sizes: laid out", TabRow.LaidOut(new List<Box> { new Box(-47, 3, 29.7f, 10), new Box(-14.8f, 3, 29.7f, 10), new Box(17.3f, 3, 29.7f, 10) }));
        // a tab too wide for either side: the reason still says why (the third run's warning was empty)
        Check("no slot tried: the reason says why", !TabRow.Find(row, 94, h, y, gap, min, max, null, out slot, out side, out why)
              && why != null && why.Contains("does not fit"), why ?? "");
        var others = new List<Box> { new Box(0, 80, 30, 20), new Box(40, 80, 30, 20) };
        Check("overlap", TabRow.Overlapped(new Box(20, 80, 30, 20), others) && !TabRow.Overlapped(new Box(70, 80, 30, 20), others));
        Check("edges that touch do not overlap", !new Box(0, 0, 10, 10).Overlaps(new Box(10, 0, 10, 10)));
    }

    static void Fit()
    {
        Check("a row of the game's own tabs only is not crowded", !TabFit.Crowded(0));
        // the fifth run: the game's dividers in the row counted as foreign, so the plain row was fitted
        Check("a game divider (no tab, nothing of a mod) is not another mod's tab", !TabFit.Foreign(false, -1, false));
        Check("the game's Kit, Work, and Game tabs are not", !TabFit.Foreign(true, 0, false) && !TabFit.Foreign(true, 1, false) && !TabFit.Foreign(true, 2, false));
        Check("a tab with another mod's state (57) is", TabFit.Foreign(true, 57, false));
        Check("a copy of a game tab with a mod's component on it is, whatever its state", TabFit.Foreign(true, 2, true));
        Check("a mod's own object without a tab is", TabFit.Foreign(false, -1, true));
        Check("another mod's tab in the row crowds it", TabFit.Crowded(1) && TabFit.Crowded(2));
        Eq("not crowded and never fitted: TubeKit does nothing", FitStep.None, TabFit.Step(false, true, false));
        Eq("not crowded, switch off: nothing", FitStep.None, TabFit.Step(false, false, false));
        Eq("crowded: fit", FitStep.Fit, TabFit.Step(true, true, false));
        Eq("crowded and fitted: keep fitting (a label added later gets fitted too)", FitStep.Fit, TabFit.Step(true, true, true));
        Eq("crowded but the switch off: nothing changed", FitStep.None, TabFit.Step(true, false, false));
        Eq("fitted, then the switch turned off: put back", FitStep.Restore, TabFit.Step(true, false, true));
        Eq("fitted, then the other tab gone: put back", FitStep.Restore, TabFit.Step(false, true, true));
        Eq("the game's own size of a label that does not size itself", 4f, TabFit.BaseSize(false, 4f, 9f));
        Eq("of a label that sizes itself: its largest size", 9f, TabFit.BaseSize(true, 4f, 9f));
        Check("the floor is 60 percent of the game's size", Math.Abs(TabFit.Floor(5f) - 3f) < 1e-4 && Math.Abs(TabFit.FloorPart - 0.6f) < 1e-6);
    }
}
