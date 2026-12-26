// The wrist test mod's suites. The menu is held open in front of the head camera (run.OpenWristMenu) and worked as the
// player does: tabs, entries, and rows through their own buttons and fields. Pictures prove that what the components say
// is really drawn: the pixels of each tab's and row's text inside its rect on the picture.
//
// This is a test mod: it reads the game's wrist menu objects directly to check them. A real mod never needs to.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.SharedUI;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TubeKitWristTest
{
    /// <summary>reading the game's wrist menu, for the checks</summary>
    internal static class Wrist
    {
        internal const string IndoorRange = "extref://footlong.base/Scene/Sandbox_IndoorRange";
        internal const int Neighbor = 57;
        /// <summary>the fewest pixels of a text that count as drawn on a picture</summary>
        internal const int MinPixels = 15;
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        static readonly FieldInfo pagesField = typeof(WristMenuStateHandler).GetField("_pages", Any);
        static readonly FieldInfo tabHandler = typeof(WristMenuStateButton).GetField("_wristMenuStateHandler", Any);
        static readonly FieldInfo tabState = typeof(WristMenuStateButton).GetField("_wristMenuState", Any);
        static readonly FieldInfo openField = typeof(WristMenuManager).GetField("wristMenuOpen", Any);

        internal static WristMenuStateHandler Live()
        {
            foreach (var m in UnityEngine.Object.FindObjectsByType<WristMenuManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                var open = m != null && m.isActiveAndEnabled ? openField.GetValue(m) as GameObject : null;
                var h = open != null ? open.GetComponentInChildren<WristMenuStateHandler>(true) : null;
                if (h != null) return h;
            }
            return null;
        }

        internal static List<WristMenuStateButton> Tabs(WristMenuStateHandler h) =>
            UnityEngine.Object.FindObjectsByType<WristMenuStateButton>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .Where(b => b != null && tabHandler.GetValue(b) as WristMenuStateHandler == h).ToList();

        internal static int StateOf(WristMenuStateButton b) => Convert.ToInt32(tabState.GetValue(b));

        internal static TMP_Text TextOf(Component c) => c != null ? c.GetComponentInChildren<TMP_Text>(true) : null;

        internal static string Label(Component c) => TextOf(c)?.text;

        internal static List<WristMenuPage> Pages(WristMenuStateHandler h) => ((IList)pagesField.GetValue(h)).OfType<WristMenuPage>().Where(p => p != null).ToList();

        internal static List<WristMenuStateButton> Ours(WristMenuStateHandler h) => Tabs(h).Where(b => b.name == "TubeKit_ModsTab").ToList();

        internal static WristMenuPage OurPage(WristMenuStateHandler h) => Pages(h).FirstOrDefault(p => p.name == "TubeKit_ModsPage");

        /// <summary>the pages shown whole now, by state</summary>
        internal static List<int> Shown(WristMenuStateHandler h) =>
            Pages(h).Where(p => p.gameObject.activeInHierarchy && Mathf.Abs(p.transform.localScale.x - 1f) < 0.01f).Select(p => (int)p.State).ToList();

        internal static void Click(Component c) => c.GetComponent<ReactiveButton>().OnPointerClick(new PointerEventData(EventSystem.current));

        internal static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        internal static IEnumerator Slide() { yield return new WaitForSecondsRealtime(0.5f); }

        /// <summary>
        /// after a tab press: waits up to 3 s (the page's slide runs in game time, slower than real time when frames are
        /// slow) until the page of that state alone is shown whole, then records the check with every page's state, its
        /// object on or off, and its scale, the menu's current state, the time scale, and how long it took
        /// </summary>
        internal static IEnumerator ShowsOnly(SelfTestRun run, WristMenuStateHandler h, int state, string what)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 3f && !Shown(h).SequenceEqual(new[] { state })) yield return null;
            bool ok = Shown(h).SequenceEqual(new[] { state });
            string pages = string.Join(", ", Pages(h).Select(p => $"{(int)p.State} {(p.gameObject.activeInHierarchy ? "on" : "off")} {p.transform.localScale.x:F2}"));
            run.Check(what, ok, $"shown [{string.Join(" ", Shown(h))}] after {Time.realtimeSinceStartup - t0:F2} s, wanted {state}; menu state {(int)h.CurrentState}, " +
                                $"menu {(h.gameObject.activeInHierarchy ? "open" : "closed")}, time scale {Time.timeScale}, pages: {pages}");
        }

        /// <summary>the boxes of rects in one rect's space</summary>
        internal static Rect BoxIn(RectTransform r, RectTransform space)
        {
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var pts = c.Select(w => (Vector2)space.InverseTransformPoint(w)).ToArray();
            float x0 = pts.Min(p => p.x), y0 = pts.Min(p => p.y), x1 = pts.Max(p => p.x), y1 = pts.Max(p => p.y);
            return new Rect(x0, y0, x1 - x0, y1 - y0);
        }

        internal static bool Overlap(Rect a, Rect b) => a.xMin < b.xMax - 0.1f && b.xMin < a.xMax - 0.1f && a.yMin < b.yMax - 0.1f && b.yMin < a.yMax - 0.1f;

        internal static bool Inside(Rect a, Rect b) => a.xMin >= b.xMin - 0.1f && a.yMin >= b.yMin - 0.1f && a.xMax <= b.xMax + 0.1f && a.yMax <= b.yMax + 0.1f;

        /// <summary>the game's own tab row: the parent of the game's Game tab</summary>
        internal static RectTransform GameRow(WristMenuStateHandler h) =>
            Tabs(h).Where(b => StateOf(b) == 2 && b.name != "TubeKit_ModsTab").Select(b => b.transform.parent as RectTransform).FirstOrDefault();

        /// <summary>the game's three tabs in its row (not TubeKit's, not another mod's)</summary>
        internal static List<WristMenuStateButton> GameTabs(WristMenuStateHandler h)
        {
            var row = GameRow(h);
            return Tabs(h).Where(b => b.transform.parent == row && StateOf(b) < 3 && b.name != "TubeKit_ModsTab").ToList();
        }

        /// <summary>the lines a text is drawn on now, or -1 when it is not shown</summary>
        internal static int Lines(TMP_Text t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return -1;
            t.ForceMeshUpdate();
            return t.textInfo.lineCount;
        }

        /// <summary>the box a text's drawn characters take, in a space</summary>
        internal static Rect Drawn(TMP_Text t, RectTransform space)
        {
            t.ForceMeshUpdate();
            var b = t.textBounds;
            var pts = new[] { new Vector3(b.min.x, b.min.y), new Vector3(b.max.x, b.max.y) }
                .Select(p => (Vector2)space.InverseTransformPoint(t.transform.TransformPoint(p))).ToArray();
            return Rect.MinMaxRect(Mathf.Min(pts[0].x, pts[1].x), Mathf.Min(pts[0].y, pts[1].y), Mathf.Max(pts[0].x, pts[1].x), Mathf.Max(pts[0].y, pts[1].y));
        }

        internal static Rect Grow(Rect r, float by) => new Rect(r.x - by, r.y - by, r.width + 2 * by, r.height + 2 * by);

        /// <summary>each game tab's rect in the row's space and the lines of its text</summary>
        internal static List<string> GameTabState(WristMenuStateHandler h)
        {
            var row = GameRow(h);
            if (row != null) UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(row);
            return GameTabs(h).OrderBy(b => b.transform.GetSiblingIndex())
                .Select(b => $"{Label(b)} {BoxIn((RectTransform)b.transform, row)} {Lines(TextOf(b))} line(s)").ToList();
        }

        /// <summary>
        /// the game's tabs with TubeKit's tab and without it (switched off a moment): the same rects and lines. Then each
        /// game tab's text on one line (when no other mod squeezes the row), and TubeKit's tab outside the game's row
        /// </summary>
        internal static IEnumerator GameTabsUntouched(SelfTestRun run, WristMenuStateHandler h, string where, bool othersInRow)
        {
            var ours = Ours(h).FirstOrDefault();
            if (!run.Check(where + ": the RETUBED tab is there", ours != null)) yield break;
            var with = GameTabState(h);
            ours.gameObject.SetActive(false);
            yield return null;
            var without = GameTabState(h);
            ours.gameObject.SetActive(true);
            yield return null;
            run.Check(where + ": the game's tabs keep their rects and lines with the RETUBED tab", with.SequenceEqual(without) && with.Count == 3,
                $"with: {string.Join(", ", with)}; without: {string.Join(", ", without)}");
            var lines = GameTabs(h).Select(b => Label(b) + " " + Lines(TextOf(b))).ToList();
            if (othersInRow) run.Log(where + ": another mod's tab is in the game's row: " + string.Join(", ", lines));
            else run.Check(where + ": each game tab's text is on one line", GameTabs(h).All(b => Lines(TextOf(b)) == 1), string.Join(", ", lines));
            run.Check(where + ": the RETUBED tab is beside the game's row, at its tabs' height, within the menu, on no other tab", BesideRow(h, out string detail), detail);
        }

        /// <summary>the shown tabs of the game's tab row (another mod's among them) and each one's label</summary>
        internal static List<KeyValuePair<RectTransform, TMP_Text>> RowLabels(WristMenuStateHandler h)
        {
            var list = new List<KeyValuePair<RectTransform, TMP_Text>>();
            var row = GameRow(h);
            if (row == null) return list;
            foreach (Transform c in row)
            {
                var t = c.gameObject.activeInHierarchy ? c.GetComponentInChildren<TMP_Text>(false) : null;
                if (t != null) list.Add(new KeyValuePair<RectTransform, TMP_Text>((RectTransform)c, t));
            }
            return list;
        }

        static readonly System.Text.RegularExpressions.Regex labelLine =
            new System.Text.RegularExpressions.Regex(@"label '(.*?)' now (.*?), margins .*?, recorded (.*)$", System.Text.RegularExpressions.RegexOptions.Multiline);
        static readonly System.Text.RegularExpressions.Regex fittedLine = new System.Text.RegularExpressions.Regex(@"fitted by TubeKit: (\d+)");

        /// <summary>from WristMenuReport: each row label's settings now and as TubeKit recorded them ("none": never changed)</summary>
        internal static Dictionary<string, KeyValuePair<string, string>> Labels(string report, out int fitted)
        {
            var d = new Dictionary<string, KeyValuePair<string, string>>();
            var f = fittedLine.Match(report ?? "");
            fitted = f.Success ? int.Parse(f.Groups[1].Value) : -1;
            foreach (System.Text.RegularExpressions.Match m in labelLine.Matches(report ?? ""))
                d[m.Groups[1].Value] = new KeyValuePair<string, string>(m.Groups[2].Value, m.Groups[3].Value.Trim());
            return d;
        }

        /// <summary>the pixels on the last picture in the top or bottom quarter of a tab: a second line of its label would
        /// draw in the bottom one</summary>
        internal static int Quarter(SelfTestRun run, RectTransform tab, bool bottom)
        {
            var go = new GameObject(bottom ? "TubeKitTest_Bottom" : "TubeKitTest_Top", typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(tab, false);
            rt.anchorMin = new Vector2(0f, bottom ? 0f : 0.75f);
            rt.anchorMax = new Vector2(1f, bottom ? 0.25f : 1f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            int n = run.PixelsIn(rt);
            UnityEngine.Object.Destroy(go);
            return n;
        }

        /// <summary>
        /// with no other mod's tab in the row, TubeKit changed none of the game's tab labels: it fitted none, recorded
        /// none, and their settings are those of the first look (plain: the first look's, kept by the caller)
        /// </summary>
        internal static void LabelsUntouched(SelfTestRun run, string where, ref Dictionary<string, string> plain)
        {
            var labels = Labels(run.WristMenuReport(), out int fitted);
            run.Check(where + ": TubeKit changed none of the game's tab labels", fitted == 0 && labels.Count >= 3 && labels.Values.All(v => v.Value == "none"),
                $"fitted {fitted}, {string.Join("; ", labels.Select(kv => kv.Key + ": " + kv.Value.Key + ", recorded " + kv.Value.Value))}");
            var now = labels.ToDictionary(kv => kv.Key, kv => kv.Value.Key);
            if (plain == null) { plain = now; return; }
            var before = plain;
            run.Check(where + ": the game's tab labels have the settings of the first look", now.Count == before.Count && now.All(kv => before.TryGetValue(kv.Key, out var b) && b == kv.Value),
                $"now {string.Join("; ", now.Select(kv => kv.Key + ": " + kv.Value))}");
        }

        /// <summary>waits up to 3 s until the live menu's RETUBED tab is shown (placed once the game's row is laid out)</summary>
        internal static IEnumerator Placed(SelfTestRun run)
        {
            float end = Time.realtimeSinceStartup + 3f;
            while (Time.realtimeSinceStartup < end)
            {
                var h = Live();
                if (h != null && Ours(h).Any(b => b.gameObject.activeInHierarchy)) yield break;
                yield return null;
            }
            run.Log("the RETUBED tab is not shown after 3 s");
        }

        /// <summary>the RETUBED tab's place and size in the space of the game's row's parent, shown, rounded to a tenth</summary>
        internal static string ModsPlace(WristMenuStateHandler h)
        {
            var ours = Ours(h).FirstOrDefault();
            var row = GameRow(h);
            if (ours == null || row == null || !ours.gameObject.activeInHierarchy) return null;
            var b = BoxIn((RectTransform)ours.transform, (RectTransform)row.parent);
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1} x {3:F1})", b.x, b.y, b.width, b.height);
        }

        /// <summary>
        /// TubeKit's tab is outside the game's row (not its child, not over it), level with the game's tabs, inside the
        /// menu's width (the handler's rect), and overlaps no other tab
        /// </summary>
        internal static bool BesideRow(WristMenuStateHandler h, out string detail)
        {
            var ours = Ours(h).FirstOrDefault();
            var row = GameRow(h);
            if (ours == null || row == null) { detail = "no RETUBED tab or no game row"; return false; }
            var space = (RectTransform)row.parent;
            var box = BoxIn((RectTransform)ours.transform, space);
            var rbox = BoxIn(row, space);
            var menu = BoxIn((RectTransform)h.transform, space);
            var game = GameTabs(h).Select(b => BoxIn((RectTransform)b.transform, space)).Where(b => b.height > 0.1f).ToList();
            bool level = game.Count > 0 && Mathf.Abs(box.yMin - game.Min(b => b.yMin)) < 0.5f && Mathf.Abs(box.height - game.Max(b => b.height)) < 0.5f;
            var hits = Tabs(h).Where(b => b != ours && b.gameObject.activeInHierarchy && Overlap(BoxIn((RectTransform)b.transform, space), box)).Select(Label).ToList();
            detail = $"RETUBED {box}, game row {rbox}, menu x {menu.xMin:F1} to {menu.xMax:F1}, parent {ours.transform.parent.name}, on {string.Join(", ", hits)}";
            return ours.transform.parent != row && !Overlap(box, rbox) && level && box.xMin >= menu.xMin - 0.1f && box.xMax <= menu.xMax + 0.1f && hits.Count == 0;
        }

        /// <summary>
        /// what the RETUBED page shows now is laid out: its shown elements (entries, rows, the controls) do not overlap, each
        /// text is drawn on one line inside its own rect (a locked button's two lines aside), and the counter's text is
        /// inside its slot, clear of the buttons beside it and of the rows
        /// </summary>
        internal static void CheckLayout(SelfTestRun run, WristMenuStateHandler h, string what)
        {
            var page = OurPage(h);
            if (!run.Check(what + ": the RETUBED page is shown", page != null && page.gameObject.activeInHierarchy)) return;
            var screen = page.transform.Find("TubeKit_Content").Cast<Transform>().FirstOrDefault(t => t.gameObject.activeSelf);
            if (!run.Check(what + ": a screen is shown", screen != null)) return;
            var space = (RectTransform)screen;
            var items = screen.Cast<Transform>().Where(t => t.gameObject.activeSelf).Select(t => (RectTransform)t).ToList();
            var bad = new List<string>();
            for (int i = 0; i < items.Count; i++)
                for (int j = i + 1; j < items.Count; j++)
                    if (Overlap(BoxIn(items[i], space), BoxIn(items[j], space))) bad.Add(items[i].name + " / " + items[j].name);
            run.Check(what + ": no two shown elements overlap", bad.Count == 0, string.Join(", ", bad));
            var texts = new List<string>();
            foreach (var t in screen.GetComponentsInChildren<TMP_Text>(false))
            {
                if (string.IsNullOrEmpty(t.text) || t.text.Contains("\n")) continue;
                int lines = Lines(t);
                var drawn = Drawn(t, space);
                var own = Grow(BoxIn(t.rectTransform, space), 0.5f);
                if (lines != 1 || !Inside(drawn, own)) texts.Add($"'{t.text}' {lines} line(s), drawn {drawn}, rect {own}");
            }
            run.Check(what + ": each text is drawn on one line inside its rect", texts.Count == 0, string.Join("; ", texts));
            var counter = screen.GetComponentsInChildren<TMP_Text>(false).FirstOrDefault(t => t.name == "TubeKit_Counter");
            if (counter == null) { run.Log(what + ": one screen, no counter shown"); return; }
            var cd = Drawn(counter, space);
            var clear = new List<string>();
            foreach (var b in counter.transform.parent.Cast<Transform>().Where(x => x != counter.transform && x.gameObject.activeSelf))
                if (Overlap(cd, BoxIn((RectTransform)b, space))) clear.Add(b.name);
            foreach (var r in items.Where(x => x != counter.transform.parent))
                if (Overlap(cd, BoxIn(r, space))) clear.Add(r.name);
            var prev = counter.transform.parent.Cast<Transform>().FirstOrDefault(x => x.name == "TubeKit_Previous");
            var prevText = prev != null ? prev.GetComponentInChildren<TMP_Text>(false) : null;
            float ph = prevText != null ? Drawn(prevText, space).height : 0f;
            run.Check(what + ": the counter reads like the buttons' text, in its slot, clear of the buttons and rows",
                Inside(cd, Grow(BoxIn(counter.rectTransform, space), 0.5f)) && clear.Count == 0 && Lines(counter) == 1 && ph > 0f && cd.height >= 0.8f * ph,
                $"'{counter.text}' drawn {cd} ({cd.height:F2} high, Previous {ph:F2}), slot {BoxIn(counter.rectTransform, space)}, size {counter.fontSize:F1}" +
                $" (Previous {prevText?.fontSize:F1}), over {string.Join(", ", clear)}");
        }

        /// <summary>every entry of the RETUBED list, screen by screen, as the player pages through it</summary>
        internal static IEnumerator AllEntries(SelfTestRun run, List<string> into)
        {
            if (run.WristTab() != "RETUBED") { run.PressWristTab("RETUBED"); yield return Slide(); }
            if (run.WristListShown().Count == 0) { run.PressWristControl("Back"); yield return Frames(2); }
            while (run.PressWristControl("Previous")) yield return Frames(1);
            for (int guard = 0; guard < 10; guard++)
            {
                into.AddRange(run.WristListShown());
                if (!run.PressWristControl("Next")) break;
                yield return Frames(1);
            }
        }
    }

    internal static class WristSuite
    {
        static readonly string[] FirstScreen = { "TK Run", "TK Throw", "TK Page", WristTestMod.MainTitle, "Wrist Page 2" };
        static readonly string[] SecondScreen = { "Wrist Page 3", "Wrist Page 4", "Wrist Page 5", "Wrist Page 6", WristTestModTwo.Title };
        // the wrist-world suite's page (Order 2), then TubeKit's own page (the switch of mod items in the Hub and the
        // Facility), listed last, after every mod's
        static readonly string[] ThirdScreen = { WristTestMod.WorldTitle, "TubeKit" };

        internal static IEnumerator Run(SelfTestRun run, WristTestMod m)
        {
            var two = WristTestModTwo.I;
            run.Stage("wait for the Hub", 900);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            if (run.WristDrawnByRetubed)
            {
                // every check here is of TubeKit's own tab: on RETUBED's page the wrist-world suite checks the rest
                run.Check("this RETUBED draws its own wrist page, so TubeKit draws no tab (wrist-world checks that page)", true, run.WristMenuReport());
                yield break;
            }

            run.Stage("the module", 30);
            run.Check("the WristMenu feature is available", TubeFeatures.WristMenu.IsAvailable, TubeFeatures.WristMenu.ToString());
            run.Check("the second test mod is loaded", two != null);
            if (two == null) yield break;

            run.Stage("the RETUBED tab in the Hub", 90);
            yield return run.OpenWristMenu();
            run.Log("measured in the Hub:\n" + run.WristMenuReport());
            var h = Wrist.Live();
            run.Check("the scene has a live wrist menu", h != null);
            if (h == null) yield break;
            var ours = Wrist.Ours(h);
            run.Check("the wrist menu has one RETUBED tab, shown", ours.Count == 1 && ours[0].gameObject.activeInHierarchy, $"{ours.Count} tab(s)");
            if (ours.Count != 1) yield break;
            int state = Wrist.StateOf(ours[0]);
            var others = Wrist.Tabs(h).Where(b => b != ours[0]).Select(Wrist.StateOf).Concat(Wrist.Pages(h).Where(p => p != Wrist.OurPage(h)).Select(p => (int)p.State)).ToList();
            run.Check("TubeKit's state value is its own: not 57, not a game value, not another tab's or page's", state != Wrist.Neighbor && state >= 4 && !others.Contains(state),
                $"TubeKit {state}, others {string.Join(" ", others)}");
            run.Check("TubeKit's page is a plain page, not a copy of the Game page", Wrist.OurPage(h) != null && Wrist.OurPage(h).GetComponentInChildren<WristMenuScenePage>(true) == null);
            run.Check("a press of the RETUBED tab shows the RETUBED page", run.PressWristTab("RETUBED") && run.WristTab() == "RETUBED");
            yield return Wrist.ShowsOnly(run, h, state, "only the RETUBED page shows");
            yield return Wrist.GameTabsUntouched(run, h, "Hub", false);
            Dictionary<string, string> plainLabels = null;
            Wrist.LabelsUntouched(run, "Hub", ref plainLabels);
            var hubPlace = Wrist.ModsPlace(h);
            run.Log("the RETUBED tab in the Hub: " + hubPlace);
            var ownLabel = ours[0].GetComponentInChildren<TMP_Text>(true);
            if (ownLabel != null) ownLabel.ForceMeshUpdate();
            run.Check("the RETUBED tab's label is on one line and not cut", ownLabel != null && ownLabel.text == "RETUBED" && ownLabel.textInfo.lineCount == 1 && !ownLabel.isTextOverflowing,
                ownLabel == null ? "no label" : $"'{ownLabel.text}', {ownLabel.textInfo.lineCount} line(s), size {ownLabel.fontSize:F2} of {ownLabel.fontSizeMax:F2}, text {ownLabel.textBounds.size.x:F1} wide in {ownLabel.rectTransform.rect.width:F1}{(ownLabel.isTextOverflowing ? ", cut" : "")}");
            var list = run.WristListShown().ToList();
            run.Check("the list's first screen: the buttons that show here, then the pages", list.SequenceEqual(FirstScreen), string.Join(", ", list));

            run.Stage("pictures of the tabs and the list", 60);
            yield return run.OpenWristMenu();
            run.PressWristTab("RETUBED");
            yield return Wrist.Slide();
            yield return run.WristMenuPicture("hub_tabs");
            foreach (var b in Wrist.Tabs(h).Where(b => b.gameObject.activeInHierarchy))
            {
                int px = run.PixelsIn(Wrist.TextOf(b));
                run.Check($"the tab {Wrist.Label(b)} is drawn", px >= Wrist.MinPixels, $"{px} pixels");
            }
            var entry = Wrist.OurPage(h).GetComponentsInChildren<ReactiveButton>(false).FirstOrDefault(b => Wrist.Label(b) == FirstScreen[0]);
            int ex = entry != null ? run.PixelsIn(Wrist.TextOf(entry)) : -1;
            run.Check("the list's first entry is drawn", ex >= Wrist.MinPixels, $"{ex} pixels");
            Wrist.CheckLayout(run, h, "the list");
            var counterText = Wrist.OurPage(h).GetComponentsInChildren<TMP_Text>(false).FirstOrDefault(t => t.name == "TubeKit_Counter");
            int cp = counterText != null ? run.PixelsIn(counterText) : -1;
            run.Check("the list's counter is drawn", cp >= 1, $"{cp} pixels");

            run.Stage("paging", 30);
            yield return run.OpenWristMenu();
            if (run.WristTab() != "RETUBED") { run.PressWristTab("RETUBED"); yield return Wrist.Slide(); }
            run.Check("Next shows the second screen", run.PressWristControl("Next") && run.WristListShown().SequenceEqual(SecondScreen), string.Join(", ", run.WristListShown()));
            run.Check("Next shows the third screen: the world page, then TubeKit's own page, last", run.PressWristControl("Next") && run.WristListShown().SequenceEqual(ThirdScreen), string.Join(", ", run.WristListShown()));
            run.Check("there is no fourth screen", !run.PressWristControl("Next"));
            run.Check("Previous twice shows the first screen again", run.PressWristControl("Previous") && run.PressWristControl("Previous") && run.WristListShown().SequenceEqual(FirstScreen));
            var all = new List<string>();
            yield return Wrist.AllEntries(run, all);
            run.Check("a page that opted out is not listed", !all.Contains(WristTestMod.HiddenTitle) && m.Hidden.ShownOnWrist == 0 && !m.Hidden.OnWristMenu,
                $"{all.Count} entries, shown on {m.Hidden.ShownOnWrist} wrist menu(s)");
            run.Check("a sandbox-only button is not listed in the Hub", !all.Contains("TK Sandbox") && m.SandboxButton.ShownIn == 0 && m.RunButton.ShownIn >= 1,
                $"shown in {m.SandboxButton.ShownIn}");

            run.Stage("a settings page on the wrist", 60);
            yield return run.OpenWristSettings(m.Main);
            yield return Wrist.Frames(2);
            run.Check("each row shows its value", run.WristSettingShown(m.FlagRow) == "Off" && run.WristSettingShown(m.QualityRow) == "Medium" &&
                run.WristSettingShown(m.VolumeRow) == "100 %" && run.WristSettingShown(m.CountRow) == "5",
                $"{run.WristSettingShown(m.FlagRow)}, {run.WristSettingShown(m.QualityRow)}, {run.WristSettingShown(m.VolumeRow)}, {run.WristSettingShown(m.CountRow)}");
            run.Check("a button row and a label row show their text", run.WristSettingShown(m.ButtonRow) == "Press Me" && run.WristSettingShown(m.NoteRow) == WristTestMod.NoteText);
            // the row checks above paged to their rows: back to the first screen, where the Flag row is
            yield return run.OpenWristSettings(m.Main);
            run.WristSettingShown(m.FlagRow);
            yield return Wrist.Frames(2);
            yield return run.WristMenuPicture("hub_page");
            var flagRow = Wrist.OurPage(h).GetComponentsInChildren<Transform>(false).FirstOrDefault(t => t.name == "TubeKit_Row Flag");
            var rowText = flagRow != null ? flagRow.GetComponentsInChildren<TMP_Text>(false).FirstOrDefault(t => t.text == "Flag") : null;
            if (rowText == null) run.Log($"the Flag row's label: row {(flagRow != null ? "shown" : "not shown")}, label {(rowText != null ? "found" : "not found")}");
            int rp = rowText != null ? run.PixelsIn(rowText) : -1;
            run.Check("a row's label is drawn", rp >= Wrist.MinPixels, $"{rp} pixels");
            Wrist.CheckLayout(run, h, "the page's first screen");
            if (run.PressWristControl("Next"))
            {
                yield return Wrist.Frames(2);
                yield return run.WristMenuPicture("hub_page_2");
                Wrist.CheckLayout(run, h, "the page's next screen");
                var counterOnPage = Wrist.OurPage(h).GetComponentsInChildren<TMP_Text>(false).FirstOrDefault(t => t.name == "TubeKit_Counter");
                int pc = counterOnPage != null ? run.PixelsIn(counterOnPage) : -1;
                run.Check("the page's counter is drawn", pc >= 1, $"{pc} pixels");
            }

            run.Stage("changes through the wrist", 60);
            yield return run.OpenWristSettings(m.Main);
            m.FlagChanged = m.FlagEntryChanged = 0;
            run.SetWristSetting(m.FlagRow, "On");
            yield return Wrist.Frames(2);
            run.Check("a toggle on the wrist writes the entry and fires SettingChanged and Changed once",
                m.Flag.Value && m.FlagEntryChanged == 1 && m.FlagChanged == 1, $"entry {m.Flag.Value}, SettingChanged {m.FlagEntryChanged}, Changed {m.FlagChanged}");
            run.SetWristSetting(m.QualityRow, "High");
            yield return Wrist.Frames(2);
            run.Check("a choice on the wrist writes the option", m.Quality.Value == "High" && run.WristSettingShown(m.QualityRow) == "High", $"entry {m.Quality.Value}");
            run.SetWristSetting(m.VolumeRow, "75 %");
            yield return Wrist.Frames(2);
            run.Check("a slider on the wrist writes whole steps and shows the format", Mathf.Approximately(m.Volume.Value, 0.75f) && run.WristSettingShown(m.VolumeRow) == "75 %",
                $"entry {m.Volume.Value}, shown {run.WristSettingShown(m.VolumeRow)}");
            run.SetWristSetting(m.CountRow, "7");
            yield return Wrist.Frames(2);
            run.Check("an int slider on the wrist writes the number", m.Count.Value == 7, $"entry {m.Count.Value}");
            m.Volume.Value = 1.5f;
            yield return Wrist.Frames(3);
            run.Check("a value set in code shows on the wrist", run.WristSettingShown(m.VolumeRow) == "150 %", run.WristSettingShown(m.VolumeRow));
            int presses = m.RowPresses;
            run.Check("a button row on the wrist runs its action", run.PressWristSetting(m.ButtonRow) && m.RowPresses == presses + 1);

            run.Stage("the VendO shows the same values", 150);
            yield return run.OpenSettings(m.Main);
            // the world page has the default: on the wrist only, so in no ConfiguR app while one is open
            run.Check("a page on the wrist only is in no ConfiguR app", !m.World.OnConfiguR && m.World.ShownIn == 0 && m.World.ShownOnWrist >= 1 && m.Main.ShownIn >= 1,
                      $"world page in {m.World.ShownIn} ConfiguR app(s), on {m.World.ShownOnWrist} wrist menu(s), the test page in {m.Main.ShownIn}");
            yield return run.OpenWristSettings(m.Main);
            foreach (var r in new[] { m.FlagRow, m.QualityRow, m.VolumeRow, m.CountRow })
            {
                string vendo = run.SettingShown(r), wrist = run.WristSettingShown(r);
                run.Check($"the row {r.Label} shows the same value on the VendO and the wrist", vendo != null && vendo == wrist, $"VendO {vendo}, wrist {wrist}");
            }
            run.SetSetting(m.FlagRow, "Off");
            yield return Wrist.Frames(3);
            run.Check("a change on the VendO shows on the wrist", !m.Flag.Value && run.WristSettingShown(m.FlagRow) == "Off", run.WristSettingShown(m.FlagRow));

            run.Stage("a row locked in runs", 60);
            yield return run.OpenWristSettings(m.Main);
            run.Check("the locked row works outside a run", !run.WristSettingDimmed(m.LockRow) && run.WristSettingShown(m.LockRow) == "Off");
            run.SetPlaceForTest(SettingsPlaces.Facility);
            yield return Wrist.Frames(3);
            run.Check("in a Facility run it is dimmed and says why", run.WristSettingDimmed(m.LockRow) && run.WristSettingShown(m.LockRow) == "Not during a run",
                $"dimmed {run.WristSettingDimmed(m.LockRow)}, shows {run.WristSettingShown(m.LockRow)}");
            run.Check("and ignores a change", !run.SetWristSetting(m.LockRow, "On") && !m.RunLock.Value);
            run.Check("the VendO's row is dimmed there too", run.SettingDimmed(m.LockRow));
            run.Check("the other rows still work in a run", !run.WristSettingDimmed(m.FlagRow) && run.SetWristSetting(m.FlagRow, "On") && m.Flag.Value);
            run.SetPlaceForTest(null);
            yield return Wrist.Frames(3);
            run.Check("outside a run it works again", !run.WristSettingDimmed(m.LockRow) && run.WristSettingShown(m.LockRow) == "Off" && run.SetWristSetting(m.LockRow, "On") && m.RunLock.Value);

            run.Stage("a row that throws", 60);
            yield return run.OpenWristSettings(m.Main);
            run.Check("a row whose EnabledWhen and format throw shows dimmed with the number", run.WristSettingDimmed(m.BrokenRow) && run.WristSettingShown(m.BrokenRow) == m.Count.Value.ToString(),
                $"dimmed {run.WristSettingDimmed(m.BrokenRow)}, shows {run.WristSettingShown(m.BrokenRow)}");
            run.Check("the page's other rows still work", run.SetWristSetting(m.FlagRow, "Off") && !m.Flag.Value);
            yield return run.OpenWristSettings(two.Page);
            bool mine = m.Flag.Value;
            run.Check("another mod's page still works and writes only its own entry", run.SetWristSetting(two.ToggleRow, "On") && two.Toggle.Value && m.Flag.Value == mine);

            run.Stage("buttons in the Hub", 90);
            yield return run.PressWristButton(m.RunButton);
            run.Check("a code press says the Hub and the self-test", m.RunPresses == 1 && m.LastRun != null && m.LastRun.FromSelfTest && m.LastRun.Place == WristButtonPlaces.Hub,
                $"presses {m.RunPresses}, place {m.LastRun?.Place}");
            yield return run.OpenWristMenu();
            var throwAll = new List<string>();
            yield return Wrist.AllEntries(run, throwAll);
            while (run.PressWristControl("Previous")) yield return null;
            run.PressWristControl("TK Throw");
            yield return Wrist.Frames(2);
            run.Check("a press that throws is one line, and the menu goes on", m.ThrowPresses == 1 && run.WristListShown().Count > 0, $"presses {m.ThrowPresses}");
            yield return run.PressWristButton(m.ThrowButton);
            run.Check("the next press works", m.ThrowPresses == 2);
            yield return run.PressWristButton(m.PageButton);
            run.Check("a button that opens a page shows it", run.WristSettingShown(m.FlagRow) != null);

            run.Stage("the Indoor Range", 420);
            yield return run.LoadLevel(Wrist.IndoorRange);
            yield return run.OpenWristMenu();
            // in a scene just loaded the game's tab row may be laid out a moment later: TubeKit places its tab then
            yield return Wrist.Placed(run);
            run.Log("measured in the Indoor Range:\n" + run.WristMenuReport());
            h = Wrist.Live();
            run.Check("the range's wrist menu has one RETUBED tab", h != null && Wrist.Ours(h).Count == 1);
            if (h != null)
            {
                yield return Wrist.GameTabsUntouched(run, h, "Indoor Range", false);
                yield return new WaitForSecondsRealtime(1.2f);   // the keeper looks twice a second
                Wrist.LabelsUntouched(run, "Indoor Range", ref plainLabels);
                string rangePlace = Wrist.ModsPlace(h);
                run.Check("the RETUBED tab sits where it sat in the Hub, with the same tabs", rangePlace == hubPlace && hubPlace != null, $"Hub {hubPlace}, range {rangePlace}");
            }
            yield return Wrist.Frames(2);
            run.Check("a sandbox-only button is listed in the range", m.SandboxButton.ShownIn >= 1, m.SandboxButton.Status.ToString());
            yield return run.PressWristButton(m.SandboxButton);
            if (h != null)
            {
                run.PressWristTab("RETUBED");
                yield return Wrist.Slide();
                yield return run.WristMenuPicture("range_tabs");
                var tab = Wrist.Ours(h).FirstOrDefault();
                int px = tab != null ? run.PixelsIn(Wrist.TextOf(tab)) : -1;
                run.Check("the RETUBED tab is drawn in the range", px >= Wrist.MinPixels, $"{px} pixels");
            }

            run.Stage("back in the Hub", 200);
            yield return run.ReturnToHub();
            yield return run.OpenWristMenu();
            run.Log("measured in the Hub again:\n" + run.WristMenuReport());
            var handlers = UnityEngine.Object.FindObjectsByType<WristMenuStateHandler>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            run.Check("no wrist menu has a second RETUBED tab", handlers.All(x => Wrist.Ours(x).Count <= 1) && Wrist.Live() != null && Wrist.Ours(Wrist.Live()).Count == 1,
                string.Join(", ", handlers.Select(x => x.name + " " + Wrist.Ours(x).Count)));

            run.Stage("a mod turned off", 60);
            two.Mod.Disable("the wrist test turns it off.");
            yield return Wrist.Frames(3);
            yield return run.OpenWristMenu();
            var left = new List<string>();
            yield return Wrist.AllEntries(run, left);
            run.Check("a mod turned off loses its entries", !left.Contains(WristTestModTwo.Title) && two.Page.ShownOnWrist == 0, string.Join(", ", left));

            run.Stage("put back", 30);
            m.PutBack();
            two.Toggle.Value = false;
            run.CloseWristMenu();
        }
    }

    internal static class NeighborSuite
    {
        static Type plugin;

        static object Get(string field) => plugin?.GetField(field, BindingFlags.Public | BindingFlags.Static)?.GetValue(null);

        static Dictionary<string, string> plain;
        static string label;

        internal static IEnumerator Run(SelfTestRun run, WristTestMod m, string variant)
        {
            if (run.WristDrawnByRetubed)
            {
                run.Check("this RETUBED draws its own wrist page, so TubeKit draws no tab beside another mod's (wrist-world checks that page)", true);
                yield break;
            }
            bool absent = variant == "absent";
            run.Stage("wait for the Hub", 900);
            yield return run.WaitForHub();
            yield return run.WaitSettled();

            run.Stage("the neighbor", 30);
            var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "TubeKitWristNeighbor");
            plugin = asm?.GetType("TubeKitWristNeighbor.NeighborPlugin");
            run.Check("the neighbor test mod is loaded with this variant", plugin != null && (string)Get("Variant") == variant,
                $"assembly {(asm != null ? "loaded" : "missing")}, variant {Get("Variant")}");
            if (plugin == null) yield break;
            plain = null;
            label = plugin.GetProperty("Label", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string ?? "NEIGHBOR";

            yield return Checks(run, "Hub", asm, absent);
            run.Stage("load the Indoor Range", 420);
            yield return run.LoadLevel(Wrist.IndoorRange);
            yield return Checks(run, "Indoor Range", asm, absent);
            run.Stage("back to the Hub", 200);
            yield return run.ReturnToHub();
            yield return Checks(run, "Hub again", asm, absent);
            run.CloseWristMenu();
        }

        static IEnumerator Checks(SelfTestRun run, string where, Assembly neighbor, bool absent)
        {
            run.Stage(where + ": the tabs", 120);
            yield return run.OpenWristMenu();
            yield return Wrist.Placed(run);
            run.Log($"measured in the {where}:\n" + run.WristMenuReport());
            var h = Wrist.Live();
            if (!run.Check(where + ": the scene has a live wrist menu", h != null)) yield break;
            var tabs = Wrist.Tabs(h);
            var ours = Wrist.Ours(h);
            var theirs = tabs.Where(b => b.name == "Neighbor_Tab").ToList();
            run.Check(where + ": one RETUBED tab", ours.Count == 1, $"{ours.Count}");
            run.Check(where + (absent ? ": no neighbor tab" : ": one neighbor tab"), theirs.Count == (absent ? 0 : 1), $"{theirs.Count}");
            if (ours.Count != 1) yield break;
            int mine = Wrist.StateOf(ours[0]);
            run.Check(where + ": the two tabs have different state values, and TubeKit's is not 57",
                mine != Wrist.Neighbor && theirs.All(t => Wrist.StateOf(t) == Wrist.Neighbor), $"TubeKit {mine}, neighbor {string.Join(" ", theirs.Select(Wrist.StateOf))}");

            run.Stage(where + ": each tab shows its own page", 60);
            yield return run.OpenWristMenu();
            if (!absent)
            {
                run.PressWristTab(label);
                yield return Wrist.ShowsOnly(run, h, Wrist.Neighbor, where + ": the neighbor's tab shows only its page");
            }
            run.PressWristTab("RETUBED");
            yield return Wrist.ShowsOnly(run, h, mine, where + ": the RETUBED tab shows only TubeKit's page");
            foreach (var g in Wrist.Tabs(h).Where(b => Wrist.StateOf(b) < 3 && b.gameObject.activeInHierarchy).ToList())
            {
                int s = Wrist.StateOf(g);
                Wrist.Click(g);
                yield return Wrist.ShowsOnly(run, h, s, $"{where}: the game's tab {Wrist.Label(g)} shows only its page");
                // TubeKit's own row sits over or under the game's row: it must cover no text of the game's page shown
                var gp = Wrist.Pages(h).FirstOrDefault(p => (int)p.State == s && p.gameObject.activeInHierarchy);
                var modsTab = Wrist.Ours(h).FirstOrDefault();
                if (gp != null && modsTab != null && modsTab.gameObject.activeInHierarchy)
                {
                    var sp = (RectTransform)Wrist.GameRow(h).parent;
                    var mb = Wrist.BoxIn((RectTransform)modsTab.transform, sp);
                    var covered = gp.GetComponentsInChildren<TMP_Text>(false).Where(t => !string.IsNullOrEmpty(t.text) && Wrist.Overlap(Wrist.Drawn(t, sp), mb)).Select(t => t.text).ToList();
                    run.Check($"{where}: the RETUBED tab covers no text of the page {Wrist.Label(g)}", covered.Count == 0, string.Join(", ", covered));
                }
            }

            run.Stage(where + ": the neighbor's Game page button", 60);
            yield return run.OpenWristMenu();
            var sceneTab = Wrist.Tabs(h).FirstOrDefault(b => Wrist.StateOf(b) == 2 && b.gameObject.activeInHierarchy);
            if (sceneTab != null) { Wrist.Click(sceneTab); yield return Wrist.Slide(); }
            var game = Wrist.Pages(h).FirstOrDefault(p => p is WristMenuScenePage);
            var buttons = game != null ? game.GetComponentsInChildren<ReactiveButton>(true).Where(b => b.name == "Neighbor_GameButton").ToList() : new List<ReactiveButton>();
            var group = game != null ? game.GetComponentsInChildren<ReactiveButton>(false).Where(b => b.name != "Neighbor_GameButton").ToList() : new List<ReactiveButton>();
            if (absent) run.Check(where + ": no neighbor button", buttons.Count == 0);
            else if (group.Count == 0) run.Log($"{where}: the Game page shows no game button here, so the neighbor adds none");
            else
            {
                run.Check(where + ": the neighbor's button is on the Game page once", buttons.Count == 1, $"{buttons.Count}");
                if (buttons.Count >= 1)
                {
                    int before = (int)Get("Presses");
                    Wrist.Click(buttons[0]);
                    yield return null;
                    run.Check(where + ": its own listener fires once a press", (int)Get("Presses") == before + 1, $"{before} then {Get("Presses")}");
                }
            }

            run.Stage(where + ": TubeKit's page and the tab row", 60);
            yield return run.OpenWristMenu();
            var page = Wrist.OurPage(h);
            var foreign = page != null ? page.GetComponentsInChildren<Component>(true).Where(c => c != null && c.GetType().Assembly == neighbor).ToList() : null;
            run.Check(where + ": TubeKit's page holds nothing of the neighbor", page != null && foreign.Count == 0, page == null ? "no page" : string.Join(", ", foreign.Select(c => c.name)));
            var row = Wrist.GameRow(h);
            var space = (RectTransform)row.parent;
            var shown = Wrist.Tabs(h).Where(b => b.gameObject.activeInHierarchy).ToList();
            var boxes = shown.Select(b => Wrist.BoxIn((RectTransform)b.transform, space)).ToList();
            bool overlap = false;
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++) overlap |= Wrist.Overlap(boxes[i], boxes[j]);
            run.Check(where + ": no two tabs overlap", !overlap, string.Join(", ", shown.Select((b, i) => Wrist.Label(b) + " " + boxes[i])));
            // the game's row is the measure: the menu's canvas rect lies under the tab bar, so it holds no tab at all. The
            // game's tabs lie in their row, TubeKit's beside it within the menu's width. The neighbor stands in for an
            // outside mod: where it puts its tab is logged, not judged
            var rbox = Wrist.BoxIn(row, space);
            var outside = shown.Where(b => b.name != "Neighbor_Tab" && b.name != "TubeKit_ModsTab"
                && !Wrist.Inside(Wrist.BoxIn((RectTransform)b.transform, space), Wrist.Grow(rbox, 0.1f))).ToList();
            run.Check(where + ": the game's tabs lie in their row", outside.Count == 0,
                $"game row {rbox}; outside: {string.Join(", ", outside.Select(b => Wrist.Label(b) + " " + Wrist.BoxIn((RectTransform)b.transform, space)))}");
            run.Check(where + ": the RETUBED tab is beside the game's row, within the menu, on no other tab", Wrist.BesideRow(h, out string beside), beside);
            foreach (var n in shown.Where(b => b.name == "Neighbor_Tab"))
                run.Log($"{where}: the neighbor's tab at {Wrist.BoxIn((RectTransform)n.transform, space)}, {(Wrist.Inside(Wrist.BoxIn((RectTransform)n.transform, space), Wrist.Grow(rbox, 0.1f)) ? "in" : "not in")} the game's row {rbox}");
            yield return Wrist.GameTabsUntouched(run, h, where, theirs.Count > 0);

            run.Stage(where + ": the row's labels", 60);
            yield return run.OpenWristMenu();
            yield return new WaitForSecondsRealtime(1.2f);   // the keeper looks twice a second
            if (absent) Wrist.LabelsUntouched(run, where, ref plain);
            else
            {
                var report = run.WristMenuReport();
                var recorded = Wrist.Labels(report, out int fitted);
                var rowLabels = Wrist.RowLabels(h);
                run.Check(where + ": TubeKit fitted every label of the crowded row", fitted == rowLabels.Count && rowLabels.Count >= 4, $"fitted {fitted} of {rowLabels.Count}");
                var rspace = (RectTransform)Wrist.GameRow(h).parent;
                foreach (var kv in rowLabels)
                {
                    var t = kv.Value;
                    int lines = Wrist.Lines(t);
                    var drawn = Wrist.Drawn(t, rspace);
                    var tabBox = Wrist.Grow(Wrist.BoxIn(kv.Key, rspace), 0.5f);
                    run.Check($"{where}: the label {t.text} is on one line, not below the floor, inside its tab",
                        lines == 1 && t.fontSize >= 0.6f * t.fontSizeMax - 0.01f && Wrist.Inside(drawn, tabBox),
                        $"{lines} line(s), size {t.fontSize:F2} of {t.fontSizeMax:F2}, drawn {drawn}, tab {tabBox}, cut {t.isTextTruncated}");
                }
                if (label != "NEIGHBOR")
                {
                    var theirLabel = rowLabels.Select(kv => kv.Value).FirstOrDefault(t => t.text == label);
                    run.Log($"{where}: the long label '{label}': size {theirLabel?.fontSize:F2} (floor {0.6f * (theirLabel?.fontSizeMax ?? 0f):F2}), cut with an ellipsis {theirLabel?.isTextTruncated}");
                }
                if (where == "Hub again" && theirs.Count == 1)
                {
                    // the other tab hidden: every label gets back exactly what TubeKit recorded, and nothing stays changed
                    var gameLabels = recorded.Where(kv => kv.Key != label).ToDictionary(kv => kv.Key, kv => kv.Value.Value);
                    theirs[0].gameObject.SetActive(false);
                    yield return new WaitForSecondsRealtime(1.2f);
                    var after = Wrist.Labels(run.WristMenuReport(), out int fittedAfter);
                    run.Check(where + ": with the other tab hidden, the game's labels have their own settings back", fittedAfter == 0 && gameLabels.Count >= 3
                        && gameLabels.All(kv => after.TryGetValue(kv.Key, out var a) && a.Key == kv.Value && a.Value == "none"),
                        $"fitted {fittedAfter}; recorded {string.Join("; ", gameLabels.Select(kv => kv.Key + ": " + kv.Value))}; now {string.Join("; ", after.Select(kv => kv.Key + ": " + kv.Value.Key))}");
                    theirs[0].gameObject.SetActive(true);
                    yield return new WaitForSecondsRealtime(1.2f);
                    Wrist.Labels(run.WristMenuReport(), out int fittedAgain);
                    run.Check(where + ": with the other tab back, the labels are fitted again", fittedAgain == Wrist.RowLabels(h).Count, $"fitted {fittedAgain}");
                }
            }

            run.Stage(where + ": pictures", 60);
            yield return run.OpenWristMenu();
            run.PressWristTab("RETUBED");
            yield return Wrist.Slide();
            yield return run.WristMenuPicture(where.Replace(" ", "_").ToLowerInvariant() + "_tabs");
            foreach (var kv in Wrist.RowLabels(h))
            {
                int top = Wrist.Quarter(run, kv.Key, false), bottom = Wrist.Quarter(run, kv.Key, true);
                run.Check($"{where}: no letters of {kv.Value.text} below its line", bottom <= System.Math.Max(20, 2 * top), $"top quarter {top}, bottom quarter {bottom} pixels");
            }
            foreach (var b in Wrist.Tabs(h).Where(b => b.gameObject.activeInHierarchy))
            {
                int px = run.PixelsIn(Wrist.TextOf(b));
                run.Check($"{where}: the tab {Wrist.Label(b)} is drawn", px >= Wrist.MinPixels, $"{px} pixels");
            }
        }
    }
}
