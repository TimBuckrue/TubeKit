// Suite "wrist-world": the same suite on either RETUBED. It says which wrist page it found and checks that world's
// rules, then works every row kind and button through the tab that is there, with the same calls a mod's own suite
// uses (run.OpenWristSettings, SetWristSetting, PressWristSetting, PressWristButton).
//   TubeKit's own tab (RETUBED 0.3.0): one tab, TubeKit's (TubeKit_ModsTab), and no tab of RETUBED's
//   RETUBED's page (a RETUBED with the wrist handshake): one tab, RETUBED's (RETUBED_WristTab), no TubeKit_ModsTab,
//                         RETUBED's own sections first, then TubeKit's buttons in their order (TK Run, TK Throw, and
//                         TK Page, Orders 0, 1, and 2, whose titles sort otherwise), then the pages by title, TubeKit's
//                         own page among them
// Then, in both: each row kind sets its entry, a value changed in code shows, a row that hides takes no room and comes
// back, a row dimmed by EnabledWhen shows no reason, a row locked in Facility runs shows "Not during a run" and takes
// no change there, a button runs its code, a button opens a settings page, a sandbox-only button is not listed in the Hub, and a mod turned off loses
// its entries. This is a test mod: it reads the wrist menu's objects by name to count tabs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Footlong;
using TubeKit;
using UnityEngine;

namespace TubeKitWristTest
{
    internal static class WorldSuite
    {
        const string OwnTab = "TubeKit_ModsTab", RetubedTab = "RETUBED_WristTab";

        static int TabsNamed(WristMenuStateHandler h, string name) =>
            Wrist.Tabs(h).Count(b => b != null && b.name == name && b.gameObject.activeInHierarchy);

