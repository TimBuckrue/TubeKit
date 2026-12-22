// Suite "docs-settings": My Mod's settings page in the game's ConfiguR app (code-settings-page.md, code-first-mod.md).
//   configur_page   a VendO in ConfiguR on the tab My Mod: the toggle Enabled (On) and the slider Speed (100 %)
//   configur_rows   the same page as code-settings-page.md leaves it: the choice Style, the button Reset Speed, and the
//                   line Changes apply at once added under the two rows at run time, with the page's own calls (rows
//                   added to a page that is shown appear at once). Speed's EnabledWhen is checked by dimming it
// In the Indoor Range: a fresh profile's Hub has no VendO the player can use yet (its main one comes later), and every
// VendO's ConfiguR has the mods' pages. Run 1 took this in the Hub and pictured a VendO stored out of sight. Left out
// of a release build.
using System.Collections;
using System.Linq;
using TubeKit;
using UnityEngine;

namespace TubeKitDocsShots
{
    internal static class DocsSettings
    {
        static bool InView(RectTransform r, RectTransform area)
        {
            if (r == null || area == null) return false;
            var c = new Vector3[4];
            r.GetWorldCorners(c);
            var a = new Vector3[4];
            area.GetWorldCorners(a);
            var lo = area.InverseTransformPoint(a[0]);
            var hi = area.InverseTransformPoint(a[2]);
            return c.All(w =>
            {
                var p = area.InverseTransformPoint(w);
                return p.y >= lo.y - 1f && p.y <= hi.y + 1f;
            });
        }

        public static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("loading the Indoor Range", 480f);
            yield return run.WaitForHub();
            yield return run.LoadLevel(Docs.IndoorRange, 360f);
            yield return run.WaitGame(1f);
            var my = MyModPlugin.I;
            if (!run.Check("My Mod is loaded", my != null && my.Page != null)) yield break;
            my.Enabled.Value = true;
            my.Speed.Value = 1f;
            var s = Docs.RangeSpawner();
            if (!run.Check("the range has a VendO", s != null)) yield break;
            var v = s.VendOS;

            run.Stage("My Mod's page in ConfiguR", 120f);
            yield return run.OpenSettings(my.Page);
            yield return new WaitForSecondsRealtime(0.6f);
            run.Check("the range's VendO, the one in front of the player, shows ConfiguR", v.CurrentApp != null && v.CurrentApp.AppName == "ConfiguR",
                      v.CurrentApp != null ? v.CurrentApp.AppName : "no app");
            run.Check("the tab says My Mod", run.SettingsTabText(my.Page) == "My Mod", run.SettingsTabText(my.Page) ?? "no tab");
            run.Check("the toggle shows On and the slider 100 %", run.SettingShown(my.EnabledRow) == "On" && run.SettingShown(my.SpeedRow) == "100 %",
                      $"{run.SettingShown(my.EnabledRow)}, {run.SettingShown(my.SpeedRow)}");
            // the tab list scrolled so the mod's tab, selected, shows: run 2's list ended at RETUBED Graphics
            // the tab's text, not the page's title: in a scrolling list that does not also hold the row Enabled
            var tab = v.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(t =>
            {
                if (!t.isActiveAndEnabled || t.text.Trim() != "My Mod") return false;
                var sr = t.GetComponentInParent<UnityEngine.UI.ScrollRect>();
                return sr != null && !sr.GetComponentsInChildren<TMPro.TMP_Text>(false).Any(x => x.text.Trim() == "Enabled");
            });
            var scroll = tab != null ? tab.GetComponentInParent<UnityEngine.UI.ScrollRect>() : null;
            bool shown = false;
            if (scroll != null)
            {
                var view = scroll.viewport != null ? scroll.viewport : scroll.transform as RectTransform;
                foreach (float at in new[] { -1f, 0f, 0.25f, 0.5f, 0.75f, 1f })
                {
                    if (at >= 0f) { scroll.StopMovement(); scroll.verticalNormalizedPosition = at; }
                    yield return null;
                    yield return null;
                    if (InView(tab.transform.parent as RectTransform ?? tab.rectTransform, view)) { shown = true; break; }
                }
            }
            if (!run.Check("the tab list shows the tab My Mod", shown, tab == null ? "no tab My Mod in a scrolling list" : scroll == null ? "no scroll" : "it stays out of the list's view"))
                yield return Docs.FailedPicture(run, v, "my_mod_tab");
            yield return Docs.VendoPicture(run, "configur_page", v);
            int tabPx = tab != null ? run.PixelsIn(tab) : -1;
            run.Check("the picture shows the tab My Mod", tabPx > 15, $"{tabPx} pixels stand out");
            var label = v.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(t => t.isActiveAndEnabled && t.text == "Enabled");
            int px = label != null ? run.PixelsIn(label) : -1;
            run.Check("the picture shows the row Enabled", px > 15, $"{px} pixels stand out");

            // code-settings-page.md: the rest of the rows, made as the page's code makes them
            run.Stage("My Mod's page with every kind of row", 120f);
            var style = my.Config.Bind("General", "Style", Look.Plain, "How the feature looks.");
            style.Value = Look.Plain;
            var styleRow = my.Page.Choice(style, "Style");
            my.Page.Button("Reset Speed", () => my.Speed.Value = (float)my.Speed.DefaultValue);
            my.Page.Label("Changes apply at once.");
            my.SpeedRow.EnabledWhen = () => my.Enabled.Value;
            yield return new WaitForSecondsRealtime(0.6f);
            run.Check("the page has five rows", run.SettingsRowCount(my.Page) == 5, run.SettingsRowCount(my.Page) + " rows");
            run.Check("Style shows Plain", run.SettingShown(styleRow) == "Plain", run.SettingShown(styleRow) ?? "nothing");
            my.Enabled.Value = false;
            yield return new WaitForSecondsRealtime(0.3f);
            run.Check("Speed is dimmed while Enabled is off", run.SettingDimmed(my.SpeedRow));
            my.Enabled.Value = true;
            my.Speed.Value = 1.5f;
            yield return new WaitForSecondsRealtime(0.3f);
            run.Check("Speed is not dimmed while Enabled is on", !run.SettingDimmed(my.SpeedRow));
            var reset = my.Page.Rows.FirstOrDefault(r => r.Kind == SettingsRowKind.Button);
            run.Check("a press of Reset Speed puts Speed back to 100 %", reset != null && run.PressSetting(reset) && Mathf.Approximately(my.Speed.Value, 1f),
                      $"Speed {my.Speed.Value}");
            yield return new WaitForSecondsRealtime(0.4f);
            run.Check("the slider shows 100 %", run.SettingShown(my.SpeedRow) == "100 %", run.SettingShown(my.SpeedRow));
            yield return Docs.VendoPicture(run, "configur_rows", v);
            var note = v.GetComponentsInChildren<TMPro.TMP_Text>(false).FirstOrDefault(t => t.isActiveAndEnabled && t.text == "Changes apply at once.");
            int notePx = note != null ? run.PixelsIn(note) : -1;
            run.Check("the picture shows the line Changes apply at once.", notePx > 15, $"{notePx} pixels stand out");
            try { v.NavigateHome(); } catch (System.Exception) { }
        }
    }

    /// <summary>the choices of My Mod's setting Style, as code-settings-page.md has them</summary>
    public enum Look { Plain, Bright, Dark }
}
