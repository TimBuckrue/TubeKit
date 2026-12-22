// Suite "docs-wrist": the wrist menu's MODS tab in the Hub (code-wrist-menu.md).
//   mods_tab    the MODS tab open: My Mod's button Say Hello, then its page My Mod
//   mods_page   My Mod's page on the wrist: Enabled and Speed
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

            run.Stage("the MODS tab", 90f);
            yield return run.OpenWristMenu();
            run.Check("a press of the MODS tab shows it", run.PressWristTab("MODS") && run.WristTab() == "MODS", run.WristTab() ?? "no tab");
            yield return new WaitForSecondsRealtime(0.8f);
            if (run.WristListShown().Count == 0) { run.PressWristControl("Back"); yield return new WaitForSecondsRealtime(0.3f); }
            var list = run.WristListShown().ToList();
            run.Check("the list holds My Mod's button, then its page, and nothing else", list.SequenceEqual(new[] { "Say Hello", "My Mod" }), string.Join(", ", list));
            yield return Picture(run, "mods_tab");

            run.Stage("My Mod's page on the wrist", 60f);
            yield return run.OpenWristSettings(my.Page);
            yield return new WaitForSecondsRealtime(0.5f);
            run.Check("the page shows Enabled On and Speed 100 %", run.WristSettingShown(my.EnabledRow) == "On" && run.WristSettingShown(my.SpeedRow) == "100 %",
                      $"{run.WristSettingShown(my.EnabledRow)}, {run.WristSettingShown(my.SpeedRow)}");
            yield return Picture(run, "mods_page");
            run.CloseWristMenu();
        }

        /// <summary>the menu's tab row and the MODS page, straight on, filling the frame</summary>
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
            if (!run.Check($"picture {name}: the wrist menu's tabs and MODS page are found", parts.Count >= 2, $"{parts.Count} part(s)")) yield break;
            yield return Docs.PictureOfParts(run, name, parts, 0.06f);
            var tab = Tabs(h).FirstOrDefault(b => b.name == "TubeKit_ModsTab");
            var text = tab != null ? tab.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            int px = text != null ? run.PixelsIn(text) : -1;
            run.Check($"picture {name}: the MODS tab's text is drawn large enough to read", px > 150, $"{px} pixels stand out");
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
