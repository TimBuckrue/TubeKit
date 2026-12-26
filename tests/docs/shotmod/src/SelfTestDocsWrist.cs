// Suite "docs-wrist": the wrist menu's RETUBED tab in the Hub (code-wrist-menu.md).
//   mods_tab    the RETUBED tab open: My Mod's button Say Hello, then its page My Mod
//   mods_page   My Mod's page on the wrist: Enabled and Speed
//   wrist_rows  the page as code-wrist-menu.md step 5 makes it (its rows added at run time with the page's own calls),
//               first screen
//   wrist_tip   the same with Show Tips on: its line shows
//   wrist_locked  the second screen in a Facility run (the self-test's place): God Mode says Not during a run
//   retubed_list  the RETUBED tab drawn by RETUBED itself (TubeKit its client), only on a RETUBED with its wrist page
//   tubekit_switch  TubeKit's own page (gun-hub-facility.md, item-hub-facility.md): Mod Items in Hub and Facility set On,
//               the description Sold in the Hub and on Facility chips under it, and the line Restart the game to apply,
//               as a player sees it who turns it on in a session that runs with it off. The shot runs start with the
//               switch on (the shot mod's config), so for the picture the session's running state reads off
//               (SaveSwitch.VaultBooted's field), and both come back as they were after it
// The menu is held open in front of the head camera (run.OpenWristMenu), as TubeKit's wrist suites do. The picture is
// taken straight on at the menu's tab row and page, which fill the frame: run 1 pictured from the head camera, where
// the menu was small and a large prompt of the fresh profile's Hub, "CONFIRM DIGIT COUNT", hung across the top (the
// game's own text in the room: it is not changed, the picture keeps it out of frame). Left out of a release build.
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Footlong;
using Footlong.SharedUI;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsWrist
    {
        const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 600f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();
            var my = MyModPlugin.I;
            if (!run.Check("My Mod is loaded", my != null && my.Page != null && my.Hello != null)) yield break;
            my.Enabled.Value = true;
            my.Speed.Value = 1f;

            run.Stage("the RETUBED tab", 90f);
            yield return run.OpenWristMenu();
            run.Check("a press of the RETUBED tab shows it", run.PressWristTab("RETUBED") && run.WristTab() == "RETUBED", run.WristTab() ?? "no tab");
            yield return new WaitForSecondsRealtime(0.8f);
            if (run.WristListShown().Count == 0) { run.PressWristControl("Back"); yield return new WaitForSecondsRealtime(0.3f); }
            var list = run.WristListShown().ToList();
            if (run.WristDrawnByRetubed)
                run.Log("RETUBED draws the tab: its own sections come first, so the list's first screen is " + string.Join(", ", list));
            else
                run.Check("the list holds My Mod's button, its page, then TubeKit's own page, and nothing else", list.SequenceEqual(new[] { "Say Hello", "My Mod", "TubeKit" }), string.Join(", ", list));
            yield return Picture(run, "mods_tab");

            run.Stage("My Mod's page on the wrist", 60f);
            yield return run.OpenWristSettings(my.Page);
            yield return new WaitForSecondsRealtime(0.5f);
            run.Check("the page shows Enabled On and Speed 100 %", run.WristSettingShown(my.EnabledRow) == "On" && run.WristSettingShown(my.SpeedRow) == "100 %",
                      $"{run.WristSettingShown(my.EnabledRow)}, {run.WristSettingShown(my.SpeedRow)}");
            yield return Picture(run, "mods_page");

            // code-wrist-menu.md: every row kind, a row that hides, a dimmed row, a row locked in runs
            yield return Rows(run, my);

            // gun-hub-facility.md and item-hub-facility.md: the switch of mod items in the Hub and the Facility
            yield return Switch(run);
            run.CloseWristMenu();
        }

        static IEnumerator Rows(SelfTestRun run, MyModPlugin my)
        {
            run.Stage("My Mod's page with every row kind", 120f);
            var style = my.Config.Bind("General", "Style", Look.Plain, "How the feature looks.");
            var showTips = my.Config.Bind("General", "Show Tips", false, "Shows a tip on the page.");
            var god = my.Config.Bind("Cheats", "God Mode", false, "Nothing hurts you.");
            style.Value = Look.Plain;
            showTips.Value = false;
            god.Value = false;
            var page = my.Page;
            if (page.Rows.Count == 2)
            {
                page.Choice(style, "Style");
                page.Button("Reset Speed", () => my.Speed.Value = (float)my.Speed.DefaultValue);
                page.Toggle(showTips, "Show Tips");
                var tip = page.Label("Pin the menu to drag a slider");
                var godRow = page.Toggle(god, "God Mode");
                page.Label("Changes apply at once");
                my.SpeedRow.EnabledWhen = () => my.Enabled.Value;
                tip.ShownWhen = () => showTips.Value;
                godRow.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;
            }
            run.Check("the page has its eight rows", page.Rows.Count == 8, page.Rows.Count + " rows");
            yield return run.OpenWristSettings(page);
            yield return new WaitForSecondsRealtime(0.5f);
            var styleRow = page.Rows[2];
            var godRow2 = page.Rows[6];
            var tipRow = page.Rows[5];
            run.Check("Style shows Plain", run.WristSettingShown(styleRow) == "Plain", run.WristSettingShown(styleRow) ?? "nothing");
            run.Check("the tip is hidden", run.WristSettingShown(tipRow) == null);
            run.WristSettingShown(my.EnabledRow);   // back to the first screen
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Picture(run, "wrist_rows");

            run.Stage("the tip shown", 60f);
            yield return run.OpenWristSettings(page);
            // to the screen Show Tips is on first, and a moment there, as a player's hand gets to it: a press in the very
            // frame a row first shows is taken back by its field's own start
            run.WristSettingShown(page.Rows[4]);
            yield return new WaitForSecondsRealtime(0.3f);
            run.Check("Show Tips takes a press", run.PressWristSetting(page.Rows[4]) && showTips.Value);
            yield return new WaitForSecondsRealtime(0.6f);
            string tipShown = run.WristSettingShown(tipRow);
            run.Check("the tip shows", tipShown == "Pin the menu to drag a slider", (tipShown ?? "nothing") + $", Show Tips is {(showTips.Value ? "on" : "off")}");
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Picture(run, "wrist_tip");
            showTips.Value = false;

            run.Stage("God Mode in a Facility run", 60f);
            run.SetPlaceForTest(SettingsPlaces.Facility);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return run.OpenWristSettings(page);
            yield return new WaitForSecondsRealtime(0.3f);
            run.Check("God Mode says Not during a run", run.WristSettingShown(godRow2) == "Not during a run", run.WristSettingShown(godRow2) ?? "nothing");
            run.Check("the line under God Mode clears its row", Apart(WristRow(godRow2), WristRow(page.Rows[7]), out string apart), apart);
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Picture(run, "wrist_locked");
            run.SetPlaceForTest(null);

            if (run.WristDrawnByRetubed)
            {
                run.Stage("the RETUBED tab drawn by RETUBED", 60f);
                yield return run.OpenWristMenu();
                run.PressWristTab("RETUBED");
                yield return new WaitForSecondsRealtime(0.6f);
                if (run.WristListShown().Count == 0) { run.PressWristControl("Back"); yield return new WaitForSecondsRealtime(0.3f); }
                // the list's first screen: RETUBED's own sections, then the mods' buttons
                for (int i = 0; i < 5 && run.PressWristControl("Previous"); i++) yield return new WaitForSecondsRealtime(0.2f);
                var first = run.WristListShown().ToList();
                run.Log("RETUBED's list, first screen: " + string.Join(", ", first));
                run.Check("the first screen shows RETUBED's sections, then Say Hello", first.Count > 1 && first.Last() == "Say Hello" && !first.Contains("My Mod"),
                          string.Join(", ", first));
                yield return Picture(run, "retubed_list");
            }
            else run.Log("TubeKit draws the RETUBED tab here: the picture retubed_list needs a RETUBED with its own wrist page");
        }

        static object KitStatic(string type, string member)
        {
            var t = typeof(TubeMod).Assembly.GetType("TubeKit.Backend." + type);
            const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            if (t == null) return null;
            var p = t.GetProperty(member, any);
            return p != null ? p.GetValue(null) : t.GetField(member, any)?.GetValue(null);
        }

        /// <summary>a row's object on the live wrist menu's RETUBED page, shown now, or null</summary>
        static GameObject WristRow(SettingsRow row)
        {
            if (row == null) return null;
            // TubeKit's own page names its rows TubeKit_Row, RETUBED's page RETUBED_Row
            foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || (t.name != "TubeKit_Row " + row.Label && t.name != "RETUBED_Row " + row.Label)) continue;
                for (var up = t.parent; up != null; up = up.parent)
                    if (up.name == "TubeKit_ModsPage" || up.name == "RETUBED_WristPage") return t.gameObject;
            }
            return null;
        }

        /// <summary>two rows drawn apart: the upper's bottom at or above the lower's top, in world units</summary>
        static bool Apart(GameObject upper, GameObject lower, out string why)
        {
            var a = upper != null ? upper.transform as RectTransform : null;
            var b = lower != null ? lower.transform as RectTransform : null;
            if (a == null || b == null) { why = (a == null ? "the upper row" : "the lower row") + " is not shown"; return false; }
            var ca = new Vector3[4];
            var cb = new Vector3[4];
            a.GetWorldCorners(ca);
            b.GetWorldCorners(cb);
            float aBottom = Mathf.Min(ca[0].y, ca[3].y), bTop = Mathf.Max(cb[1].y, cb[2].y);
            why = $"the upper row's bottom {aBottom:F4}, the lower row's top {bTop:F4}, gap {aBottom - bTop:F4}";
            return aBottom >= bTop - 0.0005f;
        }

        /// <summary>the drawn text no taller and no wider than its area, and not cut: no spill</summary>
        static bool Fits(TMPro.TMP_Text t, RectTransform area, out string why)
        {
            why = "no text or no area";
            if (t == null || area == null) return false;
            t.ForceMeshUpdate();
            var c = new Vector3[4];
            area.GetWorldCorners(c);
            float areaH = Vector3.Distance(c[0], c[1]), areaW = Vector3.Distance(c[1], c[2]);
            var s = t.transform.lossyScale;
            float textH = t.textBounds.size.y * Mathf.Abs(s.y), textW = t.textBounds.size.x * Mathf.Abs(s.x);
            int lines = t.textInfo != null ? t.textInfo.lineCount : -1;
            why = $"{lines} line(s), text {textW:F3} x {textH:F3}, area {areaW:F3} x {areaH:F3}{(t.isTextOverflowing ? ", cut" : "")}";
            return lines >= 1 && textH <= areaH && textW <= areaW && !t.isTextOverflowing;
        }

        static IEnumerator Switch(SelfTestRun run)
        {
            run.Stage("TubeKit's page with the switch on", 120f);
            var page = KitStatic("SavesPage", "Page") as SettingsPage;
            var row = KitStatic("SavesPage", "SwitchRow") as SettingsRow;
            var descRow = KitStatic("SavesPage", "DescriptionRow") as SettingsRow;
            var restartRow = KitStatic("SavesPage", "RestartRow") as SettingsRow;
            var entry = KitStatic("SaveSwitch", "Entry") as BepInEx.Configuration.ConfigEntry<bool>;
            var booted = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.SaveSwitch")?
                .GetField("<VaultBooted>k__BackingField", BindingFlags.Static | BindingFlags.NonPublic);
            if (!run.Check("TubeKit's page, its rows, and the switch's running state are there",
                           page != null && row != null && descRow != null && restartRow != null && entry != null && booted != null,
                           $"page {page != null}, rows {row != null} {descRow != null} {restartRow != null}, entry {entry != null}, running state {booted != null}"))
                yield break;
            bool wasRunning = (bool)booted.GetValue(null), wasOn = entry.Value;
            booted.SetValue(null, false);
            entry.Value = true;
            try
            {
                yield return run.OpenWristSettings(page);
                yield return new WaitForSecondsRealtime(0.6f);
                run.Check("the switch shows On", run.WristSettingShown(row) == "On", run.WristSettingShown(row) ?? "nothing");
                var line = WristRow(restartRow);
                var lineText = line != null ? line.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.text == restartRow.Label) : null;
                run.Check("the line about the restart shows", lineText != null, restartRow.Label);
                var desc = WristRow(descRow);
                var descText = desc != null ? desc.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.text == descRow.Label) : null;
                var switchRow = WristRow(row);
                var switchText = switchRow != null ? switchRow.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.text == row.Label) : null;
                run.Check("the switch's label fits", Fits(switchText, switchText != null ? switchText.rectTransform : null, out string fitS), fitS);
                run.Check("the description fits its row", Fits(descText, desc != null ? desc.transform as RectTransform : null, out string fitD), fitD);
                run.Check("the line about the restart fits its row", Fits(lineText, line != null ? line.transform as RectTransform : null, out string fitR), fitR);
                yield return Picture(run, "tubekit_switch");
                int px = lineText != null ? run.PixelsIn(lineText) : -1;
                run.Check("the picture shows the line about the restart", px > 15, $"{px} pixels stand out");
            }
            finally
            {
                entry.Value = wasOn;
                booted.SetValue(null, wasRunning);
            }
            yield return null;
        }

        /// <summary>the menu's tab row and the RETUBED page, straight on, filling the frame</summary>
        static IEnumerator Picture(SelfTestRun run, string name)
        {
            var h = Live();
            var parts = new List<RectTransform>();
            if (h != null)
            {
                parts.AddRange(Tabs(h).Where(b => b.gameObject.activeInHierarchy).Select(b => b.transform as RectTransform));
                var page = Pages(h).FirstOrDefault(p => p.name == "TubeKit_ModsPage" || p.name == "RETUBED_WristPage");
                if (page != null) parts.Add(page.transform as RectTransform);
            }
            if (!run.Check($"picture {name}: the wrist menu's tabs and RETUBED page are found", parts.Count >= 2, $"{parts.Count} part(s)")) yield break;
            yield return Docs.PictureOfParts(run, name, parts, 0.06f);
            var tab = Tabs(h).FirstOrDefault(b => b.name == "TubeKit_ModsTab" || b.name == "RETUBED_WristTab");
            var text = tab != null ? tab.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            int px = text != null ? run.PixelsIn(text) : -1;
            run.Check($"picture {name}: the RETUBED tab's text is drawn large enough to read", px > 150, $"{px} pixels stand out");
        }

        // ---- the game's wrist menu, read as TubeKit's wrist test mod reads it (tests\wristmenu\mod)
        static readonly FieldInfo pagesField = typeof(WristMenuStateHandler).GetField("_pages", Any);
        static readonly FieldInfo tabHandler = typeof(WristMenuStateButton).GetField("_wristMenuStateHandler", Any);
        static readonly FieldInfo openField = typeof(WristMenuManager).GetField("wristMenuOpen", Any);

        static WristMenuStateHandler Live()
        {
            foreach (var m in Object.FindObjectsByType<WristMenuManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                var open = m != null && m.isActiveAndEnabled ? openField.GetValue(m) as GameObject : null;
                var h = open != null ? open.GetComponentInChildren<WristMenuStateHandler>(true) : null;
                if (h != null) return h;
            }
            return null;
        }

        static List<WristMenuStateButton> Tabs(WristMenuStateHandler h) =>
            Object.FindObjectsByType<WristMenuStateButton>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID)
                .Where(b => b != null && tabHandler.GetValue(b) as WristMenuStateHandler == h).ToList();

        static List<WristMenuPage> Pages(WristMenuStateHandler h) => ((IList)pagesField.GetValue(h)).OfType<WristMenuPage>().Where(p => p != null).ToList();
    }
}
