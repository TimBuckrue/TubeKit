// The Vendo test mod's buttons on the VendO's main page, and the self-test suite "buttons" that proves them.
//
//   Hub     every button of the Hub shows after the game's buttons in its Order, none of the sandbox-only (a default
//           button among them), Facility-only, or bad ones, and the onboarding VendO has none, Sandbox Only off included. The picture and the written name, the colors. A code press
//           (FromSelfTest, the Hub place), a settings press on the ConfiguR app's first open, a code press that throws
//           and one after it, AvailableWhen off and on again, a button added while the VendO is up (on the page's last
//           row, so the page scrolls to it). Nothing in a CHIP or the VendO's save. Pictures of the page, top and bottom.
//   level   the game's Indoor Range: the sandbox-only and default buttons show, so do those with Sandbox Only off, the
//           Hub-only one does not. A folder press and an item
//           press in the item spawner, a settings press. A picture of the page.
//   back    the new Hub VendO has the buttons again, not the default one, and the Hub-only one works.
//   off     TubeMod.Disable takes every button off the page.
//
// Start it with: RETUBED.exe --play --desktop -- -tubekit-selftest tubekit.test.vendo:buttons
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using TMPro;
using TubeKit;
using UnityEngine;
using UnityEngine.UI;
using GameApp = Footlong.VendOS.App;
using Launcher = Footlong.VendOS.Home.AppLauncher;
using VendOSApp = Footlong.VendOS.VendOS;

namespace TubeKitVendoTest
{
    public partial class VendoTestMod
    {
        internal SettingsPage ButtonPage;
        internal VendoButton RunButton, PictureButton, SettingsButton, FolderButton, ItemButton, HubButton, RangeButton, ThrowButton,
                             ToggleButton, FacilityButton, FirstButton, BadButton, LateButton, DefaultButton;
        internal static int RunPresses, ThrowPresses;
        internal static bool ToggleShown = true;
        internal static VendoButtonPress LastRun;
        internal static VendoButtonPlaces RangePlace;
        ConfigEntry<bool> buttonSetting;

        static readonly Color RunColor = new Color(0.55f, 0.2f, 0.6f, 1f);

