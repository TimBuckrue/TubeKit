// TubeKit's in-game test of the Settings module: two small mods in one DLL. The first has a page with one row of every
// kind and the self-test suite "settings". The second has a page of its own, so the test can show that two mods' pages
// do not collide. Both also ask for the same page key, which TubeKit must keep apart.
//
// Run it (python tests\settings\mod\build_mod.py --help says how to build and install it):
//   RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.settings:settings -tubekit-selftest-out <folder>
//
// The checks open the Hub's ConfiguR app as the player does (the VendO's own navigation), then work its rows through
// the widgets' own events (a toggle's ToggleOn, a slider's value, a button's onClick), which is what a press does.
// This is a test mod: it reads the game's ConfiguR directly. A real mod never needs to.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using Footlong.VendOS.UI;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.UI;
using ConfiguRApp = Footlong.VendOS.ConfiguR.ConfiguR;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitTests.Settings
{
    public enum TestMode { First, Second_Mode, Third }

    [BepInPlugin(Guid, "TubeKit Settings Test", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public sealed class SettingsTestMod : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.settings";
        public const string Title = "TubeKit Test";
        public const string SharedKey = "tk_shared";
        internal static readonly string[] PickOptions = { "Low", "Medium", "High" };
        internal static readonly string[] LongOptions = { "a", "b", "c", "d", "e", "f" };
        internal static readonly string[] LongShown = { "Alpha", "Bravo", "Charlie", "Delta", "Echo", "Foxtrot" };
        internal static readonly string[] SideShown = { "Left", "Right" };
        internal static string VolumeText(float v) => Mathf.RoundToInt(v * 100f) + " %";

        internal static SettingsTestMod I;
        internal TubeMod Mod;
        internal SettingsPage Page, Shared, WristOnly;
        internal ConfigEntry<bool> Toggle, Dimmed, Conditional;
        internal ConfigEntry<string> Pick, Long;
        internal ConfigEntry<TestMode> Mode;
        internal ConfigEntry<int> Side, Count;
        internal ConfigEntry<float> Volume;
        internal SettingsRow ToggleRow, PickRow, LongRow, ModeRow, SideRow, VolumeRow, CountRow, ButtonRow, LabelRow, DimmedRow, ConditionalRow;
        internal readonly Dictionary<string, int> Fired = new Dictionary<string, int>();
        internal int Presses;

        internal void Count1(string what) => Fired[what] = Fired.TryGetValue(what, out var n) ? n + 1 : 1;
        internal int CountOf(string what) => Fired.TryGetValue(what, out var n) ? n : 0;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Toggle = Config.Bind("Test", "Toggle", false, "A toggle.");
            Pick = Config.Bind("Test", "Pick", "Medium", new ConfigDescription("A choice of three.", new AcceptableValueList<string>(PickOptions)));
            Long = Config.Bind("Test", "Long", "a", "A choice of six, as steps.");
            Mode = Config.Bind("Test", "Mode", TestMode.First, "An enum.");
            Side = Config.Bind("Test", "Side", 0, "An index, as a toggle.");
            Volume = Config.Bind("Test", "Volume", 1f, new ConfigDescription("A float slider.", new AcceptableValueRange<float>(0f, 2f)));
            Count = Config.Bind("Test", "Count", 5, new ConfigDescription("An int slider.", new AcceptableValueRange<int>(0, 10)));
            Dimmed = Config.Bind("Test", "Dimmed", false, "A row that is always dimmed.");
            Conditional = Config.Bind("Test", "Conditional", false, "A row enabled only while Toggle is on.");
            foreach (var e in new ConfigEntryBase[] { Toggle, Pick, Long, Mode, Side, Volume, Count, Dimmed, Conditional })
            {
                string key = e.Definition.Key;
                Config.SettingChanged += (s, a) => { if (a.ChangedSetting == e) Count1("entry " + key); };
            }

            Page = Mod.Settings.AddPage(Title, new SettingsPageOptions { Order = 1, OnConfiguR = true });
            ToggleRow = Page.Toggle(Toggle, "Toggle");
            PickRow = Page.Choice(Pick, "Pick");
            LongRow = Page.Choice(Long, "Long", LongOptions, LongShown);
            ModeRow = Page.Choice(Mode, "Mode");
            SideRow = Page.Choice(Side, SideShown, "Side", ChoiceStyle.Toggle);
            VolumeRow = Page.Slider(Volume, "Volume", new SliderOptions { Step = 0.25f, Format = VolumeText });
            CountRow = Page.Slider(Count, "Count");
            ButtonRow = Page.Button("Press Me", () => Presses++);
            LabelRow = Page.Label("A note under the rows.");
            DimmedRow = Page.Toggle(Dimmed, "Dimmed");
            DimmedRow.Enabled = false;
            ConditionalRow = Page.Toggle(Conditional, "Conditional");
            ConditionalRow.EnabledWhen = () => Toggle.Value;
            foreach (var r in Page.Rows)
            {
                string label = r.Label;
                r.Changed += _ => Count1("row " + label);
            }
            Shared = Mod.Settings.AddPage("Shared", new SettingsPageOptions { Key = SharedKey, OnConfiguR = true });
            Shared.Label("The first mod's shared page.");
            WristOnly = Mod.Settings.AddPage("Wrist Only");   // the default: on the wrist only
            WristOnly.Label("A page kept out of ConfiguR.");

            Mod.SelfTest.Suite("settings", run => SettingsSuite.Run(run, this), new SelfTestOptions { TimeLimitSeconds = 1200f });
        }
    }

    [BepInPlugin(Guid, "TubeKit Settings Test Two", "0.1.0")]
    [BepInDependency(TubeKitInfo.Guid, "1.0.0")]
    public sealed class SettingsTestModTwo : BaseUnityPlugin
    {
        public const string Guid = "tubekit.test.settings2";
        internal static SettingsTestModTwo I;
        internal TubeMod Mod;
        internal SettingsPage Page, Shared;
        internal ConfigEntry<bool> Toggle;

        void Awake()
        {
            I = this;
            Mod = TubeMod.Register(this);
            Toggle = Config.Bind("Test", "Toggle", false, "The second mod's toggle.");
            // the same title as the first mod's page: the made keys differ by the GUID
            Page = Mod.Settings.AddPage(SettingsTestMod.Title, new SettingsPageOptions { Order = -1, OnConfiguR = true });
            Page.Toggle(Toggle, "Toggle");
            Shared = Mod.Settings.AddPage("Shared", new SettingsPageOptions { Key = SettingsTestMod.SharedKey, OnConfiguR = true });
            Shared.Label("The second mod's shared page.");
        }
    }

    internal static class SettingsSuite
    {
        static readonly FieldInfo valueText = typeof(FreeVendOSSlider).GetField("_valueText", BindingFlags.NonPublic | BindingFlags.Instance);

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static List<GameObject> Rows(ConfiguRApp c, string key)
        {
            var set = c.PortTabRows(key);
            if (set == null) return new List<GameObject>();
            return set.Where(g => g != null).OrderBy(g => g.transform.GetSiblingIndex()).ToList();
        }

        static Button Tab(ConfiguRApp c, string key) => c.PortTabs.TryGetValue(key, out var b) ? b : null;

        static string TabText(Button b) => b != null ? b.GetComponentInChildren<TMP_Text>(true)?.text : null;

        static int Index(Button b) => b != null ? b.transform.GetSiblingIndex() : -1;

        static bool Dimmed(GameObject g)
        {
            var cg = g != null ? g.GetComponent<CanvasGroup>() : null;
            return cg != null && !cg.interactable && !cg.blocksRaycasts && cg.alpha < 0.5f;
        }

        static Slider SliderOf(GameObject g) => g.GetComponentInChildren<Slider>(true);

        static string StepText(GameObject g)
        {
            var s = g.GetComponent<FreeVendOSSlider>();
            return s != null ? (valueText?.GetValue(s) as TMP_Text)?.text : null;
        }

        static string PathOf(Transform t)
        {
            var parts = new List<string>();
            for (; t != null; t = t.parent) parts.Add(t.name + (t.gameObject.activeSelf ? "" : "(off)"));
            parts.Reverse();
            return string.Join("/", parts);
        }

        static bool Onboarding(Component c)
        {
            for (var t = c.transform; t != null; t = t.parent)
                if (t.name.Contains("Onboarding")) return true;
            return false;
        }

        static ConfiguRApp ConfigureOf(VendOSApp v) => v.AllApps.OfType<ConfiguRApp>().FirstOrDefault();

        // The Hub has more than one VendO: the main one and the onboarding one. As RETUBED's own probe does: a ConfiguR
        // app that already built this page first (the player opened it), else the main VendO before the onboarding one,
        // then one that is already up (active, with a current app).
        static int Score(VendOSApp v, string key)
        {
            var c = ConfigureOf(v);
            if (c == null) return -1;
            int s = 0;
            if (c.PortInitialized && c.PortTabs.ContainsKey(key)) s += 16;
            if (!Onboarding(v)) s += 8;
            if (v.gameObject.activeInHierarchy) s += 2;
            if (v.CurrentApp != null) s += 1;
            return s;
        }

        static VendOSApp HubVendO(string key) =>
            UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(v => v != null && v.gameObject.scene.IsValid() && v.gameObject.scene.isLoaded && ConfigureOf(v) != null)
                .OrderByDescending(v => Score(v, key)).FirstOrDefault();

        static void Navigate(ConfiguRApp c, string key)
        {
            if (c.VendOS != null) c.VendOS.NavigateAppState(c, new ConfiguRApp.SettingsAppState(key));
            else c.Open();
        }

        internal static IEnumerator Run(SelfTestRun run, SettingsTestMod m)
        {
            var two = SettingsTestModTwo.I;
            run.Stage("wait for the Hub", 900);
            yield return run.WaitForHub();
            yield return run.WaitSettled();

            run.Stage("the module", 30);
            run.Check("the Settings feature is available", TubeFeatures.Settings.IsAvailable, TubeFeatures.Settings.ToString());
            run.Check("the pages are available", m.Page.Status.IsAvailable && two != null && two.Page.Status.IsAvailable,
                $"{m.Page.Status}; second mod {(two != null ? two.Page.Status.ToString() : "not loaded")}");
            run.Check("upkeep: RawValue reads the file", m.Mod.Settings.RawValue("Test", "Pick") == m.Pick.Value,
                $"raw '{m.Mod.Settings.RawValue("Test", "Pick")}', entry '{m.Pick.Value}'");

            run.Stage("open the Hub's ConfiguR app", 150);
            VendOSApp vendo = null;
            float until = Time.realtimeSinceStartup + 30f;
            while (vendo == null && Time.realtimeSinceStartup < until)
            {
                vendo = HubVendO(m.Page.Key);
                if (vendo == null) yield return null;
            }
            var c = vendo != null ? ConfigureOf(vendo) : null;
            run.Check("the Hub has a ConfiguR app", c != null, vendo != null ? PathOf(vendo.transform) : "no VendO with a ConfiguR app");
            if (c == null) yield break;
            run.Log($"VendO {PathOf(vendo.transform)}: active {vendo.gameObject.activeInHierarchy}, current app {(vendo.CurrentApp != null ? vendo.CurrentApp.name : "none")}, Configure built before {c.PortInitialized}");
            if (!c.PortInitialized)
            {
                if (!vendo.gameObject.activeInHierarchy)
                {
                    // the VendO is part of the scene. Whatever ancestor is off is switched on, so its apps can run
                    for (var up = vendo.transform; up != null; up = up.parent)
                        if (!up.gameObject.activeSelf) { run.Log("switching on " + PathOf(up)); up.gameObject.SetActive(true); }
                    yield return Frames(3);
                }
                until = Time.realtimeSinceStartup + 10f;
                while (vendo.CurrentApp == null && Time.realtimeSinceStartup < until) yield return null;
                if (vendo.CurrentApp == null)
                {
                    try { vendo.NavigateHome(); }
                    catch (Exception e) { run.Log("the VendO did not go home: " + e.Message); }
                    yield return Frames(2);
                }
                try { vendo.NavigateAppState(c, null); }
                catch (Exception e) { run.Log("the VendO did not open the ConfiguR app (" + e.Message + "). Opening it directly."); c.Open(); }
            }
            until = Time.realtimeSinceStartup + 60f;
            while (!c.PortInitialized && Time.realtimeSinceStartup < until) yield return null;
            run.Check("the ConfiguR app built its pages", c.PortInitialized, $"{PathOf(c.transform)} in scene '{c.gameObject.scene.name}'");
            if (!c.PortInitialized) yield break;
            yield return new WaitForSecondsRealtime(1.2f);   // the tab order is kept every 0.5 s

            run.Stage("the page and its place", 60);
            var tab = Tab(c, m.Page.Key);
            run.Check("the page is in the ConfiguR app", tab != null && TabText(tab) == SettingsTestMod.Title && m.Page.ShownIn >= 1,
                $"key {m.Page.Key}, tab text '{TabText(tab)}', shown in {m.Page.ShownIn}");
            int lastRecomp = c.PortTabs.Where(kv => kv.Key.StartsWith("recomp", StringComparison.Ordinal) && kv.Value != null).Select(kv => Index(kv.Value)).DefaultIfEmpty(-1).Max();
            var mine = new[] { two?.Page, m.Shared, two?.Shared, m.Page }.Where(p => p != null).ToList();
            var at = mine.Select(p => Index(Tab(c, p.Key))).ToList();
            string order = string.Join(", ", c.PortTabs.OrderBy(kv => Index(kv.Value)).Select(kv => kv.Key));
            run.Check("every mod page comes after RETUBED's pages", lastRecomp >= 0 && at.All(i => i > lastRecomp), $"tabs: {order}");
            run.Log("the wrist menu feature: " + TubeFeatures.WristMenu);
            if (TubeFeatures.WristMenu.IsAvailable)
                run.Check("a page with OnConfiguR false is not in the ConfiguR app while the wrist menu is available, and neither is TubeKit's own page",
                    Tab(c, m.WristOnly.Key) == null && m.WristOnly.ShownIn == 0 && !c.PortTabs.ContainsKey("tubekit_main"), $"tabs: {order}");
            else
                run.Check("a page with OnConfiguR false is in the ConfiguR app while the wrist menu is unavailable",
                    Tab(c, m.WristOnly.Key) != null && m.WristOnly.ShownIn >= 1, $"tabs: {order}");
            run.Check("mod pages are sorted by Order, then by the order they were added",
                at[0] < at[1] && at[0] < at[2] && at[1] < at[3] && at[2] < at[3], $"second mod (Order -1) {at[0]}, shared {at[1]} and {at[2]}, first mod (Order 1) {at[3]}");

            var rows = Rows(c, m.Page.Key);
            var want = new[] { typeof(VendOSToggle), typeof(FixedVendOSSlider), typeof(FreeVendOSSlider), typeof(FixedVendOSSlider), typeof(VendOSToggle),
                typeof(FreeVendOSSlider), typeof(FreeVendOSSlider), typeof(Button), typeof(Button), typeof(VendOSToggle), typeof(VendOSToggle) };
            bool kinds = rows.Count == want.Length && rows.Select((g, i) => g.GetComponent(want[i]) != null).All(x => x);
            run.Check("each row kind shows as the game's own row", kinds && m.Page.Rows.Count == want.Length,
                $"{rows.Count} rows: {string.Join(", ", rows.Select(g => string.Join("/", g.GetComponents<MonoBehaviour>().Select(x => x.GetType().Name).Take(2))))}");
            if (!kinds) yield break;
            GameObject R(SettingsRow r) => rows[m.Page.Rows.ToList().IndexOf(r)];

            Navigate(c, m.Page.Key);
            yield return Frames(2);
            run.Check("the page's rows show on its tab", c.PortCurrentTab == m.Page.Key && rows.All(g => g.activeSelf), $"current tab {c.PortCurrentTab}");

            run.Stage("toggle", 30);
            var t = R(m.ToggleRow).GetComponent<VendOSToggle>();
            m.Toggle.Value = false;
            yield return Frames(2);
            run.Check("a value set in code shows in the toggle", !t.IsOn);
            m.Toggle.Value = true;
            yield return Frames(2);
            run.Check("and again", t.IsOn);
            m.Toggle.Value = false;
            yield return Frames(2);
            m.Fired.Clear();
            t.ToggleOn();
            run.Check("a toggle press writes the entry and fires SettingChanged and Changed",
                m.Toggle.Value && m.CountOf("entry Toggle") == 1 && m.CountOf("row Toggle") == 1,
                $"entry {m.Toggle.Value}, SettingChanged {m.CountOf("entry Toggle")}, Changed {m.CountOf("row Toggle")}");

            run.Stage("choices", 30);
            var pick = SliderOf(R(m.PickRow));
            m.Fired.Clear();
            pick.value = 2;
            run.Check("a labels choice writes the option", m.Pick.Value == "High" && m.CountOf("row Pick") == 1, $"entry {m.Pick.Value}");
            m.Pick.Value = "Low";
            yield return Frames(2);
            run.Check("a value set in code shows in the labels choice", Mathf.RoundToInt(pick.value) == 0, $"slider {pick.value}");

            var lng = SliderOf(R(m.LongRow));
            lng.value = 4;
            yield return Frames(2);
            run.Check("a steps choice writes the option and shows its text", m.Long.Value == "e" && StepText(R(m.LongRow)) == "Echo",
                $"entry {m.Long.Value}, shown '{StepText(R(m.LongRow))}'");
            m.Long.Value = "b";
            yield return Frames(2);
            run.Check("a value set in code shows in the steps choice", Mathf.RoundToInt(lng.value) == 1 && StepText(R(m.LongRow)) == "Bravo",
                $"slider {lng.value}, shown '{StepText(R(m.LongRow))}'");

            SliderOf(R(m.ModeRow)).value = 1;
            run.Check("an enum choice writes the value", m.Mode.Value == TestMode.Second_Mode, $"entry {m.Mode.Value}");
            var side = R(m.SideRow).GetComponent<VendOSToggle>();
            side.ToggleOn();
            run.Check("an index choice as a toggle writes the index", m.Side.Value == 1, $"entry {m.Side.Value}");
            m.Side.Value = 0;
            yield return Frames(2);
            run.Check("and shows a value set in code", !side.IsOn);

            run.Stage("sliders", 30);
            var vol = SliderOf(R(m.VolumeRow));
            m.Fired.Clear();
            vol.value = 3;
            yield return Frames(2);
            run.Check("a float slider writes whole steps and shows the format", Mathf.Approximately(m.Volume.Value, 0.75f) && StepText(R(m.VolumeRow)) == "75 %" && m.CountOf("row Volume") == 1,
                $"entry {m.Volume.Value}, shown '{StepText(R(m.VolumeRow))}'");
            m.Volume.Value = 1.25f;
            yield return Frames(2);
            run.Check("a value set in code shows in the slider", Mathf.RoundToInt(vol.value) == 5 && StepText(R(m.VolumeRow)) == "125 %", $"slider {vol.value}");
            var cnt = SliderOf(R(m.CountRow));
            cnt.value = 7;
            yield return Frames(2);
            run.Check("an int slider writes the number", m.Count.Value == 7 && StepText(R(m.CountRow)) == "7", $"entry {m.Count.Value}, shown '{StepText(R(m.CountRow))}'");

            run.Stage("a drag saves once", 30);
            string path = m.Config.ConfigFilePath;
            yield return new WaitForSecondsRealtime(1f);
            var before = File.GetLastWriteTimeUtc(path);
            for (int i = 4; i <= 8; i++) { vol.value = i; yield return null; }
            bool heldBack = !m.Config.SaveOnConfigSet && !File.ReadAllText(path).Contains("Volume = 2");
            int writes = 0;
            var last = File.GetLastWriteTimeUtc(path);
            float end = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < end)
            {
                var w = File.GetLastWriteTimeUtc(path);
                if (w != last) { writes++; last = w; }
                yield return null;
            }
            run.Check("a slider drag follows at once and saves once", Mathf.Approximately(m.Volume.Value, 2f) && heldBack && writes == 1 && m.Config.SaveOnConfigSet &&
                File.ReadAllText(path).Contains("Volume = 2"), $"entry {m.Volume.Value}, held back {heldBack}, writes {writes}, changed {last != before}");

            run.Stage("button and label", 30);
            m.Fired.Clear();
            int pressed = m.Presses;
            R(m.ButtonRow).GetComponent<Button>().onClick.Invoke();
            run.Check("a button runs its action and fires Changed", m.Presses == pressed + 1 && m.CountOf("row Press Me") == 1);
            var label = R(m.LabelRow);
            run.Check("a label reads as text and takes no pointer",
                label.GetComponentInChildren<TMP_Text>(true)?.text == "A note under the rows." &&
                label.GetComponentsInChildren<Selectable>(true).All(s => !s.enabled) && label.GetComponentsInChildren<Graphic>(true).All(g => !g.raycastTarget));

            run.Stage("dimmed rows", 30);
            var dim = R(m.DimmedRow);
            m.Fired.Clear();
            dim.GetComponent<VendOSToggle>().ToggleOn();
            yield return Frames(2);
            run.Check("a dimmed row is dimmed and ignores a press", Dimmed(dim) && !m.Dimmed.Value && m.CountOf("entry Dimmed") == 0 && !dim.GetComponent<VendOSToggle>().IsOn,
                $"dimmed {Dimmed(dim)}, entry {m.Dimmed.Value}");
            m.DimmedRow.Enabled = true;
            run.Check("Enabled true shows it at once", !Dimmed(dim));
            m.DimmedRow.Enabled = false;
            run.Check("Enabled false dims it at once", Dimmed(dim));
            var cond = R(m.ConditionalRow);
            m.Toggle.Value = false;
            yield return Frames(2);
            bool off = Dimmed(cond);
            m.Toggle.Value = true;
            yield return Frames(2);
            run.Check("EnabledWhen is read again when an entry of the page changes", off && !Dimmed(cond), $"dimmed with Toggle off {off}, with Toggle on {Dimmed(cond)}");

            run.Stage("late pages and rows", 30);
            var late = m.Mod.Settings.AddPage("TubeKit Late", new SettingsPageOptions { Order = 2, OnConfiguR = true });
            late.Button("Late Button", () => { });
            var lateRow = m.Page.Label("A row added late.");
            yield return Frames(2);
            var lateTab = Tab(c, late.Key);
            var lateRows = Rows(c, late.Key);
            var pageRows = Rows(c, m.Page.Key);
            run.Check("a page added after the menu was built appears after the other pages",
                lateTab != null && lateRows.Count == 1 && Index(lateTab) > at.Max() && !lateRows[0].activeSelf,
                $"tab {Index(lateTab)}, rows {lateRows.Count}, hidden while another tab shows {(lateRows.Count > 0 && !lateRows[0].activeSelf)}");
            run.Check("a row added after the menu was built appears on its page", pageRows.Count == m.Page.Rows.Count && pageRows.Last().activeSelf &&
                pageRows.Last().GetComponentInChildren<TMP_Text>(true)?.text == lateRow.Label, $"{pageRows.Count} rows, {m.Page.Rows.Count} on the page");

            run.Stage("two mods", 30);
            if (two == null) run.Check("the second test mod is loaded", false);
            else
            {
                var twoRows = Rows(c, two.Page.Key);
                bool keysApart = two.Page.Key != m.Page.Key && new[] { m.Shared.Key, two.Shared.Key }.OrderBy(k => k).SequenceEqual(new[] { SettingsTestMod.SharedKey, SettingsTestMod.SharedKey + "_2" });
                run.Check("two mods' pages with the same title and key stay apart", keysApart && Tab(c, two.Page.Key) != null && Tab(c, m.Shared.Key) != null && Tab(c, two.Shared.Key) != null,
                    $"pages {m.Page.Key} and {two.Page.Key}, shared {m.Shared.Key} and {two.Shared.Key}");
                bool mineBefore = m.Toggle.Value;
                two.Toggle.Value = false;
                yield return Frames(2);
                twoRows[0].GetComponent<VendOSToggle>().ToggleOn();
                run.Check("the second mod's row writes only its own entry", twoRows.Count == 1 && two.Toggle.Value && m.Toggle.Value == mineBefore,
                    $"{twoRows.Count} rows, its entry {two.Toggle.Value}, the first mod's {m.Toggle.Value}");
                two.Toggle.Value = false;
            }

            run.Stage("config upkeep", 30);
            m.Config.Save();
            File.AppendAllText(path, "\n[Old Section]\nGone = 1\n");
            m.Config.Reload();
            int moved = m.Mod.Settings.MoveSection("Old Section", "Moved Section");
            int removed = m.Mod.Settings.RemoveOrphanedEntries();
            string text = File.ReadAllText(path);
            run.Check("MoveSection moves an unbound value and RemoveOrphanedEntries drops an old key",
                moved == 1 && removed >= 1 && !text.Contains("Gone") && !text.Contains("Old Section"), $"moved {moved}, removed {removed}");

            run.Stage("a wrist-only page once the wrist menu is unavailable", 30);
            if (TubeFeatures.WristMenu.IsAvailable)
            {
                // the last stage that needs the wrist: the feature stays unavailable for the rest of this start
                TubeFeatures.WristMenu.SetUnavailable("turned off by the settings suite");
                yield return Frames(3);
                run.Check("a page with OnConfiguR false comes to the open ConfiguR app when the wrist menu goes unavailable",
                    Tab(c, m.WristOnly.Key) != null && m.WristOnly.ShownIn >= 1 && Rows(c, m.WristOnly.Key).Count == 1,
                    $"tab {(Tab(c, m.WristOnly.Key) != null)}, shown in {m.WristOnly.ShownIn}, rows {Rows(c, m.WristOnly.Key).Count}");
                run.Check("and so does TubeKit's own page", c.PortTabs.ContainsKey("tubekit_main"),
                    string.Join(", ", c.PortTabs.OrderBy(kv => Index(kv.Value)).Select(kv => kv.Key)));
            }

            run.Stage("put back", 30);
            foreach (var e in new ConfigEntryBase[] { m.Toggle, m.Pick, m.Long, m.Mode, m.Side, m.Volume, m.Count, m.Dimmed, m.Conditional })
                e.BoxedValue = e.DefaultValue;
            Navigate(c, c.PortHomeTab);
            yield return Frames(2);
            run.Log("tabs at the end: " + string.Join(", ", c.PortTabs.OrderBy(kv => Index(kv.Value)).Select(kv => kv.Key)));
        }
    }
}
