// The self-test's view of a mod's settings page in the game's ConfiguR app (on the Hub's VendO).
//
// Opening: the Hub has more than one VendO (the main one and the onboarding one). As RETUBED's own probe does, the
// ConfiguR app chosen is one that already built this page, else the main VendO's before the onboarding one's, then one
// that is up. Its VendO is switched on if a parent is off, it goes home if no app is up, and it opens the ConfiguR app,
// then the page's tab, as the player's own navigation does.
//
// Rows are read from and driven through their widgets in that app, as the player sees and touches them: a toggle's
// state and its ToggleOn / ToggleOff, a slider's value (its own change event, as a drag raises it) and the read-out
// TubeKit writes, a button's onClick. The widgets come from the Settings module's own record of what it built
// (SettingsBook.ViewIn), so a widget that did not refresh, or a broken link from a widget to its entry, shows.
//
// Game side (v200596): Footlong.VendOS.VendOS (AllApps, CurrentApp, NavigateHome, NavigateAppState),
// ConfiguR.SettingsAppState(string), App.VendOS and Open, VendOSToggle (IsOn, ToggleOn, ToggleOff), the sliders'
// Slider child. RETUBED side, by reflection: ConfiguR.PortInitialized,
// PortTabs, PortCurrentTab.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using Footlong.VendOS.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ConfiguRApp = Footlong.VendOS.ConfiguR.ConfiguR;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKit.Backend
{
    internal static class SelfTestSettings
    {
        const BindingFlags Pub = BindingFlags.Public | BindingFlags.Instance;

        static bool PortInitialized(ConfiguRApp c) => typeof(ConfiguRApp).GetProperty("PortInitialized", Pub)?.GetValue(c) is bool b && b;

        static string PortCurrentTab(ConfiguRApp c) => typeof(ConfiguRApp).GetProperty("PortCurrentTab", Pub)?.GetValue(c) as string;

        static bool HasTab(ConfiguRApp c, string key) =>
            typeof(ConfiguRApp).GetProperty("PortTabs", Pub)?.GetValue(c) is IDictionary d ? d.Contains(key)
            : typeof(ConfiguRApp).GetProperty("PortTabs", Pub)?.GetValue(c) is IEnumerable e && ContainsKey(e, key);

        static bool ContainsKey(IEnumerable pairs, string key)
        {
            foreach (var p in pairs)
            {
                var k = p?.GetType().GetProperty("Key")?.GetValue(p) as string;
                if (k == key) return true;
            }
            return false;
        }

        static ConfiguRApp ConfigureOf(VendOSApp v)
        {
            foreach (var a in v.AllApps)
                if (a is ConfiguRApp c) return c;
            return null;
        }

        static bool Onboarding(Component c)
        {
            for (var t = c.transform; t != null; t = t.parent)
                if (t.name.Contains("Onboarding")) return true;
            return false;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static VendOSApp Find(string key)
        {
            VendOSApp best = null;
            int bestScore = -1;
            foreach (var v in UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (v == null || !v.gameObject.scene.IsValid() || !v.gameObject.scene.isLoaded) continue;
                var c = ConfigureOf(v);
                if (c == null) continue;
                int s = 0;
                if (PortInitialized(c) && HasTab(c, key)) s += 16;
                if (!Onboarding(v)) s += 8;
                if (v.gameObject.activeInHierarchy) s += 2;
                if (v.CurrentApp != null) s += 1;
                if (s > bestScore) { best = v; bestScore = s; }
            }
            return best;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        /// <summary>
        /// opens the page's tab in the Hub's ConfiguR app. done gets null when it shows, else why not. Steps one frame at
        /// a time; every game call is inside a guard
        /// </summary>
        internal static IEnumerator Open(SettingsPage page, float seconds, Action<string> done, Func<bool> stop)
        {
            float end = Time.realtimeSinceStartup + seconds;
            VendOSApp vendo = null;
            while (vendo == null)
            {
                if (stop()) yield break;
                try { vendo = Find(page.Key); } catch (Exception e) { done("the game's VendO is not as TubeKit knows it (" + e.GetType().Name + ")"); yield break; }
                if (vendo != null) break;
                if (Time.realtimeSinceStartup > end) { done("no VendO with a ConfiguR app in this scene"); yield break; }
                yield return null;
            }
            ConfiguRApp c = ConfigureOf(vendo);
            if (!PortInitialized(c))
            {
                string why = null;
                try { why = Wake(vendo); } catch (Exception e) { why = "the VendO did not start (" + e.GetType().Name + ": " + e.Message + ")"; }
                if (why != null) { done(why); yield break; }
                for (int i = 0; i < 3; i++) yield return null;
                float home = Time.realtimeSinceStartup + 10f;
                while (vendo.CurrentApp == null && Time.realtimeSinceStartup < home && !stop()) yield return null;
                try
                {
                    if (vendo.CurrentApp == null) vendo.NavigateHome();
                }
                catch (Exception) { }
                yield return null;
                yield return null;
                try { vendo.NavigateAppState(c, null); }
                catch (Exception) { try { c.Open(); } catch (Exception) { } }
            }
            while (!PortInitialized(c))
            {
                if (stop()) yield break;
                if (Time.realtimeSinceStartup > end) { done($"the ConfiguR app on {PathOf(vendo.transform)} built no pages"); yield break; }
                yield return null;
            }
            try { Navigate(c, page.Key); }
            catch (Exception e) { done("the ConfiguR app did not open the page (" + e.GetType().Name + ": " + e.Message + ")"); yield break; }
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.6f);      // the tab order is kept every 0.5 s
            if (!HasTab(c, page.Key)) { done($"the ConfiguR app has no tab for the page {page.Key}"); yield break; }
            Opened(page, c);
            string current = PortCurrentTab(c);
            done(current == page.Key ? null : $"the ConfiguR app shows the tab {current ?? "none"}, not {page.Key}");
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Wake(VendOSApp vendo)
        {
            if (vendo.gameObject.activeInHierarchy) return null;
            // the VendO is part of the scene: any parent that is off is switched on, so its apps can run
            for (var up = vendo.transform; up != null; up = up.parent)
                if (!up.gameObject.activeSelf) up.gameObject.SetActive(true);
            return vendo.gameObject.activeInHierarchy ? null : "the VendO cannot be switched on";
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Navigate(ConfiguRApp c, string key)
        {
            if (c.VendOS != null) c.VendOS.NavigateAppState(c, new ConfiguRApp.SettingsAppState(key));
            else c.Open();
        }

        // ---- rows, as the player sees and touches them: the widgets of the ConfiguR app that shows the page

        static readonly Dictionary<string, ConfiguRApp> opened = new Dictionary<string, ConfiguRApp>();

        static void Opened(SettingsPage page, ConfiguRApp c) { if (page != null && c != null) opened[page.Key] = c; }

        /// <summary>the page's tab and its rows' widgets in the ConfiguR app that shows it: the one OpenSettings opened,
        /// else one that is up. Null when no app shows the page</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        static bool View(SettingsPage page, out Component tab, out List<SettingsRow> rows, out List<object> widgets)
        {
            tab = null;
            rows = null;
            widgets = null;
            var book = SettingsHub.Book;
            if (book == null || page == null) return false;
            var tried = new List<ConfiguRApp>();
            if (opened.TryGetValue(page.Key, out var first) && first != null) tried.Add(first);
            var all = UnityEngine.Object.FindObjectsByType<ConfiguRApp>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in all) if (c != null && c.gameObject.activeInHierarchy && !tried.Contains(c)) tried.Add(c);
            foreach (var c in all) if (c != null && !tried.Contains(c)) tried.Add(c);
            foreach (var c in tried)
            {
                if (!book.ViewIn(c, page, out var t, out rows, out widgets)) continue;
                tab = t as Component;
                return true;
            }
            return false;
        }

        /// <summary>the row's widget in the app that shows its page, or null with why</summary>
        static Component WidgetOf(SettingsRow row, out string why)
        {
            why = null;
            if (row == null) { why = "no row"; return null; }
            if (!View(row.Page, out _, out var rows, out var widgets))
            {
                why = $"no ConfiguR app shows the page {row.Page.Title}: open it first with OpenSettings";
                return null;
            }
            int i = rows.IndexOf(row);
            var w = i >= 0 ? widgets[i] as Component : null;
            if (w == null) why = $"the ConfiguR app has no widget for the row \"{row.Label}\" (it could not be built, or was added after the page)";
            return w;
        }

        /// <summary>what the row's widget shows, or null (why says why)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Shown(SettingsRow row, out string why)
        {
            var w = WidgetOf(row, out why);
            if (w == null) return null;
            if (w is VendOSToggle t) return t.IsOn ? row.OnText : row.OffText;
            if (w is FreeVendOSSlider)
            {
                var text = w.GetComponent<TubeKitRowText>()?.Text;
                if (text != null) return text.text;
            }
            if (w is FixedVendOSSlider)
            {
                var slider = w.GetComponentInChildren<Slider>(true);
                int i = slider != null ? Mathf.RoundToInt(slider.value) : -1;
                if (row.Labels != null && i >= 0 && i < row.Labels.Length) return row.Labels[i];
                why = $"the row \"{row.Label}\" shows position {i}, which has no label";
                return null;
            }
            var label = w.GetComponentInChildren<TMP_Text>(true);
            if (label != null) return label.text;
            why = $"the widget of the row \"{row.Label}\" shows no text";
            return null;
        }

        /// <summary>the widget looks dimmed: not interactable, no pointer, faded (RETUBED's look for a row that does
        /// not apply)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static bool LooksDimmed(Component w)
        {
            var g = w != null ? w.GetComponent<CanvasGroup>() : null;
            return g != null && !g.interactable && !g.blocksRaycasts && g.alpha < 0.5f;
        }

        internal static bool? Dimmed(SettingsRow row, out string why)
        {
            var w = WidgetOf(row, out why);
            return w == null ? (bool?)null : LooksDimmed(w);
        }

        /// <summary>every value the row can show, in order (index 0 to Count), from the Settings module's own texts</summary>
        internal static List<string> Options(SettingsRow row)
        {
            var list = new List<string>();
            if (row == null || row.SetIndex == null) return list;
            for (int i = 0; i <= Math.Max(0, row.Count) && i <= SettingsRules.MaxSteps; i++)
                list.Add(TextAt(row, i));
            return list;
        }

        static string TextAt(SettingsRow row, int i)
        {
            if (row.Look == RowLook.Toggle) return i == 1 ? row.OnText : row.OffText;
            if (row.Labels != null && i >= 0 && i < row.Labels.Length) return row.Labels[i];
            return SettingsHub.SafeText(row, i);
        }

        /// <summary>sets the row through its widget, as a player's press or drag does: null when it took the value</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Set(SettingsRow row, string shown)
        {
            var w = WidgetOf(row, out var why);
            if (w == null) return why;
            if (LooksDimmed(w)) return $"the row \"{row.Label}\" is dimmed";
            var options = Options(row);
            int index = options.IndexOf(shown);
            if (index < 0) return $"the row \"{row.Label}\" has no value shown as \"{shown}\" ({string.Join(", ", options)})";
            if (w is VendOSToggle t)
            {
                if (index == 1) t.ToggleOn(); else t.ToggleOff();
                return null;
            }
            if (w is FreeVendOSSlider || w is FixedVendOSSlider)
            {
                var slider = w.GetComponentInChildren<Slider>(true);
                if (slider == null) return $"the row \"{row.Label}\" has no slider";
                slider.value = index;       // the slider's own event, as a drag raises it
                return null;
            }
            return $"the row \"{row.Label}\" takes no value";
        }

        /// <summary>presses the row's widget as a player does: a button's click, a toggle's other side. Null when it
        /// took the press</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string Press(SettingsRow row)
        {
            var w = WidgetOf(row, out var why);
            if (w == null) return why;
            if (LooksDimmed(w)) return $"the row \"{row.Label}\" is dimmed";
            if (w is VendOSToggle t)
            {
                if (t.IsOn) t.ToggleOff(); else t.ToggleOn();
                return null;
            }
            if (row.Kind == SettingsRowKind.Button && w is Button b)
            {
                b.onClick.Invoke();
                return null;
            }
            return $"the row \"{row.Label}\" is a {row.Kind.ToString().ToLowerInvariant()}: it takes no press";
        }

        /// <summary>the text on the page's tab, or null (why says why)</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static string TabText(SettingsPage page, out string why)
        {
            why = null;
            if (!View(page, out var tab, out _, out _)) { why = $"no ConfiguR app shows the page {page?.Title}"; return null; }
            var t = tab != null ? tab.GetComponentInChildren<TMP_Text>(true) : null;
            if (t == null) why = "the page's tab shows no text";
            return t?.text;
        }

        /// <summary>how many of the page's rows the app built, or -1 when no app shows the page</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static int RowCount(SettingsPage page)
        {
            if (!View(page, out _, out _, out var widgets)) return -1;
            int n = 0;
            foreach (var w in widgets) if (w is Component c && c != null) n++;
            return n;
        }
    }
}
