<!-- kind: tutorial -->
# The wrist menu

Your settings on the wrist menu's RETUBED tab, a row of your own there, and a button of your own.

## What you will make

My Mod's settings page on the wrist menu, where the player changes it in the middle of a run without walking to a
VendO, a new row **Sound** on it, and a button **Say Hello** above it that runs your code. The page is there with no
work of yours. A row is one line in `Awake`. The button takes one small file.

## What you need

- [Your first code mod](code-first-mod.md), done to the end: `C:\MyMod` with its page in ConfiguR.
- Your headset and its VR app running, as for playing. The desktop has no wrist to turn.

## Steps

### Your page is already there

1. In RETUBED, press **Play** and wait for the Hub. Turn the inside of your wrist toward your face, as for the game's
   own wrist menu.

   The wrist menu opens, with the game's tabs and one more, **RETUBED**, at the left of them.

2. Press **RETUBED**.

   The RETUBED tab lists every mod's settings pages, five to a screen, with **Previous** and **Next** when there are
   more. **My Mod** is there. **TubeKit**, TubeKit's own page, is always last.

3. Press **My Mod**.

   ![The wrist menu's RETUBED tab showing My Mod's page: Enabled at On and Speed at 100 percent, with Back under them](img/code-wrist-menu-page.jpg)

   The page shows the same rows as ConfiguR, here **Enabled** and **Speed**, each with its value at the left. A
   change here is saved at once, as in ConfiguR. **Back** returns to the list. The wrist menu closes when the wrist
   turns away: to drag a slider, press the primary button of the hand that has the menu to pin the menu in place
   first.

4. Close the game.

### Add a row of your own

5. Open `src\MyMod.cs` with Notepad. In `Awake`, under the line that starts with `page.Slider(Speed`, add these two
   lines, and save.

   ```csharp
   // compile: no
   var sound = Config.Bind("General", "Sound", true, "Plays a sound when the feature runs.");
   page.Toggle(sound, "Sound");
   ```

   `Config.Bind` makes the setting, saved in `BepInEx\config\<GUID>.cfg`. `page.Toggle` puts a switch for it on the
   page, at the end. Every row kind works the same way: `page.Choice`, `page.Slider`, `page.Button`, and `page.Label`
   ([A settings page](code-settings-page.md) has each).

6. Double-click `build.cmd`. Press **Play**, wait for the Hub, turn your wrist, press **RETUBED**, then **My Mod**.

   The page shows **Sound** under **Speed**, at **On**. The same row is on the page in ConfiguR. Close the game.

### Add a button of your own

7. Make a new file in `C:\MyMod\src` named `MyWristMenu.cs`: in File Explorer, right-click the folder `src`, choose
   **New > Text Document**, and name it `MyWristMenu.cs`, with no `.txt` at the end. Open it with Notepad, put this
   in it, and save.

   ```csharp
   // compile: file
   using TubeKit;

   namespace MyMod
   {
       // My Mod's own button on the wrist menu's RETUBED tab
       internal static class MyWristMenu
       {
           internal static void Add(TubeMod mod)
           {
               mod.WristMenu.AddButton(new WristButtonDefinition
               {
                   Id = "Hello",
                   Name = "Say Hello",
                   // true by default: the button shows in sandbox levels only. False: everywhere, the Hub too
                   SandboxOnly = false,
                   // the code that runs when the player presses it
                   Press = WristButtonAction.Run(press => mod.Log.Info("Hello from My Mod.")),
               });
           }
       }
   }
   ```

   `Id` is the button's own name for TubeKit: letters, digits, and underscores, and never changed later. `Name` is
   what the button says.

8. Open `src\MyMod.cs`. In `Awake`, under the line `Mod = TubeMod.Register(this);`, add this line, and save.

   ```csharp
   // compile: no
   MyWristMenu.Add(Mod);
   ```

9. Double-click `build.cmd`.

   The window says `0 errors` and `installed in C:\RETUBED\recompdata\mods\BepInEx\plugins\MyMod`.

10. Press **Play**, wait for the Hub, turn your wrist, and press **RETUBED**.

    ![The wrist menu's RETUBED tab, marked 1, listing My Mod's page, marked 2, under the button Say Hello, marked 3](img/code-wrist-menu-mods-tab.jpg)

    **RETUBED** (1 in the picture) shows its list. It starts with the mods' buttons, then their pages: **Say Hello** (3
    in the picture), then **My Mod** (2 in the picture), then **TubeKit**.

11. Press **Say Hello**.

    Nothing shows in the game: this button writes a line in the log. Your own button can spawn, change, or open
    anything your code can.

12. Close the game. Open `C:\RETUBED\recompdata\mods\BepInEx\LogOutput.log` with Notepad and search for `Hello`.

    ```text
    [Info   :    My Mod] Hello from My Mod.
    ```

## Three more switches for the wrist

All go in `src\MyMod.cs`, where the page is made.

- **A page on the wrist only**, so the VendO's ConfiguR stays short. Most pages want this. Give `AddPage` the option:

  ```csharp
  // compile: no
  var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnConfiguR = false });
  ```

  The page still shows in ConfiguR when the wrist menu cannot show it, for example on a game build whose wrist menu
  TubeKit does not know. So no player loses the page.

- **A page that stays off the wrist**, for a page that makes no sense away from a VendO:

  ```csharp
  // compile: no
  var page = Mod.Settings.AddPage(ModInfo.Name, new SettingsPageOptions { OnWristMenu = false });
  ```

- **A row locked during Facility runs**, for a setting that would change how hard a run is. Keep the row and say where
  it can be changed. Elsewhere it is dimmed, and the wrist menu writes **Not during a run** on it:

  ```csharp
  // compile: no
  var speed = page.Slider(Speed, "Speed", new SliderOptions { Step = 0.1f, Format = v => Mathf.RoundToInt(v * 100f) + " %" });
  speed.AllowedIn = SettingsPlaces.Hub | SettingsPlaces.Sandbox;
  ```

## Check it worked

- The RETUBED tab lists **Say Hello**, then **My Mod**, then **TubeKit**.
- **My Mod**'s page on the wrist shows **Enabled**, **Speed**, and **Sound**.
- Each press of **Say Hello** writes `Hello from My Mod.` in `LogOutput.log`.

## If it did not work

| You see | Do this |
| --- | --- |
| No **RETUBED** tab on the wrist | TubeKit did not load. Check that TubeKit is installed and has no problem written in its row on the Mods page. |
| **My Mod** is there, **Say Hello** is not | Check that `src\MyWristMenu.cs` ends in `.cs`, not `.txt`, and that `MyWristMenu.Add(Mod);` is in `Awake`. Then build again. |
| **Sound** is not on the page | Check that the two lines are inside `Awake`, under `page.Slider(Speed`, and build again. |
| **Say Hello** is there in sandbox levels only | `SandboxOnly = false,` is missing from the file. A button shows in sandbox levels only unless it says false. |

## Next

- [A VendO item in code](code-vendo-item.md): an item of your own in the VendO.
- [wrist-menu.md](../recipes/wrist-menu.md): a button that opens a settings page, a row locked in runs, and a page
  kept off the wrist, in one complete mod.
- [A settings page](code-settings-page.md): every row kind, the same on the wrist and in ConfiguR.
- [The wrist menu reference](../reference/wristmenu.md): every call and option.
