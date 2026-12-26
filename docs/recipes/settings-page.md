# A settings page with a toggle, a choice, and a slider

A page on the wrist menu's RETUBED tab. Each row is bound to an entry of the mod's BepInEx config, so the Mods page's
Settings editor shows the same values. The player's change is written to the entry at once and saved.

## The code

`src\LampSettings.cs`:

```csharp
// compile: file
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

public enum LampColor { Warm, Neutral, Cold }

[BepInPlugin("yourname.lampsettings", "Lamp Settings", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "1.0.0")]
public class LampSettings : BaseUnityPlugin
{
    ConfigEntry<bool> lampOn;
    ConfigEntry<LampColor> color;
    ConfigEntry<string> beam;
    ConfigEntry<float> brightness;
    ConfigEntry<int> range;

    void Awake()
    {
        var mod = TubeMod.Register(this);

        // The values live in BepInEx\config\yourname.lampsettings.cfg.
        lampOn = Config.Bind("Lamp", "On", true, "Turns the lamp on.");
        color = Config.Bind("Lamp", "Color", LampColor.Warm, "The lamp's color.");
        beam = Config.Bind("Lamp", "Beam", "Wide",
            new ConfigDescription("The beam's shape.", new AcceptableValueList<string>("Narrow", "Wide", "Flood")));
        brightness = Config.Bind("Lamp", "Brightness", 1f,
            new ConfigDescription("How bright the lamp is.", new AcceptableValueRange<float>(0f, 2f)));
        range = Config.Bind("Lamp", "Range", 40,
            new ConfigDescription("How far the lamp reaches, in meters.", new AcceptableValueRange<int>(10, 100)));

        var page = mod.Settings.AddPage("Lamp");
        page.Toggle(lampOn, "Lamp");
        page.Choice(color, "Color");                                     // an enum: one label per value
        page.Choice(beam, "Beam");                                       // strings from AcceptableValueList
        var bright = page.Slider(brightness, "Brightness",
            new SliderOptions { Step = 0.1f, Format = v => (v * 100).ToString("0") + "%" });
        var reach = page.Slider(range, "Range", new SliderOptions { Step = 5, Format = v => v.ToString("0") + " m" });
        page.Button("Reset the lamp", () =>
        {
            brightness.Value = (float)brightness.DefaultValue;
            range.Value = (int)range.DefaultValue;
        });
        page.Label("Changes apply at once.");

        // Dimmed while the lamp is off. Read again on every refresh.
        bright.EnabledWhen = () => lampOn.Value;
        reach.EnabledWhen = () => lampOn.Value;

        // The live change. BepInEx raises it after the entry has the new value, from a row or from anywhere else.
        brightness.SettingChanged += (sender, args) => mod.Log.Debug("Brightness is now " + brightness.Value);

        if (!page.Status.IsAvailable)
            mod.Log.Info("The Lamp page is not shown: " + page.Status.Reason + " The settings are on the Mods page.");
    }
}
```

## What you see

Turn the inside of the wrist toward your face and press the wrist menu's **RETUBED** tab, then **Lamp**. It has a
switch, two choice rows, two sliders with their read-outs, a button, and a line of text. The sliders dim while **Lamp** is off. A change
on the Mods page shows in the row the next time the page is open, and a change in the game shows on the Mods page
after the game is closed.

## Notes

- **Rows.** `Toggle` takes a `bool` entry. `Choice` takes an enum, a `string` (options from the call or the entry's
  `AcceptableValueList`), or an `int` index with the names to show. `Slider` takes a `float` or an `int`, with its range
  from `SliderOptions`, else the entry's `AcceptableValueRange`.
- **Choice styles.** Up to four options show as labels, more as a stepped slider. `ChoiceStyle.Toggle` shows two
  options as a switch.
- **Saving.** A slider saves the file 0.5 seconds after the last change of a drag, not on every step.
- **Order.** On TubeKit's own wrist tab and in ConfiguR, pages go by `SettingsPageOptions.Order`, then in the order
  they were added, after RETUBED's tabs. On RETUBED 0.3.1 and newer, which draw their own wrist page, pages go in the
  order of their titles.
- **Key.** A page's key defaults to one made from the GUID and the title. Pass `SettingsPageOptions.Key` to keep it when
  you rename the page.
- **The wrist menu.** The page is on the wrist menu's RETUBED tab only, so the player changes it mid-run without a VendO
  and ConfiguR stays short. `SettingsPageOptions.OnConfiguR = true` makes it a ConfiguR tab too, for a page that
  belongs at a VendO. `SettingsPageOptions.OnWristMenu = false` keeps it off the wrist, in ConfiguR only. See
  [wrist-menu.md](wrist-menu.md).
- **Runs.** Rows work in Facility runs too. `row.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox` dims a row
  there, on the VendO and on the wrist, where it says "Not during a run". `row.ShownWhen` hides a row while it returns
  false.
- **Config upkeep.** `mod.Settings.MoveSection`, `RemoveOrphanedEntries`, `AdoptConfigFile`, and `RawValue` carry
  settings over when a mod renames its sections or its GUID.

See [reference/settings.md](../reference/settings.md).
