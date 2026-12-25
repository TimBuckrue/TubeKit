# Settings and buttons on the wrist menu

Every mod's settings pages are on the wrist menu's RETUBED tab with no work of its own, so the player changes them mid-run
without finding a VendO. This recipe keeps its main page on the wrist only, locks one setting during Facility runs,
keeps one page off the wrist, and adds two buttons of the mod's own to the tab.

## The code

`src\Drills.cs`:

```csharp
// compile: file
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

[BepInPlugin("yourname.drills", "Drills", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class Drills : BaseUnityPlugin
{
    void Awake()
    {
        var mod = TubeMod.Register(this);
        var timer = Config.Bind("Drills", "Timer", true, "Shows a shot timer.");
        var par = Config.Bind("Drills", "Par", 3f, new ConfigDescription("The par time, in seconds.", new AcceptableValueRange<float>(1f, 10f)));
        var ammo = Config.Bind("Drills", "Free Ammo", false, "Refills the magazine after each drill.");

        // The page is on the wrist menu's RETUBED tab only, so the VendO's ConfiguR app stays short.
        var page = mod.Settings.AddPage("Drills", new SettingsPageOptions { OnConfiguR = false });
        page.Toggle(timer, "Shot Timer");
        page.Slider(par, "Par", new SliderOptions { Step = 0.5f, Format = v => v.ToString("0.0") + " s" });
        // Locked during Facility runs: dimmed there, with "Not during a run" on the wrist.
        var free = page.Toggle(ammo, "Free Ammo");
        free.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;

        // A page that makes no sense away from a VendO stays off the wrist.
        var setup = mod.Settings.AddPage("Drill Setup", new SettingsPageOptions { OnWristMenu = false });
        setup.Button("Reset the records", () => mod.Log.Info("Records reset."));

        // A button that runs the mod's code. Sandbox Only is on by default, so it shows in sandbox levels only.
        mod.WristMenu.AddButton(new WristButtonDefinition
        {
            Id = "Start",
            Name = "Start Drill",
            Press = WristButtonAction.Run(press => mod.Log.Info("A drill starts in the " + press.Place + ".")),
        });

        // A button that opens the page on the wrist. Sandbox Only off: it shows everywhere.
        mod.WristMenu.AddButton(new WristButtonDefinition
        {
            Id = "Settings",
            Name = "Drill Settings",
            Order = 1,
            SandboxOnly = false,
            Press = WristButtonAction.OpenSettings(page),
        });
    }
}
```

## What you see

Turn the inside of the wrist toward your face. The wrist menu has a **RETUBED** tab beside the game's tabs. Its list shows
the mods' buttons, then every mod's settings pages, five a screen with **Previous** and **Next**. In a sandbox level
the list starts with **Start Drill** and **Drill Settings**, then **Drills**, and ends with **TubeKit**, TubeKit's own
page. A press of **Drills** shows its rows with
the wrist's own fields, and **Back** returns to the list. In a Facility run, **Free Ammo** is dimmed and says **Not
during a run**. **Drills** is not in the VendO's ConfiguR app, and **Drill Setup** is on the VendO only.

## Notes

- **No work needed.** Every settings page shows on the wrist unless `SettingsPageOptions.OnWristMenu` is false. A
  change there is written to the entry, saved, and raises `SettingChanged` and the row's `Changed`, as on the VendO, so
  both show the same value.
- **Off ConfiguR.** `SettingsPageOptions.OnConfiguR = false` keeps a page on the wrist only. It still shows in ConfiguR
  while the wrist cannot show it: when `OnWristMenu` is false too, or `TubeFeatures.WristMenu` is unavailable. So no
  player loses the page.
- **Pin the menu to drag.** The wrist menu closes when the wrist turns away. Press the menu hand's Primary button to
  pin it in place, then drag a slider. A toggle or a choice is a short slider of its options.
- **Runs.** Settings show in Facility runs too, since the ConfiguR app on any Facility VendO already allows them.
  `AllowedIn` locks a row where it does not belong, on the wrist and on the VendO. The value stays as it is.
- **Sandbox Only.** A wrist button's `SandboxOnly` is true by default, as on the VendO, since a button can spawn or
  change things. `ShowIn` names the places one by one, such as `WristButtonPlaces.Hub` alone.
- **Failures.** A row or a page that cannot be built, a format or an `EnabledWhen` that throws, and a press that throws
  are one line in the mod's log each. The rest of the menu and the other mods' rows keep working.
- **Other mods.** TubeKit adds one tab, whatever the number of mods, and never touches the game's tabs, its Game page, or another mod's
  tab: the RETUBED tab sits beside the game's row, outside it, so the game's tabs keep their size.
- **A crowded row.** A mod that puts its own tab in the game's tab row makes every tab narrower. While that tab is
  there, TubeKit fits each label of the row on one line, smaller if needed and cut short past 60 percent of its size,
  and puts the game's labels back as they were once the tab is gone. The PC's owner can turn this off with
  `[WristMenu] FitCrowdedTabs = false` in `BepInEx\config\retubed.tubekit.cfg`.
- **The Unity profile** has no wrist buttons yet: a mod made in Unity has no code for a button to run. Its settings
  pages show on the wrist as any other.
- **A self-test** opens the page on the wrist as the player does and works its rows:

```csharp
// compile: page
var entry = Config.Bind("Test", "Flag", false, "A toggle.");
var page = mod.Settings.AddPage("Wrist Check");
var row = page.Toggle(entry, "Flag");
mod.SelfTest.Suite("wrist", run => Wrist(run, page, row, entry));

static IEnumerator Wrist(SelfTestRun run, SettingsPage page, SettingsRow row, ConfigEntry<bool> entry)
{
    yield return run.WaitForHub();
    yield return run.OpenWristSettings(page);
    run.Check("the wrist shows Off", run.WristSettingShown(row) == "Off");
    run.Check("a change on the wrist writes the entry", run.SetWristSetting(row, "On") && entry.Value);
}
```

See [reference/wristmenu.md](../reference/wristmenu.md), [settings-page.md](settings-page.md), and
[self-test.md](self-test.md).
