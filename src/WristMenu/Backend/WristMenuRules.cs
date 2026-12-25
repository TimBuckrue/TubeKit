// The wrist menu's rules that need neither Unity, BepInEx, nor the game: the state value TubeKit's page takes, the pages
// of the RETUBED list, the screens of a settings page's rows, where the RETUBED tab goes in the tab row, the places a button
// shows in, and how a settings row maps onto the wrist's own fields. tests\wristmenu\ compiles this file on plain .NET
// and runs it, so keep it free of every other reference (System only, C# 9).
//
// The rules:
//   - TubeKit's page takes a state value no one else has: never one of the game's four, never a small number another
//     mod may use (another mod's tab uses 57), the first free one from 0x54420000 ("TB") upward, per handler;
//   - the RETUBED list shows five entries a screen, the mods' own buttons first, then the settings pages;
//   - the RETUBED tab never joins the game's tab row (a layout group: a fourth child squeezes the game's tabs). It goes
//     beside the row, at its height: the first free slot to the right, then to the left, within the menu. No free slot
//     adds no tab, with one line in the log. The choice is one function, TabRow.Find;
//   - TubeKit moves only its own tab: when something comes to overlap it, its own takes the next free slot.
using System;
using System.Collections.Generic;

namespace TubeKit.Backend
{
    /// <summary>the wrist field a settings row is built as</summary>
    internal enum WristField
    {
        /// <summary>the game's few-option field (a fixed slider with one label per value): toggles and labeled choices</summary>
        Options,
        /// <summary>the game's free slider in whole steps 0..Count, its read-out written by TubeKit</summary>
        Steps,
        /// <summary>a copy of one of the game's own wrist buttons</summary>
        Button,
        /// <summary>the game's wrist label</summary>
        Label,
    }

    internal static class WristMenuRules
    {
        /// <summary>the first state value TubeKit tries ("TB" in hex, then zeros)</summary>
        internal const int StateBase = 0x54420000;

        /// <summary>the game's own state values (Wearables, WorkOrders, Scene, LinkedObject)</summary>
        internal const int GameStates = 4;

        /// <summary>the game's Scene state, whose tab and page are the templates</summary>
        internal const int SceneState = 2;

        /// <summary>entries a screen of the RETUBED list (by design)</summary>
        internal const int PerScreen = 5;

        /// <summary>the RETUBED tab's text</summary>
        internal const string TabText = "RETUBED";

        /// <summary>the widest counter the list's slot is made for</summary>
        internal const string WidestCounter = "10/10";

        /// <summary>the controls' texts</summary>
        internal const string Back = "Back", Previous = "Previous", Next = "Next";

        /// <summary>the reason a locked row shows in a Facility run</summary>
        internal const string LockedText = "Not during a run";

        /// <summary>the names of TubeKit's objects, so a reader of the hierarchy (and the self-test) finds them</summary>
        internal const string TabName = "TubeKit_ModsTab", PageName = "TubeKit_ModsPage", RowName = "TubeKit_TabRow";

        /// <summary>how often TubeKit checks its own tab against the others (another mod may add one later)</summary>
        internal const float KeepEverySeconds = 0.5f;

        // the places (the values of WristButtonPlaces and SettingsPlaces)
        internal const int Hub = 1, Sandbox = 2, Facility = 4, Everywhere = Hub | Sandbox | Facility;

        /// <summary>a button's Sandbox Only when the mod does not say: on, as on the VendO</summary>
        internal const bool DefaultSandboxOnly = true;

        internal const int DefaultPlaces = DefaultSandboxOnly ? Sandbox : Everywhere;

        internal static int PlacesOf(bool sandboxOnly) => sandboxOnly ? Sandbox : Everywhere;

        internal static bool IsSandboxOnly(int showIn) => showIn == Sandbox;

        internal static int PlaceOf(bool inHub, bool inFacilityRun) => inHub ? Hub : inFacilityRun ? Facility : Sandbox;

        internal static bool ShowsIn(int places, int place) => (places & place) != 0;

        internal static string PlaceName(int place) => place == Hub ? "Hub" : place == Facility ? "Facility" : "sandbox";

