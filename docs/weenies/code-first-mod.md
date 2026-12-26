<!-- kind: tutorial -->
# Your first code mod

A switch on the wrist menu's RETUBED tab, from an empty folder to the game.

## What you will make

A mod, **My Mod** by `yourname`, written in C#. It adds a page to the wrist menu's **RETUBED** tab, with a switch
and a slider. You make the project with TubeKit's tools, build it with one double-click, see the page in the game,
change it, and test it on the desktop without a headset. Every code page after this one adds to this mod.

## What you need

- [Turn mods on and install TubeKit](start-install-tubekit.md), done once. TubeKit's tools are then in
  `C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools`.
- A text editor. Notepad works. Visual Studio Code shows C# in color, but you need nothing more than Notepad.
- No .NET SDK, no Visual Studio, and no Python of your own. RETUBED brings the compiler and the Python the tools use.
- For steps 7 to 12: your headset and its VR app running, as for playing. Without a headset, do steps 1 to 6, then
  step 15: the test on the desktop is your check.

## Steps

### Make the project

1. Open PowerShell: press the Windows key, type `PowerShell`, and press Enter. Run this, as one line:

   ```powershell
   C:\RETUBED\app\python\python.exe C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\tools\tubekit.py new C:\MyMod --name "My Mod" --author yourname
   ```

   ```text
   New mod My Mod in C:\MyMod. Check tubekit.json, then run build.cmd there.
   ```

   TubeKit copied its project template into `C:\MyMod` and wrote your mod's name into it. Use your own name for
   `yourname`: letters, digits, and underscores. The folder must be new or empty.

2. Open `C:\MyMod` in File Explorer.

   It holds `tubekit.json`, `build.cmd`, `test.cmd`, `package.cmd`, `tools.cmd`, `MyMod.csproj`, `README.md`,
   `LICENSE`, `.gitignore`, and the folder `src` with `MyMod.cs` and `SelfTestMyMod.cs`.
   [The code project, file by file](code-project.md) explains each one.

3. Open `tubekit.json` with Notepad.

   It names your mod. These lines matter now:

   ```json
   "guid": "yourname.mymod",
   "name": "My Mod",
   "version": "1.0.0",
   "author": "yourname",
   "retubed": "C:\\RETUBED",
   ```

   `guid` is the mod's ID for BepInEx and the game, `name` is what players see, and `retubed` is your RETUBED folder,
   with each backslash written twice. When RETUBED is in another folder, change `retubed` to it and save. Leave the
   rest as it is.

4. Open `src\MyMod.cs` with Notepad.

   This is the whole mod. In `Awake`, which runs once when the game starts, it registers with TubeKit, makes a
   setting named `Enabled`, and adds a page with a switch for it:

   ```csharp
   // compile: no
   Mod = TubeMod.Register(this);
   Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
   Mod.Settings.AddPage(ModInfo.Name).Toggle(Enabled, "Enabled");
   ```

   `ModInfo.Name` is `My Mod`, from `tubekit.json`. Close Notepad without changing anything.

### Build it and see it in the game

5. Close the game, if it runs. RETUBED's own window may stay open.

   Installing changes files the game uses, so the build refuses while the game runs.

6. Double-click `build.cmd` in `C:\MyMod`.

   A black window opens and ends like this:

   ```text
   MyMod: built the developer build C:\MyMod\build\MyMod.dll (0 errors, 0 warnings, against TubeKit at C:\RETUBED\recompdata\mods\BepInEx\plugins\H3VR2-TubeKit\TubeKit.dll)
   MyMod: installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod. Start the game from RETUBED to try it.
   Press any key to continue . . .
   ```

   Your mod is built into `MyMod.dll` and installed in RETUBED's plugins folder. Press a key to close the window.
   RETUBED's Mods page now lists **My Mod**.

7. In RETUBED, press **Play**, put on your headset, and wait for the Hub.

8. Turn the inside of your wrist toward your face, as for the game's own wrist menu.

   The wrist menu opens, with the game's tabs and one more, **RETUBED**.

9. Press **RETUBED**.

   Its list shows every mod's page, five to a screen, with **Previous** and **Next** when there are more.

10. Press **My Mod**.

    The page shows one row, **Enabled**, at **On**. **Back** returns to the list.

11. Press the primary button of the hand that has the menu, so the menu stays in place, and drag **Enabled** to
    **Off**.

    **Enabled** shows **Off**. The setting is saved at once, in `C:\RETUBED\recompdata\mods\BepInEx\config\yourname.mymod.cfg`.

12. Close the game. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad and search for `My Mod`.

    ```text
    [Info   :    My Mod] My Mod 1.0.0 is ready. Enabled: True
    [Info   :    My Mod] Enabled is now False
    ```

    The first line is from the start of the game, the second from your press. Every line your mod writes with
    `Mod.Log` lands in this file.

