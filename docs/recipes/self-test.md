# Write a self-test and run it on the desktop

A suite of checks that the game runs without a headset: it starts on the desktop, goes to the Hub, runs your checks,
writes the results, and quits. TubeKit's runner starts it and says pass or fail. Run it after every change and after
every game update.

## The code

The plugin, `src\Crates.cs`. The `#if` keeps the suite out of the release build.

```csharp
// compile: file crates
using System.Collections;
using BepInEx;
using TubeKit;
using UnityEngine;

[BepInPlugin("yourname.crates", "Crates", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public partial class Crates : BaseUnityPlugin
{
    internal TubeMod Mod;
    internal VendoItem Crate;

    void Awake()
    {
        Mod = TubeMod.Register(this);
        Crate = Mod.Vendo.Add(new VendoItemDefinition
        {
            Id = "Crate",
            Name = "Crate",
            Spawn = SpawnCrate,
        });
#if !RELEASE
        AddSelfTests();
#endif
    }

    IEnumerator SpawnCrate(VendoSpawnRequest request)
    {
        var spec = new ItemSpec
        {
            Name = "Crate",
            MassKg = 4f,
            Kinematic = true,   // it stays where it was asked until a hand takes it
            Nodes =
            {
                new ItemNode
                {
                    Name = "Body",
                    Mesh = Mod.Items.PrimitiveMesh(PrimitiveType.Cube),
                    Materials = new[] { Mod.Items.GameMaterial("Crate wood", color: new Color(0.55f, 0.38f, 0.2f)) },
                    Scale = Vector3.one * 0.4f,
                    Colliders = { new ItemCollider { Size = Vector3.one } },
                },
            },
        };
        BuiltItem crate = Mod.Items.Build(spec, request.Position, request.Rotation);
        if (crate == null) request.Fail("the crate could not be built");
        else request.Done(crate.Root);
        yield break;
    }
}
```

The suite, `src\SelfTestCrates.cs`. The release build leaves out every `SelfTest*.cs` file.

```csharp
// compile: file crates
using System.Collections;
using TubeKit;
using UnityEngine;

public partial class Crates
{
    void AddSelfTests()
    {
        Mod.SelfTest.Suite("main", Main, new SelfTestOptions { TimeLimitSeconds = 600 });
    }

    IEnumerator Main(SelfTestRun run)
    {
        run.Stage("checking TubeKit", 30);
        run.Check("the VendO module works", TubeFeatures.Vendo.IsAvailable, TubeFeatures.Vendo.Reason);
        run.Check("the crate is listed", Crate.Status.IsAvailable, Crate.Status.ToString());

        run.Stage("spawning a crate", 60);
        var asked = new Vector3(0f, 1f, 2f);
        GameObject made = null;
        yield return run.Guard("the spawn", run.Spawn(Crate.ContentId, asked, go => made = go));
        run.Check("a crate was made", made != null);
        yield return run.WaitGame(1f);
        float off = made != null ? Vector3.Distance(made.transform.position, asked) : -1f;
        run.Check("the crate is where it was asked", made != null && off < 0.05f, "off by " + off.ToString("0.000") + " m");

        yield return run.Picture("crate", new Vector3(0f, 1.6f, 0f), asked);
        run.Check("the picture is not black", run.LastPictureBrightness > 10f, "brightness " + run.LastPictureBrightness);

        run.Stage("Clear Everything", 30);
        run.ClearEverything();
        yield return run.WaitGame(1f);
        run.Check("Clear Everything took the crate", made == null);
    }
}
```

## Testing a settings page

The run can open a settings page in the Hub's ConfiguR app and work its rows through their widgets, as the player
does. A whole mod with one switch and its suite, in one file to keep it short. In a real mod, the suite goes in a
`SelfTest*.cs` file of its own, as above.

```csharp
// compile: file
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using TubeKit;

[BepInPlugin("yourname.lampswitch", "Lamp Switch", "1.0.0")]
[BepInDependency(TubeKitInfo.Guid, "0.1.0")]
public class LampSwitch : BaseUnityPlugin
{
    ConfigEntry<bool> lamp;
    SettingsPage page;
    SettingsRow row;

    void Awake()
    {
        var mod = TubeMod.Register(this);
        lamp = Config.Bind("General", "Lamp", true, "Turns the lamp on.");
        page = mod.Settings.AddPage("Lamp Switch");
        row = page.Toggle(lamp, "Lamp");
        mod.SelfTest.Suite("settings", Settings);
    }

    IEnumerator Settings(SelfTestRun run)
    {
        run.Stage("the settings page", 90);
        yield return run.OpenSettings(page);   // records "the settings page Lamp Switch is shown"
        run.Check("the tab says Lamp Switch", run.SettingsTabText(page) == "Lamp Switch", run.SettingsTabText(page));
        run.Check("the page has one row", run.SettingsRowCount(page) == 1, run.SettingsRowCount(page) + " rows");
        bool before = lamp.Value;
        run.Check("the switch shows the setting", run.SettingShown(row) == (before ? "On" : "Off"), run.SettingShown(row));
        run.Check("a press flips the setting", run.PressSetting(row) && lamp.Value != before, "now " + lamp.Value);
        run.Check("Off can be chosen by its text", run.SetSetting(row, "Off") && !lamp.Value);
        run.Check("the switch is not dimmed", !run.SettingDimmed(row));
        lamp.Value = before;
    }
}
```