        /// <summary>a row is locked here when its places do not include the place (a row of no place is never locked)</summary>
        internal static bool Locked(int allowedIn, int place) => (allowedIn & Everywhere) != 0 && !ShowsIn(allowedIn, place);

        /// <summary>
        /// the state value for TubeKit's page in a handler: the first value from StateBase upward that is not taken. Taken
        /// are the game's own values, every page's state, and every tab's state of the handler
        /// </summary>
        internal static int PickState(IEnumerable<int> taken)
        {
            var set = new HashSet<int>();
            if (taken != null) foreach (var t in taken) set.Add(t);
            for (int v = StateBase; v < int.MaxValue; v++)
                if (v >= GameStates && !set.Contains(v)) return v;
            throw new InvalidOperationException("no state value is free");
        }

        /// <summary>the number of screens of a list of n entries, at least 1</summary>
        internal static int Screens(int n, int perScreen = PerScreen) => n <= 0 ? 1 : (n + perScreen - 1) / perScreen;

        /// <summary>a screen number kept within the list</summary>
        internal static int ClampScreen(int screen, int n, int perScreen = PerScreen)
        {
            int last = Screens(n, perScreen) - 1;
            return screen < 0 ? 0 : screen > last ? last : screen;
        }

        /// <summary>the first entry and the count of a screen</summary>
        internal static void Slice(int n, int screen, out int first, out int count, int perScreen = PerScreen)
        {
            screen = ClampScreen(screen, n, perScreen);
            first = screen * perScreen;
            count = Math.Max(0, Math.Min(perScreen, n - first));
        }

        /// <summary>the screen that shows entry i</summary>
        internal static int ScreenOf(int i, int perScreen = PerScreen) => i < 0 ? 0 : i / perScreen;

        /// <summary>"2/3": the screen and the count, shown only when there is more than one</summary>
        internal static string ScreenText(int screen, int screens) => (screen + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" +
                                                                      screens.ToString(System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// the screens of a settings page's rows: the index of each screen's first row. Rows go on a screen while their
        /// heights and the spacing fit the room, and every screen holds at least one row
        /// </summary>
        internal static List<int> RowScreens(IList<float> heights, float room, float spacing)
        {
            var starts = new List<int> { 0 };
            float used = 0f;
            int onScreen = 0;
            for (int i = 0; i < (heights?.Count ?? 0); i++)
            {
                float h = Math.Max(0f, heights[i]);
                float need = onScreen == 0 ? h : used + spacing + h;
                if (onScreen > 0 && need > room + 0.01f)
                {
                    starts.Add(i);
                    used = h;
                    onScreen = 1;
                    continue;
                }
                used = need;
                onScreen++;
            }
            return starts;
        }

        /// <summary>
        /// the same with rows hidden for now (a row of TubeKit's own pages shown only sometimes): a hidden row takes no room
        /// and starts no screen. Each start is the index of a row that shows. No row shows: one screen at 0
        /// </summary>
        internal static List<int> RowScreens(IList<float> heights, IList<bool> shown, float room, float spacing)
        {
            var at = new List<int>();
            var hs = new List<float>();
            for (int i = 0; i < (heights?.Count ?? 0); i++)
                if (shown == null || i >= shown.Count || shown[i]) { at.Add(i); hs.Add(heights[i]); }
            var starts = RowScreens(hs, room, spacing);
            if (at.Count == 0) return starts;
            for (int i = 0; i < starts.Count; i++) starts[i] = at[starts[i]];
            return starts;
        }

        /// <summary>the screen of a row given the screens' first rows</summary>
        internal static int RowScreenOf(IList<int> starts, int row)
        {
            int s = 0;
            for (int i = 0; i < starts.Count; i++) if (starts[i] <= row) s = i;
            return s;
        }

        /// <summary>the wrist field of a row look (RowLook as a number: 0 Toggle, 1 Labels, 2 Steps, 3 Button, 4 Label)</summary>
        internal static WristField FieldOf(int look)
        {
            switch (look)
            {
                case 0:
                case 1: return WristField.Options;
                case 2: return WristField.Steps;
                case 3: return WristField.Button;
                default: return WristField.Label;
            }
        }

        /// <summary>a step row's index kept within 0..count</summary>
        internal static int ClampIndex(int index, int count) => index < 0 ? 0 : index > count ? Math.Max(0, count) : index;

        /// <summary>whether the RETUBED tab shows: something is on its list</summary>
        internal static bool TabShows(int pagesShown, int buttonsShown) => pagesShown + buttonsShown > 0;

        /// <summary>null when a button definition can show, else why not</summary>
        internal static string Check(string id, string name, bool hasPress, int showIn)
        {
            if (!IsId(id)) return "its ID '" + (id ?? "") + "' must be letters, digits, and underscores";
            if (string.IsNullOrEmpty(name) || name.Trim().Length == 0) return "it has no name";
            if (!hasPress) return "it has no press action";
            if ((showIn & Everywhere) == 0) return "its ShowIn names no place";
            return null;
        }

        internal static bool IsId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            foreach (char c in id)
                if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }

        /// <summary>buttons by Order, then by the order they were added</summary>
        internal static int Compare(int orderA, long seqA, int orderB, long seqB) =>
            orderA != orderB ? orderA.CompareTo(orderB) : seqA.CompareTo(seqB);
    }

