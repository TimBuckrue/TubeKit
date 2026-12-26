<!-- kind: tutorial -->
# A self-test in code

Checks of your own that run in the game on the desktop.

## What you will make

A suite of checks for My Mod that the game runs by itself: `test.cmd` starts the game in a window, without a headset,
with its own saves and only TubeKit and your mod, runs your checks, and says PASS or FAIL. You add a check that opens
My Mod's page on the wrist menu as a player does and reads what its slider shows. Run it after every change and after every
game update.

## What you need

- [Your first code mod](code-first-mod.md), done to the end: `C:\MyMod` with **Enabled** and **Speed** on its page.
- The game closed. No headset is needed.

## Steps

1. Open `src\SelfTestMyMod.cs` with Notepad.

   It came with the template. `Add` names a suite, `main`, and the code that runs it. `Main` is that code:

   - `run.Stage("settings", 30)` starts a stage with a time limit of 30 seconds. A stage that runs longer fails, and
     the run ends.
   - `run.Check(what, ok, detail)` records one check: what it checks, true for a pass, and a detail for the results.
   - `yield return null` waits one frame of the game, so the change of the line before has taken effect.

   The file's name starts with `SelfTest`, so the players' build leaves it out.

2. Double-click `test.cmd`.

   The game starts in a window and closes again by itself. The window of `test.cmd` ends like this:

   ```text
   self-test yourname.mymod:main: 2 passed, 0 failed
   PASS yourname.mymod:main: 2 passed (52 s)
   ```

   The seconds differ from PC to PC. Your own mods, settings, and saves are never read or changed.

3. Replace everything in `src\SelfTestMyMod.cs` with this, and save.

   ```csharp
   // compile: file
   using System.Collections;
   using TubeKit;

   namespace MyMod
   {
       internal static class SelfTests
       {
           internal static void Add(TubeMod mod)
           {
               mod.SelfTest.Suite("main", Main, new SelfTestOptions { TimeLimitSeconds = 300 });
           }

           static IEnumerator Main(SelfTestRun run)
           {
               run.Stage("settings", 30);
               SettingsPage page = run.Mod.Settings.Pages[0];
               run.Check("the settings page is there", run.Mod.Settings.Pages.Count == 1,
                         run.Mod.Settings.Pages.Count + " page(s)");

               // as a player does: the page opened on the wrist menu, its switch pressed
               run.Stage("the page on the wrist", 120);
               yield return run.OpenWristSettings(page);
               run.Check("the wrist menu shows the RETUBED tab", run.WristTab() == "RETUBED", run.WristTab());
               SettingsRow enabled = page.Rows[0];
               bool was = (bool)enabled.Entry.BoxedValue;
               run.Check("a press of the switch changes the setting", run.PressWristSetting(enabled) && (bool)enabled.Entry.BoxedValue != was,
                         was + " became " + enabled.Entry.BoxedValue);
               run.PressWristSetting(enabled);   // back as it was

               // the second row, the slider, as the player sees it
               if (!run.Check("the page has a second row", page.Rows.Count > 1, page.Rows.Count + " row(s)")) yield break;
               run.Check("the slider shows 100 %", run.WristSettingShown(page.Rows[1]) == "100 %", run.WristSettingShown(page.Rows[1]));
           }
       }
   }
   ```

   What is new:

   - `run.OpenWristSettings(page)` holds the wrist menu open in front of the desktop's camera, opens the page as the
     player does, and records a check that it is shown.
   - `run.WristSettingShown(row)` reads what the row shows on the screen: **On** or **Off** for a switch, the value of a
     slider. It reads the screen, not the setting, so it also catches a page that does not show the right value.
   - `run.PressWristSetting(row)` presses a switch's other side, as a player's hand would. `row.Entry` is the setting the
     row shows, so the check reads its value after the press.
   - `if (!run.Check(...)) yield break;` stops the suite when the checks after it cannot work.

4. Double-click `test.cmd` again.

   ```text
   self-test yourname.mymod:main: 6 passed, 0 failed
   PASS yourname.mymod:main: 6 passed (55 s)
   ```

5. Open the folder `C:\MyMod\selftest_out\yourname.mymod.main`.

   It holds the run's files:

   | File | What it is |
   | --- | --- |
   | `yourname.mymod.main.selftest.txt` | Every stage and check, one line each, with its detail. |
   | `yourname.mymod.main.selftest.json` | The same, for a program: the counts, the checks, and how the run ended. |
   | `LogOutput.log` | BepInEx's log of the run, with every line of your mod and TubeKit. |
   | `logs` | The game's own log. |
   | `run.json` | What `test.cmd` saw: the time, the end, and the reason. |
   | a `.png` file per `run.Picture` | Pictures your suite took. |

   `yourname.mymod.main.selftest.txt` has lines such as these:

   ```text
   stage: the page on the wrist (limit 120 s)
   check 02 PASS the settings page My Mod is shown on the wrist: 2 rows, shown on 1 wrist menu(s)
   check 03 PASS the wrist menu shows the RETUBED tab: RETUBED
   check 04 PASS a press of the switch changes the setting: True became False
   ```

## Check it worked

`test.cmd` ends with `PASS` and 6 passed checks. A check that fails prints a line `FAIL` with its name and its detail
above the summary, and the window ends with `FAIL`.

## If it did not work

| You see | Do this |
| --- | --- |
| `FAIL yourname.mymod:main: ...` with a check named above it | The check's detail says what the game showed. Read the stage and the check in `selftest_out\yourname.mymod.main\yourname.mymod.main.selftest.txt`, and `LogOutput.log` beside it. |
| `The game from C:\RETUBED is running` | Close the game, then run `test.cmd` again. |
| `the self-test did not end` or a stage over its limit | The run stopped at a wait. The results file says which stage. Raise the stage's limit when the PC is slow, or look in `LogOutput.log` for an error of your mod. |

## Next

- [Fire a gun in a test](test-fire-a-gun.md): a suite that loads, fires, and checks a gun.
- [Check a hand shape in a test](test-hand-shape.md): the hand on a grip, with its pictures.
- [self-test.md](../recipes/self-test.md): spawning items, pictures, levels, and every option of the runner.
- [The testing reference](../reference/testing.md): every test call.
