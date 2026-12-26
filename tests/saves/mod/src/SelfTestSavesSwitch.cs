// Suites "saves-switch" and "saves-switch-restart": the switch of mod items in saves on TubeKit's own page on the wrist
// menu's RETUBED tab (SavesPage.cs), pressed through the page's own wrist row, as a player presses it. Run as a pair by
// tests\saves\run_pair.py with --restart-keeps-config, so the second start reads the config file the first wrote.
//   saves-switch           started with the switch off (config_switch\retubed.tubekit.cfg). The page is on the wrist with
//                          the switch off, the description, and no line about a restart, and it is not in the Hub's ConfiguR
//                          app. A press turns the entry on, writes ModItemsInVault = true into TubeKit's config file, and
//                          changes nothing in this session (the vault part stays out, the Hub does not sell), and the line
//                          about the restart shows. The switch's label, the description, and that line each fit their row
//                          (the drawn text within the row's rect, on one line where the row is one line high). A press back
//                          hides it again, and a last press leaves the switch on for the second start
//   saves-switch-restart   the game started again on the file the first start wrote: the vault part is in from the start,
//                          the Hub sells mod items, the page's switch shows on, and the line about the restart is hidden
// The game's classes are named here only to find the Hub's ConfiguR app. This file is left out of a release build.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TubeKit;
using UnityEngine;
using ConfiguRApp = Footlong.VendOS.ConfiguR.ConfiguR;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitSavesTest
{
    internal static class SwitchSuite
    {
        static readonly Assembly KitDll = typeof(TubeMod).Assembly;
        const BindingFlags Any = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;

        static object Static(string type, string member)
        {
            var t = KitDll.GetType("TubeKit.Backend." + type);
            if (t == null) return null;
            var p = t.GetProperty(member, Any);
            if (p != null) return p.GetValue(null);
            return t.GetField(member, Any)?.GetValue(null);
        }

        static bool VaultBooted => Static("SaveSwitch", "VaultBooted") as bool? ?? false;
        static bool Selling => Static("HubBackend", "Selling") as bool? ?? false;
        static BepInEx.Configuration.ConfigEntry<bool> Entry => Static("SaveSwitch", "Entry") as BepInEx.Configuration.ConfigEntry<bool>;
        static SettingsPage Page => Static("SavesPage", "Page") as SettingsPage;
        static string Text(string member) => Static("SavesPage", member) as string;
        /// <summary>the page's key as the settings module made it, the key of its tab in the ConfiguR app</summary>
        static string PageKey => Page != null ? Page.Key : Text("Key");

        static IEnumerator Frames(int n)
        {
            for (int i = 0; i < n; i++) yield return null;
        }

        static ConfiguRApp ConfigureOf(VendOSApp v) => v.AllApps.OfType<ConfiguRApp>().FirstOrDefault();

        static bool Onboarding(Component c)
        {
            for (var t = c.transform; t != null; t = t.parent)
                if (t.name.Contains("Onboarding")) return true;
            return false;
        }

        /// <summary>the Hub's main VendO's ConfiguR app, as the settings suite finds it</summary>
        static VendOSApp HubVendO() =>
            UnityEngine.Object.FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(v => v != null && v.gameObject.scene.IsValid() && v.gameObject.scene.isLoaded && ConfigureOf(v) != null)
                .OrderByDescending(v =>
                {
                    var c = ConfigureOf(v);
                    return (c.PortInitialized ? 16 : 0) + (Onboarding(v) ? 0 : 8)
                           + (v.gameObject.activeInHierarchy ? 2 : 0) + (v.CurrentApp != null ? 1 : 0);
                })
                .FirstOrDefault();

        static string FileText()
        {
            try
            {
                var e = Entry;
                return e != null && File.Exists(e.ConfigFile.ConfigFilePath) ? File.ReadAllText(e.ConfigFile.ConfigFilePath) : null;
            }
            catch (Exception) { return null; }
        }

        static bool FileSays(bool on)
        {
            var t = FileText();
            if (t == null) return false;
            bool inSaves = false;
            foreach (var raw in t.Replace("\r\n", "\n").Split('\n'))
            {
                var line = raw.Trim();
                if (line.StartsWith("[")) { inSaves = line == "[Saves]"; continue; }
                if (inSaves && line.StartsWith("ModItemsInVault", StringComparison.Ordinal))
                    return line.EndsWith("= " + (on ? "true" : "false"), StringComparison.Ordinal);
            }
            return false;
        }

        /// <summary>the Hub's ConfiguR app, its pages built. Null with a failed check when it is not there</summary>
        static IEnumerator Open(SelfTestRun run, Action<ConfiguRApp> done)
        {
            run.Log("TubeKit's page key: " + PageKey);
            VendOSApp vendo = null;
            float until = Time.realtimeSinceStartup + 30f;
            while (vendo == null && Time.realtimeSinceStartup < until)
            {
                vendo = HubVendO();
                if (vendo == null) yield return null;
            }
            var c = vendo != null ? ConfigureOf(vendo) : null;
            if (!run.Check("the Hub has a ConfiguR app", c != null, vendo != null ? vendo.name : "no VendO with a ConfiguR app")) { done(null); yield break; }
            if (!c.PortInitialized)
            {
                for (var up = vendo.transform; up != null; up = up.parent)
                    if (!up.gameObject.activeSelf) up.gameObject.SetActive(true);
                yield return Frames(3);
                until = Time.realtimeSinceStartup + 10f;
                while (vendo.CurrentApp == null && Time.realtimeSinceStartup < until) yield return null;
                if (vendo.CurrentApp == null)
                {
                    try { vendo.NavigateHome(); } catch (Exception e) { run.Log("NavigateHome: " + e.Message); }
                    yield return Frames(2);
                }
                try { vendo.NavigateAppState(c, null); }
                catch (Exception e) { run.Log("opening the ConfiguR app directly: " + e.Message); c.Open(); }
            }
            until = Time.realtimeSinceStartup + 60f;
            while (!c.PortInitialized && Time.realtimeSinceStartup < until) yield return null;
            if (!run.Check("the ConfiguR app built its pages", c.PortInitialized, c.name)) { done(null); yield break; }
            yield return new WaitForSecondsRealtime(1.2f);
            done(c);
        }

        static SettingsRow Row(string member) => Static("SavesPage", member) as SettingsRow;

        /// <summary>a row's object on the live wrist menu's RETUBED page, shown now, or null</summary>
        static GameObject WristRow(SettingsRow row)
        {
            if (row == null) return null;
            // TubeKit's own page names its rows TubeKit_Row, RETUBED's page RETUBED_Row
            foreach (var t in UnityEngine.Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (t == null || (t.name != "TubeKit_Row " + row.Label && t.name != "RETUBED_Row " + row.Label)) continue;
                for (var up = t.parent; up != null; up = up.parent)
                    if (up.name == "TubeKit_ModsPage" || up.name == "RETUBED_WristPage") return t.gameObject;
            }
            return null;
        }

        /// <summary>the text of a row that shows exactly these words</summary>
        static TMPro.TMP_Text TextIn(GameObject row, string words) =>
            row == null ? null : row.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(t => t.text == words);

        /// <summary>
        /// the text fits its area: as drawn (TMP's text bounds, in world units) no taller and no wider than the area's own
        /// rect, and not cut. A label row of the wrist is as wide as its fields
        /// </summary>
        internal static bool Fits(TMPro.TMP_Text t, RectTransform area, out string why)
        {
            why = null;
            if (t == null || area == null) { why = "no text or no area"; return false; }
            t.ForceMeshUpdate();
            var c = new Vector3[4];
            area.GetWorldCorners(c);
            float areaH = Vector3.Distance(c[0], c[1]), areaW = Vector3.Distance(c[1], c[2]);
            var b = t.textBounds;
            var s = t.transform.lossyScale;
            float textH = b.size.y * Mathf.Abs(s.y), textW = b.size.x * Mathf.Abs(s.x);
            int lines = t.textInfo != null ? t.textInfo.lineCount : -1;
            why = $"{lines} line(s), text {textW:F3} x {textH:F3}, area {areaW:F3} x {areaH:F3}, size {t.fontSize:F1}{(t.isTextOverflowing ? ", cut" : "")}";
            return lines >= 1 && textH <= areaH && textW <= areaW && !t.isTextOverflowing;
        }

        /// <summary>a row's words fit: in the row's own rect for a label row, in the label's own rect for the switch</summary>
        static void CheckFits(SelfTestRun run, string what, SettingsRow row, bool labelRow)
        {
            var go = WristRow(row);
            var t = TextIn(go, row?.Label);
            var area = labelRow ? go?.transform as RectTransform : t?.rectTransform;
            run.Check(what + " fits its row", Fits(t, area, out string why), go == null ? "the row is not shown" : t == null ? "no text with its words" : why);
        }

        /// <summary>what the wrist shows now: the switch's value, whether the description and the restart line show</summary>
        static string State(SelfTestRun run, out bool description, out bool restart)
        {
            description = WristRow(Row("DescriptionRow")) != null;
            restart = WristRow(Row("RestartRow")) != null;
            return run.WristSettingShown(Row("SwitchRow"));
        }

        /// <summary>the Hub's ConfiguR app does not show TubeKit's page (it is on the wrist only)</summary>
        static IEnumerator NotInConfiguR(SelfTestRun run)
        {
            ConfiguRApp c = null;
            yield return Open(run, x => c = x);
            if (c == null) yield break;
            run.Check("TubeKit's page is not in the ConfiguR app", !c.PortTabs.ContainsKey(PageKey) && Page.ShownIn == 0,
                      PageKey + " not among " + string.Join(", ", c.PortTabs.Keys.ToArray()) + $", shown in {Page.ShownIn}");
        }

        static string TextOf(GameObject g)
        {
            var t = g != null ? g.GetComponentInChildren<TMPro.TMP_Text>(true) : null;
            return t != null ? t.text : null;
        }

        // ------------------------------------------------------------------------------------------------ first start
        internal static IEnumerator Run(SelfTestRun run)
        {
            run.Stage("the Hub", 900f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();

            run.Stage("the switch is off at start", 30f);
            var entry = Entry;
            if (!run.Check("the switch's entry and TubeKit's page are there", entry != null && Page != null, $"entry {entry != null}, page {Page != null}")) yield break;
            run.Check("this start runs with the switch off: no vault part, the Hub sells no mod item",
                      !entry.Value && !VaultBooted && !Selling && FileSays(false), $"entry {entry.Value}, vault part {VaultBooted}, selling {Selling}, file says off {FileSays(false)}");
            run.Check("the page is on the wrist only", Page.OnWristMenu && !Page.OnConfiguR, $"on the wrist {Page.OnWristMenu}, on ConfiguR {Page.OnConfiguR}");

            run.Stage("not in the Hub's ConfiguR app", 150f);
            yield return NotInConfiguR(run);

            run.Stage("TubeKit's page on the wrist", 90f);
            run.Check("the page has the switch, the description, and the line about the restart",
                      Page.Rows.Count == 3 && Row("SwitchRow") != null && Row("DescriptionRow") != null && Row("RestartRow") != null, $"{Page.Rows.Count} rows");
            yield return run.OpenWristSettings(Page);
            yield return Frames(3);
            string shown = State(run, out bool description, out bool restart);
            run.Check("the switch shows off, the description shows, and no line about the restart", shown == "Off" && description && !restart,
                      $"switch '{shown}', description shown {description}, restart line shown {restart}");
            run.Check("the description's words", TextOf(WristRow(Row("DescriptionRow"))) == Text("Description"), TextOf(WristRow(Row("DescriptionRow"))));
            CheckFits(run, "the switch's label", Row("SwitchRow"), false);
            CheckFits(run, "the description", Row("DescriptionRow"), true);

            // a stage ends the self-test's hold on the wrist menu: the page is opened again in each stage
            run.Stage("turned on through the page", 60f);
            yield return run.OpenWristSettings(Page);
            yield return Frames(3);
            run.Check("the switch takes a press", run.PressWristSetting(Row("SwitchRow")));
            yield return Frames(3);
            // the restart line comes in through ShownWhen: the page lays out again in place and stays open
            shown = State(run, out description, out restart);
            run.Check("the page is still shown right after a press that shows a row, with the new row in place",
                      run.WristTab() == "RETUBED" && shown == "On" && description && restart,
                      $"tab {run.WristTab() ?? "none"}, switch '{shown}', description shown {description}, restart line shown {restart}");
            yield return new WaitForSecondsRealtime(1f);
            run.Check("the press turned the entry on and wrote ModItemsInVault = true into TubeKit's config file",
                      entry.Value && FileSays(true), $"entry {entry.Value}, file says on {FileSays(true)}");
            run.Check("nothing changes in this session: no vault part, the Hub sells no mod item", !VaultBooted && !Selling,
                      $"vault part {VaultBooted}, selling {Selling}");
            shown = State(run, out description, out restart);
            run.Check("the line about the restart shows, with its words", restart && TextOf(WristRow(Row("RestartRow"))) == Text("RestartLine"),
                      $"switch '{shown}', shown {restart}, '{TextOf(WristRow(Row("RestartRow")))}'");
            CheckFits(run, "the line about the restart", Row("RestartRow"), true);
            yield return run.WristMenuPicture("switch_on");

            run.Stage("off again, then on for the next start", 60f);
            yield return run.OpenWristSettings(Page);
            yield return Frames(3);
            run.PressWristSetting(Row("SwitchRow"));
            yield return Frames(3);
            shown = State(run, out description, out restart);
            run.Check("the page is still shown right after a press that hides a row", run.WristTab() == "RETUBED" && shown == "Off" && description && !restart,
                      $"tab {run.WristTab() ?? "none"}, switch '{shown}', description shown {description}, restart line shown {restart}");
            yield return new WaitForSecondsRealtime(1f);
            shown = State(run, out description, out restart);
            run.Check("off again: the entry and the file say off, and the line about the restart is hidden",
                      !entry.Value && FileSays(false) && !restart && shown == "Off", $"entry {entry.Value}, file says off {FileSays(false)}, switch '{shown}', restart line shown {restart}");
            // the menu closed and the page opened again (as a player who comes back to it): the line stays as the switch says
            run.PressWristSetting(Row("SwitchRow"));
            yield return new WaitForSecondsRealtime(1f);
            run.CloseWristMenu();
            yield return Frames(3);
            yield return run.OpenWristSettings(Page);
            yield return Frames(3);
            shown = State(run, out description, out restart);
            run.Check("on for the next start, and the line shows on the page opened again", entry.Value && FileSays(true) && restart && shown == "On",
                      $"entry {entry.Value}, file says on {FileSays(true)}, switch '{shown}', restart line shown {restart}");
            run.CloseWristMenu();
        }

        // ------------------------------------------------------------------------------------------------ second start
        internal static IEnumerator Restart(SelfTestRun run)
        {
            run.Stage("the Hub", 900f);
            yield return run.WaitForHub();
            yield return run.WaitSettled();

            run.Stage("the switch is on from this start", 30f);
            var entry = Entry;
            if (!run.Check("the switch's entry and TubeKit's page are there", entry != null && Page != null, $"entry {entry != null}, page {Page != null}")) yield break;
            run.Check("the file the first start wrote turned it on: the vault part is in, and the Hub sells mod items",
                      entry.Value && FileSays(true) && VaultBooted && Selling, $"entry {entry.Value}, file says on {FileSays(true)}, vault part {VaultBooted}, selling {Selling}");

            run.Stage("TubeKit's page on the wrist", 90f);
            yield return run.OpenWristSettings(Page);
            yield return Frames(3);
            string shown = State(run, out bool description, out bool restart);
            run.Check("the switch shows on, and no line about the restart", shown == "On" && description && !restart,
                      $"switch '{shown}', description shown {description}, restart line shown {restart}");
            run.CloseWristMenu();
        }
    }
}