        internal static IEnumerator Run(SelfTestRun run, WristTestMod m)
        {
            var two = WristTestModTwo.I;
            run.Stage("wait for the Hub", 900);
            yield return run.WaitForHub();
            yield return run.WaitSettled();

            bool host = run.WristDrawnByRetubed;
            run.Stage(host ? "RETUBED's wrist page, TubeKit its client" : "TubeKit's own tab", 120);
            run.Log("the world: " + (host ? "RETUBED draws the wrist page, TubeKit's pages and buttons are on it" : "TubeKit draws the RETUBED tab itself"));
            run.Check("the WristMenu feature is available", TubeFeatures.WristMenu.IsAvailable, TubeFeatures.WristMenu.ToString());
            yield return run.OpenWristMenu();
            yield return Wrist.Slide();
            run.Log("measured:\n" + run.WristMenuReport());
            var h = Wrist.Live();
            if (!run.Check("the scene has a live wrist menu", h != null)) yield break;
            int own = TabsNamed(h, OwnTab), retubed = TabsNamed(h, RetubedTab);
            int named = Wrist.Tabs(h).Count(b => b != null && b.gameObject.activeInHierarchy && string.Equals(Wrist.Label(b), "RETUBED", StringComparison.OrdinalIgnoreCase));
            if (host)
                run.Check("one tab, RETUBED's, and none of TubeKit's", retubed == 1 && own == 0 && named == 1, $"RETUBED's {retubed}, TubeKit's {own}, tabs reading RETUBED {named}");
            else
                run.Check("one tab, TubeKit's, and none of RETUBED's", own == 1 && retubed == 0 && named == 1, $"TubeKit's {own}, RETUBED's {retubed}, tabs reading RETUBED {named}");
            run.Check("a press of the RETUBED tab shows it", run.PressWristTab("RETUBED") && run.WristTab() == "RETUBED", run.WristTab() ?? "no tab");
            yield return Wrist.Slide();

            run.Stage("the list's order", 60);
            yield return run.OpenWristMenu();
            var all = new List<string>();
            yield return Wrist.AllEntries(run, all);
            run.Log("the list: " + string.Join(", ", all));
            var buttons = new[] { "TK Run", "TK Throw", "TK Page" };
            int firstButton = all.IndexOf(buttons[0]);
            var at = buttons.Select(b => all.IndexOf(b)).ToList();
            run.Check("the buttons shown here are listed in their order, one after another",
                      at.All(i => i >= 0) && at[1] == at[0] + 1 && at[2] == at[1] + 1 && !all.Contains("TK Sandbox"), string.Join(", ", at));
            var ours = new List<string> { WristTestMod.MainTitle, WristTestMod.WorldTitle, WristTestModTwo.Title, "TubeKit" };
            ours.AddRange(Enumerable.Range(2, 5).Select(i => "Wrist Page " + i));
            var pageAt = ours.Select(t => all.IndexOf(t)).ToList();
            run.Check("every page is listed after the buttons", pageAt.All(i => i > at[2]), string.Join(", ", pageAt));
            run.Check("a page kept off the wrist is not listed", !all.Contains(WristTestMod.HiddenTitle));
            if (host)
            {
                run.Check("RETUBED's own sections come first, before the buttons", firstButton > 0, $"{firstButton} entries before the buttons");
                var ordered = ours.Where(all.Contains).OrderBy(t => all.IndexOf(t)).ToList();
                var byTitle = ours.Where(all.Contains).OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
                run.Check("the pages are in the order of their titles, TubeKit's own among them", ordered.SequenceEqual(byTitle) && all.Contains("TubeKit"),
                          string.Join(", ", ordered));
            }
            else
            {
                run.Check("the buttons come first", firstButton == 0, $"{firstButton}");
                run.Check("TubeKit's own page is last", all.LastOrDefault() == "TubeKit", all.LastOrDefault() ?? "none");
            }

            run.Stage("every row kind", 90);
            m.PutBack();
            yield return run.OpenWristSettings(m.Main);
            yield return Wrist.Frames(2);
            run.Check("each row shows its value", run.WristSettingShown(m.FlagRow) == "Off" && run.WristSettingShown(m.QualityRow) == "Medium" &&
                run.WristSettingShown(m.VolumeRow) == "100 %" && run.WristSettingShown(m.CountRow) == "5",
                $"{run.WristSettingShown(m.FlagRow)}, {run.WristSettingShown(m.QualityRow)}, {run.WristSettingShown(m.VolumeRow)}, {run.WristSettingShown(m.CountRow)}");
            int changed = m.FlagChanged;
            run.Check("a toggle sets its entry and raises Changed", run.SetWristSetting(m.FlagRow, "On") && m.Flag.Value && m.FlagChanged == changed + 1,
                      $"entry {m.Flag.Value}, Changed {m.FlagChanged - changed}");
            run.Check("a choice sets its entry", run.SetWristSetting(m.QualityRow, "High") && m.Quality.Value == "High", m.Quality.Value);
            run.Check("a slider sets its entry", run.SetWristSetting(m.VolumeRow, "75 %") && Mathf.Approximately(m.Volume.Value, 0.75f), m.Volume.Value.ToString());
            run.Check("a whole-number slider sets its entry", run.SetWristSetting(m.CountRow, "7") && m.Count.Value == 7, m.Count.Value.ToString());
            int presses = m.RowPresses;
            run.Check("a button row runs its code", run.PressWristSetting(m.ButtonRow) && m.RowPresses == presses + 1, $"{m.RowPresses - presses}");
            run.Check("a label shows its text", run.WristSettingShown(m.NoteRow) == WristTestMod.NoteText, run.WristSettingShown(m.NoteRow));
            m.Quality.Value = "Low";
            yield return new WaitForSecondsRealtime(0.6f);
            run.Check("a value changed in code shows", run.WristSettingShown(m.QualityRow) == "Low", run.WristSettingShown(m.QualityRow));

            run.Stage("a row that hides, a dimmed row", 60);
            yield return run.OpenWristSettings(m.World);
            yield return Wrist.Frames(2);
            run.Check("a row whose ShownWhen says no is hidden", run.WristSettingShown(m.ExtraRow) == null);
            run.Check("the toggle that shows it takes a press", run.PressWristSetting(m.ShowExtraRow) && m.ShowExtra.Value);
            yield return new WaitForSecondsRealtime(0.6f);
            run.Check("the row shows, the page still open on the RETUBED tab", run.WristTab() == "RETUBED" && run.WristSettingShown(m.ExtraRow) == WristTestMod.ExtraText,
                      $"tab {run.WristTab() ?? "none"}, row '{run.WristSettingShown(m.ExtraRow)}'");
            run.PressWristSetting(m.ShowExtraRow);
            yield return new WaitForSecondsRealtime(0.6f);
            run.Check("and hides again", !m.ShowExtra.Value && run.WristSettingShown(m.ExtraRow) == null);
            run.Check("a row dimmed by EnabledWhen looks dimmed, shows its value, and takes no change",
                      run.WristSettingDimmed(m.DimRow) && run.WristSettingShown(m.DimRow) == "Off" && !run.SetWristSetting(m.DimRow, "On") && !m.Dim.Value,
                      $"dimmed {run.WristSettingDimmed(m.DimRow)}, shows '{run.WristSettingShown(m.DimRow)}', entry {m.Dim.Value}");

            run.Stage("a row locked in Facility runs", 60);
            run.SetPlaceForTest(SettingsPlaces.Facility);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return run.OpenWristSettings(m.Main);
            yield return Wrist.Frames(2);
            run.Check("in a run the locked row is dimmed and says Not during a run",
                      run.WristSettingDimmed(m.LockRow) && run.WristSettingShown(m.LockRow) == "Not during a run", run.WristSettingShown(m.LockRow) ?? "nothing");
            run.Check("and takes no change", !run.SetWristSetting(m.LockRow, "On") && !m.RunLock.Value);
            run.Check("the other rows still work in a run", run.SetWristSetting(m.FlagRow, "Off") && !m.Flag.Value);
            run.SetPlaceForTest(null);
            yield return new WaitForSecondsRealtime(0.6f);
            yield return run.OpenWristSettings(m.Main);
            yield return Wrist.Frames(2);
            run.Check("outside a run it works again", !run.WristSettingDimmed(m.LockRow) && run.WristSettingShown(m.LockRow) == "Off" &&
                      run.SetWristSetting(m.LockRow, "On") && m.RunLock.Value, run.WristSettingShown(m.LockRow) ?? "nothing");

            run.Stage("buttons", 60);
            int runs = m.RunPresses;
            yield return run.PressWristButton(m.RunButton);
            run.Check("a press runs the button's code once", m.RunPresses == runs + 1 && m.LastRun != null && m.LastRun.FromSelfTest, $"{m.RunPresses - runs}");
            run.Check("a button shown everywhere is shown here, a sandbox-only one is not", m.RunButton.ShownIn >= 1 && m.SandboxButton.ShownIn == 0,
                      $"{m.RunButton.ShownIn}, {m.SandboxButton.ShownIn}");
            yield return run.OpenWristMenu();
            run.PressWristTab("RETUBED");
            yield return Wrist.Slide();
            yield return run.PressWristButton(m.PageButton);
            yield return Wrist.Frames(3);
            run.Check("a button that opens a page opens it on the wrist", WristButtonOutcome(m.PageButton) == null && run.WristSettingShown(m.FlagRow) != null,
                      WristButtonOutcome(m.PageButton) ?? "the page's Flag row is " + (run.WristSettingShown(m.FlagRow) ?? "not shown"));

            run.Stage("a mod turned off", 60);
            if (two == null) { run.Check("the second test mod is loaded", false); yield break; }
            two.Mod.Disable("the wrist-world suite turns it off.");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return run.OpenWristMenu();
            var left = new List<string>();
            yield return Wrist.AllEntries(run, left);
            run.Check("a mod turned off loses its entries", !left.Contains(WristTestModTwo.Title) && two.Page.ShownOnWrist == 0, string.Join(", ", left));
            yield return run.WristMenuPicture("world_list");

            run.Stage("put back", 30);
            m.PutBack();
            run.CloseWristMenu();
        }

        /// <summary>what the button's last press says went wrong, or null when it worked</summary>
        static string WristButtonOutcome(WristButton b)
        {
            const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;
            var p = typeof(WristButton).Assembly.GetType("TubeKit.Backend.WristButtonHub")?.GetMethod("LastPress", Any)?.Invoke(null, new object[] { b });
            return p?.GetType().GetProperty("Outcome", Any)?.GetValue(p) as string;
        }
    }
}