        void AddButtons()
        {
            buttonSetting = Config.Bind("Buttons", "Test", true, "A setting the buttons suite opens from the VendO's main page.");
            ButtonPage = Mod.Settings.AddPage("Buttons Test");
            ButtonPage.Toggle(buttonSetting, "Buttons Test");
            RunButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestRun", Name = "TK RUN", Color = RunColor, SandboxOnly = false,
                Press = VendoButtonAction.Run(p => { RunPresses++; LastRun = p; }),
            });
            PictureButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestPicture", Name = "TK PICTURE", Order = 1, SandboxOnly = false, PictureFile = Mod.Paths.InPlugin("test_button_4x1.png"),
                Press = VendoButtonAction.Run(_ => { }),
            });
            SettingsButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestSettings", Name = "TK SETTINGS", Order = 2, SandboxOnly = false, Press = VendoButtonAction.OpenSettings(ButtonPage),
            });
            FolderButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestFolder", Name = "TK FOLDER", Order = 3, SandboxOnly = false, Press = VendoButtonAction.OpenFolder(VendoFolderRef.Own("TubeKitTest")),
            });
            ItemButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestItem", Name = "TK ITEM", Order = 4, SandboxOnly = false, Press = VendoButtonAction.OpenItem(Crate),
            });
            HubButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestHub", Name = "TK HUB", Order = 5, ShowIn = VendoButtonPlaces.Hub, Press = VendoButtonAction.Run(_ => { }),
            });
            RangeButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestRange", Name = "TK RANGE", Order = 6, ShowIn = VendoButtonPlaces.Sandbox, Press = VendoButtonAction.Run(_ => { }),
            });
            ThrowButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestThrow", Name = "TK THROW", Order = 7, SandboxOnly = false,
                Press = VendoButtonAction.Run(_ => { ThrowPresses++; throw new InvalidOperationException("the test button throws on purpose"); }),
            });
            ToggleButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestToggle", Name = "TK TOGGLE", Order = 8, SandboxOnly = false, AvailableWhen = () => ToggleShown, Press = VendoButtonAction.Run(_ => { }),
            });
            FacilityButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestFacility", Name = "TK FACILITY", Order = 9, ShowIn = VendoButtonPlaces.Facility, Press = VendoButtonAction.Run(_ => { }),
            });
            FirstButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestFirst", Name = "TK FIRST", Order = -1, SandboxOnly = false, Press = VendoButtonAction.Run(_ => { }),
            });
            // a button with nothing said about its places: Sandbox Only, on by default
            DefaultButton = Mod.Vendo.AddButton(new VendoButtonDefinition
            {
                Id = "TestDefault", Name = "TK DEFAULT", Order = 10, Press = VendoButtonAction.Run(_ => { }),
            });
            RangeButton.Pressed += p => RangePlace = p.Place;
            BadButton = Mod.Vendo.AddButton(new VendoButtonDefinition { Id = "bad id", Name = "TK BAD", Press = VendoButtonAction.Run(_ => { }) });
            Mod.SelfTest.Suite("buttons", ButtonsSuite, new SelfTestOptions { TimeLimitSeconds = 1500f });
        }

        // ------------------------------------------------------------------------------------------------ helpers

        static readonly MethodInfo launcherFor = typeof(TubeMod).Assembly.GetType("TubeKit.Backend.VendoHome")
            ?.GetMethod("LauncherFor", BindingFlags.NonPublic | BindingFlags.Static);

        static Launcher LauncherOf(VendoButton b, VendOSApp v) => launcherFor?.Invoke(null, new object[] { b, v }) as Launcher;

        /// <summary>the scene's VendO that shows the mod's buttons, or null</summary>
        VendOSApp MainVendo()
        {
            foreach (var v in FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (v != null && v.gameObject.scene.isLoaded && LauncherOf(RunButton, v) != null) return v;
            return null;
        }

        static string AppNameOf(Launcher l)
        {
            var app = typeof(Launcher).GetField("_app", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(l) as GameApp;
            return app != null ? app.AppName : null;
        }

        /// <summary>the app names of the main page's buttons, in the page's order, the hidden ones left out</summary>
        static List<string> PageOrder(VendOSApp v, out int gameButtons, out int firstMod, out int lastGame)
        {
            var names = new List<string>();
            gameButtons = 0;
            firstMod = int.MaxValue;
            lastGame = -1;
            var any = FindObjectsByType<Launcher>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform grid = null;
            foreach (var l in any) if (l != null && l.transform.IsChildOf(v.transform)) { grid = l.transform.parent; break; }
            if (grid == null) return names;
            for (int i = 0; i < grid.childCount; i++)
            {
                var l = grid.GetChild(i).GetComponent<Launcher>();
                if (l == null || !l.gameObject.activeSelf) continue;
                string n = AppNameOf(l) ?? "?";
                if (n.StartsWith("tubekit:")) firstMod = Math.Min(firstMod, names.Count);
                else { gameButtons++; lastGame = names.Count; }
                names.Add(n);
            }
            return names;
        }

        string Tk(string id) => "tubekit:" + Guid + ":" + id;

        IEnumerator PageScrolled(VendOSApp v, float to)
        {
            var sr = LauncherOf(RunButton, v)?.GetComponentInParent<ScrollRect>();
            if (sr != null)
            {
                sr.StopMovement();
                sr.verticalNormalizedPosition = to;
            }
            yield return null;
            yield return null;
        }

        IEnumerator PageScreens(SelfTestRun run, VendOSApp v, string name)
        {
            var rt = v.GetComponent<RectTransform>();
            if (rt == null) yield break;
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var center = (corners[0] + corners[2]) * 0.5f;
            float size = Mathf.Max(Vector3.Distance(corners[0], corners[1]), Vector3.Distance(corners[1], corners[2]) * 9f / 16f, 0.2f);
            float d = size * 0.65f / Mathf.Tan(25f * Mathf.Deg2Rad);
            yield return run.Picture(name, center - rt.forward * d, center, 50f);
        }

        // ------------------------------------------------------------------------------------------------ the suite

        IEnumerator ButtonsSuite(SelfTestRun run)
        {
            // ---------------------------------------------------------------------------------------------- the Hub
            run.Stage("the buttons in the Hub", 660f);
            yield return run.WaitForHub();
            run.Check("TubeKit's Vendo module is available", TubeFeatures.Vendo.IsAvailable, TubeFeatures.Vendo.ToString());
            run.Check("a button with a bad ID is unavailable and says why", BadButton.Status.State == FeatureState.Unavailable && BadButton.Status.Reason.Contains("letters, digits, and underscores"),
                      BadButton.Status.ToString());
            run.Check("a button is Sandbox Only by default: sandbox levels alone", DefaultButton.Definition.SandboxOnly && DefaultButton.Definition.ShowIn == VendoButtonPlaces.Sandbox,
                      DefaultButton.Definition.ShowIn.ToString());
            run.Check("Sandbox Only off is every place", !RunButton.Definition.SandboxOnly && RunButton.Definition.ShowIn == VendoButtonPlaces.Everywhere,
                      RunButton.Definition.ShowIn.ToString());

            yield return run.PressVendoButton(RunButton);
            run.Check("the code ran once, from the self-test, in the Hub's VendO", RunPresses == 1 && RunButton.Presses == 1 && LastRun != null && LastRun.FromSelfTest
                      && LastRun.Place == VendoButtonPlaces.Hub && LastRun.Vendo != null, $"{RunPresses} press(es), place {LastRun?.Place}");
            run.Check("the VendO stays on its main page after a code press", run.VendoCurrentApp() == "VendOS", run.VendoCurrentApp() ?? "none");
            var v = MainVendo();
            run.Check("the main VendO has the buttons", v != null);
            if (v == null) yield break;

            foreach (var b in new[] { FirstButton, RunButton, PictureButton, SettingsButton, FolderButton, ItemButton, HubButton, ThrowButton, ToggleButton })
                run.Check($"{b.Definition.Name} shows in the Hub", run.VendoButtonShown(b) && b.Status.IsAvailable && b.ShownIn == 1, $"{b.Status}, shown in {b.ShownIn}");
            foreach (var b in new[] { RangeButton, DefaultButton, FacilityButton, BadButton })
                run.Check($"{b.Definition.Name} does not show in the Hub", !run.VendoButtonShown(b) && b.ShownIn == 0, b.Status.ToString());
            int onboarding = 0;
            foreach (var x in FindObjectsByType<VendOSApp>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (x != null && x != v && LauncherOf(RunButton, x) != null) onboarding++;
            run.Check("no other VendO of the Hub (the onboarding one) has the buttons, Sandbox Only off included", onboarding == 0, onboarding + " other(s)");

            var order = PageOrder(v, out int games, out int firstMod, out int lastGame);
            var want = new List<string> { Tk("TestFirst"), Tk("TestRun"), Tk("TestPicture"), Tk("TestSettings"), Tk("TestFolder"), Tk("TestItem"), Tk("TestHub"), Tk("TestThrow"), Tk("TestToggle") };
            var mods = order.FindAll(n => n.StartsWith("tubekit:"));
            run.Check("the mods' buttons come after the game's, in their Order", games >= 5 && firstMod > lastGame && string.Join(",", mods) == string.Join(",", want),
                      $"{games} game buttons, then {string.Join(", ", mods)}");

            var pic = LauncherOf(PictureButton, v);
            var tex = pic != null && pic.AppLogo != null && pic.AppLogo.sprite != null ? pic.AppLogo.sprite.texture : null;
            run.Check("the picture button shows its picture", tex != null && pic.AppLogo.enabled && tex.width == 1024 && tex.height == 256,
                      tex != null ? $"{tex.width} x {tex.height}" : "no picture");
            var plain = LauncherOf(RunButton, v);
            var text = plain != null ? plain.GetComponentInChildren<TMP_Text>(true) : null;
            run.Check("a button without a picture shows its name", text != null && text.text == "TK RUN" && !plain.AppLogo.enabled, text != null ? text.text : "no text");
            run.Check("a button has its color", plain != null && plain.Background != null && Approximately(plain.Background.color, RunColor),
                      plain != null && plain.Background != null ? plain.Background.color.ToString() : "no background");

            yield return run.PressVendoButton(SettingsButton);
            run.Check("the ConfiguR app shows the page after the press", run.VendoCurrentApp() == "ConfiguR", run.VendoCurrentApp() ?? "none");
            // the page asks for the wrist only (the default), but a VendO button opens it, so it is in ConfiguR
            run.Check("a page a VendO button opens is in ConfiguR, whatever its OnConfiguR says",
                      !ButtonPage.OnConfiguR && ButtonPage.ShownIn >= 1 && run.SettingsTabText(ButtonPage) == ButtonPage.Title,
                      $"OnConfiguR {ButtonPage.OnConfiguR}, shown in {ButtonPage.ShownIn}, tab '{run.SettingsTabText(ButtonPage)}'");

            // a press whose code throws: one error line, the VendO stays, and the next press works
            var thrower = LauncherOf(ThrowButton, v);
            v.NavigateHome();
            yield return null;
            int was = ThrowButton.Presses;
            try { thrower.GetComponent<Button>().onClick.Invoke(); }
            catch (Exception e) { run.Log("the throwing press reached the game: " + e.Message); }
            yield return null;
            run.Check("a press whose code throws is caught", ThrowButton.Presses == was + 1 && ThrowPresses == 1 && run.VendoCurrentApp() == "VendOS",
                      $"{ThrowButton.Presses - was} press(es), the VendO shows {run.VendoCurrentApp()}");
            yield return run.PressVendoButton(RunButton);
            run.Check("the next press works", RunPresses == 2);

            ToggleShown = false;
            Mod.Vendo.Refresh();
            yield return run.WaitGame(0.2f, 2f);
            run.Check("AvailableWhen false hides the button", !run.VendoButtonShown(ToggleButton) && ToggleButton.Status.State == FeatureState.Off && ToggleButton.ShownIn == 0,
                      ToggleButton.Status.ToString());
            ToggleShown = true;
            Mod.Vendo.Refresh();
            yield return run.WaitGame(0.2f, 2f);
            run.Check("AvailableWhen true shows it again", run.VendoButtonShown(ToggleButton) && ToggleButton.Status.IsAvailable, ToggleButton.Status.ToString());

            int late = 0;
            LateButton = Mod.Vendo.AddButton(new VendoButtonDefinition { Id = "TestLate", Name = "TK LATE", Order = 100, SandboxOnly = false, Press = VendoButtonAction.Run(_ => late++) });
            yield return run.WaitGame(0.2f, 2f);
            run.Check("a button added while the VendO is up shows at once, last", run.VendoButtonShown(LateButton) && LateButton.ShownIn == 1
                      && PageOrder(v, out _, out _, out _).FindLast(n => n.StartsWith("tubekit:")) == Tk("TestLate"), LateButton.Status.ToString());
            yield return run.PressVendoButton(LateButton);
            run.Check("the late button works (the page scrolls to it)", late == 1);

            yield return PageScrolled(v, 1f);
            yield return PageScreens(run, v, "buttons_hub_top");
            yield return PageScrolled(v, 0f);
            yield return PageScreens(run, v, "buttons_hub_bottom");
            yield return PageScrolled(v, 1f);
            NothingSaved(run, v);

            // ---------------------------------------------------------------------------------------------- the level
            run.Stage("the buttons in the Indoor Range", 600f);
            yield return run.LoadLevel(IndoorRange);
            yield return run.PressVendoButton(RangeButton);
            v = MainVendo();
            run.Check("the range's VendO has the sandbox button, not the Hub one", v != null && run.VendoButtonShown(RangeButton) && !run.VendoButtonShown(HubButton)
                      && !run.VendoButtonShown(FacilityButton) && RangeButton.ShownIn == 1 && HubButton.ShownIn == 0);
            run.Check("the press says it came from a sandbox VendO", RangeButton.Presses == 1 && RangePlace == VendoButtonPlaces.Sandbox, RangePlace.ToString());
            run.Check("a default button (Sandbox Only) shows in the range", run.VendoButtonShown(DefaultButton) && DefaultButton.ShownIn == 1,
                      $"{DefaultButton.Status}, shown in {DefaultButton.ShownIn}");
            run.Check("a button with Sandbox Only off shows in the range too", run.VendoButtonShown(RunButton) && RunButton.ShownIn == 1,
                      $"{RunButton.Status}, shown in {RunButton.ShownIn}");
            yield return run.PressVendoButton(FolderButton);
            run.Check("the item spawner shows the folder", run.VendoCurrentApp() == "Spawnr", run.VendoCurrentApp() ?? "none");
            yield return run.PressVendoButton(ItemButton);
            yield return run.PressVendoButton(SettingsButton);
            yield return run.PressVendoButton(FolderButton);
            if (v != null)
            {
                v.NavigateHome();
                yield return PageScrolled(v, 1f);
                yield return PageScreens(run, v, "buttons_range");
            }

            // ---------------------------------------------------------------------------------------------- back
            run.Stage("back in the Hub", 300f);
            yield return run.ReturnToHub();
            yield return run.PressVendoButton(HubButton);
            run.Check("the new Hub VendO has the buttons again", run.VendoButtonShown(RunButton) && run.VendoButtonShown(HubButton) && !run.VendoButtonShown(RangeButton));
            run.Check("the new Hub VendO has no default button (Sandbox Only)", !run.VendoButtonShown(DefaultButton) && DefaultButton.ShownIn == 0, DefaultButton.Status.ToString());

            // ---------------------------------------------------------------------------------------------- off
            run.Stage("the mod turned off", 60f);
            Mod.Disable("the buttons suite turns the mod off");
            yield return run.WaitGame(0.3f, 3f);
            run.Check("Disable takes the buttons off the page", !run.VendoButtonShown(RunButton) && RunButton.Status.State == FeatureState.Off && RunButton.ShownIn == 0,
                      RunButton.Status.ToString());
        }

        static bool Approximately(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) < 0.01f && Mathf.Abs(a.g - b.g) < 0.01f && Mathf.Abs(a.b - b.b) < 0.01f && Mathf.Abs(a.a - b.a) < 0.01f;

        /// <summary>no CHIP and no VendO save holds the name of a TubeKit button</summary>
        static void NothingSaved(SelfTestRun run, VendOSApp v)
        {
            int chips = 0;
            foreach (var chip in FindObjectsByType<Footlong.CHIP>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (chip != null && chip.StoredApps != null && chip.StoredApps.Exists(n => n != null && n.StartsWith("tubekit:"))) chips++;
            string save = "";
            try { save = Newtonsoft.Json.JsonConvert.SerializeObject(v.SaveData); }
            catch (Exception e) { save = "not readable: " + e.Message; }
            run.Check("no CHIP and no VendO save holds a button", chips == 0 && !save.Contains("tubekit") && !save.StartsWith("not readable"),
                      $"{chips} CHIP(s); the save is {save.Length} characters");
        }
    }
}