    /// <summary>a rectangle in the tab row's space (x, y the lower left corner)</summary>
    internal struct Box
    {
        internal float X, Y, W, H;

        internal Box(float x, float y, float w, float h) { X = x; Y = y; W = w; H = h; }

        internal float CenterX => X + W * 0.5f;

        /// <summary>the boxes share more than a sliver (a tenth of a unit)</summary>
        internal bool Overlaps(Box o) => X < o.X + o.W - 0.1f && o.X < X + W - 0.1f && Y < o.Y + o.H - 0.1f && o.Y < Y + H - 0.1f;

        /// <summary>this box lies inside the other, within a tenth of a unit</summary>
        internal bool Inside(Box o) => X >= o.X - 0.1f && Y >= o.Y - 0.1f && X + W <= o.X + o.W + 0.1f && Y + H <= o.Y + o.H + 0.1f;

        internal Box MovedBy(float dx) => new Box(X + dx, Y, W, H);

        public override string ToString() =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1} x {3:F1})", X, Y, W, H);
    }

    /// <summary>
    /// where the RETUBED tab goes: beside the game's tab row, at the row's own height and a game tab's size, never inside it
    /// (the row is a layout group just wide enough for its three tabs, and a fourth child squeezed them and wrapped
    /// "Work" in the first run). This is the one place to change it
    /// </summary>
    internal static class TabRow
    {
        /// <summary>
        /// The first free slot for a tab of w x h at the height y: to the right of the game's row first, from its right
        /// edge with the gap, then past each thing in the way, while the slot lies within the menu (minX to maxX). Then
        /// to the left of the row the same way. Free means it overlaps no obstacle (other tabs, the bars they sit in, and
        /// the menu's shown texts and pictures that are not decoration). False with why when no slot is free.
        /// </summary>
        internal static bool Find(Box row, float w, float h, float y, float gap, float minX, float maxX, IList<Box> obstacles,
                                  out Box slot, out string side, out string why)
        {
            slot = default(Box);
            side = null;
            why = null;
            if (w <= 0.1f || h <= 0.1f) { why = $"a tab of {w:F1} x {h:F1} has no size"; return false; }
            var tried = new List<string>();
            // to the right
            float x = row.X + row.W + gap;
            for (int guard = 0; guard < 64 && x + w <= maxX + 0.1f; guard++)
            {
                var c = new Box(x, y, w, h);
                if (!Hit(c, obstacles, out var hit)) { slot = c; side = "right"; return true; }
                tried.Add($"right {c} hits {hit}");
                x = Math.Max(x + 0.5f, hit.X + hit.W + gap);
            }
            // to the left
            float right = row.X - gap;
            for (int guard = 0; guard < 64 && right - w >= minX - 0.1f; guard++)
            {
                var c = new Box(right - w, y, w, h);
                if (!Hit(c, obstacles, out var hit)) { slot = c; side = "left"; return true; }
                tried.Add($"left {c} hits {hit}");
                right = Math.Min(right - 0.5f, hit.X - gap);
            }
            why = $"no free slot beside the game's tab row within the menu ({minX:F1} to {maxX:F1}): " + (tried.Count > 0 ? string.Join(", ", tried.ToArray())
                : $"a tab {w:F1} wide does not fit between the row ({row.X:F1} to {row.X + row.W:F1}) and either edge");
            return false;
        }

        /// <summary>the game's tabs have their sizes: the row was laid out. A row whose tabs measure 0 x 0 is not laid out yet
        /// (a scene just loaded), which is not "no room"</summary>
        internal static bool LaidOut(IList<Box> gameTabs)
        {
            if (gameTabs == null || gameTabs.Count == 0) return false;
            foreach (var t in gameTabs) if (t.W <= 0.1f || t.H <= 0.1f) return false;
            return true;
        }

        static bool Hit(Box c, IList<Box> obstacles, out Box hit)
        {
            hit = default(Box);
            if (obstacles == null) return false;
            foreach (var o in obstacles)
                if (c.Overlaps(o)) { hit = o; return true; }
            return false;
        }

        /// <summary>
        /// a picture that is decoration, not something a player sees a tab collide with: a plate or shadow at least as
        /// large as the whole tab row, or one nearly see-through
        /// </summary>
        internal static bool Decoration(Box picture, Box row, float alpha) =>
            (picture.W >= row.W - 0.1f && picture.H >= row.H - 0.1f) || alpha < 0.2f;

        /// <summary>true when the box overlaps any of the others</summary>
        internal static bool Overlapped(Box own, IList<Box> others)
        {
            if (others == null) return false;
            foreach (var o in others) if (own.Overlaps(o)) return true;
            return false;
        }

        /// <summary>a game tab's natural width: the row's width shared by its tabs, less the gaps and the padding</summary>
        internal static float NaturalWidth(float rowWidth, int tabs, float spacing, float padding) =>
            tabs <= 0 ? rowWidth : Math.Max(0f, (rowWidth - padding - spacing * (tabs - 1)) / tabs);
    }

    /// <summary>what TubeKit does to the labels of the game's tab row in one look</summary>
    internal enum FitStep
    {
        /// <summary>nothing: the row is the game's own and TubeKit changed nothing in it</summary>
        None,
        /// <summary>fit every label in the row on one line (another mod's tab crowds it)</summary>
        Fit,
        /// <summary>put back the settings the labels had before (the row is no longer crowded, or the switch is off)</summary>
        Restore,
    }

    /// <summary>
    /// the labels of a crowded tab row. Another mod's tab in the game's tab row (a layout group sized for three tabs)
    /// makes every tab narrower, and the game's labels, set up to wrap, break in two ("Wor" / "k"). Only then, and only
    /// while the PC's owner leaves [WristMenu] FitCrowdedTabs on, TubeKit fits each label of that row on one line: no
    /// wrapping, the text sized down only as far as needed and never below a floor, and cut with an ellipsis rather than
    /// wrapped when even the floor does not fit. With no other mod's tab in the row, TubeKit changes nothing, and it puts
    /// back exactly what it recorded when the row is no longer crowded
    /// </summary>
    internal static class TabFit
    {
        /// <summary>the smallest a label is drawn, as a part of the game's own size</summary>
        internal const float FloorPart = 0.6f;

        /// <summary>the game's own size of a label: its largest size when it sizes itself, else its size</summary>
        internal static float BaseSize(bool autoSize, float fontSize, float fontSizeMax) => autoSize ? fontSizeMax : fontSize;

        internal static float Floor(float baseSize) => baseSize * FloorPart;

        /// <summary>
        /// a child of the game's row is another mod's tab: a tab whose state is not one of the game's four, or anything a
        /// mod put a component on. The game's own dividers (no tab, nothing of a mod) never count
        /// </summary>
        internal static bool Foreign(bool isTab, int state, bool modMade) => modMade || (isTab && (state < 0 || state >= WristMenuRules.GameStates));

        /// <summary>the row is crowded: a shown tab in it is not one of the game's own</summary>
        internal static bool Crowded(int otherTabsShown) => otherTabsShown > 0;

        /// <summary>what to do now: fit while the row is crowded and the switch is on, put back once it is not, else nothing</summary>
        internal static FitStep Step(bool crowded, bool switchOn, bool fitted)
        {
            if (crowded && switchOn) return FitStep.Fit;
            return fitted ? FitStep.Restore : FitStep.None;
        }
    }
}
