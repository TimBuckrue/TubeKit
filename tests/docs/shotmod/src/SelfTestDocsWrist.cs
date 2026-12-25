// Suite "docs-wrist": the wrist menu's RETUBED tab in the Hub (code-wrist-menu.md).
//   mods_tab    the RETUBED tab open: My Mod's button Say Hello, then its page My Mod
//   mods_page   My Mod's page on the wrist: Enabled and Speed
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
            run.Check("the list holds My Mod's button, its page, then TubeKit's own page, and nothing else", list.SequenceEqual(new[] { "Say Hello", "My Mod", "TubeKit" }), string.Join(", ", list));
            yield return Picture(run, "mods_tab");

            run.Stage("My Mod's page on the wrist", 60f);
            yield return run.OpenWristSettings(my.Page);
            yield return new WaitForSecondsRealtime(0.5f);
            run.Check("the page shows Enabled On and Speed 100 %", run.WristSettingShown(my.EnabledRow) == "On" && run.WristSettingShown(my.SpeedRow) == "100 %",
                      $"{run.WristSettingShown(my.EnabledRow)}, {run.WristSettingShown(my.SpeedRow)}");
            yield return Picture(run, "mods_page");

            // gun-hub-facility.md and item-hub-facility.md: the switch of mod items in the Hub and the Facility
            yield return Switch(run);
            run.CloseWristMenu();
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
            string name = "TubeKit_Row " + row.Label;
            foreach (var t in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || t.name != name) continue;
                for (var up = t.parent; up != null; up = up.parent)
                    if (up.name == "TubeKit_ModsPage") return t.gameObject;
            }
            return null;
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
                var page = Pages(h).FirstOrDefault(p => p.name == "TubeKit_ModsPage");
                if (page != null) parts.Add(page.transform as RectTransform);
            }
            if (!run.Check($"picture {name}: the wrist menu's tabs and RETUBED page are found", parts.Count >= 2, $"{parts.Count} part(s)")) yield break;
            yield return Docs.PictureOfParts(run, name, parts, 0.06f);
            var tab = Tabs(h).FirstOrDefault(b => b.name == "TubeKit_ModsTab");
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