- `OpenSettings(page)` opens the page as the player does on the VendO, and records whether it is shown. Call it in the
  Hub.
- `SettingShown(row)` is what the widget shows now: the toggle's side, a slider's value as written on it, a choice's
  label. It reads the widget itself, so a widget that did not follow its entry shows.
- `PressSetting(row)` presses a button or a toggle's other side. `SetSetting(row, shown)` sets a toggle, choice, or
  slider to the value it shows as that text. Both act through the widget, so `SettingChanged` and the row's `Changed`
  follow as for a player. A dimmed row is not touched. Both record no check: check the return value and the entry.
- `SettingDimmed(row)`, `SettingsTabText(page)`, and `SettingsRowCount(page)` read the page as the player sees it.
- Keep the player's settings as they were: put the entry back at the end.
## Run it

Close the game. In the mod's folder, run `test.cmd` from TubeKit's template, or the runner itself:

```powershell
$R = 'C:\RETUBED'
& "$R\app\python\python.exe" "$R\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py" test --suite main
```

A run:

1. Builds the developer build of the mod.
2. Refuses while the game from that RETUBED folder runs, or while RETUBED sets it up.
3. Stages a private BepInEx folder in `selftest_out\_stage` with BepInEx, TubeKit, and the mod. Your own plugins,
   settings, saves, and log are never read or changed.
4. Starts the game on the desktop, with no headset and no console window, straight into the Hub, with a new save folder.
   The window moves to another monitor when there is one, without taking the focus.
5. Waits for the results file, the end of the game, or the time limit, and ends only the game it started.
6. Prints the failed checks and the summary, and exits 0 only when every check passed.

| Option | What it does |
| --- | --- |
| `--keep` | Leaves the game open after the run. |
| `--window normal` | Leaves the window where the game puts it. |
| `--sound` | Plays the game's sound. |
| `--config <file or folder>` | Copies settings files into the private config folder. |
| `--saves <folder>` | Starts from a copy of this save folder. |
| `--also <mod>` | Tests together with another mod, such as one yours needs. |

Without the runner, start the game yourself with these arguments after `--`. This one uses your own plugins and saves.

```powershell
& "$R\RETUBED.exe" --play --desktop -- -tubekit-selftest yourname.crates:main -tubekit-selftest-out C:\Temp\crates_test
```

## What you see

The game opens in a window, goes to the Hub, spawns a crate, takes a picture, clears, and quits. The mod's log has one
line per check and stage.

```text
stage: spawning a crate (limit 60 s)
check 03 PASS a crate was made:
check 04 PASS the crate is where it was asked: off by 0.000 m
self-test yourname.crates:main: 6 passed, 0 failed
```

`selftest_out` holds `yourname.crates.main.selftest.json`, the same lines in `.txt`, `main_crate.png`,
`LogOutput.log`, the game's own log in `logs`, and `run.json`.

## Notes

- **Exit codes.** `SelfTestExit.Passed` 0, `Failed` 1, `StageTimeout` 3, `Frozen` 4 (no frame for 120 seconds), and
  `NothingRan` 5 (the mod or suite was not found). The results file is the truth, and the runner reads it.
- **Stages.** Each has a time limit. Past it, the run records a failed watchdog check and ends.
- **Waits.** While a wait runs, a line every 5 seconds names what it waits for. A run that stops at a wait says why.
- **Focus.** The game pauses itself when its window loses focus. The run takes the pause off and counts it in the
  results, so you can work in another window. Wait with `run.WaitGame`, which counts game time with a real-time limit.
- **Exceptions.** `run.Guard(name, part)` turns an exception in a part into one failed check, and the suite goes on.
- **Hands.** The desktop has no hands to hold things. Grabbing cannot be tested this way yet. Try that in a headset.
- **Levels.** `run.LoadLevel(contentId)` loads a level and waits until it is built, and `run.ReturnToHub()` goes back
  as the pause menu does. For your own level, pass its `LevelHandle.ContentId`. When a mod level's build fails,
  `LoadLevel` ends at once and adds no check of its own: check `level.IsBuilt` and `level.FailReason` after it. For a
  game level, log `TubeGame.CurrentScene.ContentId` while you stand in it.
- **The wrist menu.** The desktop never turns a wrist, so the menu never opens by itself. `run.OpenWristMenu()` holds
  it open in front of the head camera until the next stage. `run.OpenWristSettings(page)`, `WristSettingShown`,
  `SetWristSetting`, `PressWristSetting`, `WristSettingDimmed`, `PressWristTab`, `PressWristControl`, and
  `PressWristButton` work it as the player does. `run.WristMenuPicture(name)` draws it, and `run.PixelsIn(text)` counts
  what is drawn inside a UI element, so a check sees that it is really drawn. `run.SetPlaceForTest` checks the rules of a
  Facility run in another level. The players' build has no hold. These calls need TubeKit 0.4.0 or newer.
- **Two VendOs in the Hub.** The Hub has a main VendO and an onboarding one. A test that takes the first settings app it
  finds may get the wrong one. Use `run.OpenSettings` and the setting calls above, and check a page through its own
  handle (`page.Status`, `page.ShownIn`).

See [reference/testing.md](../reference/testing.md), and `tools\README.md` in TubeKit's repository for every option of
the runner and the results file's fields.