### Change it

13. Open `src\MyMod.cs` with Notepad, select everything, and replace it with this. Save.

    ```csharp
    // compile: file
    using BepInEx;
    using BepInEx.Configuration;
    using TubeKit;
    using UnityEngine;

    namespace MyMod
    {
        [BepInPlugin(ModInfo.Guid, ModInfo.Name, ModInfo.Version)]
        [BepInDependency(TubeKitInfo.Guid, ModInfo.TubeKit)]
        public class MyModPlugin : BaseUnityPlugin
        {
            internal static TubeMod Mod;
            internal static ConfigEntry<bool> Enabled;
            internal static ConfigEntry<float> Speed;

            void Awake()
            {
                // first: TubeKit knows the mod from here on (its log, its folders, its settings, its self-test)
                Mod = TubeMod.Register(this);

                // two settings, saved in BepInEx\config\<GUID>.cfg, and a page for them on the wrist menu's RETUBED tab
                Enabled = Config.Bind("General", "Enabled", true, "Turns the mod's feature on or off.");
                Speed = Config.Bind("General", "Speed", 1f, new ConfigDescription("How fast the feature runs.",
                    new AcceptableValueRange<float>(0.5f, 2f)));
                var page = Mod.Settings.AddPage(ModInfo.Name);
                page.Toggle(Enabled, "Enabled");
                page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
                Enabled.SettingChanged += (sender, args) => Mod.Log.Info("Enabled is now " + Enabled.Value);

    #if !RELEASE
                // the desktop self-test: src\SelfTestMyMod.cs, left out of the players' build
                SelfTests.Add(Mod);
    #endif
                Mod.Log.Info($"{ModInfo.Name} {ModInfo.Version} is ready. Enabled: {Enabled.Value}");
            }
        }
    }
    ```

    What is new: a second setting, `Speed`, from 0.5 to 2, and a slider for it on the same page, in steps of 0.1,
    shown as a percent. `var page` keeps the page, so both rows go on it.

14. Close the game and double-click `build.cmd` again. Then press **Play**, turn your wrist, and open **RETUBED**,
    then **My Mod** again.

    ![The wrist menu's RETUBED tab showing My Mod's page: Enabled at On and Speed at 100 percent, with Back under them](img/code-wrist-menu-page.jpg)

    The page shows two rows, **Enabled** and **Speed**, with **Speed** at `100 %`. On your PC **Enabled** shows
    **Off**, as you left it in step 11: a setting keeps its value from one start to the next. The picture was taken
    with it on.

### Test it without a headset

15. Close the game and double-click `test.cmd` in `C:\MyMod`.

    The game starts in a window on the desktop, with its own saves and only TubeKit and your mod, goes to the Hub, runs
    the checks in `src\SelfTestMyMod.cs`, and closes. It changes nothing in your own game. The window ends like this:

    ```text
    self-test yourname.mymod:main: 2 passed, 0 failed
    PASS yourname.mymod:main: 2 passed (52 s)
    ```

    The seconds differ from PC to PC. [A self-test in code](test-self-test.md) shows how to write checks of your own.

## Check it worked

- The wrist menu's **RETUBED** tab lists **My Mod**, with **Enabled** and **Speed** on its page.
- `LogOutput.log` has the line `My Mod 1.0.0 is ready.` with the value of **Enabled**.
- `test.cmd` ends with `PASS`.

## If it did not work

| You see | Do this |
| --- | --- |
| `build.cmd` says `RETUBED was not found in ...` | Set `retubed` in `tubekit.json` to the folder that has `RETUBED.exe` in it, with each backslash written twice. |
| `build.cmd` says `TubeKit's tools were not found.` | Install TubeKit on RETUBED's Mods page, as [Turn mods on and install TubeKit](start-install-tubekit.md) shows. |
| `build.cmd` says `The game from C:\RETUBED is running` | Close the game, then double-click `build.cmd` again. |
| An error such as `src\MyMod.cs(24,17): error CS1002: ; expected` | The file has a typing mistake at that line and column. Copy the file from step 13 again, all of it. |
| The **RETUBED** tab has no **My Mod** | Look in `LogOutput.log` for `My Mod`. A line `Could not load [My Mod 1.0.0] because it has missing dependencies` means TubeKit is not installed, or is older than `tubekit` in `tubekit.json`. |

## Next

- [The code project, file by file](code-project.md): what each file of `C:\MyMod` is for.
- [Settings on the wrist menu](code-wrist-menu.md): every kind of row, a row that hides, a row locked in runs, and a
  button of your own.
- [A page in ConfiguR too](code-settings-page.md): the same page as a tab of the VendO's ConfiguR app.
- [A self-test in code](test-self-test.md): checks of your own, run on the desktop.
- [The recipes](../recipes/README.md): one task each, as a complete mod file, for every detail.
